// Bellwrought.Combat — the data-as-code schema for Assets/Bellwrought/Data/Weapons/attacks.json (single source of truth
// mirroring Docs/ATTACK_CATALOG.md and BALANCE.md). JsonUtility-compatible: public fields, [Serializable] classes,
// enums carried as strings and parsed by CatalogParse. Defaults are chosen so an absent field is the safe value:
// unguardable=false (guardable), allowRepeatHitsPerTarget=false (one hit per target), scale 0 => 1.
using System;

namespace Bellwrought.Combat
{
    [Serializable]
    public sealed class CatalogFile
    {
        public string schema = "";
        public string source = "";
        public CatalogRules rules = new CatalogRules();
        public CatalogPlayer player = new CatalogPlayer();
        public CatalogWeapon[] weapons = Array.Empty<CatalogWeapon>();
        public CatalogAttack[] attacks = Array.Empty<CatalogAttack>();

        public const string Schema = "bellwrought.attack-catalog/1";
    }

    [Serializable]
    public sealed class CatalogRules
    {
        public float guardArcDegrees;
        public float guardReduction;
        public float perfectWindowSeconds;
        public int perfectGraceTicks;
        public float perfectGuardStaminaScale;
        public float postHitProtectionSeconds;
        public float perfectGuardTollLight;
        public float perfectGuardTollMedium;
        public float perfectGuardTollHeavy;
        public float perfectGuardTollGrab;
        public float breakRecoverMultiplier;
        public float tollOnBreak;
        public float tollDodgeFollowUp;
        public float dodgeFollowUpWindowSeconds;
        public float tollLightChain;
        public float tollRecoveryHeavy;
        public float tollCloseCall;
        public float closeCallCooldownSeconds;
        public float closeCallMetres;
        public int closeCallMaxPerInstance;
        public float hitStopGuarded;
        public float hitStopPerfectGuard;
        public float impulseGuarded;
        public float impulsePerfectGuard;
        public float impulseCapLight;
        public float impulseCapHeavy;
        public float impulseCapPerfectGuard;
        public float impulseCapBreak;
        public float impulseCapArt;
        public float impulseCapPhase;
        public float trueComboDamageCap;
        public float deathBossFreezeSeconds;
        public float deathScreenSeconds;
        public float deathMenuSeconds;
        public float guardDamageLight;
        public float guardDamageHeavy;
        public float guardDamageCharged;
        public float guardDamageShove;
        public float guardDamageGuardCounter;
    }

    [Serializable]
    public sealed class CatalogPlayer
    {
        public float maxHealth;
        public float maxStamina;
        public float maxToll;
        public int phials;
        public float baseMoveSpeed;
        public float acceleration;
        public float deceleration;
        public float facingSpeedFree;
        public float facingSpeedLocked;
        public float staminaRegen;
        public float guardedStaminaRegen;
        public float regenDelaySeconds;
        public float exhaustionDelaySeconds;
        public float dodgeStamina;
        public float dodgeDurationSeconds;
        public float dodgeIFrameStart;
        public float dodgeIFrameEnd;
        public float dodgeTravelMetres;
        public float dodgeTravelEndSeconds;
        public float dodgeBufferSeconds;
        public float dodgeLateCancelSeconds;
        public float dodgeAttackEarliestSeconds;
        public float dodgeEaseExponent;
        public float exhaustedMoveSpeedScale;
        public float phialDurationSeconds;
        public float phialApplySeconds;
        public float phialHeal;
        public float phialMoveSpeedScale;
        public float phialCancelFromSeconds;
        public int guardEnterTicks;
        public float guardExitSeconds;
        public float guardImpactSeconds;
        public float deflectSeconds;
        public float deflectCancelFromSeconds;
        public float guardBreakSeconds;
        public float guardMoveSpeedScale;
        public float guardFacingScale;
        public float hurtLightSeconds;
        public float hurtHeavySeconds;
        public float victoryBeatSeconds;
        public int bufferLightTicks;
        public int bufferHeavyTicks;
        public int bufferGuardTicks;
        public int bufferUtilityTicks;
        public int bufferArtTicks;
        public int bufferPhialTicks;
        public float tollDecayDelaySeconds;
        public float tollDecayPerSecond;
        public float tollFloor;
        public float capsuleRadius;
        public float capsuleHeight;
        public float skinMetres;
        public float softPushSpeed;
        public float bodyOverlapReportSeconds;
        public float hurtboxBodyRadius;
        public float hurtboxHeadRadius;
        public float chestHeight;
        public float softLockAngleDegrees;
        public float lockSwitchCooldownSeconds;
        public float aimDeadZoneMetres;
        public float moveDeadZone;
    }

    [Serializable]
    public sealed class CatalogWeapon
    {
        public string id = "";
        public string displayName = "";
        public string clipToken = "";
        /// <summary>FBX subject under Art/Generated/Weapons/&lt;artSubject&gt;/sk_&lt;artSubject&gt;.fbx (B4 export); the prefab generator attaches it under Weapon_R.</summary>
        public string artSubject = "";
        public float moveSpeed;
        public float dodgeDistance;
        public float guardStability;
        public float breakMultiplier;
        public float counterWindow;
        public float chargeHoldTurnRate;
        public float artRecoverSeconds;
        public float reachMetres;
        public string dodgeAttackDirection = "";
        public string utilityBehaviour = "";
        public CatalogChainLink[] chain = Array.Empty<CatalogChainLink>();
        public string light1 = "";
        public string light2 = "";
        public string light3 = "";
        public string heavy = "";
        public string charged = "";
        public string dodgeAttack = "";
        public string guardCounter = "";
        public string utility = "";
        public string[] artParts = Array.Empty<string>();
    }

    /// <summary>One capsule of the weapon chain: from socket <see cref="from"/> at <see cref="a"/> m to socket <see cref="to"/> at <see cref="b"/> m along the weapon axis.</summary>
    [Serializable]
    public sealed class CatalogChainLink
    {
        public string from = "";
        public string to = "";
        public float radius;
        public string band = "";
        public float a;
        public float b;
        public int shapeSet;
    }

    [Serializable]
    public sealed class CatalogAttack
    {
        public string id = "";
        public string name = "";
        public string debugName = "";
        public string owner = "";
        public string bossId = "";
        public string weapon = "";
        public string category = "";
        public string clip = "";
        public float expectedClipLength;
        public string expectedClipHash = "";
        public float entryBlend;
        public float windUpEnd;
        public float trackingStart;
        public float trackingEnd;
        public float correctionCap;
        public bool sweepTracking;
        public CatalogWindow[] active = Array.Empty<CatalogWindow>();
        public float recoveryEnd;
        public float recoveryEndMax;
        public CatalogCancel[] cancels = Array.Empty<CatalogCancel>();
        public CatalogArmor[] hyperarmor = Array.Empty<CatalogArmor>();
        public CatalogArmor[] invulnerability = Array.Empty<CatalogArmor>();
        public float comboStart;
        public float comboEnd;
        public float chargeThreshold;
        public float fullCharge;
        public float branchAt;
        public CatalogMotion motion = new CatalogMotion();
        public float turnRate;
        public bool mayClipArenaEdges;
        public float maxSweepStep;
        public CatalogArc arc = new CatalogArc();
        public float damage;
        public float damageMax;
        public float breakDamage;
        public float breakDamageMax;
        public float guardPressure;
        public float perfectGuardBreak;
        public float guardPierce;
        public string guardDamageClass = "";
        public CatalogKnockback knockback = new CatalogKnockback();
        public string interruptClass = "";
        public string damageClass = "";
        public string punishClass = "";
        public float hitStop;
        public float impulse;
        public int impulseCategory;
        public string deflectable = "";
        public bool unguardable;
        public bool dodgeOnly;
        public bool piercesPostHit;
        public bool allowRepeatHitsPerTarget;
        public CatalogBands bands = new CatalogBands();
        public float stamina;
        public float toll;
        public CatalogCue[] audio = Array.Empty<CatalogCue>();
        public CatalogCue[] vfx = Array.Empty<CatalogCue>();
        public string accessibilityCue = "";
        public string[] contactSockets = Array.Empty<string>();
        public string[] qaTags = Array.Empty<string>();
        public string notes = "";
    }

    [Serializable]
    public sealed class CatalogWindow
    {
        public float start;
        public float end;
        public int shapeSet;
        public float damageScale;
        public float breakScale;
        public bool newInstance;
        public bool skipIfParentHit;
    }

    [Serializable]
    public sealed class CatalogCancel
    {
        public float start;
        public float end;
        public string[] allowed = Array.Empty<string>();
    }

    [Serializable]
    public sealed class CatalogArmor
    {
        public float start;
        public float end;
        public string resists = "";
    }

    [Serializable]
    public sealed class CatalogMotion
    {
        public float forward;
        public float lateral;
        public float start;
        public float end;
    }

    [Serializable]
    public sealed class CatalogArc
    {
        public string kind = "";
        public float startYaw;
        public float endYaw;
        public float startPitch;
        public float endPitch;
        public float gripHeight;
        public float reachScale;
        public float radialMetres;
    }

    [Serializable]
    public sealed class CatalogKnockback
    {
        public float metres;
        public float seconds;
        public string direction = "";
        public float authoredX;
        public float authoredZ;
    }

    [Serializable]
    public sealed class CatalogBands
    {
        public bool authored;
        public float blade, bladeBreak, shaft, shaftBreak, head, headBreak, haft, haftBreak;

        public bool IsAuthored => authored;

        public ContactBandRule ToRule()
        {
            return new ContactBandRule
            {
                bladeDamage = blade, bladeBreak = bladeBreak, shaftDamage = shaft, shaftBreak = shaftBreak,
                headDamage = head, headBreak = headBreak, haftDamage = haft, haftBreak = haftBreak,
            };
        }
    }

    [Serializable]
    public sealed class CatalogCue
    {
        public float time;
        public string cue = "";
    }

    /// <summary>String → enum helpers for the catalog (case-insensitive; fallback on empty or unknown).</summary>
    public static class CatalogParse
    {
        public static T Enum<T>(string text, T fallback) where T : struct
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            T value;
            return System.Enum.TryParse(text.Trim(), true, out value) ? value : fallback;
        }

        /// <summary>vigil → VigilBlade, maul → GraveMaul, glaive → ThornGlaive; also accepts the enum names.</summary>
        public static WeaponId WeaponId(string token)
        {
            if (string.IsNullOrEmpty(token)) return Bellwrought.WeaponId.None;
            switch (token.Trim().ToLowerInvariant())
            {
                case "vigil": case "vigilblade": case "vigil_blade": return Bellwrought.WeaponId.VigilBlade;
                case "maul": case "gravemaul": case "grave_maul": return Bellwrought.WeaponId.GraveMaul;
                case "glaive": case "thornglaive": case "thorn_glaive": return Bellwrought.WeaponId.ThornGlaive;
                default: return Bellwrought.WeaponId.None;
            }
        }

        public static string WeaponToken(WeaponId id)
        {
            switch (id)
            {
                case Bellwrought.WeaponId.VigilBlade: return "vigil";
                case Bellwrought.WeaponId.GraveMaul: return "maul";
                case Bellwrought.WeaponId.ThornGlaive: return "glaive";
                default: return "";
            }
        }

        public static CancelMask CancelMask(string[] names)
        {
            CancelMask m = Combat.CancelMask.None;
            if (names == null) return m;
            for (int i = 0; i < names.Length; i++)
            {
                string n = names[i];
                if (string.IsNullOrEmpty(n)) continue;
                if (string.Equals(n, "all", StringComparison.OrdinalIgnoreCase)) return Combat.CancelMask.All;
                CancelMask one;
                if (System.Enum.TryParse(n.Trim(), true, out one)) m |= one;
            }
            return m;
        }

        public static string[] CancelNames(CancelMask mask)
        {
            if (mask == Combat.CancelMask.All) return new[] { "all" };
            int count = 0;
            for (int b = 0; b < 7; b++) if (((int)mask & (1 << b)) != 0) count++;
            string[] names = new string[count];
            int k = 0;
            for (int b = 0; b < 7; b++)
            {
                CancelMask bit = (CancelMask)(1 << b);
                if ((mask & bit) != 0) names[k++] = bit.ToString();
            }
            return names;
        }
    }
}
