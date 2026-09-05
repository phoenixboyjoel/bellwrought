// Bellwrought.Editor — the internal BuildProfile surface we depend on, resolved by reflection with readable failures.
// Verified against 6000.3.21f1 (Docs/WaveB/B1_core_build_save_report.md "Verified facts"): BuildProfile is in
// UnityEditor.CoreModule; `internal static BuildProfile CreateInstance(BuildTarget, StandaloneBuildSubtarget)`;
// internal properties `buildTarget`, `subtarget`, `platformBuildProfile` (BuildProfilePlatformSettingsBase, internal class
// with protected-internal `development` / `allowDebugging` / `connectProfiler` / `buildWithDeepProfilingSupport`).
// EditMode test BuildProfileApiTests fails with the same messages when Unity renames any of these.
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace Bellwrought.Editor
{
    public static class BuildProfileReflection
    {
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public const string CreateInstanceName = "CreateInstance";
        public const string BuildTargetProperty = "buildTarget";
        public const string SubtargetProperty = "subtarget";
        public const string PlatformSettingsProperty = "platformBuildProfile";
        public const string DevelopmentProperty = "development";
        public const string AllowDebuggingProperty = "allowDebugging";
        public const string ConnectProfilerProperty = "connectProfiler";
        public const string DeepProfilingProperty = "buildWithDeepProfilingSupport";

        /// <summary>`internal static BuildProfile CreateInstance(BuildTarget, StandaloneBuildSubtarget)`; null with a message when gone.</summary>
        public static MethodInfo FindCreateInstance(out string problem)
        {
            problem = null;
            MethodInfo m = typeof(BuildProfile).GetMethod(CreateInstanceName, AnyStatic, null, new[] { typeof(BuildTarget), typeof(StandaloneBuildSubtarget) }, null);
            if (m == null)
            {
                problem = "UnityEditor.Build.Profile.BuildProfile no longer declares static " + CreateInstanceName + "(BuildTarget, StandaloneBuildSubtarget) in " + typeof(BuildProfile).Assembly.GetName().Name + " (" + Describe() + "). Update BuildProfileReflection for this Unity version.";
                return null;
            }
            if (m.ReturnType != typeof(BuildProfile))
            {
                problem = CreateInstanceName + "(BuildTarget, StandaloneBuildSubtarget) now returns " + m.ReturnType.Name + " instead of BuildProfile.";
                return null;
            }
            return m;
        }

        public static PropertyInfo FindProfileProperty(string name, out string problem)
        {
            problem = null;
            PropertyInfo p = typeof(BuildProfile).GetProperty(name, AnyInstance);
            if (p == null) problem = "BuildProfile no longer has a property named '" + name + "' (" + Describe() + ").";
            return p;
        }

        /// <summary>The platform-settings object type (internal BuildProfilePlatformSettingsBase) via the property's declared type.</summary>
        public static Type PlatformSettingsType(out string problem)
        {
            PropertyInfo p = FindProfileProperty(PlatformSettingsProperty, out problem);
            return p != null ? p.PropertyType : null;
        }

        public static PropertyInfo FindPlatformSettingProperty(string name, out string problem)
        {
            Type t = PlatformSettingsType(out problem);
            if (t == null) return null;
            PropertyInfo p = t.GetProperty(name, AnyInstance);
            if (p == null) problem = t.FullName + " no longer has a property named '" + name + "'.";
            else if (p.GetSetMethod(true) == null) { problem = t.FullName + "." + name + " has no setter."; return null; }
            return p;
        }

        /// <summary>Creates an unsaved Windows x64 player profile. Null with a message when the internal API moved.</summary>
        public static BuildProfile CreateStandaloneWindows64(out string problem)
        {
            MethodInfo m = FindCreateInstance(out problem);
            if (m == null) return null;
            try
            {
                object result = m.Invoke(null, new object[] { BuildTarget.StandaloneWindows64, StandaloneBuildSubtarget.Player });
                BuildProfile profile = result as BuildProfile;
                if (profile == null) problem = CreateInstanceName + " returned null for StandaloneWindows64/Player (is the Windows Build Support module installed?)";
                return profile;
            }
            catch (TargetInvocationException e)
            {
                Exception inner = e.InnerException ?? e;
                problem = CreateInstanceName + "(StandaloneWindows64, Player) threw " + inner.GetType().Name + ": " + inner.Message;
                return null;
            }
        }

        public static bool TryGetBuildTarget(BuildProfile profile, out BuildTarget target, out string problem)
        {
            target = BuildTarget.NoTarget;
            PropertyInfo p = FindProfileProperty(BuildTargetProperty, out problem);
            if (p == null || profile == null) return false;
            object v = p.GetValue(profile, null);
            if (!(v is BuildTarget)) { problem = BuildTargetProperty + " is not a BuildTarget"; return false; }
            target = (BuildTarget)v;
            return true;
        }

        public static bool TryGetSubtarget(BuildProfile profile, out StandaloneBuildSubtarget subtarget, out string problem)
        {
            subtarget = StandaloneBuildSubtarget.Default;
            PropertyInfo p = FindProfileProperty(SubtargetProperty, out problem);
            if (p == null || profile == null) return false;
            object v = p.GetValue(profile, null);
            if (!(v is StandaloneBuildSubtarget)) { problem = SubtargetProperty + " is not a StandaloneBuildSubtarget"; return false; }
            subtarget = (StandaloneBuildSubtarget)v;
            return true;
        }

        /// <summary>Reads a bool platform setting (development, allowDebugging, …). False with a message when unavailable.</summary>
        public static bool TryGetPlatformBool(BuildProfile profile, string name, out bool value, out string problem)
        {
            value = false;
            PropertyInfo settingsProp = FindProfileProperty(PlatformSettingsProperty, out problem);
            if (settingsProp == null || profile == null) return false;
            object settings = settingsProp.GetValue(profile, null);
            if (settings == null) { problem = PlatformSettingsProperty + " is null on this profile (platform settings not created yet)"; return false; }
            PropertyInfo p = settings.GetType().GetProperty(name, AnyInstance);
            if (p == null) { problem = settings.GetType().FullName + " has no property '" + name + "'"; return false; }
            object v = p.GetValue(settings, null);
            if (!(v is bool)) { problem = name + " is not a bool"; return false; }
            value = (bool)v;
            return true;
        }

        /// <summary>Writes a bool platform setting. Best effort: false with a message, never throws.</summary>
        public static bool TrySetPlatformBool(BuildProfile profile, string name, bool value, out string problem)
        {
            problem = null;
            PropertyInfo settingsProp = FindProfileProperty(PlatformSettingsProperty, out problem);
            if (settingsProp == null || profile == null) return false;
            object settings = settingsProp.GetValue(profile, null);
            if (settings == null) { problem = PlatformSettingsProperty + " is null on this profile (platform settings not created yet)"; return false; }
            PropertyInfo p = settings.GetType().GetProperty(name, AnyInstance);
            if (p == null) { problem = settings.GetType().FullName + " has no property '" + name + "'"; return false; }
            MethodInfo setter = p.GetSetMethod(true);
            if (setter == null) { problem = name + " has no setter"; return false; }
            try
            {
                setter.Invoke(settings, new object[] { value });
                return true;
            }
            catch (TargetInvocationException e)
            {
                Exception inner = e.InnerException ?? e;
                problem = "setting " + name + " threw " + inner.GetType().Name + ": " + inner.Message;
                return false;
            }
        }

        /// <summary>One line for diagnostics: assembly, version, and which members were found.</summary>
        public static string Describe()
        {
            Type t = typeof(BuildProfile);
            string p1, p2, p3, p4;
            bool create = FindCreateInstanceQuiet();
            bool bt = t.GetProperty(BuildTargetProperty, AnyInstance) != null;
            bool st = t.GetProperty(SubtargetProperty, AnyInstance) != null;
            PropertyInfo ps = t.GetProperty(PlatformSettingsProperty, AnyInstance);
            bool dev = ps != null && ps.PropertyType.GetProperty(DevelopmentProperty, AnyInstance) != null;
            p1 = create ? "CreateInstance(BuildTarget,StandaloneBuildSubtarget)=yes" : "CreateInstance(BuildTarget,StandaloneBuildSubtarget)=NO";
            p2 = bt ? "buildTarget=yes" : "buildTarget=NO";
            p3 = st ? "subtarget=yes" : "subtarget=NO";
            p4 = ps != null ? (PlatformSettingsProperty + "=" + ps.PropertyType.Name + (dev ? " development=yes" : " development=NO")) : (PlatformSettingsProperty + "=NO");
            return t.Assembly.GetName().Name + " unity " + UnityEngine.Application.unityVersion + ": " + p1 + ", " + p2 + ", " + p3 + ", " + p4;
        }

        private static bool FindCreateInstanceQuiet()
        {
            return typeof(BuildProfile).GetMethod(CreateInstanceName, AnyStatic, null, new[] { typeof(BuildTarget), typeof(StandaloneBuildSubtarget) }, null) != null;
        }
    }
}
