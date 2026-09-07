// Bellwrought.Bosses.Morrowfang — the fight's stats, its phase graph parameters, its hurtboxes, and the two models that
// justify the numbers: a fight-length model (health) and a Break model that drives the SHIPPING BreakMeterModel over a
// described player timeline. The EditMode tests run those models; the numbers in the report are their output, not prose.
//
// Everything here is a starting value in the BALANCE.md §9 sense. What is spec-pinned (§16.4) is marked; what is mine to
// tune is marked. Nothing spec-pinned was changed.
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    public static class MorrowfangTuning
    {
        // ------------------------------------------------------------------ stats (§16.4; BALANCE §7)

        /// <summary>Spec-pinned §16.4. Inside the §15.7 band 1,050–1,250.</summary>
        public const float MaxHealth = 1180f;
        /// <summary>Spec-pinned §16.4.</summary>
        public const float BreakThreshold = 255f;
        /// <summary>Spec-pinned §16.4.</summary>
        public const float BreakRecoveryDelaySeconds = 3.2f;
        /// <summary>Spec-pinned §16.4.</summary>
        public const float BreakRecoveryPerSecond = 30f;
        /// <summary>Spec-pinned §16.4: the phase transition fires at 55% health, an absolute floor of 649.</summary>
        public const float PhaseTwoHealthFraction = 0.55f;
        /// <summary>Spec-pinned §16.4.</summary>
        public const float BaseMoveSpeed = 4.2f;

        /// <summary>Spec-pinned §16.8 ("2.4-second punish"), inside BALANCE §4's 2.0-3.5 band.</summary>
        public const float RiposteSeconds = 2.4f;
        /// <summary>Mine. Forelegs buckle and the collar slams the floor before the window opens; the window must start when the boss is actually down.</summary>
        public const float BreakStaggerSeconds = 0.6f;
        /// <summary>Mine. Getting a quadruped this size back onto four paws; the player keeps hitting through it.</summary>
        public const float BreakGetUpSeconds = 0.9f;
        /// <summary>Spec-pinned §16.8: head and shoulder take 1.15x health damage for the first 1.4 s of the window.</summary>
        public const float RiposteWeakPointHealthMultiplier = 1.15f;
        public const float RiposteWeakPointSeconds = 1.4f;

        /// <summary>Spec-pinned §16.5: hitting the outer wall on a Shoulder Rush.</summary>
        public const float WallImpactStaggerSeconds = 1.5f;

        /// <summary>Mine. Long enough to stage the hound's entrance, short enough that a retry is not a cutscene.</summary>
        public const float IntroSeconds = 4.0f;
        /// <summary>Mine. Death animation before EncounterComplete; the flow freezes the boss at +0.40 s (SHARED_CONTRACTS §5.2).</summary>
        public const float DeathSeconds = 3.0f;
        public const float DeathFreezeSeconds = 0.4f;

        // ------------------------------------------------------------------ arena and body (§16.3)

        /// <summary>Spec §16.3: "approximately 25 meters across".</summary>
        public const float ArenaRadius = 12.5f;
        /// <summary>A4 §5 body constants. Also the motor's arena clamp radius.</summary>
        public const float BodyRadius = 1.1f;
        /// <summary>
        /// Lock-on and camera target height: chest/shoulder centre of a quadruped, never the head (§16.3). This is a RIG
        /// CONTRACT for the art agent: the withers of the delivered model must sit at 1.45 m in boss local space with the
        /// model at scale 1, or the camera frames the wrong mass.
        /// </summary>
        public const float ChestHeight = 1.45f;
        /// <summary>A4 §5: snout reach from the pivot. Also the rig contract for the jaw socket's forward extent.</summary>
        public const float SnoutReachMetres = 2.0f;
        /// <summary>Spec §16.3: cracked inlay rings in the floor give the player a distance reference.</summary>
        public static readonly float[] FloorInlayRingRadii = { 3f, 6f, 9f };
        /// <summary>Clearance kept between a pounce landing point and the wall (A4 M2).</summary>
        public const float LandingWallMarginMetres = 1.0f;

        // ------------------------------------------------------------------ phase parameters (A4 §5)

        public const float PhaseOneMaxNeutralSeconds = 2.6f;
        public const float PhaseTwoMaxNeutralSeconds = 2.2f;
        /// <summary>Phase One turns at the base rate.</summary>
        public const float PhaseOneAcquireTurnRateScale = 1.00f;
        /// <summary>
        /// Phase Two: §16.6 "the shorter chain enables faster direction changes". This scales ACQUISITION only. The
        /// framework derives commitment as 0.4 x acquisition, so commitment scales with it and the 40% contract holds;
        /// the ACTIVE window is untouched, so no attack becomes harder to dodge once committed. This is the one place
        /// Phase Two is "faster", and it is faster at facing, not at attacking.
        /// </summary>
        public const float PhaseTwoAcquireTurnRateScale = 1.25f;
        /// <summary>§16.6 "first view under six seconds".</summary>
        public const float TransitionFirstViewSeconds = 5.5f;
        /// <summary>§16.6 "later views skippable after two seconds".</summary>
        public const float TransitionSkipEarliestSeconds = 2.0f;
        /// <summary>§16.7: the culmination is forced below 18% health (1180 x 0.18 = 212 HP).</summary>
        public const float CulminationHealthFraction = 0.18f;

        public static float PhaseTwoEntryHealth => Mathf.Round(MaxHealth * PhaseTwoHealthFraction);      // 649
        public static float CulminationHealth => Mathf.Round(MaxHealth * CulminationHealthFraction);     // 212

        // ------------------------------------------------------------------ hurtboxes

        /// <summary>
        /// Break multipliers are the fight's Break design: Morrowfang gives its Break away at the head end, which is the
        /// end that bites. Health multipliers stay near 1 because §15.7 tunes the fight by health, not by weak points;
        /// the 1.15x head/shoulder bonus during a Break window is applied separately by BossHealth.ZoneMultiplier (§16.8).
        /// These seven rows are MINE and are the lever the Break model below is tuned on.
        /// </summary>
        public static HurtboxCapsule[] Hurtboxes()
        {
            return new[]
            {
                new HurtboxCapsule { id = "head",      zone = HurtZone.Head,     surface = SurfaceFamily.Flesh, a = new Vector3(0f, 1.45f, 1.55f), b = new Vector3(0f, 1.28f, 2.05f), radius = 0.42f, healthMultiplier = 1.00f, breakMultiplier = 1.25f },
                new HurtboxCapsule { id = "collar",    zone = HurtZone.Shoulder, surface = SurfaceFamily.Brass, a = new Vector3(0f, 1.08f, 1.05f), b = new Vector3(0f, 1.08f, 1.45f), radius = 0.48f, healthMultiplier = 1.00f, breakMultiplier = 1.45f },
                new HurtboxCapsule { id = "shoulder",  zone = HurtZone.Shoulder, surface = SurfaceFamily.Flesh, a = new Vector3(-0.55f, 1.45f, 0.75f), b = new Vector3(0.55f, 1.45f, 0.75f), radius = 0.52f, healthMultiplier = 1.00f, breakMultiplier = 1.20f },
                new HurtboxCapsule { id = "body",      zone = HurtZone.Body,     surface = SurfaceFamily.Flesh, a = new Vector3(0f, 1.30f, 0.40f), b = new Vector3(0f, 1.05f, -0.90f), radius = 0.62f, healthMultiplier = 1.00f, breakMultiplier = 1.00f },
                new HurtboxCapsule { id = "haunch",    zone = HurtZone.Leg,      surface = SurfaceFamily.Flesh, a = new Vector3(0f, 0.95f, -1.25f), b = new Vector3(0f, 0.78f, -1.70f), radius = 0.48f, healthMultiplier = 0.90f, breakMultiplier = 0.85f },
                new HurtboxCapsule { id = "foreleg_l", zone = HurtZone.Leg,      surface = SurfaceFamily.Iron,  a = new Vector3(-0.45f, 0.95f, 0.85f), b = new Vector3(-0.45f, 0.10f, 0.95f), radius = 0.22f, healthMultiplier = 0.90f, breakMultiplier = 0.90f },
                new HurtboxCapsule { id = "foreleg_r", zone = HurtZone.Leg,      surface = SurfaceFamily.Iron,  a = new Vector3(0.45f, 0.95f, 0.85f), b = new Vector3(0.45f, 0.10f, 0.95f), radius = 0.22f, healthMultiplier = 0.90f, breakMultiplier = 0.90f },
            };
        }

        // ------------------------------------------------------------------ fight-length and Break models
        //
        // WHAT THESE MODELS ARE, AND ARE NOT. They describe a way of playing in observable terms and then run the SHIPPING
        // BreakMeterModel over that description. They are strong enough to catch a tuning regression and to bracket the
        // answer. They are NOT a measurement: the output swings by roughly a factor of three depending on whether the
        // described player uses their weapon's dedicated Break tools (Pommel Toll, Haft Check, the guard counters). Both
        // ends of that bracket are authored below, and the C2 report says plainly that the real number needs a capture.

        /// <summary>
        /// One described way of playing the fight. Every field is an observable behaviour, not a tuning knob, so the model
        /// can be argued with on its own terms: "no, a competent Vigil player converts more than 45% of openings".
        /// </summary>
        public sealed class PlayerModel
        {
            public string Name = "";
            /// <summary>
            /// Morrowfang commits to an attack roughly this often. Derived, not guessed: the mean branch (tell + active +
            /// recovery) across the authored table is about 2.2 s, plus the framework's 0.35 s minimum neutral gap and a
            /// modelled 0.65 s of acquire/reposition, giving about 2.9 s per attack and about 20 per minute.
            /// </summary>
            public float BossAttacksPerMinute = 20f;
            /// <summary>Fraction of the boss's recoveries this player actually reaches and converts.</summary>
            public float PunishConversion = 0.45f;
            /// <summary>Health damage landed in one converted punish window (weapon damage, no multipliers).</summary>
            public float HealthPerPunishWindow = 47f;
            /// <summary>Break landed in one converted punish window, BEFORE the weapon multiplier and the recovery bonus.</summary>
            public float RawBreakPerPunishWindow = 39f;
            /// <summary>Seconds of contact inside a punish window (the meter's recovery delay is re-armed at the last hit).</summary>
            public float PunishWindowSeconds = 1.5f;
            /// <summary>The weapon's Break multiplier (BALANCE §6.1), applied by CombatResolver.RawBreak on top of the per-weapon tables.</summary>
            public float WeaponBreakMultiplier = 1.0f;
            /// <summary>Mean hurtbox Break multiplier for where this player actually lands hits.</summary>
            public float MeanHurtboxBreakMultiplier = 1.10f;
            /// <summary>Deflectable attacks this player perfect-guards per minute.</summary>
            public float PerfectGuardsPerMinute = 6f;
            /// <summary>Mean authored perfect-guard Break across the deflectables this player catches (§16.5 rake 24, bite 18, chain 12).</summary>
            public float BreakPerPerfectGuard = 21f;
            /// <summary>Dedicated Break tools landed per minute (guard counter, utility Break move). Zero in the conservative models.</summary>
            public float BreakToolsPerMinute = 0f;
            /// <summary>Raw Break of one such tool (BALANCE §6: Answering Edge 58, Coffin Swing 92), before multipliers.</summary>
            public float RawBreakPerTool = 0f;
            /// <summary>Fraction of the fight spent applying pressure at all (the rest is healing, repositioning, recovering).</summary>
            public float EngagementFraction = 0.75f;
        }

        /// <summary>The recovery-state Break bonus the resolver applies (attacks.json rules.breakRecoverMultiplier).</summary>
        public const float BreakRecoverMultiplier = 1.25f;

        // ---- measured on the live encounter, not assumed (Wave C: 180 s per phase, player circling 2.2-6.8 m, the real
        //      SimulationDriver / BossEncounter / MorrowfangDriver; TestResults/PlayMode/20260906-205046.xml). These replace
        //      the three inputs the Break model previously had to describe rather than observe.

        /// <summary>Branches frozen per minute in Phase One (the model's derived estimate was 20).</summary>
        public const float MeasuredAttacksPerMinutePhaseOne = 21.0f;
        /// <summary>Branches frozen per minute in Phase Two.</summary>
        public const float MeasuredAttacksPerMinutePhaseTwo = 18.3f;
        /// <summary>Mean seconds the boss spends in Recover — the punish window the player actually gets.</summary>
        public const float MeasuredMeanRecoverySeconds = 1.00f;
        /// <summary>
        /// Longest recovery any non-culmination branch authors (Twin Pounce, §16.7). Nothing in the fight offers the 1.5 s
        /// the Vigil model assumed or the 1.9 s the Maul model assumed; <see cref="Punish_WindowsAreShorterThanTheModelAssumed"/>
        /// in the EditMode tests re-derives this from the attack table so it cannot drift.
        /// </summary>
        public const float LongestOrdinaryRecoverySeconds = 1.35f;
        /// <summary>Share of Phase One attacks whose recovery admits a Vigil light1+light2 chain (both hits land by 0.88 s).</summary>
        public const float MeasuredTwoHitShareVigil = 0.65f;
        /// <summary>Share of Phase One attacks whose recovery admits a Maul light1+light2 chain (second hit lands 0.83-1.19 s).</summary>
        public const float MeasuredTwoHitShareMaul = 0.27f;

        public static float EffectiveBreakPerPunishWindow(PlayerModel m)
        {
            return m.RawBreakPerPunishWindow * m.WeaponBreakMultiplier * BreakRecoverMultiplier * m.MeanHurtboxBreakMultiplier;
        }

        public static float EffectiveBreakPerTool(PlayerModel m)
        {
            return m.RawBreakPerTool * m.WeaponBreakMultiplier * m.MeanHurtboxBreakMultiplier;
        }

        public static float PunishWindowsPerMinute(PlayerModel m)
        {
            return m.BossAttacksPerMinute * m.PunishConversion * m.EngagementFraction;
        }

        /// <summary>Modelled seconds of active fighting to take Morrowfang from full health to 0.</summary>
        public static float ModelledClearSeconds(PlayerModel m)
        {
            float perMinute = PunishWindowsPerMinute(m) * m.HealthPerPunishWindow;
            if (perMinute <= 0f) return float.MaxValue;
            return MaxHealth / (perMinute / 60f);
        }

        // ---- the three §15.7 archetypes, conservative reading: punish windows and perfect guards only

        /// <summary>"A competent normal clear": Vigil Blade, light1+light2 in most openings, perfect-guards the snaps and rakes it recognises.</summary>
        public static PlayerModel CompetentVigil()
        {
            return new PlayerModel
            {
                Name = "competent Vigil clear",
                PunishConversion = 0.45f,           // under the measured 65% ceiling for a two-light window (see MeasuredTwoHitShareVigil)
                HealthPerPunishWindow = 47f,        // vigil.light1 22 + vigil.light2 25 (BALANCE §6.2)
                RawBreakPerPunishWindow = 39f,      // vigil.light1 18 + vigil.light2 21
                PunishWindowSeconds = 1.0f,         // measured, was an assumed 1.5: see MeasuredMeanRecoverySeconds
                WeaponBreakMultiplier = 1.0f,
                MeanHurtboxBreakMultiplier = 1.10f, // body and shoulder, from the side
                PerfectGuardsPerMinute = 6f,
                BreakPerPerfectGuard = 21f,
                EngagementFraction = 0.75f,
            };
        }

        /// <summary>"Grave Maul mastery": fewer windows are long enough for the Maul, but it commits to the front for the collar.</summary>
        public static PlayerModel MaulSpecialist()
        {
            return new PlayerModel
            {
                Name = "Grave Maul specialist",
                // Measured, not assumed: only the recoveries at or above 1.20 s admit a maul light1+light2 chain (its second
                // hit lands 0.83-1.19 s after the first input, BALANCE §6.3), and those are 27% of Phase One's attacks and
                // 31% of Phase Two's by measured use. The old 0.36 / 1.9 s was above that ceiling.
                PunishConversion = 0.29f,
                HealthPerPunishWindow = 67f,        // maul.light1 31 + maul.light2 36 (BALANCE §6.3)
                RawBreakPerPunishWindow = 77f,      // maul.light1 35 + maul.light2 42
                PunishWindowSeconds = 1.2f,
                WeaponBreakMultiplier = 1.32f,      // BALANCE §6.1
                MeanHurtboxBreakMultiplier = 1.20f, // fights the head end on purpose
                PerfectGuardsPerMinute = 4f,
                BreakPerPerfectGuard = 21f,
                EngagementFraction = 0.72f,
            };
        }

        /// <summary>"A player ignoring punish windows": trades in neutral, guards ordinarily rather than perfectly.</summary>
        public static PlayerModel PunishIgnorer()
        {
            return new PlayerModel
            {
                Name = "ignores precision and punish windows",
                PunishConversion = 0.18f,
                HealthPerPunishWindow = 34f,
                RawBreakPerPunishWindow = 20f,
                PunishWindowSeconds = 0.9f,
                WeaponBreakMultiplier = 1.0f,
                MeanHurtboxBreakMultiplier = 1.00f,
                PerfectGuardsPerMinute = 1f,
                BreakPerPerfectGuard = 18f,
                EngagementFraction = 0.62f,
            };
        }

        // ---- the same three, aggressive reading: the player also uses the weapon's dedicated Break tools

        /// <summary>Adds Answering Edge (58 Break) and a share of Pommel Toll windows (46 Break, 6 damage) to the Vigil clear.</summary>
        public static PlayerModel CompetentVigilBreakSeeking()
        {
            PlayerModel m = CompetentVigil();
            m.Name = "competent Vigil, Break-seeking";
            m.RawBreakPerPunishWindow = 45.3f;   // 75% light1+light2, 25% light1+Pommel Toll
            m.HealthPerPunishWindow = 42.25f;    // the Break tool trades damage away
            m.PunishWindowSeconds = 1.0f;        // measured: the boss's recovery, not the player's ambition
            m.BreakToolsPerMinute = 2f;
            m.RawBreakPerTool = 58f;             // vigil.guard_counter, Answering Edge
            return m;
        }

        /// <summary>Adds Coffin Swing (92 Break) to the Maul clear.</summary>
        public static PlayerModel MaulSpecialistBreakSeeking()
        {
            PlayerModel m = MaulSpecialist();
            m.Name = "Grave Maul specialist, Break-seeking";
            m.BreakToolsPerMinute = 1.5f;
            m.RawBreakPerTool = 92f;             // maul.guard_counter, Coffin Swing
            return m;
        }

        public static PlayerModel PunishIgnorerBreakSeeking()
        {
            PlayerModel m = PunishIgnorer();
            m.Name = "ignores punish windows, occasional guard counter";
            m.BreakToolsPerMinute = 0.4f;
            m.RawBreakPerTool = 58f;
            return m;
        }

        // ------------------------------------------------------------------ Break simulation

        /// <summary>Break tuning as the framework consumes it (also what the generated BossDefinition carries).</summary>
        public static BreakTuning BreakTuningValue()
        {
            return new BreakTuning(
                BreakThreshold,
                Sim.TicksFromSeconds(BreakRecoveryDelaySeconds),
                BreakRecoveryPerSecond / Sim.TickHz,
                Sim.TicksFromSeconds(BreakStaggerSeconds),
                Sim.TicksFromSeconds(RiposteSeconds),
                Sim.TicksFromSeconds(BreakGetUpSeconds),
                RiposteWeakPointHealthMultiplier,
                Sim.TicksFromSeconds(RiposteWeakPointSeconds));
        }

        /// <summary>Seeds the bracket is evaluated over. Odd count so the median is a real sample.</summary>
        public const int BreakModelSeedCount = 21;
        /// <summary>Event times jitter by 25%; a phase-locked timeline gives a knife-edge answer, and real play is not phase-locked.</summary>
        public const float BreakModelJitter = 0.25f;

        /// <summary>
        /// Drives the SHIPPING <see cref="BreakMeterModel"/> tick by tick over the timeline the model describes. Break
        /// intake stops for the stagger plus riposte plus get-up after every Break, exactly as the state machine stops it.
        /// </summary>
        public static int ModelledBreakCount(PlayerModel m, float fightSeconds, uint seed)
        {
            BreakTuning t = BreakTuningValue();
            BreakMeterModel meter = new BreakMeterModel(in t);
            ICombatRng rng = new XorShift128(seed == 0u ? 1u : seed);
            int totalTicks = Sim.TicksFromSeconds(fightSeconds);

            float windowsPerMinute = PunishWindowsPerMinute(m);
            float windowInterval = windowsPerMinute > 0f ? 60f / windowsPerMinute : float.MaxValue;
            float guardInterval = m.PerfectGuardsPerMinute > 0f ? 60f / m.PerfectGuardsPerMinute : float.MaxValue;
            float toolInterval = m.BreakToolsPerMinute > 0f ? 60f / m.BreakToolsPerMinute : float.MaxValue;

            int windowTicks = Sim.TicksFromSeconds(m.PunishWindowSeconds);
            if (windowTicks < 1) windowTicks = 1;
            float breakPerWindowTick = EffectiveBreakPerPunishWindow(m) / windowTicks;
            float breakPerTool = EffectiveBreakPerTool(m);
            int downTicks = Sim.TicksFromSeconds(BreakStaggerSeconds + RiposteSeconds + BreakGetUpSeconds);

            int breaks = 0;
            long lockedUntil = -1;
            long windowEnds = -1;
            long nextWindow = Jitter(rng, windowInterval * 0.5f);
            long nextGuard = Jitter(rng, guardInterval * 0.5f);
            long nextTool = Jitter(rng, toolInterval * 0.7f);

            for (int tick = 0; tick < totalTicks; tick++)
            {
                meter.Tick(tick);
                if (tick < lockedUntil) continue;

                if (tick >= nextWindow)
                {
                    windowEnds = tick + windowTicks;
                    nextWindow = windowInterval >= float.MaxValue * 0.5f ? long.MaxValue : tick + Jitter(rng, windowInterval);
                }

                bool crossed = false;
                if (tick < windowEnds) meter.Apply(breakPerWindowTick, tick, out crossed);
                if (!crossed && tick >= nextGuard)
                {
                    meter.Apply(m.BreakPerPerfectGuard, tick, out crossed);
                    nextGuard = guardInterval >= float.MaxValue * 0.5f ? long.MaxValue : tick + Jitter(rng, guardInterval);
                }
                if (!crossed && tick >= nextTool && breakPerTool > 0f)
                {
                    meter.Apply(breakPerTool, tick, out crossed);
                    nextTool = toolInterval >= float.MaxValue * 0.5f ? long.MaxValue : tick + Jitter(rng, toolInterval);
                }

                if (crossed)
                {
                    breaks++;
                    lockedUntil = tick + downTicks;
                    meter.BeginRiposte(tick);
                    meter.EndRiposte(tick + downTicks);   // resets the meter and re-arms the delay, as the machine does
                }
            }
            return breaks;
        }

        /// <summary>Minimum, median and maximum Breaks over <see cref="BreakModelSeedCount"/> jittered timelines.</summary>
        public static void ModelledBreakBracket(PlayerModel m, float fightSeconds, out int min, out int median, out int max)
        {
            int[] counts = new int[BreakModelSeedCount];
            for (int i = 0; i < counts.Length; i++) counts[i] = ModelledBreakCount(m, fightSeconds, (uint)(i + 1));
            System.Array.Sort(counts);
            min = counts[0];
            median = counts[counts.Length / 2];
            max = counts[counts.Length - 1];
        }

        private static long Jitter(ICombatRng rng, float seconds)
        {
            if (seconds >= float.MaxValue * 0.5f) return long.MaxValue / 4;
            float f = 1f + BreakModelJitter * (2f * rng.NextFloat01() - 1f);
            int ticks = Sim.TicksFromSeconds(seconds * f);
            return ticks < 1 ? 1 : ticks;
        }
    }
}
