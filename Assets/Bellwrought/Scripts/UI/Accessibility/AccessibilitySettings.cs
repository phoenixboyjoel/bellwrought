// Bellwrought.Presentation — the accessibility settings block (spec §23.8 Accessibility + §23.9 principles; A6 §5).
// Plain serializable data: JsonUtility round-trips it, unknown keys are ignored, missing keys keep defaults.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [Serializable]
    public sealed class AccessibilitySettings
    {
        public const int CurrentVersion = 1;
        /// <summary>0.75, not 0.8: SettingsRanges.UiScaleMin is the one legal floor and Core clamps the document to it (D3).</summary>
        public const float MinUiScale = 0.75f;
        public const float MaxUiScale = 1.5f;
        private static readonly float[] CaptionSizes = { 24f, 32f, 40f }; // S / M / L at 1080p (A6 §5)

        public int version = CurrentVersion;
        public bool rehearsalMode;
        public bool reducedFlash;
        public bool reducedMotion;
        public bool reducedEffects;
        public bool highContrastPlayerOutline;
        public bool highContrastFloorCues;
        public bool projectileEdgeEnhancement;
        public bool captionsEnabled;
        public bool captionAllBossCues;
        /// <summary>0 = S (24 px), 1 = M (32 px), 2 = L (40 px).</summary>
        public int captionSize = 1;
        public float uiScale = 1f;
        public bool screenEdgeBossIndicator = true;
        public bool perfectGuardTrainer;
        /// <summary>0–100; 0 hard-zeroes the camera impulse budget (B3 reads this through the settings owner).</summary>
        public int cameraShakePercent = 100;
        public bool rumbleEnabled = true;
        public int vibrationPercent = 100;
        public bool toggleGuard;
        public bool toggleHardLock;
        /// <summary>0 none, 1 protanopia, 2 deuteranopia, 3 tritanopia preset.</summary>
        public int colorVisionPreset;

        public static float CaptionSizePx(int size)
        {
            if (size < 0) size = 0;
            if (size >= CaptionSizes.Length) size = CaptionSizes.Length - 1;
            return CaptionSizes[size];
        }

        public void Clamp()
        {
            if (version <= 0) version = CurrentVersion;
            if (float.IsNaN(uiScale) || uiScale < MinUiScale) uiScale = MinUiScale;
            if (uiScale > MaxUiScale) uiScale = MaxUiScale;
            if (captionSize < 0) captionSize = 0;
            if (captionSize > 2) captionSize = 2;
            if (cameraShakePercent < 0) cameraShakePercent = 0;
            if (cameraShakePercent > 100) cameraShakePercent = 100;
            if (vibrationPercent < 0) vibrationPercent = 0;
            if (vibrationPercent > 100) vibrationPercent = 100;
            if (colorVisionPreset < 0) colorVisionPreset = 0;
            if (colorVisionPreset > 3) colorVisionPreset = 3;
        }

        public void CopyFrom(AccessibilitySettings other)
        {
            if (other == null) return;
            version = other.version;
            rehearsalMode = other.rehearsalMode;
            reducedFlash = other.reducedFlash;
            reducedMotion = other.reducedMotion;
            reducedEffects = other.reducedEffects;
            highContrastPlayerOutline = other.highContrastPlayerOutline;
            highContrastFloorCues = other.highContrastFloorCues;
            projectileEdgeEnhancement = other.projectileEdgeEnhancement;
            captionsEnabled = other.captionsEnabled;
            captionAllBossCues = other.captionAllBossCues;
            captionSize = other.captionSize;
            uiScale = other.uiScale;
            screenEdgeBossIndicator = other.screenEdgeBossIndicator;
            perfectGuardTrainer = other.perfectGuardTrainer;
            cameraShakePercent = other.cameraShakePercent;
            rumbleEnabled = other.rumbleEnabled;
            vibrationPercent = other.vibrationPercent;
            toggleGuard = other.toggleGuard;
            toggleHardLock = other.toggleHardLock;
            colorVisionPreset = other.colorVisionPreset;
        }

        public AccessibilitySettings Clone()
        {
            AccessibilitySettings c = new AccessibilitySettings();
            c.CopyFrom(this);
            return c;
        }

        public string ToJson()
        {
            return JsonUtility.ToJson(this, false);
        }

        /// <summary>Never throws: null/empty/invalid JSON yields defaults; unknown keys are ignored; values are clamped.</summary>
        public static AccessibilitySettings FromJson(string json)
        {
            AccessibilitySettings s = new AccessibilitySettings();
            if (string.IsNullOrEmpty(json)) return s;
            try
            {
                JsonUtility.FromJsonOverwrite(json, s);
            }
            catch (Exception)
            {
                s = new AccessibilitySettings();
            }
            s.Clamp();
            return s;
        }
    }
}
