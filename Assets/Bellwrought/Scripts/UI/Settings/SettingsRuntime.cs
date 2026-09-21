// Bellwrought.Settings — the subscriber that was missing. Hosted in Scenes/Bootstrap.unity, which is never unloaded.
//
// Before this file, Bellwrought.Contracts' SettingsChanged event had ZERO subscribers (PLAYABLE_SPEC D-5): the whole
// versioned, atomic, migrating settings document changed nothing in a running game. This class is the only thing that
// had to exist for it to mean something, and it is deliberately thin — every decision is in SettingsMapping /
// DisplayPlan, which are pure and unit-tested; this file finds the live objects and calls them.
//
// It also resolves the "three stores" defect by owning the two bridges:
//   * AccessibilityService.DefaultStore — Presentation's ISettingsStore seam, whose AttachStore had never been called.
//     Every AccessibilityService in every scene now reads the settings document and writes back into it.
//   * Bellwrought.Input.ControlsSettings — projected onto every live InputRig and re-applied. (The projection itself
//     lives in ControlsSettings.Load/Save so that InputRig, owned by another lane, needed no change at all.)
//
// TIME: no scaled time in this assembly. Settings are edited from the pause menu, i.e. at Time.timeScale 0, where
// Time.deltaTime is 0 and WaitForSeconds never returns. SettingsSourceAuditTests greps these folders for it.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Menus;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Settings
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-780)] // after GameFlow (-900), MenuScreenStack (-800) and MenuInputRouter (-790)
    public sealed class SettingsRuntime : MonoBehaviour
    {
        public const string RootName = "SettingsRuntime";
        private const string Tag = "[Settings]";

        /// <summary>The live runtime (set in Awake, cleared in OnDestroy). Null outside a Bootstrap session.</summary>
        public static SettingsRuntime Current { get; private set; }

        private readonly List<AudioRouter> _routers = new List<AudioRouter>(4);
        private readonly List<InputRig> _rigs = new List<InputRig>(2);
        private AccessibilityStoreBridge _bridge;
        private IDisplayBackend _display;
        private GameFlow _flow;
        private SettingsService _service;
        private IDisposable _busSub;
        private Action<SettingsData, SettingsSection> _onChanged;
        private Action<string> _onSceneReady;
        private Func<bool> _opener;
        private int _appliedRevision = -1;
        private DisplayPlan _appliedWindow;
        private bool _hasAppliedWindow;

        /// <summary>How many times a document change has been pushed into the game (diagnostics and tests).</summary>
        public int Applies { get; private set; }
        /// <summary>
        /// How many SettingsChanged events arrived on the EventBus. This is the counter that proves the CONTRACT
        /// subscription is live — the one PLAYABLE_SPEC D-5 reported as having zero subscribers.
        /// </summary>
        public int BusEvents { get; private set; }
        /// <summary>Audio routers written to on the last apply.</summary>
        public int LastRoutersApplied { get; private set; }
        /// <summary>Accessibility services reloaded on the last apply.</summary>
        public int LastAccessibilityApplied { get; private set; }
        /// <summary>Input rigs re-projected on the last apply.</summary>
        public int LastRigsApplied { get; private set; }
        public DisplayPlan LastDisplayPlan { get; private set; }

        /// <summary>The settings owner, or null outside a Bootstrap session.</summary>
        public SettingsService Service => _service;

        /// <summary>Swappable so tests can assert what would have been applied instead of resizing the machine's window.</summary>
        public IDisplayBackend Display
        {
            get { return _display; }
            set { _display = value ?? new UnityDisplayBackend(); }
        }

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            if (Current != null && Current != this)
            {
                Debug.LogWarning(Tag + " duplicate SettingsRuntime in scene '" + gameObject.scene.name + "' destroyed; Bootstrap owns it");
                Destroy(gameObject);
                return;
            }
            Current = this;
            if (_display == null) _display = new UnityDisplayBackend();
            _bridge = new AccessibilityStoreBridge();
            AccessibilityService.DefaultStore = _bridge;
            _opener = OpenSettingsScreen;
            SettingsScreenLink.SetOpener(_opener);
        }

        private void OnDestroy()
        {
            Detach();
            SettingsScreenLink.ClearOpener(_opener);
            // Clearing the default store also releases every service that adopted this bridge, so nothing is left
            // holding a store whose owner has gone (see AccessibilityService.DefaultStore).
            if (ReferenceEquals(AccessibilityService.DefaultStore, _bridge)) AccessibilityService.DefaultStore = null;
            if (Current == this) Current = null;
        }

        private void Update()
        {
            // GameFlow.Current is static and PlayMode tests build their own Bootstrap object, so the subscription is
            // re-established rather than taken once in Awake (the same shape MenuScreenStack uses).
            GameFlow live = GameFlow.Current;
            if (!ReferenceEquals(live, _flow)) Attach(live);
        }

        private void Attach(GameFlow flow)
        {
            Detach();
            _flow = flow;
            if (_flow == null) return;

            // Both seams on purpose. SettingsChanged on the bus is the CONTRACT subscription this lane exists to add,
            // and it reaches us whoever the writer was; SettingsService.Changed is synchronous, so the settings screen
            // sees its own edit inside the same frame instead of one Flush later. Applies are idempotent and guarded
            // by the revision, so hearing a change twice costs one integer comparison.
            SimulationDriver driver = _flow.Driver;
            if (driver != null) _busSub = driver.Events.Subscribe<SettingsChanged>(OnSettingsChangedEvent);
            _onSceneReady = OnSceneReady;
            _flow.SceneReady += _onSceneReady;

            BindService(_flow.Settings);
        }

        /// <summary>
        /// Binds the document this runtime applies, without a GameFlow. The player always goes through
        /// <see cref="Attach"/>; this is the seam for a test or a tool that owns its own SettingsService, and it is
        /// safe because Update() only re-attaches when GameFlow.Current actually changes.
        /// </summary>
        public void BindService(SettingsService service)
        {
            if (_service != null && _onChanged != null) _service.Changed -= _onChanged;
            _onChanged = null;
            _service = service;
            if (_bridge != null) _bridge.Bind(service);
            if (service == null) return;
            _onChanged = OnServiceChanged;
            service.Changed += _onChanged;
            _appliedRevision = -1;
            ApplyAll(SettingsSection.All, true);
        }

        private void Detach()
        {
            if (_busSub != null) { _busSub.Dispose(); _busSub = null; }
            if (_service != null && _onChanged != null) _service.Changed -= _onChanged;
            if (_flow != null && _onSceneReady != null) _flow.SceneReady -= _onSceneReady;
            _onChanged = null;
            _onSceneReady = null;
            _service = null;
            _flow = null;
            if (_bridge != null) _bridge.Bind(null);
        }

        private void OnSettingsChangedEvent(SettingsChanged e)
        {
            BusEvents++;
            ApplyAll(e.Sections, false);
        }

        private void OnServiceChanged(SettingsData data, SettingsSection sections)
        {
            ApplyAll(sections, false);
        }

        /// <summary>A content scene just became active: it brought its own AudioRouter, HUD and input rig, none of which have heard of the document.</summary>
        private void OnSceneReady(string scenePath)
        {
            ApplyAll(SettingsSection.All, true);
        }

        // ---------------------------------------------------------------- the apply

        /// <summary>
        /// Pushes the document into the game. <paramref name="force"/> re-applies even when the revision has not moved
        /// (boot, and every scene load, where the objects are new rather than the values).
        /// </summary>
        public void ApplyAll(SettingsSection sections, bool force)
        {
            if (_service == null || _service.Current == null) return;
            if (!force && _appliedRevision == _service.Revision) return;
            _appliedRevision = _service.Revision;
            SettingsData data = _service.Current;
            Applies++;

            if ((sections & SettingsSection.Display) != 0 || force) ApplyDisplay(data);
            if ((sections & (SettingsSection.Audio | SettingsSection.Accessibility)) != 0 || force) ApplyAudio(data);
            if ((sections & (SettingsSection.Accessibility | SettingsSection.Camera | SettingsSection.Controls | SettingsSection.Display)) != 0 || force)
                LastAccessibilityApplied = AccessibilityService.ReloadAll();
            if ((sections & (SettingsSection.Controls | SettingsSection.Camera)) != 0 || force) ApplyControls(data);
            // Camera: CameraModeService already subscribes to SettingsChanged itself and pulls the document
            // (SHARED_CONTRACTS §7 makes the rig the owner of its own profiles). D3 owns the values; D4 owns the rig.
        }

        private void ApplyDisplay(SettingsData data)
        {
            DisplayPlan plan = DisplayPlan.From(data, _display.QualityLevelCount);
            LastDisplayPlan = plan;
            _display.ApplyGraphics(plan);
            if (!_hasAppliedWindow || plan.WindowDiffers(_appliedWindow))
            {
                _display.ApplyWindow(plan);
                _appliedWindow = plan;
                _hasAppliedWindow = true;
            }
        }

        private void ApplyAudio(SettingsData data)
        {
            _routers.Clear();
            GetLive(_routers);
            for (int i = 0; i < _routers.Count; i++) SettingsMapping.ApplyAudio(_routers[i], data);
            LastRoutersApplied = _routers.Count;
        }

        private void ApplyControls(SettingsData data)
        {
            _rigs.Clear();
            GetLive(_rigs);
            for (int i = 0; i < _rigs.Count; i++)
            {
                InputRig rig = _rigs[i];
                ControlsSettings controls = rig.Controls;
                if (controls == null) continue;
                controls.ReadFrom(data);      // in place: InputSystemSource and RumbleService hold this instance
                rig.ApplyControlsSettings();  // re-applies dead zones, rumble and glyph family, then writes the document back (a no-op diff)
            }
            LastRigsApplied = _rigs.Count;
        }

        private static void GetLive<T>(List<T> into) where T : Component
        {
            T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < found.Length; i++) into.Add(found[i]);
        }

        // ---------------------------------------------------------------- the screen

        /// <summary>Registered with <see cref="SettingsScreenLink"/> so the hub alcove can open the screen without referencing the menus.</summary>
        public bool OpenSettingsScreen()
        {
            MenuScreenStack stack = MenuScreenStack.Current;
            if (stack == null) return false;
            if (stack.Find(MenuTheme.Settings) == null && !stack.IsRegistered(MenuTheme.Settings)) return false;
            if (stack.Top != null && stack.Top.ScreenId == MenuTheme.Settings) return true;
            return stack.PushById(MenuTheme.Settings);
        }

        // ---------------------------------------------------------------- the accessibility bridge

        /// <summary>
        /// Presentation's ISettingsStore, backed by the settings document. Reading maps the document onto Presentation's
        /// block; writing maps it back and applies. There is no second file and no copy kept in step — the "store" is a
        /// view, which is why it cannot drift.
        /// </summary>
        private sealed class AccessibilityStoreBridge : ISettingsStore
        {
            private SettingsService _owner;
            private bool _writing;

            public void Bind(SettingsService owner) { _owner = owner; }

            public bool TryRead(string key, out string json)
            {
                json = null;
                if (key != AccessibilityService.SettingsKey) return false;
                SettingsService owner = _owner;
                if (owner == null || owner.Current == null) return false;
                json = SettingsMapping.ToPresentation(owner.Current).ToJson();
                return true;
            }

            public void Write(string key, string json)
            {
                if (key != AccessibilityService.SettingsKey) return;
                SettingsService owner = _owner;
                if (owner == null || owner.Current == null || _writing) return;
                AccessibilitySettings block = AccessibilitySettings.FromJson(json);
                SettingsData next = SettingsService.Clone(owner.Current);
                SettingsMapping.WriteBack(block, next);
                if (SettingsService.Diff(owner.Current, next) == SettingsSection.None) return;
                _writing = true;
                try { owner.Apply(next); }
                finally { _writing = false; }
            }
        }
    }
}
