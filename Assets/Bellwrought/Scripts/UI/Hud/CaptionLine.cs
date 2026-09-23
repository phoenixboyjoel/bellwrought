// Bellwrought.Presentation — captions for boss audio cues (spec §23.9 "captions identify offscreen boss sounds"; A6 P33).
// Shows "[<boss> <cue>, <direction>]" when captions are enabled and the cue is offscreen (or all cues when that setting
// is on). Duration is counted in combat ticks so a paused game keeps the caption (UI timers never read Time.*).
using System;
using System.Text;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CaptionLine : MonoBehaviour
    {
        public const int CaptionTicks = 150; // 2.5 s

        [SerializeField] private PresentationContext context;
        [SerializeField] private AccessibilityService accessibility;
        [SerializeField] private HudText text;

        private IDisposable _sub;
        private long _hideAtTick = -1;
        private bool _visible;
        private readonly StringBuilder _sb = new StringBuilder(96);
        private string _lastCaption = "";

        public string LastCaption => _lastCaption;
        public bool IsVisible => _visible;

        private void OnEnable()
        {
            ExemptFromHudFade();
            if (context != null && context.Events != null) _sub = context.Events.Subscribe<BossAudioCue>(OnCue);
            if (text != null) text.SetVisible(false);
            _visible = false;
        }

        /// <summary>
        /// Wave H: HudView now fades the whole HUD canvas to its authored dim when the game goes quiet, and the caption
        /// line lives on that canvas. A caption is an ACCESSIBILITY surface — the substitute for a sound the player
        /// cannot hear — and an offscreen boss cue can arrive during exactly the quiet the fade is for. One CanvasGroup
        /// with ignoreParentGroups keeps it at full strength whatever the HUD around it is doing.
        /// </summary>
        private void ExemptFromHudFade()
        {
            if (text == null || !Application.isPlaying) return;
            Transform t = text.transform;
            CanvasGroup group = t.GetComponent<CanvasGroup>();
            if (group == null) group = t.gameObject.AddComponent<CanvasGroup>();
            group.ignoreParentGroups = true;
            group.alpha = 1f;
        }

        private void OnDisable()
        {
            if (_sub != null) { _sub.Dispose(); _sub = null; }
        }

        private void Update()
        {
            if (!_visible) return;
            ICombatClock clock = context != null ? context.Clock : null;
            if (clock != null && clock.Tick >= _hideAtTick)
            {
                _visible = false;
                if (text != null) text.SetVisible(false);
            }
        }

        private void OnCue(BossAudioCue e)
        {
            AccessibilitySettings s = accessibility != null ? accessibility.Current : null;
            bool enabled = s != null ? s.captionsEnabled : false;
            bool all = s != null && s.captionAllBossCues;
            if (!enabled || (!e.IsOffscreen && !all)) return;
            if (string.IsNullOrEmpty(e.CaptionKey) && string.IsNullOrEmpty(e.CueId)) return;

            _sb.Length = 0;
            _sb.Append('[');
            string boss = context != null && e.Boss == context.TargetId ? context.TargetDisplayName : "Boss";
            _sb.Append(boss).Append(' ');
            _sb.Append(string.IsNullOrEmpty(e.CaptionKey) ? e.CueId : e.CaptionKey);
            string dir = Direction(e.WorldPos);
            if (dir != null) _sb.Append(", ").Append(dir);
            _sb.Append(']');
            _lastCaption = _sb.ToString(); // one allocation per caption; cues are sparse and never per-tick

            if (text != null)
            {
                if (s != null) text.SetFontSize(AccessibilitySettings.CaptionSizePx(s.captionSize) * s.uiScale);
                text.SetText(_lastCaption);
                text.SetVisible(true);
            }
            _visible = true;
            ICombatClock clock = context != null ? context.Clock : null;
            _hideAtTick = (clock != null ? clock.Tick : 0) + CaptionTicks;
        }

        private string Direction(Vector3 world)
        {
            Camera cam = context != null ? context.GameplayCamera : null;
            if (cam == null) return null;
            Vector3 vp = cam.WorldToViewportPoint(world);
            if (vp.z < 0f) return "behind";
            if (vp.x < 0f) return "left";
            if (vp.x > 1f) return "right";
            if (vp.y > 1f) return "above";
            if (vp.y < 0f) return "below";
            return null;
        }

        /// <summary>Scene wiring: resubscribes when the context changes while enabled.</summary>
        public void SetContext(PresentationContext ctx)
        {
            if (_sub != null) { _sub.Dispose(); _sub = null; }
            context = ctx;
            ExemptFromHudFade();
            if (Application.isPlaying && isActiveAndEnabled && context != null && context.Events != null) _sub = context.Events.Subscribe<BossAudioCue>(OnCue);
        }

        public void Bind(PresentationContext ctx, AccessibilityService service, HudText line)
        {
            context = ctx;
            accessibility = service;
            text = line;
        }
    }
}
