// Bellwrought.Bosses — BALANCE.md-backed framework constants as data (task: "90/160 caps as data-checked constants read from a
// BALANCE-backed ScriptableObject, not literals in logic"; D-012 heal-punish caps; A4 §4.3 factors). One asset:
// Assets/Bellwrought/Data/Bosses/BossBalance.asset (generated). Every number here is a starting value (BALANCE.md §9 change log).
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>
    /// The framework reads this once at load into <see cref="BrainTuning"/> (pure struct) and <see cref="ProjectileBudget"/>.
    /// <see cref="Defaults"/> holds the BALANCE.md values the generator writes and the EditMode test compares against the ledger.
    /// </summary>
    [CreateAssetMenu(menuName = "Bellwrought/Bosses/Boss Balance", fileName = "BossBalance")]
    public sealed class BossBalanceDefinition : ScriptableObject
    {
        [Header("Projectiles (BALANCE §7 Veyr row; spec §15.9)")]
        [Tooltip("No ordinary boss exceeds this many live hostile projectiles.")]
        public int projectileNormalCap = Defaults.ProjectileNormalCap;
        [Tooltip("Veyr's controlled peak, reachable only by patterns tagged usesPeakBudget.")]
        public int projectilePeakCap = Defaults.ProjectilePeakCap;

        [Header("Break (BALANCE §4)")]
        [Tooltip("Break begins to recover after this many seconds without Break damage.")]
        public float breakRecoveryDelaySeconds = Defaults.BreakRecoveryDelaySeconds;
        [Tooltip("Lower bound of the per-boss punish window.")]
        public float breakPunishMinSeconds = Defaults.BreakPunishMinSeconds;
        [Tooltip("Upper bound of the per-boss punish window.")]
        public float breakPunishMaxSeconds = Defaults.BreakPunishMaxSeconds;

        [Header("Heal punish (D-012)")]
        [Tooltip("The first heal of an attempt is never punished.")]
        public bool healPunishFirstHealExempt = Defaults.HealPunishFirstHealExempt;
        [Tooltip("Never twice within this many seconds (HealPunish tag cooldown).")]
        public float healPunishMinIntervalSeconds = Defaults.HealPunishMinIntervalSeconds;
        [Tooltip("Eligibility window start after the drink animation began (one readable beat, A4).")]
        public float healPunishWindowStartSeconds = Defaults.HealPunishWindowStartSeconds;
        [Tooltip("Eligibility window end = Phial use duration (BALANCE §4).")]
        public float healPunishWindowEndSeconds = Defaults.HealPunishWindowEndSeconds;

        [Header("Selection weights (A4 §4.3, starting values)")]
        public float sameGroupWeightFactor = Defaults.SameGroupWeightFactor;
        public float previousTwoWeightFactor = Defaults.PreviousTwoWeightFactor;
        public float healPunishWeightFactor = Defaults.HealPunishWeightFactor;
        public int guardStreakThreshold = Defaults.GuardStreakThreshold;
        public float guardStreakWeightFactor = Defaults.GuardStreakWeightFactor;
        public float retreatDistanceThresholdMetres = Defaults.RetreatDistanceThresholdMetres;
        public float retreatWeightFactor = Defaults.RetreatWeightFactor;
        public float huggingSecondsThreshold = Defaults.HuggingSecondsThreshold;
        public float huggingWeightFactor = Defaults.HuggingWeightFactor;
        public float antiIdleWeightFactor = Defaults.AntiIdleWeightFactor;
        public float antiIdleHardStopFactor = Defaults.AntiIdleHardStopFactor;
        [Tooltip("Weight at the edge of a distance band; 1.0 inside the core band.")]
        public float distanceBandEdgeWeight = Defaults.DistanceBandEdgeWeight;
        [Tooltip("Fraction of the band on each side that tapers toward the edge weight.")]
        public float distanceBandTaperFraction = Defaults.DistanceBandTaperFraction;
        [Tooltip("Idle-relaxed cooldown: a GapCloser/RangedPressure branch may be picked once this fraction of its cooldown remains.")]
        public float idleRelaxedCooldownFraction = Defaults.IdleRelaxedCooldownFraction;

        [Header("Pacing (A4 §1.2, §4.3)")]
        public float decisionIntervalSeconds = Defaults.DecisionIntervalSeconds;
        public float repositionTimeoutSeconds = Defaults.RepositionTimeoutSeconds;
        public float minNeutralGapSeconds = Defaults.MinNeutralGapSeconds;
        public float postTransitionNeutralSeconds = Defaults.PostTransitionNeutralSeconds;

        [Header("Duo (spec §19.4; F3 consumes)")]
        public float duoMinHandoffIntervalSeconds = Defaults.DuoMinHandoffIntervalSeconds;
        public float duoBreakGraceSeconds = Defaults.DuoBreakGraceSeconds;

        /// <summary>BALANCE.md starting values. The EditMode test BossBalanceTests parses Docs/BALANCE.md and compares.</summary>
        public static class Defaults
        {
            public const int ProjectileNormalCap = 90;
            public const int ProjectilePeakCap = 160;
            public const float BreakRecoveryDelaySeconds = 3.0f;
            public const float BreakPunishMinSeconds = 2.0f;
            public const float BreakPunishMaxSeconds = 3.5f;
            public const bool HealPunishFirstHealExempt = true;
            public const float HealPunishMinIntervalSeconds = 20f;
            public const float HealPunishWindowStartSeconds = 0.10f;
            public const float HealPunishWindowEndSeconds = 1.15f;
            public const float SameGroupWeightFactor = 0.35f;
            public const float PreviousTwoWeightFactor = 0.5f;
            public const float HealPunishWeightFactor = 3.0f;
            public const int GuardStreakThreshold = 2;
            public const float GuardStreakWeightFactor = 1.8f;
            public const float RetreatDistanceThresholdMetres = 3.0f;
            public const float RetreatWeightFactor = 1.5f;
            public const float HuggingSecondsThreshold = 2.5f;
            public const float HuggingWeightFactor = 1.6f;
            public const float AntiIdleWeightFactor = 2.5f;
            public const float AntiIdleHardStopFactor = 1.5f;
            public const float DistanceBandEdgeWeight = 0.5f;
            public const float DistanceBandTaperFraction = 0.2f;
            public const float IdleRelaxedCooldownFraction = 0.5f;
            public const float DecisionIntervalSeconds = 0.10f;
            public const float RepositionTimeoutSeconds = 1.2f;
            public const float MinNeutralGapSeconds = 0.35f;
            public const float PostTransitionNeutralSeconds = 0.5f;
            public const float DuoMinHandoffIntervalSeconds = 1.2f;
            public const float DuoBreakGraceSeconds = 0.55f;
        }

        /// <summary>Pure copy for the brain (no UnityEngine.Object on the selection path).</summary>
        public BrainTuning ToBrainTuning()
        {
            return new BrainTuning(
                sameGroupWeightFactor, previousTwoWeightFactor, healPunishWeightFactor,
                guardStreakThreshold, guardStreakWeightFactor,
                retreatDistanceThresholdMetres, retreatWeightFactor,
                huggingSecondsThreshold, huggingWeightFactor,
                antiIdleWeightFactor, antiIdleHardStopFactor,
                distanceBandEdgeWeight, distanceBandTaperFraction, idleRelaxedCooldownFraction,
                Sim.TicksFromSeconds(healPunishWindowStartSeconds), Sim.TicksFromSeconds(healPunishWindowEndSeconds),
                Sim.TicksFromSeconds(healPunishMinIntervalSeconds), healPunishFirstHealExempt);
        }

        public BossPacing ToPacing()
        {
            return new BossPacing(
                Sim.TicksFromSeconds(decisionIntervalSeconds), Sim.TicksFromSeconds(repositionTimeoutSeconds),
                Sim.TicksFromSeconds(minNeutralGapSeconds), Sim.TicksFromSeconds(postTransitionNeutralSeconds));
        }

        /// <summary>Data check: the asset must still say what BALANCE.md says. Returns the number of problems appended.</summary>
        public int Validate(List<string> problems)
        {
            int before = problems.Count;
            if (projectileNormalCap != Defaults.ProjectileNormalCap) problems.Add(name + ": projectileNormalCap " + projectileNormalCap + " != BALANCE " + Defaults.ProjectileNormalCap);
            if (projectilePeakCap != Defaults.ProjectilePeakCap) problems.Add(name + ": projectilePeakCap " + projectilePeakCap + " != BALANCE " + Defaults.ProjectilePeakCap);
            if (projectilePeakCap < projectileNormalCap) problems.Add(name + ": peak cap below normal cap");
            if (!Mathf.Approximately(breakRecoveryDelaySeconds, Defaults.BreakRecoveryDelaySeconds)) problems.Add(name + ": breakRecoveryDelaySeconds " + breakRecoveryDelaySeconds + " != BALANCE " + Defaults.BreakRecoveryDelaySeconds);
            if (breakPunishMinSeconds <= 0f || breakPunishMaxSeconds < breakPunishMinSeconds) problems.Add(name + ": Break punish window bounds invalid");
            if (healPunishMinIntervalSeconds <= 0f) problems.Add(name + ": healPunishMinIntervalSeconds must be > 0 (D-012: 20 s)");
            if (healPunishWindowStartSeconds < 0f || healPunishWindowEndSeconds <= healPunishWindowStartSeconds) problems.Add(name + ": heal-punish window invalid");
            if (sameGroupWeightFactor <= 0f || sameGroupWeightFactor > 1f) problems.Add(name + ": sameGroupWeightFactor must be in (0,1]");
            if (previousTwoWeightFactor <= 0f || previousTwoWeightFactor > 1f) problems.Add(name + ": previousTwoWeightFactor must be in (0,1]");
            if (distanceBandEdgeWeight <= 0f || distanceBandEdgeWeight > 1f) problems.Add(name + ": distanceBandEdgeWeight must be in (0,1]");
            if (distanceBandTaperFraction < 0f || distanceBandTaperFraction > 0.5f) problems.Add(name + ": distanceBandTaperFraction must be in [0,0.5]");
            if (idleRelaxedCooldownFraction < 0f || idleRelaxedCooldownFraction > 1f) problems.Add(name + ": idleRelaxedCooldownFraction must be in [0,1]");
            if (decisionIntervalSeconds <= 0f) problems.Add(name + ": decisionIntervalSeconds must be > 0");
            if (duoMinHandoffIntervalSeconds < 1.2f) problems.Add(name + ": duoMinHandoffIntervalSeconds below the spec floor 1.2 s");
            return problems.Count - before;
        }
    }

    /// <summary>Everything <see cref="BossBrain"/> needs besides the snapshot and the pool. Built from <see cref="BossBalanceDefinition"/>; tests construct it directly.</summary>
    public readonly struct BrainTuning
    {
        public readonly float SameGroupWeightFactor;
        public readonly float PreviousTwoWeightFactor;
        public readonly float HealPunishWeightFactor;
        public readonly int GuardStreakThreshold;
        public readonly float GuardStreakWeightFactor;
        public readonly float RetreatDistanceThresholdMetres;
        public readonly float RetreatWeightFactor;
        public readonly float HuggingSecondsThreshold;
        public readonly float HuggingWeightFactor;
        public readonly float AntiIdleWeightFactor;
        public readonly float AntiIdleHardStopFactor;
        public readonly float DistanceBandEdgeWeight;
        public readonly float DistanceBandTaperFraction;
        public readonly float IdleRelaxedCooldownFraction;
        public readonly int HealPunishWindowStartTicks;
        public readonly int HealPunishWindowEndTicks;
        public readonly int HealPunishMinIntervalTicks;
        public readonly bool HealPunishFirstHealExempt;

        public BrainTuning(float sameGroupWeightFactor, float previousTwoWeightFactor, float healPunishWeightFactor,
            int guardStreakThreshold, float guardStreakWeightFactor,
            float retreatDistanceThresholdMetres, float retreatWeightFactor,
            float huggingSecondsThreshold, float huggingWeightFactor,
            float antiIdleWeightFactor, float antiIdleHardStopFactor,
            float distanceBandEdgeWeight, float distanceBandTaperFraction, float idleRelaxedCooldownFraction,
            int healPunishWindowStartTicks, int healPunishWindowEndTicks, int healPunishMinIntervalTicks, bool healPunishFirstHealExempt)
        {
            SameGroupWeightFactor = sameGroupWeightFactor; PreviousTwoWeightFactor = previousTwoWeightFactor; HealPunishWeightFactor = healPunishWeightFactor;
            GuardStreakThreshold = guardStreakThreshold; GuardStreakWeightFactor = guardStreakWeightFactor;
            RetreatDistanceThresholdMetres = retreatDistanceThresholdMetres; RetreatWeightFactor = retreatWeightFactor;
            HuggingSecondsThreshold = huggingSecondsThreshold; HuggingWeightFactor = huggingWeightFactor;
            AntiIdleWeightFactor = antiIdleWeightFactor; AntiIdleHardStopFactor = antiIdleHardStopFactor;
            DistanceBandEdgeWeight = distanceBandEdgeWeight; DistanceBandTaperFraction = distanceBandTaperFraction; IdleRelaxedCooldownFraction = idleRelaxedCooldownFraction;
            HealPunishWindowStartTicks = healPunishWindowStartTicks; HealPunishWindowEndTicks = healPunishWindowEndTicks;
            HealPunishMinIntervalTicks = healPunishMinIntervalTicks; HealPunishFirstHealExempt = healPunishFirstHealExempt;
        }

        /// <summary>BALANCE.md starting values without an asset (tests, offline tools).</summary>
        public static BrainTuning FromDefaults()
        {
            return new BrainTuning(
                BossBalanceDefinition.Defaults.SameGroupWeightFactor, BossBalanceDefinition.Defaults.PreviousTwoWeightFactor, BossBalanceDefinition.Defaults.HealPunishWeightFactor,
                BossBalanceDefinition.Defaults.GuardStreakThreshold, BossBalanceDefinition.Defaults.GuardStreakWeightFactor,
                BossBalanceDefinition.Defaults.RetreatDistanceThresholdMetres, BossBalanceDefinition.Defaults.RetreatWeightFactor,
                BossBalanceDefinition.Defaults.HuggingSecondsThreshold, BossBalanceDefinition.Defaults.HuggingWeightFactor,
                BossBalanceDefinition.Defaults.AntiIdleWeightFactor, BossBalanceDefinition.Defaults.AntiIdleHardStopFactor,
                BossBalanceDefinition.Defaults.DistanceBandEdgeWeight, BossBalanceDefinition.Defaults.DistanceBandTaperFraction, BossBalanceDefinition.Defaults.IdleRelaxedCooldownFraction,
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.HealPunishWindowStartSeconds), Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.HealPunishWindowEndSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.HealPunishMinIntervalSeconds), BossBalanceDefinition.Defaults.HealPunishFirstHealExempt);
        }
    }

    /// <summary>State-machine pacing in ticks (A4 §1.2/§4.3 starting values).</summary>
    public readonly struct BossPacing
    {
        public readonly int DecisionIntervalTicks;
        public readonly int RepositionTimeoutTicks;
        public readonly int MinNeutralGapTicks;
        public readonly int PostTransitionNeutralTicks;

        public BossPacing(int decisionIntervalTicks, int repositionTimeoutTicks, int minNeutralGapTicks, int postTransitionNeutralTicks)
        {
            DecisionIntervalTicks = decisionIntervalTicks < 1 ? 1 : decisionIntervalTicks;
            RepositionTimeoutTicks = repositionTimeoutTicks;
            MinNeutralGapTicks = minNeutralGapTicks;
            PostTransitionNeutralTicks = postTransitionNeutralTicks;
        }

        public static BossPacing FromDefaults()
        {
            return new BossPacing(
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.DecisionIntervalSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RepositionTimeoutSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.MinNeutralGapSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.PostTransitionNeutralSeconds));
        }
    }
}
