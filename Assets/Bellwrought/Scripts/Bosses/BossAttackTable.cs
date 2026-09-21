// Bellwrought.Bosses — the boss half of SHARED_CONTRACTS §8 "boss step ids resolve to AttackDefinitions": one
// AttackDefinition per authored boss step, built in code from the boss's own numbers and handed to BossEncounter, which
// presents them through Bellwrought.Combat.IAttackTrackSource. HitDetection then sweeps a boss attack with the SAME
// broadphase, sub-sampling, per-instance de-duplication and CombatResolver call it uses for the player's weapons.
// There is no second sweep path and no second place that decides an outcome (SHARED_CONTRACTS §4).
//
// D-6 (Wave D): before this file, NPC attacks produced no HitRequest at all. BossEncounter and PracticeEffigy exposed
// their capsules through IActiveHitShapeSource, whose only consumers were the QA TrackSampler and documentation, so
// nothing in the game could damage the player. The boss half of the handshake existed; the Combat half never did.
//
// D-7 (Wave D): D-6 left ONE placeholder shape — a frontal capsule at chest height reaching bodyRadius + 1 m — behind
// every attack of every boss. Measured against the real sweep (MorrowfangBranchReachTests, 2026-09-20), four of
// Morrowfang's eleven branches produced no HitRequest anywhere inside their own engagement band, because a bite, a paw
// sweep, a landing, a charging shoulder, a dragged chain and a floor ring are not one shape. BossHitVolume below is now
// a small vocabulary of shapes instead of one; the geometry is STILL a synthesized placeholder and still says so.
//
// WHY DEFINITIONS ARE BUILT HERE AND NOT GENERATED AS ASSETS. MorrowfangDataGenerator deliberately refuses to write
// AttackDefinition .asset files while the hit geometry is a placeholder ("a synthesised track would be a placeholder
// presented as done"). That refusal is correct and still stands — a synthesized track on disk is exactly what a
// shipping validator would wave through as finished data. (The OTHER refusal that used to sit beside it, that
// AttackValidator.IdPattern rejected snake_case boss ids, is obsolete: the pattern is ^[a-z]+(\.[a-z0-9_]+)+$ and
// `morrowfang.p1.bell_jaw_snap` matches it. Verified against AttackValidator.cs and SHARED_CONTRACTS §4, 2026-09-20.)
// Building the definitions in memory from the same authored table keeps one source of truth for the numbers, puts
// nothing on disk that claims to be finished data, and leaves the shipping validator with nothing to wave through.
// When real clips are baked, the geometry source changes and this file's shape does not.
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>
    /// The kinds of placeholder volume a boss can swing or leave behind. Every one of them is still
    /// <see cref="HitShapeSource.Synthesized"/> stand-in geometry baked at 60 Hz into an ordinary
    /// <see cref="HitShapeTrack"/>; what changed in D-7 is that there is now more than one of them.
    /// </summary>
    public enum BossHitShape : byte
    {
        /// <summary>A jaw or a paw: a capsule reaching forward from the chest, optionally sweeping across the window.</summary>
        Frontal = 0,
        /// <summary>A charging body: a capsule laid across the front of the chest, wide and shallow.</summary>
        BodyFront = 1,
        /// <summary>A landing or a slam: an upright capsule on the root axis, radial by construction.</summary>
        GroundImpact = 2,
        /// <summary>A chain dragged along the floor, turning with the body across the window.</summary>
        FloorTrail = 3,
        /// <summary>An expanding planar ring around the root.</summary>
        Ring = 4,
        /// <summary>Lanes of shards leaving the root.</summary>
        LaneVolley = 5,
        /// <summary>No volume of its own: the step's damage is carried entirely by the hazard it spawns.</summary>
        None = 6,
    }

    /// <summary>
    /// One placeholder hit volume. PLACEHOLDER GEOMETRY: it does not follow a limb and it is not baked from a clip.
    /// What it is not any more is the same shape for everything. Fields are shared across the shapes and mean
    /// different things per <see cref="Shape"/>; use the named constructors rather than the raw one.
    /// </summary>
    public readonly struct BossHitVolume
    {
        public readonly BossHitShape Shape;
        /// <summary>Frontal/BodyFront: capsule height. GroundImpact: top of the upright capsule. FloorTrail/Ring/LaneVolley: floor height.</summary>
        public readonly float Height;
        /// <summary>Frontal: gap before the capsule starts. BodyFront: how far in front of the root the bar sits. FloorTrail: where the chain leaves the body. Ring: starting radius.</summary>
        public readonly float InnerMetres;
        /// <summary>Frontal/FloorTrail: length. BodyFront: half-width. GroundImpact: capsule radius. Ring: maximum radius. LaneVolley: maximum range.</summary>
        public readonly float ReachMetres;
        /// <summary>Frontal/BodyFront/FloorTrail: capsule radius. Ring: COLLISION thickness (§15.9 keeps it under the art). LaneVolley: shard radius.</summary>
        public readonly float CapsuleRadius;
        /// <summary>Frontal/FloorTrail: degrees swept across the active window. LaneVolley: total lane spread.</summary>
        public readonly float ArcDegrees;
        /// <summary>FloorTrail: where the trail lies, in degrees from the root's +Z, when the window opens.</summary>
        public readonly float StartDegrees;
        /// <summary>Ring/LaneVolley: outward speed.</summary>
        public readonly float SpeedMetresPerSecond;
        /// <summary>Ring: chord segments. LaneVolley: lanes.</summary>
        public readonly int Count;
        /// <summary>LaneVolley: shards per lane, and their spacing along the lane.</summary>
        public readonly int PerCount;
        public readonly float SpacingMetres;
        public readonly ContactBand Band;

        public BossHitVolume(BossHitShape shape, float height, float innerMetres, float reachMetres, float capsuleRadius,
            float arcDegrees, float startDegrees, float speedMetresPerSecond, int count, int perCount, float spacingMetres, ContactBand band)
        {
            Shape = shape; Height = height; InnerMetres = innerMetres; ReachMetres = reachMetres; CapsuleRadius = capsuleRadius;
            ArcDegrees = arcDegrees; StartDegrees = startDegrees; SpeedMetresPerSecond = speedMetresPerSecond;
            Count = count; PerCount = perCount; SpacingMetres = spacingMetres; Band = band;
        }

        /// <summary>Extra reach beyond the body radius the framework's one-shape placeholder always used.</summary>
        public const float DefaultReachBeyondBodyMetres = 1.0f;
        /// <summary>Placeholder capsule radius the framework's one-shape placeholder always used.</summary>
        public const float DefaultCapsuleRadiusMetres = 0.45f;
        /// <summary>Chord segments in a synthesized ring. See HitShapeSynthesizer.SynthesizeExpandingRing for why 16 has no holes.</summary>
        public const int DefaultRingSegments = 16;

        public bool HasVolume => Shape != BossHitShape.None;

        public static BossHitVolume Frontal(float height, float innerMetres, float reachMetres, float capsuleRadius, float arcDegrees, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.Frontal, height, innerMetres, reachMetres, capsuleRadius, arcDegrees, 0f, 0f, 0, 0, 0f, band);
        }

        public static BossHitVolume BodyFront(float height, float forwardMetres, float halfWidthMetres, float capsuleRadius, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.BodyFront, height, forwardMetres, halfWidthMetres, capsuleRadius, 0f, 0f, 0f, 0, 0, 0f, band);
        }

        public static BossHitVolume GroundImpact(float height, float radiusMetres, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.GroundImpact, height, 0f, radiusMetres, radiusMetres, 0f, 0f, 0f, 0, 0, 0f, band);
        }

        public static BossHitVolume FloorTrail(float height, float innerMetres, float lengthMetres, float capsuleRadius,
            float startDegrees, float sweepDegrees, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.FloorTrail, height, innerMetres, lengthMetres, capsuleRadius, sweepDegrees, startDegrees, 0f, 0, 0, 0f, band);
        }

        public static BossHitVolume Ring(float height, float startRadiusMetres, float speedMetresPerSecond, float maxRadiusMetres,
            float collisionThicknessMetres, int segments, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.Ring, height, startRadiusMetres, maxRadiusMetres, collisionThicknessMetres,
                0f, 0f, speedMetresPerSecond, segments, 0, 0f, band);
        }

        public static BossHitVolume LaneVolley(float height, int lanes, int perLane, float laneSpreadDegrees, float spacingMetres,
            float speedMetresPerSecond, float shardRadius, float maxRangeMetres, ContactBand band)
        {
            return new BossHitVolume(BossHitShape.LaneVolley, height, 0f, maxRangeMetres, shardRadius, laneSpreadDegrees, 0f,
                speedMetresPerSecond, lanes, perLane, spacingMetres, band);
        }

        public static BossHitVolume Nothing()
        {
            return new BossHitVolume(BossHitShape.None, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0, 0, 0f, ContactBand.Head);
        }

        /// <summary>The framework default: chest → chest + forward × (bodyRadius + 1 m), radius 0.45, no arc.</summary>
        public static BossHitVolume Default(float chestHeight, float bodyRadius)
        {
            return Frontal(chestHeight, 0f, bodyRadius + DefaultReachBeyondBodyMetres, DefaultCapsuleRadiusMetres, 0f, ContactBand.Head);
        }

        public static BossHitVolume From(BossRuntime rt)
        {
            return rt == null ? Default(1.4f, 1.0f) : Default(rt.ChestHeight, rt.BodyRadius);
        }

        /// <summary>Bakes this volume into a 60 Hz root-space track for the window [<paramref name="activeStartTick"/>, <paramref name="activeEndTick"/>).</summary>
        public HitShapeTrack Bake(int activeStartTick, int activeEndTick)
        {
            switch (Shape)
            {
                case BossHitShape.Frontal:
                    return HitShapeSynthesizer.SynthesizeFrontalArc(activeStartTick, activeEndTick, Height, InnerMetres, ReachMetres, CapsuleRadius, ArcDegrees, Band);
                case BossHitShape.BodyFront:
                    return HitShapeSynthesizer.SynthesizeBodyFront(activeStartTick, activeEndTick, Height, InnerMetres, ReachMetres, CapsuleRadius, Band);
                case BossHitShape.GroundImpact:
                    return HitShapeSynthesizer.SynthesizeGroundImpact(activeStartTick, activeEndTick, Height, ReachMetres, Band);
                case BossHitShape.FloorTrail:
                    return HitShapeSynthesizer.SynthesizeFloorTrail(activeStartTick, activeEndTick, Height, InnerMetres, ReachMetres, CapsuleRadius, StartDegrees, ArcDegrees, Band);
                case BossHitShape.Ring:
                    return HitShapeSynthesizer.SynthesizeExpandingRing(activeStartTick, activeEndTick, Height, InnerMetres, SpeedMetresPerSecond, ReachMetres, CapsuleRadius, Count, Band);
                case BossHitShape.LaneVolley:
                    return HitShapeSynthesizer.SynthesizeLaneVolley(activeStartTick, activeEndTick, Height, Count, PerCount, ArcDegrees, SpacingMetres, SpeedMetresPerSecond, CapsuleRadius, ReachMetres, Band);
                default:
                    return new HitShapeTrack();
            }
        }
    }

    /// <summary>One authored boss step, in the terms Combat needs to resolve it. Ticks, not seconds: the window must be the
    /// machine's window exactly, and seconds→ticks rounding twice is how those two drift apart.</summary>
    public struct BossAttackSpec
    {
        public string Id;
        public string BossId;
        /// <summary>Length of the active window in ticks; the definition's single HitWindow is [0, ActiveTicks).</summary>
        public int ActiveTicks;
        public float Damage;
        public float GuardPressure;
        public float PerfectGuardBreak;
        public bool Guardable;
        public DeflectableBy Deflectable;
        public DamageClass DamageClass;
        public InterruptClass InterruptClass;
        public PunishClass PunishClass;
        public float KnockbackMetres;
        public float KnockbackSeconds;
        public float HitStopSeconds;
        public float CameraImpulse;
        /// <summary>CombatRulesDefinition.ImpulseCap band (0 = light, cap 0.20; 1 = heavy, cap 0.38). Wave F: before this
        /// existed the row left it at 0, so every boss impulse was silently clamped to the LIGHT cap and a heavy step's
        /// authored 0.38 never reached the camera — a charging shoulder shook it exactly as hard as a dragged chain.</summary>
        public byte ImpulseCategory;
        public string AccessibilityCueId;
        /// <summary>What the BODY swings during the step's own active window. <see cref="BossHitShape.None"/> when the hazard carries it all.</summary>
        public BossHitVolume Volume;

        // ---- the volume the step leaves behind, if any (D-7). It outlives the step's window and is swept as its own
        //      combatant; see BossHazard. Ticks, again, so the life is the life and not a second rounding.
        public BossHitVolume HazardVolume;
        public int HazardTicks;
        /// <summary>Hostile projectiles the hazard costs the §15.9 budget (0 for a pure floor pattern).</summary>
        public int HazardProjectiles;
        public bool HazardUsesPeakBudget;

        public bool SpawnsHazard => HazardTicks > 0 && HazardVolume.HasVolume;
    }

    /// <summary>The compiled attack surface of one boss: a definition per step, and the definition of whatever that step leaves behind.</summary>
    public sealed class BossAttackBundle
    {
        public static readonly BossAttackBundle Empty = new BossAttackBundle(Array.Empty<AttackDefinition>(), Array.Empty<AttackDefinition>(),
            Array.Empty<int>(), Array.Empty<int>(), Array.Empty<bool>());

        public readonly AttackDefinition[] Steps;
        /// <summary>Same length as <see cref="Steps"/>; null where the step spawns nothing.</summary>
        public readonly AttackDefinition[] Hazards;
        public readonly int[] HazardTicks;
        public readonly int[] HazardProjectiles;
        public readonly bool[] HazardUsesPeakBudget;

        public BossAttackBundle(AttackDefinition[] steps, AttackDefinition[] hazards, int[] hazardTicks, int[] hazardProjectiles, bool[] hazardUsesPeak)
        {
            Steps = steps ?? Array.Empty<AttackDefinition>();
            Hazards = hazards ?? Array.Empty<AttackDefinition>();
            HazardTicks = hazardTicks ?? Array.Empty<int>();
            HazardProjectiles = hazardProjectiles ?? Array.Empty<int>();
            HazardUsesPeakBudget = hazardUsesPeak ?? Array.Empty<bool>();
        }

        public int Count => Steps.Length;
    }

    /// <summary>Per-boss modules implement this on a component beside the <see cref="BossEncounter"/> so the encounter can
    /// find its own attack numbers without the scene composition root having to know they exist.</summary>
    public interface IBossAttackTable
    {
        /// <summary>One definition per step id the boss can run, plus whatever those steps leave behind. Called once, when the encounter builds.</summary>
        BossAttackBundle BuildAttackTable(BossRuntime runtime);
    }

    public static class BossAttackFactory
    {
        /// <summary>
        /// Compiles one spec into an AttackDefinition with a synthesized placeholder track. The window is authored in
        /// ticks and written as ticks/60 seconds, so AttackDefinition.ActiveStartTick/ActiveEndTick round back to exactly
        /// [0, ActiveTicks) and can never disagree with the state machine that opens and closes it.
        /// </summary>
        public static AttackDefinition Create(in BossAttackSpec spec)
        {
            int active = spec.ActiveTicks > 0 ? spec.ActiveTicks : 1;
            AttackDefinition def = Compile(in spec, active, spec.Volume,
                spec.Volume.HasVolume
                    ? "Hit geometry is a synthesized placeholder (no baked clip yet); every other number is authored."
                    : "This step's damage volume is the hazard it spawns; the body itself has no hit shape. Geometry is a synthesized placeholder.");
            return def;
        }

        /// <summary>
        /// The volume the step LEAVES BEHIND: same id, same authored damage and deflect rules, its own window equal to
        /// its own life, and its own track. Same id means the ledger and the telemetry call a ring hit by the step that
        /// threw it, which is the truth; the shared AttackInstanceId (minted by the step, handed over at spawn) means
        /// the resolver still gives a player at most one hit from the pair.
        /// </summary>
        public static AttackDefinition CreateHazard(in BossAttackSpec spec)
        {
            if (!spec.SpawnsHazard) return null;
            return Compile(in spec, spec.HazardTicks, spec.HazardVolume,
                "Spawned hostile volume (D-7): the same authored numbers as its step, swept as its own combatant for "
                + spec.HazardTicks + " ticks. Geometry is a synthesized placeholder.");
        }

        private static AttackDefinition Compile(in BossAttackSpec spec, int activeTicks, BossHitVolume volume, string notes)
        {
            int active = activeTicks > 0 ? activeTicks : 1;
            CatalogAttack row = new CatalogAttack
            {
                id = spec.Id ?? "",
                name = spec.Id ?? "",
                debugName = (spec.Id ?? "").ToUpperInvariant(),
                owner = "Boss",
                bossId = spec.BossId ?? "",
                weapon = "",
                category = "Boss",
                clip = "",
                windUpEnd = 0f,
                trackingStart = 0f,
                trackingEnd = 0f,
                recoveryEnd = active * Sim.FixedDelta,
                maxSweepStep = 0.25f,
                active = new[]
                {
                    new CatalogWindow { start = 0f, end = active * Sim.FixedDelta, shapeSet = 0, damageScale = 1f, breakScale = 1f, newInstance = false, skipIfParentHit = false },
                },
                damage = spec.Damage,
                breakDamage = 0f,                       // bosses deal no Break to the player: there is no player Break meter (D-009)
                guardPressure = spec.Guardable ? spec.GuardPressure : 0f,
                perfectGuardBreak = spec.PerfectGuardBreak,
                interruptClass = spec.InterruptClass.ToString(),
                damageClass = spec.DamageClass.ToString(),
                punishClass = spec.PunishClass.ToString(),
                deflectable = spec.Deflectable.ToString(),
                unguardable = !spec.Guardable,
                accessibilityCue = spec.AccessibilityCueId ?? "",
                hitStop = spec.HitStopSeconds,
                impulse = spec.CameraImpulse,
                impulseCategory = spec.ImpulseCategory,   // AttackDefinition.Apply clamps to 0..5
                arc = new CatalogArc { kind = "None" },
                knockback = new CatalogKnockback { metres = spec.KnockbackMetres, seconds = spec.KnockbackSeconds, direction = "AwayFromAttacker" },
                qaTags = new[] { "placeholder-hit-geometry" },
                notes = notes,
            };
            AttackDefinition def = ScriptableObject.CreateInstance<AttackDefinition>();
            def.name = spec.Id ?? "boss.attack";
            def.Apply(row);
            def.SetHitShapes(volume.Bake(0, active), 0f, "");
            return def;
        }

        /// <summary>Destroys definitions this factory created (play mode and edit mode both).</summary>
        public static void Destroy(AttackDefinition[] defs)
        {
            if (defs == null) return;
            for (int i = 0; i < defs.Length; i++)
            {
                if (defs[i] == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(defs[i]);
                else UnityEngine.Object.DestroyImmediate(defs[i]);
            }
            Array.Clear(defs, 0, defs.Length);
        }

        public static void Destroy(BossAttackBundle bundle)
        {
            if (bundle == null) return;
            Destroy(bundle.Steps);
            Destroy(bundle.Hazards);
        }
    }
}
