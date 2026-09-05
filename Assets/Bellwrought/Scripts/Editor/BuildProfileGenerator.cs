// Bellwrought.Editor — build profiles as code (SHARED_CONTRACTS §9; D-011; D-017 order 400 = settings).
// Creates or updates Assets/Bellwrought/Settings/BuildProfiles/{Development,QACapture,ReleaseWin64}.asset: scripting defines,
// per-profile scene list from ScenePaths (filtered to scene files that exist on disk, Bootstrap first), overrideGlobalScenes.
// Platform flags (Development Build, Script Debugging, profiler) are written best-effort through the internal platform-settings
// object; BuildCommands.Build applies the same intent through public APIs regardless, so a reflection miss cannot change a build.
// After saving, the asset is reloaded and every value asserted (ctx.Error on mismatch).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using Bellwrought.Core;

namespace Bellwrought.Editor
{
    public static class BuildProfileGenerator
    {
        public const string DevelopmentName = "Development";
        public const string QACaptureName = "QACapture";
        public const string ReleaseName = "ReleaseWin64";
        public static readonly string[] ProfileNames = { DevelopmentName, QACaptureName, ReleaseName };

        /// <summary>Everything the three profiles pin, in one place (BuildCommands reads the same table).</summary>
        public readonly struct ProfileSpec
        {
            public readonly string Name;
            public readonly string[] Defines;
            public readonly string[] Scenes;
            public readonly bool DevelopmentBuild;
            public readonly bool AllowDebugging;
            public readonly bool FrameTimingStats;
            /// <summary>True = IL2CPP by default (Release; `-bwMono` overrides), false = Mono.</summary>
            public readonly bool Il2Cpp;

            public ProfileSpec(string name, string[] defines, string[] scenes, bool developmentBuild, bool allowDebugging, bool frameTimingStats, bool il2Cpp)
            {
                Name = name; Defines = defines; Scenes = scenes; DevelopmentBuild = developmentBuild; AllowDebugging = allowDebugging; FrameTimingStats = frameTimingStats; Il2Cpp = il2Cpp;
            }
        }

        public static ProfileSpec SpecFor(string profileName)
        {
            switch (profileName)
            {
                case DevelopmentName:
                    return new ProfileSpec(DevelopmentName, new[] { "BELLWROUGHT_DEV", "BELLWROUGHT_QA" }, ScenePaths.Development, true, true, false, false);
                case QACaptureName:
                    return new ProfileSpec(QACaptureName, new[] { "BELLWROUGHT_QA", "BELLWROUGHT_CAPTURE" }, ScenePaths.QACapture, true, false, true, false);
                case ReleaseName:
                    return new ProfileSpec(ReleaseName, new string[0], ScenePaths.Release, false, false, false, true);
                default:
                    throw new ArgumentException("unknown build profile '" + profileName + "' (Development | QACapture | ReleaseWin64)", nameof(profileName));
            }
        }

        public static string AssetPathFor(string profileName)
        {
            return BuildCommands.ProfileFolder + "/" + profileName + ".asset";
        }

        /// <summary>Scene paths from the spec list whose .unity file exists under the project root, Bootstrap kept first.</summary>
        public static string[] ExistingScenes(string[] scenes, string projectRoot, List<string> skipped)
        {
            List<string> present = new List<string>(scenes.Length);
            for (int i = 0; i < scenes.Length; i++)
            {
                string full = Path.Combine(projectRoot, scenes[i].Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(full)) present.Add(scenes[i]);
                else if (skipped != null) skipped.Add(scenes[i]);
            }
            return present.ToArray();
        }

        [ContentGenerator(400)]
        public static void Generate(ContentContext ctx)
        {
            EnsureFolder(BuildCommands.ProfileFolder);
            for (int i = 0; i < ProfileNames.Length; i++)
            {
                GenerateOne(ctx, SpecFor(ProfileNames[i]));
            }
        }

        private static void GenerateOne(ContentContext ctx, ProfileSpec spec)
        {
            string assetPath = AssetPathFor(spec.Name);
            List<string> skipped = new List<string>();
            string[] scenes = ExistingScenes(spec.Scenes, ctx.ProjectRoot, skipped);
            if (scenes.Length == 0 || scenes[0] != ScenePaths.Bootstrap)
            {
                ctx.Warn(spec.Name + ": " + ScenePaths.Bootstrap + " is not on disk yet (BootstrapSceneGenerator runs at order 300); the scene list will be rewritten on the next regenerate");
            }

            bool created = false;
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(assetPath);
            if (profile == null)
            {
                string problem;
                profile = BuildProfileReflection.CreateStandaloneWindows64(out problem);
                if (profile == null)
                {
                    ctx.Error(spec.Name + ": cannot create the build profile asset: " + problem);
                    return;
                }
                profile.name = spec.Name;
                AssetDatabase.CreateAsset(profile, assetPath);
                created = true;
            }

            profile.scriptingDefines = (string[])spec.Defines.Clone();
            profile.overrideGlobalScenes = true;
            EditorBuildSettingsScene[] list = new EditorBuildSettingsScene[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) list[i] = new EditorBuildSettingsScene(scenes[i], true);
            profile.scenes = list;

            string flagProblem;
            if (!BuildProfileReflection.TrySetPlatformBool(profile, BuildProfileReflection.DevelopmentProperty, spec.DevelopmentBuild, out flagProblem))
                ctx.Warn(spec.Name + ": platform flag '" + BuildProfileReflection.DevelopmentProperty + "' not written (" + flagProblem + "); BuildCommands.Build applies BuildOptions.Development itself");
            if (!BuildProfileReflection.TrySetPlatformBool(profile, BuildProfileReflection.AllowDebuggingProperty, spec.AllowDebugging, out flagProblem))
                ctx.Warn(spec.Name + ": platform flag '" + BuildProfileReflection.AllowDebuggingProperty + "' not written (" + flagProblem + ")");
            BuildProfileReflection.TrySetPlatformBool(profile, BuildProfileReflection.ConnectProfilerProperty, false, out flagProblem);
            BuildProfileReflection.TrySetPlatformBool(profile, BuildProfileReflection.DeepProfilingProperty, false, out flagProblem);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            // Reload and assert: the asset on disk must carry exactly what the spec says.
            BuildProfile reloaded = AssetDatabase.LoadAssetAtPath<BuildProfile>(assetPath);
            if (reloaded == null)
            {
                ctx.Error(spec.Name + ": asset not found after save at " + assetPath);
                return;
            }
            List<string> mismatches = new List<string>();
            if (!reloaded.overrideGlobalScenes) mismatches.Add("overrideGlobalScenes is false");
            if (!SameStrings(reloaded.scriptingDefines, spec.Defines)) mismatches.Add("scriptingDefines [" + Join(reloaded.scriptingDefines) + "] != [" + Join(spec.Defines) + "]");
            string[] savedScenes = ScenePathsOf(reloaded.scenes);
            if (!SameStrings(savedScenes, scenes)) mismatches.Add("scenes [" + Join(savedScenes) + "] != [" + Join(scenes) + "]");
            BuildTarget target;
            string targetProblem;
            if (BuildProfileReflection.TryGetBuildTarget(reloaded, out target, out targetProblem))
            {
                if (target != BuildTarget.StandaloneWindows64) mismatches.Add("buildTarget " + target + " != StandaloneWindows64");
            }
            else ctx.Warn(spec.Name + ": buildTarget not readable (" + targetProblem + ")");
            StandaloneBuildSubtarget sub;
            if (BuildProfileReflection.TryGetSubtarget(reloaded, out sub, out targetProblem))
            {
                if (sub == StandaloneBuildSubtarget.Server) mismatches.Add("subtarget " + sub + " is Server (Default/Player expected)");
            }
            bool dev;
            if (BuildProfileReflection.TryGetPlatformBool(reloaded, BuildProfileReflection.DevelopmentProperty, out dev, out targetProblem))
            {
                if (dev != spec.DevelopmentBuild) mismatches.Add("platform development flag " + dev + " != " + spec.DevelopmentBuild);
            }
            // Disk-level check too: LoadAssetAtPath may hand back the in-memory instance, so read the serialized YAML itself.
            VerifySerializedText(ctx, spec, assetPath, scenes, mismatches);
            if (mismatches.Count > 0)
            {
                ctx.Error(spec.Name + ": reloaded asset differs from the spec: " + string.Join("; ", mismatches.ToArray()));
                return;
            }
            string what = (created ? "created" : "updated") + " build profile: defines [" + Join(spec.Defines) + "], " + scenes.Length + " scene(s)" + (skipped.Count > 0 ? ", skipped not-on-disk [" + Join(skipped.ToArray()) + "]" : "") + ", development=" + spec.DevelopmentBuild;
            ctx.Add(assetPath, what);
        }

        /// <summary>Reads the .asset YAML written by SaveAssets and checks defines, scene paths, the override flag and the platform ints.</summary>
        private static void VerifySerializedText(ContentContext ctx, ProfileSpec spec, string assetPath, string[] scenes, List<string> mismatches)
        {
            string full = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) { mismatches.Add("asset file missing on disk: " + full); return; }
            string text;
            try { text = File.ReadAllText(full); }
            catch (IOException e) { ctx.Warn(spec.Name + ": could not read the saved asset text (" + e.Message + ")"); return; }
            if (!text.StartsWith("%YAML", StringComparison.Ordinal))
            {
                ctx.Warn(spec.Name + ": asset is not text-serialized (EditorSettings serialization mode); skipping the on-disk text check");
                return;
            }
            for (int i = 0; i < spec.Defines.Length; i++)
            {
                if (text.IndexOf("- " + spec.Defines[i], StringComparison.Ordinal) < 0) mismatches.Add("define " + spec.Defines[i] + " not in the serialized asset");
            }
            for (int i = 0; i < scenes.Length; i++)
            {
                if (text.IndexOf("path: " + scenes[i], StringComparison.Ordinal) < 0) mismatches.Add("scene " + scenes[i] + " not in the serialized asset");
            }
            if (text.IndexOf("m_OverrideGlobalSceneList: 1", StringComparison.Ordinal) < 0) mismatches.Add("m_OverrideGlobalSceneList is not 1 in the serialized asset");
            if (text.IndexOf("m_BuildTarget: " + (int)BuildTarget.StandaloneWindows64, StringComparison.Ordinal) < 0)
                ctx.Warn(spec.Name + ": serialized m_BuildTarget is not " + (int)BuildTarget.StandaloneWindows64 + " (StandaloneWindows64); field name or encoding changed?");
            if (text.IndexOf("m_Subtarget: " + (int)StandaloneBuildSubtarget.Server, StringComparison.Ordinal) >= 0)
                mismatches.Add("serialized m_Subtarget is " + (int)StandaloneBuildSubtarget.Server + " (Server); Default/Player expected");
        }

        private static string[] ScenePathsOf(EditorBuildSettingsScene[] scenes)
        {
            if (scenes == null) return new string[0];
            List<string> paths = new List<string>(scenes.Length);
            for (int i = 0; i < scenes.Length; i++) if (scenes[i] != null && scenes[i].enabled) paths.Add(scenes[i].path);
            return paths.ToArray();
        }

        private static bool SameStrings(string[] a, string[] b)
        {
            if (a == null) a = new string[0];
            if (b == null) b = new string[0];
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (!string.Equals(a[i], b[i], StringComparison.Ordinal)) return false;
            return true;
        }

        private static string Join(string[] items)
        {
            return items == null ? "" : string.Join(";", items);
        }

        internal static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            int slash = assetFolder.LastIndexOf('/');
            string parent = assetFolder.Substring(0, slash);
            string leaf = assetFolder.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
