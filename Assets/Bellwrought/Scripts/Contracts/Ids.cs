// Bellwrought.Contracts — identifiers and closed vocabularies. Root-owned; see Docs/SHARED_CONTRACTS.md.
using System;

namespace Bellwrought
{
    /// <summary>Stable per-encounter combatant id. 0 = none.</summary>
    public readonly struct CombatantId : IEquatable<CombatantId>
    {
        public readonly int Value;
        public CombatantId(int value) { Value = value; }
        public static readonly CombatantId None = new CombatantId(0);
        public bool IsNone => Value == 0;
        public bool Equals(CombatantId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is CombatantId o && Equals(o);
        public override int GetHashCode() => Value;
        public override string ToString() => "C" + Value;
        public static bool operator ==(CombatantId a, CombatantId b) => a.Value == b.Value;
        public static bool operator !=(CombatantId a, CombatantId b) => a.Value != b.Value;
    }

    /// <summary>
    /// One attack *instance*: minted at state entry (or by a HitWindow with newInstance) as
    /// (owner &lt;&lt; 32) | sequence. One hit per target per instance; perfect guard once per instance.
    /// </summary>
    public readonly struct AttackInstanceId : IEquatable<AttackInstanceId>
    {
        public readonly ulong Value;
        public AttackInstanceId(ulong value) { Value = value; }
        public static readonly AttackInstanceId None = new AttackInstanceId(0);
        public bool IsNone => Value == 0;
        public CombatantId Owner => new CombatantId((int)(Value >> 32));
        public uint Sequence => (uint)(Value & 0xFFFFFFFFu);
        public static AttackInstanceId Mint(CombatantId owner, uint sequence) =>
            new AttackInstanceId(((ulong)(uint)owner.Value << 32) | sequence);
        public bool Equals(AttackInstanceId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is AttackInstanceId o && Equals(o);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => "A" + Owner.Value + ":" + Sequence;
        public static bool operator ==(AttackInstanceId a, AttackInstanceId b) => a.Value == b.Value;
        public static bool operator !=(AttackInstanceId a, AttackInstanceId b) => a.Value != b.Value;
    }

    public enum Team : byte { Player, Boss, Neutral }

    /// <summary>Hurt-reaction severity and the class hyperarmor windows resist (A3 §1.2, request 3).</summary>
    public enum InterruptClass : byte { Light, Medium, Heavy, Grab }

    /// <summary>Duo scheduling class (A4 §7.2): High = damage ≥ 24 or guard pressure ≥ 40.</summary>
    public enum DamageClass : byte { Low, Medium, High }

    /// <summary>Who may deflect the attack (A4 CR-6). Root-Crown Sweep = VigilArtOnly.</summary>
    public enum DeflectableBy : byte { None, PerfectGuard, VigilArtOnly }

    public enum HurtZone : byte { Body, Head, Shoulder, Leg, Crown, WeakPoint, Weapon, Armor }

    /// <summary>Impact audio family carried by every hurtbox (§24.4).</summary>
    public enum SurfaceFamily : byte { Flesh, Iron, Brass, Glass, Root, Bone, Wax, Stone, Cloth, Mud }

    /// <summary>Which part of the weapon capsule chain made contact (§13.3 Funeral Pin blade vs shaft).</summary>
    public enum ContactBand : byte { Blade, Shaft, Head, Haft }

    /// <summary>
    /// What a landed hit does to the thing it lands on. <see cref="Knockdown"/> is produced by
    /// Bellwrought.Combat.ImpactProfile.ReactionFor for an InterruptClass.Heavy + DamageClass.High attack — the whole
    /// animal arriving, a landing or a charge — and is bounded by CombatResolver's own lockout so it can never chain.
    /// Before Wave F nothing produced it and the 96-tick hurt_knockdown clip could not play.
    /// </summary>
    public enum ReactionKind : byte { None, LightStagger, HeavyStagger, Knockdown, Grabbed }

    public enum RefusalReason : byte { NoStamina, NoToll, WrongState, NoTarget, ControlLocked }

    /// <summary>Why a hit request produced no damage or reduced damage (A4 CR-1, A6 HitRejected).</summary>
    public enum DamageReason : byte
    {
        Ok, Invalid, AttackerDead, Dead, SameTeam, ControlLocked, Duplicate, Wall,
        Invulnerable, PostHitProtection, ThresholdLocked, ArmorAbsorbed
    }

    public enum HitOutcome : byte { Ignored, Pending, Guarded, PerfectGuarded, HitLanded, Lethal, Dodged }

    /// <summary>Boss-visible committed player state (A4 CR-4). Never carries pending input.</summary>
    public enum PlayerCommittedState : byte
    {
        Idle, Moving, Attacking, Guarding, Dodging, Healing, Hurt, Downed, GuardBroken, Grabbed,
        Dead, ControlLocked, Interacting, Victory
    }

    public enum PlayerAction : byte
    {
        Light, Heavy, Dodge, Guard, Utility, WeaponArt, Phial, HardLock, TargetSwitch, Interact, Pause
    }

    /// <summary>
    /// The 36 player states (A3 §1.2, plus <see cref="Knockdown"/> in Wave F). Only PlayerStateMachine writes this.
    /// New members are APPENDED, never inserted: the numeric values are what a serialized field would carry.
    /// </summary>
    public enum PlayerState : byte
    {
        Locomotion,
        Light1, Light2, Light3,
        HeavyWindup, HeavyActive, ChargeHold, ChargedRelease,
        Dodge, DodgeAttack,
        GuardEnter, GuardLoop, GuardImpact, Deflect, GuardCounter, GuardExit, GuardBreak,
        Utility, Heal,
        ArtVigilStance, ArtVigilDeflectCut, ArtVigilTimeoutCut,
        ArtMaulLeap, ArtMaulLand,
        ArtGlaivePart1, ArtGlaivePart2, ArtGlaivePart3, ArtGlaiveRecover,
        HurtLight, HurtHeavy, Grabbed,
        Death, ControlLocked, Victory, Interact,
        /// <summary>Wave F: the reaction that plays unfinished_hurt_knockdown — 96 ticks, down at 34, rising at 54. Appended, see above.</summary>
        Knockdown
    }

    /// <summary>The 12 required boss states (§10.7).</summary>
    public enum BossState : byte
    {
        Dormant, Intro, Acquire, Reposition, Telegraph, Attack, Recover, PhaseTransition,
        Stagger, RiposteWindow, Death, EncounterComplete
    }

    public enum StaggerKind : byte { Break, Impact, GuardBroken, ArmorBreak }

    public enum ClockMode : byte { Realtime, FixedStepCapture }

    public enum WeaponId : byte { None, VigilBlade, GraveMaul, ThornGlaive }

    public enum TollSource : byte
    {
        PerfectGuard, DodgeFollowUp, LightChain, RecoveryHeavy, Break, CloseCall,
        WeaponArt, Death, Decay, Practice, Resonance
    }

    public enum StaminaSource : byte { Action, GuardHit, Regen, Exhaustion, Reset, Resonance }

    public enum HealthSource : byte { Hit, GuardResidual, Phial, Reset, Resonance, Transition }

    public enum WeaponArtResult : byte { Deflected, Timeout, LandedDirect, LandedOuter, Part1, Part2, Part3, Missed }

    public enum PhialPhase : byte { Started, Applied, Interrupted, Finished }

    /// <summary>
    /// Why a hard lock changed. D-024d appended OutOfRange and LineOfSight: lock now has a maximum distance and a real
    /// sight test, and a HUD or camera that is told only "TargetInvalid" cannot tell the player which rule ended it.
    /// Appended at the end so no persisted ordinal moves.
    /// </summary>
    public enum LockChangeReason : byte { Toggle, Switch, TargetInvalid, Death, ControlLock, OutOfRange, LineOfSight }

    public enum ControlLockReason : byte { ArenaIntro, PhaseTransition, Cinematic, Death, Victory, Pause }

    public enum SceneFlowKind : byte { FadeBegin, Loading, SceneReady, Unloaded, FadeEnd }

    public enum CueSeverity : byte { Low, Medium, High }

    /// <summary>Accessibility pairing carried by every telegraph (§11.6, §23.9): shape/sound, never colour alone.</summary>
    public enum AccessibilityTag : byte
    {
        None, Undeflectable, FloorRing, FloorLane, FloorStrip, FloorScar, Projectile, Grab, Beam, Transition, Handoff
    }

    public enum PunishClass : byte { None, Light, Medium, Heavy, Major }

    public enum Difficulty : byte { Standard, Rehearsal, Ordeal }

    public enum InputPhase : byte { Pressed, Released, Held }

    public enum KnockbackDirection : byte { FromContactNormal, AwayFromAttacker, Authored }

    /// <summary>
    /// Project-wide attack/branch/group id hash: FNV-1a 32-bit over the UTF-16 code units (D-019; requested by B2 and B5).
    /// Stable across runs, Mono/IL2CPP and Unity versions, unlike string.GetHashCode. 0 for null/empty (the empty id is invalid).
    /// HitRequest.AttackIdHash / HitContext.AttackIdHash are produced only by this function.
    /// (Inside a type that declares an int field named AttackIdHash, call it as Bellwrought.AttackIdHash.Of.)
    /// </summary>
    public static class AttackIdHash
    {
        public static int Of(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            uint h = 2166136261u;
            for (int i = 0; i < id.Length; i++)
            {
                h ^= id[i];
                h *= 16777619u;
            }
            unchecked { return (int)h; }
        }
    }

    /// <summary>Which settings sections changed; carried by <see cref="SettingsChanged"/> so subscribers re-apply only what moved (from B1's Core copy, D-019).</summary>
    [System.Flags]
    public enum SettingsSection : byte
    {
        None = 0,
        Display = 1,
        Camera = 2,
        Controls = 4,
        Audio = 8,
        Accessibility = 16,
        All = Display | Camera | Controls | Audio | Accessibility,
    }
}
