// Bellwrought.Tests.EditMode.Bosses.Morrowfang — Wave E lane E4, against the SHIPPING data (the same builder the
// generator writes assets with), not a transcription of it.
//
// D-024e replaced a camera-frame gate with two things the player cannot rotate: an ArenaSolid sight line, and the
// requirement that a branch announce itself on channels that survive the player looking elsewhere. Both are data rules,
// so they are checked here against the authored table rather than against a hand-built pool.
//
// R-040 is checked here too, on the real eleven-branch Phase Two pool, because the freeze was found in a capture of the
// shipping data and a fix proven only against BossTestData's eight-branch stand-in would not be a fix of it.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangGateTests
    {
        private BossDefinition _boss;
        private List<BranchDefinition> _branches;
        private PhaseDefinition _phaseOne;
        private PhaseDefinition _phaseTwo;
        private BossRuntime _runtime;

        [SetUp]
        public void SetUp()
        {
            _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);
            List<string> problems = new List<string>();
            _runtime = _boss.ToRuntime(problems);
            Assert.IsNotNull(_runtime, "BossDefinition.ToRuntime returned null:\n" + string.Join("\n", problems));
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _branches.Count; i++) Object.DestroyImmediate(_branches[i]);
            Object.DestroyImmediate(_phaseOne);
            Object.DestroyImmediate(_phaseTwo);
            Object.DestroyImmediate(_boss);
        }

        /// <summary>
        /// Every branch this boss can run requires an unobstructed sight line. That is the geometric half of the
        /// fairness rule the camera gate used to carry, and unlike the camera gate the player cannot turn it off.
        /// </summary>
        [Test]
        public void EveryBranch_RequiresALineOfSight()
        {
            List<string> without = new List<string>();
            for (int i = 0; i < _runtime.Branches.Length; i++)
                if (!_runtime.Branches[i].RequiresLineOfSight) without.Add(_runtime.Branches[i].Id);
            Assert.IsEmpty(without, "these branches would commit through a wall: " + string.Join(", ", without));
        }

        /// <summary>
        /// The other half, and the one that actually answers "is this still fair when the player is not looking?": every
        /// branch carries a cue id, and every branch's FIRST step - the one the tell announces - carries an audio cue.
        /// Under the fixed camera the boss was simply forbidden to attack off-frame, so a purely visual tell was
        /// survivable; under a free orbit the audio and floor channels are the tell for a player facing elsewhere.
        /// </summary>
        [Test]
        public void EveryBranch_AnnouncesItselfOnAChannelThePlayerCannotTurnAway()
        {
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            List<string> silent = new List<string>();
            for (int i = 0; i < rows.Length; i++)
            {
                MorrowfangBranch row = rows[i];
                if (string.IsNullOrEmpty(row.CueId)) silent.Add(row.BranchId + " (no branch cue)");
                if (row.Steps == null || row.Steps.Length == 0) { silent.Add(row.BranchId + " (no steps)"); continue; }
                if (string.IsNullOrEmpty(row.Steps[0].AudioCueId)) silent.Add(row.BranchId + " (step 0 has no audio cue)");
            }
            Assert.IsEmpty(silent, "a branch whose only tell is on screen is unfair under D-024's free camera: " + string.Join(", ", silent));
        }

        /// <summary>
        /// THE TEST THAT NEARLY DID NOT EXIST, AND THE FINDING IT PINS.
        ///
        /// Every other fixture in this file builds the boss in memory through `MorrowfangDataBuilder`, which is the right
        /// default - it is what the generator writes. But the GAME loads the `.asset` files, and those are serialized: a
        /// field's default only applies to instances created after it changed. When `requiresBossInSafeFrame` was deleted
        /// and `requiresLineOfSight` flipped to default true, all eleven shipping assets still carried
        /// `requiresLineOfSight: 0` and a dead `requiresBossInSafeFrame: 1`. The in-memory tests would have passed with
        /// the new gate ON while the actual fight ran with it OFF - which is precisely the dead-gate pattern D-023 found
        /// twice. The assets were corrected, and this test reads the ones on disk so the drift cannot come back quietly.
        /// </summary>
        [Test]
        public void TheAssetsTheGameLoads_CarryTheGateTheBuilderWrites()
        {
            const string dir = "Assets/Bellwrought/Data/Bosses/Morrowfang/Branches";
            Assert.IsTrue(Directory.Exists(dir), "the authored branch assets are missing from " + dir);
            string[] guids = AssetDatabase.FindAssets("t:BranchDefinition", new[] { dir });
            Assert.AreEqual(MorrowfangAttackTable.All.Length, guids.Length,
                "the authored table has " + MorrowfangAttackTable.All.Length + " branches but " + guids.Length + " assets exist");

            List<string> problems = new List<string>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                BranchDefinition d = AssetDatabase.LoadAssetAtPath<BranchDefinition>(path);
                Assert.IsNotNull(d, path + " did not load as a BranchDefinition");
                if (!d.requiresLineOfSight) problems.Add(Path.GetFileName(path) + ": requiresLineOfSight is false on disk, so the shipping fight has no gate");
                d.Validate(problems);
            }
            Assert.IsEmpty(problems, "the assets the game loads do not satisfy the rules the builder writes:" + System.Environment.NewLine + string.Join(System.Environment.NewLine, problems));
        }

        /// <summary>The loader agrees: a branch with no cue cannot be built at all, so this cannot regress silently.</summary>
        [Test]
        public void ABranchWithNoCue_FailsValidation()
        {
            BranchDefinition d = MorrowfangDataBuilder.CreateBranch(MorrowfangAttackTable.Find(MorrowfangIds.ForeclawRake));
            try
            {
                List<string> ok = new List<string>();
                d.Validate(ok);
                Assert.IsEmpty(ok, "the authored branch should validate before the cue is removed:\n" + string.Join("\n", ok));

                d.cueId = "";
                List<string> problems = new List<string>();
                d.Validate(problems);
                Assert.IsNotEmpty(problems, "a branch with no cue id must not load: its tell would exist only on screen");
            }
            finally
            {
                Object.DestroyImmediate(d);
            }
        }

        /// <summary>
        /// R-040 on the shipping Phase Two pool. The arcs park the hound at ArcRadiusMetres = 3.50 m; at that distance
        /// every other branch rejects (broken_toll on its own 3.5 m bound, by float epsilon) and both arcs reject on
        /// NoConsecutive. The brain must name a distance it is not already standing at, and the motor must reach a
        /// distance where the boss can act again - without any authored band moving.
        /// </summary>
        [Test]
        public void PhaseTwo_DoesNotFreezeAtTheArcRadius()
        {
            PhaseRuntime phaseTwo = _runtime.Phases[1];
            BranchRuntime[] branches = _runtime.Branches;
            BrainTuning t = _runtime.Tuning;
            float[] weights = new float[branches.Length];
            RejectReason[] rejects = new RejectReason[branches.Length];
            int arcIndex = _runtime.FindBranchIndex(MorrowfangIds.ChainReversal);
            Assert.GreaterOrEqual(arcIndex, 0);

            // The freeze distance is not a number this test chose: it is the arc's own authored parking radius, read
            // back out of the shipping table so a re-authored arc re-points the fixture instead of stranding it.
            float arcRadius = ArcRadiusOf(MorrowfangIds.ChainReversal);
            Assert.Greater(arcRadius, 0f, "the arc no longer authors a radius; R-040's fixture must be re-derived");
            float parked = arcRadius - 2e-7f;
            Vector3 player = new Vector3(0f, 0f, parked);
            BossMotor motor = new BossMotor(_runtime, Vector3.zero, 0f);

            // 1. the freeze is real at tick 0: nothing is selectable.
            SelectionSnapshot.Builder first = Snapshot(9000, parked, player, branches, arcIndex);
            SelectionSnapshot s0 = first.ToSnapshot();
            SelectionResult r0 = BossBrain.Select(in s0, phaseTwo, branches, new BranchPool(branches.Length), in t, new XorShift128(23u), weights, rejects);
            Assert.IsFalse(r0.HasBranch, "the shipping Phase Two pool is selectable at 3.50 m after an arc, so this fixture no longer reproduces R-040 "
                + "- re-derive it from the brain's verdicts before deleting the test");
            Assert.Greater(r0.RepositionDistanceMetres, 0f, "the brain handed the motor no distance: it is back to the phase default");
            Assert.Greater(Mathf.Abs(r0.RepositionDistanceMetres - parked), 0.1f, "the target distance is where the boss already stands");

            // 2. and it escapes, in the real motor, inside two seconds.
            int escapedAt = -1;
            for (int tick = 0; tick < 120 && escapedAt < 0; tick++)
            {
                float d = (player - motor.Position).magnitude;
                SelectionSnapshot.Builder b = Snapshot(9000 + tick, d, player, branches, arcIndex);
                SelectionSnapshot s = b.ToSnapshot();
                SelectionResult r = BossBrain.Select(in s, phaseTwo, branches, new BranchPool(branches.Length), in t, new XorShift128(23u), weights, rejects);
                if (r.HasBranch) { escapedAt = tick; break; }
                motor.SetGoal(r.Reposition, Vector3.zero, r.RepositionDistanceMetres);
                motor.TickReposition(player, true);
            }
            Assert.GreaterOrEqual(escapedAt, 0, "the hound is still frozen at " + (player - motor.Position).magnitude.ToString("0.000") + " m after 2 s");
            TestContext.Out.WriteLine("EVIDENCE R-040: shipping Phase Two pool, boss parked at " + parked.ToString("0.0000")
                + " m after an arc. Brain asks for " + r0.RepositionDistanceMetres.ToString("0.000") + " m (" + r0.Reposition
                + "); the boss can attack again after " + escapedAt + " ticks (" + (escapedAt / 60f).ToString("0.00") + " s) at "
                + (player - motor.Position).magnitude.ToString("0.000") + " m. No authored band changed.");
        }

        /// <summary>The radius the arc parks the hound at, from the authored table (R-040's 3.50 m).</summary>
        private static float ArcRadiusOf(string branchId)
        {
            MorrowfangBranch row = MorrowfangAttackTable.Find(branchId);
            if (row == null || row.Steps == null) return 0f;
            for (int i = 0; i < row.Steps.Length; i++)
            {
                MorrowfangStep step = row.Steps[i];
                if (step.Motion != null && step.Motion.ArcRadiusMetres > 0f) return step.Motion.ArcRadiusMetres;
            }
            return 0f;
        }

        private static SelectionSnapshot.Builder Snapshot(long tick, float distance, Vector3 player, BranchRuntime[] branches, int lastBranch)
        {
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
            b.Distance = distance;
            b.PlayerPosition = player;
            b.BossHealth = MorrowfangTuning.PhaseTwoEntryHealth;
            b.BossHealthFraction = MorrowfangTuning.PhaseTwoEntryHealth / MorrowfangTuning.MaxHealth;
            b.LastBranchIndex = lastBranch;
            b.PrevBranchIndex = lastBranch;
            b.LastGroupHash = branches[lastBranch].GroupHash;
            return b;
        }
    }
}
