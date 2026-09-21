// Bellwrought.Camera.Editor — generates Prefabs/Camera/CameraRig.prefab from code (D-017; SHARED_CONTRACTS §7).
// Run by ContentCommands.Regenerate (root only). The hierarchy comes from CameraRigBuilder so PlayMode tests and the prefab
// are the same object; this file only validates the profiles and saves the asset.
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Camera.Editor
{
    public static class CameraRigGenerator
    {
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Camera";

        [ContentGenerator(200)]
        public static void Generate(ContentContext ctx)
        {
            Ensure("Assets/Bellwrought/Prefabs");
            Ensure(PrefabFolder);
            GameObject root = new GameObject(CameraRigRoot.RootName);
            try
            {
                CameraRigRoot rig = CameraRigBuilder.Build(root);
                int errors = 0;
                for (int i = 0; i < CameraModeRules.ModeCount; i++)
                {
                    string problem;
                    if (!rig.Modes.ProfileFor((CameraMode)i).IsWithinSpec(out problem)) { ctx.Error("CameraRigGenerator: " + problem); errors++; }
                }
                if (LayerMask.NameToLayer(LayerNames.CameraCollision) < 0)
                    ctx.Warn("CameraRigGenerator: layer '" + LayerNames.CameraCollision + "' is not defined in TagManager; the deoccluder collides with nothing until root adds it (Sim.LayerNames)");
                if (errors > 0) return;
                bool ok;
                PrefabUtility.SaveAsPrefabAsset(root, CameraRigRoot.PrefabPath, out ok);
                if (!ok) ctx.Error("CameraRigGenerator: SaveAsPrefabAsset failed for " + CameraRigRoot.PrefabPath);
                else ctx.Add(CameraRigRoot.PrefabPath, "prefab: CameraRig (Brain + CM_Lab/CM_Arena/CM_Hub with deoccluders, orbit pivot, impulse budget; no composer and no target group since D-024b)");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Ensure(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            int slash = assetFolder.LastIndexOf('/');
            if (slash <= 0) return;
            string parent = assetFolder.Substring(0, slash);
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, assetFolder.Substring(slash + 1));
        }
    }
}
