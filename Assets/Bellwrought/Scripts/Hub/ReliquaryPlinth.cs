// Bellwrought.Hub — one of §14.2 station 2's Three Reliquaries: it really equips its weapon. Interact calls
// PlayerController.EquipWeapon (which routes through PlayerCore → PlayerStateMachine → WeaponVisualBinder, the same path
// the Combat Lab uses), records the choice in SaveData.selectedWeapon, and the plate shows the kit's move-speed, reach
// and guard-stability multipliers as the "move preview" §14.2 asks for.
// The weapon is matched by WeaponId, never by array index: the order of PlayerController.Weapons belongs to B2.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Hub
{
    [DisallowMultipleComponent]
    public sealed class ReliquaryPlinth : HubStation
    {
        [SerializeField] private WeaponId weapon = WeaponId.None;
        [SerializeField, Tooltip("Lit while this reliquary's weapon is the equipped one.")]
        private GameObject equippedMarker;

        public override StationKind Kind => StationKind.Reliquaries;
        public WeaponId Weapon => weapon;

        public override string Title
        {
            get
            {
                WeaponDefinition def = FindDefinition();
                return def != null ? def.DisplayName : DefaultName(weapon);
            }
        }

        public override string StatusLine
        {
            get
            {
                WeaponDefinition def = FindDefinition();
                if (def == null) return "No weapon data bound (the WeaponData generator has not run).";
                string line = "speed x" + def.MoveSpeedMultiplier.ToString("0.00")
                    + "   reach " + def.ReachMetres.ToString("0.00") + " m"
                    + "   guard x" + def.GuardStability.ToString("0.00")
                    + "   break x" + def.BreakMultiplier.ToString("0.00");
                return IsEquipped ? "EQUIPPED.  " + line : line;
            }
        }

        public override string PromptLine => CanInteract ? (IsEquipped ? "" : "Take — " + Title) : "";

        public override bool CanInteract
        {
            get
            {
                return Context != null && Context.Player != null && WeaponIndex() >= 0;
            }
        }

        public bool IsEquipped
        {
            get
            {
                if (Context == null || Context.Player == null || Context.Player.Core == null) return false;
                WeaponDefinition current = Context.Player.Core.Weapon;
                return current != null && current.WeaponId == weapon;
            }
        }

        public void Configure(WeaponId id, GameObject marker)
        {
            weapon = id;
            equippedMarker = marker;
        }

        protected override void OnBound()
        {
            RefreshMarker();
        }

        public override void Interact()
        {
            int index = WeaponIndex();
            if (index < 0)
            {
                Debug.LogWarning(Tag + " reliquary " + weapon + " has no matching WeaponDefinition on the player");
                return;
            }
            if (!Context.Player.EquipWeapon(index))
            {
                Debug.LogWarning(Tag + " reliquary " + weapon + ": PlayerController.EquipWeapon(" + index + ") refused (player core not built?)");
                return;
            }
            if (Context.Save != null && Context.Save.Working != null) Context.Save.Working.selectedWeapon = weapon.ToString();
            Debug.Log(Tag + " equipped " + weapon + " from the reliquary");
            NotifyGroup();
        }

        /// <summary>All three plinths redraw: exactly one of them is EQUIPPED at a time.</summary>
        private void NotifyGroup()
        {
            ReliquaryPlinth[] group = transform.parent != null
                ? transform.parent.GetComponentsInChildren<ReliquaryPlinth>(true)
                : new[] { this };
            for (int i = 0; i < group.Length; i++) group[i].RefreshMarker();
        }

        public void RefreshMarker()
        {
            bool on = IsEquipped;
            if (equippedMarker != null && equippedMarker.activeSelf != on) equippedMarker.SetActive(on);
            Raise();
        }

        private int WeaponIndex()
        {
            if (Context == null || Context.Player == null) return -1;
            WeaponDefinition[] weapons = Context.Player.Weapons;
            if (weapons == null) return -1;
            for (int i = 0; i < weapons.Length; i++)
                if (weapons[i] != null && weapons[i].WeaponId == weapon) return i;
            return -1;
        }

        private WeaponDefinition FindDefinition()
        {
            int i = WeaponIndex();
            return i < 0 ? null : Context.Player.Weapons[i];
        }

        private static string DefaultName(WeaponId id)
        {
            switch (id)
            {
                case WeaponId.VigilBlade: return "Vigil Blade";
                case WeaponId.GraveMaul: return "Grave Maul";
                case WeaponId.ThornGlaive: return "Thorn Glaive";
                default: return "Empty Reliquary";
            }
        }
    }
}
