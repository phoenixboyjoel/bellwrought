// Bellwrought.Settings — the pure translation from Core's settings document into what each subsystem actually reads.
//
// Everything here is static, allocation-light and Unity-API-free apart from Mathf, so an EditMode test can assert
// "this document produces that mixer gain / that accessibility block / that display plan" without a screen, a scene or
// a player. The MonoBehaviour that performs the translation (SettingsRuntime) has no arithmetic of its own.
//
// The three destinations:
//   * display  → DisplayPlan, executed by IDisplayBackend (Screen / QualitySettings / the URP asset).
//   * audio    → AudioRouter.SetUserVolume per bus + SetMono. There is no AudioMixer asset in this project (AudioRouter's
//                own header records why: Unity exposes no public creation API for one), so the "exposed parameter" a
//                settings screen would normally drive is AudioRouter's per-bus user gain. Nine buses, six sliders: the
//                sfx slider carries Player/Boss/Weapons/Impacts, which are the spec's four effect groups.
//   * accessibility → Presentation.AccessibilitySettings, which UiScaleApplier, CaptionLine, HighContrastOutlineHook
//                and VfxPoolService already subscribe to. Nothing new had to be written on the consuming side.
using Bellwrought.Core;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Settings
{
    public static class SettingsMapping
    {
        /// <summary>The buses the "sfx" slider governs (the spec's effect groups; Telegraphs and UI have their own sliders).</summary>
        public static readonly AudioBus[] SfxBuses = { AudioBus.Player, AudioBus.Boss, AudioBus.Weapons, AudioBus.Impacts };

        // ---------------------------------------------------------------- accessibility

        /// <summary>
        /// Projects the document's accessibility block (plus the two fields that live in other sections — camera shake
        /// and vibration — and effectsDensity) onto Presentation's block. This is the whole of "one owner": the
        /// Presentation type stops being a second store and becomes a view.
        /// </summary>
        public static AccessibilitySettings ToPresentation(SettingsData data)
        {
            AccessibilitySettings a = new AccessibilitySettings();
            if (data == null) { a.Clamp(); return a; }
            data.NormalizeSections();
            SettingsData.AccessibilitySettings s = data.accessibility;
            a.version = AccessibilitySettings.CurrentVersion;
            a.rehearsalMode = s.rehearsalMode;
            a.reducedFlash = s.reducedFlash;
            a.reducedMotion = s.reducedMotion;
            a.reducedEffects = data.display.effectsDensity <= 0;   // "effects density: low" IS "reduced effects"
            a.highContrastPlayerOutline = s.highContrastPlayerOutline;
            a.highContrastFloorCues = s.highContrastFloorCues;
            a.projectileEdgeEnhancement = s.projectileEdgeEnhancement;
            a.captionsEnabled = s.subtitles;
            a.captionAllBossCues = s.subtitleAllBossCues;
            a.captionSize = s.subtitleSize;
            a.uiScale = s.uiScale;
            a.screenEdgeBossIndicator = s.screenEdgeBossIndicator;
            a.perfectGuardTrainer = s.perfectGuardTrainer;
            a.cameraShakePercent = data.camera.cameraShakePercent;
            a.vibrationPercent = data.controls.vibrationPercent;
            a.rumbleEnabled = data.controls.vibrationPercent > 0;
            a.toggleGuard = data.controls.guardToggle;
            a.toggleHardLock = data.controls.hardLockToggle;
            a.colorVisionPreset = ColorPresetToIndex(s.colorPreset);
            a.Clamp();
            return a;
        }

        /// <summary>
        /// The reverse: an accessibility block edited in-game (AccessibilityService's setters, the diagnostics overlay)
        /// written back into the document. Only the fields the document actually owns move; reducedEffects lands on
        /// display.effectsDensity, which is where "reduced effects" lives in Core's schema.
        /// </summary>
        public static void WriteBack(AccessibilitySettings a, SettingsData into)
        {
            if (a == null || into == null) return;
            into.NormalizeSections();
            SettingsData.AccessibilitySettings s = into.accessibility;
            s.rehearsalMode = a.rehearsalMode;
            s.reducedFlash = a.reducedFlash;
            s.reducedMotion = a.reducedMotion;
            s.highContrastPlayerOutline = a.highContrastPlayerOutline;
            s.highContrastFloorCues = a.highContrastFloorCues;
            s.projectileEdgeEnhancement = a.projectileEdgeEnhancement;
            s.subtitles = a.captionsEnabled;
            s.subtitleAllBossCues = a.captionAllBossCues;
            s.subtitleSize = a.captionSize;
            s.uiScale = a.uiScale;
            s.screenEdgeBossIndicator = a.screenEdgeBossIndicator;
            s.perfectGuardTrainer = a.perfectGuardTrainer;
            s.colorPreset = ColorPresetFromIndex(a.colorVisionPreset);
            into.camera.cameraShakePercent = a.cameraShakePercent;
            into.controls.vibrationPercent = a.rumbleEnabled ? a.vibrationPercent : 0;
            into.controls.guardToggle = a.toggleGuard;
            into.controls.hardLockToggle = a.toggleHardLock;
            if (a.reducedEffects) into.display.effectsDensity = 0;
            else if (into.display.effectsDensity == 0) into.display.effectsDensity = 1;
            into.ClampRanges();
        }

        /// <summary>Core's colour-preset string → Presentation's index (0 none, 1 protanopia, 2 deuteranopia, 3 tritanopia).</summary>
        public static int ColorPresetToIndex(string preset)
        {
            switch (SettingsRanges.Normalize(SettingsRanges.ColorPresets, preset))
            {
                case "protanopia": return 1;
                case "deuteranopia": return 2;
                case "tritanopia": return 3;
                default: return 0;
            }
        }

        public static string ColorPresetFromIndex(int index)
        {
            switch (index)
            {
                case 1: return "protanopia";
                case 2: return "deuteranopia";
                case 3: return "tritanopia";
                default: return "default";
            }
        }

        // ---------------------------------------------------------------- audio

        /// <summary>The 0..1 user slider for one bus, before the dynamic-range trim.</summary>
        public static float BusSlider(SettingsData.AudioSettings audio, AudioBus bus)
        {
            if (audio == null) return 1f;
            switch (bus)
            {
                case AudioBus.Master: return audio.master;
                case AudioBus.Music: return audio.music;
                case AudioBus.Ambience: return audio.ambience;
                case AudioBus.Telegraphs: return audio.telegraphCues;
                case AudioBus.UI: return audio.ui;
                case AudioBus.Player:
                case AudioBus.Boss:
                case AudioBus.Weapons:
                case AudioBus.Impacts: return audio.sfx;
                default: return 1f;
            }
        }

        /// <summary>
        /// Dynamic range as a per-bus dB trim, in the absence of a real compressor. "night" pulls the loud buses down
        /// and lifts the informative ones so the gap between a footstep and a Break narrows; "loud" does the opposite;
        /// "normal" is zero everywhere. This is an approximation of §23.8's dynamic-range control and is documented as
        /// one — it is a static trim, not compression, and it is measurable (the bus gains move).
        /// </summary>
        public static float DynamicRangeTrimDb(string dynamicRange, AudioBus bus)
        {
            switch (SettingsRanges.Normalize(SettingsRanges.DynamicRanges, dynamicRange))
            {
                case "night":
                    if (bus == AudioBus.Impacts || bus == AudioBus.Weapons) return -5f;
                    if (bus == AudioBus.Boss) return -3f;
                    if (bus == AudioBus.Music || bus == AudioBus.Ambience) return -2f;
                    if (bus == AudioBus.Telegraphs || bus == AudioBus.UI) return 2f;
                    return 0f;
                case "loud":
                    if (bus == AudioBus.Impacts || bus == AudioBus.Weapons) return 2f;
                    if (bus == AudioBus.Ambience) return -1f;
                    return 0f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// The final user gain for a bus, in dB: the slider through AudioRouter's own musical curve, plus the dynamic
        /// range trim. Silence stays silence — a trim must never lift a muted bus off the floor.
        /// </summary>
        public static float BusUserDb(SettingsData.AudioSettings audio, AudioBus bus)
        {
            float slider = BusSlider(audio, bus);
            float db = AudioMixMath.SliderToDb(slider);
            if (db <= AudioBuses.SilentDb) return AudioBuses.SilentDb;
            return db + DynamicRangeTrimDb(audio != null ? audio.dynamicRange : null, bus);
        }

        /// <summary>
        /// The 0..1 value handed to <see cref="AudioRouter.SetUserVolume"/> so the router's own SliderToDb lands on
        /// <see cref="BusUserDb"/>. Inverting the curve here keeps the router's public surface unchanged.
        /// </summary>
        public static float BusRouterSlider(SettingsData.AudioSettings audio, AudioBus bus)
        {
            float db = BusUserDb(audio, bus);
            if (db <= AudioBuses.SilentDb) return 0f;
            if (db >= 0f) return 1f;
            // SliderToDb(x) = LinearToDb(x*x) = 40*log10(x)  →  x = 10^(db/40)
            return Mathf.Clamp01(Mathf.Pow(10f, db / 40f));
        }

        /// <summary>Applies every bus volume and the mono switch to one router. Returns the number of buses written.</summary>
        public static int ApplyAudio(AudioRouter router, SettingsData data)
        {
            if (router == null || data == null) return 0;
            data.NormalizeSections();
            for (int b = 0; b < AudioBuses.Count; b++)
                router.SetUserVolume((AudioBus)b, BusRouterSlider(data.audio, (AudioBus)b));
            router.SetMono(data.audio.mono);
            return AudioBuses.Count;
        }
    }
}
