// Bellwrought.Tests.EditMode.Camera — Wave G lane G1, defect 1: the camera used to spin on its own, indefinitely.
//
// WHY THIS SUITE EXISTS AND WHY IT SIMULATES THE WHOLE LOOP. The defect was not in any one function. It was a closed
// positive-feedback loop across three lanes:
//
//     movement world direction = rotate(camera planar yaw) x stick        Input/StickResponse.ToWorld
//     unlocked facing target   = that world direction                     Player/PlayerStateMachine.FacingTargetYaw
//     auto-recentre home       = the player's facing                      Camera/CameraOrbitState.Tick
//
// No single unit test could see it, because every link is correct on its own. So every case here closes the loop by
// hand: it solves the real pose, reads the RENDERED planar yaw off it (which is what ICameraFrame publishes and what
// the movement stick is actually rotated by), derives the player's facing from that yaw plus a held stick angle, and
// feeds that facing back into the camera — which is exactly what the game does, one frame at a time.
//
// THE ACCEPTANCE TEST THE WAVE G SPEC NAMES IS AHeldStrafeDriftsTheCameraExactlyZeroDegrees. It is a one-line repro
// (hold a strafe, unlocked, for three seconds, measure the yaw drift) and it must read zero.
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("G1")]
    [Category("Camera")]
    public sealed class CameraDriftTests
    {
        private const float Dt = 1f / 60f;
        private const float PlayerSpeed = 4.2f;      // roughly PlayerBaseline.BaseMoveSpeed; only the sign matters here

        /// <summary>One frame of the real loop. Returns the rendered planar yaw the movement frame is built from.</summary>
        private static float StepClosedLoop(ref CameraOrbitState orbit, CameraModeProfile p, in CameraOrbitTuning t,
                                            ref Vector3 playerRoot, float stickAngleDegrees, bool move,
                                            bool hasTarget, Vector3 targetPoint)
        {
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = playerRoot,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = p.distance,
                YawDegrees = orbit.YawDegrees,
                PitchDegrees = orbit.PitchDegrees,
                GroundY = playerRoot.y,
                GroundClearance = p.groundClearanceMetres
            };
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            float renderedYaw = pose.PlanarYawDegrees;

            // Input + Player, in one line each. This is the half of the loop that does not live in Bellwrought.Camera.
            float facing = CameraOrbitState.Wrap180(renderedYaw + stickAngleDegrees);
            if (move)
            {
                float rad = facing * Mathf.Deg2Rad;
                playerRoot += new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * (PlayerSpeed * Dt);
            }

            float lockYaw = hasTarget
                ? CameraOrbitSolver.LockYawDegrees(playerRoot, p.pivotHeightMetres, targetPoint)
                : orbit.YawDegrees;
            orbit.Tick(Dt, in t, facing, hasTarget, lockYaw);
            return renderedYaw;
        }

        /// <summary>
        /// The law this file deleted, kept so every assertion can state what it replaced instead of asserting a bare
        /// number: home = Lerp(playerFacing, bearing, weight), eased at recenterSeconds.
        /// </summary>
        private static float PreWaveGTotalTurn(float stickAngleDegrees, float weight, float bearing,
                                               float recenterSeconds, float seconds)
        {
            float yaw = 0f, turned = 0f;
            float k = 1f - Mathf.Exp(-Dt / recenterSeconds);
            for (int i = 0; i < Mathf.RoundToInt(seconds / Dt); i++)
            {
                float facing = yaw + stickAngleDegrees;
                float home = weight > 0f ? Mathf.LerpAngle(facing, bearing, weight) : facing;
                float step = CameraOrbitState.Wrap180(home - yaw) * k;
                yaw += step;
                turned += Mathf.Abs(step);
            }
            return turned;
        }

        // ------------------------------------------------------------------ the acceptance test

        [Test]
        public void AHeldStrafeDriftsTheCameraExactlyZeroDegrees()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            const float StrafeDegrees = 90f;                       // a pure strafe: the stick is 90 degrees off forward
            for (int i = 0; i < 180; i++)                           // three seconds at 60 fps
                StepClosedLoop(ref orbit, p, in t, ref root, StrafeDegrees, true, false, Vector3.zero);

            float drift = Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - 0f));
            float before = PreWaveGTotalTurn(StrafeDegrees, 0f, 0f, p.recenterSeconds, 3f);
            Assert.AreEqual(0f, drift, 1e-4f,
                "THE Wave G acceptance test. Hold a pure strafe, unlocked, for three seconds: the camera's yaw drift "
                + "must be zero. It measured " + drift.ToString("0.0000") + " degrees; under the law this replaced it "
                + "was " + before.ToString("0.0") + " degrees (" + (StrafeDegrees / p.recenterSeconds).ToString("0")
                + " deg/s, forever, because the recentre home was the player's facing and the player's facing was the "
                + "camera's own yaw plus the stick angle).");
            Assert.AreEqual(0f, orbit.YawDegrees, 1e-4f, "and it is still exactly where the player left it");
        }

        [Test]
        public void AHeldDiagonalNoLongerTurnsTheCameraAtAll_OverEightSeconds()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            float turned = 0f;
            float previous = orbit.YawDegrees;
            for (int i = 0; i < 480; i++)
            {
                StepClosedLoop(ref orbit, p, in t, ref root, 45f, true, false, Vector3.zero);
                turned += Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - previous));
                previous = orbit.YawDegrees;
            }
            float before = PreWaveGTotalTurn(45f, 0f, 0f, p.recenterSeconds, 8f);
            Assert.Greater(before, 500f, "sanity: the law this replaced really did run away");
            Assert.AreEqual(0f, turned, 1e-3f,
                "a held 45-degree diagonal turned the camera " + before.ToString("0") + " degrees in eight seconds "
                + "before Wave G and turns it " + turned.ToString("0.000") + " now");
        }

        [Test]
        public void ThePitchStillEasesHome_BecauseItsHomeIsAConstantAndNeverWasPartOfTheLoop()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            orbit.SnapTo(0f, p.restPitchDegrees, in t);
            orbit.AddPitch(30f, in t);
            Assert.AreEqual(p.restPitchDegrees + 30f, orbit.PitchDegrees, 1e-3f);

            for (int i = 0; i < 480; i++)
                StepClosedLoop(ref orbit, p, in t, ref root, 90f, true, false, Vector3.zero);

            Assert.AreEqual(p.restPitchDegrees, orbit.PitchDegrees, 0.5f,
                "look-down still drifts back after the hold: the rest pitch is a mode constant, so that ease converges");
            Assert.AreEqual(0f, orbit.YawDegrees, 1e-4f, "and it does not drag the yaw with it");
        }

        // ------------------------------------------------------------------ soft lock: the default whenever a boss exists

        [Test]
        public void SoftLock_SettlesOnTheBossBearing_NotEightyThreeDegreesOffIt()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.SoftLockCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            Assert.IsFalse(t.LockDrivesYaw, "soft lock is an assist, not a lock");

            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            Vector3 boss = new Vector3(0f, 1.3f, 5f);              // due north of the player, bearing 0
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            // A held 45-degree diagonal, the case the audit measured as parking the camera outside its own frustum.
            // The player is pinned so the bearing is a constant and the only thing that can move the camera is the law.
            for (int i = 0; i < 600; i++)
                StepClosedLoop(ref orbit, p, in t, ref root, 45f, false, true, boss);

            float bearing = CameraOrbitSolver.LockYawDegrees(root, p.pivotHeightMetres, boss);
            float error = Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - bearing));
            float equilibriumBefore = (1f - p.lockYawWeight) / p.lockYawWeight * 45f;   // bearing + 1.857 theta
            Assert.Greater(equilibriumBefore, 80f, "sanity: the blend-of-two-homes law parked the camera 83.6 degrees off");

            Assert.Less(error, 1f,
                "soft lock settles ON the bearing (" + error.ToString("0.00") + " degrees off). The law this replaced "
                + "rested at bearing + " + equilibriumBefore.ToString("0.0") + " degrees, which is outside the 44.6-degree "
                + "horizontal half-FOV: the boss left the frame and stayed out.");

            // And the frustum test itself, because that is the symptom Joel actually reported.
            CameraPose pose = SolvedPose(p, root, orbit);
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, boss, 0.06f), "the boss is in the safe frame");
        }

        [Test]
        public void SoftLock_TracksABossTheStrafeIsCirclingRatherThanRunningAwayFromIt()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.SoftLockCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = new Vector3(0f, 0f, -4f);
            Vector3 boss = new Vector3(0f, 1.3f, 0f);
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            for (int i = 0; i < 600; i++)
                StepClosedLoop(ref orbit, p, in t, ref root, 90f, true, true, boss);

            float bearing = CameraOrbitSolver.LockYawDegrees(root, p.pivotHeightMetres, boss);
            float lag = Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - bearing));

            // The requirement is NOT zero error. A soft assist is a first-order lag with a 1.71 s time constant
            // (recenterSeconds / weight) following a bearing the player is rotating by circling, so it trails by a
            // bounded amount and settles there — measured at 18.0 degrees against a 44.6-degree horizontal half-FOV.
            // What matters is that the error is BOUNDED and the boss is on screen, which is exactly what the law this
            // replaced could not say: its error grew without limit because the home moved with the camera.
            Assert.Less(lag, 25f,
                "a circling strafe leaves the camera " + lag.ToString("0.0") + " degrees behind the bearing, and it "
                + "stays there; it does not accumulate");
            CameraPose pose = SolvedPose(p, root, orbit);
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, boss, 0.06f),
                "ten seconds of circling and the boss is still on screen — which is the actual requirement");
        }

        [Test]
        public void SoftLockStrength_ScalesTheRate_AndZeroIsNoAssistAtAll()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.SoftLockCombat);
            Vector3 root = Vector3.zero;
            Vector3 boss = new Vector3(5f, 1.3f, 0f);

            float[] settled = new float[3];
            float[] strengths = { 1f, 0.35f, 0f };
            for (int s = 0; s < strengths.Length; s++)
            {
                CameraOrbitTuning t = p.OrbitTuning(true, strengths[s]);
                CameraOrbitState orbit = default;
                Vector3 r = root;
                orbit.SnapTo(0f, p.restPitchDegrees, in t);
                for (int i = 0; i < 120; i++) StepClosedLoop(ref orbit, p, in t, ref r, 0f, false, true, boss);
                settled[s] = Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees));
            }
            Assert.Greater(settled[0], settled[1], "a stronger assist has turned further after two seconds");
            Assert.AreEqual(0f, settled[2], 1e-4f, "softLockStrength 0 moves the camera not at all");
        }

        // ------------------------------------------------------------------ the recentre button

        [Test]
        public void TheRecentreButton_TerminatesEvenWhileTheStrafeIsHeld()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            orbit.SnapTo(140f, p.restPitchDegrees + 20f, in t);
            orbit.Recenter();

            float expectedHome = float.NaN;
            int frames = 0;
            while (orbit.IsRecentering && frames < 600)
            {
                if (frames == 0)
                {
                    // The home is latched on the first tick, from the facing the player has at that instant.
                    expectedHome = CameraOrbitState.Wrap180(140f + 90f);
                }
                StepClosedLoop(ref orbit, p, in t, ref root, 90f, true, false, Vector3.zero);
                frames++;
            }

            Assert.IsFalse(orbit.IsRecentering,
                "the ease terminates. Un-latched it could not: the home was the player's facing, the facing was the "
                + "camera's yaw plus 90 degrees, and it ran at 150 deg/s until the stick was released.");
            Assert.Less(frames * Dt, CameraOrbitState.RecenterTimeoutSeconds,
                "and it terminates by ARRIVING, not by hitting the safety timeout");
            Assert.AreEqual(expectedHome, orbit.YawDegrees, 1.0f,
                "it drives to the constant it latched, not to a home that moves with it");
        }

        [Test]
        public void PlayerInputCancelsARecentre_AndTheLatchGoesWithIt()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            CameraOrbitState orbit = default;
            Vector3 root = Vector3.zero;
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            orbit.Recenter();
            StepClosedLoop(ref orbit, p, in t, ref root, 90f, false, false, Vector3.zero);
            Assert.IsTrue(orbit.IsRecentering);
            orbit.AddYaw(5f, in t);
            Assert.IsFalse(orbit.IsRecentering, "touching the stick is the player taking the camera back");

            // Re-pressing it latches a NEW home rather than resuming the old one.
            orbit.SnapTo(100f, p.restPitchDegrees, in t);
            orbit.Recenter();
            StepClosedLoop(ref orbit, p, in t, ref root, 0f, false, false, Vector3.zero);
            Assert.AreEqual(100f, orbit.RecenterHomeDegrees, 1f, "the latch is taken fresh on every press");
        }

        // ------------------------------------------------------------------ defect 5: acquisition is a turn, not a cut

        [Test]
        public void LockAcquisition_IsRateLimited_AndNeverLeadsTheRenderedYaw()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            Assert.Greater(p.lockMaxTurnDegreesPerSecond, 0f, "the ceiling exists");

            Vector3 root = Vector3.zero;
            Vector3 boss = new Vector3(0f, 1.3f, 6f);              // bearing 0
            CameraOrbitState orbit = default;
            orbit.SnapTo(180f, p.restPitchDegrees, in t);          // the worst case: pointed exactly away

            float worstStepDegrees = 0f;
            float worstMovementFrameJump = 0f;
            float previousRendered = float.NaN;
            float arrivedAfter = -1f;
            float mostlyThereAfter = -1f;

            for (int i = 0; i < 240; i++)
            {
                float before = orbit.YawDegrees;
                float lockYaw = CameraOrbitSolver.LockYawDegrees(root, p.pivotHeightMetres, boss);
                orbit.Tick(Dt, in t, 0f, true, lockYaw);
                worstStepDegrees = Mathf.Max(worstStepDegrees, Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - before)));

                OrbitRequest r = new OrbitRequest
                {
                    PlayerRoot = root, PivotHeight = p.pivotHeightMetres, LookHeightOffset = p.lookHeightOffsetMetres,
                    Radius = p.distance, YawDegrees = orbit.YawDegrees, PitchDegrees = orbit.PitchDegrees,
                    GroundY = 0f, GroundClearance = p.groundClearanceMetres,
                    ShoulderMetres = p.shoulderMetres, CompositionRaiseMetres = p.compositionRaiseMetres,
                    AimOverride = CameraOrbitSolver.LockAimPoint(root, p.pivotHeightMetres, boss, p.lockMidBias,
                                                                 p.lockAimMaxAheadMetres, orbit.YawDegrees),
                    HasAimOverride = true
                };
                OrbitPose pose = CameraOrbitSolver.Solve(in r);
                float rendered = pose.PlanarYawDegrees;

                // The aim is built on the camera's own yaw, so the rendered yaw can never lead the orbit yaw — which
                // matters because the rendered yaw is what rotates the movement stick.
                Assert.AreEqual(0f, Mathf.Abs(CameraOrbitState.Wrap180(rendered - orbit.YawDegrees)), 0.05f,
                    "frame " + i + ": the lock aim stayed in the vertical plane through the camera and the pivot");

                if (!float.IsNaN(previousRendered))
                    worstMovementFrameJump = Mathf.Max(worstMovementFrameJump,
                        Mathf.Abs(CameraOrbitState.Wrap180(rendered - previousRendered)));
                previousRendered = rendered;

                float remaining = Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - lockYaw));
                if (mostlyThereAfter < 0f && remaining < 18f) mostlyThereAfter = (i + 1) * Dt;
                if (arrivedAfter < 0f && remaining < 1f) arrivedAfter = (i + 1) * Dt;
            }

            float ceiling = p.lockMaxTurnDegreesPerSecond * Dt;
            Assert.LessOrEqual(worstStepDegrees, ceiling + 1e-3f,
                "the worst single frame turned " + worstStepDegrees.ToString("0.00") + " degrees against a ceiling of "
                + ceiling.ToString("0.00") + ". Uncapped, a 0.12 s time constant turns 23.34 degrees on the first frame "
                + "of a 180-degree acquisition, which is 1400 deg/s.");
            Assert.LessOrEqual(worstMovementFrameJump, ceiling + 1e-3f,
                "and the movement frame, which is rotated by the RENDERED yaw, moved at most that far too (it was "
                + "measured at up to 27.5 degrees on the acquiring frame)");
            Assert.Greater(arrivedAfter, 0f, "it still arrives");
            // Two numbers, because they answer two different questions. The visible swing — 90% of a full 180-degree
            // reversal — is over in about a third of a second; the last degree is the 0.12 s exponential settling and
            // nobody can see it. Asserting only the second would make a fast turn look slow.
            Assert.Less(mostlyThereAfter, 0.45f,
                "90% of a full 180-degree acquisition is done in " + mostlyThereAfter.ToString("0.00") + " s");
            Assert.Less(arrivedAfter, 0.85f,
                "and it is settled to within a degree in " + arrivedAfter.ToString("0.00") + " s — a turn a player can "
                + "read, not a cut they cannot");
        }

        [Test]
        public void ALockThatIsAlreadyOnTarget_StillTracksAMovingBossWithoutTheCeilingBinding()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            CameraOrbitTuning t = p.OrbitTuning(true);
            Vector3 root = Vector3.zero;
            CameraOrbitState orbit = default;
            orbit.SnapTo(0f, p.restPitchDegrees, in t);

            // A boss orbiting the player at 4 m and 90 deg/s: faster than anything in the kit, well under the ceiling.
            float angle = 0f;
            for (int i = 0; i < 240; i++)
            {
                angle += 90f * Dt;
                float rad = angle * Mathf.Deg2Rad;
                Vector3 boss = new Vector3(Mathf.Sin(rad) * 4f, 1.3f, Mathf.Cos(rad) * 4f);
                orbit.Tick(Dt, in t, 0f, true, CameraOrbitSolver.LockYawDegrees(root, p.pivotHeightMetres, boss));
            }
            float finalRad = angle * Mathf.Deg2Rad;
            Vector3 finalBoss = new Vector3(Mathf.Sin(finalRad) * 4f, 1.3f, Mathf.Cos(finalRad) * 4f);
            float bearing = CameraOrbitSolver.LockYawDegrees(root, p.pivotHeightMetres, finalBoss);
            Assert.Less(Mathf.Abs(CameraOrbitState.Wrap180(orbit.YawDegrees - bearing)), 12f,
                "the ceiling is a ceiling on ACQUISITION, not a leash on tracking: a boss circling at 90 deg/s is "
                + "followed at the lock's own 0.12 s time constant");
        }

        private static CameraPose SolvedPose(CameraModeProfile p, Vector3 root, CameraOrbitState orbit)
        {
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = root, PivotHeight = p.pivotHeightMetres, LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = p.distance, YawDegrees = orbit.YawDegrees, PitchDegrees = orbit.PitchDegrees,
                GroundY = root.y, GroundClearance = p.groundClearanceMetres
            };
            return CameraProjection.ToPose(CameraOrbitSolver.Solve(in r), p.fieldOfView, CameraFrameMath.SafeAspect);
        }
    }
}
