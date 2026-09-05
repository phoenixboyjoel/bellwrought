// Bellwrought.Tests.EditMode — SettingsService round-trip, defaults, migration, staging, backup fallback (QA_MATRIX E20).
using System;
using System.IO;
using System.Text;
using Bellwrought.Core;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    public sealed class SettingsSerializationTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.Combine(Path.GetTempPath(), "bellwrought-tests"), "settings-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { }
        }

        private static SettingsData Mutated()
        {
            SettingsData d = SettingsService.CreateDefaults();
            d.display.windowMode = "windowed";
            d.display.resolutionWidth = 1280;
            d.display.resolutionHeight = 720;
            d.display.vsync = false;
            d.display.frameCap = 120;
            d.display.qualityPreset = 1;
            d.display.renderScale = 0.9f;
            d.camera.mouseSensitivity = 1.75f;
            d.camera.invertY = true;
            d.camera.cameraShakePercent = 40;
            d.camera.autoRecenter = false;
            d.controls.guardToggle = true;
            d.controls.hardLockToggle = false;
            d.controls.stickDeadZoneMin = 0.2f;
            d.controls.stickDeadZoneMax = 0.9f;
            d.controls.vibrationPercent = 55;
            d.controls.glyphFamilyOverride = "playstation";
            d.controls.bindingOverridesJson = "{\"bindings\":[{\"action\":\"Combat/Dodge\",\"id\":\"abc\",\"path\":\"<Keyboard>/leftShift\"}]}";
            d.audio.master = 0.7f;
            d.audio.music = 0.3f;
            d.audio.dynamicRange = "night";
            d.audio.mono = true;
            d.accessibility.reducedFlash = true;
            d.accessibility.reducedMotion = true;
            d.accessibility.subtitles = false;
            d.accessibility.subtitleSize = 2;
            d.accessibility.uiScale = 1.25f;
            d.accessibility.colorPreset = "deuteranopia";
            return d;
        }

        [Test]
        public void RoundTrip_AndDefaults()
        {
            // Defaults: every section present and at the spec/A6 starting values.
            SettingsData defaults = SettingsService.CreateDefaults();
            Assert.AreEqual(SettingsService.SettingsVersion, defaults.version);
            Assert.IsNotNull(defaults.display); Assert.IsNotNull(defaults.camera); Assert.IsNotNull(defaults.controls); Assert.IsNotNull(defaults.audio); Assert.IsNotNull(defaults.accessibility);
            Assert.AreEqual("borderless", defaults.display.windowMode);
            Assert.IsTrue(defaults.display.vsync);
            Assert.AreEqual(100, defaults.camera.cameraShakePercent);
            Assert.IsFalse(defaults.camera.invertX); Assert.IsFalse(defaults.camera.invertY);
            Assert.AreEqual(0.125f, defaults.controls.stickDeadZoneMin, 1e-6f, "A6 §4 default dead zone min");
            Assert.AreEqual(0.925f, defaults.controls.stickDeadZoneMax, 1e-6f, "A6 §4 default dead zone max");
            Assert.IsFalse(defaults.controls.guardToggle, "hold guard by default");
            Assert.AreEqual("", defaults.controls.bindingOverridesJson);
            Assert.AreEqual(1f, defaults.audio.master);
            Assert.IsTrue(defaults.accessibility.subtitles);
            Assert.IsFalse(defaults.accessibility.rehearsalMode);
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(defaults, SettingsService.CreateDefaults()), "two default documents are identical");

            // A fresh service starts at defaults and Load() on an empty root reports Missing while keeping defaults.
            EventBus bus = new EventBus();
            CombatClock clock = new CombatClock(3u);
            clock.Step(7);
            SettingsService service = new SettingsService(_root, bus, clock);
            int bootPublishes = 0;
            using (bus.Subscribe<SettingsChanged>(e => bootPublishes++))
            {
                Assert.AreEqual(SaveLoadResult.Missing, service.Load());
                bus.Flush();
            }
            Assert.AreEqual(1, bootPublishes, "boot load publishes one SettingsChanged(All) so subscribers apply once");
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(defaults, service.Current));
            Assert.IsFalse(service.IsDirty);

            // Apply every section: Changed fires with all five flags, the EventBus carries SettingsChanged at the clock tick, the file is written atomically.
            SettingsSection seen = SettingsSection.None;
            service.Changed += (data, sections) => seen = sections;
            SettingsChanged published = default(SettingsChanged);
            int publishedCount = 0;
            using (bus.Subscribe<SettingsChanged>(e => { published = e; publishedCount++; }))
            {
                SettingsSection changed = service.Apply(Mutated(), true);
                bus.Flush();
                Assert.AreEqual(SettingsSection.All, changed);
                Assert.AreEqual(SettingsSection.All, seen);
                Assert.AreEqual(1, publishedCount);
                Assert.AreEqual(SettingsSection.All, published.Sections);
                Assert.AreEqual(7, published.Tick);
                Assert.AreEqual(service.Revision, published.Revision);
            }
            Assert.IsTrue(File.Exists(service.FilePath), "settings.json written");
            Assert.IsFalse(File.Exists(AtomicJsonFile.TempPath(service.FilePath)), "no .tmp left behind");
            Assert.IsFalse(service.IsDirty, "Apply(save:true) leaves the service clean");

            // A second service reads the same values back field-for-field (per-section JSON equality) and reports Loaded.
            SettingsService reader = new SettingsService(_root, null, null);
            Assert.AreEqual(SaveLoadResult.Loaded, reader.Load());
            SettingsData expected = Mutated();
            Assert.AreEqual(SettingsSection.None, SettingsService.Diff(expected, reader.Current), "round-tripped settings differ:\n" + SettingsService.ToJson(reader.Current));
            Assert.AreEqual(SettingsService.SettingsVersion, reader.Current.version);
            Assert.AreEqual("windowed", reader.Current.display.windowMode);
            Assert.AreEqual(1280, reader.Current.display.resolutionWidth);
            Assert.AreEqual(0.2f, reader.Current.controls.stickDeadZoneMin, 1e-6f);
            Assert.AreEqual(expected.controls.bindingOverridesJson, reader.Current.controls.bindingOverridesJson, "binding override JSON survives as an opaque string");
            Assert.IsTrue(reader.Current.accessibility.reducedFlash);
            Assert.IsFalse(reader.IsDirty, "a current-version file is not dirty after load");
            bus.Dispose();
        }

        [Test]
        public void Migrate_UnversionedFile_FillsSections_ClampsRanges_StampsVersion_AndMarksDirty()
        {
            string path = Path.Combine(_root, SettingsService.FileName);
            File.WriteAllText(path, "{\"camera\":{\"cameraShakePercent\":900,\"mouseSensitivity\":0.0},\"audio\":null,\"controls\":{\"stickDeadZoneMin\":0.9}}", new UTF8Encoding(false));
            SettingsService service = new SettingsService(_root);
            Assert.AreEqual(SaveLoadResult.Loaded, service.Load());
            Assert.AreEqual(SettingsService.SettingsVersion, service.Current.version, "unversioned (v0) file migrated to the current version");
            Assert.IsNotNull(service.Current.audio, "null section replaced by defaults");
            Assert.AreEqual(0.8f, service.Current.audio.music, 1e-6f);
            Assert.AreEqual(100, service.Current.camera.cameraShakePercent, "clamped to 0..100");
            Assert.AreEqual(0.1f, service.Current.camera.mouseSensitivity, 1e-6f, "clamped to the minimum");
            Assert.AreEqual(0.40f, service.Current.controls.stickDeadZoneMin, 1e-6f, "dead zone min clamped to 0.40");
            Assert.IsTrue(service.IsDirty, "a migrated file is written back on the next SaveIfDirty");
            Assert.IsTrue(service.SaveIfDirty());
            SettingsData reread;
            string problem;
            Assert.IsTrue(SettingsService.TryParse(File.ReadAllText(path), out reread, out problem), problem);
            Assert.AreEqual(SettingsService.SettingsVersion, reread.version);
        }

        [Test]
        public void NewerVersionFile_IsLeftUntouched_DefaultsInMemory_SaveRefused()
        {
            string path = Path.Combine(_root, SettingsService.FileName);
            string newer = "{\"version\":99,\"display\":{\"windowMode\":\"holographic\"}}";
            File.WriteAllText(path, newer, new UTF8Encoding(false));
            SettingsService service = new SettingsService(_root);
            Assert.AreEqual(SaveLoadResult.NewerVersion, service.Load());
            Assert.IsTrue(service.IsReadOnly);
            Assert.AreEqual("borderless", service.Current.display.windowMode, "defaults in memory");
            Assert.IsFalse(service.Save(), "must not overwrite a newer build's file");
            Assert.AreEqual(newer, File.ReadAllText(path), "file bytes untouched");
            Assert.IsFalse(File.Exists(AtomicJsonFile.BackupPath(path)));
            Assert.AreEqual(1, Directory.GetFiles(_root).Length, "nothing else written, nothing deleted");
        }

        [Test]
        public void Stage_Revert_Apply_ForDisplayModes()
        {
            SettingsService service = new SettingsService(_root);
            service.Load();
            SettingsData candidate = SettingsService.Clone(service.Current);
            candidate.display.windowMode = "fullscreen";
            candidate.display.resolutionWidth = 3440;
            service.Stage(candidate);
            Assert.IsTrue(service.HasStaged);
            Assert.AreEqual("borderless", service.Current.display.windowMode, "staging does not apply");
            Assert.IsTrue(service.RevertStaged());
            Assert.IsFalse(service.HasStaged);
            Assert.AreEqual("borderless", service.Current.display.windowMode);
            Assert.IsFalse(service.ApplyStaged(), "nothing staged after revert");

            SettingsSection seen = SettingsSection.None;
            service.Changed += (d, s) => seen = s;
            service.Stage(candidate);
            Assert.IsTrue(service.ApplyStaged(false));
            Assert.AreEqual("fullscreen", service.Current.display.windowMode);
            Assert.AreEqual(SettingsSection.Display, seen, "only the display section changed");
            Assert.IsTrue(service.IsDirty, "ApplyStaged(save:false) leaves the change unsaved");
            Assert.IsTrue(service.SaveIfDirty());
            Assert.IsFalse(service.IsDirty);
        }

        [Test]
        public void CorruptPrimary_FallsBackToBackup_AndQuarantinesInsteadOfDeleting()
        {
            SettingsService writer = new SettingsService(_root);
            writer.Load();
            SettingsData first = SettingsService.Clone(writer.Current);
            first.audio.master = 0.25f;
            writer.Apply(first, true);
            SettingsData second = SettingsService.Clone(writer.Current);
            second.audio.master = 0.5f;
            writer.Apply(second, true);
            string path = writer.FilePath;
            string bak = AtomicJsonFile.BackupPath(path);
            Assert.IsTrue(File.Exists(bak), "second write kept the first document as .bak");

            string garbage = "{\"version\":1,\"audio\":{\"mas";
            File.WriteAllText(path, garbage, new UTF8Encoding(false));
            SettingsService reader = new SettingsService(_root);
            Assert.AreEqual(SaveLoadResult.LoadedFromBackup, reader.Load());
            Assert.AreEqual(0.25f, reader.Current.audio.master, 1e-6f, "values from the .bak (the first document)");
            Assert.IsFalse(File.Exists(path), "unreadable primary moved aside");
            string[] quarantined = Directory.GetFiles(_root, SettingsService.FileName + AtomicJsonFile.QuarantineInfix + "*");
            Assert.AreEqual(1, quarantined.Length, "exactly one quarantined copy");
            Assert.AreEqual(garbage, File.ReadAllText(quarantined[0]), "quarantined bytes preserved verbatim");
            Assert.IsTrue(File.Exists(bak), "backup untouched");
            Assert.IsTrue(reader.IsDirty, "recovered settings are re-saved on the next SaveIfDirty");
            Assert.IsTrue(reader.SaveIfDirty());
            Assert.IsTrue(File.Exists(path));
            Assert.IsTrue(File.Exists(bak), "writing a fresh primary after quarantine leaves the good backup in place");
        }
    }
}
