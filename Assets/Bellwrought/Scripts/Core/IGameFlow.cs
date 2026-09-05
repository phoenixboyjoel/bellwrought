// Bellwrought.Core — scene-flow and pause authority surface (SHARED_CONTRACTS §1: Bellwrought.Core.GameFlow owns both).
// Presentation (B6), Input (B3) and QA (Capture) talk to the flow only through this interface; the MonoBehaviour is GameFlow.
using System;

namespace Bellwrought.Core
{
    /// <summary>Where the player is. Boot is the Bootstrap-only moment before the first content scene is ready.</summary>
    public enum GameFlowState : byte
    {
        Boot,
        Title,
        Hub,
        /// <summary>A boss arena (Scenes/Bosses/&lt;Id&gt;.unity).</summary>
        Arena,
        CombatLab,
        CaptureStage,
        Quitting,
    }

    /// <summary>
    /// The single owner of scene flow and pause. Every method is safe to call from any state: it returns false and logs a
    /// tagged warning instead of throwing when the request is not allowed (already transitioning, pause outside gameplay).
    /// Pause = combat clock Rate 0 through the SimulationDriver (plus Time.timeScale 0 as secondary safety); Input disables
    /// the combat action map on ControlLock(Pause); presentation reacts to PauseChanged / ControlLock / ControlReturn.
    /// </summary>
    public interface IGameFlow
    {
        GameFlowState State { get; }
        /// <summary>Asset path of the content scene currently loaded ("" during Boot or when the scene was not in the build).</summary>
        string ActiveScenePath { get; }
        bool IsTransitioning { get; }
        bool IsPaused { get; }
        /// <summary>Pause is allowed in Hub, Arena, CombatLab and CaptureStage while no transition runs.</summary>
        bool CanPause { get; }

        /// <summary>Returns true when the pause state changed.</summary>
        bool SetPaused(bool paused);
        bool TogglePause();

        bool GoToTitle();
        bool GoToHub();
        bool EnterCombatLab();
        /// <summary>Load a boss arena by scene path (ScenePaths.BossArena(id)).</summary>
        bool EnterArena(string scenePath);
        bool ReturnToHub();
        /// <summary>Generic transition; scenePath may be any ScenePaths entry. Refused while another transition runs.</summary>
        bool RequestScene(GameFlowState state, string scenePath);
        /// <summary>Saves dirty settings, then Application.Quit (or stops Play mode in the Editor).</summary>
        void QuitToDesktop();

        /// <summary>(from, to) once the new scene is active and ready.</summary>
        event Action<GameFlowState, GameFlowState> StateChanged;
        event Action<bool> PauseChanged;
        /// <summary>Scene path that just became active (also published as SceneFlow(SceneReady) on the EventBus).</summary>
        event Action<string> SceneReady;
    }
}
