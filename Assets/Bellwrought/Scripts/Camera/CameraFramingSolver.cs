// Bellwrought.Camera — HUD-safe framing of the actor pair (critic cycle 1, defects 8/11: "target parked under the HUD").
// Pure math over the CinemachinePositionComposer's composition model: the composer places the tracking point at
// ScreenPosition (0 = centre, +y DOWN, ±0.5 = the screen edges) at CameraDistance along the fixed arena rotation, so the
// camera pose it converges to is a closed form (PredictPose). The solver perspective-projects the player's and the
// target's extents through that pose and moves the composition (and, where the mode allows it, the dolly distance inside
// the mode's zoom range) until the target's top sits below the HUD band, the player's feet stay above the bottom margin
// and both stay inside the 16:9 safe band. No FOV change, no shake: only screen position and distance move.
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>One actor the framing keeps readable. Position is its anchor: the player's render root (feet) or a lock point.</summary>
    public readonly struct FramingSubject
    {
        public readonly Vector3 Position;
        /// <summary>Lateral half-width, metres (the target-group radius).</summary>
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

    /// <summary>Screen-space reservations, as fractions of the screen size (HUD band at the top, margins elsewhere).</summary>
    public readonly struct FramingLimits
    {
        /// <summary>HUD band at 1080p: rows 0–130 are the name/health strip (HudPrefabGenerator SafeMargin 96 + bars).</summary>
        public const float HudReservedTopPixels = 130f;
        public const float ReferenceHeightPixels = 1080f;
        /// <summary>Slop above the band: the composer dead zone's half height (0.015) plus 20 px, so the observed frame never re-enters it.</summary>
        public const float HudMarginFraction = 0.035f;
        /// <summary>
        /// Bottom cluster at 1080p: the Toll ring / weapon icon / weapon label group is anchored 24 px up with a 120 px box and a
        /// label 96 px inside it (HudPrefabGenerator "Bottom"), so rows 936–1080 belong to the HUD. 0.14 puts the soft floor
        /// 16 px above the weapon label. The player's feet are the anchor, so the body is always above this line.
        /// </summary>
        public const float BottomReservedFraction = 0.14f;

        /// <summary>Fraction of the screen height reserved at the top (HUD band + margin).</summary>
        public readonly float TopReserved;
        /// <summary>Fraction reserved at the bottom for the player's feet (soft).</summary>
        public readonly float Bottom;
        /// <summary>The player's feet may never cross this (used only when the pair cannot fit at all).</summary>
        public readonly float HardBottom;
        /// <summary>Fraction reserved at each side of the 16:9 safe band.</summary>
        public readonly float Side;

        public FramingLimits(float topReserved, float bottom, float hardBottom, float side)
        {
            TopReserved = topReserved; Bottom = bottom; HardBottom = hardBottom; Side = side;
        }

        public static float HudReservedTopFraction => HudReservedTopPixels / ReferenceHeightPixels;

        public static FramingLimits Default => new FramingLimits(HudReservedTopFraction + HudMarginFraction, BottomReservedFraction, 0.045f, 0.05f);

        public FramingLimits WithTopReserved(float topReserved) => new FramingLimits(topReserved, Bottom, HardBottom, Side);
    }

    public struct FramingRequest
    {
        public Quaternion Rotation;
        public float FieldOfView;
        public float Aspect;
        /// <summary>What the composer tracks: the framing group's weighted average (plus any aim lead).</summary>
        public Vector3 TrackingPoint;
        /// <summary>Composer convention: 0 = centre, +y down, ±0.5 = edges.</summary>
        public Vector2 PreferredScreenPosition;
        /// <summary>True: the preference applies to the centre of the pair's box (lock modes). False: to the player's feet.</summary>
        public bool PreferPairCentre;
        public float Distance;
        public float MinDistance;
        public float MaxDistance;
        public bool AllowDolly;
        public FramingSubject Player;
        public FramingSubject Target;
        public bool HasTarget;
        public FramingSubject Cue;
        public bool HasCue;
        public FramingLimits Limits;
    }

    public struct FramingSolution
    {
        public Vector2 ScreenPosition;
        public float Distance;
        /// <summary>False when the pair cannot be fitted even after the allowed dolly; the target-under-HUD rule then wins over the soft bottom margin.</summary>
        public bool Fits;
        public int Iterations;
        /// <summary>The pose the composer converges to for this composition.</summary>
        public CameraPose Pose;
        /// <summary>NDC (-1..1) extents of the framed box at that pose.</summary>
        public float BoxMinX, BoxMaxX, BoxMinY, BoxMaxY;
        /// <summary>NDC y of the player's feet at that pose (45 % from the bottom = -0.10).</summary>
        public float PlayerFeetY;
    }

    public static class CameraFramingSolver
    {
        /// <summary>
        /// A dolly step consumes an iteration before the composition is re-chosen, so a solve that has to back off twice still
        /// needs several refinement passes. Six lands the framed box on the HUD line to within a pixel at every kit position
        /// (verified numerically for player z 0 → −7.3 m against the effigy at z +1.7); four left a ~0.5 px residual.
        /// </summary>
        public const int MaxIterations = 6;
        private const float Converged = 1e-4f;

        /// <summary>
        /// The camera pose CinemachinePositionComposer converges to: <paramref name="distance"/> back along the rotation's
        /// forward, offset so the tracking point lands at <paramref name="screenPosition"/> (the composer's own
        /// "delta × 2 × tan(fov/2) × distance" shift, Aspect-scaled on x, +y = camera up = target lower on screen).
        /// </summary>
        public static CameraPose PredictPose(Quaternion rotation, float fieldOfView, float aspect, Vector3 trackingPoint, Vector2 screenPosition, float distance)
        {
            float tanHalf = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 fwd = rotation * Vector3.forward;
            Vector3 up = rotation * Vector3.up;
            Vector3 right = rotation * Vector3.right;
            Vector3 pos = trackingPoint - fwd * distance
                          + up * (2f * screenPosition.y * distance * tanHalf)
                          - right * (2f * screenPosition.x * distance * tanHalf * aspect);
            return new CameraPose(pos, rotation, fieldOfView, aspect, 1920f, 1080f, 0);
        }

        /// <summary>Screen-height fraction (0 = bottom, 1 = top) of an NDC y.</summary>
        public static float NdcToFractionFromBottom(float ndcY) => 0.5f * (ndcY + 1f);

        public static FramingSolution Solve(in FramingRequest r)
        {
            FramingSolution s = default;
            Vector2 sp = ClampScreen(r.PreferredScreenPosition);
            float d = r.AllowDolly ? Mathf.Clamp(r.Distance, r.MinDistance, r.MaxDistance) : r.Distance;
            float dMax = r.AllowDolly ? Mathf.Max(r.MaxDistance, d) : d;

            float topLimit = 1f - 2f * r.Limits.TopReserved;
            float botLimit = -1f + 2f * r.Limits.Bottom;
            float hardBot = -1f + 2f * r.Limits.HardBottom;
            float allowedX = r.Aspect > CameraFrameMath.SafeAspect ? CameraFrameMath.SafeAspect / r.Aspect : 1f;
            float sideLimit = allowedX * (1f - 2f * r.Limits.Side);
            float prefX = 2f * r.PreferredScreenPosition.x;
            float prefY = -2f * r.PreferredScreenPosition.y;

            bool fitsX = true, fitsY = true;
            int iter = 0;
            for (; iter < MaxIterations; iter++)
            {
                CameraPose pose = PredictPose(r.Rotation, r.FieldOfView, r.Aspect, r.TrackingPoint, sp, d);
                float minX, maxX, minY, maxY, feetY;
                if (!ProjectBox(in pose, in r, out minX, out maxX, out minY, out maxY, out feetY)) break; // behind the camera: keep the preference
                float yT = -2f * sp.y;
                float xT = 2f * sp.x;

                // vertical: shift the whole composition so the box fits under the HUD and above the bottom margin
                float hi = yT + (topLimit - maxY);
                float lo = yT + (botLimit - minY);
                fitsY = lo <= hi;
                float yStar;
                if (fitsY)
                {
                    float want = yT + (prefY - (r.PreferPairCentre ? 0.5f * (minY + maxY) : feetY));
                    yStar = Mathf.Clamp(want, lo, hi);
                }
                else if (r.AllowDolly && d < dMax - 1e-3f)
                {
                    float needed = d * (maxY - minY) / Mathf.Max(0.05f, topLimit - botLimit) * 1.02f;
                    d = Mathf.Min(dMax, Mathf.Max(d, needed));
                    continue; // re-project at the new distance before choosing a position
                }
                else
                {
                    yStar = Mathf.Max(hi, yT + (hardBot - minY)); // target under the HUD loses to the feet leaving the screen only
                }

                // horizontal: the 16:9 safe band; centre the pair when it cannot fit laterally
                float hiX = xT + (sideLimit - maxX);
                float loX = xT + (-sideLimit - minX);
                fitsX = loX <= hiX;
                float xStar;
                if (fitsX)
                {
                    float wantX = xT + (prefX - (r.PreferPairCentre ? 0.5f * (minX + maxX) : 0.5f * (feetXOf(in pose, in r))));
                    xStar = Mathf.Clamp(wantX, loX, hiX);
                }
                else if (r.AllowDolly && d < dMax - 1e-3f)
                {
                    float needed = d * (maxX - minX) / Mathf.Max(0.05f, 2f * sideLimit) * 1.02f;
                    d = Mathf.Min(dMax, Mathf.Max(d, needed));
                    continue;
                }
                else xStar = 0.5f * (loX + hiX);

                Vector2 next = ClampScreen(new Vector2(0.5f * xStar, -0.5f * yStar));
                bool converged = (next - sp).sqrMagnitude < Converged * Converged;
                sp = next;
                if (converged) { iter++; break; }
            }

            s.ScreenPosition = sp;
            s.Distance = d;
            s.Fits = fitsX && fitsY;
            s.Iterations = iter;
            s.Pose = PredictPose(r.Rotation, r.FieldOfView, r.Aspect, r.TrackingPoint, sp, d);
            ProjectBox(in s.Pose, in r, out s.BoxMinX, out s.BoxMaxX, out s.BoxMinY, out s.BoxMaxY, out s.PlayerFeetY);
            return s;
        }

        private static float feetXOf(in CameraPose pose, in FramingRequest r)
        {
            Vector2 ndc;
            return CameraFrameMath.TryProject(in pose, r.Player.Position, out ndc) ? 2f * ndc.x : 0f;
        }

        private static Vector2 ClampScreen(Vector2 sp)
        {
            return new Vector2(Mathf.Clamp(sp.x, -0.45f, 0.45f), Mathf.Clamp(sp.y, -0.45f, 0.45f));
        }

        /// <summary>NDC bounds of every subject's extents (feet, top, lateral radius at both heights). False when any point is behind the camera.</summary>
        public static bool ProjectBox(in CameraPose pose, in FramingRequest r, out float minX, out float maxX, out float minY, out float maxY, out float playerFeetY)
        {
            minX = float.MaxValue; maxX = float.MinValue; minY = float.MaxValue; maxY = float.MinValue;
            playerFeetY = 0f;
            Vector3 right = pose.Rotation * Vector3.right;
            Vector2 ndc;
            if (!CameraFrameMath.TryProject(in pose, r.Player.Position, out ndc)) return false;
            playerFeetY = ndc.y;
            if (!Accumulate(in pose, in r.Player, right, ref minX, ref maxX, ref minY, ref maxY)) return false;
            if (r.HasTarget && !Accumulate(in pose, in r.Target, right, ref minX, ref maxX, ref minY, ref maxY)) return false;
            if (r.HasCue && !Accumulate(in pose, in r.Cue, right, ref minX, ref maxX, ref minY, ref maxY)) return false;
            return true;
        }

        private static bool Accumulate(in CameraPose pose, in FramingSubject s, Vector3 right, ref float minX, ref float maxX, ref float minY, ref float maxY)
        {
            Vector3 top = s.Position + Vector3.up * s.Above;
            Vector3 bottom = s.Position - Vector3.up * s.Below;
            Vector3 lateral = right * s.Radius;
            return Point(in pose, bottom - lateral, ref minX, ref maxX, ref minY, ref maxY)
                && Point(in pose, bottom + lateral, ref minX, ref maxX, ref minY, ref maxY)
                && Point(in pose, top - lateral, ref minX, ref maxX, ref minY, ref maxY)
                && Point(in pose, top + lateral, ref minX, ref maxX, ref minY, ref maxY)
                && Point(in pose, s.Position - lateral, ref minX, ref maxX, ref minY, ref maxY)
                && Point(in pose, s.Position + lateral, ref minX, ref maxX, ref minY, ref maxY);
        }

        private static bool Point(in CameraPose pose, Vector3 world, ref float minX, ref float maxX, ref float minY, ref float maxY)
        {
            Vector2 ndc;
            if (!CameraFrameMath.TryProject(in pose, world, out ndc)) return false;
            if (ndc.x < minX) minX = ndc.x;
            if (ndc.x > maxX) maxX = ndc.x;
            if (ndc.y < minY) minY = ndc.y;
            if (ndc.y > maxY) maxY = ndc.y;
            return true;
        }
    }
}
