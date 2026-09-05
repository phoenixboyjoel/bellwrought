// Bellwrought.Editor — content-generator discovery (DECISIONS D-017).
// Domain assemblies (Bellwrought.<Domain>.Editor) mark `public static void X(ContentContext ctx)` methods with
// [ContentGenerator(order)]; ContentCommands.Regenerate finds them by reflection over the loaded editor assemblies and
// runs them in ascending order. Generators build scenes, prefabs, and data assets deterministically through UnityEditor
// APIs so no scene or prefab is ever hand-authored (CLAUDE.md non-negotiables). Only root runs Regenerate (WAVE_B_RULES §2).
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Bellwrought.Editor
{
    /// <summary>Marks a static generator entry point: <c>public static void Method(ContentContext ctx)</c>.</summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class ContentGeneratorAttribute : Attribute
    {
        /// <summary>Ascending run order. Data before prefabs before scenes: 100 data, 200 prefabs, 300 scenes, 400 settings.</summary>
        public int Order { get; }

        /// <summary>Optional filter name for <c>-bwOnly &lt;name&gt;</c>; defaults to the declaring type's name.</summary>
        public string Name { get; set; }

        public ContentGeneratorAttribute(int order)
        {
            Order = order;
        }
    }

    /// <summary>Handed to every generator; collects the report and gives generators a shared logging surface.</summary>
    public sealed class ContentContext
    {
        private readonly List<string> _items = new List<string>();
        private int _errors;
        private int _warnings;

        public string ProjectRoot { get; }
        public bool Verbose { get; }

        public int Generated => _items.Count;
        public int Errors => _errors;
        public int Warnings => _warnings;
        public IReadOnlyList<string> Items => _items;

        public ContentContext(string projectRoot, bool verbose)
        {
            ProjectRoot = projectRoot;
            Verbose = verbose;
        }

        /// <summary>Record one generated or refreshed asset path (counts toward <c>generated</c>).</summary>
        public void Add(string assetPath, string what)
        {
            _items.Add(assetPath + " (" + what + ")");
            if (Verbose) Debug.Log("[Content] + " + assetPath + " (" + what + ")");
        }

        public void Warn(string message)
        {
            _warnings++;
            Debug.LogWarning("[Content] " + message);
        }

        public void Error(string message)
        {
            _errors++;
            Debug.LogError("[Content] " + message);
        }
    }

    internal readonly struct GeneratorEntry
    {
        public readonly MethodInfo Method;
        public readonly ContentGeneratorAttribute Attribute;
        public readonly string Name;

        public GeneratorEntry(MethodInfo method, ContentGeneratorAttribute attribute)
        {
            Method = method;
            Attribute = attribute;
            Name = string.IsNullOrEmpty(attribute.Name) ? method.DeclaringType.Name : attribute.Name;
        }
    }

    internal static class ContentGeneratorRegistry
    {
        /// <summary>All [ContentGenerator] methods in loaded Bellwrought.* assemblies, ordered by (Order, declaring type, name).</summary>
        public static List<GeneratorEntry> Discover(List<string> problems)
        {
            List<GeneratorEntry> found = new List<GeneratorEntry>();
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                string asmName = asm.GetName().Name;
                if (!asmName.StartsWith("Bellwrought.", StringComparison.Ordinal)) continue;
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null) continue;
                    MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
                    for (int m = 0; m < methods.Length; m++)
                    {
                        MethodInfo method = methods[m];
                        ContentGeneratorAttribute attr = method.GetCustomAttribute<ContentGeneratorAttribute>(false);
                        if (attr == null) continue;
                        ParameterInfo[] ps = method.GetParameters();
                        bool shapeOk = method.IsPublic && method.ReturnType == typeof(void) && ps.Length == 1 && ps[0].ParameterType == typeof(ContentContext);
                        if (!shapeOk)
                        {
                            problems.Add(type.FullName + "." + method.Name + ": [ContentGenerator] methods must be 'public static void M(ContentContext ctx)'");
                            continue;
                        }
                        found.Add(new GeneratorEntry(method, attr));
                    }
                }
            }
            found.Sort(Compare);
            return found;
        }

        private static int Compare(GeneratorEntry a, GeneratorEntry b)
        {
            int c = a.Attribute.Order.CompareTo(b.Attribute.Order);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Method.DeclaringType.FullName, b.Method.DeclaringType.FullName);
            if (c != 0) return c;
            return string.CompareOrdinal(a.Method.Name, b.Method.Name);
        }
    }
}
