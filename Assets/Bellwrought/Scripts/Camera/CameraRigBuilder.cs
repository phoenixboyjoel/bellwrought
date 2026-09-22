// Bellwrought.Camera — deterministic construction of the CameraRig hierarchy (Cinemachine 3.1.7), shared by the editor
// prefab generator (D-017) and PlayMode tests so both build the identical object. Hierarchy and component contract:
//   CameraRig                 CameraRigRoot, CameraModeService, CameraFrameService, CameraImpulseService, CinemachineImpulseSource
//     MainCamera              Camera (tag MainCamera), CinemachineBrain, AudioListener
//     OrbitPivot              empty transform parked on the PLAYER'S orbit pivot (the deoccluder's protected point)
//     CM_Lab                  CinemachineCamera + CinemachineDeoccluder + CinemachineImpulseListener
//     CM_Arena                as CM_Lab
//     CM_Hub                  as CM_Lab
//     CueProbe                empty transform (reframe anchor for cues known only by world position)
//
// WAVE E (D-024b). Two things left this file. CinemachinePositionComposer is gone from every vcam, because the orbit
// camera derives its own position (CameraOrbitSolver) and writes it onto the vcam transform, which is what
// CinemachineCamera reads when no Body component is present. CinemachineTargetGroup and CinemachineGroupFraming are
// gone because there is nothing left to frame a GROUP for: the camera orbits the player, and the lock target steers the
// yaw rather than dragging a weighted midpoint. What stays is everything Cinemachine is still better at than we are —
// blending between vcams, impulse/shake, and obstacle avoidance.
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    public static class CameraRigBuilder
    {
        /// <summary>0.08 m: at a 4 m orbit the camera passes close to the player's own silhouette, and a 0.3 m near plane clips it.</summary>
        public const float NearClip = 0.08f;
        public const float FarClip = 200f;
        /// <summary>The lens the prefab is authored with; CameraModeService.Apply rewrites it from the live profile.</summary>
        public const float DefaultFieldOfView = 58f;
        /// <summary>
        /// WAVE G. Closest the deoccluder may pull the camera to the PLAYER'S PIVOT, metres. 1.60 m leaves 1.77 m of
        /// visible world height at the player — the whole 1.75 m silhouette, exactly. Published as a constant because
        /// the EditMode suite measures the framing it produces and E5's wall and proxy work is sized against it.
        /// </summary>
        public const float MinimumArmMetres = 1.6f;

        /// <summary>Builds every child and component under <paramref name="root"/> and returns the facade. Nothing runs.</summary>
        public static CameraRigRoot Build(GameObject root)
        {
            root.name = CameraRigRoot.RootName;

            GameObject camGo = Child(root, CameraRigRoot.MainCameraName);
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.nearClipPlane = NearClip;
            cam.farClipPlane = FarClip;
            cam.fieldOfView = DefaultFieldOfView;
            camGo.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            CinemachineBrain brain = camGo.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.SmartUpdate;
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.5f);
            brain.ShowDebugText = false;
            brain.ShowCameraFrustum = true;
            brain.IgnoreTimeScale = false; // pause (timeScale 0, secondary) freezes blends; hit-stop never touches timeScale

            GameObject pivot = Child(root, CameraRigRoot.OrbitPivotName);

            CinemachineCamera lab = BuildVcam(root, CameraRigRoot.LabCameraName, pivot.transform);
            CinemachineCamera arena = BuildVcam(root, CameraRigRoot.ArenaCameraName, pivot.transform);
            CinemachineCamera hub = BuildVcam(root, CameraRigRoot.HubCameraName, pivot.transform);

            GameObject probe = Child(root, CameraRigRoot.CueProbeName);

            CinemachineImpulseSource source = root.AddComponent<CinemachineImpulseSource>();
            CameraImpulseService.ConfigureDefinition(source);

            CameraModeService modes = root.AddComponent<CameraModeService>();
            CameraFrameService frames = root.AddComponent<CameraFrameService>();
            CameraImpulseService impulses = root.AddComponent<CameraImpulseService>();
            CameraRigRoot facade = root.AddComponent<CameraRigRoot>();

            modes.AuthorSerializedReferences(brain, lab, arena, hub, pivot.transform, impulses, probe.transform);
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
        /// Obstacle avoidance for a 4 m third-person camera, which is a different problem from the 17-19 m one this rig
        /// used to solve.
        /// <para>
        /// STRATEGY. Every vcam now uses <c>PullCameraForward</c>, including the hub. The hub used
        /// <c>PreserveCameraDistance</c> for a measured reason — at 19 m a plain pull dragged the camera from 19.0 m to
        /// 2.4 m whenever the player stood at a Warden Door, a 16.6 m zoom lurch — and that reason is gone with the
        /// distance it was measured at. At 4 m the worst a pull can do is 4 m to 0.7 m, which is what every soulslike
        /// does when you back into a wall, while preserving the distance at 4 m means orbiting the camera sideways
        /// around the obstruction: at this range that is a violent swing of the whole frame for a column the player
        /// walked past.
        /// </para>
        /// <para>
        /// TUNING. <c>Damping</c> eases the return so it does not spring back into the obstruction.
        /// <c>MinimumOcclusionTime</c> is small but non-zero so a one-frame sliver (a colonnade column edge, a plaque
        /// post) does not move anything. <c>CameraRadius</c> is the sphere the cast uses, and it is what the collision
        /// proxies E5 authors must be inflated by, or the camera's near plane clips geometry the cast said was clear.
        /// </para>
        /// <para>
        /// WAVE G (G1), defects 2 and 3. Two numbers moved and one measurement explains both.
        /// <list type="bullet">
        /// <item><b><c>MinimumDistanceFromTarget</c> 0.70 -> 1.60 m.</b> This is measured from
        /// <c>state.ReferenceLookAt</c>, which is the vcam's tracking target, which CameraModeService now parks on the
        /// PLAYER'S PIVOT rather than on the lock aim point — so the floor finally protects the player in both modes
        /// instead of protecting a point in mid-air while hard-locked (measured: the camera settled 1.53 m PAST the
        /// player's head at a 4 m separation, on the far side of them). At 1.60 m the visible world height at the
        /// player is 1.77 m, i.e. the 1.75 m silhouette exactly fills the frame: pressed against a wall, not inside
        /// their own shoulder. At 0.70 m it was 0.78 m, which is a shot of a torso.</item>
        /// <item><b><c>DampingWhenOccluded</c> 0 -> 0.06 s.</b> Zero made the inbound collapse track the player's
        /// backward speed 1:1 after the 3-tick dead band, and in the Courtyard the thing doing the collapsing is
        /// INVISIBLE: the camera-collision ring is 6.4 m tall (y -0.6..5.8) standing in for a wall the player sees as
        /// 1.05 m, so the arm falls 4.00 m -> the floor across half the court's area with no on-screen cause. 0.06 s
        /// takes the snap off without letting the camera sit in geometry. It is a MITIGATION, not the fix: the fix is
        /// the proxy height, which belongs to the arena generator and is filed as a shared-contract request. If that
        /// ring is ever cut down to the geometry it represents, this should go back to 0.</item>
        /// </list>
        /// </para>
        /// </summary>
        public static CinemachineDeoccluder AddDeoccluder(GameObject go)
        {
            CinemachineDeoccluder deocc = go.AddComponent<CinemachineDeoccluder>();
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            deocc.CollideAgainst = layer >= 0 ? (LayerMask)(1 << layer) : (LayerMask)0;
            deocc.MinimumDistanceFromTarget = MinimumArmMetres;
            CinemachineDeoccluder.ObstacleAvoidance avoid = deocc.AvoidObstacles;
            avoid.Enabled = true;
            avoid.Strategy = CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward;
            avoid.CameraRadius = 0.25f;
            avoid.DistanceLimit = 0f;
            avoid.MinimumOcclusionTime = 0.05f;
            avoid.SmoothingTime = 0.1f;
            avoid.Damping = 0.35f;
            avoid.DampingWhenOccluded = 0.06f;
            deocc.AvoidObstacles = avoid;
            return deocc;
        }

        private static CinemachineCamera BuildVcam(GameObject parent, string name, Transform pivot)
        {
            GameObject go = Child(parent, name);
            CinemachineCamera cam = go.AddComponent<CinemachineCamera>();
            cam.Lens = LensSettings.Default;
            cam.Lens.FieldOfView = DefaultFieldOfView;
            cam.Lens.NearClipPlane = NearClip;
            cam.Lens.FarClipPlane = FarClip;
            cam.StandbyUpdate = CinemachineVirtualCameraBase.StandbyUpdateMode.Never;
            // No Body and no Aim component: CinemachineCamera then reads this transform as the camera state
            // (CinemachineVirtualCameraBase.PullStateFromVirtualCamera), which is where CameraModeService writes the
            // solved orbit pose. The tracking target exists only so the deoccluder knows which point to protect.
            cam.Target.TrackingTarget = pivot;
            cam.Target.CustomLookAtTarget = false;

            AddDeoccluder(go);

            CinemachineImpulseListener listener = go.AddComponent<CinemachineImpulseListener>();
            CameraImpulseService.ConfigureListener(listener);
            return cam;
        }
    }
}
