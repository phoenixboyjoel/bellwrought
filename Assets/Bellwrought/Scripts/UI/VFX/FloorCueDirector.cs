// Bellwrought.Presentation — which events put a floor cue on the stone, and where (Wave J, lane J2).
//
// A PLAIN CLASS, NOT A MonoBehaviour, for the reason `HudModel` is one: every rule below is then assertable in
// EditMode against a bare `EventBus`, with no scene, no prefab and no frame. A renderer that is only provable by
// looking at it is how the shipped floor cue got to be authored, validated, exported and invisible.
//
// THE THREE EVENTS, AND WHY THESE THREE.
//
//   1. `TelegraphStarted` — fires ONCE per branch, at branch freeze, carrying the branch's step-0 attack id and the
//      boss's position (`BossStateMachine.cs:706`). That is the tell mark's start and its origin, exactly.
//
//   2. `HitboxActivated`, OWNED BY THE BOSS — fires per STEP, on the tick that step's active window opens
//      (`HitDetection.OpenWindow`). For a toll that is the tick the collar hits the stone, for RING ONE AND RING TWO
//      AND THE SHARD VOLLEY ALIKE. This is the whole answer to "ring two has a 60 ms tell": ring two does not need a
//      longer tell, it needs its ring drawn, and this event is where the ring is born.
//      Its `Shape` for a toll step is the GroundImpact capsule, which `HitShapeSynthesizer.SynthesizeGroundImpact`
//      builds UPRIGHT AT THE ROOT — so `Shape.A.xz` is the strike point itself, taken from the event rather than
//      guessed from wherever the boss happens to be standing when presentation gets around to looking.
//
//   3. `BossStateChanged` / `BreakOccurred` / `Died` / `PhaseTransitionStarted` — release. A tell mark that latched on
//      would teach the player to ignore it, which is strictly worse than no mark (the rule `HudModel` already keeps
//      for the commit marker). Hazard bands are NOT released by these: a ring that has already left the collar keeps
//      crossing the floor whether or not the hound that threw it has been broken, because the volume really does.
//
// WHAT IT DOES NOT SUBSCRIBE TO, AND WHY. `BossAudioCue` fires at each mid-branch step's own tell start and would
// give ring two a 60 ms visual beat of its own. It is not used: 60 ms is a blink, not a tell (RESEARCH_boss_grammar
// R16 puts recognition-then-choice at 400-600 ms on first sight), so it could only ever be a flash that the player
// learns to ignore — and keying floor geometry off an AUDIO contract is the kind of coupling that makes the next
// rename silent. See `Docs/WaveJ/J2_TELL.md` for the boss-side event that would do it properly if it is ever wanted.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>What the director draws onto. Implemented by <see cref="FloorCueSurface"/>; stubbed in tests.</summary>
    public interface IFloorCueSink
    {
        void BeginTell(in FloorCueRow row, Vector3 centre, float yawDegrees);
        void BeginHazard(in FloorCueRow row, Vector3 centre, float yawDegrees);
        void EndTell();
        void ClearAll();
    }

    /// <summary>Boss facing, for the shard lanes. Nothing in the event stream carries a yaw, and only the lanes need one.</summary>
    public interface IFloorCueFacing
    {
        float YawDegrees { get; }
    }

    public sealed class FloorCueDirector : IDisposable
    {
        private readonly IPresentationEventSource _events;
        private readonly FloorCueTable _table;
        private readonly IFloorCueSink _sink;
        private readonly IFloorCueFacing _facing;
        private readonly IDisposable[] _subs;

        private CombatantId _bossId;
        private Vector3 _lastStrikeOrigin;
        private bool _hasOrigin;

        /// <summary>Tell marks started. A fight in which this stays 0 while tolls happen is the Wave H defect, restated.</summary>
        public int TellsStarted { get; private set; }
        /// <summary>Hazard bands started — one per ring and one per shard volley.</summary>
        public int HazardsStarted { get; private set; }
        /// <summary>The last origin a hazard was drawn at, for evidence and for tests.</summary>
        public Vector3 LastHazardOrigin { get; private set; }

        public FloorCueDirector(IPresentationEventSource events, FloorCueTable table, IFloorCueSink sink,
            CombatantId bossId, IFloorCueFacing facing)
        {
            if (events == null) throw new ArgumentNullException("events");
            if (sink == null) throw new ArgumentNullException("sink");
            _events = events;
            _table = table ?? new FloorCueTable();
            _table.EnsureBuilt();
            _sink = sink;
            _bossId = bossId;
            _facing = facing;
            _subs = new[]
            {
                events.Subscribe<TelegraphStarted>(OnTelegraph),
                events.Subscribe<HitboxActivated>(OnHitboxActivated),
                events.Subscribe<BossStateChanged>(OnBossState),
                events.Subscribe<BreakOccurred>(OnBreak),
                events.Subscribe<Died>(OnDied),
                events.Subscribe<PhaseTransitionStarted>(OnPhaseTransition),
            };
        }

        /// <summary>The boss id is not always known at construction (the arena injects the encounter later).</summary>
        public void SetBoss(CombatantId id)
        {
            _bossId = id;
        }

        public CombatantId BossId { get { return _bossId; } }

        /// <summary>
        /// True when this step's floor cue is handled here, so the caller must NOT also spawn the small pooled
        /// telegraph ring for it. Two rings under the same hound, one 1.6 m and fading and one 2.97 m and gathering,
        /// would read as two different attacks.
        /// </summary>
        public bool Handles(int attackIdHash)
        {
            return _table.IndexOf(attackIdHash) >= 0;
        }

        public void Dispose()
        {
            for (int i = 0; i < _subs.Length; i++) if (_subs[i] != null) _subs[i].Dispose();
        }

        // ---------------------------------------------------------------- handlers

        private bool IsBoss(CombatantId id)
        {
            // Before the encounter is injected the id is None; adopt the first boss the telegraph names rather than
            // drawing nothing for the whole first attack.
            return _bossId.IsNone || id == _bossId;
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            if (!IsBoss(e.Boss)) return;
            FloorCueRow row;
            if (!_table.TryGet(e.AttackIdHash, out row)) return;
            if (!row.opensBranch) return;
            if (_bossId.IsNone) _bossId = e.Boss;
            _lastStrikeOrigin = e.WorldPos;
            _hasOrigin = true;
            TellsStarted++;
            _sink.BeginTell(in row, e.WorldPos, Yaw());
        }

        private void OnHitboxActivated(HitboxActivated e)
        {
            if (!IsBoss(e.Owner)) return;
            FloorCueRow row;
            if (!_table.TryGet(e.AttackIdHash, out row)) return;
            Vector3 origin = OriginOf(in e);
            _lastStrikeOrigin = origin;
            _hasOrigin = true;
            // The collar has landed: the gathering mark has done its job and hands the floor to the thing it warned about.
            _sink.EndTell();
            if (row.shape == FloorCueShape.None) return;
            HazardsStarted++;
            LastHazardOrigin = origin;
            _sink.BeginHazard(in row, origin, Yaw());
        }

        /// <summary>
        /// The strike point. A toll step's own volume is a GroundImpact capsule standing on the root, so its A point
        /// IS the origin; the shard step authors `BossHitVolume.Nothing()` and arrives with an empty capsule, which
        /// falls back to the origin the ring before it established on the same plant.
        /// </summary>
        private Vector3 OriginOf(in HitboxActivated e)
        {
            Capsule c = e.Shape;
            if (c.Radius > 0f)
            {
                Vector3 p = c.A;
                p.y = _hasOrigin ? _lastStrikeOrigin.y : 0f;   // the capsule's A sits at radius*0.5 up the body; the floor is the floor
                return p;
            }
            return _hasOrigin ? _lastStrikeOrigin : Vector3.zero;
        }

        private float Yaw()
        {
            return _facing != null ? _facing.YawDegrees : 0f;
        }

        private void OnBossState(BossStateChanged e)
        {
            if (!IsBoss(e.Boss)) return;
            if (e.To == BossState.Telegraph || e.To == BossState.Attack) return;
            _sink.EndTell();
        }

        private void OnBreak(BreakOccurred e)
        {
            if (!IsBoss(e.Boss)) return;
            _sink.EndTell();
        }

        private void OnDied(Died e)
        {
            if (!IsBoss(e.Victim)) return;
            _sink.ClearAll();
        }

        private void OnPhaseTransition(PhaseTransitionStarted e)
        {
            if (!IsBoss(e.Boss)) return;
            _sink.ClearAll();
        }
    }
}
