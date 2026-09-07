// Bellwrought.Hub — the base every §14.2 station derives from, plus the small context object HubSceneRoot hands them.
// A station owns three strings and one action: Title (what it is), StatusLine (what it currently is — including "not
// yet forged" and "stub"), PromptLine (what pressing Interact would do, or why it would do nothing) and Interact().
// Nothing here reaches into combat truth: stations call IGameFlow, PlayerController.EquipWeapon, and the hub's own
// progression service, and read SaveData through Core.
using System;
using Bellwrought.Bosses;
using Bellwrought.Core;
using Bellwrought.Player;
using UnityEngine;

namespace Bellwrought.Hub
{
    /// <summary>What a station is allowed to touch. Assembled once by HubSceneRoot; fields may be null in a partial scene.</summary>
    public sealed class HubContext
    {
        public IGameFlow Flow;
        public HubProgressionService Progression;
        public PlayerController Player;
        public PracticeEffigy Effigy;
        public SimulationDriver Driver;
        public SaveService Save;
        /// <summary>Set by HubSceneRoot: whether Scenes/CombatLab.unity can actually be loaded in this build.</summary>
        public bool CombatLabAvailable;

        public bool HasFlow => Flow != null;
    }

    [DisallowMultipleComponent]
    public abstract class HubStation : MonoBehaviour
    {
        protected const string Tag = "[Hub]";

        [SerializeField, Tooltip("Where the player must stand for this station's prompt to appear (CloisterLayout.Reach).")]
        private Vector3 reachPoint;
        [SerializeField, Tooltip("Prompt radius around the reach point.")]
        private float interactRadius = CloisterLayout.InteractRadius;

        private HubContext _context;

        /// <summary>Raised when Title/StatusLine/PromptLine may have changed, so the plaque redraws.</summary>
        public event Action Changed;

        public abstract StationKind Kind { get; }
        /// <summary>The name carved on the plaque.</summary>
        public abstract string Title { get; }
        /// <summary>The honest current state, always shown: "sealed", "not yet forged", "stub — records are not kept yet".</summary>
        public abstract string StatusLine { get; }
        /// <summary>What Interact would do right now, or "" when it would do nothing.</summary>
        public virtual string PromptLine => CanInteract ? "Interact" : "";
        /// <summary>False when pressing Interact must do nothing (the prompt then explains why through StatusLine).</summary>
        public virtual bool CanInteract => _context != null;

        public HubContext Context => _context;
        public Vector3 ReachPoint => reachPoint;
        public float InteractRadius => interactRadius;

        /// <summary>Editor generator: place the reach point (world space).</summary>
        public void ConfigureReach(Vector3 worldReachPoint, float radius)
        {
            reachPoint = worldReachPoint;
            interactRadius = radius;
        }

        /// <summary>HubSceneRoot: hand the station what it may touch. Calls OnBound, then raises Changed.</summary>
        public void Bind(HubContext context)
        {
            _context = context;
            OnBound();
            Raise();
        }

        protected virtual void OnBound() { }

        /// <summary>Performs the station's action. Only called when <see cref="CanInteract"/> is true.</summary>
        public abstract void Interact();

        /// <summary>Player position (planar) → is this station's prompt live?</summary>
        public bool IsPlayerInRange(Vector3 playerPosition)
        {
            float dx = playerPosition.x - reachPoint.x;
            float dz = playerPosition.z - reachPoint.z;
            return dx * dx + dz * dz <= interactRadius * interactRadius;
        }

        public float PlanarDistanceTo(Vector3 playerPosition)
        {
            float dx = playerPosition.x - reachPoint.x;
            float dz = playerPosition.z - reachPoint.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        protected void Raise()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }
    }
}
