// Bellwrought.Editor — build-profile activation entry point for Tools\activate_profile.ps1 (D-019 integration note).
// The active profile's scripting defines are applied to Editor compilation, so the BELLWROUGHT_DEV/BELLWROUGHT_QA-gated
// editor assemblies (scene generators, capture tooling) only exist while Development or QACapture is active. Activation
// schedules a script recompilation that completes on the next Editor launch; callers run this as its own batch step.
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -executeMethod Bellwrought.Editor.BuildCommands.ActivateProfile -bwProfile <name>
using System;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Bellwrought.Editor
{
    public static partial class BuildCommands
    {
        private const string ProfileTag = "[Profile]";

        /// <summary>-bwProfile &lt;Development|QACapture|ReleaseWin64&gt;. Exit 0 activated, 1 exception, 2 usage/missing asset.</summary>
        public static void ActivateProfile()
        {
            int code;
            try
            {
                code = ActivateProfileInternal();
            }
            catch (Exception ex)
            {
                Debug.LogError(ProfileTag + " exception: " + ex);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        private static int ActivateProfileInternal()
        {
            string name = EditorCommandLine.Get("-bwProfile", null);
            if (string.IsNullOrEmpty(name))
            {
                Debug.LogError(ProfileTag + " missing -bwProfile <Development|QACapture|ReleaseWin64>");
                return 2;
            }
            string assetPath = ProfileFolder + "/" + name + ".asset";
            BuildProfile profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(assetPath);
            if (profile == null)
            {
                Debug.LogError(ProfileTag + " build profile asset not found: " + assetPath + " (run Tools\\regenerate_unity_content.ps1 first; BuildProfileGenerator creates the three profiles)");
                return 2;
            }
            BuildProfile before = BuildProfile.GetActiveBuildProfile();
            BuildProfile.SetActiveBuildProfile(profile);
            AssetDatabase.SaveAssets();
            BuildProfile after = BuildProfile.GetActiveBuildProfile();
            string[] defines = profile.scriptingDefines ?? new string[0];
            Debug.Log(ProfileTag + " activated " + assetPath + " defines [" + string.Join(";", defines) + "]"
                + " (was " + (before != null ? AssetDatabase.GetAssetPath(before) : "(classic build settings)") + ")");
            if (after == null || AssetDatabase.GetAssetPath(after) != assetPath)
            {
                Debug.LogError(ProfileTag + " activation did not stick: active is " + (after != null ? AssetDatabase.GetAssetPath(after) : "(none)"));
                return 1;
            }
            return 0;
        }
    }
}
