// Bellwrought.Core — the persisted settings document (spec §23.8 sections; A6 §7.6 `settings.json` incl. binding overrides).
// JsonUtility rules: [Serializable] classes, public fields, no Dictionary/properties. `version` deliberately has no initializer
// (an unversioned file must read as 0). Every field's initializer IS the default value (SettingsService.CreateDefaults() = new).
using System;

namespace Bellwrought.Core
{
    [Serializable]
    public sealed class SettingsData
    {
        public int version;
        public string savedAtUtc = "";
        public DisplaySettings display = new DisplaySettings();
        public CameraSettings camera = new CameraSettings();
        public ControlSettings controls = new ControlSettings();
        public AudioSettings audio = new AudioSettings();
        public AccessibilitySettings accessibility = new AccessibilitySettings();

        /// <summary>Display settings need Apply/Revert (a bad mode can make the game unusable, §23.8).</summary>
        [Serializable]
        public sealed class DisplaySettings
        {
            public int monitorIndex = 0;
            /// <summary>0 = current desktop resolution.</summary>
            public int resolutionWidth = 0;
            public int resolutionHeight = 0;
            /// <summary>fullscreen | windowed | borderless</summary>
            public string windowMode = "borderless";
            public bool vsync = true;
            /// <summary>0 = uncapped.</summary>
            public int frameCap = 0;
            /// <summary>0 Low, 1 Medium, 2 High.</summary>
            public int qualityPreset = 2;
            public float renderScale = 1f;
            /// <summary>0 off, 1 = 2x MSAA, 2 = 4x, 3 = 8x.</summary>
            public int antiAliasing = 2;
            public int shadowQuality = 2;
            public bool ambientOcclusion = true;
            public int outlineQuality = 2;
            public int effectsDensity = 2;
        }

        [Serializable]
        public sealed class CameraSettings
        {
            public float mouseSensitivity = 1f;
            public float controllerSensitivityX = 1f;
            public float controllerSensitivityY = 1f;
            public bool invertX = false;
            public bool invertY = false;
            public float aimLead = 1f;
            /// <summary>0–100; 0 zeroes the impulse budget (SHARED_CONTRACTS §7).</summary>
            public int cameraShakePercent = 100;
            public float bossFramingIntensity = 1f;
            public float softLockStrength = 1f;
            public bool autoRecenter = true;
            public float lockOnMarkerScale = 1f;
        }

        [Serializable]
        public sealed class ControlSettings
        {
            /// <summary>false = hold guard, true = toggle.</summary>
            public bool guardToggle = false;
            public bool hardLockToggle = true;
            /// <summary>A6 §4: stick dead zones 0.05–0.40 min, 0.80–1.00 max; defaults 0.125/0.925.</summary>
            public float stickDeadZoneMin = 0.125f;
            public float stickDeadZoneMax = 0.925f;
            /// <summary>Magnitude response exponent after the dead zone: 1 linear, 2 quadratic, 3 cubic (spec §12.3). Moved here from Input.ControlsSettings (D3: one store).</summary>
            public float stickResponseExponent = 1f;
            /// <summary>Right-stick magnitude that starts steering aim (A3 §3.2). Moved here from Input.ControlsSettings (D3: one store).</summary>
            public float aimStickThreshold = 0.25f;
            /// <summary>Cursor closer than this to the player on the floor plane keeps the previous aim (A3 §3.2). Moved here from Input.ControlsSettings (D3: one store).</summary>
            public float mouseAimDeadbandMetres = 0.35f;
            public int vibrationPercent = 100;
            /// <summary>auto | xbox | playstation | nintendo | generic (<see cref="SettingsRanges.GlyphFamilies"/>).</summary>
            public string glyphFamilyOverride = "auto";
            /// <summary>InputActionAsset.SaveBindingOverridesAsJson() output; empty = defaults (A6 §4, E22).</summary>
            public string bindingOverridesJson = "";
        }

        [Serializable]
        public sealed class AudioSettings
        {
            public float master = 1f;
            public float music = 0.8f;
            public float ambience = 1f;
            public float sfx = 1f;
            public float telegraphCues = 1f;
            public float ui = 1f;
            /// <summary>normal | night | loud</summary>
            public string dynamicRange = "normal";
            public bool mono = false;
        }

        [Serializable]
        public sealed class AccessibilitySettings
        {
            public bool rehearsalMode = false;
            public bool reducedFlash = false;
            public bool reducedMotion = false;
            public bool highContrastPlayerOutline = false;
            public bool highContrastFloorCues = false;
            public bool projectileEdgeEnhancement = false;
            public bool subtitles = true;
            /// <summary>Caption every boss cue, not only the offscreen ones (CaptionLine reads it). Moved here from Presentation.AccessibilitySettings (D3: one store).</summary>
            public bool subtitleAllBossCues = false;
            /// <summary>0 S (24 px), 1 M (32 px), 2 L (40 px) at 1080p (A6 §5).</summary>
            public int subtitleSize = 1;
            public float uiScale = 1f;
            public bool screenEdgeBossIndicator = true;
            /// <summary>Practice only (§23.8).</summary>
            public bool perfectGuardTrainer = false;
            /// <summary>default | deuteranopia | protanopia | tritanopia</summary>
            public string colorPreset = "default";
        }

        /// <summary>Replaces null sections/strings (partial or hand-edited file) with defaults so consumers never null-check.</summary>
        public void NormalizeSections()
        {
            if (savedAtUtc == null) savedAtUtc = "";
            if (display == null) display = new DisplaySettings();
            if (camera == null) camera = new CameraSettings();
            if (controls == null) controls = new ControlSettings();
            if (audio == null) audio = new AudioSettings();
            if (accessibility == null) accessibility = new AccessibilitySettings();
            if (display.windowMode == null) display.windowMode = "borderless";
            if (controls.glyphFamilyOverride == null) controls.glyphFamilyOverride = "auto";
            if (controls.bindingOverridesJson == null) controls.bindingOverridesJson = "";
            if (audio.dynamicRange == null) audio.dynamicRange = "normal";
            if (accessibility.colorPreset == null) accessibility.colorPreset = "default";
        }

        /// <summary>
        /// Clamps every ranged value into its legal range and normalises every enumerated string to its canonical
        /// spelling (a hand-edited file must not produce NaN sensitivities, 900% shake or windowMode "holographic").
        /// Every bound comes from <see cref="SettingsRanges"/>, which is also what the settings screen is built from,
        /// so the screen cannot offer a value this method would change.
        /// </summary>
        public void ClampRanges()
        {
            NormalizeSections();
            display.windowMode = SettingsRanges.Normalize(SettingsRanges.WindowModes, display.windowMode);
            display.qualityPreset = Clamp(display.qualityPreset, SettingsRanges.QualityPresetMin, SettingsRanges.QualityPresetMax);
            display.renderScale = Clamp(display.renderScale, SettingsRanges.RenderScaleMin, SettingsRanges.RenderScaleMax);
            display.antiAliasing = Clamp(display.antiAliasing, SettingsRanges.AntiAliasingMin, SettingsRanges.AntiAliasingMax);
            display.shadowQuality = Clamp(display.shadowQuality, SettingsRanges.ShadowQualityMin, SettingsRanges.ShadowQualityMax);
            display.outlineQuality = Clamp(display.outlineQuality, SettingsRanges.OutlineQualityMin, SettingsRanges.OutlineQualityMax);
            display.effectsDensity = Clamp(display.effectsDensity, SettingsRanges.EffectsDensityMin, SettingsRanges.EffectsDensityMax);
            if (display.frameCap < 0) display.frameCap = 0;
            if (display.resolutionWidth < 0) display.resolutionWidth = 0;
            if (display.resolutionHeight < 0) display.resolutionHeight = 0;
            if (display.monitorIndex < 0) display.monitorIndex = 0;
            camera.mouseSensitivity = Clamp(camera.mouseSensitivity, SettingsRanges.MouseSensitivityMin, SettingsRanges.MouseSensitivityMax);
            camera.controllerSensitivityX = Clamp(camera.controllerSensitivityX, SettingsRanges.ControllerSensitivityMin, SettingsRanges.ControllerSensitivityMax);
            camera.controllerSensitivityY = Clamp(camera.controllerSensitivityY, SettingsRanges.ControllerSensitivityMin, SettingsRanges.ControllerSensitivityMax);
            camera.aimLead = Clamp(camera.aimLead, SettingsRanges.AimLeadMin, SettingsRanges.AimLeadMax);
            camera.cameraShakePercent = Clamp(camera.cameraShakePercent, SettingsRanges.CameraShakePercentMin, SettingsRanges.CameraShakePercentMax);
            camera.bossFramingIntensity = Clamp(camera.bossFramingIntensity, SettingsRanges.BossFramingIntensityMin, SettingsRanges.BossFramingIntensityMax);
            camera.softLockStrength = Clamp(camera.softLockStrength, SettingsRanges.SoftLockStrengthMin, SettingsRanges.SoftLockStrengthMax);
            camera.lockOnMarkerScale = Clamp(camera.lockOnMarkerScale, SettingsRanges.LockOnMarkerScaleMin, SettingsRanges.LockOnMarkerScaleMax);
            controls.stickDeadZoneMin = Clamp(controls.stickDeadZoneMin, SettingsRanges.StickDeadZoneMinLow, SettingsRanges.StickDeadZoneMinHigh);
            controls.stickDeadZoneMax = Clamp(controls.stickDeadZoneMax, SettingsRanges.StickDeadZoneMaxLow, SettingsRanges.StickDeadZoneMaxHigh);
            controls.stickResponseExponent = Clamp(controls.stickResponseExponent, SettingsRanges.StickResponseExponentMin, SettingsRanges.StickResponseExponentMax);
            controls.aimStickThreshold = Clamp(controls.aimStickThreshold, SettingsRanges.AimStickThresholdMin, SettingsRanges.AimStickThresholdMax);
            controls.mouseAimDeadbandMetres = Clamp(controls.mouseAimDeadbandMetres, SettingsRanges.MouseAimDeadbandMin, SettingsRanges.MouseAimDeadbandMax);
            controls.vibrationPercent = Clamp(controls.vibrationPercent, SettingsRanges.VibrationPercentMin, SettingsRanges.VibrationPercentMax);
            controls.glyphFamilyOverride = SettingsRanges.Normalize(SettingsRanges.GlyphFamilies, controls.glyphFamilyOverride);
            audio.master = Clamp(audio.master, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.music = Clamp(audio.music, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.ambience = Clamp(audio.ambience, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.sfx = Clamp(audio.sfx, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.telegraphCues = Clamp(audio.telegraphCues, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.ui = Clamp(audio.ui, SettingsRanges.VolumeMin, SettingsRanges.VolumeMax);
            audio.dynamicRange = SettingsRanges.Normalize(SettingsRanges.DynamicRanges, audio.dynamicRange);
            accessibility.subtitleSize = Clamp(accessibility.subtitleSize, SettingsRanges.SubtitleSizeMin, SettingsRanges.SubtitleSizeMax);
            accessibility.uiScale = Clamp(accessibility.uiScale, SettingsRanges.UiScaleMin, SettingsRanges.UiScaleMax);
            accessibility.colorPreset = SettingsRanges.Normalize(SettingsRanges.ColorPresets, accessibility.colorPreset);
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) return min;
            return v < min ? min : (v > max ? max : v);
        }
    }
}
