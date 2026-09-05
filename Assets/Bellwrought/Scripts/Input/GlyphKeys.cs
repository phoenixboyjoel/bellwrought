// Bellwrought.Input — binding path → glyph key (pure). The UI (Bellwrought.Presentation) resolves keys to sprites.
// Key grammar: "<family>/<control>" e.g. "xbox/rb", "ps/r1", "switch/r", "pad/right_shoulder", "kbm/space", "kbm/mouse_left".
using System;

namespace Bellwrought.Input
{
    public static class GlyphKeys
    {
        public const string Unknown = "unknown";

        /// <summary>Glyph key for an effective binding path under the given family (Gamepad paths) or "kbm" (Keyboard/Mouse paths).</summary>
        public static string ForPath(string effectivePath, GlyphFamily family)
        {
            if (string.IsNullOrEmpty(effectivePath)) return Unknown;
            string device;
            string control;
            if (!SplitPath(effectivePath, out device, out control)) return Unknown;
            switch (device)
            {
                case "Keyboard": return "kbm/" + ToSnake(control);
                case "Mouse":
                case "Pointer": return "kbm/mouse_" + MouseName(control);
                case "Gamepad":
                case "XInputController":
                case "DualShockGamepad":
                case "SwitchProControllerHID": return PadKey(control, family);
                default: return ToSnake(device) + "/" + ToSnake(control);
            }
        }

        /// <summary>"&lt;Gamepad&gt;/dpad/down" → device "Gamepad", control "dpad/down". Usage paths ("*/{Submit}") are not glyphs.</summary>
        public static bool SplitPath(string path, out string device, out string control)
        {
            device = null; control = null;
            if (path.Length < 4 || path[0] != '<') return false;
            int close = path.IndexOf('>');
            if (close < 0 || close + 1 >= path.Length || path[close + 1] != '/') return false;
            device = path.Substring(1, close - 1);
            control = path.Substring(close + 2);
            return control.Length > 0;
        }

        private static string MouseName(string control)
        {
            switch (control)
            {
                case "leftButton": return "left";
                case "rightButton": return "right";
                case "middleButton": return "middle";
                case "scroll":
                case "scroll/y":
                case "scroll/x": return "wheel";
                case "forwardButton": return "forward";
                case "backButton": return "back";
                default: return ToSnake(control);
            }
        }

        private static string PadKey(string control, GlyphFamily family)
        {
            string prefix;
            switch (family)
            {
                case GlyphFamily.PlayStation: prefix = "ps/"; break;
                case GlyphFamily.Nintendo: prefix = "switch/"; break;
                case GlyphFamily.Generic: prefix = "pad/"; break;
                default: prefix = "xbox/"; break;
            }
            switch (control)
            {
                case "buttonSouth": return prefix + Pick(family, "a", "cross", "b", "south");
                case "buttonEast": return prefix + Pick(family, "b", "circle", "a", "east");
                case "buttonWest": return prefix + Pick(family, "x", "square", "y", "west");
                case "buttonNorth": return prefix + Pick(family, "y", "triangle", "x", "north");
                case "leftShoulder": return prefix + Pick(family, "lb", "l1", "l", "left_shoulder");
                case "rightShoulder": return prefix + Pick(family, "rb", "r1", "r", "right_shoulder");
                case "leftTrigger": return prefix + Pick(family, "lt", "l2", "zl", "left_trigger");
                case "rightTrigger": return prefix + Pick(family, "rt", "r2", "zr", "right_trigger");
                case "leftStickPress": return prefix + Pick(family, "ls", "l3", "left_stick_press", "left_stick_press");
                case "rightStickPress": return prefix + Pick(family, "rs", "r3", "right_stick_press", "right_stick_press");
                case "start": return prefix + Pick(family, "menu", "options", "plus", "start");
                case "select": return prefix + Pick(family, "view", "share", "minus", "select");
                case "leftStick": return prefix + "left_stick";
                case "rightStick": return prefix + "right_stick";
                case "dpad": return prefix + "dpad";
                case "dpad/up": return prefix + "dpad_up";
                case "dpad/down": return prefix + "dpad_down";
                case "dpad/left": return prefix + "dpad_left";
                case "dpad/right": return prefix + "dpad_right";
                default: return prefix + ToSnake(control);
            }
        }

        private static string Pick(GlyphFamily family, string xbox, string ps, string nintendo, string generic)
        {
            switch (family)
            {
                case GlyphFamily.PlayStation: return ps;
                case GlyphFamily.Nintendo: return nintendo;
                case GlyphFamily.Generic: return generic;
                default: return xbox;
            }
        }

        /// <summary>"leftShift" → "left_shift"; "dpad/down" → "dpad_down"; "f1" → "f1"; "WASD" → "wasd" (only camelCase boundaries split).</summary>
        public static string ToSnake(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            char[] buf = new char[s.Length * 2];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '/') { buf[n++] = '_'; continue; }
                if (char.IsUpper(c))
                {
                    bool boundary = i > 0 && (char.IsLower(s[i - 1]) || char.IsDigit(s[i - 1]));
                    if (boundary && n > 0 && buf[n - 1] != '_') buf[n++] = '_';
                    buf[n++] = char.ToLowerInvariant(c);
                }
                else buf[n++] = c;
            }
            return new string(buf, 0, n);
        }
    }
}
