// Bellwrought.Diagnostics — F1 overlay: tick / rate / hit-stop, player state and ticks-in-state, resources, guard pressure,
// buffers (from ActionAccepted press ticks; the buffer contents themselves need an InputBuffer snapshot seam — requested),
// event counters, pools/voices, and the boss audit-log tail. IMGUI so it needs no fonts or canvas.
using System.Globalization;
using System.Text;
using Bellwrought.Capture;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class DiagnosticsOverlay : MonoBehaviour
    {
        [SerializeField] private DiagnosticsHub hub;
        [SerializeField] private VfxPoolService vfxPools;
        [SerializeField] private AudioRouter audioRouter;
        [SerializeField] private bool visible;

        private readonly StringBuilder _sb = new StringBuilder(2048);
        private readonly System.Collections.Generic.List<string> _accepted = new System.Collections.Generic.List<string>(8);
        private GUIStyle _style;
        private Texture2D _bg;

        public bool Visible => visible;

        public void Toggle()
        {
            visible = !visible;
        }

        private void OnEnable()
        {
            if (hub != null) hub.Tick += OnTick;
        }

        private void OnDisable()
        {
            if (hub != null) hub.Tick -= OnTick;
        }

        private void OnTick(long tick)
        {
            EventLedger l = hub.Ledger;
            for (int i = 0; i < l.Accepted.Count; i++)
            {
                if (_accepted.Count >= 8) _accepted.RemoveAt(0);
                _accepted.Add("t" + tick + " " + l.Accepted[i].Action + " press@" + l.Accepted[i].PressTick + " lag " + (tick - l.Accepted[i].PressTick) + " stamina " + l.Accepted[i].StaminaCommitted.ToString("0", CultureInfo.InvariantCulture));
            }
        }

        private void OnGUI()
        {
            if (!visible || hub == null || !hub.IsReady) return;
            EnsureStyle();
            PresentationContext ctx = hub.Context;
            ICombatClock clock = ctx.Clock;
            EventLedger l = hub.Ledger;
            _sb.Length = 0;
            _sb.Append("F1 DIAGNOSTICS  tick ").Append(clock.Tick).Append("  rate ").Append(clock.Rate.ToString("0.00", CultureInfo.InvariantCulture))
               .Append(clock.IsPaused ? "  PAUSED" : "").Append(clock.IsHitStopped ? "  HIT-STOP " + clock.HitStopTicksRemaining + "t" : "")
               .Append("  mode ").Append(clock.Mode).Append("  steps/frame ").Append(ctx.Driver.LastFrameSteps).Append("  alpha ").Append(ctx.Driver.InterpolationAlpha.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
            _sb.Append("player  ").Append(l.PlayerState).Append(" (+").Append(clock.Tick - l.PlayerStateTick).Append("t)  atk ").Append(l.PlayerAttackIdHash.ToString("x8"))
               .Append("  hp ").Append(l.PlayerHealth.ToString("0.0", CultureInfo.InvariantCulture)).Append("  stamina ").Append(l.PlayerStamina.ToString("0.0", CultureInfo.InvariantCulture))
               .Append("  toll ").Append(l.PlayerToll.ToString("0.0", CultureInfo.InvariantCulture)).Append(l.PlayerGuardBroken ? "  GUARD-BROKEN" : "").Append('\n');
            IPlayerObservable obs = ctx.PlayerObservable;
            if (obs != null)
            {
                _sb.Append("        pos ").Append(V(obs.SimPosition)).Append("  vel ").Append(obs.Velocity.magnitude.ToString("0.00", CultureInfo.InvariantCulture)).Append(" m/s  committed ").Append(obs.State)
                   .Append(obs.IsInIFrames ? "  I-FRAMES" : "").Append(obs.GuardActive ? "  GUARD" : "").Append("  guardStreak4s ").Append(obs.GuardStreak4s).Append('\n');
            }
            _sb.Append("guard pressure  last ").Append(hub.LastGuardPressure.ToString("0.0", CultureInfo.InvariantCulture)).Append(" stamina").Append(hub.LastGuardPressureTick >= 0 ? " @t" + hub.LastGuardPressureTick : "")
               .Append("   contact@").Append(hub.LastContactTick).Append(" outcome@").Append(hub.LastOutcomeTick).Append('\n');
            _sb.Append("boss    ").Append(l.BossState).Append("  phase ").Append(l.BossPhase).Append("  atk ").Append(l.BossAttackIdHash.ToString("x8")).Append("  branch@").Append(l.BossBranchSelectedTick).Append("  tell@").Append(l.BossTellStartTick)
               .Append("  hp ").Append(l.BossHealth.ToString("0.0", CultureInfo.InvariantCulture)).Append("  break ").Append(l.BossBreak.ToString("0.0", CultureInfo.InvariantCulture)).Append("  projectiles ").Append(l.LiveProjectiles).Append('/').Append(l.PeakProjectiles).Append('\n');
            _sb.Append("hitboxes ").Append(l.ActiveHitboxes.Count).Append("  events ").Append(l.TotalEvents).Append("  handlers ").Append(ctx.Driver.Bus.TotalHandlerCount).Append("  faults ").Append(ctx.Driver.Bus.HandlerFaults).Append("  dropped catch-ups ").Append(ctx.Driver.DroppedCatchUps);
            if (vfxPools != null) _sb.Append("  vfx live ").Append(vfxPools.TotalLive).Append(" fail ").Append(vfxPools.SpawnFailures);
            if (audioRouter != null) _sb.Append("  voices ").Append(audioRouter.PlayingVoicesTotal()).Append('/').Append(audioRouter.TotalVoices).Append(" snap ").Append(audioRouter.Snapshot).Append(" unknown ").Append(audioRouter.UnknownCues);
            _sb.Append('\n');
            _sb.Append("buffers (accepted; InputBuffer snapshot seam requested)\n");
            for (int i = _accepted.Count - 1; i >= 0; i--) _sb.Append("  ").Append(_accepted[i]).Append('\n');
            _sb.Append("resources\n");
            for (int i = hub.ResourceEvents.Count - 1; i >= 0 && i >= hub.ResourceEvents.Count - 6; i--) _sb.Append("  ").Append(hub.ResourceEvents[i]).Append('\n');
            _sb.Append("boss audit tail\n");
            for (int i = hub.Audit.Count - 1; i >= 0 && i >= hub.Audit.Count - 10; i--) _sb.Append("  ").Append(hub.Audit[i]).Append('\n');
            string text = _sb.ToString();
            Vector2 size = _style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(8, 8, size.x + 16, size.y + 12), GUIContent.none, _style);
            GUI.Label(new Rect(16, 12, size.x + 8, size.y + 8), text, _style);
        }

        private static string V(Vector3 v)
        {
            return "(" + v.x.ToString("0.00", CultureInfo.InvariantCulture) + ", " + v.z.ToString("0.00", CultureInfo.InvariantCulture) + ")";
        }

        private void EnsureStyle()
        {
            if (_style != null) return;
            _bg = new Texture2D(1, 1);
            _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
            _bg.Apply();
            _style = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperLeft, richText = false, wordWrap = false };
            _style.normal.textColor = new Color(0.92f, 0.90f, 0.82f, 1f);
            _style.normal.background = _bg;
            _style.padding = new RectOffset(4, 4, 2, 2);
        }

        public void Bind(DiagnosticsHub h, VfxPoolService pools, AudioRouter router)
        {
            hub = h;
            vfxPools = pools;
            audioRouter = router;
        }
    }
}
