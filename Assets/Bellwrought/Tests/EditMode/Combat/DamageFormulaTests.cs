// QA_MATRIX E04 (DamageFormulaTests) + A3 EM_Damage_*: charged lerp, Break multiplier × zone, contact bands, guard 80/20,
// Rehearsal/Ordeal scalars are boss-side (mode) and out of this assembly's scope.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class DamageFormulaTests
    {
        private static HitRequest Request(CombatHarness h, DummyTarget target, AttackDefinition def, ContactBand band, HurtZone zone, float charge, uint seq)
        {
            return new HitRequest(AttackInstanceId.Mint(h.Player.Id, seq), h.Player.Id, target.Id, def.IdHash, h.Tick, 0.5f, 0, zone, SurfaceFamily.Flesh, band,
                new Vector3(0f, 1f, 1.5f), Vector3.back, charge, false, 0);
        }

        [Test]
        public void HealthAndBreakDamage_MatchSpecTables()
        {
            EM_Damage_ChargedLerp();
            EM_Damage_BreakMultiplierAndZone();
            EM_Damage_ContactBand();
        }

        [Test]
        public void EM_Damage_ChargedLerp()
        {
            AttackDefinition last = CombatHarness.SharedCatalog.Find("vigil.charged");
            Assert.AreEqual(72f, last.HealthDamageFor(0f), 1e-4f);
            Assert.AreEqual(86f, last.BreakDamageFor(0f), 1e-4f);
            Assert.AreEqual(88f, last.HealthDamageFor(1f), 1e-4f);
            Assert.AreEqual(112f, last.BreakDamageFor(1f), 1e-4f);
            Assert.AreEqual(80f, last.HealthDamageFor(0.5f), 1e-4f);
            Assert.AreEqual(99f, last.BreakDamageFor(0.5f), 1e-4f);
            // hold → charge fraction: threshold 0.80 s (48 ticks) → 0; full 1.45 s (87 ticks) → 1
            Assert.AreEqual(0f, last.ChargeFractionForHold(48), 1e-6f);
            Assert.AreEqual(1f, last.ChargeFractionForHold(87), 1e-6f);
            Assert.AreEqual(1f, last.ChargeFractionForHold(200), 1e-6f);
            Assert.That(last.ChargeFractionForHold(68), Is.EqualTo(0.5f).Within(0.02f));
            // recovery scales 1.25 → 1.45 s
            Assert.AreEqual(75, last.RecoveryEndTicksFor(0f));
            Assert.AreEqual(87, last.RecoveryEndTicksFor(1f));
            // through the resolver: charge 1 on a dummy
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                HitRequest req = Request(h, target, last, ContactBand.Blade, HurtZone.Body, 1f, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, last, 0));
                h.Bus.Flush();
                Assert.AreEqual(88f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.AreEqual(112f, h.Events.Landed[0].BreakDamage, 1e-3f);
            }
        }

        [Test]
        public void EM_Damage_BreakMultiplierAndZone()
        {
            // Maul L1 on crown: 35 × 1.32 × 1.40 = 64.68 Break; health 31 × 1.25 (crown health mult) — health carries no weapon multiplier.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                AttackDefinition l1 = h.Catalog.Find("maul.light1");
                HitRequest req = Request(h, target, l1, ContactBand.Head, HurtZone.Crown, 0f, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, l1, 0));
                h.Bus.Flush();
                Assert.AreEqual(64.68f, h.Events.Landed[0].BreakDamage, 1e-3f);
                Assert.AreEqual(31f * 1.25f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.AreEqual(64.68f, target.LastBreakDamage, 1e-3f);
                // Recover state adds ×1.25 to Break only
                target.InRecovery = true;
                HitRequest req2 = Request(h, target, l1, ContactBand.Head, HurtZone.Body, 0f, 2);
                h.Resolver.Resolve(in req2, l1, 0);
                h.Bus.Flush();
                Assert.AreEqual(35f * 1.32f * 1.25f, h.Events.Landed[1].BreakDamage, 1e-3f);
                Assert.AreEqual(31f, h.Events.Landed[1].HealthDamage, 1e-3f);
            }
            // Maul haft band deals nothing — and since critic cycle 1 defect 2 it is a pass-through, not a 0-damage hit:
            // no HitLanded, no registration, no feedback. The full contract lives in ContactBandTests.EM_ZeroBand_PassesThrough.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                AttackDefinition l1 = h.Catalog.Find("maul.light1");
                HitRequest req = Request(h, target, l1, ContactBand.Haft, HurtZone.Body, 0f, 1);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in req, l1, 0));
                h.Bus.Flush();
                Assert.AreEqual(0, h.Events.Landed.Count, "a zero-scale band publishes no HitLanded");
                Assert.AreEqual(0, h.Events.Contacts.Count, "a zero-scale band publishes no HitContact");
                Assert.IsFalse(h.Resolver.HasHit(req.Instance, target.Id), "a zero-scale band does not consume the instance");
            }
        }

        [Test]
        public void EM_Damage_ContactBand()
        {
            // Funeral Pin shaft contact = 0.55 × damage, 0.70 × Break (× Glaive 0.90 Break multiplier).
            using (CombatHarness h = new CombatHarness(WeaponId.ThornGlaive))
            {
                DummyTarget target = h.AddDummy(new Vector3(0f, 0f, 2f), 180f, true);
                AttackDefinition pin = h.Catalog.Find("glaive.charged");
                HitRequest shaft = Request(h, target, pin, ContactBand.Shaft, HurtZone.Body, 0f, 1);
                h.Resolver.Resolve(in shaft, pin, 0);
                HitRequest blade = Request(h, target, pin, ContactBand.Blade, HurtZone.Body, 0f, 2);
                h.Resolver.Resolve(in blade, pin, 0);
                h.Bus.Flush();
                Assert.AreEqual(66f * 0.55f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.AreEqual(70f * 0.70f * 0.90f, h.Events.Landed[0].BreakDamage, 1e-3f);
                Assert.AreEqual(66f, h.Events.Landed[1].HealthDamage, 1e-3f);
                Assert.AreEqual(70f * 0.90f, h.Events.Landed[1].BreakDamage, 1e-3f);
            }
        }

        [Test]
        public void Guard_ResidualIsTwentyPercent()
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                Capsule cap = new Capsule(new Vector3(0f, 1.0f, -3f), new Vector3(0f, 1.0f, 3f), 1.5f);
                AttackDefinition bite = h.MakeBossAttack("test.bite", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, cap);
                h.Input.Press(PlayerAction.Guard, 1);
                boss.BeginAttack(bite, 1 + 12 - 12); // contact at tick 13: outside the 8-tick perfect window from press tick 1
                h.Step(40);
                Assert.AreEqual(1, h.Events.Guarded.Count);
                Assert.AreEqual(24f * 0.20f, h.Events.Guarded[0].HealthDamage, 1e-3f);
                Assert.AreEqual(100f - 4.8f, h.Resources.Health, 1e-3f);
            }
        }
    }
}
