// Bellwrought.Combat — synthesizes a placeholder 60 Hz capsule track from the weapon chain and a ProceduralArc
// (D-006 says hit truth is baked from clips by Bellwrought.Editor.HitShapeBaker; until B4's clips exist the Lab needs
// a deterministic stand-in that the same HitDetection consumes). Tracks carry HitShapeSource.Synthesized so the
// importer/validator can refuse to ship them.
using UnityEngine;

namespace Bellwrought.Combat
{
    public static class HitShapeSynthesizer
    {
        /// <summary>Grip offset in the wielder's root frame before the swing yaw is applied (right hand, slightly forward).</summary>
        public const float GripRight = 0.18f;
        public const float GripForward = 0.20f;
        /// <summary>Thrust kinds translate the grip forward by this many metres × reachScale over the active span.</summary>
        public const float ThrustExtensionMetres = 0.55f;
        /// <summary>Radial kinds place the extra ground sphere this far forward.</summary>
        public const float RadialCentreForward = 1.0f;
        public const float RadialCentreHeight = 0.35f;

        public static HitShapeTrack Synthesize(AttackDefinition def, WeaponDefinition weapon)
        {
            HitShapeTrack track = new HitShapeTrack();
            if (def == null) return track;
            AttackTicks t = def.Ticks;
            int last = t.RecoveryEndMax > t.RecoveryEnd ? t.RecoveryEndMax : t.RecoveryEnd;
            if (t.LastActiveEnd > last) last = t.LastActiveEnd;
            int sampleCount = last + 1;
            int chainLength = weapon != null ? weapon.ChainLength : 0;
            bool radial = def.Arc.radialMetres > 0f;
            int total = chainLength + (radial ? 1 : 0);
            if (total == 0 || def.Arc.kind == ArcKind.None)
            {
                // No hitting capsules (stance, leap, dodge, phial): an empty track is the honest answer.
                return track;
            }
            int n = total * sampleCount;
            Vector3[] a = new Vector3[n];
            Vector3[] b = new Vector3[n];
            float[] r = new float[n];
            ContactBand[] bands = new ContactBand[total];
            int[] sets = new int[total];
            for (int c = 0; c < chainLength; c++)
            {
                CapsuleChainLink link = weapon.ChainLink(c);
                bands[c] = link.band;
                sets[c] = link.shapeSet;
            }
            if (radial)
            {
                bands[total - 1] = ContactBand.Head;
                sets[total - 1] = 1;
            }
            int s = t.FirstActiveStart;
            int e = t.LastActiveEnd;
            ProceduralArc arc = def.Arc;
            float reach = arc.reachScale > 0f ? arc.reachScale : 1f;
            for (int tick = 0; tick < sampleCount; tick++)
            {
                float u;
                if (e <= s) u = tick >= s ? 1f : 0f;
                else
                {
                    u = (tick - s) / (float)(e - s);
                    if (u < 0f) u = 0f; else if (u > 1f) u = 1f;
                }
                float yaw = arc.startYaw + (arc.endYaw - arc.startYaw) * u;
                float pitch = arc.startPitch + (arc.endPitch - arc.startPitch) * u;
                float yr = yaw * Mathf.Deg2Rad;
                float pr = pitch * Mathf.Deg2Rad;
                Vector3 axis = new Vector3(Mathf.Cos(pr) * Mathf.Sin(yr), Mathf.Sin(pr), Mathf.Cos(pr) * Mathf.Cos(yr));
                Vector3 grip = new Vector3(GripRight * Mathf.Cos(yr) + GripForward * Mathf.Sin(yr), arc.gripHeight, -GripRight * Mathf.Sin(yr) + GripForward * Mathf.Cos(yr));
                if (arc.kind == ArcKind.Thrust)
                {
                    float ext = ThrustExtensionMetres * reach * (u * u * (3f - 2f * u));
                    grip += new Vector3(Mathf.Sin(yr), 0f, Mathf.Cos(yr)) * ext;
                }
                for (int c = 0; c < chainLength; c++)
                {
                    CapsuleChainLink link = weapon.ChainLink(c);
                    int k = tick * total + c;
                    a[k] = grip + axis * (link.restA.z * reach);
                    b[k] = grip + axis * (link.restB.z * reach);
                    r[k] = link.radius;
                }
                if (radial)
                {
                    int k = tick * total + (total - 1);
                    Vector3 centre = new Vector3(0f, RadialCentreHeight, RadialCentreForward * reach);
                    a[k] = centre;
                    b[k] = centre;
                    r[k] = arc.radialMetres;
                }
            }
            track.Set(total, sampleCount, a, b, r, bands, sets, HitShapeSource.Synthesized, "");
            return track;
        }
    }
}
