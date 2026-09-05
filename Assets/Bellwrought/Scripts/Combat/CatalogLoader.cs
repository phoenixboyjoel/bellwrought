// Bellwrought.Combat — compiles attacks.json into definitions. Used by the editor data generator (asset-backed), by
// EditMode tests (in-memory ScriptableObjects, no scene, no AssetDatabase) and by the Python cross-check's C# twin.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Bellwrought.Combat
{
    /// <summary>Produces the definition object for (type, key); the generator maps keys to asset paths, tests call CreateInstance.</summary>
    public delegate ScriptableObject DefinitionFactory(Type type, string key);

    /// <summary>Everything attacks.json compiles to, with lookups. Owns nothing Unity-side beyond the definitions themselves.</summary>
    public sealed class CombatCatalog
    {
        public CatalogFile File;
        public CombatRulesDefinition Rules;
        public PlayerBaselineDefinition Player;
        public readonly List<WeaponDefinition> Weapons = new List<WeaponDefinition>(3);
        public readonly List<AttackDefinition> Attacks = new List<AttackDefinition>(40);
        public AttackDefinition Dodge;
        public AttackDefinition Phial;
        private readonly Dictionary<string, AttackDefinition> _byId = new Dictionary<string, AttackDefinition>(StringComparer.Ordinal);
        private readonly Dictionary<int, AttackDefinition> _byHash = new Dictionary<int, AttackDefinition>();

        public AttackDefinition Find(string id)
        {
            AttackDefinition d;
            return id != null && _byId.TryGetValue(id, out d) ? d : null;
        }

        public AttackDefinition FindByHash(int idHash)
        {
            AttackDefinition d;
            return _byHash.TryGetValue(idHash, out d) ? d : null;
        }

        public WeaponDefinition Weapon(WeaponId id)
        {
            for (int i = 0; i < Weapons.Count; i++) if (Weapons[i].WeaponId == id) return Weapons[i];
            return null;
        }

        /// <summary>The weapon whose id token prefixes the attack id (vigil.* → Vigil Blade); null for player.* rows.</summary>
        public WeaponDefinition WeaponOf(AttackDefinition attack)
        {
            return attack == null ? null : Weapon(attack.Weapon);
        }

        internal void Index(AttackDefinition d)
        {
            _byId[d.Id] = d;
            _byHash[d.IdHash] = d;
        }
    }

    public static class CatalogLoader
    {
        /// <summary>Path of the source file under Application.dataPath.</summary>
        public const string RelativeJsonPath = "Bellwrought/Data/Weapons/attacks.json";

        public static string DefaultJsonPath => Path.Combine(Application.dataPath, RelativeJsonPath.Replace('/', Path.DirectorySeparatorChar));

        public static CatalogFile Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) throw new ArgumentException("attacks.json is empty");
            CatalogFile file = JsonUtility.FromJson<CatalogFile>(json);
            if (file == null) throw new ArgumentException("attacks.json did not parse");
            if (file.weapons == null) file.weapons = Array.Empty<CatalogWeapon>();
            if (file.attacks == null) file.attacks = Array.Empty<CatalogAttack>();
            if (file.rules == null) file.rules = new CatalogRules();
            if (file.player == null) file.player = new CatalogPlayer();
            return file;
        }

        public static CatalogFile ParseFile(string path)
        {
            return Parse(File.ReadAllText(path));
        }

        /// <summary>In-memory build (CreateInstance for every definition). Tracks are synthesized; nothing touches the AssetDatabase.</summary>
        public static CombatCatalog BuildInMemory(CatalogFile file)
        {
            CombatCatalog cat = Build(file, CreateInstanceFactory);
            SynthesizeMissingTracks(cat);
            return cat;
        }

        public static CombatCatalog LoadInMemory(string jsonPath)
        {
            return BuildInMemory(ParseFile(jsonPath));
        }

        private static ScriptableObject CreateInstanceFactory(Type type, string key)
        {
            ScriptableObject so = ScriptableObject.CreateInstance(type);
            so.name = key;
            return so;
        }

        /// <summary>
        /// Applies every row through <paramref name="factory"/>. Keys: "rules/CombatRules", "rules/PlayerBaseline",
        /// "&lt;weaponId&gt;/&lt;weaponId&gt;" for weapons, "&lt;weaponId|player&gt;/&lt;attack id&gt;" for attacks.
        /// </summary>
        public static CombatCatalog Build(CatalogFile file, DefinitionFactory factory)
        {
            if (file == null) throw new ArgumentNullException(nameof(file));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            CombatCatalog cat = new CombatCatalog { File = file };
            cat.Rules = (CombatRulesDefinition)factory(typeof(CombatRulesDefinition), "rules/CombatRules");
            cat.Rules.Apply(file.rules);
            cat.Player = (PlayerBaselineDefinition)factory(typeof(PlayerBaselineDefinition), "rules/PlayerBaseline");
            cat.Player.Apply(file.player);

            for (int i = 0; i < file.attacks.Length; i++)
            {
                CatalogAttack row = file.attacks[i];
                string folder = FolderFor(row);
                AttackDefinition def = (AttackDefinition)factory(typeof(AttackDefinition), folder + "/" + row.id);
                def.Apply(row);
                cat.Attacks.Add(def);
                cat.Index(def);
                if (def.Category == AttackCategory.Dodge) cat.Dodge = def;
                else if (def.Category == AttackCategory.Phial) cat.Phial = def;
            }

            for (int i = 0; i < file.weapons.Length; i++)
            {
                CatalogWeapon w = file.weapons[i];
                WeaponDefinition def = (WeaponDefinition)factory(typeof(WeaponDefinition), w.id + "/" + w.id);
                def.Apply(w);
                AttackDefinition[] arts = new AttackDefinition[w.artParts == null ? 0 : w.artParts.Length];
                for (int a = 0; a < arts.Length; a++) arts[a] = cat.Find(w.artParts[a]);
                def.BindAttacks(cat.Find(w.light1), cat.Find(w.light2), cat.Find(w.light3), cat.Find(w.heavy), cat.Find(w.charged),
                    cat.Find(w.dodgeAttack), cat.Find(w.guardCounter), cat.Find(w.utility), arts);
                cat.Weapons.Add(def);
            }
            return cat;
        }

        /// <summary>Asset sub-folder for a row: the weapon token, "player" for shared rows, or the boss id.</summary>
        public static string FolderFor(CatalogAttack row)
        {
            if (!string.IsNullOrEmpty(row.bossId)) return row.bossId;
            string token = CatalogParse.WeaponToken(CatalogParse.WeaponId(row.weapon));
            return string.IsNullOrEmpty(token) ? "player" : token;
        }

        /// <summary>Gives every attack without a baked track a synthesized placeholder from its weapon chain and arc (D-006 stand-in).</summary>
        public static int SynthesizeMissingTracks(CombatCatalog cat)
        {
            int n = 0;
            for (int i = 0; i < cat.Attacks.Count; i++)
            {
                AttackDefinition d = cat.Attacks[i];
                if (d.HitShapes != null && d.HitShapes.Source == HitShapeSource.Baked) continue;
                WeaponDefinition w = cat.WeaponOf(d);
                HitShapeTrack track = HitShapeSynthesizer.Synthesize(d, w);
                d.SetHitShapes(track, d.ExpectedClipLength, d.ExpectedClipHash);
                n++;
            }
            return n;
        }
    }
}
