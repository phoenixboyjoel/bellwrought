// QA_MATRIX E05 (StaminaTests) + A3 EM_Stamina_*: cost committed at acceptance and clamped at 0 (Souls rule), exhaustion
// delay 1.05 s, regen 40/s (10/s guarding, unchanged), dodge refused at 0 with ActionRefused(NoStamina) and no state change.
//
// Wave G (lane G3, G-3) moved two of these: the rate 30 -> 40/s and the regen delay 0.62 s -> 0.25 s (37 -> 15 ticks).
// Wave H (H1) reversed the delay to 0.6333 s (38 t, one past the 37-tick roll period) and cut the roll's cost 22 -> 10.
// Wave J (J1) moved the roll's period to DS3's own 42 ticks, so the delay followed it by the same rule: 0.7167 s
// (43 t). The property being preserved is "a chained roll refunds exactly nothing", and it is the PERIOD the delay has
// to clear, not a number of its own - leaving 38 against a 42-tick period would have refunded 2.7 stamina a roll.
// The delay was bit-identical to dodgeDurationSeconds and is armed at acceptance, so it expired on the exact tick the
// next roll became legal and a chained roll regenerated on zero ticks. BALANCE §2a; measured by
// PlayerRollAnswersTheFightTests.TheBarSurvivesTwoRollsAndTwoHitsPerBossCycle.
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class StaminaTests
    {
        [Test]
        public void SpendAndRegen_UsesSpecRates()
        {
            EM_Stamina_CommitAtAcceptanceAndClamp();
            EM_Stamina_DodgeRefusedAtZero();
            EM_Stamina_HeavyExhaustsAndChargeIsRefused();
        }

        [Test]
        public void EM_Stamina_HeavyExhaustsAndChargeIsRefused()
        {
            // Critic cycle 1 defect 10: "heavy accepted at 8 stamina and charged at 2.5 with no refusal/exhaustion
            // presentation". The spec's reading, and the one implemented: spec §12.4 "stamina is committed at action
            // acceptance" + A3 §1.2 Souls rule — an action is ACCEPTED while stamina > 0 and the cost is clamped at 0, so
            // a heavy at 8 stamina is legal and its consequence is the §12.2 exhaustion state (1.05 s, no regen), which
            // presentation must show. An action at exactly 0 stamina is REFUSED with ActionRefused(NoStamina). The charge
            // branch is a second acceptance and is refused the same way, and the committed heavy continues neutral.
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 8f, 0f, 3, 0);   // vigil.heavy costs 27
                h.Bus.Flush(); h.Events.Clear();
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);      // released before the branch tick: no charge
                h.Step(1);
                Assert.AreEqual(PlayerState.HeavyWindup, h.State.State, "accepted while stamina > 0 (Souls rule)");
                Assert.AreEqual(0f, h.Resources.Stamina, 1e-4f, "the cost is committed and clamped at 0");
                Assert.IsTrue(h.Resources.IsExhausted, "reaching 0 raises the exhaustion state, which is the feedback the player gets");
                Assert.AreEqual(1, h.Events.Accepted.Count);
                Assert.AreEqual(27f, h.Events.Accepted[0].StaminaCommitted, 1e-4f);
                Assert.IsTrue(h.Events.Stamina[0].Exhausted, "StaminaChanged carries the exhaustion flag for the HUD/audio cue");
                Assert.AreEqual(0, h.Events.Refused.Count, "an accepted action is not also a refusal");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 0f, 0f, 3, 0);
                h.Bus.Flush(); h.Events.Clear();
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Step(2);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State, "no heavy at 0 stamina");
                Assert.AreEqual(1, h.Events.Refused.Count);
                Assert.AreEqual(PlayerAction.Heavy, h.Events.Refused[0].Action);
                Assert.AreEqual(RefusalReason.NoStamina, h.Events.Refused[0].Reason);
                Assert.AreEqual(0, h.Events.Accepted.Count);
            }
            using (CombatHarness h = new CombatHarness())
            {
                // Charge branch at vigil.heavy branchAt 0.40 s = local tick 24, heavy still held, stamina already 0.
                h.Resources.SetPools(100f, 27f, 0f, 3, 0);
                h.Bus.Flush(); h.Events.Clear();
                h.Input.Press(PlayerAction.Heavy, 1);        // held (no Release scheduled)
                h.Step(1);
                Assert.AreEqual(PlayerState.HeavyWindup, h.State.State);
                Assert.AreEqual(0f, h.Resources.Stamina, 1e-4f);
                h.Step(24);                                   // tick 25 = attack local 24 = branchAt
                Assert.AreEqual(PlayerState.HeavyActive, h.State.State, "the charge is refused; the committed heavy continues neutral");
                Assert.IsFalse(h.Events.EnteredState(PlayerState.ChargeHold), "no charge hold on an exhausted heavy");
                Assert.AreEqual(1, h.Events.Refused.Count);
                Assert.AreEqual(PlayerAction.Heavy, h.Events.Refused[0].Action);
                Assert.AreEqual(RefusalReason.NoStamina, h.Events.Refused[0].Reason);
            }
        }

        [Test]
        public void EM_Stamina_CommitAtAcceptanceAndClamp()
        {
            using (CombatHarness h = new CombatHarness())
            {
                // Wave H (H-1) cut the dodge to 10 stamina. The seed moves 10 -> 4 WITH it: this case exists to prove a
                // cost larger than the pool is committed in full and the pool clamps at zero, so seeding exactly the
                // cost would leave nothing to clamp and the test would pass while measuring nothing. The seed is
                // therefore kept below the cost, as it was before.
                h.Resources.SetPools(100f, 4f, 0f, 3, 0);
                h.Bus.Flush(); h.Events.Clear(); // the seed publishes a StaminaSource.Reset event (fix wave 2); this test reads the spend one
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "dodge accepted with 4 stamina (accepted while > 0)");
                Assert.AreEqual(0f, h.Resources.Stamina, "cost 10 committed at acceptance, clamped at 0");
                Assert.IsTrue(h.Resources.IsExhausted);
                Assert.AreEqual(1, h.Events.Accepted.Count);
                Assert.AreEqual(PlayerAction.Dodge, h.Events.Accepted[0].Action);
                Assert.AreEqual(10f, h.Events.Accepted[0].StaminaCommitted);
                StaminaChanged spend = h.Events.Stamina[0];
                Assert.IsTrue(spend.Exhausted);
                Assert.AreEqual(4f, spend.Previous);
                Assert.AreEqual(0f, spend.Current);
                Assert.AreEqual(StaminaSource.Action, spend.Source);
                // exhaustion delay 1.05 s = 63 ticks from the tick that reached 0 (tick 1): nothing through tick 63, 0.5/tick from tick 64
                h.Step(62);
                Assert.AreEqual(63, h.Tick);
                Assert.AreEqual(0f, h.Resources.Stamina, "no regen inside the exhaustion delay");
                h.Step(1);
                Assert.AreEqual(2f / 3f, h.Resources.Stamina, 1e-4f, "40/s = 0.667 per tick");
                h.Step(59);
                Assert.AreEqual(40f, h.Resources.Stamina, 1e-3f, "60 regen ticks = 40 stamina");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 50f, 0f, 3, 0);
                h.Input.Press(PlayerAction.Guard, 1); // held
                h.Step(60);
                Assert.IsTrue(h.State.IsGuardingState);
                Assert.AreEqual(60f, h.Resources.Stamina, 1e-3f, "10/s while guarding");
            }
            using (CombatHarness h = new CombatHarness())
            {
                // Wave J (J1): regen delay 0.7167 s = 43 ticks after a spend that did not exhaust. Wave G had cut this
                // to 15 to fix a real bug — 0.62 s was bit-identical to the dodge clip, so the delay expired on the
                // exact tick the next roll became legal and a chained roll regenerated on zero ticks — but it cut it
                // the wrong way. The rule since H1 is ONE TICK PAST the roll's own period: the same relationship DS3
                // has (its delay is one roll period), stated deliberately rather than landing on it by coincidence,
                // and off the clip length so the bit-collision cannot come back. J1 moved the period 37 -> 42, so the
                // delay moved 38 -> 43 with it; leaving it at 38 would have refunded 4 ticks (2.7 stamina) on every
                // chained roll, which is exactly the refund this rule exists to keep at zero. The roll therefore ends
                // on tick 43 and regen begins on 44.
                h.Resources.SetPools(100f, 60f, 0f, 3, 0);
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(43);
                Assert.AreEqual(50f, h.Resources.Stamina, 1e-4f, "60 - 10, no regen through tick 43");
                h.Step(1);
                Assert.AreEqual(50f + 2f / 3f, h.Resources.Stamina, 1e-4f, "regen resumes at tick 44, one tick after the roll's own period");
            }
        }

        [Test]
        public void EM_Stamina_DodgeRefusedAtZero()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 0f, 0f, 3, 0);
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                Assert.AreEqual(1, h.Events.Refused.Count);
                Assert.AreEqual(PlayerAction.Dodge, h.Events.Refused[0].Action);
                Assert.AreEqual(RefusalReason.NoStamina, h.Events.Refused[0].Reason);
                Assert.AreEqual(0, h.Events.States.Count, "no state change on refusal");
                Assert.AreEqual(0, h.Events.Accepted.Count);
            }
        }
    }
}
