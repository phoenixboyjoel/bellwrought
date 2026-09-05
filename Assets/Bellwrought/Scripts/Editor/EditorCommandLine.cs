// Bellwrought.Editor — helpers shared by the -executeMethod entry points (A2 §A.5: extra args via GetCommandLineArgs).
using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Bellwrought.Editor
{
    /// <summary>Reads wrapper-supplied switches such as <c>-bwProfile QACapture</c> from the Editor command line.</summary>
    internal static class EditorCommandLine
    {
        public static string Get(string key, string fallback)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal)) return args[i + 1];
                    return fallback;
                }
            }
            return fallback;
        }

        public static bool Has(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Absolute project root (parent of Assets).</summary>
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
    }

    /// <summary>Commit and cleanliness of the working tree, read with the git CLI. Never throws; unknown when git is absent.</summary>
    internal readonly struct GitState
    {
        public readonly string Commit;
        public readonly bool Dirty;
        public readonly bool Available;

        private GitState(string commit, bool dirty, bool available)
        {
            Commit = commit;
            Dirty = dirty;
            Available = available;
        }

        public static readonly GitState Unknown = new GitState("unknown", true, false);

        /// <param name="ignoredPrefix">Paths under this prefix (the generated BuildInfo asset) do not count as dirt.</param>
        public static GitState Read(string projectRoot, string ignoredPrefix)
        {
            try
            {
                int code;
                string head = Run(projectRoot, "rev-parse HEAD", out code).Trim();
                if (code != 0 || head.Length != 40) return Unknown;
                string status = Run(projectRoot, "status --porcelain", out code);
                if (code != 0) return new GitState(head, true, true);
                bool dirty = false;
                foreach (string raw in status.Split('\n'))
                {
                    string line = raw.TrimEnd('\r');
                    if (line.Trim().Length == 0) continue;
                    string path = line.Length > 3 ? line.Substring(3).Trim() : line.Trim();
                    if (!string.IsNullOrEmpty(ignoredPrefix) && path.StartsWith(ignoredPrefix, StringComparison.Ordinal)) continue;
                    dirty = true;
                    break;
                }
                return new GitState(head, dirty, true);
            }
            catch
            {
                return Unknown;
            }
        }

        private static string Run(string root, string arguments, out int exitCode)
        {
            ProcessStartInfo psi = new ProcessStartInfo("git", arguments)
            {
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (Process p = Process.Start(psi))
            {
                string output = p.StandardOutput.ReadToEnd();
                p.StandardError.ReadToEnd();
                if (!p.WaitForExit(15000))
                {
                    try { p.Kill(); } catch { }
                    exitCode = -1;
                    return "";
                }
                exitCode = p.ExitCode;
                return output;
            }
        }
    }
}
