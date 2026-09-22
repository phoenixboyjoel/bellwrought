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
        /// <summary>
        /// Camera displacement at trauma 1.0, metres.
        /// <para>
        /// WAVE G (G1), defect 8 — THE COMMENT THAT USED TO BE HERE DESCRIBED A CAMERA THAT NO LONGER EXISTS. It
        /// derived every pixel figure from "the spec pose (17 m, 28° vertical FOV)", which D-024a replaced with 4.0 m
        /// at 58°, and it cited <c>FramingLimits.HudMarginFraction</c> as a bound that a framing SOLVER would enforce —
        /// a solver Wave E deleted. Re-derived against the pose the game actually renders:
        /// visible height = 2·4·tan29° = 4.434 m, so <b>1 m = 243.6 px at 1080p</b> (1.91× the old figure) and the
        /// 1.75 m player is 426 px tall.
        /// </para>
        /// <para>
        /// THE VALUE IS DELIBERATELY UNCHANGED AT 0.30 m, and this is the decision rather than an omission. The shake
        /// therefore moves ~1.9× as many pixels as Wave-E-era prose claimed:
        ///   light 0.20 → 0.060 m → 14.6 px · perfect guard 0.30 → 0.090 m → 21.9 px · heavy 0.38 → 0.114 m → 27.8 px
        ///   boss phase 0.45 → 0.135 m → 32.9 px · Break 0.55 → 0.165 m → 40.2 px · Weapon Art / HardCap 0.60 → 0.180 m → 43.8 px
        /// The original intent was stated two ways: 2.1% of screen height AND 10.6% of the character's height. Those
        /// two readings disagree at the new pose, because the player is now 2.4× taller on screen. Keeping 0.30 m
        /// preserves the CHARACTER-relative reading almost exactly (10.6% → 10.3%) and doubles the screen-relative one
        /// (2.1% → 4.1%). The character-relative reading is the one that matters for an impact on a body, and halving
        /// the metres to preserve the other would quieten the hits in the same wave Joel reported that "the attacks
        /// feel just weightless" — the pre-Wave-E complaint was that shake was INVISIBLE, and this is the direction
        /// that complaint points. If it is ever judged too strong it is one number, and the diagnostic now reports the
        /// pixels honestly rather than under-reporting them by 1.91×.
        /// </para>
        /// </summary>
        public const float MaxDisplacementMetres = 0.30f;
        /// <summary>
        /// Screen-height pixels per metre of camera displacement at the D-024a pose (4.0 m, 58° vertical FOV, 1080
        /// rows): 1080 / (2·4·tan29°). Was 127.4, derived at 17 m and FOV 28, which made every diagnostic that used it
        /// under-report the real shake by 1.91×.
        /// </summary>
        public const float SpecPixelsPerMetre = 243.6f;
        /// <summary>The worst admissible impulse as a fraction of screen height at the shipped pose. 4.1%: legible as a kick, far too small to hide a pose.</summary>
        public const float HardCapScreenFraction = HardCap * MaxDisplacementMetres * SpecPixelsPerMetre / 1080f;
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
