// Bellwrought.Camera.Editor — photographs the D-024a orbit pose in the two rooms the game actually has.
//
// WHY THIS EXISTS AND WHY IT REPLACES HubCameraEvidence. Every visual claim in Docs/WaveC and Docs/WaveD was made
// through a 17-19 m camera at FOV 28 looking down at 52 degrees. At 4 m and FOV 58 at roughly eye level, none of those
// claims carry: the wall heights, the sky (there is none), the art detail floor and the colonnade exclusions were all
// chosen for a lens that no longer exists. This tool takes the "after" photographs so the damage is observed rather
// than predicted, and it deliberately does NOT flatter them — the shots that look bad are the brief for lane E5.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Camera.Editor.OrbitCameraEvidence.Capture -bwCameraShots <outputDir>
//
// LIMITATIONS, stated rather than glossed. (1) CinemachineBrain and CinemachineDeoccluder are runtime behaviours and
// neither runs in edit mode, so a still shows the SOLVED orbit pose with no collision correction — each row therefore
// also reports a spherecast from that pose to the player against the CameraCollision layer, which is exactly what the
// runtime deoccluder acts on, so the occlusion is MEASURED here even though it is not resolved here. (2) The actors are
// whatever the scene generator authored into the scene; nothing is spawned, animated or posed. (3) The pose is solved
// with CameraOrbitSolver — the same call the runtime service makes — against the profile array on the scene's own rig,
// so scene-local overrides are included.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bellwrought.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Camera.Editor
{
    using Camera = UnityEngine.Camera;

    public static class OrbitCameraEvidence
    {
        public const string OutputArgument = "-bwCameraShots";
        public const int Width = 1920;
        public const int Height = 1080;

        private struct Shot
        {
            public string Name;
            public string Caption;
            public Vector3 Player;
            /// <summary>Absolute camera yaw, degrees. NaN means "aim at the room's notable thing" (the boss, or the cloister centre).</summary>
            public float Yaw;
            /// <summary>Absolute camera pitch, degrees (positive looks down). NaN means the profile's rest pitch.</summary>
            public float Pitch;
            public CameraMode Mode;
            public float ZoomBias;
        }

        [MenuItem("Bellwrought/Camera/Capture Orbit Camera Evidence")]
        public static void CaptureMenu()
        {
            Run(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", Path.Combine("Logs", "orbit-camera-evidence")));
        }

        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", Path.Combine("Logs", "orbit-camera-evidence"));
            int written = Run(dir);
            Debug.Log("[OrbitCameraEvidence] wrote " + written + " image(s) to " + dir);
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            StringBuilder report = new StringBuilder();
            report.Append("# Orbit camera evidence — Wave E / D-024a\n\n");
            report.Append("Generated ").Append(DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture)).Append(".\n");
            report.Append("Pose solved by `CameraOrbitSolver` from the profile array on each scene's own CameraRig, so ");
            report.Append("scene-local overrides are included. No deoccluder (edit mode): the occluder column is a spherecast ");
            report.Append("of radius ").Append(0.25f.ToString(CultureInfo.InvariantCulture)).Append(" m from the camera toward the player.\n\n");

            int written = 0;
            written += Shoot(ScenePaths.Hub, "cloister", outputDir, report);
            written += Shoot(ScenePaths.Morrowfang, "courtyard", outputDir, report);

            File.WriteAllText(Path.Combine(outputDir, "README.md"), report.ToString());
            Debug.Log("[OrbitCameraEvidence] " + outputDir);
            return written;
        }

        private static int Shoot(string scenePath, string prefix, string outputDir, StringBuilder report)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) { report.Append("\n**could not open ").Append(scenePath).Append("**\n"); return 0; }

            CameraRigRoot rig = FindRig(scene);
            CameraModeService modes = rig != null ? rig.Modes : null;
            Transform notable = FindNotable(scene, prefix);
            Camera sceneCamera = rig != null ? rig.OutputCamera : null;

            report.Append("\n## ").Append(prefix).Append(" — `").Append(scenePath).Append("`\n\n");
            if (modes == null) report.Append("_no CameraRig in this scene; shots use the code defaults_\n\n");
            report.Append("| shot | mode | player | yaw | pitch | radius | FOV | camera | camera height | sky above horizon | occluder |\n");
            report.Append("|---|---|---|---|---|---|---|---|---|---|---|\n");

            List<Shot> shots = prefix == "cloister" ? CloisterShots() : CourtyardShots();
            GameObject stand = new GameObject("EvidenceActor");
            int written = 0;
            try
            {
                for (int i = 0; i < shots.Count; i++)
                {
                    Shot s = shots[i];
                    CameraModeProfile p = modes != null ? modes.ProfileFor(s.Mode) : CameraModeProfile.Default(s.Mode);
                    float radius = CameraOrbitState.RadiusForBias(s.ZoomBias, p.distance,
                        Mathf.Min(p.zoomMin, p.distance), Mathf.Max(p.zoomMax, p.distance));

                    float yaw = s.Yaw;
                    if (float.IsNaN(yaw))
                        yaw = notable != null
                            ? CameraOrbitSolver.LockYawDegrees(s.Player, p.pivotHeightMetres, notable.position)
                            : CameraOrbitSolver.BearingDegrees(s.Player, Vector3.zero);

                    OrbitRequest r = new OrbitRequest
                    {
                        PlayerRoot = s.Player,
                        PivotHeight = p.pivotHeightMetres,
                        LookHeightOffset = p.lookHeightOffsetMetres,
                        Radius = radius,
                        YawDegrees = yaw,
                        PitchDegrees = float.IsNaN(s.Pitch) ? p.restPitchDegrees : s.Pitch,
                        GroundY = s.Player.y,
                        GroundClearance = p.groundClearanceMetres
                    };
                    if (s.Mode == CameraMode.HardLockCombat && notable != null)
                    {
                        r.AimOverride = CameraOrbitSolver.LockAimPoint(s.Player, p.pivotHeightMetres,
                            notable.position + Vector3.up * 1.0f, p.lockMidBias);
                        r.HasAimOverride = true;
                    }

                    OrbitPose pose = CameraOrbitSolver.Solve(in r);
                    stand.transform.position = s.Player;

                    string file = prefix + "_" + s.Name + ".png";
                    if (!Render(in pose, p.fieldOfView, sceneCamera, Path.Combine(outputDir, file))) continue;
                    written++;

                    float actualPitch = CameraOrbitSolver.PitchOfDirection(pose.Rotation * Vector3.forward);
                    float halfFov = p.fieldOfView * 0.5f;
                    float skyDegrees = Mathf.Max(0f, halfFov - actualPitch);   // frame top is (pitch - halfFov) above horizontal
                    float skyFraction = Mathf.Clamp01(skyDegrees / p.fieldOfView);

                    report.Append("| `").Append(file).Append("` ").Append(s.Caption)
                          .Append(" | ").Append(s.Mode)
                          .Append(" | ").Append(Fmt(s.Player))
                          .Append(" | ").Append(F1(yaw)).Append(" deg")
                          .Append(" | ").Append(F1(actualPitch)).Append(" deg").Append(pose.GroundClamped ? " (ground-clamped)" : "")
                          .Append(" | ").Append(F1(radius)).Append(" m")
                          .Append(" | ").Append(F1(p.fieldOfView))
                          .Append(" | ").Append(Fmt(pose.Position))
                          .Append(" | ").Append(F2(pose.Position.y - s.Player.y)).Append(" m")
                          .Append(" | ").Append(F1(skyDegrees)).Append(" deg (").Append(Mathf.RoundToInt(skyFraction * 100f)).Append("% of frame)")
                          .Append(" | ").Append(Occluder(in pose, s.Player, p.pivotHeightMetres)).Append(" |\n");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(stand);
            }
            return written;
        }

        /// <summary>
        /// The Unrung Cloister: a 28 m disc inside a 3.6 m wall, with a 12.6 m colonnade ring the old 19 m camera stood
        /// outside of and the 4 m camera stands INSIDE. Numbers from Bellwrought.Hub.CloisterLayout.
        /// </summary>
        private static List<Shot> CloisterShots()
        {
            const float DoorReach = 11.4f;   // CloisterLayout.DoorReachRadius
            Vector3 spawn = new Vector3(0f, 0f, -9.6f);
            float sw = 210f * Mathf.Deg2Rad;
            Vector3 atDoor = new Vector3(Mathf.Sin(sw) * DoorReach, 0f, Mathf.Cos(sw) * DoorReach);

            return new List<Shot>
            {
                new Shot { Name = "01_spawn_rest", Caption = "arrival, resting pitch", Player = spawn, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.Hub },
                new Shot { Name = "02_spawn_lookup", Caption = "arrival, pitch at the up-limit — what is above the 3.6 m wall", Player = spawn, Yaw = 0f, Pitch = -15f, Mode = CameraMode.Hub },
                new Shot { Name = "03_centre_rest", Caption = "dead centre, resting pitch", Player = Vector3.zero, Yaw = 45f, Pitch = float.NaN, Mode = CameraMode.Hub },
                new Shot { Name = "04_centre_zoomout", Caption = "dead centre, dolly at the far end of the hub band", Player = Vector3.zero, Yaw = 45f, Pitch = float.NaN, Mode = CameraMode.Hub, ZoomBias = 1f },
                new Shot { Name = "05_door_outward", Caption = "at the 210 deg Warden Door, camera inside the colonnade ring", Player = atDoor, Yaw = 210f, Pitch = float.NaN, Mode = CameraMode.Hub },
                new Shot { Name = "06_door_inward", Caption = "same spot, looking back across the cloister", Player = atDoor, Yaw = 30f, Pitch = float.NaN, Mode = CameraMode.Hub },
                new Shot { Name = "07_effigy_lock", Caption = "hard lock on the Practice Effigy", Player = new Vector3(2.6f, 0f, 5.2f), Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat }
            };
        }

        /// <summary>
        /// The Courtyard of the First Toll: a 25 m court inside a wall that is 1.05 m tall and deliberately broken
        /// across a fifth of its ring, with an invisible 2.4 m barrier holding the player in.
        /// Numbers from MorrowfangTuning.ArenaRadius = 12.5 and the arena generator.
        /// </summary>
        private static List<Shot> CourtyardShots()
        {
            Vector3 entrance = new Vector3(0f, 0f, -11.3f);      // ArenaRadius - EdgeInset
            Vector3 mid = new Vector3(0f, 0f, -4f);
            Vector3 atWall = new Vector3(0f, 0f, 10.5f);
            Vector3 eastWall = new Vector3(10.5f, 0f, 0f);

            return new List<Shot>
            {
                new Shot { Name = "01_entrance_rest", Caption = "south entrance, resting pitch", Player = entrance, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "02_entrance_lookup", Caption = "south entrance, pitch at the up-limit — what is past the broken ring", Player = entrance, Yaw = 0f, Pitch = -20f, Mode = CameraMode.FreeCombat },
                new Shot { Name = "03_midcourt_free", Caption = "mid court, free camera", Player = mid, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "04_midcourt_lock", Caption = "mid court, HARD LOCK on Morrowfang (D-024d)", Player = mid, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "05_north_wall_outward", Caption = "backed onto the north wall, looking out over 1.05 m of it", Player = atWall, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "06_east_wall_lookdown", Caption = "east wall, pitch at the down-limit", Player = eastWall, Yaw = 90f, Pitch = 58f, Mode = CameraMode.FreeCombat },
                new Shot { Name = "07_entrance_lock", Caption = "south entrance, hard lock across the full court", Player = entrance, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat }
            };
        }

        /// <summary>The thing the room is about: Morrowfang in the Courtyard, the Practice Effigy in the cloister. Found by name, because Camera may never reference Bosses (SHARED_CONTRACTS 9).</summary>
        private static Transform FindNotable(Scene scene, string prefix)
        {
            string needle = prefix == "cloister" ? "effigy" : "morrowfang";
            GameObject[] roots = scene.GetRootGameObjects();
            Transform best = null;
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++)
                {
                    string n = all[t].name.ToLowerInvariant();
                    if (n.IndexOf(needle, StringComparison.Ordinal) < 0) continue;
                    if (n.IndexOf("lock", StringComparison.Ordinal) >= 0) return all[t];   // a lock point beats a root
                    if (best == null) best = all[t];
                }
            }
            return best;
        }

        private static string Occluder(in OrbitPose pose, Vector3 player, float pivotHeight)
        {
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            if (layer < 0) return "**CameraCollision layer missing**";
            Vector3 aim = player + Vector3.up * pivotHeight;
            Vector3 toAim = aim - pose.Position;
            float distance = toAim.magnitude;
            if (distance < 0.05f) return "n/a";
            RaycastHit hit;
            bool blocked = Physics.SphereCast(pose.Position, 0.25f, toAim / distance, out hit,
                Mathf.Max(0f, distance - 0.7f), 1 << layer, QueryTriggerInteraction.Ignore);
            if (!blocked) return "clear";
            return "`" + hit.collider.name + "` at " + F2(hit.distance) + " m";
        }

        private static CameraRigRoot FindRig(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CameraRigRoot rig = roots[i].GetComponentInChildren<CameraRigRoot>(true);
                if (rig != null) return rig;
            }
            return null;
        }

        /// <summary>
        /// Renders one still. Clear flags and background are copied from the scene's OWN output camera, so a scene with
        /// no skybox photographs the flat background colour the player would actually see rather than a flattering one.
        /// </summary>
        private static bool Render(in OrbitPose pose, float fieldOfView, Camera sceneCamera, string path)
        {
            GameObject go = new GameObject("OrbitCameraEvidence");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = fieldOfView;
                cam.nearClipPlane = CameraRigBuilder.NearClip;
                cam.farClipPlane = CameraRigBuilder.FarClip;
                if (sceneCamera != null)
                {
                    cam.clearFlags = sceneCamera.clearFlags;
                    cam.backgroundColor = sceneCamera.backgroundColor;
                    cam.cullingMask = sceneCamera.cullingMask;
                }
                else
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.backgroundColor = new Color(0.192f, 0.302f, 0.475f, 1f);
                }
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

                File.WriteAllBytes(path, image.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[OrbitCameraEvidence] " + path + " failed: " + ex.Message);
                return false;
            }
            finally
            {
                if (image != null) UnityEngine.Object.DestroyImmediate(image);
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static string Fmt(Vector3 v)
        {
            return "(" + F1(v.x) + ", " + F1(v.y) + ", " + F1(v.z) + ")";
        }

        private static string F1(float v) => v.ToString("F1", CultureInfo.InvariantCulture);
        private static string F2(float v) => v.ToString("F2", CultureInfo.InvariantCulture);

        private static string ReadArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
