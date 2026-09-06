// Bellwrought.Presentation.Editor — [ContentGenerator(200)]: Prefabs/UI/Hud.prefab from code (D-017; spec §23.2; A5 §7.1/§7.2).
// Canvas (Scale With Screen Size 1920×1080, match 0.5) + UiScaleApplier + AccessibilityService + HudView + CaptionLine +
// PromptGlyphSlot. The scene supplies the PresentationContext (HudView.SetContext) after instantiating the prefab.
//
// Fix wave 2 — the four HUD defects the critics measured, and what changed (rows are pixels from the top at 1080p):
//   * Player health (96-110) and target health (96-112) shared one row and overlapped 6 px, so a 420 px bar and a 900 px
//     bar in the same bone read as one 1314 px bar. The target group now hangs from the safe margin with its NAME on
//     96-136 and its BAR on TargetBarTop..+TargetBarHeight, leaving a HealthRowGap of 30 px of clear space under the
//     player bar — asserted by HudLayoutTests, not eyeballed. The target bar is also 800, not 900, so the two bars no
//     longer share an x range either (player 96-516, target 560-1360).
//   * The Break bar sat on the stamina row (118-124 vs 116-125). It now hangs under the TARGET bar, whose meter it is.
//   * The Toll ring was a white SQUARE with a Radial360 fill: a dark square with four notches. It is now a real annulus
//     (HudSpriteFactory.EnsureRing) with a dim track, an ember Radial360 fill from the top, four tapered notches ON the
//     ring at 25/50/75/100, and the value in the middle — readable at every quarter without counting arc pixels.
//   * Every icon was the same white square. They are authored silhouettes now (HudSpriteFactory): blade, maul, glaive,
//     phial flask, Art star, split shield, and the four-bracket hard-lock marker.
// Added: the hard-lock marker (driven by LockChanged, consumed by HudModel — the HUD never polls the camera) and the
// riposte-window panel that stays up for the whole punish window BreakOccurred opens.
// Text is TextMeshPro: Assets/TextMesh Pro/Resources is present, so the legacy-font fallback is no longer taken.
using System.Collections.Generic;
using Bellwrought.Editor;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation.Editor
{
    public static class HudPrefabGenerator
    {
        public const string PrefabPath = PresentationEditorPaths.HudPrefabPath;
        public const float SafeMargin = 96f; // 5 % of 1080

        // ---- layout constants; HudLayoutTests asserts the relationships, so changing one here changes the test's inputs
        // rather than silently reopening the defect.
        public const float PlayerBarWidth = 420f;
        public const float PlayerBarHeight = 14f;
        public const float StaminaBarWidth = 380f;
        public const float StaminaBarHeight = 12f;
        public const float StaminaOffset = 22f;      // below the player health bar
        public const float TargetBarWidth = 800f;
        public const float TargetBarHeight = 18f;
        public const float TargetNameHeight = 40f;
        /// <summary>Rows from the top at which the target health bar starts. Player health occupies 96..110.</summary>
        public const float TargetBarTop = SafeMargin + TargetNameHeight + 4f;   // 140
        /// <summary>Clear vertical space required between the two health bars (critic defect 8 asked for ≥ 24 px).</summary>
        public const float MinHealthRowGap = 24f;
        public const float BreakBarWidth = 700f;
        public const float BreakBarHeight = 10f;
        /// <summary>The Break bar belongs to the target: it hangs under the target bar, never on the player's stamina row.</summary>
        public const float BreakBarOffset = TargetBarHeight + 8f;
        public const float TollRingDiameter = 96f;
        public const float TollRingInner = 0.72f;    // annulus thickness: 96 px outer, ~13 px band
        public const int IconSize = 64;

        private static readonly Color Bone = new Color(0.85f, 0.80f, 0.70f, 1f);
        private static readonly Color Back = new Color(0.10f, 0.09f, 0.08f, 0.85f);
        private static readonly Color StaminaNormal = new Color(0.62f, 0.70f, 0.55f, 1f);
        private static readonly Color Ember = new Color(0.56f, 0.23f, 0.16f, 1f);
        private static readonly Color Brass = new Color(0.78f, 0.62f, 0.30f, 1f);
        private static readonly Color BreakRed = new Color(0.72f, 0.20f, 0.16f, 1f);
        private static readonly Color Text = new Color(0.92f, 0.90f, 0.82f, 1f);
        /// <summary>The unfilled part of the Toll ring: visible enough to read the ring's shape at Toll 0.</summary>
        private static readonly Color TollTrack = new Color(0.24f, 0.18f, 0.15f, 0.95f);
        private static readonly Color BreakActive = new Color(0.95f, 0.90f, 0.75f, 1f);
        private const int IconCount = 8;

        [ContentGenerator(200, Name = "HudPrefab")]
        public static void Generate(ContentContext ctx)
        {
            PresentationEditorPaths.EnsureFolder(PresentationEditorPaths.UiPrefabFolder);
            Sprite white = PresentationEditorPaths.EnsureWhiteSprite(PresentationEditorPaths.WhiteSpritePath);
            if (white == null) { ctx.Error("HudPrefab: could not create " + PresentationEditorPaths.WhiteSpritePath); return; }
            TMP_FontAsset tmpFont = PresentationEditorPaths.TmpFont();
            Font font = tmpFont != null ? null : PresentationEditorPaths.LegacyFont();
            if (tmpFont == null)
            {
                ctx.Warn("HudPrefab: no TMP font asset under " + PresentationEditorPaths.TmpFontFolder + "; falling back to the legacy Text backend");
                if (font == null) ctx.Warn("HudPrefab: LegacyRuntime.ttf not found either; texts render with the default font");
            }
            string icons = PresentationEditorPaths.UiSpriteFolder;
            PresentationEditorPaths.EnsureFolder(icons);
            Sprite ring = HudSpriteFactory.EnsureRing(icons + "/hud_ring.png", 128, TollRingInner);
            Sprite notch = HudSpriteFactory.EnsurePolygons(icons + "/hud_toll_notch.png", 24, 32, HudSpriteFactory.TollNotch);
            Sprite phialIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_phial.png", 48, 48, HudSpriteFactory.Phial);
            Sprite artIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_art.png", IconSize, IconSize, HudSpriteFactory.ArtGlyph);
            Sprite guardBreakIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_guardbreak.png", IconSize, IconSize, HudSpriteFactory.GuardBreak);
            Sprite lockIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_lock.png", IconSize, IconSize, HudSpriteFactory.LockMarker);
            Sprite vigilIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_weapon_vigil.png", IconSize, IconSize, HudSpriteFactory.VigilBlade);
            Sprite maulIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_weapon_maul.png", IconSize, IconSize, HudSpriteFactory.GraveMaul);
            Sprite glaiveIcon = HudSpriteFactory.EnsurePolygons(icons + "/hud_weapon_glaive.png", IconSize, IconSize, HudSpriteFactory.ThornGlaive);
            if (ring == null || vigilIcon == null) { ctx.Error("HudPrefab: sprite rasterisation failed under " + icons); return; }
            GlyphTable glyphs = AssetDatabase.LoadAssetAtPath<GlyphTable>(PresentationEditorPaths.GlyphTablePath);
            if (glyphs == null) ctx.Warn("HudPrefab: " + PresentationEditorPaths.GlyphTablePath + " missing (GlyphTable generator runs at order 100); the prompt shows ? glyphs");

            GameObject root = new GameObject("Hud", typeof(RectTransform));
            try
            {
                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10;
                canvas.pixelPerfect = false;
                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = UiScaleApplier.ReferenceResolution;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;
                AccessibilityService accessibility = root.AddComponent<AccessibilityService>();
                UiScaleApplier scale = root.AddComponent<UiScaleApplier>();
                scale.Bind(scaler, accessibility);

                // ---- player, top-left (anchors 0,1). Health 96..110, stamina 118..130 — the target's rows start at 140.
                RectTransform player = Group(root.transform, "Player", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(SafeMargin, -SafeMargin), new Vector2(PlayerBarWidth, 96f));
                Image healthBack = Img(player, "HealthBack", white, Back, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(PlayerBarWidth, PlayerBarHeight));
                Image healthFill = Fill(healthBack, "HealthFill", white, Bone, Image.FillMethod.Horizontal);
                Image staminaBack = Img(player, "StaminaBack", white, Back, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -StaminaOffset), new Vector2(StaminaBarWidth, StaminaBarHeight));
                Image staminaFill = Fill(staminaBack, "StaminaFill", white, StaminaNormal, Image.FillMethod.Horizontal);
                Image[] pips = new Image[HudModel.DefaultPhials];
                for (int i = 0; i < pips.Length; i++)
                    pips[i] = Img(player, "Phial_" + (i + 1), white, Bone, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * 36f, -44f), new Vector2(28f, 28f));
                for (int i = 0; i < pips.Length; i++) pips[i].sprite = phialIcon;   // a flask, so an empty pip still reads as a phial

                // ---- bottom-centre cluster (anchors 0.5,0); everything inside the lower 12 % (130 px @1080)
                RectTransform bottom = Group(root.transform, "Bottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(600f, 140f));
                // A real ring: a dim track annulus with the ember fill drawn on top of it, Radial360 from the top.
                Image ringTrack = Img(bottom, "TollRingTrack", ring, TollTrack, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(TollRingDiameter, TollRingDiameter));
                Image tollRing = Fill(ringTrack, "TollRingFill", ring, Ember, Image.FillMethod.Radial360);
                tollRing.fillOrigin = (int)Image.Origin360.Top;
                tollRing.fillClockwise = true;
                Image[] notches = new Image[4];
                float notchRadius = TollRingDiameter * 0.5f;
                for (int i = 0; i < 4; i++)
                {
                    // 25 % at the right, 50 % at the bottom, 75 % at the left, 100 % back at the top: where a clockwise
                    // fill from the top actually reaches each quarter, so a notch means "this quarter is full".
                    float degrees = 90f * (i + 1);
                    float radians = degrees * Mathf.Deg2Rad;
                    Vector2 pos = new Vector2(Mathf.Sin(radians) * notchRadius, Mathf.Cos(radians) * notchRadius);
                    notches[i] = Img(ringTrack.transform, "Notch_" + ((i + 1) * 25), notch, TollTrack, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(10f, 16f));
                    notches[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -degrees);
                }
                HudText tollValue = Txt(ringTrack.transform, "TollValue", tmpFont, font, 26, Ember, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 32f));
                Image artGlyph = Img(ringTrack.transform, "ArtGlyph", artIcon, Bone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44f, 44f));
                artGlyph.enabled = false;
                Image weaponIcon = Img(bottom, "WeaponIcon", vigilIcon, Bone, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-96f, 28f), new Vector2(52f, 52f));
                Image guardBreak = Img(bottom, "GuardBreak", guardBreakIcon, BreakRed, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(96f, 32f), new Vector2(40f, 40f));
                guardBreak.enabled = false;
                HudText weaponLabel = Txt(bottom, "WeaponLabel", tmpFont, font, 24, Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 116f), new Vector2(400f, 30f));
                Sprite[] weaponIcons = { null, vigilIcon, maulIcon, glaiveIcon }; // indexed by WeaponId (None, Vigil, Maul, Glaive)

                // ---- hard-lock marker: four brackets, shown while LockChanged says the lock is held.
                Image lockMarker = Img(root.transform, "LockMarker", lockIcon, Brass, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(120f, 120f));
                lockMarker.enabled = false;

                // ---- target, top-centre (anchors 0.5,1). Name 96..136, bar 140..158, Break bar 166..176.
                RectTransform target = Group(root.transform, "Target", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -SafeMargin), new Vector2(TargetBarWidth, 120f));
                HudText targetName = Txt(target, "TargetName", tmpFont, font, 32, Text, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -TargetNameHeight * 0.5f), new Vector2(TargetBarWidth, TargetNameHeight));
                Image targetBack = Img(target, "TargetHealthBack", white, Back, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(TargetBarTop - SafeMargin)), new Vector2(TargetBarWidth, TargetBarHeight));
                Image targetFill = Fill(targetBack, "TargetHealthFill", white, Bone, Image.FillMethod.Horizontal);
                Image[] phases = new Image[3];
                for (int i = 0; i < phases.Length; i++)
                    phases[i] = Img(targetBack.transform, "PhaseNotch_" + (i + 1), white, Back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-TargetBarWidth * 0.5f + TargetBarWidth * (i + 1) / 4f, 0f), new Vector2(3f, TargetBarHeight));
                RectTransform breakPanel = Group(target, "BreakPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(TargetBarTop - SafeMargin + BreakBarOffset)), new Vector2(BreakBarWidth, BreakBarHeight));
                Image breakBack = Img(breakPanel, "BreakBack", white, Back, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(BreakBarWidth, BreakBarHeight));
                Image breakFill = Fill(breakBack, "BreakFill", white, Brass, Image.FillMethod.Horizontal);

                // ---- riposte window: up for the WHOLE punish window BreakOccurred opens, draining as it closes.
                RectTransform ripostePanel = Group(root.transform, "Riposte", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -(TargetBarTop - SafeMargin + BreakBarOffset + 34f)), new Vector2(420f, 40f));
                HudText riposteLabel = Txt(ripostePanel, "RiposteLabel", tmpFont, font, 26, BreakActive, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(420f, 26f));
                Image riposteBack = Img(ripostePanel, "RiposteBack", white, Back, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(420f, 8f));
                Image riposteFill = Fill(riposteBack, "RiposteFill", white, BreakActive, Image.FillMethod.Horizontal);

                // ---- caption line (bottom-centre, above the cluster) and context prompt (bottom-right)
                HudText caption = Txt(root.transform, "Caption", tmpFont, font, 32, Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 216f), new Vector2(1200f, 44f));
                RectTransform prompt = Group(root.transform, "Prompt", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-SafeMargin, SafeMargin), new Vector2(360f, 40f));
                HudText promptGlyph = Txt(prompt, "Glyph", tmpFont, font, 28, Bone, TextAnchor.MiddleRight, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(120f, 40f));
                HudText promptVerb = Txt(prompt, "Verb", tmpFont, font, 24, Text, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(240f, 0f), new Vector2(220f, 40f));

                HudView view = root.AddComponent<HudView>();
                view.Bind(null, healthFill, staminaFill, pips, weaponIcon, weaponIcons, weaponLabel, tollRing, notches, artGlyph, guardBreak,
                    target.gameObject, targetName, targetFill, breakPanel.gameObject, breakFill, phases);
                view.BindExtras(tollValue, lockMarker, ripostePanel.gameObject, riposteFill, riposteLabel);
                CaptionLine captionLine = root.AddComponent<CaptionLine>();
                captionLine.Bind(null, accessibility, caption);
                PromptGlyphSlot slot = root.AddComponent<PromptGlyphSlot>();
                slot.Bind(null, glyphs, promptGlyph, promptVerb, prompt.gameObject);
                prompt.gameObject.SetActive(false);
                caption.SetVisible(false);
                breakPanel.gameObject.SetActive(false);
                ripostePanel.gameObject.SetActive(false);

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
                if (!ok) { ctx.Error("HudPrefab: SaveAsPrefabAsset failed for " + PrefabPath); return; }
                float gap = TargetBarTop - (SafeMargin + PlayerBarHeight);
                if (gap < MinHealthRowGap) { ctx.Error("HudPrefab: the health rows are " + gap + " px apart, under the " + MinHealthRowGap + " px minimum"); return; }
                ctx.Add(PrefabPath, "HUD prefab (" + CountRects(root.transform) + " rects; " + (tmpFont != null ? "TextMeshPro" : "legacy Text") +
                    " backend; health rows " + gap + " px apart; Break bar under the target bar; " + IconCount + " authored icons)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static int CountRects(Transform t)
        {
            int n = 1;
            for (int i = 0; i < t.childCount; i++) n += CountRects(t.GetChild(i));
            return n;
        }

        private static RectTransform Group(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image Img(Transform parent, string name, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = Group(parent, name, anchorMin, anchorMax, anchoredPos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            return img;
        }

        private static Image Fill(Image back, string name, Sprite sprite, Color color, Image.FillMethod method)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(back.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.type = Image.Type.Filled;
            img.fillMethod = method;
            img.fillAmount = 1f;
            return img;
        }

        /// <summary>
        /// One text surface. TMP when a font asset exists (the project has Assets/TextMesh Pro now), legacy uGUI Text
        /// otherwise; HudText hides the difference from every caller.
        /// </summary>
        private static HudText Txt(Transform parent, string name, TMP_FontAsset tmpFont, Font font, int size, Color color, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 rectSize)
        {
            RectTransform rt = Group(parent, name, anchorMin, anchorMax, anchoredPos, rectSize);
            rt.pivot = new Vector2(0.5f, 0.5f);
            HudText ht;
            if (tmpFont != null)
            {
                TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
                tmp.font = tmpFont;
                tmp.fontSize = size;
                tmp.alignment = TmpAlign(align);
                tmp.color = color;
                tmp.raycastTarget = false;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                tmp.text = "";
                ht = rt.gameObject.AddComponent<HudText>();
                ht.Bind(tmp, null);
                return ht;
            }
            UnityEngine.UI.Text t = rt.gameObject.AddComponent<UnityEngine.UI.Text>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = "";
            ht = rt.gameObject.AddComponent<HudText>();
            ht.Bind(null, t);
            return ht;
        }

        private static TextAlignmentOptions TmpAlign(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }
    }
}
