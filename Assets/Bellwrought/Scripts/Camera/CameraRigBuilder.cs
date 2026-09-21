// Bellwrought.Camera — deterministic construction of the CameraRig hierarchy (Cinemachine 3.1.7), shared by the editor prefab
// generator (D-017) and PlayMode tests so both build the identical object. Hierarchy and component contract:
//   CameraRig                 CameraRigRoot, CameraModeService, CameraFrameService, CameraImpulseService, CinemachineImpulseSource
//     MainCamera              Camera (tag MainCamera), CinemachineBrain, AudioListener
//     FramingGroup            CinemachineTargetGroup (player + lock target [+ cue anchor])
//     CM_Lab                  CinemachineCamera, CinemachinePositionComposer, CinemachineGroupFraming (disabled), CinemachineImpulseListener
//     CM_Arena                as CM_Lab + CinemachineDeoccluder (CameraCollision layer)
//     CM_Hub                  as CM_Lab minus group framing + CinemachineDeoccluder (Wave D / D-3)
//     CueProbe                empty transform (reframe anchor for cues known only by world position)
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    public static class CameraRigBuilder
    {
        public const float NearClip = 0.3f;
        public const float FarClip = 200f;

        /// <summary>Builds every child and component under <paramref name="root"/> and returns the facade. Nothing runs.</summary>
        public static CameraRigRoot Build(GameObject root)
        {
            root.name = CameraRigRoot.RootName;

            GameObject camGo = Child(root, CameraRigRoot.MainCameraName);
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = NearClip;
            cam.farClipPlane = FarClip;
            cam.fieldOfView = 28f;
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            CinemachineBrain brain = camGo.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.SmartUpdate;
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.6f);
            brain.ShowDebugText = false;
            brain.ShowCameraFrustum = true;
            brain.IgnoreTimeScale = false; // pause (timeScale 0, secondary) freezes blends; hit-stop never touches timeScale

            GameObject groupGo = Child(root, CameraRigRoot.FramingGroupName);
            CinemachineTargetGroup group = groupGo.AddComponent<CinemachineTargetGroup>();
            // GroupAverage: the tracked point is the weighted average of the members, which is what CameraModeProfile's
            // playerWeight/targetWeight mean and what CameraFramingSolver predicts (fix wave 2). GroupCenter would track a
            // bounding-box centre the solver cannot reproduce.
            group.PositionMode = CinemachineTargetGroup.PositionModes.GroupAverage;
            group.RotationMode = CinemachineTargetGroup.RotationModes.Manual;
            group.UpdateMethod = CinemachineTargetGroup.UpdateMethods.LateUpdate;

            CinemachineCamera lab = BuildVcam(root, CameraRigRoot.LabCameraName, true, false);
            CinemachineCamera arena = BuildVcam(root, CameraRigRoot.ArenaCameraName, true, true);
            // The hub profile has always said collision = true, and until Wave D that was a silent no-op: CameraModeService
            // .Apply toggles `deoccluder.enabled` on whatever CinemachineDeoccluder the live vcam has, and CM_Hub had none.
            // It is not decorative. Standing at the south-west Warden Door (210°) the camera→player segment passes through
            // that door's own 4 m volume at y = 3.16 m, and at the 270° door at y = 3.30 m: at two of the six doors the
            // player is drawn behind their own door, at every dolly distance (the crossing height follows the fixed camera
            // direction, not the distance). The other four are clear. Measured in CameraHubFramingTests.
            CinemachineCamera hub = BuildVcam(root, CameraRigRoot.HubCameraName, false, true, true);

            GameObject probe = Child(root, CameraRigRoot.CueProbeName);

            CinemachineImpulseSource source = root.AddComponent<CinemachineImpulseSource>();
            CameraImpulseService.ConfigureDefinition(source);

            CameraModeService modes = root.AddComponent<CameraModeService>();
            CameraFrameService frames = root.AddComponent<CameraFrameService>();
            CameraImpulseService impulses = root.AddComponent<CameraImpulseService>();
            CameraRigRoot facade = root.AddComponent<CameraRigRoot>();

            modes.AuthorSerializedReferences(brain, lab, arena, hub, group, impulses, probe.transform);
            frames.AuthorSerializedReferences(cam, modes);
            impulses.AuthorSerializedReferences(source, frames);
            facade.AuthorSerializedReferences(cam, brain, frames, modes, impulses);

            // Lab is live at rest; Apply() rewrites this from the mode profile at runtime.
            lab.Priority = 10; arena.Priority = 0; hub.Priority = 0;
            arena.enabled = false; hub.enabled = false;
            return facade;
        }

        private static GameObject Child(GameObject parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        /// <summary>
        /// The obstacle-avoidance rules, which differ by context because the geometry does.
        /// <para>
        /// ARENA (<paramref name="hubProfile"/> false) keeps <c>PullCameraForward</c>: the courtyard wall is 2.4 m and the
        /// fight happens inside it, so a pull is short and the authored 2.5D angle survives — which matters, because the
        /// boss's own off-screen gate reads the pose the deoccluder produces (R-033).
        /// </para>
        /// <para>
        /// HUB uses <c>PreserveCameraDistance</c>. Measured (CameraHubFramingTests): standing at the south-west Warden Door
        /// the camera→player segment passes through the door's 4 m volume at y = 3.16 m, and a plain pull-forward resolves
        /// that by dragging the camera from 19.0 m to 2.4 m — a 16.6 m zoom lurch every time the player walks up to a door,
        /// which is a worse defect than the one it fixes. PreserveCameraDistance clears the leaf and restores the distance, so the
        /// camera rides over the obstruction instead of diving at the player. MinimumOcclusionTime keeps a one-frame sliver
        /// (a colonnade column, a plaque post) from moving anything at all.
        /// </para>
        /// </summary>
        public static CinemachineDeoccluder AddDeoccluder(GameObject go, bool hubProfile)
        {
            CinemachineDeoccluder deocc = go.AddComponent<CinemachineDeoccluder>();
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            deocc.CollideAgainst = layer >= 0 ? (LayerMask)(1 << layer) : (LayerMask)0;
            deocc.MinimumDistanceFromTarget = hubProfile ? 1.0f : 0.3f;
            CinemachineDeoccluder.ObstacleAvoidance avoid = deocc.AvoidObstacles;
            avoid.Enabled = true;
            avoid.Strategy = hubProfile
                ? CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PreserveCameraDistance
                : CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
            avoid.CameraRadius = hubProfile ? 0.35f : 0.4f;
            avoid.DistanceLimit = 0f;
            avoid.MinimumOcclusionTime = hubProfile ? 0.12f : 0f;
            avoid.SmoothingTime = hubProfile ? 0.3f : 0.2f;
            avoid.Damping = hubProfile ? 0.5f : 0.4f;
            avoid.DampingWhenOccluded = hubProfile ? 0.15f : 0.1f;
            deocc.AvoidObstacles = avoid;
            return deocc;
        }

        private static CinemachineCamera BuildVcam(GameObject parent, string name, bool groupFraming, bool deoccluder)
        {
            return BuildVcam(parent, name, groupFraming, deoccluder, false);
        }

        private static CinemachineCamera BuildVcam(GameObject parent, string name, bool groupFraming, bool deoccluder, bool hubProfile)
        {
            GameObject go = Child(parent, name);
            go.transform.rotation = Quaternion.Euler(52f, 45f, 0f); // spec §11.1 starting pitch/yaw; CameraModeService.SetArenaOrientation overrides
            CinemachineCamera cam = go.AddComponent<CinemachineCamera>();
            cam.Lens = LensSettings.Default;
            cam.Lens.FieldOfView = 28f;
            cam.Lens.NearClipPlane = NearClip;
            cam.Lens.FarClipPlane = FarClip;
            cam.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Never;

            CinemachinePositionComposer composer = go.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 17f;
            composer.Damping = new Vector3(0.35f, 0.35f, 0.5f);
            composer.Composition = ScreenComposerSettings.Default;
            composer.Composition.ScreenPosition = new Vector2(0f, 0.05f);
            composer.Composition.DeadZone.Enabled = true;
            composer.Composition.DeadZone.Size = new Vector2(0.04f, 0.03f);
            composer.Composition.HardLimits.Enabled = false;
            composer.Lookahead.Enabled = false;
            composer.CenterOnActivate = true;

            if (groupFraming)
            {
                // Retired in fix wave 2 (critic cycle 1, defects 8/11): CinemachineGroupFraming fits a bounding sphere to a
                // fraction of the screen and knows nothing about the HUD band, which is how the target ended up parked under the
                // target bar. CameraModeService's HUD-safe solver owns composition and dolly. The component is still added so an
                // existing prefab's component set is unchanged and the extension can be re-enabled for experiments, but it stays
                // disabled and CameraModeService.Apply turns it off again on every mode change.
                CinemachineGroupFraming framing = go.AddComponent<CinemachineGroupFraming>();
                framing.enabled = false;
                framing.FramingMode = CinemachineGroupFraming.FramingModes.HorizontalAndVertical;
                framing.SizeAdjustment = CinemachineGroupFraming.SizeAdjustmentModes.DollyOnly;
                framing.LateralAdjustment = CinemachineGroupFraming.LateralAdjustmentModes.ChangePosition;
                framing.FramingSize = 0.7f;
                framing.Damping = 0.5f;
                framing.DollyRange = new Vector2(-1.5f, 1.5f);
            }

            if (deoccluder) AddDeoccluder(go, hubProfile);

            CinemachineImpulseListener listener = go.AddComponent<CinemachineImpulseListener>();
            CameraImpulseService.ConfigureListener(listener);
            return cam;
        }
    }
}
