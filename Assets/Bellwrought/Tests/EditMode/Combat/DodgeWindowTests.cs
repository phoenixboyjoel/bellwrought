// QA_MATRIX E09 (DodgeWindowTests) + A3 EM_Dodge_*: i-frames are ticks [6, 24) of the dodge (0.10–0.40 s); dodge attack
// not before tick 24; the 10-tick dodge buffer survives a cancel window opening at press+9 and drops at press+10.
//
// Wave G (lane G3, G-3) widened the window from [10, 23) to [6, 24) - 13 ticks to 18, 35.1% of the clip to 48.6% -
// because foreclaw_rake's active window is 15 ticks and no roll start could cover it, and because the old window
// disagreed with the clip's own silhouette at both ends (the authored crouch key is tick 6, the landing key is 26).
//
// Wave F (lane F4, F-4) moved the late cancel from tick 29 to tick 37 - the dodge clip's own end - so the authored
// 29 -> 37 settle is a recovery you cannot act out of rather than eight ticks the state machine discarded, and cut the
// travel from 3.35 m to 2.58 m so a chained roll no longer outruns a run. Both are asserted below.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class DodgeWindowTests
    {
        [Test]
        public void InvulnerabilityBoundaries()
        {
            EM_Dodge_Boundaries();
            EM_Dodge_BufferWindow();
        }

        [Test]
        public void EM_Dodge_Boundaries()
        {
            Assert.AreEqual("hit", ContactAtDodgeLocal(5), "tick 5: before the i-frames");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(6), "tick 6: first i-frame tick (the clip's crouch key)");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(23), "tick 23: last i-frame tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(24), "tick 24: i-frames over");

            // the recovery is a commitment: nothing is cancelable at tick 36, everything is at 37 (the clip's end)
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Guard, 5 + 33);           // 6-tick guard buffer: alive through local 38
                h.Step(5 + 28);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 28: was the old cancel tick, now still committed");
                h.Step(8);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 36 of the dodge: still committed");
                h.Step(1);
                Assert.AreEqual(PlayerState.GuardEnter, h.State.State, "tick 37 of the dodge: the clip is over, cancel accepted");
            }
            // and a roll cannot be chained into another roll before tick 37
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Dodge, 5 + 30, -1, new Vector3(1f, 0f, 0f));   // 10-tick dodge buffer
                h.Step(5 + 36);
                Assert.AreEqual(1, h.Events.CountState(PlayerState.Dodge), "tick 36: the second roll has not started");
                h.Step(1);
                Assert.AreEqual(2, h.Events.CountState(PlayerState.Dodge), "tick 37: the buffered roll fires at the clip's end");
            }
            // dodge attack not before tick 24 (it follows the i-frame end; spec §13.2 "no overlap")
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Light, 5 + 21);
                h.Step(5 + 23);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 23 of the dodge: light still buffered");
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light));
                h.Step(1);
                Assert.AreEqual(PlayerState.DodgeAttack, h.State.State, "tick 24 of the dodge: Wake Cut");
                Assert.AreEqual(1, h.Events.CountState(PlayerState.DodgeAttack));
            }
            // an uninterrupted dodge lasts 37 ticks and travels 2.58 m (Vigil ×1.00) along the move direction
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Step(5 + 36);
                Assert.AreEqual(PlayerState.Dodge, h.State.State);
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State, "dodge ends at 0.62 s = 37 ticks");
                Assert.AreEqual(2.58f, h.Motor.Position.x, 1e-3f, "authored travel 2.58 m reached by 0.49 s (from a standstill: no momentum carried)");
                Assert.AreEqual(0f, h.Motor.Position.z, 1e-4f);
            }
        }

        /// <summary>Dodge accepted at tick 5 (along +X); an unguardable boss contact at dodge-local <paramref name="local"/>.</summary>
        private static string ContactAtDodgeLocal(int local)
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.dodge", 24f, 20f, DeflectableBy.None, InterruptClass.Light, 6f / 60f, 8f / 60f, 0.6f, TestAttacks.Wide, false);
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                boss.BeginAttack(bite, 5 + local - 6);
                h.Step(5 + local + 3);
                Assert.AreEqual(1, h.Events.Contacts.Count + h.Events.Rejected.Count + h.Events.Dodged.Count, "exactly one contact/rejection at local " + local);
                if (h.Events.Dodged.Count == 1 && h.Events.Dodged[0].IFrame && h.Events.Landed.Count == 0) return "iframe";
                if (h.Events.Landed.Count == 1 && h.Events.Dodged.Count == 0) return "hit";
                return "ambiguous: landed " + h.Events.Landed.Count + " dodged " + h.Events.Dodged.Count + " rejected " + h.Events.Rejected.Count;
            }
        }

        [Test]
        public void EM_Dodge_BufferWindow()
        {
            Assert.IsTrue(DodgeAcceptedWhenPressedAt(16), "cancel window opens at tick 25 = press + 9: accepted");
            Assert.IsFalse(DodgeAcceptedWhenPressedAt(15), "cancel window opens at press + 10: dropped");
        }

        /// <summary>Light1 starts at tick 1 (its dodge cancel opens at local 24 = tick 25); the dodge is pressed at <paramref name="press"/>.</summary>
        private static bool DodgeAcceptedWhenPressedAt(long press)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);
                h.Input.Press(PlayerAction.Dodge, press);
                h.Step(40);
                Assert.AreEqual(1, h.Events.CountState(PlayerState.Light1));
                return h.Events.EnteredState(PlayerState.Dodge);
            }
        }
    }
}
