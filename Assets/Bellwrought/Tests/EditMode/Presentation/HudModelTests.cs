// Bellwrought.Tests.EditMode.Presentation — the HUD model is fed only by presentation events on the Core EventBus
// (SHARED_CONTRACTS §1: UI subscribes, never mutates). No scene, no MonoBehaviour: pure event → state binding.
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class HudModelTests
    {
        private static readonly CombatantId PlayerId = new CombatantId(1);
        private static readonly CombatantId TargetId = new CombatantId(2);

        private EventBus _bus;
        private HudModel _model;

        [SetUp]
        public void SetUp()
        {
            _bus = new EventBus();
            _model = new HudModel(_bus, PlayerId, TargetId, "Practice Effigy");
            _model.SetPlayerMaxima(100f, 100f, 100f);
            _model.SetTarget(TargetId, "Practice Effigy", 1000f, 255f);
        }

        [TearDown]
        public void TearDown()
        {
            _model.Dispose();
            _bus.Dispose();
        }

        private void Publish<T>(T evt) where T : struct, ICombatEvent
        {
            _bus.Publish(in evt);
            _bus.Flush();
        }

        [Test]
        public void PlayerHealthStaminaTollPhials_FollowEvents_AndVersionMoves()
        {
            int v0 = _model.Version;
            Publish(new HealthChanged(10, PlayerId, 100f, 64f, HealthSource.Hit));
            Assert.AreEqual(0.64f, _model.Health01, 1e-4f);
            Assert.Greater(_model.Version, v0);

            Publish(new StaminaChanged(11, PlayerId, 100f, 30f, StaminaSource.Action, false));
            Assert.AreEqual(0.30f, _model.Stamina01, 1e-4f);
            Assert.IsFalse(_model.Exhausted);
            Publish(new StaminaChanged(12, PlayerId, 30f, 0f, StaminaSource.Exhaustion, true));
            Assert.IsTrue(_model.Exhausted);
            Assert.AreEqual(0f, _model.Stamina01, 1e-4f);

            Publish(new TollChanged(13, 0f, 50f, TollSource.LightChain, 50));
            Assert.AreEqual(0.5f, _model.Toll01, 1e-4f);
            Assert.AreEqual(50, _model.TollThreshold);
            Assert.IsFalse(_model.ArtReady);
            Publish(new TollChanged(14, 50f, 100f, TollSource.PerfectGuard, 100));
            Assert.IsTrue(_model.ArtReady, "Toll 100 arms the Art glyph");
            Assert.AreEqual(100, _model.TollThreshold);

            Publish(new PhialEvent(15, PhialPhase.Applied, 2, 40f));
            Assert.AreEqual(2, _model.Phials);
            Publish(new PhialEvent(16, PhialPhase.Applied, -3, 0f));
            Assert.AreEqual(0, _model.Phials, "negative charges clamp to zero");

            Publish(new WeaponArtStarted(17, WeaponId.GraveMaul, 1));
            Assert.IsTrue(_model.ArtActive);
            Assert.AreEqual(WeaponId.GraveMaul, _model.Weapon);
            Publish(new WeaponArtResolved(18, WeaponId.GraveMaul, WeaponArtResult.LandedDirect));
            Assert.IsFalse(_model.ArtActive);
        }

        [Test]
        public void Values_AreClampedTo01()
        {
            Publish(new HealthChanged(1, PlayerId, 100f, 140f, HealthSource.Phial));
            Assert.AreEqual(1f, _model.Health01);
            Publish(new HealthChanged(2, PlayerId, 100f, -5f, HealthSource.Hit));
            Assert.AreEqual(0f, _model.Health01);
            Publish(new TollChanged(3, 0f, 250f, TollSource.Break, 0));
            Assert.AreEqual(1f, _model.Toll01);
        }

        [Test]
        public void GuardBreak_PlayerState_AndDeath_FollowEvents()
        {
            Publish(new GuardBroken(20, PlayerId, AttackInstanceId.Mint(TargetId, 1)));
            Assert.IsTrue(_model.GuardBroken);
            Publish(new PlayerStateChanged(21, PlayerState.GuardBreak, PlayerState.Locomotion, 0, AttackInstanceId.None, Vector3.forward));
            Assert.IsFalse(_model.GuardBroken, "leaving GuardBreak clears the indicator");
            Assert.AreEqual(PlayerState.Locomotion, _model.State);
            Publish(new PlayerStateChanged(22, PlayerState.Locomotion, PlayerState.GuardLoop, 0, AttackInstanceId.None, Vector3.forward));
            Assert.IsTrue(_model.GuardActive);
            Assert.IsFalse(_model.PlayerDead);
            Publish(new Died(23, PlayerId, TargetId, 0));
            Assert.IsTrue(_model.PlayerDead);
            Assert.AreEqual(0f, _model.Health01);
        }

        [Test]
        public void TargetHealthBreakPhase_FollowEvents()
        {
            Assert.IsTrue(_model.HasTarget);
            Assert.AreEqual("Practice Effigy", _model.TargetName);
            Publish(new HealthChanged(30, TargetId, 1000f, 500f, HealthSource.Hit));
            Assert.AreEqual(0.5f, _model.TargetHealth01, 1e-4f);

            Assert.IsFalse(_model.TargetBreakRevealed);
            Publish(new BreakMeterChanged(31, TargetId, 102f, 255f, true));
            Assert.IsTrue(_model.TargetBreakRevealed, "first meaningful Break damage reveals the bar");
            Assert.AreEqual(0.4f, _model.TargetBreak01, 1e-4f);
            Publish(new BreakOccurred(32, TargetId, 2.4f, AttackInstanceId.Mint(PlayerId, 3)));
            Assert.IsTrue(_model.TargetInBreak);
            Assert.AreEqual(1f, _model.TargetBreak01);
            Publish(new BreakEnded(33, TargetId, 2.4f));
            Assert.IsFalse(_model.TargetInBreak);
            Assert.AreEqual(0f, _model.TargetBreak01);

            Publish(new PhaseTransitionStarted(34, TargetId, 2, true));
            Assert.AreEqual(2, _model.TargetPhase);
            Assert.IsTrue(_model.TargetInTransition);
            Publish(new PhaseTransitionEnded(35, TargetId, 2, false));
            Assert.IsFalse(_model.TargetInTransition);
            Publish(new BossStateChanged(36, TargetId, BossState.Recover, BossState.Death, StaggerKind.Break));
            Assert.AreEqual(BossState.Death, _model.TargetState);
            Assert.IsTrue(_model.TargetDead);
        }

        [Test]
        public void OtherOwners_AreIgnored()
        {
            CombatantId stranger = new CombatantId(7);
            float h = _model.Health01, th = _model.TargetHealth01;
            int v = _model.Version;
            Publish(new HealthChanged(40, stranger, 100f, 1f, HealthSource.Hit));
            Publish(new BreakMeterChanged(41, stranger, 200f, 255f, true));
            Publish(new GuardBroken(42, stranger, AttackInstanceId.None));
            Assert.AreEqual(h, _model.Health01);
            Assert.AreEqual(th, _model.TargetHealth01);
            Assert.IsFalse(_model.TargetBreakRevealed);
            Assert.IsFalse(_model.GuardBroken);
            Assert.AreEqual(v, _model.Version, "ignored events do not bump the version");
        }

        [Test]
        public void UnknownIds_AreAdoptedFromEvents()
        {
            using (EventBus bus = new EventBus())
            using (HudModel model = new HudModel(bus, CombatantId.None, CombatantId.None, null))
            {
                Assert.IsFalse(model.HasTarget);
                bus.Publish(new StaminaChanged(1, new CombatantId(5), 100f, 50f, StaminaSource.Action, false)); bus.Flush();
                Assert.AreEqual(new CombatantId(5), model.PlayerId, "first stamina owner is the player");
                bus.Publish(new BreakMeterChanged(2, new CombatantId(9), 51f, 255f, true)); bus.Flush();
                Assert.AreEqual(new CombatantId(9), model.TargetId, "first Break owner is the target");
                Assert.IsTrue(model.HasTarget);
                bus.Publish(new HealthChanged(3, new CombatantId(9), 600f, 300f, HealthSource.Hit)); bus.Flush();
                Assert.AreEqual(0.5f, model.TargetHealth01, 1e-4f, "target max inferred from the first health event");
                bus.Publish(new HealthChanged(4, new CombatantId(5), 100f, 25f, HealthSource.Hit)); bus.Flush();
                Assert.AreEqual(0.25f, model.Health01, 1e-4f);
            }
        }

        [Test]
        public void Dispose_ReleasesEverySubscription()
        {
            Assert.AreEqual(1, _bus.HandlerCount<HealthChanged>());
            Assert.AreEqual(1, _bus.HandlerCount<BreakOccurred>());
            int total = _bus.TotalHandlerCount;
            // 18 distinct event types, each subscribed exactly once. The 17th is LockChanged, added in fix wave 2 so the
            // HUD can draw the hard-lock marker from the camera's lock event instead of polling; the 18th is
            // HitboxDeactivated, added by lane E6 to CLOSE the commit window TelegraphStarted opens (R-049) — a marker
            // that latched "incoming" on would teach the player to ignore it. Raise this deliberately: if it ever
            // exceeds the number of Subscribe<T> calls in HudModel, something is subscribing twice.
            Assert.AreEqual(18, total, "one handler per subscribed event type");
            _model.Dispose();
            Assert.AreEqual(0, _bus.TotalHandlerCount);
            _model.Dispose(); // idempotent
            Assert.AreEqual(0, _bus.TotalHandlerCount);
        }
    }
}
