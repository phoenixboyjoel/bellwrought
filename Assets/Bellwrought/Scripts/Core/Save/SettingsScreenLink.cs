// Bellwrought.Core — the one-line seam that lets a diegetic station open the settings SCREEN without any assembly
// learning about the menu stack (D3, Wave D).
//
// The problem it solves: the hub's SettingsAlcove (Bellwrought.Hub) must open the screen, and the screen lives in
// Bellwrought.Settings on top of Bellwrought.Menus. Hub's allowed reference set (SHARED_CONTRACTS §9) contains
// neither, and widening it would make a composition layer depend on a second composition layer — a reference the
// direction rule exists to prevent. Both assemblies already reference Core, and "who owns the settings UI" is a
// settings question, so the indirection lives next to the settings owner.
//
// The opener is registered by Bellwrought.Settings' runtime when Bootstrap is alive, and is null everywhere else
// (EditMode tests, a content scene opened on its own). Callers must treat a false return as "there is no menu here"
// and stay usable, which is exactly what SettingsAlcove does.
using System;
using UnityEngine;

namespace Bellwrought.Core
{
    public static class SettingsScreenLink
    {
        private static Func<bool> _opener;

        /// <summary>True when something has registered an opener (a live Bootstrap session with the menu stack up).</summary>
        public static bool IsAvailable => _opener != null;

        /// <summary>Bellwrought.Settings registers here in Awake and clears it in OnDestroy.</summary>
        public static void SetOpener(Func<bool> opener)
        {
            _opener = opener;
        }

        /// <summary>Clears the opener if <paramref name="opener"/> is the one currently registered.</summary>
        public static void ClearOpener(Func<bool> opener)
        {
            if (_opener == opener) _opener = null;
        }

        /// <summary>Pushes the settings screen. False when no opener is registered or the stack refused.</summary>
        public static bool TryOpen()
        {
            Func<bool> opener = _opener;
            if (opener == null) return false;
            try { return opener(); }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] the settings-screen opener threw: " + e.Message);
                return false;
            }
        }
    }
}
