// Bellwrought.Tests.Combat.Support — one scene-free combat world: FakeClock, Core EventBus, the catalog compiled from
// attacks.json in memory, CombatResolver + HitDetection over a planar fake world, a PlayerCore fed by ScriptedInput, and
// typed event recorders. Step() runs the seven phases in SHARED_CONTRACTS §2 order.
using System;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class CombatHarness : IDisposable
    {
        private static CombatCatalog s_catalog;

        public readonly FakeClock Clock;
        public readonly EventBus Bus;
        public readonly CombatCatalog Catalog;
        public readonly PlanarFakeWorldQuery World;
        public readonly CombatResolver Resolver;
        public readonly HitDetection Detection;
        public readonly ScriptedInput Input;
        public readonly PlayerCore Player;
        public readonly EventRecorder Events;
        public readonly List<ScriptedAttacker> Attackers = new List<ScriptedAttacker>();
        public readonly List<DummyTarget> Dummies = new List<DummyTarget>();
        private int _nextId = 2;

        public static string JsonPath => Path.Combine(Application.dataPath, "Bellwrought", "Data", "Weapons", "attacks.json");

        /// <summary>The catalog is parsed once per test session (in-memory ScriptableObjects, synthesized tracks).</summary>
        public static CombatCatalog SharedCatalog
        {
            get
            {
                if (s_catalog == null || s_catalog.Rules == null) s_catalog = CatalogLoader.LoadInMemory(JsonPath);
                return s_catalog;
            }
        }

        public static CombatCatalog FreshCatalog()
        {
            return CatalogLoader.LoadInMemory(JsonPath);
        }

        public CombatHarness(WeaponId weapon = WeaponId.VigilBlade, bool arenaWalls = false, uint seed = 1u)
        {
            Clock = new FakeClock(seed);
            Bus = new EventBus();
            Catalog = SharedCatalog;
            World = new PlanarFakeWorldQuery();
            if (arenaWalls) World.AddArenaBox(10f);
            Resolver = new CombatResolver(Clock, Bus, World, Catalog.Rules) { ArenaSolidMask = PlanarFakeWorldQuery.SolidMask };
            Detection = new HitDetection(Clock, Bus, Resolver, Catalog.Rules);
            Input = new ScriptedInput();
            Player = new PlayerCore(new CombatantId(1), Catalog.Player, Catalog.Rules, Catalog.Dodge, Catalog.Phial, Bus, World, PlanarFakeWorldQuery.BlockingMask, Resolver);
            Player.Buffer.Source = Input;
            Player.EquipWeapon(Catalog.Weapon(weapon));
            Player.Motor.Teleport(Vector3.zero, 0f);
            Resolver.RegisterCombatant(Player.Combatant);
            Detection.Register(Player.Combatant);
            Events = new EventRecorder(Bus);
        }

        public long Tick => Clock.Tick;
        public PlayerStateMachine State => Player.StateMachine;
        public PlayerResources Resources => Player.Resources;
        public PlayerMotor Motor => Player.Motor;

        public DummyTarget AddDummy(Vector3 position, float yaw = 180f, bool humanoid = true)
        {
            DummyTarget d = new DummyTarget(new CombatantId(_nextId++), Bus) { SimPosition = position, FacingYawDegrees = yaw };
            if (humanoid) d.AddHumanoidHurtboxes();
            Resolver.RegisterCombatant(d);
            Detection.Register(d);
            Player.Lock.RegisterTarget(d);
            Player.Motor.RegisterSoftBody(d);
            Dummies.Add(d);
            return d;
        }

        public ScriptedAttacker AddAttacker(Vector3 position, float yaw = 180f)
        {
            ScriptedAttacker a = new ScriptedAttacker(new CombatantId(_nextId++));
            a.Teleport(position, yaw);
            Resolver.RegisterCombatant(a);
            Detection.Register(a);
            Attackers.Add(a);
            return a;
        }

        /// <summary>One simulation tick in phase order: InputIngest → PlayerState → (attackers) → Motors → HitDetection → CombatResolver → Resources → Flush.</summary>
        public void Step()
        {
            Clock.BeginTick();
            long t = Clock.Tick;
            Input.SetTick(t);
            Player.Buffer.Tick(t);
            Player.StateMachine.Tick(t);
            for (int i = 0; i < Attackers.Count; i++) Attackers[i].Tick(t); // BossBrains phase
            Player.Motor.Tick(t);
            Detection.Tick(t);
            Resolver.Tick(t);
            Player.Resources.Tick(t);
            Bus.Flush();
            Clock.EndTick();
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) Step();
        }

        /// <summary>Steps until the player is in <paramref name="state"/> or the budget runs out; returns the ticks used.</summary>
        public int StepUntil(PlayerState state, int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                if (Player.StateMachine.State == state) return i;
                Step();
            }
            return Player.StateMachine.State == state ? maxTicks : -1;
        }

        /// <summary>Steps until the predicate holds; returns ticks used or -1.</summary>
        public int StepUntil(Func<bool> predicate, int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                if (predicate()) return i;
                Step();
            }
            return predicate() ? maxTicks : -1;
        }

        /// <summary>Builds a boss attack definition (in memory) with a hand-built static capsule track in the attacker's root frame.</summary>
        public AttackDefinition MakeBossAttack(string id, float damage, float guardPressure, DeflectableBy deflectable, InterruptClass interrupt,
            float activeStart, float activeEnd, float recovery, Capsule localCapsule, bool guardable = true, float perfectGuardBreak = 24f, float breakDamage = 0f)
        {
            AttackDefinition def = TestAttacks.Boss(id, damage, guardPressure, deflectable, interrupt, activeStart, activeEnd, recovery, localCapsule, guardable, perfectGuardBreak, breakDamage);
            Resolver.RegisterAttack(def);
            return def;
        }

        /// <summary>A hit request from <paramref name="attacker"/> against the player at the current tick (direct resolver calls).</summary>
        public HitRequest RequestOnPlayer(ICombatant attacker, AttackDefinition def, uint sequence)
        {
            return TestAttacks.Request(AttackInstanceId.Mint(attacker.Id, sequence), attacker.Id, Player.Id, def, Tick, new Vector3(0f, 1f, 0.3f), Vector3.forward);
        }

        public void Dispose()
        {
            Events.Dispose();
            Bus.Dispose();
        }
    }

    /// <summary>Hand-built HitShapeTracks for scenario tests (A3 §10.2 "hand-built tracks").</summary>
    public static class TrackBuilder
    {
        public static HitShapeTrack Static(Capsule local, int ticks, ContactBand band)
        {
            Vector3[] a = new Vector3[ticks]; Vector3[] b = new Vector3[ticks]; float[] r = new float[ticks];
            for (int t = 0; t < ticks; t++) { a[t] = local.A; b[t] = local.B; r[t] = local.Radius; }
            HitShapeTrack track = new HitShapeTrack();
            track.Set(1, ticks, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Baked, "test");
            return track;
        }

        /// <summary>Linear sweep of one capsule from <paramref name="from"/> to <paramref name="to"/> over [startTick, endTick]; static elsewhere.</summary>
        public static HitShapeTrack Sweep(Capsule from, Capsule to, int startTick, int endTick, int ticks, ContactBand band)
        {
            Vector3[] a = new Vector3[ticks]; Vector3[] b = new Vector3[ticks]; float[] r = new float[ticks];
            for (int t = 0; t < ticks; t++)
            {
                float u = endTick <= startTick ? 1f : Mathf.Clamp01((t - startTick) / (float)(endTick - startTick));
                Capsule c = CapsuleMath.Lerp(in from, in to, u);
                a[t] = c.A; b[t] = c.B; r[t] = c.Radius;
            }
            HitShapeTrack track = new HitShapeTrack();
            track.Set(1, ticks, a, b, r, new[] { band }, new[] { 0 }, HitShapeSource.Baked, "test");
            return track;
        }
    }

    /// <summary>Typed event capture over the Core EventBus (disposes its subscriptions).</summary>
    public sealed class EventRecorder : IDisposable
    {
        private readonly List<IDisposable> _subs = new List<IDisposable>();
        public readonly List<HitContact> Contacts = new List<HitContact>();
        public readonly List<HitLanded> Landed = new List<HitLanded>();
        public readonly List<HitRejected> Rejected = new List<HitRejected>();
        public readonly List<Guarded> Guarded = new List<Guarded>();
        public readonly List<PerfectGuarded> PerfectGuarded = new List<PerfectGuarded>();
        public readonly List<GuardBroken> GuardBroken = new List<GuardBroken>();
        public readonly List<Dodged> Dodged = new List<Dodged>();
        public readonly List<Died> Died = new List<Died>();
        public readonly List<PlayerStateChanged> States = new List<PlayerStateChanged>();
        public readonly List<ActionAccepted> Accepted = new List<ActionAccepted>();
        public readonly List<ActionRefused> Refused = new List<ActionRefused>();
        public readonly List<TollChanged> Toll = new List<TollChanged>();
        public readonly List<StaminaChanged> Stamina = new List<StaminaChanged>();
        public readonly List<HealthChanged> Health = new List<HealthChanged>();
        public readonly List<PhialEvent> Phial = new List<PhialEvent>();
        public readonly List<WeaponArtStarted> ArtStarted = new List<WeaponArtStarted>();
        public readonly List<WeaponArtResolved> ArtResolved = new List<WeaponArtResolved>();
        public readonly List<HitboxActivated> HitboxOn = new List<HitboxActivated>();
        public readonly List<HitboxDeactivated> HitboxOff = new List<HitboxDeactivated>();
        public readonly List<DeathScreenRequested> DeathScreen = new List<DeathScreenRequested>();
        public readonly List<BodyOverlapPersisting> Overlaps = new List<BodyOverlapPersisting>();
        public readonly List<LockChanged> Locks = new List<LockChanged>();
        public readonly List<BreakOccurred> Breaks = new List<BreakOccurred>();
        public readonly List<HitStopRequested> HitStops = new List<HitStopRequested>();
        public readonly List<CameraImpulseRequested> Impulses = new List<CameraImpulseRequested>();

        public EventRecorder(IPresentationEventSource source)
        {
            _subs.Add(source.Subscribe<HitContact>(e => Contacts.Add(e)));
            _subs.Add(source.Subscribe<HitLanded>(e => Landed.Add(e)));
            _subs.Add(source.Subscribe<HitRejected>(e => Rejected.Add(e)));
            _subs.Add(source.Subscribe<Guarded>(e => Guarded.Add(e)));
            _subs.Add(source.Subscribe<PerfectGuarded>(e => PerfectGuarded.Add(e)));
            _subs.Add(source.Subscribe<GuardBroken>(e => GuardBroken.Add(e)));
            _subs.Add(source.Subscribe<Dodged>(e => Dodged.Add(e)));
            _subs.Add(source.Subscribe<Died>(e => Died.Add(e)));
            _subs.Add(source.Subscribe<PlayerStateChanged>(e => States.Add(e)));
            _subs.Add(source.Subscribe<ActionAccepted>(e => Accepted.Add(e)));
            _subs.Add(source.Subscribe<ActionRefused>(e => Refused.Add(e)));
            _subs.Add(source.Subscribe<TollChanged>(e => Toll.Add(e)));
            _subs.Add(source.Subscribe<StaminaChanged>(e => Stamina.Add(e)));
            _subs.Add(source.Subscribe<HealthChanged>(e => Health.Add(e)));
            _subs.Add(source.Subscribe<PhialEvent>(e => Phial.Add(e)));
            _subs.Add(source.Subscribe<WeaponArtStarted>(e => ArtStarted.Add(e)));
            _subs.Add(source.Subscribe<WeaponArtResolved>(e => ArtResolved.Add(e)));
            _subs.Add(source.Subscribe<HitboxActivated>(e => HitboxOn.Add(e)));
            _subs.Add(source.Subscribe<HitboxDeactivated>(e => HitboxOff.Add(e)));
            _subs.Add(source.Subscribe<DeathScreenRequested>(e => DeathScreen.Add(e)));
            _subs.Add(source.Subscribe<BodyOverlapPersisting>(e => Overlaps.Add(e)));
            _subs.Add(source.Subscribe<LockChanged>(e => Locks.Add(e)));
            _subs.Add(source.Subscribe<BreakOccurred>(e => Breaks.Add(e)));
            _subs.Add(source.Subscribe<HitStopRequested>(e => HitStops.Add(e)));
            _subs.Add(source.Subscribe<CameraImpulseRequested>(e => Impulses.Add(e)));
        }

        public int CountState(PlayerState state)
        {
            int n = 0;
            for (int i = 0; i < States.Count; i++) if (States[i].To == state) n++;
            return n;
        }

        public bool EnteredState(PlayerState state)
        {
            return CountState(state) > 0;
        }

        public void Clear()
        {
            Contacts.Clear(); Landed.Clear(); Rejected.Clear(); Guarded.Clear(); PerfectGuarded.Clear(); GuardBroken.Clear(); Dodged.Clear(); Died.Clear();
            States.Clear(); Accepted.Clear(); Refused.Clear(); Toll.Clear(); Stamina.Clear(); Health.Clear(); Phial.Clear(); ArtStarted.Clear(); ArtResolved.Clear();
            HitboxOn.Clear(); HitboxOff.Clear(); DeathScreen.Clear(); Overlaps.Clear(); Locks.Clear(); Breaks.Clear(); HitStops.Clear(); Impulses.Clear();
        }

        public void Dispose()
        {
            for (int i = 0; i < _subs.Count; i++) _subs[i].Dispose();
            _subs.Clear();
        }
    }
}
