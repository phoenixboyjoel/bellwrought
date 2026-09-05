// Bellwrought.Diagnostics — F8 Combat Frame Lab (spec §26.3): tick step, 1×/0.5×/0.25×/pause through ICombatClockControl,
// hurtbox/hitbox gizmos + sweep marker + root trajectories + tracking arc on the gameplay camera (via Capture's overlay),
// stamina/Toll event list, branch-selection and visible-contact markers, forced boss attacks through IBossEncounter,
// JSON + frame-strip export, and a baseline comparison against Captures/Baseline/<scenario>.analysis.json. DEV only.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Bellwrought.Capture;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class FrameLab : MonoBehaviour
    {
        [SerializeField] private DiagnosticsHub hub;
        [SerializeField] private ScenarioRunner runner;
        [SerializeField] private CaptureHitShapeOverlay overlay;
        [SerializeField] private FrameDumper frameDumper;
        [SerializeField] private bool visible;

        private float _rate = 1f;
        private int _attackIndex;
        private string _status = "";
        private string _baselineReport = "";
        private bool _overlayOnGameplay;
        private Vector2 _scroll;

        public bool Visible => visible;
        public float Rate => _rate;

        public void Toggle()
        {
            visible = !visible;
            SetOverlay(visible);
        }

        private void SetOverlay(bool on)
        {
            if (overlay == null || hub == null || hub.Context == null) return;
            Camera cam = hub.Context.GameplayCamera;
            if (cam == null) return;
            if (on && !_overlayOnGameplay) { overlay.Attach(hub.Ledger); overlay.AddCamera(cam); _overlayOnGameplay = true; }
            else if (!on && _overlayOnGameplay) { overlay.RemoveCamera(cam); _overlayOnGameplay = false; }
        }

        private void OnEnable()
        {
            if (hub != null) hub.Tick += OnTick;
        }

        private void OnDisable()
        {
            if (hub != null) hub.Tick -= OnTick;
            SetOverlay(false);
        }

        private void OnTick(long tick)
        {
            if (overlay != null && _overlayOnGameplay) overlay.SampleTick(tick);
        }

        private void OnGUI()
        {
            if (!visible || hub == null || !hub.IsReady) return;
            PresentationContext ctx = hub.Context;
            ICombatClockControl control = ctx.Driver.ClockControl;
            ICombatClock clock = ctx.Clock;
            GUILayout.BeginArea(new Rect(8, Screen.height - 380, 560, 372), GUI.skin.box);
            GUILayout.Label("F8 FRAME LAB   tick " + clock.Tick + "  rate " + clock.Rate.ToString("0.00", CultureInfo.InvariantCulture) + (clock.IsHitStopped ? "  hit-stop " + clock.HitStopTicksRemaining + "t" : ""));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1x")) SetRate(control, 1f);
            if (GUILayout.Button("0.5x")) SetRate(control, 0.5f);
            if (GUILayout.Button("0.25x")) SetRate(control, 0.25f);
            if (GUILayout.Button(_rate == 0f ? "▶ resume" : "❚❚ pause")) SetRate(control, _rate == 0f ? 1f : 0f);
            if (GUILayout.Button("step 1")) { SetRate(control, 0f); control.Step(1); }
            if (GUILayout.Button("step 6")) { SetRate(control, 0f); control.Step(6); }
            GUILayout.EndHorizontal();
            if (overlay != null)
            {
                GUILayout.BeginHorizontal();
                overlay.ShowShapes = GUILayout.Toggle(overlay.ShowShapes, "hurt/hit shapes");
                overlay.ShowPaths = GUILayout.Toggle(overlay.ShowPaths, "root trajectories");
                overlay.ShowTracking = GUILayout.Toggle(overlay.ShowTracking, "tracking arc");
                GUILayout.EndHorizontal();
            }
            EventLedger l = hub.Ledger;
            GUILayout.Label("markers  branch selected @t" + hub.LastBranchSelectedTick + "  tell @t" + hub.LastTellTick + "  contact @t" + hub.LastContactTick + "  outcome @t" + hub.LastOutcomeTick
                + (hub.LastContactTick >= 0 && hub.LastOutcomeTick >= hub.LastContactTick ? "  (contact->outcome " + (hub.LastOutcomeTick - hub.LastContactTick) + "t)" : "")
                + "  active hitboxes " + l.ActiveHitboxes.Count);
            ICombatant target = ctx.Target;
            IPlayerObservable obs = ctx.PlayerObservable;
            if (target != null && obs != null)
            {
                Vector3 to = obs.SimPosition - target.SimPosition;
                float toDeg = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                GUILayout.Label("tracking  boss facing " + target.FacingYawDegrees.ToString("0.0", CultureInfo.InvariantCulture) + "°  to player " + toDeg.ToString("0.0", CultureInfo.InvariantCulture) + "°  error " + Mathf.DeltaAngle(target.FacingYawDegrees, toDeg).ToString("0.0", CultureInfo.InvariantCulture) + "°");
            }
            IBossEncounter enc = ctx.Encounter;
            GUILayout.BeginHorizontal();
            if (enc != null && enc.AttackIds != null && enc.AttackIds.Count > 0)
            {
                if (GUILayout.Button("<", GUILayout.Width(24))) _attackIndex = (_attackIndex + enc.AttackIds.Count - 1) % enc.AttackIds.Count;
                GUILayout.Label(enc.AttackIds[_attackIndex], GUILayout.Width(220));
                if (GUILayout.Button(">", GUILayout.Width(24))) _attackIndex = (_attackIndex + 1) % enc.AttackIds.Count;
                if (GUILayout.Button("force attack")) { enc.ForceAttack(enc.AttackIds[_attackIndex]); _status = "forced " + enc.AttackIds[_attackIndex]; }
                if (GUILayout.Button("freeze AI")) enc.FreezeAi(true);
                if (GUILayout.Button("unfreeze")) enc.FreezeAi(false);
            }
            else GUILayout.Label("forced attacks: no IBossEncounter wired (Practice Effigy has none; bosses arrive with B5/Wave C)");
            GUILayout.EndHorizontal();
            GUILayout.Label("player forced moves: through IInputSourceHost (Contracts request) — not available yet");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("export JSON + strip")) Export(ctx, clock.Tick);
            if (GUILayout.Button("compare to baseline")) CompareBaseline();
            GUILayout.EndHorizontal();
            if (_status.Length > 0) GUILayout.Label(_status);
            if (_baselineReport.Length > 0) GUILayout.Label(_baselineReport);
            GUILayout.Label("stamina / Toll events");
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(90));
            IReadOnlyList<string> res = hub.ResourceEvents;
            for (int i = res.Count - 1; i >= 0; i--) GUILayout.Label(res[i]);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void SetRate(ICombatClockControl control, float rate)
        {
            _rate = rate;
            control.SetRate(rate);
        }

        private void Export(PresentationContext ctx, long tick)
        {
            string dir = Path.Combine(Application.persistentDataPath, "framelab");
            Directory.CreateDirectory(dir);
            string stem = "framelab_t" + tick.ToString("00000000", CultureInfo.InvariantCulture);
            EventLedger l = hub.Ledger;
            JsonWriter w = new JsonWriter(8192);
            w.BeginObject();
            w.Property("schema", "bellwrought.framelab-snapshot/1");
            w.Property("tick", tick);
            w.Property("rate", ctx.Clock.Rate);
            w.Property("hitStopTicks", ctx.Clock.HitStopTicksRemaining);
            w.BeginObject("player");
            w.Property("state", l.PlayerState.ToString());
            w.Property("stateTick", l.PlayerStateTick);
            w.Property("health", l.PlayerHealth); w.Property("stamina", l.PlayerStamina); w.Property("toll", l.PlayerToll);
            if (ctx.Player != null) { w.Vector("pos", ctx.Player.SimPosition); w.Property("facingDeg", ctx.Player.FacingYawDegrees); }
            w.EndObject();
            w.BeginObject("boss");
            w.Property("state", l.BossState.ToString()); w.Property("phase", l.BossPhase); w.Property("attackIdHash", l.BossAttackIdHash);
            w.Property("branchSelectedTick", l.BossBranchSelectedTick); w.Property("tellStartTick", l.BossTellStartTick);
            if (ctx.Target != null) { w.Vector("rootPos", ctx.Target.SimPosition); w.Property("facingDeg", ctx.Target.FacingYawDegrees); }
            w.EndObject();
            w.BeginArray("activeHitboxes");
            for (int i = 0; i < l.ActiveHitboxes.Count; i++)
            {
                EventLedger.ActiveHitbox hb = l.ActiveHitboxes[i];
                w.BeginObject(); w.Property("owner", l.NameOf(hb.Owner)); w.Property("attackInstanceId", hb.Instance.Value); w.Vector("a", hb.Shape.A); w.Vector("b", hb.Shape.B); w.Property("radius", hb.Shape.Radius); w.EndObject();
            }
            w.EndArray();
            WriteHurtboxes(w, "playerHurtboxes", ctx.Player, tick);
            WriteHurtboxes(w, "targetHurtboxes", ctx.Target, tick);
            w.BeginObject("markers");
            w.Property("lastContactTick", hub.LastContactTick); w.Property("lastOutcomeTick", hub.LastOutcomeTick);
            w.Property("lastBranchSelectedTick", hub.LastBranchSelectedTick); w.Property("lastTellTick", hub.LastTellTick);
            w.EndObject();
            w.BeginArray("resourceEvents");
            for (int i = 0; i < hub.ResourceEvents.Count; i++) w.Value(hub.ResourceEvents[i]);
            w.EndArray();
            w.BeginArray("audit");
            for (int i = 0; i < hub.Audit.Count; i++) w.Value(hub.Audit[i]);
            w.EndArray();
            w.EndObject();
            string jsonPath = Path.Combine(dir, stem + ".json");
            w.WriteTo(jsonPath);
            int pngs = 0;
            if (frameDumper != null && runner != null) pngs = frameDumper.CaptureSingleTo(dir, stem, runner.Cameras, ScenarioCatalog.AllCameras);
            _status = "exported " + jsonPath + (pngs > 0 ? " + " + pngs + " frame(s)" : " (no frames: dumper/runner not wired)");
        }

        private static void WriteHurtboxes(JsonWriter w, string name, ICombatant c, long tick)
        {
            w.BeginArray(name);
            if (c != null)
            {
                for (int i = 0; i < c.HurtboxCount; i++)
                {
                    Capsule cap; HurtZone zone; SurfaceFamily surface;
                    c.GetHurtbox(i, tick, 0f, out cap, out zone, out surface);
                    if (cap.Radius <= 0f) continue;
                    w.BeginObject(); w.Property("zone", zone.ToString()); w.Property("surface", surface.ToString()); w.Vector("a", cap.A); w.Vector("b", cap.B); w.Property("radius", cap.Radius); w.EndObject();
                }
            }
            w.EndArray();
        }

        /// <summary>Compares the last runner analysis with Captures/Baseline/&lt;scenario&gt;.analysis.json (summary flags, hits) — text diff only.</summary>
        private void CompareBaseline()
        {
            if (runner == null || runner.Analysis == null || runner.Definition == null) { _baselineReport = "baseline: run a scenario first (F2)"; return; }
            string path = Path.Combine(Path.Combine(Path.Combine(Application.dataPath, ".."), "Captures"), Path.Combine("Baseline", runner.Definition.name + ".analysis.json"));
            if (!File.Exists(path)) { _baselineReport = "baseline: none accepted yet at " + path; return; }
            string baseline = File.ReadAllText(path);
            int baseHits = ExtractInt(baseline, "\"hits\":");
            bool basePass = baseline.Contains("\"contactPass\":true");
            _baselineReport = "baseline hits " + baseHits + " pass " + basePass + "  |  current hits " + runner.Analysis.Hits + " pass " + runner.Analysis.ContactPass + " flags " + runner.Analysis.TotalFlags
                + (baseHits == runner.Analysis.Hits && basePass == runner.Analysis.ContactPass ? "  => MATCH" : "  => DIFFERS");
        }

        private static int ExtractInt(string json, string key)
        {
            int i = json.IndexOf(key, System.StringComparison.Ordinal);
            if (i < 0) return -1;
            i += key.Length;
            int end = i;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-')) end++;
            int v;
            return int.TryParse(json.Substring(i, end - i), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : -1;
        }

        public void Bind(DiagnosticsHub h, ScenarioRunner r, CaptureHitShapeOverlay shapes, FrameDumper dumper)
        {
            hub = h;
            runner = r;
            overlay = shapes;
            frameDumper = dumper;
        }
    }
}
