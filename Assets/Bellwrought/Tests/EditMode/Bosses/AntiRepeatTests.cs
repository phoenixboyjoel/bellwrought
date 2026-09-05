// Bellwrought.Tests.EditMode.Bosses — QA_MATRIX E13 AntiRepeatTests (GroupsAndPreviousTwoRespected, AntiRepeat_NoConsecutiveGroup,
// Selection_DeterministicGivenSeed, Selection_OneRngDrawPerSelection) over 10 000 seeded draws on the Morrowfang P1 pool.
// A4 §13.1. The harness drives BossBrain.Select directly (pure function) and mirrors what the state machine does between
// selections: mark the branch used (cooldown), advance the clock by the branch duration, shift the previous-two memory.
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    [Category("Boss")]
    public sealed class AntiRepeatTests
    {
        private const int Draws = 10000;

        private readonly struct Pick
        {
            public readonly long Tick;
            public readonly int Branch;
            public readonly float Draw;
            public readonly uint StateBefore;
            public readonly SelectionReason Reason;
            public Pick(long tick, int branch, float draw, uint stateBefore, SelectionReason reason) { Tick = tick; Branch = branch; Draw = draw; StateBefore = stateBefore; Reason = reason; }
        }

        /// <summary>Runs `draws` decisions. Distance/angle vary through a scenario RNG that is NOT the selection stream.</summary>
        private static List<Pick> Run(uint selectionSeed, uint scenarioSeed, int draws, ICombatRng mirror)
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            PhaseRuntime phase = BossTestData.Phase1(branches);
            BranchPool pool = new BranchPool(branches.Length);
            ICombatRng rng = new XorShift128(selectionSeed);
            XorShift128 scenario = new XorShift128(scenarioSeed);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] w = new float[branches.Length];
            RejectReason[] rj = new RejectReason[branches.Length];
            List<Pick> picks = new List<Pick>(draws);

            long tick = 0;
            int last = -1, prev = -1, lastGroup = 0;
            long lastEnded = long.MinValue;
            for (int i = 0; i < draws; i++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
                b.Distance = 0.4f + scenario.NextFloat01() * 13.5f;
                b.SignedAngleDegrees = -90f + scenario.NextFloat01() * 180f;
                b.PlayerPosition = new Vector3(0f, 0f, b.Distance);
                b.BossHealth = BossTestData.MorrowfangHealth;
                b.LastBranchIndex = last; b.PrevBranchIndex = prev; b.LastGroupHash = lastGroup; b.LastAttackEndedTick = lastEnded;
                b.NeutralSeconds = lastEnded == long.MinValue ? 0f : (float)((tick - lastEnded) * Sim.FixedDeltaD);
                SelectionSnapshot s = b.ToSnapshot();

                SelectionResult r = BossBrain.Select(in s, phase, branches, pool, in t, rng, w, rj);
                if (mirror != null)
                {
                    mirror.NextU32();
                    Assert.AreEqual(mirror.State, rng.State, "draw " + i + ": Select must consume exactly one RNG draw (reason " + r.Reason + ")");
                }
                picks.Add(new Pick(tick, r.BranchIndex, r.RngDraw, r.RngStateBefore, r.Reason));
                if (r.HasBranch)
                {
                    BranchRuntime chosen = branches[r.BranchIndex];
                    pool.MarkUsed(r.BranchIndex, tick, chosen.CooldownTicks);
                    int dur = 0;
                    for (int k = 0; k < chosen.Steps.Length; k++) dur += chosen.Steps[k].GapBeforeTicks + chosen.Steps[k].BodyTicks;
                    dur += chosen.Steps[chosen.Steps.Length - 1].RecoveryTicks;
                    tick += dur;
                    prev = last; last = r.BranchIndex; lastGroup = chosen.GroupHash; lastEnded = tick;
                    tick += Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.MinNeutralGapSeconds);
                }
                else
                {
                    tick += Sim.TicksFromSeconds(BossBalanceDefinition.Defaults.DecisionIntervalSeconds);
                }
            }
            return picks;
        }

        /// <summary>E13 body: never `circle` twice in a row; never rake-group → rake-group; never twin_pounce → shoulder_rush (10 000 draws).</summary>
        [Test]
        public void AntiRepeat_NoConsecutiveGroup()
        {
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            List<Pick> picks = Run(0xB055u, 0x5CE4u, Draws, null);
            int selected = 0, lastBranch = -1;
            int rakeGroup = StableHash.Of("rake");
            for (int i = 0; i < picks.Count; i++)
            {
                int b = picks[i].Branch;
                if (b < 0) continue;
                selected++;
                if (lastBranch >= 0)
                {
                    Assert.IsFalse(b == BossTestData.Circle && lastBranch == BossTestData.Circle, "draw " + i + ": Dragging Circle repeated consecutively");
                    Assert.IsFalse(branches[b].GroupHash == rakeGroup && branches[lastBranch].GroupHash == rakeGroup, "draw " + i + ": rake group twice in a row (" + branches[lastBranch].Id + " → " + branches[b].Id + ")");
                    Assert.IsFalse(b == BossTestData.Rush && lastBranch == BossTestData.TwinPounce, "draw " + i + ": Twin Pounce followed by Shoulder Rush");
                }
                lastBranch = b;
            }
            Assert.Greater(selected, Draws / 3, "the harness must actually select branches most of the time (got " + selected + ")");
            // every branch of the pool was chosen at least once — the filters are not degenerate
            for (int b = 0; b < branches.Length; b++)
            {
                bool seen = false;
                for (int i = 0; i < picks.Count && !seen; i++) seen = picks[i].Branch == b;
                Assert.IsTrue(seen, branches[b].Id + " never selected in 10 000 draws");
            }
        }

        /// <summary>Canonical E13 name. Weights: same group as last ×0.35, previous-two ×0.5 (A4 §4.3); hard rules from AntiRepeat_NoConsecutiveGroup.</summary>
        [Test]
        public void GroupsAndPreviousTwoRespected()
        {
            // two branches in one group, everything else neutral; last = 0, prev = 1
            BranchRuntime a = BranchRuntime.Simple(0, "test.p1.alpha", "grp", 40f, 0f, 10f, 0f, 0.5f, 0.1f, 0.5f);
            BranchRuntime b = BranchRuntime.Simple(1, "test.p1.beta", "grp", 40f, 0f, 10f, 0f, 0.5f, 0.1f, 0.5f);
            BranchRuntime c = BranchRuntime.Simple(2, "test.p1.gamma", "other", 40f, 0f, 10f, 0f, 0.5f, 0.1f, 0.5f);
            BranchRuntime[] branches = { a, b, c };
            PhaseRuntime phase = new PhaseRuntime { Index = 1, PoolBranchIndices = new[] { 0, 1, 2 }, MaxNeutralSeconds = 10f, EntryAbsoluteHp = 100f, NextEntryAbsoluteHp = 0f };
            BranchPool pool = new BranchPool(3);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] w = new float[3];
            RejectReason[] rj = new RejectReason[3];
            ICombatRng rng = new XorShift128(5u);

            SelectionSnapshot.Builder sb = SelectionSnapshot.Builder.Neutral(100);
            sb.Distance = 5f; sb.BossHealth = 100f;
            sb.LastBranchIndex = 0; sb.PrevBranchIndex = 1; sb.LastGroupHash = StableHash.Of("grp"); sb.LastAttackEndedTick = 90;
            SelectionSnapshot s = sb.ToSnapshot();
            SelectionResult r = BossBrain.Select(in s, phase, branches, pool, in t, rng, w, rj);
            Assert.IsTrue(r.HasBranch);
            Assert.AreEqual(40f * t.SameGroupWeightFactor * t.PreviousTwoWeightFactor, w[0], 1e-4f, "alpha: same group as last AND is the last branch");
            Assert.AreEqual(40f * t.SameGroupWeightFactor * t.PreviousTwoWeightFactor, w[1], 1e-4f, "beta: same group as last AND is the previous branch");
            Assert.AreEqual(40f, w[2], 1e-4f, "gamma: unaffected");
            Assert.AreEqual(w[0] + w[1] + w[2], r.TotalWeight, 1e-4f);

            // hard rule: noConsecutive on the group rejects both group members outright
            a.NoConsecutive = true; b.NoConsecutive = true;
            r = BossBrain.Select(in s, phase, branches, pool, in t, rng, w, rj);
            Assert.AreEqual(2, r.BranchIndex, "only gamma survives the no-consecutive group rule");
            Assert.AreEqual(RejectReason.NoConsecutive, rj[0]);
            Assert.AreEqual(RejectReason.NoConsecutive, rj[1]);
            Assert.AreEqual(RejectReason.Ok, rj[2]);

            // phase-wide group rule works without the per-branch flag
            a.NoConsecutive = false; b.NoConsecutive = false;
            phase.NoConsecutiveGroupHashes = new[] { StableHash.Of("grp") };
            r = BossBrain.Select(in s, phase, branches, pool, in t, rng, w, rj);
            Assert.AreEqual(2, r.BranchIndex);

            // forbidden successor list on the last branch
            phase.NoConsecutiveGroupHashes = new int[0];
            a.ForbiddenSuccessorHashes = new[] { c.IdHash };
            r = BossBrain.Select(in s, phase, branches, pool, in t, rng, w, rj);
            Assert.AreEqual(RejectReason.ForbiddenSuccessor, rj[2]);
            Assert.AreNotEqual(2, r.BranchIndex);
        }

        /// <summary>Same seed + same snapshot stream → identical (tick, branch, draw, rngStateBefore) sequence; a different seed diverges.</summary>
        [Test]
        public void Selection_DeterministicGivenSeed()
        {
            List<Pick> a = Run(1234u, 42u, Draws, null);
            List<Pick> b = Run(1234u, 42u, Draws, null);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Tick, b[i].Tick, "tick at " + i);
                Assert.AreEqual(a[i].Branch, b[i].Branch, "branch at " + i);
                Assert.AreEqual(a[i].Draw, b[i].Draw, "draw at " + i);
                Assert.AreEqual(a[i].StateBefore, b[i].StateBefore, "rng state at " + i);
                Assert.AreEqual(a[i].Reason, b[i].Reason, "reason at " + i);
            }
            List<Pick> c = Run(1235u, 42u, Draws, null);
            bool differs = false;
            for (int i = 0; i < a.Count && !differs; i++) differs = a[i].Branch != c[i].Branch || a[i].Draw != c[i].Draw;
            Assert.IsTrue(differs, "a different selection seed must change the sequence");
        }

        /// <summary>Exactly one RNG draw per Select — on every path (weighted, reposition, forced idle-breaker, culmination) — over 10 000 draws.</summary>
        [Test]
        public void Selection_OneRngDrawPerSelection()
        {
            ICombatRng mirror = new XorShift128(0xB055u);
            List<Pick> picks = Run(0xB055u, 0x5CE4u, Draws, mirror);
            Assert.AreEqual(Draws, picks.Count);
            bool sawReposition = false;
            for (int i = 0; i < picks.Count && !sawReposition; i++) sawReposition = picks[i].Reason == SelectionReason.Reposition;
            Assert.IsTrue(sawReposition, "the stream should include reposition decisions so the no-candidate path is covered");

            // forced paths draw exactly once too: culmination
            BranchRuntime[] branches = BossTestData.MorrowfangPool();
            BranchRuntime cul = BranchRuntime.Simple(branches.Length, "morrowfang.p2.first_toll_frenzy", "frenzy", 0f, 0f, 20f, 0f, 0.6f, 0.3f, 1.6f, BranchTag.Culmination);
            List<BranchRuntime> withCul = new List<BranchRuntime>(branches) { cul };
            BranchRuntime[] all = withCul.ToArray();
            PhaseRuntime phase = BossTestData.Phase2(all);
            phase.CulminationBranchIndex = cul.Index;
            phase.CulminationThresholdHp = 212f;
            phase.CulminationRepeat = RepeatPolicy.Once;
            BranchPool pool = new BranchPool(all.Length);
            ICombatRng rng = new XorShift128(9u);
            ICombatRng mirror2 = new XorShift128(9u);
            BrainTuning t = BrainTuning.FromDefaults();
            float[] w = new float[all.Length];
            RejectReason[] rj = new RejectReason[all.Length];
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(5000);
            b.Distance = 3f; b.BossHealth = 200f; b.BossHealthFraction = 200f / 1180f;
            SelectionSnapshot s = b.ToSnapshot();
            SelectionResult r = BossBrain.Select(in s, phase, all, pool, in t, rng, w, rj);
            mirror2.NextU32();
            Assert.AreEqual(SelectionReason.Culmination, r.Reason);
            Assert.AreEqual(cul.Index, r.BranchIndex);
            Assert.AreEqual(mirror2.State, rng.State, "culmination path consumed exactly one draw");
            pool.MarkUsed(cul.Index, 5000, 0);
            r = BossBrain.Select(in s, phase, all, pool, in t, rng, w, rj);
            mirror2.NextU32();
            Assert.AreNotEqual(SelectionReason.Culmination, r.Reason, "Once policy: never returned again");
            Assert.AreEqual(mirror2.State, rng.State);
        }

        /// <summary>D-012: heal punish never on the first heal, never twice within 20 s, only inside the [0.10, 1.15] s window after the drink animation starts.</summary>
        [Test]
        public void HealPunish_EligibleOnlyAfterAnimStart_AndCapped()
        {
            BrainTuning t = BrainTuning.FromDefaults();
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(1000);
            b.Distance = 8f;
            b.PlayerState = PlayerCommittedState.Healing;
            b.HealCountThisAttempt = 2;
            b.PlayerStateEnteredTick = 1000 - Sim.TicksFromSeconds(0.05f);
            Assert.IsFalse(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "0.05 s after anim start: too early (one readable beat)");
            b.PlayerStateEnteredTick = 1000 - Sim.TicksFromSeconds(0.10f);
            Assert.IsTrue(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "0.10 s: eligible");
            b.PlayerStateEnteredTick = 1000 - Sim.TicksFromSeconds(1.20f);
            Assert.IsFalse(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "1.20 s: the phial has already applied");
            b.PlayerStateEnteredTick = 1000 - Sim.TicksFromSeconds(0.5f);
            b.HealCountThisAttempt = 1;
            Assert.IsFalse(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "first heal of the attempt is never punished (D-012)");
            b.HealCountThisAttempt = 3;
            b.LastHealPunishTick = 1000 - Sim.TicksFromSeconds(19.9f);
            Assert.IsFalse(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "19.9 s since the last heal punish: capped");
            b.LastHealPunishTick = 1000 - Sim.TicksFromSeconds(20.0f);
            Assert.IsTrue(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "20.0 s: allowed again");
            b.PlayerState = PlayerCommittedState.Idle;
            Assert.IsFalse(BossBrain.HealPunishEligible(b.ToSnapshot(), in t), "not healing");
        }
    }
}
