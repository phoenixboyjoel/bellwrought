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
        /// <summary>Continuous values polled once per tick (a held button that produced no event still counts).</summary>
        void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld);
    }

    /// <summary>Implemented by Bellwrought.Camera; consumed only by Bellwrought.Input (A3 request 5).</summary>
    public interface ICameraFrame
    {
        /// <summary>Fixed per arena; movement input is rotated by this yaw into world space.</summary>
        float PlanarYawDegrees { get; }
        bool TryProjectCursorToFloor(Vector2 screen, float floorY, out Vector3 world);
    }

    /// <summary>
    /// Implemented by Bellwrought.Camera (D4); driven only by Bellwrought.Input (D5). The surface is fixed by
    /// Docs/WaveD/PLAYABLE_SPEC.md §3 so the two lanes cannot disagree. Every call is presentation: the camera never
    /// writes facing, lock state or player state (SHARED_CONTRACTS §7), and Input never reads back from it.
    /// Called from the rendered frame, not from a tick.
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
        /// the absolute offset because it auto-recentres in combat (O-D1) and clamps the bound that keeps the boss inside
        /// the brain's safe frame (R-033) — a rig holding its own absolute would push the stale value back and defeat both.
        /// <paramref name="look"/>.x is the yaw direction in [-1, 1] (.y is unused: §11.1 forbids user vertical orbit).
        /// <paramref name="fromMouse"/> true means an unscaled mouse delta; false means a rate to multiply by
        /// <paramref name="deltaSeconds"/>. A zero <paramref name="look"/> must not count as input, so the idle timer runs.
        /// </summary>
        void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds);
        /// <summary>
        /// The zoom path the input lane drives. <paramref name="axis"/> is positive for "closer". <paramref name="fromMouse"/>
        /// true means an already-frame-scaled wheel notch count (an impulse, not multiplied by time); false means a held
        /// axis in [-1, 1] to multiply by <paramref name="deltaSeconds"/>. Same ownership rule as <see cref="OrbitFromInput"/>.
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
