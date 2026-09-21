// Bellwrought.Tests.PlayMode.Camera — the orbit on the real rig (O-D1, Wave D). EditMode proves the arithmetic; this
// proves the built object does what the arithmetic assumed: CM_Hub actually carries a deoccluder, the yaw offset really
// reaches the CinemachineCamera transform, the hub wraps while a fight clamps, and SettingsData.camera reaches the rig.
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
        public void HubCameraHasADeoccluder_SoItsCollisionFlagIsNotALie()
        {
            CinemachineCamera hub = Find(_rigGo, CameraRigRoot.HubCameraName);
            Assert.IsNotNull(hub, "CM_Hub must exist");
            CinemachineDeoccluder deocc;
            Assert.IsTrue(hub.TryGetComponent(out deocc),
                "CM_Hub shipped without a deoccluder while its profile said collision = true — a silent no-op (D-3)");
            Assert.AreEqual(CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PreserveCameraDistance,
                deocc.AvoidObstacles.Strategy,
                "the hub resolves by holding the distance: a pull-forward at the south-west door is a 15 m lurch");
            Assert.Greater(deocc.AvoidObstacles.MinimumOcclusionTime, 0f, "a one-frame sliver must not move the hub camera");

            CinemachineCamera arena = Find(_rigGo, CameraRigRoot.ArenaCameraName);
            CinemachineDeoccluder arenaDeocc;
            Assert.IsTrue(arena.TryGetComponent(out arenaDeocc));
            Assert.AreEqual(CinemachineDeoccluder.ObstacleAvoidance.ResolutionStrategy.PullCameraForward,
                arenaDeocc.AvoidObstacles.Strategy,
                "the arena keeps the authored pull-forward: its wall is 2.4 m and the boss's gate reads the resulting pose (R-033)");

            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            Assert.GreaterOrEqual(layer, 0, "the CameraCollision layer must exist in TagManager");
            Assert.AreNotEqual(0, (int)deocc.CollideAgainst, "and the hub deoccluder must actually be pointed at it");
        }

        [UnityTest]
        public IEnumerator HubOrbit_TurnsTheLiveCamera_AndRecenterBringsItBack()
        {
            _rig.SetContext(CameraContext.Hub);
            yield return null;
            CinemachineCamera hub = Find(_rigGo, CameraRigRoot.HubCameraName);
            float authored = CameraFrameMath.PlanarYawDegrees(hub.transform.rotation);

            _rig.SetOrbit(90f);
            yield return null;
            float orbited = CameraFrameMath.PlanarYawDegrees(hub.transform.rotation);
            Assert.AreEqual(90f, Mathf.DeltaAngle(authored, orbited), 1.5f, "a hub orbit must reach the live vcam's rotation");
            Assert.AreEqual(90f, _rig.OrbitYawDegrees, 1e-2f);
            Assert.AreEqual(180f, _rig.OrbitLimitDegrees, 1e-2f, "the hub orbit is free");

            // Seconds, not frames: a batchmode PlayMode run renders far faster than real time, so a frame count buys
            // almost no game time and the ease looks broken when it is only starved.
            _rig.Recenter();
            yield return new WaitForSeconds(5f);
            Assert.AreEqual(0f, _rig.OrbitYawDegrees, 0.05f, "recenter must return the camera to the authored angle");
            Assert.AreEqual(authored, CameraFrameMath.PlanarYawDegrees(hub.transform.rotation), 1.5f);
        }

        [UnityTest]
        public IEnumerator HubZoom_MovesTheDolly_InsideTheBand()
        {
            _rig.SetContext(CameraContext.Hub);
            yield return null;
            CameraModeService modes = _rig.Modes;
            CameraModeProfile hub = modes.ProfileFor(CameraMode.Hub);

            modes.SetZoomBias(1f);
            yield return null;
            Assert.AreEqual(hub.zoomMax, modes.BiasedDistance, 0.01f, "dolly +1 is the far end of the hub band");
            modes.SetZoomBias(-1f);
            yield return null;
            Assert.AreEqual(hub.zoomMin, modes.BiasedDistance, 0.01f);
            modes.SetZoomBias(0f);
            yield return null;
            Assert.AreEqual(hub.distance, modes.BiasedDistance, 0.01f, "and 0 is the authored distance");
        }

        [UnityTest]
        public IEnumerator CombatClampsTheOrbit_AndTheHubOffsetDoesNotFollowThePlayerThroughTheDoor()
        {
            _rig.SetContext(CameraContext.Hub);
            _rig.SetOrbit(170f);
            yield return null;
            Assert.AreEqual(170f, _rig.OrbitYawDegrees, 1e-2f);

            _rig.SetContext(CameraContext.Arena);
            yield return null;
            Assert.AreEqual(0f, _rig.OrbitYawDegrees, 1e-2f, "a context change is a new room; the orbit does not follow");
            Assert.AreEqual(CameraModeProfile.CombatOrbitAllowanceDegrees, _rig.OrbitLimitDegrees, 1e-2f);

            _rig.SetOrbit(90f);
            yield return null;
            Assert.AreEqual(CameraModeProfile.CombatOrbitAllowanceDegrees, _rig.OrbitYawDegrees, 1e-2f,
                "a fight bounds the request to the profile's allowance");
        }

        [UnityTest]
        public IEnumerator CombatOrbitEasesBack_AndTheGovernorNeverExceedsTheRequest()
        {
            _rig.SetContext(CameraContext.Arena);
            CameraModeService modes = _rig.Modes;
            modes.RegisterLockTarget(new CombatantId(7), _boss.transform);
            yield return null;

            modes.SetOrbit(CameraModeProfile.CombatOrbitAllowanceDegrees);
            yield return null;
            Assert.LessOrEqual(Mathf.Abs(modes.AppliedOrbitYawDegrees), CameraModeProfile.CombatOrbitAllowanceDegrees + 1e-3f,
                "the governor may reduce the request, never enlarge it");

            yield return new WaitForSeconds(5f);
            Assert.AreEqual(0f, modes.OrbitYawDegrees, 0.05f, "combat eases back behind the player (O-D1)");
            Assert.AreEqual(0f, modes.AppliedOrbitYawDegrees, 0.05f);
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
            settings.camera.mouseSensitivity = 2f;
            settings.camera.autoRecenter = false;
            _rig.ApplyCameraSettings(settings);
            yield return null;

            Assert.AreEqual(0f, _rig.Impulses.Budget.Scale, 1e-4f,
                "camera shake 0% must zero the impulse budget — SettingsData.camera.cameraShakePercent had no consumer at all before Wave D");

            // invertX and mouseSensitivity are consumed on the input path, not the absolute setter.
            _rig.SetOrbit(0f);
            _rig.OrbitFromInput(new Vector2(10f, 0f), true, 0.016f);
            yield return null;
            float expected = -10f * CameraModeService.MouseOrbitDegreesPerUnit * 2f; // inverted, double sensitivity
            Assert.AreEqual(expected, _rig.OrbitYawDegrees, 1e-3f,
                "OrbitFromInput is the path that reads mouseSensitivity and invertX");
        }
    }
}
