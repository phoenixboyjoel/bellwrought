// Bellwrought.Tests.EditMode.Hub — the Warden Doors and the Return plinth against a recording IGameFlow, so the thing
// under test is "what does the hub ask the flow to do", not "did a scene load". §2.5's rule in test form: a door that
// is not Open must never begin a transition, and a warden with no authored fight must never be Open.
using System;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    /// <summary>Records what the hub asked the flow for; every method is a no-op that returns success.</summary>
    internal sealed class RecordingGameFlow : IGameFlow
    {
        public readonly System.Collections.Generic.List<string> Arenas = new System.Collections.Generic.List<string>();
        public int CombatLabRequests;
        public int HubRequests;

        public GameFlowState State { get; set; }
        public string ActiveScenePath { get; set; }
        public bool IsTransitioning { get; set; }
        public bool IsPaused { get; set; }
        public bool CanPause { get { return true; } }

        public event Action<GameFlowState, GameFlowState> StateChanged;
        public event Action<bool> PauseChanged;
        public event Action<string> SceneReady;

        public bool SetPaused(bool paused) { IsPaused = paused; Raise(); return true; }
        public bool TogglePause() { return SetPaused(!IsPaused); }
        public bool GoToTitle() { return true; }
        public bool GoToHub() { HubRequests++; return true; }
        public bool EnterCombatLab() { CombatLabRequests++; return true; }
        public bool EnterArena(string scenePath) { Arenas.Add(scenePath); return true; }
        public bool ReturnToHub() { return GoToHub(); }
        public bool RequestScene(GameFlowState state, string scenePath) { return true; }
        public void QuitToDesktop() { }

        /// <summary>Keeps the compiler from warning that the interface events are never raised.</summary>
        private void Raise()
        {
            Action<GameFlowState, GameFlowState> a = StateChanged; if (a != null) a(State, State);
            Action<bool> b = PauseChanged; if (b != null) b(IsPaused);
            Action<string> c = SceneReady; if (c != null) c(ActiveScenePath);
        }
    }

    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class WardenDoorTests
    {
        private GameObject _scene;
        private RecordingGameFlow _flow;
        private HubProgressionService _progression;
        private HubContext _context;

        [SetUp]
        public void SetUp()
        {
            HubProgressionService.ClearLastAttempted();   // LastAttempted is session-scoped; keep tests independent
            _scene = new GameObject("hub-test");
            _progression = _scene.AddComponent<HubProgressionService>();
            _flow = new RecordingGameFlow();
            _context = new HubContext { Flow = _flow, Progression = _progression };
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene != null) UnityEngine.Object.DestroyImmediate(_scene);
        }

        private WardenDoor MakeDoor(WardenId id)
        {
            GameObject go = new GameObject("Door_" + id);
            go.transform.SetParent(_scene.transform, false);
            WardenDoor door = go.AddComponent<WardenDoor>();
            door.Configure(id, new Renderer[0], null, null, null, new GameObject[0]);
            door.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            door.Bind(_context);
            return door;
        }

        [Test]
        public void EveryDoorExistsAndNamesItsWarden()
        {
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                WardenDoor door = MakeDoor(e.Id);
                StringAssert.Contains(e.DisplayName, door.Title, "the door plate names its warden");
                Assert.IsFalse(string.IsNullOrEmpty(door.StatusLine), e.SceneId + " door must always say what it is");
            }
        }

        [Test]
        public void UnforgedDoorsSayNotYetForgedAndRefuseToTransition()
        {
            int refused = 0;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                if (e.HasAuthoredFight) continue;
                WardenDoor door = MakeDoor(e.Id);
                Assert.AreEqual(WardenDoorState.NotForged, door.State, e.SceneId);
                StringAssert.Contains("NOT YET FORGED", door.StatusLine, e.SceneId + " must say so on the door");
                Assert.IsFalse(door.CanInteract, e.SceneId + " must not be interactable");
                Assert.AreEqual("", door.PromptLine, e.SceneId + " must offer no prompt");
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("door refused"));
                door.Interact(); // a caller that ignores CanInteract still must not start a transition
                refused++;
            }
            Assert.AreEqual(WardenTable.Count - WardenTable.ForgedCount(), refused, "every unforged warden was checked");
            Assert.AreEqual(0, _flow.Arenas.Count, "not one unforged door asked the flow to load an arena");
        }

        [Test]
        public void UnforgedDoorsAlsoPrintTheRuleThatWouldOpenThem()
        {
            // Honest, not silent: the door says the fight does not exist AND what §14.3 would require.
            WardenDoor veyr = MakeDoor(WardenId.CardinalVeyr);
            StringAssert.Contains("three wardens", veyr.StatusLine);
            WardenDoor odran = MakeDoor(WardenId.Odran);
            StringAssert.Contains("five wardens", odran.StatusLine);
        }

        [Test]
        public void AForgedDoorWithoutItsArenaSaysSoAndRefuses()
        {
            WardenDoor door = MakeDoor(WardenId.Morrowfang);
            if (door.ArenaAvailable)
            {
                // B5's arena has landed: the door must be Open and must ask the flow for exactly that scene.
                Assert.AreEqual(WardenDoorState.Open, door.State);
                Assert.IsTrue(door.CanInteract);
                door.Interact();
                CollectionAssert.AreEqual(new[] { ScenePaths.BossArena("Morrowfang") }, _flow.Arenas);
                Assert.AreEqual(WardenId.Morrowfang, _progression.LastAttempted, "entering a door records the attempt for the Return plinth");
            }
            else
            {
                Assert.AreEqual(WardenDoorState.ArenaMissing, door.State);
                StringAssert.Contains("not in this build", door.StatusLine);
                Assert.IsFalse(door.CanInteract);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("door refused"));
                door.Interact();
                Assert.AreEqual(0, _flow.Arenas.Count, "a missing arena must never begin a transition");
            }
        }

        [Test]
        public void DoorsFollowProgressionWhenTheirFightsExist()
        {
            // The gating itself is exhaustively covered by HubProgressionTests; this proves the component reads it.
            WardenDoor door = MakeDoor(WardenId.Morrowfang);
            Assert.AreNotEqual(WardenDoorState.Sealed, door.State, "Morrowfang is available immediately (§14.3)");
            WardenDoorState before = door.State;
            _progression.SetClearedMask(HubProgression.WithCleared(0, WardenId.Morrowfang));
            Assert.IsTrue(_progression.IsUnlocked(WardenId.DameAvel), "clearing Morrowfang moves the rules");
            Assert.AreEqual(before, door.State, "a cleared warden's door stays available for replay (§14.3)");
            if (door.State == WardenDoorState.Open)
                StringAssert.Contains("fallen", door.StatusLine, "an Open door of a cleared warden says so");
            // Avel's door tracks the same rules; today it is NotForged, and NotForged must survive the unlock.
            WardenDoor avel = MakeDoor(WardenId.DameAvel);
            Assert.AreEqual(WardenTable.Get(WardenId.DameAvel).HasAuthoredFight ? WardenDoorState.Open : WardenDoorState.NotForged, avel.State,
                "unlocking a warden with no authored fight does not make its door claim a fight");
        }

        [Test]
        public void TheReturnPlinthHasNoTargetWhenNoArenaExistsAndNeverTransitions()
        {
            GameObject go = new GameObject("ReturnPlinth");
            go.transform.SetParent(_scene.transform, false);
            ReturnPlinth plinth = go.AddComponent<ReturnPlinth>();
            plinth.Configure(null);
            plinth.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            plinth.Bind(_context);

            if (plinth.Target == WardenId.None)
            {
                Assert.IsFalse(plinth.CanInteract);
                StringAssert.Contains("Nothing to return to", plinth.StatusLine);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("return plinth refused"));
                plinth.Interact();
                Assert.AreEqual(0, _flow.Arenas.Count);
            }
            else
            {
                // An arena exists: the plinth must send the player to a warden whose door is genuinely Open.
                Assert.IsTrue(plinth.CanInteract);
                plinth.Interact();
                Assert.AreEqual(1, _flow.Arenas.Count);
                Assert.AreEqual(HubScenes.ArenaPath(plinth.Target), _flow.Arenas[0]);
            }
        }

        [Test]
        public void TheRehearsalArchOnlyOffersTheCombatLabWhenItIsLoadable()
        {
            GameObject go = new GameObject("RehearsalArch");
            go.transform.SetParent(_scene.transform, false);
            CombatLabDoor arch = go.AddComponent<CombatLabDoor>();
            arch.Configure(null);
            arch.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            arch.Bind(_context);

            bool loadable = HubScenes.IsLoadable(ScenePaths.CombatLab);
            Assert.AreEqual(loadable, arch.CanInteract, "the arch offers exactly what the build can deliver");
            if (loadable)
            {
                arch.Interact();
                Assert.AreEqual(1, _flow.CombatLabRequests, "the hub reaches the Combat Lab through IGameFlow, never SceneManager");
            }
            else
            {
                StringAssert.Contains("Not in this build", arch.StatusLine);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("rehearsal arch refused"));
                arch.Interact();
                Assert.AreEqual(0, _flow.CombatLabRequests);
            }
        }

        [Test]
        public void StubStationsSayTheyAreStubs()
        {
            GameObject ledgerGo = new GameObject("EchoLedger");
            ledgerGo.transform.SetParent(_scene.transform, false);
            EchoLedgerStation ledger = ledgerGo.AddComponent<EchoLedgerStation>();
            ledger.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            ledger.Bind(_context);
            StringAssert.Contains("STUB", ledger.StatusLine, "§14.2 station 5 is a stub and must say so on screen");

            GameObject vowGo = new GameObject("VowTable");
            vowGo.transform.SetParent(_scene.transform, false);
            VowTableStation vow = vowGo.AddComponent<VowTableStation>();
            vow.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            vow.Bind(_context);
            StringAssert.Contains("STUB", vow.StatusLine, "§14.2 station 6 is a stub and must say so on screen");
            StringAssert.Contains("Sealed", vow.StatusLine, "the Vow Table cannot open before six clears");
            Assert.IsFalse(vow.CanInteract);

            GameObject settingsGo = new GameObject("SettingsAlcove");
            settingsGo.transform.SetParent(_scene.transform, false);
            SettingsAlcove settings = settingsGo.AddComponent<SettingsAlcove>();
            settings.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            settings.Bind(_context);
            // D3 (Wave D) built the editable menu, so the alcove stopped advertising READ-ONLY — that claim is now
            // false and a test asserting it would be pinning a defect. What it must still do is be honest when there
            // is nothing behind it: this fixture builds no GameFlow, so there is no settings document to read and no
            // screen to open, and the plate says exactly that instead of offering a dead prompt.
            StringAssert.DoesNotContain("READ-ONLY", settings.StatusLine, "§14.2 station 7 has an editable menu as of D3");
            StringAssert.Contains("No SettingsService", settings.StatusLine, "with no GameFlow there is nothing to show");
            Assert.IsFalse(settings.CanInteract, "nothing to open and nothing to page through");
            Assert.IsFalse(settings.CanOpenScreen, "no menu stack registered an opener in this fixture");
            Assert.AreEqual("", settings.PromptLine);
        }

        [Test]
        public void TheSilentBellShowsOneFragmentPerFallenWarden()
        {
            GameObject go = new GameObject("SilentBell");
            go.transform.SetParent(_scene.transform, false);
            GameObject[] fragments = new GameObject[WardenTable.Count];
            for (int i = 0; i < fragments.Length; i++)
            {
                fragments[i] = new GameObject("Fragment_" + i);
                fragments[i].transform.SetParent(go.transform, false);
                fragments[i].SetActive(false);
            }
            SilentBell bell = go.AddComponent<SilentBell>();
            bell.Configure(fragments);
            bell.ConfigureReach(Vector3.zero, CloisterLayout.BellInteractRadius);
            bell.Bind(_context);

            Assert.AreEqual(0, bell.FragmentsShown);
            StringAssert.Contains("does not answer", bell.StatusLine);
            _progression.SetClearedMask(HubProgression.WithCleared(0, WardenId.Morrowfang));
            Assert.AreEqual(1, bell.FragmentsShown, "§14.4: one bell fragment appears per defeated warden");
            Assert.IsTrue(fragments[0].activeSelf);
            Assert.IsFalse(fragments[1].activeSelf);
        }
    }
}
