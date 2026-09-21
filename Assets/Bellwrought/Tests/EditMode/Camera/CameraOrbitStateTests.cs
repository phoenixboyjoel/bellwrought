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

        [Test]
        public void AutoRecentre_EasesTowardThePlayerFacing_NotTowardAnAuthoredAngle()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState s = Seeded(0f, 40f, in t);
            const float Facing = 90f;
            // Idle past the 1.2 s hold, then let the 0.6 s time constant actually run out. 120 frames is 2 s, which
            // leaves only 0.8 s of easing and lands at 66 degrees — measured, and the reason this loop is 360 frames.
            for (int i = 0; i < 360; i++) s.Tick(1f / 60f, in t, Facing, false, 0f);
            Assert.AreEqual(Facing, s.YawDegrees, 2f, "the camera ends up behind the player");
            Assert.AreEqual(t.RestPitchDegrees, s.PitchDegrees, 1f, "and back at the resting pitch");
        }

        [Test]
        public void AutoRecentre_DoesNotStartUntilTheHoldExpires_AndNeverStartsWhenTheSettingIsOff()
        {
            CameraOrbitTuning t = Combat();
            CameraOrbitState held = Seeded(0f, 10f, in t);
            float steps = Mathf.Max(1f, t.HoldSeconds * 60f) - 2f;
            for (int i = 0; i < steps; i++) held.Tick(1f / 60f, in t, 90f, false, 0f);
            Assert.AreEqual(0f, held.YawDegrees, 1e-3f, "nothing moves inside the hold window");

            CameraOrbitTuning off = CameraModeProfile.Default(CameraMode.FreeCombat).OrbitTuning(false);
            CameraOrbitState manual = Seeded(0f, 10f, in off);
            for (int i = 0; i < 600; i++) manual.Tick(1f / 60f, in off, 90f, false, 0f);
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
            CameraOrbitState s = Seeded(0f, 10f, in t);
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

        [Test]
        public void SoftLock_OnlyBiasesTheHome_AndOnlyOnceThePlayerHasStoppedPushing()
        {
            CameraOrbitTuning t = CameraModeProfile.Default(CameraMode.SoftLockCombat).OrbitTuning(true);
            Assert.IsFalse(t.LockDrivesYaw);
            CameraOrbitState s = Seeded(0f, 10f, in t);
            s.AddYaw(30f, in t);
            Assert.AreEqual(30f, s.YawDegrees, 1e-3f, "the player keeps the yaw they asked for");

            // Facing 0, target bearing 100: the home is 35% of the way to the target.
            for (int i = 0; i < 300; i++) s.Tick(1f / 60f, in t, 0f, true, 100f);
            float expected = Mathf.Lerp(0f, 100f, t.LockYawWeight);
            Assert.AreEqual(expected, s.YawDegrees, 2f, "soft lock nudges where 'behind the player' means; it does not centre the target");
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
