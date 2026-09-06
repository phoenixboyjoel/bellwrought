// QA_MATRIX E10 (TollTests) + A3 EM_Toll_*: gains and caps (perfect guard once per instance, close-call cooldown and
// per-instance cap, light chain void when damaged, recovery heavy once per instance, total ≤ 100), 8 s passivity decay
// to the 25 floor (not in Practice), no gain while the director forbids it (Intro/PhaseTransition) or Toll is frozen.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class TollTests
    {
        [Test]
        public void GainCaps_OncePerInstance_NoGainInIntroTransitionDeath()
        {
            EM_Toll_CapsAndOncePerInstance();
            EM_Toll_DecayAndFloor();
            EM_Toll_NoGainDuringIntroTransition();
            EM_Toll_SeedPoolsArePublished();
        }

        [Test]
        public void EM_Toll_SeedPoolsArePublished()
        {
            // Critic cycle 1 defect 4 / critic 2 E15: the scenario seeded toll = 100 through SetPools, which wrote the
            // field without publishing, so the HUD ring and the analysis ledger read 0 for 1316 ticks and the Weapon Art
            // fired from an apparently empty ring. Seeding a pool is a state change and must reach every event-only reader.
            using (CombatHarness h = new CombatHarness())
            {
                h.Bus.Flush();
                h.Events.Clear();
                h.Resources.SetPools(80f, 55f, 100f, 2, 0);
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.Toll.Count, "SetPools publishes TollChanged");
                Assert.AreEqual(100f, h.Events.Toll[0].Current, 1e-4f);
                Assert.AreEqual(1, h.Events.Stamina.Count, "SetPools publishes StaminaChanged");
                Assert.AreEqual(55f, h.Events.Stamina[0].Current, 1e-4f);
                Assert.AreEqual(StaminaSource.Reset, h.Events.Stamina[0].Source);
                Assert.AreEqual(1, h.Events.Health.Count, "SetPools publishes HealthChanged");
                Assert.AreEqual(80f, h.Events.Health[0].Current, 1e-4f);
                Assert.AreEqual(HealthSource.Reset, h.Events.Health[0].Source);
            }
        }

        [Test]
        public void EM_Toll_CapsAndOncePerInstance()
        {
            // perfect guard on the same instance twice → +14 once (through the resolver)
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition multi = TestAttacks.Boss("test.multi", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.10f, 0.20f, 0.5f, TestAttacks.Cover,
                    true, 24f, 0f, false, true);
                h.Resolver.RegisterAttack(multi);
                h.Input.Press(PlayerAction.Guard, 1);
                h.Step(3);
                HitRequest a = h.RequestOnPlayer(boss, multi, 1);
                h.Resolver.Resolve(in a, multi, 0);
                HitRequest b = h.RequestOnPlayer(boss, multi, 1);
                h.Resolver.Resolve(in b, multi, 0);
                h.Bus.Flush();
                Assert.AreEqual(14f, h.Resources.Toll, 1e-4f, "perfect guard Toll once per instance");
                Assert.AreEqual(1, h.Events.Toll.Count);
                Assert.AreEqual(TollSource.PerfectGuard, h.Events.Toll[0].Source);
            }
            using (CombatHarness h = new CombatHarness())
            {
                PlayerResources r = h.Resources;
                AttackInstanceId inst = AttackInstanceId.Mint(new CombatantId(2), 1);
                AttackInstanceId other = AttackInstanceId.Mint(new CombatantId(2), 2);
                // close calls: +2, then a 1.5 s cooldown, at most 3 per instance
                Assert.AreEqual(2f, r.OnCloseCall(inst, 100), 1e-4f);
                Assert.AreEqual(0f, r.OnCloseCall(inst, 101), 1e-4f, "cooldown");
                Assert.AreEqual(0f, r.OnCloseCall(other, 150), 1e-4f, "cooldown is global");
                Assert.AreEqual(2f, r.OnCloseCall(inst, 200), 1e-4f);
                Assert.AreEqual(2f, r.OnCloseCall(inst, 300), 1e-4f);
                Assert.AreEqual(0f, r.OnCloseCall(inst, 400), 1e-4f, "max 3 per instance");
                Assert.AreEqual(2f, r.OnCloseCall(other, 500), 1e-4f, "another instance still grants");
                Assert.AreEqual(8f, r.Toll, 1e-4f);
                // light chain with damage taken → 0; clean chain → +8
                AttackDefinition l1 = h.Catalog.Find("vigil.light1"), l2 = h.Catalog.Find("vigil.light2"), l3 = h.Catalog.Find("vigil.light3");
                HitContext ctx = new HitContext(600, other, new CombatantId(2), h.Player.Id, 0, 0f, HurtZone.Body, SurfaceFamily.Cloth, ContactBand.Blade, Vector3.zero, Vector3.back, 0);
                r.NoteChainStarted();
                r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 1), false, 600);
                r.OnOwnHitLanded(l2, AttackInstanceId.Mint(h.Player.Id, 2), false, 620);
                r.ApplyHealthDamage(5f, in ctx);
                r.OnOwnHitLanded(l3, AttackInstanceId.Mint(h.Player.Id, 3), false, 640);
                Assert.AreEqual(0f, r.NoteChainCompleted(650), 1e-4f, "damage taken voids the chain Toll");
                r.NoteChainStarted();
                r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 4), false, 700);
                r.OnOwnHitLanded(l2, AttackInstanceId.Mint(h.Player.Id, 5), false, 720);
                r.OnOwnHitLanded(l3, AttackInstanceId.Mint(h.Player.Id, 6), false, 740);
                Assert.AreEqual(8f, r.NoteChainCompleted(750), 1e-4f, "L1→L3 landed, no damage: +8");
                r.NoteChainStarted();
                r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 7), false, 800);
                r.OnOwnHitLanded(l3, AttackInstanceId.Mint(h.Player.Id, 8), false, 840);
                Assert.AreEqual(0f, r.NoteChainCompleted(850), 1e-4f, "L2 missed: no chain Toll");
                // heavy on a recovering boss: +8 once per instance
                AttackDefinition heavy = h.Catalog.Find("vigil.heavy");
                AttackInstanceId hi = AttackInstanceId.Mint(h.Player.Id, 9);
                Assert.AreEqual(8f, r.OnOwnHitLanded(heavy, hi, true, 900), 1e-4f);
                Assert.AreEqual(0f, r.OnOwnHitLanded(heavy, hi, true, 901), 1e-4f, "same instance: once");
                Assert.AreEqual(0f, r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 10), true, 902), 1e-4f, "lights do not grant the recovery bonus");
                // dodge follow-up: attack ≤ 1.0 s after a clean dodge, once
                r.OnCleanDodge(other, 1000);
                Assert.AreEqual(6f, r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 11), false, 1030), 1e-4f);
                Assert.AreEqual(0f, r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 12), false, 1040), 1e-4f, "follow-up granted once per dodge");
                r.OnCleanDodge(other, 1100);
                Assert.AreEqual(0f, r.OnOwnHitLanded(l1, AttackInstanceId.Mint(h.Player.Id, 13), false, 1161), 1e-4f, "61 ticks later: window closed");
                Assert.AreEqual(30f, r.Toll, 1e-4f);
                // never above 100
                r.SetPools(100f, 100f, 95f, 3, 1200);
                Assert.AreEqual(5f, r.OnBreakCaused(other, 1200), 1e-4f, "Break +20 clamped to the 100 cap: 5 granted");
                Assert.AreEqual(100f, r.Toll);
                Assert.IsTrue(r.CanAffordArt);
            }
        }

        [Test]
        public void EM_Toll_DecayAndFloor()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 100f, 60f, 3, 0);
                h.Bus.Flush(); h.Events.Clear(); // the seed publishes a TollSource.Practice event (fix wave 2); this test reads the decay one
                h.Step(479);
                Assert.AreEqual(60f, h.Resources.Toll, 1e-4f, "no decay before 8 s of passivity");
                h.Step(1);
                Assert.AreEqual(60f - 5f / 60f, h.Resources.Toll, 1e-4f, "5/s decay from tick 480");
                Assert.AreEqual(TollSource.Decay, h.Events.Toll[0].Source);
                h.Step(420);
                Assert.AreEqual(25f, h.Resources.Toll, 1e-3f, "decays to the 25 floor");
                h.Step(100);
                Assert.AreEqual(25f, h.Resources.Toll, 1e-4f, "never below the floor");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.IsPractice = true;
                h.Resources.SetPools(100f, 100f, 60f, 3, 0);
                h.Step(1000);
                Assert.AreEqual(60f, h.Resources.Toll, 1e-4f, "Practice: no passive decay");
            }
        }

        [Test]
        public void EM_Toll_NoGainDuringIntroTransition()
        {
            using (CombatHarness h = new CombatHarness())
            {
                TestDirector director = new TestDirector { TollGain = false };
                h.Resolver.Director = director;
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.pg", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                h.Input.Press(PlayerAction.Guard, 10);
                boss.BeginAttack(bite, 4); // contact 16 = press + 6: perfect
                h.Step(20);
                Assert.AreEqual(1, h.Events.PerfectGuarded.Count);
                Assert.AreEqual(0f, h.Events.PerfectGuarded[0].TollGained, "director forbids Toll gain");
                Assert.AreEqual(0f, h.Resources.Toll);
                Assert.AreEqual(0, h.Events.Toll.Count);
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.State.EnterVictory();
                Assert.IsTrue(h.Resources.TollFrozen);
                Assert.AreEqual(0f, h.Resources.OnBreakCaused(AttackInstanceId.Mint(h.Player.Id, 1), 5), "frozen Toll (Victory) gains nothing");
                h.State.EndVictory();
                Assert.AreEqual(20f, h.Resources.OnBreakCaused(AttackInstanceId.Mint(h.Player.Id, 2), 6), 1e-4f);
            }
        }
    }
}
