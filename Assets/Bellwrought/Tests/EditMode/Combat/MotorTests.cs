// QA_MATRIX E29 (MotorTests) + A3 EM_Motor_*: pushing diagonally into a corner settles without jitter and never inside
// ArenaSolid; a boss body push between wall and boss resolves along the wall tangent, never through the wall.
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class MotorTests
    {
        [Test]
        public void WallSlideNoJitter_SoftBodyNeverIntoWall()
        {
            EM_Motor_WallSlideNoJitter();
            EM_Motor_SoftBodyPushNeverIntoWall();
        }

        [Test]
        public void EM_Motor_WallSlideNoJitter()
        {
            using (CombatHarness h = new CombatHarness(WeaponId.VigilBlade, true))
            {
                float radius = h.Motor.Radius;
                h.Motor.Teleport(new Vector3(8f, 0f, 8f), 45f);
                h.Input.MoveWorld = new Vector3(1f, 0f, 1f).normalized;
                h.Step(100);
                Vector3 settled = h.Motor.Position;
                Assert.Greater(settled.x, 9.55f, "reached the corner");
                Assert.Greater(settled.z, 9.55f);
                float maxDeviation = 0f;
                for (int i = 0; i < 500; i++)
                {
                    h.Step();
                    Vector3 p = h.Motor.Position;
                    float d = (p - settled).magnitude;
                    if (d > maxDeviation) maxDeviation = d;
                    Assert.LessOrEqual(p.x + radius, 10f + 1e-4f, "never inside the +X wall at tick " + h.Tick);
                    Assert.LessOrEqual(p.z + radius, 10f + 1e-4f, "never inside the +Z wall at tick " + h.Tick);
                }
                Assert.Less(maxDeviation, 0.001f, "position variance after settle < 1 mm (no corner jitter)");
                Assert.AreEqual(0f, h.Motor.Position.y, 1e-6f, "planar");
            }
            // sliding along a single wall keeps the tangential speed
            using (CombatHarness h = new CombatHarness(WeaponId.VigilBlade, true))
            {
                h.Motor.Teleport(new Vector3(9.5f, 0f, 0f), 0f);
                h.Input.MoveWorld = new Vector3(1f, 0f, 1f).normalized;
                h.Step(120);
                Assert.LessOrEqual(h.Motor.Position.x + h.Motor.Radius, 10f + 1e-4f);
                Assert.Greater(h.Motor.Position.z, 4.0f, "the +Z component of the push slides along the +X wall");
            }
        }

        [Test]
        public void EM_Motor_SoftBodyPushNeverIntoWall()
        {
            using (CombatHarness h = new CombatHarness(WeaponId.VigilBlade, true))
            {
                DummyTarget boss = h.AddDummy(new Vector3(9.0f, 0f, 0f), 180f, true);
                boss.BodyRadius = 0.6f;
                float radius = h.Motor.Radius;
                float reach = boss.BodyRadius + radius;
                h.Motor.Teleport(new Vector3(9.5f, 0f, 0f), 0f); // 0.5 m from the boss centre, 0.5 m from the wall face
                bool resolved = false;
                int resolvedAt = -1;
                for (int i = 0; i < 120; i++)
                {
                    h.Step();
                    Vector3 p = h.Motor.Position;
                    Assert.LessOrEqual(p.x + radius, 10f + 1e-4f, "never inside ArenaSolid at tick " + h.Tick);
                    Vector3 d = p - boss.SimPosition; d.y = 0f;
                    if (d.magnitude >= reach - 1e-3f) { resolved = true; resolvedAt = i + 1; break; }
                }
                Assert.IsTrue(resolved, "the overlap resolves along the wall tangent");
                Assert.Less(resolvedAt, 60, "well before the 0.5 s BodyOverlapPersisting report");
                Assert.AreEqual(0, h.Events.Overlaps.Count);
                Assert.Less(h.Motor.Position.z, -0.5f, "pushed along −Z (the wall tangent), not through +X");
            }
        }
    }
}
