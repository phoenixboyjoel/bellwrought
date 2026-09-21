// Bellwrought.Menus — the one palette and type scale every menu screen is drawn with (A5 §7.4 type scale:
// display 34, body 24, label floor 18; the title wordmark is the single exception and says so below).
// Runtime, not Editor: D3's settings screen and any later screen read these constants so a screen built in a
// different lane still matches the pause menu it is pushed on top of.
using UnityEngine;

namespace Bellwrought.Menus
{
    public static class MenuTheme
    {
        // ---- colours (the HUD's palette; HudPrefabGenerator is the source these were taken from)
        /// <summary>Body text and button labels.</summary>
        public static readonly Color Bone = new Color(0.85f, 0.80f, 0.70f, 1f);
        /// <summary>Headings and the title wordmark.</summary>
        public static readonly Color Text = new Color(0.92f, 0.90f, 0.82f, 1f);
        /// <summary>Secondary/hint text; also the disabled label colour.</summary>
        public static readonly Color Dim = new Color(0.58f, 0.54f, 0.47f, 1f);
        public static readonly Color Ember = new Color(0.56f, 0.23f, 0.16f, 1f);
        public static readonly Color Brass = new Color(0.78f, 0.62f, 0.30f, 1f);

        /// <summary>Full-screen scrim over the paused game. Opaque enough to read text on, thin enough to see the fight behind.</summary>
        public static readonly Color Scrim = new Color(0.03f, 0.03f, 0.035f, 0.78f);
        /// <summary>The panel the buttons sit on.</summary>
        public static readonly Color Panel = new Color(0.07f, 0.065f, 0.06f, 0.92f);
        /// <summary>A hairline under a heading.</summary>
        public static readonly Color Rule = new Color(0.30f, 0.26f, 0.21f, 1f);

        // ---- button states (uGUI ColorTint multiplies these into the background Image)
        public static readonly Color ButtonNormal = new Color(0.13f, 0.12f, 0.11f, 0.55f);
        public static readonly Color ButtonHighlighted = new Color(0.30f, 0.23f, 0.17f, 0.95f);
        public static readonly Color ButtonSelected = new Color(0.36f, 0.27f, 0.19f, 0.98f);
        public static readonly Color ButtonPressed = new Color(0.56f, 0.32f, 0.18f, 1f);
        public static readonly Color ButtonDisabled = new Color(0.10f, 0.10f, 0.10f, 0.35f);

        // ---- type scale (points at the 1920×1080 reference resolution)
        public const int TitleWordmarkSize = 72;  // the Title scene's game name; the one surface above the HUD scale
        public const int HeadingSize = 34;        // "PAUSED", "SETTINGS" — display face
        public const int BodySize = 24;           // button labels, prompts — body face
        public const int LabelSize = 18;          // hints, build stamp — the A5 floor, never smaller

        // ---- layout (reference pixels)
        public const float PanelWidth = 560f;
        public const float ButtonWidth = 460f;
        public const float ButtonHeight = 56f;
        public const float ButtonGap = 12f;
        public const float CaretWidth = 5f;
        public const float HeadingHeight = 48f;
        public const float PanelPadding = 32f;

        /// <summary>Screen ids the stack knows by name. D3 pushes <see cref="Settings"/>; D1 may push nothing.</summary>
        public const string Pause = "Pause";
        public const string Settings = "Settings";
        public const string Confirm = "Confirm";
        public const string Title = "Title";
    }
}
