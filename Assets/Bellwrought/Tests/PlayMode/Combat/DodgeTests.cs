// QA_MATRIX P11 (DodgeTests.InvulnerabilityBeginsAndEnds) + A3 PM_Dodge_IFramesBeginAndEnd: scripted hits at dodge ticks
// 9 / 10 / 22 / 23 (0.15 / 0.17 / 0.37 / 0.38 s) → hit / dodged / dodged / hit; the IsInIFrames observable flips at the
// same ticks; a clean dodge grants the follow-up Toll window. (After-image VFX timing is Presentation's — B6.)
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
    public sealed class DodgeTests
    {
        [UnityTest]
        public IEnumerator InvulnerabilityBeginsAndEnds()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Dodge_IFramesBeginAndEnd()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            yield return null;
            // the observable flips exactly at ticks 10 and 23 of the dodge
            using (CombatLabRig rig = new CombatLabRig())
            {
                rig.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                rig.Step(5 + 9);
                Assert.AreEqual(PlayerState.Dodge, rig.State.State);
                Assert.IsFalse(rig.Core.Combatant.IsInIFrames, "tick 9: not yet");
                rig.Step(1);
                Assert.IsTrue(rig.Core.Combatant.IsInIFrames, "tick 10: i-frames begin (0.17 s)");
                rig.Step(12);
                Assert.IsTrue(rig.Core.Combatant.IsInIFrames, "tick 22: still invulnerable");
                rig.Step(1);
                Assert.IsFalse(rig.Core.Combatant.IsInIFrames, "tick 23: i-frames end (0.39 s)");
                Assert.AreEqual(PlayerState.Dodge, rig.State.State);
                Assert.AreEqual(PlayerCommittedState.Dodging, rig.Core.Combatant.State);
            }
            Assert.AreEqual("hit", ContactAtDodgeLocal(9), "0.15 s: before the i-frames");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(10), "0.17 s: first i-frame tick");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(22), "0.37 s: last i-frame tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(23), "0.38 s: i-frames over");
        }

        private static string ContactAtDodgeLocal(int local)
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = rig.MakeBossAttack("test.dodge", 24f, 20f, DeflectableBy.None, InterruptClass.Light, 6f / 60f, 8f / 60f, 0.6f, TestAttacks.Wide, false);
                rig.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                boss.BeginAttack(bite, 5 + local - 6);
                rig.Step(5 + local + 3);
                if (rig.Events.Dodged.Count == 1 && rig.Events.Dodged[0].IFrame && rig.Events.Landed.Count == 0)
                {
                    Assert.AreEqual(100f, rig.Resources.Health);
                    Assert.AreEqual(5 + local, rig.Events.Dodged[0].Tick);
                    Assert.AreEqual(5 + local, rig.Resources.CleanDodgeTick, "clean dodge opens the follow-up Toll window");
                    Assert.AreEqual(PlayerState.Dodge, rig.State.State, "the dodge continues");
                    return "iframe";
                }
                if (rig.Events.Landed.Count == 1 && rig.Events.Dodged.Count == 0)
                {
                    Assert.AreEqual(76f, rig.Resources.Health, 1e-3f);
                    Assert.AreEqual(5 + local, rig.Events.Landed[0].Tick);
                    return "hit";
                }
                return "ambiguous: landed " + rig.Events.Landed.Count + " dodged " + rig.Events.Dodged.Count;
            }
        }
    }
}
