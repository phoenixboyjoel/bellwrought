// Bellwrought.Settings — the settings screen's model: every editable value as a list of legal STEPS.
//
// PLAYABLE_SPEC D3.3: the screen is "driven off ClampRanges() so the UI cannot offer an illegal value". This file is
// how that is true rather than asserted. Every option is a finite ordered set of choices built from SettingsRanges —
// the same constants ClampRanges() reads — and the screen can only ever move an index inside that set. The EditMode
// test walks every option, writes every index into a document, runs ClampRanges(), and fails if any value moved.
//
// Float steps are built by integer arithmetic (value = (minTimes + i) / inv) rather than by adding a float step in a
// loop, because 0.1f added fifty times is 5.0000005f, which is outside the range it was meant to stop at.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Settings
{
    public enum SettingsTab : byte { Display = 0, Camera = 1, Controls = 2, Audio = 3, Accessibility = 4 }

    /// <summary>One editable row: a label, an ordered set of legal choices, and how to read/write the document.</summary>
    public sealed class SettingsOption
    {
        public readonly string Label;
        /// <summary>What each index reads as on screen. Length is the number of steps and is always ≥ 1.</summary>
        public readonly string[] Choices;
        /// <summary>The index that matches a document (nearest step for a continuous value).</summary>
        public readonly Func<SettingsData, int> Read;
        /// <summary>Writes the value for an index into a document.</summary>
        public readonly Action<SettingsData, int> Write;
        /// <summary>
        /// True for the three values that resize or move the OS window (resolution, window mode, monitor). They are
        /// held as a draft and committed through SettingsService.Stage/ApplyStaged with a revert timeout, because a
        /// mode the monitor cannot show leaves the player unable to find the control that undoes it.
        /// </summary>
        public readonly bool StagesWindow;

        public SettingsOption(string label, string[] choices, Func<SettingsData, int> read, Action<SettingsData, int> write, bool stagesWindow = false)
        {
            Label = label;
            Choices = choices != null && choices.Length > 0 ? choices : new[] { "—" };
            Read = read;
            Write = write;
            StagesWindow = stagesWindow;
        }

        public int Count => Choices.Length;

        public int ClampIndex(int index)
        {
            if (index < 0) return 0;
            return index >= Choices.Length ? Choices.Length - 1 : index;
        }

        public int IndexIn(SettingsData data)
        {
            if (data == null || Read == null) return 0;
            return ClampIndex(Read(data));
        }

        public string TextIn(SettingsData data)
        {
            return Choices[IndexIn(data)];
        }

        public void Apply(SettingsData data, int index)
        {
            if (data == null || Write == null) return;
            Write(data, ClampIndex(index));
        }
    }

    /// <summary>The machine-dependent choices the table needs. Injected so tests are not at the mercy of the test runner's window.</summary>
    public interface ISettingsEnvironment
    {
        /// <summary>Selectable resolutions, largest first. The table always prepends "Desktop" (0×0).</summary>
        IList<Vector2Int> Resolutions { get; }
        /// <summary>Number of attached monitors (≥ 1).</summary>
        int MonitorCount { get; }
    }

    public sealed class UnitySettingsEnvironment : ISettingsEnvironment
    {
        private readonly List<Vector2Int> _resolutions = new List<Vector2Int>(16);
        private int _monitors = 1;

        public UnitySettingsEnvironment()
        {
            Refresh();
        }

        public IList<Vector2Int> Resolutions => _resolutions;
        public int MonitorCount => _monitors;

        public void Refresh()
        {
            _resolutions.Clear();
            Resolution[] all = Screen.resolutions;
            for (int i = all.Length - 1; i >= 0; i--)
            {
                Vector2Int v = new Vector2Int(all[i].width, all[i].height);
                if (!_resolutions.Contains(v)) _resolutions.Add(v);
            }
            if (_resolutions.Count == 0)
            {
                // -batchmode and the editor's headless import report no resolutions at all; offer the common ladder so
                // the row is never an empty control.
                _resolutions.AddRange(new[]
                {
                    new Vector2Int(3840, 2160), new Vector2Int(2560, 1440), new Vector2Int(1920, 1080),
                    new Vector2Int(1600, 900), new Vector2Int(1366, 768), new Vector2Int(1280, 720),
                });
            }
            List<DisplayInfo> displays = new List<DisplayInfo>(4);
            try { Screen.GetDisplayLayout(displays); } catch (Exception) { displays.Clear(); }
            _monitors = displays.Count > 0 ? displays.Count : 1;
        }
    }

    /// <summary>Fixed environment for tests and for the editor preview capture.</summary>
    public sealed class FixedSettingsEnvironment : ISettingsEnvironment
    {
        private readonly List<Vector2Int> _resolutions;
        private readonly int _monitors;

        public FixedSettingsEnvironment(int monitors, params Vector2Int[] resolutions)
        {
            _monitors = monitors < 1 ? 1 : monitors;
            _resolutions = new List<Vector2Int>(resolutions != null && resolutions.Length > 0
                ? resolutions
                : new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720) });
        }

        public IList<Vector2Int> Resolutions => _resolutions;
        public int MonitorCount => _monitors;
    }

    public static class SettingsOptionTable
    {
        public static readonly string[] TabNames = { "Display", "Camera", "Controls", "Audio", "Accessibility" };
        /// <summary>The widest tab, which is what the row pool has to be big enough for.</summary>
        public const int MaxRows = 13;

        public static SettingsSection SectionOf(SettingsTab tab)
        {
            switch (tab)
            {
                case SettingsTab.Display: return SettingsSection.Display;
                case SettingsTab.Camera: return SettingsSection.Camera;
                case SettingsTab.Controls: return SettingsSection.Controls;
                case SettingsTab.Audio: return SettingsSection.Audio;
                default: return SettingsSection.Accessibility;
            }
        }

        public static SettingsOption[] Build(SettingsTab tab, ISettingsEnvironment env)
        {
            if (env == null) env = new FixedSettingsEnvironment(1);
            switch (tab)
            {
                case SettingsTab.Display: return Display(env);
                case SettingsTab.Camera: return Camera();
                case SettingsTab.Controls: return Controls();
                case SettingsTab.Audio: return Audio();
                default: return Accessibility();
            }
        }

        // ---------------------------------------------------------------- tabs

        private static SettingsOption[] Display(ISettingsEnvironment env)
        {
            string[] modes = { "Borderless", "Exclusive fullscreen", "Windowed" }; // order matches SettingsRanges.WindowModes
            List<Vector2Int> res = new List<Vector2Int>(env.Resolutions.Count + 1);
            res.Add(new Vector2Int(0, 0));
            for (int i = 0; i < env.Resolutions.Count; i++) res.Add(env.Resolutions[i]);
            string[] resNames = new string[res.Count];
            resNames[0] = "Desktop";
            for (int i = 1; i < res.Count; i++) resNames[i] = res[i].x + " x " + res[i].y;

            int monitors = env.MonitorCount;
            string[] monitorNames = new string[monitors];
            for (int i = 0; i < monitors; i++) monitorNames[i] = "Monitor " + (i + 1);

            float[] renderScales = SettingsRanges.RenderScales;
            string[] renderScaleNames = new string[renderScales.Length];
            for (int i = 0; i < renderScales.Length; i++) renderScaleNames[i] = Mathf.RoundToInt(renderScales[i] * 100f) + "%";

            int[] caps = SettingsRanges.FrameCaps;
            string[] capNames = new string[caps.Length];
            capNames[0] = "Uncapped";
            for (int i = 1; i < caps.Length; i++) capNames[i] = caps[i] + " fps";

            return new[]
            {
                new SettingsOption("Window mode", modes,
                    d => SettingsRanges.IndexOf(SettingsRanges.WindowModes, d.display.windowMode),
                    (d, i) => d.display.windowMode = SettingsRanges.WindowModes[i], true),
                new SettingsOption("Resolution", resNames,
                    d => NearestResolution(res, d.display.resolutionWidth, d.display.resolutionHeight),
                    (d, i) => { d.display.resolutionWidth = res[i].x; d.display.resolutionHeight = res[i].y; }, true),
                new SettingsOption("Monitor", monitorNames,
                    d => Mathf.Clamp(d.display.monitorIndex, 0, monitorNames.Length - 1),
                    (d, i) => d.display.monitorIndex = i, true),
                Toggle("V-Sync", d => d.display.vsync, (d, v) => d.display.vsync = v),
                new SettingsOption("Frame cap", capNames,
                    d => SettingsRanges.NearestIndex(caps, d.display.frameCap),
                    (d, i) => d.display.frameCap = caps[i]),
                new SettingsOption("Quality preset", new[] { "Low", "Medium", "High" },
                    d => Mathf.Clamp(d.display.qualityPreset, SettingsRanges.QualityPresetMin, SettingsRanges.QualityPresetMax),
                    (d, i) => d.display.qualityPreset = i),
                new SettingsOption("Render scale", renderScaleNames,
                    d => SettingsRanges.NearestIndex(renderScales, d.display.renderScale),
                    (d, i) => d.display.renderScale = renderScales[i]),
                new SettingsOption("Anti-aliasing", new[] { "Off", "2x MSAA", "4x MSAA", "8x MSAA" },
                    d => Mathf.Clamp(d.display.antiAliasing, SettingsRanges.AntiAliasingMin, SettingsRanges.AntiAliasingMax),
                    (d, i) => d.display.antiAliasing = i),
                new SettingsOption("Shadows", new[] { "Off", "Low", "Medium", "High" },
                    d => Mathf.Clamp(d.display.shadowQuality, SettingsRanges.ShadowQualityMin, SettingsRanges.ShadowQualityMax),
                    (d, i) => d.display.shadowQuality = i),
                Toggle("Ambient occlusion", d => d.display.ambientOcclusion, (d, v) => d.display.ambientOcclusion = v),
                new SettingsOption("Outline quality", new[] { "Off", "Low", "High" },
                    d => Mathf.Clamp(d.display.outlineQuality, SettingsRanges.OutlineQualityMin, SettingsRanges.OutlineQualityMax),
                    (d, i) => d.display.outlineQuality = i),
                new SettingsOption("Effects density", new[] { "Reduced", "Normal", "Full" },
                    d => Mathf.Clamp(d.display.effectsDensity, SettingsRanges.EffectsDensityMin, SettingsRanges.EffectsDensityMax),
                    (d, i) => d.display.effectsDensity = i),
            };
        }

        private static SettingsOption[] Camera()
        {
            float[] sens = Steps(SettingsRanges.MouseSensitivityMin, SettingsRanges.MouseSensitivityMax, 10);
            float[] unit = Steps(0f, 1f, 20);
            float[] marker = Steps(SettingsRanges.LockOnMarkerScaleMin, SettingsRanges.LockOnMarkerScaleMax, 20);
            return new[]
            {
                Float("Mouse sensitivity", sens, "0.0", d => d.camera.mouseSensitivity, (d, v) => d.camera.mouseSensitivity = v),
                Float("Stick sensitivity X", sens, "0.0", d => d.camera.controllerSensitivityX, (d, v) => d.camera.controllerSensitivityX = v),
                Float("Stick sensitivity Y", sens, "0.0", d => d.camera.controllerSensitivityY, (d, v) => d.camera.controllerSensitivityY = v),
                Toggle("Invert horizontal", d => d.camera.invertX, (d, v) => d.camera.invertX = v),
                Toggle("Invert vertical", d => d.camera.invertY, (d, v) => d.camera.invertY = v),
                Toggle("Auto-recenter in combat", d => d.camera.autoRecenter, (d, v) => d.camera.autoRecenter = v),
                Percent("Camera shake", d => d.camera.cameraShakePercent, (d, v) => d.camera.cameraShakePercent = v),
                Float("Aim lead", unit, "0.00", d => d.camera.aimLead, (d, v) => d.camera.aimLead = v),
                Float("Boss framing", unit, "0.00", d => d.camera.bossFramingIntensity, (d, v) => d.camera.bossFramingIntensity = v),
                Float("Soft lock strength", unit, "0.00", d => d.camera.softLockStrength, (d, v) => d.camera.softLockStrength = v),
                Float("Lock-on marker size", marker, "0.00", d => d.camera.lockOnMarkerScale, (d, v) => d.camera.lockOnMarkerScale = v),
            };
        }

        private static SettingsOption[] Controls()
        {
            // 1/200 rather than 1/100: the A6 defaults are 0.125 and 0.925, which are not on a 0.01 grid, and a
            // settings screen whose "unchanged" position is not the default is a screen that lies.
            float[] dzMin = Steps(SettingsRanges.StickDeadZoneMinLow, SettingsRanges.StickDeadZoneMinHigh, 200);
            float[] dzMax = Steps(SettingsRanges.StickDeadZoneMaxLow, SettingsRanges.StickDeadZoneMaxHigh, 200);
            float[] response = Steps(SettingsRanges.StickResponseExponentMin, SettingsRanges.StickResponseExponentMax, 10);
            float[] aimStick = Steps(SettingsRanges.AimStickThresholdMin, SettingsRanges.AimStickThresholdMax, 100);
            float[] deadband = Steps(SettingsRanges.MouseAimDeadbandMin, SettingsRanges.MouseAimDeadbandMax, 20);
            string[] glyphNames = { "Automatic", "Xbox", "PlayStation", "Nintendo", "Generic" }; // order matches SettingsRanges.GlyphFamilies
            return new[]
            {
                new SettingsOption("Guard", new[] { "Hold", "Toggle" },
                    d => d.controls.guardToggle ? 1 : 0, (d, i) => d.controls.guardToggle = i == 1),
                new SettingsOption("Hard lock", new[] { "Hold", "Toggle" },
                    d => d.controls.hardLockToggle ? 1 : 0, (d, i) => d.controls.hardLockToggle = i == 1),
                Float("Stick dead zone (inner)", dzMin, "0.000", d => d.controls.stickDeadZoneMin, (d, v) => d.controls.stickDeadZoneMin = v),
                Float("Stick dead zone (outer)", dzMax, "0.000", d => d.controls.stickDeadZoneMax, (d, v) => d.controls.stickDeadZoneMax = v),
                Float("Stick response", response, "0.0", d => d.controls.stickResponseExponent, (d, v) => d.controls.stickResponseExponent = v),
                Float("Aim stick threshold", aimStick, "0.00", d => d.controls.aimStickThreshold, (d, v) => d.controls.aimStickThreshold = v),
                Float("Mouse aim deadband", deadband, "0.00", d => d.controls.mouseAimDeadbandMetres, (d, v) => d.controls.mouseAimDeadbandMetres = v),
                Percent("Vibration", d => d.controls.vibrationPercent, (d, v) => d.controls.vibrationPercent = v),
                new SettingsOption("Button glyphs", glyphNames,
                    d => SettingsRanges.IndexOf(SettingsRanges.GlyphFamilies, d.controls.glyphFamilyOverride),
                    (d, i) => d.controls.glyphFamilyOverride = SettingsRanges.GlyphFamilies[i]),
            };
        }

        private static SettingsOption[] Audio()
        {
            float[] vol = Steps(SettingsRanges.VolumeMin, SettingsRanges.VolumeMax, 20);
            return new[]
            {
                Volume("Master", vol, d => d.audio.master, (d, v) => d.audio.master = v),
                Volume("Music", vol, d => d.audio.music, (d, v) => d.audio.music = v),
                Volume("Ambience", vol, d => d.audio.ambience, (d, v) => d.audio.ambience = v),
                Volume("Effects", vol, d => d.audio.sfx, (d, v) => d.audio.sfx = v),
                Volume("Telegraph cues", vol, d => d.audio.telegraphCues, (d, v) => d.audio.telegraphCues = v),
                Volume("Interface", vol, d => d.audio.ui, (d, v) => d.audio.ui = v),
                new SettingsOption("Dynamic range", new[] { "Normal", "Night", "Loud room" },
                    d => SettingsRanges.IndexOf(SettingsRanges.DynamicRanges, d.audio.dynamicRange),
                    (d, i) => d.audio.dynamicRange = SettingsRanges.DynamicRanges[i]),
                Toggle("Mono mix", d => d.audio.mono, (d, v) => d.audio.mono = v),
            };
        }

        private static SettingsOption[] Accessibility()
        {
            float[] uiScale = Steps(SettingsRanges.UiScaleMin, SettingsRanges.UiScaleMax, 20);
            string[] uiScaleNames = new string[uiScale.Length];
            for (int i = 0; i < uiScale.Length; i++) uiScaleNames[i] = Mathf.RoundToInt(uiScale[i] * 100f) + "%";
            return new[]
            {
                Toggle("Subtitles", d => d.accessibility.subtitles, (d, v) => d.accessibility.subtitles = v),
                Toggle("Caption every boss cue", d => d.accessibility.subtitleAllBossCues, (d, v) => d.accessibility.subtitleAllBossCues = v),
                new SettingsOption("Subtitle size", new[] { "Small", "Medium", "Large" },
                    d => Mathf.Clamp(d.accessibility.subtitleSize, SettingsRanges.SubtitleSizeMin, SettingsRanges.SubtitleSizeMax),
                    (d, i) => d.accessibility.subtitleSize = i),
                new SettingsOption("Interface scale", uiScaleNames,
                    d => SettingsRanges.NearestIndex(uiScale, d.accessibility.uiScale),
                    (d, i) => d.accessibility.uiScale = uiScale[i]),
                Toggle("Reduced motion", d => d.accessibility.reducedMotion, (d, v) => d.accessibility.reducedMotion = v),
                Toggle("Reduced flashing", d => d.accessibility.reducedFlash, (d, v) => d.accessibility.reducedFlash = v),
                Toggle("High-contrast outline", d => d.accessibility.highContrastPlayerOutline, (d, v) => d.accessibility.highContrastPlayerOutline = v),
                Toggle("High-contrast floor cues", d => d.accessibility.highContrastFloorCues, (d, v) => d.accessibility.highContrastFloorCues = v),
                Toggle("Projectile edges", d => d.accessibility.projectileEdgeEnhancement, (d, v) => d.accessibility.projectileEdgeEnhancement = v),
                Toggle("Screen-edge boss marker", d => d.accessibility.screenEdgeBossIndicator, (d, v) => d.accessibility.screenEdgeBossIndicator = v),
                new SettingsOption("Colour vision", new[] { "Default", "Deuteranopia", "Protanopia", "Tritanopia" },
                    d => SettingsRanges.IndexOf(SettingsRanges.ColorPresets, d.accessibility.colorPreset),
                    (d, i) => d.accessibility.colorPreset = SettingsRanges.ColorPresets[i]),
                Toggle("Rehearsal mode", d => d.accessibility.rehearsalMode, (d, v) => d.accessibility.rehearsalMode = v),
                Toggle("Perfect-guard trainer", d => d.accessibility.perfectGuardTrainer, (d, v) => d.accessibility.perfectGuardTrainer = v),
            };
        }

        // ---------------------------------------------------------------- builders

        private static SettingsOption Toggle(string label, Func<SettingsData, bool> read, Action<SettingsData, bool> write)
        {
            return new SettingsOption(label, new[] { "Off", "On" }, d => read(d) ? 1 : 0, (d, i) => write(d, i == 1));
        }

        private static SettingsOption Float(string label, float[] steps, string format, Func<SettingsData, float> read, Action<SettingsData, float> write)
        {
            string[] names = new string[steps.Length];
            for (int i = 0; i < steps.Length; i++) names[i] = steps[i].ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            return new SettingsOption(label, names,
                d => SettingsRanges.NearestIndex(steps, read(d)),
                (d, i) => write(d, steps[i]));
        }

        private static SettingsOption Volume(string label, float[] steps, Func<SettingsData, float> read, Action<SettingsData, float> write)
        {
            string[] names = new string[steps.Length];
            for (int i = 0; i < steps.Length; i++) names[i] = Mathf.RoundToInt(steps[i] * 100f) + "%";
            return new SettingsOption(label, names,
                d => SettingsRanges.NearestIndex(steps, read(d)),
                (d, i) => write(d, steps[i]));
        }

        private static SettingsOption Percent(string label, Func<SettingsData, int> read, Action<SettingsData, int> write)
        {
            string[] names = new string[21];
            int[] values = new int[21];
            for (int i = 0; i < 21; i++) { values[i] = i * 5; names[i] = values[i] + "%"; }
            return new SettingsOption(label, names,
                d => SettingsRanges.NearestIndex(values, read(d)),
                (d, i) => write(d, values[i]));
        }

        /// <summary>
        /// The legal values between min and max at 1/<paramref name="inverseStep"/> apart, built with integers so no
        /// step can land outside the range through float accumulation.
        /// </summary>
        public static float[] Steps(float min, float max, int inverseStep)
        {
            if (inverseStep < 1) inverseStep = 1;
            int lo = Mathf.RoundToInt(min * inverseStep);
            int hi = Mathf.RoundToInt(max * inverseStep);
            if (hi < lo) hi = lo;
            float[] values = new float[hi - lo + 1];
            for (int i = 0; i < values.Length; i++) values[i] = (lo + i) / (float)inverseStep;
            return values;
        }

        private static int NearestResolution(List<Vector2Int> res, int width, int height)
        {
            if (width <= 0 || height <= 0) return 0;
            for (int i = 1; i < res.Count; i++) if (res[i].x == width && res[i].y == height) return i;
            // Not on this machine's ladder (a settings file carried over from another monitor): show the closest.
            int best = 0;
            long bestDelta = long.MaxValue;
            for (int i = 1; i < res.Count; i++)
            {
                long dw = res[i].x - width, dh = res[i].y - height;
                long delta = dw * dw + dh * dh;
                if (delta < bestDelta) { bestDelta = delta; best = i; }
            }
            return best;
        }
    }
}
