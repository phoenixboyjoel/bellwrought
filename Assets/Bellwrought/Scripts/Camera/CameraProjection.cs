// Bellwrought.Camera — what is on screen, and where (Wave E; the surviving half of CameraFramingSolver).
//
// CameraFramingSolver did two jobs. The first was a perspective projection of each actor's extents through a pose — pure,
// correct, and still needed. The second was a VERTICAL POLICY that moved the composer's screen position and dolly until
// the target sat under the HUD band, and that policy modelled CinemachinePositionComposer exactly ("the camera pose it
// converges to is a closed form"). Wave E deletes the composer, so the policy died with it — and it was wrong at the new
// pose anyway: its own comment reads "the player's feet are the anchor, so the body is always above this line", which is
// only true of a camera looking steeply down. At eye level the feet are near the middle of the frame and the body is
// above AND below any line you care to draw.
//
// What survives is this file: project a box, ask whether it fits. The orbit camera has no composition to solve — the
// position is spherical and the look-at is derived (CameraOrbitSolver) — so these helpers are now used for measurement
// (is the boss actually readable at this pose?) and for the lock framing checks, not for steering the camera.
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>One actor whose readability is being measured. Position is its anchor: the player's render root (feet) or a lock point.</summary>
    public readonly struct FramingSubject
    {
        public readonly Vector3 Position;
        /// <summary>Lateral half-width, metres.</summary>
        public readonly float Radius;
        /// <summary>Metres from Position up to the subject's top.</summary>
        public readonly float Above;
        /// <summary>Metres from Position down to the subject's bottom.</summary>
        public readonly float Below;

        public FramingSubject(Vector3 position, float radius, float above, float below)
        {
            Position = position; Radius = radius; Above = above; Below = below;
        }
    }

    /// <summary>
    /// Screen-space reservations, as fractions of the screen size. The HUD is still real at the new pose — the name and
    /// health strip at the top and the Toll/weapon cluster at the bottom did not move — so the numbers survive even
    /// though nothing steers the camera by them any more.
    /// </summary>
    public readonly struct FramingLimits
    {
        /// <summary>HUD band at 1080p: rows 0-130 are the name/health strip (HudPrefabGenerator SafeMargin 96 + bars).</summary>
        public const float HudReservedTopPixels = 130f;
        public const float ReferenceHeightPixels = 1080f;
        /// <summary>Slop below the band so an observed frame never re-enters it.</summary>
        public const float HudMarginFraction = 0.035f;
        /// <summary>Bottom cluster at 1080p: the Toll ring / weapon icon / weapon label group owns rows 936-1080.</summary>
        public const float BottomReservedFraction = 0.14f;

        /// <summary>Fraction of the screen height reserved at the top (HUD band + margin).</summary>
        public readonly float TopReserved;
        /// <summary>Fraction reserved at the bottom by the HUD cluster.</summary>
        public readonly float Bottom;
        /// <summary>Fraction reserved at each side of the 16:9 safe band.</summary>
        public readonly float Side;

        public FramingLimits(float topReserved, float bottom, float side)
        {
            TopReserved = topReserved; Bottom = bottom; Side = side;
        }

        public static float HudReservedTopFraction => HudReservedTopPixels / ReferenceHeightPixels;

        public static FramingLimits Default => new FramingLimits(HudReservedTopFraction + HudMarginFraction, BottomReservedFraction, 0.05f);

        /// <summary>The 16:9 safe band with no HUD reservation at all — what a capture camera or a cinematic mode sees.</summary>
        public static FramingLimits NoHud => new FramingLimits(0.05f, 0.05f, 0.05f);
    }

    /// <summary>NDC (-1..1) bounds of a set of subjects at one pose.</summary>
    public struct FramedBox
    {
        public float MinX, MaxX, MinY, MaxY;
        /// <summary>False when any measured point is behind the camera; the bounds are then meaningless.</summary>
        public bool Valid;

        public float Width => MaxX - MinX;
        public float Height => MaxY - MinY;
        public Vector2 Centre => new Vector2(0.5f * (MinX + MaxX), 0.5f * (MinY + MaxY));
    }

    public static class CameraProjection
    {
        /// <summary>Screen-height fraction (0 = bottom, 1 = top) of an NDC y.</summary>
        public static float NdcToFractionFromBottom(float ndcY) => 0.5f * (ndcY + 1f);

        /// <summary>NDC bounds of every subject's extents (feet, top, lateral radius at both heights).</summary>
        public static FramedBox ProjectBox(in CameraPose pose, FramingSubject[] subjects)
        {
            FramedBox box = default;
            box.MinX = float.MaxValue; box.MaxX = float.MinValue;
            box.MinY = float.MaxValue; box.MaxY = float.MinValue;
            box.Valid = false;
            if (subjects == null || subjects.Length == 0) return box;
            Vector3 right = pose.Rotation * Vector3.right;
            for (int i = 0; i < subjects.Length; i++)
                if (!Accumulate(in pose, in subjects[i], right, ref box)) return box;
            box.Valid = true;
            return box;
        }

        /// <summary>Two-subject overload, which is every case the camera actually has (player + target).</summary>
        public static FramedBox ProjectPair(in CameraPose pose, in FramingSubject a, in FramingSubject b)
        {
            FramedBox box = default;
            box.MinX = float.MaxValue; box.MaxX = float.MinValue;
            box.MinY = float.MaxValue; box.MaxY = float.MinValue;
            box.Valid = false;
            Vector3 right = pose.Rotation * Vector3.right;
            if (!Accumulate(in pose, in a, right, ref box)) return box;
            if (!Accumulate(in pose, in b, right, ref box)) return box;
            box.Valid = true;
            return box;
        }

        public static FramedBox ProjectOne(in CameraPose pose, in FramingSubject a)
        {
            FramedBox box = default;
            box.MinX = float.MaxValue; box.MaxX = float.MinValue;
            box.MinY = float.MaxValue; box.MaxY = float.MinValue;
            box.Valid = Accumulate(in pose, in a, pose.Rotation * Vector3.right, ref box);
            return box;
        }

        /// <summary>Does the box sit inside the usable frame — the 16:9 safe band, minus the HUD reservations?</summary>
        public static bool Fits(in FramedBox box, in FramingLimits limits, float aspect)
        {
            if (!box.Valid) return false;
            float allowedX = aspect > CameraFrameMath.SafeAspect ? CameraFrameMath.SafeAspect / aspect : 1f;
            float sideLimit = allowedX * (1f - 2f * limits.Side);
            float topLimit = 1f - 2f * limits.TopReserved;
            float botLimit = -1f + 2f * limits.Bottom;
            return box.MinX >= -sideLimit && box.MaxX <= sideLimit && box.MinY >= botLimit && box.MaxY <= topLimit;
        }

        /// <summary>Accumulates one subject's six extent points into the box. False the moment a point is behind the camera.</summary>
        public static bool Accumulate(in CameraPose pose, in FramingSubject s, Vector3 right, ref FramedBox box)
        {
            Vector3 top = s.Position + Vector3.up * s.Above;
            Vector3 bottom = s.Position - Vector3.up * s.Below;
            Vector3 lateral = right * s.Radius;
            return Point(in pose, bottom - lateral, ref box)
                && Point(in pose, bottom + lateral, ref box)
                && Point(in pose, top - lateral, ref box)
                && Point(in pose, top + lateral, ref box)
                && Point(in pose, s.Position - lateral, ref box)
                && Point(in pose, s.Position + lateral, ref box);
        }

        public static bool Point(in CameraPose pose, Vector3 world, ref FramedBox box)
        {
            Vector2 ndc;
            if (!CameraFrameMath.TryProject(in pose, world, out ndc)) return false;
            if (ndc.x < box.MinX) box.MinX = ndc.x;
            if (ndc.x > box.MaxX) box.MaxX = ndc.x;
            if (ndc.y < box.MinY) box.MinY = ndc.y;
            if (ndc.y > box.MaxY) box.MaxY = ndc.y;
            return true;
        }

        /// <summary>The pose an <see cref="OrbitPose"/> describes, at a given lens. The bridge from the orbit solver to every projection query.</summary>
        public static CameraPose ToPose(in OrbitPose orbit, float fieldOfView, float aspect)
        {
            return new CameraPose(orbit.Position, orbit.Rotation, fieldOfView, aspect, 1920f, 1080f, 0);
        }
    }
}
