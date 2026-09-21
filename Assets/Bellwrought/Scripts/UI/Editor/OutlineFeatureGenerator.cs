// Bellwrought.Presentation.Editor — [ContentGenerator(210)]: adds the D-016 outline pass to the PC renderer.
//
// Critic defect 9: "No outline exists: Assets\Bellwrought\Settings\PC_Renderer.asset has one renderer feature
// (ScreenSpaceAmbientOcclusion); the D-016 full-screen depth/normal edge pass is absent" — and with it,
// "the high-contrast player outline cannot exist yet" even though AccessibilitySettings ships the toggle.
//
// PC_Renderer.asset is outside B6's folders; root grants this one write THROUGH this generator, so the change is
// reviewable as code and re-runnable rather than a hand-edited YAML asset. The generator is idempotent: it adds the
// feature once, keeps the existing instance (and its GUID) on a re-run, and reports what it found.
using System.Collections.Generic;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Bellwrought.Presentation.Editor
{
    public static class OutlineFeatureGenerator
    {
        public const string PcRendererPath = "Assets/Bellwrought/Settings/PC_Renderer.asset";
        public const string MobileRendererPath = "Assets/Bellwrought/Settings/Mobile_Renderer.asset";
        public const string ShaderPath = "Assets/Bellwrought/Art/VFX/Shaders/Outline.shader";

        [ContentGenerator(210, Name = "OutlineRendererFeature")]
        public static void Generate(ContentContext ctx)
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                ctx.Error("OutlineRendererFeature: " + ShaderPath + " not found; the pass cannot be created");
                return;
            }
            // PC only: the outline is a full-screen pass with two extra buffer requests, and the mobile renderer exists
            // for the low-spec profile where D-016 accepts the silhouette read without it.
            Apply(ctx, PcRendererPath, shader);
        }

        private static void Apply(ContentContext ctx, string rendererPath, Shader shader)
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (data == null)
            {
                ctx.Error("OutlineRendererFeature: " + rendererPath + " is not a UniversalRendererData");
                return;
            }
            List<ScriptableRendererFeature> features = data.rendererFeatures;
            OutlineRendererFeature existing = null;
            for (int i = 0; i < features.Count; i++)
            {
                OutlineRendererFeature f = features[i] as OutlineRendererFeature;
                if (f != null) { existing = f; break; }
            }
            bool created = false;
            if (existing == null)
            {
                existing = ScriptableObject.CreateInstance<OutlineRendererFeature>();
                existing.name = OutlineRendererFeature.FeatureName;
                AssetDatabase.AddObjectToAsset(existing, data);
                features.Add(existing);
                created = true;
            }
            existing.OutlineShader = shader;
            // Re-author the numbers on every run. Keeping the instance keeps its GUID (which is why this generator is
            // idempotent) but also keeps whatever was serialised last time, so a value changed in code never reached
            // the asset: fadeDistanceMetres sat at the retired 17 m camera's 26 m long after the field default moved.
            existing.Options.ApplyAuthoredDefaults();
            existing.SetActive(true);
            EditorUtility.SetDirty(existing);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            ctx.Add(rendererPath, (created ? "added" : "updated") + " " + OutlineRendererFeature.FeatureName +
                " (depth+normal edge, " + existing.Options.thicknessPixels + " px @1080p, fade " + existing.Options.fadeDistanceMetres +
                " m); renderer now has " + features.Count + " feature(s)");
        }
    }
}
