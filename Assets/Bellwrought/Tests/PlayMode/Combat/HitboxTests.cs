// QA_MATRIX P07 (HitboxTests.HitboxDamagesOnce) + P08 (HitboxTests.WallBlocksMeleeSweep) + A3 PM_Hitbox_DamagesOnce,
// PM_Wall_BlocksMeleeSweep, PM_Attack_NoDriftThroughWall — through the real driver: Reaper's Arc over a 3-hurtbox dummy damages
// once (−46, no weapon multiplier on health); a dummy 0.3 m behind an ArenaSolid wall is never hit by the Glaive thrust,
// behind ArenaLow it is; the Harvest Line chain into a wall stops within the 0.02 m skin.
using System.Collections;
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class HitboxTests
    {
        [UnityTest]
        public IEnumerator HitboxDamagesOnce()
        {
            IEnumerator body = DamagesOnce();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Hitbox_DamagesOnce()
        {
            IEnumerator body = DamagesOnce();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator DamagesOnce()
        {
            using (CombatLabRig rig = new CombatLabRig(WeaponId.ThornGlaive))
            {
                yield return null;
                DummyTarget dummy = rig.AddDummy(new Vector3(0f, 0f, 1.6f), 180f, false);
                dummy.AddHurtbox(new Vector3(-0.3f, 1.0f, 0f), new Vector3(-0.3f, 1.4f, 0f), 0.25f, HurtZone.Shoulder, SurfaceFamily.Iron);
                dummy.AddHurtbox(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1.4f, 0f), 0.30f, HurtZone.Body, SurfaceFamily.Flesh);
                dummy.AddHurtbox(new Vector3(0.3f, 1.0f, 0f), new Vector3(0.3f, 1.4f, 0f), 0.25f, HurtZone.Shoulder, SurfaceFamily.Iron);
                rig.Input.Press(PlayerAction.Heavy, 1);
                rig.Input.Release(PlayerAction.Heavy, 2);
                rig.Step(80);
                Assert.IsTrue(rig.Events.EnteredState(PlayerState.HeavyActive), "Reaper's Arc ran");
                Assert.AreEqual(1, rig.Events.Landed.Count, "three hurtboxes, one instance: one HitLanded");
                Assert.AreEqual(1, dummy.HealthDamageCalls);
                AttackDefinition heavy;
                Assert.IsTrue(rig.Resolver.TryGetAttack(AttackIdHash.Of("glaive.heavy"), out heavy), "glaive.heavy registered");
                float bandDmg, bandBrk;
                heavy.ContactBands.Scale(dummy.LastContext.Band, out bandDmg, out bandBrk);
                Assert.AreEqual(46f * bandDmg, dummy.LastHealthDamage, 1e-3f, "health = catalog damage x contact band (" + dummy.LastContext.Band + "); no weapon multiplier");
                Assert.AreEqual(1000f - 46f * bandDmg, dummy.Health, 1e-3f);
                Assert.AreEqual(48f * 0.90f * bandBrk, dummy.LastBreakDamage, 1e-3f, "Break carries the Glaive 0.90 multiplier x contact band");
                Assert.AreEqual(1, rig.Detection.RequestsEmitted, "one request per target per instance");
                Assert.AreEqual(1, rig.Events.HitboxOn.Count);
                Assert.AreEqual(1, rig.Events.HitboxOff.Count);
                Assert.AreEqual(rig.Catalog.Find("glaive.heavy").IdHash, rig.Events.Landed[0].AttackIdHash);
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);
            }
        }

        [UnityTest]
        public IEnumerator WallBlocksMeleeSweep()
        {
            IEnumerator body = WallBlocks();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Wall_BlocksMeleeSweep()
        {
            IEnumerator body = WallBlocks();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator WallBlocks()
        {
            using (CombatLabRig rig = new CombatLabRig(WeaponId.ThornGlaive))
            {
                yield return null;
                rig.Query.AddWall(-3f, 3f, 1.0f, 1.2f, PlanarFakeWorldQuery.SolidMask); // thick wall; the dummy stands 0.3 m behind it
                DummyTarget dummy = rig.AddDummy(new Vector3(0f, 0f, 1.5f), 180f, true);
                rig.Input.Press(PlayerAction.Light, 1);
                rig.Step(40);
                Assert.IsTrue(rig.Events.EnteredState(PlayerState.Light1));
                Assert.AreEqual(0, rig.Events.Landed.Count, "no HitLanded through ArenaSolid");
                Assert.AreEqual(0, dummy.HealthDamageCalls);
                Assert.GreaterOrEqual(rig.Events.Contacts.Count + rig.Events.Rejected.Count, 1, "the thrust reached the dummy geometrically");
                bool wallReject = false;
                for (int i = 0; i < rig.Events.Rejected.Count; i++) if (rig.Events.Rejected[i].Reason == DamageReason.Wall) wallReject = true;
                Assert.IsTrue(wallReject, "rejected with DamageReason.Wall");
                Assert.LessOrEqual(rig.Motor.Position.z + rig.Motor.Radius, 1.0f, "the motor never crosses the wall either");
            }
            using (CombatLabRig rig = new CombatLabRig(WeaponId.ThornGlaive))
            {
                yield return null;
                rig.Query.AddWall(-3f, 3f, 1.0f, 1.2f, PlanarFakeWorldQuery.LowMask); // low perimeter: blocks movement, attacks pass over
                DummyTarget dummy = rig.AddDummy(new Vector3(0f, 0f, 1.5f), 180f, true);
                rig.Input.Press(PlayerAction.Light, 1);
                rig.Step(40);
                Assert.AreEqual(1, rig.Events.Landed.Count, "ArenaLow does not block attacks");
                Assert.AreEqual(1, dummy.HealthDamageCalls);
                Assert.LessOrEqual(rig.Motor.Position.z + rig.Motor.Radius, 1.0f, "ArenaLow still blocks movement");
            }
        }

        [UnityTest]
        public IEnumerator PM_Attack_NoDriftThroughWall()
        {
            using (CombatLabRig rig = new CombatLabRig(WeaponId.ThornGlaive))
            {
                yield return null;
                rig.Query.AddWall(-3f, 3f, 1.2f, 1.4f, PlanarFakeWorldQuery.SolidMask);
                WeaponDefinition w = rig.Core.Weapon;
                float skin = rig.Catalog.Player.SkinMetres;
                float radius = rig.Motor.Radius;
                long t = 1;
                rig.Input.Press(PlayerAction.Light, t);
                rig.Input.Press(PlayerAction.Light, t + w.Light1.Ticks.ComboStart - 2);
                rig.Input.Press(PlayerAction.Light, t + w.Light1.Ticks.ComboStart + w.Light2.Ticks.ComboStart - 2);
                float maxZ = float.MinValue;
                for (int i = 0; i < 110; i++)
                {
                    rig.Step();
                    if (rig.Motor.Position.z > maxZ) maxZ = rig.Motor.Position.z;
                    Assert.LessOrEqual(rig.Motor.Position.z + radius, 1.2f + 1e-4f, "never inside ArenaSolid at tick " + rig.Tick);
                }
                Assert.IsTrue(rig.Events.EnteredState(PlayerState.Light3), "Harvest Line ran");
                Assert.AreEqual(PlayerState.Locomotion, rig.State.State);
                float wanted = w.Light1.Motion.forwardMetres + w.Light2.Motion.forwardMetres + w.Light3.Motion.forwardMetres;
                Assert.Greater(wanted, 1.2f - radius, "the authored displacement would have crossed the wall (" + wanted + " m)");
                // The sweep stops at contact minus skin; sub-skin authored steps may then creep inside the skin band (never into the wall).
                Assert.GreaterOrEqual(maxZ + radius, 1.2f - skin - 0.005f, "reached the wall (within the skin band)");
                Assert.LessOrEqual(maxZ + radius, 1.2f + 1e-4f, "never inside the wall");
                Assert.AreEqual(0f, rig.Motor.Position.x, 1e-3f, "no lateral drift");
            }
        }
    }
}
