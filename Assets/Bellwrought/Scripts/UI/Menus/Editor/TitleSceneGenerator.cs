// Bellwrought.Menus.Editor — [ContentGenerator(300)]: Assets/Bellwrought/Scenes/Title.unity (D2, defect D-6).
//
// ScenePaths.Title has pointed at a file that was never generated since B1. GameFlow handled the absence gracefully —
// it warns and enters the Title state without a content scene — but "gracefully" means a camera-less frame, and
// GameFlow.CanPause is false in Title, so a "Quit to Title" button pointed at it was a soft-lock with no way back.
// This generator makes the state real. It is deliberately small: a floor, the Silent Bell in the dark, three lights and
// a camera. The MENU is not here (see TitleMenuScreen) — Bootstrap's screen stack owns it, so the title is usable even
// in a build that does not carry this scene.
//
// It follows HubSceneGenerator's contract exactly: every renderer is on a material authored under Assets/ (§28.2) and
// the scene is refused rather than saved if that is not true; no EventSystem and no input rig (Bootstrap owns both).
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Presentation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Bellwrought.Menus.Editor
{
    using Camera = UnityEngine.Camera;

    public static class TitleSceneGenerator
    {
        public const string Label = "TitleScene";
        public const string MaterialFolder = "Assets/Bellwrought/Prefabs/Title/Materials";
        public const string FloorPath = MaterialFolder + "/m_title_floor.mat";
        public const string StonePath = MaterialFolder + "/m_title_stone.mat";
        public const string BrassPath = MaterialFolder + "/m_title_brass.mat";
        public const string IronPath = MaterialFolder + "/m_title_iron.mat";
        public const string EmberPath = MaterialFolder + "/m_title_ember.mat";

        /// <summary>The bell sits right of centre so the centred wordmark and the button column never cover it.</summary>
        public static readonly Vector3 BellPivot = new Vector3(3.5f, 4.6f, 0f);

        private sealed class Build
        {
            public Material Floor, Stone, Brass, Iron, Ember;
            public readonly List<Renderer> Authored = new List<Renderer>();
            public bool Complete { get { return Floor != null && Stone != null && Brass != null && Iron != null && Ember != null; } }
        }

        [ContentGenerator(300, Name = "TitleScene")]
        public static void Generate(ContentContext ctx)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!scene.IsValid()) { ctx.Error(Label + ": could not create an empty scene"); return; }

            Build b = BuildMaterials(ctx);
            if (!b.Complete)
            {
                ctx.Error(Label + ": the authored title materials could not be created (URP shaders missing?); the scene is not saved");
                return;
            }

            GameObject rootGo = new GameObject(TitleSceneRoot.RootName);
            TitleSceneRoot root = rootGo.AddComponent<TitleSceneRoot>();

            BuildFloor(b);
            BuildBell(b);
            Light ember = BuildLighting(b);
            Camera camera = BuildCamera();

            root.Configure(camera, ember, EmberIntensity);
            rootGo.transform.SetSiblingIndex(0);

            if (!VerifyMaterials(ctx, b)) return;
            Save(ctx, scene, ScenePaths.Title, "Title scene (the Silent Bell in the dark; camera, 3 lights, "
                + b.Authored.Count + " authored renderers; the menu itself lives on Bootstrap's screen stack)");
        }

        // ---------------------------------------------------------------- content

        private const float EmberIntensity = 3.2f;

        private static void BuildFloor(Build b)
        {
            GameObject floor = Primitive(b, null, "Floor", PrimitiveType.Cylinder, new Vector3(0f, -0.06f, 0f),
                new Vector3(60f, 0.06f, 60f), 0f, b.Floor);
            Collider c = floor.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);

            // A low wall behind the bell so the silhouette has something to separate from, instead of black on black.
            GameObject wall = Primitive(b, null, "Backwall", PrimitiveType.Cube, new Vector3(2.2f, 4.4f, 7.5f),
                new Vector3(26f, 8.8f, 0.6f), 0f, b.Stone);
            Collider wc = wall.GetComponent<Collider>();
            if (wc != null) Object.DestroyImmediate(wc);
        }

        private static void BuildBell(Build b)
        {
            GameObject bell = new GameObject("SilentBell");
            bell.transform.position = BellPivot;

            // headstock and yoke: the bell hangs, it does not float
            Primitive(b, bell.transform, "Yoke", PrimitiveType.Cube, new Vector3(0f, 1.55f, 0f), new Vector3(3.4f, 0.32f, 0.5f), 0f, b.Iron);
            Primitive(b, bell.transform, "Post_L", PrimitiveType.Cube, new Vector3(-1.6f, -0.9f, 0f), new Vector3(0.34f, 5.2f, 0.42f), 0f, b.Stone);
            Primitive(b, bell.transform, "Post_R", PrimitiveType.Cube, new Vector3(1.6f, -0.9f, 0f), new Vector3(0.34f, 5.2f, 0.42f), 0f, b.Stone);
            Primitive(b, bell.transform, "Crown", PrimitiveType.Cylinder, new Vector3(0f, 1.25f, 0f), new Vector3(0.36f, 0.28f, 0.36f), 0f, b.Brass);

            // the bell itself: a shoulder sphere over a skirt, which reads as a bell in silhouette at this distance
            Primitive(b, bell.transform, "Shoulder", PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0f), new Vector3(1.9f, 1.5f, 1.9f), 0f, b.Brass);
            Primitive(b, bell.transform, "Skirt", PrimitiveType.Cylinder, new Vector3(0f, -0.28f, 0f), new Vector3(2.25f, 0.62f, 2.25f), 0f, b.Brass);
            Primitive(b, bell.transform, "Lip", PrimitiveType.Cylinder, new Vector3(0f, -0.92f, 0f), new Vector3(2.45f, 0.10f, 2.45f), 0f, b.Iron);
            // no clapper: the bell is the Unrung one

            GameObject[] children = new GameObject[bell.transform.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = bell.transform.GetChild(i).gameObject;
            for (int i = 0; i < children.Length; i++)
            {
                Collider c = children[i].GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }

            // the ember brazier under it — the only warm thing in the frame
            Primitive(b, null, "Brazier", PrimitiveType.Cylinder, new Vector3(BellPivot.x, 0.45f, 1.1f), new Vector3(1.1f, 0.45f, 1.1f), 0f, b.Iron);
            GameObject coals = Primitive(b, null, "Coals", PrimitiveType.Sphere, new Vector3(BellPivot.x, 0.92f, 1.1f), new Vector3(0.85f, 0.32f, 0.85f), 0f, b.Ember);
            Collider coalCollider = coals.GetComponent<Collider>();
            if (coalCollider != null) Object.DestroyImmediate(coalCollider);
        }

        private static Light BuildLighting(Build b)
        {
            GameObject lighting = new GameObject("Lighting");
            Light key = DirectionalLight(lighting.transform, "Key", new Vector3(38f, 214f, 0f), Hex(0x8FA6C8), 0.55f, LightShadows.Soft);
            key.shadowStrength = 0.65f;
            DirectionalLight(lighting.transform, "Rim", new Vector3(14f, 22f, 0f), Hex(0xC9D9F2), 0.75f, LightShadows.None);

            GameObject emberGo = new GameObject("Ember");
            emberGo.transform.SetParent(lighting.transform, false);
            emberGo.transform.position = new Vector3(BellPivot.x, 1.15f, 1.1f);
            Light ember = emberGo.AddComponent<Light>();
            ember.type = LightType.Point;
            ember.color = Hex(0xFF9A46);
            ember.intensity = EmberIntensity;
            ember.range = 14f;
            ember.shadows = LightShadows.None;

            RenderSettings.sun = key;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.14f, 1f);
            RenderSettings.fog = false;
            return ember;
        }

        private static Camera BuildCamera()
        {
            GameObject go = new GameObject("TitleCamera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(-1.2f, 3.1f, -9.4f);
            // Aimed LEFT of the bell on purpose. The title screen's wordmark and its button column are centred (they
            // live on Bootstrap's canvas and cannot know what is behind them), and the first capture put the bell
            // directly behind them: "Enter The Unrung Cloister" was reading over lit brass. Swinging the axis to
            // x = -0.2 puts the bell about 3.7 m right of centre — roughly the right third at this distance — so the
            // rows sit on the dark backwall and the bell is the thing you look at next.
            go.transform.LookAt(new Vector3(-0.2f, 3.9f, 0f), Vector3.up);
            Camera c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.2f;
            c.farClipPlane = 180f;
            c.fieldOfView = 40f;
            c.clearFlags = CameraClearFlags.SolidColor;
            // Near-black, warm. Even with every renderer stripped this reads as a deliberate dark title, not as grey.
            c.backgroundColor = new Color(0.020f, 0.019f, 0.024f, 1f);
            go.AddComponent<AudioListener>();
            return c;
        }

        // ---------------------------------------------------------------- materials

        private static Build BuildMaterials(ContentContext ctx)
        {
            PresentationEditorPaths.EnsureFolder(MaterialFolder);
            Shader lit = PresentationEditorPaths.FindShader(ctx, Label, "Universal Render Pipeline/Lit", "Standard");
            Shader unlit = PresentationEditorPaths.FindShader(ctx, Label, "Universal Render Pipeline/Unlit", "Unlit/Color");
            Build b = new Build();
            b.Floor = Opaque(ctx, FloorPath, lit, new Color(0.055f, 0.052f, 0.050f, 1f), 0.22f, 0f, "title floor (dark band, D-016)");
            b.Stone = Opaque(ctx, StonePath, lit, new Color(0.185f, 0.180f, 0.172f, 1f), 0.10f, 0f, "title backwall and posts");
            b.Brass = Opaque(ctx, BrassPath, lit, new Color(0.74f, 0.58f, 0.31f, 1f), 0.58f, 0.85f, "the Silent Bell");
            b.Iron = Opaque(ctx, IronPath, lit, new Color(0.26f, 0.29f, 0.31f, 1f), 0.30f, 0.70f, "yoke, lip and brazier iron");
            // Unlit HDR rather than Lit + _EMISSION: the emission variant is not compiled in a batch-mode render and
            // comes back magenta (the hub generator hit this and recorded it in HubPalette).
            b.Ember = Unlit(ctx, EmberPath, unlit, new Color(2.4f, 1.0f, 0.36f, 1f), "brazier coals (unlit HDR, over the bloom threshold)");
            return b;
        }

        private static Material Opaque(ContentContext ctx, string path, Shader shader, Color color, float smoothness, float metallic, string what)
        {
            if (shader == null) return null;
            bool created;
            Material m = PresentationEditorPaths.LoadOrCreateMaterial(path, shader, out created);
            if (m == null) return null;
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(m);
            if (created) ctx.Add(path, "authored title material — " + what);
            return m;
        }

        private static Material Unlit(ContentContext ctx, string path, Shader shader, Color color, string what)
        {
            if (shader == null) return null;
            bool created;
            Material m = PresentationEditorPaths.LoadOrCreateMaterial(path, shader, out created);
            if (m == null) return null;
            SetColor(m, color);
            EditorUtility.SetDirty(m);
            if (created) ctx.Add(path, "authored title material — " + what);
            return m;
        }

        private static void SetColor(Material m, Color color)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        }

        // ---------------------------------------------------------------- helpers

        private static GameObject Primitive(Build b, Transform parent, string name, PrimitiveType type,
            Vector3 localPosition, Vector3 localScale, float localYaw, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && material != null) { r.sharedMaterial = material; b.Authored.Add(r); }
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return go;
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

        private static bool VerifyMaterials(ContentContext ctx, Build b)
        {
            int bad = 0;
            for (int i = 0; i < b.Authored.Count; i++)
            {
                Renderer r = b.Authored[i];
                if (r == null) continue;
                Material m = r.sharedMaterial;
                string path = m != null ? AssetDatabase.GetAssetPath(m) : "";
                if (m == null || !path.StartsWith("Assets/"))
                {
                    bad++;
                    ctx.Error(Label + ": '" + r.name + "' uses " + (m == null ? "no material" : "a default material (" + path + ")"));
                }
            }
            if (bad > 0) ctx.Error(Label + ": " + bad + " renderer(s) on a package/built-in material; the scene is not saved");
            return bad == 0;
        }

        private static bool Save(ContentContext ctx, Scene scene, string assetPath, string what)
        {
            PresentationEditorPaths.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            string fullPath = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            bool existed = File.Exists(fullPath);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error(Label + ": EditorSceneManager.SaveScene returned false for " + assetPath);
                return false;
            }
            if (!File.Exists(fullPath))
            {
                ctx.Error(Label + ": scene saved but " + fullPath + " does not exist");
                return false;
            }
            ctx.Add(assetPath, (existed ? "regenerated" : "created") + " " + what);
            return true;
        }
    }
}
