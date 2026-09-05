// Bellwrought.Contracts — shared constants. Root-owned; see Docs/SHARED_CONTRACTS.md.
using System;

namespace Bellwrought
{
    /// <summary>Simulation constants. Gameplay time is counted in 60 Hz ticks (SHARED_CONTRACTS §2).</summary>
    public static class Sim
    {
        public const int TickHz = 60;
        public const float FixedDelta = 1f / TickHz;
        public const double FixedDeltaD = 1.0 / TickHz;
        /// <summary>Maximum hit-stop request honoured by the clock (§24.8 "strong but capped").</summary>
        public const float MaxHitStopSeconds = 0.14f;
        /// <summary>Real-time delta clamp after focus loss (§10.4).</summary>
        public const float MaxRealDelta = 0.100f;
        /// <summary>Maximum simulation steps per rendered frame (spiral-of-death guard).</summary>
        public const int MaxStepsPerFrame = 4;

        /// <summary>Authored seconds → ticks. Every authored time in data goes through this once at load.</summary>
        public static int TicksFromSeconds(float seconds) => (int)Math.Round(seconds * TickHz);
        public static double SecondsFromTicks(long ticks) => ticks * FixedDeltaD;
    }

    // Scripting define symbols (SHARED_CONTRACTS §9): BELLWROUGHT_DEV, BELLWROUGHT_QA, BELLWROUGHT_CAPTURE,
    // BELLWROUGHT_PERF_RECORDER. They are deliberately NOT declared as string constants here: a constant
    // would embed the literal in every build and defeat the Release string-scan gate (verify_release.ps1).
    // Use them only in [Conditional("...")] attributes and #if blocks inside the gated assemblies.

    /// <summary>Physics layer names used by IWorldQuery masks (SHARED_CONTRACTS §4, A3 §3.6).</summary>
    public static class LayerNames
    {
        /// <summary>Blocks movement and melee contact (thick walls).</summary>
        public const string ArenaSolid = "ArenaSolid";
        /// <summary>Blocks movement only; attacks pass over (low perimeter geometry).</summary>
        public const string ArenaLow = "ArenaLow";
        /// <summary>Camera collision only.</summary>
        public const string CameraCollision = "CameraCollision";
    }

    /// <summary>Player command-line switches parsed only under BELLWROUGHT_QA (SHARED_CONTRACTS §10).</summary>
    public static class PlayerCli
    {
        public const string Scenario = "-bw-scenario";
        public const string Seed = "-bw-seed";
        public const string Capture = "-bw-capture";
        public const string Cameras = "-bw-cameras";
        public const string Out = "-bw-out";
        public const string QaSave = "-bw-qa-save";
        public const string ExitAfterSeconds = "-bw-exit-after-seconds";
        public const string PerfJson = "-bw-perf-json";
        public const string MemorySnapshotDir = "-bw-memory-snapshot-dir";
    }
}
