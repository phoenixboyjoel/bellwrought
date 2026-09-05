// Bellwrought.Capture — the runner's record.json (SHARED_CONTRACTS §14, A6 §2.6). Tools\_capture_common.ps1 starts from
// this file and completes captureId / exeSha256 / files; BuildInfo is embedded as a block so every record carries it.
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Capture
{
    public static class RecordWriter
    {
        public const string Schema = "bellwrought.capture-record/1";

        public static string Build(ScenarioDefinition def, QaCommandLine cli, string sceneName, int width, int height, string frameRateMode,
            string startedUtc, string finishedUtc, long ticks, int frames, int exitCode, string status, string analysisFile, bool overlaysHitbox, bool overlaysRoot)
        {
            BuildInfo info = BuildInfo.Current;
            JsonWriter w = new JsonWriter(2048);
            w.BeginObject();
            w.Property("schema", Schema);
            w.BeginObject("buildInfo");
            w.Property("commit", info.Commit);
            w.Property("dirty", info.Dirty);
            w.Property("profile", info.Profile);
            w.Property("defines", info.Defines);
            w.Property("unityVersion", info.UnityVersion);
            w.Property("builtUtc", info.BuiltUtc);
            w.Property("version", info.Version);
            w.EndObject();
            w.Property("buildHash", string.IsNullOrEmpty(info.Commit) || info.Commit == "unknown" ? "unknown" : "git:" + info.Commit);
            w.Property("unity", Application.unityVersion);
            w.Property("buildProfile", info.Profile);
            w.Property("scene", sceneName ?? "");
            w.Property("scenario", def != null ? def.name : (cli != null ? cli.Scenario : ""));
            w.Property("seed", (long)(cli != null && cli.HasSeed ? cli.Seed : (def != null ? def.seed : 0u)));
            w.IntArray("resolution", width, height);
            w.Property("quality", QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() < QualitySettings.names.Length ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "Unknown");
            w.Property("inputDevice", def != null && def.input != null && def.input.kind == "record" ? "record" : "script");
            w.BeginObject("frameRate");
            w.Property("mode", frameRateMode);
            w.PropertyNull("measuredMedianMs");
            w.EndObject();
            w.BeginObject("debugState");
            w.BeginArray("overlays");
            if (overlaysHitbox) w.Value("hitbox");
            if (overlaysRoot) w.Value("root");
            w.EndArray();
            w.Property("invincible", def != null && def.player != null && def.player.invulnerable);
            w.Property("slowmo", 1.0);
            w.Property("aiFreeze", def != null && def.boss != null && def.boss.aiFreeze);
            w.EndObject();
            w.StringArray("cameras", cli != null ? cli.Cameras : new string[0]);
            // ticks/frames also at top level: Tools\_capture_common.ps1 replaces the "runner" block with its own (exitCode, status,
            // seconds, analyzerExit, playerLogHits), so the per-run counts must live outside it to survive the merge.
            w.Property("ticks", ticks);
            w.Property("frames", frames);
            w.BeginObject("runner");
            w.Property("ticks", ticks);
            w.Property("frames", frames);
            w.Property("exitCode", exitCode);
            w.Property("status", status);
            w.Property("analysis", analysisFile ?? "");
            w.EndObject();
            w.Property("startedUtc", startedUtc ?? "");
            w.Property("finishedUtc", finishedUtc ?? "");
            w.Property("operator", "agent:B6-runner");
            w.EndObject();
            return w.ToString();
        }
    }
}
