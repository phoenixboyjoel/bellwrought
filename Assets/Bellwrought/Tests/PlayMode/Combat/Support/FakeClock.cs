// Bellwrought.Tests.Combat.Support — pure-C# ICombatClock for EditMode tests (A3 §10.2 "FakeClock").
using System;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class FakeClock : ICombatClock
    {
        private long _tick;
        private readonly ICombatRng _rng;
        private float _hitStopSeconds;
        private int _hitStopRequests;

        public FakeClock(uint seed = 1u)
        {
            _rng = new XorShift128(seed);
        }

        public long Tick => _tick;
        public double Now => _tick * Sim.FixedDeltaD;
        public float Rate { get; set; } = 1f;
        public bool IsHitStopped => _hitStopSeconds > 0f;
        public bool IsPaused { get; set; }
        public ClockMode Mode { get; set; } = ClockMode.Realtime;
        public int HitStopTicksRemaining => (int)Math.Ceiling(_hitStopSeconds * Sim.TickHz - 1e-6);
        public ICombatRng Rng => _rng;
        public event Action<long> OnTick;

        /// <summary>Seconds of hit-stop requested so far (max-blended like the real clock).</summary>
        public float HitStopSeconds => _hitStopSeconds;
        public int HitStopRequests => _hitStopRequests;
        public byte LastHitStopSeverity { get; private set; }

        public int TicksFromSeconds(float seconds) => Sim.TicksFromSeconds(seconds);

        public long InputTimestampToTick(double realTimeSeconds, out float subTick)
        {
            subTick = 0f;
            return _tick;
        }

        public void RequestHitStop(float seconds, byte severity)
        {
            if (seconds <= 0f) return;
            _hitStopRequests++;
            if (seconds > Sim.MaxHitStopSeconds) seconds = Sim.MaxHitStopSeconds;
            if (seconds > _hitStopSeconds) _hitStopSeconds = seconds;
            if (severity > LastHitStopSeverity) LastHitStopSeverity = severity;
        }

        /// <summary>Advance one tick (the harness runs the phases between BeginTick and EndTick).</summary>
        public void BeginTick()
        {
            _tick++;
        }

        public void EndTick()
        {
            Action<long> h = OnTick;
            if (h != null) h(_tick);
        }

        /// <summary>Burns hit-stop in real seconds (the real driver does this before accumulating).</summary>
        public void BurnHitStop(float realSeconds)
        {
            _hitStopSeconds -= realSeconds;
            if (_hitStopSeconds < 0f) _hitStopSeconds = 0f;
        }

        public void ClearHitStop()
        {
            _hitStopSeconds = 0f;
        }

        public void Reset(uint seed)
        {
            _tick = 0;
            _hitStopSeconds = 0f;
            _hitStopRequests = 0;
            LastHitStopSeverity = 0;
            _rng.Reseed(seed);
        }
    }
}
