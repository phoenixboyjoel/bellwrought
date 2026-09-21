// Bellwrought.Hub.Editor — [ContentGenerator(300)]: builds Assets/Bellwrought/Scenes/Hub.unity, The Unrung Cloister
// (spec §14). D-017: the scene is code, never hand-authored, and CloisterLayout is the only source of its geometry.
// Unlike the Combat Lab's builder this generator carries no defineConstraints: the hub is in the ReleaseWin64 scene
// list (SHARED_CONTRACTS §9), so it must be regenerable in every profile.
//
// What it builds: a 28 m floor disc with laid-stone inlays, a colonnade of twelve columns under an architrave, a
// perimeter wall with six doorways, the six Warden Doors (state-driven materials), the Silent Bell with six hidden
// fragments, the Three Reliquaries, the real Practice Effigy prefab, the rehearsal arch into the Combat Lab, the Echo
// Ledger, the Vow Table, the settings alcove, the Return plinth, a carved inscription in front of every station, the
// D-016 lighting rig, the presentation stack, and HubSceneRoot to bind it all to the Bootstrap driver at runtime.
// Prefabs it does not own (player, effigy, input rig, camera rig) are instantiated by path with warn-not-fail.
// It refuses to save if any renderer it created is on a package/built-in material (§28.2).
using System.Collections.Generic;
using System.IO;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Editor;
using Bellwrought.Input;
using Bellwrought.Player;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Bellwrought.Hub.Editor
{
    using Camera = UnityEngine.Camera;
    using CameraRigRoot = Bellwrought.Camera.CameraRigRoot;

    public static class HubSceneGenerator
    {
        public const string Label = "HubScene";
        public const string PlayerPrefabPath = "Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab";
        public const string EffigyPrefabPath = "Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab";
        public const string RulesPath = "Assets/Bellwrought/Data/Weapons/rules/CombatRules.asset";

        private const int WallSegments = 36;      // 10° each; the six door bays are the segments centred on a door angle
        private const int ColumnCount = 12;
        /// <summary>
        /// Half a column spacing, so the colonnade lands at 15/45/75... The doors are at 30/90/150... and the inner
        /// stations at 0/60/120...: without this offset a column stood dead centre in front of every Warden Door,
        /// splitting the leaf and hiding its inscription. The preview render is what caught it.
        /// </summary>
        private const float ColumnAngleOffset = 15f;

        // ---- camera collision (D-024a / E1 §2). Two things were measured for a 19 m arm and do not survive a 4.5 m
        // one. First, HEIGHT: every proxy was as tall as the thing it stood for (a 3.6 m wall, a 4.8 m door), and the
        // hub camera reaches 6.87 m dollied out at the look-down limit, so it simply rides over the top of the proxy
        // and out through the geometry. Second, the COLONNADE, which was deliberately excluded with correct reasoning
        // for a camera that never entered the ring: "its columns are 0.68 m across at 12.6 m and the ray crosses one
        // for a fraction of a second". A 4.5 m camera stands INSIDE the 12.6 m ring whenever the player is near a
        // wall, which is most of the time they are walking to a Warden Door, so the column is not a sliver on the ray
        // any more - it is between the camera and the player at point-blank range.
        /// <summary>Top of every camera proxy. The hub camera's maximum is 6.87 m (E1); 7.3 m clears it with margin.</summary>
        private const float CameraProxyTop = 7.3f;
        /// <summary>Bottom of every camera proxy, below the floor: a 0.25 m spherecast must not pass underneath.</summary>
        private const float CameraProxyBottom = -0.6f;
        private const float CameraProxyHeight = CameraProxyTop - CameraProxyBottom;
        private static float CameraProxyCentreY { get { return CameraProxyBottom + CameraProxyHeight * 0.5f; } }

        private sealed class Build
        {
            public HubMaterials Mat;
            public TMP_FontAsset DisplayFont;
            public TMP_FontAsset BodyFont;
            public readonly List<HubStation> Stations = new List<HubStation>();
            public readonly List<Renderer> Authored = new List<Renderer>();
            public int MissingPrefabs;
            public int MissingFonts;
            /// <summary>The rig's rendering camera, handed to every inscription so it never depends on Camera.main.</summary>
            public Transform FacingCamera;
        }

        [ContentGenerator(300, Name = "HubScene")]
        public static void Generate(ContentContext ctx)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!scene.IsValid()) { ctx.Error(Label + ": could not create an empty scene"); return; }

            Build b = new Build();
            b.Mat = HubPalette.Build(ctx, Label);
            if (!b.Mat.Complete)
            {
                ctx.Error(Label + ": the authored hub materials could not be created (URP shaders missing?); the scene is not saved");
                return;
            }
            b.DisplayFont = PresentationEditorPaths.DisplayFont();
            b.BodyFont = PresentationEditorPaths.BodyFont();
            if (b.DisplayFont == null || b.BodyFont == null)
            {
                b.DisplayFont = b.DisplayFont ?? PresentationEditorPaths.TmpFont();
                b.BodyFont = b.BodyFont ?? PresentationEditorPaths.TmpFont();
                b.MissingFonts++;
                ctx.Warn(Label + ": the D-015 font assets are missing (FontAssetGenerator has not run); inscriptions fall back to the TMP default face");
            }

            BuildCloister(ctx, b);
            BuildLighting(ctx, b);

            CombatRulesDefinition rules = AssetDatabase.LoadAssetAtPath<CombatRulesDefinition>(RulesPath);
            if (rules == null) ctx.Warn(Label + ": " + RulesPath + " missing (WeaponData generator has not run); the CombatWorld stays without rules");

            // ---- prefabs by path (warn, never fail)
            GameObject playerGo = InstantiatePrefab(ctx, scene, PlayerPrefabPath, "player", CloisterLayout.Spawn, CloisterLayout.SpawnYaw, ref b.MissingPrefabs);
            PlayerController player = playerGo != null ? playerGo.GetComponent<PlayerController>() : null;
            if (playerGo != null && player == null) ctx.Warn(Label + ": the player prefab has no PlayerController on its root");

            StationPlacement effigyPlace = CloisterLayout.First(StationKind.PracticeEffigy);
            float effigyYaw = effigyPlace.PropYaw;
            GameObject effigyGo = InstantiatePrefab(ctx, scene, EffigyPrefabPath, "practice effigy", effigyPlace.Prop, effigyYaw, ref b.MissingPrefabs);
            PracticeEffigy effigy = effigyGo != null ? effigyGo.GetComponent<PracticeEffigy>() : null;
            Transform effigyLock = effigyGo != null ? effigyGo.transform.Find("LockOn") : null;
            if (effigyGo != null && effigyLock == null) effigyLock = effigyGo.transform;

            GameObject inputGo = InstantiatePrefab(ctx, scene, InputRig.PrefabPath, "input rig", Vector3.zero, 0f, ref b.MissingPrefabs);
            InputRig inputRig = inputGo != null ? inputGo.GetComponent<InputRig>() : null;
            GameObject cameraGo = InstantiatePrefab(ctx, scene, CameraRigRoot.PrefabPath, "camera rig", Vector3.zero, 0f, ref b.MissingPrefabs);
            CameraRigRoot cameraRig = cameraGo != null ? cameraGo.GetComponent<CameraRigRoot>() : null;
            Camera mainCamera = cameraRig != null ? cameraRig.OutputCamera : null;
            if (mainCamera == null) mainCamera = FallbackCamera(ctx);
            UniversalAdditionalCameraData camData = mainCamera.GetUniversalAdditionalCameraData();
            if (camData != null) camData.renderPostProcessing = true;
            b.FacingCamera = mainCamera != null ? mainCamera.transform : null;

            // ---- combat kernel host (the effigy is a real target in the cloister, not scenery)
            GameObject combatGo = new GameObject("Combat");
            CombatWorld world = combatGo.AddComponent<CombatWorld>();
            if (rules != null) SetObjectReference(world, "rules", rules);

            // ---- presentation stack
            GameObject presentationGo = new GameObject("Presentation");
            PresentationContext context = presentationGo.AddComponent<PresentationContext>();
            context.Configure(null, null, null, null, null, mainCamera, "");
            AudioRouter router = presentationGo.AddComponent<AudioRouter>();
            AudioCueLibrary audioLib = AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(PresentationEditorPaths.AudioLibraryPath);
            if (audioLib != null) router.SetLibrary(audioLib);
            else ctx.Warn(Label + ": " + PresentationEditorPaths.AudioLibraryPath + " missing (AudioCueLibrary generator); the cloister is silent");
            if (mainCamera != null) router.SetListener(mainCamera.transform);
            CombatAudioBinder audioBinder = presentationGo.AddComponent<CombatAudioBinder>();
            audioBinder.Bind(context, router);

            // The cloister shipped with NO HUD, on the reasoning that it "reads from its own inscriptions". Wave D
            // retires that reasoning: D5's HubInteractor names the selected station through PromptGlyphSlot, and with no
            // HUD in the scene there is no slot, so the prompt is inert — which is exactly how the player came to press
            // the Return Plinth believing it was a Warden Door (D-1). The arena instantiates the same prefab the same way.
            GameObject hudGo = InstantiatePrefab(ctx, scene, PresentationEditorPaths.HudPrefabPath, "HUD", Vector3.zero, 0f, ref b.MissingPrefabs);
            AccessibilityService accessibility = hudGo != null ? hudGo.GetComponent<AccessibilityService>() : null;
            if (hudGo != null)
            {
                HudView hud = hudGo.GetComponent<HudView>();
                if (hud != null) hud.SetContext(context);
                else ctx.Warn(Label + ": " + PresentationEditorPaths.HudPrefabPath + " has no HudView on its root");
                CaptionLine caption = hudGo.GetComponent<CaptionLine>();
                if (caption != null) caption.SetContext(context);
                PromptGlyphSlot prompt = hudGo.GetComponent<PromptGlyphSlot>();
                if (prompt != null) prompt.SetContext(context);
                else ctx.Warn(Label + ": the HUD prefab carries no PromptGlyphSlot; station prompts stay silent in the cloister");
            }
            if (accessibility == null) accessibility = presentationGo.AddComponent<AccessibilityService>();
            VfxPoolService vfxPools = presentationGo.AddComponent<VfxPoolService>();
            VfxLibrary vfxLib = AssetDatabase.LoadAssetAtPath<VfxLibrary>(PresentationEditorPaths.VfxLibraryPath);
            if (vfxLib == null) ctx.Warn(Label + ": " + PresentationEditorPaths.VfxLibraryPath + " missing (VfxPrefabs generator); no effects spawn in the cloister");
            vfxPools.Bind(vfxLib, accessibility);
            CombatVfxBinder vfxBinder = presentationGo.AddComponent<CombatVfxBinder>();
            vfxBinder.Bind(context, vfxPools);

            // ---- hub services
            GameObject servicesGo = new GameObject("HubServices");
            HubProgressionService progression = servicesGo.AddComponent<HubProgressionService>();
            HubInteractor interactor = servicesGo.AddComponent<HubInteractor>();

            // ---- stations
            GameObject stationsGo = new GameObject("Stations");
            BuildSilentBell(ctx, b, stationsGo.transform);
            BuildReliquaries(ctx, b, stationsGo.transform);
            BuildEffigyStation(ctx, b, stationsGo.transform, effigyPlace);
            BuildRehearsalArch(ctx, b, stationsGo.transform);
            BuildLectern(ctx, b, stationsGo.transform, StationKind.EchoLedger, typeof(EchoLedgerStation));
            BuildLectern(ctx, b, stationsGo.transform, StationKind.VowTable, typeof(VowTableStation));
            BuildLectern(ctx, b, stationsGo.transform, StationKind.SettingsAlcove, typeof(SettingsAlcove));
            BuildReturnPlinth(ctx, b, stationsGo.transform);
            BuildWardenDoors(ctx, b, stationsGo.transform);

            HubStation[] stations = b.Stations.ToArray();
            interactor.Configure(stations);

            // ---- scene root (first sibling; execution order -2000 does the real sequencing)
            GameObject rootGo = new GameObject("HubRoot");
            HubSceneRoot root = rootGo.AddComponent<HubSceneRoot>();
            root.Configure(context, world, rules, player, playerGo != null ? playerGo.transform : null, effigy, effigyLock,
                inputRig, cameraRig, router, progression, interactor, stations, CloisterLayout.Spawn, CloisterLayout.SpawnYaw);
            rootGo.transform.SetSiblingIndex(0);

            if (!VerifyMaterials(ctx, b)) return;
            Save(ctx, scene, ScenePaths.Hub, "The Unrung Cloister ("
                + stations.Length + " station objects, " + WardenTable.Count + " Warden Doors, "
                + WardenTable.ForgedCount() + " forged, "
                + (b.MissingPrefabs == 0 ? "all prefabs bound" : b.MissingPrefabs + " prefab(s) missing") + ")");
        }

        // ---------------------------------------------------------------- cloister shell

        private static void BuildCloister(ContentContext ctx, Build b)
        {
            GameObject cloister = new GameObject("Cloister");
            int solid = LayerMask.NameToLayer(LayerNames.ArenaSolid);
            int low = LayerMask.NameToLayer(LayerNames.ArenaLow);
            if (solid < 0) ctx.Warn(Label + ": layer " + LayerNames.ArenaSolid + " is not defined in TagManager; cloister geometry stays on Default (movement wall queries see nothing)");

            // floor disc
            GameObject floor = Primitive(b, cloister.transform, "Floor", PrimitiveType.Cylinder,
                new Vector3(0f, -0.06f, 0f), new Vector3(CloisterLayout.Radius * 2f, 0.06f, CloisterLayout.Radius * 2f), 0f, b.Mat.Floor);
            Collider capsule = floor.GetComponent<Collider>();
            if (capsule != null) Object.DestroyImmediate(capsule);
            BoxCollider floorBox = floor.AddComponent<BoxCollider>();
            floorBox.center = Vector3.zero;
            floorBox.size = new Vector3(1f, 2f, 1f);
            if (solid >= 0) floor.layer = solid;
            Static(floor);

            // laid-stone inlays: two rings and one radial to each door, so the cloister reads as built, not as a disc
            GameObject inlays = new GameObject("Inlays");
            inlays.transform.SetParent(cloister.transform, false);
            Ring(inlays.transform, "Ring_inner", CloisterLayout.InnerReachRadius, 0.05f, b.Mat.Inlay, 96);
            Ring(inlays.transform, "Ring_station", CloisterLayout.InnerStationRadius + 1.4f, 0.035f, b.Mat.Inlay, 96);
            Ring(inlays.transform, "Ring_door", CloisterLayout.DoorReachRadius, 0.05f, b.Mat.Inlay, 128);
            for (int i = 0; i < WardenTable.Count; i++)
            {
                float a = WardenTable.At(i).DoorAngleDegrees;
                Vector3 dir = CloisterLayout.OnCircle(a, 1f);
                Line(inlays.transform, "Radial_" + Mathf.RoundToInt(a),
                    dir * (CloisterLayout.InnerReachRadius + 0.2f) + Vector3.up * 0.02f,
                    dir * (CloisterLayout.DoorReachRadius + 0.6f) + Vector3.up * 0.02f, 0.09f, b.Mat.Inlay);
            }

            // perimeter wall with a bay at every door angle
            GameObject walls = new GameObject("Wall");
            walls.transform.SetParent(cloister.transform, false);
            GameObject blockers = NewCameraBlockerGroup(ctx, cloister.transform);
            float segLength = 2f * Mathf.PI * CloisterLayout.WallRadius / WallSegments;
            for (int i = 0; i < WallSegments; i++)
            {
                float deg = i * 360f / WallSegments;
                if (IsDoorBay(deg)) continue;
                GameObject w = Primitive(b, walls.transform, "Wall_" + i.ToString("00"), PrimitiveType.Cube,
                    CloisterLayout.OnCircle(deg, CloisterLayout.WallRadius) + Vector3.up * (CloisterLayout.WallHeight * 0.5f),
                    new Vector3(segLength * 1.04f, CloisterLayout.WallHeight, 0.55f), deg, b.Mat.Stone);
                if (solid >= 0) w.layer = solid;
                Static(w);
                CameraBlocker(blockers, "WallBlocker_" + i.ToString("00"),
                    CloisterLayout.OnCircle(deg, CloisterLayout.WallRadius) + Vector3.up * CameraProxyCentreY,
                    new Vector3(segLength * 1.08f, CameraProxyHeight, 0.55f), deg);
            }

            // colonnade: twelve columns between the door bays and the inner stations, plus the architrave they carry
            GameObject colonnade = new GameObject("Colonnade");
            colonnade.transform.SetParent(cloister.transform, false);
            for (int i = 0; i < ColumnCount; i++)
            {
                float deg = i * 360f / ColumnCount + ColumnAngleOffset;
                GameObject c = Primitive(b, colonnade.transform, "Column_" + Mathf.RoundToInt(deg), PrimitiveType.Cylinder,
                    CloisterLayout.OnCircle(deg, CloisterLayout.ColonnadeRadius) + Vector3.up * (CloisterLayout.ColumnHeight * 0.5f),
                    new Vector3(CloisterLayout.ColumnRadius * 2f, CloisterLayout.ColumnHeight * 0.5f, CloisterLayout.ColumnRadius * 2f), 0f, b.Mat.Stone);
                if (solid >= 0) c.layer = solid;
                Static(c);
                GameObject cap = Primitive(b, colonnade.transform, "Capital_" + Mathf.RoundToInt(deg), PrimitiveType.Cube,
                    CloisterLayout.OnCircle(deg, CloisterLayout.ColonnadeRadius) + Vector3.up * (CloisterLayout.ColumnHeight + 0.14f),
                    new Vector3(0.95f, 0.28f, 0.95f), deg, b.Mat.Stone);
                Static(cap);
                // D-024a: the camera now stands inside this ring. One box per column, sized to the capital rather than
                // the shaft so the proxy is never narrower than the thing the player can see.
                CameraBlocker(blockers, "ColumnBlocker_" + Mathf.RoundToInt(deg),
                    CloisterLayout.OnCircle(deg, CloisterLayout.ColonnadeRadius) + Vector3.up * CameraProxyCentreY,
                    new Vector3(0.98f, CameraProxyHeight, 0.98f), deg);
            }
            // architrave: a low ring beam on the capitals — a silhouette line above the doors, ≥ 0.12 m thick (D-016)
            int beams = 36;
            float beamLength = 2f * Mathf.PI * CloisterLayout.ColonnadeRadius / beams;
            for (int i = 0; i < beams; i++)
            {
                float deg = i * 360f / beams;
                GameObject beam = Primitive(b, colonnade.transform, "Architrave_" + i.ToString("00"), PrimitiveType.Cube,
                    CloisterLayout.OnCircle(deg, CloisterLayout.ColonnadeRadius) + Vector3.up * (CloisterLayout.ColumnHeight + 0.52f),
                    new Vector3(beamLength * 1.05f, 0.48f, 0.62f), deg, b.Mat.Stone);
                Collider bc = beam.GetComponent<Collider>();
                if (bc != null) Object.DestroyImmediate(bc); // overhead: never a movement or camera blocker
                Static(beam);
            }
            if (low >= 0) { /* the low layer is reserved for the arenas; the cloister wall is full-height solid */ }
        }

        /// <summary>
        /// The parent of the invisible <c>CameraCollision</c> proxies.
        /// <para>
        /// Until Wave D nothing in the project was ever assigned this layer — not the hub, not the arena — so every
        /// <c>CinemachineDeoccluder</c> in the game collided with nothing and every profile's <c>collision = true</c> was a
        /// no-op twice over (CM_Hub had no deoccluder at all; CM_Arena had one pointed at an empty layer). A GameObject has
        /// exactly one layer and the cloister shell has to stay on <c>ArenaSolid</c> for the movement queries, so the camera
        /// gets its own collider-only duplicates of the two things that actually stand between it and the player: the
        /// perimeter wall and the Warden Door assemblies.
        /// </para>
        /// <para>
        /// The colonnade WAS deliberately excluded, on the reasoning that "its columns are 0.68 m across at 12.6 m and
        /// the ray crosses one for a fraction of a second; resolving that would move the camera more than the sliver
        /// ever hid". That was correct for a 19 m camera outside the ring and is wrong for a 4.5 m camera inside it
        /// (D-024a), so the columns are now proxies like everything else. See <see cref="CameraProxyTop"/>.
        /// </para>
        /// </summary>
        private static GameObject NewCameraBlockerGroup(ContentContext ctx, Transform parent)
        {
            GameObject group = new GameObject("CameraBlockers");
            group.transform.SetParent(parent, false);
            if (LayerMask.NameToLayer(LayerNames.CameraCollision) < 0)
                ctx.Warn(Label + ": layer " + LayerNames.CameraCollision + " is not defined in TagManager; the hub deoccluder collides with nothing and the camera keeps looking through the south-west Warden Door");
            return group;
        }

        /// <summary>One invisible box on the CameraCollision layer. No renderer, no shadow, no movement effect.</summary>
        private static GameObject CameraBlocker(GameObject group, string name, Vector3 worldPosition, Vector3 size, float yaw)
        {
            int layer = LayerMask.NameToLayer(LayerNames.CameraCollision);
            GameObject go = new GameObject(name);
            go.transform.SetParent(group.transform, true);
            go.transform.SetPositionAndRotation(worldPosition, Quaternion.Euler(0f, yaw, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            if (layer >= 0) go.layer = layer;
            Static(go);
            return go;
        }

        private static bool IsDoorBay(float degrees)
        {
            for (int i = 0; i < WardenTable.Count; i++)
                if (Mathf.Abs(Mathf.DeltaAngle(degrees, WardenTable.At(i).DoorAngleDegrees)) < 0.5f) return true;
            return false;
        }

        // ---------------------------------------------------------------- lighting (D-016)

        /// <summary>Bearing the key light TRAVELS toward. The sun is therefore at this + 180, which is the sky's glow.</summary>
        private const float HubKeyAzimuthDegrees = 155f;

        private static void BuildLighting(ContentContext ctx, Build b)
        {
            GameObject lighting = new GameObject("Lighting");
            Light key = DirectionalLight(lighting.transform, "Key", new Vector3(46f, HubKeyAzimuthDegrees, 0f), Hex(0xFFE2B8), HubPalette.KeyIntensity, LightShadows.Soft);
            key.shadowStrength = HubPalette.KeyShadowStrength;
            DirectionalLight(lighting.transform, "Fill", new Vector3(28f, 40f, 0f), Hex(0x9DB4D6), HubPalette.FillIntensity, LightShadows.None);
            DirectionalLight(lighting.transform, "Rim", new Vector3(18f, 335f, 0f), Hex(0xE8F0FF), HubPalette.RimIntensity, LightShadows.None);
            RenderSettings.sun = key;
            // R-043: the cloister had no skybox at all and photographed as flat (0.192, 0.302, 0.475) above its 3.6 m
            // wall - the worse of the two rooms, because Morrowfang at least carried Unity's stock skybox. The sky's
            // horizon glow is authored to the key's own bearing (the key travels toward 155 deg, so the sun is at
            // 335 deg) so the light in the room and the light in the sky agree. ApplySky also sets flat ambient.
            SkyGenerator.ApplySky(ctx, Label, SkyRoom.Cloister, HubPalette.Ambient, HubKeyAzimuthDegrees + 180f);
            GameObject distance = new GameObject("Distance");
            SkyGenerator.BuildBackdrop(ctx, Label, distance.transform, SkyRoom.Cloister);

            // The one realtime point light in the cloister: the Bell's own glow, so the centre reads as the subject.
            GameObject bellLightGo = new GameObject("BellLight");
            bellLightGo.transform.SetParent(lighting.transform, false);
            bellLightGo.transform.position = new Vector3(0f, 3.1f, 0f);
            Light bellLight = bellLightGo.AddComponent<Light>();
            bellLight.type = LightType.Point;
            bellLight.color = Hex(0xFFC98A);
            bellLight.intensity = 4.5f;
            bellLight.range = 11f;
            bellLight.shadows = LightShadows.None;

            bool created;
            VolumeProfile profile = PresentationEditorPaths.LoadOrCreateAsset<VolumeProfile>(HubPalette.VolumeProfilePath, out created);
            Tonemapping tone;
            if (!profile.TryGet<Tonemapping>(out tone))
            {
                tone = profile.Add<Tonemapping>(true);
                tone.name = "Tonemapping";
                AssetDatabase.AddObjectToAsset(tone, profile);
            }
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.Neutral;   // D-016 rejected ACES
            Bloom bloom;
            if (!profile.TryGet<Bloom>(out bloom))
            {
                bloom = profile.Add<Bloom>(true);
                bloom.name = "Bloom";
                AssetDatabase.AddObjectToAsset(bloom, profile);
                bloom.threshold.overrideState = true;
                bloom.threshold.value = HubPalette.BloomThreshold;
                bloom.intensity.overrideState = true;
                bloom.intensity.value = HubPalette.BloomIntensity;
            }
            if (bloom.threshold.value < HubPalette.BloomThreshold)
            {
                ctx.Warn(Label + ": " + HubPalette.VolumeProfilePath + " bloom threshold " + bloom.threshold.value + " < " + HubPalette.BloomThreshold + " (D-016); raised");
                bloom.threshold.value = HubPalette.BloomThreshold;
            }
            EditorUtility.SetDirty(profile);
            if (created) ctx.Add(HubPalette.VolumeProfilePath, "hub volume profile (Neutral tonemapping, bloom threshold " + HubPalette.BloomThreshold + ")");

            GameObject post = new GameObject("PostProcess");
            post.transform.SetParent(lighting.transform, false);
            Volume volume = post.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.sharedProfile = profile;
        }

        // ---------------------------------------------------------------- stations

        private static void BuildSilentBell(ContentContext ctx, Build b, Transform parent)
        {
            StationPlacement p = CloisterLayout.First(StationKind.SilentBell);
            GameObject go = new GameObject("SilentBell");
            go.transform.SetParent(parent, false);
            go.transform.position = p.Prop;

            // The plinth is the ONE prop the player cannot walk through, and it is the one obstacle
            // CloisterLayout.WalkDistance routes around — the world and the walk model have to agree or the measured
            // reach times are fiction. Unity's cylinder primitive carries a CapsuleCollider whose world radius here is
            // exactly BellPlinthRadius (0.5 x scale 2.2), so the collider matches the model's footprint.
            GameObject plinth = Primitive(b, go.transform, "Plinth", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f),
                new Vector3(CloisterLayout.BellPlinthRadius * 2f, 0.22f, CloisterLayout.BellPlinthRadius * 2f), 0f, b.Mat.Plinth);
            int bellLayer = LayerMask.NameToLayer(LayerNames.ArenaSolid);
            if (bellLayer >= 0) plinth.layer = bellLayer;
            else ctx.Warn(Label + ": layer " + LayerNames.ArenaSolid + " is missing; the Bell plinth does not block movement, and the measured walk times assume it does");
            // The step is a 7 cm lip: walked over, never collided with (its collider would be a 1.4 m capsule).
            GameObject step = Primitive(b, go.transform, "Step", PrimitiveType.Cylinder, new Vector3(0f, 0.07f, 0f),
                new Vector3(CloisterLayout.BellPlinthRadius * 2.5f, 0.07f, CloisterLayout.BellPlinthRadius * 2.5f), 0f, b.Mat.Plinth);
            Collider stepCollider = step.GetComponent<Collider>();
            if (stepCollider != null) Object.DestroyImmediate(stepCollider);
            // yoke: two posts and a crossbeam, so the Bell hangs rather than floats
            Primitive(b, go.transform, "Post_L", PrimitiveType.Cube, new Vector3(-1.05f, 2.2f, 0f), new Vector3(0.26f, 4.4f, 0.26f), 0f, b.Mat.Stone);
            Primitive(b, go.transform, "Post_R", PrimitiveType.Cube, new Vector3(1.05f, 2.2f, 0f), new Vector3(0.26f, 4.4f, 0.26f), 0f, b.Mat.Stone);
            Primitive(b, go.transform, "Crossbeam", PrimitiveType.Cube, new Vector3(0f, 4.38f, 0f), new Vector3(2.5f, 0.3f, 0.34f), 0f, b.Mat.Stone);
            // the bell itself
            Primitive(b, go.transform, "Bell_Crown", PrimitiveType.Sphere, new Vector3(0f, 4.02f, 0f), new Vector3(0.34f, 0.34f, 0.34f), 0f, b.Mat.Brass);
            Primitive(b, go.transform, "Bell_Shoulder", PrimitiveType.Cylinder, new Vector3(0f, 3.55f, 0f), new Vector3(0.95f, 0.34f, 0.95f), 0f, b.Mat.Brass);
            Primitive(b, go.transform, "Bell_Body", PrimitiveType.Cylinder, new Vector3(0f, 2.70f, 0f), new Vector3(1.62f, 0.55f, 1.62f), 0f, b.Mat.Brass);
            Primitive(b, go.transform, "Bell_Lip", PrimitiveType.Cylinder, new Vector3(0f, 2.14f, 0f), new Vector3(1.82f, 0.06f, 1.82f), 0f, b.Mat.Brass);

            GameObject fragmentRoot = new GameObject("Fragments");
            fragmentRoot.transform.SetParent(go.transform, false);
            GameObject[] fragments = new GameObject[WardenTable.Count];
            for (int i = 0; i < WardenTable.Count; i++)
            {
                float a = WardenTable.At(i).DoorAngleDegrees;
                // A shard of the Bell set into the plinth rim, on the axis of the warden that returned its tone (§14.4).
                GameObject f = Primitive(b, fragmentRoot.transform, "Fragment_" + WardenTable.At(i).SceneId, PrimitiveType.Cube,
                    CloisterLayout.OnCircle(a, CloisterLayout.BellPlinthRadius * 0.86f) + Vector3.up * 0.52f,
                    new Vector3(0.22f, 0.42f, 0.14f), a, b.Mat.Brass);
                f.SetActive(false);
                fragments[i] = f;
            }

            SilentBell bell = go.AddComponent<SilentBell>();
            bell.Configure(fragments);
            bell.ConfigureReach(p.Reach, p.Radius);
            AddPlaque(b, bell, p);
            b.Stations.Add(bell);
        }

        private static void BuildReliquaries(ContentContext ctx, Build b, Transform parent)
        {
            
            GameObject group = new GameObject("Reliquaries");
            group.transform.SetParent(parent, false);
            WeaponId[] weapons = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };
            StationPlacement[] all = CloisterLayout.BuildAll();
            StationPlacement[] places = new StationPlacement[3];
            int found = 0;
            for (int i = 0; i < all.Length && found < 3; i++)
                if (all[i].Kind == StationKind.Reliquaries) places[found++] = all[i];
            if (found != 3) { ctx.Error(Label + ": CloisterLayout does not place three Reliquaries (" + found + ")"); return; }
            for (int i = 0; i < weapons.Length; i++)
            {
                StationPlacement p = places[i];
                Vector3 prop = p.Prop;
                Vector3 reach = p.Reach;
                GameObject go = new GameObject("Reliquary_" + weapons[i]);
                go.transform.SetParent(group.transform, false);
                go.transform.position = prop;
                go.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);

                Primitive(b, go.transform, "Base", PrimitiveType.Cube, new Vector3(0f, 0.16f, 0f), new Vector3(0.92f, 0.32f, 0.92f), 0f, b.Mat.Plinth);
                Primitive(b, go.transform, "Column", PrimitiveType.Cube, new Vector3(0f, 0.72f, 0f), new Vector3(0.60f, 0.80f, 0.60f), 0f, b.Mat.Plinth);
                Primitive(b, go.transform, "Shelf", PrimitiveType.Cube, new Vector3(0f, 1.16f, 0f), new Vector3(0.86f, 0.10f, 0.86f), 0f, b.Mat.Stone);
                // a stand-in for the kit itself: three silhouettes, one per weapon, tall enough to read at 1080p
                BuildWeaponSilhouette(b, go.transform, weapons[i]);
                GameObject marker = Primitive(b, go.transform, "EquippedMark", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0f), new Vector3(0.70f, 0.03f, 0.70f), 0f, b.Mat.Ember);
                marker.SetActive(false);

                ReliquaryPlinth station = go.AddComponent<ReliquaryPlinth>();
                station.Configure(weapons[i], marker);
                station.ConfigureReach(reach, p.Radius);
                AddPlaque(b, station, p);
                b.Stations.Add(station);
            }
        }

        private static void BuildWeaponSilhouette(Build b, Transform parent, WeaponId weapon)
        {
            switch (weapon)
            {
                case WeaponId.VigilBlade:
                    Primitive(b, parent, "Kit_Grip", PrimitiveType.Cube, new Vector3(0f, 1.36f, 0f), new Vector3(0.07f, 0.30f, 0.07f), 0f, b.Mat.Iron);
                    Primitive(b, parent, "Kit_Guard", PrimitiveType.Cube, new Vector3(0f, 1.53f, 0f), new Vector3(0.44f, 0.06f, 0.10f), 0f, b.Mat.Brass);
                    Primitive(b, parent, "Kit_Blade", PrimitiveType.Cube, new Vector3(0f, 2.10f, 0f), new Vector3(0.13f, 1.10f, 0.04f), 0f, b.Mat.Iron);
                    break;
                case WeaponId.GraveMaul:
                    Primitive(b, parent, "Kit_Haft", PrimitiveType.Cube, new Vector3(0f, 1.80f, 0f), new Vector3(0.09f, 1.20f, 0.09f), 0f, b.Mat.Iron);
                    Primitive(b, parent, "Kit_Head", PrimitiveType.Cube, new Vector3(0f, 2.44f, 0f), new Vector3(0.46f, 0.42f, 0.34f), 0f, b.Mat.Iron);
                    Primitive(b, parent, "Kit_Band", PrimitiveType.Cube, new Vector3(0f, 2.44f, 0f), new Vector3(0.50f, 0.10f, 0.38f), 0f, b.Mat.Brass);
                    break;
                default:
                    Primitive(b, parent, "Kit_Shaft", PrimitiveType.Cube, new Vector3(0f, 1.95f, 0f), new Vector3(0.07f, 1.55f, 0.07f), 0f, b.Mat.Iron);
                    Primitive(b, parent, "Kit_Head", PrimitiveType.Cube, new Vector3(0f, 2.82f, 0.04f), new Vector3(0.10f, 0.62f, 0.05f), 12f, b.Mat.Iron);
                    Primitive(b, parent, "Kit_Hook", PrimitiveType.Cube, new Vector3(0.13f, 2.58f, 0f), new Vector3(0.22f, 0.07f, 0.05f), 0f, b.Mat.Brass);
                    break;
            }
        }

        private static void BuildEffigyStation(ContentContext ctx, Build b, Transform parent, StationPlacement p)
        {
            GameObject go = new GameObject("PracticeEffigyStation");
            go.transform.SetParent(parent, false);
            go.transform.position = p.Prop;
            go.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);
            // The apron the effigy stands on: a raised ring of worked stone, so the practice ground reads as its own place.
            Primitive(b, go.transform, "Apron", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(5.2f, 0.04f, 5.2f), 0f, b.Mat.Plinth);
            PracticeEffigyStation station = go.AddComponent<PracticeEffigyStation>();
            station.ConfigureReach(p.Reach, p.Radius);
            AddPlaque(b, station, p);
            b.Stations.Add(station);
        }

        private static void BuildRehearsalArch(ContentContext ctx, Build b, Transform parent)
        {
            // In the Practice Effigy's alcove (§14.2 station 3), offset around the ring so the two prompts never overlap.
            StationPlacement p = CloisterLayout.ByLabel(CloisterLayout.RehearsalLabel);
            GameObject go = new GameObject("RehearsalArch");
            go.transform.SetParent(parent, false);
            go.transform.position = p.Prop;
            go.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);
            Primitive(b, go.transform, "Jamb_L", PrimitiveType.Cube, new Vector3(-0.85f, 1.35f, 0f), new Vector3(0.28f, 2.70f, 0.42f), 0f, b.Mat.Stone);
            Primitive(b, go.transform, "Jamb_R", PrimitiveType.Cube, new Vector3(0.85f, 1.35f, 0f), new Vector3(0.28f, 2.70f, 0.42f), 0f, b.Mat.Stone);
            Primitive(b, go.transform, "Lintel", PrimitiveType.Cube, new Vector3(0f, 2.85f, 0f), new Vector3(2.20f, 0.30f, 0.46f), 0f, b.Mat.Stone);
            GameObject light = Primitive(b, go.transform, "OpenLight", PrimitiveType.Cube, new Vector3(0f, 0.06f, 0f), new Vector3(1.5f, 0.03f, 0.5f), 0f, b.Mat.Ember);
            light.SetActive(false);
            CombatLabDoor door = go.AddComponent<CombatLabDoor>();
            door.Configure(light);
            door.ConfigureReach(p.Reach, p.Radius);
            AddPlaque(b, door, p);
            b.Stations.Add(door);
        }

        /// <summary>A reading desk: the Echo Ledger, the Vow Table and the settings alcove share one silhouette.</summary>
        private static void BuildLectern(ContentContext ctx, Build b, Transform parent, StationKind kind, System.Type componentType)
        {
            StationPlacement p = CloisterLayout.First(kind);
            GameObject go = new GameObject(kind.ToString());
            go.transform.SetParent(parent, false);
            go.transform.position = p.Prop;
            go.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);
            Primitive(b, go.transform, "Base", PrimitiveType.Cube, new Vector3(0f, 0.14f, 0f), new Vector3(1.60f, 0.28f, 1.10f), 0f, b.Mat.Plinth);
            Primitive(b, go.transform, "Stem", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(0.52f, 0.55f, 0.52f), 0f, b.Mat.Plinth);
            Primitive(b, go.transform, "Desk", PrimitiveType.Cube, new Vector3(0f, 0.94f, -0.10f), new Vector3(1.50f, 0.12f, 0.86f), 0f, b.Mat.Stone);
            if (kind == StationKind.VowTable)
            {
                // Sealed: an iron band across the desk, so the table reads as shut before a word is read.
                Primitive(b, go.transform, "Seal", PrimitiveType.Cube, new Vector3(0f, 1.02f, -0.10f), new Vector3(1.56f, 0.08f, 0.20f), 0f, b.Mat.Iron);
            }
            HubStation station = (HubStation)go.AddComponent(componentType);
            station.ConfigureReach(p.Reach, p.Radius);
            AddPlaque(b, station, p);
            b.Stations.Add(station);
        }

        private static void BuildReturnPlinth(ContentContext ctx, Build b, Transform parent)
        {
            StationPlacement p = CloisterLayout.First(StationKind.ReturnPlinth);
            GameObject go = new GameObject("ReturnPlinth");
            go.transform.SetParent(parent, false);
            go.transform.position = p.Prop;
            go.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);
            Primitive(b, go.transform, "Step", PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), new Vector3(2.6f, 0.05f, 2.6f), 0f, b.Mat.Plinth);
            Primitive(b, go.transform, "Drum", PrimitiveType.Cylinder, new Vector3(0f, 0.36f, 0f), new Vector3(1.5f, 0.26f, 1.5f), 0f, b.Mat.Plinth);
            Primitive(b, go.transform, "Standard", PrimitiveType.Cube, new Vector3(0f, 1.30f, 0f), new Vector3(0.16f, 1.60f, 0.16f), 0f, b.Mat.Iron);
            Primitive(b, go.transform, "Vane", PrimitiveType.Cube, new Vector3(0f, 2.02f, 0.16f), new Vector3(0.62f, 0.34f, 0.05f), 0f, b.Mat.Brass);
            GameObject ready = Primitive(b, go.transform, "ReadyLight", PrimitiveType.Cylinder, new Vector3(0f, 0.64f, 0f), new Vector3(1.05f, 0.015f, 1.05f), 0f, b.Mat.Ember);
            ready.SetActive(false);
            ReturnPlinth plinth = go.AddComponent<ReturnPlinth>();
            plinth.Configure(ready);
            plinth.ConfigureReach(p.Reach, p.Radius);
            AddPlaque(b, plinth, p);
            b.Stations.Add(plinth);
        }

        private static void BuildWardenDoors(ContentContext ctx, Build b, Transform parent)
        {
            GameObject group = new GameObject("WardenDoors");
            group.transform.SetParent(parent, false);
            // The door leaf is the one measured occluder in the cloister: standing at the south-west door (210°) the
            // camera→player ray crosses the 4 m leaf at y ≈ 2.8 m, so the player is drawn behind their own door.
            GameObject blockers = NewCameraBlockerGroup(ctx, group.transform);
            StationPlacement[] all = CloisterLayout.BuildAll();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].Kind != StationKind.WardenDoor) continue;
                StationPlacement p = all[i];
                WardenEntry e = WardenTable.Get(p.Warden);
                GameObject go = new GameObject("Door_" + e.SceneId);
                go.transform.SetParent(group.transform, false);
                go.transform.position = p.Prop;
                go.transform.rotation = Quaternion.Euler(0f, p.AngleDegrees, 0f);

                float half = CloisterLayout.DoorWidth * 0.5f;
                Primitive(b, go.transform, "Jamb_L", PrimitiveType.Cube, new Vector3(-(half + 0.26f), CloisterLayout.DoorHeight * 0.5f + 0.15f, 0f),
                    new Vector3(0.52f, CloisterLayout.DoorHeight + 0.30f, 0.90f), 0f, b.Mat.Stone);
                Primitive(b, go.transform, "Jamb_R", PrimitiveType.Cube, new Vector3(half + 0.26f, CloisterLayout.DoorHeight * 0.5f + 0.15f, 0f),
                    new Vector3(0.52f, CloisterLayout.DoorHeight + 0.30f, 0.90f), 0f, b.Mat.Stone);
                Primitive(b, go.transform, "Lintel", PrimitiveType.Cube, new Vector3(0f, CloisterLayout.DoorHeight + 0.55f, 0f),
                    new Vector3(CloisterLayout.DoorWidth + 1.04f, 0.50f, 0.90f), 0f, b.Mat.Stone);

                // The leaf and its band are the two renderers the door state repaints.
                GameObject leaf = Primitive(b, go.transform, "Leaf", PrimitiveType.Cube, new Vector3(0f, CloisterLayout.DoorHeight * 0.5f, 0.06f),
                    new Vector3(CloisterLayout.DoorWidth, CloisterLayout.DoorHeight, 0.28f), 0f, b.Mat.Unforged);
                GameObject band = Primitive(b, go.transform, "Band", PrimitiveType.Cube, new Vector3(0f, CloisterLayout.DoorHeight * 0.5f, -0.10f),
                    new Vector3(CloisterLayout.DoorWidth * 0.86f, 0.26f, 0.10f), 0f, b.Mat.Unforged);
                GameObject threshold = Primitive(b, go.transform, "Threshold", PrimitiveType.Cube, new Vector3(0f, 0.04f, -0.55f),
                    new Vector3(CloisterLayout.DoorWidth * 0.9f, 0.03f, 0.9f), 0f, b.Mat.Ember);
                threshold.SetActive(false);

                WardenDoor door = go.AddComponent<WardenDoor>();
                door.Configure(p.Warden,
                    new[] { leaf.GetComponent<Renderer>(), band.GetComponent<Renderer>() },
                    b.Mat.Brass, b.Mat.Iron, b.Mat.Unforged,
                    new[] { threshold });
                door.ConfigureReach(p.Reach, p.Radius);
                AddPlaque(b, door, p);
                b.Stations.Add(door);

                // One box across leaf + jambs + lintel: the camera does not need the door modelled, only kept out of it.
                CameraBlocker(blockers, "DoorBlocker_" + e.SceneId,
                    p.Prop + Vector3.up * CameraProxyCentreY,
                    new Vector3(CloisterLayout.DoorWidth + 1.04f, CameraProxyHeight, 0.90f), p.AngleDegrees);
            }
        }

        // ---------------------------------------------------------------- inscriptions

        /// <summary>
        /// The carved inscription in front of a station: a stone board leaning back 55° (a lectern angle, so it reads
        /// under the 2.5D camera's pitch), carrying the name in Alegreya SC and the state in Inter. §14.1 asks for
        /// "short inscriptions"; this is where every station's honesty is printed.
        /// </summary>
        // The stone's own dimensions live on StationPlaque so the framing tests measure the plaque this generator builds
        // rather than a second copy of the numbers.
        private const float PlaqueWidth = StationPlaque.Width;
        private const float PlaqueHeight = StationPlaque.Height;
        private const float PlaqueMountHeight = StationPlaque.MountHeight;

        private static void AddPlaque(Build b, HubStation station, StationPlacement p)
        {
            // The Bell's prop is a 1.1 m plinth at the origin: 55% of the gap would stand the stone in the plinth.
            float minimumGap = p.Kind == StationKind.SilentBell ? CloisterLayout.BellPlinthRadius + 0.75f : 0f;
            Vector3 position = StationPlaque.PositionFor(p.Prop, p.Reach, minimumGap);
            // D-024a returns the authored yaw to the placement's own inward facing, which is where the player stands to
            // read it. Wave D had authored every stone at the ONE fixed camera azimuth and billboarded all sixteen,
            // because with a fixed camera the near south-west arc went edge-on and the 0.15 m title fell from 14.6
            // rendered px (Echo Ledger) to 1.9 (Return Plinth). At a 4.5 m orbit the player stands in front of the
            // stone they are reading and the camera is behind the player, so PropYaw IS face-on whenever it matters -
            // and StationPlaque now turns only the focused stone, so a fast orbit no longer drags sixteen slabs with
            // it. The lean also moves, from -55 to -20; see StationPlaque.DefaultLeanDegrees for that measurement.
            Quaternion rotation = Quaternion.Euler(StationPlaque.DefaultLeanDegrees, p.PropYaw, 0f);

            // A post from the floor to the stone, so the inscription reads as mounted rather than floating (the first
            // render showed blank slabs hanging in the air). It is a child of the station, not of the tilted plaque.
            GameObject post = Primitive(b, station.transform, "PlaquePost", PrimitiveType.Cube, Vector3.zero,
                new Vector3(0.16f, PlaqueMountHeight, 0.16f), 0f, b.Mat.Plinth);
            post.transform.position = new Vector3(position.x, PlaqueMountHeight * 0.5f, position.z);
            post.transform.rotation = Quaternion.Euler(0f, p.PropYaw, 0f);
            Collider postCollider = post.GetComponent<Collider>();
            if (postCollider != null) Object.DestroyImmediate(postCollider);

            GameObject plaqueGo = new GameObject("Plaque");
            plaqueGo.transform.SetParent(station.transform, true);
            plaqueGo.transform.SetPositionAndRotation(position, rotation);

            // A TextMeshPro faces its own +Z. The board therefore has to sit at NEGATIVE local z, behind the text:
            // the first render put the board in front of every inscription and the whole cloister read as blank slabs.
            GameObject board = Primitive(b, plaqueGo.transform, "Board", PrimitiveType.Cube, new Vector3(0f, 0f, -0.06f), new Vector3(PlaqueWidth, PlaqueHeight, 0.07f), 0f, b.Mat.Plinth);
            Collider boardCollider = board.GetComponent<Collider>();
            if (boardCollider != null) Object.DestroyImmediate(boardCollider); // never a movement blocker
            GameObject glow = Primitive(b, plaqueGo.transform, "FocusGlow", PrimitiveType.Cube, new Vector3(0f, -PlaqueHeight * 0.5f - 0.03f, -0.06f), new Vector3(PlaqueWidth, 0.05f, 0.09f), 0f, b.Mat.Ember);
            Collider glowCollider = glow.GetComponent<Collider>();
            if (glowCollider != null) Object.DestroyImmediate(glowCollider);
            glow.SetActive(false);

            float inner = PlaqueWidth - 0.16f;
            // "Morrowfang, Hound of the First Toll" is 2.5 m of Alegreya SC at 0.15 m: the first render truncated it to
            // "...the First Tol". Two lines of room plus auto-shrink down to 65% keeps every warden's full name on its door.
            TextMeshPro title = Text(plaqueGo.transform, "Title", b.DisplayFont, 0.150f, new Vector3(0f, 0.26f, 0.006f), new Vector2(inner, 0.32f),
                new Color(0.95f, 0.92f, 0.85f, 1f), TextAlignmentOptions.Top, 0.65f);
            TextMeshPro status = Text(plaqueGo.transform, "Status", b.BodyFont, 0.078f, new Vector3(0f, -0.06f, 0.006f), new Vector2(inner, 0.32f),
                new Color(0.80f, 0.79f, 0.76f, 1f), TextAlignmentOptions.Top, 0.70f);
            TextMeshPro prompt = Text(plaqueGo.transform, "Prompt", b.BodyFont, 0.095f, new Vector3(0f, -0.34f, 0.006f), new Vector2(inner, 0.16f),
                new Color(1.00f, 0.82f, 0.45f, 1f), TextAlignmentOptions.Top, 0.75f);

            StationPlaque plaque = plaqueGo.AddComponent<StationPlaque>();
            plaque.Configure(station, title, status, prompt, glow, StationPlaque.DefaultLeanDegrees, true, p.PropYaw);
            // Wired, not resolved through Camera.main: the Title scene also tags a MainCamera, and a plaque that picks
            // the wrong camera turns its face to a wall.
            if (b.FacingCamera != null) plaque.SetFacingCamera(b.FacingCamera);
        }

        /// <summary>
        /// Local scale of an inscription's TextMeshPro. Small scale + a large fontSize keeps the SDF sampled well.
        /// </summary>
        private const float TextScale = 0.02f;
        /// <summary>
        /// World metres per (fontSize x localScale) unit, MEASURED off a preview render: the first pass assumed 1:10 and
        /// the inscriptions came out about eight times too small to read. fontSize = desiredMetres / (0.12 * TextScale).
        /// </summary>
        private const float MetresPerFontUnit = 0.12f;

        private static TextMeshPro Text(Transform parent, string name, TMP_FontAsset font, float size, Vector3 localPosition, Vector2 rect, Color color, TextAlignmentOptions alignment, float minSizeFraction)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            TextMeshPro t = go.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            float points = size / (MetresPerFontUnit * TextScale);
            t.fontSize = points;
            t.fontSizeMax = points;
            t.fontSizeMin = points * minSizeFraction;
            t.enableAutoSizing = true;
            t.alignment = alignment;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Truncate;
            t.color = color;
            t.raycastTarget = false;
            t.text = "";
            RectTransform rt = t.rectTransform;
            rt.localPosition = localPosition;
            // Flipped 180 about Y: TMP's glyph mesh reads from the face opposite the one this plaque presents, and
            // the first render came back with every inscription mirrored. The text still sits in FRONT of the board.
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
            rt.localScale = Vector3.one * TextScale;
            rt.sizeDelta = rect / TextScale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) { mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
            return t;
        }

        // ---------------------------------------------------------------- primitives and helpers

        private static GameObject Primitive(Build b, Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, float localYaw, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && material != null) { r.sharedMaterial = material; b.Authored.Add(r); }
            return go;
        }

        private static void Static(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        private static void Ring(Transform parent, string name, float radius, float width, Material mat, int segments)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.positionCount = segments;
            Vector3[] pts = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, 0.02f, Mathf.Sin(a) * radius);
            }
            lr.SetPositions(pts);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
        }

        private static void Line(Transform parent, string name, Vector3 a, Vector3 c, float width, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.widthMultiplier = width;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, c);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (mat != null) lr.sharedMaterial = mat;
        }

        private static Light DirectionalLight(Transform parent, string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows;
            l.shadowStrength = 1f;
            return l;
        }

        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        private static GameObject InstantiatePrefab(ContentContext ctx, Scene scene, string path, string what, Vector3 position, float yaw, ref int missing)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                missing++;
                ctx.Warn(Label + ": " + what + " prefab missing at " + path + " (its generator has not produced it yet); the cloister is generated without it");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return inst;
        }

        private static Camera FallbackCamera(ContentContext ctx)
        {
            ctx.Warn(Label + ": no CameraRig prefab; a plain fallback camera keeps the cloister visible");
            GameObject go = new GameObject("FallbackCamera");
            go.tag = "MainCamera";
            Vector3 look = new Vector3(0f, 1.4f, -2.0f);
            go.transform.position = look + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 22f;
            go.transform.LookAt(look, Vector3.up);
            Camera c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 220f;
            c.fieldOfView = 34f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.04f, 0.045f, 0.055f, 1f);
            go.AddComponent<AudioListener>();
            return c;
        }

        /// <summary>§28.2 gate: every renderer this generator created is on a material authored under Assets/.</summary>
        private static bool VerifyMaterials(ContentContext ctx, Build b)
        {
            int bad = 0;
            for (int i = 0; i < b.Authored.Count; i++)
            {
                Renderer r = b.Authored[i];
                if (r == null) continue;
                Material m = r.sharedMaterial;
                string path = m != null ? AssetDatabase.GetAssetPath(m) : "";
                if (m == null || !path.StartsWith("Assets/"))
                {
                    bad++;
                    ctx.Error(Label + ": '" + r.name + "' uses " + (m == null ? "no material" : "a default material (" + path + ")"));
                }
            }
            if (bad > 0) ctx.Error(Label + ": " + bad + " renderer(s) on a package/built-in material; the scene is not saved");
            return bad == 0;
        }

        private static bool Save(ContentContext ctx, Scene scene, string assetPath, string what)
        {
            PresentationEditorPaths.EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            string fullPath = Path.Combine(ctx.ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
            bool existed = File.Exists(fullPath);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, assetPath))
            {
                ctx.Error(what + ": EditorSceneManager.SaveScene returned false for " + assetPath);
                return false;
            }
            if (!File.Exists(fullPath))
            {
                ctx.Error(what + ": scene saved but " + fullPath + " does not exist");
                return false;
            }
            ctx.Add(assetPath, (existed ? "regenerated" : "created") + " " + what);
            return true;
        }

        /// <summary>Sets a private [SerializeField] object reference by name (the component has no public setter for edit time).</summary>
        private static void SetObjectReference(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[Content] " + target.GetType().Name + " has no serialized field " + field); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
