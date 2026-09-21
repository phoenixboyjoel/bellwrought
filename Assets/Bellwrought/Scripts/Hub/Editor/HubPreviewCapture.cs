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
                // WAVE E (E5). Every pose below used to be the 2.5D one (pitch 52, FOV 28, 17-19 m back) and none of
                // it photographed the game any more, so the three gameplay shots are re-posed to D-024a's hub orbit.
                // ARRIVAL is the reason this file was touched at all: E1's `cloister_01_spawn_rest.png` is a blank
                // grey frame because the camera stands 0.03 m inside `WallBlocker_18`, and its evidence tool takes
                // that shot at a hard-coded z = -9.6 rather than at CloisterLayout.Spawn. This one reads the real
                // constant, so it photographs the arrival the player actually gets.
                new Shot { Name = "hub_arrival_rest", Position = HubOrbit(spawn, CloisterLayout.SpawnYaw), LookAt = spawn + Vector3.up * (HubPivotHeight + HubAimAbovePivot), Fov = HubFov },
                // The Silent Bell at the same pose, from the south so the Bell, the Vow Table and the ring all read.
                new Shot { Name = "hub_bell_orbit", Position = HubOrbit(CloisterLayout.OnCircle(180f, 4.2f), 0f), LookAt = new Vector3(0f, HubPivotHeight + HubAimAbovePivot, 0f), Fov = HubFov },
                // Standing at the Morrowfang door the way a player stands at it: the leaf, its state, its inscription.
                new Shot { Name = "hub_door_morrowfang", Position = HubOrbit(morrowfang.Reach, morrowfang.AngleDegrees), LookAt = morrowfang.Prop + Vector3.up * 1.6f, Fov = HubFov },
                // The honesty shot: a warden with no authored fight must read NOT YET FORGED on the door itself (section 2.5).
                new Shot { Name = "hub_door_unforged", Position = HubOrbit(unforged.Reach, unforged.AngleDegrees), LookAt = unforged.Prop + Vector3.up * 1.6f, Fov = HubFov },
                // The Practice Effigy alcove and the rehearsal arch.
                new Shot { Name = "hub_effigy_alcove", Position = CloisterLayout.OnCircle(255f, 1.5f) + Vector3.up * 7.5f, LookAt = CloisterLayout.OnCircle(255f, 7.5f) + Vector3.up * 1.0f, Fov = 46f },
                // The plaque test, and it is now a DIFFERENT test. The old shot asked "is the inscription legible at
                // all" from a 52-degree camera; the answer is now settled by where the player stands. This is the
                // player at the Return Plinth's own reach point with the camera on its orbit arm behind them, which
                // is the only pose from which an inscription is ever read, and it is what StationPlaque's -20 degree
                // lean was derived against (the sight line arrives 20.6 degrees below horizontal here).
                new Shot { Name = "hub_plaque_reading", Position = HubOrbit(CloisterLayout.OnCircle(180f, CloisterLayout.InnerReachRadius), 180f), LookAt = CloisterLayout.OnCircle(180f, CloisterLayout.InnerStationRadius - 0.66f) + Vector3.up * StationPlaque.MountHeight, Fov = HubFov },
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

        // ---- D-024a's hub orbit, as published in Docs/WaveE/E1_CAMERA_POSE.md. Kept as plain numbers rather than a
        // call into Bellwrought.Camera's solver, because this file's job is to photograph what the pose LOOKS like
        // and a preview that silently tracked a solver change would stop being a fixed reference. If E1's table
        // moves, these move with it by hand, and the doc is the thing that says so.
        private const float HubOrbitRadius = 4.5f;
        private const float HubPivotHeight = 1.55f;
        private const float HubAimAbovePivot = 0.20f;
        private const float HubRestPitch = 12f;
        private const float HubFov = 60f;

        /// <summary>Where the hub camera sits for a player standing at <paramref name="footPosition"/> facing <paramref name="yawDegrees"/>.</summary>
        private static Vector3 HubOrbit(Vector3 footPosition, float yawDegrees)
        {
            Vector3 pivot = footPosition + Vector3.up * HubPivotHeight;
            return pivot + Quaternion.Euler(HubRestPitch, yawDegrees, 0f) * Vector3.back * HubOrbitRadius;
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
                // WAVE E (E5): Skybox, not a near-black solid. This preview used to clear to (0.02, 0.022, 0.03) so the
                // geometry read in isolation, which was harmless when the camera was 17 m up and never pointed at the
                // sky. At D-024a's pose a third of the frame is above the horizon and the sky is a third of what this
                // tool is for (R-043), so clearing it away would be photographing a flattering lie.
                cam.clearFlags = CameraClearFlags.Skybox;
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
