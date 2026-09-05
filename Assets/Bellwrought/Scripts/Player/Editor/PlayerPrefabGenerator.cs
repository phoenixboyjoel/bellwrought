// Bellwrought.Player.Editor — [ContentGenerator(200)]: builds Prefabs/Player/TheUnfinished.prefab from code (D-017).
// Placeholder capsule when Art/Generated/Player/sk_unfinished.fbx is absent; binds the FBX and an AnimatorController
// with one state per imported clip (named exactly like the clip) when present; cross-checks clips.json / a_*.meta.json
// tick lengths against the attack data and warns on mismatches.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Combat;
using Bellwrought.Combat.Editor;
using Bellwrought.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Bellwrought.Player.Editor
{
    public static class PlayerPrefabGenerator
    {
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Player";
        public const string PrefabPath = PrefabFolder + "/TheUnfinished.prefab";
        public const string ControllerPath = PrefabFolder + "/TheUnfinished.controller";
        public const string ModelPath = WeaponDataGenerator.PlayerArtRoot + "/unfinished/sk_unfinished.fbx";   // exporter writes Art/Generated/<Category>/<subject>/ (SHARED_CONTRACTS section 13)
        public const string ClipsJsonPath = WeaponDataGenerator.PlayerArtRoot + "/clips.json";

        [Serializable]
        private sealed class ClipsJson
        {
            public ClipEntry[] clips = Array.Empty<ClipEntry>();
        }

        [Serializable]
        private sealed class ClipEntry
        {
            // JsonUtility populates these; the initializers exist so -WarnAsError (CS0649) accepts the never-assigned fields.
            public string name = "";
            public string clip = "";
            public int ticks = 0;
            public int frameStart = 0;
            public int frameEnd = 0;
            public float fps = 0f;
        }

        [ContentGenerator(200, Name = "PlayerPrefab")]
        public static void Generate(ContentContext ctx)
        {
            CombatRulesDefinition rules = Load<CombatRulesDefinition>("rules/CombatRules");
            PlayerBaselineDefinition baseline = Load<PlayerBaselineDefinition>("rules/PlayerBaseline");
            AttackDefinition dodge = Load<AttackDefinition>("player/player.dodge");
            AttackDefinition phial = Load<AttackDefinition>("player/player.phial");
            WeaponDefinition[] weapons = { Load<WeaponDefinition>("vigil/vigil"), Load<WeaponDefinition>("maul/maul"), Load<WeaponDefinition>("glaive/glaive") };
            if (rules == null || baseline == null || dodge == null || phial == null || weapons[0] == null || weapons[1] == null || weapons[2] == null)
            {
                ctx.Error("PlayerPrefab: data assets missing under " + WeaponDataGenerator.DataRoot + " (WeaponData generator must run first)");
                return;
            }
            EnsureFolder(PrefabFolder);

            GameObject root = new GameObject("TheUnfinished");
            try
            {
                PlayerController controller = root.AddComponent<PlayerController>();
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                GameObject visual;
                Animator animator;
                if (model != null)
                {
                    visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                    visual.name = "Visual";
                    visual.transform.SetParent(root.transform, false);
                    animator = visual.GetComponent<Animator>();
                    if (animator == null) animator = visual.AddComponent<Animator>();
                    ctx.Add(ModelPath, "player model bound");
                }
                else
                {
                    visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    visual.name = "Visual (placeholder capsule)";
                    Collider collider = visual.GetComponent<Collider>();
                    if (collider != null) UnityEngine.Object.DestroyImmediate(collider); // no collider participates in the sim (D-006)
                    visual.transform.SetParent(root.transform, false);
                    float h = baseline.CapsuleHeight;
                    float r = baseline.CapsuleRadius;
                    visual.transform.localScale = new Vector3(r * 2f, h * 0.5f, r * 2f);
                    visual.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                    GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    nose.name = "Facing";
                    Collider noseCollider = nose.GetComponent<Collider>();
                    if (noseCollider != null) UnityEngine.Object.DestroyImmediate(noseCollider);
                    nose.transform.SetParent(root.transform, false);
                    nose.transform.localScale = new Vector3(0.12f, 0.12f, 0.35f);
                    nose.transform.localPosition = new Vector3(0f, baseline.ChestHeight, r + 0.1f);
                    animator = visual.AddComponent<Animator>();
                    ctx.Warn("PlayerPrefab: " + ModelPath + " absent; placeholder capsule used");
                }
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.Normal;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = BuildController(ctx);

                PlayerAnimatorDriver driver = root.AddComponent<PlayerAnimatorDriver>();
                driver.Animator = animator;
                controller.Configure(baseline, rules, dodge, phial, weapons, 0, null, 1, 0f);

                CrossCheckClips(ctx, baseline, weapons);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                ctx.Add(PrefabPath, "player prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static T Load<T>(string key) where T : ScriptableObject
        {
            return AssetDatabase.LoadAssetAtPath<T>(WeaponDataGenerator.DataRoot + "/" + key + ".asset");
        }

        /// <summary>One state per imported clip, named exactly like the clip, so PlayerAnimatorDriver plays by name hash.</summary>
        private static RuntimeAnimatorController BuildController(ContentContext ctx)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                ctx.Add(ControllerPath, "player animator controller");
            }
            if (controller.layers.Length == 0) controller.AddLayer("Base");
            // Parameters Presentation's PlayerAnimationDriver writes every frame (B6 AnimHashes); absent parameters would log warnings.
            EnsureParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "StrafeX", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "StrafeY", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "ChargeFraction", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "Locked", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            HashSet<string> existing = new HashSet<string>(StringComparer.Ordinal);
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++) existing.Add(states[i].state.name);
            int added = 0;
            Dictionary<string, AnimationClip> byName = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            if (AssetDatabase.IsValidFolder(WeaponDataGenerator.PlayerArtRoot))
            {
                string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { WeaponDataGenerator.PlayerArtRoot });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    UnityEngine.Object[] all = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
                    if (all == null || all.Length == 0) all = new[] { AssetDatabase.LoadMainAssetAtPath(path) };
                    for (int a = 0; a < all.Length; a++)
                    {
                        AnimationClip clip = all[a] as AnimationClip;
                        if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                        string name = WeaponDataGenerator.NormalizeClipName(clip.name);
                        byName[name] = clip;
                        if (existing.Contains(name)) continue;
                        AnimatorState state = sm.AddState(name);
                        state.motion = clip;
                        existing.Add(name);
                        added++;
                    }
                }
            }
            // Alias states named like the PlayerState enum for the weapon-independent clips, so Presentation's driver
            // (which plays states by enum name) finds them; weapon-specific states are played by clip name through
            // IPlayerAnimationDriver until Contracts carries a clip cue (see the B2 report, shared-contract request).
            string[][] aliases =
            {
                new[] { "Locomotion", PlayerClipTable.IdleLoop }, new[] { "ControlLocked", PlayerClipTable.IdleLoop },
                new[] { "Dodge", PlayerClipTable.Subject + "_dodge" }, new[] { "GuardBreak", PlayerClipTable.Subject + "_guard_break" },
                new[] { "Heal", PlayerClipTable.Subject + "_heal" }, new[] { "HurtLight", PlayerClipTable.Subject + "_hurt_light" },
                new[] { "HurtHeavy", PlayerClipTable.Subject + "_hurt_heavy" }, new[] { "Grabbed", PlayerClipTable.Subject + "_grabbed" },
                new[] { "Death", PlayerClipTable.Subject + "_death" }, new[] { "Victory", PlayerClipTable.Subject + "_victory" },
                new[] { "Interact", PlayerClipTable.Subject + "_interact" }, new[] { "ArtGlaiveRecover", PlayerClipTable.Subject + "_glaive_art_recover" },
            };
            for (int i = 0; i < aliases.Length; i++)
            {
                AnimationClip clip;
                if (existing.Contains(aliases[i][0]) || !byName.TryGetValue(aliases[i][1], out clip)) continue;
                AnimatorState alias = sm.AddState(aliases[i][0]);
                alias.motion = clip;
                existing.Add(aliases[i][0]);
                added++;
            }
            if (sm.defaultState == null && sm.states.Length > 0)
            {
                for (int i = 0; i < sm.states.Length; i++)
                {
                    if (sm.states[i].state.name == PlayerClipTable.IdleLoop) { sm.defaultState = sm.states[i].state; break; }
                }
                if (sm.defaultState == null) sm.defaultState = sm.states[0].state;
            }
            EditorUtility.SetDirty(controller);
            if (added > 0) Debug.Log("[Content] PlayerPrefab: " + added + " animator state(s) added from imported clips");
            return controller;
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            AnimatorControllerParameter[] ps = controller.parameters;
            for (int i = 0; i < ps.Length; i++) if (ps[i].name == name) return;
            controller.AddParameter(name, type);
        }

        /// <summary>Reads clips.json (or a_*.meta.json sidecars) and warns when a required clip is missing or its tick length disagrees with the attack data.</summary>
        private static void CrossCheckClips(ContentContext ctx, PlayerBaselineDefinition baseline, WeaponDefinition[] weapons)
        {
            Dictionary<string, int> delivered = ReadDeliveredClips(ctx);
            if (delivered == null) return; // no art yet: nothing to compare against
            int missing = 0, mismatched = 0, ok = 0;
            PlayerClipTable.ForEachRequiredClip(baseline, weapons, (clip, ticks) =>
            {
                int have;
                if (!delivered.TryGetValue(clip, out have))
                {
                    missing++;
                    ctx.Warn("PlayerPrefab: required clip '" + clip + "' not in clips.json / meta sidecars");
                    return;
                }
                if (ticks > 0 && have > 0 && have != ticks)
                {
                    mismatched++;
                    ctx.Warn("PlayerPrefab: clip '" + clip + "' is " + have + " ticks in art but the attack data expects " + ticks + " (recoveryEnd)");
                    return;
                }
                ok++;
            });
            Debug.Log("[Content] PlayerPrefab: clip cross-check " + ok + " ok, " + mismatched + " length mismatch(es), " + missing + " missing");
        }

        private static Dictionary<string, int> ReadDeliveredClips(ContentContext ctx)
        {
            string root = Path.Combine(ctx.ProjectRoot, WeaponDataGenerator.PlayerArtRoot.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(root)) return null;
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.Ordinal);
            string clipsJson = Path.Combine(root, "clips.json");
            if (File.Exists(clipsJson))
            {
                try
                {
                    ClipsJson parsed = JsonUtility.FromJson<ClipsJson>(File.ReadAllText(clipsJson));
                    if (parsed != null && parsed.clips != null)
                    {
                        for (int i = 0; i < parsed.clips.Length; i++)
                        {
                            ClipEntry e = parsed.clips[i];
                            string name = !string.IsNullOrEmpty(e.name) ? e.name : e.clip;
                            if (string.IsNullOrEmpty(name)) continue;
                            int ticks = e.ticks > 0 ? e.ticks : TicksFromFrames(e.frameStart, e.frameEnd, e.fps);
                            result[name] = ticks;
                        }
                    }
                }
                catch (Exception ex)
                {
                    ctx.Warn("PlayerPrefab: clips.json unreadable: " + ex.Message);
                }
            }
            string[] metas = Directory.GetFiles(root, "a_*.meta.json", SearchOption.AllDirectories);
            for (int i = 0; i < metas.Length; i++)
            {
                try
                {
                    ClipEntry e = JsonUtility.FromJson<ClipEntry>(File.ReadAllText(metas[i]));
                    if (e == null) continue;
                    string name = !string.IsNullOrEmpty(e.clip) ? e.clip : e.name;
                    if (string.IsNullOrEmpty(name)) name = Path.GetFileName(metas[i]).Substring(2).Replace(".meta.json", "");
                    if (!result.ContainsKey(name)) result[name] = e.ticks > 0 ? e.ticks : TicksFromFrames(e.frameStart, e.frameEnd, e.fps);
                }
                catch (Exception ex)
                {
                    ctx.Warn("PlayerPrefab: " + metas[i] + " unreadable: " + ex.Message);
                }
            }
            return result.Count == 0 ? null : result;
        }

        private static int TicksFromFrames(int frameStart, int frameEnd, float fps)
        {
            if (frameEnd <= frameStart) return 0;
            float rate = fps > 0f ? fps : Sim.TickHz;
            return Sim.TicksFromSeconds((frameEnd - frameStart) / rate);
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolder);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        [MenuItem("Bellwrought/Content/Regenerate Player Prefab")]
        private static void MenuRegenerate()
        {
            ContentContext ctx = new ContentContext(Path.GetDirectoryName(Application.dataPath), true);
            Generate(ctx);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Content] PlayerPrefab done: " + ctx.Generated + " asset(s), " + ctx.Errors + " error(s), " + ctx.Warnings + " warning(s)");
        }
    }
}
