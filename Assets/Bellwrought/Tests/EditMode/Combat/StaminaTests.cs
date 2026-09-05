// QA_MATRIX E05 (StaminaTests) + A3 EM_Stamina_*: cost committed at acceptance and clamped at 0 (Souls rule), exhaustion
// delay 1.05 s, regen 30/s (10/s guarding), dodge refused at 0 with ActionRefused(NoStamina) and no state change.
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
        }

        [Test]
        public void EM_Stamina_CommitAtAcceptanceAndClamp()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 10f, 0f, 3, 0);
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "dodge accepted with 10 stamina (accepted while > 0)");
                Assert.AreEqual(0f, h.Resources.Stamina, "cost 22 committed at acceptance, clamped at 0");
                Assert.IsTrue(h.Resources.IsExhausted);
                Assert.AreEqual(1, h.Events.Accepted.Count);
                Assert.AreEqual(PlayerAction.Dodge, h.Events.Accepted[0].Action);
                Assert.AreEqual(22f, h.Events.Accepted[0].StaminaCommitted);
                StaminaChanged spend = h.Events.Stamina[0];
                Assert.IsTrue(spend.Exhausted);
                Assert.AreEqual(10f, spend.Previous);
                Assert.AreEqual(0f, spend.Current);
                Assert.AreEqual(StaminaSource.Action, spend.Source);
                // exhaustion delay 1.05 s = 63 ticks from the tick that reached 0 (tick 1): nothing through tick 63, 0.5/tick from tick 64
                h.Step(62);
                Assert.AreEqual(63, h.Tick);
                Assert.AreEqual(0f, h.Resources.Stamina, "no regen inside the exhaustion delay");
                h.Step(1);
                Assert.AreEqual(0.5f, h.Resources.Stamina, 1e-4f, "30/s = 0.5 per tick");
                h.Step(59);
                Assert.AreEqual(30f, h.Resources.Stamina, 1e-3f, "60 regen ticks = 30 stamina");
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
                // regen delay 0.62 s = 37 ticks after a spend that did not exhaust
                h.Resources.SetPools(100f, 60f, 0f, 3, 0);
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(37);
                Assert.AreEqual(38f, h.Resources.Stamina, 1e-4f, "60 - 22, no regen through tick 37");
                h.Step(1);
                Assert.AreEqual(38.5f, h.Resources.Stamina, 1e-4f, "regen resumes at tick 38");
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
