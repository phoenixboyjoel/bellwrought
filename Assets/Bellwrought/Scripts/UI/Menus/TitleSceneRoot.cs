// Bellwrought.Menus — scene-side composition root for Scenes/Title.unity (D2, defect D-6).
//
// The scene is deliberately thin: a camera, the D-016-ish three-light rig, a bell silhouette and an AudioListener.
// The title MENU is not here — it belongs to the Bootstrap screen stack (see TitleMenuScreen for why), so this root
// only has to make sure the state has something to render and does not sit on a camera-less grey frame.
//
// The scene is loaded additively under Bootstrap, so nothing in it may hold a serialized reference to the driver; this
// root resolves GameFlow.Current at Awake exactly as HubSceneRoot does, and says so when Bootstrap is not loaded.
//
// TIME: the ember flicker uses Time.unscaledDeltaTime. The title is not a pausable state today, but a scaled timer here
// would freeze the moment anything ever does pause over it, and the menu-code rule is "unscaled, no exceptions".
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-2000)] // before every other Awake in the scene, like HubSceneRoot / LabSceneRoot
    public sealed class TitleSceneRoot : MonoBehaviour
    {
        public const string RootName = "TitleRoot";
        private const string Tag = "Title";

        [SerializeField] private Camera titleCamera;
        [SerializeField] private Light emberLight;
        [SerializeField, Tooltip("Base intensity the ember flicker moves around.")]
        private float emberIntensity = 2.2f;
        [SerializeField, Tooltip("Peak-to-peak swing as a fraction of the base intensity.")]
        private float emberSwing = 0.16f;
        [SerializeField, Tooltip("Flicker cycles per real second.")]
        private float emberHz = 0.27f;

        private float _phase;
        private bool _bound;

        public Camera TitleCamera => titleCamera;
        public bool IsBound => _bound;
        /// <summary>True when the title is rendering without Bootstrap's GameFlow (opened on its own in the Editor).</summary>
        public bool IsStandalone { get; private set; }

        private void Awake()
        {
            Bind();
        }

        public void Bind()
        {
            if (_bound) return;
            _bound = true;
            GameFlow flow = GameFlow.Current;
            IsStandalone = flow == null;
            if (IsStandalone)
                Debug.LogWarning("[" + Tag + "] Bootstrap (GameFlow) is not loaded: the title renders but Continue/Settings/Quit are unavailable in this session");
            else
                DevLog.Log(Tag, "ready (" + BuildInfo.Current.TitleLine() + ")");

            if (titleCamera == null) titleCamera = GetComponentInChildren<Camera>(true);
            if (titleCamera == null) Debug.LogWarning("[" + Tag + "] no camera in the title scene; the state would render grey");
            else if (titleCamera.GetComponent<AudioListener>() == null && Object.FindFirstObjectByType<AudioListener>() == null)
                titleCamera.gameObject.AddComponent<AudioListener>();
        }

        private void Update()
        {
            if (emberLight == null) return;
            _phase += Time.unscaledDeltaTime * emberHz * Mathf.PI * 2f;
            if (_phase > Mathf.PI * 2f) _phase -= Mathf.PI * 2f;
            // Two incommensurate sines: a slow breath with a faster tremor on it, so it never reads as a loop.
            float wave = Mathf.Sin(_phase) * 0.7f + Mathf.Sin(_phase * 2.7f) * 0.3f;
            emberLight.intensity = emberIntensity * (1f + emberSwing * wave);
        }

        /// <summary>Generator wiring.</summary>
        public void Configure(Camera cam, Light ember, float intensity)
        {
            titleCamera = cam;
            emberLight = ember;
            emberIntensity = intensity;
        }
    }
}
