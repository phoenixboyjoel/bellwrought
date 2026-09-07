// Bellwrought.Hub — §14.3 boss access as pure logic over a bitmask of cleared wardens. No MonoBehaviour, no scene, no
// allocation: every rule in the spec's "Suggested progression" list is one branch here and one row in the EditMode
// truth table (Tests/EditMode/Hub/HubProgressionTests). HubProgressionService owns the live mask and the save round-trip;
// WardenDoor asks this class what to show.
//
// Spec §14.3, verbatim rules:
//   - Morrowfang is available immediately.
//   - Defeating Morrowfang unlocks Dame Avel and Root-Crowned Behemoth.
//   - Defeating either Avel or Behemoth unlocks the other if still locked and opens Orra/Pell.
//   - Defeating three total wardens opens Cardinal Veyr.
//   - Defeating the first five opens Odran.
//   - After any boss is defeated once, it remains available for replay and phase practice.
namespace Bellwrought.Hub
{
    public static class HubProgression
    {
        /// <summary>Cleared wardens needed before the Vow Table stops being sealed (§14.2 station 6, §14.4).</summary>
        public const int VowTableClearsRequired = WardenTable.Count;
        /// <summary>Cleared wardens that open Cardinal Veyr (§14.3).</summary>
        public const int VeyrClearsRequired = 3;
        /// <summary>Cleared wardens that open Odran (§14.3 "the first five").</summary>
        public const int OdranClearsRequired = 5;

        public static int MaskOf(WardenId id)
        {
            return id == WardenId.None ? 0 : 1 << (int)id;
        }

        public static bool IsCleared(int clearedMask, WardenId id)
        {
            int bit = MaskOf(id);
            return bit != 0 && (clearedMask & bit) != 0;
        }

        public static int WithCleared(int clearedMask, WardenId id)
        {
            return clearedMask | MaskOf(id);
        }

        /// <summary>How many of the six required wardens are down. Bits outside the roster are ignored.</summary>
        public static int ClearedCount(int clearedMask)
        {
            int n = 0;
            for (int i = 0; i < WardenTable.Count; i++)
                if ((clearedMask & MaskOf(WardenTable.At(i).Id)) != 0) n++;
            return n;
        }

        /// <summary>§14.3. True when the door's progression gate is satisfied — says nothing about whether a fight exists.</summary>
        public static bool IsUnlocked(WardenId id, int clearedMask)
        {
            if (id == WardenId.None) return false;
            if (IsCleared(clearedMask, id)) return true; // replay and phase practice stay available forever
            switch (id)
            {
                case WardenId.Morrowfang:
                    return true;
                case WardenId.DameAvel:
                    // Morrowfang opens it; so does the Behemoth ("unlocks the other if still locked").
                    return IsCleared(clearedMask, WardenId.Morrowfang) || IsCleared(clearedMask, WardenId.RootCrownedBehemoth);
                case WardenId.RootCrownedBehemoth:
                    return IsCleared(clearedMask, WardenId.Morrowfang) || IsCleared(clearedMask, WardenId.DameAvel);
                case WardenId.MourningPair:
                    return IsCleared(clearedMask, WardenId.DameAvel) || IsCleared(clearedMask, WardenId.RootCrownedBehemoth);
                case WardenId.CardinalVeyr:
                    return ClearedCount(clearedMask) >= VeyrClearsRequired;
                case WardenId.Odran:
                    return ClearedCount(clearedMask) >= OdranClearsRequired;
                default:
                    return false;
            }
        }

        /// <summary>Bitmask of every warden §14.3 currently allows.</summary>
        public static int UnlockedMask(int clearedMask)
        {
            int mask = 0;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenId id = WardenTable.At(i).Id;
                if (IsUnlocked(id, clearedMask)) mask |= MaskOf(id);
            }
            return mask;
        }

        /// <summary>
        /// What the door reads as. <paramref name="arenaAvailable"/> is the scene-side truth (the arena file is in this
        /// build or on disk); an unforged warden never reaches that question. Precedence is deliberate: "not yet forged"
        /// outranks "sealed", because telling a player a door will open when it never can is the §2.5 failure.
        /// </summary>
        public static WardenDoorState DoorState(WardenId id, int clearedMask, bool arenaAvailable)
        {
            WardenEntry entry = WardenTable.Get(id);
            if (entry.IsNone || !entry.HasAuthoredFight) return WardenDoorState.NotForged;
            if (!IsUnlocked(id, clearedMask)) return WardenDoorState.Sealed;
            if (!arenaAvailable) return WardenDoorState.ArenaMissing;
            return WardenDoorState.Open;
        }

        /// <summary>
        /// Return plinth target (§14.2 station 8: "retry last boss or enter next available boss quickly").
        /// <paramref name="enterableMask"/> is the set of wardens whose doors are Open right now (forged, unlocked, arena
        /// present). Preference: the last warden the player attempted, then the first uncleared enterable warden in door
        /// order, then the first enterable warden at all. None when nothing is enterable.
        /// </summary>
        public static WardenId NextAvailable(int clearedMask, WardenId lastAttempted, int enterableMask)
        {
            if (lastAttempted != WardenId.None && (enterableMask & MaskOf(lastAttempted)) != 0) return lastAttempted;
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenId id = WardenTable.At(i).Id;
                if ((enterableMask & MaskOf(id)) != 0 && !IsCleared(clearedMask, id)) return id;
            }
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenId id = WardenTable.At(i).Id;
                if ((enterableMask & MaskOf(id)) != 0) return id;
            }
            return WardenId.None;
        }

        /// <summary>§14.4: one bell fragment per defeated warden.</summary>
        public static int BellFragments(int clearedMask)
        {
            return ClearedCount(clearedMask);
        }

        /// <summary>§14.2 station 6: the Vow Table unlocks only after the six required bosses are defeated.</summary>
        public static bool VowTableUnlocked(int clearedMask)
        {
            return ClearedCount(clearedMask) >= VowTableClearsRequired;
        }
    }
}
