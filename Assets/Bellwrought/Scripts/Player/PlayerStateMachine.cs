// Bellwrought.Player — the single authority over PlayerState (SHARED_CONTRACTS §1; A3 §1 state table, §2.5–2.7 buffer
// rules, §6 contracts). Transitions are tick-driven; no animation event enters a state; every AttackInstanceId is
// minted here. Numbers come from PlayerBaselineDefinition, CombatRulesDefinition, WeaponDefinition and AttackDefinition.
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class PlayerStateMachine : ISimulationStep
    {
        private const int MaxWindows = 4;
        private const int RecentActionCapacity = 8;
        private const int GuardStreakCapacity = 16;
        private const int PositionHistoryTicks = 90; // 1.5 s

        /// <summary>Animation/presentation hook inside the Player assembly (PlayerController forwards to IPlayerAnimationDriver).</summary>
        public delegate void StateEnteredHandler(PlayerState state, AttackDefinition attack, long tick);

        private readonly PlayerBaselineDefinition _baseline;
        private readonly CombatRulesDefinition _rules;
        private readonly IPresentationEventPublisher _publisher;
        private readonly InputBuffer _buffer;
        private readonly PlayerMotor _motor;
        private readonly PlayerResources _resources;
        private readonly LockState _lock;
        private readonly CombatantId _id;
        private CombatResolver _resolver;
        private WeaponDefinition _weapon;
        private AttackDefinition _dodgeDef;
        private AttackDefinition _phialDef;

        private PlayerState _state = PlayerState.Locomotion;
        private long _enteredTick;
        private long _now;
        private AttackDefinition _attack;
        private long _attackStartTick;
        private AttackInstanceId _instance;
        private readonly AttackInstanceId[] _windowInstances = new AttackInstanceId[MaxWindows];
        private uint _sequence;
        private float _chargeFraction;
        private int _chargeHeldTicks;
        private long _guardPressTick = -1;
        private long _counterWindowUntil = -1;
        private bool _landedInState;
        private bool _directLanded;
        private bool _outerLanded;
        private int _lightStage;
        private float _dodgeYaw;
        private bool _controlLocked;
        private bool _phialApplied;
        private bool _stanceDeflected;
        private Vector3 _stateDirection;

        private readonly RecentAction[] _recent = new RecentAction[RecentActionCapacity];
        private int _recentCount;
        private int _recentWrite;
        private readonly long[] _guardEntries = new long[GuardStreakCapacity];
        private int _guardEntryWrite;
        private readonly Vector3[] _positions = new Vector3[PositionHistoryTicks];
        private int _positionWrite;
        private int _positionCount;

        public StateEnteredHandler OnStateEntered;

        public PlayerStateMachine(PlayerBaselineDefinition baseline, CombatRulesDefinition rules, IPresentationEventPublisher publisher,
            InputBuffer buffer, PlayerMotor motor, PlayerResources resources, LockState lockState, CombatantId id)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (motor == null) throw new ArgumentNullException(nameof(motor));
            if (resources == null) throw new ArgumentNullException(nameof(resources));
            if (lockState == null) throw new ArgumentNullException(nameof(lockState));
            _baseline = baseline; _rules = rules; _publisher = publisher; _buffer = buffer; _motor = motor; _resources = resources; _lock = lockState; _id = id;
            for (int i = 0; i < GuardStreakCapacity; i++) _guardEntries[i] = long.MinValue;
        }

        // ---------------------------------------------------------------- read surface

        public PlayerState State => _state;
        public long EnteredTick => _enteredTick;
        public long Now => _now;
        public int LocalTick => (int)(_now - _enteredTick);
        public AttackDefinition Attack => _attack;
        public long AttackStartTick => _attackStartTick;
        public AttackInstanceId Instance => _instance;
        public float ChargeFraction => _chargeFraction;
        public long GuardPressTick => _guardPressTick;
        public long CounterWindowUntil => _counterWindowUntil;
        public bool CounterWindowOpen => _counterWindowUntil > _now;
        public bool IsControlLocked => _controlLocked;
        public WeaponDefinition Weapon => _weapon;
        public AttackDefinition DodgeDefinition => _dodgeDef;
        public AttackDefinition PhialDefinition => _phialDef;
        public CombatResolver Resolver { get { return _resolver; } set { _resolver = value; } }
        public int LightStage => _lightStage;
        public Vector3 StateDirection => _stateDirection;

        public bool IsGuardingState => _state == PlayerState.GuardEnter || _state == PlayerState.GuardLoop || _state == PlayerState.GuardImpact || _state == PlayerState.Deflect;

        public bool IsAttackState
        {
            get
            {
                switch (_state)
                {
                    case PlayerState.Light1: case PlayerState.Light2: case PlayerState.Light3:
                    case PlayerState.HeavyWindup: case PlayerState.HeavyActive: case PlayerState.ChargedRelease:
                    case PlayerState.DodgeAttack: case PlayerState.GuardCounter: case PlayerState.Utility:
                    case PlayerState.ArtVigilStance: case PlayerState.ArtVigilDeflectCut: case PlayerState.ArtVigilTimeoutCut:
                    case PlayerState.ArtMaulLeap: case PlayerState.ArtMaulLand:
                    case PlayerState.ArtGlaivePart1: case PlayerState.ArtGlaivePart2: case PlayerState.ArtGlaivePart3:
                        return true;
                    default:
                        return false;
                }
            }
        }

        /// <summary>The definition HitDetection sweeps; null outside attack states (ChargeHold and ArtGlaiveRecover have no hitbox).</summary>
        public AttackDefinition ActiveDefinition => IsAttackState ? _attack : null;

        public bool IsInIFrames(long tick)
        {
            if (_state != PlayerState.Dodge || _dodgeDef == null) return false;
            return _dodgeDef.IsInvulnerableAt((int)(tick - _enteredTick));
        }

        public bool IsInvulnerable(long tick)
        {
            return IsInIFrames(tick) || _state == PlayerState.Death || _state == PlayerState.ControlLocked || _state == PlayerState.Victory;
        }

        public bool HasHyperarmorAgainst(InterruptClass cls, long tick)
        {
            if (_attack == null || !IsAttackState) return false;
            return _attack.HasHyperarmorAt((int)(tick - _attackStartTick), cls);
        }

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            AttackDefinition def = ActiveDefinition;
            if (def != null)
            {
                int w;
                if (def.IsActiveAt((int)(_now - _attackStartTick), out w))
                {
                    view = new ActiveAttackView(InstanceForWindow(w), def.IdHash, w, _chargeFraction);
                    return true;
                }
            }
            view = default;
            return false;
        }

        public AttackInstanceId InstanceForWindow(int windowIndex)
        {
            if (_attack == null || windowIndex < 0 || windowIndex >= _attack.ActiveWindowCount) return _instance;
            if (!_attack.ActiveWindow(windowIndex).newInstance) return _instance;
            if (windowIndex >= MaxWindows) return _instance;
            if (_windowInstances[windowIndex].IsNone) _windowInstances[windowIndex] = Mint();
            return _windowInstances[windowIndex];
        }

        public PlayerCommittedState Committed
        {
            get
            {
                switch (_state)
                {
                    case PlayerState.Locomotion: return _motor.Velocity.sqrMagnitude > 0.01f ? PlayerCommittedState.Moving : PlayerCommittedState.Idle;
                    case PlayerState.Dodge: return PlayerCommittedState.Dodging;
                    case PlayerState.GuardEnter: case PlayerState.GuardLoop: case PlayerState.GuardImpact: case PlayerState.Deflect: case PlayerState.GuardExit:
                        return PlayerCommittedState.Guarding;
                    case PlayerState.GuardBreak: return PlayerCommittedState.GuardBroken;
                    case PlayerState.Heal: return PlayerCommittedState.Healing;
                    case PlayerState.HurtLight: case PlayerState.HurtHeavy: return PlayerCommittedState.Hurt;
                    case PlayerState.Grabbed: return PlayerCommittedState.Grabbed;
                    case PlayerState.Death: return PlayerCommittedState.Dead;
                    case PlayerState.ControlLocked: return PlayerCommittedState.ControlLocked;
                    case PlayerState.Victory: return PlayerCommittedState.Victory;
                    case PlayerState.Interact: return PlayerCommittedState.Interacting;
                    case PlayerState.ChargeHold: case PlayerState.ArtGlaiveRecover: return PlayerCommittedState.Attacking;
                    default: return PlayerCommittedState.Attacking;
                }
            }
        }

        public int RecentActionCount => _recentCount;

        public RecentAction GetRecentAction(int index)
        {
            if (index < 0 || index >= _recentCount) return default;
            int start = (_recentWrite - _recentCount + RecentActionCapacity) % RecentActionCapacity;
            return _recent[(start + index) % RecentActionCapacity];
        }

        /// <summary>Guard activations in the last 4 s (240 ticks).</summary>
        public int GuardStreak4s
        {
            get
            {
                int n = 0;
                for (int i = 0; i < GuardStreakCapacity; i++) if (_guardEntries[i] != long.MinValue && _now - _guardEntries[i] <= 240) n++;
                return n;
            }
        }

        /// <summary>Metres the player moved away from the lock target (or aim) over the last 1.5 s; 0 when approaching.</summary>
        public float RetreatDistanceLast1_5s
        {
            get
            {
                if (_positionCount < 2) return 0f;
                int oldest = (_positionWrite - _positionCount + PositionHistoryTicks) % PositionHistoryTicks;
                Vector3 then = _positions[oldest];
                Vector3 now = _motor.Position;
                Vector3 reference;
                if (_lock.Locked) reference = _lock.Target.LockPoint(_now);
                else reference = now + _motor.Forward * 5f;
                float dNow = CapsuleMath.Planar(now - reference).magnitude;
                float dThen = CapsuleMath.Planar(then - reference).magnitude;
                float retreat = dNow - dThen;
                return retreat > 0f ? retreat : 0f;
            }
        }

        // ---------------------------------------------------------------- configuration

        public void SetDefinitions(AttackDefinition dodge, AttackDefinition phial)
        {
            _dodgeDef = dodge;
            _phialDef = phial;
        }

        /// <summary>Weapons change in the hub and after death, never mid-fight (spec §13): only from Locomotion or Death.</summary>
        public bool TrySetWeapon(WeaponDefinition weapon)
        {
            if (weapon == null) return false;
            if (_weapon != null && _state != PlayerState.Locomotion && _state != PlayerState.Death && _state != PlayerState.ControlLocked) return false;
            _weapon = weapon;
            _motor.Weapon = weapon;
            if (_resolver != null)
            {
                _resolver.RegisterAttack(weapon.Light1); _resolver.RegisterAttack(weapon.Light2); _resolver.RegisterAttack(weapon.Light3);
                _resolver.RegisterAttack(weapon.Heavy); _resolver.RegisterAttack(weapon.Charged); _resolver.RegisterAttack(weapon.DodgeAttack);
                _resolver.RegisterAttack(weapon.GuardCounter); _resolver.RegisterAttack(weapon.Utility);
                for (int i = 0; i < weapon.ArtPartCount; i++) _resolver.RegisterAttack(weapon.ArtPart(i));
            }
            _buffer.ClearBuffered();
            return true;
        }

        /// <summary>Retry / scenario reset: Locomotion, buffers empty, instance tables of this actor cleared.</summary>
        public void ResetForAttempt(long tick)
        {
            _now = tick;
            _controlLocked = false;
            _attack = null;
            _instance = AttackInstanceId.None;
            _guardPressTick = -1;
            _counterWindowUntil = -1;
            _lightStage = 0;
            _recentCount = 0; _recentWrite = 0;
            for (int i = 0; i < GuardStreakCapacity; i++) _guardEntries[i] = long.MinValue;
            _positionCount = 0; _positionWrite = 0;
            _buffer.ClearBuffered();
            _buffer.ClearHolds();
            _resources.TollFrozen = false;
            PlayerState from = _state;
            _state = PlayerState.Locomotion;
            _enteredTick = tick;
            _publisher.Publish(new PlayerStateChanged(tick, from, PlayerState.Locomotion, 0, AttackInstanceId.None, Vector3.zero));
            StateEnteredHandler h = OnStateEntered;
            if (h != null) h(PlayerState.Locomotion, null, tick);
        }

        // ---------------------------------------------------------------- tick

        /// <summary>Driver phase PlayerState.</summary>
        public void Tick(long tick)
        {
            _now = tick;
            _lock.Tick(tick);
            RecordPosition();
            _resources.IsGuarding = IsGuardingState;
            if (_state == PlayerState.Death)
            {
                _motor.SetRooted();
                _motor.HoldFacing();
                return;
            }
            if (_state == PlayerState.ControlLocked)
            {
                _motor.SetRooted();
                _motor.HoldFacing();
                return;
            }
            if (_state != PlayerState.Victory)
            {
                if (_buffer.HardLockPressed) _lock.Toggle(tick, _motor.Position, AimOrForward());
                if (_buffer.TargetSwitchPressed) _lock.Switch(tick, _motor.Position, AimOrForward());
            }
            int local = (int)(tick - _enteredTick);
            switch (_state)
            {
                case PlayerState.Locomotion: TickLocomotion(); break;
                case PlayerState.Light1: case PlayerState.Light2: case PlayerState.Light3: TickAttack(true); break;
                case PlayerState.HeavyWindup: TickHeavyWindup(); break;
                case PlayerState.HeavyActive: case PlayerState.ChargedRelease: case PlayerState.DodgeAttack: case PlayerState.GuardCounter: case PlayerState.Utility:
                case PlayerState.ArtVigilDeflectCut: case PlayerState.ArtVigilTimeoutCut: case PlayerState.ArtMaulLand:
                case PlayerState.ArtGlaivePart1: case PlayerState.ArtGlaivePart2: case PlayerState.ArtGlaivePart3:
                    TickAttack(false); break;
                case PlayerState.ChargeHold: TickChargeHold(); break;
                case PlayerState.Dodge: TickDodge(local); break;
                case PlayerState.GuardEnter: TickGuardEnter(local); break;
                case PlayerState.GuardLoop: TickGuardLoop(); break;
                case PlayerState.GuardImpact: TickGuardImpact(local); break;
                case PlayerState.Deflect: TickDeflect(local); break;
                case PlayerState.GuardExit: TickGuardExit(local); break;
                case PlayerState.GuardBreak: TickTimedRooted(local, _baseline.GuardBreakTicks); break;
                case PlayerState.Heal: TickHeal(local); break;
                case PlayerState.ArtVigilStance: TickVigilStance(local); break;
                case PlayerState.ArtMaulLeap: TickMaulLeap(local); break;
                case PlayerState.ArtGlaiveRecover: TickTimedRooted(local, _weapon != null ? _weapon.ArtRecoverTicks : 0); break;
                case PlayerState.HurtLight: TickHurt(local, _baseline.HurtLightTicks); break;
                case PlayerState.HurtHeavy: TickHurt(local, _baseline.HurtHeavyTicks); break;
                case PlayerState.Grabbed: _motor.SetRooted(); _motor.HoldFacing(); break;
                case PlayerState.Victory: _motor.SetRooted(); _motor.HoldFacing(); break;
                case PlayerState.Interact: TickInteract(); break;
            }
        }

        private void RecordPosition()
        {
            _positions[_positionWrite] = _motor.Position;
            _positionWrite = (_positionWrite + 1) % PositionHistoryTicks;
            if (_positionCount < PositionHistoryTicks) _positionCount++;
        }

        private Vector3 AimOrForward()
        {
            return _buffer.HasAim && _buffer.AimWorld.sqrMagnitude > 1e-6f ? _buffer.AimWorld : _motor.Forward;
        }

        private float FacingTargetYaw()
        {
            if (_lock.Locked) return CapsuleMath.ForwardToYaw(_lock.Target.LockPoint(_now) - _motor.Position);
            return _buffer.HasAim ? CapsuleMath.ForwardToYaw(_buffer.AimWorld) : _motor.Yaw;
        }

        private float FacingRate()
        {
            return _lock.Locked ? _baseline.FacingSpeedLocked : _baseline.FacingSpeedFree;
        }

        /// <summary>Soft/hard-lock correction target (A3 §3.3): lock point, else the soft-lock candidate near the aim, else the aim itself.</summary>
        private float CorrectionTargetYaw()
        {
            if (_lock.Locked) return CapsuleMath.ForwardToYaw(_lock.Target.LockPoint(_now) - _motor.Position);
            Vector3 aim = AimOrForward();
            ILockTarget soft = _lock.SoftTarget(_now, _motor.Position, aim);
            if (soft != null) return CapsuleMath.ForwardToYaw(soft.LockPoint(_now) - _motor.Position);
            return CapsuleMath.ForwardToYaw(aim);
        }

        // ---------------------------------------------------------------- per-state ticks

        private void TickLocomotion()
        {
            _motor.SetFree(_buffer.MoveWorld, 1f);
            _motor.SetCorrectionCap(float.MaxValue);
            _motor.SetFacing(FacingTargetYaw(), FacingRate());
            if (_buffer.InteractPressed && InteractAllowed) { Enter(PlayerState.Interact, null); return; }
            TryAccept(CancelMask.All);
        }

        /// <summary>Hub prompts flip this; attacks in the hub remain flourish.</summary>
        public bool InteractAllowed { get; set; }

        private void TickAttack(bool allowCombo)
        {
            int attackLocal = (int)(_now - _attackStartTick);
            if (_attack.InTrackingWindow(attackLocal) && _attack.CorrectionCapDegrees > 0f) _motor.SetFacing(CorrectionTargetYaw(), FacingRate());
            else if (_attack.TurnRateDegPerSec > 0f) _motor.SetFacing(FacingTargetYaw(), _attack.TurnRateDegPerSec);
            else _motor.HoldFacing();
            CancelMask mask = _attack.CancelAllowedAt(attackLocal);
            if (mask != CancelMask.None && TryAccept(mask)) return;
            if (allowCombo && _attack.InComboWindow(attackLocal))
            {
                if (_buffer.Has(PlayerAction.Heavy) && _weapon.Heavy != null)
                {
                    _buffer.Consume(PlayerAction.Heavy);
                    if (_resources.TrySpend(_weapon.Heavy.StaminaCost, _now)) { _resources.NoteChainBroken(); EnterAttack(PlayerState.HeavyWindup, _weapon.Heavy, false); return; }
                    Refuse(PlayerAction.Heavy, RefusalReason.NoStamina);
                }
                else if (_buffer.Has(PlayerAction.Light) && _lightStage < 3 && _weapon.Light(_lightStage + 1) != null)
                {
                    _buffer.Consume(PlayerAction.Light);
                    AttackDefinition next = _weapon.Light(_lightStage + 1);
                    if (_resources.TrySpend(next.StaminaCost, _now)) { EnterLight(_lightStage + 1); return; }
                    Refuse(PlayerAction.Light, RefusalReason.NoStamina);
                }
            }
            int end = _attack.IsCharged ? _attack.RecoveryEndTicksFor(_chargeFraction) : _attack.Ticks.RecoveryEnd;
            if (attackLocal >= end) OnAttackEnded();
        }

        private void TickHeavyWindup()
        {
            int attackLocal = (int)(_now - _attackStartTick);
            if (_attack.InTrackingWindow(attackLocal) && _attack.CorrectionCapDegrees > 0f) _motor.SetFacing(CorrectionTargetYaw(), FacingRate());
            else _motor.HoldFacing();
            if (attackLocal >= _attack.Ticks.BranchAt)
            {
                if (_buffer.HeavyHeld && _weapon.Charged != null)
                {
                    if (_resources.Stamina <= 0f)
                    {
                        // Souls rule (A3 §1.2, spec §12.4 "committed at acceptance"): the charge is a second acceptance; with stamina
                        // exhausted it is refused with the restrained cue and the heavy already accepted continues as the neutral heavy.
                        Refuse(PlayerAction.Heavy, RefusalReason.NoStamina);
                        EnterContinuedAttack(PlayerState.HeavyActive);
                        return;
                    }
                    _chargeHeldTicks = attackLocal; // the hold is measured from the heavy press
                    Enter(PlayerState.ChargeHold, null);
                    _motor.SetRooted();
                    return;
                }
                EnterContinuedAttack(PlayerState.HeavyActive);
                return;
            }
            CancelMask mask = _attack.CancelAllowedAt(attackLocal);
            if (mask != CancelMask.None) TryAccept(mask);
        }

        private void TickChargeHold()
        {
            AttackDefinition charged = _weapon.Charged;
            _chargeHeldTicks++;
            _motor.SetRooted();
            _motor.SetCorrectionCap(float.MaxValue);
            _motor.SetFacing(FacingTargetYaw(), _weapon.ChargeHoldTurnRateDegPerSec);
            bool full = _chargeHeldTicks >= charged.Ticks.FullCharge;
            if (_buffer.HeavyHeld && !full) return;
            if (_chargeHeldTicks < charged.Ticks.ChargeThreshold)
            {
                // released before the threshold: the neutral heavy plays from the charge pose, timeline resumed at the branch tick
                _attack = _weapon.Heavy;
                _attackStartTick = _now - _attack.Ticks.BranchAt;
                EnterContinuedAttack(PlayerState.HeavyActive);
                return;
            }
            float extra = charged.StaminaCost - _weapon.Heavy.StaminaCost;
            if (extra > 0f) _resources.TrySpend(extra, _now);
            _chargeFraction = charged.ChargeFractionForHold(_chargeHeldTicks);
            EnterAttack(PlayerState.ChargedRelease, charged, false);
        }

        private void TickDodge(int local)
        {
            if (_lock.Locked) _motor.SetFacing(FacingTargetYaw(), _baseline.FacingSpeedLocked);
            else _motor.HoldFacing();
            if (local >= _baseline.DodgeAttackEarliestTick && _buffer.Has(PlayerAction.Light) && _weapon.DodgeAttack != null)
            {
                _buffer.Consume(PlayerAction.Light);
                if (_resources.TrySpend(_weapon.DodgeAttack.StaminaCost, _now))
                {
                    float frameYaw = _weapon.DodgeAttackDirection == DodgeAttackDirection.Travel ? _dodgeYaw : _motor.Yaw;
                    EnterAttack(PlayerState.DodgeAttack, _weapon.DodgeAttack, false, frameYaw);
                    return;
                }
                Refuse(PlayerAction.Light, RefusalReason.NoStamina);
            }
            if (local >= _baseline.DodgeLateCancelTick && TryAccept(CancelMask.All)) return;
            if (local >= _baseline.DodgeDurationTicks)
            {
                PushRecent(PlayerAction.Dodge, _enteredTick, _now, false);
                Enter(PlayerState.Locomotion, null);
            }
        }

        private void TickGuardEnter(int local)
        {
            _motor.SetFree(_buffer.MoveWorld, _baseline.GuardMoveSpeedScale);
            _motor.SetFacing(FacingTargetYaw(), FacingRate() * _baseline.GuardFacingScale);
            if (TryAccept(CancelMask.Dodge | CancelMask.Art)) return;
            if (local >= _baseline.GuardEnterTicks) Enter(_buffer.GuardHeld ? PlayerState.GuardLoop : PlayerState.GuardExit, null);
        }

        private void TickGuardLoop()
        {
            _motor.SetFree(_buffer.MoveWorld, _baseline.GuardMoveSpeedScale);
            _motor.SetFacing(FacingTargetYaw(), FacingRate() * _baseline.GuardFacingScale);
            if (_buffer.Has(PlayerAction.Guard)) _buffer.Consume(PlayerAction.Guard); // re-press without release never reopens the window
            if (!_buffer.GuardHeld) { Enter(PlayerState.GuardExit, null); return; }
            if (TryAccept(CancelMask.Dodge | CancelMask.Art | CancelMask.Phial)) return;
            if (_buffer.Has(PlayerAction.Light) || _buffer.Has(PlayerAction.Heavy))
            {
                if (CounterWindowOpen && _weapon.GuardCounter != null) { TryEnterCounter(); return; }
                Enter(PlayerState.GuardExit, null); // the buffered attack is consumed by GuardExit's open cancel
            }
        }

        private void TickGuardImpact(int local)
        {
            _motor.SetRooted();
            _motor.HoldFacing();
            if (_buffer.Has(PlayerAction.Guard)) _buffer.Consume(PlayerAction.Guard);
            if ((_buffer.Has(PlayerAction.Light) || _buffer.Has(PlayerAction.Heavy)) && CounterWindowOpen && _weapon.GuardCounter != null) { TryEnterCounter(); return; }
            if (TryAccept(CancelMask.Dodge)) return;
            if (local >= _baseline.GuardImpactTicks) Enter(_buffer.GuardHeld ? PlayerState.GuardLoop : PlayerState.GuardExit, null);
        }

        private void TickDeflect(int local)
        {
            _motor.SetRooted();
            _motor.HoldFacing();
            if (_buffer.Has(PlayerAction.Guard)) _buffer.Consume(PlayerAction.Guard);
            if (local >= _baseline.DeflectCancelFromTick)
            {
                if ((_buffer.Has(PlayerAction.Light) || _buffer.Has(PlayerAction.Heavy)) && _weapon.GuardCounter != null) { TryEnterCounter(); return; }
                if (TryAccept(CancelMask.Dodge | CancelMask.Art)) return;
            }
            if (local >= _baseline.DeflectTicks) Enter(_buffer.GuardHeld ? PlayerState.GuardLoop : PlayerState.Locomotion, null);
        }

        private void TickGuardExit(int local)
        {
            _motor.SetFree(_buffer.MoveWorld, 1f);
            _motor.SetFacing(FacingTargetYaw(), FacingRate());
            if (TryAccept(CancelMask.All)) return;
            if (local >= _baseline.GuardExitTicks) Enter(PlayerState.Locomotion, null);
        }

        private void TickTimedRooted(int local, int duration)
        {
            _motor.SetRooted();
            _motor.HoldFacing();
            if (local >= duration) Enter(PlayerState.Locomotion, null);
        }

        private void TickHurt(int local, int duration)
        {
            _motor.HoldFacing();
            if (local >= duration)
            {
                _motor.SetRooted();
                Enter(PlayerState.Locomotion, null);
            }
        }

        private void TickHeal(int local)
        {
            _motor.SetFree(_buffer.MoveWorld, _baseline.PhialMoveSpeedScale);
            _motor.SetFacing(FacingTargetYaw(), FacingRate());
            if (!_phialApplied && local >= _baseline.PhialApplyTick)
            {
                _phialApplied = true;
                float before = _resources.Health;
                if (_resources.ApplyPhial(_now))
                    _publisher.Publish(new PhialEvent(_now, PhialPhase.Applied, _resources.Phials, _resources.Health - before));
            }
            if (local >= _baseline.PhialCancelFromTick && TryAccept(CancelMask.Dodge | CancelMask.Guard))
            {
                _publisher.Publish(new PhialEvent(_now, PhialPhase.Finished, _resources.Phials, 0f));
                return;
            }
            if (local >= _baseline.PhialDurationTicks)
            {
                _publisher.Publish(new PhialEvent(_now, PhialPhase.Finished, _resources.Phials, 0f));
                PushRecent(PlayerAction.Phial, _enteredTick, _now, _phialApplied);
                Enter(PlayerState.Locomotion, null);
            }
        }

        private void TickVigilStance(int local)
        {
            _motor.SetRooted();
            _motor.HoldFacing();
            if (_stanceDeflected) return; // OnStanceDeflected already transitioned
            if (local >= _attack.Ticks.RecoveryEnd)
            {
                _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Timeout));
                EnterAttack(PlayerState.ArtVigilTimeoutCut, _weapon.ArtPart(2), false);
            }
        }

        private void TickMaulLeap(int local)
        {
            _motor.HoldFacing();
            if (local >= _attack.Ticks.RecoveryEnd)
            {
                _directLanded = false; _outerLanded = false;
                EnterAttack(PlayerState.ArtMaulLand, _weapon.ArtPart(1), false);
            }
        }

        private void TickInteract()
        {
            _motor.SetRooted();
            _motor.HoldFacing();
            if (_buffer.Has(PlayerAction.Dodge) || _buffer.Has(PlayerAction.Guard)) { _buffer.ClearBuffered(); Enter(PlayerState.Locomotion, null); }
        }

        // ---------------------------------------------------------------- acceptance

        private bool TryAccept(CancelMask allowed)
        {
            PlayerAction action;
            InputBuffer.Entry entry;
            if (!_buffer.TryBest(allowed, out action, out entry)) return false;
            switch (action)
            {
                case PlayerAction.Dodge:
                    _buffer.Consume(action);
                    if (!_resources.TrySpend(_baseline.DodgeStamina, _now)) { Refuse(action, RefusalReason.NoStamina); return false; }
                    Accept(action, entry.PressTick, _baseline.DodgeStamina);
                    EnterDodge(entry.MoveWorld.sqrMagnitude > 1e-6f ? entry.MoveWorld : _buffer.MoveWorld);
                    return true;
                case PlayerAction.Guard:
                    _buffer.Consume(action);
                    Accept(action, entry.PressTick, 0f);
                    EnterGuard(entry.PressTick, true);
                    return true;
                case PlayerAction.WeaponArt:
                    _buffer.Consume(action);
                    if (_weapon == null || _weapon.ArtPartCount == 0) { Refuse(action, RefusalReason.WrongState); return false; }
                    if (!_resources.CanAffordArt) { Refuse(action, RefusalReason.NoToll); return false; }
                    if (!EnterArt(entry)) { Refuse(action, RefusalReason.WrongState); return false; }
                    return true;
                case PlayerAction.Utility:
                    _buffer.Consume(action);
                    if (_weapon == null || _weapon.Utility == null) { Refuse(action, RefusalReason.WrongState); return false; }
                    if (!_resources.TrySpend(_weapon.Utility.StaminaCost, _now)) { Refuse(action, RefusalReason.NoStamina); return false; }
                    Accept(action, entry.PressTick, _weapon.Utility.StaminaCost);
                    EnterAttack(PlayerState.Utility, _weapon.Utility, false);
                    return true;
                case PlayerAction.Heavy:
                    _buffer.Consume(action);
                    if (_weapon == null || _weapon.Heavy == null) { Refuse(action, RefusalReason.WrongState); return false; }
                    if (!_resources.TrySpend(_weapon.Heavy.StaminaCost, _now)) { Refuse(action, RefusalReason.NoStamina); return false; }
                    Accept(action, entry.PressTick, _weapon.Heavy.StaminaCost);
                    _resources.NoteChainBroken();
                    EnterAttack(PlayerState.HeavyWindup, _weapon.Heavy, false);
                    return true;
                case PlayerAction.Light:
                    _buffer.Consume(action);
                    if (_weapon == null || _weapon.Light1 == null) { Refuse(action, RefusalReason.WrongState); return false; }
                    if (!_resources.TrySpend(_weapon.Light1.StaminaCost, _now)) { Refuse(action, RefusalReason.NoStamina); return false; }
                    Accept(action, entry.PressTick, _weapon.Light1.StaminaCost);
                    EnterLight(1);
                    return true;
                case PlayerAction.Phial:
                    _buffer.Consume(action);
                    if (_resources.Phials <= 0) { Refuse(action, RefusalReason.WrongState); return false; }
                    Accept(action, entry.PressTick, 0f);
                    EnterHeal();
                    return true;
            }
            return false;
        }

        private void Accept(PlayerAction action, long pressTick, float stamina)
        {
            _resources.NoteActivity(_now);
            _publisher.Publish(new ActionAccepted(_now, action, pressTick, stamina));
        }

        private void Refuse(PlayerAction action, RefusalReason reason)
        {
            _publisher.Publish(new ActionRefused(_now, action, reason));
        }

        private void TryEnterCounter()
        {
            _buffer.Consume(PlayerAction.Light);
            _buffer.Consume(PlayerAction.Heavy);
            AttackDefinition counter = _weapon.GuardCounter;
            if (!_resources.TrySpend(counter.StaminaCost, _now)) { Refuse(PlayerAction.Light, RefusalReason.NoStamina); return; }
            Accept(PlayerAction.Light, _now, counter.StaminaCost);
            _counterWindowUntil = -1;
            EnterAttack(PlayerState.GuardCounter, counter, false);
        }

        private bool EnterArt(InputBuffer.Entry entry)
        {
            switch (_weapon.WeaponId)
            {
                case WeaponId.VigilBlade:
                    if (_weapon.ArtPartCount < 3) return false;
                    if (!_resources.TryConsumeToll(_baseline.MaxToll, _now)) return false;
                    Accept(PlayerAction.WeaponArt, entry.PressTick, 0f);
                    _stanceDeflected = false;
                    _publisher.Publish(new WeaponArtStarted(_now, _weapon.WeaponId, 0));
                    EnterAttack(PlayerState.ArtVigilStance, _weapon.ArtPart(0), false);
                    return true;
                case WeaponId.GraveMaul:
                {
                    if (_weapon.ArtPartCount < 2) return false;
                    if (!_resources.TryConsumeToll(_baseline.MaxToll, _now)) return false;
                    Accept(PlayerAction.WeaponArt, entry.PressTick, 0f);
                    _publisher.Publish(new WeaponArtStarted(_now, _weapon.WeaponId, 0));
                    AttackDefinition leap = _weapon.ArtPart(0);
                    Vector3 dir = entry.AimWorld.sqrMagnitude > 1e-6f ? entry.AimWorld : AimOrForward();
                    Vector3 target = _motor.ResolveLeapTarget(dir, MaulLeapRangeMetres, _motor.Radius + 0.1f, _now);
                    EnterAttack(PlayerState.ArtMaulLeap, leap, false);
                    _motor.SetCorrectionCap(float.MaxValue);
                    _motor.SetFacing(CapsuleMath.ForwardToYaw(dir), _baseline.FacingSpeedFree);
                    _motor.BeginLeap(target, leap.Ticks.RecoveryEnd);
                    return true;
                }
                case WeaponId.ThornGlaive:
                {
                    if (_weapon.ArtPartCount < 3) return false;
                    AttackDefinition part1 = _weapon.ArtPart(0);
                    if (!_resources.TryConsumeToll(_baseline.MaxToll, _now)) return false;
                    if (part1.StaminaCost > 0f) _resources.TrySpend(part1.StaminaCost, _now); // 38 total at entry (spec)
                    Accept(PlayerAction.WeaponArt, entry.PressTick, part1.StaminaCost);
                    _publisher.Publish(new WeaponArtStarted(_now, _weapon.WeaponId, 1));
                    Vector3 dir = entry.AimWorld.sqrMagnitude > 1e-6f ? entry.AimWorld : AimOrForward();
                    EnterAttack(PlayerState.ArtGlaivePart1, part1, false, CapsuleMath.ForwardToYaw(dir));
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>Funeral Drop ground target range (spec §13.2: "within 4.0 meters").</summary>
        public const float MaulLeapRangeMetres = 4.0f;

        // ---------------------------------------------------------------- entries

        private void EnterLight(int stage)
        {
            _lightStage = stage;
            if (stage == 1) _resources.NoteChainStarted();
            PlayerState s = stage == 1 ? PlayerState.Light1 : (stage == 2 ? PlayerState.Light2 : PlayerState.Light3);
            EnterAttack(s, _weapon.Light(stage), false);
        }

        private void EnterDodge(Vector3 moveWorld)
        {
            Vector3 dir = moveWorld;
            dir.y = 0f;
            if (dir.magnitude < _baseline.MoveDeadZone)
            {
                if (_lock.Locked) dir = _motor.Position - _lock.Target.LockPoint(_now);
                else if (_buffer.HasAim) dir = -_buffer.AimWorld;
                else dir = -_motor.Forward;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < 1e-8f) dir = -_motor.Forward;
            dir.Normalize();
            _dodgeYaw = CapsuleMath.ForwardToYaw(dir);
            _stateDirection = dir;
            _resources.NoteChainBroken();
            Enter(PlayerState.Dodge, null);
            MotionSpec spec = _dodgeDef != null ? _dodgeDef.Motion : new MotionSpec { forwardMetres = _baseline.DodgeTravelMetres, start = 0f, end = (float)(_baseline.DodgeTravelEndTick * Sim.FixedDeltaD) };
            _motor.BeginAuthored(spec, _dodgeYaw, _motor.DodgeDistanceMultiplier, _now);
            _motor.SetCorrectionCap(float.MaxValue);
        }

        private void EnterGuard(long pressTick, bool fresh)
        {
            _guardPressTick = fresh ? pressTick : -1;
            _guardEntries[_guardEntryWrite] = _now;
            _guardEntryWrite = (_guardEntryWrite + 1) % GuardStreakCapacity;
            _resources.NoteChainBroken();
            Enter(PlayerState.GuardEnter, null);
            _resources.IsGuarding = true;
            if (fresh && _resolver != null) _resolver.OnGuardPressed(_id, pressTick);
        }

        private void EnterHeal()
        {
            _phialApplied = false;
            _resources.NoteChainBroken();
            Enter(PlayerState.Heal, null);
            _publisher.Publish(new PhialEvent(_now, PhialPhase.Started, _resources.Phials, 0f));
        }

        private void EnterAttack(PlayerState state, AttackDefinition def, bool keepInstance)
        {
            EnterAttack(state, def, keepInstance, _motor.Yaw);
        }

        private void EnterAttack(PlayerState state, AttackDefinition def, bool keepInstance, float motionFrameYaw)
        {
            _attack = def;
            _attackStartTick = _now;
            if (!keepInstance)
            {
                _instance = Mint();
                for (int i = 0; i < MaxWindows; i++) _windowInstances[i] = AttackInstanceId.None;
            }
            if (state != PlayerState.ChargedRelease) _chargeFraction = 0f;
            _landedInState = false;
            if (_resolver != null && def != null) _resolver.RegisterAttack(def);
            _stateDirection = CapsuleMath.YawToForward(motionFrameYaw);
            Enter(state, def);
            if (def != null)
            {
                _motor.SetCorrectionCap(def.CorrectionCapDegrees > 0f ? def.CorrectionCapDegrees : 0f);
                if (!def.Motion.IsZero) _motor.BeginAuthored(def.Motion, motionFrameYaw, 1f, _now);
                else _motor.SetRooted();
                _publisher.Publish(new AttackStarted(_now, _id, def.IdHash, _instance, _chargeFraction));
            }
        }

        /// <summary>HeavyWindup → HeavyActive: same definition, timeline and instance; only the state label changes.</summary>
        private void EnterContinuedAttack(PlayerState state)
        {
            Enter(state, _attack);
        }

        private void Enter(PlayerState next, AttackDefinition def)
        {
            PlayerState from = _state;
            bool wasAttack = IsAttackState;
            _state = next;
            _enteredTick = _now;
            if (!IsAttackState && next != PlayerState.ChargeHold) _attack = null;
            if (def != null) _attack = def;
            if (!IsGuardingState) _resources.IsGuarding = false;
            if (from != PlayerState.GuardEnter && from != PlayerState.GuardLoop && from != PlayerState.GuardImpact && from != PlayerState.Deflect) { }
            if (!IsGuardingState && next != PlayerState.GuardExit) _guardPressTick = -1;
            if (wasAttack && !IsAttackState && next != PlayerState.ChargeHold && next != PlayerState.Locomotion) { /* attack cancelled by a non-attack state; hitbox closes as ActiveDefinition turns null */ }
            if (next == PlayerState.Locomotion || next == PlayerState.GuardExit) { _motor.SetFree(_buffer.MoveWorld, 1f); _motor.SetCorrectionCap(float.MaxValue); }
            RefreshHolds();
            _publisher.Publish(new PlayerStateChanged(_now, from, next, _attack != null ? _attack.IdHash : 0, _instance, _stateDirection));
            StateEnteredHandler h = OnStateEntered;
            if (h != null) h(next, _attack, _now);
        }

        /// <summary>
        /// Chain rule (fix wave 2, critic cycle 1 defect 10; A3 §2.4–2.6, BALANCE §2): a Light/Heavy press made anywhere inside
        /// Light1/Light2 is held until that attack's combo window opens (then the BALANCE buffer counts from the opening tick),
        /// and a Light inside a Dodge is held until the dodge-attack tick. Cancel actions (dodge, guard, art, utility, phial)
        /// keep their BALANCE buffer lengths from the press (spec §12.4: "dodge input may buffer during late recovery").
        /// Holds are rewritten at every state entry, so none outlives the state that set it.
        /// </summary>
        private void RefreshHolds()
        {
            _buffer.ClearHolds();
            switch (_state)
            {
                case PlayerState.Light1:
                case PlayerState.Light2:
                    if (_attack != null && _attack.HasComboWindow && _lightStage < 3)
                    {
                        long open = _attackStartTick + _attack.Ticks.ComboStart;
                        if (_weapon != null && _weapon.Light(_lightStage + 1) != null) _buffer.SetHold(PlayerAction.Light, open);
                        if (_weapon != null && _weapon.Heavy != null) _buffer.SetHold(PlayerAction.Heavy, open);
                    }
                    break;
                case PlayerState.Dodge:
                    if (_weapon != null && _weapon.DodgeAttack != null) _buffer.SetHold(PlayerAction.Light, _enteredTick + _baseline.DodgeAttackEarliestTick);
                    break;
            }
        }

        private AttackInstanceId Mint()
        {
            _sequence++;
            return AttackInstanceId.Mint(_id, _sequence);
        }

        private void PushRecent(PlayerAction action, long start, long end, bool landed)
        {
            _recent[_recentWrite] = new RecentAction(action, start, end, landed);
            _recentWrite = (_recentWrite + 1) % RecentActionCapacity;
            if (_recentCount < RecentActionCapacity) _recentCount++;
        }

        private void OnAttackEnded()
        {
            AttackDefinition ended = _attack;
            PlayerState s = _state;
            switch (s)
            {
                case PlayerState.Light1: case PlayerState.Light2:
                    PushRecent(PlayerAction.Light, _attackStartTick, _now, _landedInState);
                    _resources.NoteChainBroken();
                    _lightStage = 0;
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.Light3:
                    PushRecent(PlayerAction.Light, _attackStartTick, _now, _landedInState);
                    _resources.NoteChainCompleted(_now);
                    _lightStage = 0;
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.HeavyActive: case PlayerState.ChargedRelease:
                    PushRecent(PlayerAction.Heavy, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.DodgeAttack:
                    PushRecent(PlayerAction.Light, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.GuardCounter:
                    PushRecent(PlayerAction.Light, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.Utility:
                    PushRecent(PlayerAction.Utility, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.ArtVigilDeflectCut: case PlayerState.ArtVigilTimeoutCut:
                    PushRecent(PlayerAction.WeaponArt, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.ArtMaulLand:
                    _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, _directLanded ? WeaponArtResult.LandedDirect : (_outerLanded ? WeaponArtResult.LandedOuter : WeaponArtResult.Missed)));
                    PushRecent(PlayerAction.WeaponArt, _attackStartTick, _now, _directLanded || _outerLanded);
                    Enter(PlayerState.Locomotion, null);
                    return;
                case PlayerState.ArtGlaivePart1:
                    if (_landedInState) { _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Part1)); EnterAttack(PlayerState.ArtGlaivePart2, _weapon.ArtPart(1), false, _motor.Yaw); }
                    else { _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Missed)); PushRecent(PlayerAction.WeaponArt, _attackStartTick, _now, false); Enter(PlayerState.ArtGlaiveRecover, null); }
                    return;
                case PlayerState.ArtGlaivePart2:
                    if (_landedInState) { _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Part2)); EnterAttack(PlayerState.ArtGlaivePart3, _weapon.ArtPart(2), false, _motor.Yaw); }
                    else { _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Missed)); PushRecent(PlayerAction.WeaponArt, _attackStartTick, _now, false); Enter(PlayerState.ArtGlaiveRecover, null); }
                    return;
                case PlayerState.ArtGlaivePart3:
                    _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, _landedInState ? WeaponArtResult.Part3 : WeaponArtResult.Missed));
                    PushRecent(PlayerAction.WeaponArt, _attackStartTick, _now, _landedInState);
                    Enter(PlayerState.Locomotion, null);
                    return;
                default:
                    Enter(PlayerState.Locomotion, null);
                    return;
            }
        }

        // ---------------------------------------------------------------- combat callbacks (resolver → player)

        /// <summary>IAttackFeedback: own hit resolved (Reaping Passage gating, chain bookkeeping, Funeral Drop result).</summary>
        public void OnOwnAttackOutcome(in HitRequest request, HitOutcome outcome, float healthApplied, float breakApplied)
        {
            bool landed = outcome == HitOutcome.HitLanded || outcome == HitOutcome.Lethal || outcome == HitOutcome.Guarded || outcome == HitOutcome.PerfectGuarded;
            if (!landed) return;
            if (request.Instance == _instance) { _landedInState = true; if (_state == PlayerState.ArtMaulLand) _directLanded = true; }
            else if (_state == PlayerState.ArtMaulLand) _outerLanded = true;
            else _landedInState = true;
        }

        /// <summary>IGuardOutcomeReceiver: same-tick guard outcome.</summary>
        public void OnGuardOutcome(HitOutcome outcome, in HitContext ctx)
        {
            if (_state == PlayerState.Death) return;
            if (outcome == HitOutcome.PerfectGuarded)
            {
                if (_state == PlayerState.ArtVigilStance) return; // handled by OnStanceDeflected
                _guardPressTick = -1; // once per instance; the window closes on success
                Enter(PlayerState.Deflect, null);
                _motor.SetRooted();
            }
            else if (outcome == HitOutcome.Guarded)
            {
                if (_state == PlayerState.GuardEnter || _state == PlayerState.GuardLoop) { Enter(PlayerState.GuardImpact, null); _motor.SetRooted(); }
            }
        }

        /// <summary>IGuardSource.OpenCounterWindow (weapon window: Vigil 0.65 / Maul 0.70 / Glaive 0.65).</summary>
        public void OpenCounterWindow(int attackIdHash)
        {
            _counterWindowUntil = _now + (_weapon != null ? _weapon.CounterWindowTicks : 0);
        }

        /// <summary>IGuardSource.GuardBreak: stamina hit 0 on a guarded hit → GuardBreak 1.15 s, buffers cleared, no re-guard.</summary>
        public void GuardBreak()
        {
            if (_state == PlayerState.Death) return;
            _buffer.ClearBuffered();
            _counterWindowUntil = -1;
            _guardPressTick = -1;
            Enter(PlayerState.GuardBreak, null);
            _motor.SetRooted();
        }

        /// <summary>IDeflectStance.</summary>
        public bool IsDeflectStanceActive(long tick)
        {
            return _state == PlayerState.ArtVigilStance && !_stanceDeflected;
        }

        public void OnStanceDeflected(in HitRequest request)
        {
            if (_state != PlayerState.ArtVigilStance) return;
            _stanceDeflected = true;
            _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Deflected));
            EnterAttack(PlayerState.ArtVigilDeflectCut, _weapon.ArtPart(1), false);
        }

        /// <summary>IDamageable.ApplyReaction: hurt transition unless the resolver already decided hyperarmor (kind None).</summary>
        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx)
        {
            if (kind == ReactionKind.None || _state == PlayerState.Death) return;
            if (_state == PlayerState.Heal && !_phialApplied) _publisher.Publish(new PhialEvent(_now, PhialPhase.Interrupted, _resources.Phials, 0f));
            if (IsArtState) _publisher.Publish(new WeaponArtResolved(_now, _weapon.WeaponId, WeaponArtResult.Missed));
            if (_state == PlayerState.ChargeHold || IsAttackState) PushRecent(PlayerAction.Light, _attackStartTick, _now, _landedInState);
            _resources.NoteChainBroken();
            _buffer.ClearBuffered();
            _counterWindowUntil = -1;
            _lightStage = 0;
            _attack = null;
            PlayerState next = kind == ReactionKind.Grabbed ? PlayerState.Grabbed : (kind == ReactionKind.LightStagger ? PlayerState.HurtLight : PlayerState.HurtHeavy);
            Vector3 dir = -CapsuleMath.Planar(normal);
            if (knockback.Direction == KnockbackDirection.Authored)
            {
                Vector3 fwd = CapsuleMath.Planar(normal).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                dir = fwd * knockback.Authored.z + right * knockback.Authored.x;
            }
            _stateDirection = dir.sqrMagnitude > 1e-6f ? dir.normalized : -_motor.Forward;
            Enter(next, null);
            if (knockback.Metres > 0f && next != PlayerState.Grabbed) _motor.BeginKnockback(_stateDirection, knockback.Metres, knockback.Seconds);
            else _motor.SetRooted();
        }

        private bool IsArtState
        {
            get
            {
                switch (_state)
                {
                    case PlayerState.ArtVigilStance: case PlayerState.ArtVigilDeflectCut: case PlayerState.ArtVigilTimeoutCut:
                    case PlayerState.ArtMaulLeap: case PlayerState.ArtMaulLand:
                    case PlayerState.ArtGlaivePart1: case PlayerState.ArtGlaivePart2: case PlayerState.ArtGlaivePart3:
                        return true;
                    default: return false;
                }
            }
        }

        /// <summary>Boss releases a grab (boss-driven duration); 0.48 s post-hit protection is the resolver's.</summary>
        public void ReleaseGrab()
        {
            if (_state == PlayerState.Grabbed) Enter(PlayerState.Locomotion, null);
        }

        /// <summary>IDamageable.MarkDead: one Death entry; buffers and hitboxes cancelled.</summary>
        public void MarkDead(in HitContext ctx)
        {
            if (_state == PlayerState.Death) return;
            _resources.MarkDead();
            _resources.OnDeath(_now);
            _buffer.ClearBuffered();
            _attack = null;
            _counterWindowUntil = -1;
            _guardPressTick = -1;
            _lock.Unlock(_now, LockChangeReason.Death);
            Enter(PlayerState.Death, null);
            _motor.SetRooted();
        }

        /// <summary>ArenaIntro / PhaseTransition / cinematics: buffers cleared at entry and exit; a held guard resumes at exit with no perfect window.</summary>
        public void EnterControlLock(ControlLockReason reason)
        {
            if (_state == PlayerState.Death) return;
            _controlLocked = true;
            _buffer.ClearBuffered();
            _attack = null;
            _counterWindowUntil = -1;
            Enter(PlayerState.ControlLocked, null);
            _motor.SetRooted();
        }

        public void ExitControlLock()
        {
            if (_state != PlayerState.ControlLocked) { _controlLocked = false; return; }
            _controlLocked = false;
            _buffer.ClearBuffered();
            if (_buffer.GuardHeld) EnterGuard(_now, false);
            else Enter(PlayerState.Locomotion, null);
        }

        public void EnterVictory()
        {
            if (_state == PlayerState.Death) return;
            _buffer.ClearBuffered();
            _attack = null;
            _resources.TollFrozen = true;
            Enter(PlayerState.Victory, null);
            _motor.SetRooted();
        }

        public void EndVictory()
        {
            if (_state == PlayerState.Victory) { _resources.TollFrozen = false; Enter(PlayerState.Locomotion, null); }
        }

        public void EndInteract()
        {
            if (_state == PlayerState.Interact) Enter(PlayerState.Locomotion, null);
        }
    }
}
