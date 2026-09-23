// Bellwrought.Presentation — the HUD that recedes (Wave H, lane H2 / SOULSLIKE_SPEC §5.6, §7).
//
// WHAT SHIPPED: no CanvasGroup and no alpha anywhere in the project. 5.49% of the frame was HUD at all times, 9.28% at
// worst (AUDIT_atmosphere). Every panel was drawn at full strength whether the player was fighting, walking the
// cloister or watching a phase transition the camera had already declared `uiVisible = false` for
// (CameraModes.cs:136,193,209,220 — a field with no consumer in the project).
//
// WHAT THIS IS NOT: a mid-fight fade. DS3 does not fade its HUD during a boss fight, and a bar that dims while the
// player is reading it is a defect, not atmosphere. The rule here is the narrow, safe one: the HUD is at FULL strength
// the instant anything happens and for two seconds afterwards, and it recedes only when the game has genuinely gone
// quiet. Mid-fight it never recedes, because a boss fight publishes state changes continuously.
//
// THE THREE NUMBERS
//   QuietTicks 120 = HudView.WeaponLabelTicks, the HUD's OWN authored answer to "how long does a HUD element stay up
//                    after the thing that caused it" (2 s of combat time). Reused rather than reinvented.
//   DimAlpha  0.30 = the HUD's own authored dim-to-lit ratio. HudView ships phialEmpty (0.25, 0.24, 0.22) against
//                    phialFull (0.85, 0.80, 0.70) — channel ratios 0.294 / 0.300 / 0.314. The palette already knows
//                    what "present but not shouting" looks like in this HUD; this is that number.
//   FadeTicks   30 = 0.50 s. CHOSEN, and the only chosen number in this file. It applies to the way OUT only: the way
//                    back IN is instantaneous, because a HUD that eases in is a HUD that is late.
//
// Pure C#, ticks only, no UnityEngine.Object — EditMode drives it directly.
namespace Bellwrought.Presentation
{
    /// <summary>What the HUD is being asked to do this frame.</summary>
    public enum HudPresenceState : byte
    {
        /// <summary>Something is happening, or happened inside the quiet window: full strength.</summary>
        Present = 0,
        /// <summary>Nothing has happened for the quiet window: receded to the authored dim.</summary>
        Receded = 1,
        /// <summary>The frame belongs to something else (a phase transition): out of the way entirely.</summary>
        Hidden = 2,
    }

    public sealed class HudPresence
    {
        /// <summary>HudView.WeaponLabelTicks — the HUD's own "how long does a thing stay up" (2 s of combat time).</summary>
        public const int DefaultQuietTicks = 120;
        /// <summary>phialEmpty / phialFull, the HUD palette's own dim-to-lit ratio (0.294 / 0.300 / 0.314).</summary>
        public const float DimAlpha = 0.30f;
        /// <summary>0.50 s. Chosen. Applies to the way out only.</summary>
        public const int DefaultFadeTicks = 30;

        private readonly int _quietTicks;
        private readonly int _fadeTicks;

        private int _lastVersion = int.MinValue;
        private long _lastActivityTick = long.MinValue;
        private float _alpha = 1f;
        private float _fadeFrom = 1f;
        private float _fadeTarget = 1f;
        private long _fadeStartTick = long.MinValue;

        public HudPresence() : this(DefaultQuietTicks, DefaultFadeTicks) { }

        public HudPresence(int quietTicks, int fadeTicks)
        {
            _quietTicks = quietTicks > 0 ? quietTicks : DefaultQuietTicks;
            _fadeTicks = fadeTicks > 0 ? fadeTicks : DefaultFadeTicks;
        }

        public float Alpha => _alpha;
        public HudPresenceState State { get; private set; } = HudPresenceState.Present;
        public int QuietTicks => _quietTicks;
        public int FadeTicks => _fadeTicks;
        /// <summary>Ticks since the last thing that counted as activity; long.MaxValue before the first.</summary>
        public long QuietFor(long tick) => _lastActivityTick == long.MinValue ? long.MaxValue : tick - _lastActivityTick;

        public void Reset()
        {
            _lastVersion = int.MinValue;
            _lastActivityTick = long.MinValue;
            _alpha = 1f;
            _fadeFrom = 1f;
            _fadeTarget = 1f;
            _fadeStartTick = long.MinValue;
            State = HudPresenceState.Present;
        }

        /// <summary>
        /// One frame. <paramref name="version"/> is HudModel.Version — every event that changes anything the HUD draws
        /// moves it, so "the model moved" is the honest definition of activity and needs no second list of events.
        /// <paramref name="urgent"/> holds the HUD at full strength regardless of quiet (a punish window closing, a
        /// broken guard, a committed boss). <paramref name="hidden"/> takes it away entirely.
        /// </summary>
        public void Advance(long tick, int version, bool urgent, bool hidden)
        {
            bool moved = version != _lastVersion;
            _lastVersion = version;
            if (moved || urgent) _lastActivityTick = tick;

            float target;
            if (hidden) { State = HudPresenceState.Hidden; target = 0f; }
            else if (urgent || QuietFor(tick) < _quietTicks) { State = HudPresenceState.Present; target = 1f; }
            else { State = HudPresenceState.Receded; target = DimAlpha; }

            // In: instant. Out: eased across FadeTicks of COMBAT time, so the fade is identical at 30, 60 and 144 fps
            // even though this runs once per rendered frame (SHARED_CONTRACTS §2: UI timers count ticks, never Time.*).
            if (target >= _alpha)
            {
                _alpha = target;
                _fadeTarget = target;
                return;
            }
            if (target != _fadeTarget || _fadeStartTick == long.MinValue)
            {
                _fadeTarget = target;
                _fadeFrom = _alpha;
                _fadeStartTick = tick;
            }
            long into = tick - _fadeStartTick;
            float t = into <= 0 ? 0f : (into >= _fadeTicks ? 1f : into / (float)_fadeTicks);
            _alpha = _fadeFrom + (_fadeTarget - _fadeFrom) * t;
        }
    }
}
