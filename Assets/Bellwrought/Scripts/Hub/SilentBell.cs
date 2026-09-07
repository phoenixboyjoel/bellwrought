// Bellwrought.Hub — §14.2 station 1 and §14.4 hub evolution. The Silent Bell is the central progress object: one
// fragment appears around it per fallen warden, and after all six it would sound. It has no interaction beyond reading
// it, so its Interact is a no-op and its prompt is empty; the fragments and the plate carry the whole state.
// The fragment objects are generated (six of them, hidden) and revealed by ClearedCount.
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class SilentBell : HubStation
    {
        [SerializeField, Tooltip("One fragment per warden, in door order. Shown as wardens fall (§14.4).")]
        private GameObject[] fragments = new GameObject[WardenTable.Count];

        private HubProgressionService _progression;
        private int _shown = -1;

        public override StationKind Kind => StationKind.SilentBell;
        public override string Title => "The Silent Bell";
        public int FragmentsShown => _shown < 0 ? 0 : _shown;

        public override string StatusLine
        {
            get
            {
                int cleared = _progression != null ? _progression.ClearedCount : 0;
                if (cleared >= WardenTable.Count) return "Six tones returned. The Bell can sound.";
                return cleared + " of " + WardenTable.Count + " tones returned. The Bell does not answer.";
            }
        }

        public override string PromptLine => "";
        public override bool CanInteract => false;

        public void Configure(GameObject[] fragmentObjects)
        {
            fragments = fragmentObjects ?? new GameObject[0];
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

        public void Refresh()
        {
            int cleared = _progression != null ? _progression.ClearedCount : 0;
            if (cleared == _shown) return;
            _shown = cleared;
            for (int i = 0; i < fragments.Length; i++)
            {
                if (fragments[i] == null) continue;
                bool on = i < cleared;
                if (fragments[i].activeSelf != on) fragments[i].SetActive(on);
            }
            Raise();
        }

        public override void Interact() { }
    }
}
