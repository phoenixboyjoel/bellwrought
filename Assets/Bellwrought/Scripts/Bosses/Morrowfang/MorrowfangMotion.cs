// Bellwrought.Bosses.Morrowfang — authored displacement (A4 §6 MotionProfile; SHARED_CONTRACTS §1 "boss motors follow the
// same rule": authored displacement, no root motion, no physics). Pure functions of normalised step time, so the EditMode
// tests integrate exactly the curve the driver applies through BossMotor.Displace.
//
// Every profile is planar. None of them reads the player after its lock point: the driver samples the target ONCE, at the
// lock tick, and every later sample is a function of that frozen target and elapsed time. That is what makes "never
// unlimited homing root motion" (spec §15.5) structural rather than a promise.
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    public enum MorrowfangMotionKind : byte
    {
        /// <summary>No authored displacement (the body may still animate in place).</summary>
        None,
        /// <summary>Short forward lunge along the locked facing (Bell-Jaw Snap, rakes).</summary>
        Lunge,
        /// <summary>Ballistic leap to a point frozen at the lock tick; lands when the active window opens.</summary>
        Pounce,
        /// <summary>Straight run along the locked facing until the authored distance or a wall (Shoulder Rush).</summary>
        Rush,
        /// <summary>Arc around the point frozen at selection (Dragging Circle, Chain Reversal).</summary>
        Arc,
        /// <summary>Backward disengage along the reverse of the locked facing (frenzy retreat).</summary>
        Retreat,
    }

    /// <summary>Per-step authored motion. Distances are metres, durations seconds.</summary>
    public sealed class MorrowfangMotion
    {
        public MorrowfangMotionKind Kind = MorrowfangMotionKind.None;

        /// <summary>Seconds after the step's tell ends at which displacement begins.</summary>
        public float StartSecondsAfterTell = 0f;
        /// <summary>Seconds after the step's tell ends at which displacement ends.</summary>
        public float EndSecondsAfterTell = 0f;

        /// <summary>Lunge/Retreat: metres travelled. Rush: maximum metres before the run gives out.</summary>
        public float DistanceMetres = 0f;

        /// <summary>Pounce: the closest and furthest the leap may be aimed (the target is clamped into this band).</summary>
        public float MinTargetMetres = 0f;
        public float MaxTargetMetres = 0f;

        /// <summary>Arc: radius about the frozen centre, and the signed sweep in degrees.</summary>
        public float ArcRadiusMetres = 0f;
        public float ArcDegrees = 0f;

        /// <summary>Metres of overshoot permitted after the landing/contact damage event (spec §16.5: no more than 0.5 m).</summary>
        public float PostContactSlideMetres = 0f;

        /// <summary>Rush only: hitting the outer wall throws the boss into Stagger(Impact) instead of simply stopping.</summary>
        public bool StaggersOnWall = false;

        public const float MaxPostContactSlideMetres = 0.5f;

        public float DurationSeconds => EndSecondsAfterTell - StartSecondsAfterTell;

        /// <summary>
        /// Normalised progress along the curve for a time measured from the tell end. Outside the window it saturates,
        /// so a step that is cancelled mid-flight never rewinds and never continues.
        /// </summary>
        public float Progress(float secondsAfterTell)
        {
            float d = DurationSeconds;
            if (d <= 0f) return secondsAfterTell >= StartSecondsAfterTell ? 1f : 0f;
            float t = (secondsAfterTell - StartSecondsAfterTell) / d;
            if (t <= 0f) return 0f;
            return t >= 1f ? 1f : t;
        }

        /// <summary>
        /// Eased distance travelled as a fraction of the total, per kind. A pounce accelerates off the rear legs and
        /// decelerates into the landing; a rush builds and holds; a lunge is front-loaded; an arc is linear in angle.
        /// </summary>
        public float Ease(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            switch (Kind)
            {
                case MorrowfangMotionKind.Pounce:
                    // smoothstep: no instantaneous velocity at launch or landing, so the leap reads as weight, not a teleport
                    return t * t * (3f - 2f * t);
                case MorrowfangMotionKind.Rush:
                    // quadratic build over the first third, linear after (the shoulder is already committed)
                    return t < 0.3333333f ? 1.5f * t * t : 0.1666667f + (t - 0.3333333f) * 1.25f;
                case MorrowfangMotionKind.Lunge:
                    return 1f - (1f - t) * (1f - t);
                case MorrowfangMotionKind.Retreat:
                    return t * t;
                default:
                    return t;
            }
        }

        /// <summary>
        /// World displacement from the step's start position at <paramref name="secondsAfterTell"/>.
        /// <paramref name="lockedForward"/> and <paramref name="frozenTarget"/> were sampled at the lock tick and never again.
        /// </summary>
        public Vector3 OffsetFromStart(float secondsAfterTell, Vector3 startPosition, Vector3 lockedForward, Vector3 frozenTarget)
        {
            float e = Ease(Progress(secondsAfterTell));
            switch (Kind)
            {
                case MorrowfangMotionKind.Lunge:
                    return lockedForward * (DistanceMetres * e);
                case MorrowfangMotionKind.Retreat:
                    return -lockedForward * (DistanceMetres * e);
                case MorrowfangMotionKind.Rush:
                    return lockedForward * (DistanceMetres * e);
                case MorrowfangMotionKind.Pounce:
                {
                    Vector3 to = frozenTarget - startPosition; to.y = 0f;
                    float d = to.magnitude;
                    if (d < 1e-4f) return Vector3.zero;
                    float clamped = ClampTargetDistance(d);
                    return (to / d) * (clamped * e);
                }
                case MorrowfangMotionKind.Arc:
                {
                    Vector3 rel = startPosition - frozenTarget; rel.y = 0f;
                    float r = rel.magnitude;
                    if (r < 1e-4f) return Vector3.zero;
                    float sweep = ArcDegrees * e;
                    Vector3 rotated = Quaternion.Euler(0f, sweep, 0f) * rel;
                    // ease the radius toward the authored value so the arc is a readable circle, not a spiral surprise
                    float radius = ArcRadiusMetres > 0f ? Mathf.Lerp(r, ArcRadiusMetres, e) : r;
                    return frozenTarget + rotated.normalized * radius - startPosition;
                }
                default:
                    return Vector3.zero;
            }
        }

        /// <summary>
        /// WAVE H / H4 - THE HONEST EXPORT, AND THE DEFECT IT CLOSES.
        ///
        /// `Data/Bosses/Morrowfang/morrowfang-attacks.json` exported a single linear `motion.forward` taken straight
        /// from <see cref="DistanceMetres"/>, which is authored ONLY for Lunge, Rush and Retreat. A Pounce carries its
        /// travel in MinTargetMetres/MaxTargetMetres and an Arc carries it in ArcRadiusMetres/ArcDegrees, so both
        /// exported <b>0.00 metres of travel</b> - a 4.5-11 m leap and a 225-degree sweep both reading as a boss that
        /// does not move. That file has now caused two wrong conclusions in two waves (Wave F found the same export
        /// silently zeroing knockback, hit-stop and impulse for all twenty steps), and the rule this method exists to
        /// enforce is the one that came out of it: <b>a generated file that silently writes a plausible wrong number is
        /// worse than one that writes nothing.</b>
        ///
        /// Every kind IS expressible as a planar displacement in the boss's own locked frame, so nothing has to be
        /// refused:
        ///   None     (0, 0)                       - genuinely no displacement.
        ///   Lunge    (0, +d)                      - along the locked forward.
        ///   Rush     (0, +d)                      - the same, over a longer run.
        ///   Retreat  (0, -d)                      - backwards along it.
        ///   Arc      (-r sin θ, r (1 - cos θ))    - exact. The body starts at radius r from a centre frozen at
        ///                                           selection, which sits on its own forward, so rel = -r*forward and
        ///                                           the displacement is R(θ)·rel - rel. For the Dragging Circle
        ///                                           (r 3.5, θ 225°) that is (+2.475, +5.975) m, i.e. 6.47 m travelled,
        ///                                           against the 0.00 the file used to claim.
        ///   Pounce   (0, +MinTargetMetres)        - the only range-DEPENDENT kind. The forward component is written as
        ///                                           the leap's guaranteed floor rather than as a single number
        ///                                           pretending to be the whole band; the band itself is exported
        ///                                           beside it, and a reader that takes this figure is reading a true
        ///                                           lower bound instead of a false zero.
        /// </summary>
        public void PlanarDisplacement(out float lateralMetres, out float forwardMetres)
        {
            lateralMetres = 0f;
            switch (Kind)
            {
                case MorrowfangMotionKind.Lunge:
                case MorrowfangMotionKind.Rush:
                    forwardMetres = DistanceMetres;
                    return;
                case MorrowfangMotionKind.Retreat:
                    forwardMetres = -DistanceMetres;
                    return;
                case MorrowfangMotionKind.Pounce:
                    forwardMetres = MinTargetMetres;
                    return;
                case MorrowfangMotionKind.Arc:
                {
                    float rad = ArcDegrees * Mathf.Deg2Rad;
                    lateralMetres = -ArcRadiusMetres * Mathf.Sin(rad);
                    forwardMetres = ArcRadiusMetres * (1f - Mathf.Cos(rad));
                    return;
                }
                default:
                    forwardMetres = 0f;
                    return;
            }
        }

        /// <summary>Metres the body actually travels along its path (an arc's path length, not its chord). 0 for None.</summary>
        public float PathLengthMetres
        {
            get
            {
                switch (Kind)
                {
                    case MorrowfangMotionKind.Lunge:
                    case MorrowfangMotionKind.Rush:
                    case MorrowfangMotionKind.Retreat:
                        return DistanceMetres;
                    case MorrowfangMotionKind.Pounce:
                        return MinTargetMetres;                       // the guaranteed floor; the band is exported beside it
                    case MorrowfangMotionKind.Arc:
                        return ArcRadiusMetres * Mathf.Abs(ArcDegrees) * Mathf.Deg2Rad;
                    default:
                        return 0f;
                }
            }
        }

        /// <summary>True when a single scalar cannot describe this kind's travel, so the export must publish the band too.</summary>
        public bool TravelIsARange => Kind == MorrowfangMotionKind.Pounce;

        public float ClampTargetDistance(float metres)
        {
            if (MaxTargetMetres <= 0f) return metres;
            if (metres < MinTargetMetres) return MinTargetMetres;
            return metres > MaxTargetMetres ? MaxTargetMetres : metres;
        }

        /// <summary>Clamp a landing point so the leap never ends outside the fightable floor (A4 M2 / §15.10).</summary>
        public static Vector3 ClampLandingToArena(Vector3 landing, Vector3 arenaCentre, float arenaRadius, float bodyRadius, float marginMetres)
        {
            Vector3 rel = landing - arenaCentre; rel.y = 0f;
            float max = arenaRadius - bodyRadius - marginMetres;
            if (max < 0f) max = 0f;
            if (rel.sqrMagnitude <= max * max) return new Vector3(landing.x, arenaCentre.y, landing.z);
            rel = rel.normalized * max;
            return arenaCentre + rel;
        }

        public MorrowfangMotion Clone()
        {
            return new MorrowfangMotion
            {
                Kind = Kind,
                StartSecondsAfterTell = StartSecondsAfterTell,
                EndSecondsAfterTell = EndSecondsAfterTell,
                DistanceMetres = DistanceMetres,
                MinTargetMetres = MinTargetMetres,
                MaxTargetMetres = MaxTargetMetres,
                ArcRadiusMetres = ArcRadiusMetres,
                ArcDegrees = ArcDegrees,
                PostContactSlideMetres = PostContactSlideMetres,
                StaggersOnWall = StaggersOnWall,
            };
        }
    }
}
