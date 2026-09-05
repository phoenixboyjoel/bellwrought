// Bellwrought.Tests.EditMode — CombatClock tick / hit-stop / timestamp conversion (SHARED_CONTRACTS §2; A3 §2.2).
using System.Collections.Generic;
using Bellwrought.Core;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class CombatClockTests
    {
        private const double Tick = Sim.FixedDeltaD;

        [Test]
        public void Step_AdvancesTick_AndRaisesOnTickOncePerTick()
        {
            CombatClock clock = new CombatClock(7u);
            List<long> seen = new List<long>();
            clock.OnTick += t => seen.Add(t);

            clock.Step(3);

            Assert.AreEqual(3, clock.Tick);
            Assert.AreEqual(3.0 / Sim.TickHz, clock.Now, 1e-12);
            CollectionAssert.AreEqual(new long[] { 1, 2, 3 }, seen);
        }

        [Test]
        public void ConsumeRealDelta_ScalesByUserRate_AndIsZeroWhilePaused()
        {
            CombatClock clock = new CombatClock();
            Assert.AreEqual(0.016, clock.ConsumeRealDelta(0.016), 1e-12);

            clock.SetRate(0.5f);
            Assert.AreEqual(0.008, clock.ConsumeRealDelta(0.016), 1e-9);
            Assert.AreEqual(0.5f, clock.Rate);

            clock.SetRate(1f);
            clock.SetPaused(true);
            Assert.IsTrue(clock.IsPaused);
            Assert.AreEqual(0f, clock.Rate);
            Assert.AreEqual(0.0, clock.ConsumeRealDelta(0.016));
            clock.SetPaused(false);
            Assert.AreEqual(1f, clock.Rate);
        }

        [Test]
        public void RequestHitStop_CapsAtMax_StacksByMax_FreezesRate_ThenReleases()
        {
            CombatClock clock = new CombatClock();
            clock.Step(10);

            clock.RequestHitStop(0.5f, 3);
            Assert.IsTrue(clock.IsHitStopped);
            Assert.AreEqual(0f, clock.Rate, "rate must read 0 during hit-stop");
            Assert.AreEqual(Sim.MaxHitStopSeconds, clock.HitStopSecondsRemaining, 1e-6, "requests are capped at Sim.MaxHitStopSeconds");
            Assert.AreEqual(9, clock.HitStopTicksRemaining, "0.14 s = 8.4 ticks -> ceil 9");
            Assert.AreEqual(10, clock.HitStopStartTick);
            Assert.AreEqual(3, clock.HitStopSeverity);

            clock.RequestHitStop(0.05f, 1);
            Assert.AreEqual(Sim.MaxHitStopSeconds, clock.HitStopSecondsRemaining, 1e-6, "stacking is by max, never by sum");
            Assert.AreEqual(3, clock.HitStopSeverity, "a weaker request never lowers the severity");

            // A 0.1 s frame is entirely eaten by the hit-stop: no combat time accrues.
            Assert.AreEqual(0.0, clock.ConsumeRealDelta(0.1), 1e-12);
            Assert.AreEqual(0.04, clock.HitStopSecondsRemaining, 1e-6);
            Assert.IsTrue(clock.IsHitStopped);

            // The next 0.1 s frame burns the last 0.04 s and the remaining 0.06 s becomes combat time.
            Assert.AreEqual(0.06, clock.ConsumeRealDelta(0.1), 1e-9);
            Assert.IsFalse(clock.IsHitStopped);
            Assert.AreEqual(0, clock.HitStopTicksRemaining);
            Assert.AreEqual(1f, clock.Rate);
            Assert.AreEqual(0, clock.HitStopSeverity);
        }

        [Test]
        public void RequestHitStop_IgnoresNonPositive_AndPauseFreezesHitStop()
        {
            CombatClock clock = new CombatClock();
            clock.RequestHitStop(0f, 1);
            clock.RequestHitStop(-1f, 1);
            Assert.IsFalse(clock.IsHitStopped);

            clock.RequestHitStop(0.1f, 2);
            clock.SetPaused(true);
            Assert.AreEqual(0.0, clock.ConsumeRealDelta(1.0));
            Assert.AreEqual(0.1, clock.HitStopSecondsRemaining, 1e-6, "pause must not burn hit-stop"); // request takes a float; 0.1f != 0.1d at 1e-9
        }

        [Test]
        public void InputTimestampToTick_MatchesA3Formula()
        {
            CombatClock clock = new CombatClock();
            clock.Step(120); // Now = 2.0 s
            clock.BeginFrame(10.0);
            float sub;

            Assert.AreEqual(120, clock.InputTimestampToTick(10.0, out sub), "no lag -> frame tick");
            Assert.AreEqual(0f, sub, 1e-4f);

            Assert.AreEqual(119, clock.InputTimestampToTick(9.99, out sub), "10 ms lag = 0.6 tick back-dated");
            Assert.AreEqual(0.4f, sub, 1e-3f);

            Assert.AreEqual(117, clock.InputTimestampToTick(9.0, out sub), "lag clamps at 0.050 s = 3 ticks");

            Assert.AreEqual(120, clock.InputTimestampToTick(10.5, out sub), "timestamps after the frame start clamp to 0 lag");
        }

        [Test]
        public void InputTimestampToTick_UsesFrameSnapshot_NotMidStepNow()
        {
            CombatClock clock = new CombatClock();
            clock.Step(60);
            clock.BeginFrame(5.0);
            clock.Step(2); // the frame steps twice; conversions in the second step still see the frame-start clock
            float sub;
            Assert.AreEqual(60, clock.InputTimestampToTick(5.0, out sub));
        }

        [Test]
        public void InputTimestampToTick_DuringHitStop_StampsFrozenTick()
        {
            CombatClock clock = new CombatClock();
            clock.Step(90);
            clock.RequestHitStop(0.1f, 1);
            clock.BeginFrame(20.0);
            float sub;
            Assert.AreEqual(90, clock.InputTimestampToTick(19.95, out sub), "rate 0 -> no back-dating");
            Assert.AreEqual(90, clock.InputTimestampToTick(19.0, out sub));
        }

        [Test]
        public void TicksFromSeconds_RoundsAuthoredSeconds()
        {
            CombatClock clock = new CombatClock();
            Assert.AreEqual(10, clock.TicksFromSeconds(0.16f), "dodge buffer");
            Assert.AreEqual(37, clock.TicksFromSeconds(0.62f), "dodge duration");
            Assert.AreEqual(8, clock.TicksFromSeconds(0.13f), "perfect-guard window");
            Assert.AreEqual(0, clock.TicksFromSeconds(0f));
        }

        [Test]
        public void SetMode_And_SetRate_ClampAndReport()
        {
            CombatClock clock = new CombatClock();
            Assert.AreEqual(ClockMode.Realtime, clock.Mode);
            clock.SetMode(ClockMode.FixedStepCapture);
            Assert.AreEqual(ClockMode.FixedStepCapture, clock.Mode);

            clock.SetRate(-1f);
            Assert.AreEqual(0f, clock.UserRate);
            clock.SetRate(100f);
            Assert.AreEqual(CombatClock.MaxRate, clock.UserRate);
            clock.SetRate(0.25f);
            Assert.AreEqual(0.25f, clock.Rate);
        }

        [Test]
        public void Rng_IsOneSharedInstance_AndDeterministicPerSeed()
        {
            CombatClock a = new CombatClock(1234u);
            CombatClock b = new CombatClock(1234u);
            uint a1 = a.Rng.NextU32();
            uint a2 = a.Rng.NextU32();
            Assert.AreNotEqual(a1, a2, "the boxed RNG must advance between calls (no per-access copy)");
            Assert.AreEqual(a1, b.Rng.NextU32());
            Assert.AreEqual(a2, b.Rng.NextU32());
            Assert.AreEqual(a.Rng.State, b.Rng.State);
        }

        [Test]
        public void Reset_ReturnsToTickZero_ClearsHitStop_AndReseeds()
        {
            CombatClock clock = new CombatClock(5u);
            uint first = clock.Rng.NextU32();
            clock.Step(30);
            clock.RequestHitStop(0.1f, 1);
            clock.Reset(5u);
            Assert.AreEqual(0, clock.Tick);
            Assert.IsFalse(clock.IsHitStopped);
            Assert.AreEqual(first, clock.Rng.NextU32(), "reseeding replays the sequence");
        }

        [Test]
        public void Step_WithAttachedStepper_RoutesThroughDriverCallback()
        {
            CombatClock clock = new CombatClock();
            int requested = 0;
            clock.AttachStepper(n => requested += n);
            clock.Step(4);
            Assert.AreEqual(4, requested);
            Assert.AreEqual(0, clock.Tick, "the stepper owns tick advancement when attached");
            clock.Step(0);
            Assert.AreEqual(4, requested);
        }
    }
}
