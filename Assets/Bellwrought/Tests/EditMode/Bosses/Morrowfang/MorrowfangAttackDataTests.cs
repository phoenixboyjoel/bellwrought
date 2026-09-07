// Bellwrought.Tests.EditMode.Bosses.Morrowfang — the §15.3 telegraph specification is complete and internally honest,
// and the numbers still say what BALANCE.md §7.1 says. These tests read the shipping table, not a copy of it.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangAttackDataTests
    {
        [Test]
        public void Table_HasEveryAttackTheSpecAuthors()
        {
            string[] expected =
            {
                MorrowfangIds.BellJawSnap, MorrowfangIds.ForeclawRake, MorrowfangIds.RakeBiteDelay,
                MorrowfangIds.ChainPounce, MorrowfangIds.DraggingCircle, MorrowfangIds.CollarToll,
                MorrowfangIds.ShoulderRush, MorrowfangIds.TwinPounce, MorrowfangIds.BrokenToll,
                MorrowfangIds.ChainReversal, MorrowfangIds.FirstTollFrenzy,
            };
            for (int i = 0; i < expected.Length; i++)
                Assert.IsNotNull(MorrowfangAttackTable.Find(expected[i]), "spec §16.5/§16.7 attack missing from the table: " + expected[i]);
            Assert.AreEqual(expected.Length, MorrowfangAttackTable.All.Length, "the table has attacks the spec does not author");
        }

        /// <summary>
        /// §15.2: identity comes from what a boss emphasises AND omits. Morrowfang covers eight families and deliberately
        /// omits the guard-pressure-only stance, the undeflectable dodge test as a separate move, and any true ranged tool.
        /// </summary>
        [Test]
        public void Table_CoversTheAttackFamiliesMorrowfangClaims()
        {
            BranchTag present = BranchTag.None;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++) present |= all[i].Tags;

            BranchTag[] required =
            {
                BranchTag.QuickCheck, BranchTag.Committed, BranchTag.DelayedRhythm, BranchTag.GapCloser,
                BranchTag.AntiRetreat, BranchTag.AntiHugging, BranchTag.GuardPressure, BranchTag.Undeflectable,
                BranchTag.RangedPressure, BranchTag.PhaseSignature, BranchTag.Culmination,
            };
            for (int i = 0; i < required.Length; i++)
                Assert.AreNotEqual(BranchTag.None, present & required[i], "no attack carries the §15.2 family " + required[i]);
        }

        [Test]
        public void Table_EveryFieldOfTheTelegraphSpecificationIsAuthored()
        {
            List<string> problems = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                string n = b.BranchId;
                if (!IdRules.IsValidId(b.BranchId)) problems.Add(n + ": branch id violates the project grammar");
                if (string.IsNullOrEmpty(b.AntiRepeatGroup)) problems.Add(n + ": no anti-repeat group");
                if (b.DistanceMax <= b.DistanceMin) problems.Add(n + ": selection distance band invalid");
                if (b.AngleHalfWidthDegrees <= 0f || b.AngleHalfWidthDegrees > 180f) problems.Add(n + ": selection angle band invalid");
                if (b.CooldownSeconds < 0f) problems.Add(n + ": negative cooldown");
                if (string.IsNullOrEmpty(b.CueId)) problems.Add(n + ": no cue id");
                if (string.IsNullOrEmpty(b.TellReads)) problems.Add(n + ": the wind-up is not described in animation terms (§15.3)");
                if (string.IsNullOrEmpty(b.Purpose)) problems.Add(n + ": no authored purpose (§15.2 family)");
                if (b.Steps.Length == 0) { problems.Add(n + ": no steps"); continue; }

                for (int s = 0; s < b.Steps.Length; s++)
                {
                    MorrowfangStep st = b.Steps[s];
                    string sn = n + ".steps[" + s + "]";
                    if (!IdRules.IsValidId(st.AttackId)) problems.Add(sn + ": attack id invalid");
                    if (s == 0 && st.TellSeconds <= 0f) problems.Add(sn + ": the first step needs a wind-up (§15.4 select before the tell)");
                    if (s == 0 && st.GapBeforeSeconds != 0f) problems.Add(sn + ": the first step cannot have a gap");
                    if (st.ActiveEndSeconds <= st.ActiveStartSeconds) problems.Add(sn + ": active hit window invalid");
                    if (st.Damage < 0f || st.GuardPressure < 0f) problems.Add(sn + ": negative damage or guard pressure");
                    if (st.Deflectable == DeflectableBy.PerfectGuard && st.PerfectGuardBreak <= 0f && st.ProjectileCount == 0)
                        problems.Add(sn + ": deflectable but a perfect guard earns no Break");
                    if (st.Deflectable == DeflectableBy.None && st.PerfectGuardBreak > 0f)
                        problems.Add(sn + ": undeflectable but authors perfect-guard Break");
                    if (string.IsNullOrEmpty(st.AccessibilityCueId)) problems.Add(sn + ": no accessibility cue (§15.3, §23.9)");
                    if (string.IsNullOrEmpty(st.RecoveryReads)) problems.Add(sn + ": the recovery is not described in animation terms (§15.6)");
                }

                MorrowfangStep last = b.Steps[b.Steps.Length - 1];
                if (last.RecoverySeconds <= 0f) problems.Add(n + ": the last step has no honest recovery (§15.6)");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>§15.6: a punish window must not end before the animation visually recovers. Every branch's terminal
        /// recovery has to be long enough for the punish class it advertises to actually land.</summary>
        [Test]
        public void Recovery_IsLongEnoughForThePunishItAdvertises()
        {
            // Shortest committed action per class from BALANCE §6: a Vigil light reaches recovery at 0.58 s, a Vigil
            // heavy at 1.16 s, a Maul heavy at 1.48 s. A punish window shorter than its class's action is a lie.
            List<string> problems = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                float recovery = b.Steps[b.Steps.Length - 1].RecoverySeconds;
                float needed;
                switch (b.Punish)
                {
                    case PunishClass.Light: needed = 0.55f; break;    // one light attack's active window plus reach
                    case PunishClass.Medium: needed = 0.80f; break;   // a light chain opener, or a glaive light from range
                    case PunishClass.Heavy: needed = 1.00f; break;    // a heavy has to connect, not merely start
                    case PunishClass.Major: needed = 1.40f; break;    // a charged heavy or a Weapon Art
                    default: needed = 0f; break;
                }
                if (recovery + 1e-4f < needed)
                    problems.Add(b.BranchId + ": advertises " + b.Punish + " punish but recovers in " + recovery + " s (needs ≥ " + needed + " s)");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void Damage_MatchesTheBalanceLedger()
        {
            AssertStep(MorrowfangIds.BellJawSnap, 0, 15f, 18f, DeflectableBy.PerfectGuard, 0.58f);
            AssertStep(MorrowfangIds.ForeclawRake, 0, 22f, 28f, DeflectableBy.PerfectGuard, 0.85f);
            AssertStep(MorrowfangIds.RakeBiteDelay, 0, 22f, 28f, DeflectableBy.PerfectGuard, 0f);
            // Recovery 0.82, not A4 §5.1's 0.72: BALANCE §7.1 leaves this row's recovery unspecified, and 0.72 s does not
            // fit the Medium punish the branch advertises (Recovery_IsLongEnoughForThePunishItAdvertises caught it).
            AssertStep(MorrowfangIds.RakeBiteDelay, 1, 15f, 18f, DeflectableBy.PerfectGuard, 0.82f);
            AssertStep(MorrowfangIds.ChainPounce, 0, 28f, 42f, DeflectableBy.None, 1.15f);
            AssertStep(MorrowfangIds.DraggingCircle, 0, 12f, 16f, DeflectableBy.PerfectGuard, 0.75f);
            AssertStep(MorrowfangIds.CollarToll, 0, 18f, 24f, DeflectableBy.None, 0f);
            AssertStep(MorrowfangIds.CollarToll, 1, 18f, 24f, DeflectableBy.None, 1.20f);
            AssertStep(MorrowfangIds.ShoulderRush, 0, 32f, 52f, DeflectableBy.None, 1.05f);
            AssertStep(MorrowfangIds.TwinPounce, 0, 28f, 42f, DeflectableBy.None, 0f);
            AssertStep(MorrowfangIds.TwinPounce, 1, 28f, 42f, DeflectableBy.None, 1.35f);
            AssertStep(MorrowfangIds.BrokenToll, 0, 18f, 24f, DeflectableBy.None, 0f);
            AssertStep(MorrowfangIds.BrokenToll, 2, 18f, 24f, DeflectableBy.None, 1.20f);
            AssertStep(MorrowfangIds.ChainReversal, 1, 12f, 16f, DeflectableBy.PerfectGuard, 0.90f);

            // The spec pins these perfect-guard Break values by name (§16.5 rake = 24; A4 §5.1 bite = 18, chain = 12).
            Assert.AreEqual(24f, MorrowfangAttackTable.Find(MorrowfangIds.ForeclawRake).Steps[0].PerfectGuardBreak, 1e-4f);
            Assert.AreEqual(18f, MorrowfangAttackTable.Find(MorrowfangIds.BellJawSnap).Steps[0].PerfectGuardBreak, 1e-4f);
            Assert.AreEqual(12f, MorrowfangAttackTable.Find(MorrowfangIds.DraggingCircle).Steps[0].PerfectGuardBreak, 1e-4f);
        }

        [Test]
        public void AuthoredPauses_MatchTheSpec()
        {
            Assert.AreEqual(0.34f, MorrowfangAttackTable.Find(MorrowfangIds.RakeBiteDelay).Steps[1].GapBeforeSeconds, 1e-4f,
                "§16.5 authors a 0.34 s pause between the rake and the bite");

            // §16.5: two rings 0.52 s apart. Measured from ring 1's active start to ring 2's active start.
            Assert.AreEqual(MorrowfangAttackTable.CollarTollRingGapSeconds, RingGap(MorrowfangIds.CollarToll, 0, 1), 1e-3f);
            // §16.7: the second ring lands 0.60 s after the first.
            Assert.AreEqual(MorrowfangAttackTable.BrokenTollRingGapSeconds, RingGap(MorrowfangIds.BrokenToll, 0, 2), 1e-3f);

            Assert.AreEqual(0.74f, MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce).Steps[0].TellSeconds, 1e-4f, "§16.5 pounce wind-up");
            Assert.AreEqual(0.82f, MorrowfangAttackTable.Find(MorrowfangIds.ShoulderRush).Steps[0].TellSeconds, 1e-4f, "§16.5 rush wind-up");
        }

        /// <summary>SHARED_CONTRACTS §8 / A4 §9: undeflectable melee must carry the shared floor cue and the accessibility tag.</summary>
        [Test]
        public void Undeflectable_UsesTheSharedBrokenRingCue()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                MorrowfangBranch b = all[i];
                if (!b.AnyUndeflectableMelee) continue;
                Assert.AreEqual(BranchDefinition.BrokenRingFloorCue, b.CueId, b.BranchId + " has an undeflectable melee step but not the shared cue");
                Assert.AreEqual(AccessibilityTag.Undeflectable, b.AccessibilityTag, b.BranchId + " must carry the Undeflectable accessibility tag");
            }
        }

        /// <summary>§15.9: no ordinary boss exceeds 90 live hostile projectiles, and Morrowfang stays far under it.</summary>
        [Test]
        public void Projectiles_StayFarBelowTheOrdinaryCap()
        {
            int worst = 0;
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                Assert.IsFalse(all[i].UsesPeakBudget, all[i].BranchId + ": only Veyr may draw on the peak budget");
                if (all[i].TotalProjectiles > worst) worst = all[i].TotalProjectiles;
            }
            Assert.LessOrEqual(worst, BossBalanceDefinition.Defaults.ProjectileNormalCap);
            Assert.AreEqual(12, worst, "Broken Toll's three shard lanes are Morrowfang's entire projectile budget (§16.7 'projectile count remains low')");
        }

        /// <summary>§15.1: no single attack may occupy the boss for an unreadable length of time.</summary>
        [Test]
        public void NoBranchRunsLongerThanAReadableCommitment()
        {
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int i = 0; i < all.Length; i++)
            {
                float total = all[i].TotalSeconds;
                Assert.Less(total, 8f, all[i].BranchId + " occupies the boss for " + total + " s");
                Assert.Greater(total, 0.5f, all[i].BranchId + " is too short to read");
            }
        }

        // ---------------------------------------------------------------- helpers

        private static float RingGap(string branchId, int fromStep, int toStep)
        {
            MorrowfangBranch b = MorrowfangAttackTable.Find(branchId);
            float t = 0f;
            float fromStart = 0f, toStart = 0f;
            for (int i = 0; i < b.Steps.Length; i++)
            {
                MorrowfangStep s = b.Steps[i];
                float activeStart = t + s.GapBeforeSeconds + s.TellSeconds + s.ActiveStartSeconds;
                if (i == fromStep) fromStart = activeStart;
                if (i == toStep) toStart = activeStart;
                t += s.GapBeforeSeconds + s.TellSeconds + s.ActiveEndSeconds;
            }
            return toStart - fromStart;
        }

        private static void AssertStep(string branchId, int stepIndex, float damage, float guardPressure, DeflectableBy deflectable, float recovery)
        {
            MorrowfangBranch b = MorrowfangAttackTable.Find(branchId);
            Assert.IsNotNull(b, branchId + " missing");
            Assert.Greater(b.Steps.Length, stepIndex, branchId + " has no step " + stepIndex);
            MorrowfangStep s = b.Steps[stepIndex];
            Assert.AreEqual(damage, s.Damage, 1e-4f, branchId + "[" + stepIndex + "] damage");
            Assert.AreEqual(guardPressure, s.GuardPressure, 1e-4f, branchId + "[" + stepIndex + "] guard pressure");
            Assert.AreEqual(deflectable, s.Deflectable, branchId + "[" + stepIndex + "] deflectable");
            if (recovery > 0f) Assert.AreEqual(recovery, s.RecoverySeconds, 1e-4f, branchId + "[" + stepIndex + "] recovery");
        }
    }
}
