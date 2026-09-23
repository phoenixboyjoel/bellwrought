// Bellwrought.Tests.PlayMode.Capture — record.json carries BuildInfo and the runner block the wrappers complete;
// the QA command line parses every SHARED_CONTRACTS §10 switch; the 22 named scenarios exist and validate (E26).
using System.Collections.Generic;
using System.IO;
using Bellwrought.Capture;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    public sealed class RecordWriterTests
    {
        [Test]
        public void RecordCarriesBuildInfo_RunnerBlock_AndWrapperKeys()
        {
            ScenarioDefinition def = ScenarioCatalog.BuiltIn("player-maul-full-kit");
            QaCommandLine cli = QaCommandLine.Parse(new[] { "x.exe", "-bw-scenario", "player-maul-full-kit", "-bw-seed", "9", "-bw-capture", "contact", "-bw-cameras", "gameplay,hitbox,root" });
            string json = RecordWriter.Build(def, cli, "CaptureStage", 1920, 1080, "fixedStep60", "2026-09-05T00:00:00Z", "2026-09-05T00:00:30Z", 900, 900, QaExit.Flags, QaExit.Describe(QaExit.Flags), "player-maul-full-kit.analysis.json", true, true);
            Dictionary<string, object> doc = MiniJson.Obj(MiniJson.Parse(json), "record");
            Assert.AreEqual(RecordWriter.Schema, doc["schema"]);
            Dictionary<string, object> info = MiniJson.Obj(doc["buildInfo"], "buildInfo");
            foreach (string key in new[] { "commit", "dirty", "profile", "defines", "unityVersion", "builtUtc", "version" }) Assert.IsTrue(info.ContainsKey(key), "buildInfo." + key);
            Assert.IsInstanceOf<string>(doc["buildHash"]);
            Assert.AreEqual(Application.unityVersion, doc["unity"]);
            Assert.AreEqual("CaptureStage", doc["scene"]);
            Assert.AreEqual("player-maul-full-kit", doc["scenario"]);
            Assert.AreEqual(9.0, doc["seed"], "the command-line seed wins over the definition seed");
            List<object> res = MiniJson.Arr(doc["resolution"], "resolution");
            Assert.AreEqual(1920.0, res[0]);
            Assert.AreEqual("script", doc["inputDevice"]);
            Assert.AreEqual("fixedStep60", MiniJson.Obj(doc["frameRate"], "frameRate")["mode"]);
            Dictionary<string, object> debug = MiniJson.Obj(doc["debugState"], "debugState");
            List<object> overlays = MiniJson.Arr(debug["overlays"], "overlays");
            CollectionAssert.AreEqual(new object[] { "hitbox", "root" }, overlays);
            Assert.AreEqual(true, debug["aiFreeze"], "player-* scenarios freeze the effigy");
            Assert.AreEqual(3, MiniJson.Arr(doc["cameras"], "cameras").Count);
            Assert.AreEqual(900.0, doc["ticks"], "top-level ticks survive the wrapper merge");
            Assert.AreEqual(900.0, doc["frames"]);
            Dictionary<string, object> runner = MiniJson.Obj(doc["runner"], "runner");
            Assert.AreEqual(900.0, runner["ticks"]);
            Assert.AreEqual(900.0, runner["frames"]);
            Assert.AreEqual(10.0, runner["exitCode"]);
            Assert.AreEqual("flags", runner["status"]);
            Assert.AreEqual("player-maul-full-kit.analysis.json", runner["analysis"]);
            Assert.AreEqual("agent:B6-runner", doc["operator"]);
        }

        [Test]
        public void QaExit_CodesMatchTheWrapperContract()
        {
            Assert.AreEqual(0, QaExit.Pass);
            Assert.AreEqual(10, QaExit.Flags);
            Assert.AreEqual(20, QaExit.Timeout);
            Assert.AreEqual(30, QaExit.Exception);
            Assert.AreEqual("pass", QaExit.Describe(0));
            Assert.AreEqual("flags", QaExit.Describe(10));
            Assert.AreEqual("scenario-timeout", QaExit.Describe(20));
            Assert.AreEqual("exception", QaExit.Describe(30));
            Assert.AreEqual("exit-7", QaExit.Describe(7));
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class QaCommandLineTests
    {
        [Test]
        public void ParsesEverySwitch_DedupesCameras_ReportsUnknown()
        {
            QaCommandLine cli = QaCommandLine.Parse(new[]
            {
                "BELLWROUGHT.exe", "-bw-scenario", "player-vigil-full-kit", "-bw-seed", "7", "-bw-capture", "Contact",
                "-bw-cameras", "gameplay,side,HITBOX, side ,root", "-bw-out", "C:\\out", "-bw-qa-save", "D:\\save",
                "-bw-exit-after-seconds", "600", "-bw-perf-json", "p.json", "-bw-memory-snapshot-dir", "snaps", "-bw-flip-frames", "1",
                "-bw-bogus", "-logFile", "x.log",
            });
            Assert.IsTrue(cli.IsScenarioRun);
            Assert.AreEqual("player-vigil-full-kit", cli.Scenario);
            Assert.IsTrue(cli.HasSeed);
            Assert.AreEqual(7u, cli.Seed);
            Assert.AreEqual(CaptureKind.Contact, cli.Capture);
            CollectionAssert.AreEqual(new[] { "gameplay", "side", "hitbox", "root" }, cli.Cameras);
            Assert.AreEqual("C:\\out", cli.OutDir);
            Assert.AreEqual("D:\\save", cli.QaSaveDir);
            Assert.AreEqual(600f, cli.ExitAfterSeconds);
            Assert.AreEqual("p.json", cli.PerfJsonPath);
            Assert.AreEqual("snaps", cli.MemorySnapshotDir);
            Assert.AreEqual(1, cli.FlipFrames);
            CollectionAssert.AreEqual(new[] { "-bw-bogus" }, cli.Unknown);
            Assert.IsTrue(cli.Describe().Contains("scenario=player-vigil-full-kit"));
        }

        [Test]
        public void Defaults_InvalidSeed_AndKinds()
        {
            QaCommandLine none = QaCommandLine.Parse(new[] { "BELLWROUGHT.exe" });
            Assert.IsFalse(none.IsScenarioRun);
            Assert.AreEqual(CaptureKind.None, none.Capture);
            Assert.AreEqual(0, none.Cameras.Length);
            Assert.AreEqual(-1, none.FlipFrames);
            QaCommandLine contact = QaCommandLine.Parse(new[] { "x", "-bw-scenario", "s", "-bw-capture", "contact", "-bw-seed", "notanumber" });
            CollectionAssert.AreEqual(new[] { "gameplay" }, contact.Cameras, "contact without cameras captures the gameplay view");
            Assert.IsFalse(contact.HasSeed);
            Assert.AreEqual(CaptureKind.Perf, QaCommandLine.ParseKind("perf"));
            Assert.AreEqual(CaptureKind.Memory, QaCommandLine.ParseKind("MEMORY"));
            Assert.AreEqual(CaptureKind.None, QaCommandLine.ParseKind("none"));
            Assert.AreEqual(CaptureKind.None, QaCommandLine.ParseKind(null));
            Assert.AreEqual("", QaCommandLine.Parse(null).Scenario, "null args parse as an empty command line");
            Assert.IsFalse(QaCommandLine.Parse(null).IsScenarioRun);
        }
    }

    /// <summary>E26: the 22 named scenarios (spec §26.4) exist, validate, and survive a JSON round trip.</summary>
    [TestFixture]
    [Category("F1")]
    public sealed class ScenarioDefinitionTests
    {
        [Test]
        public void AllNamedScenariosExistAndValidate()
        {
            // spec 26.4 lists 22; player-lab-soak-10min is the Milestone 1 ten-minute session (root, 2026-09-05);
            // morrowfang-contact-{vigil,maul,glaive} are Wave H's (H6) boss-contact captures, one per weapon, added
            // because MASTER_PROMPT 16.10 requires the Golden Boss captured live with all three and every Morrowfang
            // scenario before them ran the player on "idle".
            Assert.AreEqual(26, ScenarioCatalog.Names.Length);
            System.Text.RegularExpressions.Regex kebab = new System.Text.RegularExpressions.Regex("^[a-z0-9]+(-[a-z0-9]+)*$");
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < ScenarioCatalog.Names.Length; i++)
            {
                string name = ScenarioCatalog.Names[i];
                Assert.IsTrue(kebab.IsMatch(name), name + " is kebab-case");
                Assert.IsTrue(seen.Add(name), "duplicate " + name);
                Assert.IsTrue(ScenarioCatalog.IsKnown(name));
                ScenarioDefinition def;
                string problem;
                Assert.IsTrue(ScenarioCatalog.TryGet(name, out def, out problem), name + ": " + problem);
                Assert.AreEqual(name, def.name);
                Assert.IsTrue(ScenarioCatalog.Validate(def, out problem), problem);
                Assert.GreaterOrEqual(def.durationTicks, 0);
                for (int c = 0; c < def.capture.cameras.Length; c++) CollectionAssert.Contains(ScenarioCatalog.AllCameras, def.capture.cameras[c]);
                for (int v = 0; v < def.invariants.Length; v++) Assert.IsNotNull(ScenarioInvariant.Create(def.invariants[v]), name + ": unknown invariant " + def.invariants[v]);
                if (name == "player-lab-soak-10min")
                {
                    // Milestone 1 ten-minute session: the loop script (light every 90 ticks) against the frozen effigy, perf kind.
                    Assert.AreEqual("loop", def.input.file);
                    Assert.AreEqual(36000, def.durationTicks, "ten minutes at 60 Hz");
                    Assert.AreEqual("practice_effigy", def.boss.id);
                    Assert.IsTrue(def.boss.aiFreeze);
                    Assert.AreEqual(5, def.capture.cameras.Length);
                }
                else if (name.StartsWith("morrowfang-contact-"))
                {
                    // The capture 16.10 needs: the player actually attacking a LIVE boss, one scenario per weapon.
                    Assert.AreEqual("bosskit", def.input.file, name + ": the player must attack, not stand still");
                    Assert.AreEqual("morrowfang", def.boss.id);
                    Assert.IsFalse(def.boss.aiFreeze, name + ": a contact gate scored against a frozen boss measures a mannequin");
                    Assert.IsFalse(def.player.invulnerable, name + ": an invulnerable player is not the fight being scored");
                    Assert.IsTrue(def.capture.contactAnalysis);
                    Assert.AreEqual(5, def.capture.cameras.Length);
                    Assert.AreEqual(ScriptedInputSource.BossKitDurationTicks, def.durationTicks);
                    CollectionAssert.DoesNotContain(def.invariants, "NoBranchSwitch",
                        name + ": a player who interrupts the boss makes it switch branches; that is correct behaviour");
                }
                else if (name.StartsWith("player-"))
                {
                    Assert.IsTrue(def.capture.contactAnalysis, name + " runs contact analysis");
                    Assert.AreEqual(5, def.capture.cameras.Length);
                    Assert.AreEqual("practice_effigy", def.boss.id);
                    Assert.IsTrue(def.boss.aiFreeze);
                    // Fix wave 2: the kit no longer starts at the Toll cap. It starts at 0 and EARNS Toll through the
                    // chain so the Toll rules are visible in the capture, then spends it on the Art row
                    // (TimelineInputSource: "the kit starts at Toll 0 and EARNS Toll through the chain").
                    // Seeded, NOT earned. Against a frozen effigy only 34 Toll is earnable in a 34 s capture, so the
                    // Art could never fire. B9 seeds 66 so the earned 34 completes exactly 100 at the Art row; the meter
                    // still climbs on camera and every gain publishes its real source. Do not read a passing Art in this
                    // capture as evidence that the Toll economy reaches 100 in play - it does not yet.
                    Assert.AreEqual(ScenarioCatalog.SeededArtToll, def.player.toll, "the Art row is reachable, with a seeded head start");
                    Assert.AreEqual("fullkit", def.input.file);
                    // Each kit is timed for its own weapon now (per-weapon standoff and approach rows), so the durations
                    // differ between weapons; the catalog derives each from the timeline it will actually play.
                    string weaponToken = name.Substring("player-".Length);
                    weaponToken = weaponToken.Substring(0, weaponToken.IndexOf('-'));
                    WeaponId kitWeapon = ScenarioCatalog.WeaponFromToken(weaponToken);
                    Assert.AreEqual(ScriptedInputSource.FullKitDurationTicks(kitWeapon), def.durationTicks,
                        name + ": the scenario must run for exactly as long as its own weapon's kit");
                }
            }
            Assert.AreEqual(WeaponId.VigilBlade, ScenarioCatalog.WeaponFromToken(ScenarioCatalog.BuiltIn("player-vigil-full-kit").player.weapon));
            Assert.AreEqual(WeaponId.GraveMaul, ScenarioCatalog.WeaponFromToken(ScenarioCatalog.BuiltIn("player-maul-full-kit").player.weapon));
            Assert.AreEqual(WeaponId.ThornGlaive, ScenarioCatalog.WeaponFromToken(ScenarioCatalog.BuiltIn("player-glaive-full-kit").player.weapon));
            Assert.AreEqual(108000, ScenarioCatalog.BuiltIn("memory-30-minute").durationTicks, "30 minutes at 60 Hz");
            Assert.IsNull(ScenarioCatalog.BuiltIn("no-such-scenario"));
            ScenarioDefinition bad;
            string why;
            Assert.IsFalse(ScenarioCatalog.TryGet("no-such-scenario", out bad, out why));
            Assert.IsTrue(why.Contains("unknown scenario"));
        }

        [Test]
        public void JsonRoundTrip_LoadsByPath()
        {
            ScenarioDefinition def = ScenarioCatalog.BuiltIn("player-glaive-full-kit");
            string path = Path.Combine(Path.GetTempPath(), "bellwrought-scenario-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, JsonUtility.ToJson(def, true));
                ScenarioDefinition back;
                string problem;
                Assert.IsTrue(ScenarioCatalog.TryGet(path, out back, out problem), problem);
                Assert.AreEqual(def.name, back.name);
                Assert.AreEqual(def.seed, back.seed);
                Assert.AreEqual(def.durationTicks, back.durationTicks);
                Assert.AreEqual(def.player.weapon, back.player.weapon);
                CollectionAssert.AreEqual(def.invariants, back.invariants);
                CollectionAssert.AreEqual(def.capture.cameras, back.capture.cameras);
                File.WriteAllText(path, "{ not json");
                Assert.IsFalse(ScenarioCatalog.TryGet(path, out back, out problem));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
