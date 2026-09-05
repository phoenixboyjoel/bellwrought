// QA_MATRIX E06 (GuardAngleTests) + A3 EM_Guard_Angle: the 125° frontal arc (±62.5°) measured from the guardian's facing to
// the attacker's origin; 62° guards, 63° and 180° land.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class GuardAngleTests
    {
        [Test]
        public void FrontalArc125_RearBypasses()
        {
            EM_Guard_Angle();
        }

        [Test]
        public void EM_Guard_Angle()
        {
            int guarded, landed; float health;
            HitFrom(62f, out guarded, out landed, out health);
            Assert.AreEqual(1, guarded, "62° is inside the 125° arc");
            Assert.AreEqual(0, landed);
            Assert.AreEqual(100f - 4.8f, health, 1e-3f, "guarded: 20% residual of 24");

            HitFrom(-62f, out guarded, out landed, out health);
            Assert.AreEqual(1, guarded, "the arc is symmetric");

            HitFrom(63f, out guarded, out landed, out health);
            Assert.AreEqual(0, guarded, "63° is outside the arc");
            Assert.AreEqual(1, landed);
            Assert.AreEqual(76f, health, 1e-3f, "full 24 damage");

            HitFrom(180f, out guarded, out landed, out health);
            Assert.AreEqual(0, guarded, "rear hits bypass the guard");
            Assert.AreEqual(1, landed);
            Assert.AreEqual(76f, health, 1e-3f);
        }

        /// <summary>Guarding player at the origin facing +Z; attacker 2 m away at <paramref name="angleDeg"/> from +Z, facing the player; contact at tick 13 (outside the perfect window from the press at tick 1).</summary>
        private static void HitFrom(float angleDeg, out int guarded, out int landed, out float health)
        {
            using (CombatHarness h = new CombatHarness())
            {
                float r = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(2f * Mathf.Sin(r), 0f, 2f * Mathf.Cos(r));
                ScriptedAttacker boss = h.AddAttacker(pos, CapsuleMath.WrapDegrees(angleDeg + 180f));
                AttackDefinition bite = h.MakeBossAttack("test.angle", 24f, 20f, DeflectableBy.PerfectGuard, InterruptClass.Light, 0.20f, 0.30f, 0.6f, TestAttacks.Cover);
                h.Input.Press(PlayerAction.Guard, 1);
                boss.BeginAttack(bite, 1);
                h.Step(40);
                Assert.AreEqual(1, h.Events.Contacts.Count, "exactly one contact at " + angleDeg + "°");
                guarded = h.Events.Guarded.Count;
                landed = h.Events.Landed.Count;
                health = h.Resources.Health;
            }
        }
    }
}
