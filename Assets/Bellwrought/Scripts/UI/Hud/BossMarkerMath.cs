// Bellwrought.Presentation — where the target is, when it is not on screen (R-049; MASTER_PROMPT §11 line 1277).
//
// WHY THIS FILE EXISTS. Until lane E4 landed, Morrowfang refused to attack while it was outside the camera frame
// (`BranchDefinition.RequiresBossInSafeFrame`, true on every branch). Under D-024's free orbit camera that rule became
// a switch the player holds — turn away, the boss stops — so E4 deleted it and measured the result. Section 11 always
// expected the boss to leave the frame legitimately and answered it with an OFF-SCREEN INDICATOR; under the old gate
// the boss never legitimately did, so the indicator was never written. It is written now, and this is its arithmetic.
//
// Pure C#: no UnityEngine.Object, no Camera, no Transform. The view hands it a point already expressed in CAMERA SPACE
// (x right, y up, z forward — `Camera.transform.InverseTransformPoint`) so every case here, including the ones a real
// camera can only reach by the player pointing at the sky, is reachable from an EditMode test.
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>One solved bearing to a world point, in the screen's own terms.</summary>
    public readonly struct MarkerBearing
    {
        /// <summary>
        /// Normalized device coordinates: (0,0) is screen centre, ±1 is the frustum edge. Only finite and meaningful
        /// when <see cref="Behind"/> is false. This answers "is it on screen" and places the lock reticle; it does
        /// <b>not</b> place the off-screen marker — see <see cref="Direction"/> for why.
        /// </summary>
        public readonly Vector2 Ndc;
        /// <summary>Unit compass direction from screen centre toward the target. Always finite, even directly behind.</summary>
        public readonly Vector2 Direction;
        /// <summary>True when the point is at or behind the camera plane, so no honest projection exists.</summary>
        public readonly bool Behind;
        /// <summary>Distance from the camera to the point, metres.</summary>
        public readonly float DistanceMetres;
        /// <summary>Signed degrees from where the player is looking to where the target is; positive = to the right.</summary>
        public readonly float RelativeYawDegrees;

        public MarkerBearing(Vector2 ndc, Vector2 direction, bool behind, float distanceMetres, float relativeYawDegrees)
        {
            Ndc = ndc; Direction = direction; Behind = behind; DistanceMetres = distanceMetres;
            RelativeYawDegrees = relativeYawDegrees;
        }

        /// <summary>Clockwise degrees from straight up; 0 = top of the screen, 90 = right, 180 = directly behind.</summary>
        public float ClockDegrees
        {
            get
            {
                float d = Mathf.Atan2(Direction.x, Direction.y) * Mathf.Rad2Deg;
                return d < 0f ? d + 360f : d;
            }
        }
    }

    /// <summary>
    /// The off-screen marker's geometry. Two jobs: turn a camera-space point into a screen bearing, and clamp that
    /// bearing onto the track the marker is allowed to travel.
    /// </summary>
    public static class BossMarkerMath
    {
        /// <summary>Anything closer to the camera plane than this counts as behind it (avoids a divide that explodes).</summary>
        public const float NearPlaneEpsilon = 0.05f;
        /// <summary>How far out of the frame a behind-the-camera bearing is pushed before the track clamps it.</summary>
        public const float BehindNdcMagnitude = 64f;

        /// <summary>
        /// The marker appears once the target passes this far out in NDC, and disappears again once it comes back
        /// inside <see cref="HideNdc"/>. Two thresholds, not one, because a target sitting exactly on the frame edge
        /// would otherwise strobe the marker on and off every frame — which would be the flashing this project's
        /// standing rule forbids, arrived at by accident.
        /// </summary>
        public const float ShowNdc = 0.98f;
        public const float HideNdc = 0.90f;

        /// <summary>Proximity scale floor and the range it is measured over (metres, camera to target).</summary>
        public const float NearMetres = 3f;
        public const float FarMetres = 12f;
        public const float FarScale = 0.72f;

        /// <summary>
        /// Solve the bearing to a target.
        ///
        /// <para>
        /// <b>THE MARKER IS A COMPASS, NOT A CONTINUATION OF THE FRAME EDGE, and that was a correction.</b> The first
        /// build of this file placed the marker along the target's own projected direction, which is the obvious rule
        /// and is what most off-screen indicators do. A test written to prove it carried a bearing proved the opposite:
        /// measured at 9 m with a floor-level boss through the shipped 58° / 16:9 lens, <b>every azimuth from 45° to
        /// 135° collapsed into a four-degree band of screen bearing</b> — about 37 px of travel on the track for 90° of
        /// real-world movement. It told the player which SIDE and nothing else. The screen edge is one-dimensional and
        /// a bearing lives on a circle, so a projection has to throw one dimension away, and it throws away the wrong
        /// one for this game.
        /// </para>
        /// <para>
        /// So the mark is placed by <paramref name="relativeYawDegrees"/> instead: the signed angle from where the
        /// player is looking to where the target is, measured around the player. <b>Up is ahead, right is 90° to your
        /// right, bottom-centre is directly behind you</b>, and for any target outside the horizontal cone the marker's
        /// clock position IS its bearing, exactly. That is what makes it information rather than an alarm.
        /// </para>
        /// <para>
        /// The one thing a compass cannot say is elevation, so it keeps it exactly where it is the only thing that
        /// distinguishes: inside the horizontal cone, where the target can only have left the frame by going above or
        /// below it (the pitch band is −20…+58, so this is reachable). There the vertical projection takes over,
        /// weighted in continuously as the yaw comes back toward straight ahead.
        /// </para>
        /// <para>
        /// <b>Stated limitations.</b> (1) Outside the cone the elevation is dropped: a boss 90° to your right reads at
        /// the right edge whether it is on the floor or above you. (2) The mark is not where the target will re-enter
        /// the frame — a target at 45° reads on the upper-right diagonal and enters at the right edge, because the
        /// compass ignores the frame's aspect ratio by design.
        /// </para>
        /// </summary>
        /// <param name="cameraLocal">Target in camera space (x right, y up, z forward). Answers visibility and elevation.</param>
        /// <param name="relativeYawDegrees">Signed degrees from the camera's planar forward to the target measured from the PLAYER, positive right.</param>
        public static MarkerBearing Solve(Vector3 cameraLocal, float relativeYawDegrees, float verticalFovDegrees, float aspect)
        {
            float halfV = Mathf.Max(1f, verticalFovDegrees) * 0.5f * Mathf.Deg2Rad;
            float tanV = Mathf.Tan(halfV);
            float tanH = tanV * Mathf.Max(0.01f, aspect);
            float distance = cameraLocal.magnitude;
            bool behind = cameraLocal.z <= NearPlaneEpsilon;

            Vector2 ndc = behind
                ? new Vector2(cameraLocal.x / tanH, cameraLocal.y / tanV).normalized * BehindNdcMagnitude
                : new Vector2(cameraLocal.x / (cameraLocal.z * tanH), cameraLocal.y / (cameraLocal.z * tanV));

            // Elevation in frame-edge units: ±1 is the top/bottom of the frustum. Built from the unit direction rather
            // than from the projection so it is finite and continuous at and behind the camera plane.
            float sinHalfV = Mathf.Sin(halfV);
            float elevation = distance > 1e-4f && sinHalfV > 1e-4f
                ? Mathf.Clamp(cameraLocal.y / distance / sinHalfV, -1f, 1f)
                : 0f;

            float yaw = Mathf.DeltaAngle(0f, relativeYawDegrees);
            float cone = HorizontalHalfFovDegrees(verticalFovDegrees, aspect);
            // 0 inside the cone (only elevation can have pushed the target off frame, so elevation decides the
            // vertical), 1 outside it (the compass owns both axes). Continuous, so the mark never jumps.
            float authority = Mathf.Clamp01(Mathf.Abs(yaw) / Mathf.Max(1f, cone));
            float yawRadians = yaw * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(
                Mathf.Sin(yawRadians),
                Mathf.Cos(yawRadians) * authority + elevation * (1f - authority));
            if (direction.sqrMagnitude < 1e-10f) direction = new Vector2(0f, 1f);  // dead ahead and dead centre

            return new MarkerBearing(ndc, direction.normalized, behind, distance, yaw);
        }

        /// <summary>Half the HORIZONTAL field of view, degrees — the cone inside which only elevation can hide a target.</summary>
        public static float HorizontalHalfFovDegrees(float verticalFovDegrees, float aspect)
        {
            float tanV = Mathf.Tan(Mathf.Max(1f, verticalFovDegrees) * 0.5f * Mathf.Deg2Rad);
            return Mathf.Atan(tanV * Mathf.Max(0.01f, aspect)) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// True when the bearing is far enough out of frame to warrant a marker. <paramref name="visible"/> is the
        /// marker's current state, so the two thresholds behave as hysteresis rather than as one strobing edge.
        /// </summary>
        public static bool ShouldShow(in MarkerBearing bearing, bool visible)
        {
            if (bearing.Behind) return true;
            float out01 = Mathf.Max(Mathf.Abs(bearing.Ndc.x), Mathf.Abs(bearing.Ndc.y));
            return visible ? out01 > HideNdc : out01 > ShowNdc;
        }

        /// <summary>
        /// Where the marker sits, in canvas-local units measured from the canvas centre. The track is an ellipse
        /// inscribed in the canvas with a different inset on each side, because the HUD is not symmetrical: the
        /// name/health strip owns the top rows and the Toll cluster owns a bottom corner, and the marker may not be
        /// drawn through either. An ellipse rather than a rounded rectangle for one measured reason — a rectangular
        /// track runs its bottom edge straight through the bottom-left cluster, and an elliptical one passes above it.
        /// </summary>
        /// <param name="direction">Unit bearing from <see cref="MarkerBearing.Direction"/>.</param>
        /// <param name="halfWidth">Half the canvas width, canvas units.</param>
        /// <param name="halfHeight">Half the canvas height, canvas units.</param>
        public static Vector2 TrackPoint(Vector2 direction, float halfWidth, float halfHeight,
            float sideInset, float topInset, float bottomInset)
        {
            if (direction.sqrMagnitude < 1e-10f) direction = new Vector2(0f, -1f);
            direction = direction.normalized;
            float a = Mathf.Max(1f, halfWidth - sideInset);
            float b = Mathf.Max(1f, halfHeight - (direction.y >= 0f ? topInset : bottomInset));
            float dx = direction.x / a;
            float dy = direction.y / b;
            float t = 1f / Mathf.Sqrt(Mathf.Max(1e-12f, dx * dx + dy * dy));
            return direction * t;
        }

        /// <summary>
        /// Marker size multiplier by distance: full size inside <see cref="NearMetres"/>, <see cref="FarScale"/> at and
        /// beyond <see cref="FarMetres"/>. Size, not brightness — a marker that got brighter as the danger closed would
        /// be the flash this project refuses, and a size ramp survives every colour-vision preset.
        /// </summary>
        public static float ProximityScale(float distanceMetres)
        {
            if (distanceMetres <= NearMetres) return 1f;
            if (distanceMetres >= FarMetres) return FarScale;
            float t = (distanceMetres - NearMetres) / (FarMetres - NearMetres);
            return Mathf.Lerp(1f, FarScale, t);
        }

        /// <summary>
        /// Z rotation, degrees, that points a marker authored NOSE-UP (the tick at v = 1) outward along the bearing.
        /// uGUI rotates counter-clockwise, the bearing is measured clockwise from up, hence the negation.
        /// </summary>
        public static float OutwardRotation(Vector2 direction)
        {
            if (direction.sqrMagnitude < 1e-10f) direction = new Vector2(0f, -1f);
            return -Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Half-height in canvas units of a reticle that should frame a target <paramref name="silhouetteMetres"/>
        /// tall at <paramref name="distanceMetres"/>. Derived from the lens rather than from a constant so the brackets
        /// sit ON the target at every range instead of being a fixed badge near the middle of the screen, which is what
        /// shipped before this lane: a 120x120 image pinned at (0.5, 0.5) that nothing ever moved.
        /// </summary>
        public static float ReticleHalfSize(float silhouetteMetres, float distanceMetres, float verticalFovDegrees,
            float canvasHalfHeight, float minHalf, float maxHalf)
        {
            float tanV = Mathf.Tan(Mathf.Max(1f, verticalFovDegrees) * 0.5f * Mathf.Deg2Rad);
            float d = Mathf.Max(0.2f, distanceMetres);
            float half = 0.5f * silhouetteMetres / (d * tanV) * canvasHalfHeight;
            return Mathf.Clamp(half, minHalf, maxHalf);
        }
    }
}
