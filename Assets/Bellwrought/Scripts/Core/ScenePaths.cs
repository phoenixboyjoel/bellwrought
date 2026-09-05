// Bellwrought.Core — the one table of scene asset paths (SHARED_CONTRACTS §1 scene flow, §9 build-profile scene lists).
// GameFlow loads by these paths; BuildProfileGenerator filters them to the files that exist; other agents generate the
// scene files themselves (B6: CombatLab/CaptureStage, B5: Bosses/Morrowfang, root: Title/Hub). Never hand-author scenes.
using System;

namespace Bellwrought.Core
{
    public static class ScenePaths
    {
        public const string Folder = "Assets/Bellwrought/Scenes/";
        public const string BossFolder = Folder + "Bosses/";

        /// <summary>Persistent root scene: GameFlow + SimulationDriver + EventSystem, camera-less. Always build index 0.</summary>
        public const string Bootstrap = Folder + "Bootstrap.unity";
        public const string Title = Folder + "Title.unity";
        /// <summary>The Unrung Cloister hub (file name per the F1-01 brief; SHARED_CONTRACTS §1 calls the state UnrungCloister).</summary>
        public const string Hub = Folder + "Hub.unity";
        public const string CombatLab = Folder + "CombatLab.unity";
        public const string CaptureStage = Folder + "CaptureStage.unity";
        public const string Morrowfang = BossFolder + "Morrowfang.unity";

        /// <summary>Every scene the project knows about, Bootstrap first.</summary>
        public static readonly string[] All = { Bootstrap, Title, Hub, Morrowfang, CombatLab, CaptureStage };

        /// <summary>ReleaseWin64 scene list (§9): no Combat Lab, no Capture Stage.</summary>
        public static readonly string[] Release = { Bootstrap, Title, Hub, Morrowfang };
        /// <summary>QACapture scene list (§9): Release scenes + CaptureStage.</summary>
        public static readonly string[] QACapture = { Bootstrap, Title, Hub, Morrowfang, CaptureStage };
        /// <summary>Development scene list (§9): everything.</summary>
        public static readonly string[] Development = { Bootstrap, Title, Hub, Morrowfang, CombatLab, CaptureStage };

        /// <summary>"Assets/Bellwrought/Scenes/Bosses/Morrowfang.unity" → "Morrowfang" (the SceneManager scene name).</summary>
        public static string NameOf(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return "";
            int slash = scenePath.LastIndexOf('/');
            string file = slash >= 0 ? scenePath.Substring(slash + 1) : scenePath;
            return file.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ? file.Substring(0, file.Length - 6) : file;
        }

        /// <summary>Arena scene path for a boss id in PascalCase ("Morrowfang" → Bosses/Morrowfang.unity).</summary>
        public static string BossArena(string bossId)
        {
            return BossFolder + bossId + ".unity";
        }

        public static bool IsBossArena(string scenePath)
        {
            return scenePath != null && scenePath.StartsWith(BossFolder, StringComparison.Ordinal);
        }

        public static bool IsKnown(string scenePath)
        {
            for (int i = 0; i < All.Length; i++) if (string.Equals(All[i], scenePath, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// QA route hint for `-bw-scenario &lt;name&gt;` (spec §26.4 names): `player-*` → CombatLab, `morrowfang-*` → the Morrowfang
        /// arena, UI/route scenarios stay on the title (null). B6's ScenarioRunner may override through IGameFlow.RequestScene.
        /// </summary>
        public static string ForScenario(string scenarioName) => ForScenario(scenarioName, false);

        /// <summary>
        /// D-019 / B6 request 1: `player-*` scenarios go to CaptureStage when the caller prefers it (a `-bw-capture` run, or a
        /// QACapture build that does not carry CombatLab); CombatLab otherwise.
        /// </summary>
        public static string ForScenario(string scenarioName, bool preferCaptureStage)
        {
            if (string.IsNullOrEmpty(scenarioName)) return null;
            if (scenarioName.StartsWith("player-", StringComparison.OrdinalIgnoreCase)) return preferCaptureStage ? CaptureStage : CombatLab;
            if (scenarioName.StartsWith("morrowfang-", StringComparison.OrdinalIgnoreCase)) return Morrowfang;
            return null;
        }

        /// <summary>The GameFlow state a scene path belongs to.</summary>
        public static GameFlowState StateOf(string scenePath)
        {
            if (string.Equals(scenePath, Title, StringComparison.Ordinal)) return GameFlowState.Title;
            if (string.Equals(scenePath, Hub, StringComparison.Ordinal)) return GameFlowState.Hub;
            if (string.Equals(scenePath, CombatLab, StringComparison.Ordinal)) return GameFlowState.CombatLab;
            if (string.Equals(scenePath, CaptureStage, StringComparison.Ordinal)) return GameFlowState.CaptureStage;
            if (IsBossArena(scenePath)) return GameFlowState.Arena;
            return GameFlowState.Boot;
        }
    }
}
