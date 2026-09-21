// Bellwrought.Bosses.Morrowfang.Editor — the Morrowfang prefab as code (D-017), order 210.
//
// WAVE F (F-1). This generator used to build 47 primitives with 0 Animators and 0 SkinnedMeshRenderers, and the rigged
// sk_morrowfang.fbx sat in the project referenced by nothing. It now binds the real body: the FBX, its 45 clips, an
// AnimatorController whose default state is the authored idle, a locomotion blend over the gaits' own authored speeds,
// a masked reaction layer, and a TargetAnimationDriver wired to all of it.
//
// D-022 governs the material seam and is obeyed literally: the binding goes through MorrowfangArtImport.SlotMap, the
// published slot mapping, applied as importer remaps; this generator then VERIFIES that every renderer ended up on one
// of the mapped project materials and refuses to save if any did not. Nothing is matched by name coincidence.
//
// The primitive body is kept as the FALLBACK ONLY (PlayerPrefabGenerator precedent): if the FBX is ever absent the
// fight is still walkable and capturable, built to §16.2's silhouette and §11.6's colour language. Primitives carry no
// colliders: hit truth is the capsule track on the BossDefinition (D-006), and PhysX never participates in detection.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Presentation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangPrefabGenerator
    {
        public const string ControllerPath = MorrowfangIds.PrefabFolder + "/Morrowfang.controller";
        public const string ReactionMaskPath = MorrowfangIds.PrefabFolder + "/Morrowfang_Reaction.mask";
        public const string BaseLayerName = "Base";
        public const string ReactionLayerName = "Reaction";
        public const string LocomotionState = "Locomotion";
        public const string SpeedParameter = "Speed";
        public const int ReactionLayerIndex = 1;

        public const string ReactionFrontState = "Reaction_Front";
        public const string ReactionLeftState = "Reaction_Left";
        public const string ReactionRightState = "Reaction_Right";
        public const string ReactionIdleState = "Reaction_Idle";

        // Material paths stay published here too: the arena generator and the EditMode tests have always read them from
        // this type, and moving them would be a rename for its own sake.
        public const string HideMaterialPath = MorrowfangArtImport.HideMaterialPath;
        public const string IronMaterialPath = MorrowfangArtImport.IronMaterialPath;
        public const string BrassMaterialPath = MorrowfangArtImport.BrassMaterialPath;
        public const string AmberMaterialPath = MorrowfangArtImport.AmberMaterialPath;
        public const string ChainMaterialPath = MorrowfangArtImport.ChainMaterialPath;
        public const string BoneMaterialPath = MorrowfangArtImport.BoneMaterialPath;
        public static Color AmberEmission => MorrowfangArtImport.AmberEmission;

        /// <summary>
        /// Bones the masked acknowledgement layer is allowed to move: the head chain, the bell collar and its clapper,
        /// and the six chain links. Anything parented under one of these (the Hit_* and VFX_* sockets) follows it. The
        /// spine, the legs and the tail are deliberately NOT here — the body must keep doing what it was doing.
        /// </summary>
        private static readonly HashSet<string> ReactionBones = new HashSet<string>(StringComparer.Ordinal)
        {
            "Neck_01", "Neck_02", "Head", "Jaw", "Ear_L", "Ear_R", "Collar", "Clapper",
            "Chain_01", "Chain_02", "Chain_03", "Chain_04", "Chain_05", "Chain_06",
        };

        /// <summary>The body clip each BossState plays. Stagger is keyed on its StaggerKind as well, so one state reads two authored reactions.</summary>
        private struct StateMap
        {
            public BossState State;
            public StaggerKind Stagger;
            public string Clip;
            public bool HoldsPrevious;
            public StateMap(BossState s, string clip) { State = s; Stagger = StaggerKind.Break; Clip = clip; HoldsPrevious = false; }
            public StateMap(BossState s, StaggerKind k, string clip) { State = s; Stagger = k; Clip = clip; HoldsPrevious = false; }
            public StateMap(BossState s, string clip, bool holds) { State = s; Stagger = StaggerKind.Break; Clip = clip; HoldsPrevious = holds; }
        }

        private static StateMap[] BodyStates()
        {
            return new[]
            {
                new StateMap(BossState.Dormant, "morrowfang_dormant_loop"),
                new StateMap(BossState.Intro, "morrowfang_intro"),
                new StateMap(BossState.Acquire, LocomotionState),
                new StateMap(BossState.Reposition, LocomotionState),
                // The recovery is authored INSIDE the branch-ending step's clip (C3 §3 "honest recoveries"), so entering
                // Recover must not cut it off. This is the one row that deliberately plays nothing.
                new StateMap(BossState.Recover, "", true),
                new StateMap(BossState.PhaseTransition, "morrowfang_phase_transition"),
                new StateMap(BossState.Stagger, StaggerKind.Break, "morrowfang_break_enter"),
                new StateMap(BossState.Stagger, StaggerKind.Impact, "morrowfang_hurt_heavy"),
                new StateMap(BossState.Stagger, StaggerKind.GuardBroken, "morrowfang_break_enter"),
                new StateMap(BossState.Stagger, StaggerKind.ArmorBreak, "morrowfang_break_enter"),
                new StateMap(BossState.RiposteWindow, "morrowfang_break_loop"),
                new StateMap(BossState.Death, "morrowfang_death"),
                new StateMap(BossState.EncounterComplete, "morrowfang_victory_loop"),
            };
        }

        public const string BreakRecoverClip = "morrowfang_break_recover";
        public const string ReactionFrontClip = "morrowfang_hurt_front";
        public const string ReactionLeftClip = "morrowfang_hurt_left";
        public const string ReactionRightClip = "morrowfang_hurt_right";

        // ---------------------------------------------------------------- the generator

        [ContentGenerator(210, Name = "MorrowfangPrefab")]
        public static void Generate(ContentContext ctx)
        {
            BossDefinition def = AssetDatabase.LoadAssetAtPath<BossDefinition>(MorrowfangIds.BossAssetPath);
            if (def == null)
            {
                ctx.Error("MorrowfangPrefab: BossDefinition missing at " + MorrowfangIds.BossAssetPath + " (MorrowfangData runs first at order 110)");
                return;
            }
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Prefabs/Bosses");
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.PrefabFolder);
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.MaterialFolder);

            MorrowfangArtImport.Mats m = MorrowfangArtImport.EnsureMaterials(ctx);
            if (!m.Complete)
            {
                ctx.Error("MorrowfangPrefab: authored materials could not be created (no URP Lit / Standard shader); refusing to build on default materials (§28.2 gate)");
                return;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangArtImport.ModelPath);
            GameObject root = new GameObject("Morrowfang");
            try
            {
                BossEncounter encounter = root.AddComponent<BossEncounter>();
                encounter.SetDefinition(def, MorrowfangIds.CombatantId);
                MorrowfangDriver driver = root.AddComponent<MorrowfangDriver>();
                driver.SetEncounter(encounter);

                string summary;
                if (model != null) summary = BuildRiggedBody(ctx, root, model);
                else
                {
                    GameObject visual = MorrowfangEditorPaths.Empty(root.transform, "Visual", Vector3.zero);
                    Transform v = visual.transform;
                    BuildBody(v, m); BuildHead(v, m); BuildCollarAndChain(v, m); BuildLegs(v, m);
                    ctx.Warn("MorrowfangPrefab: " + MorrowfangArtImport.ModelPath + " absent; placeholder primitives used (no Animator, no clips)");
                    summary = "placeholder primitives to the §16.2 silhouette";
                }

                // Hurtbox capsule endpoints as named empties so the Frame Lab can gizmo them (PracticeEffigy precedent).
                GameObject hurt = MorrowfangEditorPaths.Empty(root.transform, "Hurtboxes", Vector3.zero);
                for (int i = 0; i < def.hurtboxes.Length; i++)
                {
                    HurtboxCapsule h = def.hurtboxes[i];
                    MorrowfangEditorPaths.Empty(hurt.transform, "hurtbox_" + h.id + "_a", h.a);
                    MorrowfangEditorPaths.Empty(hurt.transform, "hurtbox_" + h.id + "_b", h.b);
                }

                // §16.3: the camera and lock-on take the chest/shoulder centre, never the head. This stays a ROOT-level
                // empty at the simulation's chest height rather than the rig's LockOn bone: the camera must frame where
                // the boss IS, not where its ribcage is in frame 37 of a pounce, or the lock jitters with the animation.
                MorrowfangEditorPaths.Empty(root.transform, "LockOn", new Vector3(0f, def.chestHeight, 0f));

                // The five `socket_*` empties that used to stand in for rig sockets are GONE. D-022 ruling 2 settled the
                // conflict in favour of the rig's own `Hit_*` chains (socket_jaw -> Hit_Jaw_B, socket_collar ->
                // Hit_Collar_B, socket_chain_end -> Hit_Chain_C, socket_paw_l/r -> Hit_Paw_{L,R}_B), and those bones are
                // now real transforms in the hierarchy. Keeping the empties would leave two answers to one question.

                int renderers;
                int bad = MorrowfangEditorPaths.ReportDefaultMaterials(ctx, root, "MorrowfangPrefab", out renderers);
                if (bad > 0) return;

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, MorrowfangIds.PrefabPath, out ok);
                if (!ok) ctx.Error("MorrowfangPrefab: SaveAsPrefabAsset failed for " + MorrowfangIds.PrefabPath);
                else ctx.Add(MorrowfangIds.PrefabPath, "rebuilt (" + renderers + " renderer(s), " + def.hurtboxes.Length
                    + " hurtboxes, BossEncounter + MorrowfangDriver, " + summary + ")");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------------------------- the real body

        private static string BuildRiggedBody(ContentContext ctx, GameObject root, GameObject model)
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);

            Animator animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.AddComponent<Animator>();
            animator.applyRootMotion = false;                       // Root XZ is stripped at export; the motor owns displacement
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // C3's integration warning, §6: one skinned mesh with an Armature modifier, and the animated extent leaves
            // the bind pose by 0.52 m on a leap and 9 m on a rush. Without this the boss vanishes mid-attack whenever the
            // Animator is disabled (Dormant, FreezeAI, pooling, a paused encounter). This is the Wave B weapon defect.
            SkinnedMeshRenderer[] skins = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                skins[i].updateWhenOffscreen = true;
                skins[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (skins.Length == 0) ctx.Error("MorrowfangPrefab: the imported model has no SkinnedMeshRenderer; the rig did not bind");

            VerifySlotBinding(ctx, visual);

            Dictionary<string, MorrowfangArtImport.ClipFacts> facts = MorrowfangArtImport.ReadClipFacts(ctx, "MorrowfangPrefab");
            Dictionary<string, AnimationClip> clips = LoadClips(ctx);
            AvatarMask mask = BuildReactionMask(ctx, animator.transform);
            int states;
            animator.runtimeAnimatorController = BuildController(ctx, clips, facts, mask, out states);

            TargetAnimationDriver anim = root.AddComponent<TargetAnimationDriver>();
            anim.Bind(null, animator);                              // the scene generator supplies the PresentationContext
            anim.SetLocomotionParameter(SpeedParameter);
            int reactionTicks = TicksOf(facts, ReactionFrontClip, 19);
            anim.SetReactionLayer(ReactionLayerIndex, ReactionFrontState, ReactionLeftState, ReactionRightState, reactionTicks, 0.22f);
            TargetAnimationDriver.AttackClipRow[] attacks;
            TargetAnimationDriver.BranchStepRow[] steps;
            BuildClipSchedule(ctx, clips, facts, out attacks, out steps);
            anim.SetClipTables(attacks, steps, BuildStateRows(ctx, clips), BreakRecoverClip);

            return skins.Length + " SkinnedMeshRenderer(s) on the rigged FBX, Animator with " + states + " state(s) over "
                + clips.Count + " imported clip(s), " + steps.Length + " scheduled attack step(s), masked reaction layer";
        }

        /// <summary>
        /// D-022's verification half. The remap is declared on the importer; this proves it landed, on the object that
        /// actually renders. A renderer on an embedded FBX material still passes the §28.2 gate (its asset path is the
        /// FBX, which is under Assets/), so that gate alone could never have caught a mis-bound slot.
        /// </summary>
        private static void VerifySlotBinding(ContentContext ctx, GameObject visual)
        {
            HashSet<string> allowed = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MorrowfangArtImport.SlotMap.Length; i++) allowed.Add(MorrowfangArtImport.SlotMap[i].Value);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            Renderer[] all = visual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Material[] mats = all[i].sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    string path = mats[s] != null ? AssetDatabase.GetAssetPath(mats[s]) : "";
                    if (allowed.Contains(path)) { seen.Add(path); continue; }
                    ctx.Error("MorrowfangPrefab: renderer '" + all[i].name + "' slot " + s + " is on '"
                        + (mats[s] == null ? "(none)" : mats[s].name) + "' (" + path + "), which is not in the published slot mapping (D-022)");
                }
            }
            for (int i = 0; i < MorrowfangArtImport.SlotMap.Length; i++)
                if (!seen.Contains(MorrowfangArtImport.SlotMap[i].Value))
                    ctx.Warn("MorrowfangPrefab: mapped material " + MorrowfangArtImport.SlotMap[i].Value + " is bound to no renderer slot");
        }

        private static Dictionary<string, AnimationClip> LoadClips(ContentContext ctx)
        {
            Dictionary<string, AnimationClip> byName = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetRepresentationsAtPath(MorrowfangArtImport.ModelPath);
            if (all == null) return byName;
            for (int i = 0; i < all.Length; i++)
            {
                AnimationClip clip = all[i] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                byName[MorrowfangArtImport.NormalizeClipName(clip.name)] = clip;
            }
            if (byName.Count == 0) ctx.Error("MorrowfangPrefab: " + MorrowfangArtImport.ModelPath + " exposes no AnimationClips (check importAnimation / the clip definitions)");
            return byName;
        }

        // ---------------------------------------------------------------- the controller

        /// <summary>
        /// Rebuilt from scratch every run, not patched. The player's controller is patched incrementally and that is
        /// exactly how it acquired a stale death state as its default (PlayerPrefabGenerator, critic cycle 1 defect 5);
        /// a generated asset with no hand edits has nothing to preserve.
        /// </summary>
        private static RuntimeAnimatorController BuildController(ContentContext ctx, Dictionary<string, AnimationClip> clips,
            Dictionary<string, MorrowfangArtImport.ClipFacts> facts, AvatarMask mask, out int stateCount)
        {
            stateCount = 0;
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null) AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(SpeedParameter, AnimatorControllerParameterType.Float);
            // Kept for the generic fallback path in TargetAnimationDriver (a target with no authored tables).
            controller.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Break", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Recover", AnimatorControllerParameterType.Trigger);

            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].name = BaseLayerName;
            controller.layers = layers;
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            List<string> names = new List<string>(clips.Keys);
            names.Sort(StringComparer.Ordinal);      // deterministic state order, independent of asset enumeration
            Dictionary<string, AnimatorState> states = new Dictionary<string, AnimatorState>(StringComparer.Ordinal);
            for (int i = 0; i < names.Count; i++)
            {
                AnimatorState st = sm.AddState(names[i]);
                st.motion = clips[names[i]];
                st.writeDefaultValues = false;
                states[names[i]] = st;
                stateCount++;
            }

            BuildLocomotionState(ctx, controller, sm, clips, ref stateCount);

            // C3 §3: "the saved .blend opens on morrowfang_idle_loop … every state machine boots here, never into death."
            // AnimatorStateMachine.AddState makes the FIRST state added the default, and the first alphabetically is
            // morrowfang_back_loop, so this is set explicitly rather than left to sort order.
            AnimatorState idle;
            if (states.TryGetValue(MorrowfangArtImport.DefaultClip, out idle)) sm.defaultState = idle;
            else ctx.Error("MorrowfangPrefab: no '" + MorrowfangArtImport.DefaultClip + "' state; the boss would boot into '"
                + (sm.defaultState != null ? sm.defaultState.name : "(nothing)") + "'");

            BuildReactionLayer(ctx, controller, clips, mask, ref stateCount);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            ctx.Add(ControllerPath, stateCount + " states, 2 layers (" + BaseLayerName + " + masked " + ReactionLayerName + ")");
            return controller;
        }

        /// <summary>
        /// A 1D blend over the gaits at THEIR OWN authored ground speeds (clips.json `locomotion`: walk 2.00, trot 4.19,
        /// gallop 7.08 m/s). C3's rule is "scale playback by (motor speed / metresPerSecond) to kill foot slide"; putting
        /// each clip at its own speed on the blend axis is the same rule expressed as thresholds, and it is what stops a
        /// hound repositioning at 2 m/s from doing it with a gallop cycle.
        /// </summary>
        private static void BuildLocomotionState(ContentContext ctx, AnimatorController controller, AnimatorStateMachine sm,
            Dictionary<string, AnimationClip> clips, ref int stateCount)
        {
            Dictionary<string, float> speeds = MorrowfangArtImport.ReadLocomotionSpeeds(ctx, "MorrowfangPrefab");
            string[] gaits = { "morrowfang_idle_alert_loop", "morrowfang_walk_loop", "morrowfang_trot_loop", "morrowfang_run_loop" };
            float[] fallback = { 0f, 2.0f, 4.194f, 7.083f };
            List<AnimationClip> motions = new List<AnimationClip>(4);
            List<float> thresholds = new List<float>(4);
            for (int i = 0; i < gaits.Length; i++)
            {
                AnimationClip c;
                if (!clips.TryGetValue(gaits[i], out c)) { ctx.Warn("MorrowfangPrefab: locomotion clip '" + gaits[i] + "' is missing"); continue; }
                float v;
                string key = gaits[i].Substring("morrowfang_".Length);
                if (i == 0) v = 0f;
                else if (!speeds.TryGetValue(key, out v) || v <= 0f) v = fallback[i];
                motions.Add(c);
                thresholds.Add(v);
            }
            if (motions.Count < 2)
            {
                ctx.Warn("MorrowfangPrefab: fewer than two gait clips; no locomotion blend built");
                return;
            }
            AnimatorState state = sm.AddState(LocomotionState);
            stateCount++;
            BlendTree tree = new BlendTree { name = LocomotionState, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = SpeedParameter;
            tree.useAutomaticThresholds = false;
            for (int i = 0; i < motions.Count; i++) tree.AddChild(motions[i], thresholds[i]);
            state.motion = tree;
            state.writeDefaultValues = false;
        }

        /// <summary>
        /// The masked acknowledgement layer. Override blending at weight 0 by default: the driver raises the weight for
        /// the length of one directional hurt clip and eases it out, so nothing on this layer can affect a frame the
        /// player is not being hit on. No transitions are authored — the driver cross-fades in and the weight takes the
        /// clip away, which keeps "when does the boss react" in one readable place instead of in transition conditions.
        /// </summary>
        private static void BuildReactionLayer(ContentContext ctx, AnimatorController controller,
            Dictionary<string, AnimationClip> clips, AvatarMask mask, ref int stateCount)
        {
            string[][] rows =
            {
                new[] { ReactionIdleState, MorrowfangArtImport.DefaultClip },
                new[] { ReactionFrontState, ReactionFrontClip },
                new[] { ReactionLeftState, ReactionLeftClip },
                new[] { ReactionRightState, ReactionRightClip },
            };
            int available = 0;
            for (int i = 1; i < rows.Length; i++) if (clips.ContainsKey(rows[i][1])) available++;
            if (available < 3)
            {
                ctx.Warn("MorrowfangPrefab: only " + available + " of 3 directional hurt clips imported; no reaction layer built");
                return;
            }

            controller.AddLayer(ReactionLayerName);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer reaction = layers[layers.Length - 1];
            reaction.blendingMode = AnimatorLayerBlendingMode.Override;
            reaction.defaultWeight = 0f;
            reaction.avatarMask = mask;
            layers[layers.Length - 1] = reaction;
            controller.layers = layers;

            AnimatorStateMachine sm = controller.layers[layers.Length - 1].stateMachine;
            for (int i = 0; i < rows.Length; i++)
            {
                AnimationClip c;
                if (!clips.TryGetValue(rows[i][1], out c)) continue;
                AnimatorState st = sm.AddState(rows[i][0]);
                st.motion = c;
                st.writeDefaultValues = false;
                if (i == 0) sm.defaultState = st;
                stateCount++;
            }
        }

        /// <summary>
        /// The mask, built by walking the imported hierarchy rather than typed out, so a rig change cannot leave a stale
        /// path behind. Every transform is listed; only the head/collar/chain set and its descendants are active.
        /// </summary>
        private static AvatarMask BuildReactionMask(ContentContext ctx, Transform animatorRoot)
        {
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(ReactionMaskPath);
            bool created = false;
            if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, ReactionMaskPath); created = true; }

            List<string> paths = new List<string>(128);
            List<bool> active = new List<bool>(128);
            Collect(animatorRoot, animatorRoot, "", paths, active, false);
            mask.transformCount = paths.Count;
            int on = 0;
            for (int i = 0; i < paths.Count; i++)
            {
                mask.SetTransformPath(i, paths[i]);
                mask.SetTransformActive(i, active[i]);
                if (active[i]) on++;
            }
            EditorUtility.SetDirty(mask);
            ctx.Add(ReactionMaskPath, (created ? "created" : "updated") + " (" + on + " of " + paths.Count + " transforms active: head, collar, chain)");
            if (on == 0) ctx.Error("MorrowfangPrefab: the reaction mask activates no transform; the acknowledgement would be invisible");
            return mask;
        }

        private static void Collect(Transform root, Transform t, string prefix, List<string> paths, List<bool> active, bool inherited)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                Transform c = t.GetChild(i);
                string path = string.IsNullOrEmpty(prefix) ? c.name : prefix + "/" + c.name;
                bool isReaction = inherited || ReactionBones.Contains(c.name);
                paths.Add(path);
                active.Add(isReaction);
                Collect(root, c, path, paths, active, isReaction);
            }
        }

        // ---------------------------------------------------------------- the clip schedule

        private static int TicksOf(Dictionary<string, MorrowfangArtImport.ClipFacts> facts, string clip, int fallback)
        {
            MorrowfangArtImport.ClipFacts f;
            return facts.TryGetValue(clip, out f) && f.Ticks > 0 ? f.Ticks : fallback;
        }

        /// <summary>
        /// Every branch's step schedule in ticks, derived from the SAME authored numbers BossStateMachine schedules
        /// from (MorrowfangAttackTable, via Sim.TicksFromSeconds), so the clip the player sees and the window that can
        /// hit them come from one table:
        ///   step 0's clip starts when the tell starts (tick 0; Telegraph publishes TelegraphStarted there);
        ///   step i's body starts at stepStart + gapBefore + tell, its window ends at body + activeEnd;
        ///   step i+1's stepStart is step i's window end, and its clip starts after its own gapBefore.
        /// </summary>
        private static void BuildClipSchedule(ContentContext ctx, Dictionary<string, AnimationClip> clips,
            Dictionary<string, MorrowfangArtImport.ClipFacts> facts,
            out TargetAnimationDriver.AttackClipRow[] attacks, out TargetAnimationDriver.BranchStepRow[] steps)
        {
            List<TargetAnimationDriver.AttackClipRow> attackRows = new List<TargetAnimationDriver.AttackClipRow>(32);
            List<TargetAnimationDriver.BranchStepRow> stepRows = new List<TargetAnimationDriver.BranchStepRow>(32);
            HashSet<int> seenAttack = new HashSet<int>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            int missing = 0;

            for (int b = 0; b < all.Length; b++)
            {
                MorrowfangBranch branch = all[b];
                if (branch.Steps == null || branch.Steps.Length == 0) continue;
                int branchKey = AttackIdHash.Of(branch.Steps[0].AttackId);
                int stepStart = 0;
                for (int s = 0; s < branch.Steps.Length; s++)
                {
                    MorrowfangStep step = branch.Steps[s];
                    int gap = s == 0 ? 0 : Sim.TicksFromSeconds(step.GapBeforeSeconds);
                    int tell = Sim.TicksFromSeconds(step.TellSeconds);
                    int activeEnd = Sim.TicksFromSeconds(step.ActiveEndSeconds);
                    string clipName = MorrowfangDataGenerator.ClipNameFor(step.AttackId);
                    int hash = AttackIdHash.Of(step.AttackId);
                    if (!clips.ContainsKey(clipName))
                    {
                        missing++;
                        ctx.Warn("MorrowfangPrefab: step '" + step.AttackId + "' wants clip '" + clipName + "' and the FBX does not carry it");
                    }
                    else
                    {
                        stepRows.Add(new TargetAnimationDriver.BranchStepRow
                        {
                            branchKeyHash = branchKey,
                            attackIdHash = hash,
                            stateHash = Animator.StringToHash(clipName),
                            startTick = stepStart + gap,
                            clip = clipName,
                        });
                        if (seenAttack.Add(hash))
                        {
                            MorrowfangArtImport.ClipFacts f;
                            facts.TryGetValue(clipName, out f);
                            attackRows.Add(new TargetAnimationDriver.AttackClipRow
                            {
                                attackIdHash = hash,
                                stateHash = Animator.StringToHash(clipName),
                                // The clip's own authored contact frame when it has one; otherwise the machine's
                                // (gap + tell + activeStart), which is where the window opens inside the clip.
                                contactTick = f.ContactTick > 0 ? f.ContactTick : gap + tell + Sim.TicksFromSeconds(step.ActiveStartSeconds),
                                ticks = f.Ticks,
                                clip = clipName,
                            });
                        }
                    }
                    stepStart = stepStart + gap + tell + activeEnd;
                }
            }
            if (missing > 0) ctx.Error("MorrowfangPrefab: " + missing + " authored attack step(s) have no clip; those steps would play the previous animation");
            attacks = attackRows.ToArray();
            steps = stepRows.ToArray();
        }

        private static TargetAnimationDriver.StateClipRow[] BuildStateRows(ContentContext ctx, Dictionary<string, AnimationClip> clips)
        {
            StateMap[] maps = BodyStates();
            List<TargetAnimationDriver.StateClipRow> rows = new List<TargetAnimationDriver.StateClipRow>(maps.Length);
            for (int i = 0; i < maps.Length; i++)
            {
                StateMap map = maps[i];
                if (!map.HoldsPrevious && map.Clip != LocomotionState && !clips.ContainsKey(map.Clip))
                    ctx.Error("MorrowfangPrefab: BossState." + map.State + " maps to clip '" + map.Clip + "' which the FBX does not carry");
                rows.Add(new TargetAnimationDriver.StateClipRow
                {
                    stateHash = TargetAnimationDriver.StateKey(map.State, map.Stagger),
                    clip = map.Clip,
                    holdsPrevious = map.HoldsPrevious,
                });
            }
            return rows.ToArray();
        }

        // ---------------------------------------------------------------- fallback silhouette (no FBX)

        // §11.6: old brass and sickly amber. A5 §1.5 luminance bands — iron Y 0.06–0.18 cool, brass Y 0.15–0.35 warm.
        // Kept verbatim from the placeholder build so a missing FBX degrades to something measurable rather than nothing.

        /// <summary>Long forequarters, low rear body (§16.2). The mass sits forward, over the paws that do the work.</summary>
        private static void BuildBody(Transform v, MorrowfangArtImport.Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Chest_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.30f, 0.55f), new Vector3(1.15f, 0.85f, 1.15f), Quaternion.Euler(90f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Shoulders_Hide", PrimitiveType.Sphere, new Vector3(0f, 1.46f, 0.85f), new Vector3(1.28f, 1.00f, 1.10f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Spine_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.12f, -0.55f), new Vector3(0.92f, 0.75f, 0.92f), Quaternion.Euler(90f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Haunch_Hide", PrimitiveType.Sphere, new Vector3(0f, 0.92f, -1.35f), new Vector3(1.02f, 0.86f, 1.06f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Tail_Hide", PrimitiveType.Capsule, new Vector3(0f, 0.72f, -1.95f), new Vector3(0.16f, 0.42f, 0.16f), Quaternion.Euler(72f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Shoulder_L_Iron", PrimitiveType.Cube, new Vector3(-0.52f, 1.60f, 0.80f), new Vector3(0.14f, 0.34f, 0.62f), Quaternion.Euler(0f, 0f, 14f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Shoulder_R_Iron", PrimitiveType.Cube, new Vector3(0.52f, 1.66f, 0.72f), new Vector3(0.14f, 0.40f, 0.72f), Quaternion.Euler(0f, 0f, -10f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Spine_Iron", PrimitiveType.Cube, new Vector3(0f, 1.34f, -0.30f), new Vector3(0.18f, 0.16f, 1.10f), Quaternion.identity, m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Rib_Iron", PrimitiveType.Cube, new Vector3(-0.60f, 1.16f, 0.20f), new Vector3(0.10f, 0.52f, 0.16f), Quaternion.Euler(0f, 0f, 22f), m.Iron);
        }

        /// <summary>Oversized jaw and one broken ear (§16.2) — the two features that make the head unmistakable at 1080p.</summary>
        private static void BuildHead(Transform v, MorrowfangArtImport.Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Neck_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.44f, 1.28f), new Vector3(0.66f, 0.42f, 0.66f), Quaternion.Euler(64f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Skull_Hide", PrimitiveType.Cube, new Vector3(0f, 1.44f, 1.72f), new Vector3(0.56f, 0.46f, 0.62f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Jaw_Upper_Hide", PrimitiveType.Cube, new Vector3(0f, 1.42f, 2.10f), new Vector3(0.50f, 0.22f, 0.58f), Quaternion.Euler(-6f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Jaw_Lower_Hide", PrimitiveType.Cube, new Vector3(0f, 1.20f, 2.04f), new Vector3(0.46f, 0.18f, 0.54f), Quaternion.Euler(8f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Teeth_Bone", PrimitiveType.Cube, new Vector3(0f, 1.30f, 2.24f), new Vector3(0.42f, 0.12f, 0.10f), Quaternion.identity, m.Bone);
            MorrowfangEditorPaths.AddPrimitive(v, "Ear_L_Hide", PrimitiveType.Cube, new Vector3(-0.26f, 1.76f, 1.62f), new Vector3(0.12f, 0.44f, 0.20f), Quaternion.Euler(-12f, 0f, 16f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Ear_R_Broken_Hide", PrimitiveType.Cube, new Vector3(0.27f, 1.62f, 1.60f), new Vector3(0.12f, 0.18f, 0.20f), Quaternion.Euler(-8f, 0f, -52f), m.Hide);
        }

        /// <summary>The heavy collar, the crack, the clapper inside it, the amber that only shows through the fracture, and the chain (§16.2).</summary>
        private static void BuildCollarAndChain(Transform v, MorrowfangArtImport.Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Brass", PrimitiveType.Cylinder, new Vector3(0f, 1.08f, 1.25f), new Vector3(0.86f, 0.26f, 0.86f), Quaternion.Euler(64f, 0f, 0f), m.Brass);
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Rim_Brass", PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 1.18f), new Vector3(0.94f, 0.06f, 0.94f), Quaternion.Euler(64f, 0f, 0f), m.Brass);
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Crack_Iron", PrimitiveType.Cube, new Vector3(0.22f, 1.02f, 1.34f), new Vector3(0.05f, 0.30f, 0.06f), Quaternion.Euler(0f, 0f, -18f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Amber", PrimitiveType.Sphere, new Vector3(0.20f, 1.02f, 1.30f), new Vector3(0.16f, 0.22f, 0.16f), Quaternion.identity, m.Amber);
            MorrowfangEditorPaths.AddPrimitive(v, "Clapper_Brass", PrimitiveType.Capsule, new Vector3(0f, 0.86f, 1.22f), new Vector3(0.12f, 0.20f, 0.12f), Quaternion.identity, m.Brass);

            GameObject chain = MorrowfangEditorPaths.Empty(v, "Chain", Vector3.zero);
            float[] z = { 0.85f, 0.30f, -0.25f, -0.80f, -1.30f, -1.78f, -2.20f, -2.58f };
            float[] y = { 0.86f, 0.62f, 0.42f, 0.26f, 0.16f, 0.10f, 0.07f, 0.06f };
            float[] x = { 0.10f, 0.16f, 0.12f, -0.04f, -0.14f, -0.18f, -0.12f, -0.02f };
            for (int i = 0; i < z.Length; i++)
            {
                MorrowfangEditorPaths.AddPrimitive(chain.transform, "Chain_Link_" + (i + 1), PrimitiveType.Capsule,
                    new Vector3(x[i], y[i], z[i]), new Vector3(0.11f, 0.16f, 0.11f),
                    Quaternion.Euler(74f, i % 2 == 0 ? 0f : 90f, 0f), m.Chain);
            }
        }

        /// <summary>Paws large enough to communicate traction and weight (§16.2); the forelegs are braced in iron.</summary>
        private static void BuildLegs(Transform v, MorrowfangArtImport.Mats m)
        {
            Leg(v, m, "Fore_L", -0.46f, 1.00f, true);
            Leg(v, m, "Fore_R", 0.46f, 1.00f, true);
            Leg(v, m, "Hind_L", -0.44f, -1.30f, false);
            Leg(v, m, "Hind_R", 0.44f, -1.30f, false);
        }

        private static void Leg(Transform v, MorrowfangArtImport.Mats m, string name, float x, float z, bool fore)
        {
            float top = fore ? 1.30f : 1.00f;
            GameObject leg = MorrowfangEditorPaths.Empty(v, "Leg_" + name, Vector3.zero);
            Transform t = leg.transform;
            MorrowfangEditorPaths.AddPrimitive(t, "Upper_" + name + "_Hide", PrimitiveType.Capsule, new Vector3(x, top * 0.72f, z + (fore ? -0.02f : 0.06f)), new Vector3(0.30f, 0.34f, 0.30f), Quaternion.Euler(fore ? 6f : -10f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(t, "Lower_" + name + "_Hide", PrimitiveType.Capsule, new Vector3(x, top * 0.30f, z + (fore ? 0.04f : -0.02f)), new Vector3(0.22f, 0.30f, 0.22f), Quaternion.Euler(fore ? -4f : 12f, 0f, 0f), m.Hide);
            if (fore) MorrowfangEditorPaths.AddPrimitive(t, "Brace_" + name + "_Iron", PrimitiveType.Cube, new Vector3(x, top * 0.46f, z + 0.02f), new Vector3(0.26f, 0.12f, 0.26f), Quaternion.identity, m.Iron);
            MorrowfangEditorPaths.AddPrimitive(t, "Paw_" + name + "_Hide", PrimitiveType.Cube, new Vector3(x, 0.09f, z + (fore ? 0.10f : -0.04f)), new Vector3(0.42f, 0.18f, 0.52f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(t, "Claws_" + name + "_Bone", PrimitiveType.Cube, new Vector3(x, 0.06f, z + (fore ? 0.36f : 0.20f)), new Vector3(0.36f, 0.08f, 0.14f), Quaternion.identity, m.Bone);
        }

        [MenuItem("Bellwrought/Content/Rebuild Morrowfang Prefab")]
        private static void MenuRebuild()
        {
            ContentContext ctx = new ContentContext(Path.GetDirectoryName(Application.dataPath), true);
            MorrowfangArtImport.Generate(ctx);
            Generate(ctx);
            AssetDatabase.SaveAssets();
            Debug.Log("[Content] MorrowfangPrefab: " + ctx.Generated + " item(s), " + ctx.Warnings + " warning(s), " + ctx.Errors + " error(s)");
        }
    }
}
