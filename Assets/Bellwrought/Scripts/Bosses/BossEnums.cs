// Bellwrought.Bosses — closed vocabularies of the boss framework (A4 §0, §1.2, §2.5, §4.3).
using System;

namespace Bellwrought.Bosses
{
    /// <summary>Attack families and selection tags (spec §15.2; A4 §4.3 weight modifiers). Flags: a branch may carry several.</summary>
    [Flags]
    public enum BranchTag
    {
        None = 0,
        QuickCheck = 1 << 0,
        Committed = 1 << 1,
        DelayedRhythm = 1 << 2,
        GapCloser = 1 << 3,
        AntiRetreat = 1 << 4,
        AntiHugging = 1 << 5,
        GuardPressure = 1 << 6,
        Undeflectable = 1 << 7,
        RangedPressure = 1 << 8,
        PhaseSignature = 1 << 9,
        Culmination = 1 << 10,
        /// <summary>Eligible for the heal-punish weight bonus (D-012 caps apply).</summary>
        HealPunish = 1 << 11,
        Support = 1 << 12,
    }

    /// <summary>Why <see cref="BossBrain.Select"/> returned what it returned. Logged in every <see cref="SelectionRecord"/>.</summary>
    public enum SelectionReason : byte
    {
        None,
        /// <summary>Roulette over the weighted candidate set (the normal path).</summary>
        Weighted,
        /// <summary>Culmination rule fired (HP at or below the authored threshold).</summary>
        Culmination,
        /// <summary>Anti-idle hard stop returned the phase's idle breaker.</summary>
        IdleBreaker,
        /// <summary>QA / Practice ForceAttack queued this branch.</summary>
        Forced,
        /// <summary>No eligible candidate; the state machine repositions.</summary>
        Reposition,
        /// <summary>Duo: partner is Broken (grace) or this body lacks the Commit Token; support pool only.</summary>
        Support,
        /// <summary>
        /// Wave G / G2: the boss chose to STOP. After <see cref="BrainTuning"/>-authored consecutive branches the state
        /// machine spends one bounded beat circling instead of deciding, so the fight has a rest the player can read and
        /// spend. Appended last on purpose: <see cref="SelectionRecord"/> is logged by ordinal in development captures.
        /// </summary>
        Rest,
    }

    /// <summary>Per-candidate rejection reasons from the hard filter (A4 §4.3 step 1). Ok = passed.</summary>
    public enum RejectReason : byte
    {
        Ok,
        NotInPhasePool,
        Cooldown,
        Distance,
        Angle,
        NoConsecutive,
        ForbiddenPredecessor,
        ForbiddenSuccessor,
        ArenaSpace,
        /// <summary>
        /// No unobstructed chest-to-chest line to the player through ArenaSolid. D-024e made this the readability half of
        /// the §15.4 fairness gate; the member that used to sit below it, CameraVisibility, is deleted with the gate that
        /// produced it, so nothing can reject a branch for where the player pointed the camera (R-042 supersedes R-033).
        /// </summary>
        LineOfSight,
        Resource,
        Token,
        ProjectileBudget,
        HealNotVisible,
        CulminationSpent,
        ZeroWeight,
        SupportOnly,
    }

    /// <summary>
    /// Reposition intent when the brain cannot select (A4 §1.2 Reposition), plus the rest-beat menu (Wave H / H4).
    ///
    /// APPEND ONLY. PhaseDefinition.defaultReposition is a serialized enum, so the first five ordinals are frozen;
    /// BackAndSide/Backstep/Hold were added at the end for that reason.
    ///
    /// The last three are the spacing acts H-R3 R19 datamined out of GetWellSpace_Act
    /// (Guard / NoAct / BackAndSide / Back / BitWait / Backstep). Guard is not here: Morrowfang has no guard meter, so
    /// authoring a Guard rest would be a menu entry that resolves to standing still under a different name. NoAct and
    /// BitWait are not goals at all - NoAct is "no rest happened" and BitWait is Hold - so the menu maps onto four
    /// motor behaviours plus the no-op.
    /// </summary>
    public enum RepositionGoal : byte { None, Approach, Retreat, Circle, ToBand, BackAndSide, Backstep, Hold }

    /// <summary>
    /// One entry of the post-action spacing menu (H-R3 R19). Chosen by a weighted draw AFTER the independent
    /// per-attack rest roll (R18) has already decided that a rest happens at all; <see cref="None"/> is what the
    /// machine reports when the rest roll failed, so the audit log can tell "no rest" from "a rest that did nothing".
    /// </summary>
    public enum RestKind : byte
    {
        /// <summary>The rest roll failed; the boss decides again immediately.</summary>
        None,
        /// <summary>R19 NoAct: the rest fired and its menu drew "do nothing", which is not the same event as no rest.</summary>
        NoAct,
        /// <summary>R19 BitWait: a brief hold in place (GOAL_COMMON_Wait, 0.5 s).</summary>
        BitWait,
        /// <summary>R19 Backstep: one short hop back.</summary>
        Backstep,
        /// <summary>R19 BackAndSide: give ground and strafe (GOAL_COMMON_SidewayMove).</summary>
        BackAndSide,
        /// <summary>R19 Back: straight back to the resting band (GOAL_COMMON_LeaveTarget).</summary>
        Back,
    }

    /// <summary>Culmination repeat policy (D-012: Dying Orchard = Cooldown(20 s); every other culmination Once).</summary>
    public enum RepeatPolicy : byte { Once, Cooldown }

    /// <summary>Break meter behaviour on phase entry (D-012: Preserve everywhere except Odran = Reset).</summary>
    public enum BreakCarryPolicy : byte { Preserve, Reset }

    /// <summary>Phase exit triggers evaluated as data (task: "transitions on health/posture/time as data").</summary>
    public enum PhaseTriggerKind : byte
    {
        None,
        /// <summary>Health at or below fraction × MaxHealth (the floor BossHealth clamps to).</summary>
        HealthFractionAtOrBelow,
        /// <summary>Health at or below an absolute value (Odran pools).</summary>
        HealthAbsoluteAtOrBelow,
        /// <summary>Posture: at least N Breaks have occurred in this phase.</summary>
        BreakCountAtLeast,
        /// <summary>Time: at least N combat seconds spent in this phase.</summary>
        ElapsedSecondsAtLeast,
    }

    /// <summary>Why a frozen branch ended early. Only these paths may cancel a branch (A4 §3.2; E12).</summary>
    public enum BranchCancelReason : byte
    {
        None,
        Break,
        Impact,
        GuardBroken,
        ArmorBreak,
        Death,
        InvalidPath,
        /// <summary>Encounter reset / FreezeAi(true) while a branch was live. Never a gameplay cause.</summary>
        Reset,
    }

    /// <summary>
    /// The only runtime branching allowed inside a frozen branch: an authored step condition read at a fixed moment
    /// (A4 §3.1).
    ///
    /// WAVE H / H4. The cone entries are H-R3 R5/R6, datamined out of the shared GOAL_COMMON_* reference
    /// implementations: a string is authored `opener -> N x repeat -> final`, every MIDDLE link carries a
    /// `successDistance` AND a `successAngle` of 90 degrees, and the FINAL link carries 180 (i.e. nothing). That is the
    /// mechanism by which a DS3 string stops on its own when the player leaves, and the reason the swing that always
    /// comes out is the one players learn to read as "it's ending". APPEND ONLY: `condition` is a serialized enum.
    /// </summary>
    public enum StepConditionKind : byte
    {
        Always,
        /// <summary>Step runs only when the player is inside [min,max] metres at the step's scheduled start (First Toll Frenzy → Shoulder Rush).</summary>
        PlayerInDistanceBand,
        /// <summary>R6 middle link: runs only while the player is inside ±<c>conditionAngleHalfWidthDegrees</c> of the boss's facing.</summary>
        PlayerInCone,
        /// <summary>R5 + R6 middle link: both the distance band and the cone must hold.</summary>
        PlayerInBandAndCone,
    }

    /// <summary>Player move class vs a boss guard meter (D-009 / root ruling: light 10, heavy 30, charged 45, shove 40, guard-counter 35).</summary>
    public enum GuardDamageClass : byte { Light, Heavy, Charged, Shove, GuardCounter }

    /// <summary>Scripted behaviours of the Practice Effigy (spec §14.5 options, subset needed by the Combat Lab).</summary>
    public enum EffigyBehaviour : byte
    {
        /// <summary>Passive target: takes damage and Break, never attacks.</summary>
        Idle,
        /// <summary>Guarding target: frontal hits are guarded (residual health damage) and drain the guard meter; guard break at 0.</summary>
        Guarding,
        /// <summary>Telegraphed swing on a configurable tell so reaction windows can be measured.</summary>
        TelegraphedSwing,
        /// <summary>Perfect-guard trainer: deflectable swing on a fixed cadence with a countdown cue; the active tick is exposed for the overlay.</summary>
        PerfectGuardTrainer,
    }

    /// <summary>Effigy attack cycle (a tiny fixed state machine; the effigy has no brain).</summary>
    public enum EffigyAttackPhase : byte { Idle, Telegraph, Active, Recover, GuardBroken, Stagger, Riposte }
}
