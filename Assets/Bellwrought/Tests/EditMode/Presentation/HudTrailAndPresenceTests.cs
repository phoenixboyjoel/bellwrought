// Bellwrought.Tests.EditMode.Presentation — the two HUD halves of SOULSLIKE_SPEC §5 (lane H2):
//   §5.5 the health bar snapped (direct fillAmount write, no chip, no ghost, no tween);
//   §5.6 the HUD never receded (no CanvasGroup and no alpha anywhere in the project).
// Both mechanisms are pure C# so they can be driven a tick at a time here; HudView only draws them.
using Bellwrought.Presentation;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("H2")]
    public sealed class HudTrailAndPresenceTests
    {
        // ------------------------------------------------------------------ the lagging damage bar

        [Test]
        public void LiveBarIsInstant_TrailHoldsThenDrains()
        {
            HudBarAnimator bar = new HudBarAnimator();
            bar.Reset(1f);
            bar.Set(0.60f, 100);

            Assert.AreEqual(0.60f, bar.Fill, 1e-5f, "the damage must read on the frame it lands");
            bar.Advance(100);
            Assert.AreEqual(1.00f, bar.Chip, 1e-5f, "the trail must stay at the pre-hit value");
            Assert.IsTrue(bar.ChipVisible);

            bar.Advance(100 + bar.HoldTicks - 1);
            Assert.AreEqual(1.00f, bar.Chip, 1e-5f, "still held one tick before the hold ends");

            bar.Advance(100 + bar.HoldTicks + bar.DrainTicks / 2);
            Assert.Less(bar.Chip, 1.00f, "the trail must be draining");
            Assert.Greater(bar.Chip, 0.60f, "…and must not have arrived yet");

            bar.Advance(100 + bar.HoldTicks + bar.DrainTicks);
            Assert.AreEqual(0.60f, bar.Chip, 1e-5f, "the trail meets the live bar at the end of the drain");
            Assert.IsFalse(bar.ChipVisible);
            Assert.AreEqual(0, bar.TicksRemaining(100 + bar.HoldTicks + bar.DrainTicks));
        }

        [Test]
        public void TrailIsFrameRateIndependent_AdvanceIsIdempotentInsideATick()
        {
            HudBarAnimator a = new HudBarAnimator();
            HudBarAnimator b = new HudBarAnimator();
            a.Reset(1f); b.Reset(1f);
            a.Set(0.5f, 0); b.Set(0.5f, 0);
            long t = a.HoldTicks + a.DrainTicks / 3;
            a.Advance(t);
            for (int i = 0; i < 8; i++) b.Advance(t);    // eight rendered frames inside one 60 Hz tick
            Assert.AreEqual(a.Chip, b.Chip, 1e-6f, "the trail must be a function of the tick, not of the frame count");
        }

        [Test]
        public void ASecondHitInsideTheWindowExtendsTheTrail_RatherThanRestartingItLower()
        {
            HudBarAnimator bar = new HudBarAnimator();
            bar.Reset(1f);
            bar.Set(0.80f, 0);
            bar.Advance(bar.HoldTicks + 2);
            float afterFirst = bar.Chip;
            Assert.Less(afterFirst, 1.00f);

            bar.Set(0.60f, bar.HoldTicks + 2);
            bar.Advance(bar.HoldTicks + 2);
            Assert.AreEqual(afterFirst, bar.Chip, 1e-5f,
                "a chain must read as one accumulating debt, not as the trail jumping down to the new value");
            Assert.AreEqual(0.60f, bar.Fill, 1e-5f);
        }

        [Test]
        public void ARiseTakesTheTrailWithIt()
        {
            HudBarAnimator bar = new HudBarAnimator();
            bar.Reset(0.4f);
            bar.Set(0.9f, 10);
            bar.Advance(10);
            Assert.AreEqual(0.9f, bar.Fill, 1e-5f);
            Assert.AreEqual(0.9f, bar.Chip, 1e-5f, "there is nothing owed upward");
            Assert.IsFalse(bar.ChipVisible);
        }

        [Test]
        public void TheTwoDurationsAreTheMeasuredOnes()
        {
            HudBarAnimator bar = new HudBarAnimator();
            // 19 ticks = morrowfang_hurt_front/left/right (clips.json). 27 ticks = 0.450 s, the measured length of the
            // impact surface clips. Both are assets, not preferences; changing either should be a deliberate act.
            Assert.AreEqual(19, bar.HoldTicks);
            Assert.AreEqual(27, bar.DrainTicks);
        }

        // ------------------------------------------------------------------ the receding HUD

        [Test]
        public void PresentWhileAnythingHappens_RecedesOnlyAfterTheQuietWindow()
        {
            HudPresence p = new HudPresence();
            int version = 1;
            p.Advance(0, version, false, false);
            Assert.AreEqual(1f, p.Alpha, 1e-5f);
            Assert.AreEqual(HudPresenceState.Present, p.State);

            // Quiet: the model stops moving. The HUD must stay lit for the whole quiet window first.
            for (long t = 1; t < p.QuietTicks; t++) p.Advance(t, version, false, false);
            Assert.AreEqual(1f, p.Alpha, 1e-5f, "the HUD must not start fading inside the quiet window");
            Assert.AreEqual(HudPresenceState.Present, p.State);

            for (long t = p.QuietTicks; t <= p.QuietTicks + p.FadeTicks; t++) p.Advance(t, version, false, false);
            Assert.AreEqual(HudPresenceState.Receded, p.State);
            Assert.AreEqual(HudPresence.DimAlpha, p.Alpha, 1e-4f, "…and must settle at the HUD's own authored dim");
        }

        [Test]
        public void ComesBackInstantly()
        {
            HudPresence p = new HudPresence();
            int version = 1;
            for (long t = 0; t <= p.QuietTicks + p.FadeTicks; t++) p.Advance(t, version, false, false);
            Assert.AreEqual(HudPresence.DimAlpha, p.Alpha, 1e-4f);

            p.Advance(p.QuietTicks + p.FadeTicks + 1, ++version, false, false);
            Assert.AreEqual(1f, p.Alpha, 1e-5f, "a HUD that eases back in is a HUD that is late");
        }

        [Test]
        public void UrgencyHoldsItLit_WhateverTheQuietTimerSays()
        {
            HudPresence p = new HudPresence();
            int version = 7;
            for (long t = 0; t < p.QuietTicks * 3; t++) p.Advance(t, version, true, false);
            Assert.AreEqual(1f, p.Alpha, 1e-5f, "a punish window, a broken guard or a committed boss may never dim");
            Assert.AreEqual(HudPresenceState.Present, p.State);
        }

        [Test]
        public void HiddenGoesAllTheWayOut_AndDoesSoAcrossTheFadeNotInOneFrame()
        {
            HudPresence p = new HudPresence();
            p.Advance(0, 1, false, false);
            p.Advance(1, 1, false, true);
            Assert.AreEqual(HudPresenceState.Hidden, p.State);
            Assert.Greater(p.Alpha, 0f, "the transition must not pop the HUD off in one frame");
            for (long t = 1; t <= 1 + p.FadeTicks; t++) p.Advance(t, 1, false, true);
            Assert.AreEqual(0f, p.Alpha, 1e-5f);
        }

        [Test]
        public void FadeIsFrameRateIndependent()
        {
            HudPresence a = new HudPresence();
            HudPresence b = new HudPresence();
            long t;
            for (t = 0; t <= a.QuietTicks + a.FadeTicks / 2; t++)
            {
                a.Advance(t, 1, false, false);
                for (int i = 0; i < 4; i++) b.Advance(t, 1, false, false);   // four frames per tick
            }
            Assert.AreEqual(a.Alpha, b.Alpha, 1e-6f, "the fade must be a function of the tick, not of the frame count");
        }

        [Test]
        public void TheDimIsTheHudsOwnAuthoredRatio()
        {
            // HudView ships phialEmpty (0.25, 0.24, 0.22) against phialFull (0.85, 0.80, 0.70): 0.294 / 0.300 / 0.314.
            Assert.AreEqual(0.30f, HudPresence.DimAlpha, 1e-4f);
            Assert.AreEqual(0.24f / 0.80f, HudPresence.DimAlpha, 1e-4f);
            // And the quiet window is HudView's own "how long does a HUD element stay up" (WeaponLabelTicks).
            Assert.AreEqual(HudView.WeaponLabelTicks, HudPresence.DefaultQuietTicks);
        }
    }
}
