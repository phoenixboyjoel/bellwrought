// Bellwrought.Presentation — the one object presentation components read the simulation through (SHARED_CONTRACTS §1, §6).
// Wired by the Combat Lab / Capture Stage generators (Scripts/Capture/Editor) and, at runtime, by LabSceneRoot: the
// SimulationDriver lives in the Bootstrap scene (B1, additive load), so it cannot be a serialized cross-scene reference and is
// injected through SetDriver; the player ICombatant is a plain class built by PlayerController at Start and is injected
// through SetRuntimePlayer. Presentation never mutates combat truth: every reference here is read through a Contracts interface.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>
    /// Serialized hub for the presentation layer: the <see cref="SimulationDriver"/> (events + clock), the player and
    /// target combatants (Components implementing the Contracts interfaces, or runtime objects injected by the scene root),
    /// the optional boss encounter / practice seams, and the gameplay camera. Consumers hold a serialized reference to this
    /// and never search the scene.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-900)]
    public sealed class PresentationContext : MonoBehaviour
    {
        [SerializeField, Tooltip("Owner of gameplay time and the presentation event bus. Cross-scene (Bootstrap): injected by LabSceneRoot.SetDriver at Awake; only serialized for single-scene tests.")]
        private SimulationDriver driver;
        [SerializeField, Tooltip("Component implementing ICombatant (and usually IPlayerObservable / IDamageable) on the player prefab. Null in the Lab: the player combatant is a plain class injected at runtime.")]
        private Component playerCombatant;
        [SerializeField, Tooltip("Component implementing ICombatant (and usually IDamageable / IBreakable) on the target (Practice Effigy or boss).")]
        private Component targetCombatant;
        [SerializeField, Tooltip("Component implementing IBossEncounter (boss framework); optional in the Lab.")]
        private Component bossEncounter;
        [SerializeField, Tooltip("Component implementing IPracticeScenario; optional in the Lab.")]
        private Component practiceScenario;
        [SerializeField, Tooltip("The gameplay camera (B3 rig). Presentation reads it for captions/panning only.")]
        private Camera gameplayCamera;
        [SerializeField]
        private string targetDisplayName = "Practice Effigy";

        private Camera _cachedCamera;
        private object _runtimePlayer;
        private object _runtimeTarget;
        private object _runtimeEncounter;
        private object _runtimePractice;

        public SimulationDriver Driver => driver;
        public bool HasDriver => driver != null;
        public IPresentationEventSource Events => driver != null ? driver.Events : null;
        public ICombatClock Clock => driver != null ? driver.Clock : null;

        public Component PlayerComponent => playerCombatant;
        public Component TargetComponent => targetCombatant;
        public ICombatant Player => PlayerObject as ICombatant;
        public IPlayerObservable PlayerObservable => PlayerObject as IPlayerObservable;
        public IDamageable PlayerDamageable => PlayerObject as IDamageable;
        /// <summary>Read-only pool snapshot for the HUD's bind-time sample (fix wave 2, critic defect 4); null when the player does not expose one.</summary>
        public IPlayerPoolsView PlayerPools => PlayerObject as IPlayerPoolsView;
        public ICombatant Target => TargetObject as ICombatant;
        public IDamageable TargetDamageable => TargetObject as IDamageable;
        public IBreakable TargetBreakable => TargetObject as IBreakable;
        public IBossEncounter Encounter => (_runtimeEncounter != null ? _runtimeEncounter : (object)bossEncounter) as IBossEncounter;
        public IPracticeScenario Practice => (_runtimePractice != null ? _runtimePractice : (object)practiceScenario) as IPracticeScenario;
        public string TargetDisplayName => targetDisplayName;

        /// <summary>True once a player object (serialized component or runtime injection) is known.</summary>
        public bool HasPlayer => Player != null;

        private object PlayerObject => _runtimePlayer != null ? _runtimePlayer : (playerCombatant != null ? (object)playerCombatant : null);
        private object TargetObject => _runtimeTarget != null ? _runtimeTarget : (targetCombatant != null ? (object)targetCombatant : null);

        /// <summary>Player combatant id, or None when no player is wired yet (consumers then fall back to event adoption).</summary>
        public CombatantId PlayerId
        {
            get
            {
                ICombatant c = Player;
                return c != null ? c.Id : CombatantId.None;
            }
        }

        public CombatantId TargetId
        {
            get
            {
                ICombatant c = Target;
                return c != null ? c.Id : CombatantId.None;
            }
        }

        /// <summary>Gameplay camera; falls back to Camera.main once and caches it (never searched per frame).</summary>
        public Camera GameplayCamera
        {
            get
            {
                if (gameplayCamera != null) return gameplayCamera;
                if (_cachedCamera == null) _cachedCamera = Camera.main;
                return _cachedCamera;
            }
        }

        /// <summary>Generator / test wiring. Runtime gameplay code never calls this.</summary>
        public void Configure(SimulationDriver simulationDriver, Component player, Component target, Component encounter, Component practice, Camera camera, string targetName)
        {
            driver = simulationDriver;
            playerCombatant = player;
            targetCombatant = target;
            bossEncounter = encounter;
            practiceScenario = practice;
            gameplayCamera = camera;
            if (!string.IsNullOrEmpty(targetName)) targetDisplayName = targetName;
            _cachedCamera = null;
        }

        /// <summary>Runtime injection of the (cross-scene) driver by the scene root; harmless when unchanged.</summary>
        public void SetDriver(SimulationDriver simulationDriver)
        {
            driver = simulationDriver;
        }

        public void SetGameplayCamera(Camera camera)
        {
            gameplayCamera = camera;
            _cachedCamera = null;
        }

        /// <summary>Runtime injection of the player object (a plain ICombatant such as PlayerCombatant); null clears it.</summary>
        public void SetRuntimePlayer(object player)
        {
            _runtimePlayer = player;
        }

        public void SetRuntimeTarget(object target, string displayName)
        {
            _runtimeTarget = target;
            if (!string.IsNullOrEmpty(displayName)) targetDisplayName = displayName;
        }

        public void SetRuntimeEncounter(object encounter)
        {
            _runtimeEncounter = encounter;
        }

        public void SetRuntimePractice(object practice)
        {
            _runtimePractice = practice;
        }
    }
}
