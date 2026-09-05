// Bellwrought.Input — glyph keys for the active control scheme (spec §12.1: glyphs switch within 250 ms of active-device change; P26).
// The provider is passive data: the host bumps it on scheme/binding changes in the same frame the Input System reports the
// device; UI widgets re-read KeyFor() when Version changes or when GlyphSetChanged arrives on the presentation bus.
using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Bellwrought.Input
{
    public sealed class GlyphProvider
    {
        private readonly InputActionAsset _asset;
        private readonly DeviceSchemeTracker _tracker;
        private GlyphFamily _override = GlyphFamily.Auto;

        /// <summary>Raised after the scheme changed (same frame as the device activity that caused it).</summary>
        public event Action<ControlSchemeKind> SchemeChanged;

        public GlyphProvider(InputActionAsset asset, DeviceSchemeTracker tracker)
        {
            _asset = asset ?? throw new ArgumentNullException(nameof(asset));
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        }

        /// <summary>Increments whenever any glyph may have changed (scheme, family override, rebinding).</summary>
        public int Version { get; private set; } = 1;
        public ControlSchemeKind Scheme => _tracker.Current;
        public GamepadFamily DetectedPad => _tracker.PadFamily;
        public GlyphFamily Family => DeviceSchemeTracker.ResolveFamily(_override, _tracker.PadFamily);

        /// <summary>Settings: Controls &gt; glyph family override (§23.8).</summary>
        public GlyphFamily FamilyOverride
        {
            get { return _override; }
            set { if (_override != value) { _override = value; Version++; } }
        }

        public void OnSchemeChanged()
        {
            Version++;
            Action<ControlSchemeKind> h = SchemeChanged;
            if (h != null) h(_tracker.Current);
        }

        public void OnBindingsChanged()
        {
            Version++;
        }

        public string KeyFor(PlayerAction action) => KeyFor(InputActionNames.GameplayMap, InputActionNames.ActionNameOf(action));

        /// <summary>Glyph key for the action under the active scheme ("xbox/rb", "kbm/space", "kbm/wasd"); "unknown" when unbound.</summary>
        public string KeyFor(string mapName, string actionName)
        {
            string composite;
            string path = EffectivePathFor(mapName, actionName, _tracker.Current, out composite);
            if (composite != null)
            {
                string prefix = _tracker.Current == ControlSchemeKind.Gamepad ? PadPrefix(Family) : "kbm/";
                return prefix + GlyphKeys.ToSnake(composite);
            }
            return GlyphKeys.ForPath(path, Family);
        }

        /// <summary>Human-readable fallback ("Space", "RB") from the Input System's own naming; used when a glyph sprite is missing.</summary>
        public string LabelFor(string mapName, string actionName)
        {
            string composite;
            string path = EffectivePathFor(mapName, actionName, _tracker.Current, out composite);
            if (composite != null) return composite;
            if (string.IsNullOrEmpty(path)) return "";
            return InputControlPath.ToHumanReadableString(path,
                InputControlPath.HumanReadableStringOptions.OmitDevice | InputControlPath.HumanReadableStringOptions.UseShortNames);
        }

        /// <summary>
        /// The effective binding path of the first binding that belongs to the scheme's group (or to no group). For a composite
        /// whose parts belong to the scheme, returns null and reports the composite name (WASD, Arrows, Keyboard).
        /// Falls back to the first bound path of any scheme so an unbound scheme still shows something.
        /// </summary>
        public string EffectivePathFor(string mapName, string actionName, ControlSchemeKind scheme, out string compositeName)
        {
            compositeName = null;
            InputActionMap map = _asset.FindActionMap(mapName, false);
            if (map == null) return null;
            InputAction action = map.FindAction(actionName, false);
            if (action == null) return null;
            string group = DeviceSchemeTracker.SchemeName(scheme);
            ReadOnlyArray<InputBinding> bindings = action.bindings;
            string fallback = null;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding b = bindings[i];
                if (b.isComposite)
                {
                    // Look at the first part to learn which scheme the composite serves.
                    int p = i + 1;
                    if (p < bindings.Count && bindings[p].isPartOfComposite && InGroup(bindings[p].groups, group))
                    {
                        compositeName = string.IsNullOrEmpty(b.name) ? b.path : b.name;
                        return null;
                    }
                    if (fallback == null && p < bindings.Count && bindings[p].isPartOfComposite) fallback = bindings[p].effectivePath;
                    continue;
                }
                if (b.isPartOfComposite) continue;
                if (fallback == null) fallback = b.effectivePath;
                if (InGroup(b.groups, group)) return b.effectivePath;
            }
            return fallback;
        }

        /// <summary>Empty groups apply everywhere; otherwise the ';'-separated list must contain the group name.</summary>
        public static bool InGroup(string groups, string group)
        {
            if (string.IsNullOrEmpty(groups)) return true;
            int start = 0;
            bool any = false;
            while (start <= groups.Length)
            {
                int end = groups.IndexOf(';', start);
                if (end < 0) end = groups.Length;
                int len = end - start;
                if (len > 0)
                {
                    any = true;
                    if (len == group.Length && string.CompareOrdinal(groups, start, group, 0, len) == 0) return true;
                }
                start = end + 1;
            }
            return !any;
        }

        private static string PadPrefix(GlyphFamily family)
        {
            switch (family)
            {
                case GlyphFamily.PlayStation: return "ps/";
                case GlyphFamily.Nintendo: return "switch/";
                case GlyphFamily.Generic: return "pad/";
                default: return "xbox/";
            }
        }
    }
}
