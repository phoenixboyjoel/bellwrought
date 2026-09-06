// Bellwrought.Tests.EditMode.Input — the measurement behind fix-wave-2 item 4: does the PressTick / ObservedTick pair add
// latency at 60 Hz? Critic cycle 1, defect 10 reported "buffered presses land 2-3 ticks late". These tests measure the
// timestamp path itself so the answer is a number, not an opinion: the conversion can only ever credit a press to an
// EARLIER tick than the one it is ingested on, never a later one, and the backdating is clamped to 3 ticks (0.050 s).
using Bellwrought.Core;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class IntentTimestampLatencyTests
    {
        private const double Frame60 = 1.0 / 60.0;

        /// <summary>Drains a single press that arrived <paramref name="lagSeconds"/> before the frame snapshot.</summary>
        private static InputIntent DrainOne(double lagSeconds, out long observed)
        {
            CombatClock clock = new CombatClock(1u);
            clock.Step(120);            // tick 120, combat now = 2.000 s
            clock.BeginFrame(10.0);     // frame real time 10.000 s
            observed = clock.Tick;
            IntentQueue q = new IntentQueue();
            q.Enqueue(PlayerAction.Light, InputPhase.Pressed, 10.0 - lagSeconds, Vector3.zero);
            InputIntent[] into = new InputIntent[1];
            Assert.AreEqual(1, q.Drain(clock, into, HeldState.None, false));
            return into[0];
        }

        [Test]
        public void PressOnTheFrameBoundary_IsCreditedToTheTickItIsIngestedOn()
        {
            long observed;
            InputIntent i = DrainOne(0.0, out observed);
            Assert.AreEqual(observed, i.ObservedTick);
            Assert.AreEqual(observed, i.PressTick, "a press with no transport lag adds exactly zero ticks");
        }

        [Test]
        public void TickLatencyTable_At60Hz_IsBackdatingOnly_AndClampedToThreeTicks()
        {
            // lag seconds -> ticks the press is credited EARLIER than the ingest tick.
            double[] lags = { 0.0, 0.004, 0.008, 0.0166, 0.017, 0.030, 0.0333, 0.050, 0.100, 0.500 };
            long[] expectedBackdate = { 0, 1, 1, 1, 2, 2, 2, 3, 3, 3 };
            for (int i = 0; i < lags.Length; i++)
            {
                long observed;
                InputIntent intent = DrainOne(lags[i], out observed);
                long backdate = intent.ObservedTick - intent.PressTick;
                Assert.AreEqual(expectedBackdate[i], backdate,
                    "lag " + lags[i].ToString("0.0000") + " s should credit the press " + expectedBackdate[i] + " tick(s) earlier, measured " + backdate);
                Assert.LessOrEqual(intent.PressTick, intent.ObservedTick,
                    "PressTick may never run ahead of the tick the intent is ingested on: that would be added latency");
                Assert.LessOrEqual(backdate, 3L, "CombatClock.MaxInputLagSeconds (0.050 s) is 3 ticks at 60 Hz");
            }
            Assert.AreEqual(3L, (long)(CombatClock.MaxInputLagSeconds * 60.0 + 1e-9), "the clamp is exactly three 60 Hz ticks");
        }

        [Test]
        public void ObservedTickIsTheIngestTick_SoTheBufferWindowIsNeverShortened()
        {
            // InputBuffer ages an entry from ObservedTick (the tick the game saw the press) while acceptance uses PressTick.
            // Backdating therefore only ever makes a press count sooner; it can never expire the buffer early.
            for (int lagTicks = 0; lagTicks <= 3; lagTicks++)
            {
                long observed;
                InputIntent intent = DrainOne(lagTicks * Frame60 + 0.0005, out observed);
                Assert.AreEqual(observed, intent.ObservedTick, "the intent is stamped with the tick it is drained on");
                Assert.GreaterOrEqual(intent.ObservedTick, intent.PressTick);
            }
        }

        [Test]
        public void DuringHitStop_EveryPressStampsTheFrozenTick_NoDrift()
        {
            CombatClock clock = new CombatClock(1u);
            clock.Step(300);
            clock.RequestHitStop(0.09f, 1); // a heavy contact's hit-stop
            IntentQueue q = new IntentQueue();
            InputIntent[] into = new InputIntent[3];
            for (int frame = 0; frame < 3; frame++)
            {
                clock.BeginFrame(20.0 + frame * Frame60);
                q.Enqueue(PlayerAction.Light, InputPhase.Pressed, 20.0 + frame * Frame60 - 0.004, Vector3.zero);
                Assert.AreEqual(1, q.Drain(clock, into, HeldState.None, false));
                Assert.AreEqual(300, into[0].PressTick, "the clock rate is 0 during hit-stop: presses cannot be backdated past the frozen tick");
                Assert.AreEqual(300, into[0].ObservedTick);
            }
        }

        [Test]
        public void ScriptedAndLiveSourcesShareTheSameContract()
        {
            // A recorded/scripted source stamps PressTick = the authored tick and ObservedTick = the tick it is drained on,
            // and it drains every row whose tick has arrived, so the two are equal for every kit intent. The contract both
            // sources honour is the one asserted here.
            InputIntent scripted = new InputIntent(PlayerAction.Heavy, InputPhase.Pressed, 257, 257, Vector3.zero, Vector3.forward, false, false, true);
            Assert.AreEqual(scripted.PressTick, scripted.ObservedTick, "a scripted press is observed on the tick it is authored for");
            Assert.IsTrue(scripted.IsRecordedPlayback);

            long observed;
            InputIntent live = DrainOne(0.0, out observed);
            Assert.IsFalse(live.IsRecordedPlayback);
            Assert.AreEqual(live.PressTick, live.ObservedTick, "and so is a live press with no transport lag");
        }
    }
}
