// Bellwrought.Contracts — combatant, damage, guard, lock, world-query interfaces. Root-owned.
using System;
using UnityEngine;

namespace Bellwrought
{
    public readonly struct ZoneMultipliers
    {
        public readonly float Health;
        public readonly float Break;
        public ZoneMultipliers(float health, float brk) { Health = health; Break = brk; }
        public static readonly ZoneMultipliers One = new ZoneMultipliers(1f, 1f);
    }

    public readonly struct KnockbackSpec
    {
        public readonly float Metres;
        public readonly float Seconds;
        public readonly KnockbackDirection Direction;
        public readonly Vector3 Authored;
        public KnockbackSpec(float metres, float seconds, KnockbackDirection direction, Vector3 authored)
        {
            Metres = metres; Seconds = seconds; Direction = direction; Authored = authored;
        }
        public static readonly KnockbackSpec None = new KnockbackSpec(0f, 0f, KnockbackDirection.FromContactNormal, Vector3.zero);
    }

    /// <summary>Everything an IDamageable needs to know about the hit that is being applied.</summary>
    public readonly struct HitContext
    {
        public readonly long Tick;
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker;
        public readonly CombatantId Target;
        public readonly int AttackIdHash;
        public readonly float ChargeFraction;
        public readonly HurtZone Zone;
        public readonly SurfaceFamily Surface;
        public readonly ContactBand Band;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly int HurtboxIndex;

        public HitContext(long tick, AttackInstanceId instance, CombatantId attacker, CombatantId target,
            int attackIdHash, float chargeFraction, HurtZone zone, SurfaceFamily surface, ContactBand band,
            Vector3 point, Vector3 normal, int hurtboxIndex)
        {
            Tick = tick; Instance = instance; Attacker = attacker; Target = target; AttackIdHash = attackIdHash;
            ChargeFraction = chargeFraction; Zone = zone; Surface = surface; Band = band; Point = point; Normal = normal;
            HurtboxIndex = hurtboxIndex;
        }
    }

    /// <summary>
    /// Returned by IDamageable.ApplyHealthDamage (A4 CR-1). The resolver uses HealthApplied and
    /// BreakApplied for statistics, Toll, hit-stop severity and HUD — never the requested amounts.
    /// </summary>
    public readonly struct DamageResult
    {
        public readonly float HealthApplied;
        public readonly float BreakApplied;
        public readonly float OverflowDiscarded;
        public readonly DamageReason Reason;
        public readonly int HurtboxIndex;

        public DamageResult(float healthApplied, float breakApplied, float overflowDiscarded, DamageReason reason, int hurtboxIndex)
        {
            HealthApplied = healthApplied; BreakApplied = breakApplied; OverflowDiscarded = overflowDiscarded;
            Reason = reason; HurtboxIndex = hurtboxIndex;
        }

        public static DamageResult Refused(DamageReason reason) => new DamageResult(0f, 0f, 0f, reason, -1);
        public bool Applied => HealthApplied > 0f || BreakApplied > 0f;
    }

    /// <summary>A sim-side capsule at one tick (baked hurtbox or weapon shape).</summary>
    public readonly struct Capsule
    {
        public readonly Vector3 A;
        public readonly Vector3 B;
        public readonly float Radius;
        public Capsule(Vector3 a, Vector3 b, float radius) { A = a; B = b; Radius = radius; }
    }

    public interface ICombatant
    {
        CombatantId Id { get; }
        Team Team { get; }
        bool IsDead { get; }
        /// <summary>Planar sim position (Y = arena floor).</summary>
        Vector3 SimPosition { get; }
        float FacingYawDegrees { get; }
        /// <summary>Origin for the wall linecast that blocks damage through ArenaSolid.</summary>
        Vector3 ChestPoint { get; }
        bool IsInvulnerable(long tick);
        bool HasHyperarmorAgainst(InterruptClass cls, long tick);
        int HurtboxCount { get; }
        /// <summary>Baked hurtbox capsule at tick + subTick (0..1), in world space. Disabled (unexposed) hurtboxes return radius ≤ 0.</summary>
        void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface);
        /// <summary>Sim-side body volume used for soft collision (A3 §3.6); radius ≤ 0 when the combatant has none.</summary>
        void GetBodyVolume(long tick, out Capsule capsule);
    }

    public interface IDamageable : ICombatant
    {
        float Health { get; }
        float MaxHealth { get; }
        ZoneMultipliers ZoneMultiplier(HurtZone zone);
        /// <summary>Called by CombatResolver only. Bosses clamp to phase floors and report overflow.</summary>
        DamageResult ApplyHealthDamage(float amount, in HitContext ctx);
        void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx);
        void MarkDead(in HitContext ctx);
    }

    public interface IBreakable
    {
        float BreakMeter { get; }
        float BreakThreshold { get; }
        /// <summary>True during Stagger, recovery lockout, PhaseTransition, or a locked phase floor.</summary>
        bool BreakLocked { get; }
        /// <summary>Returns the amount actually applied. Owner emits BreakOccurred when the threshold is crossed.</summary>
        float ApplyBreak(float amount, in HitContext ctx);
    }

    /// <summary>Optional per-combatant veto before geometry (duo tokens, Veyr mirror). Must be pure.</summary>
    public interface IHitReceiver
    {
        bool PreFilter(in HitRequest request, out DamageReason reason);
    }

    public readonly struct ActiveAttackView
    {
        public readonly AttackInstanceId Instance;
        public readonly int AttackIdHash;
        public readonly int ActiveWindowIndex;
        public readonly float ChargeFraction;
        public ActiveAttackView(AttackInstanceId instance, int attackIdHash, int activeWindowIndex, float chargeFraction)
        {
            Instance = instance; AttackIdHash = attackIdHash; ActiveWindowIndex = activeWindowIndex; ChargeFraction = chargeFraction;
        }
    }

    public interface IAttackSource : ICombatant
    {
        AttackInstanceId CurrentInstance { get; }
        /// <summary>Weapon Break multiplier for players (1.00 / 1.32 / 0.90); 1 for bosses.</summary>
        float BreakMultiplier { get; }
        bool TryGetActiveAttack(out ActiveAttackView view);
    }

    public interface IGuardSource : ICombatant
    {
        bool IsGuarding { get; }
        /// <summary>125 for the player.</summary>
        float GuardArcDegrees { get; }
        float GuardStability { get; }
        float PerfectGuardStaminaScale { get; }
        /// <summary>Tick of the fresh guard press that opened the perfect window; -1 when none.</summary>
        long GuardPressTick { get; }
        float Stamina { get; }
        void ApplyStaminaDamage(float amount, in HitContext ctx);
        void GuardBreak(in HitContext ctx);
        void OpenCounterWindow(int attackIdHash, in HitContext ctx);
    }

    public interface ILockTarget
    {
        CombatantId Id { get; }
        /// <summary>Smoothed lock point; never snaps to a crown tip (§18.3).</summary>
        Vector3 LockPoint(long tick);
        bool IsLockable { get; }
        int LockPriority { get; }
    }

    public readonly struct RecentAction
    {
        public readonly PlayerAction Action;
        public readonly long StartTick;
        public readonly long EndTick;
        public readonly bool Landed;
        public RecentAction(PlayerAction action, long startTick, long endTick, bool landed)
        {
            Action = action; StartTick = startTick; EndTick = endTick; Landed = landed;
        }
    }

    /// <summary>
    /// Read-only committed-state view of the player for boss brains (A4 CR-4). Contains no input
    /// types and nothing about pending or buffered input; Healing becomes true when the drink
    /// animation starts, never on the button press.
    /// </summary>
    public interface IPlayerObservable
    {
        CombatantId Id { get; }
        Vector3 SimPosition { get; }
        Vector3 Forward { get; }
        Vector3 Velocity { get; }
        PlayerCommittedState State { get; }
        long StateEnteredTick { get; }
        bool GuardActive { get; }
        bool IsInIFrames { get; }
        /// <summary>Guard activations in the last 4 s (past evidence, §15.4).</summary>
        int GuardStreak4s { get; }
        float RetreatDistanceLast1_5s { get; }
        int RecentActionCount { get; }
        RecentAction GetRecentAction(int index);
    }

    /// <summary>Static-geometry queries only. PhysX implementation in Core; planar fake in tests.</summary>
    public interface IWorldQuery
    {
        bool CapsuleSweep(Vector3 p0, Vector3 p1, float radius, Vector3 delta, int mask,
            out Vector3 hitPoint, out Vector3 hitNormal, out float hitFraction);
        bool Linecast(Vector3 from, Vector3 to, int mask);
        int OverlapCapsule(Vector3 p0, Vector3 p1, float radius, int mask, Span<int> results);
    }

    /// <summary>Boss body must exit a persisting overlap on its next Reposition/Recover (A3 request 7).</summary>
    public interface IBodyOverlapResolver
    {
        void OnBodyOverlapPersisting(CombatantId player, float seconds);
    }
}
