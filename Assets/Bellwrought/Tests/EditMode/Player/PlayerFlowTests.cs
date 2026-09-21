// Bellwrought.Tests.EditMode.Player - the Dark Souls 3 flow rules of Wave E, measured over the scene-free CombatHarness
// (the real InputBuffer, PlayerStateMachine and PlayerMotor in SHARED_CONTRACTS section 2 phase order).
//   D-024c  unlocked facing follows the movement stick; the mouse cursor is no longer an input to anything in Player.
//   D-024f  the roll picks one of four authored dodge clips from its travel direction, and a locked lateral roll curves
//           around the target without spending a centimetre more or less than the authored travel.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Player
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class PlayerFlowTests
    {
        private static float YawError(float actual, float expected)
        {
            return Mathf.Abs(Mathf.DeltaAngle(actual, expected));
        }

        // ------------------------------------------------------------------ D-024c facing

        [Test]
        public void EM_Flow_UnlockedFacingFollowsMovementNotTheCursor()
        {
            using (CombatHarness h = new CombatHarness())
            {
                // The cursor points hard behind the player. Under the retired twin-stick rule the body would turn to -Z.
                h.Input.AimWorld = new Vector3(0f, 0f, -1f);
                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Step(40);
                Assert.Less(YawError(h.Motor.Yaw, 90f), 1f, "the body faces where it is moving (+X), not where the cursor points");
                Assert.Greater(h.Motor.Velocity.x, 4.0f, "and it is really moving there");

                h.Input.MoveWorld = new Vector3(0f, 0f, -1f);
                h.Step(40);
                Assert.Less(YawError(h.Motor.Yaw, 180f), 1f, "reversing the stick turns the body around");
            }
        }

        [Test]
        public void EM_Flow_UnlockedNeutralStickHoldsFacing()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Step(40);
                float settled = h.Motor.Yaw;
                h.Input.AimWorld = new Vector3(-1f, 0f, 0f);   // cursor swings across the screen
                h.Input.MoveWorld = Vector3.zero;
                h.Step(40);
                Assert.Less(YawError(h.Motor.Yaw, settled), 0.5f, "letting go of the stick leaves the body where it was; the cursor does not steer it");
            }
        }

        [Test]
        public void EM_Flow_LockedStrafeKeepsFacingTheTargetWhileMovingSideways()
        {
            using (CombatHarness h = new CombatHarness())
            {
                // Far enough out that 20 ticks of strafing barely changes the bearing, so the reading is a clean strafe.
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, 8f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                Assert.IsTrue(h.Player.Lock.Locked);

                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Step(20);

                Vector3 toTarget = boss.LockPoint(h.Tick) - h.Motor.Position;
                toTarget.y = 0f;
                Assert.Less(YawError(h.Motor.Yaw, CapsuleMath.ForwardToYaw(toTarget)), 2f, "locked facing tracks the target");

                // ... and the motion is genuinely lateral in the body frame, which is what the strafe blend tree reads.
                Vector3 fwd = h.Motor.Forward;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 v = h.Motor.Velocity; v.y = 0f;
                float strafeX = Vector3.Dot(v, right);
                float strafeY = Vector3.Dot(v, fwd);
                Assert.Greater(Mathf.Abs(strafeX), 4.0f, "nearly all of the velocity is sideways");
                Assert.Less(Mathf.Abs(strafeY), 1.2f, "very little of it is forward");
                Assert.AreEqual(PlayerLocomotion.WalkLateralSpeed,
                    PlayerLocomotion.RingFootSpeed(strafeX / 4.65f, strafeY / 4.65f), 0.15f,
                    "a strafe blends onto the lateral walk clips, not the forward run");
            }
        }

        [Test]
        public void EM_Flow_TargetSwitchUsesTheGestureDirectionNotTheWalkDirection()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.AddDummy(new Vector3(-3f, 0f, 6f));
                h.AddDummy(new Vector3(3f, 0f, 6f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                Assert.IsTrue(h.Player.Lock.Locked);

                // Walking hard to the LEFT while flicking to the RIGHT. Picking the switch along the walk direction -
                // which is what this lane shipped before E2 caught it - would select the wrong target every time.
                h.Input.MoveWorld = new Vector3(-1f, 0f, 0f);
                h.Step(10);
                h.Input.Press(PlayerAction.TargetSwitch, h.Tick + 1, -1, null, new Vector3(1f, 0f, 0f));
                h.Step(1);   // the intent lands on this tick; the flag and the direction live for exactly this tick

                Assert.IsTrue(h.Player.Buffer.TargetSwitchPressed, "the switch intent reached the buffer");
                Assert.AreEqual(1f, h.Player.Buffer.TargetSwitchDirection.x, 1e-3f, "the gesture's own heading, not the stick's");
                Assert.AreEqual(0f, h.Player.Buffer.TargetSwitchDirection.z, 1e-3f);

                h.Step();
                Assert.AreEqual(Vector3.zero, h.Player.Buffer.TargetSwitchDirection, "it lives for exactly one tick");
                Assert.IsFalse(h.Player.Buffer.TargetSwitchPressed);
            }
        }

        [Test]
        public void EM_Flow_AnUndirectedTargetSwitchPassesNoDirectionAtAll()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.AddDummy(new Vector3(0f, 0f, 6f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Input.AimWorld = Vector3.zero;
                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Step(10);
                h.Input.Press(PlayerAction.TargetSwitch, h.Tick + 1, -1, null, Vector3.zero);
                h.Step(1);
                Assert.IsTrue(h.Player.Buffer.TargetSwitchPressed);
                Assert.AreEqual(Vector3.zero, h.Player.Buffer.TargetSwitchDirection,
                    "a switch with no gesture must pass nothing, so LockState orders by distance rather than by the walk direction");
            }
        }

        // ------------------------------------------------------------------ D-024f directional dodges

        [Test]
        public void EM_Flow_RollPicksTheAuthoredClipForItsTravelDirection()
        {
            AssertRollClip(new Vector3(1f, 0f, 0f), PlayerLocomotion.DodgeRightClip);
            AssertRollClip(new Vector3(-1f, 0f, 0f), PlayerLocomotion.DodgeLeftClip);
            AssertRollClip(new Vector3(0f, 0f, -1f), PlayerLocomotion.DodgeBackClip);
            AssertRollClip(new Vector3(0f, 0f, 1f), PlayerLocomotion.DodgeForwardClip);
        }

        /// <summary>Locked and facing +Z, roll in <paramref name="travel"/>: the clip must be the one authored for that quarter.</summary>
        private static void AssertRollClip(Vector3 travel, string expected)
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.AddDummy(new Vector3(0f, 0f, 6f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Step(20);                                   // settle facing onto the target (+Z)
                Assert.Less(YawError(h.Motor.Yaw, 0f), 2f, "the fixture expects the player to be facing +Z before the roll");

                h.Input.MoveWorld = travel;
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                int used = h.StepUntil(PlayerState.Dodge, 20);
                Assert.GreaterOrEqual(used, 0, "the roll never started");

                string clip = PlayerClipTable.ClipFor(PlayerState.Dodge, null, h.Player.Weapon, true, h.State.DodgeRelativeYaw);
                Assert.AreEqual(expected, clip, "roll toward " + travel + " (relative yaw " + h.State.DodgeRelativeYaw.ToString("0.#") + ")");
            }
        }

        // ------------------------------------------------------------------ D-024f curved locked lateral roll

        private sealed class RollTrace
        {
            public float PathLength;        // the distance actually walked, summed per tick
            public Vector3 Displacement;    // start to end
            public float StartRadius;
            public float EndRadius;
            public int IFrameStart = -1;
            public int IFrameEnd = -1;
            public int DurationTicks;
        }

        /// <summary>Runs one locked lateral roll and measures the path, the chord, the radius and the i-frame window.</summary>
        private static RollTrace RunLockedLateralRoll(bool curve, float targetDistance)
        {
            using (CombatHarness h = new CombatHarness())
            {
                DummyTarget boss = h.AddDummy(new Vector3(0f, 0f, targetDistance));
                h.State.CurveLockedLateralRoll = curve;
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Step(20);

                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                Assert.GreaterOrEqual(h.StepUntil(PlayerState.Dodge, 20), 0, "the roll never started");

                RollTrace trace = new RollTrace();
                Vector3 start = h.Motor.Position;
                Vector3 previous = start;
                Vector3 last = start;
                trace.StartRadius = Planar(boss.LockPoint(h.Tick) - start).magnitude;

                int local = 0;
                while (h.State.State == PlayerState.Dodge && local < 200)
                {
                    h.Step();
                    local++;
                    // Only authored steps count toward the travel: on the tick the roll ends the motor is already back
                    // in Free and the held stick starts accelerating again, which is movement, not dodge travel.
                    if (h.Motor.Mode == PlayerMotor.MotionMode.Authored)
                    {
                        trace.PathLength += Planar(h.Motor.Position - previous).magnitude;
                        last = h.Motor.Position;
                    }
                    previous = h.Motor.Position;
                    bool iframe = h.State.IsInIFrames(h.Tick);
                    if (iframe && trace.IFrameStart < 0) trace.IFrameStart = local;
                    if (iframe) trace.IFrameEnd = local;
                }
                trace.DurationTicks = local;
                trace.Displacement = Planar(last - start);
                trace.EndRadius = Planar(boss.LockPoint(h.Tick) - last).magnitude;
                return trace;
            }
        }

        private static Vector3 Planar(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        [Test]
        public void EM_Flow_CurvedLockedRollSpendsExactlyTheAuthoredTravel()
        {
            // The authored distance is the magnitude of the dodge MotionSpec times the weapon's dodge multiplier. The
            // motor's per-tick step is that magnitude times the progress delta and does not depend on the travel frame's
            // yaw, so bending the frame must not change the total by any amount at all.
            AttackDefinition dodge = CombatHarness.SharedCatalog.Dodge;
            float authored = new Vector2(dodge.Motion.forwardMetres, dodge.Motion.lateralMetres).magnitude;

            RollTrace straight = RunLockedLateralRoll(false, 4f);
            RollTrace curved = RunLockedLateralRoll(true, 4f);

            Assert.AreEqual(authored, straight.PathLength, 0.02f, "a straight roll walks the authored distance");
            Assert.AreEqual(authored, curved.PathLength, 0.02f, "a curved roll walks the SAME authored distance, along a different path");
            Assert.AreEqual(straight.PathLength, curved.PathLength, 0.02f, "curvature costs nothing and gains nothing in travel");
        }

        [Test]
        public void EM_Flow_CurvedLockedRollActuallyCirclesTheTarget()
        {
            RollTrace straight = RunLockedLateralRoll(false, 4f);
            RollTrace curved = RunLockedLateralRoll(true, 4f);

            // Straight: rolling sideways off a tangent takes you further away (Pythagoras). Curved: the distance holds.
            Assert.Greater(straight.EndRadius, straight.StartRadius + 0.5f, "a straight lateral roll opens the range");
            Assert.AreEqual(curved.StartRadius, curved.EndRadius, 0.25f, "a curved roll keeps the same distance: it circles");
            Assert.Less(curved.EndRadius, straight.EndRadius - 0.5f, "and it ends closer to the target than the straight roll does");
            // The chord of an arc is shorter than the arc. That is the one thing curvature changes, and it is the point.
            Assert.Less(curved.Displacement.magnitude, straight.Displacement.magnitude,
                "the net displacement is the chord of the arc, which is shorter than the straight roll's");
        }

        [Test]
        public void EM_Flow_CurvingARollChangesNoTiming()
        {
            RollTrace straight = RunLockedLateralRoll(false, 4f);
            RollTrace curved = RunLockedLateralRoll(true, 4f);
            Assert.AreEqual(straight.DurationTicks, curved.DurationTicks, "the roll is exactly as long");
            Assert.AreEqual(straight.IFrameStart, curved.IFrameStart, "i-frames open on the same tick");
            Assert.AreEqual(straight.IFrameEnd, curved.IFrameEnd, "and close on the same tick");
            Assert.Greater(straight.IFrameStart, 0, "the fixture must have actually observed an i-frame window");
        }

        [Test]
        public void EM_Flow_RollsThatAreNotLockedAndLateralStayStraight()
        {
            using (CombatHarness h = new CombatHarness())
            {
                // Unlocked: no target to circle, so no curve, whatever the direction.
                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Step(30);
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                Assert.GreaterOrEqual(h.StepUntil(PlayerState.Dodge, 20), 0);
                Assert.AreEqual(0, h.State.DodgeCurveSign, "an unlocked roll is never bent");
            }
            using (CombatHarness h = new CombatHarness())
            {
                // Locked but rolling straight back from the target: a retreat, not a circle.
                h.AddDummy(new Vector3(0f, 0f, 6f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Step(20);
                h.Input.MoveWorld = new Vector3(0f, 0f, -1f);
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                Assert.GreaterOrEqual(h.StepUntil(PlayerState.Dodge, 20), 0);
                Assert.AreEqual(0, h.State.DodgeCurveSign, "a backstep away from the target stays straight");
            }
            using (CombatHarness h = new CombatHarness())
            {
                // Locked, lateral, but the target is inside the minimum radius: bending here would out-turn the facing rate.
                // The body volume is shrunk so the soft-body push does not shove the player back out past the radius.
                DummyTarget close = h.AddDummy(new Vector3(0f, 0f, PlayerStateMachine.DodgeCurveMinRadiusMetres - 0.25f));
                close.BodyRadius = 0.05f;
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Step(20);
                h.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                Assert.GreaterOrEqual(h.StepUntil(PlayerState.Dodge, 20), 0);
                Assert.AreEqual(0, h.State.DodgeCurveSign, "too close to circle: the roll stays straight");
            }
        }

        [Test]
        public void EM_Flow_CurveSignFollowsTheSideTheRollStartedOn()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.AddDummy(new Vector3(0f, 0f, 5f));
                h.Player.Lock.Toggle(h.Tick, h.Motor.Position, Vector3.forward);
                h.Step(20);
                h.Input.MoveWorld = new Vector3(-1f, 0f, 0f);
                h.Input.Press(PlayerAction.Dodge, h.Tick + 1);
                Assert.GreaterOrEqual(h.StepUntil(PlayerState.Dodge, 20), 0);
                Assert.AreEqual(-1, h.State.DodgeCurveSign, "rolling to the player's left circles left");
            }
        }
    }
}
