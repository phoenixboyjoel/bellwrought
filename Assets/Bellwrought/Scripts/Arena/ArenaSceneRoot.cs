// Bellwrought.Arena — scene-side composition root for a boss arena (Scenes/Bosses/*.unity), modelled on
// Bellwrought.Hub's HubSceneRoot. Wave D, D-1: before this existed the arena scene loaded and activated cleanly and then
// did nothing, because MorrowfangArenaRoot.Bind/SetPlayer/SetCamera/RegisterWithSave had callers in PlayMode tests only.
// No player, no input rig, no HUD, no AudioListener and — the grey screen itself — no CameraModeService.SetContext, so
// CameraModeService.Apply never ran, no CinemachineCamera was ever made live, and the CinemachineBrain left the output
// camera at the origin staring at the darkest material in the project.
//
// Why a new assembly: SHARED_CONTRACTS §9 forbids Bellwrought.Bosses from referencing Player, Input or Camera, and that
// rule is correct. The arena's composition layer needs all three, so it lives here beside the Hub's, not in a boss
// assembly. Like Bellwrought.Hub this is a composition layer: it may reference the domains it assembles, and nothing
// references it.
//
// The arena scene is loaded additively under Bootstrap, so nothing in it may hold a serialized reference to the driver;
// this component resolves it at Awake (GameFlow.Current.Driver) and hands it to every seam. Opened on its own (PlayMode
// tests, or double-clicking the scene) it creates a standalone driver and says so.
// Execution order -2000: before every other Awake/OnEnable in the scene, like HubSceneRoot and LabSceneRoot.
using System;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Camera;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Menus;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Arena
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2000)]
    public sealed class ArenaSceneRoot : MonoBehaviour, IMorrowfangAttemptStats
    {
        public const string StandaloneDriverName = "ArenaDriver (standalone)";
        private const string Tag = "[Arena]";

        [SerializeField] private PresentationContext context;
        [SerializeField] private CombatWorld combatWorld;
        [SerializeField] private CombatRulesDefinition rules;
        [SerializeField] private PlayerController player;
        [SerializeField, Tooltip("Transform the camera follows and mouse aim originates from (the interpolated player root).")]
        private Transform playerVisualRoot;
        [SerializeField] private InputRig inputRig;
        [SerializeField] private CameraRigRoot cameraRig;
        [SerializeField] private AudioRouter audioRouter;
        [SerializeField, Tooltip("HudView on Prefabs/UI/Hud.prefab. Held disabled until the player core exists so it binds with real ids.")]
        private HudView hud;
        [SerializeField] private MorrowfangArenaRoot arena;
        [SerializeField, Tooltip("Transform the camera frames as the boss (the prefab's LockOn child, chest height).")]
        private Transform bossLockPoint;
        [SerializeField, Tooltip("Create a SimulationDriver when Bootstrap (GameFlow) is not loaded, so the arena opens on its own.")]
        private bool allowStandaloneDriver = true;
        [SerializeField, Tooltip("Where the player enters the arena (§16.3 entrance at south).")]
        private Vector3 spawnPoint = new Vector3(0f, 0f, -10.9f);
        [SerializeField] private float spawnYaw;
        [SerializeField] private float floorY;
        [SerializeField, Tooltip("Planar distance from the arena centre at which crossing inward starts the fight. The fight NEVER starts on bind in real play.")]
        private float thresholdRadius = 9f;
        [SerializeField, Tooltip("Real seconds between the player's death and the in-place retry. A Fencepost 2 condition caps the whole loop at 5 s, so this stays under it. Must also outlast the death card, or the player never sees it.")]
        // Wave H, root. Was 1.5 s, which predated the death card existing. SHARED_CONTRACTS §5.2 authors
        // `DeathScreenRequested` at +1.20 s and the menu beat at +1.80 s, and H5's card runs 0.30/1.60/0.40 = 2.30 s
        // from that request. At 1.5 s the retry fired BEFORE the contract's own menu beat and the player saw roughly
        // 0.3 s of a card built to run 2.3 s — the genre's signature moment, clipped by a number authored when
        // nothing rendered it. 3.6 s lets the card finish (1.20 + 2.30 = 3.50) with 0.1 s of air, and still clears
        // the Fencepost 2 "< 5 s" retry condition by 1.4 s.
        private float retryDelaySeconds = 3.6f;
        [SerializeField, Tooltip("Real seconds the victory is held on screen before the return to the cloister.")]
        private float victoryDelaySeconds = 3f;

        private SimulationDriver _driver;
        private BossEncounter _encounter;
        private CombatantId _playerId = CombatantId.None;
        private CombatantId _bossId = CombatantId.None;
        private IDisposable _healthSub, _diedSub, _phialSub, _perfectSub, _playerStateSub;
        private bool _standalone;
        private bool _bound;
        private bool _wired;
        private bool _hudGated;
        private bool _probeRegistered;
        private int _warnings;

        private bool _fightBegun;
        private bool _playerDead;
        private bool _cleared;
        private float _retryAt = -1f;
        private float _returnAt = -1f;
        private bool _returnRequested;
        private uint _nextSeed = 1u;
        private int _attempts;

        private float _damageTaken;
        private int _phialsUsed;
        private int _perfectGuards;

        // ---------------------------------------------------------------- observable state (tests and diagnostics)

        public SimulationDriver Driver => _driver;
        public bool IsStandalone => _standalone;
        public bool IsBound => _bound;
        /// <summary>True once the player-side wiring (which needs PlayerController.Start) completed.</summary>
        public bool IsWired => _wired;
        public int Warnings => _warnings;
        public PlayerController Player => player;
        public CameraRigRoot CameraRig => cameraRig;
        public HudView Hud => hud;
        public MorrowfangArenaRoot Arena => arena;
        public BossEncounter Encounter => _encounter;
        /// <summary>True once the player crossed the threshold and BossEncounter.Begin() was called for this attempt.</summary>
        public bool FightBegun => _fightBegun;
        public bool PlayerDead => _playerDead;
        public bool Cleared => _cleared;
        /// <summary>Attempts started in this visit, including the first.</summary>
        public int Attempts => _attempts;

        /// <summary>
        /// True while walking out of this arena would lose something: there is a run here and the boss is not beaten.
        /// This is the probe D2's pause menu asks before "Return to Hub" / "Quit"; the stack's own default answers
        /// "the flow state is Arena or CombatLab", which is right on the way in and wrong on the way out — it keeps
        /// asking "are you sure?" in a courtyard whose boss is already dead. That case is what this fixes.
        ///
        /// It deliberately does NOT also require the threshold to have been crossed, even though this root knows.
        /// PauseMenuTests.ReturnToHubFromTheArenaAsksFirstAndThenGoesHome asserts that entering the arena is already
        /// enough to warrant the prompt, and that call is D2's to make, not D1's. See the shared-contract note.
        /// </summary>
        public bool IsFightInProgress
        {
            get
            {
                if (_cleared || _encounter == null) return false;
                BossState s = _encounter.State;
                return s != BossState.EncounterComplete && s != BossState.Death;
            }
        }
        public Vector3 SpawnPoint => spawnPoint;
        public float ThresholdRadius => thresholdRadius;

        // ---------------------------------------------------------------- IMorrowfangAttemptStats

        public float DamageTakenThisAttempt => _damageTaken;
        public int PhialsUsedThisAttempt => _phialsUsed;
        public int PerfectGuardsThisAttempt => _perfectGuards;
        public string SelectedWeaponId
        {
            get
            {
                if (player == null || player.Core == null) return "";
                WeaponDefinition w = player.Core.Weapon;
                return w != null ? w.Id : "";
            }
        }
        public string DifficultyId => "Standard";
        public bool IsPracticeAttempt => false;

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            BindEarly();
        }

        private void Update()
        {
            if (!_wired && !TryWireLate()) return;
            TickThreshold();
            TickRetry();
            TickReturn();
        }

        private void OnDestroy()
        {
            Dispose(ref _healthSub);
            Dispose(ref _diedSub);
            Dispose(ref _phialSub);
            Dispose(ref _perfectSub);
            Dispose(ref _playerStateSub);
            if (arena != null) arena.AttemptFinished -= OnAttemptFinished;
            // The stack lives in Bootstrap and outlives this scene. A probe closure left behind would keep answering
            // for a destroyed arena — the same shape as the handler leaks WardenDoor and DiagnosticsHub were bitten by.
            // Null restores the stack's own default, which is correct everywhere outside an arena.
            if (_probeRegistered)
            {
                MenuScreenStack stack = MenuScreenStack.Current;
                if (stack != null) stack.SetFightInProgressProbe(null);
                _probeRegistered = false;
            }
        }

        private static void Dispose(ref IDisposable sub)
        {
            if (sub == null) return;
            sub.Dispose();
            sub = null;
        }

        // ---------------------------------------------------------------- pass 1: everything that does not need the player core

        /// <summary>Resolves the driver and binds everything that does not need the built player core. Idempotent.</summary>
        public void BindEarly()
        {
            if (_bound) return;
            _bound = true;
            _driver = ResolveDriver();
            if (_driver == null)
            {
                Warn("no SimulationDriver: Bootstrap is not loaded and allowStandaloneDriver is off; the arena is inert");
                return;
            }

            if (context != null)
            {
                context.SetDriver(_driver);
                if (cameraRig != null && cameraRig.OutputCamera != null) context.SetGameplayCamera(cameraRig.OutputCamera);
            }
            else Warn("no PresentationContext wired");

            if (combatWorld != null)
            {
                combatWorld.Bind(_driver, rules != null ? rules : combatWorld.Rules, null);
                if (!combatWorld.IsCreated) Warn("CombatWorld did not create its kernel (rules asset missing? run the WeaponData generator)");
            }
            else Warn("no CombatWorld wired: nothing in this arena can be hit");

            // The fight. Bind() rebuilds BossHealth with the live publisher, so every reference to it is taken afterwards.
            if (arena != null)
            {
                arena.Bind(_driver);
                _encounter = arena.Encounter;
                if (_encounter == null) Warn("MorrowfangArenaRoot has no BossEncounter (the boss prefab failed to instantiate at generation?)");
                else
                {
                    _bossId = _encounter.Health != null ? _encounter.Health.Id : CombatantId.None;
                    _nextSeed = _encounter.AttemptSeed;
                    if (combatWorld != null && combatWorld.IsCreated && _encounter.Health != null) combatWorld.Register(_encounter.Health);
                    else if (combatWorld != null) Warn("the boss could not be registered with the CombatWorld: the player's attacks will pass through it");
                    if (context != null)
                    {
                        // BossHealth, not the BossEncounter component: it is the IDamageable/IBreakable the HUD's target
                        // bar and Break meter read. The encounter itself goes in as the IBossEncounter.
                        context.SetRuntimeTarget(_encounter.Health, MorrowfangIds.DisplayName);
                        context.SetRuntimeEncounter(_encounter);
                    }
                }
                arena.SetAttemptStats(this);
                _attempts = 1;
            }
            else Warn("no MorrowfangArenaRoot wired: there is no fight in this arena");

            if (cameraRig != null)
            {
                cameraRig.Bind(_driver);
                if (playerVisualRoot != null) cameraRig.SetPlayerVisualRoot(playerVisualRoot);
                // D-1's root cause: nothing in the game had ever set CameraContext.Arena, so CM_Arena was never made live.
                cameraRig.SetContext(CameraContext.Arena);
                if (cameraRig.Modes != null && bossLockPoint != null && !_bossId.IsNone) cameraRig.Modes.RegisterLockTarget(_bossId, bossLockPoint);
                else if (bossLockPoint == null) Warn("no boss lock point wired: the camera cannot frame the boss and hard lock has nothing to hold");
                // D-024e: the boss no longer takes a camera at all. Its attack gate used to reject any branch whose
                // target had left the safe frame, which a free orbit turns into an off switch; the replacement is range
                // plus a real ArenaSolid line of sight, wired from the CombatResolver (R-042 supersedes R-033).
            }
            else Warn("no CameraRig wired (Prefabs/Camera/CameraRig.prefab absent at generation?): the arena renders from the origin");

            if (inputRig != null)
            {
                inputRig.Bind(_driver);
                if (cameraRig != null)
                {
                    inputRig.SetCameraFrame(cameraRig.CameraFrame);
                    // The camera's control face (orbit / zoom / recenter). Both ends of this shipped separately and
                    // nothing joined them, so the orbit was unreachable in play until this line existed.
                    inputRig.SetCameraControl(cameraRig.CameraControl);
                }
                if (playerVisualRoot != null) inputRig.SetAimOrigin(playerVisualRoot);
                inputRig.SetFloorY(floorY);
            }
            else Warn("no InputRig wired (Prefabs/Input/InputRig.prefab absent at generation?): the arena cannot be played");

            if (player != null)
            {
                if (combatWorld != null) player.Bind(combatWorld, inputRig);
                else Warn("player has no CombatWorld to bind to");
            }
            else Warn("no PlayerController wired (Prefabs/Player/TheUnfinished.prefab absent at generation?)");

            if (audioRouter != null && cameraRig != null && cameraRig.OutputCamera != null) audioRouter.SetListener(cameraRig.OutputCamera.transform);
            VerifyAudioListener();

            // The HUD binds its model once, in OnEnable, from context.PlayerId / PlayerPools. Those do not exist until
            // PlayerController.Start has run, so the view is held disabled through pass 1 and released in pass 2 rather
            // than binding to an empty player and never rebinding.
            if (hud != null)
            {
                hud.SetContext(context);
                if (hud.enabled) { hud.enabled = false; _hudGated = true; }
            }
            else Warn("no HudView wired (Prefabs/UI/Hud.prefab absent at generation?): the fight runs with no health, stamina, Toll or boss bar");

            if (GameFlow.Current == null) Warn("no GameFlow: this arena cannot return to the cloister in this session");
            else if (arena != null) arena.RegisterWithSave(GameFlow.Current.Save);

            if (arena != null) arena.AttemptFinished += OnAttemptFinished;
        }

        // ---------------------------------------------------------------- pass 2: the player core exists

        private bool TryWireLate()
        {
            if (_driver == null) { _wired = true; return true; }
            if (player == null)
            {
                _wired = true;
                Debug.Log(Tag + " wired without a player (" + DriverLabel() + ", warnings " + _warnings + ")");
                return true;
            }
            if (!player.IsBuilt) return false;   // PlayerController.Start has not run yet

            PlayerCombatant combatant = player.Combatant;
            if (combatant != null)
            {
                _playerId = combatant.Id;
                if (context != null && context.Player == null) context.SetRuntimePlayer(combatant);
                if (arena != null) arena.SetPlayer(combatant);
                if (cameraRig != null && cameraRig.Modes != null) cameraRig.Modes.SetPlayerObservable(combatant);
                if (inputRig != null) inputRig.SetPlayerId(combatant.Id);
                if (inputRig != null && player.Core != null && player.Core.Weapon != null) inputRig.SetWeapon(player.Core.Weapon.WeaponId);
            }
            else Warn("the player built without a PlayerCombatant");

            if (_encounter != null && player.Core != null)
            {
                player.Core.Lock.RegisterTarget(_encounter);
                if (_encounter.Health != null) player.Core.Motor.RegisterSoftBody(_encounter.Health);
            }

            // Enter at the south entrance (§16.3). The generator placed the prefab there too; this makes the simulation
            // pose agree with it instead of leaving the motor at the origin.
            if (player.Core != null) player.Core.ResetForAttempt(_driver.Clock.Tick, spawnPoint, spawnYaw);

            SubscribeAttemptStats();

            // D2's seam. Its default probe is "the flow state is Arena or CombatLab", which cries wolf at a player who
            // has not crossed the threshold yet or is standing over a dead boss. Replaced with the truth.
            MenuScreenStack stack = MenuScreenStack.Current;
            if (stack != null) { stack.SetFightInProgressProbe(() => IsFightInProgress); _probeRegistered = true; }

            if (hud != null && _hudGated)
            {
                hud.enabled = true;      // OnEnable → TryBind, now with the real player id, maxima and pools
                _hudGated = false;
            }

            _wired = true;
            Debug.Log(Tag + " wired (" + DriverLabel()
                + ", " + (_encounter != null ? MorrowfangIds.DisplayName : "no boss")
                + ", camera " + (cameraRig != null && cameraRig.Modes != null ? cameraRig.Modes.Context.ToString() : "none")
                + ", live vcam " + LiveCameraName()
                + ", HUD " + (hud != null ? "present" : "absent")
                + ", threshold " + thresholdRadius.ToString("0.0") + " m"
                + ", warnings " + _warnings + ")");
            return true;
        }

        private string LiveCameraName()
        {
            if (cameraRig == null || cameraRig.Modes == null) return "none";
            Unity.Cinemachine.CinemachineCamera live = cameraRig.Modes.LiveCamera;
            return live != null ? live.name : "none";
        }

        private string DriverLabel()
        {
            return _standalone ? "standalone driver" : "Bootstrap driver";
        }

        // ---------------------------------------------------------------- the fight starts at the threshold

        private void TickThreshold()
        {
            if (_fightBegun || arena == null || _encounter == null || player == null || player.Core == null) return;
            if (_playerDead) return;
            Vector3 p = player.Core.Motor.Position;
            float dx = p.x, dz = p.z;
            if (dx * dx + dz * dz > thresholdRadius * thresholdRadius) return;
            _fightBegun = true;
            arena.BeginFight();
            Debug.Log(Tag + " threshold crossed at " + Mathf.Sqrt(dx * dx + dz * dz).ToString("0.0") + " m; the fight begins (attempt " + _attempts + ")");
        }

        /// <summary>Tests and QA: start the fight without walking in. Real play always crosses the threshold.</summary>
        public void BeginFightNow()
        {
            if (_fightBegun || arena == null) return;
            _fightBegun = true;
            arena.BeginFight();
        }

        // ---------------------------------------------------------------- death → retry in place (no scene reload)

        private void OnPlayerStateChanged(PlayerStateChanged e)
        {
            if (e.To == PlayerState.Death) MarkPlayerDead();
        }

        private void OnDied(Died e)
        {
            if (!_playerId.IsNone && e.Victim == _playerId) MarkPlayerDead();
        }

        private void MarkPlayerDead()
        {
            if (_playerDead || _cleared) return;
            _playerDead = true;
            _retryAt = Time.unscaledTime + (retryDelaySeconds > 0f ? retryDelaySeconds : 0f);
            Debug.Log(Tag + " the player fell on attempt " + _attempts + "; retrying in place in " + retryDelaySeconds.ToString("0.0") + " s");
        }

        private void TickRetry()
        {
            if (!_playerDead || _retryAt < 0f) return;
            // Unscaled, because Time.timeScale is 0 while paused and a scaled timer would never fire; but a paused game
            // must not retry behind the pause menu either, so the deadline slides instead.
            if (IsPaused()) { _retryAt = Time.unscaledTime + retryDelaySeconds; return; }
            if (Time.unscaledTime < _retryAt) return;
            _retryAt = -1f;
            RetryNow();
        }

        private static bool IsPaused()
        {
            GameFlow flow = GameFlow.Current;
            return flow != null && flow.IsPaused;
        }

        /// <summary>Retry in place: no scene reload (a Fencepost 2 condition). Boss, kernel, player and threshold all reset.</summary>
        public void RetryNow()
        {
            if (arena == null || _driver == null) return;
            unchecked { _nextSeed++; }
            if (combatWorld != null && combatWorld.IsCreated) combatWorld.ResetKernel();
            arena.RetryAttempt(_nextSeed);
            if (player != null && player.Core != null) player.Core.ResetForAttempt(_driver.Clock.Tick, spawnPoint, spawnYaw);
            _damageTaken = 0f;
            _phialsUsed = 0;
            _perfectGuards = 0;
            _playerDead = false;
            _fightBegun = false;
            _attempts++;
            Debug.Log(Tag + " retry ready (attempt " + _attempts + ", seed " + _nextSeed + "); cross the threshold to begin");
        }

        // ---------------------------------------------------------------- victory → record the clear, return to the hub

        private void OnAttemptFinished(MorrowfangAttemptResult result)
        {
            if (!result.Cleared) return;
            _cleared = true;
            _playerDead = false;
            _retryAt = -1f;
            // MorrowfangArenaRoot already ran SaveService.Save() for this result, so MorrowfangProgress has put the
            // clear on disk under the boss's own id. WardenTable.Parse reads that id itself (Wave D, D-6), so there
            // is nothing for this root to mirror and nothing for it to write.
            _returnAt = Time.unscaledTime + (victoryDelaySeconds > 0f ? victoryDelaySeconds : 0f);
            Debug.Log(Tag + " cleared in " + result.Seconds.ToString("0.0") + " s on attempt " + _attempts
                + " (phase " + result.HighestPhaseReached + ", breaks " + result.Breaks + "); returning to the cloister");
        }

        private void TickReturn()
        {
            if (!_cleared || _returnRequested || _returnAt < 0f) return;
            if (IsPaused()) { _returnAt = Time.unscaledTime + victoryDelaySeconds; return; }
            if (Time.unscaledTime < _returnAt) return;
            _returnRequested = true;
            if (!MorrowfangArenaRoot.ExitToHub(GameFlow.Current))
            {
                _returnRequested = false;
                _returnAt = Time.unscaledTime + 0.5f;    // a transition is already running; ask again shortly
            }
        }

        /// <summary>Tests and the pause menu's "give up": leave without a clear.</summary>
        public bool ExitToHub()
        {
            return MorrowfangArenaRoot.ExitToHub(GameFlow.Current);
        }

        // ---------------------------------------------------------------- attempt statistics (the record a clear is made of)

        private void SubscribeAttemptStats()
        {
            if (_driver == null || _healthSub != null) return;
            _healthSub = _driver.Events.Subscribe<HealthChanged>(OnHealthChanged);
            _diedSub = _driver.Events.Subscribe<Died>(OnDied);
            _phialSub = _driver.Events.Subscribe<PhialEvent>(OnPhial);
            _perfectSub = _driver.Events.Subscribe<PerfectGuarded>(OnPerfectGuarded);
            _playerStateSub = _driver.Events.Subscribe<PlayerStateChanged>(OnPlayerStateChanged);
        }

        private void OnHealthChanged(HealthChanged e)
        {
            if (_playerId.IsNone || e.Owner != _playerId) return;
            float lost = e.Previous - e.Current;
            if (lost > 0f) _damageTaken += lost;
        }

        private void OnPhial(PhialEvent e)
        {
            if (e.Phase == PhialPhase.Applied) _phialsUsed++;
        }

        private void OnPerfectGuarded(PerfectGuarded e)
        {
            if (_playerId.IsNone || e.Target == _playerId) _perfectGuards++;
        }

        // ---------------------------------------------------------------- plumbing

        private SimulationDriver ResolveDriver()
        {
            GameFlow flow = GameFlow.Current;
            if (flow != null && flow.Driver != null) return flow.Driver;
            if (!allowStandaloneDriver) return null;
            GameObject go = new GameObject(StandaloneDriverName);
            SimulationDriver driver = go.AddComponent<SimulationDriver>();
            _standalone = true;
            Debug.LogWarning(Tag + " Bootstrap (GameFlow) is not loaded: created a standalone SimulationDriver; scene flow through IGameFlow is unavailable in this session");
            return driver;
        }

        /// <summary>
        /// Exactly one enabled AudioListener has to exist or the fight is silent (none) or Unity warns every frame (two).
        /// The CameraRig prefab carries one on its output camera; this only reports what is actually there.
        /// </summary>
        private void VerifyAudioListener()
        {
            AudioListener[] all = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int enabled = 0;
            for (int i = 0; i < all.Length; i++) if (all[i].enabled) enabled++;
            if (enabled == 0) Warn("no enabled AudioListener in the loaded scenes: the arena is silent");
            else if (enabled > 1) Warn(enabled + " enabled AudioListeners in the loaded scenes: Unity mixes from an arbitrary one");
        }

        private void Warn(string message)
        {
            _warnings++;
            Debug.LogWarning(Tag + " " + message);
        }

        /// <summary>Generator wiring (Editor). Every reference may be null; the root warns at runtime instead of failing.</summary>
        public void Configure(PresentationContext ctx, CombatWorld world, CombatRulesDefinition combatRules, PlayerController playerController, Transform visualRoot,
            InputRig input, CameraRigRoot camera, AudioRouter router, HudView hudView, MorrowfangArenaRoot arenaRoot, Transform lockPoint,
            Vector3 spawn, float yaw, float floor, float threshold)
        {
            context = ctx;
            combatWorld = world;
            rules = combatRules;
            player = playerController;
            playerVisualRoot = visualRoot;
            inputRig = input;
            cameraRig = camera;
            audioRouter = router;
            hud = hudView;
            arena = arenaRoot;
            bossLockPoint = lockPoint;
            spawnPoint = spawn;
            spawnYaw = yaw;
            floorY = floor;
            thresholdRadius = threshold;
        }
    }
}
