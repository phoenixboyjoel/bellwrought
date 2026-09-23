// Bellwrought.Player — tick-measured input buffer (SHARED_CONTRACTS §3; A3 §2). Ingests InputIntents once per tick
// from an IInputSource (live or recorded), keeps buffered presses by pressTick, polls held values, and answers the
// state machine's priority query. It never reads the Input System or the camera.
// Chain rule (fix wave 2, critic cycle 1 defect 10): the state machine may register a "hold" per action = the first tick
// the current state can honour it (a combo window that has not opened yet, the dodge-attack window); an entry's buffer
// age then counts from max(observedTick, hold), so a chain press made early in an attack survives until its window opens
// and is consumed there. Holds belong to the state: every state entry rewrites them, so a hold never outlives its state.
//
// Wave H (H1, AUDIT_attack_feel F-8): the hold is no longer only for Light and Heavy. PlayerStateMachine.RefreshHolds now
// registers one for EVERY bufferable action at the first tick the current commitment can honour it, which is what stops a
// Dodge/Guard/Art press made early in an attack from being thrown away in silence (on a Maul heavy that was 55 of the
// move's 89 ticks). The HOLD FLOOR is the bound that keeps this from becoming an unbounded queue of stored intentions:
// only an entry observed at or after the current commitment's first tick may use a hold, so a press that belongs to a
// commitment the player has already left ages normally and expires. DS3 does the same thing - "whenever an input can be
// queued, it is instead executed immediately. If input is too early and can't be queued, then it will have no effect"
// (NimbleSouls author, quoted in Docs/WaveH/RESEARCH_frame_data.md §5.1) - the difference is the size and authoring of
// the accept window, not whether early presses can be discarded at all.
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class InputBuffer : ISimulationStep
    {
        public const int Capacity = 16;
        private const int DrainChunk = 64;

        public struct Entry
        {
            public bool Active;
            public PlayerAction Action;
            public long PressTick;
            public long ObservedTick;
            public Vector3 MoveWorld;
            public Vector3 AimWorld;
        }

        /// <summary>A source that produces nothing (Lab without input, tests that drive presses directly).</summary>
        public sealed class NullInputSource : IInputSource
        {
            public static readonly NullInputSource Instance = new NullInputSource();
            public int Drain(Span<InputIntent> into) => 0;
            public bool IsPlayback => false;
            public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
            {
                moveWorld = Vector3.zero; aimWorld = Vector3.zero; guardHeld = false; heavyHeld = false;
            }
        }

        private const int ActionSlots = 16; // >= the PlayerAction enum length

        private readonly PlayerBaselineDefinition _baseline;
        private readonly Entry[] _entries = new Entry[Capacity];
        private readonly long[] _holdUntil = new long[ActionSlots];
        private IInputSource _source = NullInputSource.Instance;
        private long _now;
        private long _holdFloor = long.MinValue;

        public InputBuffer(PlayerBaselineDefinition baseline)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            _baseline = baseline;
            for (int i = 0; i < ActionSlots; i++) _holdUntil[i] = -1;
        }

        /// <summary>Chain rule: entries for <paramref name="action"/> age from <paramref name="untilTick"/> at the earliest (the tick the current state first honours it).</summary>
        public void SetHold(PlayerAction action, long untilTick)
        {
            int i = (int)action;
            if (i >= 0 && i < ActionSlots) _holdUntil[i] = untilTick;
        }

        /// <summary>Every state entry clears the holds before setting its own; a hold never outlives the state that set it.</summary>
        public void ClearHolds()
        {
            for (int i = 0; i < ActionSlots; i++) _holdUntil[i] = -1;
            _holdFloor = long.MinValue;
        }

        /// <summary>
        /// Wave H (H1): the first tick of the commitment the holds belong to. An entry observed BEFORE this tick was
        /// pressed against a commitment the player has already left, so it ages from its own press and expires on the
        /// ordinary buffer; only entries observed at or after it may ride a hold. Without this a press could be carried
        /// from one attack into the next indefinitely, which is the "queue of stored intentions" the spec forbids.
        /// </summary>
        public void SetHoldFloor(long tick)
        {
            _holdFloor = tick;
        }

        public long HoldFloor => _holdFloor;

        public long HoldUntil(PlayerAction action)
        {
            int i = (int)action;
            return i >= 0 && i < ActionSlots ? _holdUntil[i] : -1;
        }

        public IInputSource Source
        {
            get { return _source; }
            set { _source = value ?? NullInputSource.Instance; }
        }

        /// <summary>Recorder hook (.bwrec): every ingested intent, in order, with converted ticks (A3 §2.8).</summary>
        public Action<InputIntent> IngestSink;

        // held values polled once per tick
        public Vector3 MoveWorld { get; private set; }
        /// <summary>
        /// D-024c: the held aim channel is dead. There is no continuous aim device left to poll - <c>PollHeld</c> reports
        /// zero for it - so this never updates from live input and nothing in Bellwrought.Player reads it. Facing, attack
        /// correction, soft-lock, hard-lock picking, the dodge fallback and both weapon arts all come from MoveWorld
        /// (already camera-relative) or from the lock. The one surviving direction is the target-switch gesture, and that
        /// arrives per-intent, not held: see <see cref="TargetSwitchDirection"/>.
        /// </summary>
        public Vector3 AimWorld { get; private set; }
        public bool GuardHeld { get; private set; }
        public bool HeavyHeld { get; private set; }
        /// <summary>True when an aim vector was ever supplied (mouse/stick); false means "keep facing".</summary>
        public bool HasAim { get; private set; }

        // immediate (unbuffered) actions for the current tick
        public bool HardLockPressed { get; private set; }
        public bool TargetSwitchPressed { get; private set; }
        /// <summary>
        /// D-024c: the direction of the target-switch gesture itself - the wheel's +/- camera-right, or the right-stick
        /// flick's own heading - carried on the TargetSwitch intent and on no other. It is planar and normalised, and it
        /// is zero when the switch carried no direction (a scripted press, a keyboard binding). It must NOT be confused
        /// with where the player is walking: a flick to the right means "the target to my right", whatever my feet are
        /// doing. Lives for exactly the tick <see cref="TargetSwitchPressed"/> is true.
        /// </summary>
        public Vector3 TargetSwitchDirection { get; private set; }
        public bool InteractPressed { get; private set; }
        // There is deliberately no PausePressed. Pause cannot be read from the tick buffer: at Time.timeScale 0 no tick
        // runs, so a tick-read flag could set pause and could never clear it (Docs/WaveD/PLAYABLE_SPEC.md D-2). Pause is
        // raised off-tick — InputSystemSource.PauseToggled / InputRig.PauseToggled, and the Gameplay/Pause action's own
        // performed callback, which is what Bellwrought.Menus subscribes to. A PlayerAction.Pause intent arriving from a
        // recorded .bwrec is swallowed in Ingest so playback cannot resurrect the tick path.
        public long LastGuardReleaseTick { get; private set; } = -1;

        public long Now => _now;

        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Capacity; i++) if (_entries[i].Active) n++;
                return n;
            }
        }

        /// <summary>Driver phase InputIngest.</summary>
        public void Tick(long tick)
        {
            _now = tick;
            HardLockPressed = false; TargetSwitchPressed = false; InteractPressed = false;
            TargetSwitchDirection = Vector3.zero;
            Span<InputIntent> chunk = stackalloc InputIntent[DrainChunk];
            int guard = 0;
            while (guard++ < 8)
            {
                int n = _source.Drain(chunk);
                for (int i = 0; i < n; i++) Ingest(in chunk[i], tick);
                if (n < DrainChunk) break;
            }
            Vector3 move, aim; bool guardHeld, heavyHeld;
            _source.PollHeld(out move, out aim, out guardHeld, out heavyHeld);
            move.y = 0f; aim.y = 0f;
            if (move.sqrMagnitude > 1f) move.Normalize();
            MoveWorld = move.magnitude < _baseline.MoveDeadZone ? Vector3.zero : move;
            if (aim.sqrMagnitude > 1e-6f) { AimWorld = aim.normalized; HasAim = true; }
            if (GuardHeld && !guardHeld) LastGuardReleaseTick = tick;
            GuardHeld = guardHeld;
            HeavyHeld = heavyHeld;
            Expire(tick);
        }

        /// <summary>Tests and scripted scenarios: inject one intent directly (same path as the source drain).</summary>
        public void Ingest(in InputIntent intent, long tick)
        {
            Action<InputIntent> sink = IngestSink;
            if (sink != null) sink(intent);
            if (intent.Phase == InputPhase.Released)
            {
                if (intent.Action == PlayerAction.Guard) { GuardHeld = false; LastGuardReleaseTick = tick; }
                else if (intent.Action == PlayerAction.Heavy) HeavyHeld = false;
                return;
            }
            if (intent.Phase == InputPhase.Held)
            {
                if (intent.Action == PlayerAction.Guard) GuardHeld = intent.GuardHeld;
                else if (intent.Action == PlayerAction.Heavy) HeavyHeld = intent.HeavyHeld;
                return;
            }
            switch (intent.Action)
            {
                case PlayerAction.HardLock: HardLockPressed = true; return;
                case PlayerAction.TargetSwitch:
                {
                    TargetSwitchPressed = true;
                    // E2 delivers the gesture's own heading on this intent and on no other (IntentQueue: the wheel's
                    // +/- camera-right, or the flick's heading). Rename-safe: this is the only read of it in Player.
                    Vector3 direction = intent.AimWorld;
                    direction.y = 0f;
                    TargetSwitchDirection = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.zero;
                    return;
                }
                case PlayerAction.Interact: InteractPressed = true; return;
                case PlayerAction.Pause: return; // off-tick only; see the note on the immediate-action block above
            }
            if (intent.Action == PlayerAction.Guard) GuardHeld = true;
            if (intent.Action == PlayerAction.Heavy) HeavyHeld = true;
            if (_baseline.BufferTicks(intent.Action) <= 0) return;
            long press = intent.PressTick > tick ? tick : intent.PressTick;
            Add(intent.Action, press, tick, intent.MoveWorld, intent.AimWorld);
        }

        private void Add(PlayerAction action, long pressTick, long observed, Vector3 move, Vector3 aim)
        {
            // one live entry per action: a repeated press refreshes the timestamp (the newest press is the intent)
            for (int i = 0; i < Capacity; i++)
            {
                if (_entries[i].Active && _entries[i].Action == action)
                {
                    _entries[i].PressTick = pressTick; _entries[i].ObservedTick = observed; _entries[i].MoveWorld = move; _entries[i].AimWorld = aim;
                    return;
                }
            }
            for (int i = 0; i < Capacity; i++)
            {
                if (_entries[i].Active) continue;
                _entries[i].Active = true; _entries[i].Action = action; _entries[i].PressTick = pressTick; _entries[i].ObservedTick = observed;
                _entries[i].MoveWorld = move; _entries[i].AimWorld = aim;
                return;
            }
        }

        private void Expire(long tick)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (!_entries[i].Active) continue;
                // Age counts from the observed tick (when the game saw the press); PressTick is the input timestamp used by
                // the perfect-guard late grace (A3 section 2.7) and must not shorten the buffer window of a late-delivered press.
                // Chain rule: a hold registered by the state machine moves the origin to the tick the state first honours the action.
                long origin = _entries[i].ObservedTick;
                int slot = (int)_entries[i].Action;
                if (slot >= 0 && slot < ActionSlots && _holdUntil[slot] > origin && origin >= _holdFloor) origin = _holdUntil[slot];
                if (tick - origin >= _baseline.BufferTicks(_entries[i].Action)) _entries[i].Active = false;
            }
        }

        public bool Has(PlayerAction action)
        {
            for (int i = 0; i < Capacity; i++) if (_entries[i].Active && _entries[i].Action == action) return true;
            return false;
        }

        public bool TryPeek(PlayerAction action, out Entry entry)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_entries[i].Active && _entries[i].Action == action) { entry = _entries[i]; return true; }
            }
            entry = default;
            return false;
        }

        public void Consume(PlayerAction action)
        {
            for (int i = 0; i < Capacity; i++) if (_entries[i].Active && _entries[i].Action == action) _entries[i].Active = false;
        }

        /// <summary>Drops every buffered press (Hurt/Grabbed/GuardBreak/Death/Victory entry, ControlLock entry and exit, pause resume).</summary>
        public void ClearBuffered()
        {
            for (int i = 0; i < Capacity; i++) _entries[i].Active = false;
        }

        /// <summary>
        /// Highest-priority buffered action admitted by <paramref name="allowed"/> (SHARED_CONTRACTS §3):
        /// Dodge &gt; Guard &gt; WeaponArt &gt; Utility &gt; Heavy &gt; Light &gt; Phial. False when nothing qualifies.
        /// </summary>
        public bool TryBest(CancelMask allowed, out PlayerAction action, out Entry entry)
        {
            if ((allowed & CancelMask.Dodge) != 0 && TryPeek(PlayerAction.Dodge, out entry)) { action = PlayerAction.Dodge; return true; }
            if ((allowed & CancelMask.Guard) != 0 && TryPeek(PlayerAction.Guard, out entry)) { action = PlayerAction.Guard; return true; }
            if ((allowed & CancelMask.Art) != 0 && TryPeek(PlayerAction.WeaponArt, out entry)) { action = PlayerAction.WeaponArt; return true; }
            if ((allowed & CancelMask.Utility) != 0 && TryPeek(PlayerAction.Utility, out entry)) { action = PlayerAction.Utility; return true; }
            if ((allowed & CancelMask.Heavy) != 0 && TryPeek(PlayerAction.Heavy, out entry)) { action = PlayerAction.Heavy; return true; }
            if ((allowed & CancelMask.Light) != 0 && TryPeek(PlayerAction.Light, out entry)) { action = PlayerAction.Light; return true; }
            if ((allowed & CancelMask.Phial) != 0 && TryPeek(PlayerAction.Phial, out entry)) { action = PlayerAction.Phial; return true; }
            action = PlayerAction.Light;
            entry = default;
            return false;
        }

        public static CancelMask MaskOf(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Dodge: return CancelMask.Dodge;
                case PlayerAction.Guard: return CancelMask.Guard;
                case PlayerAction.Light: return CancelMask.Light;
                case PlayerAction.Heavy: return CancelMask.Heavy;
                case PlayerAction.Utility: return CancelMask.Utility;
                case PlayerAction.WeaponArt: return CancelMask.Art;
                case PlayerAction.Phial: return CancelMask.Phial;
                default: return CancelMask.None;
            }
        }
    }
}
