// Bellwrought.Tests.EditMode.Presentation — R-049's arithmetic, and the HUD layout decision E1 measured and left open.
//
// What is pinned here:
//   * outside the horizontal cone the mark's clock position IS the bearing, to a hundredth of a degree, all the way
//     round the circle - the claim the feature lives or dies on;
//   * the PROJECTED rule this replaced compressed 90 degrees of real bearing into 3.6 degrees of screen, kept as a
//     measurement so nobody simplifies the compass back into a projection;
//   * "bottom-centre means directly behind you" is a convention, so it is asserted, not left to drift;
//   * the marker's track never crosses a HUD element - swept in half-degree steps, the whole circle;
//   * the bottom cluster is out of the column the player renders in, which is the answer to the question E1 pinned as
//     a measurement (`CameraOrbitFramingTests.HardLock_HoldsThePlayerToo_AndOnlyTheBottomHudBandIsCrowded`);
//   * the commit window opens on TelegraphStarted and closes - on the swing, on a Break, on death, and on a timeout -
//     because a marker that latched "danger" on would be worse than no marker.
using Bellwrought.Core;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class BossMarkerTests
    {
        private const float Fov = 58f;
        private const float Aspect = 16f / 9f;
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Boss = new CombatantId(2);

        // ---------------------------------------------------------------- the bearing

        [Test]
        public void VisibilityIsStillTheExactProjection()
        {
            // The compass places the MARK; the projection still answers "is it on screen" and still places the reticle.
            float tanV = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Aspect;
            MarkerBearing b = BossMarkerMath.Solve(new Vector3(1f, 1f, 5f), 11f, Fov, Aspect);
            Assert.IsFalse(b.Behind);
            Assert.AreEqual(1f / (5f * tanH), b.Ndc.x, 1e-4f);
            Assert.AreEqual(1f / (5f * tanV), b.Ndc.y, 1e-4f);
            Assert.AreEqual(5.196f, b.DistanceMetres, 0.01f);
        }

        [Test]
        public void OutsideTheHorizontalConeTheMarkersClockPositionIsTheBearing()
        {
            // THE CLAIM THIS FEATURE LIVES OR DIES ON. Up is ahead, right is 90 degrees to your right, bottom-centre is
            // directly behind you, and in between the mark is at the bearing itself - not near it, at it.
            for (float yaw = -180f; yaw <= 180f; yaw += 7.5f)
            {
                if (Mathf.Abs(yaw) < BossMarkerMath.HorizontalHalfFovDegrees(Fov, Aspect)) continue;
                Vector3 local = Quaternion.Euler(0f, yaw, 0f) * (Vector3.forward * 9f) + Vector3.down * 0.8f;
                MarkerBearing b = BossMarkerMath.Solve(local, yaw, Fov, Aspect);
                float expected = yaw < 0f ? yaw + 360f : yaw;
                Assert.AreEqual(0f, Mathf.DeltaAngle(b.ClockDegrees, expected), 0.01f,
                    "a target at " + yaw + " degrees marked at " + b.ClockDegrees);
            }
        }

        [Test]
        public void TheProjectedRuleThisReplacedCompressedTheWholeSideIntoFourDegrees()
        {
            // The measurement that forced the compass, kept so nobody "simplifies" this back to a projection. The
            // projected direction for a floor-level boss at 9 m is (x/tanH, y/tanV) normalized; at 45 and at 135
            // degrees of azimuth those two directions are within a few degrees of each other - about 37 px of travel
            // on the track for 90 degrees of real movement. The rule that shipped separates them by exactly 90.
            float lowest = float.MaxValue, highest = float.MinValue;
            for (float azimuth = 45f; azimuth <= 135f; azimuth += 5f)
            {
                Vector3 local = Quaternion.Euler(0f, azimuth, 0f) * (Vector3.forward * 9f) + Vector3.down * 0.8f;
                float old = OldProjectedClockDegrees(local);
                if (old < lowest) lowest = old;
                if (old > highest) highest = old;
            }
            Assert.Less(highest - lowest, 5f,
                "the projected rule spread 90 degrees of real bearing over " + (highest - lowest) + " degrees of screen");

            MarkerBearing shipped45 = BossMarkerMath.Solve(new Vector3(6.364f, -0.8f, 6.364f), 45f, Fov, Aspect);
            MarkerBearing shipped135 = BossMarkerMath.Solve(new Vector3(6.364f, -0.8f, -6.364f), 135f, Fov, Aspect);
            Assert.AreEqual(90f, Mathf.Abs(Mathf.DeltaAngle(shipped45.ClockDegrees, shipped135.ClockDegrees)), 0.5f,
                "the compass separates them by the 90 degrees that actually lie between them");
        }

        [Test]
        public void ABossDirectlyBehindReadsAtBottomCentreWhateverItsHeight()
        {
            // The convention, and it is unconditional: a compass at 180 degrees is bottom-centre whether the boss is on
            // the floor or rearing over you. The projected rule could not say this - a boss behind AND above read at
            // the TOP of the screen, which tells the player to look the one way that will not find it.
            MarkerBearing onFloor = BossMarkerMath.Solve(new Vector3(0f, -0.8f, -9f), 180f, Fov, Aspect);
            MarkerBearing overhead = BossMarkerMath.Solve(new Vector3(0f, 6f, -9f), 180f, Fov, Aspect);
            Assert.AreEqual(180f, onFloor.ClockDegrees, 0.5f, "a boss at your back reads at the bottom of the screen");
            Assert.AreEqual(180f, overhead.ClockDegrees, 0.5f, "and still does when it is above you");
        }

        [Test]
        public void InsideTheConeTheElevationDecides()
        {
            // The pitch band is -20..+58, so a player looking down puts the boss above the frame while it is still
            // dead ahead in yaw. A compass alone would say "ahead" and the mark would sit at the top either way; the
            // elevation term is weighted in exactly here, where it is the only thing that can distinguish.
            MarkerBearing above = BossMarkerMath.Solve(new Vector3(0f, 9f, 5f), 0f, Fov, Aspect);
            MarkerBearing below = BossMarkerMath.Solve(new Vector3(0f, -9f, 5f), 0f, Fov, Aspect);
            Assert.AreEqual(0f, above.ClockDegrees, 1f, "above the frame reads at the top");
            Assert.AreEqual(180f, below.ClockDegrees, 1f, "below the frame reads at the bottom");
            Assert.IsTrue(BossMarkerMath.ShouldShow(in above, false), "and both are genuinely off frame");
            Assert.IsTrue(BossMarkerMath.ShouldShow(in below, false));
        }

        [Test]
        public void EveryBearingRoundTheCircleIsItsOwnReadingAndPointsTheRightWay()
        {
            // A boss walked the whole way round at 5 degrees a step. Every step must move the mark, and every step
            // must put it on the side the player has to turn to.
            float previous = float.NaN;
            int shown = 0;
            for (int i = 0; i < 72; i++)
            {
                float azimuth = i * 5f;
                float yaw = Mathf.DeltaAngle(0f, azimuth);
                Vector3 local = Quaternion.Euler(0f, azimuth, 0f) * (Vector3.forward * 9f) + Vector3.down * 0.8f;
                MarkerBearing b = BossMarkerMath.Solve(local, yaw, Fov, Aspect);
                if (!BossMarkerMath.ShouldShow(in b, false)) continue;   // still on screen: the marker is correctly absent
                shown++;
                if (yaw > 2f && yaw < 178f) Assert.Greater(b.Direction.x, 0f, "a boss " + yaw + " deg RIGHT must mark right");
                if (yaw < -2f && yaw > -178f) Assert.Less(b.Direction.x, 0f, "a boss " + yaw + " deg LEFT must mark left");
                if (!float.IsNaN(previous))
                {
                    float step = Mathf.Abs(Mathf.DeltaAngle(b.ClockDegrees, previous));
                    Assert.Greater(step, 1f, "two adjacent stations produced the same reading at azimuth " + azimuth);
                }
                previous = b.ClockDegrees;
            }
            Assert.Greater(shown, 50, "the horizontal half-FOV is 44.6 deg, so most of the circle must be off frame");
        }

        [Test]
        public void TheMarkerHasHysteresisSoItCannotStrobeOnTheFrameEdge()
        {
            MarkerBearing justOutside = BossMarkerMath.Solve(new Vector3(0.95f, 0f, 1f), 43.5f, Fov, Aspect);
            Assert.Greater(Mathf.Abs(justOutside.Ndc.x), BossMarkerMath.HideNdc);
            Assert.Less(Mathf.Abs(justOutside.Ndc.x), BossMarkerMath.ShowNdc);
            Assert.IsFalse(BossMarkerMath.ShouldShow(in justOutside, false), "it does not appear until ShowNdc");
            Assert.IsTrue(BossMarkerMath.ShouldShow(in justOutside, true), "and once up it does not drop until HideNdc");
        }

        [Test]
        public void ProximityScaleIsMonotonicAndClamped()
        {
            Assert.AreEqual(1f, BossMarkerMath.ProximityScale(0.5f), 1e-4f);
            Assert.AreEqual(1f, BossMarkerMath.ProximityScale(BossMarkerMath.NearMetres), 1e-4f);
            Assert.AreEqual(BossMarkerMath.FarScale, BossMarkerMath.ProximityScale(BossMarkerMath.FarMetres), 1e-4f);
            Assert.AreEqual(BossMarkerMath.FarScale, BossMarkerMath.ProximityScale(40f), 1e-4f);
            float previous = 2f;
            for (float d = 1f; d <= 20f; d += 0.5f)
            {
                float s = BossMarkerMath.ProximityScale(d);
                Assert.LessOrEqual(s, previous + 1e-5f, "size must never grow as the target gets further away");
                previous = s;
            }
        }

        [Test]
        public void TheReticleIsSizedByTheLensNotByAConstant()
        {
            // The defect this replaced: a 120x120 image that never moved and never resized. Two ranges, two sizes.
            float near = BossMarkerMath.ReticleHalfSize(2.4f, 4f, Fov, 540f, 26f, 190f);
            float far = BossMarkerMath.ReticleHalfSize(2.4f, 14f, Fov, 540f, 26f, 190f);
            Assert.Greater(near, far * 2f, "a target 3.5x closer must frame far larger than one at range");
            Assert.AreEqual(190f, BossMarkerMath.ReticleHalfSize(2.4f, 0.5f, Fov, 540f, 26f, 190f), 1e-3f, "clamped at the top");
            Assert.AreEqual(26f, BossMarkerMath.ReticleHalfSize(2.4f, 400f, Fov, 540f, 26f, 190f), 1e-3f, "and at the bottom, so it stays legible");
        }

        // ---------------------------------------------------------------- the track, and the layout question E1 left open

        [Test]
        public void TheMarkerTrackIsNeverDrawnThroughTheHud()
        {
            string touched;
            Assert.IsTrue(HudPrefabGenerator.MarkerTrackIsClear(out touched),
                "the bearing marker's track crosses " + touched);
        }

        [Test]
        public void TheBottomClusterIsOutOfTheColumnThePlayerRendersIn()
        {
            // THE DECISION. E1 measured that a hard-locked player's feet sit ~60 rows into the 144-row bottom HUD
            // reservation and wrote that the cluster "is in the corners, so they are probably not actually occluded".
            // It was not in the corners: the Toll ring was anchored at (0.5, 0) and occupied x 912..1008, which is
            // inside the player's own ~272 px silhouette. This asserts the fix rather than the old belief.
            float clusterRight = HudPrefabGenerator.BottomClusterContentRight();
            float columnLeft = HudPrefabGenerator.ReferenceWidth * 0.5f - HudPrefabGenerator.PlayerColumnHalfWidth;
            Assert.Less(clusterRight, columnLeft - HudPrefabGenerator.MinColumnClearance,
                "the bottom cluster reaches x " + clusterRight + "; the player's column starts at x " + columnLeft);
            // And the old anchor really was inside the column, so the move was not cosmetic.
            float oldRingLeft = HudPrefabGenerator.ReferenceWidth * 0.5f - HudPrefabGenerator.TollRingDiameter * 0.5f;
            float oldRingRight = HudPrefabGenerator.ReferenceWidth * 0.5f + HudPrefabGenerator.TollRingDiameter * 0.5f;
            Assert.Greater(oldRingRight, columnLeft, "the centred ring overlapped the player's column - that is what was fixed");
            Assert.Less(oldRingLeft, HudPrefabGenerator.ReferenceWidth * 0.5f + HudPrefabGenerator.PlayerColumnHalfWidth);
        }

        [Test]
        public void TheBuiltPrefabCarriesTheTwoMarksAndNotTheOldStaticOne()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabGenerator.PrefabPath);
            Assert.IsNotNull(prefab, HudPrefabGenerator.PrefabPath + " is missing; run regenerate_unity_content.ps1");
            Assert.IsNotNull(prefab.GetComponent<BossMarkerView>(), "the HUD prefab has no BossMarkerView");
            Assert.IsNotNull(Find(prefab.transform, "LockReticle"), "the projected lock reticle is missing");
            Assert.IsNotNull(Find(prefab.transform, "BossBearing"), "the off-screen bearing marker is missing");
            Assert.IsNotNull(Find(prefab.transform, "BearingPlate"), "the dark backing plate is missing; brass alone does not read over lit stone");
            Assert.IsNull(Find(prefab.transform, "LockMarker"),
                "the old static lock marker is still in the prefab; it was a 120x120 badge at screen centre that nothing moved");
            // The cluster really is left-anchored in what was BUILT, not only in the constants.
            RectTransform bottom = Find(prefab.transform, "Bottom");
            Assert.IsNotNull(bottom, "the bottom cluster is missing");
            Assert.AreEqual(0f, bottom.anchorMin.x, 1e-4f, "the bottom cluster is still anchored to the screen centre");
        }

        // ---------------------------------------------------------------- the commit window

        [Test]
        public void TheCommitWindowOpensOnTheTellAndClosesOnTheSwing()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Boss, "Morrowfang");
            Assert.IsFalse(model.CommittedAt(0L));
            bus.Publish(new TelegraphStarted(500L, Boss, 11, 498L, "morrowfang.bell_jaw_snap", Vector3.zero,
                AccessibilityTag.Undeflectable, CueSeverity.High));
            bus.Flush();
            Assert.IsTrue(model.CommittedAt(500L), "the tell has started and the player cannot see it");
            Assert.AreEqual("morrowfang.bell_jaw_snap", model.CommitCueId);
            Assert.AreEqual(CueSeverity.High, model.CommitSeverity);
            bus.Publish(new HitboxDeactivated(560L, Boss, new AttackInstanceId(4ul)));
            bus.Flush();
            Assert.IsFalse(model.CommittedAt(560L), "the swing is over; the marker must stop claiming danger");
            model.Dispose();
        }

        [Test]
        public void TheCommitWindowCannotLatchOn()
        {
            // Three independent releases, because a marker stuck on "incoming" teaches the player to ignore it, which
            // is strictly worse than having no marker at all.
            AssertReleasedBy(bus => { bus.Publish(new BossStateChanged(540L, Boss, BossState.Telegraph, BossState.Recover, StaggerKind.Impact)); }, 540L, "leaving Telegraph/Attack");
            AssertReleasedBy(bus => { bus.Publish(new BreakOccurred(540L, Boss, 2.4f, new AttackInstanceId(7ul))); }, 540L, "a Break");
            AssertReleasedBy(bus => { bus.Publish(new Died(540L, Boss, Player, 0)); }, 540L, "the boss dying");

            // And a dropped closing event cannot leave it on forever.
            EventBus timeout = new EventBus();
            HudModel model = new HudModel(timeout, Player, Boss, "Morrowfang");
            timeout.Publish(new TelegraphStarted(500L, Boss, 11, 498L, "cue", Vector3.zero, AccessibilityTag.None, CueSeverity.Low));
            timeout.Flush();
            Assert.IsTrue(model.CommittedAt(500L + HudModel.CommitTimeoutTicks - 1));
            Assert.IsFalse(model.CommittedAt(500L + HudModel.CommitTimeoutTicks), "no boss tell is 5 seconds long");
            model.Dispose();
        }

        private static void AssertReleasedBy(System.Action<EventBus> release, long tick, string what)
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Boss, "Morrowfang");
            bus.Publish(new TelegraphStarted(500L, Boss, 11, 498L, "cue", Vector3.zero, AccessibilityTag.None, CueSeverity.Low));
            bus.Flush();
            Assert.IsTrue(model.CommittedAt(500L), "precondition: the window is open");
            release(bus);
            bus.Flush();
            Assert.IsFalse(model.CommittedAt(tick), "the commit window must be released by " + what);
            model.Dispose();
        }

        /// <summary>The rule this lane replaced, kept only so the comparison above is a measurement and not a memory.</summary>
        private static float OldProjectedClockDegrees(Vector3 cameraLocal)
        {
            float tanV = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Aspect;
            Vector2 limit = new Vector2(cameraLocal.x / tanH, cameraLocal.y / tanV).normalized;
            float d = Mathf.Atan2(limit.x, limit.y) * Mathf.Rad2Deg;
            return d < 0f ? d + 360f : d;
        }

        private static RectTransform Find(Transform root, string name)
        {
            if (root.name == name) return root as RectTransform;
            for (int i = 0; i < root.childCount; i++)
            {
                RectTransform hit = Find(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
