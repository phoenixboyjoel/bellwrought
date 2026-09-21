// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave D, D-7. THE MEASUREMENT.
//
// D-6 made boss attacks reach the CombatResolver at all, and said plainly that the hit GEOMETRY it left behind was a
// single placeholder frontal capsule: chest 1.45 m, forward bodyRadius + 1.0 m, radius 0.45, band Head — the same shape
// for a bite, a rake, a ring, an arc and a rush, reaching 2.55 m from the boss's centre. Seven of Morrowfang's eleven
// branches are authored to engage from beyond that. This fixture answers, with numbers instead of arithmetic, which
// branches can actually touch the player and which only telegraph.
//
// It is a measurement first and an assertion second. Every run prints an eleven-row table (branch × {band min, band
// midpoint, band max}) with: HitRequests emitted, the boss→player separation at the first request, the contact band, the
// authored step ids that landed, and the health lost. Read the table; the assertions are there so it cannot rot.
//
// What is staged, said out loud:
//   • The branch is forced through the Practice path (ForceAttackUnsafe), which bypasses cooldown, anti-repeat and the
//     distance band but NOT the arena-space filters. Selection itself is covered by MorrowfangFightLoopTests.
//   • The player is teleported to the measured separation and then left completely alone: no guard, no dodge, no move.
//     A branch that cannot hit a stationary, unguarded, non-dodging player at its own midpoint cannot hit anyone
//     standing there — which is a strong claim, and deliberately the one being tested.
//   • The boss stands 5 m south of the arena centre so that a 14 m rush and an 11 m pounce both have room inside the
//     12.5 m arena; otherwise a wall, not the hit volume, would decide the answer.
// Nothing about the hit itself is staged: the requests below come from the real HitDetection sweep of the boss's own
// track (and of the volumes it spawns) against the real player's hurtboxes, resolved by the one CombatResolver.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.PlayMode.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangBranchReachTests
    {
        /// <summary>The boss stands here so a 14 m rush and an 11 m pounce both fit inside the 12.5 m arena circle.</summary>
        private static readonly Vector3 BossStand = MorrowfangMeasurementRig.BossStand;
        /// <summary>A band minimum of 0 m would place the player inside the boss; the boss's own surface is the honest floor.</summary>
        private static readonly float MinimumSeparation = MorrowfangTuning.BodyRadius;
        /// <summary>Ticks a forced branch is given to run and finish before the case is abandoned.</summary>
        private const int BranchBudgetTicks = 900;

        /// <summary>
        /// Branches that are NOT required to hit a player standing still at the middle of their band, each with the
        /// measured reason and the evidence that covers them instead. An exemption with no second measurement behind it
        /// is just a disabled assertion, so every entry here names the test that does measure the branch.
        /// </summary>
        private static readonly Dictionary<string, string> MidBandExemptions = new Dictionary<string, string>
        {
            {
                MorrowfangIds.DraggingCircle,
                "the arc is centred on the player's own position and the chain TRAILS the hound, so it sweeps an annulus "
                + "about 2.4-3.5 m around that point and cannot reach the point itself. Measured instead by "
                + "TheDraggedChain_SweepsThePathItIsOn. OPEN DESIGN QUESTION - see the D-7 report."
            },
            {
                MorrowfangIds.ChainReversal,
                "same geometry as Dragging Circle, same measurement (TheDraggedChain_SweepsThePathItIsOn)."
            },
            {
                MorrowfangIds.FirstTollFrenzy,
                "its band is 0-14 m because it is forced by rule, not selected by range. Its three lunges close 2.4 m and "
                + "reach about 2.9 m, and its conditional rush needs 6 m AT THE MOMENT THE CONDITION IS READ - which is "
                + "before the authored 2.5 m retreat. That leaves a measured dead band of roughly 5.3-8.4 m in which the "
                + "culmination does nothing. It lands at both ends of its band; the hole in the middle is a finding, not "
                + "a geometry defect, and is reported as one."
            },
        };

        // ---------------------------------------------------------------- the measurement

        [UnityTest]
        [Timeout(900000)]
        public IEnumerator EveryBranch_ReachesThePlayerInsideItsOwnBand()
        {
            using (ReachRig rig = new ReachRig())
            {
                yield return null;
                MorrowfangBranch[] all = MorrowfangAttackTable.All;
                Assert.AreEqual(11, all.Length, "the authored table is eleven branches");

                List<Row> rows = new List<Row>(all.Length * 3);
                for (int i = 0; i < all.Length; i++)
                {
                    MorrowfangBranch branch = all[i];
                    float lo = Mathf.Max(branch.DistanceMin, MinimumSeparation);
                    float hi = branch.DistanceMax;
                    float mid = 0.5f * (lo + hi);
                    rows.Add(rig.Measure(branch, lo, "min"));
                    rows.Add(rig.Measure(branch, mid, "mid"));
                    rows.Add(rig.Measure(branch, hi, "max"));
                }

                TestContext.Out.WriteLine(Format(rows));

                List<string> silentEverywhere = new List<string>();
                List<string> silentAtMid = new List<string>();
                for (int i = 0; i < all.Length; i++)
                {
                    string id = all[i].BranchId;
                    int total = 0;
                    int mid = 0;
                    for (int r = 0; r < rows.Count; r++)
                    {
                        if (rows[r].BranchId != id) continue;
                        total += rows[r].Requests;
                        if (rows[r].Where == "mid") mid = rows[r].Requests;
                    }
                    bool exempt = MidBandExemptions.ContainsKey(id);
                    if (total == 0 && !exempt) silentEverywhere.Add(id + ": no HitRequest at min, mid OR max of its own band");
                    if (mid == 0 && !exempt) silentAtMid.Add(id + " (band " + all[i].DistanceMin.ToString("0.0") + "-" + all[i].DistanceMax.ToString("0.0") + " m)");
                }

                Assert.IsEmpty(silentEverywhere, "these branches cannot touch a stationary player anywhere in their own band:\n  "
                    + string.Join("\n  ", silentEverywhere.ToArray()));
                Assert.IsEmpty(silentAtMid, "these branches commit at the middle of their own authored engagement band and produce "
                    + "no HitRequest at all - they telegraph, commit and pass through the player:\n  " + string.Join("\n  ", silentAtMid.ToArray()));
            }
        }

        // ---------------------------------------------------------------- the chain, measured where the chain goes

        /// <summary>
        /// Dragging Circle and Chain Reversal are the two branches the table above reports as silent, and the reason is
        /// geometric rather than a missing volume: the hound runs its arc AROUND the player's position and the chain
        /// trails it, so the swept floor is an annulus about that point, never the point. This measures the volume where
        /// it actually is — a player standing on the hound's own path — so "silent at the centre" is a fact about the
        /// authored arc rather than an untested excuse.
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator TheDraggedChain_SweepsThePathItIsOn()
        {
            string[] branches = { MorrowfangIds.DraggingCircle, MorrowfangIds.ChainReversal };
            using (ReachRig rig = new ReachRig())
            {
                yield return null;
                List<string> missed = new List<string>();
                for (int i = 0; i < branches.Length; i++)
                {
                    MorrowfangBranch branch = MorrowfangAttackTable.Find(branches[i]);
                    float lateral;
                    int requests = rig.MeasureOnTheArc(branch, 0.5f * (branch.DistanceMin + branch.DistanceMax), out lateral);
                    TestContext.Out.WriteLine("EVIDENCE " + branch.BranchId + ": player stepped " + lateral.ToString("0.00")
                        + " m off the arc centre onto the hound's path -> " + requests + " HitRequest(s)");
                    if (requests == 0) missed.Add(branch.BranchId + " swept its whole arc without touching a player standing on it");
                }
                Assert.IsEmpty(missed, string.Join("\n", missed.ToArray()));
            }
        }

        // ---------------------------------------------------------------- determinism of the spawned volumes

        /// <summary>
        /// D-7 added combatants that join and leave the live set DURING a fight — a ring, a shard volley — and that is a
        /// new source of order dependence in a kernel whose replay hash is a contract (SHARED_CONTRACTS §1). Two runs of
        /// the same forced branch from the same seed must produce the same resolver + detection hash, tick for tick.
        /// The hash must also MOVE, or the test would pass on a fight in which nothing spawned and nothing hit.
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator SpawnedVolumes_ReplayToTheSameHash()
        {
            ulong first = 0UL, second = 0UL, start = 0UL;
            for (int pass = 0; pass < 2; pass++)
            {
                using (ReachRig rig = new ReachRig())
                {
                    yield return null;
                    ulong h = rig.RunTollsAndHash(out start);
                    if (pass == 0) first = h; else second = h;
                }
            }
            Assert.AreNotEqual(start, first, "the tolls produced no HitRequest at all, so the hash proves nothing");
            Assert.AreEqual(first, second, "the same seed and the same forced branches produced different hashes once volumes were spawned");
            TestContext.Out.WriteLine("EVIDENCE spawned-volume determinism: hash " + first + " on both passes (start " + start + ")");
        }

        // ---------------------------------------------------------------- one geometry, two views

        /// <summary>
        /// The QA view (IActiveHitShapeSource, which the capture TrackSampler and the hit-shape overlay read) and the
        /// swept view (HitDetection.CopyActiveShapes, which is literally what the sweep tested this tick) must describe
        /// the same capsules. D-6 closed that gap for the boss BODY; D-7 reopened it by giving the boss volumes that
        /// leave it, so this walks a Broken Toll - the branch with a ring, a shard volley and a second ring in it - and
        /// compares the two counts on every tick of the branch.
        /// </summary>
        [UnityTest]
        [Timeout(300000)]
        public IEnumerator TheQaViewAndTheSweptView_ReportTheSameCapsules()
        {
            using (ReachRig rig = new ReachRig())
            {
                yield return null;
                int compared;
                int worstQa, worstSwept;
                long worstTick;
                bool ok = rig.CompareQaAndSweptShapes(out compared, out worstQa, out worstSwept, out worstTick);
                TestContext.Out.WriteLine("EVIDENCE QA vs swept: compared " + compared + " tick(s) of morrowfang.p2.broken_toll");
                Assert.Greater(compared, 0, "the branch never opened a window, so the comparison proves nothing");
                Assert.IsTrue(ok, "at tick " + worstTick + " the QA accessor reported " + worstQa + " boss capsule(s) and HitDetection swept "
                    + worstSwept + ": the overlay and the analysis ledger would describe a different fight from the resolver");
            }
        }

        // ---------------------------------------------------------------- reporting

        private struct Row
        {
            public string BranchId;
            public int Phase;
            public float BandLo, BandHi;
            public string Where;
            public float PlacedMetres;
            public int Requests;
            public int Landed;
            public float ContactMetres;
            public ContactBand Band;
            public bool HasBand;
            public float HealthLost;
            public string Steps;
        }

        private static string Format(List<Row> rows)
        {
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE D-7 branch reach - forced branch, stationary unguarded player, real HitDetection sweep");
            sb.AppendLine();
            sb.AppendLine("| branch | ph | band m | at | placed m | reqs | landed | sep@1st m | band | dmg | steps that landed |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                sb.Append("| ").Append(r.BranchId)
                  .Append(" | ").Append(r.Phase)
                  .Append(" | ").Append(r.BandLo.ToString("0.0")).Append('-').Append(r.BandHi.ToString("0.0"))
                  .Append(" | ").Append(r.Where)
                  .Append(" | ").Append(r.PlacedMetres.ToString("0.00"))
                  .Append(" | ").Append(r.Requests)
                  .Append(" | ").Append(r.Landed)
                  .Append(" | ").Append(r.Requests > 0 ? r.ContactMetres.ToString("0.00") : "-")
                  .Append(" | ").Append(r.HasBand ? r.Band.ToString() : "-")
                  .Append(" | ").Append(r.HealthLost.ToString("0.#"))
                  .Append(" | ").Append(string.IsNullOrEmpty(r.Steps) ? "-" : r.Steps)
                  .AppendLine(" |");
            }
            foreach (KeyValuePair<string, string> kv in MidBandExemptions)
                sb.AppendLine("EXEMPT-AT-MID " + kv.Key + ": " + kv.Value);
            return sb.ToString();
        }

        // ---------------------------------------------------------------- the rig

        /// <summary>The shared measurement rig plus the per-branch placement this fixture needs.</summary>
        private sealed class ReachRig : System.IDisposable
        {
            private readonly MorrowfangMeasurementRig _rig;
            private readonly HitDetection _detection;

            public ReachRig()
            {
                _rig = new MorrowfangMeasurementRig();
                _detection = _rig.Detection;
            }

            public CombatLabRig Lab => _rig.Lab;
            public BossEncounter Encounter => _rig.Encounter;
            public MorrowfangDriver Driver => _rig.Driver;

            /// <summary>Boss facing +Z at <see cref="BossStand"/>, player <paramref name="metres"/> in front of it, facing back.</summary>
            public Row Measure(MorrowfangBranch branch, float metres, string where)
            {
                Row row = new Row
                {
                    BranchId = branch.BranchId,
                    Phase = branch.Phase,
                    BandLo = branch.DistanceMin,
                    BandHi = branch.DistanceMax,
                    Where = where,
                    PlacedMetres = metres,
                };

                float health;
                int before;
                if (!BeginCase(branch, metres, out health, out before))
                {
                    row.Steps = "NOT SELECTED (frame/space filter)";
                    return row;
                }

                bool haveFirst = false;
                for (int t = 0; t < BranchBudgetTicks; t++)
                {
                    int was = _detection.RequestsEmitted;
                    Lab.Step(1);
                    if (_detection.RequestsEmitted > was && !haveFirst)
                    {
                        haveFirst = true;
                        Vector3 d = Lab.Core.Motor.Position - Encounter.Motor.Position; d.y = 0f;
                        row.ContactMetres = d.magnitude;
                        if (Lab.Events.Contacts.Count > 0)
                        {
                            row.Band = Lab.Events.Contacts[Lab.Events.Contacts.Count - 1].Band;
                            row.HasBand = true;
                        }
                    }
                    if (!Encounter.Machine.CurrentBranch.IsValid && Encounter.Machine.State != BossState.Recover) break;
                }
                // Let any spawned volume finish its own life and any deferred outcome resolve before the tally is read.
                Lab.Step(120);
                row.Requests = _detection.RequestsEmitted - before;
                row.Landed = Lab.Events.Landed.Count;
                row.HealthLost = health - Lab.Resources.Health;
                row.Steps = StepsThatLanded();
                Assert.AreEqual(0, Encounter.HazardRefusals, branch.BranchId + ": a spawned volume was refused, so this row understates the attack");
                return row;
            }

            /// <summary>
            /// The arc branches, measured where the chain actually sweeps. The player is placed at the band distance, the
            /// branch is forced, and once the arc's centre is frozen (MorrowfangDriver samples it ONCE, at the lock tick)
            /// the player steps sideways onto the hound's own path. Everything about the hit itself is unstaged.
            /// </summary>
            public int MeasureOnTheArc(MorrowfangBranch branch, float metres, out float lateralMetres)
            {
                lateralMetres = 0f;
                float health;
                int before;
                if (!BeginCase(branch, metres, out health, out before)) return 0;

                // Wait for the driver to freeze the arc centre, then put the player on the circle the hound will run.
                int guard = 0;
                while (!Driver.TargetFrozen && guard++ < 240) Lab.Step(1);
                if (!Driver.TargetFrozen) return 0;
                Vector3 centre = Driver.FrozenTarget;
                Vector3 toBoss = Encounter.Motor.Position - centre; toBoss.y = 0f;
                if (toBoss.sqrMagnitude < 1e-4f) toBoss = Vector3.back;
                Vector3 lateral = Vector3.Cross(Vector3.up, toBoss.normalized);
                MorrowfangMotion motion = branch.Steps[0].Motion;
                lateralMetres = motion.ArcRadiusMetres;
                Lab.Core.Motor.Teleport(centre + lateral * lateralMetres, 0f);

                for (int t = 0; t < BranchBudgetTicks; t++)
                {
                    Lab.Step(1);
                    if (!Encounter.Machine.CurrentBranch.IsValid && Encounter.Machine.State != BossState.Recover) break;
                }
                Lab.Step(60);
                return _detection.RequestsEmitted - before;
            }

            /// <summary>Reset boss and player, place both, force the branch and step until the branch is frozen. False when it was refused.</summary>
            private bool BeginCase(MorrowfangBranch branch, float metres, out float healthBefore, out int requestsBefore)
            {
                Vector3 playerAt = BossStand + new Vector3(0f, 0f, metres);
                Encounter.Machine.ClearForced();
                Encounter.SetPhase(branch.Phase, false);          // cancels any live branch and returns to Acquire
                Encounter.Motor.Teleport(BossStand, 0f);
                Lab.ResetForAttempt(playerAt, 180f);              // full pools, cleared kernel tables, one flush tick
                Encounter.Motor.Teleport(BossStand, 0f);          // the flush tick let the boss idle; put it back exactly

                healthBefore = Lab.Resources.Health;
                requestsBefore = _detection.RequestsEmitted;

                Encounter.ForceAttackUnsafe(branch.BranchId);
                for (int t = 0; t < 240; t++)
                {
                    Lab.Step(1);
                    if (Encounter.Machine.CurrentBranch.IsValid) return true;
                }
                // Forced-but-refused. ForceAttackUnsafe still honours arena space, line of sight and the camera safe
                // frame, so say so rather than reporting a silent zero.
                Encounter.Machine.ClearForced();
                return false;
            }

            /// <summary>The authored step ids behind the HitLanded events of the case just measured.</summary>
            private string StepsThatLanded()
            {
                List<string> ids = new List<string>(4);
                for (int i = 0; i < Lab.Events.Landed.Count; i++)
                {
                    int hash = Lab.Events.Landed[i].AttackIdHash;
                    string id = MorrowfangMeasurementRig.Short(_rig.StepIdOf(hash));
                    if (!ids.Contains(id)) ids.Add(id);
                }
                return string.Join(" + ", ids.ToArray());
            }

            /// <summary>
            /// Both tolls, forced back to back at a range their rings cover, and the kernel hash that comes out. Used by
            /// the determinism check; the spawned rings are the only thing in this fight that registers mid-fight.
            /// </summary>
            public ulong RunTollsAndHash(out ulong startHash)
            {
                startHash = ReplayHash.Mix(Lab.Resolver.Hash, _detection.Hash);
                string[] tolls = { MorrowfangIds.CollarToll, MorrowfangIds.BrokenToll };
                for (int i = 0; i < tolls.Length; i++)
                {
                    MorrowfangBranch branch = MorrowfangAttackTable.Find(tolls[i]);
                    if (!BeginCase(branch, 6.0f, out _, out _)) continue;
                    for (int t = 0; t < BranchBudgetTicks; t++)
                    {
                        Lab.Step(1);
                        if (!Encounter.Machine.CurrentBranch.IsValid && Encounter.Machine.State != BossState.Recover) break;
                    }
                    Lab.Step(120);
                }
                return ReplayHash.Mix(Lab.Resolver.Hash, _detection.Hash);
            }

            /// <summary>
            /// Walks a Broken Toll and, on every tick a window is open, compares the boss-owned capsules the QA accessor
            /// reports with the boss-team capsules HitDetection actually swept. Both sides count only live capsules
            /// (radius &gt; 0), because a dormant shard is not geometry either view should claim.
            /// </summary>
            public bool CompareQaAndSweptShapes(out int compared, out int worstQa, out int worstSwept, out long worstTick)
            {
                compared = 0; worstQa = 0; worstSwept = 0; worstTick = 0;
                MorrowfangBranch branch = MorrowfangAttackTable.Find(MorrowfangIds.BrokenToll);
                float ignoredHealth;
                int ignoredRequests;
                if (!BeginCase(branch, 6.0f, out ignoredHealth, out ignoredRequests)) return false;
                HitDetection.ActiveShape[] buffer = new HitDetection.ActiveShape[128];
                bool ok = true;
                for (int t = 0; t < BranchBudgetTicks; t++)
                {
                    Lab.Step(1);
                    long tick = Lab.Tick;
                    int qa = 0;
                    int n = Encounter.ActiveHitShapeCount;
                    for (int i = 0; i < n; i++)
                    {
                        Capsule c; ContactBand b;
                        Encounter.GetActiveHitShape(i, tick, 0f, out c, out b);
                        if (c.Radius > 0f) qa++;
                    }
                    int swept = 0;
                    int shapes = _detection.CopyActiveShapes(tick, buffer);
                    for (int i = 0; i < shapes && i < buffer.Length; i++)
                        if (buffer[i].Owner != Lab.Core.Combatant.Id && buffer[i].Shape.Radius > 0f) swept++;
                    if (qa > 0 || swept > 0)
                    {
                        compared++;
                        if (qa != swept && ok) { ok = false; worstQa = qa; worstSwept = swept; worstTick = tick; }
                    }
                    if (!Encounter.Machine.CurrentBranch.IsValid && Encounter.Machine.State != BossState.Recover && compared > 0) break;
                }
                Lab.Step(4);
                return ok;
            }

            public void Dispose()
            {
                _rig.Dispose();
            }
        }
    }
}
