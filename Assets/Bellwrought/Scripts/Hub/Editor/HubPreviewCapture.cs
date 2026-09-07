// Bellwrought.Hub.Editor — an editor-only look at the generated cloister. It is NOT a content generator (it writes no
// asset and never runs during regenerate): it opens Scenes/Hub.unity, binds the stations so their inscriptions carry
// real text, renders a few fixed views to PNG, and exits. Its whole purpose is that "the hub looks right" should be a
// picture rather than a claim; the QA capture rig (Bellwrought.Capture, BELLWROUGHT_QA) owns evidence-grade capture.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Hub.Editor.HubPreviewCapture.Capture -bwHubShots <outputDir>
//
// Output goes to a directory outside the asset tree (Logs/ is gitignored), so no PNG ever lands in the repo.
using System;
using System.IO;
using Bellwrought.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Hub.Editor
{
    using Camera = UnityEngine.Camera;   // Bellwrought.Camera is an assembly namespace this one can see

    public static class HubPreviewCapture
    {
        public const string OutputArgument = "-bwHubShots";
        public const int Width = 1920;
        public const int Height = 1080;

        private struct Shot
        {
            public string Name;
            public Vector3 Position;
            public Vector3 LookAt;
            public float Fov;
        }

        [MenuItem("Bellwrought/Hub/Capture Cloister Preview")]
        public static void CaptureMenu()
        {
            Run(Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", Path.Combine("offline", "c1"))));
        }

        /// <summary>Batch entry point. Reads the output directory from -bwHubShots &lt;dir&gt;.</summary>
        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", Path.Combine("offline", "c1")));
            int written = Run(dir);
            Debug.Log("[HubPreview] wrote " + written + " image(s) to " + dir);
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            Scene scene = EditorSceneManager.OpenScene(ScenePaths.Hub, OpenSceneMode.Single);
            if (!scene.IsValid()) { Debug.LogError("[HubPreview] could not open " + ScenePaths.Hub); return 0; }
            BindStationsForPreview(scene);

            Vector3 spawn = CloisterLayout.Spawn;
            StationPlacement morrowfang = default(StationPlacement);
            StationPlacement[] all = CloisterLayout.BuildAll();
            StationPlacement unforged = default(StationPlacement);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Kind != StationKind.WardenDoor) continue;
                if (all[i].Warden == WardenId.Morrowfang) morrowfang = all[i];
                else if (unforged.Kind == StationKind.SilentBell && !WardenTable.Get(all[i].Warden).HasAuthoredFight) unforged = all[i];
            }

            Shot[] shots =
            {
                // The whole cloister from above the entrance: is it a place, or a lit disc in a void?
                new Shot { Name = "hub_overview", Position = new Vector3(0f, 26f, -30f), LookAt = new Vector3(0f, 1.5f, 0f), Fov = 46f },
                // The spec's 2.5D gameplay pose (pitch 52, yaw 45, FOV 28) over the player's entry point.
                new Shot { Name = "hub_gameplay_entrance", Position = spawn + Vector3.up * 1.2f + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 17f, LookAt = spawn + Vector3.up * 1.2f, Fov = 28f },
                // The same pose at the Silent Bell, so the centrepiece and the reliquaries are readable.
                new Shot { Name = "hub_gameplay_bell", Position = new Vector3(0f, 1.2f, 0f) + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 19f, LookAt = new Vector3(0f, 1.8f, 0f), Fov = 30f },
                // A Warden Door at reading distance: the plate, the leaf material, the "not yet forged" state.
                new Shot { Name = "hub_door_morrowfang", Position = CloisterLayout.OnCircle(morrowfang.AngleDegrees, 5.0f) + Vector3.up * 5.2f, LookAt = morrowfang.Prop + Vector3.up * 1.2f, Fov = 34f },
                // The honesty shot: a warden with no authored fight must read NOT YET FORGED on the door itself (section 2.5).
                new Shot { Name = "hub_door_unforged", Position = CloisterLayout.OnCircle(unforged.AngleDegrees, 5.0f) + Vector3.up * 5.2f, LookAt = unforged.Prop + Vector3.up * 1.2f, Fov = 34f },
                // The Practice Effigy alcove and the rehearsal arch.
                new Shot { Name = "hub_effigy_alcove", Position = CloisterLayout.OnCircle(255f, 1.5f) + Vector3.up * 7.5f, LookAt = CloisterLayout.OnCircle(255f, 7.5f) + Vector3.up * 1.0f, Fov = 46f },
                // A plaque at reading distance: is the inscription legible at all, and at what range?
                new Shot { Name = "hub_plaque_reading", Position = CloisterLayout.OnCircle(180f, CloisterLayout.InnerReachRadius - 2.6f) + Vector3.up * 2.4f, LookAt = CloisterLayout.OnCircle(180f, CloisterLayout.InnerStationRadius - 0.66f) + Vector3.up * 0.85f, Fov = 36f },
            };

            int written = 0;
            for (int i = 0; i < shots.Length; i++) if (Render(shots[i], outputDir)) written++;
            return written;
        }

        /// <summary>Gives every station a context so its plaque carries real text in edit mode (OnEnable never runs here).</summary>
        private static void BindStationsForPreview(Scene scene)
        {
            HubProgressionService progression = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length && progression == null; i++) progression = roots[i].GetComponentInChildren<HubProgressionService>(true);
            HubContext context = new HubContext
            {
                Flow = null,
                Progression = progression,
                Player = null,
                Effigy = null,
                Driver = null,
                Save = null,
                CombatLabAvailable = HubScenes.IsLoadable(ScenePaths.CombatLab),
            };
            for (int i = 0; i < roots.Length; i++)
            {
                HubStation[] stations = roots[i].GetComponentsInChildren<HubStation>(true);
                for (int s = 0; s < stations.Length; s++)
                {
                    stations[s].Bind(context);
                    StationPlaque plaque = stations[s].GetComponentInChildren<StationPlaque>(true);
                    if (plaque != null) plaque.Redraw();
                }
            }
        }

        private static bool Render(Shot shot, string outputDir)
        {
            GameObject go = new GameObject("HubPreviewCamera");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.position = shot.Position;
                go.transform.LookAt(shot.LookAt, Vector3.up);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = shot.Fov;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.022f, 0.03f, 1f);
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null) { data.renderPostProcessing = true; data.renderShadows = true; }

                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;

                string path = Path.Combine(outputDir, shot.Name + ".png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log("[HubPreview] " + path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HubPreview] " + shot.Name + " failed: " + ex.Message);
                return false;
            }
            finally
            {
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static string ReadArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
