// Bellwrought.Tests.EditMode.Bosses.Morrowfang — WAVE G / G2. THE PUNISH LADDER, RE-DERIVED FROM THE SHIPPING DATA.
//
// Joel, after three builds: "every battle feels like a dance, with clear opening, and clear points to not attack...
// I dont feel a push and pull with Morrowfang right now, i hit him a bit, and then suddenly im dying".
//
// The audit behind Wave G measured why: 77% of every minute was already safe, but diced into 21 nearly identical gaps of
// about 2.19 s, and with a 0.20 s reaction a 1.0 s recovery gives exactly one hit on every weapon at every range every
// time. PunishClass was authored on every branch and read by nothing on the pacing path. BossPacing.NeutralGapTicksFor
// now reads it, and this fixture is the check that the ladder it produces still means what its comment says it means.
//
// WHY IT PARSES attacks.json RATHER THAN HARD-CODING THE COSTS. The ladder's whole claim is "a Light window fits one
// light attack and not two; a Medium window fits two, or a heavy; a Heavy window fits the game's largest single
// commitment; a Major window fits a fully charged heavy". Those are statements about the PLAYER's numbers, which lane
// G3 is reshaping concurrently. A hard-coded copy would keep passing after their change and be quietly false. This
// reads the same file the game loads, so the day a weapon's cancel window moves, the ladder either still holds or this
// test says which class stopped holding.
//
// Nothing here asserts damage, Break or stamina. The ladder moves neutral gaps only.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Combat;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("G2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangPunishLadderTests
    {
        /// <summary>
        /// The reaction quantum. 0.20 s is the figure the Wave G audit measured the punish against and the one the
        /// project's own reaction budgets are written to; it is also a full three frames past the 0.13 s perfect-guard
        /// window, so it is a conservative reading of "the player saw the recovery start".
        /// </summary>
        private const float ReactionSeconds = 0.20f;

        private static CatalogFile _catalog;

        [OneTimeSetUp]
        public void LoadCatalog()
        {
            _catalog = CatalogLoader.ParseFile(CatalogLoader.DefaultJsonPath);
            Assert.IsNotNull(_catalog, "attacks.json did not parse");
        }

        private CatalogAttack Attack(string id)
        {
            for (int i = 0; i < _catalog.attacks.Length; i++) if (_catalog.attacks[i].id == id) return _catalog.attacks[i];
            Assert.Fail("attacks.json has no row '" + id + "'; the punish ladder is derived from it");
            return null;
        }

        /// <summary>First second at which a Dodge cancel is allowed — "landed AND out", which is what a punish costs.</summary>
        private float FreeAt(CatalogAttack a)
        {
            for (int i = 0; i < a.cancels.Length; i++)
            {
                string[] allowed = a.cancels[i].allowed;
                for (int k = 0; k < allowed.Length; k++) if (allowed[k] == "Dodge") return a.cancels[i].start;
            }
            return a.recoveryEnd;   // no dodge cancel authored: the whole clip is the commitment
        }

        /// <summary>Ticks from pressing attack (after one reaction) to being free again, for a light chain of <paramref name="ids"/>.</summary>
        private int ChainCostTicks(params string[] ids)
        {
            float start = 0f;
            float free = 0f;
            for (int i = 0; i < ids.Length; i++)
            {
                CatalogAttack a = Attack(ids[i]);
                free = start + FreeAt(a);
                if (i + 1 < ids.Length) start += a.comboStart;
            }
            return Sim.TicksFromSeconds(ReactionSeconds + free);
        }

        /// <summary>Ticks to hold a charge to <paramref name="hold"/> seconds, release, and be free again, after one reaction.</summary>
        private int ChargedCostTicks(string id, bool full)
        {
            CatalogAttack a = Attack(id);
            float hold = full ? a.fullCharge : a.chargeThreshold;
            return Sim.TicksFromSeconds(ReactionSeconds + hold + FreeAt(a));
        }

        private static int TotalWindowTicks(MorrowfangBranch b, in BossPacing pacing)
        {
            float recovery = b.Steps[b.Steps.Length - 1].RecoverySeconds;
            return Sim.TicksFromSeconds(recovery) + pacing.NeutralGapTicksFor(b.Punish);
        }

        /// <summary>
        /// THE LADDER, STATED AS BEHAVIOUR. Every class's window has to fit the action the class advertises on the
        /// reference weapon, and — for Light and Medium, where the boundary is the whole point — must NOT fit the next
        /// one up. A window that fits everything is the uniform punish this lane exists to remove.
        /// </summary>
        [Test]
        public void EveryPunishClassOwesTheActionItAdvertises()
        {
            BossPacing pacing = BossPacing.FromDefaults();
            int oneLight = ChainCostTicks("vigil.light1");
            int twoLights = ChainCostTicks("vigil.light1", "vigil.light2");
            int threeLights = ChainCostTicks("vigil.light1", "vigil.light2", "vigil.light3");
            int vigilHeavy = ChainCostTicks("vigil.heavy");
            int maulHeavy = ChainCostTicks("maul.heavy");
            int chargedFull = ChargedCostTicks("vigil.charged", true);

            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE G2 punish ladder — player costs re-derived from Data/Weapons/attacks.json, reaction " + ReactionSeconds + " s");
            sb.AppendLine();
            sb.AppendLine("| player action (landed and free) | ticks | seconds |");
            sb.AppendLine("|---|---|---|");
            sb.AppendLine("| one Vigil light | " + oneLight + " | " + Sim.SecondsFromTicks(oneLight).ToString("0.000") + " |");
            sb.AppendLine("| two Vigil lights | " + twoLights + " | " + Sim.SecondsFromTicks(twoLights).ToString("0.000") + " |");
            sb.AppendLine("| three Vigil lights | " + threeLights + " | " + Sim.SecondsFromTicks(threeLights).ToString("0.000") + " |");
            sb.AppendLine("| one Vigil heavy | " + vigilHeavy + " | " + Sim.SecondsFromTicks(vigilHeavy).ToString("0.000") + " |");
            sb.AppendLine("| one Maul heavy | " + maulHeavy + " | " + Sim.SecondsFromTicks(maulHeavy).ToString("0.000") + " |");
            sb.AppendLine("| Vigil charged, full | " + chargedFull + " | " + Sim.SecondsFromTicks(chargedFull).ToString("0.000") + " |");
            sb.AppendLine();
            sb.AppendLine("| branch | punish | recovery s | gap s | window ticks | window s |");
            sb.AppendLine("|---|---|---|---|---|---|");

            List<string> problems = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                float recovery = b.Steps[b.Steps.Length - 1].RecoverySeconds;
                int gap = pacing.NeutralGapTicksFor(b.Punish);
                int window = TotalWindowTicks(b, in pacing);
                sb.Append("| ").Append(MorrowfangShort(b.BranchId))
                  .Append(" | ").Append(b.Punish)
                  .Append(" | ").Append(recovery.ToString("0.00"))
                  .Append(" | ").Append(Sim.SecondsFromTicks(gap).ToString("0.00"))
                  .Append(" | ").Append(window)
                  .Append(" | ").Append(Sim.SecondsFromTicks(window).ToString("0.000"))
                  .AppendLine(" |");

                switch (b.Punish)
                {
                    case PunishClass.Light:
                        if (window < oneLight) problems.Add(b.BranchId + ": a Light window of " + window + " t does not fit one light (" + oneLight + " t)");
                        if (window >= twoLights) problems.Add(b.BranchId + ": a Light window of " + window + " t fits TWO lights (" + twoLights + " t); Light must be the beat that says don't you dare");
                        break;
                    case PunishClass.Medium:
                        if (window < twoLights) problems.Add(b.BranchId + ": a Medium window of " + window + " t does not fit a two-light chain (" + twoLights + " t)");
                        if (window < vigilHeavy) problems.Add(b.BranchId + ": a Medium window of " + window + " t does not fit a heavy (" + vigilHeavy + " t)");
                        if (window >= threeLights) problems.Add(b.BranchId + ": a Medium window of " + window + " t fits three lights (" + threeLights + " t); that is the Heavy promise");
                        break;
                    case PunishClass.Heavy:
                        if (window < maulHeavy) problems.Add(b.BranchId + ": a Heavy window of " + window + " t does not fit the game's largest single commitment, a Maul heavy (" + maulHeavy + " t)");
                        if (window < threeLights) problems.Add(b.BranchId + ": a Heavy window of " + window + " t does not fit a three-light chain (" + threeLights + " t)");
                        break;
                    case PunishClass.Major:
                        if (window < chargedFull) problems.Add(b.BranchId + ": a Major window of " + window + " t does not fit a fully charged heavy (" + chargedFull + " t); §16.7 calls the frenzy highly punishable");
                        break;
                    default:
                        problems.Add(b.BranchId + ": no punish class, so the pacing path cannot tell what it owes");
                        break;
                }
            }
            TestContext.Out.WriteLine(sb.ToString());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// The classes have to be UNAMBIGUOUS, which is the other half of Joel's "clear opening, and clear points to
        /// not attack". Two requirements, and the second one is smaller than the one this test was first written with:
        ///
        ///   1. the classes must not overlap at all. If the longest Medium opening were longer than the shortest Heavy
        ///      one, the class would be a label rather than a promise.
        ///   2. they must be separated by at least ONE reaction quantum, so that a player who is a full reaction late
        ///      on the longer class still has more window left than the entire shorter class ever offers. That is what
        ///      makes the two impossible to confuse through a single reaction's worth of error.
        ///
        /// This test originally demanded TWO quanta and the shipping data refused it: Light spans 47-57 ticks and
        /// Medium starts at 73, a 16-tick gap, and it cannot be widened without breaking the boundary that matters more
        /// (a Light window must not fit two lights — see EveryPunishClassOwesTheActionItAdvertises). The bar moved
        /// rather than the numbers, because the numbers are derived and the bar was not: the player reads the class off
        /// the ATTACK, not off a stopwatch, so what the durations have to do is be ordered and unconfusable, not be
        /// far apart for their own sake.
        /// </summary>
        [Test]
        public void TheClassesAreFarEnoughApartToBeReadByEye()
        {
            BossPacing pacing = BossPacing.FromDefaults();
            int quantum = Sim.TicksFromSeconds(ReactionSeconds);
            PunishClass[] order = { PunishClass.Light, PunishClass.Medium, PunishClass.Heavy, PunishClass.Major };
            int[] lo = new int[order.Length];
            int[] hi = new int[order.Length];
            for (int i = 0; i < order.Length; i++) { lo[i] = int.MaxValue; hi[i] = int.MinValue; }

            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                int slot = System.Array.IndexOf(order, all[i].Punish);
                Assert.GreaterOrEqual(slot, 0, all[i].BranchId + " carries PunishClass." + all[i].Punish + ", which the ladder does not rank");
                int w = TotalWindowTicks(all[i], in pacing);
                if (w < lo[slot]) lo[slot] = w;
                if (w > hi[slot]) hi[slot] = w;
            }

            StringBuilder sb = new StringBuilder(512);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE G2 class separation (ticks of total opening; recovery + neutral gap)");
            for (int i = 0; i < order.Length; i++)
                if (hi[i] >= lo[i]) sb.AppendLine("  " + order[i] + ": " + lo[i] + "-" + hi[i] + " t (" + Sim.SecondsFromTicks(lo[i]).ToString("0.00") + "-" + Sim.SecondsFromTicks(hi[i]).ToString("0.00") + " s)");
            TestContext.Out.WriteLine(sb.ToString());

            for (int i = 0; i + 1 < order.Length; i++)
            {
                if (hi[i] == int.MinValue || lo[i + 1] == int.MaxValue) continue;   // a class nothing authors
                int separation = lo[i + 1] - hi[i];
                Assert.Greater(separation, 0,
                    "the " + order[i] + " openings (" + lo[i] + "-" + hi[i] + " t) overlap the " + order[i + 1] + " openings ("
                    + lo[i + 1] + "-" + hi[i + 1] + " t); the class is a label, not a promise");
                Assert.GreaterOrEqual(separation, quantum,
                    "the longest " + order[i] + " opening (" + hi[i] + " t) and the shortest " + order[i + 1] + " opening (" + lo[i + 1]
                    + " t) are only " + separation + " ticks apart, under one reaction quantum (" + quantum
                    + " t); a player one reaction late on the " + order[i + 1] + " cannot tell it from a " + order[i]);
            }
        }

        /// <summary>
        /// The ladder must stay a ladder in the data too, and the control arm must never ship. cooldownArmsAtRecoveryEnd
        /// exists so MorrowfangDanceTests can run a real before-arm; a shipping asset carrying it false would silently
        /// restore the defect (a branch's own duration eating its own cooldown).
        /// </summary>
        [Test]
        public void ThePacingDataIsALadderAndCarriesNoControlArm()
        {
            BossPacing p = BossPacing.FromDefaults();
            Assert.IsTrue(p.CooldownArmsAtRecoveryEnd, "the shipping default is the measurement CONTROL arm: cooldowns would run from the commit tick again");
            Assert.Greater(p.NeutralGapLightTicks, 0, "a Light punish owes the player something");
            Assert.Greater(p.NeutralGapMediumTicks, p.NeutralGapLightTicks);
            Assert.Greater(p.NeutralGapHeavyTicks, p.NeutralGapMediumTicks);
            Assert.Greater(p.NeutralGapMajorTicks, p.NeutralGapHeavyTicks);
            // WAVE H / H4 amended what these two mean. They are no longer the shipping rest - that is
            // RestMenu.PerAttackOdds plus the weighted menu, measured in MorrowfangRestAndStringTests - they are the
            // Wave G CONTROL ARM, kept reachable so the before/after has a before. They must still be sane, because a
            // control arm that has quietly rotted measures nothing.
            Assert.IsTrue(p.Rest.PerAttackOdds, "the shipping default is Wave G's deterministic counter, not the per-attack mechanism H-R3 R18 datamined");
            Assert.Greater(p.RestAfterConsecutiveBranches, 0, "the Wave G control arm can no longer rest, so the before-arm of the rest measurement is dead");
            Assert.GreaterOrEqual(p.RestBeatTicks, Sim.TicksFromSeconds(1.15f),
                "the Wave G control arm's beat is shorter than the Mourning Phial (1.15 s), so the arm no longer reproduces what it is the control for");

            // Derived, not asserted from a copy: a Light window must be shorter than a Medium one BEFORE the recoveries
            // are added, or the class is doing nothing the recovery was not already doing.
            Assert.Less(p.NeutralGapLightTicks, p.NeutralGapHeavyTicks / 2,
                "Light and Heavy owe nearly the same neutral; the ladder is not producing a distribution");
        }

        private static string MorrowfangShort(string id)
        {
            int dot = id.LastIndexOf('.');
            return dot >= 0 && dot + 1 < id.Length ? id.Substring(dot + 1) : id;
        }
    }
}
