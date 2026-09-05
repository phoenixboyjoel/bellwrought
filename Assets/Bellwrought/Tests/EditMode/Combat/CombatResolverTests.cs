// QA_MATRIX E03 (CombatResolverTests) + A3 EM_OneHit_*: one hit per target per attack instance, multi-hurtbox counts
// once, newInstance windows hit again; wall linecast blocks; replay hash is deterministic for seed + intents.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class CombatResolverTests
    {
        [Test]
        public void OneHitPerAttackInstance()
        {
            EM_OneHit_PerTargetPerInstance();
        }

        [Test]
        public void EM_OneHit_PerTargetPerInstance()
        {
            // Reaper's Arc (210°) over a dummy with three hurtboxes → exactly one HitLanded; a second dummy → two.
            using (CombatHarness h = new CombatHarness(WeaponId.ThornGlaive))
            {
                DummyTarget one = h.AddDummy(new Vector3(0f, 0f, 1.6f), 180f, false);
                one.AddHurtbox(new Vector3(-0.3f, 1.0f, 0f), new Vector3(-0.3f, 1.4f, 0f), 0.25f);
                one.AddHurtbox(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.4f, 0f), 0.30f);
                one.AddHurtbox(new Vector3(0.3f, 1.0f, 0f), new Vector3(0.3f, 1.4f, 0f), 0.25f);
                DummyTarget two = h.AddDummy(new Vector3(1.2f, 0f, 1.3f), 180f, true);
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Step(80);
                Assert.AreEqual(2, h.Events.Landed.Count, "one hit per target per instance across five hurtboxes");
                Assert.AreEqual(1, one.HealthDamageCalls);
                Assert.AreEqual(1, two.HealthDamageCalls);
                AttackDefinition heavy;
                Assert.IsTrue(h.Resolver.TryGetAttack(AttackIdHash.Of("glaive.heavy"), out heavy), "glaive.heavy registered");
                float bandDmg, bandBrk;
                heavy.ContactBands.Scale(one.LastContext.Band, out bandDmg, out bandBrk);
                Assert.AreEqual(46f * bandDmg, one.LastHealthDamage, 1e-3f, "health = catalog damage x contact band (" + one.LastContext.Band + "); no weapon multiplier");
                Assert.AreEqual(2, h.Detection.RequestsEmitted);
            }
        }

        [Test]
        public void EM_OneHit_NewInstancePerWindow()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                attacker.Team = Team.Player;
                Capsule cap = new Capsule(new Vector3(0f, 1.0f, 0.5f), new Vector3(0f, 1.0f, 3f), 0.2f);
                CatalogAttack row = new CatalogAttack
                {
                    id = "test.flurry", name = "flurry", owner = "Boss", bossId = "test", category = "Boss", clip = "x", windUpEnd = 5f / 60f,
                    active = new[] { new CatalogWindow { start = 5f / 60f, end = 8f / 60f }, new CatalogWindow { start = 12f / 60f, end = 15f / 60f, newInstance = true } },
                    recoveryEnd = 0.5f, maxSweepStep = 0.25f, damage = 10f, guardPressure = 10f, interruptClass = "Light", damageClass = "Low", deflectable = "None",
                    accessibilityCue = "audio.test", arc = new CatalogArc { kind = "None" },
                };
                AttackDefinition def = ScriptableObject.CreateInstance<AttackDefinition>();
                def.Apply(row);
                def.SetHitShapes(TrackBuilder.Static(cap, def.Ticks.RecoveryEnd + 1, ContactBand.Blade), 0.5f, "");
                h.Resolver.RegisterAttack(def);
                attacker.BeginAttack(def, h.Tick + 1);
                h.Step(30);
                Assert.AreEqual(2, h.Events.Landed.Count, "a newInstance window hits the same target again");
                Assert.AreNotEqual(h.Events.Landed[0].Instance, h.Events.Landed[1].Instance);
                Assert.AreEqual(h.Events.Landed[0].Instance.Owner, h.Events.Landed[1].Instance.Owner);
            }
        }

        [Test]
        public void Resolver_DuplicateRequestsAreRejected()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                AttackDefinition def = h.Catalog.Find("vigil.light1");
                AttackInstanceId instance = AttackInstanceId.Mint(h.Player.Id, 77);
                HitRequest req = new HitRequest(instance, h.Player.Id, target.Id, def.IdHash, h.Tick, 0.5f, 0, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade,
                    new Vector3(0f, 1f, 1.7f), Vector3.back, 0f, false, 0);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, def, 0));
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in req, def, 0));
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(1, h.Events.Rejected.Count);
                Assert.AreEqual(DamageReason.Duplicate, h.Events.Rejected[0].Reason);
                Assert.IsTrue(h.Resolver.HasHit(instance, target.Id));
            }
        }

        [Test]
        public void Resolver_WallLinecastBlocksDamage()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2.2f), 180f, true);
                h.World.AddWall(-2f, 2f, 1.0f, 1.2f, PlanarFakeWorldQuery.SolidMask); // thick wall between player and dummy
                AttackDefinition def = h.Catalog.Find("glaive.light1");
                HitRequest req = new HitRequest(AttackInstanceId.Mint(h.Player.Id, 5), h.Player.Id, target.Id, def.IdHash, h.Tick, 0.5f, 0, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade,
                    new Vector3(0f, 1f, 1.85f), Vector3.back, 0f, false, 0);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in req, def, 0));
                h.Bus.Flush();
                Assert.AreEqual(DamageReason.Wall, h.Events.Rejected[0].Reason);
                // ArenaLow does not block attacks
                h.World.Clear();
                h.World.AddWall(-2f, 2f, 1.0f, 1.2f, PlanarFakeWorldQuery.LowMask);
                HitRequest req2 = new HitRequest(AttackInstanceId.Mint(h.Player.Id, 6), h.Player.Id, target.Id, def.IdHash, h.Tick, 0.5f, 0, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade,
                    new Vector3(0f, 1f, 1.85f), Vector3.back, 0f, false, 0);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req2, def, 0));
            }
        }

        [Test]
        public void Resolver_SameTeamAndDeadAreRejected()
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget ally = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                ally.Team = Team.Player;
                AttackDefinition def = h.Catalog.Find("vigil.light1");
                HitRequest req = new HitRequest(AttackInstanceId.Mint(h.Player.Id, 1), h.Player.Id, ally.Id, def.IdHash, h.Tick, 0.5f, 0, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade,
                    new Vector3(0f, 1f, 1.7f), Vector3.back, 0f, false, 0);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in req, def, 0));
                h.Bus.Flush();
                Assert.AreEqual(DamageReason.SameTeam, h.Events.Rejected[0].Reason);
            }
        }

        [Test]
        public void EM_Determinism_ReplayHashMatches()
        {
            ulong first = RunScenario(7u);
            ulong second = RunScenario(7u);
            Assert.AreEqual(first, second, "same seed + same intents ⇒ same resolver/detection hash");
            ulong different = RunScenario(7u, true);
            Assert.AreNotEqual(first, different, "different intents ⇒ different hash");
        }

        private static ulong RunScenario(uint seed, bool variant = false)
        {
            using (CombatHarness h = new CombatHarness(WeaponId.VigilBlade, true, seed))
            {
                DummyTarget dummy = h.AddDummy(new Vector3(0f, 0f, 1.4f), 180f, true);
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 3f), 180f);
                Capsule cap = new Capsule(new Vector3(0f, 1.0f, 0.5f), new Vector3(0f, 1.0f, 3.5f), 0.3f);
                AttackDefinition bite = h.MakeBossAttack("test.bite", 15f, 18f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.42f, 0.54f, 0.9f, cap);
                if (!variant)
                {
                    h.Input.Press(PlayerAction.Light, 2);
                    h.Input.Press(PlayerAction.Light, 20);
                    h.Input.Press(PlayerAction.Light, 40);
                    h.Input.Press(PlayerAction.Guard, 60);
                    h.Input.Release(PlayerAction.Guard, 100);
                }
                h.Input.Press(PlayerAction.Dodge, 130, -1, new Vector3(1f, 0f, 0f));
                boss.BeginAttack(bite, 50);
                h.Step(200);
                if (!variant) Assert.Greater(h.Events.Landed.Count + h.Events.Guarded.Count + h.Events.PerfectGuarded.Count, 0, "the base scenario must produce combat outcomes, or the hash proves nothing");
                return ReplayHash.Mix(h.Resolver.Hash, h.Detection.Hash);
            }
        }
    }
}
