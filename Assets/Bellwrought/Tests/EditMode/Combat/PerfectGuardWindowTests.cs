// QA_MATRIX E08 (PerfectGuardWindowTests) + A3 EM_PerfectGuard_*: press at P → contact P+8 perfect, P+9 normal; contact at
// P−2 perfect (late grace by input timestamp), P−3 normal; a held re-press never reopens the window; once per instance;
// the 2-tick deferral emits HitContact at T and HitLanded at T+2 (or PerfectGuarded stamped at the press tick).
using System;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class PerfectGuardWindowTests
    {
        [Test]
        public void TimestampBoundaries()
        {
            EM_PerfectGuard_TimestampBoundaries();
            EM_PerfectGuard_OncePerInstance();
            EM_PerfectGuard_DeferredFinalize();
        }

        [Test]
        public void EM_PerfectGuard_TimestampBoundaries()
        {
            Assert.AreEqual("perfect", Outcome(20, 28), "contact at press + 8 ticks (0.13 s)");
            Assert.AreEqual("guarded", Outcome(20, 29), "contact at press + 9 ticks");
            Assert.AreEqual("perfect", Outcome(20, 18), "contact 2 ticks before the press: late grace");
            Assert.AreEqual("hit", Outcome(20, 17), "contact 3 ticks before the press: finalized before the press");
            Assert.AreEqual("hit", Outcome(20, 28, -1, true), "a rear contact inside the window is not a perfect guard");
            // held guard, re-pressed without release: the window is not reopened
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = Bite(h);
                h.Input.Press(PlayerAction.Guard, 20);
                h.Input.Press(PlayerAction.Guard, 30); // no release between the presses
                boss.BeginAttack(bite, 40 - 12);
                h.Step(50);
                Assert.AreEqual(1, h.Events.Guarded.Count, "re-press without release: ordinary guard");
                Assert.AreEqual(0, h.Events.PerfectGuarded.Count);
            }
        }

        [Test]
        public void EM_PerfectGuard_LatePressByTimestamp()
        {
            // press timestamped at C−1 but observed at C+1 (a slow frame): perfect, because the buffer keeps the press tick
            Assert.AreEqual("perfect", Outcome(29, 30, 31));
            // press timestamped at C−8 (the window edge) observed at C+1: still perfect
            Assert.AreEqual("perfect", Outcome(22, 30, 31));
            // observed at C+2: the state machine accepts the press before the resolver finalizes that tick → perfect
            Assert.AreEqual("perfect", Outcome(29, 30, 32));
            // observed at C+3: the deferred hit was finalized at C+2 → hit (the grace is bounded by the 2-tick deferral)
            Assert.AreEqual("hit", Outcome(29, 30, 33));
        }

        [Test]
        public void EM_PerfectGuard_OncePerInstance()
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition multi = TestAttacks.Boss("test.multi", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.10f, 0.20f, 0.5f, TestAttacks.Cover,
                    true, 24f, 0f, false, true);
                h.Resolver.RegisterAttack(multi);
                h.Input.Press(PlayerAction.Guard, 1);
                h.Step(3); // GuardLoop, press tick 1, contact at tick 3 inside the window
                HitRequest first = h.RequestOnPlayer(boss, multi, 9);
                Assert.AreEqual(HitOutcome.PerfectGuarded, h.Resolver.Resolve(in first, multi, 0));
                HitRequest second = h.RequestOnPlayer(boss, multi, 9); // same instance
                Assert.AreEqual(HitOutcome.Guarded, h.Resolver.Resolve(in second, multi, 0), "second contact of the same instance is an ordinary guard");
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.PerfectGuarded.Count);
                Assert.AreEqual(1, h.Events.Guarded.Count);
                Assert.AreEqual(14f, h.Events.PerfectGuarded[0].TollGained, 1e-4f, "Toll +14 for a Light attack");
                Assert.AreEqual(24f, h.Events.PerfectGuarded[0].BreakDealt, 1e-4f, "deflectable: attacker takes perfectGuardBreakDamage");
                Assert.AreEqual(24f, boss.BreakMeter, 1e-4f);
                Assert.AreEqual(14f, h.Resources.Toll, 1e-4f, "once per instance");
                Assert.AreEqual(PlayerState.Deflect, h.State.State);
            }
        }

        [Test]
        public void EM_PerfectGuard_DeferredFinalize()
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = Bite(h);
                boss.BeginAttack(bite, 8); // contact at tick 20, no guard press
                h.Step(20);
                Assert.AreEqual(1, h.Events.Contacts.Count, "HitContact is immediate");
                Assert.AreEqual(20, h.Events.Contacts[0].Tick);
                Assert.AreEqual(0, h.Events.Landed.Count);
                Assert.AreEqual(1, h.Resolver.PendingCount);
                h.Step(1);
                Assert.AreEqual(0, h.Events.Landed.Count, "still deferred at T+1");
                h.Step(1);
                Assert.AreEqual(1, h.Events.Landed.Count, "finalized at T+2");
                Assert.AreEqual(22, h.Events.Landed[0].Tick);
                Assert.AreEqual(0, h.Resolver.PendingCount);
                Assert.AreEqual(76f, h.Resources.Health, 1e-3f);
            }
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = Bite(h);
                boss.BeginAttack(bite, 8);       // contact at tick 20
                h.Input.Press(PlayerAction.Guard, 21); // press one tick after the contact
                h.Step(21);
                Assert.AreEqual(1, h.Events.PerfectGuarded.Count, "press at T+1 turns the pending hit into a perfect guard");
                Assert.AreEqual(21, h.Events.PerfectGuarded[0].Tick, "stamped at the press tick");
                Assert.AreEqual(20, h.Events.Contacts[0].Tick, "contact stays at T");
                Assert.AreEqual(0, h.Events.Landed.Count);
                Assert.AreEqual(100f, h.Resources.Health);
                h.Step(5);
                Assert.AreEqual(0, h.Events.Landed.Count, "nothing finalizes later");
            }
        }

        private static AttackDefinition Bite(CombatHarness h)
        {
            return h.MakeBossAttack("test.pg", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
        }

        /// <summary>One contact at <paramref name="contact"/>; guard press timestamped <paramref name="press"/> (observed at <paramref name="observed"/> or the press tick). Returns the outcome by event.</summary>
        private static string Outcome(long press, long contact, long observed = -1, bool rear = false)
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(rear ? new Vector3(0f, 0f, -2f) : new Vector3(0f, 0f, 2f), rear ? 0f : 180f);
                AttackDefinition bite = Bite(h);
                h.Input.Press(PlayerAction.Guard, observed < 0 ? press : observed, press);
                boss.BeginAttack(bite, contact - 12);
                h.Step((int)Math.Max(contact, Math.Max(press, observed)) + 10);
                Assert.AreEqual(1, h.Events.Contacts.Count, "one contact");
                Assert.AreEqual(contact, h.Events.Contacts[0].Tick);
                if (h.Events.PerfectGuarded.Count == 1 && h.Events.Guarded.Count == 0 && h.Events.Landed.Count == 0) return "perfect";
                if (h.Events.Guarded.Count == 1 && h.Events.PerfectGuarded.Count == 0 && h.Events.Landed.Count == 0) return "guarded";
                if (h.Events.Landed.Count == 1 && h.Events.PerfectGuarded.Count == 0 && h.Events.Guarded.Count == 0) return "hit";
                return "ambiguous: perfect " + h.Events.PerfectGuarded.Count + " guarded " + h.Events.Guarded.Count + " landed " + h.Events.Landed.Count;
            }
        }
    }
}
