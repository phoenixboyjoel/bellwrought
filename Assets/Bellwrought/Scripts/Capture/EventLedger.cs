// Bellwrought.Capture — per-tick record of every presentation event (SHARED_CONTRACTS §6) plus the derived state the
// analysis writer, invariants and the Frame Lab read (active hitboxes, last player/boss state, resource values).
// Subscribes once; BeginTick clears the per-tick lists; nothing here mutates combat truth.
using System;
using System.Collections.Generic;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class EventLedger : IDisposable
    {
        public readonly struct ActiveHitbox
        {
            public readonly CombatantId Owner;
            public readonly int AttackIdHash;
            public readonly AttackInstanceId Instance;
            public readonly Capsule Shape;
            public readonly long SinceTick;
            public ActiveHitbox(CombatantId owner, int attackIdHash, AttackInstanceId instance, Capsule shape, long sinceTick)
            { Owner = owner; AttackIdHash = attackIdHash; Instance = instance; Shape = shape; SinceTick = sinceTick; }
        }

        // per-tick lists
        public readonly List<HitContact> Contacts = new List<HitContact>(8);
        public readonly List<HitLanded> Landed = new List<HitLanded>(8);
        public readonly List<Guarded> Guards = new List<Guarded>(4);
        public readonly List<PerfectGuarded> Perfects = new List<PerfectGuarded>(4);
        public readonly List<HitRejected> Rejected = new List<HitRejected>(8);
        public readonly List<Dodged> Dodges = new List<Dodged>(4);
        public readonly List<GuardBroken> GuardBreaks = new List<GuardBroken>(2);
        public readonly List<BreakOccurred> Breaks = new List<BreakOccurred>(2);
        public readonly List<BreakEnded> BreakEnds = new List<BreakEnded>(2);
        public readonly List<TollChanged> Tolls = new List<TollChanged>(4);
        public readonly List<StaminaChanged> Staminas = new List<StaminaChanged>(4);
        public readonly List<HealthChanged> Healths = new List<HealthChanged>(4);
        public readonly List<Died> Deaths = new List<Died>(2);
        public readonly List<PlayerStateChanged> PlayerStates = new List<PlayerStateChanged>(4);
        public readonly List<AttackStarted> Attacks = new List<AttackStarted>(4);
        public readonly List<ActionAccepted> Accepted = new List<ActionAccepted>(4);
        public readonly List<ActionRefused> Refused = new List<ActionRefused>(4);
        public readonly List<HitboxActivated> HitboxOn = new List<HitboxActivated>(8);
        public readonly List<HitboxDeactivated> HitboxOff = new List<HitboxDeactivated>(8);
        public readonly List<TelegraphStarted> Telegraphs = new List<TelegraphStarted>(4);
        public readonly List<BossStateChanged> BossStates = new List<BossStateChanged>(4);
        public readonly List<HitStopRequested> HitStops = new List<HitStopRequested>(4);
        public readonly List<CameraImpulseRequested> Impulses = new List<CameraImpulseRequested>(4);
        public readonly List<ProjectileSpawned> ProjectileSpawns = new List<ProjectileSpawned>(16);
        public readonly List<ProjectileDespawned> ProjectileDespawns = new List<ProjectileDespawned>(16);
        public readonly List<BossAudioCue> BossCues = new List<BossAudioCue>(4);
        public readonly List<PhaseTransitionStarted> PhaseStarts = new List<PhaseTransitionStarted>(2);
        public readonly List<PhaseTransitionEnded> PhaseEnds = new List<PhaseTransitionEnded>(2);
        public readonly List<ControlLock> ControlLocks = new List<ControlLock>(2);
        public readonly List<ControlReturn> ControlReturns = new List<ControlReturn>(2);

        // persistent derived state
        public readonly List<ActiveHitbox> ActiveHitboxes = new List<ActiveHitbox>(16);
        public PlayerState PlayerState { get; private set; } = PlayerState.Locomotion;
        public long PlayerStateTick { get; private set; }
        public int PlayerAttackIdHash { get; private set; }
        public float PlayerHealth { get; private set; } = 100f;
        public float PlayerStamina { get; private set; } = 100f;
        public float PlayerToll { get; private set; }
        public bool PlayerGuardBroken { get; private set; }
        public BossState BossState { get; private set; } = BossState.Dormant;
        public int BossAttackIdHash { get; private set; }
        public long BossBranchSelectedTick { get; private set; } = -1;
        public long BossTellStartTick { get; private set; } = -1;
        public int BossPhase { get; private set; } = 1;
        public float BossHealth { get; private set; } = -1f;
        public float BossBreak { get; private set; }
        public int LiveProjectiles { get; private set; }
        public int PeakProjectiles { get; private set; }
        public long TotalEvents { get; private set; }
        public long Ticks { get; private set; }
        public long LastTick { get; private set; } = -1;

        private readonly IDisposable[] _subs;
        private readonly CombatantId _playerId;
        private readonly CombatantId _targetId;
        private readonly string _targetName;
        private readonly Dictionary<int, string> _names = new Dictionary<int, string>(8);
        private bool _disposed;

        public CombatantId PlayerId => _playerId;
        public CombatantId TargetId => _targetId;

        public EventLedger(IPresentationEventSource events, CombatantId playerId, CombatantId targetId, string targetName)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            _playerId = playerId;
            _targetId = targetId;
            _targetName = string.IsNullOrEmpty(targetName) ? "target" : targetName.ToLowerInvariant().Replace(' ', '_');
            _subs = new IDisposable[]
            {
                events.Subscribe<HitContact>(e => { Contacts.Add(e); TotalEvents++; }),
                events.Subscribe<HitLanded>(e => { Landed.Add(e); TotalEvents++; if (IsPlayer(e.Target)) PlayerHealth -= 0f; }),
                events.Subscribe<Guarded>(e => { Guards.Add(e); TotalEvents++; }),
                events.Subscribe<PerfectGuarded>(e => { Perfects.Add(e); TotalEvents++; }),
                events.Subscribe<HitRejected>(e => { Rejected.Add(e); TotalEvents++; }),
                events.Subscribe<Dodged>(e => { Dodges.Add(e); TotalEvents++; }),
                events.Subscribe<GuardBroken>(e => { GuardBreaks.Add(e); TotalEvents++; if (IsPlayer(e.Target)) PlayerGuardBroken = true; }),
                events.Subscribe<BreakOccurred>(e => { Breaks.Add(e); TotalEvents++; }),
                events.Subscribe<BreakEnded>(e => { BreakEnds.Add(e); TotalEvents++; BossBreak = 0f; }),
                events.Subscribe<BreakMeterChanged>(e => { TotalEvents++; if (IsTarget(e.Boss)) BossBreak = e.Value; }),
                events.Subscribe<TollChanged>(e => { Tolls.Add(e); TotalEvents++; PlayerToll = e.Current; }),
                events.Subscribe<StaminaChanged>(e => { Staminas.Add(e); TotalEvents++; if (IsPlayer(e.Owner)) PlayerStamina = e.Current; }),
                events.Subscribe<HealthChanged>(e => { Healths.Add(e); TotalEvents++; if (IsPlayer(e.Owner)) PlayerHealth = e.Current; else if (IsTarget(e.Owner)) BossHealth = e.Current; }),
                events.Subscribe<Died>(e => { Deaths.Add(e); TotalEvents++; }),
                events.Subscribe<PlayerStateChanged>(e => { PlayerStates.Add(e); TotalEvents++; PlayerState = e.To; PlayerStateTick = e.Tick; PlayerAttackIdHash = e.AttackIdHash; if (e.From == PlayerState.GuardBreak) PlayerGuardBroken = false; }),
                events.Subscribe<AttackStarted>(e => { Attacks.Add(e); TotalEvents++; if (IsTarget(e.Attacker)) BossAttackIdHash = e.AttackIdHash; }),
                events.Subscribe<ActionAccepted>(e => { Accepted.Add(e); TotalEvents++; }),
                events.Subscribe<ActionRefused>(e => { Refused.Add(e); TotalEvents++; }),
                events.Subscribe<HitboxActivated>(OnHitboxActivated),
                events.Subscribe<HitboxDeactivated>(OnHitboxDeactivated),
                events.Subscribe<TelegraphStarted>(e => { Telegraphs.Add(e); TotalEvents++; if (IsTarget(e.Boss)) { BossAttackIdHash = e.AttackIdHash; BossBranchSelectedTick = e.BranchSelectedTick; BossTellStartTick = e.Tick; } }),
                events.Subscribe<BossStateChanged>(e => { BossStates.Add(e); TotalEvents++; if (IsTarget(e.Boss)) BossState = e.To; }),
                events.Subscribe<PhaseTransitionStarted>(e => { PhaseStarts.Add(e); TotalEvents++; if (IsTarget(e.Boss)) BossPhase = e.Phase; }),
                events.Subscribe<PhaseTransitionEnded>(e => { PhaseEnds.Add(e); TotalEvents++; if (IsTarget(e.Boss)) BossPhase = e.Phase; }),
                events.Subscribe<HitStopRequested>(e => { HitStops.Add(e); TotalEvents++; }),
                events.Subscribe<CameraImpulseRequested>(e => { Impulses.Add(e); TotalEvents++; }),
                events.Subscribe<ProjectileSpawned>(e => { ProjectileSpawns.Add(e); TotalEvents++; LiveProjectiles = e.LiveCount; if (e.LiveCount > PeakProjectiles) PeakProjectiles = e.LiveCount; }),
                events.Subscribe<ProjectileDespawned>(e => { ProjectileDespawns.Add(e); TotalEvents++; LiveProjectiles = e.LiveCount; }),
                events.Subscribe<BossAudioCue>(e => { BossCues.Add(e); TotalEvents++; }),
                events.Subscribe<ControlLock>(e => { ControlLocks.Add(e); TotalEvents++; }),
                events.Subscribe<ControlReturn>(e => { ControlReturns.Add(e); TotalEvents++; }),
            };
        }

        public bool IsPlayer(CombatantId id)
        {
            if (!_playerId.IsNone) return id == _playerId;
            if (!_targetId.IsNone) return id != _targetId;
            return true;
        }

        public bool IsTarget(CombatantId id)
        {
            if (!_targetId.IsNone) return id == _targetId;
            if (!_playerId.IsNone) return id != _playerId;
            return false;
        }

        /// <summary>Stable name for a combatant: "player", the target's slug, or "c&lt;id&gt;" (cached, no per-call allocation).</summary>
        public string NameOf(CombatantId id)
        {
            if (IsPlayer(id) && !_playerId.IsNone) return "player";
            if (IsTarget(id) && !_targetId.IsNone) return _targetName;
            if (id.IsNone) return "none";
            string name;
            if (!_names.TryGetValue(id.Value, out name))
            {
                name = "c" + id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _names[id.Value] = name;
            }
            return name;
        }

        /// <summary>Call at the start of each analysis step (after handlers ran for the tick) — clears per-tick lists afterwards via EndTick.</summary>
        public void EndTick(long tick)
        {
            Ticks++;
            LastTick = tick;
            Contacts.Clear(); Landed.Clear(); Guards.Clear(); Perfects.Clear(); Rejected.Clear(); Dodges.Clear(); GuardBreaks.Clear();
            Breaks.Clear(); BreakEnds.Clear(); Tolls.Clear(); Staminas.Clear(); Healths.Clear(); Deaths.Clear(); PlayerStates.Clear();
            Attacks.Clear(); Accepted.Clear(); Refused.Clear(); HitboxOn.Clear(); HitboxOff.Clear(); Telegraphs.Clear(); BossStates.Clear();
            HitStops.Clear(); Impulses.Clear(); ProjectileSpawns.Clear(); ProjectileDespawns.Clear(); BossCues.Clear(); PhaseStarts.Clear();
            PhaseEnds.Clear(); ControlLocks.Clear(); ControlReturns.Clear();
        }

        private void OnHitboxActivated(HitboxActivated e)
        {
            HitboxOn.Add(e);
            TotalEvents++;
            for (int i = 0; i < ActiveHitboxes.Count; i++)
            {
                if (ActiveHitboxes[i].Instance == e.Instance && ActiveHitboxes[i].Owner == e.Owner)
                {
                    ActiveHitboxes[i] = new ActiveHitbox(e.Owner, e.AttackIdHash, e.Instance, e.Shape, ActiveHitboxes[i].SinceTick);
                    return;
                }
            }
            ActiveHitboxes.Add(new ActiveHitbox(e.Owner, e.AttackIdHash, e.Instance, e.Shape, e.Tick));
        }

        private void OnHitboxDeactivated(HitboxDeactivated e)
        {
            HitboxOff.Add(e);
            TotalEvents++;
            for (int i = ActiveHitboxes.Count - 1; i >= 0; i--)
            {
                if (ActiveHitboxes[i].Instance == e.Instance && ActiveHitboxes[i].Owner == e.Owner) ActiveHitboxes.RemoveAt(i);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
        }
    }
}
