// Bellwrought.Bosses.Morrowfang — every authored step of MorrowfangAttackTable compiled into the Combat AttackDefinition
// the CombatResolver needs (SHARED_CONTRACTS section 8: "boss step ids resolve to AttackDefinitions"). This is the file
// that makes Morrowfang able to hurt the player at all; before Wave D nothing built these and every swing was scenery.
//
// The numbers come from MorrowfangAttackTable, which is and stays the single source of truth for the fight. The timing
// comes from the SAME StepRuntime ticks the BossStateMachine schedules, taken off the live BossRuntime rather than
// re-derived from seconds, so the definition's active window is the machine's active window by construction.
//
// The hit GEOMETRY is still a synthesized placeholder and still says so on every definition (qaTag
// "placeholder-hit-geometry", HitShapeSource.Synthesized). D-7 changed WHICH placeholder: D-6 gave every step of every
// boss the same frontal capsule, and the measurement it invited (MorrowfangBranchReachTests) found four of eleven
// branches unable to produce a single HitRequest anywhere inside their own engagement band. A bite, a paw sweep, a
// landing, a charging shoulder, a dragged chain and a floor ring are six shapes, and they are now six shapes. When the
// art agent's clips land, HitShapeBaker replaces the synthesizer here and the rest of this file does not move.
//
// Every dimension below is a PLACEHOLDER chosen to sit inside the authored engagement band it has to cover, and each
// one says which authored number it is derived from. None of them is measured off a model, because there is no model
// yet; that is precisely what makes them placeholders rather than data.
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Core;

namespace Bellwrought.Bosses.Morrowfang
{
    public static class MorrowfangAttackDefinitions
    {
        // ---------------------------------------------------------------- impact (Wave F, F-5)
        //
        // These six were the whole of the fight's impact data: two hit-stop values split only by DamageClass, two
        // impulses, and ONE knockback pair for all twenty steps. SpecFor no longer reads them — it derives a per-step
        // profile from each step's own authored force (Bellwrought.Combat.ImpactProfile) — and they are kept because
        // ImpactProfile's ceilings ARE these values: the derived table can never ask for more hit-stop or more impulse
        // than the flat pair already shipped, which is what makes F-5 differentiation rather than added juice.
        // MorrowfangImpactProfileTests pins that equality so neither side can move alone.

        /// <summary>Historic flat hit-stop (BALANCE: light 0.05 s, heavy 0.09 s at DamageClass.High). Superseded; 0.09 is ImpactProfile's ceiling.</summary>
        public const float HitStopLightSeconds = 0.05f;
        public const float HitStopHeavySeconds = 0.09f;
        /// <summary>Historic flat camera impulse. Superseded; 0.20 and 0.38 are ImpactProfile's per-category ceilings and CombatRulesDefinition's caps.</summary>
        public const float ImpulseLight = 0.20f;
        public const float ImpulseHeavy = 0.38f;
        /// <summary>Historic flat knockback, applied identically to a jaw snap and a shoulder charge. Superseded by the derived per-step distance.</summary>
        public const float KnockbackMetres = 0.55f;
        public const float KnockbackSeconds = 0.18f;

        // ---------------------------------------------------------------- placeholder geometry (D-7)

        /// <summary>Jaw: it leaves the body at the neck and closes at the muzzle. Far end 2.10 m + 0.38 radius = 2.48 m of reach,
        /// against Bell-Jaw Snap's 0–2.6 m band and its authored 0.55 m lunge.</summary>
        public const float BiteInnerMetres = 0.55f;
        public const float BiteLengthMetres = 1.55f;
        public const float BiteRadiusMetres = 0.38f;
        /// <summary>The jaw is at the head, not the shoulder: below MorrowfangTuning.ChestHeight (1.45).</summary>
        public const float BiteHeightMetres = 1.25f;

        /// <summary>Foreclaw: a paw sweeping low and wide. Far end 2.50 m + 0.42 = 2.92 m, against a 0–3.4 m band and a 0.9 m lunge.</summary>
        public const float RakeInnerMetres = 0.60f;
        public const float RakeLengthMetres = 1.90f;
        public const float RakeRadiusMetres = 0.42f;
        /// <summary>A forepaw passes below the chest.</summary>
        public const float RakeHeightMetres = 1.10f;

        /// <summary>Landing: radial about the boss, bodyRadius + 0.45, so a leap that lands beside the player misses equally on every side.</summary>
        public const float LandingRadiusBeyondBodyMetres = 0.45f;
        public const float LandingHeightMetres = 1.20f;

        /// <summary>Charging shoulder: a bar across the front of the chest, bodyRadius ahead of the root, 0.85 m to each side.</summary>
        public const float RushForwardMetres = MorrowfangTuning.BodyRadius;
        public const float RushHalfWidthMetres = 0.85f;
        public const float RushRadiusMetres = 0.50f;
        public const float RushHeightMetres = 1.00f;

        /// <summary>Chain: it leaves the collar clear of the body and lies on the stone, low enough to dodge over.</summary>
        public const float ChainInnerMetres = 0.90f;
        public const float ChainLengthMetres = 3.50f;
        public const float ChainRadiusMetres = 0.28f;
        public const float ChainHeightMetres = 0.22f;
        /// <summary>
        /// Degrees from the body's own forward at which the trailing chain lies: behind, leaning into the turn. The SIGN
        /// follows the sign of the authored arc, because the inside of the turn swaps sides with it - Dragging Circle
        /// sweeps +225 degrees and Chain Reversal's return sweeps -160, and a fixed side would put the chain on the
        /// outside of one of them. With the body turning along its own path (SweepAroundBody) the centre of the arc sits
        /// at local +X for a positive sweep, so 135 degrees is "behind, leaning towards it".
        /// </summary>
        public const float ChainTrailDegrees = 135f;

        /// <summary>The collar itself striking the stone: a small radial event at the hound's feet, continuous with the ring that leaves it.</summary>
        public const float CollarStrikeRadiusMetres = MorrowfangTuning.BodyRadius + 0.25f;
        public const float CollarStrikeHeightMetres = 0.50f;
        /// <summary>Ring: leaves where the collar strike ends, so there is no gap and no overlap between the two volumes.</summary>
        public const float RingStartRadiusMetres = CollarStrikeRadiusMetres;
        public const float RingHeightMetres = 0.18f;

        /// <summary>Shards: 3 lanes x 4, per §16.7. Collision 0.22 against 0.30 of art = 0.73 (SHARED_CONTRACTS §4 wants ≤ 0.80).</summary>
        public const int ShardLanes = 3;
        public const int ShardsPerLane = 4;
        public const float ShardLaneSpreadDegrees = 60f;
        public const float ShardSpacingMetres = 0.9f;
        public const float ShardSpeedMetresPerSecond = 14f;
        public const float ShardCollisionRadiusMetres = 0.22f;
        public const float ShardArtRadiusMetres = 0.30f;
        public const float ShardMaxRangeMetres = 12f;
        public const float ShardHeightMetres = 0.55f;

        /// <summary>Ticks a ring stays alive: the time it needs to cross from the collar strike to its authored maximum radius.</summary>
        public static int RingLifeTicks
        {
            get
            {
                int t = Sim.TicksFromSeconds((MorrowfangAttackTable.RingMaxRadiusMetres - RingStartRadiusMetres) / MorrowfangAttackTable.RingSpeedMetresPerSecond);
                return t < 1 ? 1 : t;
            }
        }

        /// <summary>Ticks a shard volley stays alive: the LAST shard of a lane still has to cross the range.</summary>
        public static int ShardLifeTicks
        {
            get
            {
                float last = ShardMaxRangeMetres + (ShardsPerLane - 1) * ShardSpacingMetres;
                int t = Sim.TicksFromSeconds(last / ShardSpeedMetresPerSecond);
                return t < 1 ? 1 : t;
            }
        }

        /// <summary>
        /// One definition per step id the runtime can actually run. Built from the runtime's own branches so a step that
        /// exists in the assets but not in the table is reported rather than silently unhittable.
        /// </summary>
        public static BossAttackBundle Build(BossRuntime runtime)
        {
            List<AttackDefinition> steps = new List<AttackDefinition>(24);
            List<AttackDefinition> hazards = new List<AttackDefinition>(24);
            List<int> hazardTicks = new List<int>(24);
            List<int> hazardProjectiles = new List<int>(24);
            List<bool> hazardPeak = new List<bool>(24);
            HashSet<int> seen = new HashSet<int>();

            if (runtime != null)
            {
                for (int b = 0; b < runtime.Branches.Length; b++)
                {
                    BranchRuntime branch = runtime.Branches[b];
                    MorrowfangBranch row = MorrowfangAttackTable.Find(branch.Id);
                    for (int i = 0; i < branch.Steps.Length; i++)
                    {
                        StepRuntime step = branch.Steps[i];
                        if (!seen.Add(step.AttackIdHash)) continue;
                        MorrowfangStep authored = row != null && i < row.Steps.Length ? row.Steps[i] : null;
                        if (authored == null || authored.AttackId != step.AttackId) authored = FindStep(row, step.AttackId);
                        if (authored == null)
                        {
                            DevLog.Warn("Morrowfang", "step '" + step.AttackId + "' has no row in MorrowfangAttackTable; it gets no damage numbers and cannot hit");
                            continue;
                        }
                        BossAttackSpec spec = SpecFor(step, authored, row, runtime);
                        steps.Add(BossAttackFactory.Create(spec));
                        hazards.Add(BossAttackFactory.CreateHazard(spec));
                        hazardTicks.Add(spec.HazardTicks);
                        hazardProjectiles.Add(spec.HazardProjectiles);
                        hazardPeak.Add(spec.HazardUsesPeakBudget);
                    }
                }
            }
            return new BossAttackBundle(steps.ToArray(), hazards.ToArray(), hazardTicks.ToArray(), hazardProjectiles.ToArray(), hazardPeak.ToArray());
        }

        private static MorrowfangStep FindStep(MorrowfangBranch row, string attackId)
        {
            if (row == null) return null;
            for (int i = 0; i < row.Steps.Length; i++) if (row.Steps[i].AttackId == attackId) return row.Steps[i];
            return null;
        }

        /// <summary>The authored row plus the machine's own window length, in ticks, plus the shape the step actually is.</summary>
        public static BossAttackSpec SpecFor(StepRuntime step, MorrowfangStep authored, MorrowfangBranch branch, BossRuntime runtime)
        {
            // Wave F (F-5). What the hit is WORTH is derived per step from its own authored guard pressure, interrupt
            // class and damage class, instead of the four flat constants above: every one of these twenty steps used to
            // ask for 0.55 m of knockback over 0.18 s and one of two hit-stop values, so a jaw snap and a fourteen-metre
            // shoulder charge landed with identical weight. The derivation, its anchors and their sources live in
            // Bellwrought.Combat.ImpactProfile, which is boss-agnostic; nothing about the feel of a hit is decided here.
            ImpactProfile impact = ImpactProfile.ForStep(authored.GuardPressure, authored.InterruptClass, authored.DamageClass);
            float chest = runtime != null ? runtime.ChestHeight : MorrowfangTuning.ChestHeight;
            float bodyRadius = runtime != null ? runtime.BodyRadius : MorrowfangTuning.BodyRadius;
            BossAttackSpec spec = new BossAttackSpec
            {
                Id = step.AttackId,
                BossId = MorrowfangIds.BossId,
                // The machine holds the window open for [activeStart, activeEnd); the definition's window is its length.
                ActiveTicks = step.ActiveEndTicks - step.ActiveStartTicks,
                Damage = authored.Damage,
                GuardPressure = authored.GuardPressure,
                PerfectGuardBreak = authored.PerfectGuardBreak,
                Guardable = authored.Guardable,
                Deflectable = authored.Deflectable,
                DamageClass = authored.DamageClass,
                InterruptClass = authored.InterruptClass,
                PunishClass = PunishClass.Medium,
                KnockbackMetres = impact.KnockbackMetres,
                KnockbackSeconds = impact.KnockbackSeconds,
                HitStopSeconds = impact.HitStopSeconds,
                CameraImpulse = impact.CameraImpulse,
                ImpulseCategory = impact.ImpulseCategory,
                AccessibilityCueId = authored.AccessibilityCueId,
                Volume = BossHitVolume.Default(chest, bodyRadius),
            };
            ApplyShape(ref spec, authored, branch, bodyRadius);
            return spec;
        }

        /// <summary>
        /// What the step IS, in volumes. The classification is by authored MOTION and by projectile count, never by a
        /// string list of ids — a new step with a Rush motion gets a charging shoulder without anyone remembering to add
        /// it here, and a step that declares projectiles gets a volley whether or not someone wrote its geometry down.
        /// The one id-shaped case is the ring, which has no motion of its own and no projectiles: it is recognised by its
        /// branch's anti-repeat group, which is the authored fact that says "this is a toll".
        /// </summary>
        private static void ApplyShape(ref BossAttackSpec spec, MorrowfangStep authored, MorrowfangBranch branch, float bodyRadius)
        {
            if (authored.ProjectileCount > 0)
            {
                // A shard volley IS the spawned thing, from the tick it leaves the fracture. The body carries no volume
                // of its own: giving it one too would put two identical volleys in the world for the five ticks of the
                // step's window - harmless to damage (they share one instance) but a duplicate in the overlay and in the
                // analysis ledger, which are supposed to show what swept.
                spec.Volume = BossHitVolume.Nothing();
                spec.HazardVolume = BossHitVolume.LaneVolley(ShardHeightMetres, ShardLanes, ShardsPerLane, ShardLaneSpreadDegrees,
                    ShardSpacingMetres, ShardSpeedMetresPerSecond, ShardCollisionRadiusMetres, ShardMaxRangeMetres, ContactBand.Shaft);
                spec.HazardTicks = ShardLifeTicks;
                spec.HazardProjectiles = authored.ProjectileCount;
                spec.HazardUsesPeakBudget = branch != null && branch.UsesPeakBudget;
                return;
            }

            MorrowfangMotionKind kind = authored.Motion != null ? authored.Motion.Kind : MorrowfangMotionKind.None;
            switch (kind)
            {
                case MorrowfangMotionKind.Pounce:
                    spec.Volume = BossHitVolume.GroundImpact(LandingHeightMetres, bodyRadius + LandingRadiusBeyondBodyMetres, ContactBand.Head);
                    return;
                case MorrowfangMotionKind.Rush:
                    spec.Volume = BossHitVolume.BodyFront(RushHeightMetres, RushForwardMetres, RushHalfWidthMetres, RushRadiusMetres, ContactBand.Head);
                    return;
                case MorrowfangMotionKind.Arc:
                    // The chain, not the body (§16.5 "the hound body does not also deal arbitrary contact damage"). It lies
                    // at a fixed angle behind the hound and is carried round by the body, which turns along its own
                    // authored path (MorrowfangTracking.SweepAroundBody) — so in the root frame it does not move at all.
                    float side = authored.Motion.ArcDegrees >= 0f ? 1f : -1f;
                    spec.Volume = BossHitVolume.FloorTrail(ChainHeightMetres, ChainInnerMetres, ChainLengthMetres, ChainRadiusMetres,
                        ChainTrailDegrees * side, 0f, ContactBand.Shaft);
                    return;
                case MorrowfangMotionKind.Lunge:
                    // A bite and a paw sweep are both lunges; the paw is the one that sweeps. The sweep is taken from the
                    // branch's own authored half-width (§15.3 AngleBand), which is the only authored angle a step has.
                    bool sweeping = authored.ActiveEndSeconds - authored.ActiveStartSeconds >= RakeSweepMinimumSeconds;
                    if (sweeping)
                    {
                        float sweep = branch != null ? branch.AngleHalfWidthDegrees * 2f : 0f;
                        if (sweep > 180f) sweep = 180f;
                        spec.Volume = BossHitVolume.Frontal(RakeHeightMetres, RakeInnerMetres, RakeLengthMetres, RakeRadiusMetres, sweep, ContactBand.Head);
                    }
                    else
                    {
                        spec.Volume = BossHitVolume.Frontal(BiteHeightMetres, BiteInnerMetres, BiteLengthMetres, BiteRadiusMetres, 0f, ContactBand.Head);
                    }
                    return;
                case MorrowfangMotionKind.None:
                    // No motion and no projectiles: the tolls. The collar strikes the stone (a small radial event at the
                    // hound's feet) and throws a ring that keeps going after the step's 0.06 s window has closed. The ring
                    // starts exactly where the strike ends, so the two are continuous and, sharing one instance, can
                    // never both hit the same player.
                    spec.Volume = BossHitVolume.GroundImpact(CollarStrikeHeightMetres, CollarStrikeRadiusMetres, ContactBand.Shaft);
                    spec.HazardVolume = BossHitVolume.Ring(RingHeightMetres, RingStartRadiusMetres, MorrowfangAttackTable.RingSpeedMetresPerSecond,
                        MorrowfangAttackTable.RingMaxRadiusMetres, MorrowfangAttackTable.RingCollisionThicknessMetres,
                        BossHitVolume.DefaultRingSegments, ContactBand.Shaft);
                    spec.HazardTicks = RingLifeTicks;
                    spec.HazardProjectiles = 0;   // a floor pattern, not a projectile: §15.9 counts projectiles on screen
                    return;
                default:
                    // Nothing in the authored table reaches here (Retreat is only ever a PreMotion). Keep the framework
                    // default rather than inventing a shape for a motion kind nobody has authored an attack for.
                    return;
            }
        }

        /// <summary>An active window at least this long is a sweep, not a snap: the rakes author 0.25 s, the bites 0.12 s.</summary>
        public const float RakeSweepMinimumSeconds = 0.18f;
    }
}
