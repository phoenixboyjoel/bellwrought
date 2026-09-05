// Bellwrought.Tests.EditMode — SaveService atomic write, backup restore, migration, never-delete (QA_MATRIX E21).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Bellwrought.Core;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Core
{
    [TestFixture]
    [Category("F1")]
    public sealed class SaveServiceTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.Combine(Path.GetTempPath(), "bellwrought-tests"), "save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch (IOException) { }
        }

        private static SaveData Vessel(string weapon, params string[] defeated)
        {
            SaveData d = SaveService.CreateNew();
            d.selectedWeapon = weapon;
            d.bossesDefeated.AddRange(defeated);
            d.playtimeSeconds = 1234;
            SaveData.BossRecord r = new SaveData.BossRecord();
            r.bossId = "Morrowfang"; r.weapon = weapon; r.attempts = 3; r.clears = 1; r.bestSeconds = 187.5f; r.bestDamageTaken = 40f;
            d.records.Add(r);
            return d;
        }

        private static SaveData Parse(string path)
        {
            SaveData d;
            string problem;
            Assert.IsTrue(SaveService.TryParse(File.ReadAllText(path), out d, out problem), path + ": " + problem);
            return d;
        }

        [Test]
        public void AtomicWrite_BackupRestore_Migration()
        {
            SaveService service = new SaveService(_root);
            string path = service.FilePath;
            string bak = service.BackupPath;
            string tmp = AtomicJsonFile.TempPath(path);
            Assert.AreEqual(Path.Combine(_root, SaveService.FileName), path);
            Assert.AreEqual(SaveLoadResult.Missing, service.Load(), "no file yet");
            Assert.IsFalse(service.HasWorking);

            // 1. First write: primary only, no tmp, no backup yet; version and timestamps stamped.
            SaveData a = Vessel("VigilBlade", "Morrowfang");
            Assert.IsTrue(service.Save(a), service.LastError);
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(File.Exists(tmp), "tmp swapped away");
            Assert.IsFalse(File.Exists(bak), "no backup until a second write");
            SaveData onDiskA = Parse(path);
            Assert.AreEqual(SaveService.SaveVersion, onDiskA.version);
            Assert.IsFalse(string.IsNullOrEmpty(onDiskA.savedAtUtc));
            Assert.IsFalse(string.IsNullOrEmpty(onDiskA.createdUtc));
            CollectionAssert.AreEqual(new[] { "Morrowfang" }, onDiskA.bossesDefeated);

            // 2. Second write: tmp -> swap; the previous complete document is now .bak.
            SaveData b = Vessel("GraveMaul", "Morrowfang", "DameAvel");
            Assert.IsTrue(service.Save(b), service.LastError);
            Assert.IsFalse(File.Exists(tmp));
            Assert.IsTrue(File.Exists(bak));
            CollectionAssert.AreEqual(new[] { "Morrowfang" }, Parse(bak).bossesDefeated, ".bak holds the previous complete save");
            CollectionAssert.AreEqual(new[] { "Morrowfang", "DameAvel" }, Parse(path).bossesDefeated);
            Assert.AreEqual("GraveMaul", Parse(path).selectedWeapon);

            // 3. A truncated primary (crash mid-write simulation) restores from .bak; the bad file is quarantined, not deleted.
            string garbage = "{\"version\":1,\"selectedWeapon\":\"GraveMaul\",\"bossesDef";
            File.WriteAllText(path, garbage, new UTF8Encoding(false));
            File.WriteAllText(tmp, "leftover", new UTF8Encoding(false)); // stale temp from the interrupted write
            SaveService reader = new SaveService(_root);
            Assert.AreEqual(SaveLoadResult.LoadedFromBackup, reader.Load());
            Assert.IsTrue(reader.HasWorking);
            Assert.AreEqual("VigilBlade", reader.Working.selectedWeapon, "restored document is the .bak (A)");
            CollectionAssert.AreEqual(new[] { "Morrowfang" }, reader.Working.bossesDefeated);
            Assert.AreEqual(1, reader.Working.records.Count);
            Assert.AreEqual(187.5f, reader.Working.records[0].bestSeconds);
            Assert.IsFalse(File.Exists(path), "unreadable primary moved aside");
            Assert.IsFalse(File.Exists(tmp), "stale tmp discarded (never holds user data)");
            string[] quarantined = Directory.GetFiles(_root, SaveService.FileName + AtomicJsonFile.QuarantineInfix + "*");
            Assert.AreEqual(1, quarantined.Length, "exactly one quarantined file");
            Assert.AreEqual(garbage, File.ReadAllText(quarantined[0]), "quarantined bytes preserved verbatim (nothing deleted)");
            Assert.IsTrue(File.Exists(bak), ".bak untouched by the recovery");

            // 4. Writing after a recovery: the fresh primary is created without rotating the good backup away.
            SaveData c = Vessel("ThornGlaive", "Morrowfang", "DameAvel", "RootCrownedBehemoth");
            Assert.IsTrue(reader.Save(c), reader.LastError);
            Assert.AreEqual("VigilBlade", Parse(bak).selectedWeapon, "backup still A: no primary existed, so nothing rotated");
            Assert.AreEqual("ThornGlaive", Parse(path).selectedWeapon);
            SaveData d = Vessel("VigilBlade", "Morrowfang", "DameAvel", "RootCrownedBehemoth", "OrraAndPell");
            Assert.IsTrue(reader.Save(d), reader.LastError);
            Assert.AreEqual("ThornGlaive", Parse(bak).selectedWeapon, "now the backup rotated to C");
            Assert.AreEqual(4, Parse(path).bossesDefeated.Count);

            // 5. Migration: an unversioned (v0) file with a null list and missing fields loads, keeps its values, gets v1 and non-null collections.
            string v0Root = Path.Combine(_root, "v0");
            Directory.CreateDirectory(v0Root);
            string v0Path = Path.Combine(v0Root, SaveService.FileName);
            File.WriteAllText(v0Path, "{\"selectedWeapon\":\"GraveMaul\",\"tutorialFlags\":null,\"bossesDefeated\":[\"Morrowfang\"],\"playtimeSeconds\":-5}", new UTF8Encoding(false));
            SaveService v0 = new SaveService(v0Root);
            Assert.AreEqual(SaveLoadResult.Loaded, v0.Load(), v0.LastError);
            Assert.AreEqual(SaveService.SaveVersion, v0.Working.version, "v0 migrated to the current version");
            Assert.AreEqual("GraveMaul", v0.Working.selectedWeapon, "existing values preserved");
            CollectionAssert.AreEqual(new[] { "Morrowfang" }, v0.Working.bossesDefeated);
            Assert.IsNotNull(v0.Working.tutorialFlags, "null collection normalized");
            Assert.IsNotNull(v0.Working.records);
            Assert.IsNotNull(v0.Working.pilgrimageRecords);
            Assert.AreEqual(0, v0.Working.playtimeSeconds, "negative playtime clamped by the v0 step");
            Assert.AreEqual(0, Parse(v0Path).version, "Load() never rewrites the file; the disk still says v0 until Save()");
            Assert.IsTrue(v0.Save(), v0.LastError);
            Assert.AreEqual(SaveService.SaveVersion, Parse(v0Path).version, "written back at the current version");

            // 6. A file from a newer build is refused, left byte-identical, and makes the service read-only.
            string newerRoot = Path.Combine(_root, "newer");
            Directory.CreateDirectory(newerRoot);
            string newerPath = Path.Combine(newerRoot, SaveService.FileName);
            string newerJson = "{\"version\":" + (SaveService.SaveVersion + 1) + ",\"selectedWeapon\":\"Future\"}";
            File.WriteAllText(newerPath, newerJson, new UTF8Encoding(false));
            SaveService newer = new SaveService(newerRoot);
            Assert.AreEqual(SaveLoadResult.NewerVersion, newer.Load());
            Assert.IsTrue(newer.IsReadOnly);
            Assert.IsFalse(newer.HasWorking);
            Assert.IsFalse(newer.Save(Vessel("VigilBlade")), "save must be refused");
            Assert.AreEqual(newerJson, File.ReadAllText(newerPath), "newer file untouched");
            Assert.AreEqual(1, Directory.GetFiles(newerRoot).Length, "no tmp/bak/quarantine created");
        }

        [Test]
        public void Migrate_UnknownIntermediateVersion_RefusesInsteadOfGuessing()
        {
            SaveData d = new SaveData();
            d.version = -1;
            string problem;
            Assert.IsNull(SaveService.Migrate(d, out problem));
            StringAssert.Contains("no migration from v-1", problem);
            SaveData future = new SaveData();
            future.version = SaveService.SaveVersion + 5;
            Assert.IsNull(SaveService.Migrate(future, out problem));
            StringAssert.Contains("this build reads v" + SaveService.SaveVersion, problem);
            Assert.IsNull(SaveService.Migrate(null, out problem));
        }

        [Test]
        public void TryParse_RejectsGarbage_WithoutThrowing()
        {
            SaveData d;
            string problem;
            Assert.IsFalse(SaveService.TryParse("", out d, out problem));
            Assert.IsFalse(SaveService.TryParse("   ", out d, out problem));
            Assert.IsFalse(SaveService.TryParse("{not json", out d, out problem));
            Assert.IsNotNull(problem);
            Assert.IsTrue(SaveService.TryParse("{}", out d, out problem));
            Assert.AreEqual(0, d.version, "a file without a version field reads as v0 (no field initializer)");
        }

        private sealed class DoorParticipant : ISaveParticipant
        {
            public readonly List<string> Doors = new List<string>();
            public int Reads, Writes;
            public void WriteSave(SaveData data) { Writes++; data.doorsUnlocked.Clear(); data.doorsUnlocked.AddRange(Doors); }
            public void ReadSave(SaveData data) { Reads++; Doors.Clear(); Doors.AddRange(data.doorsUnlocked); }
        }

        [Test]
        public void Participants_AreCollectedOnSave_AndRestoredOnLoad()
        {
            SaveService writer = new SaveService(_root);
            DoorParticipant doors = new DoorParticipant();
            doors.Doors.Add("door.morrowfang");
            doors.Doors.Add("door.avel");
            writer.Register(doors);
            writer.Register(doors); // duplicate registration ignored
            Assert.AreEqual(1, writer.ParticipantCount);
            Assert.IsTrue(writer.Save(), writer.LastError);
            Assert.AreEqual(1, doors.Writes);
            CollectionAssert.AreEqual(new[] { "door.morrowfang", "door.avel" }, Parse(writer.FilePath).doorsUnlocked);

            SaveService reader = new SaveService(_root);
            DoorParticipant restored = new DoorParticipant();
            reader.Register(restored);
            Assert.AreEqual(SaveLoadResult.Loaded, reader.Load());
            Assert.AreEqual(1, restored.Reads);
            CollectionAssert.AreEqual(new[] { "door.morrowfang", "door.avel" }, restored.Doors);
            Assert.IsTrue(reader.Unregister(restored));
            Assert.IsFalse(reader.Unregister(restored));
        }

        [Test]
        public void NewVessel_RetiresPreviousFile_KeepsRecordsOnlyWhenAsked()
        {
            SaveService service = new SaveService(_root);
            Assert.IsTrue(service.Save(Vessel("VigilBlade", "Morrowfang")));
            SaveData fresh = service.NewVessel(true);
            Assert.AreEqual(0, fresh.bossesDefeated.Count, "progress reset");
            Assert.AreEqual(1, fresh.records.Count, "records preserved on request");
            Assert.AreEqual(1, fresh.newVesselCount);
            Assert.AreEqual("", fresh.selectedWeapon);
            string[] retired = Directory.GetFiles(_root, SaveService.FileName + SaveService.RetiredInfix + "*");
            Assert.AreEqual(1, retired.Length, "previous vessel retired under a stamped name, never deleted");
            Assert.AreEqual("VigilBlade", Parse(retired[0]).selectedWeapon);
            Assert.AreEqual(0, Parse(service.FilePath).bossesDefeated.Count, "fresh vessel written immediately");

            SaveData wiped = service.NewVessel(false);
            Assert.AreEqual(0, wiped.records.Count, "records dropped when not kept");
            Assert.AreEqual(2, wiped.newVesselCount);
            Assert.AreEqual(2, Directory.GetFiles(_root, SaveService.FileName + SaveService.RetiredInfix + "*").Length);
        }
    }
}
