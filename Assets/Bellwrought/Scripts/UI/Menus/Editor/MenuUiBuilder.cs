// Bellwrought.Menus.Editor — the uGUI construction the menu generators share (D-017: no hand-authored UI).
// Everything here is layout in reference pixels at 1920×1080 with CanvasScaler match 0.5, the same frame the HUD is
// authored in, so a menu button and a HUD label are the same physical size on the same screen.
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Menus.Editor
{
    /// <summary>A built menu button: the Button, its label and the focus caret, so callers can wire text later.</summary>
    public struct MenuButtonParts
    {
        public Button Button;
        public TextMeshProUGUI Label;
        public Image Caret;
        public RectTransform Rect;
    }

    public static class MenuUiBuilder
    {
        public static TMP_FontAsset DisplayFont;
        public static TMP_FontAsset BodyFont;
        public static Sprite White;

        /// <summary>Loads the shared assets once per generator run. Returns false when the white sprite could not be made.</summary>
        public static bool LoadAssets(Bellwrought.Editor.ContentContext ctx, string label)
        {
            White = PresentationEditorPaths.EnsureWhiteSprite(PresentationEditorPaths.WhiteSpritePath);
            if (White == null) { ctx.Error(label + ": could not create " + PresentationEditorPaths.WhiteSpritePath); return false; }
            DisplayFont = PresentationEditorPaths.DisplayFont();
            BodyFont = PresentationEditorPaths.BodyFont();
            if (DisplayFont == null || BodyFont == null)
            {
                TMP_FontAsset fallback = PresentationEditorPaths.TmpFont();
                ctx.Warn(label + ": the D-015 font assets are missing (run the FontAssets generator); binding " +
                    (fallback != null ? fallback.name : "TMP's default face") + " instead");
                if (DisplayFont == null) DisplayFont = fallback;
                if (BodyFont == null) BodyFont = fallback;
            }
            return true;
        }

        // ---------------------------------------------------------------- rects

        public static RectTransform Rect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>A rect that fills its parent.</summary>
        public static RectTransform Stretch(Transform parent, string name)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>A centred rect of a fixed size, offset from the screen centre.</summary>
        public static RectTransform Centred(Transform parent, string name, Vector2 size, Vector2 offset)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            return rt;
        }

        public static Image Fill(Transform parent, string name, Color color)
        {
            RectTransform rt = Stretch(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        public static Image Block(Transform parent, string name, Color color, Vector2 size, Vector2 offset, Vector2 anchor)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = offset;
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = White;
            img.color = color;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        // ---------------------------------------------------------------- text

        public static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, int size, Color color,
            TextAlignmentOptions alignment, Vector2 rectSize, Vector2 offset, Vector2 anchor, FontStyles style = FontStyles.Normal)
        {
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = rectSize;
            rt.anchoredPosition = offset;
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = alignment;
            t.color = color;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.text = "";
            return t;
        }

        // ---------------------------------------------------------------- buttons

        /// <summary>
        /// One menu row: a plate that tints on hover/selection, an ember caret on the leading edge that is on only while
        /// the row holds focus (a colour shift alone is a poor focus cue on a pad), and a label in the body face.
        /// </summary>
        public static MenuButtonParts MenuButton(Transform parent, string name, string label, float y, MenuScreenStack stack,
            float width = MenuTheme.ButtonWidth, float height = MenuTheme.ButtonHeight)
        {
            MenuButtonParts parts = new MenuButtonParts();
            RectTransform rt = Rect(parent, name);
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(0f, -y);
            parts.Rect = rt;

            Image plate = rt.gameObject.AddComponent<Image>();
            plate.sprite = White;
            plate.color = Color.white;   // the ColorTint block supplies the actual colour
            plate.type = Image.Type.Simple;
            plate.raycastTarget = true;

            Button button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = button.colors;
            colors.normalColor = MenuTheme.ButtonNormal;
            colors.highlightedColor = MenuTheme.ButtonHighlighted;
            colors.selectedColor = MenuTheme.ButtonSelected;
            colors.pressedColor = MenuTheme.ButtonPressed;
            colors.disabledColor = MenuTheme.ButtonDisabled;
            colors.colorMultiplier = 1f;
            // uGUI's own tween already ignores timeScale (Graphic.CrossFadeColor(..., ignoreTimeScale: true)), which is
            // the only reason a fade duration is safe in a screen that exists at Time.timeScale 0.
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            parts.Button = button;

            Image caret = Block(rt, "Caret", MenuTheme.Ember,
                new Vector2(MenuTheme.CaretWidth, height - 12f), new Vector2(MenuTheme.CaretWidth * 0.5f + 8f, 0f), new Vector2(0f, 0.5f));
            caret.enabled = false;
            parts.Caret = caret;

            MenuButtonCaret caretHook = rt.gameObject.AddComponent<MenuButtonCaret>();
            caretHook.Configure(caret);

            MenuCancelRelay relay = rt.gameObject.AddComponent<MenuCancelRelay>();
            relay.Configure(stack);

            TextMeshProUGUI text = Text(rt, "Label", BodyFont, MenuTheme.BodySize, MenuTheme.Bone,
                TextAlignmentOptions.Left, new Vector2(width - 48f, height), new Vector2(12f, 0f), new Vector2(0.5f, 0.5f));
            text.text = label;
            parts.Label = text;
            return parts;
        }

        /// <summary>Explicit up/down navigation with wrap-around, so pad and keyboard focus can never fall out of a column.</summary>
        public static void LinkVertical(Selectable[] items)
        {
            if (items == null || items.Length == 0) return;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                Navigation nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnUp = items[(i - 1 + items.Length) % items.Length];
                nav.selectOnDown = items[(i + 1) % items.Length];
                nav.selectOnLeft = null;
                nav.selectOnRight = null;
                items[i].navigation = nav;
            }
        }

        /// <summary>Explicit left/right navigation for a two-button row (the confirm dialog).</summary>
        public static void LinkHorizontal(Selectable[] items)
        {
            if (items == null || items.Length == 0) return;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                Navigation nav = items[i].navigation;
                nav.mode = Navigation.Mode.Explicit;
                nav.selectOnLeft = items[(i - 1 + items.Length) % items.Length];
                nav.selectOnRight = items[(i + 1) % items.Length];
                nav.selectOnUp = null;
                nav.selectOnDown = null;
                items[i].navigation = nav;
            }
        }

        // ---------------------------------------------------------------- canvases

        /// <summary>A screen-space overlay canvas scaled the way the HUD is (1920×1080, match 0.5), with the user UI scale applied.</summary>
        public static Canvas Canvas(GameObject host, int sortingOrder, bool withRaycaster, out GraphicRaycaster raycaster, out CanvasScaler scaler)
        {
            Canvas canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = false;
            scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiScaleApplier.ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            raycaster = withRaycaster ? host.AddComponent<GraphicRaycaster>() : null;
            return canvas;
        }
    }
}
