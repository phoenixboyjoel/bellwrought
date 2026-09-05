// Bellwrought.Contracts — hit requests from HitDetection to CombatResolver. Root-owned.
using UnityEngine;

namespace Bellwrought
{
    /// <summary>
    /// Produced by sweep tests between baked capsules (A3 §5.2). The resolver is the only consumer.
    /// TickFraction is the sub-tick moment of contact (t-1 + u) / 60 for the visible-contact probe.
    /// </summary>
    public readonly struct HitRequest
    {
        public readonly AttackInstanceId Instance;
        public readonly CombatantId Attacker;
        public readonly CombatantId Target;
        public readonly int AttackIdHash;
        public readonly long Tick;
        public readonly float TickFraction;
        public readonly int HurtboxIndex;
        public readonly HurtZone Zone;
        public readonly SurfaceFamily Surface;
        public readonly ContactBand Band;
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly float ChargeFraction;
        public readonly bool IsProjectile;
        public readonly int ProjectileId;

        public HitRequest(AttackInstanceId instance, CombatantId attacker, CombatantId target, int attackIdHash,
            long tick, float tickFraction, int hurtboxIndex, HurtZone zone, SurfaceFamily surface, ContactBand band,
            Vector3 point, Vector3 normal, float chargeFraction, bool isProjectile, int projectileId)
        {
            Instance = instance; Attacker = attacker; Target = target; AttackIdHash = attackIdHash; Tick = tick;
            TickFraction = tickFraction; HurtboxIndex = hurtboxIndex; Zone = zone; Surface = surface; Band = band;
            Point = point; Normal = normal; ChargeFraction = chargeFraction; IsProjectile = isProjectile;
            ProjectileId = projectileId;
        }

        public HitContext ToContext() =>
            new HitContext(Tick, Instance, Attacker, Target, AttackIdHash, ChargeFraction, Zone, Surface, Band, Point, Normal, HurtboxIndex);
    }
}
