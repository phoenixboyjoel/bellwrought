// Bellwrought.Tests.EditMode.Bosses.Morrowfang — WAVE H / H4. WHY LEAVING BEAT DODGING, AS ARITHMETIC.
//
// Root re-ran PlayerRollAgainstMorrowfangTests on bb49f1f and found that rolling CONSTANTLY beat rolling on the tell by
// 42% (170.7 vs 295.7 dmg/min, 7 deaths vs 16) while the i-frame columns were nearly identical (12 vs 14). The
// protection was not invulnerability. It was distance: the spam arm ended 5.7-18.7 m out, the tell arm 1.2-7.4 m.
//
// Root's diagnosis carried one step it had NOT verified and said so: that branch legality is evaluated at SELECTION
// while tells run 0.42-1.18 s, so the player walks out of the gate during the wind-up and the attack whiffs into empty
// floor. This fixture is the verification, and it says the hypothesis is TRUE and root understated it.
//
//   * The boss is STATIONARY for the whole of every wind-up. BossEncounter turns the body during Telegraph and moves
//     nothing; MorrowfangDriver's authored displacement does not start until the tell ENDS. So the free separation is
//     not confined to the 2.6-3.4 m melee gate root named - every branch in the kit gives it away.
//   * Measured as the share of each branch's own authored distance band from which the attack can still make contact:
//     against a chained roller it was 21% on average, and BOTH gap-closers could not make contact from ANY distance
//     inside their own bands. Not narrow. Empty.
//
// WHAT THIS FIXTURE IS AND IS NOT. It is closed-form arithmetic over committed numbers - the shipping branch data, the
// shipping placeholder hit geometry, and the player's own attacks.json - and it is therefore a statement about GEOMETRY,
// not about a fight. It cannot tell you what a player takes per minute; MorrowfangDanceTests and
// PlayerRollAgainstMorrowfangTests do that, in PlayMode, on the live encounter. What it can do is fail when the kit
// stops being able to reach a retreating player, which is the thing three waves of damage tuning could not see.
//
// THE CONTROL ARM is assertion 1: every branch that authors NEITHER a tell stride NOR a leap lead must measure
// identically before and after, in all four retreat policies. The obvious control - "a standing player must measure
// the same" - was tried and is FALSE, and the assertion says so rather than being quietly dropped: a stride closes
// ground toward whoever is there, so on the two branches whose authored band reaches further than their own geometry
// does it widens the contact band against a stander too (the stand row moves 0.873 -> 0.892, all of it the
// culmination). Untouched branches share every other property with the touched ones, so they are the arm that must
// not move.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("H4")]
    [Category("Morrowfang")]
    public sealed class MorrowfangKitingTests
    {
        /// <summary>How the player leaves. Nothing here models a player who fights; that is the PlayMode fixtures' job.</summary>
        private enum Retreat { Stand, OneRollOnTheTell, ChainedRolls, Run }

        /// <summary>
        /// Recognition-then-choice reaction, H-R3 R16: 400-600 ms on first sight, compressing toward DS3's ~340 ms floor
        /// with familiarity. The learned floor is used, because a learned player is the one who kites.
        /// </summary>
        private const float ReactionSeconds = 0.34f;

        private static CatalogPlayer _player;

        [OneTimeSetUp]
        public void LoadPlayer()
        {
            CatalogFile f = CatalogLoader.ParseFile(CatalogLoader.DefaultJsonPath);
            Assert.IsNotNull(f, "attacks.json did not parse");
            _player = f.player;
            Assert.Greater(_player.dodgeTravelMetres, 0f, "the player's roll has no travel; this fixture measures displacement");
        }

        // ------------------------------------------------------------------ the arithmetic

        private float RollTravel(float seconds)
        {
            float d = 0f;
            float remaining = seconds;
            while (remaining > 1e-6f)
            {
                float seg = Mathf.Min(remaining, _player.dodgeDurationSeconds);
                float t = Mathf.Clamp01(Mathf.Min(seg, _player.dodgeTravelEndSeconds) / _player.dodgeTravelEndSeconds);
                d += _player.dodgeTravelMetres * Ease(t, _player.dodgeEaseExponent);
                remaining -= _player.dodgeDurationSeconds;
            }
            return d;
        }

        /// <summary>MotionSpec.Progress's own curve, mirrored so this fixture measures the roll the game runs.</summary>
        private static float Ease(float t, float e)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            if (e <= 0f) return t * t * (3f - 2f * t);
            if (Mathf.Approximately(e, 1f)) return t;
            double a = System.Math.Pow(t, e), b = System.Math.Pow(1f - t, e);
            return (float)(a / (a + b));
        }

        /// <summary>Metres of radial retreat by <paramref name="seconds"/> after the tell began.</summary>
        private float Gain(float seconds, Retreat r)
        {
            switch (r)
            {
                case Retreat.Stand: return 0f;
                case Retreat.Run: return _player.baseMoveSpeed * Mathf.Max(0f, seconds);
                case Retreat.ChainedRolls: return RollTravel(Mathf.Max(0f, seconds));
                case Retreat.OneRollOnTheTell:
                {
                    float t = seconds - ReactionSeconds;
                    if (t <= 0f) return 0f;
                    float u = Mathf.Clamp01(Mathf.Min(t, _player.dodgeTravelEndSeconds) / _player.dodgeTravelEndSeconds);
                    return _player.dodgeTravelMetres * Ease(u, _player.dodgeEaseExponent);
                }
                default: return 0f;
            }
        }

        /// <summary>An active window at least this long is a sweeping paw, not a snap (MorrowfangAttackDefinitions).</summary>
        private static float ReachOf(MorrowfangStep s)
        {
            if (s.ProjectileCount > 0) return MorrowfangAttackDefinitions.ShardMaxRangeMetres;
            switch (s.Motion.Kind)
            {
                case MorrowfangMotionKind.Pounce:
                    return MorrowfangTuning.BodyRadius + MorrowfangAttackDefinitions.LandingRadiusBeyondBodyMetres;
                case MorrowfangMotionKind.Rush:
                    return MorrowfangAttackDefinitions.RushForwardMetres + MorrowfangAttackDefinitions.RushRadiusMetres;
                case MorrowfangMotionKind.Arc:
                    return MorrowfangAttackDefinitions.ChainInnerMetres + MorrowfangAttackDefinitions.ChainLengthMetres + MorrowfangAttackDefinitions.ChainRadiusMetres;
                case MorrowfangMotionKind.Lunge:
                    return s.ActiveEndSeconds - s.ActiveStartSeconds >= MorrowfangAttackDefinitions.RakeSweepMinimumSeconds
                        ? MorrowfangAttackDefinitions.RakeInnerMetres + MorrowfangAttackDefinitions.RakeLengthMetres + MorrowfangAttackDefinitions.RakeRadiusMetres
                        : MorrowfangAttackDefinitions.BiteInnerMetres + MorrowfangAttackDefinitions.BiteLengthMetres + MorrowfangAttackDefinitions.BiteRadiusMetres;
                default:
                    return MorrowfangAttackTable.RingMaxRadiusMetres;
            }
        }

        /// <summary>An arc is a spatial attack about a centre frozen at selection; a radial reach model would be a lie about it.</summary>
        private static bool RadiallyModelled(MorrowfangStep s) => s.Motion.Kind != MorrowfangMotionKind.Arc;

        /// <summary>Metres the attack falls SHORT at the best moment in its own active window. &lt;= 0 means it connects.</summary>
        private float Shortfall(MorrowfangBranch b, MorrowfangStep s, float distanceAtSelection, Retreat r, bool stride, bool lead)
        {
            MorrowfangMotion m = s.Motion;
            float tell = s.TellSeconds;
            float lockLead = s.Tracking.LockLeadSecondsBeforeTellEnd;
            float reach = ReachOf(s);
            float floor = b.TellStrideStopMetres > 0f ? b.TellStrideStopMetres : MorrowfangTuning.BodyRadius;
            bool strides = stride && b.TellStride && (m.Kind == MorrowfangMotionKind.Lunge || m.Kind == MorrowfangMotionKind.Rush);

            // What the stride costs the retreat, integrated on the tick the motor integrates on.
            float walked = 0f;
            if (strides)
            {
                for (float u = 0f; u < tell - 1e-6f; u += Sim.FixedDelta)
                {
                    float current = distanceAtSelection + Gain(u, r) - walked;
                    walked += Mathf.Max(0f, Mathf.Min(MorrowfangTuning.BaseMoveSpeed * Sim.FixedDelta, current - floor));
                }
            }

            float best = float.MaxValue;
            for (float t = s.ActiveStartSeconds; t <= s.ActiveEndSeconds + 1e-6f; t += Sim.FixedDelta)
            {
                float separation = distanceAtSelection + Gain(tell + t, r) - walked;
                switch (m.Kind)
                {
                    case MorrowfangMotionKind.Lunge:
                    case MorrowfangMotionKind.Rush:
                    {
                        float span = m.EndSecondsAfterTell - m.StartSecondsAfterTell;
                        float progress = span <= 0f ? 0f : Mathf.Clamp01((t - m.StartSecondsAfterTell) / span);
                        best = Mathf.Min(best, separation - m.DistanceMetres * m.Ease(progress) - reach);
                        break;
                    }
                    case MorrowfangMotionKind.Pounce:
                    {
                        float window = Mathf.Max(0f, tell - lockLead);
                        float atLock = distanceAtSelection + Gain(window, r);
                        float want = atLock;
                        if (lead && s.Tracking.LeadsTargetByWindUpDrift && window > 0f)
                        {
                            float drift = Gain(window, r);
                            want += drift * ((lockLead + m.EndSecondsAfterTell) / window);
                        }
                        best = Mathf.Min(best, separation - m.ClampTargetDistance(want) - reach);
                        break;
                    }
                    default:
                        best = Mathf.Min(best, separation - reach);
                        break;
                }
            }
            return best;
        }

        /// <summary>The largest distance-at-selection inside the band from which the attack still connects; NaN when none does.</summary>
        private float ContactBandTop(MorrowfangBranch b, Retreat r, bool stride, bool lead)
        {
            MorrowfangStep s = b.Steps[0];
            if (Shortfall(b, s, b.DistanceMin, r, stride, lead) > 0f) return float.NaN;
            float lo = b.DistanceMin, hi = b.DistanceMax;
            if (Shortfall(b, s, hi, r, stride, lead) <= 0f) return hi;
            for (int i = 0; i < 40 && hi - lo > 0.005f; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (Shortfall(b, s, mid, r, stride, lead) <= 0f) lo = mid; else hi = mid;
            }
            return lo;
        }

        private float BandShare(MorrowfangBranch b, Retreat r, bool stride, bool lead)
        {
            float top = ContactBandTop(b, r, stride, lead);
            if (float.IsNaN(top)) return 0f;
            float span = b.DistanceMax - b.DistanceMin;
            return span <= 0f ? 1f : Mathf.Clamp01((top - b.DistanceMin) / span);
        }

        private static List<MorrowfangBranch> RadialBranches()
        {
            List<MorrowfangBranch> list = new List<MorrowfangBranch>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++) if (RadiallyModelled(all[i].Steps[0])) list.Add(all[i]);
            return list;
        }

        private float MeanShare(Retreat r, bool stride, bool lead)
        {
            List<MorrowfangBranch> rows = RadialBranches();
            float total = 0f;
            for (int i = 0; i < rows.Count; i++) total += BandShare(rows[i], r, stride, lead);
            return rows.Count == 0 ? 0f : total / rows.Count;
        }

        // ------------------------------------------------------------------ the measurement

        [Test]
        public void TheKitCanReachAPlayerWhoIsLeaving()
        {
            List<MorrowfangBranch> rows = RadialBranches();
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4 the kiting exploit, as geometry. Player from Data/Weapons/attacks.json: run "
                + _player.baseMoveSpeed.ToString("0.00") + " m/s, roll " + _player.dodgeTravelMetres.ToString("0.00")
                + " m over " + _player.dodgeTravelEndSeconds.ToString("0.00") + " s on a "
                + _player.dodgeDurationSeconds.ToString("0.00") + " s period = "
                + (_player.dodgeTravelMetres / _player.dodgeDurationSeconds).ToString("0.000")
                + " m/s sustained, against the boss's authored " + MorrowfangTuning.BaseMoveSpeed.ToString("0.00") + " m/s.");
            sb.AppendLine();
            sb.AppendLine("Share of each branch's OWN authored distance band from which its first step can still make contact.");
            sb.AppendLine("BEFORE = the boss stands still for the whole wind-up and the leap aims where the player was.");
            sb.AppendLine("AFTER  = the tell stride and the leap's wind-up lead.");
            sb.AppendLine();
            sb.AppendLine("| branch | band m | stand (control) | one roll on the tell | chained rolls (the spam arm) | run |");
            sb.AppendLine("|---|---|---|---|---|---|");

            float beforeStand = 0f, afterStand = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                MorrowfangBranch b = rows[i];
                sb.Append("| ").Append(b.BranchId.Substring(b.BranchId.IndexOf('.') + 1))
                  .Append(" | ").Append(b.DistanceMin.ToString("0.0")).Append("-").Append(b.DistanceMax.ToString("0.0"))
                  .Append(" | ").Append(Cell(b, Retreat.Stand))
                  .Append(" | ").Append(Cell(b, Retreat.OneRollOnTheTell))
                  .Append(" | ").Append(Cell(b, Retreat.ChainedRolls))
                  .Append(" | ").Append(Cell(b, Retreat.Run))
                  .AppendLine(" |");
                beforeStand += BandShare(b, Retreat.Stand, false, false);
                afterStand += BandShare(b, Retreat.Stand, true, true);
            }

            float beforeSpam = MeanShare(Retreat.ChainedRolls, false, false);
            float afterSpam = MeanShare(Retreat.ChainedRolls, true, true);
            float beforeTell = MeanShare(Retreat.OneRollOnTheTell, false, false);
            float afterTell = MeanShare(Retreat.OneRollOnTheTell, true, true);
            sb.AppendLine();
            sb.AppendLine("| retreat policy | mean band share BEFORE | AFTER | delta |");
            sb.AppendLine("|---|---|---|---|");
            Row(sb, "stand (moves, and why: see assertion 1)", beforeStand / rows.Count, afterStand / rows.Count);
            Row(sb, "one roll on the tell", beforeTell, afterTell);
            Row(sb, "chained rolls", beforeSpam, afterSpam);
            Row(sb, "run", MeanShare(Retreat.Run, false, false), MeanShare(Retreat.Run, true, true));
            sb.AppendLine();
            sb.AppendLine("Arcs are excluded from every row: Dragging Circle and Chain Reversal sweep a chain about a");
            sb.AppendLine("centre frozen at selection, so a radial reach model would be a lie about them rather than a");
            sb.AppendLine("measurement of them. They are the two branches this fixture cannot speak for.");
            TestContext.Out.WriteLine(sb.ToString());

            // 1. THE CONTROL ARM: the branches this lane did not touch must not move, in ANY policy.
            //
            //    The obvious control - "a player who stands still must measure the same" - is FALSE, and saying so is
            //    more useful than a control that passes. A tell stride closes ground toward whoever is there, standing
            //    or not, so on the two branches whose authored band reaches further than their own geometry does
            //    (Broken Toll and the culmination) it widens the contact band against a stander too. Measured: the
            //    stand row moves 0.873 -> 0.892 and all of that is the culmination. That is the stride doing what it
            //    says, not the fixture drifting.
            //
            //    So the control is the branches that author NEITHER a stride NOR a lead. They share every other
            //    property with the ones that do - the same brain, the same bands, the same arithmetic in this file -
            //    and if any of their numbers move, the variable under test is not the variable being measured.
            int controls = 0;
            Retreat[] policies = { Retreat.Stand, Retreat.OneRollOnTheTell, Retreat.ChainedRolls, Retreat.Run };
            for (int i = 0; i < rows.Count; i++)
            {
                MorrowfangBranch b = rows[i];
                if (b.TellStride || b.Steps[0].Tracking.LeadsTargetByWindUpDrift) continue;
                controls++;
                for (int p = 0; p < policies.Length; p++)
                    Assert.AreEqual(BandShare(b, policies[p], false, false), BandShare(b, policies[p], true, true), 1e-4f,
                        b.BranchId + " authors neither a tell stride nor a leap lead, yet its contact band moved under "
                        + policies[p] + ": this fixture is measuring something other than the two changes it names");
            }
            Assert.GreaterOrEqual(controls, 2, "fewer than two untouched branches are left to act as a control arm");

            // 2. THE DEFECT, NAMED. The gap-closers exist to answer a player at range. Before, neither could make
            //    contact from ANY distance inside its own authored band against a sustained retreat.
            MorrowfangBranch pounce = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce);
            MorrowfangBranch twin = MorrowfangAttackTable.Find(MorrowfangIds.TwinPounce);
            // Not a knife-edge equality: H1 is reshaping the roll in the same wave and this reads the live attacks.json,
            // so the bar is "effectively could not reach" rather than "exactly zero". Measured at authoring: 0.000.
            Assert.Less(BandShare(pounce, Retreat.ChainedRolls, false, false), 0.10f,
                "the before-arm no longer reproduces the defect this lane was opened on (Chain Pounce could not reach a chained roller from anywhere inside its own band); the arm is broken, not the fight");
            Assert.Greater(BandShare(pounce, Retreat.ChainedRolls, true, true), 0.30f,
                "Chain Pounce still cannot reach a chained roller from a third of its own band");
            Assert.Greater(BandShare(twin, Retreat.ChainedRolls, true, true), 0.30f,
                "Twin Pounce still cannot reach a chained roller from a third of its own band");

            // 3. THE KIT AS A WHOLE. A mean share, published beside its distribution above, because a single branch
            //    could carry this on its own and that would not be the fix.
            //    Stated as an absolute gain in band share rather than a ratio: a ratio against a near-zero before-arm
            //    is unstable, and H1 is moving the roll this file reads in the same wave. Measured at authoring:
            //    0.212 -> 0.607, a gain of 0.394.
            Assert.Greater(afterSpam, beforeSpam + 0.20f,
                "the kit's reach against a chained roller gained less than 20 points of band share ("
                + beforeSpam.ToString("0.000") + " -> " + afterSpam.ToString("0.000") + ")");

            // 4. AND IT DID NOT DO IT BY MAKING THE ATTACKS UNDODGEABLE. A player who reads the tell and rolls once
            //    must still be measurably better off than a player who does nothing, branch by branch.
            for (int i = 0; i < rows.Count; i++)
            {
                MorrowfangBranch b = rows[i];
                float standing = BandShare(b, Retreat.Stand, true, true);
                float rolled = BandShare(b, Retreat.OneRollOnTheTell, true, true);
                Assert.LessOrEqual(rolled, standing + 1e-4f,
                    b.BranchId + ": rolling on the tell does not reduce the distances from which the attack connects, so the roll buys nothing against it");
            }
        }

        private string Cell(MorrowfangBranch b, Retreat r)
        {
            float before = BandShare(b, r, false, false);
            float after = BandShare(b, r, true, true);
            return (100f * before).ToString("0") + "% -> " + (100f * after).ToString("0") + "%";
        }

        private static void Row(StringBuilder sb, string label, float before, float after)
        {
            sb.AppendLine("| " + label + " | " + before.ToString("0.000") + " | " + after.ToString("0.000")
                + " | " + (after - before >= 0f ? "+" : "") + (after - before).ToString("0.000") + " |");
        }

        // ------------------------------------------------------------------ the tell stride's own rules

        [Test]
        public void TheStrideIsAuthoredOnlyWhereTheTellIsAStep()
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine();
            sb.AppendLine("| branch | tell s | stride | stop m | metres the boss gives away during its own wind-up |");
            sb.AppendLine("|---|---|---|---|---|");
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                float tell = b.Steps[0].TellSeconds;
                sb.AppendLine("| " + b.BranchId.Substring(b.BranchId.IndexOf('.') + 1)
                    + " | " + tell.ToString("0.00")
                    + " | " + (b.TellStride ? "yes" : "no")
                    + " | " + (b.TellStride ? b.TellStrideStopMetres.ToString("0.00") : "-")
                    + " | " + (b.TellStride ? "0.00 (it walks)" : (MorrowfangTuning.BaseMoveSpeed * tell).ToString("0.00")) + " |");

                // A stride that could close past its own band minimum would let the boss begin an attack from inside
                // the band it was selected for, which is a band that no longer means what it says.
                if (b.TellStride && b.DistanceMin > 0f)
                    Assert.AreEqual(b.DistanceMin, b.TellStrideStopMetres, 1e-4f,
                        b.BranchId + ": the stride's stop distance is not this branch's own distanceMin, so it can walk inside its own selection band");
                if (b.TellStride && b.DistanceMin <= 0f)
                    Assert.AreEqual(MorrowfangTuning.BodyRadius, b.TellStrideStopMetres, 1e-4f,
                        b.BranchId + ": a zero-floor band's stride must stop at the boss's own body radius, not at a picked number");

                // The stride is an approach. An attack that plants (the tolls), coils (the pounces) or is itself a
                // reposition (the arcs) must not walk, or the tell stops reading as the thing it is.
                MorrowfangMotionKind kind = b.Steps[0].Motion.Kind;
                if (b.TellStride)
                    Assert.IsTrue(kind == MorrowfangMotionKind.Lunge || kind == MorrowfangMotionKind.Rush,
                        b.BranchId + ": strides but its first step's motion is " + kind + "; only a lunge or a run is a tell that walks");
            }
            TestContext.Out.WriteLine(sb.ToString());

            // The whole argument rests on one comparison, so it is asserted rather than left in prose: the boss's own
            // authored move speed already exceeds the player's sustained roll-retreat. Nothing was made faster.
            float sustainedRoll = _player.dodgeTravelMetres / _player.dodgeDurationSeconds;
            TestContext.Out.WriteLine("sustained roll retreat " + sustainedRoll.ToString("0.000")
                + " m/s vs boss move speed " + MorrowfangTuning.BaseMoveSpeed.ToString("0.000")
                + " m/s (margin " + (MorrowfangTuning.BaseMoveSpeed - sustainedRoll).ToString("+0.000;-0.000") + " m/s); "
                + "run retreat " + _player.baseMoveSpeed.ToString("0.000") + " m/s, which the boss does NOT out-pace.");
            Assert.Less(MorrowfangTuning.BaseMoveSpeed, _player.baseMoveSpeed,
                "the boss now outruns a running player in a straight line, which is a different and worse problem than the one this lane opened on");
        }

        // ------------------------------------------------------------------ R-072: the 9 m dead zone

        /// <summary>
        /// R-072. THE GATE RUN FOUND A PLAYER STANDING AT 9 m TAKING ZERO ATTACKS IN FIFTEEN SECONDS, AT EVERY CAMERA
        /// YAW — and 9 m is `ArenaSceneRoot.thresholdRadius`, the arena's own fight-start distance, so it is the first
        /// place a real player stands.
        ///
        /// It is not a camera finding: the count was identical at all 24 yaws, so the sweep's own invariance held. It is
        /// geometry. At 9 m only two phase-one branches are legal at all and BOTH need forward runway (Chain Pounce
        /// 6.0 m, Shoulder Rush 8.0 m). Every attack and every Approach walks the boss toward the player, so the pair
        /// marches across the arena until the boss is pinned against the wall FACING OUTWARD — and then its forward
        /// runway is ~0, both branches reject on ArenaSpace, and the machine falls back to the phase default, which is
        /// Approach. <b>A boss with no runway walked further into the wall.</b>
        ///
        /// H-R3 R20, datamined, is the missing rule: movement acts are gated on arena space and a boss with no room
        /// picks a different act rather than walking into a wall. This fixture is the check that it now does.
        ///
        /// WHAT THIS IS NOT: it is not a fix by band-widening. The assertions below re-read the authored bands and
        /// runway requirements and would fail if either had been relaxed to paper over the dead zone.
        /// </summary>
        [Test]
        public void ABossWithNoRoomBacksOffInsteadOfWalkingFurtherIntoTheWall()
        {
            List<BranchDefinition> defs;
            PhaseDefinition p1, p2;
            BossDefinition boss = MorrowfangDataBuilder.BuildInMemory(out defs, out p1, out p2);
            try
            {
                List<string> problems = new List<string>();
                BossRuntime rt = boss.ToRuntime(problems);
                Assert.IsNotNull(rt, "the shipping boss did not build: " + string.Join(" | ", problems.ToArray()));
                PhaseRuntime phase = rt.Phases[0];

                // The bands this fixture's whole argument rests on, re-read rather than quoted.
                BranchRuntime pounce = rt.Branches[rt.FindBranchIndex(MorrowfangIds.ChainPounce)];
                BranchRuntime rush = rt.Branches[rt.FindBranchIndex(MorrowfangIds.ShoulderRush)];
                const float Stand = 9.0f;
                int legalByBand = 0;
                for (int k = 0; k < phase.PoolBranchIndices.Length; k++)
                {
                    BranchRuntime b = rt.Branches[phase.PoolBranchIndices[k]];
                    if (Stand >= b.DistanceMin && Stand <= b.DistanceMax) legalByBand++;
                }
                Assert.AreEqual(2, legalByBand, "the Phase One pool no longer has exactly two branches legal at 9 m; "
                    + "if a band was widened to fix the dead zone, this fixture is measuring the widening rather than the rule");
                Assert.Greater(pounce.RequiredRunwayForward, 0f, "Chain Pounce no longer reserves runway");
                Assert.Greater(rush.RequiredRunwayForward, 0f, "Shoulder Rush no longer reserves runway");

                StringBuilder sb = new StringBuilder(1024);
                sb.AppendLine();
                sb.AppendLine("EVIDENCE R-072 — the boss pinned at the arena wall, facing outward, player at "
                    + Stand.ToString("0.0") + " m beyond it.");
                sb.AppendLine();
                sb.AppendLine("| forward runway m | brain's goal | distance it names | verdict |");
                sb.AppendLine("|---|---|---|---|");

                float[] runways = { 0.0f, 2.0f, 5.5f, 7.9f, 8.0f, 12.0f };
                int recovered = 0;
                for (int i = 0; i < runways.Length; i++)
                {
                    SelectionSnapshot.Builder bld = SelectionSnapshot.Builder.Neutral(1000 + i);
                    bld.Distance = Stand;
                    bld.PlayerPosition = new Vector3(0f, 0f, Stand);
                    bld.FreeRunwayForward = runways[i];
                    bld.BossHealth = MorrowfangTuning.MaxHealth;
                    bld.BossHealthFraction = 1f;
                    bld.LastBranchIndex = -1;
                    bld.PrevBranchIndex = -1;
                    SelectionSnapshot snap = bld.ToSnapshot();

                    float target;
                    bool recover = BossBrain.TryRecoverArenaSpace(in snap, phase, rt.Branches, out target);
                    bool needsRoom = runways[i] < pounce.RequiredRunwayForward;
                    sb.AppendLine("| " + runways[i].ToString("0.0")
                        + " | " + (recover ? "Retreat" : "(space is not the obstacle)")
                        + " | " + (recover ? target.ToString("0.00") + " m" : "-")
                        + " | " + (recover == needsRoom ? "as authored" : "**WRONG**") + " |");

                    if (needsRoom)
                    {
                        // 1. THE RULE. With less room than the cheapest runway-needing branch reserves, the brain must
                        //    name a goal that MAKES room. Retreat moves the boss along -forward, and backing off by k
                        //    metres increases the forward ray-circle distance by exactly k, so this is the recovery.
                        Assert.IsTrue(recover, "at " + runways[i].ToString("0.0")
                            + " m of runway the brain does not try to recover arena space, so a boss pinned at the wall "
                            + "falls through to the phase default and walks further into it — the R-072 dead zone");
                        // 2. AND IT NAMES THE DERIVED DISTANCE: exactly the smallest deficit in the pool, never more.
                        Assert.Greater(target, Stand, "the recovery distance is not behind the boss, so it recovers nothing");
                        // Derived twice over: the SMALLEST deficit in the pool (Chain Pounce's, the cheaper of the two
                        // runway-needing branches), capped at the pool's own widest band so the boss can never back
                        // itself out of its own kit. Both terms are read from the shipping data on the line below.
                        float widest = 0f;
                        for (int k = 0; k < phase.PoolBranchIndices.Length; k++)
                        {
                            float m = rt.Branches[phase.PoolBranchIndices[k]].DistanceMax;
                            if (m > widest) widest = m;
                        }
                        float expected = Mathf.Min(Stand + (pounce.RequiredRunwayForward - runways[i]), widest);
                        Assert.AreEqual(expected, target, 1e-3f,
                            "the recovery distance is not the pool's own smallest runway deficit capped at its widest band; it is a picked number");
                        Assert.LessOrEqual(target, widest, "the boss would back itself past every band in its own kit");
                        recovered++;
                    }
                    else
                    {
                        // 3. AND IT DOES NOT FIRE WHEN THERE IS ROOM. A boss that backed off whenever it could not
                        //    select would be the R-040 freeze wearing a spacing rule's clothes.
                        Assert.IsFalse(recover, "the brain wants to recover arena space at " + runways[i].ToString("0.0")
                            + " m of runway, where the cheapest runway-needing branch already has its room");
                    }
                }
                sb.AppendLine();
                sb.AppendLine("The stride cannot re-create the deficit either: a branch that reserved runway at selection "
                    + "may spend only the SURPLUS during its tell (BossMotor.TickTellStride's allowance).");
                TestContext.Out.WriteLine(sb.ToString());
                Assert.Greater(recovered, 0, "no runway in the sweep was tight enough to exercise the recovery at all");
            }
            finally
            {
                for (int i = 0; i < defs.Count; i++) Object.DestroyImmediate(defs[i]);
                Object.DestroyImmediate(p1);
                Object.DestroyImmediate(p2);
                Object.DestroyImmediate(boss);
            }
        }

        // ------------------------------------------------------------------ R22: dodge by direction

        [Test]
        public void TheAttacksMeantToBeDodgedByDirectionStillTurnAlmostNotAtAll()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4 per-attack tracking budget (H-R3 R22: engine default 1.5 s / 20 deg; an attack");
            sb.AppendLine("meant to be dodged BY DIRECTION is authored to 0/0). All twenty authored steps:");
            sb.AppendLine();
            sb.AppendLine("| step | acquisition d/s | commitment d/s | lock lead s | steer window s | correction cap deg | lateral it buys at the far end |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            int zeroed = 0, total = 0;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int k = 0; k < all[i].Steps.Length; k++)
                {
                    MorrowfangStep s = all[i].Steps[k];
                    MorrowfangTracking t = s.Tracking;
                    total++;
                    float capped = t.MaxActiveCorrectionDegrees();
                    if (capped <= 0f) zeroed++;
                    float span = s.Motion.Kind == MorrowfangMotionKind.Rush ? s.Motion.DistanceMetres : ReachOf(s);
                    sb.AppendLine("| " + s.AttackId.Substring(s.AttackId.LastIndexOf('.') + 1)
                        + " | " + t.AcquisitionDegreesPerSecond.ToString("0")
                        + " | " + t.CommitmentDegreesPerSecond.ToString("0")
                        + " | " + t.LockLeadSecondsBeforeTellEnd.ToString("0.00")
                        + " | " + t.ActiveSteerSeconds.ToString("0.00")
                        + " | " + capped.ToString("0.0")
                        + " | " + (span * Mathf.Sin(capped * Mathf.Deg2Rad)).ToString("0.00") + " m |");

                    // R22, made falsifiable: whatever an attack CAN correct must stay under one roll of the player's
                    // authored travel, or the correction defeats the directional dodge it is supposed to leave open.
                    float lateral = span * Mathf.Sin(capped * Mathf.Deg2Rad);
                    Assert.Less(lateral, _player.dodgeTravelMetres,
                        s.AttackId + ": its active correction buys " + lateral.ToString("0.00")
                        + " m of lateral against a roll worth " + _player.dodgeTravelMetres.ToString("0.00")
                        + " m, so it can follow a player who dodged by direction");
                }
            }
            sb.AppendLine();
            sb.AppendLine(zeroed + " of " + total + " steps author zero active correction. The exceptions are the jaw");
            sb.AppendLine("snap (3 deg, §16.5 \"low tracking after the jaw begins forward motion\") and the two rushes");
            sb.AppendLine("(§16.5 \"steering is moderate during the first third\"), and both stay under the bound above.");
            TestContext.Out.WriteLine(sb.ToString());
            Assert.GreaterOrEqual(zeroed, 17, "fewer than 17 of the 20 authored steps commit to their direction; R22 says the default is commitment, not tracking");
        }
    }
}
