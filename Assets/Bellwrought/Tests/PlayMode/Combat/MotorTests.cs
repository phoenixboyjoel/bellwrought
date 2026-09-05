// QA_MATRIX P38 (MotorTests.BossBodyNeverTraps) + A3 PM_Motor_BossBodyNeverTraps: a boss body pressed into a cornered player
// for 120 ticks through the real driver — the player is never inside ArenaSolid and BodyOverlapPersisting is emitted by
// 0.5 s of overlap (and the boss-side IBodyOverlapResolver is told). Hit-stop / focus-loss halves of P38 belong to Core
// (B1) and Presentation (B6).
using System.Collections;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class MotorTests
    {
        [UnityTest]
        public IEnumerator BossBodyNeverTraps()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Motor_BossBodyNeverTraps()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig(WeaponId.VigilBlade, true))
            {
                yield return null;
                float r = rig.Motor.Radius;
                rig.Motor.Teleport(new Vector3(9.4f, 0f, 9.4f), 225f);
                DummyTarget boss = rig.AddDummy(new Vector3(8.3f, 0f, 8.3f), 45f, true);
                boss.BodyRadius = 0.6f;
                float reach = boss.BodyRadius + r;
                // the boss body advances into the cornered player at the push speed so the overlap can never be shed
                rig.AddBossStep(tick =>
                {
                    Vector3 to = rig.Motor.Position - boss.SimPosition;
                    to.y = 0f;
                    float d = to.magnitude;
                    if (d > 0.3f) boss.SimPosition += to / d * 0.10f;
                });
                long firstOverlap = -1;
                int overlappingTicks = 0;
                for (int i = 0; i < 120; i++)
                {
                    rig.Step();
                    Vector3 p = rig.Motor.Position;
                    Assert.LessOrEqual(p.x + r, 10f + 1e-4f, "never inside the +X wall at tick " + rig.Tick);
                    Assert.LessOrEqual(p.z + r, 10f + 1e-4f, "never inside the +Z wall at tick " + rig.Tick);
                    Assert.GreaterOrEqual(p.x - r, -10f - 1e-4f);
                    Assert.GreaterOrEqual(p.z - r, -10f - 1e-4f);
                    Vector3 d = p - boss.SimPosition; d.y = 0f;
                    if (d.magnitude < reach - 1e-4f) overlappingTicks++;
                    if (firstOverlap < 0 && rig.Motor.OverlapSince >= 0) firstOverlap = rig.Motor.OverlapSince;
                }
                Assert.GreaterOrEqual(firstOverlap, 0, "the boss reached the player");
                Assert.GreaterOrEqual(overlappingTicks, 30, "the overlap persisted (the boss keeps pressing)");
                Assert.GreaterOrEqual(rig.Events.Overlaps.Count, 1, "BodyOverlapPersisting emitted");
                Assert.LessOrEqual(rig.Events.Overlaps[0].Tick, firstOverlap + 31, "reported by 0.5 s of overlap");
                Assert.AreEqual(boss.Id, rig.Events.Overlaps[0].Boss);
                Assert.AreEqual(rig.Core.Id, rig.Events.Overlaps[0].Player);
                Assert.GreaterOrEqual(rig.Events.Overlaps[0].Seconds, 0.5f - 1e-3f);
                Assert.GreaterOrEqual(boss.OverlapReports, 1, "the boss side is told to leave (IBodyOverlapResolver)");
                Assert.AreEqual(PlayerCommittedState.Idle, rig.Core.Combatant.State, "pushed, not hurt");
            }
        }
    }
}
