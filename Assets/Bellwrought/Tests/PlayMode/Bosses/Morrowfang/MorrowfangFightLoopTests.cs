// Bellwrought.Tests.PlayMode.Bosses.Morrowfang — the fight loop, on the real runtime objects: a real SimulationDriver, a
// real BossEncounter over the generated data, the real MorrowfangDriver, and a scripted player observable that moves.
//
// These tests answer the questions a data test cannot: does the fight actually run, does the branch stay frozen while the
// player thrashes, does the phase floor hold, does every authored attack come out when it is forced, does a clear reach
// the save. The clock is advanced by hand (SimulationDriver.Advance) so a test is deterministic and does not wait on
// frames it does not control.
using System.Collections;
using System.Collections.Generic;
using Bellwrought.Bosses;
using Bellwrought.Bosses.Morrowfang;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses.Morrowfang
{
    /// <summary>Scripted player: committed state only, exactly what BossPerception is allowed to see.</summary>
    internal sealed class FakePlayer : IPlayerObservable
    {
        public Vector3 Position = new Vector3(0f, 0f, -3f);
        public PlayerCommittedState Committed = PlayerCommittedState.Idle;
        public long EnteredTick;

        public CombatantId Id => new CombatantId(1);
        public Vector3 SimPosition => Position;
        public Vector3 Forward => Vector3.forward;
        public Vector3 Velocity => Vector3.zero;
        public PlayerCommittedState State => Committed;
        public long StateEnteredTick => EnteredTick;
        public bool GuardActive => false;
        public bool IsInIFrames => false;
        public int GuardStreak4s => 0;
        public float RetreatDistanceLast1_5s => 0f;
        public int RecentActionCount => 0;
        public RecentAction GetRecentAction(int index) => default;
    }

    [TestFixture]
    [Category("F2")]
    [Category("Morrowfang")]
    public sealed class MorrowfangFightLoopTests
    {
        private GameObject _driverGo;
        private SimulationDriver _driver;
        private GameObject _bossGo;
        private BossEncounter _encounter;
        private MorrowfangDriver _bossDriver;
        private BossDefinition _boss;
        private List<BranchDefinition> _branches;
        private PhaseDefinition _phaseOne;
        private PhaseDefinition _phaseTwo;
        private FakePlayer _player;

        [SetUp]
        public void SetUp()
        {
            _driverGo = new GameObject("SimulationDriver");
            _driver = _driverGo.AddComponent<SimulationDriver>();

            _boss = MorrowfangDataBuilder.BuildInMemory(out _branches, out _phaseOne, out _phaseTwo);

            // The encounter is only worth driving if the shipping data actually converts; a null runtime would otherwise
            // surface as nine unrelated behavioural failures. (This used to be an Assert.Ignore around the boss-id
            // blocker in BossDefinition.Validate; root fixed it with IdRules.IsValidToken, so it is a hard assert now.)
            List<string> problems = new List<string>();
            Assert.IsNotNull(_boss.ToRuntime(problems), "the Morrowfang data did not validate:\n" + string.Join("\n", problems));

            _bossGo = new GameObject("Morrowfang");
            _bossGo.transform.position = Vector3.zero;
            _encounter = _bossGo.AddComponent<BossEncounter>();
            _encounter.SetDefinition(_boss, MorrowfangIds.CombatantId);
            _bossDriver = _bossGo.AddComponent<MorrowfangDriver>();
            _bossDriver.SetEncounter(_encounter);

            _player = new FakePlayer();
            _encounter.Bind(_driver);
            _bossDriver.Bind(_driver);
            _encounter.SetPlayer(_player);
        }

        [TearDown]
        public void TearDown()
        {
            if (_bossGo != null) Object.DestroyImmediate(_bossGo);
            if (_driverGo != null) Object.DestroyImmediate(_driverGo);
            for (int i = 0; i < _branches.Count; i++) Object.DestroyImmediate(_branches[i]);
            Object.DestroyImmediate(_phaseOne);
            Object.DestroyImmediate(_phaseTwo);
            Object.DestroyImmediate(_boss);
        }

        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) _driver.Advance(Sim.FixedDelta, _driver.Clock.Tick * Sim.FixedDeltaD);
        }

        // ---------------------------------------------------------------- the loop

        [UnityTest]
        public IEnumerator Fight_RunsTheWholeLifecycleAndSelectsSeveralAttacks()
        {
            Assert.AreEqual(BossState.Dormant, _encounter.State, "the boss fights before the player has crossed the threshold");
            _encounter.Begin();
            Step(2);
            Assert.AreEqual(BossState.Intro, _encounter.State);

            HashSet<BossState> seen = new HashSet<BossState>();
            HashSet<int> branches = new HashSet<int>();
            for (int i = 0; i < 60 * 90; i++)
            {
                // a player who circles and closes, so several distance bands are reachable
                float t = i * Sim.FixedDelta;
                float radius = 3.0f + 4.0f * Mathf.Abs(Mathf.Sin(t * 0.21f));
                _player.Position = new Vector3(Mathf.Sin(t * 0.55f) * radius, 0f, Mathf.Cos(t * 0.55f) * radius);
                Step(1);
                seen.Add(_encounter.State);
                if (_encounter.Machine.CurrentBranch.IsValid) branches.Add(_encounter.Machine.CurrentBranch.BranchIndex);
            }

            Assert.IsTrue(seen.Contains(BossState.Acquire), "the boss never acquired");
            Assert.IsTrue(seen.Contains(BossState.Telegraph), "the boss never telegraphed an attack");
            Assert.IsTrue(seen.Contains(BossState.Attack), "no attack ever became active");
            Assert.IsTrue(seen.Contains(BossState.Recover), "no attack ever recovered");
            Assert.GreaterOrEqual(branches.Count, 4, "90 seconds of fighting produced only " + branches.Count + " distinct attacks; the pool is not being used");
            yield return null;
        }

        /// <summary>
        /// §15.4 / A4 §3.2: the branch is chosen before the tell and cannot change afterwards. The player thrashes across
        /// the arena during the telegraph; the frozen branch must be the same object at Recover as it was at the tell.
        /// </summary>
        [UnityTest]
        public IEnumerator Branch_StaysFrozenWhileThePlayerThrashes()
        {
            _encounter.Begin();
            Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);

            int guard = 0;
            while (!_encounter.Machine.CurrentBranch.IsValid && guard++ < 60 * 30)
            {
                _player.Position = new Vector3(0f, 0f, -2.0f);
                Step(1);
            }
            Assert.IsTrue(_encounter.Machine.CurrentBranch.IsValid, "no branch was ever selected");

            BranchInstance frozen = _encounter.Machine.CurrentBranch;
            for (int i = 0; i < 60 * 6 && _encounter.Machine.CurrentBranch.IsValid; i++)
            {
                float t = i * Sim.FixedDelta;
                _player.Position = new Vector3(Mathf.Sin(t * 9f) * 9f, 0f, Mathf.Cos(t * 11f) * 9f);
                _player.Committed = i % 7 == 0 ? PlayerCommittedState.Dodging : PlayerCommittedState.Moving;
                _player.EnteredTick = _driver.Clock.Tick;
                Step(1);
                if (_encounter.Machine.CurrentBranch.IsValid)
                    Assert.AreEqual(frozen.BranchIndex, _encounter.Machine.CurrentBranch.BranchIndex, "the live branch was replaced mid-attack");
            }
            yield return null;
        }

        /// <summary>
        /// §15.12 / A4 §13.2: every attack in both pools can be forced deterministically, and comes out.
        ///
        /// "Deterministically" is load-bearing, and the first version of this test was not. It let the boss fight
        /// autonomously through the pre-roll and then placed the player at a world-space point as if the boss were still
        /// at the origin — by then the boss had repositioned metres away, so a row meant to stand at 10.0 m actually stood
        /// at 2.07 m and the forced branch was legitimately out of band. It also left the previous row's cooldown and
        /// anti-repeat state on the machine, and a force never clears them (BossStateMachine.Decide short-circuits on the
        /// forced index, so LastBranchIndex can never change while one is pending). This is the Practice path
        /// (IPracticeScenario.SuppressAutonomy), so it drives it: autonomy off, the player placed relative to the boss's
        /// own pose. Every hard safety filter the forced path actually owes — band, angle, runway, frame, token,
        /// projectile budget — is still enforced by BossBrain.CheckForced; only the pacing rules that a force is allowed
        /// to defer are taken out of the way. Live-fight variety is proved by Fight_RunsTheWholeLifecycle instead.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryAuthoredAttackIsForceable()
        {
            List<string> missing = new List<string>();
            MorrowfangBranch[] rows = MorrowfangAttackTable.All;
            for (int i = 0; i < rows.Length; i++)
            {
                MorrowfangBranch row = rows[i];
                _encounter.ResetEncounter(1234u + (uint)i);
                _encounter.SuppressAutonomy(true);
                _encounter.SetPhase(row.Phase, false);
                _encounter.Begin();
                Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);

                // stand inside the branch's own selection band, measured from where the boss actually is and facing
                float distance = Mathf.Clamp(0.5f * (row.DistanceMin + row.DistanceMax), row.DistanceMin + 0.1f, row.DistanceMax - 0.1f);
                _player.Position = _encounter.Motor.Position + _encounter.Motor.Forward * distance;
                _player.Committed = PlayerCommittedState.Idle;
                Step(4);

                _encounter.ForceAttack(row.BranchId);
                bool telegraphed = false, active = false;
                int budget = Sim.TicksFromSeconds(row.TotalSeconds + 2.5f);
                for (int k = 0; k < budget; k++)
                {
                    Step(1);
                    if (_encounter.Machine.CurrentBranch.IsValid && _encounter.Runtime.Branches[_encounter.Machine.CurrentBranch.BranchIndex].Id == row.BranchId)
                    {
                        telegraphed = true;
                        if (_encounter.Machine.StepActive) { active = true; break; }
                    }
                }
                if (!telegraphed) missing.Add(row.BranchId + ": never telegraphed");
                else if (!active) missing.Add(row.BranchId + ": telegraphed but no active window opened");
            }
            _encounter.SuppressAutonomy(false);
            Assert.IsEmpty(missing, string.Join("\n", missing));
            yield return null;
        }

        // ---------------------------------------------------------------- phases

        /// <summary>
        /// §15.8 / A4 §2.4: health clamps at the phase floor, the transition plays exactly once, the player is not damaged
        /// by it, and control returns before the next tell.
        /// </summary>
        [UnityTest]
        public IEnumerator PhaseTransition_FloorsHealthAndPlaysExactlyOnce()
        {
            int started = 0, ended = 0;
            System.IDisposable a = _driver.Events.Subscribe<PhaseTransitionStarted>(e => started++);
            System.IDisposable b = _driver.Events.Subscribe<PhaseTransitionEnded>(e => ended++);
            try
            {
                _encounter.Begin();
                Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);
                _player.Position = new Vector3(0f, 0f, -3f);

                // overkill in one blow: the floor must absorb it, not let it through (A4 §2.4 overflow discard)
                Damage(900f);
                Assert.AreEqual(MorrowfangTuning.PhaseTwoEntryHealth, _encounter.Health.Health, 1e-3f, "damage crossed the phase floor");
                Assert.IsTrue(_encounter.Health.ThresholdLocked, "the boss kept taking damage at the floor");

                for (int i = 0; i < 60 * 20 && _encounter.Phase < 2; i++) Step(1);
                Assert.AreEqual(2, _encounter.Phase, "the boss never entered Phase Two");
                Assert.AreEqual(1, started, "PhaseTransitionStarted fired " + started + " times");
                Assert.AreEqual(1, ended, "PhaseTransitionEnded fired " + ended + " times");
                Assert.AreEqual(MorrowfangTuning.PhaseTwoEntryHealth, _encounter.Health.Health, 1e-3f, "Phase Two did not start at the floor health");

                // the transition is inside §15.8's 2-7 s and §16.6's under-six-seconds first view
                Assert.LessOrEqual(MorrowfangTuning.TransitionFirstViewSeconds, 6f);
                Assert.GreaterOrEqual(MorrowfangTuning.TransitionFirstViewSeconds, 2f);

                // Phase Two must be able to attack after the transition, and its own branches must be reachable.
                HashSet<string> phaseTwoIds = new HashSet<string>();
                for (int i = 0; i < 60 * 60; i++)
                {
                    float t = i * Sim.FixedDelta;
                    _player.Position = new Vector3(Mathf.Sin(t * 0.5f) * 5f, 0f, Mathf.Cos(t * 0.5f) * 5f);
                    Step(1);
                    if (_encounter.Machine.CurrentBranch.IsValid) phaseTwoIds.Add(_encounter.Runtime.Branches[_encounter.Machine.CurrentBranch.BranchIndex].Id);
                }
                Assert.IsFalse(phaseTwoIds.Contains(MorrowfangIds.CollarToll), "Collar Toll is still selectable in Phase Two; Broken Toll replaces it (§16.7)");
                Assert.Greater(phaseTwoIds.Count, 2, "Phase Two produced only " + phaseTwoIds.Count + " attacks in a minute");
            }
            finally
            {
                a.Dispose();
                b.Dispose();
            }
            yield return null;
        }

        /// <summary>A4 §2.4: death only at a zero floor, and exactly one death, ending at EncounterComplete.</summary>
        [UnityTest]
        public IEnumerator Death_HappensOnceAndOnlyInTheLastPhase()
        {
            int deaths = 0;
            System.IDisposable sub = _driver.Events.Subscribe<BossStateChanged>(e => { if (e.To == BossState.Death) deaths++; });
            try
            {
                _encounter.Begin();
                Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);

                Damage(2000f);
                Assert.IsFalse(_encounter.Health.IsDead, "the boss died in Phase One, above a non-zero floor");
                for (int i = 0; i < 60 * 20 && _encounter.Phase < 2; i++) Step(1);
                Assert.AreEqual(2, _encounter.Phase);

                Damage(2000f);
                MarkDead();
                for (int i = 0; i < 60 * 10 && _encounter.State != BossState.EncounterComplete; i++) Step(1);
                Assert.AreEqual(BossState.EncounterComplete, _encounter.State, "the boss never finished dying");
                Assert.AreEqual(1, deaths, "Death fired " + deaths + " times");
            }
            finally
            {
                sub.Dispose();
            }
            yield return null;
        }

        // ---------------------------------------------------------------- tracking, in the real motor

        /// <summary>
        /// §15.5 / §16.5, end to end: force a Chain Pounce, let it lock, then teleport the player. The landing has to be
        /// where the player WAS at the lock tick, not where they are now. This is the test that would catch homing.
        ///
        /// ForceAGapCloser: these two run with autonomy suppressed, the Practice path ForceAttack belongs to. A forced
        /// branch that is out of band sends the machine to RepositionGoal.Approach (BossStateMachine.Decide), which closes
        /// to BossMotor.PreferredBandMax = 4.0 m and never backs off — so against a stationary player a forced GAP-CLOSER
        /// (Chain Pounce needs 4.5-11 m) walks itself permanently out of its own band and can never come out. That is a
        /// real framework gap, recorded in the C2 report: the reposition after a rejected force should aim at the FORCED
        /// branch's band, not at the boss's generic preferred band. Suppressing autonomy stops the boss repositioning at
        /// all, which is what Practice does, and keeps these two tests about tracking and slide rather than about pacing.
        /// </summary>
        [UnityTest]
        public IEnumerator Pounce_LandsWhereThePlayerWasAtTheLockTick()
        {
            _encounter.ResetEncounter(4242u);
            _encounter.SuppressAutonomy(true);   // see ForceAGapCloser below
            _encounter.Begin();
            Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);

            Vector3 lockPosition = new Vector3(0f, 0f, 7f);
            _player.Position = lockPosition;
            Step(6);
            _encounter.ForceAttack(MorrowfangIds.ChainPounce);

            bool frozen = false;
            for (int i = 0; i < 60 * 6; i++)
            {
                Step(1);
                if (!frozen && _bossDriver.TargetFrozen && _bossDriver.ActiveBranchId == MorrowfangIds.ChainPounce)
                {
                    frozen = true;
                    // the player sprints six metres sideways AFTER the lock; nothing may follow them
                    _player.Position = new Vector3(9f, 0f, 2f);
                }
                if (frozen && _encounter.State == BossState.Recover) break;
            }
            Assert.IsTrue(frozen, "the pounce never reached its lock point");

            Vector3 landed = _encounter.Motor.Position;
            float toFrozen = new Vector2(landed.x - _bossDriver.FrozenTarget.x, landed.z - _bossDriver.FrozenTarget.z).magnitude;
            float toPlayer = new Vector2(landed.x - _player.Position.x, landed.z - _player.Position.z).magnitude;
            Assert.Less(toFrozen, toPlayer, "the leap ended nearer the player's NEW position than its frozen target: it homed");
            Assert.Less(toFrozen, 1.5f, "the leap did not reach its frozen target (off by " + toFrozen + " m)");
            yield return null;
        }

        /// <summary>§16.5: the boss slides no more than 0.5 m after the landing contact.</summary>
        [UnityTest]
        public IEnumerator Pounce_SlidesNoFurtherThanHalfAMetreAfterContact()
        {
            _encounter.ResetEncounter(77u);
            _encounter.SuppressAutonomy(true);   // see ForceAGapCloser above
            _encounter.Begin();
            Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);
            _player.Position = new Vector3(0f, 0f, 8f);
            Step(6);
            _encounter.ForceAttack(MorrowfangIds.ChainPounce);

            bool contacted = false;
            Vector3 atContact = Vector3.zero;
            float furthest = 0f;
            for (int i = 0; i < 60 * 6; i++)
            {
                Step(1);
                if (!contacted && _encounter.Machine.StepActive && _bossDriver.ActiveBranchId == MorrowfangIds.ChainPounce)
                {
                    contacted = true;
                    atContact = _encounter.Motor.Position;
                }
                else if (contacted)
                {
                    Vector3 d = _encounter.Motor.Position - atContact; d.y = 0f;
                    if (d.magnitude > furthest) furthest = d.magnitude;
                    if (_encounter.State != BossState.Attack && _encounter.State != BossState.Recover) break;
                }
            }
            Assert.IsTrue(contacted, "the pounce never opened its active window");
            Assert.LessOrEqual(furthest, MorrowfangMotion.MaxPostContactSlideMetres + 0.05f, "slid " + furthest + " m after contact");
            yield return null;
        }

        // ---------------------------------------------------------------- retry and progression

        /// <summary>Retry is in place, deterministic, and leaves nothing of the last attempt behind.</summary>
        [UnityTest]
        public IEnumerator Retry_ResetsTheEncounterInPlace()
        {
            _encounter.Begin();
            Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);
            _player.Position = new Vector3(0f, 0f, -2.5f);
            Step(60 * 8);
            Damage(400f);
            Assert.Less(_encounter.Health.Health, MorrowfangTuning.MaxHealth);

            _encounter.ResetEncounter(9u);
            Assert.AreEqual(BossState.Dormant, _encounter.State);
            Assert.AreEqual(MorrowfangTuning.MaxHealth, _encounter.Health.Health, 1e-3f);
            Assert.AreEqual(1, _encounter.Phase);
            Assert.IsFalse(_encounter.Machine.CurrentBranch.IsValid);
            Assert.AreEqual(0f, _encounter.Health.BreakMeter, 1e-3f);
            yield return null;
        }

        /// <summary>The hub's handshake: a clear reaches MorrowfangProgress and lands in SaveData.bossesDefeated (§14.3).</summary>
        [UnityTest]
        public IEnumerator Clear_ReachesTheSaveSoTheHubCanUnlock()
        {
            GameObject arenaGo = new GameObject("MorrowfangArena");
            MorrowfangArenaRoot arena = arenaGo.AddComponent<MorrowfangArenaRoot>();
            MorrowfangAnchors anchors = arenaGo.AddComponent<MorrowfangAnchors>();
            arena.AuthorSerializedReferences(_encounter, _bossDriver, anchors);
            MorrowfangAttemptResult reported = default;
            bool raised = false;
            arena.AttemptFinished += r => { reported = r; raised = true; };
            arena.Bind(_driver);
            arena.SetPlayer(_player);
            try
            {
                arena.BeginFight();
                Step(Sim.TicksFromSeconds(MorrowfangTuning.IntroSeconds) + 4);
                Damage(2000f);
                for (int i = 0; i < 60 * 20 && _encounter.Phase < 2; i++) Step(1);
                Damage(2000f);
                MarkDead();
                for (int i = 0; i < 60 * 10 && !raised; i++) Step(1);

                Assert.IsTrue(raised, "the arena never reported the attempt");
                Assert.IsTrue(reported.Cleared);
                Assert.AreEqual(2, reported.HighestPhaseReached);

                SaveData data = SaveService.CreateNew();
                arena.Progress.WriteSave(data);
                CollectionAssert.Contains(data.bossesDefeated, MorrowfangIds.BossId, "the clear did not reach SaveData.bossesDefeated");
                Assert.IsTrue(MorrowfangProgress.IsCleared(data));
                bool phaseTwoRecorded = false;
                for (int i = 0; i < data.phasesReached.Count; i++)
                    if (data.phasesReached[i].bossId == MorrowfangIds.BossId && data.phasesReached[i].phase >= 2) phaseTwoRecorded = true;
                Assert.IsTrue(phaseTwoRecorded, "Phase Two reach was not recorded, so Practice cannot unlock it (§15.11)");
            }
            finally
            {
                Object.DestroyImmediate(arenaGo);
            }
            yield return null;
        }

        // ---------------------------------------------------------------- helpers

        private void Damage(float amount)
        {
            HitContext ctx = new HitContext(_driver.Clock.Tick, AttackInstanceId.None, new CombatantId(1), new CombatantId(MorrowfangIds.CombatantId),
                0, 0f, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade, Vector3.zero, Vector3.forward, -1);
            _encounter.Health.ApplyHealthDamage(amount, in ctx);
        }

        private void MarkDead()
        {
            HitContext ctx = new HitContext(_driver.Clock.Tick, AttackInstanceId.None, new CombatantId(1), new CombatantId(MorrowfangIds.CombatantId),
                0, 0f, HurtZone.Body, SurfaceFamily.Flesh, ContactBand.Blade, Vector3.zero, Vector3.forward, -1);
            _encounter.Health.MarkDead(in ctx);
        }
    }
}
