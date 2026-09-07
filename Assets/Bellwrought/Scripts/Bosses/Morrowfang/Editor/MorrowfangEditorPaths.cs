// Bellwrought.Bosses.Morrowfang.Editor — folder, asset and material helpers, following the PracticeEffigyGenerator
// precedent: assets are created once and updated in place (GUIDs survive), and the generator REFUSES to save a prefab or
// a scene that still references a package or built-in material (critic cycle 1 defect 9 / the §28.2 gate).
using Bellwrought.Editor;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang.Editor
{
    public static class MorrowfangEditorPaths
    {
        public static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        public static T LoadOrCreate<T>(string assetPath, out bool created) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            created = false;
            if (asset != null) return asset;
            EnsureFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, assetPath);
            created = true;
            return asset;
        }

        /// <summary>URP Lit, falling back to Standard so a project without URP still produces authored materials rather than none.</summary>
        public static Shader LitShader(ContentContext ctx, string what)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null) return lit;
            lit = Shader.Find("Standard");
            if (lit != null) ctx.Warn(what + ": 'Universal Render Pipeline/Lit' not found; using 'Standard' (check the URP package)");
            return lit;
        }

        /// <summary>Create-or-update an authored material with deterministic values. Never returns a package/built-in material.</summary>
        public static Material EnsureMaterial(ContentContext ctx, Shader shader, string path, Color baseColor, float metallic, float smoothness, Color emission, bool emissive)
        {
            if (shader == null) return null;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool created = false;
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
                created = true;
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_WorkflowMode")) mat.SetFloat("_WorkflowMode", 1f);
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

        public static Color Hex(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        /// <summary>Primitive with its collider stripped (hit truth is capsules, D-006; PhysX never participates in hit detection).</summary>
        public static GameObject AddPrimitive(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Quaternion localRotation, Material material)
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

        public static GameObject Empty(Transform parent, string name, Vector3 localPosition)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }

        /// <summary>
        /// §28.2 gate: no renderer may reference a package or built-in material. Returns the number of offenders and
        /// reports each one, so a generator can refuse to save rather than shipping default-lit geometry.
        /// </summary>
        public static int ReportDefaultMaterials(ContentContext ctx, GameObject root, string what, out int rendererCount)
        {
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            rendererCount = all.Length;
            int bad = 0;
            List<string> seen = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                Material m = all[i].sharedMaterial;
                string path = m != null ? AssetDatabase.GetAssetPath(m) : "";
                if (m != null && path.StartsWith("Assets/", System.StringComparison.Ordinal)) continue;
                bad++;
                if (seen.Contains(all[i].name)) continue;
                seen.Add(all[i].name);
                ctx.Error(what + ": '" + all[i].name + "' uses " + (m == null ? "no material" : "a default material (" + path + ")"));
            }
            return bad;
        }
    }
}
