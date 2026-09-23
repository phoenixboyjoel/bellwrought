// Bellwrought.Tests.EditMode.Bosses — SOULSLIKE_SPEC §5.3 (lane H2): "the player's knockback is discarded at
// BossHealth.cs:143. The player cannot push the boss at all, ever."
//
// The defect was one line: ApplyReaction returned on ReactionKind.None — which for a boss is EVERY hit, because
// BossHealth is hyperarmoured against every interrupt class — before it looked at the KnockbackSpec the resolver hands
// it. The two player attacks that author knockback (maul.utility 0.50 m / 0.15 s, glaive.utility 0.40 m / 0.20 s) were
// therefore ignored on every single hit for the life of the project.
//
// These tests pin (a) that the push happens at all, (b) that it has DS3's shape — a hold at full velocity then a
// linear decay, KNOCKBACK_PARAM_ST's `*_ContTime` / `*_decTime` — rather than one flat impulse, (c) that the total
// distance is exactly the authored metres, and (d) that the no-flinch rule (A4 §0) is untouched by any of it.
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("H2")]
    [Category("Boss")]
    public sealed class BossKnockbackTests
    {
        /// <summary>A planar body that can also be pushed, and that records every step it was given.</summary>
        private sealed class PushableBody : IBossBody, IBossDisplaceable
        {
            public long Tick;
            public Vector3 Position;
            public readonly System.Collections.Generic.List<float> Steps = new System.Collections.Generic.List<float>();
            public Vector3 LastDirection;

            public Vector3 SimPosition => Position;
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => Position + new Vector3(0f, 1.2f, 0f);
            public int HurtboxCount => 1;
            public long CurrentTick => Tick;
            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface, out float healthMultiplier, out float breakMultiplier)
            {
                capsule = new Capsule(Position + Vector3.up * 0.5f, Position + Vector3.up * 1.5f, 0.5f);
                zone = HurtZone.Body; surface = SurfaceFamily.Flesh; healthMultiplier = 1f; breakMultiplier = 1f;
            }
            public void GetBodyVolume(long tick, out Capsule capsule) { capsule = new Capsule(Position, Position + Vector3.up * 2f, 1.1f); }

            public bool Displace(Vector3 delta)
            {
                Position += delta;
                Steps.Add(delta.magnitude);
                if (delta.sqrMagnitude > 1e-9f) LastDirection = delta.normalized;
                return false;
            }
        }

        private sealed class Harness
        {
            public readonly BossTestData.Rig Rig = new BossTestData.Rig(3u);
            public readonly PushableBody Body = new PushableBody();
            public readonly BossHealth Health;

            public Harness()
            {
                Health = new BossHealth(Rig.Runtime, Body, Rig.Break, Rig.Machine, Rig.Id, null);
                Rig.Machine.Begin(0);
                Rig.Machine.Tick(Rig.Snapshot(0, 3f));
            }

            /// <summary>Runs the integrator from the contact tick until it stops, and returns how many ticks it moved.</summary>
            public int RunPush(long contactTick, int maxTicks = 240)
            {
                int moved = 0;
                for (long t = contactTick; t < contactTick + maxTicks; t++)
                {
                    Body.Tick = t;
                    int before = Body.Steps.Count;
                    Health.TickKnockback(t);
                    if (Body.Steps.Count > before) moved++;
                    else if (!Health.KnockbackActive) break;
                }
                return moved;
            }
        }

        /// <summary>maul.utility as authored in Data/Weapons/attacks.json: 0.50 m over 0.15 s, away from the attacker.</summary>
        private static KnockbackSpec MaulShove()
        {
            return new KnockbackSpec(0.50f, 0.15f, KnockbackDirection.AwayFromAttacker, Vector3.zero);
        }

        /// <summary>glaive.utility as authored: 0.40 m over 0.20 s, Authored (0, -1) — which is also "away".</summary>
        private static KnockbackSpec GlaiveSweep()
        {
            return new KnockbackSpec(0.40f, 0.20f, KnockbackDirection.Authored, new Vector3(0f, 0f, -1f));
        }

        private static HitContext Hit(long tick, CombatantId target)
        {
            AttackInstanceId inst = AttackInstanceId.Mint(new CombatantId(1), 1u);
            return new HitContext(tick, inst, new CombatantId(1), target, StableHash.Of("maul.utility"), 0f,
                HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade, new Vector3(0f, 1f, -1f), Vector3.back, 0);
        }

        [Test]
        public void TheAuthoredKnockbackIsNoLongerDiscarded()
        {
            Harness h = new Harness();
            Assert.IsTrue(h.Health.CanPush, "the health object must find something it can push");
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(10, h.Rig.Id));
            Assert.IsTrue(h.Health.KnockbackActive, "a hit that authors knockback must arm a push even though the reaction is None");
            Assert.AreEqual(1, h.Health.KnockbacksStarted);
            h.RunPush(10);
            Assert.Greater(h.Health.KnockbackMetresApplied, 0f, "the player must be able to push the boss");
        }

        [Test]
        public void TotalDistanceIsExactlyTheAuthoredMetres()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(10, h.Rig.Id));
            h.RunPush(10);
            Assert.AreEqual(0.50f, h.Health.KnockbackMetresApplied, 1e-3f, "no authored metre may be lost or invented");
            Assert.AreEqual(0.50f, h.Body.Position.magnitude, 1e-3f);
        }

        [Test]
        public void ItLastsExactlyTheAuthoredSeconds()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, GlaiveSweep(), Vector3.back, Hit(10, h.Rig.Id));
            int ticks = h.RunPush(10);
            Assert.AreEqual(Sim.TicksFromSeconds(0.20f), ticks, "the push must end when the authored seconds end");
            Assert.AreEqual(0.40f, h.Health.KnockbackMetresApplied, 1e-3f);
        }

        [Test]
        public void ItIsAHoldThenADecay_NotOneFlatImpulse()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, h.Rig.Id));
            int hold = h.Health.KnockbackHoldTicks;
            int decay = h.Health.KnockbackDecayTicks;
            Assert.AreEqual(9, hold + decay, "0.15 s = 9 ticks");
            Assert.AreEqual(3, hold, "hold = round(9 x 0.35), the authored hold fraction of the project's hurt clips");
            Assert.AreEqual(6, decay);

            h.RunPush(0);
            Assert.AreEqual(hold + decay, h.Body.Steps.Count);
            for (int i = 1; i < hold; i++)
                Assert.AreEqual(h.Body.Steps[0], h.Body.Steps[i], 1e-5f, "the hold must be flat at step " + i);
            for (int i = hold; i < h.Body.Steps.Count - 1; i++)
                Assert.Greater(h.Body.Steps[i], h.Body.Steps[i + 1], "the decay must fall at step " + i);
            Assert.Less(h.Body.Steps[h.Body.Steps.Count - 1], h.Body.Steps[0] * 0.5f,
                "the last step must be a fraction of the first, or this is still one flat impulse");
        }

        [Test]
        public void ThePushIsAwayFromTheContact()
        {
            Harness h = new Harness();
            // Normal points back toward the attacker; the victim goes the other way (the same convention the player
            // side uses in PlayerStateMachine.ApplyReaction).
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, h.Rig.Id));
            h.RunPush(0);
            Assert.AreEqual(1f, Vector3.Dot(h.Body.LastDirection, Vector3.forward), 1e-3f);
            Assert.AreEqual(0f, h.Body.Position.y, 1e-5f, "a knockback is planar");
        }

        [Test]
        public void AuthoredDirectionAgreesWithTheDefaultForGlaiveUtility()
        {
            Harness a = new Harness();
            a.Health.ApplyReaction(ReactionKind.None, GlaiveSweep(), Vector3.back, Hit(0, a.Rig.Id));
            a.RunPush(0);
            Harness b = new Harness();
            b.Health.ApplyReaction(ReactionKind.None, new KnockbackSpec(0.40f, 0.20f, KnockbackDirection.AwayFromAttacker, Vector3.zero), Vector3.back, Hit(0, b.Rig.Id));
            b.RunPush(0);
            Assert.AreEqual(b.Body.Position.x, a.Body.Position.x, 1e-4f);
            Assert.AreEqual(b.Body.Position.z, a.Body.Position.z, 1e-4f);
        }

        [Test]
        public void AttacksThatAuthorNoKnockbackStillPushNothing()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, KnockbackSpec.None, Vector3.back, Hit(0, h.Rig.Id));
            Assert.IsFalse(h.Health.KnockbackActive);
            h.RunPush(0);
            Assert.AreEqual(0, h.Body.Steps.Count, "only the two authored shoves may move the boss");
        }

        [Test]
        public void TheNoFlinchRuleIsUntouched()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(5, h.Rig.Id));
            Assert.AreEqual(ReactionKind.None, h.Health.LastReactionKind, "bosses still do not flinch (A4 §0)");
            Assert.AreEqual(0, h.Health.UnexpectedReactions, "and the rules-disagreement counter must stay at zero");
            Assert.AreEqual(1, h.Health.ReactionsReceived);
            Assert.AreEqual(5L, h.Health.LastReactionTick);
        }

        [Test]
        public void ADeadOrThresholdLockedBossIsNotPushed()
        {
            Harness h = new Harness();
            // Drive health down to the phase-two floor so the threshold lock engages.
            h.Health.ApplyHealthDamage(1180f - 649f, Hit(1, h.Rig.Id));
            Assert.IsTrue(h.Health.ThresholdLocked);
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(2, h.Rig.Id));
            Assert.IsFalse(h.Health.KnockbackActive, "a boss clamped at a phase floor is mid-transition, not shovable");
            h.RunPush(2);
            Assert.AreEqual(0, h.Body.Steps.Count);
        }

        [Test]
        public void ASecondShoveReplacesTheFirst_AndNeitherIsLost()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, h.Rig.Id));
            for (long t = 0; t < 4; t++) { h.Body.Tick = t; h.Health.TickKnockback(t); }
            float first = h.Health.KnockbackMetresApplied;
            Assert.Greater(first, 0f);
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(4, h.Rig.Id));
            Assert.AreEqual(2, h.Health.KnockbacksStarted);
            h.RunPush(4);
            Assert.AreEqual(first + 0.50f, h.Health.KnockbackMetresApplied, 1e-3f,
                "the second shove must deliver its whole authored distance on top of what the first had already spent");
        }

        [Test]
        public void TickKnockbackIsIdempotentInsideATick()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, h.Rig.Id));
            h.Health.TickKnockback(0);
            h.Health.TickKnockback(0);
            h.Health.TickKnockback(0);
            Assert.AreEqual(1, h.Body.Steps.Count, "a repeated call inside one tick must not push three times");
        }

        [Test]
        public void ResetClearsTheLivePush()
        {
            Harness h = new Harness();
            h.Health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, h.Rig.Id));
            h.Health.Reset();
            Assert.IsFalse(h.Health.KnockbackActive, "a retry-in-place must not resume a push from the last attempt");
            Assert.AreEqual(0f, h.Health.KnockbackMetresApplied, 1e-6f);
            h.RunPush(0);
            Assert.AreEqual(0, h.Body.Steps.Count);
        }

        [Test]
        public void APoseOnlyBodyIsRefusedRatherThanCrashing()
        {
            BossTestData.Rig rig = new BossTestData.Rig(4u);
            BossHealth health = new BossHealth(rig.Runtime, new BossTestData.FakeBody(), rig.Break, rig.Machine, rig.Id, null);
            rig.Machine.Begin(0);
            rig.Machine.Tick(rig.Snapshot(0, 3f));
            Assert.IsFalse(health.CanPush);
            health.ApplyReaction(ReactionKind.None, MaulShove(), Vector3.back, Hit(0, rig.Id));
            health.TickKnockback(0);
            Assert.AreEqual(0f, health.KnockbackMetresApplied, 1e-6f);
        }
    }
}
