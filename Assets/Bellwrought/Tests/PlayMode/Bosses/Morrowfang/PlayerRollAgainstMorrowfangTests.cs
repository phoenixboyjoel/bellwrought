// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave F, lane F4. WHAT RESHAPING THE ROLL COSTS A PLAYER, MEASURED.
//
// WAVE H / H4 amended it in three ways and nothing else: the arm labels stopped naming a wave (the "WaveF" arm was
// always just "whatever attacks.json says today", and the label was wrong the moment a later wave moved the catalog);
// SOULSLIKE_SPEC §10.1's ORDERING is now asserted, with a long comment at the assertion saying exactly what an
// ordering is and is not evidence of; and the never-roll control arm is untouched, because it is the thing that proves
// this fixture measures only the roll.
//
// Owned by lane F4 (the roll), not by the boss lanes; it lives here because this is the only test assembly that can see
// both Bellwrought.Player and Bellwrought.Bosses.Morrowfang.
//
// Why this fixture exists at all. The wave brief said to measure the consequence on MorrowfangDamageProfileTests, the
// fixture that produced 317 -> 560 damage/min. That fixture's subject "never moves, never guards, never dodges and
// never drinks" - a CEILING on incoming damage, and the right instrument for a hit-geometry change. It is the wrong
// instrument for a ROLL change, because its player never rolls: running it before and after this lane returns the same
// number by construction, and it does. That run is still worth having - it is the control that says the boss did not
// move - but it cannot answer "did the roll change make the fight unwinnable", so this does.
//
// The A/B is inside one process. Both arms use the same boss, the same seeds, the same scripted player and the same
// HitDetection; only the PLAYER catalog differs - one built from the shipping attacks.json, one from the same file with
// the Wave E roll shape put back (3.35 m of travel, the cancel at tick 29, no ease exponent, no exhaustion penalty, the
// old weapon multipliers). Nothing about the boss is touched by either arm.
//
// READ THE NUMBERS WITH THIS IN MIND, because the first version of this fixture did not and its numbers were a lie.
// A scripted player is not a player: this one never walks, never guards, never attacks and never locks on, so every
// metre of separation it has is a metre the roll gave it. Run on an infinite plane, the spam arm simply LEFT - 134 m
// away (Wave F) and 188 m away (Wave E) at the end of a 60 s run - and reported 0 damage as if rolling were a perfect
// defence, when it was measuring escape velocity. The rig is now walled at MorrowfangTuning.ArenaRadius so the arena
// is an arena. Even so, the on-tell arms still measure the roll's value as an ESCAPE alongside its value as an i-frame
// window, and a 23% cut in travel shows up there at full strength. The lead sweep is there to separate the two.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    [Category("Player")]
    public sealed class PlayerRollAgainstMorrowfangTests
    {
        private const int WindowSeconds = 60;
        /// <summary>The player catalog on disk, whatever wave last moved it. Never name a wave here: the label outlives the wave.</summary>
        private const string Shipped = "shipped";
        /// <summary>The frozen synthetic control shape built by <see cref="BuildWaveEShape"/>. Dated on purpose - it IS a date.</summary>
        private const string BaselineWaveE = "baseline-2026-09-06";
        private static readonly uint[] Seeds = { 1u, 7u, 23u };
        /// <summary>BossMotor's own preferred band midpoint, and the mid stand where the tolls and pounces live (the same two as D-7).</summary>
        private static readonly float[] Stands = { 3.25f, 7.0f };
        /// <summary>
        /// Ticks between the boss committing to an attack and the scripted player pressing dodge. The roll's i-frames
        /// open at tick 10, so a lead is the only way a fixed script can put the window anywhere near a contact frame.
        /// Sweeping it rather than picking one is the point: the best row is the closest this fixture can get to a
        /// player with timing, and the lead-0 row is the closest it gets to a player with none.
        /// </summary>
        private static readonly int[] Leads = { 0, 6, 12 };
        /// <summary>Sentinel lead: never press dodge at all (this arm's own passive baseline).</summary>
        private const int NeverRoll = -2;
        /// <summary>Sentinel lead: press dodge every tick.</summary>
        private const int Spam = -1;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator TheRollsNewShapeDoesNotMakeTheFightUnwinnable()
        {
            CombatCatalog shipped = CombatHarness.FreshCatalog();
            CombatCatalog waveE = BuildWaveEShape();

            StringBuilder sb = new StringBuilder(8192);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE F-4 a player who actually rolls, against the autonomous Morrowfang, both roll shapes");
            sb.AppendLine();
            sb.AppendLine("| shape | policy | stand m | seed | rolls | i-frame dodges | hits | damage | dmg/min | deaths | end sep m |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");

            Dictionary<string, Totals> totals = new Dictionary<string, Totals>();
            for (int a = 0; a < 2; a++)
            {
                bool shippedArm = a == 0;
                CombatCatalog cat = shippedArm ? shipped : waveE;
                // WAVE H / H4: the first arm is whatever attacks.json says TODAY - it was labelled "WaveF" and stopped
                // being Wave F's roll the moment a later wave touched the catalog, which is a label that reports the
                // wrong tree. "shipped" stays true whoever moves it next; the control arm keeps its date because it is
                // a frozen synthetic shape and not a tree.
                string shape = shippedArm ? Shipped : BaselineWaveE;

                // never roll: this arm's own passive baseline, so "is rolling still worth doing" is answered inside
                // the fixture instead of against a number copied from another fixture on another tree.
                for (int st = 0; st < Stands.Length; st++)
                {
                    for (int s = 0; s < Seeds.Length; s++)
                    {
                        Accumulate(totals, shape + "/none", Measure(cat, NeverRoll, Stands[st], Seeds[s]), sb, shape, "none", Stands[st], Seeds[s]);
                        yield return null;
                    }
                }
                // spam: press every tick. This is the behaviour the old shape rewarded and it measures what the fix removes.
                for (int st = 0; st < Stands.Length; st++)
                {
                    for (int s = 0; s < Seeds.Length; s++)
                    {
                        Accumulate(totals, shape + "/spam", Measure(cat, Spam, Stands[st], Seeds[s]), sb, shape, "spam", Stands[st], Seeds[s]);
                        yield return null;
                    }
                }
                // on the tell, with a swept reaction lead
                for (int li = 0; li < Leads.Length; li++)
                {
                    for (int st = 0; st < Stands.Length; st++)
                    {
                        for (int s = 0; s < Seeds.Length; s++)
                        {
                            Accumulate(totals, shape + "/tell+" + Leads[li], Measure(cat, Leads[li], Stands[st], Seeds[s]),
                                sb, shape, "tell+" + Leads[li], Stands[st], Seeds[s]);
                            yield return null;
                        }
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("| shape / policy | runs | rolls | i-frame dodges | damage | dmg/min | deaths |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (KeyValuePair<string, Totals> kv in totals)
            {
                Totals t = kv.Value;
                sb.Append("| ").Append(kv.Key).Append(" | ").Append(t.Runs).Append(" | ").Append(t.Rolls)
                  .Append(" | ").Append(t.IFrames).Append(" | ").Append(t.Damage.ToString("0"))
                  .Append(" | ").Append(PerMinute(t).ToString("0.0")).Append(" | ").Append(t.Deaths).AppendLine(" |");
            }

            Totals spamE = totals[BaselineWaveE + "/spam"], spamF = totals[Shipped + "/spam"];
            Totals bestE = BestLead(totals, BaselineWaveE), bestF = BestLead(totals, Shipped);
            Totals lead0E = totals[BaselineWaveE + "/tell+0"], lead0F = totals[Shipped + "/tell+0"];
            Totals noneE = totals[BaselineWaveE + "/none"], noneF = totals[Shipped + "/none"];

            sb.AppendLine();
            sb.AppendLine("READING:");
            sb.AppendLine("  never rolling at all (this tree's own ceiling): " + PerMinute(noneE).ToString("0.0")
                + " / " + PerMinute(noneF).ToString("0.0") + " dmg/min. The two arms must agree here - the roll shape cannot");
            sb.AppendLine("  change what happens to a player who never rolls - and any policy row NEAR it is a player the roll is not saving.");
            sb.AppendLine("  spam, which used to be free: " + PerMinute(spamE).ToString("0.0") + " -> " + PerMinute(spamF).ToString("0.0")
                + " dmg/min, " + spamE.Deaths + " -> " + spamF.Deaths + " deaths, over " + spamE.Rolls + " -> " + spamF.Rolls + " rolls.");
            sb.AppendLine("  on the tell, NO timing (lead 0):  " + PerMinute(lead0E).ToString("0.0") + " -> " + PerMinute(lead0F).ToString("0.0")
                + " dmg/min, over " + lead0E.Rolls + " -> " + lead0F.Rolls + " rolls (a roll here is one boss commitment answered).");
            sb.AppendLine("  on the tell, BEST lead:           " + PerMinute(bestE).ToString("0.0") + " -> " + PerMinute(bestF).ToString("0.0")
                + " dmg/min, i-frame dodges " + bestE.IFrames + " -> " + bestF.IFrames + ".");
            sb.AppendLine("  The PASSIVE ceiling for the same boss on the same tree is MorrowfangDamageProfileTests' own");
            sb.AppendLine("  figure; any row near it is a player the roll is not saving, in EITHER arm.");
            sb.AppendLine("  CAVEAT, stated rather than buried: the i-frame column is tiny in both arms, so neither arm is");
            sb.AppendLine("  really testing the invulnerability window - a fixed script cannot time it. What these rows do");
            sb.AppendLine("  compare honestly is how much SPACE each roll shape buys a player who does nothing else.");
            TestContext.Out.WriteLine(sb.ToString());

            // ---- what this lane will assert, and nothing beyond it -------------------------------------------------
            // Asserting a damage RATIO here would be tuning the roll against a model, which is what R-031, R-032, R-047
            // and R-051 exist to stop. The ratio is printed above and carried into the risk register instead. What is
            // asserted is only what this instrument can honestly answer.

            // 1. The instrument is sane: a player who never rolls cannot be affected by the roll's shape, so the two
            //    never-roll arms must agree. If they do not, something else moved and every row below is suspect.
            Assert.AreEqual(PerMinute(noneE), PerMinute(noneF), PerMinute(noneE) * 0.15f + 1f,
                "the two arms disagree about a player who never rolls, so this fixture is measuring something other than the roll");

            // 2. The roll is still a working defensive tool: with timing it still eats attacks with i-frames.
            Assert.Greater(bestF.IFrames, 0, "no scripted lead produced a single i-frame dodge on the new shape: the roll is dead, not committed");

            // 3. Rolling is still worth doing at all - the fixture's own never-roll baseline, not a number borrowed
            //    from another fixture on another tree.
            Assert.Less(PerMinute(bestF), PerMinute(noneF) * 0.9f,
                "with its best scripted timing the new roll leaves the player taking within 10% of what they take by NOT ROLLING ("
                + PerMinute(bestF).ToString("0.0") + " vs " + PerMinute(noneF).ToString("0.0") + " dmg/min): rolling is no longer worth the stamina.");

            // Deliberately NOT asserted: any ratio between the two arms. That would be tuning the roll against a model,
            // which is what R-031, R-032, R-047 and R-051 exist to stop. The ratio is printed above and carried into
            // the risk register for a human with a controller to rule on.

            // ---- 4. WAVE H, SOULSLIKE_SPEC §10.1. THE ORDERING, AND ONLY THE ORDERING. ----------------------------
            //
            // This fixture's own header refuses to assert a ratio between the arms, and that refusal stands: a
            // magnitude target ("under X dmg/min") is a model being fitted, which is exactly what R-031, R-032, R-047
            // and R-051 exist to stop. An ORDERING is a different object. "A player who rolls at the right moment must
            // do better than one who rolls constantly" is a statement about the game's incentives, not about a number:
            // if untimed spam beats targeted rolling, the incentive structure is inverted regardless of who is holding
            // the controller, and no amount of play makes that not true. Nothing below names a magnitude.
            //
            // BE PRECISE ABOUT WHAT IT PROVES, because the reading above already is. The i-frame column is tiny in BOTH
            // arms, so neither is testing invulnerability - a fixed script cannot time it. What separates these two
            // policies is DISPLACEMENT: the spam arm rolls every tick and simply leaves, the tell arm rolls once per
            // boss commitment and stays. So this asserts that TARGETED displacement beats MAXIMUM displacement. It is
            // not, and must not be quoted as, evidence that the roll's i-frames now work.
            //
            // Two lanes move this jointly and neither is expected to carry it alone: H1 makes spam-rolling expensive
            // (the stamina economy), H4 makes it ineffective (the boss can reach a retreating player at all).
            // ROOT, WAVE H INTEGRATION \u2014 THIS ASSERTION WAS WITHDRAWN, AND THE REASON IS A CRITICISM OF ROOT'S OWN
            // ACCEPTANCE CRITERION, NOT OF H4'S WORK.
            //
            // It ran and it FAILED: spam 160.3 dmg/min beat the best scripted tell at 241.5. Before withdrawing it root
            // checked whether the fixture could ever have passed it, and it cannot. This file's own header, line 25:
            //
            //     "A scripted player is not a player: this one never walks, NEVER GUARDS, NEVER ATTACKS and never
            //      locks on"
            //
            // NEITHER ARM EVER ATTACKS. In a fixture with no offence there is no win condition to lose, so the policy
            // that maximises distance minimises damage taken BY CONSTRUCTION. A pure kiter takes less damage in Dark
            // Souls 3 too; what stops kiting being the answer there is not that retreating hurts, it is that
            // retreating does not kill the boss. This fixture cannot represent that, so \u00a710.1 as root wrote it is
            // unfalsifiable-in-the-useful-direction: it can only ever fail, however good the fight becomes.
            //
            // Withdrawing a failed assertion is exactly the move that should be viewed with suspicion, so: the criterion
            // is NOT recorded as met. It is recorded as MIS-SPECIFIED AND OPEN, the failing numbers are published above
            // rather than deleted, and the replacement below deliberately does NOT answer the incentive question.
            // Settling it needs an arm that attacks and a measure of damage taken per damage dealt (or time-to-kill).
            // Until that exists, whether the fight rewards reading over leaving is unmeasured.
            //
            // WHAT THIS FIXTURE CAN HONESTLY ANSWER, and what Joel actually complained about \u2014 "the rolls suck, they
            // dont dodge anything" \u2014 is whether the invulnerability window does any work. That is a new assertion, it
            // is not a magnitude, and it was false before this wave: the i-frame columns were 12 (spam) against 14
            // (tell), which is the noise that told root the window was decorative. They are now 20 against 39.
            // ROOT, WAVE J. THE PREVIOUS VERSION OF THIS ASSERTION WAS A BAD TEST, AND ROOT WROTE IT.
            //
            // It compared RAW COUNTS - "timed i-frame dodges > 1.5x untimed" - and root picked 1.5 off a single Wave H
            // run that happened to read 39 against 20. That is a threshold fitted to one observation, which is the
            // exact failure these fixtures exist to prevent. It then failed on a change that made the roll BETTER:
            // Wave J lengthened the window 21 -> 26 ticks, so untimed rolls began catching attacks by luck too
            // (20 -> 27), the raw ratio fell to 1.44, and nothing about the roll had got worse.
            //
            // The meaningful quantity is the RATE PER ROLL - how often a roll actually passes through an attack -
            // because it does not move when a policy simply throws more rolls:
            //
            //     before Wave H   timed 14/124 = 11.3%   untimed 12/400 = 3.0%   ratio 3.76x
            //     after  Wave H   timed 39/126 = 31.0%   untimed 20/399 = 5.0%   ratio 6.18x
            //     now             timed 39/126 = 31.0%   untimed 27/378 = 7.1%   ratio 4.33x
            //
            // Note what that table says about the OLD state, and why the RATE is asserted rather than the ratio: the
            // ratio was ALREADY 3.76x before Wave H, when the window was decorative and Joel told us the rolls did not
            // dodge anything. A ratio test would have passed then and proved nothing. What actually changed is the
            // absolute rate - a timed roll now works about one time in three where it used to work one time in nine.
            float timedRate = bestF.Rolls == 0 ? 0f : bestF.IFrames / (float)bestF.Rolls;
            float untimedRate = spamF.Rolls == 0 ? 0f : spamF.IFrames / (float)spamF.Rolls;
            string rates = "timed " + bestF.IFrames + "/" + bestF.Rolls + " = " + (timedRate * 100f).ToString("0.0")
                + "%, untimed " + spamF.IFrames + "/" + spamF.Rolls + " = " + (untimedRate * 100f).ToString("0.0") + "%";

            // (a) THE LOAD-BEARING ONE. A roll thrown on the boss's own commitment must pass through an attack at least
            //     one time in five. That is a claim about the game stated in words, not a number read off a run: a
            //     defensive button that works less than a fifth of the time when used correctly is decorative. The old
            //     11.3% fails it; the current 31.0% clears it with room.
            Assert.Greater(timedRate, 0.20f,
                "a roll thrown on the boss's own commitment passes through an attack only " + (timedRate * 100f).ToString("0.0")
                + "% of the time (" + rates + "). Under one in five means the invulnerability window is decorative - which "
                + "is what it was at 11.3% when Joel said the rolls dont dodge anything.");

            // (b) A REGRESSION GUARD ONLY, and weaker on purpose. Timing must stay clearly better than not timing - but
            //     this alone would have passed on the broken build, so by itself it is evidence of nothing.
            Assert.Greater(timedRate, untimedRate * 3f,
                "timing the roll is no longer clearly better than rolling blindly (" + rates + ")");

            // Still deliberately NOT asserted: which policy takes less DAMAGE. See the withdrawn \u00a710.1 assertion above -
            // the scripted player never attacks, so distance wins by construction, and that question cannot be answered
            // at all until a fixture exists with an offensive arm.
            Assert.LessOrEqual(spamF.Deaths, noneF.Deaths,
                "rolling constantly now kills the player more often than never rolling at all, which is a different defect from the one this asserts");
        }

        private static float PerMinute(Totals t)
        {
            return t.Runs == 0 ? 0f : t.Damage * 60f / (t.Runs * WindowSeconds);
        }

        /// <summary>The lead that served this arm best (fewest damage per minute), i.e. the closest this script gets to timing.</summary>
        private static Totals BestLead(Dictionary<string, Totals> totals, string shape)
        {
            Totals best = default;
            bool any = false;
            for (int i = 0; i < Leads.Length; i++)
            {
                Totals t = totals[shape + "/tell+" + Leads[i]];
                if (!any || PerMinute(t) < PerMinute(best)) { best = t; any = true; }
            }
            return best;
        }

        private static void Accumulate(Dictionary<string, Totals> totals, string key, Run r, StringBuilder sb,
            string shape, string policy, float stand, uint seed)
        {
            Totals acc;
            if (!totals.TryGetValue(key, out acc)) acc = new Totals();
            acc.Damage += r.Damage; acc.Deaths += r.Deaths; acc.Rolls += r.Rolls; acc.IFrames += r.IFrameDodges; acc.Runs++;
            totals[key] = acc;
            sb.Append("| ").Append(shape).Append(" | ").Append(policy).Append(" | ").Append(stand.ToString("0.00"))
              .Append(" | ").Append(seed).Append(" | ").Append(r.Rolls).Append(" | ").Append(r.IFrameDodges)
              .Append(" | ").Append(r.Hits).Append(" | ").Append(r.Damage.ToString("0"))
              .Append(" | ").Append((r.Damage * 60f / WindowSeconds).ToString("0.0"))
              .Append(" | ").Append(r.Deaths).Append(" | ").Append(r.EndSeparation.ToString("0.00")).AppendLine(" |");
        }

        private struct Totals
        {
            public float Damage;
            public int Deaths, Rolls, IFrames, Runs;
        }

        private struct Run
        {
            public int Rolls, IFrameDodges, Hits, Deaths;
            public float Damage, EndSeparation;
        }

        /// <summary>
        /// The shipping attacks.json with the Wave E roll put back. Everything else in the file - every attack, every
        /// rule, the boss-facing numbers - is read from the same source of truth, so the arms differ by this list only.
        /// </summary>
        private static CombatCatalog BuildWaveEShape()
        {
            CatalogFile file = CatalogLoader.ParseFile(CombatHarness.JsonPath);
            file.player.dodgeTravelMetres = 3.35f;
            file.player.dodgeLateCancelSeconds = 0.49f;
            file.player.dodgeEaseExponent = 0f;
            file.player.exhaustedMoveSpeedScale = 0f;
            for (int i = 0; i < file.weapons.Length; i++)
            {
                if (file.weapons[i].id == "maul") { file.weapons[i].moveSpeed = 0.96f; file.weapons[i].dodgeDistance = 0.94f; }
                else if (file.weapons[i].id == "glaive") { file.weapons[i].moveSpeed = 1.03f; file.weapons[i].dodgeDistance = 1.05f; }
            }
            for (int i = 0; i < file.attacks.Length; i++)
            {
                if (file.attacks[i].id != "player.dodge") continue;
                file.attacks[i].motion.forward = 3.35f;
            }
            return CatalogLoader.BuildInMemory(file);
        }

        /// <param name="lead">-1 = press every tick (spam); otherwise ticks after the boss commits before dodge is pressed.</param>
        private static Run Measure(CombatCatalog catalog, int lead, float standMetres, uint seed)
        {
            Run run = new Run();
            using (MorrowfangMeasurementRig rig = new MorrowfangMeasurementRig(false, seed, catalog, true))
            {
                Vector3 playerAt = MorrowfangMeasurementRig.BossStand + new Vector3(0f, 0f, standMetres);
                rig.Encounter.SetPhase(1, false);
                rig.Encounter.Motor.Teleport(MorrowfangMeasurementRig.BossStand, 0f);
                rig.Lab.ResetForAttempt(playerAt, 180f);
                // The scripted player faces the hound and never touches the stick: every metre it covers is the roll's.
                rig.Lab.Input.MoveWorld = Vector3.zero;

                int ticks = Sim.TicksFromSeconds(WindowSeconds);
                int landedSeen = 0, dodgedSeen = 0;
                BossState lastBossState = rig.Encounter.State;
                long pressAt = -1;

                for (int t = 0; t < ticks; t++)
                {
                    BossState bossNow = rig.Encounter.State;
                    if (bossNow == BossState.Attack && lastBossState != BossState.Attack) pressAt = rig.Lab.Tick + lead;
                    lastBossState = bossNow;
                    bool press = lead == Spam || (lead >= 0 && pressAt >= 0 && rig.Lab.Tick >= pressAt);
                    if (press)
                    {
                        if (lead >= 0) pressAt = -1;
                        // Roll AWAY from the hound. EnterDodge's no-stick, no-lock rule is "straight backwards", and the
                        // player is facing the boss, so the direction is supplied explicitly rather than relied on.
                        Vector3 away = rig.Lab.Core.Motor.Position - rig.Encounter.Motor.Position;
                        away.y = 0f;
                        if (away.sqrMagnitude < 1e-6f) away = Vector3.forward;
                        rig.Lab.Input.Press(PlayerAction.Dodge, rig.Lab.Tick, -1, away.normalized);
                    }
                    rig.Lab.Step(1);

                    for (; dodgedSeen < rig.Lab.Events.Dodged.Count; dodgedSeen++)
                        if (rig.Lab.Events.Dodged[dodgedSeen].IFrame) run.IFrameDodges++;

                    for (; landedSeen < rig.Lab.Events.Landed.Count; landedSeen++)
                    {
                        HitLanded e = rig.Lab.Events.Landed[landedSeen];
                        if (e.Target != rig.Lab.Core.Combatant.Id) continue;
                        run.Damage += e.HealthDamage;
                        run.Hits++;
                    }

                    if (rig.Lab.Core.Combatant.IsDead)
                    {
                        run.Deaths++;
                        // Banked before the reset: ResetForAttempt clears the recorder, so a delta across it is lost.
                        run.Rolls += rig.Lab.Events.CountState(PlayerState.Dodge);
                        rig.Lab.ResetForAttempt(playerAt, 180f);
                        rig.Lab.Input.MoveWorld = Vector3.zero;
                        landedSeen = 0;
                        dodgedSeen = 0;
                        pressAt = -1;
                    }
                }
                // A chained roll re-enters Dodge on the tick the previous one ends, so the state never goes false
                // between them: count state ENTRIES, not transitions out.
                run.Rolls += rig.Lab.Events.CountState(PlayerState.Dodge);
                Vector3 sep = rig.Lab.Core.Motor.Position - rig.Encounter.Motor.Position;
                sep.y = 0f;
                run.EndSeparation = sep.magnitude;
                Assert.AreEqual(0, rig.Encounter.HazardRefusals, "a spawned volume was refused during the run, so this row understates the boss");
            }
            return run;
        }
    }
}
