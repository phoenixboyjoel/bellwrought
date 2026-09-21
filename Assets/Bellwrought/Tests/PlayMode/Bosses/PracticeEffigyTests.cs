// Bellwrought.Tests.PlayMode.Bosses — the Break dummy as a real component under the real SimulationDriver (GOALS F1 "Break
// Dummy: IDamageable/IBreakable target with guard pressure, Break window, and posture recovery"). Ticks are stepped through
// ICombatClockControl.Step so no wall time is involved; events are observed through the driver's EventBus.
//
// D-6 (Wave D): HitboxActivated / HitboxDeactivated are published by HitDetection now, not by the attacker, so that the
// event means "a capsule is being swept" instead of "an attacker believes it is swinging" - the effigy used to announce
// a hitbox that nothing in the game ever swept. The fixture therefore carries a real CombatWorld, and the swing test
// registers the effigy with it, which is what makes the measured window the swept one.
using System.Collections;
using Bellwrought;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Tests.Combat.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Bosses
{
    [TestFixture]
    [Category("F1")]
    [Category("Boss")]
    public sealed class PracticeEffigyTests
    {
        private GameObject _driverGo;
        private GameObject _effigyGo;
        private SimulationDriver _driver;
        private CombatWorld _world;
        private PracticeEffigy _effigy;
        private PracticeEffigyDefinition _def;

        [SetUp]
        public void SetUp()
        {
            _driverGo = new GameObject("SimulationDriver");
            _driverGo.SetActive(false);
            _driver = _driverGo.AddComponent<SimulationDriver>();
            _world = _driverGo.AddComponent<CombatWorld>();
            _world.Bind(_driver, CombatHarness.SharedCatalog.Rules, new PlanarFakeWorldQuery(),
                PlanarFakeWorldQuery.SolidMask, PlanarFakeWorldQuery.LowMask);
            _driverGo.SetActive(true);
            _def = ScriptableObject.CreateInstance<PracticeEffigyDefinition>();
            _effigyGo = new GameObject("PracticeEffigy");
            _effigyGo.SetActive(false);
            _effigy = _effigyGo.AddComponent<PracticeEffigy>();
            _effigy.SetDefinition(_def, 2);
            _effigyGo.SetActive(true);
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
            HurtZone zone = _def.hurtboxes[hurtbox].zone;
            return new HitContext(_driver.Clock.Tick, inst, new CombatantId(1), _effigy.Id, StableHash.Of(attackId), 0f, zone, _def.hurtboxes[hurtbox].surface, ContactBand.Blade,
                _effigy.SimPosition + new Vector3(0f, 1f, 1f), Vector3.forward, hurtbox);
        }

        [UnityTest]
        public IEnumerator Effigy_ImplementsTheTargetContracts_AndIsBound()
        {
            yield return null;
            Assert.IsTrue(_effigy.IsBound);
            Assert.IsInstanceOf<IDamageable>(_effigy);
            Assert.IsInstanceOf<IBreakable>(_effigy);
            Assert.IsInstanceOf<IHitReceiver>(_effigy);
            Assert.IsInstanceOf<ILockTarget>(_effigy);
            Assert.IsInstanceOf<IAttackSource>(_effigy);
            Assert.IsInstanceOf<IEncounterReset>(_effigy);
            Assert.AreEqual(Team.Boss, _effigy.Team);
            Assert.AreEqual(3, _effigy.HurtboxCount);
            Assert.AreEqual(1, _driver.RegisteredCount(SimulationPhase.BossBrains));
            Capsule c; HurtZone z; SurfaceFamily s;
            _effigy.GetHurtbox(2, 0, 0f, out c, out z, out s);
            Assert.AreEqual(HurtZone.Head, z);
            Assert.AreEqual(SurfaceFamily.Brass, s);
            Assert.Greater(c.A.y, 1.5f, "crown capsule sits above the body");
            DamageReason reason;
            Assert.IsTrue(_effigy.PreFilter(new HitRequest(), out reason));
            Assert.AreEqual(DamageReason.Ok, reason);
        }

        [UnityTest]
        public IEnumerator Break_ThresholdOpensWindow_ThenPostureRecoversPerBalance()
        {
            yield return null;
            int breakOccurred = 0, breakEnded = 0, meterChanged = 0;
            float punishSeconds = 0f;
            using (_driver.Events.Subscribe<BreakOccurred>(e => { breakOccurred++; punishSeconds = e.PunishSeconds; }))
            using (_driver.Events.Subscribe<BreakEnded>(e => breakEnded++))
            using (_driver.Events.Subscribe<BreakMeterChanged>(e => meterChanged++))
            {
                HitContext ctx = Hit(1, "maul.heavy", 1u);
                Assert.AreEqual(200f, _effigy.ApplyBreak(200f, in ctx));
                Assert.IsFalse(_effigy.BreakLocked);
                ctx = Hit(1, "maul.heavy", 2u);
                Assert.AreEqual(55f, _effigy.ApplyBreak(96f, in ctx), "clamped to the 255 threshold");
                Assert.IsTrue(_effigy.BreakLocked, "no chain-Break");
                Assert.AreEqual(EffigyAttackPhase.Stagger, _effigy.AttackPhase);
                _driver.ClockControl.Step(1);
                Assert.AreEqual(1, breakOccurred, "exactly one BreakOccurred");
                Assert.AreEqual(2, meterChanged);
                Assert.AreEqual(2.4f, punishSeconds, 1e-4f, "riposte 2.4 s (inside BALANCE §4 2.0–3.5)");

                int stagger = Sim.TicksFromSeconds(_def.breakProfile.breakStaggerSeconds);
                _driver.ClockControl.Step(stagger);
                Assert.AreEqual(EffigyAttackPhase.Riposte, _effigy.AttackPhase);
                Assert.AreEqual(1.15f, _effigy.ZoneMultiplier(HurtZone.Head).Health, 1e-5f, "head 1.15× in the first 1.4 s of the window");
                Assert.AreEqual(1f, _effigy.ZoneMultiplier(HurtZone.Body).Health);
                Assert.AreEqual(0f, _effigy.ApplyBreak(50f, in ctx), "meter locked during the window");

                int riposte = Sim.TicksFromSeconds(_def.breakProfile.riposteSeconds);
                _driver.ClockControl.Step(riposte);
                Assert.AreEqual(EffigyAttackPhase.Recover, _effigy.AttackPhase);
                Assert.AreEqual(1, breakEnded);
                Assert.AreEqual(0f, _effigy.BreakMeter, "posture reset at window end");
                _driver.ClockControl.Step(Sim.TicksFromSeconds(_def.breakProfile.getUpSeconds));
                Assert.AreEqual(EffigyAttackPhase.Idle, _effigy.AttackPhase);
                Assert.IsFalse(_effigy.BreakLocked);

                // recovery: 60 Break, then 3.0 s without Break damage, then 30/s
                ctx = Hit(1, "vigil.heavy", 3u);
                Assert.AreEqual(60f, _effigy.ApplyBreak(60f, in ctx));
                _driver.ClockControl.Step(Sim.TicksFromSeconds(3.0f) - 1);
                Assert.AreEqual(60f, _effigy.BreakMeter, 1e-4f, "no recovery inside the 3.0 s delay");
                _driver.ClockControl.Step(60);
                Assert.AreEqual(30f, _effigy.BreakMeter, 0.6f, "≈30 recovered in the next second");
            }
        }

        [UnityTest]
        public IEnumerator Damage_ClampsAtOneHp_AndGuardingTargetDrainsTheGuardMeter()
        {
            yield return null;
            HitContext ctx = Hit(1, "vigil.heavy", 1u);
            DamageResult r = _effigy.ApplyHealthDamage(5000f, in ctx);
            Assert.AreEqual(999f, r.HealthApplied, "a dummy stops at 1 HP");
            Assert.AreEqual(1f, _effigy.Health);
            Assert.IsFalse(_effigy.IsDead);
            _effigy.ResetEncounter(1u);
            Assert.AreEqual(1000f, _effigy.Health);

            _effigy.SetBehaviour(EffigyBehaviour.Guarding);
            Assert.AreEqual(110f, _effigy.GuardModel.Meter);
            ctx = Hit(1, "maul.heavy", 2u);   // frontal (point at +Z, effigy faces +Z)
            r = _effigy.ApplyHealthDamage(70f, in ctx);
            Assert.AreEqual(14f, r.HealthApplied, 1e-4f, "20% residual on a guarded hit");
            Assert.AreEqual(56f, r.OverflowDiscarded, 1e-4f, "prevented amount reported");
            Assert.AreEqual(DamageReason.ArmorAbsorbed, r.Reason);
            Assert.AreEqual(80f, _effigy.GuardModel.Meter, "heavy = 30 guard damage (D-009)");
            for (uint i = 3; i <= 5; i++) { ctx = Hit(1, "maul.heavy", i); _effigy.ApplyHealthDamage(70f, in ctx); }
            Assert.IsTrue(_effigy.GuardModel.Broken, "110 − 4 × 30 → guard broken");
            Assert.AreEqual(EffigyAttackPhase.GuardBroken, _effigy.AttackPhase);
            ctx = Hit(1, "vigil.light1", 6u);
            r = _effigy.ApplyHealthDamage(22f, in ctx);
            Assert.AreEqual(22f, r.HealthApplied, "guard broken: full damage lands");
            Assert.AreEqual(DamageReason.Ok, r.Reason);
        }

        [UnityTest]
        public IEnumerator TelegraphedSwing_TellLengthIsMeasurable_AndHitboxActivatesOnce()
        {
            yield return null;
            long tellTick = -1, activeTick = -1, deactivateTick = -1;
            int activations = 0;
            using (_driver.Events.Subscribe<TelegraphStarted>(e => tellTick = e.Tick))
            using (_driver.Events.Subscribe<HitboxActivated>(e => { activations++; activeTick = e.Tick; }))
            using (_driver.Events.Subscribe<HitboxDeactivated>(e => deactivateTick = e.Tick))
            {
                _world.Register(_effigy);   // only a swept capsule announces itself (D-6)
                _def.swingTellSeconds = 0.6f;
                _def.swingIntervalSeconds = 1.0f;
                _effigy.SetBehaviour(EffigyBehaviour.TelegraphedSwing);
                int interval = Sim.TicksFromSeconds(1.0f), tell = Sim.TicksFromSeconds(0.6f), active = Sim.TicksFromSeconds(_def.swingActiveSeconds);
                _driver.ClockControl.Step(interval + tell + active + 2);
                Assert.AreEqual(1, activations, "one active window per swing");
                Assert.AreEqual(tell, activeTick - tellTick, "tell length in ticks matches the definition (reaction window is measurable)");
                Assert.AreEqual(active, deactivateTick - activeTick, "active window length");
                ActiveAttackView view;
                Assert.IsFalse(_effigy.TryGetActiveAttack(out view), "window closed");
                Assert.AreEqual(1, _effigy.AuditLog.Count, "one audit row per swing for the F1 overlay");
                SelectionRecord rec;
                Assert.IsTrue(_effigy.AuditLog.TryGetLatest(out rec));
                Assert.AreEqual(tellTick, rec.TellStartTick);
                Assert.AreEqual(StableHash.Of(PracticeEffigyDefinition.SwingAttackId), rec.BranchIdHash);
            }
        }

        [UnityTest]
        public IEnumerator PerfectGuardTrainer_ExposesNextActiveTick_AndIsDeflectable()
        {
            yield return null;
            _effigy.SetBehaviour(EffigyBehaviour.PerfectGuardTrainer);
            long now = _driver.Clock.Tick;
            long expected = now + Sim.TicksFromSeconds(_def.trainerIntervalSeconds) + Sim.TicksFromSeconds(_def.trainerTellSeconds);
            Assert.AreEqual(expected, _effigy.NextActiveStartTick);
            _driver.ClockControl.Step((int)(expected - now));
            Assert.AreEqual(EffigyAttackPhase.Active, _effigy.AttackPhase);
            DeflectableBy d; DamageClass dc; InterruptClass ic;
            Assert.IsTrue(_effigy.TryGetActiveStepFacts(out d, out dc, out ic));
            Assert.AreEqual(DeflectableBy.PerfectGuard, d, "trainer swings are always deflectable");
            Assert.AreEqual(1, _effigy.ActiveHitShapeCount);
            Capsule c; ContactBand band;
            _effigy.GetActiveHitShape(0, _driver.Clock.Tick, 0f, out c, out band);
            Assert.Greater(Vector3.Distance(c.A, c.B), 1.5f, "sweep capsule spans the authored reach");
        }
    }
}
