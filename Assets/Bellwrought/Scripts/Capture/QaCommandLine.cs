// Bellwrought.Capture — player command line (SHARED_CONTRACTS §10; switch names are the PlayerCli constants in Contracts/Sim.cs).
// Parsed only in this QA-gated assembly; Release never sees these switches.
using System;
using System.Globalization;
using System.Text;

namespace Bellwrought.Capture
{
    public enum CaptureKind : byte { None = 0, Contact = 1, Perf = 2, Memory = 3 }

    public sealed class QaCommandLine
    {
        /// <summary>Extension beyond Sim.cs (documented in the B6 report): "-bw-flip-frames 0|1" overrides the readback row order of the gameplay (ScreenCapture) path.</summary>
        public const string FlipFramesSwitch = "-bw-flip-frames";
        /// <summary>"-bw-flip-review-frames 0|1" overrides the review-camera (RenderTexture) path independently: the two paths are opposites (FrameDumper header).</summary>
        public const string FlipReviewFramesSwitch = "-bw-flip-review-frames";
        public const string DefaultCameras = "gameplay";

        public string Scenario = "";
        public uint Seed = 1u;
        public bool HasSeed;
        public CaptureKind Capture = CaptureKind.None;
        public string[] Cameras = new string[0];
        public string OutDir = "";
        public string QaSaveDir = "";
        public float ExitAfterSeconds;
        public string PerfJsonPath = "";
        public string MemorySnapshotDir = "";
        /// <summary>Gameplay (ScreenCapture) path row order: -1 = decide from SystemInfo.graphicsUVStartsAtTop; 0/1 forced.</summary>
        public int FlipFrames = -1;
        /// <summary>Review-camera (RenderTexture) path row order: -1 = decide (the negation of the screen path); 0/1 forced.</summary>
        public int FlipReviewFrames = -1;
        public string[] Unknown = new string[0];

        public bool IsScenarioRun => !string.IsNullOrEmpty(Scenario);

        public static QaCommandLine FromEnvironment()
        {
            return Parse(Environment.GetCommandLineArgs());
        }

        public static QaCommandLine Parse(string[] args)
        {
            QaCommandLine cli = new QaCommandLine();
            if (args == null) return cli;
            System.Collections.Generic.List<string> unknown = new System.Collections.Generic.List<string>();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == null || !a.StartsWith("-bw-", StringComparison.OrdinalIgnoreCase)) continue;
                string value = i + 1 < args.Length ? args[i + 1] : null;
                if (Is(a, PlayerCli.Scenario)) { cli.Scenario = value ?? ""; i++; }
                else if (Is(a, PlayerCli.Seed))
                {
                    uint seed;
                    if (value != null && uint.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out seed)) { cli.Seed = seed; cli.HasSeed = true; }
                    i++;
                }
                else if (Is(a, PlayerCli.Capture)) { cli.Capture = ParseKind(value); i++; }
                else if (Is(a, PlayerCli.Cameras)) { cli.Cameras = SplitCsv(value); i++; }
                else if (Is(a, PlayerCli.Out)) { cli.OutDir = value ?? ""; i++; }
                else if (Is(a, PlayerCli.QaSave)) { cli.QaSaveDir = value ?? ""; i++; }
                else if (Is(a, PlayerCli.ExitAfterSeconds))
                {
                    float s;
                    if (value != null && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out s)) cli.ExitAfterSeconds = s;
                    i++;
                }
                else if (Is(a, PlayerCli.PerfJson)) { cli.PerfJsonPath = value ?? ""; i++; }
                else if (Is(a, PlayerCli.MemorySnapshotDir)) { cli.MemorySnapshotDir = value ?? ""; i++; }
                else if (Is(a, FlipFramesSwitch)) { cli.FlipFrames = value == "1" ? 1 : (value == "0" ? 0 : -1); i++; }
                else if (Is(a, FlipReviewFramesSwitch)) { cli.FlipReviewFrames = value == "1" ? 1 : (value == "0" ? 0 : -1); i++; }
                else unknown.Add(a);
            }
            cli.Unknown = unknown.ToArray();
            if (cli.Cameras.Length == 0 && cli.Capture == CaptureKind.Contact) cli.Cameras = SplitCsv(DefaultCameras);
            return cli;
        }

        private static bool Is(string arg, string key)
        {
            return string.Equals(arg, key, StringComparison.OrdinalIgnoreCase);
        }

        public static CaptureKind ParseKind(string value)
        {
            if (string.IsNullOrEmpty(value)) return CaptureKind.None;
            switch (value.Trim().ToLowerInvariant())
            {
                case "contact": return CaptureKind.Contact;
                case "perf": return CaptureKind.Perf;
                case "memory": return CaptureKind.Memory;
                default: return CaptureKind.None;
            }
        }

        public static string[] SplitCsv(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return new string[0];
            string[] parts = csv.Split(',');
            System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim().ToLowerInvariant();
                if (p.Length > 0 && !list.Contains(p)) list.Add(p);
            }
            return list.ToArray();
        }

        public string Describe()
        {
            StringBuilder sb = new StringBuilder(160);
            sb.Append("scenario=").Append(Scenario).Append(" seed=").Append(Seed).Append(" capture=").Append(Capture)
              .Append(" cameras=").Append(string.Join(",", Cameras)).Append(" out=").Append(OutDir)
              .Append(" exitAfter=").Append(ExitAfterSeconds.ToString(CultureInfo.InvariantCulture))
              .Append(" perfJson=").Append(PerfJsonPath).Append(" memDir=").Append(MemorySnapshotDir);
            if (Unknown.Length > 0) sb.Append(" unknown=").Append(string.Join(",", Unknown));
            return sb.ToString();
        }
    }
}
