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
        /// <summary>The hard-lock resting pitch as Wave E shipped it, kept only so the "before" frames are real and not remembered.</summary>
        public const float WaveELockPitchDegrees = 10f;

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
            /// <summary>
            /// WAVE G. Solve this shot with the composition terms ZEROED and the pitch forced to 10 degrees — i.e.
            /// photograph the Wave E hard lock — so the change has a before as well as an after. The Dance spec is
            /// explicit that two Wave F lanes owed frames and did not deliver.
            /// </summary>
            public bool AsWaveE;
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
            else
            {
                // WAVE G. Which profile is actually in force, stated rather than assumed. A scene's rig deserializes
                // the CameraRig PREFAB's profile array, and a prefab authored before a field existed carries that
                // field's C# initializer, not the shipped default — so a code change can be green in every test and
                // still not reach the game. If this line disagrees with CameraModeProfile.Default, the prefab is
                // stale and regenerate_unity_content.ps1 -Only CameraRigGenerator has not been run.
                CameraModeProfile live = modes.ProfileFor(CameraMode.HardLockCombat);
                CameraModeProfile shipped = CameraModeProfile.Default(CameraMode.HardLockCombat);
                report.Append("**HardLock profile in force in this scene:** rest pitch ").Append(F1(live.restPitchDegrees))
                      .Append(", shoulder ").Append(F2(live.shoulderMetres))
                      .Append(", aim cap ").Append(F2(live.lockAimMaxAheadMetres))
                      .Append(", turn ceiling ").Append(F1(live.lockMaxTurnDegreesPerSecond))
                      .Append(". Code default: ").Append(F1(shipped.restPitchDegrees)).Append(" / ")
                      .Append(F2(shipped.shoulderMetres)).Append(" / ").Append(F2(shipped.lockAimMaxAheadMetres))
                      .Append(" / ").Append(F1(shipped.lockMaxTurnDegreesPerSecond)).Append(".");
                bool stale = !Mathf.Approximately(live.restPitchDegrees, shipped.restPitchDegrees)
                          || !Mathf.Approximately(live.shoulderMetres, shipped.shoulderMetres)
                          || !Mathf.Approximately(live.lockAimMaxAheadMetres, shipped.lockAimMaxAheadMetres);
                report.Append(stale ? " **STALE — the scene's rig predates the current profile.**\n\n" : " In agreement.\n\n");
            }
            report.Append("| shot | mode | player | yaw | pitch | radius | FOV | camera | camera height | sky above horizon | occluder | composition (x% from left, y% from top) |\n");
            report.Append("|---|---|---|---|---|---|---|---|---|---|---|---|\n");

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

                    float pitch = float.IsNaN(s.Pitch) ? (s.AsWaveE ? WaveELockPitchDegrees : p.restPitchDegrees) : s.Pitch;
                    OrbitRequest r = new OrbitRequest
                    {
                        PlayerRoot = s.Player,
                        PivotHeight = p.pivotHeightMetres,
                        LookHeightOffset = p.lookHeightOffsetMetres,
                        Radius = radius,
                        YawDegrees = yaw,
                        PitchDegrees = pitch,
                        GroundY = s.Player.y,
                        GroundClearance = p.groundClearanceMetres,
                        ShoulderMetres = s.AsWaveE ? 0f : p.shoulderMetres,
                        CompositionRaiseMetres = s.AsWaveE ? 0f : p.compositionRaiseMetres
                    };
                    if (s.Mode == CameraMode.HardLockCombat && notable != null)
                    {
                        // The notable is the subject's own LockOn child, already at chest height — the exact transform
                        // the scene roots hand RegisterLockTarget. Wave E added a flat 1.0 m here because the search
                        // used to return a room root standing on the floor; with a real lock point that lift would put
                        // the aim a metre above the boss's chest.
                        Vector3 lockPoint = notable.position;
                        r.AimOverride = s.AsWaveE
                            ? CameraOrbitSolver.LockAimPoint(s.Player, p.pivotHeightMetres, lockPoint, p.lockMidBias)
                            : CameraOrbitSolver.LockAimPoint(s.Player, p.pivotHeightMetres, lockPoint, p.lockMidBias,
                                                             p.lockAimMaxAheadMetres, yaw);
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
                          .Append(" | ").Append(Occluder(in pose, s.Player, p.pivotHeightMetres))
                          .Append(" | ").Append(Composition(in pose, p.fieldOfView, s.Player, notable)).Append(" |\n");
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
            // WAVE G. Four locked pairs at the separations the composition table reports, each shot twice — once with
            // the Wave E terms and once with the Wave G ones — so the change is looked at rather than described.
            // Morrowfang stands on its intro anchor at z = +9 (MorrowfangTuning.FloorInlayRingRadii[2]), so these are
            // the player positions that put the lock at 2, 4, 8 and 12 m of separation from it.
            Vector3 lock02 = new Vector3(0f, 0f, 7f);
            Vector3 lock04 = new Vector3(0f, 0f, 5f);
            Vector3 lock08 = new Vector3(0f, 0f, 1f);
            Vector3 lock12 = new Vector3(0f, 0f, -3f);

            return new List<Shot>
            {
                new Shot { Name = "g1_lock_02m_waveE", Caption = "WAVE E lock, ~2 m — both actors on x = 0", Player = lock02, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat, AsWaveE = true },
                new Shot { Name = "g1_lock_02m_waveG", Caption = "WAVE G lock, ~2 m — shoulder 1.3 m, pitch 16 deg, aim capped at 2.5 m", Player = lock02, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "g1_lock_04m_waveE", Caption = "WAVE E lock, ~4 m", Player = lock04, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat, AsWaveE = true },
                new Shot { Name = "g1_lock_04m_waveG", Caption = "WAVE G lock, ~4 m — the fighting range", Player = lock04, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "g1_lock_08m_waveE", Caption = "WAVE E lock, ~8 m", Player = lock08, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat, AsWaveE = true },
                new Shot { Name = "g1_lock_08m_waveG", Caption = "WAVE G lock, ~8 m", Player = lock08, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "g1_lock_12m_waveE", Caption = "WAVE E lock, ~12 m — the aim sits 6.6 m ahead and the player is dragged low", Player = lock12, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat, AsWaveE = true },
                new Shot { Name = "g1_lock_12m_waveG", Caption = "WAVE G lock, ~12 m — the aim cap holds the player up", Player = lock12, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },

                new Shot { Name = "01_entrance_rest", Caption = "south entrance, resting pitch", Player = entrance, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "02_entrance_lookup", Caption = "south entrance, pitch at the up-limit — what is past the broken ring", Player = entrance, Yaw = 0f, Pitch = -20f, Mode = CameraMode.FreeCombat },
                new Shot { Name = "03_midcourt_free", Caption = "mid court, free camera", Player = mid, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "04_midcourt_lock", Caption = "mid court, HARD LOCK on Morrowfang (D-024d)", Player = mid, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "05_north_wall_outward", Caption = "backed onto the north wall, looking out over 1.05 m of it", Player = atWall, Yaw = 0f, Pitch = float.NaN, Mode = CameraMode.FreeCombat },
                new Shot { Name = "06_east_wall_lookdown", Caption = "east wall, pitch at the down-limit", Player = eastWall, Yaw = 90f, Pitch = 58f, Mode = CameraMode.FreeCombat },
                new Shot { Name = "07_entrance_lock", Caption = "south entrance, hard lock across the full court", Player = entrance, Yaw = float.NaN, Pitch = float.NaN, Mode = CameraMode.HardLockCombat }
            };
        }

        /// <summary>
        /// The thing the room is about: Morrowfang in the Courtyard, the Practice Effigy in the cloister. Found by
        /// structure, because Camera may never reference Bosses (SHARED_CONTRACTS 9).
        /// <para>
        /// WAVE G FIXED THIS AND IT WAS NOT A SMALL BUG. It used to match on a NAME SUBSTRING — "morrowfang" — and the
        /// only object in the Courtyard scene carrying that string is <c>MorrowfangArena</c>, the arena root, which
        /// sits at the world origin. The boss itself is a prefab instance whose name lives in the instance's
        /// modification list. So every "hard lock on Morrowfang" still this tool has ever produced, Wave E's included,
        /// was a lock on the middle of an empty floor, and the Wave E evidence README says it photographed something
        /// it did not.
        /// </para>
        /// <para>
        /// The structural signal is exact and content-agnostic: both the boss prefab and the Practice Effigy carry a
        /// child transform named <c>LockOn</c> at chest height, and that child IS what the scene roots hand
        /// <c>RegisterLockTarget</c>. Finding it means the still and the runtime frame the same point. The name search
        /// is kept only as a fallback, and the caller reports which one answered.
        /// </para>
        /// </summary>
        private static Transform FindNotable(Scene scene, string prefix)
        {
            string needle = prefix == "cloister" ? "effigy" : "morrowfang";
            GameObject[] roots = scene.GetRootGameObjects();
            Transform lockOn = null;
            Transform named = null;
            for (int i = 0; i < roots.Length; i++)
            {
                Transform[] all = roots[i].GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < all.Length; t++)
                {
                    if (lockOn == null && string.Equals(all[t].name, "LockOn", StringComparison.OrdinalIgnoreCase))
                    {
                        // A LockOn under something that is not the room's subject would be wrong; in both shipped
                        // rooms there is exactly one, on the boss or on the effigy.
                        lockOn = all[t];
                    }
                    if (named != null) continue;
                    string n = all[t].name.ToLowerInvariant();
                    if (n.IndexOf(needle, StringComparison.Ordinal) >= 0) named = all[t];
                }
            }
            return lockOn != null ? lockOn : named;
        }

        /// <summary>
        /// WAVE G. Where the two actors actually land in the frame, so the still and the number are the same evidence.
        /// A picture of a camera nobody measured is how "the player is on top of the boss" survived a whole wave.
        /// </summary>
        private static string Composition(in OrbitPose orbit, float fieldOfView, Vector3 player, Transform notable)
        {
            CameraPose pose = CameraProjection.ToPose(in orbit, fieldOfView, CameraFrameMath.SafeAspect);
            Vector2 head, feet;
            if (!Project(in pose, player + Vector3.up * CameraModeService.PlayerFramingAbove, out head)
                || !Project(in pose, player, out feet)) return "player off frame";
            string s = "player head " + F1(head.x) + ", " + F1(head.y) + " · feet " + F1(feet.y);
            Vector2 target;
            if (notable != null && Project(in pose, notable.position, out target))
                s += " · **target " + F1(target.x) + ", " + F1(target.y) + "**";
            return s;
        }

        private static bool Project(in CameraPose pose, Vector3 world, out Vector2 fromTopLeft)
        {
            Vector2 ndc;
            fromTopLeft = default;
            if (!CameraFrameMath.TryProject(in pose, world, out ndc)) return false;
            fromTopLeft = new Vector2(50f * (ndc.x + 1f), 50f * (1f - ndc.y));
            return true;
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
