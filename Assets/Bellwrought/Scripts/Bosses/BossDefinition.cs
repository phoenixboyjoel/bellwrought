// Bellwrought.Bosses — the per-boss root asset (A4 §1.4 BossDefinition). Fencepost 2 authors Morrowfang as data against
// this schema; Fencepost 1 ships the schema, its validator and the runtime conversion only.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>Static hurtbox capsule authored in boss local space (X right, Y up, Z forward). Baked per-clip HurtboxTracks (B2/B4) replace these for animated bosses.</summary>
    [System.Serializable]
    public sealed class HurtboxCapsule
    {
        public string id = "body";
        public HurtZone zone = HurtZone.Body;
        public SurfaceFamily surface = SurfaceFamily.Iron;
        public Vector3 a = new Vector3(0f, 0.6f, 0f);
        public Vector3 b = new Vector3(0f, 1.6f, 0f);
        public float radius = 0.5f;
        public float healthMultiplier = 1f;
        public float breakMultiplier = 1f;
    }

    /// <summary>Break profile per boss (BALANCE §7 rows; §4 general rules).</summary>
    [System.Serializable]
    public sealed class BreakProfile
    {
        [Tooltip("Break meter maximum (Morrowfang 255).")]
        public float threshold = 255f;
        [Tooltip("Seconds without Break damage before recovery begins (BALANCE §4: 3.0; Morrowfang 3.2).")]
        public float recoveryDelaySeconds = 3.0f;
        [Tooltip("Meter recovered per second once recovery runs (Morrowfang 30/s).")]
        public float recoveryPerSecond = 30f;
        [Tooltip("Bespoke stagger before the punish window opens (forelegs buckle, collar slams floor).")]
        public float breakStaggerSeconds = 0.6f;
        [Tooltip("RiposteWindow / punish window seconds (BALANCE §4: 2.0–3.5 by boss; Morrowfang 2.4).")]
        public float riposteSeconds = 2.4f;
        [Tooltip("Get-up recovery after the window (≥ animation truth).")]
        public float getUpSeconds = 0.8f;
        [Tooltip("Head/shoulder health multiplier during the first riposteBonusSeconds of the window (Morrowfang 1.15× / 1.4 s).")]
        public float riposteWeakPointHealthMultiplier = 1.15f;
        public float riposteWeakPointSeconds = 1.4f;
    }

    [CreateAssetMenu(menuName = "Bellwrought/Bosses/Boss Definition", fileName = "Boss")]
    public sealed class BossDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string bossId = "";
        public string displayName = "";

        [Header("Stats (BALANCE §7)")]
        public float maxHealth = 1180f;
        public BreakProfile breakProfile = new BreakProfile();

        [Header("Lifecycle timing")]
        public float introSeconds = 3f;
        public float impactStaggerSeconds = 1.5f;
        public float deathSeconds = 2.5f;
        [Tooltip("Boss freeze after Died at +0.40 s; DeathScreen at +1.20 s (SHARED_CONTRACTS §5.2) is the flow's job.")]
        public float deathFreezeSeconds = 0.4f;

        [Header("Arena")]
        [Tooltip("Circular combat floor radius (Morrowfang ≈ 12.5 m).")]
        public float arenaRadius = 12.5f;
        public Vector3 arenaCenter = Vector3.zero;

        [Header("Body")]
        public float bodyRadius = 1.1f;
        public float chestHeight = 1.2f;
        public HurtboxCapsule[] hurtboxes = new HurtboxCapsule[0];

        [Header("Graph")]
        public PhaseDefinition[] phases = new PhaseDefinition[0];
        public BossBalanceDefinition balance = null;

        /// <summary>Every branch reachable from any phase, in first-appearance order (branch index space).</summary>
        public List<BranchDefinition> CollectBranches()
        {
            List<BranchDefinition> list = new List<BranchDefinition>();
            if (phases == null) return list;
            for (int p = 0; p < phases.Length; p++)
            {
                PhaseDefinition ph = phases[p];
                if (ph == null || ph.attackPool == null) continue;
                for (int i = 0; i < ph.attackPool.Length; i++)
                {
                    BranchDefinition b = ph.attackPool[i];
                    if (b != null && !list.Contains(b)) list.Add(b);
                }
            }
            return list;
        }

        public int Validate(List<string> problems)
        {
            int before = problems.Count;
            string n = name;
            if (!IdRules.IsValidId(bossId) || bossId.IndexOf('.') >= 0) problems.Add(n + ": bossId must be a single lowercase token (morrowfang)");
            if (maxHealth <= 0f) problems.Add(n + ": maxHealth must be > 0");
            if (breakProfile == null) problems.Add(n + ": breakProfile missing");
            else
            {
                if (breakProfile.threshold <= 0f) problems.Add(n + ": Break threshold must be > 0");
                if (breakProfile.recoveryDelaySeconds <= 0f) problems.Add(n + ": Break recovery delay must be > 0");
                if (breakProfile.recoveryPerSecond <= 0f) problems.Add(n + ": Break recovery rate must be > 0");
                float lo = BossBalanceDefinition.Defaults.BreakPunishMinSeconds, hi = BossBalanceDefinition.Defaults.BreakPunishMaxSeconds;
                if (balance != null) { lo = balance.breakPunishMinSeconds; hi = balance.breakPunishMaxSeconds; }
                if (breakProfile.riposteSeconds < lo || breakProfile.riposteSeconds > hi) problems.Add(n + ": riposteSeconds " + breakProfile.riposteSeconds + " outside BALANCE §4 [" + lo + "," + hi + "]");
                if (breakProfile.riposteWeakPointSeconds > breakProfile.riposteSeconds) problems.Add(n + ": weak-point bonus longer than the riposte window");
            }
            if (arenaRadius <= 0f) problems.Add(n + ": arenaRadius must be > 0");
            if (bodyRadius <= 0f) problems.Add(n + ": bodyRadius must be > 0");
            if (introSeconds < 0f || deathSeconds <= 0f || impactStaggerSeconds < 0f) problems.Add(n + ": lifecycle timings invalid");
            if (phases == null || phases.Length == 0) problems.Add(n + ": at least one phase");
            else
            {
                for (int p = 0; p < phases.Length; p++)
                {
                    PhaseDefinition ph = phases[p];
                    if (ph == null) { problems.Add(n + ": phases[" + p + "] null"); continue; }
                    if (ph.index != p + 1) problems.Add(n + ": phases[" + p + "].index is " + ph.index + ", expected " + (p + 1));
                    bool last = p == phases.Length - 1;
                    bool hasExit = ph.exitRules != null && ph.exitRules.Length > 0;
                    if (last && hasExit) problems.Add(n + ": last phase must not have exit rules");
                    if (!last && !hasExit) problems.Add(n + ": phase " + ph.index + " needs an exit rule");
                    ph.Validate(problems, maxHealth);
                }
                // Floors must be strictly decreasing along the graph.
                float previousFloor = maxHealth;
                for (int p = 0; p < phases.Length - 1; p++)
                {
                    float floor = ResolveHealthFloor(phases[p], maxHealth);
                    if (floor > 0f)
                    {
                        if (floor >= previousFloor) problems.Add(n + ": phase " + phases[p].index + " floor " + floor + " not below the previous entry " + previousFloor);
                        previousFloor = floor;
                    }
                }
            }
            List<BranchDefinition> branches = CollectBranches();
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < branches.Count; i++)
            {
                branches[i].Validate(problems);
                if (!ids.Add(branches[i].branchId)) problems.Add(n + ": duplicate branch id across pools '" + branches[i].branchId + "'");
                if (!string.IsNullOrEmpty(bossId) && !branches[i].branchId.StartsWith(bossId + ".", System.StringComparison.Ordinal))
                    problems.Add(n + ": branch '" + branches[i].branchId + "' does not belong to boss '" + bossId + "'");
            }
            if (hurtboxes != null)
            {
                for (int i = 0; i < hurtboxes.Length; i++)
                {
                    HurtboxCapsule h = hurtboxes[i];
                    if (h == null) { problems.Add(n + ": hurtboxes[" + i + "] null"); continue; }
                    if (h.radius <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' radius ≤ 0");
                    if (h.healthMultiplier <= 0f || h.breakMultiplier <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' multipliers must be > 0");
                }
            }
            return problems.Count - before;
        }

        /// <summary>Health floor the phase clamps to, from its first health-kind exit rule (0 = none).</summary>
        public static float ResolveHealthFloor(PhaseDefinition ph, float maxHealth)
        {
            if (ph == null || ph.exitRules == null) return 0f;
            for (int i = 0; i < ph.exitRules.Length; i++)
            {
                PhaseTransitionRule r = ph.exitRules[i];
                if (r == null) continue;
                if (r.kind == PhaseTriggerKind.HealthFractionAtOrBelow) return Mathf.Round(maxHealth * r.value);
                if (r.kind == PhaseTriggerKind.HealthAbsoluteAtOrBelow) return r.value;
            }
            return 0f;
        }

        /// <summary>Convert to plain runtime data. Returns null and fills problems when validation fails.</summary>
        public BossRuntime ToRuntime(List<string> problems)
        {
            if (Validate(problems) > 0) return null;
            List<BranchDefinition> branchDefs = CollectBranches();
            BranchRuntime[] branches = new BranchRuntime[branchDefs.Count];
            for (int i = 0; i < branches.Length; i++) branches[i] = branchDefs[i].ToRuntime(i);
            PhaseRuntime[] rts = new PhaseRuntime[phases.Length];
            float entry = maxHealth;
            for (int p = 0; p < phases.Length; p++)
            {
                PhaseDefinition ph = phases[p];
                PhaseRuntime r = new PhaseRuntime
                {
                    Index = ph.index,
                    EntryAbsoluteHp = entry,
                    NextEntryAbsoluteHp = p == phases.Length - 1 ? 0f : ResolveHealthFloor(ph, maxHealth),
                    TransitionTicks = Sim.TicksFromSeconds(ph.transitionFirstViewSeconds),
                    TransitionSkipEarliestTicks = Sim.TicksFromSeconds(ph.transitionSkipEarliestSeconds),
                    BreakOnEnter = ph.breakOnEnter,
                    MaxNeutralSeconds = ph.maxNeutralSeconds,
                    AcquireTurnRateScale = ph.acquireTurnRateScale,
                    DefaultReposition = ph.defaultReposition,
                    CulminationRepeat = ph.culminationRepeat,
                    CulminationCooldownTicks = Sim.TicksFromSeconds(ph.culminationCooldownSeconds),
                };
                if (ph.exitRules != null)
                {
                    for (int i = 0; i < ph.exitRules.Length; i++)
                    {
                        PhaseTransitionRule rule = ph.exitRules[i];
                        if (rule.kind == PhaseTriggerKind.BreakCountAtLeast) r.BreakCountExit = Mathf.RoundToInt(rule.value);
                        else if (rule.kind == PhaseTriggerKind.ElapsedSecondsAtLeast) r.ElapsedTicksExit = Sim.TicksFromSeconds(rule.value);
                    }
                }
                r.PoolBranchIndices = new int[ph.attackPool.Length];
                for (int i = 0; i < ph.attackPool.Length; i++) r.PoolBranchIndices[i] = branchDefs.IndexOf(ph.attackPool[i]);
                r.NoConsecutiveGroupHashes = new int[ph.noConsecutiveGroups == null ? 0 : ph.noConsecutiveGroups.Length];
                for (int i = 0; i < r.NoConsecutiveGroupHashes.Length; i++) r.NoConsecutiveGroupHashes[i] = StableHash.Of(ph.noConsecutiveGroups[i]);
                r.IdleBreakerBranchIndex = ph.idleBreaker == null ? -1 : branchDefs.IndexOf(ph.idleBreaker);
                r.CulminationBranchIndex = ph.culmination == null ? -1 : branchDefs.IndexOf(ph.culmination);
                r.CulminationThresholdHp = ph.culmination == null ? 0f : Mathf.Round(maxHealth * ph.culminationHealthFraction);
                rts[p] = r;
                entry = r.NextEntryAbsoluteHp;
            }
            BreakTuning bt = new BreakTuning(breakProfile.threshold, Sim.TicksFromSeconds(breakProfile.recoveryDelaySeconds),
                breakProfile.recoveryPerSecond / Sim.TickHz, Sim.TicksFromSeconds(breakProfile.breakStaggerSeconds),
                Sim.TicksFromSeconds(breakProfile.riposteSeconds), Sim.TicksFromSeconds(breakProfile.getUpSeconds),
                breakProfile.riposteWeakPointHealthMultiplier, Sim.TicksFromSeconds(breakProfile.riposteWeakPointSeconds));
            BossLifecycleTiming lt = new BossLifecycleTiming(Sim.TicksFromSeconds(introSeconds), Sim.TicksFromSeconds(impactStaggerSeconds),
                Sim.TicksFromSeconds(deathSeconds), Sim.TicksFromSeconds(deathFreezeSeconds));
            return new BossRuntime(bossId, maxHealth, branches, rts, bt, lt,
                balance != null ? balance.ToBrainTuning() : BrainTuning.FromDefaults(),
                balance != null ? balance.ToPacing() : BossPacing.FromDefaults(),
                arenaRadius, arenaCenter, bodyRadius, chestHeight, hurtboxes ?? new HurtboxCapsule[0]);
        }
    }

    /// <summary>Break numbers in ticks (BALANCE §4/§7). Pure.</summary>
    public readonly struct BreakTuning
    {
        public readonly float Threshold;
        public readonly int RecoveryDelayTicks;
        public readonly float RecoveryPerTick;
        public readonly int BreakStaggerTicks;
        public readonly int RiposteTicks;
        public readonly int GetUpTicks;
        public readonly float RiposteWeakPointHealthMultiplier;
        public readonly int RiposteWeakPointTicks;

        public BreakTuning(float threshold, int recoveryDelayTicks, float recoveryPerTick, int breakStaggerTicks, int riposteTicks, int getUpTicks,
            float riposteWeakPointHealthMultiplier, int riposteWeakPointTicks)
        {
            Threshold = threshold; RecoveryDelayTicks = recoveryDelayTicks; RecoveryPerTick = recoveryPerTick; BreakStaggerTicks = breakStaggerTicks;
            RiposteTicks = riposteTicks; GetUpTicks = getUpTicks; RiposteWeakPointHealthMultiplier = riposteWeakPointHealthMultiplier; RiposteWeakPointTicks = riposteWeakPointTicks;
        }
    }

    public readonly struct BossLifecycleTiming
    {
        public readonly int IntroTicks;
        public readonly int ImpactStaggerTicks;
        public readonly int DeathTicks;
        public readonly int DeathFreezeTicks;
        public BossLifecycleTiming(int introTicks, int impactStaggerTicks, int deathTicks, int deathFreezeTicks)
        {
            IntroTicks = introTicks; ImpactStaggerTicks = impactStaggerTicks; DeathTicks = deathTicks; DeathFreezeTicks = deathFreezeTicks;
        }
    }

    /// <summary>Everything the encounter needs at runtime, with no UnityEngine.Object references (tests build one by hand).</summary>
    public sealed class BossRuntime
    {
        public readonly string BossId;
        public readonly int BossIdHash;
        public readonly float MaxHealth;
        public readonly BranchRuntime[] Branches;
        public readonly PhaseRuntime[] Phases;
        public readonly BreakTuning Break;
        public readonly BossLifecycleTiming Lifecycle;
        public readonly BrainTuning Tuning;
        public readonly BossPacing Pacing;
        public readonly float ArenaRadius;
        public readonly Vector3 ArenaCenter;
        public readonly float BodyRadius;
        public readonly float ChestHeight;
        public readonly HurtboxCapsule[] Hurtboxes;

        public BossRuntime(string bossId, float maxHealth, BranchRuntime[] branches, PhaseRuntime[] phases, in BreakTuning brk, in BossLifecycleTiming lifecycle,
            in BrainTuning tuning, in BossPacing pacing, float arenaRadius, Vector3 arenaCenter, float bodyRadius, float chestHeight, HurtboxCapsule[] hurtboxes)
        {
            BossId = bossId; BossIdHash = StableHash.Of(bossId); MaxHealth = maxHealth; Branches = branches; Phases = phases; Break = brk; Lifecycle = lifecycle;
            Tuning = tuning; Pacing = pacing; ArenaRadius = arenaRadius; ArenaCenter = arenaCenter; BodyRadius = bodyRadius; ChestHeight = chestHeight; Hurtboxes = hurtboxes;
        }

        public int FindBranchIndex(string id)
        {
            for (int i = 0; i < Branches.Length; i++) if (Branches[i].Id == id) return i;
            return -1;
        }

        public int FindBranchIndexByHash(int hash)
        {
            for (int i = 0; i < Branches.Length; i++) if (Branches[i].IdHash == hash) return i;
            return -1;
        }
    }
}
