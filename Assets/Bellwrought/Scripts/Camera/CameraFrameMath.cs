// Bellwrought.Camera — pure frame math over a per-frame camera pose snapshot (ICameraFrame / ICameraFrameQuery; A3 §3.2;
// A5 §2.4 "the safe-frame query uses the 16:9 rect, not the full width"). No UnityEngine.Camera access here so EditMode
// tests can prove determinism.
using System;
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>Snapshot of the rendering camera taken once per rendered frame before the simulation steps.</summary>
    public readonly struct CameraPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        /// <summary>Vertical field of view, degrees.</summary>
        public readonly float FieldOfView;
        public readonly float Aspect;
        public readonly float PixelWidth;
        public readonly float PixelHeight;
        public readonly int FrameIndex;

        public CameraPose(Vector3 position, Quaternion rotation, float fieldOfView, float aspect, float pixelWidth, float pixelHeight, int frameIndex)
        {
            Position = position; Rotation = rotation; FieldOfView = fieldOfView; Aspect = aspect;
            PixelWidth = pixelWidth; PixelHeight = pixelHeight; FrameIndex = frameIndex;
        }

        public bool IsValid => PixelWidth > 0f && PixelHeight > 0f && FieldOfView > 0f && Aspect > 0f;

        /// <summary>
        /// The D-024a starting pose, built from the shipped FreeCombat profile so a test can never drift from the game:
        /// the camera orbits <paramref name="playerRoot"/> at the profile's radius and pitch and looks at the pivot.
        /// (Replaces SpecDefault, which hard-coded the retired 17 m / FOV 28 / pitch 52 lens.)
        /// </summary>
        public static CameraPose OrbitDefault(Vector3 playerRoot)
        {
            return OrbitDefault(playerRoot, 0f);
        }

        /// <summary>As above, at an explicit camera yaw in degrees.</summary>
        public static CameraPose OrbitDefault(Vector3 playerRoot, float yawDegrees)
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = playerRoot,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = p.distance,
                YawDegrees = yawDegrees,
                PitchDegrees = p.restPitchDegrees,
                GroundY = playerRoot.y,
                GroundClearance = p.groundClearanceMetres
            };
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            return new CameraPose(pose.Position, pose.Rotation, p.fieldOfView, CameraFrameMath.SafeAspect, 1920f, 1080f, 0);
        }
    }

    public static class CameraFrameMath
    {
        public const float SafeAspect = 16f / 9f;

        /// <summary>Yaw of the camera's floor-projected forward, degrees (the ICameraFrame.PlanarYawDegrees value).</summary>
        public static float PlanarYawDegrees(Quaternion rotation)
        {
            Vector3 f = rotation * Vector3.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }

        /// <summary>World-space ray through a screen pixel (origin bottom-left, as Input System mouse positions are).</summary>
        public static Ray ScreenPointToRay(in CameraPose pose, Vector2 screen)
        {
            float ndcX = (screen.x / pose.PixelWidth) * 2f - 1f;
            float ndcY = (screen.y / pose.PixelHeight) * 2f - 1f;
            float tanHalf = Mathf.Tan(pose.FieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 dirLocal = new Vector3(ndcX * tanHalf * pose.Aspect, ndcY * tanHalf, 1f);
            Vector3 dir = pose.Rotation * dirLocal;
            return new Ray(pose.Position, dir.normalized);
        }

        /// <summary>Intersects the cursor ray with the plane y = floorY. False when the ray does not reach the floor.</summary>
        public static bool TryProjectCursorToFloor(in CameraPose pose, Vector2 screen, float floorY, out Vector3 world)
        {
            world = default;
            if (!pose.IsValid) return false;
            Ray ray = ScreenPointToRay(in pose, screen);
            float dy = ray.direction.y;
            if (dy > -1e-6f) return false; // parallel to or pointing away from the floor
            float t = (floorY - ray.origin.y) / dy;
            if (t < 0f) return false;
            world = ray.origin + ray.direction * t;
            world.y = floorY;
            return true;
        }

        /// <summary>Normalized device coordinates (-1..1) of a world point; false when behind the camera.</summary>
        public static bool TryProject(in CameraPose pose, Vector3 world, out Vector2 ndc)
        {
            ndc = default;
            if (!pose.IsValid) return false;
            Vector3 local = Quaternion.Inverse(pose.Rotation) * (world - pose.Position);
            if (local.z <= 1e-5f) return false;
            float tanHalf = Mathf.Tan(pose.FieldOfView * 0.5f * Mathf.Deg2Rad);
            ndc = new Vector2(local.x / (local.z * tanHalf * pose.Aspect), local.y / (local.z * tanHalf));
            return true;
        }

        /// <summary>
        /// Inside the 16:9 safe frame shrunk by <paramref name="marginNormalized"/> (fraction of the safe rect's full size on
        /// each side). On an ultrawide display the safe width is the central 16:9 band, so nothing outside it counts as
        /// on-screen (spec §11.9: no attacks from beyond readable distance).
        /// </summary>
        public static bool IsInSafeFrame(in CameraPose pose, Vector3 world, float marginNormalized)
        {
            Vector2 ndc;
            if (!TryProject(in pose, world, out ndc)) return false;
            float m = marginNormalized < 0f ? 0f : (marginNormalized > 0.49f ? 0.49f : marginNormalized);
            float allowedX = pose.Aspect > SafeAspect ? SafeAspect / pose.Aspect : 1f;
            float allowedY = pose.Aspect < SafeAspect ? pose.Aspect / SafeAspect : 1f;
            float limX = allowedX * (1f - 2f * m);
            float limY = allowedY * (1f - 2f * m);
            return ndc.x >= -limX && ndc.x <= limX && ndc.y >= -limY && ndc.y <= limY;
        }

        /// <summary>Camera-local (screen) direction for a world direction; used to express impulses in camera space.</summary>
        public static Vector3 WorldToCameraLocalDirection(in CameraPose pose, Vector3 worldDir)
        {
            return Quaternion.Inverse(pose.Rotation) * worldDir;
        }
    }
}
