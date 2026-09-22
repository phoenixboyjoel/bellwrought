// Bellwrought.Bosses — the Break dummy for the Combat Laboratory (GOALS Fencepost 1 "Break Dummy"; spec §14.5 Practice Effigy).
// IDamageable / IBreakable / IHitReceiver / ILockTarget target driven by the same CombatResolver as future bosses: the
// resolver calls ApplyHealthDamage / ApplyBreak; this component never subtracts health on its own. Scripted behaviours
// (idle, guarding, telegraphed swing, perfect-guard trainer) emit HitboxActivated + TelegraphStarted so the Frame Lab and
// captures can measure reaction windows; a SelectionAuditLog row is written per swing for the F1 overlay.
//
// Fix wave 2 (critic cycle 1, defect 6 "Break payoff invisible" + P2 refill/placement): the effigy is also the Lab's
// IBossEncounter (State/ForceAttack/FreezeAi readable through Contracts), exposes a broken-state view (PosePhase,
// InRiposteWindow, RiposteOpen/CloseTick) that PracticeEffigyPose turns into a tilt for the whole window, publishes the
// window open/close (BossStateChanged Stagger→RiposteWindow, BreakEnded) and keeps BreakMeterChanged consistent with the
// meter (decay and the reset-to-0 at window end are published), refills health only through EffigyRefillModel (10 s idle,
// never inside a Break, 3 s grace after the window), and accepts scenario placement (PlaceAt) + start state (SetScenarioStart).
//
// D-6 (Wave D): the effigy now also implements Bellwrought.Combat.IAttackTrackSource, so its telegraphed swing actually
// reaches the CombatResolver. Until Wave D the swing published a hitbox, played its tell and could not touch the player -
// Docs/PLAYING.md told the player the effigy could be guarded, perfect guarded and dodged, and none of it was true,
// because nothing ever turned the swing into a HitRequest. It travels the player's own HitDetection path now.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses
{
    [DisallowMultipleComponent]
    public sealed class PracticeEffigy : MonoBehaviour, IDamageable, IBreakable, IHitReceiver, ILockTarget, IActiveHitShapeSource, IAttackTrackSource,
        ISimulationStep, IEncounterReset, ISeedable, IBossEncounter
    {
        /// <summary>Decay republish cadence for BreakMeterChanged (0.1 s); reaching 0 and the window-end reset always publish.</summary>
        public const int MeterPublishIntervalTicks = 6;

        private enum ForcedSwing : byte { None, Swing, Trainer }

        private sealed class EffigyPhaseView : IBossPhase
        {
            private readonly float _entryHp;
            public EffigyPhaseView(float entryHp) { _entryHp = entryHp; }
            public int Index => 1;
            public float EntryAbsoluteHp => _entryHp;
        }

        private static readonly string[] AttackIdList = { PracticeEffigyDefinition.SwingAttackId, PracticeEffigyDefinition.TrainerAttackId };

        [SerializeField] private PracticeEffigyDefinition definition;
        [SerializeField, Tooltip("Stable per-encounter combatant id (player = 1 by convention).")] private int combatantId = 2;
        [SerializeField, Tooltip("Optional: wired by the Combat Lab scene generator. Otherwise call Bind().")] private SimulationDriver driver;

        private BreakMeterModel _break;
        private GuardMeterModel _guard;
        private EffigyRefillModel _refill;
        private SelectionAuditLog _audit;
        private EffigyPhaseView _phaseView;
        private ICombatClock _clock;
        private IPresentationEventPublisher _publisher;
        private CombatantId _id;
        private Vector3 _position;
        private float _yaw;
        private float _health;
        private bool _dead;
        private bool _invulnerable;
        private bool _frozen;
        private ForcedSwing _forced = ForcedSwing.None;
        private EffigyBehaviour _behaviour;
        private EffigyAttackPhase _phase = EffigyAttackPhase.Idle;
        private long _phaseEnteredTick;
        private int _recoverTicks;
        private bool _recoverIsGetUp;
        private bool _swingIsTrainer;
        private long _nextSwingTick;
        private long _lastMeterPublishTick = long.MinValue;
        private float _startHealth = -1f;
        private float _startBreak;
        private AttackInstanceId _activeInstance = AttackInstanceId.None;
        private uint _instanceSequence;
        private int[] _guardTableHashes = new int[0];
        private GuardDamageClass[] _guardTableClasses = new GuardDamageClass[0];
        private int _swingAttackIdHash;
        private int _trainerAttackIdHash;
        // D-6: the Combat definitions behind the two swing ids, and the window the resolver is told about.
        private AttackDefinition _swingAttack;
        private AttackDefinition _trainerAttack;
        private AttackDefinition[] _attacks = Array.Empty<AttackDefinition>();
        private long _activeWindowStartTick;
        private uint _seed = 1u;
        private bool _built;
        private bool _bound;
        private int _swingCount;
        private int _guardedHits;
        private int _lastGuardDamageApplied;
        private int _refillCount;

        // ---------------------------------------------------------------- wiring

        public PracticeEffigyDefinition Definition => definition;
        public ISelectionAuditView AuditLog => _audit;
        public BreakMeterModel BreakModel => _break;
        public GuardMeterModel GuardModel => _guard;
        public EffigyRefillModel RefillModel => _refill;
        public EffigyBehaviour Behaviour => _behaviour;
        public EffigyAttackPhase AttackPhase => _phase;
        public bool IsBound => _bound;
        public int SwingCount => _swingCount;
        public int GuardedHits => _guardedHits;
        public int RefillCount => _refillCount;
        /// <summary>FreezeAi / SuppressAutonomy: no autonomous swings; forced ones still run. Survives ResetEncounter (a scenario/dev setting).</summary>
        public bool AiFrozen => _frozen;
        /// <summary>The bound clock (null before Bind). PracticeEffigyPose times the broken pose from it, never from wall time.</summary>
        public ICombatClock Clock => _clock;
        /// <summary>Render interpolation fraction of the bound driver (0 when stepping / unbound).</summary>
        public float PresentationAlpha => driver != null ? driver.InterpolationAlpha : 0f;

        /// <summary>Tick at which the next active window opens (trainer / swing), long.MinValue when idle. Overlay draws the countdown.</summary>
        public long NextActiveStartTick
        {
            get
            {
                if (_phase == EffigyAttackPhase.Telegraph) return _phaseEnteredTick + CurrentTellTicks;
                if (_phase == EffigyAttackPhase.Idle && IsAttackingBehaviour && !_frozen) return _nextSwingTick + CurrentTellTicks;
                return long.MinValue;
            }
        }

        /// <summary>BossState view of the effigy cycle for HUD/overlay code written against bosses (also IBossEncounter.State).</summary>
        public BossState StateView
        {
            get
            {
                switch (_phase)
                {
                    case EffigyAttackPhase.Telegraph: return BossState.Telegraph;
                    case EffigyAttackPhase.Active: return BossState.Attack;
                    case EffigyAttackPhase.Recover: return BossState.Recover;
                    case EffigyAttackPhase.GuardBroken: return BossState.Stagger;
                    case EffigyAttackPhase.Stagger: return BossState.Stagger;
                    case EffigyAttackPhase.Riposte: return BossState.RiposteWindow;
                    default: return BossState.Acquire;
                }
            }
        }

        // ---------------------------------------------------------------- broken-state view (presentation reads; never mutates)

        /// <summary>Presentation phase of the Break cycle: Stagger → Riposte → GetUp (the Recover after a window) → Upright.</summary>
        public EffigyPosePhase PosePhase
        {
            get
            {
                switch (_phase)
                {
                    case EffigyAttackPhase.Stagger: return EffigyPosePhase.Stagger;
                    case EffigyAttackPhase.Riposte: return EffigyPosePhase.Riposte;
                    case EffigyAttackPhase.Recover: return _recoverIsGetUp ? EffigyPosePhase.GetUp : EffigyPosePhase.Upright;
                    default: return EffigyPosePhase.Upright;
                }
            }
        }
        /// <summary>Tick the current attack/Break phase was entered (pose curves count from here).</summary>
        public long PhaseEnteredTick => _phaseEnteredTick;
        /// <summary>True from the Break crossing through the get-up: the effigy must read as broken.</summary>
        public bool IsBroken => PosePhase != EffigyPosePhase.Upright;
        /// <summary>True exactly while the punish window is open (BossState.RiposteWindow).</summary>
        public bool InRiposteWindow => _phase == EffigyAttackPhase.Riposte;
        /// <summary>Tick the window opened (long.MinValue when closed).</summary>
        public long RiposteOpenTick => _phase == EffigyAttackPhase.Riposte ? _phaseEnteredTick : long.MinValue;
        /// <summary>Tick the window will close (long.MinValue when closed).</summary>
        public long RiposteCloseTick => _phase == EffigyAttackPhase.Riposte ? _phaseEnteredTick + _break.Tuning.RiposteTicks : long.MinValue;
        /// <summary>Ticks until the idle refill; overlay countdown so a refill never surprises a capture. 0 also means "not armed": check <see cref="RefillArmed"/>.</summary>
        public long RefillTicksRemaining(long tick) => _refill != null ? _refill.TicksUntilRefill(tick) : 0;
        /// <summary>True when the idle clock is running (a hit or a closed Break window has armed it) and refills are enabled.</summary>
        public bool RefillArmed => _refill != null && _refill.Enabled && _refill.IdleSinceTick != long.MinValue;

        /// <summary>Generator / test wiring before Bind (prefab authoring is code, D-017). Ignored once built.</summary>
        public void SetDefinition(PracticeEffigyDefinition value, int id)
        {
            if (_built) return;
            definition = value;
            combatantId = id;
        }

        public void Bind(SimulationDriver simulationDriver)
        {
            if (simulationDriver == null) throw new ArgumentNullException(nameof(simulationDriver));
            if (!EnsureBuilt()) return;
            if (_bound && driver == simulationDriver) return;
            if (_bound && driver != null) driver.Unregister(SimulationPhase.BossBrains, this);
            driver = simulationDriver;
            _clock = driver.Clock;
            _publisher = driver.Publisher;
            driver.Register(SimulationPhase.BossBrains, this);
            _bound = true;
            ResetEncounter(_seed);
        }

        /// <summary>Combat Lab menu: switch behaviour at runtime; the attack cycle restarts from Idle.</summary>
        public void SetBehaviour(EffigyBehaviour behaviour)
        {
            _behaviour = behaviour;
            long tick = _clock != null ? _clock.Tick : 0;
            if (_phase == EffigyAttackPhase.Active) EndActive(tick);
            if (_phase == EffigyAttackPhase.Telegraph || _phase == EffigyAttackPhase.Active || (_phase == EffigyAttackPhase.Recover && !_recoverIsGetUp)) EnterPhase(EffigyAttackPhase.Idle, tick);
            _nextSwingTick = tick + CurrentIntervalTicks;
        }

        /// <summary>Dev toggle: refuse every hit (PreFilter) so hitbox overlays can be inspected without damage.</summary>
        public void SetInvulnerable(bool on) { _invulnerable = on; }

        /// <summary>
        /// Scenario placement (IPracticeScenario through PracticeEffigyScenario): moves the transform and the simulation pose together so a
        /// following ResetEncounter re-reads the same placement. Yaw in degrees, Unity convention (0 = +Z).
        /// </summary>
        public void PlaceAt(Vector3 position, float yawDegrees)
        {
            float yaw = ArenaAnchors.NormalizeYaw(yawDegrees);
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _position = position;
            _yaw = yaw;
        }

        /// <summary>
        /// Scenario start state (ScenarioDefinition.boss.health / breakMeter): applied by every ResetEncounter until cleared, so the
        /// runner's reset after IPracticeScenario.Load keeps the scenario's values. health ≤ 0 = max ("-1 = phase entry health").
        /// </summary>
        public void SetScenarioStart(float health, float breakMeter)
        {
            _startHealth = health;
            _startBreak = breakMeter < 0f ? 0f : breakMeter;
        }

        public void ClearScenarioStart()
        {
            _startHealth = -1f;
            _startBreak = 0f;
        }

        private void Awake()
        {
            _position = transform.position;
            _yaw = transform.eulerAngles.y;
            EnsureBuilt();
            if (driver != null) Bind(driver);
        }

        private void OnDestroy()
        {
            if (_bound && driver != null) driver.Unregister(SimulationPhase.BossBrains, this);
            BossAttackFactory.Destroy(_attacks);
            _swingAttack = null;
            _trainerAttack = null;
        }

        private bool EnsureBuilt()
        {
            if (_built) return true;
            if (definition == null) { DevLog.Warn("Effigy", "PracticeEffigy without a PracticeEffigyDefinition", this); return false; }
            _id = new CombatantId(combatantId);
            _break = new BreakMeterModel(definition.ToBreakTuning());
            _guard = new GuardMeterModel(definition.ToGuardTuning());
            _refill = definition.ToRefillModel();
            _audit = new SelectionAuditLog(64);
            _phaseView = new EffigyPhaseView(definition.maxHealth);
            _behaviour = definition.behaviour;
            _health = definition.maxHealth;
            _swingAttackIdHash = StableHash.Of(PracticeEffigyDefinition.SwingAttackId);
            _trainerAttackIdHash = StableHash.Of(PracticeEffigyDefinition.TrainerAttackId);
            BuildAttackDefinitions();
            int n = definition.guardClassTable == null ? 0 : definition.guardClassTable.Length;
            _guardTableHashes = new int[n];
            _guardTableClasses = new GuardDamageClass[n];
            for (int i = 0; i < n; i++)
            {
                _guardTableHashes[i] = StableHash.Of(definition.guardClassTable[i].attackId);
                _guardTableClasses[i] = definition.guardClassTable[i].cls;
            }
            _built = true;
            return true;
        }

        /// <summary>
        /// The two swings as Combat AttackDefinitions, so HitDetection can sweep them and the CombatResolver can decide
        /// their outcome. Every number is the definition asset's own; the geometry is the placeholder swept capsule the
        /// effigy has always drawn (chest, bodyRadius to bodyRadius+reach, across the authored arc), now expressed as the
        /// root-space track HitDetection reads instead of a second per-query capsule nobody swept.
        /// </summary>
        private void BuildAttackDefinitions()
        {
            int activeTicks = Sim.TicksFromSeconds(definition.swingActiveSeconds);
            if (activeTicks < 1) activeTicks = 1;
            BossHitVolume volume = BossHitVolume.Frontal(definition.chestHeight, definition.bodyRadius, definition.swingReach,
                definition.swingCapsuleRadius, definition.swingArcDegrees, ContactBand.Head);
            _swingAttack = BossAttackFactory.Create(SwingSpec(PracticeEffigyDefinition.SwingAttackId, definition.swingDeflectable, activeTicks, volume));
            // The trainer swing is the same swing with a guaranteed perfect-guard window (CurrentDeflectable says so).
            _trainerAttack = BossAttackFactory.Create(SwingSpec(PracticeEffigyDefinition.TrainerAttackId, DeflectableBy.PerfectGuard, activeTicks, volume));
            _attacks = new[] { _swingAttack, _trainerAttack };
        }

        private BossAttackSpec SwingSpec(string id, DeflectableBy deflectable, int activeTicks, BossHitVolume volume)
        {
            return new BossAttackSpec
            {
                Id = id,
                BossId = PracticeEffigyDefinition.EffigyId,
                ActiveTicks = activeTicks,
                Damage = definition.swingDamage,
                GuardPressure = definition.swingGuardPressure,
                PerfectGuardBreak = 0f,               // the effigy has no Break meter of its own to take from a deflect
                Guardable = true,
                Deflectable = deflectable,
                DamageClass = definition.swingDamageClass,
                InterruptClass = definition.swingInterruptClass,
                PunishClass = PunishClass.Medium,
                KnockbackMetres = 0.4f,
                KnockbackSeconds = 0.16f,
                HitStopSeconds = 0.05f,
                CameraImpulse = 0.2f,
                AccessibilityCueId = id == PracticeEffigyDefinition.TrainerAttackId ? PracticeEffigyDefinition.TrainerCueId : PracticeEffigyDefinition.SwingCueId,
                Volume = volume,
            };
        }

        /// <summary>The two swing definitions, so a composition root can register them with the resolver by id.</summary>
        public int AttackDefinitionCount => _attacks.Length;
        public AttackDefinition AttackDefinitionAt(int index) => _attacks[index];

        // ---------------------------------------------------------------- ISimulationStep

        public void Tick(long tick)
        {
            if (!_bound) return;
            if (_break.Tick(tick)) PublishMeter(tick, false);
            if (_behaviour == EffigyBehaviour.Guarding) _guard.Tick(tick);

            if (!_dead && _refill.ShouldRefill(tick, _health < definition.maxHealth))
            {
                float prev = _health;
                _health = definition.maxHealth;
                _refillCount++;
                _refill.Reset();
                if (_publisher != null) _publisher.Publish(new HealthChanged(tick, _id, prev, _health, HealthSource.Reset));
            }

            switch (_phase)
            {
                case EffigyAttackPhase.Idle:
                    if (_forced != ForcedSwing.None)
                    {
                        bool trainer = _forced == ForcedSwing.Trainer;
                        _forced = ForcedSwing.None;
                        BeginTelegraph(tick, trainer);
                    }
                    else if (IsAttackingBehaviour && !_frozen && tick >= _nextSwingTick) BeginTelegraph(tick, IsTrainer);
                    break;
                case EffigyAttackPhase.Telegraph:
                    if (tick - _phaseEnteredTick >= CurrentTellTicks) BeginActive(tick);
                    break;
                case EffigyAttackPhase.Active:
                    if (tick - _phaseEnteredTick >= Sim.TicksFromSeconds(definition.swingActiveSeconds))
                    {
                        EndActive(tick);
                        _recoverTicks = Sim.TicksFromSeconds(definition.swingRecoverySeconds);
                        _recoverIsGetUp = false;
                        EnterPhase(EffigyAttackPhase.Recover, tick);
                    }
                    break;
                case EffigyAttackPhase.Recover:
                    if (tick - _phaseEnteredTick >= _recoverTicks)
                    {
                        _recoverIsGetUp = false;
                        EnterPhase(EffigyAttackPhase.Idle, tick);
                        _nextSwingTick = tick + CurrentIntervalTicks;
                    }
                    break;
                case EffigyAttackPhase.GuardBroken:
                    if (!_guard.Broken) { EnterPhase(EffigyAttackPhase.Idle, tick); _nextSwingTick = tick + CurrentIntervalTicks; }
                    break;
                case EffigyAttackPhase.Stagger:
                    if (tick - _phaseEnteredTick >= _break.Tuning.BreakStaggerTicks)
                    {
                        _break.BeginRiposte(tick);
                        EnterPhase(EffigyAttackPhase.Riposte, tick);   // publishes BossStateChanged Stagger → RiposteWindow: the window-open cue
                    }
                    break;
                case EffigyAttackPhase.Riposte:
                    if (tick - _phaseEnteredTick >= _break.Tuning.RiposteTicks)
                    {
                        _break.EndRiposte(tick);
                        _refill.NoteWindowClosed(tick);
                        if (_publisher != null) _publisher.Publish(new BreakEnded(tick, _id, (float)((tick - _phaseEnteredTick) * Sim.FixedDeltaD)));
                        PublishMeter(tick, true);                       // meter is 0 now; the HUD bar must agree with the resolver
                        _recoverTicks = _break.Tuning.GetUpTicks;       // get-up ≥ animation truth (BALANCE §4 posture recovery)
                        _recoverIsGetUp = true;
                        EnterPhase(EffigyAttackPhase.Recover, tick);
                    }
                    break;
            }
        }

        private bool IsAttackingBehaviour => _behaviour == EffigyBehaviour.TelegraphedSwing || _behaviour == EffigyBehaviour.PerfectGuardTrainer;
        private bool IsTrainer => _behaviour == EffigyBehaviour.PerfectGuardTrainer;
        private bool InSwing => _phase == EffigyAttackPhase.Telegraph || _phase == EffigyAttackPhase.Active;
        /// <summary>Kind of the swing in flight (forced swings may differ from the behaviour); the behaviour's kind otherwise.</summary>
        private bool SwingIsTrainer => InSwing ? _swingIsTrainer : IsTrainer;
        private int CurrentTellTicks => Sim.TicksFromSeconds(SwingIsTrainer ? definition.trainerTellSeconds : definition.swingTellSeconds);
        private int CurrentIntervalTicks => Sim.TicksFromSeconds(IsTrainer ? definition.trainerIntervalSeconds : definition.swingIntervalSeconds);
        private int CurrentAttackIdHash => SwingIsTrainer ? _trainerAttackIdHash : _swingAttackIdHash;
        private string CurrentCueId => SwingIsTrainer ? PracticeEffigyDefinition.TrainerCueId : PracticeEffigyDefinition.SwingCueId;
        private DeflectableBy CurrentDeflectable => SwingIsTrainer ? DeflectableBy.PerfectGuard : definition.swingDeflectable;

        private void BeginTelegraph(long tick, bool trainer)
        {
            _swingCount++;
            _swingIsTrainer = trainer;
            EnterPhase(EffigyAttackPhase.Telegraph, tick);
            // one audit row per swing so the F1 overlay has the same data shape it will have for Morrowfang
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
            b.BossPosition = _position;
            b.BossForward = Forward;
            b.BossHealth = _health;
            b.BossHealthFraction = definition.maxHealth > 0f ? _health / definition.maxHealth : 0f;
            b.BreakMeter = _break.Meter;
            SelectionSnapshot s = b.ToSnapshot();
            SelectionResult r = new SelectionResult(SelectionReason.Forced, 0, RepositionGoal.None, 0u, 0f, 1f, 1);
            _audit.Append(new SelectionRecord(_seed, StableHash.Of(PracticeEffigyDefinition.EffigyId), 1, in r, CurrentAttackIdHash, in s).WithTellStart(tick));
            if (_publisher != null)
            {
                _publisher.Publish(new TelegraphStarted(tick, _id, CurrentAttackIdHash, tick, CurrentCueId, _position, CurrentDeflectable == DeflectableBy.None ? AccessibilityTag.Undeflectable : AccessibilityTag.None, CueSeverity.Low));
                if (trainer) _publisher.Publish(new BossAudioCue(tick, _id, CurrentCueId, _position, false, "caption.effigy.trainer_tell", CueSeverity.Low));
            }
        }

        private void BeginActive(long tick)
        {
            _instanceSequence++;
            _activeInstance = AttackInstanceId.Mint(_id, _instanceSequence);
            _activeWindowStartTick = tick;
            EnterPhase(EffigyAttackPhase.Active, tick);
            // HitboxActivated / HitboxDeactivated are HitDetection's now, exactly as they are for the player: whatever
            // actually sweeps the capsule announces it, so an overlay can never show a hitbox nothing is sweeping.
            if (_publisher != null) _publisher.Publish(new AttackStarted(tick, _id, CurrentAttackIdHash, _activeInstance, 0f));
        }

        private void EndActive(long tick)
        {
            if (_activeInstance.IsNone) return;
            // The effigy ticks in BossBrains, ahead of HitDetection, so dropping the instance here closes the swept
            // window on this same tick and HitDetection publishes HitboxDeactivated for it.
            _activeInstance = AttackInstanceId.None;
        }

        private void EnterPhase(EffigyAttackPhase to, long tick)
        {
            BossState from = StateView;
            _phase = to;
            _phaseEnteredTick = tick;
            BossState toView = StateView;
            if (_publisher != null && from != toView) _publisher.Publish(new BossStateChanged(tick, _id, from, toView, to == EffigyAttackPhase.GuardBroken ? StaggerKind.GuardBroken : StaggerKind.Break));
        }

        private void PublishMeter(long tick, bool force)
        {
            if (_publisher == null) return;
            // long.MinValue means "never published": `tick - long.MinValue` overflows to a negative number and would
            // suppress the publish forever, leaving the HUD bar stale while the resolver's meter decays.
            if (!force && _break.Meter > 0f && _lastMeterPublishTick != long.MinValue && tick - _lastMeterPublishTick < MeterPublishIntervalTicks) return;
            _lastMeterPublishTick = tick;
            _publisher.Publish(new BreakMeterChanged(tick, _id, _break.Meter, _break.Threshold, false));
        }

        // ---------------------------------------------------------------- ICombatant

        public CombatantId Id => _id;
        public Team Team => Team.Boss;
        public bool IsDead => _dead;
        public Vector3 SimPosition => _position;
        public float FacingYawDegrees => _yaw;
        public Vector3 ChestPoint => _position + Vector3.up * definition.chestHeight;
        public Vector3 Forward => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
        public bool IsInvulnerable(long tick) => _invulnerable || _dead;
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => !definition.reactionsInterruptSwing;
        public int HurtboxCount => definition.hurtboxes.Length;

        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            HurtboxCapsule h = definition.hurtboxes[index];
            Quaternion rot = Quaternion.Euler(0f, _yaw, 0f);
            capsule = new Capsule(_position + rot * h.a, _position + rot * h.b, h.radius);
            zone = h.zone;
            surface = h.surface;
        }

        public void GetBodyVolume(long tick, out Capsule capsule)
        {
            capsule = new Capsule(_position + Vector3.up * definition.bodyRadius, _position + Vector3.up * (definition.chestHeight + definition.bodyRadius), definition.bodyRadius);
        }

        // ---------------------------------------------------------------- IBossEncounter (Lab: the effigy is the encounter)

        public string BossId => PracticeEffigyDefinition.EncounterId;
        public BossState State => StateView;
        public int Phase => 1;
        public IBossPhase CurrentPhase => _phaseView;
        public IReadOnlyList<string> AttackIds => AttackIdList;
        /// <summary>The dummy is always live; nothing to begin.</summary>
        public void Begin() { }

        /// <summary>Queue one swing (effigy.p1.swing) or trainer swing (effigy.p1.trainer_swing) for the next Idle tick; runs even while frozen (Practice: only forced attacks run).</summary>
        public void ForceAttack(string attackId)
        {
            int hash = StableHash.Of(attackId ?? "");
            if (hash == _trainerAttackIdHash) _forced = ForcedSwing.Trainer;
            else if (hash == _swingAttackIdHash) _forced = ForcedSwing.Swing;
            else DevLog.Warn("Effigy", "ForceAttack: unknown attack id '" + attackId + "' (effigy attacks: " + AttackIdList[0] + ", " + AttackIdList[1] + ")", this);
        }

        public void SetPhase(int phase, bool playTransition)
        {
            if (phase != 1) DevLog.Warn("Effigy", "SetPhase(" + phase + "): the Practice Effigy has a single phase", this);
        }

        public void FreezeAi(bool frozen) { _frozen = frozen; }

        // ---------------------------------------------------------------- IDamageable (resolver only)

        public float Health => _health;
        public float MaxHealth => definition.maxHealth;

        public ZoneMultipliers ZoneMultiplier(HurtZone zone)
        {
            ZoneMultipliers z = definition.ZoneMultiplier(zone);
            if (zone == HurtZone.Head || zone == HurtZone.Shoulder || zone == HurtZone.WeakPoint)
            {
                long tick = _clock != null ? _clock.Tick : 0;
                return new ZoneMultipliers(z.Health * _break.WeakPointHealthMultiplier(tick), z.Break);
            }
            return z;
        }

        public DamageResult ApplyHealthDamage(float amount, in HitContext ctx)
        {
            if (_dead) return DamageResult.Refused(DamageReason.Dead);
            if (_invulnerable) return DamageResult.Refused(DamageReason.Invulnerable);
            if (amount <= 0f) return new DamageResult(0f, 0f, 0f, DamageReason.Ok, ctx.HurtboxIndex);
            _refill.NoteHit(ctx.Tick);

            float requested = amount * HurtboxHealthMultiplier(ctx.HurtboxIndex);
            float prevented = 0f;
            DamageReason reason = DamageReason.Ok;
            if (_behaviour == EffigyBehaviour.Guarding && !_guard.Broken && IsFrontal(ctx.Point))
            {
                float residual = requested * definition.guardedResidualHealthFraction;
                prevented = requested - residual;
                requested = residual;
                reason = DamageReason.ArmorAbsorbed;   // "guarded by the target" for presentation; the resolver still owns Toll/stats
                _guardedHits++;
                bool broke;
                _lastGuardDamageApplied = (int)_guard.ApplyClass(GuardClassFor(ctx.AttackIdHash), ctx.Tick, out broke);
                if (broke)
                {
                    if (_phase == EffigyAttackPhase.Active) EndActive(ctx.Tick);
                    EnterPhase(EffigyAttackPhase.GuardBroken, ctx.Tick);
                    if (_publisher != null) _publisher.Publish(new GuardBroken(ctx.Tick, _id, ctx.Instance));
                }
            }

            float room = definition.canDie ? _health : _health - 1f;   // a dummy stops at 1 HP
            if (room < 0f) room = 0f;
            float applied = requested < room ? requested : room;
            float previous = _health;
            _health -= applied;
            if (_publisher != null && applied > 0f) _publisher.Publish(new HealthChanged(ctx.Tick, _id, previous, _health, HealthSource.Hit));
            return new DamageResult(applied, 0f, prevented + (requested - applied), reason, ctx.HurtboxIndex);
        }

        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx)
        {
            if (!definition.reactionsInterruptSwing) return;
            if (_phase == EffigyAttackPhase.Telegraph || _phase == EffigyAttackPhase.Active)
            {
                EndActive(ctx.Tick);
                _recoverTicks = Sim.TicksFromSeconds(definition.swingRecoverySeconds);
                _recoverIsGetUp = false;
                EnterPhase(EffigyAttackPhase.Recover, ctx.Tick);
            }
        }

        public void MarkDead(in HitContext ctx)
        {
            if (!definition.canDie || _dead) return;
            _dead = true;
            _health = 0f;
            EndActive(ctx.Tick);
            EnterPhase(EffigyAttackPhase.Idle, ctx.Tick);
        }

        // ---------------------------------------------------------------- IBreakable

        public float BreakMeter => _break.Meter;
        public float BreakThreshold => _break.Threshold;
        public bool BreakLocked => _break.Locked || _dead;

        public float ApplyBreak(float amount, in HitContext ctx)
        {
            if (BreakLocked || amount <= 0f || _invulnerable) return 0f;
            _refill.NoteHit(ctx.Tick);
            float requested = amount * HurtboxBreakMultiplier(ctx.HurtboxIndex);
            bool crossed;
            float applied = _break.Apply(requested, ctx.Tick, out crossed);
            if (applied <= 0f) return 0f;
            _lastMeterPublishTick = ctx.Tick;
            if (_publisher != null) _publisher.Publish(new BreakMeterChanged(ctx.Tick, _id, _break.Meter, _break.Threshold, _break.Meter == applied));
            if (crossed)
            {
                if (_phase == EffigyAttackPhase.Active) EndActive(ctx.Tick);
                _refill.NoteWindowOpened(ctx.Tick);
                EnterPhase(EffigyAttackPhase.Stagger, ctx.Tick);
                if (_publisher != null) _publisher.Publish(new BreakOccurred(ctx.Tick, _id, (float)(_break.Tuning.RiposteTicks * Sim.FixedDeltaD), ctx.Instance));
            }
            return applied;
        }

        // ---------------------------------------------------------------- IHitReceiver / ILockTarget

        /// <summary>Pure veto before geometry: dev invulnerability and death only.</summary>
        public bool PreFilter(in HitRequest request, out DamageReason reason)
        {
            if (_dead) { reason = DamageReason.Dead; return false; }
            if (_invulnerable) { reason = DamageReason.Invulnerable; return false; }
            reason = DamageReason.Ok;
            return true;
        }

        public Vector3 LockPoint(long tick) => ChestPoint;
        public bool IsLockable => _bound && !_dead;
        public int LockPriority => definition != null ? definition.lockPriority : 0;

        // ---------------------------------------------------------------- IAttackSource / IActiveHitShapeSource

        public AttackInstanceId CurrentInstance => _activeInstance;
        public float BreakMultiplier => 1f;

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            if (_phase != EffigyAttackPhase.Active) { view = default; return false; }
            view = new ActiveAttackView(_activeInstance, CurrentAttackIdHash, 0, 0f);
            return true;
        }

        // ---- IAttackTrackSource (SHARED_CONTRACTS section 8): the surface HitDetection sweeps.

        /// <summary>The running swing's definition, null outside the active window.</summary>
        public AttackDefinition ActiveDefinition => _phase == EffigyAttackPhase.Active ? (SwingIsTrainer ? _trainerAttack : _swingAttack) : null;

        public long ActiveAttackStartTick => _activeWindowStartTick;
        public AttackInstanceId ParentInstance => _activeInstance;
        public AttackInstanceId InstanceForWindow(int windowIndex) => _activeInstance;

        /// <summary>The effigy is bolted to the floor: one pose, no history to keep.</summary>
        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            position = _position;
            yawDegrees = _yaw;
        }

        public int ActiveHitShapeCount => _phase == EffigyAttackPhase.Active ? 1 : 0;

        /// <summary>
        /// The swept capsule for a tick, read out of the very track HitDetection sweeps: a chest-height capsule from
        /// bodyRadius to bodyRadius + reach, rotating across the authored arc over the active window. At subTick 0 this is
        /// the same capsule this method returned before D-6; above 0 it interpolates between track samples the way the
        /// sweep does, instead of rotating the angle independently.
        /// </summary>
        public void GetActiveHitShape(int index, long tick, float subTick, out Capsule capsule, out ContactBand band)
        {
            AttackDefinition def = ActiveDefinition;
            HitShapeTrack track = def != null ? def.HitShapes : null;
            if (track != null && !track.IsEmpty)
            {
                int local = (int)(tick - _activeWindowStartTick);
                if (local < 0) local = 0;
                Capsule here;
                if (track.TryGetLocal(local, 0, out here, out band))
                {
                    capsule = CapsuleMath.ToWorld(in here, _position, _yaw);
                    if (subTick > 0f)
                    {
                        Capsule next; ContactBand nextBand;
                        if (track.TryGetLocal(local + 1, 0, out next, out nextBand))
                            capsule = CapsuleMath.Lerp(in capsule, CapsuleMath.ToWorld(in next, _position, _yaw), subTick > 1f ? 1f : subTick);
                    }
                    return;
                }
            }
            int activeTicks = Sim.TicksFromSeconds(definition.swingActiveSeconds);
            float progress = activeTicks <= 0 ? 1f : Mathf.Clamp01(((tick - _activeWindowStartTick) + subTick) / activeTicks);
            float angle = -definition.swingArcDegrees * 0.5f + definition.swingArcDegrees * progress;
            Vector3 dir = Quaternion.Euler(0f, _yaw + angle, 0f) * Vector3.forward;
            Vector3 chest = ChestPoint;
            capsule = new Capsule(chest + dir * definition.bodyRadius, chest + dir * (definition.bodyRadius + definition.swingReach), definition.swingCapsuleRadius);
            band = ContactBand.Head;
        }

        public bool TryGetActiveStepFacts(out DeflectableBy deflectable, out DamageClass damageClass, out InterruptClass interruptClass)
        {
            deflectable = CurrentDeflectable;
            damageClass = definition.swingDamageClass;
            interruptClass = definition.swingInterruptClass;
            return _phase == EffigyAttackPhase.Active;
        }

        // ---------------------------------------------------------------- IEncounterReset / ISeedable

        public void ResetEncounter(uint attemptSeed)
        {
            if (!EnsureBuilt()) return;
            _seed = attemptSeed;
            long tick = _clock != null ? _clock.Tick : 0;
            float previousHealth = _health;
            float previousMeter = _break.Meter;
            BossState previousState = StateView;   // a reset mid-Break must retract the window, or presentation keeps cueing it
            EndActive(tick);
            _break.Reset();
            _break.Seed(_startBreak, tick);
            _guard.Reset();
            _refill.Reset();
            _audit.Clear();
            _health = _startHealth > 0f ? Mathf.Min(_startHealth, definition.maxHealth) : definition.maxHealth;
            _dead = false;
            _forced = ForcedSwing.None;
            _recoverIsGetUp = false;
            _swingIsTrainer = false;
            // _instanceSequence survives the reset, exactly as BossStateMachine.Reset leaves it alone: an AttackInstanceId
            // names one swing, and the Combat Lab runner resets the effigy between scenarios inside a single capture.
            _swingCount = 0;
            _guardedHits = 0;
            _refillCount = 0;
            _lastMeterPublishTick = long.MinValue;
            _phase = EffigyAttackPhase.Idle;
            _phaseEnteredTick = tick;
            _nextSwingTick = tick + CurrentIntervalTicks;
            _position = transform.position;
            _yaw = transform.eulerAngles.y;
            // presentation must not keep a stale bar or an open Break window across a reset (HUD/ledger are event-only)
            if (_bound && _publisher != null)
            {
                if (previousState != StateView) _publisher.Publish(new BossStateChanged(tick, _id, previousState, StateView, StaggerKind.Break));
                if (!Mathf.Approximately(previousHealth, _health)) _publisher.Publish(new HealthChanged(tick, _id, previousHealth, _health, HealthSource.Reset));
                if (!Mathf.Approximately(previousMeter, _break.Meter)) PublishMeter(tick, true);
            }
        }

        public void SetSeed(uint seed) { _seed = seed; }

        // ---------------------------------------------------------------- helpers

        private bool IsFrontal(Vector3 point)
        {
            Vector3 d = point - _position; d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return true;
            float ang = Vector3.Angle(Forward, d);
            return ang <= definition.guardArcDegrees * 0.5f;
        }

        private GuardDamageClass GuardClassFor(int attackIdHash)
        {
            for (int i = 0; i < _guardTableHashes.Length; i++) if (_guardTableHashes[i] == attackIdHash) return _guardTableClasses[i];
            return GuardDamageClass.Light;
        }

        private float HurtboxHealthMultiplier(int index)
        {
            if (index < 0 || index >= definition.hurtboxes.Length) return 1f;
            float m = definition.hurtboxes[index].healthMultiplier;
            return m <= 0f ? 1f : m;
        }

        private float HurtboxBreakMultiplier(int index)
        {
            if (index < 0 || index >= definition.hurtboxes.Length) return 1f;
            float m = definition.hurtboxes[index].breakMultiplier;
            return m <= 0f ? 1f : m;
        }
    }
}
