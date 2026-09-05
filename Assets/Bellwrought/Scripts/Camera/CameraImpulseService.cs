// Bellwrought.Camera — the only code that generates Cinemachine impulses (spec §24.8; SHARED_CONTRACTS §7 impulse budget).
// Subscribes to CameraImpulseRequested, runs every request through CameraImpulseBudget and emits the admitted increment
// as a camera-space impulse. Reduced motion and "camera shake 0" hard-zero it.
using System;
using Bellwrought.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    public sealed class CameraImpulseService : MonoBehaviour
    {
        /// <summary>Every rig impulse travels on this channel; listeners on the rig's vcams mask to it.</summary>
        public const int ImpulseChannel = 1;
        public const float ImpulseDurationSeconds = 0.18f;

        [SerializeField] private CinemachineImpulseSource impulseSource;
        [SerializeField] private CameraFrameService frameService;

        private readonly CameraImpulseBudget _budget = new CameraImpulseBudget();
        private SimulationDriver _driver;
        private IDisposable _sub;
        private long _lastTick;

        public CameraImpulseBudget Budget => _budget;
        public CinemachineImpulseSource Source => impulseSource;
        /// <summary>Total displacement metres emitted since enable (tests/diagnostics).</summary>
        public float EmittedMetres { get; private set; }
        public int EmittedCount { get; private set; }

        public void AuthorSerializedReferences(CinemachineImpulseSource source, CameraFrameService frames)
        {
            impulseSource = source;
            frameService = frames;
        }

        /// <summary>Configures the source definition deterministically (generator and runtime builder share it).</summary>
        public static void ConfigureDefinition(CinemachineImpulseSource source)
        {
            CinemachineImpulseDefinition def = source.ImpulseDefinition;
            if (def == null) { def = new CinemachineImpulseDefinition(); source.ImpulseDefinition = def; }
            def.ImpulseChannel = ImpulseChannel;
            def.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            def.ImpulseDuration = ImpulseDurationSeconds;
            def.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
            def.AmplitudeGain = 1f;
            def.FrequencyGain = 1f;
            source.DefaultVelocity = Vector3.down;
        }

        public static void ConfigureListener(CinemachineImpulseListener listener)
        {
            listener.ChannelMask = ImpulseChannel;
            listener.Gain = 1f;
            listener.Use2DDistance = false;
            listener.UseCameraSpace = true;
            CinemachineImpulseListener.ImpulseReaction reaction = listener.ReactionSettings;
            reaction.AmplitudeGain = 0f; // no secondary noise: the budgeted bump is the whole shake
            reaction.FrequencyGain = 1f;
            reaction.Duration = 0f;
            listener.ReactionSettings = reaction;
        }

        public void Bind(SimulationDriver driver)
        {
            if (_driver == driver) return;
            Unsubscribe();
            _driver = driver;
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>Settings: camera shake 0–100%.</summary>
        public void SetShakeScale(float scale01) => _budget.Scale = scale01;
        /// <summary>Accessibility: reduced motion.</summary>
        public void SetReducedMotion(bool reduced) => _budget.ReducedMotion = reduced;
        /// <summary>Called by the mode service when the live mode changes.</summary>
        public void SetModeScale(float scale) => _budget.ModeScale = scale;

        /// <summary>
        /// Direct request (tests, or presentation code that must never bypass the budget). <paramref name="direction"/> is
        /// world space; zero means "camera down".
        /// </summary>
        public bool Request(byte category, float trauma, Vector3 direction, long tick)
        {
            float admitted;
            if (!_budget.TryAdmit(category, trauma, tick, out admitted)) return false;
            Emit(admitted, direction);
            return true;
        }

        private void Emit(float admittedTrauma, Vector3 worldDirection)
        {
            if (impulseSource == null) return;
            float metres = CameraImpulseBudget.DisplacementFor(admittedTrauma);
            Vector3 local = Vector3.down;
            if (worldDirection.sqrMagnitude > 1e-6f && frameService != null && frameService.HasPose)
            {
                local = CameraFrameMath.WorldToCameraLocalDirection(frameService.Pose, worldDirection.normalized);
                local.z = 0f; // shake in the screen plane only; a depth push would read as a zoom
                if (local.sqrMagnitude < 1e-6f) local = Vector3.down; else local.Normalize();
            }
            Vector3 origin = frameService != null && frameService.HasPose ? frameService.Pose.Position : impulseSource.transform.position;
            impulseSource.GenerateImpulseAtPositionWithVelocity(origin, local * metres);
            EmittedMetres += metres;
            EmittedCount++;
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_driver == null || _sub != null) return;
            _sub = _driver.Events.Subscribe<CameraImpulseRequested>(OnImpulseRequested);
        }

        private void Unsubscribe()
        {
            if (_sub != null) { _sub.Dispose(); _sub = null; }
        }

        private void OnImpulseRequested(CameraImpulseRequested e)
        {
            _lastTick = e.Tick;
            Request(e.Category, e.Trauma, e.Direction, e.Tick);
        }
    }
}
