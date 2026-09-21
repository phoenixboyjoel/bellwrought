// Bellwrought.Tests.EditMode.Combat — Wave D, D-6. HitShapeSynthesizer.SynthesizeFrontalArc is what lets an attacker with
// no baked clip (a boss, the Practice Effigy) travel the player's own HitDetection path instead of a second, cheaper one.
// It has to do three things honestly: reach forward from the chest in the ROOT frame, be absent outside the active
// window so nothing can sweep a window the owner has not opened, and label itself Synthesized so the shipping validator
// and the analysis ledger can see it is placeholder geometry.
using Bellwrought.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F2")]
    [Category("Combat")]
    public sealed class BossHitShapeSynthesisTests
    {
        [Test]
        public void FrontalCapsule_ReachesForwardInTheRootFrameAndTransformsWithYaw()
        {
            HitShapeTrack track = HitShapeSynthesizer.SynthesizeFrontalArc(0, 8, 1.45f, 0f, 2.1f, 0.45f, 0f, ContactBand.Head);
            Assert.AreEqual(1, track.ChainLength);
            Assert.AreEqual(8, track.SampleCount);
            Assert.AreEqual(HitShapeSource.Synthesized, track.Source, "placeholder geometry must never claim to be baked");

            Capsule local; ContactBand band;
            Assert.IsTrue(track.TryGetLocal(0, 0, out local, out band));
            Assert.AreEqual(ContactBand.Head, band);
            Assert.AreEqual(0.45f, local.Radius, 1e-4f);
            Assert.AreEqual(new Vector3(0f, 1.45f, 0f), local.A);
            Assert.AreEqual(new Vector3(0f, 1.45f, 2.1f), local.B, "the capsule reaches 2.1 m along the root's +Z");

            // Facing east (+X): the same local capsule must point east once transformed by the sim root pose.
            Capsule world = CapsuleMath.ToWorld(in local, new Vector3(5f, 0f, -2f), 90f);
            Assert.AreEqual(new Vector3(5f, 1.45f, -2f), world.A, "the near end sits at the owner's chest");
            Assert.That(world.B.x, Is.EqualTo(7.1f).Within(1e-3f), "the far end reaches east");
            Assert.That(world.B.z, Is.EqualTo(-2f).Within(1e-3f));
        }

        [Test]
        public void OutsideTheActiveWindow_ThereIsNoCapsuleAtAll()
        {
            HitShapeTrack track = HitShapeSynthesizer.SynthesizeFrontalArc(4, 10, 1.3f, 0.6f, 2.0f, 0.35f, 120f, ContactBand.Head);
            Capsule c; ContactBand band;
            for (int t = 0; t < 4; t++)
                Assert.IsFalse(track.TryGetLocal(t, 0, out c, out band), "tick " + t + " is before the window and must have no capsule");
            for (int t = 4; t < 10; t++)
                Assert.IsTrue(track.TryGetLocal(t, 0, out c, out band), "tick " + t + " is inside the window and must have one");

            string problem;
            Assert.IsTrue(track.Validate(4, 10, out problem), problem);
        }

        [Test]
        public void AnArcSweepsFromMinusHalfToPlusHalfAcrossTheWindow()
        {
            const float arc = 120f;
            HitShapeTrack track = HitShapeSynthesizer.SynthesizeFrontalArc(0, 9, 1.3f, 0.6f, 2.0f, 0.35f, arc, ContactBand.Head);
            Capsule first, last; ContactBand band;
            Assert.IsTrue(track.TryGetLocal(0, 0, out first, out band));
            Assert.IsTrue(track.TryGetLocal(8, 0, out last, out band));
            Assert.That(AngleOf(first), Is.EqualTo(-arc * 0.5f).Within(1e-3f), "the sweep opens at -arc/2, as the effigy has always drawn it");
            Assert.That(AngleOf(last), Is.EqualTo(-arc * 0.5f + arc * (8f / 9f)).Within(1e-3f), "and is still travelling on the window's last tick");
            Assert.Greater(AngleOf(last), AngleOf(first), "the sweep travels");
        }

        [Test]
        public void DegenerateInput_ProducesAnEmptyTrackRatherThanAHitboxThatCannotBeTrusted()
        {
            Assert.IsTrue(HitShapeSynthesizer.SynthesizeFrontalArc(0, 0, 1.3f, 0f, 2f, 0.4f, 0f, ContactBand.Head).IsEmpty, "a zero-length window has no shape");
            Assert.IsTrue(HitShapeSynthesizer.SynthesizeFrontalArc(0, 6, 1.3f, 0f, 0f, 0.4f, 0f, ContactBand.Head).IsEmpty, "no reach, no capsule");
            Assert.IsTrue(HitShapeSynthesizer.SynthesizeFrontalArc(0, 6, 1.3f, 0f, 2f, 0f, 0f, ContactBand.Head).IsEmpty, "no radius, no capsule");
        }

        /// <summary>Planar angle of a capsule's axis from the root's +Z, in degrees.</summary>
        private static float AngleOf(in Capsule c)
        {
            Vector3 d = c.B - c.A;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
    }
}
