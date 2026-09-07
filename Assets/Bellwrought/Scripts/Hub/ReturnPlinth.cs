// Bellwrought.Hub — §14.2 station 8: "Return plinth — retry last boss or enter next available boss quickly", and §14.3's
// "Do not force a long walk or repeated cutscene between attempts". It stands on the entrance axis, 3.2 m from where the
// player appears, so returning from a death and going straight back in is two steps and one press.
// Target selection is HubProgression.NextAvailable over the doors that are genuinely enterable right now (forged,
// unlocked, arena scene resolvable). When nothing is enterable — which is the state of this build, because no arena
// scene exists yet — the plinth says exactly that and refuses. It never begins a transition to a scene that is absent.
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class ReturnPlinth : HubStation
    {
        [SerializeField, Tooltip("Lit only while a warden is actually enterable.")]
        private GameObject readyLight;

        private HubProgressionService _progression;
        private WardenId _target = WardenId.None;
        private bool _isRetry;

        public override StationKind Kind => StationKind.ReturnPlinth;
        public override string Title => "The Return Plinth";

        /// <summary>The warden this plinth would send the player to right now (None when nothing is enterable).</summary>
        public WardenId Target => _target;
        public bool IsRetry => _isRetry;

        public override string StatusLine
        {
            get
            {
                if (_target != WardenId.None)
                    return (_isRetry ? "Return to " : "Onward to ") + WardenTable.FullName(_target) + ".";
                if (WardenTable.ForgedCount() == 0) return "No warden has been forged yet. Nothing to return to.";
                return "No warden's arena is present in this build. Nothing to return to.";
            }
        }

        public override string PromptLine => CanInteract
            ? (_isRetry ? "Return — " + WardenTable.Get(_target).DisplayName : "Enter — " + WardenTable.Get(_target).DisplayName)
            : "";

        public override bool CanInteract => _target != WardenId.None && Context != null && Context.HasFlow;

        public void Configure(GameObject light)
        {
            readyLight = light;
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
            int cleared = _progression != null ? _progression.ClearedMask : 0;
            WardenId last = _progression != null ? _progression.LastAttempted : WardenId.None;
            int enterable = HubScenes.EnterableMask(cleared);
            _target = HubProgression.NextAvailable(cleared, last, enterable);
            _isRetry = _target != WardenId.None && _target == last;
            bool ready = _target != WardenId.None;
            if (readyLight != null && readyLight.activeSelf != ready) readyLight.SetActive(ready);
            Raise();
        }

        public override void Interact()
        {
            if (_target == WardenId.None)
            {
                Debug.LogWarning(Tag + " return plinth refused: no warden arena is present in this build");
                return;
            }
            string path = HubScenes.ArenaPath(_target);
            if (!HubScenes.IsLoadable(path))
            {
                Debug.LogWarning(Tag + " return plinth refused: " + path + " is not loadable");
                Refresh();
                return;
            }
            if (_progression != null) _progression.SetLastAttempted(_target);
            Debug.Log(Tag + " return plinth -> " + WardenTable.SceneIdOf(_target));
            Context.Flow.EnterArena(path);
        }
    }
}
