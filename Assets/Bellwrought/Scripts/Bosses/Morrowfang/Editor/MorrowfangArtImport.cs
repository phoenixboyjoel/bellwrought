// Bellwrought.Bosses.Morrowfang.Editor — [ContentGenerator(205)]: the six authored materials, and the import settings
// that turn Art/Generated/Bosses/morrowfang/sk_morrowfang.fbx into a rig Unity can animate.
//
// WHY THIS FILE EXISTS. C3 delivered a 3 324-vert quadruped, a 69-bone rig and 45 clips on 2026-09-06 and wrote
// "nothing here has been seen in Unity". It stayed that way: the FBX (GUID 53125a204647a7444bc485215cfc1b87) was
// referenced by no prefab, no scene and no asset, and the boss in the build was 47 untextured primitives. The import
// side of that gap is here; the prefab side is MorrowfangPrefabGenerator.
//
// D-022 ruled the seam this file sits on: **the prefab generator assigns materials to renderers explicitly through the
// published slot mapping, never by a name coincidence between the FBX and the project material.** That mapping is
// SlotMap below and it is declared, not inferred. It is applied as ModelImporter material REMAPS, which is Unity's own
// spelling of an explicit slot binding: the importer is told, per source slot name, which project material to use, and
// nothing is matched by search. Two of the five entries are not identities, which is the whole point:
//
//   m_morrowfang_glass -> m_morrowfang_amber   the FBX slot is `glass` because C3 built before D-022 named `amber`
//                                              canonical; `glass` is the emissive amber inside the collar (SurfaceFamily
//                                              .Glass), and binding it by name coincidence would have bound nothing.
//   m_morrowfang_bone  -> m_morrowfang_bone    a family the placeholder never had: fangs, claws and the torn-ear shard.
//
// And one authored material has NO slot to bind to: `m_morrowfang_chain`. D-022 named it canonical, but the delivered
// FBX authors the chain inside the `iron` slot (C3 report §7: "the chain is `iron` … which is also what an impact on it
// should sound like"). That is a real mismatch between a ruling and an asset, it is reported by this generator every
// run rather than papered over, and closing it needs a Blender rebuild — see the F1 report's shared-contract request.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangArtImport
    {
        public const string ArtFolder = "Assets/Bellwrought/Art/Generated/Bosses/morrowfang";
        public const string ModelPath = ArtFolder + "/sk_morrowfang.fbx";
        public const string ClipsJsonPath = ArtFolder + "/clips.json";

        /// <summary>The clip every state machine boots into (clips.json `defaultClip`); the build fails without it.</summary>
        public const string DefaultClip = "morrowfang_idle_loop";
        /// <summary>Authored at 60 fps (SHARED_CONTRACTS §13 "scene 60 fps"); one tick is one frame.</summary>
        public const float Fps = 60f;

        // ---------------------------------------------------------------- material paths (D-022 canonical names)

        public const string HideMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_hide.mat";
        public const string IronMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_iron.mat";
        public const string BrassMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_brass.mat";
        public const string AmberMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_amber.mat";
        public const string ChainMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_chain.mat";
        public const string BoneMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_bone.mat";

        /// <summary>
        /// THE PUBLISHED SLOT MAPPING (D-022). Source slot name on the FBX -> project material asset. Every entry is
        /// declared here and nowhere else; a slot the FBX carries and this table does not name is a hard error, because
        /// the alternative is Unity quietly embedding a material of its own and the hound rendering in the wrong colour.
        /// </summary>
        public static readonly KeyValuePair<string, string>[] SlotMap =
        {
            new KeyValuePair<string, string>("m_morrowfang_hide", HideMaterialPath),
            new KeyValuePair<string, string>("m_morrowfang_iron", IronMaterialPath),
            new KeyValuePair<string, string>("m_morrowfang_brass", BrassMaterialPath),
            new KeyValuePair<string, string>("m_morrowfang_bone", BoneMaterialPath),
            new KeyValuePair<string, string>("m_morrowfang_glass", AmberMaterialPath),
        };

        /// <summary>Authored but bound to no FBX slot; reported every run (see the file header).</summary>
        public const string UnboundMaterialPath = ChainMaterialPath;

        // §11.6: old brass and sickly amber. Values carried over from the placeholder so the fallback geometry and the
        // rig read as the same animal; C3's render_read.py measured the equivalents on the atlas (report §1).
        private static readonly Color HideBase = MorrowfangEditorPaths.Hex(0x42, 0x3A, 0x32);
        private static readonly Color IronBase = MorrowfangEditorPaths.Hex(0x66, 0x75, 0x7D);
        private static readonly Color BrassBase = MorrowfangEditorPaths.Hex(0xBC, 0x95, 0x50);
        private static readonly Color ChainBase = MorrowfangEditorPaths.Hex(0x55, 0x52, 0x4C);
        private static readonly Color AmberBase = MorrowfangEditorPaths.Hex(0x3A, 0x2A, 0x12);
        /// <summary>Grave bone (C3 atlas `bone_fang`, authored albedo Y 0.612): fangs, claws, the torn-ear shard.</summary>
        private static readonly Color BoneBase = MorrowfangEditorPaths.Hex(0xD6, 0xCD, 0xB2);
        /// <summary>HDR, above the D-016 bloom threshold of 1.2, so the fracture reads as light and not as a bright decal.</summary>
        public static readonly Color AmberEmission = new Color(2.60f, 1.15f, 0.28f, 1f);

        /// <summary>Metallic is deliberately low for a "metal" boss — C3 measured full metal rendering DARKER than the floor (report §1).</summary>
        public sealed class Mats
        {
            public Material Hide, Iron, Brass, Amber, Chain, Bone;
            public bool Complete => Hide != null && Iron != null && Brass != null && Amber != null && Chain != null && Bone != null;
        }

        public static Mats EnsureMaterials(ContentContext ctx)
        {
            Mats m = new Mats();
            Shader lit = MorrowfangEditorPaths.LitShader(ctx, "MorrowfangArtImport");
            if (lit == null) return m;
            MorrowfangEditorPaths.EnsureFolder("Assets/Bellwrought/Prefabs/Bosses");
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.PrefabFolder);
            MorrowfangEditorPaths.EnsureFolder(MorrowfangIds.MaterialFolder);
            m.Hide = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, HideMaterialPath, HideBase, 0.05f, 0.22f, Color.black, false);
            m.Iron = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, IronMaterialPath, IronBase, 0.25f, 0.42f, Color.black, false);
            m.Brass = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, BrassMaterialPath, BrassBase, 0.30f, 0.60f, Color.black, false);
            m.Chain = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, ChainMaterialPath, ChainBase, 0.25f, 0.30f, Color.black, false);
            m.Bone = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, BoneMaterialPath, BoneBase, 0f, 0.30f, Color.black, false);
            m.Amber = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, AmberMaterialPath, AmberBase, 0f, 0.70f, AmberEmission, true);
            return m;
        }

        // ---------------------------------------------------------------- clips.json (C3's published contract)

        [Serializable]
        private sealed class ClipsJson
        {
            public string defaultClip = "";
            public ClipRow[] clips = Array.Empty<ClipRow>();
        }

        [Serializable]
        private sealed class ClipRow
        {
            public string name = "";
            public int ticks = 0;
            public bool loop = false;
            public int contactTick = -1;
            public int contactEndTick = -1;
            public string attackId = "";
            public string rootMotionPolicy = "";
        }

        public struct ClipFacts
        {
            public string Name;
            public int Ticks;
            public bool Loop;
            /// <summary>Inclusive first active frame, or -1 for a clip with no authored contact window.</summary>
            public int ContactTick;
            public int ContactEndTick;
            public string AttackId;
        }

        /// <summary>Reads C3's published clip inventory. Empty (with a warning) when the file is absent.</summary>
        public static Dictionary<string, ClipFacts> ReadClipFacts(ContentContext ctx, string what)
        {
            Dictionary<string, ClipFacts> byName = new Dictionary<string, ClipFacts>(StringComparer.Ordinal);
            string full = FullPath(ClipsJsonPath);
            if (!File.Exists(full))
            {
                if (ctx != null) ctx.Warn(what + ": " + ClipsJsonPath + " is absent; loop flags and contact ticks are unknown");
                return byName;
            }
            ClipsJson parsed;
            try
            {
                parsed = JsonUtility.FromJson<ClipsJson>(File.ReadAllText(full));
            }
            catch (Exception ex)
            {
                if (ctx != null) ctx.Warn(what + ": " + ClipsJsonPath + " could not be parsed (" + ex.Message + ")");
                return byName;
            }
            if (parsed == null || parsed.clips == null) return byName;
            for (int i = 0; i < parsed.clips.Length; i++)
            {
                ClipRow r = parsed.clips[i];
                if (r == null || string.IsNullOrEmpty(r.name)) continue;
                byName[r.name] = new ClipFacts
                {
                    Name = r.name,
                    Ticks = r.ticks,
                    Loop = r.loop,
                    ContactTick = r.contactTick,
                    ContactEndTick = r.contactEndTick,
                    AttackId = r.attackId ?? "",
                };
            }
            return byName;
        }

        /// <summary>
        /// The authored ground speed of each gait clip, from clips.json's `locomotion` block ("clips are authored in
        /// place; scale playback by (motor speed / metresPerSecond) to kill foot slide"). JsonUtility cannot express a
        /// dictionary, and this block is a dictionary, so it is read with a small ordered scan rather than a schema.
        /// Keys are the clip names without the `morrowfang_` prefix, exactly as clips.json spells them.
        /// </summary>
        public static Dictionary<string, float> ReadLocomotionSpeeds(ContentContext ctx, string what)
        {
            Dictionary<string, float> speeds = new Dictionary<string, float>(StringComparer.Ordinal);
            string full = FullPath(ClipsJsonPath);
            if (!File.Exists(full)) return speeds;
            string text;
            try { text = File.ReadAllText(full); }
            catch (Exception ex) { if (ctx != null) ctx.Warn(what + ": " + ClipsJsonPath + " unreadable (" + ex.Message + ")"); return speeds; }

            int block = text.IndexOf("\"locomotion\"", StringComparison.Ordinal);
            if (block < 0) return speeds;
            string[] gaits = { "walk_loop", "trot_loop", "run_loop", "strafe_l_loop", "strafe_r_loop", "back_loop" };
            for (int g = 0; g < gaits.Length; g++)
            {
                int key = text.IndexOf("\"" + gaits[g] + "\"", block, StringComparison.Ordinal);
                if (key < 0) continue;
                int mps = text.IndexOf("\"metresPerSecond\"", key, StringComparison.Ordinal);
                if (mps < 0) continue;
                int colon = text.IndexOf(':', mps);
                if (colon < 0) continue;
                int end = colon + 1;
                while (end < text.Length && (char.IsDigit(text[end]) || text[end] == '.' || text[end] == '-' || text[end] == '+'
                    || text[end] == 'e' || text[end] == 'E' || char.IsWhiteSpace(text[end]))) end++;
                float value;
                if (float.TryParse(text.Substring(colon + 1, end - colon - 1).Trim(), System.Globalization.NumberStyles.Float,
                        CultureInfo.InvariantCulture, out value) && value > 0f)
                    speeds[gaits[g]] = value;
            }
            return speeds;
        }

        /// <summary>FBX takes are named "object|action"; the last token is the clip (BLENDER_PIPELINE report, PlayerPrefabGenerator precedent).</summary>
        public static string NormalizeClipName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int bar = raw.LastIndexOf('|');
            return bar >= 0 ? raw.Substring(bar + 1) : raw;
        }

        // ---------------------------------------------------------------- the generator

        [ContentGenerator(205, Name = "MorrowfangArtImport")]
        public static void Generate(ContentContext ctx)
        {
            Mats mats = EnsureMaterials(ctx);
            if (!mats.Complete)
            {
                ctx.Error("MorrowfangArtImport: authored materials could not be created (no URP Lit / Standard shader)");
                return;
            }

            ModelImporter importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
            {
                ctx.Warn("MorrowfangArtImport: " + ModelPath + " is absent; the prefab generator falls back to placeholder primitives");
                return;
            }

            Dictionary<string, ClipFacts> facts = ReadClipFacts(ctx, "MorrowfangArtImport");
            string signature = Configure(ctx, importer, mats, facts);
            if (string.Equals(importer.userData, signature, StringComparison.Ordinal))
            {
                ctx.Add(ModelPath, "import settings already current (" + importer.clipAnimations.Length + " clips)");
            }
            else
            {
                importer.userData = signature;
                importer.SaveAndReimport();
                ctx.Add(ModelPath, "reimported: Generic rig, avatar from this model, compression off, "
                    + importer.clipAnimations.Length + " named clips, " + SlotMap.Length + " explicit material remaps");
            }

            ReportBindings(ctx, importer, facts);
        }

        /// <summary>Applies every setting and returns the signature that describes them (stored in userData so a no-op run does not reimport 29.8 MB).</summary>
        private static string Configure(ContentContext ctx, ModelImporter importer, Mats mats, Dictionary<string, ClipFacts> facts)
        {
            // Rig. Generic, not Humanoid: C3's rig is bw_rig_type "quadruped" (D-022 ruling 3). optimizeGameObjects stays
            // OFF because the 13 Hit_* sockets must survive as real Transforms — they are the hit-capsule chain a future
            // HitShapeBaker pass samples, and an optimised hierarchy would delete them.
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.importConstraints = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = false;
            importer.weldVertices = false;          // rigid single-influence skinning: welding would merge parts across bones
            importer.useFileScale = true;
            importer.sortHierarchyByName = false;   // keep the exported bone order

            // Animation fidelity. D-021 measured all 45 clips at 0.000 deg on the exported FBX; keyframe reduction at the
            // default 0.5 deg tolerance would spend that budget on contact poses the player is watching for four frames.
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.resampleCurves = true;

            // Materials. ImportViaMaterialDescription + an explicit remap per source slot IS the "published slot mapping"
            // D-022 requires: nothing is searched for and nothing is matched by coincidence.
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            ApplyRemaps(ctx, importer, mats);

            ModelImporterClipAnimation[] clips = BuildClipAnimations(ctx, importer, facts);
            importer.clipAnimations = clips;

            System.Text.StringBuilder sig = new System.Text.StringBuilder(512);
            sig.Append("bw.morrowfang.import/3;generic;avatar;compOff;");
            for (int i = 0; i < SlotMap.Length; i++) sig.Append(SlotMap[i].Key).Append('>').Append(SlotMap[i].Value).Append(';');
            sig.Append("clips=").Append(clips.Length).Append(';');
            for (int i = 0; i < clips.Length; i++) sig.Append(clips[i].name).Append(clips[i].loopTime ? "L" : "-").Append(',');
            return sig.ToString();
        }

        private static void ApplyRemaps(ContentContext ctx, ModelImporter importer, Mats mats)
        {
            Dictionary<string, Material> wanted = new Dictionary<string, Material>(StringComparer.Ordinal);
            for (int i = 0; i < SlotMap.Length; i++)
            {
                Material m = AssetDatabase.LoadAssetAtPath<Material>(SlotMap[i].Value);
                if (m == null)
                {
                    ctx.Error("MorrowfangArtImport: slot '" + SlotMap[i].Key + "' maps to " + SlotMap[i].Value + " which does not exist");
                    continue;
                }
                wanted[SlotMap[i].Key] = m;
            }
            // Drop any remap this table does not name, so a stale binding from an earlier run cannot survive.
            Dictionary<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> existing = importer.GetExternalObjectMap();
            List<AssetImporter.SourceAssetIdentifier> stale = new List<AssetImporter.SourceAssetIdentifier>();
            foreach (KeyValuePair<AssetImporter.SourceAssetIdentifier, UnityEngine.Object> kv in existing)
            {
                if (kv.Key.type != typeof(Material)) continue;
                Material target;
                if (!wanted.TryGetValue(kv.Key.name, out target) || kv.Value != target) stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++) importer.RemoveRemap(stale[i]);
            foreach (KeyValuePair<string, Material> kv in wanted)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            if (mats.Chain != null && AssetDatabase.GetAssetPath(mats.Chain) == UnboundMaterialPath) { /* reported below */ }
        }

        /// <summary>
        /// One named clip per FBX take, renamed from "morrowfang|morrowfang_x" to "morrowfang_x" so the Animator state,
        /// the clip and <c>MorrowfangDataGenerator.ClipNameFor</c> all spell the same string, with the loop flag taken
        /// from C3's clips.json rather than guessed from the name.
        /// </summary>
        private static ModelImporterClipAnimation[] BuildClipAnimations(ContentContext ctx, ModelImporter importer, Dictionary<string, ClipFacts> facts)
        {
            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                ctx.Warn("MorrowfangArtImport: the FBX declares no animation takes");
                return Array.Empty<ModelImporterClipAnimation>();
            }
            List<ModelImporterClipAnimation> outClips = new List<ModelImporterClipAnimation>(takes.Length);
            int looped = 0;
            for (int i = 0; i < takes.Length; i++)
            {
                ModelImporterClipAnimation c = takes[i];
                string name = NormalizeClipName(string.IsNullOrEmpty(c.takeName) ? c.name : c.takeName);
                c.name = name;
                ClipFacts f;
                bool loop = facts.TryGetValue(name, out f) && f.Loop;
                c.loopTime = loop;
                c.loopPose = false;
                c.lockRootRotation = false;
                c.lockRootHeightY = false;
                c.lockRootPositionXZ = false;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                if (loop) looped++;
                outClips.Add(c);
            }
            if (ctx.Verbose) Debug.Log("[Content] MorrowfangArtImport: " + outClips.Count + " clips, " + looped + " looping");
            return outClips.ToArray();
        }

        /// <summary>Everything a reader of the run report needs to see the seam: what bound, what did not, and what is left over.</summary>
        private static void ReportBindings(ContentContext ctx, ModelImporter importer, Dictionary<string, ClipFacts> facts)
        {
            HashSet<string> sourceSlots = ScanSourceMaterialSlots();

            for (int i = 0; i < SlotMap.Length; i++)
                if (sourceSlots.Count > 0 && !sourceSlots.Contains(SlotMap[i].Key))
                    ctx.Error("MorrowfangArtImport: the slot mapping names '" + SlotMap[i].Key + "' but the FBX has no such material slot");

            foreach (string slot in sourceSlots)
            {
                bool mapped = false;
                for (int i = 0; i < SlotMap.Length; i++) if (SlotMap[i].Key == slot) { mapped = true; break; }
                if (!mapped) ctx.Error("MorrowfangArtImport: FBX slot '" + slot + "' is not in the published slot mapping (D-022); it would import as an embedded material");
            }

            // The authored material D-022 named that the delivered art gives nothing to bind to. Stated every run.
            ctx.Warn("MorrowfangArtImport: " + Path.GetFileNameWithoutExtension(UnboundMaterialPath) + " is authored (D-022) but the delivered FBX "
                + "has no chain slot — C3 authored the chain inside m_morrowfang_iron, so the chain currently renders as iron. "
                + "Closing this needs a Blender rebuild that splits the chain faces into their own slot; see the F1 shared-contract request.");

            // The default state is asserted in four places (C3 report §3) and this is the fourth.
            if (facts.Count > 0 && !facts.ContainsKey(DefaultClip))
                ctx.Error("MorrowfangArtImport: clips.json does not carry '" + DefaultClip + "'; the encounter has no resting state to boot into");
        }

        /// <summary>
        /// The material slot names the FBX itself declares, read off the file. `ModelImporter` exposes the remap map but
        /// not the source list in 6000.3, and the imported renderers cannot answer the question either — once the remap
        /// lands they carry the PROJECT material's name, so a slot the mapping forgot would look identical to one it
        /// covered. Reading the asset is the only way to catch "the FBX grew a sixth slot" before it renders wrong.
        /// </summary>
        public static HashSet<string> ScanSourceMaterialSlots()
        {
            HashSet<string> slots = new HashSet<string>(StringComparer.Ordinal);
            string full = FullPath(ModelPath);
            if (!File.Exists(full)) return slots;
            byte[] needle = System.Text.Encoding.ASCII.GetBytes("m_morrowfang_");
            byte[] data;
            try { data = File.ReadAllBytes(full); }
            catch (Exception) { return slots; }
            for (int i = 0; i + needle.Length < data.Length; i++)
            {
                bool match = true;
                for (int n = 0; n < needle.Length; n++) if (data[i + n] != needle[n]) { match = false; break; }
                if (!match) continue;
                int end = i + needle.Length;
                while (end < data.Length && data[end] >= (byte)'a' && data[end] <= (byte)'z') end++;
                if (end > i + needle.Length) slots.Add(System.Text.Encoding.ASCII.GetString(data, i, end - i));
                i = end - 1;
            }
            return slots;
        }

        public static string FullPath(string assetPath)
        {
            string root = Path.GetDirectoryName(Application.dataPath) ?? "";
            return Path.Combine(root, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        public static string F2(float v) => v.ToString("F2", CultureInfo.InvariantCulture);

        [MenuItem("Bellwrought/Content/Reimport Morrowfang Art")]
        private static void MenuReimport()
        {
            ContentContext ctx = new ContentContext(Path.GetDirectoryName(Application.dataPath), true);
            Generate(ctx);
            Debug.Log("[Content] MorrowfangArtImport: " + ctx.Generated + " item(s), " + ctx.Warnings + " warning(s), " + ctx.Errors + " error(s)");
        }
    }
}
