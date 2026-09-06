// Bellwrought.Player — which weapon the rendered rig is holding (critic cycle 1, ranked defect 1: "No weapon mesh on the
// player" — every attack in all three kits was empty-handed because the prefab generator never attached the weapon FBX and
// the equipped weapon was applied in a late scene wire-up).
//
// The generator (PlayerPrefabGenerator) parents one weapon FBX instance per kit under the rig's Weapon_R socket with an
// identity local transform (the socket contract in Art/Generated/Player/clips.json "attach": the weapon rig's wpn_root
// frame and Weapon_R both point along the blade, Blender -Y at rest). This component picks which of those children is
// visible. It runs in Awake, so the correct weapon is on screen before the first rendered frame rather than after a
// LateWire pass.
//
// B6's WeaponSocketLocator finds wpn_base / wpn_mid / wpn_tip / wpn_hook by name under Weapon_R and searches inactive
// transforms too, so the equipped weapon is also moved to sibling index 0: the locator keeps the FIRST transform it finds
// per socket name, which is then always the weapon the player is actually holding.
using System;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-810)]   // before PlayerController (-800): the rig is holding the right weapon before anything reads it
    public sealed class WeaponVisualBinder : MonoBehaviour
    {
        /// <summary>Rig socket the weapon rigs are parented to (SHARED_CONTRACTS §13 / clips.json "attach".socket).</summary>
        public const string SocketName = "Weapon_R";

        [SerializeField, Tooltip("The rig's Weapon_R transform; the weapon rigs are its children.")]
        private Transform socket;
        [SerializeField, Tooltip("One weapon rig instance per kit, parallel to weaponIds.")]
        private GameObject[] visuals = Array.Empty<GameObject>();
        [SerializeField, Tooltip("Which kit each entry of visuals belongs to.")]
        private WeaponId[] weaponIds = Array.Empty<WeaponId>();
        [SerializeField, Tooltip("Kit shown before anything equips one (matches PlayerController.startWeaponIndex).")]
        private WeaponId startWeapon = WeaponId.VigilBlade;

        private WeaponId _shown;
        private bool _applied;

        public Transform Socket => socket;
        public int VisualCount => visuals.Length;
        /// <summary>The kit currently on the socket; only meaningful once <see cref="HasShown"/> is true.</summary>
        public WeaponId Shown => _shown;
        public bool HasShown => _applied;
        /// <summary>Increments whenever the visible weapon changes (mirrors what B6's socket locator watches for).</summary>
        public int Revision { get; private set; }

        /// <summary>Generator-side wiring; call before the prefab is saved.</summary>
        public void Configure(Transform weaponSocket, GameObject[] weaponVisuals, WeaponId[] ids, WeaponId start)
        {
            socket = weaponSocket;
            visuals = weaponVisuals ?? Array.Empty<GameObject>();
            weaponIds = ids ?? Array.Empty<WeaponId>();
            startWeapon = start;
        }

        private void Awake()
        {
            Show(startWeapon);
        }

        /// <summary>Shows the rig for <paramref name="id"/> and hides the rest. Safe to call every equip; a no-op when unchanged.</summary>
        public bool Show(WeaponId id)
        {
            if (visuals.Length == 0) return false;
            if (_applied && _shown == id) return true;
            bool found = false;
            for (int i = 0; i < visuals.Length; i++)
            {
                GameObject go = visuals[i];
                if (go == null) continue;
                bool active = i < weaponIds.Length && weaponIds[i] == id;
                if (go.activeSelf != active) go.SetActive(active);
                if (!active) continue;
                found = true;
                // First child of Weapon_R: B6's locator resolves socket names in hierarchy order and keeps the first match.
                if (go.transform.parent != null && go.transform.GetSiblingIndex() != 0) go.transform.SetSiblingIndex(0);
            }
            if (!found) return false;
            _shown = id;
            _applied = true;
            Revision++;
            return true;
        }

        /// <summary>Convenience for PlayerController: null weapon leaves the current rig alone.</summary>
        public bool Show(WeaponDefinition weapon)
        {
            return weapon != null && Show(weapon.WeaponId);
        }
    }
}
