// Bellwrought.Player — scene host for The Unfinished: builds the PlayerCore from data assets, registers its steps with
// the SimulationDriver and its combatant with the CombatWorld, feeds the IInputSource supplied by Bellwrought.Input (through
// a component reference or Bind), interpolates the visual root, and forwards state entries to the animation driver.
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-800)]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField, Tooltip("Combat kernel host (owns the driver reference, world query, resolver).")]
        private CombatWorld world;
        [SerializeField] private PlayerBaselineDefinition baseline;
        [SerializeField] private CombatRulesDefinition rules;
        [SerializeField] private AttackDefinition dodge;
        [SerializeField] private AttackDefinition phial;
        [SerializeField] private WeaponDefinition[] weapons = Array.Empty<WeaponDefinition>();
        [SerializeField] private int startWeaponIndex;
        [SerializeField, Tooltip("A MonoBehaviour implementing IInputSource (Bellwrought.Input.InputSystemSource). Optional; Bind/SetInputSource also work.")]
        private MonoBehaviour inputSourceBehaviour = null;
        [SerializeField, Tooltip("Transform written by render interpolation (the FBX / placeholder capsule). Defaults to this transform.")]
        private Transform visualRoot;
        [SerializeField] private int combatantId = 1;
        [SerializeField] private float floorY;

        private PlayerCore _core;
        private WeaponVisualBinder _weaponVisual;
        private IPlayerAnimationDriver[] _animation = Array.Empty<IPlayerAnimationDriver>();
        private IDisposable _lockSub;
        private IDisposable _returnSub;
        private bool _started;
        private bool _lastMoving;

        public PlayerCore Core => _core;
        public PlayerCombatant Combatant => _core != null ? _core.Combatant : null;
        public CombatWorld World => world;
        public bool IsBuilt => _core != null;
        public WeaponDefinition[] Weapons => weapons;
        public PlayerBaselineDefinition Baseline => baseline;

        /// <summary>Generator / scene tooling: assign the data assets before the prefab is saved.</summary>
        public void Configure(PlayerBaselineDefinition playerBaseline, CombatRulesDefinition combatRules, AttackDefinition dodgeDefinition, AttackDefinition phialDefinition,
            WeaponDefinition[] weaponSet, int startIndex, Transform visual, int id, float floor)
        {
            baseline = playerBaseline;
            rules = combatRules;
            dodge = dodgeDefinition;
            phial = phialDefinition;
            weapons = weaponSet ?? Array.Empty<WeaponDefinition>();
            startWeaponIndex = startIndex;
            visualRoot = visual;
            combatantId = id;
            floorY = floor;
        }

        /// <summary>Scene generators and tests: supply the kernel host (and optionally the input source) before Start, or rebind afterwards.</summary>
        public void Bind(CombatWorld combatWorld, IInputSource input)
        {
            world = combatWorld;
            if (_core != null)
            {
                Teardown();
                Build();
            }
            if (input != null && _core != null) _core.Buffer.Source = input;
            else if (input != null) _pendingInput = input;
        }

        private IInputSource _pendingInput;

        /// <summary>Scene generators (B3/B6): a MonoBehaviour that implements IInputSource, resolved at Start.</summary>
        public void SetInputSourceBehaviour(MonoBehaviour behaviour)
        {
            inputSourceBehaviour = behaviour;
            IInputSource source = behaviour as IInputSource;
            if (_core != null && source != null) _core.Buffer.Source = source;
        }

        public void SetInputSource(IInputSource input)
        {
            if (_core != null) _core.Buffer.Source = input ?? InputBuffer.NullInputSource.Instance;
            else _pendingInput = input;
        }

        public bool EquipWeapon(int index)
        {
            if (_core == null || index < 0 || index >= weapons.Length || weapons[index] == null) return false;
            if (!_core.EquipWeapon(weapons[index])) return false;
            ShowEquippedWeapon();
            return true;
        }

        /// <summary>Puts the equipped kit's rig on the Weapon_R socket and stands the player in that kit's idle.</summary>
        private void ShowEquippedWeapon()
        {
            if (_core == null) return;
            if (_weaponVisual == null) _weaponVisual = GetComponentInChildren<WeaponVisualBinder>(true);
            if (_weaponVisual != null) _weaponVisual.Show(_core.Weapon);
        }

        private void Start()
        {
            Build();
            _started = true;
        }

        /// <summary>Tests and scene tooling: build the core now instead of waiting for Start. True when the core exists afterwards.</summary>
        public bool EnsureBuilt()
        {
            if (_core == null) Build();
            _started = true;
            return _core != null;
        }

        private void Build()
        {
            if (_core != null) return;
            if (world == null) world = GetComponentInParent<CombatWorld>();
            if (world == null || baseline == null || rules == null)
            {
                Debug.LogWarning("[Player] PlayerController is not bound (needs CombatWorld, PlayerBaselineDefinition, CombatRulesDefinition); call Bind(...) or run the data generator", this);
                return;
            }
            if (!world.IsCreated)
            {
                Debug.LogWarning("[Player] CombatWorld is not created (missing SimulationDriver or rules)", this);
                return;
            }
            CombatantId id = new CombatantId(combatantId);
            _core = new PlayerCore(id, baseline, rules, dodge, phial, world.Driver.Publisher, world.WorldQuery, world.ArenaBlockingMask, world.Resolver);
            _core.Motor.FloorY = floorY;
            _core.Motor.Teleport(transform.position, transform.eulerAngles.y);
            if (weapons.Length > 0 && startWeaponIndex >= 0 && startWeaponIndex < weapons.Length) _core.EquipWeapon(weapons[startWeaponIndex]);
            IInputSource input = _pendingInput;
            if (input == null && inputSourceBehaviour != null) input = inputSourceBehaviour as IInputSource;
            if (input != null) _core.Buffer.Source = input;
            _pendingInput = null;
            _core.RegisterSteps(world.Driver);
            world.Register(_core.Combatant);
            MonoBehaviour[] behaviours = GetComponentsInChildren<MonoBehaviour>(true);
            int n = 0;
            for (int i = 0; i < behaviours.Length; i++) if (behaviours[i] is IPlayerAnimationDriver) n++;
            _animation = new IPlayerAnimationDriver[n];
            n = 0;
            for (int i = 0; i < behaviours.Length; i++) if (behaviours[i] is IPlayerAnimationDriver d) _animation[n++] = d;
            _core.StateMachine.OnStateEntered = OnStateEntered;
            IPresentationEventSource events = world.Driver.Events;
            _lockSub = events.Subscribe<ControlLock>(OnControlLock);
            _returnSub = events.Subscribe<ControlReturn>(OnControlReturn);
            if (visualRoot == null) visualRoot = transform;
            // Critic cycle 1 defect 1/5: the rig held nothing and stood in the Animator's default state (the death clip),
            // because the weapon was equipped by a late scene wire-up and nothing drove the Animator until the first
            // *change*. Both are settled here, before the first rendered frame.
            ShowEquippedWeapon();
            OnStateEntered(_core.StateMachine.State, null, world.Driver.Clock.Tick);
        }

        private void Teardown()
        {
            if (_core == null) return;
            _core.UnregisterSteps();
            if (world != null) world.Unregister(_core.Combatant);
            if (_lockSub != null) { _lockSub.Dispose(); _lockSub = null; }
            if (_returnSub != null) { _returnSub.Dispose(); _returnSub = null; }
            _core = null;
        }

        private void OnEnable()
        {
            if (_started && _core == null) Build();
        }

        private void OnDisable()
        {
            Teardown();
        }

        private void OnDestroy()
        {
            Teardown();
        }

        private void OnControlLock(ControlLock evt)
        {
            if (_core != null) _core.StateMachine.EnterControlLock(evt.Reason);
        }

        private void OnControlReturn(ControlReturn evt)
        {
            if (_core != null) _core.StateMachine.ExitControlLock();
        }

        private void OnStateEntered(PlayerState state, AttackDefinition attack, long tick)
        {
            bool moving = _core.Motor.Velocity.sqrMagnitude > 0.01f;
            // D-024f: a roll picks one of B4's four authored dodges from its travel direction measured against body
            // facing. The state machine captured both at acceptance; this is clip selection only.
            float dodgeRelativeYaw = state == PlayerState.Dodge ? _core.StateMachine.DodgeRelativeYaw : 0f;
            // Wave F (F-6): the same trick for hit reactions. ApplyReaction already computes the direction the blow
            // threw the player into StateDirection; measured against body facing it picks one of B4's four authored
            // directional hurts instead of flinching forward from a hit taken in the back. Selection only.
            float hurtRelativeYaw = state == PlayerState.HurtLight
                ? CapsuleMath.WrapDegrees(CapsuleMath.ForwardToYaw(_core.StateMachine.StateDirection) - _core.Motor.Yaw)
                : 0f;
            string clip = PlayerClipTable.ClipFor(state, attack, _core.Weapon, moving, dodgeRelativeYaw, hurtRelativeYaw);
            int ticks = attack != null ? attack.Ticks.RecoveryEnd : 0;
            bool loop = PlayerClipTable.IsLoop(clip);
            // D-019: Presentation drives the Animator from the bus (PlayerAnimationCue); local drivers stay for the placeholder prefab.
            world.Driver.Publisher.Publish(new PlayerAnimationCue(tick, _core.Id, state, clip, ticks, loop));
            // Wave F (F-7): the authored per-attack cross-fade. PlayerAnimationCue has no field for it and Contracts is
            // not this lane's to widen, so it reaches the local drivers through the optional cue interface and is
            // requested as a contract change instead of smuggled through.
            float entryBlend = attack != null ? attack.EntryBlend : 0f;
            for (int i = 0; i < _animation.Length; i++)
            {
                IPlayerMotionCueReceiver cue = _animation[i] as IPlayerMotionCueReceiver;
                if (cue != null) cue.SetNextEntryBlend(entryBlend);
            }
            for (int i = 0; i < _animation.Length; i++) _animation[i].OnStateEntered(state, clip, ticks, loop, tick);
            _lastMoving = moving;
        }

        private void LateUpdate()
        {
            if (_core == null || world == null) return;
            Vector3 position; float yaw;
            _core.Motor.Interpolate(world.Driver.InterpolationAlpha, out position, out yaw);
            Transform t = visualRoot != null ? visualRoot : transform;
            t.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            float rate = world.Driver.Clock.Rate;
            bool moving = _core.StateMachine.State == PlayerState.Locomotion && _core.Motor.Velocity.sqrMagnitude > 0.01f;
            float baseSpeed = Mathf.Max(0.01f, baseline.BaseMoveSpeed);
            float speedNorm = _core.Motor.Velocity.magnitude / baseSpeed;
            // D-024f: the planar velocity decomposed into the body frame the clips were authored in (x = the character's
            // right, y = forward), normalised by the baseline speed so the blend tree is a true velocity space. The
            // weapon move multiplier is deliberately NOT divided out: with the Maul the player really is slower and the
            // feet really should step slower. PlayerMotor uses the same right axis for authored lateral displacement.
            Vector3 v = _core.Motor.Velocity;
            v.y = 0f;
            Vector3 fwd = _core.Motor.Forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            float strafeX = Vector3.Dot(v, right) / baseSpeed;
            float strafeY = Vector3.Dot(v, fwd) / baseSpeed;
            // Authored motion (a roll travels 2.58 m in under half a second, a leap further) is not locomotion, and the
            // blend tree has no sample out there. Bound the pose at the kit's own top walking speed so the frame the
            // Locomotion state is cross-faded back into is a pose the tree can actually produce.
            float ceiling = Mathf.Max(0.01f, _core.Motor.MoveSpeedMultiplier);
            float magnitude = Mathf.Sqrt(strafeX * strafeX + strafeY * strafeY);
            if (magnitude > ceiling)
            {
                float k = ceiling / magnitude;
                strafeX *= k;
                strafeY *= k;
            }
            float locomotionRate = PlayerLocomotion.PlaybackRate(strafeX, strafeY, baseSpeed);
            bool locked = _core.Lock.Locked;
            // Wave F (F-4): the pivot. TurnInPlaceSign is non-zero only while Locomotion is reversing through more than
            // PlayerStateMachine.TurnStallDegrees unlocked, which is exactly what the 18-tick turn_l / turn_r clips show.
            int turnSign = _core.StateMachine.TurnInPlaceSign;
            for (int i = 0; i < _animation.Length; i++)
            {
                _animation[i].SetRate(rate);
                _animation[i].SetLocomotion(strafeX, strafeY, speedNorm, locked, locomotionRate);
                IPlayerMotionCueReceiver cue = _animation[i] as IPlayerMotionCueReceiver;
                if (cue != null) cue.SetTurnInPlace(turnSign);
                if (_core.StateMachine.State == PlayerState.Locomotion && moving != _lastMoving) _animation[i].OnLocomotion(moving, speedNorm);
            }
            _lastMoving = moving;
        }
    }
}
