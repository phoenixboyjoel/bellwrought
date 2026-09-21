// Bellwrought.Tests.EditMode — SHARED_CONTRACTS §9 direction rules over every .asmdef under Assets/Bellwrought (QA_MATRIX E24).
using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    [Category("Contract")]
    public sealed class AssemblyReferenceTests
    {
        [Serializable]
        private sealed class AsmdefJson
        {
            public string name = "";
            public string[] references = new string[0];
            public string[] includePlatforms = new string[0];
            public string[] defineConstraints = new string[0];
        }

        private sealed class Asmdef
        {
            public string Name;
            public string Path;
            public List<string> References = new List<string>();
            public string[] IncludePlatforms;
            public string[] DefineConstraints;
        }

        private const string Contracts = "Bellwrought.Contracts";
        private const string CoreAsm = "Bellwrought.Core";
        private const string Combat = "Bellwrought.Combat";
        private const string Player = "Bellwrought.Player";
        private const string Input = "Bellwrought.Input";
        private const string Camera = "Bellwrought.Camera";
        private const string Bosses = "Bellwrought.Bosses";
        private const string Presentation = "Bellwrought.Presentation";
        private const string Hub = "Bellwrought.Hub";
        private const string Menus = "Bellwrought.Menus";
        private const string SettingsAsm = "Bellwrought.Settings";
        private const string ArenaAsm = "Bellwrought.Arena";
        private const string Morrowfang = "Bellwrought.Bosses.Morrowfang";
        private const string Diagnostics = "Bellwrought.Diagnostics";
        private const string Capture = "Bellwrought.Capture";
        private const string EditorAsm = "Bellwrought.Editor";
        private const string TestsPrefix = "Bellwrought.Tests.";

        /// <summary>Exact allowed reference sets for the runtime assemblies (SHARED_CONTRACTS §9 table).</summary>
        private static readonly Dictionary<string, string[]> RuntimeAllowed = new Dictionary<string, string[]>
        {
            { Contracts, new string[0] },
            { CoreAsm, new[] { Contracts } },
            { Combat, new[] { Contracts, CoreAsm } },
            { Player, new[] { Contracts, CoreAsm, Combat } },
            { Input, new[] { Contracts, CoreAsm, "Unity.InputSystem" } },
            { Camera, new[] { Contracts, CoreAsm, "Unity.Cinemachine" } },
            { Bosses, new[] { Contracts, CoreAsm, Combat } },
            // D-016 outline: a URP ScriptableRendererFeature cannot be written without the two URP runtime
            // assemblies (fix wave 2, B6 shared-contract request; SHARED_CONTRACTS section 9 widened to match).
            // The Unrung Cloister (Fencepost 2). A composition layer: it assembles the player, the bosses, the camera
            // and the HUD into one walkable space, so it may reference them. Nothing references Hub in return.
            { Hub, new[] { Contracts, CoreAsm, Combat, Player, Bosses, Input, Camera, Presentation,
                           "Unity.InputSystem", "Unity.Cinemachine", "Unity.TextMeshPro", "UnityEngine.UI" } },
            // Wave D, D-1 (PLAYABLE_SPEC §3): the boss arena's composition root. The same kind of layer as Hub and
            // allowed the same set, plus the per-boss assembly whose MorrowfangArenaRoot handshake it performs. It
            // exists because SHARED_CONTRACTS §9 forbids Bellwrought.Bosses from referencing Player, Input or Camera —
            // the arena root needs all three, so it cannot live in a boss assembly. Nothing references Arena in return.
            // It also reaches Menus, one way, to answer MenuScreenStack.SetFightInProgressProbe — a seam D2 published
            // for D1 by name, because only the arena root knows whether the encounter is actually live. Arena → Menus
            // adds no cycle: Menus references neither Arena, Bosses, Player nor Camera.
            { ArenaAsm, new[] { Contracts, CoreAsm, Combat, Player, Bosses, Morrowfang, Input, Camera, Presentation, Menus,
                           "Unity.InputSystem", "Unity.Cinemachine", "Unity.TextMeshPro", "UnityEngine.UI" } },
            { Presentation, new[] { Contracts, CoreAsm, "UnityEngine.UI", "Unity.TextMeshPro",
                                    "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime" } },
            // D2 (Wave D): the Bootstrap-hosted screen stack, pause router, title screen and the scenes' menus. A
            // composition layer in the same sense as Hub — it assembles Presentation's canvas conventions with the
            // Gameplay/Pause action owned by Input, because pause must be read off-tick (at Time.timeScale 0 no tick
            // ever runs again, so a tick-read flag can pause the game and never un-pause it). Only Bellwrought.Arena
            // references Menus, one way, to register its fight-in-progress probe (see the Arena row).
            { Menus, new[] { Contracts, CoreAsm, Input, Presentation,
                             "Unity.InputSystem", "Unity.TextMeshPro", "UnityEngine.UI" } },
            // D3 (Wave D): the settings screen and the subscriber that makes settings apply. A composition layer of
            // the same kind as Hub, Arena and Menus — it is the ONE place allowed to know about Core's document, the
            // Presentation services that consume accessibility, the Input rig that consumes controls, and the Menus
            // stack the screen is pushed onto, precisely so none of those four has to know about the others. It
            // reaches URP for the two render-pipeline knobs a display setting owns (render scale, MSAA). Nothing
            // references Settings in return; the hub alcove opens the screen through Core's SettingsScreenLink.
            { SettingsAsm, new[] { Contracts, CoreAsm, Input, Presentation, Menus,
                                   "Unity.TextMeshPro", "UnityEngine.UI",
                                   "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime" } },
        };

        private static readonly string[] NonRuntime = { Diagnostics, Capture, EditorAsm };

        private static bool IsTests(string name) => name.StartsWith(TestsPrefix, StringComparison.Ordinal);
        private static bool IsPerBoss(string name) => name.StartsWith(Bosses + ".", StringComparison.Ordinal);
        private static bool IsDomainEditor(string name) => name != EditorAsm && name.EndsWith(".Editor", StringComparison.Ordinal) && name.StartsWith("Bellwrought.", StringComparison.Ordinal);
        private static bool IsNonRuntime(string name) => Array.IndexOf(NonRuntime, name) >= 0 || IsTests(name) || IsDomainEditor(name);

        private static List<Asmdef> LoadAll()
        {
            string root = Path.Combine(Application.dataPath, "Bellwrought");
            Assert.IsTrue(Directory.Exists(root), "Assets/Bellwrought missing");
            string[] files = Directory.GetFiles(root, "*.asmdef", SearchOption.AllDirectories);
            Dictionary<string, string> guidToName = new Dictionary<string, string>();
            List<Asmdef> list = new List<Asmdef>();
            foreach (string file in files)
            {
                AsmdefJson json = JsonUtility.FromJson<AsmdefJson>(File.ReadAllText(file));
                Asmdef a = new Asmdef
                {
                    Name = json.name,
                    Path = file.Replace('\\', '/'),
                    IncludePlatforms = json.includePlatforms ?? new string[0],
                    DefineConstraints = json.defineConstraints ?? new string[0],
                };
                if (json.references != null) a.References.AddRange(json.references);
                list.Add(a);
                string meta = file + ".meta";
                if (File.Exists(meta))
                {
                    foreach (string line in File.ReadAllLines(meta))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("guid:", StringComparison.Ordinal)) { guidToName[t.Substring(5).Trim()] = json.name; break; }
                    }
                }
            }
            foreach (Asmdef a in list)
            {
                for (int i = 0; i < a.References.Count; i++)
                {
                    string r = a.References[i];
                    if (!r.StartsWith("GUID:", StringComparison.OrdinalIgnoreCase)) continue;
                    string guid = r.Substring(5).Trim();
                    string resolved;
                    if (guidToName.TryGetValue(guid, out resolved)) a.References[i] = resolved;
                }
            }
            return list;
        }

        [Test]
        public void Assemblies_NoForbiddenReferences()
        {
            List<Asmdef> all = LoadAll();
            Assert.IsTrue(all.Count >= 2, "expected at least Contracts and Core asmdefs");
            List<string> failures = new List<string>();
            HashSet<string> names = new HashSet<string>();

            foreach (Asmdef a in all)
            {
                if (!a.Name.StartsWith("Bellwrought.", StringComparison.Ordinal))
                {
                    failures.Add(a.Path + ": assembly name must start with 'Bellwrought.' (found '" + a.Name + "')");
                    continue;
                }
                if (!names.Add(a.Name)) failures.Add(a.Path + ": duplicate assembly name " + a.Name);

                foreach (string r in a.References)
                {
                    if (r.StartsWith("GUID:", StringComparison.OrdinalIgnoreCase))
                        failures.Add(a.Name + ": unresolved GUID reference " + r + " (use name references; 'Use GUIDs' off)");
                }

                if (IsTests(a.Name))
                {
                    if (Array.IndexOf(a.DefineConstraints, "UNITY_INCLUDE_TESTS") < 0)
                        failures.Add(a.Name + ": test assemblies need defineConstraints [\"UNITY_INCLUDE_TESTS\"]");
                    if (a.Name == "Bellwrought.Tests.EditMode" && !(a.IncludePlatforms.Length == 1 && a.IncludePlatforms[0] == "Editor"))
                        failures.Add(a.Name + ": EditMode tests must target the Editor platform only");
                    continue; // tests may reference anything
                }

                if (a.Name == EditorAsm || IsDomainEditor(a.Name))
                {
                    // D-017: Bellwrought.Editor and every Bellwrought.<Domain>.Editor are Editor-platform only and never reference tests.
                    if (!(a.IncludePlatforms.Length == 1 && a.IncludePlatforms[0] == "Editor"))
                        failures.Add(a.Name + ": includePlatforms must be exactly [\"Editor\"]");
                    foreach (string r in a.References)
                        if (IsTests(r)) failures.Add(a.Name + ": must not reference tests (" + r + ")");
                    continue;
                }

                if (a.Name == Diagnostics || a.Name == Capture)
                {
                    string needed = a.Name == Diagnostics ? "BELLWROUGHT_DEV" : "BELLWROUGHT_QA";
                    if (Array.IndexOf(a.DefineConstraints, needed) < 0)
                        failures.Add(a.Name + ": defineConstraints must include " + needed);
                    foreach (string r in a.References)
                    {
                        if (r == EditorAsm || IsTests(r)) failures.Add(a.Name + ": must not reference " + r);
                        if (a.Name == Capture && r == Diagnostics) failures.Add(a.Name + ": Capture must not reference Diagnostics (dev menus sit above capture, not below it)");
                    }
                    continue;
                }

                // Runtime assembly: never Diagnostics/Capture/Editor/Tests, and only the table's set.
                foreach (string r in a.References)
                {
                    if (IsNonRuntime(r)) failures.Add(a.Name + ": runtime assembly references non-runtime assembly " + r);
                }
                string[] allowed;
                if (RuntimeAllowed.TryGetValue(a.Name, out allowed))
                {
                    foreach (string r in a.References)
                        if (Array.IndexOf(allowed, r) < 0 && !IsNonRuntime(r))
                            failures.Add(a.Name + ": reference to " + r + " is outside SHARED_CONTRACTS §9 (allowed: " + string.Join(", ", allowed) + ")");
                }
                else if (IsPerBoss(a.Name))
                {
                    string[] bossAllowed = { Contracts, CoreAsm, Combat, Bosses };
                    foreach (string r in a.References)
                        if (Array.IndexOf(bossAllowed, r) < 0 && !IsNonRuntime(r))
                            failures.Add(a.Name + ": per-boss assembly may reference only Contracts, Core, Combat, Bosses (found " + r + ")");
                }
                else
                {
                    failures.Add(a.Name + ": unknown runtime assembly; declare it in SHARED_CONTRACTS §9 and in this test's table");
                }
            }

            // Specific direction rules spelled out in §9, asserted by name so a failure message names the rule.
            AssertNoReference(all, Player, Input, failures);
            AssertNoReference(all, Player, Camera, failures);
            AssertNoReference(all, Bosses, Player, failures);
            AssertNoReference(all, Bosses, Input, failures);
            AssertNoReference(all, Bosses, Camera, failures);
            AssertNoReference(all, Contracts, CoreAsm, failures);

            if (failures.Count > 0) Assert.Fail(string.Join("\n", failures));
        }

        [Test]
        public void Core_ReferencesOnlyContracts()
        {
            Asmdef core = Find(LoadAll(), CoreAsm);
            Assert.IsNotNull(core, "Bellwrought.Core.asmdef missing");
            CollectionAssert.AreEquivalent(new[] { Contracts }, core.References);
            Assert.AreEqual(0, core.IncludePlatforms.Length, "Core is a runtime assembly for every platform");
        }

        [Test]
        public void Contracts_HasNoReferences()
        {
            Asmdef contracts = Find(LoadAll(), Contracts);
            Assert.IsNotNull(contracts);
            Assert.AreEqual(0, contracts.References.Count);
        }

        private static Asmdef Find(List<Asmdef> all, string name)
        {
            foreach (Asmdef a in all) if (a.Name == name) return a;
            return null;
        }

        private static void AssertNoReference(List<Asmdef> all, string from, string to, List<string> failures)
        {
            Asmdef a = Find(all, from);
            if (a == null) return; // assembly not authored yet; the rule applies once it exists
            if (a.References.Contains(to)) failures.Add(from + " must never reference " + to + " (SHARED_CONTRACTS §9 direction rule)");
        }
    }
}
