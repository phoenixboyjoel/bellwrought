// Bellwrought.Editor — data regeneration entry point for Tools\regenerate_unity_content.ps1 (SHARED_CONTRACTS §9, D-017).
// Runs every [ContentGenerator] method found in loaded Bellwrought.* assemblies (ContentGenerators.cs) in ascending order,
// then writes the content report. Generators own scenes/prefabs/data assets as code; nothing is hand-authored.
//   Unity.exe -batchmode -projectPath <repo> -logFile <log> -executeMethod Bellwrought.Editor.ContentCommands.Regenerate
//             [-bwReport <path>] [-bwOnly <GeneratorName>] [-bwVerbose]
using System;
using System.Collections.Generic;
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
            public string schema = "bellwrought.content-report/2";
            public int generators;
            public int generated;
            public int errors;
            public int warnings;
            public string[] ran = new string[0];
            public string[] items = new string[0];
            public string[] problems = new string[0];
            public string utc = "";
            public double seconds;
            public string note = "";
        }

        /// <summary>-bwReport &lt;path&gt; (default Logs/content-report.json). Exit 0 when errors == 0, else 1.</summary>
        public static void Regenerate()
        {
            int code;
            try
            {
                code = RegenerateInternal();
            }
            catch (Exception ex)
            {
                Debug.LogError(Tag + " exception: " + ex);
                code = 1;
            }
            EditorApplication.Exit(code);
        }

        /// <summary>Editor-menu and test entry point: runs the generators without exiting the editor. Returns errors.</summary>
        public static int RunGenerators(string only, bool verbose, out ContentContext ctx, out List<string> ran, out List<string> problems)
        {
            problems = new List<string>();
            ran = new List<string>();
            ctx = new ContentContext(EditorCommandLine.ProjectRoot, verbose);
            List<GeneratorEntry> generators = ContentGeneratorRegistry.Discover(problems);
            for (int i = 0; i < problems.Count; i++) ctx.Error(problems[i]);
            for (int i = 0; i < generators.Count; i++)
            {
                GeneratorEntry g = generators[i];
                if (!string.IsNullOrEmpty(only) && !string.Equals(g.Name, only, StringComparison.OrdinalIgnoreCase)) continue;
                string label = g.Name + " (" + g.Method.DeclaringType.FullName + "." + g.Method.Name + ", order " + g.Attribute.Order + ")";
                Debug.Log(Tag + " running " + label);
                int errorsBefore = ctx.Errors;
                try
                {
                    g.Method.Invoke(null, new object[] { ctx });
                }
                catch (Exception ex)
                {
                    Exception inner = ex is System.Reflection.TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex;
                    ctx.Error(label + " threw " + inner.GetType().Name + ": " + inner.Message + "\n" + inner.StackTrace);
                }
                ran.Add(label + (ctx.Errors > errorsBefore ? " FAILED" : " ok"));
                AssetDatabase.SaveAssets();
            }
            AssetDatabase.Refresh();
            return ctx.Errors;
        }

        private static int RegenerateInternal()
        {
            DateTime start = DateTime.UtcNow;
            string reportPath = EditorCommandLine.Get("-bwReport", null);
            if (string.IsNullOrEmpty(reportPath)) reportPath = Path.Combine(Path.Combine(EditorCommandLine.ProjectRoot, "Logs"), "content-report.json");
            reportPath = Path.GetFullPath(reportPath);
            string only = EditorCommandLine.Get("-bwOnly", null);
            bool verbose = EditorCommandLine.Has("-bwVerbose");

            ContentContext ctx;
            List<string> ran;
            List<string> problems;
            RunGenerators(only, verbose, out ctx, out ran, out problems);

            ContentReport report = new ContentReport
            {
                generators = ran.Count,
                generated = ctx.Generated,
                errors = ctx.Errors,
                warnings = ctx.Warnings,
                ran = ran.ToArray(),
                items = new List<string>(ctx.Items).ToArray(),
                problems = problems.ToArray(),
                utc = start.ToString("o"),
                seconds = (DateTime.UtcNow - start).TotalSeconds,
                note = ran.Count == 0 ? "no [ContentGenerator] methods found in loaded Bellwrought.* assemblies" : "",
            };
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            Debug.Log(Tag + " ran " + report.generators + " generator(s), " + report.generated + " asset(s), " + report.errors + " error(s), " + report.warnings + " warning(s); report " + reportPath);
            return report.errors == 0 ? 0 : 1;
        }
    }
}
