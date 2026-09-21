// Bellwrought.Tests.PlayMode.Menus — the D2 escape menu over the REAL generated Bootstrap scene.
//
// These tests load Scenes/Bootstrap.unity itself rather than building a Bootstrap-shaped object in code (the PauseTests
// / HubTests precedent). The whole claim of this lane is "the menu is in Bootstrap, so one menu serves every scene", and
// that claim is only tested if the thing under test is the scene the generator wrote: the real canvas ordering, the real
// screens, the real router, the real curtain.
//
// Waits are on REAL time and on state, never on frame counts and never on WaitForSeconds: batchmode frames are ~1 ms,
// and half of what is asserted here happens at Time.timeScale 0, where scaled time does not advance at all.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Menus;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Menus
{
    [TestFixture]
    [Category("F2")]
    [Category("Menus")]
    public sealed class PauseMenuTests
    {
        private const float LoadTimeout = 40f;
        private string _saveRoot;

        // ---------------------------------------------------------------- fixture

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = false;
            _saveRoot = Path.Combine(Path.GetTempPath(), "bellwrought-d2-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", _saveRoot });
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            LogAssert.ignoreFailingMessages = true;   // other lanes' scenes are in flux; teardown noise is not this lane's claim
            GameFlow flow = GameFlow.Current;
            if (flow != null && flow.IsPaused) flow.SetPaused(false);
            Time.timeScale = 1f;
            yield return UnloadEverything();
            RuntimeCli.OverrideArgumentsForTests(null);
            yield return null;
            yield return null;
            try { if (Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true); } catch (IOException) { }
            LogAssert.ignoreFailingMessages = false;
        }

        private static IEnumerator UnloadEverything()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !ScenePaths.IsKnown(s.path)) continue;
                AsyncOperation op = SceneManager.UnloadSceneAsync(s);
                float deadline = Time.realtimeSinceStartup + 20f;
                while (op != null && !op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
        }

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

        /// <summary>Loads the real Bootstrap and waits for it to settle on the title.</summary>
        private IEnumerator Boot()
        {
            yield return UnloadEverything();   // a failed test leaves its scenes behind; every test starts clean
            Assert.GreaterOrEqual(SceneUtility.GetBuildIndexByScenePath(ScenePaths.Bootstrap), 0,
                ScenePaths.Bootstrap + " is not in the build/editor scene list; run Tools\\regenerate_unity_content.ps1");
            AsyncOperation op = SceneManager.LoadSceneAsync(ScenePaths.Bootstrap, LoadSceneMode.Additive);
            Assert.IsNotNull(op, "could not begin loading " + ScenePaths.Bootstrap);
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(op.isDone, "Bootstrap did not finish loading");
            yield return Until(() => GameFlow.Current != null, 10f, "GameFlow.Current");
            yield return Until(() => MenuScreenStack.Current != null, 10f, "MenuScreenStack.Current (the generated Menus root)");
            // The CLI editor window usually does not hold OS focus, and SimulationDriver pauses the clock on focus loss
            // by default. Left on, the clock would already be paused before any of these tests pauses it (the precedent
            // is InputDeviceTests, which turns it off for the same reason).
            GameFlow.Current.Driver.SetPauseOnFocusLoss(false);
            yield return Until(() => GameFlow.Current.State == GameFlowState.Title, LoadTimeout, "the Title state");
        }

        private static GameFlow Flow => GameFlow.Current;
        private static MenuScreenStack Stack => MenuScreenStack.Current;
        private static MenuInputRouter Router => MenuScreenStack.Current.Router;
        private static SceneCurtain Curtain => UnityEngine.Object.FindFirstObjectByType<SceneCurtain>();

        /// <summary>Goes to the hub and waits until the flow is idle there.</summary>
        private IEnumerator EnterHub()
        {
            Assert.IsTrue(Flow.GoToHub(), "GoToHub refused");
            yield return Until(() => Flow.State == GameFlowState.Hub && !Flow.IsTransitioning, LoadTimeout, "the Hub state");
            yield return RealSeconds(0.25f);   // let HubSceneRoot finish its deferred wiring pass
        }

        // ---------------------------------------------------------------- tests

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheTitleScreenIsUpOnTheTitleState()
        {
            yield return Boot();
            Assert.IsTrue(Stack.IsOpen, "the title state must never be an empty frame with no way out (defect D-6)");
            Assert.AreEqual(MenuTheme.Title, Stack.Top.ScreenId);
            Assert.IsFalse(Flow.IsPaused, "the title does not pause: GameFlow.CanPause is false there");
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            // Escape on the title backs out to nothing, and must not close the only screen the player has.
            Router.SimulatePausePress();
            yield return RealSeconds(0.1f);
            Assert.IsTrue(Stack.IsOpen, "Escape must not be able to dismiss the title screen");
            Assert.AreEqual(MenuTheme.Title, Stack.Top.ScreenId);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator EscapeOpensThePauseMenuFreezesTheClockAndResumesCleanly()
        {
            yield return Boot();
            yield return EnterHub();

            SimulationDriver driver = Flow.Driver;
            Assert.IsFalse(Stack.IsOpen, "entering the hub closed the title screen");
            yield return RealSeconds(0.2f);
            long ticksBefore = driver.Clock.Tick;
            Assert.Greater(ticksBefore, 0L, "the clock is running in the hub before the pause");

            // ---- open
            Router.SimulatePausePress();
            yield return Until(() => Stack.IsOpen, 2f, "the pause menu to open");
            Assert.AreEqual(MenuTheme.Pause, Stack.Top.ScreenId);
            Assert.IsTrue(Flow.IsPaused, "the stack pauses through IGameFlow, so no screen can forget to resume");
            Assert.AreEqual(0f, Time.timeScale, 0.0001f, "SimulationDriver.ApplyPause sets timeScale 0 as secondary safety");
            Assert.IsTrue(driver.Clock.IsPaused);

            // Sample the clock HERE, not before the press. SimulatePausePress -> GameFlow.TogglePause ->
            // SimulationDriver.ApplyPause completes across the frames Until() spends waiting for the screen, and the
            // clock is legitimately still running for those. Sampling before the press conflated that propagation
            // window with the paused window, so the assertion depended on how much real time a previously-run suite
            // had left in the driver's accumulator - it passed alone and failed in a combined run (2026-09-20).
            // Measuring from here is STRICTER, not looser: it asserts exactly zero ticks while actually paused.
            long ticksAtPause = driver.Clock.Tick;
            Assert.LessOrEqual(ticksAtPause - ticksBefore, 4L,
                "pause took " + (ticksAtPause - ticksBefore) + " ticks to reach the clock; it must apply within a frame or two");

            // ---- the menu stays open. Escape reaches the game twice (Gameplay/Pause and the UI module's own
            // */{Cancel}, which resolves to the escape key); if the second one were not dropped the menu would
            // close in the same frame it opened.
            yield return RealSeconds(0.5f);
            Assert.IsTrue(Stack.IsOpen, "the menu closed itself — the one-action-per-frame guard is not holding");
            long ticksWhilePaused = driver.Clock.Tick;
            Assert.AreEqual(ticksAtPause, ticksWhilePaused,
                "the combat clock advanced " + (ticksWhilePaused - ticksAtPause) + " ticks while paused");

            // ---- close
            Router.SimulatePausePress();
            yield return Until(() => !Stack.IsOpen, 2f, "the pause menu to close");
            Assert.IsFalse(Flow.IsPaused);
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);

            long droppedBefore = driver.DroppedCatchUps;
            float realBefore = Time.realtimeSinceStartup;
            yield return RealSeconds(0.4f);
            float elapsed = Time.realtimeSinceStartup - realBefore;
            long gained = driver.Clock.Tick - ticksWhilePaused;
            Assert.Greater(gained, 0L, "the clock did not resume");
            // The accumulator contributes 0 at rate 0, so resuming must not burst through a queue of owed ticks: the
            // ticks gained have to be the ticks that fit in the real seconds that passed, not the paused seconds too.
            long budget = (long)(elapsed * 60f) + 12L;
            Assert.LessOrEqual(gained, budget,
                "the resume ran " + gained + " ticks in " + elapsed + " s of real time (budget " + budget + "): that is a catch-up burst");
            Assert.AreEqual(droppedBefore, driver.DroppedCatchUps, "the resume dropped catch-up steps: there WAS a burst");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator SettingsPushesAndEscapeBacksOutOneLevelAtATime()
        {
            yield return Boot();
            yield return EnterHub();

            Router.SimulatePausePress();
            yield return Until(() => Stack.IsOpen, 2f, "the pause menu");
            PauseMenuScreen pause = (PauseMenuScreen)Stack.Top;
            pause.SettingsButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(2, Stack.Count, "Settings pushes on top of the pause menu, it does not replace it");
            Assert.AreEqual(MenuTheme.Settings, Stack.Top.ScreenId);
            Assert.IsTrue(Flow.IsPaused, "the game stays paused underneath a sub-screen");

            Router.SimulatePausePress();
            yield return Until(() => Stack.Count == 1, 2f, "Settings to close");
            Assert.AreEqual(MenuTheme.Pause, Stack.Top.ScreenId, "back lands on the pause menu, not on the game");
            Assert.IsTrue(Flow.IsPaused);

            Router.SimulatePausePress();
            yield return Until(() => !Stack.IsOpen, 2f, "the pause menu to close");
            Assert.IsFalse(Flow.IsPaused);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator ResumeClosesEverythingFromASubScreen()
        {
            yield return Boot();
            yield return EnterHub();

            Router.SimulatePausePress();
            yield return Until(() => Stack.IsOpen, 2f, "the pause menu");
            Assert.IsTrue(Stack.PushById(MenuTheme.Settings));
            yield return null;
            Stack.CloseAll();
            yield return null;
            Assert.AreEqual(0, Stack.Count);
            Assert.IsFalse(Flow.IsPaused, "CloseAll resumes: the stack owns pause, not the screens");
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator ReturnToHubFromTheArenaAsksFirstAndThenGoesHome()
        {
            yield return Boot();
            // The Morrowfang arena and the cloister are other lanes' scenes and are being rebuilt this wave; what is
            // asserted here is the MENU's behaviour and the flow state, not the health of those scenes.
            LogAssert.ignoreFailingMessages = true;

            Assert.IsTrue(Flow.EnterArena(ScenePaths.Morrowfang), "EnterArena refused");
            yield return Until(() => Flow.State == GameFlowState.Arena && !Flow.IsTransitioning, LoadTimeout, "the Arena state");
            yield return RealSeconds(0.25f);

            Router.SimulatePausePress();
            yield return Until(() => Stack.IsOpen, 3f, "the pause menu in the arena");
            Assert.AreEqual(MenuTheme.Pause, Stack.Top.ScreenId, "one menu serves the arena as well as the hub");
            Assert.IsTrue(Stack.IsFightInProgress, "an arena counts as a fight in progress");

            PauseMenuScreen pause = (PauseMenuScreen)Stack.Top;
            Assert.IsTrue(pause.ReturnToHubButton.interactable, "Return to Hub is available in an arena");
            pause.ReturnToHubButton.onClick.Invoke();
            yield return null;
            Assert.AreEqual(2, Stack.Count, "leaving a fight must ask first");
            Assert.AreEqual(MenuTheme.Confirm, Stack.Top.ScreenId);

            ConfirmScreen confirm = (ConfirmScreen)Stack.Top;
            Assert.IsNotEmpty(confirm.Prompt, "the confirm dialog says what it is about to do");
            confirm.ConfirmButton.onClick.Invoke();

            yield return Until(() => Flow.State == GameFlowState.Hub && !Flow.IsTransitioning, LoadTimeout, "the Hub state");
            Assert.IsFalse(Stack.IsOpen, "the stack closes itself on a scene change");
            Assert.IsFalse(Flow.IsPaused);
            Assert.AreEqual(1f, Time.timeScale, 0.0001f);
            Assert.AreEqual(ScenePaths.Hub, Flow.ActiveScenePath);
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheCurtainCoversTheTransitionInsteadOfCuttingToIt()
        {
            yield return Boot();
            SceneCurtain curtain = Curtain;
            Assert.IsNotNull(curtain, "Bootstrap carries a SceneCurtain");
            yield return Until(() => curtain.IsSubscribed, 5f, "the curtain to find the driver's event bus");
            Assert.IsTrue(Flow.HasFadeGate, "the curtain holds the FadeBegin phase; without it a fade gets one frame");
            yield return Until(() => curtain.IsClear, 5f, "the boot fade to finish");

            int begunBefore = curtain.FadesBegun;
            int endedBefore = curtain.FadesEnded;
            Assert.IsTrue(Flow.GoToHub(), "GoToHub refused");

            float maxAlpha = 0f;
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while ((Flow.State != GameFlowState.Hub || Flow.IsTransitioning) && Time.realtimeSinceStartup < deadline)
            {
                if (curtain.Alpha > maxAlpha) maxAlpha = curtain.Alpha;
                yield return null;
            }
            Assert.AreEqual(GameFlowState.Hub, Flow.State, "timed out entering the hub");
            Assert.GreaterOrEqual(maxAlpha, 0.999f,
                "the curtain never reached full black during the transition (peak " + maxAlpha + "): the cut is still hard");
            Assert.AreEqual(begunBefore + 1, curtain.FadesBegun, "one FadeBegin");
            // FadeEnd is published inside GameFlow.Activate, and off-tick publishes reach presentation on the driver's
            // NEXT Advance — one frame after the state flips. Wait for it rather than sampling the same frame.
            yield return Until(() => curtain.FadesEnded == endedBefore + 1, 5f, "the FadeEnd for the hub");
            yield return Until(() => curtain.IsClear, 5f, "the curtain to clear again");
        }

        [UnityTest]
        [Timeout(180000)]
        public IEnumerator TheStackIsTheOnlyOneAndItSurvivesEveryContentScene()
        {
            yield return Boot();
            List<MenuScreenStack> stacks = new List<MenuScreenStack>(UnityEngine.Object.FindObjectsByType<MenuScreenStack>(FindObjectsSortMode.None));
            Assert.AreEqual(1, stacks.Count, "one stack for the whole game");
            Assert.AreEqual(ScenePaths.Bootstrap, stacks[0].gameObject.scene.path, "hosted in the scene that is never unloaded");
            MenuScreenStack before = MenuScreenStack.Current;

            yield return EnterHub();
            Assert.AreSame(before, MenuScreenStack.Current, "the hub did not bring its own menu");
            Assert.AreEqual(1, UnityEngine.Object.FindObjectsByType<MenuScreenStack>(FindObjectsSortMode.None).Length);

            Router.SimulatePausePress();
            yield return Until(() => Stack.IsOpen, 2f, "the pause menu in the hub");
            PauseMenuScreen pause = (PauseMenuScreen)Stack.Top;
            Assert.IsFalse(pause.ReturnToHubButton.interactable, "Return to Hub is pointless while already in the hub");
            Router.SimulatePausePress();
            yield return Until(() => !Stack.IsOpen, 2f, "the pause menu to close");
        }
    }
}
