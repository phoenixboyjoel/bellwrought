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
//
// WAVE G (G1) — THE AUTO-RECENTRE HOME IS NO LONGER A FUNCTION OF THE CAMERA'S OWN YAW. This is the fix for the defect
// Joel felt as "the camera still feels off", and it was a closed positive-feedback loop, not a tuning problem:
//
//     movement world direction = rotate(camera planar yaw) x stick        (StickResponse.ToWorld)
//     unlocked facing target   = that world direction                     (PlayerStateMachine.FacingTargetYaw)
//     auto-recentre home       = the player's facing                      (this file, before Wave G)
//
// so home = yaw + theta for a stick held theta off camera-forward, the error never decayed, and the camera turned at
// theta / recenterSeconds FOREVER: 50 deg/s on a 30-degree diagonal, 150 deg/s on a pure strafe, 1183 degrees after
// eight seconds. Soft lock only damped it — a home of Lerp(facing, bearing, 0.35) has equilibrium bearing + 1.857 theta,
// so a held 45-degree diagonal parked the camera 83.6 degrees off the boss, outside the +/-44.6-degree horizontal
// half-FOV. The boss left the frame and stayed out.
//
// The rule that replaces it: THE YAW ONLY EVER EASES TOWARD A HOME THE CAMERA DOES NOT DRIVE.
//   * idle, unlocked, no target       -> the yaw does not move at all. DS3 has no idle auto-recentre; it leaves the
//                                        camera where you put it. Drift is exactly zero, by construction.
//   * idle, with a soft-lock target   -> the home is the BEARING TO THE TARGET, which is a world fact. Soft lock stops
//                                        meaning "35% of the way toward the boss" (an equilibrium off the boss) and
//                                        starts meaning "return to the boss, at 35% of the recentre rate".
//   * the recentre BUTTON             -> latches its home on the first frame of the ease and drives to that CONSTANT.
//                                        An un-latched explicit recentre had the same runaway: pressed while strafing
//                                        it chased a home that moved with it and never terminated.
//   * pitch                           -> unchanged. Its home is the mode's resting pitch, a constant, so it was never
//                                        part of the loop and still eases back after the hold.
//
// The other Wave G change here is a SLEW LIMIT on the hard-lock follow (defect 5). A 0.12 s time constant turns a
// 180-degree acquisition into 23.3 degrees on the first frame — 1400 deg/s — and because ICameraFrame publishes the
// RENDERED yaw, that frame rotates the player's movement stick with it.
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
        /// D-024d, restated by Wave G. How strongly a live lock target owns the camera yaw: 0 = not at all (free
        /// camera), 1 = the camera yaw IS the bearing to the target and player yaw input is ignored (hard lock).
        /// <para>
        /// BETWEEN THE TWO IT IS A RATE, NOT A BLEND. Before Wave G it mixed two HOMES — Lerp(playerFacing, bearing,
        /// weight) — and because the player's facing is itself a function of the camera yaw, that mix had an
        /// equilibrium 1.857 theta off the boss for a stick held theta off camera-forward. It now scales how FAST the
        /// idle camera returns to the bearing (effective time constant = recenterSeconds / weight), so the resting
        /// place is the bearing itself at every weight and the only thing the weight buys is gentleness.
        /// </para>
        /// </summary>
        public readonly float LockYawWeight;
        /// <summary>Time constant with which the camera follows a moving lock target, seconds.</summary>
        public readonly float LockTrackSeconds;
        /// <summary>
        /// Wave G. Ceiling on how fast a hard lock may turn the camera, degrees per second. 0 = no ceiling (the old
        /// behaviour). The exponential follow alone gives 1400 deg/s on a 180-degree acquisition, and the movement
        /// stick is rotated by the rendered yaw, so an uncapped acquisition redirects the player mid-frame.
        /// </summary>
        public readonly float MaxLockTurnDegreesPerSecond;

        public CameraOrbitTuning(float pitchMin, float pitchMax, float restPitch, bool playerControlled, bool allowZoom,
                                 float holdSeconds, float recenterSeconds, bool autoRecenter,
                                 float lockYawWeight, float lockTrackSeconds, float maxLockTurnDegreesPerSecond)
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
            MaxLockTurnDegreesPerSecond = Mathf.Max(0f, maxLockTurnDegreesPerSecond);
        }

        /// <summary>A mode that gives the player no camera control at all (intro, transition, stagger, death, victory).</summary>
        public static CameraOrbitTuning Locked =>
            new CameraOrbitTuning(-10f, 35f, 12f, false, false, 0f, 0.5f, true, 0f, 0.35f, 540f);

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
        /// <summary>Wave G: the home the RECENTRE BUTTON drives to, latched on the first frame of the ease so it cannot move with the camera.</summary>
        private float _recenterHome;
        private bool _recenterHomeLatched;
        private float _recenterElapsed;

        /// <summary>
        /// A button recentre gives up after this long. It should never bind: the worst real case is a 180-degree turn
        /// at a 0.6 s time constant, which reaches the 0.25-degree settle threshold in 0.6·ln(180/0.25) = 3.95 s. It
        /// exists so the ease can never hang, whatever a future tuning does to recenterSeconds.
        /// </summary>
        public const float RecenterTimeoutSeconds = 6f;

        /// <summary>True while the camera is easing back behind the player (auto or after <see cref="Recenter"/>).</summary>
        public bool IsRecentering => _recentering;
        /// <summary>The latched home of a button recentre in flight; meaningless when <see cref="IsRecentering"/> is false.</summary>
        public float RecenterHomeDegrees => _recenterHome;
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

        /// <summary>
        /// Moves the yaw WITHOUT crediting the player with an input. Wave G; the reframe pull is the only caller.
        /// <para>
        /// <see cref="SetYaw"/> calls <see cref="MarkInput"/>, which zeroes the idle timer and clears the recentre
        /// flag. A system that nudges the camera through the player's own setter therefore re-arms every idle gate it
        /// just passed — measured on <c>CameraModeService.ApplyReframePull</c> as one 3.64% pull every 0.267 s, so a
        /// cue lasting about a second closed 6% of its angle instead of 63%, and the pull ALSO suppressed
        /// auto-recentre for its whole duration. A nudge is not an input and must not look like one.
        /// </para>
        /// </summary>
        public void NudgeYaw(float degrees, in CameraOrbitTuning tuning)
        {
            if (!tuning.PlayerControlled || tuning.LockDrivesYaw) return;
            YawDegrees = Wrap180(degrees);
            _seeded = true;
        }

        /// <summary>
        /// The recentre button: ease the camera behind the player, back to the resting pitch and the authored radius.
        /// <para>
        /// The home is LATCHED on the first tick of the ease (Wave G). It used to be re-read every frame from the
        /// player's facing, and the player's unlocked facing is the camera's own yaw plus the stick angle, so pressing
        /// recentre while holding a strafe chased a home that ran away at 150 deg/s and the ease never terminated.
        /// </para>
        /// </summary>
        public void Recenter()
        {
            _recentering = true;
            _recenterHomeLatched = false;
            _recenterElapsed = 0f;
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
            _recenterHomeLatched = false;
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
        /// Below that the lock is only an assist: it decides how FAST the idle camera returns to the bearing, and only
        /// once the player has stopped pushing, so it can never wrestle the stick.
        /// </para>
        /// <para>
        /// WAVE G. <paramref name="playerFacingYaw"/> is still taken, but it is no longer a home the yaw eases toward
        /// every frame — see the file header. It seeds the camera on arrival (a one-shot placement, not a loop) and it
        /// is what the recentre BUTTON latches when there is no target to latch instead. Nothing else reads it, which
        /// is the whole of the fix: the only per-frame yaw homes left are the bearing to a target and a latched
        /// constant, and neither is a function of the camera's own yaw.
        /// </para>
        /// </summary>
        /// <param name="deltaSeconds">Frame time (scaled: at timeScale 0 the camera stops where it is).</param>
        /// <param name="tuning">The live mode's rules.</param>
        /// <param name="playerFacingYaw">World yaw the player's body is facing. Seeds arrival and latches a button recentre; never an ongoing home.</param>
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
            bool easeRest = _recentering || auto;

            if (hasLock && tuning.LockDrivesYaw)
            {
                // The yaw is the lock's, always — but bounded, so an acquisition is a turn and not a cut (defect 5).
                float kLock = CameraOrbitSolver.Approach(tuning.LockTrackSeconds, deltaSeconds);
                float step = Wrap180(CameraOrbitSolver.LerpAngle(YawDegrees, lockYaw, kLock) - YawDegrees);
                step = LimitTurn(step, tuning.MaxLockTurnDegreesPerSecond, deltaSeconds);
                YawDegrees = Wrap180(YawDegrees + step);
                if (easeRest) EaseRestPitchAndZoom(in tuning, deltaSeconds);
                FinishRecentreIfSettled(in tuning, false, deltaSeconds);
                return;
            }

            // ---- the yaw, and the one rule that governs it: ease only toward a home the CAMERA DOES NOT DRIVE.
            bool hasHome = false;
            float home = YawDegrees;
            float yawTau = tuning.RecenterSeconds;

            if (_recentering)
            {
                // The button. Latch once, then drive to that constant.
                if (!_recenterHomeLatched)
                {
                    _recenterHome = Wrap180(hasLock && tuning.LockYawWeight > 0f ? lockYaw : playerFacingYaw);
                    _recenterHomeLatched = true;
                }
                home = _recenterHome;
                hasHome = true;
            }
            else if (auto && hasLock && tuning.LockYawWeight > 0f)
            {
                // Soft lock, idle. The home is the BEARING — a world fact — and the weight is the rate, not a blend.
                home = lockYaw;
                yawTau = tuning.RecenterSeconds / Mathf.Max(1e-3f, tuning.LockYawWeight);
                hasHome = true;
            }
            // else: unlocked and idle. There is no camera-independent home for the yaw, so the yaw does not move.
            // That is DS3's behaviour and it is why a held strafe now drifts the camera exactly zero degrees.

            if (hasHome)
                YawDegrees = CameraOrbitSolver.LerpAngle(YawDegrees, home, CameraOrbitSolver.Approach(yawTau, deltaSeconds));

            if (easeRest) EaseRestPitchAndZoom(in tuning, deltaSeconds);
            FinishRecentreIfSettled(in tuning, hasHome, deltaSeconds);
        }

        /// <summary>Pitch and dolly ease back to their mode constants. Neither home is a function of the camera, so neither was ever part of the loop.</summary>
        private void EaseRestPitchAndZoom(in CameraOrbitTuning tuning, float deltaSeconds)
        {
            float k = CameraOrbitSolver.Approach(tuning.RecenterSeconds, deltaSeconds);
            PitchDegrees = ClampPitch(Mathf.Lerp(PitchDegrees, tuning.RestPitchDegrees, k), in tuning);
            ZoomBias = Mathf.Lerp(ZoomBias, 0f, k);
            if (Mathf.Abs(ZoomBias) < 0.001f) ZoomBias = 0f;
        }

        private void FinishRecentreIfSettled(in CameraOrbitTuning tuning, bool hadYawHome, float deltaSeconds)
        {
            if (!_recentering) return;
            _recenterElapsed += Mathf.Max(0f, deltaSeconds);
            bool yawDone = !hadYawHome || Mathf.Abs(Wrap180(YawDegrees - _recenterHome)) < 0.25f;
            bool pitchDone = Mathf.Abs(PitchDegrees - tuning.RestPitchDegrees) < 0.25f;
            if ((yawDone && pitchDone && ZoomBias == 0f) || _recenterElapsed >= RecenterTimeoutSeconds)
            {
                _recentering = false;
                _recenterHomeLatched = false;
            }
        }

        /// <summary>Clamps one frame's yaw step to a maximum turn rate. A ceiling of 0 means "no ceiling".</summary>
        public static float LimitTurn(float stepDegrees, float maxDegreesPerSecond, float deltaSeconds)
        {
            if (maxDegreesPerSecond <= 0f || deltaSeconds <= 0f) return stepDegrees;
            float limit = maxDegreesPerSecond * deltaSeconds;
            return Mathf.Clamp(stepDegrees, -limit, limit);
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
            _recenterHomeLatched = false;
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
