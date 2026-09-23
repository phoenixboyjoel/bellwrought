// Bellwrought.Editor — Scenes/Bootstrap.unity as code (D-017 order 300 = scenes; root owns the file, B1 generates it).
// Idempotent: opens the existing scene (or creates an empty one), ensures the expected root objects and components exist,
// saves. Camera-less by design (content scenes bring cameras). Objects:
//   GameFlow      — SimulationDriver (clock/EventBus host) + GameFlow (scene flow + pause authority)
//   EventSystem   — UnityEngine.EventSystems.EventSystem + InputSystemUIInputModule (Input System only project; default UI
//                   actions until B3 assigns the project asset). One EventSystem for the whole game: content scenes add none.
//
// Three further roots are added to this same scene by Bellwrought.Menus.Editor.BootstrapMenuGenerator at order 310:
// "Menus" (the screen stack + pause router, Canvas sortingOrder 100) from D2, "DeathCard" (THE BELL DOES NOT ANSWER,
// Canvas 90) from Wave H, and "SceneCurtain" (the fade, Canvas 200) from D2. They are listed in ExternalRoots below so
// this generator leaves them alone instead of reporting them as strays — the split exists so Bellwrought.Editor never
// has to reference the menu assembly that references it.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Bellwrought.Core;

namespace Bellwrought.Editor
{
    public static class BootstrapSceneGenerator
    {
        public const string FlowObjectName = "GameFlow";
        public const string EventSystemObjectName = "EventSystem";
        /// <summary>Bootstrap roots another generator owns. Not created here, not deleted here, not warned about here.</summary>
        public static readonly string[] ExternalRoots = { "Menus", "DeathCard", "SceneCurtain" };

        [ContentGenerator(300)]
        public static void Generate(ContentContext ctx)
        {
            string assetPath = ScenePaths.Bootstrap;
            string fullPath = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            BuildProfileGenerator.EnsureFolder(ScenePaths.Folder.TrimEnd('/'));

            bool created = !File.Exists(fullPath);
            Scene scene = created
                ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)
                : EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                ctx.Error("Bootstrap: could not " + (created ? "create" : "open") + " scene at " + assetPath);
                return;
            }

            List<string> changes = new List<string>();
            GameObject[] roots = scene.GetRootGameObjects();

            GameObject flow = FindRoot(roots, FlowObjectName);
            if (flow == null) { flow = new GameObject(FlowObjectName); changes.Add("+" + FlowObjectName); }
            if (flow.GetComponent<SimulationDriver>() == null) { flow.AddComponent<SimulationDriver>(); changes.Add("+SimulationDriver"); }
            if (flow.GetComponent<GameFlow>() == null) { flow.AddComponent<GameFlow>(); changes.Add("+GameFlow"); }
            flow.transform.SetSiblingIndex(0);

            GameObject es = FindRoot(roots, EventSystemObjectName);
            if (es == null) { es = new GameObject(EventSystemObjectName); changes.Add("+" + EventSystemObjectName); }
            if (es.GetComponent<EventSystem>() == null) { es.AddComponent<EventSystem>(); changes.Add("+EventSystem"); }
            StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) { Object.DestroyImmediate(legacy, true); changes.Add("-StandaloneInputModule (Input System only project)"); }
            if (es.GetComponent<InputSystemUIInputModule>() == null) { es.AddComponent<InputSystemUIInputModule>(); changes.Add("+InputSystemUIInputModule"); }
            es.transform.SetSiblingIndex(1);

            // Camera-less contract: warn about strays, never delete another owner's objects silently.
            roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject go = roots[i];
                if (go == flow || go == es) continue;
                if (IsExternalRoot(go.name)) continue;   // D2's Menus / SceneCurtain, written by BootstrapMenuGenerator (310)
                if (go.GetComponentInChildren<Camera>(true) != null) ctx.Warn("Bootstrap: root object '" + go.name + "' carries a Camera; Bootstrap is camera-less by contract (content scenes own cameras)");
                else ctx.Warn("Bootstrap: unexpected root object '" + go.name + "' left in place (only GameFlow and EventSystem are generated)");
            }
            GameFlow[] flows = Object.FindObjectsByType<GameFlow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (flows.Length > 1) ctx.Error("Bootstrap: " + flows.Length + " GameFlow components in the scene; exactly one is allowed");

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, assetPath);
            if (!saved)
            {
                ctx.Error("Bootstrap: EditorSceneManager.SaveScene returned false for " + assetPath);
                return;
            }
            if (!File.Exists(fullPath))
            {
                ctx.Error("Bootstrap: scene saved but " + fullPath + " does not exist");
                return;
            }
            ctx.Add(assetPath, (created ? "created" : "updated") + " Bootstrap scene" + (changes.Count > 0 ? " (" + string.Join(", ", changes.ToArray()) + ")" : " (no changes)"));
        }

        private static bool IsExternalRoot(string name)
        {
            for (int i = 0; i < ExternalRoots.Length; i++) if (ExternalRoots[i] == name) return true;
            return false;
        }

        private static GameObject FindRoot(GameObject[] roots, string name)
        {
            for (int i = 0; i < roots.Length; i++) if (roots[i] != null && roots[i].name == name) return roots[i];
            return null;
        }
    }
}
