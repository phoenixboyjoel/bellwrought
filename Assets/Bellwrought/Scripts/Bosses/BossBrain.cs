// Bellwrought.Bosses — pure, deterministic weighted branch selection (A4 §4; spec §10.7, §15.4; D-012).
//
// WAVE E / D-024e — WHAT THE FAIRNESS GATE IS NOW, AND WHY.
// §15.4 lists what a boss may respond to. "Line of sight" is on that list; the camera frustum is not, and §11 (line 1277)
// always expected the boss to be able to leave the frame legitimately — its answer was an off-screen indicator, not a
// boss that stops attacking. The old gate (RequiresBossInSafeFrame → RejectReason.CameraVisibility) confused READABLE
// with CURRENTLY BEING READ. Those were the same thing under a fixed camera and are not the same thing under D-024's
// free orbit, where "currently being read" is a thing the player controls — i.e. an off switch for the boss.
// So the intent survives in three camera-independent pieces, and this file owns the first:
//   1. the boss does not commit an attack it cannot draw a clear line to (RequiresLineOfSight, default true, cast
//      against ArenaSolid by BossPerception);
//   2. every branch must carry a cue id, so the tell exists on channels a player looking elsewhere still receives
//      (BranchDefinition.Validate);
//   3. nothing in this file, or in the snapshot it reads, can see the camera at all — the fields were deleted, not
//      ignored, so the guarantee is structural rather than a promise. R-042 supersedes R-033.
// Deliberately NOT done: any lock- or camera-aware weighting. It would be either exploitable in the same shape (if it
// ever lowered pressure) or difficulty tuning against a model we do not have — R-031 and R-032 are open because this
// fight was tuned against a model once already.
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
                return Repositioning(SelectionReason.Reposition, in s, phase, branches, pool, in t, healEligible, idle, stateBefore, u);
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
                return Repositioning(s.CommitTokenHeld ? SelectionReason.Reposition : SelectionReason.Support,
                    in s, phase, branches, pool, in t, healEligible, idle, stateBefore, u);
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
        /// Metres past a band edge a reposition target sits, so that ARRIVING at it lands inside the band rather than on
        /// its boundary. Derived, not picked: one tick of Morrowfang's 4.2 m/s motor is 0.07 m, and R-040's freeze was
        /// caused by a boundary exactly that fragile — the arcs park the hound at 3.50 m and broken_toll rejected at its
        /// own 3.5 m minimum by float epsilon. It also has to stay far below the narrowest authored band in the game
        /// (bell_jaw_snap is 2.6 m wide) so it can never make a band unreachable. 0.25 m is ~3 tick-steps and under a
        /// tenth of the narrowest band. It moves where the boss WALKS; it does not widen any authored band.
        /// </summary>
        public const float RepositionBandInsetMetres = 0.25f;

        /// <summary>
        /// R-040. The brain could not select, so the boss repositions — but "reposition" used to mean "hand the motor the
        /// phase's default goal", and a default goal the motor considers already satisfied is a boss standing still for a
        /// reason no player can see. It froze Phase Two at exactly 3.50 m, which is the same SHAPE of defect as the
        /// original BossBrain deadlock.
        ///
        /// The fix is selection logic, not numbers: the brain holds the branch bands, so it is the only thing that knows
        /// which distances are USABLE. It asks, of every branch in the pool, "would you be legal if the boss stood at the
        /// nearest point of your band?", takes the nearest distance that answers yes, and hands the motor that number
        /// along with the direction. No authored band is widened and no authored band is consulted for anything except
        /// where to walk.
        /// </summary>
        /// <returns>False when no distance helps (everything is on cooldown or anti-repeat); the caller then falls back
        /// to the phase default, and BossMotor's own liveness rule keeps the boss moving.</returns>
        public static bool TryChooseRepositionDistance(in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool,
            in BrainTuning t, bool healEligible, bool idle, out float desiredDistanceMetres, out RepositionGoal goal)
        {
            desiredDistanceMetres = -1f;
            goal = RepositionGoal.None;
            if (!s.HasPlayer || branches == null || phase == null || phase.PoolBranchIndices == null) return false;

            float bestDistance = -1f;
            float bestDelta = float.MaxValue;
            int[] poolIdx = phase.PoolBranchIndices;
            for (int k = 0; k < poolIdx.Length; k++)
            {
                int i = poolIdx[k];
                if (i < 0 || i >= branches.Length) continue;
                BranchRuntime b = branches[i];
                if (b.IsCulmination) continue;                       // forced by rule 2; never a reason to walk anywhere
                float lo = b.DistanceMin + RepositionBandInsetMetres;
                float hi = b.DistanceMax - RepositionBandInsetMetres;
                if (hi < lo) { float mid = 0.5f * (b.DistanceMin + b.DistanceMax); lo = mid; hi = mid; }   // band narrower than two insets
                float target = s.Distance < lo ? lo : (s.Distance > hi ? hi : s.Distance);
                float delta = target - s.Distance;
                if (delta < 0f) delta = -delta;
                if (delta <= 1e-4f) continue;                        // already there: distance is not why this branch failed
                if (delta >= bestDelta) continue;                    // asset order is the tie-break, as everywhere else
                if (HardFilter(b, in s, target, phase, branches, pool, in t, healEligible, idle, false) != RejectReason.Ok) continue;
                bestDelta = delta;
                bestDistance = target;
            }

            if (bestDistance < 0f) return false;
            desiredDistanceMetres = bestDistance;
            goal = bestDistance < s.Distance ? RepositionGoal.Approach : RepositionGoal.Retreat;
            return true;
        }

        /// <summary>
        /// R-072 - THE DEAD ZONE, AND THE RULE THAT REMOVES IT (H-R3 R20).
        ///
        /// Measured in the Wave H gate run: a player standing at 9 m - which is the arena's own fight-start threshold,
        /// so it is the first place a real player stands - took ZERO attacks in fifteen seconds. Not a camera finding
        /// (the count was identical at all 24 yaws); a geometry one.
        ///
        /// At 9 m only two phase-one branches are legal at all, and BOTH need forward runway: Chain Pounce 6.0 m and
        /// Shoulder Rush 8.0 m. Every attack and every Approach pushes the boss toward the player, so over a fight the
        /// pair marches across the arena until the boss is pinned against the wall FACING OUTWARD - at which point its
        /// forward runway is ~0, both branches reject on <see cref="RejectReason.ArenaSpace"/>, the brain returns
        /// Reposition, and the machine falls back to the phase default... which is <c>Approach</c>. <b>A boss with no
        /// runway walked further into the wall.</b> Nothing in the framework could recover the space.
        ///
        /// H-R3 R20 is the rule, datamined: movement acts are gated on arena space, and a boss with no room <i>picks a
        /// different act</i> rather than walking into a wall. So when the only thing stopping the pool is space, the
        /// brain names a retreat far enough to restore the runway the pool actually needs. Backing off by k metres
        /// increases the forward ray-circle distance by exactly k, so the distance is derived rather than chosen, and
        /// it is capped at the pool's own widest band so the boss can never back itself out of its own kit.
        ///
        /// <b>No band was widened and no cooldown was lowered to paper over this.</b> The bands and the runway
        /// requirements are exactly what they were; what changed is that "I have no room" now produces a goal that
        /// makes room instead of a goal that spends it.
        /// </summary>
        public static bool TryRecoverArenaSpace(in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, out float desiredDistanceMetres)
        {
            desiredDistanceMetres = -1f;
            if (!s.HasPlayer || branches == null || phase == null || phase.PoolBranchIndices == null) return false;

            float smallestDeficit = float.MaxValue;
            float widestBand = 0f;
            int[] poolIdx = phase.PoolBranchIndices;
            for (int k = 0; k < poolIdx.Length; k++)
            {
                int i = poolIdx[k];
                if (i < 0 || i >= branches.Length) continue;
                BranchRuntime b = branches[i];
                if (b.DistanceMax > widestBand) widestBand = b.DistanceMax;
                if (b.RequiredRunwayForward <= 0f) continue;                 // needs no room; space is not why it failed
                if (b.IsCulmination) continue;                               // forced by rule 2, never a reason to walk
                if (s.Distance < b.DistanceMin || s.Distance > b.DistanceMax) continue;   // out of band here for a different reason
                float deficit = b.RequiredRunwayForward - s.FreeRunwayForward;
                if (deficit <= 0f) return false;                             // this branch HAS its room: space is not the problem
                if (deficit < smallestDeficit) smallestDeficit = deficit;
            }
            if (smallestDeficit >= float.MaxValue) return false;

            float target = s.Distance + smallestDeficit;
            if (widestBand > 0f && target > widestBand) target = widestBand;
            if (target <= s.Distance + 1e-4f) return false;                  // backing off would not help
            desiredDistanceMetres = target;
            return true;
        }

        private static SelectionResult Repositioning(SelectionReason reason, in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches,
            IBranchPoolView pool, in BrainTuning t, bool healEligible, bool idle, uint stateBefore, float u)
        {
            float desired;
            RepositionGoal goal;
            if (TryChooseRepositionDistance(in s, phase, branches, pool, in t, healEligible, idle, out desired, out goal))
                return new SelectionResult(reason, -1, goal, stateBefore, u, 0f, 0, desired);
            // R-072: TryChooseRepositionDistance asks "is there a DISTANCE that helps", and at the wall the answer is no
            // because the obstacle is not distance at all. Ask the other question before falling back to a default that
            // walks the boss further into the thing that is blocking it.
            float spaceTarget;
            if (TryRecoverArenaSpace(in s, phase, branches, out spaceTarget))
                return new SelectionResult(reason, -1, RepositionGoal.Retreat, stateBefore, u, 0f, 0, spaceTarget);
            return new SelectionResult(reason, -1, phase.DefaultReposition, stateBefore, u, 0f, 0);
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

        /// <summary>
        /// The space-and-readability filter. D-024e removed its camera term; what is left is arena space and the
        /// line-of-sight test §15.4 actually names. Both are properties of the world, and neither moves when the player
        /// moves the camera — which is the whole point (R-042).
        /// </summary>
        private static RejectReason FrameAndSpaceFilter(BranchRuntime b, in SelectionSnapshot s)
        {
            if (b.RequiredRunwayForward > 0f && s.FreeRunwayForward < b.RequiredRunwayForward) return RejectReason.ArenaSpace;
            if (b.RequiresLineOfSight && !s.LineOfSight) return RejectReason.LineOfSight;
            return RejectReason.Ok;
        }

        private static RejectReason HardFilter(BranchRuntime b, in SelectionSnapshot s, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool,
            in BrainTuning t, bool healEligible, bool idle, bool allowCulmination)
        {
            return HardFilter(b, in s, s.Distance, phase, branches, pool, in t, healEligible, idle, allowCulmination);
        }

        /// <summary>
        /// The hard filter with the boss-to-player distance supplied explicitly. <see cref="Select"/> always passes the
        /// real one; <see cref="TryChooseRepositionDistance"/> passes a HYPOTHETICAL one to ask "would this branch be
        /// legal if the boss stood there?", which is how the reposition goal stops being a guess (R-040). Every other
        /// term is read from the snapshot unchanged, so the answer is exact for distance and an approximation for the
        /// position-dependent terms (runway, line of sight) — acceptable, because the result is a GOAL that is
        /// re-evaluated on every tick of Reposition, not a commitment.
        /// </summary>
        private static RejectReason HardFilter(BranchRuntime b, in SelectionSnapshot s, float distance, PhaseRuntime phase, BranchRuntime[] branches, IBranchPoolView pool,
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
            if (distance < b.DistanceMin || distance > b.DistanceMax) return RejectReason.Distance;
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
