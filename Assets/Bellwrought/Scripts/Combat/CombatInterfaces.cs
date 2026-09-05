// Bellwrought.Combat — the small interfaces the resolver and HitDetection need beyond Contracts. Player and Bosses
// implement them; Combat never references either assembly (SHARED_CONTRACTS §9 direction rule).
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>
    /// An attacker whose hit truth comes from a baked <see cref="HitShapeTrack"/>: exposes the running definition,
    /// the tick its timeline started, per-window instance ids and the sim root pose at a tick (current or previous).
    /// </summary>
    public interface IAttackTrackSource : IAttackSource
    {
        /// <summary>The definition whose timeline is running; null outside attack states.</summary>
        AttackDefinition ActiveDefinition { get; }
        /// <summary>Tick at which <see cref="ActiveDefinition"/>'s local tick 0 happened.</summary>
        long ActiveAttackStartTick { get; }
        /// <summary>Instance minted at state entry (parent of any newInstance windows).</summary>
        AttackInstanceId ParentInstance { get; }
        /// <summary>Instance for the given active window: the parent unless the window has newInstance (then minted once, cached).</summary>
        AttackInstanceId InstanceForWindow(int windowIndex);
        /// <summary>Sim root pose (planar position, facing yaw) at <paramref name="tick"/>; implementations keep at least the previous tick.</summary>
        void GetRootPose(long tick, out Vector3 position, out float yawDegrees);
    }

    /// <summary>Toll bookkeeping owned by PlayerResources; the resolver reports the facts, the account applies BALANCE §4 caps. Returns the Toll actually granted.</summary>
    public interface ITollAccount
    {
        float OnPerfectGuard(InterruptClass severity, AttackInstanceId instance, long tick);
        float OnBreakCaused(AttackInstanceId byInstance, long tick);
        float OnCloseCall(AttackInstanceId instance, long tick);
        float OnOwnHitLanded(AttackDefinition attack, AttackInstanceId instance, bool targetInRecoveryOrStagger, long tick);
        /// <summary>A hostile instance contacted the player inside dodge i-frames (opens the 1.0 s dodge follow-up Toll window).</summary>
        void OnCleanDodge(AttackInstanceId instance, long tick);
    }

    /// <summary>Optional on guardians: same-tick notification of the guard outcome (state machine enters GuardImpact / Deflect / GuardBreak without waiting for the bus flush).</summary>
    public interface IGuardOutcomeReceiver
    {
        void OnGuardOutcome(HitOutcome outcome, in HitContext context);
    }

    /// <summary>Attackers that want to know how their own hits resolved (Glaive Reaping Passage gating, light-chain bookkeeping).</summary>
    public interface IAttackFeedback
    {
        void OnOwnAttackOutcome(in HitRequest request, HitOutcome outcome, float healthApplied, float breakApplied);
    }

    /// <summary>Answering Cut stance (§13.1): while active, the first frontal deflectable instance is perfect-deflected automatically.</summary>
    public interface IDeflectStance
    {
        bool IsDeflectStanceActive(long tick);
        void OnStanceDeflected(in HitRequest request);
    }

    /// <summary>Optional on bosses: Break damage is ×1.25 while the target is in Recover/Stagger (spec §12.7, BALANCE §4).</summary>
    public interface IRecoveryStateProvider
    {
        bool IsInRecoveryOrStagger(long tick);
    }

    /// <summary>
    /// Optional on bosses with a guard meter (Dame Avel 110, Odran, the Practice Effigy; D-009). While the guard is active and
    /// the hit is frontal, the resolver routes a guardable player hit through the boss-guard path instead of Finalize:
    /// health = raw × <see cref="GuardResidualFraction"/> (through IDamageable.ApplyHealthDamage), guard damage =
    /// rules.GuardDamageFor(attack.GuardDamageClass) (attack.GuardPressure when the class is None) through
    /// <see cref="ApplyGuardDamage"/>, no Break intake, no reaction; the resolver publishes <c>Guarded</c> and, when the
    /// meter reaches 0, calls <see cref="OnGuardBroken"/> and publishes <c>GuardBroken</c>. The owner never publishes those
    /// two events itself and never subtracts health in this path.
    /// </summary>
    public interface IBossGuard
    {
        bool IsGuardActive(long tick);
        /// <summary>Frontal arc in degrees (the effigy uses 125).</summary>
        float GuardArcDegrees { get; }
        /// <summary>Fraction of health damage that still lands while guarding (0.20 = the player's 80% reduction).</summary>
        float GuardResidualFraction { get; }
        float GuardMeter { get; }
        /// <summary>Returns the guard damage actually applied (0 when the guard was already broken or locked).</summary>
        float ApplyGuardDamage(float amount, in HitContext ctx);
        /// <summary>The meter reached 0 on this hit: enter the GuardBroken stagger (StaggerKind.GuardBroken).</summary>
        void OnGuardBroken(in HitContext ctx);
    }

    /// <summary>Encounter flow flags the resolver consults (A3 §7 director). Default: everything allowed, not Practice.</summary>
    public interface ICombatDirector
    {
        bool PlayerDamageAllowed(long tick);
        bool TollGainAllowed(long tick);
        bool BreakAllowed(CombatantId target, long tick);
        bool IsPractice { get; }
        int PhaseReached { get; }
    }

    public sealed class DefaultCombatDirector : ICombatDirector
    {
        public static readonly DefaultCombatDirector Instance = new DefaultCombatDirector();
        public bool PlayerDamageAllowed(long tick) => true;
        public bool TollGainAllowed(long tick) => true;
        public bool BreakAllowed(CombatantId target, long tick) => true;
        public bool IsPractice => false;
        public int PhaseReached => 0;
    }

    /// <summary>FNV-1a 64 mixing for the per-tick replay hash (A3 §2.8). Same seed + same intents ⇒ same hash.</summary>
    public static class ReplayHash
    {
        public const ulong Offset = 14695981039346656037ul;
        private const ulong Prime = 1099511628211ul;

        public static ulong Mix(ulong h, ulong v)
        {
            for (int i = 0; i < 8; i++)
            {
                h ^= (byte)(v & 0xFF);
                h *= Prime;
                v >>= 8;
            }
            return h;
        }

        public static ulong Mix(ulong h, long v) => Mix(h, (ulong)v);
        public static ulong Mix(ulong h, int v) => Mix(h, (ulong)(uint)v);
        public static ulong Mix(ulong h, float v) => Mix(h, (ulong)(uint)System.BitConverter.SingleToInt32Bits(v));
        public static ulong Mix(ulong h, Vector3 v) => Mix(Mix(Mix(h, v.x), v.y), v.z);
    }
}
