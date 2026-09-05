// Bellwrought.Core — development-only logging, compiled out unless BELLWROUGHT_DEV (SHARED_CONTRACTS §12).
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// Every method is <c>[Conditional("BELLWROUGHT_DEV")]</c>: call sites (including their argument evaluation)
    /// are removed by the compiler in QACapture and Release. Release Info logs are limited to [Boot], [Save], [Scene]
    /// and are written with <c>Debug.Log</c> directly by their owners, never through this class.
    /// Handled conditions never use LogError/LogException/Assert; use <see cref="Warn"/>.
    /// </summary>
    public static class DevLog
    {
        [System.Diagnostics.Conditional("BELLWROUGHT_DEV")]
        public static void Log(string tag, string message)
        {
            Debug.Log("[" + tag + "] " + message);
        }

        [System.Diagnostics.Conditional("BELLWROUGHT_DEV")]
        public static void Log(string tag, string message, Object context)
        {
            Debug.Log("[" + tag + "] " + message, context);
        }

        [System.Diagnostics.Conditional("BELLWROUGHT_DEV")]
        public static void Warn(string tag, string message)
        {
            Debug.LogWarning("[" + tag + "] " + message);
        }

        [System.Diagnostics.Conditional("BELLWROUGHT_DEV")]
        public static void Warn(string tag, string message, Object context)
        {
            Debug.LogWarning("[" + tag + "] " + message, context);
        }

        /// <summary>Formatted variant; arguments are not evaluated when the symbol is absent.</summary>
        [System.Diagnostics.Conditional("BELLWROUGHT_DEV")]
        public static void LogFormat(string tag, string format, params object[] args)
        {
            Debug.Log("[" + tag + "] " + string.Format(format, args));
        }
    }
}
