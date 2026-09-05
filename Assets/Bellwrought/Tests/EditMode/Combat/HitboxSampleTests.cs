// QA_MATRIX E02 (HitboxSampleTests) + A3 EM_Sweep_*: sub-sampled sweeps between ticks are exact and covering; requests
// exist only inside active windows; hand-built tracks register contact within ±1 tick of the analytic instant.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class HitboxSampleTests
    {
        [Test]
        public void Interpolate_CapsuleEndpointsBetweenSamples()
        {
            Capsule a = new Capsule(new Vector3(0f, 1f, 0f), new Vector3(0f, 1f, 1f), 0.1f);
            Capsule b = new Capsule(new Vector3(2f, 1f, 0f), new Vector3(2f, 1f, 1f), 0.3f);
            Capsule mid = CapsuleMath.Lerp(in a, in b, 0.5f);
            Assert.AreEqual(1f, mid.A.x, 1e-6f);
            Assert.AreEqual(1f, mid.B.x, 1e-6f);
            Assert.AreEqual(0.2f, mid.Radius, 1e-6f);
            Assert.AreEqual(2f, CapsuleMath.MaxEndpointTravel(in a, in b), 1e-6f);
            // segment-segment distance: crossing segments meet at zero distance
            Vector3 p, q;
            float d = CapsuleMath.ClosestPointsSegments(new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, 1f), out p, out q);
            Assert.AreEqual(0f, d, 1e-6f);
            // parallel offset segments: distance equals the offset
            d = CapsuleMath.ClosestPointsSegments(new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0.5f, 0f), new Vector3(1f, 0.5f, 0f), out p, out q);
            Assert.AreEqual(0.5f, d, 1e-6f);
            // point segments
            d = CapsuleMath.ClosestPointsSegments(Vector3.zero, Vector3.zero, new Vector3(3f, 4f, 0f), new Vector3(3f, 4f, 0f), out p, out q);
            Assert.AreEqual(5f, d, 1e-6f);
        }

        [Test]
        public void EM_Sweep_InterpolatesBetweenTicks()
        {
            // A weapon tip moving 0.65 m in one tick past a r 0.15 hurtbox sitting at the midpoint: the midpoint sub-sample hits.
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 3f), 180f, false);
                target.AddHurtbox(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.15f);
                ScriptedAttacker attacker = h.AddAttacker(new Vector3(0f, 0f, 0f), 0f);
                attacker.Team = Team.Player; // the dummy is Boss; a player-team attacker hits it
                // tip sweeps from x=-0.325 to x=+0.325 at z=3 (root frame == world with yaw 0) between local ticks 5 and 6
                Capsule from = new Capsule(new Vector3(-0.325f, 1.0f, 3f), new Vector3(-0.325f, 1.0f, 3f), 0.02f);
                Capsule to = new Capsule(new Vector3(0.325f, 1.0f, 3f), new Vector3(0.325f, 1.0f, 3f), 0.02f);
                AttackDefinition def = h.MakeBossAttack("test.sweep", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 5f / 60f, 7f / 60f, 0.5f, from);
                def.SetHitShapes(TrackBuilder.Sweep(from, to, 5, 6, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.5f, "");
                attacker.BeginAttack(def, h.Tick + 1);
                h.Step(12);
                Assert.AreEqual(1, h.Events.Landed.Count, "one hit registered by the mid-tick sub-sample");
                Assert.AreEqual(1, h.Detection.RequestsEmitted);
                HitContact c = h.Events.Contacts[0];
                Assert.Greater(c.TickFraction, 0f);
                Assert.LessOrEqual(c.TickFraction, 1f);
                // at tick 6 (start+6) the tip is at x=+0.325, 0.325 > 0.15+0.02: only the interpolated sample can have hit
                Assert.IsTrue(c.TickFraction < 1f, "contact happened strictly between the two samples (u=" + c.TickFraction + ")");
            }
        }

        [Test]
        public void EM_Sweep_ThinTargetBetweenSamplesIsHit()
        {
            // V-8 coverage: r 0.12 hurtbox at every 1 cm between two samples 0.25 m apart (maxSweepStep 0.25) is always hit.
            int misses = 0;
            for (int cm = 0; cm <= 25; cm++)
            {
                using (CombatHarness h = new CombatHarness())
                {
                    float x = -0.125f + cm * 0.01f;
                    DummyTarget target = h.AddDummy(new Vector3(x, 0f, 3f), 180f, false);
                    target.AddHurtbox(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.12f);
                    ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                    attacker.Team = Team.Player;
                    Capsule from = new Capsule(new Vector3(-0.125f, 1.0f, 3f), new Vector3(-0.125f, 1.0f, 3f), 0.05f);
                    Capsule to = new Capsule(new Vector3(0.125f, 1.0f, 3f), new Vector3(0.125f, 1.0f, 3f), 0.05f);
                    AttackDefinition def = h.MakeBossAttack("test.thin", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 5f / 60f, 7f / 60f, 0.5f, from);
                    def.SetHitShapes(TrackBuilder.Sweep(from, to, 5, 6, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.5f, "");
                    attacker.BeginAttack(def, h.Tick + 1);
                    h.Step(12);
                    if (h.Events.Landed.Count != 1) misses++;
                }
            }
            Assert.AreEqual(0, misses, "every 1 cm offset between samples must be covered");
        }

        [Test]
        public void EM_Sweep_NoHitOutsideActiveWindow()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                attacker.Team = Team.Player;
                Capsule cap = new Capsule(new Vector3(0f, 1.0f, 0.5f), new Vector3(0f, 1.0f, 3f), 0.2f); // overlaps the dummy at every tick
                AttackDefinition def = h.MakeBossAttack("test.window", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 10f / 60f, 14f / 60f, 0.5f, cap);
                long start = h.Tick + 1;
                attacker.BeginAttack(def, start);
                h.Step(9); // local 0..8: before the window
                Assert.AreEqual(0, h.Detection.RequestsEmitted, "no request before the active window");
                h.Step(1); // local 9
                Assert.AreEqual(0, h.Detection.RequestsEmitted);
                h.Step(1); // local 10 = first active tick
                Assert.AreEqual(1, h.Detection.RequestsEmitted, "request on the first active tick");
                Assert.AreEqual(start + 10, h.Events.Contacts[0].Tick);
                h.Step(20);
                Assert.AreEqual(1, h.Detection.RequestsEmitted, "one target, one instance: no further requests");
                Assert.AreEqual(1, h.Events.HitboxOn.Count);
                Assert.AreEqual(1, h.Events.HitboxOff.Count);
                Assert.AreEqual(start + 14, h.Events.HitboxOff[0].Tick);
            }
        }

        [Test]
        public void EM_Contact_HandBuiltTrack_WithinOneTick()
        {
            // The tip advances 0.10 m/tick toward a r 0.20 sphere 2.0 m away; analytic contact when tip reaches 1.8 - 0.05 (own radius) = 1.75 m => tick 17.5.
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, false);
                target.AddHurtbox(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.20f);
                ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                attacker.Team = Team.Player;
                Capsule from = new Capsule(new Vector3(0f, 1.0f, 0f), new Vector3(0f, 1.0f, 0f), 0.05f);
                Capsule to = new Capsule(new Vector3(0f, 1.0f, 3f), new Vector3(0f, 1.0f, 3f), 0.05f);
                AttackDefinition def = h.MakeBossAttack("test.contact", 10f, 10f, DeflectableBy.None, InterruptClass.Light, 0f, 30f / 60f, 0.6f, from);
                def.SetHitShapes(TrackBuilder.Sweep(from, to, 0, 30, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.6f, "");
                long start = h.Tick + 1;
                attacker.BeginAttack(def, start);
                h.Step(40);
                Assert.AreEqual(1, h.Events.Contacts.Count);
                HitContact c = h.Events.Contacts[0];
                double contactTick = (c.Tick - start) - 1 + c.TickFraction; // contact instant in local ticks
                Assert.That(contactTick, Is.EqualTo(17.5).Within(1.0), "contact within ±1 tick of the analytic instant");
            }
        }
    }
}
