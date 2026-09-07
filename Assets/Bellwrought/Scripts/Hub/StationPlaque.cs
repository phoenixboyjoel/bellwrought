// Bellwrought.Hub — the inscription on a station: name (Alegreya SC, D-015 display face), current state (Inter, body
// face) and, while the player stands in range, the prompt line. World-space TextMeshPro on the prop itself, not HUD:
// Scripts/UI belongs to another agent and the hub must be readable without one. §14.1 asks for "short inscriptions"
// rather than a dialogue system, which is exactly this.
// Text is rebuilt only when the station raises Changed or focus flips, plus a slow poll while focused (the effigy's
// swing counters move); it never rebuilds per frame.
using TMPro;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class StationPlaque : MonoBehaviour
    {
        /// <summary>Seconds between refreshes while the player stands at this station (the live counters move).</summary>
        public const float FocusedPollSeconds = 0.25f;

        [SerializeField] private HubStation station;
        [SerializeField] private TextMeshPro titleText;
        [SerializeField] private TextMeshPro statusText;
        [SerializeField] private TextMeshPro promptText;
        [SerializeField, Tooltip("Enabled while the player is in range (the focus glow).")]
        private GameObject focusObject;

        private bool _focused;
        private float _nextPoll;
        private bool _subscribed;

        public HubStation Station => station;
        public bool IsFocused => _focused;

        public void Configure(HubStation owner, TextMeshPro title, TextMeshPro status, TextMeshPro prompt, GameObject focus)
        {
            station = owner;
            titleText = title;
            statusText = status;
            promptText = prompt;
            focusObject = focus;
        }

        private void OnEnable()
        {
            if (station != null && !_subscribed) { station.Changed += Redraw; _subscribed = true; }
            Redraw();
        }

        private void OnDisable()
        {
            if (station != null && _subscribed) { station.Changed -= Redraw; _subscribed = false; }
        }

        private void Update()
        {
            // Presentation only: a wall-clock poll here is not gameplay time (SHARED_CONTRACTS §2 forbids Time.* for
            // combat, camera impulse, hit-stop and UI *timers*, not for a text refresh cadence).
            if (!_focused) return;
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + FocusedPollSeconds;
            Redraw();
        }

        public void SetFocused(bool focused)
        {
            if (_focused == focused) return;
            _focused = focused;
            if (focusObject != null && focusObject.activeSelf != focused) focusObject.SetActive(focused);
            _nextPoll = 0f;
            Redraw();
        }

        public void Redraw()
        {
            if (station == null) return;
            Set(titleText, station.Title);
            Set(statusText, station.StatusLine);
            if (promptText != null)
            {
                string prompt = _focused ? station.PromptLine : "";
                bool show = prompt.Length > 0;
                if (promptText.gameObject.activeSelf != show) promptText.gameObject.SetActive(show);
                Set(promptText, prompt);
            }
        }

        /// <summary>
        /// ForceMeshUpdate, not just `.text`: TMP normally rebuilds its mesh in its own late update, which never runs in
        /// edit mode. Without this the inscriptions are blank in any editor render (the preview capture found exactly
        /// that), and a scene opened in the editor looks like a cloister of unlabelled slabs. Redraw runs on change and
        /// at 4 Hz on the one focused plaque, so the immediate rebuild is not a per-frame cost.
        /// </summary>
        private static void Set(TextMeshPro text, string value)
        {
            if (text == null || text.text == value) return;
            text.text = value;
            text.ForceMeshUpdate();
        }
    }
}
