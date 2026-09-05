// Bellwrought.Capture — writes the "bellwrought.contact-analysis/1" document Tools/analyze/contact_analyzer.py validates
// (A6 §2.3 schema; header keys/types, monotonic ticks, hitStop/visibleContact/flags shapes, summary.contactPass).
// hitEvents are recorded at the OUTCOME tick (HitLanded/Guarded/PerfectGuarded = the resolver's decision) and
// visibleContact at the HitContact tick with method "simContact"; the analyzer's |T_hit − T_vis| ≤ 1 rule therefore
// measures the contact-to-outcome deferral (BALANCE graceTicks) until the render-socket probe replaces "simContact".
using System.Collections.Generic;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class AnalysisWriter
    {
        public const string Schema = "bellwrought.contact-analysis/1";
        public static readonly string[] KnownFlags =
        {
            "CONTACT_LATE", "CONTACT_EARLY", "AUDIO_DRIFT", "VFX_DRIFT", "HITSTOP_DRIFT", "DOUBLE_HIT", "GHOST_HIT", "MISS_THROUGH", "BRANCH_SWITCH", "TRACK_ACTIVE",
        };
        private static readonly string[] PlayerStateNames = System.Enum.GetNames(typeof(PlayerState));
        private static readonly string[] BossStateNames = System.Enum.GetNames(typeof(BossState));
        private static readonly string[] SurfaceNames = { "flesh", "iron", "brass", "glass", "root", "bone", "wax", "stone", "cloth", "mud" };
        private static readonly string[] ZoneNames = { "body", "head", "shoulder", "leg", "crown", "weakpoint", "weapon", "armor" };

        private sealed class HitRecord
        {
            public long OutcomeTick;
            public long ContactTick = -1;
            public AttackInstanceId Instance;
            public CombatantId Target;
        }

        private readonly JsonWriter _frames = new JsonWriter(64 * 1024);
        private readonly Dictionary<long, long> _contactTick = new Dictionary<long, long>(64);
        private readonly List<HitRecord> _hits = new List<HitRecord>(64);
        private readonly Dictionary<string, int> _flags = new Dictionary<string, int>(16);
        private readonly List<long> _contactTicksSeen = new List<long>(64);
        private readonly List<string> _frameFlags = new List<string>(4);
        private readonly CueStamp[] _stampBuffer = new CueStamp[64];

        private readonly string _buildHash, _profile, _unity, _scenario, _quality, _inputDevice, _startedUtc;
        private readonly uint _seed;
        private readonly int _width, _height;
        private readonly string[] _cameras;
        private int _frameCount;
        private long _lastTick = -1;
        private bool _finalized;
        private int _playerBlockEvery = 10;

        public int FrameCount => _frameCount;
        public int Hits => _hits.Count;
        public bool ContactPass { get; private set; } = true;
        public int TotalFlags { get; private set; }
        public double MeanContactToOutcomeTicks { get; private set; }
        public int MaxContactToOutcomeTicks { get; private set; }
        public int HitsWithContact { get; private set; }
        public bool AudioProbeActive { get; private set; }
        public bool VfxProbeActive { get; private set; }

        public AnalysisWriter(string buildHash, string buildProfile, string unity, string scenario, uint seed, int width, int height, string[] cameras, string quality, string inputDevice, string startedUtc)
        {
            _buildHash = buildHash ?? "unknown";
            _profile = buildProfile ?? "Unknown";
            _unity = unity ?? "";
            _scenario = scenario ?? "";
            _seed = seed;
            _width = width;
            _height = height;
            _cameras = cameras ?? new string[0];
            _quality = quality ?? "High";
            _inputDevice = inputDevice ?? "script";
            _startedUtc = startedUtc ?? "";
            for (int i = 0; i < KnownFlags.Length; i++) _flags[KnownFlags[i]] = 0;
        }

        public int FlagCount(string flag)
        {
            int n;
            return _flags.TryGetValue(flag, out n) ? n : 0;
        }

        private void AddFlag(string flag)
        {
            int n;
            _flags.TryGetValue(flag, out n);
            _flags[flag] = n + 1;
        }

        /// <summary>Appends one frame for <paramref name="tick"/> from the ledger's per-tick lists (call before ledger.EndTick).</summary>
        public void AppendFrame(EventLedger ledger, long tick, ICombatClock clock, ICombatant player, IPlayerObservable observable, ICombatant target,
            ScenarioInvariant[] invariants, PresentationCueLog audioLog, PresentationCueLog vfxLog)
        {
            if (_finalized) return;
            if (tick <= _lastTick) tick = _lastTick + 1; // the schema demands strictly increasing ticks; a repeated tick is itself reported by TickMonotonic
            _lastTick = tick;
            _frameFlags.Clear();
            JsonWriter w = _frames;
            w.BeginObject();
            w.Property("tick", tick);
            w.Property("t", tick * Sim.FixedDeltaD);
            w.BeginObject("hitStop");
            bool hitStopActive = clock != null && clock.IsHitStopped;
            w.Property("active", hitStopActive);
            w.Property("ticksRemaining", clock != null ? clock.HitStopTicksRemaining : 0);
            w.EndObject();

            bool eventful = ledger.Contacts.Count > 0 || ledger.Landed.Count > 0 || ledger.Guards.Count > 0 || ledger.Perfects.Count > 0 || ledger.PlayerStates.Count > 0 || ledger.Telegraphs.Count > 0 || ledger.BossStates.Count > 0;
            if (eventful || (_playerBlockEvery > 0 && tick % _playerBlockEvery == 0))
            {
                w.BeginObject("player");
                w.Property("state", PlayerStateNames[(int)ledger.PlayerState < PlayerStateNames.Length ? (int)ledger.PlayerState : 0]);
                w.Property("stateTick", tick - ledger.PlayerStateTick);
                w.Property("attackIdHash", ledger.PlayerAttackIdHash);
                if (player != null) { w.Vector("pos", player.SimPosition); w.Property("facingDeg", player.FacingYawDegrees); }
                w.Property("stamina", ledger.PlayerStamina);
                w.Property("health", ledger.PlayerHealth);
                w.Property("toll", ledger.PlayerToll);
                if (observable != null) { w.Property("iFrames", observable.IsInIFrames); w.Property("guard", observable.GuardActive); }
                w.EndObject();
                w.BeginObject("boss");
                w.Property("state", BossStateNames[(int)ledger.BossState < BossStateNames.Length ? (int)ledger.BossState : 0]);
                w.Property("phase", ledger.BossPhase);
                w.Property("attackIdHash", ledger.BossAttackIdHash);
                w.Property("branchSelectedTick", ledger.BossBranchSelectedTick);
                w.Property("tellStartTick", ledger.BossTellStartTick);
                if (target != null) { w.Vector("rootPos", target.SimPosition); w.Property("facingDeg", target.FacingYawDegrees); }
                w.Property("health", ledger.BossHealth);
                w.Property("break", ledger.BossBreak);
                w.EndObject();
            }

            if (ledger.ActiveHitboxes.Count > 0 && (eventful || ledger.HitboxOn.Count > 0))
            {
                w.BeginArray("activeHitboxes");
                for (int i = 0; i < ledger.ActiveHitboxes.Count; i++)
                {
                    EventLedger.ActiveHitbox hb = ledger.ActiveHitboxes[i];
                    w.BeginObject();
                    w.Property("owner", ledger.NameOf(hb.Owner));
                    w.Property("attackIdHash", hb.AttackIdHash);
                    w.Property("attackInstanceId", hb.Instance.Value);
                    w.Property("shape", "capsule");
                    w.Vector("a", hb.Shape.A);
                    w.Vector("b", hb.Shape.B);
                    w.Property("radius", hb.Shape.Radius);
                    w.Property("activeWindowTick", tick - hb.SinceTick);
                    w.EndObject();
                }
                w.EndArray();
            }

            if (ledger.Contacts.Count > 0 && target != null)
            {
                w.BeginArray("hurtboxes");
                int n = target.HurtboxCount;
                for (int i = 0; i < n; i++)
                {
                    Capsule c; HurtZone zone; SurfaceFamily surface;
                    target.GetHurtbox(i, tick, 0f, out c, out zone, out surface);
                    if (c.Radius <= 0f) continue;
                    w.BeginObject();
                    w.Property("owner", ledger.NameOf(target.Id));
                    w.Property("id", ZoneName(zone));
                    w.Property("shape", "capsule");
                    w.Vector("a", c.A); w.Vector("b", c.B); w.Property("radius", c.Radius);
                    w.Property("material", SurfaceName(surface));
                    w.EndObject();
                }
                w.EndArray();
            }

            // Outcomes → hitEvents at the outcome tick.
            int outcomes = ledger.Landed.Count + ledger.Guards.Count + ledger.Perfects.Count;
            if (outcomes > 0)
            {
                w.BeginArray("hitEvents");
                for (int i = 0; i < ledger.Landed.Count; i++)
                {
                    HitLanded e = ledger.Landed[i];
                    WriteHit(w, ledger, tick, e.Instance, e.Target, e.Point, e.Normal, SurfaceName(e.Surface), ZoneName(e.Zone), e.HealthDamage, e.BreakDamage, false, false);
                }
                for (int i = 0; i < ledger.Guards.Count; i++)
                {
                    Guarded e = ledger.Guards[i];
                    WriteHit(w, ledger, tick, e.Instance, e.Target, e.Point, Vector3.up, "guard", "guard", e.HealthDamage, 0f, true, false);
                }
                for (int i = 0; i < ledger.Perfects.Count; i++)
                {
                    PerfectGuarded e = ledger.Perfects[i];
                    WriteHit(w, ledger, tick, e.Instance, e.Target, e.Point, Vector3.up, "guard", "guard", 0f, e.BreakDealt, true, true);
                }
                w.EndArray();
            }

            if (ledger.Rejected.Count > 0)
            {
                w.BeginArray("rejected");
                for (int i = 0; i < ledger.Rejected.Count; i++)
                {
                    HitRejected r = ledger.Rejected[i];
                    w.BeginObject();
                    w.Property("attackInstanceId", r.Instance.Value);
                    w.Property("target", ledger.NameOf(r.Target));
                    w.Property("reason", r.Reason.ToString());
                    w.EndObject();
                }
                w.EndArray();
            }

            // Contacts → visibleContact (first) + contact ticks for the latency table.
            if (ledger.Contacts.Count > 0)
            {
                HitContact first = ledger.Contacts[0];
                w.BeginObject("visibleContact");
                w.Property("detected", true);
                w.Property("attackInstanceId", first.Instance.Value);
                w.Property("target", ledger.NameOf(first.Target));
                w.Property("method", "simContact");
                w.Vector("point", first.Point);
                w.Property("surface", SurfaceName(first.Surface));
                w.Property("tickFraction", first.TickFraction);
                w.EndObject();
                for (int i = 0; i < ledger.Contacts.Count; i++)
                {
                    HitContact c = ledger.Contacts[i];
                    long key = OneHitPerInstance.Key(c.Instance, c.Target);
                    if (!_contactTick.ContainsKey(key)) _contactTick[key] = tick;
                    _contactTicksSeen.Add(tick);
                }
            }

            WriteCues(w, "audioEvents", audioLog, tick);
            WriteCues(w, "vfxEvents", vfxLog, tick);

            if (ledger.Impulses.Count > 0)
            {
                w.BeginArray("cameraRequests");
                for (int i = 0; i < ledger.Impulses.Count; i++)
                {
                    w.BeginObject();
                    w.Property("category", ledger.Impulses[i].Category);
                    w.Property("trauma", ledger.Impulses[i].Trauma);
                    w.EndObject();
                }
                w.EndArray();
            }
            if (ledger.HitStops.Count > 0)
            {
                w.BeginArray("hitStopRequests");
                for (int i = 0; i < ledger.HitStops.Count; i++) w.Value(ledger.HitStops[i].Seconds);
                w.EndArray();
            }
            if (ledger.Telegraphs.Count > 0)
            {
                w.BeginArray("telegraphs");
                for (int i = 0; i < ledger.Telegraphs.Count; i++)
                {
                    TelegraphStarted t = ledger.Telegraphs[i];
                    w.BeginObject();
                    w.Property("attackIdHash", t.AttackIdHash);
                    w.Property("branchSelectedTick", t.BranchSelectedTick);
                    w.Property("cueId", t.CueId);
                    w.Property("tag", t.Tag.ToString());
                    w.EndObject();
                }
                w.EndArray();
            }
            w.BeginObject("projectiles");
            w.Property("active", ledger.LiveProjectiles);
            w.Property("peakSoFar", ledger.PeakProjectiles);
            w.EndObject();

            w.BeginArray("flags");
            if (invariants != null)
            {
                for (int i = 0; i < invariants.Length; i++)
                {
                    if (!invariants[i].ViolatedThisTick) continue;
                    w.Value(invariants[i].Flag);
                    AddFlag(invariants[i].Flag);
                }
            }
            for (int i = 0; i < _frameFlags.Count; i++) w.Value(_frameFlags[i]); // contact-latency flags stamped by WriteHit on this frame
            w.EndArray();
            w.EndObject();
            _frameCount++;
        }

        private void WriteHit(JsonWriter w, EventLedger ledger, long tick, AttackInstanceId instance, CombatantId target, Vector3 point, Vector3 normal,
            string material, string zone, float health, float brk, bool guarded, bool perfect)
        {
            long key = OneHitPerInstance.Key(instance, target);
            long contactTick;
            bool hasContact = _contactTick.TryGetValue(key, out contactTick);
            HitRecord rec = new HitRecord { OutcomeTick = tick, ContactTick = hasContact ? contactTick : -1, Instance = instance, Target = target };
            _hits.Add(rec);
            w.BeginObject();
            w.Property("attackInstanceId", instance.Value);
            w.Property("target", ledger.NameOf(target) + "/" + zone);
            w.Vector("surfacePoint", point);
            w.Vector("normal", normal);
            w.Property("material", material);
            w.Property("healthDamage", health);
            w.Property("breakDamage", brk);
            w.Property("guarded", guarded);
            w.Property("perfect", perfect);
            if (hasContact)
            {
                w.Property("contactTick", contactTick);
                w.Property("contactToOutcomeTicks", tick - contactTick);
                // |T_hit − T_vis| ≤ 1 tick (A6 §2.4): flag the frame itself so frames / summary / analyzer report the same count.
                if (tick - contactTick > 1) { _frameFlags.Add("CONTACT_LATE"); AddFlag("CONTACT_LATE"); }
            }
            else w.PropertyNull("contactTick");
            w.EndObject();
        }

        private void WriteCues(JsonWriter w, string name, PresentationCueLog log, long tick)
        {
            if (log == null) return;
            int n = log.CopyRange(tick, tick, _stampBuffer);
            if (n == 0) return;
            w.BeginArray(name);
            for (int i = 0; i < n; i++)
            {
                w.BeginObject();
                w.Property("cue", _stampBuffer[i].CueId);
                w.Property("tick", _stampBuffer[i].Tick);
                w.EndObject();
            }
            w.EndArray();
        }

        /// <summary>Computes drift flags and the summary. Call once; AppendFrame is ignored afterwards.</summary>
        public void Finalize(PresentationCueLog audioLog, PresentationCueLog vfxLog)
        {
            if (_finalized) return;
            _finalized = true;
            AudioProbeActive = audioLog != null && audioLog.TotalAdded > 0;
            VfxProbeActive = vfxLog != null && vfxLog.TotalAdded > 0;
            for (int i = 0; i < _contactTicksSeen.Count; i++)
            {
                long t = _contactTicksSeen[i];
                if (AudioProbeActive && audioLog.CopyRange(t - 1, t + 1, _stampBuffer) == 0) AddFlag("AUDIO_DRIFT");
                if (VfxProbeActive && vfxLog.CopyRange(t - 1, t + 1, _stampBuffer) == 0) AddFlag("VFX_DRIFT");
            }
            int withContact = 0;
            long sum = 0;
            int max = 0;
            for (int i = 0; i < _hits.Count; i++)
            {
                if (_hits[i].ContactTick < 0) continue;
                int d = (int)(_hits[i].OutcomeTick - _hits[i].ContactTick);
                withContact++;
                sum += d;
                if (d > max) max = d;
                // CONTACT_LATE is stamped per frame in WriteHit; CONTACT_EARLY (outcome before its contact) cannot occur with
                // the simContact method because the contact tick is only known once HitContact was seen.
            }
            HitsWithContact = withContact;
            MeanContactToOutcomeTicks = withContact > 0 ? (double)sum / withContact : 0.0;
            MaxContactToOutcomeTicks = max;
            int total = 0;
            foreach (KeyValuePair<string, int> kv in _flags) total += kv.Value;
            TotalFlags = total;
            ContactPass = total == 0;
        }

        public string ToJson()
        {
            JsonWriter w = new JsonWriter(_frames.Length + 2048);
            w.BeginObject();
            w.Property("schema", Schema);
            w.BeginObject("header");
            w.Property("buildHash", _buildHash);
            w.Property("buildProfile", _profile);
            w.Property("unity", _unity);
            w.Property("scenario", _scenario);
            w.Property("seed", (long)_seed);
            w.Property("tickHz", Sim.TickHz);
            w.IntArray("resolution", _width, _height);
            w.Property("quality", _quality);
            w.Property("inputDevice", _inputDevice);
            w.StringArray("cameras", _cameras);
            w.Property("startedUtc", _startedUtc);
            w.Property("contactMethod", "simContact");
            w.EndObject();
            w.RawProperty("frames", "[" + _frames.ToString() + "]"); // Name + Raw would emit a second comma ("frames":,[...]) — caught by the offline schema test
            w.BeginObject("summary");
            w.Property("contactPass", ContactPass);
            w.BeginObject("flags");
            for (int i = 0; i < KnownFlags.Length; i++) w.Property(KnownFlags[i], FlagCount(KnownFlags[i]));
            foreach (KeyValuePair<string, int> kv in _flags)
            {
                if (System.Array.IndexOf(KnownFlags, kv.Key) >= 0) continue;
                w.Property(kv.Key, kv.Value);
            }
            w.EndObject();
            w.Property("hits", _hits.Count);
            w.Property("hitsWithContact", HitsWithContact);
            w.Property("meanContactDeltaTicks", MeanContactToOutcomeTicks);
            w.Property("maxAbsContactDeltaTicks", MaxContactToOutcomeTicks);
            w.BeginObject("contactToOutcome");
            w.Property("count", HitsWithContact);
            w.Property("meanTicks", MeanContactToOutcomeTicks);
            w.Property("maxTicks", MaxContactToOutcomeTicks);
            w.EndObject();
            w.Property("frames", _frameCount);
            w.Property("audioProbe", AudioProbeActive);
            w.Property("vfxProbe", VfxProbeActive);
            w.EndObject();
            w.EndObject();
            return w.ToString();
        }

        public void WriteTo(string path)
        {
            JsonWriter.WriteText(path, ToJson());
        }

        private static string SurfaceName(SurfaceFamily s)
        {
            int i = (int)s;
            return i >= 0 && i < SurfaceNames.Length ? SurfaceNames[i] : "unknown";
        }

        private static string ZoneName(HurtZone z)
        {
            int i = (int)z;
            return i >= 0 && i < ZoneNames.Length ? ZoneNames[i] : "unknown";
        }
    }
}
