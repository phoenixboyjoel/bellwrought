// Bellwrought.Tests.PlayMode.Capture — the symptom half of the Wave G instance-id defect. A boss pool of exactly one branch
// means every activation IS the same attack; each one publishes a HitLanded at the one target the boss ever hits in a capture
// (the player), and the real OneHitPerInstance invariant must never flag. Before the fix, BossStateMachine.Reset zeroed the
// instance sequence, so the attempt-two activations re-used attempt one's ids and this reported DOUBLE_HIT — 15 of them in
// the 2026-09-20 morrowfang-phase1-all-attacks capture.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Capture;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class BossInstanceDoubleHitTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Boss = new CombatantId(2);

        private EventBus _bus;
        private EventLedger _ledger;
        private InvariantContext _ctx;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _ledger = new EventLedger(_bus, Player, Boss, "boss");
            _ctx = new InvariantContext { Ledger = _ledger };
        }

        [TearDown]
        public void TearDown()
        {
            _ledger.Dispose();
            _bus.Dispose();
        }

        /// <summary>One branch in the pool, so every activation the machine makes is the same attack.</summary>
        private static BossRuntime OneAttackBoss()
        {
            BranchRuntime[] branches =
            {
                BranchRuntime.Simple(0, "morrowfang.p1.bell_jaw_snap", "snap", 30f, 0f, 2.6f, 1.6f, 0.42f, 0.12f, 0.58f, BranchTag.QuickCheck),
            };
            PhaseRuntime[] phases =
            {
                new PhaseRuntime
                {
                    Index = 1, PoolBranchIndices = new[] { 0 }, EntryAbsoluteHp = 1180f, NextEntryAbsoluteHp = 0f,
                    TransitionTicks = Sim.TicksFromSeconds(4f), TransitionSkipEarliestTicks = Sim.TicksFromSeconds(2f),
                    BreakOnEnter = BreakCarryPolicy.Preserve, MaxNeutralSeconds = 2.6f, IdleBreakerBranchIndex = 0,
                    AcquireTurnRateScale = 1f, DefaultReposition = RepositionGoal.Approach,
                },
            };
            BreakTuning brk = new BreakTuning(255f, Sim.TicksFromSeconds(3.2f), 30f / Sim.TickHz,
                Sim.TicksFromSeconds(0.6f), Sim.TicksFromSeconds(2.4f), Sim.TicksFromSeconds(0.8f), 1.15f, Sim.TicksFromSeconds(1.4f));
            return new BossRuntime("morrowfang", 1180f, branches, phases, brk,
                new BossLifecycleTiming(0, Sim.TicksFromSeconds(1.5f), Sim.TicksFromSeconds(2.5f), Sim.TicksFromSeconds(0.4f)),
                BrainTuning.FromDefaults(), BossPacing.FromDefaults(), 12.5f, Vector3.zero, 1.1f, 1.2f, new HurtboxCapsule[0]);
        }

        private static SelectionSnapshot Snapshot(BossStateMachine m, long tick)
        {
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
            b.Distance = 2.0f;
            b.PlayerPosition = new Vector3(0f, 0f, 2.0f);
            b.PlayerState = PlayerCommittedState.Idle;
            b.PlayerStateEnteredTick = tick;
            b.BossHealth = 1180f;
            b.BossHealthFraction = 1f;
            m.FillHistory(ref b, tick);
            return b.ToSnapshot();
        }

        private bool CheckTick(ScenarioInvariant inv, long tick)
        {
            _bus.Flush();
            _ctx.Tick = tick;
            inv.Check(_ctx);
            bool violated = inv.ViolatedThisTick;
            _ledger.EndTick(tick);
            return violated;
        }

        [Test]
        public void TheSameBossAttackAcrossARetry_RaisesNoDoubleHit()
        {
            BossRuntime rt = OneAttackBoss();
            BreakMeterModel brk = new BreakMeterModel(rt.Break);
            BossStateMachine m = new BossStateMachine(rt, brk, new BranchPool(rt.Branches.Length), new SelectionAuditLog(),
                new SingleBossCommitToken(Boss), new ProjectileBudget(12, 18), Boss, new XorShift128(1u), null, null);

            ScenarioInvariant inv = ScenarioInvariant.Create("OneHitPerInstance");
            inv.Begin(_ctx);
            Assert.AreEqual("DOUBLE_HIT", inv.Flag);

            List<AttackInstanceId> activations = new List<AttackInstanceId>();
            AttackInstanceId last = AttackInstanceId.None;
            long tick = 0;
            m.Reset(9u, tick);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                m.Begin(tick);
                for (int i = 0; i < 600; i++)
                {
                    m.Tick(Snapshot(m, tick));
                    if (m.StepActive && m.ActiveInstance != last)
                    {
                        last = m.ActiveInstance;
                        activations.Add(last);
                        // every boss hit in a real capture lands on the one target, player/body
                        _bus.Publish(new HitLanded(tick, last, Boss, Player, 0, 18f, 0f, HurtZone.Body, SurfaceFamily.Cloth,
                            Vector3.zero, Vector3.up, ReactionKind.HeavyStagger, InterruptClass.Medium, 0f, 0f));
                    }
                    Assert.IsFalse(CheckTick(inv, tick), "DOUBLE_HIT at tick " + tick + " (instance " + last + ")");
                    tick++;
                }
                m.Reset(9u, tick);   // retry in place, as ArenaSceneRoot.RetryNow does after a death
            }

            Assert.Greater(activations.Count, 3, "three 10 s attempts of a one-branch pool produce several activations");
            Assert.AreEqual(0, inv.Violations, "the same attack run many times is many instances, never a repeated one");
        }
    }
}
