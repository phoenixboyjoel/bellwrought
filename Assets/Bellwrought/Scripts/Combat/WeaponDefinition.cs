// Bellwrought.Combat — one of the three weapons (spec §13, BALANCE §6.1, A3 §4.1 weapon-level data, A5 socket chain).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Combat
{
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private WeaponId weaponId;
        [SerializeField] private string id = "";
        [SerializeField] private string displayName = "";
        /// <summary>Clip-name token per SHARED_CONTRACTS §13: unfinished_&lt;token&gt;_&lt;clip&gt;.</summary>
        [SerializeField] private string clipToken = "";
        /// <summary>FBX subject folder/file stem under Art/Generated/Weapons (vigil_blade, grave_maul, thorn_glaive); "" = no weapon art.</summary>
        [SerializeField] private string artSubject = "";
        [SerializeField] private float moveSpeedMultiplier;
        [SerializeField] private float dodgeDistanceMultiplier;
        [SerializeField] private float guardStability;
        [SerializeField] private float breakMultiplier;
        [SerializeField] private float counterWindowSeconds;
        [SerializeField] private float chargeHoldTurnRateDegPerSec;
        [SerializeField] private float artRecoverSeconds;
        [SerializeField] private float reachMetres;
        [SerializeField] private DodgeAttackDirection dodgeAttackDirection;
        [SerializeField] private UtilityBehaviour utilityBehaviour;
        [SerializeField] private CapsuleChainLink[] chain = Array.Empty<CapsuleChainLink>();
        [SerializeField] private AttackDefinition light1;
        [SerializeField] private AttackDefinition light2;
        [SerializeField] private AttackDefinition light3;
        [SerializeField] private AttackDefinition heavy;
        [SerializeField] private AttackDefinition charged;
        [SerializeField] private AttackDefinition dodgeAttack;
        [SerializeField] private AttackDefinition guardCounter;
        [SerializeField] private AttackDefinition utility;
        [SerializeField] private AttackDefinition[] artParts = Array.Empty<AttackDefinition>();

        public WeaponId WeaponId => weaponId;
        public string Id => id;
        public string DisplayName => displayName;
        public string ClipToken => clipToken;
        public string ArtSubject => artSubject;
        public float MoveSpeedMultiplier => moveSpeedMultiplier;
        public float DodgeDistanceMultiplier => dodgeDistanceMultiplier;
        public float GuardStability => guardStability;
        public float BreakMultiplier => breakMultiplier;
        public float CounterWindowSeconds => counterWindowSeconds;
        public int CounterWindowTicks => Sim.TicksFromSeconds(counterWindowSeconds);
        public float ChargeHoldTurnRateDegPerSec => chargeHoldTurnRateDegPerSec;
        public int ArtRecoverTicks => Sim.TicksFromSeconds(artRecoverSeconds);
        public float ReachMetres => reachMetres;
        public DodgeAttackDirection DodgeAttackDirection => dodgeAttackDirection;
        public UtilityBehaviour UtilityBehaviour => utilityBehaviour;
        public int ChainLength => chain.Length;
        public CapsuleChainLink ChainLink(int index) => chain[index];
        public AttackDefinition Light1 => light1;
        public AttackDefinition Light2 => light2;
        public AttackDefinition Light3 => light3;
        public AttackDefinition Heavy => heavy;
        public AttackDefinition Charged => charged;
        public AttackDefinition DodgeAttack => dodgeAttack;
        public AttackDefinition GuardCounter => guardCounter;
        public AttackDefinition Utility => utility;
        public int ArtPartCount => artParts.Length;
        public AttackDefinition ArtPart(int index) => index >= 0 && index < artParts.Length ? artParts[index] : null;

        public AttackDefinition Light(int stage)
        {
            switch (stage)
            {
                case 1: return light1;
                case 2: return light2;
                case 3: return light3;
                default: return null;
            }
        }

        /// <summary>Appends every non-null attack (8 core + art parts) to <paramref name="into"/>; returns the count added.</summary>
        public int CollectAttacks(List<AttackDefinition> into)
        {
            int n = 0;
            n += Add(into, light1); n += Add(into, light2); n += Add(into, light3); n += Add(into, heavy); n += Add(into, charged);
            n += Add(into, dodgeAttack); n += Add(into, guardCounter); n += Add(into, utility);
            for (int i = 0; i < artParts.Length; i++) n += Add(into, artParts[i]);
            return n;
        }

        private static int Add(List<AttackDefinition> into, AttackDefinition d)
        {
            if (d == null) return 0;
            into.Add(d);
            return 1;
        }

        /// <summary>Largest capsule reach along the weapon axis (metres from the grip), from the chain.</summary>
        public float ChainReach()
        {
            float r = 0f;
            for (int i = 0; i < chain.Length; i++)
            {
                float za = chain[i].restA.magnitude + chain[i].radius;
                float zb = chain[i].restB.magnitude + chain[i].radius;
                if (za > r) r = za;
                if (zb > r) r = zb;
            }
            return r;
        }

        public float MinChainRadius()
        {
            float r = float.MaxValue;
            for (int i = 0; i < chain.Length; i++) if (chain[i].radius < r) r = chain[i].radius;
            return chain.Length == 0 ? 0f : r;
        }

        /// <summary>Copies the catalog row; attack references are bound by <see cref="BindAttacks"/> afterwards.</summary>
        public void Apply(CatalogWeapon w)
        {
            id = w.id ?? "";
            weaponId = CatalogParse.WeaponId(w.id);
            displayName = w.displayName ?? "";
            clipToken = w.clipToken ?? "";
            artSubject = w.artSubject ?? "";
            moveSpeedMultiplier = w.moveSpeed;
            dodgeDistanceMultiplier = w.dodgeDistance;
            guardStability = w.guardStability;
            breakMultiplier = w.breakMultiplier;
            counterWindowSeconds = w.counterWindow;
            chargeHoldTurnRateDegPerSec = w.chargeHoldTurnRate;
            artRecoverSeconds = w.artRecoverSeconds;
            reachMetres = w.reachMetres;
            dodgeAttackDirection = CatalogParse.Enum(w.dodgeAttackDirection, DodgeAttackDirection.Facing);
            utilityBehaviour = CatalogParse.Enum(w.utilityBehaviour, UtilityBehaviour.Strike);
            CatalogChainLink[] src = w.chain ?? Array.Empty<CatalogChainLink>();
            CapsuleChainLink[] links = new CapsuleChainLink[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                links[i] = new CapsuleChainLink
                {
                    fromSocket = src[i].from ?? "",
                    toSocket = src[i].to ?? "",
                    radius = src[i].radius,
                    band = CatalogParse.Enum(src[i].band, ContactBand.Blade),
                    restA = new Vector3(0f, 0f, src[i].a),
                    restB = new Vector3(0f, 0f, src[i].b),
                    shapeSet = src[i].shapeSet,
                };
            }
            chain = links;
        }

        public void BindAttacks(AttackDefinition l1, AttackDefinition l2, AttackDefinition l3, AttackDefinition h, AttackDefinition ch,
            AttackDefinition da, AttackDefinition gc, AttackDefinition ut, AttackDefinition[] arts)
        {
            light1 = l1; light2 = l2; light3 = l3; heavy = h; charged = ch; dodgeAttack = da; guardCounter = gc; utility = ut;
            artParts = arts ?? Array.Empty<AttackDefinition>();
        }
    }
}
