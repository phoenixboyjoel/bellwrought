// Bellwrought.Bosses — every number the Practice Effigy uses (spec §14.5; task F1-05 "all numbers on a PracticeEffigyDefinition
// asset"). Generated to Assets/Bellwrought/Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset by PracticeEffigyGenerator.
// Break/posture values follow BALANCE.md §4 (delay 3.0 s, punish 2.0–3.5 s) with Morrowfang's §7 row (255, 30/s, 2.4 s,
// head 1.15× / 1.4 s) as the model the Combat Lab trains for; a BALANCE row for the effigy is requested in the B5 report.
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
        public const string SwingAttackId = "effigy.p1.swing";
        public const string TrainerAttackId = "effigy.p1.trainer_swing";
        public const string SwingCueId = "effigy.swing_tell";
        public const string TrainerCueId = "effigy.trainer_tell";

        [Header("Health (dummy: never dies unless canDie)")]
        public float maxHealth = 1000f;
        public bool canDie = false;
        [Tooltip("Seconds without a hit before health refills to max (0 = never). Lets DPS sessions repeat without resets.")]
        public float healthRefillAfterSeconds = 4.0f;

        [Header("Break / posture (BALANCE §4 + Morrowfang §7 row)")]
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

        [Header("Body / hurtboxes (bell-like stack: stone base, iron body, brass crown)")]
        public float bodyRadius = 0.6f;
        public float chestHeight = 1.3f;
        public int lockPriority = 5;
        public HurtboxCapsule[] hurtboxes = new[]
        {
            new HurtboxCapsule { id = "base", zone = HurtZone.Leg, surface = SurfaceFamily.Stone, a = new Vector3(0f, 0.15f, 0f), b = new Vector3(0f, 0.45f, 0f), radius = 0.55f },
            new HurtboxCapsule { id = "body", zone = HurtZone.Body, surface = SurfaceFamily.Iron, a = new Vector3(0f, 0.7f, 0f), b = new Vector3(0f, 1.6f, 0f), radius = 0.5f },
            new HurtboxCapsule { id = "crown", zone = HurtZone.Head, surface = SurfaceFamily.Brass, a = new Vector3(0f, 1.85f, 0f), b = new Vector3(0f, 2.05f, 0f), radius = 0.3f },
        };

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

        public int Validate(List<string> problems)
        {
            int before = problems.Count;
            string n = name;
            if (maxHealth <= 0f) problems.Add(n + ": maxHealth must be > 0");
            if (healthRefillAfterSeconds < 0f) problems.Add(n + ": healthRefillAfterSeconds < 0");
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
            if (hurtboxes == null || hurtboxes.Length == 0) problems.Add(n + ": at least one hurtbox");
            else
            {
                HashSet<string> ids = new HashSet<string>();
                for (int i = 0; i < hurtboxes.Length; i++)
                {
                    HurtboxCapsule h = hurtboxes[i];
                    if (h == null) { problems.Add(n + ": hurtboxes[" + i + "] null"); continue; }
                    if (string.IsNullOrEmpty(h.id) || !ids.Add(h.id)) problems.Add(n + ": hurtbox id missing or duplicate at " + i);
                    if (h.radius <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' radius ≤ 0");
                    if (h.healthMultiplier <= 0f || h.breakMultiplier <= 0f) problems.Add(n + ": hurtbox '" + h.id + "' multipliers must be > 0");
                }
            }
            if (zoneMultipliers != null)
            {
                for (int i = 0; i < zoneMultipliers.Length; i++)
                {
                    ZoneMultiplierEntry z = zoneMultipliers[i];
                    if (z == null) { problems.Add(n + ": zoneMultipliers[" + i + "] null"); continue; }
                    if (z.health <= 0f || z.brk <= 0f) problems.Add(n + ": zone " + z.zone + " multipliers must be > 0");
                }
            }
            return problems.Count - before;
        }
    }
}
