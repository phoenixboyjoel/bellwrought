// Bellwrought.Tests.EditMode.Combat — Wave F, F-5. The impact derivation, pinned to its own anchors.
//
// The point of these is that ImpactProfile must stay a DERIVATION and never become a table of taste. Every assertion
// below is either "this anchor is still the authored number it claims to be" or "this ordering follows from the axis".
// If a later wave wants harder hits it has to move an anchor, and an anchor has a source and a test.
using Bellwrought.Combat;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Combat")]
    public sealed class ImpactProfileTests
    {
        private static ImpactProfile Step(float guardPressure, InterruptClass interrupt, DamageClass damage)
        {
            return ImpactProfile.ForStep(guardPressure, interrupt, damage);
        }

        [Test]
        public void TheCeilingsAreTheValuesTheFightAlreadyShipped()
        {
            // F-5's standing rule: this lane adds differentiation, not juice. The hardest hit-stop and the hardest
            // impulse the derivation can produce are exactly what Morrowfang's flat constants already asked for, and
            // the impulse ceilings are also CombatRulesDefinition's own caps, so nothing can be clamped away unseen.
            Assert.AreEqual(0.09f, ImpactProfile.HitStopCeilingSeconds, 1e-6f, "hit-stop ceiling = MorrowfangAttackDefinitions.HitStopHeavySeconds");
            Assert.AreEqual(0.20f, ImpactProfile.ImpulseLightCeiling, 1e-6f, "light impulse ceiling = impulseCapLight");
            Assert.AreEqual(0.38f, ImpactProfile.ImpulseHeavyCeiling, 1e-6f, "heavy impulse ceiling = impulseCapHeavy");
            Assert.LessOrEqual(ImpactProfile.HitStopCeilingSeconds, Sim.MaxHitStopSeconds, "nothing may ask past the clock's own cap");

            for (float gp = 0f; gp <= 80f; gp += 0.5f)
            {
                ImpactProfile light = Step(gp, InterruptClass.Medium, DamageClass.Low);
                ImpactProfile heavy = Step(gp, InterruptClass.Heavy, DamageClass.High);
                Assert.LessOrEqual(light.HitStopSeconds, ImpactProfile.HitStopCeilingSeconds + 1e-6f, "gp " + gp);
                Assert.LessOrEqual(heavy.HitStopSeconds, ImpactProfile.HitStopCeilingSeconds + 1e-6f, "gp " + gp);
                Assert.LessOrEqual(light.CameraImpulse, ImpactProfile.ImpulseLightCeiling + 1e-6f, "gp " + gp);
                Assert.LessOrEqual(heavy.CameraImpulse, ImpactProfile.ImpulseHeavyCeiling + 1e-6f, "gp " + gp);
                Assert.LessOrEqual(light.KnockbackMetres, ImpactProfile.KnockbackCeilingMetres + 1e-6f, "gp " + gp);
                Assert.GreaterOrEqual(light.KnockbackMetres, ImpactProfile.KnockbackFloorMetres - 1e-6f, "gp " + gp);
            }
        }

        [Test]
        public void PushDurationsAreTheirClipsToTheTick()
        {
            // A push has to end inside the reaction that motivates it, so each duration is a tick of an authored clip.
            // TicksFromSeconds rounds, so assert the TICK and not the float: these three are 6 / 17 / 34 or they are
            // silently something else.
            Assert.AreEqual(6, Sim.TicksFromSeconds(ImpactProfile.LightStaggerPushSeconds), "hold key of the 17-tick directional hurts");
            Assert.AreEqual(17, Sim.TicksFromSeconds(ImpactProfile.HeavyStaggerPushSeconds), "hold key of the 37-tick hurt_heavy");
            Assert.AreEqual(34, Sim.TicksFromSeconds(ImpactProfile.KnockdownPushSeconds), "the 'fully down' key of the 96-tick hurt_knockdown");

            Assert.Less(Sim.TicksFromSeconds(ImpactProfile.LightStaggerPushSeconds), 17, "a light push must end inside its 17-tick clip");
            Assert.Less(Sim.TicksFromSeconds(ImpactProfile.HeavyStaggerPushSeconds), 37, "a heavy push must end inside its 37-tick clip");
            Assert.Less(Sim.TicksFromSeconds(ImpactProfile.KnockdownPushSeconds), 54, "a knockdown must stop sliding before the body starts to rise (riseTick 54)");
        }

        [Test]
        public void ForceRanksTheKitTheWayItsMotionDoes()
        {
            // The check that guardPressure is the right axis and not a coincidence: Morrowfang's authored pressures put
            // its attacks in exactly the order their MOTION does — glass, a dragged chain, a jaw, a floor ring, a
            // forepaw, the whole animal landing, the whole animal at 13 m/s.
            float[] pressures = { 10f, 16f, 18f, 24f, 28f, 42f, 52f };
            float previous = -1f;
            for (int i = 0; i < pressures.Length; i++)
            {
                float metres = Step(pressures[i], InterruptClass.Medium, DamageClass.Low).KnockbackMetres;
                Assert.Greater(metres, previous, "knockback must increase with authored force (gp " + pressures[i] + ")");
                previous = metres;
            }
            Assert.AreEqual(ImpactProfile.KnockbackFloorMetres, Step(10f, InterruptClass.Light, DamageClass.Low).KnockbackMetres, 1e-6f,
                "the lightest authored force lands exactly on the floor anchor (a bite's own PostContactSlideMetres)");
            Assert.AreEqual(ImpactProfile.KnockbackCeilingMetres, Step(52f, InterruptClass.Heavy, DamageClass.High).KnockbackMetres, 1e-6f,
                "the heaviest authored force lands exactly on the ceiling anchor (hurt_knockdown's own root travel)");
        }

        [Test]
        public void ForceIsClampedSoUnauthoredDataCannotOvershoot()
        {
            Assert.AreEqual(0f, ImpactProfile.Force(0f), 1e-6f);
            Assert.AreEqual(0f, ImpactProfile.Force(-30f), 1e-6f);
            Assert.AreEqual(1f, ImpactProfile.Force(500f), 1e-6f);
            ImpactProfile absurd = Step(10000f, InterruptClass.Heavy, DamageClass.High);
            Assert.AreEqual(ImpactProfile.KnockbackCeilingMetres, absurd.KnockbackMetres, 1e-6f);
            Assert.AreEqual(ImpactProfile.HitStopCeilingSeconds, absurd.HitStopSeconds, 1e-6f);
        }

        [Test]
        public void TheKnockdownRuleNeedsBothClasses()
        {
            // "The whole animal reaches you." Heavy alone is not enough and High alone is not enough.
            Assert.AreEqual(ReactionKind.Knockdown, ImpactProfile.ReactionFor(InterruptClass.Heavy, DamageClass.High));
            Assert.AreEqual(ReactionKind.HeavyStagger, ImpactProfile.ReactionFor(InterruptClass.Heavy, DamageClass.Medium));
            Assert.AreEqual(ReactionKind.HeavyStagger, ImpactProfile.ReactionFor(InterruptClass.Heavy, DamageClass.Low));
            Assert.AreEqual(ReactionKind.HeavyStagger, ImpactProfile.ReactionFor(InterruptClass.Medium, DamageClass.High));
            Assert.AreEqual(ReactionKind.LightStagger, ImpactProfile.ReactionFor(InterruptClass.Light, DamageClass.High));
            Assert.AreEqual(ReactionKind.Grabbed, ImpactProfile.ReactionFor(InterruptClass.Grab, DamageClass.High),
                "a grab outranks a knockdown: being carried is its own state");
        }

        [Test]
        public void TheClassOnlyOverloadStillBehavesExactlyAsItDidBeforeWaveF()
        {
            // CombatResolver.ReactionFor(InterruptClass) is public and older than this lane. It must keep producing the
            // pre-Wave-F answers, including the one this lane is adding: without a DamageClass it cannot knock down.
            Assert.AreEqual(ReactionKind.LightStagger, CombatResolver.ReactionFor(InterruptClass.Light));
            Assert.AreEqual(ReactionKind.HeavyStagger, CombatResolver.ReactionFor(InterruptClass.Medium));
            Assert.AreEqual(ReactionKind.HeavyStagger, CombatResolver.ReactionFor(InterruptClass.Heavy));
            Assert.AreEqual(ReactionKind.Grabbed, CombatResolver.ReactionFor(InterruptClass.Grab));
        }

        [Test]
        public void AGrabNeverDisplaces()
        {
            // PlayerStateMachine.ApplyReaction roots a grabbed target instead of pushing it, so a distance authored for
            // one would be a number nothing can read.
            ImpactProfile grab = Step(52f, InterruptClass.Grab, DamageClass.High);
            Assert.AreEqual(0f, grab.KnockbackMetres, 1e-6f);
            Assert.AreEqual(0f, grab.KnockbackSeconds, 1e-6f);
        }

        [Test]
        public void TheImpulseCategoryFollowsTheDamageClassAndStaysInsideItsCap()
        {
            // The defect this closes: BossAttackFactory never wrote impulseCategory, so every boss impulse fell into
            // band 0 and was clamped to 0.20 on the way out — Morrowfang's authored heavy 0.38 never reached a camera.
            Assert.AreEqual(ImpactProfile.ImpulseCategoryHeavy, Step(42f, InterruptClass.Heavy, DamageClass.High).ImpulseCategory);
            Assert.AreEqual(ImpactProfile.ImpulseCategoryLight, Step(28f, InterruptClass.Medium, DamageClass.Medium).ImpulseCategory);
            Assert.AreEqual(ImpactProfile.ImpulseCategoryLight, Step(24f, InterruptClass.Medium, DamageClass.Low).ImpulseCategory);

            CombatRulesDefinition rules = Bellwrought.Tests.Combat.Support.CombatHarness.SharedCatalog.Rules;
            for (float gp = 0f; gp <= 60f; gp += 1f)
            {
                ImpactProfile heavy = Step(gp, InterruptClass.Heavy, DamageClass.High);
                ImpactProfile light = Step(gp, InterruptClass.Medium, DamageClass.Low);
                Assert.LessOrEqual(heavy.CameraImpulse, rules.ImpulseCap(heavy.ImpulseCategory) + 1e-6f,
                    "a derived heavy impulse must survive its own cap uncut (gp " + gp + ")");
                Assert.LessOrEqual(light.CameraImpulse, rules.ImpulseCap(light.ImpulseCategory) + 1e-6f,
                    "a derived light impulse must survive its own cap uncut (gp " + gp + ")");
            }
        }
    }
}
