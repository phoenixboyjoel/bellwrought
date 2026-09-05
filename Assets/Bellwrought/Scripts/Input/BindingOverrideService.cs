// Bellwrought.Input — rebinding with conflict detection and persistence (spec §12.1; A6 §4.2; QA E22).
// Overrides live on the runtime copy of the InputActionAsset and are saved as the Input System's own override JSON through
// IBindingStore. Protected actions (Pause, UI Navigate/Submit/Cancel/Point/Click) can never be rebound.
using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Bellwrought.Input
{
    public readonly struct RebindResult
    {
        public readonly bool Completed;
        public readonly bool Canceled;
        /// <summary>True when the new binding was kept (no hard conflict, or forced).</summary>
        public readonly bool Applied;
        public readonly string NewPath;
        public readonly int HardConflicts;

        public RebindResult(bool completed, bool canceled, bool applied, string newPath, int hardConflicts)
        {
            Completed = completed; Canceled = canceled; Applied = applied; NewPath = newPath; HardConflicts = hardConflicts;
        }
    }

    /// <summary>Handle for an interactive rebind in progress; disposing cancels it and releases the operation (A6: must be disposed).</summary>
    public sealed class RebindSession : IDisposable
    {
        private InputActionRebindingExtensions.RebindingOperation _op;
        private readonly InputAction _action;
        private readonly bool _reenable;

        internal RebindSession(InputActionRebindingExtensions.RebindingOperation op, InputAction action, bool reenable)
        {
            _op = op; _action = action; _reenable = reenable;
        }

        public bool IsActive => _op != null && _op.started && !_op.completed && !_op.canceled;

        public void Cancel()
        {
            if (_op != null && IsActive) _op.Cancel();
        }

        public void Dispose()
        {
            if (_op == null) return;
            InputActionRebindingExtensions.RebindingOperation op = _op;
            _op = null;
            op.Dispose();
            if (_reenable && _action != null && !_action.enabled) _action.Enable();
        }
    }

    public sealed class BindingOverrideService
    {
        public static readonly string[] RebindableMaps = { InputActionNames.GameplayMap, InputActionNames.UiMap };

        private readonly InputActionAsset _asset;
        private readonly IBindingStore _store;
        private readonly List<BindingConflict> _scratch = new List<BindingConflict>(16);

        /// <summary>Raised after any override change (load, apply, swap, restore).</summary>
        public event Action Changed;

        public BindingOverrideService(InputActionAsset asset, IBindingStore store)
        {
            _asset = asset ?? throw new ArgumentNullException(nameof(asset));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public InputActionAsset Asset => _asset;
        public IBindingStore Store => _store;

        public bool IsProtected(InputAction action)
        {
            if (action == null) return true;
            return Array.IndexOf(InputActionNames.ProtectedActions, action.name) >= 0;
        }

        /// <summary>Applies stored overrides; false when none exist or the JSON is unusable (defaults stay in force).</summary>
        public bool Load()
        {
            string json;
            if (!_store.TryRead(BindingStoreKeys.Bindings, out json) || string.IsNullOrEmpty(json)) return false;
            try
            {
                _asset.LoadBindingOverridesFromJson(json, true);
            }
            catch (Exception ex)
            {
                Bellwrought.Core.DevLog.Warn("Input", "binding overrides ignored: " + ex.Message);
                _asset.RemoveAllBindingOverrides();
                return false;
            }
            RaiseChanged();
            return true;
        }

        public void Save()
        {
            _store.Write(BindingStoreKeys.Bindings, _asset.SaveBindingOverridesAsJson());
        }

        /// <summary>Settings &gt; Controls &gt; restore defaults (§23.8).</summary>
        public void RestoreDefaults()
        {
            _asset.RemoveAllBindingOverrides();
            _store.Delete(BindingStoreKeys.Bindings);
            RaiseChanged();
        }

        public int FindConflicts(List<BindingConflict> results)
        {
            return BindingConflictDetector.FindConflicts(_asset, RebindableMaps, InputActionNames.AllowedSharedPairs, results);
        }

        public int WouldConflict(InputAction action, int bindingIndex, string candidatePath, List<BindingConflict> results)
        {
            return BindingConflictDetector.WouldConflict(_asset, RebindableMaps, InputActionNames.AllowedSharedPairs, action, bindingIndex, candidatePath, results);
        }

        /// <summary>
        /// Non-interactive override (UI "Replace" after a conflict prompt, or a test). Refused for protected actions and, unless
        /// <paramref name="force"/>, when a Hard conflict exists. Saves on success.
        /// </summary>
        public bool TryApplyOverride(InputAction action, int bindingIndex, string path, bool force, List<BindingConflict> conflicts)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (IsProtected(action)) return false;
            if (bindingIndex < 0 || bindingIndex >= action.bindings.Count) return false;
            if (string.IsNullOrEmpty(path)) return false;
            List<BindingConflict> list = conflicts ?? _scratch;
            if (ReferenceEquals(list, _scratch)) _scratch.Clear();
            int hard = WouldConflict(action, bindingIndex, path, list);
            if (hard > 0 && !force) return false;
            action.ApplyBindingOverride(bindingIndex, path);
            Save();
            RaiseChanged();
            return true;
        }

        /// <summary>UI "Swap with &lt;Action&gt;": exchanges the effective paths of two bindings and saves.</summary>
        public bool Swap(InputAction a, int indexA, InputAction b, int indexB)
        {
            if (a == null || b == null) return false;
            if (IsProtected(a) || IsProtected(b)) return false;
            if (indexA < 0 || indexA >= a.bindings.Count || indexB < 0 || indexB >= b.bindings.Count) return false;
            string pathA = a.bindings[indexA].effectivePath;
            string pathB = b.bindings[indexB].effectivePath;
            a.ApplyBindingOverride(indexA, pathB);
            b.ApplyBindingOverride(indexB, pathA);
            Save();
            RaiseChanged();
            return true;
        }

        public void RemoveOverride(InputAction action, int bindingIndex)
        {
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count) return;
            action.RemoveBindingOverride(bindingIndex);
            Save();
            RaiseChanged();
        }

        /// <summary>Index into action.bindings of the first non-composite binding in the scheme's group (-1 when none).</summary>
        public static int FindBindingIndex(InputAction action, ControlSchemeKind scheme)
        {
            if (action == null) return -1;
            string group = DeviceSchemeTracker.SchemeName(scheme);
            ReadOnlyArray<InputBinding> bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding b = bindings[i];
                if (b.isComposite || b.isPartOfComposite) continue;
                if (GlyphProvider.InGroup(b.groups, group)) return i;
            }
            return -1;
        }

        /// <summary>
        /// Interactive rebind (A6 §4.2): waits for a control on the scheme's devices, excludes pointer position/delta, cancels on
        /// Escape. On completion the new path is checked for conflicts; with a Hard conflict the override is reverted and the
        /// result reports the count so the UI can offer Swap / Replace / Cancel. The returned session must be disposed.
        /// </summary>
        public RebindSession BeginRebind(InputAction action, int bindingIndex, ControlSchemeKind scheme, Action<RebindResult> onDone)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (IsProtected(action) || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
            {
                if (onDone != null) onDone(new RebindResult(false, true, false, null, 0));
                return null;
            }
            bool wasEnabled = action.enabled;
            if (wasEnabled) action.Disable();
            string originalPath = action.bindings[bindingIndex].effectivePath;
            InputActionRebindingExtensions.RebindingOperation op = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Pointer>/position")
                .WithControlsExcluding("<Pointer>/delta")
                .WithCancelingThrough("<Keyboard>/escape")
                .WithBindingGroup(DeviceSchemeTracker.SchemeName(scheme));
            RebindSession session = new RebindSession(op, action, wasEnabled);
            op.OnCancel(o =>
            {
                session.Dispose();
                if (onDone != null) onDone(new RebindResult(false, true, false, originalPath, 0));
            });
            op.OnComplete(o =>
            {
                string newPath = action.bindings[bindingIndex].effectivePath;
                _scratch.Clear();
                int hard = WouldConflict(action, bindingIndex, newPath, _scratch);
                bool applied = hard == 0;
                if (applied) Save();
                else action.RemoveBindingOverride(bindingIndex); // revert; the UI decides Swap / Replace
                session.Dispose();
                if (applied) RaiseChanged();
                if (onDone != null) onDone(new RebindResult(true, false, applied, newPath, hard));
            });
            op.Start();
            return session;
        }

        private void RaiseChanged()
        {
            Action h = Changed;
            if (h != null) h();
        }
    }
}
