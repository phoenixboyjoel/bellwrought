// Bellwrought.Camera — the Dark Souls 3 orbit pose, as closed-form math (D-024a/D-024b, Wave E lane E1).
//
// THE INVERSION THIS FILE IS. Until Wave E the camera's ROTATION was the input: CameraModeService wrote
// Quaternion.Euler(arenaPitch, arenaYaw + offset, 0) onto the vcam and CinemachinePositionComposer derived the camera's
// POSITION from it, so the camera was a fixed 2.5D lens that could be nudged a few degrees. A soulslike camera runs the
// other way: the camera POSITION orbits the player on a sphere at a radius, and the look direction is DERIVED from where
// that position ended up. Everything here is that derivation, and nothing here touches Cinemachine — the rig writes the
// pose this returns onto the vcam transform, which is exactly what CinemachineCamera.PullStateFromVirtualCamera reads
// when a vcam carries no Body/Aim component (verified against the 3.1.7 source, CinemachineCamera.cs:218 and
// CinemachineVirtualCameraBase.cs:694).
//
// Why hand-rolled instead of CinemachineOrbitalFollow / CinemachineThirdPersonFollow:
//   * The project needs the pose in EditMode, without Cinemachine running. CameraFramingSolver.PredictPose existed only
//     because the composer's internals had to be re-derived in pure C#, and it died the moment the composer did. An
//     orbit we own is modelled exactly by construction, not by reverse engineering a third party every upgrade.
//   * CinemachineThirdPersonFollow derives its azimuth from the FOLLOW TARGET's rotation. The player's facing is driven
//     by movement and by lock-on, so a camera bolted to it would spin with every dodge — the opposite of DS3, where the
//     camera yaw is independent and the player turns underneath it.
//   * CinemachineOrbitalFollow would work, but its axis semantics (ranges, wrap, recentering, binding modes) become a
//     second source of truth for the same three numbers this project already has to clamp and to test itself.
// What Cinemachine still owns and is NOT reimplemented here: blending between vcams (CinemachineBrain), impulse/shake
// (CinemachineImpulseListener) and obstacle avoidance (CinemachineDeoccluder, which corrects the position AFTER this).
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>The geometry one orbit solve needs. Everything is metres and degrees; nothing here is a Unity object.</summary>
    public struct OrbitRequest
    {
        /// <summary>The player's render root — the feet (R-014: the interpolated visual, never the simulation root).</summary>
        public Vector3 PlayerRoot;
        /// <summary>Metres from the feet to the orbit centre. 1.55 m is the neck/eye line of a 1.75 m player.</summary>
        public float PivotHeight;
        /// <summary>Metres the aim point sits ABOVE the orbit centre, which drops the player into the lower middle of the frame (DS3 composition). 0 aims straight at the pivot.</summary>
        public float LookHeightOffset;
        /// <summary>Camera-to-pivot distance in metres before collision.</summary>
        public float Radius;
        /// <summary>World yaw of the camera, degrees. 0 looks toward +Z.</summary>
        public float YawDegrees;
        /// <summary>Camera pitch, degrees. POSITIVE looks DOWN (Unity's Euler x convention).</summary>
        public float PitchDegrees;
        /// <summary>Floor height the camera may not sink below (metres, world). Normally the player's feet.</summary>
        public float GroundY;
        /// <summary>Metres of clearance kept above <see cref="GroundY"/>. Absorbs the last few degrees of look-up so the camera slides along the floor instead of through it.</summary>
        public float GroundClearance;
        /// <summary>
        /// D-024d. An explicit world point to look at, replacing "the pivot plus <see cref="LookHeightOffset"/>". A hard
        /// lock sets it to a point between the player and the target so both are framed and the target sits near the
        /// middle of the screen, which is what a lock camera is FOR.
        /// <para>
        /// IT MUST STAY IN THE VERTICAL PLANE THROUGH THE CAMERA AND THE PIVOT. The look direction is derived, so an
        /// off-axis aim would rotate the camera's planar yaw away from <see cref="YawDegrees"/> — and the planar yaw is
        /// what the movement stick is rotated by. Under a hard lock the camera, the player and the target are collinear
        /// in plan by construction (the yaw IS the bearing), so a point between them is always in that plane. Nothing
        /// else may set this.
        /// </para>
        /// </summary>
        public Vector3 AimOverride;
        public bool HasAimOverride;

        /// <summary>
        /// WAVE G, defect 4 — the shoulder. Metres the PLAYER'S BODY is pushed sideways in frame: positive puts them
        /// to the RIGHT (the camera steps to its own left by the same amount). Applied as a pure TRANSLATION of the
        /// camera with the look direction left alone, which is the only construction that can do this without
        /// touching the movement frame: rotating the camera would rotate <see cref="OrbitPose.PlanarYawDegrees"/>, and
        /// the movement stick is rotated by that. A translation leaves the planar yaw bit-identical and separates the
        /// two actors by PARALLAX, which is exactly what is wanted — the near player moves off centre by s/R and the
        /// far target by only s/(R+D), so they stop projecting to the same place.
        /// <para>
        /// The sign is not arbitrary: D-025 moved the bottom HUD cluster to bottom-LEFT, so the player goes right.
        /// </para>
        /// </summary>
        public float ShoulderMetres;
        /// <summary>WAVE G. Metres the camera is raised after the orbit solve, again without rotating. Small; the orbit PITCH is the cheap way to raise a camera, because it tilts down as it climbs and keeps the player's feet in frame.</summary>
        public float CompositionRaiseMetres;
    }

    /// <summary>The solved orbit: where the camera is, where it points, and what the solve had to give up.</summary>
    public readonly struct OrbitPose
    {
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        /// <summary>The point the camera looks at (pivot + look offset).</summary>
        public readonly Vector3 AimPoint;
        /// <summary>The orbit centre (player root + pivot height).</summary>
        public readonly Vector3 Pivot;
        /// <summary>True when the ground clearance raised the camera, i.e. the player asked to look further up than the floor allows.</summary>
        public readonly bool GroundClamped;
        /// <summary>
        /// WAVE G. The composition translation folded into <see cref="Position"/> (shoulder + raise, world space).
        /// <c>Position - CompositionOffset</c> is the point on the orbit sphere, which is what "the camera is
        /// <c>distance</c> from the pivot" still means.
        /// </summary>
        public readonly Vector3 CompositionOffset;

        public OrbitPose(Vector3 position, Quaternion rotation, Vector3 aimPoint, Vector3 pivot, bool groundClamped)
            : this(position, rotation, aimPoint, pivot, groundClamped, Vector3.zero)
        {
        }

        public OrbitPose(Vector3 position, Quaternion rotation, Vector3 aimPoint, Vector3 pivot, bool groundClamped,
                         Vector3 compositionOffset)
        {
            Position = position; Rotation = rotation; AimPoint = aimPoint; Pivot = pivot; GroundClamped = groundClamped;
            CompositionOffset = compositionOffset;
        }

        /// <summary>Where the camera would stand with no composition offset — the point on the orbit sphere.</summary>
        public Vector3 OrbitPosition => Position - CompositionOffset;

        /// <summary>Planar yaw of the solved rotation, degrees — the value ICameraFrame.PlanarYawDegrees publishes and the movement stick is rotated by.</summary>
        public float PlanarYawDegrees => CameraFrameMath.PlanarYawDegrees(Rotation);
    }

    public static class CameraOrbitSolver
    {
        /// <summary>Below this the orbit is degenerate and the look direction is undefined.</summary>
        public const float MinRadius = 0.25f;

        /// <summary>
        /// The whole camera, in one function. The camera sits at Radius from the pivot along the (yaw, pitch) direction
        /// and looks at the aim point; if that puts it under the floor the position is raised and the look direction
        /// RE-DERIVED, so the player stays framed while the camera skims the ground rather than clipping through it.
        /// </summary>
        public static OrbitPose Solve(in OrbitRequest r)
        {
            Vector3 pivot = r.PlayerRoot + Vector3.up * r.PivotHeight;
            Vector3 aim = r.HasAimOverride ? r.AimOverride : pivot + Vector3.up * r.LookHeightOffset;
            float radius = Mathf.Max(MinRadius, r.Radius);
            Quaternion rot = Quaternion.Euler(r.PitchDegrees, r.YawDegrees, 0f);
            // The direction the camera LOOKS; the camera stands that far back along it.
            Vector3 forward = rot * Vector3.forward;
            Vector3 pos = pivot - forward * radius;

            bool clamped = false;
            float floor = r.GroundY + Mathf.Max(0f, r.GroundClearance);
            if (pos.y < floor)
            {
                pos.y = floor;
                clamped = true;
            }

            Vector3 toAim = aim - pos;
            Quaternion look = rot;
            if (toAim.sqrMagnitude >= 1e-6f)
            {
                // Degenerate (the camera is standing on its own aim point): keep the requested rotation rather than NaN.
                look = Quaternion.LookRotation(toAim, Vector3.up);
            }

            // WAVE G — the composition offset. Applied LAST and as a translation only, so the rotation above (and with
            // it the planar yaw the movement stick is rotated by) is the rotation that renders. The lateral axis is the
            // FLOOR-PROJECTED right of the look direction, so a shoulder never changes the camera's height and a raise
            // never changes its bearing.
            Vector3 offset = Vector3.zero;
            if (Mathf.Abs(r.ShoulderMetres) > 1e-5f)
            {
                Vector3 right = look * Vector3.right;
                right.y = 0f;
                if (right.sqrMagnitude > 1e-8f) offset -= right.normalized * r.ShoulderMetres;
            }
            if (Mathf.Abs(r.CompositionRaiseMetres) > 1e-5f) offset += Vector3.up * r.CompositionRaiseMetres;

            return new OrbitPose(pos + offset, look, aim, pivot, clamped, offset);
        }

        /// <summary>World yaw, degrees, of the horizontal bearing from one point to another. 0 when the two are stacked vertically.</summary>
        public static float BearingDegrees(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-8f) return 0f;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>The pitch, in degrees, of a direction under this file's convention (positive = looking down).</summary>
        public static float PitchOfDirection(Vector3 direction)
        {
            if (direction.sqrMagnitude < 1e-8f) return 0f;
            return -Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// D-024d — lock-on drives the camera. Yaw is the bearing from the player's pivot to the target's lock point, so
        /// the target is dead ahead and the player is between the camera and it (the DS3 arrangement, and the reason
        /// locked strafing reads as circling something rather than sidestepping in a void).
        /// </summary>
        public static float LockYawDegrees(Vector3 playerRoot, float pivotHeight, Vector3 targetPoint)
        {
            return BearingDegrees(playerRoot + Vector3.up * pivotHeight, targetPoint);
        }

        /// <summary>
        /// D-024d. Where a hard lock aims: <paramref name="midBias"/> of the way from the player's pivot to the target's
        /// lock point, so the target is framed near the middle and the player sits below it.
        /// <para>
        /// THIS REPLACED A FIXED-POINT SOLVE, and the reason is worth keeping. The first design kept the camera aimed at
        /// the player and searched for the PITCH at which the target also happened to be framed. That is a feedback
        /// loop — pitching down raises the camera, which demands more pitch — and it was measured converging at about
        /// 0.8 per pass toward 39.8 degrees for a low target 1.5 m away: a top-down camera on a hound standing next to
        /// you, reached slowly enough that a two-pass approximation looked fine and a three-pass one did not. Aiming at
        /// the point you want framed removes the question: the pitch is then only the camera's HEIGHT on the orbit, the
        /// framing is correct at every pitch, and a tall target raises the aim by itself.
        /// </para>
        /// </summary>
        public static Vector3 LockAimPoint(Vector3 playerRoot, float pivotHeight, Vector3 targetPoint, float midBias)
        {
            Vector3 pivot = playerRoot + Vector3.up * pivotHeight;
            return Vector3.Lerp(pivot, targetPoint, Mathf.Clamp01(midBias));
        }

        /// <summary>
        /// WAVE G. The lock aim, rebuilt so it obeys <see cref="OrbitRequest.AimOverride"/>'s own rule at every instant
        /// and stops dragging the player out of the bottom of the frame at long range.
        /// <para>
        /// TWO CHANGES, both measured. (1) IT IS BUILT ON <paramref name="cameraYawDegrees"/>, NOT ON THE TARGET'S
        /// BEARING. The horizontal component of pivot→target is rotated onto the camera's own yaw, so the aim is in the
        /// vertical plane through the camera and the pivot BY CONSTRUCTION — including during the swing onto a newly
        /// acquired target, where the two differ. Wave E wrote that the off-axis aim during that swing was "correct
        /// rather than a defect" because the rendered yaw leads the orbit yaw; it is a defect, because
        /// <c>ICameraFrame.PlanarYawDegrees</c> publishes the rendered yaw and that rotates the movement stick, so
        /// pressing lock while holding forward redirected the player by up to 27.5 degrees on one frame. When the yaw
        /// has arrived this returns exactly what <see cref="LockAimPoint"/> returns.
        /// (2) THE BIAS IS CAPPED IN METRES. <paramref name="midBias"/> of the way to a target 14 m away is 7 m ahead of
        /// the player, which pitches the camera down onto the gap and pushes the player's feet 60 rows into the bottom
        /// HUD band (the Wave E pinned measurement). Aiming at most <paramref name="maxAheadMetres"/> ahead keeps the
        /// near composition identical and fixes the far one: the target is centred by the YAW at any range, so the aim
        /// only ever has to buy the vertical.
        /// </para>
        /// </summary>
        public static Vector3 LockAimPoint(Vector3 playerRoot, float pivotHeight, Vector3 targetPoint,
                                           float midBias, float maxAheadMetres, float cameraYawDegrees)
        {
            Vector3 pivot = playerRoot + Vector3.up * pivotHeight;
            Vector3 delta = targetPoint - pivot;
            float planar = new Vector2(delta.x, delta.z).magnitude;
            if (planar < 1e-4f) return Vector3.Lerp(pivot, targetPoint, Mathf.Clamp01(midBias));

            float ahead = planar * Mathf.Clamp01(midBias);
            if (maxAheadMetres > 0f && ahead > maxAheadMetres) ahead = maxAheadMetres;
            float bias = ahead / planar;

            float yaw = cameraYawDegrees * Mathf.Deg2Rad;
            return new Vector3(pivot.x + Mathf.Sin(yaw) * ahead,
                               pivot.y + delta.y * bias,
                               pivot.z + Mathf.Cos(yaw) * ahead);
        }

        /// <summary>
        /// Exponential approach constant for a time constant of tau seconds. A zero tau snaps; a zero-length frame moves
        /// nothing, which matters because the service re-solves the pose on every setter call as well as every
        /// LateUpdate — a refresh with no time in it must not be allowed to teleport the camera.
        /// </summary>
        public static float Approach(float tau, float deltaSeconds)
        {
            if (tau <= 1e-4f) return 1f;
            if (deltaSeconds <= 0f) return 0f;
            return 1f - Mathf.Exp(-deltaSeconds / tau);
        }

        /// <summary>Shortest-arc lerp between two yaw angles, result wrapped into (-180, 180].</summary>
        public static float LerpAngle(float from, float to, float t)
        {
            float delta = CameraOrbitState.Wrap180(to - from);
            return CameraOrbitState.Wrap180(from + delta * t);
        }
    }
}
