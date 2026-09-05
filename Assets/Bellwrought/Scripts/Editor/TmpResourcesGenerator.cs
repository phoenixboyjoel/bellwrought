// Bellwrought.Editor — imports TextMeshPro's "TMP Essential Resources" package once (B6 request 3; D-015 fonts land later).
// Without it TMP_Settings is null and every TextMeshProUGUI falls back to the legacy Text backend. The package ships inside
// com.unity.ugui ("Package Resources/TMP Essential Resources.unitypackage"); AssetDatabase.ImportPackage(path, false) imports it
// non-interactively in batchmode. Runs first (order 50) so the HUD prefab generator (200) sees the settings asset.
using System.IO;
using UnityEditor;


namespace Bellwrought.Editor
{
    public static class TmpResourcesGenerator
    {
        public const string SettingsAssetPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string PackageJson = "Packages/com.unity.ugui/package.json";
        private const string PackageRelative = "Package Resources/TMP Essential Resources.unitypackage";

        [ContentGenerator(50)]
        public static void Generate(ContentContext ctx)
        {
            string settingsFull = Path.Combine(ctx.ProjectRoot, SettingsAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(settingsFull))
            {
                ctx.Add(SettingsAssetPath, "TMP essential resources already imported");
                return;
            }
            UnityEditor.PackageManager.PackageInfo ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(PackageJson);
            if (ugui == null || string.IsNullOrEmpty(ugui.resolvedPath))
            {
                ctx.Warn("TmpResources: com.unity.ugui package not resolved; cannot import TMP Essential Resources");
                return;
            }
            string package = Path.Combine(ugui.resolvedPath, PackageRelative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(package))
            {
                ctx.Warn("TmpResources: package file not found at " + package);
                return;
            }
            // ImportPackage is asynchronous in batchmode (the editor exits before it runs); the internal synchronous
            // ImportPackageImmediately(string) exists in 6000.3 (string-probed and reflected). Fallback: the public async call.
            System.Reflection.MethodInfo immediate = typeof(AssetDatabase).GetMethod("ImportPackageImmediately",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public,
                null, new[] { typeof(string) }, null);
            if (immediate != null) immediate.Invoke(null, new object[] { package });
            else { ctx.Warn("TmpResources: AssetDatabase.ImportPackageImmediately not found; falling back to the asynchronous ImportPackage"); AssetDatabase.ImportPackage(package, false); }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (File.Exists(settingsFull))
                ctx.Add(SettingsAssetPath, "imported TMP Essential Resources from " + package);
            else
                ctx.Warn("TmpResources: import requested from " + package + " but " + SettingsAssetPath + " is not on disk yet; re-run regenerate");
        }
    }
}
