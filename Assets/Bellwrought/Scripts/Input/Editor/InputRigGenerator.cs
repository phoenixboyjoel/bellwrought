// Bellwrought.Input.Editor — generates Prefabs/Input/InputRig.prefab from code (D-017) after validating the action asset.
// Run by ContentCommands.Regenerate (root only, WAVE_B_RULES §2). Never hand-authors .meta files: SaveAsPrefabAsset keeps the
// existing GUID when the prefab already exists.
using System;
using System.Collections.Generic;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;

namespace Bellwrought.Input.Editor
{
    public static class InputRigGenerator
    {
        public const string PrefabFolder = "Assets/Bellwrought/Prefabs/Input";

        [ContentGenerator(200)]
        public static void Generate(ContentContext ctx)
        {
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionNames.AssetPath);
            if (asset == null)
            {
                ctx.Error("InputRigGenerator: action asset missing at " + InputActionNames.AssetPath);
                return;
            }
            List<string> problems = new List<string>();
            InputActionsValidator.Validate(asset, problems);
            for (int i = 0; i < problems.Count; i++) ctx.Error("InputActionsValidator: " + problems[i]);
            if (problems.Count > 0) return;

            EditorFolders.Ensure("Assets/Bellwrought/Prefabs");
            EditorFolders.Ensure(PrefabFolder);
            GameObject go = new GameObject(InputRig.RootName);
            try
            {
                InputRigBuilder.BuildForAuthoring(go, asset);
                bool ok;
                PrefabUtility.SaveAsPrefabAsset(go, InputRig.PrefabPath, out ok);
                if (!ok) ctx.Error("InputRigGenerator: SaveAsPrefabAsset failed for " + InputRig.PrefabPath);
                else ctx.Add(InputRig.PrefabPath, "prefab: InputRig (IInputSource host; " + asset.actionMaps.Count + " maps)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    /// <summary>Shared folder helper for the B3 generators.</summary>
    public static class EditorFolders
    {
        public static void Ensure(string assetFolder)
        {
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            int slash = assetFolder.LastIndexOf('/');
            if (slash <= 0) return;
            string parent = assetFolder.Substring(0, slash);
            string name = assetFolder.Substring(slash + 1);
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    /// <summary>
    /// Editor-side validation of Bellwrought.inputactions against the loaded Input System: required maps/actions, unique
    /// ids, zero Hard conflicts in the defaults, Developer map = function keys only, and every binding path resolving to a
    /// real control on a temporary device of its layout (the authoritative check of the paths the offline validator only
    /// matched against source text).
    /// </summary>
    public static class InputActionsValidator
    {
        public static void Validate(InputActionAsset asset, List<string> problems)
        {
            if (asset == null) { problems.Add("asset is null"); return; }
            string[] requiredMaps = { InputActionNames.GameplayMap, InputActionNames.UiMap, InputActionNames.DeveloperMap };
            for (int i = 0; i < requiredMaps.Length; i++)
                if (asset.FindActionMap(requiredMaps[i], false) == null) problems.Add("map missing: " + requiredMaps[i]);
            InputActionMap gameplay = asset.FindActionMap(InputActionNames.GameplayMap, false);
            if (gameplay != null)
            {
                string[] required =
                {
                    InputActionNames.Move, InputActionNames.Look, InputActionNames.LookDelta, InputActionNames.Light, InputActionNames.Heavy,
                    InputActionNames.Guard, InputActionNames.Dodge, InputActionNames.HardLock, InputActionNames.TargetSwitch, InputActionNames.WeaponArt,
                    InputActionNames.Utility, InputActionNames.Phial, InputActionNames.Interact, InputActionNames.WeaponSwitch, InputActionNames.Records,
                    InputActionNames.Pause, InputActionNames.CameraZoom, InputActionNames.CameraRecenter
                };
                for (int i = 0; i < required.Length; i++)
                    if (gameplay.FindAction(required[i], false) == null) problems.Add("Gameplay action missing: " + required[i]);
            }
            if (asset.controlSchemes.Count != 2) problems.Add("expected 2 control schemes, found " + asset.controlSchemes.Count);

            HashSet<Guid> ids = new HashSet<Guid>();
            ReadOnlyArray<InputActionMap> maps = asset.actionMaps;
            for (int m = 0; m < maps.Count; m++)
            {
                InputActionMap map = maps[m];
                if (!ids.Add(map.id)) problems.Add("duplicate id on map " + map.name);
                ReadOnlyArray<InputAction> actions = map.actions;
                for (int a = 0; a < actions.Count; a++)
                    if (!ids.Add(actions[a].id)) problems.Add("duplicate id on action " + map.name + "/" + actions[a].name);
                ReadOnlyArray<InputBinding> bindings = map.bindings;
                for (int b = 0; b < bindings.Count; b++)
                    if (!ids.Add(bindings[b].id)) problems.Add("duplicate id on binding " + map.name + " " + bindings[b].path);
            }

            List<BindingConflict> conflicts = new List<BindingConflict>();
            int hard = BindingConflictDetector.FindConflicts(asset, BindingOverrideService.RebindableMaps, InputActionNames.AllowedSharedPairs, conflicts);
            for (int i = 0; i < conflicts.Count; i++)
                if (conflicts[i].Severity == ConflictSeverity.Hard) problems.Add("default bindings conflict: " + conflicts[i]);
            if (hard != 0 && conflicts.Count == 0) problems.Add("conflict count mismatch");

            InputActionMap dev = asset.FindActionMap(InputActionNames.DeveloperMap, false);
            if (dev != null)
            {
                ReadOnlyArray<InputBinding> bindings = dev.bindings;
                for (int b = 0; b < bindings.Count; b++)
                {
                    string p = bindings[b].path;
                    if (!p.StartsWith("<Keyboard>/f", StringComparison.Ordinal)) problems.Add("Developer binding is not a function key: " + p);
                }
            }

            ValidatePathsOnDevices(asset, problems);
        }

        private static void ValidatePathsOnDevices(InputActionAsset asset, List<string> problems)
        {
            Dictionary<string, InputDevice> temp = new Dictionary<string, InputDevice>(StringComparer.Ordinal);
            try
            {
                ReadOnlyArray<InputActionMap> maps = asset.actionMaps;
                for (int m = 0; m < maps.Count; m++)
                {
                    ReadOnlyArray<InputBinding> bindings = maps[m].bindings;
                    for (int b = 0; b < bindings.Count; b++)
                    {
                        InputBinding binding = bindings[b];
                        if (binding.isComposite) continue;
                        string path = binding.path;
                        string layoutName = InputControlPath.TryGetDeviceLayout(path);
                        if (string.IsNullOrEmpty(layoutName)) { problems.Add("binding path has no device layout: " + path); continue; }
                        InputDevice device;
                        if (!temp.TryGetValue(layoutName, out device))
                        {
                            InputControlLayout layout = InputSystem.LoadLayout(layoutName);
                            if (layout == null) { problems.Add("unknown device layout <" + layoutName + "> in " + path); continue; }
                            try { device = InputSystem.AddDevice(layoutName, "BellwroughtValidator_" + layoutName); }
                            catch (Exception ex) { problems.Add("cannot instantiate <" + layoutName + ">: " + ex.Message); continue; }
                            temp[layoutName] = device;
                        }
                        if (InputControlPath.TryFindControl(device, path) == null) problems.Add("binding path does not resolve on <" + layoutName + ">: " + path);
                    }
                }
            }
            finally
            {
                foreach (KeyValuePair<string, InputDevice> kv in temp)
                    if (kv.Value != null && kv.Value.added) InputSystem.RemoveDevice(kv.Value);
            }
        }
    }
}
