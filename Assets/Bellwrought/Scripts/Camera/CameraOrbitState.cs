// Bellwrought.Camera — where the player has put the camera: ABSOLUTE spherical coordinates (D-024a/D-024b, Wave E).
//
// WHAT CHANGED, AND WHY THE OLD TESTS DID NOT SURVIVE IT. Before Wave E this struct held a single scalar: a yaw OFFSET
// from an authored arena angle, bounded to a few degrees, easing back to zero. That is a different object from this one.
// A soulslike camera has no authored angle to be an offset from — yaw is absolute and wraps the full circle, pitch is a
// second degree of freedom the player drives directly, and "recentre" means "put the camera behind the player" rather
// than "put the camera back where the author left it". Every one of CameraOrbitStateTests' ten cases was an argument
// about the old semantics, so the suite is rewritten with the struct rather than patched around it.
//
// Pitch convention throughout Bellwrought.Camera: POSITIVE PITCH LOOKS DOWN (Unity's Euler x). A clamp of -20 .. 58
// therefore means "20 degrees of look-up, 58 of look-down".
//
// Still pure math over a value struct, for the same reason as before: CameraModeService owns the only instance and feeds
// it the live mode's tuning every frame, so the clamp, the wrap, the ease and the lock-follow can all be proven in
// EditMode without a scene, a rig or Cinemachine.
using UnityEngine;

namespace Bellwrought.Camera
{
    /// <summary>
    /// One mode's orbit rules, rebuilt from its <see cref="CameraModeProfile"/> and the player's settings each frame.
    /// </summary>
    public readonly struct CameraOrbitTuning
    {
        /// <summary>Minimum pitch in degrees (negative = how far the player may look UP).</summary>
        public readonly float PitchMinDegrees;
        /// <summary>Maximum pitch in degrees (positive = how far the player may look DOWN).</summary>
        public readonly float PitchMaxDegrees;
        /// <summary>The pitch the camera eases back to when it recentres.</summary>
        public readonly float RestPitchDegrees;
        /// <summary>May the player move the camera at all? False in the cinematic modes (intro, transition, stagger, death, victory).</summary>
        public readonly bool PlayerControlled;
        /// <summary>May the player dolly in and out inside the mode's zoom band? DS3 has no combat zoom; the hub is a navigation space and keeps it (O-D1).</summary>
        public readonly bool AllowZoom;
        /// <summary>Seconds after the last camera input before the auto-recentre ease begins.</summary>
        public readonly float HoldSeconds;
        /// <summary>Time constant of the ease back behind the player, seconds. 0 snaps.</summary>
        public readonly float RecenterSeconds;
        /// <summary>SettingsData.camera.autoRecenter. False holds the camera where the player left it; the clamps still apply.</summary>
        public readonly bool AutoRecenter;
        /// <summary>
        /// D-024d. How strongly a live lock target owns the camera yaw: 0 = not at all (free camera), 1 = the camera
        /// yaw IS the bearing to the target and player yaw input is ignored (hard lock). Between the two the target
        /// only wins while the player is idle, which is what makes soft lock an assist rather than a fight.
        /// </summary>
        public readonly float LockYawWeight;
        /// <summary>Time constant with which the camera follows a moving lock target, seconds.</summary>
        public readonly float LockTrackSeconds;

        public CameraOrbitTuning(float pitchMin, float pitchMax, float restPitch, bool playerControlled, bool allowZoom,
                                 float holdSeconds, float recenterSeconds, bool autoRecenter,
                                 float lockYawWeight, float lockTrackSeconds)
        {
            PitchMinDegrees = Mathf.Clamp(pitchMin, -89f, 89f);
            PitchMaxDegrees = Mathf.Clamp(Mathf.Max(pitchMax, pitchMin), -89f, 89f);
            RestPitchDegrees = Mathf.Clamp(restPitch, PitchMinDegrees, PitchMaxDegrees);
            PlayerControlled = playerControlled;
            AllowZoom = allowZoom;
            HoldSeconds = Mathf.Max(0f, holdSeconds);
            RecenterSeconds = Mathf.Max(0f, recenterSeconds);
            AutoRecenter = autoRecenter;
            LockYawWeight = Mathf.Clamp01(lockYawWeight);
            LockTrackSeconds = Mathf.Max(0f, lockTrackSeconds);
        }

        /// <summary>A mode that gives the player no camera control at all (intro, transition, stagger, death, victory).</summary>
        public static CameraOrbitTuning Locked =>
            new CameraOrbitTuning(-10f, 35f, 12f, false, false, 0f, 0.5f, true, 0f, 0.35f);

        /// <summary>True when the lock target, not the player, owns the yaw outright.</summary>
        public bool LockDrivesYaw => LockYawWeight >= 0.999f;
    }

    /// <summary>
    /// The camera's absolute spherical coordinates around the player: world yaw, pitch (positive = down) and a
    /// normalized dolly bias across the mode's zoom band (-1 = zoomMin, 0 = the authored radius, +1 = zoomMax).
    /// </summary>
    public struct CameraOrbitState
    {
        /// <summary>Absolute world yaw in degrees, always wrapped into (-180, 180].</summary>
        public float YawDegrees;
        /// <summary>Absolute pitch in degrees, positive looking DOWN. Always inside the live tuning's clamp after <see cref="Tick"/>.</summary>
        public float PitchDegrees;
        /// <summary>-1..+1 across the mode's zoom band. Only a tuning that allows zoom lets the player move it.</summary>
        public float ZoomBias;

        private float _idleSeconds;
        private bool _recentering;
        private bool _seeded;

        /// <summary>True while the camera is easing back behind the player (auto or after <see cref="Recenter"/>).</summary>
        public bool IsRecentering => _recentering;
        /// <summary>Seconds since the last camera input.</summary>
        public float IdleSeconds => _idleSeconds;
        /// <summary>False until the camera has been placed at least once; the first placement snaps instead of easing.</summary>
        public bool IsSeeded => _seeded;

        // ------------------------------------------------------------------ player input

        /// <summary>
        /// Absolute world yaw, degrees. Wraps; there is no bound on yaw in an orbit camera.
        /// <para>
        /// Refused while a hard lock owns the yaw, for the same reason <see cref="AddYaw"/> is. An absolute setter that
        /// walked past the lock would be a back door into exactly the rule D-024d exists to state, and the PlayMode
        /// suite caught it doing so. <see cref="SnapTo"/> is the un-gated placement call; this one is player input.
        /// </para>
        /// </summary>
        public void SetYaw(float degrees, in CameraOrbitTuning tuning)
        {
            if (!tuning.PlayerControlled || tuning.LockDrivesYaw) return;
            YawDegrees = Wrap180(degrees);
            MarkInput();
        }

        /// <summary>Absolute pitch, degrees (positive = down), clamped into the mode's band.</summary>
        public void SetPitch(float degrees, in CameraOrbitTuning tuning)
        {
            if (!tuning.PlayerControlled) return;
            PitchDegrees = ClampPitch(degrees, in tuning);
            MarkInput();
        }

        /// <summary>Rate-style orbit: add a yaw delta in degrees. Ignored while a hard lock owns the yaw (D-024d).</summary>
        public void AddYaw(float deltaDegrees, in CameraOrbitTuning tuning)
        {
            if (Mathf.Abs(deltaDegrees) < 1e-6f || !tuning.PlayerControlled || tuning.LockDrivesYaw) return;
            YawDegrees = Wrap180(YawDegrees + deltaDegrees);
            MarkInput();
        }

        /// <summary>
        /// Rate-style pitch: add a delta in degrees, clamped.
        /// <para>
        /// LOCK-ON ARBITRATION (D-024d), decided deliberately: a hard lock takes the YAW outright and leaves the PITCH
        /// to the player. Yaw has to be the bearing or the lock is not a lock, and the stick's horizontal axis is the
        /// target switch. Pitch has no competing meaning while locked, and taking it as well — which is what DS3 does —
        /// costs the player the ability to look up at something rearing over them for no gain. The pitch they choose
        /// drifts back to the mode's resting pitch once they stop pushing, so the lock framing reasserts itself.
        /// </para>
        /// </summary>
        public void AddPitch(float deltaDegrees, in CameraOrbitTuning tuning)
        {
            if (Mathf.Abs(deltaDegrees) < 1e-6f || !tuning.PlayerControlled) return;
            PitchDegrees = ClampPitch(PitchDegrees + deltaDegrees, in tuning);
            MarkInput();
        }

        public void SetZoomBias(float bias, in CameraOrbitTuning tuning)
        {
            if (!tuning.AllowZoom) return;
            ZoomBias = Mathf.Clamp(bias, -1f, 1f);
            MarkInput();
        }

        public void AddZoomBias(float delta, in CameraOrbitTuning tuning)
        {
            if (!tuning.AllowZoom || Mathf.Abs(delta) < 1e-6f) return;
            SetZoomBias(ZoomBias + delta, in tuning);
        }

        /// <summary>The recentre button: ease the camera behind the player, back to the resting pitch and the authored radius.</summary>
        public void Recenter()
        {
            _recentering = true;
            _idleSeconds = float.MaxValue;
        }

        /// <summary>Place the camera immediately (scene change, context change, first frame). No ease, no input credit.</summary>
        public void SnapTo(float yawDegrees, float pitchDegrees, in CameraOrbitTuning tuning)
        {
            YawDegrees = Wrap180(yawDegrees);
            PitchDegrees = ClampPitch(pitchDegrees, in tuning);
            ZoomBias = 0f;
            _idleSeconds = 0f;
            _recentering = false;
            _seeded = true;
        }

        /// <summary>Folds the standing pitch into a (possibly tighter) tuning without advancing the ease. Called on every mode change.</summary>
        public void ClampTo(in CameraOrbitTuning tuning)
        {
            YawDegrees = Wrap180(YawDegrees);
            PitchDegrees = ClampPitch(PitchDegrees, in tuning);
            if (!tuning.AllowZoom) ZoomBias = 0f;
        }

        // ------------------------------------------------------------------ per-frame advance

        /// <summary>
        /// Advances the idle timer, the lock follow and the recentre ease, in that order of authority.
        /// <para>
        /// A hard lock (LockYawWeight 1) owns both axes outright and keeps following the target while it moves — that is
        /// D-024d, and it is the behaviour cycle 1 filed as missing when it reported "hard lock does nothing visible".
        /// Below that the lock is only an assist: it biases where "behind the player" means, and only once the player
        /// has stopped pushing, so it can never wrestle the stick.
        /// </para>
        /// </summary>
        /// <param name="deltaSeconds">Frame time (scaled: at timeScale 0 the camera stops where it is).</param>
        /// <param name="tuning">The live mode's rules.</param>
        /// <param name="playerFacingYaw">World yaw the player's body is facing — where "behind the player" is.</param>
        /// <param name="hasLock">True when a lock/primary target is registered and its pose is valid.</param>
        /// <param name="lockYaw">Bearing from the player's pivot to the target's lock point, degrees.</param>
        public void Tick(float deltaSeconds, in CameraOrbitTuning tuning, float playerFacingYaw,
                         bool hasLock, float lockYaw)
        {
            if (deltaSeconds > 0f && _idleSeconds < float.MaxValue) _idleSeconds += deltaSeconds;

            // A mode change can tighten the pitch band under a standing pitch: clamp first, always.
            ClampTo(in tuning);

            if (!_seeded)
            {
                YawDegrees = Wrap180(hasLock && tuning.LockYawWeight > 0f ? lockYaw : playerFacingYaw);
                PitchDegrees = ClampPitch(tuning.RestPitchDegrees, in tuning);
                _seeded = true;
                return;
            }

            bool auto = tuning.PlayerControlled && tuning.AutoRecenter && _idleSeconds >= tuning.HoldSeconds;

            if (hasLock && tuning.LockDrivesYaw)
            {
                // The yaw is the lock's, always and immediately. The pitch is the player's until they stop asking.
                float kLock = CameraOrbitSolver.Approach(tuning.LockTrackSeconds, deltaSeconds);
                YawDegrees = CameraOrbitSolver.LerpAngle(YawDegrees, lockYaw, kLock);
                if (_recentering || auto)
                {
                    float kPitch = CameraOrbitSolver.Approach(tuning.RecenterSeconds, deltaSeconds);
                    PitchDegrees = ClampPitch(Mathf.Lerp(PitchDegrees, tuning.RestPitchDegrees, kPitch), in tuning);
                    if (_recentering && Mathf.Abs(PitchDegrees - tuning.RestPitchDegrees) < 0.25f) _recentering = false;
                }
                return;
            }

            if (!_recentering && !auto) return;

            // "Behind the player", biased toward the target by however much authority the mode gives a soft lock.
            float home = playerFacingYaw;
            if (hasLock && tuning.LockYawWeight > 0f)
                home = CameraOrbitSolver.LerpAngle(playerFacingYaw, lockYaw, tuning.LockYawWeight);

            float k = CameraOrbitSolver.Approach(tuning.RecenterSeconds, deltaSeconds);
            YawDegrees = CameraOrbitSolver.LerpAngle(YawDegrees, home, k);
            PitchDegrees = ClampPitch(Mathf.Lerp(PitchDegrees, tuning.RestPitchDegrees, k), in tuning);
            ZoomBias = Mathf.Lerp(ZoomBias, 0f, k);
            if (Mathf.Abs(ZoomBias) < 0.001f) ZoomBias = 0f;

            if (_recentering
                && Mathf.Abs(Wrap180(YawDegrees - home)) < 0.25f
                && Mathf.Abs(PitchDegrees - tuning.RestPitchDegrees) < 0.25f
                && ZoomBias == 0f)
            {
                _recentering = false;
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Camera radius in metres for the current bias: -1 -> min, 0 -> the authored radius, +1 -> max.</summary>
        public float RadiusFor(float radius, float min, float max)
        {
            return RadiusForBias(ZoomBias, radius, min, max);
        }

        public static float RadiusForBias(float bias, float radius, float min, float max)
        {
            if (max < min) { float t = min; min = max; max = t; }
            float d = Mathf.Clamp(radius, min, max);
            float b = Mathf.Clamp(bias, -1f, 1f);
            return b >= 0f ? Mathf.Lerp(d, max, b) : Mathf.Lerp(d, min, -b);
        }

        private void MarkInput()
        {
            _idleSeconds = 0f;
            _recentering = false;
            _seeded = true;
        }

        private static float ClampPitch(float degrees, in CameraOrbitTuning tuning)
        {
            if (float.IsNaN(degrees)) return tuning.RestPitchDegrees;
            return Mathf.Clamp(degrees, tuning.PitchMinDegrees, tuning.PitchMaxDegrees);
        }

        /// <summary>Folds an angle into (-180, 180].</summary>
        public static float Wrap180(float degrees)
        {
            if (float.IsNaN(degrees)) return 0f;
            float d = Mathf.Repeat(degrees + 180f, 360f) - 180f;
            return d <= -180f ? 180f : d;
        }
    }
}
