// Bellwrought.Core — build provenance shown on the title and written into every record.json (SHARED_CONTRACTS §9).
using UnityEngine;

namespace Bellwrought.Core
{
    /// <summary>
    /// Generated before every build by <c>Bellwrought.Editor.BuildCommands.Build</c> into
    /// <see cref="AssetPath"/> (a Resources folder under the gitignored Generated tree) and loaded at runtime through
    /// <see cref="Current"/>. In the Editor, or when no asset was generated, <see cref="Current"/> is a transient
    /// instance whose profile is "Editor" / "Unknown" and whose <see cref="Dirty"/> flag is true.
    /// </summary>
    public sealed class BuildInfo : ScriptableObject
    {
        public const string ResourcePath = "BuildInfo";
        public const string AssetFolder = "Assets/Bellwrought/Generated/Resources";
        public const string AssetPath = AssetFolder + "/BuildInfo.asset";

        [SerializeField] private string commit = "";
        [SerializeField] private bool dirty = true;
        [SerializeField] private string profile = "Editor";
        [SerializeField] private string defines = "";
        [SerializeField] private string unityVersion = "";
        [SerializeField] private string builtUtc = "";
        [SerializeField] private string version = "";

        private static BuildInfo s_current;

        /// <summary>Full git commit hash (40 hex) or "unknown".</summary>
        public string Commit => commit;
        /// <summary>First seven characters of <see cref="Commit"/> (the build7 used in artifact names).</summary>
        public string Commit7 => commit != null && commit.Length >= 7 ? commit.Substring(0, 7) : commit;
        /// <summary>True when the working tree had uncommitted changes at build time (must be false for Release).</summary>
        public bool Dirty => dirty;
        /// <summary>Development | QACapture | ReleaseWin64 | Editor.</summary>
        public string Profile => profile;
        /// <summary>Profile scripting defines joined with ';' (empty for Release).</summary>
        public string Defines => defines;
        public string UnityVersion => unityVersion;
        /// <summary>ISO-8601 UTC.</summary>
        public string BuiltUtc => builtUtc;
        /// <summary>PlayerSettings.bundleVersion at build time.</summary>
        public string Version => version;

        public static BuildInfo Current
        {
            get
            {
                if (s_current != null) return s_current;
                s_current = Resources.Load<BuildInfo>(ResourcePath);
                if (s_current == null)
                {
                    s_current = CreateInstance<BuildInfo>();
                    s_current.hideFlags = HideFlags.HideAndDontSave;
                    s_current.profile = Application.isEditor ? "Editor" : "Unknown";
                    s_current.unityVersion = Application.unityVersion;
                    s_current.version = Application.version;
                    s_current.dirty = true;
                }
                return s_current;
            }
        }

        /// <summary>Editor-side generator entry point; runtime code never calls this.</summary>
        public void Populate(string commitHash, bool isDirty, string profileName, string defineSymbols, string unity, string builtUtcIso, string bundleVersion)
        {
            commit = commitHash ?? "";
            dirty = isDirty;
            profile = profileName ?? "";
            defines = defineSymbols ?? "";
            unityVersion = unity ?? "";
            builtUtc = builtUtcIso ?? "";
            version = bundleVersion ?? "";
        }

        /// <summary>Compact JSON for record.json / build-report.json embedding.</summary>
        public string ToJson()
        {
            return JsonUtility.ToJson(this, false);
        }

        /// <summary>Single line for the title screen: "v0.1.0 ReleaseWin64 ab12cd3 2026-10-03".</summary>
        public string TitleLine()
        {
            string date = builtUtc != null && builtUtc.Length >= 10 ? builtUtc.Substring(0, 10) : "";
            return "v" + version + " " + profile + " " + Commit7 + (dirty ? "*" : "") + " " + date;
        }

        public override string ToString()
        {
            return "BuildInfo(" + TitleLine() + ", unity " + unityVersion + ", defines [" + defines + "])";
        }
    }
}
