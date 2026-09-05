// Bellwrought.Core — the single owner of save state (SHARED_CONTRACTS §1; spec §27.5; A6 §7.6 `vessel.json`).
// pfs: unity/save-versioned-json @ 2026-07-14  (Save/Load/Migrate shapes from the card; Bellwrought adaptations: instance with an
// injectable root so EditMode tests and `-bw-qa-save` redirect it, one `vessel.json` instead of numbered slots, backup fallback on
// an unreadable primary, quarantine-by-rename, read-only mode for files written by a newer build, ISaveParticipant collection)
// SPDX-FileCopyrightText: 2026 Phoenix Feather Studios
// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Bellwrought.Core
{
    public enum SaveLoadResult : byte
    {
        /// <summary>No file: a fresh vessel.</summary>
        Missing,
        Loaded,
        /// <summary>The primary was unreadable (quarantined beside the file); the .bak backup was loaded instead.</summary>
        LoadedFromBackup,
        /// <summary>Primary and backup were both unreadable or absent after a quarantine; nothing was deleted.</summary>
        Unreadable,
        /// <summary>The file was written by a newer build. It is left untouched and this service refuses to overwrite it.</summary>
        NewerVersion,
    }

    /// <summary>
    /// Versioned, atomic JSON progress file. Systems that own persisted truth implement <see cref="ISaveParticipant"/> and
    /// register; <see cref="Save()"/> collects them into the working <see cref="SaveData"/> and writes it through
    /// <see cref="AtomicJsonFile"/> (tmp → swap, previous complete save kept as .bak). Never deletes user data: unreadable
    /// files are renamed aside, New Vessel retires the old file under a stamped name, a newer-version file makes the
    /// service read-only. Handled failures log with the [Save] tag (never LogError).
    /// </summary>
    public sealed class SaveService
    {
        public const int SaveVersion = 1;
        public const string FileName = "vessel.json";
        public const string RetiredInfix = ".retired-";
        private const string Tag = "[Save]";
        private const int MigrationGuard = 64;

        private readonly string _root;
        private readonly string _path;
        private readonly List<ISaveParticipant> _participants = new List<ISaveParticipant>(8);
        private SaveData _working;
        private bool _readOnly;

        public SaveService(string rootDirectory, string fileName = FileName)
        {
            if (string.IsNullOrEmpty(rootDirectory)) throw new ArgumentException("save root is empty", nameof(rootDirectory));
            if (string.IsNullOrEmpty(fileName)) fileName = FileName;
            _root = rootDirectory;
            _path = Path.Combine(rootDirectory, fileName);
        }

        public string RootDirectory => _root;
        public string FilePath => _path;
        public string BackupPath => AtomicJsonFile.BackupPath(_path);
        /// <summary>The in-memory document; null until Load() found a file or NewVessel() ran.</summary>
        public SaveData Working => _working;
        public bool HasWorking => _working != null;
        /// <summary>True after Load() met a file from a newer build; Save() then refuses so the newer data is never clobbered.</summary>
        public bool IsReadOnly => _readOnly;
        public bool Exists => File.Exists(_path);
        public int ParticipantCount => _participants.Count;
        public string LastError { get; private set; }

        public void Register(ISaveParticipant participant)
        {
            if (participant == null) throw new ArgumentNullException(nameof(participant));
            if (!_participants.Contains(participant)) _participants.Add(participant);
        }

        public bool Unregister(ISaveParticipant participant)
        {
            return _participants.Remove(participant);
        }

        // ---------------------------------------------------------------- load

        /// <summary>Reads vessel.json (or its .bak), migrates it, and pushes it to every registered participant.</summary>
        public SaveLoadResult Load()
        {
            LastError = null;
            _readOnly = false;
            AtomicJsonFile.DiscardStaleTemp(_path);

            string error;
            string primaryText = AtomicJsonFile.TryRead(_path, out error);
            bool primaryExists = File.Exists(_path) || primaryText != null;
            if (primaryText != null)
            {
                SaveData data;
                string problem;
                if (TryParse(primaryText, out data, out problem))
                {
                    SaveData migrated = Migrate(data, out problem);
                    if (migrated != null)
                    {
                        Adopt(migrated);
                        return SaveLoadResult.Loaded;
                    }
                    if (data.version > SaveVersion)
                    {
                        _readOnly = true;
                        LastError = problem;
                        Debug.LogWarning(Tag + " " + _path + " is v" + data.version + "; this build reads v" + SaveVersion + ". Leaving it untouched and refusing to save over it.");
                        return SaveLoadResult.NewerVersion;
                    }
                    // migration chain broken (unknown intermediate version): treat as unreadable
                    error = problem;
                }
                else
                {
                    error = problem;
                }
            }

            if (primaryExists)
            {
                string moved = AtomicJsonFile.Quarantine(_path);
                Debug.LogWarning(Tag + " primary unreadable (" + error + "); " + (moved != null ? "moved aside to " + moved : "could not move it aside") + "; trying backup");
            }

            string backupText = AtomicJsonFile.TryRead(BackupPath, out error);
            if (backupText != null)
            {
                SaveData data;
                string problem;
                if (TryParse(backupText, out data, out problem))
                {
                    SaveData migrated = Migrate(data, out problem);
                    if (migrated != null)
                    {
                        Adopt(migrated);
                        Debug.LogWarning(Tag + " loaded from backup " + BackupPath);
                        return SaveLoadResult.LoadedFromBackup;
                    }
                    if (data.version > SaveVersion)
                    {
                        _readOnly = true;
                        LastError = problem;
                        Debug.LogWarning(Tag + " backup is v" + data.version + " (newer than v" + SaveVersion + "); read-only");
                        return SaveLoadResult.NewerVersion;
                    }
                    error = problem;
                }
                else
                {
                    error = problem;
                }
                LastError = error;
                Debug.LogWarning(Tag + " backup unreadable too (" + error + "); nothing deleted; starting without a vessel");
                return SaveLoadResult.Unreadable;
            }

            if (primaryExists)
            {
                LastError = error;
                return SaveLoadResult.Unreadable;
            }
            return SaveLoadResult.Missing;
        }

        private void Adopt(SaveData data)
        {
            _working = data;
            for (int i = 0; i < _participants.Count; i++)
            {
                try { _participants[i].ReadSave(data); }
                catch (Exception e) { Debug.LogWarning(Tag + " participant " + _participants[i].GetType().Name + " failed to read: " + e.Message); }
            }
        }

        // ---------------------------------------------------------------- save

        /// <summary>Collects every participant into the working document and writes it atomically. False when refused or failed.</summary>
        public bool Save()
        {
            if (_working == null) _working = CreateNew();
            for (int i = 0; i < _participants.Count; i++)
            {
                try { _participants[i].WriteSave(_working); }
                catch (Exception e) { Debug.LogWarning(Tag + " participant " + _participants[i].GetType().Name + " failed to write: " + e.Message); }
            }
            return Save(_working);
        }

        /// <summary>Writes the given document (it becomes the working document). False when read-only or the write failed.</summary>
        public bool Save(SaveData data)
        {
            LastError = null;
            if (data == null) { LastError = "no data"; return false; }
            if (_readOnly)
            {
                LastError = "read-only: " + _path + " was written by a newer build";
                Debug.LogWarning(Tag + " save refused: " + LastError);
                return false;
            }
            data.NormalizeCollections();
            data.version = SaveVersion;
            data.savedAtUtc = DateTime.UtcNow.ToString("o");
            if (string.IsNullOrEmpty(data.createdUtc)) data.createdUtc = data.savedAtUtc;
            try
            {
                AtomicJsonFile.Write(_path, ToJson(data));
                _working = data;
                Debug.Log(Tag + " wrote " + _path);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Debug.LogWarning(Tag + " write failed for " + _path + ": " + LastError);
                return false;
            }
        }

        /// <summary>
        /// Starts a fresh vessel. The current file (if any) is copied to <c>vessel.json.retired-&lt;utc&gt;</c> first so nothing is
        /// lost; records are carried over when <paramref name="keepRecords"/> is true (spec §23.1: records and settings may be
        /// preserved separately). The new document is written immediately.
        /// </summary>
        public SaveData NewVessel(bool keepRecords)
        {
            SaveData fresh = CreateNew();
            SaveData previous = _working;
            if (previous != null)
            {
                fresh.newVesselCount = previous.newVesselCount + 1;
                if (keepRecords)
                {
                    fresh.records = previous.records != null ? new List<SaveData.BossRecord>(previous.records) : new List<SaveData.BossRecord>();
                    fresh.pilgrimageRecords = previous.pilgrimageRecords != null ? new List<SaveData.PilgrimageRecord>(previous.pilgrimageRecords) : new List<SaveData.PilgrimageRecord>();
                    fresh.tutorialFlags = previous.tutorialFlags != null ? new List<string>(previous.tutorialFlags) : new List<string>();
                }
            }
            if (File.Exists(_path))
            {
                try
                {
                    string retired = _path + RetiredInfix + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                    int n = 1;
                    while (File.Exists(retired)) { retired = _path + RetiredInfix + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + n; n++; }
                    File.Copy(_path, retired, false);
                    Debug.Log(Tag + " retired previous vessel to " + retired);
                }
                catch (Exception e)
                {
                    Debug.LogWarning(Tag + " could not retire the previous vessel (" + e.Message + "); it will become .bak on this write");
                }
            }
            Save(fresh);
            Adopt(fresh);
            return fresh;
        }

        // ---------------------------------------------------------------- pure helpers (EditMode-testable)

        public static SaveData CreateNew()
        {
            SaveData d = new SaveData();
            d.version = SaveVersion;
            d.createdUtc = DateTime.UtcNow.ToString("o");
            return d;
        }

        public static string ToJson(SaveData data)
        {
            return JsonUtility.ToJson(data, true);
        }

        /// <summary>JsonUtility parse guarded against malformed text. False with a reason instead of throwing.</summary>
        public static bool TryParse(string json, out SaveData data, out string problem)
        {
            data = null;
            problem = null;
            if (string.IsNullOrWhiteSpace(json)) { problem = "empty file"; return false; }
            try
            {
                data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                problem = e.GetType().Name + ": " + e.Message;
                return false;
            }
            if (data == null) { problem = "not a SaveData object"; return false; }
            return true;
        }

        /// <summary>
        /// Walks a loaded document forward to <see cref="SaveVersion"/>; each case handles exactly one bump (never delete a
        /// step). Returns null (with a reason) for a newer or unknown version — the caller decides what to do with the file.
        /// v0 = a file without a version field (unversioned prototype or hand-edited): collections normalized, version stamped.
        /// </summary>
        public static SaveData Migrate(SaveData data, out string problem)
        {
            problem = null;
            if (data == null) { problem = "null"; return null; }
            int guard = 0;
            while (data.version < SaveVersion)
            {
                switch (data.version)
                {
                    case 0:
                        data.NormalizeCollections();
                        if (data.playtimeSeconds < 0) data.playtimeSeconds = 0;
                        if (data.newVesselCount < 0) data.newVesselCount = 0;
                        data.version = 1;
                        break;
                    default:
                        problem = "no migration from v" + data.version + "; refusing to guess";
                        return null;
                }
                if (++guard > MigrationGuard) { problem = "migration chain does not terminate"; return null; }
            }
            if (data.version > SaveVersion)
            {
                problem = "file is v" + data.version + ", this build reads v" + SaveVersion;
                return null;
            }
            data.NormalizeCollections();
            return data;
        }
    }
}
