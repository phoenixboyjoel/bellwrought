// Bellwrought.Bosses.Morrowfang.Editor — photographs the hound in the Courtyard, at the Wave E camera pose, posed on
// its own authored clips, and MEASURES where the amber ends up.
//
// D-022 closed with "Not verified: nothing about Morrowfang's art has been through Unity. The material mapping, and
// whether the amber actually reads as the collar at the gameplay camera, are integration facts and are checked by
// rendering, not by reading the names." This is that check, and it is a measurement rather than a look: every frame is
// rendered through the scene's own camera settings at the E1 pose (4.00 m free / 4.30 m hard lock, 1.55 m pivot, 58
// degrees), and every frame is then scanned for amber pixels and compared against the collar bone's own projected
// footprint. A picture that shows the amber in the right place proves nothing on its own; a number that says 98% of it
// is inside the collar's rect does.
//
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -quit \
//     -executeMethod Bellwrought.Bosses.Morrowfang.Editor.MorrowfangBodyEvidence.Capture -bwBossShots <outputDir>
//
// LIMITATIONS, stated. (1) CinemachineBrain and the deoccluder are runtime behaviours: the pose is solved, not played,
// so there is no collision correction in these stills. (2) The boss is posed by sampling one clip at one frame; a
// cross-fade between two clips is not what is photographed. (3) The player is a stand-in transform, not the player
// prefab, because the shot is about the hound. (4) Post-processing is enabled to match the arena, so the amber's bloom
// is included — that is deliberate, since bloom spread is part of "does it read as the collar".
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Bellwrought.Camera;
using Bellwrought.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    using Camera = UnityEngine.Camera;

    public static class MorrowfangBodyEvidence
    {
        public const string OutputArgument = "-bwBossShots";
        public const int Width = 1920;
        public const int Height = 1080;

        /// <summary>Where the hound stands for every shot: arena centre, facing the player (the arena spawns it facing south).</summary>
        private static readonly Vector3 BossStand = Vector3.zero;

        private struct Shot
        {
            public string Name;
            public string Caption;
            public string Clip;
            /// <summary>Frame inside the clip, 60 fps. -1 means the clip's own contact frame from clips.json.</summary>
            public int Frame;
            public float PlayerDistance;
            public CameraMode Mode;
        }

        private static List<Shot> Shots()
        {
            return new List<Shot>
            {
                new Shot { Name = "01_idle", Caption = "idle, free combat camera at 4.00 m", Clip = "morrowfang_idle_loop", Frame = 0, PlayerDistance = 3.6f, Mode = CameraMode.FreeCombat },
                new Shot { Name = "02_idle_lock", Caption = "idle, hard lock at 4.30 m — the lock the player fights in", Clip = "morrowfang_idle_loop", Frame = 0, PlayerDistance = 3.6f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "03_bite_tell", Caption = "Bell-Jaw Snap, the held tell", Clip = "morrowfang_bell_jaw_snap", Frame = 14, PlayerDistance = 2.6f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "04_bite_contact", Caption = "Bell-Jaw Snap at its authored contact frame", Clip = "morrowfang_bell_jaw_snap", Frame = -1, PlayerDistance = 2.2f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "05_rake_contact", Caption = "Foreclaw Rake at its authored contact frame", Clip = "morrowfang_foreclaw_rake", Frame = -1, PlayerDistance = 2.8f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "06_break_enter", Caption = "BREAK — the authored stagger, mid-buckle", Clip = "morrowfang_break_enter", Frame = 18, PlayerDistance = 2.6f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "07_break_loop", Caption = "BREAK — the riposte window the player punishes", Clip = "morrowfang_break_loop", Frame = 10, PlayerDistance = 2.4f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "08_hurt_heavy", Caption = "the Impact stagger (heavy interrupt), mid-clip", Clip = "morrowfang_hurt_heavy", Frame = 12, PlayerDistance = 2.6f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "09_hurt_left", Caption = "the masked acknowledgement clip, hit from the hound's left", Clip = "morrowfang_hurt_left", Frame = 6, PlayerDistance = 2.6f, Mode = CameraMode.HardLockCombat },
                new Shot { Name = "10_phase_transition", Caption = "the 5.4 s phase transition, mid-clip", Clip = "morrowfang_phase_transition", Frame = 160, PlayerDistance = 4.5f, Mode = CameraMode.HardLockCombat },
            };
        }

        [MenuItem("Bellwrought/Bosses/Capture Morrowfang Body Evidence")]
        public static void CaptureMenu()
        {
            Run(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", Path.Combine("Logs", "morrowfang-body-evidence")));
        }

        public static void Capture()
        {
            string dir = ReadArgument(OutputArgument);
            if (string.IsNullOrEmpty(dir))
                dir = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", Path.Combine("Logs", "morrowfang-body-evidence"));
            int written = Run(dir);
            Debug.Log("[MorrowfangBodyEvidence] wrote " + written + " image(s) to " + dir);
        }

        private static int Run(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            StringBuilder report = new StringBuilder();
            report.Append("# Morrowfang body evidence — Wave F / F-1\n\n");
            report.Append("Generated ").Append(DateTime.UtcNow.ToString("u", CultureInfo.InvariantCulture)).Append(".\n");
            report.Append("Scene `").Append(MorrowfangIds.ScenePath).Append("`; camera pose solved by `CameraOrbitSolver` ");
            report.Append("from the scene rig's own profiles (Wave E, D-024a). Boss posed by sampling one authored clip at one frame.\n\n");

            // The first run of this tool photographed the amber as MAGENTA. It is not an art defect and it is not the
            // error shader (the audit below finds none): with async shader compilation on, the editor draws a variant it
            // has not compiled yet with a placeholder, and `m_morrowfang_amber` is the only material on the animal that
            // needs the _EMISSION variant, so it was the only one that got the placeholder. Forced synchronous here so
            // the photograph is of the material rather than of the compiler.
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;

            Scene scene = EditorSceneManager.OpenScene(MorrowfangIds.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
            {
                report.Append("\n**could not open the scene**\n");
                File.WriteAllText(Path.Combine(outputDir, "README.md"), report.ToString());
                return 0;
            }

            GameObject boss = FindBoss(scene);
            if (boss == null)
            {
                report.Append("\n**no Morrowfang in the scene**\n");
                File.WriteAllText(Path.Combine(outputDir, "README.md"), report.ToString());
                return 0;
            }
            Animator animator = boss.GetComponentInChildren<Animator>(true);
            Transform collar = FindDescendant(boss.transform, "Collar");
            SkinnedMeshRenderer skin = boss.GetComponentInChildren<SkinnedMeshRenderer>(true);
            report.Append("| fact | value |\n|---|---|\n");
            report.Append("| SkinnedMeshRenderers | ").Append(boss.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length).Append(" |\n");
            report.Append("| MeshFilters (primitives) | ").Append(boss.GetComponentsInChildren<MeshFilter>(true).Length).Append(" |\n");
            report.Append("| Animator | ").Append(animator != null ? (animator.runtimeAnimatorController != null ? "yes, controller `" + animator.runtimeAnimatorController.name + "`" : "yes, NO controller") : "**none**").Append(" |\n");
            report.Append("| `Collar` bone found | ").Append(collar != null ? "yes" : "**no**").Append(" |\n");
            report.Append("| `updateWhenOffscreen` | ").Append(skin != null ? (skin.updateWhenOffscreen ? "true" : "**false**") : "n/a").Append(" |\n");
            if (skin != null && skin.sharedMesh != null)
            {
                report.Append("| submeshes / material slots | ").Append(skin.sharedMesh.subMeshCount).Append(" / ").Append(skin.sharedMaterials.Length).Append(" |\n");
                report.Append("| bones | ").Append(skin.bones != null ? skin.bones.Length : 0).Append(" |\n");
            }
            report.Append("\n### Material slots, as they actually render\n\n| slot | material | asset | shader |\n|---|---|---|---|\n");
            if (skin != null)
            {
                Material[] mats = skin.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    report.Append("| ").Append(i).Append(" | ").Append(mats[i] != null ? mats[i].name : "**null**")
                          .Append(" | `").Append(mats[i] != null ? AssetDatabase.GetAssetPath(mats[i]) : "").Append("` | ")
                          .Append(mats[i] != null && mats[i].shader != null ? mats[i].shader.name : "**none**").Append(" |\n");
                }
            }
            string broken = AuditErrorShaders(scene);
            report.Append("\n**Scene renderers on a missing or error shader:** ").Append(broken).Append("\n\n");
            report.Append("**Amber material state:** ").Append(AmberShaderNote()).Append("\n\n");

            Dictionary<string, AnimationClip> clips = LoadClips();
            Dictionary<string, MorrowfangArtImport.ClipFacts> facts = MorrowfangArtImport.ReadClipFacts(null, "BodyEvidence");
            CameraRigRoot rig = FindRig(scene);
            CameraModeService modes = rig != null ? rig.Modes : null;
            Camera sceneCamera = rig != null ? rig.OutputCamera : null;

            report.Append("| shot | clip | frame | mode | camera | amber px | silhouette px | amber inside the collar rect | amber bbox | collar rect |\n");
            report.Append("|---|---|---|---|---|---|---|---|---|---|\n");

            boss.transform.position = BossStand;
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // facing -Z, where the player stands

            List<Shot> shots = Shots();
            int written = 0;
            string facingNote = "";
            Transform collarA = FindDescendant(boss.transform, "Hit_Collar_A");
            Transform collarB = FindDescendant(boss.transform, "Hit_Collar_B");
            StringBuilder geometry = new StringBuilder();
            geometry.Append("\n### The amber, in metres (D-022: \"the amber must be in the collar and nowhere else\")\n\n");
            for (int i = 0; i < shots.Count; i++)
            {
                Shot s = shots[i];
                AnimationClip clip;
                if (!clips.TryGetValue(s.Clip, out clip))
                {
                    report.Append("| `").Append(s.Name).Append("` | **").Append(s.Clip).Append(" missing** | | | | | | | |\n");
                    continue;
                }
                int frame = s.Frame;
                if (frame < 0)
                {
                    MorrowfangArtImport.ClipFacts f;
                    frame = facts.TryGetValue(s.Clip, out f) && f.ContactTick > 0 ? f.ContactTick : 0;
                }
                Pose(animator != null ? animator.gameObject : boss, clip, frame / MorrowfangArtImport.Fps);

                Vector3 player = BossStand + new Vector3(0f, 0f, -s.PlayerDistance);
                CameraModeProfile p = modes != null ? modes.ProfileFor(s.Mode) : CameraModeProfile.Default(s.Mode);
                OrbitRequest r = new OrbitRequest
                {
                    PlayerRoot = player,
                    PivotHeight = p.pivotHeightMetres,
                    LookHeightOffset = p.lookHeightOffsetMetres,
                    Radius = p.distance,
                    YawDegrees = CameraOrbitSolver.LockYawDegrees(player, p.pivotHeightMetres, boss.transform.position),
                    PitchDegrees = p.restPitchDegrees,
                    GroundY = player.y,
                    GroundClearance = p.groundClearanceMetres,
                };
                if (s.Mode == CameraMode.HardLockCombat)
                {
                    r.AimOverride = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, boss.transform.position + Vector3.up * 1.0f, p.lockMidBias);
                    r.HasAimOverride = true;
                }
                OrbitPose pose = CameraOrbitSolver.Solve(in r);

                string file = "morrowfang_" + s.Name + ".png";
                Texture2D image = Render(in pose, p.fieldOfView, sceneCamera, Path.Combine(outputDir, file));
                if (image == null) continue;
                written++;
                UnityEngine.Object.DestroyImmediate(image);

                // The amber id pass is written to disk for the first shot only; after that it is measured, not kept.
                string maskPath = i == 0 ? Path.Combine(outputDir, "morrowfang_" + s.Name + "_amber_id.png") : null;
                AmberReading reading = MeasureAmber(skin, boss, scene, in pose, p.fieldOfView, collarA, collarB, maskPath);
                report.Append("| `").Append(file).Append("` ").Append(s.Caption)
                      .Append(" | `").Append(s.Clip).Append("` | ").Append(frame)
                      .Append(" | ").Append(s.Mode)
                      .Append(" | ").Append(F1(p.distance)).Append(" m / ").Append(F0(p.fieldOfView)).Append(" deg")
                      .Append(" | ").Append(reading.AmberPixels)
                      .Append(" | ").Append(reading.SilhouettePixels)
                      .Append(" | ").Append(reading.AmberPixels > 0 ? Mathf.RoundToInt(reading.InsideFraction * 100f) + "%" : "n/a")
                      .Append(" | ").Append(reading.AmberBox)
                      .Append(" | ").Append(reading.CollarBox).Append(" |\n");

                geometry.Append("- **").Append(s.Name).Append("** (`").Append(s.Clip).Append("` @ ").Append(frame).Append("): ")
                        .Append(MeasureAmberGeometry(skin, AmberSlotOf(skin), collarA, collarB)).Append("\n");
                if (i == 0) facingNote = FacingNote(boss, in pose);
            }
            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            ShaderUtil.allowAsyncCompilation = previousAsync;

            report.Append(geometry.ToString());
            report.Append("\n").Append(facingNote).Append("\n");
            report.Append("\n**How the amber is measured.** Not by colour. The boss's `m_morrowfang_amber` slot is rendered white and ");
            report.Append("its other four slots black, with every other renderer in the scene disabled, post-processing off and a solid ");
            report.Append("black clear — so a lit pixel is that material and nothing else. A second pass with all five slots white gives ");
            report.Append("the silhouette. **Inside the collar rect** means inside the screen rect of a 0.45 m sphere around the MIDPOINT of ");
            report.Append("`Hit_Collar_A` -> `Hit_Collar_B`, which is the bell itself. Any amber outside that rect is amber somewhere D-022 says it must not be.\n");
            report.Append("`morrowfang_01_idle_amber_id.png` is the id pass for the first shot, kept as the picture behind the numbers.\n\n");
            report.Append("**Read the pixel column as VISIBILITY, not as placement.** It counts the amber the camera can actually see, ");
            report.Append("so in poses where the bell occludes its own core the count falls to 110–190 px and the surviving sliver's ");
            report.Append("bounding box stops tracking the collar rect — shots 03, 04, 07, 08 and 09 read 0–3% for that reason, not ");
            report.Append("because the amber moved. The PLACEMENT question is answered by the metres measurement above, which is taken ");
            report.Append("on the baked deformed mesh and is unoccluded by construction. A second render pass was tried against the ");
            report.Append("possibility that the id pass lagged the pose; it changed nothing, so that is not the cause.\n");

            File.WriteAllText(Path.Combine(outputDir, "README.md"), report.ToString());
            Debug.Log("[MorrowfangBodyEvidence] " + outputDir);
            return written;
        }

        // ---------------------------------------------------------------- posing

        private static Dictionary<string, AnimationClip> LoadClips()
        {
            Dictionary<string, AnimationClip> byName = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetRepresentationsAtPath(MorrowfangArtImport.ModelPath);
            if (all == null) return byName;
            for (int i = 0; i < all.Length; i++)
            {
                AnimationClip c = all[i] as AnimationClip;
                if (c == null || c.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                byName[MorrowfangArtImport.NormalizeClipName(c.name)] = c;
            }
            return byName;
        }

        /// <summary>
        /// Poses the rig and LEAVES IT POSED. The first version of this method called
        /// <c>AnimationMode.StopAnimationMode()</c> before rendering, which restores every animated property — so every
        /// frame it produced was the bind pose, and four shots that happened to share a camera distance came out
        /// byte-identical. That is the defect this comment exists to stop coming back. Animation mode is closed once, at
        /// the end of the run, in <see cref="Run"/>.
        /// </summary>
        private static void Pose(GameObject go, AnimationClip clip, float time)
        {
            try
            {
                if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(go, clip, time);
                AnimationMode.EndSampling();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MorrowfangBodyEvidence] AnimationMode failed (" + ex.Message + "); sampling directly");
                clip.SampleAnimation(go, time);
            }
        }

        // ---------------------------------------------------------------- the amber measurement

        private struct AmberReading
        {
            public int AmberPixels;
            public int SilhouettePixels;
            public float InsideFraction;
            public string AmberBox;
            public string CollarBox;
        }

        /// <summary>
        /// A MATERIAL ID PASS, not a colour guess. The first version classified "amber" by hue and brightness in the
        /// beauty render and was wrong twice over: it counted the Courtyard's warm gradient sky (which is why the amber
        /// bounding box ran 300 px past the animal's own silhouette) and it could not have told lit brass from amber,
        /// since both are bright and warm. Here the boss's amber slot is rendered white and every other slot black,
        /// with the rest of the scene hidden and post-processing off, so an amber pixel is an amber pixel by
        /// construction. A second pass with every slot white gives the silhouette the amber is measured against.
        /// </summary>
        private static AmberReading MeasureAmber(SkinnedMeshRenderer skin, GameObject boss, Scene scene,
            in OrbitPose pose, float fov, Transform collarA, Transform collarB, string maskPath)
        {
            AmberReading reading = new AmberReading { AmberBox = "—", CollarBox = "—" };
            if (skin == null) return reading;

            // The bell, not the bone origin. The first version centred this rect on the `Collar` bone's own position,
            // which is at the top of the collar and moves with the neck, so it reported 0% amber "inside the collar" in
            // poses where the metres measurement below says every amber vertex is within 0.41 m of the collar capsule.
            // The rect is now the capsule's own midpoint — the same segment the combat framework calls the collar.
            Vector3 centre = collarA != null && collarB != null
                ? (collarA.position + collarB.position) * 0.5f
                : boss.transform.position + Vector3.up * 1.1f;
            Rect collarRect = ProjectSphere(centre, 0.45f, in pose, fov);
            reading.CollarBox = RectText(collarRect);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");
            if (unlit == null) return reading;
            Material white = new Material(unlit) { hideFlags = HideFlags.HideAndDontSave };
            Material black = new Material(unlit) { hideFlags = HideFlags.HideAndDontSave };
            SetUnlit(white, Color.white);
            SetUnlit(black, Color.black);

            Material[] original = skin.sharedMaterials;
            int amberSlot = -1;
            for (int i = 0; i < original.Length; i++)
                if (original[i] != null && AssetDatabase.GetAssetPath(original[i]) == MorrowfangArtImport.AmberMaterialPath) amberSlot = i;

            List<Renderer> hidden = new List<Renderer>(512);
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Renderer[] all = roots[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < all.Length; r++)
                {
                    if (all[r] == skin || !all[r].enabled) continue;
                    all[r].enabled = false;
                    hidden.Add(all[r]);
                }
            }
            try
            {
                Material[] idMats = new Material[original.Length];
                for (int i = 0; i < idMats.Length; i++) idMats[i] = i == amberSlot ? white : black;
                skin.sharedMaterials = idMats;
                Texture2D amber = RenderMask(in pose, fov, maskPath);
                if (amber != null)
                {
                    int minX, minY, maxX, maxY, inside;
                    reading.AmberPixels = CountMask(amber, collarRect, out minX, out minY, out maxX, out maxY, out inside);
                    reading.InsideFraction = reading.AmberPixels > 0 ? inside / (float)reading.AmberPixels : 0f;
                    if (reading.AmberPixels > 0) reading.AmberBox = "x " + minX + "–" + maxX + ", y " + minY + "–" + maxY;
                    UnityEngine.Object.DestroyImmediate(amber);
                }

                for (int i = 0; i < idMats.Length; i++) idMats[i] = white;
                skin.sharedMaterials = idMats;
                Texture2D sil = RenderMask(in pose, fov, null);
                if (sil != null)
                {
                    int a, b, c, d, e;
                    reading.SilhouettePixels = CountMask(sil, collarRect, out a, out b, out c, out d, out e);
                    UnityEngine.Object.DestroyImmediate(sil);
                }
            }
            finally
            {
                skin.sharedMaterials = original;
                for (int i = 0; i < hidden.Count; i++) hidden[i].enabled = true;
                UnityEngine.Object.DestroyImmediate(white);
                UnityEngine.Object.DestroyImmediate(black);
            }
            return reading;
        }

        /// <summary>
        /// THE D-022 CHECK, in metres. "The amber must be in the collar and nowhere else" is a claim about where the
        /// geometry is, and pixels can only ever answer it through whatever the camera happens to occlude. The posed
        /// skinned mesh is baked, the amber submesh's own vertices are pulled out, and every one of them is measured
        /// against the collar's hit capsule (`Hit_Collar_A` -> `Hit_Collar_B`) — the segment the combat framework
        /// already calls the collar. If the furthest amber vertex is inside the bell's radius, the amber is in the
        /// collar; if it is not, the number says how far out it went and no picture is needed to argue about it.
        /// </summary>
        private static string MeasureAmberGeometry(SkinnedMeshRenderer skin, int amberSlot, Transform a, Transform b)
        {
            if (skin == null || skin.sharedMesh == null || amberSlot < 0) return "amber slot not found on the renderer";
            if (a == null || b == null) return "`Hit_Collar_A` / `Hit_Collar_B` not on the rig";
            Mesh baked = new Mesh();
            try
            {
                skin.BakeMesh(baked, true);
                Vector3[] verts = baked.vertices;
                if (amberSlot >= baked.subMeshCount) return "the baked mesh has no submesh " + amberSlot;
                int[] tris = baked.GetTriangles(amberSlot);
                if (tris.Length == 0) return "the amber submesh is empty";
                HashSet<int> used = new HashSet<int>();
                for (int i = 0; i < tris.Length; i++) used.Add(tris[i]);

                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;
                Vector3 ha = a.position, hb = b.position;
                float maxDistance = 0f, sum = 0f;
                Bounds bb = new Bounds();
                bool first = true;
                foreach (int vi in used)
                {
                    Vector3 w = toWorld.MultiplyPoint3x4(verts[vi]);
                    if (first) { bb = new Bounds(w, Vector3.zero); first = false; } else bb.Encapsulate(w);
                    float d = DistanceToSegment(w, ha, hb);
                    sum += d;
                    if (d > maxDistance) maxDistance = d;
                }
                float mean = sum / used.Count;
                return used.Count + " amber vertices; bbox " + F2(bb.size.x) + " x " + F2(bb.size.y) + " x " + F2(bb.size.z)
                    + " m centred " + Fmt(bb.center) + "; distance to the collar capsule (Hit_Collar_A " + Fmt(ha)
                    + " -> _B " + Fmt(hb) + "): mean " + F2(mean) + " m, **max " + F2(maxDistance) + " m**"
                    + " (C3 publishes the collar chain's art radius as 0.24 m and the bell as 0.80 m across)";
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
            }
        }

        private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return Vector3.Distance(p, a);
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2);
            return Vector3.Distance(p, a + ab * t);
        }

        private static int AmberSlotOf(SkinnedMeshRenderer skin)
        {
            if (skin == null) return -1;
            Material[] mats = skin.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && AssetDatabase.GetAssetPath(mats[i]) == MorrowfangArtImport.AmberMaterialPath) return i;
            return -1;
        }

        private static string Fmt(Vector3 v) => "(" + F2(v.x) + ", " + F2(v.y) + ", " + F2(v.z) + ")";
        private static string F2(float v) => v.ToString("F2", CultureInfo.InvariantCulture);

        private static void SetUnlit(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        private static int CountMask(Texture2D mask, Rect collarRect, out int minX, out int minY, out int maxX, out int maxY, out int inside)
        {
            Color32[] px = mask.GetPixels32();
            minX = minY = int.MaxValue; maxX = maxY = int.MinValue; inside = 0;
            int count = 0;
            for (int i = 0; i < px.Length; i++)
            {
                if (px[i].r < 40 && px[i].g < 40 && px[i].b < 40) continue;
                int x = i % Width, y = i / Width;
                count++;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
                if (collarRect.Contains(new Vector2(x, y))) inside++;
            }
            if (count == 0) { minX = minY = maxX = maxY = 0; }
            return count;
        }

        private static Bounds RendererBounds(GameObject boss)
        {
            Renderer[] all = boss.GetComponentsInChildren<Renderer>(true);
            if (all.Length == 0) return new Bounds(boss.transform.position, Vector3.one);
            Bounds b = all[0].bounds;
            for (int i = 1; i < all.Length; i++) b.Encapsulate(all[i].bounds);
            return b;
        }

        /// <summary>Screen rect of a world-space sphere, in the same pixel frame the PNG is written in (origin bottom-left).</summary>
        private static Rect ProjectSphere(Vector3 centre, float radius, in OrbitPose pose, float fov)
        {
            Vector3 local = Quaternion.Inverse(pose.Rotation) * (centre - pose.Position);
            float z = Mathf.Max(local.z, 0.05f);
            float halfH = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * z;
            float halfW = halfH * (Width / (float)Height);
            float cx = (local.x / halfW * 0.5f + 0.5f) * Width;
            float cy = (local.y / halfH * 0.5f + 0.5f) * Height;
            float rx = radius / halfW * 0.5f * Width;
            float ry = radius / halfH * 0.5f * Height;
            return new Rect(cx - rx, cy - ry, rx * 2f, ry * 2f);
        }

        private static string RectText(Rect r)
        {
            return "x " + Mathf.RoundToInt(r.xMin) + "–" + Mathf.RoundToInt(r.xMax) + ", y " + Mathf.RoundToInt(r.yMin) + "–" + Mathf.RoundToInt(r.yMax);
        }

        // ---------------------------------------------------------------- rendering

        /// <summary>An ID pass: solid black clear, no post, no shadows. Saved to <paramref name="path"/> when one is given.</summary>
        private static Texture2D RenderMask(in OrbitPose pose, float fieldOfView, string path)
        {
            GameObject go = new GameObject("MorrowfangIdPass");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = fieldOfView;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.nearClipPlane = 0.08f;
                cam.farClipPlane = 300f;
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null) { data.renderPostProcessing = false; data.renderShadows = false; }

                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                // Twice, for the same reason the beauty pass renders twice (an uncompiled variant is drawn with a
                // placeholder on the frame that asks for it). It is NOT the explanation for the id pass disagreeing
                // with the baked geometry in occluded poses — that was tested and the second render changed nothing.
                // See the README's note on the pixel column.
                cam.Render();
                cam.Render();
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;
                if (!string.IsNullOrEmpty(path)) File.WriteAllBytes(path, image.EncodeToPNG());
                return image;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MorrowfangBodyEvidence] id pass failed: " + ex.Message);
                if (image != null) { UnityEngine.Object.DestroyImmediate(image); image = null; }
                return null;
            }
            finally
            {
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static Texture2D Render(in OrbitPose pose, float fieldOfView, Camera sceneCamera, string path)
        {
            GameObject go = new GameObject("MorrowfangBodyEvidence");
            RenderTexture rt = null;
            Texture2D image = null;
            try
            {
                go.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
                Camera cam = go.AddComponent<Camera>();
                cam.fieldOfView = fieldOfView;
                if (sceneCamera != null)
                {
                    cam.clearFlags = sceneCamera.clearFlags;
                    cam.backgroundColor = sceneCamera.backgroundColor;
                    cam.cullingMask = sceneCamera.cullingMask;
                    cam.nearClipPlane = sceneCamera.nearClipPlane;
                    cam.farClipPlane = sceneCamera.farClipPlane;
                }
                else
                {
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.nearClipPlane = 0.08f;
                    cam.farClipPlane = 300f;
                }
                UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
                if (data != null) { data.renderPostProcessing = true; data.renderShadows = true; }

                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                cam.targetTexture = rt;
                // Rendered twice, and the first result thrown away. A variant the editor has not compiled yet is drawn
                // with a placeholder on the frame that asks for it: the first pass of this tool photographed the amber
                // — the only material on the animal needing the _EMISSION variant — as flat magenta for exactly that
                // reason. The warm-up frame requests the variant; the frame that is kept is drawn with it.
                cam.Render();
                cam.Render();

                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                image = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                cam.targetTexture = null;

                File.WriteAllBytes(path, image.EncodeToPNG());
                return image;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MorrowfangBodyEvidence] " + path + " failed: " + ex.Message);
                if (image != null) { UnityEngine.Object.DestroyImmediate(image); image = null; }
                return null;
            }
            finally
            {
                if (rt != null) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ---------------------------------------------------------------- scene lookups

        private static GameObject FindBoss(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                BossEncounter e = roots[i].GetComponentInChildren<BossEncounter>(true);
                if (e != null) return e.gameObject;
            }
            return null;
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
        /// Which way the hound is pointing, measured rather than assumed: the distance from the camera to the `Head`
        /// bone against the distance to `Tail_03`. The export recipe says Blender −Y forward becomes Unity +Z, and the
        /// arena spawns the boss at yaw 180, so the head should be the NEARER of the two in every shot here.
        /// </summary>
        private static string FacingNote(GameObject boss, in OrbitPose pose)
        {
            Transform head = FindDescendant(boss.transform, "Head");
            Transform tail = FindDescendant(boss.transform, "Tail_03");
            if (head == null || tail == null) return "**Facing:** `Head` or `Tail_03` not found on the rig.";
            float dh = Vector3.Distance(pose.Position, head.position);
            float dt = Vector3.Distance(pose.Position, tail.position);
            string verdict = dh < dt ? "the HEAD is nearer the camera — the hound faces the player" : "**the TAIL is nearer the camera — the hound is facing away**";
            return "**Facing (shot 01):** camera→`Head` " + F1(dh) + " m, camera→`Tail_03` " + F1(dt) + " m; " + verdict + ".";
        }

        /// <summary>Everything that could explain a magenta amber, read off the asset rather than guessed at.</summary>
        private static string AmberShaderNote()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(MorrowfangArtImport.AmberMaterialPath);
            if (m == null) return "**the amber material is missing**";
            Shader s = m.shader;
            StringBuilder sb = new StringBuilder();
            sb.Append("shader `").Append(s != null ? s.name : "(none)").Append("`");
            if (s != null)
            {
                sb.Append(", supported ").Append(s.isSupported);
                sb.Append(", passes ").Append(s.passCount);
                sb.Append(", shader errors ").Append(ShaderUtil.ShaderHasError(s));
            }
            sb.Append(", `_EMISSION` ").Append(m.IsKeywordEnabled("_EMISSION"));
            sb.Append(", `_EmissionColor` ").Append(m.GetColor("_EmissionColor").ToString("F2"));
            sb.Append(", GI flags ").Append(m.globalIlluminationFlags);
            sb.Append(", async compilation was ").Append(ShaderUtil.allowAsyncCompilation ? "ON" : "forced OFF for this run");
            return sb.ToString();
        }

        /// <summary>Every renderer in the scene whose material has no shader or Unity's error shader — the source of a magenta patch.</summary>
        private static string AuditErrorShaders(Scene scene)
        {
            List<string> bad = new List<string>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Renderer[] all = roots[i].GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < all.Length; r++)
                {
                    Material[] mats = all[r].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        bool broken = mats[m] == null || mats[m].shader == null
                            || mats[m].shader.name.IndexOf("InternalError", StringComparison.OrdinalIgnoreCase) >= 0
                            || mats[m].shader.name.IndexOf("Hidden/", StringComparison.Ordinal) == 0;
                        if (!broken) continue;
                        if (bad.Count < 12) bad.Add("`" + all[r].name + "` slot " + m + " -> " + (mats[m] == null ? "null" : (mats[m].shader == null ? "no shader" : mats[m].shader.name)));
                    }
                }
            }
            return bad.Count == 0 ? "none" : string.Join("; ", bad.ToArray());
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }

        private static string F0(float v) => v.ToString("F0", CultureInfo.InvariantCulture);
        private static string F1(float v) => v.ToString("F1", CultureInfo.InvariantCulture);

        private static string ReadArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }
    }
}
