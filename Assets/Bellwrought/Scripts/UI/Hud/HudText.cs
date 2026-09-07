// Bellwrought.Presentation — one text surface, two backends. TMP is what the HUD actually uses: since B10 every text
// surface carries a D-015 face (Alegreya SC display, Inter body) baked to an SDF atlas by FontAssetGenerator. The
// legacy uGUI Text path with the built-in LegacyRuntime font survives only as the fallback for a project state where
// no TMP font asset exists at all — TextMeshProUGUI dereferences a null TMP_Settings there. Which face a surface gets
// is decided once, in HudPrefabGenerator; nothing downstream of this component needs to know.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class HudText : MonoBehaviour
    {
        [SerializeField] private TMP_Text tmp;
        [SerializeField] private Text legacy;

        private string _last;

        public bool HasBackend => tmp != null || legacy != null;
        public bool UsesTextMeshPro => tmp != null;

        public void SetText(string text)
        {
            if (text == null) text = "";
            if (ReferenceEquals(text, _last) || text == _last) return;
            _last = text;
            if (tmp != null) tmp.text = text;
            else if (legacy != null) legacy.text = text;
        }

        public void SetColor(Color color)
        {
            if (tmp != null) tmp.color = color;
            else if (legacy != null) legacy.color = color;
        }

        public void SetFontSize(float pixels)
        {
            if (tmp != null) tmp.fontSize = pixels;
            else if (legacy != null) legacy.fontSize = Mathf.RoundToInt(pixels);
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
        }

        /// <summary>Generator wiring.</summary>
        public void Bind(TMP_Text textMeshPro, Text legacyText)
        {
            tmp = textMeshPro;
            legacy = legacyText;
            _last = null;
        }
    }
}
