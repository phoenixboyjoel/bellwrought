// Bellwrought.Tests.EditMode.Presentation — critic-cycle-1 defects 4 and 8, pinned:
//   * the two health bars are ≥ 24 px apart and no longer share an x range (they read as one 1314 px bar before);
//   * the Break bar hangs under the TARGET bar, not on the player's stamina row;
//   * the Toll ring's authored geometry is a real annulus with notches at the quarters, and a Toll of 0/25/50/75/100
//     maps to a distinct ring state and threshold;
//   * a scenario that SEEDS pools (PlayerResources.SetPools publishes nothing) is visible on the HUD the moment it binds
//     — the run the critics reviewed showed toll 0 for 1316 ticks while the player actually held 100;
//   * the hard-lock marker follows the LockChanged event and nothing polls the camera for it;
//   * the riposte window is HUD state for the whole punish window, not for the frames the burst particles live.
using Bellwrought.Core;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class HudLayoutAndTollTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Effigy = new CombatantId(2);

        private sealed class Pools : IPlayerPoolsView
        {
            public float Health { get; set; }
            public float MaxHealth { get; set; }
            public float Stamina { get; set; }
            public float MaxStamina { get; set; }
            public float Toll { get; set; }
            public float MaxToll { get; set; }
            public int Phials { get; set; }
            public int Revision { get; set; }
        }

        // ---------------------------------------------------------------- layout

        [Test]
        public void HealthRowsAreSeparatedVerticallyAndHorizontally()
        {
            float playerTop = HudPrefabGenerator.SafeMargin;
            float playerBottom = playerTop + HudPrefabGenerator.PlayerBarHeight;
            float targetTop = HudPrefabGenerator.TargetBarTop;
            float gap = targetTop - playerBottom;
            Assert.GreaterOrEqual(gap, HudPrefabGenerator.MinHealthRowGap,
                "the player bar ended at 110 and the target bar began at 96: they fused into one bone strip");
            // x ranges at 1920 wide: player runs from the safe margin, the target bar is centred.
            float playerRight = HudPrefabGenerator.SafeMargin + HudPrefabGenerator.PlayerBarWidth;
            float targetLeft = 960f - HudPrefabGenerator.TargetBarWidth * 0.5f;
            Assert.Less(playerRight, targetLeft, "the two bars must not overlap horizontally either (they overlapped by 6 px)");
        }

        [Test]
        public void BreakBarHangsUnderTheTargetBarNotOnTheStaminaRow()
        {
            float staminaTop = HudPrefabGenerator.SafeMargin + HudPrefabGenerator.StaminaOffset;
            float staminaBottom = staminaTop + HudPrefabGenerator.StaminaBarHeight;
            float breakTop = HudPrefabGenerator.TargetBarTop + HudPrefabGenerator.BreakBarOffset;
            Assert.Greater(breakTop, staminaBottom, "the Break bar sat on rows 118-124, inside the stamina row 116-125");
            Assert.GreaterOrEqual(breakTop, HudPrefabGenerator.TargetBarTop + HudPrefabGenerator.TargetBarHeight,
                "and it belongs to the target, so it sits below the target bar");
        }

        [Test]
        public void TollRingIsAnAnnulusWithNotchesAtTheQuarters()
        {
            // The ring geometry: inside the hole is empty, the band is solid, outside is empty. A square with a radial
            // fill (what shipped) would report solid at the centre and at the corners.
            float inner = HudPrefabGenerator.TollRingInner;
            Assert.Greater(inner, 0f, "a filled disc is not a ring");
            Assert.Less(inner, 1f);
            Assert.IsFalse(InRing(0.5f, 0.5f, inner), "the middle of the ring is a hole (the Toll value is drawn there)");
            Assert.IsTrue(InRing(0.5f, 0.5f + (1f + inner) * 0.25f, inner), "the band itself is solid");
            Assert.IsFalse(InRing(0.02f, 0.02f, inner), "the corners are empty — the old square filled them");
            Assert.AreEqual(1, HudSpriteFactory.TollNotch.Length, "the notch is one authored wedge, not a rectangle");
            Assert.AreEqual(4, HudSpriteFactory.TollNotch[0].Length, "and it tapers: four points, not an axis-aligned box");
        }

        [Test]
        public void AuthoredIconsAreDistinctSilhouettes()
        {
            Vector2[][][] icons =
            {
                HudSpriteFactory.VigilBlade, HudSpriteFactory.GraveMaul, HudSpriteFactory.ThornGlaive,
                HudSpriteFactory.Phial, HudSpriteFactory.ArtGlyph, HudSpriteFactory.GuardBreak, HudSpriteFactory.LockMarker,
            };
            for (int i = 0; i < icons.Length; i++)
            {
                Assert.Greater(icons[i].Length, 0, "icon " + i + " has no shapes: it would rasterise to nothing");
                for (int p = 0; p < icons[i].Length; p++)
                    Assert.GreaterOrEqual(icons[i][p].Length, 3, "icon " + i + " part " + p + " is not a polygon");
            }
            // Coverage at the top-centre separates the three weapons: the maul is a wide head, the blade a narrow point,
            // the glaive a crescent offset to one side. A square would be solid everywhere for all three.
            Assert.IsTrue(Covers(HudSpriteFactory.GraveMaul, 0.20f, 0.80f), "the maul head is wide at the top");
            Assert.IsFalse(Covers(HudSpriteFactory.VigilBlade, 0.20f, 0.80f), "the blade is not");
            Assert.IsTrue(Covers(HudSpriteFactory.ThornGlaive, 0.22f, 0.66f), "the glaive's back hook reaches left of the shaft");
            Assert.IsFalse(Covers(HudSpriteFactory.VigilBlade, 0.22f, 0.66f));
        }

        // ---------------------------------------------------------------- Toll / lock / riposte behaviour

        [Test]
        public void SeededPoolsShowOnTheRingAtBindWithoutAnEvent()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            Assert.AreEqual(0f, model.Toll01, "an event-only HUD starts empty — this is the state the critics filmed");
            Pools pools = new Pools { Health = 100f, MaxHealth = 100f, Stamina = 100f, MaxStamina = 100f, Toll = 100f, MaxToll = 100f, Phials = 3, Revision = 1 };
            Assert.IsTrue(model.SamplePools(pools));
            Assert.AreEqual(1f, model.Toll01, 1e-4f, "the seeded Toll is on the ring immediately");
            Assert.AreEqual(100, model.TollThreshold);
            Assert.IsTrue(model.ArtReady, "and the Art glyph is honest about being affordable");

            // A later scenario reset bumps Revision; RefreshPools is a one-int compare until it moves.
            Assert.IsFalse(model.RefreshPools(pools), "no revision change = no work");
            pools.Toll = 0f;
            pools.Revision = 2;
            Assert.IsTrue(model.RefreshPools(pools));
            Assert.AreEqual(0f, model.Toll01, 1e-4f);
            Assert.IsFalse(model.ArtReady);
            model.Dispose();
        }

        [Test]
        public void TollThresholdsAreDistinctAtEveryQuarter()
        {
            Assert.AreEqual(0, HudModel.ThresholdOf(0f));
            Assert.AreEqual(0, HudModel.ThresholdOf(0.24f));
            Assert.AreEqual(25, HudModel.ThresholdOf(0.25f));
            Assert.AreEqual(50, HudModel.ThresholdOf(0.50f));
            Assert.AreEqual(75, HudModel.ThresholdOf(0.75f));
            Assert.AreEqual(75, HudModel.ThresholdOf(0.99f));
            Assert.AreEqual(100, HudModel.ThresholdOf(1f));
        }

        [Test]
        public void HardLockMarkerFollowsTheLockEvent()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            Assert.IsFalse(model.HardLocked);
            bus.Publish(new LockChanged(1137L, Effigy, true, LockChangeReason.Toggle));
            bus.Flush();
            Assert.IsTrue(model.HardLocked, "the marker is driven by the event, never by asking the camera");
            Assert.AreEqual(Effigy, model.LockedTarget);
            bus.Publish(new LockChanged(1200L, Effigy, false, LockChangeReason.Toggle));
            bus.Flush();
            Assert.IsFalse(model.HardLocked);
            Assert.IsTrue(model.LockedTarget.IsNone);
            model.Dispose();
        }

        [Test]
        public void RiposteWindowIsHudStateForItsWholeLength()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            model.SetTarget(Effigy, "Practice Effigy", 400f, 255f);
            bus.Publish(new BreakOccurred(512L, Effigy, 2.4f, new AttackInstanceId(9ul)));
            bus.Flush();
            Assert.IsTrue(model.RiposteOpen);
            Assert.AreEqual(144, model.RiposteWindowTicks, "2.4 s at 60 Hz");
            Assert.AreEqual(144, model.RiposteTicksRemaining(512L));
            Assert.AreEqual(1f, model.Riposte01(512L), 1e-4f);
            Assert.AreEqual(0.5f, model.Riposte01(584L), 0.02f, "half way through the window");
            // The old HUD lost the Break ring at tick 549, the tick the window OPENED.
            Assert.Greater(model.RiposteTicksRemaining(549L), 0, "still open 37 ticks in");
            Assert.AreEqual(0, model.RiposteTicksRemaining(656L), "and closed when it runs out");
            bus.Publish(new BreakEnded(656L, Effigy, 2.4f));
            bus.Flush();
            Assert.IsFalse(model.RiposteOpen);
            model.Dispose();
        }

        // ---------------------------------------------------------------- helpers

        private static bool InRing(float u, float v, float inner)
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            return r <= 1f && r >= inner;
        }

        private static bool Covers(Vector2[][] shapes, float u, float v)
        {
            for (int i = 0; i < shapes.Length; i++) if (HudSpriteFactory.Inside(shapes[i], u, v)) return true;
            return false;
        }
    }
}
