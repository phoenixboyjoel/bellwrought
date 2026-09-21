// Bellwrought.Tests.PlayMode.Arena — Wave D, D-1. The regression test for "the arena is geometry with nobody home".
//
// The route is the real one: a Bootstrap-shaped GameFlow, GoToHub, then WardenDoor.Interact() on the Morrowfang door,
// which calls IGameFlow.EnterArena exactly as a press of E does. Nothing here loads a scene itself.
//
// Every assertion below fails against the code as it shipped in b8f7d6c, and that is the point:
//   * no ArenaSceneRoot existed at all, so FindArenaRoot times out;
//   * nothing called CameraModeService.SetContext, so CinemachineBrain.ActiveVirtualCamera stayed null and the output
//     camera sat at the world origin — the grey screen, asserted here as a position and a live vcam;
//   * no player, no HUD and no AudioListener were in the scene;
//   * BossEncounter.Begin() was never called, so the boss never left Dormant.
//
// Batchmode PlayMode frames are ~1 ms and WaitForEndOfFrame never fires, so every wait here is on real time or on a
// simulation tick count, never on a frame count.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Bellwrought.Arena;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Camera;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Arena
{
    [TestFixture]
    [Category("F2")]
    [Category("Arena")]
    public sealed class ArenaEntryTests
    {
        private const float TransitionTimeoutSeconds = 40f;
        /// <summary>Fencepost 2 condition: death to playing again, without a scene reload.</summary>
        private const float RetryBudgetSeconds = 5f;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private string _saveRoot;
        private GameFlow _flow;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            LogAssert.ignoreFailingMessages = false;   // any logged error or exception fails the test
            HubProgressionService.ClearLastAttempted();
            _saveRoot = Path.Combine(Path.GetTempPath(), "bellwrought-arena-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            RuntimeCli.OverrideArgumentsForTests(new[] { "-bw-qa-save", _saveRoot });
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_flow != null && _flow.IsPaused) _flow.SetPaused(false);
            Time.timeScale = 1f;
            yield return UnloadContentScenes();
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            _flow = null;
            RuntimeCli.OverrideArgumentsForTests(null);
            yield return null;
            yield return null;
            try { if (Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true); } catch (IOException) { }
        }

        // ---------------------------------------------------------------- D-1: the fight exists

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator BootstrapToHubToArena_ThePlayerCameraHudAndFightAllExist()
        {
            GameFlow flow = MakeFlow();
            HubSceneRoot hub = null;
            yield return EnterHub(flow, r => hub = r);

            WardenDoor door = MorrowfangDoor(hub);
            Assert.AreEqual(WardenDoorState.Open, door.State, "the Morrowfang door is open on a fresh vessel (§14.3)");
            Assert.IsTrue(door.CanInteract, "the Morrowfang door can be used");

            door.Interact();                                  // the real hub path: Context.Flow.EnterArena(path)
            yield return WaitForState(flow, GameFlowState.Arena);
            Assert.AreEqual(ScenePaths.Morrowfang, flow.ActiveScenePath, "the arena is the active content scene");
            Assert.AreEqual(0, InScene<HubSceneRoot>(ScenePaths.Hub).Count, "the hub unloaded on the way in");

            ArenaSceneRoot root = null;
            yield return WaitForWiredArena(r => root = r);

            // ---- the composition root did its whole job
            Assert.AreEqual(0, root.Warnings, "the arena wired with no warnings");
            Assert.IsFalse(root.IsStandalone, "the arena used the Bootstrap driver, not a standalone one");

            // ---- a player, built, standing at the south entrance rather than at the origin
            Assert.IsNotNull(root.Player, "there is a player in the arena");
            Assert.IsTrue(root.Player.IsBuilt, "the player core is built");
            Assert.IsNotNull(root.Player.Combatant, "the player has a PlayerCombatant");
            Vector3 p = root.Player.Core.Motor.Position;
            Assert.Less(Vector3.Distance(p, root.SpawnPoint), 0.5f,
                "the player entered at anchor_entrance_south (" + root.SpawnPoint + "), not at " + p);

            // ---- a live CinemachineCamera, which is the grey screen itself
            Assert.IsNotNull(root.CameraRig, "the arena has a camera rig");
            Assert.AreEqual(CameraContext.Arena, root.CameraRig.Modes.Context, "the camera rig is in the Arena context");
            CinemachineBrain brain = root.CameraRig.Brain;
            Assert.IsNotNull(brain, "the camera rig has a CinemachineBrain");
            ICinemachineCamera live = null;
            yield return WaitFor(() => { live = brain.ActiveVirtualCamera; return live != null; },
                "no CinemachineCamera ever became live: the brain leaves the output camera wherever the rig was parked");
            Assert.AreEqual(CameraRigRoot.ArenaCameraName, live.Name, "CM_Arena is the live camera in an arena");
            Vector3 eye = root.CameraRig.OutputCamera.transform.position;
            Assert.Greater(eye.magnitude, 1f, "the output camera is still at the world origin (" + eye + "): this is the grey screen");
            Assert.Greater(eye.y, 1f, "the output camera is at floor height (" + eye + "): this is the grey screen");

            // ---- a HUD, bound to the real player and the real boss
            Assert.IsNotNull(root.Hud, "the arena has a HUD");
            Assert.IsTrue(root.Hud.isActiveAndEnabled, "the HUD is enabled once the player exists");
            yield return WaitFor(() => root.Hud.IsBound, "the HUD never bound its model");
            Assert.AreEqual(root.Player.Combatant.Id, root.Hud.Model.PlayerId, "the HUD is bound to the real player");
            Assert.IsTrue(root.Hud.Model.HasTarget, "the HUD has the boss as its target");

            // ---- exactly one AudioListener
            Assert.AreEqual(1, EnabledAudioListeners(), "exactly one enabled AudioListener");

            // ---- the fight starts at the threshold, not on bind
            Assert.IsFalse(root.Arena.BeginsOnBind, "beginOnBind stays false in the shipped arena");
            Assert.IsFalse(root.FightBegun, "the fight had not begun before the player walked in");
            Assert.AreEqual(BossState.Dormant, root.Encounter.State, "Morrowfang waits until the threshold is crossed");
            Assert.IsTrue(root.IsFightInProgress,
                "entering the arena is already a run worth confirming before abandoning (D2's probe contract)");

            CrossTheThreshold(root);
            yield return WaitFor(() => root.FightBegun, "crossing the threshold never started the fight");
            yield return WaitFor(() => root.Encounter.State != BossState.Dormant,
                "BossEncounter.Begin() was called but the boss never left Dormant");
            Assert.AreEqual(1, root.Attempts, "this is the first attempt");
            Assert.IsTrue(root.IsFightInProgress, "now there is a fight to lose by walking out");
        }

        // ---------------------------------------------------------------- death → retry in place

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator PlayerDeath_RetriesInPlaceWithoutASceneReload()
        {
            GameFlow flow = MakeFlow();
            ArenaSceneRoot root = null;
            yield return EnterArena(flow, r => root = r);
            CrossTheThreshold(root);
            yield return WaitFor(() => root.FightBegun, "the fight never began");

            Scene before = SceneManager.GetSceneByPath(ScenePaths.Morrowfang);
            int beforeHandle = before.handle;
            ArenaSceneRoot beforeRoot = root;

            KillThePlayer(root);
            yield return WaitFor(() => root.PlayerDead, "the player's death never reached the arena root");

            float t0 = Time.realtimeSinceStartup;
            yield return WaitFor(() => root.Attempts >= 2, "the arena never retried after the player fell");
            float retrySeconds = Time.realtimeSinceStartup - t0;

            Assert.Less(retrySeconds, RetryBudgetSeconds, "retry took " + retrySeconds.ToString("0.00") + " s (Fencepost 2 allows " + RetryBudgetSeconds + " s)");
            Assert.AreSame(beforeRoot, root, "the arena root was replaced: the scene was reloaded");
            int afterHandle = SceneManager.GetSceneByPath(ScenePaths.Morrowfang).handle;
            Assert.IsTrue(beforeHandle == afterHandle,
                "the arena scene was reloaded (handle " + beforeHandle + " -> " + afterHandle + "); retry must happen in place");
            Assert.IsFalse(root.PlayerDead, "the player is alive again");
            Assert.IsFalse(root.FightBegun, "the retry re-arms the threshold");
            Assert.AreEqual(BossState.Dormant, root.Encounter.State, "the boss went back to Dormant for the new attempt");
            Assert.AreEqual(root.Encounter.Health.MaxHealth, root.Encounter.Health.Health, 0.01f, "the boss is back to full health");
            Vector3 p = root.Player.Core.Motor.Position;
            Assert.Less(Vector3.Distance(p, root.SpawnPoint), 0.5f, "the player is back at the entrance (" + p + ")");

            // And the loop closes: cross again and the fight starts again.
            CrossTheThreshold(root);
            yield return WaitFor(() => root.FightBegun, "the second attempt never started");
            yield return WaitFor(() => root.Encounter.State != BossState.Dormant, "the boss never woke for the second attempt");
        }

        // ---------------------------------------------------------------- victory → clear recorded, back to the cloister

        [UnityTest]
        [Timeout(600000)]
        public IEnumerator Victory_RecordsTheClearAndReturnsToTheCloister()
        {
            GameFlow flow = MakeFlow();
            ArenaSceneRoot root = null;
            yield return EnterArena(flow, r => root = r);
            CrossTheThreshold(root);
            yield return WaitFor(() => root.FightBegun, "the fight never began");
            yield return WaitForTicks(flow, Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 8);

            BossEncounter encounter = root.Encounter;
            DamageTheBoss(flow, encounter, 100000f);
            yield return WaitFor(() => encounter.Phase >= 2, "the boss never reached phase two");
            DamageTheBoss(flow, encounter, 100000f);
            KillTheBoss(flow, encounter);

            yield return WaitFor(() => root.Cleared, "the arena never recorded a clear");
            // The case the stack's default probe gets wrong: it would still answer "yes, a fight is in progress" here,
            // because it only looks at the flow state. Nothing is left to lose in a courtyard whose boss is dead.
            Assert.IsFalse(root.IsFightInProgress, "a cleared courtyard has no fight left to abandon");

            // The clear is on disk under the id the hub actually parses. Since Wave D, D-6 that is the boss's own id,
            // put there by MorrowfangProgress alone - WardenTable.Parse matches it directly, so this root no longer
            // mirrors the scene-id alias in beside it. The sweep below is the property the Warden Door depends on.
            SaveData data = flow.Save.Working;
            Assert.IsNotNull(data, "there is a working save document");
            CollectionAssert.Contains(data.bossesDefeated, WardenTable.SaveIdOf(WardenId.Morrowfang),
                "SaveData.bossesDefeated must carry the warden's save id or the Warden Door never changes");
            bool resolves = false;
            for (int i = 0; i < data.bossesDefeated.Count; i++)
                if (WardenTable.Parse(data.bossesDefeated[i]) == WardenId.Morrowfang) { resolves = true; break; }
            Assert.IsTrue(resolves, "nothing in SaveData.bossesDefeated resolves to Morrowfang through WardenTable.Parse");

            // And it does not dead-end: the arena returns to the cloister on its own.
            yield return WaitForState(flow, GameFlowState.Hub);
            HubSceneRoot hub = null;
            yield return WaitForWiredHub(r => hub = r);
            Assert.IsTrue(hub.Progression.IsCleared(WardenId.Morrowfang), "the cloister knows Morrowfang has fallen");
        }

        // ---------------------------------------------------------------- helpers

        private GameFlow MakeFlow()
        {
            GameObject boot = new GameObject("Bootstrap (arena test)");
            boot.SetActive(false);
            _objects.Add(boot);
            boot.AddComponent<SimulationDriver>();
            GameFlow flow = boot.AddComponent<GameFlow>();
            SetPrivate(flow, "bootToTitle", false);
            SetPrivate(flow, "autoRouteScenarios", false);
            boot.SetActive(true);
            _flow = flow;
            return flow;
        }

        private static void SetPrivate(object target, string field, object value)
        {
            FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(f, "GameFlow." + field + " no longer exists; the arena tests need it to own the boot sequence");
            f.SetValue(target, value);
        }

        private IEnumerator EnterHub(GameFlow flow, System.Action<HubSceneRoot> done)
        {
            Assert.IsTrue(flow.GoToHub(), "IGameFlow refused GoToHub");
            yield return WaitForState(flow, GameFlowState.Hub);
            HubSceneRoot root = null;
            yield return WaitForWiredHub(r => root = r);
            done(root);
        }

        /// <summary>Bootstrap → Hub → the Morrowfang Warden Door → a wired arena.</summary>
        private IEnumerator EnterArena(GameFlow flow, System.Action<ArenaSceneRoot> done)
        {
            HubSceneRoot hub = null;
            yield return EnterHub(flow, r => hub = r);
            MorrowfangDoor(hub).Interact();
            yield return WaitForState(flow, GameFlowState.Arena);
            ArenaSceneRoot root = null;
            yield return WaitForWiredArena(r => root = r);
            done(root);
        }

        private static WardenDoor MorrowfangDoor(HubSceneRoot hub)
        {
            for (int i = 0; i < hub.StationCount; i++)
            {
                WardenDoor d = hub.StationAt(i) as WardenDoor;
                if (d != null && d.Warden == WardenId.Morrowfang) return d;
            }
            Assert.Fail("the cloister has no Morrowfang Warden Door");
            return null;
        }

        /// <summary>Walks the player's simulation pose inside the threshold, which is what a person does with the stick.</summary>
        private static void CrossTheThreshold(ArenaSceneRoot root)
        {
            Assert.IsNotNull(root.Player, "no player to walk in");
            root.Player.Core.Motor.Teleport(new Vector3(0f, 0f, -(root.ThresholdRadius - 1f)), 0f);
        }

        private static void KillThePlayer(ArenaSceneRoot root)
        {
            HitContext ctx = NewHitContext(root.Driver.Clock.Tick, new CombatantId(MorrowfangIds.CombatantId), root.Player.Combatant.Id);
            root.Player.Combatant.MarkDead(in ctx);
        }

        private static void DamageTheBoss(GameFlow flow, BossEncounter encounter, float amount)
        {
            HitContext ctx = NewHitContext(flow.Driver.Clock.Tick, new CombatantId(1), new CombatantId(MorrowfangIds.CombatantId));
            encounter.Health.ApplyHealthDamage(amount, in ctx);
        }

        private static void KillTheBoss(GameFlow flow, BossEncounter encounter)
        {
            HitContext ctx = NewHitContext(flow.Driver.Clock.Tick, new CombatantId(1), new CombatantId(MorrowfangIds.CombatantId));
            encounter.Health.MarkDead(in ctx);
        }

        private static HitContext NewHitContext(long tick, CombatantId attacker, CombatantId target)
        {
            return new HitContext(tick, AttackInstanceId.None, attacker, target, 0, 0f,
                HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade, Vector3.zero, Vector3.forward, -1);
        }

        private static int EnabledAudioListeners()
        {
            AudioListener[] all = Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int n = 0;
            for (int i = 0; i < all.Length; i++) if (all[i].enabled) n++;
            return n;
        }

        private static List<T> InScene<T>(string scenePath) where T : Component
        {
            T[] all = Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            List<T> mine = new List<T>();
            for (int i = 0; i < all.Length; i++) if (all[i].gameObject.scene.path == scenePath) mine.Add(all[i]);
            return mine;
        }

        private static string LoadedScenes()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(SceneManager.GetSceneAt(i).name);
            }
            return sb.ToString();
        }

        private static IEnumerator WaitForState(GameFlow flow, GameFlowState state)
        {
            float deadline = Time.realtimeSinceStartup + TransitionTimeoutSeconds;
            while (flow.State != state || flow.IsTransitioning)
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail("timed out waiting for GameFlow state " + state + " (now " + flow.State + ", transitioning "
                        + flow.IsTransitioning + ", active '" + flow.ActiveScenePath + "', loaded: " + LoadedScenes() + ")");
                yield return null;
            }
        }

        private static IEnumerator WaitForWiredHub(System.Action<HubSceneRoot> found)
        {
            float deadline = Time.realtimeSinceStartup + TransitionTimeoutSeconds;
            HubSceneRoot root = null;
            while (root == null || !root.IsWired)
            {
                List<HubSceneRoot> roots = InScene<HubSceneRoot>(ScenePaths.Hub);
                root = roots.Count > 0 ? roots[0] : null;
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail(root == null ? "the loaded Hub scene has no HubSceneRoot. Loaded: " + LoadedScenes() : "HubSceneRoot never finished wiring");
                yield return null;
            }
            found(root);
        }

        private static IEnumerator WaitForWiredArena(System.Action<ArenaSceneRoot> found)
        {
            float deadline = Time.realtimeSinceStartup + TransitionTimeoutSeconds;
            ArenaSceneRoot root = null;
            while (root == null || !root.IsWired)
            {
                List<ArenaSceneRoot> roots = InScene<ArenaSceneRoot>(ScenePaths.Morrowfang);
                Assert.LessOrEqual(roots.Count, 1, "more than one arena scene is loaded: " + LoadedScenes());
                root = roots.Count > 0 ? roots[0] : null;
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail(root == null
                        ? "the loaded Morrowfang arena has no ArenaSceneRoot: nothing performs the MorrowfangArenaRoot handshake, "
                          + "so the scene is geometry with nobody home (run regenerate_unity_content.ps1). Loaded: " + LoadedScenes()
                        : "ArenaSceneRoot never finished wiring");
                yield return null;
            }
            found(root);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, string failure)
        {
            float deadline = Time.realtimeSinceStartup + TransitionTimeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline) Assert.Fail(failure + " (timed out after " + TransitionTimeoutSeconds + " s)");
                yield return null;
            }
        }

        /// <summary>Waits a number of simulation ticks. Never a frame count: batchmode frames are ~1 ms.</summary>
        private static IEnumerator WaitForTicks(GameFlow flow, int ticks)
        {
            long target = flow.Driver.Clock.Tick + ticks;
            float deadline = Time.realtimeSinceStartup + TransitionTimeoutSeconds;
            while (flow.Driver.Clock.Tick < target)
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail("the simulation clock stopped advancing (tick " + flow.Driver.Clock.Tick + " of " + target + ")");
                yield return null;
            }
        }

        private static IEnumerator UnloadContentScenes()
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded) continue;
                if (s.path != ScenePaths.Hub && s.path != ScenePaths.Morrowfang && s.path != ScenePaths.CombatLab && s.path != ScenePaths.CaptureStage) continue;
                AsyncOperation op = SceneManager.UnloadSceneAsync(s);
                float deadline = Time.realtimeSinceStartup + 20f;
                while (op != null && !op.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
        }
    }
}
