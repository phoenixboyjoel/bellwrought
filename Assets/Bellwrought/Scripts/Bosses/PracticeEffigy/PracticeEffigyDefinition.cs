// Bellwrought.Bosses — every number the Practice Effigy uses (spec §14.5; task F1-05 "all numbers on a PracticeEffigyDefinition
// asset"). Generated to Assets/Bellwrought/Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset by PracticeEffigyGenerator.
// Break/posture values follow BALANCE.md §4 (delay 3.0 s, punish 2.0–3.5 s) with the Practice Effigy row of §7 (255, 30/s, 2.4 s,
// head 1.15× / 1.4 s). Fix wave 2 (critic cycle 1): dataVersion 2 = idle refill 10 s + 3 s post-window grace (was 4 s),
// hurtboxes re-authored so body contacts are the normal case at kit spacing (body first; leg capsule stops below every kit
// grip height), broken-state pose numbers. Existing assets are migrated by the generator (ApplyFixWave2Defaults), never clobbered.
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Bosses
{
    [System.Serializable]
    public sealed class ZoneMultiplierEntry
    {
        public HurtZone zone = HurtZone.Body;
        public float health = 1f;
        public float brk = 1f;
    }

    /// <summary>Player move id → guard damage class against the effigy's guard meter (D-009 root table).</summary>
    [System.Serializable]
    public sealed class GuardClassEntry
    {
        public string attackId = "";
        public GuardDamageClass cls = GuardDamageClass.Light;
    }

    [CreateAssetMenu(menuName = "Bellwrought/Bosses/Practice Effigy Definition", fileName = "PracticeEffigyDefinition")]
    public sealed class PracticeEffigyDefinition : ScriptableObject
    {
        public const string EffigyId = "effigy";
        /// <summary>IBossEncounter.BossId and the ScenarioDefinition.boss.id the F1 catalog uses.</summary>
        public const string EncounterId = "practice_effigy";
        public const string SwingAttackId = "effigy.p1.swing";
        public const string TrainerAttackId = "effigy.p1.trainer_swing";
        public const string SwingCueId = "effigy.swing_tell";
        public const string TrainerCueId = "effigy.trainer_tell";

        /// <summary>Bumped when generated defaults change in a way existing assets must pick up (generator migrates, see ApplyFixWave2Defaults).</summary>
        public const int CurrentDataVersion = 2;
        /// <summary>BALANCE proposal (B5 fix wave 2): 10 s idle before the dummy refills; 3 s grace after a riposte window closes.</summary>
        public const float DefaultHealthRefillAfterSeconds = 10f;
        public const float DefaultHealthRefillRiposteGraceSeconds = 3f;
        /// <summary>
        /// Highest point (axis end + radius) a Leg-zone hurtbox may reach. attacks.json grip heights are 0.85–1.30 m and the lowest kit
        /// sweep (maul.light1, grip 0.90, pitch −20°) passes ≈0.4–0.9 m at the tip, so a leg capsule topping out at 0.70 m leaves
        /// body contacts as the normal case while ground slams (pitch ≤ −60°) can still reach the plinth.
        /// </summary>
        public const float MaxLegHurtboxTopMetres = 0.70f;

        [Tooltip("Data schema version. Assets authored before this field existed deserialize to the initializer below, so ApplyFixWave2Defaults also checks the data itself — never rely on this stamp alone to decide whether an asset is current.")]
        public int dataVersion = CurrentDataVersion;

        [Header("Health (dummy: never dies unless canDie)")]
        public float maxHealth = 1000f;
        public bool canDie = false;
        [Tooltip("Seconds without a hit (or since the last riposte window closed) before health refills to max (0 = never). Long enough that what a Break bought stays on screen.")]
        public float healthRefillAfterSeconds = DefaultHealthRefillAfterSeconds;
        [Tooltip("Refill is refused during a Break and for this many seconds after the riposte window closes.")]
        public float healthRefillRiposteGraceSeconds = DefaultHealthRefillRiposteGraceSeconds;

        [Header("Break / posture (BALANCE §4 + Practice Effigy §7 row)")]
        public BreakProfile breakProfile = new BreakProfile
        {
            threshold = 255f, recoveryDelaySeconds = 3.0f, recoveryPerSecond = 30f, breakStaggerSeconds = 0.6f,
            riposteSeconds = 2.4f, getUpSeconds = 0.8f, riposteWeakPointHealthMultiplier = 1.15f, riposteWeakPointSeconds = 1.4f,
        };

        [Header("Zone multipliers (ZoneMultipliers per HurtZone; missing zones = 1/1)")]
        public ZoneMultiplierEntry[] zoneMultipliers = new[]
        {
            new ZoneMultiplierEntry { zone = HurtZone.Body, health = 1f, brk = 1f },
            new ZoneMultiplierEntry { zone = HurtZone.Head, health = 1f, brk = 1f },
            new ZoneMultiplierEntry { zone = HurtZone.Leg, health = 1f, brk = 1f },
        };

        [Header("Guarding target (D-009 class table; Avel guard meter 110 as the starting max)")]
        public float guardMeterMax = 110f;
        public float guardLightDamage = 10f;
        public float guardHeavyDamage = 30f;
        public float guardChargedDamage = 45f;
        public float guardShoveDamage = 40f;
        public float guardCounterDamage = 35f;
        [Tooltip("Guard-broken stagger before the guard meter refills.")]
        public float guardBreakStaggerSeconds = 1.2f;
        public float guardRegenDelaySeconds = 2.0f;
        public float guardRegenPerSecond = 20f;
        [Tooltip("Frontal arc that the effigy's guard covers (mirrors the player's 125°).")]
        public float guardArcDegrees = 125f;
        [Tooltip("Health fraction that still lands on a guarded hit (mirrors the player's 20% residual).")]
        public float guardedResidualHealthFraction = 0.2f;
        public GuardClassEntry[] guardClassTable = DefaultGuardTable();

        [Header("Behaviour")]
        public EffigyBehaviour behaviour = EffigyBehaviour.Idle;
        [Tooltip("Telegraphed swing: seconds between swings (idle → tell).")]
        public float swingIntervalSeconds = 2.5f;
        [Tooltip("Configurable tell so players and captures can measure reaction windows.")]
        public float swingTellSeconds = 0.6f;
        public float swingActiveSeconds = 0.15f;
        public float swingRecoverySeconds = 0.8f;
        public float swingDamage = 15f;
        public float swingGuardPressure = 18f;
        public DeflectableBy swingDeflectable = DeflectableBy.PerfectGuard;
        public DamageClass swingDamageClass = DamageClass.Low;
        public InterruptClass swingInterruptClass = InterruptClass.Light;
        [Tooltip("Sweep reach from the chest point, metres.")]
        public float swingReach = 2.0f;
        [Tooltip("Total sweep arc, degrees, centred on the effigy forward.")]
        public float swingArcDegrees = 120f;
        public float swingCapsuleRadius = 0.35f;
        [Tooltip("Perfect-guard trainer: fixed cadence, always deflectable.")]
        public float trainerIntervalSeconds = 2.0f;
        public float trainerTellSeconds = 0.5f;
        public bool reactionsInterruptSwing = false;

        [Header("Body / hurtboxes (bell-like stack: iron body first, stone plinth, brass crown)")]
        public float bodyRadius = 0.6f;
        public float chestHeight = 1.3f;
        public int lockPriority = 5;
        [Tooltip("HitDetection takes the FIRST overlapping hurtbox per sweep sub-step, so the body must precede the plinth; the plinth may not reach above MaxLegHurtboxTopMetres.")]
        public HurtboxCapsule[] hurtboxes = DefaultHurtboxes();

        [Header("Broken-state presentation (PracticeEffigyPose reads these; never combat truth)")]
        [Tooltip("Held tilt toward the player during the riposte window, degrees.")]
        public float brokenTiltDegrees = 22f;
        [Tooltip("Extra lurch at the middle of the Stagger, degrees.")]
        public float brokenStaggerOvershootDegrees = 8f;
        [Tooltip("Vertical drop of the stack while broken, metres.")]
        public float brokenSinkMetres = 0.10f;
        [Tooltip("Slow breath on the held tilt while the window is open (amplitude degrees / Hz).")]
        public float brokenBreathDegrees = 1.5f;
        public float brokenBreathHz = 0.5f;
        [Tooltip("Ember emission multiplier while broken (1 = idle glow).")]
        public float brokenEmberBoost = 3f;

        public BreakTuning ToBreakTuning()
        {
            return new BreakTuning(breakProfile.threshold, Sim.TicksFromSeconds(breakProfile.recoveryDelaySeconds), breakProfile.recoveryPerSecond / Sim.TickHz,
                Sim.TicksFromSeconds(breakProfile.breakStaggerSeconds), Sim.TicksFromSeconds(breakProfile.riposteSeconds), Sim.TicksFromSeconds(breakProfile.getUpSeconds),
                breakProfile.riposteWeakPointHealthMultiplier, Sim.TicksFromSeconds(breakProfile.riposteWeakPointSeconds));
        }

        public GuardMeterTuning ToGuardTuning()
        {
            return new GuardMeterTuning(guardMeterMax, guardLightDamage, guardHeavyDamage, guardChargedDamage, guardShoveDamage, guardCounterDamage,
                Sim.TicksFromSeconds(guardBreakStaggerSeconds), Sim.TicksFromSeconds(guardRegenDelaySeconds), guardRegenPerSecond / Sim.TickHz);
        }

        public EffigyRefillModel ToRefillModel()
        {
            return new EffigyRefillModel(healthRefillAfterSeconds > 0f ? Sim.TicksFromSeconds(healthRefillAfterSeconds) : 0, Sim.TicksFromSeconds(healthRefillRiposteGraceSeconds));
        }

        public EffigyPoseTuning ToPoseTuning()
        {
            return new EffigyPoseTuning(brokenTiltDegrees, brokenStaggerOvershootDegrees, brokenSinkMetres, brokenBreathDegrees, brokenBreathHz, brokenEmberBoost,
                breakProfile.breakStaggerSeconds, breakProfile.riposteSeconds, breakProfile.getUpSeconds);
        }

        public ZoneMultipliers ZoneMultiplier(HurtZone zone)
        {
            if (zoneMultipliers != null)
            {
                for (int i = 0; i < zoneMultipliers.Length; i++)
                {
                    ZoneMultiplierEntry e = zoneMultipliers[i];
                    if (e != null && e.zone == zone) return new ZoneMultipliers(e.health, e.brk);
                }
            }
            return ZoneMultipliers.One;
        }

        /// <summary>
        /// Hurtbox capsule track (local space, effigy facing +Z). Two independent rules decide which zone a swing registers:
        /// HitDetection walks the sweep sub-steps in time order and stops at the FIRST sub-step that overlaps anything, then within
        /// that sub-step it keeps the FIRST hurtbox in this array. So array order settles ties inside one sub-step (iron body
        /// 0.35–1.95 m first, stone plinth Leg top 0.62 m second, brass crown Head 1.60–2.35 m last) while the sub-step order is
        /// what makes overheads land on the crown: their earliest overlapping sample is the descending tip at ≈2.2 m, above the body.
        /// Verified against the synthesized kit tracks (Tools note in Docs/WaveB/B5_fixwave2_report.md): at 0.98–2.10 m spacing
        /// 24–26 of the 30 kit attacks resolve Body, 3–5 (the overheads/slams) Head, 1 (maul.dodgeattack, a rising strike from
        /// grip 0.85 m) Leg — body contacts are the normal case and the Leg zone stays reachable.
        /// </summary>
        public static HurtboxCapsule[] DefaultHurtboxes()
        {
            return new[]
            {
                new HurtboxCapsule { id = "body", zone = HurtZone.Body, surface = SurfaceFamily.Iron, a = new Vector3(0f, 0.85f, 0f), b = new Vector3(0f, 1.45f, 0f), radius = 0.5f },
                new HurtboxCapsule { id = "base", zone = HurtZone.Leg, surface = SurfaceFamily.Stone, a = new Vector3(0f, 0.12f, 0f), b = new Vector3(0f, 0.22f, 0f), radius = 0.4f },
                new HurtboxCapsule { id = "crown", zone = HurtZone.Head, surface = SurfaceFamily.Brass, a = new Vector3(0f, 1.9f, 0f), b = new Vector3(0f, 2.05f, 0f), radius = 0.3f },
            };
        }

        /// <summary>The 27 player move ids of BALANCE §6 classified per D-009 (dodge attacks count as lights; Weapon Arts as charged).</summary>
        public static GuardClassEntry[] DefaultGuardTable()
        {
            string[] weapons = { "vigil", "maul", "glaive" };
            List<GuardClassEntry> t = new List<GuardClassEntry>();
            for (int w = 0; w < weapons.Length; w++)
            {
                string p = weapons[w] + ".";
                t.Add(new GuardClassEntry { attackId = p + "light1", cls = GuardDamageClass.Light });
                t.Add(new GuardClassEntry { attackId = p + "light2", cls = GuardDamageClass.Light });
                t.Add(new GuardClassEntry { attackId = p + "light3", cls = GuardDamageClass.Light });
                t.Add(new GuardClassEntry { attackId = p + "heavy", cls = GuardDamageClass.Heavy });
                t.Add(new GuardClassEntry { attackId = p + "heavy_charged", cls = GuardDamageClass.Charged });
                t.Add(new GuardClassEntry { attackId = p + "dodge_attack", cls = GuardDamageClass.Light });
                t.Add(new GuardClassEntry { attackId = p + "guard_counter", cls = GuardDamageClass.GuardCounter });
                t.Add(new GuardClassEntry { attackId = p + "utility", cls = GuardDamageClass.Shove });
                t.Add(new GuardClassEntry { attackId = p + "art", cls = GuardDamageClass.Charged });
            }
            return t.ToArray();
        }

        /// <summary>Seconds the effigy spends broken: Break stagger + riposte window + get-up.</summary>
        public float BrokenCycleSeconds
        {
            get { return breakProfile == null ? 0f : breakProfile.breakStaggerSeconds + breakProfile.riposteSeconds + breakProfile.getUpSeconds; }
        }

        /// <summary>
        /// Generator migration to fix wave 2. Sets ONLY the fields fix wave 2 changed (refill 4 s → 10 s + 3 s grace; hurtboxes
        /// re-authored body-first with the plinth below the kit swing band; broken-state pose numbers) and stamps the version;
        /// every other tuning value on the asset is kept. Returns true when anything changed.
        ///
        /// The decision is made from the DATA, not from the version stamp alone: an asset authored before fix wave 2 has no
        /// `dataVersion` key at all, so Unity leaves the C# field initializer (= CurrentDataVersion) in place and a version
        /// comparison would silently skip exactly the assets that need migrating. `dataVersion` is only the fast path for
        /// future waves; the stale checks are the leg-before-body / leg-too-tall hurtbox rules and a refill shorter than the
        /// whole Break cycle. An operator's legal hurtbox or refill edit is not stale and survives.
        /// </summary>
        public bool ApplyFixWave2Defaults()
        {
            List<string> problems = new List<string>();
            bool versionStale = dataVersion < CurrentDataVersion;
            bool hurtboxesStale = ValidateHurtboxes(name, hurtboxes, problems) > 0;
            bool refillStale = healthRefillAfterSeconds > 0f && healthRefillAfterSeconds < BrokenCycleSeconds + healthRefillRiposteGraceSeconds;
            bool poseStale = brokenTiltDegrees <= 0f || brokenTiltDegrees > 60f || brokenBreathDegrees >= brokenTiltDegrees || brokenEmberBoost < 1f;
            if (!versionStale && !hurtboxesStale && !refillStale && !poseStale) return false;

            if (versionStale || refillStale)
            {
                healthRefillAfterSeconds = DefaultHealthRefillAfterSeconds;
                healthRefillRiposteGraceSeconds = DefaultHealthRefillRiposteGraceSeconds;
            }
            if (versionStale || hurtboxesStale) hurtboxes = DefaultHurtboxes();
            if (versionStale || poseStale)
            {
                brokenTiltDegrees = 22f;
                brokenStaggerOvershootDegrees = 8f;
                brokenSinkMetres = 0.10f;
                brokenBreathDegrees = 1.5f;
                brokenBreathHz = 0.5f;
                brokenEmberBoost = 3f;
            }
            dataVersion = CurrentDataVersion;
            return true;
        }

        public int Validate(List<string> problems)
        {
            int before = problems.Count;
            string n = name;
            if (dataVersion != CurrentDataVersion) problems.Add(n + ": dataVersion " + dataVersion + " != " + CurrentDataVersion + " (run the PracticeEffigyData generator to migrate)");
            if (maxHealth <= 0f) problems.Add(n + ": maxHealth must be > 0");
            if (healthRefillAfterSeconds < 0f) problems.Add(n + ": healthRefillAfterSeconds < 0");
            if (healthRefillRiposteGraceSeconds < 0f) problems.Add(n + ": healthRefillRiposteGraceSeconds < 0");
            if (breakProfile == null) problems.Add(n + ": breakProfile missing");
            else
            {
                if (breakProfile.threshold <= 0f) problems.Add(n + ": Break threshold must be > 0");
                if (!Mathf.Approximately(breakProfile.recoveryDelaySeconds, BossBalanceDefinition.Defaults.BreakRecoveryDelaySeconds))
                    problems.Add(n + ": Break recovery delay " + breakProfile.recoveryDelaySeconds + " != BALANCE §4 " + BossBalanceDefinition.Defaults.BreakRecoveryDelaySeconds);
                if (breakProfile.recoveryPerSecond <= 0f) problems.Add(n + ": Break recovery rate must be > 0");
                if (breakProfile.riposteSeconds < BossBalanceDefinition.Defaults.BreakPunishMinSeconds || breakProfile.riposteSeconds > BossBalanceDefinition.Defaults.BreakPunishMaxSeconds)
                    problems.Add(n + ": riposteSeconds outside BALANCE §4 [2.0,3.5]");
                if (breakProfile.riposteWeakPointSeconds > breakProfile.riposteSeconds) problems.Add(n + ": weak-point bonus longer than the punish window");
                if (breakProfile.breakStaggerSeconds < 0f || breakProfile.getUpSeconds < 0f) problems.Add(n + ": stagger/get-up seconds < 0");
                // the refill must never hide a Break: idle refill ≥ stagger + window + get-up + grace, or the dummy resets while the payoff is still on screen
                if (healthRefillAfterSeconds > 0f && healthRefillAfterSeconds < BrokenCycleSeconds + healthRefillRiposteGraceSeconds)
                    problems.Add(n + ": healthRefillAfterSeconds " + healthRefillAfterSeconds + " shorter than the Break cycle " + BrokenCycleSeconds + " + grace " + healthRefillRiposteGraceSeconds);
            }
            if (guardMeterMax <= 0f) problems.Add(n + ": guardMeterMax must be > 0");
            if (guardLightDamage <= 0f || guardHeavyDamage <= 0f || guardChargedDamage <= 0f || guardShoveDamage <= 0f || guardCounterDamage <= 0f) problems.Add(n + ": guard class damages must be > 0");
            if (guardArcDegrees <= 0f || guardArcDegrees > 360f) problems.Add(n + ": guardArcDegrees must be in (0,360]");
            if (guardedResidualHealthFraction < 0f || guardedResidualHealthFraction > 1f) problems.Add(n + ": guardedResidualHealthFraction must be in [0,1]");
            if (guardClassTable != null)
            {
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < guardClassTable.Length; i++)
                {
                    GuardClassEntry e = guardClassTable[i];
                    if (e == null) { problems.Add(n + ": guardClassTable[" + i + "] null"); continue; }
                    if (!IdRules.IsValidId(e.attackId)) problems.Add(n + ": guardClassTable[" + i + "] invalid id '" + e.attackId + "'");
                    else if (!seen.Add(e.attackId)) problems.Add(n + ": guardClassTable duplicate '" + e.attackId + "'");
                }
            }
            if (swingIntervalSeconds <= 0f || trainerIntervalSeconds <= 0f) problems.Add(n + ": swing intervals must be > 0");
            if (swingTellSeconds <= 0f || trainerTellSeconds <= 0f) problems.Add(n + ": tells must be > 0 (select before the tell)");
            if (swingActiveSeconds <= 0f || swingRecoverySeconds <= 0f) problems.Add(n + ": swing active/recovery must be > 0");
            if (swingDamage < 0f || swingGuardPressure < 0f) problems.Add(n + ": swing damage/pressure < 0");
            if (swingReach <= 0f || swingCapsuleRadius <= 0f || swingArcDegrees <= 0f || swingArcDegrees > 360f) problems.Add(n + ": swing geometry invalid");
            if (bodyRadius <= 0f || chestHeight <= 0f) problems.Add(n + ": body dimensions must be > 0");
            ValidateHurtboxes(n, hurtboxes, problems);
            if (zoneMultipliers != null)
            {
                for (int i = 0; i < zoneMultipliers.Length; i++)
                {
                    ZoneMultiplierEntry z = zoneMultipliers[i];
                    if (z == null) { problems.Add(n + ": zoneMultipliers[" + i + "] null"); continue; }
                    if (z.health <= 0f || z.brk <= 0f) problems.Add(n + ": zone " + z.zone + " multipliers must be > 0");
                }
            }
            if (brokenTiltDegrees <= 0f || brokenTiltDegrees > 60f) problems.Add(n + ": brokenTiltDegrees must be in (0,60]");
            if (brokenBreathDegrees < 0f || brokenBreathDegrees >= brokenTiltDegrees) problems.Add(n + ": brokenBreathDegrees must be in [0, brokenTiltDegrees)");
            if (brokenStaggerOvershootDegrees < 0f || brokenSinkMetres < 0f || brokenBreathHz < 0f || brokenEmberBoost < 1f) problems.Add(n + ": broken-state pose numbers invalid");
            return problems.Count - before;
        }

        /// <summary>Hurtbox rules shared by Validate and the EditMode geometry test: ids, radii, multipliers, body-before-leg order, leg top ≤ MaxLegHurtboxTopMetres.</summary>
        public static int ValidateHurtboxes(string n, HurtboxCapsule[] hurtboxes, List<string> problems)
        {
            int before = problems.Count;
            if (hurtboxes == null || hurtboxes.Length == 0) { problems.Add(n + ": at least one hurtbox"); return problems.Count - before; }
            HashSet<string> ids = new HashSet<string>();
            int firstBody = -1, firstLeg = -1;
            for (int i = 0; i < hurtboxes.Length; i++)
            {
                HurtboxCapsule h = hurtboxes[i];
                if (h == null) { problems.Add(n + ": hurtboxes[" + i + "] null"); continue; }
                if (string.IsNullOrEmpty(h.id) || !ids.Add(h.id)) problems.Add(n + ": hurtbox id missing or duplicate at " + i);
                if (h.radius <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' radius ≤ 0");
                if (h.healthMultiplier <= 0f || h.breakMultiplier <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' multipliers must be > 0");
                if (h.zone == HurtZone.Body && firstBody < 0) firstBody = i;
                if (h.zone == HurtZone.Leg)
                {
                    if (firstLeg < 0) firstLeg = i;
                    float top = Mathf.Max(h.a.y, h.b.y) + h.radius;
                    if (top > MaxLegHurtboxTopMetres + 1e-4f) problems.Add(n + ": leg hurtbox '" + h.id + "' reaches " + top.ToString("0.00") + " m > " + MaxLegHurtboxTopMetres + " m (kit sweeps would register as leg hits)");
                }
            }
            if (firstBody < 0) problems.Add(n + ": no Body-zone hurtbox");
            else if (firstLeg >= 0 && firstLeg < firstBody) problems.Add(n + ": leg hurtbox precedes the body hurtbox (HitDetection keeps the first overlap)");
            return problems.Count - before;
        }
    }
}
