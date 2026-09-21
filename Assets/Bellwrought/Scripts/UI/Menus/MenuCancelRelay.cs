// Bellwrought.Menus — gamepad B (and any other UI Cancel) backs out one screen.
//
// The InputSystemUIInputModule dispatches cancel with ExecuteEvents.Execute on the CURRENTLY SELECTED GameObject, not
// up the hierarchy, so the handler has to sit on the selectable itself — one of these is added to every menu button by
// the builder. The frame claim is shared with MenuInputRouter: Escape arrives on both the Gameplay/Pause action and the
// module's cancel action in the same frame, and only the first one may act.
using UnityEngine;
using UnityEngine.EventSystems;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    public sealed class MenuCancelRelay : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private MenuScreenStack stack;

        public void Configure(MenuScreenStack menuStack)
        {
            stack = menuStack;
        }

        public void OnCancel(BaseEventData eventData)
        {
            MenuScreenStack s = stack != null ? stack : MenuScreenStack.Current;
            if (s == null || !s.IsOpen) return;
            MenuInputRouter router = s.Router;
            if (router != null && !router.TryClaimFrame()) return;
            s.Back();
        }
    }
}
