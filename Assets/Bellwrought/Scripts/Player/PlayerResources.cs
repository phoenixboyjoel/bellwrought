// Bellwrought.Player — the single owner of player stamina, health, Toll and Phials (SHARED_CONTRACTS §1). Only the
// CombatResolver and the state machine mutate it; everyone else reads the events. Numbers come from
// PlayerBaselineDefinition / CombatRulesDefinition (BALANCE §1–§4).
using System;
using Bellwrought.Combat;
using Bellwrought.Core;

namespace Bellwrought.Player
{
    public sealed class PlayerResources : ISimulationStep, ITollAccount
    {
        private const int InstanceMemory = 16;

        private readonly PlayerBaselineDefinition _baseline;
        private readonly CombatRulesDefinition _rules;
        private readonly IPresentationEventPublisher _publisher;
        private readonly CombatantId _owner;

        private float _health;
        private float _stamina;
        private float _toll;
        private int _phials;
        private bool _dead;
        private long _now;
        private long _regenBlockedUntil = -1;
        private long _exhaustedUntil = -1;
        private long _lastTollActivityTick;
        private bool _tollFrozen;

        // per-instance caps (BALANCE §4 "once per attack instance")
        private readonly AttackInstanceId[] _perfectGuardInstances = new AttackInstanceId[InstanceMemory];
        private int _perfectGuardWrite;
        private readonly AttackInstanceId[] _recoveryHeavyInstances = new AttackInstanceId[InstanceMemory];
        private int _recoveryHeavyWrite;
        private readonly AttackInstanceId[] _closeCallInstances = new AttackInstanceId[InstanceMemory];
        private readonly int[] _closeCallCounts = new int[InstanceMemory];
        private int _closeCallWrite;
        private long _closeCallCooldownUntil = -1;

        // dodge follow-up and light chain bookkeeping
        private long _cleanDodgeTick = -1;
        private bool _dodgeFollowUpGranted;
        private bool _chainActive;
        private bool _chainDamaged;
        private int _chainLandedMask;

        public PlayerResources(PlayerBaselineDefinition baseline, CombatRulesDefinition rules, IPresentationEventPublisher publisher, CombatantId owner)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            _baseline = baseline;
            _rules = rules;
            _publisher = publisher;
            _owner = owner;
            _health = baseline.MaxHealth;
            _stamina = baseline.MaxStamina;
            _toll = 0f;
            _phials = baseline.Phials;
        }

        public float Health => _health;
        public float MaxHealth => _baseline.MaxHealth;
        public float Stamina => _stamina;
        public float MaxStamina => _baseline.MaxStamina;
        public float Toll => _toll;
        public float MaxToll => _baseline.MaxToll;
        public int Phials => _phials;
        public bool IsDead => _dead;
        public bool IsExhausted => _exhaustedUntil > _now;
        /// <summary>Set by the state machine each tick; selects the guarded regen rate.</summary>
        public bool IsGuarding { get; set; }
        /// <summary>Practice mode: no passive Toll decay (spec §12.8).</summary>
        public bool IsPractice { get; set; }
        /// <summary>Victory/Intro freeze: no Toll gain or decay.</summary>
        public bool TollFrozen { get { return _tollFrozen; } set { _tollFrozen = value; } }
        public long CleanDodgeTick => _cleanDodgeTick;
        public bool ChainActive => _chainActive;

        // ---------------------------------------------------------------- tick

        /// <summary>Driver phase Resources: stamina regen after the delay (30/s, 10/s guarding, exhaustion delay at 0), Toll decay after passivity.</summary>
        public void Tick(long tick)
        {
            _now = tick;
            if (_dead) return;
            if (_stamina < _baseline.MaxStamina && tick >= _regenBlockedUntil && tick >= _exhaustedUntil)
            {
                float rate = IsGuarding ? _baseline.GuardedStaminaRegen : _baseline.StaminaRegen;
                float before = _stamina;
                _stamina += rate * Sim.FixedDelta;
                if (_stamina > _baseline.MaxStamina) _stamina = _baseline.MaxStamina;
                if (_stamina != before) _publisher.Publish(new StaminaChanged(tick, _owner, before, _stamina, StaminaSource.Regen, false));
            }
            if (!IsPractice && !_tollFrozen && _toll > _baseline.TollFloor && tick - _lastTollActivityTick >= _baseline.TollDecayDelayTicks)
            {
                float before = _toll;
                _toll -= _baseline.TollDecayPerSecond * Sim.FixedDelta;
                if (_toll < _baseline.TollFloor) _toll = _baseline.TollFloor;
                if (_toll != before) _publisher.Publish(new TollChanged(tick, before, _toll, TollSource.Decay, ThresholdCrossed(before, _toll)));
            }
        }

        // ---------------------------------------------------------------- stamina

        /// <summary>Souls rule (A3 §1.2): accepted while stamina &gt; 0; the cost is deducted and clamped at 0; reaching 0 starts the exhaustion delay.</summary>
        public bool TrySpend(float cost, long tick)
        {
            if (_dead || _stamina <= 0f) return false;
            float before = _stamina;
            _stamina -= cost;
            bool exhausted = false;
            if (_stamina <= 0f)
            {
                _stamina = 0f;
                _exhaustedUntil = tick + _baseline.ExhaustionDelayTicks;
                exhausted = true;
            }
            _regenBlockedUntil = tick + _baseline.RegenDelayTicks;
            _lastTollActivityTick = tick;
            _publisher.Publish(new StaminaChanged(tick, _owner, before, _stamina, StaminaSource.Action, exhausted));
            return true;
        }

        /// <summary>Guard-hit stamina damage (resolver). Clamped at 0 (the resolver then calls GuardBreak).</summary>
        public void ApplyStaminaDamage(float amount, long tick)
        {
            if (amount <= 0f) return;
            float before = _stamina;
            _stamina -= amount;
            bool exhausted = false;
            if (_stamina <= 0f)
            {
                _stamina = 0f;
                _exhaustedUntil = tick + _baseline.ExhaustionDelayTicks;
                exhausted = true;
            }
            _regenBlockedUntil = tick + _baseline.RegenDelayTicks;
            _publisher.Publish(new StaminaChanged(tick, _owner, before, _stamina, StaminaSource.GuardHit, exhausted));
        }

        // ---------------------------------------------------------------- health

        /// <summary>Resolver only. The player has no phase floors: applied = min(amount, health).</summary>
        public DamageResult ApplyHealthDamage(float amount, in HitContext ctx)
        {
            if (_dead) return DamageResult.Refused(DamageReason.Dead);
            if (amount <= 0f) return new DamageResult(0f, 0f, 0f, DamageReason.Ok, ctx.HurtboxIndex);
            float before = _health;
            float applied = amount > _health ? _health : amount;
            _health -= applied;
            _chainDamaged = true;
            _publisher.Publish(new HealthChanged(ctx.Tick, _owner, before, _health, HealthSource.Hit));
            return new DamageResult(applied, 0f, 0f, DamageReason.Ok, ctx.HurtboxIndex);
        }

        public void Heal(float amount, long tick, HealthSource source)
        {
            if (_dead || amount <= 0f) return;
            float before = _health;
            _health += amount;
            if (_health > _baseline.MaxHealth) _health = _baseline.MaxHealth;
            if (_health != before) _publisher.Publish(new HealthChanged(tick, _owner, before, _health, source));
        }

        /// <summary>Phial application event (0.78 s): consumes the charge and heals. False when no charge is left.</summary>
        public bool ApplyPhial(long tick)
        {
            if (_phials <= 0) return false;
            _phials--;
            Heal(_baseline.PhialHeal, tick, HealthSource.Phial);
            return true;
        }

        public void MarkDead()
        {
            _dead = true;
        }

        // ---------------------------------------------------------------- Toll

        public bool CanAffordArt => _toll >= _baseline.MaxToll - 1e-4f;

        /// <summary>Weapon Art: costs all 100 (spec §12.8). False (refused) below full.</summary>
        public bool TryConsumeToll(float cost, long tick)
        {
            if (_toll + 1e-4f < cost) return false;
            float before = _toll;
            _toll = 0f;
            _lastTollActivityTick = tick;
            _publisher.Publish(new TollChanged(tick, before, _toll, TollSource.WeaponArt, 0));
            return true;
        }

        private float Gain(float amount, TollSource source, long tick)
        {
            if (_dead || _tollFrozen || amount <= 0f) return 0f;
            float before = _toll;
            _toll += amount;
            if (_toll > _baseline.MaxToll) _toll = _baseline.MaxToll;
            _lastTollActivityTick = tick;
            float granted = _toll - before;
            if (granted > 0f) _publisher.Publish(new TollChanged(tick, before, _toll, source, ThresholdCrossed(before, _toll)));
            return granted;
        }

        private static int ThresholdCrossed(float before, float after)
        {
            if (after > before)
            {
                if (before < 100f && after >= 100f) return 100;
                if (before < 75f && after >= 75f) return 75;
                if (before < 50f && after >= 50f) return 50;
                if (before < 25f && after >= 25f) return 25;
            }
            else
            {
                if (before >= 100f && after < 100f) return 100;
                if (before >= 75f && after < 75f) return 75;
                if (before >= 50f && after < 50f) return 50;
                if (before >= 25f && after < 25f) return 25;
            }
            return 0;
        }

        private static bool Remember(AttackInstanceId[] ring, ref int write, AttackInstanceId id)
        {
            for (int i = 0; i < ring.Length; i++) if (ring[i] == id) return false;
            ring[write] = id;
            write = (write + 1) % ring.Length;
            return true;
        }

        public float OnPerfectGuard(InterruptClass severity, AttackInstanceId instance, long tick)
        {
            if (!Remember(_perfectGuardInstances, ref _perfectGuardWrite, instance)) return 0f;
            return Gain(_rules.PerfectGuardToll(severity), TollSource.PerfectGuard, tick);
        }

        public float OnBreakCaused(AttackInstanceId byInstance, long tick)
        {
            return Gain(_rules.TollOnBreak, TollSource.Break, tick);
        }

        public float OnCloseCall(AttackInstanceId instance, long tick)
        {
            if (tick < _closeCallCooldownUntil) return 0f;
            int slot = -1;
            for (int i = 0; i < InstanceMemory; i++) if (_closeCallInstances[i] == instance) { slot = i; break; }
            if (slot < 0)
            {
                slot = _closeCallWrite;
                _closeCallWrite = (_closeCallWrite + 1) % InstanceMemory;
                _closeCallInstances[slot] = instance;
                _closeCallCounts[slot] = 0;
            }
            if (_closeCallCounts[slot] >= _rules.CloseCallMaxPerInstance) return 0f;
            _closeCallCounts[slot]++;
            _closeCallCooldownUntil = tick + _rules.CloseCallCooldownTicks;
            return Gain(_rules.TollCloseCall, TollSource.CloseCall, tick);
        }

        public float OnOwnHitLanded(AttackDefinition attack, AttackInstanceId instance, bool targetInRecoveryOrStagger, long tick)
        {
            float granted = 0f;
            if (_cleanDodgeTick >= 0 && !_dodgeFollowUpGranted && tick - _cleanDodgeTick <= _rules.DodgeFollowUpWindowTicks)
            {
                _dodgeFollowUpGranted = true;
                granted += Gain(_rules.TollDodgeFollowUp, TollSource.DodgeFollowUp, tick);
            }
            if (targetInRecoveryOrStagger && (attack.Category == AttackCategory.Heavy || attack.Category == AttackCategory.ChargedHeavy) &&
                Remember(_recoveryHeavyInstances, ref _recoveryHeavyWrite, instance))
            {
                granted += Gain(_rules.TollRecoveryHeavy, TollSource.RecoveryHeavy, tick);
            }
            if (_chainActive)
            {
                if (attack.Category == AttackCategory.Light1) _chainLandedMask |= 1;
                else if (attack.Category == AttackCategory.Light2) _chainLandedMask |= 2;
                else if (attack.Category == AttackCategory.Light3) _chainLandedMask |= 4;
            }
            return granted;
        }

        public void OnCleanDodge(AttackInstanceId instance, long tick)
        {
            _cleanDodgeTick = tick;
            _dodgeFollowUpGranted = false;
        }

        // ---------------------------------------------------------------- state-machine hooks

        /// <summary>Light1 accepted: a new chain starts (Toll +8 when L1→L3 all land with no damage taken, spec §12.8).</summary>
        public void NoteChainStarted()
        {
            _chainActive = true;
            _chainDamaged = false;
            _chainLandedMask = 0;
        }

        public void NoteChainBroken()
        {
            _chainActive = false;
        }

        /// <summary>Light3 recovery ended: grant the full-chain Toll when eligible.</summary>
        public float NoteChainCompleted(long tick)
        {
            bool eligible = _chainActive && !_chainDamaged && _chainLandedMask == 7;
            _chainActive = false;
            return eligible ? Gain(_rules.TollLightChain, TollSource.LightChain, tick) : 0f;
        }

        /// <summary>Any accepted attack counts as activity for the passivity decay timer.</summary>
        public void NoteActivity(long tick)
        {
            _lastTollActivityTick = tick;
        }

        /// <summary>Death: Toll resets to 0 (spec §12.8).</summary>
        public void OnDeath(long tick)
        {
            if (_toll > 0f)
            {
                float before = _toll;
                _toll = 0f;
                _publisher.Publish(new TollChanged(tick, before, 0f, TollSource.Death, ThresholdCrossed(before, 0f)));
            }
        }

        /// <summary>Retry / scenario: full health and stamina, Toll 0, all Phials, alive.</summary>
        public void ResetForAttempt(long tick)
        {
            _dead = false;
            float hb = _health, sb = _stamina, tb = _toll;
            _health = _baseline.MaxHealth;
            _stamina = _baseline.MaxStamina;
            _toll = 0f;
            _phials = _baseline.Phials;
            _regenBlockedUntil = -1;
            _exhaustedUntil = -1;
            _lastTollActivityTick = tick;
            _cleanDodgeTick = -1;
            _dodgeFollowUpGranted = false;
            _chainActive = false;
            _closeCallCooldownUntil = -1;
            for (int i = 0; i < InstanceMemory; i++)
            {
                _perfectGuardInstances[i] = AttackInstanceId.None;
                _recoveryHeavyInstances[i] = AttackInstanceId.None;
                _closeCallInstances[i] = AttackInstanceId.None;
                _closeCallCounts[i] = 0;
            }
            _publisher.Publish(new HealthChanged(tick, _owner, hb, _health, HealthSource.Reset));
            _publisher.Publish(new StaminaChanged(tick, _owner, sb, _stamina, StaminaSource.Reset, false));
            _publisher.Publish(new TollChanged(tick, tb, 0f, TollSource.Death, ThresholdCrossed(tb, 0f)));
        }

        /// <summary>
        /// Scenario setup (ScenarioPlayer block): seeds the starting pools and publishes all three *Changed events with Reset-style
        /// sources (HealthSource.Reset, StaminaSource.Reset, TollSource.Practice: standardized Practice pools; Contracts has no
        /// TollSource.Reset yet) so the HUD, audio and the capture ledger see the seeded values (critic cycle 1 defect 4).
        /// Regen/exhaustion timers are cleared: a seeded pool is a fresh state. Toll threshold crossings are reported honestly.
        /// </summary>
        public void SetPools(float health, float stamina, float toll, int phials, long tick)
        {
            float hb = _health, sb = _stamina, tb = _toll;
            _health = Clamp(health, 0f, _baseline.MaxHealth);
            _stamina = Clamp(stamina, 0f, _baseline.MaxStamina);
            _toll = Clamp(toll, 0f, _baseline.MaxToll);
            _phials = phials < 0 ? 0 : phials;
            _dead = _health <= 0f;
            _now = tick;
            _lastTollActivityTick = tick;
            _regenBlockedUntil = -1;
            _exhaustedUntil = -1;
            _publisher.Publish(new HealthChanged(tick, _owner, hb, _health, HealthSource.Reset));
            _publisher.Publish(new StaminaChanged(tick, _owner, sb, _stamina, StaminaSource.Reset, false));
            _publisher.Publish(new TollChanged(tick, tb, _toll, TollSource.Practice, ThresholdCrossed(tb, _toll)));
        }

        private static float Clamp(float v, float lo, float hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }
}
