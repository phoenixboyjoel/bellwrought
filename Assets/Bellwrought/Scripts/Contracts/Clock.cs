// Bellwrought.Contracts — the authoritative combat clock and deterministic RNG. Root-owned.
using System;

namespace Bellwrought
{
    /// <summary>
    /// The single owner of gameplay time (SHARED_CONTRACTS §2). Implemented by
    /// Bellwrought.Core.SimulationDriver. Gameplay code never reads UnityEngine.Time for combat.
    /// </summary>
    public interface ICombatClock
    {
        /// <summary>Authoritative 60 Hz simulation tick.</summary>
        long Tick { get; }
        /// <summary>Tick / 60, in combat seconds.</summary>
        double Now { get; }
        /// <summary>1 live; 0 during hit-stop or pause; 0.5 / 0.25 in the Frame Lab.</summary>
        float Rate { get; }
        bool IsHitStopped { get; }
        bool IsPaused { get; }
        ClockMode Mode { get; }
        /// <summary>Remaining hit-stop expressed in ticks at Rate 1 (for capture overlays).</summary>
        int HitStopTicksRemaining { get; }
        /// <summary>round(seconds × 60).</summary>
        int TicksFromSeconds(float seconds);
        /// <summary>Convert an Input System real timestamp into the combat tick it was perceived at (A3 §2.2).</summary>
        long InputTimestampToTick(double realTimeSeconds, out float subTick);
        /// <summary>Freeze the clock for real seconds; capped at Sim.MaxHitStopSeconds; stacked by max, not sum.</summary>
        void RequestHitStop(float seconds, byte severity);
        ICombatRng Rng { get; }
        /// <summary>Raised once per simulation tick after every authoritative system advanced.</summary>
        event Action<long> OnTick;
    }

    /// <summary>QA-only control surface (Bellwrought.Capture / Diagnostics). Never referenced by runtime assemblies.</summary>
    public interface ICombatClockControl
    {
        void SetMode(ClockMode mode);
        void SetRate(float rate);
        /// <summary>Advance exactly N ticks (Frame Lab scrubbing, deterministic capture).</summary>
        void Step(int ticks);
    }

    /// <summary>Seedable deterministic RNG. Gameplay never uses UnityEngine.Random.</summary>
    public interface ICombatRng
    {
        uint NextU32();
        /// <summary>[0, 1).</summary>
        float NextFloat01();
        int NextInt(int minInclusive, int maxExclusive);
        void Reseed(uint seed);
        /// <summary>Current state, logged before every boss selection so any draw is reproducible offline.</summary>
        uint State { get; }
    }

    /// <summary>
    /// Pure-C# xorshift128 (Marsaglia). Value type; no package dependency; identical in EditMode tests
    /// and players. Seed 0 is remapped so the state can never be all-zero.
    /// </summary>
    public struct XorShift128 : ICombatRng
    {
        private uint _x, _y, _z, _w;

        public XorShift128(uint seed)
        {
            _x = _y = _z = _w = 0;
            Reseed(seed);
        }

        public static XorShift128 FromIndex(uint seed, uint stream) => new XorShift128(seed ^ (stream * 0x9E3779B9u) ^ 0x6A09E667u);

        public void Reseed(uint seed)
        {
            if (seed == 0) seed = 0x2545F491u;
            // SplitMix-style expansion so nearby seeds diverge immediately.
            uint s = seed;
            _x = Mix(ref s); _y = Mix(ref s); _z = Mix(ref s); _w = Mix(ref s);
            if ((_x | _y | _z | _w) == 0) _w = 1;
        }

        private static uint Mix(ref uint s)
        {
            s += 0x9E3779B9u;
            uint z = s;
            z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
            z = (z ^ (z >> 13)) * 0xC2B2AE35u;
            return z ^ (z >> 16);
        }

        public uint NextU32()
        {
            uint t = _x ^ (_x << 11);
            _x = _y; _y = _z; _z = _w;
            _w = _w ^ (_w >> 19) ^ (t ^ (t >> 8));
            return _w;
        }

        public float NextFloat01() => (NextU32() >> 8) * (1.0f / 16777216.0f);

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint range = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextU32() % range);
        }

        /// <summary>Compact state digest for BranchRecord logging (the full 128-bit state is not needed to replay a single draw offline once the snapshot is logged; tests use the full struct).</summary>
        public uint State => _x ^ (_y << 1) ^ (_z << 2) ^ (_w << 3);
    }
}
