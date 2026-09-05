// QA_MATRIX P37 (ContactTests.DiscrepancyWithinOneTick) + A3 PM_Contact_DiscrepancyWithinOneTick — the sim-side half of the
// golden-scenario probe through the real driver: a hand-built linear sweep registers its contact within ±1 tick of the
// analytic instant, HitboxActivated carries the world capsule of the window's first tick (the overlay/analyzer input) and
// HitboxDeactivated closes at the window end. The visible-mesh half (socket error < 0.03 m) needs B4's rig and B6's
// capture probe; see the B2 report.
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
    public sealed class ContactTests
    {
        [UnityTest]
        public IEnumerator DiscrepancyWithinOneTick()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Contact_DiscrepancyWithinOneTick()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                // a r 0.20 sphere hurtbox 2.0 m ahead; the tip (r 0.05) advances 0.10 m/tick from z 0 → analytic contact at z 1.75 = tick 17.5
                DummyTarget target = rig.AddDummy(new Vector3(0f, 0f, 2f), 180f, false);
                target.AddHurtbox(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.20f);
                ScriptedAttacker attacker = rig.AddAttacker(Vector3.zero, 0f);
                attacker.Team = Team.Player;
                Capsule from = new Capsule(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.05f);
                Capsule to = new Capsule(new Vector3(0f, 1.0f, 3f), new Vector3(0f, 1.0f, 3f), 0.05f);
                AttackDefinition def = rig.MakeBossAttack("test.contact", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 0f, 30f / 60f, 0.6f, from);
                def.SetHitShapes(TrackBuilder.Sweep(from, to, 0, 30, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.6f, "");
                long start = rig.Tick + 1;
                attacker.BeginAttack(def, start);
                rig.Step(40);
                Assert.AreEqual(1, rig.Events.Contacts.Count, "one contact");
                HitContact c = rig.Events.Contacts[0];
                double contactInstant = (c.Tick - start) - 1 + c.TickFraction; // sub-tick sweep between the poses at tick−1 and tick
                Assert.That(contactInstant, Is.EqualTo(17.5).Within(1.0), "|Δ contact ticks| ≤ 1 against the analytic instant");
                Assert.Greater(c.TickFraction, 0f);
                Assert.LessOrEqual(c.TickFraction, 1f);
                Assert.That(c.Point.z, Is.EqualTo(1.8f).Within(0.06f), "contact point on the hurtbox surface facing the weapon");
                Assert.AreEqual(1, rig.Events.Landed.Count);
                Assert.AreEqual(c.Tick, rig.Events.Landed[0].Tick, "boss target: no deferral");
                // overlay contract: HitboxActivated carries the window's first-tick world capsule; HitboxDeactivated at the window end
                Assert.AreEqual(1, rig.Events.HitboxOn.Count);
                Assert.AreEqual(start, rig.Events.HitboxOn[0].Tick);
                Assert.AreEqual(attacker.Id, rig.Events.HitboxOn[0].Owner);
                Assert.AreEqual(def.IdHash, rig.Events.HitboxOn[0].AttackIdHash);
                Assert.That((rig.Events.HitboxOn[0].Shape.A - new Vector3(0f, 1f, 0f)).magnitude, Is.LessThan(1e-4f));
                Assert.AreEqual(0.05f, rig.Events.HitboxOn[0].Shape.Radius, 1e-6f);
                Assert.AreEqual(1, rig.Events.HitboxOff.Count);
                Assert.AreEqual(start + 30, rig.Events.HitboxOff[0].Tick);
                Assert.AreEqual(rig.Events.HitboxOn[0].Instance, rig.Events.HitboxOff[0].Instance);
                Assert.AreEqual(rig.Events.HitboxOn[0].Instance, c.Instance);
            }
            // the same probe with the target approaching the tip (both move): still within one tick
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                DummyTarget target = rig.AddDummy(new Vector3(0f, 0f, 4f), 180f, false);
                target.AddHurtbox(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.20f);
                ScriptedAttacker attacker = rig.AddAttacker(Vector3.zero, 0f);
                attacker.Team = Team.Player;
                Capsule tip = new Capsule(new Vector3(0f, 1.0f, 1f), new Vector3(0f, 1.0f, 1f), 0.05f);
                AttackDefinition def = rig.MakeBossAttack("test.approach", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 0f, 60f / 60f, 1.1f, tip);
                long start = rig.Tick + 1;
                attacker.BeginAttack(def, start);
                rig.AddBossStep(tick => { target.SimPosition += new Vector3(0f, 0f, -0.10f); }); // 0.10 m/tick toward the tip
                rig.Step(50);
                // surfaces meet when the centre distance is 0.25: the hurtbox centre starts 3.0 m from the tip → 27.5 ticks
                Assert.AreEqual(1, rig.Events.Contacts.Count);
                HitContact c = rig.Events.Contacts[0];
                double contactInstant = (c.Tick - start) - 1 + c.TickFraction;
                Assert.That(contactInstant, Is.EqualTo(27.5).Within(1.0));
            }
        }
    }
}
