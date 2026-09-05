// Bellwrought.Tests.EditMode — the internal BuildProfile API our generator depends on still exists in this Unity version.
// Fails with a readable message (BuildProfileReflection.Describe()) the day Unity renames CreateInstance/buildTarget/platformBuildProfile.
using System;
using System.Reflection;
using Bellwrought.Core;
using Bellwrought.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class BuildProfileApiTests
    {
        [Test]
        public void InternalCreateInstanceExists()
        {
            string problem;
            MethodInfo create = BuildProfileReflection.FindCreateInstance(out problem);
            Assert.IsNotNull(create, problem);
            Assert.IsTrue(create.IsStatic, "CreateInstance must be static");
            Assert.AreEqual(typeof(BuildProfile), create.ReturnType);

            // Independent lookup so a bug in the helper cannot hide a missing API.
            MethodInfo direct = typeof(BuildProfile).GetMethod("CreateInstance", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null,
                new[] { typeof(BuildTarget), typeof(StandaloneBuildSubtarget) }, null);
            Assert.IsNotNull(direct, "internal static BuildProfile.CreateInstance(BuildTarget, StandaloneBuildSubtarget) is gone in " + Application.unityVersion + " — " + BuildProfileReflection.Describe());
            Assert.AreEqual("UnityEditor.CoreModule", typeof(BuildProfile).Assembly.GetName().Name, "BuildProfile moved assemblies; compile_offline reference sets may need updating");

            PropertyInfo buildTarget = BuildProfileReflection.FindProfileProperty(BuildProfileReflection.BuildTargetProperty, out problem);
            Assert.IsNotNull(buildTarget, problem);
            Assert.AreEqual(typeof(BuildTarget), buildTarget.PropertyType);
            PropertyInfo subtarget = BuildProfileReflection.FindProfileProperty(BuildProfileReflection.SubtargetProperty, out problem);
            Assert.IsNotNull(subtarget, problem);
            Assert.AreEqual(typeof(StandaloneBuildSubtarget), subtarget.PropertyType);
            PropertyInfo platform = BuildProfileReflection.FindProfileProperty(BuildProfileReflection.PlatformSettingsProperty, out problem);
            Assert.IsNotNull(platform, problem);
            Assert.AreEqual("BuildProfilePlatformSettingsBase", platform.PropertyType.Name, "platform settings type renamed: " + BuildProfileReflection.Describe());

            PropertyInfo development = BuildProfileReflection.FindPlatformSettingProperty(BuildProfileReflection.DevelopmentProperty, out problem);
            Assert.IsNotNull(development, problem);
            Assert.AreEqual(typeof(bool), development.PropertyType);
            PropertyInfo allowDebugging = BuildProfileReflection.FindPlatformSettingProperty(BuildProfileReflection.AllowDebuggingProperty, out problem);
            Assert.IsNotNull(allowDebugging, problem);
            Debug.Log("[Test] " + BuildProfileReflection.Describe());
        }

        [Test]
        public void InternalCreateInstance_ProducesWindows64PlayerProfile_WithPublicSettersWorking()
        {
            string problem;
            BuildProfile profile = BuildProfileReflection.CreateStandaloneWindows64(out problem);
            Assert.IsNotNull(profile, problem);
            try
            {
                BuildTarget target;
                Assert.IsTrue(BuildProfileReflection.TryGetBuildTarget(profile, out target, out problem), problem);
                Assert.AreEqual(BuildTarget.StandaloneWindows64, target);
                StandaloneBuildSubtarget sub;
                Assert.IsTrue(BuildProfileReflection.TryGetSubtarget(profile, out sub, out problem), problem);
                Assert.AreNotEqual(StandaloneBuildSubtarget.Server, sub, "CreateInstance(..., Player) must not yield a server profile (Default resolves to Player on 6000.3)");

                profile.scriptingDefines = new[] { "BELLWROUGHT_QA", "BELLWROUGHT_CAPTURE" };
                profile.overrideGlobalScenes = true;
                // 6000.3 fact (first Unity run, 2026-09-05): the public scenes setter keeps only scenes that exist in the AssetDatabase,
                // so the assertion must use real scene assets (BuildProfileGenerator filters to on-disk scenes for the same reason).
                string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Bellwrought/Scenes" });
                Assert.IsTrue(sceneGuids.Length > 0, "at least one scene asset under Assets/Bellwrought/Scenes is needed to exercise the scenes setter");
                int take = Math.Min(2, sceneGuids.Length);
                EditorBuildSettingsScene[] wanted = new EditorBuildSettingsScene[take];
                for (int i = 0; i < take; i++) wanted[i] = new EditorBuildSettingsScene(AssetDatabase.GUIDToAssetPath(sceneGuids[i]), true);
                profile.scenes = wanted;
                CollectionAssert.AreEqual(new[] { "BELLWROUGHT_QA", "BELLWROUGHT_CAPTURE" }, profile.scriptingDefines);
                Assert.IsTrue(profile.overrideGlobalScenes);
                Assert.AreEqual(take, profile.scenes.Length, "existing scenes round-trip through the public setter");
                Assert.AreEqual(wanted[0].path, profile.scenes[0].path);
                profile.scenes = new[] { new EditorBuildSettingsScene("Assets/Bellwrought/Scenes/DoesNotExist.unity", true) };
                Assert.AreEqual(0, profile.scenes.Length, "a scene path that is not an asset is dropped by the setter (documented 6000.3 behaviour)");

                bool dev;
                if (BuildProfileReflection.TrySetPlatformBool(profile, BuildProfileReflection.DevelopmentProperty, true, out problem))
                {
                    Assert.IsTrue(BuildProfileReflection.TryGetPlatformBool(profile, BuildProfileReflection.DevelopmentProperty, out dev, out problem), problem);
                    Assert.IsTrue(dev, "development flag round-trips through the internal platform settings");
                }
                else
                {
                    Debug.LogWarning("[Test] platform development flag not writable on an unsaved profile: " + problem + " (BuildCommands applies BuildOptions.Development regardless)");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(profile);
            }
        }

        [Test]
        public void ProfileSpecs_MatchSharedContractsSection9()
        {
            BuildProfileGenerator.ProfileSpec dev = BuildProfileGenerator.SpecFor(BuildProfileGenerator.DevelopmentName);
            BuildProfileGenerator.ProfileSpec qa = BuildProfileGenerator.SpecFor(BuildProfileGenerator.QACaptureName);
            BuildProfileGenerator.ProfileSpec rel = BuildProfileGenerator.SpecFor(BuildProfileGenerator.ReleaseName);

            CollectionAssert.AreEquivalent(new[] { "BELLWROUGHT_DEV", "BELLWROUGHT_QA" }, dev.Defines);
            CollectionAssert.AreEquivalent(new[] { "BELLWROUGHT_QA", "BELLWROUGHT_CAPTURE" }, qa.Defines);
            Assert.AreEqual(0, rel.Defines.Length, "Release carries no defines");
            Assert.IsTrue(dev.DevelopmentBuild); Assert.IsTrue(qa.DevelopmentBuild); Assert.IsFalse(rel.DevelopmentBuild);
            Assert.IsTrue(dev.AllowDebugging); Assert.IsFalse(qa.AllowDebugging); Assert.IsFalse(rel.AllowDebugging);
            Assert.IsFalse(dev.FrameTimingStats); Assert.IsTrue(qa.FrameTimingStats, "QACapture: Frame Timing Stats ON"); Assert.IsFalse(rel.FrameTimingStats);
            Assert.IsFalse(dev.Il2Cpp); Assert.IsFalse(qa.Il2Cpp, "QACapture stays Mono until the IL2CPP build is timed"); Assert.IsTrue(rel.Il2Cpp);

            CollectionAssert.AreEqual(ScenePaths.Development, dev.Scenes);
            CollectionAssert.AreEqual(ScenePaths.QACapture, qa.Scenes);
            CollectionAssert.AreEqual(ScenePaths.Release, rel.Scenes);
            CollectionAssert.DoesNotContain(rel.Scenes, ScenePaths.CombatLab);
            CollectionAssert.DoesNotContain(rel.Scenes, ScenePaths.CaptureStage);
            CollectionAssert.DoesNotContain(qa.Scenes, ScenePaths.CombatLab);
            CollectionAssert.Contains(qa.Scenes, ScenePaths.CaptureStage);
            Assert.AreEqual(BuildCommands.ProfileFolder + "/ReleaseWin64.asset", BuildProfileGenerator.AssetPathFor(BuildProfileGenerator.ReleaseName));
            Assert.Throws<ArgumentException>(() => BuildProfileGenerator.SpecFor("Nightly"));
        }

        [Test]
        public void ExistingScenes_FiltersToFilesOnDisk_KeepingOrder()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bellwrought-tests-scenes-" + Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root, "Assets", "Bellwrought", "Scenes", "Bosses"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(root, "Assets", "Bellwrought", "Scenes", "Bootstrap.unity"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(root, "Assets", "Bellwrought", "Scenes", "Bosses", "Morrowfang.unity"), "");
                System.Collections.Generic.List<string> skipped = new System.Collections.Generic.List<string>();
                string[] present = BuildProfileGenerator.ExistingScenes(ScenePaths.Development, root, skipped);
                CollectionAssert.AreEqual(new[] { ScenePaths.Bootstrap, ScenePaths.Morrowfang }, present);
                CollectionAssert.AreEquivalent(new[] { ScenePaths.Title, ScenePaths.Hub, ScenePaths.CombatLab, ScenePaths.CaptureStage }, skipped);
            }
            finally
            {
                try { System.IO.Directory.Delete(root, true); } catch (System.IO.IOException) { }
            }
        }
    }
}
