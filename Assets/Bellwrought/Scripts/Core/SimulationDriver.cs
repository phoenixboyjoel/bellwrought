// Bellwrought.Core — 60 Hz fixed-step accumulator stepped from Update (SHARED_CONTRACTS §1, §2; A3 §3.7).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// The one place UnityEngine.Time is read for gameplay. Each rendered frame:
    /// <code>
    /// realDt = min(unscaledDeltaTime, Sim.MaxRealDelta)        // 0.100 s clamp after focus loss
    /// acc   += clock.ConsumeRealDelta(realDt)                  // hit-stop burned first; × Rate; 0 while paused
    /// while acc ≥ TICK and steps &lt; Sim.MaxStepsPerFrame:      // spiral-of-death guard (4)
    ///     tick++ ; InputIngest → PlayerState → BossBrains → Motors → HitDetection → CombatResolver → Resources → Bus.Flush → OnTick
    /// alpha = acc / TICK                                       // presentation interpolates prev→cur sim pose
    /// </code>
    /// <c>ClockMode.FixedStepCapture</c> feeds exactly 1/60 s per rendered frame (one tick per frame at rate 1) and
    /// pins <c>Time.captureDeltaTime</c> so engine time agrees. Pause = clock rate 0; <c>Time.timeScale = 0</c> is set
    /// only as secondary safety for stray engine-timed code. Focus loss pauses; focus regain resumes unless GameFlow
    /// paused explicitly.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public sealed class SimulationDriver : MonoBehaviour
    {
        private const int PhaseCount = 7;
        private const double Epsilon = 1e-9;

        [SerializeField, Tooltip("Seed for the combat RNG at boot; scenarios reseed through ResetClock.")]
        private uint seed = 1u;
        [SerializeField, Tooltip("Pause the combat clock when the application loses focus (SHARED_CONTRACTS §2).")]
        private bool pauseOnFocusLoss = true;

        private CombatClock _clock;
        private EventBus _bus;
        private List<ISimulationStep>[] _phases;
        private double _accumulator;
        private float _alpha;
        private bool _userPaused;
        private bool _focusPaused;
        private bool _stepping;
        private ClockMode _appliedMode = ClockMode.Realtime;
        private long _droppedCatchUps;
        private int _lastFrameSteps;

        /// <summary>Read-only clock for every gameplay/presentation consumer.</summary>
        public ICombatClock Clock { get { EnsureCreated(); return _clock; } }
        /// <summary>QA/Diagnostics control surface (SetMode / SetRate / Step). Runtime assemblies never call it.</summary>
        public ICombatClockControl ClockControl { get { EnsureCreated(); return _clock; } }
        /// <summary>Subscribe side of the presentation bus.</summary>
        public IPresentationEventSource Events { get { EnsureCreated(); return _bus; } }
        /// <summary>Publish side of the presentation bus (combat truth only).</summary>
        public IPresentationEventPublisher Publisher { get { EnsureCreated(); return _bus; } }
        /// <summary>The bus itself (flush/diagnostic counters).</summary>
        public EventBus Bus { get { EnsureCreated(); return _bus; } }
        /// <summary>Fraction of the next tick already elapsed (0..1) for render interpolation.</summary>
        public float InterpolationAlpha => _alpha;
        /// <summary>Simulation steps executed during the last Update.</summary>
        public int LastFrameSteps => _lastFrameSteps;
        /// <summary>Frames where the accumulator had to be discarded after MaxStepsPerFrame (should stay 0).</summary>
        public long DroppedCatchUps => _droppedCatchUps;
        public bool IsPaused { get { EnsureCreated(); return _clock.IsPaused; } }
        public bool IsStepping => _stepping;

        /// <summary>Registers an authoritative system in its phase. Duplicate registrations are ignored.</summary>
        public void Register(SimulationPhase phase, ISimulationStep step)
        {
            if (step == null) throw new ArgumentNullException(nameof(step));
            EnsureCreated();
            List<ISimulationStep> list = _phases[(int)phase];
            if (!list.Contains(step)) list.Add(step);
        }

        public bool Unregister(SimulationPhase phase, ISimulationStep step)
        {
            EnsureCreated();
            return _phases[(int)phase].Remove(step);
        }

        public int RegisteredCount(SimulationPhase phase)
        {
            EnsureCreated();
            return _phases[(int)phase].Count;
        }

        /// <summary>GameFlow pause. Rate 0 plus Time.timeScale = 0 (secondary); the combat action map is disabled by Input.</summary>
        public void SetPaused(bool paused)
        {
            EnsureCreated();
            _userPaused = paused;
            ApplyPause();
        }

        /// <summary>Scenario reset: tick 0, accumulator 0, hit-stop cleared, RNG reseeded, pending events discarded.</summary>
        public void ResetClock(uint newSeed)
        {
            EnsureCreated();
            _accumulator = 0.0;
            _alpha = 0f;
            _clock.Reset(newSeed);
            _bus.DiscardPending();
        }

        /// <summary>
        /// Runs one rendered frame's worth of simulation for the given real delta. <c>Update()</c> calls this with
        /// Unity time; tests and the Frame Lab may call it directly with synthetic deltas.
        /// </summary>
        public int Advance(double realDelta, double frameRealTime)
        {
            EnsureCreated();
            _clock.BeginFrame(frameRealTime);
            if (realDelta > Sim.MaxRealDelta) realDelta = Sim.MaxRealDelta;
            _accumulator += _clock.ConsumeRealDelta(realDelta);
            int steps = 0;
            while (_accumulator + Epsilon >= Sim.FixedDeltaD && steps < Sim.MaxStepsPerFrame)
            {
                StepOneTick();
                _accumulator -= Sim.FixedDeltaD;
                steps++;
            }
            if (steps == Sim.MaxStepsPerFrame && _accumulator + Epsilon >= Sim.FixedDeltaD)
            {
                _accumulator = 0.0;
                _droppedCatchUps++;
                DevLog.Warn("Sim", "catch-up dropped after " + steps + " steps (real delta " + realDelta + " s)");
            }
            if (_accumulator < 0.0) _accumulator = 0.0;
            _lastFrameSteps = steps;
            _alpha = (float)(_accumulator / Sim.FixedDeltaD);
            _bus.Flush(); // off-tick publishes (pause, scene flow) reach presentation this frame
            return steps;
        }

        private void Awake()
        {
            EnsureCreated();
            Time.maximumDeltaTime = Sim.MaxRealDelta; // irrelevant to our clock; keeps incidental engine physics sane (A3 §3.7)
        }

        private void Update()
        {
            EnsureCreated();
            ApplyModeIfChanged();
            double realDt = _clock.Mode == ClockMode.FixedStepCapture ? Sim.FixedDeltaD : (double)Time.unscaledDeltaTime;
            Advance(realDt, Time.realtimeSinceStartupAsDouble);
        }

        /// <summary>QA seam (B6): capture runs in an unfocused window must not freeze the clock.</summary>
        public void SetPauseOnFocusLoss(bool enabled)
        {
            pauseOnFocusLoss = enabled;
            if (!enabled && _focusPaused) { _focusPaused = false; ApplyPause(); }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!pauseOnFocusLoss) return;
            EnsureCreated();
            _focusPaused = !hasFocus;
            ApplyPause();
        }

        private void OnDestroy()
        {
            if (_appliedMode == ClockMode.FixedStepCapture) Time.captureDeltaTime = 0f;
            if (_userPaused || _focusPaused) Time.timeScale = 1f;
            if (_bus != null) _bus.Dispose();
        }

        private void EnsureCreated()
        {
            if (_clock != null) return;
            _clock = new CombatClock(seed);
            _clock.AttachStepper(StepTicks);
            _bus = new EventBus();
            _phases = new List<ISimulationStep>[PhaseCount];
            for (int i = 0; i < PhaseCount; i++) _phases[i] = new List<ISimulationStep>(8);
        }

        private void ApplyPause()
        {
            bool paused = _userPaused || _focusPaused;
            _clock.SetPaused(paused);
            Time.timeScale = paused ? 0f : 1f; // secondary safety only; gameplay never reads timeScale
        }

        private void ApplyModeIfChanged()
        {
            ClockMode mode = _clock.Mode;
            if (mode == _appliedMode) return;
            _appliedMode = mode;
            _accumulator = 0.0;
            _alpha = 0f;
            Time.captureDeltaTime = mode == ClockMode.FixedStepCapture ? Sim.FixedDelta : 0f;
        }

        private void StepTicks(int ticks)
        {
            if (_stepping)
            {
                DevLog.Warn("Sim", "Step(" + ticks + ") requested from inside a tick; ignored");
                return;
            }
            for (int i = 0; i < ticks; i++) StepOneTick();
        }

        private void StepOneTick()
        {
            _stepping = true;
            try
            {
                _clock.BeginTick();
                long tick = _clock.Tick;
                for (int p = 0; p < PhaseCount; p++)
                {
                    List<ISimulationStep> list = _phases[p];
                    for (int i = 0; i < list.Count; i++) list[i].Tick(tick);
                }
                _bus.Flush();
                _clock.EndTick();
            }
            finally
            {
                _stepping = false;
            }
        }
    }
}
