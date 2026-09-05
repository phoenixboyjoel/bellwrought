// Bellwrought.Editor — batchmode build and environment entry points (SHARED_CONTRACTS §9; A2 §A.4; A6 §7.1).
// Invoked by Tools\build_windows.ps1 / verify_environment.ps1 as
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -executeMethod Bellwrought.Editor.BuildCommands.Build -bwProfile <name> -bwOut <dir> [-bwVersion <semver>] [-bwMono]
// Every entry point ends in EditorApplication.Exit, so the wrappers never pass -quit.
// Per-profile behaviour is applied through PUBLIC APIs regardless of what the profile asset's internal platform settings hold
// (BuildProfileGenerator writes those best-effort): BuildOptions.Development for Development/QACapture, scripting backend
// (Mono for Development/QACapture, IL2CPP for ReleaseWin64 unless -bwMono), PlayerSettings.enableFrameTimingStats ON for
// QACapture. The touched PlayerSettings values are restored after the build so ProjectSettings/ProjectSettings.asset (root-owned,
// committed) is left as it was and verify_release -FinalGate's clean-tree check can pass. Everything is recorded in build-report.json.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bellwrought.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Bellwrought.Editor
{
    public static partial class BuildCommands
    {
        public const string ProfileFolder = "Assets/Bellwrought/Settings/BuildProfiles";
        public const string ExeName = "BELLWROUGHT.exe";
        public const string ReportFileName = "build-report.json";
        public const string MonoSwitch = "-bwMono";
        private const string Tag = "[Build]";

        [Serializable]
        internal sealed class BuildReportJson
        {
            public string schema = "bellwrought.build-report/2";
            public string profile = "";
            public string profileAsset = "";
            public string result = "";
            public string exe = "";
            public string outputDir = "";
            public long totalSize;
            public double totalSeconds;
            public int errors;
            public int warnings;
            public bool developmentBuild;
            /// <summary>BuildOptions passed explicitly in BuildPlayerWithProfileOptions.options (e.g. "Development, AllowDebugging").</summary>
            public string buildOptions = "";
            /// <summary>Backend the profile spec asked for (Mono2x | IL2CPP), before -bwMono.</summary>
            public string requestedBackend = "";
            /// <summary>Backend actually set on PlayerSettings for this build.</summary>
            public string scriptingBackend = "";
            public bool monoForced;
            public string strippingLevel = "";
            public bool frameTimingStats;
            /// <summary>The profile asset's own internal Development flag: "true" | "false" | "unknown: &lt;reason&gt;".</summary>
            public string profileDevelopmentFlag = "";
            public string defines = "";
            public string[] scenes = new string[0];
            public string[] assemblies = new string[0];
            public int fileCount;
            public string platform = "";
            public string commit = "";
            public bool dirty;
            public string unityVersion = "";
            public string builtUtc = "";
            public string version = "";
            public bool playerSettingsRestored;
        }

        /// <summary>The PlayerSettings values this command touches; captured before and restored after the build.</summary>
        private struct PlayerSettingsSnapshot
        {
            public ScriptingImplementation Backend;
            public ManagedStrippingLevel Stripping;
            public bool FrameTimingStats;

            public static PlayerSettingsSnapshot Capture(NamedBuildTarget target)
            {
                PlayerSettingsSnapshot s;
                s.Backend = PlayerSettings.GetScriptingBackend(target);
                s.Stripping = PlayerSettings.GetManagedStrippingLevel(target);
                s.FrameTimingStats = PlayerSettings.enableFrameTimingStats;
                return s;
            }

            public void Restore(NamedBuildTarget target)
            {
                PlayerSettings.SetScriptingBackend(target, Backend);
                PlayerSettings.SetManagedStrippingLevel(target, Stripping);
                PlayerSettings.enableFrameTimingStats = FrameTimingStats;
            }
        }

        /// <summary>-bwProfile &lt;Development|QACapture|ReleaseWin64&gt; [-bwOut &lt;dir&gt;] [-bwVersion &lt;semver&gt;] [-bwMono]. Exit 0 built, 1 failed, 2 usage.</summary>
        public static void Build()
        {
            int code;
            try
            {
                code = BuildInternal();
            }
            catch (Exception ex)
            {
                Debug.LogError(Tag + " exception: " + ex);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        private static int BuildInternal()
        {
            string profileName = EditorCommandLine.Get("-bwProfile", null);
            if (string.IsNullOrEmpty(profileName))
            {
                Debug.LogError(Tag + " missing -bwProfile <Development|QACapture|ReleaseWin64>");
                return 2;
            }
            BuildProfileGenerator.ProfileSpec spec;
            try
            {
                spec = BuildProfileGenerator.SpecFor(profileName);
            }
            catch (ArgumentException e)
            {
                Debug.LogError(Tag + " " + e.Message);
                return 2;
            }
            bool monoForced = EditorCommandLine.Has(MonoSwitch);
            string projectRoot = EditorCommandLine.ProjectRoot;
            string outDir = EditorCommandLine.Get("-bwOut", null);
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Path.Combine(projectRoot, "Builds"), profileName);
            outDir = Path.GetFullPath(outDir);
            string version = EditorCommandLine.Get("-bwVersion", PlayerSettings.bundleVersion);

            string profileAsset = BuildProfileGenerator.AssetPathFor(profileName);
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profileAsset);
            if (profile == null)
            {
                Debug.LogError(Tag + " build profile asset not found: " + profileAsset + " (run Tools\\regenerate_unity_content.ps1; BuildProfileGenerator creates the three profiles from ScenePaths)");
                return 2;
            }

            // Activate so PlayerSettings.* queries below reflect the profile's overrides (TSL #7). Remember the Editor's active
            // profile: a QACapture/Release build must not leave the DEV/QA-gated editor assemblies (scene generators, capture
            // tooling) unloaded for the next regenerate/test run (2026-09-05: a QACapture build silently dropped CombatLabScene).
            BuildProfile previousActive = BuildProfile.GetActiveBuildProfile();
            string previousActivePath = previousActive != null ? AssetDatabase.GetAssetPath(previousActive) : null; // the object reference dies during the build (asset reload); restore by path
            Debug.Log(Tag + " previously active profile: " + (previousActive != null ? AssetDatabase.GetAssetPath(previousActive) : "(none / classic build settings)"));
            BuildProfile.SetActiveBuildProfile(profile);

            GitState git = GitState.Read(projectRoot, BuildInfo.AssetFolder.Substring(0, BuildInfo.AssetFolder.IndexOf("/Resources", StringComparison.Ordinal) + 1));
            string[] profileDefines = profile.scriptingDefines ?? new string[0];
            string defines = string.Join(";", profileDefines);
            if (!SameSet(profileDefines, spec.Defines))
            {
                Debug.LogWarning(Tag + " profile asset defines [" + defines + "] differ from the spec [" + string.Join(";", spec.Defines) + "]; regenerate content to resync (building with the asset's defines)");
            }
            string builtUtc = DateTime.UtcNow.ToString("o");
            BuildInfo info = WriteBuildInfoAsset(git.Commit, git.Dirty, profileName, defines, Application.unityVersion, builtUtc, version);
            Debug.Log(Tag + " " + info);
            if (profileName.StartsWith("Release", StringComparison.OrdinalIgnoreCase))
            {
                if (git.Dirty) Debug.LogWarning(Tag + " Release built from a dirty working tree; verify_release.ps1 -FinalGate will refuse it");
                if (profileDefines.Length > 0) Debug.LogWarning(Tag + " Release profile carries scripting defines: " + defines);
            }

            // Per-profile behaviour through public APIs (the asset's internal platform flags are best-effort only).
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            PlayerSettingsSnapshot before = PlayerSettingsSnapshot.Capture(target);
            ScriptingImplementation requestedBackend = spec.Il2Cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x;
            ScriptingImplementation backend = (spec.Il2Cpp && monoForced) ? ScriptingImplementation.Mono2x : requestedBackend;
            BuildOptions options = BuildOptions.None;
            if (spec.DevelopmentBuild) options |= BuildOptions.Development;
            if (spec.AllowDebugging) options |= BuildOptions.AllowDebugging;

            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, ExeName);
            BuildReport report = null;
            bool restored = false;
            try
            {
                PlayerSettings.SetScriptingBackend(target, backend);
                if (backend == ScriptingImplementation.IL2CPP && PlayerSettings.GetManagedStrippingLevel(target) == ManagedStrippingLevel.Disabled)
                {
                    PlayerSettings.SetManagedStrippingLevel(target, ManagedStrippingLevel.Minimal); // IL2CPP requires stripping
                    Debug.Log(Tag + " managed stripping Disabled -> Minimal for IL2CPP");
                }
                PlayerSettings.enableFrameTimingStats = spec.FrameTimingStats;
                Debug.Log(Tag + " profile " + profileName + ": options " + options + ", backend " + backend + (monoForced && spec.Il2Cpp ? " (-bwMono)" : "") + ", frameTimingStats " + spec.FrameTimingStats + ", stripping " + PlayerSettings.GetManagedStrippingLevel(target));

                BuildPlayerWithProfileOptions buildOptions = new BuildPlayerWithProfileOptions
                {
                    buildProfile = profile,
                    locationPathName = exePath,
                    options = options,
                };
                Debug.Log(Tag + " building " + profileName + " -> " + exePath);
                report = BuildPipeline.BuildPlayer(buildOptions);
            }
            finally
            {
                BuildReportJson json = Describe(report, profile, spec, profileName, profileAsset, outDir, exePath, defines, git, builtUtc, version, options, requestedBackend, monoForced);
                try
                {
                    before.Restore(target);
                    AssetDatabase.SaveAssets();
                    restored = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning(Tag + " could not restore PlayerSettings after the build: " + e.Message + " (ProjectSettings.asset may be dirty)");
                }
                json.playerSettingsRestored = restored;
                string reportPath = Path.Combine(outDir, ReportFileName);
                File.WriteAllText(reportPath, JsonUtility.ToJson(json, true), new UTF8Encoding(false));
                bool ok = report != null && report.summary.result == BuildResult.Succeeded && File.Exists(exePath);
                Debug.Log(Tag + (ok ? " succeeded: " : " FAILED: ") + json.result + " size " + json.totalSize + " B in " + json.totalSeconds.ToString("F1") + " s; report " + reportPath);
            }
            if (!string.IsNullOrEmpty(previousActivePath) && previousActivePath != profileAsset)
            {
                BuildProfile previousReloaded = AssetDatabase.LoadAssetAtPath<BuildProfile>(previousActivePath);
                if (previousReloaded != null)
                {
                    BuildProfile.SetActiveBuildProfile(previousReloaded);
                    Debug.Log(Tag + " restored the active build profile: " + previousActivePath);
                }
                else Debug.LogWarning(Tag + " could not reload the previously active profile " + previousActivePath + "; run Tools\activate_profile.ps1");
            }
            return report != null && report.summary.result == BuildResult.Succeeded && File.Exists(exePath) ? 0 : 1;
        }

        private static BuildReportJson Describe(BuildReport report, BuildProfile profile, BuildProfileGenerator.ProfileSpec spec, string profileName, string profileAsset,
            string outDir, string exePath, string defines, GitState git, string builtUtc, string version, BuildOptions options, ScriptingImplementation requestedBackend, bool monoForced)
        {
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            string devFlag;
            bool dev;
            string problem;
            if (BuildProfileReflection.TryGetPlatformBool(profile, BuildProfileReflection.DevelopmentProperty, out dev, out problem)) devFlag = dev ? "true" : "false";
            else devFlag = "unknown: " + problem;
            BuildReportJson j = new BuildReportJson
            {
                profile = profileName,
                profileAsset = profileAsset,
                exe = exePath,
                outputDir = outDir,
                defines = defines,
                commit = git.Commit,
                dirty = git.Dirty,
                unityVersion = Application.unityVersion,
                builtUtc = builtUtc,
                version = version,
                buildOptions = options.ToString(),
                requestedBackend = requestedBackend.ToString(),
                scriptingBackend = PlayerSettings.GetScriptingBackend(target).ToString(),
                monoForced = monoForced && spec.Il2Cpp,
                strippingLevel = PlayerSettings.GetManagedStrippingLevel(target).ToString(),
                frameTimingStats = PlayerSettings.enableFrameTimingStats,
                profileDevelopmentFlag = devFlag,
                scenes = SceneList(profile),
            };
            if (report == null)
            {
                j.result = "NoReport";
                j.developmentBuild = (options & BuildOptions.Development) != 0;
                return j;
            }
            BuildSummary s = report.summary;
            j.result = s.result.ToString();
            j.totalSize = (long)s.totalSize;
            j.totalSeconds = s.totalTime.TotalSeconds;
            j.errors = s.totalErrors;
            j.warnings = s.totalWarnings;
            j.developmentBuild = (s.options & BuildOptions.Development) != 0;
            j.platform = s.platform.ToString();
            List<string> assemblies = new List<string>();
            BuildFile[] files = report.GetFiles();
            j.fileCount = files.Length;
            for (int i = 0; i < files.Length; i++)
            {
                BuildFile f = files[i];
                if (f.role == "ManagedLibrary" || f.path.EndsWith("GameAssembly.dll", StringComparison.OrdinalIgnoreCase))
                {
                    string name = Path.GetFileName(f.path);
                    if (!assemblies.Contains(name)) assemblies.Add(name);
                }
            }
            assemblies.Sort(StringComparer.Ordinal);
            j.assemblies = assemblies.ToArray();
            return j;
        }

        private static string[] SceneList(BuildProfile profile)
        {
            EditorBuildSettingsScene[] scenes = profile.overrideGlobalScenes ? profile.scenes : EditorBuildSettings.scenes;
            List<string> paths = new List<string>();
            if (scenes != null)
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    if (scenes[i] != null && scenes[i].enabled) paths.Add(scenes[i].path);
                }
            }
            return paths.ToArray();
        }

        private static bool SameSet(string[] a, string[] b)
        {
            if (a == null) a = new string[0];
            if (b == null) b = new string[0];
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (Array.IndexOf(b, a[i]) < 0) return false;
            return true;
        }

        /// <summary>Creates or updates Assets/Bellwrought/Generated/Resources/BuildInfo.asset before the player build.</summary>
        internal static BuildInfo WriteBuildInfoAsset(string commit, bool dirty, string profile, string defines, string unityVersion, string builtUtc, string version)
        {
            EnsureFolder("Assets/Bellwrought");
            EnsureFolder("Assets/Bellwrought/Generated");
            EnsureFolder(BuildInfo.AssetFolder);
            BuildInfo asset = AssetDatabase.LoadAssetAtPath<BuildInfo>(BuildInfo.AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<BuildInfo>();
                asset.Populate(commit, dirty, profile, defines, unityVersion, builtUtc, version);
                AssetDatabase.CreateAsset(asset, BuildInfo.AssetPath);
            }
            else
            {
                asset.Populate(commit, dirty, profile, defines, unityVersion, builtUtc, version);
                EditorUtility.SetDirty(asset);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return asset;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            int slash = assetFolder.LastIndexOf('/');
            string parent = assetFolder.Substring(0, slash);
            string leaf = assetFolder.Substring(slash + 1);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        /// <summary>
        /// Prints the facts RISK_REGISTER R-020 / R-011 wait for (unity version, graphics API, scripting backend,
        /// defines, active profile) to the Editor log and to -bwReport &lt;path&gt; when given, then exits 0.
        /// </summary>
        public static void ReportEnvironment()
        {
            int code = 0;
            try
            {
                NamedBuildTarget target = NamedBuildTarget.Standalone;
                StringBuilder sb = new StringBuilder();
                sb.Append("unity=").Append(Application.unityVersion).Append('\n');
                sb.Append("gfx=").Append(SystemInfo.graphicsDeviceType).Append(" (").Append(SystemInfo.graphicsDeviceName).Append(")\n");
                sb.Append("backend=").Append(PlayerSettings.GetScriptingBackend(target)).Append('\n');
                sb.Append("stripping=").Append(PlayerSettings.GetManagedStrippingLevel(target)).Append('\n');
                sb.Append("apiCompat=").Append(PlayerSettings.GetApiCompatibilityLevel(target)).Append('\n');
                sb.Append("defines=").Append(PlayerSettings.GetScriptingDefineSymbols(target)).Append('\n');
                sb.Append("activeBuildTarget=").Append(EditorUserBuildSettings.activeBuildTarget).Append('\n');
                BuildProfile active = BuildProfile.GetActiveBuildProfile();
                sb.Append("activeProfile=").Append(active != null ? AssetDatabase.GetAssetPath(active) : "(classic build settings)").Append('\n');
                sb.Append("colorSpace=").Append(PlayerSettings.colorSpace).Append('\n');
                sb.Append("frameTimingStats=").Append(PlayerSettings.enableFrameTimingStats).Append('\n');
                sb.Append("bundleVersion=").Append(PlayerSettings.bundleVersion).Append('\n');
                sb.Append("batchmode=").Append(Application.isBatchMode).Append('\n');
                sb.Append("buildProfileApi=").Append(BuildProfileReflection.Describe()).Append('\n');
                sb.Append("profilesPresent=");
                string[] names = BuildProfileGenerator.ProfileNames;
                for (int i = 0; i < names.Length; i++)
                {
                    bool present = AssetDatabase.LoadAssetAtPath<BuildProfile>(BuildProfileGenerator.AssetPathFor(names[i])) != null;
                    sb.Append(names[i]).Append(present ? ":yes" : ":no").Append(i + 1 < names.Length ? "," : "");
                }
                sb.Append('\n');
                string text = sb.ToString();
                Debug.Log("[Env]\n" + text);
                string reportPath = EditorCommandLine.Get("-bwReport", null);
                if (!string.IsNullOrEmpty(reportPath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(reportPath)));
                    File.WriteAllText(reportPath, text, new UTF8Encoding(false));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[Env] exception: " + ex);
                code = 1;
            }
            EditorApplication.Exit(code);
        }
    }
}
