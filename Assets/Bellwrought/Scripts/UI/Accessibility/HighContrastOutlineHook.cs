// Bellwrought.Presentation — the hook the high-contrast player outline setting toggles (D-016: player-only inverted hull
// or stencil-masked second pass, authored by B4/root in Settings/*). Presentation only flips a global shader float and
// enables/disables the outline renderers B4 places on the player prefab; it never touches combat truth.
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class HighContrastOutlineHook : MonoBehaviour
    {
        public const string GlobalToggleProperty = "_BwPlayerOutline";
        public const string GlobalColorProperty = "_BwPlayerOutlineColor";
        public static readonly Color DefaultOutlineColor = new Color(0.97f, 0.96f, 0.90f, 1f); // Y ≥ 0.80 (D-016)

        [SerializeField] private AccessibilityService accessibility;
        [SerializeField] private Renderer[] outlineRenderers = new Renderer[0];
        [SerializeField] private Color outlineColor = DefaultOutlineColor;

        private static readonly int ToggleId = Shader.PropertyToID(GlobalToggleProperty);
        private static readonly int ColorId = Shader.PropertyToID(GlobalColorProperty);
        private bool _on;

        public bool IsOn => _on;

        private void OnEnable()
        {
            if (accessibility != null)
            {
                accessibility.Changed += OnChanged;
                OnChanged(accessibility.Current);
            }
        }

        private void OnDisable()
        {
            if (accessibility != null) accessibility.Changed -= OnChanged;
        }

        private void OnChanged(AccessibilitySettings settings)
        {
            Set(settings != null && settings.highContrastPlayerOutline);
        }

        public void Set(bool on)
        {
            _on = on;
            Shader.SetGlobalFloat(ToggleId, on ? 1f : 0f);
            Shader.SetGlobalColor(ColorId, outlineColor);
            for (int i = 0; i < outlineRenderers.Length; i++)
            {
                if (outlineRenderers[i] != null) outlineRenderers[i].enabled = on;
            }
        }

        public void Bind(AccessibilityService service, Renderer[] renderers)
        {
            accessibility = service;
            outlineRenderers = renderers ?? new Renderer[0];
        }
    }
}
