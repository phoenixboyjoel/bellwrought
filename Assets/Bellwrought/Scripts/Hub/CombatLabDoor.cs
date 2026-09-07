// Bellwrought.Hub — the rehearsal arch in the Practice Effigy's alcove: the hub's route into the Combat Laboratory
// (§2.1 "one training space", §14.5 "frame-training options" that are deeper than a target in a courtyard).
// It belongs to §14.2 station 3, so its Kind is PracticeEffigy and it adds no ninth station to the cloister.
// The Combat Lab is only in the Development scene list (SHARED_CONTRACTS §9); in a Release build the arch reports that
// plainly instead of offering a transition that would enter a state with no content scene.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class CombatLabDoor : HubStation
    {
        [SerializeField, Tooltip("Shown only when the Combat Lab is actually loadable in this build.")]
        private GameObject openOnlyLight;

        private bool _available;

        public override StationKind Kind => StationKind.PracticeEffigy;
        public override string Title => "Rehearsal — The Combat Laboratory";

        public override string StatusLine => _available
            ? "Open. A measured room: three kits, one target, frame-stepped truth."
            : "Not in this build. The Laboratory ships only in the Development scene list.";

        public override string PromptLine => CanInteract ? "Enter the Laboratory" : "";
        public override bool CanInteract => _available && Context != null && Context.HasFlow;

        public void Configure(GameObject light)
        {
            openOnlyLight = light;
        }

        protected override void OnBound()
        {
            Refresh();
        }

        public void Refresh()
        {
            _available = HubScenes.IsLoadable(ScenePaths.CombatLab);
            if (openOnlyLight != null && openOnlyLight.activeSelf != _available) openOnlyLight.SetActive(_available);
            Raise();
        }

        public override void Interact()
        {
            if (!_available)
            {
                Debug.LogWarning(Tag + " rehearsal arch refused: " + ScenePaths.CombatLab + " is not in this build");
                return;
            }
            Debug.Log(Tag + " entering the Combat Laboratory from the cloister");
            Context.Flow.EnterCombatLab();
        }
    }
}
