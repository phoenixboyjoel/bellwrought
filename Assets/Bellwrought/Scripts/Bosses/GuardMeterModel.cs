// Bellwrought.Bosses — boss-side guard meter (A4 GuardMeterModule; Avel 110 / Odran; Practice Effigy "guarding target").
// Player move classes deplete it per the D-009 root table (light 10, heavy 30, charged 45, shove 40, guard-counter 35);
// at 0 the owner enters Stagger(GuardBroken). Pure; ticks only.
namespace Bellwrought.Bosses
{
    public readonly struct GuardMeterTuning
    {
        public readonly float Max;
        public readonly float LightDamage;
        public readonly float HeavyDamage;
        public readonly float ChargedDamage;
        public readonly float ShoveDamage;
        public readonly float GuardCounterDamage;
        public readonly int GuardBreakStaggerTicks;
        public readonly int RegenDelayTicks;
        public readonly float RegenPerTick;

        public GuardMeterTuning(float max, float light, float heavy, float charged, float shove, float guardCounter, int guardBreakStaggerTicks, int regenDelayTicks, float regenPerTick)
        {
            Max = max; LightDamage = light; HeavyDamage = heavy; ChargedDamage = charged; ShoveDamage = shove; GuardCounterDamage = guardCounter;
            GuardBreakStaggerTicks = guardBreakStaggerTicks; RegenDelayTicks = regenDelayTicks; RegenPerTick = regenPerTick;
        }

        public float DamageFor(GuardDamageClass c)
        {
            switch (c)
            {
                case GuardDamageClass.Light: return LightDamage;
                case GuardDamageClass.Heavy: return HeavyDamage;
                case GuardDamageClass.Charged: return ChargedDamage;
                case GuardDamageClass.Shove: return ShoveDamage;
                case GuardDamageClass.GuardCounter: return GuardCounterDamage;
                default: return LightDamage;
            }
        }
    }

    public sealed class GuardMeterModel
    {
        private readonly GuardMeterTuning _t;
        private float _meter;
        private bool _broken;
        private long _brokenUntilTick;
        private long _lastDamageTick;
        private int _breakCount;

        public GuardMeterModel(in GuardMeterTuning tuning)
        {
            _t = tuning;
            Reset();
        }

        public GuardMeterTuning Tuning => _t;
        public float Meter => _meter;
        public float Max => _t.Max;
        public bool Broken => _broken;
        public long BrokenUntilTick => _brokenUntilTick;
        public int BreakCount => _breakCount;

        /// <summary>Apply one guarded player hit of the given class. Returns the meter damage applied; <paramref name="broke"/> true exactly once per guard break.</summary>
        public float ApplyClass(GuardDamageClass cls, long tick, out bool broke)
        {
            broke = false;
            if (_broken) return 0f;
            float dmg = _t.DamageFor(cls);
            if (dmg <= 0f) return 0f;
            float applied = dmg < _meter ? dmg : _meter;
            _meter -= applied;
            _lastDamageTick = tick;
            if (_meter <= 1e-4f)
            {
                _meter = 0f;
                _broken = true;
                _brokenUntilTick = tick + _t.GuardBreakStaggerTicks;
                _breakCount++;
                broke = true;
            }
            return applied;
        }

        /// <summary>Per tick: the guard-broken stagger ends (meter refilled) and, otherwise, the meter regenerates after the delay.</summary>
        public void Tick(long tick)
        {
            if (_broken)
            {
                if (tick >= _brokenUntilTick)
                {
                    _broken = false;
                    _meter = _t.Max;
                    _lastDamageTick = tick;
                }
                return;
            }
            if (_meter >= _t.Max || _t.RegenPerTick <= 0f) return;
            if (tick - _lastDamageTick < _t.RegenDelayTicks) return;
            _meter += _t.RegenPerTick;
            if (_meter > _t.Max) _meter = _t.Max;
        }

        public void Reset()
        {
            _meter = _t.Max;
            _broken = false;
            _brokenUntilTick = long.MinValue;
            _lastDamageTick = long.MinValue;
            _breakCount = 0;
        }
    }
}
