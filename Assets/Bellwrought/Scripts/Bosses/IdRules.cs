// Bellwrought.Bosses — id grammar shared by every boss data validator (SHARED_CONTRACTS §4: ^[a-z]+\.[a-z0-9]+(\.[a-z0-9]+)*$).
namespace Bellwrought.Bosses
{
    public static class IdRules
    {
        /// <summary>Lowercase dotted ids: `morrowfang.p1.bell_jaw_snap`, `effigy.swing`, `floorcue.broken_ring`. Hand-rolled (no Regex allocation in validators run per asset).</summary>
        public static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            int segments = 0;
            int segmentLength = 0;
            bool firstSegment = true;
            for (int i = 0; i < id.Length; i++)
            {
                char c = id[i];
                if (c == '.')
                {
                    if (segmentLength == 0) return false;
                    segments++;
                    segmentLength = 0;
                    firstSegment = false;
                    continue;
                }
                bool lower = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                bool underscore = c == '_';
                if (firstSegment)
                {
                    if (!lower) return false;
                }
                else if (!(lower || digit || underscore))
                {
                    return false;
                }
                segmentLength++;
            }
            if (segmentLength == 0) return false;
            return segments >= 1;
        }

        /// <summary>
        /// A single lowercase token with no dots: `morrowfang`, `dame_avel`. This is what a bossId is.
        /// Distinct from <see cref="IsValidId"/>, which is the DOTTED grammar for attack and branch ids and requires
        /// at least one dot - asking it about a bossId and then also forbidding the dot is unsatisfiable.
        /// </summary>
        public static bool IsValidToken(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            char first = id[0];
            if (first < 'a' || first > 'z') return false;
            for (int i = 1; i < id.Length; i++)
            {
                char c = id[i];
                bool lower = c >= 'a' && c <= 'z';
                bool digit = c >= '0' && c <= '9';
                if (!(lower || digit || c == '_')) return false;
            }
            return true;
        }

        /// <summary>Boss attack ids are `boss.pN.snake_case` (three segments, middle `p` + digits).</summary>
        public static bool IsBossAttackId(string id)
        {
            if (!IsValidId(id)) return false;
            int first = id.IndexOf('.');
            int second = id.IndexOf('.', first + 1);
            if (second < 0) return false;
            if (id.IndexOf('.', second + 1) >= 0) return false;
            if (second - first < 3 || id[first + 1] != 'p') return false;
            for (int i = first + 2; i < second; i++)
            {
                if (id[i] < '0' || id[i] > '9') return false;
            }
            return true;
        }
    }
}
