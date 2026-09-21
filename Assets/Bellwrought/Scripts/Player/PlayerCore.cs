// Bellwrought.Player — pure-C# aggregate of the player systems (buffer, state machine, motor, resources, lock,
// combatant facade). PlayerController hosts one in a scene; EditMode tests build one without any GameObject.
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class PlayerCore
    {
        public readonly CombatantId Id;
        public readonly PlayerBaselineDefinition Baseline;
        public readonly CombatRulesDefinition Rules;
        public readonly InputBuffer Buffer;
        public readonly PlayerResources Resources;
        public readonly PlayerMotor Motor;
        public readonly LockState Lock;
        public readonly PlayerStateMachine StateMachine;
        public readonly PlayerCombatant Combatant;

        private SimulationDriver _driver;
        private bool _registered;

        public PlayerCore(CombatantId id, PlayerBaselineDefinition baseline, CombatRulesDefinition rules, AttackDefinition dodge, AttackDefinition phial,
            IPresentationEventPublisher publisher, IWorldQuery world, int blockingMask, CombatResolver resolver)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            Id = id;
            Baseline = baseline;
            Rules = rules;
            Buffer = new InputBuffer(baseline);
            Resources = new PlayerResources(baseline, rules, publisher, id);
            Motor = new PlayerMotor(baseline, publisher, world, blockingMask, id);
            Lock = new LockState(baseline, publisher);
            // D-024d (lane E4): lock-on's maximum distance and line-of-sight test need the same static-geometry world and
            // the same ArenaSolid mask the CombatResolver uses, so a wall means one thing across lock, damage and the
            // boss's own gate. Fail-open by design: a fixture with no resolver keeps the old always-clear behaviour.
            if (resolver != null) Lock.SetWorld(world, resolver.ArenaSolidMask);
            StateMachine = new PlayerStateMachine(baseline, rules, publisher, Buffer, Motor, Resources, Lock, id);
            StateMachine.SetDefinitions(dodge, phial);
            StateMachine.Resolver = resolver;
            Combatant = new PlayerCombatant(id, baseline, rules, StateMachine, Motor, Resources);
            if (resolver != null)
            {
                resolver.RegisterAttack(dodge);
                resolver.RegisterAttack(phial);
            }
        }

        public WeaponDefinition Weapon => StateMachine.Weapon;

        public bool EquipWeapon(WeaponDefinition weapon)
        {
            return StateMachine.TrySetWeapon(weapon);
        }

        /// <summary>Registers the four player steps in their driver phases (InputIngest, PlayerState, Motors, Resources).</summary>
        public void RegisterSteps(SimulationDriver driver)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            if (_registered) return;
            _driver = driver;
            driver.Register(SimulationPhase.InputIngest, Buffer);
            driver.Register(SimulationPhase.PlayerState, StateMachine);
            driver.Register(SimulationPhase.Motors, Motor);
            driver.Register(SimulationPhase.Resources, Resources);
            _registered = true;
        }

        public void UnregisterSteps()
        {
            if (!_registered || _driver == null) return;
            _driver.Unregister(SimulationPhase.InputIngest, Buffer);
            _driver.Unregister(SimulationPhase.PlayerState, StateMachine);
            _driver.Unregister(SimulationPhase.Motors, Motor);
            _driver.Unregister(SimulationPhase.Resources, Resources);
            _registered = false;
        }

        /// <summary>Tests without a driver: the player-side phases before HitDetection/CombatResolver run.</summary>
        public void StepPre(long tick)
        {
            Buffer.Tick(tick);
            StateMachine.Tick(tick);
            Motor.Tick(tick);
        }

        /// <summary>Tests without a driver: the Resources phase after the resolver.</summary>
        public void StepPost(long tick)
        {
            Resources.Tick(tick);
        }

        /// <summary>Retry / scenario placement: pools full, Locomotion, buffers empty, pose set.</summary>
        public void ResetForAttempt(long tick, Vector3 position, float yawDegrees)
        {
            Resources.ResetForAttempt(tick);
            StateMachine.ResetForAttempt(tick);
            Motor.Teleport(position, yawDegrees);
        }
    }
}
