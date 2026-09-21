// Bellwrought.Hub — the six Warden Doors as data (spec §14.2 station 4, §14.3 boss access, §2.2 boss roster).
// One row per warden: the id stored in SaveData.bossesDefeated, the arena scene id ScenePaths.BossArena() builds a path
// from, the plate text the door shows, and — the honest field — HasAuthoredFight: whether a fight for this warden is
// authored at all. Only Morrowfang is. §2.5 forbids a door that pretends to be playable, so the five unbuilt wardens
// resolve to WardenDoorState.NotForged and never call IGameFlow.EnterArena.
// Scene ids match Bellwrought.Capture.ScenarioCatalog's boss scene folders (Bosses/DameAvel, Bosses/MourningPair, ...)
// so a capture scenario and a hub door name the same file.
using System;

namespace Bellwrought.Hub
{
    /// <summary>The six living wardens of the dismantled Funeral Bell (§14.1). None = no warden.</summary>
    public enum WardenId : byte
    {
        None = 0,
        Morrowfang = 1,
        DameAvel = 2,
        RootCrownedBehemoth = 3,
        MourningPair = 4,
        CardinalVeyr = 5,
        Odran = 6,
    }

    /// <summary>What a Warden Door currently is. Only <see cref="Open"/> transitions; every other value is a stated reason.</summary>
    public enum WardenDoorState : byte
    {
        /// <summary>No fight is authored for this warden in this build. Never becomes Open by playing.</summary>
        NotForged,
        /// <summary>The fight exists but §14.3 has not unlocked it yet.</summary>
        Sealed,
        /// <summary>Unlocked and authored, but the arena scene is not in this build (or not on disk). Refuses to transition.</summary>
        ArenaMissing,
        Open,
    }

    /// <summary>One warden's immutable door data.</summary>
    public readonly struct WardenEntry
    {
        /// <summary>Arena scene id: `ScenePaths.BossArena(SceneId)` → Assets/Bellwrought/Scenes/Bosses/&lt;SceneId&gt;.unity.</summary>
        public readonly WardenId Id;
        public readonly string SceneId;
        /// <summary>
        /// The id GAMEPLAY writes for this warden: the boss's own id (MorrowfangIds.BossId = "morrowfang"), lowercase,
        /// the same vocabulary Capture's ScenarioCatalog uses. Wave D, D-6: the hub used to parse SaveData.bossesDefeated
        /// by <see cref="SceneId"/> alone, which is PascalCase, so a real clear written by MorrowfangProgress arrived as
        /// "morrowfang", failed an ordinal compare against "Morrowfang", and was logged as an unknown warden and dropped.
        /// A boss owns its id; the door has to recognise it. <see cref="Parse"/> accepts both, this one first.
        /// </summary>
        public readonly string SaveId;
        public readonly string DisplayName;
        public readonly string Epithet;
        /// <summary>Degrees clockwise from +Z (north) where this door stands in the cloister ring.</summary>
        public readonly float DoorAngleDegrees;
        /// <summary>True only when a playable fight for this warden is authored. Morrowfang alone, at this fencepost.</summary>
        public readonly bool HasAuthoredFight;
        /// <summary>The §14.3 rule, written for the door plate ("" for Morrowfang, which is open from the first breath).</summary>
        public readonly string UnlockRuleText;

        public WardenEntry(WardenId id, string sceneId, string saveId, string displayName, string epithet, float doorAngleDegrees, bool hasAuthoredFight, string unlockRuleText)
        {
            Id = id;
            SceneId = sceneId;
            SaveId = saveId;
            DisplayName = displayName;
            Epithet = epithet;
            DoorAngleDegrees = doorAngleDegrees;
            HasAuthoredFight = hasAuthoredFight;
            UnlockRuleText = unlockRuleText;
        }

        public bool IsNone => Id == WardenId.None;
    }

    public static class WardenTable
    {
        /// <summary>Six required wardens (§2.2). The seventh (The Unfinished Pilgrim) is a stretch goal and has no door.</summary>
        public const int Count = 6;

        /// <summary>
        /// Door order is clockwise from north-northeast in §14.3 progression order, so the ring reads as the pilgrimage:
        /// Morrowfang 30° … Odran 330°, with the Silent Bell between the first and last toll on the north axis.
        /// </summary>
        private static readonly WardenEntry[] s_entries =
        {
            // saveId column = the boss's own id. Morrowfang's is MorrowfangIds.BossId; the other five match the boss-id
            // vocabulary Bellwrought.Capture's ScenarioCatalog already uses (avel, behemoth, pair, veyr, odran). Hub may not
            // reference a per-boss assembly (SHARED_CONTRACTS section 9), so the strings are repeated here and pinned by
            // Tests/EditMode/Bosses/Morrowfang/MorrowfangWardenIdTests, which can see both sides.
            new WardenEntry(WardenId.Morrowfang, "Morrowfang", "morrowfang", "Morrowfang", "Hound of the First Toll", 30f, true, ""),
            new WardenEntry(WardenId.DameAvel, "DameAvel", "avel", "Dame Avel", "Keeper of Measure", 90f, false, "Opens when Morrowfang falls."),
            new WardenEntry(WardenId.RootCrownedBehemoth, "RootCrownedBehemoth", "behemoth", "The Root-Crowned Behemoth", "", 150f, false, "Opens when Morrowfang falls."),
            new WardenEntry(WardenId.MourningPair, "MourningPair", "pair", "Orra and Pell", "the Mourning Pair", 210f, false, "Opens when Avel or the Behemoth falls."),
            new WardenEntry(WardenId.CardinalVeyr, "CardinalVeyr", "veyr", "Cardinal Veyr", "the Glass Litany", 270f, false, "Opens when three wardens have fallen."),
            new WardenEntry(WardenId.Odran, "Odran", "odran", "Odran", "the Unrung King", 330f, false, "Opens when five wardens have fallen."),
        };

        /// <summary>The six rows in door order. Never mutated; callers index it.</summary>
        public static WardenEntry At(int index)
        {
            if (index < 0 || index >= s_entries.Length) return default(WardenEntry);
            return s_entries[index];
        }

        public static WardenEntry Get(WardenId id)
        {
            for (int i = 0; i < s_entries.Length; i++) if (s_entries[i].Id == id) return s_entries[i];
            return default(WardenEntry);
        }

        /// <summary>
        /// SaveData id → warden. Accepts the boss's own id (what gameplay writes) and the arena scene id (what the hub has
        /// always written, and what older saves therefore carry). Ordinal on both, so nothing depends on culture; unknown or
        /// empty strings return None, so a save from a future build never throws.
        /// </summary>
        public static WardenId Parse(string id)
        {
            if (string.IsNullOrEmpty(id)) return WardenId.None;
            for (int i = 0; i < s_entries.Length; i++)
                if (string.Equals(s_entries[i].SaveId, id, StringComparison.Ordinal)) return s_entries[i].Id;
            for (int i = 0; i < s_entries.Length; i++)
                if (string.Equals(s_entries[i].SceneId, id, StringComparison.Ordinal)) return s_entries[i].Id;
            return WardenId.None;
        }

        /// <summary>The arena scene id: what ScenePaths.BossArena() builds a path from, and the alias older saves carry ("" for None).</summary>
        public static string SceneIdOf(WardenId id)
        {
            WardenEntry e = Get(id);
            return e.IsNone ? "" : e.SceneId;
        }

        /// <summary>The boss's own id: the canonical form of this warden in SaveData.bossesDefeated ("" for None).</summary>
        public static string SaveIdOf(WardenId id)
        {
            WardenEntry e = Get(id);
            return e.IsNone ? "" : e.SaveId;
        }

        /// <summary>Full plate line: "Morrowfang, Hound of the First Toll" (no comma when the warden has no epithet).</summary>
        public static string FullName(WardenId id)
        {
            WardenEntry e = Get(id);
            if (e.IsNone) return "";
            return string.IsNullOrEmpty(e.Epithet) ? e.DisplayName : e.DisplayName + ", " + e.Epithet;
        }

        /// <summary>Wardens with an authored fight in this build. One, at this fencepost.</summary>
        public static int ForgedCount()
        {
            int n = 0;
            for (int i = 0; i < s_entries.Length; i++) if (s_entries[i].HasAuthoredFight) n++;
            return n;
        }
    }
}
