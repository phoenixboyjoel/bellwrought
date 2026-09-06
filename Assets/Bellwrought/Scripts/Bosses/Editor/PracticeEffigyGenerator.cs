// Bellwrought.Bosses.Editor — code-authored content for the Practice Effigy (D-017: scenes/prefabs/data are generated, never
// hand-authored). Discovered by Bellwrought.Editor.ContentCommands.Regenerate:
//   order 100  PracticeEffigyData   → Assets/Bellwrought/Data/Bosses/BossBalance.asset + Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset
//   order 200  PracticeEffigyPrefab → Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab (B6's Combat Lab loads this path)
//                                    + Prefabs/Bosses/Materials/m_effigy_{stone,iron,brass,wax,ember}.mat (authored URP Lit materials)
// Data assets are created with BALANCE.md starting values and validated (never clobbered) on later runs so tuning survives; assets
// older than PracticeEffigyDefinition.CurrentDataVersion are migrated field-by-field (fix wave 2: refill, hurtboxes, pose numbers).
// The prefab is rebuilt deterministically every run (same hierarchy, same component values), keeping its GUID.
//
// Fix wave 2 (critic cycle 1 defect 9 / 28.2 gate "no placeholder/default material"): every renderer carries an authored material
// (A5 §1.5 bands: iron Y≈0.10 metallic, brass Y≈0.21 warm metallic, stone Y≈0.18, wax Y≈0.47, one ember emitter), and the stack
// gets a silhouette feature that reads at 1080p (a 1.6 m headstock/yoke beam ≥ 0.12 m thick with an asymmetric hanger + finial, a
// wax collar, three candle stubs with embers on the right shoulder, wax drips down the front-right). Primitives stay (allowed
// this fencepost); the generator refuses to save a prefab that still references a package/built-in material.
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
        public const string MaterialFolder = PrefabFolder + "/Materials";
        public const string StoneMaterialPath = MaterialFolder + "/m_effigy_stone.mat";
        public const string IronMaterialPath = MaterialFolder + "/m_effigy_iron.mat";
        public const string BrassMaterialPath = MaterialFolder + "/m_effigy_brass.mat";
        public const string WaxMaterialPath = MaterialFolder + "/m_effigy_wax.mat";
        public const string EmberMaterialPath = MaterialFolder + "/m_effigy_ember.mat";
        public const int EffigyCombatantId = 2;

        /// <summary>Pivot (Visual-parent space) the broken pose tilts about: half-way to the plinth's front edge so the bell settles, not lifts.</summary>
        public static readonly Vector3 PosePivot = new Vector3(0f, 0f, 0.3f);
        /// <summary>Idle ember emission (HDR, above the D-016 bloom threshold 1.2 so the candles read as light); ×brokenEmberBoost while broken.</summary>
        public static readonly Color EmberIdleEmission = new Color(2.2f, 0.95f, 0.35f, 1f);

        // A5 §1.5 base-colour bands (sRGB relative luminance): iron Y 0.06–0.18 cool, brass Y 0.15–0.35 warm, stone Y 0.10–0.45,
        // wax Y 0.35–0.50. Iron and brass are authored near the TOP of their bands on purpose: §1.5 warns "metallic darkens"
        // (iron metallic 0.70, brass 0.85), critic cycle 1 measured the effigy rendering at Y 0.13 on a floor lit to Y 0.03, and
        // A5 §28 cat. 27 wants the boss accent ≥ 3:1 against the floor. Authoring mid-band would have made the fix darker than the
        // default material it replaces. Lit reads must be re-measured from the cycle-2 captures (the floor lift and the D-016 edge
        // pass are not in this domain), and these are starting values until then.
        private static readonly Color IronBase = Hex(0x66, 0x75, 0x7D);    // Y 0.170, cool  (band top 0.18)
        private static readonly Color BrassBase = Hex(0xBC, 0x95, 0x50);   // Y 0.328, warm  (band top 0.35) — the crown/finial accent
        private static readonly Color StoneBase = Hex(0x7A, 0x74, 0x68);   // Y 0.176
        private static readonly Color WaxBase = Hex(0xC9, 0xB5, 0x8F);     // Y 0.474
        private static readonly Color EmberBase = Hex(0x3A, 0x1A, 0x12);   // Y 0.017, dark under the glow

        private struct EffigyMaterials
        {
            public Material Stone, Iron, Brass, Wax, Ember;
            public bool Complete => Stone != null && Iron != null && Brass != null && Wax != null && Ember != null;
        }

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
                ctx.Add(DefinitionAssetPath, "created with BALANCE §4 / Practice Effigy §7 starting values (dataVersion " + PracticeEffigyDefinition.CurrentDataVersion + ")");
            }
            else if (def.ApplyFixWave2Defaults())
            {
                ctx.Add(DefinitionAssetPath, "migrated to dataVersion " + PracticeEffigyDefinition.CurrentDataVersion
                    + ": health refill 10 s + 3 s post-window grace, hurtboxes re-authored (body first, leg top ≤ " + PracticeEffigyDefinition.MaxLegHurtboxTopMetres + " m), broken-state pose numbers; every other value kept");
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
            EnsureFolder(MaterialFolder);

            EffigyMaterials mats = EnsureMaterials(ctx);
            if (!mats.Complete)
            {
                ctx.Error("PracticeEffigyPrefab: authored materials could not be created (no URP Lit / Standard shader found); refusing to build a prefab on default materials (28.2 gate)");
                return;
            }

            GameObject root = new GameObject("PracticeEffigy");
            try
            {
                PracticeEffigy effigy = root.AddComponent<PracticeEffigy>();
                effigy.SetDefinition(def, EffigyCombatantId);

                // Visual stack: a bell-like effigy hung from a headstock — stone plinth, iron bell body, wax collar, brass crown, iron yoke with an
                // asymmetric hanger + brass finial, three wax candle stubs with embers on the right shoulder, wax drips front-right. Primitives only
                // (F1); no colliders (hit truth is the hurtbox capsule track on the definition, D-006; PhysX never participates in hit detection).
                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);
                Transform v = visual.transform;

                AddPrimitive(v, "Base_Stone", PrimitiveType.Cylinder, new Vector3(0f, 0.20f, 0f), new Vector3(1.2f, 0.20f, 1.2f), Quaternion.identity, mats.Stone);
                AddPrimitive(v, "Rim_Iron", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(1.0f, 0.12f, 1.0f), Quaternion.identity, mats.Iron);
                AddPrimitive(v, "Body_Iron", PrimitiveType.Capsule, new Vector3(0f, 1.15f, 0f), new Vector3(1.0f, 0.60f, 1.0f), Quaternion.identity, mats.Iron);
                AddPrimitive(v, "Collar_Wax", PrimitiveType.Cylinder, new Vector3(0f, 1.52f, 0f), new Vector3(0.98f, 0.05f, 0.98f), Quaternion.identity, mats.Wax);
                AddPrimitive(v, "Shoulder_Iron", PrimitiveType.Sphere, new Vector3(0f, 1.70f, 0f), new Vector3(0.8f, 0.50f, 0.8f), Quaternion.identity, mats.Iron);
                AddPrimitive(v, "Crown_Brass", PrimitiveType.Sphere, new Vector3(0f, 1.95f, 0f), new Vector3(0.6f, 0.6f, 0.6f), Quaternion.identity, mats.Brass);
                AddPrimitive(v, "Clapper_Brass", PrimitiveType.Cylinder, new Vector3(0f, 0.52f, 0.42f), new Vector3(0.12f, 0.22f, 0.12f), Quaternion.identity, mats.Brass);

                // silhouette feature (A5 §1.2: silhouette-critical features ≥ 0.12 m; asymmetry on top surfaces, the surfaces the 52° camera sees most)
                AddPrimitive(v, "Yoke_Iron", PrimitiveType.Cube, new Vector3(0f, 2.34f, 0f), new Vector3(1.6f, 0.14f, 0.22f), Quaternion.identity, mats.Iron);
                AddPrimitive(v, "Yoke_Hanger_Iron", PrimitiveType.Cube, new Vector3(-0.68f, 2.12f, 0f), new Vector3(0.12f, 0.30f, 0.12f), Quaternion.identity, mats.Iron);
                AddPrimitive(v, "Yoke_Finial_Brass", PrimitiveType.Sphere, new Vector3(0.74f, 2.36f, 0f), new Vector3(0.22f, 0.22f, 0.22f), Quaternion.identity, mats.Brass);

                Renderer[] embers = new Renderer[3];
                embers[0] = AddCandle(v, 1, new Vector3(0.30f, 1.86f, 0.16f), 0.09f, 0.11f, mats.Wax, mats.Ember);
                embers[1] = AddCandle(v, 2, new Vector3(0.40f, 1.80f, -0.04f), 0.08f, 0.09f, mats.Wax, mats.Ember);
                embers[2] = AddCandle(v, 3, new Vector3(0.20f, 1.90f, 0.32f), 0.07f, 0.08f, mats.Wax, mats.Ember);
                AddPrimitive(v, "Drip_Wax_1", PrimitiveType.Capsule, new Vector3(0.44f, 1.05f, 0.26f), new Vector3(0.07f, 0.22f, 0.07f), Quaternion.Euler(0f, 0f, -8f), mats.Wax);
                AddPrimitive(v, "Drip_Wax_2", PrimitiveType.Capsule, new Vector3(0.36f, 0.90f, 0.40f), new Vector3(0.06f, 0.16f, 0.06f), Quaternion.Euler(6f, 0f, -4f), mats.Wax);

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

                // broken-state presentation + the Lab's IPracticeScenario, both on the root so scene generators find them by GetComponent
                PracticeEffigyPose pose = root.AddComponent<PracticeEffigyPose>();
                pose.Configure(effigy, v, PosePivot, embers, EmberIdleEmission);
                PracticeEffigyScenario scenario = root.AddComponent<PracticeEffigyScenario>();
                scenario.Configure(effigy, Vector3.zero, PracticeEffigyScenario.DefaultArenaRadius, PracticeEffigyScenario.DefaultEdgeInsetMetres, PracticeEffigyScenario.DefaultStandoffMetres);

                // 28.2 gate: no renderer may reference a package / built-in material
                int renderers = 0, bad = 0;
                Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    renderers++;
                    Material m = all[i].sharedMaterial;
                    string path = m != null ? AssetDatabase.GetAssetPath(m) : "";
                    if (m == null || !path.StartsWith("Assets/"))
                    {
                        bad++;
                        ctx.Error("PracticeEffigyPrefab: '" + all[i].name + "' uses " + (m == null ? "no material" : "a default material (" + path + ")"));
                    }
                }
                if (bad > 0) return;

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
                if (!ok) ctx.Error("PracticeEffigyPrefab: SaveAsPrefabAsset failed for " + PrefabPath);
                else ctx.Add(PrefabPath, "rebuilt (" + renderers + " renderers on 5 authored materials, " + def.hurtboxes.Length + " hurtboxes, PracticeEffigyPose + PracticeEffigyScenario, PracticeEffigy → " + Path.GetFileName(DefinitionAssetPath) + ")");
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

        // ---------------------------------------------------------------- materials

        private static EffigyMaterials EnsureMaterials(ContentContext ctx)
        {
            EffigyMaterials m = new EffigyMaterials();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                lit = Shader.Find("Standard");
                if (lit != null) ctx.Warn("PracticeEffigyPrefab: 'Universal Render Pipeline/Lit' not found; effigy materials use 'Standard' (check the URP package)");
            }
            if (lit == null) return m;
            m.Stone = EnsureMaterial(ctx, lit, StoneMaterialPath, StoneBase, 0f, 0.18f, Color.black, false);
            m.Iron = EnsureMaterial(ctx, lit, IronMaterialPath, IronBase, 0.70f, 0.45f, Color.black, false);
            m.Brass = EnsureMaterial(ctx, lit, BrassMaterialPath, BrassBase, 0.85f, 0.55f, Color.black, false);
            m.Wax = EnsureMaterial(ctx, lit, WaxMaterialPath, WaxBase, 0f, 0.45f, Color.black, false);
            m.Ember = EnsureMaterial(ctx, lit, EmberMaterialPath, EmberBase, 0f, 0.30f, EmberIdleEmission, true);
            return m;
        }

        /// <summary>Create-or-update an authored URP Lit material (deterministic values every run; GUID kept).</summary>
        private static Material EnsureMaterial(ContentContext ctx, Shader shader, string path, Color baseColor, float metallic, float smoothness, Color emission, bool emissive)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = false;
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
                created = true;
            }
            else if (mat.shader != shader) mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_WorkflowMode")) mat.SetFloat("_WorkflowMode", 1f);   // URP Lit metallic workflow
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            ctx.Add(path, (created ? "created" : "updated") + " (" + shader.name + ")");
            return mat;
        }

        private static Color Hex(int r, int g, int b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        // ---------------------------------------------------------------- primitives

        private static Renderer AddCandle(Transform parent, int index, Vector3 localPosition, float radius, float halfHeight, Material wax, Material ember)
        {
            AddPrimitive(parent, "Candle_Wax_" + index, PrimitiveType.Cylinder, localPosition, new Vector3(radius, halfHeight, radius), Quaternion.identity, wax);
            float emberRadius = radius * 0.8f;
            GameObject e = AddPrimitive(parent, "Ember_" + index, PrimitiveType.Sphere, localPosition + new Vector3(0f, halfHeight + emberRadius * 0.4f, 0f), new Vector3(emberRadius, emberRadius, emberRadius), Quaternion.identity, ember);
            return e.GetComponent<Renderer>();
        }

        private static GameObject AddPrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            return go;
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
