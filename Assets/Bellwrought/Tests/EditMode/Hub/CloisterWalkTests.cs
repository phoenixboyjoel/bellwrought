// Bellwrought.Tests.EditMode.Hub — §14.2's "the player should reach any active station within 12 seconds", MEASURED.
// Not estimated: this steps the real PlayerCore/PlayerMotor from Bellwrought.Player at 60 Hz, built by CombatHarness
// from the real Data/Weapons/attacks.json (base move speed, per-weapon multiplier, acceleration and deceleration all
// come from the shipped data), walks it from the cloister entrance to every station along CloisterLayout.WalkPath, and
// counts ticks until the station's prompt would be live. The slowest kit (Grave Maul, x0.96) is the number that counts.
// The measured table is written to Logs/offline/c1/hub_walk_times.md so the report quotes a file, not a claim.
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bellwrought.Hub;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class CloisterWalkTests
    {
        private const int MaxTicksPerLeg = 1800;      // 30 s: far past the budget, so a failure is a failure, not a timeout
        private const float WaypointArriveMetres = 0.45f;

        private static readonly WeaponId[] Kits = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };

        private struct Leg
        {
            public string Station;
            public string Kit;
            public float Metres;
            public float Seconds;
        }

        /// <summary>Walks the motor from its current position to a point, returning the ticks used (-1 if it never arrives).</summary>
        private static int Walk(CombatHarness h, Vector3 target, float arriveRadius)
        {
            Vector3[] buffer = new Vector3[12];
            int count = CloisterLayout.WalkPath(h.Motor.Position, target, buffer);
            int ticks = 0;
            for (int w = 1; w < count; w++)
            {
                bool last = w == count - 1;
                float radius = last ? arriveRadius : WaypointArriveMetres;
                while (true)
                {
                    Vector3 p = h.Motor.Position;
                    Vector3 delta = buffer[w] - p;
                    delta.y = 0f;
                    if (delta.magnitude <= radius) break;
                    if (ticks >= MaxTicksPerLeg) return -1;
                    h.Input.MoveWorld = delta.normalized;
                    h.Step();
                    ticks++;
                }
            }
            h.Input.MoveWorld = Vector3.zero;
            return ticks;
        }

        [Test]
        public void EveryStationIsReachableFromTheEntranceWithinTwelveSeconds()
        {
            StationPlacement[] all = CloisterLayout.BuildAll();
            List<Leg> legs = new List<Leg>();
            float worst = 0f;
            string worstLabel = "";

            for (int k = 0; k < Kits.Length; k++)
            {
                using (CombatHarness h = new CombatHarness(Kits[k]))
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        h.Motor.Teleport(CloisterLayout.Spawn, CloisterLayout.SpawnYaw);
                        int ticks = Walk(h, all[i].Reach, all[i].Radius);
                        Assert.GreaterOrEqual(ticks, 0, Kits[k] + " never reached " + all[i].Label + " in " + MaxTicksPerLeg + " ticks");
                        float seconds = ticks / 60f;
                        legs.Add(new Leg
                        {
                            Station = all[i].Label + " (" + all[i].Kind + ")",
                            Kit = Kits[k].ToString(),
                            Metres = CloisterLayout.ApproachDistance(CloisterLayout.Spawn, all[i]),
                            Seconds = seconds,
                        });
                        if (seconds > worst) { worst = seconds; worstLabel = Kits[k] + " -> " + all[i].Label; }
                        Assert.LessOrEqual(seconds, CloisterLayout.ReachBudgetSeconds,
                            "§14.2: " + Kits[k] + " took " + seconds.ToString("0.00") + " s to reach " + all[i].Label);
                    }
                }
            }

            Write(legs, worst, worstLabel);
            Assert.Less(worst, CloisterLayout.ReachBudgetSeconds, "worst measured approach " + worst.ToString("0.00") + " s (" + worstLabel + ")");
        }

        [Test]
        public void TheWorstStationToStationWalkIsWithinTwelveSeconds()
        {
            // §14.2 does not say "from the entrance"; a player already at a station must still reach any other in 12 s.
            StationPlacement[] all = CloisterLayout.BuildAll();
            float worst = 0f;
            string worstLabel = "";
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul)) // the slowest kit (x0.96)
            {
                for (int i = 0; i < all.Length; i++)
                    for (int j = 0; j < all.Length; j++)
                    {
                        if (i == j) continue;
                        // Only the antipodal pairs can be worst; walking every ordered pair would be 240 legs.
                        if (CloisterLayout.WalkDistance(all[i].Reach, all[j].Reach) < 14f) continue;
                        h.Motor.Teleport(all[i].Reach, 0f);
                        int ticks = Walk(h, all[j].Reach, all[j].Radius);
                        Assert.GreaterOrEqual(ticks, 0, "never walked " + all[i].Label + " -> " + all[j].Label);
                        float seconds = ticks / 60f;
                        if (seconds > worst) { worst = seconds; worstLabel = all[i].Label + " -> " + all[j].Label; }
                    }
            }
            Assert.Greater(worst, 0f, "the cloister is large enough that at least one pair is more than 14 m apart");
            Assert.LessOrEqual(worst, CloisterLayout.ReachBudgetSeconds,
                "worst station-to-station walk " + worst.ToString("0.00") + " s (" + worstLabel + ")");
            Debug.Log("[HubWalk] worst station-to-station (Grave Maul): " + worst.ToString("0.00") + " s, " + worstLabel);
        }

        [Test]
        public void TheReturnPlinthIsTwoStepsFromTheEntrance()
        {
            // Death -> hub -> straight back in. The walking leg of the retry loop must be a rounding error in the 5 s budget.
            StationPlacement plinth = CloisterLayout.First(StationKind.ReturnPlinth);
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                h.Motor.Teleport(CloisterLayout.Spawn, CloisterLayout.SpawnYaw);
                int ticks = Walk(h, plinth.Reach, plinth.Radius);
                Assert.GreaterOrEqual(ticks, 0);
                float seconds = ticks / 60f;
                Assert.LessOrEqual(seconds, 1.0f, "the walk from the entrance to the Return plinth is " + seconds.ToString("0.00") + " s");
                Debug.Log("[HubWalk] entrance -> Return plinth (Grave Maul): " + seconds.ToString("0.00") + " s");
            }
        }

        private static void Write(List<Leg> legs, float worst, string worstLabel)
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            if (root == null) return;
            string dir = Path.Combine(root, Path.Combine("Logs", Path.Combine("offline", "c1")));
            Directory.CreateDirectory(dir);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Hub station reach times (measured, not estimated)");
            sb.AppendLine();
            sb.AppendLine("Source: `Tests/EditMode/Hub/CloisterWalkTests.EveryStationIsReachableFromTheEntranceWithinTwelveSeconds`.");
            sb.AppendLine("Real `Bellwrought.Player.PlayerCore`/`PlayerMotor` stepped at 60 Hz from `Data/Weapons/attacks.json`,");
            sb.AppendLine("walked from `CloisterLayout.Spawn` along `CloisterLayout.WalkPath` until the station's prompt is live.");
            sb.AppendLine("Budget: " + CloisterLayout.ReachBudgetSeconds.ToString("0") + " s (MASTER_PROMPT section 14.2).");
            sb.AppendLine();
            sb.AppendLine("| Station | Kit | Walk (m) | Seconds |");
            sb.AppendLine("|---|---|---:|---:|");
            for (int i = 0; i < legs.Count; i++)
                sb.AppendLine("| " + legs[i].Station + " | " + legs[i].Kit + " | " + legs[i].Metres.ToString("0.00") + " | " + legs[i].Seconds.ToString("0.00") + " |");
            sb.AppendLine();
            sb.AppendLine("Worst: **" + worst.ToString("0.00") + " s** (" + worstLabel + ").");
            File.WriteAllText(Path.Combine(dir, "hub_walk_times.md"), sb.ToString());
        }
    }
}
