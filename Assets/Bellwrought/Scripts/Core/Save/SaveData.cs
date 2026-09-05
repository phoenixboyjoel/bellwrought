// Bellwrought.Core — the persisted progress document (spec §27.5; A6 §7.6 `vessel.json`).
// JsonUtility rules (studio card unity/save-versioned-json): [Serializable] classes, public fields, List<T> of such classes,
// no Dictionary, no properties, no polymorphism. `version` has NO initializer on purpose: a file without the field must
// deserialize as 0 (unversioned) so the migration can see it; SaveService stamps the current version on every write.
using System;
using System.Collections.Generic;

namespace Bellwrought.Core
{
    [Serializable]
    public sealed class SaveData
    {
        public int version;
        public string savedAtUtc = "";
        public string createdUtc = "";
        public int playtimeSeconds;

        /// <summary>WeaponId name (VigilBlade | GraveMaul | ThornGlaive); empty until the first selection.</summary>
        public string selectedWeapon = "";
        /// <summary>Boss ids in clear order (Morrowfang, DameAvel, …).</summary>
        public List<string> bossesDefeated = new List<string>();
        public List<string> doorsUnlocked = new List<string>();
        public List<PhaseReached> phasesReached = new List<PhaseReached>();
        public List<BossRecord> records = new List<BossRecord>();
        public List<string> tutorialFlags = new List<string>();
        public bool pilgrimageUnlocked;
        public List<string> resonancesUnlocked = new List<string>();
        public List<string> vowsUnlocked = new List<string>();
        public List<PilgrimageRecord> pilgrimageRecords = new List<PilgrimageRecord>();
        /// <summary>Optional stretch unlock (seventh boss gate, §22); never set by Fencepost 1–4 code.</summary>
        public bool stretchUnlock;
        /// <summary>How many times New Vessel was confirmed (records survive it; progress does not).</summary>
        public int newVesselCount;

        /// <summary>Highest phase reached per boss (phases reached, §27.5).</summary>
        [Serializable]
        public sealed class PhaseReached
        {
            public string bossId = "";
            public int phase;
        }

        /// <summary>Best results per boss and weapon (records, §23.7; Rehearsal results carry the label).</summary>
        [Serializable]
        public sealed class BossRecord
        {
            public string bossId = "";
            public string weapon = "";
            public string difficulty = "Standard";
            public int attempts;
            public int clears;
            public float bestSeconds = -1f;
            public float bestDamageTaken = -1f;
            public int bestPhialsUsed = -1;
            public int bestBreaks;
            public int bestPerfectGuards;
            public string firstClearUtc = "";
        }

        [Serializable]
        public sealed class PilgrimageRecord
        {
            public string mode = "";
            public string weapon = "";
            public List<string> vows = new List<string>();
            public List<string> resonances = new List<string>();
            public int bossesCleared;
            public float seconds;
            public bool completed;
            public string utc = "";
        }

        /// <summary>Replaces null collections (a hand-edited or partial file) so callers never null-check lists.</summary>
        public void NormalizeCollections()
        {
            if (savedAtUtc == null) savedAtUtc = "";
            if (createdUtc == null) createdUtc = "";
            if (selectedWeapon == null) selectedWeapon = "";
            if (bossesDefeated == null) bossesDefeated = new List<string>();
            if (doorsUnlocked == null) doorsUnlocked = new List<string>();
            if (phasesReached == null) phasesReached = new List<PhaseReached>();
            if (records == null) records = new List<BossRecord>();
            if (tutorialFlags == null) tutorialFlags = new List<string>();
            if (resonancesUnlocked == null) resonancesUnlocked = new List<string>();
            if (vowsUnlocked == null) vowsUnlocked = new List<string>();
            if (pilgrimageRecords == null) pilgrimageRecords = new List<PilgrimageRecord>();
            for (int i = 0; i < records.Count; i++)
            {
                BossRecord r = records[i];
                if (r == null) { records.RemoveAt(i); i--; continue; }
                if (r.bossId == null) r.bossId = "";
                if (r.weapon == null) r.weapon = "";
                if (string.IsNullOrEmpty(r.difficulty)) r.difficulty = "Standard";
                if (r.firstClearUtc == null) r.firstClearUtc = "";
            }
            for (int i = 0; i < phasesReached.Count; i++)
            {
                if (phasesReached[i] == null) { phasesReached.RemoveAt(i); i--; continue; }
                if (phasesReached[i].bossId == null) phasesReached[i].bossId = "";
            }
            for (int i = 0; i < pilgrimageRecords.Count; i++)
            {
                PilgrimageRecord p = pilgrimageRecords[i];
                if (p == null) { pilgrimageRecords.RemoveAt(i); i--; continue; }
                if (p.mode == null) p.mode = "";
                if (p.weapon == null) p.weapon = "";
                if (p.vows == null) p.vows = new List<string>();
                if (p.resonances == null) p.resonances = new List<string>();
                if (p.utc == null) p.utc = "";
            }
        }
    }
}
