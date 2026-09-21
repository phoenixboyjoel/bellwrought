// Bellwrought.Presentation — owner of the live accessibility settings and their change event (spec §23.8/§23.9).
// Persistence goes through ISettingsStore; B1's SettingsService (SHARED_CONTRACTS §1 "Settings" owner) is expected to
// implement it and hand itself over via AttachStore. Without a store the service is in-memory (Lab / tests).
//
// D3 (Wave D) made that expectation real, and had to solve one thing the original seam did not anticipate: there is not
// ONE AccessibilityService. The HUD prefab carries one, so does the Hub, the arena, the Combat Lab and Bootstrap's menu
// root — a content scene loads and brings a fresh instance that has never heard of the settings owner. Hence
// <see cref="DefaultStore"/>: the settings runtime sets it once in Bootstrap, every instance attaches itself on Awake,
// and <see cref="ReloadAll"/> re-pulls every live instance when the document changes. Nothing here knows what the store
// is backed by — it is still just keyed JSON.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>Minimal persistence seam: keyed JSON blobs. Implemented by the settings owner (B1), not by presentation.</summary>
    public interface ISettingsStore
    {
        bool TryRead(string key, out string json);
        void Write(string key, string json);
    }

    [DisallowMultipleComponent]
    public sealed class AccessibilityService : MonoBehaviour
    {
        public const string SettingsKey = "accessibility";

        [SerializeField] private AccessibilitySettings initial = new AccessibilitySettings();

        private static readonly List<AccessibilityService> s_live = new List<AccessibilityService>(4);
        private static ISettingsStore s_defaultStore;

        private readonly AccessibilitySettings _current = new AccessibilitySettings();
        private ISettingsStore _store;
        private bool _loaded;

        /// <summary>
        /// The store every instance attaches to when it wakes with no store of its own. Set it once (the settings owner
        /// does, in Bootstrap); setting it also attaches every instance that is already alive. Clearing it to null
        /// releases every instance that had adopted the OUTGOING store back to in-memory — a service left holding a
        /// store whose owner has been destroyed silently stops persisting, which is worse than never having had one.
        /// </summary>
        public static ISettingsStore DefaultStore
        {
            get { return s_defaultStore; }
            set
            {
                ISettingsStore previous = s_defaultStore;
                s_defaultStore = value;
                for (int i = 0; i < s_live.Count; i++)
                {
                    AccessibilityService s = s_live[i];
                    if (s == null) continue;
                    if (value != null)
                    {
                        if (s._store == null) s.AttachStore(value);
                    }
                    else if (previous != null && ReferenceEquals(s._store, previous))
                    {
                        s.AttachStore(null);
                    }
                }
            }
        }

        /// <summary>Every enabled service, in wake order. Read-only; the list is maintained by OnEnable/OnDisable.</summary>
        public static IReadOnlyList<AccessibilityService> Live => s_live;

        /// <summary>Re-reads the store into every live service and raises Changed on each. The settings owner calls this on a document change.</summary>
        public static int ReloadAll()
        {
            int n = 0;
            for (int i = 0; i < s_live.Count; i++)
            {
                AccessibilityService s = s_live[i];
                if (s == null) continue;
                s.Load();
                n++;
            }
            return n;
        }

        /// <summary>The store this instance is persisting through, or null (in-memory).</summary>
        public ISettingsStore Store => _store;

        /// <summary>Read-only view for consumers (mutate through Apply/setters so Changed fires).</summary>
        public AccessibilitySettings Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public event Action<AccessibilitySettings> Changed;

        private void Awake()
        {
            EnsureLoaded();
        }

        private void OnEnable()
        {
            if (!s_live.Contains(this)) s_live.Add(this);
            // A scene loaded after Bootstrap brings a brand-new service; it adopts the owner's store here rather than
            // running for the rest of the session on the values serialized into its prefab.
            if (_store == null && s_defaultStore != null) AttachStore(s_defaultStore);
        }

        private void OnDisable()
        {
            s_live.Remove(this);
        }

        private void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _current.CopyFrom(initial);
            _current.Clamp();
        }

        public void AttachStore(ISettingsStore store)
        {
            _store = store;
            Load();
        }

        public void Load()
        {
            EnsureLoaded();
            string json;
            if (_store != null && _store.TryRead(SettingsKey, out json))
            {
                _current.CopyFrom(AccessibilitySettings.FromJson(json));
            }
            RaiseChanged();
        }

        public void Save()
        {
            EnsureLoaded();
            if (_store != null) _store.Write(SettingsKey, _current.ToJson());
        }

        /// <summary>Replace every value, clamp, persist, notify.</summary>
        public void Apply(AccessibilitySettings settings)
        {
            EnsureLoaded();
            if (settings == null) return;
            _current.CopyFrom(settings);
            _current.Clamp();
            Save();
            RaiseChanged();
        }

        public void SetUiScale(float scale) { EnsureLoaded(); _current.uiScale = scale; Commit(); }
        public void SetReducedFlash(bool on) { EnsureLoaded(); _current.reducedFlash = on; Commit(); }
        public void SetReducedMotion(bool on) { EnsureLoaded(); _current.reducedMotion = on; Commit(); }
        public void SetReducedEffects(bool on) { EnsureLoaded(); _current.reducedEffects = on; Commit(); }
        public void SetHighContrastPlayerOutline(bool on) { EnsureLoaded(); _current.highContrastPlayerOutline = on; Commit(); }
        public void SetHighContrastFloorCues(bool on) { EnsureLoaded(); _current.highContrastFloorCues = on; Commit(); }
        public void SetCaptions(bool enabled, bool allBossCues, int size) { EnsureLoaded(); _current.captionsEnabled = enabled; _current.captionAllBossCues = allBossCues; _current.captionSize = size; Commit(); }
        public void SetRumble(bool enabled, int vibrationPercent) { EnsureLoaded(); _current.rumbleEnabled = enabled; _current.vibrationPercent = vibrationPercent; Commit(); }
        public void SetCameraShakePercent(int percent) { EnsureLoaded(); _current.cameraShakePercent = percent; Commit(); }
        public void SetHoldToggle(bool toggleGuard, bool toggleHardLock) { EnsureLoaded(); _current.toggleGuard = toggleGuard; _current.toggleHardLock = toggleHardLock; Commit(); }
        public void SetColorVisionPreset(int preset) { EnsureLoaded(); _current.colorVisionPreset = preset; Commit(); }

        private void Commit()
        {
            _current.Clamp();
            Save();
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            Action<AccessibilitySettings> handler = Changed;
            if (handler != null) handler(_current);
        }
    }
}
