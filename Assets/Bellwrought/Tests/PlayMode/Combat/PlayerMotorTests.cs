// QA_MATRIX P04 (PlayerMotorTests.MoveAndAim_Independent) + A3 PM_Player_MovesAndAimsIndependently: move +X for 60 ticks while
// aiming −Z through the real driver and PlayerController: x ≈ 4.65 × 1.0 s minus the 34 m/s² ramp, facing −Z ± 1°, the
// visual root follows through render interpolation on a real frame.
using System.Collections;
using Bellwrought.Player;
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
                rig.Input.AimWorld = new Vector3(0f, 0f, -1f);
                rig.Step(60);
                Assert.AreEqual(60, rig.Tick);
                Vector3 p = rig.Motor.Position;
                // 8 ramp ticks at 34 m/s² (0.34 m) + 52 ticks at 4.65 m/s (4.03 m)
                Assert.That(p.x, Is.EqualTo(4.37f).Within(0.03f), "60 ticks of +X movement");
                Assert.AreEqual(0f, p.z, 1e-3f, "no drift along the aim axis");
                Assert.AreEqual(0f, p.y, 1e-6f);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(rig.Motor.Yaw, 180f)), 1f, "facing −Z within 1°");
                Assert.Less(Vector3.Angle(rig.Motor.Forward, Vector3.back), 1f);
                Assert.Greater(rig.Motor.Velocity.x, 4.6f, "still moving +X while facing −Z");
                Assert.AreEqual(PlayerCommittedState.Moving, rig.Core.Combatant.State, "observable committed state");
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);

                yield return null; // render interpolation writes the visual root (alpha 0 while paused → previous sim pose)
                Assert.Greater(rig.PlayerGo.transform.position.x, 4.0f, "visual root follows the sim pose");
                Assert.Less(Vector3.Angle(rig.PlayerGo.transform.forward, Vector3.back), 1f);
                Assert.AreEqual(60, rig.Tick, "the frame did not tick the paused sim");

                // aim changes; movement continues unchanged
                rig.Input.AimWorld = new Vector3(1f, 0f, 0f);
                rig.Step(30);
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(rig.Motor.Yaw, 90f)), 1f, "turned to +X");
                Assert.That(rig.Motor.Position.x, Is.EqualTo(4.37f + 30f * 4.65f / 60f).Within(0.03f));
                // stop: deceleration 46 m/s² brings the velocity to 0 within 7 ticks
                rig.Input.MoveWorld = Vector3.zero;
                rig.Step(7);
                Assert.AreEqual(0f, rig.Motor.Velocity.magnitude, 1e-3f);
                Assert.AreEqual(PlayerCommittedState.Idle, rig.Core.Combatant.State);
            }
        }
    }
}
