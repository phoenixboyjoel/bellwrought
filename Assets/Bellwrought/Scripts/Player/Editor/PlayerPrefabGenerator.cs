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
        /// <summary>Weapon FBX root: Art/Generated/Weapons/&lt;artSubject&gt;/sk_&lt;artSubject&gt;.fbx.</summary>
        public const string WeaponArtRoot = "Assets/Bellwrought/Art/Generated/Weapons";
        /// <summary>Index into the weapons array the prefab boots with (vigil); mirrored by PlayerController.startWeaponIndex.</summary>
        public const int StartWeaponIndex = 0;

        public static string WeaponModelPath(string artSubject)
        {
            return WeaponArtRoot + "/" + artSubject + "/sk_" + artSubject + ".fbx";
        }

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
            /// <summary>
            /// Wave F (F-7): "none" (the clip authors no root travel) or "xz" (it authored planar travel and the
            /// exporter stripped it). No C# read this field at all, so nothing ever checked the one contract it
            /// states - that the RUNTIME supplies every metre of planar displacement and no clip fights it.
            /// </summary>
            public string rootMotionPolicy = "";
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
                bool blendTree;
                animator.runtimeAnimatorController = BuildController(ctx, weapons[StartWeaponIndex], baseline, out blendTree);

                PlayerAnimatorDriver driver = root.AddComponent<PlayerAnimatorDriver>();
                driver.Animator = animator;
                driver.UseLocomotionBlendTree = blendTree;
                controller.Configure(baseline, rules, dodge, phial, weapons, StartWeaponIndex, null, 1, 0f);
                AttachWeapons(ctx, root, visual, weapons, StartWeaponIndex);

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

        /// <summary>
        /// Parents one weapon rig per kit under the player rig's <c>Weapon_R</c> socket with an identity local transform
        /// (Art/Generated/Player/clips.json "attach": the weapon rig's wpn_root frame and Weapon_R both run along the
        /// blade), and wires the <see cref="WeaponVisualBinder"/> that shows the equipped one. Critic cycle 1 defect 1:
        /// before this, no weapon mesh existed on the player at all.
        /// </summary>
        private static void AttachWeapons(ContentContext ctx, GameObject root, GameObject visual, WeaponDefinition[] weapons, int startIndex)
        {
            Transform socket = FindChild(visual != null ? visual.transform : root.transform, WeaponVisualBinder.SocketName);
            if (socket == null)
            {
                ctx.Warn("PlayerPrefab: no '" + WeaponVisualBinder.SocketName + "' socket on the player rig; weapons cannot be attached " +
                         "(the FBX must export the Weapon_R bone — sk_unfinished.fbx.export.json 'sockets')");
                return;
            }
            GameObject[] visuals = new GameObject[weapons.Length];
            WeaponId[] ids = new WeaponId[weapons.Length];
            int attached = 0;
            for (int i = 0; i < weapons.Length; i++)
            {
                WeaponDefinition w = weapons[i];
                ids[i] = w != null ? w.WeaponId : WeaponId.VigilBlade;
                if (w == null || string.IsNullOrEmpty(w.ArtSubject)) continue;
                string path = WeaponModelPath(w.ArtSubject);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    ctx.Warn("PlayerPrefab: weapon art " + path + " absent; " + w.Id + " renders empty-handed");
                    continue;
                }
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                instance.name = "sk_" + w.ArtSubject;
                instance.transform.SetParent(socket, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;
                // The weapon rig is posed by the hand it hangs from, never by its own Animator. Disabled rather than
                // destroyed: DestroyImmediate on a component of a (nested) prefab instance is not allowed.
                Animator weaponAnimator = instance.GetComponent<Animator>();
                if (weaponAnimator != null) weaponAnimator.enabled = false;
                // Critic cycle 2, D1: the weapon vanished for the whole active window of every swing. These are skinned
                // meshes whose own Animator is disabled (the hand poses them), so nothing refreshes the bounds Unity culls
                // against and they go stale where the blade used to be - the faster and wider the swing, the further the
                // mesh travels outside its own stale box and the renderer is culled from every camera at once. Recompute
                // from the skinned vertices each frame; three small meshes, and correctness beats the saving.
                SkinnedMeshRenderer[] weaponSkins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int k = 0; k < weaponSkins.Length; k++) weaponSkins[k].updateWhenOffscreen = true;
                instance.SetActive(i == startIndex);
                visuals[i] = instance;
                attached++;
                ctx.Add(path, "weapon rig on " + WeaponVisualBinder.SocketName + " (" + w.Id + ")");
            }
            WeaponVisualBinder binder = root.AddComponent<WeaponVisualBinder>();
            binder.Configure(socket, visuals, ids, weapons.Length > startIndex && weapons[startIndex] != null ? weapons[startIndex].WeaponId : WeaponId.VigilBlade);
            if (attached != weapons.Length) ctx.Warn("PlayerPrefab: " + attached + " of " + weapons.Length + " weapon rigs attached");
            else Debug.Log("[Content] PlayerPrefab: " + attached + " weapon rig(s) attached under " + WeaponVisualBinder.SocketName);
        }

        private static Transform FindChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return null;
        }

        /// <summary>One state per imported clip, named exactly like the clip, so PlayerAnimatorDriver plays by name hash.</summary>
        private static RuntimeAnimatorController BuildController(ContentContext ctx, WeaponDefinition startWeapon, PlayerBaselineDefinition baseline, out bool blendTreeBuilt)
        {
            blendTreeBuilt = false;
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                ctx.Add(ControllerPath, "player animator controller");
            }
            if (controller.layers.Length == 0) controller.AddLayer("Base");
            // Parameters the driver writes (B6 AnimHashes). Wave J (J3) removed Presentation's PlayerAnimationDriver
            // copy of the locomotion writes — it was bound to nothing and held its own duplicate BaseMoveSpeed —
            // so the writer is Bellwrought.Player.PlayerAnimatorDriver. Absent parameters would log warnings.
            EnsureParameter(controller, PlayerLocomotion.ParamSpeed, AnimatorControllerParameterType.Float, 0f);
            EnsureParameter(controller, PlayerLocomotion.ParamStrafeX, AnimatorControllerParameterType.Float, 0f);
            EnsureParameter(controller, PlayerLocomotion.ParamStrafeY, AnimatorControllerParameterType.Float, 0f);
            EnsureParameter(controller, "ChargeFraction", AnimatorControllerParameterType.Float, 0f);
            EnsureParameter(controller, PlayerLocomotion.ParamLocked, AnimatorControllerParameterType.Bool, 0f);
            // D-024f: the locomotion state's speed multiplier, so the clips.json foot-speed rule never touches attacks
            // and never fights animator.speed (the combat clock). Defaults to 1 so an undriven controller is not frozen.
            EnsureParameter(controller, PlayerLocomotion.ParamLocomotionRate, AnimatorControllerParameterType.Float, 1f);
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
                new[] { "ControlLocked", PlayerClipTable.IdleLoop },
                new[] { "Dodge", PlayerLocomotion.DodgeForwardClip }, new[] { "GuardBreak", PlayerClipTable.Subject + "_guard_break" },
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
            // Critic cycle 1, ranked defect 5 (P0 cause found in fix wave 2): AnimatorStateMachine.AddState makes the FIRST
            // state added the default, and the clip scan adds states in asset order — unfinished_death sorted first, so the
            // player knelt and went prone over two seconds at rest with no input. The old guard only ran when defaultState
            // was null, which it never is after the first AddState. The default is now set explicitly, every time.
            // D-024f: the real 8-way locomotion blend tree, over B4's authored walk set plus the idle and the run.
            AnimatorState locomotion = BuildLocomotionState(ctx, controller, sm, byName, baseline, ref added, out blendTreeBuilt);

            AnimatorState idle = blendTreeBuilt ? locomotion : null;
            if (idle == null) idle = FindState(sm, PlayerClipTable.IdleLoopFor(startWeapon));
            if (idle == null) idle = FindState(sm, PlayerClipTable.IdleLoop);
            if (idle == null) idle = FindState(sm, PlayerLocomotion.LocomotionStateName);
            if (idle != null)
            {
                sm.defaultState = idle;
            }
            else if (sm.states.Length > 0)
            {
                sm.defaultState = sm.states[0].state;
                ctx.Error("PlayerPrefab: no idle state ('" + PlayerClipTable.IdleLoopFor(startWeapon) + "' / '" + PlayerClipTable.IdleLoop +
                          "') in the controller; the player would boot into '" + sm.defaultState.name + "'");
            }
            if (sm.defaultState != null && sm.defaultState != idle)
                ctx.Error("PlayerPrefab: animator default state is '" + sm.defaultState.name + "', not the weapon idle");
            EditorUtility.SetDirty(controller);
            if (added > 0) Debug.Log("[Content] PlayerPrefab: " + added + " animator state(s) added from imported clips");
            return controller;
        }

        /// <summary>
        /// The locomotion state and its blend tree (D-024f). A 2D Freeform Directional tree over StrafeX / StrafeY, with
        /// every sample placed at its own authored velocity divided by the baseline move speed — the idle at the origin,
        /// the eight walk loops on a ring whose radius per direction is that clip's authored foot speed
        /// (Docs/ASSET_MANIFEST.json: N/S 1.875, the diagonals 1.625, E/W 1.375 m/s), and the run loop straight ahead at
        /// 3.833 m/s. The state's speed is driven by LocomotionRate, which PlayerAnimatorDriver fills from the
        /// clips.json rule.
        /// **Cartesian, not Directional, and that is a measurement rather than a preference.** Unity's docs point at
        /// 2D Freeform Directional for a set holding two samples in the same direction (walk_n and run_loop), so this was
        /// built that way first and then read back out of a live Animator by PlayerBlendWeightTests. Directional smeared
        /// a full-speed right strafe across four clips - walk_ne 0.302, walk_e 0.263, walk_se 0.302, run_loop 0.133 -
        /// because it weighs angle against magnitude and the run sample sits at 0.824 while the whole walk ring sits
        /// between 0.296 and 0.403, so at a parameter magnitude of 1.0 the run clip is the nearest thing in magnitude
        /// even 90 degrees away. That is a forward-leaning shuffle, not a side-step. Freeform Cartesian resolves the same
        /// point to walk_e alone, because in this velocity space the E sample genuinely lies between the input and every
        /// other sample. Forward, backward and idle are clean under both.
        /// The tree deliberately does NOT branch on Locked, although the driver writes it. Two reasons: under D-024c an
        /// unlocked player faces the way they are moving, so (StrafeX, StrafeY) collapses onto the forward axis by itself
        /// and a second tree would be the same tree; and B4 shipped no locked combat-stance variants to switch to - there
        /// is one idle per kit and one walk set. Locked stays declared and written, so a stance layer can use it later.
        /// Falls back to the flat idle alias (and returns false) if any of the ten clips is missing, so a partial art
        /// delivery degrades to the old behaviour instead of producing an empty tree.
        /// </summary>
        private static AnimatorState BuildLocomotionState(ContentContext ctx, AnimatorController controller, AnimatorStateMachine sm,
            Dictionary<string, AnimationClip> byName, PlayerBaselineDefinition baseline, ref int added, out bool built)
        {
            built = false;
            AnimatorState state = FindState(sm, PlayerLocomotion.LocomotionStateName);
            AnimationClip idleClip, runClip;
            byName.TryGetValue(PlayerLocomotion.IdleClip, out idleClip);
            byName.TryGetValue(PlayerLocomotion.RunClip, out runClip);
            AnimationClip[] walk = new AnimationClip[PlayerLocomotion.DirectionCount];
            int missing = 0;
            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++)
            {
                if (!byName.TryGetValue(PlayerLocomotion.WalkClips[i], out walk[i]) || walk[i] == null) missing++;
            }
            if (idleClip == null || runClip == null || missing > 0)
            {
                ctx.Warn("PlayerPrefab: locomotion blend tree not built (" + missing + " of 8 walk clips, idle " +
                         (idleClip != null ? "ok" : "missing") + ", run " + (runClip != null ? "ok" : "missing") +
                         "); falling back to the flat idle/run states");
                if (state == null && idleClip != null)
                {
                    state = sm.AddState(PlayerLocomotion.LocomotionStateName);
                    state.motion = idleClip;
                    added++;
                }
                return state;
            }

            float baseSpeed = baseline != null && baseline.BaseMoveSpeed > 0f ? baseline.BaseMoveSpeed : 1f;
            if (state == null)
            {
                state = sm.AddState(PlayerLocomotion.LocomotionStateName);
                added++;
            }
            else
            {
                // Regenerating over an existing controller: drop the previous tree sub-asset instead of orphaning it.
                BlendTree old = state.motion as BlendTree;
                if (old != null)
                {
                    state.motion = null;
                    AssetDatabase.RemoveObjectFromAsset(old);
                    UnityEngine.Object.DestroyImmediate(old, true);
                }
            }

            BlendTree tree = new BlendTree();
            tree.name = PlayerLocomotion.LocomotionStateName;
            tree.hideFlags = HideFlags.HideInHierarchy;   // a sub-asset of the controller, as CreateBlendTreeInController does
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.blendType = BlendTreeType.FreeformCartesian2D;
            tree.blendParameter = PlayerLocomotion.ParamStrafeX;
            tree.blendParameterY = PlayerLocomotion.ParamStrafeY;
            tree.useAutomaticThresholds = false;
            tree.AddChild(idleClip, Vector2.zero);
            for (int i = 0; i < PlayerLocomotion.DirectionCount; i++) tree.AddChild(walk[i], PlayerLocomotion.WalkSample(i, baseSpeed));
            tree.AddChild(runClip, PlayerLocomotion.RunSample(baseSpeed));
            NormaliseCycleLengths(ctx, tree);

            state.motion = tree;
            state.speedParameterActive = true;
            state.speedParameter = PlayerLocomotion.ParamLocomotionRate;
            EditorUtility.SetDirty(state);
            built = true;
            Debug.Log("[Content] PlayerPrefab: locomotion blend tree built (idle + 8 walk + run) against baseMoveSpeed " +
                      baseSpeed.ToString("0.###") + " m/s");
            return state;
        }

        /// <summary>
        /// Wave J (J3's finding 2, landed by J1). Mecanim time-synchronises a blend tree's children by NORMALIZED time,
        /// so a tree holding a 120-tick idle, eight 48-tick walks and a 36-tick run has no single cadence: the blended
        /// cycle is pulled between the children's lengths. <c>PlayerLocomotion.ReferenceFootSpeed</c> assumes the
        /// opposite — that an idle-to-walk blend scales only the STRIDE and leaves the cadence alone — and returns rate
        /// 1 for the whole inside of the walk ring on that basis. The two together are a foot slide of 1.75x at half
        /// stick, rising toward 2.5x near idle, reachable on every acceleration ramp, every partial stick, the phial's
        /// 0.35 move scale and the pivot's 0.15. It is a separate defect from the missing loop flags (PlayerArtImport)
        /// and fixing either alone leaves the other.
        ///
        /// Every child is put on the WALK cycle. That is forced, not chosen: the ring's sample radii are `authored
        /// speed / base speed`, so a walk clip at its own sample must keep its authored 48-tick cycle or all nine radii
        /// move. The run's sample follows through <c>PlayerLocomotion.RunEffectiveSpeed</c>; its on-screen cadence is
        /// unchanged, because the playback rate divides by that same figure.
        ///
        /// KNOWN COST, reported every run rather than buried: the idle is 120 ticks and is scaled 2.5x by this. At a
        /// standstill the idle is the only weighted child, so the breathing loop runs two and a half times fast. The
        /// remedy is art, not code — an idle authored at 48 ticks, or a short stand loop for the tree's origin — and it
        /// is in the J1 lane report as a request.
        /// </summary>
        private static void NormaliseCycleLengths(ContentContext ctx, BlendTree tree)
        {
            ChildMotion[] children = tree.children;
            float worst = 1f;
            string worstName = "";
            for (int i = 0; i < children.Length; i++)
            {
                AnimationClip clip = children[i].motion as AnimationClip;
                if (clip == null || clip.length <= 0f) continue;
                int ticks = Mathf.RoundToInt(clip.length * 60f);
                float scale = PlayerLocomotion.CycleTimeScale(ticks);
                if (scale <= 0f) scale = 1f;
                children[i].timeScale = scale;
                float away = scale >= 1f ? scale : 1f / scale;
                if (away > worst) { worst = away; worstName = PlayerLocomotion.ClipNameOf(clip.name); }
            }
            tree.children = children;
            Debug.Log("[Content] PlayerPrefab: blend-tree children normalised to the " + PlayerLocomotion.WalkCycleTicks
                + "-tick walk cycle (largest rescale " + worst.ToString("0.00") + "x on '" + worstName + "')");
            if (worst > 1.5f)
                ctx.Warn("PlayerPrefab: '" + worstName + "' is time-scaled " + worst.ToString("0.00")
                    + "x to share the locomotion cycle. The gait is correct and that clip's own cadence is not; "
                    + "re-author it at " + PlayerLocomotion.WalkCycleTicks + " ticks, or give the tree's origin a short stand loop.");
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            if (sm == null || string.IsNullOrEmpty(name)) return null;
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++) if (states[i].state != null && states[i].state.name == name) return states[i].state;
            return null;
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type, float defaultFloat)
        {
            AnimatorControllerParameter[] ps = controller.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name != name) continue;
                // A parameter left over from an earlier generate keeps its old default; LocomotionRate must be 1 or the
                // locomotion state would play at speed 0 until the driver's first frame.
                if (ps[i].type == type && ps[i].defaultFloat != defaultFloat)
                {
                    ps[i].defaultFloat = defaultFloat;
                    controller.parameters = ps;
                }
                return;
            }
            AnimatorControllerParameter added = new AnimatorControllerParameter();
            added.name = name;
            added.type = type;
            added.defaultFloat = defaultFloat;
            controller.AddParameter(added);
        }

        /// <summary>
        /// Every planar metre the player covers comes from PlayerMotor, never from a clip: PlayerStateMachine drives
        /// the roll and every attack lunge through BeginAuthored, and the exporter strips the planar root curve at
        /// export. <c>rootMotionPolicy</c> in clips.json is the art side's statement of that contract, and until Wave F
        /// (F-7) no C# read it, so nothing checked it. Anything other than "none" or "xz" means a delivered clip
        /// carries planar root motion and would double the authored displacement.
        /// </summary>
        private static readonly string[] AllowedRootMotionPolicies = { "none", "xz" };

        /// <summary>Reads clips.json (or a_*.meta.json sidecars) and warns when a required clip is missing, its tick length disagrees with the attack data, or it claims root motion the runtime also supplies.</summary>
        private static void CrossCheckClips(ContentContext ctx, PlayerBaselineDefinition baseline, WeaponDefinition[] weapons)
        {
            Dictionary<string, string> policies;
            Dictionary<string, int> delivered = ReadDeliveredClips(ctx, out policies);
            if (delivered == null) return; // no art yet: nothing to compare against
            int missing = 0, mismatched = 0, ok = 0, rootMotion = 0;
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
                if (!PolicyAllowed(policies, clip)) { rootMotion++; ctx.Warn("PlayerPrefab: clip '" + clip + "' declares rootMotionPolicy '" + policies[clip] + "'; the runtime owns planar displacement, so only 'none' or 'xz' are legal"); return; }
                ok++;
            });

            // The two 18-tick turn-in-place clips are played by PlayerAnimatorDriver from Wave F (F-4) and are NOT in
            // PlayerClipTable.ForEachRequiredClip - that list lives in PlayerAnimation.cs, which lane F4 does not own,
            // so it is checked here and requested there. Before Wave F nothing played them and nothing missed them.
            string[] turns = { PlayerLocomotion.TurnLeftClip, PlayerLocomotion.TurnRightClip };
            for (int i = 0; i < turns.Length; i++)
            {
                int have;
                if (!delivered.TryGetValue(turns[i], out have))
                {
                    missing++;
                    ctx.Warn("PlayerPrefab: turn-in-place clip '" + turns[i] + "' not in clips.json / meta sidecars (the pivot falls back to the locomotion pose)");
                    continue;
                }
                if (have > 0 && have != PlayerLocomotion.TurnCycleTicks)
                {
                    mismatched++;
                    ctx.Warn("PlayerPrefab: turn clip '" + turns[i] + "' is " + have + " ticks in art, PlayerLocomotion.TurnCycleTicks says " + PlayerLocomotion.TurnCycleTicks);
                    continue;
                }
                if (!PolicyAllowed(policies, turns[i])) { rootMotion++; ctx.Warn("PlayerPrefab: turn clip '" + turns[i] + "' declares rootMotionPolicy '" + policies[turns[i]] + "'; a turn in place must not travel"); continue; }
                ok++;
            }
            Debug.Log("[Content] PlayerPrefab: clip cross-check " + ok + " ok, " + mismatched + " length mismatch(es), " + missing + " missing, " + rootMotion + " illegal rootMotionPolicy");
        }

        private static bool PolicyAllowed(Dictionary<string, string> policies, string clip)
        {
            string policy;
            if (policies == null || !policies.TryGetValue(clip, out policy) || string.IsNullOrEmpty(policy)) return true;
            for (int i = 0; i < AllowedRootMotionPolicies.Length; i++)
                if (string.Equals(policy, AllowedRootMotionPolicies[i], StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static Dictionary<string, int> ReadDeliveredClips(ContentContext ctx, out Dictionary<string, string> policies)
        {
            policies = new Dictionary<string, string>(StringComparer.Ordinal);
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
                            policies[name] = e.rootMotionPolicy ?? "";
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
                    if (!result.ContainsKey(name))
                    {
                        result[name] = e.ticks > 0 ? e.ticks : TicksFromFrames(e.frameStart, e.frameEnd, e.fps);
                        policies[name] = e.rootMotionPolicy ?? "";
                    }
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
