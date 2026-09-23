// Bellwrought.Presentation.Editor — [ContentGenerator(215)]: the project's post-processing floor and the Courtyard's
// grade, as code (D-017). Wave H lane H5, "Dark and dreary" (SOULSLIKE_SPEC §7).
//
// WHAT WAS ACTUALLY WRONG, and one correction to the audit that changes the diagnosis.
//
// AUDIT_atmosphere §1.5 says the arena "falls through to the stock DefaultVolumeProfile, which actively forces
// Tonemapping = None and Bloom = 0". The first half is right and the second half is not, because there is a THIRD
// default nobody looked at. URP 17's VolumeManager is initialised as
//
//     VolumeManager.instance.Initialize(defaultVolumeProfileSettings.volumeProfile, asset.volumeProfile)
//         — UniversalRenderPipeline.cs:268
//
// and applies them in that order (VolumeManager.EvaluateVolumeDefaultState: "Apply global default profile first",
// "Apply quality default profile second"). `asset.volumeProfile` is the URP ASSET's own field, documented as "a volume
// profile that can be used to override global default volume profile values … per quality level without having to
// place global volumes in scenes" (UniversalRenderPipelineAsset.cs:1597-1601). PC_RPAsset.asset:95 points it at
// Assets/Bellwrought/Settings/SampleSceneProfile.asset — Unity's URP template sample, which the audit reported as
// dead because no SCENE references it. It is not dead. It is live in every scene in the game, and it carries:
//
//     Tonemapping  mode = Neutral      (so the arena was never untonemapped)
//     Bloom        threshold 1.0, intensity 0.25, HQ filtering ON   (D-016 requires threshold >= 1.2)
//     Vignette     intensity 0.2, ACTIVE
//
// So the shipped frame has had a vignette in it this whole time, nobody in this repository chose it, and
// RESEARCH_atmosphere §11 lists vignette FIRST among the things DS3 had available in licensed middleware and
// deliberately did not use. That is the single clearest "code says one thing, the serialized asset says another"
// defect in the render settings, and it was invisible because the asset that carries it is named after a Unity sample.
//
// WHAT THIS GENERATOR DOES, in one place, re-runnable, and reviewable as code rather than as hand-edited YAML —
// the OutlineFeatureGenerator (order 210) precedent, which root granted the same kind of write to PC_Renderer.asset:
//
//   1. clears the stray quality-level profile off both RP assets;
//   2. moves the PROJECT-WIDE floor into DefaultVolumeProfile: Neutral tonemapping and bloom threshold 1.2, so
//      D-016's two render rules hold in a room that forgets to author a Volume instead of being aspirational;
//   3. switches PC colour grading to HDR, because the arena now contains a sky value above 1.0 and LDR grading
//      saturate()s the input before the LUT — it would clip the one highlight the frame has (see SkyGenerator);
//   4. writes msaaSampleCount 4 into the serialized asset so it MATCHES the shipped default user setting
//      (SettingsData.display.antiAliasing = 2 -> DisplayPlan.MsaaFor(2) = 4 -> urp.msaaSampleCount at runtime).
//      The asset said 1 and the running game said 4. Another code-vs-asset divergence, in the other direction:
//      "the game ships with no anti-aliasing of any kind" is true of the edit-mode stills, not of a player;
//   5. authors the Courtyard's own Volume profile — the grade that H5 owns.
//
// It does NOT touch the lighting rig (explicitly out of scope, SOULSLIKE_SPEC §11) and it adds no effect that
// RESEARCH_atmosphere §11 forbids. Every override that is forbidden is authored here AT ZERO rather than omitted, so
// the arena states its restraint instead of inheriting it from whatever a future default profile happens to hold.
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bellwrought.Presentation.Editor
{
    public static class AtmosphereGenerator
    {
        public const string Label = "Atmosphere";
        public const string SettingsFolder = "Assets/Bellwrought/Settings";
        public const string PcAssetPath = SettingsFolder + "/PC_RPAsset.asset";
        public const string MobileAssetPath = SettingsFolder + "/Mobile_RPAsset.asset";
        public const string DefaultProfilePath = SettingsFolder + "/DefaultVolumeProfile.asset";
        /// <summary>The Courtyard of the First Toll's own grade. Referenced by the arena scene's global Volume.</summary>
        public const string CourtyardProfilePath = SettingsFolder + "/CourtyardVolumeProfile.asset";

        // ---------------------------------------------------------------- D-016's two render numbers, as constants

        /// <summary>D-016: "bloom threshold >= 1.2". The floor, enforced on every profile this generator authors.</summary>
        public const float BloomThresholdFloor = 1.2f;
        /// <summary>The Courtyard's own threshold. RESEARCH §1.1 range 1.0-1.3; above the floor so only the sky blooms.</summary>
        public const float CourtyardBloomThreshold = 1.25f;
        /// <summary>RESEARCH §1.1: 0.15-0.35, "wide radius, low amplitude. Not a punchy modern bloom."</summary>
        public const float CourtyardBloomIntensity = 0.22f;
        /// <summary>RESEARCH §1.1: 0.72, "wide veil to match the pyramid depth".</summary>
        public const float CourtyardBloomScatter = 0.72f;

        // ---------------------------------------------------------------- the Courtyard grade
        //
        // EVERY NUMBER BELOW DEPARTS FROM RESEARCH_atmosphere ON PURPOSE WHERE OUR OWN MEASUREMENT CONTRADICTS IT.
        // The research's dial-in sheet was written for a frame that already has range. H-A2 measured ours: median
        // luma byte 78, p95 byte 94, 0 % above byte 192, linear-Y median 0.078 and p95 0.115. Applying that sheet
        // verbatim would make the acceptance criterion WORSE, and the research says so itself ("all URP numeric
        // targets in that document are the lane's inference, never documentation"). Departures are marked DEPARTURE.

        /// <summary>
        /// DEPARTURE. RESEARCH §1.1 asks for Contrast -12 because DS3 ships a compressed-range image. Ours is already
        /// flatter than DS3's target — 95 % of the frame inside a 32-byte band — so -12 spends range we do not have.
        /// Positive contrast is also refused: URP pivots contrast around ACEScc mid-grey (linear ~0.41) and our median
        /// pixel is linear 0.078, so ANY positive contrast darkens the median. "Do not make it darker" is the rule.
        /// </summary>
        public const float CourtyardContrast = 0f;

        /// <summary>
        /// DEPARTURE. RESEARCH §1.1 asks for Saturation -38 against a measured DS palette whose midtones peak at
        /// S 35-37 %. H-A2 measured our frame's mean HSV saturation at 0.34-0.43 — already ON that target. What is
        /// wrong is hue MONOTONY (96-99 % of saturated pixels in the 20-40 deg band), which saturation cannot fix and
        /// which -38 would turn into grey-orange mush. -8 trims the p95 (0.71) without moving the mean off target.
        /// </summary>
        public const float CourtyardSaturation = -8f;

        /// <summary>
        /// DEPARTURE. RESEARCH §1.1 asks for a warm Color Filter (#FFF2E4) for fire/interior rooms. This frame is
        /// already 96 % orange; more warmth spends a budget that is overspent. White, with overrideState ON so the
        /// profile STATES that it is deliberately neutral rather than leaving it to an inherited default.
        /// </summary>
        public static readonly Color CourtyardColorFilter = Color.white;

        /// <summary>
        /// White Balance pulls slightly COOL rather than RESEARCH §1.1's warm interior +8. Same reason as the filter,
        /// and it is the cheapest lever that widens the hue histogram (it moves shadow pixels toward the 210 deg bin
        /// that currently accounts for 2-9 % of saturated pixels at ground level). Small and reversible by design.
        /// </summary>
        public const float CourtyardTemperature = -4f;
        /// <summary>RESEARCH §1.1: "+3 toward green. Reads as sickly/mouldy rather than merely cold." Tagged OPINION there; +2 here.</summary>
        public const float CourtyardTint = 2f;

        // Shadows / Midtones / Highlights. THIS IS THE ROW THE RESEARCH CALLS "the single most important" and it is
        // also the one whose stock limits are useless on this content.
        //
        // The URP maths, read out of the package rather than assumed (ColorUtils.PrepareShadowsMidtonesHighlights and
        // Shaders/PostProcessing/LutBuilderHdr.shader:124-131): the trackball xyz are gamma->linear converted, the
        // lightness slider w is added to each channel after being multiplied by 4 when positive, and the result
        // MULTIPLIES the colour inside a zone selected by smoothstep over the LINEAR luminance. It is a gain and a
        // tint, not an additive lift — it cannot raise a true black, which is exactly why it is safe here.
        //
        // RESEARCH §1.1 sets Shadow Limits 0.0-0.28 and Highlight Limits 0.55-1.0. Against OUR measured linear-Y
        // distribution (p5 0.0077, p50 0.078, p95 0.115, brightest lit surface 0.39) a shadow zone ending at 0.28
        // covers essentially the whole image and a highlight zone starting at 0.55 covers nothing at all: the three
        // "zones" would be one zone. Refitted to this frame, the split lands where the content actually is.
        /// <summary>Cool, slightly gained shadows. xyz gamma-space trackball, w the lightness slider (x4 when positive).</summary>
        public static readonly Vector4 CourtyardShadows = new Vector4(0.98f, 1.00f, 1.06f, 0.015f);
        /// <summary>Midtones untouched: the playable space is already inside D-016's authored value bands.</summary>
        public static readonly Vector4 CourtyardMidtones = new Vector4(1f, 1f, 1f, 0f);
        /// <summary>Warm highlights, mirroring DS3's warm-diffuse / cool-specular split (RESEARCH §3.2).</summary>
        public static readonly Vector4 CourtyardHighlights = new Vector4(1.06f, 1.00f, 0.94f, 0f);
        /// <summary>DEPARTURE (0.0-0.28 -> 0.0-0.035): fitted to the measured linear-Y p5 of 0.0077 and floor-in-shadow ~0.027.</summary>
        public const float CourtyardShadowsStart = 0f;
        public const float CourtyardShadowsEnd = 0.035f;
        /// <summary>DEPARTURE (0.55-1.0 -> 0.16-0.42): fitted to the brightest lit surface in the room (wax band, linear 0.39).</summary>
        public const float CourtyardHighlightsStart = 0.16f;
        public const float CourtyardHighlightsEnd = 0.42f;

        [ContentGenerator(215, Name = "Atmosphere")]
        public static void Generate(ContentContext ctx)
        {
            ApplyProjectFloor(ctx);
            ApplyPipelineAsset(ctx, PcAssetPath, true);
            ApplyPipelineAsset(ctx, MobileAssetPath, false);
            AuthorCourtyardProfile(ctx);
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- 1 + 2: the project-wide floor

        /// <summary>
        /// DefaultVolumeProfile is URP's global default — the values every camera starts from before any Volume is
        /// evaluated. It shipped as Unity's all-neutral template with Tonemapping forced to None, which means a room
        /// that forgets to author a Volume renders untonemapped. D-016 says Neutral; this is where Neutral becomes
        /// true for the whole project rather than for the two rooms that happened to remember.
        /// </summary>
        private static void ApplyProjectFloor(ContentContext ctx)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(DefaultProfilePath);
            if (profile == null)
            {
                ctx.Error(Label + ": " + DefaultProfilePath + " is missing; the project has no global volume default to author");
                return;
            }
            Tonemapping tone = Ensure<Tonemapping>(profile, "Tonemapping");
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;   // D-016 rejected ACES; RESEARCH §11 agrees, independently

            // Intensity stays 0 at the floor: bloom is a room's decision, and a room that does not ask for it must not
            // get it. The THRESHOLD is what D-016 fixes, so that a room which does ask cannot ask for grey stone.
            Bloom bloom = Ensure<Bloom>(profile, "Bloom");
            bloom.active = true;
            bloom.threshold.overrideState = true;
            if (bloom.threshold.value < BloomThresholdFloor) bloom.threshold.value = BloomThresholdFloor;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0f;

            ForbidTheEffectsDs3DidNotUse(profile);
            EditorUtility.SetDirty(profile);
            ctx.Add(DefaultProfilePath, "project floor: Neutral tonemapping (was None), bloom threshold " +
                bloom.threshold.value + " @ intensity 0, vignette/CA/grain/lens-distortion authored at zero");
        }

        // ---------------------------------------------------------------- 3 + 4: the pipeline assets

        private static void ApplyPipelineAsset(ContentContext ctx, string path, bool pc)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                ctx.Warn(Label + ": " + path + " is not a UniversalRenderPipelineAsset; skipped");
                return;
            }
            SerializedObject so = new SerializedObject(asset);
            string what = "";

            // The stray quality-level profile. Cleared rather than repointed: the global default (above) and each
            // room's own Volume are two layers, and a third that no scene can see is how an unauthored vignette
            // survived four waves of people looking at this frame.
            SerializedProperty volumeProfile = so.FindProperty("m_VolumeProfile");
            if (volumeProfile != null && volumeProfile.objectReferenceValue != null)
            {
                what += "cleared quality-level volume profile '" + volumeProfile.objectReferenceValue.name + "' (carried an unauthored Vignette 0.2); ";
                volumeProfile.objectReferenceValue = null;
            }

            if (pc)
            {
                // HDR grading. In LDR mode URP builds the grading LUT over [0,1] and saturate()s the input first, so
                // the sky's above-white glow would clip flat instead of rolling off through the Neutral curve. This is
                // the lever SOULSLIKE_SPEC §7 names; it is also what makes LutBuilderHdr's full op set run at all.
                SerializedProperty grading = so.FindProperty("m_ColorGradingMode");
                if (grading != null && grading.intValue != (int)ColorGradingMode.HighDynamicRange)
                {
                    what += "colour grading LDR -> HDR; ";
                    grading.intValue = (int)ColorGradingMode.HighDynamicRange;
                }
                // Make the asset agree with the shipped default user setting instead of contradicting it.
                SerializedProperty msaa = so.FindProperty("m_MSAA");
                if (msaa != null && msaa.intValue < 4)
                {
                    what += "MSAA " + msaa.intValue + " -> 4 (matches SettingsData.display.antiAliasing = 2 at runtime); ";
                    msaa.intValue = 4;
                }
            }
            if (what.Length == 0) return;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            ctx.Add(path, what.TrimEnd(' ', ';'));
        }

        // ---------------------------------------------------------------- 5: the Courtyard's grade

        private static void AuthorCourtyardProfile(ContentContext ctx)
        {
            bool created;
            VolumeProfile profile = PresentationEditorPaths.LoadOrCreateAsset<VolumeProfile>(CourtyardProfilePath, out created);
            if (profile == null)
            {
                ctx.Error(Label + ": could not author " + CourtyardProfilePath);
                return;
            }

            Tonemapping tone = Ensure<Tonemapping>(profile, "Tonemapping");
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;

            Bloom bloom = Ensure<Bloom>(profile, "Bloom");
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = CourtyardBloomThreshold < BloomThresholdFloor ? BloomThresholdFloor : CourtyardBloomThreshold;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = CourtyardBloomIntensity;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = CourtyardBloomScatter;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;
            // No lens dirt, ever: RESEARCH §1.1 — "no lens-dirt texture anywhere in the DS3 post stack [CAPTURE]".
            bloom.dirtIntensity.overrideState = true;
            bloom.dirtIntensity.value = 0f;

            ColorAdjustments colour = Ensure<ColorAdjustments>(profile, "ColorAdjustments");
            colour.active = true;
            colour.postExposure.overrideState = true;
            colour.postExposure.value = 0f;               // RESEARCH §1.1: do exposure in the lights, not after them
            colour.contrast.overrideState = true;
            colour.contrast.value = CourtyardContrast;
            colour.saturation.overrideState = true;
            colour.saturation.value = CourtyardSaturation;
            colour.hueShift.overrideState = true;
            colour.hueShift.value = 0f;
            colour.colorFilter.overrideState = true;
            colour.colorFilter.value = CourtyardColorFilter;

            WhiteBalance balance = Ensure<WhiteBalance>(profile, "WhiteBalance");
            balance.active = true;
            balance.temperature.overrideState = true;
            balance.temperature.value = CourtyardTemperature;
            balance.tint.overrideState = true;
            balance.tint.value = CourtyardTint;

            ShadowsMidtonesHighlights smh = Ensure<ShadowsMidtonesHighlights>(profile, "ShadowsMidtonesHighlights");
            smh.active = true;
            smh.shadows.overrideState = true;
            smh.shadows.value = CourtyardShadows;
            smh.midtones.overrideState = true;
            smh.midtones.value = CourtyardMidtones;
            smh.highlights.overrideState = true;
            smh.highlights.value = CourtyardHighlights;
            smh.shadowsStart.overrideState = true;
            smh.shadowsStart.value = CourtyardShadowsStart;
            smh.shadowsEnd.overrideState = true;
            smh.shadowsEnd.value = CourtyardShadowsEnd;
            smh.highlightsStart.overrideState = true;
            smh.highlightsStart.value = CourtyardHighlightsStart;
            smh.highlightsEnd.overrideState = true;
            smh.highlightsEnd.value = CourtyardHighlightsEnd;

            ForbidTheEffectsDs3DidNotUse(profile);
            EditorUtility.SetDirty(profile);
            ctx.Add(CourtyardProfilePath, (created ? "authored" : "refreshed") +
                " the Courtyard grade (Neutral tonemap; bloom " + bloom.threshold.value + "/" + bloom.intensity.value +
                "; contrast " + CourtyardContrast + ", saturation " + CourtyardSaturation +
                "; white balance " + CourtyardTemperature + "/" + CourtyardTint +
                "; SMH zones " + CourtyardShadowsEnd + " / " + CourtyardHighlightsStart + "-" + CourtyardHighlightsEnd +
                "; vignette, CA, grain, lens distortion, DoF and motion blur authored OFF)");
        }

        // ---------------------------------------------------------------- the restraint, stated

        /// <summary>
        /// Authors every effect RESEARCH_atmosphere §11 forbids at zero, with overrideState ON.
        /// <para>
        /// Omitting them would be equivalent today and wrong tomorrow: a profile that does not mention Vignette
        /// inherits whatever the layer beneath it holds, and the layer beneath it is precisely what shipped a 0.2
        /// vignette nobody authored. An override at zero is a statement that survives the next default.
        /// </para>
        /// <para>
        /// DoF and motion blur are absent from DS3's "do not add" list and present in its frame capture — DS3 has
        /// both. They are off here anyway, and the reason is scope rather than taste: RESEARCH §12 says skip DoF for
        /// a vertical slice (our 25 m room already has fog doing the far-plane work), and URP's Motion Blur override
        /// is CAMERA motion only, which on a fixed combat camera smears during swings and does nothing the rest of
        /// the time. Both are one line to enable once someone can look at a frame.
        /// </para>
        /// </summary>
        private static void ForbidTheEffectsDs3DidNotUse(VolumeProfile profile)
        {
            Vignette vignette = Ensure<Vignette>(profile, "Vignette");
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0f;

            ChromaticAberration ca = Ensure<ChromaticAberration>(profile, "ChromaticAberration");
            ca.active = true;
            ca.intensity.overrideState = true;
            ca.intensity.value = 0f;

            FilmGrain grain = Ensure<FilmGrain>(profile, "FilmGrain");
            grain.active = true;
            grain.intensity.overrideState = true;
            grain.intensity.value = 0f;

            LensDistortion distortion = Ensure<LensDistortion>(profile, "LensDistortion");
            distortion.active = true;
            distortion.intensity.overrideState = true;
            distortion.intensity.value = 0f;

            DepthOfField dof = Ensure<DepthOfField>(profile, "DepthOfField");
            dof.active = true;
            dof.mode.overrideState = true;
            dof.mode.value = DepthOfFieldMode.Off;

            MotionBlur blur = Ensure<MotionBlur>(profile, "MotionBlur");
            blur.active = true;
            blur.intensity.overrideState = true;
            blur.intensity.value = 0f;
        }

        /// <summary>
        /// Returns the profile's override of type <typeparamref name="T"/>, adding it (as a named sub-asset) when
        /// absent. Keeping an existing instance keeps the asset's file IDs stable across regenerations, which is what
        /// makes a diff of this asset readable — the HubSceneGenerator precedent.
        /// </summary>
        private static T Ensure<T>(VolumeProfile profile, string name) where T : VolumeComponent
        {
            T component;
            if (profile.TryGet<T>(out component) && component != null) return component;
            component = profile.Add<T>(true);
            component.name = name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
