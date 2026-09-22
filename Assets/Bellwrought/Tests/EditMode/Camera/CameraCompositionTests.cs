// Bellwrought.Tests.EditMode.Camera — Wave G lane G1, defect 4: the locked composition stacked the player on the boss.
//
// WHAT WAS WRONG, MEASURED BEFORE ANYTHING WAS WRITTEN. Wave E's hard lock made the camera, the player's pivot and the
// target's lock point COLLINEAR IN PLAN by construction (the yaw IS the bearing) and then added no lateral term, so
// both actors projected to x = 0 — dead centre, always, at every range and every bearing. Vertically they were just as
// stacked: the player's head sat at 46.8-54.2% of frame height and the target's lock point at 48.1-49.5%, i.e. the
// player's head was ON the boss's chest. There was no shoulder-offset term anywhere in the rig to tune, so this suite
// exists to measure the mechanism that was built, not to re-tune numbers that could not express the composition.
//
// THE MECHANISM, AND WHY IT IS A TRANSLATION. The look direction may not move: ICameraFrame.PlanarYawDegrees publishes
// the rendered yaw and StickResponse.ToWorld rotates the movement stick by it, so yawing the camera to compose the
// frame would send the player off at an angle to the boss. A pure TRANSLATION of the camera, with the rotation left
// alone, is the only construction that composes the frame for free — and it happens to be the right one anyway,
// because it separates the actors by PARALLAX: the near player moves off centre by s/R and the far target by only
// s/(R+D), so the two stop projecting to the same place. The vertical is bought with the orbit PITCH rather than with
// a vertical translation, because pitch climbs the orbit sphere AND tilts down, which keeps the player's feet in shot.
using System.Text;
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("G1")]
    [Category("Camera")]
    public sealed class CameraCompositionTests
    {
        /// <summary>Metres from the target's lock point down to its feet (CameraModeService.TargetFramingBelow).</summary>
        private const float LockHeight = 1.3f;
        private const float MorrowfangArenaRadius = 12.5f;

        private struct Shot
        {
            public float PlayerX, PlayerHeadY, PlayerFeetY;
            public float TargetX, TargetLockY, TargetCrownY;
            public Vector2 WorstNdc;
        }

        /// <summary>The shipped hard lock, solved exactly as CameraModeService.UpdateOrbit solves it.</summary>
        private static Shot Frame(CameraModeProfile p, float separation, bool useWaveGTerms)
        {
            Vector3 player = Vector3.zero;
            Vector3 lockPoint = new Vector3(0f, LockHeight, separation);
            float yaw = CameraOrbitSolver.LockYawDegrees(player, p.pivotHeightMetres, lockPoint);
            float pitch = useWaveGTerms ? p.restPitchDegrees : 10f;

            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = player,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = p.distance,
                YawDegrees = yaw,
                PitchDegrees = pitch,
                GroundY = 0f,
                GroundClearance = p.groundClearanceMetres,
                ShoulderMetres = useWaveGTerms ? p.shoulderMetres : 0f,
                CompositionRaiseMetres = useWaveGTerms ? p.compositionRaiseMetres : 0f,
                HasAimOverride = true,
                AimOverride = useWaveGTerms
                    ? CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, lockPoint, p.lockMidBias, p.lockAimMaxAheadMetres, yaw)
                    : CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, lockPoint, p.lockMidBias)
            };
            CameraPose pose = CameraProjection.ToPose(CameraOrbitSolver.Solve(in r), p.fieldOfView, CameraFrameMath.SafeAspect);

            Shot s;
            s.PlayerX = FromLeft(pose, player + Vector3.up * (CameraModeService.PlayerFramingAbove * 0.5f)).x;
            s.PlayerHeadY = FromLeft(pose, player + Vector3.up * CameraModeService.PlayerFramingAbove).y;
            s.PlayerFeetY = FromLeft(pose, player).y;
            s.TargetX = FromLeft(pose, lockPoint).x;
            s.TargetLockY = FromLeft(pose, lockPoint).y;
            s.TargetCrownY = FromLeft(pose, lockPoint + Vector3.up * CameraModeService.TargetFramingAbove).y;
            s.WorstNdc = WorstExtent(in pose, player, lockPoint);
            return s;
        }

        /// <summary>Screen position as (percent from the LEFT, percent from the TOP), the way a frame is read.</summary>
        private static Vector2 FromLeft(in CameraPose pose, Vector3 world)
        {
            Vector2 ndc;
            Assert.IsTrue(CameraFrameMath.TryProject(in pose, world, out ndc), "point is behind the camera");
            return new Vector2(50f * (ndc.x + 1f), 50f * (1f - ndc.y));
        }

        /// <summary>Largest |ndc| reached by any extent point of either actor. 1.0 is the frame edge; 0.90 is the 16:9 safe band.</summary>
        private static Vector2 WorstExtent(in CameraPose pose, Vector3 player, Vector3 lockPoint)
        {
            FramedBox box = CameraProjection.ProjectPair(in pose,
                new FramingSubject(player, CameraModeService.PlayerGroupRadius, CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow),
                new FramingSubject(lockPoint, CameraModeService.TargetGroupRadius, CameraModeService.TargetFramingAbove, CameraModeService.TargetFramingBelow));
            Assert.IsTrue(box.Valid, "neither actor is behind the camera");
            return new Vector2(Mathf.Max(Mathf.Abs(box.MinX), Mathf.Abs(box.MaxX)),
                               Mathf.Max(Mathf.Abs(box.MinY), Mathf.Abs(box.MaxY)));
        }

        private static string Table(CameraModeProfile p, bool waveG)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(waveG ? "\nWAVE G" : "\nWAVE E (shipped)")
              .Append("  radius ").Append(p.distance).Append(" m, pitch ").Append(waveG ? p.restPitchDegrees : 10f)
              .Append(" deg, shoulder ").Append(waveG ? p.shoulderMetres : 0f).Append(" m, aim cap ")
              .Append(waveG ? p.lockAimMaxAheadMetres : 0f).Append(" m\n");
            sb.Append("  sep |  player x% head y% feet y% |  boss x% lock y% crown y% |  dx%w  dy%h\n");
            float[] seps = { 2f, 4f, 8f, 12f };
            for (int i = 0; i < seps.Length; i++)
            {
                Shot s = Frame(p, seps[i], waveG);
                sb.AppendFormat(" {0,4:0.0} | {1,9:0.0} {2,7:0.0} {3,7:0.0} | {4,8:0.0} {5,7:0.0} {6,8:0.0} | {7,5:0.0} {8,5:0.0}\n",
                    seps[i], s.PlayerX, s.PlayerHeadY, s.PlayerFeetY, s.TargetX, s.TargetLockY, s.TargetCrownY,
                    s.PlayerX - s.TargetX, s.PlayerHeadY - s.TargetLockY);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ the table

        [Test]
        public void TheLockedCompositionSeparatesTheTwoActors_AtTwoFourEightAndTwelveMetres()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            string evidence = Table(p, false) + Table(p, true);

            // 3 m is in the list because it is the melee range — where the fight actually happens, and the range the
            // vertical case below is weakest at, so the horizontal number there has to be real and not interpolated.
            float[] seps = { 2f, 3f, 4f, 8f, 12f };
            // PINNED, from the run: the Wave G table is the contract, not a direction of travel. Horizontal separation
            // between the player's body centre and the target's lock point, in percent of frame width.
            float[] expectedDx = { 4.3f, 5.7f, 6.9f, 9.6f, 10.9f };
            for (int i = 0; i < seps.Length; i++)
            {
                Shot before = Frame(p, seps[i], false);
                Shot after = Frame(p, seps[i], true);

                Assert.AreEqual(50f, before.PlayerX, 0.01f, "the shipped frame really did put the player dead centre" + evidence);
                Assert.AreEqual(50f, before.TargetX, 0.01f, "and the target on top of them" + evidence);

                Assert.Greater(after.PlayerX, 60f,
                    "at " + seps[i] + " m the player is off to the RIGHT (D-025 put the bottom HUD cluster bottom-LEFT)" + evidence);
                Assert.AreEqual(expectedDx[i], after.PlayerX - after.TargetX, 0.6f,
                    "at " + seps[i] + " m the two actors are " + (after.PlayerX - after.TargetX).ToString("0.0")
                    + "% of the frame width apart; they were 0.0% apart at every range" + evidence);
                Assert.Less(after.TargetX, 62f, "the target is still the thing the frame is about, near the middle" + evidence);
            }

            // Stated rather than glossed: the separation is smallest at the closest range and that is structural, not
            // a tuning failure. Parallax separation is s*D / (R*(R+D)), which goes to zero as the separation does —
            // at 2 m the player is standing inside Morrowfang's own 1.2 m lateral radius and no camera composes that
            // apart. What the shoulder buys at 2 m is 4.3% of the width, on a pair that had 0.0%.
            Assert.Less(expectedDx[0], expectedDx[1], "the separation grows with range, because parallax does");
            Assert.Less(expectedDx[1], expectedDx[2]);
            Assert.Less(expectedDx[2], expectedDx[3]);
        }

        [Test]
        public void ThePlayersHeadNoLongerSitsOnTheTargetsChest()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            string evidence = Table(p, false) + Table(p, true);
            float[] seps = { 3f, 4f, 6f, 8f, 12f };
            // PINNED. Percent of frame HEIGHT between the player's head and the target's lock point (positive = the
            // head is below the chest). Wave E measured -0.8 at 3 m and +0.7 at 4 m: the head was ON the chest.
            float[] expectedDy = { 3.2f, 5.4f, 8.5f, 10.5f, 13.1f };
            for (int i = 0; i < seps.Length; i++)
            {
                Shot before = Frame(p, seps[i], false);
                Shot after = Frame(p, seps[i], true);
                Assert.Less(Mathf.Abs(before.PlayerHeadY - before.TargetLockY), 7f,
                    "sanity: the shipped frame stacked them vertically too" + evidence);
                Assert.AreEqual(expectedDy[i], after.PlayerHeadY - after.TargetLockY, 0.7f,
                    "at " + seps[i] + " m the player's head is "
                    + (after.PlayerHeadY - after.TargetLockY).ToString("0.0")
                    + "% of the frame height below the target's lock point" + evidence);
                Assert.Greater(after.PlayerHeadY - after.TargetLockY,
                    before.PlayerHeadY - before.TargetLockY + 2.4f,
                    "and at " + seps[i] + " m that is a real improvement on what shipped, not a re-rounding" + evidence);
            }
            // 3 m is the worst case and it is the melee range, so it is stated rather than buried: 3.2% of the height
            // is 35 rows at 1080p. It is carried by the 5.5% of WIDTH the shoulder buys at the same range — the two
            // axes are not alternatives, they are the same fix. Vertical separation, like horizontal, is bounded by
            // how close the two bodies are, and at 3 m they are three metres apart.
            Assert.Less(expectedDy[0], expectedDy[1]);
            Assert.Less(expectedDy[3], expectedDy[4]);
        }

        [Test]
        public void TheTargetSitsAboveTheVerticalCentreAndThePlayerSitsLow()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            string evidence = Table(p, true);
            float worstFeet = 0f, worstLock = 0f;
            for (float sep = 1.5f; sep <= 14f; sep += 0.5f)
            {
                Shot s = Frame(p, sep, true);
                worstFeet = Mathf.Max(worstFeet, s.PlayerFeetY);
                worstLock = Mathf.Max(worstLock, s.TargetLockY);
                Assert.Greater(s.PlayerFeetY, s.TargetCrownY, "the player is below the target's crown at " + sep + " m");
            }
            Assert.Less(worstLock, 50f,
                "the target's lock point is in the UPPER half of the frame at every separation the court permits "
                + "(worst " + worstLock.ToString("0.0") + "%)" + evidence);
            Assert.Less(worstFeet, 92f,
                "and the player's feet never fall off the bottom (worst " + worstFeet.ToString("0.0") + "%). This is the "
                + "number the aim cap buys: uncapped, a 14 m lock aims 7 m ahead and pushes them to 94%." + evidence);
        }

        [Test]
        public void BothActorsAreStillFullyInsideTheSixteenByNineSafeBand()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            float worstX = 0f, worstY = 0f, worstAt = 0f;
            float beforeWorst = 0f;
            for (float sep = 1.5f; sep <= 14f; sep += 0.25f)
            {
                Shot s = Frame(p, sep, true);
                if (s.WorstNdc.x > worstX) { worstX = s.WorstNdc.x; worstAt = sep; }
                worstY = Mathf.Max(worstY, s.WorstNdc.y);
                Shot before = Frame(p, sep, false);
                beforeWorst = Mathf.Max(beforeWorst, Mathf.Max(before.WorstNdc.x, before.WorstNdc.y));
            }
            Assert.Less(worstX, 0.90f,
                "the composition offset must not push an actor out of the side of the frame: worst |ndc.x| "
                + worstX.ToString("0.000") + " at " + worstAt + " m separation, against the 0.90 safe band");
            Assert.Less(worstY, 0.90f, "worst |ndc.y| " + worstY.ToString("0.000"));

            // PINNED. The headline claim is that the composition change did not cost frame margin — it GAINED some,
            // because the aim cap stops the long lock dragging the player toward the bottom edge.
            float worst = Mathf.Max(worstX, worstY);
            Assert.AreEqual(0.783f, worst, 0.02f,
                "worst |ndc| over both actors' full extents at every separation the court permits is "
                + worst.ToString("0.000") + " (Wave E: " + beforeWorst.ToString("0.000") + "), against the 0.90 band");
            Assert.Less(worst, beforeWorst,
                "and it is TIGHTER than what shipped, not merely inside the band");
        }

        [Test]
        public void TheCompositionOffsetDoesNotTouchTheMovementFrame()
        {
            // The whole reason the offset is a translation. If this ever fails, pressing lock while holding forward
            // sends the player off at an angle to the boss.
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            for (float yaw = -180f; yaw < 180f; yaw += 7.5f)
            {
                for (float pitch = p.pitchMinDegrees; pitch <= p.pitchMaxDegrees; pitch += 6f)
                {
                    OrbitRequest bare = new OrbitRequest
                    {
                        PlayerRoot = Vector3.zero, PivotHeight = p.pivotHeightMetres,
                        LookHeightOffset = p.lookHeightOffsetMetres, Radius = p.distance,
                        YawDegrees = yaw, PitchDegrees = pitch, GroundY = 0f,
                        GroundClearance = p.groundClearanceMetres
                    };
                    OrbitRequest composed = bare;
                    composed.ShoulderMetres = p.shoulderMetres;
                    composed.CompositionRaiseMetres = 0.4f;

                    OrbitPose a = CameraOrbitSolver.Solve(in bare);
                    OrbitPose b = CameraOrbitSolver.Solve(in composed);
                    Assert.AreEqual(a.PlanarYawDegrees, b.PlanarYawDegrees, 1e-3f,
                        "planar yaw at yaw " + yaw + " pitch " + pitch);
                    Assert.AreEqual(a.Rotation.eulerAngles.x, b.Rotation.eulerAngles.x, 1e-2f, "and the pitch with it");
                    Assert.AreEqual(0f, Vector3.Distance(a.Position, b.OrbitPosition), 1e-4f,
                        "the offset is a separate, measurable term: stripping it returns the un-composed camera");
                    // The ground clamp shortens the arm at the look-up limit by design (it slides the camera along the
                    // floor rather than through it), so "on the sphere" is only asserted where the clamp is not binding.
                    if (!b.GroundClamped)
                        Assert.AreEqual(p.distance, Vector3.Distance(b.OrbitPosition, b.Pivot), 1e-3f,
                            "the camera is still on the orbit sphere at yaw " + yaw + " pitch " + pitch);
                }
            }
        }

        // ------------------------------------------------------------------ defect 3: the arm floor means the same thing in both modes

        [Test]
        public void TheDeoccluderFloorProtectsThePlayer_InFreeCombatAndUnderAHardLockAlike()
        {
            // The floor is measured from state.ReferenceLookAt, which is the vcam's tracking target, which
            // CameraModeService parks on OrbitPose.Pivot. So the invariant to prove is that the pivot IS the player's
            // neck line in both modes — under Wave E it was the aim point, 55% of the way to the boss, and a 0.70 m
            // clamp from THERE left the camera 1.53 m past the player's head at a 4 m separation.
            CameraModeProfile free = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraModeProfile hard = CameraModeProfile.Default(CameraMode.HardLockCombat);
            Vector3 player = Vector3.zero;

            OrbitRequest fr = new OrbitRequest
            {
                PlayerRoot = player, PivotHeight = free.pivotHeightMetres, LookHeightOffset = free.lookHeightOffsetMetres,
                Radius = free.distance, YawDegrees = 0f, PitchDegrees = free.restPitchDegrees,
                GroundY = 0f, GroundClearance = free.groundClearanceMetres
            };
            Assert.AreEqual(player + Vector3.up * free.pivotHeightMetres, CameraOrbitSolver.Solve(in fr).Pivot,
                "free combat protects the player's pivot");

            for (float sep = 2f; sep <= 12f; sep += 2f)
            {
                Vector3 lockPoint = new Vector3(0f, LockHeight, sep);
                OrbitRequest hr = new OrbitRequest
                {
                    PlayerRoot = player, PivotHeight = hard.pivotHeightMetres, LookHeightOffset = hard.lookHeightOffsetMetres,
                    Radius = hard.distance, YawDegrees = 0f, PitchDegrees = hard.restPitchDegrees,
                    GroundY = 0f, GroundClearance = hard.groundClearanceMetres,
                    ShoulderMetres = hard.shoulderMetres,
                    HasAimOverride = true,
                    AimOverride = CameraOrbitSolver.LockAimPoint(player, hard.pivotHeightMetres, lockPoint,
                                                                 hard.lockMidBias, hard.lockAimMaxAheadMetres, 0f)
                };
                OrbitPose pose = CameraOrbitSolver.Solve(in hr);
                Assert.AreEqual(player + Vector3.up * hard.pivotHeightMetres, pose.Pivot,
                    "and so does a hard lock at " + sep + " m, whatever the aim point is doing");
                Assert.Greater(Vector3.Distance(pose.AimPoint, pose.Pivot), 0.3f,
                    "sanity: the aim point really is somewhere else, which is why protecting IT was the bug");
            }

            // What the new floor is worth, in the terms the player sees.
            float visible = 2f * CameraRigBuilder.MinimumArmMetres * Mathf.Tan(free.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Assert.GreaterOrEqual(visible, CameraModeService.PlayerFramingAbove,
                "at the 1.60 m floor the whole " + CameraModeService.PlayerFramingAbove + " m silhouette still fits in "
                + visible.ToString("0.00") + " m of visible world height; at the old 0.70 m floor it was 0.78 m, a torso");
        }

        // ------------------------------------------------------------------ defect 2, stated rather than hidden

        [Test]
        public void TheArenaCameraProxyIsTallerThanTheWallItStandsFor_AndThatIsNotThisLanesToFix()
        {
            // MorrowfangArenaSceneGenerator: WallHeight 1.05, CameraWallTop 5.8, CameraWallBottom -0.6,
            // CameraWallRadius = ArenaRadius + 0.55. Duplicated rather than referenced (Camera may never see Bosses).
            const float VisibleWallHeight = 1.05f;
            const float ProxyTop = 5.8f, ProxyBottom = -0.6f;
            const float ProxyRadius = MorrowfangArenaRadius + 0.55f;
            const float SpherecastRadius = 0.25f;

            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            float cameraHeight = p.pivotHeightMetres + p.distance * Mathf.Sin(p.restPitchDegrees * Mathf.Deg2Rad);
            float armBack = p.distance * Mathf.Cos(p.restPitchDegrees * Mathf.Deg2Rad);

            Assert.Greater(cameraHeight, VisibleWallHeight,
                "the camera at rest is " + cameraHeight.ToString("0.00") + " m up and the wall the player SEES is "
                + VisibleWallHeight + " m: nothing visible should ever occlude it");
            Assert.Less(cameraHeight, ProxyTop,
                "but the collision proxy reaches " + ProxyTop + " m (it spans " + ProxyBottom + ".." + ProxyTop
                + ", i.e. " + (ProxyTop - ProxyBottom) + " m of invisible wall), so the camera walks straight into it");

            float innerRadius = ProxyRadius - SpherecastRadius - armBack;
            float areaFraction = 1f - (innerRadius / MorrowfangArenaRadius) * (innerRadius / MorrowfangArenaRadius);
            Assert.Greater(areaFraction, 0.45f,
                "the pull engages beyond " + innerRadius.ToString("0.00") + " m from the centre, which is "
                + (areaFraction * 100f).ToString("0") + "% of the court BY AREA. The camera fix here is the 1.60 m arm "
                + "floor and a non-zero DampingWhenOccluded; the CAUSE is the proxy height and it belongs to the arena "
                + "generator. Filed as a shared-contract request rather than papered over.");
        }
    }
}
