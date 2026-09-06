// Bellwrought.Bosses — pure Break ("posture") math shared by BossHealth and the Practice Effigy (spec §12.7; BALANCE §4, §7).
// Ticks only; no UnityEngine. Rules: meter fills from Break damage; threshold → Break (one event), meter locked until the
// riposte window ends, then reset to 0; recovery (decay) begins recoveryDelay after the last Break damage while not locked;
// an external lock (phase transition, floored health, stagger) freezes intake (SHARED_CONTRACTS §5.2 "Break intake frozen
// while a phase floor is locked"); no chain-Break without completing the recovery (lockout).
namespace Bellwrought.Bosses
{
    public sealed class BreakMeterModel
    {
        private readonly BreakTuning _t;
        private float _meter;
        private bool _externalLock;
        private bool _lockout;
        private bool _inRiposte;
        private long _riposteStartTick;
        private long _lastBreakDamageTick;
        private int _breakCount;
        private bool _hasContributed;

        public BreakMeterModel(in BreakTuning tuning)
        {
            _t = tuning;
            Reset();
        }

        public BreakTuning Tuning => _t;
        public float Meter => _meter;
        public float Threshold => _t.Threshold;
        public float Fraction => _t.Threshold <= 0f ? 0f : _meter / _t.Threshold;
        /// <summary>External lock (transition / floor / stagger) or the post-Break lockout.</summary>
        public bool Locked => _externalLock || _lockout;
        public bool ExternalLock => _externalLock;
        public bool Lockout => _lockout;
        public bool InRiposte => _inRiposte;
        public long RiposteStartTick => _riposteStartTick;
        public long LastBreakDamageTick => _lastBreakDamageTick;
        public int BreakCount => _breakCount;
        /// <summary>True once the player contributed meaningful Break (spec §12.7: the meter becomes visible then).</summary>
        public bool HasContributed => _hasContributed;
        /// <summary>Ticks until recovery would start (0 when recovering or empty).</summary>
        public long RecoveryDelayRemaining(long tick)
        {
            if (_meter <= 0f || _lastBreakDamageTick == long.MinValue) return 0;
            long r = _t.RecoveryDelayTicks - (tick - _lastBreakDamageTick);
            return r < 0 ? 0 : r;
        }

        /// <summary>Apply Break damage. Returns the amount applied (0 when locked); <paramref name="crossed"/> is true exactly once per Break.</summary>
        public float Apply(float amount, long tick, out bool crossed)
        {
            crossed = false;
            if (amount <= 0f || Locked) return 0f;
            float room = _t.Threshold - _meter;
            float applied = amount < room ? amount : room;
            if (applied <= 0f) return 0f;
            _meter += applied;
            _lastBreakDamageTick = tick;
            _hasContributed = true;
            if (_meter >= _t.Threshold - 1e-4f)
            {
                _meter = _t.Threshold;
                _breakCount++;
                _lockout = true;      // no chain-Break until the riposte completes (spec §12.7)
                crossed = true;
            }
            return applied;
        }

        /// <summary>Per-tick recovery: after the delay without Break damage, the meter decays at the boss-specific rate. Returns true when the meter moved (presentation republishes it).</summary>
        public bool Tick(long tick)
        {
            if (Locked || _meter <= 0f) return false;
            if (tick - _lastBreakDamageTick < _t.RecoveryDelayTicks) return false;
            _meter -= _t.RecoveryPerTick;
            if (_meter < 0f) _meter = 0f;
            return true;
        }

        /// <summary>
        /// Scenario start state (ScenarioDefinition.boss.breakMeter): seed the meter below the threshold without a Break and re-arm the
        /// recovery delay from <paramref name="tick"/>. Values at or above the threshold clamp just under it (a scenario cannot start mid-Break).
        /// </summary>
        public void Seed(float meter, long tick)
        {
            if (meter < 0f) meter = 0f;
            float cap = _t.Threshold - 1e-3f;
            if (meter > cap) meter = cap < 0f ? 0f : cap;
            _meter = meter;
            _lastBreakDamageTick = meter > 0f ? tick : long.MinValue;
            _hasContributed = meter > 0f;
        }

        public void SetExternalLock(bool locked)
        {
            _externalLock = locked;
        }

        /// <summary>State machine: Stagger(Break) ended, the punish window opens.</summary>
        public void BeginRiposte(long tick)
        {
            _inRiposte = true;
            _riposteStartTick = tick;
        }

        /// <summary>State machine: RiposteWindow closed. Meter resets to 0 and the recovery-delay timer is re-armed (A4 §1.2).</summary>
        public void EndRiposte(long tick)
        {
            _inRiposte = false;
            _meter = 0f;
            _lockout = false;
            _lastBreakDamageTick = tick;
        }

        /// <summary>Health multiplier for head/shoulder weak points during the first part of the window (Morrowfang 1.15× / 1.4 s).</summary>
        public float WeakPointHealthMultiplier(long tick)
        {
            if (!_inRiposte) return 1f;
            return tick - _riposteStartTick < _t.RiposteWeakPointTicks ? _t.RiposteWeakPointHealthMultiplier : 1f;
        }

        /// <summary>Phase entry with BreakCarryPolicy.Reset (Odran): meter to 0, lockout kept if a Break is in flight.</summary>
        public void ResetMeter(long tick)
        {
            _meter = 0f;
            _lastBreakDamageTick = tick;
        }

        /// <summary>Encounter reset: everything back to construction state.</summary>
        public void Reset()
        {
            _meter = 0f;
            _externalLock = false;
            _lockout = false;
            _inRiposte = false;
            _riposteStartTick = long.MinValue;
            _lastBreakDamageTick = long.MinValue;
            _breakCount = 0;
            _hasContributed = false;
        }
    }
}
