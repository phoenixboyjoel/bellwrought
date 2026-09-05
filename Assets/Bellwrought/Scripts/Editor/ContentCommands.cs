// Bellwrought.Editor — data regeneration entry point for Tools\regenerate_unity_content.ps1 (SHARED_CONTRACTS §9).
// Fencepost 1 skeleton: writes the content report and exits 0. Generators (attack data from authored tables, clip
// length tables, ASSET_MANIFEST divergence warnings) are added by B1/B2 when the data assets exist.
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Editor
{
    public static class ContentCommands
    {
        private const string Tag = "[Content]";

        [Serializable]
        internal sealed class ContentReport
        {
            public string schema = "bellwrought.content-report/1";
            public int generated;
            public int errors;
            public int warnings;
            public string[] items = new string[0];
            public string utc = "";
            public string note = "";
        }

        /// <summary>-bwReport &lt;path&gt; (default Logs/content-report.json). Exit 0 when errors == 0, else 1.</summary>
        public static void Regenerate()
        {
            int code;
            try
            {
                string reportPath = EditorCommandLine.Get("-bwReport", null);
                if (string.IsNullOrEmpty(reportPath)) reportPath = Path.Combine(Path.Combine(EditorCommandLine.ProjectRoot, "Logs"), "content-report.json");
                reportPath = Path.GetFullPath(reportPath);
                ContentReport report = new ContentReport
                {
                    generated = 0,
                    errors = 0,
                    warnings = 0,
                    utc = DateTime.UtcNow.ToString("o"),
                    note = "Fencepost 1 skeleton: no generators registered yet",
                };
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
                AssetDatabase.SaveAssets();
                Debug.Log(Tag + " regenerated " + report.generated + " asset(s), " + report.errors + " error(s); report " + reportPath);
                code = report.errors == 0 ? 0 : 1;
            }
            catch (Exception ex)
            {
                Debug.LogError(Tag + " exception: " + ex);
                code = 1;
            }
            EditorApplication.Exit(code);
        }
    }
}
