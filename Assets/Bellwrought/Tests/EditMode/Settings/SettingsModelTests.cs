// Bellwrought.Tests.EditMode.Settings — the two claims the settings screen rests on, proved rather than asserted:
//
//   1. THE UI CANNOT OFFER AN ILLEGAL VALUE. Every option, every index, written into a document and then re-clamped;
//      if ClampRanges() moves anything, the screen was offering something the document would refuse. This is the whole
//      of PLAYABLE_SPEC D3.3 and it is a loop, not a comment.
//   2. THE DEFAULTS ARE REACHABLE. A screen whose "unchanged" position is not the default value is a screen that
//      silently changes settings the first time anyone nudges a row, so every option's index for a default document
//      must read back as the default value.
using System.Collections.Generic;
using Bellwrought.Core;
using Bellwrought.Settings;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Settings
{
    [TestFixture]
    [Category("F2")]
    [Category("Settings")]
    public sealed class SettingsModelTests
    {
        private static readonly ISettingsEnvironment Env = new FixedSettingsEnvironment(2,
            new Vector2Int(3840, 2160), new Vector2Int(2560, 1440), new Vector2Int(1920, 1080), new Vector2Int(1280, 720));

        private static IEnumerable<SettingsTab> Tabs
        {
            get
            {
                yield return SettingsTab.Display;
                yield return SettingsTab.Camera;
                yield return SettingsTab.Controls;
                yield return SettingsTab.Audio;
                yield return SettingsTab.Accessibility;
            }
        }

        [Test]
        public void EveryChoiceOfEveryOptionSurvivesClampRanges()
        {
            List<string> offenders = new List<string>();
            int checkedValues = 0;
            foreach (SettingsTab tab in Tabs)
            {
                SettingsOption[] options = SettingsOptionTable.Build(tab, Env);
                Assert.Greater(options.Length, 0, tab + " has no options");
                for (int o = 0; o < options.Length; o++)
                {
                    SettingsOption option = options[o];
                    Assert.Greater(option.Count, 1, tab + "/" + option.Label + " offers a single value and is not a control");
                    for (int i = 0; i < option.Count; i++)
                    {
                        SettingsData data = SettingsService.CreateDefaults();
                        option.Apply(data, i);
                        string before = SettingsService.ToJson(data);
                        data.ClampRanges();
                        string after = SettingsService.ToJson(data);
                        checkedValues++;
                        if (before != after)
                            offenders.Add(tab + "/" + option.Label + " index " + i + " (\"" + option.Choices[i] + "\") was clamped away");
                    }
                }
            }
            Assert.Greater(checkedValues, 300, "the sweep did not reach the whole model");
            Assert.IsEmpty(offenders, "the settings screen offers values ClampRanges() refuses:\n" + string.Join("\n", offenders.ToArray()));
        }

        [Test]
        public void EveryChoiceRoundTripsThroughItsOwnIndex()
        {
            List<string> offenders = new List<string>();
            foreach (SettingsTab tab in Tabs)
            {
                SettingsOption[] options = SettingsOptionTable.Build(tab, Env);
                for (int o = 0; o < options.Length; o++)
                {
                    SettingsOption option = options[o];
                    for (int i = 0; i < option.Count; i++)
                    {
                        SettingsData data = SettingsService.CreateDefaults();
                        option.Apply(data, i);
                        data.ClampRanges();
                        int read = option.IndexIn(data);
                        if (read != i) offenders.Add(tab + "/" + option.Label + ": wrote index " + i + " (" + option.Choices[i] + "), read back " + read + " (" + option.Choices[read] + ")");
                    }
                }
            }
            Assert.IsEmpty(offenders, "a row would jump to a different value the moment it was touched:\n" + string.Join("\n", offenders.ToArray()));
        }

        [Test]
        public void ADefaultDocumentLeavesEveryRowOnItsDefaultValue()
        {
            List<string> offenders = new List<string>();
            foreach (SettingsTab tab in Tabs)
            {
                SettingsOption[] options = SettingsOptionTable.Build(tab, Env);
                for (int o = 0; o < options.Length; o++)
                {
                    SettingsOption option = options[o];
                    SettingsData defaults = SettingsService.CreateDefaults();
                    SettingsData applied = SettingsService.CreateDefaults();
                    option.Apply(applied, option.IndexIn(defaults));
                    applied.ClampRanges();
                    if (SettingsService.Diff(defaults, applied) != SettingsSection.None)
                        offenders.Add(tab + "/" + option.Label + " cannot express its own default (" + option.TextIn(defaults) + ")");
                }
            }
            Assert.IsEmpty(offenders, "the screen's 'unchanged' position is not the default:\n" + string.Join("\n", offenders.ToArray()));
        }

        [Test]
        public void NoTabHasMoreRowsThanTheScreenBuilds()
        {
            int widest = 0;
            string widestName = "";
            foreach (SettingsTab tab in Tabs)
            {
                int n = SettingsOptionTable.Build(tab, Env).Length;
                if (n > widest) { widest = n; widestName = tab.ToString(); }
            }
            Assert.AreEqual(widest, SettingsOptionTable.MaxRows,
                "MaxRows must equal the widest tab (" + widestName + " has " + widest + "); the generator builds exactly MaxRows row slots");
        }

        [Test]
        public void OnlyTheThreeWindowSettingsAreStaged()
        {
            List<string> staged = new List<string>();
            foreach (SettingsTab tab in Tabs)
            {
                SettingsOption[] options = SettingsOptionTable.Build(tab, Env);
                for (int o = 0; o < options.Length; o++) if (options[o].StagesWindow) staged.Add(options[o].Label);
            }
            CollectionAssert.AreEquivalent(new[] { "Window mode", "Resolution", "Monitor" }, staged,
                "exactly the settings that can blank the screen go through Stage/ApplyStaged with a revert timeout");
        }

        [Test]
        public void FloatStepsAreBuiltWithoutDrift()
        {
            float[] sens = SettingsOptionTable.Steps(0.1f, 5f, 10);
            Assert.AreEqual(50, sens.Length);
            Assert.AreEqual(0.1f, sens[0], 1e-6f);
            Assert.AreEqual(5f, sens[sens.Length - 1], 1e-6f, "the last step lands exactly on the maximum, not 5.0000005");
            Assert.AreEqual(1f, sens[9], 1e-6f, "the default sensitivity is on the grid");

            float[] volume = SettingsOptionTable.Steps(0f, 1f, 20);
            Assert.AreEqual(21, volume.Length);
            Assert.AreEqual(0.8f, volume[16], 1e-6f, "the default music volume is on the grid");

            float[] deadZone = SettingsOptionTable.Steps(0.05f, 0.40f, 200);
            Assert.Contains(0.125f, deadZone, "the A6 default dead zone must be selectable");
        }

        [Test]
        public void AFileWrittenBeforeTheNewFieldsExistedStillReadsCorrectly()
        {
            // D3 added four fields to a v1 schema (three control tuning values and subtitleAllBossCues). Every
            // settings.json already on a player's disk omits them, so a partial section must leave them at their
            // defaults rather than at zero — a stickResponseExponent of 0 or a dead zone of 0 would change how the
            // game feels for anyone who had ever opened the old build.
            string partial = "{\"version\":1,\"controls\":{\"stickDeadZoneMin\":0.2,\"guardToggle\":true},"
                + "\"accessibility\":{\"uiScale\":1.25},\"camera\":{\"mouseSensitivity\":2.0}}";
            SettingsData data;
            string problem;
            Assert.IsTrue(SettingsService.TryParse(partial, out data, out problem), problem);
            SettingsData migrated = SettingsService.Migrate(data, out problem);
            Assert.IsNotNull(migrated, problem);

            SettingsData defaults = SettingsService.CreateDefaults();
            Assert.AreEqual(0.2f, migrated.controls.stickDeadZoneMin, 1e-6f, "the value that WAS in the file");
            Assert.IsTrue(migrated.controls.guardToggle);
            Assert.AreEqual(defaults.controls.stickResponseExponent, migrated.controls.stickResponseExponent, 1e-6f, "new field, absent from the file");
            Assert.AreEqual(defaults.controls.aimStickThreshold, migrated.controls.aimStickThreshold, 1e-6f);
            Assert.AreEqual(defaults.controls.mouseAimDeadbandMetres, migrated.controls.mouseAimDeadbandMetres, 1e-6f);
            Assert.AreEqual(defaults.controls.stickDeadZoneMax, migrated.controls.stickDeadZoneMax, 1e-6f, "an untouched old field keeps its default too");
            Assert.AreEqual(defaults.accessibility.subtitleAllBossCues, migrated.accessibility.subtitleAllBossCues);
            Assert.AreEqual(1.25f, migrated.accessibility.uiScale, 1e-6f);
            Assert.AreEqual(2f, migrated.camera.mouseSensitivity, 1e-6f);
            Assert.AreEqual(defaults.camera.aimLead, migrated.camera.aimLead, 1e-6f);
            Assert.AreEqual(defaults.display.windowMode, migrated.display.windowMode, "a section absent entirely is defaults");
        }

        [Test]
        public void TheRangeTableIsWhatClampRangesActuallyUses()
        {
            // A drifted constant is the whole failure mode this file guards, so the two extremes of a handful of
            // ranges are pushed through ClampRanges() by value rather than trusted because they share a name.
            SettingsData d = SettingsService.CreateDefaults();
            d.accessibility.uiScale = SettingsRanges.UiScaleMin - 0.01f;
            d.camera.mouseSensitivity = SettingsRanges.MouseSensitivityMax + 1f;
            d.controls.stickDeadZoneMin = SettingsRanges.StickDeadZoneMinHigh + 1f;
            d.display.renderScale = SettingsRanges.RenderScaleMax + 1f;
            d.display.windowMode = "holographic";
            d.audio.dynamicRange = "cinema";
            d.accessibility.colorPreset = "sepia";
            d.controls.glyphFamilyOverride = "steam-deck";
            d.ClampRanges();
            Assert.AreEqual(SettingsRanges.UiScaleMin, d.accessibility.uiScale, 1e-6f);
            Assert.AreEqual(SettingsRanges.MouseSensitivityMax, d.camera.mouseSensitivity, 1e-6f);
            Assert.AreEqual(SettingsRanges.StickDeadZoneMinHigh, d.controls.stickDeadZoneMin, 1e-6f);
            Assert.AreEqual(SettingsRanges.RenderScaleMax, d.display.renderScale, 1e-6f);
            Assert.AreEqual("borderless", d.display.windowMode, "an unknown enumerated string normalises to index 0");
            Assert.AreEqual("normal", d.audio.dynamicRange);
            Assert.AreEqual("default", d.accessibility.colorPreset);
            Assert.AreEqual("auto", d.controls.glyphFamilyOverride);
        }
    }
}
