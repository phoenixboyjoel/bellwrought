// Bellwrought.Camera — the player-controlled yaw orbit and dolly bias (O-D1, Wave D: "free orbit and zoom in the hub; in a
// fight, bounded manual yaw that eases back behind the player"). Pure math over a value struct so EditMode tests can prove
// the bound, the wrap and the ease without a scene: CameraModeService owns the only instance and feeds it the per-mode
// tuning every frame.
//
// The bound is load-bearing, not cosmetic. Morrowfang's brain rejects every branch whose BranchDefinition sets
// RequiresBossInSafeFrame while ICameraFrameQuery.IsInSafeFrame is false (BossBrain → RejectReason.CameraVisibility), so a
// camera the player can swing far enough is a camera the player can use to switch the boss off. R-033 is closed by the
// COMBAT LIMIT, never by relaxing the safe-frame margin: CameraOrbitSafeFrameTests sweeps the limit against the real
// solver and the real IsInSafeFrame and fails if any (separation, bearing, offset) inside the limit loses the boss.
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>
    /// One mode's orbit rules, rebuilt from its <see cref="CameraModeProfile"/> and the player's settings each frame.
    /// </summary>
    public readonly struct CameraOrbitTuning
    {
        /// <summary>Bound on |yaw offset| in degrees. 180 with <see cref="Free"/> means the full circle.</summary>
        public readonly float YawLimitDegrees;
        /// <summary>Hub navigation: the offset wraps, the dolly bias is live and nothing auto-recentres.</summary>
        public readonly bool Free;
        /// <summary>Seconds after the last orbit input before the auto-recenter ease begins.</summary>
        public readonly float HoldSeconds;
        /// <summary>Time constant of the ease back to the authored yaw, seconds. 0 snaps.</summary>
        public readonly float RecenterSeconds;
        /// <summary>SettingsData.camera.autoRecenter. False holds the offset; the bound still applies, so the safe-frame guarantee does not depend on it.</summary>
        public readonly bool AutoRecenter;

        public CameraOrbitTuning(float yawLimitDegrees, bool free, float holdSeconds, float recenterSeconds, bool autoRecenter)
        {
            YawLimitDegrees = Mathf.Clamp(yawLimitDegrees, 0f, 180f);
            Free = free;
            HoldSeconds = Mathf.Max(0f, holdSeconds);
            RecenterSeconds = Mathf.Max(0f, recenterSeconds);
            AutoRecenter = autoRecenter;
        }

        /// <summary>A mode that gives the player no camera control at all (intro, transition, stagger, death, victory).</summary>
        public static CameraOrbitTuning Locked => new CameraOrbitTuning(0f, false, 0f, 0.35f, true);
    }

    /// <summary>
    /// Where the player has pushed the camera: a yaw offset from the authored arena angle and a normalized dolly bias.
    /// −1 is <c>zoomMin</c>, 0 is the mode's authored distance, +1 is <c>zoomMax</c>.
    /// </summary>
    public struct CameraOrbitState
    {
        /// <summary>Degrees added to the authored arena yaw. Always inside the live tuning's bound after <see cref="Tick"/>.</summary>
        public float YawOffsetDegrees;
        /// <summary>−1..+1 across the mode's zoom range. Only a Free (hub) tuning lets the player move it.</summary>
        public float ZoomBias;

        private float _idleSeconds;
        private bool _recentering;

        /// <summary>True while the offset is easing back to the authored angle (auto or after <see cref="Recenter"/>).</summary>
        public bool IsRecentering => _recentering;
        /// <summary>Seconds since the last orbit or zoom input.</summary>
        public float IdleSeconds => _idleSeconds;
        /// <summary>The camera is where the author put it: no offset and no dolly bias.</summary>
        public bool IsCentred => Mathf.Abs(YawOffsetDegrees) < 0.01f && Mathf.Abs(ZoomBias) < 0.001f;

        /// <summary>Absolute yaw offset in degrees, clamped (or wrapped, when free) into the tuning's bound.</summary>
        public void SetYaw(float degrees, in CameraOrbitTuning tuning)
        {
            YawOffsetDegrees = Clamp(degrees, in tuning);
            _idleSeconds = 0f;
            _recentering = false;
        }

        /// <summary>Rate-style orbit: add a delta in degrees to the current offset.</summary>
        public void AddYaw(float deltaDegrees, in CameraOrbitTuning tuning)
        {
            if (Mathf.Abs(deltaDegrees) < 1e-6f) return;
            SetYaw(YawOffsetDegrees + deltaDegrees, in tuning);
        }

        /// <summary>Absolute dolly bias. Ignored unless the mode allows zoom (hub only, O-D1).</summary>
        public void SetZoomBias(float bias, in CameraOrbitTuning tuning)
        {
            if (!tuning.Free) return;
            ZoomBias = Mathf.Clamp(bias, -1f, 1f);
            _idleSeconds = 0f;
            _recentering = false;
        }

        public void AddZoomBias(float delta, in CameraOrbitTuning tuning)
        {
            if (!tuning.Free || Mathf.Abs(delta) < 1e-6f) return;
            SetZoomBias(ZoomBias + delta, in tuning);
        }

        /// <summary>The recenter button: ease the yaw back to the authored angle and the dolly back to the authored distance.</summary>
        public void Recenter()
        {
            _recentering = true;
            _idleSeconds = float.MaxValue;
        }

        /// <summary>Drop every offset immediately (mode reset, scene change, context change).</summary>
        public void SnapToCentre()
        {
            YawOffsetDegrees = 0f;
            ZoomBias = 0f;
            _idleSeconds = 0f;
            _recentering = false;
        }

        /// <summary>
        /// Advances the idle timer and the ease. Combat modes ease back to the authored angle once the player stops
        /// pushing; a Free (hub) tuning only eases when <see cref="Recenter"/> asked for it.
        /// </summary>
        /// <summary>
        /// Folds a standing offset into a (possibly tighter) tuning without advancing the ease. Called whenever the mode
        /// changes: walking out of the hub's free orbit into a fight's 12° bound must not leave the camera 170° off.
        /// </summary>
        public void ClampTo(in CameraOrbitTuning tuning)
        {
            YawOffsetDegrees = Clamp(YawOffsetDegrees, in tuning);
            if (!tuning.Free) ZoomBias = 0f;
        }

        public void Tick(float deltaSeconds, in CameraOrbitTuning tuning)
        {
            if (deltaSeconds > 0f && _idleSeconds < float.MaxValue) _idleSeconds += deltaSeconds;

            // A mode change can tighten the bound under a standing offset (hub 180° → combat 12°): clamp first, always.
            ClampTo(in tuning);

            bool auto = !tuning.Free && tuning.AutoRecenter && _idleSeconds >= tuning.HoldSeconds;
            if (!_recentering && !auto) return;

            if (tuning.RecenterSeconds <= 1e-4f || deltaSeconds <= 0f)
            {
                YawOffsetDegrees = 0f;
                ZoomBias = 0f;
                _recentering = false;
                return;
            }

            float k = 1f - Mathf.Exp(-deltaSeconds / tuning.RecenterSeconds);
            YawOffsetDegrees = Mathf.Lerp(YawOffsetDegrees, 0f, k);
            ZoomBias = Mathf.Lerp(ZoomBias, 0f, k);
            if (Mathf.Abs(YawOffsetDegrees) < 0.01f) YawOffsetDegrees = 0f;
            if (Mathf.Abs(ZoomBias) < 0.001f) ZoomBias = 0f;
            if (YawOffsetDegrees == 0f && ZoomBias == 0f) _recentering = false;
        }

        /// <summary>Camera distance in metres for the current bias: −1 → <paramref name="min"/>, 0 → <paramref name="distance"/>, +1 → <paramref name="max"/>.</summary>
        public float DistanceFor(float distance, float min, float max)
        {
            return DistanceForBias(ZoomBias, distance, min, max);
        }

        public static float DistanceForBias(float bias, float distance, float min, float max)
        {
            if (max < min) { float t = min; min = max; max = t; }
            float d = Mathf.Clamp(distance, min, max);
            float b = Mathf.Clamp(bias, -1f, 1f);
            return b >= 0f ? Mathf.Lerp(d, max, b) : Mathf.Lerp(d, min, -b);
        }

        /// <summary>Wrapped into (−180, 180] when free, clamped to ±limit otherwise.</summary>
        private static float Clamp(float degrees, in CameraOrbitTuning tuning)
        {
            if (float.IsNaN(degrees)) return 0f;
            if (tuning.Free && tuning.YawLimitDegrees >= 179.999f) return Wrap180(degrees);
            float limit = tuning.YawLimitDegrees;
            return Mathf.Clamp(tuning.Free ? Wrap180(degrees) : degrees, -limit, limit);
        }

        /// <summary>Folds an angle into (−180, 180].</summary>
        public static float Wrap180(float degrees)
        {
            float d = Mathf.Repeat(degrees + 180f, 360f) - 180f;
            return d <= -180f ? 180f : d;
        }
    }
}
