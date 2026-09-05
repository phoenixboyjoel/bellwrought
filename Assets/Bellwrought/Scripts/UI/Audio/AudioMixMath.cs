// Bellwrought.Presentation — pure mixing math shared by AudioRouter and the EditMode tests.
using UnityEngine;

namespace Bellwrought.Presentation
{
    public static class AudioMixMath
    {
        /// <summary>dB → linear gain; anything at or below -80 dB is silence (0).</summary>
        public static float DbToLinear(float db)
        {
            if (db <= AudioBuses.SilentDb) return 0f;
            return Mathf.Pow(10f, db / 20f);
        }

        public static float LinearToDb(float linear)
        {
            if (linear <= 0.0001f) return AudioBuses.SilentDb;
            return 20f * Mathf.Log10(linear);
        }

        /// <summary>Semitone offset → pitch multiplier (±1 semitone ≈ ×1.0595).</summary>
        public static float SemitonesToPitch(float semitones)
        {
            return Mathf.Pow(2f, semitones / 12f);
        }

        /// <summary>Move a dB value toward a target by at most <paramref name="maxStepDb"/>; exact arrival, no overshoot.</summary>
        public static float MoveTowardsDb(float current, float target, float maxStepDb)
        {
            float delta = target - current;
            if (delta > maxStepDb) return current + maxStepDb;
            if (delta < -maxStepDb) return current - maxStepDb;
            return target;
        }

        /// <summary>Per-frame step for a full-range (0 → -80 dB) fade completing in <paramref name="seconds"/>.</summary>
        public static float StepDb(float seconds, float deltaSeconds)
        {
            if (seconds <= 0f) return 1000f;
            return 80f * (deltaSeconds / seconds);
        }

        /// <summary>User volume slider (0..1) → dB with a musical curve; 0 is silence, 1 is 0 dB.</summary>
        public static float SliderToDb(float slider01)
        {
            if (slider01 <= 0f) return AudioBuses.SilentDb;
            if (slider01 >= 1f) return 0f;
            return LinearToDb(slider01 * slider01);
        }

        /// <summary>Camera-relative stereo pan for the 2.5D view: ±0.6 at 8 m lateral offset, 0 when mono.</summary>
        public static float PanFor(Vector3 listenerPos, Vector3 listenerRight, Vector3 sourcePos, bool mono)
        {
            if (mono) return 0f;
            float lateral = Vector3.Dot(sourcePos - listenerPos, listenerRight);
            float pan = lateral / 8f;
            if (pan > 0.6f) pan = 0.6f;
            if (pan < -0.6f) pan = -0.6f;
            return pan;
        }
    }
}
