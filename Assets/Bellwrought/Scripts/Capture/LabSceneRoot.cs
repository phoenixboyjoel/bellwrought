// Bellwrought.Capture — scene-side binder for the two QA scenes (Scenes/CombatLab.unity, Scenes/CaptureStage.unity).
// Those scenes are loaded additively under the B1 Bootstrap (GameFlow + SimulationDriver), so nothing in them can hold a
// serialized reference to the driver; this component resolves it at Awake (GameFlow.Current.Driver) and hands it to every
// seam that needs it (PresentationContext, CombatWorld, PlayerController, PracticeEffigy, InputRig, CameraRigRoot).
// When the scene is opened without Bootstrap (PlayMode tests, Editor play from the scene) it creates a standalone
// SimulationDriver so the Lab still runs; pause through IGameFlow is unavailable then and a warning says so.
// Execution order -2000: its Awake runs before every other Awake/OnEnable in the scene, so subscribers that read the
// PresentationContext in OnEnable already see the driver. The player ICombatant is a plain class built by
// PlayerController.Start, so the player-side wiring (lock target, soft body, context player) completes in the first Update.
// Lives in Bellwrought.Capture (BELLWROUGHT_QA) because both scenes exist only in QA-defined profiles (SHARED_CONTRACTS §9).
using Bellwrought.Bosses;
using Bellwrought.Camera;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2000)]
    public sealed class LabSceneRoot : MonoBehaviour
    {
        public const string StandaloneDriverName = "LabDriver (standalone)";
        private const string Tag = "[Lab]";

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
        [SerializeField] private ScenarioRunner runner;
        [SerializeField, Tooltip("Measures the rendered weapon against the target hurtboxes for the contact evidence.")]
        private RenderSocketProbe renderProbe;
        [SerializeField, Tooltip("Behaviour the effigy adopts when no scenario is running (the runner overrides it per scenario).")]
        private EffigyBehaviour effigyBehaviour = EffigyBehaviour.TelegraphedSwing;
        [SerializeField, Tooltip("Create a SimulationDriver when Bootstrap (GameFlow) is not loaded, so the scene runs on its own.")]
        private bool allowStandaloneDriver = true;
        [SerializeField] private float floorY;

        private SimulationDriver _driver;
        private bool _standalone;
        private bool _bound;
        private bool _wired;
        private int _warnings;

        public SimulationDriver Driver => _driver;
        public bool IsStandalone => _standalone;
        public bool IsBound => _bound;
        /// <summary>True once the player-side wiring (needs PlayerController.Start) completed.</summary>
        public bool IsWired => _wired;
        public int Warnings => _warnings;
        public PresentationContext Context => context;
        public PlayerController Player => player;
        public PracticeEffigy Effigy => effigy;
        public ScenarioRunner Runner => runner;

        private void Awake()
        {
            BindEarly();
        }

        private void Update()
        {
            if (!_wired) TryWireLate();
        }

        /// <summary>Resolves the driver and binds every scene seam that does not need the built player core. Idempotent.</summary>
        public void BindEarly()
        {
            if (_bound) return;
            _bound = true;
            _driver = ResolveDriver();
            if (_driver == null)
            {
                Warn("no SimulationDriver: Bootstrap is not loaded and allowStandaloneDriver is off; the Lab is inert");
                return;
            }
            if (context != null)
            {
                context.SetDriver(_driver);
                if (cameraRig != null && cameraRig.OutputCamera != null) context.SetGameplayCamera(cameraRig.OutputCamera);
                // Critic defect 11: without this every scenario logged "no IPracticeScenario wired" and every placement row
                // in ScenarioCatalog was silently dropped — the kits only looked right because the scene placement matched.
                // Resolved by component lookup, not a cast, so it binds whether B5 puts IPracticeScenario on PracticeEffigy
                // itself or on a sibling component of the effigy object.
                if (context.Practice == null && effigy != null)
                {
                    IPracticeScenario scenario = effigy.GetComponent<IPracticeScenario>();
                    if (scenario != null) context.SetRuntimePractice(scenario);
                    else Warn("nothing on the effigy implements IPracticeScenario: scenario placement rows are ignored (B5 seam)");
                }
            }
            else Warn("no PresentationContext wired");

            if (combatWorld != null)
            {
                combatWorld.Bind(_driver, rules != null ? rules : combatWorld.Rules, null);
                if (!combatWorld.IsCreated) Warn("CombatWorld did not create its kernel (rules asset missing? run the WeaponData generator)");
            }
            else Warn("no CombatWorld wired: no hit detection in this scene");

            if (effigy != null)
            {
                effigy.Bind(_driver);
                if (combatWorld != null && combatWorld.IsCreated) combatWorld.Register(effigy);
            }
            else Warn("no PracticeEffigy wired");

            if (cameraRig != null)
            {
                cameraRig.Bind(_driver);
                if (playerVisualRoot != null) cameraRig.SetPlayerVisualRoot(playerVisualRoot);
                cameraRig.SetContext(CameraContext.Lab);
                if (effigy != null && effigyLockPoint != null && cameraRig.Modes != null) cameraRig.Modes.RegisterLockTarget(effigy.Id, effigyLockPoint);
            }
            else Warn("no CameraRig wired (Prefabs/Camera/CameraRig.prefab absent at generation?)");

            if (inputRig != null)
            {
                inputRig.Bind(_driver);
                if (cameraRig != null) inputRig.SetCameraFrame(cameraRig.CameraFrame);
                if (playerVisualRoot != null) inputRig.SetAimOrigin(playerVisualRoot);
                inputRig.SetFloorY(floorY);
            }
            else Warn("no InputRig wired (Prefabs/Input/InputRig.prefab absent at generation?): live input unavailable, scripted scenarios still run");

            if (player != null)
            {
                if (combatWorld != null) player.Bind(combatWorld, inputRig);
                else Warn("player has no CombatWorld to bind to");
            }
            else Warn("no PlayerController wired (Prefabs/Player/TheUnfinished.prefab absent at generation?)");

            if (audioRouter != null && cameraRig != null && cameraRig.OutputCamera != null) audioRouter.SetListener(cameraRig.OutputCamera.transform);

            if (runner != null)
            {
                runner.SetPlayerVisualRoot(playerVisualRoot);
                if (renderProbe != null) runner.BindRenderProbe(renderProbe, playerVisualRoot);
                else Warn("no RenderSocketProbe wired: contact evidence falls back to simContact and the analyzer refuses to PASS");
            }
            if (renderProbe != null && context != null && player != null) renderProbe.Bind(context, player, playerVisualRoot != null ? playerVisualRoot : player.transform);
        }

        private bool TryWireLate()
        {
            if (_driver == null || player == null) { _wired = true; return true; }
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
            bool scenarioRunning = runner != null && runner.Status == ScenarioRunner.RunnerStatus.Running;
            if (effigy != null && !scenarioRunning) effigy.SetBehaviour(effigyBehaviour);
            _wired = true;
            Debug.Log(Tag + " wired (" + (_standalone ? "standalone driver" : "Bootstrap driver") + ", warnings " + _warnings + ")");
            return true;
        }

        private SimulationDriver ResolveDriver()
        {
            GameFlow flow = GameFlow.Current;
            if (flow != null && flow.Driver != null) return flow.Driver;
            if (!allowStandaloneDriver) return null;
            GameObject go = new GameObject(StandaloneDriverName);
            SimulationDriver driver = go.AddComponent<SimulationDriver>();
            _standalone = true;
            Debug.LogWarning(Tag + " Bootstrap (GameFlow) is not loaded: created a standalone SimulationDriver; pause through IGameFlow is unavailable in this session");
            return driver;
        }

        private void Warn(string message)
        {
            _warnings++;
            Debug.LogWarning(Tag + " " + message);
        }

        /// <summary>Generator wiring (Editor) including the render-socket probe. Every reference may be null; the root warns at runtime instead of failing.</summary>
        public void Configure(PresentationContext ctx, CombatWorld world, CombatRulesDefinition combatRules, PlayerController playerController, Transform visualRoot,
            PracticeEffigy practiceEffigy, Transform lockPoint, InputRig input, CameraRigRoot camera, AudioRouter router, ScenarioRunner scenarioRunner, float floor,
            RenderSocketProbe probe)
        {
            renderProbe = probe;
            Configure(ctx, world, combatRules, playerController, visualRoot, practiceEffigy, lockPoint, input, camera, router, scenarioRunner, floor);
        }

        /// <summary>Generator wiring (Editor). Every reference may be null; the root warns at runtime instead of failing.</summary>
        public void Configure(PresentationContext ctx, CombatWorld world, CombatRulesDefinition combatRules, PlayerController playerController, Transform visualRoot,
            PracticeEffigy practiceEffigy, Transform lockPoint, InputRig input, CameraRigRoot camera, AudioRouter router, ScenarioRunner scenarioRunner, float floor)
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
            runner = scenarioRunner;
            floorY = floor;
        }
    }
}
