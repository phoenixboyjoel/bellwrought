// Bellwrought.Tests.EditMode.Bosses.Morrowfang â€” the authored data, converted by the shipping builder, run through the
// shared framework's own validator and its own brain. If the generator writes these assets, this is what they will do.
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
    public sealed class MorrowfangBrainTests
    {
        private BossDefinition _boss;
        private List<BranchDefinition> _branches;
        private PhaseDefinition _phaseOne;
        private PhaseDefinition _phaseTwo;
        private BossRuntime _runtime;

        [SetUp]
        public void SetUp()
        {
            _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);
            // Through the real entry point now that the boss-id blocker is fixed: this is what the game does.
            List<string> problems = new List<string>();
            _runtime = _boss.ToRuntime(problems);
            Assert.IsNotNull(_runtime, "BossDefinition.ToRuntime returned null - the boss failed validation:\n" + string.Join("\n", problems));
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _branches.Count; i++) Object.DestroyImmediate(_branches[i]);
            Object.DestroyImmediate(_phaseOne);
            Object.DestroyImmediate(_phaseTwo);
            Object.DestroyImmediate(_boss);
        }

        [Test]
        public void Data_PassesTheFrameworkValidator()
        {
            // Every framework rule, with nothing filtered out. This used to skip "bossId must be a single lowercase
            // token" because no boss could satisfy it; root fixed that (IdRules.IsValidToken), so the filter is gone —
            // it would otherwise mask a real bossId problem behind a green test.
            List<string> problems = new List<string>();
            _boss.Validate(problems);
            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.AreEqual(2, _runtime.Phases.Length);
            Assert.AreEqual(MorrowfangTuning.PhaseTwoEntryHealth, _runtime.Phases[0].NextEntryAbsoluteHp, 1e-3f);
            Assert.AreEqual(0f, _runtime.Phases[1].NextEntryAbsoluteHp, 1e-3f, "the last phase's floor is death");
            Assert.AreEqual(MorrowfangTuning.CulminationHealth, _runtime.Phases[1].CulminationThresholdHp, 1e-3f);
        }

        /// <summary>
        /// A4 Â§13.1: 10,000 selections on a fixed seed never break an anti-repeat rule. Driven through BossBrain itself,
        /// with the pool bookkeeping the state machine would do, so the rules are tested where they actually live.
        /// </summary>
        [Test]
        public void AntiRepeat_RulesHoldOverTenThousandSelections()
        {
            BranchPool pool = new BranchPool(_runtime.Branches.Length);
            ICombatRng rng = new XorShift128(0xC2C2C2u);
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];

            int circleGroup = StableHash.Of(MorrowfangIds.GroupCircle);
            int rakeGroup = StableHash.Of(MorrowfangIds.GroupRake);
            int twinIndex = _runtime.FindBranchIndex(MorrowfangIds.TwinPounce);
            int rushIndex = _runtime.FindBranchIndex(MorrowfangIds.ShoulderRush);
            Assert.GreaterOrEqual(twinIndex, 0);
            Assert.GreaterOrEqual(rushIndex, 0);

            int last = -1, prev = -1;
            long tick = 0;
            int selections = 0;
            int circleRepeats = 0, rakeRepeats = 0, twinToRush = 0;

            for (int i = 0; i < 10000 && tick < 4000000; i++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
                // Sweep the distance band so every attack is reachable across the run.
                b.Distance = 1.2f + (i % 13) * 1.0f;
                b.SignedAngleDegrees = ((i * 37) % 61) - 30f;
                b.BossHealth = MorrowfangTuning.MaxHealth * 0.9f;   // above the culmination threshold
                b.BossHealthFraction = 0.9f;
                b.PhaseIndex = 1;
                b.LastBranchIndex = last;
                b.PrevBranchIndex = prev;
                b.LastGroupHash = last >= 0 ? _runtime.Branches[last].GroupHash : 0;
                b.NeutralSeconds = 0.4f;
                b.LastAttackEndedTick = tick - 24;
                SelectionSnapshot s = b.ToSnapshot();

                SelectionResult r = BossBrain.Select(in s, _runtime.Phases[1], _runtime.Branches, pool, in _runtime.Tuning, rng, weights, rejects);
                if (!r.HasBranch) { tick += 12; continue; }

                BranchRuntime chosen = _runtime.Branches[r.BranchIndex];
                if (last >= 0)
                {
                    BranchRuntime previous = _runtime.Branches[last];
                    if (chosen.GroupHash == circleGroup && previous.GroupHash == circleGroup) circleRepeats++;
                    if (chosen.GroupHash == rakeGroup && previous.GroupHash == rakeGroup) rakeRepeats++;
                    if (last == twinIndex && r.BranchIndex == rushIndex) twinToRush++;
                }

                pool.MarkUsed(r.BranchIndex, tick, chosen.CooldownTicks);
                prev = last;
                last = r.BranchIndex;
                selections++;
                tick += 60 + (i % 37);
            }

            Assert.Greater(selections, 2000, "the sweep should have produced plenty of selections; only " + selections);
            Assert.AreEqual(0, circleRepeats, "Dragging Circle / Chain Reversal repeated back to back (Â§16.5 forbids it)");
            Assert.AreEqual(0, rakeRepeats, "a rake followed a rake (they share the `rake` anti-repeat group)");
            Assert.AreEqual(0, twinToRush, "Twin Pounce was followed immediately by Shoulder Rush (Â§16.7 forbids it)");
        }

        /// <summary>Â§15.4 / A4 Â§4.1: the same seed and the same snapshot stream produce the same decisions, every time.</summary>
        [Test]
        public void Selection_IsDeterministicGivenTheSeed()
        {
            List<int> first = RunSelections(0xBE11u, 400);
            List<int> second = RunSelections(0xBE11u, 400);
            List<int> different = RunSelections(0xBE12u, 400);
            CollectionAssert.AreEqual(first, second, "the same seed produced a different fight");
            Assert.AreNotEqual(first.Count == 0, true);
            CollectionAssert.AreNotEqual(first, different, "different seeds produced an identical fight");
        }

        /// <summary>A4 Â§4: exactly one RNG draw per decision, so a logged state and snapshot replay the decision offline.</summary>
        [Test]
        public void Selection_ConsumesExactlyOneRngDraw()
        {
            // Two generators from the SAME seed (State is one word of a four-word xorshift, so it cannot reseed a clone).
            // One is driven by Select, the other by a single NextFloat01 per iteration; they must stay in lockstep.
            BranchPool pool = new BranchPool(_runtime.Branches.Length);
            ICombatRng rng = new XorShift128(7u);
            ICombatRng shadow = new XorShift128(7u);
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];

            for (int i = 0; i < 50; i++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(i * 30);
                b.Distance = 3f;
                b.BossHealth = 900f;
                b.BossHealthFraction = 0.76f;
                SelectionSnapshot s = b.ToSnapshot();

                SelectionResult r = BossBrain.Select(in s, _runtime.Phases[0], _runtime.Branches, pool, in _runtime.Tuning, rng, weights, rejects);
                float expectedDraw = shadow.NextFloat01();
                Assert.AreEqual(expectedDraw, r.RngDraw, 1e-6f, "Select did not take the next draw of the stream at i=" + i);
                Assert.AreEqual(shadow.State, rng.State, "Select advanced the stream by something other than one draw at i=" + i);
            }
        }

        /// <summary>Â§16.7 / A4 Â§2.5: First Toll Frenzy is forced below 18% health and never returns.</summary>
        [Test]
        public void Culmination_FiresBelowEighteenPercentAndOnlyOnce()
        {
            BranchPool pool = new BranchPool(_runtime.Branches.Length);
            ICombatRng rng = new XorShift128(99u);
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];
            int frenzy = _runtime.FindBranchIndex(MorrowfangIds.FirstTollFrenzy);
            Assert.GreaterOrEqual(frenzy, 0);

            // Above the threshold: never selected.
            for (int i = 0; i < 200; i++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(i * 40);
                b.Distance = 3f + (i % 9);
                b.BossHealth = MorrowfangTuning.CulminationHealth + 1f;
                b.BossHealthFraction = b.BossHealth / MorrowfangTuning.MaxHealth;
                SelectionSnapshot s = b.ToSnapshot();
                SelectionResult r = BossBrain.Select(in s, _runtime.Phases[1], _runtime.Branches, pool, in _runtime.Tuning, rng, weights, rejects);
                Assert.AreNotEqual(frenzy, r.BranchIndex, "the culmination fired above 18% health");
                if (r.HasBranch) pool.MarkUsed(r.BranchIndex, i * 40, _runtime.Branches[r.BranchIndex].CooldownTicks);
            }

            // At the threshold: forced, once.
            int fired = 0;
            for (int i = 0; i < 60; i++)
            {
                long tick = 100000 + i * 40;
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
                b.Distance = 4f;
                b.BossHealth = MorrowfangTuning.CulminationHealth - 1f;
                b.BossHealthFraction = b.BossHealth / MorrowfangTuning.MaxHealth;
                SelectionSnapshot s = b.ToSnapshot();
                SelectionResult r = BossBrain.Select(in s, _runtime.Phases[1], _runtime.Branches, pool, in _runtime.Tuning, rng, weights, rejects);
                if (r.BranchIndex == frenzy)
                {
                    fired++;
                    Assert.AreEqual(SelectionReason.Culmination, r.Reason);
                    pool.MarkUsed(frenzy, tick, _runtime.Branches[frenzy].CooldownTicks);
                }
                else if (r.HasBranch)
                {
                    pool.MarkUsed(r.BranchIndex, tick, _runtime.Branches[r.BranchIndex].CooldownTicks);
                }
            }
            Assert.AreEqual(1, fired, "Â§16.7: the frenzy is authored, finite and plays once per attempt");
        }

        /// <summary>
        /// D-012 / Â§15.4: the boss may notice that the player IS healing, never that they are about to. Eligibility opens
        /// only after the drink animation has visibly begun, is never granted on the first heal, and closes with the animation.
        /// </summary>
        [Test]
        public void HealPunish_OnlyAfterTheAnimationHasVisiblyBegun()
        {
            BrainTuning t = _runtime.Tuning;

            Assert.IsFalse(Eligible(t, PlayerCommittedState.Healing, 0.02f, 2), "eligible before the animation is readable");
            Assert.IsTrue(Eligible(t, PlayerCommittedState.Healing, 0.40f, 2), "not eligible mid-animation");
            Assert.IsFalse(Eligible(t, PlayerCommittedState.Healing, 2.00f, 2), "still eligible after the animation ended");
            Assert.IsFalse(Eligible(t, PlayerCommittedState.Healing, 0.40f, 1), "the first heal of an attempt was punished (D-012)");
            Assert.IsFalse(Eligible(t, PlayerCommittedState.Idle, 0.40f, 2), "eligible while the player is not healing at all");

            // Both heal-punish attacks are tagged, and neither is heal-punish-only (they exist for their own reasons too).
            MorrowfangBranch pounce = MorrowfangAttackTable.Find(MorrowfangIds.ChainPounce);
            MorrowfangBranch rush = MorrowfangAttackTable.Find(MorrowfangIds.ShoulderRush);
            Assert.IsTrue(pounce.Has(BranchTag.HealPunish));
            Assert.IsTrue(rush.Has(BranchTag.HealPunish));
            Assert.IsFalse(pounce.HealPunishOnly);
            Assert.IsFalse(rush.HealPunishOnly);
        }

        /// <summary>Â§15.4: the snapshot the brain reads carries no input types at all â€” asserted structurally, by reflection.</summary>
        [Test]
        public void Snapshot_CarriesNoInputTypes()
        {
            System.Reflection.FieldInfo[] fields = typeof(SelectionSnapshot).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < fields.Length; i++)
            {
                string typeName = fields[i].FieldType.FullName;
                StringAssert.DoesNotContain("Input", typeName, "SelectionSnapshot." + fields[i].Name + " exposes an input type");
                StringAssert.DoesNotContain("Buffer", typeName, "SelectionSnapshot." + fields[i].Name + " exposes a buffer");
            }
        }

        /// <summary>
        /// The anti-idle hard stop must not be able to veto the whole pool. Regression for the Phase One deadlock the
        /// PlayMode fight loop found: at 4.0 m — where RepositionGoal.Approach parks the boss, BossMotor.PreferredBandMax —
        /// the Phase One idle breaker (Chain Pounce, 4.5-11 m) is out of band, and the old rule 3 returned Reposition
        /// instead of falling through, so the boss produced 949 consecutive Reposition decisions with zero candidates over
        /// 20 s and never attacked once. Dragging Circle (2.5-7 m) and Collar Toll (3.5-12 m) were in band the whole time
        /// and were never even evaluated: their reject verdict stayed at the NotInPhasePool fill value.
        ///
        /// The EditMode brain tests missed this because RunSelections builds snapshots from Builder.Neutral, whose
        /// NeutralSeconds is 0 — the hard stop can never engage there. Only the live encounter, whose FillHistory measures
        /// neutral time from the phase-entered tick (and so counts Morrowfang's 4.0 s intro against a 2.6 s x 1.5 = 3.9 s
        /// hard stop), reaches this state. This test drives it directly.
        /// </summary>
        [Test]
        public void AntiIdle_FallsThroughToThePoolWhenTheIdleBreakerIsOutOfBand()
        {
            PhaseRuntime phase = _runtime.Phases[0];
            int idleBreaker = phase.IdleBreakerBranchIndex;
            Assert.AreEqual(MorrowfangIds.ChainPounce, _runtime.Branches[idleBreaker].Id, "Phase One's idle breaker moved; retune this test with it");

            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(5000);
            b.Distance = 4.0f;                       // Approach's resting distance: below the idle breaker's 4.5 m floor
            b.SignedAngleDegrees = 0f;
            b.BossHealth = MorrowfangTuning.MaxHealth;
            b.BossHealthFraction = 1f;
            b.NeutralSeconds = phase.MaxNeutralSeconds * _runtime.Tuning.AntiIdleHardStopFactor + 1f;
            SelectionSnapshot s = b.ToSnapshot();

            BranchPool pool = new BranchPool(_runtime.Branches.Length);
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];
            SelectionResult r = BossBrain.Select(in s, phase, _runtime.Branches, pool, in _runtime.Tuning, new XorShift128(11u), weights, rejects);

            Assert.AreEqual(RejectReason.Distance, rejects[idleBreaker], "the idle breaker should have been tried first and refused on distance");
            Assert.IsTrue(r.HasBranch, "the hard stop vetoed the whole pool: the boss cannot attack at " + s.Distance + " m");
            Assert.AreNotEqual(idleBreaker, r.BranchIndex);
            Assert.AreEqual(RejectReason.Ok, rejects[_runtime.FindBranchIndex(MorrowfangIds.DraggingCircle)], "Dragging Circle is in band at 4.0 m and must be a candidate");
            Assert.AreEqual(RejectReason.Ok, rejects[_runtime.FindBranchIndex(MorrowfangIds.CollarToll)], "Collar Toll is in band at 4.0 m and must be a candidate");

            // and the forced case is untouched: in band, the breaker still wins outright.
            b.Distance = 6.0f;
            s = b.ToSnapshot();
            r = BossBrain.Select(in s, phase, _runtime.Branches, new BranchPool(_runtime.Branches.Length), in _runtime.Tuning, new XorShift128(11u), weights, rejects);
            Assert.AreEqual(SelectionReason.IdleBreaker, r.Reason);
            Assert.AreEqual(idleBreaker, r.BranchIndex);
        }

        /// <summary>
        /// §15.12 Practice must be able to drill the culmination. BossBrain.HardFilter refuses culminations so they never
        /// enter the roulette (rule 2 forces them), but CheckForced ran the same filter, so ForceAttack could never
        /// produce the First Toll Frenzy — the PlayMode forceable test saw it in band, in angle, off cooldown and still
        /// never telegraphed. The genuine safety filters must still bite.
        /// </summary>
        [Test]
        public void Culmination_CanBeForcedByPractice()
        {
            PhaseRuntime phaseTwo = _runtime.Phases[1];
            int cul = _runtime.FindBranchIndex(MorrowfangIds.FirstTollFrenzy);
            Assert.AreEqual(cul, phaseTwo.CulminationBranchIndex);
            BranchRuntime frenzy = _runtime.Branches[cul];
            BranchPool pool = new BranchPool(_runtime.Branches.Length);

            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(7000);
            b.Distance = 6.0f;
            b.BossHealth = MorrowfangTuning.MaxHealth * 0.5f;   // above the culmination threshold: rule 2 would not fire on its own
            b.BossHealthFraction = 0.5f;
            SelectionSnapshot s = b.ToSnapshot();
            Assert.AreEqual(RejectReason.Ok, BossBrain.CheckForced(frenzy, in s, phaseTwo, _runtime.Branches, pool, in _runtime.Tuning, false),
                "ForceAttack cannot produce the culmination, so Practice cannot drill it");

            // still a real filter, not a free pass. D-024e: the filter that bites here is line of sight, not camera
            // framing - a wall between the two stops the forced branch, where the camera cannot.
            b.LineOfSight = false;
            SelectionSnapshot blocked = b.ToSnapshot();
            Assert.AreEqual(RejectReason.LineOfSight, BossBrain.CheckForced(frenzy, in blocked, phaseTwo, _runtime.Branches, pool, in _runtime.Tuning, false));
            b.LineOfSight = true;
            b.Distance = 40f;
            SelectionSnapshot tooFar = b.ToSnapshot();
            Assert.AreEqual(RejectReason.Distance, BossBrain.CheckForced(frenzy, in tooFar, phaseTwo, _runtime.Branches, pool, in _runtime.Tuning, false));

            // and it is still excluded from the weighted pool above its threshold
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];
            BossBrain.Select(in s, phaseTwo, _runtime.Branches, pool, in _runtime.Tuning, new XorShift128(3u), weights, rejects);
            Assert.AreEqual(RejectReason.CulminationSpent, rejects[cul], "the culmination leaked into the roulette");
            Assert.AreEqual(0f, weights[cul], 1e-6f);
        }

        // ---------------------------------------------------------------- helpers

        private static bool Eligible(in BrainTuning t, PlayerCommittedState state, float secondsSinceEntry, int healCount)
        {
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(10000);
            b.Distance = 8f;
            b.PlayerState = state;
            b.PlayerStateEnteredTick = 10000 - Sim.TicksFromSeconds(secondsSinceEntry);
            b.HealCountThisAttempt = healCount;
            SelectionSnapshot s = b.ToSnapshot();
            return BossBrain.HealPunishEligible(in s, in t);
        }

        private List<int> RunSelections(uint seed, int count)
        {
            BranchPool pool = new BranchPool(_runtime.Branches.Length);
            ICombatRng rng = new XorShift128(seed);
            float[] weights = new float[_runtime.Branches.Length];
            RejectReason[] rejects = new RejectReason[_runtime.Branches.Length];
            List<int> picks = new List<int>(count);
            long tick = 0;
            for (int i = 0; i < count; i++)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
                b.Distance = 1.5f + (i % 11) * 1.1f;
                b.SignedAngleDegrees = ((i * 23) % 71) - 35f;
                b.BossHealth = MorrowfangTuning.MaxHealth * 0.8f;
                b.BossHealthFraction = 0.8f;
                b.LastBranchIndex = picks.Count > 0 ? picks[picks.Count - 1] : -1;
                b.LastGroupHash = b.LastBranchIndex >= 0 ? _runtime.Branches[b.LastBranchIndex].GroupHash : 0;
                SelectionSnapshot s = b.ToSnapshot();
                SelectionResult r = BossBrain.Select(in s, _runtime.Phases[0], _runtime.Branches, pool, in _runtime.Tuning, rng, weights, rejects);
                picks.Add(r.BranchIndex);
                if (r.HasBranch) pool.MarkUsed(r.BranchIndex, tick, _runtime.Branches[r.BranchIndex].CooldownTicks);
                tick += 70;
            }
            return picks;
        }
    }
}
