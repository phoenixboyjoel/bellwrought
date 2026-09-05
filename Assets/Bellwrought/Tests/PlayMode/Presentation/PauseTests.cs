// Bellwrought.Tests.PlayMode.Presentation — P25 PauseTests.SuppressesCombat over real systems: the B1 GameFlow (IGameFlow) in a
// Bootstrap-like object, a real SimulationDriver stepped by Update, a Practice Effigy swinging on the BossBrains phase, and the
// presentation stack reacting (audio snapshot, HUD model). Pause must freeze the tick, the effigy, hit-stop and presentation
// state, publish ControlLock(Pause) / ControlReturn(Pause), and resume cleanly.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Bosses;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class PauseTests
    {
        private sealed class TickProbe : ISimulationStep
        {
            public int Ticks;
            public void Tick(long tick) { Ticks++; }
        }

        private readonly List<GameObject> _objects = new List<GameObject>();
        private PracticeEffigyDefinition _definition;
        private string _saveRoot;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _saveRoot = Path.Combine(Path.GetTempPath(), "bellwrought-p25-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", _saveRoot }); // keep the real settings file untouched
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameFlow flow = GameFlow.Current;
            if (flow != null && flow.IsPaused) flow.SetPaused(false);
            Time.timeScale = 1f;
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            if (_definition != null) Object.Destroy(_definition);
            RuntimeCli.OverrideArgumentsForTests(null);
            yield return null;
            try { if (Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true); } catch (IOException) { }
        }

        private GameObject Track(GameObject go)
        {
            _objects.Add(go);
            return go;
        }

        [UnityTest]
        [Timeout(60000)]
        public IEnumerator SuppressesCombat()
        {
            // ---- Bootstrap-shaped object: SimulationDriver + GameFlow (the pause authority, SHARED_CONTRACTS §1)
            GameObject boot = Track(new GameObject("Bootstrap (test)"));
            SimulationDriver driver = boot.AddComponent<SimulationDriver>();
            GameFlow flow = boot.AddComponent<GameFlow>();
            IGameFlow gameFlow = flow;

            // ---- a swinging effigy on the BossBrains phase (fast timings so a swing lands inside the test)
            _definition = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            _definition.behaviour = EffigyBehaviour.TelegraphedSwing;
            _definition.swingIntervalSeconds = 0.25f;
            _definition.swingTellSeconds = 0.10f;
            _definition.swingActiveSeconds = 0.05f;
            _definition.swingRecoverySeconds = 0.10f;
            GameObject effigyGo = Track(new GameObject("Effigy (test)"));
            effigyGo.transform.position = new Vector3(0f, 0f, 1.7f);
            PracticeEffigy effigy = effigyGo.AddComponent<PracticeEffigy>();
            effigy.SetDefinition(_definition, 2);
            effigy.Bind(driver);
            TickProbe probe = new TickProbe();
            driver.Register(SimulationPhase.Resources, probe);

            // ---- presentation stack (context + router + audio binder), enabled only once wired
            GameObject pres = Track(new GameObject("Presentation (test)"));
            pres.SetActive(false);
            PresentationContext ctx = pres.AddComponent<PresentationContext>();
            ctx.Configure(driver, null, effigy, null, null, null, "Practice Effigy");
            AudioRouter router = pres.AddComponent<AudioRouter>();
            CombatAudioBinder audio = pres.AddComponent<CombatAudioBinder>();
            audio.Bind(ctx, router);
            pres.SetActive(true);
            HudModel hud = new HudModel(driver.Events, CombatantId.None, effigy.Id, "Practice Effigy");

            List<ControlLockReason> locks = new List<ControlLockReason>();
            List<ControlLockReason> returns = new List<ControlLockReason>();
            int telegraphs = 0;
            using (driver.Events.Subscribe<ControlLock>(e => locks.Add(e.Reason)))
            using (driver.Events.Subscribe<ControlReturn>(e => returns.Add(e.Reason)))
            using (driver.Events.Subscribe<TelegraphStarted>(e => telegraphs++))
            {
                // Boot → Title (no Title scene in the test: GameFlow enters the state without content and logs "[Boot] Title ready")
                int guard = 0;
                while (gameFlow.State != GameFlowState.Title && guard++ < 3000) yield return null;
                Assert.AreEqual(GameFlowState.Title, gameFlow.State, "GameFlow reached Title");
                Assert.IsFalse(gameFlow.CanPause, "pause is refused on the title");
                Assert.IsFalse(gameFlow.SetPaused(true));

                Assert.IsTrue(gameFlow.RequestScene(GameFlowState.CombatLab, ScenePaths.CombatLab), "CombatLab requested (scene not in the test build: state entered without content)");
                guard = 0;
                while (gameFlow.State != GameFlowState.CombatLab && guard++ < 3000) yield return null; // the real CombatLab scene loads additively (prefabs, FBX)
                Assert.AreEqual(GameFlowState.CombatLab, gameFlow.State);
                Assert.IsTrue(gameFlow.CanPause);
                yield return null; // SceneReady is delivered on the next bus flush
                Assert.AreEqual(AudioSnapshotId.Combat, router.Snapshot, "the lab is a combat space (CombatAudioBinder.OnSceneFlow)");

                // ---- combat runs: ticks, effigy swings, presentation moves
                long tick0 = driver.Clock.Tick;
                guard = 0;
                while (telegraphs == 0 && driver.Clock.Tick - tick0 < 240 && guard++ < 20000) yield return null; // wait on sim ticks (4 s), not frames: batchmode frames are ~1 ms
                Assert.Greater(telegraphs, 0, "the effigy telegraphed at least one swing while unpaused");
                guard = 0;
                while (driver.Clock.Tick - tick0 < 6 && guard++ < 20000) yield return null; // a few ticks of real time
                Assert.Greater(driver.Clock.Tick, tick0, "ticks advance while unpaused");
                Assert.Greater(probe.Ticks, 0);
                Assert.AreEqual(1f, driver.Clock.Rate);

                // ---- pause through IGameFlow
                Assert.IsTrue(gameFlow.SetPaused(true));
                Assert.IsTrue(gameFlow.IsPaused);
                Assert.IsTrue(driver.IsPaused, "GameFlow pause reaches the driver");
                Assert.AreEqual(0f, driver.Clock.Rate, "clock rate 0 while paused");
                Assert.AreEqual(0f, Time.timeScale, "secondary safety: Time.timeScale 0");
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(new[] { ControlLockReason.Pause }, locks, "ControlLock(Pause) delivered on the per-frame flush");
                Assert.AreEqual(AudioSnapshotId.Pause, router.Snapshot, "presentation reacts to ControlLock(Pause) with the Pause snapshot");

                long pausedTick = driver.Clock.Tick;
                int pausedProbe = probe.Ticks;
                int pausedTelegraphs = telegraphs;
                int pausedSwings = effigy.SwingCount;
                int pausedHudVersion = hud.Version;
                float pausedRealtime = Time.realtimeSinceStartup;
                guard = 0;
                while (Time.realtimeSinceStartup - pausedRealtime < 0.12f && guard++ < 20000) yield return null; // batchmode frames are ~1 ms; wait on real time, not frames
                Assert.Greater(Time.realtimeSinceStartup - pausedRealtime, 0.1f, "real time passed while paused");
                Assert.AreEqual(pausedTick, driver.Clock.Tick, "no combat tick while paused");
                Assert.AreEqual(pausedProbe, probe.Ticks, "no ISimulationStep ran while paused");
                Assert.AreEqual(pausedTelegraphs, telegraphs, "the effigy did not telegraph while paused");
                Assert.AreEqual(pausedSwings, effigy.SwingCount, "the effigy did not swing while paused");
                Assert.AreEqual(pausedHudVersion, hud.Version, "HUD state did not change while paused");
                Assert.IsFalse(gameFlow.SetPaused(true), "already paused: no change");

                // ---- resume
                Assert.IsTrue(gameFlow.SetPaused(false));
                Assert.IsFalse(gameFlow.IsPaused);
                Assert.IsFalse(driver.IsPaused);
                Assert.AreEqual(1f, Time.timeScale);
                yield return null;
                yield return null;
                CollectionAssert.AreEqual(new[] { ControlLockReason.Pause }, returns, "ControlReturn(Pause) delivered");
                Assert.AreEqual(AudioSnapshotId.Combat, router.Snapshot, "presentation returns to the Combat snapshot");
                long resumedTick = driver.Clock.Tick;
                guard = 0;
                while (driver.Clock.Tick <= resumedTick + 5 && guard++ < 20000) yield return null; // wait on ticks, not frames
                Assert.Greater(driver.Clock.Tick, resumedTick + 5, "ticks resume after unpause");
                Assert.Greater(probe.Ticks, pausedProbe);

                // ---- toggle path and a scene request releasing pause
                Assert.IsTrue(gameFlow.TogglePause());
                Assert.IsTrue(gameFlow.IsPaused);
                Assert.IsTrue(gameFlow.GoToTitle(), "a scene request is accepted while paused");
                Assert.IsFalse(gameFlow.IsPaused, "the request releases pause first");
                Assert.IsTrue(gameFlow.IsTransitioning);
            }
            hud.Dispose();
        }
    }
}
