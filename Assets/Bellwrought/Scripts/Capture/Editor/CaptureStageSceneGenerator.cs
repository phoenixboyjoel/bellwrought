// Bellwrought.Capture.Editor — [ContentGenerator(300)]: Scenes/CaptureStage.unity = the shared Combat Lab layout + ScenarioRunner
// + review cameras, with NO Diagnostics components (the QACapture profile compiles Diagnostics out; a DEV-only component in this
// scene would become a missing script and fail the Player.log scan). Loaded additively under Bootstrap by GameFlow.
using Bellwrought.Core;
using Bellwrought.Editor;
using UnityEngine.SceneManagement;

namespace Bellwrought.Capture.Editor
{
    public static class CaptureStageSceneGenerator
    {
        public const string Label = "CaptureStage";

        [ContentGenerator(300, Name = "CaptureStageScene")]
        public static void Generate(ContentContext ctx)
        {
            Scene scene = LabSceneBuilder.NewScene();
            if (!scene.IsValid()) { ctx.Error(Label + ": could not create an empty scene"); return; }
            LabBuild build = LabSceneBuilder.Build(ctx, scene, Label);
            LabSceneBuilder.Save(ctx, scene, ScenePaths.CaptureStage, "Capture Stage scene (" + (build.MissingPrefabs == 0 ? "all prefabs bound" : build.MissingPrefabs + " prefab(s) missing") + ")");
        }
    }
}
