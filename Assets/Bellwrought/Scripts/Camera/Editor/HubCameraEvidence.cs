// Bellwrought.Camera.Editor — evidence for Wave D defect D-3, because arithmetic is not proof of legibility.
//
// This is NOT a content generator: it writes no asset, runs no generator and never executes during regenerate. It opens
// Scenes/Hub.unity, drives the REAL camera rig — the CameraRig prefab in the scene, CameraModeService in
// CameraContext.Hub, the shipped Hub profile, SetOrbit/SetZoomBias — solves the framing through the shipped
// CameraFramingSolver, and photographs the pose the composer converges to. The "before" shots re-create the band the hub
// shipped with (fixed 19 m, no dolly, inscriptions yawed inward) on the same geometry, so the pair is comparable.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Camera.Editor.HubCameraEvidence.Capture -bwCameraShots <outputDir>
//
// LIMITATION, stated rather than glossed: the still is the SOLVED pose. CinemachineBrain and CinemachineDeoccluder are
// runtime behaviours and neither runs in edit mode, so a shot shows the framing without the deoccluder's correction. Each
// shot therefore also reports a spherecast from that pose to the player against the CameraCollision layer, which is what
// the runtime deoccluder acts on — so the occlusion is measured here even though it is not resolved here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bellwrought.Core;
using Bellwrought.Hub;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Camera.Editor
{
    using Camera = UnityEngine.Camera;

    public static class HubCameraEvidence
    {
        public const string OutputArgument = "-bwCameraShots";
        public const int Width = 1920;
        public const int Height = 1080;

        private struct Shot
        {
            public string Name;
            public string Caption;
            public Vector3 Player;
            public float OrbitDegrees;
            public float ZoomBias;
            /// <summary>Re-create the pre-Wave-D hub: fixed 19 m, no dolly, inscriptions yawed inward.</summary>
            public bool Shipped;
        }

        [MenuItem("Bellwrought/Camera/Capture Hub Camera Evidence")]
        public static void CaptureMenu()
        {
            Run(Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", "hub-camera-evidence")));
        }

        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), Path.Combine("Logs", "hub-camera-evidence"));
            int written = Run(dir);
            Debug.Log("[HubCameraEvidence] wrote " + written + " image(s) to " + dir);
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            Scene scene = EditorSceneManager.OpenScene(ScenePaths.Hub, OpenSceneMode.Single);
            if (!scene.IsValid()) { Debug.LogError("[HubCameraEvidence] could not open " + ScenePaths.Hub); return 0; }

            CameraRigRoot rig = FindRig(scene);
            if (rig == null || rig.Modes == null) { Debug.LogError("[HubCameraEvidence] the hub scene has no CameraRig"); return 0; }
            List<StationPlaque> plaques = BindStations(scene);

            // A stand-in for the player's render root: the rig follows a transform, not a PlayerController.
            GameObject stand = new GameObject("EvidencePlayerRoot");
            CameraModeService modes = rig.Modes;
            modes.SetPlayerVisualRoot(stand.transform);
            modes.SetContext(CameraContext.Hub);

            CameraModeProfile hub = modes.ProfileFor(CameraMode.Hub);
            CameraModeProfile shipped = hub.Clone();
            shipped.zoomMin = 18f; shipped.zoomMax = 20f; shipped.distance = 19f; shipped.allowDolly = false;

            List<Shot> shots = BuildShots(hub);
            StringBuilder report = new StringBuilder();
            report.Append("# Hub camera evidence — Wave D / D-3\n\n");
            report.Append("Generated ").Append(DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture)).Append(" from ").Append(ScenePaths.Hub).Append(".\n");
            report.Append("Every shot is the pose CameraFramingSolver converges to for the shipped Hub profile.\n");
            report.Append("`Shipped` re-creates the pre-Wave-D band (19 m fixed, no dolly, inscriptions yawed inward).\n\n");
            report.Append("| shot | player | orbit | dolly | camera | occluder between camera and player |\n|---|---|---|---|---|---|\n");

            int written = 0;
            for (int i = 0; i < shots.Count; i++)
            {
                Shot s = shots[i];
                CameraModeProfile profile = s.Shipped ? shipped : hub;
                stand.transform.position = s.Player;

                modes.SetOrbit(s.OrbitDegrees);
                modes.SetZoomBias(s.ZoomBias);
                CameraPose pose = SolvePose(profile, s, modes);

                string occluder = AimPlaques(plaques, pose, s.Player, s.Shipped);
                if (!Render(pose, Path.Combine(outputDir, s.Name + ".png"))) continue;
                written++;

                report.Append("| `").Append(s.Name).Append("` ").Append(s.Caption)
                      .Append(" | ").Append(Fmt(s.Player))
                      .Append(" | ").Append(s.OrbitDegrees.ToString("+0.#;-0.#;0", CultureInfo.InvariantCulture)).Append("°")
                      .Append(" | ").Append(Vector3.Distance(pose.Position, s.Player).ToString("F1", CultureInfo.InvariantCulture)).Append(" m")
                      .Append(" | ").Append(Fmt(pose.Position))
                      .Append(" | ").Append(occluder).Append(" |\n");
            }

            modes.SetOrbit(0f);
            modes.SetZoomBias(0f);
            StationPlaque.FacingCameraOverride = null;
            UnityEngine.Object.DestroyImmediate(stand);

            File.WriteAllText(Path.Combine(outputDir, "README.md"), report.ToString());
            Debug.Log("[HubCameraEvidence] " + outputDir);
            return written;
        }

        private static List<Shot> BuildShots(CameraModeProfile hub)
        {
            List<Shot> shots = new List<Shot>(16);
            Vector3 centre = Vector3.zero;

            shots.Add(new Shot { Name = "01_centre_shipped", Caption = "the defect", Player = centre, Shipped = true });
            shots.Add(new Shot { Name = "02_centre_default", Caption = "after, authored distance", Player = centre });
            shots.Add(new Shot { Name = "03_centre_zoomed_out", Caption = "after, dolly +1", Player = centre, ZoomBias = 1f });

            // one shot per Warden Door: the smallest orbit that frames its inscription from the cloister centre.
            StationPlacement[] all = CloisterLayout.BuildAll();
            int n = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Kind != StationKind.WardenDoor) continue;
                float offset = OrbitThatFrames(hub, all[i], hub.zoomMax);
                n++;
                shots.Add(new Shot
                {
                    Name = "1" + n + "_orbit_" + Mathf.RoundToInt(all[i].AngleDegrees).ToString("000") + "_" + Sanitize(all[i].Label),
                    Caption = all[i].Label,
                    Player = centre,
                    OrbitDegrees = float.IsNaN(offset) ? 0f : offset,
                    ZoomBias = 1f
                });
            }

            shots.Add(new Shot { Name = "20_spawn_shipped", Caption = "arrival, before", Player = CloisterLayout.Spawn, Shipped = true });
            shots.Add(new Shot { Name = "21_spawn_default", Caption = "arrival, after", Player = CloisterLayout.Spawn });

            // the near south-west door: the one measured occlusion in the cloister.
            StationPlacement sw = default;
            for (int i = 0; i < all.Length; i++)
                if (all[i].Kind == StationKind.WardenDoor && Mathf.Abs(Mathf.DeltaAngle(all[i].AngleDegrees, 210f)) < 1f) sw = all[i];
            shots.Add(new Shot { Name = "30_southwest_door_shipped", Caption = "standing at the 210° door, before", Player = sw.Reach, Shipped = true });
            shots.Add(new Shot { Name = "31_southwest_door_default", Caption = "standing at the 210° door, after", Player = sw.Reach });
            shots.Add(new Shot { Name = "32_southwest_door_orbited", Caption = "…and orbited 180° to look from inside", Player = sw.Reach, OrbitDegrees = 180f });
            return shots;
        }

        /// <summary>The smallest |orbit| that puts a door's inscription inside the HUD-safe band from the cloister centre.</summary>
        private static float OrbitThatFrames(CameraModeProfile hub, StationPlacement door, float distance)
        {
            Vector3[] corners = new Vector3[4];
            FramingLimits limits = FramingLimits.Default;
            float top = 1f - 2f * limits.TopReserved, bottom = -1f + 2f * limits.Bottom, side = 1f - 2f * limits.Side;
            for (int step = 0; step <= 90; step++)
            {
                for (int sign = 1; sign >= -1; sign -= 2)
                {
                    float offset = step * 2f * sign;
                    CameraPose pose = PoseFor(hub, Vector3.zero, offset, distance);
                    float facing = CameraFrameMath.PlanarYawDegrees(pose.Rotation) + 180f;
                    StationPlaque.FaceCorners(PlaquePosition(door), facing, StationPlaque.DefaultLeanDegrees, corners);
                    bool inside = true;
                    for (int c = 0; c < 4 && inside; c++)
                    {
                        Vector2 ndc;
                        if (!CameraFrameMath.TryProject(in pose, corners[c], out ndc)) { inside = false; break; }
                        if (ndc.y < bottom || ndc.y > top || ndc.x < -side || ndc.x > side) inside = false;
                    }
                    if (inside) return offset;
                }
            }
            return float.NaN;
        }

        /// <summary>
        /// The yaw the pre-Wave-D generator gave this stone: <see cref="StationPlacement.PropYaw"/>, matched by finding
        /// the placement whose computed plaque position is nearest this one.
        /// </summary>
        private static float AuthoredInwardYaw(StationPlaque plaque)
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            Vector3 here = plaque.transform.position;
            float best = float.MaxValue;
            float yaw = 0f;
            for (int i = 0; i < all.Length; i++)
            {
                Vector3 p = PlaquePosition(all[i]);
                float d = (p - here).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                yaw = all[i].PropYaw;
            }
            return yaw;
        }

        private static Vector3 PlaquePosition(StationPlacement s)
        {
            float minimumGap = s.Kind == StationKind.SilentBell ? CloisterLayout.BellPlinthRadius + 0.75f : 0f;
            return StationPlaque.PositionFor(s.Prop, s.Reach, minimumGap);
        }

        private static CameraPose PoseFor(CameraModeProfile p, Vector3 player, float orbit, float distance)
        {
            FramingRequest r = default;
            r.Rotation = Quaternion.Euler(CameraModeService.DefaultArenaPitchDegrees, CameraModeService.DefaultArenaYawDegrees + orbit, 0f);
            r.FieldOfView = p.fieldOfView;
            r.Aspect = CameraFrameMath.SafeAspect;
            r.TrackingPoint = player;
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.MinDistance = Mathf.Min(p.zoomMin, distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, distance);
            r.Distance = distance;
            r.AllowDolly = p.allowDolly;
            r.Player = new FramingSubject(player, CameraModeService.PlayerGroupRadius,
                CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow);
            r.Limits = FramingLimits.Default;
            return CameraFramingSolver.Solve(in r).Pose;
        }

        /// <summary>
        /// The pose the live rig produces for this shot. The service's own UpdateFraming is driven first so the shot is the
        /// pose the shipped code chooses; the "shipped" comparison shots are solved against the retired profile instead.
        /// </summary>
        private static CameraPose SolvePose(CameraModeProfile profile, Shot s, CameraModeService modes)
        {
            if (!s.Shipped)
            {
                modes.UpdateFraming();
                if (modes.HasFraming) return modes.LastFraming.Pose;
            }
            float distance = s.Shipped
                ? profile.distance
                : CameraOrbitState.DistanceForBias(s.ZoomBias, profile.distance,
                    Mathf.Min(profile.zoomMin, profile.distance), Mathf.Max(profile.zoomMax, profile.distance));
            return PoseFor(profile, s.Player, s.OrbitDegrees, distance);
        }

        /// <summary>
        /// Turns every inscription to the shot's camera (or leaves the retired inward yaw for a "shipped" shot), refreshes
        /// its text, and measures whether anything on the CameraCollision layer stands between the camera and the player.
        /// </summary>
        private static string AimPlaques(List<StationPlaque> plaques, in CameraPose pose, Vector3 player, bool shipped)
        {
            float yaw = CameraFrameMath.PlanarYawDegrees(pose.Rotation);
            for (int i = 0; i < plaques.Count; i++)
            {
                // A "shipped" shot puts the stone back on the retired INWARD yaw (PropYaw, i.e. facing the cloister
                // centre) so the before/after pair is a real comparison and not the same render twice. ApplyFacing takes a
                // camera yaw and adds 180, so the inward yaw is asked for as (inward − 180).
                plaques[i].ApplyFacing(shipped ? AuthoredInwardYaw(plaques[i]) - 180f : yaw, 0f);
                plaques[i].Redraw();
            }

            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            if (layer < 0) return "**CameraCollision layer missing** — the deoccluder has nothing to collide with";
            Vector3 toPlayer = player - pose.Position;
            float distance = toPlayer.magnitude;
            if (distance < 0.01f) return "n/a";
            RaycastHit hit;
            bool blocked = Physics.SphereCast(pose.Position, 0.35f, toPlayer / distance, out hit,
                Mathf.Max(0f, distance - 1.0f), 1 << layer, QueryTriggerInteraction.Ignore);
            if (!blocked) return "clear";
            return "`" + hit.collider.name + "` at " + hit.point.y.ToString("F2", CultureInfo.InvariantCulture)
                 + " m (runtime deoccluder resolves this; edit-mode stills do not)";
        }

        private static string Sanitize(string label)
        {
            StringBuilder sb = new StringBuilder(label.Length);
            for (int i = 0; i < label.Length; i++)
            {
                char c = label[i];
                sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_');
            }
            return sb.ToString();
        }

        private static string Fmt(Vector3 v)
        {
            return "(" + v.x.ToString("F1", CultureInfo.InvariantCulture) + ", " + v.y.ToString("F1", CultureInfo.InvariantCulture)
                 + ", " + v.z.ToString("F1", CultureInfo.InvariantCulture) + ")";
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

        /// <summary>Gives every station a context so its inscription carries real text in edit mode (OnEnable never runs here).</summary>
        private static List<StationPlaque> BindStations(Scene scene)
        {
            List<StationPlaque> plaques = new List<StationPlaque>(24);
            HubProgressionService progression = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length && progression == null; i++)
                progression = roots[i].GetComponentInChildren<HubProgressionService>(true);
            // Player/Effigy are deliberately left at their defaults: naming them would drag Bellwrought.Player and
            // Bellwrought.Bosses into this assembly's reference set for a null.
            HubContext context = new HubContext
            {
                Flow = null,
                Progression = progression,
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
                    if (plaque != null) { plaque.Redraw(); plaques.Add(plaque); }
                }
            }
            return plaques;
        }

        private static bool Render(in CameraPose pose, string path)
        {
            GameObject go = new GameObject("HubCameraEvidence");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = pose.FieldOfView;
                cam.nearClipPlane = CameraRigBuilder.NearClip;
                cam.farClipPlane = CameraRigBuilder.FarClip;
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

                File.WriteAllBytes(path, image.EncodeToPNG());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[HubCameraEvidence] " + path + " failed: " + ex.Message);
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
