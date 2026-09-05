// Bellwrought.Combat — baked 60 Hz weapon capsule track (D-006, A3 §5.1). Root-space samples, transformed by the
// owner's sim root pose at runtime; the Animator is never read for hit truth.
using System;
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>
    /// <c>chainLength</c> capsules per tick for <c>sampleCount</c> ticks, flattened as <c>[tick * chainLength + i]</c>.
    /// Capsules are in the wielder's root frame (+Z forward, +Y up, origin at the feet). A capsule with radius ≤ 0 is
    /// "absent" at that tick. Ticks past the last sample clamp to it (a state that outlives its bake keeps the final pose).
    /// </summary>
    [Serializable]
    public sealed class HitShapeTrack
    {
        [SerializeField] private int chainLength;
        [SerializeField] private int sampleCount;
        [SerializeField] private int sampleRate = Sim.TickHz;
        [SerializeField] private HitShapeSource source = HitShapeSource.None;
        [SerializeField] private string sourceClip = "";
        [SerializeField] private Vector3[] a = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] b = Array.Empty<Vector3>();
        [SerializeField] private float[] radius = Array.Empty<float>();
        [SerializeField] private ContactBand[] band = Array.Empty<ContactBand>();
        [SerializeField] private int[] shapeSet = Array.Empty<int>();
        [SerializeField] private float boundingRadius;

        public int ChainLength => chainLength;
        /// <summary>Largest root-space distance any capsule surface reaches over the whole track (HitDetection broadphase).</summary>
        public float BoundingRadius => boundingRadius;
        public int SampleCount => sampleCount;
        public int SampleRate => sampleRate;
        public HitShapeSource Source => source;
        /// <summary>Clip name the track was baked from ("" for synthesized tracks).</summary>
        public string SourceClip => sourceClip;
        public bool IsEmpty => chainLength <= 0 || sampleCount <= 0;

        /// <summary>Replaces the whole track. Arrays must be <c>sampleCount * chainLength</c> long except band/shapeSet (per capsule).</summary>
        public void Set(int newChainLength, int newSampleCount, Vector3[] endA, Vector3[] endB, float[] radii, ContactBand[] bands, int[] sets, HitShapeSource newSource, string clip)
        {
            if (newChainLength < 0 || newSampleCount < 0) throw new ArgumentOutOfRangeException(nameof(newChainLength));
            int n = newChainLength * newSampleCount;
            if (endA == null || endB == null || radii == null || endA.Length != n || endB.Length != n || radii.Length != n)
                throw new ArgumentException("HitShapeTrack.Set: sample arrays must be chainLength * sampleCount long");
            if (bands == null || bands.Length != newChainLength || sets == null || sets.Length != newChainLength)
                throw new ArgumentException("HitShapeTrack.Set: band/shapeSet arrays must be chainLength long");
            chainLength = newChainLength;
            sampleCount = newSampleCount;
            sampleRate = Sim.TickHz;
            a = endA; b = endB; radius = radii; band = bands; shapeSet = sets;
            source = newSource;
            sourceClip = clip ?? "";
            float bound = 0f;
            for (int i = 0; i < n; i++)
            {
                if (radii[i] <= 0f) continue;
                float ra = endA[i].magnitude + radii[i];
                float rb = endB[i].magnitude + radii[i];
                if (ra > bound) bound = ra;
                if (rb > bound) bound = rb;
            }
            boundingRadius = bound;
        }

        public void Clear()
        {
            chainLength = 0; sampleCount = 0; source = HitShapeSource.None; sourceClip = ""; boundingRadius = 0f;
            a = Array.Empty<Vector3>(); b = Array.Empty<Vector3>(); radius = Array.Empty<float>();
            band = Array.Empty<ContactBand>(); shapeSet = Array.Empty<int>();
        }

        public ContactBand BandOf(int capsule) => band[capsule];
        public int ShapeSetOf(int capsule) => shapeSet[capsule];

        /// <summary>Root-space capsule at <paramref name="tick"/> (clamped). False when the capsule is absent there.</summary>
        public bool TryGetLocal(int tick, int capsule, out Capsule capsuleOut, out ContactBand bandOut)
        {
            if (IsEmpty || capsule < 0 || capsule >= chainLength)
            {
                capsuleOut = default; bandOut = ContactBand.Blade;
                return false;
            }
            if (tick < 0) tick = 0;
            else if (tick >= sampleCount) tick = sampleCount - 1;
            int k = tick * chainLength + capsule;
            float r = radius[k];
            bandOut = band[capsule];
            capsuleOut = new Capsule(a[k], b[k], r);
            return r > 0f;
        }

        /// <summary>True when every sample is finite and every capsule inside [firstTick, lastTick) has a positive radius (V-7).</summary>
        public bool Validate(int firstTick, int lastTick, out string problem)
        {
            problem = null;
            if (IsEmpty) { problem = "hit shape track is empty"; return false; }
            for (int i = 0; i < a.Length; i++)
            {
                if (!IsFinite(a[i]) || !IsFinite(b[i]) || float.IsNaN(radius[i]) || float.IsInfinity(radius[i]))
                {
                    problem = "hit shape track has a non-finite sample at index " + i;
                    return false;
                }
            }
            int end = lastTick < sampleCount ? lastTick : sampleCount;
            for (int t = firstTick < 0 ? 0 : firstTick; t < end; t++)
            {
                bool any = false;
                for (int c = 0; c < chainLength; c++) if (radius[t * chainLength + c] > 0f) { any = true; break; }
                if (!any) { problem = "hit shape track has no capsule at active tick " + t; return false; }
            }
            return true;
        }

        private static bool IsFinite(Vector3 v)
        {
            return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z));
        }
    }
}
