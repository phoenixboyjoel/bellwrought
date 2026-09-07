// Bellwrought.Hub — §14.2 station 7: "Settings and accessibility alcove — represented diegetically but opens a plain
// usable menu." The alcove is here, it is diegetic, and it reads the LIVE SettingsService document (Core's real
// settings truth, already loaded by GameFlow) page by page. What it is NOT is an editable menu screen: menus are uGUI
// screens under Scripts/UI, which this agent does not own (§15 / front-end pass §23.5). Rather than fake one, the plate
// says the readout is read-only and names what is missing. Interact turns the page.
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

        public override string StatusLine
        {
            get
            {
                SettingsData s = Settings();
                if (s == null) return "READ-ONLY — no SettingsService (Bootstrap is not loaded). The editable menu screen is not built yet.";
                return "READ-ONLY (the editable menu screen is not built yet).  " + s_pageNames[_page] + ": " + Page(s, _page);
            }
        }

        public override string PromptLine => CanInteract ? "Next page — " + s_pageNames[(_page + 1) % PageCount] : "";
        public override bool CanInteract => Settings() != null;

        public override void Interact()
        {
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
