// Bellwrought.Camera — facade on the generated CameraRig prefab (Prefabs/Camera/CameraRig.prefab). B6's scene generator
// loads the prefab by path and wires: Bind(SimulationDriver), SetPlayerVisualRoot(renderRoot), SetContext(...).
// Child/component names are the contract (see CameraRigBuilder).
using Bellwrought.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    public sealed class CameraRigRoot : MonoBehaviour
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
    }
}
