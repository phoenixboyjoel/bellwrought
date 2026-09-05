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
            Version++;
        }

        private void OnBreakEnded(BreakEnded e)
        {
            if (!IsTarget(e.Boss)) return;
            TargetInBreak = false;
            TargetBreak01 = 0f;
            Version++;
        }

        private void OnBossState(BossStateChanged e)
        {
            AdoptTarget(e.Boss);
            if (!IsTarget(e.Boss)) return;
            TargetState = e.To;
            if (e.To == BossState.Death || e.To == BossState.EncounterComplete) TargetDead = true;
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
            if (IsTarget(e.Victim)) { TargetDead = true; TargetHealth01 = 0f; }
            Version++;
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            AdoptTarget(e.Boss);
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
