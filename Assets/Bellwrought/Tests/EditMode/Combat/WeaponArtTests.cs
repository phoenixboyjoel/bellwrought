// QA_MATRIX E11 (WeaponArtTests) + A3 EM_WeaponArt_*: Toll 100 gate (99 refused, 100 costs all), Reaping Passage parts gated
// by hits (miss → recover, hit → next part, one hit per part), Answering Cut auto-deflects the first frontal deflectable
// instance (rear hits land, timeout cut after 1.0 s).
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class WeaponArtTests
    {
        [Test]
        public void CostsAll100_RequiresFull()
        {
            EM_WeaponArt_CostAndGate();
            EM_WeaponArt_ReapingPassageGating();
            EM_WeaponArt_AnsweringCutAutoDeflect();
        }

        [Test]
        public void EM_WeaponArt_CostAndGate()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 100f, 99f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Step(1);
                Assert.AreEqual(1, h.Events.Refused.Count);
                Assert.AreEqual(PlayerAction.WeaponArt, h.Events.Refused[0].Action);
                Assert.AreEqual(RefusalReason.NoToll, h.Events.Refused[0].Reason);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                Assert.AreEqual(99f, h.Resources.Toll);
                Assert.AreEqual(0, h.Events.ArtStarted.Count);
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Bus.Flush(); h.Events.Clear(); // the seed publishes a TollSource.Practice event (fix wave 2); this test reads the Art cost one
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Step(1);
                Assert.AreEqual(0, h.Events.Refused.Count);
                Assert.AreEqual(1, h.Events.ArtStarted.Count);
                Assert.AreEqual(WeaponId.VigilBlade, h.Events.ArtStarted[0].Weapon);
                Assert.AreEqual(0f, h.Resources.Toll, "Weapon Art costs all 100");
                Assert.AreEqual(TollSource.WeaponArt, h.Events.Toll[0].Source);
                Assert.AreEqual(100f, h.Events.Toll[0].Previous);
                Assert.AreEqual(PlayerState.ArtVigilStance, h.State.State);
            }
        }

        [Test]
        public void EM_WeaponArt_ReapingPassageGating()
        {
            // miss: part1 → Missed → ArtGlaiveRecover (0.70 s) → Locomotion; no part2
            using (CombatHarness h = new CombatHarness(WeaponId.ThornGlaive))
            {
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.ArtGlaivePart1, h.State.State);
                Assert.AreEqual(100f - 38f, h.Resources.Stamina, 1e-3f, "38 stamina at entry");
                Assert.AreEqual(0f, h.Resources.Toll);
                h.Step(26); // part1 recovery 0.44 s = 26 ticks
                Assert.AreEqual(PlayerState.ArtGlaiveRecover, h.State.State);
                Assert.AreEqual(1, h.Events.ArtResolved.Count);
                Assert.AreEqual(WeaponArtResult.Missed, h.Events.ArtResolved[0].Result);
                Assert.IsFalse(h.Events.EnteredState(PlayerState.ArtGlaivePart2));
                h.Step(41);
                Assert.AreEqual(PlayerState.ArtGlaiveRecover, h.State.State, "recover lasts 0.70 s = 42 ticks");
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
            }
            // hits: part1 → part2 → part3, one hit on the boss per part, three distinct instances
            using (CombatHarness h = new CombatHarness(WeaponId.ThornGlaive))
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 1.5f), 180f, true);
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Step(150);
                // part1 is a straight thrust at the dummy: it lands and unlocks part2. Parts 2/3 are wide sweeps over
                // synthesized placeholder tracks (D-006 stand-in); whether part3 also lands is geometry the baked tracks
                // will settle, so the gate is asserted as "one landed hit per part that reported a hit, nothing else".
                Assert.IsTrue(h.Events.EnteredState(PlayerState.ArtGlaivePart2), "part1 landed → part2");
                Assert.AreEqual(WeaponArtResult.Part1, h.Events.ArtResolved[0].Result);
                Assert.GreaterOrEqual(h.Events.ArtResolved.Count, 2);
                int partsLanded = 0;
                for (int i = 0; i < h.Events.ArtResolved.Count; i++)
                {
                    WeaponArtResult r = h.Events.ArtResolved[i].Result;
                    if (r == WeaponArtResult.Part1 || r == WeaponArtResult.Part2 || r == WeaponArtResult.Part3) partsLanded++;
                    else Assert.AreEqual(WeaponArtResult.Missed, r, "a part either lands or misses");
                }
                Assert.AreEqual(partsLanded, h.Events.Landed.Count, "each part hits the boss exactly once");
                Assert.AreEqual(partsLanded, boss.HealthDamageCalls);
                for (int i = 1; i < h.Events.Landed.Count; i++) Assert.AreNotEqual(h.Events.Landed[i - 1].Instance, h.Events.Landed[i].Instance, "one instance per part");
                Assert.IsTrue(h.Events.EnteredState(PlayerState.ArtGlaivePart3) || h.Events.EnteredState(PlayerState.ArtGlaiveRecover), "part2 either chained or recovered");
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
            }
        }

        [Test]
        public void EM_WeaponArt_AnsweringCutAutoDeflect()
        {
            // frontal deflectable instance during the stance → PerfectGuarded + DeflectCut, attacker takes perfectGuardBreak
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                boss.BeginAttack(bite, 8); // contact at tick 20, inside the 1.0 s stance
                h.Step(25);
                Assert.AreEqual(1, h.Events.PerfectGuarded.Count);
                Assert.AreEqual(PlayerState.ArtVigilDeflectCut, h.State.State);
                Assert.AreEqual(WeaponArtResult.Deflected, h.Events.ArtResolved[0].Result);
                Assert.AreEqual(24f, boss.BreakMeter, 1e-4f, "deflected attacker takes the Break damage");
                Assert.AreEqual(100f, h.Resources.Health);
                Assert.AreEqual(0, h.Events.Landed.Count);
            }
            // rear instance → lands (the stance has no invulnerability), art resolved Missed, HurtLight
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, -2f), 0f);
                AttackDefinition bite = h.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                boss.BeginAttack(bite, 8);
                h.Step(25);
                Assert.AreEqual(0, h.Events.PerfectGuarded.Count);
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(WeaponArtResult.Missed, h.Events.ArtResolved[0].Result);
                Assert.AreEqual(PlayerState.HurtLight, h.State.State);
                Assert.AreEqual(76f, h.Resources.Health, 1e-3f);
            }
            // an undeflectable frontal instance is not auto-deflected either
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition slam = h.MakeBossAttack("test.slam", 24f, 20f, DeflectableBy.None, InterruptClass.Heavy, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                boss.BeginAttack(slam, 8);
                h.Step(25);
                Assert.AreEqual(0, h.Events.PerfectGuarded.Count, "DeflectableBy.None: no auto-deflect");
                Assert.AreEqual(1, h.Events.Landed.Count);
            }
            // timeout → TimeoutCut at 1.0 s
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Step(60);
                Assert.AreEqual(PlayerState.ArtVigilStance, h.State.State);
                h.Step(1);
                Assert.AreEqual(PlayerState.ArtVigilTimeoutCut, h.State.State);
                Assert.AreEqual(WeaponArtResult.Timeout, h.Events.ArtResolved[0].Result);
            }
        }
    }
}
