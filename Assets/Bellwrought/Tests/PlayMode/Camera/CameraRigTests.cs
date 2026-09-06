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

        /// <summary>Places the kit's two actors and re-solves the framing for this instant (group first: it publishes in its own LateUpdate).</summary>
        private void PlaceKit(float playerZ)
        {
            _player.transform.position = new Vector3(0f, 0f, playerZ);
            _boss.transform.position = EffigyLockPoint;
            CameraModeService modes = _rig.Modes;
            if (modes.FramingGroup != null) modes.FramingGroup.DoUpdate();
            modes.UpdateFraming();
        }

        private static float RowFromTop(float ndcY)
        {
            return (1f - CameraFramingSolver.NdcToFractionFromBottom(ndcY)) * FramingLimits.ReferenceHeightPixels;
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

        /// <summary>
        /// Critic cycle 1, E12: "the floor is pixel-identical across the vigil heavy contact although CAMREQ 0.38 was logged;
        /// the admitted 0.038 m does not appear at all". The old test only asserted the offset was non-zero, so any amplitude
        /// passed. This one measures it: a heavy contact must displace the frame by a legible number of pixels on the contact
        /// frame, then decay monotonically to nothing inside the impulse duration, never exceeding the hard cap.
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

            // Recoil starts at full amplitude on the contact frame: sampled at t = 0 this is exact and frame-rate independent.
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
            // A batchmode PlayMode frame is about a millisecond (R-024 / D-020), so 60 frames is ~0.06 s and could never
            // outlast the impulse's own decay. Wait on real time, with a frame cap only as a backstop.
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
        /// Critic cycle 1, defects 8/11 (E5/E6): "after two backsteps the free camera parks the target under the HUD". Every
        /// position the kit reaches is walked in all three combat modes; both actors are projected through the pose the composer
        /// converges to and the target's crown must stay below the reserved HUD band.
        /// </summary>
        [UnityTest]
        public IEnumerator Framing_KeepsTheTargetBelowTheHudBand_AtEveryKitPosition()
        {
            CameraModeService modes = _rig.Modes;
            CombatantId effigy = new CombatantId(11);
            modes.RegisterLockTarget(effigy, _boss.transform);
            yield return null;

            float hudRow = FramingLimits.Default.TopReserved * FramingLimits.ReferenceHeightPixels;
            float hardBottomRow = (1f - FramingLimits.Default.HardBottom) * FramingLimits.ReferenceHeightPixels;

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
                    Assert.IsTrue(modes.HasFraming, "the solver ran for " + expected + " at z " + KitPlayerZ[i]);
                    FramingSolution s = modes.LastFraming;
                    string where = expected + " at playerZ " + KitPlayerZ[i].ToString("0.###");

                    float topRow = RowFromTop(s.BoxMaxY);
                    Assert.GreaterOrEqual(topRow, hudRow - 1f,
                        where + ": the target's crown must sit below the HUD band (row " + hudRow.ToString("0.0") + "); it was at row " + topRow.ToString("0.0"));
                    float feetRow = RowFromTop(s.PlayerFeetY);
                    Assert.LessOrEqual(feetRow, hardBottomRow + 1f, where + ": the player's feet stay on screen (row " + feetRow.ToString("0.0") + ")");

                    CameraModeProfile p = modes.ProfileFor(expected);
                    Assert.GreaterOrEqual(s.Distance, Mathf.Min(p.zoomMin, p.distance) - 1e-3f, where + ": dolly inside the mode zoom range");
                    Assert.LessOrEqual(s.Distance, Mathf.Max(p.zoomMax, p.distance) + 1e-3f, where + ": dolly inside the mode zoom range");
                    Assert.AreEqual(p.fieldOfView, _rig.OutputCamera.fieldOfView, 0.5f, where + ": framing never changes the FOV");
                }
            }
        }

        /// <summary>
        /// Critic cycle 1, defect 8 (E6): "hard lock neither reframes nor marks the target". The lock has to change the framing
        /// measurably and publish the target so presentation can draw a marker on it.
        /// </summary>
        [UnityTest]
        public IEnumerator HardLock_ReframesVisibly_AndPublishesTheLockedTarget()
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
            yield return null;
            Assert.AreEqual(CameraMode.SoftLockCombat, modes.Current);
            Assert.IsTrue(modes.LockedTargetId.IsNone, "soft framing is not a lock");
            Assert.IsNull(modes.LockedTargetPoint);
            PlaceKit(-3.65f);
            FramingSolution soft = modes.LastFraming;

            _driver.Publisher.Publish(new LockChanged(_driver.Clock.Tick, effigy, true, LockChangeReason.Toggle));
            yield return null;
            Assert.AreEqual(CameraMode.HardLockCombat, modes.Current);
            Assert.AreEqual(1, events, "engaging the lock publishes exactly once");
            Assert.AreEqual(effigy, seenId);
            Assert.AreSame(_boss.transform, seenPoint, "presentation gets the transform to draw the marker on");
            Assert.IsTrue(seenLocked);
            Assert.AreEqual(effigy, modes.LockedTargetId);
            Assert.AreSame(_boss.transform, modes.LockedTargetPoint);
            Assert.AreEqual(effigy, modes.FramedTargetId);

            PlaceKit(-3.65f);
            FramingSolution locked = modes.LastFraming;
            float softCentre = 0.5f * (soft.BoxMinY + soft.BoxMaxY);
            float lockedCentre = 0.5f * (locked.BoxMinY + locked.BoxMaxY);
            float movedPixels = Mathf.Abs(softCentre - lockedCentre) * 0.5f * FramingLimits.ReferenceHeightPixels;
            Assert.Greater(movedPixels, 40f, "the lock reframe has to be visible; the pair's centre moved only " + movedPixels.ToString("0.0") + " px");
            Assert.Less(Mathf.Abs(lockedCentre + 2f * modes.ProfileFor(CameraMode.HardLockCombat).screenPosition.y), 0.05f,
                "hard lock composes on the centre of the pair (§7 lock framing)");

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
