// Bellwrought.Core — the single owner of gameplay time (SHARED_CONTRACTS §1, §2; A3 §2.2, §3.7).
using System;

namespace Bellwrought.Core
{
    /// <summary>
    /// Authoritative 60 Hz combat clock. Pure C# (no UnityEngine.Time) so EditMode tests drive it directly.
    /// <see cref="SimulationDriver"/> owns the instance and feeds it real time once per rendered frame;
    /// everyone else reads it through <see cref="ICombatClock"/>. QA/Diagnostics control it through
    /// <see cref="ICombatClockControl"/>.
    /// <para>
    /// Hit-stop is tracked in <b>real</b> seconds: <see cref="ConsumeRealDelta"/> burns the frame's real delta
    /// into the remaining hit-stop first and only the remainder (scaled by the user rate) becomes combat time.
    /// Ticks, buffers, cooldowns and curves therefore freeze coherently while particles, audio tails and camera
    /// damping (Unity time) continue. Requests are capped at <see cref="Sim.MaxHitStopSeconds"/> and stack by max.
    /// </para>
    /// </summary>
    public sealed class CombatClock : ICombatClock, ICombatClockControl
    {
        /// <summary>A press is never back-dated by more than this (three ticks at 60 Hz; A3 §2.2).</summary>
        public const double MaxInputLagSeconds = 0.050;
        /// <summary>Upper bound for <see cref="SetRate"/> (Frame Lab fast-forward); the live game uses 1.</summary>
        public const float MaxRate = 4f;

        private long _tick;
        private float _userRate = 1f;
        private bool _paused;
        private ClockMode _mode = ClockMode.Realtime;
        private double _hitStopRemaining;
        private byte _hitStopSeverity;
        private long _hitStopStartTick = -1;
        private double _frameRealTime;
        private double _frameCombatNow;
        private float _frameRate = 1f;
        private readonly ICombatRng _rng; // boxed exactly once; interface calls mutate the box in place
        private Action<int> _stepper;

        /// <inheritdoc />
        public event Action<long> OnTick;

        public CombatClock(uint seed = 1u)
        {
            _rng = new XorShift128(seed);
        }

        public long Tick => _tick;
        public double Now => _tick * Sim.FixedDeltaD;
        /// <summary>Effective rate: 0 while paused or hit-stopped, else the user rate (1 live; 0.5 / 0.25 in the Frame Lab).</summary>
        public float Rate => (_paused || _hitStopRemaining > 0.0) ? 0f : _userRate;
        /// <summary>The rate set by <see cref="SetRate"/>, ignoring pause and hit-stop.</summary>
        public float UserRate => _userRate;
        public bool IsHitStopped => _hitStopRemaining > 0.0;
        public bool IsPaused => _paused;
        public ClockMode Mode => _mode;
        public int HitStopTicksRemaining => _hitStopRemaining <= 0.0 ? 0 : (int)Math.Ceiling(_hitStopRemaining * Sim.TickHz - 1e-9);
        public double HitStopSecondsRemaining => _hitStopRemaining;
        public byte HitStopSeverity => _hitStopSeverity;
        /// <summary>Tick at which the current (or last) hit-stop began; -1 when none has happened.</summary>
        public long HitStopStartTick => _hitStopStartTick;
        public ICombatRng Rng => _rng;
        /// <summary>Real time recorded by <see cref="BeginFrame"/> for the current rendered frame.</summary>
        public double FrameRealTime => _frameRealTime;

        public int TicksFromSeconds(float seconds) => Sim.TicksFromSeconds(seconds);

        /// <summary>
        /// A3 §2.2: <c>lag = clamp(frameRealTime − t_in, 0, 0.050)</c>; <c>pressCombat = frameNow − lag × frameRate</c>;
        /// <c>pressTick = floor(pressCombat × 60)</c>. Uses the snapshot taken by <see cref="BeginFrame"/> so every
        /// intent converted during one rendered frame sees the same frame-start clock, even when the frame steps
        /// several ticks. During hit-stop (rate 0) presses are stamped at the frozen tick.
        /// </summary>
        public long InputTimestampToTick(double realTimeSeconds, out float subTick)
        {
            double lag = _frameRealTime - realTimeSeconds;
            if (lag < 0.0) lag = 0.0;
            else if (lag > MaxInputLagSeconds) lag = MaxInputLagSeconds;
            double pressCombat = _frameCombatNow - lag * _frameRate;
            if (pressCombat < 0.0) pressCombat = 0.0;
            double tickF = pressCombat * Sim.TickHz;
            long tick = (long)Math.Floor(tickF + 1e-6);
            long frameTick = (long)Math.Round(_frameCombatNow * Sim.TickHz);
            if (tick > frameTick) tick = frameTick;
            if (tick < 0) tick = 0;
            double frac = tickF - tick;
            if (frac < 0.0) frac = 0.0;
            else if (frac >= 1.0) frac = 0.999999;
            subTick = (float)frac;
            return tick;
        }

        /// <inheritdoc />
        public void RequestHitStop(float seconds, byte severity)
        {
            if (seconds <= 0f) return;
            if (seconds > Sim.MaxHitStopSeconds) seconds = Sim.MaxHitStopSeconds;
            if (_hitStopRemaining <= 0.0)
            {
                _hitStopStartTick = _tick;
                _hitStopSeverity = severity;
            }
            else if (severity > _hitStopSeverity)
            {
                _hitStopSeverity = severity;
            }
            if (seconds > _hitStopRemaining) _hitStopRemaining = seconds; // stack by max, never by sum
        }

        // ---------------------------------------------------------------- driver surface

        /// <summary>Driver only: called once per rendered frame before stepping. Snapshots real time, Now and Rate for timestamp conversion.</summary>
        public void BeginFrame(double realTimeSeconds)
        {
            _frameRealTime = realTimeSeconds;
            _frameCombatNow = Now;
            _frameRate = Rate;
        }

        /// <summary>
        /// Driver only: hands the clock the frame's (already clamped) real delta. Burns hit-stop first, then returns
        /// the combat seconds to accumulate (<c>remaining × userRate</c>, 0 while paused). Pause also freezes hit-stop.
        /// </summary>
        public double ConsumeRealDelta(double realDelta)
        {
            if (realDelta <= 0.0 || _paused) return 0.0;
            double remaining = realDelta;
            if (_hitStopRemaining > 0.0)
            {
                double burn = _hitStopRemaining < remaining ? _hitStopRemaining : remaining;
                _hitStopRemaining -= burn;
                remaining -= burn;
                if (_hitStopRemaining <= 1e-9)
                {
                    _hitStopRemaining = 0.0;
                    _hitStopSeverity = 0;
                }
            }
            if (remaining <= 0.0) return 0.0;
            return remaining * _userRate;
        }

        /// <summary>Driver only: advances the tick counter; authoritative systems then run at the new tick.</summary>
        public void BeginTick()
        {
            _tick++;
        }

        /// <summary>Driver only: raised after every authoritative system advanced and the event bus flushed.</summary>
        public void EndTick()
        {
            Action<long> handler = OnTick;
            if (handler != null) handler(_tick);
        }

        /// <summary>Driver only: routes <see cref="Step"/> through the driver so stepped ticks run every system.</summary>
        public void AttachStepper(Action<int> stepper)
        {
            _stepper = stepper;
        }

        /// <summary>GameFlow / driver: pause = Rate 0 (plus Time.timeScale = 0 as secondary safety, applied by the driver).</summary>
        public void SetPaused(bool paused)
        {
            _paused = paused;
        }

        /// <summary>Scenario reset: tick 0, hit-stop cleared, RNG reseeded. Mode, rate and pause are kept.</summary>
        public void Reset(uint seed)
        {
            _tick = 0;
            _hitStopRemaining = 0.0;
            _hitStopSeverity = 0;
            _hitStopStartTick = -1;
            _frameCombatNow = 0.0;
            _rng.Reseed(seed);
        }

        // ---------------------------------------------------------------- ICombatClockControl (QA only)

        public void SetMode(ClockMode mode)
        {
            _mode = mode;
        }

        public void SetRate(float rate)
        {
            if (rate < 0f || float.IsNaN(rate)) rate = 0f;
            if (rate > MaxRate) rate = MaxRate;
            _userRate = rate;
        }

        /// <summary>Advance exactly N ticks through the driver (every system runs); without a driver only the counter and OnTick advance.</summary>
        public void Step(int ticks)
        {
            if (ticks <= 0) return;
            if (_stepper != null)
            {
                _stepper(ticks);
                return;
            }
            for (int i = 0; i < ticks; i++)
            {
                BeginTick();
                EndTick();
            }
        }
    }
}
