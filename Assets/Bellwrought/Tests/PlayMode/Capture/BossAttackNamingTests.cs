// Bellwrought.Tests.PlayMode.Capture — boss attack names in the contact-analysis document.
//
// The defect: ScenarioRunner.RegisterAttackNames walked the PLAYER's weapon catalog and nothing else, so every boss hit
// row was written with a real attackIdHash and attackId "". Evidence: all 22 hit rows of
// morrowfang-phase1-all-attacks_t01 (Q:\PFS-Media\...\2026-09-20_d545c13_qacapture), which identified every hit the
// hound landed by a bare signed integer, and which left Tools/analyze/contact_analyzer.py's damage rules inert
// (check_damage returns early on `if not hit.get("attackId")`).
//
// The trap these tests exist to hold shut: IBossEncounter.AttackIds looks like the obvious source and is the WRONG one.
// It is the BRANCH list, built for ForceAttack; a multi-step branch runs step ids that never appear in it. Registering
// from it would have named 17 of those 22 rows and looked like a fix -- and the two lists do not even nest: a branch
// id like `rake_bite_delay` is never itself an attack, so AttackIds both misses real ids and supplies unusable ones.
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Capture;
using Bellwrought.Combat;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F2")]
    public sealed class BossAttackNamingTests
    {
        private static readonly CombatantId PlayerId = new CombatantId(1);
        private static readonly CombatantId BossId = new CombatantId(3);
        private static readonly string[] Cameras = { "gameplay", "hitbox", "root" };

        /// <summary>The seven distinct attackIdHash values the 2026-09-20 Morrowfang capture actually wrote, with the id each
        /// one is the FNV-1a of. Three of the seven are steps that are not branch ids.</summary>
        private static readonly string[] HashesObservedInTheCapture =
        {
            MorrowfangIds.BellJawSnap,            //  1627165069, 7 rows
            MorrowfangIds.ForeclawRake,           //   289747687, 6 rows
            MorrowfangIds.ShoulderRush,           //  1987172671, 3 rows
            MorrowfangIds.ChainPounce,            //   -33847052, 1 row
            MorrowfangIds.RakeBiteDelayRake,      //   -79435960, 2 rows — NOT a branch id
            MorrowfangIds.RakeBiteDelayBite,      //  1704279143, 2 rows — NOT a branch id
            MorrowfangIds.CollarTollRingOne,      //   685632145, 1 row  — NOT a branch id (and it is a hazard hit)
        };

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<Object> _assets = new List<Object>();
        private BossAttackBundle _bundle;

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _spawned.Count; i++) if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            _spawned.Clear();
            if (_bundle != null) { BossAttackFactory.Destroy(_bundle); _bundle = null; }
            for (int i = 0; i < _assets.Count; i++) if (_assets[i] != null) Object.DestroyImmediate(_assets[i]);
            _assets.Clear();
        }

        // ---------------------------------------------------------------- the trap

        /// <summary>
        /// The fact that makes IBossEncounter.AttackIds the wrong source: Morrowfang's own data contains step ids that are
        /// not branch ids, and the capture proves the hound hits with them. If this ever becomes an equality the registration
        /// could be simplified back to the branch list without anyone noticing the rows it stopped naming.
        /// </summary>
        [Test]
        public void MorrowfangRunsStepIdsThatAreNotBranchIds()
        {
            BossRuntime runtime = BuildMorrowfangRuntime();
            _bundle = MorrowfangAttackDefinitions.Build(runtime);

            HashSet<string> branchIds = new HashSet<string>();
            for (int i = 0; i < runtime.Branches.Length; i++) branchIds.Add(runtime.Branches[i].Id);
            HashSet<string> stepIds = new HashSet<string>();
            for (int i = 0; i < _bundle.Count; i++) if (_bundle.Steps[i] != null) stepIds.Add(_bundle.Steps[i].Id);

            Assert.IsTrue(stepIds.Count > branchIds.Count,
                "the step table must be richer than the branch list, or the branch list would be a legitimate source");
            // NEITHER list contains the other, which is stronger than "steps are a superset". A multi-step branch
            // contributes step ids that are not branch ids AND a branch id that is never itself an attack.
            foreach (string notABranch in new[] { MorrowfangIds.RakeBiteDelayRake, MorrowfangIds.RakeBiteDelayBite, MorrowfangIds.CollarTollRingOne })
            {
                Assert.IsTrue(stepIds.Contains(notABranch), notABranch + " is a step the hound hits with");
                Assert.IsFalse(branchIds.Contains(notABranch), notABranch + " is NOT in IBossEncounter.AttackIds — that is the trap");
            }
            foreach (string notAStep in new[] { MorrowfangIds.RakeBiteDelay, MorrowfangIds.CollarToll })
            {
                Assert.IsTrue(branchIds.Contains(notAStep), notAStep + " is a branch id");
                Assert.IsFalse(stepIds.Contains(notAStep), notAStep + " is a branch that is never itself an attack, so AttackIds "
                    + "would also register a name nothing can ever hit with");
            }
        }

        // ---------------------------------------------------------------- the fix

        /// <summary>
        /// Every hash the 2026-09-20 capture wrote resolves to its authored id after registration — including the three the
        /// branch list does not contain. This is the row-for-row inverse of the 22 empty attackId fields.
        /// </summary>
        [Test]
        public void RegisterEncounterAttackNames_NamesEveryHashTheMorrowfangCaptureWrote()
        {
            BossRuntime runtime = BuildMorrowfangRuntime();
            _bundle = MorrowfangAttackDefinitions.Build(runtime);
            BossEncounter encounter = NewEncounter();
            encounter.SetAttackTable(_bundle, false);

            AnalysisWriter writer = NewWriter();
            int added = ScenarioRunner.RegisterEncounterAttackNames(writer, encounter);

            Assert.AreEqual(_bundle.Count, added, "one distinct name per step; a hazard shares its step's id and is not counted twice");
            for (int i = 0; i < HashesObservedInTheCapture.Length; i++)
            {
                string id = HashesObservedInTheCapture[i];
                Assert.AreEqual(id, writer.AttackNameOf(AttackIdHash.Of(id)),
                    "hash " + AttackIdHash.Of(id) + " was written " + id + " in the capture and must now resolve to it");
            }
        }

        /// <summary>A null encounter, and one carrying no table at all, are answered with 0 rather than an exception.</summary>
        [Test]
        public void RegisterEncounterAttackNames_IsSilentWhenThereIsNothingToName()
        {
            AnalysisWriter writer = NewWriter();
            Assert.AreEqual(0, ScenarioRunner.RegisterEncounterAttackNames(writer, null));
            Assert.AreEqual(0, ScenarioRunner.RegisterEncounterAttackNames(writer, NewEncounter()),
                "an encounter whose IBossAttackTable has not been installed yet names nothing and says so with 0");
        }

        /// <summary>
        /// The observable defect, end to end: a boss hit serialized through the writer. Before registration the row carries
        /// the hash and an empty id — the exact shape of the 22 rows on Q: — and after it, the step's own id.
        /// </summary>
        [Test]
        public void BossHitRow_CarriesTheStepIdOnlyOnceTheEncounterIsRegistered()
        {
            BossRuntime runtime = BuildMorrowfangRuntime();
            _bundle = MorrowfangAttackDefinitions.Build(runtime);
            BossEncounter encounter = NewEncounter();
            encounter.SetAttackTable(_bundle, false);
            int hash = AttackIdHash.Of(MorrowfangIds.RakeBiteDelayBite);

            Assert.AreEqual("", WriteOneBossHit(hash, null), "the defect: a real hash and no id");
            Assert.AreEqual(MorrowfangIds.RakeBiteDelayBite, WriteOneBossHit(hash, encounter), "the fix, on a step the branch list omits");
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Serializes one boss HitLanded and returns the hitEvents row's attackId.</summary>
        private string WriteOneBossHit(int attackIdHash, IBossEncounter encounter)
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, PlayerId, BossId, "Morrowfang");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            if (encounter != null) ScenarioRunner.RegisterEncounterAttackNames(writer, encounter);

            AttackInstanceId instance = new AttackInstanceId(21ul);
            bus.Publish(new AttackStarted(680L, BossId, attackIdHash, instance, 0f));
            bus.Publish(new HitLanded(687L, instance, BossId, PlayerId, attackIdHash, 15f, 0f, HurtZone.Body, SurfaceFamily.Flesh,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.07f, 0.28f));
            bus.Flush();
            writer.AppendFrame(ledger, 687L, clock, null, null, null, null, null, null);
            string json = writer.ToJson();
            ledger.Dispose();
            return ReadAttackIdOfFirstHit(json);
        }

        /// <summary>Pulls hitEvents[0].attackId out of the document without a JSON parser (the id follows its hash).</summary>
        private static string ReadAttackIdOfFirstHit(string json)
        {
            const string marker = "\"attackIdHash\":";
            int at = json.IndexOf("\"hitEvents\"", System.StringComparison.Ordinal);
            Assert.Greater(at, 0, "the document must contain a hitEvents array");
            int hashAt = json.IndexOf(marker, at, System.StringComparison.Ordinal);
            Assert.Greater(hashAt, 0, "the hit row must carry an attackIdHash");
            const string idMarker = "\"attackId\":\"";
            int idAt = json.IndexOf(idMarker, hashAt, System.StringComparison.Ordinal);
            Assert.Greater(idAt, 0, "the hit row must carry an attackId field even when it is empty");
            int start = idAt + idMarker.Length;
            return json.Substring(start, json.IndexOf('"', start) - start);
        }

        private BossRuntime BuildMorrowfangRuntime()
        {
            List<BranchDefinition> branches;
            PhaseDefinition phaseOne, phaseTwo;
            BossDefinition boss = MorrowfangDataBuilder.BuildInMemory(out branches, out phaseOne, out phaseTwo);
            _assets.Add(boss);
            for (int i = 0; i < branches.Count; i++) _assets.Add(branches[i]);
            _assets.Add(phaseOne);
            _assets.Add(phaseTwo);
            List<string> problems = new List<string>();
            BossRuntime runtime = boss.ToRuntime(problems);
            Assert.IsNotNull(runtime, "the Morrowfang data did not validate:\n" + string.Join("\n", problems));
            return runtime;
        }

        private BossEncounter NewEncounter()
        {
            GameObject go = new GameObject("Morrowfang");
            _spawned.Add(go);
            return go.AddComponent<BossEncounter>();
        }

        private static AnalysisWriter NewWriter()
        {
            return new AnalysisWriter("git:0123456", "QACapture", "6000.3.21f1", "boss-attack-naming", 1u, 1920, 1080, Cameras, "High", "script", "2026-09-21T00:00:00Z");
        }
    }
}
