// QA_MATRIX P10 (PerfectGuardTests.SucceedsAndFailsAtBoundaries) + A3 PM_PerfectGuard_Boundaries and
// PM_PerfectGuard_LatePressWithinGraceCounts: presses at −0.13 s (8 ticks), −0.14 s (9 ticks), +0.03 s (2 ticks) and
// +0.04 s (3 ticks) relative to the contact → perfect, normal, perfect, hit; a press timestamped before the contact but
// observed after it (a 2-ticks-per-frame 30 fps frame) is still perfect.
using System;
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
    public sealed class PerfectGuardTests
    {
        [UnityTest]
        public IEnumerator SucceedsAndFailsAtBoundaries()
        {
            IEnumerator body = Boundaries();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_PerfectGuard_Boundaries()
        {
            IEnumerator body = Boundaries();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Boundaries()
        {
            yield return null;
            Assert.AreEqual("perfect", Outcome(30, 22, 22), "press 8 ticks (0.13 s) before the contact");
            Assert.AreEqual("guarded", Outcome(30, 21, 21), "press 9 ticks (0.14 s) before the contact: ordinary guard");
            Assert.AreEqual("perfect", Outcome(30, 32, 32), "press 2 ticks (0.03 s) after the contact: late grace");
            Assert.AreEqual("hit", Outcome(30, 33, 33), "press 3 ticks (0.04 s) after the contact: the deferred hit already landed");
        }

        [UnityTest]
        public IEnumerator PM_PerfectGuard_LatePressWithinGraceCounts()
        {
            yield return null;
            // 30 fps emulation: the press happened (timestamp) one tick before the contact but the frame that observed it
            // ingested it one tick after the contact; the buffer keeps the timestamp → perfect
            Assert.AreEqual("perfect", Outcome(30, 29, 31));
            // timestamp two ticks after the contact, observed on the same frame as the deferral deadline → perfect
            Assert.AreEqual("perfect", Outcome(30, 32, 32));
            // observed after the 2-tick deferral: hit, whatever the timestamp says
            Assert.AreEqual("hit", Outcome(30, 31, 33));
        }

        /// <summary>One frontal boss contact at <paramref name="contact"/>; guard press timestamped <paramref name="press"/>, observed by the buffer at <paramref name="observed"/>.</summary>
        private static string Outcome(long contact, long press, long observed)
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                ScriptedAttacker boss = rig.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = rig.MakeBossAttack("test.pg", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 12f / 60f, 14f / 60f, 0.6f, TestAttacks.Cover);
                rig.Input.Press(PlayerAction.Guard, observed, press);
                boss.BeginAttack(bite, contact - 12);
                rig.Step((int)Math.Max(contact, observed) + 10);
                Assert.AreEqual(1, rig.Events.Contacts.Count, "one contact");
                Assert.AreEqual(contact, rig.Events.Contacts[0].Tick);
                int perfect = rig.Events.PerfectGuarded.Count, guarded = rig.Events.Guarded.Count, landed = rig.Events.Landed.Count;
                if (perfect == 1 && guarded == 0 && landed == 0)
                {
                    Assert.AreEqual(100f, rig.Resources.Health, "a perfect guard takes no health");
                    Assert.AreEqual(14f, rig.Resources.Toll, 1e-4f, "Light severity → Toll +14");
                    Assert.AreEqual(24f, boss.BreakMeter, 1e-4f, "deflectable attacker takes Break");
                    Assert.IsTrue(rig.Events.EnteredState(PlayerState.Deflect));
                    return "perfect";
                }
                if (guarded == 1 && perfect == 0 && landed == 0)
                {
                    Assert.AreEqual(95.2f, rig.Resources.Health, 1e-3f);
                    return "guarded";
                }
                if (landed == 1 && perfect == 0 && guarded == 0)
                {
                    Assert.AreEqual(76f, rig.Resources.Health, 1e-3f);
                    return "hit";
                }
                return "ambiguous: perfect " + perfect + " guarded " + guarded + " landed " + landed;
            }
        }
    }
}
