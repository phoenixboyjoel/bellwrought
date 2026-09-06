// Bellwrought.Combat — the contact rows of Art/Generated/Player/clips.json (F1-08: "cross-check contact ticks against
// clips.json"). clips.json is a contract owned by B4 and is never written here; this only reads it.
//
// Why a hand-rolled reader rather than JsonUtility: clips.json writes `"contactTick": null` for the clips that have no
// active window, and JsonUtility has no representation for a null number — declaring `public int contactTick` either
// silently yields 0 (a real tick) or logs a parse error per row. A missing/absent value must stay distinguishable from
// tick 0, so the reader returns -1 for "not authored". Clip entries in clips.json contain no nested objects (only
// arrays: iFrames, comboWindow), so brace depth alone delimits a row.
using System;
using System.Collections.Generic;

namespace Bellwrought.Combat
{
    /// <summary>One clip's authored contact window. <see cref="ContactTick"/>/<see cref="ContactEndTick"/> are -1 when clips.json wrote null.</summary>
    public readonly struct ClipContactRow
    {
        public readonly string Name;
        public readonly string AttackId;
        public readonly int ContactTick;
        public readonly int ContactEndTick;
        public readonly int Ticks;

        public ClipContactRow(string name, string attackId, int contactTick, int contactEndTick, int ticks)
        {
            Name = name; AttackId = attackId; ContactTick = contactTick; ContactEndTick = contactEndTick; Ticks = ticks;
        }

        public bool HasContact => ContactTick >= 0;
    }

    /// <summary>Reads the "clips" array of clips.json. Read-only: nothing here writes the file.</summary>
    public static class ClipContactTable
    {
        /// <summary>Clip rows keyed by clip name (Ordinal). An unparseable or absent "clips" array yields an empty table.</summary>
        public static Dictionary<string, ClipContactRow> Parse(string json)
        {
            Dictionary<string, ClipContactRow> rows = new Dictionary<string, ClipContactRow>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(json)) return rows;
            int arrayStart = FindClipsArray(json);
            if (arrayStart < 0) return rows;

            int depth = 0;
            int objectStart = -1;
            for (int i = arrayStart; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"')
                {
                    i = SkipString(json, i);
                    continue;
                }
                if (c == '{')
                {
                    if (depth == 0) objectStart = i;
                    depth++;
                    continue;
                }
                if (c == '}')
                {
                    depth--;
                    if (depth == 0 && objectStart >= 0)
                    {
                        string body = json.Substring(objectStart, i - objectStart + 1);
                        string name = ReadString(body, "name");
                        if (!string.IsNullOrEmpty(name))
                        {
                            rows[name] = new ClipContactRow(name, ReadString(body, "attackId"), ReadInt(body, "contactTick"),
                                ReadInt(body, "contactEndTick"), ReadInt(body, "ticks"));
                        }
                        objectStart = -1;
                    }
                    continue;
                }
                if (c == ']' && depth == 0) break;   // end of the clips array
            }
            return rows;
        }

        /// <summary>Index of the '[' that opens the top-level "clips" array, or -1.</summary>
        private static int FindClipsArray(string json)
        {
            int at = json.IndexOf("\"clips\"", StringComparison.Ordinal);
            while (at >= 0)
            {
                int i = at + 7;
                while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n')) i++;
                if (i < json.Length && json[i] == ':')
                {
                    i++;
                    while (i < json.Length && (json[i] == ' ' || json[i] == '\t' || json[i] == '\r' || json[i] == '\n')) i++;
                    if (i < json.Length && json[i] == '[') return i + 1;
                }
                at = json.IndexOf("\"clips\"", at + 1, StringComparison.Ordinal);
            }
            return -1;
        }

        /// <summary>Index of the closing quote of the string that starts at <paramref name="open"/>.</summary>
        private static int SkipString(string s, int open)
        {
            for (int i = open + 1; i < s.Length; i++)
            {
                if (s[i] == '\\') { i++; continue; }
                if (s[i] == '"') return i;
            }
            return s.Length - 1;
        }

        /// <summary>Value index just past <c>"key" :</c> inside one object body, or -1.</summary>
        private static int ValueStart(string body, string key)
        {
            string token = "\"" + key + "\"";
            int at = body.IndexOf(token, StringComparison.Ordinal);
            if (at < 0) return -1;
            int i = at + token.Length;
            while (i < body.Length && (body[i] == ' ' || body[i] == '\t' || body[i] == '\r' || body[i] == '\n')) i++;
            if (i >= body.Length || body[i] != ':') return -1;
            i++;
            while (i < body.Length && (body[i] == ' ' || body[i] == '\t' || body[i] == '\r' || body[i] == '\n')) i++;
            return i < body.Length ? i : -1;
        }

        /// <summary>String value of <paramref name="key"/>; "" when absent or null.</summary>
        public static string ReadString(string body, string key)
        {
            int i = ValueStart(body, key);
            if (i < 0 || body[i] != '"') return "";
            int end = SkipString(body, i);
            return body.Substring(i + 1, end - i - 1);
        }

        /// <summary>Integer value of <paramref name="key"/>; -1 when absent, null, or not a number.</summary>
        public static int ReadInt(string body, string key)
        {
            int i = ValueStart(body, key);
            if (i < 0) return -1;
            int start = i;
            if (i < body.Length && (body[i] == '-' || body[i] == '+')) i++;
            int digits = 0;
            while (i < body.Length && body[i] >= '0' && body[i] <= '9') { i++; digits++; }
            if (digits == 0) return -1;
            int value;
            return int.TryParse(body.Substring(start, i - start), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out value) ? value : -1;
        }
    }
}
