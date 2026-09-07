// Bellwrought.Bosses.Morrowfang — the encounter's side of progression: what a clear writes into the save so the hub can
// unlock the next doors (§14.3). Pure data handling; no scene, no UI, no hub knowledge.
//
// The handshake with the hub agent is deliberately narrow and is stated in the C2 report: the hub reads
// SaveData.bossesDefeated for the boss id "morrowfang". Nothing here invents a door id, because the hub owns door names.
// Practice attempts never reach this class (the arena root only reports a clear from a real, non-practice attempt) —
// spec §15.11 "does not set a boss clear".
using System;
using System.Collections.Generic;
using Bellwrought.Core;

namespace Bellwrought.Bosses.Morrowfang
{
    /// <summary>One finished attempt, as the encounter observed it. Immutable.</summary>
    public readonly struct MorrowfangAttemptResult
    {
        public readonly bool Cleared;
        public readonly int HighestPhaseReached;
        public readonly float Seconds;
        public readonly float DamageTaken;
        public readonly int PhialsUsed;
        public readonly int Breaks;
        public readonly int PerfectGuards;
        public readonly string Weapon;
        public readonly string Difficulty;
        /// <summary>Practice attempts are recorded separately and never set a clear (§15.11).</summary>
        public readonly bool Practice;

        public MorrowfangAttemptResult(bool cleared, int highestPhaseReached, float seconds, float damageTaken, int phialsUsed,
            int breaks, int perfectGuards, string weapon, string difficulty, bool practice)
        {
            Cleared = cleared; HighestPhaseReached = highestPhaseReached; Seconds = seconds; DamageTaken = damageTaken;
            PhialsUsed = phialsUsed; Breaks = breaks; PerfectGuards = perfectGuards;
            Weapon = weapon ?? ""; Difficulty = string.IsNullOrEmpty(difficulty) ? "Standard" : difficulty;
            Practice = practice;
        }
    }

    /// <summary>
    /// Accumulates Morrowfang attempts and folds them into <see cref="SaveData"/> when the save service asks. Registering
    /// it is the arena root's job; the save service owns when a write happens.
    /// </summary>
    public sealed class MorrowfangProgress : ISaveParticipant
    {
        private readonly List<MorrowfangAttemptResult> _pending = new List<MorrowfangAttemptResult>(4);
        private bool _clearedThisSession;
        private int _highestPhaseSeen = 1;

        public bool ClearedThisSession => _clearedThisSession;
        public int HighestPhaseSeen => _highestPhaseSeen;
        public int PendingCount => _pending.Count;

        /// <summary>Called once per finished attempt. Practice attempts count for phase reach only.</summary>
        public void RecordAttempt(in MorrowfangAttemptResult result)
        {
            if (result.HighestPhaseReached > _highestPhaseSeen) _highestPhaseSeen = result.HighestPhaseReached;
            if (result.Cleared && !result.Practice) _clearedThisSession = true;
            _pending.Add(result);
        }

        public void ClearPending()
        {
            _pending.Clear();
        }

        // ---------------------------------------------------------------- ISaveParticipant

        public void WriteSave(SaveData data)
        {
            if (data == null) return;
            data.NormalizeCollections();

            // Phase reach: unlocks Practice for that phase (§15.11) whether or not the attempt was a clear.
            SetPhaseReached(data, MorrowfangIds.BossId, _highestPhaseSeen);

            for (int i = 0; i < _pending.Count; i++)
            {
                MorrowfangAttemptResult r = _pending[i];
                if (r.Practice) continue;                       // practice records live elsewhere (§15.11)
                SaveData.BossRecord record = FindOrAddRecord(data, MorrowfangIds.BossId, r.Weapon, r.Difficulty);
                record.attempts++;
                if (!r.Cleared) continue;

                record.clears++;
                if (string.IsNullOrEmpty(record.firstClearUtc)) record.firstClearUtc = DateTime.UtcNow.ToString("o");
                if (record.bestSeconds < 0f || r.Seconds < record.bestSeconds) record.bestSeconds = r.Seconds;
                if (record.bestDamageTaken < 0f || r.DamageTaken < record.bestDamageTaken) record.bestDamageTaken = r.DamageTaken;
                if (record.bestPhialsUsed < 0 || r.PhialsUsed < record.bestPhialsUsed) record.bestPhialsUsed = r.PhialsUsed;
                if (r.Breaks > record.bestBreaks) record.bestBreaks = r.Breaks;
                if (r.PerfectGuards > record.bestPerfectGuards) record.bestPerfectGuards = r.PerfectGuards;

                if (!data.bossesDefeated.Contains(MorrowfangIds.BossId)) data.bossesDefeated.Add(MorrowfangIds.BossId);
            }
            _pending.Clear();
        }

        public void ReadSave(SaveData data)
        {
            if (data == null) return;
            data.NormalizeCollections();
            _clearedThisSession = data.bossesDefeated.Contains(MorrowfangIds.BossId);
            _highestPhaseSeen = 1;
            for (int i = 0; i < data.phasesReached.Count; i++)
            {
                SaveData.PhaseReached p = data.phasesReached[i];
                if (p != null && p.bossId == MorrowfangIds.BossId && p.phase > _highestPhaseSeen) _highestPhaseSeen = p.phase;
            }
        }

        // ---------------------------------------------------------------- helpers (no LINQ; save writes are rare but allocation-free is cheap)

        public static void SetPhaseReached(SaveData data, string bossId, int phase)
        {
            for (int i = 0; i < data.phasesReached.Count; i++)
            {
                SaveData.PhaseReached p = data.phasesReached[i];
                if (p == null || p.bossId != bossId) continue;
                if (phase > p.phase) p.phase = phase;
                return;
            }
            data.phasesReached.Add(new SaveData.PhaseReached { bossId = bossId, phase = phase });
        }

        public static SaveData.BossRecord FindOrAddRecord(SaveData data, string bossId, string weapon, string difficulty)
        {
            for (int i = 0; i < data.records.Count; i++)
            {
                SaveData.BossRecord r = data.records[i];
                if (r != null && r.bossId == bossId && r.weapon == weapon && r.difficulty == difficulty) return r;
            }
            SaveData.BossRecord added = new SaveData.BossRecord { bossId = bossId, weapon = weapon, difficulty = difficulty, bestSeconds = -1f, bestDamageTaken = -1f, bestPhialsUsed = -1 };
            data.records.Add(added);
            return added;
        }

        /// <summary>The hub's question, answered from the save alone: has Morrowfang been cleared?</summary>
        public static bool IsCleared(SaveData data)
        {
            if (data == null || data.bossesDefeated == null) return false;
            return data.bossesDefeated.Contains(MorrowfangIds.BossId);
        }
    }
}
