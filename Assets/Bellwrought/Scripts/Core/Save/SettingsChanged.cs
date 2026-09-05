// Bellwrought.Core — settings change event published on the EventBus by SettingsService.
// NOTE: Contracts/CombatEvents.cs is the declared index of presentation events and is root-owned; this struct lives in Core
// until root adopts it there (requested in Docs/WaveB/B1_core_build_save_report.md). It follows the same rules: readonly
// struct, ICombatEvent, immutable, no references to mutable data — subscribers read the new values from SettingsService.Current.
namespace Bellwrought.Core
{
    public readonly struct SettingsChanged : ICombatEvent
    {
        public long Tick { get; }
        /// <summary>Sections whose values differ from the previously applied settings.</summary>
        public readonly SettingsSection Sections;
        /// <summary>Monotonic apply counter (1 on the boot load), so late subscribers can detect a missed change.</summary>
        public readonly int Revision;

        public SettingsChanged(long tick, SettingsSection sections, int revision)
        {
            Tick = tick;
            Sections = sections;
            Revision = revision;
        }
    }
}
