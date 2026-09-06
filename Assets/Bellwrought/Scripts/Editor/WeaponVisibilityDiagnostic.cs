// Bellwrought.Editor — why is the weapon not drawn during an attack's active window? (critic cycle 2, defect D1)
// Samples an attack clip on the generated player prefab and reports, per frame, everything that can stop a
// SkinnedMeshRenderer reaching the screen: the socket's world scale, the instance's active state, the renderer's
// enabled flag, and the world-space bounds Unity culls against. Run headless:
//   Unity -batchmode -executeMethod Bellwrought.Editor.WeaponVisibilityDiagnostic.Run -bwClip unfinished_vigil_heavy
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Editor
{
    public static class WeaponVisibilityDiagnostic
    {
        private const string PlayerPrefab = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab";
        private const string SocketName = "Weapon_R";

        public static void Run()
        {
            string clipName = ArgOr("-bwClip", "unfinished_vigil_heavy");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            if (prefab == null) { Debug.LogError("[WeaponVis] player prefab missing: " + PlayerPrefab); EditorApplication.Exit(2); return; }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            // The weapon rigs carry their own (disabled, controller-less) Animators, so take the one that actually
            // drives the player rather than whichever comes first in the hierarchy.
            Animator animator = null;
            Animator[] animators = go.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i].runtimeAnimatorController != null) { animator = animators[i]; break; }
            }
            Transform socket = FindByName(go.transform, SocketName);
            if (animator == null || socket == null)
            {
                Debug.LogError("[WeaponVis] animator=" + (animator != null) + " socket=" + (socket != null));
                Object.DestroyImmediate(go); EditorApplication.Exit(2); return;
            }

            AnimationClip clip = FindClip(animator, clipName);
            if (clip == null)
            {
                StringBuilder avail = new StringBuilder("[WeaponVis] clip not found: " + clipName + "; available:");
                Object[] all = AssetDatabase.LoadAllAssetsAtPath(PlayerFbx);
                for (int i = 0; i < all.Length; i++) { AnimationClip c = all[i] as AnimationClip; if (c != null) avail.Append(' ').Append(c.name); }
                Debug.LogError(avail.ToString());
                Object.DestroyImmediate(go); EditorApplication.Exit(2); return;
            }

            SkinnedMeshRenderer[] skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[WeaponVis] clip " + clip.name + " length " + clip.length.ToString("0.000", CultureInfo.InvariantCulture) + " s, " + skinned.Length + " skinned renderer(s)");
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer r = skinned[i];
                sb.AppendLine("[WeaponVis]   renderer '" + r.name + "' parentActive=" + r.gameObject.activeInHierarchy
                    + " enabled=" + r.enabled + " updateWhenOffscreen=" + r.updateWhenOffscreen
                    + " rootBone=" + (r.rootBone != null ? r.rootBone.name : "<null>")
                    + " localBounds=" + r.localBounds.center.ToString("F3") + " size " + r.localBounds.size.ToString("F3"));
            }

            int frames = Mathf.Max(2, Mathf.RoundToInt(clip.length * 60f));
            for (int f = 0; f <= frames; f++)
            {
                float t = clip.length * (f / (float)frames);
                clip.SampleAnimation(go, t);
                Vector3 s = socket.lossyScale;
                sb.Append("[WeaponVis] f").Append(f.ToString("000")).Append(" t=").Append(t.ToString("0.000", CultureInfo.InvariantCulture))
                  .Append(" socketScale=").Append(s.ToString("F4"))
                  .Append(" socketPos=").Append(socket.position.ToString("F3"));
                for (int i = 0; i < skinned.Length; i++)
                {
                    SkinnedMeshRenderer r = skinned[i];
                    if (!r.gameObject.activeInHierarchy) continue;
                    Bounds b = r.bounds;   // world-space bounds Unity culls against
                    sb.Append(" | ").Append(r.name).Append(" enabled=").Append(r.enabled)
                      .Append(" boundsCenter=").Append(b.center.ToString("F3"))
                      .Append(" boundsSize=").Append(b.size.ToString("F3"));
                }
                sb.AppendLine();
            }

            Debug.Log(sb.ToString());
            Object.DestroyImmediate(go);
            EditorApplication.Exit(0);
        }

        private const string PlayerFbx = "Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx";

        private static AnimationClip FindClip(Animator animator, string name)
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
                for (int i = 0; i < clips.Length; i++) if (clips[i] != null && clips[i].name == name) return clips[i];
            }
            // The controller stores state motions; take the clip straight off the imported FBX instead.
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(PlayerFbx);
            for (int i = 0; i < assets.Length; i++)
            {
                AnimationClip clip = assets[i] as AnimationClip;
                if (clip == null) continue;
                // Imported takes are named "<take>|<clip>"; match either form.
                string n = clip.name;
                int bar = n.LastIndexOf('|');
                if (n == name || (bar >= 0 && n.Substring(bar + 1) == name)) return clip;
            }
            return null;
        }

        private static Transform FindByName(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }

        private static string ArgOr(string flag, string fallback)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == flag) return args[i + 1];
            return fallback;
        }
    }
}
