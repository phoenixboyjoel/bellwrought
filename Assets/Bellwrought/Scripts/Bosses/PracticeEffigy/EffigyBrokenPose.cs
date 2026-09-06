// Bellwrought.Bosses — pure broken-state pose curve for the Practice Effigy (fix wave 2, critic cycle 1 defect 6:
// "no on-effigy broken pose or ring during the 2.4 s riposte"). Ticks/seconds in, a pose sample out; no UnityEngine
// types beyond Mathf so EditMode tests can prove the pose holds for the whole window. Presentation (PracticeEffigyPose)
// applies the sample to the Visual transform; combat truth is never read back from it.
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>Presentation phase of the effigy's Break cycle. Upright covers Idle/Telegraph/Attack/Recover-from-swing/GuardBroken.</summary>
    public enum EffigyPosePhase : byte { Upright, Stagger, Riposte, GetUp }

    public readonly struct EffigyPoseTuning
    {
        /// <summary>Held tilt (degrees about the local X axis, top toward the player) during the riposte window.</summary>
        public readonly float TiltDegrees;
        /// <summary>Extra tilt at the middle of the Stagger so the bell visibly lurches before settling.</summary>
        public readonly float StaggerOvershootDegrees;
        /// <summary>How far the stack drops while broken, metres.</summary>
        public readonly float SinkMetres;
        /// <summary>Slow breath amplitude/frequency while the window is open (never reduces the tilt below TiltDegrees − BreathDegrees).</summary>
        public readonly float BreathDegrees;
        public readonly float BreathHz;
        /// <summary>Ember emission multiplier while broken (1 = idle glow).</summary>
        public readonly float EmberBoost;
        public readonly float StaggerSeconds;
        public readonly float RiposteSeconds;
        public readonly float GetUpSeconds;

        public EffigyPoseTuning(float tiltDegrees, float staggerOvershootDegrees, float sinkMetres, float breathDegrees, float breathHz, float emberBoost,
            float staggerSeconds, float riposteSeconds, float getUpSeconds)
        {
            TiltDegrees = tiltDegrees; StaggerOvershootDegrees = staggerOvershootDegrees; SinkMetres = sinkMetres; BreathDegrees = breathDegrees; BreathHz = breathHz;
            EmberBoost = emberBoost; StaggerSeconds = staggerSeconds; RiposteSeconds = riposteSeconds; GetUpSeconds = getUpSeconds;
        }

        /// <summary>
        /// The lowest tilt the pose shows at any point while the RiposteWindow is open (the held tilt at the bottom of the breath).
        /// The Stagger ramps up to it: with the shipped numbers the tilt passes it about 30% into the 0.6 s Stagger and never
        /// drops below it again until the window closes — <c>Evaluate</c> is the truth, <c>EffigyBrokenPoseTests</c> pins it.
        /// </summary>
        public float MinimumBrokenTiltDegrees => TiltDegrees - BreathDegrees;
    }

    public readonly struct EffigyPoseSample
    {
        public readonly float TiltDegrees;
        public readonly float SinkMetres;
        public readonly float EmberBoost;
        public readonly bool Broken;
        public EffigyPoseSample(float tiltDegrees, float sinkMetres, float emberBoost, bool broken)
        {
            TiltDegrees = tiltDegrees; SinkMetres = sinkMetres; EmberBoost = emberBoost; Broken = broken;
        }
        public static readonly EffigyPoseSample Upright = new EffigyPoseSample(0f, 0f, 1f, false);
    }

    public static class EffigyBrokenPose
    {
        /// <summary>Evaluate the pose for a phase and the seconds elapsed inside it (sub-tick interpolated by the caller).</summary>
        public static EffigyPoseSample Evaluate(EffigyPosePhase phase, float secondsInPhase, in EffigyPoseTuning t)
        {
            if (secondsInPhase < 0f) secondsInPhase = 0f;
            switch (phase)
            {
                case EffigyPosePhase.Stagger:
                {
                    float u = t.StaggerSeconds <= 0f ? 1f : Mathf.Clamp01(secondsInPhase / t.StaggerSeconds);
                    float settle = 1f - (1f - u) * (1f - u) * (1f - u);           // ease-out cubic: 0 → 1, fast start
                    float lurch = Mathf.Sin(u * Mathf.PI);                          // 0 → 1 → 0 bump across the stagger
                    float tilt = t.TiltDegrees * settle + t.StaggerOvershootDegrees * lurch;
                    float sink = t.SinkMetres * settle;
                    float ember = 1f + (t.EmberBoost - 1f) * settle;
                    return new EffigyPoseSample(tilt, sink, ember, true);
                }
                case EffigyPosePhase.Riposte:
                {
                    float breath = t.BreathDegrees * Mathf.Sin(2f * Mathf.PI * t.BreathHz * secondsInPhase);
                    return new EffigyPoseSample(t.TiltDegrees + breath, t.SinkMetres, t.EmberBoost, true);
                }
                case EffigyPosePhase.GetUp:
                {
                    float u = t.GetUpSeconds <= 0f ? 1f : Mathf.Clamp01(secondsInPhase / t.GetUpSeconds);
                    float remain = (1f - u) * (1f - u);                              // ease-in: lingers tilted, then rights itself
                    return new EffigyPoseSample(t.TiltDegrees * remain, t.SinkMetres * remain, 1f + (t.EmberBoost - 1f) * remain, u < 1f);
                }
                default:
                    return EffigyPoseSample.Upright;
            }
        }
    }
}
