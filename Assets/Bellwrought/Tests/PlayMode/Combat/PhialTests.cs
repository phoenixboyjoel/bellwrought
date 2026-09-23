// QA_MATRIX P12 (PhialTests.HealAppliesAtAnimationEvent) + A3 PM_Phial_AppliesAtEvent: health 40 → 40 at tick 23 (0.383 s),
// 82 at tick 24 (0.40 s); charges 3 → 2 at the application tick only; movement at 35% during the drink; a hit before the
// application interrupts with the charge kept; the drink is cancelable by dodge/guard from 0.85 s.
//
// Wave J (J1): the payoff moved 47 → 24 ticks. Joel played Wave H and said "the drinking is a little slow". Measured
// across all 30 player rows the kit pays out at a mean fraction of 0.310 of its commitment and a maximum of 0.493
// (maul.heavy); the phial paid at 0.678 — the latest payoff in the game by 1.37x the maximum. The COMMITMENT is
// deliberately unchanged at 69 ticks: that is the Medium punish band (73-78), and shortening it would move the heal
// into the Light band, which is a balance change rather than a feel one. What moved is when you get paid, not the risk.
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
    public sealed class PhialTests
    {
        [UnityTest]
        public IEnumerator HealAppliesAtAnimationEvent()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Phial_AppliesAtEvent()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                rig.Resources.SetPools(40f, 100f, 0f, 3, rig.Tick);
                rig.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                long t = 1;
                rig.Input.Press(PlayerAction.Phial, t);
                rig.Step(1);
                Assert.AreEqual(PlayerState.Heal, rig.State.State);
                Assert.AreEqual(PlayerCommittedState.Healing, rig.Core.Combatant.State, "Healing becomes observable when the drink starts");
                Assert.AreEqual(1, rig.Events.Phial.Count);
                Assert.AreEqual(PhialPhase.Started, rig.Events.Phial[0].Phase);
                Assert.AreEqual(3, rig.Events.Phial[0].ChargesLeft);
                // The move-speed sample has to sit BEFORE the payoff now: at local 29 it would be past it.
                rig.Step(9);  // tick 10
                Assert.AreEqual(4.65f * 0.35f, rig.Motor.Velocity.x, 0.01f, "35% move speed during the drink");
                rig.Step(13); // tick 23
                Assert.AreEqual(40f, rig.Resources.Health, "0.367 s: not yet");
                rig.Step(1);  // tick 24
                Assert.AreEqual(40f, rig.Resources.Health, "0.383 s: not yet");
                Assert.AreEqual(3, rig.Resources.Phials);
                rig.Step(1);  // tick 25 = PhialApplyTick 24 + 1, exactly as the old case landed on 48 for 47
                Assert.AreEqual(82f, rig.Resources.Health, "0.40 s: +42");
                // and the drink is still a commitment: 69 ticks total, so 45 ticks of it remain AFTER the payoff.
                Assert.AreEqual(PlayerState.Heal, rig.State.State, "the heal lands early; the commitment is not over");
                Assert.AreEqual(2, rig.Resources.Phials, "charge consumed at the application event only");
                Assert.AreEqual(PhialPhase.Applied, rig.Events.Phial[1].Phase);
                Assert.AreEqual(42f, rig.Events.Phial[1].Healed, 1e-4f);
                Assert.AreEqual(2, rig.Events.Phial[1].ChargesLeft);
                Assert.AreEqual(HealthSource.Phial, rig.Events.Health[rig.Events.Health.Count - 1].Source);
                rig.Step(44); // tick 69, local 68 - the payoff moved earlier, the COMMITMENT did not move at all
                Assert.AreEqual(PlayerState.Heal, rig.State.State);
                rig.Step(1);  // local 69 = 1.15 s
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);
                Assert.AreEqual(PhialPhase.Finished, rig.Events.Phial[rig.Events.Phial.Count - 1].Phase);
                Assert.Greater(rig.Motor.Position.x, 1.0f, "the player kept moving (slowly) during the drink");
            }
            // A hit BEFORE the application interrupts the drink and keeps the charge. Wave J moved the payoff from tick
            // 47 to tick 24, so the contact had to move with it: at the old tick 40 this case would now be testing a
            // hit AFTER the heal had already landed, which is a different rule and would have passed while proving
            // nothing. Contact is now tick 18, six ticks before the payoff.
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                rig.Resources.SetPools(40f, 100f, 0f, 3, rig.Tick);
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition slam = rig.MakeBossAttack("test.slam", 10f, 0f, DeflectableBy.None, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover, false);
                rig.Input.Press(PlayerAction.Phial, 1);
                boss.BeginAttack(slam, 6);  // contact at tick 18, six ticks before the 0.40 s payoff
                rig.Step(18);
                Assert.AreEqual(PlayerState.HurtLight, rig.State.State);
                Assert.AreEqual(30f, rig.Resources.Health, 1e-3f, "hit landed, no heal");
                Assert.AreEqual(3, rig.Resources.Phials, "charge kept");
                bool interrupted = false;
                for (int i = 0; i < rig.Events.Phial.Count; i++) if (rig.Events.Phial[i].Phase == PhialPhase.Interrupted) interrupted = true;
                Assert.IsTrue(interrupted, "PhialEvent(Interrupted)");
                rig.Step(60);
                Assert.AreEqual(30f, rig.Resources.Health, 1e-3f, "the interrupted drink never applies");
            }
            // no charge left: refused
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                rig.Resources.SetPools(40f, 100f, 0f, 0, rig.Tick);
                rig.Input.Press(PlayerAction.Phial, 1);
                rig.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);
                Assert.AreEqual(1, rig.Events.Refused.Count);
                Assert.AreEqual(PlayerAction.Phial, rig.Events.Refused[0].Action);
            }
        }
    }
}
