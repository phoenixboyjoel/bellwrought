// Bellwrought.Menus — the seam every menu screen is pushed onto the stack through (D2, published for D3's settings screen).
// A screen is a GameObject under MenuScreenStack.ScreenParent that the stack switches on and off; it never pauses, quits
// or transitions by itself — it calls IGameFlow, and the stack owns pause so one screen cannot leave the game paused.
using UnityEngine;
using UnityEngine.UI;

namespace Bellwrought.Menus
{
    public interface IMenuScreen
    {
        /// <summary>Stable id for <see cref="MenuScreenStack.PushById"/>, logs and tests ("Pause", "Settings", …).</summary>
        string ScreenId { get; }

        /// <summary>The object the stack activates and deactivates. Must be a child of <see cref="MenuScreenStack.ScreenParent"/>.</summary>
        GameObject Root { get; }

        /// <summary>What takes focus the first time this screen reaches the top of the stack. Null = no focus change.</summary>
        Selectable InitialFocus { get; }

        /// <summary>
        /// True when the game must be paused while this screen is anywhere in the stack. The pause menu and its confirm
        /// dialog say true; the title screen says false (there is nothing to pause, and <c>GameFlow.CanPause</c> refuses).
        /// </summary>
        bool PausesGame { get; }

        /// <summary>Called once, the first time the stack sees this screen. The stack hands itself over here.</summary>
        void OnAttached(MenuScreenStack stack);

        /// <summary>Pushed onto the stack (before the root is activated).</summary>
        void OnPushed();

        /// <summary>This screen is now the top of the stack (on push, and again when the screen above it pops).</summary>
        void OnFocusGained();

        /// <summary>Another screen went on top of this one.</summary>
        void OnFocusLost();

        /// <summary>Popped off the stack (after the root is deactivated).</summary>
        void OnPopped();

        /// <summary>
        /// Escape / Start / gamepad B while this screen is on top. Return true to let the stack pop it, false to keep it
        /// (a screen that handles its own back, or a screen that must not be dismissed such as the title).
        /// </summary>
        bool OnBackRequested();
    }
}
