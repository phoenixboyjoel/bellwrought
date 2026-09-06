// Bellwrought.Tests.PlayMode.Bosses â€” fix wave 2 (critic cycle 1 defect 6 "Break payoff invisible": "no on-effigy broken pose
// or ring during the 2.4 s riposte â€¦ effigy health refills 4 s after the last hit"; defect 11 "IPracticeScenario unwired").
// The real components under the real SimulationDriver: the effigy publishes the window open and close, PracticeEffigyPose
// actually moves the prefab's Visual transform for every tick of that window, the Break bar the HUD draws is the number the
// resolver holds, an idle refill can no longer erase what a Break bought, and PracticeEffigyScenario honours placement rows.
// Ticks are stepped through ICombatClockControl.Step, so no wall time is involved.
using System.Collections;
using System.Collections.Generic;
using Bellwrought;
using Bellwrought.Bosses;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class PracticeEffigyBrokenStateTests
    {
        /// <summary>Local height of the brass crown on the generated prefab; the probe point for "does the break read on screen".</summary>
        private const float CrownLocalHeight = 2.35f;

        private sealed class RecordingPlacer : IArenaPlaceable
        {
            public int Calls;
            public Vector3 Position;
            public float Yaw;
            public void PlaceAt(Vector3 position, float yawDegrees) { Calls++; Position = position; Yaw = yawDegrees; }
        }

        private GameObject _driverGo;
        private GameObject _effigyGo;
        private GameObject _visualGo;
        private SimulationDriver _driver;
        private PracticeEffigy _effigy;
        private PracticeEffigyPose _pose;
        private PracticeEffigyDefinition _def;

        [SetUp]
        public void SetUp()
        {
            _driverGo = new GameObject("SimulationDriver");
            _driver = _driverGo.AddComponent<SimulationDriver>();
            _def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();

            _effigyGo = new GameObject("PracticeEffigy");
            _effigyGo.SetActive(false);
            _effigy = _effigyGo.AddComponent<PracticeEffigy>();
            _effigy.SetDefinition(_def, 2);
            _pose = _effigyGo.AddComponent<PracticeEffigyPose>();
            _visualGo = new GameObject("Visual");
            _visualGo.transform.SetParent(_effigyGo.transform, false);
            _effigyGo.SetActive(true);
            _pose.Configure(_effigy, _visualGo.transform, new Vector3(0f, 0f, 0.3f), new Renderer[0], Color.white);
            _effigy.Bind(_driver);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(_effigyGo);
            Object.Destroy(_driverGo);
            Object.Destroy(_def);
        }

        private HitContext Hit(int hurtbox, string attackId, uint seq)
        {
            AttackInstanceId inst = AttackInstanceId.Mint(new CombatantId(1), seq);
            return new HitContext(_driver.Clock.Tick, inst, new CombatantId(1), _effigy.Id, StableHash.Of(attackId), 0f,
                _def.hurtboxes[hurtbox].zone, _def.hurtboxes[hurtbox].surface, ContactBand.Blade,
                _effigy.SimPosition + new Vector3(0f, 1f, 1f), Vector3.forward, hurtbox);
        }

        /// <summary>Break the effigy on this tick (255 threshold in one blow) and return the tick it happened on.</summary>
        private long BreakNow(uint seq)
        {
            HitContext ctx = Hit(0, "maul.heavy", seq);
            _effigy.ApplyBreak(_def.breakProfile.threshold, in ctx);
            _driver.Bus.Flush();   // deferred bus: a tick flushes at its end, and this call is outside one
            Assert.AreEqual(EffigyAttackPhase.Stagger, _effigy.AttackPhase, "the threshold Breaks the effigy");
            return ctx.Tick;
        }

        /// <summary>World position of the crown under the current pose (what the player and the review cameras see).</summary>
        private Vector3 CrownWorld()
        {
            return _visualGo.transform.localToWorldMatrix.MultiplyPoint3x4(new Vector3(0f, CrownLocalHeight, 0f));
        }

        // ------------------------------------------------------------------ P1: the Break payoff

        [UnityTest]
        public IEnumerator Break_PublishesWindowOpenAndClose_AndTheEffigyIsPosedBrokenForEveryTickOfIt()
        {
            yield return null;
            List<BossStateChanged> states = new List<BossStateChanged>();
            int breakEnded = 0;
            float punishUsed = 0f;
            Vector3 uprightCrown = CrownWorld();

            using (_driver.Events.Subscribe<BossStateChanged>(e => states.Add(e)))
            using (_driver.Events.Subscribe<BreakEnded>(e => { breakEnded++; punishUsed = e.PunishSecondsUsed; }))
            {
                int stagger = Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds);
                int riposte = Sim.TicksFromSeconds(_def.breakProfile.riposteSeconds);
                int getUp = Sim.TicksFromSeconds(_def.breakProfile.getUpSeconds);
                long breakTick = BreakNow(1u);

                Assert.AreEqual(1, states.Count, "the Break itself publishes a state change");
                Assert.AreEqual(BossState.Stagger, states[0].To);
                Assert.AreEqual(StaggerKind.Break, states[0].Stagger);
                Assert.AreEqual(breakTick, states[0].Tick);

                // stagger
                for (int i = 1; i <= stagger; i++)
                {
                    _driver.ClockControl.Step(1);
                    EffigyPoseSample s = _pose.Refresh();
                    Assert.IsTrue(s.Broken, "the effigy must read as broken from the Break tick onward (stagger tick " + i + ")");
                    Assert.IsTrue(_effigy.IsBroken);
                }
                Assert.AreEqual(EffigyAttackPhase.Riposte, _effigy.AttackPhase);
                Assert.AreEqual(2, states.Count, "the window open is published");
                Assert.AreEqual(BossState.Stagger, states[1].From);
                Assert.AreEqual(BossState.RiposteWindow, states[1].To, "B6 cues the punish window off this event");
                Assert.AreEqual(breakTick + stagger, states[1].Tick);
                Assert.AreEqual(breakTick + stagger, _effigy.RiposteOpenTick);
                Assert.AreEqual(breakTick + stagger + riposte, _effigy.RiposteCloseTick);
                Assert.AreEqual(riposte, _effigy.RiposteCloseTick - _effigy.RiposteOpenTick, "the published window is the BALANCE 2.4 s");

                // the window itself: every single tick must still be posed broken and visibly displaced
                EffigyPoseTuning tuning = _def.ToPoseTuning();
                float minTilt = tuning.MinimumBrokenTiltDegrees;
                float minCrownTravel = float.MaxValue;
                for (int i = 0; i < riposte; i++)
                {
                    Assert.IsTrue(_effigy.InRiposteWindow, "window closed early at tick " + i + " of " + riposte);
                    Assert.AreEqual(EffigyPosePhase.Riposte, _effigy.PosePhase);
                    EffigyPoseSample s = _pose.Refresh();
                    Assert.IsTrue(s.Broken, "not broken at window tick " + i);
                    Assert.GreaterOrEqual(s.TiltDegrees, minTilt - 1e-3f, "tilt collapsed at window tick " + i);
                    Assert.Greater(Quaternion.Angle(Quaternion.identity, _visualGo.transform.localRotation), 15f,
                        "the Visual transform is not actually tilted at window tick " + i);
                    float travel = Vector3.Distance(CrownWorld(), uprightCrown);
                    if (travel < minCrownTravel) minCrownTravel = travel;
                    _driver.ClockControl.Step(1);
                }
                Assert.Greater(minCrownTravel, 0.5f,
                    "the crown must move at least 0.5 m from upright for the whole window (a ~2.4 m stack at 1080p): worst tick moved " + minCrownTravel.ToString("0.00") + " m");

                // close
                Assert.AreEqual(EffigyAttackPhase.Recover, _effigy.AttackPhase);
                Assert.IsFalse(_effigy.InRiposteWindow);
                Assert.AreEqual(long.MinValue, _effigy.RiposteOpenTick, "the window advertises itself as closed");
                Assert.AreEqual(1, breakEnded, "exactly one BreakEnded");
                Assert.AreEqual(2.4f, punishUsed, 1e-3f, "the window really lasted BALANCE's 2.4 s");
                Assert.AreEqual(3, states.Count, "the window close is published too");
                Assert.AreEqual(BossState.RiposteWindow, states[2].From);
                Assert.AreEqual(BossState.Recover, states[2].To);

                // get-up: still broken, righting itself
                Assert.AreEqual(EffigyPosePhase.GetUp, _effigy.PosePhase);
                for (int i = 1; i < getUp; i++)
                {
                    Assert.IsTrue(_pose.Refresh().Broken, "the get-up must keep reading as broken (tick " + i + ")");
                    _driver.ClockControl.Step(1);
                }
                _driver.ClockControl.Step(1);
                Assert.AreEqual(EffigyAttackPhase.Idle, _effigy.AttackPhase);
                Assert.AreEqual(EffigyPosePhase.Upright, _effigy.PosePhase);
                Assert.IsFalse(_effigy.IsBroken);
                Assert.IsFalse(_pose.Refresh().Broken);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, _visualGo.transform.localRotation), 0.01f, "the stack is upright again");
                Assert.AreEqual(0f, Vector3.Distance(CrownWorld(), uprightCrown), 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator Break_TheEffigyIsPosedBrokenForTheWholeCycle_AndUprightAtNoOtherTime()
        {
            yield return null;
            int broken = 0;
            int total = Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds)
                      + Sim.TicksFromSeconds(_def.breakProfile.riposteSeconds)
                      + Sim.TicksFromSeconds(_def.breakProfile.getUpSeconds);
            Assert.IsFalse(_pose.Refresh().Broken, "idle reads upright");
            BreakNow(1u);
            for (int i = 0; i < total; i++)
            {
                if (_pose.Refresh().Broken) broken++;
                _driver.ClockControl.Step(1);
            }
            Assert.AreEqual(total, broken, "every tick of stagger + window + get-up must read as broken");
            Assert.AreEqual(228, total, "0.6 + 2.4 + 0.8 s at 60 Hz");
            Assert.IsFalse(_pose.Refresh().Broken, "and the tick after the get-up is upright again");
        }

        [UnityTest]
        public IEnumerator Break_MeterPresentationNeverDisagreesWithTheResolver()
        {
            yield return null;
            int publishes = 0;
            float lastValue = -1f, lastThreshold = -1f;
            long lastTick = long.MinValue;
            using (_driver.Events.Subscribe<BreakMeterChanged>(e =>
            {
                publishes++;
                lastValue = e.Value;
                lastThreshold = e.Threshold;
                lastTick = e.Tick;
                // the strongest form of "the bar agrees with the resolver": compare at the instant of publication
                Assert.AreEqual(_effigy.BreakMeter, e.Value, 1e-4f, "published Break meter != the resolver's meter at tick " + e.Tick);
                Assert.AreEqual(_effigy.BreakThreshold, e.Threshold, 1e-4f);
            }))
            {
                HitContext ctx = Hit(0, "vigil.heavy", 1u);
                Assert.AreEqual(120f, _effigy.ApplyBreak(120f, in ctx));
                _driver.Bus.Flush();   // deferred bus (see BreakNow)
                Assert.AreEqual(1, publishes);
                Assert.AreEqual(120f, lastValue, 1e-4f);
                Assert.AreEqual(255f, lastThreshold, 1e-4f);

                // decay: the bar must be refreshed while the number moves, and must land on 0
                int delay = _def.ToBreakTuning().RecoveryDelayTicks;
                int untilEmpty = delay + Mathf.CeilToInt(120f / (_def.breakProfile.recoveryPerSecond / Sim.TickHz)) + 4;
                _driver.ClockControl.Step(untilEmpty);
                Assert.AreEqual(0f, _effigy.BreakMeter, 1e-4f, "the meter decayed away");
                Assert.AreEqual(0f, lastValue, 1e-4f, "the last thing presentation was told is the 0 the resolver holds");
                Assert.Greater(publishes, 3, "the bar is refreshed while the meter decays, not only at the ends");
                int publishesAtEmpty = publishes;
                _driver.ClockControl.Step(120);
                Assert.AreEqual(publishesAtEmpty, publishes, "an empty meter stops republishing");

                // Break: the window-end reset to 0 is published
                long breakTick = BreakNow(2u);
                Assert.AreEqual(255f, lastValue, 1e-4f);
                Assert.AreEqual(breakTick, lastTick);
                _driver.ClockControl.Step(Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds) + Sim.TicksFromSeconds(_def.breakProfile.riposteSeconds));
                Assert.AreEqual(EffigyAttackPhase.Recover, _effigy.AttackPhase);
                Assert.AreEqual(0f, _effigy.BreakMeter, 1e-4f);
                Assert.AreEqual(0f, lastValue, 1e-4f, "the HUD is told about the window-end reset");
            }
        }

        /// <summary>
        /// Regression: a scenario that seeds the same Break meter twice used to leave the publish cursor at long.MinValue,
        /// and `tick - long.MinValue` overflows negative, so every decay republish was suppressed and the HUD bar froze
        /// while the resolver's meter drained.
        /// </summary>
        [UnityTest]
        public IEnumerator Break_MeterIsStillRepublishedAfterTwoIdenticalScenarioSeededResets()
        {
            yield return null;
            _effigy.SetScenarioStart(-1f, 100f);
            _effigy.ResetEncounter(1u);
            _effigy.ResetEncounter(1u);                       // same meter both times: nothing to publish at the reset itself
            Assert.AreEqual(100f, _effigy.BreakMeter, 1e-4f);

            int publishes = 0;
            float lastValue = -1f;
            using (_driver.Events.Subscribe<BreakMeterChanged>(e =>
            {
                publishes++;
                lastValue = e.Value;
                Assert.AreEqual(_effigy.BreakMeter, e.Value, 1e-4f, "published Break meter != the resolver's meter at tick " + e.Tick);
            }))
            {
                _driver.ClockControl.Step(_def.ToBreakTuning().RecoveryDelayTicks + PracticeEffigy.MeterPublishIntervalTicks + 2);
                Assert.Greater(publishes, 0, "the decaying meter must reach presentation");
                Assert.Less(lastValue, 100f, "the meter really is decaying");
            }
        }

        [UnityTest]
        public IEnumerator Reset_MidWindow_RetractsTheBreakWindowForPresentation()
        {
            yield return null;
            BreakNow(1u);
            _driver.ClockControl.Step(Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds) + 10);
            Assert.IsTrue(_effigy.InRiposteWindow);

            List<BossStateChanged> states = new List<BossStateChanged>();
            using (_driver.Events.Subscribe<BossStateChanged>(e => states.Add(e)))
            {
                _effigy.ResetEncounter(1u);
                _driver.Bus.Flush();   // deferred bus (see BreakNow)
                Assert.AreEqual(1, states.Count, "a reset mid-window must retract it or presentation keeps cueing a punish");
                Assert.AreEqual(BossState.RiposteWindow, states[0].From);
                Assert.AreEqual(BossState.Acquire, states[0].To);
            }
            Assert.IsFalse(_effigy.InRiposteWindow);
            Assert.IsFalse(_effigy.IsBroken);
            Assert.IsFalse(_pose.Refresh().Broken, "and the pose is upright again");
            Assert.AreEqual(0f, _effigy.BreakMeter, 1e-4f);
            Assert.IsFalse(_effigy.BreakLocked, "the reset clears the post-Break lockout");
        }

        // ------------------------------------------------------------------ P2: the refill must not erase the payoff

        [UnityTest]
        public IEnumerator Refill_DoesNotEraseWhatABreakBought_UntilTenQuietSecondsAfterTheWindowCloses()
        {
            yield return null;
            int resetHealthEvents = 0;
            using (_driver.Events.Subscribe<HealthChanged>(e => { if (e.Source == HealthSource.Reset) resetHealthEvents++; }))
            {
                HitContext ctx = Hit(0, "maul.heavy", 1u);
                Assert.AreEqual(300f, _effigy.ApplyHealthDamage(300f, in ctx).HealthApplied);
                Assert.AreEqual(700f, _effigy.Health, 1e-4f);

                long breakTick = BreakNow(2u);
                int stagger = Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds);
                int riposte = Sim.TicksFromSeconds(_def.breakProfile.riposteSeconds);
                long close = breakTick + stagger + riposte;
                int idle = Sim.TicksFromSeconds(_def.healthRefillAfterSeconds);
                Assert.AreEqual(600, idle, "BALANCE proposal: 10 s");

                // the whole broken cycle plus the full idle delay measured from the window close: health must not move
                long due = close + idle;
                while (_driver.Clock.Tick < due - 1)
                {
                    _driver.ClockControl.Step(1);
                    Assert.AreEqual(700f, _effigy.Health, 1e-4f,
                        "the dummy refilled at tick " + _driver.Clock.Tick + " (window closed " + close + ", refill due " + due + ")");
                }
                Assert.AreEqual(0, _effigy.RefillCount, "nothing restored across the Break and the whole 10 s idle");
                Assert.AreEqual(0, resetHealthEvents);
                Assert.IsTrue(_effigy.RefillArmed);
                Assert.AreEqual(1, _effigy.RefillTicksRemaining(_driver.Clock.Tick), "the overlay countdown agrees with the gate");

                _driver.ClockControl.Step(1);
                Assert.AreEqual(1000f, _effigy.Health, 1e-4f, "â€¦and only then does it restore");
                Assert.AreEqual(1, _effigy.RefillCount);
                Assert.AreEqual(1, resetHealthEvents, "the refill is published so the HUD bar follows it");
                Assert.IsFalse(_effigy.RefillArmed, "the clock disarms until the next hit");
            }
        }

        [UnityTest]
        public IEnumerator Refill_EveryHitRearmsTheIdleClock()
        {
            yield return null;
            HitContext ctx = Hit(0, "vigil.light1", 1u);
            _effigy.ApplyHealthDamage(50f, in ctx);
            Assert.IsTrue(_effigy.RefillArmed);
            int idle = Sim.TicksFromSeconds(_def.healthRefillAfterSeconds);

            for (int i = 0; i < 5; i++)
            {
                _driver.ClockControl.Step(idle - 30);
                Assert.AreEqual(950f - i * 50f, _effigy.Health, 1e-4f, "no refill while the player keeps hitting");
                ctx = Hit(0, "vigil.light1", (uint)(2 + i));
                _effigy.ApplyHealthDamage(50f, in ctx);
            }
            Assert.AreEqual(0, _effigy.RefillCount);
            _driver.ClockControl.Step(idle + 1);
            Assert.AreEqual(1, _effigy.RefillCount, "10 s after the player stops, the dummy restores");
        }

        // ------------------------------------------------------------------ P2: scenario placement

        [UnityTest]
        public IEnumerator Scenario_PlacesBothActorsFromThePlacementRows_AndAppliesTheBossBlock()
        {
            yield return null;
            PracticeEffigyScenario scenario = _effigyGo.AddComponent<PracticeEffigyScenario>();
            scenario.Configure(_effigy, Vector3.zero, PracticeEffigyScenario.DefaultArenaRadius,
                PracticeEffigyScenario.DefaultEdgeInsetMetres, PracticeEffigyScenario.DefaultStandoffMetres);
            RecordingPlacer placer = new RecordingPlacer();
            scenario.SetPlayerPlacer(placer);
            Assert.IsTrue(scenario.HasPlayerPlacer);

            ScenarioDefinition def = new ScenarioDefinition();
            def.name = "player-vigil-full-kit";
            def.seed = 7u;
            def.boss = new ScenarioBoss { id = PracticeEffigyDefinition.EncounterId, phase = 1, health = 400f, breakMeter = 60f, aiFreeze = true };
            def.placement = new ScenarioPlacement();
            def.placement.player = new ScenarioActorPlacement { arenaPos = "center", facingDeg = 0f };
            def.placement.boss = new ScenarioActorPlacement { arenaPos = "center", facingDeg = 0f };

            scenario.Load(def);

            Assert.AreEqual(1, scenario.Loads);
            Assert.AreEqual(1, placer.Calls, "the player row is forwarded to the seam the scene root wires");
            Assert.AreEqual(0f, placer.Position.magnitude, 1e-3f);
            Assert.AreEqual(0f, placer.Yaw, 1e-3f);
            Assert.AreEqual(1.7f, _effigyGo.transform.position.z, 1e-3f, "kit spacing: LabSceneBuilder.EffigyStart");
            Assert.AreEqual(0f, _effigyGo.transform.position.x, 1e-3f);
            Assert.AreEqual(180f, _effigy.FacingYawDegrees, 1e-2f, "the effigy faces the player");
            Assert.AreEqual(1.7f, _effigy.SimPosition.z, 1e-3f, "the simulation pose moved with the transform");
            Assert.IsTrue(_effigy.AiFrozen, "aiFreeze from the boss block");
            Assert.AreEqual(400f, _effigy.Health, 1e-3f, "scenario start health survives the runner's ResetEncounter");
            Assert.AreEqual(60f, _effigy.BreakMeter, 1e-3f, "scenario start Break meter too");

            // the runner resets again after Load; the scenario values must still be there
            _effigy.ResetEncounter(def.seed);
            Assert.AreEqual(400f, _effigy.Health, 1e-3f);
            Assert.AreEqual(60f, _effigy.BreakMeter, 1e-3f);
            Assert.AreEqual(1.7f, _effigy.SimPosition.z, 1e-3f);

            PracticeState q = scenario.Query();
            Assert.AreEqual(1, q.Phase);
            Assert.AreEqual(400f, q.Health, 1e-3f);
            Assert.AreEqual(60f, q.Break, 1e-3f);
            Assert.AreEqual(PracticeEffigyDefinition.EncounterId, q.TokenHolder);

            // Reset() re-applies the same scenario in place
            _effigy.PlaceAt(new Vector3(4f, 0f, 4f), 12f);
            scenario.Reset();
            Assert.AreEqual(1.7f, _effigy.SimPosition.z, 1e-3f, "Reset re-applies the placement rows");
            Assert.AreEqual(180f, _effigy.FacingYawDegrees, 1e-2f);
        }

        [UnityTest]
        public IEnumerator Scenario_HonoursEdgeAnchorsAndSaysWhenNoPlayerPlacerIsWired()
        {
            yield return null;
            PracticeEffigyScenario scenario = _effigyGo.AddComponent<PracticeEffigyScenario>();
            scenario.Configure(_effigy, Vector3.zero, 14f, 1.5f, 1.7f);

            ScenarioDefinition def = new ScenarioDefinition();
            def.boss = new ScenarioBoss { id = PracticeEffigyDefinition.EncounterId };
            def.placement = new ScenarioPlacement();
            def.placement.player = new ScenarioActorPlacement { arenaPos = "edge.south", facingDeg = 0f };
            def.placement.boss = new ScenarioActorPlacement { arenaPos = "edge.north", facingDeg = 180f };
            scenario.Load(def);

            Assert.AreEqual(12.5f, _effigy.SimPosition.z, 1e-3f, "edge.north, 1.5 m inside the 14 m radius");
            Assert.AreEqual(180f, _effigy.FacingYawDegrees, 1e-2f);
            StringAssert.Contains("no player placer wired", scenario.LastNote, "an unwired player seam is reported, not silently ignored");

            scenario.SetBossPosition("edge.west");
            Assert.AreEqual(-12.5f, _effigy.SimPosition.x, 1e-3f);
            scenario.SuppressAutonomy(true);
            Assert.IsTrue(_effigy.AiFrozen);
            scenario.SuppressAutonomy(false);
            Assert.IsFalse(_effigy.AiFrozen);
        }

        [UnityTest]
        public IEnumerator Scenario_TheEffigyIsAlsoTheLabsBossEncounter()
        {
            yield return null;
            IBossEncounter encounter = _effigy;
            Assert.AreEqual(PracticeEffigyDefinition.EncounterId, encounter.BossId);
            Assert.AreEqual(BossState.Acquire, encounter.State);
            Assert.AreEqual(2, encounter.AttackIds.Count, "the two effigy attacks are forceable by id");
            encounter.FreezeAi(true);
            encounter.ForceAttack(PracticeEffigyDefinition.SwingAttackId);
            _driver.ClockControl.Step(1 + Sim.TicksFromSeconds(_def.swingTellSeconds));
            Assert.AreEqual(BossState.Attack, encounter.State, "a forced attack runs even while the AI is frozen");

            BreakNow(1u);
            Assert.AreEqual(BossState.Stagger, encounter.State);
            _driver.ClockControl.Step(Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds));
            Assert.AreEqual(BossState.RiposteWindow, encounter.State, "the Lab HUD reads the window through IBossEncounter too");
        }
    }
}
