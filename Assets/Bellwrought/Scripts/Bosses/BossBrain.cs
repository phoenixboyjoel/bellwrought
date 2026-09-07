// Bellwrought.Bosses — pure, deterministic weighted branch selection (A4 §4; spec §10.7, §15.4; D-012).
//
// Purity contract: Select reads only the SelectionSnapshot (committed past evidence), the phase/branch data, the pool view
// (cooldowns) and the tuning struct; it draws EXACTLY ONE value from the RNG on every call (also on the forced and
// reposition paths, so the stream advances once per decision and rngStateBefore + snapshot + data replay any decision
// offline). It never touches UnityEngine.Object, the player, input, time, or the scene. Asset order is the tie-break.
using System;

namespace Bellwrought.Bosses
{
    public static class BossBrain
    {
        /// <summary>
        /// Select the next branch. <paramref name="weightScratch"/> and <paramref name="rejectScratch"/> must be at least
        /// <c>branches.Length</c> long; on return rejectScratch[i] holds the filter verdict for every branch (Ok for candidates,
        /// NotInPhasePool for branches outside the phase) and weightScratch[i] the final weight (0 for rejects).
        /// </summary>
        public static SelectionResult Select(in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool,
            in BrainTuning t, ICombatRng rng, float[] weightScratch, RejectReason[] rejectScratch)
        {
            if (phase == null) throw new ArgumentNullException(nameof(phase));
            if (branches == null) throw new ArgumentNullException(nameof(branches));
            if (pool == null) throw new ArgumentNullException(nameof(pool));
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (weightScratch == null || weightScratch.Length < branches.Length) throw new ArgumentException("weightScratch too small", nameof(weightScratch));
            if (rejectScratch == null || rejectScratch.Length < branches.Length) throw new ArgumentException("rejectScratch too small", nameof(rejectScratch));

            // 0. exactly one draw per selection, taken first so every path consumes it.
            uint stateBefore = rng.State;
            float u = rng.NextFloat01();

            for (int i = 0; i < branches.Length; i++)
            {
                weightScratch[i] = 0f;
                rejectScratch[i] = RejectReason.NotInPhasePool;
            }

            bool healEligible = HealPunishEligible(in s, in t);
            bool idle = s.NeutralSeconds > phase.MaxNeutralSeconds;
            bool idleHardStop = s.NeutralSeconds > phase.MaxNeutralSeconds * t.AntiIdleHardStopFactor;

            // 1. duo grace: partner Broken → support only (A4 §7.3). Single boss never sets TokenGraceUntilTick.
            if (s.TokenGraceUntilTick > s.Tick)
            {
                return new SelectionResult(SelectionReason.Support, -1, RepositionGoal.Retreat, stateBefore, u, 0f, 0);
            }

            // 2. culmination (A4 §2.5): forced regardless of weights; still subject to frame / space filters.
            int cul = phase.CulminationBranchIndex;
            if (cul >= 0 && cul < branches.Length && s.BossHealth <= phase.CulminationThresholdHp && CulminationAvailable(phase, pool, cul, s.Tick))
            {
                RejectReason r = FrameAndSpaceFilter(branches[cul], in s);
                rejectScratch[cul] = r;
                if (r == RejectReason.Ok)
                {
                    weightScratch[cul] = 1f;
                    return new SelectionResult(SelectionReason.Culmination, cul, RepositionGoal.None, stateBefore, u, 1f, 1);
                }
                return new SelectionResult(SelectionReason.Reposition, -1, phase.DefaultReposition, stateBefore, u, 0f, 0);
            }

            // 3. anti-idle hard stop (A4 §4.3): the idle breaker gets first refusal. When it PASSES its hard filters it is
            // forced, exactly as before. When it FAILS it must not veto the rest of the pool: the anti-idle rule exists to
            // make the boss more aggressive after a lull, and an idle breaker whose own band excludes the current distance
            // would otherwise make it strictly unable to attack. Returning Reposition here deadlocked Morrowfang's Phase One
            // for an entire fight (idle breaker Chain Pounce needs 4.5-11 m; RepositionGoal.Approach parks the boss at
            // BossMotor.PreferredBandMax = 4.0 m, so the breaker was permanently out of band and no other branch was ever
            // evaluated). Falling through to rule 4 keeps idle == true, so GapCloser/RangedPressure still get the anti-idle
            // weight bonus and the relaxed cooldown; if the pool is empty too, rule 4's own candidates == 0 path repositions.
            // Pinned by MorrowfangBrainTests.AntiIdle_FallsThroughToThePoolWhenTheIdleBreakerIsOutOfBand.
            if (idleHardStop && phase.IdleBreakerBranchIndex >= 0 && phase.IdleBreakerBranchIndex < branches.Length)
            {
                int ib = phase.IdleBreakerBranchIndex;
                RejectReason r = HardFilter(branches[ib], in s, phase, branches, pool, in t, healEligible, idle, false);
                rejectScratch[ib] = r;
                if (r == RejectReason.Ok)
                {
                    weightScratch[ib] = 1f;
                    return new SelectionResult(SelectionReason.IdleBreaker, ib, RepositionGoal.None, stateBefore, u, 1f, 1);
                }
            }

            // 4. hard filters + weights over the phase pool in asset order.
            float total = 0f;
            int candidates = 0;
            int[] poolIdx = phase.PoolBranchIndices;
            for (int k = 0; k < poolIdx.Length; k++)
            {
                int i = poolIdx[k];
                if (i < 0 || i >= branches.Length) continue;
                BranchRuntime b = branches[i];
                RejectReason r = HardFilter(b, in s, phase, branches, pool, in t, healEligible, idle, false);
                if (r != RejectReason.Ok)
                {
                    rejectScratch[i] = r;
                    continue;
                }
                float w = Weight(b, i, in s, phase, in t, healEligible, idle);
                if (w <= 0f)
                {
                    rejectScratch[i] = RejectReason.ZeroWeight;
                    continue;
                }
                rejectScratch[i] = RejectReason.Ok;
                weightScratch[i] = w;
                total += w;
                candidates++;
            }

            if (candidates == 0 || total <= 0f)
            {
                return new SelectionResult(s.CommitTokenHeld ? SelectionReason.Reposition : SelectionReason.Support, -1, phase.DefaultReposition, stateBefore, u, 0f, 0);
            }

            // 5. deterministic roulette; asset order is the tie-break; last candidate absorbs float error.
            float draw = u * total;
            float acc = 0f;
            int lastCandidate = -1;
            for (int k = 0; k < poolIdx.Length; k++)
            {
                int i = poolIdx[k];
                if (i < 0 || i >= branches.Length || weightScratch[i] <= 0f) continue;
                lastCandidate = i;
                acc += weightScratch[i];
                if (draw < acc)
                {
                    return new SelectionResult(SelectionReason.Weighted, i, RepositionGoal.None, stateBefore, u, total, candidates);
                }
            }
            return new SelectionResult(SelectionReason.Weighted, lastCandidate, RepositionGoal.None, stateBefore, u, total, candidates);
        }

        /// <summary>
        /// QA/Practice ForceAttack: the forced branch must still pass the hard safety filters unless the dev unsafe flag is set
        /// (Contracts IBossEncounter.ForceAttack doc). "Is a culmination" is NOT a safety filter — it is the weighting rule that
        /// keeps culminations out of the roulette (rule 2 forces them) — so a forced culmination is allowed through here.
        /// Without this, ForceAttack could never produce a culmination and Practice could not drill one.
        /// Pinned by MorrowfangBrainTests.Culmination_CanBeForcedByPractice.
        /// </summary>
        public static RejectReason CheckForced(BranchRuntime b, in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool, in BrainTuning t, bool ignoreCooldownAndRepeat)
        {
            if (ignoreCooldownAndRepeat) return FrameAndSpaceFilter(b, in s);
            return HardFilter(b, in s, phase, branches, pool, in t, HealPunishEligible(in s, in t), s.NeutralSeconds > phase.MaxNeutralSeconds, true);
        }

        /// <summary>
        /// D-012 heal punish: eligible only while the committed state is Healing (animation began), inside the authored window,
        /// never on the first heal of the attempt, never twice within the minimum interval.
        /// </summary>
        public static bool HealPunishEligible(in SelectionSnapshot s, in BrainTuning t)
        {
            if (s.PlayerState != PlayerCommittedState.Healing) return false;
            if (s.PlayerStateEnteredTick == long.MinValue) return false;
            long elapsed = s.Tick - s.PlayerStateEnteredTick;
            if (elapsed < t.HealPunishWindowStartTicks || elapsed > t.HealPunishWindowEndTicks) return false;
            if (t.HealPunishFirstHealExempt && s.HealCountThisAttempt < 2) return false;
            if (s.LastHealPunishTick != long.MinValue && s.Tick - s.LastHealPunishTick < t.HealPunishMinIntervalTicks) return false;
            return true;
        }

        private static bool CulminationAvailable(PhaseRuntime phase, IBranchPoolView pool, int cul, long tick)
        {
            int uses = pool.UseCount(cul);
            if (uses == 0) return true;
            if (phase.CulminationRepeat == RepeatPolicy.Once) return false;
            return tick - pool.LastUsedTick(cul) >= phase.CulminationCooldownTicks;
        }

        private static RejectReason FrameAndSpaceFilter(BranchRuntime b, in SelectionSnapshot s)
        {
            if (b.RequiredRunwayForward > 0f && s.FreeRunwayForward < b.RequiredRunwayForward) return RejectReason.ArenaSpace;
            if (b.RequiresLineOfSight && !s.LineOfSight) return RejectReason.LineOfSight;
            if (b.RequiresBossInSafeFrame && !s.BossInSafeFrame) return RejectReason.CameraVisibility;
            return RejectReason.Ok;
        }

        private static RejectReason HardFilter(BranchRuntime b, in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool,
            in BrainTuning t, bool healEligible, bool idle, bool allowCulmination)
        {
            if (b.IsCulmination && !allowCulmination) return RejectReason.CulminationSpent;   // culminations are forced by rule 2, never weighted
            if (!s.HasPlayer) return RejectReason.Distance;

            long until = pool.CooldownUntil(b.Index);   // long.MinValue when never used: compare, never subtract (overflow)
            if (until > s.Tick)
            {
                long remaining = until - s.Tick;
                bool relaxable = idle && (b.Has(BranchTag.GapCloser) || b.Has(BranchTag.RangedPressure));
                if (!(relaxable && remaining <= t.IdleRelaxedCooldownFraction * b.CooldownTicks)) return RejectReason.Cooldown;
            }
            if (s.Distance < b.DistanceMin || s.Distance > b.DistanceMax) return RejectReason.Distance;
            float ang = s.SignedAngleDegrees < 0f ? -s.SignedAngleDegrees : s.SignedAngleDegrees;
            if (ang > b.AngleHalfWidthDegrees) return RejectReason.Angle;

            // anti-repeat: group rule (branch flag or phase-wide group), then explicit predecessor / successor lists
            if (s.LastBranchIndex >= 0 && s.LastBranchIndex < branches.Length)
            {
                BranchRuntime last = branches[s.LastBranchIndex];
                if ((b.NoConsecutive || phase.GroupIsNoConsecutive(b.GroupHash)) && b.GroupHash == last.GroupHash) return RejectReason.NoConsecutive;
                if (Contains(b.ForbiddenPredecessorHashes, last.IdHash)) return RejectReason.ForbiddenPredecessor;
                if (Contains(last.ForbiddenSuccessorHashes, b.IdHash)) return RejectReason.ForbiddenSuccessor;
            }

            RejectReason fs = FrameAndSpaceFilter(b, in s);
            if (fs != RejectReason.Ok) return fs;

            if (b.RequiresCommitToken && !s.CommitTokenHeld) return RejectReason.Token;
            int projectiles = b.TotalProjectiles;
            if (projectiles > 0)
            {
                int free = b.UsesPeakBudget ? s.ProjectileBudgetFreePeak : s.ProjectileBudgetFree;
                if (projectiles > free) return RejectReason.ProjectileBudget;
            }
            if (b.HealPunishOnly && !healEligible) return RejectReason.HealNotVisible;
            return RejectReason.Ok;
        }

        private static float Weight(BranchRuntime b, int index, in SelectionSnapshot s, PhaseRuntime phase, in BrainTuning t, bool healEligible, bool idle)
        {
            float w = b.BaseWeight;
            if (w <= 0f) return 0f;
            w *= DistanceFit(s.Distance, b.DistanceMin, b.DistanceMax, t.DistanceBandTaperFraction, t.DistanceBandEdgeWeight);
            if (s.LastBranchIndex >= 0 && b.GroupHash == s.LastGroupHash) w *= t.SameGroupWeightFactor;           // soft anti-repeat
            if (index == s.LastBranchIndex || index == s.PrevBranchIndex) w *= t.PreviousTwoWeightFactor;          // previous two (§10.7)
            if (healEligible && b.Has(BranchTag.HealPunish)) w *= t.HealPunishWeightFactor;
            if (s.GuardStreak4s >= t.GuardStreakThreshold && b.Has(BranchTag.GuardPressure)) w *= t.GuardStreakWeightFactor;
            if (s.RetreatDistanceLast1_5s >= t.RetreatDistanceThresholdMetres && b.Has(BranchTag.AntiRetreat)) w *= t.RetreatWeightFactor;
            if (s.TimeInCloseRangeSeconds >= t.HuggingSecondsThreshold && b.Has(BranchTag.AntiHugging)) w *= t.HuggingWeightFactor;
            if (idle && (b.Has(BranchTag.GapCloser) || b.Has(BranchTag.RangedPressure))) w *= t.AntiIdleWeightFactor;
            return w < 0f ? 0f : w;
        }

        /// <summary>1.0 inside the core band, tapering linearly to <paramref name="edgeWeight"/> at the band edges (A4 §4.3 FitCurve).</summary>
        public static float DistanceFit(float d, float min, float max, float taperFraction, float edgeWeight)
        {
            float band = max - min;
            if (band <= 0f) return 1f;
            float taper = band * taperFraction;
            if (taper <= 0f) return 1f;
            float lo = min + taper;
            float hi = max - taper;
            if (d >= lo && d <= hi) return 1f;
            if (d < lo)
            {
                float f = (d - min) / taper;
                if (f < 0f) f = 0f;
                return edgeWeight + (1f - edgeWeight) * f;
            }
            float g = (max - d) / taper;
            if (g < 0f) g = 0f;
            return edgeWeight + (1f - edgeWeight) * g;
        }

        private static bool Contains(int[] arr, int value)
        {
            if (arr == null) return false;
            for (int i = 0; i < arr.Length; i++) if (arr[i] == value) return true;
            return false;
        }
    }
}
