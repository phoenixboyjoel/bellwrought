// Bellwrought.Settings — the half of display settings that actually touches Unity.
//
// UnityDisplayBackend is the only place in the lane that calls Screen, QualitySettings or the URP asset, so "what a
// display setting does" is one readable file and the rest is arithmetic. RecordingDisplayBackend is its test double:
// same interface, records instead of acting, which is how the PlayMode test proves a document change reaches the
// backend without resizing the machine's window mid-run.
//
// Two deliberate refusals, both stated rather than silently skipped:
//   * inside the Editor, resolution / window mode / monitor are NOT applied. Screen.SetResolution in play mode resizes
//     the Game view and in batch mode does nothing useful; a settings screen that reshapes the editor while a
//     generator is running is a hazard, not a feature. Everything else (vsync, cap, quality, render scale, MSAA,
//     shadows) applies in the Editor exactly as in a player.
//   * render scale and MSAA are written to the ACTIVE URP asset, and only while playing. Writing them in edit mode
//     would dirty Assets/Bellwrought/Settings/PC_RPAsset.asset and quietly change what every future build ships.
using Bellwrought.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bellwrought.Settings
{
    public interface IDisplayBackend
    {
        /// <summary>The quality levels this project has (QualitySettings.count), used to clamp the preset.</summary>
        int QualityLevelCount { get; }
        /// <summary>Applies everything in the plan except the window itself.</summary>
        void ApplyGraphics(DisplayPlan plan);
        /// <summary>Applies resolution, window mode and monitor. Separated because only this half needs apply/revert.</summary>
        void ApplyWindow(DisplayPlan plan);
        /// <summary>The window as it is right now, for "revert" and for seeding the screen's resolution list.</summary>
        DisplayPlan ReadCurrentWindow(DisplayPlan template);
    }

    public sealed class UnityDisplayBackend : IDisplayBackend
    {
        public int QualityLevelCount => QualitySettings.count;

        public void ApplyGraphics(DisplayPlan plan)
        {
            if (QualitySettings.GetQualityLevel() != plan.QualityLevel)
            {
                // applyExpensiveChanges:false — a quality switch at runtime must not stall a paused frame for seconds.
                QualitySettings.SetQualityLevel(plan.QualityLevel, false);
            }
            QualitySettings.vSyncCount = plan.VSyncCount;
            Application.targetFrameRate = plan.TargetFrameRate;
            if (!Application.isPlaying) return;

            UniversalRenderPipelineAsset urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                DevLog.Warn("Settings", "no UniversalRenderPipelineAsset is active; render scale, MSAA and shadow distance were not applied");
                return;
            }
            urp.renderScale = plan.RenderScale;
            urp.msaaSampleCount = plan.MsaaSampleCount;
            urp.shadowDistance = plan.ShadowDistance;
        }

        public void ApplyWindow(DisplayPlan plan)
        {
#if UNITY_EDITOR
            // Stated, not skipped: see the header. The plan is still logged so a dev run shows what a player would get.
            DevLog.Log("Settings", "editor: window plan not applied (" + plan + ")");
#else
            int width = plan.Width > 0 ? plan.Width : Screen.currentResolution.width;
            int height = plan.Height > 0 ? plan.Height : Screen.currentResolution.height;
            if (width <= 0 || height <= 0) return;
            MoveToMonitor(plan.MonitorIndex);
            Screen.SetResolution(width, height, plan.Mode);
            Debug.Log("[Settings] display " + plan);
#endif
        }

        public DisplayPlan ReadCurrentWindow(DisplayPlan template)
        {
            return new DisplayPlan(Screen.width, Screen.height, Screen.fullScreenMode, template.MonitorIndex,
                template.VSyncCount, template.TargetFrameRate, template.QualityLevel, template.RenderScale,
                template.MsaaSampleCount, template.ShadowDistance);
        }

#if !UNITY_EDITOR
        private static void MoveToMonitor(int index)
        {
            if (index <= 0) return;
            System.Collections.Generic.List<DisplayInfo> displays = new System.Collections.Generic.List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            if (index >= displays.Count)
            {
                Debug.LogWarning("[Settings] monitor " + index + " does not exist (" + displays.Count + " attached); staying on the current one");
                return;
            }
            Screen.MoveMainWindowTo(displays[index], Vector2Int.zero);
        }
#endif
    }

    /// <summary>Test double: records what would have been applied, changes nothing.</summary>
    public sealed class RecordingDisplayBackend : IDisplayBackend
    {
        public int Levels = 2;
        public int GraphicsApplies;
        public int WindowApplies;
        public DisplayPlan LastGraphics;
        public DisplayPlan LastWindow;
        public DisplayPlan Window = new DisplayPlan(1920, 1080, FullScreenMode.FullScreenWindow, 0, 1, -1, 1, 1f, 4, 45f);

        public int QualityLevelCount => Levels;

        public void ApplyGraphics(DisplayPlan plan) { GraphicsApplies++; LastGraphics = plan; }

        public void ApplyWindow(DisplayPlan plan) { WindowApplies++; LastWindow = plan; Window = plan; }

        public DisplayPlan ReadCurrentWindow(DisplayPlan template)
        {
            return new DisplayPlan(Window.Width, Window.Height, Window.Mode, Window.MonitorIndex,
                template.VSyncCount, template.TargetFrameRate, template.QualityLevel, template.RenderScale,
                template.MsaaSampleCount, template.ShadowDistance);
        }
    }
}
