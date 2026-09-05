// Bellwrought.Tests.EditMode — GameFlow pause authority and transition guards without loading scenes.
// (P25 PauseTests.SuppressesCombat is the PlayMode proof over real systems; this pins the Core contract the flow exposes.)
using System.Collections.Generic;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    public sealed class GameFlowTests
    {
        private GameObject _go;
        private SimulationDriver _driver;
        private GameFlow _flow;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("GameFlowTest");
            _driver = _go.AddComponent<SimulationDriver>();
            _flow = _go.AddComponent<GameFlow>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_flow != null && _flow.IsPaused) _flow.SetPaused(false);
            if (_go != null) Object.DestroyImmediate(_go);
            Time.timeScale = 1f;
        }

        [Test]
        public void Pause_RefusedInBootAndTitle_AllowedInGameplayStates_SuppressesTicks_PublishesLockAndReturn()
        {
            Assert.AreEqual(GameFlowState.Boot, _flow.State);
            Assert.IsFalse(_flow.CanPause);
            Assert.IsFalse(_flow.SetPaused(true), "pause refused in Boot");
            Assert.IsFalse(_driver.IsPaused);
            _flow.SetStateForTests(GameFlowState.Title);
            Assert.IsFalse(_flow.SetPaused(true), "pause refused on the title");

            List<ControlLockReason> locks = new List<ControlLockReason>();
            List<ControlLockReason> returns = new List<ControlLockReason>();
            List<bool> pauseChanges = new List<bool>();
            _flow.PauseChanged += p => pauseChanges.Add(p);
            using (_driver.Events.Subscribe<ControlLock>(e => locks.Add(e.Reason)))
            using (_driver.Events.Subscribe<ControlReturn>(e => returns.Add(e.Reason)))
            {
                _flow.SetStateForTests(GameFlowState.Hub);
                Assert.IsTrue(_flow.CanPause);
                Assert.IsTrue(_flow.SetPaused(true));
                Assert.IsTrue(_flow.IsPaused);
                Assert.IsTrue(_driver.IsPaused, "GameFlow pause reaches the SimulationDriver");
                Assert.AreEqual(0f, _driver.Clock.Rate, "clock rate 0 while paused");
                Assert.IsFalse(_flow.SetPaused(true), "already paused: no change");

                int steps = _driver.Advance(0.1, 1.0);
                Assert.AreEqual(0, steps, "no combat ticks while paused");
                Assert.AreEqual(0, _driver.Clock.Tick);
                CollectionAssert.AreEqual(new[] { ControlLockReason.Pause }, locks, "ControlLock(Pause) delivered on the per-frame flush even though no tick ran");
                Assert.AreEqual(0, returns.Count);

                Assert.IsTrue(_flow.SetPaused(false));
                Assert.IsFalse(_driver.IsPaused);
                steps = _driver.Advance(0.034, 1.1); // two ticks' worth of real time (2/60 = 0.0333 s), no catch-up drop
                Assert.AreEqual(2, steps, "ticks resume immediately after unpause");
                Assert.AreEqual(2, _driver.Clock.Tick);
                CollectionAssert.AreEqual(new[] { ControlLockReason.Pause }, returns, "ControlReturn(Pause) delivered");
                CollectionAssert.AreEqual(new[] { true, false }, pauseChanges);
            }

            // Arena and CombatLab and CaptureStage allow pause too; Boot does not.
            _flow.SetStateForTests(GameFlowState.Arena); Assert.IsTrue(_flow.CanPause);
            _flow.SetStateForTests(GameFlowState.CombatLab); Assert.IsTrue(_flow.CanPause);
            _flow.SetStateForTests(GameFlowState.CaptureStage); Assert.IsTrue(_flow.CanPause);
            _flow.SetStateForTests(GameFlowState.Boot); Assert.IsFalse(_flow.CanPause);
        }

        [Test]
        public void TogglePause_FlipsState()
        {
            _flow.SetStateForTests(GameFlowState.CombatLab);
            Assert.IsTrue(_flow.TogglePause());
            Assert.IsTrue(_flow.IsPaused);
            Assert.IsTrue(_flow.TogglePause());
            Assert.IsFalse(_flow.IsPaused);
        }

        [Test]
        public void RequestScene_Unpauses_PublishesFadeBegin_AndRefusesConcurrentRequests()
        {
            _flow.SetStateForTests(GameFlowState.Hub);
            Assert.IsTrue(_flow.SetPaused(true));
            List<SceneFlow> flow = new List<SceneFlow>();
            using (_driver.Events.Subscribe<SceneFlow>(e => flow.Add(e)))
            {
                Assert.IsTrue(_flow.RequestScene(GameFlowState.Title, ScenePaths.Title));
                Assert.IsFalse(_flow.IsPaused, "a transition releases pause");
                Assert.IsTrue(_flow.IsTransitioning);
                Assert.IsFalse(_flow.CanPause, "no pause during a transition");
                Assert.IsFalse(_flow.GoToHub(), "second request while transitioning is refused");
                Assert.IsFalse(_flow.RequestScene(GameFlowState.Boot, ScenePaths.Title), "Boot is not a requestable state");
                Assert.IsFalse(_flow.RequestScene(GameFlowState.Hub, ""), "empty path refused");
                _driver.Bus.Flush();
            }
            Assert.AreEqual(1, flow.Count);
            Assert.AreEqual(SceneFlowKind.FadeBegin, flow[0].Kind);
            Assert.AreEqual("Title", flow[0].SceneName);
            Assert.AreEqual(GameFlowState.Hub, _flow.State, "state changes only when the new scene is active");
        }

        [Test]
        public void EnterArena_RejectsPathsOutsideBossesFolder()
        {
            _flow.SetStateForTests(GameFlowState.Hub);
            Assert.IsFalse(_flow.EnterArena(ScenePaths.CombatLab));
            Assert.IsFalse(_flow.EnterArena(null));
            Assert.IsFalse(_flow.IsTransitioning);
            Assert.IsTrue(_flow.EnterArena(ScenePaths.BossArena("Morrowfang")));
            Assert.IsTrue(_flow.IsTransitioning);
        }

        [Test]
        public void Services_UseTheInjectedRoot()
        {
            string root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bellwrought-tests-flow-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                _flow.SetSaveRootForTests(root);
                Assert.AreEqual(root, _flow.SaveRoot);
                Assert.AreEqual(System.IO.Path.Combine(root, SettingsService.FileName), _flow.Settings.FilePath);
                Assert.AreEqual(System.IO.Path.Combine(root, SaveService.FileName), _flow.Save.FilePath);
                Assert.AreEqual(SaveLoadResult.Missing, _flow.Settings.Load());
                Assert.IsTrue(_flow.Settings.Save());
                Assert.IsTrue(System.IO.File.Exists(_flow.Settings.FilePath));
            }
            finally
            {
                try { if (System.IO.Directory.Exists(root)) System.IO.Directory.Delete(root, true); } catch (System.IO.IOException) { }
            }
        }
    }
}
