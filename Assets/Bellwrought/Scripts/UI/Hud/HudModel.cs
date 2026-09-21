// Bellwrought.Presentation — pure-C# HUD state fed only by presentation events (SHARED_CONTRACTS §1 "UI subscribes, never mutates").
// No UnityEngine.Object here so EditMode tests drive it with an EventBus directly. HudView reads it once per rendered frame.
using System;

namespace Bellwrought.Presentation
{
    /// <summary>
    /// Normalized HUD values for the player (health, stamina, Toll, Phials, weapon, guard-break) and the current target
    /// (health, Break meter, phase, state). Every field changes only inside an event handler; <see cref="Version"/>
    /// increments on every change so the view can skip untouched frames. Subscriptions are taken once in the
    /// constructor and released by <see cref="Dispose"/> (symmetric, per the event-bus card).
    /// </summary>
    public sealed class HudModel : IDisposable
    {
        public const float DefaultMax = 100f;
        public const int DefaultPhials = 3;

        private readonly IDisposable[] _subs;
        private readonly IPresentationEventSource _events;
        private CombatantId _playerId;
        private CombatantId _targetId;
        private float _playerMaxHealth = DefaultMax;
        private float _playerMaxStamina = DefaultMax;
        private float _playerMaxToll = DefaultMax;
        private float _targetMaxHealth = -1f;
        private float _targetBreakThreshold = -1f;
        private int _poolsRevision = int.MinValue;
        private bool _disposed;

        // ---- player
        public float Health01 { get; private set; } = 1f;
        public float Stamina01 { get; private set; } = 1f;
        public float Toll01 { get; private set; }
        /// <summary>Last Toll threshold crossed (25/50/75/100) or 0.</summary>
        public int TollThreshold { get; private set; }
        public bool ArtReady { get; private set; }
        public bool ArtActive { get; private set; }
        public int Phials { get; private set; } = DefaultPhials;
        public WeaponId Weapon { get; private set; } = WeaponId.VigilBlade;
        public bool GuardBroken { get; private set; }
        public bool Exhausted { get; private set; }
        public PlayerState State { get; private set; } = PlayerState.Locomotion;
        public bool PlayerDead { get; private set; }
        public bool GuardActive => State == PlayerState.GuardEnter || State == PlayerState.GuardLoop || State == PlayerState.GuardImpact || State == PlayerState.Deflect;

        // ---- target
        public bool HasTarget { get; private set; }
        public string TargetName { get; private set; } = "";
        public float TargetHealth01 { get; private set; } = 1f;
        public float TargetBreak01 { get; private set; }
        public bool TargetBreakRevealed { get; private set; }
        public bool TargetInBreak { get; private set; }
        public int TargetPhase { get; private set; } = 1;
        public BossState TargetState { get; private set; } = BossState.Dormant;
        public bool TargetDead { get; private set; }
        public bool TargetInTransition { get; private set; }

        // ---- riposte window (fix wave 2, critic defect 6): Break opens a punish window and the HUD has to say so for its
        // whole length, not for the two frames the burst particles live. BreakOccurred carries the window length in
        // seconds; BreakEnded closes it. Both are already on the bus - nothing here polls the boss.
        public bool RiposteOpen { get; private set; }
        public long RiposteOpenedTick { get; private set; } = -1;
        public int RiposteWindowTicks { get; private set; }
        /// <summary>Ticks left in the punish window at <paramref name="tick"/>, 0 when it is closed. Pure; the view calls it per frame.</summary>
        public int RiposteTicksRemaining(long tick)
        {
            if (!RiposteOpen || RiposteOpenedTick < 0) return 0;
            long left = RiposteOpenedTick + RiposteWindowTicks - tick;
            return left > 0 ? (int)left : 0;
        }
        /// <summary>1 at the moment of the Break, 0 when the window has run out.</summary>
        public float Riposte01(long tick)
        {
            if (!RiposteOpen || RiposteWindowTicks <= 0) return 0f;
            return Clamp01(RiposteTicksRemaining(tick) / (float)RiposteWindowTicks);
        }

        // ---- hard lock (fix wave 2, critic defect 8): consumed from the LockChanged event, never polled off the camera.
        // Presentation does not reference Bellwrought.Camera; LockChanged is the Contracts seam B3 publishes.
        public bool HardLocked { get; private set; }
        public CombatantId LockedTarget { get; private set; }
        public LockChangeReason LockReason { get; private set; }

        // ---- commitment (R-049). Lane E4 deleted the rule that stopped the boss attacking while it was off camera,
        // because under a free orbit camera that rule was a switch the player held. What it owes back is the ability to
        // tell, WITHOUT seeing the boss, that it has committed to a swing. TelegraphStarted is published at tell start
        // with the branch already frozen (A4 §3.2), so this is the honest window and not a guess. It closes on the
        // boss's own HitboxDeactivated, on a Break, on death, or on a timeout - a dropped event must not leave the
        // marker permanently claiming danger.
        /// <summary>Ticks after which a telegraph with no closing event is assumed over (no boss tell is this long).</summary>
        public const int CommitTimeoutTicks = 300;   // 5 s at 60 Hz
        private bool _committed;
        public long CommitOpenedTick { get; private set; } = -1;
        /// <summary>Cue id of the telegraph that opened the window; "" when closed. The caption line uses the same id.</summary>
        public string CommitCueId { get; private set; } = "";
        public CueSeverity CommitSeverity { get; private set; }
        /// <summary>True while the target has committed to an attack at <paramref name="tick"/>. Pure; the view calls it per frame.</summary>
        public bool CommittedAt(long tick)
        {
            if (!_committed || CommitOpenedTick < 0) return false;
            return tick - CommitOpenedTick < CommitTimeoutTicks;
        }

        /// <summary>Incremented on every state change; the view redraws only when it moves.</summary>
        public int Version { get; private set; }
        public CombatantId PlayerId => _playerId;
        public CombatantId TargetId => _targetId;

        public HudModel(IPresentationEventSource events, CombatantId playerId, CombatantId targetId, string targetName)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            _events = events;
            _playerId = playerId;
            _targetId = targetId;
            if (!string.IsNullOrEmpty(targetName)) TargetName = targetName;
            HasTarget = !targetId.IsNone;
            _subs = new IDisposable[]
            {
                events.Subscribe<HealthChanged>(OnHealthChanged),
                events.Subscribe<StaminaChanged>(OnStaminaChanged),
                events.Subscribe<TollChanged>(OnTollChanged),
                events.Subscribe<PhialEvent>(OnPhial),
                events.Subscribe<WeaponArtStarted>(OnArtStarted),
                events.Subscribe<WeaponArtResolved>(OnArtResolved),
                events.Subscribe<GuardBroken>(OnGuardBroken),
                events.Subscribe<PlayerStateChanged>(OnPlayerState),
                events.Subscribe<BreakMeterChanged>(OnBreakMeter),
                events.Subscribe<BreakOccurred>(OnBreakOccurred),
                events.Subscribe<BreakEnded>(OnBreakEnded),
                events.Subscribe<BossStateChanged>(OnBossState),
                events.Subscribe<PhaseTransitionStarted>(OnPhaseStarted),
                events.Subscribe<PhaseTransitionEnded>(OnPhaseEnded),
                events.Subscribe<Died>(OnDied),
                events.Subscribe<TelegraphStarted>(OnTelegraph),
                events.Subscribe<HitboxDeactivated>(OnHitboxDeactivated),
                events.Subscribe<LockChanged>(OnLockChanged),
            };
        }

        /// <summary>Authoritative maxima from the wired IDamageable; defaults are BALANCE §1 starting values.</summary>
        public void SetPlayerMaxima(float maxHealth, float maxStamina, float maxToll)
        {
            if (maxHealth > 0f) _playerMaxHealth = maxHealth;
            if (maxStamina > 0f) _playerMaxStamina = maxStamina;
            if (maxToll > 0f) _playerMaxToll = maxToll;
            Version++;
        }

        public void SetTarget(CombatantId id, string name, float maxHealth, float breakThreshold)
        {
            _targetId = id;
            HasTarget = !id.IsNone;
            if (!string.IsNullOrEmpty(name)) TargetName = name;
            if (maxHealth > 0f) _targetMaxHealth = maxHealth;
            if (breakThreshold > 0f) _targetBreakThreshold = breakThreshold;
            Version++;
        }

        /// <summary>
        /// Reads the player's pools once, at bind (fix wave 2, critic defect 4). The HUD is otherwise event-only, so a
        /// scenario that SEEDS pools - PlayerResources.SetPools, which does not publish - left the Toll ring reading 0
        /// while the player actually held 100, and the Weapon Art fired out of an empty ring for 1316 ticks. Sampling on
        /// bind is not polling: it happens once, and every later change still arrives as an event. Harmless when B2's
        /// reset events land: the first event overwrites the sample with the same value.
        /// </summary>
        public bool SamplePools(IPlayerPoolsView pools)
        {
            if (pools == null) return false;
            if (pools.MaxHealth > 0f) _playerMaxHealth = pools.MaxHealth;
            if (pools.MaxStamina > 0f) _playerMaxStamina = pools.MaxStamina;
            if (pools.MaxToll > 0f) _playerMaxToll = pools.MaxToll;
            Health01 = Clamp01(pools.Health / _playerMaxHealth);
            Stamina01 = Clamp01(pools.Stamina / _playerMaxStamina);
            Toll01 = Clamp01(pools.Toll / _playerMaxToll);
            TollThreshold = ThresholdOf(Toll01);
            ArtReady = Toll01 >= 1f - 1e-4f;
            Phials = pools.Phials;
            _poolsRevision = pools.Revision;
            Version++;
            return true;
        }

        /// <summary>Re-samples only when the seed changed outside the event stream (a scenario reset). Cheap: one int compare.</summary>
        public bool RefreshPools(IPlayerPoolsView pools)
        {
            if (pools == null || pools.Revision == _poolsRevision) return false;
            return SamplePools(pools);
        }

        /// <summary>The Toll step the ring has crossed: 0 / 25 / 50 / 75 / 100.</summary>
        public static int ThresholdOf(float toll01)
        {
            if (toll01 >= 1f - 1e-4f) return 100;
            if (toll01 >= 0.75f) return 75;
            if (toll01 >= 0.5f) return 50;
            if (toll01 >= 0.25f) return 25;
            return 0;
        }

        /// <summary>Lab / dev seam until a WeaponEquipped event exists (see report, shared-contract request).</summary>
        public void SetWeapon(WeaponId weapon)
        {
            if (Weapon == weapon) return;
            Weapon = weapon;
            Version++;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
        }

        // ---------------------------------------------------------------- ownership

        private bool IsPlayer(CombatantId id)
        {
            if (!_playerId.IsNone) return id == _playerId;
            if (!_targetId.IsNone) return id != _targetId;
            return true; // nothing wired yet: the Lab has exactly one player, so the first owner seen is the player
        }

        private bool IsTarget(CombatantId id)
        {
            if (!_targetId.IsNone) return id == _targetId;
            if (!_playerId.IsNone) return id != _playerId;
            return false;
        }

        private void AdoptTarget(CombatantId id)
        {
            if (!_targetId.IsNone || id.IsNone || id == _playerId) return;
            _targetId = id;
            HasTarget = true;
        }

        private void AdoptPlayer(CombatantId id)
        {
            if (!_playerId.IsNone || id.IsNone || id == _targetId) return;
            _playerId = id;
        }

        // ---------------------------------------------------------------- handlers

        private void OnHealthChanged(HealthChanged e)
        {
            if (IsPlayer(e.Owner))
            {
                Health01 = Clamp01(e.Current / _playerMaxHealth);
                Version++;
                return;
            }
            if (!IsTarget(e.Owner)) return;
            if (_targetMaxHealth <= 0f) _targetMaxHealth = e.Previous > e.Current ? e.Previous : e.Current;
            if (_targetMaxHealth <= 0f) _targetMaxHealth = DefaultMax;
            TargetHealth01 = Clamp01(e.Current / _targetMaxHealth);
            HasTarget = true;
            Version++;
        }

        private void OnStaminaChanged(StaminaChanged e)
        {
            AdoptPlayer(e.Owner);
            if (!IsPlayer(e.Owner)) return;
            Stamina01 = Clamp01(e.Current / _playerMaxStamina);
            Exhausted = e.Exhausted;
            Version++;
        }

        private void OnTollChanged(TollChanged e)
        {
            Toll01 = Clamp01(e.Current / _playerMaxToll);
            if (e.ThresholdCrossed != 0) TollThreshold = e.ThresholdCrossed;
            ArtReady = e.Current >= _playerMaxToll - 0.001f;
            Version++;
        }

        private void OnPhial(PhialEvent e)
        {
            Phials = e.ChargesLeft < 0 ? 0 : e.ChargesLeft;
            Version++;
        }

        private void OnArtStarted(WeaponArtStarted e)
        {
            Weapon = e.Weapon;
            ArtActive = true;
            Version++;
        }

        private void OnArtResolved(WeaponArtResolved e)
        {
            Weapon = e.Weapon;
            ArtActive = false;
            Version++;
        }

        private void OnGuardBroken(GuardBroken e)
        {
            if (!IsPlayer(e.Target)) return;
            GuardBroken = true;
            Version++;
        }

        private void OnPlayerState(PlayerStateChanged e)
        {
            State = e.To;
            if (e.From == PlayerState.GuardBreak) GuardBroken = false;
            if (e.To == PlayerState.GuardBreak) GuardBroken = true;
            if (e.To == PlayerState.Death) PlayerDead = true;
            Version++;
        }

        private void OnBreakMeter(BreakMeterChanged e)
        {
            AdoptTarget(e.Boss);
            if (!IsTarget(e.Boss)) return;
            if (e.Threshold > 0f) _targetBreakThreshold = e.Threshold;
            float threshold = _targetBreakThreshold > 0f ? _targetBreakThreshold : DefaultMax;
            TargetBreak01 = Clamp01(e.Value / threshold);
            if (e.FirstMeaningful) TargetBreakRevealed = true;
            Version++;
        }

        private void OnBreakOccurred(BreakOccurred e)
        {
            AdoptTarget(e.Boss);
            if (!IsTarget(e.Boss)) return;
            TargetInBreak = true;
            TargetBreakRevealed = true;
            TargetBreak01 = 1f;
            CloseCommit();   // a Broken boss is not swinging at you, whatever it was doing a tick ago
            // The punish window the player is being invited into; the HUD holds this state for its whole length.
            RiposteOpen = true;
            RiposteOpenedTick = e.Tick;
            RiposteWindowTicks = e.PunishSeconds > 0f ? Sim.TicksFromSeconds(e.PunishSeconds) : 0;
            Version++;
        }

        private void OnBreakEnded(BreakEnded e)
        {
            if (!IsTarget(e.Boss)) return;
            TargetInBreak = false;
            TargetBreak01 = 0f;
            RiposteOpen = false;
            RiposteWindowTicks = 0;
            Version++;
        }

        private void OnBossState(BossStateChanged e)
        {
            AdoptTarget(e.Boss);
            if (!IsTarget(e.Boss)) return;
            TargetState = e.To;
            if (e.To == BossState.Death || e.To == BossState.EncounterComplete) TargetDead = true;
            // Leaving Telegraph/Attack ends the commitment whether or not a hitbox was ever opened - a tell that is
            // interrupted (staggered, Broken, killed mid-wind-up) must not leave the marker claiming an incoming swing.
            if (e.To != BossState.Telegraph && e.To != BossState.Attack) CloseCommit();
            Version++;
        }

        private void OnPhaseStarted(PhaseTransitionStarted e)
        {
            if (!IsTarget(e.Boss)) return;
            TargetPhase = e.Phase;
            TargetInTransition = true;
            Version++;
        }

        private void OnPhaseEnded(PhaseTransitionEnded e)
        {
            if (!IsTarget(e.Boss)) return;
            TargetPhase = e.Phase;
            TargetInTransition = false;
            Version++;
        }

        private void OnDied(Died e)
        {
            if (IsPlayer(e.Victim)) { PlayerDead = true; Health01 = 0f; }
            if (IsTarget(e.Victim)) { TargetDead = true; TargetHealth01 = 0f; CloseCommit(); }
            Version++;
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            AdoptTarget(e.Boss);
            if (!IsTarget(e.Boss)) return;
            _committed = true;
            CommitOpenedTick = e.Tick;
            CommitCueId = e.CueId ?? "";
            CommitSeverity = e.Severity;
            Version++;
        }

        /// <summary>The swing is over the moment its hitbox closes; D7's two-phase expiry guarantees this is published.</summary>
        private void OnHitboxDeactivated(HitboxDeactivated e)
        {
            if (!_committed || !IsTarget(e.Owner)) return;
            CloseCommit();
        }

        private void CloseCommit()
        {
            if (!_committed) return;
            _committed = false;
            CommitOpenedTick = -1;
            CommitCueId = "";
            Version++;
        }

        /// <summary>B3 publishes LockChanged when hard lock is toggled, switched, or dropped; the marker follows it.</summary>
        private void OnLockChanged(LockChanged e)
        {
            if (HardLocked == e.Locked && LockedTarget == e.Target && LockReason == e.Reason) return;
            HardLocked = e.Locked;
            LockedTarget = e.Locked ? e.Target : CombatantId.None;
            LockReason = e.Reason;
            Version++;
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            if (float.IsNaN(v)) return 0f;
            return v;
        }
    }
}
