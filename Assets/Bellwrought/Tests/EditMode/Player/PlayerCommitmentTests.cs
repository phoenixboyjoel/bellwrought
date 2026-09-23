// Bellwrought.Tests.EditMode.Player — WAVE H / H1. THE TWO ACCEPTANCE CRITERIA THIS LANE OWNS, PINNED.
//
// SOULSLIKE_SPEC §10 asks for two things that must be able to return a negative:
//   #4  roll i-frames begin on TICK 0, pinned by a test that fails if they do not;
//   #5  a dodge pressed at ANY point during an attack comes out at the first legal tick, never discarded.
//
// Both were false on bb49f1f. The window opened on tick 6, so for the first 100 ms of every roll the player was
// committed and unprotected having pressed the defensive button (SOULSLIKE_SPEC §2.1). And InputBuffer.SetHold had
// three callers, all of them Light or Heavy, so a buffered Dodge aged out on the flat 10-tick buffer and was dropped
// with no event across 55 of a Maul heavy's 89 ticks (AUDIT_attack_feel F-8).
//
// These tests measure BEHAVIOUR through the harness wherever behaviour is the claim, and read the shipping
// attacks.json wherever the claim is about data. Neither is asserted from a constant typed into this file: the
// i-frame boundaries are read off the catalog and then CHECKED against a real boss contact, and the cancel rungs are
// read off each attack's own cancel windows, so the day a number moves the test either still holds or names the row.
using System.Collections.Generic;
using System.Text;
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("H1")]
    [Category("Player")]
    public sealed class PlayerCommitmentTests
    {
        private static readonly WeaponId[] Kits = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };

        // ------------------------------------------------------------------ §10.4 the i-frames begin on tick 0

        /// <summary>
        /// ACCEPTANCE §10.4. The instant the dodge begins, the player is invulnerable — before the body has visibly
        /// moved at all, which is exactly why DS3's roll reads as reliable (wikidot combat-mechanics, `Action (60 FPS)`
        /// table: Fast/Med Roll i-frames 0-26; RESEARCH_frame_data §2.2, §10.1).
        ///
        /// The data half and the behaviour half are both here on purpose. Asserting only `DodgeIFrameStartTick == 0`
        /// would pass on a catalog the runtime ignores; asserting only the contact would pass on a window that opened
        /// at 0 by accident. The behaviour half drives a real unguardable boss contact through CombatResolver at
        /// dodge-local 0 and requires a `Dodged(iframe)` and no `HitLanded`.
        /// </summary>
        [Test]
        public void TheRollIsInvulnerableOnTickZero()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            Assert.AreEqual(0, p.DodgeIFrameStartTick,
                "the roll's i-frames do not begin on tick 0. Every dodge in the game is a lie for "
                + p.DodgeIFrameStartTick + " ticks after the button (SOULSLIKE_SPEC §2.1).");

            Assert.AreEqual("iframe", ContactAtDodgeLocal(0), "tick 0: the first tick of the roll is already invulnerable");
            Assert.AreEqual("iframe", ContactAtDodgeLocal(1), "tick 1");
            int last = p.DodgeIFrameEndTick - 1;
            Assert.AreEqual("iframe", ContactAtDodgeLocal(last), "tick " + last + ": the last invulnerable tick");
            Assert.AreEqual("hit", ContactAtDodgeLocal(p.DodgeIFrameEndTick), "tick " + p.DodgeIFrameEndTick + ": the window is closed");
        }

        /// <summary>
        /// The tail is the mechanism, so it is asserted as a mechanism and not as a number. DS3 rolls on a 42-tick
        /// period with 26 invulnerable and a 16-tick (267 ms) NAKED tail, and that tail is what punishes panic-rolling:
        /// 267 ms sits inside human reaction, so a player cannot react their way out of a roll they threw away
        /// (RESEARCH_frame_data §10.2). A reaction-time window does not scale with clip length, so H1 carried DS3's
        /// tail across at its absolute value and let the i-frame count fall out of it. Wave J (J1) then moved the
        /// PERIOD to DS3's own 42 ticks - for the body, not the window - and the same rule gives 42 - 16 = 26, which
        /// is DS3's own count. Nothing here is written as a literal, so the rule is what is pinned, not the wave.
        ///
        /// What is required here is that the tail EXISTS, is vulnerable, and is uncancellable — the failure mode this
        /// guards is "widen the window until the roll is safe and leave two ticks of tail", which would make the whole
        /// exchange trivially safe (SOULSLIKE_SPEC §2, RESEARCH_frame_data §10.2).
        /// </summary>
        [Test]
        public void TheRollKeepsARealNakedTail()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            int tail = p.DodgeLateCancelTick - p.DodgeIFrameEndTick;
            TestContext.Out.WriteLine("EVIDENCE H1 roll shape: period " + p.DodgeLateCancelTick + " t, invulnerable ["
                + p.DodgeIFrameStartTick + ", " + p.DodgeIFrameEndTick + ") = " + (p.DodgeIFrameEndTick - p.DodgeIFrameStartTick)
                + " t (" + (100f * (p.DodgeIFrameEndTick - p.DodgeIFrameStartTick) / p.DodgeLateCancelTick).ToString("0.0")
                + "% of the period), naked tail " + tail + " t (" + (tail * Sim.FixedDelta).ToString("0.000")
                + " s). DS3: 42 / 26 (61.9%) / 16 t (0.267 s).");

            Assert.GreaterOrEqual(tail, 12,
                "the naked tail is " + tail + " ticks. DS3's is 16 and it is a reaction-time quantity, not a fraction of"
                + " an animation: shorten it and panic-rolling stops being punished at all (RESEARCH_frame_data §10.2).");
            Assert.Less(p.DodgeIFrameEndTick, p.DodgeLateCancelTick,
                "an i-frame window as long as the commitment makes chained rolling permanently invulnerable");
            Assert.AreEqual("hit", ContactAtDodgeLocal(p.DodgeIFrameEndTick + 4), "the tail must actually be vulnerable");
            Assert.AreEqual("hit", ContactAtDodgeLocal(p.DodgeLateCancelTick - 2), "and still vulnerable one tick before it ends");

            // and nothing but the authored dodge attack may act out of it
            for (int local = p.DodgeIFrameEndTick; local < p.DodgeLateCancelTick; local++)
                Assert.IsFalse(GuardHonouredAtDodgeLocal(local), "dodge-local " + local + " must still be committed");
            Assert.IsTrue(GuardHonouredAtDodgeLocal(p.DodgeLateCancelTick), "the clip is over at " + p.DodgeLateCancelTick);
        }

        /// <summary>The dodge attack follows its own rule: it opens exactly where the i-frames close (spec §13.2 "no overlap", BALANCE §2).</summary>
        [Test]
        public void TheDodgeAttackStillOpensWhereTheIFramesClose()
        {
            PlayerBaselineDefinition p = CombatHarness.SharedCatalog.Player;
            Assert.AreEqual(p.DodgeIFrameEndTick, p.DodgeAttackEarliestTick,
                "dodgeAttackEarliestSeconds was left stranded when the i-frame window moved");
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Light, 6);                       // pressed early: the hold must carry it
                h.Step(5 + p.DodgeAttackEarliestTick - 1);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "the dodge attack came out before the i-frames closed");
                h.Step(1);
                Assert.AreEqual(PlayerState.DodgeAttack, h.State.State,
                    "tick " + p.DodgeAttackEarliestTick + " of the roll: the dodge attack, from a press made at local 1");
            }
        }

        // ------------------------------------------------------------------ §10.5 no dodge press is ever discarded

        /// <summary>
        /// ACCEPTANCE §10.5, swept rather than sampled. For every kit and for BOTH the light opener and the heavy —
        /// the heavy being the move where the old dead zone was 41 to 55 ticks — a dodge is pressed at EVERY local tick
        /// from 0 up to the tick before the roll rung opens, and each press must produce a roll on exactly the rung
        /// tick. One discarded press anywhere in that sweep fails the test and names the tick.
        ///
        /// The rung is read from the attack's own cancel windows, not typed here, so this keeps meaning what it says
        /// after the ladder is retuned.
        /// </summary>
        [Test]
        public void ADodgePressedAnywhereInAnAttackComesOutAtTheFirstLegalTick()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H1 §10.5 — every early dodge press honoured, by attack");
            sb.AppendLine();
            sb.AppendLine("| attack | roll rung (local) | presses swept | all honoured |");
            sb.AppendLine("|---|---|---|---|");
            List<string> problems = new List<string>();

            for (int k = 0; k < Kits.Length; k++)
            {
                WeaponDefinition w = cat.Weapon(Kits[k]);
                AttackDefinition[] cases = { w.Light1, w.Heavy };
                PlayerAction[] opener = { PlayerAction.Light, PlayerAction.Heavy };
                for (int c = 0; c < cases.Length; c++)
                {
                    AttackDefinition def = cases[c];
                    int rung = FirstCancelTick(def, CancelMask.Dodge);
                    Assert.AreNotEqual(int.MaxValue, rung, def.Id + " authors no Dodge cancel window at all");
                    int honoured = 0, swept = rung - 1;
                    // press 1 is the first tick the attack is actually running: a dodge pressed on the SAME tick the
                    // attack is accepted never enters the attack at all, because Locomotion resolves Dodge first.
                    for (int press = 1; press <= rung - 1; press++)
                    {
                        long got = DodgeFiredAtTickWhenPressedAtAttackLocal(Kits[k], opener[c], press, rung);
                        if (got == 1 + rung) honoured++;
                        else problems.Add(def.Id + ": a dodge pressed at local " + press + " "
                            + (got < 0 ? "was DISCARDED" : "fired at attack-local " + (got - 1)) + "; the rung is " + rung);
                    }
                    sb.Append("| ").Append(def.Id).Append(" | ").Append(rung).Append(" | ").Append(swept)
                      .Append(" | ").Append(honoured == swept ? "yes" : honoured + "/" + swept).AppendLine(" |");
                }
            }
            TestContext.Out.WriteLine(sb.ToString());
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        /// <summary>
        /// The other half of the contract, and the one that keeps this from being an unbounded queue of stored
        /// intentions. DS3 discards presses too — "if input is too early and can't be queued, then it will have no
        /// effect" (NimbleSouls author, RESEARCH_frame_data §5.1) — and what makes ours bounded is the hold FLOOR: a
        /// press belongs to the commitment it was made in, and a CHAINED light is a new commitment because the player
        /// pressed for it. So a dodge pressed in light1 that loses the race to a chained light2 is NOT carried on
        /// indefinitely; it ages out on its own buffer.
        /// </summary>
        [Test]
        public void AHeldPressDoesNotSurviveIntoACommitmentThePlayerChose()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            AttackDefinition light1 = cat.Weapon(WeaponId.VigilBlade).Light1;
            int combo = light1.Ticks.ComboStart;
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Light, 1);                       // light1 starts at tick 1
                h.Input.Press(PlayerAction.Dodge, 2);                       // very early, held to light1's roll rung
                h.Input.Press(PlayerAction.Light, 1 + combo);               // ... but the chain takes the combo window first
                h.Step(1 + combo + 1);
                Assert.AreEqual(PlayerState.Light2, h.State.State, "the chain did not happen, so this test proves nothing");
                h.Step(60);
                Assert.IsFalse(h.Events.EnteredState(PlayerState.Dodge),
                    "a dodge pressed two ticks into light1 surfaced after a chained light2: the hold floor is not bounding the queue");
            }
        }

        // ------------------------------------------------------------------ the ladder

        /// <summary>
        /// The cancel ladder, as a shape rather than a table of numbers. DS3's recovery is not one undifferentiated
        /// blob: measured from the moment the hitbox closes, a straight sword chains at +0, rolls at +10, guards at
        /// +16 and moves freely at +24, and the whole ladder widens with weapon weight (ultra greatsword +22/+32/+34/
        /// +42) — RESEARCH_frame_data §4.3(b), §10.4. "The order is the feel. You can always continue the offence
        /// immediately; retreating costs you."
        ///
        /// Asserted here: every player attack that has any cancel window has a STAGGERED one — offence strictly before
        /// roll, roll strictly before guard, guard strictly before the state ending — the roll rung never opens inside
        /// an active window, and the rungs widen monotonically with weapon weight as a fraction of each attack's own
        /// recovery. A single flat window admitting everything at once is the defect this replaces.
        /// </summary>
        [Test]
        public void EveryCancelWindowIsALadderAndItScalesWithWeaponWeight()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            List<string> problems = new List<string>();
            StringBuilder sb = new StringBuilder(4096);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE H1 cancel ladder, ticks from the tick the hitbox closes");
            sb.AppendLine();
            sb.AppendLine("| attack | offence | roll | guard | move | roll as fraction of recovery |");
            sb.AppendLine("|---|---|---|---|---|---|");

            float vigilRoll = 0f, maulRoll = 0f, glaiveRoll = 0f;
            int vigilN = 0, maulN = 0, glaiveN = 0;
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (d.Owner != AttackOwner.Player || d.CancelWindowCount == 0) continue;
                if (d.Id == "player.phial") continue;             // not a weapon row; its gate is the baseline's own tick
                int aEnd = d.ActiveWindowCount == 0 ? 0 : d.Ticks.LastActiveEnd;
                int move = d.Ticks.RecoveryEnd;
                int off = FirstCancelTick(d, CancelMask.Light | CancelMask.Heavy | CancelMask.Utility | CancelMask.Art);
                int roll = FirstCancelTick(d, CancelMask.Dodge);
                int guard = FirstCancelTick(d, CancelMask.Guard);
                if (off == int.MaxValue || roll == int.MaxValue || guard == int.MaxValue)
                { problems.Add(d.Id + ": the ladder is missing a rung (offence/roll/guard)"); continue; }
                if (!(off < roll && roll < guard && guard < move))
                    problems.Add(d.Id + ": the rungs are not staggered offence<roll<guard<move: " + off + "/" + roll + "/" + guard + "/" + move);
                if (roll < aEnd)
                    problems.Add(d.Id + ": V-13 - the roll rung opens inside an active window (" + roll + " < " + aEnd + ")");
                if ((d.Category == AttackCategory.Light1 || d.Category == AttackCategory.Light2)
                    && FirstCancelTick(d, CancelMask.Light) != int.MaxValue)
                    problems.Add(d.Id + ": a chain row grants Light by cancel, which would restart the chain at stage 1 instead of continuing it");

                float f = move == aEnd ? 0f : (float)(roll - aEnd) / (move - aEnd);
                if (d.Weapon == WeaponId.VigilBlade) { vigilRoll += f; vigilN++; }
                else if (d.Weapon == WeaponId.GraveMaul) { maulRoll += f; maulN++; }
                else if (d.Weapon == WeaponId.ThornGlaive) { glaiveRoll += f; glaiveN++; }

                sb.Append("| ").Append(d.Id).Append(" | +").Append(off - aEnd).Append(" | +").Append(roll - aEnd)
                  .Append(" | +").Append(guard - aEnd).Append(" | +").Append(move - aEnd)
                  .Append(" | ").Append(f.ToString("0.00")).AppendLine(" |");
            }
            vigilRoll /= Mathf.Max(1, vigilN); glaiveRoll /= Mathf.Max(1, glaiveN); maulRoll /= Mathf.Max(1, maulN);
            sb.AppendLine();
            sb.AppendLine("mean roll rung as a fraction of the recovery: Vigil " + vigilRoll.ToString("0.000")
                + ", Glaive " + glaiveRoll.ToString("0.000") + ", Maul " + maulRoll.ToString("0.000")
                + ". DS3 reference: straight sword 0.44, halberd 0.64, ultra greatsword 0.75.");
            TestContext.Out.WriteLine(sb.ToString());

            Assert.IsEmpty(problems, string.Join("\n", problems));
            Assert.Less(vigilRoll, glaiveRoll, "the Vigil must retreat earlier in its recovery than the Glaive");
            Assert.Less(glaiveRoll, maulRoll, "the Glaive must retreat earlier in its recovery than the Maul");
        }

        // ------------------------------------------------------------------ the two pieces of dead data

        /// <summary>
        /// AUDIT_attack_feel F-13. All three charged rows authored `turnRate: 90` next to `correctionCap: 0`, and
        /// PlayerMotor clamps every facing step to the remaining cap, so the release could not turn at all and the
        /// field was dead catalog-wide. Resolved as 0 rather than by raising the cap, because the 90 deg/s belongs to
        /// the HOLD and is already authored there, on the weapon, as chargeHoldTurnRate.
        /// </summary>
        [Test]
        public void NoAttackAuthorsATurnRateItsCorrectionCapWouldClampToZero()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            List<string> problems = new List<string>();
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (d.Owner != AttackOwner.Player) continue;
                if (d.TurnRateDegPerSec > 0f && d.CorrectionCapDegrees <= 0f)
                    problems.Add(d.Id + ": turnRate " + d.TurnRateDegPerSec + " with correctionCap 0 — the cap clamps every"
                        + " step to zero, so the value is dead data (F-13). Author 0, or author a cap that lets it turn.");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
            for (int k = 0; k < Kits.Length; k++)
                Assert.Greater(cat.Weapon(Kits[k]).ChargeHoldTurnRateDegPerSec, 0f,
                    Kits[k] + ": turning during a charge is the weapon's chargeHoldTurnRate and it must still exist");
        }

        /// <summary>
        /// AUDIT_attack_feel F-13's other half: `HasHyperarmorAgainst` required `IsAttackState`, and ChargeHold is
        /// deliberately excluded from that (no hitbox, ActiveDefinition must be null). So holding the charge deleted
        /// the armour the heavy's own data promises — maul.heavy authors [24, 44) and branches at 34, so ticks 34-43
        /// evaporated the moment the player used the charge the move exists for.
        ///
        /// The window is unchanged. What is asserted is that the authored ticks are honoured while the charge is held,
        /// and that the armour still ENDS where the data says it ends: nothing was widened.
        /// </summary>
        [Test]
        public void HoldingAChargeKeepsTheHyperarmourTheDataPromises()
        {
            AttackDefinition heavy = CombatHarness.SharedCatalog.Weapon(WeaponId.GraveMaul).Heavy;
            Assert.Greater(heavy.HyperarmorWindowCount, 0, "maul.heavy no longer authors hyperarmour, so this measures nothing");
            TickWindow armour = heavy.HyperarmorWindow(0);
            int start = Sim.TicksFromSeconds(armour.start), end = Sim.TicksFromSeconds(armour.end);
            int branch = heavy.Ticks.BranchAt;
            Assert.Less(branch, end, "the charge no longer branches inside the armour window, so this test has nothing to catch");

            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 4000);                  // held: HeavyWindup -> ChargeHold at branchAt
                h.Step(1 + branch + 1);
                Assert.AreEqual(PlayerState.ChargeHold, h.State.State, "the charge did not start, so this test proves nothing");
                for (int local = branch; local < end; local++)
                {
                    Assert.IsTrue(h.State.HasHyperarmorAgainst(InterruptClass.Medium, 1 + local),
                        "attack-local " + local + " is inside the authored armour window [" + start + ", " + end
                        + ") and the charge threw it away (F-13)");
                }
                Assert.IsFalse(h.State.HasHyperarmorAgainst(InterruptClass.Medium, 1 + end),
                    "the armour must still end where the data says: nothing here widens it");
                Assert.IsFalse(h.State.HasHyperarmorAgainst(InterruptClass.Heavy, 1 + branch),
                    "resists Medium must not absorb a Heavy step");
            }
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Earliest local tick at which some cancel window admits any bit of <paramref name="mask"/>; int.MaxValue when none does.</summary>
        private static int FirstCancelTick(AttackDefinition def, CancelMask mask)
        {
            int best = int.MaxValue;
            for (int i = 0; i < def.CancelWindowCount; i++)
            {
                CancelWindow w = def.CancelWindowAt(i);
                if ((w.allowed & mask) == 0) continue;
                int start = Sim.TicksFromSeconds(w.start);
                if (start < best) best = start;
            }
            return best;
        }

        /// <summary>Dodge accepted at tick 5 (along +X); an unguardable boss contact lands at dodge-local <paramref name="local"/>.</summary>
        private static string ContactAtDodgeLocal(int local)
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition bite = h.MakeBossAttack("test.h1dodge", 24f, 20f, DeflectableBy.None, InterruptClass.Light,
                    6f / 60f, 8f / 60f, 0.6f, TestAttacks.Wide, false);
                h.Input.Press(PlayerAction.Dodge, 10, -1, new Vector3(1f, 0f, 0f));
                boss.BeginAttack(bite, 10 + local - 6);                     // the attack's own active window opens at +6
                h.Step(10 + local + 3);
                Assert.AreEqual(1, h.Events.Contacts.Count + h.Events.Rejected.Count + h.Events.Dodged.Count,
                    "exactly one contact/rejection at dodge-local " + local);
                if (h.Events.Dodged.Count == 1 && h.Events.Dodged[0].IFrame && h.Events.Landed.Count == 0) return "iframe";
                if (h.Events.Landed.Count == 1 && h.Events.Dodged.Count == 0) return "hit";
                return "ambiguous: landed " + h.Events.Landed.Count + " dodged " + h.Events.Dodged.Count
                    + " rejected " + h.Events.Rejected.Count;
            }
        }

        /// <summary>True when a guard buffered to land at <paramref name="local"/> is honoured on that dodge-local tick.</summary>
        private static bool GuardHonouredAtDodgeLocal(int local)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.Press(PlayerAction.Dodge, 5, -1, new Vector3(1f, 0f, 0f));
                h.Input.Press(PlayerAction.Guard, 5 + local);
                h.Step(5 + local);
                return h.State.State == PlayerState.GuardEnter;
            }
        }

        /// <summary>
        /// Opens <paramref name="opener"/> at tick 1, presses Dodge at attack-local <paramref name="press"/>, and
        /// returns the absolute tick the roll started on, or -1 when the press was discarded.
        /// </summary>
        private static long DodgeFiredAtTickWhenPressedAtAttackLocal(WeaponId weapon, PlayerAction opener, int press, int rung)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                h.Input.Press(opener, 1);
                if (opener == PlayerAction.Heavy) h.Input.Release(opener, 2);   // a held Heavy would branch into a charge
                h.Input.Press(PlayerAction.Dodge, 1 + press, -1, new Vector3(1f, 0f, 0f));
                h.Step(1 + rung + 4);
                for (int i = 0; i < h.Events.States.Count; i++)
                    if (h.Events.States[i].To == PlayerState.Dodge) return h.Events.States[i].Tick;
                return -1;
            }
        }
    }
}
