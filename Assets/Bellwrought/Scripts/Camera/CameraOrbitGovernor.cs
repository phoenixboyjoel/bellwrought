// Bellwrought.Camera — the combat orbit governor (R-033). Pure math, so the sweep that justifies it runs the same code the
// game runs.
//
// The problem, measured rather than assumed (CameraOrbitSafeFrameTests sweeps every (player, boss) pair Morrowfang's
// 12.5 m court permits): the brain rejects any branch with RequiresBossInSafeFrame while
// ICameraFrameQuery.IsInSafeFrame(bossRoot, 0.06) is false, and at the wider separations the AUTHORED framing is already
// within a degree or two of losing the boss. The largest FIXED yaw offset that is safe for every pair is 0° for
// FreeCombat, HardLockCombat and PracticeReplay and 1° for SoftLockCombat. A fixed allowance big enough to feel like a
// camera is therefore not safe, and one small enough to be safe is not a camera.
//
// The distribution is the way out. At a raw ±12°, margin 0.06, FreeCombat: 0 of 2 050 pairs closer than 6 m lose the
// boss; the first breaks in the 6.0–7.5 m bucket (1 of 574), 41 of 356 break at 7.5–9.0 m and 63 of 195 at 12.0–13.5 m.
// That band is not an edge case — Morrowfang's own gap-closers carry distanceMax up to 14 m. So the governor gives the
// player the whole allowance while the fight is a fight (2 460 of 2 460 melee pairs keep the full ±12°) and takes it back
// while the pair is stretched across the court, which is precisely when O-D1 says the authored 2.5D angle should govern.
//
// What this is NOT: a relaxation of the gate. The margin handed in here is STRICTER than the brain's, never looser. The
// feature is what gets constrained.
using UnityEngine;

namespace Bellwrought.Camera
{
    public static class CameraOrbitGovernor
    {
        /// <summary>
        /// The largest fraction of <paramref name="requestedYawOffset"/> whose resulting frame still holds both the boss's
        /// root and its lock point inside the safe frame at <paramref name="margin"/>. Walks down from the request so the
        /// player keeps everything they asked for whenever that is safe, and returns 0 when nothing is.
        /// </summary>
        /// <param name="request">A framing request whose Rotation is ignored; every other field is rotation-independent.</param>
        /// <param name="pitchDegrees">Authored arena pitch (never a function of input).</param>
        /// <param name="yawDegrees">Authored arena yaw.</param>
        /// <param name="lockPoint">The target's registered lock point (chest).</param>
        /// <param name="feet">The target's root — the point BossPerception actually hands the gate.</param>
        /// <param name="margin">Safe-frame margin; pass something stricter than the consumer's.</param>
        /// <param name="steps">Resolution of the walk. 12 gives 1° at a 12° allowance.</param>
        public static float Resolve(FramingRequest request, float pitchDegrees, float yawDegrees, float requestedYawOffset,
                                    Vector3 lockPoint, Vector3 feet, float margin, int steps)
        {
            return Resolve(request, pitchDegrees, yawDegrees, requestedYawOffset, lockPoint, feet, margin, margin, steps);
        }

        /// <summary>
        /// As above, but with an explicit floor. The governor's promise is "orbit must not make the gate worse", not "orbit
        /// must improve on the author". So when the AUTHORED frame (offset 0) already fails the strict
        /// <paramref name="margin"/> — the pair is stretched, the boss is riding the edge of the frame before the player
        /// touched anything — the governor drops to <paramref name="fallbackMargin"/>, the margin the consumer's gate
        /// actually uses. Without this the player loses the orbit on every configuration that happens to sit between the
        /// two margins, which is a feature taxed for a problem it did not cause.
        /// </summary>
        public static float Resolve(FramingRequest request, float pitchDegrees, float yawDegrees, float requestedYawOffset,
                                    Vector3 lockPoint, Vector3 feet, float margin, float fallbackMargin, int steps)
        {
            if (Mathf.Abs(requestedYawOffset) < 1e-4f) return 0f;
            if (steps < 1) steps = 1;
            float effective = Holds(request, pitchDegrees, yawDegrees, 0f, lockPoint, feet, margin)
                ? margin
                : Mathf.Min(margin, fallbackMargin);
            for (int step = steps; step >= 1; step--)
            {
                float candidate = requestedYawOffset * (step / (float)steps);
                if (Holds(request, pitchDegrees, yawDegrees, candidate, lockPoint, feet, effective)) return candidate;
            }
            return 0f;
        }

        /// <summary>Does the frame produced by this offset keep both points inside the safe frame?</summary>
        public static bool Holds(FramingRequest request, float pitchDegrees, float yawDegrees, float yawOffset,
                                 Vector3 lockPoint, Vector3 feet, float margin)
        {
            request.Rotation = Quaternion.Euler(pitchDegrees, yawDegrees + yawOffset, 0f);
            CameraPose pose = CameraFramingSolver.Solve(in request).Pose;
            return CameraFrameMath.IsInSafeFrame(in pose, feet, margin)
                && CameraFrameMath.IsInSafeFrame(in pose, lockPoint, margin);
        }
    }
}
