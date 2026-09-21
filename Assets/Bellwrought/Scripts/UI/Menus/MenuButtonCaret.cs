// Bellwrought.Menus — the focus marker on a menu button.
//
// uGUI's ColorTint already brightens the plate under the selected button, but a colour shift alone is a poor focus
// indicator on a pad (A5 §7.2 asks for a non-colour cue as well), so every button also carries an ember bar on its
// leading edge that is on only while that button holds focus. Selection and hover both light it: with a mouse the
// EventSystem does not move the selection on hover, so without the pointer handlers the caret would sit on whichever
// button the pad last touched while the cursor hovered another.
//
// No timers, no tweens — the caret is a hard on/off, which is also the only form that is honest at Time.timeScale 0.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    public sealed class MenuButtonCaret : MonoBehaviour,
        ISelectHandler, IDeselectHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Graphic caret;

        private bool _selected;
        private bool _hovered;

        public bool IsShowing => caret != null && caret.enabled;

        public void Configure(Graphic marker)
        {
            caret = marker;
            Apply();
        }

        private void OnEnable()
        {
            _selected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            _hovered = false;
            Apply();
        }

        private void OnDisable()
        {
            _selected = false;
            _hovered = false;
            Apply();
        }

        public void OnSelect(BaseEventData eventData) { _selected = true; Apply(); }
        public void OnDeselect(BaseEventData eventData) { _selected = false; Apply(); }
        public void OnPointerEnter(PointerEventData eventData) { _hovered = true; Apply(); }
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; Apply(); }

        private void Apply()
        {
            if (caret == null) return;
            caret.enabled = _selected || _hovered;
        }
    }
}
