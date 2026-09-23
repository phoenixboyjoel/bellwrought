// Bellwrought.Presentation — THE `dmgLevel` EQUIVALENT (Wave H, lane H2 / SOULSLIKE_SPEC §5).
//
// FromSoftware's attack row carries `dmgLevel`: "determines which damage motion is played on the enemy when you
// attack" — the ATTACKER's data selects the VICTIM's animation. Next to it sits KNOCKBACK_PARAM_ST, eleven named
// reaction classes each with its own `*_ContTime` (how long the knockback velocity is HELD) and `*_decTime` (how long
// it takes to DECAY). RESEARCH_impact_feel.md §7. The shape of a reaction over ~0.3 s is what reads as force; one clip
// at three blend weights is not a shape.
//
// What shipped before this file: the masked recoil layer picked ONE clip and scaled its blend weight off
// InterruptClass — 0.55 / 0.80 / 1.00. A 20-damage glaive jab and a 96-Break maul heavy differed by 25% of a blend
// weight on 24 of 63 bones, and `morrowfang_hurt_heavy` (42 ticks, full body, authored) was reachable only by the boss
// running into a wall.
//
// ---------------------------------------------------------------- the axis, and why it is this one
//
// The ladder is read off the hit's APPLIED BREAK DAMAGE — the one continuous per-hit quantity that is already on the
// presentation bus (`HitLanded.BreakDamage`, Contracts/CombatEvents.cs:49) and that nothing in presentation read.
// It is the project's poise: DS3 gates whether a damage motion plays at all on TOUGHNESS_PARAM_ST's
// `DamageLvlThreshold`, "how much poise damage before you move up a reaction tier", and Break IS our poise meter.
//
// Using the APPLIED value (not the authored row) means the ladder already carries, for free and without presentation
// knowing any of it: the weapon's own BreakMultiplier (vigil 1.00, maul 1.32, glaive 0.90), the struck hurtbox's
// multiplier (Morrowfang: collar 1.45, head 1.25, shoulder 1.20, body 1.00, haunch 0.85, legs 0.90) and the x1.25
// recovery-state bonus. So WHERE you hit moves the tier, which is the behaviour and not an accident.
//
// ---------------------------------------------------------------- the two anchors
//
// Both are spec-pinned §16.4 numbers in MorrowfangTuning, and the ladder is one sentence:
// *how long does this single blow set the boss's poise back?*
//
//   JoltBreakDamage    30 = BreakRecoveryPerSecond (30/s). Under it, the boss gets the whole blow back inside one
//                           second. That is a tap.
//   StaggerBreakDamage 96 = BreakRecoveryPerSecond x BreakRecoveryDelaySeconds (30 x 3.2). Over it, the blow took
//                           more poise than the boss can recover in the time it takes to even START recovering.
//                           That is the whole animal moving. (It is also, exactly, `maul.heavy`'s authored 96 Break —
//                           the hit SOULSLIKE_SPEC §5 names as the one that must stop being indistinguishable.)
//
// Where the catalog lands on Morrowfang's BODY hurtbox (x1.00), applied Break:
//   Recoil  (<30): glaive.light1/2/3, glaive.dodgeattack, glaive.utility, glaive.art.part1, vigil.light1/2, vigil.dodgeattack
//   Jolt  (30-96): vigil.light3/utility/counter/heavy/charged, vigil.art.timeoutcut, glaive.light3+/heavy/counter/charged,
//                  glaive.art.part2/3, maul.light1/2, maul.dodgeattack, maul.utility
//   Stagger (>=96): maul.light3(head), maul.heavy, maul.counter, maul.charged, maul.art.land, vigil.art.deflectcut
// On the collar (x1.45) vigil.charged, maul.light3, maul.utility and maul.dodgeattack cross too. Four of the five
// body-tier attacks are the Grave Maul's: the heaviest weapon is the one that moves the animal, and nobody chose that
// — it fell out of the authored Break numbers.
//
// ---------------------------------------------------------------- what varies, and what does NOT
//
// The Wave F standing rule is that this adds DIFFERENTIATION and raises no ceiling. Accordingly:
//   * the masked layer's maximum weight is still 1.00 and its clip is still its authored 19 ticks;
//   * the Jolt envelope (hold 11 / decay 8) is BIT-IDENTICAL to what shipped (TargetAnimationDriver's `Tail = 8`);
//   * Recoil is SOFTER than what shipped, not louder;
//   * the only new reach is downward into an animation that was already in the build.
// No particle system, no hit-stop, no shake, no zoom and no darkness is decided here (SOULSLIKE_SPEC §11).
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>Which damage motion this blow buys — the project's `dmgLevel`.</summary>
    public enum VictimReactionTier : byte
    {
        /// <summary>The hit applied nothing; there is nothing to acknowledge.</summary>
        None = 0,
        /// <summary>A tap. Masked head-and-collar nod, low weight, returns almost at once.</summary>
        Recoil = 1,
        /// <summary>A real blow the body absorbs. Masked nod at the shipped weight and envelope.</summary>
        Jolt = 2,
        /// <summary>More poise than the boss recovers inside its own recovery delay: the whole animal moves.</summary>
        Stagger = 3,
    }

    /// <summary>One reaction, in DS3's shape: a tier, a weight, and a hold time and a decay time.</summary>
    public readonly struct VictimReactionSpec
    {
        public readonly VictimReactionTier Tier;
        /// <summary>Masked-layer weight; 0 when <see cref="FullBody"/> plays the reaction on the base layer instead.</summary>
        public readonly float LayerWeight;
        /// <summary>DS3 `*_ContTime`: ticks the reaction is held at full strength before it starts returning.</summary>
        public readonly int HoldTicks;
        /// <summary>DS3 `*_decTime`: ticks the reaction takes to return to nothing.</summary>
        public readonly int DecayTicks;
        /// <summary>True when the authored full-body hurt clip plays on the base layer.</summary>
        public readonly bool FullBody;
        /// <summary>0 at the lightest hit that reacts at all, 1 at the stagger anchor. For continuous channels.</summary>
        public readonly float Force01;

        public VictimReactionSpec(VictimReactionTier tier, float layerWeight, int holdTicks, int decayTicks, bool fullBody, float force01)
        {
            Tier = tier; LayerWeight = layerWeight; HoldTicks = holdTicks; DecayTicks = decayTicks; FullBody = fullBody; Force01 = force01;
        }

        public int TotalTicks => HoldTicks + DecayTicks;

        /// <summary>Layer weight at <paramref name="elapsed"/> ticks: flat through the hold, linear to 0 across the decay.</summary>
        public float WeightAt(int elapsed)
        {
            if (elapsed < 0) return 0f;
            if (elapsed < HoldTicks) return LayerWeight;
            int into = elapsed - HoldTicks;
            if (DecayTicks <= 0 || into >= DecayTicks) return 0f;
            return LayerWeight * (1f - into / (float)DecayTicks);
        }
    }

    public static class VictimReaction
    {
        /// <summary>MorrowfangTuning.BreakRecoveryPerSecond (spec-pinned §16.4): one second of the boss's own poise recovery.</summary>
        public const float JoltBreakDamage = 30f;
        /// <summary>BreakRecoveryPerSecond x BreakRecoveryDelaySeconds = 30 x 3.2 (both spec-pinned §16.4).</summary>
        public const float StaggerBreakDamage = 96f;

        /// <summary>The authored length of the directional recoil clips (morrowfang_hurt_front/left/right, 19 ticks).</summary>
        public const int MaskedClipTicks = 19;

        // Envelope splits of the 19-tick clip. The TOTAL is authored; the split is chosen, and it is chosen around the
        // shipped 11/8 so the middle tier does not move at all.
        public const int RecoilHoldTicks = 5;
        public const int JoltHoldTicks = 11;        // == the shipped shape (19 - Tail 8)
        public const int AbsorbedHoldTicks = 15;

        public const float RecoilWeight = 0.55f;    // shipped InterruptClass.Light weight
        public const float JoltWeight = 0.80f;      // shipped InterruptClass.Medium weight
        public const float AbsorbedWeight = 1.00f;  // shipped InterruptClass.Heavy weight — the ceiling, unmoved

        /// <summary>
        /// The tier one landed hit buys. <paramref name="breakDamage"/> and <paramref name="healthDamage"/> are the
        /// APPLIED values off <c>HitLanded</c>.
        ///
        /// Break-locked fallback: while a boss is Broken, in its riposte window or clamped at a phase floor, Break
        /// intake is frozen (SHARED_CONTRACTS §5.2) and every hit reports 0 Break however hard it was. The ladder then
        /// falls back to the authored InterruptClass — and deliberately cannot reach Stagger, because a boss that is
        /// already on the floor must not also be knocked about by a second full-body reaction.
        /// </summary>
        public static VictimReactionTier TierFor(float breakDamage, float healthDamage, InterruptClass severity, float joltAt, float staggerAt)
        {
            if (breakDamage <= 0f && healthDamage <= 0f) return VictimReactionTier.None;
            if (breakDamage <= 0f) return severity == InterruptClass.Light ? VictimReactionTier.Recoil : VictimReactionTier.Jolt;
            if (joltAt <= 0f) joltAt = JoltBreakDamage;
            if (staggerAt <= joltAt) staggerAt = joltAt * (StaggerBreakDamage / JoltBreakDamage);
            if (breakDamage >= staggerAt) return VictimReactionTier.Stagger;
            return breakDamage >= joltAt ? VictimReactionTier.Jolt : VictimReactionTier.Recoil;
        }

        /// <summary>0 at the jolt anchor and below, 1 at the stagger anchor, continuing past 1 clamped. Drives the continuous channels.</summary>
        public static float Force01(float breakDamage, float joltAt, float staggerAt)
        {
            if (joltAt <= 0f) joltAt = JoltBreakDamage;
            if (staggerAt <= joltAt) staggerAt = joltAt * (StaggerBreakDamage / JoltBreakDamage);
            float t = (breakDamage - joltAt) / (staggerAt - joltAt);
            if (t < 0f) return 0f;
            return t > 1f ? 1f : t;
        }

        /// <summary>
        /// The reaction a landed hit asks the victim to perform. <paramref name="fullBodyAvailable"/> is the victim's
        /// answer to "can I move my whole body right now" — false while it is committed to its own swing, inside the
        /// lockout, or has no authored full-body clip. A Stagger-grade blow that the body refuses still reads as the
        /// hardest masked reaction there is, which is what hyperarmor is supposed to look like.
        /// </summary>
        public static VictimReactionSpec For(float breakDamage, float healthDamage, InterruptClass severity,
            float joltAt, float staggerAt, int bodyTicks, bool fullBodyAvailable)
        {
            VictimReactionTier tier = TierFor(breakDamage, healthDamage, severity, joltAt, staggerAt);
            float force = Force01(breakDamage, joltAt, staggerAt);
            switch (tier)
            {
                case VictimReactionTier.None:
                    return new VictimReactionSpec(VictimReactionTier.None, 0f, 0, 0, false, 0f);
                case VictimReactionTier.Recoil:
                    return new VictimReactionSpec(tier, RecoilWeight, RecoilHoldTicks, MaskedClipTicks - RecoilHoldTicks, false, force);
                case VictimReactionTier.Jolt:
                    return new VictimReactionSpec(tier, JoltWeight, JoltHoldTicks, MaskedClipTicks - JoltHoldTicks, false, force);
                default:
                    if (fullBodyAvailable && bodyTicks > 0)
                        return new VictimReactionSpec(tier, 0f, bodyTicks, 0, true, force);
                    return new VictimReactionSpec(tier, AbsorbedWeight, AbsorbedHoldTicks, MaskedClipTicks - AbsorbedHoldTicks, false, force);
            }
        }

        /// <summary>
        /// THE HEAVY-CONTACT VFX GATE (SOULSLIKE_SPEC §5.4). The shipped gate was `Severity >= Heavy || reaction is
        /// HeavyStagger/Knockdown`, and a boss reaction is ALWAYS ReactionKind.None (BossHealth hyperarmor), so the only
        /// live half was the InterruptClass — which none of the three weapons' uncharged heavies reach. Measured: 11
        /// hits, 1 ContactHeavy. This gate is the same ladder every other channel uses, so it varies with the blow
        /// instead of with a class that eight of twenty-two attacks share. It adds no particle system and raises no
        /// emitter count (SOULSLIKE_SPEC §11); the authored ContactHeavy prefab is simply reachable now.
        /// </summary>
        public static bool WantsHeavyContact(VictimReactionTier tier)
        {
            return tier >= VictimReactionTier.Jolt;
        }

        /// <summary>
        /// The whole gate, ladder plus the two shipped clauses. It is deliberately a SUPERSET of what shipped: every
        /// hit that used to spawn a heavy contact still does, so nothing regresses on the player or the practice
        /// effigy (which, unlike a boss, really does receive HeavyStagger / Knockdown reactions).
        /// </summary>
        public static bool WantsHeavyContact(VictimReactionTier tier, InterruptClass severity, ReactionKind reaction)
        {
            return WantsHeavyContact(tier)
                || severity >= InterruptClass.Heavy
                || reaction == ReactionKind.HeavyStagger
                || reaction == ReactionKind.Knockdown;
        }

        /// <summary>
        /// Intensity for the heavy-contact cue: VfxCue.Play scales its authored burst by Lerp(0.6, 1, intensity), so
        /// this varies the blow inside the ceiling the prefab already authors and never above it.
        /// </summary>
        public static float HeavyContactIntensity(float breakDamage, float joltAt, float staggerAt)
        {
            return Force01(breakDamage, joltAt, staggerAt);
        }
    }
}
