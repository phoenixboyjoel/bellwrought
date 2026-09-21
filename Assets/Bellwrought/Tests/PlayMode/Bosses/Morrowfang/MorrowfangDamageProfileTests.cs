// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave D, D-7. WHAT THE FIGHT NOW DOES TO A PLAYER, MEASURED.
//
// R-032 is the standing instruction here: boss telemetry has already refuted one balance assumption the fight was tuned
// against, and the ruling was "carry the MEASURED rate into the balance model" rather than reason about it. So this
// fixture does not model the damage profile; it runs the fight and counts.
//
// The subject is deliberately the worst case and the most repeatable one: a player who never moves, never guards, never
// dodges and never drinks. That is not how anyone plays, and the number it produces is therefore a CEILING on incoming
// damage rather than an estimate of a real fight. It is the right number for this lane, because the question D-7 has to
// answer is "how much did giving the rest of the kit a working hit volume change what the boss can do", and a passive
// target isolates that from player skill entirely.
//
// Two stand-off distances, because one is a lie. Morrowfang's branches are banded, and a passive player parked at a
// single distance only ever sees the branches whose band contains it — at 3.5 m in Phase Two that is three branches, two
// of which are the arcs. "Close" is the boss motor's own preferred band midpoint; "mid" is where the tolls and the
// pounces live.
//
// Autonomy is ON: the brain selects, the anti-repeat groups and cooldowns apply, and the seed is fixed per run so the
// same seed gives the same fight (A4 §4). The boss is held in one phase per run because a passive player deals no
// damage and the boss would otherwise never leave Phase One.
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
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangDamageProfileTests
    {
        /// <summary>Seconds of autonomous fight per run. Long enough for every cooldown in the kit to cycle several times.</summary>
        private const int WindowSeconds = 90;
        /// <summary>Seeds per run. Three is enough to see whether the answer is stable; it is not a distribution.</summary>
        private static readonly uint[] Seeds = { 1u, 7u, 23u };
        /// <summary>BossMotor's own preferred band is 2.5–4.0 m; its midpoint is where a passive fight settles.</summary>
        private const float CloseMetres = 3.25f;
        /// <summary>Where the tolls (3.5–8.5), the pounces (4–11) and Dragging Circle (2.5–7) all overlap.</summary>
        private const float MidMetres = 7.0f;

        [UnityTest]
        [Timeout(1800000)]
        public IEnumerator APassivePlayer_TakesAMeasuredAmountOfDamagePerMinute()
        {
            float[] stands = { CloseMetres, MidMetres };
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE D-7 damage profile - autonomous Morrowfang vs a player who never moves, guards or dodges");
            sb.AppendLine();
            sb.AppendLine("| phase | stand m | seed | s | windows | reqs | landed | damage | dmg/min | deaths | mean s to death |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");

            Dictionary<string, float> perStep = new Dictionary<string, float>();
            Dictionary<string, int> perStepHits = new Dictionary<string, int>();
            List<string> silentRuns = new List<string>();
            List<string> swingingBlind = new List<string>();
            int totalDeaths = 0;
            float totalDamage = 0f;
            int runs = 0;

            for (int phase = 1; phase <= 2; phase++)
            {
                for (int st = 0; st < stands.Length; st++)
                {
                    for (int s = 0; s < Seeds.Length; s++)
                    {
                        Run run = Measure(phase, stands[st], Seeds[s], perStep, perStepHits);
                        runs++;
                        totalDeaths += run.Deaths;
                        totalDamage += run.Damage;
                        if (run.Damage <= 0f)
                        {
                            silentRuns.Add("phase " + phase + " @ " + stands[st].ToString("0.00") + " m seed " + Seeds[s] + " -> " + run.Verdict);
                            if (run.Windows > 4) swingingBlind.Add("phase " + phase + " @ " + stands[st].ToString("0.00") + " m seed " + Seeds[s]
                                + ": " + run.Windows + " hit windows, " + run.Requests + " HitRequests, 0 damage");
                        }
                        sb.Append("| ").Append(phase)
                          .Append(" | ").Append(stands[st].ToString("0.00"))
                          .Append(" | ").Append(Seeds[s])
                          .Append(" | ").Append(WindowSeconds)
                          .Append(" | ").Append(run.Windows)
                          .Append(" | ").Append(run.Requests)
                          .Append(" | ").Append(run.Landed)
                          .Append(" | ").Append(run.Damage.ToString("0"))
                          .Append(" | ").Append(run.DamagePerMinute.ToString("0.0"))
                          .Append(" | ").Append(run.Deaths)
                          .Append(" | ").Append(run.Deaths > 0 ? run.MeanSecondsToDeath.ToString("0.0") : "-")
                          .AppendLine(" |");
                        yield return null;
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine("| step | hits | damage |");
            sb.AppendLine("|---|---|---|");
            foreach (KeyValuePair<string, float> kv in perStep)
                sb.AppendLine("| " + kv.Key + " | " + perStepHits[kv.Key] + " | " + kv.Value.ToString("0") + " |");
            sb.AppendLine();
            sb.AppendLine("SUMMARY " + runs + " runs x " + WindowSeconds + " s: " + totalDamage.ToString("0") + " damage, "
                + totalDeaths + " deaths, mean " + (totalDamage * 60f / (runs * WindowSeconds)).ToString("0.0") + " damage per minute.");
            if (silentRuns.Count > 0)
            {
                sb.AppendLine("SILENT RUNS (the boss did nothing for the whole window):");
                for (int i = 0; i < silentRuns.Count; i++) sb.AppendLine("  " + silentRuns[i]);
            }
            TestContext.Out.WriteLine(sb.ToString());

            Assert.Greater(totalDeaths, 0, runs + " autonomous fights against a passive player produced no death at all: the boss still cannot kill");
            Assert.Greater(totalDamage, 0f, "no damage was dealt in any run");
            // A silent run is allowed here and is REPORTED above with the brain's own verdict, because at least one is a
            // known pacing deadlock (D-7 finding: the arcs park the hound at exactly 3.50 m, where every other Phase Two
            // band rejects on Distance and the motor's preferred band 2.5-4.0 m contains 3.50, so Reposition never moves
            // it). What is NOT allowed is a silent run in which the boss ATTACKED and missed: that would be a geometry
            // regression wearing a pacing defect's clothes, and it is the thing this whole lane exists to catch.
            Assert.IsEmpty(swingingBlind, "these runs opened hit windows and landed nothing at all - the boss is swinging and missing, "
                + "which is a hit-volume defect, not a selection one:" + string.Join("; ", swingingBlind.ToArray()));
        }

        private struct Run
        {
            public int Windows, Requests, Landed, Deaths;
            public float Damage, DamagePerMinute, MeanSecondsToDeath;
            /// <summary>Why the brain turned every branch down at the end of the run. A silent run is a fact about SELECTION, not about geometry, and this is what tells the two apart.</summary>
            public string Verdict;
        }

        private static Run Measure(int phase, float standMetres, uint seed, Dictionary<string, float> perStep, Dictionary<string, int> perStepHits)
        {
            Run run = new Run();
            using (MorrowfangMeasurementRig rig = new MorrowfangMeasurementRig(false, seed))
            {
                Vector3 playerAt = MorrowfangMeasurementRig.BossStand + new Vector3(0f, 0f, standMetres);
                rig.Encounter.SetPhase(phase, false);
                rig.Encounter.Motor.Teleport(MorrowfangMeasurementRig.BossStand, 0f);
                rig.Lab.ResetForAttempt(playerAt, 180f);

                int ticks = Sim.TicksFromSeconds(WindowSeconds);
                long lastRevive = rig.Lab.Tick;
                List<long> deathTicks = new List<long>(16);
                int landedSeen = 0;
                int windowsSeen = 0;
                int requestsSeen = rig.Detection.RequestsEmitted;

                for (int t = 0; t < ticks; t++)
                {
                    rig.Lab.Step(1);

                    for (; landedSeen < rig.Lab.Events.Landed.Count; landedSeen++)
                    {
                        HitLanded e = rig.Lab.Events.Landed[landedSeen];
                        if (e.Target != rig.Lab.Core.Combatant.Id) continue;
                        string id = MorrowfangMeasurementRig.Short(rig.StepIdOf(e.AttackIdHash));
                        if (!perStep.ContainsKey(id)) { perStep[id] = 0f; perStepHits[id] = 0; }
                        perStep[id] += e.HealthDamage;
                        perStepHits[id] += 1;
                        run.Damage += e.HealthDamage;
                        run.Landed++;
                    }

                    if (rig.Lab.Core.Combatant.IsDead)
                    {
                        // Tallies are banked BEFORE the reset, because ResetForAttempt clears both the event recorder
                        // and HitDetection's own counters; reading a delta across it would silently lose the window.
                        deathTicks.Add(rig.Lab.Tick - lastRevive);
                        windowsSeen += rig.Lab.Events.HitboxOn.Count;
                        run.Requests += rig.Detection.RequestsEmitted - requestsSeen;
                        rig.Lab.ResetForAttempt(playerAt, 180f);
                        landedSeen = 0;
                        requestsSeen = rig.Detection.RequestsEmitted;
                        lastRevive = rig.Lab.Tick;
                    }
                }

                run.Windows = windowsSeen + rig.Lab.Events.HitboxOn.Count;
                run.Requests += rig.Detection.RequestsEmitted - requestsSeen;
                run.Deaths = deathTicks.Count;
                run.DamagePerMinute = run.Damage * 60f / WindowSeconds;
                if (deathTicks.Count > 0)
                {
                    long sum = 0;
                    for (int i = 0; i < deathTicks.Count; i++) sum += deathTicks[i];
                    run.MeanSecondsToDeath = (float)(sum / (double)deathTicks.Count * Sim.FixedDeltaD);
                }
                run.Verdict = Verdict(rig);
                Assert.AreEqual(0, rig.Encounter.HazardRefusals, "a spawned volume was refused during the run, so this row understates the boss");
            }
            return run;
        }

        /// <summary>
        /// The state the fight ended in, the separation it ended at, and the brain's own verdict on every branch at its
        /// last decision. A run that produced no damage could mean the geometry missed or it could mean the brain never
        /// found a legal branch, and those are opposite findings; LastReject is the framework's own answer.
        /// </summary>
        private static string Verdict(MorrowfangMeasurementRig rig)
        {
            Vector3 d = rig.Lab.Core.Motor.Position - rig.Encounter.Motor.Position; d.y = 0f;
            StringBuilder sb = new StringBuilder(160);
            sb.Append("ended in ").Append(rig.Encounter.State).Append(" at ").Append(d.magnitude.ToString("0.00")).Append(" m; last decision: ");
            BossRuntime rt = rig.Encounter.Runtime;
            for (int i = 0; i < rt.Branches.Length; i++)
            {
                RejectReason why = rig.Encounter.Machine.LastReject(i);
                sb.Append(MorrowfangMeasurementRig.Short(rt.Branches[i].Id)).Append('=').Append(why);
                if (i + 1 < rt.Branches.Length) sb.Append(", ");
            }
            return sb.ToString();
        }
    }
}
