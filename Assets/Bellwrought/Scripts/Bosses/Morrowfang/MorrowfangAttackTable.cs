// Bellwrought.Bosses.Morrowfang — the complete §15.3 telegraph specification for every Morrowfang attack, as pure data.
//
// This file is the single source of truth for the fight's numbers. The editor generator writes BranchDefinition,
// PhaseDefinition and Combat AttackDefinition assets FROM this table; the EditMode tests assert AGAINST this table; the
// runtime driver reads tracking and motion FROM this table. There is no second place to change a number.
//
// Sources, per row: spec §16.5 / §16.6 / §16.7 (damage, guard pressure, deflectability, the pinned durations),
// Docs/BALANCE.md §7.1 (the transcribed ledger), Docs/WaveA/A4 §5.1/§5.2 (bands, cooldowns, weights, the rates).
// Where A4 and the universal contract disagreed, the contract won and the deviation is recorded in the row comment.
using System.Collections.Generic;

namespace Bellwrought.Bosses.Morrowfang
{
    /// <summary>One authored step of a branch: every §15.3 field that is not branch-wide.</summary>
    public sealed class MorrowfangStep
    {
        public string AttackId = "";
        /// <summary>Wind-up. The branch is frozen when the FIRST step's tell begins (§15.4).</summary>
        public float TellSeconds = 0.5f;
        /// <summary>Authored pause before this step (0 on the first step). Rake–Bite Delay = 0.34 (§16.5).</summary>
        public float GapBeforeSeconds = 0f;
        /// <summary>Active hit window, seconds after this step's tell ends.</summary>
        public float ActiveStartSeconds = 0f;
        public float ActiveEndSeconds = 0.12f;
        /// <summary>Honest recovery (§15.6). Used when this is the last step actually executed.</summary>
        public float RecoverySeconds = 0.6f;
        /// <summary>What the recovery shows the player, in the animation's own terms (§15.6 vocabulary).</summary>
        public string RecoveryReads = "";

        public float Damage = 0f;
        public float GuardPressure = 0f;
        /// <summary>Break dealt TO Morrowfang by a perfect guard on this step (§16.5 rake = 24; A4 bite = 18, chain = 12).</summary>
        public float PerfectGuardBreak = 0f;

        public DeflectableBy Deflectable = DeflectableBy.PerfectGuard;
        public bool Guardable = true;
        public DamageClass DamageClass = DamageClass.Medium;
        public InterruptClass InterruptClass = InterruptClass.Medium;

        /// <summary>Hostile projectiles this step spawns (Broken Toll shard lanes = 12).</summary>
        public int ProjectileCount = 0;

        public StepConditionKind Condition = StepConditionKind.Always;
        public float ConditionMin = 0f;
        public float ConditionMax = 0f;
        /// <summary>Half-width of the middle-link cone (H-R3 R6: ComboRepeat successAngle 90, ComboFinal 180).</summary>
        public float ConditionAngleHalfWidthDegrees = MorrowfangAttackTable.MiddleLinkConeHalfWidthDegrees;

        public MorrowfangTracking Tracking = new MorrowfangTracking();
        public MorrowfangMotion Motion = new MorrowfangMotion();

        /// <summary>
        /// Optional displacement that runs BEFORE this step's tell ends (its seconds are negative, measured from the same
        /// body start). The frenzy's backward retreat lives here: it is movement inside the authored gap, not an attack,
        /// so it needs no active window and mints no hit instance.
        /// </summary>
        public MorrowfangMotion PreMotion = null;

        /// <summary>
        /// Per-step branch cue override (A4 §9). Empty inherits the branch's. An undeflectable melee step that is not the
        /// first must set it: the branch-level cue announces step 0, so a later unguardable step needs its own tell.
        /// </summary>
        public string CueId = "";
        public AccessibilityTag AccessibilityTag = AccessibilityTag.None;
        public CueSeverity CueSeverity = CueSeverity.Medium;

        /// <summary>Cue ids carried onto the AttackDefinition (audio / vfx / floor / camera / accessibility, §15.3).</summary>
        public string AudioCueId = "";
        public string VfxCueId = "";
        public string FloorCueId = "";
        public string CameraCueId = "";
        public string AccessibilityCueId = "";

        /// <summary>Total step length from its own tell start to the end of its active window.</summary>
        public float BodySeconds => TellSeconds + ActiveEndSeconds;
    }

    /// <summary>One authored branch: the branch-wide half of §15.3 plus its ordered steps.</summary>
    public sealed class MorrowfangBranch
    {
        public string BranchId = "";
        /// <summary>1 or 2. Phase Two's pool also holds the unchanged Phase One branches (§16.7).</summary>
        public int Phase = 1;
        public string AntiRepeatGroup = "";
        public BranchTag Tags = BranchTag.None;
        public PunishClass Punish = PunishClass.Medium;

        public float DistanceMin = 0f;
        public float DistanceMax = 4f;
        public float AngleHalfWidthDegrees = 180f;
        public float CooldownSeconds = 2f;
        public float BaseWeight = 20f;

        public bool NoConsecutive = false;
        public string[] ForbiddenPredecessors = new string[0];
        public string[] ForbiddenSuccessors = new string[0];
        public bool RequiresLineOfSight = false;
        public bool HealPunishOnly = false;
        public float RequiredRunwayForward = 0f;
        public bool UsesPeakBudget = false;

        /// <summary>0-100 chance of a spacing beat after this branch ends (H-R3 R18). Per-row reasons on each branch.</summary>
        public int RestOdds = MorrowfangAttackTable.RestOddsAttack;
        /// <summary>The boss walks at its own authored move speed while this branch's first tell runs (Wave H / H4).</summary>
        public bool TellStride = false;
        /// <summary>The stride never closes past this separation; authored as DistanceMin, or the body radius where that is zero.</summary>
        public float TellStrideStopMetres = 0f;

        public string CueId = "";
        public AccessibilityTag AccessibilityTag = AccessibilityTag.None;
        public CueSeverity CueSeverity = CueSeverity.Medium;

        /// <summary>What the tell shows, in the animation's own terms (§15.3 "Wind-up"; §16.5 tell prose).</summary>
        public string TellReads = "";
        /// <summary>Why this attack exists in the kit (§15.2 family and the design purpose it serves).</summary>
        public string Purpose = "";

        public MorrowfangStep[] Steps = new MorrowfangStep[0];

        public bool Has(BranchTag tag) => (Tags & tag) != 0;

        public int TotalProjectiles
        {
            get { int n = 0; for (int i = 0; i < Steps.Length; i++) n += Steps[i].ProjectileCount; return n; }
        }

        /// <summary>Seconds from the first tell to the end of the last active window (recovery excluded).</summary>
        public float BodySeconds
        {
            get
            {
                float t = 0f;
                for (int i = 0; i < Steps.Length; i++) t += Steps[i].GapBeforeSeconds + Steps[i].BodySeconds;
                return t;
            }
        }

        /// <summary>Longest the branch can occupy the boss, including the final recovery.</summary>
        public float TotalSeconds => BodySeconds + (Steps.Length == 0 ? 0f : Steps[Steps.Length - 1].RecoverySeconds);

        public bool AnyUndeflectableMelee
        {
            get
            {
                for (int i = 0; i < Steps.Length; i++)
                    if (Steps[i].Deflectable == DeflectableBy.None && Steps[i].ProjectileCount == 0) return true;
                return false;
            }
        }
    }

    public static class MorrowfangAttackTable
    {
        // ------------------------------------------------------------------ shared authored constants

        /// <summary>Ring 1 → ring 2 in Phase One (§16.5). Post-hit protection is 0.48 s (BALANCE §1), so a player caught by
        /// ring 1 is protected for all but the last 0.04 s of the gap. Recorded as a tuning risk, not silently retuned.</summary>
        public const float CollarTollRingGapSeconds = 0.52f;
        /// <summary>Ring 1 → ring 2 in Phase Two (§16.7 "a second ring after 0.60 seconds").</summary>
        public const float BrokenTollRingGapSeconds = 0.60f;
        /// <summary>The authored pause that makes Rake–Bite Delay punish an automatic counter (§16.5).</summary>
        public const float RakeBitePauseSeconds = 0.34f;
        /// <summary>Every pounce leap: fixed flight, speed varies with range. See the row comment on Chain Pounce.</summary>
        public const float PounceFlightSeconds = 0.44f;
        /// <summary>Landing damage event length. One event, no second shockwave (§16.5).</summary>
        public const float PounceLandingWindowSeconds = 0.12f;
        /// <summary>Ring expansion (A4 §5.1): 9 m/s to 8.5 m, collision 0.35 m against 0.50 m of art (ratio 0.70 ≤ 0.8).</summary>
        public const float RingSpeedMetresPerSecond = 9f;
        public const float RingMaxRadiusMetres = 8.5f;
        public const float RingCollisionThicknessMetres = 0.35f;
        public const float RingArtThicknessMetres = 0.50f;
        /// <summary>Shoulder Rush run speed (A4 §5.1).</summary>
        public const float RushSpeedMetresPerSecond = 13f;
        public const float RushMaxDistanceMetres = 14f;

        // ------------------------------------------------------------------ Wave H / H4 authored constants

        /// <summary>
        /// H-R3 R6, from the reference implementations of the shared combo goals: `ComboRepeat successAngle = 90`,
        /// `ComboFinal successAngle = 180`. A middle link only comes out while the player is inside +/-90 degrees of the
        /// boss's facing; the finisher always comes out. That pair is the whole of "strings self-terminate
        /// geometrically", and the reason the finisher is the silhouette players learn as "it's ending".
        /// </summary>
        public const float MiddleLinkConeHalfWidthDegrees = 90f;

        /// <summary>
        /// H-R3 R18 [DATA]: in Gyoubu Oniwa every ATTACK act returns `GetWellSpace_Odds = 100` and every REPOSITIONING
        /// act returns 0, so a spacing beat always follows an attack and never follows another spacing beat. Morrowfang
        /// takes the same pair; the three branches that carry 0 each say why on their own row.
        /// </summary>
        public const int RestOddsAttack = 100;
        public const int RestOddsNone = 0;

        /// <summary>
        /// The tell stride's stop distance where a branch's own DistanceMin is zero: the boss's body radius. No new
        /// magnitude enters the fight - a hound cannot be closer to anything than its own body.
        /// </summary>
        public const float TellStrideBodyStopMetres = MorrowfangTuning.BodyRadius;

        /// <summary>
        /// WAVE H / H4 - THE RUSH'S ACTIVE-STEERING CAP, RE-DERIVED. A4 authored 25 degrees.
        ///
        /// H-R3 R22 is explicit that an attack meant to be dodged BY DIRECTION is authored to zero tracking, and the
        /// audit of all twenty steps found 18 already at 0/0 - the two rushes were the exception, and 25 degrees was
        /// too much to be the exception §16.5 describes ("can be side-stepped by a player who commits early"). Worst
        /// case, a run that spends its whole correction budget up front redirects the rest of its own authored 14 m by
        /// 14 x sin(theta) metres of lateral; for that to stay under one roll of the player's authored travel
        /// (dodgeTravelMetres 2.58, Data/Weapons/attacks.json) needs sin(theta) &lt;= 0.1843, i.e. theta &lt;= 10.62
        /// degrees. 10 is the whole degree under that bound. The steering WINDOW does not move, so "moderate during the
        /// first third" still reads as moderate; the budget is simply spent inside 0.083 s of it.
        /// </summary>
        public const float RushActiveCorrectionCapDegrees = 10f;

        private static MorrowfangBranch[] _all;

        /// <summary>Every authored branch, Phase One first, in the order the phase pools list them (asset order = roulette tie-break).</summary>
        public static MorrowfangBranch[] All
        {
            get
            {
                if (_all == null) _all = Build();
                return _all;
            }
        }

        public static MorrowfangBranch Find(string branchId)
        {
            MorrowfangBranch[] all = All;
            for (int i = 0; i < all.Length; i++) if (all[i].BranchId == branchId) return all[i];
            return null;
        }

        /// <summary>Branch ids in Phase One's pool (§16.5).</summary>
        public static readonly string[] PhaseOnePool =
        {
            MorrowfangIds.BellJawSnap,
            MorrowfangIds.ForeclawRake,
            MorrowfangIds.RakeBiteDelay,
            MorrowfangIds.ChainPounce,
            MorrowfangIds.DraggingCircle,
            MorrowfangIds.CollarToll,
            MorrowfangIds.ShoulderRush,
        };

        /// <summary>
        /// Phase Two's pool (§16.7): the Phase One kit MINUS Collar Toll, which Broken Toll replaces, PLUS the four
        /// Phase Two branches. Dragging Circle stays; Chain Reversal is its transformation and shares its group.
        /// </summary>
        public static readonly string[] PhaseTwoPool =
        {
            MorrowfangIds.BellJawSnap,
            MorrowfangIds.ForeclawRake,
            MorrowfangIds.RakeBiteDelay,
            MorrowfangIds.ChainPounce,
            MorrowfangIds.DraggingCircle,
            MorrowfangIds.ShoulderRush,
            MorrowfangIds.TwinPounce,
            MorrowfangIds.BrokenToll,
            MorrowfangIds.ChainReversal,
            MorrowfangIds.FirstTollFrenzy,
        };

        public static bool PhaseOneContains(string branchId) => Contains(PhaseOnePool, branchId);
        public static bool PhaseTwoContains(string branchId) => Contains(PhaseTwoPool, branchId);

        private static bool Contains(string[] pool, string id)
        {
            for (int i = 0; i < pool.Length; i++) if (pool[i] == id) return true;
            return false;
        }

        // ------------------------------------------------------------------ the table

        private static MorrowfangBranch[] Build()
        {
            List<MorrowfangBranch> b = new List<MorrowfangBranch>(11);

            // ---------------------------------------------------------- §16.5 Bell-Jaw Snap — quick check
            // Purpose (§16.5): a close-range check the player must answer every time, and the attack that teaches
            // "ordinary guard versus perfect guard" (§16.1). Cheap to punish, cheap to be punished by.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.BellJawSnap,
                RestOdds = RestOddsAttack,   // R18 [DATA] attack act. A quick check is exactly the beat DS3 spaces out (R4).
                TellStride = true, TellStrideStopMetres = TellStrideBodyStopMetres,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupSnap,
                Tags = BranchTag.QuickCheck,
                Punish = PunishClass.Light,
                DistanceMin = 0f, DistanceMax = 2.6f, AngleHalfWidthDegrees = 45f,
                CooldownSeconds = 1.6f, BaseWeight = 30f,
                CueId = MorrowfangIds.CueCollarClickOne,
                AccessibilityTag = AccessibilityTag.None,
                CueSeverity = CueSeverity.Low,
                TellReads = "mouth closes; head pulls six inches back; one dry click from the collar; weight shifts to the rear paws",
                Purpose = "quick check (§15.2) — the beat that teaches guard vs perfect guard",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.BellJawSnap,
                        TellSeconds = 0.42f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.12f,
                        RecoverySeconds = 0.58f,
                        RecoveryReads = "jaw held open past the player's line, head over-committed forward, one reorientation step back onto four paws",
                        Damage = 15f, GuardPressure = 18f, PerfectGuardBreak = 18f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking
                        {
                            // A4 §5.1 wrote 180 acq / 90 commit — 50%, which breaks A4's own §6 ceiling of 40% and the
                            // framework's fixed 0.4 factor. The contract wins: 180 acq gives 72 commit.
                            AcquisitionDegreesPerSecond = 180f,
                            ActiveCorrectionCapDegrees = 3f,   // §16.5 "low tracking after the jaw begins forward motion"
                            ActiveSteerSeconds = 0.04f, ActiveSteerDegreesPerSecond = 75f,
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Lunge,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 0.12f,
                            DistanceMetres = 0.55f,
                            PostContactSlideMetres = 0.18f,
                        },
                        AudioCueId = MorrowfangIds.CueCollarClickOne,
                        VfxCueId = MorrowfangIds.CueCollarClickOne,
                        CameraCueId = MorrowfangIds.CueCollarClickOne,
                        AccessibilityCueId = MorrowfangIds.CueCollarClickOne,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Foreclaw Rake — committed punishable strike
            // Purpose (§16.5): the broad dodge/guard test, and the highest-value perfect guard in Phase One (Break 24).
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.ForeclawRake,
                RestOdds = RestOddsAttack,   // R18 [DATA] attack act.
                TellStride = true, TellStrideStopMetres = TellStrideBodyStopMetres,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupRake,
                Tags = BranchTag.Committed | BranchTag.GuardPressure,
                Punish = PunishClass.Medium,
                DistanceMin = 0f, DistanceMax = 3.4f, AngleHalfWidthDegrees = 70f,
                CooldownSeconds = 2.0f, BaseWeight = 28f,
                CueId = MorrowfangIds.CueShoulderRise,
                CueSeverity = CueSeverity.Medium,
                TellReads = "near shoulder rises; paw opens; the chain swings opposite the attack direction (the chain names the side)",
                Purpose = "committed punishable strike (§15.2) — broad dodge/guard test; perfect guard rocks the shoulder without fully staggering",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.ForeclawRake,
                        TellSeconds = 0.55f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.25f,   // ≈125° sweep (§16.5)
                        RecoverySeconds = 0.85f,
                        RecoveryReads = "paw planted across the body, shoulder over-rotated past the swing, a reorientation step to square up again",
                        Damage = 22f, GuardPressure = 28f, PerfectGuardBreak = 24f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Medium, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 160f,   // commitment 64°/s
                            ActiveCorrectionCapDegrees = 0f,      // §16.5 "tracking ends before active contact"
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Lunge,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 0.18f,
                            DistanceMetres = 0.9f,
                            PostContactSlideMetres = 0.22f,
                        },
                        AudioCueId = MorrowfangIds.CueShoulderRise,
                        VfxCueId = MorrowfangIds.CueShoulderRise,
                        CameraCueId = MorrowfangIds.CueShoulderRise,
                        AccessibilityCueId = MorrowfangIds.CueShoulderRise,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Rake–Bite Delay — delayed rhythm
            // Purpose (§16.5): punish the automatic immediate counterattack. The whole two-step branch is chosen before
            // the rake tell begins (§15.4), and the TWO-click collar cue is what tells the player which branch this is.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.RakeBiteDelay,
                RestOdds = RestOddsAttack,   // R18 [DATA] attack act.
                TellStride = true, TellStrideStopMetres = TellStrideBodyStopMetres,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupRake,   // shares `rake`, so it can never follow Foreclaw Rake directly
                Tags = BranchTag.DelayedRhythm | BranchTag.Committed,
                Punish = PunishClass.Medium,
                DistanceMin = 0f, DistanceMax = 3.2f, AngleHalfWidthDegrees = 60f,
                CooldownSeconds = 5.0f, BaseWeight = 16f,
                CueId = MorrowfangIds.CueCollarClickTwo,
                CueSeverity = CueSeverity.Medium,
                TellReads = "the rake tell, but the collar gives TWO clicks instead of one — the branch is readable before the first paw moves",
                Purpose = "delayed rhythm attack (§15.2) — punishes the reflex counter after a rake",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.RakeBiteDelayRake,
                        TellSeconds = 0.55f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.25f,
                        RecoverySeconds = 0f,   // inner step: the authored pause follows, not a recovery
                        RecoveryReads = "(inner step — the 0.34 s pause is the recovery the player is being tempted by)",
                        Damage = 22f, GuardPressure = 28f, PerfectGuardBreak = 24f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Medium, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 160f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Lunge,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 0.18f,
                            DistanceMetres = 0.9f, PostContactSlideMetres = 0.22f,
                        },
                        AudioCueId = MorrowfangIds.CueCollarClickTwo,
                        VfxCueId = MorrowfangIds.CueShoulderRise,
                        AccessibilityCueId = MorrowfangIds.CueCollarClickTwo,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.RakeBiteDelayBite,
                        GapBeforeSeconds = RakeBitePauseSeconds,   // 0.34 s authored pause (§16.5)
                        TellSeconds = 0.10f,                       // fresh short acquisition, then lock (A4 §5.1)
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.12f,
                        // A4 §5.1 authored 0.72 s. Raised to 0.82 s because the branch's entire purpose is to reward
                        // waiting through the delay, and 0.72 s does not fit the Medium punish it advertises: a Vigil
                        // light reaches recovery at 0.58 s and a light chain opener needs 0.80 s. Caught by
                        // Recovery_IsLongEnoughForThePunishItAdvertises. Sits between the snap (0.58) and the rake (0.85).
                        RecoverySeconds = 0.82f,
                        RecoveryReads = "head thrown across the far side, neck extended past balance, a full reorientation step to face the player again",
                        Damage = 15f, GuardPressure = 18f, PerfectGuardBreak = 18f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 120f,   // commitment 48°/s over the 0.10 s tell
                            ActiveCorrectionCapDegrees = 0f,
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Lunge,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 0.12f,
                            DistanceMetres = 0.6f, PostContactSlideMetres = 0.18f,
                        },
                        AudioCueId = MorrowfangIds.CueCollarClickOne,
                        VfxCueId = MorrowfangIds.CueCollarClickOne,
                        AccessibilityCueId = MorrowfangIds.CueCollarClickTwo,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Chain Pounce — gap closer / recovery punish
            // Purpose (§16.5): close distance and punish a slow recovery; the attack that teaches "the difference between
            // early tracking and committed movement" (§16.1).
            //
            // DEVIATION, recorded: the spec authors "Flight 0.34–0.48 s by distance". The framework freezes every step's
            // timings at selection, so a distance-varying flight time would put the landing damage event away from the
            // moment of touchdown — damage outside visible contact, which §15.4 forbids. The flight is therefore FIXED at
            // 0.44 s and the SPEED varies with range instead (4.5 m → 10.2 m/s, 11 m → 25.0 m/s, against the spec's own
            // implied 13.2–22.9 m/s). Touchdown and the damage event are the same instant by construction.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.ChainPounce,
                RestOdds = RestOddsAttack,   // No stride: §16.5 authors this tell as a COIL ("chest lowers; rear legs compress"), not a step. It leads its landing point instead - see MorrowfangTracking.LeadsTargetByWindUpDrift.
                TellStride = false,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupPounce,
                Tags = BranchTag.GapCloser | BranchTag.Committed | BranchTag.HealPunish | BranchTag.Undeflectable,
                Punish = PunishClass.Heavy,
                DistanceMin = 4.5f, DistanceMax = 11.0f, AngleHalfWidthDegrees = 60f,
                CooldownSeconds = 3.5f, BaseWeight = 34f,
                RequiredRunwayForward = 6.0f,
                CueId = BranchDefinition.BrokenRingFloorCue,      // shared undeflectable cue (SHARED_CONTRACTS §8)
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "chest lowers; rear legs compress; the chain draws taut across the floor; the broken-ring cue appears under the launch line; a low rising bell tone",
                Purpose = "gap closer and recovery punish (§15.2) — teaches that a locked direction can be side-stepped",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.ChainPounce,
                        TellSeconds = 0.74f,
                        ActiveStartSeconds = PounceFlightSeconds,
                        ActiveEndSeconds = PounceFlightSeconds + PounceLandingWindowSeconds,
                        // §16.5 authors 1.15 s on a miss and A4 0.85 s on a hit. The framework has one recovery per step
                        // and a punish window must never end before the animation recovers (§15.6), so the LONGER value is
                        // authored for both. Erring long is always safe; erring short steals a punish the player earned.
                        RecoverySeconds = 1.15f,
                        RecoveryReads = "forelegs splayed on the landing, chest low and past balance, chain slack on the floor, a heavy push back up to standing",
                        Damage = 28f, GuardPressure = 42f,
                        Deflectable = DeflectableBy.None,
                        DamageClass = DamageClass.High, InterruptClass = InterruptClass.Heavy,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 200f,        // commitment 80°/s
                            LockLeadSecondsBeforeTellEnd = 0.15f,
                            LeadsTargetByWindUpDrift = true,   // Wave H / H4: a leap aims where the animal is going      // §16.5 "locks 0.15 seconds before launch"
                            ActiveCorrectionCapDegrees = 0f,           // §16.5 "no midair homing"
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Pounce,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = PounceFlightSeconds,
                            MinTargetMetres = 4.5f, MaxTargetMetres = 11.0f,
                            PostContactSlideMetres = MorrowfangMotion.MaxPostContactSlideMetres,   // §16.5 "no more than 0.5 m"
                        },
                        AudioCueId = MorrowfangIds.CueChestLow,
                        VfxCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        CameraCueId = MorrowfangIds.CueChestLow,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Dragging Circle — movement / spatial test
            // Purpose (§16.5): make the player think about the floor, not just the boss. The path is chosen before the
            // tell and swept body-relative, so it cannot follow a dodge.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.DraggingCircle,
                RestOdds = RestOddsNone,   // R18 [DATA]: a REPOSITIONING act returns 0 - a 225-degree arc already IS a spacing beat and the boss does not reposition twice in a row. No stride: the tell drops a shoulder into the turn.
                TellStride = false,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupCircle,
                Tags = BranchTag.AntiHugging | BranchTag.Committed,
                Punish = PunishClass.Light,
                DistanceMin = 2.5f, DistanceMax = 7.0f, AngleHalfWidthDegrees = 180f,
                CooldownSeconds = 6.0f, BaseWeight = 18f,
                NoConsecutive = true,                       // §16.5 "attack cannot repeat consecutively"
                CueId = MorrowfangIds.CueChainDrag,
                AccessibilityTag = AccessibilityTag.FloorStrip,
                CueSeverity = CueSeverity.Medium,
                TellReads = "the hound drops a shoulder into the turn and the chain lifts, then lies down as a visible floor trail before the arc begins",
                Purpose = "movement and spatial-awareness test (§15.2) — the body is not the threat, the chain is",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.DraggingCircle,
                        TellSeconds = 0.50f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 1.55f,   // §16.5 authors 1.35–1.75 s; the mid value is fixed (see report)
                        RecoverySeconds = 0.75f,
                        RecoveryReads = "the arc overshoots, the chain wraps and pulls the near shoulder round, and the hound plants to unwind it",
                        Damage = 12f, GuardPressure = 16f, PerfectGuardBreak = 12f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Light,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 140f,   // commitment 56°/s
                            ActiveCorrectionCapDegrees = 0f,
                            SweepAroundBody = true,               // the path was fixed at selection; the body follows it
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Arc,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 1.55f,
                            ArcRadiusMetres = 3.5f, ArcDegrees = 225f,   // §16.5 "180–270 degrees"
                        },
                        AudioCueId = MorrowfangIds.CueChainDrag,
                        VfxCueId = MorrowfangIds.CueChainDrag,
                        FloorCueId = MorrowfangIds.CueChainDrag,
                        AccessibilityCueId = MorrowfangIds.CueChainDrag,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Collar Toll — floor pressure / anti-retreat
            // Purpose (§16.5): teach ring timing and stop passive distance play. Two steps because two rings are two
            // honest damage events; the boss is vulnerable after the second (§16.5) and that is where the Break is.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.CollarToll,
                RestOdds = RestOddsAttack,   // No stride: §16.5 authors this tell as a PLANT ("forelegs plant wide"). A planted hound that walked would be a different attack.
                TellStride = false,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupToll,
                Tags = BranchTag.RangedPressure | BranchTag.AntiRetreat | BranchTag.Undeflectable,
                Punish = PunishClass.Heavy,
                // D-7, measured 2026-09-20 (MorrowfangBranchReachTests): the ring IS the reach, and A4 §5.1 authors it at
                // 9 m/s to a MAXIMUM RADIUS OF 8.5 m. The band said 3.5-12 m (ATTACK_CATALOG marks that value proposed,
                // not spec-pinned), so at 12 m the boss planted, tolled twice and the ring stopped 3.5 m short of the
                // player: 0 HitRequests. Re-banded to the distance the attack can actually cover rather than widening the
                // ring past its authored radius to meet the band. Broken Toll keeps 12 m because its shard lanes reach it.
                DistanceMin = 3.5f, DistanceMax = RingMaxRadiusMetres, AngleHalfWidthDegrees = 180f,
                CooldownSeconds = 7.0f, BaseWeight = 20f,
                CueId = BranchDefinition.BrokenRingFloorCue,
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "forelegs plant wide, the head drops, the collar is drawn back and struck against the ground",
                Purpose = "ranged / floor-pressure tool (§15.2) — a low planar ring that can be dodged through, not blocked away",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.CollarTollRingOne,
                        TellSeconds = 0.62f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.06f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step — the collar is still on the floor for the second toll)",
                        Damage = 18f, GuardPressure = 24f,
                        Deflectable = DeflectableBy.None,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.None },
                        AudioCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        VfxCueId = BranchDefinition.BrokenRingFloorCue,
                        CameraCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.CollarTollRingTwo,
                        // ring 1 active ends at +0.06; gap 0.40 + tell 0.06 puts ring 2 exactly 0.52 s after ring 1.
                        GapBeforeSeconds = 0.40f,
                        TellSeconds = 0.06f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.06f,
                        RecoverySeconds = 1.20f,
                        RecoveryReads = "collar still down and the head with it: the hound is folded over its own forelegs and has to lift the collar clear before it can move",
                        Damage = 18f, GuardPressure = 24f,
                        Deflectable = DeflectableBy.None,
                        // ring 2 is its own unguardable beat 0.52 s after ring 1, so it authors its own broken-ring tell
                        CueId = BranchDefinition.BrokenRingFloorCue, AccessibilityTag = AccessibilityTag.Undeflectable, CueSeverity = CueSeverity.High,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.None },
                        AudioCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        VfxCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            // ---------------------------------------------------------- §16.5 Shoulder Rush — anti-retreat / heal punish
            // Purpose (§16.5): punish long-range healing and create the wall-stagger opportunity. Selection may notice
            // that the player IS healing, never that they are about to (D-012 / §15.4): eligibility begins only after
            // the drink animation has visibly started, and never on the first heal of an attempt.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.ShoulderRush,
                RestOdds = RestOddsAttack,   // Stride stops at this branch's own DistanceMin: the charge lines up and walks in, and still cannot begin its run from inside its own band.
                TellStride = true, TellStrideStopMetres = 6.0f,
                Phase = 1,
                AntiRepeatGroup = MorrowfangIds.GroupRush,
                Tags = BranchTag.AntiRetreat | BranchTag.HealPunish | BranchTag.GuardPressure | BranchTag.Committed | BranchTag.Undeflectable,
                Punish = PunishClass.Heavy,
                DistanceMin = 6.0f, DistanceMax = 14.0f, AngleHalfWidthDegrees = 35f,
                CooldownSeconds = 6.5f, BaseWeight = 12f,
                RequiredRunwayForward = 8.0f,
                ForbiddenPredecessors = new[] { MorrowfangIds.TwinPounce },   // §16.7 "never followed immediately by Shoulder Rush"
                CueId = BranchDefinition.BrokenRingFloorCue,
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "one forepaw scrapes a long line in the stone, the bell collar drops to shin height, the whole body lines up behind it",
                Purpose = "anti-retreat tool and heal punish (§15.2) — the only attack that turns the arena wall into a weapon against the boss",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.ShoulderRush,
                        TellSeconds = 0.82f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = RushMaxDistanceMetres / RushSpeedMetresPerSecond,   // 1.077 s
                        RecoverySeconds = 1.05f,
                        RecoveryReads = "the run runs out under it: forequarters drop, the collar swings forward and drags, and the hound has to brake and turn its whole body",
                        Damage = 32f, GuardPressure = 52f,
                        Deflectable = DeflectableBy.None,
                        DamageClass = DamageClass.High, InterruptClass = InterruptClass.Heavy,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 150f,        // commitment 60°/s
                            // §16.5 "Steering is moderate during the first third and nearly zero after." Authored as a
                            // window AND a hard total cap, so the run can be side-stepped by a player who commits early
                            // and can never curve onto a player who already left.
                            ActiveSteerSeconds = 0.36f,
                            ActiveSteerDegreesPerSecond = 120f,
                            ActiveCorrectionCapDegrees = RushActiveCorrectionCapDegrees,   // Wave H / H4; was 25, see the constant
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Rush,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = RushMaxDistanceMetres / RushSpeedMetresPerSecond,
                            DistanceMetres = RushMaxDistanceMetres,
                            PostContactSlideMetres = MorrowfangMotion.MaxPostContactSlideMetres,
                            StaggersOnWall = true,   // §16.5 "Hitting the outer wall causes a 1.5-second stagger"
                        },
                        AudioCueId = MorrowfangIds.CuePawScrape,
                        VfxCueId = MorrowfangIds.CuePawScrape,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        CameraCueId = MorrowfangIds.CuePawScrape,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            // ================================================================ PHASE TWO

            // ---------------------------------------------------------- §16.7 Twin Pounce — phase signature
            // What it changes: the pounce the player spent Phase One learning to punish now lands BEYOND them, pivots,
            // and may come back. The learned punish (heavy on the landing) is now the worst possible read; the real
            // punish moved to the end of the sequence and its 1.35 s recovery.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.TwinPounce,
                RestOdds = RestOddsAttack,   // No stride (a coil); both leaps lead instead.
                TellStride = false,
                Phase = 2,
                AntiRepeatGroup = MorrowfangIds.GroupPounce,
                Tags = BranchTag.PhaseSignature | BranchTag.GapCloser | BranchTag.Committed | BranchTag.Undeflectable,
                Punish = PunishClass.Heavy,
                DistanceMin = 4.0f, DistanceMax = 11.0f, AngleHalfWidthDegrees = 60f,
                CooldownSeconds = 8.0f, BaseWeight = 22f,
                RequiredRunwayForward = 6.0f,
                ForbiddenSuccessors = new[] { MorrowfangIds.ShoulderRush },   // §16.7, and A4 M7 (full-health chain kill)
                CueId = BranchDefinition.BrokenRingFloorCue,
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "the Chain Pounce tell, but the cracked collar rings TWICE — the sequence is announced before the first leap",
                Purpose = "phase signature (§15.2) — transforms the Phase One gap closer into a two-beat commitment",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.TwinPounceFirst,
                        TellSeconds = 0.74f,
                        ActiveStartSeconds = PounceFlightSeconds,
                        ActiveEndSeconds = PounceFlightSeconds + PounceLandingWindowSeconds,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step — the landing rolls straight into the visible pivot)",
                        Damage = 28f, GuardPressure = 42f,
                        Deflectable = DeflectableBy.None,
                        DamageClass = DamageClass.High, InterruptClass = InterruptClass.Heavy,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 200f,
                            LockLeadSecondsBeforeTellEnd = 0.15f,
                            LeadsTargetByWindUpDrift = true,   // Wave H / H4: a leap aims where the animal is going
                            ActiveCorrectionCapDegrees = 0f,
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Pounce,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = PounceFlightSeconds,
                            MinTargetMetres = 4.0f, MaxTargetMetres = 11.0f,
                            PostContactSlideMetres = MorrowfangMotion.MaxPostContactSlideMetres,
                        },
                        AudioCueId = MorrowfangIds.CueTwoBell,
                        VfxCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.TwinPounceSecond,
                        GapBeforeSeconds = 0.35f,   // the visible pivot (§16.7 "visibly pivots")
                        TellSeconds = 0.55f,        // §16.7 "second launch has its own compression tell"
                        ActiveStartSeconds = PounceFlightSeconds,
                        ActiveEndSeconds = PounceFlightSeconds + PounceLandingWindowSeconds,
                        RecoverySeconds = 1.35f,    // §16.7 "long 1.35-second recovery after the sequence"
                        RecoveryReads = "both landings' worth of weight in the forequarters: chest on the stone, rear legs still trailing, a slow gather back to four paws",
                        Damage = 28f, GuardPressure = 42f,
                        Deflectable = DeflectableBy.None,
                        // §16.7 gives the second launch its own compression tell; it carries its own broken-ring cue with it
                        CueId = BranchDefinition.BrokenRingFloorCue, AccessibilityTag = AccessibilityTag.Undeflectable, CueSeverity = CueSeverity.High,
                        DamageClass = DamageClass.High, InterruptClass = InterruptClass.Heavy,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 200f,
                            LockLeadSecondsBeforeTellEnd = 0.15f,
                            LeadsTargetByWindUpDrift = true,   // Wave H / H4: a leap aims where the animal is going   // §16.7 "second direction does not update after its lock point"
                            ActiveCorrectionCapDegrees = 0f,
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Pounce,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = PounceFlightSeconds,
                            MinTargetMetres = 3.0f, MaxTargetMetres = 11.0f,
                            PostContactSlideMetres = MorrowfangMotion.MaxPostContactSlideMetres,
                        },
                        AudioCueId = MorrowfangIds.CueChestLow,
                        VfxCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            // ---------------------------------------------------------- §16.7 Broken Toll — floor pressure, transformed
            // What it changes: the ring answer the player learned in Phase One (dodge through it) is now half an answer.
            // Three shard lanes leave the impact at a different height and colour language, so the safe floor is no
            // longer "anywhere the ring is not" but "a lane gap, timed against the ring".
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.BrokenToll,
                RestOdds = RestOddsAttack,   // No stride (a plant), as Collar Toll.
                TellStride = false,
                Phase = 2,
                AntiRepeatGroup = MorrowfangIds.GroupToll,
                Tags = BranchTag.RangedPressure | BranchTag.AntiRetreat | BranchTag.PhaseSignature | BranchTag.Undeflectable,
                Punish = PunishClass.Heavy,
                DistanceMin = 3.5f, DistanceMax = 12.0f, AngleHalfWidthDegrees = 180f,
                CooldownSeconds = 7.0f, BaseWeight = 20f,
                CueId = BranchDefinition.BrokenRingFloorCue,
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "the Collar Toll plant, but amber light is already spilling from the collar fracture before the strike",
                Purpose = "floor pressure, transformed (§15.2 phase signature) — two axes of floor danger instead of one",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.BrokenTollRingOne,
                        TellSeconds = 0.62f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.06f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step)",
                        Damage = 18f, GuardPressure = 24f,
                        Deflectable = DeflectableBy.None,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.None },
                        AudioCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.BrokenTollShards,
                        // H-R3 R6 middle link. The shards leave the fracture in a 60-degree lane spread AHEAD of the
                        // hound, so a player who has already left the front is being fired at by lanes that cannot
                        // reach them. The ring that follows is radial, is the finisher, and always comes out.
                        Condition = StepConditionKind.PlayerInCone,
                        ConditionAngleHalfWidthDegrees = MiddleLinkConeHalfWidthDegrees,
                        GapBeforeSeconds = 0.10f,
                        TellSeconds = 0.06f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.08f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step)",
                        Damage = 12f, GuardPressure = 10f,
                        Deflectable = DeflectableBy.PerfectGuard,   // weak physical projectiles may be perfect-guarded (§15.9)
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Light,
                        ProjectileCount = 12,                        // 3 lanes × 4 shards; §15.9 cap is 90
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.None },
                        AudioCueId = MorrowfangIds.CueCollarBreak,
                        VfxCueId = MorrowfangIds.CueCollarBreak,
                        FloorCueId = MorrowfangIds.CueCollarBreak,
                        AccessibilityCueId = MorrowfangIds.CueCollarBreak,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.BrokenTollRingTwo,
                        // shards end at +0.30 from ring 1's start; gap 0.24 + tell 0.06 puts ring 2 at exactly +0.60 (§16.7).
                        GapBeforeSeconds = 0.24f,
                        TellSeconds = 0.06f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.06f,
                        RecoverySeconds = 1.20f,
                        RecoveryReads = "collar down, head with it, amber light pouring out of the fracture onto the stone while the hound levers itself up",
                        Damage = 18f, GuardPressure = 24f,
                        Deflectable = DeflectableBy.None,
                        // the shard volley between the rings is guardable; ring 2 is not, and says so on its own
                        CueId = BranchDefinition.BrokenRingFloorCue, AccessibilityTag = AccessibilityTag.Undeflectable, CueSeverity = CueSeverity.High,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.None },
                        AudioCueId = MorrowfangIds.CueChainTaut,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            // ---------------------------------------------------------- §16.7 Chain Reversal — Dragging Circle, transformed
            // What it changes: the safe space MOVES mid-attack. In Phase One the inside of the arc was reliably safe;
            // here the chain catches on the collar fragment, the whole body checks (visibly, over 0.30 s — "no instant
            // direction swap"), and the inside becomes the outside.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.ChainReversal,
                RestOdds = RestOddsNone,   // R18 [DATA] repositioning act, as Dragging Circle.
                TellStride = false,
                Phase = 2,
                AntiRepeatGroup = MorrowfangIds.GroupCircle,
                Tags = BranchTag.PhaseSignature | BranchTag.AntiHugging | BranchTag.Committed,
                Punish = PunishClass.Medium,
                DistanceMin = 2.5f, DistanceMax = 7.0f, AngleHalfWidthDegrees = 180f,
                CooldownSeconds = 14.0f, BaseWeight = 14f,   // §16.7 "one use per phase cycle before cooldown"
                NoConsecutive = true,
                CueId = MorrowfangIds.CueChainSnag,
                AccessibilityTag = AccessibilityTag.FloorStrip,
                CueSeverity = CueSeverity.Medium,
                TellReads = "the Dragging Circle tell; the difference arrives mid-attack as a metallic snag and a full-body check",
                Purpose = "movement test, transformed (§15.2 phase signature) — the learned safe side stops being safe",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.ChainReversalArc,
                        TellSeconds = 0.50f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 1.55f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step — the snag interrupts the arc, it does not end it)",
                        Damage = 12f, GuardPressure = 16f, PerfectGuardBreak = 12f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Light,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 140f, ActiveCorrectionCapDegrees = 0f, SweepAroundBody = true },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Arc,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 1.55f,
                            ArcRadiusMetres = 3.5f, ArcDegrees = 200f,
                        },
                        AudioCueId = MorrowfangIds.CueChainDrag,
                        FloorCueId = MorrowfangIds.CueChainDrag,
                        AccessibilityCueId = MorrowfangIds.CueChainDrag,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.ChainReversalReturn,
                        GapBeforeSeconds = 0.30f,   // §16.7 the full-body check — "no instant direction swap"
                        TellSeconds = 0.20f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 1.00f,
                        RecoverySeconds = 0.90f,
                        RecoveryReads = "the chain finishes wrapped the wrong way across the chest; the hound stands and shakes it clear before it can attack again",
                        Damage = 12f, GuardPressure = 16f, PerfectGuardBreak = 12f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Light,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 140f, ActiveCorrectionCapDegrees = 0f, SweepAroundBody = true },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Arc,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = 1.00f,
                            ArcRadiusMetres = 3.5f, ArcDegrees = -160f,   // the reversal
                        },
                        AudioCueId = MorrowfangIds.CueChainSnag,
                        VfxCueId = MorrowfangIds.CueChainSnag,
                        FloorCueId = MorrowfangIds.CueChainDrag,
                        CameraCueId = MorrowfangIds.CueChainSnag,
                        AccessibilityCueId = MorrowfangIds.CueChainSnag,
                    },
                },
            });

            // ---------------------------------------------------------- §16.7 First Toll Frenzy — low-health culmination
            // Authored, finite, and highly punishable at the end. It cannot cancel into a random pounce because it is a
            // single frozen branch: BossStateMachine has no API that replaces a live branch.
            //
            // The last step is conditional (§15.4-legal: the condition is authored, evaluated once, at that step's own
            // scheduled start, from committed state). If the player is not at midrange the rush is skipped and the BITE's
            // 1.60 s recovery becomes the branch's recovery — the "backward retreat, then nothing" ending.
            b.Add(new MorrowfangBranch
            {
                BranchId = MorrowfangIds.FirstTollFrenzy,
                RestOdds = RestOddsNone,   // R18: 0 because §16.7 calls this branch "highly punishable at the end" - a culmination that backed off would spend the punish it promises. Strides: its opener is a rake.
                TellStride = true, TellStrideStopMetres = TellStrideBodyStopMetres,
                Phase = 2,
                AntiRepeatGroup = MorrowfangIds.GroupFrenzy,
                Tags = BranchTag.Culmination | BranchTag.Committed | BranchTag.Undeflectable,
                Punish = PunishClass.Major,
                DistanceMin = 0f, DistanceMax = 14.0f, AngleHalfWidthDegrees = 180f,
                CooldownSeconds = 0f,
                BaseWeight = 0f,   // culminations are forced by rule, never weighted (validator enforces 0)
                // TODO(F2-CUE): this SHOULD be CueFrenzy / AccessibilityTag.None. Only the frenzy's fourth step is
                // undeflectable, and it now says so itself (FrenzyRush below); the first three are perfect-guardable and
                // this branch-level cue tells a player relying on the §11.6 pairing not to guard them. It stays as the
                // severe cue for exactly one reason: BossStateMachine publishes ONE TelegraphStarted per branch, at
                // Telegraph entry, so a later step's cue is authored but never emitted. Over-warning for three steps is
                // less unfair than not warning at all for the rush. Flip this line the moment the state machine publishes
                // a cue per step tell (shared-contract request in Docs/WaveC/C2_morrowfang_report.md).
                CueId = BranchDefinition.BrokenRingFloorCue,
                AccessibilityTag = AccessibilityTag.Undeflectable,
                CueSeverity = CueSeverity.High,
                TellReads = "the collar fragment rings flat and does not stop ringing; the hound comes forward off both forelegs at once",
                Purpose = "low-health culmination (§15.2) — a fixed, learnable sentence with a full stop at the end",
                Steps = new[]
                {
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.FrenzyRake,
                        TellSeconds = 0.55f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.25f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step)",
                        Damage = 22f, GuardPressure = 28f, PerfectGuardBreak = 24f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Medium, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 160f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.Lunge, EndSecondsAfterTell = 0.18f, DistanceMetres = 0.9f, PostContactSlideMetres = 0.22f },
                        AudioCueId = MorrowfangIds.CueFrenzy,
                        VfxCueId = MorrowfangIds.CueFrenzy,
                        CameraCueId = MorrowfangIds.CueFrenzy,
                        AccessibilityCueId = MorrowfangIds.CueFrenzy,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.FrenzyRakeOpposite,
                        GapBeforeSeconds = 0.12f,
                        TellSeconds = 0.40f,
                        // H-R3 R6: a MIDDLE link gates on a +/-90 degree cone; the finisher does not. The sentence
                        // §16.7 describes is unchanged for the player who stays in front of the hound to punish it, and
                        // withdraws for the player who rolls out of the front - the only mid-string agency R7 says a
                        // player has. Distance is deliberately NOT gated as well: the tell stride closes radial ground
                        // during the wind-up, so gating on distance too would terminate the string for a reason the
                        // player never sees.
                        Condition = StepConditionKind.PlayerInCone,
                        ConditionAngleHalfWidthDegrees = MiddleLinkConeHalfWidthDegrees,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.25f,
                        RecoverySeconds = 0f,
                        RecoveryReads = "(inner step)",
                        Damage = 22f, GuardPressure = 28f, PerfectGuardBreak = 24f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Medium, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 160f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.Lunge, EndSecondsAfterTell = 0.18f, DistanceMetres = 0.9f, PostContactSlideMetres = 0.22f },
                        AudioCueId = MorrowfangIds.CueShoulderRise,
                        AccessibilityCueId = MorrowfangIds.CueFrenzy,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.FrenzyBite,
                        GapBeforeSeconds = RakeBitePauseSeconds,   // the same 0.34 s delay the player learned in Phase One
                        TellSeconds = 0.28f,
                        Condition = StepConditionKind.PlayerInCone,   // H-R3 R6 middle link, as the step above
                        ConditionAngleHalfWidthDegrees = MiddleLinkConeHalfWidthDegrees,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = 0.12f,
                        // If the rush is skipped this is the branch's recovery: the backward retreat with nothing after it.
                        RecoverySeconds = 1.60f,
                        RecoveryReads = "the bite misses long, the hound retreats two and a half metres on its haunches and stands there breathing — the fight's biggest open window",
                        Damage = 15f, GuardPressure = 18f, PerfectGuardBreak = 18f,
                        Deflectable = DeflectableBy.PerfectGuard,
                        DamageClass = DamageClass.Low, InterruptClass = InterruptClass.Medium,
                        Tracking = new MorrowfangTracking { AcquisitionDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = 0f },
                        Motion = new MorrowfangMotion { Kind = MorrowfangMotionKind.Lunge, EndSecondsAfterTell = 0.12f, DistanceMetres = 0.6f, PostContactSlideMetres = 0.18f },
                        AudioCueId = MorrowfangIds.CueCollarClickOne,
                        AccessibilityCueId = MorrowfangIds.CueFrenzy,
                    },
                    new MorrowfangStep
                    {
                        AttackId = MorrowfangIds.FrenzyRush,
                        GapBeforeSeconds = 0.85f,   // the backward retreat (§16.7 step 4) happens inside this gap
                        TellSeconds = 0.82f,
                        ActiveStartSeconds = 0f, ActiveEndSeconds = RushMaxDistanceMetres / RushSpeedMetresPerSecond,
                        // A plain Shoulder Rush recovers in 1.05 s. This one is the last beat of a five-part sequence
                        // below 18% health that §16.7 calls "highly punishable at the end", and 1.05 s does not fit the
                        // Major punish that advertises (a charged heavy or a Weapon Art needs ≥ 1.40 s). Caught by
                        // Recovery_IsLongEnoughForThePunishItAdvertises.
                        RecoverySeconds = 1.45f,
                        RecoveryReads = "the spent-run recovery, but the hound has nothing left behind it: it goes down onto its forequarters at the end of the run and stays there",
                        Damage = 32f, GuardPressure = 52f,
                        Deflectable = DeflectableBy.None,
                        // The one step of the frenzy that cannot be guarded. The other three CAN be, and the branch-level cue
                        // used to say otherwise for all four — the whole point of the per-step cue rule.
                        CueId = BranchDefinition.BrokenRingFloorCue, AccessibilityTag = AccessibilityTag.Undeflectable, CueSeverity = CueSeverity.High,
                        DamageClass = DamageClass.High, InterruptClass = InterruptClass.Heavy,
                        Condition = StepConditionKind.PlayerInDistanceBand,   // §16.7 "only if player remains at midrange"
                        ConditionMin = 6.0f, ConditionMax = 14.0f,
                        Tracking = new MorrowfangTracking
                        {
                            AcquisitionDegreesPerSecond = 150f,
                            ActiveSteerSeconds = 0.36f, ActiveSteerDegreesPerSecond = 120f, ActiveCorrectionCapDegrees = RushActiveCorrectionCapDegrees,
                        },
                        Motion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Rush,
                            StartSecondsAfterTell = 0f, EndSecondsAfterTell = RushMaxDistanceMetres / RushSpeedMetresPerSecond,
                            DistanceMetres = RushMaxDistanceMetres,
                            PostContactSlideMetres = MorrowfangMotion.MaxPostContactSlideMetres,
                            StaggersOnWall = true,
                        },
                        // §16.7 step 4: the backward retreat, inside this step's authored gap. It is movement, not an
                        // attack — no active window, no hit instance, and it happens whether or not the rush follows.
                        PreMotion = new MorrowfangMotion
                        {
                            Kind = MorrowfangMotionKind.Retreat,
                            StartSecondsAfterTell = -1.67f,   // gap 0.85 + tell 0.82 before the body starts
                            EndSecondsAfterTell = -0.90f,
                            DistanceMetres = 2.5f,
                        },
                        AudioCueId = MorrowfangIds.CuePawScrape,
                        FloorCueId = BranchDefinition.BrokenRingFloorCue,
                        AccessibilityCueId = BranchDefinition.BrokenRingFloorCue,
                    },
                },
            });

            return b.ToArray();
        }
    }
}
