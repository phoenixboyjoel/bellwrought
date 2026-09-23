// Bellwrought.Bosses.Morrowfang — the one conversion from the authored table into the shared framework's data schema.
//
// The editor generator calls this to write the assets; the EditMode tests call this to build the same graph in memory and
// run the framework's own validators over it. Because both go through here, a test that passes is a statement about the
// data that will actually ship, not about a parallel copy of it.
//
// Apply* overwrites the schema fields this boss owns and leaves everything else alone, so re-running the generator over an
// existing asset keeps its GUID and any field a later fix wave adds.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    public static class MorrowfangDataBuilder
    {
        /// <summary>Asset file name for a branch: the last id segment, so `morrowfang.p1.bell_jaw_snap` → `p1_bell_jaw_snap`.</summary>
        public static string BranchAssetName(string branchId)
        {
            if (string.IsNullOrEmpty(branchId)) return "branch";
            int first = branchId.IndexOf('.');
            return first < 0 ? branchId : branchId.Substring(first + 1).Replace('.', '_');
        }

        // ---------------------------------------------------------------- branches

        public static void ApplyBranch(BranchDefinition target, MorrowfangBranch row)
        {
            if (target == null || row == null) return;
            target.branchId = row.BranchId;
            target.antiRepeatGroup = row.AntiRepeatGroup;
            target.tags = row.Tags;
            target.punish = row.Punish;
            target.distanceMin = row.DistanceMin;
            target.distanceMax = row.DistanceMax;
            target.angleHalfWidthDegrees = row.AngleHalfWidthDegrees;
            target.cooldownSeconds = row.CooldownSeconds;
            target.baseWeight = row.BaseWeight;
            target.noConsecutive = row.NoConsecutive;
            target.forbiddenPredecessors = Copy(row.ForbiddenPredecessors);
            target.forbiddenSuccessors = Copy(row.ForbiddenSuccessors);
            target.requiresCommitToken = true;      // single boss: the token is always held; the field stays true for duo parity
            // D-024e / R-042. This line used to read `requiresBossInSafeFrame = true`, citing §15.4 "never attack from
            // outside the readable frame". Under a free-orbit camera that rule is an off switch the player holds, so the
            // fairness it was protecting moves to geometry the player cannot rotate: every branch of this boss requires
            // an unobstructed ArenaSolid sight line to the player, and each branch's own band already bounds the range.
            target.requiresLineOfSight = true;
            target.healPunishOnly = row.HealPunishOnly;
            target.requiredRunwayForward = row.RequiredRunwayForward;
            target.usesPeakBudget = row.UsesPeakBudget;
            target.restOdds = row.RestOdds;
            target.tellStride = row.TellStride;
            target.tellStrideStopMetres = row.TellStrideStopMetres;
            target.cueId = row.CueId;
            target.accessibilityTag = row.AccessibilityTag;
            target.cueSeverity = row.CueSeverity;

            BranchStep[] steps = new BranchStep[row.Steps.Length];
            for (int i = 0; i < steps.Length; i++)
            {
                MorrowfangStep s = row.Steps[i];
                steps[i] = new BranchStep
                {
                    attackId = s.AttackId,
                    tellSeconds = s.TellSeconds,
                    activeStartSeconds = s.ActiveStartSeconds,
                    activeEndSeconds = s.ActiveEndSeconds,
                    recoverySeconds = s.RecoverySeconds,
                    gapBeforeSeconds = s.GapBeforeSeconds,
                    damageClass = s.DamageClass,
                    deflectable = s.Deflectable,
                    interruptClass = s.InterruptClass,
                    condition = s.Condition,
                    conditionMin = s.ConditionMin,
                    conditionMax = s.ConditionMax,
                    conditionAngleHalfWidthDegrees = s.ConditionAngleHalfWidthDegrees,
                    projectileCount = s.ProjectileCount,
                    cueId = s.CueId,
                    // Wave H / H4 (for H3): the step's authored boss-voice sound reaches the RUNTIME now, not only the
                    // Combat catalog row where nothing played it. Additive to cueId, which A4 §9 still governs.
                    voiceCueId = s.AudioCueId,
                    accessibilityTag = s.AccessibilityTag,
                    cueSeverity = s.CueSeverity,
                };
            }
            target.steps = steps;
        }

        public static BranchDefinition CreateBranch(MorrowfangBranch row)
        {
            BranchDefinition d = ScriptableObject.CreateInstance<BranchDefinition>();
            d.name = BranchAssetName(row.BranchId);
            ApplyBranch(d, row);
            return d;
        }

        // ---------------------------------------------------------------- phases

        public static void ApplyPhaseOne(PhaseDefinition target, BranchDefinition[] pool, BranchDefinition idleBreaker)
        {
            if (target == null) return;
            target.index = 1;
            target.attackPool = pool;
            // A4 §5.1: rake_bite_delay "shares group → never directly after foreclaw_rake", and §16.5 forbids Dragging
            // Circle repeating consecutively. Both are phase-wide group rules, so they are authored once, here, rather
            // than as a per-branch flag that only half the group can opt into. AntiRepeat_RulesHoldOverTenThousandSelections
            // caught the rake group being missing: it fired 133 rake→rake selections in 10,000.
            target.noConsecutiveGroups = new[] { MorrowfangIds.GroupCircle, MorrowfangIds.GroupRake };
            target.exitRules = new[] { new PhaseTransitionRule { kind = PhaseTriggerKind.HealthFractionAtOrBelow, value = MorrowfangTuning.PhaseTwoHealthFraction } };
            target.transitionFirstViewSeconds = MorrowfangTuning.TransitionFirstViewSeconds;
            target.transitionSkipEarliestSeconds = MorrowfangTuning.TransitionSkipEarliestSeconds;
            target.breakOnEnter = BreakCarryPolicy.Preserve;
            target.maxNeutralSeconds = MorrowfangTuning.PhaseOneMaxNeutralSeconds;
            target.idleBreaker = idleBreaker;
            target.acquireTurnRateScale = MorrowfangTuning.PhaseOneAcquireTurnRateScale;
            target.defaultReposition = RepositionGoal.Approach;
            target.culmination = null;
            target.culminationHealthFraction = 0f;
        }

        public static void ApplyPhaseTwo(PhaseDefinition target, BranchDefinition[] pool, BranchDefinition idleBreaker, BranchDefinition culmination)
        {
            if (target == null) return;
            target.index = 2;
            target.attackPool = pool;
            // A4 §5.1: rake_bite_delay "shares group → never directly after foreclaw_rake", and §16.5 forbids Dragging
            // Circle repeating consecutively. Both are phase-wide group rules, so they are authored once, here, rather
            // than as a per-branch flag that only half the group can opt into. AntiRepeat_RulesHoldOverTenThousandSelections
            // caught the rake group being missing: it fired 133 rake→rake selections in 10,000.
            target.noConsecutiveGroups = new[] { MorrowfangIds.GroupCircle, MorrowfangIds.GroupRake };
            target.exitRules = new PhaseTransitionRule[0];   // last phase
            target.transitionFirstViewSeconds = MorrowfangTuning.TransitionFirstViewSeconds;
            target.transitionSkipEarliestSeconds = MorrowfangTuning.TransitionSkipEarliestSeconds;
            target.breakOnEnter = BreakCarryPolicy.Preserve;   // the Break the player earned in Phase One is not confiscated
            target.maxNeutralSeconds = MorrowfangTuning.PhaseTwoMaxNeutralSeconds;
            target.idleBreaker = idleBreaker;
            target.acquireTurnRateScale = MorrowfangTuning.PhaseTwoAcquireTurnRateScale;
            target.defaultReposition = RepositionGoal.ToBand;
            target.culmination = culmination;
            target.culminationHealthFraction = MorrowfangTuning.CulminationHealthFraction;
            target.culminationRepeat = RepeatPolicy.Once;
            target.culminationCooldownSeconds = 20f;
        }

        // ---------------------------------------------------------------- boss

        public static void ApplyBoss(BossDefinition target, PhaseDefinition phaseOne, PhaseDefinition phaseTwo, BossBalanceDefinition balance)
        {
            if (target == null) return;
            target.bossId = MorrowfangIds.BossId;
            target.displayName = MorrowfangIds.DisplayName;
            target.maxHealth = MorrowfangTuning.MaxHealth;
            target.breakProfile = new BreakProfile
            {
                threshold = MorrowfangTuning.BreakThreshold,
                recoveryDelaySeconds = MorrowfangTuning.BreakRecoveryDelaySeconds,
                recoveryPerSecond = MorrowfangTuning.BreakRecoveryPerSecond,
                breakStaggerSeconds = MorrowfangTuning.BreakStaggerSeconds,
                riposteSeconds = MorrowfangTuning.RiposteSeconds,
                getUpSeconds = MorrowfangTuning.BreakGetUpSeconds,
                riposteWeakPointHealthMultiplier = MorrowfangTuning.RiposteWeakPointHealthMultiplier,
                riposteWeakPointSeconds = MorrowfangTuning.RiposteWeakPointSeconds,
            };
            target.introSeconds = MorrowfangTuning.IntroSeconds;
            target.impactStaggerSeconds = MorrowfangTuning.WallImpactStaggerSeconds;
            target.deathSeconds = MorrowfangTuning.DeathSeconds;
            target.deathFreezeSeconds = MorrowfangTuning.DeathFreezeSeconds;
            target.arenaRadius = MorrowfangTuning.ArenaRadius;
            target.arenaCenter = Vector3.zero;
            target.bodyRadius = MorrowfangTuning.BodyRadius;
            target.chestHeight = MorrowfangTuning.ChestHeight;
            target.hurtboxes = MorrowfangTuning.Hurtboxes();
            target.phases = new[] { phaseOne, phaseTwo };
            if (balance != null) target.balance = balance;
        }

        // ---------------------------------------------------------------- whole graph, in memory

        /// <summary>
        /// Build the complete Morrowfang data graph as unsaved ScriptableObjects. Used by the EditMode tests so they
        /// validate the shipping conversion, and by the generator as the source of truth for what each asset should say.
        /// </summary>
        public static BossDefinition BuildInMemory(out List<BranchDefinition> branches, out PhaseDefinition phaseOne, out PhaseDefinition phaseTwo)
        {
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            branches = new List<BranchDefinition>(rows.Length);
            Dictionary<string, BranchDefinition> byId = new Dictionary<string, BranchDefinition>(rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                BranchDefinition d = CreateBranch(rows[i]);
                branches.Add(d);
                byId[rows[i].BranchId] = d;
            }

            phaseOne = ScriptableObject.CreateInstance<PhaseDefinition>();
            phaseOne.name = "MorrowfangPhaseOne";
            ApplyPhaseOne(phaseOne, Pool(byId, MorrowfangAttackTable.PhaseOnePool), byId[MorrowfangIds.ChainPounce]);

            phaseTwo = ScriptableObject.CreateInstance<PhaseDefinition>();
            phaseTwo.name = "MorrowfangPhaseTwo";
            ApplyPhaseTwo(phaseTwo, Pool(byId, MorrowfangAttackTable.PhaseTwoPool), byId[MorrowfangIds.TwinPounce], byId[MorrowfangIds.FirstTollFrenzy]);

            BossDefinition boss = ScriptableObject.CreateInstance<BossDefinition>();
            boss.name = "Morrowfang";
            ApplyBoss(boss, phaseOne, phaseTwo, null);
            return boss;
        }

        public static BranchDefinition[] Pool(Dictionary<string, BranchDefinition> byId, string[] ids)
        {
            BranchDefinition[] pool = new BranchDefinition[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                BranchDefinition d;
                pool[i] = byId.TryGetValue(ids[i], out d) ? d : null;
            }
            return pool;
        }

        private static string[] Copy(string[] src)
        {
            if (src == null || src.Length == 0) return new string[0];
            string[] r = new string[src.Length];
            for (int i = 0; i < src.Length; i++) r[i] = src[i];
            return r;
        }
    }
}
