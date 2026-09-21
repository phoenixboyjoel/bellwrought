// Bellwrought.Bosses.Morrowfang — the Courtyard of the First Toll's scene root: the one object the rest of the game talks
// to. It binds the encounter and its driver to the simulation, holds the arena's named anchors (§11.7), watches the boss
// state for the facts a clear is made of, and hands the result to MorrowfangProgress so the hub's doors can open (§14.3).
//
// It deliberately knows nothing about the hub, the HUD, the camera rig or the player's assembly. Entering and leaving the
// fight go through IGameFlow, which is Core; the player and the camera arrive as Contracts interfaces. That is why this
// file compiles inside a boss assembly that may never reference Player, Input or Camera (SHARED_CONTRACTS §9).
using System;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    /// <summary>
    /// Player-side facts an attempt record wants but the boss cannot see (damage taken, phials, perfect guards).
    /// Whoever owns the run — the hub or the HUD model — may implement this; when nobody does, those fields stay unset
    /// (-1 / 0) rather than being invented.
    /// </summary>
    public interface IMorrowfangAttemptStats
    {
        float DamageTakenThisAttempt { get; }
        int PhialsUsedThisAttempt { get; }
        int PerfectGuardsThisAttempt { get; }
        string SelectedWeaponId { get; }
        string DifficultyId { get; }
        bool IsPracticeAttempt { get; }
    }

    [DisallowMultipleComponent]
    public sealed class MorrowfangArenaRoot : MonoBehaviour
    {
        [SerializeField] private BossEncounter encounter;
        [SerializeField] private MorrowfangDriver bossDriver;
        [SerializeField] private SimulationDriver simulation;
        [SerializeField] private MorrowfangAnchors anchors;
        [SerializeField, Tooltip("Begin the fight as soon as the player is bound (capture and test scenes). Real play begins at the threshold trigger.")]
        private bool beginOnBind = false;

        private readonly MorrowfangProgress _progress = new MorrowfangProgress();
        private IDisposable _stateSubscription;
        private IDisposable _phaseSubscription;
        private IMorrowfangAttemptStats _stats;
        private SaveService _save;
        private long _attemptStartTick;
        private int _breaksThisAttempt;
        private int _highestPhaseThisAttempt = 1;
        private bool _attemptFinished;
        private bool _bound;

        /// <summary>Raised once per attempt when Morrowfang reaches EncounterComplete. The hub may listen instead of polling the save.</summary>
        public event Action<MorrowfangAttemptResult> AttemptFinished;

        public BossEncounter Encounter => encounter;
        public MorrowfangAnchors Anchors => anchors;
        public MorrowfangProgress Progress => _progress;
        public bool IsBound => _bound;
        public int BreaksThisAttempt => _breaksThisAttempt;
        public int HighestPhaseThisAttempt => _highestPhaseThisAttempt;

        // ---------------------------------------------------------------- generator / flow wiring

        public void AuthorSerializedReferences(BossEncounter bossEncounter, MorrowfangDriver driverComponent, MorrowfangAnchors arenaAnchors)
        {
            AuthorSerializedReferences(bossEncounter, driverComponent, arenaAnchors, false);
        }

        /// <summary>
        /// Generator overload. <paramref name="beginFightOnBind"/> is authored explicitly and is FALSE for the shipped
        /// arena: real play begins when the player crosses the threshold (ArenaSceneRoot), never when the scene binds.
        /// Only capture and test scenes, which have no player walking in, pass true.
        /// </summary>
        public void AuthorSerializedReferences(BossEncounter bossEncounter, MorrowfangDriver driverComponent, MorrowfangAnchors arenaAnchors, bool beginFightOnBind)
        {
            encounter = bossEncounter;
            bossDriver = driverComponent;
            anchors = arenaAnchors;
            beginOnBind = beginFightOnBind;
        }

        /// <summary>True when this arena would start the fight the moment it binds (never true in the shipped arena).</summary>
        public bool BeginsOnBind => beginOnBind;

        /// <summary>Attach the fight to the simulation. Idempotent; safe before the player or camera exist.</summary>
        public void Bind(SimulationDriver driver)
        {
            if (driver == null || encounter == null) return;
            simulation = driver;
            encounter.Bind(driver);
            if (bossDriver != null) bossDriver.Bind(driver);
            if (_stateSubscription == null) _stateSubscription = driver.Events.Subscribe<BossStateChanged>(OnBossStateChanged);
            if (_phaseSubscription == null) _phaseSubscription = driver.Events.Subscribe<PhaseTransitionEnded>(OnPhaseTransitionEnded);
            _bound = true;
            BeginAttempt();
            if (beginOnBind) BeginFight();
        }

        /// <summary>The player's observable side (Contracts). Perception reads committed state only.</summary>
        public void SetPlayer(IPlayerObservable player)
        {
            if (encounter != null) encounter.SetPlayer(player);
        }

        /// <summary>The camera's safe-frame query (Contracts), so the brain never launches an attack from off screen.</summary>
        public void SetCamera(ICameraFrameQuery camera)
        {
            if (encounter != null) encounter.SetCamera(camera);
        }

        /// <summary>Optional player-side statistics provider for the attempt record.</summary>
        public void SetAttemptStats(IMorrowfangAttemptStats stats)
        {
            _stats = stats;
        }

        /// <summary>Register the progress participant with the save service (usually GameFlow.Current.Save).</summary>
        public void RegisterWithSave(SaveService save)
        {
            if (save == null || _save == save) return;
            _save = save;
            _save.Register(_progress);
            if (_save.HasWorking) _progress.ReadSave(_save.Working);
        }

        /// <summary>Player crossed the arena threshold (§16.3 entrance at south).</summary>
        public void BeginFight()
        {
            if (encounter != null) encounter.Begin();
        }

        /// <summary>Retry in place: no scene reload, under five seconds (Fencepost 2 condition).</summary>
        public void RetryAttempt(uint attemptSeed)
        {
            if (encounter == null) return;
            encounter.ResetEncounter(attemptSeed);
            BeginAttempt();
        }

        // ---------------------------------------------------------------- GameFlow hooks (§2.4, §14.3)

        /// <summary>Hub → arena. Uses the scene path Core already declares, so the hub never hard-codes a filename.</summary>
        public static bool EnterFromHub(IGameFlow flow)
        {
            if (flow == null) return false;
            return flow.EnterArena(ScenePaths.Morrowfang);
        }

        /// <summary>Arena → hub, on victory, on giving up, or from the pause menu.</summary>
        public static bool ExitToHub(IGameFlow flow)
        {
            if (flow == null) return false;
            return flow.ReturnToHub();
        }

        public bool ExitToHub()
        {
            return ExitToHub(GameFlow.Current);
        }

        // ---------------------------------------------------------------- attempt bookkeeping

        private void BeginAttempt()
        {
            _attemptStartTick = simulation != null ? simulation.Clock.Tick : 0;
            _breaksThisAttempt = 0;
            _highestPhaseThisAttempt = 1;
            _attemptFinished = false;
        }

        private void OnPhaseTransitionEnded(PhaseTransitionEnded evt)
        {
            if (encounter == null || evt.Boss != new CombatantId(MorrowfangIds.CombatantId)) return;
            if (evt.Phase > _highestPhaseThisAttempt) _highestPhaseThisAttempt = evt.Phase;
        }

        private void OnBossStateChanged(BossStateChanged evt)
        {
            if (encounter == null || evt.Boss != new CombatantId(MorrowfangIds.CombatantId)) return;
            if (evt.To == BossState.Stagger && evt.Stagger == StaggerKind.Break) _breaksThisAttempt++;
            if (evt.To != BossState.EncounterComplete || _attemptFinished) return;

            _attemptFinished = true;
            long now = simulation != null ? simulation.Clock.Tick : evt.Tick;
            float seconds = (float)((now - _attemptStartTick) * Sim.FixedDeltaD);

            MorrowfangAttemptResult result = new MorrowfangAttemptResult(
                true,
                _highestPhaseThisAttempt,
                seconds,
                _stats != null ? _stats.DamageTakenThisAttempt : -1f,
                _stats != null ? _stats.PhialsUsedThisAttempt : -1,
                _breaksThisAttempt,
                _stats != null ? _stats.PerfectGuardsThisAttempt : 0,
                _stats != null ? _stats.SelectedWeaponId : "",
                _stats != null ? _stats.DifficultyId : "Standard",
                _stats != null && _stats.IsPracticeAttempt);

            _progress.RecordAttempt(in result);
            if (_save != null && !result.Practice) _save.Save();
            Action<MorrowfangAttemptResult> handler = AttemptFinished;
            if (handler != null) handler(result);
        }

        private void OnDestroy()
        {
            if (_stateSubscription != null) { _stateSubscription.Dispose(); _stateSubscription = null; }
            if (_phaseSubscription != null) { _phaseSubscription.Dispose(); _phaseSubscription = null; }
            if (_save != null) { _save.Unregister(_progress); _save = null; }
        }
    }
}
