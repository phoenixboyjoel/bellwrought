// Bellwrought.Settings — "what the display block means", separated from "who pokes Unity with it".
//
// DisplayPlan is a pure value computed from the document; IDisplayBackend performs it. The split exists for one
// concrete reason: Screen.SetResolution and QualitySettings are global side effects that an EditMode test must not
// trigger and -batchmode cannot honour, so the assertion "vsync off + a 120 cap produces vSyncCount 0 and
// targetFrameRate 120" is made against the plan, and the backend is proved separately by a recording fake.
//
// The project has exactly two quality levels (ProjectSettings/QualitySettings.asset: Mobile, PC) and the document has
// three presets. QualityLevel maps 0→0 and 1,2→the top level, which is stated here rather than hidden: a "Medium" and
// a "High" preset select the same Unity quality level, and differ only in the URP knobs below it.
using System;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Settings
{
    public readonly struct DisplayPlan : IEquatable<DisplayPlan>
    {
        /// <summary>0 when the document asks for the desktop resolution.</summary>
        public readonly int Width;
        public readonly int Height;
        public readonly FullScreenMode Mode;
        public readonly int MonitorIndex;
        /// <summary>QualitySettings.vSyncCount.</summary>
        public readonly int VSyncCount;
        /// <summary>Application.targetFrameRate (-1 = uncapped).</summary>
        public readonly int TargetFrameRate;
        /// <summary>Index into QualitySettings, already clamped to the levels this project actually has.</summary>
        public readonly int QualityLevel;
        public readonly float RenderScale;
        /// <summary>URP msaaSampleCount: 1, 2, 4 or 8.</summary>
        public readonly int MsaaSampleCount;
        /// <summary>URP shadowDistance in metres.</summary>
        public readonly float ShadowDistance;

        public DisplayPlan(int width, int height, FullScreenMode mode, int monitorIndex, int vSyncCount,
            int targetFrameRate, int qualityLevel, float renderScale, int msaaSampleCount, float shadowDistance)
        {
            Width = width;
            Height = height;
            Mode = mode;
            MonitorIndex = monitorIndex;
            VSyncCount = vSyncCount;
            TargetFrameRate = targetFrameRate;
            QualityLevel = qualityLevel;
            RenderScale = renderScale;
            MsaaSampleCount = msaaSampleCount;
            ShadowDistance = shadowDistance;
        }

        /// <summary>Shadow distance per preset (0 off → the minimum URP accepts, 3 = the authored arena depth).</summary>
        public static readonly float[] ShadowDistances = { 10f, 25f, 45f, 70f };

        /// <summary>Window-mode string → Unity's mode. Unknown strings normalise to borderless via SettingsRanges.</summary>
        public static FullScreenMode ModeFor(string windowMode)
        {
            switch (SettingsRanges.Normalize(SettingsRanges.WindowModes, windowMode))
            {
                case "fullscreen": return FullScreenMode.ExclusiveFullScreen;
                case "windowed": return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;   // "borderless"
            }
        }

        public static string WindowModeFor(FullScreenMode mode)
        {
            switch (mode)
            {
                case FullScreenMode.ExclusiveFullScreen: return "fullscreen";
                case FullScreenMode.Windowed: return "windowed";
                default: return "borderless";
            }
        }

        /// <summary>antiAliasing 0..3 → MSAA sample count 1/2/4/8 (URP's msaaSampleCount vocabulary).</summary>
        public static int MsaaFor(int antiAliasing)
        {
            switch (antiAliasing)
            {
                case 1: return 2;
                case 2: return 4;
                case 3: return 8;
                default: return 1;
            }
        }

        /// <summary>
        /// Builds the plan. <paramref name="qualityLevelCount"/> is QualitySettings.count, passed in so the function
        /// stays pure and a test can prove the two-level clamp without depending on the project's asset.
        /// </summary>
        public static DisplayPlan From(SettingsData data, int qualityLevelCount)
        {
            if (data == null) data = SettingsService.CreateDefaults();
            data.NormalizeSections();
            SettingsData.DisplaySettings d = data.display;
            int preset = Mathf.Clamp(d.qualityPreset, SettingsRanges.QualityPresetMin, SettingsRanges.QualityPresetMax);
            int levels = qualityLevelCount < 1 ? 1 : qualityLevelCount;
            int level = preset < levels ? preset : levels - 1;
            int shadows = Mathf.Clamp(d.shadowQuality, SettingsRanges.ShadowQualityMin, SettingsRanges.ShadowQualityMax);
            return new DisplayPlan(
                d.resolutionWidth,
                d.resolutionHeight,
                ModeFor(d.windowMode),
                d.monitorIndex < 0 ? 0 : d.monitorIndex,
                d.vsync ? 1 : 0,
                d.frameCap <= 0 ? -1 : d.frameCap,
                level,
                Mathf.Clamp(d.renderScale, SettingsRanges.RenderScaleMin, SettingsRanges.RenderScaleMax),
                MsaaFor(Mathf.Clamp(d.antiAliasing, SettingsRanges.AntiAliasingMin, SettingsRanges.AntiAliasingMax)),
                ShadowDistances[shadows]);
        }

        /// <summary>
        /// True when the two plans differ in a way that resizes or moves the OS window. Only these need the staged
        /// apply/revert dance; vsync, frame cap, quality and render scale are reversible by looking at the screen.
        /// </summary>
        public bool WindowDiffers(DisplayPlan other)
        {
            return Width != other.Width || Height != other.Height || Mode != other.Mode || MonitorIndex != other.MonitorIndex;
        }

        public bool Equals(DisplayPlan other)
        {
            return Width == other.Width && Height == other.Height && Mode == other.Mode && MonitorIndex == other.MonitorIndex
                && VSyncCount == other.VSyncCount && TargetFrameRate == other.TargetFrameRate && QualityLevel == other.QualityLevel
                && RenderScale == other.RenderScale && MsaaSampleCount == other.MsaaSampleCount && ShadowDistance == other.ShadowDistance;
        }

        public override bool Equals(object obj) { return obj is DisplayPlan && Equals((DisplayPlan)obj); }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = Width;
                h = h * 397 ^ Height;
                h = h * 397 ^ (int)Mode;
                h = h * 397 ^ MonitorIndex;
                h = h * 397 ^ VSyncCount;
                h = h * 397 ^ TargetFrameRate;
                h = h * 397 ^ QualityLevel;
                h = h * 397 ^ RenderScale.GetHashCode();
                h = h * 397 ^ MsaaSampleCount;
                h = h * 397 ^ ShadowDistance.GetHashCode();
                return h;
            }
        }

        public override string ToString()
        {
            return (Width > 0 ? Width + "x" + Height : "desktop") + " " + WindowModeFor(Mode) + " monitor " + MonitorIndex
                + " vsync " + VSyncCount + " cap " + TargetFrameRate + " quality " + QualityLevel
                + " renderScale " + RenderScale.ToString("0.00") + " msaa " + MsaaSampleCount + " shadowDistance " + ShadowDistance.ToString("0");
        }
    }
}
