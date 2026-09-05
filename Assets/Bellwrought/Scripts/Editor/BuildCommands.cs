// Bellwrought.Editor — batchmode build and environment entry points (SHARED_CONTRACTS §9; A2 §A.4; A6 §7.1).
// Invoked by Tools\build_windows.ps1 / verify_environment.ps1 as
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -executeMethod Bellwrought.Editor.BuildCommands.Build -bwProfile <name> -bwOut <dir>
// Every entry point ends in EditorApplication.Exit, so the wrappers never pass -quit.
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
    public static class BuildCommands
    {
        public const string ProfileFolder = "Assets/Bellwrought/Settings/BuildProfiles";
        public const string ExeName = "BELLWROUGHT.exe";
        public const string ReportFileName = "build-report.json";
        private const string Tag = "[Build]";

        [Serializable]
        internal sealed class BuildReportJson
        {
            public string schema = "bellwrought.build-report/1";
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
            public string scriptingBackend = "";
            public string strippingLevel = "";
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
        }

        /// <summary>-bwProfile &lt;Development|QACapture|ReleaseWin64&gt; [-bwOut &lt;dir&gt;] [-bwVersion &lt;semver&gt;]. Exit 0 built, 1 failed, 2 usage.</summary>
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
            string projectRoot = EditorCommandLine.ProjectRoot;
            string outDir = EditorCommandLine.Get("-bwOut", null);
            if (string.IsNullOrEmpty(outDir)) outDir = Path.Combine(Path.Combine(projectRoot, "Builds"), profileName);
            outDir = Path.GetFullPath(outDir);
            string version = EditorCommandLine.Get("-bwVersion", PlayerSettings.bundleVersion);

            string profileAsset = ProfileFolder + "/" + profileName + ".asset";
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(profileAsset);
            if (profile == null)
            {
                Debug.LogError(Tag + " build profile asset not found: " + profileAsset + " (author it in File > Build Profiles; SHARED_CONTRACTS §9 lists the three profiles)");
                return 2;
            }

            // Activate so PlayerSettings.* queries below reflect the profile's overrides (TSL #7).
            BuildProfile.SetActiveBuildProfile(profile);

            GitState git = GitState.Read(projectRoot, BuildInfo.AssetFolder.Substring(0, BuildInfo.AssetFolder.IndexOf("/Resources", StringComparison.Ordinal) + 1));
            string[] profileDefines = profile.scriptingDefines ?? new string[0];
            string defines = string.Join(";", profileDefines);
            string builtUtc = DateTime.UtcNow.ToString("o");
            BuildInfo info = WriteBuildInfoAsset(git.Commit, git.Dirty, profileName, defines, Application.unityVersion, builtUtc, version);
            Debug.Log(Tag + " " + info);
            if (profileName.StartsWith("Release", StringComparison.OrdinalIgnoreCase))
            {
                if (git.Dirty) Debug.LogWarning(Tag + " Release built from a dirty working tree; verify_release.ps1 -FinalGate will refuse it");
                if (profileDefines.Length > 0) Debug.LogWarning(Tag + " Release profile carries scripting defines: " + defines);
            }

            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, ExeName);
            BuildPlayerWithProfileOptions options = new BuildPlayerWithProfileOptions
            {
                buildProfile = profile,
                locationPathName = exePath,
                options = BuildOptions.None,
            };
            Debug.Log(Tag + " building " + profileName + " -> " + exePath);
            BuildReport report = BuildPipeline.BuildPlayer(options);

            BuildReportJson json = Describe(report, profile, profileName, profileAsset, outDir, exePath, defines, git, builtUtc, version);
            string reportPath = Path.Combine(outDir, ReportFileName);
            File.WriteAllText(reportPath, JsonUtility.ToJson(json, true), new UTF8Encoding(false));
            bool ok = report != null && report.summary.result == BuildResult.Succeeded && File.Exists(exePath);
            Debug.Log(Tag + (ok ? " succeeded: " : " FAILED: ") + json.result + " size " + json.totalSize + " B in " + json.totalSeconds.ToString("F1") + " s; report " + reportPath);
            return ok ? 0 : 1;
        }

        private static BuildReportJson Describe(BuildReport report, BuildProfile profile, string profileName, string profileAsset,
            string outDir, string exePath, string defines, GitState git, string builtUtc, string version)
        {
            NamedBuildTarget target = NamedBuildTarget.Standalone;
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
                scriptingBackend = PlayerSettings.GetScriptingBackend(target).ToString(),
                strippingLevel = PlayerSettings.GetManagedStrippingLevel(target).ToString(),
                scenes = SceneList(profile),
            };
            if (report == null)
            {
                j.result = "NoReport";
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
                sb.Append("profilesPresent=");
                string[] names = { "Development", "QACapture", "ReleaseWin64" };
                for (int i = 0; i < names.Length; i++)
                {
                    bool present = AssetDatabase.LoadAssetAtPath<BuildProfile>(ProfileFolder + "/" + names[i] + ".asset") != null;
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
