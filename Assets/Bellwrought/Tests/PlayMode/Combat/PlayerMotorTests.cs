// QA_MATRIX P04 (PlayerMotorTests.MoveAndAim_Independent) + A3 PM_Player_MovesAndAimsIndependently, restated for D-024c.
// The property these two cases have always defended is that movement and facing are separate authorities. What changed
// in Wave E is which input owns facing: the mouse cursor used to, and under Dark Souls rules the camera and the lock do.
// So the test now measures the two rules that replaced it, through the real driver and PlayerController:
//   unlocked - the body faces where the stick is pushing, and the cursor cannot steer it;
//   locked   - the body faces the target while the stick still drives the feet anywhere (this is the strafe).
// Movement itself is unchanged and still measured: x ~ 4.65 x 1.0 s minus the 34 m/s^2 ramp, no drift, visual root
// follows through render interpolation on a real frame.
using System.Collections;
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class PlayerMotorTests
    {
        [UnityTest]
        public IEnumerator MoveAndAim_Independent()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Player_MovesAndAimsIndependently()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null; // one real frame: Start() runs; the paused driver produces no tick
                Assert.AreEqual(0, rig.Tick, "wall time never ticks a paused driver");
                Assert.IsTrue(rig.Controller.IsBuilt);
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.InputIngest));
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.PlayerState));
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.Motors));
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.HitDetection));
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.CombatResolver));
                Assert.AreEqual(1, rig.Driver.RegisteredCount(Bellwrought.Core.SimulationPhase.Resources));

                rig.Input.MoveWorld = new Vector3(1f, 0f, 0f);
                rig.Input.AimWorld = new Vector3(0f, 0f, -1f);   // the cursor points hard behind: D-024c says it is ignored
                rig.Step(60);
                Assert.AreEqual(60, rig.Tick);
                Vector3 p = rig.Motor.Position;
                // 8 ramp ticks at 34 m/s² (0.34 m) + 52 ticks at 4.65 m/s (4.03 m)
                Assert.That(p.x, Is.EqualTo(4.37f).Within(0.03f), "60 ticks of +X movement");
                Assert.AreEqual(0f, p.z, 1e-3f, "no drift off the movement axis");
                Assert.AreEqual(0f, p.y, 1e-6f);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(rig.Motor.Yaw, 90f)), 1f, "unlocked facing follows the stick (+X) within 1°");
                Assert.Less(Vector3.Angle(rig.Motor.Forward, Vector3.right), 1f);
                Assert.Greater(rig.Motor.Velocity.x, 4.6f, "still moving +X");
                Assert.AreEqual(PlayerCommittedState.Moving, rig.Core.Combatant.State, "observable committed state");
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);

                yield return null; // render interpolation writes the visual root (alpha 0 while paused → previous sim pose)
                Assert.Greater(rig.PlayerGo.transform.position.x, 4.0f, "visual root follows the sim pose");
                Assert.Less(Vector3.Angle(rig.PlayerGo.transform.forward, Vector3.right), 1f);
                Assert.AreEqual(60, rig.Tick, "the frame did not tick the paused sim");

                // Locked: this is where movement and facing really do come apart. The stick keeps driving +X; the body
                // turns to the target and stays on it. That combination is the strafe the blend tree exists to animate.
                DummyTarget boss = rig.AddDummy(new Vector3(0f, 0f, -6f));
                rig.Core.Lock.Toggle(rig.Tick, rig.Motor.Position, Vector3.forward);
                Assert.IsTrue(rig.Core.Lock.Locked, "the dummy is registered as a lock target");
                rig.Step(30);

                Vector3 toTarget = boss.LockPoint(rig.Tick) - rig.Motor.Position;
                toTarget.y = 0f;
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(rig.Motor.Yaw, CapsuleMath.ForwardToYaw(toTarget))), 2f,
                    "locked facing tracks the target while the feet keep going +X");
                Assert.That(rig.Motor.Position.x, Is.EqualTo(4.37f + 30f * 4.65f / 60f).Within(0.03f), "movement unaffected by the lock");
                Assert.Greater(rig.Motor.Velocity.x, 4.6f);

                // and the velocity really is lateral in the body frame - what PlayerController hands the blend tree
                Vector3 fwd = rig.Motor.Forward;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                Assert.Greater(Mathf.Abs(Vector3.Dot(rig.Motor.Velocity, right)), 2.5f, "a real sideways component");

                // stop: deceleration 46 m/s² brings the velocity to 0 within 7 ticks
                rig.Input.MoveWorld = Vector3.zero;
                rig.Step(7);
                Assert.AreEqual(0f, rig.Motor.Velocity.magnitude, 1e-3f);
                Assert.AreEqual(PlayerCommittedState.Idle, rig.Core.Combatant.State);
            }
        }
    }
}
