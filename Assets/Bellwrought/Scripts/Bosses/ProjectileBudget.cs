// Bellwrought.Bosses — hostile projectile budget guard (spec §15.9: ordinary cap 90, Veyr peak 160; A4 §9 Reserve(count)).
// Caps come from BossBalanceDefinition (BALANCE-backed data), never from literals in this logic. One instance per encounter.
// Reservation precedes selection: a pattern is selectable only when its projectile count fits; spawns convert reservations
// into live projectiles; despawns release. Free = cap − (live + reserved).
using System;

namespace Bellwrought.Bosses
{
    public sealed class ProjectileBudget
    {
        private readonly int _normalCap;
        private readonly int _peakCap;
        private int _live;
        private int _reserved;
        private int _peakLive;
        private int _refusals;
        private int _nextProjectileId = 1;

        public ProjectileBudget(int normalCap, int peakCap)
        {
            if (normalCap < 0) throw new ArgumentOutOfRangeException(nameof(normalCap));
            if (peakCap < normalCap) throw new ArgumentException("peak cap must be ≥ normal cap", nameof(peakCap));
            _normalCap = normalCap;
            _peakCap = peakCap;
        }

        public static ProjectileBudget From(BossBalanceDefinition balance)
        {
            if (balance == null) return new ProjectileBudget(BossBalanceDefinition.Defaults.ProjectileNormalCap, BossBalanceDefinition.Defaults.ProjectilePeakCap);
            return new ProjectileBudget(balance.projectileNormalCap, balance.projectilePeakCap);
        }

        public int NormalCap => _normalCap;
        public int PeakCap => _peakCap;
        public int Live => _live;
        public int Reserved => _reserved;
        public int Committed => _live + _reserved;
        public int FreeNormal { get { int f = _normalCap - Committed; return f < 0 ? 0 : f; } }
        public int FreePeak { get { int f = _peakCap - Committed; return f < 0 ? 0 : f; } }
        /// <summary>Highest live count observed since the last reset (QA: veyr-projectile-peak asserts ≤ 160 / ≤ 90).</summary>
        public int PeakLive => _peakLive;
        public int Refusals => _refusals;

        /// <summary>Reserve slots for a pattern before it is selected. Peak reservations are allowed only for patterns flagged usesPeakBudget.</summary>
        public bool TryReserve(int count, bool usesPeakBudget)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (count == 0) return true;
            int cap = usesPeakBudget ? _peakCap : _normalCap;
            if (Committed + count > cap)
            {
                _refusals++;
                return false;
            }
            _reserved += count;
            return true;
        }

        /// <summary>A reserved projectile became live. Returns its id (per-encounter unique, 1-based). Throws when nothing was reserved (a caster bug, not a balance condition).</summary>
        public int OnSpawned()
        {
            if (_reserved <= 0) throw new InvalidOperationException("projectile spawned without a reservation");
            _reserved--;
            _live++;
            if (_live > _peakLive) _peakLive = _live;
            return _nextProjectileId++;
        }

        public void OnDespawned()
        {
            if (_live <= 0) throw new InvalidOperationException("despawn without a live projectile");
            _live--;
        }

        /// <summary>Pattern aborted / cancelled before spawning everything it reserved.</summary>
        public void CancelReservation(int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            _reserved -= count;
            if (_reserved < 0) _reserved = 0;
        }

        /// <summary>Encounter reset / boss death: every pooled projectile returns (A4 §9 "pool returns all on Death").</summary>
        public void Reset()
        {
            _live = 0;
            _reserved = 0;
            _peakLive = 0;
            _refusals = 0;
            _nextProjectileId = 1;
        }
    }
}
