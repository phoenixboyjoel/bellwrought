// Bellwrought.Tests.EditMode.Bosses.Morrowfang — Wave D, D-6 second defect. MorrowfangProgress writes MorrowfangIds.BossId
// ("morrowfang") into SaveData.bossesDefeated; the cloister reads that list through WardenTable.Parse, which was ordinal
// and knew only the arena scene id ("Morrowfang"). Every load after a clear logged
//     [Hub] save lists an unknown warden 'morrowfang'; ignored
// and the Warden Door stayed shut unless something else mirrored the id in. A boss owns its id; the door table has to
// recognise it. This test is the only place that can see both sides — Bellwrought.Hub may not reference a per-boss
// assembly, and a per-boss assembly may not reference Hub (SHARED_CONTRACTS §9) — so it pins the agreement.
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangWardenIdTests
    {
        [Test]
        public void WardenTable_RecognisesTheBossIdGameplayActuallyWrites()
        {
            Assert.AreEqual(WardenId.Morrowfang, WardenTable.Parse(MorrowfangIds.BossId),
                "the hub cannot read a clear written by MorrowfangProgress");
            Assert.AreEqual(MorrowfangIds.BossId, WardenTable.SaveIdOf(WardenId.Morrowfang),
                "the warden's save id must be the boss's own id");
        }

        [Test]
        public void WardenTable_StillParsesTheSceneIdOlderSavesCarry()
        {
            Assert.AreEqual(WardenId.Morrowfang, WardenTable.Parse(WardenTable.SceneIdOf(WardenId.Morrowfang)),
                "saves written before D-6 carry the scene id and must keep working");
            Assert.AreEqual("Morrowfang", WardenTable.SceneIdOf(WardenId.Morrowfang), "the scene id is the arena file name and does not move");
            Assert.AreEqual(WardenId.None, WardenTable.Parse("NotAWarden"));
            Assert.AreEqual(WardenId.None, WardenTable.Parse(null));
        }

        [Test]
        public void AClearWrittenByTheEncounterAlone_UnlocksTheDoor()
        {
            // No arena-side mirroring, no hub write: just what MorrowfangProgress puts on disk after a real clear.
            MorrowfangProgress progress = new MorrowfangProgress();
            progress.RecordAttempt(new MorrowfangAttemptResult(true, 2, 180f, 40f, 1, 3, 2, "VigilBlade", "Standard", false));
            SaveData data = SaveService.CreateNew();
            progress.WriteSave(data);
            CollectionAssert.Contains(data.bossesDefeated, MorrowfangIds.BossId);

            GameObject go = new GameObject("HubProgression");
            try
            {
                HubProgressionService hub = go.AddComponent<HubProgressionService>();
                hub.ReadSave(data);
                Assert.IsTrue(hub.IsCleared(WardenId.Morrowfang), "the cloister did not see the clear the encounter recorded");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
