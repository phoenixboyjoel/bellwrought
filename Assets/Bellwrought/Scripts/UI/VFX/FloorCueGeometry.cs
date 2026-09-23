// Bellwrought.Presentation — the floor cue's shape, as arithmetic (Wave J, lane J2).
//
// Everything here is static and Unity-object-free, so the claims the cue lives on — "the drawn edge is the edge that
// hurts", "the tell contracts and the hazard expands" — are EditMode-testable without a scene, a camera, or a frame.
//
// WHY A GENERATED MESH AND NOT A PARTICLE SYSTEM, AND NOT A LINERENDERER.
//   * Particles: D-016 budgets THREE persistent emitters for the whole arena and the arena currently uses zero. An
//     8.5 m ring made of particles would spend the entire budget on one attack, and `RESEARCH_atmosphere` §11 is
//     explicit that particles are not how a Souls hit reads.
//   * LineRenderer: the existing ring cues are LineRenderers and are right to be — at 0.03 m wide the billboard
//     alignment cannot be seen. A 0.50 m band at 8.5 m radius is a different object: `LineAlignment.View` would turn
//     it to face the camera and the "floor ring" would stand up as a vertical ribbon as the camera orbits. A mesh in
//     the XZ plane has no alignment to get wrong.
//   * A mesh is also the only form in which "the band that is drawn contains the band that hurts" is a checkable
//     statement about vertex positions rather than a statement about a renderer's width mode.
//
// ALPHA IS PRE-MULTIPLIED INTO THE VERTEX COLOUR. The shared VFX line material is additive (SrcBlend One, DstBlend
// One — `VfxPrefabGenerator.ConfigureAdditive`), and additive blending ignores the alpha channel. Writing
// `rgb * alpha` into the vertex colour makes the fade work whether the bound shader reads alpha or not.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>A5 palette bands, mirrored from `VfxPrefabGenerator` so the floor cue is the same brass and bone as every other cue.</summary>
    public static class FloorCuePalette
    {
        /// <summary>Telegraph cue core (A5: core value >= 0.75). The ring and the tell mark.</summary>
        public static readonly Color CueCore = new Color(0.96f, 0.93f, 0.84f, 1f);
        /// <summary>Old brass — the broken collar, and §16.7's "brass shard lanes" colour language.</summary>
        public static readonly Color Brass = new Color(0.78f, 0.62f, 0.30f, 1f);
    }

    public static class FloorCueGeometry
    {
        /// <summary>Longest chord a ring segment may span. 0.30 m keeps an 8.5 m ring visually round (178 segments).</summary>
        public const float MaxChordMetres = 0.30f;
        public const int MinRingSegments = 24;
        public const int MaxRingSegments = 256;

        /// <summary>
        /// How far outside its resting radius the tell mark starts. The mark GATHERS IN to the strike point over the
        /// tell; it never expands, because expansion is the hazard's motion and the warning must not speak the
        /// language of the thing it is warning about.
        /// </summary>
        public const float TellGatherScale = 2.2f;
        /// <summary>The tell mark is drawn thinner than the hazard so the two never read as the same object.</summary>
        public const float TellThicknessScale = 0.6f;
        /// <summary>A gathering mark brightens into the strike instead of fading out of it.</summary>
        public const float TellStartAlpha = 0.35f;
        /// <summary>
        /// Segments dropped from the tell mark, out of `RingSegmentsFor`, carrying the shared undeflectable
        /// "broken ring" language (`floorcue.broken_ring`, SHARED_CONTRACTS §8). The HAZARD ring is never broken: it
        /// is the hitbox, the hitbox is closed, and a gap in it would be a lie about where it is safe to stand.
        /// </summary>
        public const float TellGapFraction = 1f / 16f;

        /// <summary>Seconds the hazard band holds full brightness after reaching its maximum radius before it fades out.</summary>
        public const float HazardFadeSeconds = 0.18f;

        // ---------------------------------------------------------------- radii over time

        /// <summary>The hazard's leading radius at <paramref name="elapsedSeconds"/>, clamped at the authored maximum.</summary>
        public static float RingRadiusAt(in FloorCueRow row, float elapsedSeconds)
        {
            if (elapsedSeconds < 0f) elapsedSeconds = 0f;
            float r = row.startRadiusMetres + row.speedMetresPerSecond * elapsedSeconds;
            return r > row.maxRadiusMetres ? row.maxRadiusMetres : r;
        }

        /// <summary>
        /// The tell mark's radius. Starts at <see cref="TellGatherScale"/> x the strike radius and eases IN to the
        /// strike radius over the authored tell, then holds there: the mark is still on the stone, at full brightness,
        /// on the frame the collar lands.
        /// </summary>
        public static float TellRadiusAt(in FloorCueRow row, float elapsedSeconds)
        {
            float rest = row.startRadiusMetres;
            if (rest <= 0f) return 0f;
            float tell = row.tellSeconds;
            if (tell <= 0f) return rest;
            float u = elapsedSeconds / tell;
            if (u < 0f) u = 0f;
            if (u > 1f) u = 1f;
            float remaining = (1f - u) * (1f - u);              // ease-out: most of the travel happens early
            return rest + rest * (TellGatherScale - 1f) * remaining;
        }

        /// <summary>The tell mark's brightness: dim on the first frame, full on the strike.</summary>
        public static float TellAlphaAt(in FloorCueRow row, float elapsedSeconds)
        {
            float tell = row.tellSeconds;
            if (tell <= 0f) return 1f;
            float u = elapsedSeconds / tell;
            if (u < 0f) u = 0f;
            if (u > 1f) u = 1f;
            return TellStartAlpha + (1f - TellStartAlpha) * u;
        }

        /// <summary>
        /// The hazard band's brightness. Full while it is travelling — it is a live volume and dimming it would be
        /// lying about how long it can hurt — then a short fade once it has stopped at its maximum radius.
        /// </summary>
        public static float HazardAlphaAt(in FloorCueRow row, float elapsedSeconds)
        {
            float travel = row.HazardSeconds;
            if (elapsedSeconds <= travel) return 1f;
            float over = elapsedSeconds - travel;
            if (over >= HazardFadeSeconds) return 0f;
            return 1f - over / HazardFadeSeconds;
        }

        /// <summary>
        /// Radius of shard <paramref name="index"/> of a lane. Shards leave the fracture nose-to-tail, one authored
        /// spacing apart, which is why §16.7 can promise "visible gaps": the gap IS the spacing.
        /// False while the shard has not left yet or has passed the authored range.
        /// </summary>
        public static bool TryShardRadius(in FloorCueRow row, int index, float elapsedSeconds, out float radius)
        {
            radius = row.speedMetresPerSecond * elapsedSeconds - index * row.spacingMetres;
            return radius > 0f && radius <= row.maxRadiusMetres;
        }

        /// <summary>Lane direction for lane <paramref name="lane"/>, in degrees, centred on the boss's facing.</summary>
        public static float LaneYawDegrees(in FloorCueRow row, int lane, float bossYawDegrees)
        {
            int n = row.lanes;
            if (n <= 1) return bossYawDegrees;
            float step = row.laneSpreadDegrees / (n - 1);
            return bossYawDegrees - row.laneSpreadDegrees * 0.5f + step * lane;
        }

        // ---------------------------------------------------------------- mesh building

        /// <summary>Segment count that keeps the drawn circle's chord under <see cref="MaxChordMetres"/>.</summary>
        public static int RingSegmentsFor(float radius)
        {
            if (radius <= 0f) return MinRingSegments;
            int n = Mathf.CeilToInt(2f * Mathf.PI * radius / MaxChordMetres);
            if (n < MinRingSegments) n = MinRingSegments;
            if (n > MaxRingSegments) n = MaxRingSegments;
            return n;
        }

        /// <summary>
        /// Appends a flat annulus in the XZ plane, centred on <paramref name="centre"/> and lying at
        /// <paramref name="centre"/>.y + <paramref name="height"/>. <paramref name="gapFraction"/> drops that fraction
        /// of the circle on the far side from the boss's facing (0 = closed).
        /// Returns the number of triangles appended — 0 when the radius or thickness is not drawable.
        /// </summary>
        public static int AppendRingBand(List<Vector3> verts, List<Color> colors, List<int> tris,
            Vector3 centre, float radius, float thickness, float height, float gapFraction,
            Color tint, float alpha)
        {
            if (radius <= 0f || thickness <= 0f || alpha <= 0f) return 0;
            float inner = radius - thickness * 0.5f;
            float outer = radius + thickness * 0.5f;
            if (inner < 0f) inner = 0f;
            if (outer <= inner) return 0;

            if (gapFraction < 0f) gapFraction = 0f;
            if (gapFraction > 0.5f) gapFraction = 0.5f;
            int segments = RingSegmentsFor(radius);
            float sweep = Mathf.PI * 2f * (1f - gapFraction);
            float start = Mathf.PI * gapFraction;               // the gap straddles local +X
            int pairs = segments + 1;

            Color c = tint;
            c.r *= alpha; c.g *= alpha; c.b *= alpha; c.a = alpha;   // pre-multiplied: additive blending ignores .a
            int baseIndex = verts.Count;
            float y = centre.y + height;
            for (int i = 0; i < pairs; i++)
            {
                float a = start + sweep * i / segments;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                verts.Add(new Vector3(centre.x + cos * inner, y, centre.z + sin * inner));
                verts.Add(new Vector3(centre.x + cos * outer, y, centre.z + sin * outer));
                colors.Add(c);
                colors.Add(c);
            }
            int added = 0;
            for (int i = 0; i < segments; i++)
            {
                int a0 = baseIndex + i * 2;
                int a1 = a0 + 1;
                int b0 = a0 + 2;
                int b1 = a0 + 3;
                tris.Add(a0); tris.Add(a1); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(b0);
                added += 2;
            }
            return added;
        }

        /// <summary>
        /// Appends one shard: a flat quad of side 2 x <paramref name="halfSize"/> lying in the XZ plane, centred on
        /// the lane at <paramref name="radius"/> and squared to the lane direction. Returns triangles appended.
        /// </summary>
        public static int AppendShard(List<Vector3> verts, List<Color> colors, List<int> tris,
            Vector3 centre, float laneYawDegrees, float radius, float halfSize, float height,
            Color tint, float alpha)
        {
            if (radius <= 0f || halfSize <= 0f || alpha <= 0f) return 0;
            float rad = laneYawDegrees * Mathf.Deg2Rad;
            Vector3 forward = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 mid = centre + forward * radius;
            float y = centre.y + height;
            mid.y = y;

            Color c = tint;
            c.r *= alpha; c.g *= alpha; c.b *= alpha; c.a = alpha;
            int b = verts.Count;
            // A shard is longer along its lane than it is wide: it reads as a splinter, not a dot.
            Vector3 along = forward * (halfSize * 1.6f);
            Vector3 across = right * halfSize;
            verts.Add(mid - along - across);
            verts.Add(mid - along + across);
            verts.Add(mid + along + across);
            verts.Add(mid + along - across);
            colors.Add(c); colors.Add(c); colors.Add(c); colors.Add(c);
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            return 2;
        }
    }
}
