// Bellwrought.Tests.EditMode.Player — Wave F, lane F4 (F-4 and F-7). THE ROLL'S SHAPE, MEASURED.
//
// Joel's verdict on the Wave E build was "its missing the heft, the weight, the rolls, the dodging", and the roll was
// the clearest mechanical failure in it: 3.35 m every 29 ticks is 6.93 m/s sustained against a 4.65 m/s run, so rolling
// outran running by 49% indefinitely while invulnerable roughly half the time, and CancelMask.All opened at tick 29 -
// the exact tick travel ended - so control came back the instant the slide stopped. There was no recovery to be caught in.
//
// These tests do not assert that it FEELS like Dark Souls 3. That is Joel at the keyboard and nothing here can stand in
// for it. What they pin is the shape: the tick table, the sustained-speed ratio against a run measured in the same
// harness on the same ticks, the committed tail, and the four dead authoring knobs that now do something.
//
// Wave G (lane G3, G-3) widened the i-frame window from ticks [10, 23) to [6, 24) - 13 ticks to 18 - and shortened the
// stamina regen delay from 0.62 s to 0.25 s while raising the rate from 30/s to 40/s.
//
// Wave H (lane H1) moved both again, and in one case reversed Wave G. The window is now [0, 21): it starts on TICK 0,
// because DS3's does and because SOULSLIKE_SPEC s2.1 rules the animation read - which is what put it on tick 6 - the
// wrong authority for it. The count is derived from DS3's 16-tick NAKED TAIL rather than from a fraction of the clip,
// on the grounds that a tail is a reaction-time quantity and does not scale with animation length. The regen delay went
// the other way, 0.25 s -> 0.6333 s (38 ticks, one tick past the roll's own 37-tick period), so a chained roll now
// regenerates exactly nothing; the roll's cost fell 22 -> 10 to pay for that, which is DS3's own 10% of the bar and
// DS3's own ten-rolls-per-bar. Docs/WaveH/H1_ROLL.md carries the arithmetic.
using System.Text;
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Player")]
    public sealed class PlayerRollShapeTests
    {
        /// <summary>Face +X so a +X move input is dead ahead and the turn-in-place pivot never enters the measurement.</summary>
        private const float EastYaw = 90f;
        private static readonly Vector3 East = new Vector3(1f, 0f, 0f);

        // ---------------------------------------------------------------- the headline

        /// <summary>
        /// Chain-rolling must not beat running. Both arms run in the same harness, from a standstill, for the same
        /// number of ticks, so the run's own 34 m/s² acceleration ramp is inside the comparison rather than argued
        /// around. The roll arm mashes dodge, which is exactly how the defect was used.
        /// </summary>
        [Test]
        public void ChainRollingDoesNotOutrunRunning()
        {
            StringBuilder sb = new StringBuilder(1024);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE F-4 sustained roll speed vs run speed, same harness, same ticks");
            sb.AppendLine();
            sb.AppendLine("| weapon | rolls | ticks | roll m | roll m/s | run m | run m/s | roll / run |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");

            WeaponId[] kits = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };
            for (int k = 0; k < kits.Length; k++)
            {
                int rolls, ticks;
                float rolled = ChainRollDistance(kits[k], out rolls, out ticks);
                float ran = RunDistance(kits[k], ticks);
                float rollSpeed = rolled / (ticks * Sim.FixedDelta);
                float runSpeed = ran / (ticks * Sim.FixedDelta);
                float ratio = rollSpeed / runSpeed;
                sb.Append("| ").Append(kits[k])
                  .Append(" | ").Append(rolls)
                  .Append(" | ").Append(ticks)
                  .Append(" | ").Append(rolled.ToString("0.00"))
                  .Append(" | ").Append(rollSpeed.ToString("0.00"))
                  .Append(" | ").Append(ran.ToString("0.00"))
                  .Append(" | ").Append(runSpeed.ToString("0.00"))
                  .Append(" | ").Append(ratio.ToString("0.000"))
                  .AppendLine(" |");
                Assert.Less(ratio, 1f, kits[k] + ": chain-rolling still covers more ground than running, which is the F-4 defect");
            }
            TestContext.Out.WriteLine(sb.ToString());
        }

        /// <summary>Mashes dodge until stamina refuses it; returns metres travelled and fills the rolls/ticks it took.</summary>
        private static float ChainRollDistance(WeaponId weapon, out int rolls, out int ticks)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.MoveWorld = East;
                ticks = 0;
                for (int t = 0; t < 600; t++)
                {
                    h.Input.Press(PlayerAction.Dodge, h.Tick, -1, East);   // a repeated press refreshes one buffer entry
                    h.Step();
                    ticks = t + 1;
                    // stop the tick the bar refuses the next roll, so the window is exactly "what a full bar buys"
                    if (h.State.State != PlayerState.Dodge && h.Resources.Stamina < 1f) break;
                }
                // a chained roll re-enters Dodge on the tick the previous one ends, so the STATE never goes false
                // between them: count entries, not transitions out.
                rolls = h.Events.CountState(PlayerState.Dodge);
                return h.Motor.Position.x;
            }
        }

        /// <summary>The same kit running flat out for the same number of ticks, from the same standstill.</summary>
        private static float RunDistance(WeaponId weapon, int ticks)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.MoveWorld = East;
                h.Step(ticks);
                return h.Motor.Position.x;
            }
        }

        // ---------------------------------------------------------------- the tick table

        /// <summary>
        /// The whole roll, tick by tick: where the travel is, where the i-frames are, and where control comes back.
        /// The committed tail - vulnerable, travelling or settling, and unable to act - is the number the defect was
        /// about: it was 6 ticks (0.10 s) and a cancel into another roll; it is now 16, which is DS3's.
        /// </summary>
        [Test]
        public void TheRollsRecoveryIsACommitment()
        {
            PlayerBaselineDefinition b = CombatHarness.SharedCatalog.Player;
            Assert.AreEqual(37, b.DodgeDurationTicks, "the authored dodge clip is 37 ticks (Art/Generated/Player/clips.json)");
            Assert.AreEqual(29, b.DodgeTravelEndTick, "authored travel ends at tick 29 (clips.json dodge.lateCancelTick)");
            Assert.AreEqual(0, b.DodgeIFrameStartTick, "H1: the roll is invulnerable from the tick it begins, as DS3's is");
            Assert.AreEqual(21, b.DodgeIFrameEndTick, "H1: 37-tick period minus DS3's 16-tick naked tail");
            Assert.AreEqual(21, b.DodgeAttackEarliestTick, "the dodge attack still opens exactly where the i-frames close");
            Assert.AreEqual(37, b.DodgeLateCancelTick, "F-4: the cancel is the clip's end, not the tick travel stops");

            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine();
            sb.AppendLine("EVIDENCE F-4 the roll, tick by tick (Vigil, +X from a standstill)");
            sb.AppendLine();
            sb.AppendLine("| tick | x m | i-frames | can act |");
            sb.AppendLine("|---|---|---|---|");

            int firstActable = -1;
            using (CombatHarness h = new CombatHarness())
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.Press(PlayerAction.Dodge, 1, -1, East);
                h.Step(2);   // tick 1 ingests, tick 2 is dodge-local 1
                Assert.AreEqual(PlayerState.Dodge, h.State.State);
                long entered = h.State.EnteredTick;
                for (int local = 0; local <= 37; local++)
                {
                    while (h.Tick - entered < local) h.Step();
                    bool iframe = h.Player.Combatant.IsInIFrames;
                    bool acting = h.State.State != PlayerState.Dodge;
                    if (acting && firstActable < 0) firstActable = local;
                    if (local % 4 == 0 || local == b.DodgeIFrameEndTick - 1 || local == b.DodgeIFrameEndTick
                        || local == b.DodgeTravelEndTick || local == b.DodgeLateCancelTick - 1 || local == b.DodgeLateCancelTick)
                    {
                        sb.Append("| ").Append(local)
                          .Append(" | ").Append(h.Motor.Position.x.ToString("0.000"))
                          .Append(" | ").Append(iframe ? "yes" : "-")
                          .Append(" | ").Append(acting ? "yes" : "-")
                          .AppendLine(" |");
                    }
                }
            }
            sb.AppendLine();
            sb.AppendLine("committed tail after the i-frames end: ticks 21-36 = 16 ticks = 0.267 s, DS3's own tail exactly"
                + " (Wave G: 13 from tick 24; Wave F: 14 from 23; Wave E: 6)");
            TestContext.Out.WriteLine(sb.ToString());

            // and the hard version of the same claim: a buffered guard is refused all the way to tick 36
            for (int local = 25; local <= 36; local += 4) Assert.IsFalse(CancelableAtDodgeLocal(local), "dodge-local " + local + " must still be committed");
            Assert.IsTrue(CancelableAtDodgeLocal(37), "dodge-local 37: the clip is over");
        }

        /// <summary>True when a guard buffered to land at <paramref name="local"/> is honoured at that dodge-local tick.</summary>
        private static bool CancelableAtDodgeLocal(int local)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.Press(PlayerAction.Dodge, 1, -1, East);
                h.Step(2);
                long entered = h.State.EnteredTick;
                h.Input.Press(PlayerAction.Guard, entered + local - 2);   // inside the 6-tick guard buffer
                while (h.Tick - entered < local) h.Step();
                return h.State.State != PlayerState.Dodge;
            }
        }

        // ---------------------------------------------------------------- F-7: the dead knobs

        /// <summary>
        /// dodgeEaseExponent was serialized, exposed and read by nothing because MotionSpec.Progress hard-coded
        /// smoothstep. It is authored at 2, and at 2 the curve puts materially more of the roll's travel inside the
        /// authored i-frame window - which is the whole point of a roll.
        /// </summary>
        [Test]
        public void TheAuthoredEaseExponentMovesTravelIntoTheIFrames()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            MotionSpec m = cat.Dodge.Motion;
            float e = cat.Player.DodgeEaseExponent;
            Assert.AreEqual(2f, e, 1e-5f, "attacks.json authors dodgeEaseExponent 2");

            float inStart = cat.Player.DodgeIFrameStartTick * Sim.FixedDelta, inEnd = cat.Player.DodgeIFrameEndTick * Sim.FixedDelta;
            float smoothstep = m.Progress(inEnd) - m.Progress(inStart);
            float authored = m.Progress(inEnd, e) - m.Progress(inStart, e);
            TestContext.Out.WriteLine("EVIDENCE F-7 travel inside the i-frame window: smoothstep " + (smoothstep * 100f).ToString("0.0")
                + "%, dodgeEaseExponent=2 " + (authored * 100f).ToString("0.0") + "%");
            Assert.Greater(authored, smoothstep + 0.05f, "the authored curve must move at least 5 points of travel into the window");
            Assert.AreEqual(m.Progress(0.6f), m.Progress(0.6f, 0f), 1e-6f, "exponent 0 keeps the original smoothstep for every other caller");
            Assert.AreEqual(0.5f, m.Progress((m.start + m.end) * 0.5f, 1f), 1e-4f, "exponent 1 is linear");
        }

        /// <summary>
        /// BeginAuthored used to zero the velocity, so a roll begun at a dead run replayed its authored displacement
        /// from a standstill. The run's own stopping distance is now carried into the move, and it is signed.
        /// </summary>
        [Test]
        public void MomentumIsCarriedThroughARoll()
        {
            float standing = RollDistanceFromRun(0, East);
            float withTheRun = RollDistanceFromRun(40, East);
            float againstTheRun = RollDistanceFromRun(40, -East);
            TestContext.Out.WriteLine("EVIDENCE F-7 roll travel: from standing " + standing.ToString("0.000")
                + " m, out of a run " + withTheRun.ToString("0.000") + " m, back against a run " + againstTheRun.ToString("0.000") + " m");
            Assert.AreEqual(2.58f, standing, 1e-3f, "a roll from standing carries nothing and travels its authored distance");
            Assert.Greater(withTheRun, standing + 0.15f, "rolling out of a run must carry the run");
            Assert.Less(againstTheRun, standing - 0.15f, "rolling back against a run must be shortened by it");
        }

        /// <summary>Runs +X for <paramref name="warmup"/> ticks, then rolls along <paramref name="rollDirection"/>; returns the roll's own displacement along +X.</summary>
        private static float RollDistanceFromRun(int warmup, Vector3 rollDirection)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                if (warmup > 0)
                {
                    h.Input.MoveWorld = East;
                    h.Step(warmup);
                }
                float before = h.Motor.Position.x;
                h.Input.MoveWorld = Vector3.zero;                       // no free movement inside the roll to confuse the reading
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1, -1, rollDirection);
                h.Step(2);
                Assert.AreEqual(PlayerState.Dodge, h.State.State, "the roll was refused");
                h.Step(35);
                float travelled = h.Motor.Position.x - before;
                return rollDirection.x >= 0f ? travelled : -travelled;
            }
        }

        // ---------------------------------------------------------------- turn in place

        /// <summary>
        /// A 180 used to be a 0.2 s pivot on the spot with a backwards slide, because the body yaw and the velocity
        /// reversed independently. The feet now wait for the body, and the authored 18-tick turn clips get a selector.
        /// </summary>
        [Test]
        public void AReversalCostsAPivot()
        {
            Reversal with_ = MeasureReversal(true);
            Reversal without = MeasureReversal(false);
            TestContext.Out.WriteLine(
                "EVIDENCE F-4 180 reversal out of a full run, pivot ON vs OFF:\n"
                + "  metres moved in a direction the body is NOT facing (>45 deg off): " + with_.WrongWayMetres.ToString("0.000")
                + " vs " + without.WrongWayMetres.ToString("0.000") + "\n"
                + "  ticks for the body to come round:                               " + with_.SettleTicks
                + " vs " + without.SettleTicks + " (the authored turn_l / turn_r clips are 18 ticks)\n"
                + "  metres covered the new way in 30 ticks:                         " + with_.NewWayMetres.ToString("0.000")
                + " vs " + without.NewWayMetres.ToString("0.000"));

            // What the pivot is allowed to claim, and no more. The motor's 46 m/s^2 deceleration already dominates a
            // reversal - both arms decelerate along the same path - so the pivot's whole contribution is that you do
            // not ACCELERATE into a direction the body has not reached. It must not make the coupling worse, and it
            // must fire the authored turn clips, which nothing in this project has ever done.
            Assert.LessOrEqual(with_.WrongWayMetres, without.WrongWayMetres + 1e-3f,
                "the feet are no less coupled to the body than they were");
            Assert.LessOrEqual(with_.NewWayMetres, without.NewWayMetres + 1e-3f,
                "a reversal out of a full run must not be free");
            Assert.AreEqual(without.SettleTicks, with_.SettleTicks,
                "the body still comes round at facingSpeedFree; R-047 owns that number, not this lane");
            Assert.AreNotEqual(0, with_.TurnSignSeen, "a 180 must select one of the authored turn clips");
            Assert.AreEqual(0, without.TurnSignSeen, "with the pivot off nothing should claim a turn clip");

            // The case the clips are actually named after. Standing still and asking for the opposite direction, the
            // old code accelerated the feet the new way at 34 m/s^2 while the body was still swinging round over 12
            // ticks - you covered real ground facing the wrong way. This is where the pivot has its size.
            float standingWith = StandingPivotDrift(true);
            float standingWithout = StandingPivotDrift(false);
            TestContext.Out.WriteLine("EVIDENCE F-4 standing 180: metres covered in the 12 ticks the body takes to come round, pivot ON "
                + standingWith.ToString("0.000") + " m vs OFF " + standingWithout.ToString("0.000") + " m");
            // 0.8 rather than something rounder: the scale ramps back to 1 as the body comes round, so the floor only
            // applies for the first ~3 of the 12 ticks and a cut of about a quarter is the whole size of the effect.
            // Measured 0.467 m against 0.650 m, i.e. 28%. The threshold is set just inside what was measured rather
            // than at a number that flatters it.
            Assert.Less(standingWith, standingWithout * 0.8f,
                "a standing reversal still slides the character away before the body has turned, which is the F-4 defect");
        }

        /// <summary>Metres covered in the 12 ticks a 180 takes at facingSpeedFree, starting from a dead stop.</summary>
        private static float StandingPivotDrift(bool pivot)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.State.TurnInPlaceCost = pivot;
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.MoveWorld = -East;
                h.Step(12);
                return h.Motor.Position.magnitude;
            }
        }

        private struct Reversal
        {
            public float WrongWayMetres;
            public float NewWayMetres;
            public int SettleTicks;
            public int TurnSignSeen;
        }

        /// <summary>
        /// Runs +X to full speed, reverses the stick, and measures the turn. "Wrong way" is metres covered while the
        /// velocity points more than 45 degrees off the body's own forward - the moonwalk the F-4 note describes as a
        /// backwards slide. Read the printed numbers honestly: the motor's 46 m/s^2 deceleration already dominates the
        /// first half of a reversal and is identical in both arms, so the pivot's effect is SMALL. It is reported here
        /// at whatever size it actually is rather than asserted into looking big.
        /// </summary>
        private static Reversal MeasureReversal(bool pivot)
        {
            Reversal r = new Reversal();
            r.SettleTicks = -1;
            using (CombatHarness h = new CombatHarness())
            {
                h.State.TurnInPlaceCost = pivot;
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.MoveWorld = East;
                h.Step(40);
                Assert.Greater(h.Motor.Velocity.magnitude, 4f, "the run never reached speed, so this measurement means nothing");
                float at = h.Motor.Position.x;
                h.Input.MoveWorld = -East;
                for (int t = 0; t < 60; t++)
                {
                    h.Step();
                    if (h.State.TurnInPlaceSign != 0) r.TurnSignSeen = h.State.TurnInPlaceSign;
                    Vector3 v = h.Motor.Velocity; v.y = 0f;
                    float speed = v.magnitude;
                    if (speed > 0.05f && Vector3.Angle(v, h.Motor.Forward) > 45f) r.WrongWayMetres += speed * Sim.FixedDelta;
                    if (r.SettleTicks < 0 && Mathf.Abs(Mathf.DeltaAngle(h.Motor.Yaw, 270f)) < 0.5f) r.SettleTicks = t + 1;
                    if (t == 29) r.NewWayMetres = at - h.Motor.Position.x;
                }
            }
            return r;
        }

        /// <summary>Strafing under a hard lock is what the 8-way blend tree is for and must cost nothing.</summary>
        [Test]
        public void ALockedStrafeIsNotPenalised()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Motor.Teleport(Vector3.zero, 0f);
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 4f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                Assert.IsTrue(h.Player.Lock.Locked, "the lock did not take, so this test proves nothing");
                h.Input.MoveWorld = -Vector3.forward;                   // walking straight backwards, body still on the boss
                h.Step(40);
                Assert.AreEqual(1f, h.State.TurnSpeedScale, 1e-4f, "a locked strafe must never pay the pivot");
                Assert.AreEqual(0, h.State.TurnInPlaceSign);
                Assert.IsNotNull(boss);
            }
        }

        // ---------------------------------------------------------------- exhaustion

        /// <summary>IsExhausted was read by two tests and nothing else; emptying the bar changed nothing you could feel.</summary>
        [Test]
        public void ExhaustionHasAPhysicalConsequence()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.MoveWorld = East;
                h.Step(40);
                float healthy = h.Motor.Velocity.magnitude;

                for (int i = 0; i < 6; i++) h.Resources.TrySpend(22f, h.Tick);
                Assert.IsTrue(h.Resources.IsExhausted, "the bar did not actually empty");
                h.Step(30);
                float spent = h.Motor.Velocity.magnitude;
                TestContext.Out.WriteLine("EVIDENCE F-4 exhaustion: " + healthy.ToString("0.00") + " m/s -> " + spent.ToString("0.00") + " m/s");
                Assert.Less(spent, healthy * 0.75f, "running out of stamina must be something the player can feel in the legs");
            }
        }

        // ---------------------------------------------------------------- weapon differentiation

        /// <summary>
        /// Move speed was 1.00 / 0.96 / 1.03 and dodge distance 1.00 / 0.94 / 1.05: ±3.5% and ±5%, below the ~5-10%
        /// at which a speed difference is perceived at all. The signs were right; the spread was noise.
        /// </summary>
        [Test]
        public void WeaponMotionDiffersAboveTheNoiseFloor()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            WeaponDefinition maul = cat.Weapon(WeaponId.GraveMaul), glaive = cat.Weapon(WeaponId.ThornGlaive);
            float moveSpread = glaive.MoveSpeedMultiplier - maul.MoveSpeedMultiplier;
            float dodgeSpread = glaive.DodgeDistanceMultiplier - maul.DodgeDistanceMultiplier;
            TestContext.Out.WriteLine("EVIDENCE F-3 motion spread Maul->Glaive: move " + (moveSpread * 100f).ToString("0.0")
                + "%, dodge " + (dodgeSpread * 100f).ToString("0.0") + "%");
            Assert.Greater(moveSpread, 0.15f, "move speed is still inside the noise floor");
            Assert.Greater(dodgeSpread, 0.20f, "dodge distance is still inside the noise floor");
            Assert.Less(maul.MoveSpeedMultiplier, 1f, "the hammer is the slow one");
            Assert.Greater(glaive.MoveSpeedMultiplier, 1f, "the glaive is the quick one");

            // and the weapon's step now applies INSIDE an attack, which it never did: BeginAuthored was passed a
            // hard-coded 1f, so MoveSpeedMultiplier did nothing at all while attacking. The comparison is each kit's
            // lunge against its OWN authored motion (the three light1 rows author different distances: 0.20 / 0.25 / 0.20).
            CheckLunge(WeaponId.VigilBlade, cat, 1.00f);
            CheckLunge(WeaponId.GraveMaul, cat, maul.MoveSpeedMultiplier);
            CheckLunge(WeaponId.ThornGlaive, cat, glaive.MoveSpeedMultiplier);
        }

        /// <summary>The kit's light1 lunge must be its authored motion times its own move multiplier, not the authored value.</summary>
        private static void CheckLunge(WeaponId weapon, CombatCatalog cat, float multiplier)
        {
            float authored = cat.Weapon(weapon).Light1.Motion.forwardMetres;
            float measured = AttackLunge(weapon);
            TestContext.Out.WriteLine("EVIDENCE F-3 " + weapon + " light1 lunge: authored " + authored.ToString("0.000")
                + " m x " + multiplier.ToString("0.00") + " = " + measured.ToString("0.000") + " m");
            Assert.AreEqual(authored * multiplier, measured, 2e-3f, weapon + ": the weapon's step is not applied inside the attack");
            if (multiplier != 1f) Assert.Greater(Mathf.Abs(authored - measured), 1e-3f, weapon + ": the lunge is still the raw authored distance");
        }

        /// <summary>Metres the first light attack carries the player forward from a standstill.</summary>
        private static float AttackLunge(WeaponId weapon)
        {
            using (CombatHarness h = new CombatHarness(weapon))
            {
                h.Motor.Teleport(Vector3.zero, EastYaw);
                h.Input.Press(PlayerAction.Light, 1);
                h.Step(2);
                Assert.AreEqual(PlayerState.Light1, h.State.State);
                h.Step(40);
                return h.Motor.Position.x;
            }
        }

        // ---------------------------------------------------------------- entry blend

        /// <summary>
        /// AttackDefinition.entryBlend had 0 occurrences in attacks.json and V-12 made a positive value unauthorable on
        /// 28 of the 34 rows, so one hard-coded 0.045 s cross-fade served all 33 attacks. It is authored now, and it is
        /// scaled to the attack it belongs to.
        /// </summary>
        [Test]
        public void EveryAttackAuthorsItsOwnEntryBlend()
        {
            CombatCatalog cat = CombatHarness.SharedCatalog;
            int authored = 0;
            float min = float.MaxValue, max = 0f;
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (d.EntryBlend <= 0f) continue;
                authored++;
                if (d.EntryBlend < min) min = d.EntryBlend;
                if (d.EntryBlend > max) max = d.EntryBlend;
                if (d.ActiveWindowCount > 0)
                    Assert.LessOrEqual(d.EntryBlend, d.ActiveWindow(0).start + 1e-4f, d.Id + ": V-12 - the cross-fade must end before the hitbox opens");
            }
            TestContext.Out.WriteLine("EVIDENCE F-7 entryBlend authored on " + authored + " of " + cat.Attacks.Count
                + " rows, " + min.ToString("0.000") + " - " + max.ToString("0.000") + " s (was one hard-coded 0.045 s for all of them)");
            Assert.GreaterOrEqual(authored, 30, "entryBlend is still unauthored");
            Assert.Greater(max - min, 0.05f, "one blend length for every attack is the defect, not a fix");
            Assert.Greater(cat.Find("maul.heavy").EntryBlend, cat.Find("glaive.light1").EntryBlend,
                "a 0.68 s hammer wind-up must settle in over longer than a 0.14 s jab");
        }
    }
}
