// Bellwrought.Input — callback samples in, tick-stamped InputIntents out (SHARED_CONTRACTS §3, A3 §2.1–2.2, D-007).
// Callbacks only enqueue (authority table §1: "callbacks enqueue only"). Conversion to combat ticks happens when the
// Player's InputBuffer drains the source during the InputIngest phase, using ICombatClock.InputTimestampToTick.
using System;
using UnityEngine;

namespace Bellwrought.Input
{
    /// <summary>One Input System callback, stored with its real timestamp (InputAction.CallbackContext.time).</summary>
    public readonly struct InputSample
    {
        public readonly PlayerAction Action;
        public readonly InputPhase Phase;
        /// <summary>Real time of the event (realtimeSinceStartup base), never combat time.</summary>
        public readonly double RealTime;
        /// <summary>World-space hint captured with the sample (target-switch direction); zero for most actions.</summary>
        public readonly Vector3 AimHint;

        public InputSample(PlayerAction action, InputPhase phase, double realTime, Vector3 aimHint)
        {
            Action = action; Phase = phase; RealTime = realTime; AimHint = aimHint;
        }
    }

    /// <summary>Continuous values polled once per tick (A3 §2.1: a held button that produced no event still counts).</summary>
    public readonly struct HeldState
    {
        public readonly Vector3 MoveWorld;
        /// <summary>Always zero from live input since D-024c; only a target-switch sample carries a direction (see <see cref="InputIntent.AimWorld"/>).</summary>
        public readonly Vector3 AimWorld;
        public readonly bool GuardHeld;
        public readonly bool HeavyHeld;

        public HeldState(Vector3 moveWorld, Vector3 aimWorld, bool guardHeld, bool heavyHeld)
        {
            MoveWorld = moveWorld; AimWorld = aimWorld; GuardHeld = guardHeld; HeavyHeld = heavyHeld;
        }

        /// <summary>
        /// Nothing held. The aim vector is ZERO, not <c>Vector3.forward</c>: with free aim retired there is no polled
        /// aim at all, and a default of world +Z would be a direction nobody asked for that
        /// <c>InputBuffer.HasAim</c> would report as real.
        /// </summary>
        public static readonly HeldState None = new HeldState(Vector3.zero, Vector3.zero, false, false);
    }

    /// <summary>
    /// Fixed-capacity FIFO of samples (default 64, A3 §2.1). When full the oldest sample is dropped and counted: the most
    /// recent press is the one the player is waiting on. No allocation after construction.
    /// </summary>
    public sealed class IntentQueue
    {
        public const int DefaultCapacity = 64;

        private readonly InputSample[] _ring;
        private int _head;
        private int _count;

        public IntentQueue() : this(DefaultCapacity) { }

        public IntentQueue(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            _ring = new InputSample[capacity];
        }

        public int Capacity => _ring.Length;
        public int Pending => _count;
        /// <summary>Samples discarded because the ring was full (should stay 0 in play).</summary>
        public long Dropped { get; private set; }
        /// <summary>Samples ever enqueued.</summary>
        public long Enqueued { get; private set; }

        public void Enqueue(PlayerAction action, InputPhase phase, double realTime, Vector3 aimHint)
        {
            Enqueue(new InputSample(action, phase, realTime, aimHint));
        }

        public void Enqueue(in InputSample sample)
        {
            Enqueued++;
            if (_count == _ring.Length)
            {
                _head = (_head + 1) % _ring.Length; // drop oldest
                _count--;
                Dropped++;
            }
            int tail = (_head + _count) % _ring.Length;
            _ring[tail] = sample;
            _count++;
        }

        public bool Peek(int index, out InputSample sample)
        {
            if (index < 0 || index >= _count) { sample = default; return false; }
            sample = _ring[(_head + index) % _ring.Length];
            return true;
        }

        public void Clear()
        {
            _head = 0;
            _count = 0;
        }

        /// <summary>
        /// Converts and removes up to <c>into.Length</c> samples in arrival order. <c>PressTick</c> comes from the clock's
        /// frame snapshot (A3 §2.2: lag clamped to 0.050 s, stamped at the frozen tick during hit-stop); <c>ObservedTick</c>
        /// is the tick being ingested. World vectors and held flags are the per-tick polled values.
        /// </summary>
        public int Drain(ICombatClock clock, Span<InputIntent> into, in HeldState held, bool isPlayback)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            int n = 0;
            long observed = clock.Tick;
            while (n < into.Length && _count > 0)
            {
                InputSample s = _ring[_head];
                _head = (_head + 1) % _ring.Length;
                _count--;
                float subTick;
                long pressTick = clock.InputTimestampToTick(s.RealTime, out subTick);
                Vector3 aim = s.Action == PlayerAction.TargetSwitch && s.AimHint.sqrMagnitude > 0f ? s.AimHint : held.AimWorld;
                into[n++] = new InputIntent(s.Action, s.Phase, pressTick, observed, held.MoveWorld, aim, held.GuardHeld, held.HeavyHeld, isPlayback);
            }
            return n;
        }
    }
}
