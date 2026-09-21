// Bellwrought.Tests.EditMode.Input — the callback ring and the tick stamping (A3 §2.1–2.2) against the real CombatClock.
using System;
using Bellwrought.Core;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class IntentQueueTests
    {
        [Test]
        public void Drain_StampsPressTickFromFrameSnapshot_AndObservedTick()
        {
            CombatClock clock = new CombatClock(1u);
            clock.Step(120);                 // tick 120, Now = 2.0 s
            clock.BeginFrame(10.0);          // frame real time 10.0 s
            IntentQueue q = new IntentQueue();
            q.Enqueue(PlayerAction.Dodge, InputPhase.Pressed, 9.99, Vector3.zero);  // lag 0.010 → 1.99 s → tick 119
            q.Enqueue(PlayerAction.Light, InputPhase.Pressed, 9.90, Vector3.zero);  // lag 0.100 → clamped 0.050 → 1.95 s → tick 117
            q.Enqueue(PlayerAction.Light, InputPhase.Released, 10.0, Vector3.zero); // lag 0 → tick 120
            InputIntent[] into = new InputIntent[8];
            HeldState held = new HeldState(new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 1f), true, false);
            int n = q.Drain(clock, into, in held, false);
            Assert.AreEqual(3, n);
            Assert.AreEqual(PlayerAction.Dodge, into[0].Action); Assert.AreEqual(119, into[0].PressTick);
            Assert.AreEqual(PlayerAction.Light, into[1].Action); Assert.AreEqual(117, into[1].PressTick);
            Assert.AreEqual(InputPhase.Released, into[2].Phase); Assert.AreEqual(120, into[2].PressTick);
            for (int i = 0; i < n; i++)
            {
                Assert.AreEqual(120, into[i].ObservedTick);
                Assert.LessOrEqual(into[i].PressTick, into[i].ObservedTick);
                Assert.AreEqual(held.MoveWorld, into[i].MoveWorld);
                Assert.AreEqual(held.AimWorld, into[i].AimWorld);
                Assert.IsTrue(into[i].GuardHeld);
                Assert.IsFalse(into[i].IsRecordedPlayback);
            }
            Assert.AreEqual(0, q.Pending);
        }

        [Test]
        public void Drain_DuringHitStop_StampsFrozenTick()
        {
            CombatClock clock = new CombatClock(1u);
            clock.Step(60);
            clock.RequestHitStop(0.1f, 1);
            clock.BeginFrame(5.0); // Rate is 0 during hit-stop: presses stamp at the frozen tick regardless of lag
            IntentQueue q = new IntentQueue();
            q.Enqueue(PlayerAction.Guard, InputPhase.Pressed, 4.96, Vector3.zero);
            InputIntent[] into = new InputIntent[1];
            Assert.AreEqual(1, q.Drain(clock, into, HeldState.None, false));
            Assert.AreEqual(60, into[0].PressTick);
        }

        [Test]
        public void Overflow_DropsOldestAndCounts()
        {
            IntentQueue q = new IntentQueue(4);
            for (int i = 0; i < 6; i++) q.Enqueue(PlayerAction.Light, InputPhase.Pressed, i, Vector3.zero);
            Assert.AreEqual(4, q.Pending);
            Assert.AreEqual(2, q.Dropped);
            Assert.AreEqual(6, q.Enqueued);
            InputSample s;
            Assert.IsTrue(q.Peek(0, out s));
            Assert.AreEqual(2.0, s.RealTime, "the two oldest samples were dropped");
            CombatClock clock = new CombatClock(1u);
            clock.BeginFrame(10.0);
            InputIntent[] into = new InputIntent[2];
            Assert.AreEqual(2, q.Drain(clock, into, HeldState.None, false), "drain honours the span length");
            Assert.AreEqual(2, q.Pending);
        }

        [Test]
        public void Clear_EmptiesWithoutDropCount()
        {
            IntentQueue q = new IntentQueue();
            q.Enqueue(PlayerAction.Phial, InputPhase.Pressed, 1.0, Vector3.zero);
            q.Clear();
            Assert.AreEqual(0, q.Pending);
            Assert.AreEqual(0, q.Dropped);
        }

        [Test]
        public void TargetSwitch_CarriesItsOwnDirectionHint()
        {
            CombatClock clock = new CombatClock(1u);
            clock.BeginFrame(1.0);
            IntentQueue q = new IntentQueue();
            Vector3 hint = new Vector3(-1f, 0f, 0f);
            q.Enqueue(PlayerAction.TargetSwitch, InputPhase.Pressed, 1.0, hint);
            q.Enqueue(PlayerAction.Light, InputPhase.Pressed, 1.0, hint);
            InputIntent[] into = new InputIntent[2];
            HeldState held = new HeldState(Vector3.zero, Vector3.forward, false, false);
            q.Drain(clock, into, in held, false);
            Assert.AreEqual(hint, into[0].AimWorld, "target switch keeps its flick/wheel direction");
            Assert.AreEqual(Vector3.forward, into[1].AimWorld, "other actions carry the polled value, which live input leaves zero since D-024c");
        }

        [Test]
        public void Drain_NullClock_Throws()
        {
            IntentQueue q = new IntentQueue();
            InputIntent[] into = new InputIntent[1];
            Assert.Throws<ArgumentNullException>(() => q.Drain(null, into, HeldState.None, false));
        }
    }
}
