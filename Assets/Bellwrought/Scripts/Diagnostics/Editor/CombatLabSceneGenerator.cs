// Bellwrought.Diagnostics.Editor — [ContentGenerator(300)]: Scenes/CombatLab.unity = the shared Combat Lab layout + ScenarioRunner
// + review cameras (so Development builds capture too) + the F1 overlay / F2 capture menu / F8 Frame Lab (spec §9.2, §26.3).
// Development profile only (BELLWROUGHT_DEV + BELLWROUGHT_QA): this assembly and the scene exist only where Diagnostics compiles.
using Bellwrought.Capture.Editor;
using Bellwrought.Core;
using Bellwrought.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bellwrought.Diagnostics.Editor
{
    public static class CombatLabSceneGenerator
    {
        public const string Label = "CombatLab";

        [ContentGenerator(300, Name = "CombatLabScene")]
        public static void Generate(ContentContext ctx)
        {
            Scene scene = LabSceneBuilder.NewScene();
            if (!scene.IsValid()) { ctx.Error(Label + ": could not create an empty scene"); return; }
            LabBuild build = LabSceneBuilder.Build(ctx, scene, Label);

            GameObject diag = new GameObject("Diagnostics");
            DiagnosticsHub hub = diag.AddComponent<DiagnosticsHub>();
            hub.Bind(build.Context);
            DiagnosticsOverlay overlay = diag.AddComponent<DiagnosticsOverlay>();
            overlay.Bind(hub, build.VfxPools, build.AudioRouter);
            CaptureMenu menu = diag.AddComponent<CaptureMenu>();
            menu.Bind(build.Runner);
            FrameLab frameLab = diag.AddComponent<FrameLab>();
            frameLab.Bind(hub, build.Runner, build.Overlay, build.Dumper);
            DevMenuInput input = diag.AddComponent<DevMenuInput>();
            input.Bind(overlay, menu, frameLab);

            LabSceneBuilder.Save(ctx, scene, ScenePaths.CombatLab, "Combat Lab scene with F1/F2/F8 diagnostics (" + (build.MissingPrefabs == 0 ? "all prefabs bound" : build.MissingPrefabs + " prefab(s) missing") + ")");
        }
    }
}
