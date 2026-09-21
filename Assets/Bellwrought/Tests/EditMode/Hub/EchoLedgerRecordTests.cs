// Bellwrought.Tests.EditMode.Hub — the Echo Ledger read against a record the encounter actually wrote.
//
// The defect this pins is the id-vocabulary mismatch Wave D lane D6 fixed for the Warden Doors, left behind in one
// more place. EchoLedgerStation paged the six wardens and summarised each one by WardenEntry.SceneId — "Morrowfang",
// PascalCase, the arena scene file name. The only writer of SaveData.records is MorrowfangProgress, and it keys every
// BossRecord by MorrowfangIds.BossId — "morrowfang", lowercase, the boss's own id. The ordinal compare in Summarise
// therefore never matched, and the Morrowfang page read "no attempts recorded." however many real fights the vessel
// carried. The door table already held the right column (WardenEntry.SaveId, added by D6); the ledger asked for the
// wrong one.
//
// Like Tests/EditMode/Bosses/Morrowfang/MorrowfangWardenIdTests, this fixture is the only place the agreement can be
// checked from both sides: Bellwrought.Hub may not reference a per-boss assembly and a per-boss assembly may not
// reference Hub (SHARED_CONTRACTS §9), so neither production assembly can see the other's vocabulary. The record is
// written THROUGH MorrowfangProgress and the save service on purpose — a hand-built BossRecord would carry whatever
// id this test chose to type, and would have passed against the bug.
using System;
using System.IO;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class EchoLedgerRecordTests
    {
        private string _saveRoot;
        private GameObject _scene;

        [SetUp]
        public void SetUp()
        {
            _saveRoot = Path.Combine(Path.Combine(Path.GetTempPath(), "bellwrought-tests"), "ledger-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_saveRoot);
            _scene = new GameObject("echo-ledger-test");
        }

        [TearDown]
        public void TearDown()
        {
            if (_scene != null) UnityEngine.Object.DestroyImmediate(_scene);
            try { if (Directory.Exists(_saveRoot)) Directory.Delete(_saveRoot, true); } catch (IOException) { }
        }

        /// <summary>
        /// One finished, non-practice attempt, put on the vessel the only way gameplay puts one there: the encounter's
        /// ISaveParticipant folds it in when the save service collects. No test-authored BossRecord anywhere.
        /// </summary>
        private SaveService VesselWithOneRealAttempt()
        {
            MorrowfangProgress progress = new MorrowfangProgress();
            progress.RecordAttempt(new MorrowfangAttemptResult(
                cleared: true, highestPhaseReached: 2, seconds: 182.5f, damageTaken: 40f, phialsUsed: 1,
                breaks: 3, perfectGuards: 2, weapon: "VigilBlade", difficulty: "Standard", practice: false));

            SaveService save = new SaveService(_saveRoot);
            save.Register(progress);
            Assert.IsTrue(save.Save(), "the vessel did not write: " + save.LastError);
            return save;
        }

        private EchoLedgerStation Ledger(SaveService save)
        {
            GameObject go = new GameObject("EchoLedger");
            go.transform.SetParent(_scene.transform, false);
            EchoLedgerStation ledger = go.AddComponent<EchoLedgerStation>();
            ledger.ConfigureReach(Vector3.zero, CloisterLayout.InteractRadius);
            ledger.Bind(new HubContext { Save = save });
            return ledger;
        }

        /// <summary>Turns the page until the named warden's page is up, so nothing depends on the door-ring order.</summary>
        private static string PageTo(EchoLedgerStation ledger, WardenId id)
        {
            string name = WardenTable.Get(id).DisplayName;
            for (int i = 0; i <= WardenTable.Count; i++)
            {
                if (ledger.StatusLine.Contains(name + ":")) return ledger.StatusLine;
                ledger.Interact();
            }
            Assert.Fail("the ledger never paged to " + name + "; last line: " + ledger.StatusLine);
            return "";
        }

        [Test]
        public void MorrowfangPage_ReportsTheAttemptTheEncounterRecorded()
        {
            SaveService save = VesselWithOneRealAttempt();

            // The record really is on the vessel, under the boss's own id. If this half fails the defect is upstream
            // of the ledger and the rest of the assertions would be measuring the wrong thing.
            Assert.AreEqual(1, save.Working.records.Count, "MorrowfangProgress wrote no BossRecord");
            Assert.AreEqual(MorrowfangIds.BossId, save.Working.records[0].bossId, "the encounter keys its record by the boss's own id");

            string page = PageTo(Ledger(save), WardenId.Morrowfang);

            StringAssert.DoesNotContain("no attempts recorded", page,
                "the ledger keyed its page by the arena scene id and never matched the id gameplay writes");
            StringAssert.Contains("attempts 1", page);
            StringAssert.Contains("clears 1", page);
            StringAssert.Contains("perfect guards 2", page);
        }

        [Test]
        public void AWardenWithNoRecord_StillReportsNoAttempts()
        {
            // Deliberately green before and after the fix: it guards the lazy version of it. Dropping the id filter in
            // Summarise would also make the Morrowfang page report attempts — and would report Morrowfang's attempts on
            // all six pages. Dame Avel has no authored fight, so she can never hold a record.
            string page = PageTo(Ledger(VesselWithOneRealAttempt()), WardenId.DameAvel);
            StringAssert.Contains("no attempts recorded", page);
        }
    }
}
