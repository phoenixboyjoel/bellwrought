// Bellwrought.Bosses — an attack branch: the full ordered step list selected before the tell (A4 §3.1, spec §15.3/§15.4).
// Authored as a ScriptableObject (immutable data, §10.8); converted once at load into BranchRuntime (plain class, no
// UnityEngine.Object) so BossBrain and the EditMode tests never touch assets. Baked hit tracks (HitShapeTrack) are B2's
// Combat types; this fencepost references them by clip/attack id only (see B5 report, integration points).
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>One step of a branch (A4 AttackStep, trimmed to the fields the framework schedules; damage lives on the Combat AttackDefinition with the same id).</summary>
    [System.Serializable]
    public sealed class BranchStep
    {
        [Tooltip("Attack id this step plays (boss.pN.snake_case). Its AttackDefinition/HitShapeTrack are resolved by id on the Combat side.")]
        public string attackId = "";
        [Tooltip("Tell duration in seconds (branch is frozen when the first step's tell begins).")]
        public float tellSeconds = 0.5f;
        [Tooltip("Active window start, seconds after the tell ends.")]
        public float activeStartSeconds = 0f;
        [Tooltip("Active window end, seconds after the tell ends.")]
        public float activeEndSeconds = 0.12f;
        [Tooltip("Recovery after the active window ends (last step only feeds Recover; inner steps use gapBefore of the next step).")]
        public float recoverySeconds = 0.6f;
        [Tooltip("Authored pause before this step (0 for the first step). Rake–Bite Delay = 0.34 s.")]
        public float gapBeforeSeconds = 0f;
        public DamageClass damageClass = DamageClass.Medium;
        public DeflectableBy deflectable = DeflectableBy.PerfectGuard;
        public InterruptClass interruptClass = InterruptClass.Medium;
        [Tooltip("Only authored condition allowed inside a frozen branch; evaluated once at this step's scheduled start.")]
        public StepConditionKind condition = StepConditionKind.Always;
        public float conditionMin = 0f;
        public float conditionMax = 0f;
        [Tooltip("Wave H / H4, H-R3 R6: half-width of the cone a MIDDLE link gates on. DS3's reference goals use 90 for "
            + "ComboRepeat and 180 (i.e. nothing) for ComboFinal, so a string stops on its own when the player leaves the front.")]
        public float conditionAngleHalfWidthDegrees = 90f;
        [Tooltip("Hostile projectiles this step spawns (reserved from ProjectileBudget at selection).")]
        public int projectileCount = 0;

        // ---- per-step cue (A4 §9). A step overrides the branch's cue exactly when cueId is non-empty; then its own
        //      accessibilityTag and cueSeverity apply too. Empty = inherit all three from the branch.
        [Tooltip("Optional per-step cue id. Empty inherits the branch's. An undeflectable melee step that is NOT the first must set it, because the branch's cue announces step 0.")]
        public string cueId = "";
        public AccessibilityTag accessibilityTag = AccessibilityTag.None;
        public CueSeverity cueSeverity = CueSeverity.Medium;

        // ---- WAVE H / H4 (for H3) — THE BOSS'S VOICE, AND WHY IT NEEDED A SECOND FIELD.
        //
        // `cueId` above is the ACCESSIBILITY cue: it is what TelegraphStarted carries, and A4 §9 REQUIRES six of
        // Morrowfang's branches to set it to the shared `floorcue.broken_ring` so an undeflectable attack always
        // announces itself on the channel a player relying on §11.6's pairing is watching. That requirement is correct
        // and nothing here weakens it.
        //
        // The consequence nobody had traced: because those six branches must spend their one cue field on the shared
        // pulse, six of eleven Morrowfang attacks could not say anything in the boss's own voice at all. H3 authored
        // and bound all eleven telegraph sounds and only five could be heard. The step's own authored AudioCueId was
        // written onto the Combat catalog row, where `AttackDefinition.AudioCue(i)` has exactly ONE consumer in the
        // project - AttackValidator, which checks that it exists. Eleven authored sounds wired to a validator and to
        // nothing else: the same class of defect as the unreachable hurt animation and the dead phase-two light.
        //
        // So the voice is its own field and the two channels are ADDITIVE rather than either/or. A player hears the
        // pulse AND the hound; a player relying on captions gets both lines; and a MID-BRANCH step can speak, which is
        // the part TelegraphStarted structurally cannot do (it fires once, at branch freeze).
        [Tooltip("The boss's own telegraph sound for THIS step, published as BossAudioCue at this step's tell start. "
            + "Additive to cueId, never a replacement for it: cueId is the accessibility channel A4 §9 governs.")]
        public string voiceCueId = "";

        public bool OverridesCue => !string.IsNullOrEmpty(cueId);
        /// <summary>An undeflectable melee step: the thing A4 §9's shared cue pair exists to announce. Projectile steps read as projectiles instead.</summary>
        public bool IsUndeflectableMelee => deflectable == DeflectableBy.None && projectileCount == 0;
    }

    [CreateAssetMenu(menuName = "Bellwrought/Bosses/Branch Definition", fileName = "Branch")]
    public sealed class BranchDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Branch id (boss.pN.snake_case). Single attacks are one-step branches with branchId == step attackId.")]
        public string branchId = "";
        [Tooltip("Anti-repeat group (spec §15.3). Empty = its own group.")]
        public string antiRepeatGroup = "";
        public BranchTag tags = BranchTag.None;
        public PunishClass punish = PunishClass.Medium;

        [Header("Selection bands (spec §15.3)")]
        public float distanceMin = 0f;
        public float distanceMax = 4f;
        [Tooltip("Half-width of the angle band in degrees; 180 = any angle.")]
        public float angleHalfWidthDegrees = 180f;
        public float cooldownSeconds = 2f;
        public float baseWeight = 20f;

        [Header("Hard rules (A4 §4.3)")]
        [Tooltip("Cannot be selected when the previous branch shared its anti-repeat group (Dragging Circle).")]
        public bool noConsecutive = false;
        [Tooltip("Branch ids that may not directly precede this one.")]
        public string[] forbiddenPredecessors = new string[0];
        [Tooltip("Branch ids that may not directly follow this one (Twin Pounce → Shoulder Rush).")]
        public string[] forbiddenSuccessors = new string[0];
        public bool requiresCommitToken = true;
        [Tooltip("D-024e / R-042: the boss will not commit this branch through a wall. Chest-to-chest against ArenaSolid; "
            + "defaults TRUE because a tell nobody can see is the unfairness section 15.4 exists to prevent, and because "
            + "the camera-frame gate this replaces could be switched off by turning the camera.")]
        public bool requiresLineOfSight = true;
        [Tooltip("Selectable only while heal-punish is eligible (D-012 caps apply).")]
        public bool healPunishOnly = false;
        [Tooltip("Metres of free runway needed ahead of the boss (0 = none). Landing/arc fit uses this at selection.")]
        public float requiredRunwayForward = 0f;
        [Tooltip("Projectile steps draw from the Veyr peak budget (160) instead of the normal cap (90).")]
        public bool usesPeakBudget = false;

        [Header("The rest beat (Wave H / H4; H-R3 R18/R19)")]
        [Tooltip("0-100. After THIS branch ends, one independent dice roll decides whether a spacing beat plays. "
            + "Gyoubu Oniwa sets it to 100 on every attack act and 0 on every repositioning act (H-R3 R18, [DATA]); "
            + "what the rest COSTS is then decided by the weighted menu in BossBalance, not by this number.")]
        [Range(0, 100)] public int restOdds = 100;

        [Header("The tell (Wave H / H4)")]
        [Tooltip("The boss closes at its own authored move speed while this branch's first tell runs, stopping at "
            + "tellStrideStopMetres. It is NOT a speed change - BaseMoveSpeed is spec-pinned and untouched - it is the "
            + "boss being allowed to use it during a wind-up it previously spent standing perfectly still. Off for "
            + "attacks whose authored tell IS a plant or a coil (the tolls, the arcs, the pounces).")]
        public bool tellStride = false;
        [Tooltip("The stride never closes past this separation. Authored as the branch's own distanceMin when that is "
            + "positive, else the boss's body radius, so no new number enters the fight.")]
        public float tellStrideStopMetres = 0f;

        [Header("Cues (spec §15.3; A4 §9 undeflectable pair)")]
        public string cueId = "";
        public AccessibilityTag accessibilityTag = AccessibilityTag.None;
        public CueSeverity cueSeverity = CueSeverity.Medium;

        [Header("Steps (frozen at the tell)")]
        public BranchStep[] steps = new BranchStep[0];

        /// <summary>Shared cue ids every deflectable = None melee branch must reference (SHARED_CONTRACTS §4, A4 §9).</summary>
        public const string BrokenRingFloorCue = "floorcue.broken_ring";
        public const string UndeflectablePulseAudio = "audio.undeflectable_pulse";

        public BranchRuntime ToRuntime(int index)
        {
            return BranchRuntime.From(this, index);
        }

        public int Validate(List<string> problems)
        {
            int before = problems.Count;
            string n = name;
            if (!IdRules.IsValidId(branchId)) problems.Add(n + ": branchId '" + branchId + "' violates ^[a-z]+\\.[a-z0-9]+(\\.[a-z0-9]+)*$");
            // D-024e: every branch must announce itself. Under the fixed camera the boss was simply forbidden to attack
            // from outside the frame, so a branch could lean on the picture alone; under a free orbit the picture is the
            // player's to point anywhere, and the cue channels (audio, floor, accessibility) are the only warning a
            // player looking elsewhere still gets. A branch with no cue id is a tell that exists only on screen.
            // D-024e, and the reason it is a LOADER rule rather than a default: the authored assets on disk predate this
            // field's new default, so a flipped default alone would have left every shipping branch un-gated while the
            // in-memory test data looked correct - the exact shape of the dead gates D-023 found. A branch that genuinely
            // needs an exception has to change this rule and say why, not flip a bool in an inspector.
            if (!requiresLineOfSight) problems.Add(n + ": requiresLineOfSight must be true (D-024e/R-042): it is the camera-independent half of the fairness gate that replaced requiresBossInSafeFrame");
            if (string.IsNullOrEmpty(cueId)) problems.Add(n + ": every branch needs a cueId - it announces step 0's tell, and under D-024's free camera the non-visual channels are the only tell a player looking elsewhere receives");
            if (steps == null || steps.Length == 0) problems.Add(n + ": a branch needs at least one step");
            if (distanceMin < 0f || distanceMax <= distanceMin) problems.Add(n + ": distance band invalid [" + distanceMin + "," + distanceMax + "]");
            if (angleHalfWidthDegrees <= 0f || angleHalfWidthDegrees > 180f) problems.Add(n + ": angleHalfWidthDegrees must be in (0,180]");
            if (cooldownSeconds < 0f) problems.Add(n + ": cooldownSeconds < 0");
            if (restOdds < 0 || restOdds > 100) problems.Add(n + ": restOdds must be in [0,100] (H-R3 R18 is a percentage)");
            if (tellStride && tellStrideStopMetres < 0f) problems.Add(n + ": tellStrideStopMetres < 0");
            if (baseWeight < 0f) problems.Add(n + ": baseWeight < 0");
            if ((tags & BranchTag.Culmination) != 0 && baseWeight != 0f) problems.Add(n + ": culmination branches are forced, baseWeight must be 0");
            if (healPunishOnly && (tags & BranchTag.HealPunish) == 0) problems.Add(n + ": healPunishOnly requires the HealPunish tag");
            bool anyUndeflectable = false;
            if (steps != null)
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    BranchStep s = steps[i];
                    string sn = n + ".steps[" + i + "]";
                    if (s == null) { problems.Add(sn + ": null"); continue; }
                    if (!IdRules.IsValidId(s.attackId)) problems.Add(sn + ": attackId '" + s.attackId + "' invalid");
                    if (s.tellSeconds < 0f) problems.Add(sn + ": tellSeconds < 0");
                    if (i == 0 && s.tellSeconds <= 0f) problems.Add(sn + ": the first step must have a tell > 0 (spec §15.4 select before the tell)");
                    if (s.activeStartSeconds < 0f || s.activeEndSeconds <= s.activeStartSeconds) problems.Add(sn + ": active window invalid");
                    if (s.recoverySeconds < 0f) problems.Add(sn + ": recoverySeconds < 0");
                    if (i == 0 && s.gapBeforeSeconds != 0f) problems.Add(sn + ": first step gapBefore must be 0");
                    if (s.gapBeforeSeconds < 0f) problems.Add(sn + ": gapBeforeSeconds < 0");
                    if (s.projectileCount < 0) problems.Add(sn + ": projectileCount < 0");
                    // A voice id is optional (not every boss has a voice yet) but a MALFORMED one is a sound that will
                    // never be found in the library and will fail silently, which is the failure mode this whole change
                    // exists to remove.
                    if (!string.IsNullOrEmpty(s.voiceCueId) && !IdRules.IsValidId(s.voiceCueId))
                        problems.Add(sn + ": voiceCueId '" + s.voiceCueId + "' is not a valid cue id, so it would resolve to nothing and fail silently");
                    if (!string.IsNullOrEmpty(s.voiceCueId) && s.voiceCueId == BrokenRingFloorCue)
                        problems.Add(sn + ": voiceCueId is the shared undeflectable pulse. The voice is the boss's OWN sound and is additive to that cue, not a second copy of it");
                    if ((s.condition == StepConditionKind.PlayerInDistanceBand || s.condition == StepConditionKind.PlayerInBandAndCone)
                        && s.conditionMax <= s.conditionMin) problems.Add(sn + ": condition band invalid");
                    if ((s.condition == StepConditionKind.PlayerInCone || s.condition == StepConditionKind.PlayerInBandAndCone)
                        && (s.conditionAngleHalfWidthDegrees <= 0f || s.conditionAngleHalfWidthDegrees >= 180f))
                        problems.Add(sn + ": a cone condition needs a half-width in (0,180); 180 IS the unconditional case and must be authored as StepConditionKind.Always");
                    if (s.condition != StepConditionKind.Always && i == 0) problems.Add(sn + ": the first step cannot be conditional (the branch is selected as a whole)");
                    // WAVE H / H4 - THE STRING GRAMMAR, ENFORCED IN DATA (H-R3 R5/R6).
                    // `opener -> N x repeat -> final`: middle links gate on distance AND a cone, the finisher gates on
                    // neither, and that is the whole mechanism by which a DS3 string self-terminates when the player
                    // leaves while still always ending on a silhouette the player can learn. A branch of three or more
                    // steps that leaves its middles unconditional is a string the player cannot escape by moving,
                    // which is "survive the animation" rather than a dance (R7). A TWO-step branch has no middle link,
                    // so this rule is silent about it on purpose: opener + finisher is a complete string in the same
                    // grammar, and gating its second step would delete the finisher.
                    if (steps.Length >= 3 && i > 0 && i < steps.Length - 1
                        && s.condition != StepConditionKind.PlayerInCone && s.condition != StepConditionKind.PlayerInBandAndCone)
                        problems.Add(sn + ": a MIDDLE link of a " + steps.Length + "-step string must gate on a cone (H-R3 R6: ComboRepeat successAngle 90). "
                            + "Only the opener and the finisher come out unconditionally.");
                    if (i == steps.Length - 1 && i > 0
                        && (s.condition == StepConditionKind.PlayerInCone || s.condition == StepConditionKind.PlayerInBandAndCone))
                        problems.Add(sn + ": the FINISHER must not gate on a cone (H-R3 R6: ComboFinal successAngle 180). "
                            + "It is the swing that always comes out, and it is how the player learns the string is ending.");
                    if (s.IsUndeflectableMelee) anyUndeflectable = true;

                    // A4 §9's shared pair announces a step, not a branch, and the branch's own cue announces STEP 0 (it is
                    // what TelegraphStarted carries). Validating "any step is undeflectable ⇒ the BRANCH carries the
                    // undeflectable cue" forced a mixed branch to lie about its deflectable steps: Morrowfang's First Toll
                    // Frenzy opens with three perfect-guardable steps and ends with an undeflectable rush, and the old rule
                    // made its telegraph say the whole sequence was unguardable — which throws away the culmination's own
                    // Break opportunity (§16.5 rake = 24 Break on a perfect guard). So the rule is per step now.
                    if (s.IsUndeflectableMelee)
                    {
                        string effectiveCue = s.OverridesCue ? s.cueId : cueId;
                        AccessibilityTag effectiveTag = s.OverridesCue ? s.accessibilityTag : accessibilityTag;
                        if (effectiveCue != BrokenRingFloorCue) problems.Add(sn + ": undeflectable melee step must be announced by the shared cue '" + BrokenRingFloorCue + "' (A4 §9); it carries '" + effectiveCue + "'");
                        if (effectiveTag != AccessibilityTag.Undeflectable) problems.Add(sn + ": undeflectable melee step must carry AccessibilityTag.Undeflectable (§11.6 pairing)");
                        // Note: a later step MAY inherit the pair from the branch. That is the over-warning case, and it is
                        // allowed on purpose — a per-step rule must never turn a lying tell into a missing one.
                    }
                    else if (s.OverridesCue && s.cueId == BrokenRingFloorCue)
                    {
                        problems.Add(sn + ": a deflectable step must not claim the undeflectable cue; a tell that over-warns is still a tell that lies");
                    }
                }
                if (i0Last(steps) != null && i0Last(steps).recoverySeconds <= 0f) problems.Add(n + ": last step needs an honest recovery > 0 (spec §15.6)");
            }
            // The branch cue is step 0's cue, so it may only claim undeflectable when step 0 is. A branch whose LATER step is
            // undeflectable may still over-warn at the branch level while BossStateMachine publishes one cue per branch
            // (TODO(F2-CUE), shared-contract request: publish a cue per step tell); it may not do so with no undeflectable step at all.
            bool firstIsUndeflectable = steps != null && steps.Length > 0 && steps[0] != null && steps[0].IsUndeflectableMelee;
            if (firstIsUndeflectable && cueId != BrokenRingFloorCue) problems.Add(n + ": step 0 is undeflectable melee, so the branch cue must be '" + BrokenRingFloorCue + "' (A4 §9)");
            if (firstIsUndeflectable && accessibilityTag != AccessibilityTag.Undeflectable) problems.Add(n + ": step 0 is undeflectable melee, so the branch carries AccessibilityTag.Undeflectable");
            if (!anyUndeflectable && cueId == BrokenRingFloorCue) problems.Add(n + ": no step is undeflectable melee, so the branch must not claim the undeflectable cue");
            if (!anyUndeflectable && accessibilityTag == AccessibilityTag.Undeflectable) problems.Add(n + ": no step is undeflectable melee, so the branch must not claim AccessibilityTag.Undeflectable");
            if (forbiddenPredecessors != null) for (int i = 0; i < forbiddenPredecessors.Length; i++) if (!IdRules.IsValidId(forbiddenPredecessors[i])) problems.Add(n + ": forbiddenPredecessors[" + i + "] invalid id");
            if (forbiddenSuccessors != null) for (int i = 0; i < forbiddenSuccessors.Length; i++) if (!IdRules.IsValidId(forbiddenSuccessors[i])) problems.Add(n + ": forbiddenSuccessors[" + i + "] invalid id");
            return problems.Count - before;
        }

        private static BranchStep i0Last(BranchStep[] s) => s.Length == 0 ? null : s[s.Length - 1];
    }

    /// <summary>Plain-data step (ticks). Built once at load.</summary>
    public sealed class StepRuntime
    {
        public string AttackId;
        public int AttackIdHash;
        public int TellTicks;
        public int ActiveStartTicks;
        public int ActiveEndTicks;
        public int RecoveryTicks;
        public int GapBeforeTicks;
        public DamageClass DamageClass;
        public DeflectableBy Deflectable;
        public InterruptClass InterruptClass;
        public StepConditionKind Condition;
        public float ConditionMin;
        public float ConditionMax;
        /// <summary>Half-width of the middle-link cone (H-R3 R6). Meaningless unless <see cref="Condition"/> names a cone.</summary>
        public float ConditionAngleHalfWidthDegrees;
        public int ProjectileCount;
        /// <summary>Effective cue for THIS step's tell (the step's own when it authors one, else the branch's), resolved at load.</summary>
        public string CueId = "";
        /// <summary>The boss's own telegraph sound for this step (Wave H / H4). Empty for a boss with no voice authored.</summary>
        public string VoiceCueId = "";
        public AccessibilityTag AccessibilityTag;
        public CueSeverity CueSeverity;

        /// <summary>Total duration from step start to step end (tell + active end), excluding recovery.</summary>
        public int BodyTicks => TellTicks + ActiveEndTicks;
    }

    /// <summary>Plain-data branch used by <see cref="BossBrain"/> and <see cref="BossStateMachine"/>; tests construct it directly.</summary>
    public sealed class BranchRuntime
    {
        public int Index;
        public string Id;
        public int IdHash;
        public string Group;
        public int GroupHash;
        public BranchTag Tags;
        public PunishClass Punish;
        public float DistanceMin;
        public float DistanceMax;
        public float AngleHalfWidthDegrees;
        public int CooldownTicks;
        public float BaseWeight;
        public bool NoConsecutive;
        public int[] ForbiddenPredecessorHashes = new int[0];
        public int[] ForbiddenSuccessorHashes = new int[0];
        public bool RequiresCommitToken;
        public bool RequiresLineOfSight;
        public bool HealPunishOnly;
        /// <summary>0-100 chance of a spacing beat after this branch ends (H-R3 R18).</summary>
        public int RestOdds = 100;
        /// <summary>The boss closes at its own move speed while this branch's first tell runs (Wave H / H4).</summary>
        public bool TellStride;
        public float TellStrideStopMetres;
        public float RequiredRunwayForward;
        public bool UsesPeakBudget;
        public string CueId = "";
        public AccessibilityTag AccessibilityTag;
        public CueSeverity CueSeverity;
        public StepRuntime[] Steps = new StepRuntime[0];

        public bool Has(BranchTag tag) => (Tags & tag) != 0;
        public bool IsCulmination => Has(BranchTag.Culmination);
        public int TotalProjectiles
        {
            get { int n = 0; for (int i = 0; i < Steps.Length; i++) n += Steps[i].ProjectileCount; return n; }
        }
        public DamageClass HighestDamageClass
        {
            get { DamageClass c = DamageClass.Low; for (int i = 0; i < Steps.Length; i++) if (Steps[i].DamageClass > c) c = Steps[i].DamageClass; return c; }
        }

        /// <summary>Convenience for tests and offline tools: a one-step branch with explicit rules.</summary>
        public static BranchRuntime Simple(int index, string id, string group, float baseWeight, float distMin, float distMax, float cooldownSeconds,
            float tellSeconds, float activeSeconds, float recoverySeconds, BranchTag tags = BranchTag.None, bool noConsecutive = false)
        {
            BranchRuntime b = new BranchRuntime
            {
                Index = index, Id = id, IdHash = StableHash.Of(id),
                Group = string.IsNullOrEmpty(group) ? id : group,
                Tags = tags, Punish = PunishClass.Medium,
                DistanceMin = distMin, DistanceMax = distMax, AngleHalfWidthDegrees = 180f,
                CooldownTicks = Sim.TicksFromSeconds(cooldownSeconds), BaseWeight = baseWeight, NoConsecutive = noConsecutive,
                RequiresCommitToken = true, RequiresLineOfSight = true,
                RestOdds = 100,
                AccessibilityTag = AccessibilityTag.None, CueSeverity = CueSeverity.Medium,
            };
            b.GroupHash = StableHash.Of(b.Group);
            b.Steps = new[]
            {
                new StepRuntime
                {
                    AttackId = id, AttackIdHash = b.IdHash,
                    TellTicks = Sim.TicksFromSeconds(tellSeconds), ActiveStartTicks = 0, ActiveEndTicks = Sim.TicksFromSeconds(activeSeconds),
                    RecoveryTicks = Sim.TicksFromSeconds(recoverySeconds), DamageClass = DamageClass.Medium, Deflectable = DeflectableBy.PerfectGuard,
                    InterruptClass = InterruptClass.Medium, Condition = StepConditionKind.Always,
                    CueId = b.CueId, AccessibilityTag = b.AccessibilityTag, CueSeverity = b.CueSeverity,
                },
            };
            return b;
        }

        public static BranchRuntime From(BranchDefinition d, int index)
        {
            BranchRuntime b = new BranchRuntime
            {
                Index = index,
                Id = d.branchId,
                IdHash = StableHash.Of(d.branchId),
                Group = string.IsNullOrEmpty(d.antiRepeatGroup) ? d.branchId : d.antiRepeatGroup,
                Tags = d.tags,
                Punish = d.punish,
                DistanceMin = d.distanceMin,
                DistanceMax = d.distanceMax,
                AngleHalfWidthDegrees = d.angleHalfWidthDegrees,
                CooldownTicks = Sim.TicksFromSeconds(d.cooldownSeconds),
                BaseWeight = d.baseWeight,
                NoConsecutive = d.noConsecutive,
                RequiresCommitToken = d.requiresCommitToken,
                RequiresLineOfSight = d.requiresLineOfSight,
                HealPunishOnly = d.healPunishOnly,
                RestOdds = d.restOdds,
                TellStride = d.tellStride,
                TellStrideStopMetres = d.tellStrideStopMetres,
                RequiredRunwayForward = d.requiredRunwayForward,
                UsesPeakBudget = d.usesPeakBudget,
                CueId = d.cueId ?? "",
                AccessibilityTag = d.accessibilityTag,
                CueSeverity = d.cueSeverity,
            };
            b.GroupHash = StableHash.Of(b.Group);
            b.ForbiddenPredecessorHashes = HashAll(d.forbiddenPredecessors);
            b.ForbiddenSuccessorHashes = HashAll(d.forbiddenSuccessors);
            int n = d.steps == null ? 0 : d.steps.Length;
            b.Steps = new StepRuntime[n];
            for (int i = 0; i < n; i++)
            {
                BranchStep s = d.steps[i];
                b.Steps[i] = new StepRuntime
                {
                    AttackId = s.attackId,
                    AttackIdHash = StableHash.Of(s.attackId),
                    TellTicks = Sim.TicksFromSeconds(s.tellSeconds),
                    ActiveStartTicks = Sim.TicksFromSeconds(s.activeStartSeconds),
                    ActiveEndTicks = Sim.TicksFromSeconds(s.activeEndSeconds),
                    RecoveryTicks = Sim.TicksFromSeconds(s.recoverySeconds),
                    GapBeforeTicks = Sim.TicksFromSeconds(s.gapBeforeSeconds),
                    DamageClass = s.damageClass,
                    Deflectable = s.deflectable,
                    InterruptClass = s.interruptClass,
                    Condition = s.condition,
                    ConditionMin = s.conditionMin,
                    ConditionMax = s.conditionMax,
                    ConditionAngleHalfWidthDegrees = s.conditionAngleHalfWidthDegrees,
                    ProjectileCount = s.projectileCount,
                    CueId = s.OverridesCue ? s.cueId : b.CueId,
                    VoiceCueId = s.voiceCueId ?? "",
                    AccessibilityTag = s.OverridesCue ? s.accessibilityTag : b.AccessibilityTag,
                    CueSeverity = s.OverridesCue ? s.cueSeverity : b.CueSeverity,
                };
            }
            return b;
        }

        private static int[] HashAll(string[] ids)
        {
            if (ids == null || ids.Length == 0) return new int[0];
            int[] r = new int[ids.Length];
            for (int i = 0; i < ids.Length; i++) r[i] = StableHash.Of(ids[i]);
            return r;
        }
    }
}
