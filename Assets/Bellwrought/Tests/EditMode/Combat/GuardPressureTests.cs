// QA_MATRIX E07 (GuardPressureTests) + A3 EM_Guard_Pressure (updated to D-009 flat pressure) / EM_Guard_BreakAtZeroStamina:
// stamina damage = guardPressure / weapon.GuardStability, health 20% residual, counter window opens; stamina reaching 0
// on a guarded hit → GuardBroken, GuardBreak for 1.15 s, buffer cleared, no re-guard inside the break.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class GuardPressureTests
    {
        [Test]
        public void FlatStaminaDamage_GuardBreakAtZero()
        {
            EM_Guard_Pressure();
            EM_Guard_BreakAtZeroStamina();
        }

        [Test]
        public void EM_Guard_Pressure()
        {
            Check(WeaponId.VigilBlade, 1.00f);
            Check(WeaponId.GraveMaul, 1.10f);
            Check(WeaponId.ThornGlaive, 0.82f);
        }

        private static void Check(WeaponId weapon, float stability)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.pressure", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, TestAttacks.Cover);
                h.Input.Press(PlayerAction.Guard, 1);
                boss.BeginAttack(bite, 1); // contact tick 13 > press + 8: an ordinary guard
                h.Step(13);
                Assert.AreEqual(1, h.Events.Guarded.Count, weapon + ": guarded once");
                Assert.AreEqual(4.8f, h.Events.Guarded[0].HealthDamage, 1e-3f, weapon + ": 24 × 20% residual");
                Assert.AreEqual(20f / stability, h.Events.Guarded[0].StaminaDamage, 1e-3f, weapon + ": flat pressure / stability");
                Assert.AreEqual(100f - 20f / stability, h.Resources.Stamina, 1e-3f);
                Assert.AreEqual(95.2f, h.Resources.Health, 1e-3f);
                Assert.IsTrue(h.Events.Guarded[0].CounterWindowOpened);
                Assert.IsTrue(h.State.CounterWindowOpen, "counter window opens on a guarded hit");
                Assert.AreEqual(PlayerState.GuardImpact, h.State.State);
                Assert.AreEqual(0, h.Events.Landed.Count);
            }
        }

        [Test]
        public void EM_Guard_BreakAtZeroStamina()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 15f, 0f, 3, 0);
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.pressure", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, TestAttacks.Cover);
                h.Input.Press(PlayerAction.Guard, 1);
                boss.BeginAttack(bite, 1);
                h.Input.Press(PlayerAction.Utility, 12); // buffered (10 ticks) and not admitted by GuardLoop: the break must drop it
                h.Step(12);
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Utility));
                h.Step(1);
                Assert.AreEqual(1, h.Events.GuardBroken.Count, "stamina 17 - 20 → 0 → GuardBroken");
                Assert.AreEqual(1, h.Events.Guarded.Count);
                Assert.IsFalse(h.Events.Guarded[0].CounterWindowOpened, "no counter window on a break");
                Assert.AreEqual(PlayerState.GuardBreak, h.State.State);
                Assert.AreEqual(0f, h.Resources.Stamina);
                Assert.IsTrue(h.Resources.IsExhausted);
                Assert.AreEqual(0, h.Player.Buffer.Count, "buffer cleared at GuardBreak entry");
                Assert.IsFalse(h.State.CounterWindowOpen);
                long entered = h.Tick;
                h.Input.Press(PlayerAction.Guard, entered + 20); // re-press inside the break is ignored
                h.Step(68);
                Assert.AreEqual(PlayerState.GuardBreak, h.State.State, "GuardBreak lasts 1.15 s = 69 ticks");
                Assert.AreEqual(1, h.Events.CountState(PlayerState.GuardEnter), "no re-guard inside the break");
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                Assert.AreEqual(entered + 69, h.Tick);
            }
        }
    }
}
