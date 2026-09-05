// Bellwrought.Bosses.Editor — code-authored content for the Practice Effigy (D-017: scenes/prefabs/data are generated, never
// hand-authored). Discovered by Bellwrought.Editor.ContentCommands.Regenerate:
//   order 100  PracticeEffigyData   → Assets/Bellwrought/Data/Bosses/BossBalance.asset + Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset
//   order 200  PracticeEffigyPrefab → Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab (B6's Combat Lab loads this path)
// Data assets are created with BALANCE.md starting values and validated (never clobbered) on later runs so tuning survives;
// the prefab is rebuilt deterministically every run (same hierarchy, same component values), keeping its GUID.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Bosses.Editor
{
    public static class PracticeEffigyGenerator
    {
        public const string DataRoot = "Assets/Bellwrought/Data/Bosses";
        public const string EffigyDataFolder = DataRoot + "/PracticeEffigy";
        public const string BalanceAssetPath = DataRoot + "/BossBalance.asset";
        public const string DefinitionAssetPath = EffigyDataFolder + "/PracticeEffigyDefinition.asset";
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Bosses";
        public const string PrefabPath = PrefabFolder + "/PracticeEffigy.prefab";
        public const int EffigyCombatantId = 2;

        [ContentGenerator(100, Name = "PracticeEffigyData")]
        public static void GenerateData(ContentContext ctx)
        {
            EnsureFolder(DataRoot);
            EnsureFolder(EffigyDataFolder);
            List<string> problems = new List<string>();

            BossBalanceDefinition balance = AssetDatabase.LoadAssetAtPath<BossBalanceDefinition>(BalanceAssetPath);
            if (balance == null)
            {
                balance = ScriptableObject.CreateInstance<BossBalanceDefinition>();
                AssetDatabase.CreateAsset(balance, BalanceAssetPath);
                ctx.Add(BalanceAssetPath, "created with BALANCE.md starting values");
            }
            else
            {
                ctx.Add(BalanceAssetPath, "validated (existing values kept)");
            }
            balance.Validate(problems);

            PracticeEffigyDefinition def = AssetDatabase.LoadAssetAtPath<PracticeEffigyDefinition>(DefinitionAssetPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
                AssetDatabase.CreateAsset(def, DefinitionAssetPath);
                ctx.Add(DefinitionAssetPath, "created with BALANCE §4 / Morrowfang §7 starting values");
            }
            else
            {
                ctx.Add(DefinitionAssetPath, "validated (existing values kept)");
            }
            def.Validate(problems);

            for (int i = 0; i < problems.Count; i++) ctx.Error("PracticeEffigyData: " + problems[i]);
            EditorUtility.SetDirty(balance);
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
        }

        [ContentGenerator(200, Name = "PracticeEffigyPrefab")]
        public static void GeneratePrefab(ContentContext ctx)
        {
            PracticeEffigyDefinition def = AssetDatabase.LoadAssetAtPath<PracticeEffigyDefinition>(DefinitionAssetPath);
            if (def == null)
            {
                ctx.Error("PracticeEffigyPrefab: definition missing at " + DefinitionAssetPath + " (PracticeEffigyData runs first at order 100)");
                return;
            }
            EnsureFolder("Assets/Bellwrought/Prefabs");
            EnsureFolder(PrefabFolder);

            GameObject root = new GameObject("PracticeEffigy");
            try
            {
                PracticeEffigy effigy = root.AddComponent<PracticeEffigy>();
                effigy.SetDefinition(def, EffigyCombatantId);

                // Visual stack: a bell-like effigy — stone plinth, iron bell body, brass crown. Primitives only (F1); no colliders
                // (hit truth is the baked hurtbox capsule track on the definition, D-006; PhysX never participates in hit detection).
                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);

                AddPrimitive(visual.transform, "Base_Stone", PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(1.2f, 0.2f, 1.2f));
                AddPrimitive(visual.transform, "Rim_Iron", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(1.0f, 0.12f, 1.0f));
                AddPrimitive(visual.transform, "Body_Iron", PrimitiveType.Capsule, new Vector3(0f, 1.15f, 0f), new Vector3(1.0f, 0.6f, 1.0f));
                AddPrimitive(visual.transform, "Shoulder_Iron", PrimitiveType.Sphere, new Vector3(0f, 1.7f, 0f), new Vector3(0.8f, 0.5f, 0.8f));
                AddPrimitive(visual.transform, "Crown_Brass", PrimitiveType.Sphere, new Vector3(0f, 1.95f, 0f), new Vector3(0.6f, 0.6f, 0.6f));
                AddPrimitive(visual.transform, "Clapper_Brass", PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0.35f), new Vector3(0.12f, 0.25f, 0.12f));

                // Hurtbox capsule track authored in data (definition.hurtboxes); mirrored here as named empties so the Frame Lab can gizmo them.
                GameObject hurt = new GameObject("Hurtboxes");
                hurt.transform.SetParent(root.transform, false);
                for (int i = 0; i < def.hurtboxes.Length; i++)
                {
                    HurtboxCapsule h = def.hurtboxes[i];
                    GameObject a = new GameObject("hurtbox_" + h.id + "_a");
                    a.transform.SetParent(hurt.transform, false);
                    a.transform.localPosition = h.a;
                    GameObject b = new GameObject("hurtbox_" + h.id + "_b");
                    b.transform.SetParent(hurt.transform, false);
                    b.transform.localPosition = h.b;
                }

                GameObject lockPoint = new GameObject("LockOn");
                lockPoint.transform.SetParent(root.transform, false);
                lockPoint.transform.localPosition = new Vector3(0f, def.chestHeight, 0f);

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
                if (!ok) ctx.Error("PracticeEffigyPrefab: SaveAsPrefabAsset failed for " + PrefabPath);
                else ctx.Add(PrefabPath, "rebuilt (" + (6 + def.hurtboxes.Length * 2 + 2) + " children, PracticeEffigy → " + Path.GetFileName(DefinitionAssetPath) + ")");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Editor menu: validate every boss data asset in the project (BossDefinition, PhaseDefinition, BranchDefinition, PracticeEffigyDefinition, BossBalanceDefinition).</summary>
        [MenuItem("Bellwrought/Bosses/Validate Boss Data")]
        public static void ValidateAllMenu()
        {
            List<string> problems = new List<string>();
            int assets = ValidateAll(problems);
            if (problems.Count == 0) Debug.Log("[Boss] validated " + assets + " boss data asset(s): 0 problems");
            else
            {
                for (int i = 0; i < problems.Count; i++) Debug.LogWarning("[Boss] " + problems[i]);
                Debug.LogWarning("[Boss] validated " + assets + " boss data asset(s): " + problems.Count + " problem(s)");
            }
        }

        public static int ValidateAll(List<string> problems)
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:BossBalanceDefinition"))
            {
                BossBalanceDefinition a = AssetDatabase.LoadAssetAtPath<BossBalanceDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) { a.Validate(problems); count++; }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:PracticeEffigyDefinition"))
            {
                PracticeEffigyDefinition a = AssetDatabase.LoadAssetAtPath<PracticeEffigyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) { a.Validate(problems); count++; }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:BossDefinition"))
            {
                BossDefinition a = AssetDatabase.LoadAssetAtPath<BossDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (a != null) { a.Validate(problems); count++; }
            }
            return count;
        }

        private static void AddPrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
