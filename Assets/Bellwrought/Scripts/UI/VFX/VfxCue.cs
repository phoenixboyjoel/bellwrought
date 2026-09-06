// Bellwrought.Presentation — one pooled, fully-resetting effect (spec §24.7 "pooled effects reset completely"; A5 §6.1).
// Small and readable by construction: no screen-space element, no flash above the authored flashIntensity, nothing
// drawn below y = 0.05 m over the feet (the generator sets emitter shapes accordingly), ring cues are thin lines.
// Lifetime advances on Unity time so particles keep moving through hit-stop (SHARED_CONTRACTS §2) and freeze on pause.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class VfxCue : MonoBehaviour, IPoolable
    {
        [SerializeField] private VfxKind kind;
        [SerializeField] private float lifetimeSeconds = 0.5f;
        [SerializeField] private ParticleSystem[] systems = new ParticleSystem[0];
        [SerializeField, Tooltip("Parallel to systems: true when the system is a flash/glow layer subject to reduced-flash scaling.")]
        private bool[] systemIsFlash = new bool[0];
        [SerializeField] private LineRenderer ring;
        [SerializeField] private float ringStartRadius = 0.6f;
        [SerializeField] private float ringEndRadius = 1.1f;
        [SerializeField] private int ringSegments = 48;
        [SerializeField, Tooltip("Broken-ring cue: consecutive segments left out on the +Z (attacker) side.")]
        private int ringMissingSegments = 0;
        [SerializeField] private float ringHeight = 0.03f;
        [SerializeField] private Color color = Color.white;

        private float[] _baseBurstCounts = new float[0];
        private Color[] _baseStartColors = new Color[0];
        private float _age;
        private bool _playing;
        private float _flashScale = 1f;
        private float _countScale = 1f;
        private bool _captured;

        public VfxKind Kind => kind;
        public float LifetimeSeconds => lifetimeSeconds;
        public bool IsPlaying => _playing;
        public float Age => _age;
        public int SystemCount => systems.Length;
        public bool HasRing => ring != null;
        public Color Color => color;

        private void Awake()
        {
            CaptureBase();
        }

        private void CaptureBase()
        {
            if (_captured) return;
            _captured = true;
            _baseBurstCounts = new float[systems.Length];
            _baseStartColors = new Color[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                _baseBurstCounts[i] = em.burstCount > 0 ? em.GetBurst(0).count.constant : 0f;
                _baseStartColors[i] = ps.main.startColor.color;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (ring != null) ring.positionCount = 0;
        }

        /// <summary>
        /// Starts the effect at a pose. <paramref name="facing"/> orients the cue (+Z toward the attacker for broken rings;
        /// surface normal for contact sparks). <paramref name="flashScale"/> and <paramref name="countScale"/> come from the
        /// accessibility profile (reduced flash → 0.25, reduced effects → 0.4).
        /// </summary>
        public void Play(Vector3 position, Vector3 facing, float intensity01, float flashScale, float countScale)
        {
            CaptureBase();
            _age = 0f;
            _playing = true;
            _flashScale = flashScale < 0f ? 0f : flashScale;
            _countScale = countScale <= 0f ? 0.05f : countScale;
            if (intensity01 < 0.1f) intensity01 = 0.1f;
            if (intensity01 > 1f) intensity01 = 1f;
            Quaternion rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing.normalized, Mathf.Abs(facing.normalized.y) > 0.9f ? Vector3.forward : Vector3.up) : Quaternion.identity;
            transform.SetPositionAndRotation(position, rot);
            for (int i = 0; i < systems.Length; i++)
            {
                ParticleSystem ps = systems[i];
                if (ps == null) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                if (em.burstCount > 0)
                {
                    ParticleSystem.Burst burst = em.GetBurst(0);
                    float count = _baseBurstCounts[i] * _countScale * Mathf.Lerp(0.6f, 1f, intensity01);
                    burst.count = new ParticleSystem.MinMaxCurve(count < 1f ? 1f : Mathf.Round(count));
                    em.SetBurst(0, burst);
                }
                bool isFlash = i < systemIsFlash.Length && systemIsFlash[i];
                if (isFlash)
                {
                    ParticleSystem.MainModule main = ps.main;
                    Color c = _baseStartColors[i];
                    c.a *= _flashScale;
                    main.startColor = new ParticleSystem.MinMaxGradient(c);
                }
                ParticleSystem.MainModule mainMod = ps.main;
                if (mainMod.cullingMode != ParticleSystemCullingMode.AlwaysSimulate) mainMod.cullingMode = ParticleSystemCullingMode.AlwaysSimulate; // off-screen cues must finish and return to the pool
                ps.Play(false);
            }
            if (ring != null) BuildRing(ringStartRadius);
        }

        /// <summary>
        /// Ends a held cue now (the riposte window closed). The next Step releases it through the normal path, so the
        /// particle systems still finish their live particles instead of popping out.
        /// </summary>
        public void End()
        {
            if (!_playing) return;
            _age = lifetimeSeconds;
        }

        /// <summary>Advances the effect; returns true once it has finished and can be released.</summary>
        public bool Advance(float deltaSeconds)
        {
            if (!_playing) return true;
            _age += deltaSeconds;
            float t = lifetimeSeconds <= 0f ? 1f : Mathf.Clamp01(_age / lifetimeSeconds);
            if (ring != null)
            {
                float radius = Mathf.Lerp(ringStartRadius, ringEndRadius, t);
                BuildRing(radius);
                Color c = color;
                c.a = (1f - t) * Mathf.Clamp01(_flashScale + 0.5f);
                ring.startColor = c;
                ring.endColor = c;
            }
            if (_age < lifetimeSeconds) return false;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                if (systems[i].isEmitting) systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting); // lifetime ends emission; live particles still finish
                if (systems[i].IsAlive(false)) return false;
            }
            _playing = false;
            return true;
        }

        public bool AnyParticlesAlive()
        {
            for (int i = 0; i < systems.Length; i++) if (systems[i] != null && systems[i].IsAlive(false)) return true;
            return false;
        }

        public int ParticleCount()
        {
            int n = 0;
            for (int i = 0; i < systems.Length; i++) if (systems[i] != null) n += systems[i].particleCount;
            return n;
        }

        public void OnRented()
        {
            _age = 0f;
            _playing = true;
        }

        public void OnReleased()
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null) systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (ring != null) ring.positionCount = 0;
            _playing = false;
            _age = 0f;
        }

        private void BuildRing(float radius)
        {
            int segments = ringSegments < 8 ? 8 : ringSegments;
            int missing = ringMissingSegments < 0 ? 0 : (ringMissingSegments >= segments ? segments - 1 : ringMissingSegments);
            int drawn = segments - missing;
            // Missing segments are centred on local +Z; the polyline starts just after the gap and ends just before it.
            float gapHalf = missing * (Mathf.PI * 2f / segments) * 0.5f;
            float start = Mathf.PI * 0.5f + gapHalf; // angle measured from +X toward +Z
            float sweep = Mathf.PI * 2f - gapHalf * 2f;
            int points = drawn + 1;
            ring.loop = missing == 0;
            ring.positionCount = missing == 0 ? segments : points;
            int count = ring.positionCount;
            for (int i = 0; i < count; i++)
            {
                float a = missing == 0 ? start + (Mathf.PI * 2f) * i / segments : start + sweep * i / (points - 1);
                ring.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, ringHeight, Mathf.Sin(a) * radius));
            }
        }

        // ---------------------------------------------------------------- generator wiring

        public void ConfigureKind(VfxKind value, float lifetime, Color tint)
        {
            kind = value;
            lifetimeSeconds = lifetime;
            color = tint;
        }

        public void ConfigureSystems(ParticleSystem[] particleSystems, bool[] flashFlags)
        {
            systems = particleSystems ?? new ParticleSystem[0];
            systemIsFlash = flashFlags ?? new bool[0];
            _captured = false;
        }

        public void ConfigureRing(LineRenderer line, float startRadius, float endRadius, int segments, int missingSegments)
        {
            ring = line;
            ringStartRadius = startRadius;
            ringEndRadius = endRadius;
            ringSegments = segments;
            ringMissingSegments = missingSegments;
        }
    }
}
