// Bellwrought.Settings.Editor — [ContentGenerator(320)]: the real settings screen and the settings runtime, into
// Scenes/Bootstrap.unity.
//
// Order 320, after D2's BootstrapMenuGenerator (310), for the same reason 310 comes after 300: the scene is owned by
// the lane below, this generator re-opens what it saved and replaces one piece. It does exactly two things:
//
//   1. destroys the SettingsPlaceholderScreen object D2 builds under Menus/Screens, builds the real screen in its
//      place, and re-points the stack's serialized `screens` slot at it. The id stays MenuTheme.Settings, so the
//      Settings buttons on the pause and title screens reach it with no change on D2's side and the scene still
//      carries exactly four MenuScreens — which is what D2's own asset test asserts.
//   2. adds the SettingsRuntime root, the thing that subscribes to SettingsChanged.
//
// Both are destroyed and rebuilt from scratch every run, so the generator is idempotent by construction.
//
// The screen is built with D2's MenuUiBuilder, not a private copy: that is what makes a row on this screen the same
// plate, caret, cancel relay and type scale as a row on the pause menu, and what makes it pass the same audits.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Menus;
using Bellwrought.Menus.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Settings.Editor
{
    public static class SettingsScreenGenerator
    {
        public const string Label = "SettingsScreen";
        public const string ScreenObjectName = "SettingsScreen";

        [ContentGenerator(320, Name = "SettingsScreen")]
        public static void Generate(ContentContext ctx)
        {
            string assetPath = ScenePaths.Bootstrap;
            string fullPath = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                ctx.Error(Label + ": " + assetPath + " does not exist (BootstrapSceneGenerator runs at order 300)");
                return;
            }
            if (!MenuUiBuilder.LoadAssets(ctx, Label)) return;

            Scene scene = EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Single);
            if (!scene.IsValid()) { ctx.Error(Label + ": could not open " + assetPath); return; }

            MenuScreenStack stack = FindStack(scene);
            if (stack == null)
            {
                ctx.Error(Label + ": no MenuScreenStack in " + assetPath + " (BootstrapMenuGenerator runs at order 310)");
                return;
            }
            RectTransform screens = stack.ScreenParent;
            if (screens == null)
            {
                ctx.Error(Label + ": the screen stack has no ScreenParent");
                return;
            }

            int slot = SlotOfExistingSettingsScreen(stack);
            DestroyExistingSettingsScreen(screens);

            SettingsScreen screen = BuildScreen(screens, stack);
            if (!PointStackAt(stack, screen, slot))
            {
                ctx.Error(Label + ": could not put the settings screen into the stack's screen list");
                return;
            }

            BuildRuntimeRoot(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error(Label + ": EditorSceneManager.SaveScene returned false for " + assetPath);
                return;
            }
            ctx.Add(assetPath, "settings screen (" + SettingsOptionTable.TabNames.Length + " tabs, " + SettingsOptionTable.MaxRows +
                " row slots, unscaled " + Mathf.RoundToInt(SettingsScreen.RevertSeconds) + " s display revert) + SettingsRuntime");
        }

        // ---------------------------------------------------------------- stack surgery

        private static MenuScreenStack FindStack(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                MenuScreenStack found = roots[i].GetComponentInChildren<MenuScreenStack>(true);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Index of the stack's serialized slot that currently holds the Settings screen, or -1.</summary>
        private static int SlotOfExistingSettingsScreen(MenuScreenStack stack)
        {
            SerializedObject so = new SerializedObject(stack);
            SerializedProperty list = so.FindProperty("screens");
            if (list == null || !list.isArray) return -1;
            for (int i = 0; i < list.arraySize; i++)
            {
                MenuScreen s = list.GetArrayElementAtIndex(i).objectReferenceValue as MenuScreen;
                if (s != null && s.ScreenId == MenuTheme.Settings) return i;
            }
            return -1;
        }

        private static void DestroyExistingSettingsScreen(RectTransform screens)
        {
            List<GameObject> doomed = new List<GameObject>(2);
            for (int i = 0; i < screens.childCount; i++)
            {
                Transform child = screens.GetChild(i);
                MenuScreen s = child.GetComponent<MenuScreen>();
                if (child.name == ScreenObjectName || (s != null && s.ScreenId == MenuTheme.Settings)) doomed.Add(child.gameObject);
            }
            for (int i = 0; i < doomed.Count; i++) Object.DestroyImmediate(doomed[i]);
        }

        private static bool PointStackAt(MenuScreenStack stack, SettingsScreen screen, int slot)
        {
            SerializedObject so = new SerializedObject(stack);
            SerializedProperty list = so.FindProperty("screens");
            if (list == null || !list.isArray) return false;
            if (slot < 0 || slot >= list.arraySize)
            {
                slot = -1;
                for (int i = 0; i < list.arraySize && slot < 0; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == null) slot = i;
                if (slot < 0) { list.arraySize++; slot = list.arraySize - 1; }
            }
            list.GetArrayElementAtIndex(slot).objectReferenceValue = screen;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void BuildRuntimeRoot(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null && roots[i].name == SettingsRuntime.RootName) Object.DestroyImmediate(roots[i]);
            GameObject root = new GameObject(SettingsRuntime.RootName);
            root.AddComponent<SettingsRuntime>();
            root.transform.SetAsLastSibling();
        }

        // ---------------------------------------------------------------- the screen

        private static SettingsScreen BuildScreen(RectTransform parent, MenuScreenStack stack)
        {
            RectTransform screen = MenuUiBuilder.Stretch(parent, ScreenObjectName);
            Image scrim = MenuUiBuilder.Fill(screen, "Scrim", MenuTheme.Scrim);
            scrim.raycastTarget = true;   // a click on the dimmed game must not fall through

            float panelW = SettingsScreenLayout.PanelWidth;
            float panelH = SettingsScreenLayout.PanelHeight;
            float pad = SettingsScreenLayout.Pad;
            RectTransform panel = MenuUiBuilder.Centred(screen, "Panel", new Vector2(panelW, panelH), Vector2.zero);
            Image plate = panel.gameObject.AddComponent<Image>();
            plate.sprite = MenuUiBuilder.White;
            plate.color = MenuTheme.Panel;
            plate.raycastTarget = true;

            TextMeshProUGUI heading = MenuUiBuilder.Text(panel, "Heading", MenuUiBuilder.DisplayFont, MenuTheme.HeadingSize,
                MenuTheme.Text, TextAlignmentOptions.Center, new Vector2(panelW, MenuTheme.HeadingHeight),
                new Vector2(0f, -(pad + MenuTheme.HeadingHeight * 0.5f)), new Vector2(0.5f, 1f));
            heading.text = "SETTINGS";
            MenuUiBuilder.Block(panel, "Rule", MenuTheme.Rule, new Vector2(panelW - 64f, 2f),
                new Vector2(0f, -(pad + MenuTheme.HeadingHeight + 10f)), new Vector2(0.5f, 1f));

            // ---- tabs
            int tabCount = SettingsOptionTable.TabNames.Length;
            float tabW = SettingsScreenLayout.TabWidth;
            Button[] tabButtons = new Button[tabCount];
            TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[tabCount];
            for (int i = 0; i < tabCount; i++)
            {
                MenuButtonParts parts = MenuUiBuilder.MenuButton(panel, "Tab_" + SettingsOptionTable.TabNames[i],
                    SettingsOptionTable.TabNames[i], SettingsScreenLayout.TabsTop, stack, tabW, SettingsScreenLayout.TabHeight);
                float x = -panelW * 0.5f + pad + i * (tabW + SettingsScreenLayout.TabGap) + tabW * 0.5f;
                parts.Rect.anchoredPosition = new Vector2(x, -SettingsScreenLayout.TabsTop);
                parts.Label.alignment = TextAlignmentOptions.Center;
                parts.Label.rectTransform.sizeDelta = new Vector2(tabW - 24f, SettingsScreenLayout.TabHeight);
                parts.Label.rectTransform.anchoredPosition = new Vector2(6f, 0f);
                tabButtons[i] = parts.Button;
                tabLabels[i] = parts.Label;
            }
            MenuUiBuilder.LinkHorizontal(ToSelectables(tabButtons));

            // ---- rows
            float rowW = SettingsScreenLayout.RowWidth;
            float rowH = SettingsScreenLayout.RowHeight;
            SettingsRowView[] rows = new SettingsRowView[SettingsOptionTable.MaxRows];
            Selectable[] rowSelectables = new Selectable[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                float y = SettingsScreenLayout.RowsTop + i * (rowH + SettingsScreenLayout.RowGap);
                MenuButtonParts parts = MenuUiBuilder.MenuButton(panel, "Row_" + i, "Setting", y, stack, rowW, rowH);
                parts.Label.rectTransform.sizeDelta = new Vector2(SettingsScreenLayout.LabelWidth, rowH);
                parts.Label.rectTransform.anchoredPosition = new Vector2(-rowW * 0.5f + 24f + SettingsScreenLayout.LabelWidth * 0.5f, 0f);
                parts.Label.alignment = TextAlignmentOptions.Left;

                TextMeshProUGUI value = MenuUiBuilder.Text(parts.Rect, "Value", MenuUiBuilder.BodyFont, MenuTheme.BodySize,
                    MenuThemeBridge.Value, TextAlignmentOptions.Right, new Vector2(SettingsScreenLayout.ValueWidth, rowH),
                    new Vector2(rowW * 0.5f - 24f - SettingsScreenLayout.ValueWidth * 0.5f, 0f), new Vector2(0.5f, 0.5f));
                value.text = "<  —  >";

                SettingsRowView row = parts.Rect.gameObject.AddComponent<SettingsRowView>();
                row.Configure(parts.Button, parts.Label, value);
                rows[i] = row;
                rowSelectables[i] = parts.Button;
            }
            MenuUiBuilder.LinkVertical(rowSelectables);

            // ---- footer
            MenuButtonParts back = MenuUiBuilder.MenuButton(panel, "Back", "Back", 0f, stack, SettingsScreenLayout.FooterWidth, SettingsScreenLayout.FooterHeight);
            MenuButtonParts defaults = MenuUiBuilder.MenuButton(panel, "RestoreDefaults", "Restore defaults", 0f, stack, SettingsScreenLayout.FooterWidth, SettingsScreenLayout.FooterHeight);
            MenuButtonParts applyDisplay = MenuUiBuilder.MenuButton(panel, "ApplyDisplay", "Display up to date", 0f, stack, SettingsScreenLayout.FooterWidth, SettingsScreenLayout.FooterHeight);
            PlaceBottom(back, -330f, pad);
            PlaceBottom(defaults, 0f, pad);
            PlaceBottom(applyDisplay, 330f, pad);
            MenuUiBuilder.LinkHorizontal(new Selectable[] { back.Button, defaults.Button, applyDisplay.Button });

            // ---- the display-revert banner (a direct child of the screen so it draws over the footer it replaces)
            RectTransform banner = MenuUiBuilder.Rect(screen, "RevertBanner");
            banner.anchorMin = new Vector2(0.5f, 0f);
            banner.anchorMax = new Vector2(0.5f, 0f);
            banner.pivot = new Vector2(0.5f, 0.5f);
            banner.sizeDelta = new Vector2(1120f, 140f);
            banner.anchoredPosition = new Vector2(0f, 120f);
            Image bannerPlate = banner.gameObject.AddComponent<Image>();
            bannerPlate.sprite = MenuUiBuilder.White;
            // Fully opaque, unlike the panel: the banner overlays the footer, and the first capture proved a
            // translucent plate lets the buttons underneath read straight through the countdown line.
            bannerPlate.color = new Color(0.14f, 0.09f, 0.06f, 1f);
            bannerPlate.raycastTarget = true;
            MenuUiBuilder.Block(banner, "BannerRule", MenuTheme.Brass, new Vector2(1120f, 3f), new Vector2(0f, 0f), new Vector2(0.5f, 1f));
            TextMeshProUGUI bannerText = MenuUiBuilder.Text(banner, "BannerText", MenuUiBuilder.BodyFont, MenuTheme.BodySize,
                MenuTheme.Text, TextAlignmentOptions.Center, new Vector2(1080f, 44f), new Vector2(0f, -34f), new Vector2(0.5f, 1f));
            bannerText.text = "Keep this display mode?";
            MenuButtonParts keep = MenuUiBuilder.MenuButton(banner, "KeepDisplay", "Keep it", 0f, stack, 240f, 44f);
            MenuButtonParts revert = MenuUiBuilder.MenuButton(banner, "RevertDisplay", "Put it back", 0f, stack, 240f, 44f);
            PlaceBottom(keep, -140f, 18f);
            PlaceBottom(revert, 140f, 18f);
            MenuUiBuilder.LinkHorizontal(new Selectable[] { keep.Button, revert.Button });

            // ---- hint, under the panel
            TextMeshProUGUI hint = MenuUiBuilder.Text(screen, "Hint", MenuUiBuilder.BodyFont, MenuTheme.LabelSize, MenuTheme.Dim,
                TextAlignmentOptions.Center, new Vector2(1500f, 28f), new Vector2(0f, 22f), new Vector2(0.5f, 0f));
            hint.text = "Left / Right changes a value · Up / Down moves · Esc / B goes back.";

            SettingsScreen component = screen.gameObject.AddComponent<SettingsScreen>();
            component.Configure(heading, hint, tabButtons, tabLabels, rows, back.Button, defaults.Button,
                applyDisplay.Button, applyDisplay.Label, banner.gameObject, bannerText, keep.Button, revert.Button);
            component.ConfigureScreen(MenuTheme.Settings, tabButtons[0], true);

            // Fill every pooled row with a real label (the widest tab first), then show Display the way a player
            // first sees it. Without this the shipped scene would carry thirteen rows reading "Setting".
            component.EditorPopulateForPreview(PreviewEnvironment(), SettingsTab.Display);
            banner.gameObject.SetActive(false);
            // Ships inactive: the stack activates whatever it pushes, and D2's asset audit asserts it.
            screen.gameObject.SetActive(false);
            return component;
        }

        /// <summary>
        /// A fixed resolution ladder for the generated scene: Screen.resolutions inside a batch-mode editor is the
        /// build machine's, and baking one machine's monitor list into a committed scene would be a defect. The live
        /// screen replaces this with the player's own list in OnPushed.
        /// </summary>
        internal static ISettingsEnvironment PreviewEnvironment()
        {
            return new FixedSettingsEnvironment(1,
                new Vector2Int(3840, 2160), new Vector2Int(2560, 1440), new Vector2Int(1920, 1080),
                new Vector2Int(1600, 900), new Vector2Int(1366, 768), new Vector2Int(1280, 720));
        }

        private static void PlaceBottom(MenuButtonParts parts, float x, float margin)
        {
            RectTransform rt = parts.Rect;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, margin);
            if (parts.Label != null)
            {
                parts.Label.alignment = TextAlignmentOptions.Center;
                parts.Label.rectTransform.anchoredPosition = Vector2.zero;
            }
            if (parts.Caret != null) parts.Caret.rectTransform.anchoredPosition = new Vector2(MenuTheme.CaretWidth * 0.5f + 6f, 0f);
        }

        private static Selectable[] ToSelectables(Button[] buttons)
        {
            Selectable[] s = new Selectable[buttons.Length];
            for (int i = 0; i < buttons.Length; i++) s[i] = buttons[i];
            return s;
        }
    }
}
