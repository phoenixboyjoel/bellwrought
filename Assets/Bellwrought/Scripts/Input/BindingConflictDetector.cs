// Bellwrought.Input — binding conflict detection (spec §12.1 "Detect conflicts"; A6 §4.2; QA E22).
// Unity does not provide this. Two bindings conflict when their effective paths are equal, their binding groups overlap
// (an empty group applies to every scheme) and they belong to different actions. Composite parts are compared by part.
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Bellwrought.Input
{
    public enum ConflictSeverity : byte
    {
        /// <summary>Same map, both actions can be live together: the player must resolve it.</summary>
        Hard,
        /// <summary>
        /// Different maps (Gameplay vs UI). <b>Both maps are enabled for the whole session</b> — <c>InputSystemSource.Bind</c>
        /// enables Gameplay and UI together and never swaps them, because disabling an action while its control is held
        /// leaves a stale press cache and swallows the first press after unpause (verified in PlayMode, 2026-09-05).
        /// A shared control is therefore safe only because the Gameplay side is suppressed by
        /// <c>InputSystemSource.GameplayEnabled</c> while a menu is up, so the UI side is the only one that acts then.
        /// That does <b>not</b> hold for <c>Gameplay/Pause</c>, which is deliberately exempt from that gate: a control
        /// shared between Pause and any UI action fires twice. Wave D moved <c>UI/Cancel</c> off Escape for that reason.
        /// Reported, never fatal, so the rebinding UI can show it.
        /// </summary>
        CrossMap,
        /// <summary>Same map but the pair is declared context-exclusive in InputActionNames.AllowedSharedPairs.</summary>
        Allowed,
    }

    public readonly struct BindingConflict
    {
        public readonly string MapA, ActionA;
        public readonly int BindingIndexA;
        public readonly string MapB, ActionB;
        public readonly int BindingIndexB;
        public readonly string Path;
        public readonly ConflictSeverity Severity;

        public BindingConflict(string mapA, string actionA, int bindingIndexA, string mapB, string actionB, int bindingIndexB, string path, ConflictSeverity severity)
        {
            MapA = mapA; ActionA = actionA; BindingIndexA = bindingIndexA;
            MapB = mapB; ActionB = actionB; BindingIndexB = bindingIndexB;
            Path = path; Severity = severity;
        }

        public override string ToString()
        {
            return Severity + ": " + MapA + "/" + ActionA + "[" + BindingIndexA + "] and " + MapB + "/" + ActionB + "[" + BindingIndexB + "] share " + Path;
        }
    }

    public static class BindingConflictDetector
    {
        private struct Entry
        {
            public string Map;
            public string Action;
            public int Index;      // index into action.bindings (the index ApplyBindingOverride takes)
            public string Path;    // effective path
            public string Groups;  // raw ';'-separated groups
        }

        /// <summary>Reports every conflict among the named maps. Returns the number of Hard conflicts.</summary>
        public static int FindConflicts(InputActionAsset asset, string[] mapNames, string[][] allowedPairs, List<BindingConflict> results)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            if (results == null) throw new ArgumentNullException(nameof(results));
            List<Entry> entries = Collect(asset, mapNames, null, -1, null);
            return Compare(entries, allowedPairs, results);
        }

        /// <summary>
        /// Would binding <paramref name="bindingIndex"/> of <paramref name="action"/> conflict if its effective path became
        /// <paramref name="candidatePath"/>? Only conflicts involving that binding are reported.
        /// </summary>
        public static int WouldConflict(InputActionAsset asset, string[] mapNames, string[][] allowedPairs, InputAction action, int bindingIndex, string candidatePath, List<BindingConflict> results)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (results == null) throw new ArgumentNullException(nameof(results));
            List<Entry> entries = Collect(asset, mapNames, action, bindingIndex, candidatePath);
            List<BindingConflict> all = new List<BindingConflict>();
            Compare(entries, allowedPairs, all);
            string map = action.actionMap != null ? action.actionMap.name : "";
            int hard = 0;
            for (int i = 0; i < all.Count; i++)
            {
                BindingConflict c = all[i];
                bool involvesA = c.MapA == map && c.ActionA == action.name && c.BindingIndexA == bindingIndex;
                bool involvesB = c.MapB == map && c.ActionB == action.name && c.BindingIndexB == bindingIndex;
                if (!involvesA && !involvesB) continue;
                results.Add(c);
                if (c.Severity == ConflictSeverity.Hard) hard++;
            }
            return hard;
        }

        private static List<Entry> Collect(InputActionAsset asset, string[] mapNames, InputAction substituteAction, int substituteIndex, string substitutePath)
        {
            List<Entry> entries = new List<Entry>(96);
            ReadOnlyArray<InputActionMap> maps = asset.actionMaps;
            for (int m = 0; m < maps.Count; m++)
            {
                InputActionMap map = maps[m];
                if (mapNames != null && Array.IndexOf(mapNames, map.name) < 0) continue;
                ReadOnlyArray<InputAction> actions = map.actions;
                for (int a = 0; a < actions.Count; a++)
                {
                    InputAction action = actions[a];
                    ReadOnlyArray<InputBinding> bindings = action.bindings;
                    for (int b = 0; b < bindings.Count; b++)
                    {
                        InputBinding binding = bindings[b];
                        if (binding.isComposite) continue; // the header names the composite, not a control
                        string path = binding.effectivePath;
                        if (ReferenceEquals(action, substituteAction) && b == substituteIndex) path = substitutePath;
                        if (string.IsNullOrEmpty(path)) continue;
                        entries.Add(new Entry { Map = map.name, Action = action.name, Index = b, Path = path, Groups = binding.groups });
                    }
                }
            }
            return entries;
        }

        private static int Compare(List<Entry> entries, string[][] allowedPairs, List<BindingConflict> results)
        {
            int hard = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry x = entries[i];
                for (int j = i + 1; j < entries.Count; j++)
                {
                    Entry y = entries[j];
                    if (x.Action == y.Action && x.Map == y.Map) continue; // same action: alternates, never a conflict
                    if (!string.Equals(x.Path, y.Path, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!GroupsOverlap(x.Groups, y.Groups)) continue;
                    ConflictSeverity severity;
                    if (x.Map != y.Map) severity = ConflictSeverity.CrossMap;
                    else if (IsAllowed(allowedPairs, x.Action, y.Action)) severity = ConflictSeverity.Allowed;
                    else { severity = ConflictSeverity.Hard; hard++; }
                    results.Add(new BindingConflict(x.Map, x.Action, x.Index, y.Map, y.Action, y.Index, x.Path, severity));
                }
            }
            return hard;
        }

        /// <summary>Empty groups apply to every scheme; otherwise the ';'-lists must share a name.</summary>
        public static bool GroupsOverlap(string a, string b)
        {
            if (IsEmptyGroups(a) || IsEmptyGroups(b)) return true;
            string[] ga = a.Split(';');
            string[] gb = b.Split(';');
            for (int i = 0; i < ga.Length; i++)
            {
                if (ga[i].Length == 0) continue;
                for (int j = 0; j < gb.Length; j++)
                    if (gb[j].Length > 0 && string.Equals(ga[i], gb[j], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool IsEmptyGroups(string g)
        {
            if (string.IsNullOrEmpty(g)) return true;
            for (int i = 0; i < g.Length; i++) if (g[i] != ';') return false;
            return true;
        }

        private static bool IsAllowed(string[][] allowedPairs, string a, string b)
        {
            if (allowedPairs == null) return false;
            for (int i = 0; i < allowedPairs.Length; i++)
            {
                string[] p = allowedPairs[i];
                if (p == null || p.Length != 2) continue;
                if ((p[0] == a && p[1] == b) || (p[0] == b && p[1] == a)) return true;
            }
            return false;
        }
    }
}
