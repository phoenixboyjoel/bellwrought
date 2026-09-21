// Bellwrought.Menus — the game's screen stack, hosted in Scenes/Bootstrap.unity (D2).
//
// Why Bootstrap: Bootstrap is never unloaded and already owns the project's single EventSystem +
// InputSystemUIInputModule (BootstrapSceneGenerator: "One EventSystem for the whole game: content scenes add none").
// One stack here serves the Hub, every arena, the Combat Lab and the Title instead of three scene generators each
// building their own pause menu. Its Canvas sits at sortingOrder 100, above the HUD's 10.
//
// What it owns:
//   * push / pop / back, with focus handling for keyboard and pad;
//   * pause — the stack is the only thing that calls IGameFlow.SetPaused for the menu, so no screen can leave the
//     game paused by forgetting to resume;
//   * closing itself when the flow changes scene, and opening the title screen when the flow enters Title.
//
// What it does NOT own: input. MenuInputRouter reads Esc / Start off-tick and calls Toggle() (see that file for the
// reason a tick-read flag can never un-pause).
//
// TIME: no scaled time anywhere in menu code. At Time.timeScale 0 — which is exactly when this stack is visible —
// Time.deltaTime is 0 and WaitForSeconds never returns.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-800)] // after GameFlow (-900) so GameFlow.Current exists at Awake
    public sealed class MenuScreenStack : MonoBehaviour
    {
        /// <summary>Above the HUD (HudPrefabGenerator sets 10) and below the scene curtain (200).</summary>
        public const int CanvasSortingOrder = 100;
        public const string RootName = "Menus";
        private const string Tag = "[Menu]";

        [SerializeField, Tooltip("Screen-space overlay canvas; sortingOrder must exceed the HUD's 10.")]
        private Canvas canvas;
        [SerializeField, Tooltip("Raycaster on the same canvas; disabled with the canvas so gameplay clicks pass through.")]
        private GraphicRaycaster raycaster;
        [SerializeField, Tooltip("Every screen is a child of this rect.")]
        private RectTransform screenParent;
        [SerializeField, Tooltip("Screens built into Bootstrap (Pause, Confirm, Settings placeholder, Title).")]
        private MenuScreen[] screens = new MenuScreen[0];
        [SerializeField, Tooltip("Open the title screen automatically when the flow enters GameFlowState.Title.")]
        private bool autoOpenTitle = true;

        private readonly List<IMenuScreen> _stack = new List<IMenuScreen>(4);
        private readonly Dictionary<string, IMenuScreen> _byId = new Dictionary<string, IMenuScreen>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<MenuScreenStack, IMenuScreen>> _factories = new Dictionary<string, Func<MenuScreenStack, IMenuScreen>>(StringComparer.Ordinal);

        private GameFlow _flow;
        private Action<GameFlowState, GameFlowState> _onStateChanged;
        private Action<bool> _onPauseChanged;
        private bool _applyingPause;
        private bool _wasOpen;
        private Func<bool> _fightProbe;

        /// <summary>The live stack (set in Awake, cleared in OnDestroy). Null in EditMode tests that never called Awake.</summary>
        public static MenuScreenStack Current { get; private set; }

        // ---------------------------------------------------------------- published surface (D3 builds against this)

        public Canvas Canvas => canvas;
        /// <summary>Parent every new screen's root under this rect (stretched to the full canvas).</summary>
        public RectTransform ScreenParent => screenParent;
        public int Count => _stack.Count;
        public bool IsOpen => _stack.Count > 0;
        public IMenuScreen Top => _stack.Count > 0 ? _stack[_stack.Count - 1] : null;
        /// <summary>The router that feeds this stack; null when none is wired (EditMode tests).</summary>
        public MenuInputRouter Router { get; internal set; }

        public event Action<IMenuScreen> ScreenPushed;
        public event Action<IMenuScreen> ScreenPopped;
        /// <summary>Raised when the stack goes from empty to non-empty and back. True = a menu is on screen.</summary>
        public event Action<bool> OpenChanged;

        /// <summary>
        /// D3: register a screen you built yourself (parent its root under <see cref="ScreenParent"/> first, and leave it
        /// inactive). Replaces any screen already registered under the same id, so the placeholder can be swapped out.
        /// </summary>
        public void RegisterScreen(IMenuScreen screen)
        {
            if (screen == null || string.IsNullOrEmpty(screen.ScreenId)) return;
            _byId[screen.ScreenId] = screen;
            _factories.Remove(screen.ScreenId);
            screen.OnAttached(this);
            if (screen.Root != null && screen.Root != gameObject) screen.Root.SetActive(false);
        }

        /// <summary>D3: register a screen that is built the first time it is pushed (nothing is allocated until then).</summary>
        public void RegisterFactory(string id, Func<MenuScreenStack, IMenuScreen> factory)
        {
            if (string.IsNullOrEmpty(id) || factory == null) return;
            _factories[id] = factory;
            _byId.Remove(id);
        }

        public bool IsRegistered(string id)
        {
            return !string.IsNullOrEmpty(id) && (_byId.ContainsKey(id) || _factories.ContainsKey(id));
        }

        public IMenuScreen Find(string id)
        {
            IMenuScreen s;
            return !string.IsNullOrEmpty(id) && _byId.TryGetValue(id, out s) ? s : null;
        }

        /// <summary>
        /// D1: tell the menu when abandoning would lose a fight, so Return to Hub / Quit ask first. The default probe is
        /// "the flow is in an Arena or the Combat Lab", which is honest but coarse — an arena root that knows whether the
        /// encounter has actually begun should replace it.
        /// </summary>
        public void SetFightInProgressProbe(Func<bool> probe)
        {
            _fightProbe = probe;
        }

        public bool IsFightInProgress
        {
            get
            {
                Func<bool> probe = _fightProbe;
                if (probe != null) return probe();
                GameFlow flow = GameFlow.Current;
                if (flow == null) return false;
                return flow.State == GameFlowState.Arena || flow.State == GameFlowState.CombatLab;
            }
        }

        // ---------------------------------------------------------------- push / pop

        public bool PushById(string id)
        {
            IMenuScreen screen;
            if (!_byId.TryGetValue(id, out screen))
            {
                Func<MenuScreenStack, IMenuScreen> factory;
                if (!_factories.TryGetValue(id, out factory))
                {
                    DevLog.Warn("Menu", "no screen registered as '" + id + "'");
                    return false;
                }
                screen = factory(this);
                if (screen == null) { DevLog.Warn("Menu", "the factory for '" + id + "' returned null"); return false; }
                _byId[id] = screen;
                _factories.Remove(id);
                screen.OnAttached(this);
            }
            return Push(screen);
        }

        public bool Push(IMenuScreen screen)
        {
            if (screen == null || screen.Root == null) return false;
            if (_stack.Contains(screen)) return false;
            screen.OnAttached(this);
            IMenuScreen previous = Top;
            if (previous != null) previous.OnFocusLost();
            _stack.Add(screen);
            screen.OnPushed();
            screen.Root.SetActive(true);
            screen.Root.transform.SetAsLastSibling();
            ApplyOpenState();
            ApplyPause();
            screen.OnFocusGained();
            Action<IMenuScreen> handler = ScreenPushed;
            if (handler != null) handler(screen);
            return true;
        }

        public bool Pop()
        {
            if (_stack.Count == 0) return false;
            IMenuScreen screen = _stack[_stack.Count - 1];
            screen.OnFocusLost();
            _stack.RemoveAt(_stack.Count - 1);
            if (screen.Root != null) screen.Root.SetActive(false);
            screen.OnPopped();
            ApplyOpenState();
            ApplyPause();
            IMenuScreen next = Top;
            if (next != null) next.OnFocusGained();
            Action<IMenuScreen> handler = ScreenPopped;
            if (handler != null) handler(screen);
            return true;
        }

        /// <summary>Escape / Start / pad B on the top screen. The screen may refuse (the title screen does).</summary>
        public bool Back()
        {
            IMenuScreen top = Top;
            if (top == null) return false;
            if (!top.OnBackRequested()) return false;
            return Pop();
        }

        /// <summary>Closes everything, in pop order, and resumes. Used on scene changes and by Resume.</summary>
        public void CloseAll()
        {
            bool any = _stack.Count > 0;
            while (_stack.Count > 0)
            {
                IMenuScreen screen = _stack[_stack.Count - 1];
                screen.OnFocusLost();
                _stack.RemoveAt(_stack.Count - 1);
                if (screen.Root != null) screen.Root.SetActive(false);
                screen.OnPopped();
                Action<IMenuScreen> handler = ScreenPopped;
                if (handler != null) handler(screen);
            }
            if (!any) return;
            ApplyOpenState();
            ApplyPause();
        }

        /// <summary>
        /// One Escape / Start press. Open the pause menu when nothing is up, otherwise back out one level. Called by
        /// MenuInputRouter from Update — never from a tick, because at Time.timeScale 0 no tick ever runs again.
        /// </summary>
        public bool Toggle()
        {
            if (IsOpen) return Back();
            return OpenPauseMenu();
        }

        /// <summary>Pushes the pause screen when the flow allows pausing (never in Title or mid-transition).</summary>
        public bool OpenPauseMenu()
        {
            GameFlow flow = GameFlow.Current;
            if (flow == null) return false;
            if (!flow.CanPause) return false;
            return PushById(MenuTheme.Pause);
        }

        // ---------------------------------------------------------------- pause and visibility

        private bool WantsPause()
        {
            for (int i = 0; i < _stack.Count; i++) if (_stack[i].PausesGame) return true;
            return false;
        }

        private void ApplyPause()
        {
            GameFlow flow = GameFlow.Current;
            if (flow == null) return;
            bool want = WantsPause();
            if (want == flow.IsPaused) return;
            _applyingPause = true;
            try { flow.SetPaused(want); }
            finally { _applyingPause = false; }
        }

        private void ApplyOpenState()
        {
            bool open = IsOpen;
            if (canvas != null) canvas.enabled = open;
            if (raycaster != null) raycaster.enabled = open;
            if (!open)
            {
                EventSystem es = EventSystem.current;
                if (es != null) es.SetSelectedGameObject(null); // stray Navigate/Submit must not reach a hidden menu
            }
            if (open == _wasOpen) return;
            _wasOpen = open;
            Action<bool> handler = OpenChanged;
            if (handler != null) handler(open);
        }

        // ---------------------------------------------------------------- Unity lifecycle

        private void Awake()
        {
            if (Current != null && Current != this)
            {
                Debug.LogWarning(Tag + " duplicate MenuScreenStack in scene '" + gameObject.scene.name + "' destroyed; Bootstrap owns the stack");
                Destroy(gameObject);
                return;
            }
            Current = this;
            if (canvas != null) canvas.sortingOrder = CanvasSortingOrder;
            for (int i = 0; i < screens.Length; i++)
            {
                MenuScreen s = screens[i];
                if (s == null) continue;
                if (string.IsNullOrEmpty(s.ScreenId)) { DevLog.Warn("Menu", "screen '" + s.name + "' has no id and cannot be pushed by name"); continue; }
                _byId[s.ScreenId] = s;
                s.OnAttached(this);
                s.gameObject.SetActive(false);
            }
            ApplyOpenState();
        }

        private void OnDestroy()
        {
            Detach();
            if (Current == this) Current = null;
        }

        private void Update()
        {
            // GameFlow.Current is static and can be replaced (PlayMode tests build their own Bootstrap object), so the
            // subscription is re-established rather than taken once in Awake.
            GameFlow live = GameFlow.Current;
            if (!ReferenceEquals(live, _flow)) Attach(live);
        }

        private void Attach(GameFlow flow)
        {
            Detach();
            _flow = flow;
            if (_flow == null) return;
            _onStateChanged = OnStateChanged;
            _onPauseChanged = OnPauseChanged;
            _flow.StateChanged += _onStateChanged;
            _flow.PauseChanged += _onPauseChanged;
            if (autoOpenTitle && _flow.State == GameFlowState.Title && !IsOpen) PushById(MenuTheme.Title);
        }

        private void Detach()
        {
            if (_flow == null) return;
            if (_onStateChanged != null) _flow.StateChanged -= _onStateChanged;
            if (_onPauseChanged != null) _flow.PauseChanged -= _onPauseChanged;
            _onStateChanged = null;
            _onPauseChanged = null;
            _flow = null;
        }

        private void OnStateChanged(GameFlowState from, GameFlowState to)
        {
            CloseAll();
            // The title screen is the stack's own: it works even when Scenes/Title.unity is not in this build, so
            // "Quit to Title" can never strand the player on an empty state.
            if (autoOpenTitle && to == GameFlowState.Title) PushById(MenuTheme.Title);
        }

        private void OnPauseChanged(bool paused)
        {
            if (_applyingPause) return;
            // Somebody else resumed (GameFlow.RequestScene unpauses before every transition). The menu must not stay up
            // over a running game.
            if (!paused && WantsPause()) CloseAll();
        }

        /// <summary>Generator / test wiring.</summary>
        public void Configure(Canvas menuCanvas, GraphicRaycaster menuRaycaster, RectTransform parent, MenuScreen[] builtScreens, bool openTitleAutomatically)
        {
            canvas = menuCanvas;
            raycaster = menuRaycaster;
            screenParent = parent;
            screens = builtScreens ?? new MenuScreen[0];
            autoOpenTitle = openTitleAutomatically;
        }
    }
}
