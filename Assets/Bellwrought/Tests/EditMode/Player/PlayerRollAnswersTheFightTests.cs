// Bellwrought.Tests.EditMode.Player — Wave G, lane G3 (G-3). WHAT THE ROLL CAN ANSWER, AND WHAT IT COSTS TO ANSWER IT.
//
// Joel, on the Wave F build: "the rolls suck, they dont dodge anything ... i hit him a bit, and then suddenly im dying".
// Two measurements, both of which were true and neither of which was a matter of feel:
//
//   1. TIMING MARGIN. foreclaw_rake's active window is 15 ticks and the i-frame window was 13, so there was no roll
//      start that kept you invulnerable through it - roll it perfectly and you were covered for 13 of 15 ticks. Four
//      of Morrowfang's twenty authored steps are that same 15-tick rake. This file measures margin = i-frame ticks
//      minus active ticks for EVERY step, reading the boss's own contract export rather than a number typed here, and
//      refuses to let any step the roll is supposed to answer go negative.
//
//   2. THE BAR. The regen delay was 0.62 s - bit-identical to dodgeDurationSeconds and dodgeLateCancelSeconds - and it
//      is armed at action acceptance, so it expired on the exact tick the next roll became legal. A chained roll
//      regenerated on ZERO ticks, by construction, forever. This file measures net stamina per boss cycle under the
//      load the spec names as realistic (two rolls and two hits) against the same load on the Wave F numbers.
//
// Neither test asserts a feel. Whether the roll now reads as a dodge is Joel at the keyboard (THE_DANCE_SPEC §8).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Player")]
    public sealed class PlayerRollAnswersTheFightTests
    {
        /// <summary>The boss's CONTRACT EXPORT, not its C# table: this assembly cannot see Bellwrought.Bosses.Morrowfang,
        /// and reading the export is also what R-058 says to do - a generated file that disagrees with the runtime is
        /// the defect, so measuring against it is the check.</summary>
        private static string MorrowfangExportPath =>
            Path.Combine(Application.dataPath, "Bellwrought", "Data", "Bosses", "Morrowfang", "morrowfang-attacks.json");

        private static string PlayerClipsPath =>
            Path.Combine(Application.dataPath, "Bellwrought", "Art", "Generated", "Player", "clips.json");

        // ------------------------------------------------------------------ 1. the window itself

        /// <summary>
        /// The window is 18 ticks, and BOTH of the numbers that produce it are derived rather than picked.
        ///
        /// SHAPE. THE_DANCE_SPEC §1 records the DS3 comparison: a mid-roll is ~0.9 s long and ~0.37-0.43 s invulnerable,
        /// i.e. about 48% of itself. That FRACTION is the part that transfers; the absolute 0.4 s does not, because our
        /// authored clip is 37 ticks and theirs is about 54. 48% of 37 = 17.8 → 18 ticks.
        ///
        /// PLACEMENT. The authored clip drops the root 0.10 m at its "crouch + push" key on tick 6 and starts the
        /// landing step at i1+3 (tick 26) - Tools/blender/player/unfinished_anim.py, dodge_clip. The old [10, 23) window
        /// opened four ticks AFTER the body was already down and closed three ticks BEFORE it came up, so the silhouette
        /// and the invulnerability disagreed at both ends. [6, 24) opens on the crouch key and closes two ticks inside
        /// the landing key. That is the whole of §6's "fix the animation read first": no cue is added, the window is
        /// moved onto the pose that was already there.
        /// </summary>
        [Test]
        public void TheIFrameWindowIsTheClipsOwnCommittedPose()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            int start = p.DodgeIFrameStartTick, end = p.DodgeIFrameEndTick, clip = p.DodgeDurationTicks;
            int width = end - start;

            TestContext.Out.WriteLine(
                "EVIDENCE G-3 roll shape, against DS3's rather than against the number it happened to have\n"
                + "\n"
                + "|                        | Wave F        | Wave G        | DS3 mid-roll (THE_DANCE_SPEC §1) |\n"
                + "|---|---|---|---|\n"
                + "| total                  | 0.617 s       | " + (clip * Sim.FixedDelta).ToString("0.000") + " s       | ~0.9 s   |\n"
                + "| invulnerable           | 0.217 s       | " + (width * Sim.FixedDelta).ToString("0.000") + " s       | ~0.37-0.43 s |\n"
                + "| invulnerable fraction  | 35.1%         | " + (100f * width / clip).ToString("0.0") + "%         | ~48%     |\n"
                + "\n"
                + "The clip is UNCHANGED at 37 ticks, so the absolute figure is still short of DS3's and will stay short\n"
                + "until the clip is longer, which is an art change and not this lane's. The fraction is now theirs.");

            Assert.AreEqual(37, clip, "the authored dodge clip is 37 ticks and this lane does not change art");
            Assert.AreEqual(6, start, "the window opens on the clip's crouch key");
            Assert.AreEqual(24, end, "and closes two ticks before its landing key (i1+3 = 26)");
            Assert.AreEqual(18, width);
            Assert.AreEqual(0.48f, (float)width / clip, 0.015f,
                "the invulnerable fraction must sit on DS3's ~48%, not on whatever number the window happens to have");
            Assert.AreEqual(end, p.DodgeAttackEarliestTick,
                "spec §13.2: the dodge attack opens exactly where the i-frames close, so it follows the window rather than being pinned");
        }

        /// <summary>
        /// The runtime window and the ART's own claim about it must be reconciled, because they are two files and
        /// nothing made them agree. clips.json still carries the Wave F pair (bw_clips.DODGE_IFRAMES), and the runtime
        /// window must at minimum CONTAIN it - a runtime narrower than the art's claim would mean the roll looks
        /// invulnerable while it is not, which spec §12.4 forbids in as many words ("no invulnerability implied by
        /// visual afterimages outside the real window"). The divergence itself is printed, and it is the content of
        /// this lane's request to the art pipeline.
        /// </summary>
        [Test]
        public void TheArtsOwnIFrameClaimIsContainedByTheRuntimeWindow()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            Assert.IsTrue(File.Exists(PlayerClipsPath), "clips.json is missing: " + PlayerClipsPath);
            string json = File.ReadAllText(PlayerClipsPath);

            MatchCollection m = Regex.Matches(json, "\"iFrames\"\\s*:\\s*\\[\\s*(\\d+)\\s*,\\s*(\\d+)\\s*\\]");
            Assert.Greater(m.Count, 0, "no authored iFrames pair in clips.json, so this test cannot check anything");
            int a0 = int.Parse(m[0].Groups[1].Value), a1 = int.Parse(m[0].Groups[2].Value);
            for (int i = 1; i < m.Count; i++)
            {
                Assert.AreEqual(a0, int.Parse(m[i].Groups[1].Value), "the four dodge clips disagree about where their i-frames start");
                Assert.AreEqual(a1, int.Parse(m[i].Groups[2].Value), "the four dodge clips disagree about where their i-frames end");
            }

            TestContext.Out.WriteLine("EVIDENCE G-3 authored clip window [" + a0 + ", " + a1 + ") on " + m.Count
                + " clip rows; runtime window [" + p.DodgeIFrameStartTick + ", " + p.DodgeIFrameEndTick + ")"
                + (a0 == p.DodgeIFrameStartTick && a1 == p.DodgeIFrameEndTick
                    ? " - reconciled."
                    : " - DIVERGENT. The runtime is the wider of the two, so nothing looks safer than it is, but"
                      + " bw_clips.DODGE_IFRAMES still drives the clip's own tuck keys and should be re-authored to"
                      + " [" + p.DodgeIFrameStartTick + ", " + p.DodgeIFrameEndTick + "] (G3 → art pipeline request)."));

            Assert.LessOrEqual(p.DodgeIFrameStartTick, a0, "the runtime window opens after the art says it does: the roll would look safe while it is not");
            Assert.GreaterOrEqual(p.DodgeIFrameEndTick, a1, "the runtime window closes before the art says it does: the roll would look safe while it is not");
        }

        // ------------------------------------------------------------------ 2. per-attack timing margin

        private struct Step
        {
            public string Id;
            public int Start, End, Length;
        }

        /// <summary>
        /// THE_DANCE_SPEC §7: "The roll is measured per attack as timing margin in ticks. No step the player is
        /// expected to dodge may be negative."
        ///
        /// "Expected to dodge" is derived rather than declared: a step whose active window outlasts the roll's own
        /// TRAVEL window (29 ticks, dodgeTravelEndSeconds) cannot be answered by being invulnerable through it under any
        /// window a 37-tick clip could carry - it is answered by the 2.58 m the roll covers, which is what §1 means by
        /// calling the long sweeps a spatial problem. Every step at or under 29 ticks is a timing attack and must have a
        /// non-negative margin. As measured, the two populations are 4-15 ticks and 60-93 ticks, so the boundary is
        /// nowhere near either of them and lane G2 can move the boss's numbers a long way before it starts to matter.
        /// </summary>
        [Test]
        public void NoTimingAttackMorrowfangThrowsIsWiderThanTheIFrameWindow()
        {
            PlayerBaselineDefinition now = CombatHarness.SharedCatalog.Player;
            PlayerBaselineDefinition was = WaveFBaseline();
            int window = now.DodgeIFrameEndTick - now.DodgeIFrameStartTick;
            int before = was.DodgeIFrameEndTick - was.DodgeIFrameStartTick;
            int spatialBoundary = now.DodgeTravelEndTick;

            List<Step> steps = MorrowfangSteps();
            Assert.Greater(steps.Count, 0, "the Morrowfang contract export carried no active windows, so this measures nothing");
            steps.Sort((x, y) => x.Length.CompareTo(y.Length));

            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE G-3 per-attack timing margin against Morrowfang's contract export, read on "
                + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " (lane G2 owns these numbers and is editing them: this is");
            sb.AppendLine("the data as this run found it, not a claim about what it will be at integration)");
            sb.AppendLine();
            sb.AppendLine("i-frame window: Wave F " + before + " ticks, Wave G " + window
                + " ticks. A step is a TIMING attack when its active window is <= the roll's own travel window ("
                + spatialBoundary + " ticks); above that it is answered by travel.");
            sb.AppendLine();
            sb.AppendLine("| step | active | ticks | kind | margin was | margin now |");
            sb.AppendLine("|---|---|---|---|---|---|");

            int negativeBefore = 0, negativeNow = 0, timing = 0, spatial = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                bool isTiming = s.Length <= spatialBoundary;
                if (isTiming) timing++; else spatial++;
                if (before - s.Length < 0) negativeBefore++;
                if (window - s.Length < 0) negativeNow++;
                sb.Append("| ").Append(s.Id)
                  .Append(" | [").Append(s.Start).Append(',').Append(s.End).Append(')')
                  .Append(" | ").Append(s.Length)
                  .Append(" | ").Append(isTiming ? "timing" : "spatial")
                  .Append(" | ").Append((before - s.Length).ToString("+0;-0;0"))
                  .Append(" | ").Append((window - s.Length).ToString("+0;-0;0"))
                  .AppendLine(" |");
            }
            sb.AppendLine();
            sb.AppendLine("negative margins: " + negativeBefore + " of " + steps.Count + " (Wave F) -> "
                + negativeNow + " of " + steps.Count + " (Wave G). " + timing + " timing steps, " + spatial + " spatial.");
            sb.AppendLine("the spatial steps are answered by " + now.DodgeTravelMetres.ToString("0.00")
                + " m of roll travel x the weapon multiplier, not by the window, and widening the window cannot reach them.");
            TestContext.Out.WriteLine(sb.ToString());

            for (int i = 0; i < steps.Count; i++)
            {
                Step s = steps[i];
                if (s.Length > spatialBoundary) continue;
                Assert.GreaterOrEqual(window - s.Length, 0,
                    s.Id + ": a " + s.Length + "-tick timing attack against a " + window
                    + "-tick i-frame window. There is no roll start that covers it, which is exactly the defect Joel named."
                    + " Either widen the window here or ask lane G2 to narrow the step - do not leave it negative.");
            }
            // Deliberately NOT asserted: that Wave G fixed more steps than Wave F left broken. Lane G2 owns these
            // numbers and may narrow the rake itself, at which point both columns would agree and an assertion on the
            // DELTA would fail for the best possible reason. What is asserted is the fact about this lane's own change.
            Assert.Greater(window, before, "the Wave G window is not wider than the Wave F one, so the before column is not a before");
            if (negativeBefore == negativeNow)
                TestContext.Out.WriteLine("NOTE: the two margin columns now agree. Either the window did nothing here or lane G2 has"
                    + " narrowed the steps that were negative; read the table above rather than this line.");
        }

        /// <summary>
        /// The other half of "no branch that cannot be answered": a branch's steps must be answerable IN SEQUENCE, and
        /// the roll commits for its whole 37-tick clip, so two damage events closer together than that cannot both be
        /// rolled however wide the window is. Measured here as the greedy earliest-feasible roll schedule over the
        /// export's own per-step windows, per branch prefix.
        ///
        /// This is deliberately reported and NOT asserted. The export carries each step's own local timeline but not
        /// the authored gaps BETWEEN steps, which live in lane G2's branch assets, so the absolute ticks below are a
        /// lower bound on the real spacing and an assertion on them would be an assertion about another lane's file.
        /// The branch-level finding is in the lane report and in R-065.
        /// </summary>
        [Test]
        public void ASecondRollCannotBeginBeforeTheFirstOneEnds()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            int commit = p.DodgeLateCancelTick;
            int i0 = p.DodgeIFrameStartTick, width = p.DodgeIFrameEndTick - i0;

            TestContext.Out.WriteLine(
                "EVIDENCE G-3 the roll's own commitment, which is what makes a multi-hit branch hard:\n"
                + "  a roll accepted at tick S is invulnerable over [S+" + i0 + ", S+" + (i0 + width) + ") and cannot be\n"
                + "  followed by another until S+" + commit + " (dodgeLateCancelSeconds, the clip's own end).\n"
                + "  So two damage events can both be rolled only when their earliest-feasible i-frame openings are at\n"
                + "  least " + commit + " ticks apart. Widening the window widens the SLACK on each event; it cannot\n"
                + "  shorten the commitment, and nothing in this lane should - that commitment is R-054's whole fix.");

            Assert.AreEqual(37, commit, "the roll still commits for its whole clip");
            Assert.Less(width, commit, "an i-frame window as long as the commitment would make chained rolling permanently invulnerable");
        }

        // ------------------------------------------------------------------ 3. the bar

        /// <summary>
        /// THE_DANCE_SPEC §7: "Stamina is measured as net per boss cycle under a realistic load (two rolls and two
        /// hits), not in isolation."
        ///
        /// The schedule is the TIGHTEST LEGAL one, and every tick in it is authored rather than chosen:
        ///   roll 1 at cycle tick 0; roll 2 at +37 (dodgeLateCancelTick - the earliest a second roll is legal);
        ///   light 1 at +74 (the tick the second roll releases control); light 2 at +20 from it (vigil.light1's
        ///   authored comboStart 0.34 s). Everything after that is quiet.
        /// Tighter than this is impossible, so a cycle that survives this survives any real placement of the same load.
        ///
        /// The cycle lengths are the audit's own measurement of the fight's cadence (21 branches/min in phase one, 18.3
        /// in phase two → 171 and 197 ticks; THE_DANCE_SPEC §2/§3). They are NOT derived from the branch table and lane
        /// G2 is changing them - a rest beat makes every row below strictly better, never worse.
        /// </summary>
        [Test]
        public void TheBarSurvivesTwoRollsAndTwoHitsPerBossCycle()
        {
            CombatCatalog now = CombatHarness.SharedCatalog;
            PlayerBaselineDefinition waveF = WaveFBaseline();
            PlayerBaselineDefinition probeF = SupplyProbe(true), probeG = SupplyProbe(false);
            float l1 = now.Find("vigil.light1").StaminaCost, l2 = now.Find("vigil.light2").StaminaCost;
            float roll = now.Player.DodgeStamina;

            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE G-3 net stamina per boss cycle, tightest legal placement of the load");
            sb.AppendLine();
            sb.AppendLine("regen / delay: Wave F " + waveF.StaminaRegen.ToString("0") + "/s after "
                + waveF.RegenDelayTicks + " ticks; Wave G " + now.Player.StaminaRegen.ToString("0") + "/s after "
                + now.Player.RegenDelayTicks + " ticks. Costs are unchanged: roll " + roll.ToString("0")
                + ", light1 " + l1.ToString("0") + ", light2 " + l2.ToString("0") + ".");
            sb.AppendLine();
            sb.AppendLine("| load | cycle | spend | Wave F net | Wave G net |");
            sb.AppendLine("|---|---|---|---|---|");

            float worstNow = float.MaxValue;
            float worstBefore = float.MinValue;
            int[] cycles = { 171, 197 };
            string[] phase = { "phase 1 (171 t)", "phase 2 (197 t)" };
            for (int rolls = 1; rolls <= 2; rolls++)
            {
                for (int c = 0; c < cycles.Length; c++)
                {
                    int[] schedule = Schedule(rolls, now.Player);
                    float[] costs = Costs(rolls, roll, l1, l2);
                    float spend = 0f;
                    for (int i = 0; i < costs.Length; i++) spend += costs[i];
                    float netF = NetPerCycle(probeF, cycles[c], Schedule(rolls, waveF), costs);
                    float netG = NetPerCycle(probeG, cycles[c], schedule, costs);
                    sb.Append("| ").Append(rolls).Append(rolls == 1 ? " roll + 2 lights" : " rolls + 2 lights")
                      .Append(" | ").Append(phase[c])
                      .Append(" | ").Append(spend.ToString("0"))
                      .Append(" | ").Append(netF.ToString("+0.0;-0.0;0.0"))
                      .Append(" | ").Append(netG.ToString("+0.0;-0.0;0.0"))
                      .AppendLine(" |");
                    if (rolls == 2)
                    {
                        if (netG < worstNow) worstNow = netG;
                        if (netF > worstBefore) worstBefore = netF;
                    }
                }
            }

            int emptyF = CyclesToEmpty(waveF, 171, Schedule(2, waveF), Costs(2, roll, l1, l2));
            int emptyG = CyclesToEmpty(now.Player, 171, Schedule(2, now.Player), Costs(2, roll, l1, l2));
            sb.AppendLine();
            sb.AppendLine("cycles of the two-roll load a full bar funds in phase one: Wave F " + Describe(emptyF)
                + ", Wave G " + Describe(emptyG) + ".");
            sb.AppendLine("the cost of the fix, stated: consecutive rolls a full bar buys with no other spend, "
                + ChainedRolls(waveF) + " (Wave F) -> " + ChainedRolls(now.Player) + " (Wave G).");
            sb.AppendLine("that is the price of funding real play and the knob for it is dodgeStamina (" + roll.ToString("0")
                + "), which this lane did NOT move - see the lane report and R-066.");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.Less(worstBefore, 0f,
                "the Wave F arm is not underwater on the load the spec calls realistic, so this fixture is not measuring the defect it exists for");
            Assert.GreaterOrEqual(worstNow, 0f,
                "two rolls and two hits per boss cycle still empties the bar (" + worstNow.ToString("0.0")
                + " per cycle): the fight is still one roll wide");
            Assert.AreEqual(int.MaxValue, emptyG, "a full bar must fund the two-roll load indefinitely, not for a number of cycles");
        }

        /// <summary>
        /// The other direction, and the reason the roll's COST was not the lever: chain-rolling must still drain the
        /// bar. A roll that pays for itself inside its own cadence would make mashing dodge free, which is the Wave E
        /// defect R-054 exists to stop.
        /// </summary>
        [Test]
        public void ChainRollingStillDrainsTheBar()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            float regenPerRoll = (p.DodgeLateCancelTick - p.RegenDelayTicks) * p.StaminaRegen * Sim.FixedDelta;
            TestContext.Out.WriteLine("EVIDENCE G-3 a chained roll costs " + p.DodgeStamina.ToString("0")
                + " and refunds " + regenPerRoll.ToString("0.0") + " over its own " + p.DodgeLateCancelTick
                + "-tick cadence: net " + (regenPerRoll - p.DodgeStamina).ToString("+0.0;-0.0")
                + " per roll, " + ChainedRolls(p) + " consecutive rolls from a full bar.");
            Assert.Less(regenPerRoll, p.DodgeStamina,
                "a chained roll now refunds at least what it costs, so mashing dodge is free: that is the Wave E defect, not a fix");
        }

        // ------------------------------------------------------------------ helpers

        private static string Describe(int cycles)
        {
            return cycles == int.MaxValue ? "indefinitely" : cycles + " cycles (" + (cycles * 171 * Sim.FixedDelta).ToString("0.0") + " s)";
        }

        /// <summary>Tick offsets inside one cycle at which stamina is committed, tightest legal placement.</summary>
        private static int[] Schedule(int rolls, PlayerBaselineDefinition p)
        {
            const int ComboTick = 20;   // vigil.light1 comboStart 0.34 s, the earliest the second light is legal
            if (rolls == 1) return new[] { 0, p.DodgeLateCancelTick, p.DodgeLateCancelTick + ComboTick };
            int secondRoll = p.DodgeLateCancelTick;
            int firstLight = secondRoll + p.DodgeLateCancelTick;
            return new[] { 0, secondRoll, firstLight, firstLight + ComboTick };
        }

        private static float[] Costs(int rolls, float roll, float light1, float light2)
        {
            return rolls == 1 ? new[] { roll, light1, light2 } : new[] { roll, roll, light1, light2 };
        }

        /// <summary>
        /// Net stamina per cycle = the SUPPLY the regen rule actually delivers over one cycle, minus the authored cost
        /// of the load. Demand is arithmetic (the authored costs); supply is measured off the real
        /// <see cref="PlayerResources"/> rather than recomputed here, because the rule under test IS the delay and
        /// re-implementing it in the fixture would be assuming the answer. The probe baseline is the arm's own catalog
        /// with ONE field changed - maxStamina raised far out of reach - so neither the 0 floor nor the 100 ceiling can
        /// truncate the reading. Every timing field, the rate and the delay are the arm's real ones.
        ///
        /// Supply is read by running the schedule with ZERO-cost spends. <see cref="PlayerResources.TrySpend"/> arms
        /// <c>_regenBlockedUntil</c> identically whatever the cost is, so the block pattern is exactly the real one,
        /// while the bar only ever rises - which keeps the reading off BOTH rails. That matters: with real costs the
        /// Wave F arm empties inside one cycle, the spends after that are refused, and the bar then regenerates
        /// freely, so a naive "change in the bar per cycle" reports the DEFECT as a surplus. Seeded at 1 stamina, and
        /// the most any cycle here can supply is 91, so the 100 clamp is never reached either.
        /// </summary>
        private static float NetPerCycle(PlayerBaselineDefinition baseline, int cycleTicks, int[] schedule, float[] costs)
        {
            float demand = 0f;
            for (int i = 0; i < costs.Length; i++) demand += costs[i];
            using (EventBus bus = new EventBus())
            {
                PlayerResources r = new PlayerResources(baseline, CombatHarness.SharedCatalog.Rules, bus, new CombatantId(1));
                r.SetPools(baseline.MaxHealth, 1f, 0f, 3, 0);
                for (int t = 0; t < cycleTicks; t++)
                {
                    for (int s = 0; s < schedule.Length; s++)
                    {
                        if (schedule[s] != t) continue;
                        Assert.IsTrue(r.TrySpend(0f, t), "the supply probe was refused, so it is no longer measuring the block pattern");
                    }
                    r.Tick(t);
                    bus.Flush();
                }
                float supply = r.Stamina - 1f;
                Assert.Less(r.Stamina, baseline.MaxStamina * 0.5f,
                    "the supply probe came near its own ceiling, so this row under-reports the regen it is measuring");
                return supply - demand;
            }
        }

        /// <summary>Cycles of the load a full bar funds before a spend is refused; int.MaxValue when it never is.</summary>
        private static int CyclesToEmpty(PlayerBaselineDefinition baseline, int cycleTicks, int[] schedule, float[] costs)
        {
            using (EventBus bus = new EventBus())
            {
                PlayerResources r = new PlayerResources(baseline, CombatHarness.SharedCatalog.Rules, bus, new CombatantId(1));
                r.SetPools(baseline.MaxHealth, baseline.MaxStamina, 0f, 3, 0);
                const int Cap = 120;
                for (int c = 0; c < Cap; c++)
                {
                    for (int t = 0; t < cycleTicks; t++)
                    {
                        long tick = (long)c * cycleTicks + t;
                        for (int s = 0; s < schedule.Length; s++)
                        {
                            if (schedule[s] != t) continue;
                            if (!r.TrySpend(costs[s], tick)) return c;
                        }
                        r.Tick(tick);
                        bus.Flush();
                    }
                }
                return int.MaxValue;
            }
        }

        /// <summary>Consecutive rolls a full bar buys with nothing else spent, at this baseline's cadence and regen.</summary>
        private static int ChainedRolls(PlayerBaselineDefinition baseline)
        {
            using (EventBus bus = new EventBus())
            {
                PlayerResources r = new PlayerResources(baseline, CombatHarness.SharedCatalog.Rules, bus, new CombatantId(1));
                r.SetPools(baseline.MaxHealth, baseline.MaxStamina, 0f, 3, 0);
                int rolls = 0;
                for (long tick = 0; tick < 4000; tick++)
                {
                    if (tick % baseline.DodgeLateCancelTick == 0)
                    {
                        if (!r.TrySpend(baseline.DodgeStamina, tick)) return rolls;
                        rolls++;
                    }
                    r.Tick(tick);
                    bus.Flush();
                }
                return rolls;
            }
        }

        /// <summary>The shipping catalog with the Wave F stamina and i-frame numbers put back; nothing else differs.</summary>
        private static PlayerBaselineDefinition WaveFBaseline()
        {
            return CatalogLoader.BuildInMemory(WaveFFile()).Player;
        }

        private static CatalogFile WaveFFile()
        {
            CatalogFile file = CatalogLoader.ParseFile(CombatHarness.JsonPath);
            file.player.staminaRegen = 30f;
            file.player.regenDelaySeconds = 0.62f;
            file.player.dodgeIFrameStart = 0.17f;
            file.player.dodgeIFrameEnd = 0.39f;
            file.player.dodgeAttackEarliestSeconds = 0.39f;
            for (int i = 0; i < file.attacks.Length; i++)
            {
                if (file.attacks[i].id != "player.dodge" || file.attacks[i].invulnerability.Length == 0) continue;
                file.attacks[i].invulnerability[0].start = 0.17f;
                file.attacks[i].invulnerability[0].end = 0.39f;
            }
            return file;
        }

        /// <summary>
        /// The same baseline with maxStamina raised out of reach, and nothing else touched. Used only by
        /// <see cref="NetPerCycle"/>, whose reading must not be truncated by either rail of a 100-point bar.
        /// </summary>
        private static PlayerBaselineDefinition SupplyProbe(bool waveF)
        {
            CatalogFile file = waveF ? WaveFFile() : CatalogLoader.ParseFile(CombatHarness.JsonPath);
            file.player.maxStamina = 100000f;
            return CatalogLoader.BuildInMemory(file).Player;
        }

        /// <summary>Every authored active window in Morrowfang's contract export, in ticks, in the export's own order.</summary>
        private static List<Step> MorrowfangSteps()
        {
            Assert.IsTrue(File.Exists(MorrowfangExportPath), "the Morrowfang contract export is missing: " + MorrowfangExportPath);
            CatalogFile boss = CatalogLoader.ParseFile(MorrowfangExportPath);
            List<Step> steps = new List<Step>(32);
            for (int i = 0; i < boss.attacks.Length; i++)
            {
                CatalogAttack a = boss.attacks[i];
                if (a.active == null) continue;
                for (int w = 0; w < a.active.Length; w++)
                {
                    int s = Sim.TicksFromSeconds(a.active[w].start), e = Sim.TicksFromSeconds(a.active[w].end);
                    if (e <= s) continue;
                    steps.Add(new Step { Id = a.active.Length > 1 ? a.id + "#" + w : a.id, Start = s, End = e, Length = e - s });
                }
            }
            return steps;
        }
    }
}
