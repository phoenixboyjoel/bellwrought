// Bellwrought.Presentation — the lagging damage bar (Wave H, lane H2 / SOULSLIKE_SPEC §5.5).
//
// WHAT SHIPPED: `HudView.SetFill` wrote `Image.fillAmount` directly. One Image, one number, no chip bar, no ghost bar,
// no tween, no colour flash — the boss's health bar was the only channel in the game that read real damage, and it
// spent that information on an instantaneous jump of a thin strip at the top of the screen (AUDIT_hit_feedback §2,
// row 5a). A 20-damage jab and a 96-damage maul charge both moved it once, in one frame, silently.
//
// WHAT THIS IS: the genre's cheapest weight device. The live bar still snaps — the damage must read on the frame it
// happened — and a second bar is left behind at the OLD value, holds, and then drains down to meet it. The size of the
// blow becomes a duration and a distance travelled, not a single-frame delta nobody's eye can integrate.
//
// It is DS3's KNOCKBACK_PARAM_ST shape a third time (the victim's animation envelope and the boss knockback are the
// other two): a HOLD, then a DECAY. Both numbers are measured off shipped assets rather than chosen:
//
//   HoldTicks  19 = the authored length of the victim's own acknowledgement, morrowfang_hurt_front/left/right
//                   (Art/Generated/Bosses/morrowfang/clips.json). The trail stands still for exactly as long as the
//                   boss is visibly reacting to the hit.
//   DrainTicks 27 = 0.45 s, the measured length of the impact surface clips (impact_flesh/brass/iron_v1.wav, 0.450 s —
//                   AUDIT_hit_feedback §2 row 1a). The trail stops moving as the hit stops sounding.
//
// Pure C#: no UnityEngine.Object, no Time.*, ticks only (SHARED_CONTRACTS §2). HudView owns one of these per bar and
// EditMode drives it directly.
using System;

namespace Bellwrought.Presentation
{
    public sealed class HudBarAnimator
    {
        /// <summary>morrowfang_hurt_front/left/right, 19 ticks: as long as the victim is visibly acknowledging the hit.</summary>
        public const int DefaultHoldTicks = 19;
        /// <summary>0.450 s = 27 ticks: the measured length of the impact surface clips.</summary>
        public const int DefaultDrainTicks = 27;

        private readonly int _holdTicks;
        private readonly int _drainTicks;

        private float _fill = 1f;
        private float _chip = 1f;
        private float _drainFrom = 1f;
        private long _holdUntilTick = long.MinValue;
        private bool _draining;

        public HudBarAnimator() : this(DefaultHoldTicks, DefaultDrainTicks) { }

        public HudBarAnimator(int holdTicks, int drainTicks)
        {
            _holdTicks = holdTicks > 0 ? holdTicks : DefaultHoldTicks;
            _drainTicks = drainTicks > 0 ? drainTicks : DefaultDrainTicks;
        }

        /// <summary>The live value. Always exactly the model's: damage reads on the frame it lands.</summary>
        public float Fill => _fill;
        /// <summary>The lagging trail. Equal to <see cref="Fill"/> when nothing is owed.</summary>
        public float Chip => _chip;
        /// <summary>True while a trail is visible — i.e. while the bar is still telling the player about a hit.</summary>
        public bool ChipVisible => _chip - _fill > 0.0005f;
        public int HoldTicks => _holdTicks;
        public int DrainTicks => _drainTicks;

        /// <summary>Snap both bars (bind, retry-in-place, phase reset).</summary>
        public void Reset(float value)
        {
            _fill = Clamp01(value);
            _chip = _fill;
            _drainFrom = _fill;
            _holdUntilTick = long.MinValue;
            _draining = false;
        }

        /// <summary>
        /// The model moved. A DROP leaves the trail where it was and re-arms the hold — a second hit inside the window
        /// extends the trail rather than restarting it from the new value, so a chain reads as one long debt and not as
        /// a flicker. A RISE (heal, reset, a new phase) takes the trail with it; there is nothing owed upward.
        /// </summary>
        public void Set(float value, long tick)
        {
            float next = Clamp01(value);
            if (next >= _fill - 1e-6f)
            {
                _fill = next;
                if (_chip <= _fill + 1e-6f)
                {
                    _chip = _fill;
                    _drainFrom = _fill;
                    _draining = false;
                    _holdUntilTick = long.MinValue;
                }
                return;
            }
            _fill = next;
            if (_chip < _fill) _chip = _fill;
            _drainFrom = _chip;
            _holdUntilTick = tick + _holdTicks;
            _draining = true;
        }

        /// <summary>Advances the trail. Call every rendered frame with the combat tick; it is idempotent inside a tick.</summary>
        public void Advance(long tick)
        {
            if (!_draining) return;
            if (tick < _holdUntilTick) { _chip = _drainFrom; return; }
            long into = tick - _holdUntilTick;
            if (into >= _drainTicks)
            {
                _chip = _fill;
                _drainFrom = _fill;
                _draining = false;
                return;
            }
            float t = into / (float)_drainTicks;
            _chip = _drainFrom + (_fill - _drainFrom) * t;
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v)) return 0f;
            if (v < 0f) return 0f;
            return v > 1f ? 1f : v;
        }

        /// <summary>Ticks the trail will still be visible after <paramref name="tick"/>; 0 when nothing is owed. For tests.</summary>
        public int TicksRemaining(long tick)
        {
            if (!_draining) return 0;
            long end = _holdUntilTick + _drainTicks;
            long left = end - tick;
            return left > 0 ? (int)Math.Min(left, int.MaxValue) : 0;
        }
    }
}
