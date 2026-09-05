// QA_MATRIX P09 (GuardTests.BlocksFront_FailsRear) + A3 PM_Guard_FrontBlocksRearFails: a scripted boss hit from the front
// on a guarding player → Guarded (health −20%, flat pressure stamina, counter window, GuardImpact); from the rear →
// HitLanded full damage and HurtLight. The committed-state observable reports Guarding without exposing input.
using System.Collections;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class GuardTests
    {
        [UnityTest]
        public IEnumerator BlocksFront_FailsRear()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Guard_FrontBlocksRearFails()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = rig.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, TestAttacks.Cover);
                rig.Input.Press(PlayerAction.Guard, 1);
                rig.Step(3);
                Assert.IsTrue(rig.Core.Combatant.GuardActive, "observable: guard active");
                Assert.AreEqual(PlayerCommittedState.Guarding, rig.Core.Combatant.State);
                Assert.IsTrue(rig.Core.Combatant.IsGuarding);
                boss.BeginAttack(bite, 1); // contact at tick 13: outside the perfect window
                rig.Step(37);
                Assert.AreEqual(1, rig.Events.Guarded.Count, "front: guarded");
                Assert.AreEqual(0, rig.Events.Landed.Count);
                Assert.AreEqual(4.8f, rig.Events.Guarded[0].HealthDamage, 1e-3f, "20% residual of 24");
                Assert.AreEqual(20f, rig.Events.Guarded[0].StaminaDamage, 1e-3f, "flat pressure / Vigil stability 1.0");
                Assert.IsTrue(rig.Events.Guarded[0].CounterWindowOpened);
                Assert.AreEqual(95.2f, rig.Resources.Health, 1e-3f);
                Assert.IsTrue(rig.Events.EnteredState(PlayerState.GuardImpact));
                Assert.AreEqual(1, rig.Events.HitStops.Count, "guarded hit-stop requested");
                Assert.AreEqual(1, rig.Events.Impulses.Count);
                Assert.AreEqual(1, rig.Core.Combatant.GuardStreak4s, "one guard activation in the last 4 s");
            }
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, -2f), 0f);
                AttackDefinition bite = rig.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, TestAttacks.Cover);
                rig.Input.Press(PlayerAction.Guard, 1);
                boss.BeginAttack(bite, 1);
                rig.Step(40);
                Assert.AreEqual(0, rig.Events.Guarded.Count, "rear: the guard fails");
                Assert.AreEqual(1, rig.Events.Landed.Count);
                Assert.AreEqual(24f, rig.Events.Landed[0].HealthDamage, 1e-3f, "full damage");
                Assert.AreEqual(76f, rig.Resources.Health, 1e-3f);
                Assert.IsTrue(rig.Events.EnteredState(PlayerState.HurtLight));
                Assert.AreEqual(ReactionKind.LightStagger, rig.Events.Landed[0].Reaction);
            }
        }
    }
}
