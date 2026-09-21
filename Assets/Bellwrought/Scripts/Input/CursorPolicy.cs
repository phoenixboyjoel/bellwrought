// Bellwrought.Input — who owns the hardware cursor (Wave E, D-024).
//
// Before Wave E nothing in the project ever touched UnityEngine.Cursor: a grep of every .cs file for
// `Cursor.lockState` / `Cursor.visible` returned zero hits, because the mouse WAS the aim device and the player needed
// to see it. D-024c retired cursor aim and made the mouse the camera, so the cursor now has to be captured — a
// <Mouse>/delta that stops at the edge of the window is a camera that stops turning.
//
// The decision is a pure function of two facts so it can be asserted in a test without touching the real cursor
// (batchmode has no window, and a locked cursor in the Editor is a nuisance to debug around). InputRig applies it.
using UnityEngine;

namespace Bellwrought.Input
{
    /// <summary>What the hardware cursor should be doing right now.</summary>
    public readonly struct CursorState
    {
        public readonly bool Visible;
        /// <summary>True = <see cref="CursorLockMode.Locked"/> (centred and captured); false = <see cref="CursorLockMode.None"/>.</summary>
        public readonly bool Locked;

        public CursorState(bool visible, bool locked)
        {
            Visible = visible; Locked = locked;
        }

        public bool Equals(in CursorState other) => Visible == other.Visible && Locked == other.Locked;
        public override string ToString() => (Locked ? "locked" : "free") + (Visible ? " visible" : " hidden");
    }

    public static class CursorPolicy
    {
        /// <summary>Playing: the mouse is the camera, so the cursor is captured and hidden.</summary>
        public static readonly CursorState Captured = new CursorState(false, true);
        /// <summary>A menu is up, or the window lost focus: the cursor is the player's again.</summary>
        public static readonly CursorState Released = new CursorState(true, false);

        /// <summary>
        /// The cursor is captured exactly while gameplay input is live and the window has focus.
        /// <para>
        /// <paramref name="gameplayEnabled"/> is <c>InputSystemSource.GameplayEnabled</c>, which is false for pause and
        /// every control lock, so a pause menu, a settings screen and a death screen all release the cursor without
        /// knowing this type exists. <paramref name="focused"/> matters because Unity releases a locked cursor on focus
        /// loss by itself but does NOT re-lock on focus return — re-asserting it is this policy's job, and asserting it
        /// while the window is in the background would steal the pointer from whatever the player alt-tabbed to.
        /// </para>
        /// </summary>
        public static CursorState Decide(bool gameplayEnabled, bool focused)
        {
            return gameplayEnabled && focused ? Captured : Released;
        }

        /// <summary>Writes the state to UnityEngine.Cursor. A no-op outside play mode (an editor tool must not capture the cursor).</summary>
        public static void Apply(in CursorState state)
        {
            if (!Application.isPlaying) return;
            Cursor.lockState = state.Locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = state.Visible;
        }
    }
}
