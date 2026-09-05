// Bellwrought.Combat — baked hurtbox capsule track (D-006; A3 §5.1; boss exposure toggles named capsules).
using System;
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>
    /// <c>capsuleCount</c> named capsules per tick for <c>sampleCount</c> ticks (1 = a static pose), flattened
    /// <c>[tick * capsuleCount + i]</c>, in the owner's root frame. Zones and surfaces are per capsule. Exposure is a
    /// runtime concern of the owner (bosses toggle named capsules); <see cref="ExposedByDefault"/> is the authored start.
    /// Bosses (B5) fill one per clip; the player ships a static two-capsule track (body r 0.32, head r 0.18).
    /// </summary>
    [Serializable]
    public sealed class HurtboxTrack
    {
        [SerializeField] private int capsuleCount;
        [SerializeField] private int sampleCount;
        [SerializeField] private int sampleRate = Sim.TickHz;
        [SerializeField] private string[] names = Array.Empty<string>();
        [SerializeField] private HurtZone[] zones = Array.Empty<HurtZone>();
        [SerializeField] private SurfaceFamily[] surfaces = Array.Empty<SurfaceFamily>();
        [SerializeField] private bool[] exposedByDefault = Array.Empty<bool>();
        [SerializeField] private Vector3[] a = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] b = Array.Empty<Vector3>();
        [SerializeField] private float[] radius = Array.Empty<float>();

        public int CapsuleCount => capsuleCount;
        public int SampleCount => sampleCount;
        public int SampleRate => sampleRate;
        public bool IsEmpty => capsuleCount <= 0 || sampleCount <= 0;

        public string NameOf(int index) => names[index];
        public HurtZone ZoneOf(int index) => zones[index];
        public SurfaceFamily SurfaceOf(int index) => surfaces[index];
        public bool ExposedByDefault(int index) => exposedByDefault[index];

        public int IndexOf(string name)
        {
            for (int i = 0; i < names.Length; i++) if (string.Equals(names[i], name, StringComparison.Ordinal)) return i;
            return -1;
        }

        public void Set(int newCapsuleCount, int newSampleCount, string[] newNames, HurtZone[] newZones, SurfaceFamily[] newSurfaces,
            bool[] newExposed, Vector3[] endA, Vector3[] endB, float[] radii)
        {
            int n = newCapsuleCount * newSampleCount;
            if (newNames == null || newZones == null || newSurfaces == null || newExposed == null ||
                newNames.Length != newCapsuleCount || newZones.Length != newCapsuleCount || newSurfaces.Length != newCapsuleCount || newExposed.Length != newCapsuleCount)
                throw new ArgumentException("HurtboxTrack.Set: per-capsule arrays must be capsuleCount long");
            if (endA == null || endB == null || radii == null || endA.Length != n || endB.Length != n || radii.Length != n)
                throw new ArgumentException("HurtboxTrack.Set: sample arrays must be capsuleCount * sampleCount long");
            capsuleCount = newCapsuleCount;
            sampleCount = newSampleCount;
            sampleRate = Sim.TickHz;
            names = newNames; zones = newZones; surfaces = newSurfaces; exposedByDefault = newExposed;
            a = endA; b = endB; radius = radii;
        }

        /// <summary>A one-sample (static pose) track.</summary>
        public static HurtboxTrack CreateStatic(string[] newNames, HurtZone[] newZones, SurfaceFamily[] newSurfaces, Capsule[] capsules)
        {
            if (capsules == null) throw new ArgumentNullException(nameof(capsules));
            int n = capsules.Length;
            Vector3[] endA = new Vector3[n];
            Vector3[] endB = new Vector3[n];
            float[] radii = new float[n];
            bool[] exposed = new bool[n];
            for (int i = 0; i < n; i++)
            {
                endA[i] = capsules[i].A; endB[i] = capsules[i].B; radii[i] = capsules[i].Radius; exposed[i] = true;
            }
            HurtboxTrack t = new HurtboxTrack();
            t.Set(n, 1, newNames, newZones, newSurfaces, exposed, endA, endB, radii);
            return t;
        }

        /// <summary>Root-space capsule of <paramref name="index"/> at <paramref name="tick"/> (clamped); false when absent (radius ≤ 0).</summary>
        public bool TryGetLocal(int index, int tick, out Capsule capsule)
        {
            if (IsEmpty || index < 0 || index >= capsuleCount)
            {
                capsule = default;
                return false;
            }
            if (tick < 0) tick = 0;
            else if (tick >= sampleCount) tick = sampleCount - 1;
            int k = tick * capsuleCount + index;
            capsule = new Capsule(a[k], b[k], radius[k]);
            return radius[k] > 0f;
        }

        /// <summary>Root-space capsule interpolated between <paramref name="tick"/> and <paramref name="tick"/>+1 by <paramref name="subTick"/>.</summary>
        public bool TryGetLocal(int index, int tick, float subTick, out Capsule capsule)
        {
            Capsule c0, c1;
            bool ok0 = TryGetLocal(index, tick, out c0);
            if (!ok0) { capsule = c0; return false; }
            if (subTick <= 0f || sampleCount <= 1) { capsule = c0; return true; }
            TryGetLocal(index, tick + 1, out c1);
            capsule = c1.Radius > 0f ? CapsuleMath.Lerp(in c0, in c1, subTick) : c0;
            return true;
        }
    }
}
