// Bellwrought.Tests.PlayMode.Capture — B9: the scripted kit's spacing is closed loop, and it is asserted.
//
// Cycle 2 measured the kit standing at 0.98 m from the effigy at EVERY hit of all three runs, because the old Recentre
// assumed the player was 0.45 m too far away and walked forward regardless of where it actually was. These tests pin the
// replacement:
//   * every attack row is preceded by a spacing gate, and no attack fires from an unasserted distance;
//   * a gate driven through a faithful model of PlayerMotor's accel/decel actually converges on the standoff and stops
//     there, so the press happens inside StandoffToleranceMetres;
//   * a gate that cannot reach its target expires, is recorded, and shows up in the spacing JSON — never silently;
//   * the Weapon Art is dropped rather than pressed when the Toll account is short;
//   * the chain presses sit inside each weapon's OWN combo window, read out of Data/Weapons/attacks.json.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Capture;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    /// <summary>
    /// A world the gates can steer in: the effigy is fixed, and the player integrates the held stick with the same
    /// Approach(accel 34, decel 46) ramp PlayerMotor uses, at the weapon's move-speed multiplier.
    /// </summary>
    internal sealed class FakeWorld : IScenarioWorldView
    {
        public float Separation;
        public float Toll;
        public float Stamina = 100f;
        public bool Frozen;                       // ignore the stick: models a kit that cannot reach its target
        public bool Blind;                        // nothing can be observed
        private float _velocity;
        private readonly float _speed;

        public FakeWorld(float separation, float speedMultiplier)
        {
            Separation = separation;
            _speed = 4.65f * speedMultiplier;
        }

        public bool TryGetSeparationMetres(out float metres) { metres = Separation; return !Blind; }

        public bool TryGetToTargetDirection(out Vector3 direction) { direction = Vector3.forward; return !Blind; }

        public bool TryGetToll(out float toll) { toll = Toll; return !Blind; }

        public bool TryGetStamina(out float stamina) { stamina = Stamina; return !Blind; }

        /// <summary>One tick of motion under the held stick. +Z closes the gap, so a forward stick reduces the separation.</summary>
        public void Step(Vector3 move)
        {
            if (Frozen) return;
            float desired = move.z * _speed;
            float diff = desired - _velocity;
            float dist = diff < 0f ? -diff : diff;
            if (dist < 1e-6f) _velocity = desired;
            else
            {
                bool speedingUp = desired * desired > _velocity * _velocity && desired * _velocity >= 0f;
                float rate = (speedingUp ? 34f : 46f) / 60f;
                _velocity = rate >= dist ? desired : _velocity + diff * (rate / dist);
            }
            Separation -= _velocity / 60f;
        }
    }

    internal struct DrainedRow
    {
        public long Tick;
        public long PressTick;
        public PlayerAction Action;
        public InputPhase Phase;
        public float Separation;
    }

    [TestFixture]
    [Category("F1")]
    public sealed class KitSpacingTests
    {
        private static readonly WeaponId[] AllWeapons = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };

        private static readonly ScriptedInputSource.KitCluster[] AllClusters =
        {
            ScriptedInputSource.KitCluster.Opener, ScriptedInputSource.KitCluster.Pair, ScriptedInputSource.KitCluster.Chain,
            ScriptedInputSource.KitCluster.Heavy, ScriptedInputSource.KitCluster.Charged, ScriptedInputSource.KitCluster.Punish,
            ScriptedInputSource.KitCluster.Utility, ScriptedInputSource.KitCluster.DodgeAttack, ScriptedInputSource.KitCluster.Art,
        };

        /// <summary>Runs the kit against a steerable world and returns every intent it produced, with the separation it fired at.</summary>
        private static List<DrainedRow> Run(ScriptedInputSource src, FakeWorld world, WeaponId weapon, out long lastTick)
        {
            src.AttachWorld(world);
            List<DrainedRow> rows = new List<DrainedRow>(128);
            InputIntent[] buffer = new InputIntent[16];
            long limit = src.LastTick + src.TotalGateBudgetTicks + 600;
            long t = 0;
            for (; t <= limit; t++)
            {
                src.ForcedTick = t;
                int n = src.Drain(new Span<InputIntent>(buffer));
                for (int i = 0; i < n; i++)
                {
                    rows.Add(new DrainedRow
                    {
                        Tick = t, PressTick = buffer[i].PressTick, Action = buffer[i].Action,
                        Phase = buffer[i].Phase, Separation = world.Separation,
                    });
                }
                Vector3 move, aim; bool guard, heavy;
                src.PollHeld(out move, out aim, out guard, out heavy);
                world.Step(move);
                if (src.Cursor >= src.Count && src.GateOutcomeCount >= src.GateCount) break;
            }
            lastTick = t;
            return rows;
        }

        private static bool IsAttack(PlayerAction a)
        {
            return a == PlayerAction.Light || a == PlayerAction.Heavy || a == PlayerAction.Utility || a == PlayerAction.WeaponArt;
        }

        // -----------------------------------------------------------------------------------------------------------
        // 1. Authoring: no attack row may fire from a distance nobody asserted.
        // -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Proves: every attack press in the kit is preceded by a Separation gate, and that gate's target is one of the
        /// weapon's stated standoffs. A row authored after the last gate — the defect that let the Art fire from 7 m —
        /// fails here at authoring time, without an engine.
        /// </summary>
        [Test]
        public void EveryAttackRowIsPrecededByASpacingGate()
        {
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                ScriptedInputSource kit = ScriptedInputSource.FullKit(weapon);
                Assert.Greater(kit.GateCount, 0, weapon + ": the kit must carry spacing gates");

                float[] allowed = new float[AllClusters.Length + 1];
                for (int c = 0; c < AllClusters.Length; c++) allowed[c] = ScriptedInputSource.StandoffMetres(weapon, AllClusters[c]);
                allowed[AllClusters.Length] = ScriptedInputSource.DodgeLaunchStandoffMetres(weapon);

                int gate = 0;
                bool sawGate = false;
                float lastTarget = 0f;
                for (int i = 0; i < kit.Count; i++)
                {
                    TimedIntent row = kit.Get(i);
                    while (gate < kit.GateCount && kit.GetGate(gate).AtTick <= row.Tick)
                    {
                        if (kit.GetGate(gate).Kind == TimelineGateKind.Separation)
                        {
                            sawGate = true;
                            lastTarget = kit.GetGate(gate).Target;
                        }
                        gate++;
                    }
                    if (row.HeldOnly || row.Phase != InputPhase.Pressed || !IsAttack(row.Action)) continue;
                    Assert.IsTrue(sawGate, weapon + ": " + row.Action + " at tick " + row.Tick + " fires before any spacing gate");
                    bool known = false;
                    for (int k = 0; k < allowed.Length; k++) if (Mathf.Abs(allowed[k] - lastTarget) < 1e-4f) known = true;
                    Assert.IsTrue(known, weapon + ": " + row.Action + " at tick " + row.Tick + " fires from an unstated standoff " + lastTarget);
                }
            }
        }

        /// <summary>
        /// Proves, for EVERY cluster of every weapon, that the whole tolerance band is usable: the opening press stays
        /// under the cluster's measured contact window, the cluster's LAST press (after the earlier attacks have walked
        /// the player forward by their authored MotionSpec) stays out of the soft-body push zone, and no gate is asked
        /// for a precision the controller cannot hold. This is the assertion the brief asks for — an authored attack row
        /// that would fire outside its standoff band fails here, with no engine.
        /// </summary>
        [Test]
        public void EveryClusterStandoffKeepsTheWholeClusterInsideItsContactWindow()
        {
            float floor = TimelineInputSource.BodyContactMetres;
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                for (int c = 0; c < AllClusters.Length; c++)
                {
                    ScriptedInputSource.KitCluster cluster = AllClusters[c];
                    string what = weapon + "/" + cluster;
                    float target = ScriptedInputSource.StandoffMetres(weapon, cluster);
                    float tol = ScriptedInputSource.StandoffToleranceMetres(weapon, cluster);
                    float upper = ScriptedInputSource.StandoffUpperBoundMetres(weapon, cluster);
                    float advance = ScriptedInputSource.ClusterAdvanceMetres(weapon, cluster);

                    Assert.Greater(tol, 0.01f, what + ": a tolerance the controller cannot settle into");
                    Assert.LessOrEqual(tol, ScriptedInputSource.DefaultStandoffToleranceMetres, what + ": tolerance wider than the stated 0.12 m");
                    Assert.LessOrEqual(target + tol, upper,
                        what + ": the opening press may reach " + (target + tol) + " m, past the " + upper + " m the attack can reach");
                    Assert.GreaterOrEqual(target - tol - advance, floor - 1e-4f,
                        what + ": the last press of the cluster lands at " + (target - tol - advance) + " m, inside the " + floor + " m body capsule");
                }
            }
        }

        /// <summary>
        /// Proves: the dodge is launched from exactly the dodge-attack standoff plus the travel the dodge completes
        /// before the follow-up cancels it (BALANCE §2's 3.35 m x weapon multiplier, taken at MotionSpec's smoothstep
        /// value at DodgeAttackEarliestTick). This is the arithmetic that stops the dodge attack firing from 4–6 m.
        /// </summary>
        [Test]
        public void DodgeLaunchDistanceIsTheDodgeAttackStandoffPlusTheDodgeTravel()
        {
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                float travel = ScriptedInputSource.DodgeTravelMetres
                    * ScriptedInputSource.DodgeDistanceMultiplierOf(weapon)
                    * ScriptedInputSource.DodgeProgressAtDodgeAttack;
                Assert.AreEqual(travel, ScriptedInputSource.DodgeTravelBeforeAttack(weapon), 1e-4f, weapon + ": dodge travel");
                Assert.AreEqual(ScriptedInputSource.StandoffMetres(weapon, ScriptedInputSource.KitCluster.DodgeAttack) + travel,
                    ScriptedInputSource.DodgeLaunchStandoffMetres(weapon), 1e-4f, weapon + ": launch distance");
                Assert.Less(ScriptedInputSource.DodgeAttackBufferPressTick, ScriptedInputSource.DodgeAttackEarliestTick,
                    weapon + ": the follow-up Light must be pressed inside the dodge so the state machine can hold it");
            }
        }

        // -----------------------------------------------------------------------------------------------------------
        // 2. Behaviour: the loop actually closes.
        // -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Proves the closed loop: started from the scene's 1.7 m spacing and driven through PlayerMotor's own
        /// accel/decel ramp, every gate reaches its target and every attack row fires within StandoffToleranceMetres of
        /// the standoff the gate before it asked for. Under the old open-loop Recentre the same model drifts inward on
        /// every cluster; here the error never grows.
        /// </summary>
        [Test]
        public void GatesWalkToTheStandoffAndEveryAttackFiresInsideTolerance()
        {
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                ScriptedInputSource kit = ScriptedInputSource.FullKit(weapon);
                FakeWorld world = new FakeWorld(ScriptedInputSource.EffigySeparationMetres, ScriptedInputSource.MoveSpeedMultiplierOf(weapon));
                world.Toll = 100f;
                long last;
                List<DrainedRow> rows = Run(kit, world, weapon, out last);

                Assert.AreEqual(kit.GateCount, kit.GateOutcomeCount, weapon + ": every gate must run");
                for (int i = 0; i < kit.GateOutcomeCount; i++)
                {
                    TimelineGateOutcome o = kit.GetGateOutcome(i);
                    Assert.AreEqual(TimelineGateResult.Reached, o.Result, weapon + ": gate '" + o.Label + "' did not reach its target (" + kit.DescribeGateOutcome(i) + ")");
                    if (o.Kind != TimelineGateKind.Separation) continue;
                    Assert.LessOrEqual(Mathf.Abs(o.Observed - o.Target), o.Tolerance + 1e-3f,
                        weapon + ": gate '" + o.Label + "' resolved at " + o.Observed + " m, target " + o.Target);
                    Assert.Less(o.WaitedTicks, ScriptedInputSource.SeparationBudgetTicks, weapon + ": gate '" + o.Label + "' used its whole budget");
                }

                // The FIRST attack press after each spacing gate — the cluster's beginning — must be inside that gate's
                // tolerance. Later presses of the same cluster deliberately drift inward by the attacks' own authored
                // motion; that half is asserted analytically in EveryClusterStandoffKeepsTheWholeClusterInsideItsContactWindow.
                int gate = 0;
                float target = 0f;
                float tolerance = 0f;
                bool armed = false;
                int checkedRows = 0;
                for (int i = 0; i < rows.Count; i++)
                {
                    DrainedRow row = rows[i];
                    while (gate < kit.GateOutcomeCount && kit.GetGateOutcome(gate).ResolvedTick <= row.Tick)
                    {
                        TimelineGateOutcome o = kit.GetGateOutcome(gate);
                        if (o.Kind == TimelineGateKind.Separation && !IsLaunchGate(o))
                        {
                            target = o.Target;
                            tolerance = o.Tolerance;
                            armed = true;
                        }
                        else if (IsLaunchGate(o)) armed = false;   // the dodge itself decides where the follow-up lands
                        gate++;
                    }
                    if (row.Phase != InputPhase.Pressed || !IsAttack(row.Action) || !armed) continue;
                    armed = false;                                 // only the cluster's opening press
                    checkedRows++;
                    Assert.LessOrEqual(Mathf.Abs(row.Separation - target), tolerance + 1e-3f,
                        weapon + ": " + row.Action + " at tick " + row.Tick + " opened its cluster at " + row.Separation + " m, standoff " + target);
                }
                Assert.GreaterOrEqual(checkedRows, 8, weapon + ": the kit should open at least eight asserted clusters");
            }
        }

        private static bool IsLaunchGate(TimelineGateOutcome o)
        {
            return o.Label != null && o.Label.StartsWith("launch.", StringComparison.Ordinal);
        }

        /// <summary>
        /// Proves the run still fits: the whole gated kit, walked from 1.7 m, finishes inside the durationTicks the
        /// catalog gives it. A kit that needs more time than its scenario allows is silently truncated on film.
        /// </summary>
        [Test]
        public void TheWalkedKitFinishesInsideTheScenarioDuration()
        {
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                ScriptedInputSource kit = ScriptedInputSource.FullKit(weapon);
                FakeWorld world = new FakeWorld(ScriptedInputSource.EffigySeparationMetres, ScriptedInputSource.MoveSpeedMultiplierOf(weapon));
                world.Toll = 100f;
                long last;
                List<DrainedRow> rows = Run(kit, world, weapon, out last);
                Assert.Greater(rows.Count, 20, weapon + ": the kit produced too few intents");
                int duration = ScriptedInputSource.FullKitDurationTicks(weapon);
                Assert.LessOrEqual(last, duration, weapon + ": the walked kit runs past durationTicks " + duration);
                Assert.LessOrEqual(kit.SlipTicks, ScriptedInputSource.SlipAllowanceTicks, weapon + ": slip exceeded the duration allowance");
            }
        }

        // -----------------------------------------------------------------------------------------------------------
        // 3. Failure is loud.
        // -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Proves a budget expiry is never silent: a kit that cannot move records BudgetExpired on its first gate, keeps
        /// counting failures, and puts them in the spacing JSON that ScenarioRunner writes beside the analysis (which is
        /// also what downgrades the run's exit code to Flags).
        /// </summary>
        [Test]
        public void AGateThatCannotReachItsTargetExpiresLoudly()
        {
            ScriptedInputSource kit = ScriptedInputSource.FullKit(WeaponId.VigilBlade);
            FakeWorld world = new FakeWorld(6.0f, 1f) { Frozen = true, Toll = 100f };
            long last;
            Run(kit, world, WeaponId.VigilBlade, out last);

            Assert.Greater(kit.FailedGateCount, 0, "a kit that never moves must fail its spacing gates");
            TimelineGateOutcome first = kit.GetGateOutcome(0);
            Assert.AreEqual(TimelineGateResult.BudgetExpired, first.Result);
            Assert.AreEqual(ScriptedInputSource.SeparationBudgetTicks, first.WaitedTicks, "the gate spends exactly its budget");
            Assert.AreEqual(6.0f, first.Observed, 1e-3f, "the outcome records what was actually measured");
            Assert.IsTrue(first.IsFailure);

            string json = kit.SpacingReportJson("player-vigil-full-kit", "vigil_blade");
            StringAssert.Contains(TimelineInputSource.SpacingSchema, json);
            StringAssert.Contains("BudgetExpired", json);
            StringAssert.Contains("\"worldViewBound\": true", json);
            StringAssert.Contains("approach.opening", json);
            StringAssert.Contains("BUDGET EXPIRED", kit.DescribeGateOutcome(0));

            // A view that is bound but can observe nothing (an actor went away mid-run) expires the same way rather
            // than quietly letting the rows through.
            ScriptedInputSource blindKit = ScriptedInputSource.FullKit(WeaponId.VigilBlade);
            FakeWorld blind = new FakeWorld(1.7f, 1f) { Blind = true, Frozen = true };
            Run(blindKit, blind, WeaponId.VigilBlade, out last);
            Assert.AreEqual(TimelineGateResult.BudgetExpired, blindKit.GetGateOutcome(0).Result);
            Assert.IsNaN(blindKit.GetGateOutcome(0).Observed, "nothing observable is reported as nothing, not as zero");
            StringAssert.Contains("observed n/a", blindKit.DescribeGateOutcome(0));
        }

        /// <summary>
        /// Proves the open-loop fallback is visible rather than pretended: with no world view every gate resolves
        /// OpenLoop, the timeline still drains in authored order with no slip, and the report says so.
        /// </summary>
        [Test]
        public void WithoutAWorldViewEveryGateReportsOpenLoop()
        {
            ScriptedInputSource kit = ScriptedInputSource.FullKit(WeaponId.GraveMaul);
            Assert.IsFalse(kit.HasWorld);
            InputIntent[] buffer = new InputIntent[16];
            for (long t = 0; t <= kit.LastTick + 5; t++)
            {
                kit.ForcedTick = t;
                int n;
                do
                {
                    n = kit.Drain(new Span<InputIntent>(buffer));
                    for (int i = 0; i < n; i++) Assert.AreEqual(t, buffer[i].ObservedTick);
                } while (n == buffer.Length);
            }
            Assert.AreEqual(kit.Count, kit.Cursor, "every row still drains");
            Assert.AreEqual(0L, kit.SlipTicks, "an open-loop gate consumes no extra ticks");
            Assert.AreEqual(kit.GateCount, kit.GateOutcomeCount);
            for (int i = 0; i < kit.GateOutcomeCount; i++)
            {
                Assert.AreEqual(TimelineGateResult.OpenLoop, kit.GetGateOutcome(i).Result);
                Assert.IsTrue(kit.GetGateOutcome(i).IsFailure, "open loop counts as a failure so the run is flagged");
            }
            StringAssert.Contains("\"worldViewBound\": false", kit.SpacingReportJson("player-maul-full-kit", "grave_maul"));
        }

        // -----------------------------------------------------------------------------------------------------------
        // 4. The Weapon Art is never pressed into a refusal.
        // -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Proves: with a Toll account below the Art's cost the WeaponArt press is DROPPED (the cycle-2 runs pressed it
        /// at 28 / 20 / 8 against a cost of 100 and put a refusal sound on film), the skip is recorded, and the run is
        /// flagged. With the seeded meter present the Art fires.
        /// </summary>
        [Test]
        public void TheWeaponArtIsSkippedWhenTheTollIsShortAndFiresWhenItIsNot()
        {
            ScriptedInputSource poor = ScriptedInputSource.FullKit(WeaponId.VigilBlade);
            FakeWorld hungry = new FakeWorld(ScriptedInputSource.EffigySeparationMetres, 1f) { Toll = 42f };
            long last;
            List<DrainedRow> poorRows = Run(poor, hungry, WeaponId.VigilBlade, out last);
            Assert.IsFalse(HasAction(poorRows, PlayerAction.WeaponArt), "a short Toll account must not press the Art");

            TimelineGateOutcome tollGate = FindGate(poor, TimelineGateKind.Toll);
            Assert.AreEqual(TimelineGateResult.BudgetExpired, tollGate.Result);
            Assert.AreEqual(ScriptedInputSource.WeaponArtTollCost, tollGate.Target, 1e-4f);
            Assert.AreEqual(42f, tollGate.Observed, 1e-3f);
            Assert.Greater(tollGate.RowsSkipped, 0, "the Art press and release are dropped, not fired");
            Assert.Greater(poor.FailedGateCount, 0, "a skipped Art flags the run");
            // Everything after the Art still runs: the kit does not lose its phial and lock-on rows.
            Assert.IsTrue(HasAction(poorRows, PlayerAction.Phial), "the phial still fires after a skipped Art");
            Assert.IsTrue(HasAction(poorRows, PlayerAction.HardLock), "lock-on still fires after a skipped Art");

            ScriptedInputSource rich = ScriptedInputSource.FullKit(WeaponId.VigilBlade);
            FakeWorld full = new FakeWorld(ScriptedInputSource.EffigySeparationMetres, 1f) { Toll = ScriptedInputSource.WeaponArtTollCost };
            List<DrainedRow> richRows = Run(rich, full, WeaponId.VigilBlade, out last);
            Assert.IsTrue(HasAction(richRows, PlayerAction.WeaponArt), "a full meter fires the Art");
            Assert.AreEqual(TimelineGateResult.Reached, FindGate(rich, TimelineGateKind.Toll).Result);
        }

        /// <summary>
        /// Proves the seeded Toll is exactly what the report claims: the three full-kit scenarios start at
        /// ScenarioCatalog.SeededArtToll, and that seed plus the whole earnable Toll against a frozen effigy
        /// (BALANCE §4: chain 8 + Break 20 + dodge follow-up 6) lands on the 100 the Art costs — no more, so every gain
        /// event is still published, and no less, so the Art is affordable.
        /// </summary>
        [Test]
        public void TheSeededTollIsStatedAndExactlyCoversTheArtWithTheEarnableToll()
        {
            const float chain = 8f, breakCaused = 20f, dodgeFollowUp = 6f;   // BALANCE §4, the only rules a frozen effigy allows
            Assert.AreEqual(ScriptedInputSource.WeaponArtTollCost,
                ScenarioCatalog.SeededArtToll + chain + breakCaused + dodgeFollowUp, 1e-4f,
                "the seed plus the earnable Toll must land exactly on the Art's cost");
            Assert.Less(ScenarioCatalog.SeededArtToll, ScriptedInputSource.WeaponArtTollCost,
                "the meter must still be able to move, or every Toll rule is unobservable again (fix wave 2, defect 11)");
            string[] names = { "player-vigil-full-kit", "player-maul-full-kit", "player-glaive-full-kit" };
            for (int i = 0; i < names.Length; i++)
            {
                ScenarioDefinition d = ScenarioCatalog.BuiltIn(names[i]);
                Assert.IsNotNull(d, names[i]);
                Assert.AreEqual(ScenarioCatalog.SeededArtToll, d.player.toll, 1e-4f, names[i] + " seeds the Toll");
            }
        }

        // -----------------------------------------------------------------------------------------------------------
        // 5. The chain presses belong to the weapon that swings them.
        // -----------------------------------------------------------------------------------------------------------

        // JsonUtility fills these by reflection; the initializers are only there to satisfy CS0649 under -WarnAsError.
        [Serializable] private sealed class JsonMotion { public float forward = 0f; }
        [Serializable] private sealed class JsonAttack { public string id = ""; public float comboStart = 0f; public float comboEnd = 0f; public float recoveryEnd = 0f; public float stamina = 0f; public JsonMotion motion = new JsonMotion(); }
        [Serializable] private sealed class JsonCatalog { public JsonAttack[] attacks = new JsonAttack[0]; }

        private static JsonCatalog LoadCatalog()
        {
            string path = Path.Combine(Application.dataPath, "Bellwrought", "Data", "Weapons", "attacks.json");
            Assert.IsTrue(File.Exists(path), "attacks.json is at " + path);
            JsonCatalog cat = JsonUtility.FromJson<JsonCatalog>(File.ReadAllText(path));
            Assert.IsNotNull(cat, "attacks.json parsed");
            Assert.IsNotNull(cat.attacks);
            return cat;
        }

        private static JsonAttack Find(JsonCatalog cat, string id)
        {
            for (int i = 0; i < cat.attacks.Length; i++) if (cat.attacks[i].id == id) return cat.attacks[i];
            Assert.Fail("attacks.json has no " + id);
            return null;
        }

        /// <summary>
        /// Proves the chain timing fix against the data, not against a copy of it: the offset from light-N to
        /// light-(N+1) sits inside the PRECEDING attack's own comboStart..comboEnd from attacks.json. The old script
        /// used 23 / 27 ticks for all three weapons, which is the glaive's window — the maul's chain was pressed 5 and
        /// 7 ticks before its own window opened and relied on the input buffer to survive.
        /// </summary>
        [Test]
        public void ChainPressesSitInsideEachWeaponsOwnComboWindow()
        {
            JsonCatalog cat = LoadCatalog();
            string[] tokens = { "vigil", "maul", "glaive" };
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                for (int stage = 1; stage <= 2; stage++)
                {
                    JsonAttack from = Find(cat, tokens[w] + ".light" + stage);
                    int offset = ScriptedInputSource.ComboPressOffsetTicks(weapon, stage);
                    float lo = from.comboStart * Sim.TickHz;
                    float hi = from.comboEnd * Sim.TickHz;
                    Assert.GreaterOrEqual(offset, lo, weapon + ": light" + (stage + 1) + " is pressed " + offset + " ticks in, before " + from.id + "'s combo window opens at " + lo);
                    Assert.LessOrEqual(offset, hi, weapon + ": light" + (stage + 1) + " is pressed " + offset + " ticks in, after " + from.id + "'s combo window closes at " + hi);
                }
            }
        }

        /// <summary>
        /// Proves the inward drift the standoffs budget for is the real one: ClusterAdvanceMetres is the sum of the
        /// authored `motion.forward` of the cluster's earlier attacks, straight out of attacks.json. If an attack's
        /// displacement is retuned, this fails and the standoffs have to be re-derived with it.
        /// </summary>
        [Test]
        public void ClusterAdvanceMatchesTheAuthoredAttackMotion()
        {
            JsonCatalog cat = LoadCatalog();
            string[] tokens = { "vigil", "maul", "glaive" };
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                float light1 = Find(cat, tokens[w] + ".light1").motion.forward;
                float light2 = Find(cat, tokens[w] + ".light2").motion.forward;
                Assert.AreEqual(light1, ScriptedInputSource.ClusterAdvanceMetres(weapon, ScriptedInputSource.KitCluster.Pair), 1e-4f, weapon + ": pair advance");
                Assert.AreEqual(light1 + light2, ScriptedInputSource.ClusterAdvanceMetres(weapon, ScriptedInputSource.KitCluster.Chain), 1e-4f, weapon + ": chain advance");
                Assert.AreEqual(light1 + light2, ScriptedInputSource.ClusterAdvanceMetres(weapon, ScriptedInputSource.KitCluster.Punish), 1e-4f, weapon + ": punish advance");
                Assert.AreEqual(0f, ScriptedInputSource.ClusterAdvanceMetres(weapon, ScriptedInputSource.KitCluster.Opener), 1e-4f, weapon + ": a single attack has no earlier advance");
            }
        }

        /// <summary>
        /// Proves the Break punish cluster is timed to the weapon that swings it and fits in the window it punishes:
        /// punish 2 sits in light1's combo window, punish 3 (a Heavy, which light2's cancel list does NOT allow, so the
        /// 12-tick heavy buffer cannot carry it) waits for light2's recovery to end, and the whole cluster fits inside
        /// the Practice Effigy's 2.4 s riposte window.
        /// </summary>
        [Test]
        public void ThePunishClusterIsTimedToTheWeaponAndFitsTheRiposteWindow()
        {
            JsonCatalog cat = LoadCatalog();
            string[] tokens = { "vigil", "maul", "glaive" };
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                JsonAttack light2 = Find(cat, tokens[w] + ".light2");
                int recovery = ScriptedInputSource.Light2RecoveryTicks(weapon);
                Assert.AreEqual(Mathf.RoundToInt(light2.recoveryEnd * Sim.TickHz), recovery, weapon + ": light2 recovery end");
                int span = ScriptedInputSource.ComboPressOffsetTicks(weapon, 1) + recovery;
                Assert.LessOrEqual(span, ScriptedInputSource.RiposteWindowTicks,
                    weapon + ": the punish cluster spans " + span + " ticks, past the " + ScriptedInputSource.RiposteWindowTicks + "-tick riposte window");
            }
        }

        /// <summary>
        /// Proves the stamina gates are not invented numbers: each cluster's authored cost is the sum of its attacks'
        /// `stamina` in attacks.json, so a gate waits for exactly what the cluster is about to spend and the kit never
        /// presses into a NoStamina refusal.
        /// </summary>
        [Test]
        public void StaminaGateCostsMatchTheCatalog()
        {
            JsonCatalog cat = LoadCatalog();
            string[] tokens = { "vigil", "maul", "glaive" };
            for (int w = 0; w < AllWeapons.Length; w++)
            {
                WeaponId weapon = AllWeapons[w];
                string t = tokens[w];
                float chain = Find(cat, t + ".light1").stamina + Find(cat, t + ".light2").stamina + Find(cat, t + ".light3").stamina;
                float punish = Find(cat, t + ".light1").stamina + Find(cat, t + ".light2").stamina + Find(cat, t + ".heavy").stamina;
                float charged = Find(cat, t + ".charged").stamina;
                Assert.AreEqual(chain, ScriptedInputSource.ChainStaminaCost(weapon), 1e-3f, weapon + ": full-chain stamina");
                Assert.AreEqual(punish, ScriptedInputSource.PunishStaminaCost(weapon), 1e-3f, weapon + ": punish-cluster stamina");
                Assert.AreEqual(charged, ScriptedInputSource.ChargedStaminaCost(weapon), 1e-3f, weapon + ": charged stamina");
                Assert.LessOrEqual(ScriptedInputSource.ChainStaminaCost(weapon), 100f, weapon + ": a cluster may not cost more than the bar holds");
                Assert.LessOrEqual(ScriptedInputSource.PunishStaminaCost(weapon), 100f, weapon + ": a cluster may not cost more than the bar holds");
            }
        }

        /// <summary>
        /// Proves the stamina gate actually holds the cluster: with an empty bar the chain does not fire until the bar
        /// refills at BALANCE §1's 30/s, and with a full bar it fires immediately.
        /// </summary>
        [Test]
        public void AStaminaGateHoldsTheClusterUntilTheBarCanPayForIt()
        {
            ScriptedInputSource kit = ScriptedInputSource.FullKit(WeaponId.GraveMaul);
            FakeWorld world = new FakeWorld(ScriptedInputSource.EffigySeparationMetres, ScriptedInputSource.MoveSpeedMultiplierOf(WeaponId.GraveMaul));
            world.Toll = 100f;
            world.Stamina = 10f;
            kit.AttachWorld(world);
            InputIntent[] buffer = new InputIntent[16];
            bool refilled = false;
            for (long t = 0; t <= kit.LastTick + kit.TotalGateBudgetTicks + 600; t++)
            {
                kit.ForcedTick = t;
                kit.Drain(new Span<InputIntent>(buffer));
                Vector3 move, aim; bool guard, heavy;
                kit.PollHeld(out move, out aim, out guard, out heavy);
                world.Step(move);
                // Regenerate only once the STAMINA gate is the thing holding the timeline, so the wait is attributable
                // to it and not to a spacing gate that happened to be steering at the same time.
                bool staminaGateIsNext = kit.GateOutcomeCount < kit.GateCount
                    && kit.GetGate(kit.GateOutcomeCount).Kind == TimelineGateKind.Stamina;
                if (!refilled && staminaGateIsNext && kit.GateBlocking) { world.Stamina = 100f; refilled = true; }
                if (kit.Cursor >= kit.Count && kit.GateOutcomeCount >= kit.GateCount) break;
            }
            Assert.IsTrue(refilled, "the run never reached a stamina gate");
            TimelineGateOutcome stamina = FindGate(kit, TimelineGateKind.Stamina);
            Assert.AreEqual(TimelineGateResult.Reached, stamina.Result, "the gate waits for the bar instead of pressing into a refusal");
            Assert.Greater(stamina.WaitedTicks, 0, "the gate held the cluster back while the bar was short");
            Assert.GreaterOrEqual(stamina.Observed, ScriptedInputSource.ChainStaminaCost(WeaponId.GraveMaul), "it resolved on a bar that can pay");
        }

        private static bool HasAction(List<DrainedRow> rows, PlayerAction action)
        {
            for (int i = 0; i < rows.Count; i++) if (rows[i].Action == action) return true;
            return false;
        }

        private static TimelineGateOutcome FindGate(ScriptedInputSource kit, TimelineGateKind kind)
        {
            for (int i = 0; i < kit.GateOutcomeCount; i++) if (kit.GetGateOutcome(i).Kind == kind) return kit.GetGateOutcome(i);
            Assert.Fail("no " + kind + " gate ran");
            return default(TimelineGateOutcome);
        }
    }
}
