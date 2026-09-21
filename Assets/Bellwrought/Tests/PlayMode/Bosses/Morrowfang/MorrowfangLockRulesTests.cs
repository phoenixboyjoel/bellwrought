// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — Wave E lane E4, D-024d: LOCK-ON'S RULES, AND WHERE ITS NUMBERS COME FROM.
//
// Verified before the work started: there was no maximum lock distance anywhere in the codebase and no line-of-sight test
// at all. LockState.Tick dropped a lock only when its target stopped being lockable. Under the old camera that was a
// facing aid; under D-024 the lock DRIVES the camera, so an unbounded lock is a camera pointed at a boss through a wall.
//
// These tests live beside the boss data on purpose. The lock's range is not a feel number - it is a statement about this
// fight: the player must be able to lock the thing that charges them from the far end of its own authored band. So the
// first test reads the bands out of the shipping table and fails if the lock range stops covering them, which is the
// failure mode "pick a round number" would have produced silently.
using System.Collections.Generic;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangLockRulesTests
    {
        private EventBus _bus;
        private List<LockChanged> _locks;
        private System.IDisposable _sub;
        private PlanarFakeWorldQuery _world;
        private LockState _lock;
        private DummyTarget _target;

        private static readonly Vector3 PlayerAt = Vector3.zero;

        /// <summary>
        /// EventBus queues and the SimulationDriver flushes it once per tick; these fixtures have no driver, so a
        /// published LockChanged sits in the queue until this is called. Reading <c>_locks</c> without it reads an
        /// empty list and every assertion about a break reason passes or fails for the wrong reason.
        /// </summary>
        private List<LockChanged> Published()
        {
            _bus.Flush();
            return _locks;
        }

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _locks = new List<LockChanged>();
            _sub = _bus.Subscribe<LockChanged>(e => _locks.Add(e));
            _world = new PlanarFakeWorldQuery();
            _lock = new LockState(CombatHarness.SharedCatalog.Player, _bus);
            _lock.SetWorld(_world, PlanarFakeWorldQuery.SolidMask);
            _target = new DummyTarget(new CombatantId(9), _bus) { SimPosition = new Vector3(0f, 0f, 6f) };
            _lock.RegisterTarget(_target);
        }

        [TearDown]
        public void TearDown()
        {
            _sub.Dispose();
            _bus.Dispose();
        }

        /// <summary>
        /// The number's provenance, checked against the data rather than asserted in a comment: every authored Morrowfang
        /// band ends at or inside the lock range. 14 m is Shoulder Rush's and First Toll Frenzy's own maximum, so a lock
        /// range of 10 or 12 would have made the player unable to lock the boss that is winding up to charge them.
        /// </summary>
        [Test]
        public void LockRange_CoversEveryAuthoredEngagementBand()
        {
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            float widest = 0f;
            string widestId = "";
            List<string> beyond = new List<string>();
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].DistanceMax > widest) { widest = rows[i].DistanceMax; widestId = rows[i].BranchId; }
                if (rows[i].DistanceMax > LockState.MaxLockDistanceMetres)
                    beyond.Add(rows[i].BranchId + " reaches " + rows[i].DistanceMax.ToString("0.0") + " m");
            }
            TestContext.Out.WriteLine("EVIDENCE D-024d: widest authored band is " + widestId + " at " + widest.ToString("0.0")
                + " m; lock acquires to " + LockState.MaxLockDistanceMetres.ToString("0.0")
                + " m and breaks at " + LockState.BreakLockDistanceMetres.ToString("0.0") + " m.");
            Assert.IsEmpty(beyond, "the lock cannot reach branches the boss can attack from: " + string.Join(", ", beyond));
            Assert.AreEqual(widest, LockState.MaxLockDistanceMetres, 1e-3f,
                "the lock range should BE the widest authored band, not a round number near it");
        }

        [Test]
        public void ALockCannotBeAcquiredBeyondTheRange()
        {
            _target.SimPosition = new Vector3(0f, 0f, LockState.MaxLockDistanceMetres + 0.5f);
            _lock.Toggle(10, PlayerAt, Vector3.forward);
            Assert.IsFalse(_lock.Locked, "a target past the fight's own reach must not be lockable");

            _target.SimPosition = new Vector3(0f, 0f, LockState.MaxLockDistanceMetres - 0.1f);
            _lock.Toggle(11, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked, "a target at the far end of Shoulder Rush's band must be lockable");
        }

        /// <summary>
        /// A held lock gets hysteresis: it survives past the acquire range so a player standing at the edge of a
        /// gap-closer's band does not watch the lock flicker, and it breaks once the target is properly gone.
        /// </summary>
        [Test]
        public void AHeldLock_SurvivesTheHysteresisThenBreaksWithItsOwnReason()
        {
            _lock.Toggle(10, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked);
            _bus.Flush();
            _locks.Clear();

            _target.SimPosition = new Vector3(0f, 0f, LockState.MaxLockDistanceMetres + 1f);   // past acquire, inside break
            _lock.Tick(11, PlayerAt);
            Assert.IsTrue(_lock.Locked, "the lock must not drop the instant the target passes the acquire range");

            _target.SimPosition = new Vector3(0f, 0f, LockState.BreakLockDistanceMetres + 0.5f);
            _lock.Tick(12, PlayerAt);
            Assert.IsFalse(_lock.Locked, "the lock must break once the target leaves the break range");
            Assert.AreEqual(1, Published().Count);
            Assert.AreEqual(LockChangeReason.OutOfRange, Published()[0].Reason, "the HUD cannot explain a break it is told nothing about");
        }

        [Test]
        public void ALockCannotBeAcquiredThroughAWall()
        {
            _world.AddWall(-3f, 3f, 2.5f, 3.5f);   // across the sight line to a target at 6 m
            _lock.Toggle(10, PlayerAt, Vector3.forward);
            Assert.IsFalse(_lock.Locked, "a target behind ArenaSolid must not be lockable: the camera would frame a wall");

            _world.Clear();
            _lock.Toggle(11, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked, "with the wall gone the same target must lock");
        }

        /// <summary>
        /// DS3's behaviour, and the reason the sight rule is not instantaneous: strafing behind a pillar for a moment is
        /// normal play, and a lock that blinks there is worse than one that holds. The lock survives a brief occlusion
        /// and breaks only after a continuous second without sight.
        /// </summary>
        [Test]
        public void AHeldLock_SurvivesABriefOcclusion_AndBreaksAfterTheGrace()
        {
            _lock.Toggle(0, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked);
            _bus.Flush();
            _locks.Clear();

            int wall = _world.AddWall(-3f, 3f, 2.5f, 3.5f);
            int grace = Sim.TicksFromSeconds(LockState.LoseSightGraceSeconds);
            for (long t = 1; t < grace; t++) _lock.Tick(t, PlayerAt);
            Assert.IsTrue(_lock.Locked, "the lock broke inside the grace window: a pillar you strafe past would blink it");

            _world.Clear();                                  // player steps back into the open before the grace expires
            _lock.Tick(grace, PlayerAt);
            Assert.IsTrue(_lock.Locked, "regaining sight must reset the grace, not leave the lock on a countdown");
            Assert.AreEqual(long.MinValue, _lock.SightLostTick);

            _world.AddWall(-3f, 3f, 2.5f, 3.5f);
            Assert.AreNotEqual(0, wall);
            for (long t = grace + 1; t <= grace + grace + 1; t++) _lock.Tick(t, PlayerAt);
            Assert.IsFalse(_lock.Locked, "a full second with no sight line must break the lock");
            Assert.AreEqual(1, Published().Count);
            Assert.AreEqual(LockChangeReason.LineOfSight, Published()[0].Reason);
        }

        /// <summary>
        /// TARGET SWITCHING HAS NEVER FIRED, and this is what proves it does now.
        ///
        /// `_lastSwitchTick` starts at long.MinValue and is written only on a SUCCESSFUL switch, and the guard was
        /// `tick - _lastSwitchTick &lt; cooldown`. `tick - long.MinValue` overflows to a negative number, so the guard read
        /// "still inside the cooldown" on every call the project has ever made and Switch returned false every time -
        /// wheel, flick, every path - leaving the field at its sentinel forever. The same hazard is commented in
        /// PlayerMotor and BossBrain; this instance was missed. Found by lane E3, fixed here, pinned by this test.
        ///
        /// The cooldown itself is then checked in both directions, because a fix that simply deleted the guard would
        /// also make this test pass while letting a held flick cycle targets every tick.
        /// </summary>
        [Test]
        public void TargetSwitch_FiresAtAll_AndThenRespectsItsCooldown()
        {
            DummyTarget second = new DummyTarget(new CombatantId(10), _bus) { SimPosition = new Vector3(3f, 0f, 5f) };
            _lock.RegisterTarget(second);
            _lock.Toggle(100, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked);
            CombatantId first = _lock.Target.Id;
            _bus.Flush();
            _locks.Clear();

            Assert.IsTrue(_lock.Switch(101, PlayerAt, new Vector3(1f, 0f, 1f)),
                "the very first target switch was refused: the cooldown guard is comparing against its own never-used sentinel");
            Assert.AreNotEqual(first, _lock.Target.Id, "Switch reported success without changing target");
            Assert.AreEqual(1, Published().Count);
            Assert.AreEqual(LockChangeReason.Switch, Published()[0].Reason);

            int cooldown = CombatHarness.SharedCatalog.Player.LockSwitchCooldownTicks;
            Assert.Greater(cooldown, 0, "the baseline has no switch cooldown, so the second half of this test proves nothing");
            Assert.IsFalse(_lock.Switch(101 + cooldown - 1, PlayerAt, Vector3.forward),
                "a second switch inside the cooldown must be refused, or a held flick cycles targets every tick");
            Assert.IsTrue(_lock.Switch(101 + cooldown, PlayerAt, Vector3.forward), "the switch must be available again once the cooldown elapses");
            Assert.AreEqual(first, _lock.Target.Id, "with two targets the second switch returns to the first");
        }

        /// <summary>The rule that already worked, kept working: death and dormancy still end the lock, and say so.</summary>
        [Test]
        public void ALockStillBreaksWhenTheTargetStopsBeingLockable()
        {
            _lock.Toggle(10, PlayerAt, Vector3.forward);
            Assert.IsTrue(_lock.Locked);
            _bus.Flush();
            _locks.Clear();

            _target.IsLockable = false;
            _lock.Tick(11, PlayerAt);
            Assert.IsFalse(_lock.Locked);
            Assert.AreEqual(1, Published().Count);
            Assert.AreEqual(LockChangeReason.TargetInvalid, Published()[0].Reason);
        }

        /// <summary>Soft lock obeys the same two rules, or the unlocked player would still be auto-facing through walls.</summary>
        [Test]
        public void SoftLock_IgnoresWhatHardLockWouldRefuse()
        {
            Assert.IsNotNull(_lock.SoftTarget(10, PlayerAt, Vector3.forward), "the target is 6 m ahead in the open");

            _world.AddWall(-3f, 3f, 2.5f, 3.5f);
            Assert.IsNull(_lock.SoftTarget(11, PlayerAt, Vector3.forward), "soft lock must not reach through ArenaSolid");

            _world.Clear();
            _target.SimPosition = new Vector3(0f, 0f, LockState.MaxLockDistanceMetres + 1f);
            Assert.IsNull(_lock.SoftTarget(12, PlayerAt, Vector3.forward), "soft lock must not reach past the lock range");
        }

        /// <summary>
        /// The fail-open path is deliberate (a fixture with no world keeps its pre-D-024 behaviour) but it must be
        /// visible, or a shipping scene could lose the sight rule silently - which is the D-023 defect pattern.
        /// </summary>
        [Test]
        public void TheSightTestReportsWhetherItIsWiredAtAll()
        {
            Assert.IsTrue(_lock.HasWorldQuery);
            LockState unwired = new LockState(CombatHarness.SharedCatalog.Player, _bus);
            Assert.IsFalse(unwired.HasWorldQuery, "an unwired lock must admit it, not quietly report clear sight as a measurement");
            Assert.IsTrue(unwired.HasSightLine(0, PlayerAt, _target), "unwired must fail OPEN: it must never invent a wall");
        }
    }
}
