// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — WAVE G / G2. THE DANCE, MEASURED AS A DISTRIBUTION.
//
// Joel: "every battle feels like a dance, with clear opening, and clear points to not attack... I dont feel a push and
// pull with Morrowfang right now, i hit him a bit, and then suddenly im dying".
//
// The Wave G audit measured the shape of that: 77% of every minute was already safe, but diced into 21 nearly identical
// gaps of about 2.19 s. So the thing this fixture measures is NOT the mean. An improved mean proves nothing here, and a
// flat distribution is the actual defect. It publishes the histogram.
//
// WHAT A "GAP" IS. Every tick the fixture asks the shipping encounter one question: can the boss hurt the player right
// now? That is true while a step's active window is open (BossStateMachine.StepActive) and also while a ring or a shard
// lane it threw is still crossing the floor (BossEncounter.LiveHazardCount) — those outlive the step that spawned them,
// and a gap that ignored them would be a gap the player cannot actually stand in. A gap is a maximal run of ticks where
// the answer is no, bounded by danger on both sides, so partial gaps at the start and end of a run are discarded.
//
// THE CONTROL ARM. Both arms run in the same process, on the same seeds, at the same separations, against the same
// passive player. The before-arm is the Wave F pacing reconstructed as data: one flat 0.35 s neutral gap for every
// punish class, no rest beat, and cooldowns armed at the commit tick so a branch's own duration eats its own cooldown
// (BossPacing.CooldownArmsAtRecoveryEnd = false). A before/after with no control arm is a claim rather than a
// measurement, which is the standard R-042's camera sweep set and the one this lane is held to.
//
// THE SUBJECT is a player who never moves, guards, dodges or drinks — the same worst case and most repeatable case as
// MorrowfangDamageProfileTests, for the same reason: it isolates the boss's own cadence from player skill entirely. It
// is a statement about the boss's output, not about how a real fight reads. Whether it DANCES is Joel at the keyboard.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("G2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangDanceTests
    {
        private const int WindowSeconds = 60;
        private static readonly uint[] Seeds = { 1u, 7u, 23u };
        /// <summary>Where a melee player stands, and where the audit found only three of seven Phase One branches legal.</summary>
        private const float CloseMetres = 3.00f;
        /// <summary>Where the tolls (3.5-8.5), the pounces (4-11) and the arcs (2.5-7) all overlap.</summary>
        private const float MidMetres = 7.00f;
        /// <summary>Histogram bucket. A quarter second is about one and a quarter reaction quanta: finer than that is noise.</summary>
        private const float BucketSeconds = 0.25f;
        private const int BucketCount = 16;   // 0.00-4.00 s, then an overflow row

        [UnityTest]
        [Timeout(2400000)]
        public IEnumerator TheOpeningsAreADistributionAndNotOneGapRepeated()
        {
            StringBuilder sb = new StringBuilder(8192);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE G2 the dance — every opening the boss gave a passive player, " + WindowSeconds + " s x "
                + Seeds.Length + " seeds x 2 separations x 2 phases, per arm");
            sb.AppendLine();

            Arm before = null;
            Arm after = null;
            // The arms run one after the other in the same process so nothing but the pacing data differs.
            IEnumerator run;
            run = Measure("BEFORE (Wave F pacing: flat 0.35 s gap, no rest of any kind, cooldown at commit)", true, r => before = r);
            while (run.MoveNext()) yield return run.Current;
            run = Measure("AFTER  (shipping: PunishClass ladder, cooldown at recovery end, and Wave H's per-attack rest odds + spacing menu)", false, r => after = r);
            while (run.MoveNext()) yield return run.Current;

            sb.Append(Histogram("BEFORE", before));
            sb.Append(Histogram("AFTER", after));
            sb.AppendLine();
            sb.AppendLine("| metric | before | after | delta |");
            sb.AppendLine("|---|---|---|---|");
            Row(sb, "openings counted", before.Gaps.Count, after.Gaps.Count);
            Row(sb, "mean opening s", before.Mean, after.Mean);
            Row(sb, "median opening s", before.Median, after.Median);
            Row(sb, "p10 opening s", before.Percentile(0.10f), after.Percentile(0.10f));
            Row(sb, "p90 opening s", before.Percentile(0.90f), after.Percentile(0.90f));
            Row(sb, "interquartile range s", before.Iqr, after.Iqr);
            Row(sb, "std deviation s", before.StdDev, after.StdDev);
            Row(sb, "shortest s", before.Min, after.Min);
            Row(sb, "longest s", before.Max, after.Max);
            Row(sb, "modal bucket share", before.ModalShare, after.ModalShare);
            Row(sb, "distinct 0.25 s buckets", before.OccupiedBuckets, after.OccupiedBuckets);
            Row(sb, "branches committed", before.Branches, after.Branches);
            Row(sb, "attacks per minute", before.AttacksPerMinute, after.AttacksPerMinute);
            Row(sb, "rest beats taken", before.Rests, after.Rests);
            Row(sb, "seconds the boss could hurt you (share)", before.DangerShare, after.DangerShare);
            sb.AppendLine();
            sb.AppendLine("The two populations separated. BETWEEN is the opening from one branch to the next — the thing the");
            sb.AppendLine("Wave G audit measured at ~2.19 s. WITHIN is an authored pause inside a branch (the rake–bite 0.34 s,");
            sb.AppendLine("the toll ring gaps); those are beats too, but they are the branch's own rhythm, not an opening.");
            sb.AppendLine();
            sb.AppendLine("| population | n | mean | median | IQR | min | max |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            Population(sb, "BEFORE between branches", before.BetweenBranches);
            Population(sb, "AFTER  between branches", after.BetweenBranches);
            Population(sb, "BEFORE within a branch", before.WithinBranch);
            Population(sb, "AFTER  within a branch", after.WithinBranch);
            sb.AppendLine();
            sb.Append(BranchMix("BEFORE", before));
            sb.Append(BranchMix("AFTER", after));
            sb.Append(PairTable("BEFORE", before));
            sb.Append(PairTable("AFTER", after));
            sb.Append(FreezeDistances("BEFORE", before));
            sb.Append(FreezeDistances("AFTER", after));
            sb.AppendLine();
            sb.Append(RecoverySpread("BEFORE", before));
            sb.Append(RecoverySpread("AFTER", after));
            TestContext.Out.WriteLine(sb.ToString());

            Assert.Greater(after.Gaps.Count, 20, "too few openings to say anything about their distribution");

            // 1. THE DEFECT, NAMED. A fight whose openings all measure the same is the thing Joel felt. The modal
            //    quarter-second bucket must not hold most of them.
            Assert.Less(after.ModalShare, 0.50f,
                "more than half of every opening lands in one 0.25 s bucket: the punish is still uniform (before " + before.ModalShare.ToString("0.00") + ")");

            // 2. THE DISTRIBUTION IS WIDER THAN IT WAS, measured on the same seeds. The interquartile range is the
            //    honest statistic here: it ignores the tails, so a single long outlier cannot buy this assertion.
            Assert.Greater(after.Iqr, before.Iqr * 1.2f,
                "the middle half of the openings is no more spread out than before (" + before.Iqr.ToString("0.000") + " s -> " + after.Iqr.ToString("0.000") + " s); "
                + "an improved mean proves nothing and this is the measurement that does");

            // 3. There are several DIFFERENT lengths of opening, not two.
            Assert.GreaterOrEqual(after.OccupiedBuckets, 5,
                "the openings occupy only " + after.OccupiedBuckets + " distinct 0.25 s buckets; the player has nothing to learn to tell apart");

            // 4. It did not simply become a slower fight. The brief for this lane is explicit: the fight does not need
            //    to be slower on average, it needs a distribution.
            Assert.Less(after.Mean, before.Mean * 1.60f,
                "the mean opening grew from " + before.Mean.ToString("0.00") + " s to " + after.Mean.ToString("0.00") + " s; that is a slower fight, not a danced one");

            // 5. And the boss still fights. A rest beat that turned into a rest fight would be the R-040 freeze wearing
            //    a pacing feature's clothes.
            Assert.Greater(after.AttacksPerMinute, 10f,
                "the boss committed only " + after.AttacksPerMinute.ToString("0.0") + " branches a minute; the rest beat has become the fight");
            Assert.Greater(after.Rests, 0, "no rest beat ever fired, so nothing in this lane's rest design was exercised");
        }

        // ---------------------------------------------------------------- the run

        private sealed class Arm
        {
            public string Label;
            public readonly List<float> Gaps = new List<float>(512);
            /// <summary>Openings between one branch and the next — the population the Wave G audit measured at ~2.19 s.</summary>
            public readonly List<float> BetweenBranches = new List<float>(512);
            /// <summary>Openings INSIDE a branch (the rake–bite 0.34 s pause, the toll ring gaps). Real beats, different animal.</summary>
            public readonly List<float> WithinBranch = new List<float>(256);
            public readonly List<float> Recoveries = new List<float>(512);
            public readonly Dictionary<string, int> Mix = new Dictionary<string, int>();
            /// <summary>Ordered branch transitions "a -> b": the direct answer to "a player at melee range sees the same two attacks alternate".</summary>
            public readonly Dictionary<string, int> Pairs = new Dictionary<string, int>();
            /// <summary>Boss-to-player separation at the tick each branch froze, in 0.5 m buckets.</summary>
            public readonly int[] FreezeDistance = new int[30];
            public int Branches, Rests;
            public long DangerTicks, TotalTicks;
            private float[] _sorted;

            public float[] Sorted
            {
                get
                {
                    if (_sorted == null || _sorted.Length != Gaps.Count)
                    {
                        _sorted = Gaps.ToArray();
                        System.Array.Sort(_sorted);
                    }
                    return _sorted;
                }
            }

            public float Mean
            {
                get { float t = 0f; for (int i = 0; i < Gaps.Count; i++) t += Gaps[i]; return Gaps.Count == 0 ? 0f : t / Gaps.Count; }
            }
            public float Median => Percentile(0.5f);
            public float Min => Gaps.Count == 0 ? 0f : Sorted[0];
            public float Max => Gaps.Count == 0 ? 0f : Sorted[Sorted.Length - 1];
            public float Iqr => Percentile(0.75f) - Percentile(0.25f);
            public float StdDev
            {
                get
                {
                    if (Gaps.Count < 2) return 0f;
                    float m = Mean, s = 0f;
                    for (int i = 0; i < Gaps.Count; i++) { float d = Gaps[i] - m; s += d * d; }
                    return Mathf.Sqrt(s / (Gaps.Count - 1));
                }
            }
            public float AttacksPerMinute => TotalTicks == 0 ? 0f : Branches * 60f / (float)Sim.SecondsFromTicks(TotalTicks);
            public float DangerShare => TotalTicks == 0 ? 0f : DangerTicks / (float)TotalTicks;

            public float Percentile(float p)
            {
                if (Gaps.Count == 0) return 0f;
                float[] a = Sorted;
                int idx = Mathf.Clamp(Mathf.RoundToInt(p * (a.Length - 1)), 0, a.Length - 1);
                return a[idx];
            }

            public int[] Buckets()
            {
                int[] b = new int[BucketCount + 1];
                for (int i = 0; i < Gaps.Count; i++)
                {
                    int k = Mathf.FloorToInt(Gaps[i] / BucketSeconds);
                    b[Mathf.Clamp(k, 0, BucketCount)]++;
                }
                return b;
            }

            public float ModalShare
            {
                get
                {
                    if (Gaps.Count == 0) return 0f;
                    int[] b = Buckets();
                    int best = 0;
                    for (int i = 0; i < b.Length; i++) if (b[i] > best) best = b[i];
                    return best / (float)Gaps.Count;
                }
            }

            public int OccupiedBuckets
            {
                get { int[] b = Buckets(); int n = 0; for (int i = 0; i < b.Length; i++) if (b[i] > 0) n++; return n; }
            }
        }

        private IEnumerator Measure(string label, bool legacy, System.Action<Arm> done)
        {
            Arm arm = new Arm { Label = label };
            float[] stands = { CloseMetres, MidMetres };
            for (int phase = 1; phase <= 2; phase++)
            {
                for (int st = 0; st < stands.Length; st++)
                {
                    for (int s = 0; s < Seeds.Length; s++)
                    {
                        RunOne(arm, phase, stands[st], Seeds[s], legacy);
                        yield return null;
                    }
                }
            }
            done(arm);
        }

        /// <summary>
        /// The before-arm as DATA. Every value here is the one the fight shipped with in Wave F: one flat neutral gap
        /// for every punish class (the single 0.35 s minNeutralGapSeconds), no rest beat, and the commit-tick cooldown.
        /// Nothing about the branches, the weights, the bands or the anti-repeat rules differs between the arms.
        /// </summary>
        private static BossBalanceDefinition LegacyBalance()
        {
            BossBalanceDefinition b = ScriptableObject.CreateInstance<BossBalanceDefinition>();
            b.name = "BossBalanceWaveFControlArm";
            float flat = BossBalanceDefinition.Defaults.MinNeutralGapSeconds;
            b.neutralGapLightSeconds = flat;
            b.neutralGapMediumSeconds = flat;
            b.neutralGapHeavySeconds = flat;
            b.neutralGapMajorSeconds = flat;
            b.restAfterConsecutiveBranches = 0;
            b.cooldownArmsAtRecoveryEnd = false;
            // WAVE H / H4: the before-arm must also turn OFF the per-attack rest mechanism, or it would silently run
            // the thing it is supposed to be the control for. A ScriptableObject built with CreateInstance runs its
            // field initialisers, so this defaults to the SHIPPING value and has to be set here explicitly.
            b.restUsesPerAttackOdds = false;
            return b;
        }

        private static void RunOne(Arm arm, int phase, float standMetres, uint seed, bool legacy)
        {
            BossBalanceDefinition balance = legacy ? LegacyBalance() : null;
            try
            {
                using (MorrowfangMeasurementRig rig = new MorrowfangMeasurementRig(false, seed, null, false, balance))
                {
                    Vector3 playerAt = MorrowfangMeasurementRig.BossStand + new Vector3(0f, 0f, standMetres);
                    rig.Encounter.SetPhase(phase, false);
                    rig.Encounter.Motor.Teleport(MorrowfangMeasurementRig.BossStand, 0f);
                    rig.Lab.ResetForAttempt(playerAt, 180f);

                    BossStateMachine machine = rig.Encounter.Machine;
                    Assert.AreEqual(legacy ? false : true, rig.Encounter.Runtime.Pacing.CooldownArmsAtRecoveryEnd,
                        "the arm under test is not the arm that was asked for");
                    Assert.AreEqual(legacy ? false : true, rig.Encounter.Runtime.Pacing.Rest.PerAttackOdds,
                        "the rest mechanism under test is not the arm that was asked for");

                    int ticks = Sim.TicksFromSeconds(WindowSeconds);
                    long gapStart = -1;
                    bool sawDanger = false;
                    bool gapLeftTheBranch = false;
                    long recoverEntered = -1;
                    BossState previousState = machine.State;
                    int branchesThisRun = 0;
                    string previousBranchId = null;
                    bool wasResting = false;

                    for (int t = 0; t < ticks; t++)
                    {
                        rig.Lab.Step(1);
                        long tick = rig.Lab.Tick;
                        arm.TotalTicks++;

                        // --- what the branch mix actually was: count a branch once, at the tick it froze
                        BranchInstance live = machine.CurrentBranch;
                        if (live.IsValid && live.TellStartTick == tick)
                        {
                            arm.Branches++;
                            branchesThisRun++;
                            string id = MorrowfangMeasurementRig.Short(rig.Encounter.Runtime.Branches[live.BranchIndex].Id);
                            int n;
                            arm.Mix[id] = arm.Mix.TryGetValue(id, out n) ? n + 1 : 1;
                            if (previousBranchId != null)
                            {
                                string pair = previousBranchId + " -> " + id;
                                arm.Pairs[pair] = arm.Pairs.TryGetValue(pair, out n) ? n + 1 : 1;
                            }
                            previousBranchId = id;

                            // Where the boss actually was when it chose. The audit's "only 3 of 7 branches are legal"
                            // is a statement about 3.00 m; whether the fight ever STANDS at 3.00 m is a separate
                            // question, and it is the one that decides whether the melee pool needs widening.
                            Vector3 sep = rig.Lab.Core.Motor.Position - rig.Encounter.Motor.Position; sep.y = 0f;
                            arm.FreezeDistance[Mathf.Clamp(Mathf.FloorToInt(sep.magnitude / 0.5f), 0, arm.FreezeDistance.Length - 1)]++;
                        }

                        // --- recoveries, R-032's own metric, re-measured on the live encounter
                        if (machine.State == BossState.Recover && previousState != BossState.Recover) recoverEntered = tick;
                        else if (machine.State != BossState.Recover && previousState == BossState.Recover && recoverEntered >= 0)
                        {
                            arm.Recoveries.Add((float)Sim.SecondsFromTicks(tick - recoverEntered));
                            recoverEntered = -1;
                        }
                        previousState = machine.State;

                        // --- rest beats
                        if (machine.IsResting && !wasResting) arm.Rests++;
                        wasResting = machine.IsResting;

                        // --- the gap itself
                        bool dangerous = machine.StepActive || rig.Encounter.LiveHazardCount > 0;
                        if (dangerous) arm.DangerTicks++;
                        if (dangerous)
                        {
                            if (gapStart >= 0 && sawDanger)
                            {
                                float len = (float)Sim.SecondsFromTicks(tick - gapStart);
                                arm.Gaps.Add(len);
                                (gapLeftTheBranch ? arm.BetweenBranches : arm.WithinBranch).Add(len);
                            }
                            gapStart = -1;
                            sawDanger = true;
                            gapLeftTheBranch = false;
                        }
                        else
                        {
                            if (gapStart < 0) gapStart = tick;
                            if (!machine.CurrentBranch.IsValid) gapLeftTheBranch = true;
                        }

                        if (rig.Lab.Core.Combatant.IsDead)
                        {
                            // The passive player dies often; revive in place so the run measures a whole window of the
                            // boss's cadence rather than one life of it. The open gap is discarded across the revive,
                            // because a gap that spans a death is not an opening anybody could have used.
                            rig.Lab.ResetForAttempt(playerAt, 180f);
                            gapStart = -1;
                            sawDanger = false;
                        }
                    }
                    if (branchesThisRun == 0) TestContext.Out.WriteLine("  NOTE silent run: phase " + phase + " @ " + standMetres.ToString("0.00") + " m seed " + seed + " (" + arm.Label + ")");
                    Assert.AreEqual(0, rig.Encounter.HazardRefusals, "a spawned volume was refused, so this run understates the boss");
                }
            }
            finally
            {
                if (balance != null) Object.DestroyImmediate(balance);
            }
        }

        // ---------------------------------------------------------------- reporting

        private static string Histogram(string title, Arm arm)
        {
            int[] b = arm.Buckets();
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine("GAP HISTOGRAM " + title + " — " + arm.Label);
            sb.AppendLine("| opening (s) | count | share | |");
            sb.AppendLine("|---|---|---|---|");
            for (int i = 0; i < b.Length; i++)
            {
                if (b[i] == 0) continue;
                string band = i == BucketCount
                    ? ((BucketCount * BucketSeconds).ToString("0.00") + "+   ")
                    : ((i * BucketSeconds).ToString("0.00") + "-" + ((i + 1) * BucketSeconds).ToString("0.00"));
                float share = arm.Gaps.Count == 0 ? 0f : b[i] / (float)arm.Gaps.Count;
                sb.AppendLine("| " + band + " | " + b[i] + " | " + share.ToString("0.000") + " | " + new string('#', Mathf.Clamp(Mathf.RoundToInt(share * 100f), 0, 100)) + " |");
            }
            sb.AppendLine();
            return sb.ToString();
        }

        private static string BranchMix(string title, Arm arm)
        {
            List<string> keys = new List<string>(arm.Mix.Keys);
            keys.Sort();
            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine("BRANCH MIX " + title + " (" + arm.Branches + " committed)");
            for (int i = 0; i < keys.Count; i++)
            {
                float share = arm.Branches == 0 ? 0f : arm.Mix[keys[i]] / (float)arm.Branches;
                sb.AppendLine("  " + keys[i].PadRight(22) + arm.Mix[keys[i]].ToString().PadLeft(4) + "  " + share.ToString("0.000"));
            }
            sb.AppendLine();
            return sb.ToString();
        }

        private static void Population(StringBuilder sb, string label, List<float> values)
        {
            if (values.Count == 0) { sb.AppendLine("| " + label + " | 0 | - | - | - | - | - |"); return; }
            float[] a = values.ToArray();
            System.Array.Sort(a);
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += a[i];
            float q1 = a[Mathf.Clamp(Mathf.RoundToInt(0.25f * (a.Length - 1)), 0, a.Length - 1)];
            float q3 = a[Mathf.Clamp(Mathf.RoundToInt(0.75f * (a.Length - 1)), 0, a.Length - 1)];
            sb.AppendLine("| " + label + " | " + a.Length + " | " + (sum / a.Length).ToString("0.000") + " | " + a[a.Length / 2].ToString("0.000")
                + " | " + (q3 - q1).ToString("0.000") + " | " + a[0].ToString("0.000") + " | " + a[a.Length - 1].ToString("0.000") + " |");
        }

        /// <summary>
        /// Every ordered branch transition, commonest first. This is the direct answer to "a player standing at melee
        /// range should not see the same two attacks alternate": if one pair and its mirror dominate, they do.
        /// </summary>
        private static string PairTable(string title, Arm arm)
        {
            List<string> keys = new List<string>(arm.Pairs.Keys);
            keys.Sort(delegate (string x, string y) { return arm.Pairs[y].CompareTo(arm.Pairs[x]); });
            int total = 0;
            for (int i = 0; i < keys.Count; i++) total += arm.Pairs[keys[i]];
            StringBuilder sb = new StringBuilder(768);
            sb.AppendLine("BRANCH TRANSITIONS " + title + " (" + total + " transitions, " + keys.Count + " distinct pairs; top 12)");
            float top2 = 0f;
            for (int i = 0; i < keys.Count && i < 12; i++)
            {
                float share = total == 0 ? 0f : arm.Pairs[keys[i]] / (float)total;
                if (i < 2) top2 += share;
                sb.AppendLine("  " + keys[i].PadRight(44) + arm.Pairs[keys[i]].ToString().PadLeft(4) + "  " + share.ToString("0.000"));
            }
            sb.AppendLine("  two commonest transitions together: " + top2.ToString("0.000"));
            sb.AppendLine();
            return sb.ToString();
        }

        private static string FreezeDistances(string title, Arm arm)
        {
            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine("SEPARATION AT THE TICK EACH BRANCH FROZE " + title + " (0.5 m buckets)");
            for (int i = 0; i < arm.FreezeDistance.Length; i++)
            {
                if (arm.FreezeDistance[i] == 0) continue;
                float share = arm.Branches == 0 ? 0f : arm.FreezeDistance[i] / (float)arm.Branches;
                sb.AppendLine("  " + (i * 0.5f).ToString("0.0") + "-" + ((i + 1) * 0.5f).ToString("0.0") + " m  "
                    + arm.FreezeDistance[i].ToString().PadLeft(4) + "  " + share.ToString("0.000"));
            }
            sb.AppendLine();
            return sb.ToString();
        }

        private static string RecoverySpread(string title, Arm arm)
        {
            if (arm.Recoveries.Count == 0) return "";
            float[] a = arm.Recoveries.ToArray();
            System.Array.Sort(a);
            float sum = 0f;
            for (int i = 0; i < a.Length; i++) sum += a[i];
            int overOneFive = 0;
            for (int i = 0; i < a.Length; i++) if (a[i] >= 1.5f) overOneFive++;
            return "RECOVERIES " + title + ": n=" + a.Length + " min " + a[0].ToString("0.00")
                + " median " + a[a.Length / 2].ToString("0.00") + " mean " + (sum / a.Length).ToString("0.00")
                + " max " + a[a.Length - 1].ToString("0.00") + " — " + overOneFive + " of " + a.Length
                + " reached 1.5 s (R-032 measured 0 of 116; this lane did not move a single authored recovery)\n";
        }

        private static void Row(StringBuilder sb, string label, float before, float after)
        {
            sb.AppendLine("| " + label + " | " + before.ToString("0.000") + " | " + after.ToString("0.000") + " | "
                + (after - before >= 0f ? "+" : "") + (after - before).ToString("0.000") + " |");
        }

        private static void Row(StringBuilder sb, string label, int before, int after)
        {
            sb.AppendLine("| " + label + " | " + before + " | " + after + " | " + (after - before >= 0 ? "+" : "") + (after - before) + " |");
        }
    }
}
