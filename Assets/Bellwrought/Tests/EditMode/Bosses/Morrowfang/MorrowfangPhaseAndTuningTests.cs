// Bellwrought.Tests.EditMode.Bosses.Morrowfang — the two claims the Golden Boss has to be able to defend on paper before
// anyone plays it: that Phase Two is a different fight (§15.8) and that the health and Break numbers produce the fight
// §15.1 and §15.7 describe. The Break test drives the SHIPPING BreakMeterModel, so it is the fight's own arithmetic.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangPhaseAndTuningTests
    {
        // ---------------------------------------------------------------- §15.8 "a phase is not the same moves faster"

        /// <summary>Phase Two must add or transform behaviour. It adds four branches and retires one.</summary>
        [Test]
        public void PhaseTwo_AddsBehaviourAndRetiresBehaviour()
        {
            List<string> added = new List<string>();
            for (int i = 0; i < MorrowfangAttackTable.PhaseTwoPool.Length; i++)
                if (!MorrowfangAttackTable.PhaseOneContains(MorrowfangAttackTable.PhaseTwoPool[i])) added.Add(MorrowfangAttackTable.PhaseTwoPool[i]);

            CollectionAssert.AreEquivalent(
                new[] { MorrowfangIds.TwinPounce, MorrowfangIds.BrokenToll, MorrowfangIds.ChainReversal, MorrowfangIds.FirstTollFrenzy },
                added, "Phase Two's additions are not the four §16.7 authors");

            Assert.IsTrue(MorrowfangAttackTable.PhaseOneContains(MorrowfangIds.CollarToll));
            Assert.IsFalse(MorrowfangAttackTable.PhaseTwoContains(MorrowfangIds.CollarToll),
                "§16.7: Broken Toll REPLACES Collar Toll; leaving both in the pool would make Phase Two merely additive");
        }

        /// <summary>
        /// The negative half of §15.8, and the one that is easy to get wrong: nothing Phase One taught the player may be
        /// silently sped up. Every branch shared by both pools is literally the same authored row, so its tell, its active
        /// window and its recovery are identical in both phases by construction.
        /// </summary>
        [Test]
        public void PhaseTwo_DoesNotSpeedUpAnythingPhaseOneTaught()
        {
            for (int i = 0; i < MorrowfangAttackTable.PhaseTwoPool.Length; i++)
            {
                string id = MorrowfangAttackTable.PhaseTwoPool[i];
                if (!MorrowfangAttackTable.PhaseOneContains(id)) continue;
                MorrowfangBranch b = MorrowfangAttackTable.Find(id);
                Assert.AreEqual(1, b.Phase, id + " is shared by both pools, so it must be authored once, in Phase One");
                for (int s = 0; s < b.Steps.Length; s++)
                    Assert.Greater(b.Steps[s].TellSeconds + b.Steps[s].GapBeforeSeconds, 0f, id + "[" + s + "] would arrive with no warning");
            }
        }

        /// <summary>
        /// The only "faster" in Phase Two is the acquisition turn rate (§16.6 "the shorter chain enables faster direction
        /// changes"). That is neutral-state facing, not attack speed: the commitment rate scales with it and stays at 40%,
        /// and no active window is touched. If this ever exceeds a facing change, Phase Two has become "the same moves faster".
        /// </summary>
        [Test]
        public void PhaseTwo_OnlyFasterThingIsFacing()
        {
            Assert.AreEqual(1.00f, MorrowfangTuning.PhaseOneAcquireTurnRateScale, 1e-4f);
            Assert.AreEqual(1.25f, MorrowfangTuning.PhaseTwoAcquireTurnRateScale, 1e-4f);
            Assert.Less(MorrowfangTuning.PhaseTwoAcquireTurnRateScale, 1.5f,
                "beyond 1.5× the acquisition turn stops reading as a body turn and starts reading as snapping");

            // Phase Two's own branches are not quicker than Phase One's equivalents; they are longer commitments.
            MorrowfangBranch pounce = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce);
            MorrowfangBranch twin = MorrowfangAttackTable.Find(MorrowfangIds.TwinPounce);
            Assert.GreaterOrEqual(twin.Steps[0].TellSeconds, pounce.Steps[0].TellSeconds, "the phase-signature pounce must not have a shorter tell");
            Assert.Greater(twin.TotalSeconds, pounce.TotalSeconds, "Twin Pounce is a longer commitment, not a faster one");

            MorrowfangBranch toll = MorrowfangAttackTable.Find(MorrowfangIds.CollarToll);
            MorrowfangBranch broken = MorrowfangAttackTable.Find(MorrowfangIds.BrokenToll);
            Assert.AreEqual(toll.Steps[0].TellSeconds, broken.Steps[0].TellSeconds, 1e-4f, "the toll tell is the same beat in both phases");
        }

        /// <summary>§16.7: Twin Pounce is never followed immediately by Shoulder Rush (A4 M7: it kills from full health).</summary>
        [Test]
        public void PhaseTwo_ForbidsTheChainThatKillsFromFullHealth()
        {
            MorrowfangBranch twin = MorrowfangAttackTable.Find(MorrowfangIds.TwinPounce);
            CollectionAssert.Contains(twin.ForbiddenSuccessors, MorrowfangIds.ShoulderRush);
            MorrowfangBranch rush = MorrowfangAttackTable.Find(MorrowfangIds.ShoulderRush);
            CollectionAssert.Contains(rush.ForbiddenPredecessors, MorrowfangIds.TwinPounce);

            // Both halves are authored so the rule survives either branch being edited alone.
            float worst = 28f + 28f + 32f;
            Assert.Greater(worst, 65f, "this is exactly the true-combo cap the rule exists to protect (BALANCE §5)");
        }

        /// <summary>§16.7: the culmination is finite, forced, and cannot recur.</summary>
        [Test]
        public void Culmination_IsForcedOnceAndIsAuthoredToEnd()
        {
            MorrowfangBranch frenzy = MorrowfangAttackTable.Find(MorrowfangIds.FirstTollFrenzy);
            Assert.AreNotEqual(BranchTag.None, frenzy.Tags & BranchTag.Culmination);
            Assert.AreEqual(0f, frenzy.BaseWeight, "a culmination is forced by rule, never weighted");
            Assert.AreEqual(4, frenzy.Steps.Length, "§16.7 authors rake, opposite rake, delayed bite, then the conditional rush");
            Assert.AreEqual(PunishClass.Major, frenzy.Punish, "§16.7: 'highly punishable at the end'");

            MorrowfangStep rush = frenzy.Steps[3];
            Assert.AreEqual(StepConditionKind.PlayerInDistanceBand, rush.Condition, "§16.7: the rush happens only if the player remains at midrange");
            Assert.AreEqual(6.0f, rush.ConditionMin, 1e-4f);
            Assert.AreEqual(14.0f, rush.ConditionMax, 1e-4f);

            // If the rush is skipped, the bite's recovery becomes the branch's recovery — the sequence must still end open.
            Assert.GreaterOrEqual(frenzy.Steps[2].RecoverySeconds, 1.4f,
                "with the rush skipped this is the whole ending; anything shorter and the culmination has no full stop");
        }

        // ---------------------------------------------------------------- §15.7 health and Break

        [Test]
        public void Health_IsInsideTheSpecBandAndMatchesTheLedger()
        {
            Assert.GreaterOrEqual(MorrowfangTuning.MaxHealth, 1050f, "§15.7 Morrowfang band");
            Assert.LessOrEqual(MorrowfangTuning.MaxHealth, 1250f, "§15.7 Morrowfang band");
            Assert.AreEqual(1180f, MorrowfangTuning.MaxHealth, 1e-4f, "BALANCE §7 and §16.4 both say 1,180");
            Assert.AreEqual(649f, MorrowfangTuning.PhaseTwoEntryHealth, 1e-4f, "55% of 1,180");
            Assert.AreEqual(212f, MorrowfangTuning.CulminationHealth, 1e-4f, "18% of 1,180");
        }

        /// <summary>§15.1: a clean repeat clear is 2.5–4.5 minutes of active fighting, and no phase exceeds 2.5 minutes.</summary>
        [Test]
        public void FightLength_LandsInTheSpecWindow()
        {
            float seconds = MorrowfangTuning.ModelledClearSeconds(MorrowfangTuning.CompetentVigil());
            Assert.GreaterOrEqual(seconds, 150f, "modelled clean clear is faster than §15.1's 2.5 minutes: " + seconds + " s");
            Assert.LessOrEqual(seconds, 270f, "modelled clean clear is slower than §15.1's 4.5 minutes: " + seconds + " s");

            // Neither phase may become a slog on its own.
            float phaseOne = seconds * (1f - MorrowfangTuning.PhaseTwoHealthFraction);
            float phaseTwo = seconds * MorrowfangTuning.PhaseTwoHealthFraction;
            Assert.LessOrEqual(phaseOne, 150f, "§15.1: no phase over 2.5 minutes");
            Assert.LessOrEqual(phaseTwo, 150f, "§15.1: no phase over 2.5 minutes");

            // The Maul must not be twenty per cent slower or faster than the Vigil (§13.4 weapon balance target).
            float maul = MorrowfangTuning.ModelledClearSeconds(MorrowfangTuning.MaulSpecialist());
            float ratio = maul > seconds ? maul / seconds : seconds / maul;
            Assert.LessOrEqual(ratio, 1.20f, "clear times must stay within ~20% across weapons (§13.4): vigil " + seconds + " s vs maul " + maul + " s");
        }

        /// <summary>
        /// §15.7's three Break bands, run through the shipping BreakMeterModel over each described player's timeline,
        /// over 21 jittered seeds so the answer is a bracket rather than a phase-locked coincidence.
        ///
        /// This test asserts only what the model can honestly decide. The model's output moves by roughly 3x depending on
        /// whether the described player uses their weapon's dedicated Break tools, so "exactly 1-2 Breaks" is not a claim
        /// a model can settle — a capture is. What IS decidable, and is asserted: the ordering (the Maul out-Breaks the
        /// Vigil in both readings), the floor (a player ignoring punish windows never gets more than one), and the
        /// conservative reading's upper bound on a competent clear. The brackets are printed as evidence.
        /// </summary>
        [Test]
        public void Break_ModelBracketsTheSpecBands()
        {
            float fight = MorrowfangTuning.ModelledClearSeconds(MorrowfangTuning.CompetentVigil());

            int vigMin, vigMed, vigMax;
            int maulMin, maulMed, maulMax;
            int sloppyMin, sloppyMed, sloppyMax;
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.CompetentVigil(), fight, out vigMin, out vigMed, out vigMax);
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.MaulSpecialist(), fight, out maulMin, out maulMed, out maulMax);
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.PunishIgnorer(), fight, out sloppyMin, out sloppyMed, out sloppyMax);

            int avigMin, avigMed, avigMax;
            int amaulMin, amaulMed, amaulMax;
            int asloppyMin, asloppyMed, asloppyMax;
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.CompetentVigilBreakSeeking(), fight, out avigMin, out avigMed, out avigMax);
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.MaulSpecialistBreakSeeking(), fight, out amaulMin, out amaulMed, out amaulMax);
            MorrowfangTuning.ModelledBreakBracket(MorrowfangTuning.PunishIgnorerBreakSeeking(), fight, out asloppyMin, out asloppyMed, out asloppyMax);

            TestContext.WriteLine("Morrowfang Break model over a " + fight.ToString("0") + " s fight, 21 jittered seeds (min/median/max):");
            TestContext.WriteLine("  conservative (punish windows + perfect guards only)");
            TestContext.WriteLine("    competent Vigil   " + vigMin + "/" + vigMed + "/" + vigMax + "   (§15.7 band 1-2)");
            TestContext.WriteLine("    Maul specialist   " + maulMin + "/" + maulMed + "/" + maulMax + "   (§15.7 band 2-3)");
            TestContext.WriteLine("    ignores punishes  " + sloppyMin + "/" + sloppyMed + "/" + sloppyMax + "   (§15.7 band 0-1)");
            TestContext.WriteLine("  aggressive (adds Pommel Toll / Haft Check / guard counters)");
            TestContext.WriteLine("    competent Vigil   " + avigMin + "/" + avigMed + "/" + avigMax);
            TestContext.WriteLine("    Maul specialist   " + amaulMin + "/" + amaulMed + "/" + amaulMax);
            TestContext.WriteLine("    ignores punishes  " + asloppyMin + "/" + asloppyMed + "/" + asloppyMax);

            // 1. The band that is robust across both readings: ignoring punish windows never earns more than one Break.
            Assert.LessOrEqual(sloppyMax, 1, "§15.7: a player ignoring punish windows must see 0-1 Breaks; conservative model reached " + sloppyMax);
            Assert.LessOrEqual(asloppyMax, 1, "§15.7: a player ignoring punish windows must see 0-1 Breaks; aggressive model reached " + asloppyMax);

            // 2. The Grave Maul's identity is Break (BALANCE §6.5). It must out-Break the Vigil under both readings.
            Assert.Greater(maulMed, vigMed, "conservative model: the Maul did not out-Break the Vigil");
            Assert.Greater(amaulMed, avigMed, "aggressive model: the Maul did not out-Break the Vigil");

            // 3. The conservative reading is the §15.7 wording ("punish windows", "precision"), so its upper bounds bind.
            Assert.LessOrEqual(vigMed, 2, "§15.7: a competent normal clear should not exceed 2 Breaks; conservative median " + vigMed);
            Assert.GreaterOrEqual(maulMed, 2, "§15.7: Grave Maul mastery should reach at least 2 Breaks; conservative median " + maulMed);

            // 4. Break must remain an objective the player pursues, not a thing that happens to them (§16.1).
            Assert.LessOrEqual(vigMax, 4, "the meter is filling on its own; Break has stopped being a deliberate objective");
        }

        [Test]
        public void Break_ProfileMatchesTheSpecAndTheLedger()
        {
            Assert.AreEqual(255f, MorrowfangTuning.BreakThreshold, 1e-4f, "§16.4");
            Assert.AreEqual(3.2f, MorrowfangTuning.BreakRecoveryDelaySeconds, 1e-4f, "§16.4");
            Assert.AreEqual(30f, MorrowfangTuning.BreakRecoveryPerSecond, 1e-4f, "§16.4");
            Assert.AreEqual(2.4f, MorrowfangTuning.RiposteSeconds, 1e-4f, "§16.8 '2.4-second punish'");
            Assert.AreEqual(1.15f, MorrowfangTuning.RiposteWeakPointHealthMultiplier, 1e-4f, "§16.8");
            Assert.AreEqual(1.4f, MorrowfangTuning.RiposteWeakPointSeconds, 1e-4f, "§16.8");

            Assert.GreaterOrEqual(MorrowfangTuning.RiposteSeconds, BossBalanceDefinition.Defaults.BreakPunishMinSeconds);
            Assert.LessOrEqual(MorrowfangTuning.RiposteSeconds, BossBalanceDefinition.Defaults.BreakPunishMaxSeconds);
            Assert.LessOrEqual(MorrowfangTuning.RiposteWeakPointSeconds, MorrowfangTuning.RiposteSeconds);
        }

        /// <summary>§16.8: the Break is earned at the head end. The hurtboxes have to say so, or the design is only prose.</summary>
        [Test]
        public void Hurtboxes_MakeTheFrontTheBreakOpportunity()
        {
            HurtboxCapsule[] boxes = MorrowfangTuning.Hurtboxes();
            float head = 0f, collar = 0f, shoulder = 0f, body = 0f, haunch = 0f;
            for (int i = 0; i < boxes.Length; i++)
            {
                switch (boxes[i].id)
                {
                    case "head": head = boxes[i].breakMultiplier; break;
                    case "collar": collar = boxes[i].breakMultiplier; break;
                    case "shoulder": shoulder = boxes[i].breakMultiplier; break;
                    case "body": body = boxes[i].breakMultiplier; break;
                    case "haunch": haunch = boxes[i].breakMultiplier; break;
                }
            }
            Assert.Greater(collar, head, "the cracked collar is the fight's named weak point (§16.2, §16.8)");
            Assert.Greater(head, shoulder);
            Assert.Greater(shoulder, body);
            Assert.Greater(body, haunch, "attacking the safe end must be the worse Break trade");

            // §16.8's riposte bonus reaches head and shoulder zones; the collar has to be one of them to matter.
            for (int i = 0; i < boxes.Length; i++)
            {
                if (boxes[i].id != "collar") continue;
                Assert.AreEqual(HurtZone.Shoulder, boxes[i].zone, "the collar must sit in a zone BossHealth.ZoneMultiplier boosts during a Break window");
                Assert.AreEqual(SurfaceFamily.Brass, boxes[i].surface, "§11.6: Morrowfang's accent is old brass, and the impact sound must say so");
            }
        }

        /// <summary>No boss attack may take the player from full health in one uninterrupted authored sequence (BALANCE §5).</summary>
        [Test]
        public void NoAuthoredSequenceIsATrueComboOverTheCap()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                float total = 0f;
                for (int s = 0; s < all[i].Steps.Length; s++) total += all[i].Steps[s].Damage;
                Assert.LessOrEqual(total, 100f, all[i].BranchId + " deals " + total + " across one branch — a full-health kill (§15.7 forbids it on Standard)");
                if (all[i].Steps.Length > 1)
                    Assert.LessOrEqual(total, 91f, all[i].BranchId + " is a multi-step sequence dealing " + total + "; the true-combo ceiling is 65 plus a communicated failure");
            }
        }
    }
}
