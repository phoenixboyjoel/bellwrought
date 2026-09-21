// Bellwrought.Presentation — D-016's readability pass, as a URP ScriptableRendererFeature (critic defect 9: "No outline
// exists: PC_Renderer.asset has one renderer feature (ScreenSpaceAmbientOcclusion); the D-016 full-screen depth/normal
// edge pass is absent", and its consequence "the high-contrast player outline cannot exist yet" — AccessibilitySettings
// has the toggle and nothing to drive).
//
// What it does: a full-screen pass after opaques that reads the camera depth and normals buffers, runs a Roberts-cross
// edge test on both, and composites a dark line where either crosses its threshold. Depth catches silhouettes against
// the arena (the iron limbs and feet that merged with the floor at 4x zoom); normals catch creases inside a silhouette
// (the mantle reading as a rigid slab) without drawing a line along every polygon.
//
// It is deliberately a separate, thin line rather than a rim light: A5 §1.4 wants the read to survive a dark floor and a
// colour-blind preset, and a value edge does that where a hue rim does not.
//
// WAVE E (E5). Three numbers here were derived from the retired 17 m / FOV 28 camera and are re-derived against D-024a's
// 4 m / FOV 58 pose. The defect that mattered was in the SHADER, not here: its depth test had no surface-slope term and
// so painted the whole grazing floor with `color`, which is why both of E1's rooms photographed with a black floor
// measuring exactly (10, 9, 8) = this struct's (0.04, 0.035, 0.03). See Art/VFX/Shaders/Outline.shader's header for
// the arithmetic. What changed in this file is the two numbers that were sized for the old lens.
using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace Bellwrought.Presentation
{
    [DisallowMultipleRendererFeature("Bellwrought Outline")]
    public sealed class OutlineRendererFeature : ScriptableRendererFeature
    {
        public const string ShaderName = "Bellwrought/Outline";
        public const string FeatureName = "Bellwrought Outline";
        /// <summary>
        /// Smallest feature D-016 asks to stay legible; the line width is sized so it survives at that size.
        /// <para>
        /// RE-DERIVED for D-024a (E1's measurement, not an estimate). Vertical world extent across a 1080-line frame at
        /// the player's own distance: old 2 × 17 m × tan(14°) = 8.48 m → 127 px/m; new 2 × 4 m × tan(29°) = 4.44 m
        /// → 244 px/m. That is 1.9×, not the 3× the wave spec estimated, so 0.12 m → <b>0.063 m</b> and D-016's
        /// companion rule "no texture detail below 0.04 m" → <b>0.021 m</b>. D-016's VALUE rules are viewing-angle
        /// independent and are untouched; only the detail floor moves. This constant is the floor art must clear, not a
        /// licence to re-author anything: nothing in the shipped art is below the old floor, so lowering it adds
        /// permission and removes no requirement.
        /// </para>
        /// </summary>
        public const float MinimumFeatureMetres = 0.063f;

        /// <summary>D-016's texture-detail companion to <see cref="MinimumFeatureMetres"/>, re-derived at 244 px/m.</summary>
        public const float MinimumTextureDetailMetres = 0.021f;

        [Serializable]
        public sealed class Settings
        {
            [Tooltip("Line thickness in pixels at 1080p; scaled with the render height so 4K does not thin it away.")]
            [Range(0.5f, 4f)] public float thicknessPixels = 1.4f;
            [Tooltip("Depth discontinuity that counts as a silhouette edge. Lower = more edges, including noise.")]
            [Range(0.0002f, 0.05f)] public float depthThreshold = 0.006f;
            [Tooltip("Normal discontinuity that counts as a crease. 1 = only a perfect fold.")]
            [Range(0.05f, 1f)] public float normalThreshold = 0.42f;
            [Tooltip("Outline colour. A value edge, not a hue: it must read under any colour-vision preset.")]
            public Color color = new Color(0.04f, 0.035f, 0.03f, 1f);
            /// <summary>
            /// How far the outline still draws, in metres; the shader holds it full strength to 0.6× this and ramps to
            /// zero at 1.0×. <b>Re-derived for D-024a.</b> 26 m was chosen when the camera sat 17 m back and the far side
            /// of the 25 m court was about 30 m away, so the architecture faded on its own. At 4 m nothing does. There is
            /// no distance that separates subject from architecture — a wall the player is backed against is 4 m away and
            /// the boss crossing the court is 17 m — so this is sized to the SUBJECT and the far wall is left to the
            /// ramp: full strength to <b>12 m</b> covers the player (4.0 m combat / 4.5 m hub) and the boss through its
            /// whole fighting band (camera-to-boss 6.5–12.5 m), the ramp keeps a boss repositioning at 17 m visible at
            /// 0.29, and the far court wall at 25–29 m draws nothing.
            /// </summary>
            [Tooltip("How far the outline still draws, in metres. Beyond this it fades so distant geometry stays clean.")]
            public float fadeDistanceMetres = 20f;
            public RenderPassEvent injectionPoint = RenderPassEvent.AfterRenderingOpaques;

            /// <summary>
            /// Re-authors this instance to the values above. <c>OutlineFeatureGenerator</c> calls it on every run.
            /// <para>
            /// It exists because the feature is a sub-asset of <c>PC_Renderer.asset</c>: the generator keeps the
            /// existing instance so its GUID survives, which means the field initialisers never run again and the
            /// numbers serialised on disk outlive any change made here. <c>fadeDistanceMetres</c> stayed 26 in the
            /// shipped asset for exactly that reason. D-017 already says this asset is written THROUGH the generator
            /// and never hand-edited, so re-authoring on every run is the contract, not a surprise.
            /// </para>
            /// </summary>
            public void ApplyAuthoredDefaults()
            {
                Settings authored = new Settings();
                thicknessPixels = authored.thicknessPixels;
                depthThreshold = authored.depthThreshold;
                normalThreshold = authored.normalThreshold;
                color = authored.color;
                fadeDistanceMetres = authored.fadeDistanceMetres;
                injectionPoint = authored.injectionPoint;
            }
        }

        [SerializeField] private Settings settings = new Settings();
        [SerializeField, Tooltip("Assets/Bellwrought/Art/VFX/Shaders/Outline.shader; assigned by the generator.")]
        private Shader outlineShader;

        private Material _material;
        private OutlinePass _pass;

        public Settings Options => settings;
        public Shader OutlineShader { get { return outlineShader; } set { outlineShader = value; } }
        public bool IsReady => _pass != null && _material != null;

        public override void Create()
        {
            if (outlineShader == null) outlineShader = Shader.Find(ShaderName);
            if (outlineShader == null) { _pass = null; return; }
            if (_material == null || _material.shader != outlineShader)
            {
                CoreUtils.Destroy(_material);
                _material = CoreUtils.CreateEngineMaterial(outlineShader);
            }
            _pass = new OutlinePass(_material, settings) { renderPassEvent = settings.injectionPoint };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_pass == null || _material == null) return;
            if (renderingData.cameraData.cameraType == CameraType.Preview) return;
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(_material);
            _material = null;
            _pass = null;
        }

        /// <summary>Applies the accessibility high-contrast setting: a heavier, darker line for the same geometry.</summary>
        public void SetHighContrast(bool on)
        {
            if (_material == null) return;
            _material.SetFloat(ShaderIds.Thickness, settings.thicknessPixels * (on ? 2.0f : 1f));
            Color c = settings.color;
            if (on) c = new Color(0f, 0f, 0f, 1f);
            _material.SetColor(ShaderIds.Color, c);
        }

        internal static class ShaderIds
        {
            public static readonly int Thickness = Shader.PropertyToID("_OutlineThickness");
            public static readonly int Color = Shader.PropertyToID("_OutlineColor");
            public static readonly int DepthThreshold = Shader.PropertyToID("_DepthThreshold");
            public static readonly int NormalThreshold = Shader.PropertyToID("_NormalThreshold");
            public static readonly int FadeDistance = Shader.PropertyToID("_FadeDistance");
        }

        private sealed class OutlinePass : ScriptableRenderPass
        {
            private const string PassName = "Bellwrought Outline";
            private readonly Material _material;
            private readonly Settings _settings;

            public OutlinePass(Material material, Settings settings)
            {
                _material = material;
                _settings = settings;
                profilingSampler = new ProfilingSampler(PassName);
            }

            private void Apply()
            {
                _material.SetFloat(ShaderIds.Thickness, _settings.thicknessPixels);
                _material.SetColor(ShaderIds.Color, _settings.color);
                _material.SetFloat(ShaderIds.DepthThreshold, _settings.depthThreshold);
                _material.SetFloat(ShaderIds.NormalThreshold, _settings.normalThreshold);
                _material.SetFloat(ShaderIds.FadeDistance, _settings.fadeDistanceMetres);
            }



            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_material == null) return;
                Apply();
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;   // the outline needs an intermediate colour target
                TextureHandle source = resources.activeColorTexture;
                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "BellwroughtOutline";
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);
                RenderGraphUtils.BlitMaterialParameters blit = new RenderGraphUtils.BlitMaterialParameters(source, destination, _material, 0);
                renderGraph.AddBlitPass(blit, PassName);
                resources.cameraColor = destination;
            }
        }
    }
}
