// Bellwrought.Bosses.Morrowfang.Editor — the Morrowfang prefab as code (D-017), order 210.
//
// This is PLACEHOLDER GEOMETRY, and it is placeholder on purpose: the model, rig, clips and materials are another agent's
// job. What it is not is arbitrary. It is built to §16.2's required silhouette and §11.6's colour language so that the
// art can be measured against something, and so the fight is walkable and capturable before the art lands:
//
//   long forequarters · low rear body · oversized jaw · one broken ear · heavy collar hanging beneath the throat ·
//   loose chain trailing from the collar · bell clapper visible inside the cracked metal · amber light ONLY within the
//   collar, never through the whole animal · paws large enough to communicate traction and weight
//
// Every renderer carries an authored material; the generator refuses to save a prefab that still references a package or
// built-in material (the §28.2 gate, PracticeEffigyGenerator precedent). Primitives carry no colliders: hit truth is the
// capsule track on the BossDefinition (D-006), and PhysX never participates in hit detection.
using Bellwrought.Core;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangPrefabGenerator
    {
        public const string HideMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_hide.mat";
        public const string IronMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_iron.mat";
        public const string BrassMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_brass.mat";
        public const string AmberMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_amber.mat";
        public const string ChainMaterialPath = MorrowfangIds.MaterialFolder + "/m_morrowfang_chain.mat";

        // §11.6: old brass and sickly amber. A5 §1.5 luminance bands — iron Y 0.06–0.18 cool, brass Y 0.15–0.35 warm.
        // The hide is deliberately the darkest thing in the arena so the brass collar carries the accent contrast; the
        // amber is the ONLY emissive surface on the animal and it lives inside the collar fracture (§16.2).
        private static readonly Color HideBase = MorrowfangEditorPaths.Hex(0x42, 0x3A, 0x32);    // Y ≈ 0.052, blackened hide
        private static readonly Color IronBase = MorrowfangEditorPaths.Hex(0x66, 0x75, 0x7D);    // Y ≈ 0.170, cool exposed braces
        private static readonly Color BrassBase = MorrowfangEditorPaths.Hex(0xBC, 0x95, 0x50);   // Y ≈ 0.328, the collar
        private static readonly Color ChainBase = MorrowfangEditorPaths.Hex(0x55, 0x52, 0x4C);   // Y ≈ 0.093, darkened iron
        private static readonly Color AmberBase = MorrowfangEditorPaths.Hex(0x3A, 0x2A, 0x12);   // dark under the glow
        /// <summary>HDR, above the D-016 bloom threshold of 1.2, so the fracture reads as light and not as a bright decal.</summary>
        public static readonly Color AmberEmission = new Color(2.60f, 1.15f, 0.28f, 1f);

        private struct Mats
        {
            public Material Hide, Iron, Brass, Amber, Chain;
            public bool Complete => Hide != null && Iron != null && Brass != null && Amber != null && Chain != null;
        }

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

            Mats m = EnsureMaterials(ctx);
            if (!m.Complete)
            {
                ctx.Error("MorrowfangPrefab: authored materials could not be created (no URP Lit / Standard shader); refusing to build on default materials (§28.2 gate)");
                return;
            }

            GameObject root = new GameObject("Morrowfang");
            try
            {
                BossEncounter encounter = root.AddComponent<BossEncounter>();
                encounter.SetDefinition(def, MorrowfangIds.CombatantId);
                MorrowfangDriver driver = root.AddComponent<MorrowfangDriver>();
                driver.SetEncounter(encounter);

                GameObject visual = MorrowfangEditorPaths.Empty(root.transform, "Visual", Vector3.zero);
                Transform v = visual.transform;
                BuildBody(v, m);
                BuildHead(v, m);
                BuildCollarAndChain(v, m);
                BuildLegs(v, m);

                // Hurtbox capsule endpoints as named empties so the Frame Lab can gizmo them (PracticeEffigy precedent).
                GameObject hurt = MorrowfangEditorPaths.Empty(root.transform, "Hurtboxes", Vector3.zero);
                for (int i = 0; i < def.hurtboxes.Length; i++)
                {
                    HurtboxCapsule h = def.hurtboxes[i];
                    MorrowfangEditorPaths.Empty(hurt.transform, "hurtbox_" + h.id + "_a", h.a);
                    MorrowfangEditorPaths.Empty(hurt.transform, "hurtbox_" + h.id + "_b", h.b);
                }

                // §16.3: the camera and lock-on take the chest/shoulder centre, never the head.
                MorrowfangEditorPaths.Empty(root.transform, "LockOn", new Vector3(0f, def.chestHeight, 0f));

                // Sockets the art must deliver on the rig (SHARED_CONTRACTS §13 naming); empties here so a cue system can
                // bind by name before the FBX exists.
                GameObject sockets = MorrowfangEditorPaths.Empty(root.transform, "Sockets", Vector3.zero);
                MorrowfangEditorPaths.Empty(sockets.transform, "socket_jaw", new Vector3(0f, 1.30f, 1.95f));
                MorrowfangEditorPaths.Empty(sockets.transform, "socket_collar", new Vector3(0f, 1.02f, 1.25f));
                MorrowfangEditorPaths.Empty(sockets.transform, "socket_chain_end", new Vector3(0f, 0.06f, -2.60f));
                MorrowfangEditorPaths.Empty(sockets.transform, "socket_paw_l", new Vector3(-0.46f, 0.08f, 1.00f));
                MorrowfangEditorPaths.Empty(sockets.transform, "socket_paw_r", new Vector3(0.46f, 0.08f, 1.00f));

                int renderers;
                int bad = MorrowfangEditorPaths.ReportDefaultMaterials(ctx, root, "MorrowfangPrefab", out renderers);
                if (bad > 0) return;

                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, MorrowfangIds.PrefabPath, out ok);
                if (!ok) ctx.Error("MorrowfangPrefab: SaveAsPrefabAsset failed for " + MorrowfangIds.PrefabPath);
                else ctx.Add(MorrowfangIds.PrefabPath, "rebuilt (" + renderers + " renderers on 5 authored materials, "
                    + def.hurtboxes.Length + " hurtboxes, BossEncounter + MorrowfangDriver, placeholder geometry to the §16.2 silhouette)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ---------------------------------------------------------------- silhouette

        /// <summary>Long forequarters, low rear body (§16.2). The mass sits forward, over the paws that do the work.</summary>
        private static void BuildBody(Transform v, Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Chest_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.30f, 0.55f), new Vector3(1.15f, 0.85f, 1.15f), Quaternion.Euler(90f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Shoulders_Hide", PrimitiveType.Sphere, new Vector3(0f, 1.46f, 0.85f), new Vector3(1.28f, 1.00f, 1.10f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Spine_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.12f, -0.55f), new Vector3(0.92f, 0.75f, 0.92f), Quaternion.Euler(90f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Haunch_Hide", PrimitiveType.Sphere, new Vector3(0f, 0.92f, -1.35f), new Vector3(1.02f, 0.86f, 1.06f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Tail_Hide", PrimitiveType.Capsule, new Vector3(0f, 0.72f, -1.95f), new Vector3(0.16f, 0.42f, 0.16f), Quaternion.Euler(72f, 0f, 0f), m.Hide);

            // Exposed iron braces (§16.2): asymmetric, on the top surfaces the 52° camera sees most (A5 §1.2).
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Shoulder_L_Iron", PrimitiveType.Cube, new Vector3(-0.52f, 1.60f, 0.80f), new Vector3(0.14f, 0.34f, 0.62f), Quaternion.Euler(0f, 0f, 14f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Shoulder_R_Iron", PrimitiveType.Cube, new Vector3(0.52f, 1.66f, 0.72f), new Vector3(0.14f, 0.40f, 0.72f), Quaternion.Euler(0f, 0f, -10f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Spine_Iron", PrimitiveType.Cube, new Vector3(0f, 1.34f, -0.30f), new Vector3(0.18f, 0.16f, 1.10f), Quaternion.identity, m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Brace_Rib_Iron", PrimitiveType.Cube, new Vector3(-0.60f, 1.16f, 0.20f), new Vector3(0.10f, 0.52f, 0.16f), Quaternion.Euler(0f, 0f, 22f), m.Iron);
        }

        /// <summary>Oversized jaw and one broken ear (§16.2) — the two features that make the head unmistakable at 1080p.</summary>
        private static void BuildHead(Transform v, Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Neck_Hide", PrimitiveType.Capsule, new Vector3(0f, 1.44f, 1.28f), new Vector3(0.66f, 0.42f, 0.66f), Quaternion.Euler(64f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Skull_Hide", PrimitiveType.Cube, new Vector3(0f, 1.44f, 1.72f), new Vector3(0.56f, 0.46f, 0.62f), Quaternion.identity, m.Hide);
            // the jaw is deliberately larger than the skull: the silhouette reads "bite" before anything else
            MorrowfangEditorPaths.AddPrimitive(v, "Jaw_Upper_Hide", PrimitiveType.Cube, new Vector3(0f, 1.42f, 2.10f), new Vector3(0.50f, 0.22f, 0.58f), Quaternion.Euler(-6f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Jaw_Lower_Hide", PrimitiveType.Cube, new Vector3(0f, 1.20f, 2.04f), new Vector3(0.46f, 0.18f, 0.54f), Quaternion.Euler(8f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Teeth_Iron", PrimitiveType.Cube, new Vector3(0f, 1.30f, 2.24f), new Vector3(0.42f, 0.12f, 0.10f), Quaternion.identity, m.Iron);
            // one whole ear, one broken: the asymmetry is the read at distance
            MorrowfangEditorPaths.AddPrimitive(v, "Ear_L_Hide", PrimitiveType.Cube, new Vector3(-0.26f, 1.76f, 1.62f), new Vector3(0.12f, 0.44f, 0.20f), Quaternion.Euler(-12f, 0f, 16f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(v, "Ear_R_Broken_Hide", PrimitiveType.Cube, new Vector3(0.27f, 1.62f, 1.60f), new Vector3(0.12f, 0.18f, 0.20f), Quaternion.Euler(-8f, 0f, -52f), m.Hide);
        }

        /// <summary>
        /// The heavy collar hanging beneath the throat, the crack, the clapper inside it, the amber that only shows
        /// through the fracture, and the chain trailing back along the floor (§16.2).
        /// </summary>
        private static void BuildCollarAndChain(Transform v, Mats m)
        {
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Brass", PrimitiveType.Cylinder, new Vector3(0f, 1.08f, 1.25f), new Vector3(0.86f, 0.26f, 0.86f), Quaternion.Euler(64f, 0f, 0f), m.Brass);
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Rim_Brass", PrimitiveType.Cylinder, new Vector3(0f, 0.92f, 1.18f), new Vector3(0.94f, 0.06f, 0.94f), Quaternion.Euler(64f, 0f, 0f), m.Brass);
            // the crack: a dark iron sliver, and the amber sits INSIDE it, not on the animal
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Crack_Iron", PrimitiveType.Cube, new Vector3(0.22f, 1.02f, 1.34f), new Vector3(0.05f, 0.30f, 0.06f), Quaternion.Euler(0f, 0f, -18f), m.Iron);
            MorrowfangEditorPaths.AddPrimitive(v, "Collar_Amber", PrimitiveType.Sphere, new Vector3(0.20f, 1.02f, 1.30f), new Vector3(0.16f, 0.22f, 0.16f), Quaternion.identity, m.Amber);
            MorrowfangEditorPaths.AddPrimitive(v, "Clapper_Brass", PrimitiveType.Capsule, new Vector3(0f, 0.86f, 1.22f), new Vector3(0.12f, 0.20f, 0.12f), Quaternion.identity, m.Brass);

            // Loose chain trailing back from the collar and lying on the floor. Visual only, except where an attack uses it.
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
        private static void BuildLegs(Transform v, Mats m)
        {
            Leg(v, m, "Fore_L", -0.46f, 1.00f, true);
            Leg(v, m, "Fore_R", 0.46f, 1.00f, true);
            Leg(v, m, "Hind_L", -0.44f, -1.30f, false);
            Leg(v, m, "Hind_R", 0.44f, -1.30f, false);
        }

        private static void Leg(Transform v, Mats m, string name, float x, float z, bool fore)
        {
            float top = fore ? 1.30f : 1.00f;
            GameObject leg = MorrowfangEditorPaths.Empty(v, "Leg_" + name, Vector3.zero);
            Transform t = leg.transform;
            MorrowfangEditorPaths.AddPrimitive(t, "Upper_" + name + "_Hide", PrimitiveType.Capsule, new Vector3(x, top * 0.72f, z + (fore ? -0.02f : 0.06f)), new Vector3(0.30f, 0.34f, 0.30f), Quaternion.Euler(fore ? 6f : -10f, 0f, 0f), m.Hide);
            MorrowfangEditorPaths.AddPrimitive(t, "Lower_" + name + "_Hide", PrimitiveType.Capsule, new Vector3(x, top * 0.30f, z + (fore ? 0.04f : -0.02f)), new Vector3(0.22f, 0.30f, 0.22f), Quaternion.Euler(fore ? -4f : 12f, 0f, 0f), m.Hide);
            if (fore) MorrowfangEditorPaths.AddPrimitive(t, "Brace_" + name + "_Iron", PrimitiveType.Cube, new Vector3(x, top * 0.46f, z + 0.02f), new Vector3(0.26f, 0.12f, 0.26f), Quaternion.identity, m.Iron);
            // the paw is oversized on purpose: it is what sells the stop at the end of a rush
            MorrowfangEditorPaths.AddPrimitive(t, "Paw_" + name + "_Hide", PrimitiveType.Cube, new Vector3(x, 0.09f, z + (fore ? 0.10f : -0.04f)), new Vector3(0.42f, 0.18f, 0.52f), Quaternion.identity, m.Hide);
            MorrowfangEditorPaths.AddPrimitive(t, "Claws_" + name + "_Iron", PrimitiveType.Cube, new Vector3(x, 0.06f, z + (fore ? 0.36f : 0.20f)), new Vector3(0.36f, 0.08f, 0.14f), Quaternion.identity, m.Iron);
        }

        // ---------------------------------------------------------------- materials

        private static Mats EnsureMaterials(ContentContext ctx)
        {
            Mats m = new Mats();
            Shader lit = MorrowfangEditorPaths.LitShader(ctx, "MorrowfangPrefab");
            if (lit == null) return m;
            m.Hide = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, HideMaterialPath, HideBase, 0.05f, 0.22f, Color.black, false);
            m.Iron = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, IronMaterialPath, IronBase, 0.70f, 0.42f, Color.black, false);
            m.Brass = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, BrassMaterialPath, BrassBase, 0.85f, 0.55f, Color.black, false);
            m.Chain = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, ChainMaterialPath, ChainBase, 0.65f, 0.30f, Color.black, false);
            m.Amber = MorrowfangEditorPaths.EnsureMaterial(ctx, lit, AmberMaterialPath, AmberBase, 0f, 0.38f, AmberEmission, true);
            return m;
        }
    }
}
