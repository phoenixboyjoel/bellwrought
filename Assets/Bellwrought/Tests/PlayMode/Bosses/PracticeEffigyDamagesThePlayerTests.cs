// Bellwrought.Tests.PlayMode.Bosses — Wave D, D-6. The hub's Practice Effigy is the first thing a player touches, and
// Docs/PLAYING.md says its swings "can be guarded, perfect guarded and dodged". None of that was true before this wave:
// the effigy exposed its capsule through IActiveHitShapeSource, which HitDetection never read, so the swing published a
// telegraph and a hitbox and then passed through the player without a HitRequest ever existing.
//
// The rig is the real kernel and the real PlayerController (CombatLabRig) with a real PracticeEffigy beside them.
using System.Collections;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using Bellwrought.Tests.PlayMode.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class PracticeEffigyDamagesThePlayerTests
    {
        /// <summary>The effigy stands here, facing the player at the origin; inside chest + bodyRadius..bodyRadius+reach.</summary>
        private static readonly Vector3 EffigyPosition = new Vector3(0f, 0f, 1.5f);

        [UnityTest]
        public IEnumerator EffigySwing_DamagesThePlayer()
        {
            using (EffigyRig rig = new EffigyRig())
            {
                yield return null;
                Assert.AreEqual(100f, rig.Lab.Resources.Health, 1e-3f);
                Assert.IsInstanceOf<IAttackTrackSource>(rig.Effigy, "the effigy is the attacker HitDetection can sweep");

                rig.SwingOnce();

                Assert.AreEqual(1, rig.Lab.Events.Landed.Count, "the effigy swung and the player was never hit");
                Assert.AreEqual(rig.Definition.swingDamage, rig.Lab.Events.Landed[0].HealthDamage, 1e-3f, "the authored swing damage landed");
                Assert.AreEqual(100f - rig.Definition.swingDamage, rig.Lab.Resources.Health, 1e-3f);
                Assert.AreEqual(rig.Effigy.Id, rig.Lab.Events.Landed[0].Attacker);
                Assert.AreEqual(1, rig.Lab.Events.HitboxOn.Count, "HitDetection announced the swept hitbox");
                Assert.AreEqual(1, rig.Lab.Events.HitboxOff.Count, "and closed it exactly once");
                TestContext.Out.WriteLine("EVIDENCE effigy.p1.swing landed: health 100 -> " + rig.Lab.Resources.Health
                    + " (-" + rig.Lab.Events.Landed[0].HealthDamage + ") at tick " + rig.Lab.Events.Landed[0].Tick);
            }
        }

        [UnityTest]
        public IEnumerator EffigySwing_IsGuardable()
        {
            using (EffigyRig rig = new EffigyRig())
            {
                yield return null;
                rig.Lab.Input.Press(PlayerAction.Guard, rig.Lab.Tick + 1);
                rig.Lab.Step(4);
                Assert.IsTrue(rig.Lab.Core.Combatant.IsGuarding);

                rig.SwingOnce();

                Assert.AreEqual(1, rig.Lab.Events.Guarded.Count, "PLAYING.md promises the swing can be guarded");
                Assert.AreEqual(0, rig.Lab.Events.Landed.Count);
                Assert.AreEqual(rig.Definition.swingDamage * 0.2f, rig.Lab.Events.Guarded[0].HealthDamage, 1e-3f, "20% residual");
                Assert.AreEqual(rig.Definition.swingGuardPressure, rig.Lab.Events.Guarded[0].StaminaDamage, 1e-3f, "flat guard pressure");
            }
        }

        private sealed class EffigyRig : System.IDisposable
        {
            public readonly CombatLabRig Lab;
            public readonly PracticeEffigy Effigy;
            public readonly PracticeEffigyDefinition Definition;
            private readonly GameObject _effigyGo;

            public EffigyRig()
            {
                Lab = new CombatLabRig();
                Definition = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
                _effigyGo = new GameObject("PracticeEffigy");
                _effigyGo.SetActive(false);
                _effigyGo.transform.SetPositionAndRotation(EffigyPosition, Quaternion.Euler(0f, 180f, 0f));
                Effigy = _effigyGo.AddComponent<PracticeEffigy>();
                Effigy.SetDefinition(Definition, 2);
                _effigyGo.SetActive(true);
                Effigy.Bind(Lab.Driver);
                Lab.World.Register(Effigy);
                Lab.Events.Clear();
            }

            /// <summary>Queue one swing and step through its tell and active window (plus the 2-tick deferral).</summary>
            public void SwingOnce()
            {
                Effigy.ForceAttack(PracticeEffigyDefinition.SwingAttackId);
                int tell = Sim.TicksFromSeconds(Definition.swingTellSeconds);
                int active = Sim.TicksFromSeconds(Definition.swingActiveSeconds);
                Lab.Step(tell + active + 12);
            }

            public void Dispose()
            {
                Object.DestroyImmediate(_effigyGo);
                Lab.Dispose();
                Object.DestroyImmediate(Definition);
            }
        }
    }
}
