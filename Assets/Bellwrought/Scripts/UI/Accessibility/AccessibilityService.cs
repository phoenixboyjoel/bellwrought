// Bellwrought.Presentation — owner of the live accessibility settings and their change event (spec §23.8/§23.9).
// Persistence goes through ISettingsStore; B1's SettingsService (SHARED_CONTRACTS §1 "Settings" owner) is expected to
// implement it and hand itself over via AttachStore. Without a store the service is in-memory (Lab / tests).
using System;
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

        private readonly AccessibilitySettings _current = new AccessibilitySettings();
        private ISettingsStore _store;
        private bool _loaded;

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
