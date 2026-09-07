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
        /// The bracket used to swing ~3x on one open question — does the player use their weapon's dedicated Break tools?
        /// Measuring the live fight closed half of it. The boss's recoveries average 1.00 s and none reaches 1.5 s, so the
        /// "punish windows and perfect guards only" reading now produces 0 Breaks for every archetype: a light chain landed
        /// in a 1 s window cannot outrun a 255 meter draining at 30/s. Break in this fight is bought with Answering Edge,
        /// Pommel Toll, Coffin Swing and Haft Check, and the reading that includes them is the only one that reproduces
        /// §15.7 at all. Under it the Vigil lands exactly in its 1-2 band; the Maul lands at 3/5/6 against a 2-3 band,
        /// which is the consequence of BALANCE §6.1's 1.32x multiplier stacking on §6.3's already-doubled Break values.
        /// That is B2's and root's call, so it is printed with its counterfactual rather than asserted or tuned away.
        /// The remaining unknown — how many openings a real player converts — still needs a capture.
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
            TestContext.WriteLine("    competent Vigil   " + avigMin + "/" + avigMed + "/" + avigMax + "   (§15.7 band 1-2)");
            TestContext.WriteLine("    Maul specialist   " + amaulMin + "/" + amaulMed + "/" + amaulMax + "   (§15.7 band 2-3)");
            TestContext.WriteLine("    ignores punishes  " + asloppyMin + "/" + asloppyMed + "/" + asloppyMax + "   (§15.7 band 0-1)");

            // TODO(F2-BRK): the 1.32x weapon Break multiplier (BALANCE §6.1) is applied by CombatResolver.RawBreak ON TOP of
            // per-weapon Break tables that already differ ~2x (maul.light1 35 vs vigil.light1 18). Under the only reading
            // that reaches §15.7's bands at all, that puts the Maul roughly 2x over its 2-3 band. The counterfactual is
            // printed so B2/root can decide with a number instead of an argument; nothing here is tuned around it.
            MorrowfangTuning.PlayerModel maulNoMultiplier = MorrowfangTuning.MaulSpecialistBreakSeeking();
            maulNoMultiplier.WeaponBreakMultiplier = 1.0f;
            int nmMin, nmMed, nmMax;
            MorrowfangTuning.ModelledBreakBracket(maulNoMultiplier, fight, out nmMin, out nmMed, out nmMax);
            TestContext.WriteLine("  counterfactual (aggressive Maul WITHOUT the 1.32x §6.1 multiplier)");
            TestContext.WriteLine("    Maul specialist   " + nmMin + "/" + nmMed + "/" + nmMax + "   (§15.7 band 2-3)");

            // 1. The band that is robust across every reading: ignoring punish windows never earns more than one Break.
            Assert.LessOrEqual(sloppyMax, 1, "§15.7: a player ignoring punish windows must see 0-1 Breaks; conservative model reached " + sloppyMax);
            Assert.LessOrEqual(asloppyMax, 1, "§15.7: a player ignoring punish windows must see 0-1 Breaks; aggressive model reached " + asloppyMax);

            // 2. MEASURED (Punish_WindowsAreShorterThanTheModelAssumed): the boss's recoveries average 1.00 s and never
            //    reach 1.5 s, so a light chain landed in a punish window cannot fill a 255 meter against 30/s recovery.
            //    Break in this fight is earned with the weapon's Break tools and perfect guards, not by punishing recoveries.
            //    This replaces the old assertion that the conservative reading reaches §15.7's bands: it does not, and that
            //    is a measurement, not a modelling choice.
            Assert.LessOrEqual(vigMed, 1, "punish-window pressure alone should not be a Break engine; conservative Vigil median " + vigMed);
            Assert.LessOrEqual(maulMed, 1, "punish-window pressure alone should not be a Break engine; conservative Maul median " + maulMed);

            // 3. The Grave Maul's identity is Break (BALANCE §6.5). Where the model can resolve the ordering at all, it holds.
            Assert.GreaterOrEqual(maulMed, vigMed, "conservative model: the Maul under-Broke the Vigil");
            Assert.Greater(amaulMed, avigMed, "aggressive model: the Maul did not out-Break the Vigil");

            // 4. The reading that does reach §15.7 puts the Vigil exactly in its band. That is the positive claim the fight
            //    can currently defend: a competent Vigil clear that uses Answering Edge / Pommel Toll Breaks Morrowfang 1-2 times.
            Assert.GreaterOrEqual(avigMed, 1, "§15.7: a competent normal clear should reach at least one Break; aggressive Vigil median " + avigMed);
            Assert.LessOrEqual(avigMed, 2, "§15.7: a competent normal clear should not exceed 2 Breaks; aggressive Vigil median " + avigMed);

            // 5. Break must remain an objective the player pursues, not a thing that happens to them (§16.1).
            Assert.LessOrEqual(avigMax, 4, "the meter is filling on its own; Break has stopped being a deliberate objective");
        }

        /// <summary>
        /// The Break model used to assume a 1.5 s (Vigil) / 1.9 s (Maul) punish window. The live fight says otherwise: over
        /// 180 s per phase the boss froze 63 / 55 attacks and offered 62 / 54 recoveries with a mean of 1.00 s / 1.05 s, and
        /// NOT ONE reached 1.5 s. This test re-derives that ceiling from the attack table itself, so the measurement cannot
        /// quietly stop being true when a recovery is retuned — and so the models can never again claim a window the fight
        /// does not author. Consequence for the Maul is in Break_ModelBracketsTheSpecBands: its light1+light2 chain needs a
        /// recovery of at least ~1.20 s, and exactly one Phase One branch (Collar Toll) offers one.
        /// </summary>
        [Test]
        public void Punish_WindowsAreShorterThanTheModelAssumed()
        {
            float longestOrdinary = 0f;
            int phaseOneMaulChainable = 0;
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            for (int i = 0; i < rows.Length; i++)
            {
                MorrowfangBranch row = rows[i];
                if ((row.Tags & BranchTag.Culmination) != 0) continue;   // the culmination fires once and is not the punish rhythm
                float recovery = row.Steps[row.Steps.Length - 1].RecoverySeconds;
                if (recovery > longestOrdinary) longestOrdinary = recovery;
                if (MorrowfangAttackTable.PhaseOneContains(row.BranchId) && recovery >= 1.20f) phaseOneMaulChainable++;
            }

            Assert.AreEqual(MorrowfangTuning.LongestOrdinaryRecoverySeconds, longestOrdinary, 1e-4f,
                "the longest authored recovery moved; the measured Break-model inputs need re-measuring");
            Assert.Less(longestOrdinary, 1.5f, "a recovery now reaches the 1.5 s the old Vigil model assumed; re-measure the model");
            Assert.AreEqual(1, phaseOneMaulChainable,
                "the number of Phase One recoveries long enough for a Maul light1+light2 chain changed; MaulSpecialist.PunishConversion was measured at " + MorrowfangTuning.MeasuredTwoHitShareMaul);

            MorrowfangTuning.PlayerModel[] models =
            {
                MorrowfangTuning.CompetentVigil(), MorrowfangTuning.MaulSpecialist(), MorrowfangTuning.PunishIgnorer(),
                MorrowfangTuning.CompetentVigilBreakSeeking(), MorrowfangTuning.MaulSpecialistBreakSeeking(), MorrowfangTuning.PunishIgnorerBreakSeeking(),
            };
            for (int i = 0; i < models.Length; i++)
                Assert.LessOrEqual(models[i].PunishWindowSeconds, longestOrdinary,
                    models[i].Name + " assumes a " + models[i].PunishWindowSeconds + " s punish window; the fight's longest recovery is " + longestOrdinary + " s");

            // and the attack cadence the model derives is the cadence the encounter actually produces (within 10%)
            float measured = 0.5f * (MorrowfangTuning.MeasuredAttacksPerMinutePhaseOne + MorrowfangTuning.MeasuredAttacksPerMinutePhaseTwo);
            Assert.AreEqual(measured, MorrowfangTuning.CompetentVigil().BossAttacksPerMinute, measured * 0.1f,
                "the model's assumed attack cadence no longer matches the measured one");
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
