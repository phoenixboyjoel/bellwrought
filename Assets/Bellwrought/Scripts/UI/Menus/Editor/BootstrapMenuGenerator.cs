// Bellwrought.Menus.Editor — [ContentGenerator(310)]: the screen stack and the loading curtain, into Scenes/Bootstrap.unity.
//
// Order 310, not 300: BootstrapSceneGenerator (300, Bellwrought.Editor) owns the scene file and writes GameFlow +
// EventSystem first; this generator re-opens the saved scene and adds the two UI roots. Splitting it this way keeps the
// dependency one-directional — Bellwrought.Menus.Editor references Bellwrought.Editor for ContentContext, and
// Bellwrought.Editor does not have to reference the menus back.
//
// Both roots are rebuilt from scratch every run (destroy, re-create) rather than patched, so the generator is idempotent
// by construction and a layout change can never leave half of an older version behind.
//
//   Menus          Canvas sortingOrder 100  (HUD is 10)   MenuScreenStack + MenuInputRouter + the four screens
//   SceneCurtain   Canvas sortingOrder 200                black full-screen Image driven by SceneFlow
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Menus.Editor
{
    public static class BootstrapMenuGenerator
    {
        public const string Label = "BootstrapMenus";

        [ContentGenerator(310, Name = "BootstrapMenus")]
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

            DestroyRoot(scene, MenuScreenStack.RootName);
            DestroyRoot(scene, SceneCurtain.RootName);
            DestroyRoot(scene, DeathCard.RootName);

            int screenCount;
            GameObject menus = BuildMenus(ctx, out screenCount);
            GameObject death = BuildDeathCard();
            GameObject curtain = BuildCurtain();
            menus.transform.SetSiblingIndex(2);
            death.transform.SetSiblingIndex(3);
            curtain.transform.SetSiblingIndex(4);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error(Label + ": EditorSceneManager.SaveScene returned false for " + assetPath);
                return;
            }
            ctx.Add(assetPath, "Bootstrap menus (" + screenCount + " screens, canvas " + MenuScreenStack.CanvasSortingOrder +
                " over the HUD's 10; death card canvas " + DeathCard.CanvasSortingOrder +
                "; curtain canvas " + SceneCurtain.CanvasSortingOrder + "; body face " +
                FaceName(MenuUiBuilder.BodyFont) + ", display face " + FaceName(MenuUiBuilder.DisplayFont) + ")");
        }

        // ---------------------------------------------------------------- roots

        private static GameObject BuildMenus(ContentContext ctx, out int screenCount)
        {
            GameObject root = new GameObject(MenuScreenStack.RootName, typeof(RectTransform));
            GraphicRaycaster raycaster;
            CanvasScaler scaler;
            Canvas canvas = MenuUiBuilder.Canvas(root, MenuScreenStack.CanvasSortingOrder, true, out raycaster, out scaler);
            AccessibilityService accessibility = root.AddComponent<AccessibilityService>();
            UiScaleApplier scale = root.AddComponent<UiScaleApplier>();
            scale.Bind(scaler, accessibility);

            MenuScreenStack stack = root.AddComponent<MenuScreenStack>();
            MenuInputRouter router = root.AddComponent<MenuInputRouter>();

            RectTransform screens = MenuUiBuilder.Stretch(root.transform, "Screens");

            List<MenuScreen> built = new List<MenuScreen>(4);
            built.Add(BuildPauseScreen(screens, stack));
            built.Add(BuildConfirmScreen(screens, stack));
            built.Add(BuildSettingsScreen(screens, stack));
            built.Add(BuildTitleScreen(screens, stack));
            screenCount = built.Count;

            stack.Configure(canvas, raycaster, screens, built.ToArray(), true);
            router.Configure(stack, true);
            canvas.enabled = false;
            raycaster.enabled = false;
            for (int i = 0; i < built.Count; i++) built[i].gameObject.SetActive(false);
            if (MenuUiBuilder.BodyFont == null) ctx.Warn(Label + ": no TMP font asset at all; the menu labels render with TMP's default settings");
            return root;
        }

        /// <summary>
        /// THE BELL DOES NOT ANSWER (§12.12 step 5, §23.6). Built here rather than in the arena because the event it
        /// consumes is published by the Bootstrap-resident driver and must survive the arena's in-place retry.
        /// <para>
        /// The wordmark is 72 pt — the same size as the title screen's, and the only other place in the project that
        /// uses it. RESEARCH_atmosphere §8: the card works because it is the one time the game shouts.
        /// </para>
        /// <para>
        /// Canvas order 90 puts it above the HUD (10) and BELOW the menu stack (100). That is deliberate: a card that
        /// could cover the pause menu is a card that can trap a player behind a full-screen overlay, and the menu
        /// stack is the one surface that must always be reachable.
        /// </para>
        /// </summary>
        private static GameObject BuildDeathCard()
        {
            GameObject root = new GameObject(DeathCard.RootName, typeof(RectTransform));
            GraphicRaycaster raycaster;
            CanvasScaler scaler;
            Canvas canvas = MenuUiBuilder.Canvas(root, DeathCard.CanvasSortingOrder, false, out raycaster, out scaler);
            Image scrim = MenuUiBuilder.Fill(root.transform, "Scrim", DeathCard.ScrimColour);
            scrim.raycastTarget = false;   // the card is a picture, not a blocker; the menu stack owns input

            TextMeshProUGUI headline = MenuUiBuilder.Text(root.transform, "Line", MenuUiBuilder.DisplayFont,
                MenuTheme.TitleWordmarkSize, DeathCard.LineColour, TextAlignmentOptions.Center,
                new Vector2(1600f, 120f), new Vector2(0f, 24f), new Vector2(0.5f, 0.5f));
            headline.text = DeathCard.Line;
            headline.characterSpacing = 14f;

            TextMeshProUGUI detail = MenuUiBuilder.Text(root.transform, "Detail", MenuUiBuilder.BodyFont,
                MenuTheme.LabelSize, MenuTheme.Dim, TextAlignmentOptions.Center,
                new Vector2(900f, 32f), new Vector2(0f, -56f), new Vector2(0.5f, 0.5f));
            detail.text = "";

            DeathCard card = root.AddComponent<DeathCard>();
            card.Configure(canvas, scrim, headline, detail, 0.30f, 1.60f, 0.40f, 0.82f);
            canvas.enabled = false;
            return root;
        }

        private static GameObject BuildCurtain()
        {
            GameObject root = new GameObject(SceneCurtain.RootName, typeof(RectTransform));
            GraphicRaycaster raycaster;
            CanvasScaler scaler;
            Canvas canvas = MenuUiBuilder.Canvas(root, SceneCurtain.CanvasSortingOrder, false, out raycaster, out scaler);
            Image fill = MenuUiBuilder.Fill(root.transform, "Fill", new Color(0.015f, 0.015f, 0.02f, 1f));
            SceneCurtain curtain = root.AddComponent<SceneCurtain>();
            curtain.Configure(canvas, fill, 0.16f, 0.34f, true);
            return root;
        }

        // ---------------------------------------------------------------- screens

        private static MenuScreen BuildPauseScreen(RectTransform parent, MenuScreenStack stack)
        {
            RectTransform screen = MenuUiBuilder.Stretch(parent, "PauseScreen");
            Image scrim = MenuUiBuilder.Fill(screen, "Scrim", MenuTheme.Scrim);
            scrim.raycastTarget = true;   // a click on the dimmed game must not fall through to whatever is under it

            const float ButtonsTop = 108f;
            const float Rows = 5f;
            float columnHeight = Rows * MenuTheme.ButtonHeight + (Rows - 1f) * MenuTheme.ButtonGap;
            float panelHeight = ButtonsTop + columnHeight + MenuTheme.PanelPadding;

            RectTransform panel = MenuUiBuilder.Centred(screen, "Panel", new Vector2(MenuTheme.PanelWidth, panelHeight), Vector2.zero);
            Image plate = panel.gameObject.AddComponent<Image>();
            plate.sprite = MenuUiBuilder.White;
            plate.color = MenuTheme.Panel;
            plate.raycastTarget = true;

            TextMeshProUGUI heading = MenuUiBuilder.Text(panel, "Heading", MenuUiBuilder.DisplayFont, MenuTheme.HeadingSize,
                MenuTheme.Text, TextAlignmentOptions.Center, new Vector2(MenuTheme.PanelWidth, MenuTheme.HeadingHeight),
                new Vector2(0f, -(MenuTheme.PanelPadding + MenuTheme.HeadingHeight * 0.5f)), new Vector2(0.5f, 1f));
            heading.text = "PAUSED";
            MenuUiBuilder.Block(panel, "Rule", MenuTheme.Rule, new Vector2(MenuTheme.PanelWidth - 64f, 2f),
                new Vector2(0f, -(MenuTheme.PanelPadding + MenuTheme.HeadingHeight + 10f)), new Vector2(0.5f, 1f));

            RectTransform column = MenuUiBuilder.Rect(panel, "Buttons");
            column.anchorMin = new Vector2(0.5f, 1f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            column.sizeDelta = new Vector2(MenuTheme.ButtonWidth, columnHeight);
            column.anchoredPosition = new Vector2(0f, -ButtonsTop);

            float step = MenuTheme.ButtonHeight + MenuTheme.ButtonGap;
            MenuButtonParts resume = MenuUiBuilder.MenuButton(column, "Resume", "Resume", 0f * step, stack);
            MenuButtonParts settings = MenuUiBuilder.MenuButton(column, "Settings", "Settings", 1f * step, stack);
            MenuButtonParts hub = MenuUiBuilder.MenuButton(column, "ReturnToHub", "Return to the cloister", 2f * step, stack);
            MenuButtonParts title = MenuUiBuilder.MenuButton(column, "QuitToTitle", "Quit to the title", 3f * step, stack);
            MenuButtonParts quit = MenuUiBuilder.MenuButton(column, "QuitToDesktop", "Quit to the desktop", 4f * step, stack);
            MenuUiBuilder.LinkVertical(new Selectable[] { resume.Button, settings.Button, hub.Button, title.Button, quit.Button });

            TextMeshProUGUI hint = MenuUiBuilder.Text(screen, "Hint", MenuUiBuilder.BodyFont, MenuTheme.LabelSize, MenuTheme.Dim,
                TextAlignmentOptions.Center, new Vector2(1400f, 28f), new Vector2(0f, 64f), new Vector2(0.5f, 0f));
            hint.text = "Esc / Start  resume";

            PauseMenuScreen screenComponent = screen.gameObject.AddComponent<PauseMenuScreen>();
            screenComponent.Configure(resume.Button, settings.Button, hub.Button, title.Button, quit.Button, heading, hint);
            screenComponent.ConfigureScreen(MenuTheme.Pause, resume.Button, true);
            return screenComponent;
        }

        private static MenuScreen BuildConfirmScreen(RectTransform parent, MenuScreenStack stack)
        {
            RectTransform screen = MenuUiBuilder.Stretch(parent, "ConfirmScreen");
            Image scrim = MenuUiBuilder.Fill(screen, "Scrim", new Color(0.02f, 0.02f, 0.025f, 0.72f));
            scrim.raycastTarget = true;

            RectTransform panel = MenuUiBuilder.Centred(screen, "Panel", new Vector2(660f, 268f), Vector2.zero);
            Image plate = panel.gameObject.AddComponent<Image>();
            plate.sprite = MenuUiBuilder.White;
            plate.color = MenuTheme.Panel;
            plate.raycastTarget = true;

            TextMeshProUGUI prompt = MenuUiBuilder.Text(panel, "Prompt", MenuUiBuilder.BodyFont, MenuTheme.BodySize,
                MenuTheme.Text, TextAlignmentOptions.Top, new Vector2(660f - 2f * MenuTheme.PanelPadding, 120f),
                new Vector2(0f, -(MenuTheme.PanelPadding + 60f)), new Vector2(0.5f, 1f));
            prompt.text = "";

            MenuButtonParts cancel = MenuUiBuilder.MenuButton(panel, "Cancel", "Stay", 0f, stack, 280f, MenuTheme.ButtonHeight);
            MenuButtonParts confirm = MenuUiBuilder.MenuButton(panel, "Confirm", "Leave", 0f, stack, 280f, MenuTheme.ButtonHeight);
            PlaceBottom(cancel, -150f);
            PlaceBottom(confirm, 150f);
            MenuUiBuilder.LinkHorizontal(new Selectable[] { cancel.Button, confirm.Button });

            ConfirmScreen screenComponent = screen.gameObject.AddComponent<ConfirmScreen>();
            screenComponent.Configure(prompt, confirm.Button, confirm.Label, cancel.Button);
            // Focus starts on Cancel: a reflexive Enter/A must not throw a fight away.
            screenComponent.ConfigureScreen(MenuTheme.Confirm, cancel.Button, true);
            return screenComponent;
        }

        private static MenuScreen BuildSettingsScreen(RectTransform parent, MenuScreenStack stack)
        {
            RectTransform screen = MenuUiBuilder.Stretch(parent, "SettingsScreen");
            Image scrim = MenuUiBuilder.Fill(screen, "Scrim", MenuTheme.Scrim);
            scrim.raycastTarget = true;

            RectTransform panel = MenuUiBuilder.Centred(screen, "Panel", new Vector2(820f, 480f), Vector2.zero);
            Image plate = panel.gameObject.AddComponent<Image>();
            plate.sprite = MenuUiBuilder.White;
            plate.color = MenuTheme.Panel;
            plate.raycastTarget = true;

            TextMeshProUGUI heading = MenuUiBuilder.Text(panel, "Heading", MenuUiBuilder.DisplayFont, MenuTheme.HeadingSize,
                MenuTheme.Text, TextAlignmentOptions.Center, new Vector2(820f, MenuTheme.HeadingHeight),
                new Vector2(0f, -(MenuTheme.PanelPadding + MenuTheme.HeadingHeight * 0.5f)), new Vector2(0.5f, 1f));
            heading.text = "SETTINGS";
            MenuUiBuilder.Block(panel, "Rule", MenuTheme.Rule, new Vector2(820f - 64f, 2f),
                new Vector2(0f, -(MenuTheme.PanelPadding + MenuTheme.HeadingHeight + 10f)), new Vector2(0.5f, 1f));

            TextMeshProUGUI body = MenuUiBuilder.Text(panel, "Body", MenuUiBuilder.BodyFont, MenuTheme.BodySize, MenuTheme.Dim,
                TextAlignmentOptions.TopLeft, new Vector2(820f - 2f * MenuTheme.PanelPadding, 240f),
                new Vector2(0f, -(MenuTheme.PanelPadding + MenuTheme.HeadingHeight + 24f + 120f)), new Vector2(0.5f, 1f));
            body.text = "";

            MenuButtonParts back = MenuUiBuilder.MenuButton(panel, "Back", "Back", 0f, stack, 280f, MenuTheme.ButtonHeight);
            PlaceBottom(back, 0f);
            MenuUiBuilder.LinkVertical(new Selectable[] { back.Button });

            SettingsPlaceholderScreen screenComponent = screen.gameObject.AddComponent<SettingsPlaceholderScreen>();
            screenComponent.Configure(body, back.Button);
            screenComponent.ConfigureScreen(MenuTheme.Settings, back.Button, true);
            return screenComponent;
        }

        private static MenuScreen BuildTitleScreen(RectTransform parent, MenuScreenStack stack)
        {
            RectTransform screen = MenuUiBuilder.Stretch(parent, "TitleScreen");
            // A soft wash rather than the pause scrim: Title.unity is the backdrop, and when it is not in the build this
            // is also the only thing standing between the player and an empty frame.
            Image wash = MenuUiBuilder.Fill(screen, "Wash", new Color(0.02f, 0.02f, 0.025f, 0.55f));
            wash.raycastTarget = true;

            TextMeshProUGUI wordmark = MenuUiBuilder.Text(screen, "Wordmark", MenuUiBuilder.DisplayFont, MenuTheme.TitleWordmarkSize,
                MenuTheme.Text, TextAlignmentOptions.Center, new Vector2(1400f, 120f), new Vector2(0f, -260f), new Vector2(0.5f, 1f));
            wordmark.text = "BELLWROUGHT";
            wordmark.characterSpacing = 16f;
            MenuUiBuilder.Block(screen, "Rule", MenuTheme.Rule, new Vector2(520f, 2f), new Vector2(0f, -336f), new Vector2(0.5f, 1f));

            RectTransform column = MenuUiBuilder.Rect(screen, "Buttons");
            column.anchorMin = new Vector2(0.5f, 1f);
            column.anchorMax = new Vector2(0.5f, 1f);
            column.pivot = new Vector2(0.5f, 1f);
            float step = MenuTheme.ButtonHeight + MenuTheme.ButtonGap;
            column.sizeDelta = new Vector2(MenuTheme.ButtonWidth, 3f * MenuTheme.ButtonHeight + 2f * MenuTheme.ButtonGap);
            column.anchoredPosition = new Vector2(0f, -430f);

            MenuButtonParts cont = MenuUiBuilder.MenuButton(column, "Continue", "Enter The Unrung Cloister", 0f * step, stack);
            MenuButtonParts settings = MenuUiBuilder.MenuButton(column, "Settings", "Settings", 1f * step, stack);
            MenuButtonParts quit = MenuUiBuilder.MenuButton(column, "Quit", "Quit to the desktop", 2f * step, stack);
            MenuUiBuilder.LinkVertical(new Selectable[] { cont.Button, settings.Button, quit.Button });

            // MenuUiBuilder.Text pivots its rect at its CENTRE, so a corner-anchored rect has to be pushed in by half
            // its own width or it hangs off the screen. The first capture proved it: the build stamp's rect centre sat
            // 48 px from the right edge, the rect was 900 wide, and the right-aligned string rendered at x ≈ 2322 on a
            // 1920 px screen — invisible. Half the width plus the margin puts its right edge on the margin.
            const float BuildWidth = 900f;
            const float BuildMargin = 48f;
            TextMeshProUGUI build = MenuUiBuilder.Text(screen, "Build", MenuUiBuilder.BodyFont, MenuTheme.LabelSize, MenuTheme.Dim,
                TextAlignmentOptions.Right, new Vector2(BuildWidth, 26f),
                new Vector2(-(BuildMargin + BuildWidth * 0.5f), 40f), new Vector2(1f, 0f));
            build.text = "";

            TitleMenuScreen screenComponent = screen.gameObject.AddComponent<TitleMenuScreen>();
            screenComponent.Configure(wordmark, build, cont.Button, cont.Label, settings.Button, quit.Button);
            // PausesGame false: GameFlow.CanPause is false in Title, so asking would only log a refusal.
            screenComponent.ConfigureScreen(MenuTheme.Title, cont.Button, false);
            return screenComponent;
        }

        // ---------------------------------------------------------------- helpers

        private static void PlaceBottom(MenuButtonParts parts, float x)
        {
            RectTransform rt = parts.Rect;
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, MenuTheme.PanelPadding);
            if (parts.Label != null)
            {
                parts.Label.alignment = TextAlignmentOptions.Center;
                parts.Label.rectTransform.anchoredPosition = Vector2.zero;
            }
            if (parts.Caret != null) parts.Caret.rectTransform.anchoredPosition = new Vector2(MenuTheme.CaretWidth * 0.5f + 6f, 0f);
        }

        private static void DestroyRoot(Scene scene, string name)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] != null && roots[i].name == name) Object.DestroyImmediate(roots[i]);
        }

        private static string FaceName(TMP_FontAsset asset)
        {
            if (asset == null) return "(none)";
            string family = asset.faceInfo.familyName;
            return string.IsNullOrEmpty(family) ? asset.name : family;
        }
    }
}
