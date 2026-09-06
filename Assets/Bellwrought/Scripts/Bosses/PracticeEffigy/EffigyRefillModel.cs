// Bellwrought.Bosses — pure idle-refill rule for the Practice Effigy (fix wave 2, critic cycle 1 defect 6 / P2 refill).
// Ticks only; no UnityEngine. The dummy refills its health only after a long idle so that what a Break bought stays on
// screen: the idle clock starts at the LATER of the last hit and the close of a riposte window, refill is refused while a
// Break is in flight (Stagger → RiposteWindow), and it is refused for a grace period after the window closes even if the
// last hit was long before. BALANCE proposal (B5 fix wave 2): refill 10 s, grace 3 s.
namespace Bellwrought.Bosses
{
    public sealed class EffigyRefillModel
    {
        private readonly int _refillAfterTicks;
        private readonly int _graceTicks;
        private long _lastHitTick;
        private long _windowCloseTick;
        private bool _windowOpen;

        public EffigyRefillModel(int refillAfterTicks, int graceTicks)
        {
            _refillAfterTicks = refillAfterTicks;
            _graceTicks = graceTicks < 0 ? 0 : graceTicks;
            Reset();
        }

        public int RefillAfterTicks => _refillAfterTicks;
        public int GraceTicks => _graceTicks;
        /// <summary>0 = never refill.</summary>
        public bool Enabled => _refillAfterTicks > 0;
        public bool WindowOpen => _windowOpen;
        public long LastHitTick => _lastHitTick;
        public long WindowCloseTick => _windowCloseTick;

        /// <summary>The tick the idle clock counts from: the later of the last hit and the last window close; long.MinValue when nothing happened yet.</summary>
        public long IdleSinceTick => _lastHitTick > _windowCloseTick ? _lastHitTick : _windowCloseTick;

        /// <summary>Any applied health or Break damage re-arms the idle clock.</summary>
        public void NoteHit(long tick)
        {
            if (tick > _lastHitTick) _lastHitTick = tick;
        }

        /// <summary>Break crossed: Stagger began. Refill is refused until the window closes plus the grace.</summary>
        public void NoteWindowOpened(long tick)
        {
            _windowOpen = true;
            if (tick > _lastHitTick) _lastHitTick = tick;
        }

        /// <summary>RiposteWindow closed (BreakEnded). The idle clock restarts here so the Break's payoff stays visible for the full refill delay.</summary>
        public void NoteWindowClosed(long tick)
        {
            _windowOpen = false;
            if (tick > _windowCloseTick) _windowCloseTick = tick;
        }

        /// <summary>True when the dummy should snap back to full health on this tick.</summary>
        public bool ShouldRefill(long tick, bool healthBelowMax)
        {
            if (!Enabled || !healthBelowMax || _windowOpen) return false;
            long since = IdleSinceTick;
            if (since == long.MinValue) return false;
            if (tick - since < _refillAfterTicks) return false;
            if (_windowCloseTick != long.MinValue && tick - _windowCloseTick < _graceTicks) return false;
            return true;
        }

        /// <summary>Ticks until a refill could happen (0 when due or disabled/idle-never-armed). Overlay/HUD countdown.</summary>
        public long TicksUntilRefill(long tick)
        {
            if (!Enabled) return 0;
            long since = IdleSinceTick;
            if (since == long.MinValue) return 0;
            long a = _refillAfterTicks - (tick - since);
            long b = _windowCloseTick == long.MinValue ? 0 : _graceTicks - (tick - _windowCloseTick);
            long r = a > b ? a : b;
            return r < 0 ? 0 : r;
        }

        /// <summary>Encounter reset / after a refill: nothing is armed until the next hit.</summary>
        public void Reset()
        {
            _lastHitTick = long.MinValue;
            _windowCloseTick = long.MinValue;
            _windowOpen = false;
        }
    }
}
