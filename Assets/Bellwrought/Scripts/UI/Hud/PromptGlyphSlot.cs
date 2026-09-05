// Bellwrought.Presentation — bottom-right context prompt: "[glyph]  Verb" (spec §23.2 Context). Glyph family follows
// GlyphSetChanged; the caller (hub/practice/tutorial) decides which verb to show through Show/Hide.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class PromptGlyphSlot : MonoBehaviour
    {
        [SerializeField] private PresentationContext context;
        [SerializeField] private GlyphTable glyphs;
        [SerializeField] private HudText glyphText;
        [SerializeField] private HudText verbText;
        [SerializeField] private GameObject root;
        [SerializeField] private string initialScheme = GlyphTable.SchemeKeyboardMouse;

        private IDisposable _sub;
        private string _scheme;
        private bool _shown;
        private PlayerAction _action;
        private string _verb = "";

        public string Scheme => _scheme ?? initialScheme;
        public bool IsShown => _shown;

        private void OnEnable()
        {
            _scheme = initialScheme;
            if (context != null && context.Events != null) _sub = context.Events.Subscribe<GlyphSetChanged>(OnGlyphSet);
            Apply();
        }

        private void OnDisable()
        {
            if (_sub != null) { _sub.Dispose(); _sub = null; }
        }

        public void Show(PlayerAction action, string verb)
        {
            _shown = true;
            _action = action;
            _verb = verb ?? "";
            Apply();
        }

        public void Hide()
        {
            _shown = false;
            Apply();
        }

        private void OnGlyphSet(GlyphSetChanged e)
        {
            if (string.IsNullOrEmpty(e.ControlScheme)) return;
            _scheme = e.ControlScheme;
            Apply();
        }

        private void Apply()
        {
            if (root != null && root.activeSelf != _shown) root.SetActive(_shown);
            if (!_shown) return;
            string glyph;
            if (glyphs == null || !glyphs.TryGetGlyph(Scheme, _action, out glyph)) glyph = "?";
            if (glyphText != null) glyphText.SetText(glyph);
            if (verbText != null) verbText.SetText(_verb);
        }

        /// <summary>Scene wiring: resubscribes when the context changes while enabled.</summary>
        public void SetContext(PresentationContext ctx)
        {
            if (_sub != null) { _sub.Dispose(); _sub = null; }
            context = ctx;
            if (Application.isPlaying && isActiveAndEnabled && context != null && context.Events != null) _sub = context.Events.Subscribe<GlyphSetChanged>(OnGlyphSet);
        }

        public void Bind(PresentationContext ctx, GlyphTable table, HudText glyph, HudText verb, GameObject panelRoot)
        {
            context = ctx;
            glyphs = table;
            glyphText = glyph;
            verbText = verb;
            root = panelRoot;
        }
    }
}
