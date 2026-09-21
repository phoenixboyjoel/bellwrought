// Bellwrought.Combat — what a landed hit COSTS the thing it lands on, derived per attack (Wave F, F-5/F-6).
//
// The half of the impact system that was never fed. The player's own attacks author hit-stop (0.03–0.14), camera
// impulse (0.12–0.60) and an impulse CATEGORY per move, and CombatResolver honours all three. Every boss shipped one
// flat pair of constants for the whole kit — Morrowfang's twenty steps all asked for 0.55 m of knockback over 0.18 s,
// and 0.05/0.09 s of hit-stop split only by DamageClass — so a jaw snap and a fourteen-metre shoulder charge landed
// with identical weight. This file is the missing table.
//
// NOTHING HERE IS A FEEL KNOB. Every anchor below is a number already authored somewhere else in the project, and the
// value for an attack is a straight-line interpolation between two of them along one authored axis. Raising a value
// means moving an anchor, and an anchor has a source. That is deliberate: the Wave F standing rule is that weak
// animation is never hidden behind effects, so this table adds DIFFERENTIATION and does not raise a single ceiling —
// the hardest hit-stop it can produce (0.09 s) and the hardest impulse it can produce (0.38) are exactly the values
// Morrowfang already shipped for its heavy class, and fifteen of its twenty steps come out QUIETER than before.
//
// ---------------------------------------------------------------- the axis
//
// Force is read off `guardPressure`: the authored flat stamina damage a hit applies to a guard (SHARED_CONTRACTS §4).
// It is the only authored per-attack number in the game that already means "how hard does this shove you" — it is not
// damage, so nothing here is coupled to the damage values R-051 asks to be left alone, and it is not timing. Across
// Morrowfang's kit it ranks the attacks exactly the way their MOTION does, which is the check that it is the right
// axis and not a coincidence:
//
//     52  shoulder_rush / frenzy_rush      the whole animal arriving at 13 m/s
//     42  chain_pounce / twin_pounce       the whole animal landing on you
//     28  foreclaw_rake                    a forepaw, swung from a 0.9 m lunge
//     24  collar_toll / broken_toll ring   a floor ring, no mass, a shove
//     18  bell_jaw_snap / frenzy_bite      a jaw, from a 0.55 m lunge
//     16  dragging_circle / chain_reversal a chain dragged across the floor
//     10  broken_toll_shards               glass
//
// ---------------------------------------------------------------- the anchors
//
// KnockbackFloorMetres 0.18  = the smallest authored PostContactSlideMetres in Morrowfang's kit (a bite's own slide,
//                              MorrowfangAttackTable.cs). The lightest hit in the game moves you as far as the
//                              lightest attacker moves itself, and no further.
// KnockbackCeilingMetres 0.80 = the root travel authored into unfinished_hurt_knockdown by the tick the body is fully
//                              down (Tools/blender/player/unfinished_anim.py, key 34: root = (0, 0.80, -0.88)). The
//                              hardest hit in the game slides you exactly as far as the reaction clip says it does.
// HitStopFloorSeconds 0.04   = the player's own lightest landed-hit hit-stop (vigil.light1, Data/Weapons/attacks.json).
// HitStopCeilingSeconds 0.09 = MorrowfangAttackDefinitions.HitStopHeavySeconds, i.e. the value already shipping for the
//                              heavy class. The ceiling does not move.
// Impulse floors/caps        = the player's own bands and CombatRulesDefinition's own caps: light 0.12 (vigil.utility)
//                              rising to 0.20 (impulseCapLight), heavy 0.30 (vigil.heavy) rising to 0.38
//                              (impulseCapHeavy). Nothing can be authored past the cap its category already had.
//
// Durations are not free either: a push must end inside the reaction that motivates it, so each one is the tick at
// which its reaction clip stops absorbing the blow (unfinished_anim.py):
//     LightStagger  hurt_front/back/left/right, 17 ticks, hold key at  6 -> 0.10 s
//     HeavyStagger  hurt_heavy,                 37 ticks, hold key at 17 -> 0.28 s
//     Knockdown     hurt_knockdown,             96 ticks, down key at 34 -> 0.57 s
// The motor integrates knockback LINEARLY (PlayerMotor: metres/ticks per tick, no ease), so the pair (metres, seconds)
// is a mean speed, not a launch. That is a motor limitation and it is reported, not papered over here.
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>The knockback, hit-stop and camera impulse one attack is worth, derived from its own authored force.</summary>
    public readonly struct ImpactProfile
    {
        /// <summary>Force axis lower bound: the lightest guard pressure any Morrowfang step authors (broken_toll_shards).</summary>
        public const float ForceFloorGuardPressure = 10f;
        /// <summary>Force axis upper bound: the heaviest guard pressure any Morrowfang step authors (shoulder_rush).</summary>
        public const float ForceCeilingGuardPressure = 52f;

        public const float KnockbackFloorMetres = 0.18f;
        public const float KnockbackCeilingMetres = 0.80f;

        /// <summary>0.10 s = 6 ticks, the hold key of the 17-tick directional hurt clips.</summary>
        public const float LightStaggerPushSeconds = 0.10f;
        /// <summary>0.28 s = 17 ticks, the hold key of the 37-tick hurt_heavy.</summary>
        public const float HeavyStaggerPushSeconds = 0.28f;
        /// <summary>0.57 s = 34 ticks, the "fully down" key of the 96-tick hurt_knockdown.</summary>
        public const float KnockdownPushSeconds = 0.57f;

        public const float HitStopFloorSeconds = 0.04f;
        public const float HitStopCeilingSeconds = 0.09f;

        public const float ImpulseLightFloor = 0.12f;
        public const float ImpulseLightCeiling = 0.20f;
        public const float ImpulseHeavyFloor = 0.30f;
        public const float ImpulseHeavyCeiling = 0.38f;

        /// <summary>CombatRulesDefinition.ImpulseCap category indices: 0 = light (cap 0.20), 1 = heavy (cap 0.38).</summary>
        public const byte ImpulseCategoryLight = 0;
        public const byte ImpulseCategoryHeavy = 1;

        public readonly float KnockbackMetres;
        public readonly float KnockbackSeconds;
        public readonly float HitStopSeconds;
        public readonly float CameraImpulse;
        public readonly byte ImpulseCategory;
        /// <summary>The reaction this attack's class pair produces on a target with no hyperarmor. Informational; the resolver decides again at contact.</summary>
        public readonly ReactionKind Reaction;

        public ImpactProfile(float knockbackMetres, float knockbackSeconds, float hitStopSeconds, float cameraImpulse,
            byte impulseCategory, ReactionKind reaction)
        {
            KnockbackMetres = knockbackMetres;
            KnockbackSeconds = knockbackSeconds;
            HitStopSeconds = hitStopSeconds;
            CameraImpulse = cameraImpulse;
            ImpulseCategory = impulseCategory;
            Reaction = reaction;
        }

        /// <summary>
        /// THE KNOCKDOWN RULE. A knockdown is what happens when the whole animal reaches you — a landing or a charge —
        /// and not when a limb does.
        ///
        /// It is expressed as the two authored classes an attack already carries, so it is a rule and not a list of
        /// attack ids, and so it generalises to every warden without anyone remembering to extend it:
        ///   * InterruptClass.Heavy is the top severity below a grab, and it is the class the player's own hyperarmor
        ///     windows are measured against (A3 §1.2) — an attack that is Heavy is already authored as "this one is not
        ///     something you shrug".
        ///   * DamageClass.High is the duo-scheduling class, defined by SHARED_CONTRACTS §4 as damage ≥ 24 OR guard
        ///     pressure ≥ 40. It is the authored statement that a hit is one of the big ones.
        /// Requiring BOTH is what stops it firing constantly. In Morrowfang's kit exactly five of twenty steps qualify —
        /// the two rushes and the three pounces — and in the D-7 passive-player fixture those five account for 36 of
        /// 385 landed hits (9.4%). Every rake, bite, ring, chain drag and shard stays a stagger.
        ///
        /// A grab outranks it: being grabbed is its own state and it is never "also" a knockdown.
        /// Chain-locking is NOT prevented here — a pure class rule cannot see time. CombatResolver owns that, with a
        /// lockout and a refusal to knock down a player who is already down.
        /// </summary>
        public static ReactionKind ReactionFor(InterruptClass interruptClass, DamageClass damageClass)
        {
            switch (interruptClass)
            {
                case InterruptClass.Light: return ReactionKind.LightStagger;
                case InterruptClass.Medium: return ReactionKind.HeavyStagger;
                case InterruptClass.Heavy: return damageClass == DamageClass.High ? ReactionKind.Knockdown : ReactionKind.HeavyStagger;
                default: return ReactionKind.Grabbed;
            }
        }

        /// <summary>How long the push lasts: the tick at which the reaction clip stops absorbing the blow.</summary>
        public static float PushSecondsFor(ReactionKind reaction)
        {
            switch (reaction)
            {
                case ReactionKind.Knockdown: return KnockdownPushSeconds;
                case ReactionKind.LightStagger: return LightStaggerPushSeconds;
                default: return HeavyStaggerPushSeconds;   // HeavyStagger, and Grabbed (which never pushes; see below)
            }
        }

        /// <summary>Normalised force, 0 at the lightest authored guard pressure and 1 at the heaviest. Clamped, so an unauthored 0 reads as "lightest".</summary>
        public static float Force(float guardPressure)
        {
            float t = (guardPressure - ForceFloorGuardPressure) / (ForceCeilingGuardPressure - ForceFloorGuardPressure);
            if (t < 0f) return 0f;
            return t > 1f ? 1f : t;
        }

        /// <summary>
        /// The impact one boss step is worth. <paramref name="guardPressure"/> is the authored force; the two classes
        /// pick the reaction, which picks the push duration and the impulse cap band.
        ///
        /// Values are rounded to a hundredth so the generated catalog is a table a human can read and re-derive by
        /// hand; 0.01 m is a tenth of the smallest authored slide and 0.01 s is 0.6 of a tick, so the rounding is well
        /// inside the precision of anything that consumes them.
        /// </summary>
        public static ImpactProfile ForStep(float guardPressure, InterruptClass interruptClass, DamageClass damageClass)
        {
            ReactionKind reaction = ReactionFor(interruptClass, damageClass);
            float f = Force(guardPressure);
            float metres = Round2(Mathf.Lerp(KnockbackFloorMetres, KnockbackCeilingMetres, f));
            float hitStop = Round2(Mathf.Lerp(HitStopFloorSeconds, HitStopCeilingSeconds, f));
            bool heavyBand = damageClass == DamageClass.High;
            float impulse = heavyBand
                ? Round2(Mathf.Lerp(ImpulseHeavyFloor, ImpulseHeavyCeiling, f))
                : Round2(Mathf.Lerp(ImpulseLightFloor, ImpulseLightCeiling, f));
            byte category = heavyBand ? ImpulseCategoryHeavy : ImpulseCategoryLight;
            // A grab carries the player; PlayerStateMachine.ApplyReaction already refuses to displace a grabbed target
            // and roots it instead, so authoring a distance for one would be a number that can never be read.
            float seconds = reaction == ReactionKind.Grabbed ? 0f : PushSecondsFor(reaction);
            if (reaction == ReactionKind.Grabbed) metres = 0f;
            return new ImpactProfile(metres, seconds, hitStop, impulse, category, reaction);
        }

        private static float Round2(float v)
        {
            return Mathf.Round(v * 100f) / 100f;
        }
    }
}
