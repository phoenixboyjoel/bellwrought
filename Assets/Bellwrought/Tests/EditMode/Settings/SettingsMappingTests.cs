// Bellwrought.Tests.EditMode.Settings — the translation layer: what a document MEANS to each subsystem.
//
// These are the assertions that make "settings apply" checkable without a screen or a player. Every one of them was
// impossible before D3 for the same reason: the document reached nothing, so there was no mapping to be wrong.
using Bellwrought.Core;
using Bellwrought.Input;
using Bellwrought.Presentation;
using Bellwrought.Settings;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Settings
{
    [TestFixture]
    [Category("F2")]
    [Category("Settings")]
    public sealed class SettingsMappingTests
    {
        // ---------------------------------------------------------------- accessibility

        [Test]
        public void TheAccessibilityBlockIsADerivedViewOfTheDocument()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.accessibility.subtitles = false;
            d.accessibility.subtitleAllBossCues = true;
            d.accessibility.subtitleSize = 2;
            d.accessibility.uiScale = 1.25f;
            d.accessibility.reducedMotion = true;
            d.accessibility.highContrastPlayerOutline = true;
            d.accessibility.colorPreset = "deuteranopia";
            d.camera.cameraShakePercent = 40;
            d.controls.vibrationPercent = 0;
            d.controls.guardToggle = true;
            d.controls.hardLockToggle = false;
            d.display.effectsDensity = 0;
            d.ClampRanges();

            AccessibilitySettings a = SettingsMapping.ToPresentation(d);
            Assert.IsFalse(a.captionsEnabled);
            Assert.IsTrue(a.captionAllBossCues);
            Assert.AreEqual(2, a.captionSize);
            Assert.AreEqual(1.25f, a.uiScale, 1e-6f);
            Assert.IsTrue(a.reducedMotion);
            Assert.IsTrue(a.highContrastPlayerOutline);
            Assert.AreEqual(2, a.colorVisionPreset, "Core says 'deuteranopia', Presentation numbers it 2");
            Assert.AreEqual(40, a.cameraShakePercent, "camera shake lives in the camera section but is an accessibility control");
            Assert.AreEqual(0, a.vibrationPercent);
            Assert.IsFalse(a.rumbleEnabled, "vibration 0% and rumble off are the same statement");
            Assert.IsTrue(a.toggleGuard);
            Assert.IsFalse(a.toggleHardLock);
            Assert.IsTrue(a.reducedEffects, "effects density Low IS reduced effects");
        }

        [Test]
        public void AnAccessibilityEditWrittenBackLandsInTheRightSections()
        {
            SettingsData d = SettingsService.CreateDefaults();
            AccessibilitySettings a = SettingsMapping.ToPresentation(d);
            a.captionsEnabled = false;
            a.captionSize = 0;
            a.uiScale = 1.5f;
            a.cameraShakePercent = 0;
            a.rumbleEnabled = false;
            a.vibrationPercent = 70;
            a.toggleGuard = true;
            a.colorVisionPreset = 3;
            a.reducedEffects = true;
            SettingsMapping.WriteBack(a, d);

            Assert.IsFalse(d.accessibility.subtitles);
            Assert.AreEqual(0, d.accessibility.subtitleSize);
            Assert.AreEqual(1.5f, d.accessibility.uiScale, 1e-6f);
            Assert.AreEqual(0, d.camera.cameraShakePercent);
            Assert.AreEqual(0, d.controls.vibrationPercent, "rumble off wins over a 70% slider");
            Assert.IsTrue(d.controls.guardToggle);
            Assert.AreEqual("tritanopia", d.accessibility.colorPreset);
            Assert.AreEqual(0, d.display.effectsDensity);
            SettingsData reclamped = SettingsService.Clone(d);
            reclamped.ClampRanges();
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(d, reclamped), "the write-back leaves an already-clamped document");
        }

        [Test]
        public void TheProjectionAndTheWriteBackAreInverses()
        {
            SettingsData original = SettingsService.CreateDefaults();
            original.accessibility.reducedFlash = true;
            original.accessibility.subtitleSize = 2;
            original.accessibility.uiScale = 0.75f;
            original.accessibility.colorPreset = "protanopia";
            original.camera.cameraShakePercent = 55;
            original.controls.vibrationPercent = 35;
            original.display.effectsDensity = 2;
            original.ClampRanges();

            SettingsData round = SettingsService.Clone(original);
            SettingsMapping.WriteBack(SettingsMapping.ToPresentation(original), round);
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(original, round),
                "a document that goes out to Presentation and back must come home unchanged, or the two stores drift:\n"
                + SettingsService.ToJson(round));
        }

        [Test]
        public void TheUiScaleFloorsAgree()
        {
            Assert.AreEqual(SettingsRanges.UiScaleMin, AccessibilitySettings.MinUiScale, 1e-6f,
                "Core clamps to one floor and Presentation clamps to another: the document would be silently rewritten");
            Assert.AreEqual(SettingsRanges.UiScaleMax, AccessibilitySettings.MaxUiScale, 1e-6f);
        }

        // ---------------------------------------------------------------- audio

        [Test]
        public void AudioSlidersReachEveryBus()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.audio.master = 1f;
            d.audio.music = 0.5f;
            d.audio.sfx = 0.25f;
            d.audio.telegraphCues = 1f;
            d.audio.ui = 0f;

            Assert.AreEqual(0f, SettingsMapping.BusUserDb(d.audio, AudioBus.Master), 1e-4f, "a full slider is 0 dB, not a boost");
            Assert.Less(SettingsMapping.BusUserDb(d.audio, AudioBus.Music), -10f, "half volume is a real cut on the musical curve");
            foreach (AudioBus bus in SettingsMapping.SfxBuses)
                Assert.AreEqual(SettingsMapping.BusUserDb(d.audio, AudioBus.Player), SettingsMapping.BusUserDb(d.audio, bus), 1e-5f,
                    bus + " must follow the Effects slider");
            Assert.AreEqual(AudioBuses.SilentDb, SettingsMapping.BusUserDb(d.audio, AudioBus.UI), 1e-4f, "0% is silence");
            Assert.AreEqual(0f, SettingsMapping.BusRouterSlider(d.audio, AudioBus.UI), 1e-6f);
        }

        [Test]
        public void TheRouterSliderInvertsTheRouterCurve()
        {
            SettingsData d = SettingsService.CreateDefaults();
            float[] probes = { 0f, 0.15f, 0.35f, 0.5f, 0.75f, 1f };
            for (int i = 0; i < probes.Length; i++)
            {
                d.audio.music = probes[i];
                float wanted = SettingsMapping.BusUserDb(d.audio, AudioBus.Music);
                float handed = SettingsMapping.BusRouterSlider(d.audio, AudioBus.Music);
                float landed = AudioMixMath.SliderToDb(handed);
                Assert.AreEqual(wanted, landed, 0.05f, "slider " + probes[i] + " must land on its intended dB inside AudioRouter");
            }
        }

        [Test]
        public void DynamicRangeNarrowsTheGapWithoutLiftingSilence()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.audio.dynamicRange = "night";
            float impacts = SettingsMapping.BusUserDb(d.audio, AudioBus.Impacts);
            float telegraphs = SettingsMapping.BusUserDb(d.audio, AudioBus.Telegraphs);
            Assert.Less(impacts, 0f, "night mode pulls the loud bus down");
            Assert.Greater(telegraphs, 0f, "night mode lifts the bus the player needs to hear");

            d.audio.dynamicRange = "normal";
            Assert.AreEqual(0f, SettingsMapping.BusUserDb(d.audio, AudioBus.Impacts), 1e-5f, "normal trims nothing");

            d.audio.dynamicRange = "night";
            d.audio.telegraphCues = 0f;
            Assert.AreEqual(AudioBuses.SilentDb, SettingsMapping.BusUserDb(d.audio, AudioBus.Telegraphs), 1e-4f,
                "a trim must never lift a muted bus off the floor");
        }

        [Test]
        public void TheAudioMappingReachesARealRouter()
        {
            GameObject go = new GameObject("router");
            try
            {
                AudioRouter router = go.AddComponent<AudioRouter>();
                router.Initialize();
                SettingsData d = SettingsService.CreateDefaults();
                d.audio.master = 0.5f;
                d.audio.mono = true;
                Assert.AreEqual(AudioBuses.Count, SettingsMapping.ApplyAudio(router, d));
                Assert.IsTrue(router.Mono, "the mono switch reaches the router");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ---------------------------------------------------------------- display

        [Test]
        public void TheDisplayPlanSaysWhatEachValueMeans()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.display.windowMode = "windowed";
            d.display.resolutionWidth = 1280;
            d.display.resolutionHeight = 720;
            d.display.vsync = false;
            d.display.frameCap = 120;
            d.display.qualityPreset = 0;
            d.display.renderScale = 0.8f;
            d.display.antiAliasing = 3;
            d.display.shadowQuality = 0;
            d.ClampRanges();

            DisplayPlan plan = DisplayPlan.From(d, 2);
            Assert.AreEqual(FullScreenMode.Windowed, plan.Mode);
            Assert.AreEqual(1280, plan.Width);
            Assert.AreEqual(0, plan.VSyncCount);
            Assert.AreEqual(120, plan.TargetFrameRate);
            Assert.AreEqual(0, plan.QualityLevel);
            Assert.AreEqual(0.8f, plan.RenderScale, 1e-6f);
            Assert.AreEqual(8, plan.MsaaSampleCount, "antiAliasing 3 is 8x MSAA");
            Assert.AreEqual(DisplayPlan.ShadowDistances[0], plan.ShadowDistance, 1e-6f);

            d.display.frameCap = 0;
            d.display.vsync = true;
            Assert.AreEqual(-1, DisplayPlan.From(d, 2).TargetFrameRate, "0 means uncapped, which Unity spells -1");
            Assert.AreEqual(1, DisplayPlan.From(d, 2).VSyncCount);
        }

        [Test]
        public void TheQualityPresetIsClampedToTheLevelsTheProjectHas()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.display.qualityPreset = 2;
            Assert.AreEqual(1, DisplayPlan.From(d, 2).QualityLevel, "this project ships two quality levels; High selects the top one");
            Assert.AreEqual(2, DisplayPlan.From(d, 3).QualityLevel);
            Assert.AreEqual(0, DisplayPlan.From(d, 1).QualityLevel);
        }

        [Test]
        public void OnlyWindowChangesCountAsWindowChanges()
        {
            SettingsData a = SettingsService.CreateDefaults();
            SettingsData b = SettingsService.Clone(a);
            b.display.vsync = !a.display.vsync;
            b.display.frameCap = 144;
            b.display.renderScale = 0.7f;
            Assert.IsFalse(DisplayPlan.From(a, 2).WindowDiffers(DisplayPlan.From(b, 2)),
                "vsync, frame cap and render scale must not trigger the apply/revert dance");

            b = SettingsService.Clone(a);
            b.display.resolutionWidth = 1280;
            b.display.resolutionHeight = 720;
            Assert.IsTrue(DisplayPlan.From(a, 2).WindowDiffers(DisplayPlan.From(b, 2)));
        }

        // ---------------------------------------------------------------- controls

        [Test]
        public void ControlsSettingsIsAProjectionOfTheDocument()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.controls.stickDeadZoneMin = 0.2f;
            d.controls.stickDeadZoneMax = 0.9f;
            d.controls.stickResponseExponent = 2f;
            d.controls.aimStickThreshold = 0.4f;
            d.controls.mouseAimDeadbandMetres = 0.5f;
            d.controls.guardToggle = true;
            d.controls.hardLockToggle = false;
            d.controls.vibrationPercent = 40;
            d.controls.glyphFamilyOverride = "playstation";
            d.camera.invertX = true;
            d.camera.invertY = true;
            d.ClampRanges();

            ControlsSettings c = new ControlsSettings();
            c.ReadFrom(d);
            Assert.AreEqual(0.2f, c.deadZoneMin, 1e-6f);
            Assert.AreEqual(0.9f, c.deadZoneMax, 1e-6f);
            Assert.AreEqual(2f, c.stickResponseExponent, 1e-6f);
            Assert.AreEqual(0.4f, c.aimStickThreshold, 1e-6f);
            Assert.AreEqual(0.5f, c.mouseAimDeadbandMetres, 1e-6f);
            Assert.IsTrue(c.guardToggle);
            Assert.IsTrue(c.hardLockHold, "the document stores the toggle; the rig stores the hold");
            Assert.AreEqual(0.4f, c.vibration, 1e-6f);
            Assert.IsTrue(c.rumbleEnabled);
            Assert.AreEqual(GlyphFamily.PlayStation, c.GlyphFamily);
            Assert.IsTrue(c.invertAimX);
            Assert.IsTrue(c.invertAimY);

            SettingsData back = SettingsService.Clone(d);
            c.WriteInto(back);
            back.ClampRanges();
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(d, back),
                "the controls projection must round-trip, or the rig and the file drift apart:\n" + SettingsService.ToJson(back));
        }

        [Test]
        public void ZeroVibrationReadsAsRumbleOff()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.controls.vibrationPercent = 0;
            ControlsSettings c = new ControlsSettings();
            c.ReadFrom(d);
            Assert.IsFalse(c.rumbleEnabled);
            Assert.AreEqual(0f, c.vibration, 1e-6f);

            c.rumbleEnabled = false;
            c.vibration = 0.8f;
            SettingsData back = SettingsService.CreateDefaults();
            c.WriteInto(back);
            Assert.AreEqual(0, back.controls.vibrationPercent, "rumble off writes 0%, not a hidden 80%");
        }

        [Test]
        public void WithNoSettingsOwnerTheStoreFallbackStillWorks()
        {
            // The EditMode and PlayMode fixtures that build an InputRig with a MemoryBindingStore have no GameFlow, and
            // must keep working exactly as before D3 took ownership.
            if (ControlsSettings.Owner != null)
                Assert.Ignore("a GameFlow is alive in this editor session, so the document owns controls; the store fallback is what this asserts");
            MemoryBindingStore store = new MemoryBindingStore();
            ControlsSettings c = new ControlsSettings { deadZoneMin = 0.2f, vibration = 0.4f };
            c.Save(store);
            Assert.AreEqual(1, store.Writes);
            ControlsSettings loaded = ControlsSettings.Load(store);
            Assert.AreEqual(0.2f, loaded.deadZoneMin, 1e-6f);
            Assert.AreEqual(0.4f, loaded.vibration, 1e-6f);
        }
    }
}
