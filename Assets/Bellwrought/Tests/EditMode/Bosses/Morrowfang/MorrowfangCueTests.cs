// Bellwrought.Tests.EditMode.Bosses.Morrowfang — A4 §9's undeflectable cue pair is a statement about a STEP, and the
// framework used to validate it about a BRANCH. Morrowfang's First Toll Frenzy is the case that proves the difference:
// three perfect-guardable steps followed by one unguardable rush. Under the old rule the branch was forced to carry the
// broken-ring floor cue and AccessibilityTag.Undeflectable, so its telegraph told the player not to guard the three steps
// that are the culmination's own Break opportunity (§16.5 rake = 24 Break on a perfect guard). These tests pin the new
// per-step rule on synthetic branches (so they test the FRAMEWORK, not one boss) and then on the shipping table.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangCueTests
    {
        private readonly List<BranchDefinition> _made = new List<BranchDefinition>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _made.Count; i++) if (_made[i] != null) Object.DestroyImmediate(_made[i]);
            _made.Clear();
        }

        private BranchDefinition Branch(string cueId, AccessibilityTag tag, params BranchStep[] steps)
        {
            BranchDefinition d = ScriptableObject.CreateInstance<BranchDefinition>();
            d.name = "synthetic";
            d.branchId = "testboss.p1.synthetic";
            d.distanceMin = 0f; d.distanceMax = 4f; d.angleHalfWidthDegrees = 90f;
            d.cueId = cueId;
            d.accessibilityTag = tag;
            d.steps = steps;
            _made.Add(d);
            return d;
        }

        private static BranchStep Step(string attackId, DeflectableBy deflectable, float gapBefore, string stepCue, AccessibilityTag stepTag)
        {
            return new BranchStep
            {
                attackId = attackId,
                tellSeconds = 0.5f,
                gapBeforeSeconds = gapBefore,
                activeStartSeconds = 0f,
                activeEndSeconds = 0.12f,
                recoverySeconds = 0.6f,
                deflectable = deflectable,
                cueId = stepCue,
                accessibilityTag = stepTag,
            };
        }

        private static string Problems(BranchDefinition d)
        {
            List<string> problems = new List<string>();
            d.Validate(problems);
            return string.Join("\n", problems);
        }

        /// <summary>The regression: a mixed branch must NOT be forced to announce its guardable steps as unguardable.</summary>
        [Test]
        public void MixedBranch_AnnouncesTheUndeflectableStepWithoutLyingAboutTheOthers()
        {
            // deflectable opener + undeflectable finisher that authors its own cue: legal, and nothing forces the branch
            // cue to become the undeflectable pair.
            BranchDefinition honest = Branch("cue.opener", AccessibilityTag.None,
                Step("testboss.p1.a", DeflectableBy.PerfectGuard, 0f, "", AccessibilityTag.None),
                Step("testboss.p1.b", DeflectableBy.None, 0.3f, BranchDefinition.BrokenRingFloorCue, AccessibilityTag.Undeflectable));
            Assert.IsEmpty(Problems(honest), "a mixed branch whose unguardable step carries its own cue must validate");

            // the same branch with the finisher silent: refused, so a per-step rule can never become a missing tell
            BranchDefinition silent = Branch("cue.opener", AccessibilityTag.None,
                Step("testboss.p1.a", DeflectableBy.PerfectGuard, 0f, "", AccessibilityTag.None),
                Step("testboss.p1.b", DeflectableBy.None, 0.3f, "", AccessibilityTag.None));
            StringAssert.Contains(BranchDefinition.BrokenRingFloorCue, Problems(silent),
                "an unguardable step announced by a cue that is not the shared pair must be refused");

            // and a later step MAY still inherit the pair from a branch that already carries it. That is the over-warning
            // case; it is deliberately legal, because while BossStateMachine publishes one cue per branch it is the only
            // way the step gets announced at all. Removing it would trade a lying tell for a missing one.
            BranchDefinition inherited = Branch(BranchDefinition.BrokenRingFloorCue, AccessibilityTag.Undeflectable,
                Step("testboss.p1.a", DeflectableBy.None, 0f, "", AccessibilityTag.None),
                Step("testboss.p1.b", DeflectableBy.None, 0.3f, "", AccessibilityTag.None));
            Assert.IsEmpty(Problems(inherited));
        }

        /// <summary>Step 0 still binds the branch cue: that is the cue TelegraphStarted actually carries.</summary>
        [Test]
        public void FirstStepUndeflectable_StillBindsTheBranchCue()
        {
            BranchDefinition wrong = Branch("cue.something_else", AccessibilityTag.None,
                Step("testboss.p1.a", DeflectableBy.None, 0f, "", AccessibilityTag.None));
            string problems = Problems(wrong);
            StringAssert.Contains(BranchDefinition.BrokenRingFloorCue, problems);
            StringAssert.Contains("AccessibilityTag.Undeflectable", problems);

            BranchDefinition right = Branch(BranchDefinition.BrokenRingFloorCue, AccessibilityTag.Undeflectable,
                Step("testboss.p1.a", DeflectableBy.None, 0f, "", AccessibilityTag.None));
            Assert.IsEmpty(Problems(right));
        }

        /// <summary>The other half of honesty: a branch with nothing unguardable may not wear the unguardable cue.</summary>
        [Test]
        public void NoUndeflectableStep_MayNotClaimTheUndeflectableCue()
        {
            BranchDefinition liar = Branch(BranchDefinition.BrokenRingFloorCue, AccessibilityTag.Undeflectable,
                Step("testboss.p1.a", DeflectableBy.PerfectGuard, 0f, "", AccessibilityTag.None));
            StringAssert.Contains("must not claim", Problems(liar));

            BranchDefinition stepLiar = Branch("cue.opener", AccessibilityTag.None,
                Step("testboss.p1.a", DeflectableBy.PerfectGuard, 0f, BranchDefinition.BrokenRingFloorCue, AccessibilityTag.Undeflectable));
            StringAssert.Contains("over-warns", Problems(stepLiar));
        }

        /// <summary>A projectile step is read as a projectile, not as unguardable melee (Broken Toll's shard volley).</summary>
        [Test]
        public void ProjectileStep_IsNotAnUndeflectableMeleeStep()
        {
            BranchStep shards = Step("testboss.p1.shards", DeflectableBy.None, 0.2f, "", AccessibilityTag.None);
            shards.projectileCount = 12;
            BranchDefinition d = Branch("cue.opener", AccessibilityTag.None,
                Step("testboss.p1.a", DeflectableBy.PerfectGuard, 0f, "", AccessibilityTag.None),
                shards);
            Assert.IsEmpty(Problems(d), "a projectile volley must not be forced to wear the undeflectable melee cue");
        }

        /// <summary>
        /// The SHIPPED assets, not the in-memory build. Every other Morrowfang data test goes through
        /// MorrowfangDataBuilder, so a validator change can invalidate the generated .asset files on disk and every test
        /// still passes — BossEncounter.EnsureBuilt would then get a null runtime and the boss simply would not exist.
        /// (This test was written because tightening the cue rule nearly did exactly that.) It fails until root re-runs
        /// the content generator after a schema change, which is the correct thing for it to do.
        /// </summary>
        [Test]
        public void ShippedAssets_StillConvertToARuntime()
        {
            BossDefinition shipped = AssetDatabase.LoadAssetAtPath<BossDefinition>(MorrowfangIds.BossAssetPath);
            Assert.IsNotNull(shipped, "the generated boss asset is missing at " + MorrowfangIds.BossAssetPath);
            List<string> problems = new List<string>();
            Assert.IsNotNull(shipped.ToRuntime(problems),
                "the shipped Morrowfang assets no longer validate; re-run the content generator:\n" + string.Join("\n", problems));
        }

        /// <summary>Every unguardable step Morrowfang actually authors is announced, and the conversion carries it through.</summary>
        [Test]
        public void EveryUndeflectableMorrowfangStepIsAnnounced()
        {
            List<BranchDefinition> branches;
            PhaseDefinition one, two;
            BossDefinition boss = MorrowfangDataBuilder.BuildInMemory(out branches, out one, out two);
            try
            {
                BossRuntime rt = boss.ToRuntime(new List<string>());
                Assert.IsNotNull(rt);
                int announced = 0;
                for (int b = 0; b < rt.Branches.Length; b++)
                {
                    BranchRuntime br = rt.Branches[b];
                    for (int s = 0; s < br.Steps.Length; s++)
                    {
                        StepRuntime step = br.Steps[s];
                        if (step.Deflectable != DeflectableBy.None || step.ProjectileCount > 0) continue;
                        announced++;
                        Assert.AreEqual(BranchDefinition.BrokenRingFloorCue, step.CueId, br.Id + "[" + s + "] is unguardable and unannounced");
                        Assert.AreEqual(AccessibilityTag.Undeflectable, step.AccessibilityTag, br.Id + "[" + s + "] has no §11.6 pairing");
                    }
                }
                Assert.AreEqual(9, announced, "the number of unguardable Morrowfang steps changed; re-check the cue table");

                // the frenzy is the case the rule exists for: its first three steps are guardable and now say so per step
                BranchRuntime frenzy = rt.Branches[rt.FindBranchIndex(MorrowfangIds.FirstTollFrenzy)];
                Assert.AreEqual(4, frenzy.Steps.Length);
                for (int s = 0; s < 3; s++)
                    Assert.AreEqual(DeflectableBy.PerfectGuard, frenzy.Steps[s].Deflectable, "the culmination's Break opportunity is its guardable steps (§16.5)");
                Assert.AreEqual(DeflectableBy.None, frenzy.Steps[3].Deflectable);
                Assert.AreEqual(BranchDefinition.BrokenRingFloorCue, frenzy.Steps[3].CueId, "the rush must announce itself now that the branch no longer has to");
            }
            finally
            {
                for (int i = 0; i < branches.Count; i++) Object.DestroyImmediate(branches[i]);
                Object.DestroyImmediate(one);
                Object.DestroyImmediate(two);
                Object.DestroyImmediate(boss);
            }
        }
    }
}
