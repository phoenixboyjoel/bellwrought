// Bellwrought.Capture — writes the "bellwrought.contact-analysis/1" document Tools/analyze/contact_analyzer.py validates
// (A6 §2.3 schema; header keys/types, monotonic ticks, hitStop/visibleContact/flags shapes, summary.contactPass).
// hitEvents are recorded at the OUTCOME tick (HitLanded/Guarded/PerfectGuarded = the resolver's decision).
//
// visibleContact (fix wave 2, critic defect 3): T_vis is a MEASUREMENT of the rendered frame, not an echo of the
// simulation. The RenderSocketProbe reads the rendered weapon's wpn_base/wpn_mid/wpn_tip(/wpn_hook) world positions and
// tests the swept weapon capsules against the target's hurtboxes; the first overlapping rendered frame is stamped with
// method "renderSocket". Only when the rendered rig carries no sockets at all does the writer fall back to the
// simulation's own HitContact tick, stamped "simContact" — and the analyzer REFUSES to PASS such a run, because
// T_vis == T_hit by construction there (that is how a build with no weapon mesh scored "0 flags, contactPass true").
// activeHitboxes carry the swept pose for the tick (previous → current), never the pose the window opened with.
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class AnalysisWriter
    {
        public const string Schema = "bellwrought.contact-analysis/1";
        /// <summary>The swinging subject a visibleContact block belongs to. One document may carry both.</summary>
        public const string SubjectPlayer = "player";
        public static readonly string[] KnownFlags =
        {
            "CONTACT_LATE", "CONTACT_EARLY", "AUDIO_DRIFT", "VFX_DRIFT", "HITSTOP_DRIFT", "DOUBLE_HIT", "GHOST_HIT", "MISS_THROUGH", "BRANCH_SWITCH", "TRACK_ACTIVE",
            "ZERO_DAMAGE_CONTACT", "EXPECTED_DAMAGE", "NO_RENDER_CONTACT", "WEAPON_NOT_DRAWN",
        };
        private static readonly string[] BandNames = { "blade", "shaft", "head", "haft" };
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

        /// <summary>
        /// One rendered frame's answer to "did the weapon the player can see touch the target?". Built by the runner from
        /// <see cref="RenderSocketProbe"/> so the writer stays a plain class an EditMode test can drive without a scene.
        /// </summary>
        public struct RenderContact
        {
            public readonly bool HasSockets;
            public readonly int SocketCount;
            public readonly bool Detected;
            public readonly AttackInstanceId Instance;
            public readonly int AttackIdHash;
            public readonly Vector3 Point;
            public readonly ContactBand Band;
            public readonly HurtZone Zone;
            public readonly SurfaceFamily Surface;
            public readonly int LinkIndex;
            public readonly int HurtboxIndex;
            public readonly float SubSample;

            // B8: sockets are not a mesh. These say whether the weapon those sockets belong to was actually being DRAWN on
            // the frame; VisibilityMeasured false means UNKNOWN (the probe could not find the rig), never "yes".
            public readonly bool VisibilityMeasured;
            public readonly bool RendererDrawn;
            public readonly int RendererCount;
            public readonly int RenderersEnabled;
            public readonly int RenderersDrawn;
            public readonly bool RendererInGameplayFrustum;

            // ---- Wave H (H6). Everything below is set through an object initializer by the probe that produced the
            // measurement, so the four positional constructors every existing caller uses keep working unchanged.
            /// <summary>Who swung: "player" or the boss's ledger name. One document can carry both.</summary>
            public string Subject { get; set; }
            /// <summary>Whom the sweep was tested against — the PLAYER for a boss subject. Pinning a contact against
            /// the wrong combatant is how a boss hit could never match its own hit event.</summary>
            public CombatantId TargetId { get; set; }
            /// <summary>Every (link x hurtbox) overlap of the frame. Shared buffer, valid only for this call.</summary>
            public ContactSample[] Contacts { get; set; }
            public int ContactCount { get; set; }
            public int ContactsDropped { get; set; }
            /// <summary>Attack-relative tick of this frame, or -1 outside an attack.</summary>
            public int AttackLocalTick { get; set; }
            public int ActiveWindowIndex { get; set; }
            public bool InActiveWindow { get; set; }
            public long ActiveWindowStartTick { get; set; }
            public long ActiveWindowEndTick { get; set; }
            /// <summary>Bit mask over ContactBand of the bands this attack can hurt with (highest BandScale).</summary>
            public int DamagingBandMask { get; set; }
            /// <summary>Per-link human name ("Jaw_AB", "Chain_BC") for a boss subject; null for the player's weapon chain.</summary>
            public string[] LinkNames { get; set; }

            public RenderContact(bool hasSockets, int socketCount, bool detected, AttackInstanceId instance, int attackIdHash, Vector3 point,
                ContactBand band, HurtZone zone, SurfaceFamily surface, int linkIndex, int hurtboxIndex, float subSample)
                : this(hasSockets, socketCount, detected, instance, attackIdHash, point, band, zone, surface, linkIndex, hurtboxIndex, subSample,
                    false, false, 0, 0, 0, false)
            {
            }

            public RenderContact(bool hasSockets, int socketCount, bool detected, AttackInstanceId instance, int attackIdHash, Vector3 point,
                ContactBand band, HurtZone zone, SurfaceFamily surface, int linkIndex, int hurtboxIndex, float subSample,
                bool visibilityMeasured, bool rendererDrawn, int rendererCount, int renderersEnabled, int renderersDrawn, bool rendererInGameplayFrustum)
            {
                HasSockets = hasSockets; SocketCount = socketCount; Detected = detected; Instance = instance; AttackIdHash = attackIdHash;
                Point = point; Band = band; Zone = zone; Surface = surface; LinkIndex = linkIndex; HurtboxIndex = hurtboxIndex; SubSample = subSample;
                VisibilityMeasured = visibilityMeasured; RendererDrawn = rendererDrawn; RendererCount = rendererCount;
                RenderersEnabled = renderersEnabled; RenderersDrawn = renderersDrawn; RendererInGameplayFrustum = rendererInGameplayFrustum;
                Subject = SubjectPlayer;
                TargetId = CombatantId.None;
                Contacts = null;
                ContactCount = 0;
                ContactsDropped = 0;
                AttackLocalTick = -1;
                ActiveWindowIndex = -1;
                InActiveWindow = false;
                ActiveWindowStartTick = -1;
                ActiveWindowEndTick = -1;
                DamagingBandMask = 0;
                LinkNames = null;
            }

            /// <summary>No rendered rig to measure (no probe, or the weapon FBX carries no sockets yet).</summary>
            public static readonly RenderContact None = new RenderContact(false, 0, false, AttackInstanceId.None, 0, Vector3.zero, ContactBand.Blade, HurtZone.Body, SurfaceFamily.Flesh, -1, -1, 0f);
        }

        private readonly JsonWriter _frames = new JsonWriter(64 * 1024);
        private readonly Dictionary<long, long> _contactTick = new Dictionary<long, long>(64);
        private readonly List<HitRecord> _hits = new List<HitRecord>(64);
        private readonly Dictionary<string, int> _flags = new Dictionary<string, int>(16);
        private readonly List<long> _contactTicksSeen = new List<long>(64);
        private readonly List<string> _frameFlags = new List<string>(4);
        private readonly CueStamp[] _stampBuffer = new CueStamp[64];

        private readonly Dictionary<int, string> _attackNames = new Dictionary<int, string>(64);
        private readonly Dictionary<long, long> _renderContactTick = new Dictionary<long, long>(64);
        /// <summary>Per hit key: was the weapon DRAWN on the frame that recorded this instance's render contact? Absent = unknown.</summary>
        private readonly Dictionary<long, bool> _renderContactDrawn = new Dictionary<long, bool>(64);
        /// <summary>Per hit key: was that instance's FIRST render contact inside the credited active window? (Wave H)</summary>
        private readonly Dictionary<long, bool> _renderContactInWindow = new Dictionary<long, bool>(64);
        /// <summary>Hits whose SIM contact tick preceded the outcome by more than the tolerance. Reported, not flagged.</summary>
        private int _simContactLagHits;
        private readonly string _buildHash, _profile, _unity, _scenario, _quality, _inputDevice, _startedUtc;
        private string _weapon = "";
        private long _renderSocketFrames;
        private long _renderContactFrames;
        private long _visibilityFrames;
        private long _undrawnFrames;
        private string _visibilityCamera = "";
        private bool _closeFlagsApplied;
        private int _maxSocketCount;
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
        /// <summary>Rendered frames on which the weapon sockets resolved on the rendered rig.</summary>
        public long RenderSocketFrames => _renderSocketFrames;
        /// <summary>Rendered frames on which the rendered weapon actually overlapped a hurtbox.</summary>
        public long RenderContactFrames => _renderContactFrames;
        /// <summary>Highest socket count the probe ever resolved (3 for a blade/maul, 4 for the glaive).</summary>
        public int MaxSocketCount => _maxSocketCount;
        /// <summary>Rendered frames on which the probe could evaluate whether the weapon was being DRAWN (B8).</summary>
        public long VisibilityFrames => _visibilityFrames;
        /// <summary>Of those, the frames on which no weapon renderer was drawn at all.</summary>
        public long UndrawnFrames => _undrawnFrames;
        /// <summary>True once any frame answered the drawn question. False = the run never measured it and cannot PASS.</summary>
        public bool VisibilityMeasured => _visibilityFrames > 0;
        /// <summary>
        /// Hits whose SIMULATION contact tick preceded the outcome by more than a tick. Reported, never flagged: it is
        /// the resolver's internal contact-to-outcome lag, not a visible-contact measurement (Wave H, H6).
        /// </summary>
        public int SimContactLagHits => _simContactLagHits;
        /// <summary>
        /// "renderSocket" once any frame measured the rendered rig, else "simContact". The analyzer refuses to PASS a
        /// simContact run: there T_vis is the simulation's own contact tick and the |T_hit − T_vis| rule proves nothing.
        /// </summary>
        public string ContactMethod => _renderSocketFrames > 0 ? MethodRenderSocket : MethodSimContact;
        public const string MethodRenderSocket = "renderSocket";
        public const string MethodSimContact = "simContact";

        /// <summary>Weapon the scenario equipped (written into the header so the analyzer can look the kit up in the catalog).</summary>
        public void SetWeapon(string weaponId)
        {
            _weapon = weaponId ?? "";
        }

        /// <summary>Names the camera the probe's per-camera frustum fact was measured against ("" = none bound).</summary>
        public void SetVisibilityCamera(string cameraName)
        {
            _visibilityCamera = cameraName ?? "";
        }

        /// <summary>Registers an attack id hash → catalog id ("vigil.light1") so hitEvents carry the id the analyzer looks up.</summary>
        public void RegisterAttackName(int idHash, string id)
        {
            if (idHash == 0 || string.IsNullOrEmpty(id)) return;
            _attackNames[idHash] = id;
        }

        public string AttackNameOf(int idHash)
        {
            string name;
            return _attackNames.TryGetValue(idHash, out name) ? name : "";
        }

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
            AppendFrame(ledger, tick, clock, player, observable, target, invariants, audioLog, vfxLog, RenderContact.None);
        }

        /// <summary>
        /// Appends one frame, with <paramref name="render"/> carrying what the rendered rig measured on the frame that drew
        /// this tick. When the probe has sockets, its first overlap per instance is the visible contact; otherwise the
        /// simulation's HitContact is recorded as the fallback and the run cannot PASS.
        /// </summary>
        public void AppendFrame(EventLedger ledger, long tick, ICombatClock clock, ICombatant player, IPlayerObservable observable, ICombatant target,
            ScenarioInvariant[] invariants, PresentationCueLog audioLog, PresentationCueLog vfxLog, RenderContact render)
        {
            AppendFrame(ledger, tick, clock, player, observable, target, invariants, audioLog, vfxLog, render, null, 0);
        }

        /// <summary>
        /// WAVE H (H6). The multi-SUBJECT overload. §16.10 scores MORROWFANG's visible-contact accuracy, and a boss
        /// swings with its own rig, so one frame can carry two measurements: the player's weapon chain and the boss's
        /// Hit_* limb chain. <paramref name="render"/> is the primary subject (the player when one is bound);
        /// <paramref name="moreSubjects"/> holds the rest. Every subject's first contact is pinned, so a boss hit can
        /// match its own contact instead of reporting NO_RENDER_CONTACT for the whole capture.
        /// </summary>
        public void AppendFrame(EventLedger ledger, long tick, ICombatClock clock, ICombatant player, IPlayerObservable observable, ICombatant target,
            ScenarioInvariant[] invariants, PresentationCueLog audioLog, PresentationCueLog vfxLog, RenderContact render,
            RenderContact[] moreSubjects, int moreCount)
        {
            if (_finalized) return;
            int subjects = moreSubjects == null ? 0 : (moreCount < moreSubjects.Length ? moreCount : moreSubjects.Length);
            CountSubject(in render);
            for (int i = 0; i < subjects; i++) CountSubject(in moreSubjects[i]);
            if (tick <= _lastTick) tick = _lastTick + 1; // the schema demands strictly increasing ticks; a repeated tick is itself reported by TickMonotonic
            _lastTick = tick;
            _frameFlags.Clear();
            // WAVE H (H6). The pin used to happen inside the visibleContact block, sixty lines BELOW the hitEvents
            // block, on the same frame. So a hit that landed on the very tick its render contact first appeared
            // recorded "renderContactTick": null - and in all six such hits in 2026-09-06_a0f45d1 the first contact
            // tick EQUALLED the outcome tick. The measurement was discarding its own honest zero-delta results, and
            // the analyzer then rescued them through a fallback, so they scored "ok" for the wrong reason.
            // The contact for THIS tick is already known when the frame is serialized: pin it first.
            PinRenderContact(ledger, tick, in render, target);
            for (int i = 0; i < subjects; i++) PinRenderContact(ledger, tick, in moreSubjects[i], target);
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

            // The swept sample for THIS tick when one exists, else the raw activation pose marked swept:false. Critic defect 3b:
            // the old block always wrote the window's opening pose, identical across every tick of the window.
            bool swept = ledger.SweptTick == tick && ledger.SweptHitboxes.Count > 0;
            List<EventLedger.ActiveHitbox> shapes = swept ? ledger.SweptHitboxes : ledger.ActiveHitboxes;
            if (shapes.Count > 0 && (eventful || ledger.HitboxOn.Count > 0))
            {
                w.BeginArray("activeHitboxes");
                for (int i = 0; i < shapes.Count; i++)
                {
                    EventLedger.ActiveHitbox hb = shapes[i];
                    w.BeginObject();
                    w.Property("owner", ledger.NameOf(hb.Owner));
                    w.Property("attackIdHash", hb.AttackIdHash);
                    w.Property("attackId", AttackNameOf(hb.AttackIdHash));
                    w.Property("attackInstanceId", hb.Instance.Value);
                    w.Property("shape", "capsule");
                    w.Vector("a", hb.Shape.A);
                    w.Vector("b", hb.Shape.B);
                    w.Property("radius", hb.Shape.Radius);
                    w.Property("swept", hb.Swept);
                    w.Vector("prevA", hb.Previous.A);
                    w.Vector("prevB", hb.Previous.B);
                    w.Property("band", BandName(hb.Band));
                    w.Property("link", hb.Link);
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
                    WriteHit(w, ledger, tick, e.Instance, e.Target, e.AttackIdHash, e.Point, e.Normal, SurfaceName(e.Surface), ZoneName(e.Zone), e.HealthDamage, e.BreakDamage, false, false, target);
                }
                for (int i = 0; i < ledger.Guards.Count; i++)
                {
                    Guarded e = ledger.Guards[i];
                    WriteHit(w, ledger, tick, e.Instance, e.Target, ledger.AttackOf(e.Instance), e.Point, Vector3.up, "guard", "guard", e.HealthDamage, 0f, true, false, target);
                }
                for (int i = 0; i < ledger.Perfects.Count; i++)
                {
                    PerfectGuarded e = ledger.Perfects[i];
                    WriteHit(w, ledger, tick, e.Instance, e.Target, ledger.AttackOf(e.Instance), e.Point, Vector3.up, "guard", "guard", 0f, e.BreakDealt, true, true, target);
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

            // visibleContact: the RENDERED measurement when the rig has sockets, otherwise the simulation's own contact tick
            // as an explicitly-labelled fallback the analyzer will not PASS (critic defect 3).
            CombatantId visTarget = RenderTargetOf(in render, ledger, target);
            if (render.HasSockets || AnySubjectHasSockets(moreSubjects, subjects))
            {
                // The single object stays, unchanged in shape, for every reader written before Wave H. It describes
                // the PRIMARY subject (the player when one is bound).
                w.BeginObject("visibleContact");
                WriteVisibleContactBody(w, ledger, in render, visTarget);
                w.EndObject();
                // WAVE H (H6). One frame, every subject. §16.10 scores MORROWFANG, and a boss swings with its own
                // rig; without this array a boss hit has no contact to match and the whole capture reports
                // NO_RENDER_CONTACT, which is exactly what 2026-09-21's Morrowfang evidence run did.
                w.BeginArray("visibleContacts");
                w.BeginObject();
                WriteVisibleContactBody(w, ledger, in render, visTarget);
                w.EndObject();
                for (int i = 0; i < subjects; i++)
                {
                    w.BeginObject();
                    WriteVisibleContactBody(w, ledger, in moreSubjects[i], RenderTargetOf(in moreSubjects[i], ledger, target));
                    w.EndObject();
                }
                w.EndArray();
            }
            else if (ledger.Contacts.Count > 0)
            {
                HitContact first = ledger.Contacts[0];
                w.BeginObject("visibleContact");
                w.Property("detected", true);
                w.Property("attackInstanceId", first.Instance.Value);
                w.Property("target", ledger.NameOf(first.Target));
                w.Property("method", MethodSimContact);
                w.Property("socketCount", 0);
                w.Vector("point", first.Point);
                w.Property("surface", SurfaceName(first.Surface));
                w.Property("tickFraction", first.TickFraction);
                w.EndObject();
            }
            if (ledger.Contacts.Count > 0)
            {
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

        private static bool AnySubjectHasSockets(RenderContact[] subjects, int count)
        {
            for (int i = 0; i < count && subjects != null && i < subjects.Length; i++) if (subjects[i].HasSockets) return true;
            return false;
        }

        /// <summary>
        /// One subject's visibleContact body (properties only; the caller owns Begin/EndObject). Shared so the legacy
        /// single object and the per-subject array can never describe the same measurement differently.
        /// </summary>
        private void WriteVisibleContactBody(JsonWriter w, EventLedger ledger, in RenderContact render, CombatantId visTarget)
        {
            w.Property("detected", render.Detected);
            w.Property("method", render.HasSockets ? MethodRenderSocket : MethodSimContact);
            w.Property("subject", string.IsNullOrEmpty(render.Subject) ? SubjectPlayer : render.Subject);
            w.Property("socketCount", render.SocketCount);
            // B8: the sockets say WHERE, these say WHETHER ANYTHING WAS DRAWN there. Omitted entirely when the probe
            // could not evaluate it, so a reader can tell "not drawn" from "never looked".
            if (render.VisibilityMeasured)
            {
                w.Property("rendererDrawn", render.RendererDrawn);
                w.Property("rendererCount", render.RendererCount);
                w.Property("renderersEnabled", render.RenderersEnabled);
                w.Property("renderersDrawn", render.RenderersDrawn);
                w.Property("rendererInGameplayFrustum", render.RendererInGameplayFrustum);
            }
            // WAVE H (H6). WHERE IN THE ATTACK this frame sat. Without it "first contact" means "first contact
            // anywhere in the attack state", which for the player includes the entire wind-up: that is the whole
            // CONTACT_LATE artefact (Docs/WaveH/AUDIT_contact_accuracy.md).
            if (render.AttackLocalTick >= 0)
            {
                w.Property("attackLocalTick", render.AttackLocalTick);
                w.Property("inActiveWindow", render.InActiveWindow);
                w.Property("activeWindowIndex", render.ActiveWindowIndex);
                w.Property("activeWindowStartTick", render.ActiveWindowStartTick);
                w.Property("activeWindowEndTick", render.ActiveWindowEndTick);
                w.StringArray("damagingBands", BandNamesOf(render.DamagingBandMask));
            }
            if (render.Detected)
            {
                w.Property("attackInstanceId", render.Instance.Value);
                w.Property("attackId", AttackNameOf(render.AttackIdHash));
                w.Property("target", ledger.NameOf(visTarget));
                w.Vector("point", render.Point);
                w.Property("band", BandName(render.Band));
                w.Property("zone", ZoneName(render.Zone));
                w.Property("surface", SurfaceName(render.Surface));
                w.Property("link", render.LinkIndex);
                w.Property("hurtbox", render.HurtboxIndex);
                w.Property("tickFraction", render.SubSample);
            }
            // WAVE H (H6). EVERY overlap of the frame, not only the deepest one. The probe used to keep a single pair
            // per frame, so the maul's long haft crossing the wide body capsule beat its compact head reaching the
            // head capsule by two ticks, and a haft graze then certified a head hit. The simulation fixed this once
            // already (HitDetection.cs:171-178, "never the pass-through haft"); the probe never learned it.
            // THIS ARRAY IS THE EVIDENCE; the single-contact block above is the deepest pair, for old readers.
            if (render.ContactCount > 0 && render.Contacts != null)
            {
                w.BeginArray("contacts");
                int n = render.ContactCount < render.Contacts.Length ? render.ContactCount : render.Contacts.Length;
                for (int i = 0; i < n; i++)
                {
                    ContactSample c = render.Contacts[i];
                    w.BeginObject();
                    w.Property("attackInstanceId", render.Instance.Value);
                    w.Property("attackId", AttackNameOf(render.AttackIdHash));
                    w.Property("target", ledger.NameOf(visTarget));
                    w.Property("band", BandName(c.Band));
                    w.Property("zone", ZoneName(c.Zone));
                    w.Property("surface", SurfaceName(c.Surface));
                    w.Property("link", c.Link);
                    if (render.LinkNames != null && c.Link >= 0 && c.Link < render.LinkNames.Length && !string.IsNullOrEmpty(render.LinkNames[c.Link]))
                        w.Property("part", render.LinkNames[c.Link]);
                    w.Property("hurtbox", c.Hurtbox);
                    w.Property("depth", c.Depth);
                    w.Property("damagingBand", ContactSweep.IsDamagingBand(render.DamagingBandMask, c.Band));
                    w.Vector("point", c.Point);
                    w.Property("tickFraction", c.SubSample);
                    w.EndObject();
                }
                w.EndArray();
                if (render.ContactsDropped > 0) w.Property("contactsDropped", render.ContactsDropped);
            }
        }

        /// <summary>Per-subject frame counters. A run is "measured" when ANY subject's rig carried sockets.</summary>
        private void CountSubject(in RenderContact render)
        {
            if (render.HasSockets)
            {
                _renderSocketFrames++;
                if (render.SocketCount > _maxSocketCount) _maxSocketCount = render.SocketCount;
            }
            if (render.VisibilityMeasured)
            {
                _visibilityFrames++;
                if (!render.RendererDrawn) _undrawnFrames++;
            }
            if (render.Detected) _renderContactFrames++;
        }

        /// <summary>
        /// The combatant the probe swept AGAINST. For the player probe that is the scene target; for a boss probe it
        /// is the player, and taking the scene target there would key every boss contact against the boss itself, so
        /// no boss hit could ever match its own contact.
        /// </summary>
        private static CombatantId RenderTargetOf(in RenderContact render, EventLedger ledger, ICombatant target)
        {
            if (!render.TargetId.IsNone) return render.TargetId;
            return target != null ? target.Id : ledger.TargetId;
        }

        /// <summary>
        /// WAVE H (H6). Records the first render contact of each (instance, target) pair for THIS tick, before the
        /// frame writes anything else. Ordering is the whole point: see the comment at the call site.
        /// </summary>
        private void PinRenderContact(EventLedger ledger, long tick, in RenderContact render, ICombatant target)
        {
            if (!render.HasSockets || !render.Detected) return;
            long key = OneHitPerInstance.Key(render.Instance, RenderTargetOf(in render, ledger, target));
            if (_renderContactTick.ContainsKey(key)) return;
            _renderContactTick[key] = tick;
            // Pin the drawn-ness of THE frame that recorded the contact. Left absent when unmeasured, so the hit row
            // reports null rather than a comfortable default.
            if (render.VisibilityMeasured) _renderContactDrawn[key] = render.RendererDrawn;
            // And whether that first contact was inside the credited active window at all. A first contact in the
            // wind-up is the pre-window graze, not the hit, and a reader must be able to tell without recomputing.
            _renderContactInWindow[key] = render.InActiveWindow;
        }

        /// <summary>Band names of a damaging-band mask (ContactSweep.DamagingBandMask), for the document.</summary>
        private static string[] BandNamesOf(int mask)
        {
            int n = 0;
            for (int b = 0; b < BandNames.Length; b++) if ((mask & (1 << b)) != 0) n++;
            string[] names = new string[n];
            int at = 0;
            for (int b = 0; b < BandNames.Length; b++) if ((mask & (1 << b)) != 0) names[at++] = BandNames[b];
            return names;
        }

        /// <summary>
        /// One outcome row. Carries the facts the analyzer needs to recompute the expected damage from the catalog on its own
        /// (attack id, contact band, charge fraction, the target's zone multipliers): the writer never states an expectation,
        /// so the EXPECTED_DAMAGE check is an independent recomputation and not an echo of the resolver.
        /// </summary>
        /// <summary>
        /// A hit with no measured render contact anywhere in the run: the simulation registered damage the rendered weapon
        /// never reached. Evaluated at close because a tick's measurement lands after that tick's hit is serialized.
        /// Silent when the rig carried no sockets at all - then every hit would trivially qualify and the analyzer already
        /// refuses to PASS the run on its contact method.
        /// </summary>
        private void FlagHitsWithoutRenderContact()
        {
            if (_renderSocketFrames <= 0) return;
            for (int i = 0; i < _hits.Count; i++)
            {
                HitRecord rec = _hits[i];
                long key = OneHitPerInstance.Key(rec.Instance, rec.Target);
                if (!_renderContactTick.ContainsKey(key)) AddFlag("NO_RENDER_CONTACT");
            }
        }

        /// <summary>
        /// B8. A hit whose render contact was recorded on a frame where the weapon mesh was NOT being drawn: the sockets were
        /// where the swing said they were, and there was nothing on screen at that point. This is the defect three captures
        /// walked past with 0 flags. Evaluated at close, like NO_RENDER_CONTACT, because a tick's measurement lands after that
        /// tick's hit is serialized. Silent when the run never measured drawn-ness at all — the analyzer refuses such a run on
        /// its own, and inventing per-hit flags from an unmeasured fact would be its own kind of lie.
        /// </summary>
        private void FlagHitsWithUndrawnWeapon()
        {
            if (_renderSocketFrames <= 0) return;
            for (int i = 0; i < _hits.Count; i++)
            {
                HitRecord rec = _hits[i];
                long key = OneHitPerInstance.Key(rec.Instance, rec.Target);
                bool drawn;
                if (_renderContactDrawn.TryGetValue(key, out drawn) && !drawn) AddFlag("WEAPON_NOT_DRAWN");
            }
        }

        /// <summary>
        /// Runs the close-time flag passes once and folds them back into TotalFlags / ContactPass. Before B8 these flags landed
        /// in summary.flags but never in summary.contactPass (Finalize had already run), so a run could carry NO_RENDER_CONTACT
        /// and still report contactPass true and exit 0 — the analyzer caught it, the player's own exit code did not.
        /// </summary>
        private void ApplyCloseFlags()
        {
            if (_closeFlagsApplied) return;
            _closeFlagsApplied = true;
            FlagHitsWithoutRenderContact();
            FlagHitsWithUndrawnWeapon();
            if (!_finalized) return; // Finalize has not run: it will total the flags itself
            int total = 0;
            foreach (KeyValuePair<string, int> kv in _flags) total += kv.Value;
            TotalFlags = total;
            ContactPass = total == 0;
        }

        private void WriteHit(JsonWriter w, EventLedger ledger, long tick, AttackInstanceId instance, CombatantId target, int attackIdHash, Vector3 point, Vector3 normal,
            string material, string zone, float health, float brk, bool guarded, bool perfect, ICombatant targetCombatant)
        {
            long key = OneHitPerInstance.Key(instance, target);
            long contactTick;
            bool hasContact = _contactTick.TryGetValue(key, out contactTick);
            long renderTick;
            bool hasRender = _renderContactTick.TryGetValue(key, out renderTick);
            HitRecord rec = new HitRecord { OutcomeTick = tick, ContactTick = hasContact ? contactTick : -1, Instance = instance, Target = target };
            _hits.Add(rec);
            if (attackIdHash == 0) attackIdHash = ledger.AttackOf(instance);
            ContactBand band;
            bool hasBand = ledger.TryGetContactBand(instance, target, out band);
            w.BeginObject();
            w.Property("attackInstanceId", instance.Value);
            w.Property("attackIdHash", attackIdHash);
            w.Property("attackId", AttackNameOf(attackIdHash));
            w.Property("weapon", _weapon);
            w.Property("target", ledger.NameOf(target) + "/" + zone);
            w.Vector("surfacePoint", point);
            w.Vector("normal", normal);
            w.Property("material", material);
            w.Property("healthDamage", health);
            w.Property("breakDamage", brk);
            w.Property("guarded", guarded);
            w.Property("perfect", perfect);
            if (hasBand) w.Property("band", BandName(band)); else w.PropertyNull("band");
            w.Property("charge", ledger.ChargeOf(instance));
            IDamageable damageable = targetCombatant as IDamageable;
            HurtZone zoneEnum = ZoneFromName(zone);
            ZoneMultipliers zm = damageable != null ? damageable.ZoneMultiplier(zoneEnum) : ZoneMultipliers.One;
            w.Property("zoneHealthMultiplier", zm.Health);
            w.Property("zoneBreakMultiplier", zm.Break);
            IRecoveryStateProvider recovery = targetCombatant as IRecoveryStateProvider;
            w.Property("targetInRecovery", recovery != null && recovery.IsInRecoveryOrStagger(tick));
            if (hasRender)
            {
                w.Property("renderContactTick", renderTick);
                w.Property("renderToOutcomeTicks", tick - renderTick);
                // B8, the fact the whole task turns on: was the weapon actually being drawn on that contact frame?
                // null = the probe never evaluated it, which the analyzer treats as "not proven drawn", not as "fine".
                bool drawnAtContact;
                if (_renderContactDrawn.TryGetValue(key, out drawnAtContact)) w.Property("renderContactDrawn", drawnAtContact);
                else w.PropertyNull("renderContactDrawn");
                // WAVE H (H6). renderContactTick is the first contact of the whole ATTACK STATE, wind-up included,
                // and is kept only as a diagnostic. This says whether it was inside the window the resolver credited;
                // false means the row's delta measures the wind-up length and nothing else. The gate rule itself is
                // recomputed from visibleContact.contacts by Tools/analyze/contact_analyzer.py.
                bool inWindowAtContact;
                if (_renderContactInWindow.TryGetValue(key, out inWindowAtContact)) w.Property("renderContactInWindow", inWindowAtContact);
                else w.PropertyNull("renderContactInWindow");
            }
            else
            {
                w.PropertyNull("renderContactTick");
                // Deliberately NOT flagged here. The probe measures the rendered pose for tick N in LateUpdate, after this
                // hit has already been serialized, so "missing" at this instant usually just means "not measured yet".
                // NO_RENDER_CONTACT is decided in FlagHitsWithoutRenderContact() at close, once every measurement is in.
            }
            if (hasContact)
            {
                w.Property("contactTick", contactTick);
                w.Property("contactToOutcomeTicks", tick - contactTick);
                // WAVE H (H6) — THIS USED TO STAMP CONTACT_LATE, AND IT WAS THE WRONG TICK.
                // contactTick is the SIMULATION's own HitContact, not a visible contact, so the delta it measures is
                // the resolver's internal contact-to-outcome lag. On 2026-09-21's Morrowfang capture that lag is a
                // constant 2 ticks on every boss attack, which stamped CONTACT_LATE on all ten boss hits — hits the
                // probe could not see at all, since its subject could not be a boss. That number then propagated as
                // if it were evidence of late hit registration. CONTACT_LATE is |T_hit − T_vis| (A6 §2.4) and T_vis
                // is a VISIBLE contact; it is stamped below, from the render contact, or not at all.
                if (tick - contactTick > 1) _simContactLagHits++;
            }
            else w.PropertyNull("contactTick");
            // The per-frame flag, from the RENDER contact and only when that contact was inside the credited window.
            // A first contact in the wind-up says nothing about hit registration (Docs/WaveH/AUDIT_contact_accuracy.md),
            // so it must not raise the flag either; the analyzer recomputes the full rule from the contact array.
            bool renderInWindow;
            if (hasRender && _renderContactInWindow.TryGetValue(key, out renderInWindow) && renderInWindow)
            {
                long renderDelta = tick - renderTick;
                if (renderDelta > 1) { _frameFlags.Add("CONTACT_LATE"); AddFlag("CONTACT_LATE"); }
                else if (renderDelta < -1) { _frameFlags.Add("CONTACT_EARLY"); AddFlag("CONTACT_EARLY"); }
            }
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
            // NOTE (Wave H): these are SIM contact-to-outcome statistics. The visible-contact rule lives in
            // Tools/analyze/contact_analyzer.py and is recomputed there from visibleContact.contacts.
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
            w.Property("contactMethod", ContactMethod);
            w.Property("weapon", _weapon);
            w.Property("renderSocketFrames", _renderSocketFrames);
            w.Property("renderContactFrames", _renderContactFrames);
            w.Property("socketCount", _maxSocketCount);
            w.Property("rendererVisibilityFrames", _visibilityFrames);
            w.Property("rendererUndrawnFrames", _undrawnFrames);
            w.Property("rendererVisibilityCamera", _visibilityCamera);
            w.EndObject();
            w.RawProperty("frames", "[" + _frames.ToString() + "]"); // Name + Raw would emit a second comma ("frames":,[...]) — caught by the offline schema test
            ApplyCloseFlags();
            w.BeginObject("summary");
            w.Property("contactPass", ContactPass);
            // contactPass stays "no flags were raised". Whether the run was MEASURED at all is a separate fact, reported here
            // and enforced by Tools/analyze/contact_analyzer.py, which refuses to PASS a run whose method is simContact.
            w.Property("contactMethod", ContactMethod);
            w.Property("contactMeasured", _renderSocketFrames > 0);
            w.Property("renderSocketFrames", _renderSocketFrames);
            w.Property("renderContactFrames", _renderContactFrames);
            // B8: a second, independent "was it measured": sockets in the right place is not a weapon on screen.
            w.Property("rendererVisibilityMeasured", _visibilityFrames > 0);
            // WAVE H (H6). The resolver's own contact-to-outcome lag, reported so it is visible and NOT flagged: it is
            // not a visible-contact measurement and was never evidence of late hit registration.
            w.Property("simContactLagHits", _simContactLagHits);
            w.Property("rendererVisibilityFrames", _visibilityFrames);
            w.Property("rendererUndrawnFrames", _undrawnFrames);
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

        private static HurtZone ZoneFromName(string name)
        {
            for (int i = 0; i < ZoneNames.Length; i++) if (string.Equals(ZoneNames[i], name, System.StringComparison.Ordinal)) return (HurtZone)i;
            return HurtZone.Body;
        }

        private static string BandName(ContactBand b)
        {
            int i = (int)b;
            return i >= 0 && i < BandNames.Length ? BandNames[i] : "unknown";
        }
    }
}
