// Bellwrought.Tests.EditMode.Hub — the §14.3 boss-access rules as a truth table, and the honesty invariants of the six
// Warden Doors. These are the tests that make "faking the five unbuilt doors" fail rather than pass.
using System.Collections.Generic;
using Bellwrought.Core;
using Bellwrought.Hub;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Hub
{
    [TestFixture]
    [Category("F2")]
    [Category("Hub")]
    public sealed class HubProgressionTests
    {
        private static int Mask(params WardenId[] cleared)
        {
            int m = 0;
            for (int i = 0; i < cleared.Length; i++) m = HubProgression.WithCleared(m, cleared[i]);
            return m;
        }

        // ---------------------------------------------------------------- §14.3 truth table

        [Test]
        public void MorrowfangIsAvailableImmediately()
        {
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.Morrowfang, 0), "Morrowfang is available immediately (§14.3)");
        }

        [Test]
        public void NothingElseIsAvailableOnAFreshVessel()
        {
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.DameAvel, 0));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.RootCrownedBehemoth, 0));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.MourningPair, 0));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.CardinalVeyr, 0));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.Odran, 0));
            Assert.AreEqual(1, HubProgression.ClearedCount(HubProgression.UnlockedMask(0)), "exactly one door is unlocked on a fresh vessel");
        }

        [Test]
        public void MorrowfangUnlocksAvelAndBehemoth()
        {
            int m = Mask(WardenId.Morrowfang);
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.DameAvel, m));
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.RootCrownedBehemoth, m));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.MourningPair, m), "the pair needs Avel or the Behemoth, not Morrowfang");
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.CardinalVeyr, m));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.Odran, m));
        }

        [Test]
        public void EitherOfAvelOrBehemothUnlocksTheOtherAndOpensThePair()
        {
            int viaAvel = Mask(WardenId.Morrowfang, WardenId.DameAvel);
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.RootCrownedBehemoth, viaAvel), "Avel unlocks the Behemoth if still locked");
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.MourningPair, viaAvel), "Avel opens Orra/Pell");

            int viaBehemoth = Mask(WardenId.Morrowfang, WardenId.RootCrownedBehemoth);
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.DameAvel, viaBehemoth), "the Behemoth unlocks Avel if still locked");
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.MourningPair, viaBehemoth), "the Behemoth opens Orra/Pell");
        }

        [Test]
        public void ThreeClearsOpenVeyrAndNotBefore()
        {
            int two = Mask(WardenId.Morrowfang, WardenId.DameAvel);
            Assert.AreEqual(2, HubProgression.ClearedCount(two));
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.CardinalVeyr, two), "two clears do not open Veyr");
            int three = Mask(WardenId.Morrowfang, WardenId.DameAvel, WardenId.RootCrownedBehemoth);
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.CardinalVeyr, three), "three total wardens open Cardinal Veyr (§14.3)");
        }

        [Test]
        public void FiveClearsOpenOdranAndNotBefore()
        {
            int four = Mask(WardenId.Morrowfang, WardenId.DameAvel, WardenId.RootCrownedBehemoth, WardenId.MourningPair);
            Assert.IsFalse(HubProgression.IsUnlocked(WardenId.Odran, four), "four clears do not open Odran");
            int five = HubProgression.WithCleared(four, WardenId.CardinalVeyr);
            Assert.AreEqual(5, HubProgression.ClearedCount(five));
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.Odran, five), "the first five open Odran (§14.3)");
        }

        [Test]
        public void ADefeatedWardenStaysAvailableForever()
        {
            // Contrived but legal: a cleared warden must remain replayable even if no rule would open it now.
            int onlyOdran = Mask(WardenId.Odran);
            Assert.IsTrue(HubProgression.IsUnlocked(WardenId.Odran, onlyOdran), "after any boss is defeated once it remains available for replay (§14.3)");
        }

        [Test]
        public void VowTableNeedsAllSix()
        {
            int five = Mask(WardenId.Morrowfang, WardenId.DameAvel, WardenId.RootCrownedBehemoth, WardenId.MourningPair, WardenId.CardinalVeyr);
            Assert.IsFalse(HubProgression.VowTableUnlocked(five));
            Assert.IsTrue(HubProgression.VowTableUnlocked(HubProgression.WithCleared(five, WardenId.Odran)));
        }

        [Test]
        public void BellFragmentsTrackClears()
        {
            Assert.AreEqual(0, HubProgression.BellFragments(0));
            Assert.AreEqual(2, HubProgression.BellFragments(Mask(WardenId.Morrowfang, WardenId.Odran)));
        }

        // ---------------------------------------------------------------- door honesty (§2.5)

        [Test]
        public void AnUnforgedWardenIsNeverOpenUnderAnyProgression()
        {
            // Exhaustive over every subset of the six wardens: nothing a player can do makes an unbuilt fight enterable.
            for (int subset = 0; subset < (1 << WardenTable.Count); subset++)
            {
                int cleared = 0;
                for (int i = 0; i < WardenTable.Count; i++)
                    if ((subset & (1 << i)) != 0) cleared = HubProgression.WithCleared(cleared, WardenTable.At(i).Id);
                for (int i = 0; i < WardenTable.Count; i++)
                {
                    WardenEntry e = WardenTable.At(i);
                    if (e.HasAuthoredFight) continue;
                    // Even claiming the arena is present must not open a door with no fight behind it.
                    WardenDoorState state = HubProgression.DoorState(e.Id, cleared, true);
                    Assert.AreEqual(WardenDoorState.NotForged, state,
                        e.SceneId + " has no authored fight; its door must read NotForged, never " + state + " (subset " + subset + ")");
                }
            }
        }

        [Test]
        public void AForgedWardenWithoutAnArenaSceneIsArenaMissingNotOpen()
        {
            WardenId forged = WardenId.None;
            for (int i = 0; i < WardenTable.Count; i++) if (WardenTable.At(i).HasAuthoredFight) { forged = WardenTable.At(i).Id; break; }
            Assert.AreNotEqual(WardenId.None, forged, "at least one warden must be forged or the vertical slice has no fight");
            Assert.AreEqual(WardenDoorState.ArenaMissing, HubProgression.DoorState(forged, 0, false),
                "a forged, unlocked warden with no arena scene must say the arena is missing, not offer to enter it");
            Assert.AreEqual(WardenDoorState.Open, HubProgression.DoorState(forged, 0, true));
        }

        [Test]
        public void OnlyMorrowfangIsForgedAtThisFencepost()
        {
            // A guard on the honesty of WardenTable itself: when B5's siblings land, this test is the thing that must be
            // updated deliberately rather than the doors quietly starting to claim fights that do not exist.
            Assert.AreEqual(1, WardenTable.ForgedCount(), "exactly one authored fight at this fencepost");
            Assert.IsTrue(WardenTable.Get(WardenId.Morrowfang).HasAuthoredFight);
        }

        [Test]
        public void EveryWardenRowIsWellFormed()
        {
            HashSet<string> ids = new HashSet<string>();
            HashSet<float> angles = new HashSet<float>();
            for (int i = 0; i < WardenTable.Count; i++)
            {
                WardenEntry e = WardenTable.At(i);
                Assert.AreNotEqual(WardenId.None, e.Id);
                Assert.IsFalse(string.IsNullOrEmpty(e.SceneId), "warden " + i + " needs a scene id");
                Assert.IsFalse(string.IsNullOrEmpty(e.DisplayName), "warden " + i + " needs a display name");
                Assert.IsTrue(ids.Add(e.SceneId), "duplicate scene id " + e.SceneId);
                Assert.IsTrue(angles.Add(e.DoorAngleDegrees), "duplicate door angle " + e.DoorAngleDegrees);
                Assert.AreEqual(e.Id, WardenTable.Parse(e.SceneId), "Parse must round-trip " + e.SceneId);
                Assert.AreEqual(ScenePaths.BossFolder + e.SceneId + ".unity", ScenePaths.BossArena(e.SceneId));
                if (e.Id != WardenId.Morrowfang)
                    Assert.IsFalse(string.IsNullOrEmpty(e.UnlockRuleText), e.SceneId + " must print the §14.3 rule that would open it");
            }
            Assert.AreEqual(WardenId.None, WardenTable.Parse("NotAWarden"), "an unknown save id resolves to None instead of throwing");
            Assert.AreEqual(WardenId.None, WardenTable.Parse(null));
        }

        // ---------------------------------------------------------------- return plinth target

        [Test]
        public void NextAvailablePrefersTheLastAttempt()
        {
            int enterable = HubProgression.MaskOf(WardenId.Morrowfang) | HubProgression.MaskOf(WardenId.DameAvel);
            Assert.AreEqual(WardenId.DameAvel, HubProgression.NextAvailable(0, WardenId.DameAvel, enterable), "retry the last boss first");
            Assert.AreEqual(WardenId.Morrowfang, HubProgression.NextAvailable(0, WardenId.None, enterable), "otherwise the first uncleared enterable door");
        }

        [Test]
        public void NextAvailableSkipsClearedWardensButFallsBackToThem()
        {
            int enterable = HubProgression.MaskOf(WardenId.Morrowfang) | HubProgression.MaskOf(WardenId.DameAvel);
            int cleared = Mask(WardenId.Morrowfang);
            Assert.AreEqual(WardenId.DameAvel, HubProgression.NextAvailable(cleared, WardenId.None, enterable), "move on to the next unbeaten warden");
            int onlyMorrowfang = HubProgression.MaskOf(WardenId.Morrowfang);
            Assert.AreEqual(WardenId.Morrowfang, HubProgression.NextAvailable(cleared, WardenId.None, onlyMorrowfang), "with everything cleared, replay is still offered");
        }

        [Test]
        public void NextAvailableIsNoneWhenNothingIsEnterable()
        {
            Assert.AreEqual(WardenId.None, HubProgression.NextAvailable(0, WardenId.Morrowfang, 0),
                "with no arena present the plinth must have no target rather than a target it cannot reach");
        }

        // ---------------------------------------------------------------- save round trip

        [Test]
        public void ProgressionRoundTripsThroughSaveData()
        {
            GameObject go = new GameObject("progression");
            try
            {
                HubProgressionService service = go.AddComponent<HubProgressionService>();
                service.SetClearedMask(Mask(WardenId.Morrowfang, WardenId.RootCrownedBehemoth));
                SaveData data = new SaveData();
                service.WriteSave(data);
                // The written vocabulary is the warden SaveId (the boss's own id), not the arena scene id: one id per
                // warden, the same one gameplay writes. Literals on purpose - this is the on-disk format.
                CollectionAssert.Contains(data.bossesDefeated, "morrowfang");
                CollectionAssert.Contains(data.bossesDefeated, "behemoth");
                Assert.AreEqual(2, data.bossesDefeated.Count, "one id per cleared warden, with no scene-id alias beside it");
                CollectionAssert.Contains(data.doorsUnlocked, "avel", "the derived unlock list is written for inspection");
                CollectionAssert.DoesNotContain(data.doorsUnlocked, "odran");

                GameObject other = new GameObject("progression2");
                try
                {
                    HubProgressionService reloaded = other.AddComponent<HubProgressionService>();
                    reloaded.ReadSave(data);
                    Assert.AreEqual(service.ClearedMask, reloaded.ClearedMask);
                    Assert.IsTrue(reloaded.IsUnlocked(WardenId.MourningPair));
                }
                finally { Object.DestroyImmediate(other); }
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// Wave D, D-6 follow-up. A save written before the hub wrote canonical ids carries the arena scene id.
        /// WardenTable.Parse still reads it, and the next write replaces it with the boss's own id rather than
        /// listing the warden twice - which is also what lets an un-clear remove the clear for good.
        /// </summary>
        [Test]
        public void ALegacySceneIdIsReadThenRewrittenAsTheCanonicalId()
        {
            GameObject go = new GameObject("progression");
            try
            {
                HubProgressionService service = go.AddComponent<HubProgressionService>();
                SaveData data = new SaveData();
                data.bossesDefeated.Add("Morrowfang");                  // as a pre-D-6 vessel.json has it
                service.ReadSave(data);
                Assert.IsTrue(service.IsCleared(WardenId.Morrowfang), "an older save must still read as a clear");

                service.WriteSave(data);
                CollectionAssert.AreEqual(new[] { "morrowfang" }, data.bossesDefeated,
                    "the write migrates the alias instead of listing Morrowfang twice");

                service.SetClearedMask(0);
                service.WriteSave(data);
                CollectionAssert.IsEmpty(data.bossesDefeated,
                    "an un-clear must remove the id, or the next load resurrects the clear from the alias");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AnUnknownWardenInASaveIsIgnoredNotFatal()
        {
            GameObject go = new GameObject("progression");
            try
            {
                HubProgressionService service = go.AddComponent<HubProgressionService>();
                SaveData data = new SaveData();
                data.bossesDefeated.Add("Morrowfang");
                data.bossesDefeated.Add("TheUnfinishedPilgrim"); // a stretch boss from a future build
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("unknown warden"));
                service.ReadSave(data);
                Assert.AreEqual(1, service.ClearedCount);
                Assert.IsTrue(service.IsCleared(WardenId.Morrowfang));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
