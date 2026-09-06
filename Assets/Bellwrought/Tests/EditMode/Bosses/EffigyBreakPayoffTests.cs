// Bellwrought.Tests.EditMode.Bosses — fix wave 2 (critic cycle 1 defect 6 "Break payoff invisible" + the P2 refill defect).
// Pure logic, no scene: the broken-state pose curve (EffigyBrokenPose), the idle-refill rule (EffigyRefillModel) and the
// interaction between Break decay and a combo cadence (BreakMeterModel at the effigy's BALANCE §4 numbers). The MonoBehaviour
// side — that the effigy really publishes the window and really tilts for its whole length — is PlayMode
// (PracticeEffigyBrokenStateTests).
//
// Tunings are built from literals here and tied back to the shipped asset by Definition_ProducesExactlyTheseTunings, so the
// behavioural tests do not need a ScriptableObject and stay runnable outside the editor.
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class EffigyBreakPayoffTests
    {
        // BALANCE §4 + the Practice Effigy row of §7, in ticks at 60 Hz.
        private const int StaggerTicks = 36;      // 0.6 s
        private const int RiposteTicks = 144;     // 2.4 s
        private const int GetUpTicks = 48;        // 0.8 s
        private const int DecayDelayTicks = 180;  // 3.0 s
        private const int RefillTicks = 600;      // 10 s   (B5 fix wave 2 proposal, was 4 s)
        private const int GraceTicks = 180;       // 3 s    (B5 fix wave 2 proposal)

        private static BreakTuning ShippedBreak()
        {
            return new BreakTuning(255f, DecayDelayTicks, 30f / Sim.TickHz, StaggerTicks, RiposteTicks, GetUpTicks, 1.15f, Sim.TicksFromSeconds(1.4f));
        }

        private static EffigyPoseTuning ShippedPose()
        {
            return new EffigyPoseTuning(22f, 8f, 0.10f, 1.5f, 0.5f, 3f, 0.6f, 2.4f, 0.8f);
        }

        private static EffigyRefillModel ShippedRefill()
        {
            EffigyRefillModel m = new EffigyRefillModel(RefillTicks, GraceTicks);
            Assert.IsTrue(m.Enabled);
            return m;
        }

        // ------------------------------------------------------------------ the shipped asset agrees with the numbers above

        [Test]
        public void Definition_ProducesExactlyTheseTunings_AndValidatesClean()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                List<string> problems = new List<string>();
                def.Validate(problems);
                Assert.AreEqual(0, problems.Count, "default effigy definition: " + string.Join(" | ", problems.ToArray()));
                Assert.AreEqual(PracticeEffigyDefinition.CurrentDataVersion, def.dataVersion);
                Assert.AreEqual(10f, def.healthRefillAfterSeconds, 1e-4f, "BALANCE proposal: 10 s idle refill (was 4 s)");
                Assert.AreEqual(3f, def.healthRefillRiposteGraceSeconds, 1e-4f, "BALANCE proposal: 3 s post-window grace");

                BreakTuning b = def.ToBreakTuning();
                Assert.AreEqual(255f, b.Threshold, 1e-4f);
                Assert.AreEqual(DecayDelayTicks, b.RecoveryDelayTicks);
                Assert.AreEqual(0.5f, b.RecoveryPerTick, 1e-5f, "30/s");
                Assert.AreEqual(StaggerTicks, b.BreakStaggerTicks);
                Assert.AreEqual(RiposteTicks, b.RiposteTicks);
                Assert.AreEqual(GetUpTicks, b.GetUpTicks);

                EffigyRefillModel r = def.ToRefillModel();
                Assert.AreEqual(RefillTicks, r.RefillAfterTicks);
                Assert.AreEqual(GraceTicks, r.GraceTicks);

                EffigyPoseTuning p = def.ToPoseTuning();
                EffigyPoseTuning expected = ShippedPose();
                Assert.AreEqual(expected.TiltDegrees, p.TiltDegrees, 1e-4f);
                Assert.AreEqual(expected.StaggerOvershootDegrees, p.StaggerOvershootDegrees, 1e-4f);
                Assert.AreEqual(expected.SinkMetres, p.SinkMetres, 1e-4f);
                Assert.AreEqual(expected.BreathDegrees, p.BreathDegrees, 1e-4f);
                Assert.AreEqual(expected.BreathHz, p.BreathHz, 1e-4f);
                Assert.AreEqual(expected.EmberBoost, p.EmberBoost, 1e-4f);
                Assert.AreEqual(expected.StaggerSeconds, p.StaggerSeconds, 1e-4f, "one stagger length for the pose and the state machine");
                Assert.AreEqual(expected.RiposteSeconds, p.RiposteSeconds, 1e-4f, "one window length for the pose and the state machine");
                Assert.AreEqual(expected.GetUpSeconds, p.GetUpSeconds, 1e-4f);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void Definition_RefillOutlastsTheWholeBrokenCycle_AndValidateRejectsAShorterOne()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                float cycle = def.breakProfile.breakStaggerSeconds + def.breakProfile.riposteSeconds + def.breakProfile.getUpSeconds;
                Assert.AreEqual(3.8f, cycle, 1e-4f, "0.6 stagger + 2.4 riposte + 0.8 get-up");
                Assert.GreaterOrEqual(def.healthRefillAfterSeconds, cycle + def.healthRefillRiposteGraceSeconds,
                    "the idle refill must outlast stagger + window + get-up + grace or the dummy resets while the payoff is on screen");

                def.healthRefillAfterSeconds = 4f;   // the critic-cycle-1 value
                List<string> problems = new List<string>();
                def.Validate(problems);
                Assert.AreEqual(1, problems.Count, "4 s must be rejected: " + string.Join(" | ", problems.ToArray()));
                StringAssert.Contains("shorter than the Break cycle", problems[0]);
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void Definition_MigratesAnOlderAssetOnce_AndKeepsEveryOtherTuningValue()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                def.dataVersion = 1;
                def.healthRefillAfterSeconds = 4f;
                def.healthRefillRiposteGraceSeconds = 0f;
                def.maxHealth = 1234f;                        // an operator's tuning edit
                def.swingTellSeconds = 0.42f;
                def.breakProfile.threshold = 300f;

                Assert.IsTrue(def.ApplyFixWave2Defaults(), "an older asset is migrated");
                Assert.AreEqual(10f, def.healthRefillAfterSeconds, 1e-4f);
                Assert.AreEqual(3f, def.healthRefillRiposteGraceSeconds, 1e-4f);
                Assert.AreEqual(PracticeEffigyDefinition.CurrentDataVersion, def.dataVersion);
                Assert.AreEqual(1234f, def.maxHealth, 1e-4f, "tuning outside the migrated fields is never clobbered");
                Assert.AreEqual(0.42f, def.swingTellSeconds, 1e-4f);
                Assert.AreEqual(300f, def.breakProfile.threshold, 1e-4f);
                Assert.IsFalse(def.ApplyFixWave2Defaults(), "migration is idempotent");
            }
            finally { Object.DestroyImmediate(def); }
        }

        /// <summary>
        /// Regression: the asset shipped for critic cycle 1 has no `dataVersion` key at all, so Unity leaves the C# field
        /// initializer (= CurrentDataVersion) in place and a version-stamp check alone reports it as current — the migration
        /// would silently skip the one asset that needs it, leaving the leg-before-body hurtbox order and the 4 s refill in
        /// the build. The migration must decide from the data.
        /// </summary>
        [Test]
        public void Definition_MigratesAnAssetThatPreDatesTheVersionField()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                // exactly what Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset carried at critic cycle 1
                Assert.AreEqual(PracticeEffigyDefinition.CurrentDataVersion, def.dataVersion, "an absent key deserializes to the initializer");
                def.healthRefillAfterSeconds = 4f;
                def.hurtboxes = new[]
                {
                    new HurtboxCapsule { id = "base", zone = HurtZone.Leg, surface = SurfaceFamily.Stone, a = new Vector3(0f, 0.15f, 0f), b = new Vector3(0f, 0.45f, 0f), radius = 0.55f },
                    new HurtboxCapsule { id = "body", zone = HurtZone.Body, surface = SurfaceFamily.Iron, a = new Vector3(0f, 0.70f, 0f), b = new Vector3(0f, 1.60f, 0f), radius = 0.5f },
                    new HurtboxCapsule { id = "crown", zone = HurtZone.Head, surface = SurfaceFamily.Brass, a = new Vector3(0f, 1.85f, 0f), b = new Vector3(0f, 2.05f, 0f), radius = 0.3f },
                };

                Assert.IsTrue(def.ApplyFixWave2Defaults(), "the cycle-1 asset must migrate despite looking current by version");
                Assert.AreEqual(10f, def.healthRefillAfterSeconds, 1e-4f);
                Assert.AreEqual(3f, def.healthRefillRiposteGraceSeconds, 1e-4f);
                Assert.AreEqual(HurtZone.Body, def.hurtboxes[0].zone, "body first");
                Assert.LessOrEqual(Mathf.Max(def.hurtboxes[1].a.y, def.hurtboxes[1].b.y) + def.hurtboxes[1].radius,
                    PracticeEffigyDefinition.MaxLegHurtboxTopMetres, "and the plinth is back under the kit swing band");

                List<string> problems = new List<string>();
                def.Validate(problems);
                Assert.AreEqual(0, problems.Count, "the migrated asset validates: " + string.Join(" | ", problems.ToArray()));
                Assert.IsFalse(def.ApplyFixWave2Defaults(), "and does not migrate twice");
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void Definition_LeavesALegalOperatorEditAlone()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                def.healthRefillAfterSeconds = 0f;                       // "never refill" is a legal choice
                def.hurtboxes[0].radius = 0.55f;                          // a legal body edit
                Assert.IsFalse(def.ApplyFixWave2Defaults(), "nothing stale: the operator's values stand");
                Assert.AreEqual(0f, def.healthRefillAfterSeconds, 1e-4f);
                Assert.AreEqual(0.55f, def.hurtboxes[0].radius, 1e-4f);
            }
            finally { Object.DestroyImmediate(def); }
        }

        // ------------------------------------------------------------------ refill timing

        [Test]
        public void Refill_NothingIsArmedUntilTheFirstHit()
        {
            EffigyRefillModel m = ShippedRefill();
            Assert.AreEqual(long.MinValue, m.IdleSinceTick);
            for (long t = 0; t < 2000; t += 137) Assert.IsFalse(m.ShouldRefill(t, true), "no hit yet, nothing to restore (tick " + t + ")");
        }

        [Test]
        public void Refill_FiresExactlyTenSecondsAfterTheLastHit_AndNotBefore()
        {
            EffigyRefillModel m = ShippedRefill();
            m.NoteHit(100);
            m.NoteHit(340);   // a later hit re-arms the clock
            for (long t = 341; t < 340 + RefillTicks; t++) Assert.IsFalse(m.ShouldRefill(t, true), "still inside the 10 s idle (tick " + t + ")");
            Assert.IsTrue(m.ShouldRefill(940, true), "600 ticks after the last hit");
            Assert.IsFalse(m.ShouldRefill(940, false), "a dummy at full health never refills");
        }

        [Test]
        public void Refill_IsRefusedForEveryTickTheBreakWindowIsOpen()
        {
            EffigyRefillModel m = ShippedRefill();
            m.NoteHit(10);
            m.NoteWindowOpened(50);                       // Break crossed at 50
            Assert.IsTrue(m.WindowOpen);
            // held open far past the 10 s idle to prove the gate is the flag, not the clock
            for (long t = 51; t <= 50 + 1200; t++) Assert.IsFalse(m.ShouldRefill(t, true), "refill inside the Break (tick " + t + ")");
        }

        [Test]
        public void Refill_IdleClockRestartsAtTheWindowClose_NotAtTheLastHit()
        {
            EffigyRefillModel m = ShippedRefill();
            m.NoteHit(100);
            m.NoteWindowOpened(100);
            long close = 100 + StaggerTicks + RiposteTicks;
            m.NoteWindowClosed(close);
            Assert.IsFalse(m.WindowOpen);
            Assert.AreEqual(close, m.IdleSinceTick, "the payoff gets the full idle delay of its own");
            Assert.IsFalse(m.ShouldRefill(100 + RefillTicks, true), "10 s after the HIT is not enough once a window closed later");
            Assert.IsFalse(m.ShouldRefill(close + RefillTicks - 1, true));
            Assert.IsTrue(m.ShouldRefill(close + RefillTicks, true), "10 s of quiet after the window closes");
        }

        [Test]
        public void Refill_TheThreeSecondGraceHoldsEvenWhenTheIdleDelayIsTunedShort()
        {
            // The grace is the invariant, not a consequence of the shipped 10 s: prove it with a 1 s idle delay.
            EffigyRefillModel m = new EffigyRefillModel(Sim.TicksFromSeconds(1f), GraceTicks);
            m.NoteHit(0);
            m.NoteWindowOpened(0);
            m.NoteWindowClosed(200);
            Assert.IsFalse(m.ShouldRefill(200 + 60, true), "1 s idle elapsed but the 3 s grace has not");
            Assert.IsFalse(m.ShouldRefill(200 + GraceTicks - 1, true));
            Assert.IsTrue(m.ShouldRefill(200 + GraceTicks, true), "grace over");
        }

        [Test]
        public void Refill_CountdownReachesZeroExactlyWhenTheRefillIsDue()
        {
            EffigyRefillModel m = ShippedRefill();
            m.NoteHit(500);
            Assert.AreEqual(RefillTicks, m.TicksUntilRefill(500));
            Assert.AreEqual(1, m.TicksUntilRefill(1099));
            Assert.AreEqual(0, m.TicksUntilRefill(1100));
            Assert.IsTrue(m.ShouldRefill(1100, true), "the countdown and the gate agree");
            m.Reset();
            Assert.AreEqual(long.MinValue, m.IdleSinceTick, "a reset disarms the clock");
            Assert.IsFalse(m.ShouldRefill(long.MaxValue / 4, true));
        }

        [Test]
        public void Refill_Disabled_WhenTheDelayIsZero()
        {
            EffigyRefillModel m = new EffigyRefillModel(0, GraceTicks);
            Assert.IsFalse(m.Enabled);
            m.NoteHit(0);
            Assert.IsFalse(m.ShouldRefill(100000, true), "0 s = never refill");
            Assert.AreEqual(0, m.TicksUntilRefill(100000));
        }

        // ------------------------------------------------------------------ Break decay vs a combo cadence

        /// <summary>
        /// Break decay must never eat progress inside an offensive sequence. The slowest sequence in BALANCE §6 is the Grave
        /// Maul's, every follow-up entered at the last legal moment (attacks.json timings, one consistent timeline, t=0 at the
        /// light1 input):
        ///   light1 input 0.00, contact ≤0.45, combo window closes 0.66
        ///   light2 input 0.66, contact ≤1.19, combo window closes +0.74            → light3   input 1.40
        ///   light3 input 1.40, contact ≤2.00, recovery ends +1.14                  → heavy    input 2.54
        ///   heavy  input 2.54, contact ≤3.45, recovery ends +1.48                  → Deadfall input 4.02
        ///   Deadfall: fullCharge 1.75 + active end 0.34                            → contact  ≤6.11
        /// Longest gap between consecutive contacts = 2.66 s; the absolute worst pairing (a move's EARLIEST contact to the
        /// next move's LATEST) is heavy 3.27 → Deadfall 6.11 = 2.84 s. Both are inside the BALANCE §4 recovery delay of 3.0 s,
        /// so the meter never decays inside a combo — with only 0.16 s of headroom on the charged finisher.
        /// </summary>
        [Test]
        public void BreakDecay_NeverErasesProgressAcrossTheWorstCaseComboCadence()
        {
            BreakTuning tuning = ShippedBreak();
            Assert.Less(Sim.TicksFromSeconds(2.84f), tuning.RecoveryDelayTicks,
                "the absolute worst contact-to-contact gap in the maul kit (heavy → fully-charged Deadfall) must stay inside the decay delay");

            BreakMeterModel m = new BreakMeterModel(tuning);
            float[] contactSeconds = { 0.45f, 1.19f, 2.00f, 3.45f, 6.11f };   // L1, L2, L3, Burial Stroke, fully-charged Deadfall
            float[] breakDamage = { 35f, 42f, 68f, 96f, 170f };               // BALANCE §6.3
            long[] at = new long[contactSeconds.Length];
            for (int i = 0; i < at.Length; i++) at[i] = Sim.TicksFromSeconds(contactSeconds[i]);
            for (int i = 1; i < at.Length; i++)
                Assert.Less(at[i] - at[i - 1], tuning.RecoveryDelayTicks, "gap " + (i - 1) + "→" + i + " must be inside the 3.0 s decay delay");

            float previous = 0f;
            int next = 0;
            bool crossed;
            for (long t = 0; t <= at[at.Length - 1]; t++)
            {
                if (next < at.Length && t == at[next]) { m.Apply(breakDamage[next], t, out crossed); next++; }
                m.Tick(t);
                Assert.GreaterOrEqual(m.Meter, previous, "the Break meter fell at tick " + t + " — decay inside the combo cadence");
                previous = m.Meter;
            }
            Assert.AreEqual(255f, m.Meter, 1e-4f, "the sequence Breaks the effigy");
            Assert.IsTrue(m.Locked);
        }

        [Test]
        public void BreakDecay_StillStartsThreeSecondsAfterThePlayerStops()
        {
            BreakMeterModel m = new BreakMeterModel(ShippedBreak());
            bool crossed;
            m.Apply(120f, 1000, out crossed);
            for (long t = 1001; t < 1000 + DecayDelayTicks; t++) { m.Tick(t); Assert.AreEqual(120f, m.Meter, 1e-4f, "no decay inside the delay (tick " + t + ")"); }
            m.Tick(1000 + DecayDelayTicks);
            Assert.AreEqual(119.5f, m.Meter, 1e-4f, "30/s = 0.5 per tick once the delay expires");
        }

        // ------------------------------------------------------------------ the broken pose

        [Test]
        public void BrokenPose_TiltIsHeldForEveryTickOfTheRiposteWindow()
        {
            EffigyPoseTuning t = ShippedPose();
            float min = t.MinimumBrokenTiltDegrees;
            Assert.AreEqual(20.5f, min, 1e-4f, "22° held tilt − 1.5° breath");
            for (int i = 0; i < RiposteTicks; i++)
            {
                float seconds = i / (float)Sim.TickHz;
                EffigyPoseSample s = EffigyBrokenPose.Evaluate(EffigyPosePhase.Riposte, seconds, in t);
                Assert.IsTrue(s.Broken, "tick " + i + " of the window must read as broken");
                Assert.GreaterOrEqual(s.TiltDegrees, min - 1e-3f, "tilt collapsed at tick " + i + " of the window");
                Assert.LessOrEqual(s.TiltDegrees, t.TiltDegrees + t.BreathDegrees + 1e-3f);
                Assert.AreEqual(t.SinkMetres, s.SinkMetres, 1e-4f, "the stack stays sunk for the whole window");
                Assert.AreEqual(t.EmberBoost, s.EmberBoost, 1e-4f, "the embers stay blown for the whole window");
            }
        }

        [Test]
        public void BrokenPose_StaggerRampsIntoTheHeldTilt_AndIsContinuousAtTheWindowOpen()
        {
            EffigyPoseTuning t = ShippedPose();
            EffigyPoseSample first = EffigyBrokenPose.Evaluate(EffigyPosePhase.Stagger, 0f, in t);
            Assert.AreEqual(0f, first.TiltDegrees, 1e-4f, "the Break tick starts upright and falls from there");
            Assert.IsTrue(first.Broken, "…but already reads as broken to presentation");

            float peak = 0f;
            for (int i = 0; i <= StaggerTicks; i++)
            {
                EffigyPoseSample s = EffigyBrokenPose.Evaluate(EffigyPosePhase.Stagger, i / (float)Sim.TickHz, in t);
                Assert.IsTrue(s.Broken);
                if (s.TiltDegrees > peak) peak = s.TiltDegrees;
            }
            Assert.Greater(peak, t.TiltDegrees, "the stagger lurches past the held tilt before settling");

            EffigyPoseSample end = EffigyBrokenPose.Evaluate(EffigyPosePhase.Stagger, t.StaggerSeconds, in t);
            EffigyPoseSample open = EffigyBrokenPose.Evaluate(EffigyPosePhase.Riposte, 0f, in t);
            Assert.AreEqual(t.TiltDegrees, end.TiltDegrees, 1e-3f, "the stagger ends exactly on the held tilt");
            Assert.AreEqual(end.TiltDegrees, open.TiltDegrees, 1e-3f, "no snap at the window open");
            Assert.AreEqual(end.SinkMetres, open.SinkMetres, 1e-4f);

            EffigyPoseSample half = EffigyBrokenPose.Evaluate(EffigyPosePhase.Stagger, t.StaggerSeconds * 0.5f, in t);
            Assert.GreaterOrEqual(half.TiltDegrees, t.MinimumBrokenTiltDegrees, "half-way through the stagger the tilt is already past the held value");
        }

        [Test]
        public void BrokenPose_GetUpRightsTheStackAndOnlyThenStopsReadingAsBroken()
        {
            EffigyPoseTuning t = ShippedPose();
            float previous = float.MaxValue;
            for (int i = 0; i < GetUpTicks; i++)
            {
                EffigyPoseSample s = EffigyBrokenPose.Evaluate(EffigyPosePhase.GetUp, i / (float)Sim.TickHz, in t);
                Assert.IsTrue(s.Broken, "still broken at tick " + i + " of the get-up");
                Assert.LessOrEqual(s.TiltDegrees, previous + 1e-4f, "the get-up never re-tilts");
                previous = s.TiltDegrees;
            }
            EffigyPoseSample done = EffigyBrokenPose.Evaluate(EffigyPosePhase.GetUp, t.GetUpSeconds, in t);
            Assert.AreEqual(0f, done.TiltDegrees, 1e-4f);
            Assert.AreEqual(0f, done.SinkMetres, 1e-4f);
            Assert.AreEqual(1f, done.EmberBoost, 1e-4f);
            Assert.IsFalse(done.Broken);
            Assert.IsFalse(EffigyBrokenPose.Evaluate(EffigyPosePhase.Upright, 0f, in t).Broken);
        }

        [Test]
        public void BrokenPose_TotalBrokenTimeCoversTheWholeBreakCycle()
        {
            EffigyPoseTuning t = ShippedPose();
            Assert.AreEqual(StaggerTicks, Sim.TicksFromSeconds(t.StaggerSeconds));
            Assert.AreEqual(RiposteTicks, Sim.TicksFromSeconds(t.RiposteSeconds));
            Assert.AreEqual(GetUpTicks, Sim.TicksFromSeconds(t.GetUpSeconds));
            Assert.AreEqual(228, StaggerTicks + RiposteTicks + GetUpTicks, "0.6 + 2.4 + 0.8 s = the ticks the effigy reads as broken");
        }

        /// <summary>
        /// The reason the tilt is 22°: a 2.35 m stack tipped 20.5° about a pivot 0.3 m in front of its base moves its crown
        /// ~0.85 m — roughly a third of its own height — so the break reads at 1080p even at the ~90–150 px character size
        /// critic cycle 1 measured. This is the arithmetic behind that claim; the PlayMode test measures the real transform.
        /// </summary>
        [Test]
        public void BrokenPose_HeldTiltMovesTheCrownFarEnoughToReadAt1080p()
        {
            EffigyPoseTuning t = ShippedPose();
            const float crownHeight = 2.35f;
            const float pivotForward = 0.3f;
            float rad = t.MinimumBrokenTiltDegrees * Mathf.Deg2Rad;
            float relY = crownHeight, relZ = -pivotForward;
            float y = relY * Mathf.Cos(rad) - relZ * Mathf.Sin(rad) - t.SinkMetres;
            float z = relY * Mathf.Sin(rad) + relZ * Mathf.Cos(rad) + pivotForward;
            float travel = Mathf.Sqrt((y - crownHeight) * (y - crownHeight) + z * z);
            Assert.Greater(travel, 0.5f, "crown travel at the minimum held tilt was only " + travel.ToString("0.00") + " m");
            Assert.Greater(z, 0.5f, "and most of it is lateral, toward the player");
        }
    }
}
