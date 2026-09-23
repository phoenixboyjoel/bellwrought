// Bellwrought.Tests.EditMode.Presentation — the toll, on the floor (Wave J, lane J2).
//
// EVERY TEST HERE IS WRITTEN TO BE ABLE TO FAIL. The defect this lane exists for was a cue that was authored,
// validated, exported and drawn by nothing, and it survived five waves because every check around it asked whether
// the DATA was present. So the assertions below are about geometry that exists: triangle counts, vertex radii, and a
// mark count that is zero when nothing is attacking.
//
// Four of them are the ones that matter:
//   * `NothingIsOnTheFloorUntilSomethingAttacks` — the negative. A surface nobody told to draw draws nothing.
//   * `TheTellReachesGeometryAndSoDoesTheRing` — the regression. Publish the two events the boss really publishes and
//     assert that triangles appear. This is the test that would have been red at Wave H.
//   * `RingTwoGetsItsRingWithoutASecondTelegraph` — the brief's open question, answered as a measurement.
//   * `TheRowsStillMatchTheShippedCatalog` — the drift guard. Presentation carries copies of the boss's numbers
//     because it may not reference the boss; this re-derives every one of them from
//     `Data/Bosses/Morrowfang/morrowfang-attacks.json` and fails when the two part company.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("J2")]
    public sealed class FloorCueTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Boss = new CombatantId(3);
        /// <summary>`MorrowfangAttackTable.RingCollisionThicknessMetres` — the band that actually hurts.</summary>
        private const float RingCollisionThicknessMetres = 0.35f;
        /// <summary>`MorrowfangIds.BellJawSnap` — a step read off the BODY, which must never get a floor mark.</summary>
        private const string BellJawSnap = "morrowfang.p1.bell_jaw_snap";
        /// <summary>`MorrowfangIds.ChainPounce` — undeflectable, and still not a floor-ring attack.</summary>
        private const string ChainPounce = "morrowfang.p1.chain_pounce";
        private const string ShoulderRush = "morrowfang.p1.shoulder_rush";
        /// <summary>`BranchDefinition.BrokenRingFloorCue`.</summary>
        private const string BrokenRingFloorCue = "floorcue.broken_ring";

        private static FloorCueTable NewTable()
        {
            FloorCueTable t = new FloorCueTable();
            t.SetRows(FloorCueTable.MorrowfangDefaults());
            return t;
        }

        private static FloorCueRow Row(string id)
        {
            FloorCueRow row;
            Assert.IsTrue(NewTable().TryGet(Bellwrought.AttackIdHash.Of(id), out row), "no floor cue row for '" + id + "'");
            return row;
        }

        // ================================================================ the arithmetic

        [Test]
        public void TheRingIsDrawnWhereTheRingIs()
        {
            // A4 §5.1: 9 m/s from the strike radius out to 8.5 m. The drawn radius IS that function, so the edge the
            // player dodges is the edge that can touch them, not a guess in front of it or a memory behind it.
            FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
            Assert.AreEqual(1.35f, FloorCueGeometry.RingRadiusAt(in r, 0f), 1e-4f, "the ring leaves where the collar strike ends");
            Assert.AreEqual(1.35f + 9f * 0.25f, FloorCueGeometry.RingRadiusAt(in r, 0.25f), 1e-4f);
            Assert.AreEqual(8.5f, FloorCueGeometry.RingRadiusAt(in r, 0.7944f), 0.01f, "it reaches its authored maximum at the authored moment");
            Assert.AreEqual(8.5f, FloorCueGeometry.RingRadiusAt(in r, 5f), 1e-4f, "and never passes it");
            Assert.AreEqual(0.7944f, r.HazardSeconds, 0.005f, "(8.5 - 1.35) / 9");
        }

        [Test]
        public void TheDrawnBandContainsTheBandThatHurts()
        {
            // The one rule that lets a drawn hazard be a FAIR warning rather than a danger zone: the error is always
            // in the player's favour. Art 0.50 against collision 0.35 (ratio 0.70, under SHARED_CONTRACTS §4's 0.80).
            FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
            Assert.GreaterOrEqual(r.artThicknessMetres, RingCollisionThicknessMetres,
                "the drawn band is narrower than the band that hurts — a player dodging the visible edge would still be hit");
            Assert.LessOrEqual(RingCollisionThicknessMetres / r.artThicknessMetres, 0.8f + 1e-4f,
                "collision/art is over SHARED_CONTRACTS §4's 0.80 ceiling");
        }

        [Test]
        public void TheTellGathersInWhileTheHazardExpands()
        {
            // THE DESIGN CLAIM, AS A MEASUREMENT. If the warning and the wall both grew, the player would have to
            // read SPEED to tell them apart. The mark contracts onto the strike; the ring leaves it.
            FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
            float open = FloorCueGeometry.TellRadiusAt(in r, 0f);
            float closed = FloorCueGeometry.TellRadiusAt(in r, r.tellSeconds);
            Assert.Greater(open, closed, "the tell mark does not contract");
            Assert.AreEqual(r.startRadiusMetres * FloorCueGeometry.TellGatherScale, open, 1e-3f);
            Assert.AreEqual(r.startRadiusMetres, closed, 1e-3f, "the mark must settle exactly on the radius the ring leaves at");

            float previousTell = open;
            float previousRing = FloorCueGeometry.RingRadiusAt(in r, 0f);
            for (float t = 0.02f; t <= r.tellSeconds; t += 0.02f)
            {
                float tell = FloorCueGeometry.TellRadiusAt(in r, t);
                Assert.LessOrEqual(tell, previousTell + 1e-4f, "the tell grew at t=" + t);
                previousTell = tell;
            }
            for (float t = 0.02f; t <= r.HazardSeconds; t += 0.02f)
            {
                float ring = FloorCueGeometry.RingRadiusAt(in r, t);
                Assert.GreaterOrEqual(ring, previousRing - 1e-4f, "the hazard shrank at t=" + t);
                previousRing = ring;
            }
        }

        [Test]
        public void TheTellIsBrightestOnTheFrameTheCollarLands()
        {
            // A gathering mark brightens INTO the beat. The shipped pooled cue did the opposite: it faded to alpha 0
            // over 0.6 s, so it was at its dimmest exactly when the attack became real.
            FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
            Assert.AreEqual(FloorCueGeometry.TellStartAlpha, FloorCueGeometry.TellAlphaAt(in r, 0f), 1e-4f);
            Assert.AreEqual(1f, FloorCueGeometry.TellAlphaAt(in r, r.tellSeconds), 1e-4f);
            Assert.Greater(FloorCueGeometry.TellAlphaAt(in r, r.tellSeconds), FloorCueGeometry.TellAlphaAt(in r, 0f));
        }

        [Test]
        public void TheHazardHoldsFullBrightnessForAsLongAsItCanHurt()
        {
            FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
            Assert.AreEqual(1f, FloorCueGeometry.HazardAlphaAt(in r, 0f), 1e-4f);
            Assert.AreEqual(1f, FloorCueGeometry.HazardAlphaAt(in r, r.HazardSeconds - 0.01f), 1e-4f,
                "the ring dimmed while it was still a live volume");
            Assert.AreEqual(0f, FloorCueGeometry.HazardAlphaAt(in r, r.HazardSeconds + FloorCueGeometry.HazardFadeSeconds), 1e-4f);
        }

        [Test]
        public void TheShardLanesRideHigherAndLeaveTheAuthoredGaps()
        {
            // §16.7: "three narrow brass shard lanes ... The lanes have visible gaps and travel at a different
            // height/color language from the floor ring."
            FloorCueRow shards = Row(FloorCueTable.BrokenTollShards);
            FloorCueRow ring = Row(FloorCueTable.BrokenTollRingOne);
            Assert.Greater(shards.heightMetres, ring.heightMetres, "the lanes must not lie in the ring's plane");
            Assert.AreEqual(3, shards.lanes);
            Assert.AreEqual(4, shards.perLane);
            Assert.Greater(shards.spacingMetres, 0f, "no spacing means no gaps to stand in");
            Assert.Greater(shards.speedMetresPerSecond, ring.speedMetresPerSecond, "the lanes must not travel at the ring's speed");

            Assert.AreEqual(-30f, FloorCueGeometry.LaneYawDegrees(in shards, 0, 0f), 1e-3f);
            Assert.AreEqual(0f, FloorCueGeometry.LaneYawDegrees(in shards, 1, 0f), 1e-3f);
            Assert.AreEqual(30f, FloorCueGeometry.LaneYawDegrees(in shards, 2, 0f), 1e-3f);
            Assert.AreEqual(107f, FloorCueGeometry.LaneYawDegrees(in shards, 2, 77f), 1e-3f, "lanes are relative to the hound's facing");

            float radius;
            Assert.IsFalse(FloorCueGeometry.TryShardRadius(in shards, 3, 0f, out radius), "the trailing shard has not left the fracture yet");
            Assert.IsTrue(FloorCueGeometry.TryShardRadius(in shards, 0, 0.1f, out radius));
            Assert.AreEqual(1.4f, radius, 1e-3f);
            float lead, trail;
            FloorCueGeometry.TryShardRadius(in shards, 0, 0.5f, out lead);
            FloorCueGeometry.TryShardRadius(in shards, 1, 0.5f, out trail);
            Assert.AreEqual(shards.spacingMetres, lead - trail, 1e-3f, "consecutive shards must stay one authored gap apart");
            Assert.IsFalse(FloorCueGeometry.TryShardRadius(in shards, 0, 3f, out radius), "a shard past its range is not drawn");
        }

        // ================================================================ the geometry

        [Test]
        public void TheBandIsFlatAndSitsOnTheRadiusItClaims()
        {
            List<Vector3> verts = new List<Vector3>();
            List<Color> colors = new List<Color>();
            List<int> tris = new List<int>();
            Vector3 centre = new Vector3(3f, 0f, -7f);
            const float radius = 6f, thickness = 0.5f, height = 0.18f;

            int triangles = FloorCueGeometry.AppendRingBand(verts, colors, tris, centre, radius, thickness, height, 0f, Color.white, 1f);
            Assert.Greater(triangles, 0, "a 6 m ring produced no triangles");
            Assert.AreEqual(tris.Count, triangles * 3);
            Assert.AreEqual(verts.Count, colors.Count, "every vertex needs its own colour or the fade is undefined");

            float inner = float.MaxValue, outer = float.MinValue;
            for (int i = 0; i < verts.Count; i++)
            {
                Assert.AreEqual(centre.y + height, verts[i].y, 1e-4f, "the band is not flat");
                float d = new Vector2(verts[i].x - centre.x, verts[i].z - centre.z).magnitude;
                if (d < inner) inner = d;
                if (d > outer) outer = d;
            }
            Assert.AreEqual(radius - thickness * 0.5f, inner, 1e-3f);
            Assert.AreEqual(radius + thickness * 0.5f, outer, 1e-3f);
            Assert.LessOrEqual(2f * Mathf.PI * radius / FloorCueGeometry.RingSegmentsFor(radius), FloorCueGeometry.MaxChordMetres + 1e-4f,
                "the ring is coarse enough to read as a polygon");
        }

        [Test]
        public void NothingIsAppendedForAnUndrawableBand()
        {
            List<Vector3> verts = new List<Vector3>();
            List<Color> colors = new List<Color>();
            List<int> tris = new List<int>();
            Assert.AreEqual(0, FloorCueGeometry.AppendRingBand(verts, colors, tris, Vector3.zero, 0f, 0.5f, 0.1f, 0f, Color.white, 1f));
            Assert.AreEqual(0, FloorCueGeometry.AppendRingBand(verts, colors, tris, Vector3.zero, 3f, 0f, 0.1f, 0f, Color.white, 1f));
            Assert.AreEqual(0, FloorCueGeometry.AppendRingBand(verts, colors, tris, Vector3.zero, 3f, 0.5f, 0.1f, 0f, Color.white, 0f));
            Assert.AreEqual(0, FloorCueGeometry.AppendShard(verts, colors, tris, Vector3.zero, 0f, -1f, 0.3f, 0.5f, Color.white, 1f));
            Assert.AreEqual(0, verts.Count, "an undrawable band still pushed vertices");
        }

        [Test]
        public void TheTellRingIsBrokenAndTheHazardRingIsNot()
        {
            // The gap is the shared undeflectable language (`floorcue.broken_ring`, SHARED_CONTRACTS §8) and it lives
            // on the TELL. The hazard band is closed, because it is the hitbox and the hitbox is closed — a gap in it
            // would be a lie about where it is safe to stand, and the toll is authored at 180 degrees half-width.
            Assert.Greater(FloorCueGeometry.TellGapFraction, 0f, "the tell mark lost the broken-ring language");

            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            FloorCueGeometry.AppendRingBand(v, c, t, Vector3.zero, 3f, 0.3f, 0.06f, FloorCueGeometry.TellGapFraction, Color.white, 1f);
            float brokenSeam = Vector3.Distance(v[0], v[v.Count - 2]);
            v.Clear(); c.Clear(); t.Clear();
            FloorCueGeometry.AppendRingBand(v, c, t, Vector3.zero, 3f, 0.3f, 0.06f, 0f, Color.white, 1f);
            float closedSeam = Vector3.Distance(v[0], v[v.Count - 2]);

            Assert.Less(closedSeam, 1e-3f, "the hazard ring has a gap in it");
            Assert.Greater(brokenSeam, 0.5f, "the tell ring's gap is too small to read as a break");
        }

        // ================================================================ the surface

        [Test]
        public void NothingIsOnTheFloorUntilSomethingAttacks()
        {
            // THE NEGATIVE. A test that passes when nothing is drawn is worse than no test, so this is the one case
            // where "nothing is drawn" is the correct answer and it is asserted explicitly.
            GameObject go = new GameObject("FloorCueSurface");
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                surface.Rebuild();
                Assert.AreEqual(0, surface.LiveMarkCount);
                Assert.AreEqual(0, surface.RingTriangleCount);
                Assert.AreEqual(0, surface.ShardTriangleCount);
                Assert.IsFalse(surface.HasTell);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheRingIsDrawnForEveryFrameItCanHurtAndNoneAfter()
        {
            GameObject go = new GameObject("FloorCueSurface");
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
                surface.BeginHazard(in r, Vector3.zero, 0f);
                surface.Rebuild();
                Assert.AreEqual(1, surface.LiveMarkCount);
                Assert.Greater(surface.RingTriangleCount, 0, "the ring was begun and nothing was drawn");

                float elapsed = 0f;
                while (elapsed < r.HazardSeconds - 0.02f)
                {
                    surface.Step(0.02f);
                    surface.Rebuild();
                    elapsed += 0.02f;
                    Assert.Greater(surface.RingTriangleCount, 0, "the ring vanished at t=" + elapsed + " while it was still a live volume");
                }

                surface.Step(r.HazardSeconds + FloorCueGeometry.HazardFadeSeconds);
                surface.Rebuild();
                Assert.AreEqual(0, surface.LiveMarkCount, "the ring outlived the volume it draws");
                Assert.AreEqual(0, surface.RingTriangleCount);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheSurfaceNeverExceedsItsMarkBudget()
        {
            GameObject go = new GameObject("FloorCueSurface");
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
                for (int i = 0; i < FloorCueSurface.MaxMarks * 3; i++) surface.BeginHazard(in r, Vector3.zero, 0f);
                surface.Rebuild();
                Assert.LessOrEqual(surface.LiveMarkCount, FloorCueSurface.MaxMarks);
                Assert.Greater(surface.Refusals, 0, "the cap was exceeded without being recorded");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        // ================================================================ the event chain

        private sealed class Facing : IFloorCueFacing
        {
            public float Yaw = 0f;
            public float YawDegrees { get { return Yaw; } }
        }

        /// <summary>The capsule `HitShapeSynthesizer.SynthesizeGroundImpact` really produces: upright, standing on the root.</summary>
        private static Capsule GroundImpactAt(Vector3 root, float radius)
        {
            return new Capsule(root + Vector3.up * (radius * 0.5f), root + Vector3.up * 0.5f, radius);
        }

        [Test]
        public void TheTellReachesGeometryAndSoDoesTheRing()
        {
            // THE REGRESSION. These are the two events `BossStateMachine` and `HitDetection` really publish for a
            // Collar Toll. At Wave H they reached a 1.6 m hairline that faded out before the attack landed, and the
            // ring itself reached nothing at all.
            GameObject go = new GameObject("FloorCueSurface");
            EventBus bus = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                Facing facing = new Facing();
                director = new FloorCueDirector(bus, NewTable(), surface, Boss, facing);
                Vector3 plant = new Vector3(2f, 0f, 5f);

                bus.Publish(new TelegraphStarted(600L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    600L, BrokenRingFloorCue, plant, AccessibilityTag.Undeflectable, CueSeverity.High));
                bus.Flush();
                surface.Rebuild();
                Assert.AreEqual(1, director.TellsStarted);
                Assert.IsTrue(surface.HasTell, "the tell started and nothing marks the floor");
                Assert.Greater(surface.RingTriangleCount, 0, "the tell mark produced no geometry");

                bus.Publish(new HitboxActivated(637L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    new AttackInstanceId(9ul), GroundImpactAt(plant, FloorCueTable.RingStartRadiusMetres)));
                bus.Flush();
                surface.Rebuild();
                Assert.IsFalse(surface.HasTell, "the gathering mark must hand the floor over when the collar lands");
                Assert.AreEqual(1, director.HazardsStarted, "the ring was born and nothing draws it");
                Assert.Greater(surface.RingTriangleCount, 0);
                Assert.AreEqual(plant.x, director.LastHazardOrigin.x, 1e-3f, "the ring is not centred on the strike point");
                Assert.AreEqual(plant.z, director.LastHazardOrigin.z, 1e-3f);
                Assert.AreEqual(plant.y, director.LastHazardOrigin.y, 1e-3f, "the ring is not on the floor");
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void RingTwoGetsItsRingWithoutASecondTelegraph()
        {
            // THE BRIEF'S OPEN QUESTION. Ring two's own tell is 60 ms, far inside recognition-then-choice
            // (RESEARCH_boss_grammar R16: 400-600 ms on first sight), and `TelegraphStarted` fires ONCE per branch so
            // it can never reach a mid-branch step at all. The answer is that ring two does not need a longer tell:
            // it needs its ring drawn, and `HitboxActivated` fires per STEP, so it gets one for free.
            GameObject go = new GameObject("FloorCueSurface");
            EventBus bus = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                director = new FloorCueDirector(bus, NewTable(), surface, Boss, new Facing());
                Vector3 plant = new Vector3(-1f, 0f, 2f);

                bus.Publish(new TelegraphStarted(600L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    600L, BrokenRingFloorCue, plant, AccessibilityTag.Undeflectable, CueSeverity.High));
                bus.Publish(new HitboxActivated(637L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    new AttackInstanceId(9ul), GroundImpactAt(plant, FloorCueTable.RingStartRadiusMetres)));
                bus.Flush();

                // 0.52 s later (CollarTollRingGapSeconds), with no telegraph of any kind in between.
                surface.Step(0.52f);
                bus.Publish(new HitboxActivated(668L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingTwo),
                    new AttackInstanceId(10ul), GroundImpactAt(plant, FloorCueTable.RingStartRadiusMetres)));
                bus.Flush();
                surface.Rebuild();

                Assert.AreEqual(1, director.TellsStarted, "a mid-branch step must not claim a second opening tell");
                Assert.AreEqual(2, director.HazardsStarted, "ring two has no ring");
                Assert.AreEqual(2, surface.LiveMarkCount, "both rings must be on the floor at once");

                // And they are separable: at this instant ring one is 4.7 m further out than ring two.
                FloorCueRow r = Row(FloorCueTable.CollarTollRingOne);
                float lead = FloorCueGeometry.RingRadiusAt(in r, 0.52f);
                float second = FloorCueGeometry.RingRadiusAt(in r, 0f);
                Assert.Greater(lead - second, 4f, "the two rings are too close together to read as two beats");
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AStepWithNoFloorRowPutsNothingOnTheFloor()
        {
            // THE OTHER NEGATIVE, and the one that keeps this from becoming a danger-zone system: a rake, a bite, a
            // pounce and a rush are read off the BODY. Undeflectable is not a licence to paint the floor.
            GameObject go = new GameObject("FloorCueSurface");
            EventBus bus = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                director = new FloorCueDirector(bus, NewTable(), surface, Boss, new Facing());
                foreach (string id in new[] { BellJawSnap, ChainPounce, ShoulderRush })
                {
                    int hash = Bellwrought.AttackIdHash.Of(id);
                    Assert.IsFalse(director.Handles(hash), id + " claims a floor cue it must not have");
                    bus.Publish(new TelegraphStarted(600L, Boss, hash, 600L, BrokenRingFloorCue, Vector3.zero,
                        AccessibilityTag.Undeflectable, CueSeverity.High));
                    bus.Publish(new HitboxActivated(650L, Boss, hash, new AttackInstanceId(3ul), GroundImpactAt(Vector3.zero, 1f)));
                }
                bus.Flush();
                surface.Rebuild();
                Assert.AreEqual(0, director.TellsStarted);
                Assert.AreEqual(0, director.HazardsStarted);
                Assert.AreEqual(0, surface.RingTriangleCount);
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThePlayersOwnSwingsNeverMarkTheFloor()
        {
            GameObject go = new GameObject("FloorCueSurface");
            EventBus bus = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                director = new FloorCueDirector(bus, NewTable(), surface, Boss, new Facing());
                bus.Publish(new HitboxActivated(700L, Player, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    new AttackInstanceId(5ul), GroundImpactAt(Vector3.zero, 1.35f)));
                bus.Flush();
                surface.Rebuild();
                Assert.AreEqual(0, director.HazardsStarted, "a non-boss combatant threw a boss ring");
                Assert.AreEqual(0, surface.RingTriangleCount);
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheTellMarkCannotLatchOn()
        {
            // The rule `HudModel` already keeps for the commit marker: a cue stuck on "incoming" teaches the player to
            // ignore it, which is strictly worse than no cue. Three independent releases, plus a timeout.
            AssertTellReleasedBy(bus => bus.Publish(new BossStateChanged(640L, Boss, BossState.Telegraph, BossState.Recover, StaggerKind.Break)), "leaving Telegraph/Attack");
            AssertTellReleasedBy(bus => bus.Publish(new BreakOccurred(640L, Boss, 2.4f, new AttackInstanceId(7ul))), "a Break");
            AssertTellReleasedBy(bus => bus.Publish(new Died(640L, Boss, Player, 0)), "the boss dying");

            GameObject go = new GameObject("FloorCueSurface");
            EventBus timeout = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                director = new FloorCueDirector(timeout, NewTable(), surface, Boss, new Facing());
                timeout.Publish(new TelegraphStarted(600L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    600L, BrokenRingFloorCue, Vector3.zero, AccessibilityTag.Undeflectable, CueSeverity.High));
                timeout.Flush();
                Assert.IsTrue(surface.HasTell);
                surface.Step(FloorCueTable.TollTellSeconds + FloorCueSurface.TellHoldSeconds + 0.01f);
                surface.Rebuild();
                Assert.IsFalse(surface.HasTell, "a strike that never arrived left the mark on the stone forever");
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void AssertTellReleasedBy(Action<EventBus> release, string what)
        {
            GameObject go = new GameObject("FloorCueSurface");
            EventBus bus = new EventBus();
            FloorCueDirector director = null;
            try
            {
                FloorCueSurface surface = go.AddComponent<FloorCueSurface>();
                director = new FloorCueDirector(bus, NewTable(), surface, Boss, new Facing());
                bus.Publish(new TelegraphStarted(600L, Boss, Bellwrought.AttackIdHash.Of(FloorCueTable.CollarTollRingOne),
                    600L, BrokenRingFloorCue, Vector3.zero, AccessibilityTag.Undeflectable, CueSeverity.High));
                bus.Flush();
                Assert.IsTrue(surface.HasTell, "precondition: the mark is on the floor");
                release(bus);
                bus.Flush();
                Assert.IsFalse(surface.HasTell, "the tell mark must be released by " + what);
            }
            finally
            {
                if (director != null) director.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ================================================================ the drift guard

#pragma warning disable 649   // filled by JsonUtility through reflection
        [Serializable] private sealed class CatalogFile { public CatalogRow[] attacks; }
        [Serializable] private sealed class CatalogRow { public string id; public float windUpEnd; public string accessibilityCue; public CatalogCue[] vfx; }
        [Serializable] private sealed class CatalogCue { public float time; public string cue; }
#pragma warning restore 649

        private const string CatalogRelativePath = "Bellwrought/Data/Bosses/Morrowfang/morrowfang-attacks.json";

        private static CatalogFile LoadCatalog()
        {
            string path = Path.Combine(Application.dataPath, CatalogRelativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(path), path + " is missing; run regenerate_unity_content.ps1");
            CatalogFile file = JsonUtility.FromJson<CatalogFile>(File.ReadAllText(path));
            Assert.IsNotNull(file, "morrowfang-attacks.json did not parse");
            Assert.IsNotNull(file.attacks, "morrowfang-attacks.json has no attacks");
            return file;
        }

        [Test]
        public void TheRowsStillMatchTheShippedCatalog()
        {
            // Presentation may not reference Bellwrought.Bosses (SHARED_CONTRACTS §9), so FloorCueTable carries COPIES
            // of the boss's authored numbers. This is the thing that makes the copies safe: every id and every tell
            // length is re-derived from the shipped export, and a rename or a retune on the boss side lands here as a
            // red test instead of as a ring that quietly stops appearing.
            CatalogFile catalog = LoadCatalog();
            FloorCueTable table = NewTable();
            Assert.AreEqual(5, table.Count, "the toll has five steps that put something on the floor");

            for (int i = 0; i < table.Count; i++)
            {
                FloorCueRow row = table.Get(i);
                CatalogRow shipped = null;
                for (int k = 0; k < catalog.attacks.Length; k++) if (catalog.attacks[k].id == row.attackId) { shipped = catalog.attacks[k]; break; }
                Assert.IsNotNull(shipped, "morrowfang-attacks.json has no row '" + row.attackId + "'; the floor cue keys on an id the boss no longer publishes");
                Assert.AreEqual(shipped.windUpEnd, row.tellSeconds, 1e-3f,
                    row.attackId + ": the authored tell moved to " + shipped.windUpEnd + " s and the floor cue still gathers over " + row.tellSeconds + " s");
                Assert.AreEqual(Bellwrought.AttackIdHash.Of(row.attackId), table.HashAt(i), "the table's hash index is stale");
                Assert.AreNotEqual(FloorCueShape.None, row.shape, row.attackId + " has a row that draws nothing");
            }
        }

        [Test]
        public void EveryTollStepTheBossShipsHasAFloorRow()
        {
            // The reverse guard. A new toll step added to the boss must not arrive invisible — which is precisely how
            // the shard volley and both follow-up rings shipped.
            CatalogFile catalog = LoadCatalog();
            FloorCueTable table = NewTable();
            for (int i = 0; i < catalog.attacks.Length; i++)
            {
                CatalogRow row = catalog.attacks[i];
                if (row.id == null || row.id.IndexOf("toll", StringComparison.Ordinal) < 0) continue;
                Assert.GreaterOrEqual(table.IndexOf(Bellwrought.AttackIdHash.Of(row.id)), 0,
                    "'" + row.id + "' is a toll step in the shipped catalog and nothing draws its floor cue");
            }
        }

        [Test]
        public void TheFloorCueIdIsStillTheOneTheCatalogExports()
        {
            // SHARED_CONTRACTS §8 / A4 §9: undeflectable melee shares `floorcue.broken_ring`. This asserts the cue is
            // still exported on the ring steps — the authored fact the drawn mark is the realisation of.
            CatalogFile catalog = LoadCatalog();
            string[] rings = { FloorCueTable.CollarTollRingOne, FloorCueTable.CollarTollRingTwo, FloorCueTable.BrokenTollRingOne, FloorCueTable.BrokenTollRingTwo };
            foreach (string id in rings)
            {
                CatalogRow shipped = null;
                for (int k = 0; k < catalog.attacks.Length; k++) if (catalog.attacks[k].id == id) { shipped = catalog.attacks[k]; break; }
                Assert.IsNotNull(shipped, id);
                Assert.AreEqual(BrokenRingFloorCue, shipped.accessibilityCue, id + " no longer carries the shared undeflectable cue");
                bool found = false;
                if (shipped.vfx != null) for (int k = 0; k < shipped.vfx.Length; k++) if (shipped.vfx[k].cue == BrokenRingFloorCue) found = true;
                Assert.IsTrue(found, id + " does not export " + BrokenRingFloorCue + " in its vfx list");
            }
        }
    }
}
