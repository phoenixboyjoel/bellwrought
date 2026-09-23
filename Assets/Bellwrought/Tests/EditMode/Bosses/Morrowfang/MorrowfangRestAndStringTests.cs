// Bellwrought.Tests.EditMode.Bosses.Morrowfang — WAVE H / H4. THE REST BEAT AS THE MECHANISM, AND THE STRING GRAMMAR.
//
// Wave G gave Morrowfang "circle out after three committed attacks" and said in its own comment that it was an
// approximation. H-R3 read the mechanism out of the shared engine goals:
//
//   R18 [DATA]  after EVERY action there is a second, independent dice roll against that attack's own authored
//               "back off now" probability. In Gyoubu Oniwa every attack act returns 100 and every repositioning act
//               returns 0.
//   R19 [DATA]  the rest itself is a weighted menu - Guard / NoAct / BackAndSide / Back / BitWait / Backstep - with
//               datamined durations (Wait 0.5 s, SidewayMove 1-10 s, LeaveTarget 2-4 s to 5-7 m).
//   R5/R6 [DATA] a string is `opener -> N x repeat -> final`; middle links gate on distance AND a 90-degree cone and
//               the finisher gates on neither, which is how a string stops on its own and why the finisher is the
//               silhouette players learn as "it's ending".
//
// WHAT IS MEASURED HERE. The menu's weights are MINE and the durations are DS3's, and that line is drawn out loud
// rather than blurred. The weights were not picked for feel: they were chosen so the menu's EXPECTED added neutral
// matches the mechanism it replaces to within a tenth of a second, which makes the change a redistribution rather than
// a slowdown - and Wave G's own rule is that an improved mean proves nothing, so what matters is that the SPREAD is
// wider while the mean is not. Both are asserted.
//
// The control arm is RestMenu.PerAttackOdds: false reproduces Wave G's deterministic counter exactly, and
// BossBalanceDefinition.Validate refuses to let a shipping asset carry it - the same shape as cooldownArmsAtRecoveryEnd.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("H4")]
    [Category("Morrowfang")]
    public sealed class MorrowfangRestAndStringTests
    {
        /// <summary>What Wave G's mechanism cost per branch: one 1.20 s beat every 3 branches.</summary>
        private static float WaveGSecondsPerBranch =>
            BossBalanceDefinition.Defaults.RestBeatSeconds / BossBalanceDefinition.Defaults.RestAfterConsecutiveBranches;

        // ------------------------------------------------------------------ R18/R19

        [Test]
        public void TheRestIsARedistributionOfNeutralAndNotAnAdditionToIt()
        {
            RestMenu menu = RestMenu.FromDefaults();
            Assert.IsTrue(menu.Authored, "the default menu reports itself unauthored, so BossPacing would silently substitute another");
            Assert.IsTrue(menu.PerAttackOdds, "the shipping default is the Wave G control arm, not the mechanism");

            // Draw the menu over a dense uniform sweep rather than trusting the weights: this is the function the
            // machine calls, sampled the way the machine samples it.
            const int N = 100000;
            Dictionary<RestKind, int> hits = new Dictionary<RestKind, int>();
            double seconds = 0d;
            for (int i = 0; i < N; i++)
            {
                RestKind k = menu.Draw((i + 0.5f) / N);
                int n;
                hits[k] = hits.TryGetValue(k, out n) ? n + 1 : 1;
                seconds += menu.TicksFor(k) * Sim.FixedDeltaD;
            }
            float measured = (float)(seconds / N);

            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4 the spacing menu (H-R3 R19). Durations datamined; weights derived, see BossBalanceDefinition.Defaults.");
            sb.AppendLine();
            sb.AppendLine("| menu entry | weight | duration s | share of " + N + " draws |");
            sb.AppendLine("|---|---|---|---|");
            RestKind[] order = { RestKind.NoAct, RestKind.BitWait, RestKind.Backstep, RestKind.BackAndSide, RestKind.Back };
            int[] weights = { menu.NoActWeight, menu.BitWaitWeight, menu.BackstepWeight, menu.BackAndSideWeight, menu.BackWeight };
            for (int i = 0; i < order.Length; i++)
            {
                int n;
                hits.TryGetValue(order[i], out n);
                sb.AppendLine("| " + order[i] + " | " + weights[i]
                    + " | " + (menu.TicksFor(order[i]) * Sim.FixedDeltaD).ToString("0.000")
                    + " | " + (n / (float)N).ToString("0.000") + " |");
                Assert.AreEqual(weights[i] / (float)menu.TotalWeight, n / (float)N, 0.005f,
                    "the menu drew " + order[i] + " at a rate its weight does not explain");
            }
            sb.AppendLine();
            sb.AppendLine("expected added neutral per branch at odds 100: " + measured.ToString("0.000") + " s");
            sb.AppendLine("Wave G's mechanism, the thing it replaces:        " + WaveGSecondsPerBranch.ToString("0.000") + " s");
            sb.AppendLine("spread: 0.000 s on " + (menu.NoActWeight / (float)menu.TotalWeight).ToString("0.00")
                + " of rests, up to " + (menu.TicksFor(RestKind.Back) * Sim.FixedDeltaD).ToString("0.000")
                + " s on " + (menu.BackWeight / (float)menu.TotalWeight).ToString("0.00")
                + " - against Wave G's single value of " + BossBalanceDefinition.Defaults.RestBeatSeconds.ToString("0.000") + " s or nothing.");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.AreEqual(measured, menu.ExpectedSecondsAtFullOdds, 1e-3f, "the menu's published expectation disagrees with its own draw");

            // 1. A REDISTRIBUTION, not a slowdown. The whole argument for replacing a working mechanism is that this
            //    one has the same cost and a different shape; if the cost moves, that argument is gone.
            Assert.AreEqual(WaveGSecondsPerBranch, measured, 0.10f,
                "the menu adds " + measured.ToString("0.000") + " s of neutral per branch against Wave G's "
                + WaveGSecondsPerBranch.ToString("0.000") + " s: that is a slower fight, not a differently shaped one");

            // 2. AND A WIDER SHAPE. Wave G's rest was one value; this one must offer at least three distinct
            //    non-zero lengths, or the fight has a metronome with extra steps.
            HashSet<int> distinct = new HashSet<int>();
            for (int i = 0; i < order.Length; i++) if (menu.TicksFor(order[i]) > 0) distinct.Add(menu.TicksFor(order[i]));
            Assert.GreaterOrEqual(distinct.Count, 3, "the menu offers fewer than three distinct rest lengths");

            // 3. The commonest outcome must be the cheapest one. A menu whose modal entry costs real time is a
            //    slowdown wearing a distribution's clothes.
            Assert.Greater(menu.NoActWeight, menu.BitWaitWeight + menu.BackstepWeight,
                "the menu's do-nothing entry is not its commonest outcome");
        }

        [Test]
        public void EveryBranchAuthorsItsOwnBackOffProbabilityAndSaysWhy()
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine();
            sb.AppendLine("| branch | rest odds | first step's motion | why |");
            sb.AppendLine("|---|---|---|---|");
            int attacks = 0, repositions = 0;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                MorrowfangMotionKind kind = b.Steps[0].Motion.Kind;
                bool isReposition = kind == MorrowfangMotionKind.Arc;
                bool isCulmination = (b.Tags & BranchTag.Culmination) != 0;
                string why = isReposition ? "R18: a repositioning act returns 0"
                    : isCulmination ? "§16.7 \"highly punishable at the end\""
                    : "R18: an attack act returns 100";
                sb.AppendLine("| " + b.BranchId.Substring(b.BranchId.IndexOf('.') + 1)
                    + " | " + b.RestOdds + " | " + kind + " | " + why + " |");

                Assert.IsTrue(b.RestOdds == MorrowfangAttackTable.RestOddsAttack || b.RestOdds == MorrowfangAttackTable.RestOddsNone,
                    b.BranchId + ": restOdds " + b.RestOdds + " is neither of the two values H-R3 R18 observed; a middle value is a number nobody measured");
                if (isReposition || isCulmination)
                    Assert.AreEqual(MorrowfangAttackTable.RestOddsNone, b.RestOdds,
                        b.BranchId + ": " + why + ", so it must not roll for a spacing beat on top");
                else
                    Assert.AreEqual(MorrowfangAttackTable.RestOddsAttack, b.RestOdds,
                        b.BranchId + ": an attack act, so R18 says 100");
                if (b.RestOdds > 0) attacks++; else repositions++;
            }
            TestContext.Out.WriteLine(sb.ToString());
            Assert.Greater(attacks, repositions, "most of the kit no longer rests after itself, which is the opposite of what R18 observed");
        }

        // ------------------------------------------------------------------ R5/R6

        [Test]
        public void MiddleLinksWithdrawAndFinishersDoNot()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4 the string grammar (H-R3 R5/R6: opener -> N x repeat -> final; ComboRepeat");
            sb.AppendLine("successAngle 90, ComboFinal 180). A two-link branch has no middle link, so the rule is silent");
            sb.AppendLine("about it on purpose - gating its second step would delete the finisher.");
            sb.AppendLine();
            sb.AppendLine("| branch | steps | step | role | gate |");
            sb.AppendLine("|---|---|---|---|---|");
            int gated = 0;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                for (int k = 0; k < b.Steps.Length; k++)
                {
                    MorrowfangStep s = b.Steps[k];
                    bool middle = k > 0 && k < b.Steps.Length - 1;
                    string role = k == 0 ? "opener" : (middle ? "repeat" : "finisher");
                    bool cone = s.Condition == StepConditionKind.PlayerInCone || s.Condition == StepConditionKind.PlayerInBandAndCone;
                    sb.AppendLine("| " + b.BranchId.Substring(b.BranchId.IndexOf('.') + 1)
                        + " | " + b.Steps.Length + " | " + s.AttackId.Substring(s.AttackId.LastIndexOf('.') + 1)
                        + " | " + role + " | " + s.Condition
                        + (cone ? " ±" + s.ConditionAngleHalfWidthDegrees.ToString("0") + "°" : "") + " |");

                    if (b.Steps.Length >= 3 && middle)
                    {
                        Assert.IsTrue(cone, b.BranchId + " step " + k + " (" + s.AttackId
                            + ") is a middle link of a " + b.Steps.Length + "-step string and does not gate on a cone: the player has no mid-string agency against it (R7)");
                        Assert.AreEqual(MorrowfangAttackTable.MiddleLinkConeHalfWidthDegrees, s.ConditionAngleHalfWidthDegrees, 1e-4f,
                            b.BranchId + " step " + k + ": a middle link's cone is not the 90 degrees R6 observed");
                        gated++;
                    }
                    if (k == b.Steps.Length - 1 && k > 0)
                        Assert.IsFalse(cone, b.BranchId + "'s finisher gates on a cone; R6 says the finisher is the swing that always comes out, and it is how the player learns the string is ending");
                }
            }
            TestContext.Out.WriteLine(sb.ToString());
            Assert.GreaterOrEqual(gated, 3, "no middle link in the whole kit withdraws when the player leaves the front");
        }

        [Test]
        public void TheValidatorRefusesAStringThatCannotBeEscaped()
        {
            // The grammar is a data rule, so the check that it IS a rule is a mutation: take the shipping frenzy,
            // un-gate one middle link, and require the framework's own validator to reject it.
            BranchDefinition d = MorrowfangDataBuilder.CreateBranch(MorrowfangAttackTable.Find(MorrowfangIds.FirstTollFrenzy));
            try
            {
                List<string> clean = new List<string>();
                d.Validate(clean);
                CollectionAssert.IsEmpty(clean, "the shipping culmination does not validate: " + string.Join(" | ", clean.ToArray()));

                d.steps[1].condition = StepConditionKind.Always;
                List<string> problems = new List<string>();
                d.Validate(problems);
                Assert.IsTrue(problems.Exists(p => p.Contains("MIDDLE link")),
                    "un-gating a middle link of a four-step string was accepted; the grammar is a convention, not a rule");

                d.steps[1].condition = StepConditionKind.PlayerInCone;
                d.steps[d.steps.Length - 1].condition = StepConditionKind.PlayerInCone;
                problems.Clear();
                d.Validate(problems);
                Assert.IsTrue(problems.Exists(p => p.Contains("FINISHER")),
                    "gating the finisher on a cone was accepted; the string would be able to end with nothing");
            }
            finally
            {
                Object.DestroyImmediate(d);
            }
        }

        // ------------------------------------------------------------------ the assets the game actually loads

        /// <summary>
        /// The game loads the `.asset` files, not the C# table, and a serialized field's default only applies to
        /// instances created after it changed - which is exactly how D-023 found two gates that were live in memory and
        /// dead on disk. Wave H added four serialized fields (restOdds, tellStride, tellStrideStopMetres,
        /// conditionAngleHalfWidthDegrees) and one new condition value, and this lane could not run the generator that
        /// writes them (one editor, six lanes, R-070) - so the assets were brought into line by hand, and this is the
        /// test that says whether the hand was right. It compares every new field on disk against what
        /// MorrowfangDataBuilder would write, branch by branch and step by step.
        /// </summary>
        [Test]
        public void TheAssetsOnDiskCarryTheWaveHDataTheBuilderWrites()
        {
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            List<string> problems = new List<string>();
            for (int i = 0; i < rows.Length; i++)
            {
                string path = MorrowfangIds.BranchFolder + "/" + MorrowfangDataBuilder.BranchAssetName(rows[i].BranchId) + ".asset";
                BranchDefinition disk = AssetDatabase.LoadAssetAtPath<BranchDefinition>(path);
                if (disk == null) { problems.Add(path + " did not load"); continue; }
                string n = disk.name;
                if (disk.restOdds != rows[i].RestOdds) problems.Add(n + ": restOdds on disk " + disk.restOdds + " != table " + rows[i].RestOdds);
                if (disk.tellStride != rows[i].TellStride) problems.Add(n + ": tellStride on disk " + disk.tellStride + " != table " + rows[i].TellStride);
                if (!Mathf.Approximately(disk.tellStrideStopMetres, rows[i].TellStrideStopMetres))
                    problems.Add(n + ": tellStrideStopMetres on disk " + disk.tellStrideStopMetres + " != table " + rows[i].TellStrideStopMetres);
                int steps = Mathf.Min(disk.steps == null ? 0 : disk.steps.Length, rows[i].Steps.Length);
                if ((disk.steps == null ? 0 : disk.steps.Length) != rows[i].Steps.Length)
                    problems.Add(n + ": " + (disk.steps == null ? 0 : disk.steps.Length) + " steps on disk against " + rows[i].Steps.Length + " authored");
                for (int k = 0; k < steps; k++)
                {
                    if (disk.steps[k].condition != rows[i].Steps[k].Condition)
                        problems.Add(n + ".steps[" + k + "]: condition on disk " + disk.steps[k].condition + " != table " + rows[i].Steps[k].Condition);
                    if (!Mathf.Approximately(disk.steps[k].conditionAngleHalfWidthDegrees, rows[i].Steps[k].ConditionAngleHalfWidthDegrees))
                        problems.Add(n + ".steps[" + k + "]: cone half-width on disk " + disk.steps[k].conditionAngleHalfWidthDegrees
                            + " != table " + rows[i].Steps[k].ConditionAngleHalfWidthDegrees);
                    if (disk.steps[k].voiceCueId != rows[i].Steps[k].AudioCueId)
                        problems.Add(n + ".steps[" + k + "]: voiceCueId on disk '" + disk.steps[k].voiceCueId
                            + "' != table '" + rows[i].Steps[k].AudioCueId + "'");
                }
            }
            Assert.IsEmpty(problems, "the shipping assets disagree with the authored table on Wave H's fields; regenerate_unity_content.ps1 is the fix and this list is the diff:"
                + System.Environment.NewLine + string.Join(System.Environment.NewLine, problems.ToArray()));

            BossBalanceDefinition balance = AssetDatabase.LoadAssetAtPath<BossBalanceDefinition>("Assets/Bellwrought/Data/Bosses/BossBalance.asset");
            Assert.IsNotNull(balance, "BossBalance.asset did not load; the fight would fall back to defaults and this lane's menu would never be the one on disk");
            List<string> balanceProblems = new List<string>();
            balance.Validate(balanceProblems);
            Assert.IsEmpty(balanceProblems, "BossBalance.asset does not satisfy its own validator:"
                + System.Environment.NewLine + string.Join(System.Environment.NewLine, balanceProblems.ToArray()));
            Assert.IsTrue(balance.restUsesPerAttackOdds, "the shipping balance asset carries the Wave G control arm");
            Assert.AreEqual(BossBalanceDefinition.Defaults.RestMenuNoActWeight, balance.restMenuNoActWeight, "the asset's menu is not the ledger's menu");
            Assert.AreEqual(BossBalanceDefinition.Defaults.RestBackSeconds, balance.restBackSeconds, 1e-4f, "the asset's menu is not the ledger's menu");
        }

        // ------------------------------------------------------------------ the boss's voice (H3's cues, H4's publisher)

        /// <summary>
        /// WAVE H - SIX OF ELEVEN ATTACKS COULD NOT SPEAK, AND THE REASON WAS A CORRECT RULE.
        ///
        /// H3 authored and bound all eleven of Morrowfang's telegraph sounds and only five of them could ever be heard.
        /// <c>TelegraphStarted</c> carries the BRANCH's cue, and A4 §9 requires every branch with an undeflectable
        /// melee step to set that cue to the shared <c>floorcue.broken_ring</c> - so for those six the accessibility
        /// pulse was the only thing published and the hound's own voice had nowhere to go. Meanwhile each step's
        /// authored <c>AudioCueId</c> reached the Combat catalog row, where <c>AttackDefinition.AudioCue</c> has
        /// exactly one consumer in the whole project: <c>AttackValidator</c>, which checks that it exists. Eleven
        /// authored sounds wired to a validator and to nothing that plays anything.
        ///
        /// This fixture pins all three halves of the fix: a voice exists on every step, it is ADDITIVE to the
        /// accessibility cue rather than a replacement for it, and it reaches steps <c>TelegraphStarted</c>
        /// structurally cannot - a branch freezes once, and Broken Toll's fracture is its SECOND step.
        /// </summary>
        [Test]
        public void EveryStepSpeaksInTheBossOwnVoiceBesideTheAccessibilityCue()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4/H3 the boss's voice. `cue` is the accessibility channel A4 \u00a79 governs and this lane");
            sb.AppendLine("did not touch; `voice` is the hound's own sound, published as BossAudioCue at each step's own");
            sb.AppendLine("tell start. The rows marked **no** are the ones that could not be heard before.");
            sb.AppendLine();
            sb.AppendLine("| branch | step | index | accessibility cue | boss voice | reachable before? |");
            sb.AppendLine("|---|---|---|---|---|---|");
            HashSet<string> voices = new HashSet<string>();
            int pulseBranches = 0, midBranch = 0;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                bool pulse = b.CueId == BranchDefinition.BrokenRingFloorCue;
                if (pulse) pulseBranches++;
                for (int k = 0; k < b.Steps.Length; k++)
                {
                    MorrowfangStep st = b.Steps[k];
                    bool wasReachable = k == 0 && !pulse;
                    if (k > 0) midBranch++;
                    voices.Add(st.AudioCueId);
                    sb.AppendLine("| " + b.BranchId.Substring(b.BranchId.IndexOf('.') + 1)
                        + " | " + st.AttackId.Substring(st.AttackId.LastIndexOf('.') + 1)
                        + " | " + k + " | " + (string.IsNullOrEmpty(st.CueId) ? b.CueId : st.CueId)
                        + " | " + st.AudioCueId + " | " + (wasReachable ? "yes" : "**no**") + " |");

                    // 1. Every step speaks. A step with no voice falls back to a generic beep.
                    Assert.IsNotEmpty(st.AudioCueId, st.AttackId + " authors no boss voice, so its tell would be a generic beep");
                    // 2. ADDITIVE, never a replacement. The pulse is an accessibility affordance carrying
                    //    AccessibilityTag.Undeflectable that A4 section 9 requires; the voice must not be a second copy
                    //    of it, and must not have displaced it.
                    Assert.AreNotEqual(BranchDefinition.BrokenRingFloorCue, st.AudioCueId,
                        st.AttackId + ": its voice IS the shared undeflectable pulse, so the boss still says nothing of its own");
                }
                if (pulse)
                    Assert.AreEqual(BranchDefinition.BrokenRingFloorCue, b.CueId,
                        b.BranchId + ": the A4 section 9 accessibility cue was weakened; the voice is additive to it, not instead of it");
            }
            sb.AppendLine();
            sb.AppendLine("distinct boss voices: " + voices.Count + " | branches whose cue field is the shared pulse: "
                + pulseBranches + " (TelegraphStarted could never voice these) | mid-branch steps: "
                + midBranch + " (TelegraphStarted structurally cannot reach these at all)");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.GreaterOrEqual(voices.Count, 11, "fewer than eleven distinct telegraph sounds; H3 authored eleven");
            Assert.GreaterOrEqual(pulseBranches, 6,
                "fewer branches carry the shared undeflectable cue than the six A4 section 9 requires; something weakened the accessibility channel");

            // 3. The one the brief named: collar_break is a MID-BRANCH step, so TelegraphStarted - which fires once, at
            //    branch freeze - could never carry it under any authoring.
            MorrowfangBranch toll = MorrowfangAttackTable.Find(MorrowfangIds.BrokenToll);
            Assert.Greater(toll.Steps.Length, 1, "broken_toll is no longer multi-step, so the mid-branch voice path is untested");
            Assert.AreEqual(MorrowfangIds.CueCollarBreak, toll.Steps[1].AudioCueId,
                "broken_toll's fracture is not the step that carries collar_break");

            // 4. And the runtime carries it. The BranchDefinition -> BranchRuntime conversion is exactly where an
            //    authored field goes to die quietly, which is how this one died in the first place.
            BranchDefinition def = MorrowfangDataBuilder.CreateBranch(toll);
            try
            {
                BranchRuntime rt = def.ToRuntime(0);
                for (int k = 0; k < rt.Steps.Length; k++)
                    Assert.AreEqual(toll.Steps[k].AudioCueId, rt.Steps[k].VoiceCueId,
                        "step " + k + "'s voice did not survive the conversion the runtime actually reads");
            }
            finally
            {
                Object.DestroyImmediate(def);
            }
        }

        // ------------------------------------------------------------------ the export

        [Test]
        public void TheGeneratedExportRepresentsEveryMotionKindHonestly()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H4 the contract export. morrowfang-attacks.json wrote a single linear motion.forward");
            sb.AppendLine("taken from DistanceMetres, which is authored only for Lunge, Rush and Retreat - so a 4.5-11 m");
            sb.AppendLine("Pounce and a 3.5 m / 225-degree Arc both exported 0.00 metres of travel, and root nearly");
            sb.AppendLine("reported \"a pounce that travels zero metres\" from it. Wave F fixed the same export silently");
            sb.AppendLine("zeroing knockback, hitStop and impulse. Every kind is decomposed exactly now:");
            sb.AppendLine();
            sb.AppendLine("| step | kind | forward m | lateral m | path length m |");
            sb.AppendLine("|---|---|---|---|---|");
            HashSet<MorrowfangMotionKind> seen = new HashSet<MorrowfangMotionKind>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                for (int k = 0; k < all[i].Steps.Length; k++)
                {
                    MorrowfangStep s = all[i].Steps[k];
                    MorrowfangMotion m = s.Motion;
                    float lateral, forward;
                    m.PlanarDisplacement(out lateral, out forward);
                    seen.Add(m.Kind);
                    sb.AppendLine("| " + s.AttackId.Substring(s.AttackId.LastIndexOf('.') + 1)
                        + " | " + m.Kind + " | " + forward.ToString("0.000") + " | " + lateral.ToString("0.000")
                        + " | " + m.PathLengthMetres.ToString("0.000") + " |");

                    // THE RULE THIS FIXTURE EXISTS FOR: a motion that moves the boss may not export as a motion that
                    // does not. A plausible zero is worse than no number at all, and this file has now produced two
                    // wrong conclusions in two waves.
                    bool moves = m.Kind != MorrowfangMotionKind.None;
                    if (moves)
                    {
                        Assert.Greater(m.PathLengthMetres, 0f,
                            s.AttackId + " has motion kind " + m.Kind + " and exports zero travel");
                        Assert.Greater(Mathf.Abs(forward) + Mathf.Abs(lateral), 0f,
                            s.AttackId + " has motion kind " + m.Kind + " and exports a zero planar displacement");
                    }
                    else
                    {
                        Assert.AreEqual(0f, m.PathLengthMetres, 1e-5f, s.AttackId + " has no motion but exports travel");
                    }
                    // A kind whose travel is a RANGE must say so, or a reader takes the floor for the whole thing.
                    if (m.TravelIsARange)
                        Assert.Greater(m.MaxTargetMetres, m.MinTargetMetres,
                            s.AttackId + " declares a travel range with no range in it");
                }
            }
            sb.AppendLine();
            sb.AppendLine("kinds exercised by the authored table: " + string.Join(", ", System.Array.ConvertAll(new List<MorrowfangMotionKind>(seen).ToArray(), x => x.ToString())));
            TestContext.Out.WriteLine(sb.ToString());

            // Every kind the enum offers is either authored or explicitly not; a kind nobody exercises is a kind the
            // export has never been checked against.
            foreach (MorrowfangMotionKind kind in System.Enum.GetValues(typeof(MorrowfangMotionKind)))
            {
                if (kind == MorrowfangMotionKind.Retreat) continue;   // authored only as a PreMotion, exported as a qaTag
                Assert.IsTrue(seen.Contains(kind), "no authored step uses MorrowfangMotionKind." + kind
                    + ", so the export's handling of it has never been measured");
            }

            // The Arc is the case that used to read 0.00. Its exact displacement is r*(1-cos), -r*sin, and its path
            // length is r*theta; all three are checked against the closed form rather than against a copied number.
            MorrowfangStep arc = MorrowfangAttackTable.Find(MorrowfangIds.DraggingCircle).Steps[0];
            float lat, fwd;
            arc.Motion.PlanarDisplacement(out lat, out fwd);
            float r = arc.Motion.ArcRadiusMetres, th = arc.Motion.ArcDegrees * Mathf.Deg2Rad;
            Assert.AreEqual(r * (1f - Mathf.Cos(th)), fwd, 1e-3f, "the arc's forward component is not r(1-cos)");
            Assert.AreEqual(-r * Mathf.Sin(th), lat, 1e-3f, "the arc's lateral component is not -r sin");
            Assert.AreEqual(r * Mathf.Abs(arc.Motion.ArcDegrees) * Mathf.Deg2Rad, arc.Motion.PathLengthMetres, 1e-3f, "the arc's path length is not r*theta");
        }
    }
}
