// QA_MATRIX E09 (DodgeWindowTests) + A3 EM_Dodge_*: i-frames are ticks [10, 23) of the dodge (0.17–0.39 s); late cancel
// opens at tick 29 (0.49 s) not 28; dodge attack not before tick 23; the 10-tick dodge buffer survives a cancel window
// opening at press+9 and drops at press+10.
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
            Assert.AreEqual("hit", ContactAtDodgeLocal(9), "tick 9: before the i-frames");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(10), "tick 10: first i-frame tick");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(22), "tick 22: last i-frame tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(23), "tick 23: i-frames over");

            // late cancel accepted at tick 29, not 28
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Guard, 5 + 26);
                h.Step(5 + 28);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 28 of the dodge: not cancelable");
                h.Step(1);
                Assert.AreEqual(PlayerState.GuardEnter, h.State.State, "tick 29 of the dodge: late cancel accepted");
            }
            // dodge attack not before tick 23
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Light, 5 + 20);
                h.Step(5 + 22);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 22 of the dodge: light still buffered");
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light));
                h.Step(1);
                Assert.AreEqual(PlayerState.DodgeAttack, h.State.State, "tick 23 of the dodge: Wake Cut");
                Assert.AreEqual(1, h.Events.CountState(PlayerState.DodgeAttack));
            }
            // an uninterrupted dodge lasts 37 ticks and travels 3.35 m (Vigil ×1.00) along the move direction
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Step(5 + 36);
                Assert.AreEqual(PlayerState.Dodge, h.State.State);
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State, "dodge ends at 0.62 s = 37 ticks");
                Assert.AreEqual(3.35f, h.Motor.Position.x, 1e-3f, "authored travel 3.35 m reached by 0.49 s");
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
