// Bellwrought.Capture — the geometry half of the visible-contact measurement, shared by the player probe
// (RenderSocketProbe) and the boss probe (BossSocketProbe) so there is exactly ONE definition of "the rendered
// weapon touched the target" in the project.
//
// Wave H (H6, Docs/WaveH/H6_INSTRUMENT.md) — WHY THIS FILE EXISTS AT ALL. The probe used to keep the single
// DEEPEST overlap of each frame (`if (!overlap || dist >= best) continue`) and the writer emitted exactly one
// visibleContact object per frame. That is lossy in the one way that matters: the Grave Maul's long haft crosses
// the effigy's wide body capsule (r 0.50) two ticks before its compact head reaches the head capsule (r 0.30), so
// the haft is always deeper and always wins the frame — and a haft graze then "certified" a head hit. Three of the
// maul's six BAND_MISMATCH flags in 2026-09-06_a0f45d1 were that, and so was its entire residual delta of 2 ticks.
//
// The simulation solved this once already, in the opposite file: HitDetection.cs:171-178 picks "the link that can
// actually hurt: highest band scale … never the pass-through haft" using BandScale (:239-246). The probe never
// learned it. It does now: every (link × hurtbox) pair that overlaps is recorded, the analyzer applies the band and
// zone criteria itself, and nothing is discarded because something else was deeper.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Capture
{
    /// <summary>One rendered weapon/limb link (world space) with its previous-frame pose, swept between the two.</summary>
    public struct ContactLink
    {
        public Capsule Now;
        public Capsule Prev;
        public ContactBand Band;
        public int FromSocket;
        public int ToSocket;
        public bool Valid;
    }

    /// <summary>
    /// One recorded overlap: this link, on this hurtbox, this frame. <see cref="Depth"/> is the signed separation
    /// CapsuleMath.Overlap reports (negative = penetrating), kept so a reader can see which pair was deepest
    /// WITHOUT the probe having thrown the others away.
    /// </summary>
    public struct ContactSample
    {
        public int Link;
        public ContactBand Band;
        public int Hurtbox;
        public HurtZone Zone;
        public SurfaceFamily Surface;
        public Vector3 Point;
        public Vector3 Normal;
        public float Depth;
        public float SubSample;
    }

    public static class ContactSweep
    {
        /// <summary>
        /// Upper bound on recorded overlaps per frame: 4 links x 8 hurtboxes is the worst case any current rig can
        /// present (the glaive's four-socket chain against Morrowfang's hurtbox set). Fixed so the probe allocates
        /// nothing per frame; an overflow is reported rather than silently dropped.
        /// </summary>
        public const int MaxContactsPerFrame = 32;

        /// <summary>Sweep sub-sampling step between the previous and the current pose (metres of endpoint travel).</summary>
        public const float SweepStepMetres = 0.15f;

        /// <summary>
        /// Sweeps every valid link from its previous pose to its current one against every exposed hurtbox of
        /// <paramref name="target"/> and writes ONE sample per overlapping (link, hurtbox) pair — the deepest
        /// sub-sample of that pair, never the deepest pair of the frame.
        /// </summary>
        /// <returns>The number of samples written into <paramref name="into"/>, clamped to its length.</returns>
        public static int Sweep(ContactLink[] links, int linkCount, ICombatant target, long tick, float alpha, ContactSample[] into, out int dropped)
        {
            dropped = 0;
            int count = 0;
            if (links == null || into == null || target == null || target.IsDead) return 0;
            int hurtboxes = target.HurtboxCount;
            for (int l = 0; l < linkCount && l < links.Length; l++)
            {
                if (!links[l].Valid) continue;
                Capsule w0 = links[l].Prev;
                Capsule w1 = links[l].Now;
                float moved = CapsuleMath.MaxEndpointTravel(in w0, in w1);
                int steps = moved <= 1e-5f ? 1 : (int)Mathf.Ceil(moved / SweepStepMetres);
                if (steps < 1) steps = 1;
                for (int h = 0; h < hurtboxes; h++)
                {
                    Capsule hurt; HurtZone zone; SurfaceFamily surface;
                    target.GetHurtbox(h, tick, alpha, out hurt, out zone, out surface);
                    if (hurt.Radius <= 0f) continue;
                    bool found = false;
                    ContactSample best = default;
                    for (int s = 1; s <= steps; s++)
                    {
                        float u = s / (float)steps;
                        Capsule cap = CapsuleMath.Lerp(in w0, in w1, u);
                        Vector3 point, normal; float dist;
                        if (!CapsuleMath.Overlap(in cap, in hurt, out point, out normal, out dist)) continue;
                        if (found && dist >= best.Depth) continue;
                        found = true;
                        best.Link = l;
                        best.Band = links[l].Band;
                        best.Hurtbox = h;
                        best.Zone = zone;
                        best.Surface = surface;
                        best.Point = point;
                        best.Normal = normal;
                        best.Depth = dist;
                        best.SubSample = u;
                    }
                    if (!found) continue;
                    if (count >= into.Length) { dropped++; continue; }
                    into[count++] = best;
                }
            }
            return count;
        }

        /// <summary>Index of the deepest sample, or -1. The legacy single-contact fields still report this one.</summary>
        public static int Deepest(ContactSample[] samples, int count)
        {
            int best = -1;
            float depth = float.MaxValue;
            for (int i = 0; i < count && i < samples.Length; i++)
            {
                if (samples[i].Depth >= depth) continue;
                depth = samples[i].Depth;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// The bands that can actually hurt with <paramref name="def"/>: the highest <see cref="HitDetection.BandScale"/>
        /// the attack presents, above zero. This is the SAME choice HitDetection.OpenWindow makes for its overlay
        /// capsule, read from the same data, so the instrument and the resolver cannot drift apart. Returned as a
        /// bit mask over <see cref="ContactBand"/> so the writer can publish it per frame without allocating.
        /// </summary>
        public static int DamagingBandMask(AttackDefinition def)
        {
            if (def == null) return 0;
            float top = -1f;
            for (int b = 0; b <= (int)ContactBand.Haft; b++)
            {
                float scale = HitDetection.BandScale(def, (ContactBand)b);
                if (scale > top) top = scale;
            }
            if (top <= 0f) return 0;
            int mask = 0;
            for (int b = 0; b <= (int)ContactBand.Haft; b++)
            {
                if (HitDetection.BandScale(def, (ContactBand)b) >= top - 1e-6f) mask |= 1 << b;
            }
            return mask;
        }

        public static bool IsDamagingBand(int mask, ContactBand band)
        {
            return (mask & (1 << (int)band)) != 0;
        }

        /// <summary>Any lossyScale axis below this counts as collapsed: a 0.1 mm mesh draws nothing a camera can resolve.</summary>
        public const float DegenerateScale = 1e-4f;

        /// <summary>
        /// B8's per-renderer test, shared so the player probe and the boss probe cannot drift apart: a renderer can
        /// draw only when the component is enabled, its GameObject is active in the hierarchy, its lossyScale has not
        /// collapsed and it is not ShadowsOnly. Whether Unity's culling actually KEPT it is <c>Renderer.isVisible</c>,
        /// asked separately by the caller.
        /// </summary>
        public static bool CanDraw(Renderer r)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return false;
            Vector3 scale = r.transform.lossyScale;
            return Mathf.Abs(scale.x) >= DegenerateScale && Mathf.Abs(scale.y) >= DegenerateScale && Mathf.Abs(scale.z) >= DegenerateScale;
        }
    }
}
