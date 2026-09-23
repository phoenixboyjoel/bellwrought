// QA_MATRIX E30 (InputBufferTests) + A3 EM_Buffer_*: priority Dodge > Guard > Art > Utility > Heavy > Light > Phial; buffers
// are measured in ticks so a hit-stop (no ticks for real seconds) never expires them; entries are dropped at Hurt /
// ControlLock entry and at ControlReturn, and a press during Hurt inside its buffer is honoured at exit.
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class InputBufferTests
    {
        [Test]
        public void PriorityHitStopAndClearing()
        {
            EM_Buffer_Priority();
            EM_Buffer_SurvivesHitStop();
            EM_Buffer_ClearedOnHurtAndLock();
            EM_Buffer_ChainPressHeldUntilComboWindow();
        }

        [Test]
        public void EM_Buffer_ChainPressHeldUntilComboWindow()
        {
            // Critic cycle 1 defect 10: "Light press at t257-260 never becomes Light3 (maul comboStart opens at 271, the
            // 12-tick buffer expired at 269)". Rule implemented (A3 §2.4–2.6, BALANCE §2): while an attack owns the state,
            // the chain actions it can honour later (Light/Heavy in Light1/Light2, Light in Dodge) age from the tick that
            // window OPENS, not from the press — so a press made anywhere inside the attack survives to the window. The
            // hold is rewritten at every state entry, so it never outlives the attack that set it.
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                // maul.light1: comboStart 0.47 s = 28 ticks; Light buffer 12 ticks. A press at tick 5 would expire at 17.
                h.Input.Press(PlayerAction.Light, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Light1, h.State.State);
                Assert.AreEqual(29, h.Player.Buffer.HoldUntil(PlayerAction.Light), "Light is held until the combo window opens (tick 1 + 28)");
                h.Input.Press(PlayerAction.Light, 5);
                h.Step(4);                              // tick 5: the chain press is ingested
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light));
                h.Step(12);                             // tick 17: without the hold this entry is gone
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light), "the chain press survives past its raw 12-tick buffer");
                h.Step(11);                             // tick 28: still one tick before the window
                Assert.AreEqual(PlayerState.Light1, h.State.State);
                h.Step(1);                              // tick 29 = attack local 28 = comboStart
                Assert.AreEqual(PlayerState.Light2, h.State.State, "the early press is honoured the tick the combo window opens");
            }
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                // The hold does not resurrect a press once the attack that set it is over: no combo, no hold.
                h.Input.Press(PlayerAction.Light, 1);
                h.Step(1);
                h.Input.Press(PlayerAction.Light, 5);
                h.Step(4);
                h.State.EnterControlLock(ControlLockReason.ArenaIntro);   // leaves Light1: holds are rewritten for the new state
                Assert.AreEqual(-1, h.Player.Buffer.HoldUntil(PlayerAction.Light), "the hold dies with the state that set it");
            }
        }

        [Test]
        public void EM_Buffer_Priority()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);
                h.Input.Press(PlayerAction.Dodge, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "dodge outranks light");
                Assert.AreEqual(PlayerAction.Dodge, h.Events.Accepted[0].Action);
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Phial, 1);
                h.Input.Press(PlayerAction.Light, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.Light1, h.State.State, "light outranks phial");
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Phial), "the phial press stays buffered");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(100f, 100f, 100f, 3, 0);
                h.Input.Press(PlayerAction.Utility, 1);
                h.Input.Press(PlayerAction.WeaponArt, 1);
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Step(1);
                Assert.AreEqual(PlayerState.ArtVigilStance, h.State.State, "art outranks utility and heavy");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Input.Press(PlayerAction.Light, 1);
                h.Step(1);
                Assert.AreEqual(PlayerState.HeavyWindup, h.State.State, "heavy outranks light");
            }
            // inside a recovery cancel window (Dodge|Guard|Art from 0.40 s of Light1) the same order applies
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);
                h.Input.Press(PlayerAction.Guard, 20);
                h.Input.Press(PlayerAction.Dodge, 20);
                h.Step(26);
                Assert.AreEqual(PlayerState.Light1, h.State.State);
                h.Step(1);
                // Wave H (H-1): the rung moved 24 -> 26 because Light1's cancels became a LADDER (offence, then roll,
                // then guard, then move) instead of one window granting Dodge|Guard|Art at the same tick. The priority
                // table is unchanged and is what this case is actually testing: with both buffered, dodge still wins.
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "the roll rung opened at local 26: dodge first");
            }
            // TryBest is the single priority table
            using (CombatHarness h = new CombatHarness())
            {
                CancelMask all = CancelMask.All;
                PlayerAction a; Bellwrought.Player.InputBuffer.Entry e;
                Assert.IsFalse(h.Player.Buffer.TryBest(all, out a, out e), "empty buffer");
                Assert.AreEqual(CancelMask.Dodge, Bellwrought.Player.InputBuffer.MaskOf(PlayerAction.Dodge));
                Assert.AreEqual(CancelMask.None, Bellwrought.Player.InputBuffer.MaskOf(PlayerAction.HardLock), "lock is immediate, never buffered");
            }
        }

        [Test]
        public void EM_Buffer_SurvivesHitStop()
        {
            // the real clock burns hit-stop in real seconds: six 60 Hz frames inside a 0.10 s hit-stop yield no combat time, so no tick
            CombatClock clock = new CombatClock(1u);
            clock.RequestHitStop(0.10f, 1);
            Assert.IsTrue(clock.IsHitStopped);
            Assert.AreEqual(0f, clock.Rate);
            double combat = 0.0;
            for (int f = 0; f < 6; f++) combat += clock.ConsumeRealDelta(1.0 / 60.0);
            Assert.AreEqual(0.0, combat, 1e-9, "no combat seconds inside the hit-stop");
            Assert.AreEqual(0, clock.Tick);
            Assert.IsTrue(clock.IsHitStopped);
            combat = clock.ConsumeRealDelta(1.0 / 60.0);
            Assert.AreEqual(1.0 / 60.0, combat, 1e-6, "the 7th frame is combat time again (float→double residue of the 0.10 s request aside)");
            Assert.IsFalse(clock.IsHitStopped);
            // The buffer counts ticks only: a dodge held for its rung is accepted whatever happened in real time.
            // This is the assertion that proves hit-stop does not eat an input — six frames of wall time pass inside
            // the freeze and the press survives because no TICK elapsed. Wave H moved the rung 24 -> 26 (the cancel
            // ladder), so the step is 11 rather than 9; the property being tested is unchanged.
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);
                h.Input.Press(PlayerAction.Dodge, 16);
                h.Step(16);
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Dodge));
                h.Clock.RequestHitStop(0.10f, 1);
                Assert.IsTrue(h.Clock.IsHitStopped);
                h.Clock.BurnHitStop(0.10f); // six frames of wall time pass; the harness produced no tick meanwhile
                Assert.AreEqual(16, h.Tick);
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Dodge), "still buffered: no tick elapsed");
                h.Step(11);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "accepted at the roll rung (press + 11 ticks)");
            }
        }

        [Test]
        public void EM_Buffer_ClearedOnHurtAndLock()
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition slam = h.MakeBossAttack("test.slam", 10f, 0f, DeflectableBy.None, InterruptClass.Light, 6f / 60f, 8f / 60f, 0.5f, TestAttacks.Cover, false);
                h.Input.Press(PlayerAction.Light, 1);   // Light1 running (uncancelable early)
                h.Input.Press(PlayerAction.Heavy, 8);   // buffered for 12 ticks; the combo window would take it at local 20
                h.Input.Release(PlayerAction.Heavy, 9);
                boss.BeginAttack(slam, 4);              // unguardable contact at tick 10 → HurtLight immediately
                h.Step(9);
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Heavy));
                h.Step(1);
                Assert.AreEqual(PlayerState.HurtLight, h.State.State);
                Assert.AreEqual(0, h.Player.Buffer.Count, "entries dropped at Hurt entry");
                Assert.AreEqual(10, h.State.EnteredTick);
                // a press during Hurt inside its buffer is honoured at exit (HurtLight 0.28 s = 17 ticks → Locomotion at tick 27)
                h.Input.Press(PlayerAction.Light, 20);
                h.Step(17);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                Assert.IsFalse(h.Events.EnteredState(PlayerState.HeavyWindup), "the cleared heavy never fired");
                h.Step(1);
                Assert.AreEqual(PlayerState.Light1, h.State.State, "press at tick 20 accepted at tick 28 (8 < 12 ticks old)");
            }
            using (CombatHarness h = new CombatHarness())
            {
                h.Step(5);
                h.State.EnterControlLock(ControlLockReason.ArenaIntro);
                Assert.AreEqual(PlayerState.ControlLocked, h.State.State);
                Assert.IsTrue(h.State.IsControlLocked);
                h.Input.Press(PlayerAction.Light, 8);
                h.Step(3);
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light), "ingested during the lock");
                Assert.AreEqual(PlayerState.ControlLocked, h.State.State, "nothing accepted while locked");
                h.State.ExitControlLock();
                Assert.IsFalse(h.Player.Buffer.Has(PlayerAction.Light), "dropped at ControlReturn");
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State);
                Assert.AreEqual(0, h.Events.Accepted.Count);
            }
            using (CombatHarness h = new CombatHarness())
            {
                // a guard held across the lock resumes with no perfect window
                h.Input.Press(PlayerAction.Guard, 1);
                h.Step(3);
                h.State.EnterControlLock(ControlLockReason.PhaseTransition);
                h.Step(3);
                h.State.ExitControlLock();
                Assert.AreEqual(PlayerState.GuardEnter, h.State.State, "held guard resumes at ControlReturn");
                Assert.AreEqual(-1, h.State.GuardPressTick, "no perfect window for a resumed guard");
            }
        }
    }
}
