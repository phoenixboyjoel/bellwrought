// Bellwrought.Tests.EditMode.Camera — the HUD-safe framing solver (fix wave 2, critic cycle 1 defects 8/11: "after two
// backsteps the free camera parks the target under the HUD"). Pure math, no scene: the solver's own pose prediction is
// checked against the CinemachinePositionComposer model it mirrors, then both actors are projected through the solved pose
// at every position the Combat Lab kit actually reaches.
//
// Kit geometry, read from the shipped captures (Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\*\*.analysis.json):
// the Practice Effigy stands at (0, 0, 1.7) in every run; the player's render root starts at z 0, reaches +0.72 lunging in
// and −7.292 after the kit's two backsteps (glaive full kit). The effigy's lock point is its chest at 1.3 m and its
// silhouette top is the yoke finial at 2.47 m (PracticeEffigyGenerator); the player capsule is 1.7 m (PlayerBaseline.asset).
using Bellwrought.Camera;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Camera
{
    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraFramingSolverTests
    {
        private const float ReferenceHeight = FramingLimits.ReferenceHeightPixels;
        private static readonly Vector3 EffigyLockPoint = new Vector3(0f, 1.3f, 1.7f);
        /// <summary>Player render-root z at every position the kit reaches, widest separation last.</summary>
        private static readonly float[] KitPlayerZ = { 0.72f, 0f, -1f, -2f, -3f, -3.65f, -4.5f, -5.5f, -6.5f, -7.292f };

        private static Quaternion ArenaRotation => Quaternion.Euler(52f, 45f, 0f);

        private static FramingSubject Player(float z)
        {
            return new FramingSubject(new Vector3(0f, 0f, z), CameraModeService.PlayerGroupRadius,
                CameraModeService.PlayerFramingAbove, CameraModeService.PlayerFramingBelow);
        }

        private static FramingSubject Target()
        {
            return new FramingSubject(EffigyLockPoint, CameraModeService.TargetGroupRadius,
                CameraModeService.TargetFramingAbove, CameraModeService.TargetFramingBelow);
        }

        /// <summary>What the CinemachineTargetGroup in GroupAverage mode puts the composer on.</summary>
        private static Vector3 WeightedTrackingPoint(CameraModeProfile p, float playerZ)
        {
            Vector3 player = new Vector3(0f, 0f, playerZ);
            float sum = p.playerWeight + p.targetWeight;
            return (player * p.playerWeight + EffigyLockPoint * p.targetWeight) / sum;
        }

        private static FramingRequest RequestFor(CameraModeProfile p, float playerZ)
        {
            FramingRequest r = default;
            r.Rotation = ArenaRotation;
            r.FieldOfView = p.fieldOfView;
            r.Aspect = CameraFrameMath.SafeAspect;
            r.TrackingPoint = WeightedTrackingPoint(p, playerZ);
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.Distance = p.distance;
            r.MinDistance = Mathf.Min(p.zoomMin, p.distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, p.distance);
            r.AllowDolly = p.allowDolly;
            r.Player = Player(playerZ);
            r.Target = Target();
            r.HasTarget = true;
            r.Limits = FramingLimits.Default;
            return r;
        }

        /// <summary>Pixel row measured from the TOP of a 1080-line frame for an NDC y (+1 top, −1 bottom).</summary>
        private static float RowFromTop(float ndcY)
        {
            return (1f - CameraFramingSolver.NdcToFractionFromBottom(ndcY)) * ReferenceHeight;
        }

        private static float HudLineRow => FramingLimits.Default.TopReserved * ReferenceHeight;
        private static float HardBottomRow => (1f - FramingLimits.Default.HardBottom) * ReferenceHeight;

        // ------------------------------------------------------------------ the model the solver mirrors

        [Test]
        public void PredictedPose_MatchesTheComposerScreenPositionModel()
        {
            // CinemachinePositionComposer moves the camera by (−Δx·2·tan(fov/2)·d·aspect, +Δy·2·tan(fov/2)·d, 0) in camera
            // space for a change of Δ in Composition.ScreenPosition, i.e. ±0.5 is a screen edge and +y puts the target LOWER.
            Vector3 tracked = new Vector3(0f, 1f, 0f);
            CameraPose centred = CameraFramingSolver.PredictPose(ArenaRotation, 28f, CameraFrameMath.SafeAspect, tracked, Vector2.zero, 17f);
            Vector2 ndc;
            Assert.IsTrue(CameraFrameMath.TryProject(in centred, tracked, out ndc));
            Assert.AreEqual(0f, ndc.x, 1e-4f, "screen position 0 centres the tracked point");
            Assert.AreEqual(0f, ndc.y, 1e-4f);
            Assert.AreEqual(17f, Vector3.Distance(centred.Position, tracked), 1e-4f, "the camera sits CameraDistance behind the tracked point");

            CameraPose lowered = CameraFramingSolver.PredictPose(ArenaRotation, 28f, CameraFrameMath.SafeAspect, tracked, new Vector2(0f, 0.25f), 17f);
            Assert.IsTrue(CameraFrameMath.TryProject(in lowered, tracked, out ndc));
            Assert.AreEqual(-0.5f, ndc.y, 1e-3f, "+screenPosition.y is DOWN the screen (0.25 = a quarter of the height below centre)");

            CameraPose right = CameraFramingSolver.PredictPose(ArenaRotation, 28f, CameraFrameMath.SafeAspect, tracked, new Vector2(0.25f, 0f), 17f);
            Assert.IsTrue(CameraFrameMath.TryProject(in right, tracked, out ndc));
            Assert.AreEqual(0.5f, ndc.x, 1e-3f, "+screenPosition.x is RIGHT");

            Assert.AreEqual(0.45f, CameraFramingSolver.NdcToFractionFromBottom(-0.1f), 1e-4f,
                "the authored composition (0, 0.05) is the spec's 45 % from the bottom");
        }

        // ------------------------------------------------------------------ the defect, and the fix

        [Test]
        public void WithoutTheSolver_TheKitParksTheTargetInsideTheHudBand()
        {
            // Regression witness for critic-2 E5: at the authored composition and a fixed 17 m the effigy's top climbs off the
            // top of the frame as the player backsteps. This is the behaviour the solver replaces; if it ever stops being true
            // the fixture below is no longer testing anything.
            CameraModeProfile free = CameraModeProfile.Default(CameraMode.FreeCombat);
            FramingRequest near = RequestFor(free, 0f);
            FramingRequest far = RequestFor(free, -7.292f);

            float nearTop = FixedCompositionTargetTopRow(in near, free);
            float farTop = FixedCompositionTargetTopRow(in far, free);
            Assert.Greater(nearTop, HudLineRow, "at contact range the fixed composition is already clear of the HUD");
            Assert.Less(farTop, 0f, "after the kit's backsteps the fixed composition pushes the effigy's top off the top of the frame");
        }

        private static float FixedCompositionTargetTopRow(in FramingRequest r, CameraModeProfile p)
        {
            CameraPose pose = CameraFramingSolver.PredictPose(r.Rotation, r.FieldOfView, r.Aspect, r.TrackingPoint, p.screenPosition, p.distance);
            float minX, maxX, minY, maxY, feetY;
            Assert.IsTrue(CameraFramingSolver.ProjectBox(in pose, in r, out minX, out maxX, out minY, out maxY, out feetY));
            return RowFromTop(maxY);
        }

        [Test]
        public void Solver_KeepsTheTargetTopBelowTheHudBand_AtEveryKitPosition()
        {
            CameraMode[] modes = { CameraMode.FreeCombat, CameraMode.SoftLockCombat, CameraMode.HardLockCombat };
            foreach (CameraMode mode in modes)
            {
                CameraModeProfile p = CameraModeProfile.Default(mode);
                for (int i = 0; i < KitPlayerZ.Length; i++)
                {
                    float z = KitPlayerZ[i];
                    FramingRequest r = RequestFor(p, z);
                    FramingSolution s = CameraFramingSolver.Solve(in r);
                    string where = mode + " at playerZ " + z.ToString("0.###");

                    float topRow = RowFromTop(s.BoxMaxY);
                    Assert.GreaterOrEqual(topRow, HudLineRow - 1f, where + ": the framed box's top must stay below the reserved HUD band (row " + HudLineRow.ToString("0.0") + "), was row " + topRow.ToString("0.0"));

                    float feetRow = RowFromTop(s.PlayerFeetY);
                    Assert.LessOrEqual(feetRow, HardBottomRow + 1f, where + ": the player's feet must stay above the hard bottom limit (row " + HardBottomRow.ToString("0.0") + "), were row " + feetRow.ToString("0.0"));
                    Assert.Greater(feetRow, topRow, where + ": the player stands below the target's crown in this projection");

                    Assert.LessOrEqual(Mathf.Abs(s.BoxMinX), FramingLimits.Default.Side > 0f ? 1f : 1f, where + ": inside the frame");
                    Assert.LessOrEqual(Mathf.Abs(s.ScreenPosition.x), 0.45f, where + ": composition stays inside the clamp");
                    Assert.LessOrEqual(Mathf.Abs(s.ScreenPosition.y), 0.45f, where);
                }
            }
        }

        [Test]
        public void Solver_NeverLeavesTheModeZoomRange_AndNeverTouchesTheFieldOfView()
        {
            CameraMode[] modes = { CameraMode.FreeCombat, CameraMode.SoftLockCombat, CameraMode.HardLockCombat };
            foreach (CameraMode mode in modes)
            {
                CameraModeProfile p = CameraModeProfile.Default(mode);
                for (int i = 0; i < KitPlayerZ.Length; i++)
                {
                    FramingRequest r = RequestFor(p, KitPlayerZ[i]);
                    FramingSolution s = CameraFramingSolver.Solve(in r);
                    string where = mode + " at playerZ " + KitPlayerZ[i].ToString("0.###");
                    Assert.GreaterOrEqual(s.Distance, r.MinDistance - 1e-3f, where + ": dolly under the mode minimum");
                    Assert.LessOrEqual(s.Distance, r.MaxDistance + 1e-3f, where + ": dolly over the mode maximum");
                    if (!p.allowDolly) Assert.AreEqual(p.distance, s.Distance, 1e-4f, where + ": a mode without allowDolly never moves the camera distance");
                    Assert.AreEqual(p.fieldOfView, s.Pose.FieldOfView, 1e-4f, where + ": framing never changes the FOV (px/m stays constant, A5)");
                    Assert.LessOrEqual(s.Iterations, CameraFramingSolver.MaxIterations, where);
                }
            }
        }

        [Test]
        public void HardLock_CentresThePairInsteadOfThePlayersFeet()
        {
            CameraModeProfile free = CameraModeProfile.Default(CameraMode.FreeCombat);
            CameraModeProfile lockMode = CameraModeProfile.Default(CameraMode.HardLockCombat);
            Assert.IsTrue(lockMode.preferPairCentre, "§7 lock framing composes on the pair, not the player");
            Assert.IsFalse(free.preferPairCentre);

            const float z = -3.65f; // one backstep: the distance the kit's dodge covers
            FramingSolution freeSolution = CameraFramingSolver.Solve(RequestFor(free, z));
            FramingSolution lockSolution = CameraFramingSolver.Solve(RequestFor(lockMode, z));

            float freeCentre = 0.5f * (freeSolution.BoxMinY + freeSolution.BoxMaxY);
            float lockCentre = 0.5f * (lockSolution.BoxMinY + lockSolution.BoxMaxY);
            Assert.Less(Mathf.Abs(lockCentre + 2f * lockMode.screenPosition.y), 0.05f,
                "hard lock puts the pair's vertical centre on the authored composition");
            Assert.Greater(Mathf.Abs(freeCentre - lockCentre) * 0.5f * ReferenceHeight, 40f,
                "the lock reframe has to be visible: the pair's centre moves more than 40 px between the free and locked solutions");
        }

        [Test]
        public void HudSafeOff_AllowsTheFullFrame()
        {
            CameraModeProfile p = CameraModeProfile.Default(CameraMode.FreeCombat);
            FramingRequest safe = RequestFor(p, -5.5f);
            FramingRequest unsafeTop = safe;
            unsafeTop.Limits = FramingLimits.Default.WithTopReserved(FramingLimits.Default.Side);

            FramingSolution a = CameraFramingSolver.Solve(in safe);
            FramingSolution b = CameraFramingSolver.Solve(in unsafeTop);
            Assert.Less(RowFromTop(b.BoxMaxY), RowFromTop(a.BoxMaxY),
                "with the HUD reservation lifted the solver is free to let the box rise");
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Camera")]
    public sealed class CameraImpulseLegibilityTests
    {
        /// <summary>Rows of a 1080-line frame the camera moves for an admitted trauma, at the spec pose.</summary>
        private static float Pixels(float trauma)
        {
            return CameraImpulseBudget.DisplacementFor(trauma) * CameraImpulseBudget.SpecPixelsPerMetre;
        }

        [Test]
        public void SpecPixelsPerMetre_MatchesTheSpecPose()
        {
            // 1080 rows over a visible height of 2 · 17 m · tan(14°).
            float visibleHeight = 2f * 17f * Mathf.Tan(28f * 0.5f * Mathf.Deg2Rad);
            Assert.AreEqual(FramingLimits.ReferenceHeightPixels / visibleHeight, CameraImpulseBudget.SpecPixelsPerMetre, 0.5f);
        }

        [Test]
        public void EveryCategoryCapProducesALegibleButBoundedKick()
        {
            // critic cycle 1 E12: the admitted 0.38 moved the frame 0 px and "even the design maximum is sub-legible".
            Assert.Greater(Pixels(CameraImpulseBudget.CapFor(0)), 6f, "a light hit still has to move the frame");
            Assert.Greater(Pixels(CameraImpulseBudget.CapFor(1)), 12f, "a heavy contact (0.38) reads as a kick");
            Assert.Greater(Pixels(CameraImpulseBudget.CapFor(3)), 18f, "a Break is the biggest routine kick");
            for (byte c = 0; c < CameraImpulseBudget.CategoryCaps.Length; c++)
                Assert.LessOrEqual(Pixels(CameraImpulseBudget.CapFor(c)), 24f, "category " + c + " must not approach the character's height (217 px)");

            float hardCapPixels = Pixels(CameraImpulseBudget.HardCap);
            Assert.LessOrEqual(hardCapPixels, FramingLimits.HudMarginFraction * FramingLimits.ReferenceHeightPixels,
                "a full-cap impulse must fit inside the framing solver's HUD slop so shake can never push the target under the HUD");
        }

        [Test]
        public void ShakeSettingsStillHardZeroTheKick()
        {
            CameraImpulseBudget b = new CameraImpulseBudget { Scale = 0f };
            float admitted;
            Assert.IsFalse(b.TryAdmit(1, 0.38f, 10, out admitted), "camera shake 0 admits nothing at the new amplitude too");
            Assert.AreEqual(0f, CameraImpulseBudget.DisplacementFor(0f), 1e-6f);
            Assert.AreEqual(CameraImpulseBudget.MaxDisplacementMetres * CameraImpulseBudget.HardCap,
                CameraImpulseBudget.DisplacementFor(5f), 1e-6f, "displacement is clamped at the hard cap");
        }
    }
}
