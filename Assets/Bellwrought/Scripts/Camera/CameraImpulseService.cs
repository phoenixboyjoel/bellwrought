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

        // ---- observability (critic cycle 1, E12). The ledger recorded only that a CameraImpulseRequested was published, so
        // "the impulse moved the frame 0 px" could not be told apart from "the impulse was too small to register on a near-black
        // floor". These sample what the CinemachineImpulseListener will apply this frame, from the same manager, read-only.
        /// <summary>Metres the live impulse signal is displacing the camera right now (0 when nothing is active).</summary>
        public float CurrentOffsetMetres { get; private set; }
        /// <summary>Largest CurrentOffsetMetres seen since the last ResetMetrics.</summary>
        public float PeakOffsetMetres { get; private set; }
        /// <summary>Trauma increment admitted by the last accepted request, and the tick it was admitted on.</summary>
        public float LastAdmittedTrauma { get; private set; }
        public long LastAdmittedTick { get; private set; }
        /// <summary>CurrentOffsetMetres expressed as rows of a 1080-line frame at the spec pose.</summary>
        public float CurrentOffsetPixels => CurrentOffsetMetres * CameraImpulseBudget.SpecPixelsPerMetre;
        public float PeakOffsetPixels => PeakOffsetMetres * CameraImpulseBudget.SpecPixelsPerMetre;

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
            // Recoil, not Bump (fix wave 2, critic cycle 1 E12 / cat 12 "impact weight"). Cinemachine's Bump curve is
            // 0 at t=0, dips to −0.33 at ~11 % and only reaches its +1.0 peak at ~48 % of the duration — 86 ms, five frames
            // AFTER the contact, and through the hit-stop. Recoil starts at full amplitude on the contact frame and decays
            // monotonically to 0 (1 → 0.39 → 0.10 → 0.014 at t/duration 0 / 0.25 / 0.5 / 0.7), which is what "a bounded,
            // decaying camera offset on the hit" means.
            def.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Recoil;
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
            LastAdmittedTrauma = admitted;
            LastAdmittedTick = tick;
            Emit(admitted, direction);
            return true;
        }

        /// <summary>Clears the observability counters (a capture run resets them at the start of a scenario).</summary>
        public void ResetMetrics()
        {
            EmittedMetres = 0f;
            EmittedCount = 0;
            PeakOffsetMetres = 0f;
            CurrentOffsetMetres = 0f;
            LastAdmittedTrauma = 0f;
            LastAdmittedTick = 0;
        }

        /// <summary>
        /// The camera-space displacement the CinemachineImpulseListener will apply on this frame, read from the same
        /// CinemachineImpulseManager the listener queries. Read-only: sampling never consumes or alters the signal.
        /// </summary>
        public bool TrySampleOffset(out Vector3 cameraSpaceOffset)
        {
            cameraSpaceOffset = Vector3.zero;
            Vector3 samplePos;
            if (frameService != null && frameService.HasPose) samplePos = frameService.Pose.Position;
            else if (impulseSource != null) samplePos = impulseSource.transform.position;
            else return false;
            Vector3 pos;
            Quaternion rot;
            if (!CinemachineImpulseManager.Instance.GetImpulseAt(samplePos, false, ImpulseChannel, out pos, out rot)) return false;
            cameraSpaceOffset = pos;
            return true;
        }

        private void LateUpdate()
        {
            Vector3 offset;
            CurrentOffsetMetres = TrySampleOffset(out offset) ? offset.magnitude : 0f;
            if (CurrentOffsetMetres > PeakOffsetMetres) PeakOffsetMetres = CurrentOffsetMetres;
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
