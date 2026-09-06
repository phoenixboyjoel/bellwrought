// Critic cycle 1, ranked defect 2 (P0): a zero-scale contact band must be a pass-through, not a hit that eats the
// once-per-target instance. These tests pin the three halves of the fix:
//   * the resolver ignores a zero-scale band outright (no registration, no HitContact/HitLanded, no hit-stop/impulse),
//   * HitDetection never emits a request for a zero-scale link and, when several links of one shape set touch the same
//     target on the same tick, sends the highest-scale band (Maul head over Maul haft, Glaive blade over Glaive shaft),
//   * the synthesized placeholder track carries every chain link, so the Maul's r0.22 head reaches the effigy at the
//     Lab kit's 1.7 m spacing (PracticeEffigyScenario.DefaultStandoffMetres) instead of only the r0.06 haft.
// The expected (attack × weapon × band) rows were derived from an offline replica of HitShapeSynthesizer +
// CapsuleMath + HitDetection.SweepWindow over Data/Weapons/attacks.json and the effigy hurtbox stack; a red row here
// means the arc, the chain or the effigy hurtboxes moved and the damage a player sees changed with them.
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class ContactBandTests
    {
        /// <summary>Lab kit spacing (PracticeEffigyScenario.DefaultStandoffMetres; Bosses is not referenced from this assembly).</summary>
        private const float KitStandoffMetres = 1.7f;

        /// <summary>The Practice Effigy hurtbox stack (PracticeEffigyDefinition.DefaultHurtboxes) in the same order, zone multipliers 1/1.</summary>
        private static DummyTarget AddEffigy(CombatHarness h, float standoff = KitStandoffMetres)
        {
            DummyTarget d = h.AddDummy(new Vector3(0f, 0f, standoff), 180f, false);
            d.BodyRadius = 0.5f;
            d.BodyHeight = 2.05f;
            d.ChestHeight = 1.15f;
            d.HeadMultiplier = ZoneMultipliers.One;
            d.CrownMultiplier = ZoneMultipliers.One;
            d.AddHurtbox(new Vector3(0f, 0.85f, 0f), new Vector3(0f, 1.45f, 0f), 0.50f, HurtZone.Body, SurfaceFamily.Iron);
            d.AddHurtbox(new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.22f, 0f), 0.40f, HurtZone.Leg, SurfaceFamily.Stone);
            d.AddHurtbox(new Vector3(0f, 1.90f, 0f), new Vector3(0f, 2.05f, 0f), 0.30f, HurtZone.Head, SurfaceFamily.Brass);
            return d;
        }

        /// <summary>Player-team attacker parked at the origin facing +Z, carrying the weapon's Break multiplier.</summary>
        private static ScriptedAttacker AddKitAttacker(CombatHarness h, WeaponId weapon)
        {
            ScriptedAttacker a = h.AddAttacker(Vector3.zero, 0f);
            a.Team = Team.Player;
            a.BreakMultiplierValue = h.Catalog.Weapon(weapon).BreakMultiplier;
            return a;
        }

        private static HitRequest Request(CombatHarness h, ICombatant attacker, DummyTarget target, AttackDefinition def, ContactBand band, HurtZone zone, uint seq)
        {
            return new HitRequest(AttackInstanceId.Mint(attacker.Id, seq), attacker.Id, target.Id, def.IdHash, h.Tick, 0.5f, 0, zone, SurfaceFamily.Iron, band,
                new Vector3(0f, 1f, 1.2f), Vector3.back, 0f, false, 0);
        }

        // ------------------------------------------------------------------ zero band

        [Test]
        public void EM_ZeroBand_PassesThrough()
        {
            // (a) resolver contract: a zero-scale band is ignored before anything is registered or published.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                DummyTarget effigy = AddEffigy(h);
                ScriptedAttacker attacker = AddKitAttacker(h, WeaponId.GraveMaul);
                AttackDefinition l1 = h.Catalog.Find("maul.light1");
                Assert.IsNotNull(l1, "maul.light1 must exist in the catalog");

                HitRequest haft = Request(h, attacker, effigy, l1, ContactBand.Haft, HurtZone.Body, 1);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in haft, l1, 0), "the haft band scales damage and Break to 0: pass through");
                h.Bus.Flush();
                Assert.AreEqual(0, h.Events.Landed.Count, "a pass-through publishes no HitLanded");
                Assert.AreEqual(0, h.Events.Contacts.Count, "a pass-through publishes no HitContact");
                Assert.AreEqual(0, h.Events.Rejected.Count, "a pass-through is not a rejected hit either (it never reached the target)");
                Assert.AreEqual(0, h.Events.HitStops.Count, "a pass-through requests no hit-stop");
                Assert.AreEqual(0, h.Events.Impulses.Count, "a pass-through requests no camera impulse");
                Assert.AreEqual(0, effigy.HealthDamageCalls, "a pass-through never reaches IDamageable");
                Assert.AreEqual(0, effigy.BreakCalls, "a pass-through never reaches IBreakable");
                Assert.IsFalse(h.Resolver.HasHit(haft.Instance, effigy.Id), "a pass-through must NOT consume the once-per-target instance");

                // the same instance, now on the head band: the hit the player was owed still lands, at full catalog damage
                HitRequest head = Request(h, attacker, effigy, l1, ContactBand.Head, HurtZone.Body, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in head, l1, 0));
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(31f, h.Events.Landed[0].HealthDamage, 1e-3f, "Low Toll deals its catalog damage on the head band");
                Assert.AreEqual(35f * 1.32f, h.Events.Landed[0].BreakDamage, 1e-3f, "Break carries the Maul's 1.32 weapon multiplier");
                Assert.IsTrue(h.Resolver.HasHit(head.Instance, effigy.Id), "the head contact does consume the instance");
            }

            // (b) detection contract: the haft physically overlaps the effigy first, and is still not what resolves.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                DummyTarget effigy = AddEffigy(h);
                ScriptedAttacker attacker = AddKitAttacker(h, WeaponId.GraveMaul);
                AttackDefinition l1 = h.Catalog.Find("maul.light1");
                attacker.BeginAttack(l1, h.Tick + 1);

                HitDetection.ActiveShape[] shapes = new HitDetection.ActiveShape[8];
                bool haftOverlapped = false;
                bool sawZeroScaleShape = false;
                for (int i = 0; i < 90; i++)
                {
                    h.Step();
                    int n = h.Detection.CopyActiveShapes(h.Tick, shapes);
                    for (int s = 0; s < n && s < shapes.Length; s++)
                    {
                        if (shapes[s].Band != ContactBand.Haft) continue;
                        sawZeroScaleShape |= shapes[s].ZeroScale;
                        for (int hb = 0; hb < effigy.HurtboxCount; hb++)
                        {
                            Capsule hurt; HurtZone zone; SurfaceFamily surface;
                            effigy.GetHurtbox(hb, h.Tick, 1f, out hurt, out zone, out surface);
                            Capsule haftShape = shapes[s].Shape;
                            Vector3 point, normal; float dist;
                            if (CapsuleMath.Overlap(in haftShape, in hurt, out point, out normal, out dist)) haftOverlapped = true;
                        }
                    }
                }
                Assert.IsTrue(sawZeroScaleShape, "the haft link must be reported as a zero-scale (pass-through) shape to the overlay");
                Assert.IsTrue(haftOverlapped, "at 1.7 m the haft really does sweep through the effigy — otherwise this test proves nothing");
                Assert.AreEqual(1, h.Detection.RequestsEmitted, "one request for the instance, not one per link");
                Assert.AreEqual(1, h.Events.Contacts.Count);
                Assert.AreEqual(ContactBand.Head, h.Events.Contacts[0].Band, "the head band wins over the overlapping haft");
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(31f, h.Events.Landed[0].HealthDamage, 1e-3f);
                Assert.Greater(h.Events.HitStops.Count, 0, "a real contact does request hit-stop");
            }
        }

        // ------------------------------------------------------------------ the kit's headline row

        [Test]
        public void EM_Contact_MaulLight1_DealsCatalogDamage()
        {
            // The full player path: Grave Maul equipped, one Light press, the Lab effigy at kit spacing.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                DummyTarget effigy = AddEffigy(h);
                h.Input.Press(PlayerAction.Light, 2);
                h.Step(90);
                Assert.AreEqual(1, h.Events.Landed.Count, "Low Toll must land exactly once on the effigy");
                Assert.AreEqual(31f, h.Events.Landed[0].HealthDamage, 1e-3f, "catalog damage, not a zero-scale haft tap");
                Assert.AreEqual(35f * 1.32f, h.Events.Landed[0].BreakDamage, 1e-3f);
                Assert.AreEqual(ContactBand.Head, h.Events.Contacts[0].Band);
                Assert.AreEqual(31f, effigy.MaxHealth - effigy.Health, 1e-3f, "the effigy actually lost the health");
                Assert.AreEqual(0.07f, h.Events.Landed[0].HitStopRequested, 1e-4f, "per-weapon hit-stop (maul light) reaches presentation");
                Assert.AreEqual(0.20f, h.Events.Landed[0].ImpulseRequested, 1e-4f, "per-weapon impulse (maul light) within the §24.8 light cap");
            }
        }

        // ------------------------------------------------------------------ (attack × weapon × band) damage table

        [Test]
        public void EM_Damage_BandTable_ScalesEveryPlayerAttack()
        {
            // Pure data table: every player attack that deals damage, resolved once per contact band. A band whose
            // damage AND Break scales are both 0 passes through; every other band scales the catalog row exactly.
            ContactBand[] bands = { ContactBand.Blade, ContactBand.Shaft, ContactBand.Head, ContactBand.Haft };
            int rows = 0;
            List<string> ids = new List<string>();
            using (CombatHarness probe = new CombatHarness())
            {
                for (int i = 0; i < probe.Catalog.Attacks.Count; i++)
                {
                    AttackDefinition d = probe.Catalog.Attacks[i];
                    if (d.Owner == AttackOwner.Player && d.HealthDamage > 0f) ids.Add(d.Id);
                }
            }
            for (int i = 0; i < ids.Count; i++)
            {
                for (int b = 0; b < bands.Length; b++)
                {
                    // one harness per row: the dummy's Break meter latches at its threshold and its health is finite,
                    // so a shared target would silently zero the later rows.
                    using (CombatHarness h = new CombatHarness())
                    {
                        DummyTarget effigy = AddEffigy(h);
                        ScriptedAttacker attacker = h.AddAttacker(Vector3.zero, 0f);
                        attacker.Team = Team.Player;
                        AttackDefinition def = h.Catalog.Find(ids[i]);
                        WeaponDefinition weapon = h.Catalog.WeaponOf(def);
                        attacker.BreakMultiplierValue = weapon != null ? weapon.BreakMultiplier : 1f;
                        float bandDamage, bandBreak;
                        def.ContactBands.Scale(bands[b], out bandDamage, out bandBreak);
                        HitRequest req = Request(h, attacker, effigy, def, bands[b], HurtZone.Body, 1);
                        HitOutcome outcome = h.Resolver.Resolve(in req, def, 0);
                        h.Bus.Flush();
                        rows++;
                        string row = def.Id + " x " + bands[b];
                        if (bandDamage <= 0f && bandBreak <= 0f)
                        {
                            Assert.AreEqual(HitOutcome.Ignored, outcome, row + ": a zero-scale band passes through");
                            Assert.AreEqual(0, h.Events.Landed.Count, row + ": no HitLanded");
                            Assert.AreEqual(0, h.Events.Contacts.Count, row + ": no HitContact");
                            Assert.IsFalse(h.Resolver.HasHit(req.Instance, effigy.Id), row + ": no registration");
                            continue;
                        }
                        Assert.AreEqual(HitOutcome.HitLanded, outcome, row + ": a scaling band lands");
                        Assert.AreEqual(1, h.Events.Landed.Count, row + ": exactly one HitLanded");
                        Assert.AreEqual(def.HealthDamage * bandDamage, h.Events.Landed[0].HealthDamage, 1e-3f, row + ": damage = catalog x band");
                        Assert.AreEqual(def.BreakDamage * bandBreak * attacker.BreakMultiplierValue, h.Events.Landed[0].BreakDamage, 1e-3f,
                            row + ": Break = catalog x band x weapon multiplier");
                    }
                }
            }
            Assert.GreaterOrEqual(rows, 4 * 20, "the table must cover every damaging player attack on all four bands");
        }

        // ------------------------------------------------------------------ which band the kit actually lands at 1.7 m

        // Expected band / damage / Break for one swing of each kit move against the Practice Effigy stack at the Lab's
        // 1.7 m spacing, attacker root static at the origin. Break includes the weapon multiplier (vigil 1.00, maul 1.32,
        // glaive 0.90). Whiffs at this spacing are asserted separately in EM_Contact_KitSpacing_KnownWhiffs.
        [TestCase("vigil.light1", WeaponId.VigilBlade, ContactBand.Blade, 22f, 18f)]
        [TestCase("vigil.light2", WeaponId.VigilBlade, ContactBand.Blade, 25f, 21f)]
        [TestCase("vigil.light3", WeaponId.VigilBlade, ContactBand.Blade, 33f, 34f)]
        [TestCase("vigil.heavy", WeaponId.VigilBlade, ContactBand.Blade, 50f, 60f)]
        [TestCase("vigil.charged", WeaponId.VigilBlade, ContactBand.Blade, 72f, 86f)]
        [TestCase("vigil.dodgeattack", WeaponId.VigilBlade, ContactBand.Blade, 29f, 25f)]
        [TestCase("vigil.counter", WeaponId.VigilBlade, ContactBand.Blade, 42f, 58f)]
        [TestCase("vigil.art.deflectcut", WeaponId.VigilBlade, ContactBand.Blade, 78f, 115f)]
        [TestCase("vigil.art.timeoutcut", WeaponId.VigilBlade, ContactBand.Blade, 42f, 35f)]
        [TestCase("maul.light1", WeaponId.GraveMaul, ContactBand.Head, 31f, 46.2f)]
        [TestCase("maul.light2", WeaponId.GraveMaul, ContactBand.Head, 36f, 55.44f)]
        [TestCase("maul.light3", WeaponId.GraveMaul, ContactBand.Head, 49f, 89.76f)]
        [TestCase("maul.heavy", WeaponId.GraveMaul, ContactBand.Head, 70f, 126.72f)]
        [TestCase("maul.charged", WeaponId.GraveMaul, ContactBand.Head, 96f, 178.2f)]
        [TestCase("maul.dodgeattack", WeaponId.GraveMaul, ContactBand.Head, 42f, 63.36f)]
        [TestCase("maul.counter", WeaponId.GraveMaul, ContactBand.Head, 61f, 121.44f)]
        [TestCase("maul.art.land", WeaponId.GraveMaul, ContactBand.Head, 104f, 237.6f)]
        [TestCase("glaive.light1", WeaponId.ThornGlaive, ContactBand.Blade, 20f, 13.5f)]
        [TestCase("glaive.light2", WeaponId.ThornGlaive, ContactBand.Blade, 24f, 17.1f)]
        [TestCase("glaive.light3", WeaponId.ThornGlaive, ContactBand.Blade, 31f, 26.1f)]
        [TestCase("glaive.heavy", WeaponId.ThornGlaive, ContactBand.Blade, 46f, 43.2f)]
        [TestCase("glaive.charged", WeaponId.ThornGlaive, ContactBand.Blade, 66f, 63f)]
        [TestCase("glaive.dodgeattack", WeaponId.ThornGlaive, ContactBand.Blade, 28f, 18.9f)]
        [TestCase("glaive.counter", WeaponId.ThornGlaive, ContactBand.Shaft, 30.4f, 37.44f)]
        [TestCase("glaive.utility", WeaponId.ThornGlaive, ContactBand.Blade, 5f, 27f)]
        [TestCase("glaive.art.part1", WeaponId.ThornGlaive, ContactBand.Blade, 34f, 27f)]
        [TestCase("glaive.art.part2", WeaponId.ThornGlaive, ContactBand.Blade, 39f, 30.6f)]
        [TestCase("glaive.art.part3", WeaponId.ThornGlaive, ContactBand.Blade, 52f, 57.6f)]
        public void EM_Contact_KitSpacing_LandsBusinessEnd(string attackId, WeaponId weapon, ContactBand expectedBand, float expectedDamage, float expectedBreak)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                DummyTarget effigy = AddEffigy(h);
                ScriptedAttacker attacker = AddKitAttacker(h, weapon);
                AttackDefinition def = h.Catalog.Find(attackId);
                Assert.IsNotNull(def, attackId + " must exist in the catalog");
                Assert.IsNotNull(def.HitShapes, attackId + " must carry a hit-shape track");
                Assert.IsFalse(def.HitShapes.IsEmpty, attackId + " must carry a non-empty hit-shape track");
                attacker.BeginAttack(def, h.Tick + 1);
                h.Step(180);
                Assert.AreEqual(1, h.Events.Landed.Count, attackId + ": exactly one contact at 1.7 m");
                Assert.AreEqual(expectedBand, h.Events.Contacts[0].Band, attackId + ": the band the player is shown");
                Assert.AreEqual(expectedDamage, h.Events.Landed[0].HealthDamage, 1e-2f, attackId + ": health damage");
                Assert.AreEqual(expectedBreak, h.Events.Landed[0].BreakDamage, 1e-2f, attackId + ": Break damage");
                float bandDamage, bandBreak;
                def.ContactBands.Scale(h.Events.Contacts[0].Band, out bandDamage, out bandBreak);
                Assert.IsTrue(bandDamage > 0f || bandBreak > 0f, attackId + ": a kit swing must never resolve on a pass-through band");
            }
        }

        [Test]
        public void EM_Contact_KitSpacing_KnownWhiffs()
        {
            // Documented misses at 1.7 m: the two short pommel/shove utilities (reach ×0.40 and ×0.32) and the two
            // no-hitbox openers (Vigil stance, Maul leap). They must miss cleanly — no request, no feedback.
            string[] whiffs = { "vigil.utility", "maul.utility", "vigil.art.stance", "maul.art.leap" };
            WeaponId[] kits = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.VigilBlade, WeaponId.GraveMaul };
            for (int i = 0; i < whiffs.Length; i++)
            {
                using (CombatHarness h = new CombatHarness(kits[i]))
                {
                    AddEffigy(h);
                    ScriptedAttacker attacker = AddKitAttacker(h, kits[i]);
                    AttackDefinition def = h.Catalog.Find(whiffs[i]);
                    Assert.IsNotNull(def, whiffs[i] + " must exist in the catalog");
                    attacker.BeginAttack(def, h.Tick + 1);
                    h.Step(180);
                    Assert.AreEqual(0, h.Detection.RequestsEmitted, whiffs[i] + " does not reach the effigy at 1.7 m");
                    Assert.AreEqual(0, h.Events.Landed.Count, whiffs[i] + ": no HitLanded");
                    Assert.AreEqual(0, h.Events.HitStops.Count, whiffs[i] + ": a whiff requests no hit-stop");
                }
            }
        }
    }
}
