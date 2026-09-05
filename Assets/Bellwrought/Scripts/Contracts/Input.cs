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

    /// <summary>Implemented by Bellwrought.Camera; consumed by Bosses and projectile casters (A4 CR-8).</summary>
    public interface ICameraFrameQuery
    {
        /// <summary>True when the world point is inside the safe frame with the given normalized margin.</summary>
        bool IsInSafeFrame(Vector3 worldPos, float marginNormalized);
        /// <summary>Ask the camera to reframe toward a cue origin (mirror transit, perimeter fragment) with a lead time.</summary>
        void RequestReframe(string cueId, float leadSeconds);
    }
}
