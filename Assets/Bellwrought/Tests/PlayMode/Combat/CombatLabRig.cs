// Bellwrought.Tests.PlayMode.Combat — the Combat Lab as real components: SimulationDriver + CombatWorld + PlayerController
// over the catalog compiled in memory from attacks.json and a planar fake world (masks handed to CombatWorld.Bind). The
// driver is paused so wall time never ticks the sim; tests step through ICombatClockControl.Step (the QA surface) and read
// the driver's EventBus. Boss-side actors run in the BossBrains phase.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Tests.Combat.Support;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Combat
{
    public sealed class CombatLabRig : IDisposable
    {
        public readonly GameObject SimGo;
        public readonly SimulationDriver Driver;
        public readonly CombatWorld World;
        public readonly PlanarFakeWorldQuery Query;
        public readonly GameObject PlayerGo;
        public readonly PlayerController Controller;
        public readonly PlayerCore Core;
        public readonly ScriptedInput Input;
        public readonly CombatCatalog Catalog;
        public readonly EventRecorder Events;
        public readonly List<DummyTarget> Dummies = new List<DummyTarget>();
        public readonly List<ScriptedAttacker> Attackers = new List<ScriptedAttacker>();
        private int _nextId = 2;

        /// <summary>
        /// <paramref name="catalog"/> (Wave F, lane F4) lets a fixture run the SAME rig over a deliberately different
        /// build of attacks.json - an A/B of two balance shapes in one process, same seeds, same boss. Null is the
        /// shared catalog, which is every existing caller.
        /// </summary>
        public CombatLabRig(WeaponId weapon = WeaponId.VigilBlade, bool arenaWalls = false, uint seed = 1u, CombatCatalog catalog = null)
        {
            Catalog = catalog ?? CombatHarness.SharedCatalog;
            SimGo = new GameObject("CombatLab.Sim");
            SimGo.SetActive(false);
            Driver = SimGo.AddComponent<SimulationDriver>();
            World = SimGo.AddComponent<CombatWorld>();
            Query = new PlanarFakeWorldQuery();
            if (arenaWalls) Query.AddArenaBox(10f);
            World.Bind(Driver, Catalog.Rules, Query, PlanarFakeWorldQuery.SolidMask, PlanarFakeWorldQuery.LowMask);
            SimGo.SetActive(true);
            Driver.ResetClock(seed);
            Driver.SetPaused(true);
            Input = new ScriptedInput { Clock = Driver.Clock };
            PlayerGo = new GameObject("TheUnfinished");
            PlayerGo.SetActive(false);
            Controller = PlayerGo.AddComponent<PlayerController>();
            WeaponDefinition[] weapons = { Catalog.Weapon(WeaponId.VigilBlade), Catalog.Weapon(WeaponId.GraveMaul), Catalog.Weapon(WeaponId.ThornGlaive) };
            int start = weapon == WeaponId.GraveMaul ? 1 : (weapon == WeaponId.ThornGlaive ? 2 : 0);
            Controller.Configure(Catalog.Player, Catalog.Rules, Catalog.Dodge, Catalog.Phial, weapons, start, null, 1, 0f);
            Controller.Bind(World, Input);
            PlayerGo.SetActive(true);
            if (!Controller.EnsureBuilt()) throw new InvalidOperationException("PlayerController did not build (CombatWorld not created?)");
            Core = Controller.Core;
            Events = new EventRecorder(Driver.Events);
        }

        public long Tick => Driver.Clock.Tick;
        public PlayerStateMachine State => Core.StateMachine;
        public PlayerResources Resources => Core.Resources;
        public PlayerMotor Motor => Core.Motor;
        public CombatResolver Resolver => World.Resolver;
        public HitDetection Detection => World.Detection;

        /// <summary>Advance exactly N ticks through the driver (every registered system runs, bus flushed per tick).</summary>
        public void Step(int ticks = 1)
        {
            Driver.ClockControl.Step(ticks);
        }

        public int StepUntil(Func<bool> predicate, int maxTicks)
        {
            for (int i = 0; i < maxTicks; i++)
            {
                if (predicate()) return i;
                Step();
            }
            return predicate() ? maxTicks : -1;
        }

        public DummyTarget AddDummy(Vector3 position, float yaw = 180f, bool humanoid = true)
        {
            DummyTarget d = new DummyTarget(new CombatantId(_nextId++), Driver.Publisher) { SimPosition = position, FacingYawDegrees = yaw };
            if (humanoid) d.AddHumanoidHurtboxes();
            World.Register(d);
            Core.Lock.RegisterTarget(d);
            Core.Motor.RegisterSoftBody(d);
            Dummies.Add(d);
            return d;
        }

        public ScriptedAttacker AddAttacker(Vector3 position, float yaw = 180f)
        {
            ScriptedAttacker a = new ScriptedAttacker(new CombatantId(_nextId++));
            a.Teleport(position, yaw);
            World.Register(a);
            Driver.Register(SimulationPhase.BossBrains, a);
            Attackers.Add(a);
            return a;
        }

        /// <summary>A per-tick delegate in the BossBrains phase (move a dummy, script a scenario).</summary>
        public LambdaStep AddBossStep(Action<long> tick)
        {
            LambdaStep step = new LambdaStep(tick);
            Driver.Register(SimulationPhase.BossBrains, step);
            return step;
        }

        public AttackDefinition MakeBossAttack(string id, float damage, float guardPressure, DeflectableBy deflectable, InterruptClass interrupt,
            float activeStart, float activeEnd, float recovery, Capsule localCapsule, bool guardable = true, float perfectGuardBreak = 24f, float breakDamage = 0f)
        {
            AttackDefinition def = TestAttacks.Boss(id, damage, guardPressure, deflectable, interrupt, activeStart, activeEnd, recovery, localCapsule, guardable, perfectGuardBreak, breakDamage);
            World.RegisterAttack(def);
            return def;
        }

        /// <summary>Retry-style reset: input cleared, attackers idle, kernel tables cleared, player pools full and placed; one tick flushes the reset events, then the recorder is cleared.</summary>
        public void ResetForAttempt(Vector3 position, float yawDegrees)
        {
            Input.Clear();
            Input.GuardHeld = false;
            Input.HeavyHeld = false;
            Input.MoveWorld = Vector3.zero;
            Input.AimWorld = Vector3.forward;
            for (int i = 0; i < Attackers.Count; i++) Attackers[i].EndAttack();
            World.ResetKernel();
            Core.ResetForAttempt(Tick, position, yawDegrees);
            Step(1);
            Events.Clear();
        }

        public void Dispose()
        {
            Events.Dispose();
            UnityEngine.Object.DestroyImmediate(PlayerGo);
            UnityEngine.Object.DestroyImmediate(SimGo);
        }
    }
}
