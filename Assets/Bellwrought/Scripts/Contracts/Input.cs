// Bellwrought.Contracts — input intents and the camera boundary. Root-owned.
using System;
using UnityEngine;

namespace Bellwrought
{
    /// <summary>
    /// One captured input, already converted to world space and combat ticks by Bellwrought.Input
    /// (A3 §2.2). Live and recorded sources produce identical intents; the simulation never sees
    /// screen space, the camera, or real time.
    /// </summary>
    public readonly struct InputIntent
    {
        public readonly PlayerAction Action;
        public readonly InputPhase Phase;
        /// <summary>Combat tick the press was perceived at (from the Input System timestamp).</summary>
        public readonly long PressTick;
        /// <summary>Combat tick the intent was ingested at (≥ PressTick).</summary>
        public readonly long ObservedTick;
        public readonly Vector3 MoveWorld;
        /// <summary>
        /// <b>The target-switch direction, and nothing else. Zero on every other intent.</b>
        /// <para>
        /// D-024c retired free aim: Wave E's camera is the aiming device, as in Dark Souls 3, so there is no cursor aim
        /// and no aim stick, and the live input source never fills this in except for
        /// <see cref="PlayerAction.TargetSwitch"/> — where it is the wheel's ±camera-right, or the right-stick flick's
        /// own direction (SHARED_CONTRACTS §3). Everything that used to read an aim vector reads
        /// <see cref="MoveWorld"/> now: unlocked facing follows movement, locked facing follows the target.
        /// </para>
        /// <para>
        /// The name is wrong for what it carries. Renaming it to <c>SwitchDirectionWorld</c> is requested as a
        /// shared-contract change; it is deliberately NOT done here, because the rename touches Player and Capture files
        /// other lanes are editing in this same wave, and a rename is the one change that cannot be half-applied.
        /// </para>
        /// </summary>
        public readonly Vector3 AimWorld;
        public readonly bool GuardHeld;
        public readonly bool HeavyHeld;
        public readonly bool IsRecordedPlayback;

        public InputIntent(PlayerAction action, InputPhase phase, long pressTick, long observedTick,
            Vector3 moveWorld, Vector3 aimWorld, bool guardHeld, bool heavyHeld, bool isRecordedPlayback)
        {
            Action = action; Phase = phase; PressTick = pressTick; ObservedTick = observedTick;
            MoveWorld = moveWorld; AimWorld = aimWorld; GuardHeld = guardHeld; HeavyHeld = heavyHeld;
            IsRecordedPlayback = isRecordedPlayback;
        }
    }

    /// <summary>Drained once per tick by InputBuffer. Implemented by InputSystemSource (live) and RecordedInputSource (.bwrec).</summary>
    public interface IInputSource
    {
        int Drain(Span<InputIntent> into);
        bool IsPlayback { get; }
        /// <summary>
        /// Continuous values polled once per tick (a held button that produced no event still counts).
        /// <paramref name="aimWorld"/> is <b>always zero from live input</b> since D-024c (see
        /// <see cref="InputIntent.AimWorld"/>): there is no continuous aim device left to poll. The parameter survives
        /// only until the rename lands, because removing it would edit four lanes' files at once.
        /// </summary>
        void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld);
    }

    /// <summary>
    /// Implemented by Bellwrought.Camera; consumed only by Bellwrought.Input (A3 request 5).
    /// <para>
    /// <c>TryProjectCursorToFloor</c> was removed here by D-024c. It was the cursor-aim source, and it fails silently
    /// at a Dark Souls 3 pitch: the ray through the upper half of the screen never meets the floor, the call returns
    /// false, and the caller keeps the previous aim — aim freezes instead of erroring. The math itself survives in
    /// <c>Bellwrought.Camera.CameraFrameMath</c> for anything that legitimately wants a ground pick (a mouse-driven
    /// menu, an editor tool); it is no longer part of the input boundary, so no input path can quietly grow a cursor
    /// aim again.
    /// </para>
    /// </summary>
    public interface ICameraFrame
    {
        /// <summary>
        /// The live camera's floor-projected yaw, degrees. Movement input is rotated by this into world space, so it must
        /// be the REAL rendered pose (not an authored constant) or camera-relative movement lies at any orbit angle.
        /// </summary>
        float PlanarYawDegrees { get; }
    }

    /// <summary>
    /// Implemented by Bellwrought.Camera (E1); driven only by Bellwrought.Input (E2). The surface is fixed here so the
    /// two lanes cannot disagree. Every call is presentation: the camera never writes facing, lock state or player state
    /// (SHARED_CONTRACTS §7), and Input never reads back from it. Called from the rendered frame, not from a tick.
    /// </summary>
    public interface ICameraControl
    {
        /// <summary>
        /// Absolute yaw offset from the authored arena angle, degrees; the camera clamps it to the live mode's rotation
        /// allowance. This is the scripting and test surface. The input lane does <b>not</b> use it: it bypasses
        /// mouseSensitivity, controllerSensitivityX/Y and invertX/Y, which only the FromInput pair applies.
        /// </summary>
        void SetOrbit(float yawOffsetDegrees);
        /// <summary>Absolute dolly bias in [-1, 1]: -1 the mode's near zoom limit, 0 the authored distance, +1 the far limit. Modes that forbid zoom ignore it. Same caveat as <see cref="SetOrbit"/>.</summary>
        void SetZoomBias(float bias);
        /// <summary>Ease the yaw offset and the dolly bias back to the authored framing (the CameraRecenter button).</summary>
        void Recenter();
        /// <summary>
        /// The orbit path the input lane drives, every rendered frame. Input is a rate, never a position: the camera owns
        /// the absolute offset because it auto-recentres (O-D1) and clamps the bounds the mode allows — a rig holding its
        /// own absolute would push the stale value back and defeat both.
        /// <para>
        /// <b>D-024 made this two axes.</b> <paramref name="look"/>.x is yaw (positive = orbit right) and
        /// <paramref name="look"/>.y is <b>pitch, positive = look up</b>. The Wave D rule that discarded .y ("spec §11.1
        /// forbids user-controlled vertical orbit") is superseded: a Dark Souls 3 camera is 2-DOF with a clamped pitch,
        /// and the camera owns that clamp.
        /// </para>
        /// <para>
        /// <paramref name="fromMouse"/> true means a raw mouse delta in pixels — an impulse, already frame-scaled, which
        /// the camera must NOT multiply by <paramref name="deltaSeconds"/>; false means a stick rate in [-1, 1] which it
        /// must. Both arrive un-inverted and un-scaled: <c>SettingsData.camera.mouseSensitivity</c>,
        /// <c>controllerSensitivityX/Y</c>, <c>invertX</c> and <c>invertY</c> are applied HERE and nowhere else. The
        /// input lane applying them too would cancel the inversion out.
        /// </para>
        /// <para>
        /// Both may arrive in the same frame (a player on mouse with a pad plugged in); the camera adds them. A zero
        /// <paramref name="look"/> is not sent at all, so the camera's idle timer can reach its auto-recenter hold.
        /// </para>
        /// </summary>
        void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds);
        /// <summary>
        /// The zoom path the input lane drives. <paramref name="axis"/> is positive for "closer" and is a held axis in
        /// [-1, 1] to multiply by <paramref name="deltaSeconds"/> when <paramref name="fromMouse"/> is false. Since
        /// D-024 the input lane never passes <paramref name="fromMouse"/> true: the wheel belongs to TargetSwitch and the
        /// only zoom control left is the '-' / '=' key axis, which is a rate. The parameter stays for scripted callers.
        /// Same ownership rule as <see cref="OrbitFromInput"/>.
        /// </summary>
        void ZoomFromInput(float axis, bool fromMouse, float deltaSeconds);
    }

    /// <summary>Implemented by Bellwrought.Camera; consumed by Bosses and projectile casters (A4 CR-8).</summary>
    public interface ICameraFrameQuery
    {
        /// <summary>True when the world point is inside the safe frame with the given normalized margin.</summary>
        bool IsInSafeFrame(Vector3 worldPos, float marginNormalized);
        /// <summary>Ask the camera to reframe toward a cue origin (mirror transit, perimeter fragment) with a lead time.</summary>
        void RequestReframe(string cueId, float leadSeconds);
    }
}
