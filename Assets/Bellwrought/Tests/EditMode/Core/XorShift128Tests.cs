// Bellwrought.Tests.EditMode — XorShift128 determinism (SHARED_CONTRACTS §2: exactly one draw per selection).
using Bellwrought;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class XorShift128Tests
    {
        [Test]
        public void SameSeed_SameSequence()
        {
            XorShift128 a = new XorShift128(42u);
            XorShift128 b = new XorShift128(42u);
            for (int i = 0; i < 1000; i++)
            {
                Assert.AreEqual(a.NextU32(), b.NextU32(), "draw " + i);
            }
            Assert.AreEqual(a.State, b.State);
        }

        [Test]
        public void DifferentSeeds_DivergeImmediately()
        {
            XorShift128 a = new XorShift128(1u);
            XorShift128 b = new XorShift128(2u);
            Assert.AreNotEqual(a.NextU32(), b.NextU32());
        }

        [Test]
        public void SeedZero_IsRemapped_NeverAllZeroState()
        {
            XorShift128 z = new XorShift128(0u);
            uint first = z.NextU32();
            Assert.AreNotEqual(0u, first);
            bool anyNonZero = false;
            for (int i = 0; i < 16; i++) anyNonZero |= z.NextU32() != 0u;
            Assert.IsTrue(anyNonZero);
        }

        [Test]
        public void NextU32_AdvancesStateExactlyOncePerCall()
        {
            XorShift128 a = new XorShift128(99u);
            XorShift128 mirror = new XorShift128(99u);
            for (int i = 0; i < 64; i++)
            {
                uint before = a.State;
                a.NextU32();
                uint after = a.State;
                Assert.AreNotEqual(before, after, "call " + i + " must change the state digest");
                mirror.NextU32();
                Assert.AreEqual(mirror.State, a.State, "one draw per call: a mirror drawing once per call stays in lock-step");
            }
        }

        [Test]
        public void NextFloat01_AndNextInt_ConsumeExactlyOneDrawEach()
        {
            XorShift128 a = new XorShift128(7u);
            XorShift128 mirror = new XorShift128(7u);
            for (int i = 0; i < 100; i++)
            {
                float f = a.NextFloat01();
                mirror.NextU32();
                Assert.AreEqual(mirror.State, a.State, "NextFloat01 draws once");
                Assert.IsTrue(f >= 0f && f < 1f, "NextFloat01 in [0,1): " + f);

                int n = a.NextInt(3, 9);
                mirror.NextU32();
                Assert.AreEqual(mirror.State, a.State, "NextInt draws once");
                Assert.IsTrue(n >= 3 && n < 9, "NextInt in [3,9): " + n);
            }
        }

        [Test]
        public void NextInt_EmptyOrInvertedRange_ReturnsMin_WithoutDrawing()
        {
            XorShift128 a = new XorShift128(3u);
            uint before = a.State;
            Assert.AreEqual(5, a.NextInt(5, 5));
            Assert.AreEqual(5, a.NextInt(5, 2));
            Assert.AreEqual(before, a.State);
        }

        [Test]
        public void Reseed_ReplaysSequence_AndFromIndexGivesDistinctStreams()
        {
            XorShift128 a = new XorShift128(11u);
            uint x1 = a.NextU32();
            uint x2 = a.NextU32();
            a.Reseed(11u);
            Assert.AreEqual(x1, a.NextU32());
            Assert.AreEqual(x2, a.NextU32());

            XorShift128 selection = XorShift128.FromIndex(1234u, 0u);
            XorShift128 cosmetic = XorShift128.FromIndex(1234u, 1u);
            Assert.AreNotEqual(selection.NextU32(), cosmetic.NextU32(), "attempt streams differ");
            XorShift128 again = XorShift128.FromIndex(1234u, 0u);
            XorShift128 selection2 = XorShift128.FromIndex(1234u, 0u);
            Assert.AreEqual(again.NextU32(), selection2.NextU32());
        }

        [Test]
        public void ImplementsICombatRng_ThroughInterface_BoxedOnce()
        {
            ICombatRng rng = new XorShift128(21u);
            uint first = rng.NextU32();
            uint second = rng.NextU32();
            Assert.AreNotEqual(first, second, "calls through the boxed interface mutate the same box");
            XorShift128 plain = new XorShift128(21u);
            Assert.AreEqual(first, plain.NextU32());
            Assert.AreEqual(second, plain.NextU32());
        }
    }
}
