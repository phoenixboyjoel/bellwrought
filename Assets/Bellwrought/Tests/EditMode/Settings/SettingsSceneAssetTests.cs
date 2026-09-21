// Bellwrought.Tests.EditMode.Settings — what the D3 generator actually wrote into Scenes/Bootstrap.unity.
//
// The placeholder is gone, the real screen is under the same id, the runtime that subscribes to SettingsChanged is in
// the scene, and every control is inside the 1920×1080 reference frame. That last one is not paranoia: D2's first
// preview capture found a real element rendering at x ≈ 2322 on a 1920 px screen with no error and no log line, and
// anchor arithmetic is checkable, so it is checked here too — for the whole screen, not only its direct children.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Menus;
using Bellwrought.Presentation;
using Bellwrought.Settings;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Bellwrought.Tests.EditMode.Settings
{
    [TestFixture]
    [Category("F2")]
    [Category("Settings")]
    public sealed class SettingsSceneAssetTests
    {
        private Scene _scene;
        private bool _opened;

        [SetUp]
        public void SetUp()
        {
            string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), ScenePaths.Bootstrap.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), ScenePaths.Bootstrap + " has not been generated; run Tools\\regenerate_unity_content.ps1");
            _scene = EditorSceneManager.OpenScene(ScenePaths.Bootstrap, OpenSceneMode.Additive);
            _opened = _scene.IsValid();
            Assert.IsTrue(_opened, "could not open " + ScenePaths.Bootstrap);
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

        [Test]
        public void TheRealSettingsScreenReplacedThePlaceholder()
        {
            List<SettingsScreen> screens = All<SettingsScreen>();
            Assert.AreEqual(1, screens.Count, "exactly one settings screen");
            Assert.AreEqual(0, All<SettingsPlaceholderScreen>().Count, "D2's placeholder must be gone, not hidden");
            SettingsScreen screen = screens[0];
            Assert.AreEqual(MenuTheme.Settings, screen.ScreenId, "the id the pause and title Settings buttons push");
            Assert.IsTrue(screen.PausesGame);
            Assert.IsNotNull(screen.InitialFocus, "a pad could never reach it");
            Assert.IsFalse(screen.gameObject.activeSelf, "it ships inactive; the stack activates it");
        }

        [Test]
        public void TheStackWillPushItByName()
        {
            MenuScreenStack stack = All<MenuScreenStack>()[0];
            SettingsScreen screen = All<SettingsScreen>()[0];
            List<MenuScreen> registered = new List<MenuScreen>(stack.GetComponentsInChildren<MenuScreen>(true));
            Assert.Contains(screen, registered, "the screen is under the stack's hierarchy");
            Assert.AreSame(stack.ScreenParent, screen.transform.parent, "screens live under ScreenParent");

            // The stack reads its screens from a serialized array in Awake; if the generator failed to re-point the
            // Settings slot, PushById("Settings") would find nothing and both Settings buttons would be dead.
            UnityEditor.SerializedObject so = new UnityEditor.SerializedObject(stack);
            UnityEditor.SerializedProperty list = so.FindProperty("screens");
            Assert.IsNotNull(list, "MenuScreenStack.screens");
            bool found = false;
            for (int i = 0; i < list.arraySize; i++)
                if (ReferenceEquals(list.GetArrayElementAtIndex(i).objectReferenceValue, screen)) found = true;
            Assert.IsTrue(found, "the settings screen is not in the stack's screen list, so PushById(\"Settings\") would fail");
        }

        [Test]
        public void TheRuntimeThatSubscribesToSettingsChangedIsInTheScene()
        {
            Assert.AreEqual(1, All<SettingsRuntime>().Count,
                "without this component SettingsChanged still has zero subscribers and the whole lane is a file editor");
        }

        [Test]
        public void TheScreenHasEveryControlItNeeds()
        {
            SettingsScreen screen = All<SettingsScreen>()[0];
            Assert.AreEqual(SettingsOptionTable.TabNames.Length, screen.TabButtons.Length, "one button per section");
            Assert.AreEqual(SettingsOptionTable.MaxRows, screen.Rows.Length, "one row slot per row of the widest tab");
            Assert.IsNotNull(screen.BackButton);
            Assert.IsNotNull(screen.DefaultsButton);
            Assert.IsNotNull(screen.ApplyDisplayButton);
            Assert.IsNotNull(screen.KeepButton, "no Keep button means an applied display mode can only time out");
            Assert.IsNotNull(screen.RevertButton);
            for (int i = 0; i < screen.Rows.Length; i++)
            {
                Assert.IsNotNull(screen.Rows[i], "row slot " + i);
                Assert.IsNotNull(screen.Rows[i].Button, "row " + i + " has no selectable");
                Assert.IsNotNull(screen.Rows[i].Label, "row " + i + " has no label");
                Assert.IsNotNull(screen.Rows[i].Value, "row " + i + " has no value readout");
                Assert.IsNotEmpty(screen.Rows[i].Label.text.Trim(), "row " + i + " ships blank");
            }
        }

        [Test]
        public void EverySettingsControlIsInsideTheReferenceFrame()
        {
            // Not only the direct children D2's audit checks: every rect on this screen, resolved through its parents,
            // because a settings row is three levels down and a 2322 px label would be just as invisible there.
            SettingsScreen screen = All<SettingsScreen>()[0];
            Vector2 reference = UiScaleApplier.ReferenceResolution;
            List<string> offenders = new List<string>();
            Walk((RectTransform)screen.transform, Vector2.zero, reference, offenders, screen.name);
            Assert.IsEmpty(offenders, "settings controls outside the 1920x1080 reference frame:\n" + string.Join("\n", offenders.ToArray()));
        }

        private static void Walk(RectTransform rt, Vector2 parentOrigin, Vector2 parentSize, List<string> offenders, string path)
        {
            for (int i = 0; i < rt.childCount; i++)
            {
                RectTransform child = rt.GetChild(i) as RectTransform;
                if (child == null) continue;
                string who = path + "/" + child.name;
                Vector2 anchorMin = new Vector2(parentOrigin.x + child.anchorMin.x * parentSize.x, parentOrigin.y + child.anchorMin.y * parentSize.y);
                Vector2 anchorMax = new Vector2(parentOrigin.x + child.anchorMax.x * parentSize.x, parentOrigin.y + child.anchorMax.y * parentSize.y);
                Vector2 size = new Vector2(anchorMax.x - anchorMin.x + child.sizeDelta.x, anchorMax.y - anchorMin.y + child.sizeDelta.y);
                Vector2 anchorPoint = anchorMin + (anchorMax - anchorMin) * child.pivot;
                Vector2 origin = anchorPoint + child.anchoredPosition - new Vector2(child.pivot.x * size.x, child.pivot.y * size.y);

                const float Slack = 0.01f;
                if (origin.x < -Slack) offenders.Add(who + ": left edge at " + origin.x.ToString("0.0"));
                if (origin.y < -Slack) offenders.Add(who + ": bottom edge at " + origin.y.ToString("0.0"));
                if (origin.x + size.x > 1920f + Slack) offenders.Add(who + ": right edge at " + (origin.x + size.x).ToString("0.0") + " (frame is 1920)");
                if (origin.y + size.y > 1080f + Slack) offenders.Add(who + ": top edge at " + (origin.y + size.y).ToString("0.0") + " (frame is 1080)");

                Walk(child, origin, size, offenders, who);
            }
        }

        [Test]
        public void EveryLabelOnTheScreenCarriesADesignFace()
        {
            SettingsScreen screen = All<SettingsScreen>()[0];
            TextMeshProUGUI[] texts = screen.GetComponentsInChildren<TextMeshProUGUI>(true);
            Assert.Greater(texts.Length, 20, "a settings screen with under twenty labels is not a settings screen");
            for (int i = 0; i < texts.Length; i++)
            {
                Assert.IsNotNull(texts[i].font, texts[i].name + " has no font asset");
                string family = texts[i].font.faceInfo.familyName;
                Assert.IsTrue(family == "Alegreya SC" || family == "Inter",
                    texts[i].name + " is on '" + family + "', not a D-015 face");
                Assert.GreaterOrEqual(texts[i].fontSize, MenuTheme.LabelSize, texts[i].name + " is under the A5 §7.4 label floor");
            }
        }

        [Test]
        public void EverySettingsButtonIsReachableByPad()
        {
            // The same audit D2 runs across the whole Bootstrap scene, narrowed to this screen so a failure names it.
            SettingsScreen screen = All<SettingsScreen>()[0];
            Button[] buttons = screen.GetComponentsInChildren<Button>(true);
            Assert.GreaterOrEqual(buttons.Length, SettingsOptionTable.TabNames.Length + SettingsOptionTable.MaxRows + 5,
                "tabs + rows + Back + Restore + Apply + Keep + Revert");
            for (int i = 0; i < buttons.Length; i++)
            {
                Button b = buttons[i];
                Assert.AreEqual(Navigation.Mode.Explicit, b.navigation.mode, b.name + ": navigation must be explicit");
                bool linked = b.navigation.selectOnUp != null || b.navigation.selectOnDown != null
                    || b.navigation.selectOnLeft != null || b.navigation.selectOnRight != null;
                Assert.IsTrue(linked, b.name + ": has no neighbour, so focus can fall out of the screen");
                Assert.IsNotNull(b.GetComponent<MenuCancelRelay>(), b.name + ": pad B would not back out");
                Assert.IsNotNull(b.GetComponent<MenuButtonCaret>(), b.name + ": colour tint alone is a poor focus cue");
            }
        }
    }
}
