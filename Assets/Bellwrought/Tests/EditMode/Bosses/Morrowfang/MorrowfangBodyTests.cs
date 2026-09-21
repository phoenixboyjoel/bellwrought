// Bellwrought.Tests.EditMode.Bosses.Morrowfang — Wave F, F-1. THE BODY.
//
// The defect this fixture exists to stop coming back: for two waves the shipped Morrowfang prefab was 47 primitive
// MeshFilters with 0 Animators and 0 SkinnedMeshRenderers, while a rigged 29.8 MB FBX carrying 45 authored clips sat in
// the project referenced by no prefab, no scene and no asset. Nothing failed, because nothing asked.
//
// Every test here asks. They are asset tests on purpose — they open the generated prefab, controller and mask and
// assert what a player would be shown, rather than asserting that a generator was called.
using System;
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Bosses.Morrowfang.Editor;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangBodyTests
    {
        private static GameObject Prefab()
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangIds.PrefabPath);
            Assert.IsNotNull(go, MorrowfangIds.PrefabPath + " is missing; run the MorrowfangPrefab generator");
            return go;
        }

        private static bool HasRig()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangArtImport.ModelPath) != null;
        }

        private static AnimatorController Controller()
        {
            AnimatorController c = AssetDatabase.LoadAssetAtPath<AnimatorController>(MorrowfangPrefabGenerator.ControllerPath);
            Assert.IsNotNull(c, MorrowfangPrefabGenerator.ControllerPath + " is missing");
            return c;
        }

        private static HashSet<string> StateNames(AnimatorController c, int layer)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            ChildAnimatorState[] states = c.layers[layer].stateMachine.states;
            for (int i = 0; i < states.Length; i++) names.Add(states[i].state.name);
            return names;
        }

        // ---------------------------------------------------------------- the body exists

        [Test]
        public void ThePrefab_HasASkinnedBodyAndAnAnimator_NotPrimitives()
        {
            if (!HasRig()) Assert.Ignore("sk_morrowfang.fbx is absent; the generator is in its documented placeholder fallback");
            GameObject go = Prefab();
            SkinnedMeshRenderer[] skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            MeshFilter[] filters = go.GetComponentsInChildren<MeshFilter>(true);
            Animator[] animators = go.GetComponentsInChildren<Animator>(true);

            Assert.GreaterOrEqual(skins.Length, 1, "the boss renders through a SkinnedMeshRenderer, not primitives");
            Assert.AreEqual(0, filters.Length, "no primitive MeshFilter survives on the rigged prefab");
            Assert.AreEqual(1, animators.Length, "exactly one Animator drives the rig");
            Assert.IsNotNull(animators[0].runtimeAnimatorController, "the Animator has a controller");
            Assert.IsFalse(animators[0].applyRootMotion, "Root XZ is stripped at export; the motor owns displacement");
        }

        /// <summary>
        /// C3's integration warning, report §6: the animated extent leaves the bind pose by 0.52 m on a leap and 9 m on
        /// a rush, so stale bounds make the boss vanish mid-attack the moment the Animator is disabled. This is the Wave
        /// B weapon defect and it is one bool.
        /// </summary>
        [Test]
        public void TheSkinnedMesh_UpdatesWhenOffscreen()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            SkinnedMeshRenderer[] skins = Prefab().GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
                Assert.IsTrue(skins[i].updateWhenOffscreen, skins[i].name + " must set updateWhenOffscreen (clips.json `skinnedMesh` note)");
        }

        [Test]
        public void TheRig_KeepsItsHitSocketsAsRealTransforms()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            GameObject go = Prefab();
            string[] sockets =
            {
                "Hit_Jaw_A", "Hit_Jaw_B", "Hit_Paw_L_A", "Hit_Paw_L_B", "Hit_Paw_R_A", "Hit_Paw_R_B",
                "Hit_Shoulder_A", "Hit_Shoulder_B", "Hit_Collar_A", "Hit_Collar_B", "Hit_Chain_A", "Hit_Chain_B", "Hit_Chain_C",
                "LockOn", "VFX_Collar",
            };
            Transform[] all = go.GetComponentsInChildren<Transform>(true);
            HashSet<string> present = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < all.Length; i++) present.Add(all[i].name);
            for (int i = 0; i < sockets.Length; i++)
                Assert.IsTrue(present.Contains(sockets[i]), sockets[i] + " is missing; optimizeGameObjects must stay off (D-022 ruling 2)");
        }

        /// <summary>D-022 ruling 2 settled `socket_*` against `Hit_*`. Two answers to one question is the defect.</summary>
        [Test]
        public void TheOldLowercaseSocketStandIns_AreGone()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            Transform[] all = Prefab().GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                Assert.IsFalse(all[i].name.StartsWith("socket_", StringComparison.Ordinal),
                    "the placeholder '" + all[i].name + "' survived; the rig's Hit_* chain is the socket set (D-022)");
        }

        // ---------------------------------------------------------------- D-022: materials by mapping, not coincidence

        [Test]
        public void EveryRendererSlot_IsOnAMaterialThePublishedMappingNames()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            HashSet<string> allowed = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MorrowfangArtImport.SlotMap.Length; i++) allowed.Add(MorrowfangArtImport.SlotMap[i].Value);
            Renderer[] all = Prefab().GetComponentsInChildren<Renderer>(true);
            int slots = 0;
            for (int i = 0; i < all.Length; i++)
            {
                Material[] mats = all[i].sharedMaterials;
                for (int s = 0; s < mats.Length; s++)
                {
                    slots++;
                    Assert.IsNotNull(mats[s], all[i].name + " slot " + s + " has no material");
                    string path = AssetDatabase.GetAssetPath(mats[s]);
                    Assert.IsTrue(allowed.Contains(path), all[i].name + " slot " + s + " is on '" + path
                        + "', which the D-022 slot mapping does not name (an embedded FBX material passes the §28.2 gate and would render the wrong colour)");
                }
            }
            Assert.AreEqual(MorrowfangArtImport.SlotMap.Length, slots, "one renderer slot per mapped material");
        }

        [Test]
        public void TheSlotMapping_NamesEverySlotTheFbxDeclares()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            HashSet<string> source = MorrowfangArtImport.ScanSourceMaterialSlots();
            if (source.Count == 0) Assert.Ignore("the FBX could not be scanned");
            HashSet<string> mapped = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < MorrowfangArtImport.SlotMap.Length; i++) mapped.Add(MorrowfangArtImport.SlotMap[i].Key);
            foreach (string slot in source)
                Assert.IsTrue(mapped.Contains(slot), "the FBX declares slot '" + slot + "' and the D-022 mapping does not name it");
            foreach (string slot in mapped)
                Assert.IsTrue(source.Contains(slot), "the mapping names slot '" + slot + "' and the FBX does not declare it");
        }

        /// <summary>
        /// The amber's FBX slot is `m_morrowfang_glass` and the project material is `m_morrowfang_amber` (D-022 named it
        /// canonical after C3 had already built). This is the entry that proves the binding is a mapping and not a name
        /// match — if someone "tidies" it into an identity, the amber stops binding.
        /// </summary>
        [Test]
        public void TheAmberBinding_IsNotAnIdentityMapping()
        {
            bool found = false;
            for (int i = 0; i < MorrowfangArtImport.SlotMap.Length; i++)
            {
                if (MorrowfangArtImport.SlotMap[i].Value != MorrowfangArtImport.AmberMaterialPath) continue;
                found = true;
                Assert.AreEqual("m_morrowfang_glass", MorrowfangArtImport.SlotMap[i].Key,
                    "C3 authored the emissive amber in the `glass` slot; binding by name would bind nothing");
            }
            Assert.IsTrue(found, "no slot maps to " + MorrowfangArtImport.AmberMaterialPath);
        }

        // ---------------------------------------------------------------- the controller

        [Test]
        public void TheController_BootsIntoTheAuthoredIdle_NeverIntoDeath()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            AnimatorController c = Controller();
            AnimatorState def = c.layers[0].stateMachine.defaultState;
            Assert.IsNotNull(def, "the base layer has a default state");
            Assert.AreEqual(MorrowfangArtImport.DefaultClip, def.name,
                "clips.json: \"every state machine boots here, never into death\"");
        }

        [Test]
        public void EveryAuthoredClip_HasAState()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            Dictionary<string, MorrowfangArtImport.ClipFacts> facts = MorrowfangArtImport.ReadClipFacts(null, "test");
            if (facts.Count == 0) Assert.Ignore("clips.json is absent");
            Assert.AreEqual(45, facts.Count, "C3 delivered 45 clips");
            HashSet<string> states = StateNames(Controller(), 0);
            List<string> missing = new List<string>();
            foreach (KeyValuePair<string, MorrowfangArtImport.ClipFacts> kv in facts)
                if (!states.Contains(kv.Key)) missing.Add(kv.Key);
            Assert.AreEqual(0, missing.Count, "clips with no Animator state: " + string.Join(", ", missing.ToArray()));
        }

        [Test]
        public void EveryAuthoredAttackStep_HasTheClipItsDataNames()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            HashSet<string> states = StateNames(Controller(), 0);
            List<string> missing = new List<string>();
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            int steps = 0;
            for (int b = 0; b < all.Length; b++)
            {
                for (int s = 0; s < all[b].Steps.Length; s++)
                {
                    steps++;
                    string clip = MorrowfangDataGenerator.ClipNameFor(all[b].Steps[s].AttackId);
                    if (!states.Contains(clip)) missing.Add(all[b].Steps[s].AttackId + " -> " + clip);
                }
            }
            Assert.AreEqual(20, steps, "the authored table is 20 attack steps");
            Assert.AreEqual(0, missing.Count, "attack steps with no clip state: " + string.Join(", ", missing.ToArray()));
        }

        /// <summary>The gaits blend on their own authored ground speeds, which is C3's no-foot-slide rule as thresholds.</summary>
        [Test]
        public void TheLocomotionState_BlendsTheGaitsAtTheirAuthoredSpeeds()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            AnimatorController c = Controller();
            ChildAnimatorState[] states = c.layers[0].stateMachine.states;
            BlendTree tree = null;
            for (int i = 0; i < states.Length; i++)
                if (states[i].state.name == MorrowfangPrefabGenerator.LocomotionState) tree = states[i].state.motion as BlendTree;
            Assert.IsNotNull(tree, "no '" + MorrowfangPrefabGenerator.LocomotionState + "' blend tree");
            Assert.AreEqual(MorrowfangPrefabGenerator.SpeedParameter, tree.blendParameter);
            Assert.AreEqual(4, tree.children.Length, "idle + walk + trot + gallop");
            Dictionary<string, float> speeds = MorrowfangArtImport.ReadLocomotionSpeeds(null, "test");
            Assert.AreEqual(0f, tree.children[0].threshold, 0.001f, "the idle sample sits at zero");
            if (speeds.ContainsKey("walk_loop")) Assert.AreEqual(speeds["walk_loop"], tree.children[1].threshold, 0.01f);
            if (speeds.ContainsKey("trot_loop")) Assert.AreEqual(speeds["trot_loop"], tree.children[2].threshold, 0.01f);
            if (speeds.ContainsKey("run_loop")) Assert.AreEqual(speeds["run_loop"], tree.children[3].threshold, 0.01f);
            for (int i = 1; i < tree.children.Length; i++)
                Assert.Greater(tree.children[i].threshold, tree.children[i - 1].threshold, "thresholds ascend");
        }

        // ---------------------------------------------------------------- the driver

        private static TargetAnimationDriver Driver()
        {
            TargetAnimationDriver d = Prefab().GetComponent<TargetAnimationDriver>();
            Assert.IsNotNull(d, "the prefab carries no TargetAnimationDriver; the boss would stand in its bind pose");
            return d;
        }

        [Test]
        public void EveryBossState_MapsToAnAuthoredClipOrDeliberatelyHoldsThePrevious()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            HashSet<string> states = StateNames(Controller(), 0);
            string[] names = Enum.GetNames(typeof(BossState));
            for (int i = 0; i < names.Length; i++)
            {
                BossState state = (BossState)Enum.Parse(typeof(BossState), names[i]);
                if (state == BossState.Stagger) continue;   // covered below, per StaggerKind
                if (state == BossState.Telegraph || state == BossState.Attack)
                {
                    // Deliberately absent from the state table. The machine holds BossState.Attack across every step of
                    // a multi-step branch, so one clip per state would flatten a two-ring Collar Toll into one
                    // animation; these two states are driven by the clip SCHEDULE instead, off TelegraphStarted.
                    Assert.IsNull(d.ClipForStateOrEmpty(state, StaggerKind.Break),
                        "BossState." + state + " must NOT have a state-table row; the clip schedule owns it");
                    Assert.Greater(d.BranchStepCount, 0, "…and the schedule must therefore be populated");
                    continue;
                }
                string clip = d.ClipForStateOrEmpty(state, StaggerKind.Break);
                Assert.IsNotNull(clip, "BossState." + state + " has no row in the driver's table");
                if (clip.Length == 0) continue;             // deliberately holds the previous clip (Recover)
                Assert.IsTrue(states.Contains(clip), "BossState." + state + " maps to '" + clip + "' and no such state exists");
            }
        }

        /// <summary>
        /// The reaction position, asserted rather than described: a Break and an Impact stagger are DIFFERENT authored
        /// clips, because one is the three-clip Break and the other is the heavy interrupt.
        /// </summary>
        [Test]
        public void ABreakAndAHeavyInterrupt_PlayDifferentAuthoredReactions()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            string brk = d.ClipForStateOrEmpty(BossState.Stagger, StaggerKind.Break);
            string impact = d.ClipForStateOrEmpty(BossState.Stagger, StaggerKind.Impact);
            string riposte = d.ClipForStateOrEmpty(BossState.RiposteWindow, StaggerKind.Break);
            Assert.AreEqual("morrowfang_break_enter", brk);
            Assert.AreEqual("morrowfang_hurt_heavy", impact);
            Assert.AreEqual("morrowfang_break_loop", riposte);
            Assert.AreEqual("morrowfang_break_recover", d.BreakRecoverClipName, "BreakEnded plays the authored get-up");
            Assert.AreNotEqual(brk, impact, "a Break and an Impact must not look like the same event");
        }

        [Test]
        public void TheOrdinaryHitAcknowledgement_IsMaskedToTheHeadCollarAndChain()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            Assert.Greater(d.ReactionLayerIndex, 0, "there is a masked reaction layer");
            AnimatorController c = Controller();
            Assert.AreEqual(2, c.layers.Length, "base + reaction");
            AnimatorControllerLayer layer = c.layers[d.ReactionLayerIndex];
            Assert.AreEqual(AnimatorLayerBlendingMode.Override, layer.blendingMode);
            Assert.AreEqual(0f, layer.defaultWeight, 0.0001f, "the layer is silent until the driver raises it");
            Assert.IsNotNull(layer.avatarMask, "the reaction layer has no mask; it would override the whole body");

            AvatarMask mask = layer.avatarMask;
            Dictionary<string, bool> active = new Dictionary<string, bool>(StringComparer.Ordinal);
            for (int i = 0; i < mask.transformCount; i++)
            {
                string path = mask.GetTransformPath(i);
                int slash = path.LastIndexOf('/');
                active[slash >= 0 ? path.Substring(slash + 1) : path] = mask.GetTransformActive(i);
            }
            string[] mustMove = { "Head", "Jaw", "Neck_02", "Collar", "Chain_01", "Chain_06" };
            string[] mustNotMove = { "Pelvis", "Thigh_L", "Thigh_R", "Toe_L", "Toe_R", "Spine_01" };
            for (int i = 0; i < mustMove.Length; i++)
            {
                Assert.IsTrue(active.ContainsKey(mustMove[i]), mustMove[i] + " is not in the mask at all");
                Assert.IsTrue(active[mustMove[i]], mustMove[i] + " must be free to acknowledge a hit");
            }
            for (int i = 0; i < mustNotMove.Length; i++)
            {
                Assert.IsTrue(active.ContainsKey(mustNotMove[i]), mustNotMove[i] + " is not in the mask at all");
                Assert.IsFalse(active[mustNotMove[i]], mustNotMove[i] + " must NOT move: the body keeps doing what it was doing");
            }

            HashSet<string> reaction = StateNames(c, d.ReactionLayerIndex);
            Assert.IsTrue(reaction.Contains(MorrowfangPrefabGenerator.ReactionFrontState));
            Assert.IsTrue(reaction.Contains(MorrowfangPrefabGenerator.ReactionLeftState));
            Assert.IsTrue(reaction.Contains(MorrowfangPrefabGenerator.ReactionRightState));
            Assert.Greater(d.ReactionRefractorySeconds, 0f, "a refractory keeps a light chain reading as separate nods");
        }

        /// <summary>
        /// The clip schedule must be the machine's schedule. Recomputed here from MorrowfangAttackTable through the same
        /// Sim.TicksFromSeconds the runtime uses, and compared tick for tick with what the generator serialized, so the
        /// animation and the window that can actually hit the player cannot drift apart silently.
        /// </summary>
        [Test]
        public void TheClipSchedule_IsTheStateMachinesSchedule()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            Assert.AreEqual(20, d.BranchStepCount, "one scheduled row per authored attack step");
            Dictionary<string, int> expected = new Dictionary<string, int>(StringComparer.Ordinal);
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            for (int b = 0; b < all.Length; b++)
            {
                int stepStart = 0;
                for (int s = 0; s < all[b].Steps.Length; s++)
                {
                    MorrowfangStep step = all[b].Steps[s];
                    int gap = s == 0 ? 0 : Sim.TicksFromSeconds(step.GapBeforeSeconds);
                    expected[step.AttackId] = stepStart + gap;
                    stepStart += gap + Sim.TicksFromSeconds(step.TellSeconds) + Sim.TicksFromSeconds(step.ActiveEndSeconds);
                }
            }
            IReadOnlyList<TargetAnimationDriver.BranchStepRow> rows = d.BranchSteps;
            for (int i = 0; i < rows.Count; i++)
            {
                string id = null;
                foreach (KeyValuePair<string, int> kv in expected)
                    if (AttackIdHash.Of(kv.Key) == rows[i].attackIdHash) id = kv.Key;
                Assert.IsNotNull(id, "scheduled row " + i + " (" + rows[i].clip + ") names an attack id the table does not have");
                Assert.AreEqual(expected[id], rows[i].startTick, id + " starts at the wrong tick inside its branch");
                Assert.AreEqual(MorrowfangDataGenerator.ClipNameFor(id), rows[i].clip);
            }
        }

        [Test]
        public void EveryBranch_IsReachableFromTheTelegraphItPublishes()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            HashSet<int> keys = new HashSet<int>();
            IReadOnlyList<TargetAnimationDriver.BranchStepRow> rows = d.BranchSteps;
            for (int i = 0; i < rows.Count; i++) keys.Add(rows[i].branchKeyHash);
            MorrowfangBranch[] all = MorrowfangAttackTable.All;
            Assert.AreEqual(11, all.Length);
            for (int b = 0; b < all.Length; b++)
            {
                int key = AttackIdHash.Of(all[b].Steps[0].AttackId);
                Assert.IsTrue(keys.Contains(key), all[b].BranchId + " has no scheduled clip; TelegraphStarted would find nothing");
            }
        }

        [Test]
        public void EveryAttackClipRow_CarriesAContactTickForTheResyncPath()
        {
            if (!HasRig()) Assert.Ignore("no rig");
            TargetAnimationDriver d = Driver();
            Assert.AreEqual(20, d.AttackClipCount);
            IReadOnlyList<TargetAnimationDriver.AttackClipRow> rows = d.AttackClips;
            for (int i = 0; i < rows.Count; i++)
                Assert.Greater(rows[i].contactTick, 0, rows[i].clip + " has no contact frame; a re-sync would restart the clip");
        }

        // ---------------------------------------------------------------- the no-flinch position, still held

        /// <summary>
        /// The design position kept, asserted, not described: an ordinary hit produces ReactionKind.None because the
        /// boss is hyperarmoured against every interrupt class, ApplyReaction changes no state, and the counter that
        /// would catch a rules change stays at zero.
        /// </summary>
        /// <summary>
        /// A BossHealth on the REAL Morrowfang definition asset and a pose-only body. Built locally rather than through
        /// `Bellwrought.Tests.EditMode.Bosses.BossTestData`, which is internal to that assembly and belongs to another
        /// lane; widening it for one fixture would be a worse trade than twenty lines here.
        /// </summary>
        private sealed class HealthRig
        {
            public readonly BossRuntime Runtime;
            public readonly BossStateMachine Machine;
            public readonly BossHealth Health;
            public readonly CombatantId Id = new CombatantId(MorrowfangIds.CombatantId);

            public HealthRig()
            {
                BossDefinition def = AssetDatabase.LoadAssetAtPath<BossDefinition>(MorrowfangIds.BossAssetPath);
                Assert.IsNotNull(def, MorrowfangIds.BossAssetPath + " is missing; the MorrowfangData generator must run first");
                List<string> problems = new List<string>();
                Runtime = def.ToRuntime(problems);
                Assert.AreEqual(0, problems.Count, "the shipped boss definition does not compile: " + string.Join("; ", problems.ToArray()));
                BreakMeterModel brk = new BreakMeterModel(Runtime.Break);
                XorShift128 rng = new XorShift128(1234u);
                Machine = new BossStateMachine(Runtime, brk, new BranchPool(Runtime.Branches.Length), new SelectionAuditLog(),
                    new SingleBossCommitToken(Id), new ProjectileBudget(8, 16), Id, rng, null, null);
                Health = new BossHealth(Runtime, new PoseOnlyBody(), brk, Machine, Id, null);
            }
        }

        /// <summary>Pose only: the reaction path must not touch anything, so there is nothing for it to touch.</summary>
        private sealed class PoseOnlyBody : IBossBody
        {
            public Vector3 SimPosition => Vector3.zero;
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => new Vector3(0f, 1.45f, 0f);
            public int HurtboxCount => 0;
            public long CurrentTick => 0;
            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone,
                out SurfaceFamily surface, out float healthMultiplier, out float breakMultiplier)
            {
                capsule = default(Capsule); zone = HurtZone.Body; surface = SurfaceFamily.Flesh;
                healthMultiplier = 1f; breakMultiplier = 1f;
            }
            public void GetBodyVolume(long tick, out Capsule capsule) { capsule = default(Capsule); }
        }

        private static HitContext Hit(long tick, CombatantId target)
        {
            return new HitContext(tick, AttackInstanceId.None, new CombatantId(1), target, 0, 0f,
                HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade, Vector3.zero, Vector3.forward, 0);
        }

        [Test]
        public void AnOrdinaryHit_DoesNotFlinchTheBoss_AndIsStillRecorded()
        {
            HealthRig rig = new HealthRig();
            BossHealth health = rig.Health;
            rig.Machine.Begin(0);

            Assert.IsTrue(health.HasHyperarmorAgainst(InterruptClass.Light, 0));
            Assert.IsTrue(health.HasHyperarmorAgainst(InterruptClass.Medium, 0));
            Assert.IsTrue(health.HasHyperarmorAgainst(InterruptClass.Heavy, 0));
            Assert.IsTrue(health.HasHyperarmorAgainst(InterruptClass.Grab, 0));
            Assert.AreEqual(ReactionKind.None, CombatResolverReactionForAHyperarmouredTarget(health));

            HitContext ctx = Hit(12, rig.Id);
            float before = health.Health;
            BossState state = rig.Machine.State;
            health.ApplyReaction(ReactionKind.None, default(KnockbackSpec), Vector3.forward, in ctx);

            Assert.AreEqual(before, health.Health, "a reaction never moves health");
            Assert.AreEqual(state, rig.Machine.State, "a reaction never moves the state machine");
            Assert.AreEqual(12, health.LastReactionTick, "the acknowledgement is recorded for presentation and tests");
            Assert.AreEqual(1, health.ReactionsReceived);
            Assert.AreEqual(0, health.UnexpectedReactions, "the rules must not be handing a boss a flinch");
        }

        /// <summary>A rules change that ever gives a boss a real reaction must be loud, not swallowed.</summary>
        [Test]
        public void AFlinchHandedToABoss_IsCountedAsADefect()
        {
            HealthRig rig = new HealthRig();
            rig.Machine.Begin(0);
            HitContext ctx = Hit(3, rig.Id);
            LogAssert.ignoreFailingMessages = true;
            rig.Health.ApplyReaction(ReactionKind.HeavyStagger, default(KnockbackSpec), Vector3.forward, in ctx);
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(1, rig.Health.UnexpectedReactions);
            Assert.AreEqual(ReactionKind.HeavyStagger, rig.Health.LastReactionKind);
        }

        /// <summary>The resolver's own rule, evaluated here so the test states what it depends on.</summary>
        private static ReactionKind CombatResolverReactionForAHyperarmouredTarget(BossHealth health)
        {
            return health.HasHyperarmorAgainst(InterruptClass.Heavy, 0) ? ReactionKind.None : ReactionKind.HeavyStagger;
        }
    }
}
