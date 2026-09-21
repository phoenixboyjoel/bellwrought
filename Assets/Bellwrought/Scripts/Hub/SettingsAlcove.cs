// Bellwrought.Hub — §14.2 station 7: "Settings and accessibility alcove — represented diegetically but opens a plain
// usable menu."
//
// It now does exactly that. Until Wave D there was no editable menu screen at all, so the plate said so in its own
// status line ("READ-ONLY (the editable menu screen is not built yet)") rather than pretending. D3 built the screen,
// so the plate reads the live document as a summary and Interact opens the real thing.
//
// The alcove reaches the screen through Bellwrought.Core's SettingsScreenLink, not through the menu assembly: Hub's
// allowed reference set (SHARED_CONTRACTS §9) contains neither Bellwrought.Menus nor Bellwrought.Settings, and a
// composition layer must not depend on another composition layer. If nothing has registered an opener — Bootstrap not
// loaded, the hub scene opened on its own — the alcove degrades to the readout it always was and says which.
using Bellwrought.Core;

namespace Bellwrought.Hub
{
    public sealed class SettingsAlcove : HubStation
    {
        private const int PageCount = 5;
        private static readonly string[] s_pageNames = { "Display", "Camera", "Controls", "Audio", "Accessibility" };

        private int _page;

        public override StationKind Kind => StationKind.SettingsAlcove;
        public override string Title => "Settings and Accessibility";

        /// <summary>True when the editable screen can actually be opened from here.</summary>
        public bool CanOpenScreen => SettingsScreenLink.IsAvailable && Settings() != null;

        public override string StatusLine
        {
            get
            {
                SettingsData s = Settings();
                if (s == null) return "No SettingsService (Bootstrap is not loaded); nothing to show and nothing to open.";
                string prefix = SettingsScreenLink.IsAvailable ? "" : "Readout only (no menu stack in this session).  ";
                return prefix + s_pageNames[_page] + ": " + Page(s, _page);
            }
        }

        public override string PromptLine
        {
            get
            {
                if (!CanInteract) return "";
                return CanOpenScreen ? "Open settings" : "Next page — " + s_pageNames[(_page + 1) % PageCount];
            }
        }

        public override bool CanInteract => Settings() != null;

        public override void Interact()
        {
            if (CanOpenScreen && SettingsScreenLink.TryOpen())
            {
                Raise();
                return;
            }
            // No screen in this session: the plate stays a page-turning readout rather than a dead prop.
            _page = (_page + 1) % PageCount;
            Raise();
        }

        private SettingsData Settings()
        {
            GameFlow flow = GameFlow.Current;
            if (flow == null) return null;
            SettingsService service = flow.Settings;
            return service != null ? service.Current : null;
        }

        private static string Page(SettingsData s, int page)
        {
            s.NormalizeSections();
            switch (page)
            {
                case 0:
                    return s.display.windowMode
                        + (s.display.resolutionWidth > 0 ? "  " + s.display.resolutionWidth + "x" + s.display.resolutionHeight : "  desktop")
                        + "   vsync " + OnOff(s.display.vsync)
                        + "   cap " + (s.display.frameCap == 0 ? "none" : s.display.frameCap.ToString())
                        + "   quality " + s.display.qualityPreset
                        + "   render scale " + s.display.renderScale.ToString("0.00");
                case 1:
                    return "mouse " + s.camera.mouseSensitivity.ToString("0.00")
                        + "   stick " + s.camera.controllerSensitivityX.ToString("0.00") + "/" + s.camera.controllerSensitivityY.ToString("0.00")
                        + "   invert " + OnOff(s.camera.invertX) + "/" + OnOff(s.camera.invertY)
                        + "   shake " + s.camera.cameraShakePercent + "%";
                case 2:
                    return "guard " + (s.controls.guardToggle ? "toggle" : "hold")
                        + "   hard lock " + (s.controls.hardLockToggle ? "toggle" : "hold")
                        + "   dead zone " + s.controls.stickDeadZoneMin.ToString("0.000") + "-" + s.controls.stickDeadZoneMax.ToString("0.000")
                        + "   vibration " + s.controls.vibrationPercent + "%"
                        + "   glyphs " + s.controls.glyphFamilyOverride
                        + "   rebinds " + (s.controls.bindingOverridesJson.Length > 0 ? "custom" : "default");
                case 3:
                    return "master " + Pct(s.audio.master) + "   music " + Pct(s.audio.music) + "   sfx " + Pct(s.audio.sfx)
                        + "   cues " + Pct(s.audio.telegraphCues) + "   range " + s.audio.dynamicRange
                        + "   mono " + OnOff(s.audio.mono);
                default:
                    return "subtitles " + OnOff(s.accessibility.subtitles) + " (size " + s.accessibility.subtitleSize + ")"
                        + "   player outline " + OnOff(s.accessibility.highContrastPlayerOutline)
                        + "   floor cues " + OnOff(s.accessibility.highContrastFloorCues)
                        + "   reduced flash " + OnOff(s.accessibility.reducedFlash)
                        + "   reduced motion " + OnOff(s.accessibility.reducedMotion)
                        + "   colour " + s.accessibility.colorPreset
                        + "   UI scale " + s.accessibility.uiScale.ToString("0.00");
            }
        }

        private static string OnOff(bool b) { return b ? "on" : "off"; }
        private static string Pct(float v) { return ((int)(v * 100f + 0.5f)) + "%"; }
    }
}
