// Bellwrought.Tests.EditMode.Bosses — an AttackInstanceId names ONE activation, never an attack definition and never a
// slot in the fight's cycle. Wave G defect, found in the 2026-09-20 morrowfang-phase1-all-attacks capture: 22 boss hits
// carried only 7 distinct ids, because BossStateMachine.Reset zeroed the instance sequence and every in-place retry
// (ArenaSceneRoot.RetryNow → MorrowfangArenaRoot.RetryAttempt → BossEncounter.ResetEncounter → Reset) re-minted the ids
// from 1. The same id came back attached to a different attack on every attempt. PlayerStateMachine's own sequence has
// never been reset, which is why only boss hits raised DOUBLE_HIT.
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using NUnit.Framework;

namespace Bellwrought.Tests.EditMode.Bosses
{
    [TestFixture]
    [Category("F2")]
    [Category("Boss")]
    public sealed class BossAttackInstanceIdTests
    {
        /// <summary>Distance at which Bell-Jaw Snap (band 0 – 2.6 m) is eligible.</summary>
        private const float MeleeDistance = 2.0f;

        /// <summary>
        /// Force one branch and drive until its active window has opened and the branch has been released at Recover exit.
        /// Returns the instance the machine minted for that activation.
        /// </summary>
        private static AttackInstanceId RunForcedBranch(BossTestData.Rig rig, int branchIndex, ref long tick)
        {
            BossStateMachine m = rig.Machine;
            m.ForceNext(branchIndex, false);
            AttackInstanceId minted = AttackInstanceId.None;
            long deadline = tick + 3000;
            while (tick < deadline)
            {
                m.Tick(rig.Snapshot(tick, MeleeDistance));
                tick++;
                if (m.StepActive && minted.IsNone) minted = m.ActiveInstance;
                if (!minted.IsNone && !m.CurrentBranch.IsValid) break;
            }
            Assert.IsFalse(minted.IsNone, "branch " + branchIndex + " never opened an active window");
            return minted;
        }

        /// <summary>Drive freely and append every activation: a new instance id while the step is active IS a new activation.</summary>
        private static void Drive(BossTestData.Rig rig, int ticks, ref long tick, List<AttackInstanceId> into)
        {
            BossStateMachine m = rig.Machine;
            AttackInstanceId last = AttackInstanceId.None;
            for (int i = 0; i < ticks; i++)
            {
                m.Tick(rig.Snapshot(tick, MeleeDistance));
                tick++;
                if (m.StepActive && m.ActiveInstance != last)
                {
                    last = m.ActiveInstance;
                    into.Add(last);
                }
            }
        }

        /// <summary>The literal defect: the boss runs the same attack twice, either side of a retry, and must mint two ids.</summary>
        [Test]
        public void SameAttackRunTwiceAcrossARetry_MintsTwoDistinctInstances()
        {
            BossTestData.Rig rig = new BossTestData.Rig(seed: 77u);
            BossStateMachine m = rig.Machine;
            long tick = 0;
            m.Begin(tick);

            AttackInstanceId first = RunForcedBranch(rig, BossTestData.Snap, ref tick);

            // Retry in place: no scene reload, so the machine — and its id sequence — survives the reset.
            m.Reset(77u, tick);
            m.Begin(tick);
            AttackInstanceId second = RunForcedBranch(rig, BossTestData.Snap, ref tick);

            Assert.AreEqual(rig.Id, first.Owner, "an instance carries its owner in the high word");
            Assert.AreEqual(rig.Id, second.Owner);
            Assert.AreNotEqual(first, second,
                "the same attack run twice is two activations, so two instance ids (got " + first + " twice)");
            Assert.Greater(second.Sequence, first.Sequence, "the sequence only ever moves forward");
        }

        /// <summary>
        /// The capture's shape: four attempts of roughly 15 s, a retry between each. No id may come back — a repeated
        /// (instance, target) pair is exactly what Capture's OneHitPerInstance reports as DOUBLE_HIT, and every boss hit
        /// in that capture went to the one target, player/body.
        /// </summary>
        [Test]
        public void InstanceIdsAreNeverReused_AcrossFourRetries()
        {
            BossTestData.Rig rig = new BossTestData.Rig(seed: 5u);
            long tick = 0;
            List<AttackInstanceId> seen = new List<AttackInstanceId>();
            for (int attempt = 0; attempt < 4; attempt++)
            {
                rig.Machine.Begin(tick);
                Drive(rig, 900, ref tick, seen);
                rig.Machine.Reset(5u, tick);
            }

            Assert.Greater(seen.Count, 8, "four 15 s attempts produce several activations each");
            HashSet<ulong> distinct = new HashSet<ulong>();
            for (int i = 0; i < seen.Count; i++)
            {
                Assert.IsTrue(distinct.Add(seen[i].Value),
                    seen[i] + " was minted a second time at activation " + i + " of " + seen.Count);
            }
        }
    }
}
