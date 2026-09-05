// Bellwrought.Tests.EditMode.Bosses — Break ("posture") math against BALANCE.md values (§4 delay 3.0 s, punish 2.0–3.5 s;
// §7 Morrowfang 255 / 30 per s / 2.4 s / head 1.15× first 1.4 s) and the D-009 guard class table on the effigy's guard meter.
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
    public sealed class BreakMathTests
    {
        [Test]
        public void Apply_AccumulatesToThreshold_CrossesExactlyOnce_ThenLocksOut()
        {
            BreakMeterModel m = new BreakMeterModel(BossTestData.EffigyBreak());
            bool crossed;
            Assert.AreEqual(100f, m.Apply(100f, 10, out crossed)); Assert.IsFalse(crossed);
            Assert.AreEqual(100f, m.Apply(100f, 20, out crossed)); Assert.IsFalse(crossed);
            Assert.IsTrue(m.HasContributed);
            Assert.AreEqual(55f, m.Apply(100f, 30, out crossed), 1e-4f, "only the room to the threshold is applied");
            Assert.IsTrue(crossed, "threshold crossed exactly here");
            Assert.AreEqual(255f, m.Meter);
            Assert.AreEqual(1, m.BreakCount);
            Assert.IsTrue(m.Locked, "no chain-Break until the riposte completes (spec §12.7)");
            Assert.AreEqual(0f, m.Apply(50f, 31, out crossed));
            Assert.IsFalse(crossed);
            Assert.AreEqual(1, m.BreakCount);
        }

        [Test]
        public void Recovery_StartsAfter3Seconds_At30PerSecond()
        {
            BreakMeterModel m = new BreakMeterModel(BossTestData.EffigyBreak());
            bool crossed;
            m.Apply(60f, 100, out crossed);
            int delay = Sim.TicksFromSeconds(3.0f);
            Assert.AreEqual(180, delay, "BALANCE §4: 3.0 s = 180 ticks");
            for (long t = 101; t < 100 + delay; t++) { m.Tick(t); Assert.AreEqual(60f, m.Meter, "no recovery before the delay (tick " + t + ")"); }
            m.Tick(100 + delay);
            Assert.AreEqual(60f - 0.5f, m.Meter, 1e-4f, "30/s = 0.5 per tick");
            for (long t = 100 + delay + 1; t <= 100 + delay + 119; t++) m.Tick(t);
            Assert.AreEqual(0f, m.Meter, 1e-4f, "60 meter recovers in exactly 2.0 s");
            Assert.AreEqual(0, m.RecoveryDelayRemaining(100 + delay + 200));
        }

        [Test]
        public void NewBreakDamage_ReArmsTheRecoveryDelay()
        {
            BreakMeterModel m = new BreakMeterModel(BossTestData.EffigyBreak());
            bool crossed;
            m.Apply(60f, 0, out crossed);
            for (long t = 1; t <= 200; t++) m.Tick(t);   // recovery ticks 180..200 = 21 × 0.5 → 49.5
            Assert.AreEqual(49.5f, m.Meter, 1e-4f);
            m.Apply(10f, 200, out crossed);
            Assert.AreEqual(59.5f, m.Meter, 1e-4f);
            for (long t = 201; t < 380; t++) { m.Tick(t); }
            Assert.AreEqual(59.5f, m.Meter, 1e-4f, "delay restarted from the new hit: no recovery for 3.0 s");
            m.Tick(380);
            Assert.AreEqual(59.0f, m.Meter, 1e-4f);
        }

        [Test]
        public void Riposte_WeakPointBonusThenReset_PerMorrowfangRow()
        {
            BreakMeterModel m = new BreakMeterModel(BossTestData.MorrowfangBreak());
            bool crossed;
            m.Apply(255f, 500, out crossed);
            Assert.IsTrue(crossed);
            Assert.AreEqual(1f, m.WeakPointHealthMultiplier(500), "no bonus before the window opens (stagger clip)");
            m.BeginRiposte(536);   // after the 0.6 s stagger
            Assert.AreEqual(1.15f, m.WeakPointHealthMultiplier(536), 1e-5f);
            Assert.AreEqual(1.15f, m.WeakPointHealthMultiplier(536 + Sim.TicksFromSeconds(1.4f) - 1), 1e-5f, "1.15× through the first 1.4 s");
            Assert.AreEqual(1f, m.WeakPointHealthMultiplier(536 + Sim.TicksFromSeconds(1.4f)), "back to 1.0 after 1.4 s");
            Assert.IsTrue(m.Locked, "intake stays locked during the window");
            m.EndRiposte(536 + Sim.TicksFromSeconds(2.4f));
            Assert.AreEqual(0f, m.Meter, "meter reset to 0 at window end");
            Assert.IsFalse(m.Locked);
            Assert.IsFalse(m.InRiposte);
            Assert.AreEqual(30f, m.Apply(30f, 700, out crossed), "intake works again after the riposte");
            Assert.IsFalse(crossed);
        }

        [Test]
        public void ExternalLock_FreezesIntakeAndRecovery()
        {
            BreakMeterModel m = new BreakMeterModel(BossTestData.EffigyBreak());
            bool crossed;
            m.Apply(100f, 0, out crossed);
            m.SetExternalLock(true);   // phase floor / transition (SHARED_CONTRACTS §5.2)
            Assert.AreEqual(0f, m.Apply(50f, 1, out crossed));
            for (long t = 1; t <= 400; t++) m.Tick(t);
            Assert.AreEqual(100f, m.Meter, "no recovery while locked");
            m.SetExternalLock(false);
            m.Tick(401);
            Assert.AreEqual(99.5f, m.Meter, 1e-4f, "recovery resumes (delay long expired)");
            m.ResetMeter(401);
            Assert.AreEqual(0f, m.Meter, "BreakCarryPolicy.Reset (Odran)");
        }

        [Test]
        public void EffigyDefinition_DefaultsConvertToBalanceTicks()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                BreakTuning t = def.ToBreakTuning();
                Assert.AreEqual(255f, t.Threshold);
                Assert.AreEqual(180, t.RecoveryDelayTicks, "3.0 s (BALANCE §4)");
                Assert.AreEqual(0.5f, t.RecoveryPerTick, 1e-6f, "30/s");
                Assert.AreEqual(144, t.RiposteTicks, "2.4 s punish window, inside BALANCE §4 [2.0, 3.5]");
                Assert.AreEqual(84, t.RiposteWeakPointTicks, "1.4 s");
                Assert.AreEqual(1.15f, t.RiposteWeakPointHealthMultiplier, 1e-6f);
                List<string> problems = new List<string>();
                Assert.AreEqual(0, def.Validate(problems), string.Join("\n", problems));
                Assert.AreEqual(27, def.guardClassTable.Length, "27 player move ids (BALANCE §6: 9 per weapon)");
                ZoneMultipliers head = def.ZoneMultiplier(HurtZone.Head);
                Assert.AreEqual(1f, head.Health); Assert.AreEqual(1f, head.Break);
                Assert.AreEqual(1f, def.ZoneMultiplier(HurtZone.Crown).Health, "unlisted zones fall back to 1/1");
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void EffigyDefinition_ValidatorRejectsBalanceDrift()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                List<string> problems = new List<string>();
                def.breakProfile.recoveryDelaySeconds = 2.5f;
                def.breakProfile.riposteSeconds = 4.0f;
                def.swingTellSeconds = 0f;
                Assert.AreEqual(3, def.Validate(problems), string.Join("\n", problems));
            }
            finally { Object.DestroyImmediate(def); }
        }

        [Test]
        public void GuardMeter_ClassTable_BreaksAtZero_ThenRefills()
        {
            PracticeEffigyDefinition def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            try
            {
                GuardMeterModel g = new GuardMeterModel(def.ToGuardTuning());
                Assert.AreEqual(110f, g.Max, "Avel guard meter starting value");
                Assert.AreEqual(10f, g.Tuning.DamageFor(GuardDamageClass.Light));
                Assert.AreEqual(30f, g.Tuning.DamageFor(GuardDamageClass.Heavy));
                Assert.AreEqual(45f, g.Tuning.DamageFor(GuardDamageClass.Charged));
                Assert.AreEqual(40f, g.Tuning.DamageFor(GuardDamageClass.Shove));
                Assert.AreEqual(35f, g.Tuning.DamageFor(GuardDamageClass.GuardCounter));
                bool broke;
                for (int i = 0; i < 3; i++) { g.ApplyClass(GuardDamageClass.Heavy, i, out broke); Assert.IsFalse(broke); }
                Assert.AreEqual(20f, g.Meter);
                Assert.AreEqual(20f, g.ApplyClass(GuardDamageClass.Heavy, 3, out broke), "clamped to the remaining meter");
                Assert.IsTrue(broke);
                Assert.IsTrue(g.Broken);
                Assert.AreEqual(0f, g.ApplyClass(GuardDamageClass.Light, 4, out broke), "no meter damage while broken");
                int stagger = Sim.TicksFromSeconds(1.2f);
                for (long t = 4; t < 3 + stagger; t++) { g.Tick(t); Assert.IsTrue(g.Broken, "tick " + t); }
                g.Tick(3 + stagger);
                Assert.IsFalse(g.Broken);
                Assert.AreEqual(110f, g.Meter, "refilled after the guard-broken stagger");
            }
            finally { Object.DestroyImmediate(def); }
        }
    }
}
