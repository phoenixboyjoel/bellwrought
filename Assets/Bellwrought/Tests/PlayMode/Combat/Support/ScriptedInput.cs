// Bellwrought.Tests.Combat.Support — IInputSource fed by a script: presses scheduled by tick, held values set directly.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class ScriptedInput : IInputSource
    {
        private struct Scheduled
        {
            public long AtTick;
            public InputIntent Intent;
        }

        private readonly List<Scheduled> _queue = new List<Scheduled>();
        private long _now;

        public Vector3 MoveWorld;
        public Vector3 AimWorld = Vector3.forward;
        public bool GuardHeld;
        public bool HeavyHeld;
        public bool IsPlayback => true;

        /// <summary>When set (PlayMode rig over the real driver) the drain tick is read from the clock instead of <see cref="SetTick"/>.</summary>
        public ICombatClock Clock;

        /// <summary>The buffer's tick; set by the harness before each drain so scheduled intents fire at the right tick.</summary>
        public void SetTick(long tick)
        {
            _now = tick;
        }

        public long Now => Clock != null ? Clock.Tick : _now;

        /// <summary>Scheduled presses not yet drained.</summary>
        public int PendingCount => _queue.Count;

        public void Press(PlayerAction action, long atTick, long pressTick = -1, Vector3? move = null, Vector3? aim = null)
        {
            long press = pressTick < 0 ? atTick : pressTick;
            if (action == PlayerAction.Guard) GuardAt(atTick, true);
            if (action == PlayerAction.Heavy) HeavyAt(atTick, true);
            _queue.Add(new Scheduled
            {
                AtTick = atTick,
                Intent = new InputIntent(action, InputPhase.Pressed, press, atTick, move ?? MoveWorld, aim ?? AimWorld, GuardHeld, HeavyHeld, true),
            });
        }

        public void Release(PlayerAction action, long atTick)
        {
            if (action == PlayerAction.Guard) GuardAt(atTick, false);
            if (action == PlayerAction.Heavy) HeavyAt(atTick, false);
            _queue.Add(new Scheduled
            {
                AtTick = atTick,
                Intent = new InputIntent(action, InputPhase.Released, atTick, atTick, MoveWorld, AimWorld, GuardHeld, HeavyHeld, true),
            });
        }

        private readonly List<KeyValuePair<long, bool>> _guardSchedule = new List<KeyValuePair<long, bool>>();
        private readonly List<KeyValuePair<long, bool>> _heavySchedule = new List<KeyValuePair<long, bool>>();

        private void GuardAt(long tick, bool held) { _guardSchedule.Add(new KeyValuePair<long, bool>(tick, held)); }
        private void HeavyAt(long tick, bool held) { _heavySchedule.Add(new KeyValuePair<long, bool>(tick, held)); }

        public int Drain(Span<InputIntent> into)
        {
            long now = Now;
            for (int i = 0; i < _guardSchedule.Count; i++) if (_guardSchedule[i].Key <= now) { GuardHeld = _guardSchedule[i].Value; _guardSchedule.RemoveAt(i); i--; }
            for (int i = 0; i < _heavySchedule.Count; i++) if (_heavySchedule[i].Key <= now) { HeavyHeld = _heavySchedule[i].Value; _heavySchedule.RemoveAt(i); i--; }
            int n = 0;
            for (int i = 0; i < _queue.Count && n < into.Length; i++)
            {
                if (_queue[i].AtTick > now) continue;
                into[n++] = _queue[i].Intent;
                _queue.RemoveAt(i);
                i--;
            }
            return n;
        }

        public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
        {
            moveWorld = MoveWorld;
            aimWorld = AimWorld;
            guardHeld = GuardHeld;
            heavyHeld = HeavyHeld;
        }

        public void Clear()
        {
            _queue.Clear();
            _guardSchedule.Clear();
            _heavySchedule.Clear();
        }
    }
}
