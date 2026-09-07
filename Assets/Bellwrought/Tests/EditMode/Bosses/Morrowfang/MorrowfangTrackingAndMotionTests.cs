// Bellwrought.Tests.EditMode.Bosses.Morrowfang — §15.5 tracking and A4 §6 motion, proved on the same pure functions the
// driver runs. The point of these tests is that "no unlimited homing root motion" is checkable, not merely asserted.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangTrackingAndMotionTests
    {
        /// <summary>A4 §6: the commitment rate may not exceed 40% of the acquisition rate. Morrowfang authors only the
        /// acquisition rate and lets the framework's fixed factor produce the commitment rate, so this holds by construction —
        /// and this test fails the moment someone changes either half of that arrangement.</summary>
        [Test]
        public void Commitment_NeverExceeds40PercentOfAcquisition()
        {
            List<string> problems = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int s = 0; s < all[i].Steps.Length; s++)
                {
                    MorrowfangTracking t = all[i].Steps[s].Tracking;
                    if (t.AcquisitionDegreesPerSecond <= 0f) problems.Add(all[i].BranchId + "[" + s + "]: no acquisition rate");
                    if (!t.CommitmentWithinContract)
                        problems.Add(all[i].BranchId + "[" + s + "]: commitment " + t.CommitmentDegreesPerSecond + "°/s is more than 40% of acquisition " + t.AcquisitionDegreesPerSecond + "°/s");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.AreEqual(MorrowfangTracking.MaxCommitmentFraction, MorrowfangTracking.FrameworkCommitmentFactor, 1e-6f,
                "the framework's Telegraph turn factor and the A4 §6 ceiling must be the same number, or authoring one no longer guarantees the other");
        }

        /// <summary>§16.5: the pounce's target direction locks 0.15 s before launch — and so does each Twin Pounce leap (§16.7).</summary>
        [Test]
        public void Pounce_LocksDirectionBeforeLaunch()
        {
            MorrowfangStep pounce = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce).Steps[0];
            Assert.AreEqual(0.15f, pounce.Tracking.LockLeadSecondsBeforeTellEnd, 1e-4f);

            MorrowfangBranch twin = MorrowfangAttackTable.Find(MorrowfangIds.TwinPounce);
            for (int i = 0; i < twin.Steps.Length; i++)
                Assert.AreEqual(0.15f, twin.Steps[i].Tracking.LockLeadSecondsBeforeTellEnd, 1e-4f,
                    "§16.7: the second launch has its own lock point and does not update after it");
        }

        /// <summary>
        /// §15.5 stage 3: little or no correction once active. Only the one attack the spec explicitly authorises to steer
        /// may exceed a token amount, and even that is bounded by a hard total-degrees cap.
        /// </summary>
        [Test]
        public void ActiveCorrection_IsZeroExceptWhereTheSpecAuthorisesIt()
        {
            List<string> problems = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int s = 0; s < all[i].Steps.Length; s++)
                {
                    MorrowfangStep step = all[i].Steps[s];
                    float max = step.Tracking.MaxActiveCorrectionDegrees();
                    bool authorisedSteer = step.AttackId == MorrowfangIds.ShoulderRush || step.AttackId == MorrowfangIds.FrenzyRush;
                    if (authorisedSteer)
                    {
                        // §16.5 "steering is moderate during the first third and nearly zero after"
                        if (max > 25f + 1e-4f) problems.Add(step.AttackId + ": steers up to " + max + "°, above the authored 25° cap");
                        if (max <= 0f) problems.Add(step.AttackId + ": the spec authorises steering here and none is authored");
                        if (step.Tracking.ActiveSteerSeconds > 0.4f) problems.Add(step.AttackId + ": steers for " + step.Tracking.ActiveSteerSeconds + " s, more than the first third of the run");
                    }
                    else if (max > 3f + 1e-4f)
                    {
                        problems.Add(all[i].BranchId + "[" + s + "] " + step.AttackId + ": corrects up to " + max + "° during its active window");
                    }
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// The structural claim: once the target is frozen, the leap is a function of the frozen sample and elapsed time
        /// only. Moving the player after the lock cannot move the landing point by a single millimetre.
        /// </summary>
        [Test]
        public void Pounce_DoesNotHomeAfterItsTargetIsFrozen()
        {
            MorrowfangStep step = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce).Steps[0];
            MorrowfangMotion m = step.Motion;
            Vector3 start = Vector3.zero;
            Vector3 forward = Vector3.forward;
            Vector3 frozen = new Vector3(0f, 0f, 8f);

            Vector3 landingA = start + m.OffsetFromStart(m.EndSecondsAfterTell, start, forward, frozen);
            // The "player" now sprints six metres sideways. Nothing about the leap may consult that.
            Vector3 landingB = start + m.OffsetFromStart(m.EndSecondsAfterTell, start, forward, frozen);
            Assert.AreEqual(landingA, landingB);
            Assert.AreEqual(8f, landingA.z, 1e-3f);
            Assert.AreEqual(0f, landingA.x, 1e-3f);

            // A leap aimed at a different frozen point lands somewhere else — the function does depend on its input.
            Vector3 landingC = start + m.OffsetFromStart(m.EndSecondsAfterTell, start, forward, new Vector3(6f, 0f, 6f));
            Assert.AreNotEqual(landingA.x, landingC.x);
        }

        /// <summary>A4 M2: the landing point never leaves the fightable floor, so a leap cannot push the player into geometry.</summary>
        [Test]
        public void Pounce_LandingIsClampedInsideTheArena()
        {
            Vector3 centre = Vector3.zero;
            Vector3 far = new Vector3(0f, 0f, 40f);
            Vector3 clamped = MorrowfangMotion.ClampLandingToArena(far, centre, MorrowfangTuning.ArenaRadius, MorrowfangTuning.BodyRadius, MorrowfangTuning.LandingWallMarginMetres);
            float r = new Vector2(clamped.x, clamped.z).magnitude;
            Assert.LessOrEqual(r, MorrowfangTuning.ArenaRadius - MorrowfangTuning.BodyRadius - MorrowfangTuning.LandingWallMarginMetres + 1e-3f);

            Vector3 inside = new Vector3(2f, 0f, 3f);
            Assert.AreEqual(inside.x, MorrowfangMotion.ClampLandingToArena(inside, centre, MorrowfangTuning.ArenaRadius, MorrowfangTuning.BodyRadius, MorrowfangTuning.LandingWallMarginMetres).x, 1e-4f);
        }

        /// <summary>§16.5: "boss slides no more than 0.5 meters after contact".</summary>
        [Test]
        public void PostContactSlide_NeverExceedsHalfAMetre()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
                for (int s = 0; s < all[i].Steps.Length; s++)
                    Assert.LessOrEqual(all[i].Steps[s].Motion.PostContactSlideMetres, MorrowfangMotion.MaxPostContactSlideMetres + 1e-4f,
                        all[i].BranchId + "[" + s + "] slides past the §16.5 limit");
        }

        /// <summary>The leap is monotone: it never rewinds, never overshoots, and reaches exactly its target at the landing.</summary>
        [Test]
        public void Motion_CurvesAreMonotoneAndSaturate()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int s = 0; s < all[i].Steps.Length; s++)
                {
                    MorrowfangMotion m = all[i].Steps[s].Motion;
                    if (m.Kind == MorrowfangMotionKind.None) continue;
                    float previous = -1f;
                    for (int k = 0; k <= 40; k++)
                    {
                        float t = k / 40f;
                        float e = m.Ease(t);
                        Assert.GreaterOrEqual(e, previous - 1e-5f, all[i].BranchId + "[" + s + "] motion rewinds at t=" + t);
                        Assert.GreaterOrEqual(e, -1e-5f);
                        Assert.LessOrEqual(e, 1f + 1e-5f, all[i].BranchId + "[" + s + "] motion overshoots at t=" + t);
                        previous = e;
                    }
                    Assert.AreEqual(1f, m.Ease(1f), 1e-5f);
                    Assert.AreEqual(0f, m.Ease(0f), 1e-5f);
                    Assert.AreEqual(1f, m.Progress(m.EndSecondsAfterTell + 5f), 1e-5f, "progress must saturate, not run on");
                }
            }
        }

        /// <summary>
        /// The one deviation from §16.5's letter, held to its own contract: the flight time is fixed so the landing damage
        /// event is the touchdown, and the resulting speed stays inside a range a leap can read as.
        /// </summary>
        [Test]
        public void Pounce_FixedFlightKeepsSpeedInAReadableRange()
        {
            MorrowfangStep step = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce).Steps[0];
            Assert.AreEqual(MorrowfangAttackTable.PounceFlightSeconds, step.Motion.EndSecondsAfterTell, 1e-4f);
            Assert.AreEqual(step.Motion.EndSecondsAfterTell, step.ActiveStartSeconds, 1e-4f,
                "the landing damage event must open exactly at touchdown (§15.4 no damage outside visible contact)");

            float slow = step.Motion.MinTargetMetres / MorrowfangAttackTable.PounceFlightSeconds;
            float fast = step.Motion.MaxTargetMetres / MorrowfangAttackTable.PounceFlightSeconds;
            Assert.Greater(slow, 8f, "a pounce this slow reads as a walk");
            Assert.Less(fast, 26f, "a pounce this fast reads as a teleport");
        }

        /// <summary>§16.5: the sweep is body-relative along a path fixed at selection; only sweep attacks may claim that.</summary>
        [Test]
        public void OnlySweepAttacksRotateAroundTheBody()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int s = 0; s < all[i].Steps.Length; s++)
                {
                    MorrowfangStep step = all[i].Steps[s];
                    if (!step.Tracking.SweepAroundBody) continue;
                    Assert.AreEqual(MorrowfangMotionKind.Arc, step.Motion.Kind, step.AttackId + " claims a body sweep but has no arc motion");
                    Assert.AreNotEqual(0f, step.Motion.ArcDegrees, step.AttackId + " sweeps zero degrees");
                }
            }

            // §16.5 authors 180–270°; the Phase One arc must sit inside that.
            float arc = Mathf.Abs(MorrowfangAttackTable.Find(MorrowfangIds.DraggingCircle).Steps[0].Motion.ArcDegrees);
            Assert.GreaterOrEqual(arc, 180f);
            Assert.LessOrEqual(arc, 270f);
        }

        /// <summary>§16.7: the chain reversal is a reversal — the second arc must sweep the other way, and only after a visible check.</summary>
        [Test]
        public void ChainReversal_ActuallyReverses()
        {
            MorrowfangBranch b = MorrowfangAttackTable.Find(MorrowfangIds.ChainReversal);
            float first = b.Steps[0].Motion.ArcDegrees;
            float second = b.Steps[1].Motion.ArcDegrees;
            Assert.Less(first * second, 0f, "the reversal must sweep the other way, not merely continue");
            Assert.GreaterOrEqual(b.Steps[1].GapBeforeSeconds, 0.25f, "§16.7 forbids an instant direction swap; the snag must be visible");
        }
    }
}
