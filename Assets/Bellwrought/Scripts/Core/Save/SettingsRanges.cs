// Bellwrought.Core — the legal range of every settings value, in one place (D3, Wave D).
//
// Why this file exists: PLAYABLE_SPEC D3.3 requires the settings SCREEN to be driven off ClampRanges() "so the UI
// cannot offer an illegal value". That is only true if the UI and the clamp read the SAME numbers. Before this file
// the numbers lived as literals inside SettingsData.ClampRanges(); a screen built against a copy of them would drift
// the first time a clamp moved. So the literals moved here, ClampRanges() reads them, the screen reads them, and an
// EditMode test (SettingsRangeTests) re-clamps every value the screen can offer and asserts it comes back unchanged.
//
// The string sets are ordered: index 0 is what an unknown value clamps to, and the settings screen shows them in this
// order. Adding a value to a set makes it legal everywhere at once.
namespace Bellwrought.Core
{
    public static class SettingsRanges
    {
        // ---------------------------------------------------------------- display
        public const int QualityPresetMin = 0;
        public const int QualityPresetMax = 2;
        public const float RenderScaleMin = 0.5f;
        public const float RenderScaleMax = 2f;
        public const int AntiAliasingMin = 0;
        public const int AntiAliasingMax = 3;
        public const int ShadowQualityMin = 0;
        public const int ShadowQualityMax = 3;
        public const int OutlineQualityMin = 0;
        public const int OutlineQualityMax = 2;
        public const int EffectsDensityMin = 0;
        public const int EffectsDensityMax = 2;

        /// <summary>Index 0 is the fallback for an unknown string. <see cref="SettingsData.DisplaySettings.windowMode"/>.</summary>
        public static readonly string[] WindowModes = { "borderless", "fullscreen", "windowed" };
        /// <summary>The frame caps the screen offers; 0 = uncapped. Any non-negative value is legal in the file.</summary>
        public static readonly int[] FrameCaps = { 0, 30, 60, 72, 90, 120, 144, 165, 180, 240 };
        /// <summary>Render-scale steps the screen offers, all inside [<see cref="RenderScaleMin"/>, <see cref="RenderScaleMax"/>].</summary>
        public static readonly float[] RenderScales = { 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1f, 1.25f, 1.5f, 2f };

        // ---------------------------------------------------------------- camera
        public const float MouseSensitivityMin = 0.1f;
        public const float MouseSensitivityMax = 5f;
        public const float ControllerSensitivityMin = 0.1f;
        public const float ControllerSensitivityMax = 5f;
        public const float AimLeadMin = 0f;
        public const float AimLeadMax = 1f;
        public const int CameraShakePercentMin = 0;
        public const int CameraShakePercentMax = 100;
        public const float BossFramingIntensityMin = 0f;
        public const float BossFramingIntensityMax = 1f;
        public const float SoftLockStrengthMin = 0f;
        public const float SoftLockStrengthMax = 1f;
        public const float LockOnMarkerScaleMin = 0.5f;
        public const float LockOnMarkerScaleMax = 2f;

        // ---------------------------------------------------------------- controls
        public const float StickDeadZoneMinLow = 0.05f;
        public const float StickDeadZoneMinHigh = 0.40f;
        public const float StickDeadZoneMaxLow = 0.80f;
        public const float StickDeadZoneMaxHigh = 1.00f;
        public const float StickResponseExponentMin = 1f;
        public const float StickResponseExponentMax = 3f;
        public const float AimStickThresholdMin = 0.10f;
        public const float AimStickThresholdMax = 0.60f;
        public const float MouseAimDeadbandMin = 0.05f;
        public const float MouseAimDeadbandMax = 1.00f;
        public const int VibrationPercentMin = 0;
        public const int VibrationPercentMax = 100;

        /// <summary>
        /// Index 0 is the fallback. These are exactly the members of <c>Bellwrought.Input.GlyphFamily</c>
        /// (Auto, Xbox, PlayStation, Nintendo, Generic) lower-cased — matched by NAME, never by ordinal.
        /// SettingsData's older comment also listed "keyboard"; no such family exists in the enum, so it is not offered.
        /// </summary>
        public static readonly string[] GlyphFamilies = { "auto", "xbox", "playstation", "nintendo", "generic" };

        // ---------------------------------------------------------------- audio
        public const float VolumeMin = 0f;
        public const float VolumeMax = 1f;
        public static readonly string[] DynamicRanges = { "normal", "night", "loud" };

        // ---------------------------------------------------------------- accessibility
        public const int SubtitleSizeMin = 0;
        public const int SubtitleSizeMax = 2;
        /// <summary>0.75 is the floor, not 0.8: the HUD's own applier was widened to match this (D3).</summary>
        public const float UiScaleMin = 0.75f;
        public const float UiScaleMax = 1.5f;
        public static readonly string[] ColorPresets = { "default", "deuteranopia", "protanopia", "tritanopia" };

        // ---------------------------------------------------------------- helpers

        /// <summary>Index of <paramref name="value"/> in <paramref name="set"/> (ordinal, case-insensitive); 0 when absent or null.</summary>
        public static int IndexOf(string[] set, string value)
        {
            if (set == null || set.Length == 0) return 0;
            if (value != null)
            {
                for (int i = 0; i < set.Length; i++)
                    if (string.Equals(set[i], value, System.StringComparison.OrdinalIgnoreCase)) return i;
            }
            return 0;
        }

        /// <summary>The canonical spelling of <paramref name="value"/> in <paramref name="set"/>; <c>set[0]</c> when unknown.</summary>
        public static string Normalize(string[] set, string value)
        {
            if (set == null || set.Length == 0) return value;
            return set[IndexOf(set, value)];
        }

        /// <summary>Index of the nearest entry of <paramref name="set"/> to <paramref name="value"/> (for continuous values shown as steps).</summary>
        public static int NearestIndex(float[] set, float value)
        {
            if (set == null || set.Length == 0) return 0;
            int best = 0;
            float bestDelta = Abs(set[0] - value);
            for (int i = 1; i < set.Length; i++)
            {
                float d = Abs(set[i] - value);
                if (d < bestDelta) { bestDelta = d; best = i; }
            }
            return best;
        }

        /// <summary>Index of the nearest entry of <paramref name="set"/> to <paramref name="value"/>.</summary>
        public static int NearestIndex(int[] set, int value)
        {
            if (set == null || set.Length == 0) return 0;
            int best = 0;
            int bestDelta = value > set[0] ? value - set[0] : set[0] - value;
            for (int i = 1; i < set.Length; i++)
            {
                int d = value > set[i] ? value - set[i] : set[i] - value;
                if (d < bestDelta) { bestDelta = d; best = i; }
            }
            return best;
        }

        private static float Abs(float v) { return v < 0f ? -v : v; }
    }
}
