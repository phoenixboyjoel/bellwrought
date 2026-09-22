// Bellwrought.Tests.PlayMode.Camera — the orbit on the real rig (D-024a/D-024d, Wave E). EditMode proves the
// arithmetic; this proves the BUILT OBJECT does what the arithmetic assumed: the solved pose reaches the live
// CinemachineCamera, the vcams carry no Body component that could fight it, yaw and pitch both reach the camera, a hard
// lock swings the camera onto the target, and SettingsData.camera reaches the rig.
using System.Collections;
using Bellwrought.Camera;
using Bellwrought.Core;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraOrbitRigTests
    {
        private GameObject _driverGo, _rigGo, _player, _boss;
        private SimulationDriver _driver;
        private CameraRigRoot _rig;

        [SetUp]
        public void SetUp()
        {
            CinemachineImpulseManager.Instance.Clear();
            _driverGo = new GameObject("SimulationDriver");
            _driver = _driverGo.AddComponent<SimulationDriver>();
            _rigGo = new GameObject("CameraRig");
            _rig = CameraRigBuilder.Build(_rigGo);
            _rig.Bind(_driver);
            _player = new GameObject("PlayerVisualRoot");
            _boss = new GameObject("BossLockPoint");
            _boss.transform.position = new Vector3(0f, 1.45f, 3f);
            _rig.SetPlayerVisualRoot(_player.transform);
        }

        [TearDown]
        public void TearDown()
        {
            CinemachineImpulseManager.Instance.Clear();
            Object.Destroy(_boss);
            Object.Destroy(_player);
            Object.Destroy(_rigGo);
            Object.Destroy(_driverGo);
        }

        private static CinemachineCamera Find(GameObject rig, string name)
        {
            Transform t = rig.transform.Find(name);
            return t != null ? t.GetComponent<CinemachineCamera>() : null;
        }

        [Test]
        public void EveryVcamCarriesNoBodyComponent_SoTheSolvedPoseIsThePoseThatRenders()
        {
            // The whole D-024b inversion rests on this. CinemachineCamera reads its own transform as the camera state
            // when no Body component is present (CinemachineVirtualCameraBase.PullStateFromVirtualCamera); add a
            // composer back and it would overwrite the orbit every frame with a position derived from the rotation,
            // which is precisely the camera this wave replaced.
            string[] names = { CameraRigRoot.LabCameraName, CameraRigRoot.ArenaCameraName, CameraRigRoot.HubCameraName };
            for (int i = 0; i < names.Length; i++)
            {
                CinemachineCamera cam = Find(_rigGo, names[i]);
                Assert.IsNotNull(cam, names[i] + " must exist");
                CinemachinePositionComposer composer;
                Assert.IsFalse(cam.TryGetComponent(out composer), names[i] + " must carry no CinemachinePositionComposer");
                CinemachineGroupFraming framing;
                Assert.IsFalse(cam.TryGetComponent(out framing), names[i] + " must carry no CinemachineGroupFraming");
                Assert.IsNotNull(cam.Target.TrackingTarget, names[i] + " still needs a tracking target: it is what the deoccluder protects");
                Assert.AreEqual(CameraRigRoot.OrbitPivotName, cam.Target.TrackingTarget.name);
            }
        }

        [Test]
        public void EveryVcamDeoccludesByPullingForward_BecauseFourMetresIsNotNineteen()
        {
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            Assert.GreaterOrEqual(layer, 0, "the CameraCollision layer must exist in TagManager");
            string[] names = { CameraRigRoot.LabCameraName, CameraRigRoot.ArenaCameraName, CameraRigRoot.HubCameraName };
            for (int i = 0; i < names.Length; i++)
            {
                CinemachineDeoccluder deocc;
                Assert.IsTrue(Find(_rigGo, names[i]).TryGetComponent(out deocc), names[i] + " must have a deoccluder, or its profile's collision flag is a lie");
                Assert.AreEqual(CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                    deocc.AvoidObstacles.Strategy,
                    names[i] + ": at 4 m a pull-forward is what every soulslike does when you back into a wall. The hub's "
                    + "PreserveCameraDistance was measured against a 19 m arm and does not survive the distance it was measured at.");
                Assert.AreNotEqual(0, (int)deocc.CollideAgainst, names[i] + " deoccluder must actually be pointed at the layer");
                Assert.Greater(deocc.AvoidObstacles.CameraRadius, 0f, names[i] + ": the cast needs a radius, and E5's proxies are inflated by it");

                // WAVE G (G1), defects 2 and 3.
                //
                // DampingWhenOccluded was 0 — "get out of the wall on the frame you enter it" — which made the inbound
                // collapse track the player's backward speed 1:1. In the Courtyard the thing doing the collapsing is
                // INVISIBLE: the camera-collision ring is 6.4 m tall standing in for a wall the player sees as 1.05 m,
                // so the arm falls to the floor across half the court with no on-screen cause. 0.06 s takes the snap
                // off. It is a mitigation for a proxy this lane does not own; if that ring is ever cut down to the
                // geometry it represents, this should go back to 0 and this comment is the reason why.
                Assert.AreEqual(0.06f, deocc.AvoidObstacles.DampingWhenOccluded, 1e-4f,
                    names[i] + ": a small inbound damping, because the obstruction that drives it cannot be seen");
                Assert.AreEqual(CameraRigBuilder.MinimumArmMetres, deocc.MinimumDistanceFromTarget, 1e-4f,
                    names[i] + ": the floor is measured from state.ReferenceLookAt, which is the PLAYER'S pivot. At the "
                    + "old 0.70 m the visible world height at the player was 0.78 m — a shot of a torso — and under a "
                    + "hard lock the protected point was the aim point, so the camera passed straight through them.");
            }
        }

        [UnityTest]
        public IEnumerator TheSolvedPoseReachesTheLiveCamera_AtEveryYaw()
        {
            _rig.SetContext(CameraContext.Arena);
            yield return null;
            CameraModeService modes = _rig.Modes;
            CameraModeProfile p = modes.ProfileFor(CameraMode.FreeCombat);

            for (float yaw = -150f; yaw <= 150f; yaw += 60f)
            {
                _rig.SetOrbit(yaw);
                yield return null;
                yield return null;
                Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, _rig.CameraFrame.PlanarYawDegrees), 1.5f,
                    "the camera's planar yaw is what movement is rotated by; it must be the yaw that was asked for");
                Vector3 pivot = _player.transform.position + Vector3.up * p.pivotHeightMetres;
                float radius = Vector3.Distance(_rig.OutputCamera.transform.position, pivot);
                Assert.AreEqual(p.distance, radius, 0.15f, "the camera orbits the pivot at the profile's radius (yaw " + yaw + ")");
                Assert.AreEqual(p.fieldOfView, _rig.OutputCamera.fieldOfView, 0.5f);
            }
        }

        [UnityTest]
        public IEnumerator PitchReachesTheCamera_AndStopsAtTheBand()
        {
            _rig.SetContext(CameraContext.Arena);
            yield return null;
            float lowPitch, highPitch;

            _rig.SetPitch(0f);
            yield return null; yield return null;
            float level = _rig.OutputCamera.transform.position.y;
            lowPitch = _rig.OrbitPitchDegrees;

            _rig.SetPitch(50f);
            yield return null; yield return null;
            float raised = _rig.OutputCamera.transform.position.y;
            highPitch = _rig.OrbitPitchDegrees;

            Assert.AreEqual(0f, lowPitch, 1e-3f);
            Assert.AreEqual(50f, highPitch, 1e-3f);
            Assert.Greater(raised, level + 1f, "looking down lifts the camera; this axis did not exist before Wave E");

            _rig.SetPitch(-90f);
            yield return null;
            Assert.AreEqual(_rig.PitchMinDegrees, _rig.OrbitPitchDegrees, 1e-3f, "clamped at the look-up limit");
            Assert.GreaterOrEqual(_rig.OutputCamera.transform.position.y, _player.transform.position.y,
                "and the camera never ends up underground");

            _rig.SetPitch(200f);
            yield return null;
            Assert.AreEqual(_rig.PitchMaxDegrees, _rig.OrbitPitchDegrees, 1e-3f, "clamped at the look-down limit");
        }

        [UnityTest]
        public IEnumerator HubZoom_MovesTheRadius_InsideTheBand_AndDoesNotDriftBack()
        {
            _rig.SetContext(CameraContext.Hub);
            yield return null;
            CameraModeService modes = _rig.Modes;
            CameraModeProfile hub = modes.ProfileFor(CameraMode.Hub);

            modes.SetZoomBias(1f);
            yield return null;
            Assert.AreEqual(hub.zoomMax, modes.OrbitRadiusMetres, 0.01f, "dolly +1 is the far end of the hub band");
            modes.SetZoomBias(-1f);
            yield return null;
            Assert.AreEqual(hub.zoomMin, modes.OrbitRadiusMetres, 0.01f);
            modes.SetZoomBias(0.5f);

            // O-D1: the cloister does not auto-recentre, so the dolly the player chose survives standing still.
            yield return new WaitForSeconds(3f);
            Assert.AreEqual(0.5f, modes.ZoomBias, 0.01f, "a hub dolly that undid itself the moment you stopped walking would be useless");
        }

        /// <summary>
        /// WAVE G INVERTED THE SECOND HALF OF THIS CASE. It used to assert that an idle combat camera "drifts back
        /// behind the player once they stop pushing", and that drift is defect 1: the home was the player's facing,
        /// the player's unlocked facing is the camera's own yaw plus the stick angle, and the loop turned the camera
        /// at up to 150 deg/s indefinitely. An unlocked camera now stays exactly where it was put; the PITCH still
        /// eases home, because its home is a mode constant; and the recentre BUTTON still works, which is the DS3
        /// arrangement and the thing that actually has to keep working.
        /// </summary>
        [UnityTest]
        public IEnumerator CombatHoldsTheCameraWhereThePlayerPutIt_AndTheRoomChangeReSeatsIt()
        {
            _rig.SetContext(CameraContext.Hub);
            _rig.SetOrbit(170f);
            yield return null;
            Assert.AreEqual(170f, _rig.OrbitYawDegrees, 1e-2f);

            _rig.SetContext(CameraContext.Arena);
            yield return null;
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _rig.OrbitYawDegrees), 1.5f,
                "a context change is a new room: the camera is re-seated behind the player, not carried through the door");

            _rig.SetOrbit(120f);
            _rig.SetPitch(_rig.Modes.ProfileFor(CameraMode.FreeCombat).restPitchDegrees + 25f);
            yield return null;
            Assert.AreEqual(120f, _rig.OrbitYawDegrees, 1e-2f, "a fight has no yaw bound at all any more; the whole circle is the player's");

            yield return new WaitForSeconds(5f);
            Assert.AreEqual(120f, _rig.OrbitYawDegrees, 1e-2f,
                "and five seconds later it is STILL there: an unlocked camera with no target has no home the camera "
                + "does not itself drive, so it does not move at all");
            Assert.AreEqual(_rig.Modes.ProfileFor(CameraMode.FreeCombat).restPitchDegrees, _rig.OrbitPitchDegrees, 1.5f,
                "the pitch does ease home; its home is a constant and was never part of the loop");

            _rig.Recenter();
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _rig.OrbitYawDegrees), 2f,
                "and the recentre button still puts the camera behind the player");
            Assert.IsFalse(_rig.Modes.IsRecentering, "and the ease terminates rather than chasing a moving home");
        }

        [UnityTest]
        public IEnumerator HardLock_SwingsTheCameraOntoTheTarget()
        {
            _rig.SetContext(CameraContext.Arena);
            CameraModeService modes = _rig.Modes;
            CombatantId bossId = new CombatantId(7);
            modes.RegisterLockTarget(bossId, _boss.transform);
            _rig.SetOrbit(150f);                       // pointed away from a boss due north
            yield return null;

            _driver.Publisher.Publish(new LockChanged(_driver.Clock.Tick, bossId, true, LockChangeReason.Toggle));
            yield return new WaitForSeconds(1f);

            Assert.AreEqual(CameraMode.HardLockCombat, modes.Current);
            float bearing = CameraOrbitSolver.LockYawDegrees(_player.transform.position,
                modes.ProfileFor(CameraMode.HardLockCombat).pivotHeightMetres, _boss.transform.position);
            Assert.AreEqual(0f, Mathf.DeltaAngle(bearing, _rig.OrbitYawDegrees), 2f,
                "D-024d: the lock press has to MOVE the camera. Cycle 1 filed 'hard lock does nothing visible' because it only shifted a framing midpoint.");
            Assert.IsTrue(_rig.CameraFrameQuery.IsInSafeFrame(_boss.transform.position, 0.06f), "and the target ends up in the frame");

            // While locked the stick is the target switch, not the camera.
            _rig.SetOrbit(10f);
            yield return null;
            Assert.AreEqual(0f, Mathf.DeltaAngle(bearing, _rig.OrbitYawDegrees), 2f);
        }

        [UnityTest]
        public IEnumerator SettingsReachTheRig()
        {
            _rig.SetContext(CameraContext.Hub);
            yield return null;
            SettingsData settings = new SettingsData();
            settings.NormalizeSections();
            settings.camera.cameraShakePercent = 0;
            settings.camera.invertX = true;
            settings.camera.invertY = true;
            settings.camera.mouseSensitivity = 2f;
            settings.camera.autoRecenter = false;
            _rig.ApplyCameraSettings(settings);
            yield return null;

            Assert.AreEqual(0f, _rig.Impulses.Budget.Scale, 1e-4f,
                "camera shake 0% must zero the impulse budget — SettingsData.camera.cameraShakePercent had no consumer at all before Wave D");

            // invertX/invertY and mouseSensitivity are consumed on the input path, not the absolute setters.
            _rig.SetOrbit(0f);
            _rig.SetPitch(20f);
            _rig.OrbitFromInput(new Vector2(10f, 10f), true, 0.016f);
            yield return null;
            float expectedYaw = -10f * CameraModeService.MouseOrbitDegreesPerUnit * 2f;              // inverted, double sensitivity
            float expectedPitch = 20f + 10f * CameraModeService.MousePitchDegreesPerUnit * 2f;       // invertY flips it back to "down"
            Assert.AreEqual(expectedYaw, _rig.OrbitYawDegrees, 1e-3f, "OrbitFromInput is the path that reads mouseSensitivity and invertX");
            Assert.AreEqual(expectedPitch, _rig.OrbitPitchDegrees, 1e-3f, "and look.y is the pitch axis now (invertY applies to it)");
        }
    }
}
