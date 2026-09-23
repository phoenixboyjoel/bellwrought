// Bellwrought.Tests.EditMode.Bosses.Morrowfang — the two halves of SOULSLIKE_SPEC §5.1/§5.2 that can only be checked
// from an assembly that sees BOTH the boss and the presentation layer:
//
//   * the victim-reaction ladder's anchors really are Morrowfang's own spec-pinned poise numbers, not two figures that
//     happen to be 30 and 96;
//   * `morrowfang_hurt_heavy` — 42 ticks, full body, authored, in the build since Wave F and reachable only by the
//     boss running into a wall — is the clip a Stagger-tier player hit now plays, through the SAME authored state-table
//     row that StaggerKind.Impact reads. Nothing is hard-coded: break the row and both paths break together.
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("H2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangVictimReactionTests
    {
        private static GameObject Prefab()
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangIds.PrefabPath);
            Assert.IsNotNull(go, MorrowfangIds.PrefabPath + " is missing; run the MorrowfangPrefab generator");
            return go;
        }

        private static TargetAnimationDriver Driver()
        {
            TargetAnimationDriver d = Prefab().GetComponent<TargetAnimationDriver>();
            Assert.IsNotNull(d, "the prefab carries no TargetAnimationDriver");
            return d;
        }

        [Test]
        public void TheLadderAnchorsAreMorrowfangsOwnSpecPinnedPoiseNumbers()
        {
            // §16.4: BreakRecoveryPerSecond = 30, BreakRecoveryDelaySeconds = 3.2. The ladder is "how long does this one
            // blow set the boss's poise back": under a second of recovery is a tap, more than the whole recovery DELAY
            // is the whole animal moving.
            Assert.AreEqual(MorrowfangTuning.BreakRecoveryPerSecond, VictimReaction.JoltBreakDamage, 1e-4f,
                "the jolt anchor is one second of the boss's own Break recovery");
            Assert.AreEqual(MorrowfangTuning.BreakRecoveryPerSecond * MorrowfangTuning.BreakRecoveryDelaySeconds,
                VictimReaction.StaggerBreakDamage, 1e-3f,
                "the stagger anchor is what the boss cannot recover inside its own recovery delay");
            Assert.Less(VictimReaction.StaggerBreakDamage, MorrowfangTuning.BreakThreshold,
                "one blow must not be asked to carry the whole Break meter before the body may move");
        }

        [Test]
        public void TheFullBodyReactionUsesTheAuthoredImpactClip()
        {
            TargetAnimationDriver d = Driver();
            Assert.AreEqual("morrowfang_hurt_heavy", d.BodyReactionClip,
                "the Stagger tier must play the clip the state table already maps to StaggerKind.Impact");
            Assert.AreEqual(d.ClipForStateOrEmpty(BossState.Stagger, StaggerKind.Impact), d.BodyReactionClip,
                "both paths must read the same authored row, or one of them will rot");
        }

        [Test]
        public void TheAuthoredImpactClipIsRealAndIsFortyTwoTicks()
        {
            AnimationClip clip = null;
            string[] guids = AssetDatabase.FindAssets("morrowfang_hurt_heavy");
            for (int i = 0; i < guids.Length && clip == null; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int j = 0; j < all.Length; j++)
                {
                    AnimationClip c = all[j] as AnimationClip;
                    if (c != null && c.name == "morrowfang_hurt_heavy") { clip = c; break; }
                }
            }
            if (clip == null) Assert.Ignore("the rigged Morrowfang FBX is not imported in this checkout");
            Assert.AreEqual(42, Mathf.RoundToInt(clip.length * 60f),
                "SOULSLIKE_SPEC §5 measures the authored full-body hurt clip at 42 ticks");
        }

        [Test]
        public void TheDriverCarriesTheLadderAndTheMaskedLayerItStillNeeds()
        {
            TargetAnimationDriver d = Driver();
            Assert.AreEqual(VictimReaction.JoltBreakDamage, d.JoltBreakDamage, 1e-4f);
            Assert.AreEqual(VictimReaction.StaggerBreakDamage, d.StaggerBreakDamage, 1e-4f);
            Assert.IsTrue(d.HasReactionLayer, "the masked head-and-collar layer carries every tier below Stagger");
            Assert.AreEqual(VictimReaction.MaskedClipTicks, d.ReactionClipTicks,
                "the masked envelope splits the clip's own authored length; if the clip changes, VictimReaction must too");
        }

        [Test]
        public void TheBodyTierIsReachableByTheMaulAndNotByAGlaiveJab()
        {
            // Applied Break = authored x weapon.BreakMultiplier x hurtbox.breakMultiplier. Morrowfang's body is 1.00.
            // maul.heavy: 96 x 1.32 = 126.7. glaive.light1: 15 x 0.90 = 13.5.
            Assert.AreEqual(VictimReactionTier.Stagger,
                VictimReaction.TierFor(96f * 1.32f, 70f, InterruptClass.Medium,
                    MorrowfangTuning.BreakRecoveryPerSecond,
                    MorrowfangTuning.BreakRecoveryPerSecond * MorrowfangTuning.BreakRecoveryDelaySeconds));
            Assert.AreEqual(VictimReactionTier.Recoil,
                VictimReaction.TierFor(15f * 0.90f, 20f, InterruptClass.Light,
                    MorrowfangTuning.BreakRecoveryPerSecond,
                    MorrowfangTuning.BreakRecoveryPerSecond * MorrowfangTuning.BreakRecoveryDelaySeconds));
        }
    }
}
