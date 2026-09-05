// Bellwrought.Presentation — applies the user UI scale (0.8–1.5) to a Canvas Scaler in Scale-With-Screen-Size mode by
// shrinking the reference resolution (A5 §7.2: reference 1920×1080, match 0.5; user scale multiplies the canvas scale).
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class UiScaleApplier : MonoBehaviour
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

        [SerializeField] private CanvasScaler scaler;
        [SerializeField] private AccessibilityService accessibility;

        private float _applied = -1f;

        public float AppliedScale => _applied;

        private void OnEnable()
        {
            if (accessibility != null)
            {
                accessibility.Changed += OnChanged;
                OnChanged(accessibility.Current);
            }
            else
            {
                SetScale(1f);
            }
        }

        private void OnDisable()
        {
            if (accessibility != null) accessibility.Changed -= OnChanged;
        }

        private void OnChanged(AccessibilitySettings settings)
        {
            SetScale(settings != null ? settings.uiScale : 1f);
        }

        public void SetScale(float scale)
        {
            if (scale < AccessibilitySettings.MinUiScale) scale = AccessibilitySettings.MinUiScale;
            if (scale > AccessibilitySettings.MaxUiScale) scale = AccessibilitySettings.MaxUiScale;
            if (Mathf.Approximately(scale, _applied)) return;
            _applied = scale;
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referenceResolution = ReferenceResolution / scale;
        }

        public void Bind(CanvasScaler canvasScaler, AccessibilityService service)
        {
            scaler = canvasScaler;
            accessibility = service;
            _applied = -1f;
        }
    }
}
