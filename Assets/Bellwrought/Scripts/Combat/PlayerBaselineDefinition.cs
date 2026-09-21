// Bellwrought.Combat — The Unfinished's baseline numbers (BALANCE.md §1–§4, spec §12.2–§12.10) plus the proposed state
// durations from A3 §1.2. Authored in Data/Weapons/attacks.json ("player" block); compiled into this asset.
using UnityEngine;

namespace Bellwrought.Combat
{
    public sealed class PlayerBaselineDefinition : ScriptableObject
    {
        [SerializeField] private float maxHealth;
        [SerializeField] private float maxStamina;
        [SerializeField] private float maxToll;
        [SerializeField] private int phials;
        [SerializeField] private float baseMoveSpeed;
        [SerializeField] private float acceleration;
        [SerializeField] private float deceleration;
        [SerializeField] private float facingSpeedFree;
        [SerializeField] private float facingSpeedLocked;
        [SerializeField] private float staminaRegen;
        [SerializeField] private float guardedStaminaRegen;
        [SerializeField] private float regenDelaySeconds;
        [SerializeField] private float exhaustionDelaySeconds;
        [SerializeField] private float dodgeStamina;
        [SerializeField] private float dodgeDurationSeconds;
        [SerializeField] private float dodgeIFrameStart;
        [SerializeField] private float dodgeIFrameEnd;
        [SerializeField] private float dodgeTravelMetres;
        [SerializeField] private float dodgeTravelEndSeconds;
        [SerializeField] private float dodgeBufferSeconds;
        [SerializeField] private float dodgeLateCancelSeconds;
        [SerializeField] private float dodgeAttackEarliestSeconds;
        [SerializeField] private float dodgeEaseExponent;
        [SerializeField] private float exhaustedMoveSpeedScale;
        [SerializeField] private float phialDurationSeconds;
        [SerializeField] private float phialApplySeconds;
        [SerializeField] private float phialHeal;
        [SerializeField] private float phialMoveSpeedScale;
        [SerializeField] private float phialCancelFromSeconds;
        [SerializeField] private int guardEnterTicks;
        [SerializeField] private float guardExitSeconds;
        [SerializeField] private float guardImpactSeconds;
        [SerializeField] private float deflectSeconds;
        [SerializeField] private float deflectCancelFromSeconds;
        [SerializeField] private float guardBreakSeconds;
        [SerializeField] private float guardMoveSpeedScale;
        [SerializeField] private float guardFacingScale;
        [SerializeField] private float hurtLightSeconds;
        [SerializeField] private float hurtHeavySeconds;
        [SerializeField] private float victoryBeatSeconds;
        [SerializeField] private int bufferLightTicks;
        [SerializeField] private int bufferHeavyTicks;
        [SerializeField] private int bufferGuardTicks;
        [SerializeField] private int bufferUtilityTicks;
        [SerializeField] private int bufferArtTicks;
        [SerializeField] private int bufferPhialTicks;
        [SerializeField] private float tollDecayDelaySeconds;
        [SerializeField] private float tollDecayPerSecond;
        [SerializeField] private float tollFloor;
        [SerializeField] private float capsuleRadius;
        [SerializeField] private float capsuleHeight;
        [SerializeField] private float skinMetres;
        [SerializeField] private float softPushSpeed;
        [SerializeField] private float bodyOverlapReportSeconds;
        [SerializeField] private float hurtboxBodyRadius;
        [SerializeField] private float hurtboxHeadRadius;
        [SerializeField] private float chestHeight;
        [SerializeField] private float softLockAngleDegrees;
        [SerializeField] private float lockSwitchCooldownSeconds;
        [SerializeField] private float aimDeadZoneMetres;
        [SerializeField] private float moveDeadZone;

        public float MaxHealth => maxHealth;
        public float MaxStamina => maxStamina;
        public float MaxToll => maxToll;
        public int Phials => phials;
        public float BaseMoveSpeed => baseMoveSpeed;
        public float Acceleration => acceleration;
        public float Deceleration => deceleration;
        public float FacingSpeedFree => facingSpeedFree;
        public float FacingSpeedLocked => facingSpeedLocked;
        public float StaminaRegen => staminaRegen;
        public float GuardedStaminaRegen => guardedStaminaRegen;
        public int RegenDelayTicks => Sim.TicksFromSeconds(regenDelaySeconds);
        public int ExhaustionDelayTicks => Sim.TicksFromSeconds(exhaustionDelaySeconds);
        public float DodgeStamina => dodgeStamina;
        public int DodgeDurationTicks => Sim.TicksFromSeconds(dodgeDurationSeconds);
        public int DodgeIFrameStartTick => Sim.TicksFromSeconds(dodgeIFrameStart);
        public int DodgeIFrameEndTick => Sim.TicksFromSeconds(dodgeIFrameEnd);
        public float DodgeTravelMetres => dodgeTravelMetres;
        public int DodgeTravelEndTick => Sim.TicksFromSeconds(dodgeTravelEndSeconds);
        public int DodgeBufferTicks => Sim.TicksFromSeconds(dodgeBufferSeconds);
        public int DodgeLateCancelTick => Sim.TicksFromSeconds(dodgeLateCancelSeconds);
        public int DodgeAttackEarliestTick => Sim.TicksFromSeconds(dodgeAttackEarliestSeconds);
        /// <summary>
        /// Wave F (F-7): the exponent of the roll's travel S-curve, read by <see cref="MotionSpec.Progress(float,float)"/>.
        /// 0 keeps the hard-coded smoothstep every other authored move uses; 1 is linear; 2 (the authored value) is a
        /// sharper S that puts more of the roll's travel inside the i-frame window. Before this it was serialized,
        /// exposed and read by nothing.
        /// </summary>
        public float DodgeEaseExponent => dodgeEaseExponent;
        /// <summary>
        /// Wave F (F-4): free move-speed scale while <see cref="PlayerResources.IsExhausted"/>. Exhaustion used to have
        /// no physical consequence at all - IsExhausted was read by two tests and nothing else. 0 or less disables it.
        /// </summary>
        public float ExhaustedMoveSpeedScale => exhaustedMoveSpeedScale;
        public int PhialDurationTicks => Sim.TicksFromSeconds(phialDurationSeconds);
        public int PhialApplyTick => Sim.TicksFromSeconds(phialApplySeconds);
        public float PhialHeal => phialHeal;
        public float PhialMoveSpeedScale => phialMoveSpeedScale;
        public int PhialCancelFromTick => Sim.TicksFromSeconds(phialCancelFromSeconds);
        public int GuardEnterTicks => guardEnterTicks;
        public int GuardExitTicks => Sim.TicksFromSeconds(guardExitSeconds);
        public int GuardImpactTicks => Sim.TicksFromSeconds(guardImpactSeconds);
        public int DeflectTicks => Sim.TicksFromSeconds(deflectSeconds);
        public int DeflectCancelFromTick => Sim.TicksFromSeconds(deflectCancelFromSeconds);
        public int GuardBreakTicks => Sim.TicksFromSeconds(guardBreakSeconds);
        public float GuardMoveSpeedScale => guardMoveSpeedScale;
        public float GuardFacingScale => guardFacingScale;
        public int HurtLightTicks => Sim.TicksFromSeconds(hurtLightSeconds);
        public int HurtHeavyTicks => Sim.TicksFromSeconds(hurtHeavySeconds);
        public int VictoryBeatTicks => Sim.TicksFromSeconds(victoryBeatSeconds);
        public int TollDecayDelayTicks => Sim.TicksFromSeconds(tollDecayDelaySeconds);
        public float TollDecayPerSecond => tollDecayPerSecond;
        public float TollFloor => tollFloor;
        public float CapsuleRadius => capsuleRadius;
        public float CapsuleHeight => capsuleHeight;
        public float SkinMetres => skinMetres;
        public float SoftPushSpeed => softPushSpeed;
        public int BodyOverlapReportTicks => Sim.TicksFromSeconds(bodyOverlapReportSeconds);
        public float HurtboxBodyRadius => hurtboxBodyRadius;
        public float HurtboxHeadRadius => hurtboxHeadRadius;
        public float ChestHeight => chestHeight;
        public float SoftLockAngleDegrees => softLockAngleDegrees;
        public int LockSwitchCooldownTicks => Sim.TicksFromSeconds(lockSwitchCooldownSeconds);
        public float AimDeadZoneMetres => aimDeadZoneMetres;
        public float MoveDeadZone => moveDeadZone;

        /// <summary>Buffer length in ticks for a bufferable action (SHARED_CONTRACTS §3). 0 = not buffered.</summary>
        public int BufferTicks(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Dodge: return DodgeBufferTicks;
                case PlayerAction.Light: return bufferLightTicks;
                case PlayerAction.Heavy: return bufferHeavyTicks;
                case PlayerAction.Guard: return bufferGuardTicks;
                case PlayerAction.Utility: return bufferUtilityTicks;
                case PlayerAction.WeaponArt: return bufferArtTicks;
                case PlayerAction.Phial: return bufferPhialTicks;
                default: return 0;
            }
        }

        public void Apply(CatalogPlayer p)
        {
            maxHealth = p.maxHealth;
            maxStamina = p.maxStamina;
            maxToll = p.maxToll;
            phials = p.phials;
            baseMoveSpeed = p.baseMoveSpeed;
            acceleration = p.acceleration;
            deceleration = p.deceleration;
            facingSpeedFree = p.facingSpeedFree;
            facingSpeedLocked = p.facingSpeedLocked;
            staminaRegen = p.staminaRegen;
            guardedStaminaRegen = p.guardedStaminaRegen;
            regenDelaySeconds = p.regenDelaySeconds;
            exhaustionDelaySeconds = p.exhaustionDelaySeconds;
            dodgeStamina = p.dodgeStamina;
            dodgeDurationSeconds = p.dodgeDurationSeconds;
            dodgeIFrameStart = p.dodgeIFrameStart;
            dodgeIFrameEnd = p.dodgeIFrameEnd;
            dodgeTravelMetres = p.dodgeTravelMetres;
            dodgeTravelEndSeconds = p.dodgeTravelEndSeconds;
            dodgeBufferSeconds = p.dodgeBufferSeconds;
            dodgeLateCancelSeconds = p.dodgeLateCancelSeconds;
            dodgeAttackEarliestSeconds = p.dodgeAttackEarliestSeconds;
            dodgeEaseExponent = p.dodgeEaseExponent;
            exhaustedMoveSpeedScale = p.exhaustedMoveSpeedScale;
            phialDurationSeconds = p.phialDurationSeconds;
            phialApplySeconds = p.phialApplySeconds;
            phialHeal = p.phialHeal;
            phialMoveSpeedScale = p.phialMoveSpeedScale;
            phialCancelFromSeconds = p.phialCancelFromSeconds;
            guardEnterTicks = p.guardEnterTicks;
            guardExitSeconds = p.guardExitSeconds;
            guardImpactSeconds = p.guardImpactSeconds;
            deflectSeconds = p.deflectSeconds;
            deflectCancelFromSeconds = p.deflectCancelFromSeconds;
            guardBreakSeconds = p.guardBreakSeconds;
            guardMoveSpeedScale = p.guardMoveSpeedScale;
            guardFacingScale = p.guardFacingScale;
            hurtLightSeconds = p.hurtLightSeconds;
            hurtHeavySeconds = p.hurtHeavySeconds;
            victoryBeatSeconds = p.victoryBeatSeconds;
            bufferLightTicks = p.bufferLightTicks;
            bufferHeavyTicks = p.bufferHeavyTicks;
            bufferGuardTicks = p.bufferGuardTicks;
            bufferUtilityTicks = p.bufferUtilityTicks;
            bufferArtTicks = p.bufferArtTicks;
            bufferPhialTicks = p.bufferPhialTicks;
            tollDecayDelaySeconds = p.tollDecayDelaySeconds;
            tollDecayPerSecond = p.tollDecayPerSecond;
            tollFloor = p.tollFloor;
            capsuleRadius = p.capsuleRadius;
            capsuleHeight = p.capsuleHeight;
            skinMetres = p.skinMetres;
            softPushSpeed = p.softPushSpeed;
            bodyOverlapReportSeconds = p.bodyOverlapReportSeconds;
            hurtboxBodyRadius = p.hurtboxBodyRadius;
            hurtboxHeadRadius = p.hurtboxHeadRadius;
            chestHeight = p.chestHeight;
            softLockAngleDegrees = p.softLockAngleDegrees;
            lockSwitchCooldownSeconds = p.lockSwitchCooldownSeconds;
            aimDeadZoneMetres = p.aimDeadZoneMetres;
            moveDeadZone = p.moveDeadZone;
        }
    }
}
