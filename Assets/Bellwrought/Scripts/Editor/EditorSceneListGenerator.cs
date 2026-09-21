// Bellwrought.Editor — keeps ProjectSettings/EditorBuildSettings.asset's scene list equal to the Development profile's
// on-disk scenes (Bootstrap first) so Editor play mode and any classic (non-profile) build see the same scenes.
// Runs after BuildProfileGenerator (400). Root-owned request from B1's report (2026-09-05, request 6).
//
// WAVE D (D-1) FIXED THIS. The file had been frozen at Bootstrap-only since 2026-09-05 14:31 while every regenerate
// since reported "scene list already matches Development". Cause, from Unity 6's own API documentation
// (Editor/Data/Managed/UnityEditor.xml):
//   EditorBuildSettings.scenes       = "The list of scenes in the ACTIVE PLATFORM PROFILE OR BUILD PROFILE"
//   EditorBuildSettings.globalScenes = "The list of scenes used by all platform profiles and build profiles that do not
//                                       override global scenes"
// Only globalScenes is what ProjectSettings/EditorBuildSettings.asset serializes. This generator read and wrote
// `scenes`, and Tools\activate_profile.ps1 makes the Development BuildProfile active with overrideGlobalScenes = true
// and all five scenes on it, so from the first activation onward the getter answered with the PROFILE's list, the
// comparison matched, and the project-wide list was never written again. The 2026-09-05 14:31 run — the one the commit
// message calls "no profile active" — is the only one that ever reached the file.
// The repair therefore does three things: write globalScenes, verify the bytes that landed on disk, and refuse
// silently succeeding (R-034: the drift was invisible, so the generator now says so out loud).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bellwrought.Core;
using UnityEditor;

namespace Bellwrought.Editor
{
    public static class EditorSceneListGenerator
    {
        public const string AssetPath = "ProjectSettings/EditorBuildSettings.asset";

        [ContentGenerator(410)]
        public static void Generate(ContentContext ctx)
        {
            List<string> skipped = new List<string>();
            string[] scenes = BuildProfileGenerator.ExistingScenes(ScenePaths.Development, ctx.ProjectRoot, skipped);
            if (scenes.Length == 0)
            {
                ctx.Warn("EditorSceneList: no Development scene is on disk yet; EditorBuildSettings left unchanged");
                return;
            }
            if (scenes[0] != ScenePaths.Bootstrap)
                ctx.Warn("EditorSceneList: " + ScenePaths.Bootstrap + " is not on disk; first scene is " + scenes[0]);

            // globalScenes, never `scenes`: `scenes` is the ACTIVE PROFILE's list and writing it leaves the project-wide
            // list (and this file) untouched whenever a build profile with overrideGlobalScenes is active.
            bool apiWrote = false;
            if (!Matches(EditorBuildSettings.globalScenes, scenes))
            {
                EditorBuildSettings.globalScenes = Build(scenes);
                apiWrote = true;
            }
            AssetDatabase.SaveAssets();

            // ContentCommands.Regenerate ends in EditorApplication.Exit, which is a hard exit: project settings are only
            // on disk if something already flushed them. Read the file back and prove it.
            string diskProblem;
            bool fileWrote = false;
            if (!DiskMatches(ctx.ProjectRoot, scenes, out diskProblem))
            {
                if (!TryWriteAssetFile(ctx.ProjectRoot, scenes, out string writeProblem))
                {
                    ctx.Error("EditorSceneList: " + AssetPath + " still disagrees with the Development scene list (" + diskProblem
                        + ") and could not be rewritten: " + writeProblem);
                    return;
                }
                fileWrote = true;
                if (!DiskMatches(ctx.ProjectRoot, scenes, out diskProblem))
                {
                    ctx.Error("EditorSceneList: " + AssetPath + " does not carry the Development scene list after a direct write: " + diskProblem);
                    return;
                }
            }

            string how = apiWrote && fileWrote ? "globalScenes + serialized file"
                : apiWrote ? "globalScenes"
                : fileWrote ? "serialized file (the API list already agreed)"
                : "already correct";
            ctx.Add(AssetPath, "scene list = Development (" + scenes.Length + " scene(s): " + string.Join(", ", scenes) + ")"
                + (skipped.Count > 0 ? ", not on disk [" + string.Join(", ", skipped.ToArray()) + "]" : "")
                + "; written via " + how);
        }

        // ---------------------------------------------------------------- comparison

        private static EditorBuildSettingsScene[] Build(string[] scenes)
        {
            EditorBuildSettingsScene[] list = new EditorBuildSettingsScene[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) list[i] = new EditorBuildSettingsScene(scenes[i], true);
            return list;
        }

        private static bool Matches(EditorBuildSettingsScene[] current, string[] scenes)
        {
            if (current == null || current.Length != scenes.Length) return false;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (current[i] == null || !current[i].enabled || current[i].path != scenes[i]) return false;
            }
            return true;
        }

        /// <summary>The scene paths actually serialized in ProjectSettings/EditorBuildSettings.asset, in order.</summary>
        public static List<string> ReadDiskScenes(string projectRoot)
        {
            List<string> found = new List<string>();
            string full = Path.Combine(projectRoot, AssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) return found;
            string[] lines;
            try { lines = File.ReadAllLines(full); }
            catch (IOException) { return found; }
            bool inScenes = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.StartsWith("  m_Scenes:", StringComparison.Ordinal)) { inScenes = true; continue; }
                if (!inScenes) continue;
                if (!line.StartsWith("  - ", StringComparison.Ordinal) && !line.StartsWith("    ", StringComparison.Ordinal)) break;
                string trimmed = line.Trim();
                if (trimmed.StartsWith("path:", StringComparison.Ordinal)) found.Add(trimmed.Substring(5).Trim());
            }
            return found;
        }

        private static bool DiskMatches(string projectRoot, string[] scenes, out string problem)
        {
            List<string> disk = ReadDiskScenes(projectRoot);
            if (disk.Count != scenes.Length)
            {
                problem = "file lists " + disk.Count + " scene(s) [" + string.Join(", ", disk.ToArray()) + "], expected " + scenes.Length;
                return false;
            }
            for (int i = 0; i < scenes.Length; i++)
            {
                if (string.Equals(disk[i], scenes[i], StringComparison.Ordinal)) continue;
                problem = "file entry " + i + " is '" + disk[i] + "', expected '" + scenes[i] + "'";
                return false;
            }
            problem = null;
            return true;
        }

        // ---------------------------------------------------------------- deterministic fallback write

        /// <summary>
        /// Rewrites only the m_Scenes block of the existing asset (m_configObjects and the rest are left exactly as
        /// they are), with GUIDs read from the AssetDatabase — never invented. Used when the managed API's write has
        /// not reached the file by the time the generator checks, which is exactly the failure this generator exists
        /// to catch.
        /// </summary>
        private static bool TryWriteAssetFile(string projectRoot, string[] scenes, out string problem)
        {
            string full = Path.Combine(projectRoot, AssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full)) { problem = "missing " + full; return false; }
            string text;
            try { text = File.ReadAllText(full); }
            catch (IOException e) { problem = e.Message; return false; }

            string nl = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            int start = -1, end = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (start < 0)
                {
                    if (lines[i].StartsWith("  m_Scenes:", StringComparison.Ordinal)) { start = i; end = i + 1; }
                    continue;
                }
                if (lines[i].StartsWith("  - ", StringComparison.Ordinal) || lines[i].StartsWith("    ", StringComparison.Ordinal)) { end = i + 1; continue; }
                break;
            }
            if (start < 0) { problem = "no m_Scenes block in " + AssetPath; return false; }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < start; i++) sb.Append(lines[i]).Append(nl);
            sb.Append("  m_Scenes:").Append(nl);
            for (int i = 0; i < scenes.Length; i++)
            {
                string guid = AssetDatabase.AssetPathToGUID(scenes[i]);
                if (string.IsNullOrEmpty(guid)) { problem = "no GUID for " + scenes[i] + " (is it imported?)"; return false; }
                sb.Append("  - enabled: 1").Append(nl);
                sb.Append("    path: ").Append(scenes[i]).Append(nl);
                sb.Append("    guid: ").Append(guid).Append(nl);
            }
            for (int i = end; i < lines.Length; i++)
            {
                if (i == lines.Length - 1 && lines[i].Length == 0) break;   // keep exactly one trailing newline
                sb.Append(lines[i]).Append(nl);
            }
            try { File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false)); }
            catch (IOException e) { problem = e.Message; return false; }
            problem = null;
            return true;
        }
    }
}
