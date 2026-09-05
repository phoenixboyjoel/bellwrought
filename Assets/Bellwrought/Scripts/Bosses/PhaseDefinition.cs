// Bellwrought.Bosses — phase graph node (A4 §2). Pools are authored explicitly per phase (not inherited); exits are data
// (health floor / posture / time); culmination and idle-breaker rules are references into the boss's branch list.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>A phase exit trigger. The first satisfied rule wins and is logged.</summary>
    [System.Serializable]
    public sealed class PhaseTransitionRule
    {
        public PhaseTriggerKind kind = PhaseTriggerKind.HealthFractionAtOrBelow;
        [Tooltip("Fraction of MaxHealth, absolute HP, Break count, or seconds depending on kind.")]
        public float value = 0.55f;
    }

    [CreateAssetMenu(menuName = "Bellwrought/Bosses/Phase Definition", fileName = "Phase")]
    public sealed class PhaseDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("1-based, matching the spec prose (p1, p2...).")]
        public int index = 1;

        [Header("Pool (explicit; A4 §2.2)")]
        public BranchDefinition[] attackPool = new BranchDefinition[0];
        [Tooltip("Groups that may never be selected twice in a row inside this phase (in addition to per-branch noConsecutive).")]
        public string[] noConsecutiveGroups = new string[0];

        [Header("Exit (data)")]
        [Tooltip("Rules that end this phase; empty for the last phase. Health rules define the floor BossHealth clamps to.")]
        public PhaseTransitionRule[] exitRules = new PhaseTransitionRule[0];
        [Tooltip("Transition sequence duration on first view, seconds (spec §15.8: 2–7 s).")]
        public float transitionFirstViewSeconds = 4f;
        [Tooltip("Later views may skip after this many seconds (spec §16.6: 2 s).")]
        public float transitionSkipEarliestSeconds = 2f;
        public BreakCarryPolicy breakOnEnter = BreakCarryPolicy.Preserve;

        [Header("Pacing")]
        [Tooltip("Neutral seconds after which GapCloser/RangedPressure branches get the anti-idle bonus.")]
        public float maxNeutralSeconds = 2.6f;
        [Tooltip("Forced at neutral > antiIdleHardStopFactor × maxNeutralSeconds. Must be in the pool.")]
        public BranchDefinition idleBreaker = null;
        [Tooltip("Turn-rate scale for Acquire (phase transformation, never an animation speed multiplier).")]
        public float acquireTurnRateScale = 1f;
        public RepositionGoal defaultReposition = RepositionGoal.Approach;

        [Header("Culmination (A4 §2.5)")]
        public BranchDefinition culmination = null;
        [Tooltip("Fraction of MaxHealth at or below which the culmination is forced.")]
        public float culminationHealthFraction = 0f;
        public RepeatPolicy culminationRepeat = RepeatPolicy.Once;
        public float culminationCooldownSeconds = 20f;

        public int Validate(List<string> problems, float maxHealth)
        {
            int before = problems.Count;
            string n = name;
            if (index < 1) problems.Add(n + ": index must be ≥ 1");
            if (attackPool == null || attackPool.Length == 0) problems.Add(n + ": empty attack pool");
            else
            {
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < attackPool.Length; i++)
                {
                    if (attackPool[i] == null) { problems.Add(n + ": attackPool[" + i + "] is null"); continue; }
                    if (!seen.Add(attackPool[i].branchId)) problems.Add(n + ": duplicate branch '" + attackPool[i].branchId + "' in pool");
                }
            }
            if (transitionFirstViewSeconds < 2f || transitionFirstViewSeconds > 7f) problems.Add(n + ": transitionFirstViewSeconds " + transitionFirstViewSeconds + " outside spec §15.8 [2,7]");
            if (transitionSkipEarliestSeconds < 0f || transitionSkipEarliestSeconds > transitionFirstViewSeconds) problems.Add(n + ": transitionSkipEarliestSeconds invalid");
            if (maxNeutralSeconds <= 0f) problems.Add(n + ": maxNeutralSeconds must be > 0 (AP-08 idle)");
            if (idleBreaker != null && !Contains(attackPool, idleBreaker)) problems.Add(n + ": idleBreaker must be in the pool");
            if (culmination != null)
            {
                if (!Contains(attackPool, culmination)) problems.Add(n + ": culmination must be in the pool");
                if ((culmination.tags & BranchTag.Culmination) == 0) problems.Add(n + ": culmination branch lacks the Culmination tag");
                if (culminationHealthFraction <= 0f || culminationHealthFraction >= 1f) problems.Add(n + ": culminationHealthFraction must be in (0,1)");
                if (culminationRepeat == RepeatPolicy.Cooldown && culminationCooldownSeconds <= 0f) problems.Add(n + ": culminationCooldownSeconds must be > 0");
            }
            if (exitRules != null)
            {
                for (int i = 0; i < exitRules.Length; i++)
                {
                    PhaseTransitionRule r = exitRules[i];
                    if (r == null) { problems.Add(n + ": exitRules[" + i + "] null"); continue; }
                    switch (r.kind)
                    {
                        case PhaseTriggerKind.HealthFractionAtOrBelow:
                            if (r.value <= 0f || r.value >= 1f) problems.Add(n + ": health fraction rule must be in (0,1)");
                            break;
                        case PhaseTriggerKind.HealthAbsoluteAtOrBelow:
                            if (r.value <= 0f || r.value >= maxHealth) problems.Add(n + ": absolute health rule must be in (0,maxHealth)");
                            break;
                        case PhaseTriggerKind.BreakCountAtLeast:
                            if (r.value < 1f) problems.Add(n + ": Break-count rule must be ≥ 1");
                            break;
                        case PhaseTriggerKind.ElapsedSecondsAtLeast:
                            if (r.value <= 0f) problems.Add(n + ": elapsed-seconds rule must be > 0");
                            break;
                        default:
                            problems.Add(n + ": exitRules[" + i + "] has kind None");
                            break;
                    }
                }
            }
            return problems.Count - before;
        }

        private static bool Contains(BranchDefinition[] pool, BranchDefinition b)
        {
            if (pool == null) return false;
            for (int i = 0; i < pool.Length; i++) if (pool[i] == b) return true;
            return false;
        }
    }

    /// <summary>Plain-data phase for the brain / state machine; indices point into the boss-wide <see cref="BranchRuntime"/> array.</summary>
    public sealed class PhaseRuntime
    {
        public int Index;
        /// <summary>Pool in asset order (asset order is the roulette tie-break).</summary>
        public int[] PoolBranchIndices = new int[0];
        public int[] NoConsecutiveGroupHashes = new int[0];
        /// <summary>Absolute HP at which the NEXT phase is entered (the floor this phase clamps to); 0 for the last phase.</summary>
        public float NextEntryAbsoluteHp;
        /// <summary>Absolute HP at which THIS phase is entered (IBossPhase.EntryAbsoluteHp).</summary>
        public float EntryAbsoluteHp;
        public int BreakCountExit = int.MaxValue;
        public int ElapsedTicksExit = int.MaxValue;
        public int TransitionTicks;
        public int TransitionSkipEarliestTicks;
        public BreakCarryPolicy BreakOnEnter;
        public float MaxNeutralSeconds;
        public int IdleBreakerBranchIndex = -1;
        public float AcquireTurnRateScale = 1f;
        public RepositionGoal DefaultReposition = RepositionGoal.Approach;
        public int CulminationBranchIndex = -1;
        public float CulminationThresholdHp;
        public RepeatPolicy CulminationRepeat;
        public int CulminationCooldownTicks;

        public bool HasHealthFloor => NextEntryAbsoluteHp > 0f;

        public bool PoolContains(int branchIndex)
        {
            for (int i = 0; i < PoolBranchIndices.Length; i++) if (PoolBranchIndices[i] == branchIndex) return true;
            return false;
        }

        public bool GroupIsNoConsecutive(int groupHash)
        {
            for (int i = 0; i < NoConsecutiveGroupHashes.Length; i++) if (NoConsecutiveGroupHashes[i] == groupHash) return true;
            return false;
        }
    }
}
