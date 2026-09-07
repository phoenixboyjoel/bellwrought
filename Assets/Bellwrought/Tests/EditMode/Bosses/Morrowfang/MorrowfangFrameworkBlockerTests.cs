// Bellwrought.Tests.EditMode.Bosses.Morrowfang — a PIN on a shared-framework defect that blocks every boss in the game,
// plus the minimal test-local workaround the other fixtures need until it is fixed.
//
// THE DEFECT. Scripts/Bosses/BossDefinition.cs:97 reads
//
//     if (!IdRules.IsValidId(bossId) || bossId.IndexOf('.') >= 0) problems.Add(... "must be a single lowercase token");
//
// IdRules.IsValidId ends with `return segments >= 1`, i.e. it requires AT LEAST ONE DOT. The second clause forbids a dot.
// The two conditions are mutually exclusive, so NO bossId can ever validate, BossDefinition.ToRuntime returns null for
// every boss, and BossEncounter.EnsureBuilt refuses to build. Morrowfang is the project's first BossDefinition, so
// nothing had exercised this path before. The one-line fix is in the C2 report as shared-contract request 1.
//
// This file is deliberately noisy about it: the pin below fails the moment the defect is fixed, which is the signal to
// delete this file and let the other fixtures go back through BossDefinition.ToRuntime.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangFrameworkBlockerTests
    {
        /// <summary>
        /// Fails when the defect is fixed. That is the point: a green pin means the workaround below is still needed, and
        /// a red pin means delete this whole file.
        /// </summary>
        [Test]
        public void Framework_BossIdValidatorIsUnsatisfiable_DeleteThisFileWhenFixed()
        {
            // Every shape a bossId could take.
            const string fixedMessage =
                "BossDefinition.cs:97 accepts a bossId again — the framework blocker is FIXED. "
                + "Delete Tests/EditMode/Bosses/Morrowfang/MorrowfangFrameworkBlockerTests.cs and change the Morrowfang "
                + "fixtures back to BossDefinition.ToRuntime(problems).";

            Assert.IsTrue(IdRules.IsValidId("morrowfang.hound"), "a dotted id should pass IsValidId");
            Assert.IsFalse(IdRules.IsValidId("morrowfang"), fixedMessage);
            Assert.IsFalse(SatisfiesBossIdRule("morrowfang"), fixedMessage);
            Assert.IsFalse(SatisfiesBossIdRule("morrowfang.hound"), fixedMessage);
            Assert.IsFalse(SatisfiesBossIdRule(""), fixedMessage);
            Assert.IsFalse(SatisfiesBossIdRule("a"), fixedMessage);
        }

        private static bool SatisfiesBossIdRule(string bossId)
        {
            return IdRules.IsValidId(bossId) && bossId.IndexOf('.') < 0;
        }

        /// <summary>The Morrowfang data is clean apart from the framework defect: the ONLY validation problem is that one.</summary>
        [Test]
        public void MorrowfangData_HasNoProblemsExceptTheFrameworkBlocker()
        {
            List<BranchDefinition> branches;
            PhaseDefinition p1, p2;
            BossDefinition boss = MorrowfangDataBuilder.BuildInMemory(out branches, out p1, out p2);
            try
            {
                List<string> problems = new List<string>();
                boss.Validate(problems);
                // The blocker is FIXED (root, 2026-09-06): BossDefinition asked IdRules.IsValidId - the DOTTED grammar,
                // which requires at least one dot - about a single-token bossId and then also forbade the dot, so no boss
                // id could ever validate and ToRuntime returned null for every boss. It now asks IdRules.IsValidToken.
                // This test was written to fail the moment that was fixed; it now pins the data being clean instead.
                Assert.IsEmpty(problems, "Morrowfang data must validate clean:\n" + string.Join("\n", problems));
            }
            finally
            {
                MorrowfangTestRuntime.Destroy(boss, branches, p1, p2);
            }
        }
    }

    /// <summary>
    /// Builds the same BossRuntime that BossDefinition.ToRuntime builds, through the same public converters. It existed
    /// because the boss-level validator could not pass; that is fixed, and MorrowfangBrainTests now goes through
    /// ToRuntime. Kept only because it lets a test assemble a runtime from in-memory definitions without an asset.
    /// </summary>
    internal static class MorrowfangTestRuntime
    {
        public static BossRuntime Build(BossDefinition boss, List<BranchDefinition> branchDefs, PhaseDefinition phaseOne, PhaseDefinition phaseTwo)
        {
            BranchRuntime[] branches = new BranchRuntime[branchDefs.Count];
            for (int i = 0; i < branches.Length; i++) branches[i] = branchDefs[i].ToRuntime(i);

            PhaseDefinition[] defs = { phaseOne, phaseTwo };
            PhaseRuntime[] phases = new PhaseRuntime[defs.Length];
            float entry = boss.maxHealth;
            for (int p = 0; p < defs.Length; p++)
            {
                PhaseDefinition ph = defs[p];
                PhaseRuntime r = new PhaseRuntime
                {
                    Index = ph.index,
                    EntryAbsoluteHp = entry,
                    NextEntryAbsoluteHp = p == defs.Length - 1 ? 0f : BossDefinition.ResolveHealthFloor(ph, boss.maxHealth),
                    TransitionTicks = Sim.TicksFromSeconds(ph.transitionFirstViewSeconds),
                    TransitionSkipEarliestTicks = Sim.TicksFromSeconds(ph.transitionSkipEarliestSeconds),
                    BreakOnEnter = ph.breakOnEnter,
                    MaxNeutralSeconds = ph.maxNeutralSeconds,
                    AcquireTurnRateScale = ph.acquireTurnRateScale,
                    DefaultReposition = ph.defaultReposition,
                    CulminationRepeat = ph.culminationRepeat,
                    CulminationCooldownTicks = Sim.TicksFromSeconds(ph.culminationCooldownSeconds),
                };
                r.PoolBranchIndices = new int[ph.attackPool.Length];
                for (int i = 0; i < ph.attackPool.Length; i++) r.PoolBranchIndices[i] = branchDefs.IndexOf(ph.attackPool[i]);
                r.NoConsecutiveGroupHashes = new int[ph.noConsecutiveGroups == null ? 0 : ph.noConsecutiveGroups.Length];
                for (int i = 0; i < r.NoConsecutiveGroupHashes.Length; i++) r.NoConsecutiveGroupHashes[i] = StableHash.Of(ph.noConsecutiveGroups[i]);
                r.IdleBreakerBranchIndex = ph.idleBreaker == null ? -1 : branchDefs.IndexOf(ph.idleBreaker);
                r.CulminationBranchIndex = ph.culmination == null ? -1 : branchDefs.IndexOf(ph.culmination);
                r.CulminationThresholdHp = ph.culmination == null ? 0f : UnityEngine.Mathf.Round(boss.maxHealth * ph.culminationHealthFraction);
                phases[p] = r;
                entry = r.NextEntryAbsoluteHp;
            }

            BreakProfile bp = boss.breakProfile;
            BreakTuning bt = new BreakTuning(bp.threshold, Sim.TicksFromSeconds(bp.recoveryDelaySeconds), bp.recoveryPerSecond / Sim.TickHz,
                Sim.TicksFromSeconds(bp.breakStaggerSeconds), Sim.TicksFromSeconds(bp.riposteSeconds), Sim.TicksFromSeconds(bp.getUpSeconds),
                bp.riposteWeakPointHealthMultiplier, Sim.TicksFromSeconds(bp.riposteWeakPointSeconds));
            BossLifecycleTiming lt = new BossLifecycleTiming(Sim.TicksFromSeconds(boss.introSeconds), Sim.TicksFromSeconds(boss.impactStaggerSeconds),
                Sim.TicksFromSeconds(boss.deathSeconds), Sim.TicksFromSeconds(boss.deathFreezeSeconds));

            return new BossRuntime(boss.bossId, boss.maxHealth, branches, phases, bt, lt,
                boss.balance != null ? boss.balance.ToBrainTuning() : BrainTuning.FromDefaults(),
                boss.balance != null ? boss.balance.ToPacing() : BossPacing.FromDefaults(),
                boss.arenaRadius, boss.arenaCenter, boss.bodyRadius, boss.chestHeight, boss.hurtboxes);
        }

        public static void Destroy(BossDefinition boss, List<BranchDefinition> branches, PhaseDefinition p1, PhaseDefinition p2)
        {
            for (int i = 0; i < branches.Count; i++) UnityEngine.Object.DestroyImmediate(branches[i]);
            UnityEngine.Object.DestroyImmediate(p1);
            UnityEngine.Object.DestroyImmediate(p2);
            UnityEngine.Object.DestroyImmediate(boss);
        }
    }
}
