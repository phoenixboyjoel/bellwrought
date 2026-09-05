// Bellwrought.Tests.PlayMode.Camera — the generated rig at runtime: fixed 2.5D framing keeps the follow target in the safe
// frame, the frame snapshot is stable within a frame, impulses stay under the hard cap, and mode authority follows events.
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
    public sealed class CameraRigTests
    {
        private GameObject _driverGo, _rigGo, _player, _boss;
        private SimulationDriver _driver;
        private CameraRigRoot _rig;

        [SetUp]
        public void SetUp()
        {
            _driverGo = new GameObject("SimulationDriver");
            _driver = _driverGo.AddComponent<SimulationDriver>();
            _rigGo = new GameObject("CameraRig");
            _rig = CameraRigBuilder.Build(_rigGo);
            _rig.Bind(_driver);
            _player = new GameObject("PlayerVisualRoot");
            _player.transform.position = new Vector3(3f, 0f, 2f);
            _boss = new GameObject("BossLockPoint");
            _boss.transform.position = new Vector3(-2f, 1f, -1f);
            _rig.SetPlayerVisualRoot(_player.transform);
            _rig.SetContext(CameraContext.Lab);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_boss);
            Object.Destroy(_player);
            Object.Destroy(_rigGo);
            Object.Destroy(_driverGo);
        }

        [UnityTest]
        public IEnumerator Framing_KeepsPlayerInSafeFrame_AtSpecDistanceAndYaw()
        {
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsTrue(_rig.Frame.HasPose, "frame snapshot exists");
            Assert.IsTrue(_rig.CameraFrameQuery.IsInSafeFrame(_player.transform.position, 0.1f));
            Assert.AreEqual(45f, _rig.CameraFrame.PlanarYawDegrees, 0.5f);
            float dist = Vector3.Distance(_rig.OutputCamera.transform.position, _player.transform.position);
            Assert.That(dist, Is.InRange(15f, 19f), "spec §11.1 player-to-camera distance");
            Assert.AreEqual(28f, _rig.OutputCamera.fieldOfView, 0.5f);
            Vector3 hit;
            Assert.IsTrue(_rig.CameraFrame.TryProjectCursorToFloor(new Vector2(_rig.OutputCamera.pixelWidth * 0.5f, _rig.OutputCamera.pixelHeight * 0.5f), 0f, out hit));
            Assert.Less(Vector3.Distance(new Vector3(hit.x, 0f, hit.z), new Vector3(_player.transform.position.x, 0f, _player.transform.position.z)), 2.5f,
                "the screen centre projects near the player (player sits ~45% from the bottom)");
        }

        [UnityTest]
        public IEnumerator FrameSnapshot_IsStableWithinAFrame_AndAdvancesPerFrame()
        {
            yield return null;
            yield return null;
            int f1 = _rig.Frame.Pose.FrameIndex;
            CameraPose a = _rig.Frame.Pose;
            CameraPose b = _rig.Frame.Pose;
            Assert.AreEqual(a.Position, b.Position);
            Assert.AreEqual(a.FrameIndex, b.FrameIndex);
            yield return null;
            Assert.AreEqual(f1 + 1, _rig.Frame.Pose.FrameIndex);
        }

        [UnityTest]
        public IEnumerator Impulses_AreBudgeted_AndDisplacementStaysUnderTheCap()
        {
            for (int i = 0; i < 30; i++) yield return null;
            Vector3 settled = _rig.OutputCamera.transform.position;
            CameraImpulseService impulses = _rig.Impulses;
            int admittedBefore = impulses.Budget.Admitted;
            long tick = _driver.Clock.Tick;
            for (int i = 0; i < 20; i++) impulses.Request(4, 5f, Vector3.zero, tick); // 20 over-budget Weapon Art requests on one tick
            Assert.AreEqual(1, impulses.Budget.Admitted - admittedBefore, "max-blend admits one increment per window");
            Assert.LessOrEqual(impulses.EmittedMetres, CameraImpulseBudget.MaxDisplacementMetres * CameraImpulseBudget.HardCap + 1e-4f);
            float maxOffset = 0f;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                float off = Vector3.Distance(_rig.OutputCamera.transform.position, settled);
                if (off > maxOffset) maxOffset = off;
            }
            Assert.Greater(maxOffset, 0f, "the impulse reached the camera");
            Assert.LessOrEqual(maxOffset, CameraImpulseBudget.MaxDisplacementMetres * 2f, "shake can never exceed the hard cap (2× allowance for damping overshoot)");
            impulses.SetShakeScale(0f);
            Assert.IsFalse(impulses.Request(1, 0.38f, Vector3.zero, _driver.Clock.Tick + 60), "camera shake 0 hard-zeroes the budget");
        }

        [UnityTest]
        public IEnumerator ModeAuthority_FollowsLockAndDeathEvents()
        {
            yield return null;
            CameraModeService modes = _rig.Modes;
            CombatantId bossId = new CombatantId(7);
            modes.RegisterLockTarget(bossId, _boss.transform);
            Assert.AreEqual(CameraMode.SoftLockCombat, modes.Current, "a registered target enables soft framing on KBM");

            LockChanged locked = new LockChanged(_driver.Clock.Tick, bossId, true, LockChangeReason.Toggle);
            _driver.Publisher.Publish(in locked);
            yield return null; // flushed by the driver's Update
            Assert.AreEqual(CameraMode.HardLockCombat, modes.Current);
            Assert.AreEqual(modes.FramingGroup.transform, modes.LiveCamera.Target.TrackingTarget, "hard lock frames player and target through the group");
            Assert.AreEqual(2, modes.FramingGroup.Targets.Count);

            PlayerStateChanged died = new PlayerStateChanged(_driver.Clock.Tick, PlayerState.HurtHeavy, PlayerState.Death, 0, AttackInstanceId.None, Vector3.zero);
            _driver.Publisher.Publish(in died);
            yield return null;
            Assert.AreEqual(CameraMode.Death, modes.Current);
            Assert.IsFalse(modes.UiVisible);

            LockChanged unlocked = new LockChanged(_driver.Clock.Tick, bossId, false, LockChangeReason.Death);
            _driver.Publisher.Publish(in unlocked);
            yield return null;
            Assert.AreEqual(CameraMode.Death, modes.Current, "Death is terminal: lock changes cannot leave it");
            Assert.IsFalse(modes.RequestMode(CameraMode.FreeCombat, CameraModeReason.Explicit));

            modes.ResetToBase();
            Assert.AreEqual(CameraMode.SoftLockCombat, modes.Current);
            Assert.AreEqual(_rig.Impulses.Budget.ModeScale, modes.ProfileFor(CameraMode.SoftLockCombat).shakeBudgetScale, 1e-6f);
        }

        [UnityTest]
        public IEnumerator BossTransition_IsStickyUntilItEnds()
        {
            yield return null;
            CameraModeService modes = _rig.Modes;
            CombatantId bossId = new CombatantId(3);
            modes.RegisterLockTarget(bossId, _boss.transform);
            BossStateChanged toTransition = new BossStateChanged(_driver.Clock.Tick, bossId, BossState.Attack, BossState.PhaseTransition, StaggerKind.Break);
            _driver.Publisher.Publish(in toTransition);
            yield return null;
            Assert.AreEqual(CameraMode.BossTransition, modes.Current);
            LockChanged locked = new LockChanged(_driver.Clock.Tick, bossId, true, LockChangeReason.Toggle);
            _driver.Publisher.Publish(in locked);
            yield return null;
            Assert.AreEqual(CameraMode.BossTransition, modes.Current, "a lock toggle cannot interrupt the transition");
            BossStateChanged ended = new BossStateChanged(_driver.Clock.Tick, bossId, BossState.PhaseTransition, BossState.Acquire, StaggerKind.Break);
            _driver.Publisher.Publish(in ended);
            yield return null;
            Assert.AreEqual(CameraMode.HardLockCombat, modes.Current, "released to the lock-implied combat mode");
        }
    }
}
