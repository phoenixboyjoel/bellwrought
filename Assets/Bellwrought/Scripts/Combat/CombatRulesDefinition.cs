// Bellwrought.Combat — resolver-wide tuning knobs (BALANCE.md §1, §3, §4; SHARED_CONTRACTS §5.2). Every value is a
// starting value authored in Data/Weapons/attacks.json ("rules" block) and compiled into this asset by the data
// generator; nothing here is a C# constant.
using UnityEngine;

namespace Bellwrought.Combat
{
    public sealed class CombatRulesDefinition : ScriptableObject
    {
        [SerializeField] private float guardArcDegrees;
        [SerializeField] private float guardReduction;
        [SerializeField] private float perfectWindowSeconds;
        [SerializeField] private int perfectGraceTicks;
        [SerializeField] private float perfectGuardStaminaScale;
        [SerializeField] private float postHitProtectionSeconds;
        [SerializeField] private float perfectGuardTollLight;
        [SerializeField] private float perfectGuardTollMedium;
        [SerializeField] private float perfectGuardTollHeavy;
        [SerializeField] private float perfectGuardTollGrab;
        [SerializeField] private float breakRecoverMultiplier;
        [SerializeField] private float tollOnBreak;
        [SerializeField] private float tollDodgeFollowUp;
        [SerializeField] private float dodgeFollowUpWindowSeconds;
        [SerializeField] private float tollLightChain;
        [SerializeField] private float tollRecoveryHeavy;
        [SerializeField] private float tollCloseCall;
        [SerializeField] private float closeCallCooldownSeconds;
        [SerializeField] private float closeCallMetres;
        [SerializeField] private int closeCallMaxPerInstance;
        [SerializeField] private float hitStopGuarded;
        [SerializeField] private float hitStopPerfectGuard;
        [SerializeField] private float impulseGuarded;
        [SerializeField] private float impulsePerfectGuard;
        [SerializeField] private float impulseCapLight;
        [SerializeField] private float impulseCapHeavy;
        [SerializeField] private float impulseCapPerfectGuard;
        [SerializeField] private float impulseCapBreak;
        [SerializeField] private float impulseCapArt;
        [SerializeField] private float impulseCapPhase;
        [SerializeField] private float trueComboDamageCap;
        [SerializeField] private float deathBossFreezeSeconds;
        [SerializeField] private float deathScreenSeconds;
        [SerializeField] private float deathMenuSeconds;
        [SerializeField] private float guardDamageLight;
        [SerializeField] private float guardDamageHeavy;
        [SerializeField] private float guardDamageCharged;
        [SerializeField] private float guardDamageShove;
        [SerializeField] private float guardDamageGuardCounter;

        public float GuardArcDegrees => guardArcDegrees;
        /// <summary>0.80: the guarded fraction; the residual (1 − reduction) reaches health.</summary>
        public float GuardReduction => guardReduction;
        public float PerfectWindowSeconds => perfectWindowSeconds;
        public int PerfectWindowTicks => Sim.TicksFromSeconds(perfectWindowSeconds);
        /// <summary>Late grace measured by input timestamp (2 ticks = 0.033 s); also the finalization deferral.</summary>
        public int PerfectGraceTicks => perfectGraceTicks;
        public float PerfectGuardStaminaScale => perfectGuardStaminaScale;
        public float PostHitProtectionSeconds => postHitProtectionSeconds;
        public int PostHitProtectionTicks => Sim.TicksFromSeconds(postHitProtectionSeconds);
        public float BreakRecoverMultiplier => breakRecoverMultiplier;
        public float TollOnBreak => tollOnBreak;
        public float TollDodgeFollowUp => tollDodgeFollowUp;
        public int DodgeFollowUpWindowTicks => Sim.TicksFromSeconds(dodgeFollowUpWindowSeconds);
        public float TollLightChain => tollLightChain;
        public float TollRecoveryHeavy => tollRecoveryHeavy;
        public float TollCloseCall => tollCloseCall;
        public int CloseCallCooldownTicks => Sim.TicksFromSeconds(closeCallCooldownSeconds);
        public float CloseCallMetres => closeCallMetres;
        public int CloseCallMaxPerInstance => closeCallMaxPerInstance;
        public float HitStopGuarded => hitStopGuarded;
        public float HitStopPerfectGuard => hitStopPerfectGuard;
        public float ImpulseGuarded => impulseGuarded;
        public float ImpulsePerfectGuard => impulsePerfectGuard;
        public float TrueComboDamageCap => trueComboDamageCap;
        public float DeathBossFreezeSeconds => deathBossFreezeSeconds;
        public float DeathScreenSeconds => deathScreenSeconds;
        public float DeathMenuSeconds => deathMenuSeconds;

        /// <summary>Toll for a perfect guard by attack severity (spec 14–25).</summary>
        public float PerfectGuardToll(InterruptClass severity)
        {
            switch (severity)
            {
                case InterruptClass.Medium: return perfectGuardTollMedium;
                case InterruptClass.Heavy: return perfectGuardTollHeavy;
                case InterruptClass.Grab: return perfectGuardTollGrab;
                default: return perfectGuardTollLight;
            }
        }

        /// <summary>§24.8 camera impulse maxima by category (0 light, 1 heavy, 2 perfect guard, 3 Break, 4 Weapon Art, 5 boss phase).</summary>
        public float ImpulseCap(byte category)
        {
            switch (category)
            {
                case 1: return impulseCapHeavy;
                case 2: return impulseCapPerfectGuard;
                case 3: return impulseCapBreak;
                case 4: return impulseCapArt;
                case 5: return impulseCapPhase;
                default: return impulseCapLight;
            }
        }

        /// <summary>D-009 class table: guard pressure a player attack applies to a boss guard meter.</summary>
        public float GuardDamageFor(GuardDamageClass cls)
        {
            switch (cls)
            {
                case GuardDamageClass.Light: return guardDamageLight;
                case GuardDamageClass.Heavy: return guardDamageHeavy;
                case GuardDamageClass.Charged: return guardDamageCharged;
                case GuardDamageClass.Shove: return guardDamageShove;
                case GuardDamageClass.GuardCounter: return guardDamageGuardCounter;
                default: return 0f;
            }
        }

        public void Apply(CatalogRules r)
        {
            guardArcDegrees = r.guardArcDegrees;
            guardReduction = r.guardReduction;
            perfectWindowSeconds = r.perfectWindowSeconds;
            perfectGraceTicks = r.perfectGraceTicks;
            perfectGuardStaminaScale = r.perfectGuardStaminaScale;
            postHitProtectionSeconds = r.postHitProtectionSeconds;
            perfectGuardTollLight = r.perfectGuardTollLight;
            perfectGuardTollMedium = r.perfectGuardTollMedium;
            perfectGuardTollHeavy = r.perfectGuardTollHeavy;
            perfectGuardTollGrab = r.perfectGuardTollGrab;
            breakRecoverMultiplier = r.breakRecoverMultiplier;
            tollOnBreak = r.tollOnBreak;
            tollDodgeFollowUp = r.tollDodgeFollowUp;
            dodgeFollowUpWindowSeconds = r.dodgeFollowUpWindowSeconds;
            tollLightChain = r.tollLightChain;
            tollRecoveryHeavy = r.tollRecoveryHeavy;
            tollCloseCall = r.tollCloseCall;
            closeCallCooldownSeconds = r.closeCallCooldownSeconds;
            closeCallMetres = r.closeCallMetres;
            closeCallMaxPerInstance = r.closeCallMaxPerInstance;
            hitStopGuarded = r.hitStopGuarded;
            hitStopPerfectGuard = r.hitStopPerfectGuard;
            impulseGuarded = r.impulseGuarded;
            impulsePerfectGuard = r.impulsePerfectGuard;
            impulseCapLight = r.impulseCapLight;
            impulseCapHeavy = r.impulseCapHeavy;
            impulseCapPerfectGuard = r.impulseCapPerfectGuard;
            impulseCapBreak = r.impulseCapBreak;
            impulseCapArt = r.impulseCapArt;
            impulseCapPhase = r.impulseCapPhase;
            trueComboDamageCap = r.trueComboDamageCap;
            deathBossFreezeSeconds = r.deathBossFreezeSeconds;
            deathScreenSeconds = r.deathScreenSeconds;
            deathMenuSeconds = r.deathMenuSeconds;
            guardDamageLight = r.guardDamageLight;
            guardDamageHeavy = r.guardDamageHeavy;
            guardDamageCharged = r.guardDamageCharged;
            guardDamageShove = r.guardDamageShove;
            guardDamageGuardCounter = r.guardDamageGuardCounter;
        }
    }
}
