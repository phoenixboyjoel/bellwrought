// Bellwrought.Tests.PlayMode.Capture â€” scenario invariants over the ledger, and the deterministic input sources:
// the same script (or the same .bwrec) drained through the clock produces an identical intent stream, row for row.
using System;
using System.Collections.Generic;
using Bellwrought.Capture;
using Bellwrought.Core;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    public sealed class ScenarioInvariantTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Boss = new CombatantId(2);

        private sealed class FakeCombatant : ICombatant
        {
            public CombatantId Id { get; set; }
            public Team Team => Team.Boss;
            public bool IsDead => false;
            public Vector3 SimPosition { get; set; }
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => SimPosition + Vector3.up;
            public bool IsInvulnerable(long tick) => false;
            public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => false;
            public int HurtboxCount => 0;
            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface) { capsule = default(Capsule); zone = HurtZone.Body; surface = SurfaceFamily.Iron; }
            public void GetBodyVolume(long tick, out Capsule capsule) { capsule = default(Capsule); }
        }

        private EventBus _bus;
        private EventLedger _ledger;
        private InvariantContext _ctx;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _ledger = new EventLedger(_bus, Player, Boss, "boss");
            _ctx = new InvariantContext { Ledger = _ledger };
        }

        [TearDown]
        public void TearDown()
        {
            _ledger.Dispose();
            _bus.Dispose();
        }

        private bool Check(ScenarioInvariant inv, long tick)
        {
            _bus.Flush();
            _ctx.Tick = tick;
            inv.Check(_ctx);
            bool v = inv.ViolatedThisTick;
            _ledger.EndTick(tick);
            return v;
        }

        [Test]
        public void OneHitPerInstance_FlagsSecondOutcomeForSamePair()
        {
            ScenarioInvariant inv = ScenarioInvariant.Create("OneHitPerInstance");
            inv.Begin(_ctx);
            AttackInstanceId a = AttackInstanceId.Mint(Player, 1);
            _bus.Publish(new HitLanded(1, a, Player, Boss, 0, 1f, 0f, HurtZone.Body, SurfaceFamily.Iron, Vector3.zero, Vector3.up, ReactionKind.None, InterruptClass.Light, 0f, 0f));
            Assert.IsFalse(Check(inv, 1));
            _bus.Publish(new Guarded(2, a, Player, new CombatantId(3), 1f, 5f, Vector3.zero, false));
            Assert.IsFalse(Check(inv, 2), "another target is a separate pair");
            _bus.Publish(new HitLanded(3, a, Player, Boss, 0, 1f, 0f, HurtZone.Body, SurfaceFamily.Iron, Vector3.zero, Vector3.up, ReactionKind.None, InterruptClass.Light, 0f, 0f));
            Assert.IsTrue(Check(inv, 3), "second outcome for the same instance + target");
            Assert.AreEqual("DOUBLE_HIT", inv.Flag);
            Assert.AreEqual(1, inv.Violations);
        }

        [Test]
        public void HitStopDrift_FlagsRequestsNotOnOutcomeTickOrNext()
        {
            ScenarioInvariant inv = ScenarioInvariant.Create("HitStopDrift");
            inv.Begin(_ctx);
            _bus.Publish(new HitStopRequested(1, 0.05f, 1));
            Assert.IsTrue(Check(inv, 1), "hit-stop without any outcome");
            AttackInstanceId a = AttackInstanceId.Mint(Player, 2);
            _bus.Publish(new HitLanded(5, a, Player, Boss, 0, 1f, 0f, HurtZone.Body, SurfaceFamily.Iron, Vector3.zero, Vector3.up, ReactionKind.None, InterruptClass.Light, 0.05f, 0f));
            _bus.Publish(new HitStopRequested(5, 0.05f, 1));
            Assert.IsFalse(Check(inv, 5), "same tick");
            _bus.Publish(new HitStopRequested(6, 0.05f, 1));
            Assert.IsFalse(Check(inv, 6), "one tick after");
            _bus.Publish(new HitStopRequested(8, 0.05f, 1));
            Assert.IsTrue(Check(inv, 8), "three ticks after");
        }

        [Test]
        public void NoBranchSwitch_FlagsADifferentAttackAfterTheTell()
        {
            ScenarioInvariant inv = ScenarioInvariant.Create("NoBranchSwitch");
            inv.Begin(_ctx);
            _bus.Publish(new TelegraphStarted(10, Boss, 111, 9, "cue", Vector3.zero, AccessibilityTag.None, CueSeverity.Medium));
            Assert.IsFalse(Check(inv, 10));
            _bus.Publish(new AttackStarted(20, Boss, 111, AttackInstanceId.Mint(Boss, 1), 0f));
            Assert.IsFalse(Check(inv, 20), "same attack id");
            _bus.Publish(new AttackStarted(21, Boss, 222, AttackInstanceId.Mint(Boss, 2), 0f));
            Assert.IsTrue(Check(inv, 21), "a different attack id after the tell is a branch switch");
            _bus.Publish(new BossStateChanged(30, Boss, BossState.Attack, BossState.Recover, StaggerKind.Break));
            Assert.IsFalse(Check(inv, 30));
            _bus.Publish(new AttackStarted(31, Boss, 333, AttackInstanceId.Mint(Boss, 3), 0f));
            Assert.IsFalse(Check(inv, 31), "released at Recover");
            Assert.AreEqual("BRANCH_SWITCH", inv.Flag);
        }

        [Test]
        public void TickMonotonic_RangeChecks_AndTeleport()
        {
            ScenarioInvariant mono = ScenarioInvariant.Create("TickMonotonic");
            mono.Begin(_ctx);
            Assert.IsFalse(Check(mono, 0));
            Assert.IsFalse(Check(mono, 1));
            Assert.IsTrue(Check(mono, 3), "skipped tick 2");

            ScenarioInvariant health = ScenarioInvariant.Create("HealthNeverBelowZero");
            _bus.Publish(new HealthChanged(4, Player, 5f, -1f, HealthSource.Hit));
            Assert.IsTrue(Check(health, 4));
            ScenarioInvariant stamina = ScenarioInvariant.Create("StaminaInRange");
            _bus.Publish(new StaminaChanged(5, Player, 100f, 130f, StaminaSource.Regen, false));
            Assert.IsTrue(Check(stamina, 5));
            ScenarioInvariant toll = ScenarioInvariant.Create("TollInRange");
            _bus.Publish(new TollChanged(6, 90f, 100f, TollSource.Break, 100));
            Assert.IsFalse(Check(toll, 6));

            ScenarioInvariant tele = ScenarioInvariant.Create("NoTeleport");
            FakeCombatant p = new FakeCombatant { Id = Player, SimPosition = Vector3.zero };
            _ctx.Player = p;
            tele.Begin(_ctx);
            Assert.IsFalse(Check(tele, 7));
            p.SimPosition = new Vector3(0.08f, 0f, 0f);
            Assert.IsFalse(Check(tele, 8), "a dodge step is fine");
            p.SimPosition = new Vector3(3f, 0f, 0f);
            Assert.IsTrue(Check(tele, 9), "3 m in one tick is a teleport");
            Assert.IsNull(ScenarioInvariant.Create("NoSuchInvariant"));
            List<string> unknown = new List<string>();
            ScenarioInvariant[] all = ScenarioInvariant.CreateAll(new[] { "TickMonotonic", "Bogus" }, unknown);
            Assert.AreEqual(1, all.Length);
            CollectionAssert.AreEqual(new[] { "Bogus" }, unknown);
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class TimelineInputSourceTests
    {
        private struct Row
        {
            public long Tick, Press, Observed;
            public PlayerAction Action;
            public InputPhase Phase;
            public Vector3 Move, Aim;
            public bool Guard, Heavy;
        }

        private static List<Row> DrainAll(TimelineInputSource src, long untilTick, int spanSize)
        {
            List<Row> rows = new List<Row>();
            InputIntent[] buffer = new InputIntent[spanSize];
            for (long t = 0; t <= untilTick; t++)
            {
                src.ForcedTick = t;
                int n;
                do
                {
                    n = src.Drain(new Span<InputIntent>(buffer));
                    for (int i = 0; i < n; i++)
                    {
                        InputIntent it = buffer[i];
                        rows.Add(new Row { Tick = t, Press = it.PressTick, Observed = it.ObservedTick, Action = it.Action, Phase = it.Phase, Move = it.MoveWorld, Aim = it.AimWorld, Guard = it.GuardHeld, Heavy = it.HeavyHeld });
                        Assert.IsTrue(it.IsRecordedPlayback);
                        Assert.AreEqual(t, it.ObservedTick);
                        Assert.LessOrEqual(it.PressTick, it.ObservedTick);
                    }
                } while (n == spanSize);
            }
            return rows;
        }

        private static void AssertSame(List<Row> a, List<Row> b)
        {
            Assert.AreEqual(a.Count, b.Count, "row count");
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].Tick, b[i].Tick, "tick at " + i);
                Assert.AreEqual(a[i].Press, b[i].Press, "press at " + i);
                Assert.AreEqual(a[i].Action, b[i].Action, "action at " + i);
                Assert.AreEqual(a[i].Phase, b[i].Phase, "phase at " + i);
                Assert.AreEqual(a[i].Move, b[i].Move, "move at " + i);
                Assert.AreEqual(a[i].Aim, b[i].Aim, "aim at " + i);
                Assert.AreEqual(a[i].Guard, b[i].Guard, "guard at " + i);
                Assert.AreEqual(a[i].Heavy, b[i].Heavy, "heavy at " + i);
            }
        }

        [Test]
        public void SameScript_ProducesIdenticalIntentStreams_AndHashes()
        {
            ScriptedInputSource a = ScriptedInputSource.FullKit();
            ScriptedInputSource b = ScriptedInputSource.FullKit();
            Assert.Greater(a.Count, 20);
            Assert.AreEqual(a.ContentHash(), b.ContentHash());
            // Gates resolve one per tick, so the tail emits after LastTick; drain the same horizon the scenario's
            // own duration allows (FullKitDurationTicks includes SlipAllowanceTicks) or the last rows are lost.
            int horizon = ScriptedInputSource.DefaultGapTicks * 2 + ScriptedInputSource.SlipAllowanceTicks + 5;
            List<Row> ra = DrainAll(a, a.LastTick + horizon, 16);
            List<Row> rb = DrainAll(b, b.LastTick + horizon, 16);
            AssertSame(ra, rb);
            Assert.AreEqual(a.DrainedIntents, b.DrainedIntents);
            Assert.Greater(a.DrainedIntents, 20);
            Assert.AreEqual(a.Count, a.Cursor, "every row consumed");
            // B9: durationTicks carries an allowance for gates that take longer than their authored settle pause, so a
            // closed-loop run that has to walk further than expected is not truncated mid-kit.
            Assert.AreEqual(ScriptedInputSource.FullKitDurationTicks(),
                (int)(a.LastTick + ScriptedInputSource.DefaultGapTicks * 2 + ScriptedInputSource.SlipAllowanceTicks));
            bool sawHeavyHold = false, sawGuardHold = false, sawLock = false;
            for (int i = 0; i < ra.Count; i++)
            {
                if (ra[i].Action == PlayerAction.Heavy && ra[i].Phase == InputPhase.Pressed && ra[i].Heavy) sawHeavyHold = true;
                if (ra[i].Action == PlayerAction.Guard && ra[i].Guard) sawGuardHold = true;
                if (ra[i].Action == PlayerAction.HardLock) sawLock = true;
            }
            Assert.IsTrue(sawHeavyHold && sawGuardHold && sawLock, "the full kit covers charged heavy, guard hold and lock-on");
            // The Weapon Art is guarded by a Toll gate, and a gate that cannot be evaluated skips the rows it guards, so
            // the press is deliberately absent from a worldless drain rather than fired into a refusal. Assert the kit
            // AUTHORS it; that it actually fires is a capture-time fact, proven by the Art appearing in the hit table.
            bool authoredArt = false;
            for (int i = 0; i < a.Count; i++) if (a.Get(i).Action == PlayerAction.WeaponArt) { authoredArt = true; break; }
            Assert.IsTrue(authoredArt, "the full kit authors a Weapon Art press");
        }

        [Test]
        public void SpanCapacity_PreservesOrderAcrossDrains()
        {
            ScriptedInputSource wide = ScriptedInputSource.FullKit();
            ScriptedInputSource narrow = ScriptedInputSource.FullKit();
            List<Row> a = DrainAll(wide, wide.LastTick + 5, 16);
            List<Row> b = DrainAll(narrow, narrow.LastTick + 5, 1);
            AssertSame(a, b);
        }

        [Test]
        public void RecordRoundTrip_IsStableAndReplaysIdentically()
        {
            ScriptedInputSource script = ScriptedInputSource.FullKit();
            TimedIntent[] rows = new TimedIntent[script.Count];
            for (int i = 0; i < rows.Length; i++) rows[i] = script.Get(i);
            RecordedInputSource rec = RecordedInputSource.FromRows(77u, rows);
            Assert.AreEqual(77u, rec.Seed);
            // A .bwrec is rows only: it carries none of the script's spacing gates, so the row hash is what round-trips.
            Assert.AreEqual(script.RowContentHash(), rec.RowContentHash(), "same rows, same hash");
            Assert.AreEqual(0, rec.GateCount, "a recording carries no gates; replaying one is always open loop");
            Assert.AreNotEqual(script.ContentHash(), rec.ContentHash(), "the full content hash includes the gates the recording dropped");
            string json = rec.ToJson();
            Assert.IsTrue(json.Contains(RecordedInputSource.Schema));
            RecordedInputSource back = RecordedInputSource.FromJson(json);
            Assert.AreEqual(rec.ContentHash(), back.ContentHash());
            Assert.AreEqual(json, back.ToJson(), "serialization is stable");
            // The recording is gateless by construction (asserted above), so drain it against its own JSON round trip.
            // Script-to-recording row equality is what RowContentHash proves; a gated script emits gate steering rows
            // that a recording legitimately does not have.
            AssertSame(DrainAll(rec, rec.LastTick + 5, 16), DrainAll(back, back.LastTick + 5, 16));
            Assert.Throws<System.IO.InvalidDataException>(() => RecordedInputSource.FromJson("{\"schema\":\"wrong\",\"seed\":1,\"rows\":[]}"));
            Assert.Throws<System.IO.InvalidDataException>(() => RecordedInputSource.FromJson("{\"schema\":\"" + RecordedInputSource.Schema + "\",\"seed\":1,\"rows\":[{\"tick\":1,\"action\":\"Nope\",\"phase\":\"Pressed\"}]}"));
        }

        [Test]
        public void HeldRows_UpdatePollWithoutEmitting_AndResetRewinds()
        {
            RecordedInputSource src = RecordedInputSource.FromRows(1u, new[]
            {
                new TimedIntent(0, PlayerAction.Interact, InputPhase.Held, new Vector3(1f, 0f, 0f), Vector3.forward, false, false, true),
                new TimedIntent(5, PlayerAction.Light, InputPhase.Pressed, new Vector3(1f, 0f, 0f), Vector3.forward, false, false, false),
                new TimedIntent(2, PlayerAction.Guard, InputPhase.Pressed, Vector3.zero, Vector3.back, true, false, false),
            });
            Assert.AreEqual(2, src.Get(1).Tick, "rows are sorted by tick");
            InputIntent[] buf = new InputIntent[4];
            src.ForcedTick = 0;
            Assert.AreEqual(0, src.Drain(new Span<InputIntent>(buf)), "held-only row emits nothing");
            Vector3 move, aim; bool guard, heavy;
            src.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(new Vector3(1f, 0f, 0f), move);
            src.ForcedTick = 3;
            Assert.AreEqual(1, src.Drain(new Span<InputIntent>(buf)));
            Assert.AreEqual(PlayerAction.Guard, buf[0].Action);
            Assert.AreEqual(2, buf[0].PressTick);
            Assert.AreEqual(3, buf[0].ObservedTick, "late drain keeps the authored press tick");
            src.PollHeld(out move, out aim, out guard, out heavy);
            Assert.IsTrue(guard);
            Assert.AreEqual(Vector3.back, aim);
            src.ForcedTick = 10;
            Assert.AreEqual(1, src.Drain(new Span<InputIntent>(buf)));
            Assert.AreEqual(2, src.DrainedIntents);
            src.Reset();
            Assert.AreEqual(0, src.Cursor);
            Assert.AreEqual(0, src.DrainedIntents);
            src.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(Vector3.zero, move);
            Assert.IsFalse(guard);
        }

        [Test]
        public void LoopAndIdle_AreDeterministicAndScenarioSelected()
        {
            ScriptedInputSource loop = ScriptedInputSource.Loop(600, 90);
            Assert.AreEqual(1 + 2 * 6, loop.Count, "held row + 6 press/release pairs at 60,150,...,510");
            Assert.AreEqual(ScriptedInputSource.Loop(600, 90).ContentHash(), loop.ContentHash());
            Assert.AreEqual(1, ScriptedInputSource.Idle().Count);
            ScenarioDefinition full = ScenarioCatalog.BuiltIn("player-vigil-full-kit");
            Assert.Greater(ScriptedInputSource.ForScenario(full).Count, 20);
            ScenarioDefinition mem = ScenarioCatalog.BuiltIn("memory-30-minute");
            Assert.Greater(ScriptedInputSource.ForScenario(mem).Count, 1000);
            ScenarioDefinition boss = ScenarioCatalog.BuiltIn("morrowfang-phase1-all-attacks");
            Assert.AreEqual(1, ScriptedInputSource.ForScenario(boss).Count, "boss scenarios stand still");
        }

        [Test]
        public void AttachedToTheClock_DrainsAtTheAuthoritativeTick()
        {
            CombatClock clock = new CombatClock(1u);
            ScriptedInputSource src = ScriptedInputSource.Loop(300, 90);
            src.Attach(clock);
            InputIntent[] buf = new InputIntent[4];
            int emitted = 0;
            for (int i = 0; i < 200; i++)
            {
                clock.BeginTick();
                emitted += src.Drain(new Span<InputIntent>(buf));
                clock.EndTick();
            }
            Assert.AreEqual(4, emitted, "presses at 60 and 150 with their releases inside 200 ticks");
        }
    }
}
