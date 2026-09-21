// Bellwrought.Combat — scene host for the combat kernel: owns the IWorldQuery, HitDetection and CombatResolver and
// registers them in the driver's HitDetection/CombatResolver phases. Player and boss components register their
// combatants here. (A3 §8.3 wanted Combat free of MonoBehaviours; a scene needs one host and Presentation may not
// reference Combat, so this is the one exception — it holds no combat truth of its own.)
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Combat
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-900)]
    public sealed class CombatWorld : MonoBehaviour, ICombatantRegistry
    {
        [SerializeField, Tooltip("The SimulationDriver that steps the kernel. Defaults to a driver on the same GameObject.")]
        private SimulationDriver driver;
        [SerializeField, Tooltip("Resolver knobs compiled from Data/Weapons/attacks.json (rules block).")]
        private CombatRulesDefinition rules;
        [SerializeField, Tooltip("Use PhysX for static arena queries (ArenaSolid/ArenaLow). Tests substitute a planar fake through Bind.")]
        private bool usePhysxWorldQuery = true;

        private IWorldQuery _world;
        private CombatResolver _resolver;
        private HitDetection _detection;
        private bool _created;
        private bool _registered;

        public SimulationDriver Driver { get { EnsureCreated(); return driver; } }
        public CombatRulesDefinition Rules => rules;
        public IWorldQuery WorldQuery { get { EnsureCreated(); return _world; } }
        public CombatResolver Resolver { get { EnsureCreated(); return _resolver; } }
        public HitDetection Detection { get { EnsureCreated(); return _detection; } }
        public int ArenaSolidMask { get; private set; }
        public int ArenaBlockingMask { get; private set; }
        public bool IsCreated => _created;

        private bool _masksOverridden;
        private int _overrideSolidMask;
        private int _overrideLowMask;

        /// <summary>Scene generators and tests: supply the dependencies before the first tick. A null world keeps the configured default.</summary>
        public void Bind(SimulationDriver simulationDriver, CombatRulesDefinition combatRules, IWorldQuery world)
        {
            if (_registered) UnregisterSteps();
            driver = simulationDriver;
            rules = combatRules;
            _created = false;
            _world = world;
            EnsureCreated();
            if (isActiveAndEnabled) RegisterSteps();
        }

        /// <summary>
        /// Tests with a fake <see cref="IWorldQuery"/>: the layer masks the fake understands replace the TagManager lookup
        /// (ArenaSolid → the resolver's wall linecast; ArenaSolid | ArenaLow → motor blocking).
        /// </summary>
        public void Bind(SimulationDriver simulationDriver, CombatRulesDefinition combatRules, IWorldQuery world, int arenaSolidMask, int arenaLowMask)
        {
            _masksOverridden = true;
            _overrideSolidMask = arenaSolidMask;
            _overrideLowMask = arenaLowMask;
            Bind(simulationDriver, combatRules, world);
        }

        public void Register(ICombatant combatant)
        {
            EnsureCreated();
            _resolver.RegisterCombatant(combatant);
            _detection.Register(combatant);
            // D-7: an attacker that spawns hostile volumes (rings, shard lanes, debris) learns its world here, so no
            // composition root has to know those volumes exist and none of them can end up outside the one kernel.
            ISpawnsHostileVolumes spawner = combatant as ISpawnsHostileVolumes;
            if (spawner != null) spawner.AttachCombatRegistry(this);
        }

        public void Unregister(ICombatant combatant)
        {
            if (!_created) return;
            ISpawnsHostileVolumes spawner = combatant as ISpawnsHostileVolumes;
            if (spawner != null) spawner.AttachCombatRegistry(null);
            _resolver.UnregisterCombatant(combatant);
            _detection.Unregister(combatant);
        }

        public void RegisterAttack(AttackDefinition attack)
        {
            EnsureCreated();
            _resolver.RegisterAttack(attack);
        }

        /// <summary>Retry / scenario reset: clears instance tables, pending hits and close-call tracks (registrations survive).</summary>
        public void ResetKernel()
        {
            if (!_created) return;
            _resolver.Reset();
            _detection.Reset();
        }

        private void Awake()
        {
            EnsureCreated();
        }

        private void OnEnable()
        {
            EnsureCreated();
            RegisterSteps();
        }

        private void OnDisable()
        {
            UnregisterSteps();
        }

        private void EnsureCreated()
        {
            if (_created) return;
            if (driver == null) driver = GetComponent<SimulationDriver>();
            if (driver == null)
            {
                Debug.LogWarning("[Combat] CombatWorld has no SimulationDriver; call Bind(...) or place it beside the driver");
                return;
            }
            if (rules == null)
            {
                Debug.LogWarning("[Combat] CombatWorld has no CombatRulesDefinition; run the data generator and assign Data/Weapons/rules/CombatRules");
                return;
            }
            if (_masksOverridden)
            {
                ArenaSolidMask = _overrideSolidMask;
                ArenaBlockingMask = _overrideSolidMask | _overrideLowMask;
            }
            else
            {
                ArenaSolidMask = MaskOf(LayerNames.ArenaSolid);
                ArenaBlockingMask = ArenaSolidMask | MaskOf(LayerNames.ArenaLow);
            }
            if (_world == null && usePhysxWorldQuery) _world = new PhysxWorldQuery();
            _resolver = new CombatResolver(driver.Clock, driver.Publisher, _world, rules);
            _resolver.ArenaSolidMask = ArenaSolidMask;
            _detection = new HitDetection(driver.Clock, driver.Publisher, _resolver, rules);
            _created = true;
        }

        private void RegisterSteps()
        {
            if (!_created || _registered) return;
            driver.Register(SimulationPhase.HitDetection, _detection);
            driver.Register(SimulationPhase.CombatResolver, _resolver);
            _registered = true;
        }

        private void UnregisterSteps()
        {
            if (!_registered || driver == null) return;
            driver.Unregister(SimulationPhase.HitDetection, _detection);
            driver.Unregister(SimulationPhase.CombatResolver, _resolver);
            _registered = false;
        }

        /// <summary>Layer mask for a named layer; 0 (with a dev warning) when ProjectSettings lacks the layer.</summary>
        public static int MaskOf(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                DevLog.Warn("Combat", "layer '" + layerName + "' is not defined in ProjectSettings/TagManager; queries against it are disabled");
                return 0;
            }
            return 1 << layer;
        }
    }
}
