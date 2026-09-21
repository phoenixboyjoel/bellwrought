// Bellwrought.Tests.EditMode.Menus — assertions about what the D2 generators actually wrote to disk, and one source
// audit that pins the trap this lane is most likely to ship broken.
//
//   * Scenes/Bootstrap.unity carries the screen stack, the pause router and the curtain, on canvases that sort above
//     the HUD's 10 — the ordering is the whole reason the menu is hosted in Bootstrap and not in three content scenes.
//   * every menu button is reachable by pad: explicit navigation, a cancel relay, a focus caret, a label at or above
//     the A5 §7.4 18 pt floor.
//   * Scenes/Title.unity exists, has a camera and an AudioListener, and brings no second EventSystem.
//   * NO SCALED TIME anywhere under Scripts/UI/Menus or Scripts/UI/Transition. At Time.timeScale 0 — which is exactly
//     when a pause menu exists — Time.deltaTime is 0 and WaitForSeconds never returns, so one Time.deltaTime in menu
//     code is a menu that cannot animate, or worse, cannot close. A grep is a crude gate; it is also the only one that
//     cannot be argued with.
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Bellwrought.Core;
using Bellwrought.Menus;
using Bellwrought.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Tests.EditMode.Menus
{
    [TestFixture]
    [Category("F2")]
    [Category("Menus")]
    public sealed class MenuAssetTests
    {
        /// <summary>HudPrefabGenerator sets the HUD canvas to 10; every menu surface must sort above it.</summary>
        private const int HudSortingOrder = 10;

        private Scene _scene;
        private bool _opened;

        private void Open(string path)
        {
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), path + " has not been generated; run Tools\\regenerate_unity_content.ps1");
            _scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            _opened = _scene.IsValid();
            Assert.IsTrue(_opened, "could not open " + path);
        }

        [TearDown]
        public void TearDown()
        {
            if (_opened && _scene.IsValid()) EditorSceneManager.CloseScene(_scene, true);
            _opened = false;
        }

        private List<T> All<T>() where T : Component
        {
            List<T> found = new List<T>();
            GameObject[] roots = _scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++) found.AddRange(roots[i].GetComponentsInChildren<T>(true));
            return found;
        }

        // ---------------------------------------------------------------- Bootstrap

        [Test]
        public void BootstrapHostsOneScreenStackAndOneCurtain()
        {
            Open(ScenePaths.Bootstrap);
            List<MenuScreenStack> stacks = All<MenuScreenStack>();
            Assert.AreEqual(1, stacks.Count, "exactly one screen stack, in the scene that is never unloaded");
            Assert.AreEqual(1, All<MenuInputRouter>().Count, "exactly one pause router");
            Assert.AreEqual(1, All<SceneCurtain>().Count, "exactly one loading curtain");
            Assert.AreEqual(1, All<EventSystem>().Count, "Bootstrap still owns the project's only EventSystem");
        }

        [Test]
        public void TheMenuAndCurtainCanvasesSortAboveTheHud()
        {
            Open(ScenePaths.Bootstrap);
            Canvas menu = All<MenuScreenStack>()[0].GetComponent<Canvas>();
            Canvas curtain = All<SceneCurtain>()[0].GetComponent<Canvas>();
            Assert.IsNotNull(menu, "the stack's canvas");
            Assert.IsNotNull(curtain, "the curtain's canvas");
            Assert.Greater(menu.sortingOrder, HudSortingOrder, "the pause menu must draw over the HUD");
            Assert.AreEqual(MenuScreenStack.CanvasSortingOrder, menu.sortingOrder);
            Assert.Greater(curtain.sortingOrder, menu.sortingOrder, "the curtain covers the menu as well as the game");
            Assert.AreEqual(SceneCurtain.CanvasSortingOrder, curtain.sortingOrder);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, menu.renderMode, "no content-scene camera exists for Bootstrap to render through");
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, curtain.renderMode);
        }

        [Test]
        public void TheFourScreensAreBuiltAndIdentified()
        {
            Open(ScenePaths.Bootstrap);
            List<MenuScreen> screens = All<MenuScreen>();
            Assert.AreEqual(4, screens.Count, "Pause, Confirm, Settings and Title");
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < screens.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(screens[i].ScreenId), screens[i].name + " has no id and could never be pushed by name");
                Assert.IsTrue(ids.Add(screens[i].ScreenId), "duplicate screen id " + screens[i].ScreenId);
                Assert.IsNotNull(screens[i].InitialFocus, screens[i].ScreenId + " has no initial focus: a pad could never reach it");
                Assert.IsFalse(screens[i].gameObject.activeSelf, screens[i].ScreenId + " must ship inactive; the stack activates it");
            }
            CollectionAssert.AreEquivalent(
                new[] { MenuTheme.Pause, MenuTheme.Confirm, MenuTheme.Settings, MenuTheme.Title },
                new List<string>(ids));
        }

        [Test]
        public void ThePauseScreenHasTheFiveButtonsTheUserAskedFor()
        {
            Open(ScenePaths.Bootstrap);
            PauseMenuScreen pause = All<PauseMenuScreen>()[0];
            Assert.IsNotNull(pause.ResumeButton, "Resume");
            Assert.IsNotNull(pause.SettingsButton, "Settings");
            Assert.IsNotNull(pause.ReturnToHubButton, "Return to Hub");
            Assert.IsNotNull(pause.QuitToTitleButton, "Quit to Title");
            Assert.IsNotNull(pause.QuitToDesktopButton, "Quit to Desktop");
            Assert.AreSame(pause.ResumeButton, pause.InitialFocus, "focus opens on Resume");
            Assert.IsTrue(pause.PausesGame);
        }

        [Test]
        public void TheConfirmDialogOpensOnCancelNotOnConfirm()
        {
            Open(ScenePaths.Bootstrap);
            ConfirmScreen confirm = All<ConfirmScreen>()[0];
            Assert.IsNotNull(confirm.ConfirmButton);
            Assert.IsNotNull(confirm.CancelButton);
            Assert.AreSame(confirm.CancelButton, confirm.InitialFocus,
                "a reflexive Enter/A on the confirm dialog must not be able to abandon a fight");
        }

        [Test]
        public void TheTitleScreenDoesNotAskToPause()
        {
            Open(ScenePaths.Bootstrap);
            TitleMenuScreen title = All<TitleMenuScreen>()[0];
            Assert.IsFalse(title.PausesGame, "GameFlow.CanPause is false in Title; asking would only log a refusal");
            Assert.IsFalse(title.OnBackRequested(), "there is nothing above the title to back out to");
            Assert.IsNotNull(title.ContinueButton);
            Assert.IsNotNull(title.SettingsButton);
            Assert.IsNotNull(title.QuitButton);
        }

        [Test]
        public void EveryMenuButtonIsReachableByPad()
        {
            Open(ScenePaths.Bootstrap);
            List<MenuScreen> screens = All<MenuScreen>();
            int checkedButtons = 0;
            for (int s = 0; s < screens.Count; s++)
            {
                Button[] buttons = screens[s].GetComponentsInChildren<Button>(true);
                Assert.Greater(buttons.Length, 0, screens[s].ScreenId + " has no buttons");
                for (int i = 0; i < buttons.Length; i++)
                {
                    Button b = buttons[i];
                    string who = screens[s].ScreenId + "/" + b.name;
                    Assert.AreEqual(Navigation.Mode.Explicit, b.navigation.mode, who + ": navigation must be explicit, not automatic");
                    if (buttons.Length > 1)
                    {
                        bool linked = b.navigation.selectOnUp != null || b.navigation.selectOnDown != null
                            || b.navigation.selectOnLeft != null || b.navigation.selectOnRight != null;
                        Assert.IsTrue(linked, who + ": has no neighbour, so focus can fall out of the screen");
                    }
                    Assert.IsNotNull(b.GetComponent<MenuCancelRelay>(), who + ": pad B would not back out (the UI module sends cancel to the SELECTED object, not up the hierarchy)");
                    Assert.IsNotNull(b.GetComponent<MenuButtonCaret>(), who + ": colour tint alone is a poor focus cue");
                    Assert.AreEqual(Selectable.Transition.ColorTint, b.transition, who);
                    TextMeshProUGUI label = b.GetComponentInChildren<TextMeshProUGUI>(true);
                    Assert.IsNotNull(label, who + ": no label");
                    Assert.GreaterOrEqual(label.fontSize, MenuTheme.LabelSize, who + ": under the A5 §7.4 label floor");
                    Assert.IsNotEmpty(label.text.Trim(), who + ": blank label");
                    checkedButtons++;
                }
            }
            Assert.GreaterOrEqual(checkedButtons, 11, "5 pause + 2 confirm + 1 settings + 3 title");
        }

        [Test]
        public void TheMenuUsesTheD015Faces()
        {
            Open(ScenePaths.Bootstrap);
            PauseMenuScreen pause = All<PauseMenuScreen>()[0];
            TextMeshProUGUI[] texts = pause.GetComponentsInChildren<TextMeshProUGUI>(true);
            Assert.Greater(texts.Length, 0);
            int named = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                Assert.IsNotNull(texts[i].font, texts[i].name + " has no font asset");
                string family = texts[i].font.faceInfo.familyName;
                if (family == "Alegreya SC" || family == "Inter") named++;
            }
            Assert.AreEqual(texts.Length, named, "every menu surface carries a D-015 face, not TMP's default");
        }

        [Test]
        public void NoScreenElementHangsOffTheReferenceFrame()
        {
            // The first preview capture caught a real one: the title's build stamp was a 900 px rect anchored to the
            // bottom-RIGHT corner but pivoted at its centre and offset by only the 48 px margin, so its centre sat at
            // x 1872 and the right-aligned string rendered at x ≈ 2322 on a 1920 px screen. Nothing failed, nothing
            // logged; the text was simply not there. Anchor arithmetic is checkable, so it is checked.
            Open(ScenePaths.Bootstrap);
            Vector2 reference = UiScaleApplier.ReferenceResolution;
            List<MenuScreen> screens = All<MenuScreen>();
            List<string> offenders = new List<string>();
            for (int s = 0; s < screens.Count; s++)
            {
                RectTransform screen = (RectTransform)screens[s].transform;
                for (int c = 0; c < screen.childCount; c++)
                {
                    RectTransform rt = screen.GetChild(c) as RectTransform;
                    if (rt == null) continue;
                    if (rt.anchorMin != rt.anchorMax) continue;   // stretched: it is the frame, it cannot leave it
                    Vector2 anchor = new Vector2(rt.anchorMin.x * reference.x, rt.anchorMin.y * reference.y);
                    Vector2 size = rt.sizeDelta;
                    float left = anchor.x + rt.anchoredPosition.x - rt.pivot.x * size.x;
                    float bottom = anchor.y + rt.anchoredPosition.y - rt.pivot.y * size.y;
                    string who = screens[s].ScreenId + "/" + rt.name;
                    if (left < -0.01f) offenders.Add(who + ": left edge at " + left);
                    if (left + size.x > reference.x + 0.01f) offenders.Add(who + ": right edge at " + (left + size.x) + " (frame is " + reference.x + ")");
                    if (bottom < -0.01f) offenders.Add(who + ": bottom edge at " + bottom);
                    if (bottom + size.y > reference.y + 0.01f) offenders.Add(who + ": top edge at " + (bottom + size.y) + " (frame is " + reference.y + ")");
                }
            }
            Assert.IsEmpty(offenders, "menu elements outside the 1920x1080 reference frame:\n" + string.Join("\n", offenders.ToArray()));
        }

        // ---------------------------------------------------------------- Title scene

        [Test]
        public void TheTitleSceneIsRealAndBringsNoSecondEventSystem()
        {
            Open(ScenePaths.Title);
            Assert.AreEqual(1, All<TitleSceneRoot>().Count, "one composition root");
            List<Camera> cameras = All<Camera>();
            Assert.AreEqual(1, cameras.Count, "exactly one camera — the reason Quit to Title is no longer a grey frame");
            Assert.AreEqual(CameraClearFlags.SolidColor, cameras[0].clearFlags);
            Assert.AreEqual(1, All<AudioListener>().Count, "one listener");
            Assert.AreEqual(0, All<EventSystem>().Count, "Bootstrap owns the only EventSystem; content scenes add none");
            Assert.AreEqual(0, All<Canvas>().Count, "the title MENU lives on Bootstrap's stack, so it works without this scene");
            Assert.GreaterOrEqual(All<Light>().Count, 2, "the bell needs something to be lit by");
        }

        [Test]
        public void EveryTitleRendererIsOnAnAuthoredMaterial()
        {
            Open(ScenePaths.Title);
            List<Renderer> renderers = All<Renderer>();
            Assert.Greater(renderers.Count, 0);
            for (int i = 0; i < renderers.Count; i++)
            {
                Material m = renderers[i].sharedMaterial;
                Assert.IsNotNull(m, renderers[i].name + " has no material");
                string path = UnityEditor.AssetDatabase.GetAssetPath(m);
                Assert.IsTrue(path.StartsWith("Assets/"),
                    renderers[i].name + " is on a package/built-in material (" + path + "); §28.2 forbids it");
            }
        }

        // ---------------------------------------------------------------- the unscaled-time gate

        [Test]
        public void NoMenuCodeUsesScaledTime()
        {
            string[] folders =
            {
                "Bellwrought/Scripts/UI/Menus",
                "Bellwrought/Scripts/UI/Transition",
            };
            // Time.deltaTime / Time.time / Time.fixedDeltaTime / WaitForSeconds(...) all stop at Time.timeScale 0.
            // Time.unscaledDeltaTime and Time.unscaledTime must not match, hence the negative lookahead on "unscaled".
            Regex scaled = new Regex(@"Time\.(?!unscaled|frameCount|realtimeSinceStartup|timeScale\b)(deltaTime|time\b|fixedDeltaTime|fixedTime|smoothDeltaTime)|\bWaitForSeconds\s*\(");
            List<string> offenders = new List<string>();
            int scanned = 0;
            for (int f = 0; f < folders.Length; f++)
            {
                string dir = Path.Combine(Application.dataPath, folders[f]);
                Assert.IsTrue(Directory.Exists(dir), "missing " + dir);
                string[] files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    scanned++;
                    string[] lines = File.ReadAllLines(files[i]);
                    for (int l = 0; l < lines.Length; l++)
                    {
                        string line = lines[l];
                        int comment = line.IndexOf("//", System.StringComparison.Ordinal);
                        string code = comment >= 0 ? line.Substring(0, comment) : line;
                        if (scaled.IsMatch(code))
                            offenders.Add(Path.GetFileName(files[i]) + ":" + (l + 1) + "  " + line.Trim());
                    }
                }
            }
            Assert.Greater(scanned, 8, "the audit found almost no menu source; the folders moved");
            Assert.IsEmpty(offenders,
                "menu code must use unscaled time — the pause menu exists precisely when Time.timeScale is 0:\n" + string.Join("\n", offenders.ToArray()));
        }
    }
}
