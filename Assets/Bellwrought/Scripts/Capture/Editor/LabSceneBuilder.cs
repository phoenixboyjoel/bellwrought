// Bellwrought.Capture.Editor — the shared Combat Lab layout both QA scenes are generated from (D-017; spec §26.3; A5 §1.7,
// §3.3; D-016). A flat 28 m arena disc with 2 m reference rings and 30° radials, a low perimeter (ArenaLow) and four solid
// pillars (ArenaSolid), the D-016 lighting rig (warm key / cool fill / cool rim, flat ambient, Neutral tonemapping, bloom
// threshold ≥ 1.2), the prefabs the other agents generate (player, Practice Effigy, InputRig, CameraRig, HUD) instantiated by
// path with warn-not-fail, the presentation stack (context, audio router + binder, VFX pools + binder), the capture stack
// (ScenarioRunner, FrameDumper, review cameras, hit-shape overlay, perf/memory recorders) and the LabSceneRoot that binds
// everything to the Bootstrap SimulationDriver at runtime. Assets the builder creates live under Art/VFX/Lab (B6-owned).
using System.IO;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Input;
using Bellwrought.Player;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Capture.Editor
{
    using Camera = UnityEngine.Camera;
    using CameraRigRoot = Bellwrought.Camera.CameraRigRoot;

    /// <summary>Everything a scene generator may still want to wire after the shared lab layout exists.</summary>
    public sealed class LabBuild
    {
        public LabSceneRoot Root;
        public PresentationContext Context;
        public CombatWorld World;
        public CombatRulesDefinition Rules;
        public PlayerController Player;
        public PracticeEffigy Effigy;
        public InputRig InputRig;
        public CameraRigRoot CameraRig;
        public Camera MainCamera;
        public HudView Hud;
        public AccessibilityService Accessibility;
        public AudioRouter AudioRouter;
        public CombatAudioBinder AudioBinder;
        public VfxPoolService VfxPools;
        public CombatVfxBinder VfxBinder;
        public ScenarioRunner Runner;
        public FrameDumper Dumper;
        public CaptureCameraSet CameraSet;
        public CaptureHitShapeOverlay Overlay;
        public RenderSocketProbe RenderProbe;
        public PerfRecorder Perf;
        public MemoryRecorder Memory;
        public GameObject CaptureObject;
        public GameObject PresentationObject;
        public int MissingPrefabs;
    }

    public static class LabSceneBuilder
    {
        public const string LabAssetFolder = "Assets/Bellwrought/Art/VFX/Lab";
        public const string FloorMaterialPath = LabAssetFolder + "/lab_floor.mat";
        public const string RingMaterialPath = LabAssetFolder + "/lab_ring.mat";
        public const string WallMaterialPath = LabAssetFolder + "/lab_wall.mat";
        public const string PillarMaterialPath = LabAssetFolder + "/lab_pillar.mat";

        // ---- fix wave 2 (critic defect 9). The floor albedo was already "Y = 0.10", but the critics measured the LIT
        // floor at Y 0.028-0.036 (0.010 in pillar shadow) — the black-floor trap A5 §1.2 exists to avoid, and the reason
        // the player's dark boots and armour disappeared into it. Albedo is not lit value: with the previous rig the lit
        // floor came out at roughly a third of albedo, so reaching the ~0.10 sRGB the spec asks for needs both a lighter
        // floor and more ambient. These are the authored values; the capture is what confirms the resulting lit value.
        public const float FloorAlbedo = 0.30f;        // predicted lit ≈ 0.10 at the rig below (was 0.10 → measured 0.03)
        public const float RingAlbedo = 0.42f;         // ≥ 1.4:1 against the floor, still never a cue (A5 §3.3)
        public const float WallAlbedo = 0.46f;
        public const float PillarAlbedo = 0.38f;       // reads as a separate mass from the wall behind it
        /// <summary>Shadow strength on the key light. 1.0 gave the "hard-edged black pillar-shadow polygons".</summary>
        public const float KeyShadowStrength = 0.55f;
        public const string VolumeProfilePath = LabAssetFolder + "/LabVolumeProfile.asset";
        public const string PlayerPrefabPath = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab";
        public const string EffigyPrefabPath = "Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab";
        public const string RulesPath = "Assets/Bellwrought/Data/Weapons/rules/CombatRules.asset";
        public const float ArenaRadius = 14f;           // 28 m circle, the Cloister figure (A5 §3.1)
        public const float BloomThreshold = 1.2f;       // D-016
        public static readonly Vector3 PlayerStart = Vector3.zero;
        public static readonly Vector3 EffigyStart = new Vector3(0f, 0f, 1.7f);   // north of the player: Vigil (1.35 m) and Glaive (2.25 m) both reach the body
        public static readonly Vector3 LookTarget = new Vector3(0f, 1.0f, 0.85f); // between the two actors, chest height

        public static Scene NewScene()
        {
            return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        public static LabBuild Build(ContentContext ctx, Scene scene, string label)
        {
            LabBuild b = new LabBuild();
            PresentationEditorPaths.EnsureFolder(LabAssetFolder);
            BuildArena(ctx, label);
            BuildLighting(ctx, label);

            b.Rules = AssetDatabase.LoadAssetAtPath<CombatRulesDefinition>(RulesPath);
            if (b.Rules == null) ctx.Warn(label + ": " + RulesPath + " missing (WeaponData generator has not run); CombatWorld stays without rules until it exists");

            // ---- prefabs by path (warn, never fail)
            GameObject playerGo = InstantiatePrefab(ctx, scene, label, PlayerPrefabPath, "player", PlayerStart, 0f, ref b.MissingPrefabs);
            b.Player = playerGo != null ? playerGo.GetComponent<PlayerController>() : null;
            if (playerGo != null && b.Player == null) ctx.Warn(label + ": player prefab has no PlayerController on its root");
            GameObject effigyGo = InstantiatePrefab(ctx, scene, label, EffigyPrefabPath, "effigy", EffigyStart, 180f, ref b.MissingPrefabs);
            b.Effigy = effigyGo != null ? effigyGo.GetComponent<PracticeEffigy>() : null;
            Transform lockPoint = effigyGo != null ? effigyGo.transform.Find("LockOn") : null;
            if (effigyGo != null && lockPoint == null) { ctx.Warn(label + ": effigy prefab has no LockOn child; the effigy root is used as the lock point"); lockPoint = effigyGo.transform; }
            GameObject inputGo = InstantiatePrefab(ctx, scene, label, InputRig.PrefabPath, "input rig", Vector3.zero, 0f, ref b.MissingPrefabs);
            b.InputRig = inputGo != null ? inputGo.GetComponent<InputRig>() : null;
            GameObject cameraGo = InstantiatePrefab(ctx, scene, label, CameraRigRoot.PrefabPath, "camera rig", Vector3.zero, 0f, ref b.MissingPrefabs);
            b.CameraRig = cameraGo != null ? cameraGo.GetComponent<CameraRigRoot>() : null;
            b.MainCamera = b.CameraRig != null ? b.CameraRig.OutputCamera : null;
            if (b.MainCamera == null)
            {
                b.MainCamera = FallbackCamera(ctx, label);
            }
            UniversalAdditionalCameraData mainData = b.MainCamera.GetUniversalAdditionalCameraData();
            if (mainData != null) mainData.renderPostProcessing = true;

            // ---- combat kernel host
            GameObject combat = new GameObject("Combat");
            b.World = combat.AddComponent<CombatWorld>();
            if (b.Rules != null) SetObjectReference(b.World, "rules", b.Rules);

            // ---- presentation stack
            b.PresentationObject = new GameObject("Presentation");
            b.Context = b.PresentationObject.AddComponent<PresentationContext>();
            b.Context.Configure(null, null, b.Effigy, null, null, b.MainCamera, "Practice Effigy");
            b.AudioRouter = b.PresentationObject.AddComponent<AudioRouter>();
            AudioCueLibrary audioLib = AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath);
            if (audioLib != null) b.AudioRouter.SetLibrary(audioLib);
            else ctx.Warn(label + ": " + PresentationEditorPaths.AudioLibraryPath + " missing (AudioCueLibrary generator); the scene is silent");
            if (b.MainCamera != null) b.AudioRouter.SetListener(b.MainCamera.transform);
            b.AudioBinder = b.PresentationObject.AddComponent<CombatAudioBinder>();
            b.AudioBinder.Bind(b.Context, b.AudioRouter);

            GameObject hudGo = InstantiatePrefab(ctx, scene, label, PresentationEditorPaths.HudPrefabPath, "HUD", Vector3.zero, 0f, ref b.MissingPrefabs);
            if (hudGo != null)
            {
                b.Hud = hudGo.GetComponent<HudView>();
                b.Accessibility = hudGo.GetComponent<AccessibilityService>();
                if (b.Hud != null) b.Hud.SetContext(b.Context);
                CaptionLine caption = hudGo.GetComponent<CaptionLine>();
                if (caption != null) caption.SetContext(b.Context);
                PromptGlyphSlot prompt = hudGo.GetComponent<PromptGlyphSlot>();
                if (prompt != null) prompt.SetContext(b.Context);
            }
            if (b.Accessibility == null) b.Accessibility = b.PresentationObject.AddComponent<AccessibilityService>();
            b.VfxPools = b.PresentationObject.AddComponent<VfxPoolService>();
            VfxLibrary vfxLib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(PresentationEditorPaths.VfxLibraryPath);
            if (vfxLib == null) ctx.Warn(label + ": " + PresentationEditorPaths.VfxLibraryPath + " missing (VfxPrefabs generator); no effects spawn");
            b.VfxPools.Bind(vfxLib, b.Accessibility);
            b.VfxBinder = b.PresentationObject.AddComponent<CombatVfxBinder>();
            b.VfxBinder.Bind(b.Context, b.VfxPools);

            // ---- capture stack (ScenarioRunner + frames + review cameras + overlay + recorders)
            b.CaptureObject = new GameObject("Capture");
            b.Runner = b.CaptureObject.AddComponent<ScenarioRunner>();
            b.Dumper = b.CaptureObject.AddComponent<FrameDumper>();
            b.CameraSet = b.CaptureObject.AddComponent<CaptureCameraSet>();
            b.Overlay = b.CaptureObject.AddComponent<CaptureHitShapeOverlay>();
            // Measures the RENDERED weapon against the target hurtboxes so visibleContact is a measurement rather
            // than an echo of the simulation (critic cycle 1, defect 3). Without it the analyzer refuses to PASS.
            b.RenderProbe = b.CaptureObject.AddComponent<RenderSocketProbe>();
            b.Perf = b.CaptureObject.AddComponent<PerfRecorder>();
            b.Memory = b.CaptureObject.AddComponent<MemoryRecorder>();
            b.Overlay.Bind(b.Context);
            b.CameraSet.SetEntries(BuildReviewCameras(b.CaptureObject.transform));
            b.Runner.Bind(b.Context, b.Dumper, b.CameraSet, b.Overlay, b.Perf, b.Memory, b.AudioBinder, b.VfxPools);
            b.Runner.BindActors(b.Player, b.Effigy);

            // ---- scene root (first sibling so it reads first in the hierarchy; execution order does the real sequencing)
            GameObject rootGo = new GameObject("LabRoot");
            b.Root = rootGo.AddComponent<LabSceneRoot>();
            b.Root.Configure(b.Context, b.World, b.Rules, b.Player, playerGo != null ? playerGo.transform : null, b.Effigy, lockPoint, b.InputRig, b.CameraRig, b.AudioRouter, b.Runner, 0f,
                b.RenderProbe);
            rootGo.transform.SetSiblingIndex(0);
            return b;
        }

        /// <summary>Saves the scene, verifies the file exists, records the item. Returns false on failure (ctx.Error already raised).</summary>
        public static bool Save(ContentContext ctx, Scene scene, string assetPath, string what)
        {
            PresentationEditorPaths.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            string fullPath = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            bool existed = File.Exists(fullPath);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error(what + ": EditorSceneManager.SaveScene returned false for " + assetPath);
                return false;
            }
            if (!File.Exists(fullPath))
            {
                ctx.Error(what + ": scene saved but " + fullPath + " does not exist");
                return false;
            }
            ctx.Add(assetPath, (existed ? "regenerated" : "created") + " " + what);
            return true;
        }

        // ---------------------------------------------------------------- arena

        private static void BuildArena(ContentContext ctx, string label)
        {
            GameObject arena = new GameObject("Arena");
            // Authored, never a package default: every renderer this builder creates gets one of these four.
            Material floorMat = LabMaterial(ctx, FloorMaterialPath, Warm(FloorAlbedo, 0.04f), false, 0.18f);
            Material ringMat = LabMaterial(ctx, RingMaterialPath, Warm(RingAlbedo, 0.03f), true, 0f);
            Material wallMat = LabMaterial(ctx, WallMaterialPath, Warm(WallAlbedo, 0.05f), false, 0.12f);
            Material pillarMat = LabMaterial(ctx, PillarMaterialPath, Warm(PillarAlbedo, 0.06f), false, 0.22f);
            int solidLayer = LayerMask.NameToLayer(LayerNames.ArenaSolid);
            int lowLayer = LayerMask.NameToLayer(LayerNames.ArenaLow);
            if (solidLayer < 0) ctx.Warn(label + ": layer " + LayerNames.ArenaSolid + " is not defined in TagManager; arena geometry stays on Default (movement/melee wall queries see nothing)");
            if (lowLayer < 0) ctx.Warn(label + ": layer " + LayerNames.ArenaLow + " is not defined in TagManager; the low perimeter stays on Default");

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            floor.transform.SetParent(arena.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(ArenaRadius * 2f, 0.05f, ArenaRadius * 2f);
            Collider capsule = floor.GetComponent<Collider>();
            if (capsule != null) Object.DestroyImmediate(capsule);
            BoxCollider floorBox = floor.AddComponent<BoxCollider>();
            floorBox.center = Vector3.zero;
            floorBox.size = new Vector3(1f, 2f, 1f);
            if (solidLayer >= 0) floor.layer = solidLayer;
            SetMaterial(floor, floorMat);
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

            GameObject marks = new GameObject("FloorMarks");
            marks.transform.SetParent(arena.transform, false);
            for (int r = 1; r <= 12; r++)
            {
                bool major = r % 2 == 0;
                Ring(marks.transform, "Ring_" + r + "m", r, major ? 0.03f : 0.012f, ringMat, major ? 96 : 64);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Line(marks.transform, "Radial_" + (i * 30), dir * 1f + Vector3.up * 0.01f, dir * (ArenaRadius - 0.6f) + Vector3.up * 0.01f, 0.015f, ringMat);
            }

            GameObject walls = new GameObject("Perimeter");
            walls.transform.SetParent(arena.transform, false);
            int segments = 24;
            float wallRadius = ArenaRadius + 0.45f;
            float segLength = 2f * Mathf.PI * wallRadius / segments;
            for (int i = 0; i < segments; i++)
            {
                float deg = i * 360f / segments;
                float a = deg * Mathf.Deg2Rad;
                GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = "WallLow_" + i.ToString("00");
                w.transform.SetParent(walls.transform, false);
                w.transform.localPosition = new Vector3(Mathf.Sin(a) * wallRadius, 0.3f, Mathf.Cos(a) * wallRadius);
                w.transform.localRotation = Quaternion.Euler(0f, deg, 0f);
                w.transform.localScale = new Vector3(segLength * 1.02f, 0.6f, 0.45f);
                if (lowLayer >= 0) w.layer = lowLayer;
                SetMaterial(w, wallMat);
                GameObjectUtility.SetStaticEditorFlags(w, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            for (int i = 0; i < 4; i++)
            {
                float deg = 45f + i * 90f;
                float a = deg * Mathf.Deg2Rad;
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "Pillar_" + Mathf.RoundToInt(deg);
                p.transform.SetParent(walls.transform, false);
                p.transform.localPosition = new Vector3(Mathf.Sin(a) * 9f, 1.5f, Mathf.Cos(a) * 9f);
                p.transform.localScale = new Vector3(1f, 3f, 1f);
                if (solidLayer >= 0) p.layer = solidLayer;
                SetMaterial(p, pillarMat);
                GameObjectUtility.SetStaticEditorFlags(p, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            BuildCameraCollision(ctx, label, arena.transform, wallRadius, segments);
        }

        /// <summary>
        /// Invisible camera-collision proxies (D-024a / E1 §2). Both lab scenes carried ZERO colliders on the
        /// <c>CameraCollision</c> layer — 29 colliders each, all on other layers — so every profile's
        /// <c>collision = true</c> was a no-op here too. That did not matter with a 17 m camera looking down into the
        /// cell; a 4 m orbit backs straight out through the 0.6 m perimeter and photographs the cell from outside,
        /// which would silently change what every contact capture frames.
        /// <para>
        /// The ring is closed and 5.8 m tall against a 0.6 m wall, for the same two reasons as the Courtyard's: a
        /// camera stopped by an invisible wall behind it is not a visible artefact, and the combat camera reaches
        /// 4.94 m at the look-down limit so a proxy the height of the wall is one the camera rides over.
        /// </para>
        /// <para>
        /// The four pillars get proxies too. They are 1 m square at 9 m, which is exactly the geometry a 4 m camera
        /// ends up inside when the player circles the cell.
        /// </para>
        /// </summary>
        private static void BuildCameraCollision(ContentContext ctx, string label, Transform parent, float wallRadius, int segments)
        {
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            if (layer < 0)
            {
                ctx.Warn(label + ": layer " + LayerNames.CameraCollision + " is not defined in TagManager; the lab deoccluder collides with nothing and the camera can leave the cell");
                return;
            }
            const float top = 5.8f;
            const float bottom = -0.6f;
            const float height = top - bottom;
            GameObject group = new GameObject("CameraBlockers");
            group.transform.SetParent(parent, false);
            float segLength = 2f * Mathf.PI * wallRadius / segments;
            for (int i = 0; i < segments; i++)
            {
                float deg = i * 360f / segments;
                float a = deg * Mathf.Deg2Rad;
                LabCameraBlocker(group.transform, layer, "CameraWall_" + i.ToString("00"),
                    new Vector3(Mathf.Sin(a) * wallRadius, bottom + height * 0.5f, Mathf.Cos(a) * wallRadius),
                    new Vector3(segLength * 1.12f, height, 0.9f), deg);
            }
            for (int i = 0; i < 4; i++)
            {
                float deg = 45f + i * 90f;
                float a = deg * Mathf.Deg2Rad;
                LabCameraBlocker(group.transform, layer, "CameraPillar_" + Mathf.RoundToInt(deg),
                    new Vector3(Mathf.Sin(a) * 9f, bottom + height * 0.5f, Mathf.Cos(a) * 9f),
                    new Vector3(1.2f, height, 1.2f), deg);
            }
            ctx.Add("Assets/Bellwrought/Scenes/" + label + ".unity", "camera collision: " + group.transform.childCount + " proxies on " + LayerNames.CameraCollision +
                " (closed ring at " + wallRadius + " m plus four pillars, " + top + " m tall); was zero");
        }

        private static void LabCameraBlocker(Transform parent, int layer, string name, Vector3 localPosition, Vector3 size, float yaw)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            go.layer = layer;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }

        private static void Ring(Transform parent, string name, float radius, float width, Material mat, int segments)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.positionCount = segments;
            Vector3[] pts = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, 0.01f, Mathf.Sin(a) * radius);
            }
            lr.SetPositions(pts);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
        }

        private static void Line(Transform parent, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.widthMultiplier = width;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
        }

        /// <summary>A neutral stone value warmed slightly, so the arena is one family rather than four greys.</summary>
        private static Color Warm(float value, float warmth)
        {
            return new Color(value + warmth * 0.6f, value, value - warmth * 0.6f, 1f);
        }

        private static Material LabMaterial(ContentContext ctx, string path, Color color, bool unlit, float smoothness)
        {
            Shader shader = unlit
                ? PresentationEditorPaths.FindShader(ctx, "Lab", "Universal Render Pipeline/Unlit", "Unlit/Color")
                : PresentationEditorPaths.FindShader(ctx, "Lab", "Universal Render Pipeline/Lit", "Standard");
            bool created;
            Material m = PresentationEditorPaths.LoadOrCreateMaterial(path, shader, out created);
            if (m == null) return null;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            EditorUtility.SetDirty(m);
            if (created) ctx.Add(path, "lab material (authored; no package default reaches this scene)");
            return m;
        }

        private static void SetMaterial(GameObject go, Material m)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
        }

        // ---------------------------------------------------------------- lighting (A5 §1.7 Courtyard row as the neutral lab rig; D-016 post limits)

        private static void BuildLighting(ContentContext ctx, string label)
        {
            GameObject lighting = new GameObject("Lighting");
            // Softer key shadows (the pillars threw hard-edged black polygons across the floor in every frame) and more
            // fill + ambient, so the shadowed floor no longer measures 0.010 and dark masses keep a value separation.
            Light key = DirectionalLight(lighting.transform, "Key", new Vector3(42f, 160f, 0f), Hex(0xFFE2B8), 1.25f, LightShadows.Soft);
            key.shadowStrength = KeyShadowStrength;
            DirectionalLight(lighting.transform, "Fill", new Vector3(30f, 45f, 0f), Hex(0x9DB4D6), 0.80f, LightShadows.None);
            DirectionalLight(lighting.transform, "Rim", new Vector3(20f, 340f, 0f), Hex(0xE8F0FF), 0.9f, LightShadows.None);
            RenderSettings.sun = key;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.26f, 0.27f, 0.30f, 1f);
            RenderSettings.skybox = null;
            RenderSettings.fog = false;

            bool created;
            VolumeProfile profile = PresentationEditorPaths.LoadOrCreateAsset<VolumeProfile>(VolumeProfilePath, out created);
            Tonemapping tone;
            if (!profile.TryGet<Tonemapping>(out tone))
            {
                tone = profile.Add<Tonemapping>(true);
                tone.name = "Tonemapping";
                AssetDatabase.AddObjectToAsset(tone, profile);
            }
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;
            Bloom bloom;
            if (!profile.TryGet<Bloom>(out bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
                bloom.threshold.overrideState = true;
                bloom.threshold.value = BloomThreshold;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = 0.25f;
            }
            if (bloom.threshold.value < BloomThreshold)
            {
                ctx.Warn(label + ": " + VolumeProfilePath + " bloom threshold " + bloom.threshold.value + " < " + BloomThreshold + " (D-016); raised");
                bloom.threshold.value = BloomThreshold;
            }
            EditorUtility.SetDirty(profile);
            if (created) ctx.Add(VolumeProfilePath, "lab volume profile (Neutral tonemapping, bloom threshold " + BloomThreshold + ")");

            GameObject post = new GameObject("PostProcess");
            post.transform.SetParent(lighting.transform, false);
            Volume volume = post.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;
        }

        private static Light DirectionalLight(Transform parent, string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows;
            l.shadowStrength = 1f;
            return l;
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        // ---------------------------------------------------------------- cameras (A6 §2.5)

        private static CaptureCameraSet.Entry[] BuildReviewCameras(Transform parent)
        {
            GameObject cams = new GameObject("ReviewCameras");
            cams.transform.SetParent(parent, false);
            Camera side = ReviewCamera(cams.transform, "Cam_side", new Vector3(12f, 1.6f, LookTarget.z), LookTarget, true, 3.5f, 28f);
            Camera front34 = ReviewCamera(cams.transform, "Cam_front34", new Vector3(5.5f, 5.6f, LookTarget.z + 8f), LookTarget, false, 0f, 32f);
            Vector3 hitboxPos = LookTarget + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 17f; // the spec gameplay pose (B3: pitch 52, yaw 45, 17 m, FOV 28)
            Camera hitbox = ReviewCamera(cams.transform, "Cam_hitbox", hitboxPos, LookTarget, false, 0f, 28f);
            Camera root = ReviewCamera(cams.transform, "Cam_root", new Vector3(0f, 22f, LookTarget.z), new Vector3(0f, 0f, LookTarget.z), true, 7f, 28f);
            root.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            return new[]
            {
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Side, camera = side },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Front34, camera = front34 },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Hitbox, camera = hitbox },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Root, camera = root },
            };
        }

        private static Camera ReviewCamera(Transform parent, string name, Vector3 position, Vector3 lookAt, bool orthographic, float orthoSize, float fov)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.LookAt(lookAt, Vector3.up);
            Camera c = go.AddComponent<Camera>();
            c.enabled = false; // FrameDumper enables it with a RenderTexture only while a scenario captures it
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
            c.cullingMask = ~(1 << 5); // no UI layer on review views
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 200f;
            c.depth = -10f;
            c.orthographic = orthographic;
            if (orthographic) c.orthographicSize = orthoSize; else c.fieldOfView = fov;
            UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
            if (data != null) { data.renderPostProcessing = false; data.renderShadows = true; }
            return c;
        }

        private static Camera FallbackCamera(ContentContext ctx, string label)
        {
            ctx.Warn(label + ": no CameraRig prefab (B3 generator has not run); a plain fallback camera at the spec pose keeps the scene visible");
            GameObject go = new GameObject("FallbackCamera");
            go.tag = "MainCamera";
            go.transform.position = LookTarget + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 17f;
            go.transform.LookAt(LookTarget, Vector3.up);
            Camera c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 200f;
            c.fieldOfView = 28f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
            go.AddComponent<AudioListener>();
            return c;
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject InstantiatePrefab(ContentContext ctx, Scene scene, string label, string path, string what, Vector3 position, float yaw, ref int missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                missing++;
                ctx.Warn(label + ": " + what + " prefab missing at " + path + " (its generator has not produced it yet); scene generated without it");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return inst;
        }

        /// <summary>Sets a private [SerializeField] object reference by name (the component has no public setter for edit time).</summary>
        private static void SetObjectReference(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[Content] " + target.GetType().Name + " has no serialized field " + field); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
