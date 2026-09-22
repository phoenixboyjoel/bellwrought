// Bellwrought.Tests.EditMode.Camera — what the D-024a camera can actually see, measured.
//
// THIS SUITE REPLACES TWO THAT WERE DELETED, and it is not the same argument in new clothes:
//
//   * CameraHubFramingTests (9 cases) proved things about a FIXED 19 m / FOV 32 lens: how far up-screen it reached, how
//     many pixels tall an inscription was, which Warden Door an orbit could bring into the HUD-safe band. Every one of
//     those numbers was a property of that lens. What replaces them here is the envelope itself — the rewritten
//     IsWithinSpec has to accept the camera this wave shipped and still reject the camera it replaced — plus the wall
//     height the cloister would now need, which is the number lane E5 is blocked on.
//   * CameraOrbitSafeFrameTests (7 cases) swept the yaw allowance against the boss's own off-screen attack gate and
//     concluded that the largest FIXED safe offset was 0-1 degrees, which is why CameraOrbitGovernor existed. With a
//     360-degree camera that sweep has no answer to find: the player can always point away. That is stated here as a
//     measurement rather than left implicit, because it is exactly the hazard lane E4 has to design the gate against
//     (D-024e / R-042), and a deletion nobody measured is a deletion nobody can review.
using Bellwrought.Camera;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraOrbitFramingTests
    {
        /// <summary>MorrowfangTuning.ArenaRadius. Duplicated rather than referenced: Camera may never see Bosses (SHARED_CONTRACTS 9).</summary>
        private const float CourtRadius = 12.5f;
        /// <summary>MorrowfangArenaSceneGenerator.WallHeight, as shipped before lane E5 touches it.</summary>
        private const float CourtWallHeight = 1.05f;
        /// <summary>The margin BossPerception hands ICameraFrameQuery.IsInSafeFrame.</summary>
        private const float GateMargin = 0.06f;

        private static CameraPose Pose(CameraModeProfile p, Vector3 playerRoot, float yaw, float pitch, float radius)
        {
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = playerRoot,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = radius,
                YawDegrees = yaw,
                PitchDegrees = pitch,
                GroundY = playerRoot.y,
                GroundClearance = p.groundClearanceMetres
            };
            return CameraProjection.ToPose(CameraOrbitSolver.Solve(in r), p.fieldOfView, CameraFrameMath.SafeAspect);
        }

        // ------------------------------------------------------------------ the envelope

        [Test]
        public void TheEnvelopeAcceptsEveryShippedProfile()
        {
            CameraModeProfile[] all = CameraModeProfile.Defaults();
            for (int i = 0; i < all.Length; i++)
            {
                string problem;
                Assert.IsTrue(all[i].IsWithinSpec(out problem), problem);
            }
        }

        [Test]
        public void TheEnvelopeStillRejectsTheCameraThisWaveReplaced()
        {
            // The exact shipped numbers from before Wave E. If any of these start passing, the envelope has been widened
            // until it stopped being a check.
            CameraModeProfile retired = CameraModeProfile.Default(CameraMode.FreeCombat);
            retired.distance = 17f;
            string problem;
            Assert.IsFalse(retired.IsWithinSpec(out problem), "a 17 m orbit is the 2.5D lens");
            StringAssert.Contains("radius", problem);

            CameraModeProfile narrow = CameraModeProfile.Default(CameraMode.FreeCombat);
            narrow.fieldOfView = 28f;
            Assert.IsFalse(narrow.IsWithinSpec(out problem), "FOV 28 is the 2.5D lens");
            StringAssert.Contains("FOV", problem);

            CameraModeProfile band = CameraModeProfile.Default(CameraMode.Hub);
            band.zoomMin = 14f; band.zoomMax = 22f;
            Assert.IsFalse(band.IsWithinSpec(out problem), "the 14-22 m zoom band is the 2.5D lens");
        }

        [Test]
        public void TheEnvelopeRejectsTheMistakesItIsThereToCatch()
        {
            string problem;

            CameraModeProfile inside = CameraModeProfile.Default(CameraMode.FreeCombat);
            inside.distance = 1.2f;
            Assert.IsFalse(inside.IsWithinSpec(out problem), "a radius inside the player's own capsule");

            CameraModeProfile flat = CameraModeProfile.Default(CameraMode.FreeCombat);
            flat.pitchMinDegrees = 9f; flat.pitchMaxDegrees = 11f; flat.restPitchDegrees = 10f;
            Assert.IsFalse(flat.IsWithinSpec(out problem), "a 2-degree pitch band is a fixed camera wearing a clamp");

            CameraModeProfile upsideDown = CameraModeProfile.Default(CameraMode.FreeCombat);
            upsideDown.pitchMinDegrees = 30f; upsideDown.pitchMaxDegrees = 60f;
            Assert.IsFalse(upsideDown.IsWithinSpec(out problem), "a band that cannot reach level is not a look-up limit");

            CameraModeProfile blind = CameraModeProfile.Default(CameraMode.FreeCombat);
            blind.collision = false;
            Assert.IsFalse(blind.IsWithinSpec(out problem), "a 4 m combat camera without collision walks through the arena wall");

            CameraModeProfile drifting = CameraModeProfile.Default(CameraMode.Hub);
            drifting.autoRecenter = true;
            Assert.IsFalse(drifting.IsWithinSpec(out problem), "a mode with a dolly that also drifts home undoes the dolly");

            CameraModeProfile zoomInAFight = CameraModeProfile.Default(CameraMode.FreeCombat);
            zoomInAFight.allowZoom = true; zoomInAFight.zoomMin = 3f; zoomInAFight.zoomMax = 5f;
            Assert.IsFalse(zoomInAFight.IsWithinSpec(out problem), "O-D1: a fight keeps the authored radius");
        }

        // ------------------------------------------------------------------ D-024d: what a hard lock actually frames

        [Test]
        public void HardLock_KeepsMorrowfangInTheSafeFrameAcrossItsWholeCourt()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            int pairs = 0, lost = 0;
            float worst = 0f;
            // Every separation the 12.5 m court permits, and every bearing, because a lock must not have a blind angle.
            for (float separation = 1.5f; separation <= 14f; separation += 0.25f)
            {
                for (float bearing = 0f; bearing < 360f; bearing += 15f)
                {
                    float rad = bearing * Mathf.Deg2Rad;
                    Vector3 player = Vector3.zero;
                    Vector3 root = new Vector3(Mathf.Sin(rad) * separation, 0f, Mathf.Cos(rad) * separation);
                    Vector3 lockPoint = root + Vector3.up * CameraModeService.TargetFramingBelow;

                    float yaw = CameraOrbitSolver.LockYawDegrees(player, p.pivotHeightMetres, lockPoint);
                    OrbitRequest r = new OrbitRequest
                    {
                        PlayerRoot = player, PivotHeight = p.pivotHeightMetres, LookHeightOffset = p.lookHeightOffsetMetres,
                        Radius = p.distance, YawDegrees = yaw, PitchDegrees = p.restPitchDegrees,
                        GroundY = 0f, GroundClearance = p.groundClearanceMetres,
                        ShoulderMetres = p.shoulderMetres, CompositionRaiseMetres = p.compositionRaiseMetres
                    };
                    r.AimOverride = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, lockPoint,
                                                                   p.lockMidBias, p.lockAimMaxAheadMetres, yaw);
                    r.HasAimOverride = true;
                    CameraPose pose = CameraProjection.ToPose(CameraOrbitSolver.Solve(in r), p.fieldOfView, CameraFrameMath.SafeAspect);

                    pairs++;
                    bool ok = CameraFrameMath.IsInSafeFrame(in pose, root, GateMargin)
                           && CameraFrameMath.IsInSafeFrame(in pose, lockPoint, GateMargin);
                    if (!ok) { lost++; if (separation > worst) worst = separation; }
                }
            }
            Assert.AreEqual(0, lost, lost + " of " + pairs + " locked pairs lost the boss (worst separation " + worst
                + " m). A hard lock that cannot hold its own target is not a lock.");
        }

        [Test]
        public void HardLock_HoldsThePlayerToo_AndOnlyTheBottomHudBandIsCrowded()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.HardLockCombat);
            int offScreen = 0, pairs = 0;
            float worstBottomPixels = 0f, worstTopPixels = 0f, worstBottomAt = 0f;
            FramingLimits hud = FramingLimits.Default;
            FramingLimits noHud = FramingLimits.NoHud;
            for (float separation = 1.5f; separation <= 14f; separation += 0.5f)
            {
                Vector3 player = Vector3.zero;
                Vector3 root = new Vector3(0f, 0f, separation);
                Vector3 lockPoint = root + Vector3.up * CameraModeService.TargetFramingBelow;
                OrbitRequest r = new OrbitRequest
                {
                    PlayerRoot = player, PivotHeight = p.pivotHeightMetres, LookHeightOffset = p.lookHeightOffsetMetres,
                    Radius = p.distance, YawDegrees = 0f, PitchDegrees = p.restPitchDegrees,
                    GroundY = 0f, GroundClearance = p.groundClearanceMetres,
                    ShoulderMetres = p.shoulderMetres, CompositionRaiseMetres = p.compositionRaiseMetres
                };
                r.AimOverride = CameraOrbitSolver.LockAimPoint(player, p.pivotHeightMetres, lockPoint,
                                                               p.lockMidBias, p.lockAimMaxAheadMetres, 0f);
                r.HasAimOverride = true;
                CameraPose pose = CameraProjection.ToPose(CameraOrbitSolver.Solve(in r), p.fieldOfView, CameraFrameMath.SafeAspect);

                FramedBox box = CameraProjection.ProjectPair(in pose,
                    new FramingSubject(player, CameraModeService.PlayerGroupRadius, CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow),
                    new FramingSubject(lockPoint, CameraModeService.TargetGroupRadius, CameraModeService.TargetFramingAbove, CameraModeService.TargetFramingBelow));
                pairs++;
                Assert.IsTrue(box.Valid, "neither actor is behind the camera at separation " + separation);
                if (!CameraProjection.Fits(in box, in noHud, CameraFrameMath.SafeAspect)) offScreen++;

                // How far the box pushes into each HUD reservation, in 1080p rows.
                float topLimit = 1f - 2f * hud.TopReserved;
                float bottomLimit = -1f + 2f * hud.Bottom;
                float overTop = Mathf.Max(0f, box.MaxY - topLimit) * 0.5f * FramingLimits.ReferenceHeightPixels;
                float underBottom = Mathf.Max(0f, bottomLimit - box.MinY) * 0.5f * FramingLimits.ReferenceHeightPixels;
                if (overTop > worstTopPixels) worstTopPixels = overTop;
                if (underBottom > worstBottomPixels) { worstBottomPixels = underBottom; worstBottomAt = separation; }
            }

            // The guarantee: both actors are fully inside the 16:9 safe band at every separation the court permits.
            Assert.AreEqual(0, offScreen, offScreen + " of " + pairs + " locked pairs put an actor off screen");

            // The measurement, reported rather than hidden behind a lenient threshold. The old rule was "the target's
            // crown must sit below the HUD band"; that was a composer policy and the composer is gone. What is actually
            // true at the new pose is the other end: the target never reaches the top band at all, and the PLAYER'S
            // FEET sit up to ~34 rows behind the bottom Toll/weapon cluster. That is a HUD layout question for lane E5,
            // not a camera one — a 4.3 m camera that lifted the player clear of it would be looking at their knees.
            Assert.AreEqual(0f, worstTopPixels, 1f,
                "the target never crowds the name/health strip at this pose (it did at 17 m: cycle 1, defects 8/11)");
            // PINNED MEASUREMENT, not a threshold anyone invented, and RE-MEASURED BY WAVE G. Wave E pinned 60.4 rows:
            // at 14 m the aim point sat 7 m ahead of the player, which pitched the frame down onto the gap between the
            // two actors and dragged the player's feet into the bottom reservation. G1 caps the aim at
            // lockAimMaxAheadMetres, so the long lock stops chasing the midpoint and the same worst case now measures
            // 34.2 rows of the 151-row bottom band. The composition change (a 1.3 m shoulder and a 16-degree lock
            // pitch) does not move this number — the shoulder is horizontal and the pitch is paid back by the tilt —
            // so the improvement is the cap's alone.
            //
            // D-025 moved the bottom cluster from bottom-CENTRE to bottom-LEFT, and the Wave G shoulder puts the player
            // on the RIGHT, so the overlap this number measures is now with a band the HUD has largely vacated. It is
            // still pinned rather than deleted, because it is the cheapest detector of the pose drifting.
            Assert.AreEqual(34.2f, worstBottomPixels, 6f,
                "the player's feet sit " + worstBottomPixels.ToString("0.0") + " rows into the bottom HUD reservation "
                + "(worst at " + worstBottomAt + " m separation; Wave E measured 60.4). If this moved, the pose or the "
                + "HUD moved with it.");
        }

        [Test]
        public void AFreeCameraCanPointAwayFromTheBoss_WhichIsWhyTheGateMustChange()
        {
            // D-024e / R-042, stated as a measurement. CameraOrbitGovernor used to make this impossible by never letting
            // the yaw move more than a degree or two. A 360-degree camera has no such bound, and pretending otherwise
            // would be the one dishonest thing this wave could do.
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            Vector3 player = Vector3.zero;
            Vector3 boss = new Vector3(0f, 0f, 5f);
            Vector3 lockPoint = boss + Vector3.up * CameraModeService.TargetFramingBelow;

            CameraPose facing = Pose(p, player, 0f, p.restPitchDegrees, p.distance);
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in facing, lockPoint, GateMargin), "facing the boss, it is in frame");

            CameraPose away = Pose(p, player, 180f, p.restPitchDegrees, p.distance);
            Assert.IsFalse(CameraFrameMath.IsInSafeFrame(in away, lockPoint, GateMargin),
                "turned around, it is not — so any attack gate that reads IsInSafeFrame is a switch the player can flip");

            // How wide the "boss is gated off" arc is, measured rather than asserted, for E4's replacement.
            int off = 0;
            for (int yaw = -180; yaw < 180; yaw += 5)
            {
                CameraPose pose = Pose(p, player, yaw, p.restPitchDegrees, p.distance);
                if (!CameraFrameMath.IsInSafeFrame(in pose, lockPoint, GateMargin)) off++;
            }
            Assert.Greater(off, 36, "at least half the circle hides a boss 5 m away; the gate cannot stay a frustum test (" + off + " of 72 yaw steps)");
        }

        // ------------------------------------------------------------------ the numbers lane E5 is blocked on

        [Test]
        public void TheCloisterWallIsNowFarTooShortToHideTheHorizon()
        {
            CameraModeProfile hub = CameraModeProfile.Default(CameraMode.Hub);
            float required = WallHeightThatHidesTheHorizon(hub, CloisterLayout.WallRadius, hub.distance, hub.restPitchDegrees);
            Assert.Greater(required, CloisterLayout.WallHeight + 4f,
                "at the resting pitch the camera looks over the 3.6 m cloister wall; it would need about "
                + required.ToString("F1") + " m to hide the horizon from the centre. E5 owns the answer (a taller wall, "
                + "a sky, or a roof) — this test exists so the number is not guessed.");
            // Pinned so the brief cannot drift silently. Recompute and re-publish if the pose moves.
            Assert.AreEqual(9.2f, required, 0.4f);
        }

        [Test]
        public void TheCourtyardWallIsNowFarTooShortToHideTheHorizon()
        {
            CameraModeProfile combat = CameraModeProfile.Default(CameraMode.FreeCombat);
            float required = WallHeightThatHidesTheHorizon(combat, CourtRadius, combat.distance, combat.restPitchDegrees);
            Assert.Greater(required, CourtWallHeight + 6f,
                "the Courtyard's wall is " + CourtWallHeight + " m and the camera would need about "
                + required.ToString("F1") + " m to hide the horizon from the centre of the court");
            Assert.AreEqual(8.8f, required, 0.4f);
        }

        [Test]
        public void TheShippedPoseIsTheOneThatWasPublished()
        {
            // The contract with lanes E2, E4 and E5 is a set of numbers. They are pinned here so a later tweak cannot
            // quietly invalidate the wall heights, the sky, the collision proxies or the input sensitivities.
            CameraModeProfile combat = CameraModeProfile.Default(CameraMode.FreeCombat);
            Assert.AreEqual(4.0f, combat.distance, 1e-4f, "orbit radius");
            Assert.AreEqual(1.55f, combat.pivotHeightMetres, 1e-4f, "pivot height above the feet");
            Assert.AreEqual(58f, combat.fieldOfView, 1e-4f, "vertical FOV");
            Assert.AreEqual(10f, combat.restPitchDegrees, 1e-4f, "resting pitch");
            Assert.AreEqual(-20f, combat.pitchMinDegrees, 1e-4f, "look-up limit");
            Assert.AreEqual(58f, combat.pitchMaxDegrees, 1e-4f, "look-down limit");
            Assert.AreEqual(0.4f, combat.groundClearanceMetres, 1e-4f, "ground clearance");

            Assert.AreEqual(2.24f, combat.CameraHeightAt(combat.restPitchDegrees), 0.02f, "camera height at rest");
            Assert.AreEqual(0.40f, combat.CameraHeightAt(combat.pitchMinDegrees), 0.02f, "camera height at the up-limit (ground-clamped)");
            Assert.AreEqual(4.94f, combat.CameraHeightAt(combat.pitchMaxDegrees), 0.05f, "camera height at the down-limit");

            CameraModeProfile hub = CameraModeProfile.Default(CameraMode.Hub);
            Assert.AreEqual(4.5f, hub.distance, 1e-4f);
            Assert.AreEqual(6.5f, hub.zoomMax, 1e-4f, "the furthest the camera ever gets from the player");
            Assert.AreEqual(60f, hub.fieldOfView, 1e-4f);
            Assert.AreEqual(6.87f, hub.pivotHeightMetres + hub.zoomMax * Mathf.Sin(hub.pitchMaxDegrees * Mathf.Deg2Rad), 0.05f,
                "the highest the camera can ever be: dollied out in the cloister at the down-limit");
        }

        /// <summary>
        /// How tall a wall at <paramref name="wallRadius"/> has to be to fill the top edge of the frame when the player
        /// stands at the centre of the room.
        /// <para>
        /// It is computed from the SOLVED pose, not from the profile's pitch field, and that distinction is worth about
        /// a metre: the camera aims at a point <c>lookHeightOffset</c> above the pivot, so the rendered pitch is
        /// shallower than the orbit pitch (7.2 degrees at a profile pitch of 10) and the frame reaches correspondingly
        /// higher. The first version of this helper used the profile field and under-reported both walls.
        /// </para>
        /// </summary>
        private static float WallHeightThatHidesTheHorizon(CameraModeProfile p, float wallRadius, float radius, float pitch)
        {
            OrbitRequest r = new OrbitRequest
            {
                PlayerRoot = Vector3.zero,
                PivotHeight = p.pivotHeightMetres,
                LookHeightOffset = p.lookHeightOffsetMetres,
                Radius = radius,
                YawDegrees = 0f,
                PitchDegrees = pitch,
                GroundY = 0f,
                GroundClearance = p.groundClearanceMetres
            };
            OrbitPose pose = CameraOrbitSolver.Solve(in r);
            float cameraHeight = pose.Position.y;
            float horizontal = new Vector2(pose.Position.x, pose.Position.z).magnitude;
            float elevation = p.fieldOfView * 0.5f - CameraOrbitSolver.PitchOfDirection(pose.Rotation * Vector3.forward);
            if (elevation <= 0f) return cameraHeight;
            return cameraHeight + (wallRadius + horizontal) * Mathf.Tan(elevation * Mathf.Deg2Rad);
        }
    }
}
