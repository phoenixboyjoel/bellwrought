// Bellwrought.Tests.EditMode.Bosses — IEncounterReset determinism: the same attempt seed and the same snapshot stream replay
// the same audit log (byte-identical selection facts) after a Reset; a different seed diverges. A4 §13.1 Retry_ResetsBoss (logic half).
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    [Category("Boss")]
    public sealed class EncounterResetTests
    {
        private const int Ticks = 4000;

        private static List<SelectionRecord> Drive(BossTestData.Rig rig, uint seed)
        {
            BossStateMachine m = rig.Machine;
            m.Reset(seed, 0);
            m.Begin(0);
            XorShift128 scenario = new XorShift128(0xC0FFEEu);   // identical stream each run: seeded independently of the selection RNG
            float distance = 3f;
            for (long tick = 0; tick < Ticks; tick++)
            {
                if (tick % 45 == 0) distance = 0.5f + scenario.NextFloat01() * 12f;
                m.Tick(rig.Snapshot(tick, distance));
            }
            List<SelectionRecord> rows = new List<SelectionRecord>();
            for (int i = 0; i < m.Audit.Count; i++) rows.Add(m.Audit.Get(i));
            return rows;
        }

        [Test]
        public void Reset_ReplaysIdenticalSelectionSequence()
        {
            BossTestData.Rig rig = new BossTestData.Rig(1u);
            List<SelectionRecord> first = Drive(rig, 0xA77Eu);
            Assert.Greater(first.Count, 5, "a 66 s fight produces several decisions");
            long total = rig.Machine.Audit.TotalAppended;
            BossState endState = rig.Machine.State;
            int lastBranch = rig.Machine.LastBranchIndex;

            List<SelectionRecord> second = Drive(rig, 0xA77Eu);
            Assert.AreEqual(first.Count, second.Count);
            Assert.AreEqual(total, rig.Machine.Audit.TotalAppended, "same number of decisions");
            for (int i = 0; i < first.Count; i++)
            {
                Assert.IsTrue(first[i].SameSelectionAs(second[i]), "row " + i + " differs after reset");
                Assert.AreEqual(first[i].TellStartTick, second[i].TellStartTick, "tell start " + i);
                Assert.AreEqual(first[i].RecoverStartTick, second[i].RecoverStartTick, "recover start " + i);
                Assert.AreEqual(first[i].Cancel, second[i].Cancel);
            }
            Assert.AreEqual(endState, rig.Machine.State);
            Assert.AreEqual(lastBranch, rig.Machine.LastBranchIndex);

            List<SelectionRecord> other = Drive(rig, 0xA77Fu);
            bool differs = other.Count != first.Count;
            for (int i = 0; i < first.Count && i < other.Count && !differs; i++) differs = !first[i].SameSelectionAs(other[i]);
            Assert.IsTrue(differs, "another attempt seed must produce a different fight");
        }

        [Test]
        public void Reset_ClearsEveryRuntimeFact()
        {
            BossTestData.Rig rig = new BossTestData.Rig(3u);
            Drive(rig, 5u);
            bool crossed;
            rig.Break.Apply(200f, 4000, out crossed);
            Assert.IsTrue(rig.Projectiles.TryReserve(10, false));
            rig.Machine.ForceNext(BossTestData.Snap, false);
            rig.Machine.Reset(5u, 4001);
            Assert.AreEqual(BossState.Dormant, rig.Machine.State);
            Assert.AreEqual(0, rig.Machine.Audit.Count);
            Assert.AreEqual(0, rig.Machine.Audit.TotalAppended);
            Assert.AreEqual(0f, rig.Break.Meter);
            Assert.AreEqual(0, rig.Projectiles.Committed);
            Assert.AreEqual(-1, rig.Machine.LastBranchIndex);
            Assert.AreEqual(-1, rig.Machine.PrevBranchIndex);
            Assert.AreEqual(-1, rig.Machine.ForcedBranchIndex);
            Assert.AreEqual(0, rig.Machine.PhaseIndex);
            Assert.IsFalse(rig.Machine.CurrentBranch.IsValid);
            for (int i = 0; i < rig.Runtime.Branches.Length; i++) Assert.AreEqual(0, rig.Pool.UseCount(i), rig.Runtime.Branches[i].Id + " use count");
            Assert.IsTrue(rig.Token.CurrentLease.IsNone);
        }

        [Test]
        public void AuditRing_KeepsTheNewestRecordsAndCountsDrops()
        {
            SelectionAuditLog log = new SelectionAuditLog(4);
            SelectionSnapshot s = SelectionSnapshot.Builder.Neutral(0).ToSnapshot();
            for (int i = 0; i < 6; i++)
            {
                SelectionResult r = new SelectionResult(SelectionReason.Weighted, i, RepositionGoal.None, (uint)i, i * 0.1f, 1f, 1);
                log.Append(new SelectionRecord(1u, 7, 1, in r, i, in s));
            }
            Assert.AreEqual(4, log.Count);
            Assert.AreEqual(6, log.TotalAppended);
            Assert.AreEqual(2, log.Get(0).BranchIndex, "oldest retained");
            Assert.AreEqual(5, log.Get(3).BranchIndex, "newest");
            SelectionRecord latest;
            Assert.IsTrue(log.TryGetLatest(out latest));
            log.ReplaceLatest(latest.WithCancel(BranchCancelReason.Break, 99, 0));
            Assert.AreEqual(BranchCancelReason.Break, log.Get(3).Cancel);
            Assert.AreEqual(99, log.Get(3).CancelTick);
            log.Clear();
            Assert.AreEqual(0, log.Count);
            Assert.IsFalse(log.TryGetLatest(out latest));
        }

        [Test]
        public void SeedDerivation_MatchesContractsFromIndex()
        {
            XorShift128 a = XorShift128.FromIndex(0xBEEFu, 0u);
            XorShift128 b = new XorShift128(1u);
            b.Reseed(SeedDerivation.ForStream(0xBEEFu, SeedDerivation.SelectionStream));
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextU32(), b.NextU32(), "draw " + i);
            XorShift128 c = XorShift128.FromIndex(0xBEEFu, 1u);
            XorShift128 d = new XorShift128(1u);
            d.Reseed(SeedDerivation.ForStream(0xBEEFu, SeedDerivation.CosmeticStream));
            Assert.AreEqual(c.NextU32(), d.NextU32());
        }
    }
}
