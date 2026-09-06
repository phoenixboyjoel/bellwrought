// Critic cycle 1, ranked defects 1 and 5 (both P0): the generated player prefab held no weapon, and the generated
// Animator controller booted into unfinished_death (AnimatorStateMachine.AddState makes the first state added the
// default and the clip scan added the death clip first), which is what the critics filmed as "60° idle sway" and
// "stand → lunge → crouch with no input". These tests read the *generated assets*, so a regenerate that reintroduces
// either fault fails here instead of in a capture.
using Bellwrought.Combat;
using Bellwrought.Player;
using Bellwrought.Player.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Combat
{
    [TestFixture]
    [Category("F1")]
    [Category("Content")]
    public sealed class PlayerPrefabTests
    {
        private static GameObject LoadPrefabOrIgnore()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabGenerator.PrefabPath);
            if (prefab == null) Assert.Ignore(PlayerPrefabGenerator.PrefabPath + " has not been generated yet (run regenerate_unity_content.ps1)");
            return prefab;
        }

        [Test]
        public void EM_PlayerPrefab_AnimatorDefaultStateIsIdle()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerPrefabGenerator.ControllerPath);
            if (controller == null) Assert.Ignore(PlayerPrefabGenerator.ControllerPath + " has not been generated yet (run regenerate_unity_content.ps1)");
            Assert.Greater(controller.layers.Length, 0, "the controller needs a base layer");
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            Assert.Greater(sm.states.Length, 0, "the controller needs states");
            Assert.IsNotNull(sm.defaultState, "the base layer must name a default state");

            string name = sm.defaultState.name;
            Assert.AreNotEqual(PlayerClipTable.Subject + "_death", name,
                "the player must not boot into the death clip (critic cycle 1: upright → kneel → prone over 2 s at rest)");
            Assert.IsTrue(name.EndsWith("_idle_loop", System.StringComparison.Ordinal) || name == "Locomotion",
                "the default state must be an idle loop, found '" + name + "'");
            Assert.IsNotNull(sm.defaultState.motion, "the default idle state must carry a clip");

            // and the idle the runtime asks for on boot must exist as a state, per kit
            string[] tokens = { "vigil", "maul", "glaive" };
            for (int i = 0; i < tokens.Length; i++)
            {
                string clip = PlayerClipTable.Subject + "_" + tokens[i] + "_idle_loop";
                bool found = false;
                for (int s = 0; s < sm.states.Length; s++) if (sm.states[s].state.name == clip) { found = true; break; }
                if (!found) found = HasState(sm, PlayerClipTable.IdleLoop);
                Assert.IsTrue(found, "no idle state for the " + tokens[i] + " kit ('" + clip + "' or '" + PlayerClipTable.IdleLoop + "')");
            }
        }

        [Test]
        public void EM_PlayerPrefab_WeaponRigOnSocketPerWeapon()
        {
            GameObject prefab = LoadPrefabOrIgnore();
            PlayerController player = prefab.GetComponent<PlayerController>();
            Assert.IsNotNull(player, "the prefab must carry PlayerController");
            Assert.AreEqual(3, player.Weapons.Length, "three kits");

            Transform socket = FindChild(prefab.transform, WeaponVisualBinder.SocketName);
            Assert.IsNotNull(socket, "the rig must expose a '" + WeaponVisualBinder.SocketName + "' socket (sk_unfinished.fbx.export.json 'sockets')");
            Assert.AreEqual(player.Weapons.Length, socket.childCount,
                "one weapon rig per kit under " + WeaponVisualBinder.SocketName + " (critic cycle 1 defect 1: the player fought empty-handed)");

            WeaponVisualBinder binder = prefab.GetComponentInChildren<WeaponVisualBinder>(true);
            Assert.IsNotNull(binder, "the prefab must carry WeaponVisualBinder so the equipped kit is on screen before the first frame");
            Assert.AreEqual(player.Weapons.Length, binder.VisualCount);

            int active = 0;
            for (int i = 0; i < socket.childCount; i++)
            {
                Transform child = socket.GetChild(i);
                if (child.gameObject.activeSelf) active++;
                // identity attach: the weapon rig's wpn_root frame IS Weapon_R (clips.json "attach".rule)
                Assert.AreEqual(Vector3.zero, child.localPosition, "weapon '" + child.name + "' must attach at the socket origin");
                Assert.AreEqual(Quaternion.identity.eulerAngles, child.localRotation.eulerAngles, "weapon '" + child.name + "' must attach with identity rotation");
                Assert.AreEqual(Vector3.one, child.localScale, "weapon '" + child.name + "' must attach unscaled");
                Renderer[] renderers = child.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, "weapon '" + child.name + "' carries no renderer: the FBX mesh is missing");
            }
            Assert.AreEqual(1, active, "exactly one kit is visible at a time");
        }

        [Test]
        public void EM_PlayerPrefab_WeaponSocketsMatchPresentationContract()
        {
            // B6's WeaponSocketLocator resolves wpn_base / wpn_mid / wpn_tip (/ wpn_hook) by name under Weapon_R.
            GameObject prefab = LoadPrefabOrIgnore();
            Transform socket = FindChild(prefab.transform, WeaponVisualBinder.SocketName);
            Assert.IsNotNull(socket, "no " + WeaponVisualBinder.SocketName + " socket");
            string[] required = { "wpn_base", "wpn_mid", "wpn_tip" };
            for (int i = 0; i < socket.childCount; i++)
            {
                Transform weapon = socket.GetChild(i);
                for (int s = 0; s < required.Length; s++)
                {
                    Assert.IsNotNull(FindChild(weapon, required[s]),
                        "weapon rig '" + weapon.name + "' is missing socket '" + required[s] + "' (Bellwrought.Presentation.WeaponSocketLocator)");
                }
            }
            // The visible kit must be the first child so the locator (which searches inactive transforms too and keeps the
            // first match per socket name) reports the weapon the player is actually holding.
            Assert.IsTrue(socket.childCount == 0 || socket.GetChild(0).gameObject.activeSelf,
                "the equipped kit must be sibling index 0 under " + WeaponVisualBinder.SocketName);
        }

        private static bool HasState(AnimatorStateMachine sm, string name)
        {
            for (int i = 0; i < sm.states.Length; i++) if (sm.states[i].state.name == name) return true;
            return false;
        }

        private static Transform FindChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }
    }
}
