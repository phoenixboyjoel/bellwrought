// Bellwrought.Tests.PlayMode.Menus — the Escape key itself, through the project's real Gameplay/Pause binding, the real
// InputRig in the real hub, and the real Bootstrap EventSystem.
//
// Three things are being proved that a SimulatePausePress() test cannot prove:
//   1. Esc and Start actually reach the menu — the router reads Gameplay/Pause off the live rig, not its own fallback.
//   2. ONE toggle per press. Escape also resolves through the EventSystem's UI module, whose default Cancel action is
//      bound to `*/{Cancel}` — a usage that the Keyboard layout puts on the escape key and the Gamepad layout puts on
//      buttonEast. The module dispatches cancel to the SELECTED object, which the instant the menu opens is a menu
//      button. Without the one-action-per-frame claim the menu would open and close in the same frame.
//   3. Pausing does not swallow the first press after unpause. InputSystemSource.SetGameplayEnabled deliberately leaves
//      every action ENABLED and gates in the callbacks instead, because disabling an action while its control is held
//      leaves a stale press cache (verified in PlayMode 2026-09-05). This test holds a control down across the whole
//      pause and asserts the invariant still holds afterwards.
using System;
using System.Collections;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Menus;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Menus
{
    [TestFixture]
    [Category("F2")]
    [Category("Menus")]
    public sealed class MenuInputTests : InputTestFixture
    {
        private const float LoadTimeout = 40f;

        private Keyboard _keyboard;
        private Gamepad _gamepad;
        private string _saveRoot;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _saveRoot = Path.Combine(Path.GetTempPath(), "bellwrought-d2i-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", _saveRoot });
        }

        public override void TearDown()
        {
            GameFlow flow = GameFlow.Current;
            if (flow != null && flow.IsPaused) flow.SetPaused(false);
            Time.timeScale = 1f;
            RuntimeCli.OverrideArgumentsForTests(null);
            try { if (Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true); } catch (IOException) { }
            base.TearDown();
        }

        [UnityTearDown]
        public IEnumerator UnloadScenes()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return UnloadKnownScenes();
            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>
        /// Also called at the start of every test: UnityTearDown and the fixture's own [TearDown] are chained by the
        /// test framework, and rather than depend on which of the two runs first, each test begins from a clean slate.
        /// </summary>
        private static IEnumerator UnloadKnownScenes()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !ScenePaths.IsKnown(s.path)) continue;
                AsyncOperation op = SceneManager.UnloadSceneAsync(s);
                float deadline = Time.realtimeSinceStartup + 20f;
                while (op != null && !op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
            yield return null;
        }

        // ---------------------------------------------------------------- helpers

        private static IEnumerator Until(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "timed out after " + seconds + " s waiting for " + what);
        }

        private static IEnumerator RealSeconds(float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline) yield return null;
        }

        private static GameFlow Flow => GameFlow.Current;
        private static MenuScreenStack Stack => MenuScreenStack.Current;

        private IEnumerator BootIntoTheHub()
        {
            LogAssert.ignoreFailingMessages = true;   // the hub is another lane's scene and is being rebuilt this wave
            yield return UnloadKnownScenes();
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(ScenePaths.Bootstrap), 0,
                ScenePaths.Bootstrap + " is not in the editor scene list; run Tools\\regenerate_unity_content.ps1");
            AsyncOperation op = SceneManager.LoadSceneAsync(ScenePaths.Bootstrap, LoadSceneMode.Additive);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (op != null && !op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            yield return Until(() => GameFlow.Current != null && MenuScreenStack.Current != null, 10f, "Bootstrap's flow and menu stack");
            // The CLI editor window rarely holds OS focus, and the driver pauses on focus loss by default; left on, the
            // clock would already be paused before the menu ever pauses it (InputDeviceTests turns it off for this too).
            Flow.Driver.SetPauseOnFocusLoss(false);
            yield return Until(() => Flow.State == GameFlowState.Title, LoadTimeout, "the Title state");
            Assert.IsTrue(Flow.GoToHub(), "GoToHub refused");
            yield return Until(() => Flow.State == GameFlowState.Hub && !Flow.IsTransitioning, LoadTimeout, "the Hub state");
            yield return RealSeconds(0.3f);           // HubSceneRoot's deferred wiring pass, and the router's rig probe
        }

        private static InputRig LiveRig()
        {
            return UnityEngine.Object.FindFirstObjectByType<InputRig>(FindObjectsInactive.Exclude);
        }

        // ---------------------------------------------------------------- tests

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator EscapeTogglesThePauseMenuExactlyOncePerPress()
        {
            yield return BootIntoTheHub();
            LogAssert.ignoreFailingMessages = false;

            MenuInputRouter router = Stack.Router;
            Assert.IsNotNull(router, "the generated Menus root carries a router");
            yield return Until(() => router.BoundRig != null, 5f, "the router to find the hub's InputRig");
            Assert.IsFalse(router.UsingFallbackBinding,
                "the router must read the project's Gameplay/Pause action, not its own fallback binding, when a rig is live");
            Assert.IsFalse(Stack.IsOpen);

            // ---- one press opens it
            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Assert.IsTrue(Stack.IsOpen, "Escape did not open the pause menu");
            Assert.AreEqual(MenuTheme.Pause, Stack.Top.ScreenId);
            Assert.IsTrue(Flow.IsPaused);

            // ---- and it stays open: the EventSystem's own cancel (also bound to escape through */{Cancel}) is dropped
            yield return RealSeconds(0.5f);
            Assert.IsTrue(Stack.IsOpen, "the menu opened and closed again — Escape acted twice in one frame");
            Assert.AreEqual(1, Stack.Count);
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsTrue(Stack.IsOpen, "releasing Escape must not close the menu");

            // ---- a second press closes it
            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Assert.IsFalse(Stack.IsOpen, "Escape did not close the pause menu");
            Assert.IsFalse(Flow.IsPaused);
            Release(_keyboard.escapeKey);
            yield return null;
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator StartOnThePadOpensTheSameMenu()
        {
            yield return BootIntoTheHub();
            LogAssert.ignoreFailingMessages = false;

            yield return Until(() => Stack.Router.BoundRig != null, 5f, "the router to find the hub's InputRig");
            Press(_gamepad.startButton);
            yield return null;
            yield return null;
            Assert.IsTrue(Stack.IsOpen, "Start did not open the pause menu");
            Assert.AreEqual(MenuTheme.Pause, Stack.Top.ScreenId);
            Release(_gamepad.startButton);
            yield return null;

            Press(_gamepad.startButton);
            yield return null;
            yield return null;
            Assert.IsFalse(Stack.IsOpen, "Start did not close the pause menu");
            Release(_gamepad.startButton);
            yield return null;
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator KeyboardAndPadBothMoveTheFocusAndSubmitTheRow()
        {
            yield return BootIntoTheHub();
            LogAssert.ignoreFailingMessages = false;

            yield return Until(() => Stack.Router.BoundRig != null, 5f, "the router to find the hub's InputRig");
            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Assert.IsTrue(Stack.IsOpen, "Escape opened the pause menu");
            Release(_keyboard.escapeKey);
            yield return null;

            PauseMenuScreen pause = (PauseMenuScreen)Stack.Top;
            EventSystem events = EventSystem.current;
            Assert.IsNotNull(events, "Bootstrap's EventSystem");
            yield return Until(() => events.currentSelectedGameObject == pause.ResumeButton.gameObject, 2f,
                "focus to open on Resume");

            // ---- keyboard
            yield return Move(_keyboard.downArrowKey);
            Assert.AreEqual(pause.SettingsButton.gameObject, events.currentSelectedGameObject,
                "the down arrow did not move the focus");

            // ---- pad
            yield return Move(_gamepad.dpad.down);
            Assert.AreEqual(pause.ReturnToHubButton.gameObject, events.currentSelectedGameObject,
                "the pad d-pad did not move the focus");

            // ---- and back up to Resume, then submit it
            yield return Move(_keyboard.upArrowKey);
            yield return Move(_keyboard.upArrowKey);
            Assert.AreEqual(pause.ResumeButton.gameObject, events.currentSelectedGameObject, "up twice returns to Resume");

            Press(_keyboard.enterKey);
            yield return null;
            yield return null;
            Release(_keyboard.enterKey);
            yield return Until(() => !Stack.IsOpen, 2f, "Submit on Resume to close the menu");
            Assert.IsFalse(Flow.IsPaused, "Resume unpaused the game");
            Assert.IsNull(EventSystem.current.currentSelectedGameObject,
                "the stack clears the selection when it closes, so stray Navigate/Submit cannot reach a hidden menu");
        }

        /// <summary>One navigation step: press, let the UI module act, release, settle.</summary>
        private IEnumerator Move(UnityEngine.InputSystem.Controls.ButtonControl control)
        {
            Press(control);
            yield return null;
            yield return null;
            Release(control);
            yield return null;
        }

        [UnityTest]
        [Timeout(240000)]
        public IEnumerator PausingDoesNotSwallowTheFirstPressAfterUnpause()
        {
            yield return BootIntoTheHub();
            LogAssert.ignoreFailingMessages = false;

            InputRig rig = LiveRig();
            Assert.IsNotNull(rig, "the hub carries an InputRig");
            InputActionMap gameplay = rig.Source.GameplayMap;
            InputAction dodge = gameplay.FindAction(InputActionNames.Dodge, true);   // <Keyboard>/space

            // Hold a control down across the whole pause: this is the exact shape of the 2026-09-05 regression.
            Press(_keyboard.spaceKey);
            yield return null;
            Assert.IsTrue(dodge.IsPressed(), "the held control is seen before the pause");

            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Assert.IsTrue(Stack.IsOpen, "Escape opened the menu");
            Assert.IsTrue(Flow.IsPaused);
            Assert.IsFalse(rig.IsGameplayEnabled, "gameplay capture is gated while paused");
            var actions = gameplay.actions;
            for (int i = 0; i < actions.Count; i++)
                Assert.IsTrue(actions[i].enabled,
                    "Gameplay/" + actions[i].name + " was DISABLED during the pause; that is what leaves a stale press cache");
            Release(_keyboard.escapeKey);
            yield return null;

            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Assert.IsFalse(Stack.IsOpen, "Escape closed the menu");
            Assert.IsFalse(Flow.IsPaused);
            yield return Until(() => rig.IsGameplayEnabled, 2f, "gameplay capture to come back");
            Release(_keyboard.escapeKey);
            yield return null;

            // The first press after the unpause must land.
            Release(_keyboard.spaceKey);
            yield return null;
            Press(_keyboard.spaceKey);
            yield return null;
            Assert.IsTrue(dodge.WasPressedThisFrame(),
                "the first press after unpause was swallowed — the action was re-enabled while its control was held");
            Release(_keyboard.spaceKey);
            yield return null;
        }
    }
}
