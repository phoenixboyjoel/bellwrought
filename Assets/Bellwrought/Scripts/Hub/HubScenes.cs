// Bellwrought.Hub — "can this scene actually be loaded right now?", asked before any station calls IGameFlow.
// GameFlow answers the same question inside its transition (build index, then an Editor-only file probe) but it answers
// it *after* it has already begun the transition: a missing scene enters the target state with no content scene and
// logs a warning. A hub door must never start that transition, so it asks first. §2.5: no door that leads nowhere.
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bellwrought.Hub
{
    public static class HubScenes
    {
        /// <summary>True when SceneManager can load this asset path in this build (or, in the Editor, from disk).</summary>
        public static bool IsLoadable(string scenePath)
        {
            if (string.IsNullOrEmpty(scenePath)) return false;
            if (SceneUtility.GetBuildIndexByScenePath(scenePath) >= 0) return true;
#if UNITY_EDITOR
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            if (projectRoot != null && File.Exists(Path.Combine(projectRoot, scenePath))) return true;
#endif
            return false;
        }

        /// <summary>Arena scene path for a warden ("" for None).</summary>
        public static string ArenaPath(WardenId id)
        {
            string sceneId = WardenTable.SceneIdOf(id);
            return string.IsNullOrEmpty(sceneId) ? "" : Bellwrought.Core.ScenePaths.BossArena(sceneId);
        }

        /// <summary>Bitmask of wardens whose doors can actually be walked through right now.</summary>
        public static int EnterableMask(int clearedMask)
        {
            int mask = 0;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenId id = WardenTable.At(i).Id;
                bool arena = WardenTable.Get(id).HasAuthoredFight && IsLoadable(ArenaPath(id));
                if (HubProgression.DoorState(id, clearedMask, arena) == WardenDoorState.Open) mask |= HubProgression.MaskOf(id);
            }
            return mask;
        }
    }
}
