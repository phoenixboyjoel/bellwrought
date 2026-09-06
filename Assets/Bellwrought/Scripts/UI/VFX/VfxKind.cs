// Bellwrought.Presentation — pooled effect categories (spec §24.7 required categories, F1 subset).
namespace Bellwrought.Presentation
{
    public enum VfxKind : byte
    {
        ContactLight = 0,
        ContactHeavy = 1,
        GuardImpact = 2,
        PerfectGuardRing = 3,
        BreakBurst = 4,
        TollThreshold = 5,
        DodgeDust = 6,
        PhialHeal = 7,
        ArtCue = 8,
        ChargedCue = 9,
        TelegraphRing = 10,
        TelegraphBrokenRing = 11,
        /// <summary>Held on the broken boss for the WHOLE riposte window (fix wave 2, critic defect 6), not a burst.</summary>
        BreakRing = 12,
    }

    public static class VfxKinds
    {
        public const int Count = 13;
        public static readonly string[] Names =
        {
            "ContactLight", "ContactHeavy", "GuardImpact", "PerfectGuardRing", "BreakBurst", "TollThreshold",
            "DodgeDust", "PhialHeal", "ArtCue", "ChargedCue", "TelegraphRing", "TelegraphBrokenRing", "BreakRing",
        };

        public static string Name(VfxKind kind)
        {
            int i = (int)kind;
            return i >= 0 && i < Names.Length ? Names[i] : "Unknown";
        }
    }
}
