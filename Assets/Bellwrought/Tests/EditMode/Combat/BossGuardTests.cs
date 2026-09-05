// D-009 boss guard meters through the resolver (B5 report risks 3/5): a frontal guardable player hit on an IBossGuard target
// drains the meter by the class table (light 10 / heavy 30 / charged 45 / shove 40 / guard-counter 35), lands the residual
// 20% health, applies no Break and no reaction, and publishes Guarded; the meter reaching 0 → OnGuardBroken + GuardBroken;
// rear hits and broken guards take full damage.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class BossGuardTests
    {
        private static HitRequest Player(CombatHarness h, DummyTarget target, AttackDefinition def, uint seq)
        {
            return TestAttacks.Request(AttackInstanceId.Mint(h.Player.Id, seq), h.Player.Id, target.Id, def, h.Tick, new Vector3(0f, 1f, 1.65f), Vector3.back);
        }

        [Test]
        public void EM_BossGuard_FrontalHitDrainsMeterByClass_NotHealthOrBreak()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                boss.GuardActive = true;
                boss.GuardMeterValue = 200f; // room for the whole class table (10 + 30 + 45 + 40 + 35 = 160)
                AttackDefinition l1 = h.Catalog.Find("vigil.light1");
                HitRequest req = Player(h, boss, l1, 1);
                Assert.AreEqual(HitOutcome.Guarded, h.Resolver.Resolve(in req, l1, 0));
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.Guarded.Count);
                Assert.AreEqual(0, h.Events.Landed.Count, "no HitLanded through a holding guard");
                Assert.AreEqual(22f * 0.20f, h.Events.Guarded[0].HealthDamage, 1e-3f, "20% residual");
                Assert.AreEqual(10f, h.Events.Guarded[0].StaminaDamage, 1e-4f, "light class = 10 guard damage");
                Assert.IsFalse(h.Events.Guarded[0].CounterWindowOpened);
                Assert.AreEqual(1000f - 4.4f, boss.Health, 1e-3f);
                Assert.AreEqual(190f, boss.GuardMeterValue, 1e-4f);
                Assert.AreEqual(0, boss.BreakCalls, "no Break intake while the guard holds");
                Assert.AreEqual(0, boss.ReactionCalls, "no reaction while the guard holds");
                Assert.AreEqual(0, h.Events.GuardBroken.Count);
                Assert.AreEqual(1, h.Resolver.HitsGuarded);
                // the rest of the D-009 table
                Check(h, boss, "vigil.heavy", 30f, 2);
                Check(h, boss, "vigil.charged", 45f, 3);
                Check(h, boss, "vigil.utility", 40f, 4);
                Check(h, boss, "vigil.counter", 35f, 5);
                Assert.AreEqual(200f - 160f, boss.GuardMeterValue, 1e-3f, "light 10 + heavy 30 + charged 45 + shove 40 + guard-counter 35");
                Assert.AreEqual(0, h.Events.GuardBroken.Count);
                Assert.AreEqual(0, h.Events.Landed.Count);
                Assert.AreEqual(5, h.Resolver.HitsGuarded);
            }
        }

        private static void Check(CombatHarness h, DummyTarget boss, string id, float expectedGuardDamage, uint seq)
        {
            AttackDefinition d = h.Catalog.Find(id);
            float before = boss.GuardMeterValue;
            HitRequest req = Player(h, boss, d, seq);
            h.Resolver.Resolve(in req, d, 0);
            h.Bus.Flush();
            Guarded g = h.Events.Guarded[h.Events.Guarded.Count - 1];
            float expectedApplied = before < expectedGuardDamage ? before : expectedGuardDamage;
            Assert.AreEqual(expectedApplied, g.StaminaDamage, 1e-4f, id + ": D-009 class value (clamped to the meter)");
        }

        [Test]
        public void EM_BossGuard_BreaksAtZero_ThenTakesFullDamage()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                boss.GuardActive = true;
                boss.GuardMeterValue = 25f;
                AttackDefinition l1 = h.Catalog.Find("vigil.light1");
                for (uint i = 1; i <= 2; i++)
                {
                    HitRequest r = Player(h, boss, l1, i);
                    Assert.AreEqual(HitOutcome.Guarded, h.Resolver.Resolve(in r, l1, 0));
                }
                Assert.AreEqual(5f, boss.GuardMeterValue, 1e-4f);
                HitRequest breaking = Player(h, boss, l1, 3);
                Assert.AreEqual(HitOutcome.Guarded, h.Resolver.Resolve(in breaking, l1, 0), "the breaking hit is still a guarded hit");
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.GuardBroken.Count);
                Assert.AreEqual(boss.Id, h.Events.GuardBroken[0].Target);
                Assert.AreEqual(1, boss.GuardBrokenCalls);
                Assert.IsFalse(boss.GuardActive, "the owner dropped its guard in OnGuardBroken");
                Assert.AreEqual(5f, h.Events.Guarded[2].StaminaDamage, 1e-4f, "clamped to the remaining meter");
                HitRequest full = Player(h, boss, l1, 4);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in full, l1, 0), "broken guard: ordinary hit");
                h.Bus.Flush();
                Assert.AreEqual(22f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.AreEqual(18f, h.Events.Landed[0].BreakDamage, 1e-3f, "Break flows again");
                Assert.AreEqual(1, boss.ReactionCalls);
            }
        }

        [Test]
        public void EM_BossGuard_RearHitBypasses_AndUnguardableIgnoresTheMeter()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 2f), 0f, true); // facing away from the player
                boss.GuardActive = true;
                AttackDefinition l1 = h.Catalog.Find("vigil.light1");
                HitRequest rear = Player(h, boss, l1, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in rear, l1, 0), "rear of a guarding boss");
                h.Bus.Flush();
                Assert.AreEqual(22f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.AreEqual(110f, boss.GuardMeterValue, "meter untouched");
                Assert.AreEqual(0, boss.GuardDamageCalls);
            }
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                boss.GuardActive = true;
                ScriptedAttacker other = h.AddAttacker(new Vector3(0f, 0f, -2f), 0f);
                other.Team = Team.Player;
                AttackDefinition slam = h.MakeBossAttack("test.slam", 30f, 0f, DeflectableBy.None, InterruptClass.Heavy, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                HitRequest req = TestAttacks.Request(AttackInstanceId.Mint(other.Id, 1), other.Id, boss.Id, slam, h.Tick, new Vector3(0f, 1f, 1.65f), Vector3.back);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, slam, 0), "unguardable attacks ignore the guard meter");
                Assert.AreEqual(0, boss.GuardDamageCalls);
            }
        }
    }
}
