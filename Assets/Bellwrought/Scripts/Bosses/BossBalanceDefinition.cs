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
        [Tooltip("Fallback neutral gap when no branch just ended (get-up, intro, a cancel that did not count as a use). "
            + "The gap after a branch comes from the PunishClass ladder below.")]
        public float minNeutralGapSeconds = Defaults.MinNeutralGapSeconds;
        public float postTransitionNeutralSeconds = Defaults.PostTransitionNeutralSeconds;

        [Header("The punish ladder (Wave G / G2; BALANCE §7.3)")]
        [Tooltip("Neutral gap the boss owes after a Light-punish branch. Derived: see BossPacing.NeutralGapTicksFor.")]
        public float neutralGapLightSeconds = Defaults.NeutralGapLightSeconds;
        public float neutralGapMediumSeconds = Defaults.NeutralGapMediumSeconds;
        public float neutralGapHeavySeconds = Defaults.NeutralGapHeavySeconds;
        public float neutralGapMajorSeconds = Defaults.NeutralGapMajorSeconds;
        [Tooltip("Committed branches after which the boss spends one rest beat circling instead of deciding. 0 disables the rest.")]
        public int restAfterConsecutiveBranches = Defaults.RestAfterConsecutiveBranches;
        [Tooltip("How long that rest beat lasts. Derived: the Mourning Phial is 1.15 s, so the rest is the window a heal fits in.")]
        public float restBeatSeconds = Defaults.RestBeatSeconds;
        [Header("The rest MENU (Wave H / H4; H-R3 R18/R19)")]
        [Tooltip("SHIPPING (true): the rest is a per-attack probability (BranchDefinition.restOdds) followed by a weighted "
            + "draw over the menu below - H-R3 R18/R19, datamined. MEASUREMENT CONTROL ARM (false): the Wave G "
            + "deterministic counter, restAfterConsecutiveBranches + restBeatSeconds. A before/after with no control arm "
            + "is a claim rather than a measurement, which is why the old mechanism is kept reachable instead of deleted.")]
        public bool restUsesPerAttackOdds = Defaults.RestUsesPerAttackOdds;
        [Tooltip("R19 NoAct: the rest fired and drew 'carry on'. The commonest entry, and the reason the menu is a "
            + "redistribution of neutral rather than an addition to it.")]
        public int restMenuNoActWeight = Defaults.RestMenuNoActWeight;
        [Tooltip("R19 BitWait: a brief hold in place.")]
        public int restMenuBitWaitWeight = Defaults.RestMenuBitWaitWeight;
        [Tooltip("R19 Backstep: one short hop back.")]
        public int restMenuBackstepWeight = Defaults.RestMenuBackstepWeight;
        [Tooltip("R19 BackAndSide: give ground and strafe.")]
        public int restMenuBackAndSideWeight = Defaults.RestMenuBackAndSideWeight;
        [Tooltip("R19 Back: straight back to the resting band.")]
        public int restMenuBackWeight = Defaults.RestMenuBackWeight;
        [Tooltip("GOAL_COMMON_Wait, datamined at 0.5 s (H-R3 rest-beat table, [DATA]).")]
        public float restBitWaitSeconds = Defaults.RestBitWaitSeconds;
        [Tooltip("One boss step back. Derived per boss as bodyRadius / moveSpeed; the value here is Morrowfang's (1.1 / 4.2).")]
        public float restBackstepSeconds = Defaults.RestBackstepSeconds;
        [Tooltip("GOAL_COMMON_SidewayMove, shortest datamined goal life (H-R3 rest-beat table, [DATA]).")]
        public float restBackAndSideSeconds = Defaults.RestBackAndSideSeconds;
        [Tooltip("GOAL_COMMON_LeaveTarget, the floor of its datamined rand_float(2,4) (H-R3 rest-beat table, [DATA]).")]
        public float restBackSeconds = Defaults.RestBackSeconds;

        [Tooltip("MEASUREMENT CONTROL ARM, not a tuning knob. True (shipping) re-arms a branch's cooldown from the tick it "
            + "ENDS; false reproduces the pre-Wave-G behaviour where the cooldown ran from the commit tick and the branch's "
            + "own duration ate it. Only MorrowfangDanceTests' before-arm sets it false, and an EditMode test pins the "
            + "shipping configuration to true.")]
        public bool cooldownArmsAtRecoveryEnd = Defaults.CooldownArmsAtRecoveryEnd;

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
            // ---- Wave G / G2 punish ladder. Every one of these is derived in BossPacing.NeutralGapTicksFor; the two
            //      that are a CHOICE inside a derived range say so there and in BALANCE §7.3.
            public const float NeutralGapLightSeconds = 0.20f;
            public const float NeutralGapMediumSeconds = 0.40f;
            public const float NeutralGapHeavySeconds = 0.70f;
            public const float NeutralGapMajorSeconds = 1.00f;
            public const int RestAfterConsecutiveBranches = 3;
            public const float RestBeatSeconds = 1.20f;
            // ---- Wave H / H4 rest menu. THE DURATIONS ARE DATAMINED; THE WEIGHTS ARE MINE AND ARE DERIVED, and the
            //      difference is stated rather than blurred. H-R3's rest-beat table reads GOAL_COMMON_Wait 0.5 s,
            //      GOAL_COMMON_SidewayMove 1/3/4/10 s and GOAL_COMMON_LeaveTarget rand_float(2,4) s; the three entries
            //      below take 0.5, the shortest SidewayMove, and the floor of LeaveTarget. Backstep is ours: one boss
            //      step is bodyRadius / moveSpeed = 1.1 / 4.2 = 0.262 s, so no new magnitude enters the fight.
            //
            //      THE WEIGHTS ARE CHOSEN SO THE MENU IS A REDISTRIBUTION AND NOT A SLOWDOWN. Wave G's mechanism added
            //      one 1.20 s rest every 3 branches = 0.400 s of neutral per branch. These weights, with restOdds 100,
            //      give an expectation of
            //          (45*0 + 25*0.500 + 15*0.262 + 10*1.000 + 5*2.000) / 100 = 0.364 s per branch,
            //      i.e. 91% of what they replace - inside a tenth of the old mean, with a distribution that runs from
            //      0.000 s to 2.000 s instead of being 1.200 s or nothing. That is the whole point: Wave G's own rule
            //      is that an improved mean proves nothing and the distribution is the measurement.
            public const bool RestUsesPerAttackOdds = true;
            public const int RestMenuNoActWeight = 45;
            public const int RestMenuBitWaitWeight = 25;
            public const int RestMenuBackstepWeight = 15;
            public const int RestMenuBackAndSideWeight = 10;
            public const int RestMenuBackWeight = 5;
            public const float RestBitWaitSeconds = 0.50f;
            public const float RestBackstepSeconds = 0.262f;
            public const float RestBackAndSideSeconds = 1.00f;
            public const float RestBackSeconds = 2.00f;
            public const bool CooldownArmsAtRecoveryEnd = true;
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
                Sim.TicksFromSeconds(minNeutralGapSeconds), Sim.TicksFromSeconds(postTransitionNeutralSeconds),
                Sim.TicksFromSeconds(neutralGapLightSeconds), Sim.TicksFromSeconds(neutralGapMediumSeconds),
                Sim.TicksFromSeconds(neutralGapHeavySeconds), Sim.TicksFromSeconds(neutralGapMajorSeconds),
                restAfterConsecutiveBranches, Sim.TicksFromSeconds(restBeatSeconds), cooldownArmsAtRecoveryEnd,
                new RestMenu(restUsesPerAttackOdds,
                    restMenuNoActWeight, restMenuBitWaitWeight, restMenuBackstepWeight, restMenuBackAndSideWeight, restMenuBackWeight,
                    Sim.TicksFromSeconds(restBitWaitSeconds), Sim.TicksFromSeconds(restBackstepSeconds),
                    Sim.TicksFromSeconds(restBackAndSideSeconds), Sim.TicksFromSeconds(restBackSeconds)));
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
            // The ladder must stay a LADDER. A punish class that owed the player no more neutral than the class below
            // it would be the defect Wave G opened on ("the punish is uniform"), reintroduced as data.
            if (neutralGapLightSeconds < 0f) problems.Add(name + ": neutralGapLightSeconds < 0");
            if (neutralGapMediumSeconds < neutralGapLightSeconds) problems.Add(name + ": Medium owes less neutral than Light; the punish ladder is not a ladder");
            if (neutralGapHeavySeconds < neutralGapMediumSeconds) problems.Add(name + ": Heavy owes less neutral than Medium; the punish ladder is not a ladder");
            if (neutralGapMajorSeconds < neutralGapHeavySeconds) problems.Add(name + ": Major owes less neutral than Heavy; the punish ladder is not a ladder");
            if (restAfterConsecutiveBranches < 0) problems.Add(name + ": restAfterConsecutiveBranches < 0");
            if (restAfterConsecutiveBranches > 0 && restBeatSeconds <= 0f) problems.Add(name + ": a rest beat of zero seconds is not a rest");
            int menuTotal = restMenuNoActWeight + restMenuBitWaitWeight + restMenuBackstepWeight + restMenuBackAndSideWeight + restMenuBackWeight;
            if (restMenuNoActWeight < 0 || restMenuBitWaitWeight < 0 || restMenuBackstepWeight < 0 || restMenuBackAndSideWeight < 0 || restMenuBackWeight < 0)
                problems.Add(name + ": a rest-menu weight is negative");
            if (restUsesPerAttackOdds && menuTotal <= 0)
                problems.Add(name + ": the rest menu has no weight at all, so every rest would resolve to nothing; that is the rest beat deleted, wearing a menu's clothes");
            if (restBitWaitSeconds < 0f || restBackstepSeconds < 0f || restBackAndSideSeconds < 0f || restBackSeconds < 0f)
                problems.Add(name + ": a rest-menu duration is negative");
            // The menu must stay a LADDER of costs for the same reason the punish gaps do: if "back off" were cheaper
            // than "wait a moment" the menu would have three names for one beat.
            if (restBackSeconds < restBackAndSideSeconds) problems.Add(name + ": Back is shorter than BackAndSide; the rest menu is not a ladder");
            if (restBackAndSideSeconds < restBitWaitSeconds) problems.Add(name + ": BackAndSide is shorter than BitWait; the rest menu is not a ladder");
            if (!restUsesPerAttackOdds) problems.Add(name + ": restUsesPerAttackOdds is false. That is the measurement CONTROL ARM (Wave G's deterministic every-third-branch counter); no shipping asset may carry it");
            if (!cooldownArmsAtRecoveryEnd) problems.Add(name + ": cooldownArmsAtRecoveryEnd is false. That is the measurement CONTROL arm (pre-Wave-G arming, where a branch's own duration ate its own cooldown); no shipping asset may carry it");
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

    /// <summary>State-machine pacing in ticks (A4 §1.2/§4.3 starting values, plus the Wave G punish ladder).</summary>
    public readonly struct BossPacing
    {
        public readonly int DecisionIntervalTicks;
        public readonly int RepositionTimeoutTicks;
        /// <summary>Fallback gap when no branch just ended. The gap AFTER a branch comes from <see cref="NeutralGapTicksFor"/>.</summary>
        public readonly int MinNeutralGapTicks;
        public readonly int PostTransitionNeutralTicks;
        public readonly int NeutralGapLightTicks;
        public readonly int NeutralGapMediumTicks;
        public readonly int NeutralGapHeavyTicks;
        public readonly int NeutralGapMajorTicks;
        /// <summary>Committed branches after which the boss rests once; 0 disables the rest beat.</summary>
        public readonly int RestAfterConsecutiveBranches;
        public readonly int RestBeatTicks;
        /// <summary>
        /// MEASUREMENT CONTROL ARM. True everywhere that ships. False reproduces the pre-Wave-G arming point, where the
        /// cooldown ran from the commit tick and a branch's own duration ate it; the before/after fixture needs that arm
        /// to be reachable, because a before/after with no control is a claim rather than a measurement (the same reason
        /// R-042's camera sweep carried one).
        /// </summary>
        public readonly bool CooldownArmsAtRecoveryEnd;
        /// <summary>Wave H / H4: the post-action spacing menu (H-R3 R19) and whether it is in use at all.</summary>
        public readonly RestMenu Rest;

        public BossPacing(int decisionIntervalTicks, int repositionTimeoutTicks, int minNeutralGapTicks, int postTransitionNeutralTicks,
            int neutralGapLightTicks = -1, int neutralGapMediumTicks = -1, int neutralGapHeavyTicks = -1, int neutralGapMajorTicks = -1,
            int restAfterConsecutiveBranches = -1, int restBeatTicks = -1, bool cooldownArmsAtRecoveryEnd = true,
            RestMenu rest = default)
        {
            CooldownArmsAtRecoveryEnd = cooldownArmsAtRecoveryEnd;
            // A caller that does not author the menu gets the BALANCE defaults, for the same reason the punish ladder
            // does: a default that silently means "no rest ever" is the dead-gate shape D-023 found twice.
            Rest = rest.Authored ? rest : RestMenu.FromDefaults();
            DecisionIntervalTicks = decisionIntervalTicks < 1 ? 1 : decisionIntervalTicks;
            RepositionTimeoutTicks = repositionTimeoutTicks;
            MinNeutralGapTicks = minNeutralGapTicks;
            PostTransitionNeutralTicks = postTransitionNeutralTicks;
            // A caller that does not author the ladder (an older hand-built runtime, a duo partner stub) gets the
            // BALANCE defaults rather than zero: a silent 0-tick gap IS the uniform punish, and a default that is
            // secretly "no gap at all" is the dead-gate shape D-023 found twice.
            NeutralGapLightTicks = neutralGapLightTicks >= 0 ? neutralGapLightTicks : Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapLightSeconds);
            NeutralGapMediumTicks = neutralGapMediumTicks >= 0 ? neutralGapMediumTicks : Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapMediumSeconds);
            NeutralGapHeavyTicks = neutralGapHeavyTicks >= 0 ? neutralGapHeavyTicks : Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapHeavySeconds);
            NeutralGapMajorTicks = neutralGapMajorTicks >= 0 ? neutralGapMajorTicks : Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapMajorSeconds);
            RestAfterConsecutiveBranches = restAfterConsecutiveBranches >= 0 ? restAfterConsecutiveBranches : BossBalanceDefinition.Defaults.RestAfterConsecutiveBranches;
            RestBeatTicks = restBeatTicks >= 0 ? restBeatTicks : Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBeatSeconds);
        }

        /// <summary>
        /// WAVE G / G2 - THE PUNISH LADDER, AND WHERE ITS NUMBERS COME FROM.
        ///
        /// <see cref="PunishClass"/> was authored on every branch and read by nothing on the pacing path, so every
        /// opening in the fight was the boss's own recovery plus one flat 0.35 s gap. With a 0.20 s human reaction that
        /// gives exactly one hit on every weapon at every range, every time - a punish that never varies, which teaches
        /// the player nothing. This is where the class starts to mean something: a Heavy or Major branch owes a longer
        /// NEUTRAL than a Light one.
        ///
        /// It is the gap and not the recovery that moves, and that is deliberate. §15.6 binds the recovery to the
        /// animation's own truth, and R-032's pin (Punish_WindowsAreShorterThanTheModelAssumed) re-derives the fight's
        /// recovery ceiling from the authored table on every run. The neutral gap is not animation: it is the hound
        /// standing, resettled, deciding. Lengthening it lengthens the opening without any attack lying about how long
        /// it takes to recover.
        ///
        /// THE COSTS THE LADDER IS BUILT ON, all read out of Data/Weapons/attacks.json at 60 Hz with one 0.20 s (12
        /// tick) reaction added, and all measured to the first tick a Dodge cancel is allowed - i.e. "landed AND out",
        /// not "started":
        ///
        ///   one light            Vigil  36 t (0.600 s)  Maul  49 t (0.817)  Glaive 35 t (0.580)
        ///   two lights           Vigil  59 t (0.983)    Maul  82 t (1.367)  Glaive 58 t (0.967)
        ///   one heavy            Vigil  62 t (1.033)    Maul  76 t (1.267)  Glaive 62 t (1.040)
        ///   three lights         Vigil  89 t (1.483)                        Glaive 88 t (1.467)
        ///   charged, min charge  Vigil  90 t (1.500)    Maul 108 t (1.800)
        ///   charged, full        Vigil 129 t (2.150)
        ///
        /// The reference weapon is the Vigil Blade: it is the starting weapon, the one CombatLabRig builds by default,
        /// and the one BALANCE's "competent clear" model is written against. The Maul buying one fewer hit per window is
        /// the Maul's identity (BALANCE §6.5), not a defect in the ladder.
        ///
        /// THE LADDER. Total opening = the branch's own terminal recovery R + this gap G.
        ///
        ///   Light  (snap R 0.583, circle R 0.750) - must fit ONE light and must NOT fit two.
        ///          Derived range G in [1, 23] t. CHOSEN 12 t (0.200 s), one reaction quantum. Totals 47 t and 57 t:
        ///          one Vigil light (36 t) fits on both; two (59 t) fit on neither, by 2 ticks on the circle. The
        ///          "don't you dare" beat, and the boundary is real rather than nearly real.
        ///   Medium (rake-bite R 0.820, rake R 0.850, reversal R 0.900) - must fit two lights OR one heavy, not three.
        ///          Derived range G in [13, 39] t. CHOSEN 24 t (0.400 s), two reaction quanta. Totals 73-78 t: two
        ///          Vigil lights (59 t) and a Vigil heavy (62 t) fit; three lights (89 t) do not; a Maul heavy (76 t)
        ///          fits only on the longest of the three, which is the Maul player's read to make.
        ///   Heavy  (rush R 1.050 ... twin pounce R 1.350) - must fit the game's largest single commitment.
        ///          Derived floor G >= 26 t (three Vigil lights, 89 t, against the shortest Heavy recovery). CHOSEN
        ///          42 t (0.700 s) so the longest Medium total (78 t) and the shortest Heavy total (105 t) sit 27
        ///          ticks apart - more than two reaction quanta, so the step up to Heavy is the largest step in the
        ///          ladder, which is right for the class that means "now, go". Totals 105-123 t: a Maul heavy (76 t)
        ///          fits everywhere with 29-47 ticks to spare.
        ///   Major  (the frenzy, R 1.450) - the one window in the fight that fits a FULLY charged heavy, which is what
        ///          §16.7's "highly punishable at the end" has to mean if it means anything.
        ///          Derived floor G >= 54 t (129 t plus one reaction quantum, less R 87 t). CHOSEN 60 t (1.000 s), the
        ///          next round second above the floor. Total 147 t = 2.450 s.
        ///
        /// Two of the four magnitudes are choices inside a derived range (Heavy 42, Major 60) and two are pinned to the
        /// reaction quantum (Light 12, Medium 24). Nothing here is damage, Break or stamina.
        ///
        /// WHAT THE LADDER PRODUCES, end to end (recovery + gap, in ticks):
        ///   Light  47-57   Medium 73-78   Heavy 105-123   Major 147
        /// The classes do not overlap and each is at least one reaction quantum clear of the next, so a player a full
        /// reaction late on the longer class still has more window than the shorter class ever offers. They are NOT
        /// two quanta apart everywhere, and that is deliberate: Light cannot be pushed up without fitting two lights,
        /// which is the boundary the class exists to draw. MorrowfangPunishLadderTests states both rules and why the
        /// second bar moved.
        /// </summary>
        public int NeutralGapTicksFor(PunishClass punish)
        {
            switch (punish)
            {
                case PunishClass.Light: return NeutralGapLightTicks;
                case PunishClass.Medium: return NeutralGapMediumTicks;
                case PunishClass.Heavy: return NeutralGapHeavyTicks;
                case PunishClass.Major: return NeutralGapMajorTicks;
                default: return MinNeutralGapTicks;   // PunishClass.None: an unclassified branch keeps the old flat gap
            }
        }

        public static BossPacing FromDefaults()
        {
            return new BossPacing(
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.DecisionIntervalSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RepositionTimeoutSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.MinNeutralGapSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.PostTransitionNeutralSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapLightSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapMediumSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapHeavySeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.NeutralGapMajorSeconds),
                BossBalanceDefinition.Defaults.RestAfterConsecutiveBranches,
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBeatSeconds),
                BossBalanceDefinition.Defaults.CooldownArmsAtRecoveryEnd,
                RestMenu.FromDefaults());
        }
    }

    /// <summary>
    /// WAVE H / H4 - THE POST-ACTION SPACING MENU (H-R3 R18/R19).
    ///
    /// Wave G gave Morrowfang "circle out after three committed attacks" - a deterministic counter, and the honest
    /// approximation of a mechanism nobody had read yet. The mechanism is two independent draws, in this order:
    ///
    ///   1. R18. After EVERY action the engine rolls `GetRandam_Int(1,100)` against that attack's own authored
    ///      `GetWellSpace_Odds`. In Gyoubu Oniwa every attack act returns 100 and every repositioning act returns 0,
    ///      so a rest always follows an attack and never follows a rest. That number lives on the branch
    ///      (BranchDefinition.restOdds), not here.
    ///   2. R19. The rest itself is a weighted menu -
    ///      `GetWellSpace_Act(Odds_Guard, Odds_NoAct, Odds_BackAndSide, Odds_Back, Odds_BitWait, Odds_Backstep)`.
    ///      Guard is dropped (Morrowfang has no guard meter, so it would be standing still under another name); the
    ///      other five are this struct.
    ///
    /// The distinction that matters, and the reason two draws are not one: "does the boss rest?" is a property of the
    /// attack that just happened, and "what does the rest look like?" is not. Collapsing them would make a quick check
    /// and a fourteen-metre charge disagree about the LENGTH of the beat they buy, which is the punish ladder's job and
    /// is already done, rather than about WHETHER there is one.
    /// </summary>
    public readonly struct RestMenu
    {
        /// <summary>False only on the default-constructed value, so BossPacing can tell "nobody authored a menu" from "a menu of all zeroes".</summary>
        public readonly bool Authored;
        /// <summary>Shipping true. False reproduces Wave G's deterministic counter, for the before-arm of a measurement.</summary>
        public readonly bool PerAttackOdds;
        public readonly int NoActWeight, BitWaitWeight, BackstepWeight, BackAndSideWeight, BackWeight;
        public readonly int BitWaitTicks, BackstepTicks, BackAndSideTicks, BackTicks;

        public RestMenu(bool perAttackOdds, int noAct, int bitWait, int backstep, int backAndSide, int back,
            int bitWaitTicks, int backstepTicks, int backAndSideTicks, int backTicks)
        {
            Authored = true;
            PerAttackOdds = perAttackOdds;
            NoActWeight = noAct < 0 ? 0 : noAct;
            BitWaitWeight = bitWait < 0 ? 0 : bitWait;
            BackstepWeight = backstep < 0 ? 0 : backstep;
            BackAndSideWeight = backAndSide < 0 ? 0 : backAndSide;
            BackWeight = back < 0 ? 0 : back;
            BitWaitTicks = bitWaitTicks; BackstepTicks = backstepTicks; BackAndSideTicks = backAndSideTicks; BackTicks = backTicks;
        }

        public int TotalWeight => NoActWeight + BitWaitWeight + BackstepWeight + BackAndSideWeight + BackWeight;

        /// <summary>Draw one entry. <paramref name="u"/> is a single uniform in [0,1) - the machine's own per-decision draw, never a second one.</summary>
        public RestKind Draw(float u)
        {
            int total = TotalWeight;
            if (total <= 0) return RestKind.NoAct;
            float acc = u * total;
            // Asset order is the tie-break here exactly as it is in the branch roulette.
            if ((acc -= NoActWeight) < 0f) return RestKind.NoAct;
            if ((acc -= BitWaitWeight) < 0f) return RestKind.BitWait;
            if ((acc -= BackstepWeight) < 0f) return RestKind.Backstep;
            if ((acc -= BackAndSideWeight) < 0f) return RestKind.BackAndSide;
            if (BackWeight > 0) return RestKind.Back;
            return RestKind.NoAct;                 // float error at the very top of the range
        }

        public int TicksFor(RestKind kind)
        {
            switch (kind)
            {
                case RestKind.BitWait: return BitWaitTicks;
                case RestKind.Backstep: return BackstepTicks;
                case RestKind.BackAndSide: return BackAndSideTicks;
                case RestKind.Back: return BackTicks;
                default: return 0;
            }
        }

        public static RepositionGoal GoalFor(RestKind kind)
        {
            switch (kind)
            {
                case RestKind.BitWait: return RepositionGoal.Hold;
                case RestKind.Backstep: return RepositionGoal.Backstep;
                case RestKind.BackAndSide: return RepositionGoal.BackAndSide;
                case RestKind.Back: return RepositionGoal.Retreat;
                default: return RepositionGoal.None;
            }
        }

        /// <summary>Expected seconds of neutral one rest adds, at odds 100. The measurement the weights were chosen against.</summary>
        public float ExpectedSecondsAtFullOdds
        {
            get
            {
                int total = TotalWeight;
                if (total <= 0) return 0f;
                float ticks = BitWaitWeight * BitWaitTicks + BackstepWeight * BackstepTicks
                    + BackAndSideWeight * BackAndSideTicks + BackWeight * BackTicks;
                return (float)(ticks / total * Sim.FixedDeltaD);
            }
        }

        public static RestMenu FromDefaults()
        {
            return new RestMenu(
                BossBalanceDefinition.Defaults.RestUsesPerAttackOdds,
                BossBalanceDefinition.Defaults.RestMenuNoActWeight,
                BossBalanceDefinition.Defaults.RestMenuBitWaitWeight,
                BossBalanceDefinition.Defaults.RestMenuBackstepWeight,
                BossBalanceDefinition.Defaults.RestMenuBackAndSideWeight,
                BossBalanceDefinition.Defaults.RestMenuBackWeight,
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBitWaitSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBackstepSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBackAndSideSeconds),
                Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.RestBackSeconds));
        }
    }
}
