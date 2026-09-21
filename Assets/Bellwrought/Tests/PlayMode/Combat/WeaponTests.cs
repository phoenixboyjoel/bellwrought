// QA_MATRIX P05 (WeaponTests.EachWeaponEquips) + A3 PM_Weapon_EachEquips: Vigil / Maul / Glaive equip through the controller:
// the WeaponDefinition is bound, every core move and art part resolves, the capsule chain length matches the socket
// pairs (2 / 2 / 3), the motor carries the weapon multipliers, the resolver knows every definition, and a light with each
// weapon runs that weapon's own definition. (Animator controller swapping needs B4's clips; see the B2 report.)
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Combat;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class WeaponTests
    {
        [UnityTest]
        public IEnumerator EachWeaponEquips()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        [UnityTest]
        public IEnumerator PM_Weapon_EachEquips()
        {
            IEnumerator body = Body();
            while (body.MoveNext()) yield return body.Current;
        }

        private static IEnumerator Body()
        {
            using (CombatLabRig rig = new CombatLabRig())
            {
                yield return null;
                WeaponId[] ids = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };
                int[] artParts = { 3, 2, 3 };
                int[] chainLengths = { 2, 2, 3 };
                int[] totals = { 11, 10, 11 };
                float[] moveSpeed = { 1.00f, 0.88f, 1.08f };   // Wave F (F-3 motion half): was 1.00 / 0.96 / 1.03, under the perception threshold
                for (int i = 0; i < ids.Length; i++)
                {
                    Assert.IsTrue(rig.Controller.EquipWeapon(i), ids[i] + " equips from Locomotion");
                    WeaponDefinition w = rig.Core.Weapon;
                    Assert.IsNotNull(w);
                    Assert.AreEqual(ids[i], w.WeaponId);
                    Assert.IsNotNull(w.Light1, ids[i] + " light1");
                    Assert.IsNotNull(w.Light2, ids[i] + " light2");
                    Assert.IsNotNull(w.Light3, ids[i] + " light3");
                    Assert.IsNotNull(w.Heavy, ids[i] + " heavy");
                    Assert.IsNotNull(w.Charged, ids[i] + " charged");
                    Assert.IsNotNull(w.DodgeAttack, ids[i] + " dodge attack");
                    Assert.IsNotNull(w.GuardCounter, ids[i] + " guard counter");
                    Assert.IsNotNull(w.Utility, ids[i] + " utility");
                    Assert.AreEqual(artParts[i], w.ArtPartCount, ids[i] + " art parts");
                    for (int a = 0; a < w.ArtPartCount; a++) Assert.IsNotNull(w.ArtPart(a), ids[i] + " art part " + a);
                    Assert.AreEqual(chainLengths[i], w.ChainLength, ids[i] + " capsule chain (socket pairs)");
                    Assert.AreSame(w, rig.Motor.Weapon, "motor carries the weapon");
                    Assert.AreEqual(moveSpeed[i], rig.Motor.MoveSpeedMultiplier, 1e-5f);
                    Assert.AreEqual(w.BreakMultiplier, rig.Core.Combatant.BreakMultiplier, 1e-5f);
                    Assert.AreEqual(w.GuardStability, rig.Core.Combatant.GuardStability, 1e-5f);
                    List<AttackDefinition> all = new List<AttackDefinition>();
                    Assert.AreEqual(totals[i], w.CollectAttacks(all), ids[i] + " definitions");
                    for (int d = 0; d < all.Count; d++)
                    {
                        AttackDefinition found;
                        Assert.IsTrue(rig.Resolver.TryGetAttack(all[d].IdHash, out found), all[d].Id + " registered with the resolver");
                        Assert.AreSame(all[d], found);
                        Assert.AreEqual(ids[i], all[d].Weapon);
                        Assert.IsFalse(all[d].ActiveWindowCount > 0 && all[d].HitShapes.IsEmpty, all[d].Id + " has a hit shape track");
                    }
                    // a light with this weapon runs this weapon's definition and returns to Locomotion at its recoveryEnd
                    long t = rig.Tick + 1;
                    rig.Input.Press(PlayerAction.Light, t);
                    rig.Step(1);
                    Assert.AreEqual(PlayerState.Light1, rig.State.State);
                    Assert.AreSame(w.Light1, rig.State.Attack);
                    Assert.AreSame(w.Light1, rig.Core.Combatant.ActiveDefinition);
                    rig.Step(w.Light1.Ticks.RecoveryEnd);
                    Assert.AreEqual(PlayerState.Locomotion, rig.State.State, ids[i] + " light1 ends at recoveryEnd");
                    Assert.IsNull(rig.Core.Combatant.ActiveDefinition);
                }
                // weapons never change mid-fight: refused during an attack
                rig.Input.Press(PlayerAction.Light, rig.Tick + 1);
                rig.Step(1);
                Assert.AreEqual(PlayerState.Light1, rig.State.State);
                Assert.IsFalse(rig.Controller.EquipWeapon(0), "no weapon change inside an attack");
                Assert.AreEqual(WeaponId.ThornGlaive, rig.Core.Weapon.WeaponId);
                Assert.IsFalse(rig.Controller.EquipWeapon(5), "out of range");
            }
        }
    }
}
