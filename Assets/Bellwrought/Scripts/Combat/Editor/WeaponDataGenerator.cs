// Bellwrought.Combat.Editor — [ContentGenerator(100)]: compiles Data/Weapons/attacks.json (the single source of truth
// mirroring ATTACK_CATALOG/BALANCE) into CombatRules, PlayerBaseline, three WeaponDefinitions and every
// AttackDefinition asset under Data/Weapons/<weapon|player>/, binds imported clips by name (V-1/V-2), synthesizes
// placeholder capsule tracks where no baked track exists, and validates the catalog (ticks, windows, guard pressure).
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Combat.Editor
{
    public static class WeaponDataGenerator
    {
        public const string DataRoot = "Assets/Bellwrought/Data/Weapons";
        public const string JsonAssetPath = DataRoot + "/attacks.json";
        public const string PlayerArtRoot = "Assets/Bellwrought/Art/Generated/Player";

        /// <summary>One imported AnimationClip, by normalized name. Public because HitShapeBaker samples the same clips.</summary>
        public sealed class ClipInfo
        {
            public string Name;
            public float Length;
            public float FrameRate;
            public int CurveCount;
            public string Path;
            /// <summary>The clip itself; HitShapeBaker samples it on the rig (F1-08).</summary>
            public AnimationClip Clip;
        }

        [ContentGenerator(100, Name = "WeaponData")]
        public static void Generate(ContentContext ctx)
        {
            string jsonPath = Path.Combine(ctx.ProjectRoot, JsonAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(jsonPath))
            {
                ctx.Error("WeaponData: " + JsonAssetPath + " is missing");
                return;
            }
            CatalogFile file;
            try
            {
                file = CatalogLoader.ParseFile(jsonPath);
            }
            catch (Exception ex)
            {
                ctx.Error("WeaponData: attacks.json failed to parse: " + ex.Message);
                return;
            }
            List<string> created = new List<string>();
            CombatCatalog cat = CatalogLoader.Build(file, (type, key) => LoadOrCreate(type, key, created, ctx));

            Dictionary<string, ClipInfo> clips = DiscoverClips(ctx);
            int bound = 0, unbound = 0;
            List<string> problems = new List<string>();
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                ClipInfo clip;
                if (!string.IsNullOrEmpty(d.ClipName) && clips.TryGetValue(d.ClipName, out clip))
                {
                    string hash = AttackValidator.ComputeClipHash(clip.Name, clip.Length, clip.FrameRate, clip.CurveCount);
                    d.SetHitShapes(d.HitShapes, clip.Length, hash);
                    AttackValidator.ValidateClip(d, clip.Name, clip.Length, hash, problems);
                    bound++;
                }
                else
                {
                    unbound++;
                }
            }
            // F1-08 / R-027: hit shapes are BAKED from the rendered weapon's socket motion, so the swept capsule is the
            // blade the player sees. Only what cannot be baked falls back to the arc-swept placeholder, and every
            // fallback is named below rather than hidden in a count.
            HitShapeBaker.Report bake = HitShapeBaker.BakeAll(cat, clips, ctx);
            AttackValidator.ValidateCatalog(cat, problems);
            for (int i = 0; i < problems.Count; i++) ctx.Error("WeaponData: " + problems[i]);

            MarkDirty(cat.Rules); MarkDirty(cat.Player);
            for (int i = 0; i < cat.Weapons.Count; i++) MarkDirty(cat.Weapons[i]);
            for (int i = 0; i < cat.Attacks.Count; i++) MarkDirty(cat.Attacks[i]);

            ctx.Add(AssetDatabase.GetAssetPath(cat.Rules), "combat rules");
            ctx.Add(AssetDatabase.GetAssetPath(cat.Player), "player baseline");
            for (int i = 0; i < cat.Weapons.Count; i++) ctx.Add(AssetDatabase.GetAssetPath(cat.Weapons[i]), "weapon definition");
            for (int i = 0; i < cat.Attacks.Count; i++) ctx.Add(AssetDatabase.GetAssetPath(cat.Attacks[i]), "attack definition");

            if (clips.Count == 0) ctx.Warn("WeaponData: no AnimationClips under " + PlayerArtRoot + " (B4 art not imported yet); clip lengths keep the authored recoveryEnd");
            else if (unbound > 0) ctx.Warn("WeaponData: " + unbound + " attack(s) have no imported clip by name (" + bound + " bound)");
            for (int i = 0; i < bake.Fallbacks.Count; i++)
                ctx.Warn("WeaponData: hit shapes NOT baked, synthesized placeholder kept — " + bake.Fallbacks[i]);
            for (int i = 0; i < bake.ContactNotes.Count; i++)
                ctx.Warn("WeaponData: contact-tick cross-check — " + bake.ContactNotes[i]);
            Debug.Log("[Content] WeaponData: " + cat.Attacks.Count + " attacks, " + cat.Weapons.Count + " weapons, " + created.Count + " new asset(s), "
                + bound + " clip(s) bound, " + problems.Count + " problem(s); hit shapes " + bake.Baked + " baked, "
                + bake.Fallback + " synthesized fallback(s), " + bake.NoShapes + " with no hitting capsules, max socket error "
                + bake.MaxSocketError.ToString("0.######") + " m");
        }

        private static ScriptableObject LoadOrCreate(Type type, string key, List<string> created, ContentContext ctx)
        {
            string path = DataRoot + "/" + key + ".asset";
            ScriptableObject existing = AssetDatabase.LoadAssetAtPath(path, type) as ScriptableObject;
            if (existing != null) return existing;
            string dir = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(dir);
            ScriptableObject so = ScriptableObject.CreateInstance(type);
            so.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(so, path);
            created.Add(path);
            return so;
        }

        private static void EnsureFolder(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
            string leaf = Path.GetFileName(assetFolder);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void MarkDirty(UnityEngine.Object o)
        {
            if (o != null) EditorUtility.SetDirty(o);
        }

        /// <summary>Every AnimationClip under the player art folder (FBX sub-assets included), keyed by clip name.</summary>
        private static Dictionary<string, ClipInfo> DiscoverClips(ContentContext ctx)
        {
            Dictionary<string, ClipInfo> result = new Dictionary<string, ClipInfo>(StringComparer.Ordinal);
            if (!AssetDatabase.IsValidFolder(PlayerArtRoot)) return result;
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { PlayerArtRoot });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                UnityEngine.Object[] all = AssetDatabase.LoadAllAssetRepresentationsAtPath(path);
                if (all == null || all.Length == 0) all = new[] { AssetDatabase.LoadMainAssetAtPath(path) };
                for (int a = 0; a < all.Length; a++)
                {
                    AnimationClip clip = all[a] as AnimationClip;
                    if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                    string name = NormalizeClipName(clip.name);
                    ClipInfo info = new ClipInfo
                    {
                        Name = name,
                        Length = clip.length,
                        FrameRate = clip.frameRate,
                        CurveCount = AnimationUtility.GetCurveBindings(clip).Length,
                        Path = path,
                        Clip = clip,
                    };
                    if (result.ContainsKey(name)) ctx.Warn("WeaponData: duplicate clip name '" + name + "' (" + path + " and " + result[name].Path + ")");
                    result[name] = info;
                }
            }
            return result;
        }

        /// <summary>FBX importer names clips "object|stack|layer"; the matcher accepts the last token (BLENDER_PIPELINE report).</summary>
        public static string NormalizeClipName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int bar = raw.LastIndexOf('|');
            return bar >= 0 ? raw.Substring(bar + 1) : raw;
        }

        [MenuItem("Bellwrought/Content/Regenerate Weapon Data")]
        private static void MenuRegenerate()
        {
            ContentContext ctx = new ContentContext(Path.GetDirectoryName(Application.dataPath), true);
            Generate(ctx);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Content] WeaponData done: " + ctx.Generated + " asset(s), " + ctx.Errors + " error(s), " + ctx.Warnings + " warning(s)");
        }
    }
}
