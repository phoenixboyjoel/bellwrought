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

        /// <summary>
        /// Placeholder root-space track for an attacker that has no baked clip yet: ONE capsule reaching forward from the
        /// chest, optionally rotating across <paramref name="arcDegrees"/> over the active window. Bosses and the Practice
        /// Effigy use it so their attacks travel the SAME HitDetection path the player's weapons do (SHARED_CONTRACTS §8
        /// "boss bodies implement IAttackTrackSource"); the geometry is a stand-in, the path is not.
        ///
        /// Samples outside [<paramref name="activeStartTick"/>, <paramref name="activeEndTick"/>) carry radius 0, so
        /// HitShapeTrack reports "no capsule here" and HitDetection can never sweep a tick the owner has not opened.
        /// The track is marked <see cref="HitShapeSource.Synthesized"/> exactly like the weapon stand-in above, so the
        /// importer, the validator and the analysis ledger all see that it is placeholder geometry.
        ///
        /// Angle convention matches the owners this replaces: progress u = (localTick - activeStart) / windowLength,
        /// angle = -arc/2 + arc*u, applied about +Y to the root's +Z. arcDegrees 0 gives a static frontal capsule.
        /// </summary>
        public static HitShapeTrack SynthesizeFrontalArc(int activeStartTick, int activeEndTick, float chestHeight,
            float innerMetres, float reachMetres, float capsuleRadius, float arcDegrees, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || reachMetres <= 0f || capsuleRadius <= 0f) return track;
            int sampleCount = activeEndTick;
            Vector3[] a = new Vector3[sampleCount];
            Vector3[] b = new Vector3[sampleCount];
            float[] r = new float[sampleCount];
            Vector3 chest = new Vector3(0f, chestHeight, 0f);
            for (int t = 0; t < sampleCount; t++)
            {
                if (t < activeStartTick) { a[t] = chest; b[t] = chest; r[t] = 0f; continue; }
                float u = (t - activeStartTick) / (float)window;
                float angle = (-arcDegrees * 0.5f + arcDegrees * u) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                a[t] = chest + dir * innerMetres;
                b[t] = chest + dir * (innerMetres + reachMetres);
                r[t] = capsuleRadius;
            }
            track.Set(1, sampleCount, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Synthesized, "");
            return track;
        }

        // ================================================================================================
        // D-7: the rest of the placeholder vocabulary. SynthesizeFrontalArc above is a bite and a paw sweep;
        // it is NOT a floor ring, a body charge, a landing or a dragged chain, and using it for all five was
        // the whole D-7 finding. Everything below is still HitShapeSource.Synthesized placeholder geometry
        // on the SAME HitShapeTrack that HitDetection sweeps — one detection path, five honest shapes.
        //
        // Shared conventions with SynthesizeFrontalArc: root-local frame (+Z forward, +Y up, origin at the
        // feet), sampleCount = activeEndTick, every sample before activeStartTick carries radius 0 so no tick
        // the owner has not opened can ever be swept.
        // ================================================================================================

        /// <summary>
        /// A charging body: one capsule laid ACROSS the front of the chest, <paramref name="forwardMetres"/> ahead of the
        /// root and <paramref name="halfWidthMetres"/> to each side. This is the shape a shoulder rush actually presents —
        /// wide and shallow, so it can be side-stepped but not walked around — where a forward spike is neither.
        /// The capsule does not move in the root frame; the charge itself is the owner's authored displacement, which
        /// HitDetection already sweeps between GetRootPose(tick-1) and GetRootPose(tick).
        /// </summary>
        public static HitShapeTrack SynthesizeBodyFront(int activeStartTick, int activeEndTick, float height,
            float forwardMetres, float halfWidthMetres, float capsuleRadius, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || capsuleRadius <= 0f || halfWidthMetres < 0f) return track;
            int sampleCount = activeEndTick;
            Vector3[] a = new Vector3[sampleCount];
            Vector3[] b = new Vector3[sampleCount];
            float[] r = new float[sampleCount];
            Vector3 left = new Vector3(-halfWidthMetres, height, forwardMetres);
            Vector3 right = new Vector3(halfWidthMetres, height, forwardMetres);
            for (int t = 0; t < sampleCount; t++)
            {
                a[t] = left; b[t] = right;
                r[t] = t < activeStartTick ? 0f : capsuleRadius;
            }
            track.Set(1, sampleCount, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Synthesized, "");
            return track;
        }

        /// <summary>
        /// A landing / slam: one UPRIGHT capsule on the root axis, from the floor to <paramref name="height"/>, of
        /// <paramref name="radiusMetres"/>. Radial by construction, so a leap that lands beside the player misses on
        /// every side equally — which is what "one damage event, no invisible second shockwave" (§16.5) means
        /// geometrically. A forward capsule would instead make a landing behind the player harmless and a landing in
        /// front of them lethal, for no reason the player can see.
        /// </summary>
        public static HitShapeTrack SynthesizeGroundImpact(int activeStartTick, int activeEndTick, float height,
            float radiusMetres, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || radiusMetres <= 0f) return track;
            int sampleCount = activeEndTick;
            Vector3[] a = new Vector3[sampleCount];
            Vector3[] b = new Vector3[sampleCount];
            float[] r = new float[sampleCount];
            Vector3 low = new Vector3(0f, radiusMetres * 0.5f, 0f);
            Vector3 high = new Vector3(0f, height > radiusMetres ? height : radiusMetres, 0f);
            for (int t = 0; t < sampleCount; t++)
            {
                a[t] = low; b[t] = high;
                r[t] = t < activeStartTick ? 0f : radiusMetres;
            }
            track.Set(1, sampleCount, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Synthesized, "");
            return track;
        }

        /// <summary>
        /// A chain dragged along the floor: ONE low capsule from <paramref name="innerMetres"/> to
        /// <paramref name="innerMetres"/> + <paramref name="lengthMetres"/> out from the root, at
        /// <paramref name="height"/>, lying at <paramref name="startDegrees"/> from the root's +Z and turning by
        /// <paramref name="sweepDegrees"/> across the active window. It begins outside the body so the BODY never deals
        /// contact damage — §16.5's "the hound body does not also deal arbitrary contact damage" is geometry here, not a
        /// promise — and it is low enough to read and to dodge over.
        /// </summary>
        public static HitShapeTrack SynthesizeFloorTrail(int activeStartTick, int activeEndTick, float height,
            float innerMetres, float lengthMetres, float capsuleRadius, float startDegrees, float sweepDegrees, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || lengthMetres <= 0f || capsuleRadius <= 0f) return track;
            int sampleCount = activeEndTick;
            Vector3[] a = new Vector3[sampleCount];
            Vector3[] b = new Vector3[sampleCount];
            float[] r = new float[sampleCount];
            for (int t = 0; t < sampleCount; t++)
            {
                if (t < activeStartTick) { a[t] = Vector3.zero; b[t] = Vector3.zero; r[t] = 0f; continue; }
                float u = (t - activeStartTick) / (float)window;
                float rad = (startDegrees + sweepDegrees * u) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                a[t] = new Vector3(0f, height, 0f) + dir * innerMetres;
                b[t] = new Vector3(0f, height, 0f) + dir * (innerMetres + lengthMetres);
                r[t] = capsuleRadius;
            }
            track.Set(1, sampleCount, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Synthesized, "");
            return track;
        }

        /// <summary>
        /// An expanding planar ring, as <paramref name="segments"/> chord capsules around the root: the radius starts at
        /// <paramref name="startRadiusMetres"/> and grows at <paramref name="speedMetresPerSecond"/> until
        /// <paramref name="maxRadiusMetres"/>. Thickness is the COLLISION thickness (§15.9 keeps it below the art), and
        /// the capsule radius is half of it.
        ///
        /// A polygon of n chords inscribed at radius R leaves its inner edge at R·cos(pi/n); the default 16 segments keep
        /// that gap (about 2% of R) below the capsule radius for every radius this is used at, so the ring has no holes.
        /// This is the shape a ring attack IS: a player at 6 m is hit when the ring reaches 6 m and not before, which is
        /// exactly the "dodge through it" answer §16.5 authors and which no frontal capsule can express.
        /// </summary>
        public static HitShapeTrack SynthesizeExpandingRing(int activeStartTick, int activeEndTick, float height,
            float startRadiusMetres, float speedMetresPerSecond, float maxRadiusMetres, float thicknessMetres, int segments, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || thicknessMetres <= 0f || maxRadiusMetres <= 0f) return track;
            if (segments < 3) segments = 3;
            int sampleCount = activeEndTick;
            int n = segments * sampleCount;
            Vector3[] a = new Vector3[n];
            Vector3[] b = new Vector3[n];
            float[] r = new float[n];
            ContactBand[] bands = new ContactBand[segments];
            int[] sets = new int[segments];
            for (int c = 0; c < segments; c++) { bands[c] = band; sets[c] = 0; }
            float capsuleRadius = thicknessMetres * 0.5f;
            for (int t = 0; t < sampleCount; t++)
            {
                float radius = startRadiusMetres + speedMetresPerSecond * ((t - activeStartTick) * Sim.FixedDelta);
                bool live = t >= activeStartTick && radius <= maxRadiusMetres;
                if (radius > maxRadiusMetres) radius = maxRadiusMetres;
                for (int c = 0; c < segments; c++)
                {
                    int k = t * segments + c;
                    float a0 = (c * 360f / segments) * Mathf.Deg2Rad;
                    float a1 = ((c + 1) * 360f / segments) * Mathf.Deg2Rad;
                    a[k] = new Vector3(Mathf.Sin(a0) * radius, height, Mathf.Cos(a0) * radius);
                    b[k] = new Vector3(Mathf.Sin(a1) * radius, height, Mathf.Cos(a1) * radius);
                    r[k] = live ? capsuleRadius : 0f;
                }
            }
            track.Set(segments, sampleCount, a, b, r, bands, sets, HitShapeSource.Synthesized, "");
            return track;
        }

        /// <summary>
        /// A lane volley: <paramref name="lanes"/> evenly spread directions across <paramref name="laneSpreadDegrees"/>,
        /// each carrying <paramref name="perLane"/> shards <paramref name="spacingMetres"/> apart, all travelling out at
        /// <paramref name="speedMetresPerSecond"/> and vanishing past <paramref name="maxRangeMetres"/>. Every shard is
        /// one short capsule, so the track carries lanes × perLane capsules and the whole volley is ONE attack instance —
        /// the resolver's per-instance uniqueness then gives a player at most one shard, which is the honest reading of
        /// "3 lanes × 4 shards" as a pattern rather than twelve separate 12-damage hits.
        /// </summary>
        public static HitShapeTrack SynthesizeLaneVolley(int activeStartTick, int activeEndTick, float height, int lanes,
            int perLane, float laneSpreadDegrees, float spacingMetres, float speedMetresPerSecond, float shardRadius,
            float maxRangeMetres, ContactBand band)
        {
            HitShapeTrack track = new HitShapeTrack();
            int window = activeEndTick - activeStartTick;
            if (activeStartTick < 0 || window <= 0 || lanes <= 0 || perLane <= 0 || shardRadius <= 0f) return track;
            int shards = lanes * perLane;
            int sampleCount = activeEndTick;
            int n = shards * sampleCount;
            Vector3[] a = new Vector3[n];
            Vector3[] b = new Vector3[n];
            float[] r = new float[n];
            ContactBand[] bands = new ContactBand[shards];
            int[] sets = new int[shards];
            for (int c = 0; c < shards; c++) { bands[c] = band; sets[c] = 0; }
            for (int t = 0; t < sampleCount; t++)
            {
                float travelled = speedMetresPerSecond * ((t - activeStartTick) * Sim.FixedDelta);
                for (int lane = 0; lane < lanes; lane++)
                {
                    float deg = lanes == 1 ? 0f : -laneSpreadDegrees * 0.5f + laneSpreadDegrees * (lane / (float)(lanes - 1));
                    float rad = deg * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                    for (int s = 0; s < perLane; s++)
                    {
                        int c = lane * perLane + s;
                        int k = t * shards + c;
                        float along = travelled - s * spacingMetres;
                        bool live = t >= activeStartTick && along >= 0f && along <= maxRangeMetres;
                        float d = along < 0f ? 0f : along;
                        a[k] = new Vector3(0f, height, 0f) + dir * d;
                        b[k] = new Vector3(0f, height, 0f) + dir * (d + shardRadius);
                        r[k] = live ? shardRadius : 0f;
                    }
                }
            }
            track.Set(shards, sampleCount, a, b, r, bands, sets, HitShapeSource.Synthesized, "");
            return track;
        }
    }
}
