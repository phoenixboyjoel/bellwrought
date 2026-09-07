// Bellwrought.Hub.Editor — the authored materials of The Unrung Cloister. Every renderer the hub generator creates gets
// one of these; the generator refuses to save the scene if any renderer ends up on a package or built-in material
// (the PracticeEffigyGenerator precedent, spec §28.2 "no placeholder/default material").
//
// D-016 value bands. The single measured data point this project has is from the Combat Lab: an authored floor albedo
// of Y 0.10 rendered at a LIT Y of 0.028-0.036 under the lab rig (ratio ~0.3), which is why the lab re-authored its
// floor at 0.30 aiming for a lit 0.10. The cloister uses that same relationship and the same band: a DARK floor
// (D-016: floors dark Y <= 0.16 or pale Y >= 0.38, never mid), with pale stone walls, columns and plinths carrying the
// contrast, and brass on the Bell. These are AUTHORED albedos. The lit values are a prediction, not a measurement:
// nothing in this pass captured the hub, and the numbers below are the knobs a capture would tune.
using Bellwrought.Editor;
using Bellwrought.Presentation.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Hub.Editor
{
    /// <summary>The seven authored hub materials, loaded or created once per generator run.</summary>
    public sealed class HubMaterials
    {
        public Material Floor;
        public Material Inlay;
        public Material Stone;
        public Material Plinth;
        public Material Iron;
        public Material Brass;
        public Material Unforged;
        public Material Ember;

        public bool Complete
        {
            get
            {
                return Floor != null && Inlay != null && Stone != null && Plinth != null
                    && Iron != null && Brass != null && Unforged != null && Ember != null;
            }
        }
    }

    public static class HubPalette
    {
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Hub";
        public const string MaterialFolder = PrefabFolder + "/Materials";
        public const string FloorPath = MaterialFolder + "/m_hub_floor.mat";
        public const string InlayPath = MaterialFolder + "/m_hub_inlay.mat";
        public const string StonePath = MaterialFolder + "/m_hub_stone.mat";
        public const string PlinthPath = MaterialFolder + "/m_hub_plinth.mat";
        public const string IronPath = MaterialFolder + "/m_hub_iron.mat";
        public const string BrassPath = MaterialFolder + "/m_hub_brass.mat";
        public const string UnforgedPath = MaterialFolder + "/m_hub_unforged.mat";
        public const string EmberPath = MaterialFolder + "/m_hub_ember.mat";
        public const string VolumeProfilePath = PrefabFolder + "/HubVolumeProfile.asset";

        // ---- authored albedos (linear relative luminance Y of the base colour, the same measure the effigy rows use)
        /// <summary>Dark band (D-016). Predicted lit ~0.10 at the rig below, using the lab's measured albedo→lit ratio.</summary>
        public const float FloorAlbedo = 0.30f;
        /// <summary>Pale inlay lines: >= 1.5:1 against the floor so the cloister reads as laid stone, never a cue.</summary>
        public const float InlayAlbedo = 0.52f;
        /// <summary>Pale cloister stone: walls, columns, architrave. The contrast the dark floor needs.</summary>
        public const float StoneAlbedo = 0.48f;
        /// <summary>Station plinths sit between the floor and the walls so a station is its own mass.</summary>
        public const float PlinthAlbedo = 0.40f;

        // ---- D-016 lighting rig for the hub (the lab rig, warmed and lifted: this is a lit courtyard, not a test cell)
        public const float KeyIntensity = 1.35f;
        public const float KeyShadowStrength = 0.50f;
        public const float FillIntensity = 0.85f;
        public const float RimIntensity = 0.95f;
        public static readonly Color Ambient = new Color(0.28f, 0.29f, 0.33f, 1f);
        public const float BloomThreshold = 1.2f;   // D-016
        public const float BloomIntensity = 0.22f;

        /// <summary>Cold iron for a sealed but forged door leaf (the effigy's iron value: Y 0.170).</summary>
        public static readonly Color IronBase = Hex(0x66, 0x75, 0x7D);
        /// <summary>Brass for the Bell and an open door's inlay (the effigy's brass value: Y 0.328).</summary>
        public static readonly Color BrassBase = Hex(0xBC, 0x95, 0x50);
        /// <summary>Raw unworked stone: the five doorways nobody has forged a door into. Cold, rough, and darker than the wall.</summary>
        public static readonly Color UnforgedBase = Hex(0x45, 0x4A, 0x50);
        /// <summary>HDR ember, above the D-016 bloom threshold so it reads as light rather than a bright surface.</summary>
        public static readonly Color EmberEmission = new Color(2.2f, 0.95f, 0.35f, 1f);
        public static readonly Color EmberBase = Hex(0x3A, 0x1A, 0x12);

        /// <summary>A neutral stone value warmed slightly, so the cloister is one family rather than five greys (lab precedent).</summary>
        public static Color Warm(float value, float warmth)
        {
            return new Color(value + warmth * 0.6f, value, value - warmth * 0.6f, 1f);
        }

        public static Color Hex(int r, int g, int b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        public static void EnsureFolders()
        {
            PresentationEditorPaths.EnsureFolder(PrefabFolder);
            PresentationEditorPaths.EnsureFolder(MaterialFolder);
        }

        /// <summary>Loads or authors all eight hub materials. Any null member means a shader was missing; the caller must refuse to save.</summary>
        public static HubMaterials Build(ContentContext ctx, string label)
        {
            EnsureFolders();
            Shader lit = PresentationEditorPaths.FindShader(ctx, label, "Universal Render Pipeline/Lit", "Standard");
            Shader unlit = PresentationEditorPaths.FindShader(ctx, label, "Universal Render Pipeline/Unlit", "Unlit/Color");
            HubMaterials m = new HubMaterials();
            m.Floor = Opaque(ctx, FloorPath, lit, Warm(FloorAlbedo, 0.04f), 0.16f, 0f, "cloister floor (dark band, D-016)");
            m.Inlay = Unlit(ctx, InlayPath, unlit, Warm(InlayAlbedo, 0.02f), "floor inlay lines");
            m.Stone = Opaque(ctx, StonePath, lit, Warm(StoneAlbedo, 0.05f), 0.10f, 0f, "pale cloister stone (walls, columns, architrave)");
            m.Plinth = Opaque(ctx, PlinthPath, lit, Warm(PlinthAlbedo, 0.06f), 0.20f, 0f, "station plinth stone");
            m.Iron = Opaque(ctx, IronPath, lit, IronBase, 0.30f, 0.70f, "sealed door iron");
            m.Brass = Opaque(ctx, BrassPath, lit, BrassBase, 0.55f, 0.85f, "Bell and open-door brass");
            m.Unforged = Opaque(ctx, UnforgedPath, lit, UnforgedBase, 0.05f, 0f, "raw unworked stone: a doorway with no door forged into it");
            m.Ember = Emissive(ctx, EmberPath, lit, EmberBase, EmberEmission, "ember (HDR, above the bloom threshold)");
            return m;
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
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(m);
            if (created) ctx.Add(path, "authored hub material — " + what);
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
            if (created) ctx.Add(path, "authored hub material — " + what);
            return m;
        }

        private static Material Emissive(ContentContext ctx, string path, Shader shader, Color baseColor, Color emission, string what)
        {
            if (shader == null) return null;
            bool created;
            Material m = PresentationEditorPaths.LoadOrCreateMaterial(path, shader, out created);
            if (m == null) return null;
            SetColor(m, baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            if (created) ctx.Add(path, "authored hub material — " + what);
            return m;
        }

        private static void SetColor(Material m, Color color)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        }
    }
}
