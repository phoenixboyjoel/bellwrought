// Bellwrought.Core — the persisted settings document (spec §23.8 sections; A6 §7.6 `settings.json` incl. binding overrides).
// JsonUtility rules: [Serializable] classes, public fields, no Dictionary/properties. `version` deliberately has no initializer
// (an unversioned file must read as 0). Every field's initializer IS the default value (SettingsService.CreateDefaults() = new).
using System;

namespace Bellwrought.Core
{
    /// <summary>Which settings sections changed; carried by <see cref="SettingsChanged"/> so subscribers re-apply only what moved.</summary>
    [Flags]
    public enum SettingsSection : byte
    {
        None = 0,
        Display = 1,
        Camera = 2,
        Controls = 4,
        Audio = 8,
        Accessibility = 16,
        All = Display | Camera | Controls | Audio | Accessibility,
    }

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
            public int vibrationPercent = 100;
            /// <summary>auto | xbox | playstation | nintendo | keyboard</summary>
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

        /// <summary>Clamps every ranged value into its legal range (a hand-edited file must not produce NaN sensitivities or 900% shake).</summary>
        public void ClampRanges()
        {
            NormalizeSections();
            display.qualityPreset = Clamp(display.qualityPreset, 0, 2);
            display.renderScale = Clamp(display.renderScale, 0.5f, 2f);
            display.antiAliasing = Clamp(display.antiAliasing, 0, 3);
            display.shadowQuality = Clamp(display.shadowQuality, 0, 3);
            display.outlineQuality = Clamp(display.outlineQuality, 0, 2);
            display.effectsDensity = Clamp(display.effectsDensity, 0, 2);
            if (display.frameCap < 0) display.frameCap = 0;
            if (display.resolutionWidth < 0) display.resolutionWidth = 0;
            if (display.resolutionHeight < 0) display.resolutionHeight = 0;
            if (display.monitorIndex < 0) display.monitorIndex = 0;
            camera.mouseSensitivity = Clamp(camera.mouseSensitivity, 0.1f, 5f);
            camera.controllerSensitivityX = Clamp(camera.controllerSensitivityX, 0.1f, 5f);
            camera.controllerSensitivityY = Clamp(camera.controllerSensitivityY, 0.1f, 5f);
            camera.aimLead = Clamp(camera.aimLead, 0f, 1f);
            camera.cameraShakePercent = Clamp(camera.cameraShakePercent, 0, 100);
            camera.bossFramingIntensity = Clamp(camera.bossFramingIntensity, 0f, 1f);
            camera.softLockStrength = Clamp(camera.softLockStrength, 0f, 1f);
            camera.lockOnMarkerScale = Clamp(camera.lockOnMarkerScale, 0.5f, 2f);
            controls.stickDeadZoneMin = Clamp(controls.stickDeadZoneMin, 0.05f, 0.40f);
            controls.stickDeadZoneMax = Clamp(controls.stickDeadZoneMax, 0.80f, 1.00f);
            controls.vibrationPercent = Clamp(controls.vibrationPercent, 0, 100);
            audio.master = Clamp(audio.master, 0f, 1f);
            audio.music = Clamp(audio.music, 0f, 1f);
            audio.ambience = Clamp(audio.ambience, 0f, 1f);
            audio.sfx = Clamp(audio.sfx, 0f, 1f);
            audio.telegraphCues = Clamp(audio.telegraphCues, 0f, 1f);
            audio.ui = Clamp(audio.ui, 0f, 1f);
            accessibility.subtitleSize = Clamp(accessibility.subtitleSize, 0, 2);
            accessibility.uiScale = Clamp(accessibility.uiScale, 0.75f, 1.5f);
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        private static float Clamp(float v, float min, float max)
        {
            if (float.IsNaN(v)) return min;
            return v < min ? min : (v > max ? max : v);
        }
    }
}
