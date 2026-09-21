// Bellwrought.Tests.EditMode.Camera — impulse budget (spec §24.8 caps, max-blend, hard cap), frame-query determinism
// (cursor projection, 16:9 safe frame) and the mode authority rules. All pure.
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraImpulseBudgetTests
    {
        [Test]
        public void CategoryCaps_MatchSpecTable()
        {
            Assert.AreEqual(0.20f, CameraImpulseBudget.CapFor(0), 1e-6f);
            Assert.AreEqual(0.38f, CameraImpulseBudget.CapFor(1), 1e-6f);
            Assert.AreEqual(0.30f, CameraImpulseBudget.CapFor(2), 1e-6f);
            Assert.AreEqual(0.55f, CameraImpulseBudget.CapFor(3), 1e-6f);
            Assert.AreEqual(0.60f, CameraImpulseBudget.CapFor(4), 1e-6f);
            Assert.AreEqual(0.45f, CameraImpulseBudget.CapFor(5), 1e-6f);
            Assert.AreEqual(0.20f, CameraImpulseBudget.CapFor(200), 1e-6f, "unknown categories get the smallest cap");
        }

        [Test]
        public void Request_ClampedToCategoryCap()
        {
            CameraImpulseBudget b = new CameraImpulseBudget();
            float admitted;
            Assert.IsTrue(b.TryAdmit(0, 5f, 100, out admitted));
            Assert.AreEqual(0.20f, admitted, 1e-6f);
        }

        [Test]
        public void MaxBlend_LightAfterHeavyAddsNothing_HeavyAfterLightAddsIncrement()
        {
            CameraImpulseBudget b = new CameraImpulseBudget();
            float admitted;
            Assert.IsTrue(b.TryAdmit(1, 0.38f, 100, out admitted));
            Assert.AreEqual(0.38f, admitted, 1e-6f);
            Assert.IsFalse(b.TryAdmit(0, 0.20f, 101, out admitted), "a light hit inside a heavy shake is absorbed");
            Assert.AreEqual(0f, admitted);
            CameraImpulseBudget c = new CameraImpulseBudget();
            Assert.IsTrue(c.TryAdmit(0, 0.20f, 100, out admitted));
            Assert.IsTrue(c.TryAdmit(1, 0.38f, 100, out admitted));
            Assert.AreEqual(0.18f, admitted, 1e-6f, "only the difference is emitted (max, not sum)");
        }

        [Test]
        public void StackedRequests_NeverExceedHardCap()
        {
            CameraImpulseBudget b = new CameraImpulseBudget();
            float sumInWindow = 0f;
            float admitted;
            for (int i = 0; i < 50; i++)
            {
                byte cat = (byte)(i % 6);
                if (b.TryAdmit(cat, 10f, 500, out admitted)) sumInWindow += admitted; // same tick: everything stacks
                Assert.LessOrEqual(b.ActiveTrauma(500), CameraImpulseBudget.HardCap + 1e-6f);
            }
            Assert.LessOrEqual(sumInWindow, CameraImpulseBudget.HardCap + 1e-6f, "the emitted increments within one window sum to at most the hard cap");
            Assert.AreEqual(CameraImpulseBudget.HardCap, b.PeakTrauma, 1e-6f);
            Assert.LessOrEqual(CameraImpulseBudget.DisplacementFor(5f), CameraImpulseBudget.MaxDisplacementMetres * CameraImpulseBudget.HardCap + 1e-6f);
        }

        [Test]
        public void Decay_ReleasesBudget()
        {
            CameraImpulseBudget b = new CameraImpulseBudget();
            float admitted;
            b.TryAdmit(4, 0.6f, 100, out admitted);
            Assert.AreEqual(0.6f, b.ActiveTrauma(100), 1e-6f);
            Assert.AreEqual(0.3f, b.ActiveTrauma(106), 1e-6f);
            Assert.AreEqual(0f, b.ActiveTrauma(112), 1e-6f);
            Assert.IsTrue(b.TryAdmit(0, 0.2f, 112, out admitted));
            Assert.AreEqual(0.2f, admitted, 1e-6f);
        }

        [Test]
        public void ShakeZero_ReducedMotion_ModeScale_ZeroTheOutput()
        {
            CameraImpulseBudget b = new CameraImpulseBudget { Scale = 0f };
            float admitted;
            Assert.IsFalse(b.TryAdmit(4, 0.6f, 1, out admitted));
            b.Scale = 1f; b.ReducedMotion = true;
            Assert.IsFalse(b.TryAdmit(4, 0.6f, 2, out admitted));
            b.ReducedMotion = false; b.ModeScale = 0f;
            Assert.IsFalse(b.TryAdmit(4, 0.6f, 3, out admitted));
            b.ModeScale = 0.5f; b.Scale = 0.5f;
            Assert.IsTrue(b.TryAdmit(4, 0.6f, 4, out admitted));
            Assert.AreEqual(0.15f, admitted, 1e-6f, "settings scale × mode scale");
            Assert.AreEqual(3, b.Rejected);
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraFrameMathTests
    {
        [Test]
        public void OrbitDefaultPose_StandsBehindThePlayerAtTheShippedRadius()
        {
            CameraModeProfile combat = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraPose pose = CameraPose.OrbitDefault(Vector3.zero, 45f);
            Assert.AreEqual(45f, CameraFrameMath.PlanarYawDegrees(pose.Rotation), 1e-3f, "the planar yaw IS the camera yaw, which is what camera-relative movement is rotated by");
            Vector3 pivot = new Vector3(0f, combat.pivotHeightMetres, 0f);
            Assert.AreEqual(combat.distance, Vector3.Distance(pose.Position, pivot), 1e-3f, "the camera orbits the pivot, not the feet");
            Assert.AreEqual(combat.fieldOfView, pose.FieldOfView, 1e-3f);
            Assert.IsTrue(pose.IsValid);
        }

        [Test]
        public void CursorProjection_HitsTheFloorAlongTheCameraRay_AndIsDeterministic()
        {
            // D-024c retires cursor aim as a GAMEPLAY input; the projection is still the ray/plane math ICameraFrame
            // publishes, so it is still proven here — but the old assertion ("the centre pixel lands on the player")
            // was a property of a camera aimed at the player's FEET from 17 m, and it is false at eye level.
            Vector3 target = new Vector3(3f, 0f, -2f);
            CameraPose pose = CameraPose.OrbitDefault(target, 30f);
            Vector3 a, b;
            Assert.IsTrue(CameraFrameMath.TryProjectCursorToFloor(in pose, new Vector2(960f, 540f), 0f, out a));
            Assert.IsTrue(CameraFrameMath.TryProjectCursorToFloor(in pose, new Vector2(960f, 540f), 0f, out b));
            Assert.AreEqual(a, b, "same inputs, same output");
            Assert.AreEqual(0f, a.y, 1e-6f);
            Vector3 fwd = pose.Rotation * Vector3.forward; fwd.y = 0f;
            Vector3 fromCamera = a - pose.Position; fromCamera.y = 0f;
            Assert.Greater(Vector3.Dot(fromCamera.normalized, fwd.normalized), 0.999f, "the centre pixel lands straight ahead of the camera");
            Assert.Greater(Vector3.Distance(a, target), 0.5f, "and BEYOND the player, because the camera aims at their chest, not their feet");
            Vector3 right;
            Assert.IsTrue(CameraFrameMath.TryProjectCursorToFloor(in pose, new Vector2(1500f, 540f), 0f, out right));
            Vector3 camRight = pose.Rotation * Vector3.right; camRight.y = 0f;
            Assert.Greater(Vector3.Dot((right - a).normalized, camRight.normalized), 0.99f, "moving the cursor right moves the hit along camera-right");
        }

        [Test]
        public void CursorProjection_FailsWhenRayCannotReachFloor()
        {
            CameraPose up = new CameraPose(new Vector3(0f, 5f, 0f), Quaternion.Euler(-30f, 0f, 0f), 58f, 16f / 9f, 1920f, 1080f, 1);
            Vector3 hit;
            Assert.IsFalse(CameraFrameMath.TryProjectCursorToFloor(in up, new Vector2(960f, 540f), 0f, out hit));
            CameraPose invalid = new CameraPose(Vector3.zero, Quaternion.identity, 0f, 0f, 0f, 0f, 0);
            Assert.IsFalse(CameraFrameMath.TryProjectCursorToFloor(in invalid, new Vector2(1f, 1f), 0f, out hit));
        }

        [Test]
        public void SafeFrame_PlayerInside_FarPointOutside_BehindFalse()
        {
            Vector3 target = Vector3.zero;
            CameraPose pose = CameraPose.OrbitDefault(target);
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, target, 0.1f), "the player's own feet are inside the safe frame at the shipped pose");
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in pose, target + Vector3.up * 1.5f, 0.1f), "and so is their head");
            Assert.IsFalse(CameraFrameMath.IsInSafeFrame(in pose, target + new Vector3(40f, 0f, 0f), 0.1f));
            Vector3 behind = pose.Position - pose.Rotation * Vector3.forward * 5f;
            Assert.IsFalse(CameraFrameMath.IsInSafeFrame(in pose, behind, 0f));
        }

        [Test]
        public void SafeFrame_UltrawideKeepsCentral16x9Band()
        {
            CameraPose baseline = CameraPose.OrbitDefault(Vector3.zero);
            CameraPose wide = new CameraPose(baseline.Position, baseline.Rotation, baseline.FieldOfView, 21f / 9f, 3440f, 1440f, 1);
            // A point at 90% of the ultrawide half-width is visible on screen but outside the 16:9 band.
            const float Depth = 10f;
            float tanHalf = Mathf.Tan(wide.FieldOfView * 0.5f * Mathf.Deg2Rad);
            Vector3 edge = wide.Position + wide.Rotation * new Vector3(0.9f * Depth * tanHalf * wide.Aspect, 0f, Depth);
            Vector2 ndc;
            Assert.IsTrue(CameraFrameMath.TryProject(in wide, edge, out ndc));
            Assert.AreEqual(0.9f, ndc.x, 1e-3f);
            Assert.IsFalse(CameraFrameMath.IsInSafeFrame(in wide, edge, 0f), "outside the 16:9 band on a 21:9 display");
            Vector3 inner = wide.Position + wide.Rotation * new Vector3(0.6f * Depth * tanHalf * wide.Aspect, 0f, Depth);
            Assert.IsTrue(CameraFrameMath.IsInSafeFrame(in wide, inner, 0f), "60% of 21:9 half-width is inside the 16:9 band (76%)");
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraModeRulesTests
    {
        [Test]
        public void Death_IsTerminalUntilReset()
        {
            Assert.IsFalse(CameraModeRules.CanTransition(CameraMode.Death, CameraMode.FreeCombat, false));
            Assert.IsFalse(CameraModeRules.CanTransition(CameraMode.Death, CameraMode.BossTransition, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.Death, CameraMode.Death, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.Death, CameraMode.FreeCombat, true), "Reset releases");
            Assert.IsTrue(CameraModeRules.IsTerminal(CameraMode.Victory));
        }

        [Test]
        public void StickyModes_ResistLowerRequests_YieldToHigher()
        {
            Assert.IsFalse(CameraModeRules.CanTransition(CameraMode.BossTransition, CameraMode.HardLockCombat, false));
            Assert.IsFalse(CameraModeRules.CanTransition(CameraMode.ArenaIntro, CameraMode.FreeCombat, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.ArenaIntro, CameraMode.FreeCombat, true), "ControlReturn releases");
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.StaggerFocus, CameraMode.BossTransition, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.BossTransition, CameraMode.Death, false));
            Assert.IsFalse(CameraModeRules.CanTransition(CameraMode.StaggerFocus, CameraMode.FreeCombat, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.StaggerFocus, CameraMode.FreeCombat, true));
        }

        [Test]
        public void CombatModes_SwitchFreely()
        {
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.FreeCombat, CameraMode.HardLockCombat, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.HardLockCombat, CameraMode.FreeCombat, false));
            Assert.IsTrue(CameraModeRules.CanTransition(CameraMode.SoftLockCombat, CameraMode.Hub, false));
            Assert.AreEqual(CameraMode.HardLockCombat, CameraModeRules.CombatModeFor(true, true));
            Assert.AreEqual(CameraMode.SoftLockCombat, CameraModeRules.CombatModeFor(false, true));
            Assert.AreEqual(CameraMode.FreeCombat, CameraModeRules.CombatModeFor(false, false));
        }

        [Test]
        public void Priorities_AreStrictlyOrdered_AndDefaultsWithinSpec()
        {
            Assert.Greater(CameraModeRules.Priority(CameraMode.Death), CameraModeRules.Priority(CameraMode.Victory));
            Assert.Greater(CameraModeRules.Priority(CameraMode.Victory), CameraModeRules.Priority(CameraMode.BossTransition));
            Assert.Greater(CameraModeRules.Priority(CameraMode.BossTransition), CameraModeRules.Priority(CameraMode.ArenaIntro));
            Assert.Greater(CameraModeRules.Priority(CameraMode.ArenaIntro), CameraModeRules.Priority(CameraMode.StaggerFocus));
            Assert.Greater(CameraModeRules.Priority(CameraMode.StaggerFocus), CameraModeRules.Priority(CameraMode.HardLockCombat));
            Assert.Greater(CameraModeRules.Priority(CameraMode.HardLockCombat), CameraModeRules.Priority(CameraMode.SoftLockCombat));
            Assert.Greater(CameraModeRules.Priority(CameraMode.SoftLockCombat), CameraModeRules.Priority(CameraMode.FreeCombat));
            CameraModeProfile[] all = CameraModeProfile.Defaults();
            Assert.AreEqual(CameraModeRules.ModeCount, all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                string problem;
                Assert.AreEqual((CameraMode)i, all[i].mode);
                Assert.IsTrue(all[i].IsWithinSpec(out problem), problem);
                Assert.LessOrEqual(all[i].aimLeadFraction, 0.08f);
            }
            Assert.AreEqual(0f, all[(int)CameraMode.Death].shakeBudgetScale, "no shake on the death beat");
            Assert.IsFalse(all[(int)CameraMode.BossTransition].uiVisible);
            // Wave E: the group-framing flags are gone with the target group. What a mode declares now is how much
            // authority a lock has over the yaw (D-024d) and whether the player drives the camera at all.
            Assert.AreEqual(1f, all[(int)CameraMode.HardLockCombat].lockYawWeight, 1e-6f, "a hard lock owns the yaw outright");
            Assert.AreEqual(0f, all[(int)CameraMode.FreeCombat].lockYawWeight, 1e-6f, "a free camera is never pulled");
            Assert.Greater(all[(int)CameraMode.SoftLockCombat].lockYawWeight, 0f, "soft lock assists");
            Assert.Less(all[(int)CameraMode.SoftLockCombat].lockYawWeight, 1f, "but never takes the stick");
            for (int i = 0; i < all.Length; i++)
            {
                CameraMode m = (CameraMode)i;
                if (CameraModeRules.IsCombat(m) || m == CameraMode.Hub || m == CameraMode.PracticeReplay)
                    Assert.IsTrue(all[i].playerControlled, m + " is a mode the player is playing in; they drive the camera");
                else
                    Assert.IsFalse(all[i].playerControlled, m + " is a cinematic beat; the player does not drive it");
                Assert.IsTrue(all[i].collision || !CameraModeRules.IsCombat(m), "every combat mode collides");
            }
            Assert.IsTrue(all[(int)CameraMode.Hub].allowZoom, "O-D1 survives: the cloister keeps its dolly");
            Assert.IsFalse(all[(int)CameraMode.FreeCombat].allowZoom, "a fight does not (DS3 has no combat zoom)");
        }
    }
}
