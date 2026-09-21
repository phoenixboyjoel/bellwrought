// Bellwrought.Input — the live Controls block the input systems read (spec §23.8 Controls; A3 §3.1–3.2; A6 §4.3–4.5).
//
// D3 (Wave D) took the ownership this file's header used to promise "until B1's SettingsService takes ownership".
// It now has it. This type is a PROJECTION of Core's settings document, not a second store:
//
//   * with a live settings owner (GameFlow.Current.Settings — i.e. the actual game), Load() reads the document and
//     Save() writes the document. The separate Input/controls.json is neither read nor written. There is one file.
//   * with no owner (EditMode tests, an InputRig built standalone, a scene opened on its own), the IBindingStore
//     fallback is used exactly as before, so nothing that relied on a MemoryBindingStore changed behaviour.
//
// The fields stay because InputSystemSource, RumbleService and GlyphProvider hold this instance and read it every
// frame; what was deleted is its right to persist itself anywhere else. Three fields that had no home in the document
// (stickResponseExponent, aimStickThreshold, mouseAimDeadbandMetres) moved INTO SettingsData.ControlSettings rather
// than being kept here and synced — syncing two stores is the bug this lane exists to remove.
//
// Field mapping (document → this): controls.* for the control block, camera.invertX/Y for aim inversion — the player
// only ever sees one "invert" control, and the document calls it camera.
using System;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Input
{
    [Serializable]
    public sealed class ControlsSettings
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        // Dead zones (A6 §4.4): applied to InputSettings.defaultDeadzoneMin/Max, which the Gamepad stick layouts read.
        public float deadZoneMin = 0.125f;   // 0.05–0.40
        public float deadZoneMax = 0.925f;   // 0.80–1.00
        /// <summary>Magnitude response exponent after the dead zone: 1 linear, 2 quadratic, 3 cubic (spec §12.3 "acceleration settings").</summary>
        public float stickResponseExponent = 1.0f; // 1–3
        // The three fields below all served free aim, which D-024c retired. NOTHING IN THE INPUT LANE READS THEM NOW.
        // They stay because they are the projection of SettingsData.ControlSettings / SettingsData.camera and this type
        // round-trips that document (ReadFrom / WriteInto); deleting them here would silently drop the player's saved
        // camera inversion on the next Save. Retiring the two dead settings ROWS is a Settings-UI change, requested of
        // that lane rather than done from here.
        /// <summary>Dead: was the right-stick magnitude that started steering aim (A3 §3.2). The right stick is the camera now.</summary>
        public float aimStickThreshold = 0.25f;
        /// <summary>Dead: was the cursor-to-player floor distance below which aim was kept (A3 §3.2). There is no cursor aim.</summary>
        public float mouseAimDeadbandMetres = 0.35f;
        /// <summary>
        /// The player's camera inversion, mirrored from <c>SettingsData.camera.invertX/Y</c> (one control, one meaning).
        /// Input passes look values through UNCHANGED and the camera applies these — applying them in both places would
        /// cancel out, which is why the old aim path reading them was safe and the new look path must not.
        /// </summary>
        public bool invertAimX = false;
        public bool invertAimY = false;

        // Hold / toggle (spec §23.8, §23.9; A6 §4.3). Defaults: guard is a hold, hard lock is a toggle (spec §11.2 "toggled manually").
        public bool guardToggle = false;
        public bool hardLockHold = false;

        // Rumble (A6 §4.5) with the accessibility off switch.
        public bool rumbleEnabled = true;
        public float vibration = 1.0f; // 0–1

        /// <summary>GlyphFamily as int for JsonUtility.</summary>
        public int glyphFamily = (int)GlyphFamily.Auto;

        public GlyphFamily GlyphFamily
        {
            get { return glyphFamily >= 0 && glyphFamily <= (int)GlyphFamily.Generic ? (GlyphFamily)glyphFamily : GlyphFamily.Auto; }
            set { glyphFamily = (int)value; }
        }

        /// <summary>Clamp every field into its documented range (call after loading or editing).</summary>
        public void Clamp()
        {
            deadZoneMin = Mathf.Clamp(deadZoneMin, SettingsRanges.StickDeadZoneMinLow, SettingsRanges.StickDeadZoneMinHigh);
            deadZoneMax = Mathf.Clamp(deadZoneMax, SettingsRanges.StickDeadZoneMaxLow, SettingsRanges.StickDeadZoneMaxHigh);
            stickResponseExponent = Mathf.Clamp(stickResponseExponent, SettingsRanges.StickResponseExponentMin, SettingsRanges.StickResponseExponentMax);
            aimStickThreshold = Mathf.Clamp(aimStickThreshold, SettingsRanges.AimStickThresholdMin, SettingsRanges.AimStickThresholdMax);
            mouseAimDeadbandMetres = Mathf.Clamp(mouseAimDeadbandMetres, SettingsRanges.MouseAimDeadbandMin, SettingsRanges.MouseAimDeadbandMax);
            vibration = Mathf.Clamp01(vibration);
            if (glyphFamily < 0 || glyphFamily > (int)GlyphFamily.Generic) glyphFamily = (int)GlyphFamily.Auto;
            if (version <= 0) version = CurrentVersion;
        }

        public ControlsSettings Copy()
        {
            return JsonUtility.FromJson<ControlsSettings>(JsonUtility.ToJson(this));
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Never throws: malformed JSON yields defaults. Fields missing from older files keep their defaults.</summary>
        public static ControlsSettings FromJson(string json)
        {
            ControlsSettings s = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { s = JsonUtility.FromJson<ControlsSettings>(json); }
                catch (Exception) { s = null; }
            }
            if (s == null) s = new ControlsSettings();
            s.Clamp();
            return s;
        }

        // ---------------------------------------------------------------- the settings document (the one store)

        /// <summary>The live settings owner, or null outside a Bootstrap session.</summary>
        public static SettingsService Owner
        {
            get
            {
                GameFlow flow = GameFlow.Current;
                return flow != null ? flow.Settings : null;
            }
        }

        /// <summary>Overwrites every field from the settings document (in place, so the systems holding this instance see it).</summary>
        public void ReadFrom(SettingsData data)
        {
            if (data == null) return;
            data.NormalizeSections();
            SettingsData.ControlSettings c = data.controls;
            SettingsData.CameraSettings cam = data.camera;
            version = CurrentVersion;
            deadZoneMin = c.stickDeadZoneMin;
            deadZoneMax = c.stickDeadZoneMax;
            stickResponseExponent = c.stickResponseExponent;
            aimStickThreshold = c.aimStickThreshold;
            mouseAimDeadbandMetres = c.mouseAimDeadbandMetres;
            invertAimX = cam.invertX;
            invertAimY = cam.invertY;
            guardToggle = c.guardToggle;
            hardLockHold = !c.hardLockToggle;          // the document stores the toggle, the rig stores the hold
            vibration = c.vibrationPercent / 100f;
            rumbleEnabled = c.vibrationPercent > 0;    // "vibration 0%" and "rumble off" are the same user statement
            GlyphFamily = FamilyFromName(c.glyphFamilyOverride);
            Clamp();
        }

        /// <summary>Writes every field back into a settings document (the caller applies it through SettingsService).</summary>
        public void WriteInto(SettingsData data)
        {
            if (data == null) return;
            data.NormalizeSections();
            Clamp();
            SettingsData.ControlSettings c = data.controls;
            c.stickDeadZoneMin = deadZoneMin;
            c.stickDeadZoneMax = deadZoneMax;
            c.stickResponseExponent = stickResponseExponent;
            c.aimStickThreshold = aimStickThreshold;
            c.mouseAimDeadbandMetres = mouseAimDeadbandMetres;
            c.guardToggle = guardToggle;
            c.hardLockToggle = !hardLockHold;
            c.vibrationPercent = rumbleEnabled ? Mathf.Clamp(Mathf.RoundToInt(vibration * 100f), 0, 100) : 0;
            c.glyphFamilyOverride = NameFromFamily(GlyphFamily);
            data.camera.invertX = invertAimX;
            data.camera.invertY = invertAimY;
        }

        /// <summary>Maps a document glyph-family string to the enum by NAME; anything unknown is Auto.</summary>
        public static GlyphFamily FamilyFromName(string name)
        {
            switch (SettingsRanges.Normalize(SettingsRanges.GlyphFamilies, name))
            {
                case "xbox": return GlyphFamily.Xbox;
                case "playstation": return GlyphFamily.PlayStation;
                case "nintendo": return GlyphFamily.Nintendo;
                case "generic": return GlyphFamily.Generic;
                default: return GlyphFamily.Auto;
            }
        }

        public static string NameFromFamily(GlyphFamily family)
        {
            switch (family)
            {
                case GlyphFamily.Xbox: return "xbox";
                case GlyphFamily.PlayStation: return "playstation";
                case GlyphFamily.Nintendo: return "nintendo";
                case GlyphFamily.Generic: return "generic";
                default: return "auto";
            }
        }

        // ---------------------------------------------------------------- persistence (document first, store as fallback)

        /// <summary>
        /// The settings document when one exists, otherwise <paramref name="store"/>. The store argument is kept so
        /// InputRig (owned by another lane) needs no change, but in a real session it is never touched for this key.
        /// </summary>
        public static ControlsSettings Load(IBindingStore store)
        {
            SettingsService owner = Owner;
            if (owner != null && owner.Current != null)
            {
                ControlsSettings projected = new ControlsSettings();
                projected.ReadFrom(owner.Current);
                return projected;
            }
            string json;
            if (store != null && store.TryRead(BindingStoreKeys.Controls, out json)) return FromJson(json);
            return new ControlsSettings();
        }

        /// <summary>Writes back to the settings document when one exists, otherwise to <paramref name="store"/>.</summary>
        public void Save(IBindingStore store)
        {
            Clamp();
            SettingsService owner = Owner;
            if (owner != null && owner.Current != null)
            {
                SettingsData next = SettingsService.Clone(owner.Current);
                WriteInto(next);
                // Applying an identical document would raise nothing anyway; the explicit check keeps the write path
                // free of a pointless clamp/clone round trip on every ApplyControlsSettings().
                if (SettingsService.Diff(owner.Current, next) != SettingsSection.None) owner.Apply(next);
                return;
            }
            if (store == null) throw new ArgumentNullException(nameof(store));
            store.Write(BindingStoreKeys.Controls, ToJson());
        }
    }
}
