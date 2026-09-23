// Bellwrought.Tests.EditMode.Presentation — SOULSLIKE_SPEC §10 criterion 6, made falsifiable:
//
//   "a light hit and a heavy hit are distinguishable through each channel independently — animation, audio, VFX, HUD —
//    with the boss's body moving on heavy hits."
//
// Audio is another lane's. This fixture pins ANIMATION, VFX and HUD, and it is written so it can return a NEGATIVE
// rather than only confirming that something fired:
//
//   * the reference pair is read out of the SHIPPING catalog (Data/Weapons/attacks.json) rather than typed in here, so
//     a change to glaive.light1 or maul.heavy moves the test with it;
//   * every channel is asserted to DIFFER between the pair, one assertion each. Collapse any one of them - put the
//     VFX gate back on InterruptClass, flatten the reaction tiers, take the trail off the health bar - and exactly
//     that assertion fails, naming the channel;
//   * the ladder is asserted to be monotone and to produce more than one tier across the whole catalog, which is what
//     fails if someone "simplifies" it into a constant;
//   * and the body tier is asserted to stay RARE, which is what fails if someone makes every hit stagger the boss and
//     breaks Docs/PLAYING.md's "a souls boss should not stagger from every tap".
using System;
using System.Collections.Generic;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("H2")]
    public sealed class VictimReactionTests
    {
        private const string CatalogPath = "Assets/Bellwrought/Data/Weapons/attacks.json";

        // Morrowfang's authored hurtbox Break multipliers (MorrowfangTuning.cs:101-107). Presentation may not
        // reference the boss assemblies, so they are restated here; MorrowfangVictimReactionTests cross-checks the
        // ANCHORS against MorrowfangTuning from the assembly that can see it.
        private const float BodyBreakMultiplier = 1.00f;
        private const float CollarBreakMultiplier = 1.45f;
        private const float HeadBreakMultiplier = 1.25f;

        // Assigned by JsonUtility, never by this file.
#pragma warning disable 649
        [Serializable]
        private sealed class Row
        {
            public string id;
            public string weapon;
            public float damage;
            public float breakDamage;
            public string interruptClass;
        }

        [Serializable]
        private sealed class WeaponRow
        {
            public string id;
            public float breakMultiplier;
        }

        [Serializable]
        private sealed class Catalog
        {
            public Row[] attacks;
            public WeaponRow[] weapons;
        }
#pragma warning restore 649

        private static Catalog _catalog;

        private static Catalog Load()
        {
            if (_catalog != null) return _catalog;
            string full = System.IO.Path.Combine(GetProjectRoot(), CatalogPath);
            Assert.IsTrue(System.IO.File.Exists(full), CatalogPath + " is missing");
            _catalog = JsonUtility.FromJson<Catalog>(System.IO.File.ReadAllText(full));
            Assert.IsNotNull(_catalog, "attacks.json did not parse");
            Assert.IsNotNull(_catalog.attacks, "attacks.json has no attacks array");
            Assert.IsNotNull(_catalog.weapons, "attacks.json has no weapons array");
            return _catalog;
        }

        private static string GetProjectRoot()
        {
            // Application.dataPath is <project>/Assets.
            string assets = Application.dataPath.Replace('\\', '/');
            int cut = assets.LastIndexOf("/Assets", StringComparison.Ordinal);
            return cut > 0 ? assets.Substring(0, cut) : assets;
        }

        private static float WeaponBreak(Catalog c, string weaponId)
        {
            for (int i = 0; i < c.weapons.Length; i++)
                if (string.Equals(c.weapons[i].id, weaponId, StringComparison.Ordinal))
                    return c.weapons[i].breakMultiplier > 0f ? c.weapons[i].breakMultiplier : 1f;
            return 1f;
        }

        private static Row Find(Catalog c, string id)
        {
            for (int i = 0; i < c.attacks.Length; i++)
                if (string.Equals(c.attacks[i].id, id, StringComparison.Ordinal))
                    return c.attacks[i];
            Assert.Fail("attacks.json has no row '" + id + "'");
            return null;
        }

        private static InterruptClass ClassOf(Row r)
        {
            switch (r.interruptClass)
            {
                case "Medium": return InterruptClass.Medium;
                case "Heavy": return InterruptClass.Heavy;
                case "Grab": return InterruptClass.Grab;
                default: return InterruptClass.Light;
            }
        }

        /// <summary>Applied Break for one row against one hurtbox multiplier — the number that reaches HitLanded.BreakDamage.</summary>
        private static float Applied(Catalog c, Row r, float hurtboxMultiplier)
        {
            string weapon = string.IsNullOrEmpty(r.weapon) ? r.id.Split('.')[0] : r.weapon;
            return r.breakDamage * WeaponBreak(c, weapon) * hurtboxMultiplier;
        }

        private static VictimReactionSpec SpecFor(Catalog c, Row r, float hurtbox, bool bodyAvailable)
        {
            return VictimReaction.For(Applied(c, r, hurtbox), r.damage, ClassOf(r),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage, 42, bodyAvailable);
        }

        // ------------------------------------------------------------------ the pair SOULSLIKE_SPEC §5 names

        [Test]
        public void ReferencePair_IsStillTheSmallestAndTheNamedHeavy()
        {
            Catalog c = Load();
            Row light = Find(c, "glaive.light1");
            Row heavy = Find(c, "maul.heavy");
            Assert.AreEqual(20f, light.damage, 0.01f, "glaive.light1 is the 20-damage reference in SOULSLIKE_SPEC §5");
            Assert.AreEqual(96f, heavy.breakDamage, 0.01f, "maul.heavy is the 96-Break reference in SOULSLIKE_SPEC §5");
            // Both are what the audit called indistinguishable: 0.55 vs 0.80 of one blend weight.
            Assert.AreEqual(InterruptClass.Light, ClassOf(light));
            Assert.AreEqual(InterruptClass.Medium, ClassOf(heavy));
        }

        [Test]
        public void Animation_TheAttackSelectsTheReaction_NotOneClipAtTwoWeights()
        {
            Catalog c = Load();
            VictimReactionSpec light = SpecFor(c, Find(c, "glaive.light1"), BodyBreakMultiplier, true);
            VictimReactionSpec heavy = SpecFor(c, Find(c, "maul.heavy"), BodyBreakMultiplier, true);

            Assert.AreEqual(VictimReactionTier.Recoil, light.Tier, "a 15-Break glaive jab must stay a tap");
            Assert.AreEqual(VictimReactionTier.Stagger, heavy.Tier, "the 96-Break maul heavy must reach the body tier");
            Assert.IsFalse(light.FullBody, "a tap must not move the boss's body (Docs/PLAYING.md)");
            Assert.IsTrue(heavy.FullBody, "SOULSLIKE_SPEC §10.6: the boss's body must move on heavy hits");
            Assert.AreNotEqual(light.TotalTicks, heavy.TotalTicks,
                "the two reactions must differ in LENGTH, not only in amplitude (KNOCKBACK_PARAM_ST's ContTime/decTime)");
        }

        [Test]
        public void Animation_EvenWhenTheBodyRefuses_TheHeavyStillReadsHarderThanTheLight()
        {
            Catalog c = Load();
            // The boss is mid-swing: hyperarmor. The heavy must still not collapse onto the light.
            VictimReactionSpec light = SpecFor(c, Find(c, "glaive.light1"), BodyBreakMultiplier, false);
            VictimReactionSpec heavy = SpecFor(c, Find(c, "maul.heavy"), BodyBreakMultiplier, false);
            Assert.IsFalse(heavy.FullBody, "hyperarmor: a committed boss does not play a full-body hurt clip");
            Assert.Greater(heavy.LayerWeight, light.LayerWeight, "the absorbed heavy must still weigh more");
            Assert.Greater(heavy.HoldTicks, light.HoldTicks, "the absorbed heavy must still be HELD longer");
            Assert.AreEqual(VictimReaction.MaskedClipTicks, light.TotalTicks, "the masked clip's authored length must not move");
            Assert.AreEqual(VictimReaction.MaskedClipTicks, heavy.TotalTicks, "the masked clip's authored length must not move");
        }

        [Test]
        public void Animation_TheEnvelopeIsAHoldThenALinearDecay()
        {
            VictimReactionSpec s = VictimReaction.For(50f, 40f, InterruptClass.Medium,
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage, 42, true);
            Assert.AreEqual(s.LayerWeight, s.WeightAt(0), 1e-4f, "flat at the start of the hold");
            Assert.AreEqual(s.LayerWeight, s.WeightAt(s.HoldTicks - 1), 1e-4f, "flat to the end of the hold");
            Assert.Less(s.WeightAt(s.HoldTicks + 1), s.LayerWeight, "the decay must start after the hold");
            Assert.AreEqual(0f, s.WeightAt(s.TotalTicks), 1e-4f, "and reach zero at the end");
            for (int t = s.HoldTicks; t < s.TotalTicks - 1; t++)
                Assert.GreaterOrEqual(s.WeightAt(t), s.WeightAt(t + 1), "the decay must be monotone at tick " + t);
        }

        // ------------------------------------------------------------------ VFX

        [Test]
        public void Vfx_HeavyContactGate_SeparatesThePair_AndVariesInsideIt()
        {
            Catalog c = Load();
            Row light = Find(c, "glaive.light1");
            Row heavy = Find(c, "maul.heavy");
            Row middle = Find(c, "vigil.heavy");

            VictimReactionTier lightTier = VictimReaction.TierFor(Applied(c, light, BodyBreakMultiplier), light.damage, ClassOf(light),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
            VictimReactionTier heavyTier = VictimReaction.TierFor(Applied(c, heavy, BodyBreakMultiplier), heavy.damage, ClassOf(heavy),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);

            Assert.IsFalse(VictimReaction.WantsHeavyContact(lightTier, ClassOf(light), ReactionKind.None),
                "a jab must not throw the heavy contact cue");
            Assert.IsTrue(VictimReaction.WantsHeavyContact(heavyTier, ClassOf(heavy), ReactionKind.None),
                "maul.heavy must throw it — the shipped gate never did, because a boss reaction is always None");

            // ...and the cue is not binary inside the gate: an uncharged vigil heavy must be quieter than a maul heavy.
            float mid = VictimReaction.HeavyContactIntensity(Applied(c, middle, BodyBreakMultiplier), VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
            float top = VictimReaction.HeavyContactIntensity(Applied(c, heavy, BodyBreakMultiplier), VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
            Assert.Less(mid, top, "the heavy contact cue must vary with the blow, not just switch on");
            Assert.GreaterOrEqual(mid, 0f);
            Assert.LessOrEqual(top, 1f);
        }

        [Test]
        public void Vfx_TheShippedGateWasDeadOnBosses_AndTheNewOneIsNot()
        {
            Catalog c = Load();
            // The shipped gate: `Severity >= Heavy || reaction is HeavyStagger/Knockdown`. On a boss the reaction is
            // always None, so it collapsed to InterruptClass == Heavy. Count both over the catalog, on the body.
            int old = 0, now = 0, damaging = 0;
            for (int i = 0; i < c.attacks.Length; i++)
            {
                Row r = c.attacks[i];
                if (r.breakDamage <= 0f && r.damage <= 0f) continue;
                damaging++;
                bool shipped = ClassOf(r) >= InterruptClass.Heavy;   // the whole of the old gate, on a boss target
                if (shipped) old++;
                VictimReactionTier tier = VictimReaction.TierFor(Applied(c, r, BodyBreakMultiplier), r.damage, ClassOf(r),
                    VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
                bool gated = VictimReaction.WantsHeavyContact(tier, ClassOf(r), ReactionKind.None);
                if (gated) now++;
                if (shipped) Assert.IsTrue(gated, r.id + " used to spawn a heavy contact and must not stop");
            }
            Assert.Greater(damaging, 20, "the catalog should carry twenty-odd damaging attacks");
            Assert.Greater(now, old, "the re-gated heavy contact must be reachable by more of the kit than the InterruptClass gate was");
            Assert.Less(now, damaging, "…and must not fire on everything, or it discriminates nothing");
        }

        // ------------------------------------------------------------------ HUD

        [Test]
        public void Hud_TheTrailIsLongerAndDeeperForTheHeavy()
        {
            Catalog c = Load();
            const float bossMaxHealth = 1180f;   // MorrowfangTuning.MaxHealth, spec-pinned §16.4
            Row light = Find(c, "glaive.light1");
            Row heavy = Find(c, "maul.heavy");

            HudBarAnimator a = new HudBarAnimator();
            a.Reset(1f);
            a.Set(1f - light.damage / bossMaxHealth, 0);
            a.Advance(0);
            float lightTrail = a.Chip - a.Fill;
            int lightTicks = a.TicksRemaining(0);

            HudBarAnimator b = new HudBarAnimator();
            b.Reset(1f);
            b.Set(1f - heavy.damage / bossMaxHealth, 0);
            b.Advance(0);
            float heavyTrail = b.Chip - b.Fill;

            Assert.Greater(heavyTrail, lightTrail * 2f, "the heavy's trail must be visibly deeper, not marginally");
            Assert.Greater(lightTicks, 0, "even a jab must leave a trail — the bar used to snap");
            // And the live bar still reads the damage on its own frame: no easing in on the way down.
            Assert.AreEqual(1f - heavy.damage / bossMaxHealth, b.Fill, 1e-5f, "the live bar must still be instant");
        }

        // ------------------------------------------------------------------ properties of the ladder itself

        [Test]
        public void Ladder_IsMonotone_AndProducesMoreThanOneTierAcrossTheCatalog()
        {
            Catalog c = Load();
            HashSet<VictimReactionTier> seen = new HashSet<VictimReactionTier>();
            List<KeyValuePair<float, VictimReactionTier>> pairs = new List<KeyValuePair<float, VictimReactionTier>>();
            for (int i = 0; i < c.attacks.Length; i++)
            {
                Row r = c.attacks[i];
                if (r.breakDamage <= 0f && r.damage <= 0f) continue;
                float applied = Applied(c, r, BodyBreakMultiplier);
                VictimReactionTier tier = VictimReaction.TierFor(applied, r.damage, ClassOf(r),
                    VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
                seen.Add(tier);
                pairs.Add(new KeyValuePair<float, VictimReactionTier>(applied, tier));
            }
            Assert.GreaterOrEqual(seen.Count, 3, "the catalog must exercise at least three tiers, or the ladder is decorative");
            pairs.Sort((x, y) => x.Key.CompareTo(y.Key));
            for (int i = 1; i < pairs.Count; i++)
                Assert.GreaterOrEqual((int)pairs[i].Value, (int)pairs[i - 1].Value,
                    "a harder blow must never buy a softer reaction (" + pairs[i].Key + " vs " + pairs[i - 1].Key + ")");
        }

        [Test]
        public void Ladder_TheBodyTierStaysRare()
        {
            Catalog c = Load();
            int damaging = 0, body = 0;
            for (int i = 0; i < c.attacks.Length; i++)
            {
                Row r = c.attacks[i];
                if (r.breakDamage <= 0f && r.damage <= 0f) continue;
                damaging++;
                if (VictimReaction.TierFor(Applied(c, r, BodyBreakMultiplier), r.damage, ClassOf(r),
                        VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage) == VictimReactionTier.Stagger) body++;
            }
            Assert.Greater(body, 0, "SOULSLIKE_SPEC §10.6: something must be able to move the boss's body");
            Assert.LessOrEqual(body, damaging / 3,
                "Docs/PLAYING.md: a souls boss should not stagger from every tap — " + body + " of " + damaging +
                " attacks reach the body tier on the BODY hurtbox");
        }

        [Test]
        public void Ladder_WhereYouHitMovesTheTier()
        {
            Catalog c = Load();
            Row r = Find(c, "vigil.charged");
            VictimReactionTier onBody = VictimReaction.TierFor(Applied(c, r, BodyBreakMultiplier), r.damage, ClassOf(r),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
            VictimReactionTier onCollar = VictimReaction.TierFor(Applied(c, r, CollarBreakMultiplier), r.damage, ClassOf(r),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage);
            Assert.Greater((int)onCollar, (int)onBody,
                "the authored hurtbox Break multipliers must be able to move a blow up a tier (collar 1.45 vs body 1.00)");
            Assert.AreNotEqual(VictimReactionTier.None, VictimReaction.TierFor(Applied(c, r, HeadBreakMultiplier), r.damage, ClassOf(r),
                VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage));
        }

        [Test]
        public void BreakLockedHits_FallBackToTheAuthoredClass_AndNeverReachTheBodyTier()
        {
            // While a boss is Broken, in its riposte window or clamped at a phase floor, Break intake is frozen and
            // every hit reports 0 Break however hard it was (SHARED_CONTRACTS §5.2). It must still be acknowledged,
            // and it must NOT knock about a boss that is already on the floor.
            Assert.AreEqual(VictimReactionTier.Recoil,
                VictimReaction.TierFor(0f, 20f, InterruptClass.Light, VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage));
            Assert.AreEqual(VictimReactionTier.Jolt,
                VictimReaction.TierFor(0f, 96f, InterruptClass.Heavy, VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage));
            Assert.AreEqual(VictimReactionTier.None,
                VictimReaction.TierFor(0f, 0f, InterruptClass.Heavy, VictimReaction.JoltBreakDamage, VictimReaction.StaggerBreakDamage),
                "a refused hit is not an acknowledgement");
        }

        [Test]
        public void Anchors_AreTheSpecPinnedPoiseNumbers()
        {
            // MorrowfangTuning.BreakRecoveryPerSecond = 30 and BreakRecoveryDelaySeconds = 3.2, both spec-pinned §16.4.
            // MorrowfangVictimReactionTests asserts this against the constants themselves, from the assembly that can
            // see them; this restates the arithmetic so the file that OWNS the ladder fails too.
            Assert.AreEqual(30f, VictimReaction.JoltBreakDamage, 1e-4f);
            Assert.AreEqual(30f * 3.2f, VictimReaction.StaggerBreakDamage, 1e-3f);
        }

        [Test]
        public void Anchors_AreOverridableWithoutBreakingTheOrdering()
        {
            // A later warden authors its own poise numbers; the ladder has to travel with them.
            const float jolt = 12f, stagger = 40f;
            Assert.AreEqual(VictimReactionTier.Recoil, VictimReaction.TierFor(9f, 10f, InterruptClass.Light, jolt, stagger));
            Assert.AreEqual(VictimReactionTier.Jolt, VictimReaction.TierFor(20f, 10f, InterruptClass.Light, jolt, stagger));
            Assert.AreEqual(VictimReactionTier.Stagger, VictimReaction.TierFor(41f, 10f, InterruptClass.Light, jolt, stagger));
            // Nonsense input must degrade to the defaults rather than divide by zero.
            Assert.AreEqual(VictimReactionTier.Stagger, VictimReaction.TierFor(200f, 10f, InterruptClass.Light, 0f, 0f));
            Assert.AreEqual(0f, VictimReaction.Force01(0f, 0f, 0f), 1e-4f);
        }

    }
}
