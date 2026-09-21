// Bellwrought.Menus — the MonoBehaviour base every screen derives from. Handles the parts no screen should reimplement:
// focus memory (so returning from Settings lands back on the Settings button, not on Resume) and the attach/push/pop
// bookkeeping. Derived screens add their own buttons and behaviour.
//
// TIME: nothing in this file — or in any screen — may use Time.deltaTime, Time.time, WaitForSeconds or Time.timeScale.
// The pause menu exists precisely when Time.timeScale is 0, so scaled time is frozen and every scaled timer stops.
// Use Time.unscaledDeltaTime / Time.unscaledTime / WaitForSecondsRealtime. MenuTimeAudit (EditMode) greps for this.
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    public abstract class MenuScreen : MonoBehaviour, IMenuScreen
    {
        [SerializeField, Tooltip("Stable id used by MenuScreenStack.PushById, the logs and the tests.")]
        private string screenId = "";
        [SerializeField, Tooltip("What takes focus when this screen first reaches the top of the stack.")]
        private Selectable initialFocus;
        [SerializeField, Tooltip("Pause the game while this screen is in the stack (false for the title screen).")]
        private bool pausesGame = true;

        private MenuScreenStack _stack;
        private GameObject _lastFocus;
        private bool _attached;

        public string ScreenId => screenId;
        public GameObject Root => gameObject;
        public Selectable InitialFocus => initialFocus;
        public bool PausesGame => pausesGame;
        /// <summary>The stack this screen belongs to; null until <see cref="OnAttached"/>.</summary>
        public MenuScreenStack Stack => _stack;
        public bool IsAttached => _attached;

        /// <summary>Generator / test wiring (there is no hand-authored prefab: the builder sets these).</summary>
        public void ConfigureScreen(string id, Selectable focus, bool pauses)
        {
            screenId = id;
            initialFocus = focus;
            pausesGame = pauses;
        }

        public void OnAttached(MenuScreenStack stack)
        {
            if (_attached) return;
            _attached = true;
            _stack = stack;
            OnAttachedInternal();
        }

        public void OnPushed()
        {
            _lastFocus = null;
            OnPushedInternal();
        }

        public void OnFocusGained()
        {
            Refocus();
            OnFocusGainedInternal();
        }

        public void OnFocusLost()
        {
            EventSystem es = EventSystem.current;
            GameObject selected = es != null ? es.currentSelectedGameObject : null;
            _lastFocus = selected != null && selected.transform.IsChildOf(transform) ? selected : null;
            OnFocusLostInternal();
        }

        public void OnPopped()
        {
            _lastFocus = null;
            OnPoppedInternal();
        }

        public virtual bool OnBackRequested()
        {
            return true;
        }

        /// <summary>Selects the remembered control, or the screen's initial focus. Safe with no EventSystem (batch tests).</summary>
        public void Refocus()
        {
            EventSystem es = EventSystem.current;
            if (es == null) return;
            GameObject target = null;
            if (_lastFocus != null && _lastFocus.activeInHierarchy)
            {
                Selectable s = _lastFocus.GetComponent<Selectable>();
                if (s != null && s.IsInteractable()) target = _lastFocus;
            }
            if (target == null && initialFocus != null && initialFocus.gameObject.activeInHierarchy && initialFocus.IsInteractable())
                target = initialFocus.gameObject;
            if (target == null) return;
            // Clear first: re-selecting the same object is a no-op in the EventSystem, and after a screen swap the old
            // selection may live on a deactivated object, which never raises OnDeselect.
            es.SetSelectedGameObject(null);
            es.SetSelectedGameObject(target);
        }

        protected virtual void OnAttachedInternal() { }
        protected virtual void OnPushedInternal() { }
        protected virtual void OnFocusGainedInternal() { }
        protected virtual void OnFocusLostInternal() { }
        protected virtual void OnPoppedInternal() { }

        /// <summary>The live flow, or null outside a Bootstrap session. Every screen goes through this and never SceneManager.</summary>
        protected static Bellwrought.Core.IGameFlow Flow
        {
            get { return Bellwrought.Core.GameFlow.Current; }
        }
    }
}
