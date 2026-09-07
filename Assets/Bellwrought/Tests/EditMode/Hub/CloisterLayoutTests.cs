// Bellwrought.Tests.EditMode.Hub — the shape of the cloister as arithmetic: §14.2's "approximately 28 meters across",
// all eight required stations present exactly once (the six doors are one station kind), every station standing on the
// floor and clear of the walking lines, no two prompts overlapping, and the walk model routing around the Bell.
using System.Collections.Generic;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class CloisterLayoutTests
    {
        [Test]
        public void TheCloisterIs28MetresAcross()
        {
            Assert.AreEqual(28f, CloisterLayout.Diameter, 0.001f, "§14.2: a circular cloister approximately 28 meters across");
            Assert.AreEqual(14f, CloisterLayout.Radius, 0.001f);
        }

        [Test]
        public void AllEightRequiredStationsArePlaced()
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            HashSet<StationKind> kinds = new HashSet<StationKind>();
            for (int i = 0; i < all.Length; i++) kinds.Add(all[i].Kind);
            foreach (StationKind kind in System.Enum.GetValues(typeof(StationKind)))
                Assert.IsTrue(kinds.Contains(kind), "§14.2 requires a " + kind + " in the cloister");
            Assert.AreEqual(8, kinds.Count, "the spec lists exactly eight stations");
        }

        [Test]
        public void SixWardenDoorsOneForEachWarden()
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            HashSet<WardenId> seen = new HashSet<WardenId>();
            for (int i = 0; i < all.Length; i++)
                if (all[i].Kind == StationKind.WardenDoor) Assert.IsTrue(seen.Add(all[i].Warden), "one door per warden");
            Assert.AreEqual(WardenTable.Count, seen.Count, "§14.2 station 4: six distinct portals arranged around the cloister");
        }

        [Test]
        public void EveryPropAndReachPointIsInsideTheCloister()
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++)
            {
                float prop = new Vector2(all[i].Prop.x, all[i].Prop.z).magnitude;
                float reach = new Vector2(all[i].Reach.x, all[i].Reach.z).magnitude;
                Assert.LessOrEqual(prop, CloisterLayout.Radius, all[i].Kind + " prop is outside the 28 m floor");
                Assert.LessOrEqual(reach, CloisterLayout.ColonnadeRadius - 0.4f, all[i].Kind + " reach point is inside the colonnade");
                Assert.AreEqual(CloisterLayout.FloorY, all[i].Prop.y, 1e-4f, "the cloister floor is flat");
            }
            float spawn = new Vector2(CloisterLayout.Spawn.x, CloisterLayout.Spawn.z).magnitude;
            Assert.Less(spawn, CloisterLayout.ColonnadeRadius, "the entrance is inside the cloister");
            Assert.Greater(spawn, CloisterLayout.BellObstacleRadius, "the entrance is not inside the Bell plinth");
        }

        [Test]
        public void NoReachPointStandsInsideTheBellPlinth()
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++)
            {
                float r = new Vector2(all[i].Reach.x, all[i].Reach.z).magnitude;
                Assert.Greater(r, CloisterLayout.BellObstacleRadius, all[i].Kind + " reach point is inside the Bell plinth");
            }
        }

        [Test]
        public void PromptsOfDifferentStationsNeverOverlap()
        {
            // Two stations of DIFFERENT kinds whose prompt circles intersect would leave the player unable to tell which
            // one a press would hit. Props of the same kind (three Reliquaries; the effigy and its rehearsal arch) may
            // share a neighbourhood on purpose - nearest-wins selects between them - but must stay separately selectable.
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                {
                    float d = Vector3.Distance(all[i].Reach, all[j].Reach);
                    if (all[i].Kind == all[j].Kind)
                        Assert.Greater(d, 1.4f, all[i].Label + " and " + all[j].Label + " are the same kind but only "
                            + d.ToString("0.00") + " m apart; nearest-wins would not be selectable");
                    else
                        Assert.Greater(d, all[i].Radius + all[j].Radius,
                            all[i].Kind + " (" + all[i].Label + ") and " + all[j].Kind + " (" + all[j].Label
                            + ") prompts overlap (" + d.ToString("0.00") + " m apart, radii sum "
                            + (all[i].Radius + all[j].Radius).ToString("0.00") + ")");
                }
        }

        [Test]
        public void TheReturnPlinthIsBesideTheEntrance()
        {
            // §14.3: "Do not force a long walk or repeated cutscene between attempts."
            StationPlacement plinth = CloisterLayout.First(StationKind.ReturnPlinth);
            float walk = CloisterLayout.ApproachDistance(CloisterLayout.Spawn, plinth);
            Assert.LessOrEqual(walk, 3.0f, "the Return plinth must be within a few steps of where the player appears (measured " + walk.ToString("0.00") + " m)");
        }

        [Test]
        public void ThreeReliquaryPlinthsAreDistinctAndInsideTheStationRing()
        {
            Vector3 a = CloisterLayout.ReliquaryPlinth(0);
            Vector3 b = CloisterLayout.ReliquaryPlinth(1);
            Vector3 c = CloisterLayout.ReliquaryPlinth(2);
            Assert.Greater(Vector3.Distance(a, b), 1.4f, "the reliquaries are separate plinths, not one");
            Assert.Greater(Vector3.Distance(b, c), 1.4f);
            foreach (Vector3 p in new[] { a, b, c })
                Assert.AreEqual(CloisterLayout.InnerStationRadius, new Vector2(p.x, p.z).magnitude, 0.01f, "all three stand on the station ring");
        }

        // ---------------------------------------------------------------- walk model

        [Test]
        public void WalkDistanceIsStraightWhenTheBellIsNotInTheWay()
        {
            Vector3 a = new Vector3(6f, 0f, 6f);
            Vector3 b = new Vector3(9f, 0f, 5f);
            Assert.AreEqual(Vector3.Distance(a, b), CloisterLayout.WalkDistance(a, b), 1e-3f);
        }

        [Test]
        public void WalkDistanceRoutesAroundTheBell()
        {
            // Diametrically opposed points: the straight line runs through the plinth, so the walk must be longer.
            Vector3 a = new Vector3(0f, 0f, -8f);
            Vector3 b = new Vector3(0f, 0f, 8f);
            float straight = Vector3.Distance(a, b);
            float walk = CloisterLayout.WalkDistance(a, b);
            Assert.Greater(walk, straight, "the walk goes around the Bell, not through it");
            // Closed form: two tangents plus the arc between them.
            float r = CloisterLayout.BellObstacleRadius;
            float t = Mathf.Sqrt(64f - r * r);
            float expected = 2f * t + r * (Mathf.PI - 2f * Mathf.Acos(r / 8f));
            Assert.AreEqual(expected, walk, 1e-3f);
        }

        [Test]
        public void WalkPathWaypointsNeverEnterTheBellAndEndAtTheTarget()
        {
            Vector3[] buffer = new Vector3[12];
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++)
            {
                int n = CloisterLayout.WalkPath(CloisterLayout.Spawn, all[i].Reach, buffer);
                Assert.GreaterOrEqual(n, 2);
                Assert.AreEqual(all[i].Reach, buffer[n - 1], "the path ends at the station");
                float traced = 0f;
                for (int k = 1; k < n; k++)
                {
                    traced += Vector3.Distance(buffer[k - 1], buffer[k]);
                    float radius = new Vector2(buffer[k].x, buffer[k].z).magnitude;
                    Assert.GreaterOrEqual(radius, CloisterLayout.BellObstacleRadius - 1e-3f,
                        "waypoint " + k + " toward " + all[i].Kind + " is inside the Bell plinth");
                }
                // The chorded arc is a hair shorter than the true geodesic; a 5-sample arc stays within a centimetre.
                Assert.AreEqual(CloisterLayout.WalkDistance(CloisterLayout.Spawn, all[i].Reach), traced, 0.02f,
                    "the waypoint path length matches the geodesic for " + all[i].Kind);
            }
        }
    }
}
