// Bellwrought.Tests.EditMode.Camera — the orbit integrator (O-D1). Pure value-struct math: the bound, the wrap, the hold,
// the ease, the dolly-bias mapping and what happens when a mode tightens the bound underneath a standing offset.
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
        private static CameraOrbitTuning Hub => CameraModeProfile.Default(CameraMode.Hub).OrbitTuning(true);
        private static CameraOrbitTuning Combat => CameraModeProfile.Default(CameraMode.FreeCombat).OrbitTuning(true);
        private static CameraOrbitTuning CombatNoRecenter => CameraModeProfile.Default(CameraMode.FreeCombat).OrbitTuning(false);
        private static CameraOrbitTuning Cinematic => CameraModeProfile.Default(CameraMode.ArenaIntro).OrbitTuning(true);

        [Test]
        public void HubOrbitIsFreeAndWraps()
        {
            CameraOrbitTuning t = Hub;
            Assert.IsTrue(t.Free);
            Assert.AreEqual(180f, t.YawLimitDegrees, 1e-3f);

            CameraOrbitState s = default;
            s.SetYaw(200f, t);
            Assert.AreEqual(-160f, s.YawOffsetDegrees, 1e-3f, "the hub orbit wraps rather than clamping");
            s.SetYaw(-540f, t);
            Assert.AreEqual(180f, s.YawOffsetDegrees, 1e-3f);
            s.AddYaw(45f, t);
            Assert.AreEqual(-135f, s.YawOffsetDegrees, 1e-3f);
        }

        [Test]
        public void CombatOrbitIsBoundedToTheSpecAllowance()
        {
            CameraOrbitTuning t = Combat;
            Assert.IsFalse(t.Free, "a fight never gets free orbit (O-D1)");
            Assert.AreEqual(CameraModeProfile.CombatOrbitAllowanceDegrees, t.YawLimitDegrees, 1e-3f);
            Assert.LessOrEqual(t.YawLimitDegrees, CameraModeProfile.CombatOrbitCeilingDegrees,
                "spec §11.1 allows only a SMALL horizontal orbit");

            CameraOrbitState s = default;
            s.SetYaw(90f, t);
            Assert.AreEqual(t.YawLimitDegrees, s.YawOffsetDegrees, 1e-3f);
            s.SetYaw(-90f, t);
            Assert.AreEqual(-t.YawLimitDegrees, s.YawOffsetDegrees, 1e-3f);
        }

        [Test]
        public void CinematicModesGiveThePlayerNoCameraAtAll()
        {
            foreach (CameraMode mode in new[] { CameraMode.ArenaIntro, CameraMode.BossTransition, CameraMode.StaggerFocus, CameraMode.Death, CameraMode.Victory })
            {
                CameraOrbitTuning t = CameraModeProfile.Default(mode).OrbitTuning(true);
                Assert.AreEqual(0f, t.YawLimitDegrees, 1e-3f, mode + " must not be orbitable");
                CameraOrbitState s = default;
                s.SetYaw(30f, t);
                Assert.AreEqual(0f, s.YawOffsetDegrees, 1e-3f, mode + ": the camera is the author's");
            }
            Assert.AreEqual(0f, Cinematic.YawLimitDegrees, 1e-3f);
        }

        [Test]
        public void CombatEasesBackAfterTheHold_AndTheHubDoesNot()
        {
            CameraOrbitState combat = default;
            CameraOrbitTuning ct = Combat;
            combat.SetYaw(ct.YawLimitDegrees, ct);
            // inside the hold: nothing moves
            for (float t = 0f; t < ct.HoldSeconds - 0.02f; t += 0.02f) combat.Tick(0.02f, ct);
            Assert.AreEqual(ct.YawLimitDegrees, combat.YawOffsetDegrees, 0.2f, "the offset is held while the hold runs");
            // past it: the authored angle wins
            for (int i = 0; i < 200; i++) combat.Tick(0.02f, ct);
            Assert.AreEqual(0f, combat.YawOffsetDegrees, 1e-3f, "combat always returns behind the player (O-D1)");

            CameraOrbitState hub = default;
            CameraOrbitTuning ht = Hub;
            hub.SetYaw(120f, ht);
            for (int i = 0; i < 500; i++) hub.Tick(0.02f, ht);
            Assert.AreEqual(120f, hub.YawOffsetDegrees, 1e-3f, "the hub holds where the player put it");
        }

        [Test]
        public void AutoRecenterOff_HoldsTheOffsetButKeepsTheBound()
        {
            CameraOrbitState s = default;
            CameraOrbitTuning t = CombatNoRecenter;
            s.SetYaw(200f, t);
            for (int i = 0; i < 500; i++) s.Tick(0.02f, t);
            Assert.AreEqual(t.YawLimitDegrees, s.YawOffsetDegrees, 1e-3f,
                "autoRecenter off keeps the offset — and the BOUND still holds, which is what R-033 rests on, not the ease");
        }

        [Test]
        public void RecenterReturnsBothTheYawAndTheDolly()
        {
            CameraOrbitState s = default;
            CameraOrbitTuning t = Hub;
            s.SetYaw(150f, t);
            s.SetZoomBias(1f, t);
            s.Recenter();
            Assert.IsTrue(s.IsRecentering);
            for (int i = 0; i < 300; i++) s.Tick(0.02f, t);
            Assert.AreEqual(0f, s.YawOffsetDegrees, 1e-3f);
            Assert.AreEqual(0f, s.ZoomBias, 1e-3f);
            Assert.IsTrue(s.IsCentred);
            Assert.IsFalse(s.IsRecentering);
        }

        [Test]
        public void WalkingFromTheHubIntoAFight_FoldsAStandingOffsetIntoTheCombatBound()
        {
            CameraOrbitState s = default;
            s.SetYaw(170f, Hub);
            s.SetZoomBias(-1f, Hub);
            s.ClampTo(Combat);
            Assert.AreEqual(CameraModeProfile.CombatOrbitAllowanceDegrees, s.YawOffsetDegrees, 1e-3f,
                "a 170° hub orbit must not survive the door into an arena");
            Assert.AreEqual(0f, s.ZoomBias, 1e-3f, "and the hub's dolly bias does not follow the player into a fight");
        }

        [Test]
        public void ZoomBiasIsHubOnly_AndMapsOntoTheBand()
        {
            CameraModeProfile hub = CameraModeProfile.Default(CameraMode.Hub);
            CameraOrbitState s = default;
            s.SetZoomBias(1f, Hub);
            Assert.AreEqual(hub.zoomMax, s.DistanceFor(hub.distance, hub.zoomMin, hub.zoomMax), 1e-3f);
            s.SetZoomBias(-1f, Hub);
            Assert.AreEqual(hub.zoomMin, s.DistanceFor(hub.distance, hub.zoomMin, hub.zoomMax), 1e-3f);
            s.SetZoomBias(0f, Hub);
            Assert.AreEqual(hub.distance, s.DistanceFor(hub.distance, hub.zoomMin, hub.zoomMax), 1e-3f);

            CameraModeProfile combat = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraOrbitState c = default;
            c.SetZoomBias(1f, Combat);
            Assert.AreEqual(0f, c.ZoomBias, 1e-6f, "O-D1: no player zoom in a fight");
            Assert.AreEqual(combat.distance, c.DistanceFor(combat.distance, combat.zoomMin, combat.zoomMax), 1e-3f);
        }

        [Test]
        public void NaNAndDegenerateInputsCannotMoveTheCamera()
        {
            CameraOrbitState s = default;
            s.SetYaw(float.NaN, Hub);
            Assert.AreEqual(0f, s.YawOffsetDegrees, 1e-6f);
            s.SetYaw(30f, Hub);
            s.Tick(0f, Hub);
            Assert.AreEqual(30f, s.YawOffsetDegrees, 1e-3f, "a zero-length frame must not snap the camera");
        }

        [Test]
        public void Wrap180IsExactAtTheSeam()
        {
            Assert.AreEqual(180f, CameraOrbitState.Wrap180(180f), 1e-4f);
            Assert.AreEqual(180f, CameraOrbitState.Wrap180(-180f), 1e-4f);
            Assert.AreEqual(-179f, CameraOrbitState.Wrap180(181f), 1e-4f);
            Assert.AreEqual(0f, CameraOrbitState.Wrap180(720f), 1e-4f);
        }
    }
}
