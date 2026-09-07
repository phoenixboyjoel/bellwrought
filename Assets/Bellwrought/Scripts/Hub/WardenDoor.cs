// Bellwrought.Hub — one of the six Warden Doors (§14.2 station 4, §14.3 access). The door's whole job is to be honest
// about what it is. Four states, four different things on the plate, and only one of them transitions:
//   Open         — forged, unlocked, arena present:  "Enter" → IGameFlow.EnterArena.
//   Sealed       — forged but §14.3 has not opened it: the rule is printed.
//   ArenaMissing — forged and unlocked but the arena scene is not in this build: says exactly that.
//   NotForged    — no fight is authored for this warden: "NOT YET FORGED", and Interact does nothing.
// Five of the six doors are NotForged at this fencepost, and they say so on the door. §2.5 forbids the alternative.
// The door leaf's material is swapped by the generator per state; this component only decides the state and the text.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class WardenDoor : HubStation
    {
        [SerializeField] private WardenId warden = WardenId.None;
        [SerializeField, Tooltip("Renderers tinted by door state (leaf, jamb inlay). Generator-assigned.")]
        private Renderer[] stateRenderers = new Renderer[0];
        [SerializeField, Tooltip("Material for an Open door (warm brass inlay, lit).")] private Material openMaterial;
        [SerializeField, Tooltip("Material for a Sealed door (cold iron).")] private Material sealedMaterial;
        [SerializeField, Tooltip("Material for a NotForged door (raw, unworked stone: never worked into a door at all).")] private Material unforgedMaterial;
        [SerializeField, Tooltip("Objects shown only while the door is Open (the threshold light).")] private GameObject[] openOnly = new GameObject[0];

        private WardenDoorState _state = WardenDoorState.NotForged;
        private bool _arenaAvailable;
        private HubProgressionService _progression;

        public WardenId Warden => warden;
        public WardenDoorState State => _state;
        /// <summary>Whether the arena scene resolved at the last refresh. Cached: SceneUtility is not free per frame.</summary>
        public bool ArenaAvailable => _arenaAvailable;
        public string ArenaScenePath => HubScenes.ArenaPath(warden);

        public override StationKind Kind => StationKind.WardenDoor;
        public override string Title => WardenTable.FullName(warden);

        public override string StatusLine
        {
            get
            {
                WardenEntry e = WardenTable.Get(warden);
                switch (_state)
                {
                    case WardenDoorState.Open:
                        return Context != null && Context.Progression != null && Context.Progression.IsCleared(warden)
                            ? "The way is open. This warden has fallen."
                            : "The way is open.";
                    case WardenDoorState.Sealed:
                        return "Sealed. " + (string.IsNullOrEmpty(e.UnlockRuleText) ? "Not yet opened." : e.UnlockRuleText);
                    case WardenDoorState.ArenaMissing:
                        return "The way is open, but this warden's arena is not in this build.";
                    default:
                        // The honest line. It is not a locked door; there is no fight behind it yet.
                        return "NOT YET FORGED. No fight stands behind this door in this build."
                            + (string.IsNullOrEmpty(e.UnlockRuleText) ? "" : " When it is forged: " + e.UnlockRuleText);
                }
            }
        }

        public override string PromptLine => _state == WardenDoorState.Open ? "Enter — " + WardenTable.Get(warden).DisplayName : "";
        public override bool CanInteract => _state == WardenDoorState.Open && Context != null && Context.HasFlow;

        /// <summary>Editor generator: assign the warden and the state-dependent presentation.</summary>
        public void Configure(WardenId id, Renderer[] renderers, Material open, Material sealedMat, Material unforged, GameObject[] openOnlyObjects)
        {
            warden = id;
            stateRenderers = renderers ?? new Renderer[0];
            openMaterial = open;
            sealedMaterial = sealedMat;
            unforgedMaterial = unforged;
            openOnly = openOnlyObjects ?? new GameObject[0];
        }

        protected override void OnBound()
        {
            if (!ReferenceEquals(_progression, null)) _progression.ProgressionChanged -= Refresh;
            _progression = Context != null ? Context.Progression : null;
            if (_progression != null) _progression.ProgressionChanged += Refresh;
            Refresh();
        }

        // ReferenceEquals, not !=: a destroyed MonoBehaviour compares equal to null through Unity's operator, which
        // would skip the unsubscribe and leave this handler on a live event. That is exactly the shape of the
        // DiagnosticsHub leak this pass found, and it does not get to happen here.
        private void OnDestroy()
        {
            if (!ReferenceEquals(_progression, null)) _progression.ProgressionChanged -= Refresh;
        }

        /// <summary>Recomputes the state from the progression rules and the scene-side arena truth.</summary>
        public void Refresh()
        {
            WardenEntry e = WardenTable.Get(warden);
            _arenaAvailable = e.HasAuthoredFight && HubScenes.IsLoadable(ArenaScenePath);
            int cleared = _progression != null ? _progression.ClearedMask : 0;
            WardenDoorState next = HubProgression.DoorState(warden, cleared, _arenaAvailable);
            _state = next;
            ApplyPresentation();
            Raise();
        }

        private void ApplyPresentation()
        {
            Material m = _state == WardenDoorState.Open ? openMaterial
                : _state == WardenDoorState.NotForged ? unforgedMaterial
                : sealedMaterial;
            if (m != null)
                for (int i = 0; i < stateRenderers.Length; i++)
                    if (stateRenderers[i] != null) stateRenderers[i].sharedMaterial = m;
            bool open = _state == WardenDoorState.Open;
            for (int i = 0; i < openOnly.Length; i++)
                if (openOnly[i] != null && openOnly[i].activeSelf != open) openOnly[i].SetActive(open);
        }

        public override void Interact()
        {
            if (_state != WardenDoorState.Open)
            {
                Debug.LogWarning(Tag + " " + WardenTable.SceneIdOf(warden) + " door refused: " + _state);
                return;
            }
            string path = ArenaScenePath;
            if (!HubScenes.IsLoadable(path))
            {
                // Between the last refresh and this press the scene stopped resolving. Never begin a transition to nothing.
                Debug.LogWarning(Tag + " " + WardenTable.SceneIdOf(warden) + " door refused: " + path + " is not loadable");
                Refresh();
                return;
            }
            if (Context.Progression != null) Context.Progression.SetLastAttempted(warden);
            Debug.Log(Tag + " entering " + WardenTable.SceneIdOf(warden) + " through the Warden Door");
            Context.Flow.EnterArena(path);
        }
    }
}
