// Bellwrought.Capture — runner exit codes the wrappers decode (Tools\_capture_common.ps1 / run_build.ps1):
// 0 pass · 10 analysis flags · 20 scenario timeout · 30 exception logged.
using UnityEngine;

namespace Bellwrought.Capture
{
    public static class QaExit
    {
        public const int Pass = 0;
        public const int Flags = 10;
        public const int Timeout = 20;
        public const int Exception = 30;

        public static string Describe(int code)
        {
            switch (code)
            {
                case Pass: return "pass";
                case Flags: return "flags";
                case Timeout: return "scenario-timeout";
                case Exception: return "exception";
                default: return "exit-" + code;
            }
        }

        /// <summary>Quits the player with the code; in the Editor it only logs (PlayMode tests and the F2 menu keep running).</summary>
        public static void Exit(int code)
        {
            Debug.Log("[QA] exit " + code + " (" + Describe(code) + ")");
            if (Application.isEditor) return;
            Application.Quit(code);
        }
    }
}
