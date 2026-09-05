// Bellwrought.Camera — the impulse budget (spec §24.8: "No subsystem directly shakes the camera without the budget service";
// SHARED_CONTRACTS §7). Pure C#, tick-based so the budget freezes with hit-stop and replays deterministically.
using System;

namespace Bellwrought.Camera
{
    public sealed class CameraImpulseBudget
    {
        /// <summary>§24.8 suggested maxima by CameraImpulseRequested.Category: 0 light, 1 heavy, 2 perfect guard, 3 Break, 4 Weapon Art, 5 boss phase.</summary>
        public static readonly float[] CategoryCaps = { 0.20f, 0.38f, 0.30f, 0.55f, 0.60f, 0.45f };
        /// <summary>No combination may exceed this normalized trauma (the Weapon Art cap).</summary>
        public const float HardCap = 0.60f;
        /// <summary>Camera displacement at trauma 1.0, metres: at 17 m / 28° FOV the visible height is 8.5 m, so a full-budget
        /// impulse moves the frame ≤ 0.7% of screen height (≈ 8 px at 1080p) and can never hide a 200 px character's pose.</summary>
        public const float MaxDisplacementMetres = 0.10f;
        /// <summary>An admitted impulse counts against the budget for this many ticks (0.2 s) while it decays linearly.</summary>
        public const int DecayTicks = 12;

        private float _active;
        private long _activeTick = long.MinValue;
        private float _scale = 1f;

        /// <summary>Settings: camera shake 0–100% (§23.8). 0 hard-zeroes the output.</summary>
        public float Scale
        {
            get { return _scale; }
            set { _scale = value < 0f ? 0f : (value > 1f ? 1f : value); }
        }

        /// <summary>Accessibility: reduced motion removes camera impulses entirely (§23.9).</summary>
        public bool ReducedMotion { get; set; }

        /// <summary>Per-mode multiplier (CameraModeProfile.shakeBudgetScale).</summary>
        public float ModeScale { get; set; } = 1f;

        public int Admitted { get; private set; }
        public int Rejected { get; private set; }
        public float PeakTrauma { get; private set; }

        public static float CapFor(byte category)
        {
            return category < CategoryCaps.Length ? CategoryCaps[category] : CategoryCaps[0];
        }

        /// <summary>Trauma still "owned" by earlier impulses at this tick (linear decay over DecayTicks).</summary>
        public float ActiveTrauma(long tick)
        {
            if (_activeTick == long.MinValue) return 0f;
            long age = tick - _activeTick;
            if (age < 0) age = 0;
            if (age >= DecayTicks) return 0f;
            return _active * (1f - (float)age / DecayTicks);
        }

        /// <summary>
        /// Clamp to the category cap, scale by settings/mode, then max-blend against what is already active: only the
        /// increment is emitted, so a light hit during a heavy shake adds nothing and stacked requests never sum past the cap.
        /// </summary>
        public bool TryAdmit(byte category, float requestedTrauma, long tick, out float admittedTrauma)
        {
            admittedTrauma = 0f;
            if (ReducedMotion || _scale <= 0f || ModeScale <= 0f || requestedTrauma <= 0f || float.IsNaN(requestedTrauma))
            {
                Rejected++;
                return false;
            }
            float cap = CapFor(category);
            float req = requestedTrauma > cap ? cap : requestedTrauma;
            req *= _scale * ModeScale;
            if (req > HardCap) req = HardCap;
            float active = ActiveTrauma(tick);
            float total = req > active ? req : active;
            float increment = total - active;
            if (increment <= 1e-4f)
            {
                Rejected++;
                return false;
            }
            _active = total;
            _activeTick = tick;
            if (total > PeakTrauma) PeakTrauma = total;
            admittedTrauma = increment;
            Admitted++;
            return true;
        }

        /// <summary>Metres of camera displacement to request for an admitted trauma increment.</summary>
        public static float DisplacementFor(float admittedTrauma)
        {
            float t = admittedTrauma < 0f ? 0f : (admittedTrauma > HardCap ? HardCap : admittedTrauma);
            return t * MaxDisplacementMetres;
        }

        public void Reset()
        {
            _active = 0f;
            _activeTick = long.MinValue;
        }
    }
}
