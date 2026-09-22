// Bellwrought.Tests.PlayMode.Camera — the generated rig at runtime, Wave E. The framing cases that used to prove the
// HUD-safe composer solve are gone with the composer; what replaces them proves the orbit keeps both actors on screen
// at every position the Combat Lab kit reaches. The impulse budget and the mode-authority cases are unchanged in
// substance: neither was ever about the lens.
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

        /// <summary>Practice Effigy lock point (chest 1.3 m) at the CaptureStage placement, from the shipped captures.</summary>
        private static readonly Vector3 EffigyLockPoint = new Vector3(0f, 1.3f, 1.7f);
        /// <summary>Player render-root z the Combat Lab kit actually reaches (analysis.json player.pos.z, glaive run).</summary>
        private static readonly float[] KitPlayerZ = { 0.72f, 0f, -1f, -2f, -3f, -3.65f, -4.5f, -5.5f, -6.5f, -7.292f };

        [SetUp]
        public void SetUp()
        {
            CinemachineImpulseManager.Instance.Clear(); // no impulse may leak between tests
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
            CinemachineImpulseManager.Instance.Clear();
            Object.Destroy(_boss);
            Object.Destroy(_player);
            Object.Destroy(_rigGo);
            Object.Destroy(_driverGo);
        }

        /// <summary>
        /// Places the kit's two actors and re-solves the pose for this instant. SnapFollowToPlayer drops the follow lag:
        /// teleporting an actor and then measuring a camera that is still easing toward where they used to be would
        /// measure the test harness rather than the camera.
        /// </summary>
        private void PlaceKit(float playerZ)
        {
            _player.transform.position = new Vector3(0f, 0f, playerZ);
            _boss.transform.position = EffigyLockPoint;
            _rig.Modes.SnapFollowToPlayer();
        }

        private CameraPose SolvedPose()
        {
            CameraModeProfile p = _rig.Modes.ProfileFor(_rig.Modes.Current);
            return CameraProjection.ToPose(_rig.Modes.LastPose, p.fieldOfView, CameraFrameMath.SafeAspect);
        }

        [UnityTest]
        public IEnumerator TheRenderedCameraSitsWhereTheOrbitPutIt()
        {
            for (int i = 0; i < 30; i++) yield return null;
            CameraModeProfile p = _rig.Modes.ProfileFor(_rig.Modes.Current);
            Assert.IsTrue(_rig.Frame.HasPose, "frame snapshot exists");

            // Through the REAL query on the REAL rendered pose, at the player's chest. Deliberately not their feet:
            // at the new pose the feet project to about NDC -0.75, a hand's width off the bottom of the frame, so a
            // feet-plus-10%-margin assertion measures the batchmode window's aspect ratio more than it measures the
            // camera. The feet are checked against the solved pose at a stated margin in
            // BothActorsStayOnScreen_AtEveryKitPosition_InEveryCombatMode instead.
            Vector3 chest = _player.transform.position + Vector3.up * p.pivotHeightMetres;
            Assert.IsTrue(_rig.CameraFrameQuery.IsInSafeFrame(chest, 0.05f), "the player is on screen");
            CameraPose solved = SolvedPose();
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in solved, _player.transform.position, 0.02f), "feet included");
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in solved, _player.transform.position + Vector3.up * 1.7f, 0.02f), "and their head");

            Vector3 pivot = _player.transform.position + Vector3.up * p.pivotHeightMetres;
            float radius = Vector3.Distance(_rig.OutputCamera.transform.position, pivot);
            Assert.That(radius, Is.InRange(CameraModeProfile.MinRadiusMetres, CameraModeProfile.MaxCombatRadiusMetres),
                "D-024a orbit radius envelope");
            Assert.AreEqual(p.distance, radius, 0.2f, "and specifically the profile's radius, with nothing occluding it");
            Assert.AreEqual(p.fieldOfView, _rig.OutputCamera.fieldOfView, 0.5f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, _rig.CameraFrame.PlanarYawDegrees), 1.5f,
                "arriving in a room seats the camera behind the player, whose forward is +Z here");
            Assert.Greater(_rig.OutputCamera.transform.position.y, _player.transform.position.y + 1f, "the camera is above head height, looking slightly down");
            Assert.Less(_rig.OutputCamera.transform.position.y, _player.transform.position.y + 3.5f, "but nowhere near the retired 2.5D lens");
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
            Assert.LessOrEqual(maxOffset, CameraImpulseBudget.MaxDisplacementMetres * 2f, "shake can never exceed the hard cap (2x allowance for damping overshoot)");
            impulses.SetShakeScale(0f);
            Assert.IsFalse(impulses.Request(1, 0.38f, Vector3.zero, _driver.Clock.Tick + 60), "camera shake 0 hard-zeroes the budget");
        }

        /// <summary>
        /// Critic cycle 1, E12: "the floor is pixel-identical across the vigil heavy contact although CAMREQ 0.38 was logged".
        /// A heavy contact must displace the frame by a legible number of pixels on the contact frame, then decay
        /// monotonically to nothing inside the impulse duration, never exceeding the hard cap.
        /// </summary>
        [UnityTest]
        public IEnumerator HeavyContact_ProducesABoundedDecayingCameraOffset()
        {
            for (int i = 0; i < 30; i++) yield return null;
            CameraImpulseService impulses = _rig.Impulses;
            impulses.ResetMetrics();
            Vector3 settled = _rig.OutputCamera.transform.position;

            const byte heavy = 1;
            const float trauma = 0.38f;
            float expected = CameraImpulseBudget.DisplacementFor(trauma);
            Assert.IsTrue(impulses.Request(heavy, trauma, Vector3.forward, _driver.Clock.Tick), "the heavy contact is admitted");
            Assert.AreEqual(trauma, impulses.LastAdmittedTrauma, 1e-4f, "the whole heavy cap is admitted on a clean budget");

            Vector3 atContact;
            Assert.IsTrue(impulses.TrySampleOffset(out atContact), "the impulse is live on the channel the listeners mask to");
            float peak = atContact.magnitude;
            Assert.AreEqual(expected, peak, 1e-3f, "the contact frame carries the full admitted displacement");
            float peakPixels = peak * CameraImpulseBudget.SpecPixelsPerMetre;
            Assert.Greater(peakPixels, 12f, "a heavy contact has to move the frame by a legible number of rows (was 0 in cycle 1)");
            Assert.LessOrEqual(peak, CameraImpulseBudget.MaxDisplacementMetres * CameraImpulseBudget.HardCap + 1e-4f, "never past the hard cap");

            float previous = peak;
            bool sawCameraMove = false;
            bool returnedToZero = false;
            int frames = 0;
            // A batchmode PlayMode frame is about a millisecond (R-024 / D-020), so a frame count buys almost no time.
            float deadline = UnityEngine.Time.realtimeSinceStartup + (CameraImpulseService.ImpulseDurationSeconds * 4f) + 1f;
            while (UnityEngine.Time.realtimeSinceStartup < deadline && frames++ < 100000)
            {
                yield return null;
                Vector3 offset;
                float now = impulses.TrySampleOffset(out offset) ? offset.magnitude : 0f;
                Assert.LessOrEqual(now, previous + 1e-4f, "the Recoil shape decays monotonically; frame " + frames + " rose to " + now);
                Assert.LessOrEqual(now, CameraImpulseBudget.MaxDisplacementMetres * CameraImpulseBudget.HardCap + 1e-4f, "bounded on every frame");
                previous = now;
                if (Vector3.Distance(_rig.OutputCamera.transform.position, settled) > 1e-4f) sawCameraMove = true;
                if (now <= 0f && frames > 2) { returnedToZero = true; break; }
            }
            Assert.IsTrue(sawCameraMove, "the impulse reached the rendering camera through the brain, not only the manager");
            Assert.IsTrue(returnedToZero, "the impulse is bounded in time: it is gone within " + CameraImpulseService.ImpulseDurationSeconds + " s");
            Assert.GreaterOrEqual(impulses.PeakOffsetMetres, 0f, "the service records what a capture can read back");
        }

        /// <summary>
        /// The orbit-era replacement for "the target must stay below the HUD band". That rule was a composer policy; the
        /// orbit has no composition to steer. What a fight still has to guarantee is that both actors are ON SCREEN at
        /// every position the kit reaches, in all three combat modes, with the camera seated behind the player.
        /// </summary>
        [UnityTest]
        public IEnumerator BothActorsStayOnScreen_AtEveryKitPosition_InEveryCombatMode()
        {
            CameraModeService modes = _rig.Modes;
            CombatantId effigy = new CombatantId(11);
            modes.RegisterLockTarget(effigy, _boss.transform);
            yield return null;

            for (int pass = 0; pass < 3; pass++)
            {
                if (pass == 0) modes.SetSoftLockEnabled(false);            // FreeCombat
                else if (pass == 1) modes.SetSoftLockEnabled(true);        // SoftLockCombat
                else _driver.Publisher.Publish(new LockChanged(_driver.Clock.Tick, effigy, true, LockChangeReason.Toggle));
                yield return null;

                CameraMode expected = pass == 0 ? CameraMode.FreeCombat : (pass == 1 ? CameraMode.SoftLockCombat : CameraMode.HardLockCombat);
                Assert.AreEqual(expected, modes.Current, "pass " + pass);

                for (int i = 0; i < KitPlayerZ.Length; i++)
                {
                    PlaceKit(KitPlayerZ[i]);
                    // A hard lock re-aims over its own time constant, so give it real time to arrive.
                    if (expected == CameraMode.HardLockCombat) yield return new WaitForSeconds(0.5f);
                    Assert.IsTrue(modes.HasPose, "the orbit solved for " + expected + " at z " + KitPlayerZ[i]);

                    CameraPose pose = SolvedPose();
                    string where = expected + " at playerZ " + KitPlayerZ[i].ToString("0.###");
                    Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, _player.transform.position, 0.02f), where + ": the player's feet are on screen");
                    Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, _player.transform.position + Vector3.up * CameraModeService.PlayerFramingAbove, 0.02f),
                        where + ": and the top of their silhouette");
                    Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, _boss.transform.position, 0.02f), where + ": the effigy is on screen");

                    CameraModeProfile p = modes.ProfileFor(expected);
                    // Wave G: OrbitPosition strips the composition offset, which is a translation off the orbit
                    // sphere and not a change of radius. Position itself is no longer p.distance from the pivot under
                    // a hard lock, and that is the shoulder doing its job.
                    Assert.AreEqual(p.distance, Vector3.Distance(modes.LastPose.OrbitPosition, modes.LastPose.Pivot), 1e-2f,
                        where + ": a fight keeps the authored radius (no dolly)");
                    Assert.AreEqual(p.fieldOfView, _rig.OutputCamera.fieldOfView, 0.5f, where + ": the orbit never changes the FOV");
                }
            }
        }

        /// <summary>
        /// Critic cycle 1, defect 8 (E6): "hard lock neither reframes nor marks the target". D-024d makes the reframe the
        /// whole camera: the lock press swings the camera onto the bearing to the target, which is impossible to miss.
        /// </summary>
        [UnityTest]
        public IEnumerator HardLock_SwingsTheCamera_AndPublishesTheLockedTarget()
        {
            CameraModeService modes = _rig.Modes;
            CombatantId effigy = new CombatantId(11);
            CombatantId seenId = CombatantId.None;
            Transform seenPoint = null;
            int events = 0;
            bool seenLocked = false;
            modes.LockTargetChanged += (id, point, locked) => { seenId = id; seenPoint = point; seenLocked = locked; events++; };

            modes.RegisterLockTarget(effigy, _boss.transform);
            PlaceKit(-3.65f); // one backstep: where cycle 1 measured the lock press
            _rig.SetOrbit(140f);   // and pointed somewhere else entirely
            yield return null;
            Assert.AreEqual(CameraMode.SoftLockCombat, modes.Current);
            Assert.IsTrue(modes.LockedTargetId.IsNone, "soft framing is not a lock");
            Assert.IsNull(modes.LockedTargetPoint);
            float before = modes.OrbitYawDegrees;

            _driver.Publisher.Publish(new LockChanged(_driver.Clock.Tick, effigy, true, LockChangeReason.Toggle));
            yield return new WaitForSeconds(1f);

            Assert.AreEqual(CameraMode.HardLockCombat, modes.Current);
            Assert.AreEqual(1, events, "engaging the lock publishes exactly once");
            Assert.AreEqual(effigy, seenId);
            Assert.AreSame(_boss.transform, seenPoint, "presentation gets the transform to draw the marker on");
            Assert.IsTrue(seenLocked);
            Assert.AreEqual(effigy, modes.LockedTargetId);
            Assert.AreSame(_boss.transform, modes.LockedTargetPoint);
            Assert.AreEqual(effigy, modes.FramedTargetId);

            float bearing = CameraOrbitSolver.LockYawDegrees(_player.transform.position,
                modes.ProfileFor(CameraMode.HardLockCombat).pivotHeightMetres, _boss.transform.position);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(before, modes.OrbitYawDegrees)), 30f, "the lock press moved the camera, visibly");
            Assert.AreEqual(0f, Mathf.DeltaAngle(bearing, modes.OrbitYawDegrees), 2f, "onto the bearing to the target");

            CameraPose pose = SolvedPose();
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, _boss.transform.position, 0.06f), "with the target in frame");

            _driver.Publisher.Publish(new LockChanged(_driver.Clock.Tick, effigy, false, LockChangeReason.Toggle));
            yield return null;
            Assert.AreEqual(2, events, "disengaging publishes too, so the marker can be taken down");
            Assert.IsTrue(seenId.IsNone);
            Assert.IsNull(seenPoint);
            Assert.IsFalse(seenLocked);
            Assert.IsTrue(modes.LockedTargetId.IsNone);
            Assert.AreEqual(CameraMode.SoftLockCombat, modes.Current);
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
            Assert.AreEqual(CameraRigRoot.OrbitPivotName, modes.LiveCamera.Target.TrackingTarget.name,
                "the vcam tracks the rig's orbit pivot — the point the deoccluder protects — never a target group");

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
