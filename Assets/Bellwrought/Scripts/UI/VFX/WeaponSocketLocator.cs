// Bellwrought.Presentation — where the *rendered* weapon is (fix wave 2, critic defect 3: "the contact gate is not a measurement").
// Two seams, in precedence order:
//   1. IRenderedWeaponSockets — a component on the player prefab (B2) that answers socket world positions directly.
//   2. Transform-name contract — the weapon FBX carries empties named wpn_base / wpn_mid / wpn_tip (/ wpn_hook for the glaive)
//      (Art/Generated/Weapons/*/sk_*.fbx.export.json "sockets"), attached by B2 under the player rig's Weapon_R socket with an
//      identity local transform (Art/Generated/Player/clips.json "attach"). The locator searches the player visual root for
//      transforms with exactly those names and re-resolves when the weapon child set changes (equip swaps the FBX).
// Consumers: the capture render-socket probe (Bellwrought.Capture) and the weapon trail. Read-only: nothing here moves a bone.
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>Explicit seam: the rendered rig answers where its weapon sockets are this frame (world space).</summary>
    public interface IRenderedWeaponSockets
    {
        /// <summary>True when a socket named <paramref name="socket"/> ("wpn_base", "wpn_mid", "wpn_tip", "wpn_hook") exists on the rendered weapon.</summary>
        bool TryGetSocketWorld(string socket, out Vector3 world);
        /// <summary>Monotonic counter that changes whenever the rendered weapon (and thus the socket set) changes.</summary>
        int WeaponRevision { get; }
    }

    /// <summary>Resolves the four weapon sockets on the rendered rig by seam or by name. Zero allocation after the first resolve.</summary>
    public sealed class WeaponSocketLocator
    {
        public const string Base = "wpn_base";
        public const string Mid = "wpn_mid";
        public const string Tip = "wpn_tip";
        public const string Hook = "wpn_hook";
        public const string WeaponRootName = "Weapon_R";
        public static readonly string[] SocketNames = { Base, Mid, Tip, Hook };

        private Transform _root;
        private Transform _weaponRoot;
        private IRenderedWeaponSockets _seam;
        private readonly Transform[] _sockets = new Transform[SocketNames.Length];
        private int _weaponChildCount = -1;
        private int _seamRevision = int.MinValue;
        private int _found;
        private int _resolves;

        /// <summary>Number of sockets resolved by the last resolve (0..4). The three-socket weapons report 3.</summary>
        public int SocketCount => _found;
        public bool HasSockets => _found >= 2;
        public int Resolves => _resolves;
        public bool UsesSeam => _seam != null;
        public Transform Root => _root;

        /// <summary>Binds the player's rendered root (the transform the interpolated visual lives under). Null unbinds.</summary>
        public void Bind(Transform playerVisualRoot)
        {
            _root = playerVisualRoot;
            _weaponRoot = null;
            _seam = null;
            _found = 0;
            _weaponChildCount = -1;
            _seamRevision = int.MinValue;
            for (int i = 0; i < _sockets.Length; i++) _sockets[i] = null;
            if (_root != null)
            {
                _seam = _root.GetComponentInChildren<IRenderedWeaponSockets>(true);
                if (_seam == null) _seam = _root.GetComponentInParent<IRenderedWeaponSockets>();
            }
            Resolve();
        }

        /// <summary>Re-resolves when the weapon child set changed (equip) or a cached socket died. Cheap: one child-count compare per call.</summary>
        public void Refresh()
        {
            if (_root == null) return;
            if (_seam != null)
            {
                if (_seam.WeaponRevision != _seamRevision) Resolve();
                return;
            }
            if (_weaponRoot == null) { Resolve(); return; }
            if (_weaponRoot.childCount != _weaponChildCount) { Resolve(); return; }
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] == null && i < 3) { Resolve(); return; } // base/mid/tip are mandatory; a dead reference means the FBX was swapped
            }
        }

        /// <summary>World position of a socket by index into <see cref="SocketNames"/>; false when absent.</summary>
        public bool TryGet(int index, out Vector3 world)
        {
            if (index < 0 || index >= SocketNames.Length) { world = Vector3.zero; return false; }
            if (_seam != null) return _seam.TryGetSocketWorld(SocketNames[index], out world);
            Transform t = _sockets[index];
            if (t == null) { world = Vector3.zero; return false; }
            world = t.position;
            return true;
        }

        public bool TryGet(string socket, out Vector3 world)
        {
            for (int i = 0; i < SocketNames.Length; i++)
            {
                if (string.Equals(SocketNames[i], socket, System.StringComparison.Ordinal)) return TryGet(i, out world);
            }
            world = Vector3.zero;
            return false;
        }

        public static int IndexOf(string socket)
        {
            for (int i = 0; i < SocketNames.Length; i++) if (string.Equals(SocketNames[i], socket, System.StringComparison.Ordinal)) return i;
            return -1;
        }

        private void Resolve()
        {
            _resolves++;
            _found = 0;
            if (_root == null) return;
            if (_seam != null)
            {
                _seamRevision = _seam.WeaponRevision;
                Vector3 p;
                for (int i = 0; i < SocketNames.Length; i++) if (_seam.TryGetSocketWorld(SocketNames[i], out p)) _found++;
                return;
            }
            for (int i = 0; i < _sockets.Length; i++) _sockets[i] = null;
            _weaponRoot = FindByName(_root, WeaponRootName);
            Transform searchRoot = _weaponRoot != null ? _weaponRoot : _root;
            _weaponChildCount = _weaponRoot != null ? _weaponRoot.childCount : -1;
            Transform[] all = searchRoot.GetComponentsInChildren<Transform>(true); // resolve-time only (equip / first bind), never per frame
            for (int i = 0; i < all.Length; i++)
            {
                int idx = IndexOf(all[i].name);
                if (idx < 0 || _sockets[idx] != null) continue;
                _sockets[idx] = all[i];
                _found++;
            }
        }

        private static Transform FindByName(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }
    }
}
