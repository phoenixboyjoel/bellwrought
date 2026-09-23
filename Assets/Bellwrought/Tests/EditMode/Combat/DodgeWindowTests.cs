// QA_MATRIX E09 (DodgeWindowTests) + A3 EM_Dodge_*: i-frames are ticks [0, 26) of the dodge (0.00–0.4333 s); dodge
// attack not before tick 26; no press made inside a commitment is discarded.
//
// Wave J (lane J1): the roll's PERIOD is DS3's own 42 ticks (0.70 s, was 37). Joel played Wave H and said "The rolls
// dont feel great still. I want to really ROLL" — which is about the body, so the clip was rewritten as an actual
// revolution and given the room to do it in. Holding Wave H's 16-tick naked tail against the new period gives 26
// i-frames, DS3's own count. Vulnerable-and-committed time is 16 ticks before and after, so the longer roll carries no
// extra risk; what it costs is five more ticks before the next action and a chained-roll speed of 0.793x a run
// (was 0.900x). Docs/WaveJ/J1_ROLL.md.
//
// Wave G (lane G3, G-3) widened the window from [10, 23) to [6, 24) - 13 ticks to 18, 35.1% of the clip to 48.6% -
// because foreclaw_rake's active window is 15 ticks and no roll start could cover it, and because the old window
// disagreed with the clip's own silhouette at both ends (the authored crouch key is tick 6, the landing key is 26).
//
// Wave F (lane F4, F-4) moved the late cancel from tick 29 to tick 37 - the dodge clip's own end - so the authored
// 29 -> 37 settle is a recovery you cannot act out of rather than eight ticks the state machine discarded, and cut the
// travel from 3.35 m to 2.58 m so a chained roll no longer outruns a run. Both are asserted below.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class DodgeWindowTests
    {
        [Test]
        public void InvulnerabilityBoundaries()
        {
            EM_Dodge_Boundaries();
            EM_Dodge_BufferWindow();
        }

        [Test]
        public void EM_Dodge_Boundaries()
        {
            // Wave H (H-1): the window starts on tick 0. There is deliberately NO "before the i-frames" case any
            // more — that case existing at all was the defect. DS3's roll is invulnerable on the tick it begins, and
            // the six ticks we used to spend committed-but-vulnerable were the whole of "the rolls dont dodge
            // anything". Wave J (J1) moved the PERIOD to DS3's own 42 ticks so the clip has room to be an actual
            // revolution, and the same tail rule then gives DS3's own count: the window is [0, 26).
            Assert.AreEqual("iframe", ContactAtDodgeLocal(0), "tick 0: invulnerable on the tick the roll begins — this is the point");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(25), "tick 25: last i-frame tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(26), "tick 26: i-frames over, and the 16-tick naked tail begins");
            Assert.AreEqual("hit", ContactAtDodgeLocal(41), "tick 41: still committed, still exposed — the tail is what punishes a panic roll");

            // the recovery is a commitment: nothing is cancelable at tick 41, everything is at 42 (the clip's end)
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Guard, 5 + 38);           // 6-tick guard buffer: alive through local 43
                h.Step(5 + 28);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 28: was the old cancel tick, now still committed");
                h.Step(13);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 41 of the dodge: still committed");
                h.Step(1);
                Assert.AreEqual(PlayerState.GuardEnter, h.State.State, "tick 42 of the dodge: the clip is over, cancel accepted");
            }
            // and a roll cannot be chained into another roll before tick 42
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Dodge, 5 + 35, -1, new Vector3(1f, 0f, 0f));   // 10-tick dodge buffer
                h.Step(5 + 41);
                Assert.AreEqual(1, h.Events.CountState(PlayerState.Dodge), "tick 41: the second roll has not started");
                h.Step(1);
                Assert.AreEqual(2, h.Events.CountState(PlayerState.Dodge), "tick 42: the buffered roll fires at the clip's end");
            }
            // dodge attack not before tick 26 (it follows the i-frame end; spec §13.2 "no overlap"). The window moved
            // twice now, and this rule has followed it both times rather than being renumbered independently.
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Light, 5 + 23);
                h.Step(5 + 25);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "tick 25 of the dodge: light still buffered");
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Light));
                h.Step(1);
                Assert.AreEqual(PlayerState.DodgeAttack, h.State.State, "tick 26 of the dodge: Wake Cut");
                Assert.AreEqual(1, h.Events.CountState(PlayerState.DodgeAttack));
            }
            // an uninterrupted dodge lasts 42 ticks and travels 2.58 m (Vigil ×1.00) along the move direction. The
            // travel window did NOT move with the period: J1 lengthened the clip, not the escape, so the last 13
            // ticks are a stationary rise. 98.7% of the 2.58 m is now inside the i-frames (it was 87.3%).
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Step(5 + 41);
                Assert.AreEqual(PlayerState.Dodge, h.State.State);
                h.Step(1);
                Assert.AreEqual(PlayerState.Locomotion, h.State.State, "dodge ends at 0.70 s = 42 ticks");
                Assert.AreEqual(2.58f, h.Motor.Position.x, 1e-3f, "authored travel 2.58 m reached by 0.49 s (from a standstill: no momentum carried)");
                Assert.AreEqual(0f, h.Motor.Position.z, 1e-4f);
            }
        }

        /// <summary>Dodge accepted at tick 5 (along +X); an unguardable boss contact at dodge-local <paramref name="local"/>.</summary>
        private static string ContactAtDodgeLocal(int local)
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.dodge", 24f, 20f, DeflectableBy.None, InterruptClass.Light, 6f / 60f, 8f / 60f, 0.6f, TestAttacks.Wide, false);
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                boss.BeginAttack(bite, 5 + local - 6);
                h.Step(5 + local + 3);
                Assert.AreEqual(1, h.Events.Contacts.Count + h.Events.Rejected.Count + h.Events.Dodged.Count, "exactly one contact/rejection at local " + local);
                if (h.Events.Dodged.Count == 1 && h.Events.Dodged[0].IFrame && h.Events.Landed.Count == 0) return "iframe";
                if (h.Events.Landed.Count == 1 && h.Events.Dodged.Count == 0) return "hit";
                return "ambiguous: landed " + h.Events.Landed.Count + " dodged " + h.Events.Dodged.Count + " rejected " + h.Events.Rejected.Count;
            }
        }

        /// <summary>
        /// Wave H (H-1), and this assertion is INVERTED rather than renumbered, deliberately.
        ///
        /// It used to assert that a dodge pressed ten ticks before the cancel window was DROPPED, and it passed for as
        /// long as it existed. That behaviour was the defect: `InputBuffer.SetHold` was only ever called for Light and
        /// Heavy, so a Dodge, Guard or Art press expired on the ordinary ~10-tick buffer and vanished — across 62% of a
        /// Maul heavy, with no cue that the game had eaten the input. A test asserting a defect is worse than no test,
        /// because it makes the defect look load-bearing.
        ///
        /// The rule now: a press made anywhere inside a commitment arrives on the tick its rung of the cancel ladder
        /// opens. This is a change to COMMITMENT, not to latency — the roll still cannot come out one tick earlier than
        /// the ladder allows. Note DS3 also discards presses that are too early (it has no global buffer, only
        /// per-animation accept windows); what it does not do is make the window unreachable from the first half of the
        /// attack you are standing in.
        /// </summary>
        [Test]
        public void EM_Dodge_BufferWindow()
        {
            // Light1's roll rung is now local 26. Press at every tick from the attack's first to its rung and the roll
            // must come out every time — there is no tick inside the commitment at which the input is thrown away.
            // From tick 2: at tick 1 the light itself is still being pressed, and a dodge on that same tick outranks it
            // in TryBest, so the player rolls instead of attacking and there is no commitment to be held to. That is
            // the priority table working, not a buffer failure, and InputBufferTests owns it.
            for (long press = 2; press <= 27; press++)
            {
                Assert.IsTrue(DodgeAcceptedWhenPressedAt(press),
                    "a dodge pressed at tick " + press + " inside Light1 was discarded; no press inside a commitment may be dropped (spec §10.5)");
            }

            // The other half of the rule — that a press made against a commitment the player has already LEFT ages out
            // normally, so a dodge pressed in light1 cannot surface two attacks later — cannot be posed here, because
            // an idle player who presses dodge simply rolls. It needs a chained-light fixture and lives in
            // Tests/EditMode/Player/PlayerCommitmentTests.cs (H-1). Without that floor this fix would be an unbounded
            // queue of stored intentions, so if that file is ever deleted, this assertion is only half a rule.
        }

        /// <summary>Light1 starts at tick 1 (its dodge cancel rung opens at local 26); the dodge is pressed at <paramref name="press"/>.</summary>
        private static bool DodgeAcceptedWhenPressedAt(long press)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);
                h.Input.Press(PlayerAction.Dodge, press);
                h.Step(40);
                Assert.AreEqual(1, h.Events.CountState(PlayerState.Light1));
                return h.Events.EnteredState(PlayerState.Dodge);
            }
        }
    }
}
