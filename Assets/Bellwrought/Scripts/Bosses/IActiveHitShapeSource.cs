// Bellwrought.Bosses — attacker-side hit-shape surface for HitDetection (B2). Boss attacks emit HitRequests the same way player
// weapons do: HitDetection sweeps the attacker's active capsules against target hurtboxes and hands HitRequests to the
// CombatResolver, which alone decides outcomes and calls IDamageable. This interface is the boss framework's half of that
// handshake; B2's HitShapeTrack (baked at 60 Hz by HitShapeBaker) is the intended data source once Bellwrought.Combat exists.
// Requested for Contracts (see B5 report, shared-contract change 1) so Combat does not have to reference Bosses.
namespace Bellwrought.Bosses
{
    public interface IActiveHitShapeSource : IAttackSource
    {
        /// <summary>Number of capsules currently active (0 outside an active window).</summary>
        int ActiveHitShapeCount { get; }
        /// <summary>World-space capsule at tick + subTick (0..1) for sub-sampled sweeps (SHARED_CONTRACTS §4).</summary>
        void GetActiveHitShape(int index, long tick, float subTick, out Capsule capsule, out ContactBand band);
        /// <summary>Contact classification of the current step (guard / perfect-guard resolution needs these per HitRequest).</summary>
        bool TryGetActiveStepFacts(out DeflectableBy deflectable, out DamageClass damageClass, out InterruptClass interruptClass);
    }
}
