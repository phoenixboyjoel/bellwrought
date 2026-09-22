// Bellwrought.Tests.EditMode.Camera — the 2-DOF orbit state (D-024a/D-024d, Wave E).
//
// This suite REPLACES the ten cases that tested CameraOrbitState as a bounded yaw OFFSET from an authored arena angle.
// Those cases were not wrong; they were about a different object. The struct now holds absolute spherical coordinates,
// the yaw wraps instead of clamping, there is a second axis with a real clamp, "recentre" means "behind the player"
// rather than "back where the author left it", and a lock target can own the yaw outright. Each of those is proven
// here, along with the two properties the old suite proved that still matter: a mode change may not leave the camera
// outside the new mode's limits, and the ease must actually terminate.
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraOrbitStateTests
    {
        private static CameraOrbitTuning Combat(bool autoRecenter = true)
        {
            return CameraModeProfile.Default(CameraMode.FreeCombat).OrbitTuning(autoRecenter);
        }

        private static CameraOrbitTuning HardLock()
        {
            return CameraModeProfile.Default(CameraMode.HardLockCombat).OrbitTuning(true);
        }

        private static CameraOrbitTuning Hub()
        {
            return CameraModeProfile.Default(CameraMode.Hub).OrbitTuning(true);
        }

        /// <summary>Seeds the state so Tick advances instead of placing the camera for the first time.</summary>
        private static CameraOrbitState Seeded(float yaw, float pitch, in CameraOrbitTuning t)
        {
            CameraOrbitState s = default;
            s.SnapTo(yaw, pitch, in t);
            return s;
        }

        // ------------------------------------------------------------------ yaw wraps, it does not clamp

        [Test]
        public void Yaw_WrapsTheWholeCircle_BecauseAnOrbitHasNoAuthoredAngleToBeAnOffsetFrom()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(170f, 10f, in t);
            s.AddYaw(30f, in t);
            Assert.AreEqual(-160f, s.YawDegrees, 1e-3f, "170 + 30 wraps to -160, it does not stop at a bound");
            s.AddYaw(-40f, in t);
            Assert.AreEqual(160f, s.YawDegrees, 1e-3f);
            s.SetYaw(720f + 33f, in t);
            Assert.AreEqual(33f, s.YawDegrees, 1e-3f, "absolute yaw is always folded into (-180, 180]");
        }

        [Test]
        public void Wrap180_IsHalfOpen_AndSurvivesNaN()
        {
            Assert.AreEqual(180f, CameraOrbitState.Wrap180(180f), 1e-4f);
            Assert.AreEqual(180f, CameraOrbitState.Wrap180(-180f), 1e-4f);
            Assert.AreEqual(-90f, CameraOrbitState.Wrap180(270f), 1e-4f);
            Assert.AreEqual(0f, CameraOrbitState.Wrap180(float.NaN), 1e-4f);
        }

        // ------------------------------------------------------------------ pitch is the new axis, and it clamps

        [Test]
        public void Pitch_ClampsToTheModeBand_InBothDirections()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(0f, 10f, in t);
            s.AddPitch(-90f, in t);
            Assert.AreEqual(t.PitchMinDegrees, s.PitchDegrees, 1e-3f, "look-up stops at the band");
            s.AddPitch(200f, in t);
            Assert.AreEqual(t.PitchMaxDegrees, s.PitchDegrees, 1e-3f, "look-down stops at the band");
            Assert.Less(t.PitchMinDegrees, 0f, "the band lets the player look up at all");
            Assert.Greater(t.PitchMaxDegrees, 0f);
        }

        [Test]
        public void PitchBand_IsNarrowerInTheHubThanInAFight_AndBothAreRealBands()
        {
            CameraOrbitTuning combat = Combat();
            CameraOrbitTuning hub = Hub();
            Assert.Greater(combat.PitchMaxDegrees - combat.PitchMinDegrees, CameraModeProfile.MinPitchSpanDegrees);
            Assert.Greater(hub.PitchMaxDegrees - hub.PitchMinDegrees, CameraModeProfile.MinPitchSpanDegrees);
            Assert.GreaterOrEqual(hub.PitchMinDegrees, combat.PitchMinDegrees, "the cloister has a 3.6 m wall and less to look up at");
        }

        // ------------------------------------------------------------------ a mode change may not leave the camera out of bounds

        [Test]
        public void ClampTo_FoldsAStandingPitchIntoATighterBand()
        {
            CameraOrbitTuning combat = Combat();
            CameraOrbitState s = Seeded(120f, combat.PitchMinDegrees, in combat);
            CameraOrbitTuning death = CameraModeProfile.Default(CameraMode.Death).OrbitTuning(true);
            s.ClampTo(in death);
            Assert.GreaterOrEqual(s.PitchDegrees, death.PitchMinDegrees - 1e-4f);
            Assert.LessOrEqual(s.PitchDegrees, death.PitchMaxDegrees + 1e-4f);
            Assert.AreEqual(120f, s.YawDegrees, 1e-3f, "yaw is never clamped by a mode change; it has no bound to be clamped to");
        }

        [Test]
        public void ZoomBias_MovesOnlyWhereTheModeAllowsIt()
        {
            CameraOrbitTuning hub = Hub();
            CameraOrbitState s = Seeded(0f, 12f, in hub);
            s.AddZoomBias(0.5f, in hub);
            Assert.AreEqual(0.5f, s.ZoomBias, 1e-4f);

            CameraOrbitTuning combat = Combat();
            s.ClampTo(in combat);
            Assert.AreEqual(0f, s.ZoomBias, 1e-6f, "walking out of the cloister into a fight drops the dolly");
            s.AddZoomBias(0.5f, in combat);
            Assert.AreEqual(0f, s.ZoomBias, 1e-6f, "and a fight never gives it back (DS3 has no combat zoom)");
        }

        [Test]
        public void RadiusForBias_SpansTheBandAndIsMonotonic()
        {
            Assert.AreEqual(4.5f, CameraOrbitState.RadiusForBias(0f, 4.5f, 3f, 6.5f), 1e-4f);
            Assert.AreEqual(6.5f, CameraOrbitState.RadiusForBias(1f, 4.5f, 3f, 6.5f), 1e-4f);
            Assert.AreEqual(3f, CameraOrbitState.RadiusForBias(-1f, 4.5f, 3f, 6.5f), 1e-4f);
            Assert.Greater(CameraOrbitState.RadiusForBias(0.5f, 4.5f, 3f, 6.5f), CameraOrbitState.RadiusForBias(0.25f, 4.5f, 3f, 6.5f));
            Assert.AreEqual(4f, CameraOrbitState.RadiusForBias(2f, 4f, 4f, 4f), 1e-4f, "a degenerate band is just the radius");
        }

        // ------------------------------------------------------------------ recentre means BEHIND THE PLAYER now

        /// <summary>
        /// WAVE G REPLACED THE CASE THAT WAS HERE. It asserted that an idle camera eases its YAW toward the player's
        /// facing, and that assertion is the defect: unlocked, the player's facing IS the camera's own yaw plus the
        /// stick angle (PlayerStateMachine.FacingTargetYaw over StickResponse.ToWorld), so "ease toward the facing" is
        /// "ease toward yourself, plus a constant" — a home that runs away at theta / recenterSeconds and never decays.
        /// The closed-loop proof lives in CameraDriftTests; what is asserted here is the new law in isolation.
        /// </summary>
        [Test]
        public void AutoRecentre_NeverEasesTheYawTowardThePlayerFacing()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(0f, 40f, in t);
            const float Facing = 90f;
            for (int i = 0; i < 600; i++) s.Tick(1f / 60f, in t, Facing, false, 0f);
            Assert.AreEqual(0f, s.YawDegrees, 1e-4f,
                "ten seconds idle with the player facing 90 degrees away and the yaw has not moved. DS3 has no idle "
                + "auto-recentre at all; this camera has none either unless there is a target bearing to return to.");
            Assert.AreEqual(t.RestPitchDegrees, s.PitchDegrees, 1f,
                "the PITCH still eases home, because the resting pitch is a mode constant and was never in the loop");
        }

        [Test]
        public void AutoRecentre_YawNeedsABearing_AndStillWaitsForTheHold()
        {
            CameraOrbitTuning t = CameraModeProfile.Default(CameraMode.SoftLockCombat).OrbitTuning(true);
            CameraOrbitState held = Seeded(0f, 10f, in t);
            float steps = Mathf.Max(1f, t.HoldSeconds * 60f) - 2f;
            for (int i = 0; i < steps; i++) held.Tick(1f / 60f, in t, 90f, true, 100f);
            Assert.AreEqual(0f, held.YawDegrees, 1e-3f, "nothing moves inside the hold window");

            CameraOrbitTuning off = CameraModeProfile.Default(CameraMode.SoftLockCombat).OrbitTuning(false);
            CameraOrbitState manual = Seeded(0f, 10f, in off);
            for (int i = 0; i < 600; i++) manual.Tick(1f / 60f, in off, 90f, true, 100f);
            Assert.AreEqual(0f, manual.YawDegrees, 1e-3f, "autoRecenter off holds the camera where the player left it");
        }

        [Test]
        public void RecenterButton_Terminates()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(-140f, 50f, in t);
            s.Recenter();
            Assert.IsTrue(s.IsRecentering);
            for (int i = 0; i < 600 && s.IsRecentering; i++) s.Tick(1f / 60f, in t, 20f, false, 0f);
            Assert.IsFalse(s.IsRecentering, "the ease stops instead of chasing an asymptote forever");
            Assert.AreEqual(20f, s.YawDegrees, 1f);
        }

        [Test]
        public void PlayerInput_CancelsARecentreInFlight()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(0f, 10f, in t);
            s.Recenter();
            s.AddYaw(5f, in t);
            Assert.IsFalse(s.IsRecentering, "touching the stick is the player taking the camera back");
            Assert.AreEqual(0f, s.IdleSeconds, 1e-6f);
        }

        // ------------------------------------------------------------------ D-024d: lock-on drives the camera

        [Test]
        public void HardLock_DrivesTheYawToTheTargetBearing_AndIgnoresTheStick()
        {
            CameraOrbitTuning t = HardLock();
            Assert.IsTrue(t.LockDrivesYaw);
            // Seeded AT the mode's resting pitch, not at a hard-coded 10: Wave G moved the hard lock's rest to 16 for
            // the composition, and seeding off it left a 0.02-degree easing residue that this case's 1e-3 tolerance
            // (rightly) refused. The case is about yaw authority and pitch ownership, not about a pitch number.
            CameraOrbitState s = Seeded(0f, t.RestPitchDegrees, in t);
            s.AddYaw(45f, in t);
            Assert.AreEqual(0f, s.YawDegrees, 1e-3f, "while hard-locked the stick is the target switch, not the camera");

            const float Bearing = -75f;
            for (int i = 0; i < 120; i++) s.Tick(1f / 60f, in t, 0f, true, Bearing);
            Assert.AreEqual(Bearing, s.YawDegrees, 0.5f, "the camera yaw IS the bearing to the target");

            // ...but the PITCH is still the player's while locked (the arbitration decision on AddPitch), and it drifts
            // back to the mode's resting pitch once they stop pushing rather than being seized.
            s.AddPitch(-15f, in t);
            Assert.AreEqual(t.RestPitchDegrees - 15f, s.PitchDegrees, 1e-3f, "a hard lock does not take the pitch away");
            for (int i = 0; i < 360; i++) s.Tick(1f / 60f, in t, 0f, true, Bearing);
            Assert.AreEqual(t.RestPitchDegrees, s.PitchDegrees, 0.5f, "and it comes back to the lock framing on its own");
        }

        [Test]
        public void HardLock_TakesTheShortWayRound()
        {
            CameraOrbitTuning t = HardLock();
            CameraOrbitState s = Seeded(170f, 10f, in t);
            s.Tick(1f / 60f, in t, 0f, true, -170f);
            Assert.Greater(s.YawDegrees, 170f - 1e-3f, "crossing the 180 seam goes forward through 180, not 340 degrees backward");
        }

        /// <summary>
        /// WAVE G RESTATED THIS CASE. It used to assert the equilibrium was Lerp(facing, bearing, 0.35) — 35% of the
        /// way to the target — and that mix is the soft-lock half of defect 1: because the facing is the camera's own
        /// yaw plus the stick angle, the fixed point of that law is bearing + 1.857 theta, which parks a held
        /// 45-degree diagonal 83.6 degrees off the boss, outside the 44.6-degree horizontal half-FOV. The weight is
        /// now a RATE onto the bearing itself.
        /// </summary>
        [Test]
        public void SoftLock_ReturnsToTheBearingItself_Gently_AndOnlyOnceThePlayerHasStoppedPushing()
        {
            CameraOrbitTuning t = CameraModeProfile.Default(CameraMode.SoftLockCombat).OrbitTuning(true);
            Assert.IsFalse(t.LockDrivesYaw);
            CameraOrbitState s = Seeded(0f, 10f, in t);
            s.AddYaw(30f, in t);
            Assert.AreEqual(30f, s.YawDegrees, 1e-3f, "the player keeps the yaw they asked for");

            for (int i = 0; i < 600; i++) s.Tick(1f / 60f, in t, 0f, true, 100f);
            Assert.AreEqual(100f, s.YawDegrees, 1.5f, "an idle soft lock ends up ON the bearing, not a fraction of the way to it");

            // Gently: the weight is the rate, so the same journey takes 1 / weight times as long as a hard recentre.
            CameraOrbitState slow = Seeded(0f, 10f, in t);
            CameraOrbitTuning full = CameraModeProfile.Default(CameraMode.SoftLockCombat).OrbitTuning(true);
            CameraOrbitState fast = Seeded(0f, 10f, in full);
            for (int i = 0; i < 90; i++) { slow.Tick(1f / 60f, in t, 0f, true, 100f); }
            fast.Recenter();
            for (int i = 0; i < 90; i++) { fast.Tick(1f / 60f, in full, 0f, true, 100f); }
            Assert.Less(slow.YawDegrees, fast.YawDegrees,
                "the assist is slower than the recentre button, which is what makes it an assist");
        }

        [Test]
        public void FirstTick_SeatsTheCameraInsteadOfEasingFromZero()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = default;
            Assert.IsFalse(s.IsSeeded);
            s.Tick(1f / 60f, in t, 123f, false, 0f);
            Assert.IsTrue(s.IsSeeded);
            Assert.AreEqual(123f, s.YawDegrees, 1e-3f, "arriving in a room puts the camera behind the player at once, not over half a second");
            Assert.AreEqual(t.RestPitchDegrees, s.PitchDegrees, 1e-3f);
        }

        [Test]
        public void ACinematicModeIgnoresThePlayerEntirely()
        {
            CameraOrbitTuning t = CameraModeProfile.Default(CameraMode.BossTransition).OrbitTuning(true);
            Assert.IsFalse(t.PlayerControlled);
            CameraOrbitState s = Seeded(10f, 8f, in t);
            s.AddYaw(90f, in t);
            s.AddPitch(30f, in t);
            s.SetYaw(200f, in t);
            Assert.AreEqual(10f, s.YawDegrees, 1e-3f);
            Assert.AreEqual(8f, s.PitchDegrees, 1e-3f);
        }
    }
}
