// QA_MATRIX P11 (DodgeTests.InvulnerabilityBeginsAndEnds) + A3 PM_Dodge_IFramesBeginAndEnd: scripted hits at dodge ticks
// 0 / 25 / 26 / 41 (0.000 / 0.4167 / 0.4333 / 0.6833 s) → dodged / dodged / hit / hit; the IsInIFrames observable flips at
// the same ticks; a clean dodge grants the follow-up Toll window. (After-image VFX timing is Presentation's — B6.)
//
// Wave H (H1) put the window's START on tick 0, which is DS3's own value. Wave J (J1) moved the PERIOD to DS3's own 42
// ticks — Joel played Wave H and said "The rolls dont feel great still. I want to really ROLL", which is about the
// body, and the clip needed the room to be an actual revolution — so the same 16-tick-tail rule now yields DS3's own
// 26 i-frames. Docs/WaveJ/J1_ROLL.md.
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
            // Wave J (J1): the observable is TRUE on the dodge's very first tick and flips off at 26. There is no
            // "not yet" tick any more — DS3's roll is invulnerable from tick 0, and the six ticks we used to spend
            // committed-but-unprotected were the whole of "the rolls dont dodge anything".
            using (CombatLabRig rig = new CombatLabRig())
            {
                rig.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                rig.Step(5);
                Assert.AreEqual(PlayerState.Dodge, rig.State.State);
                Assert.IsTrue(rig.Core.Combatant.IsInIFrames, "tick 0: invulnerable on the tick the roll begins");
                rig.Step(25);
                Assert.IsTrue(rig.Core.Combatant.IsInIFrames, "tick 25: still invulnerable");
                rig.Step(1);
                Assert.IsFalse(rig.Core.Combatant.IsInIFrames, "tick 26: i-frames end (0.4333 s), and the 16-tick naked tail begins");
                Assert.AreEqual(PlayerState.Dodge, rig.State.State);
                Assert.AreEqual(PlayerCommittedState.Dodging, rig.Core.Combatant.State);
            }
            // Wave J (J1): [0, 26). The scripted contact at local 0 is the one that matters — it is the case that
            // could not pass before, and the reason a roll pressed on the tell used to eat the attack anyway.
            Assert.AreEqual("iframe", ContactAtDodgeLocal(0), "0.000 s: invulnerable on the tick the roll begins");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(25), "0.4167 s: last i-frame tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(26), "0.4333 s: i-frames over, the naked tail begins");
            Assert.AreEqual("hit", ContactAtDodgeLocal(41), "0.6833 s: still committed, still exposed");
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
