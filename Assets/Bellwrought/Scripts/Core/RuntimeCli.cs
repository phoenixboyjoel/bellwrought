// Bellwrought.Core — player command-line switches (SHARED_CONTRACTS §10): parsed only under BELLWROUGHT_QA.
// Release players never look at -bw-* arguments; every accessor returns "absent" there, so callers need no #if of their own.
using System;

namespace Bellwrought.Core
{
    public static class RuntimeCli
    {
        /// <summary>True when the build parses -bw-* switches at all (Development and QACapture profiles).</summary>
        public static bool Enabled
        {
            get
            {
#if BELLWROUGHT_QA
                return true;
#else
                return false;
#endif
            }
        }

        private static string[] s_override;

        /// <summary>Tests only: replaces Environment.GetCommandLineArgs(); null restores the real command line.</summary>
        public static void OverrideArgumentsForTests(string[] args)
        {
            s_override = args;
        }

        private static string[] Args()
        {
            if (s_override != null) return s_override;
#if BELLWROUGHT_QA
            try { return Environment.GetCommandLineArgs(); } catch (NotSupportedException) { return Array.Empty<string>(); }
#else
            return Array.Empty<string>();
#endif
        }

        public static bool Has(string key)
        {
            string[] args = Args();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Value after the switch; false when absent or when the next token is another switch.</summary>
        public static bool TryGet(string key, out string value)
        {
            string[] args = Args();
            for (int i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase)) continue;
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                {
                    value = args[i + 1];
                    return true;
                }
                value = null;
                return false;
            }
            value = null;
            return false;
        }

        public static bool TryGetUInt(string key, out uint value)
        {
            string text;
            value = 0;
            return TryGet(key, out text) && uint.TryParse(text, out value);
        }

        public static bool TryGetInt(string key, out int value)
        {
            string text;
            value = 0;
            return TryGet(key, out text) && int.TryParse(text, out value);
        }
    }
}
