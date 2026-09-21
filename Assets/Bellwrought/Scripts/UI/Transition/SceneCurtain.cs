// Bellwrought.Presentation — the loading curtain (D2, defect D-6: "there is no fade or loading curtain at all").
//
// GameFlow has published SceneFlow(FadeBegin) and SceneFlow(FadeEnd) around every transition since B1, and until now
// nothing subscribed, so every scene change was a hard cut: the old frame, then whatever the new scene happened to
// render on its first frame. That is a large part of why an arena that rendered nothing read as "a grey screen" rather
// than as an obviously broken scene.
//
// Two halves:
//   * the curtain itself — a full-screen black Image on its own canvas at sortingOrder 200, above the menu (100) and
//     the HUD (10), driven to opaque on FadeBegin and back to clear on FadeEnd;
//   * the fade gate — GameFlow holds the transition at the FadeBegin phase until IsCovered (or its own real-time
//     timeout expires), because GameFlow's own comment allows exactly ONE rendered frame between FadeBegin and the
//     unload, and one frame is not a fade.
//
// TIME: Time.unscaledDeltaTime. The curtain can be asked to fade while the game is paused (every transition from the
// pause menu), and scaled time is frozen at Time.timeScale 0.
using System;
using Bellwrought.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-700)] // after GameFlow (-900) and the menu stack (-800)
    public sealed class SceneCurtain : MonoBehaviour
    {
        /// <summary>Above the menu stack (100) and the HUD (10): the curtain covers everything, including the menu.</summary>
        public const int CanvasSortingOrder = 200;
        public const string RootName = "SceneCurtain";

        [SerializeField] private Canvas canvas;
        [SerializeField] private Image image;
        [SerializeField, Tooltip("Seconds of real time to reach full black once a transition begins.")]
        private float fadeInSeconds = 0.16f;
        [SerializeField, Tooltip("Seconds of real time to clear once the new scene is ready.")]
        private float fadeOutSeconds = 0.34f;
        [SerializeField, Tooltip("Hold GameFlow at the FadeBegin phase until the curtain is opaque.")]
        private bool holdTransitions = true;

        private SimulationDriver _driver;
        private IDisposable _subscription;
        private GameFlow _gatedFlow;
        private Func<bool> _gate;
        // Opaque at boot: the first frames of a session are Bootstrap alone, with no camera and nothing to show.
        private float _alpha = 1f;
        private float _target = 1f;

        public float Alpha => _alpha;
        public bool IsCovered => _alpha >= 0.999f;
        public bool IsClear => _alpha <= 0.001f;
        /// <summary>True once the curtain is listening to SceneFlow on a real driver.</summary>
        public bool IsSubscribed => _subscription != null;
        /// <summary>Transitions this curtain has covered (evidence for the PlayMode tests).</summary>
        public int FadesBegun { get; private set; }
        public int FadesEnded { get; private set; }

        private void Awake()
        {
            _gate = () => IsCovered;
            if (canvas != null) canvas.sortingOrder = CanvasSortingOrder;
            ApplyAlpha();
        }

        private void OnEnable()
        {
            TryBind();
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Update()
        {
            if (_driver == null || _subscription == null) TryBind();

            float dt = Time.unscaledDeltaTime;
            if (_alpha != _target)
            {
                float seconds = _target > _alpha ? fadeInSeconds : fadeOutSeconds;
                float step = seconds > 0.0001f ? dt / seconds : 1f;
                _alpha = Mathf.MoveTowards(_alpha, _target, step);
                ApplyAlpha();
            }
        }

        private void ApplyAlpha()
        {
            if (image != null)
            {
                Color c = image.color;
                c.a = _alpha;
                image.color = c;
            }
            if (canvas != null) canvas.enabled = _alpha > 0.001f;
        }

        // ---------------------------------------------------------------- flow binding

        private void TryBind()
        {
            GameFlow flow = GameFlow.Current;
            SimulationDriver driver = flow != null ? flow.Driver : null;
            if (driver == null) return;
            if (ReferenceEquals(driver, _driver) && _subscription != null && ReferenceEquals(flow, _gatedFlow)) return;
            Unbind();
            _driver = driver;
            _subscription = driver.Events.Subscribe<SceneFlow>(OnSceneFlow);
            if (holdTransitions)
            {
                _gatedFlow = flow;
                flow.SetFadeGate(_gate);
            }
        }

        private void Unbind()
        {
            if (_subscription != null) { _subscription.Dispose(); _subscription = null; }
            if (_gatedFlow != null) { _gatedFlow.ClearFadeGate(_gate); _gatedFlow = null; }
            _driver = null;
        }

        private void OnSceneFlow(SceneFlow e)
        {
            switch (e.Kind)
            {
                case SceneFlowKind.FadeBegin:
                    FadesBegun++;
                    _target = 1f;
                    return;
                case SceneFlowKind.FadeEnd:
                    FadesEnded++;
                    _target = 0f;
                    return;
                default:
                    return;
            }
        }

        /// <summary>Generator / test wiring.</summary>
        public void Configure(Canvas curtainCanvas, Image curtainImage, float fadeIn, float fadeOut, bool hold)
        {
            canvas = curtainCanvas;
            image = curtainImage;
            fadeInSeconds = fadeIn;
            fadeOutSeconds = fadeOut;
            holdTransitions = hold;
        }
    }
}
