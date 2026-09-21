// Bellwrought.Tests.PlayMode.Settings — the claims that only a running game can settle.
//
//   * a document change reaches a LIVE AudioRouter, a LIVE AccessibilityService and the display backend;
//   * an AccessibilityService that wakes up AFTER the runtime — which is every content scene — adopts the document
//     instead of running for the rest of the session on the values baked into its prefab;
//   * the accessibility write-back closes the loop without a loop: setting a value through Presentation lands in the
//     document, and does not bounce back and forth forever;
//   * THE ONE THAT MATTERS: the display revert countdown fires at Time.timeScale = 0. Batchmode PlayMode frames are
//     about a millisecond and WaitForEndOfFrame never fires, so this waits on REAL time, never on frame counts.
using System;
using System.Collections;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Presentation;
using Bellwrought.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Settings
{
    [TestFixture]
    [Category("F2")]
    [Category("Settings")]
    public sealed class SettingsApplyTests
    {
        private string _root;
        private EventBus _bus;
        private CombatClock _clock;
        private SettingsService _service;
        private GameObject _runtimeGo;
        private SettingsRuntime _runtime;
        private RecordingDisplayBackend _display;
        private GameObject _audioGo;
        private AudioRouter _router;
        private GameObject _accessGo;
        private AccessibilityService _accessibility;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bellwrought-d3-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _bus = new EventBus();
            _clock = new CombatClock(11u);
            _service = new SettingsService(_root, _bus, _clock);
            _service.Load();

            _audioGo = new GameObject("AudioRouter");
            _router = _audioGo.AddComponent<AudioRouter>();
            _router.Initialize();

            _accessGo = new GameObject("Accessibility");
            _accessibility = _accessGo.AddComponent<AccessibilityService>();

            _runtimeGo = new GameObject("SettingsRuntime");
            _runtime = _runtimeGo.AddComponent<SettingsRuntime>();
            _display = new RecordingDisplayBackend();
            _runtime.Display = _display;
            _runtime.BindService(_service);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            AccessibilityService.DefaultStore = null;
            if (_runtimeGo != null) UnityEngine.Object.DestroyImmediate(_runtimeGo);
            if (_audioGo != null) UnityEngine.Object.DestroyImmediate(_audioGo);
            if (_accessGo != null) UnityEngine.Object.DestroyImmediate(_accessGo);
            if (_bus != null) _bus.Dispose();
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { }
        }

        private static IEnumerator RealSeconds(float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < deadline) yield return null;
        }

        private static IEnumerator Until(Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "timed out after " + seconds + " s waiting for " + what);
        }

        private SettingsData Edit()
        {
            return SettingsService.Clone(_service.Current);
        }

        // ---------------------------------------------------------------- the apply reaches real objects

        // NOTE ON COUNTS. The runtime applies to every live AudioRouter and AccessibilityService in every loaded scene,
        // which is the behaviour a content scene needs. It also means these counters are NOT this fixture's private
        // property: a full-suite run with another assembly's scene still loaded legitimately reports two routers. An
        // earlier version of this file asserted "== 1" and went red in exactly that case — the count is therefore
        // ">= 1", and what the test actually pins is the state of the objects this fixture owns.
        [Test]
        public void BindingTheServiceAppliesEverythingOnce()
        {
            Assert.GreaterOrEqual(_runtime.Applies, 1, "binding must push the loaded document into the game immediately");
            Assert.GreaterOrEqual(_runtime.LastRoutersApplied, 1, "at least the AudioRouter this fixture owns was written to");
            Assert.GreaterOrEqual(_runtime.LastAccessibilityApplied, 1, "the live AccessibilityService was reloaded");
            Assert.GreaterOrEqual(_display.GraphicsApplies, 1);
            Assert.GreaterOrEqual(_display.WindowApplies, 1, "the saved window mode is applied at boot");
            Assert.AreEqual(_service.Current.audio.mono, _router.Mono, "the document reached THIS router");
            Assert.AreEqual(_service.Current.accessibility.uiScale, _accessibility.Current.uiScale, 1e-5f,
                "the document reached THIS accessibility service");
        }

        [Test]
        public void AnAudioChangeReachesTheLiveRouter()
        {
            int before = _runtime.Applies;
            Assert.IsFalse(_router.Mono, "the default document is a stereo mix");
            SettingsData next = Edit();
            next.audio.mono = true;
            next.audio.master = 0.5f;
            _service.Apply(next);
            Assert.Greater(_runtime.Applies, before, "SettingsService.Changed reached the runtime");
            Assert.IsTrue(_router.Mono, "the mono switch is on the live router, not only in the file");
            Assert.GreaterOrEqual(_runtime.LastRoutersApplied, 1);
        }

        [Test]
        public void AnAccessibilityChangeReachesTheLiveService()
        {
            Assert.AreEqual(1f, _accessibility.Current.uiScale, 1e-5f, "starts at the document's default");
            SettingsData next = Edit();
            next.accessibility.uiScale = 1.35f;
            next.accessibility.subtitles = false;
            next.accessibility.highContrastPlayerOutline = true;
            _service.Apply(next);
            Assert.AreEqual(1.35f, _accessibility.Current.uiScale, 1e-5f, "UiScaleApplier reads this and resizes the canvas");
            Assert.IsFalse(_accessibility.Current.captionsEnabled);
            Assert.IsTrue(_accessibility.Current.highContrastPlayerOutline);
        }

        [Test]
        public void ADisplayChangeReachesTheBackendAndOnlyWindowChangesRedoTheWindow()
        {
            int windowBefore = _display.WindowApplies;
            SettingsData next = Edit();
            next.display.vsync = false;
            next.display.frameCap = 144;
            _service.Apply(next);
            Assert.AreEqual(0, _display.LastGraphics.VSyncCount);
            Assert.AreEqual(144, _display.LastGraphics.TargetFrameRate);
            Assert.AreEqual(windowBefore, _display.WindowApplies, "vsync and a frame cap must not resize the window");

            next = Edit();
            next.display.resolutionWidth = 1280;
            next.display.resolutionHeight = 720;
            next.display.windowMode = "windowed";
            _service.Apply(next);
            Assert.AreEqual(windowBefore + 1, _display.WindowApplies);
            Assert.AreEqual(1280, _display.LastWindow.Width);
            Assert.AreEqual(FullScreenMode.Windowed, _display.LastWindow.Mode);
        }

        [UnityTest]
        public IEnumerator TheEventBusSubscriptionIsLiveWhenAFlowIsPresent()
        {
            // The contract subscription (PLAYABLE_SPEC D-5: "SettingsChanged has zero subscribers"). It needs a real
            // GameFlow, because that is where the runtime gets the EventBus from.
            GameObject bootstrap = new GameObject("BootstrapForTest");
            string saveRoot = Path.Combine(_root, "flow");
            Directory.CreateDirectory(saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", saveRoot });
            LogAssert.ignoreFailingMessages = true;
            try
            {
                bootstrap.AddComponent<SimulationDriver>();
                GameFlow flow = bootstrap.AddComponent<GameFlow>();
                yield return null;                       // GameFlow.Awake/Start, then SettingsRuntime.Update attaches
                yield return Until(() => _runtime.Service == flow.Settings, 5f, "the runtime to attach to the live flow");

                int busBefore = _runtime.BusEvents;
                SettingsData next = SettingsService.Clone(flow.Settings.Current);
                next.audio.music = 0.25f;
                flow.Settings.Apply(next);
                // SimulationDriver.Advance flushes the bus every rendered frame, including at Time.timeScale 0.
                yield return Until(() => _runtime.BusEvents > busBefore, 5f, "SettingsChanged to arrive on the EventBus");
                Assert.Greater(_runtime.BusEvents, busBefore,
                    "SettingsChanged must have a live subscriber; that it had none was the whole of defect D-5");
            }
            finally
            {
                RuntimeCli.OverrideArgumentsForTests(null);
                if (bootstrap != null) UnityEngine.Object.DestroyImmediate(bootstrap);
            }
            // GameFlow boots toward the Title; if Title.unity is in the build it really loads, and leaving it behind
            // would break whatever runs next. Unload anything the flow brought in before handing the runner back.
            yield return UnloadKnownScenes();
            LogAssert.ignoreFailingMessages = false;
        }

        private static IEnumerator UnloadKnownScenes()
        {
            for (int i = UnityEngine.SceneManagement.SceneManager.sceneCount - 1; i >= 0; i--)
            {
                UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!s.isLoaded || !ScenePaths.IsKnown(s.path)) continue;
                AsyncOperation op = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(s);
                float deadline = Time.realtimeSinceStartup + 20f;
                while (op != null && !op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
            yield return null;
        }

        // ---------------------------------------------------------------- one owner

        [UnityTest]
        public IEnumerator AnAccessibilityServiceBornLaterAdoptsTheDocument()
        {
            SettingsData next = Edit();
            next.accessibility.uiScale = 1.4f;
            next.accessibility.reducedMotion = true;
            _service.Apply(next);

            // Exactly what happens when a content scene loads: a brand-new service, from a prefab, with default values.
            GameObject late = new GameObject("LateAccessibility");
            try
            {
                AccessibilityService fresh = late.AddComponent<AccessibilityService>();
                yield return null;
                Assert.AreEqual(1.4f, fresh.Current.uiScale, 1e-5f,
                    "a service that wakes after the runtime must adopt the document, not its prefab defaults");
                Assert.IsTrue(fresh.Current.reducedMotion);
                Assert.IsNotNull(fresh.Store, "it attached to the settings-backed store");
            }
            finally { UnityEngine.Object.DestroyImmediate(late); }
        }

        [Test]
        public void WritingThroughPresentationLandsInTheDocumentAndStops()
        {
            int revisionBefore = _service.Revision;
            _accessibility.SetUiScale(1.2f);
            Assert.AreEqual(1.2f, _service.Current.accessibility.uiScale, 1e-5f,
                "an accessibility setter is a write to the ONE document, not to a second store");
            Assert.AreEqual(revisionBefore + 1, _service.Revision, "exactly one apply: the bridge must not ping-pong");

            _accessibility.SetCameraShakePercent(0);
            Assert.AreEqual(0, _service.Current.camera.cameraShakePercent, "camera shake is stored in the camera section");
            Assert.AreEqual(revisionBefore + 2, _service.Revision);

            // Writing the same value again must change nothing at all.
            _accessibility.SetCameraShakePercent(0);
            Assert.AreEqual(revisionBefore + 2, _service.Revision, "an identical write raises no revision");
        }

        [Test]
        public void ThereIsNoSeparateAccessibilityFileOnDisk()
        {
            _accessibility.SetUiScale(1.1f);
            _service.SaveIfDirty();
            string[] files = Directory.GetFiles(_root, "*.json", SearchOption.AllDirectories);
            Assert.AreEqual(1, files.Length, "one settings document and nothing else: " + string.Join(", ", files));
            StringAssert.EndsWith(SettingsService.FileName, files[0]);
        }

        // ---------------------------------------------------------------- the unscaled revert

        [UnityTest]
        public IEnumerator TheDisplayRevertFiresAtTimeScaleZero()
        {
            // The trap this lane exists to avoid: the settings screen is only visible while the game is paused, and a
            // scaled timer never advances there. The screen is built headless — Configure accepts the controls it has —
            // because the countdown is logic, not layout, and layout is proved by the EditMode asset test and the PNGs.
            GameObject screenGo = new GameObject("SettingsScreenHeadless");
            try
            {
                SettingsScreen screen = screenGo.AddComponent<SettingsScreen>();
                screen.Configure(null, null, new UnityEngine.UI.Button[0], new TMPro.TextMeshProUGUI[0],
                    new SettingsRowView[0], null, null, null, null, null, null, null, null);
                screen.OnAttached(null);

                SettingsOption windowMode = null;
                SettingsOption[] options = SettingsOptionTable.Build(SettingsTab.Display, new FixedSettingsEnvironment(1));
                for (int i = 0; i < options.Length && windowMode == null; i++) if (options[i].StagesWindow) windowMode = options[i];
                Assert.IsNotNull(windowMode, "the Display tab must have a staged window setting");

                // GameFlow.Current is null here, so the screen edits its own fallback document; what is under test is
                // the countdown, and it reads the same clock either way.
                string before = windowMode.TextIn(screen.Document);
                screen.Adjust(windowMode, 1);
                Assert.IsTrue(screen.HasDisplayDraft, "a window setting is held as a draft, not applied on the keystroke");

                Time.timeScale = 0f;                     // exactly the state the settings screen lives in
                screen.ApplyDisplayDraft();
                Assert.IsTrue(screen.AwaitingDisplayConfirm, "the countdown is running");
                Assert.AreNotEqual(before, windowMode.TextIn(screen.Document), "the staged mode really was applied");

                float started = Time.realtimeSinceStartup;
                yield return Until(() => !screen.AwaitingDisplayConfirm, SettingsScreen.RevertSeconds + 10f,
                    "the unconfirmed display mode to revert on its own");
                float elapsed = Time.realtimeSinceStartup - started;

                Assert.AreEqual(0f, Time.timeScale, "the test never left timeScale 0, which is the point");
                Assert.AreEqual(before, windowMode.TextIn(screen.Document),
                    "the unconfirmed mode must be PUT BACK, not merely stop counting");
                Assert.GreaterOrEqual(elapsed, SettingsScreen.RevertSeconds - 1f, "it reverted far too early to have been a timer");
                Assert.LessOrEqual(elapsed, SettingsScreen.RevertSeconds + 8f, "the revert took much longer than its own window");
            }
            finally
            {
                Time.timeScale = 1f;
                UnityEngine.Object.DestroyImmediate(screenGo);
            }
        }

        // ---------------------------------------------------------------- the screen is reachable from the game

        [UnityTest]
        public IEnumerator TheGeneratedBootstrapOpensTheRealScreenFromTheHubAlcove()
        {
            // The two things D3 owes the rest of the wave: the screen registered on D2's stack under MenuTheme.Settings
            // (so both Settings buttons reach it with no change on their side), and SettingsAlcove opening it instead
            // of advertising READ-ONLY. Both are asserted against the GENERATED scene, not a hand-built stand-in.
            LogAssert.ignoreFailingMessages = true;
            string saveRoot = Path.Combine(_root, "boot");
            Directory.CreateDirectory(saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", saveRoot });
            GameObject alcoveGo = null;
            try
            {
                yield return UnloadKnownScenes();
                Assert.GreaterOrEqual(UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(ScenePaths.Bootstrap), 0,
                    ScenePaths.Bootstrap + " is not in the editor scene list; run Tools\\regenerate_unity_content.ps1");
                AsyncOperation load = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
                    ScenePaths.Bootstrap, UnityEngine.SceneManagement.LoadSceneMode.Additive);
                float deadline = Time.realtimeSinceStartup + 40f;
                while (load != null && !load.isDone && Time.realtimeSinceStartup < deadline) yield return null;

                yield return Until(() => Bellwrought.Menus.MenuScreenStack.Current != null, 20f, "the screen stack");
                yield return Until(() => SettingsRuntime.Current != null, 20f, "the settings runtime");
                yield return Until(() => SettingsScreenLink.IsAvailable, 20f, "the settings-screen link to be registered");

                Bellwrought.Menus.MenuScreenStack stack = Bellwrought.Menus.MenuScreenStack.Current;
                Assert.IsTrue(stack.IsRegistered(Bellwrought.Menus.MenuTheme.Settings),
                    "the stack must know a screen called 'Settings'; that id is what both Settings buttons push");
                Assert.IsInstanceOf<SettingsScreen>(stack.Find(Bellwrought.Menus.MenuTheme.Settings),
                    "the id resolves to the real screen, not to the placeholder");

                alcoveGo = new GameObject("SettingsAlcove");
                Bellwrought.Hub.SettingsAlcove alcove = alcoveGo.AddComponent<Bellwrought.Hub.SettingsAlcove>();
                Assert.IsTrue(alcove.CanOpenScreen, "the alcove can reach the screen in a real session");
                StringAssert.DoesNotContain("READ-ONLY", alcove.StatusLine, "the alcove stopped advertising READ-ONLY");
                Assert.AreEqual("Open settings", alcove.PromptLine);

                alcove.Interact();
                Assert.IsTrue(stack.IsOpen, "interacting with the alcove opens the menu");
                Assert.IsInstanceOf<SettingsScreen>(stack.Top, "and what it opens is the settings screen");

                SettingsScreen live = (SettingsScreen)stack.Top;
                Assert.IsNotNull(live.Document, "the screen is reading the live document");
                Assert.AreEqual(SettingsOptionTable.TabNames.Length, live.TabButtons.Length);

                // Drive a row the way a player does. uGUI sends `move` to the SELECTED object, so the row's own
                // IMoveHandler is what turns Left/Right into an edit; nothing else in the suite exercises it.
                live.ShowTab(SettingsTab.Audio);   // every audio row applies immediately (none of them stages a window)
                SettingsRowView row = live.Rows[0];
                Assert.IsNotNull(row.Option, "the first audio row is bound");
                Assert.AreEqual("Master", row.Option.Label);
                float masterBefore = GameFlow.Current.Settings.Current.audio.master;
                string textBefore = row.Value.text;

                UnityEngine.EventSystems.AxisEventData move =
                    new UnityEngine.EventSystems.AxisEventData(UnityEngine.EventSystems.EventSystem.current);
                move.moveDir = UnityEngine.EventSystems.MoveDirection.Left;
                UnityEngine.EventSystems.ExecuteEvents.Execute(row.gameObject, move,
                    UnityEngine.EventSystems.ExecuteEvents.moveHandler);

                float masterAfter = GameFlow.Current.Settings.Current.audio.master;
                Assert.AreNotEqual(masterBefore, masterAfter, "Left on the Master row must change the live document");
                Assert.AreNotEqual(textBefore, row.Value.text, "and the row must repaint");

                // Right puts it back, which also proves the wrap arithmetic is symmetric.
                move.moveDir = UnityEngine.EventSystems.MoveDirection.Right;
                UnityEngine.EventSystems.ExecuteEvents.Execute(row.gameObject, move,
                    UnityEngine.EventSystems.ExecuteEvents.moveHandler);
                Assert.AreEqual(masterBefore, GameFlow.Current.Settings.Current.audio.master, 1e-6f,
                    "Right returns the value Left took away");
                Assert.AreEqual(textBefore, row.Value.text);

                // Submit / click steps forward by one, the same as Right — from the top of the list that wraps to the
                // bottom, which is the behaviour a wrapping control is supposed to have.
                row.Button.onClick.Invoke();
                Assert.AreNotEqual(masterBefore, GameFlow.Current.Settings.Current.audio.master, "clicking a row steps it");
                SettingsData restored = SettingsService.Clone(GameFlow.Current.Settings.Current);
                restored.audio.master = masterBefore;
                GameFlow.Current.Settings.Apply(restored);

                stack.CloseAll();
                Assert.IsFalse(stack.IsOpen);
            }
            finally
            {
                if (alcoveGo != null) UnityEngine.Object.DestroyImmediate(alcoveGo);
                RuntimeCli.OverrideArgumentsForTests(null);
            }
            yield return UnloadKnownScenes();
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator KeepingTheDisplayModeStopsTheCountdown()
        {
            GameObject screenGo = new GameObject("SettingsScreenHeadless");
            try
            {
                SettingsScreen screen = screenGo.AddComponent<SettingsScreen>();
                screen.Configure(null, null, new UnityEngine.UI.Button[0], new TMPro.TextMeshProUGUI[0],
                    new SettingsRowView[0], null, null, null, null, null, null, null, null);
                screen.OnAttached(null);
                SettingsOption[] options = SettingsOptionTable.Build(SettingsTab.Display, new FixedSettingsEnvironment(1));
                SettingsOption windowMode = null;
                for (int i = 0; i < options.Length && windowMode == null; i++) if (options[i].StagesWindow) windowMode = options[i];

                string before = windowMode.TextIn(screen.Document);
                screen.Adjust(windowMode, 1);
                Assert.AreEqual(before, windowMode.TextIn(screen.Document),
                    "a window setting is a DRAFT until Apply; the document must not have moved yet");

                Time.timeScale = 0f;
                screen.ApplyDisplayDraft();
                string applied = windowMode.TextIn(screen.Document);
                Assert.AreNotEqual(before, applied, "Apply commits the draft");
                screen.KeepDisplay();
                Assert.IsFalse(screen.AwaitingDisplayConfirm, "Keep stops the countdown");

                yield return RealSeconds(1.5f);
                Assert.IsFalse(screen.AwaitingDisplayConfirm);
                Assert.AreEqual(applied, windowMode.TextIn(screen.Document), "a kept mode stays kept");
            }
            finally
            {
                Time.timeScale = 1f;
                UnityEngine.Object.DestroyImmediate(screenGo);
            }
        }
    }
}
