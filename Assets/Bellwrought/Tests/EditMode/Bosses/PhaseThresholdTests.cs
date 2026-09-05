// Bellwrought.Tests.EditMode.Bosses — QA_MATRIX E14 skeleton (PhaseThresholdTests): floors clamp, overflow is discarded and
// reported, Break intake freezes while floored, the current step finishes before the transition, death only at floor 0,
// exactly one transition and one death. A4 §2.4 / §13.1.
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    [Category("Boss")]
    public sealed class PhaseThresholdTests
    {
        private sealed class Harness
        {
            public readonly BossTestData.Rig Rig;
            public readonly BossTestData.FakeBody Body = new BossTestData.FakeBody();
            public readonly BossHealth Health;
            public long Tick;

            public Harness()
            {
                Rig = new BossTestData.Rig(11u);
                Health = new BossHealth(Rig.Runtime, Body, Rig.Break, Rig.Machine, Rig.Id, null);
                Rig.Machine.Begin(0);
            }

            public void Step(float distance)
            {
                Body.Tick = Tick;
                SelectionSnapshot s = Rig.Snapshot(Tick, distance, 0f, PlayerCommittedState.Idle, Health.Health);
                Rig.Machine.Tick(in s);
                Tick++;
            }
        }

        [Test]
        public void PhaseThreshold_FloorsHealth_NoOverflow()
        {
            Harness h = new Harness();
            h.Step(2f);
            Assert.AreEqual(1180f, h.Health.Health);
            Assert.AreEqual(649f, h.Health.Floor, "Morrowfang phase 2 entry = 55% of 1180");
            HitContext big = BossTestData.Hit(h.Tick, h.Rig.Id);
            DamageResult r = h.Health.ApplyHealthDamage(520f, in big);
            Assert.AreEqual(520f, r.HealthApplied);
            Assert.AreEqual(660f, h.Health.Health);
            r = h.Health.ApplyHealthDamage(78f, in big);
            Assert.AreEqual(11f, r.HealthApplied, "only the room to the floor lands");
            Assert.AreEqual(67f, r.OverflowDiscarded, "overflow is reported, never applied");
            Assert.AreEqual(DamageReason.Ok, r.Reason);
            Assert.AreEqual(649f, h.Health.Health);
            Assert.IsTrue(h.Health.ThresholdLocked);
            Assert.IsTrue(h.Rig.Machine.PendingTransition);
            r = h.Health.ApplyHealthDamage(100f, in big);
            Assert.AreEqual(DamageReason.ThresholdLocked, r.Reason);
            Assert.AreEqual(0f, r.HealthApplied);
            Assert.IsTrue(h.Health.BreakLocked, "Break intake frozen while the floor is locked (SHARED_CONTRACTS §5.2)");
            Assert.AreEqual(0f, h.Health.ApplyBreak(50f, in big));
        }

        [Test]
        public void PhaseThreshold_DeathOnlyAtFloorZero_TransitionExactlyOnce()
        {
            Harness h = new Harness();
            // let a branch start so the transition has to wait for the step to finish (A4 §2.4 tail rule)
            while (!h.Rig.Machine.CurrentBranch.IsValid && h.Tick < 600) h.Step(2f);
            Assert.IsTrue(h.Rig.Machine.CurrentBranch.IsValid);
            BranchInstance live = h.Rig.Machine.CurrentBranch;
            HitContext hit = BossTestData.Hit(h.Tick, h.Rig.Id);
            h.Health.ApplyHealthDamage(2000f, in hit);
            Assert.AreEqual(649f, h.Health.Health);
            h.Health.MarkDead(in hit);
            Assert.IsFalse(h.Health.IsDead, "no death while a phase floor remains");
            Assert.AreEqual(live, h.Rig.Machine.CurrentBranch, "the current attack completes before the transition");

            int transitions = 0, phaseEntriesBefore = h.Rig.Listener.PhaseEntries;
            long guard = h.Tick + 3000;
            while (h.Rig.Machine.State != BossState.Acquire || h.Rig.Machine.PhaseIndex == 0)
            {
                BossState before = h.Rig.Machine.State;
                h.Step(2f);
                if (before != BossState.PhaseTransition && h.Rig.Machine.State == BossState.PhaseTransition) transitions++;
                Assert.Less(h.Tick, guard, "transition never completed");
            }
            Assert.AreEqual(1, transitions, "exactly one PhaseTransition entry");
            Assert.AreEqual(phaseEntriesBefore + 1, h.Rig.Listener.PhaseEntries);
            Assert.AreEqual(1, h.Rig.Machine.PhaseIndex);
            // encounter mirrors OnPhaseEntered → BossHealth.EnterPhase
            h.Health.EnterPhase(1, false);
            Assert.AreEqual(0f, h.Health.Floor, "last phase has no floor");
            Assert.IsFalse(h.Health.ThresholdLocked);
            Assert.AreEqual(649f, h.Health.Health, "health carried into phase 2 unchanged");

            hit = BossTestData.Hit(h.Tick, h.Rig.Id);
            DamageResult r = h.Health.ApplyHealthDamage(700f, in hit);
            Assert.AreEqual(649f, r.HealthApplied);
            Assert.AreEqual(51f, r.OverflowDiscarded, 1e-4f);
            Assert.AreEqual(0f, h.Health.Health);
            h.Health.MarkDead(in hit);
            Assert.IsTrue(h.Health.IsDead);
            Assert.AreEqual(BossState.Death, h.Rig.Machine.State);
            h.Health.MarkDead(in hit);
            Assert.AreEqual(BossState.Death, h.Rig.Machine.State, "second MarkDead is a no-op: one authoritative death");
            r = h.Health.ApplyHealthDamage(10f, in hit);
            Assert.AreEqual(DamageReason.Dead, r.Reason);
        }

        [Test]
        public void Invulnerable_OutsideDamageAcceptingStates()
        {
            BossTestData.Rig rig = new BossTestData.Rig(2u, introSeconds: 3);
            BossTestData.FakeBody body = new BossTestData.FakeBody();
            BossHealth health = new BossHealth(rig.Runtime, body, rig.Break, rig.Machine, rig.Id, null);
            HitContext hit = BossTestData.Hit(0, rig.Id);
            Assert.AreEqual(BossState.Dormant, rig.Machine.State);
            Assert.AreEqual(DamageReason.Invulnerable, health.ApplyHealthDamage(50f, in hit).Reason);
            rig.Machine.Begin(0);
            Assert.AreEqual(BossState.Intro, rig.Machine.State);
            Assert.AreEqual(DamageReason.Invulnerable, health.ApplyHealthDamage(50f, in hit).Reason, "Intro: no damage, no Toll (§12.8)");
            Assert.IsTrue(health.IsInvulnerable(0));
            rig.Machine.SkipIntro(1);
            Assert.AreEqual(BossState.Acquire, rig.Machine.State);
            Assert.AreEqual(50f, health.ApplyHealthDamage(50f, in hit).HealthApplied);
        }

        [Test]
        public void Break_CrossesOnce_RiposteThenLockout_ThroughBossHealth()
        {
            Harness h = new Harness();
            h.Rig.Machine.SuppressAutonomy(true);   // idle in Acquire (Practice mode): no branch is live when the Break lands
            h.Step(2f);
            Assert.AreEqual(BossState.Acquire, h.Rig.Machine.State);
            HitContext hit = BossTestData.Hit(h.Tick, h.Rig.Id);
            Assert.AreEqual(200f, h.Health.ApplyBreak(200f, in hit));
            Assert.AreEqual(55f, h.Health.ApplyBreak(100f, in hit), "clamped to the threshold");
            Assert.AreEqual(BossState.Stagger, h.Rig.Machine.State, "Break → Stagger(Break)");
            Assert.AreEqual(BranchCancelReason.None, h.Rig.Machine.LastCancel, "no branch was live to cancel");
            Assert.IsTrue(h.Health.BreakLocked);
            Assert.AreEqual(1, h.Rig.Machine.BreakCountThisPhase);
            long staggerStart = h.Rig.Machine.StateEnteredTick;
            long guard = h.Tick + 1000;
            while (h.Rig.Machine.State == BossState.Stagger && h.Tick < guard) h.Step(2f);
            Assert.AreEqual(BossState.RiposteWindow, h.Rig.Machine.State);
            Assert.AreEqual(h.Rig.Runtime.Break.BreakStaggerTicks, h.Rig.Machine.StateEnteredTick - staggerStart);
            Assert.AreEqual(1.15f, h.Health.ZoneMultiplier(HurtZone.Head).Health, 1e-5f, "head 1.15× during the first 1.4 s of the window");
            Assert.AreEqual(1f, h.Health.ZoneMultiplier(HurtZone.Body).Health);
            long riposteStart = h.Rig.Machine.StateEnteredTick;
            while (h.Rig.Machine.State == BossState.RiposteWindow && h.Tick < guard) h.Step(2f);
            Assert.AreEqual(BossState.Recover, h.Rig.Machine.State);
            Assert.AreEqual(h.Rig.Runtime.Break.RiposteTicks, h.Rig.Machine.StateEnteredTick - riposteStart, "2.4 s punish window");
            Assert.AreEqual(0f, h.Health.BreakMeter);
            long recoverStart = h.Rig.Machine.StateEnteredTick;
            while (h.Rig.Machine.State == BossState.Recover && h.Tick < guard) h.Step(2f);
            Assert.AreEqual(BossState.Acquire, h.Rig.Machine.State);
            Assert.AreEqual(h.Rig.Runtime.Break.GetUpTicks, h.Rig.Machine.StateEnteredTick - recoverStart);
            Assert.IsFalse(h.Health.BreakLocked, "intake open again after the full recovery");
        }
    }
}
