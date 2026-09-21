// Bellwrought.Camera — facade on the generated CameraRig prefab (Prefabs/Camera/CameraRig.prefab). B6's scene generator
// loads the prefab by path and wires: Bind(SimulationDriver), SetPlayerVisualRoot(renderRoot), SetContext(...).
// Child/component names are the contract (see CameraRigBuilder).
using Bellwrought.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    public sealed class CameraRigRoot : MonoBehaviour, ICameraControl
    {
        public const string PrefabPath = "Assets/Bellwrought/Prefabs/Camera/CameraRig.prefab";
        public const string RootName = "CameraRig";
        public const string MainCameraName = "MainCamera";
        public const string FramingGroupName = "FramingGroup";
        public const string LabCameraName = "CM_Lab";
        public const string ArenaCameraName = "CM_Arena";
        public const string HubCameraName = "CM_Hub";
        public const string CueProbeName = "CueProbe";

        [SerializeField] private UnityEngine.Camera outputCamera;
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private CameraFrameService frameService;
        [SerializeField] private CameraModeService modeService;
        [SerializeField] private CameraImpulseService impulseService;

        public UnityEngine.Camera OutputCamera => outputCamera;
        public CinemachineBrain Brain => brain;
        public CameraFrameService Frame => frameService;
        public CameraModeService Modes => modeService;
        public CameraImpulseService Impulses => impulseService;
        /// <summary>The Contracts boundary Input consumes.</summary>
        public ICameraFrame CameraFrame => frameService;
        /// <summary>The Contracts boundary Bosses/projectiles consume.</summary>
        public ICameraFrameQuery CameraFrameQuery => frameService;
        /// <summary>The Contracts boundary Input drives (D5 hands this to InputRig.SetCameraControl).</summary>
        public ICameraControl CameraControl => this;

        public void AuthorSerializedReferences(UnityEngine.Camera camera, CinemachineBrain cmBrain, CameraFrameService frames, CameraModeService modes, CameraImpulseService impulses)
        {
            outputCamera = camera; brain = cmBrain; frameService = frames; modeService = modes; impulseService = impulses;
        }

        /// <summary>Clock and event bus for the mode service and the impulse budget.</summary>
        public void Bind(SimulationDriver driver)
        {
            if (modeService != null) modeService.Bind(driver);
            if (impulseService != null) impulseService.Bind(driver);
        }

        public void SetPlayerVisualRoot(Transform renderRoot)
        {
            if (modeService != null) modeService.SetPlayerVisualRoot(renderRoot);
        }

        public void SetContext(CameraContext context)
        {
            if (modeService != null) modeService.SetContext(context);
        }

        // ---- player camera control (O-D1). The input lane binds CameraOrbit / CameraZoom / CameraRecenter to these.
        // OrbitFromInput/ZoomFromInput are the ones that read SettingsData.camera (sensitivity, inversion); the absolute
        // setters below are the test and scripting surface and deliberately bypass those settings.

        /// <summary>Absolute yaw offset from the authored arena angle, degrees; clamped to the live mode's allowance.</summary>
        public void SetOrbit(float yawOffsetDegrees)
        {
            if (modeService != null) modeService.SetOrbit(yawOffsetDegrees);
        }

        /// <summary>Absolute dolly bias, −1 (zoomMin) … +1 (zoomMax). Hub only.</summary>
        public void SetZoomBias(float bias)
        {
            if (modeService != null) modeService.SetZoomBias(bias);
        }

        /// <summary>Ease the camera back behind the authored angle and distance.</summary>
        public void Recenter()
        {
            if (modeService != null) modeService.Recenter();
        }

        /// <summary>Rate-style orbit from the CameraOrbit action, with sensitivity and inversion applied.</summary>
        public void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds)
        {
            if (modeService != null) modeService.OrbitFromInput(look, fromMouse, deltaSeconds);
        }

        /// <summary>Rate-style zoom from the CameraZoom axis.</summary>
        public void ZoomFromInput(float axis, bool fromMouse, float deltaSeconds)
        {
            if (modeService != null) modeService.ZoomFromInput(axis, fromMouse, deltaSeconds);
        }

        /// <summary>Degrees the player has orbited away from the authored angle.</summary>
        public float OrbitYawDegrees => modeService != null ? modeService.OrbitYawDegrees : 0f;
        /// <summary>The live mode's bound on |orbit yaw|: 180 in the hub, 12 in a fight, 0 where the camera is the author's.</summary>
        public float OrbitLimitDegrees => modeService != null ? modeService.OrbitLimitDegrees : 0f;

        /// <summary>Applies the camera and accessibility sections of a settings document to this rig.</summary>
        public void ApplyCameraSettings(SettingsData settings)
        {
            if (modeService != null) modeService.ApplyCameraSettings(settings);
        }
    }
}
