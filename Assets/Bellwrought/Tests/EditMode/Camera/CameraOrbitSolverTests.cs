// Bellwrought.Tests.EditMode.Camera — the orbit pose itself (D-024a/D-024b, Wave E).
//
// This suite is the replacement for CameraFramingSolverTests: the composer model it proved is gone, and what has to be
// proven now is the inversion. Position orbits the player; the look direction is derived from where the position landed.
// The three properties that matter most are (1) the radius is honoured from the PIVOT, not the feet, (2) the planar yaw
// of the derived rotation equals the requested yaw exactly — which is what keeps camera-relative movement correct at
// every pitch, and is the one thing this rewrite could not be allowed to break — and (3) the camera never goes
// underground however far the player looks up.
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraOrbitSolverTests
    {
        private static OrbitRequest Combat(Vector3 playerRoot, float yaw, float pitch)
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            return new OrbitRequest
            {
                PlayerRoot = playerRoot,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = p.distance,
                YawDegrees = yaw,
                PitchDegrees = pitch,
                GroundY = playerRoot.y,
                GroundClearance = p.groundClearanceMetres
            };
        }

        [Test]
        public void TheCameraOrbitsThePivotAtTheRadius_AndTheLookIsDerived()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            for (int yaw = -180; yaw < 180; yaw += 15)
            {
                OrbitRequest r = Combat(new Vector3(2f, 0f, -3f), yaw, p.restPitchDegrees);
                OrbitPose pose = CameraOrbitSolver.Solve(in r);
                Assert.AreEqual(p.distance, Vector3.Distance(pose.Position, pose.Pivot), 1e-3f, "radius from the pivot at yaw " + yaw);
                Vector3 toAim = (pose.AimPoint - pose.Position).normalized;
                Assert.Greater(Vector3.Dot(pose.Rotation * Vector3.forward, toAim), 0.9999f, "the rotation looks at the aim point at yaw " + yaw);
                Assert.AreEqual(0f, (pose.Rotation.eulerAngles.z + 540f) % 360f - 180f, 1e-3f, "no roll");
            }
        }

        [Test]
        public void PlanarYawOfTheDerivedRotation_EqualsTheRequestedYaw_AtEveryPitch()
        {
            // THE load-bearing property. StickResponse.ToWorld rotates the movement stick by ICameraFrame.PlanarYawDegrees,
            // which is read off the rendered rotation. If deriving the look direction perturbed the planar yaw, every
            // pitch change would quietly rotate the player's movement.
            for (int pitch = -20; pitch <= 58; pitch += 6)
            {
                for (int yaw = -180; yaw < 180; yaw += 30)
                {
                    OrbitRequest r = Combat(new Vector3(-4f, 0f, 7f), yaw, pitch);
                    OrbitPose pose = CameraOrbitSolver.Solve(in r);
                    float planar = CameraFrameMath.PlanarYawDegrees(pose.Rotation);
                    Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, planar), 1e-2f, "yaw " + yaw + " pitch " + pitch);
                }
            }
        }

        [Test]
        public void PositivePitchLooksDown_AndRaisesTheCamera()
        {
            OrbitPose level = CameraOrbitSolver.Solve(Combat(Vector3.zero, 0f, 0f));
            OrbitPose down = CameraOrbitSolver.Solve(Combat(Vector3.zero, 0f, 40f));
            Assert.Greater(down.Position.y, level.Position.y, "looking down puts the camera above the player");
            Assert.Greater(CameraOrbitSolver.PitchOfDirection(down.Rotation * Vector3.forward), 0f);
            Assert.Less((down.Rotation * Vector3.forward).y, 0f, "and the look direction points downward");
        }

        [Test]
        public void TheCameraNeverGoesUnderground_HoweverFarThePlayerLooksUp()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            bool sawClamp = false;
            for (float pitch = p.pitchMinDegrees; pitch <= p.pitchMaxDegrees; pitch += 1f)
            {
                OrbitRequest r = Combat(new Vector3(0f, 3f, 0f), 20f, pitch);   // a floor 3 m up, to prove it is relative
                OrbitPose pose = CameraOrbitSolver.Solve(in r);
                Assert.GreaterOrEqual(pose.Position.y, 3f + p.groundClearanceMetres - 1e-3f, "pitch " + pitch);
                if (pose.GroundClamped) sawClamp = true;
                // Even clamped, the camera still looks at the player: that is what makes the clamp a slide, not a jump.
                Vector3 toAim = (pose.AimPoint - pose.Position).normalized;
                Assert.Greater(Vector3.Dot(pose.Rotation * Vector3.forward, toAim), 0.9999f);
            }
            Assert.IsTrue(sawClamp, "at 4 m with a 1.55 m pivot the up-limit really does reach the floor; if this stops being true the clamp has become dead code");
        }

        [Test]
        public void GroundClamp_KeepsThePlanarYaw()
        {
            OrbitRequest r = Combat(Vector3.zero, 137f, -20f);
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            Assert.IsTrue(pose.GroundClamped);
            Assert.AreEqual(0f, Mathf.DeltaAngle(137f, CameraFrameMath.PlanarYawDegrees(pose.Rotation)), 1e-2f,
                "sliding the camera up the floor must not rotate the player's movement frame");
        }

        [Test]
        public void Bearing_AndPitchOfDirection_AreInverses()
        {
            Assert.AreEqual(0f, CameraOrbitSolver.BearingDegrees(Vector3.zero, new Vector3(0f, 0f, 5f)), 1e-3f);
            Assert.AreEqual(90f, CameraOrbitSolver.BearingDegrees(Vector3.zero, new Vector3(5f, 0f, 0f)), 1e-3f);
            Assert.AreEqual(180f, Mathf.Abs(CameraOrbitSolver.BearingDegrees(Vector3.zero, new Vector3(0f, 0f, -5f))), 1e-3f);
            Assert.AreEqual(0f, CameraOrbitSolver.BearingDegrees(Vector3.zero, Vector3.up), 1e-3f, "a vertical stack has no bearing");

            Assert.AreEqual(0f, CameraOrbitSolver.PitchOfDirection(Vector3.forward), 1e-3f);
            Assert.AreEqual(90f, CameraOrbitSolver.PitchOfDirection(Vector3.down), 1e-3f);
            Assert.AreEqual(-90f, CameraOrbitSolver.PitchOfDirection(Vector3.up), 1e-3f);
            for (int pitch = -40; pitch <= 60; pitch += 10)
                Assert.AreEqual(pitch, CameraOrbitSolver.PitchOfDirection(Quaternion.Euler(pitch, 33f, 0f) * Vector3.forward), 1e-2f);
        }

        // ------------------------------------------------------------------ D-024d

        [Test]
        public void LockYaw_PutsTheTargetStraightAheadWithThePlayerBetween()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            Vector3 player = new Vector3(3f, 0f, 1f);
            Vector3 boss = new Vector3(3f, 1.3f, 9f);   // due north of the player
            float yaw = CameraOrbitSolver.LockYawDegrees(player, p.pivotHeightMetres, boss);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, yaw), 1e-2f);

            OrbitRequest r = Combat(player, yaw, p.restPitchDegrees);
            r.Radius = p.distance;
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            Assert.Less(pose.Position.z, player.z, "the camera is on the far side of the player from the target");
            float toBoss = CameraOrbitSolver.BearingDegrees(pose.Position, boss);
            Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, toBoss), 1e-2f, "camera, player and target are collinear in plan");
        }

        [Test]
        public void LockAim_SitsBetweenThePlayerAndTheTarget_AndRisesWithATallOne()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            Vector3 player = new Vector3(1f, 0f, 1f);
            Vector3 pivot = player + Vector3.up * p.pivotHeightMetres;
            Vector3 low = new Vector3(1f, 0.4f, 7f);
            Vector3 tall = new Vector3(1f, 4.5f, 7f);

            Vector3 aimLow = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, low, p.lockMidBias);
            Vector3 aimTall = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, tall, p.lockMidBias);
            Assert.Less(aimLow.y, pivot.y, "a low target pulls the aim down");
            Assert.Greater(aimTall.y, pivot.y, "a tall one pulls it up");
            Assert.AreEqual(Mathf.Lerp(pivot.z, 7f, p.lockMidBias), aimLow.z, 1e-3f, "and it sits on the line between the two");
        }

        [Test]
        public void LockAim_NeverPerturbsThePlanarYaw_BecauseItStaysInThePlane()
        {
            // The aim override is the one thing in this file that could rotate the camera off the yaw it was asked for,
            // which would quietly rotate the player's movement frame. It cannot, because a hard lock makes the camera,
            // the player and the target collinear in plan — and that is checked rather than asserted.
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            Vector3 player = new Vector3(-2f, 0f, 4f);
            for (float bearing = -180f; bearing < 180f; bearing += 17f)
            {
                for (float separation = 1.5f; separation <= 14f; separation += 2.5f)
                {
                    float rad = bearing * Mathf.Deg2Rad;
                    Vector3 lockPoint = player + new Vector3(Mathf.Sin(rad) * separation, 1.3f, Mathf.Cos(rad) * separation);
                    float yaw = CameraOrbitSolver.LockYawDegrees(player, p.pivotHeightMetres, lockPoint);
                    OrbitRequest r = Combat(player, yaw, p.restPitchDegrees);
                    r.Radius = p.distance;
                    r.AimOverride = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, lockPoint, p.lockMidBias);
                    r.HasAimOverride = true;
                    OrbitPose pose = CameraOrbitSolver.Solve(in r);
                    Assert.AreEqual(0f, Mathf.DeltaAngle(yaw, CameraFrameMath.PlanarYawDegrees(pose.Rotation)), 1e-2f,
                        "bearing " + bearing + " separation " + separation);
                    Assert.AreEqual(r.AimOverride, pose.AimPoint, "the solve looks at the point it was given");
                }
            }
        }

        [Test]
        public void Approach_IsAFrameRateIndependentTimeConstant()
        {
            // One time constant of exponential approach covers 1 - 1/e of the gap, whatever the step size.
            float coarse = 0f, fine = 0f;
            for (int i = 0; i < 6; i++) coarse = Mathf.Lerp(coarse, 1f, CameraOrbitSolver.Approach(0.3f, 0.05f));
            for (int i = 0; i < 30; i++) fine = Mathf.Lerp(fine, 1f, CameraOrbitSolver.Approach(0.3f, 0.01f));
            Assert.AreEqual(1f - 1f / Mathf.Exp(1f), coarse, 1e-3f);
            Assert.AreEqual(coarse, fine, 1e-3f, "30 small steps land where 6 large ones do");
            Assert.AreEqual(1f, CameraOrbitSolver.Approach(0f, 0.016f), 1e-6f, "a zero time constant snaps");
            Assert.AreEqual(0f, CameraOrbitSolver.Approach(0.3f, 0f), 1e-6f,
                "a zero-length frame moves nothing: the service re-solves the pose on every setter call, and a refresh with no time in it must not teleport the camera");
        }
    }
}
