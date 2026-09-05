// Bellwrought.Bosses — stable string hashing for attack / branch / group ids (FNV-1a 32-bit over UTF-16 code units).
// Deterministic across runs, platforms and Unity versions (string.GetHashCode is randomized per process on .NET Core
// and differs between Mono/IL2CPP). HitContext.AttackIdHash and HitRequest.AttackIdHash must be produced by the same
// function on the Combat side; see the "Shared-contract change requested" section of the B5 report (move to Contracts).
namespace Bellwrought.Bosses
{
    public static class StableHash
    {
        private const uint OffsetBasis = 2166136261u;
        private const uint Prime = 16777619u;

        /// <summary>FNV-1a of the string's UTF-16 code units; 0 for null/empty (0 never collides with a real id because the empty id is invalid).</summary>
        public static int Of(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            uint h = OffsetBasis;
            for (int i = 0; i < text.Length; i++)
            {
                h ^= text[i];
                h *= Prime;
            }
            unchecked { return (int)h; }
        }

        /// <summary>Incremental mixing used by <see cref="SelectionSnapshot.ComputeHash"/>: feeds 32 bits into a running FNV-1a state.</summary>
        public static uint Mix(uint state, uint value)
        {
            unchecked
            {
                state ^= value & 0xFFu; state *= Prime;
                state ^= (value >> 8) & 0xFFu; state *= Prime;
                state ^= (value >> 16) & 0xFFu; state *= Prime;
                state ^= (value >> 24) & 0xFFu; state *= Prime;
            }
            return state;
        }

        public static uint Mix(uint state, int value) => Mix(state, unchecked((uint)value));

        public static uint Mix(uint state, long value)
        {
            unchecked
            {
                state = Mix(state, (uint)(value & 0xFFFFFFFFL));
                return Mix(state, (uint)((value >> 32) & 0xFFFFFFFFL));
            }
        }

        public static uint Mix(uint state, float value)
        {
            // Quantize to 1/1024 so equal snapshots hash equally regardless of the last-bit noise of the same computation.
            long q = (long)System.Math.Round(value * 1024.0);
            return Mix(state, q);
        }

        public static uint Mix(uint state, bool value) => Mix(state, value ? 1u : 0u);

        public const uint Seed = OffsetBasis;
    }
}
