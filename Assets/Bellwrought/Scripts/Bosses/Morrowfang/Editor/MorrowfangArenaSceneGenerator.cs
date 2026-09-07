// Bellwrought.Bosses.Morrowfang.Editor — the Courtyard of the First Toll as code (D-017), order 310.
//
// §16.3 authors the arena and §11.7 says an arena is a readable diagram, so this generator builds exactly the diagram and
// nothing decorative: a 25 m circular stone court, a low BROKEN cloister wall (the gaps are the point — the perimeter has
// to read as a boundary without reading as a cage), one silent bell arch at visual north, cracked inlay rings at 3, 6 and
// 9 m as the player's distance reference, shallow non-hazardous wax channels at the edge, and the entrance at south.
// Nothing tall stands inside the combat floor (§16.3), and nothing here has collision that is not doing a job.
//
// WHAT THIS SCENE DOES NOT CONTAIN, and why: the player, the HUD, the input rig, the audio and VFX services and the
// simulation driver. Bootstrap owns the driver and the flow; the hub agent owns the run. This scene exposes
// MorrowfangArenaRoot.Bind/SetPlayer/SetCamera/RegisterWithSave as the entire handshake, which is documented in
// Docs/WaveC/C2_morrowfang_report.md. Building a second copy of the run here would fork scene flow.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Camera;
using Bellwrought.Core;
using Bellwrought.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangArenaSceneGenerator
    {
        public const string StoneMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_stone.mat";
        public const string WallMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_wall.mat";
        public const string InlayMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_inlay.mat";
        public const string ArchMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_arch.mat";
        public const string BellMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_bell.mat";
        public const string WaxMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_wax.mat";

        /// <summary>A5 §1.5 / LabSceneBuilder precedent: authored albedo predicts a lit read, and the floor is the darkest surface.</summary>
        private static readonly Color StoneBase = MorrowfangEditorPaths.Hex(0x4C, 0x49, 0x44);   // Y ≈ 0.076
        private static readonly Color WallBase = MorrowfangEditorPaths.Hex(0x6B, 0x66, 0x5E);    // Y ≈ 0.146
        private static readonly Color InlayBase = MorrowfangEditorPaths.Hex(0x8A, 0x6F, 0x3E);   // old brass inlay, dimmer than the collar
        private static readonly Color ArchBase = MorrowfangEditorPaths.Hex(0x77, 0x71, 0x67);
        private static readonly Color BellBase = MorrowfangEditorPaths.Hex(0xA8, 0x86, 0x4A);    // the silent bell: brass, unlit
        private static readonly Color WaxBase = MorrowfangEditorPaths.Hex(0xC9, 0xB5, 0x8F);     // A5 wax band Y 0.35-0.50

        public const float WallHeight = 1.05f;          // low: it reads as a boundary, never as a wall you fight against
        public const float WallThickness = 0.55f;
        public const int WallSegments = 28;
        public const float WallGapFraction = 0.22f;     // "broken" cloister: roughly a fifth of the ring is missing
        public const float EdgeInset = 1.6f;
        /// <summary>§16.3 camera target: zoom 15.5-18.5 m. Authored onto the arena's camera modes below.</summary>
        public const float CameraZoomMin = 15.5f;
        public const float CameraZoomMax = 18.5f;

        [ContentGenerator(310, Name = "MorrowfangArenaScene")]
        public static void Generate(ContentContext ctx)
        {
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangIds.PrefabPath);
            if (bossPrefab == null)
            {
                ctx.Error("MorrowfangArenaScene: boss prefab missing at " + MorrowfangIds.PrefabPath + " (MorrowfangPrefab runs first at order 210)");
                return;
            }
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Art/Arenas");
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.ArenaMaterialFolder);
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Scenes/Bosses");

            Shader lit = MorrowfangEditorPaths.LitShader(ctx, "MorrowfangArenaScene");
            if (lit == null) { ctx.Error("MorrowfangArenaScene: no URP Lit / Standard shader; refusing to build an arena on default materials (§28.2 gate)"); return; }
            Material stone = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, StoneMaterialPath, StoneBase, 0f, 0.18f, Color.black, false);
            Material wall = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, WallMaterialPath, WallBase, 0f, 0.22f, Color.black, false);
            Material inlay = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, InlayMaterialPath, InlayBase, 0.60f, 0.42f, Color.black, false);
            Material arch = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, ArchMaterialPath, ArchBase, 0f, 0.24f, Color.black, false);
            Material bell = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, BellMaterialPath, BellBase, 0.80f, 0.50f, Color.black, false);
            Material wax = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, WaxMaterialPath, WaxBase, 0f, 0.45f, Color.black, false);
            if (stone == null || wall == null || inlay == null || arch == null || bell == null || wax == null)
            {
                ctx.Error("MorrowfangArenaScene: authored arena materials could not be created");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!scene.IsValid()) { ctx.Error("MorrowfangArenaScene: could not create a scene"); return; }

            GameObject arenaRootGo = new GameObject("MorrowfangArena");
            MorrowfangArenaRoot arenaRoot = arenaRootGo.AddComponent<MorrowfangArenaRoot>();
            MorrowfangAnchors anchors = arenaRootGo.AddComponent<MorrowfangAnchors>();

            GameObject geometry = new GameObject("Courtyard");
            BuildFloor(geometry.transform, stone, inlay, ctx);
            BuildPerimeter(geometry.transform, wall, wax, ctx);
            BuildBellArch(geometry.transform, arch, bell);
            BuildLighting(ctx);

            GameObject anchorRoot = new GameObject("Anchors");
            Transform entrance = Anchor(anchorRoot.transform, MorrowfangIds.AnchorEntranceSouth, new Vector3(0f, 0f, -(MorrowfangTuning.ArenaRadius - EdgeInset)));
            Transform archAnchor = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBellArchNorth, new Vector3(0f, 0f, MorrowfangTuning.ArenaRadius - EdgeInset));
            Transform intro = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBossIntro, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[2]));
            Transform practiceBoss = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBossPractice, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[0]));
            Transform practicePlayer = Anchor(anchorRoot.transform, MorrowfangIds.AnchorPlayerPractice, new Vector3(0f, 0f, -1.4f));
            Transform death = Anchor(anchorRoot.transform, MorrowfangIds.AnchorDeathStaging, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[1]));
            anchors.AuthorSerializedReferences(Vector3.zero, MorrowfangTuning.ArenaRadius, EdgeInset, entrance, archAnchor, intro, practiceBoss, practicePlayer, death);

            // The boss faces the entrance from its intro staging point (§11.7 "boss intro staging point").
            GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            if (boss == null) { ctx.Error("MorrowfangArenaScene: could not instantiate " + MorrowfangIds.PrefabPath); return; }
            boss.name = "Morrowfang";
            boss.transform.position = intro.position;
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            arenaRoot.AuthorSerializedReferences(boss.GetComponent<BossEncounter>(), boss.GetComponent<MorrowfangDriver>(), anchors);

            int cameraNote = BuildCamera(ctx);

            int badMaterials = 0;
            int renderers = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                int r;
                badMaterials += MorrowfangEditorPaths.ReportDefaultMaterials(ctx, roots[i], "MorrowfangArenaScene", out r);
                renderers += r;
            }
            if (badMaterials > 0) return;

            if (!Save(ctx, scene, MorrowfangIds.ScenePath,
                "Courtyard of the First Toll (" + (MorrowfangTuning.ArenaRadius * 2f) + " m court, " + WallSegments + "-segment broken cloister, bell arch at north, inlay rings at 3/6/9 m, "
                + renderers + " renderers on 6 authored materials, " + cameraNote + " camera profile(s) set to " + CameraZoomMin + "-" + CameraZoomMax + " m)"))
            {
                return;
            }
        }

        // ---------------------------------------------------------------- floor

        private static void BuildFloor(Transform parent, Material stone, Material inlay, ContentContext ctx)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor_Stone";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(parent, false);
            floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(MorrowfangTuning.ArenaRadius * 2f, 0.05f, MorrowfangTuning.ArenaRadius * 2f);
            floor.GetComponent<Renderer>().sharedMaterial = stone;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

            // A flat collider so movement and the camera have a floor; hit truth never touches PhysX (D-006).
            GameObject plane = new GameObject("Floor_Collision");
            plane.transform.SetParent(parent, false);
            BoxCollider box = plane.AddComponent<BoxCollider>();
            box.size = new Vector3(MorrowfangTuning.ArenaRadius * 2.4f, 0.2f, MorrowfangTuning.ArenaRadius * 2.4f);
            box.center = new Vector3(0f, -0.1f, 0f);
            SetLayer(plane, LayerNames.ArenaSolid, ctx);

            // §16.3: cracked inlay rings give the player a distance reference. They are geometry, never a cue.
            GameObject rings = new GameObject("FloorInlayRings");
            rings.transform.SetParent(parent, false);
            for (int i = 0; i < MorrowfangTuning.FloorInlayRingRadii.Length; i++)
            {
                float r = MorrowfangTuning.FloorInlayRingRadii[i];
                int segments = 36 + i * 12;
                // "cracked": every seventh segment is missing, so the ring reads as old stone rather than a drawn circle
                for (int s = 0; s < segments; s++)
                {
                    if (s % 7 == 3) continue;
                    float a = s * Mathf.PI * 2f / segments;
                    float arcLength = (Mathf.PI * 2f * r) / segments * 0.92f;
                    MorrowfangEditorPaths.AddPrimitive(rings.transform, "Inlay_" + r + "m_" + s, PrimitiveType.Cube,
                        new Vector3(Mathf.Sin(a) * r, 0.005f, Mathf.Cos(a) * r),
                        new Vector3(0.16f, 0.02f, arcLength),
                        Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), inlay);
                }
            }
            GameObjectUtility.SetStaticEditorFlags(rings, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        // ---------------------------------------------------------------- perimeter

        private static void BuildPerimeter(Transform parent, Material wall, Material wax, ContentContext ctx)
        {
            GameObject perimeter = new GameObject("Perimeter");
            perimeter.transform.SetParent(parent, false);

            float radius = MorrowfangTuning.ArenaRadius + WallThickness * 0.5f;
            for (int i = 0; i < WallSegments; i++)
            {
                // §16.3 "low BROKEN cloister wall": deterministic gaps, plus the south entrance.
                bool south = i == 0 || i == WallSegments - 1;
                bool gap = south || (i * 7 % 23) < WallSegments * WallGapFraction * 0.5f;
                if (gap) continue;
                float a = i * Mathf.PI * 2f / WallSegments;
                float segmentArc = (Mathf.PI * 2f * radius) / WallSegments * 0.94f;
                float height = WallHeight * (0.72f + 0.28f * Mathf.Abs(Mathf.Sin(i * 2.399f)));   // broken tops, never a even parapet
                GameObject w = MorrowfangEditorPaths.AddPrimitive(perimeter.transform, "Cloister_" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Sin(a) * radius, height * 0.5f, Mathf.Cos(a) * radius),
                    new Vector3(WallThickness, height, segmentArc),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), wall);
                BoxCollider col = w.AddComponent<BoxCollider>();
                col.size = Vector3.one;
                SetLayer(w, LayerNames.ArenaSolid, ctx);
                GameObjectUtility.SetStaticEditorFlags(w, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            // An unbroken invisible barrier at the arena radius so a wall stagger and a dodge into the wall behave the
            // same everywhere, including in the gaps the player can see through (§15.10 arena-edge matrix).
            GameObject barrier = new GameObject("ArenaBarrier");
            barrier.transform.SetParent(perimeter.transform, false);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24;
                GameObject b = new GameObject("Barrier_" + i);
                b.transform.SetParent(barrier.transform, false);
                b.transform.localPosition = new Vector3(Mathf.Sin(a) * (MorrowfangTuning.ArenaRadius + 0.3f), 1.2f, Mathf.Cos(a) * (MorrowfangTuning.ArenaRadius + 0.3f));
                b.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                BoxCollider col = b.AddComponent<BoxCollider>();
                col.size = new Vector3(0.6f, 2.4f, (Mathf.PI * 2f * MorrowfangTuning.ArenaRadius) / 24 * 1.08f);
                SetLayer(b, LayerNames.ArenaSolid, ctx);
            }

            // §16.3: shallow wax channels around the edge, nonhazardous. They sit BELOW the floor plane so nothing snags.
            GameObject channels = new GameObject("WaxChannels");
            channels.transform.SetParent(parent, false);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48;
                float r = MorrowfangTuning.ArenaRadius - 0.55f;
                MorrowfangEditorPaths.AddPrimitive(channels.transform, "WaxChannel_" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Sin(a) * r, -0.015f, Mathf.Cos(a) * r),
                    new Vector3(0.7f, 0.03f, (Mathf.PI * 2f * r) / 48 * 0.9f),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), wax);
            }
            GameObjectUtility.SetStaticEditorFlags(channels, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// §16.3: one silent bell arch at visual north. §16.6 cracks it at the phase transition and the chain stays fixed
        /// in it, so the arch is authored with a named crack child that presentation can reveal; nothing here animates.
        /// </summary>
        private static void BuildBellArch(Transform parent, Material arch, Material bell)
        {
            GameObject go = new GameObject("BellArch_North");
            go.transform.SetParent(parent, false);
            float z = MorrowfangTuning.ArenaRadius + 0.9f;
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Post_L", PrimitiveType.Cube, new Vector3(-1.6f, 2.3f, z), new Vector3(0.55f, 4.6f, 0.55f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Post_R", PrimitiveType.Cube, new Vector3(1.6f, 2.3f, z), new Vector3(0.55f, 4.6f, 0.55f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Lintel", PrimitiveType.Cube, new Vector3(0f, 4.75f, z), new Vector3(4.0f, 0.60f, 0.62f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Silent", PrimitiveType.Capsule, new Vector3(0f, 3.55f, z), new Vector3(1.35f, 0.85f, 1.35f), Quaternion.identity, bell);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Yoke", PrimitiveType.Cube, new Vector3(0f, 4.35f, z), new Vector3(0.30f, 0.36f, 0.30f), Quaternion.identity, arch);
            // Revealed by presentation at the phase transition (§16.6 "the bell-collar strikes the silent hanging bell; both crack").
            GameObject crack = MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Crack_Phase2", PrimitiveType.Cube, new Vector3(0.34f, 3.55f, z - 0.62f), new Vector3(0.09f, 0.90f, 0.10f), Quaternion.Euler(0f, 0f, -12f), bell);
            crack.SetActive(false);
            MorrowfangEditorPaths.Empty(go.transform, "ChainAnchor_Phase2", new Vector3(0f, 2.95f, z - 0.5f));
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }

        private static void BuildLighting(ContentContext ctx)
        {
            GameObject keyGo = new GameObject("KeyLight");
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = MorrowfangEditorPaths.Hex(0xFF, 0xE4, 0xBC);   // low sun through a cloister
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.62f;
            keyGo.transform.rotation = Quaternion.Euler(46f, 205f, 0f);

            GameObject fillGo = new GameObject("FillLight_Phase2");
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = MorrowfangEditorPaths.Hex(0xC8, 0x8E, 0x3A);   // §16.6: amber spills through the collar fracture
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            fillGo.SetActive(false);                                   // enabled by presentation at the phase transition
            ctx.Add(MorrowfangIds.ScenePath, "lighting: one key (soft shadows) + a disabled amber Phase Two fill (§16.6 'changes lighting')");
        }

        // ---------------------------------------------------------------- camera

        /// <summary>
        /// §16.3's camera profile, applied to the existing camera mode system: zoom 15.5-18.5 m in every combat mode.
        /// The chest/shoulder target and the retained lock through cross-screen passes come from the boss side, which
        /// already publishes LockPoint at chestHeight (BossEncounter) — this only narrows the zoom band to the spec's.
        /// Returns how many profiles were changed, for the content report.
        /// </summary>
        private static int BuildCamera(ContentContext ctx)
        {
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigRoot.PrefabPath);
            if (rigPrefab == null)
            {
                ctx.Warn("MorrowfangArenaScene: camera rig prefab missing at " + CameraRigRoot.PrefabPath + " (CameraRigGenerator runs at order 200); the arena ships without a camera");
                return 0;
            }
            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            if (rig == null) { ctx.Warn("MorrowfangArenaScene: could not instantiate the camera rig"); return 0; }
            rig.transform.position = Vector3.zero;

            CameraRigRoot root = rig.GetComponent<CameraRigRoot>();
            CameraModeService modes = root != null ? root.Modes : rig.GetComponentInChildren<CameraModeService>(true);
            if (modes == null) { ctx.Warn("MorrowfangArenaScene: the camera rig has no CameraModeService; zoom band not applied"); return 0; }

            CameraMode[] combat = { CameraMode.FreeCombat, CameraMode.SoftLockCombat, CameraMode.HardLockCombat, CameraMode.ArenaIntro };
            int changed = 0;
            List<string> notes = new List<string>(combat.Length);
            for (int i = 0; i < combat.Length; i++)
            {
                CameraModeProfile p = modes.ProfileFor(combat[i]);
                if (p == null) continue;
                if (Mathf.Approximately(p.zoomMin, CameraZoomMin) && Mathf.Approximately(p.zoomMax, CameraZoomMax)) continue;
                p.zoomMin = CameraZoomMin;
                p.zoomMax = CameraZoomMax;
                if (p.distance < CameraZoomMin) p.distance = CameraZoomMin;
                if (p.distance > CameraZoomMax) p.distance = CameraZoomMax;
                string problem;
                if (!p.IsWithinSpec(out problem)) { ctx.Warn("MorrowfangArenaScene: camera profile " + combat[i] + " rejected: " + problem); continue; }
                changed++;
                notes.Add(combat[i].ToString());
            }
            EditorUtility.SetDirty(modes);
            if (changed > 0) ctx.Add(MorrowfangIds.ScenePath, "camera: zoom band " + CameraZoomMin + "-" + CameraZoomMax + " m (§16.3) applied to " + string.Join(", ", notes));
            return changed;
        }

        // ---------------------------------------------------------------- helpers

        private static Transform Anchor(Transform parent, string id, Vector3 position)
        {
            GameObject go = new GameObject("anchor_" + id.Replace('.', '_'));
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        private static void SetLayer(GameObject go, string layerName, ContentContext ctx)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                ctx.Warn("MorrowfangArenaScene: layer '" + layerName + "' is not defined in ProjectSettings; '" + go.name + "' stays on Default");
                return;
            }
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i).gameObject, layerName, ctx);
        }

        private static bool Save(ContentContext ctx, Scene scene, string assetPath, string what)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error("MorrowfangArenaScene: SaveScene returned false for " + assetPath);
                return false;
            }
            string full = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                ctx.Error("MorrowfangArenaScene: scene saved but " + full + " does not exist");
                return false;
            }
            ctx.Add(assetPath, what);
            return true;
        }
    }
}
