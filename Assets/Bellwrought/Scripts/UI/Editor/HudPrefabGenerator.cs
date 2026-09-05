// Bellwrought.Presentation.Editor — [ContentGenerator(200)]: Prefabs/UI/Hud.prefab from code (D-017; spec §23.2; A5 §7.1/§7.2).
// Canvas (Scale With Screen Size 1920×1080, match 0.5) + UiScaleApplier + AccessibilityService + HudView + CaptionLine +
// PromptGlyphSlot. Layout at 1080p: health 420×14 / stamina 380×9 / three 28 px phial pips top-left; Toll ring Ø72 with
// four notches, weapon icon 48, Art glyph 40, guard-break 32 bottom-centre inside the lower 12 %; target bar 900×16 with
// phase notches, Break bar 600×6 and the boss name top-centre; caption line above the bottom cluster; context prompt
// bottom-right. Text uses the built-in LegacyRuntime font because TMP Essential Resources are not imported (report).
// The scene supplies the PresentationContext (HudView.SetContext) after instantiating the prefab.
using System.Collections.Generic;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation.Editor
{
    public static class HudPrefabGenerator
    {
        public const string PrefabPath = PresentationEditorPaths.HudPrefabPath;
        public const float SafeMargin = 96f; // 5 % of 1080

        private static readonly Color Bone = new Color(0.85f, 0.80f, 0.70f, 1f);
        private static readonly Color Back = new Color(0.10f, 0.09f, 0.08f, 0.85f);
        private static readonly Color StaminaNormal = new Color(0.62f, 0.70f, 0.55f, 1f);
        private static readonly Color Ember = new Color(0.56f, 0.23f, 0.16f, 1f);
        private static readonly Color Brass = new Color(0.78f, 0.62f, 0.30f, 1f);
        private static readonly Color BreakRed = new Color(0.72f, 0.20f, 0.16f, 1f);
        private static readonly Color Text = new Color(0.92f, 0.90f, 0.82f, 1f);

        [ContentGenerator(200, Name = "HudPrefab")]
        public static void Generate(ContentContext ctx)
        {
            PresentationEditorPaths.EnsureFolder(PresentationEditorPaths.UiPrefabFolder);
            Sprite white = PresentationEditorPaths.EnsureWhiteSprite(PresentationEditorPaths.WhiteSpritePath);
            if (white == null) { ctx.Error("HudPrefab: could not create " + PresentationEditorPaths.WhiteSpritePath); return; }
            Font font = PresentationEditorPaths.LegacyFont();
            if (font == null) ctx.Warn("HudPrefab: LegacyRuntime.ttf not found; texts render with the default font");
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

                // ---- player, top-left (anchors 0,1)
                RectTransform player = Group(root.transform, "Player", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(SafeMargin, -SafeMargin), new Vector2(420f, 90f));
                Image healthBack = Img(player, "HealthBack", white, Back, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(420f, 14f));
                Image healthFill = Fill(healthBack, "HealthFill", white, Bone, Image.FillMethod.Horizontal);
                Image staminaBack = Img(player, "StaminaBack", white, Back, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -20f), new Vector2(380f, 9f));
                Image staminaFill = Fill(staminaBack, "StaminaFill", white, StaminaNormal, Image.FillMethod.Horizontal);
                Image[] pips = new Image[HudModel.DefaultPhials];
                for (int i = 0; i < pips.Length; i++)
                    pips[i] = Img(player, "Phial_" + (i + 1), white, Bone, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(i * 36f, -36f), new Vector2(28f, 28f));

                // ---- bottom-centre cluster (anchors 0.5,0); everything inside the lower 12 % (130 px @1080)
                RectTransform bottom = Group(root.transform, "Bottom", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(600f, 120f));
                Image ringBack = Img(bottom, "TollRingBack", white, Back, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(72f, 72f));
                Image tollRing = Fill(ringBack, "TollRingFill", white, Ember, Image.FillMethod.Radial360);
                tollRing.fillOrigin = (int)Image.Origin360.Top;
                tollRing.fillClockwise = true;
                Image[] notches = new Image[4];
                Vector2[] notchPos = { new Vector2(0f, 40f), new Vector2(40f, 0f), new Vector2(0f, -40f), new Vector2(-40f, 0f) };
                float[] notchRot = { 0f, -90f, 180f, 90f };
                for (int i = 0; i < 4; i++)
                {
                    notches[i] = Img(ringBack.transform, "Notch_" + ((i + 1) * 25), white, Ember, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), notchPos[i], new Vector2(6f, 10f));
                    notches[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, notchRot[i]);
                }
                Image artGlyph = Img(ringBack.transform, "ArtGlyph", white, Bone, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
                artGlyph.enabled = false;
                Image weaponIcon = Img(bottom, "WeaponIcon", white, Bone, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-84f, 24f), new Vector2(48f, 48f));
                Image guardBreak = Img(bottom, "GuardBreak", white, BreakRed, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(84f, 32f), new Vector2(32f, 32f));
                guardBreak.enabled = false;
                HudText weaponLabel = Txt(bottom, "WeaponLabel", font, 24, Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(400f, 30f));
                Sprite[] weaponIcons = { null, white, white, white }; // indexed by WeaponId (None, Vigil, Maul, Glaive); placeholder until B4 icons land

                // ---- target, top-centre (anchors 0.5,1)
                RectTransform target = Group(root.transform, "Target", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -SafeMargin + 40f), new Vector2(900f, 80f));
                HudText targetName = Txt(target, "TargetName", font, 34, Text, TextAnchor.LowerCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 2f), new Vector2(900f, 40f));
                Image targetBack = Img(target, "TargetHealthBack", white, Back, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 16f));
                Image targetFill = Fill(targetBack, "TargetHealthFill", white, Bone, Image.FillMethod.Horizontal);
                Image[] phases = new Image[3];
                for (int i = 0; i < phases.Length; i++)
                    phases[i] = Img(targetBack.transform, "PhaseNotch_" + (i + 1), white, Back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-450f + 900f * (i + 1) / 4f, 0f), new Vector2(3f, 16f));
                RectTransform breakPanel = Group(target, "BreakPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(600f, 6f));
                Image breakBack = Img(breakPanel, "BreakBack", white, Back, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(600f, 6f));
                Image breakFill = Fill(breakBack, "BreakFill", white, Brass, Image.FillMethod.Horizontal);

                // ---- caption line (bottom-centre, above the cluster) and context prompt (bottom-right)
                HudText caption = Txt(root.transform, "Caption", font, 32, Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 200f), new Vector2(1200f, 44f));
                RectTransform prompt = Group(root.transform, "Prompt", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-SafeMargin, SafeMargin), new Vector2(360f, 40f));
                HudText promptGlyph = Txt(prompt, "Glyph", font, 28, Bone, TextAnchor.MiddleRight, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(120f, 40f));
                HudText promptVerb = Txt(prompt, "Verb", font, 24, Text, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(240f, 0f), new Vector2(220f, 40f));

                HudView view = root.AddComponent<HudView>();
                view.Bind(null, healthFill, staminaFill, pips, weaponIcon, weaponIcons, weaponLabel, tollRing, notches, artGlyph, guardBreak,
                    target.gameObject, targetName, targetFill, breakPanel.gameObject, breakFill, phases);
                CaptionLine captionLine = root.AddComponent<CaptionLine>();
                captionLine.Bind(null, accessibility, caption);
                PromptGlyphSlot slot = root.AddComponent<PromptGlyphSlot>();
                slot.Bind(null, glyphs, promptGlyph, promptVerb, prompt.gameObject);
                prompt.gameObject.SetActive(false);
                caption.SetVisible(false);
                breakPanel.gameObject.SetActive(false);

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
                if (!ok) { ctx.Error("HudPrefab: SaveAsPrefabAsset failed for " + PrefabPath); return; }
                ctx.Add(PrefabPath, "HUD prefab (" + CountRects(root.transform) + " rects; legacy Text backend, TMP resources not imported)");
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

        private static HudText Txt(Transform parent, string name, Font font, int size, Color color, TextAnchor align, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 rectSize)
        {
            RectTransform rt = Group(parent, name, anchorMin, anchorMax, anchoredPos, rectSize);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Text t = rt.gameObject.AddComponent<Text>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = "";
            HudText ht = rt.gameObject.AddComponent<HudText>();
            ht.Bind(null, t);
            return ht;
        }
    }
}
