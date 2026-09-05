// Bellwrought.Input — control-scheme and glyph-family vocabularies (spec §12.1 "switch glyphs within 250 ms", §23.8 glyph family override).
namespace Bellwrought.Input
{
    public enum ControlSchemeKind : byte { None, KeyboardMouse, Gamepad }

    /// <summary>Settings value: Auto follows the detected pad; the others force a family (§23.8 Controls "glyph family override").</summary>
    public enum GlyphFamily : byte { Auto, Xbox, PlayStation, Nintendo, Generic }

    /// <summary>What the Input System reports the active gamepad to be (layout inheritance, never a plugin type reference).</summary>
    public enum GamepadFamily : byte { Unknown, Xbox, PlayStation, Nintendo }

    /// <summary>
    /// Pure device-activity tracker: the scheme changes the first time an action fires from a device of the other kind.
    /// Mouse position/delta noise never reaches it (the adapter only feeds button/stick activity), so a resting mouse cannot
    /// steal the glyphs from a pad (A6 §4.1).
    /// </summary>
    public sealed class DeviceSchemeTracker
    {
        public ControlSchemeKind Current { get; private set; }
        public GamepadFamily PadFamily { get; private set; }
        public int ChangeCount { get; private set; }

        public DeviceSchemeTracker(ControlSchemeKind initial)
        {
            Current = initial;
        }

        /// <summary>Returns true when the active scheme changed.</summary>
        public bool Observe(ControlSchemeKind observed, GamepadFamily family)
        {
            if (observed == ControlSchemeKind.None) return false;
            bool changed = observed != Current;
            if (observed == ControlSchemeKind.Gamepad && family != GamepadFamily.Unknown && family != PadFamily)
            {
                PadFamily = family;
                changed = true;
            }
            if (observed != Current) Current = observed;
            if (changed) ChangeCount++;
            return changed;
        }

        public static GlyphFamily ResolveFamily(GlyphFamily overrideFamily, GamepadFamily detected)
        {
            if (overrideFamily != GlyphFamily.Auto) return overrideFamily;
            switch (detected)
            {
                case GamepadFamily.PlayStation: return GlyphFamily.PlayStation;
                case GamepadFamily.Nintendo: return GlyphFamily.Nintendo;
                case GamepadFamily.Xbox: return GlyphFamily.Xbox;
                default: return GlyphFamily.Xbox; // Windows default (XInput); A6 §4.1
            }
        }

        public static string SchemeName(ControlSchemeKind kind)
        {
            return kind == ControlSchemeKind.Gamepad ? InputActionNames.SchemeGamepad : InputActionNames.SchemeKeyboardMouse;
        }
    }
}
