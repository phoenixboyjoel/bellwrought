// Bellwrought.Tests.EditMode — the scene path table stays consistent with SHARED_CONTRACTS §9 profile lists.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class ScenePathsTests
    {
        [Test]
        public void AllPaths_UnderScenesFolder_EndWithUnity_AndAreUnique()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string p in ScenePaths.All)
            {
                StringAssert.StartsWith(ScenePaths.Folder, p);
                StringAssert.EndsWith(".unity", p);
                Assert.IsTrue(seen.Add(p), "duplicate scene path " + p);
                Assert.IsTrue(ScenePaths.IsKnown(p));
            }
            Assert.AreEqual(ScenePaths.Bootstrap, ScenePaths.All[0], "Bootstrap is always first");
            Assert.AreEqual(6, ScenePaths.All.Length, "F1-01 brief lists exactly six scenes");
        }

        [Test]
        public void ProfileLists_AreSubsetsOfAll_BootstrapFirst_ReleaseExcludesDevScenes()
        {
            foreach (string[] list in new[] { ScenePaths.Release, ScenePaths.QACapture, ScenePaths.Development })
            {
                Assert.AreEqual(ScenePaths.Bootstrap, list[0]);
                foreach (string p in list) CollectionAssert.Contains(ScenePaths.All, p);
            }
            CollectionAssert.DoesNotContain(ScenePaths.Release, ScenePaths.CombatLab);
            CollectionAssert.DoesNotContain(ScenePaths.Release, ScenePaths.CaptureStage);
            CollectionAssert.Contains(ScenePaths.QACapture, ScenePaths.CaptureStage);
            CollectionAssert.DoesNotContain(ScenePaths.QACapture, ScenePaths.CombatLab);
            CollectionAssert.AreEquivalent(ScenePaths.All, ScenePaths.Development);
        }

        [Test]
        public void NameOf_StateOf_BossArena_ForScenario()
        {
            Assert.AreEqual("Morrowfang", ScenePaths.NameOf(ScenePaths.Morrowfang));
            Assert.AreEqual("Bootstrap", ScenePaths.NameOf(ScenePaths.Bootstrap));
            Assert.AreEqual("", ScenePaths.NameOf(null));
            Assert.AreEqual(ScenePaths.Morrowfang, ScenePaths.BossArena("Morrowfang"));
            Assert.IsTrue(ScenePaths.IsBossArena(ScenePaths.Morrowfang));
            Assert.IsFalse(ScenePaths.IsBossArena(ScenePaths.Hub));
            Assert.AreEqual(GameFlowState.Title, ScenePaths.StateOf(ScenePaths.Title));
            Assert.AreEqual(GameFlowState.Hub, ScenePaths.StateOf(ScenePaths.Hub));
            Assert.AreEqual(GameFlowState.Arena, ScenePaths.StateOf(ScenePaths.Morrowfang));
            Assert.AreEqual(GameFlowState.CombatLab, ScenePaths.StateOf(ScenePaths.CombatLab));
            Assert.AreEqual(GameFlowState.CaptureStage, ScenePaths.StateOf(ScenePaths.CaptureStage));
            Assert.AreEqual(GameFlowState.Boot, ScenePaths.StateOf("Assets/Somewhere/Else.unity"));
            Assert.AreEqual(ScenePaths.CombatLab, ScenePaths.ForScenario("player-vigil-full-kit"));
            Assert.AreEqual(ScenePaths.Morrowfang, ScenePaths.ForScenario("morrowfang-phase1-all-attacks"));
            Assert.IsNull(ScenePaths.ForScenario("ui-720p"), "UI/route scenarios stay on the title");
            Assert.IsNull(ScenePaths.ForScenario(null));
        }
    }
}
