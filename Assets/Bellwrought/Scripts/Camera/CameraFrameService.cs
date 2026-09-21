// Bellwrought.Camera — the ICameraFrame / ICameraFrameQuery implementation (SHARED_CONTRACTS §5.1, §7; A3 request 5; A4 CR-8).
// Snapshots the rendering camera once per rendered frame BEFORE the simulation steps (execution order -1500 < driver -1000),
// so every tick of that frame (input conversion, boss safe-frame checks) sees one immutable pose. Consumers never touch
// UnityEngine.Camera and the camera never writes gameplay state.
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1500)]
    public sealed class CameraFrameService : MonoBehaviour, ICameraFrame, ICameraFrameQuery
    {
        [SerializeField, Tooltip("The Unity camera driven by the CinemachineBrain.")]
        private UnityEngine.Camera outputCamera;
        [SerializeField, Tooltip("Receives RequestReframe calls (same rig).")]
        private CameraModeService modeService;
        [SerializeField, Tooltip("Fallback yaw while no camera is assigned. There is no authored arena angle any more (D-024b); this is only what PlanarYawDegrees answers before the first snapshot.")]
        private float fallbackYawDegrees = 45f;

        private CameraPose _pose;
        private int _frame;
        private bool _hasPose;

        public CameraPose Pose => _pose;
        public bool HasPose => _hasPose;
        public int FrameIndex => _frame;
        public UnityEngine.Camera OutputCamera => outputCamera;

        public void AuthorSerializedReferences(UnityEngine.Camera camera, CameraModeService modes)
        {
            outputCamera = camera;
            modeService = modes;
        }

        // ------------------------------------------------------------------ ICameraFrame

        public float PlanarYawDegrees => _hasPose ? CameraFrameMath.PlanarYawDegrees(_pose.Rotation) : fallbackYawDegrees;

        // TryProjectCursorToFloor is gone from this service with D-024c. E2 retired it from ICameraFrame when cursor aim
        // retired, and a public method on a runtime component that nothing calls is how dead surfaces start. The MATH
        // survives in CameraFrameMath (and is still tested there), because a cursor-to-floor projection is a reasonable
        // thing for a diagnostic or an editor tool to want; it is simply not a thing the camera publishes any more.

        // ------------------------------------------------------------------ ICameraFrameQuery

        public bool IsInSafeFrame(Vector3 worldPos, float marginNormalized)
        {
            if (!_hasPose) return true; // no camera yet: never block a boss on a missing frame
            return CameraFrameMath.IsInSafeFrame(in _pose, worldPos, marginNormalized);
        }

        public void RequestReframe(string cueId, float leadSeconds)
        {
            if (modeService != null) modeService.RequestReframe(cueId, leadSeconds);
        }

        // ------------------------------------------------------------------ snapshot

        private void Update()
        {
            Snapshot();
        }

        /// <summary>Takes the frame snapshot now (Update does this automatically; tests call it directly).</summary>
        public void Snapshot()
        {
            _frame++;
            UnityEngine.Camera cam = outputCamera;
            if (cam == null)
            {
                _hasPose = false;
                return;
            }
            Transform t = cam.transform;
            _pose = new CameraPose(t.position, t.rotation, cam.fieldOfView, cam.aspect, cam.pixelWidth, cam.pixelHeight, _frame);
            _hasPose = _pose.IsValid;
        }
    }
}
