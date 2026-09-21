// Bellwrought.Tests.EditMode.Bosses — shared plain-data fixtures: the Morrowfang Phase One pool transcribed from A4 §5.1
// (weights, bands, cooldowns, groups, rules are A4 starting values) plus a hand-built BossRuntime and fake host objects.
// No ScriptableObjects, no scene: everything the brain and the state machine need is plain C#.
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    internal static class BossTestData
    {
        public const int Snap = 0, Rake = 1, RakeBite = 2, Pounce = 3, Circle = 4, Toll = 5, Rush = 6, TwinPounce = 7;
        public const float MorrowfangHealth = 1180f;
        public const float MorrowfangPhase2Floor = 649f;   // round(1180 × 0.55)

        /// <summary>Morrowfang P1 rows (A4 §5.1) plus Twin Pounce so the forbidden-successor rule is exercised in one pool.</summary>
        public static BranchRuntime[] MorrowfangPool()
        {
            List<BranchRuntime> l = new List<BranchRuntime>();
            l.Add(BranchRuntime.Simple(Snap, "morrowfang.p1.bell_jaw_snap", "snap", 30f, 0f, 2.6f, 1.6f, 0.42f, 0.12f, 0.58f, BranchTag.QuickCheck));
            l.Add(BranchRuntime.Simple(Rake, "morrowfang.p1.foreclaw_rake", "rake", 28f, 0f, 3.4f, 2.0f, 0.55f, 0.25f, 0.85f, BranchTag.Committed, noConsecutive: true));
            BranchRuntime rakeBite = BranchRuntime.Simple(RakeBite, "morrowfang.p1.rake_bite_delay", "rake", 16f, 0f, 3.2f, 5.0f, 0.55f, 0.25f, 0.72f, BranchTag.DelayedRhythm, noConsecutive: true);
            rakeBite.Steps = new[]
            {
                rakeBite.Steps[0],
                new StepRuntime { AttackId = "morrowfang.p1.bell_jaw_snap", AttackIdHash = StableHash.Of("morrowfang.p1.bell_jaw_snap"), TellTicks = 0, ActiveStartTicks = 0, ActiveEndTicks = Sim.TicksFromSeconds(0.12f), RecoveryTicks = Sim.TicksFromSeconds(0.72f), GapBeforeTicks = Sim.TicksFromSeconds(0.34f), DamageClass = DamageClass.Low, Deflectable = DeflectableBy.PerfectGuard, InterruptClass = InterruptClass.Light, Condition = StepConditionKind.Always },
            };
            l.Add(rakeBite);
            l.Add(BranchRuntime.Simple(Pounce, "morrowfang.p1.chain_pounce", "pounce", 34f, 4.5f, 11.0f, 3.5f, 0.74f, 0.40f, 1.15f, BranchTag.GapCloser | BranchTag.HealPunish));
            l.Add(BranchRuntime.Simple(Circle, "morrowfang.p1.dragging_circle", "circle", 18f, 2.5f, 7.0f, 6.0f, 0.50f, 1.50f, 0.75f, BranchTag.None, noConsecutive: true));
            l.Add(BranchRuntime.Simple(Toll, "morrowfang.p1.collar_toll", "toll", 20f, 3.5f, 12.0f, 7.0f, 0.62f, 0.52f, 1.20f, BranchTag.RangedPressure | BranchTag.AntiRetreat));
            BranchRuntime rush = BranchRuntime.Simple(Rush, "morrowfang.p1.shoulder_rush", "rush", 12f, 6.0f, 14.0f, 6.5f, 0.82f, 1.00f, 1.05f, BranchTag.HealPunish | BranchTag.AntiRetreat);
            rush.ForbiddenPredecessorHashes = new[] { StableHash.Of("morrowfang.p2.twin_pounce") };
            l.Add(rush);
            BranchRuntime twin = BranchRuntime.Simple(TwinPounce, "morrowfang.p2.twin_pounce", "pounce", 22f, 4.0f, 11.0f, 8.0f, 0.74f, 0.80f, 1.35f, BranchTag.PhaseSignature | BranchTag.GapCloser);
            twin.ForbiddenSuccessorHashes = new[] { StableHash.Of("morrowfang.p1.shoulder_rush") };
            l.Add(twin);
            return l.ToArray();
        }

        public static PhaseRuntime Phase1(BranchRuntime[] branches)
        {
            int[] pool = new int[branches.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = i;
            return new PhaseRuntime
            {
                Index = 1,
                PoolBranchIndices = pool,
                EntryAbsoluteHp = MorrowfangHealth,
                NextEntryAbsoluteHp = MorrowfangPhase2Floor,
                TransitionTicks = Sim.TicksFromSeconds(4f),
                TransitionSkipEarliestTicks = Sim.TicksFromSeconds(2f),
                BreakOnEnter = BreakCarryPolicy.Preserve,
                MaxNeutralSeconds = 2.6f,
                IdleBreakerBranchIndex = Pounce,
                AcquireTurnRateScale = 1f,
                DefaultReposition = RepositionGoal.Approach,
            };
        }

        public static PhaseRuntime Phase2(BranchRuntime[] branches)
        {
            int[] pool = new int[branches.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = i;
            return new PhaseRuntime
            {
                Index = 2,
                PoolBranchIndices = pool,
                EntryAbsoluteHp = MorrowfangPhase2Floor,
                NextEntryAbsoluteHp = 0f,
                TransitionTicks = Sim.TicksFromSeconds(4f),
                TransitionSkipEarliestTicks = Sim.TicksFromSeconds(2f),
                BreakOnEnter = BreakCarryPolicy.Preserve,
                MaxNeutralSeconds = 2.2f,
                IdleBreakerBranchIndex = TwinPounce,
                AcquireTurnRateScale = 1.25f,
                DefaultReposition = RepositionGoal.Approach,
            };
        }

        /// <summary>Morrowfang Break (BALANCE §7): 255, delay 3.2 s, 30/s, riposte 2.4 s, head 1.15× / 1.4 s. Stagger 0.6 s, get-up 0.8 s (A4 starting values).</summary>
        public static BreakTuning MorrowfangBreak()
        {
            return new BreakTuning(255f, Sim.TicksFromSeconds(3.2f), 30f / Sim.TickHz, Sim.TicksFromSeconds(0.6f), Sim.TicksFromSeconds(2.4f), Sim.TicksFromSeconds(0.8f), 1.15f, Sim.TicksFromSeconds(1.4f));
        }

        /// <summary>BALANCE §4 general Break values used by the effigy: delay 3.0 s, 30/s, riposte 2.4 s.</summary>
        public static BreakTuning EffigyBreak()
        {
            return new BreakTuning(255f, Sim.TicksFromSeconds(3.0f), 30f / Sim.TickHz, Sim.TicksFromSeconds(0.6f), Sim.TicksFromSeconds(2.4f), Sim.TicksFromSeconds(0.8f), 1.15f, Sim.TicksFromSeconds(1.4f));
        }

        public static BossRuntime Morrowfang(int introSeconds = 0)
        {
            BranchRuntime[] branches = MorrowfangPool();
            PhaseRuntime[] phases = { Phase1(branches), Phase2(branches) };
            return new BossRuntime("morrowfang", MorrowfangHealth, branches, phases, MorrowfangBreak(),
                new BossLifecycleTiming(Sim.TicksFromSeconds(introSeconds), Sim.TicksFromSeconds(1.5f), Sim.TicksFromSeconds(2.5f), Sim.TicksFromSeconds(0.4f)),
                BrainTuning.FromDefaults(), BossPacing.FromDefaults(), 12.5f, Vector3.zero, 1.1f, 1.2f, new HurtboxCapsule[0]);
        }

        /// <summary>Everything a state machine needs, built from plain data with a single-boss token and no publisher.</summary>
        public sealed class Rig
        {
            public readonly BossRuntime Runtime;
            public readonly BreakMeterModel Break;
            public readonly BranchPool Pool;
            public readonly SelectionAuditLog Audit;
            public readonly SingleBossCommitToken Token;
            public readonly ProjectileBudget Projectiles;
            public readonly CombatantId Id = new CombatantId(2);
            public readonly ICombatRng Rng;
            public readonly RecordingListener Listener;
            public readonly BossStateMachine Machine;

            public Rig(uint seed, int introSeconds = 0)
            {
                Runtime = Morrowfang(introSeconds);
                Break = new BreakMeterModel(Runtime.Break);
                Pool = new BranchPool(Runtime.Branches.Length);
                Audit = new SelectionAuditLog();
                Token = new SingleBossCommitToken(Id);
                Projectiles = new ProjectileBudget(BossBalanceDefinition.Defaults.ProjectileNormalCap, BossBalanceDefinition.Defaults.ProjectilePeakCap);
                Rng = new XorShift128(1u);
                Listener = new RecordingListener();
                Machine = new BossStateMachine(Runtime, Break, Pool, Audit, Token, Projectiles, Id, Rng, null, Listener);
                Machine.Reset(seed, 0);
            }

            /// <summary>Snapshot for one tick: player at the given distance / angle with the machine's own history filled in.</summary>
            public SelectionSnapshot Snapshot(long tick, float distance, float angle = 0f, PlayerCommittedState state = PlayerCommittedState.Idle, float health = MorrowfangHealth)
            {
                SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
                b.Distance = distance;
                b.SignedAngleDegrees = angle;
                b.PlayerPosition = new Vector3(0f, 0f, distance);
                b.PlayerState = state;
                b.PlayerStateEnteredTick = tick;
                b.BossHealth = health;
                b.BossHealthFraction = health / MorrowfangHealth;
                Machine.FillHistory(ref b, tick);
                return b.ToSnapshot();
            }
        }

        public sealed class RecordingListener : IBossStateListener
        {
            public readonly List<string> Events = new List<string>();
            public int ActiveStarts, ActiveEnds, Cancels, Completions, PhaseEntries, Repositions;
            public BranchCancelReason LastCancel = BranchCancelReason.None;
            public RepositionGoal LastRepositionGoal = RepositionGoal.None;
            /// <summary>The distance the brain asked the motor to walk to, or negative for "no opinion" (R-040).</summary>
            public float LastRepositionDistance = -1f;

            public void OnStateChanged(BossState from, BossState to, StaggerKind stagger, long tick) { Events.Add(tick + " " + from + "→" + to); }
            public void OnBranchFrozen(in BranchInstance branch, BranchRuntime runtime, in SelectionSnapshot snapshot) { Events.Add(snapshot.Tick + " freeze " + runtime.Id); }
            public void OnStepActiveStart(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick) { ActiveStarts++; Events.Add(tick + " active " + step.AttackId + " " + instance); }
            public void OnStepActiveEnd(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick) { ActiveEnds++; }
            public void OnBranchCancelled(BranchCancelReason reason, int stepIndex, long tick) { Cancels++; LastCancel = reason; Events.Add(tick + " cancel " + reason); }
            public void OnBranchCompleted(in BranchInstance branch, long tick) { Completions++; }
            public void OnRepositionRequested(RepositionGoal goal, float desiredDistanceMetres, long tick)
            {
                Repositions++;
                LastRepositionGoal = goal;
                LastRepositionDistance = desiredDistanceMetres;
            }
            public void OnPhaseEntered(int phaseIndex, bool viaTransition, long tick) { PhaseEntries++; Events.Add(tick + " phase " + phaseIndex + (viaTransition ? " (transition)" : "")); }
        }

        /// <summary>Planar fake body for BossHealth tests.</summary>
        public sealed class FakeBody : IBossBody
        {
            public long Tick;
            public Vector3 SimPosition => Vector3.zero;
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => new Vector3(0f, 1.2f, 0f);
            public int HurtboxCount => 2;
            public long CurrentTick => Tick;
            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface, out float healthMultiplier, out float breakMultiplier)
            {
                capsule = new Capsule(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.5f, 0f), 0.5f);
                zone = index == 0 ? HurtZone.Body : HurtZone.Head;
                surface = SurfaceFamily.Flesh;
                healthMultiplier = 1f;
                breakMultiplier = 1f;
            }
            public void GetBodyVolume(long tick, out Capsule capsule) { capsule = new Capsule(Vector3.zero, Vector3.up * 2f, 1.1f); }
        }

        public static HitContext Hit(long tick, CombatantId target, int hurtbox = 0, uint sequence = 1u)
        {
            AttackInstanceId inst = AttackInstanceId.Mint(new CombatantId(1), sequence);
            return new HitContext(tick, inst, new CombatantId(1), target, StableHash.Of("vigil.heavy"), 0f, hurtbox == 0 ? HurtZone.Body : HurtZone.Head, SurfaceFamily.Flesh, ContactBand.Blade,
                new Vector3(0f, 1f, -1f), Vector3.back, hurtbox);
        }
    }
}
