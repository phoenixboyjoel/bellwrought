// Bellwrought.Bosses.Morrowfang.Editor — the Courtyard of the First Toll as code (D-017), order 310.
//
// §16.3 authors the arena and §11.7 says an arena is a readable diagram, so this generator builds exactly the diagram and
// nothing decorative: a 25 m circular stone court, a low BROKEN cloister wall (the gaps are the point — the perimeter has
// to read as a boundary without reading as a cage), one silent bell arch at visual north, cracked inlay rings at 3, 6 and
// 9 m as the player's distance reference, shallow non-hazardous wax channels at the edge, and the entrance at south.
// Nothing tall stands inside the combat floor (§16.3), and nothing here has collision that is not doing a job.
//
// WAVE D (D-1) CHANGED THIS. The header used to say the scene deliberately contained no player, no HUD, no input rig and
// no audio, and exposed MorrowfangArenaRoot.Bind/SetPlayer/SetCamera/RegisterWithSave "as the entire handshake". Nothing
// in the shipped game ever called that handshake, so the arena loaded, activated, and rendered a grey screen: no live
// CinemachineCamera, no player, no HUD, no AudioListener, BossEncounter.Begin() never called. The scene now instantiates
// the player, the input rig and the HUD alongside the camera rig, and an ArenaSceneRoot (Bellwrought.Arena, execution
// order -2000) performs the handshake at Awake exactly as HubSceneRoot does for the cloister.
// Bootstrap still owns the driver and the flow; ArenaSceneRoot resolves it at runtime and never serializes it.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Arena;
using Bellwrought.Camera;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Input;
using Bellwrought.Player;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    using UnityCamera = UnityEngine.Camera;

    public static class MorrowfangArenaSceneGenerator
    {
        public const string PlayerPrefabPath = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab";
        public const string RulesPath = "Assets/Bellwrought/Data/Weapons/rules/CombatRules.asset";
        /// <summary>Planar radius the player must cross inward for the fight to begin (the outermost authored inlay ring).</summary>
        public const float ThresholdRadius = 9f;
        public const string StoneMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_stone.mat";
        public const string WallMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_wall.mat";
        public const string InlayMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_inlay.mat";
        public const string ArchMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_arch.mat";
        public const string BellMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_bell.mat";
        public const string WaxMaterialPath = MorrowfangIds.ArenaMaterialFolder + "/m_courtyard_wax.mat";

        /// <summary>A5 §1.5 / LabSceneBuilder precedent: authored albedo predicts a lit read, and the floor is the darkest surface.</summary>
        private static readonly Color StoneBase = MorrowfangEditorPaths.Hex(0x4C, 0x49, 0x44);   // Y ≈ 0.076
        private static readonly Color WallBase = MorrowfangEditorPaths.Hex(0x6B, 0x66, 0x5E);    // Y ≈ 0.146
        private static readonly Color InlayBase = MorrowfangEditorPaths.Hex(0x8A, 0x6F, 0x3E);   // old brass inlay, dimmer than the collar
        private static readonly Color ArchBase = MorrowfangEditorPaths.Hex(0x77, 0x71, 0x67);
        private static readonly Color BellBase = MorrowfangEditorPaths.Hex(0xA8, 0x86, 0x4A);    // the silent bell: brass, unlit
        private static readonly Color WaxBase = MorrowfangEditorPaths.Hex(0xC9, 0xB5, 0x8F);     // A5 wax band Y 0.35-0.50

        public const float WallHeight = 1.05f;          // low: it reads as a boundary, never as a wall you fight against
        public const float WallThickness = 0.55f;
        public const int WallSegments = 28;
        public const float WallGapFraction = 0.22f;     // "broken" cloister: roughly a fifth of the ring is missing
        public const float EdgeInset = 1.6f;

        // ---- camera collision (D-024a / E1 §2). Counted by E1 against the scene file: this arena had ZERO colliders
        // on the CameraCollision layer, so `collision = true` on every combat profile was a no-op in the only real
        // fight in the game. E1's `courtyard_02_entrance_lookup.png` is what that costs: at the look-up limit the
        // camera ends up at z = -15.1 against a 12.5 m wall ring - 2.6 m OUTSIDE the arena, 84% sky, looking back in
        // through a wall - and the occlusion probe reads `clear`, correctly, because there was nothing to hit.
        //
        // The proxy ring is CLOSED, unlike the visible wall, which is broken across 22% of its ring by design
        // (§16.3). A gap the player can see through is a gap the camera would fall out of, and at 1.05 m there is
        // nothing to fall out THROUGH. The proxy is also 5.8 m tall where the wall is 1.05 m, because the combat
        // camera reaches 4.94 m at the look-down limit and a proxy shorter than the camera is a proxy the camera
        // rides over (E1: "a 2.4 m proxy on a 4 m wall lets the camera ride over the top of the proxy").
        /// <summary>Radius of the camera proxy ring: just outside the player barrier, so the camera can reach the wall.</summary>
        public const float CameraWallRadius = MorrowfangTuning.ArenaRadius + 0.55f;
        /// <summary>Top of the proxy ring. Camera maximum in combat is 4.94 m (E1); 5.8 m clears it with margin.</summary>
        public const float CameraWallTop = 5.8f;
        /// <summary>Bottom of the proxy ring, below the floor: a 0.25 m spherecast must not pass underneath.</summary>
        public const float CameraWallBottom = -0.6f;

        // ---- D-016 lighting rig. See BuildLighting for why this arena did not have one.
        /// <summary>Bearing the key light comes FROM, degrees. The sky's horizon glow is authored to the same bearing.</summary>
        public const float SunBearingDegrees = 25f;

        // ---- WAVE H (H5). The ONE number this lane changes in a lighting rig it is otherwise forbidden to touch.
        //
        // The rig is good and stays: key 1.15 warm at 46 deg, cool fill 0.46, cool rim 0.32, flat ambient
        // (0.272, 0.274, 0.292) at 7.5 % of floor irradiance, key:fill 4.50:1. None of that moves. What moves is the
        // CAST SHADOW, which at shadowStrength 0.62 was a 2.02:1 step on the floor — shallower than the 2.5:1 floor
        // of RESEARCH_atmosphere §3.3's recommended 2.5:1-to-4:1 band, and the single largest reason a room with a
        // real key light still photographs flat.
        //
        // The arithmetic, against H-A2's measured irradiance (floor lit 0.817 = key 0.665 + fill 0.043 + rim 0.048 +
        // ambient 0.061; a shadowed pixel keeps everything except (1 - strength) of the key):
        //     0.62  ->  0.405   2.02 : 1   (what shipped)
        //     0.75  ->  0.318   2.57 : 1   (RESEARCH §1.2's recommendation, bottom of its own band)
        //     0.82  ->  0.272   3.01 : 1   (here)
        //     1.00  ->  0.152   5.37 : 1   (refused)
        // 1.0 is refused for the reason RESEARCH §3.3 writes the whole section about, and the reason D-016's own
        // amendment exists: a shadow term that multiplies to zero is how "dark" becomes "black", which is the exact
        // bug Wave E chased. At 0.82 a shadowed floor pixel still receives 18 % of the key plus all of the fill, rim
        // and ambient — it is a dimmer version of the lit surface, with its albedo hue intact, and it stays inside
        // D-016's dark-floor band (Y <= 0.16) rather than falling out of the bottom of it.
        /// <summary>Key-light shadow strength. 3.01:1 on the floor; deliberately not 1.0 (that is 5.37:1 and reads black).</summary>
        public const float KeyShadowStrength = 0.82f;

        /// <summary>
        /// Post-processing AA on the arena camera. Deliberately SMAA and not "turn MSAA on and call it done".
        /// <para>
        /// MSAA cannot touch the thing in this frame that is actually aliased. D-016's outline is a FULL-SCREEN
        /// depth/normal edge pass injected after opaques (PC_Renderer.asset, 1.4 px fixed at 1080p) — it is drawn
        /// into a resolved single-sample target, so no amount of MSAA antialiases it, and MSAA alone would leave
        /// smooth geometry carrying a hard-edged line. SMAA runs at the end of the post chain and catches both.
        /// </para>
        /// <para>
        /// DS3's own AA is an FXAA on/off toggle and no AA pass appeared in the frame capture at all
        /// (RESEARCH §9). SMAA is the modern equivalent of that budget: one pass, no temporal history, no ghosting on
        /// a boss that teleports at a phase transition.
        /// </para>
        /// </summary>
        public const AntialiasingMode ArenaAntialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        [ContentGenerator(310, Name = "MorrowfangArenaScene")]
        public static void Generate(ContentContext ctx)
        {
            GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MorrowfangIds.PrefabPath);
            if (bossPrefab == null)
            {
                ctx.Error("MorrowfangArenaScene: boss prefab missing at " + MorrowfangIds.PrefabPath + " (MorrowfangPrefab runs first at order 210)");
                return;
            }
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Art/Arenas");
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.ArenaMaterialFolder);
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Scenes/Bosses");

            Shader lit = MorrowfangEditorPaths.LitShader(ctx, "MorrowfangArenaScene");
            if (lit == null) { ctx.Error("MorrowfangArenaScene: no URP Lit / Standard shader; refusing to build an arena on default materials (§28.2 gate)"); return; }
            Material stone = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, StoneMaterialPath, StoneBase, 0f, 0.18f, Color.black, false);
            Material wall = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, WallMaterialPath, WallBase, 0f, 0.22f, Color.black, false);
            Material inlay = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, InlayMaterialPath, InlayBase, 0.60f, 0.42f, Color.black, false);
            Material arch = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, ArchMaterialPath, ArchBase, 0f, 0.24f, Color.black, false);
            Material bell = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, BellMaterialPath, BellBase, 0.80f, 0.50f, Color.black, false);
            Material wax = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, WaxMaterialPath, WaxBase, 0f, 0.45f, Color.black, false);
            if (stone == null || wall == null || inlay == null || arch == null || bell == null || wax == null)
            {
                ctx.Error("MorrowfangArenaScene: authored arena materials could not be created");
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!scene.IsValid()) { ctx.Error("MorrowfangArenaScene: could not create a scene"); return; }

            GameObject arenaRootGo = new GameObject("MorrowfangArena");
            MorrowfangArenaRoot arenaRoot = arenaRootGo.AddComponent<MorrowfangArenaRoot>();
            MorrowfangAnchors anchors = arenaRootGo.AddComponent<MorrowfangAnchors>();

            GameObject geometry = new GameObject("Courtyard");
            BuildFloor(geometry.transform, stone, inlay, ctx);
            BuildPerimeter(geometry.transform, wall, wax, ctx);
            GameObject bellCrack = BuildBellArch(geometry.transform, arch, bell);
            Light phaseFill, coolFill;
            BuildLighting(ctx, geometry.transform, out phaseFill, out coolFill);

            GameObject anchorRoot = new GameObject("Anchors");
            Transform entrance = Anchor(anchorRoot.transform, MorrowfangIds.AnchorEntranceSouth, new Vector3(0f, 0f, -(MorrowfangTuning.ArenaRadius - EdgeInset)));
            Transform archAnchor = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBellArchNorth, new Vector3(0f, 0f, MorrowfangTuning.ArenaRadius - EdgeInset));
            Transform intro = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBossIntro, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[2]));
            Transform practiceBoss = Anchor(anchorRoot.transform, MorrowfangIds.AnchorBossPractice, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[0]));
            Transform practicePlayer = Anchor(anchorRoot.transform, MorrowfangIds.AnchorPlayerPractice, new Vector3(0f, 0f, -1.4f));
            Transform death = Anchor(anchorRoot.transform, MorrowfangIds.AnchorDeathStaging, new Vector3(0f, 0f, MorrowfangTuning.FloorInlayRingRadii[1]));
            anchors.AuthorSerializedReferences(Vector3.zero, MorrowfangTuning.ArenaRadius, EdgeInset, entrance, archAnchor, intro, practiceBoss, practicePlayer, death);

            // The boss faces the entrance from its intro staging point (§11.7 "boss intro staging point").
            GameObject boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            if (boss == null) { ctx.Error("MorrowfangArenaScene: could not instantiate " + MorrowfangIds.PrefabPath); return; }
            boss.name = "Morrowfang";
            boss.transform.position = intro.position;
            boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            BossEncounter encounter = boss.GetComponent<BossEncounter>();
            // false: the shipped arena NEVER starts the fight on bind. ArenaSceneRoot begins it at the threshold.
            arenaRoot.AuthorSerializedReferences(encounter, boss.GetComponent<MorrowfangDriver>(), anchors, false);
            Transform bossLock = boss.transform.Find("LockOn");
            if (bossLock == null)
            {
                ctx.Warn("MorrowfangArenaScene: the boss prefab has no LockOn child; the camera frames the boss root instead");
                bossLock = boss.transform;
            }

            // ---------------------------------------------------------------- the run (D-1)
            // Everything below this line is what the arena was missing. The order mirrors HubSceneGenerator: prefabs by
            // path with warn-not-fail, then the kernel host, then the presentation stack, then the composition root.
            int missingPrefabs = 0;
            CameraRigRoot cameraRig;
            BuildCamera(ctx, out cameraRig);
            UnityCamera mainCamera = cameraRig != null ? cameraRig.OutputCamera : null;
            if (mainCamera != null)
            {
                UniversalAdditionalCameraData camData = mainCamera.GetUniversalAdditionalCameraData();
                if (camData != null)
                {
                    camData.renderPostProcessing = true;
                    // WAVE H (H5). The arena shipped with m_Antialiasing: 0 and m_Dithering: 0 on this camera.
                    // Dithering is the cheaper of the two and the one nobody lists: this room's sky is a large smooth
                    // three-stop gradient, which is the textbook case for 8-bit banding, and a fog that now covers the
                    // far half of the frame is a second one. Dithering costs a noise fetch and removes both.
                    camData.antialiasing = ArenaAntialiasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                    camData.dithering = true;
                }
            }

            CombatRulesDefinition combatRules = AssetDatabase.LoadAssetAtPath<CombatRulesDefinition>(RulesPath);
            if (combatRules == null) ctx.Warn("MorrowfangArenaScene: " + RulesPath + " missing (WeaponData generator has not run); the CombatWorld stays without rules");

            Vector3 spawn = entrance.position;
            GameObject playerGo = InstantiatePrefabAt(ctx, scene, PlayerPrefabPath, "player", spawn, 0f, ref missingPrefabs);
            PlayerController playerController = playerGo != null ? playerGo.GetComponent<PlayerController>() : null;
            if (playerGo != null && playerController == null) ctx.Warn("MorrowfangArenaScene: the player prefab has no PlayerController on its root");

            GameObject inputGo = InstantiatePrefabAt(ctx, scene, InputRig.PrefabPath, "input rig", Vector3.zero, 0f, ref missingPrefabs);
            InputRig inputRig = inputGo != null ? inputGo.GetComponent<InputRig>() : null;

            GameObject combatGo = new GameObject("Combat");
            CombatWorld world = combatGo.AddComponent<CombatWorld>();
            if (combatRules != null) SetObjectReference(world, "rules", combatRules);

            GameObject presentationGo = new GameObject("Presentation");
            PresentationContext presentation = presentationGo.AddComponent<PresentationContext>();
            presentation.Configure(null, null, encounter, encounter, null, mainCamera, MorrowfangIds.DisplayName);
            AudioRouter router = presentationGo.AddComponent<AudioRouter>();
            AudioCueLibrary audioLib = AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath);
            if (audioLib != null) router.SetLibrary(audioLib);
            else ctx.Warn("MorrowfangArenaScene: " + PresentationEditorPaths.AudioLibraryPath + " missing (AudioCueLibrary generator); the arena is silent");
            if (mainCamera != null) router.SetListener(mainCamera.transform);
            CombatAudioBinder audioBinder = presentationGo.AddComponent<CombatAudioBinder>();
            audioBinder.Bind(presentation, router);

            GameObject hudGo = InstantiatePrefabAt(ctx, scene, PresentationEditorPaths.HudPrefabPath, "HUD", Vector3.zero, 0f, ref missingPrefabs);
            HudView hud = null;
            AccessibilityService accessibility = null;
            if (hudGo != null)
            {
                hud = hudGo.GetComponent<HudView>();
                accessibility = hudGo.GetComponent<AccessibilityService>();
                if (hud != null) hud.SetContext(presentation);
                CaptionLine caption = hudGo.GetComponent<CaptionLine>();
                if (caption != null) caption.SetContext(presentation);
                PromptGlyphSlot prompt = hudGo.GetComponent<PromptGlyphSlot>();
                if (prompt != null) prompt.SetContext(presentation);
                if (hud == null) ctx.Warn("MorrowfangArenaScene: " + PresentationEditorPaths.HudPrefabPath + " has no HudView on its root");
            }
            if (accessibility == null) accessibility = presentationGo.AddComponent<AccessibilityService>();
            VfxPoolService vfxPools = presentationGo.AddComponent<VfxPoolService>();
            VfxLibrary vfxLib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(PresentationEditorPaths.VfxLibraryPath);
            if (vfxLib == null) ctx.Warn("MorrowfangArenaScene: " + PresentationEditorPaths.VfxLibraryPath + " missing (VfxPrefabs generator); no effects spawn in the arena");
            vfxPools.Bind(vfxLib, accessibility);
            CombatVfxBinder vfxBinder = presentationGo.AddComponent<CombatVfxBinder>();
            vfxBinder.Bind(presentation, vfxPools);

            // §16.6's phase-two beat, which until Wave H existed only as a comment on an inactive light. The amber
            // fill and the bell crack are passed as the references the generator itself authored, not looked up by
            // name at runtime, so a rename cannot silently unhook the beat the way it silently never hooked it.
            ArenaPhaseDressing phaseDressing = presentationGo.AddComponent<ArenaPhaseDressing>();
            phaseDressing.Bind(presentation, phaseFill, coolFill,
                bellCrack != null ? new GameObject[] { bellCrack } : new GameObject[0], MorrowfangIds.CombatantId);
            if (phaseFill == null || bellCrack == null)
                ctx.Warn("MorrowfangArenaScene: the phase-two amber fill or the bell crack is missing; §16.6's lighting change will not fire");

            // The boss body is moved by BossMotor, which is simulation state; nothing was copying it onto the transform,
            // so Morrowfang would have stood at its intro anchor for the whole fight while the sim walked away from it.
            SimPoseInterpolator bossPose = boss.GetComponent<SimPoseInterpolator>();
            if (bossPose == null) bossPose = boss.AddComponent<SimPoseInterpolator>();
            bossPose.Bind(presentation, encounter, boss.transform);

            // Wave F, F-1: the boss prefab now carries a TargetAnimationDriver and a rigged Animator, and the driver
            // needs the scene's PresentationContext to reach the event bus. Without this the hound is a rigged model
            // standing in its bind pose for the whole fight — which is a quieter version of the defect F-1 opened on.
            TargetAnimationDriver bossAnim = boss.GetComponent<TargetAnimationDriver>();
            if (bossAnim != null)
            {
                Animator bossAnimator = boss.GetComponentInChildren<Animator>(true);
                if (bossAnimator == null) ctx.Warn("MorrowfangArenaScene: the boss prefab has a TargetAnimationDriver and no Animator");
                bossAnim.Bind(presentation, bossAnimator);
                // The component lives on the PREFAB, so assigning its fields from script is a prefab-instance override,
                // and an override set from script is not recorded on save unless it is asked for. Without this line the
                // generator ran clean, the scene saved, and the boss shipped with a null PresentationContext — it would
                // have stood in its bind pose for the whole fight. Caught by reading the saved scene's m_Modifications,
                // which is why the check below exists rather than a comment saying "should work".
                PrefabUtility.RecordPrefabInstancePropertyModifications(bossAnim);
                bool bound = false;
                PropertyModification[] mods = PrefabUtility.GetPropertyModifications(boss);
                if (mods != null)
                    for (int i = 0; i < mods.Length; i++)
                        if (mods[i].propertyPath == "context" && mods[i].objectReference == presentation) bound = true;
                if (!bound) ctx.Error("MorrowfangArenaScene: the boss's TargetAnimationDriver context did not serialize as a prefab override; Morrowfang would not animate");
            }
            else
            {
                ctx.Warn("MorrowfangArenaScene: the boss prefab has no TargetAnimationDriver; Morrowfang will not animate "
                    + "(the rigged FBX was absent when MorrowfangPrefab ran)");
            }

            GameObject rootGo = new GameObject("ArenaRoot");
            ArenaSceneRoot sceneRoot = rootGo.AddComponent<ArenaSceneRoot>();
            sceneRoot.Configure(presentation, world, combatRules, playerController, playerGo != null ? playerGo.transform : null,
                inputRig, cameraRig, router, hud, arenaRoot, bossLock,
                spawn, 0f, 0f, ThresholdRadius);
            rootGo.transform.SetSiblingIndex(0);

            // §28.2 gate over the geometry THIS generator authored. The player, HUD, input and camera prefabs are other
            // generators' output and carry their own material gates; scanning them here would fail the arena for a
            // defect it cannot fix.
            int badMaterials = 0;
            int renderers = 0;
            GameObject[] authored = { geometry, boss, anchorRoot, arenaRootGo };
            for (int i = 0; i < authored.Length; i++)
            {
                if (authored[i] == null) continue;
                int r;
                badMaterials += MorrowfangEditorPaths.ReportDefaultMaterials(ctx, authored[i], "MorrowfangArenaScene", out r);
                renderers += r;
            }
            if (badMaterials > 0) return;

            if (!Save(ctx, scene, MorrowfangIds.ScenePath,
                "Courtyard of the First Toll (" + (MorrowfangTuning.ArenaRadius * 2f) + " m court, " + WallSegments + "-segment broken cloister, bell arch at north, inlay rings at 3/6/9 m, "
                + renderers + " renderers on 6 authored materials, closed camera-collision ring at " + CameraWallRadius + " m x " + CameraWallTop + " m, gradient sky + bell-city backdrop, "
                + (missingPrefabs == 0 ? "player/input/HUD/camera bound" : missingPrefabs + " prefab(s) missing")
                + ", ArenaSceneRoot wires the run, fight begins at " + ThresholdRadius + " m)"))
            {
                return;
            }
        }

        /// <summary>Instantiates a prefab into the scene by path. Warns and counts, never fails the generator (HubSceneGenerator precedent).</summary>
        private static GameObject InstantiatePrefabAt(ContentContext ctx, Scene scene, string path, string what, Vector3 position, float yaw, ref int missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                missing++;
                ctx.Warn("MorrowfangArenaScene: " + what + " prefab missing at " + path + "; the arena ships without it");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            if (inst == null)
            {
                missing++;
                ctx.Warn("MorrowfangArenaScene: could not instantiate " + path);
                return null;
            }
            inst.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return inst;
        }

        /// <summary>Assigns a private [SerializeField] object reference through SerializedObject (the generator never reaches into private fields by reflection).</summary>
        private static void SetObjectReference(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- floor

        private static void BuildFloor(Transform parent, Material stone, Material inlay, ContentContext ctx)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor_Stone";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(parent, false);
            floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(MorrowfangTuning.ArenaRadius * 2f, 0.05f, MorrowfangTuning.ArenaRadius * 2f);
            floor.GetComponent<Renderer>().sharedMaterial = stone;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

            // A flat collider so movement and the camera have a floor; hit truth never touches PhysX (D-006).
            GameObject plane = new GameObject("Floor_Collision");
            plane.transform.SetParent(parent, false);
            BoxCollider box = plane.AddComponent<BoxCollider>();
            box.size = new Vector3(MorrowfangTuning.ArenaRadius * 2.4f, 0.2f, MorrowfangTuning.ArenaRadius * 2.4f);
            box.center = new Vector3(0f, -0.1f, 0f);
            SetLayer(plane, LayerNames.ArenaSolid, ctx);

            // §16.3: cracked inlay rings give the player a distance reference. They are geometry, never a cue.
            //
            // D-024a CHANGES WHAT THEY ARE, and this lane deliberately did not re-author them. Under the retired 52
            // deg camera a 3/6/9 m ring was a DRAWN CIRCLE on a floor seen from above. At a 2.24 m eye it is a
            // horizon line on the ground, read against the boss's feet, and its projected height collapses: a 0.16 m
            // strip at the 9 m ring, 13 m from the camera, subtends 0.16 * sin(9.8 deg) / 13 = 2.1e-3 rad = 2.2 px at
            // 1080p, and 7.4 px at the 3 m ring. A 2 px line spanning the frame is legible - a floor marking at eye
            // level looks exactly like that - but the read is now carried entirely by CONTRAST rather than by width,
            // so the 0.02 m height does nothing any more (it is below the projection floor) and the inlay-to-stone
            // value step is the whole language. Measured on the authored albedos that step is Y 0.444 vs 0.287 =
            // 1.55:1, which clears the >= 1.5:1 the hub's own inlay rule asks for; what it MEASURES at, with the
            // inlay 60% metallic and therefore mostly specular, is a photograph's job and not a prediction's. The
            // reason the rings were absent from E1's stills is the outline pass overwriting the whole floor, not
            // these numbers.
            GameObject rings = new GameObject("FloorInlayRings");
            rings.transform.SetParent(parent, false);
            for (int i = 0; i < MorrowfangTuning.FloorInlayRingRadii.Length; i++)
            {
                float r = MorrowfangTuning.FloorInlayRingRadii[i];
                int segments = 36 + i * 12;
                // "cracked": every seventh segment is missing, so the ring reads as old stone rather than a drawn circle
                for (int s = 0; s < segments; s++)
                {
                    if (s % 7 == 3) continue;
                    float a = s * Mathf.PI * 2f / segments;
                    float arcLength = (Mathf.PI * 2f * r) / segments * 0.92f;
                    MorrowfangEditorPaths.AddPrimitive(rings.transform, "Inlay_" + r + "m_" + s, PrimitiveType.Cube,
                        new Vector3(Mathf.Sin(a) * r, 0.005f, Mathf.Cos(a) * r),
                        new Vector3(0.16f, 0.02f, arcLength),
                        Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), inlay);
                }
            }
            GameObjectUtility.SetStaticEditorFlags(rings, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        // ---------------------------------------------------------------- perimeter

        private static void BuildPerimeter(Transform parent, Material wall, Material wax, ContentContext ctx)
        {
            GameObject perimeter = new GameObject("Perimeter");
            perimeter.transform.SetParent(parent, false);

            float radius = MorrowfangTuning.ArenaRadius + WallThickness * 0.5f;
            for (int i = 0; i < WallSegments; i++)
            {
                // §16.3 "low BROKEN cloister wall": deterministic gaps, plus the south entrance.
                bool south = i == 0 || i == WallSegments - 1;
                bool gap = south || (i * 7 % 23) < WallSegments * WallGapFraction * 0.5f;
                if (gap) continue;
                float a = i * Mathf.PI * 2f / WallSegments;
                float segmentArc = (Mathf.PI * 2f * radius) / WallSegments * 0.94f;
                float height = WallHeight * (0.72f + 0.28f * Mathf.Abs(Mathf.Sin(i * 2.399f)));   // broken tops, never a even parapet
                GameObject w = MorrowfangEditorPaths.AddPrimitive(perimeter.transform, "Cloister_" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Sin(a) * radius, height * 0.5f, Mathf.Cos(a) * radius),
                    new Vector3(WallThickness, height, segmentArc),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), wall);
                BoxCollider col = w.AddComponent<BoxCollider>();
                col.size = Vector3.one;
                SetLayer(w, LayerNames.ArenaSolid, ctx);
                GameObjectUtility.SetStaticEditorFlags(w, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }

            // An unbroken invisible barrier at the arena radius so a wall stagger and a dodge into the wall behave the
            // same everywhere, including in the gaps the player can see through (§15.10 arena-edge matrix).
            GameObject barrier = new GameObject("ArenaBarrier");
            barrier.transform.SetParent(perimeter.transform, false);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI * 2f / 24;
                GameObject b = new GameObject("Barrier_" + i);
                b.transform.SetParent(barrier.transform, false);
                b.transform.localPosition = new Vector3(Mathf.Sin(a) * (MorrowfangTuning.ArenaRadius + 0.3f), 1.2f, Mathf.Cos(a) * (MorrowfangTuning.ArenaRadius + 0.3f));
                b.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                BoxCollider col = b.AddComponent<BoxCollider>();
                col.size = new Vector3(0.6f, 2.4f, (Mathf.PI * 2f * MorrowfangTuning.ArenaRadius) / 24 * 1.08f);
                SetLayer(b, LayerNames.ArenaSolid, ctx);
            }

            // ---- camera collision (D-024a). Invisible, collider-only, on its own layer: a GameObject has one layer
            // and the visible wall has to stay on ArenaSolid for movement and the resolver's wall linecast, so the
            // camera gets its own closed duplicate of the perimeter. Segments overlap by 12% of an arc so no seam is
            // narrower than the deoccluder's 0.25 m spherecast radius, which would be a seam the cast cannot find and
            // the 0.08 m near plane can still render through.
            GameObject cameraRing = new GameObject("CameraBlockers");
            cameraRing.transform.SetParent(perimeter.transform, false);
            if (LayerMask.NameToLayer(LayerNames.CameraCollision) < 0)
                ctx.Warn("MorrowfangArenaScene: layer " + LayerNames.CameraCollision + " is not defined in TagManager; the arena deoccluder collides with nothing and the camera can still stand outside the court");
            float proxyHeight = CameraWallTop - CameraWallBottom;
            float proxyArc = (Mathf.PI * 2f * CameraWallRadius) / WallSegments * 1.12f;
            for (int i = 0; i < WallSegments; i++)
            {
                float a = i * Mathf.PI * 2f / WallSegments;
                CameraBlocker(cameraRing.transform, "CameraWall_" + i.ToString("00"),
                    new Vector3(Mathf.Sin(a) * CameraWallRadius, CameraWallBottom + proxyHeight * 0.5f, Mathf.Cos(a) * CameraWallRadius),
                    new Vector3(WallThickness + 0.5f, proxyHeight, proxyArc),
                    a * Mathf.Rad2Deg, ctx);
            }
            // The bell arch is the one thing standing at the edge of the court that the camera can be pushed inside
            // of: its posts are 0.55 m square at 1.6 m either side of north, and the camera passes between them if the
            // player fights at the north rim. One closed box over the whole assembly, not three.
            CameraBlocker(cameraRing.transform, "CameraArch_North",
                new Vector3(0f, CameraWallBottom + proxyHeight * 0.5f, MorrowfangTuning.ArenaRadius + 0.9f),
                new Vector3(4.4f, proxyHeight, 1.2f), 0f, ctx);

            // §16.3: shallow wax channels around the edge, nonhazardous. They sit BELOW the floor plane so nothing snags.
            GameObject channels = new GameObject("WaxChannels");
            channels.transform.SetParent(parent, false);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48;
                float r = MorrowfangTuning.ArenaRadius - 0.55f;
                MorrowfangEditorPaths.AddPrimitive(channels.transform, "WaxChannel_" + i, PrimitiveType.Cube,
                    new Vector3(Mathf.Sin(a) * r, -0.015f, Mathf.Cos(a) * r),
                    new Vector3(0.7f, 0.03f, (Mathf.PI * 2f * r) / 48 * 0.9f),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), wax);
            }
            GameObjectUtility.SetStaticEditorFlags(channels, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// §16.3: one silent bell arch at visual north. §16.6 cracks it at the phase transition and the chain stays fixed
        /// in it, so the arch is authored with a named crack child that presentation can reveal; nothing here animates.
        /// </summary>
        private static GameObject BuildBellArch(Transform parent, Material arch, Material bell)
        {
            GameObject go = new GameObject("BellArch_North");
            go.transform.SetParent(parent, false);
            float z = MorrowfangTuning.ArenaRadius + 0.9f;
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Post_L", PrimitiveType.Cube, new Vector3(-1.6f, 2.3f, z), new Vector3(0.55f, 4.6f, 0.55f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Post_R", PrimitiveType.Cube, new Vector3(1.6f, 2.3f, z), new Vector3(0.55f, 4.6f, 0.55f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Arch_Lintel", PrimitiveType.Cube, new Vector3(0f, 4.75f, z), new Vector3(4.0f, 0.60f, 0.62f), Quaternion.identity, arch);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Silent", PrimitiveType.Capsule, new Vector3(0f, 3.55f, z), new Vector3(1.35f, 0.85f, 1.35f), Quaternion.identity, bell);
            MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Yoke", PrimitiveType.Cube, new Vector3(0f, 4.35f, z), new Vector3(0.30f, 0.36f, 0.30f), Quaternion.identity, arch);
            // Revealed by presentation at the phase transition (§16.6 "the bell-collar strikes the silent hanging bell; both crack").
            GameObject crack = MorrowfangEditorPaths.AddPrimitive(go.transform, "Bell_Crack_Phase2", PrimitiveType.Cube, new Vector3(0.34f, 3.55f, z - 0.62f), new Vector3(0.09f, 0.90f, 0.10f), Quaternion.Euler(0f, 0f, -12f), bell);
            crack.SetActive(false);
            MorrowfangEditorPaths.Empty(go.transform, "ChainAnchor_Phase2", new Vector3(0f, 2.95f, z - 0.5f));
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
            // Returned rather than found by name later: ArenaPhaseDressing is what finally makes the comment above
            // true, and a generator that hands the reference over cannot drift from the object it authored.
            return crack;
        }

        /// <summary>
        /// The D-016 rig, which this arena did not have, plus the sky (R-043).
        /// <para>
        /// WHAT WAS ACTUALLY WRONG, measured rather than assumed. The Hub and the Combat Lab each author three
        /// directional lights (warm key / cool fill / cool rim) and an explicit <c>AmbientMode.Flat</c> colour. This
        /// arena authored ONE key and never touched <c>RenderSettings</c> at all, so it shipped on
        /// <c>AmbientMode.Skybox</c> with <c>m_Sun: {fileID: 0}</c> and an <c>m_LightingDataAsset</c> pointing at the
        /// built-in default: its ambient term was an un-authored probe of Unity's stock noon skybox. It is the only
        /// lighting input in the game that nothing in this repository chose.
        /// </para>
        /// <para>
        /// Under the retired 52-degree camera that was survivable, because what you mostly saw was the FLOOR, and the
        /// floor is the best-lit surface in the room: the key's direction is (-0.294, -0.719, -0.629), so a floor
        /// normal takes N.L = 0.72. At a 2.24 m eye you mostly see VERTICAL faces, and the ones the camera sees are
        /// the ones facing back toward it - which, under a single key from bearing 25 deg, take N.L = 0. Every
        /// south-facing surface in the Courtyard was lit by ambient alone.
        /// </para>
        /// <para>
        /// The fill and the rim are deliberately LOW (12 and 10 degrees of elevation). A fill high enough to model a
        /// wall well also lands on the floor, and D-016 puts floors in a dark band (Y &lt;= 0.16) the floor is already
        /// close to. At these elevations the two together add 0.15 to the floor's 0.83 of key irradiance (+18%) while
        /// adding 0.44 and 0.36 to the south- and west-facing walls, which previously had nothing.
        /// </para>
        /// <para>
        /// This is NOT a lift to make the black floor go away. The black floor was the outline pass writing its own
        /// colour over the whole grazing floor (Art/VFX/Shaders/Outline.shader). This is the separate, real defect
        /// E1's stills also contain, and it is fixed by authoring light, not by raising exposure.
        /// </para>
        /// </summary>
        private static void BuildLighting(ContentContext ctx, Transform geometry, out Light phaseFill, out Light coolFill)
        {
            GameObject lighting = new GameObject("Lighting");

            GameObject keyGo = new GameObject("KeyLight");
            keyGo.transform.SetParent(lighting.transform, false);
            Light key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = MorrowfangEditorPaths.Hex(0xFF, 0xE4, 0xBC);   // low sun through a cloister
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = KeyShadowStrength;
            keyGo.transform.rotation = Quaternion.Euler(46f, SunBearingDegrees + 180f, 0f);

            // Cool fill from the sun's opposite bearing, low: it lights exactly the faces the key cannot reach, which
            // at this camera height is most of what is on screen. Same hue as the Hub and Lab rigs (D-016 family).
            GameObject fillGo = new GameObject("FillLight");
            fillGo.transform.SetParent(lighting.transform, false);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = MorrowfangEditorPaths.Hex(0x9D, 0xB4, 0xD6);
            fill.intensity = 0.46f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(12f, SunBearingDegrees, 0f);

            // Rim across the court, lower still: a separating edge on the boss's flank without touching the floor.
            GameObject rimGo = new GameObject("RimLight");
            rimGo.transform.SetParent(lighting.transform, false);
            Light rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = MorrowfangEditorPaths.Hex(0xE8, 0xF0, 0xFF);
            rim.intensity = 0.32f;
            rim.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(10f, SunBearingDegrees + 90f, 0f);

            GameObject phaseGo = new GameObject("FillLight_Phase2");
            phaseGo.transform.SetParent(lighting.transform, false);
            Light phase = phaseGo.AddComponent<Light>();
            phase.type = LightType.Directional;
            phase.color = MorrowfangEditorPaths.Hex(0xC8, 0x8E, 0x3A);   // §16.6: amber spills through the collar fracture
            phase.intensity = 0.55f;
            phase.shadows = LightShadows.None;
            phaseGo.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            // Still authored inactive, but no longer a promise: ArenaPhaseDressing (Presentation) is wired to this
            // exact Light by the caller, ramps it up at PhaseTransitionStarted(phase >= 2) while ramping the cool
            // fill down, and puts both back at ResetEncounter. Wave H, H5.
            phaseGo.SetActive(false);
            phaseFill = phase;
            coolFill = fill;

            RenderSettings.sun = key;
            ctx.Add(MorrowfangIds.ScenePath,
                "lighting: D-016 rig - warm key at 46 deg from bearing " + SunBearingDegrees +
                " (soft shadows, strength " + KeyShadowStrength + " = 3.01:1 on the floor, was 0.62 = 2.02:1), cool fill at 12 deg opposite, " +
                "cool rim at 10 deg across, plus the amber Phase Two fill (§16.6 'changes lighting') now driven by ArenaPhaseDressing.");

            // R-043: the sky, and the dead bell-city the court stands above. See SkyGenerator for the whole argument.
            // ApplySky also turns the room's distance fog on (Wave H): it was writing RenderSettings.fog = false.
            SkyGenerator.ApplySky(ctx, "MorrowfangArenaScene", SkyRoom.Courtyard, ArenaAmbient, SunBearingDegrees);
            SkyGenerator.BuildBackdrop(ctx, "MorrowfangArenaScene", geometry, SkyRoom.Courtyard);
            BuildPostProcess(ctx, lighting.transform);
        }

        /// <summary>
        /// The arena's global <see cref="Volume"/>. It had none — the only playable room in the game without one
        /// (H-A2 grepped `sharedProfile` across Assets and found Hub, CombatLab and CaptureStage), so the only real
        /// fight was graded by whatever the pipeline's defaults happened to hold. AtmosphereGenerator (order 215)
        /// authors the profile; this puts it in the room.
        /// </summary>
        private static void BuildPostProcess(ContentContext ctx, Transform parent)
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(AtmosphereGenerator.CourtyardProfilePath);
            if (profile == null)
            {
                ctx.Warn("MorrowfangArenaScene: " + AtmosphereGenerator.CourtyardProfilePath +
                    " missing (Atmosphere generator runs at order 215); the arena ships on the pipeline defaults again");
                return;
            }
            GameObject post = new GameObject("PostProcess");
            post.transform.SetParent(parent, false);
            Volume volume = post.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            ctx.Add(MorrowfangIds.ScenePath, "post: global Volume on " + AtmosphereGenerator.CourtyardProfilePath +
                " (the arena had no Volume at all); camera AA " + ArenaAntialiasing + ", dithering on");
        }

        /// <summary>
        /// Flat ambient for the Courtyard. Between the Combat Lab's (0.26, 0.27, 0.30) and the Hub's
        /// (0.28, 0.29, 0.33), and very slightly cool so the brass and amber read warm against it. It replaces an
        /// ambient probe nothing authored; the number to beat was measured off E1's `courtyard_01` still, where a
        /// south-facing wall took N.L = 0 from the key and still rendered at sRGB 108 (linear 0.145) against an
        /// albedo of 0.42 - i.e. Unity's stock skybox was supplying about 0.35 of ambient all by itself.
        /// </summary>
        private static readonly Color ArenaAmbient = new Color(0.272f, 0.274f, 0.292f, 1f);

        // ---------------------------------------------------------------- camera

        /// <summary>
        /// Instantiates the shared camera rig. It used to ALSO write §16.3's 15.5-18.5 m zoom band onto four combat
        /// profiles as a scene-local prefab override; D-024a deleted that band, and this lane deleted the code.
        /// <para>
        /// Why the whole band and not a re-tuned one, which is E1's recommendation and this lane agrees with it: the
        /// new envelope's zoom is 2-8 m, so 15.5/18.5 is simply rejected by <c>CameraModeProfile.IsWithinSpec</c> and
        /// the generator logged a warning on every regenerate. More to the point, every combat mode now has
        /// <c>allowZoom = false</c> - O-D1 settled that a fight has no dolly - so a per-boss dolly range is a
        /// mechanism with nothing left to configure. Keeping it inside 2-8 m would have preserved a number that
        /// nothing reads.
        /// </para>
        /// <para>
        /// The shipped scene also carried one stale override (<c>profiles.Array.data[4].zoomMax = 18.5</c> on
        /// HardLockCombat) which the runtime now detects and loudly resets. Regenerating the scene with this method is
        /// what removes it, which is why this is a code deletion and a scene regenerate rather than a scene edit.
        /// </para>
        /// <para>
        /// The prefab-safety check survives the deletion: this method still proves
        /// <c>Prefabs/Camera/CameraRig.prefab</c> did not move while the arena was authored, because instantiating a
        /// prefab is itself capable of dirtying it and SHARED_CONTRACTS §7 makes that a hard error.
        /// </para>
        /// </summary>
        private static void BuildCamera(ContentContext ctx, out CameraRigRoot root)
        {
            root = null;
            GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CameraRigRoot.PrefabPath);
            if (rigPrefab == null)
            {
                ctx.Warn("MorrowfangArenaScene: camera rig prefab missing at " + CameraRigRoot.PrefabPath + " (CameraRigGenerator runs at order 200); the arena ships without a camera");
                return;
            }
            string prefabFull = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? "", CameraRigRoot.PrefabPath.Replace('/', Path.DirectorySeparatorChar));
            string prefabBefore = File.Exists(prefabFull) ? File.ReadAllText(prefabFull) : null;

            GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            if (rig == null) { ctx.Warn("MorrowfangArenaScene: could not instantiate the camera rig"); return; }
            rig.transform.position = Vector3.zero;
            root = rig.GetComponent<CameraRigRoot>();

            AssetDatabase.SaveAssets();
            string prefabAfter = File.Exists(prefabFull) ? File.ReadAllText(prefabFull) : null;
            if (prefabBefore != null && prefabAfter != null && !string.Equals(prefabBefore, prefabAfter, System.StringComparison.Ordinal))
                ctx.Error("MorrowfangArenaScene: " + CameraRigRoot.PrefabPath + " changed while authoring the arena; the arena must never write to the shared rig (SHARED_CONTRACTS §7)");
        }

        // ---------------------------------------------------------------- helpers

        private static Transform Anchor(Transform parent, string id, Vector3 position)
        {
            GameObject go = new GameObject("anchor_" + id.Replace('.', '_'));
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.transform;
        }

        /// <summary>One invisible box on the CameraCollision layer. No renderer, no shadow, no movement effect.</summary>
        private static void CameraBlocker(Transform parent, string name, Vector3 localPosition, Vector3 size, float yaw, ContentContext ctx)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            SetLayer(go, LayerNames.CameraCollision, ctx);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.OccludeeStatic);
        }

        private static void SetLayer(GameObject go, string layerName, ContentContext ctx)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                ctx.Warn("MorrowfangArenaScene: layer '" + layerName + "' is not defined in ProjectSettings; '" + go.name + "' stays on Default");
                return;
            }
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i).gameObject, layerName, ctx);
        }

        private static bool Save(ContentContext ctx, Scene scene, string assetPath, string what)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error("MorrowfangArenaScene: SaveScene returned false for " + assetPath);
                return false;
            }
            string full = Path.Combine(Application.dataPath, assetPath.Substring("Assets/".Length).Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(full))
            {
                ctx.Error("MorrowfangArenaScene: scene saved but " + full + " does not exist");
                return false;
            }
            ctx.Add(assetPath, what);
            return true;
        }
    }
}
