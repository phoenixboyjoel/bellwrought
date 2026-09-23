// Bellwrought.Tests.EditMode.Player — Wave G (G-3), REDONE BY WAVE H (H1). WHAT THE ROLL ANSWERS AND WHAT IT COSTS.
//
// H1 changed both halves of this file and one of them reverses Wave G:
//
//   * THE WINDOW starts on tick 0 now, and its width is derived from DS3's 16-tick naked TAIL rather than from a
//     fraction of the clip. SOULSLIKE_SPEC §2.1 rules the animation read - the authority Wave G used to place the
//     window on the clip's crouch key - the wrong authority: in DS3 the indication that the i-frames have started is
//     that you pressed the button.
//   * THE BAR's regen delay went UP, 0.25 s -> 0.6333 s, and Wave G's own model of "solvent per boss cycle" is what
//     forced it down. That model demanded net >= 0 on two rolls AND TWO LIGHTS per 171-tick cycle, which is 47 damage
//     every 2.85 s = 989 dmg/min = a 1.19-minute clear: 2.1x faster than the fastest clear the design authors
//     (MASTER_PROMPT 2.5-4.5 min). The sustainable load is two rolls and ONE light - 463 dmg/min, a 2.55-minute clear,
//     the fast end of the authored band and within 0.1% of the measured never-roll arm. That is the load this file now
//     requires to be solvent; two lights is a BURST, required to be affordable from a full bar but not sustainable.
//     Docs/WaveH/H1_ROLL.md §2 carries the working.
//
// Wave G's own two findings, kept because they are still the reason this file exists:
//
//   1. TIMING MARGIN. foreclaw_rake's active window is 15 ticks and the i-frame window was 13, so there was no roll
//      start that kept you invulnerable through it. Four of Morrowfang's twenty authored steps are that same rake.
//      This file measures margin = i-frame ticks minus active ticks for EVERY step, reading the boss's own contract
//      export rather than a number typed here, and refuses to let any step the roll must answer go negative.
//
//   2. THE BAR. Wave F's regen delay was 0.62 s - bit-identical to dodgeDurationSeconds AND to
//      dodgeLateCancelSeconds - and it is armed at acceptance, so it expired on the exact tick the next roll became
//      legal. Wave G fixed that by shortening it to 0.25 s. H1 keeps the bug fixed and reverses the direction: the
//      delay is 38 ticks, one tick PAST the roll period, so a chained roll refunds zero by design rather than by
//      coincidence, and no field can be mistaken for another.
//
// WAVE J (J1) MOVED THE PERIOD, and everything in this file that was "37" follows it. Joel played Wave H and said
// "The rolls dont feel great still. I want to really ROLL", which is about the body, not the window - so the clip was
// rewritten as an actual revolution and given DS3's own 42-tick period to do it in. Holding H1's 16-tick tail against
// that period gives 26 i-frames, which is DS3's own count. The five extra ticks are paid entirely inside the
// invulnerable window, so the roll takes no more risk than it did; it only delays the next action by five ticks, and
// it sustains 0.793x a run when chained where it used to sustain 0.900x. The regen delay followed the period by H1's
// own rule, 38 -> 43 ticks. Docs/WaveJ/J1_ROLL.md carries the working.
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
        /// The window is [0, 26), and both halves of it are derived rather than picked.
        ///
        /// PLACEMENT is not a choice any more. DS3's roll is invulnerable on frame 0 - wikidot's combat-mechanics table,
        /// headed `Action (60 FPS)`, gives Fast and Med Roll as 0-26 - and SOULSLIKE_SPEC §2.1 rules that the authority
        /// over the animation read Wave G used. "Get the 'starts at 0' part wrong and every dodge in the game feels like
        /// a lie" (RESEARCH_frame_data §10.1). Under Wave G the first six ticks of every roll were committed and
        /// unprotected, after the player had pressed the defensive button.
        ///
        /// WIDTH comes from the TAIL. DS3 is a 42-tick period with 26 invulnerable and a 16-tick (267 ms) naked tail,
        /// and the tail is a reaction-time quantity: 267 ms is inside human reaction, so you cannot react your way out
        /// of a roll you threw away, which is the whole mechanism that punishes panic-rolling (RESEARCH_frame_data
        /// §10.2). A reaction-time window does not scale with animation length, so the tail crosses at its ABSOLUTE
        /// value and the count falls out of the period. Wave H had a 37-tick period and got 37 - 16 = 21. Wave J moved
        /// the period to DS3's own 42 - for the BODY, see the file header - and the same rule now gives 42 - 16 = 26,
        /// which is DS3's own count. The derivation did not change; the period it is applied to did, and it landed the
        /// answer on the source instead of near it.
        /// </summary>
        [Test]
        public void TheIFrameWindowStartsOnTickZeroAndKeepsDS3sTail()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            int start = p.DodgeIFrameStartTick, end = p.DodgeIFrameEndTick, clip = p.DodgeDurationTicks;
            int width = end - start;

            TestContext.Out.WriteLine(
                "EVIDENCE H1 roll shape, against DS3's own three numbers\n"
                + "\n"
                + "|                        | Wave F | Wave G | Wave H | Wave J | DS3 fast/med roll |\n"
                + "|---|---|---|---|---|---|\n"
                + "| period, ticks          | 37     | 37     | 37     | " + clip + " | 42 |\n"
                + "| i-frames START on tick | 10     | 6      | 0      | " + start + " | 0 |\n"
                + "| i-frames, ticks        | 13     | 18     | 21     | " + width + " | 26 |\n"
                + "| naked tail, ticks      | 14     | 13     | 16     | " + (clip - end) + " | 16 |\n"
                + "| naked tail, seconds    | 0.233  | 0.217  | 0.267  | " + ((clip - end) * Sim.FixedDelta).ToString("0.000") + " | 0.267 |\n"
                + "| invulnerable share     | 35.1%  | 48.6%  | 56.8%  | " + (100f * width / clip).ToString("0.0") + "% | 61.9% |\n"
                + "\n"
                + "All four of DS3's numbers now match. The TAIL is the invariant every wave derived from; Wave J moved\n"
                + "the PERIOD to DS3's own, so the count the rule produces is DS3's own too rather than near it.");

            Assert.AreEqual(42, clip, "J1: the roll's period is DS3's 42 ticks. The clip must be rebuilt to match (expectedClipLength 0.70)");
            Assert.AreEqual(0, start, "SOULSLIKE_SPEC §10.4: the roll is invulnerable from the tick it begins");
            Assert.AreEqual(16, clip - end, "the naked tail must be DS3's 16 ticks; the i-frame count is derived from it");
            Assert.AreEqual(26, width, "and with DS3's period under DS3's tail, the count is DS3's too");
            Assert.AreEqual(end, p.DodgeAttackEarliestTick,
                "spec §13.2: the dodge attack opens exactly where the i-frames close, so it follows the window rather than being pinned");
        }

        /// <summary>
        /// The runtime window and the ART's own claim about it, reconciled the way Wave H's reading requires.
        ///
        /// Wave G asserted CONTAINMENT in both directions: the runtime had to open no later and close no earlier than
        /// bw_clips.DODGE_IFRAMES. H1 keeps the opening half and DROPS the closing half, on purpose and with a reason
        /// rather than for convenience. The opening half still matters and is now satisfied unconditionally - a window
        /// that opens on tick 0 can never open after the body has visibly tucked, so nothing can ever LOOK safe before
        /// it is. The closing half was the animation read in another form, and the naked tail is precisely a stretch
        /// where the body is still visibly rolling and is not protected: that is what the tail is FOR (DS3's roll runs
        /// to tick 42-50 with its i-frames ending at 26). Requiring the runtime to cover the clip's tuck to its last
        /// frame would forbid having a tail at all.
        /// </summary>
        [Test]
        public void TheRuntimeWindowNeverOpensAfterTheArtLooksSafe()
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

            TestContext.Out.WriteLine("EVIDENCE H1 authored clip window [" + a0 + ", " + a1 + ") on " + m.Count
                + " clip rows; runtime window [" + p.DodgeIFrameStartTick + ", " + p.DodgeIFrameEndTick + "). The clip's"
                + " tuck outlasts the runtime window by " + Math.Max(0, a1 - p.DodgeIFrameEndTick) + " ticks, which is"
                + " the naked tail showing: the body is still rolling and is no longer protected. The art request that"
                + " remains is the START key - bw_clips.DODGE_IFRAMES still begins the tuck at " + a0 + ", and a roll"
                + " invulnerable from tick 0 wants its silhouette to commit sooner (H1 → art pipeline).");

            Assert.LessOrEqual(p.DodgeIFrameStartTick, a0,
                "the runtime window opens AFTER the art already looks tucked: the roll would look safe while it is not");
            Assert.Less(p.DodgeIFrameEndTick, p.DodgeDurationTicks,
                "the runtime window covers the whole clip, so there is no naked tail left for the art to show");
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
            PlayerBaselineDefinition was = PreviousBaseline();
            int window = now.DodgeIFrameEndTick - now.DodgeIFrameStartTick;
            int before = was.DodgeIFrameEndTick - was.DodgeIFrameStartTick;
            int spatialBoundary = now.DodgeTravelEndTick;

            List<Step> steps = MorrowfangSteps();
            Assert.Greater(steps.Count, 0, "the Morrowfang contract export carried no active windows, so this measures nothing");
            steps.Sort((x, y) => x.Length.CompareTo(y.Length));

            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H1 per-attack timing margin against Morrowfang's contract export, read on "
                + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " (lane G2 owns these numbers and is editing them: this is");
            sb.AppendLine("the data as this run found it, not a claim about what it will be at integration)");
            sb.AppendLine();
            sb.AppendLine("i-frame window: Wave G " + before + " ticks, Wave H " + window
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
            sb.AppendLine("negative margins: " + negativeBefore + " of " + steps.Count + " (Wave G) -> "
                + negativeNow + " of " + steps.Count + " (Wave H). " + timing + " timing steps, " + spatial + " spatial.");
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
            // Deliberately NOT asserted: that Wave H fixed more steps than Wave G left broken. Lane H5 owns these
            // numbers and may narrow the rake itself, at which point both columns would agree and an assertion on the
            // DELTA would fail for the best possible reason. What is asserted is the fact about this lane's own change.
            Assert.Greater(window, before, "the Wave H window is not wider than the Wave G one, so the before column is not a before");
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
                "EVIDENCE H1 the roll's own commitment, which is what makes a multi-hit branch hard:\n"
                + "  a roll accepted at tick S is invulnerable over [S+" + i0 + ", S+" + (i0 + width) + ") and cannot be\n"
                + "  followed by another until S+" + commit + " (dodgeLateCancelSeconds, the clip's own end).\n"
                + "  So two damage events can both be rolled only when their earliest-feasible i-frame openings are at\n"
                + "  least " + commit + " ticks apart. Widening the window widens the SLACK on each event; it cannot\n"
                + "  shorten the commitment, and nothing in this lane should - that commitment is R-054's whole fix.");

            Assert.AreEqual(42, commit, "the roll still commits for its whole clip, which is now DS3's own 42 ticks");
            Assert.Less(width, commit, "an i-frame window as long as the commitment would make chained rolling permanently invulnerable");
        }

        // ------------------------------------------------------------------ 3. the bar

        /// <summary>
        /// THE MODEL, REDONE (SOULSLIKE_SPEC §2.2, and this is partly undoing Wave G's own change).
        ///
        /// Wave G measured "net per boss cycle under a realistic load" and named the load two rolls and TWO lights. It
        /// then required that load to be net-positive, and the only way to fund four spends inside a 171-tick cycle is
        /// a regen delay short enough to expire between them - which is how the delay ended at 15 ticks against DS3's
        /// 42, and why chained rolling has been refunding most of its own cost ever since.
        ///
        /// The load was wrong, and it is arithmetic rather than opinion. vigil.light1 is 22 damage. Two lights per
        /// 171-tick cycle is 47 damage every 2.85 s = 989 dmg/min, which clears Morrowfang's 1,180 HP in 1.19 minutes -
        /// 2.1x faster than the fastest clear MASTER_PROMPT:2352 authors (2.5-4.5 min). ONE light per cycle is 463
        /// dmg/min and a 2.55-minute clear: the fast end of the authored band, and within 0.1% of the never-roll arm
        /// Wave G measured in PlayMode (463.7). So:
        ///
        ///   SUSTAIN = 2 rolls + 1 light per cycle. This is the authored clear rate and it must be net >= 0.
        ///   BURST   = 2 rolls + 2 lights per cycle. This must be AFFORDABLE from a full bar for several cycles and
        ///             must NOT be sustainable, or the 1.19-minute clear is the game.
        ///   SPAM    = rolls at the roll's own cadence, forever. This must refund EXACTLY NOTHING.
        ///
        /// Both schedules are the tightest legal placement, so no real placement of the same load is worse. Supply is
        /// read off the real PlayerResources rather than recomputed here, because the rule under test IS the delay.
        /// </summary>
        [Test]
        public void TheBarFundsTheFightAndRefusesTheSpam()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            PlayerBaselineDefinition now = cat.Player, was = PreviousBaseline();
            PlayerBaselineDefinition probeNow = SupplyProbe(false), probeWas = SupplyProbe(true);
            float l1 = cat.Find("vigil.light1").StaminaCost, l2 = cat.Find("vigil.light2").StaminaCost;

            // The BRANCH cadence, from the Wave G audit (21 branches/min in phase one, 18.3 in phase two). It is not
            // the cycle the player actually gets: Wave H lane H4 replaced Wave G's one-in-three rest beat with a
            // per-attack rest roll whose EXPECTED added neutral is 0.365 s a branch (BALANCE §9, 2026-09-22), so the
            // real phase-one cycle is 171 + 22 = 193 ticks. Both are reported; the sustain rule is asserted against
            // the cycle the boss produces, because asserting against a cadence the fight does not have is how the
            // Wave G model ended up back-solving the regen delay to 15 ticks.
            const int RestTicks = 22;   // 0.365 s x 60, rounded

            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE J1 net stamina per boss cycle, tightest legal placement of each load");
            sb.AppendLine();
            sb.AppendLine("regen / delay / roll: Wave H " + was.StaminaRegen.ToString("0") + "/s after " + was.RegenDelayTicks
                + " t, roll " + was.DodgeStamina.ToString("0") + "  ->  Wave J " + now.StaminaRegen.ToString("0") + "/s after "
                + now.RegenDelayTicks + " t, roll " + now.DodgeStamina.ToString("0") + ". Lights unchanged at "
                + l1.ToString("0") + " / " + l2.ToString("0") + ".");
            sb.AppendLine();
            sb.AppendLine("| load | cycle | spend (J) | Wave H net | Wave J net | + H4 rest (" + RestTicks + " t) | Wave J: cycles a full bar funds |");
            sb.AppendLine("|---|---|---|---|---|---|---|");

            int[] cycles = { 171, 197 };
            string[] phase = { "phase 1 (171 t)", "phase 2 (197 t)" };
            float sustainWorst = float.MaxValue, burstWorst = float.MaxValue;
            int burstCycles = int.MaxValue;
            for (int lights = 1; lights <= 2; lights++)
            {
                for (int c = 0; c < cycles.Length; c++)
                {
                    int[] schedNow = Schedule(2, lights, now);
                    int[] schedWas = Schedule(2, lights, was);
                    float[] costNow = Costs(2, lights, now.DodgeStamina, l1, l2);
                    float[] costWas = Costs(2, lights, was.DodgeStamina, l1, l2);
                    float spend = 0f;
                    for (int i = 0; i < costNow.Length; i++) spend += costNow[i];
                    float netWas = NetPerCycle(probeWas, cycles[c], schedWas, costWas);
                    float netNow = NetPerCycle(probeNow, cycles[c], schedNow, costNow);
                    float netRest = NetPerCycle(probeNow, cycles[c] + RestTicks, schedNow, costNow);
                    int funded = CyclesToEmpty(now, cycles[c] + RestTicks, schedNow, costNow);
                    sb.Append("| 2 rolls + ").Append(lights).Append(lights == 1 ? " light" : " lights")
                      .Append(" | ").Append(phase[c])
                      .Append(" | ").Append(spend.ToString("0"))
                      .Append(" | ").Append(netWas.ToString("+0.0;-0.0;0.0"))
                      .Append(" | ").Append(netNow.ToString("+0.0;-0.0;0.0"))
                      .Append(" | ").Append(netRest.ToString("+0.0;-0.0;0.0"))
                      .Append(" | ").Append(Describe(funded))
                      .AppendLine(" |");
                    if (lights == 1 && netRest < sustainWorst) sustainWorst = netRest;
                    if (lights == 2 && c == 0) { burstWorst = netRest; burstCycles = funded == int.MaxValue ? int.MaxValue : funded; }
                }
            }

            float refundNow = NetPerCycle(probeNow, now.DodgeLateCancelTick, new[] { 0 }, new[] { 0f });
            float refundWas = NetPerCycle(probeWas, was.DodgeLateCancelTick, new[] { 0 }, new[] { 0f });
            sb.AppendLine();
            sb.AppendLine("a chained roll refunds " + refundWas.ToString("0.0") + " stamina over its own cadence on the Wave G"
                + " numbers and " + refundNow.ToString("0.0") + " on these. DS3's delay is exactly one roll period, so the"
                + " refund there is zero by construction; ours is one tick longer than the period, which gets the same"
                + " property without re-creating the bit-identity Wave G found (RESEARCH_frame_data §1, §10.5).");
            sb.AppendLine("consecutive rolls a full bar buys with nothing else spent: Wave H " + ChainedRolls(was)
                + ", Wave J " + ChainedRolls(now) + ". DS3: ten (160 bar / 16 a roll).");
            sb.AppendLine("J1 NOTE, stated rather than buried: on the BARE 171-tick branch cadence the sustain load is "
                + NetPerCycle(probeNow, 171, Schedule(2, 1, now), Costs(2, 1, now.DodgeStamina, l1, l2)).ToString("+0.0;-0.0;0.0")
                + " a cycle, where Wave H's 37-tick period made it +5.3. The roll grew by five ticks and its regen"
                + " blackout grew with it, which costs 10 stamina of supply a cycle. The load is solvent against the"
                + " cycle the fight produces and underwater against a cadence with no rest in it at all; that is the"
                + " number to watch if H4's rest odds are retuned downward.");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.GreaterOrEqual(sustainWorst, 0f,
                "the AUTHORED CLEAR RATE - two rolls and one light per boss cycle - is underwater by "
                + (-sustainWorst).ToString("0.0") + " stamina a cycle. A player who dodges properly and attacks must not"
                + " go under (SOULSLIKE_SPEC §2.2).");
            Assert.Less(burstWorst, 0f,
                "two rolls and two lights every phase-one cycle is net-positive, i.e. sustainable. That is a 1.19-minute"
                + " clear, 2.1x faster than the fastest clear the design authors: the bar has stopped being an economy.");
            Assert.GreaterOrEqual(burstCycles, 3,
                "a full bar funds only " + burstCycles + " cycles of maximum aggression. A burst that short is not a"
                + " decision, it is a lockout.");
        }

        /// <summary>
        /// THE ANTI-SPAM MECHANISM, stated as the identity it is. "The delay, not the rate, is the economy. Back-to-back
        /// actions recover nothing because each one resets the timer; one beat of disengagement recovers more than the
        /// action cost." (RESEARCH_frame_data §10.5.)
        ///
        /// In DS3 the regen delay is 42 ticks and the roll period is 42 ticks, so a chained roll regenerates zero. Ours
        /// is 43 against a period that is now also 42: the same property, deliberately one tick off the period rather
        /// than on it, because landing ON it is the Wave G bug (0.62 s was bit-identical to dodgeDurationSeconds AND to
        /// dodgeLateCancelSeconds, so nobody could tell an intended identity from a coincidence). J1 moved the delay
        /// with the period rather than leaving it: at 38 against a 42-tick period a chained roll would regenerate on
        /// four ticks of every cadence, which is the refund this rule exists to make exactly zero.
        /// </summary>
        [Test]
        public void AChainedRollRefundsNothingAndOneQuietBeatRefundsMoreThanARoll()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            PlayerBaselineDefinition probe = SupplyProbe(false);

            Assert.Greater(p.RegenDelayTicks, p.DodgeLateCancelTick,
                "the regen delay (" + p.RegenDelayTicks + " t) is shorter than the roll's own cadence (" + p.DodgeLateCancelTick
                + " t), so every chained roll regenerates and mashing dodge pays for itself");
            Assert.AreNotEqual(p.DodgeLateCancelTick, p.RegenDelayTicks, "the delay is back on the tick the next roll becomes legal: that is the Wave G bug");
            Assert.AreNotEqual(p.DodgeDurationTicks, p.RegenDelayTicks, "the delay is bit-identical to the roll's duration again");

            float refund = NetPerCycle(probe, p.DodgeLateCancelTick, new[] { 0 }, new[] { 0f });
            int quiet = Sim.TicksFromSeconds(1.5f);
            float disengage = NetPerCycle(probe, quiet, new[] { 0 }, new[] { 0f });
            TestContext.Out.WriteLine("EVIDENCE H1 a roll costs " + p.DodgeStamina.ToString("0") + " and refunds "
                + refund.ToString("0.0") + " over its own " + p.DodgeLateCancelTick + "-tick cadence (net "
                + (refund - p.DodgeStamina).ToString("+0.0;-0.0") + "), giving " + ChainedRolls(p)
                + " consecutive rolls from a full bar. One 1.5 s beat of disengagement instead returns "
                + disengage.ToString("0.0") + " - " + (disengage / p.DodgeStamina).ToString("0.0") + " rolls' worth.");

            Assert.AreEqual(0f, refund, 1e-4f, "a chained roll must refund exactly nothing: that is the whole economy");
            Assert.Greater(disengage, p.DodgeStamina,
                "one beat of disengagement must recover more than an action costs, or there is no reason to ever stop pressing");
            Assert.LessOrEqual(ChainedRolls(p), 10,
                "a full bar buys more consecutive rolls than DS3's ten; panic-rolling is still affordable");
        }

        // ------------------------------------------------------------------ helpers

        private static string Describe(int cycles)
        {
            return cycles == int.MaxValue ? "indefinitely" : cycles + " cycles";
        }

        /// <summary>
        /// Tick offsets inside one cycle at which stamina is committed, TIGHTEST LEGAL placement, so no real placement
        /// of the same load is worse. Every tick is authored rather than chosen: roll 1 at 0; roll 2 at the earliest a
        /// second roll is legal (dodgeLateCancelTick); the first light when that roll releases control; the second at
        /// vigil.light1's own comboStart. Everything after that is quiet.
        /// </summary>
        private static int[] Schedule(int rolls, int lights, PlayerBaselineDefinition p)
        {
            const int ComboTick = 20;   // vigil.light1 comboStart 0.34 s, the earliest the second light is legal
            int[] all = new int[rolls + lights];
            for (int i = 0; i < rolls; i++) all[i] = i * p.DodgeLateCancelTick;
            int firstLight = rolls * p.DodgeLateCancelTick;
            for (int i = 0; i < lights; i++) all[rolls + i] = firstLight + i * ComboTick;
            return all;
        }

        private static float[] Costs(int rolls, int lights, float roll, float light1, float light2)
        {
            float[] all = new float[rolls + lights];
            for (int i = 0; i < rolls; i++) all[i] = roll;
            if (lights > 0) all[rolls] = light1;
            if (lights > 1) all[rolls + 1] = light2;
            return all;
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
        /// underwater arm empties inside one cycle, the spends after that are refused, and the bar then regenerates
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

        /// <summary>
        /// The shipping catalog with the numbers J1 changed put back to what WAVE H shipped - the period, the window,
        /// the regen delay - and nothing else. This is the BEFORE arm, and it has to be the version that was actually
        /// on disk when Joel played, not an older one, or the comparison means nothing. (It was Wave G's until J1; the
        /// build Joel played and complained about is Wave H's.)
        /// </summary>
        private static PlayerBaselineDefinition PreviousBaseline()
        {
            return CatalogLoader.BuildInMemory(PreviousFile()).Player;
        }

        private static CatalogFile PreviousFile()
        {
            CatalogFile file = CatalogLoader.ParseFile(CombatHarness.JsonPath);
            file.player.regenDelaySeconds = 0.6333f;    // Wave H (H1): 38 t, one past the 37-tick period
            file.player.dodgeDurationSeconds = 0.62f;   // Wave H: the 37-tick clip
            file.player.dodgeLateCancelSeconds = 0.62f;
            file.player.dodgeIFrameStart = 0.0f;        // Wave H (H1): ticks [0, 21)
            file.player.dodgeIFrameEnd = 0.35f;
            file.player.dodgeAttackEarliestSeconds = 0.35f;
            for (int i = 0; i < file.attacks.Length; i++)
            {
                if (file.attacks[i].id != "player.dodge" || file.attacks[i].invulnerability.Length == 0) continue;
                file.attacks[i].invulnerability[0].start = 0.0f;
                file.attacks[i].invulnerability[0].end = 0.35f;
                file.attacks[i].recoveryEnd = 0.62f;
            }
            return file;
        }

        /// <summary>
        /// The same baseline with maxStamina raised out of reach, and nothing else touched. Used only by
        /// <see cref="NetPerCycle"/>, whose reading must not be truncated by either rail of a 100-point bar.
        /// </summary>
        private static PlayerBaselineDefinition SupplyProbe(bool previous)
        {
            CatalogFile file = previous ? PreviousFile() : CatalogLoader.ParseFile(CombatHarness.JsonPath);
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
