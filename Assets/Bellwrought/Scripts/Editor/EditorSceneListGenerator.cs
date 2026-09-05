// Bellwrought.Editor — keeps ProjectSettings/EditorBuildSettings.asset's scene list equal to the Development profile's
// on-disk scenes (Bootstrap first) so Editor play mode and any classic (non-profile) build see the same scenes.
// Runs after BuildProfileGenerator (400). Root-owned request from B1's report (2026-09-05, request 6).
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEditor;

namespace Bellwrought.Editor
{
    public static class EditorSceneListGenerator
    {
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

            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            bool same = current != null && current.Length == scenes.Length;
            if (same)
            {
                for (int i = 0; i < scenes.Length; i++)
                {
                    if (current[i] == null || !current[i].enabled || current[i].path != scenes[i]) { same = false; break; }
                }
            }
            if (same)
            {
                ctx.Add("ProjectSettings/EditorBuildSettings.asset", "scene list already matches Development (" + scenes.Length + " scene(s))");
                return;
            }
            EditorBuildSettingsScene[] list = new EditorBuildSettingsScene[scenes.Length];
            for (int i = 0; i < scenes.Length; i++) list[i] = new EditorBuildSettingsScene(scenes[i], true);
            EditorBuildSettings.scenes = list;
            ctx.Add("ProjectSettings/EditorBuildSettings.asset", "scene list set to Development: " + string.Join(", ", scenes) + (skipped.Count > 0 ? " (not on disk: " + string.Join(", ", skipped.ToArray()) + ")" : ""));
        }
    }
}
