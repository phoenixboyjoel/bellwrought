// Bellwrought.Presentation — mixer vocabulary (spec §24.2: nine groups, eight snapshots).
namespace Bellwrought.Presentation
{
    /// <summary>The spec's mixer groups. Master is the parent of every other bus.</summary>
    public enum AudioBus : byte
    {
        Master = 0,
        Music = 1,
        Ambience = 2,
        Player = 3,
        Boss = 4,
        Weapons = 5,
        Impacts = 6,
        Telegraphs = 7,
        UI = 8,
    }

    public enum AudioSnapshotId : byte
    {
        Hub = 0,
        ArenaIntro = 1,
        Combat = 2,
        PhaseTransition = 3,
        PlayerDeath = 4,
        BossDeath = 5,
        Pause = 6,
        Practice = 7,
    }

    public static class AudioBuses
    {
        public const int Count = 9;
        public const int SnapshotCount = 8;
        public const float SilentDb = -80f;
    }
}
