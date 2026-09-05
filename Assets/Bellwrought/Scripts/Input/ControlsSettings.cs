// Bellwrought.Input — the Controls settings block (spec §23.8 Controls; A3 §3.1–3.2 proposals; A6 §4.3–4.5).
// Plain serializable data; persisted through IBindingStore (key "controls") until B1's SettingsService takes ownership of
// the settings file. Every value is a starting value (BALANCE.md rule).
using System;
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
        /// <summary>Right-stick magnitude that starts steering aim (A3 §3.2, proposed 0.25).</summary>
        public float aimStickThreshold = 0.25f;
        /// <summary>Cursor closer than this to the player on the floor plane keeps the previous aim (A3 §3.2, proposed 0.35 m).</summary>
        public float mouseAimDeadbandMetres = 0.35f;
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
            deadZoneMin = Mathf.Clamp(deadZoneMin, 0.05f, 0.40f);
            deadZoneMax = Mathf.Clamp(deadZoneMax, 0.80f, 1.00f);
            stickResponseExponent = Mathf.Clamp(stickResponseExponent, 1f, 3f);
            aimStickThreshold = Mathf.Clamp(aimStickThreshold, 0.10f, 0.60f);
            mouseAimDeadbandMetres = Mathf.Clamp(mouseAimDeadbandMetres, 0.05f, 1.0f);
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

        public static ControlsSettings Load(IBindingStore store)
        {
            string json;
            if (store != null && store.TryRead(BindingStoreKeys.Controls, out json)) return FromJson(json);
            return new ControlsSettings();
        }

        public void Save(IBindingStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            Clamp();
            store.Write(BindingStoreKeys.Controls, ToJson());
        }
    }
}
