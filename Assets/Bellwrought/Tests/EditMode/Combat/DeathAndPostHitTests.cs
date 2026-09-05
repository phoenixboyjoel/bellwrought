// QA_MATRIX E31 (DeathAndPostHitTests) + A3 EM_Death_SingleLethalEvent / EM_PostHit_Protection / EM_Hyperarmor_DamageWithoutReaction:
// one Died for two lethal requests in one tick (second Ignored(Dead)), buffers and hitboxes cancelled, DeathScreenRequested
// at +1.20 s; 0.48 s post-hit protection (+28 ignored, +29 lands, pierce lands at +5); hyperarmor = damage without reaction.
using Bellwrought.Combat;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class DeathAndPostHitTests
    {
        [Test]
        public void EM_Death_SingleLethalEvent()
        {
            using (CombatHarness h = new CombatHarness())
            {
                h.Resources.SetPools(10f, 100f, 40f, 3, 0);
                ScriptedAttacker a = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                ScriptedAttacker b = h.AddAttacker(new Vector3(2f, 0f, 0f), 270f);
                AttackDefinition big = h.MakeBossAttack("test.lethal", 30f, 0f, DeflectableBy.None, InterruptClass.Heavy, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                h.Input.Press(PlayerAction.Light, 1);   // an active attack whose hitbox must close
                h.Input.Press(PlayerAction.Heavy, 2);   // a buffered press that must be dropped
                h.Input.Release(PlayerAction.Heavy, 3);
                h.Step(2);
                Assert.IsNotNull(h.Player.Combatant.ActiveDefinition, "Light1 is running");
                Assert.IsTrue(h.Player.Buffer.Has(PlayerAction.Heavy));
                HitRequest r1 = h.RequestOnPlayer(a, big, 1);
                HitRequest r2 = h.RequestOnPlayer(b, big, 1);
                Assert.AreEqual(HitOutcome.Lethal, h.Resolver.Resolve(in r1, big, 0));
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in r2, big, 0), "second lethal request in the same tick is ignored");
                h.Bus.Flush();
                Assert.AreEqual(1, h.Events.Died.Count, "exactly one Died");
                Assert.AreEqual(h.Player.Id, h.Events.Died[0].Victim);
                Assert.AreEqual(a.Id, h.Events.Died[0].Killer);
                Assert.AreEqual(big.IdHash, h.Events.Died[0].AttackIdHash);
                Assert.AreEqual(1, h.Events.Rejected.Count);
                Assert.AreEqual(DamageReason.Dead, h.Events.Rejected[0].Reason);
                Assert.AreEqual(1, h.Events.Landed.Count);
                Assert.AreEqual(PlayerState.Death, h.State.State);
                Assert.IsTrue(h.Player.Combatant.IsDead);
                Assert.AreEqual(0f, h.Resources.Health);
                Assert.AreEqual(0, h.Player.Buffer.Count, "buffers cleared");
                Assert.IsNull(h.Player.Combatant.ActiveDefinition, "active hitbox cancelled");
                Assert.AreEqual(0f, h.Resources.Toll, "Toll resets on death");
                Assert.AreEqual(1, h.Resolver.Deaths);
                long deathTick = h.Tick;
                // nothing lands on a dead player; the death screen request comes at +1.20 s = 72 ticks
                h.Step(71);
                HitRequest r3 = h.RequestOnPlayer(a, big, 2);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in r3, big, 0));
                Assert.AreEqual(0, h.Events.DeathScreen.Count);
                h.Step(1);
                Assert.AreEqual(1, h.Events.DeathScreen.Count);
                Assert.AreEqual(deathTick + 72, h.Events.DeathScreen[0].Tick);
                Assert.AreEqual(big.IdHash, h.Events.DeathScreen[0].CauseAttackIdHash);
                Assert.AreEqual(PlayerState.Death, h.State.State, "death is terminal until a reset");
                Assert.AreEqual(1, h.Events.Died.Count);
            }
        }

        [Test]
        public void EM_PostHit_Protection()
        {
            using (CombatHarness h = new CombatHarness())
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition hit = h.MakeBossAttack("test.hit", 10f, 0f, DeflectableBy.None, InterruptClass.Light, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                AttackDefinition pierce = TestAttacks.Boss("test.pierce", 10f, 0f, DeflectableBy.None, InterruptClass.Light, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false, 24f, 0f, true);
                h.Resolver.RegisterAttack(pierce);
                h.Step(1);
                long t = h.Tick;
                HitRequest first = h.RequestOnPlayer(boss, hit, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in first, hit, 0));
                Assert.AreEqual(90f, h.Resources.Health, 1e-3f);
                Assert.IsTrue(h.Resolver.IsPostHitProtected(h.Player.Id, t + 28));
                Assert.IsFalse(h.Resolver.IsPostHitProtected(h.Player.Id, t + 29));
                h.Step(28);
                HitRequest early = h.RequestOnPlayer(boss, hit, 2);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in early, hit, 0), "+28 ticks: inside the 0.48 s protection");
                h.Bus.Flush();
                Assert.AreEqual(DamageReason.PostHitProtection, h.Events.Rejected[0].Reason);
                Assert.AreEqual(90f, h.Resources.Health, 1e-3f);
                h.Step(1);
                HitRequest late = h.RequestOnPlayer(boss, hit, 3);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in late, hit, 0), "+29 ticks: protection over");
                Assert.AreEqual(80f, h.Resources.Health, 1e-3f);
                h.Step(5);
                HitRequest piercing = h.RequestOnPlayer(boss, pierce, 4);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in piercing, pierce, 0), "piercesPostHitProtection lands at +5");
                Assert.AreEqual(70f, h.Resources.Health, 1e-3f);
                HitRequest blocked = h.RequestOnPlayer(boss, hit, 5);
                Assert.AreEqual(HitOutcome.Ignored, h.Resolver.Resolve(in blocked, hit, 0), "an ordinary hit right after is still protected");
            }
        }

        [Test]
        public void EM_Hyperarmor_DamageWithoutReaction()
        {
            // Burial Stroke wind-up carries hyperarmor vs Light+Medium from 0.40 to 0.73 s
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition medium = h.MakeBossAttack("test.med", 10f, 0f, DeflectableBy.None, InterruptClass.Medium, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Step(31); // heavy local 30 = 0.50 s, inside the armor window, before the branch tick (34)
                Assert.AreEqual(PlayerState.HeavyWindup, h.State.State);
                Assert.IsTrue(h.Player.Combatant.HasHyperarmorAgainst(InterruptClass.Medium, h.Tick));
                Assert.IsFalse(h.Player.Combatant.HasHyperarmorAgainst(InterruptClass.Heavy, h.Tick));
                HitRequest req = h.RequestOnPlayer(boss, medium, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, medium, 0));
                h.Bus.Flush();
                Assert.AreEqual(90f, h.Resources.Health, 1e-3f, "damage still applies");
                Assert.AreEqual(ReactionKind.None, h.Events.Landed[0].Reaction, "no reaction under hyperarmor");
                Assert.AreEqual(PlayerState.HeavyWindup, h.State.State, "state unchanged");
                h.Step(30);
                Assert.IsTrue(h.Events.EnteredState(PlayerState.HeavyActive), "the heavy carries on");
            }
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition heavy = h.MakeBossAttack("test.heavy", 10f, 0f, DeflectableBy.None, InterruptClass.Heavy, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Step(31);
                HitRequest req = h.RequestOnPlayer(boss, heavy, 1);
                Assert.AreEqual(HitOutcome.HitLanded, h.Resolver.Resolve(in req, heavy, 0));
                h.Bus.Flush();
                Assert.AreEqual(ReactionKind.HeavyStagger, h.Events.Landed[0].Reaction, "Heavy class is not resisted");
                Assert.AreEqual(PlayerState.HurtHeavy, h.State.State);
                Assert.IsNull(h.Player.Combatant.ActiveDefinition, "the heavy was interrupted");
            }
            // outside the armor window (0.20 s) a Medium hit interrupts
            using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul))
            {
                ScriptedAttacker boss = h.AddAttacker(new Vector3(0f, 0f, 2f), 180f);
                AttackDefinition medium = h.MakeBossAttack("test.med", 10f, 0f, DeflectableBy.None, InterruptClass.Medium, 0.1f, 0.2f, 0.5f, TestAttacks.Cover, false);
                h.Input.Press(PlayerAction.Heavy, 1);
                h.Input.Release(PlayerAction.Heavy, 2);
                h.Step(13); // local 12 = 0.20 s
                HitRequest req = h.RequestOnPlayer(boss, medium, 1);
                h.Resolver.Resolve(in req, medium, 0);
                Assert.AreEqual(PlayerState.HurtHeavy, h.State.State, "Medium → HeavyStagger outside the window");
            }
        }
    }
}
