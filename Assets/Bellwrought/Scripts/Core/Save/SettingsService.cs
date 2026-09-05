// Bellwrought.Core — the single owner of settings (SHARED_CONTRACTS §1: versioned JSON; Apply/Revert for display modes).
// pfs: unity/save-versioned-json @ 2026-07-14  (versioning/migration protocol from the card applied to settings.json;
// Bellwrought adaptations: staged Apply/Revert, per-section change detection, EventBus SettingsChanged, read-only on newer files)
// SPDX-FileCopyrightText: 2026 Phoenix Feather Studios
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// Loads, migrates, applies and saves <see cref="SettingsData"/>. <see cref="Current"/> is always non-null (defaults until
    /// a file is read). Display changes go through <see cref="Stage"/> → <see cref="ApplyStaged"/> / <see cref="RevertStaged"/>
    /// so a mode that blanks the screen can be undone by a timeout in the UI; everything else uses <see cref="Apply"/>.
    /// Every applied change raises <see cref="Changed"/> and publishes <see cref="SettingsChanged"/> (sections that differ)
    /// on the EventBus when a publisher was supplied. Handled failures log with the [Save] tag.
    /// </summary>
    public sealed class SettingsService
    {
        public const int SettingsVersion = 1;
        public const string FileName = "settings.json";
        private const string Tag = "[Save]";
        private const int MigrationGuard = 64;

        private readonly string _root;
        private readonly string _path;
        private readonly IPresentationEventPublisher _publisher;
        private readonly ICombatClock _clock;
        private SettingsData _current;
        private SettingsData _staged;
        private bool _dirty;
        private bool _readOnly;
        private int _revision;

        public SettingsService(string rootDirectory, IPresentationEventPublisher publisher = null, ICombatClock clock = null, string fileName = FileName)
        {
            if (string.IsNullOrEmpty(rootDirectory)) throw new ArgumentException("settings root is empty", nameof(rootDirectory));
            if (string.IsNullOrEmpty(fileName)) fileName = FileName;
            _root = rootDirectory;
            _path = Path.Combine(rootDirectory, fileName);
            _publisher = publisher;
            _clock = clock;
            _current = CreateDefaults();
        }

        public string RootDirectory => _root;
        public string FilePath => _path;
        public string BackupPath => AtomicJsonFile.BackupPath(_path);
        /// <summary>The applied settings. Treat as read-only; change through Apply/Stage.</summary>
        public SettingsData Current => _current;
        /// <summary>The staged display candidate, or null.</summary>
        public SettingsData Staged => _staged;
        public bool HasStaged => _staged != null;
        public bool IsDirty => _dirty;
        public bool IsReadOnly => _readOnly;
        /// <summary>Number of applies so far (SettingsChanged.Revision).</summary>
        public int Revision => _revision;
        public string LastError { get; private set; }

        /// <summary>(applied settings, sections that changed).</summary>
        public event Action<SettingsData, SettingsSection> Changed;

        // ---------------------------------------------------------------- load / save

        /// <summary>Reads settings.json (or .bak), migrates, applies. Defaults when nothing usable exists. Always leaves Current valid.</summary>
        public SaveLoadResult Load()
        {
            LastError = null;
            _readOnly = false;
            AtomicJsonFile.DiscardStaleTemp(_path);
            SettingsData previous = _current;

            SaveLoadResult result;
            int originalVersion;
            SettingsData loaded = LoadFrom(_path, out result, out originalVersion);
            if (loaded == null && result == SaveLoadResult.Unreadable)
            {
                string moved = AtomicJsonFile.Quarantine(_path);
                Debug.LogWarning(Tag + " settings unreadable (" + LastError + "); " + (moved != null ? "moved aside to " + moved : "could not move it aside") + "; trying backup");
                SaveLoadResult backupResult;
                loaded = LoadFrom(BackupPath, out backupResult, out originalVersion);
                if (loaded != null) result = SaveLoadResult.LoadedFromBackup;
                else if (backupResult == SaveLoadResult.NewerVersion) result = SaveLoadResult.NewerVersion;
            }

            bool migratedFromOlder = false;
            if (loaded != null)
            {
                // a migrated or recovered document is written back on the next SaveIfDirty so the disk catches up
                migratedFromOlder = originalVersion != SettingsVersion || result == SaveLoadResult.LoadedFromBackup;
                loaded.version = SettingsVersion;
                _current = loaded;
            }
            else
            {
                _current = CreateDefaults();
                if (result == SaveLoadResult.NewerVersion)
                {
                    _readOnly = true;
                    Debug.LogWarning(Tag + " " + _path + " was written by a newer build; using defaults in memory and refusing to overwrite it");
                }
            }
            _staged = null;
            _dirty = migratedFromOlder && !_readOnly;
            _revision++;
            SettingsSection diff = Diff(previous, _current);
            Raise(diff == SettingsSection.None ? SettingsSection.All : diff); // boot: subscribers always get one full apply
            return result;
        }

        private SettingsData LoadFrom(string path, out SaveLoadResult result, out int originalVersion)
        {
            originalVersion = SettingsVersion;
            string error;
            string text = AtomicJsonFile.TryRead(path, out error);
            if (text == null)
            {
                if (error != null) { LastError = error; result = SaveLoadResult.Unreadable; }
                else result = SaveLoadResult.Missing;
                return null;
            }
            SettingsData data;
            string problem;
            if (!TryParse(text, out data, out problem))
            {
                LastError = problem;
                result = SaveLoadResult.Unreadable;
                return null;
            }
            originalVersion = data.version;
            SettingsData migrated = Migrate(data, out problem);
            if (migrated == null)
            {
                LastError = problem;
                result = data.version > SettingsVersion ? SaveLoadResult.NewerVersion : SaveLoadResult.Unreadable;
                return null;
            }
            result = SaveLoadResult.Loaded;
            return migrated;
        }

        /// <summary>Writes Current atomically. False when read-only or the write failed.</summary>
        public bool Save()
        {
            LastError = null;
            if (_readOnly)
            {
                LastError = "read-only: " + _path + " was written by a newer build";
                Debug.LogWarning(Tag + " settings save refused: " + LastError);
                return false;
            }
            _current.ClampRanges();
            _current.version = SettingsVersion;
            _current.savedAtUtc = DateTime.UtcNow.ToString("o");
            try
            {
                AtomicJsonFile.Write(_path, ToJson(_current));
                _dirty = false;
                Debug.Log(Tag + " wrote " + _path);
                return true;
            }
            catch (Exception e)
            {
                LastError = e.GetType().Name + ": " + e.Message;
                Debug.LogWarning(Tag + " settings write failed for " + _path + ": " + LastError);
                return false;
            }
        }

        public bool SaveIfDirty()
        {
            return !_dirty || Save();
        }

        // ---------------------------------------------------------------- apply / stage

        /// <summary>Applies immediately (non-display sections, or display changes the UI already confirmed). Returns the changed sections.</summary>
        public SettingsSection Apply(SettingsData data, bool save = true)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            SettingsData next = Clone(data);
            next.ClampRanges();
            SettingsSection diff = Diff(_current, next);
            _current = next;
            _staged = null;
            if (diff != SettingsSection.None)
            {
                _dirty = true;
                _revision++;
                Raise(diff);
                if (save) Save();
            }
            return diff;
        }

        /// <summary>Holds a display candidate. The UI applies it for real with ApplyStaged or backs out with RevertStaged (timeout).</summary>
        public void Stage(SettingsData candidate)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            _staged = Clone(candidate);
            _staged.ClampRanges();
        }

        /// <summary>Commits the staged candidate. False when nothing was staged.</summary>
        public bool ApplyStaged(bool save = true)
        {
            if (_staged == null) return false;
            SettingsData staged = _staged;
            _staged = null;
            Apply(staged, save);
            return true;
        }

        /// <summary>Drops the staged candidate; Current is untouched. False when nothing was staged.</summary>
        public bool RevertStaged()
        {
            if (_staged == null) return false;
            _staged = null;
            return true;
        }

        /// <summary>Resets one or more sections to defaults and applies.</summary>
        public SettingsSection RestoreDefaults(SettingsSection sections, bool save = true)
        {
            SettingsData next = Clone(_current);
            SettingsData defaults = CreateDefaults();
            if ((sections & SettingsSection.Display) != 0) next.display = defaults.display;
            if ((sections & SettingsSection.Camera) != 0) next.camera = defaults.camera;
            if ((sections & SettingsSection.Controls) != 0) next.controls = defaults.controls;
            if ((sections & SettingsSection.Audio) != 0) next.audio = defaults.audio;
            if ((sections & SettingsSection.Accessibility) != 0) next.accessibility = defaults.accessibility;
            return Apply(next, save);
        }

        private void Raise(SettingsSection sections)
        {
            Action<SettingsData, SettingsSection> handler = Changed;
            if (handler != null)
            {
                try { handler(_current, sections); }
                catch (Exception e) { Debug.LogWarning(Tag + " settings Changed handler threw: " + e.Message); }
            }
            if (_publisher != null)
            {
                long tick = _clock != null ? _clock.Tick : 0L;
                _publisher.Publish(new SettingsChanged(tick, sections, _revision));
            }
        }

        // ---------------------------------------------------------------- pure helpers (EditMode-testable)

        public static SettingsData CreateDefaults()
        {
            SettingsData d = new SettingsData();
            d.version = SettingsVersion;
            return d;
        }

        public static string ToJson(SettingsData data)
        {
            return JsonUtility.ToJson(data, true);
        }

        public static SettingsData Clone(SettingsData data)
        {
            if (data == null) return null;
            SettingsData copy = JsonUtility.FromJson<SettingsData>(JsonUtility.ToJson(data, false));
            copy.NormalizeSections();
            return copy;
        }

        public static bool TryParse(string json, out SettingsData data, out string problem)
        {
            data = null;
            problem = null;
            if (string.IsNullOrWhiteSpace(json)) { problem = "empty file"; return false; }
            try
            {
                data = JsonUtility.FromJson<SettingsData>(json);
            }
            catch (Exception e)
            {
                problem = e.GetType().Name + ": " + e.Message;
                return false;
            }
            if (data == null) { problem = "not a SettingsData object"; return false; }
            return true;
        }

        /// <summary>Forward migration to <see cref="SettingsVersion"/>; null with a reason for newer/unknown versions (file left alone by callers).</summary>
        public static SettingsData Migrate(SettingsData data, out string problem)
        {
            problem = null;
            if (data == null) { problem = "null"; return null; }
            int guard = 0;
            while (data.version < SettingsVersion)
            {
                switch (data.version)
                {
                    case 0:
                        // unversioned prototype/hand-edited file: fill missing sections, clamp, stamp v1
                        data.ClampRanges();
                        data.version = 1;
                        break;
                    default:
                        problem = "no migration from v" + data.version + "; refusing to guess";
                        return null;
                }
                if (++guard > MigrationGuard) { problem = "migration chain does not terminate"; return null; }
            }
            if (data.version > SettingsVersion)
            {
                problem = "file is v" + data.version + ", this build reads v" + SettingsVersion;
                return null;
            }
            data.ClampRanges();
            return data;
        }

        /// <summary>Sections whose serialized form differs between two documents (null counts as defaults).</summary>
        public static SettingsSection Diff(SettingsData a, SettingsData b)
        {
            if (a == null) a = CreateDefaults();
            if (b == null) b = CreateDefaults();
            a.NormalizeSections();
            b.NormalizeSections();
            SettingsSection s = SettingsSection.None;
            if (JsonUtility.ToJson(a.display) != JsonUtility.ToJson(b.display)) s |= SettingsSection.Display;
            if (JsonUtility.ToJson(a.camera) != JsonUtility.ToJson(b.camera)) s |= SettingsSection.Camera;
            if (JsonUtility.ToJson(a.controls) != JsonUtility.ToJson(b.controls)) s |= SettingsSection.Controls;
            if (JsonUtility.ToJson(a.audio) != JsonUtility.ToJson(b.audio)) s |= SettingsSection.Audio;
            if (JsonUtility.ToJson(a.accessibility) != JsonUtility.ToJson(b.accessibility)) s |= SettingsSection.Accessibility;
            return s;
        }
    }
}
