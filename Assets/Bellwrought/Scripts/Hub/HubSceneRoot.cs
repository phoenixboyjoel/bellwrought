// Bellwrought.Hub — scene-side composition root for Scenes/Hub.unity, the hub's equivalent of Bellwrought.Capture's
// LabSceneRoot. It exists in a non-gated runtime assembly on purpose: the hub is in the ReleaseWin64 scene list
// (SHARED_CONTRACTS §9), so the thing that wires it cannot live behind BELLWROUGHT_QA the way the Lab's root does.
// The hub scene is loaded additively under Bootstrap, so nothing in it may hold a serialized reference to the driver;
// this component resolves it at Awake (GameFlow.Current.Driver) and hands it to every seam. Opened on its own (PlayMode
// tests, or double-clicking the scene) it creates a standalone driver and says so.
// Execution order -2000: before every other Awake/OnEnable in the scene, like LabSceneRoot.
using Bellwrought.Bosses;
using Bellwrought.Camera;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2000)]
    public sealed class HubSceneRoot : MonoBehaviour
    {
        public const string StandaloneDriverName = "HubDriver (standalone)";
        private const string Tag = "[Hub]";

        [SerializeField] private PresentationContext context;
        [SerializeField] private CombatWorld combatWorld;
        [SerializeField] private CombatRulesDefinition rules;
        [SerializeField] private PlayerController player;
        [SerializeField, Tooltip("Transform the camera follows and mouse aim originates from (the interpolated player root).")]
        private Transform playerVisualRoot;
        [SerializeField] private PracticeEffigy effigy;
        [SerializeField] private Transform effigyLockPoint;
        [SerializeField] private InputRig inputRig;
        [SerializeField] private CameraRigRoot cameraRig;
        [SerializeField] private AudioRouter audioRouter;
        [SerializeField] private HubProgressionService progression;
        [SerializeField] private HubInteractor interactor;
        [SerializeField] private HubStation[] stations = new HubStation[0];
        [SerializeField, Tooltip("Create a SimulationDriver when Bootstrap (GameFlow) is not loaded, so the hub opens on its own.")]
        private bool allowStandaloneDriver = true;
        [SerializeField] private Vector3 spawnPoint = CloisterLayout.Spawn;
        [SerializeField] private float spawnYaw = CloisterLayout.SpawnYaw;

        private SimulationDriver _driver;
        private HubContext _hubContext;
        private bool _standalone;
        private bool _bound;
        private bool _wired;
        private int _warnings;

        public SimulationDriver Driver => _driver;
        public bool IsStandalone => _standalone;
        public bool IsBound => _bound;
        /// <summary>True once the player-side wiring (which needs PlayerController.Start) completed.</summary>
        public bool IsWired => _wired;
        public int Warnings => _warnings;
        public HubContext HubContext => _hubContext;
        public HubProgressionService Progression => progression;
        public HubInteractor Interactor => interactor;
        public PlayerController Player => player;
        public PracticeEffigy Effigy => effigy;
        public Vector3 SpawnPoint => spawnPoint;

        public int StationCount => stations != null ? stations.Length : 0;
        public HubStation StationAt(int i) => stations != null && i >= 0 && i < stations.Length ? stations[i] : null;

        private void Awake()
        {
            BindEarly();
        }

        private void Update()
        {
            if (!_wired) TryWireLate();
        }

        /// <summary>Resolves the driver and binds everything that does not need the built player core. Idempotent.</summary>
        public void BindEarly()
        {
            if (_bound) return;
            _bound = true;
            _driver = ResolveDriver();
            if (_driver == null)
            {
                Warn("no SimulationDriver: Bootstrap is not loaded and allowStandaloneDriver is off; the cloister is inert");
                return;
            }

            if (progression != null) progression.TryRegister();
            else Warn("no HubProgressionService wired: every door falls back to an empty cleared set");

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
            else Warn("no CombatWorld wired: the Practice Effigy cannot be hit in the hub");

            if (effigy != null)
            {
                effigy.Bind(_driver);
                // The generator placed the transform; PlaceAt moves the simulation pose with it so a later
                // ResetEncounter re-reads the cloister placement instead of snapping the effigy to the origin.
                effigy.PlaceAt(effigy.transform.position, effigy.transform.eulerAngles.y);
                if (combatWorld != null && combatWorld.IsCreated) combatWorld.Register(effigy);
                if (context != null && context.Practice == null)
                {
                    IPracticeScenario scenario = effigy.GetComponent<IPracticeScenario>();
                    if (scenario != null) context.SetRuntimePractice(scenario);
                }
            }
            else Warn("no PracticeEffigy wired (Prefabs/Bosses/PracticeEffigy.prefab absent at generation?)");

            if (cameraRig != null)
            {
                cameraRig.Bind(_driver);
                if (playerVisualRoot != null) cameraRig.SetPlayerVisualRoot(playerVisualRoot);
                cameraRig.SetContext(CameraContext.Hub);
                if (effigy != null && effigyLockPoint != null && cameraRig.Modes != null) cameraRig.Modes.RegisterLockTarget(effigy.Id, effigyLockPoint);
            }
            else Warn("no CameraRig wired (Prefabs/Camera/CameraRig.prefab absent at generation?)");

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
                inputRig.SetFloorY(CloisterLayout.FloorY);
            }
            else Warn("no InputRig wired (Prefabs/Input/InputRig.prefab absent at generation?): the cloister cannot be walked");

            if (player != null)
            {
                if (combatWorld != null) player.Bind(combatWorld, inputRig);
                else Warn("player has no CombatWorld to bind to");
            }
            else Warn("no PlayerController wired (Prefabs/Player/TheUnfinished.prefab absent at generation?)");

            if (audioRouter != null && cameraRig != null && cameraRig.OutputCamera != null) audioRouter.SetListener(cameraRig.OutputCamera.transform);

            _hubContext = new HubContext
            {
                Flow = GameFlow.Current,
                Progression = progression,
                Player = player,
                Effigy = effigy,
                Driver = _driver,
                Save = GameFlow.Current != null ? GameFlow.Current.Save : null,
                CombatLabAvailable = HubScenes.IsLoadable(ScenePaths.CombatLab),
            };
            if (_hubContext.Flow == null) Warn("no GameFlow: doors and the return plinth cannot transition in this session");
            for (int i = 0; i < stations.Length; i++)
                if (stations[i] != null) stations[i].Bind(_hubContext);
        }

        private bool TryWireLate()
        {
            if (_driver == null) { _wired = true; return true; }
            if (player == null)
            {
                if (interactor != null) interactor.Bind(_driver, null);
                _wired = true;
                Debug.Log(Tag + " wired without a player (" + (_standalone ? "standalone driver" : "Bootstrap driver") + ", warnings " + _warnings + ")");
                return true;
            }
            if (!player.IsBuilt) return false; // PlayerController.Start has not run yet

            PlayerCombatant combatant = player.Combatant;
            if (context != null && combatant != null && context.Player == null) context.SetRuntimePlayer(combatant);
            if (effigy != null && player.Core != null)
            {
                player.Core.Lock.RegisterTarget(effigy);
                player.Core.Motor.RegisterSoftBody(effigy);
            }
            if (cameraRig != null && cameraRig.Modes != null && combatant != null) cameraRig.Modes.SetPlayerObservable(combatant);
            if (inputRig != null && combatant != null) inputRig.SetPlayerId(combatant.Id);

            // Enter the cloister at the entrance, on the Return plinth's axis (§14.3 "do not force a long walk").
            if (player.Core != null) player.Core.Motor.Teleport(spawnPoint, spawnYaw);

            if (interactor != null) interactor.Bind(_driver, player);
            else Warn("no HubInteractor wired: stations are visible but cannot be used");

            RefreshStations();
            _wired = true;
            Debug.Log(Tag + " wired (" + (_standalone ? "standalone driver" : "Bootstrap driver") + ", "
                + StationCount + " stations, warnings " + _warnings + ")");
            return true;
        }

        /// <summary>Re-evaluates every station (doors, bell, plinth) — used after a clear is recorded or a save is loaded.</summary>
        public void RefreshStations()
        {
            for (int i = 0; i < stations.Length; i++)
            {
                HubStation s = stations[i];
                if (s == null) continue;
                WardenDoor door = s as WardenDoor;
                if (door != null) { door.Refresh(); continue; }
                ReturnPlinth plinth = s as ReturnPlinth;
                if (plinth != null) { plinth.Refresh(); continue; }
                SilentBell bell = s as SilentBell;
                if (bell != null) { bell.Refresh(); continue; }
                CombatLabDoor lab = s as CombatLabDoor;
                if (lab != null) { lab.Refresh(); continue; }
                ReliquaryPlinth reliquary = s as ReliquaryPlinth;
                if (reliquary != null) reliquary.RefreshMarker();
            }
        }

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

        private void Warn(string message)
        {
            _warnings++;
            Debug.LogWarning(Tag + " " + message);
        }

        /// <summary>Generator wiring (Editor). Every reference may be null; the root warns at runtime instead of failing.</summary>
        public void Configure(PresentationContext ctx, CombatWorld world, CombatRulesDefinition combatRules, PlayerController playerController, Transform visualRoot,
            PracticeEffigy practiceEffigy, Transform lockPoint, InputRig input, CameraRigRoot camera, AudioRouter router,
            HubProgressionService progressionService, HubInteractor hubInteractor, HubStation[] allStations, Vector3 spawn, float yaw)
        {
            context = ctx;
            combatWorld = world;
            rules = combatRules;
            player = playerController;
            playerVisualRoot = visualRoot;
            effigy = practiceEffigy;
            effigyLockPoint = lockPoint;
            inputRig = input;
            cameraRig = camera;
            audioRouter = router;
            progression = progressionService;
            interactor = hubInteractor;
            stations = allStations ?? new HubStation[0];
            spawnPoint = spawn;
            spawnYaw = yaw;
        }
    }
}
