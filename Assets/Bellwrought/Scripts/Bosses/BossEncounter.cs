// Bellwrought.Bosses — one encounter per boss body (A4 §1.1). Thin MonoBehaviour shell: owns the runtime objects, registers
// as the BossBrains simulation step, builds the snapshot each tick, and exposes the Contracts faces (IBossEncounter,
// IEncounterReset, ISeedable, ILockTarget, IHitReceiver, IActiveHitShapeSource). BossHealth is the IDamageable/IBreakable the
// resolver talks to (Health property). No FindObjectOfType: the scene generator (B6) wires the driver or calls Bind().
//
// D-6 (Wave D): the encounter also implements Bellwrought.Combat.IAttackTrackSource, which is what SHARED_CONTRACTS section 8
// says a boss body implements and what makes a boss attack reach the CombatResolver at all. HitDetection sweeps the running
// AttackDefinition's track exactly as it sweeps the player's weapon - same broadphase, same sub-tick sub-sampling, same
// per-instance HasHit table, same single Resolve() call - so there is no second hit path that can drift from the first.
// IActiveHitShapeSource stays for the QA TrackSampler, and that accessor now reads the SAME track, so the overlay and the
// analysis ledger cannot disagree with what actually swept.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses
{
    [DisallowMultipleComponent]
    public sealed class BossEncounter : MonoBehaviour, IBossEncounter, IEncounterReset, ISeedable, ISimulationStep, IBossBody, IBossStateListener,
        IActiveHitShapeSource, IAttackTrackSource, ISpawnsHostileVolumes, ILockTarget, IHitReceiver
    {
        [SerializeField] private BossDefinition definition;
        [SerializeField, Tooltip("Stable per-encounter combatant id (player = 1 by convention).")] private int combatantId = 2;
        [SerializeField, Tooltip("Optional: wired by the scene generator. Otherwise call Bind().")] private SimulationDriver driver;
        [SerializeField] private uint attemptSeed = 1u;
        [SerializeField, Tooltip("Begin the encounter as soon as the driver is bound (Combat Lab). Arenas call Begin() from the threshold trigger instead.")] private bool beginOnBind = false;

        private BossRuntime _rt;
        private BreakMeterModel _break;
        private BranchPool _pool;
        private SelectionAuditLog _audit;
        private SingleBossCommitToken _token;
        private ProjectileBudget _projectiles;
        private BossStateMachine _machine;
        private BossHealth _health;
        private BossPerception _perception;
        private BossMotor _motor;
        private ICombatClock _clock;
        private IPresentationEventPublisher _publisher;
        private ICombatRng _selectionRng;
        private ICombatRng _cosmeticRng;
        private CombatantId _id;
        private BossPhaseView[] _phaseViews;
        private string[] _attackIds;
        private Vector3 _startPosition;
        private float _startYaw;
        private bool _built;
        private bool _bound;
        private readonly List<string> _problems = new List<string>();

        // D-6: the step ids this boss can run, resolved to Combat AttackDefinitions (SHARED_CONTRACTS section 8).
        // D-7: plus, per step, the volume that step LEAVES BEHIND (BossHazard) when its own window closes.
        private BossAttackBundle _bundle = BossAttackBundle.Empty;
        private int[] _attackHashes = Array.Empty<int>();
        private bool _ownsAttacks;
        private AttackDefinition _activeDefinition;
        private long _activeWindowStartTick;
        private readonly List<int> _missingAttackWarned = new List<int>(4);
        private BossHazardField _hazards;
        private ICombatantRegistry _registry;

        // ---------------------------------------------------------------- wiring

        public BossDefinition Definition => definition;
        public BossRuntime Runtime => _rt;
        public BossStateMachine Machine => _machine;
        /// <summary>The IDamageable / IBreakable the CombatResolver targets.</summary>
        public BossHealth Health => _health;
        public BossMotor Motor => _motor;
        public BossPerception Perception => _perception;
        public ISelectionAuditView AuditLog => _audit;
        public ProjectileBudget Projectiles => _projectiles;
        public ICommitToken CommitToken => _token;
        public bool IsBound => _bound;
        public IReadOnlyList<string> BuildProblems => _problems;

        /// <summary>Generator / test wiring before Bind (prefab authoring is code, D-017). Ignored once built.</summary>
        public void SetDefinition(BossDefinition value, int id)
        {
            if (_built) return;
            definition = value;
            combatantId = id;
        }

        /// <summary>
        /// The AttackDefinition for every step id this boss can run (SHARED_CONTRACTS section 8), plus the volume each
        /// step leaves behind. Installed automatically from an <see cref="IBossAttackTable"/> component on the same
        /// GameObject when the encounter builds; tests and tools may call it directly.
        /// <paramref name="owned"/> = this encounter destroys them with itself.
        /// </summary>
        public void SetAttackTable(BossAttackBundle bundle, bool owned)
        {
            if (_ownsAttacks) BossAttackFactory.Destroy(_bundle);
            if (_hazards != null) _hazards.RetireAll();
            _bundle = bundle ?? BossAttackBundle.Empty;
            _attackHashes = new int[_bundle.Count];
            for (int i = 0; i < _bundle.Count; i++) _attackHashes[i] = _bundle.Steps[i] != null ? _bundle.Steps[i].IdHash : 0;
            _ownsAttacks = owned && _bundle.Count > 0;
            _missingAttackWarned.Clear();
        }

        /// <summary>Definitions with no spawned volumes behind them (tests and tools that only care about the steps).</summary>
        public void SetAttackTable(AttackDefinition[] definitions, bool owned)
        {
            AttackDefinition[] steps = definitions ?? Array.Empty<AttackDefinition>();
            SetAttackTable(new BossAttackBundle(steps, new AttackDefinition[steps.Length], new int[steps.Length], new int[steps.Length], new bool[steps.Length]), owned);
        }

        /// <summary>The definition registered for a step id hash, or null. Public so a composition root can register them with the resolver.</summary>
        public AttackDefinition FindAttack(int attackIdHash)
        {
            int i = IndexOfAttack(attackIdHash);
            return i < 0 ? null : _bundle.Steps[i];
        }

        private int IndexOfAttack(int attackIdHash)
        {
            for (int i = 0; i < _attackHashes.Length; i++) if (_attackHashes[i] == attackIdHash) return i;
            return -1;
        }

        public int AttackDefinitionCount => _bundle.Count;
        public AttackDefinition AttackDefinitionAt(int index) => _bundle.Steps[index];
        /// <summary>The volume spawned behind step <paramref name="index"/>, or null. Diagnostics and tests.</summary>
        public AttackDefinition HazardDefinitionAt(int index) => index >= 0 && index < _bundle.Hazards.Length ? _bundle.Hazards[index] : null;
        /// <summary>Live spawned volumes, and how many spawns this encounter has had to refuse (a non-zero refusal count is a finding).</summary>
        public int LiveHazardCount => _hazards != null ? _hazards.LiveCount : 0;
        public int HazardRefusals => _hazards != null ? _hazards.Refusals : 0;

        // ---- ISpawnsHostileVolumes (D-7): CombatWorld.Register hands the encounter the world it was registered in, so
        // a ring it throws joins the same kernel without any composition root having to know rings exist.
        void ISpawnsHostileVolumes.AttachCombatRegistry(ICombatantRegistry registry)
        {
            _registry = registry;
            EnsureHazardField();
            AttachWorldQuery();
            if (_hazards != null) _hazards.AttachRegistry(registry);
        }

        /// <summary>
        /// The field cannot exist before the encounter has built (it needs the boss's own projectile budget), and the
        /// registry can arrive before or after that - CombatWorld.Register is called by the scene root and Awake order is
        /// not ours to assume. So both paths call this, and whichever runs second hands the field the registry it kept.
        /// </summary>
        private void EnsureHazardField()
        {
            if (_projectiles == null) return;
            if (_hazards == null)
                _hazards = new BossHazardField(_projectiles, BossHazardField.CombatantIdBase + (_id.Value & 0xF) * BossHazardField.Capacity, BossId);
            if (_registry != null) _hazards.AttachRegistry(_registry);
        }

        /// <summary>
        /// D-7: "after contact" as §16.5 means it — this attack instance has actually hit something — read from the one
        /// resolver rather than guessed from "the active window opened". Motors use it to decide when the authored
        /// post-contact slide budget starts applying. False when the encounter is not registered in a world.
        /// </summary>
        public bool ActiveAttackHasContacted
        {
            get
            {
                if (_registry == null || _machine == null) return false;
                CombatResolver resolver = _registry.Resolver;
                return resolver != null && resolver.HasHitAnything(_machine.ActiveInstance);
            }
        }

        /// <summary>Attach to the driver: registers in the BossBrains phase, takes the clock and publisher. Idempotent.</summary>
        public void Bind(SimulationDriver simulationDriver)
        {
            if (simulationDriver == null) throw new ArgumentNullException(nameof(simulationDriver));
            if (!EnsureBuilt()) return;
            if (_bound && driver == simulationDriver) return;
            if (_bound && driver != null) driver.Unregister(SimulationPhase.BossBrains, this);
            driver = simulationDriver;
            _clock = driver.Clock;
            _publisher = driver.Publisher;
            _machine = RebuildMachine(_publisher);
            _health = new BossHealth(_rt, this, _break, _machine, _id, _publisher);
            driver.Register(SimulationPhase.BossBrains, this);
            _bound = true;
            ResetEncounter(attemptSeed);
            if (beginOnBind) Begin();
        }

        public void SetPlayer(IPlayerObservable player) { EnsureBuilt(); _perception.SetPlayer(player); }

        /// <summary>
        /// D-024e: the static-geometry query behind the brain's line-of-sight filter. Taken from the one CombatResolver
        /// so the boss's readability test and the resolver's own StopsAtArenaSolid test cast against the same world and
        /// the same mask - there is no second world that could disagree with the first. Called from
        /// <see cref="ISpawnsHostileVolumes.AttachCombatRegistry"/>, which the scene root already calls, so no generator
        /// learns a new handshake. Replaces SetCamera, deleted with the camera gate it fed.
        /// </summary>
        private void AttachWorldQuery()
        {
            if (_perception == null) return;
            CombatResolver resolver = _registry != null ? _registry.Resolver : null;
            if (resolver == null) { _perception.SetWorld(null, 0); return; }   // unregistered: drop the world rather than keep a stale one
            _perception.SetWorld(resolver.World, resolver.ArenaSolidMask);
        }

        private void Awake()
        {
            _startPosition = transform.position;
            _startYaw = transform.eulerAngles.y;
            EnsureBuilt();
            if (driver != null) Bind(driver);
        }

        private void OnDestroy()
        {
            if (_hazards != null) _hazards.RetireAll();
            if (_bound && driver != null) driver.Unregister(SimulationPhase.BossBrains, this);
            if (_ownsAttacks) BossAttackFactory.Destroy(_bundle);
            _ownsAttacks = false;
        }

        private bool EnsureBuilt()
        {
            if (_built) return true;
            if (definition == null) { DevLog.Warn("Boss", "BossEncounter without a BossDefinition", this); return false; }
            _problems.Clear();
            _rt = definition.ToRuntime(_problems);
            if (_rt == null)
            {
                for (int i = 0; i < _problems.Count; i++) Debug.LogWarning("[Boss] " + definition.name + ": " + _problems[i], this);
                return false;
            }
            _id = new CombatantId(combatantId);
            _break = new BreakMeterModel(in _rt.Break);
            _pool = new BranchPool(_rt.Branches.Length);
            _audit = new SelectionAuditLog();
            _token = new SingleBossCommitToken(_id);
            _projectiles = definition.balance != null ? ProjectileBudget.From(definition.balance) : ProjectileBudget.From(null);
            _selectionRng = new XorShift128(SeedDerivation.ForStream(attemptSeed, SeedDerivation.SelectionStream));
            _cosmeticRng = new XorShift128(SeedDerivation.ForStream(attemptSeed, SeedDerivation.CosmeticStream));
            _machine = RebuildMachine(null);
            _health = new BossHealth(_rt, this, _break, _machine, _id, null);
            _perception = new BossPerception(_rt);
            _motor = new BossMotor(_rt, _startPosition, _startYaw);
            _phaseViews = new BossPhaseView[_rt.Phases.Length];
            for (int i = 0; i < _phaseViews.Length; i++) _phaseViews[i] = new BossPhaseView(_rt.Phases[i]);
            _attackIds = new string[_rt.Branches.Length];
            for (int i = 0; i < _attackIds.Length; i++) _attackIds[i] = _rt.Branches[i].Id;
            _built = true;
            EnsureHazardField();
            AttachWorldQuery();   // registry may have arrived before the build; whichever runs second wires the world
            if (_bundle.Count == 0)
            {
                IBossAttackTable table = GetComponent<IBossAttackTable>();
                if (table != null) SetAttackTable(table.BuildAttackTable(_rt), true);
            }
            return true;
        }

        private BossStateMachine RebuildMachine(IPresentationEventPublisher publisher)
        {
            return new BossStateMachine(_rt, _break, _pool, _audit, _token, _projectiles, _id, _selectionRng, publisher, this);
        }

        // ---------------------------------------------------------------- ISimulationStep

        public void Tick(long tick)
        {
            if (!_bound) return;
            // D-7: retire what expired on the previous tick (HitDetection has closed its windows since) and expire what
            // ends now, BEFORE the machine can spawn anything new this tick.
            if (_hazards != null) _hazards.Tick(tick);
            _motor.BeginTick();
            SelectionSnapshot.Builder b = SelectionSnapshot.Builder.Neutral(tick);
            _perception.Build(ref b, tick, _motor.Position, _motor.Forward, _health.Health, _health.MaxHealth);
            _machine.FillHistory(ref b, tick);
            SelectionSnapshot s = b.ToSnapshot();

            // motion / tracking stages (A4 §6): Acquire/Reposition turn freely; Telegraph turns at the commitment rate; Attack is locked at active start.
            switch (_machine.State)
            {
                case BossState.Acquire:
                    if (s.HasPlayer) _motor.TurnToward(s.PlayerPosition, _machine.CurrentPhase.AcquireTurnRateScale);
                    break;
                case BossState.Reposition:
                    if (s.HasPlayer) _motor.TurnToward(s.PlayerPosition, _machine.CurrentPhase.AcquireTurnRateScale);
                    _motor.TickReposition(s.PlayerPosition, s.HasPlayer);
                    break;
                case BossState.Telegraph:
                    if (s.HasPlayer) _motor.TurnToward(s.PlayerPosition, 0.4f * _machine.CurrentPhase.AcquireTurnRateScale); // commitment ≤ 40% of acquisition
                    // WAVE H / H4: the boss may WALK during a wind-up it used to spend frozen. Opt-in per branch
                    // (BranchDefinition.tellStride), off for every attack whose authored tell is a plant or a coil, and
                    // at the boss's own unchanged MoveSpeed. See BossMotor.TickTellStride for the measurement.
                    if (s.HasPlayer)
                    {
                        BranchRuntime tellBranch = _machine.CurrentBranchRuntime;
                        if (tellBranch != null && tellBranch.TellStride)
                        {
                            // R-072: the stride may spend only the runway the branch did NOT reserve at selection.
                            // Negative means "this branch reserved none", i.e. unbounded.
                            float allowance = tellBranch.RequiredRunwayForward > 0f
                                ? s.FreeRunwayForward - tellBranch.RequiredRunwayForward
                                : -1f;
                            _motor.TickTellStride(s.PlayerPosition, true, tellBranch.TellStrideStopMetres, allowance);
                        }
                    }
                    break;
            }
            _machine.Tick(in s);
        }

        // ---------------------------------------------------------------- IBossStateListener

        void IBossStateListener.OnStepActiveStart(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick)
        {
            _motor.LockFacing(true);
            // HitboxActivated / HitboxDeactivated belong to HitDetection now, exactly as they do for the player: whatever
            // actually sweeps announces itself, so the overlay can never show a hitbox that nothing is sweeping.
            int index = IndexOfAttack(step.AttackIdHash);
            _activeDefinition = index < 0 ? null : _bundle.Steps[index];
            _activeWindowStartTick = tick;
            if (_activeDefinition == null) WarnMissingAttack(step);
            SpawnStepHazard(index, instance, tick);
            if (_publisher != null) _publisher.Publish(new AttackStarted(tick, _id, step.AttackIdHash, instance, 0f));
        }

        void IBossStateListener.OnStepActiveEnd(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick)
        {
            // BossBrains runs before HitDetection, so clearing the definition here closes the window on this same tick.
            _activeDefinition = null;
        }

        /// <summary>
        /// D-7: a step whose damage volume leaves the body (a floor ring, a shard lane) spawns it here, at the tick its
        /// window opens, carrying the step's own AttackDefinition numbers and the step's own AttackInstanceId
        /// (SHARED_CONTRACTS section 4: a spawned ring shares the parent instance). If there is no room the spawn is
        /// refused and said out loud; it is never quietly treated as though it happened.
        /// </summary>
        private void SpawnStepHazard(int index, AttackInstanceId instance, long tick)
        {
            if (index < 0 || _hazards == null) return;
            if (index >= _bundle.Hazards.Length) return;
            AttackDefinition hazard = _bundle.Hazards[index];
            if (hazard == null) return;
            _hazards.Spawn(hazard, instance, tick, _bundle.HazardTicks[index], _bundle.HazardProjectiles[index],
                _bundle.HazardUsesPeakBudget[index], _motor.Position, _motor.YawDegrees);
        }

        /// <summary>A step with no AttackDefinition cannot hurt anything. Say so once per id, loudly - silence here is the D-6 defect.</summary>
        private void WarnMissingAttack(StepRuntime step)
        {
            for (int i = 0; i < _missingAttackWarned.Count; i++) if (_missingAttackWarned[i] == step.AttackIdHash) return;
            _missingAttackWarned.Add(step.AttackIdHash);
            Debug.LogWarning("[Boss] " + BossId + ": step '" + step.AttackId + "' has no AttackDefinition, so it emits no HitRequest and cannot damage anything. "
                + "Give the boss an IBossAttackTable component beside the encounter, or call SetAttackTable.", this);
        }

        void IBossStateListener.OnBranchCancelled(BranchCancelReason reason, int stepIndex, long tick) { _motor.LockFacing(false); }
        void IBossStateListener.OnBranchCompleted(in BranchInstance branch, long tick) { _motor.LockFacing(false); }
        void IBossStateListener.OnRepositionRequested(RepositionGoal goal, float desiredDistanceMetres, long tick) { _motor.SetGoal(goal, Vector3.zero, desiredDistanceMetres); }
        void IBossStateListener.OnStateChanged(BossState from, BossState to, StaggerKind stagger, long tick)
        {
            if (to != BossState.Reposition) _motor.ClearGoal();
        }
        void IBossStateListener.OnPhaseEntered(int phaseIndex, bool viaTransition, long tick)
        {
            _health.EnterPhase(phaseIndex, !viaTransition);
        }

        // ---------------------------------------------------------------- IBossEncounter

        public string BossId => _rt != null ? _rt.BossId : (definition != null ? definition.bossId : "");
        public Team Team => Team.Boss;
        public BossState State => _machine != null ? _machine.State : BossState.Dormant;
        /// <summary>1-based phase index (spec prose).</summary>
        public int Phase => _machine != null ? _rt.Phases[_machine.PhaseIndex].Index : 1;
        public IBossPhase CurrentPhase => _machine != null ? _phaseViews[_machine.PhaseIndex] : null;
        public IReadOnlyList<string> AttackIds => _attackIds;

        public void Begin()
        {
            if (!_bound) return;
            _machine.Begin(_clock.Tick);
        }

        public void ForceAttack(string attackId)
        {
            if (!_bound) return;
            int idx = _rt.FindBranchIndex(attackId);
            if (idx < 0) { DevLog.Warn("Boss", "ForceAttack: unknown branch '" + attackId + "'", this); return; }
            _machine.ForceNext(idx, false);
        }

        /// <summary>Dev-only variant that bypasses the hard safety filters (logged).</summary>
        public void ForceAttackUnsafe(string attackId)
        {
            if (!_bound) return;
            int idx = _rt.FindBranchIndex(attackId);
            if (idx < 0) return;
            DevLog.Warn("Boss", "ForceAttackUnsafe(" + attackId + "): hard safety filters bypassed", this);
            _machine.ForceNext(idx, true);
        }

        public void SetPhase(int phase, bool playTransition)
        {
            if (!_bound) return;
            int idx = phase - 1;
            if (idx < 0 || idx >= _rt.Phases.Length) return;
            _machine.SetPhase(idx, playTransition, _clock.Tick);
            if (!playTransition) _health.EnterPhase(idx, true);
        }

        public void FreezeAi(bool frozen)
        {
            if (_machine != null) _machine.FreezeAi(frozen);
        }

        public void SuppressAutonomy(bool on)
        {
            if (_machine != null) _machine.SuppressAutonomy(on);
        }

        // ---------------------------------------------------------------- IEncounterReset / ISeedable

        public void ResetEncounter(uint newAttemptSeed)
        {
            if (!EnsureBuilt()) return;
            attemptSeed = newAttemptSeed;
            long tick = _clock != null ? _clock.Tick : 0;
            _cosmeticRng.Reseed(SeedDerivation.ForStream(newAttemptSeed, SeedDerivation.CosmeticStream));
            if (_hazards != null) _hazards.RetireAll();   // D-7: every spawned volume returns before the seed changes
            _machine.Reset(newAttemptSeed, tick);   // reseeds the selection stream, clears pool/audit/break/projectiles/token
            _health.Reset();
            _perception.Reset();
            _motor.Teleport(_startPosition, _startYaw);
        }

        public void SetSeed(uint seed)
        {
            if (!EnsureBuilt()) return;
            attemptSeed = seed;
            _selectionRng.Reseed(SeedDerivation.ForStream(seed, SeedDerivation.SelectionStream));
            _cosmeticRng.Reseed(SeedDerivation.ForStream(seed, SeedDerivation.CosmeticStream));
        }

        public uint AttemptSeed => attemptSeed;

        // ---------------------------------------------------------------- IBossBody (pose for BossHealth)

        Vector3 IBossBody.SimPosition => _motor.Position;
        float IBossBody.FacingYawDegrees => _motor.YawDegrees;
        Vector3 IBossBody.ChestPoint => _motor.Position + Vector3.up * _rt.ChestHeight;
        int IBossBody.HurtboxCount => _rt.Hurtboxes.Length;
        long IBossBody.CurrentTick => _clock != null ? _clock.Tick : 0;

        void IBossBody.GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface, out float healthMultiplier, out float breakMultiplier)
        {
            HurtboxCapsule h = _rt.Hurtboxes[index];
            Quaternion rot = Quaternion.Euler(0f, _motor.YawDegrees, 0f);
            Vector3 pos = Vector3.Lerp(_motor.PreviousPosition, _motor.Position, subTick);
            capsule = new Capsule(pos + rot * h.a, pos + rot * h.b, h.radius);
            zone = h.zone;
            surface = h.surface;
            healthMultiplier = h.healthMultiplier;
            breakMultiplier = h.breakMultiplier;
        }

        void IBossBody.GetBodyVolume(long tick, out Capsule capsule)
        {
            Vector3 p = _motor.Position;
            capsule = new Capsule(p + Vector3.up * _rt.BodyRadius, p + Vector3.up * (_rt.ChestHeight + _rt.BodyRadius), _rt.BodyRadius);
        }

        // ---------------------------------------------------------------- IAttackSource / IAttackTrackSource / IActiveHitShapeSource
        // Boss attacks emit HitRequests through HitDetection, which sweeps ActiveDefinition's track between GetRootPose(tick-1)
        // and GetRootPose(tick). ActiveDefinition is non-null only while the state machine holds an active window open, and the
        // definition's single window is [0, activeTicks) in ticks, so the swept window IS the machine's window - not a second
        // schedule that can drift away from it.

        CombatantId ICombatant.Id => _id;
        bool ICombatant.IsDead => _health != null && _health.IsDead;
        Vector3 ICombatant.SimPosition => _motor.Position;
        float ICombatant.FacingYawDegrees => _motor.YawDegrees;
        Vector3 ICombatant.ChestPoint => _motor.Position + Vector3.up * _rt.ChestHeight;
        bool ICombatant.IsInvulnerable(long tick) => _health == null || _health.IsInvulnerable(tick);
        bool ICombatant.HasHyperarmorAgainst(InterruptClass cls, long tick) => true;
        int ICombatant.HurtboxCount => _rt.Hurtboxes.Length;
        void ICombatant.GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            float hm, bm;
            ((IBossBody)this).GetHurtbox(index, tick, subTick, out capsule, out zone, out surface, out hm, out bm);
        }
        void ICombatant.GetBodyVolume(long tick, out Capsule capsule) => ((IBossBody)this).GetBodyVolume(tick, out capsule);

        public AttackInstanceId CurrentInstance => _machine != null ? _machine.ActiveInstance : AttackInstanceId.None;
        public float BreakMultiplier => 1f;   // bosses never deal Break to the player (there is no player Break meter, D-009)

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            if (_machine == null || !_machine.StepActive)
            {
                view = default;
                return false;
            }
            StepRuntime step = _machine.CurrentBranchRuntime.Steps[_machine.CurrentStepIndex];
            view = new ActiveAttackView(_machine.ActiveInstance, step.AttackIdHash, _machine.CurrentStepIndex, 0f);
            return true;
        }

        // ---- IAttackTrackSource (SHARED_CONTRACTS section 8): the surface HitDetection sweeps.

        /// <summary>The running step's definition, null outside an open active window. Null also means "this step cannot hit".</summary>
        public AttackDefinition ActiveDefinition => _machine != null && _machine.StepActive ? _activeDefinition : null;

        /// <summary>The tick the machine opened the active window, so local tick 0 is the window's first tick.</summary>
        public long ActiveAttackStartTick => _activeWindowStartTick;

        public AttackInstanceId ParentInstance => _machine != null ? _machine.ActiveInstance : AttackInstanceId.None;

        /// <summary>One active window per step, so every window carries the step's own instance.</summary>
        public AttackInstanceId InstanceForWindow(int windowIndex) => ParentInstance;

        /// <summary>
        /// Sim root pose. BossMotor keeps the current and the previous tick, which is exactly the pair HitDetection asks for
        /// (tick-1 and tick); anything older clamps to the previous pose, anything newer to the current one.
        /// </summary>
        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            long now = _clock != null ? _clock.Tick : 0;
            if (tick < now) { position = _motor.PreviousPosition; yawDegrees = _motor.PreviousYawDegrees; }
            else { position = _motor.Position; yawDegrees = _motor.YawDegrees; }
        }

        /// <summary>
        /// Every capsule this boss is presenting right now: the running step's own track PLUS whatever it has spawned and
        /// not yet retired. D-7: a floor ring is sixteen capsules and a shard volley is twelve, and both are swept by
        /// HitDetection as their own combatants, so an accessor that still answered "1" would put the QA sampler and the
        /// analysis ledger in disagreement with what actually swept.
        /// </summary>
        public int ActiveHitShapeCount
        {
            get
            {
                int n = BodyShapeCount;
                if (_hazards != null) n += _hazards.ActiveShapeCount;
                return n;
            }
        }

        /// <summary>
        /// Capsules the BODY is presenting. A step whose definition carries a track reports that track's chain; a step
        /// whose damage volume is entirely the thing it SPAWNED reports none; and only a step with no definition at all
        /// falls back to the one framework placeholder, which is also the case that warns that it cannot hit.
        /// </summary>
        private int BodyShapeCount
        {
            get
            {
                if (_machine == null || !_machine.StepActive) return 0;
                AttackDefinition def = ActiveDefinition;
                if (def == null) return 1;
                HitShapeTrack track = def.HitShapes;
                return track == null || track.IsEmpty ? 0 : track.ChainLength;
            }
        }

        /// <summary>
        /// PLACEHOLDER HIT GEOMETRY, per attack since D-7 (a bite, a paw sweep, a landing, a charging shoulder, a dragged
        /// chain, a floor ring, a shard lane) and still synthesized until per-clip tracks are baked. What is NOT
        /// placeholder is the path: every capsule below is read out of the very track HitDetection sweeps - the body's
        /// from the running step, the rest from the live spawned volumes - so the QA sampler, the overlay and the
        /// resolver can only ever see one geometry.
        ///
        /// Contract: the shape at local tick (tick - the owner's own start tick) on the root pose at
        /// <paramref name="tick"/>, advanced by <paramref name="subTick"/> toward the next track sample. subTick 0 is
        /// exactly HitDetection's own end-of-tick capsule for that tick.
        /// </summary>
        public void GetActiveHitShape(int index, long tick, float subTick, out Capsule capsule, out ContactBand band)
        {
            int body = BodyShapeCount;
            if (index >= body && _hazards != null && index - body < _hazards.ActiveShapeCount)
            {
                // Inside the spawned range: answer from there and stop. Falling through to the body would report a
                // frontal capsule for a shard that has not launched yet, which is a phantom, not a placeholder.
                _hazards.TryGetActiveShape(index - body, tick, subTick, out capsule, out band);
                return;
            }

            Vector3 pos; float yaw;
            GetRootPose(tick, out pos, out yaw);
            AttackDefinition def = ActiveDefinition;
            HitShapeTrack track = def != null ? def.HitShapes : null;
            if (track != null && !track.IsEmpty)
            {
                if (index < 0 || index >= track.ChainLength) { capsule = default; band = ContactBand.Head; return; }
                int local = (int)(tick - _activeWindowStartTick);
                if (local < 0) local = 0;
                Capsule here;
                if (track.TryGetLocal(local, index, out here, out band))
                {
                    capsule = CapsuleMath.ToWorld(in here, pos, yaw);
                    if (subTick > 0f)
                    {
                        Capsule next; ContactBand nextBand;
                        if (track.TryGetLocal(local + 1, index, out next, out nextBand))
                            capsule = CapsuleMath.Lerp(in capsule, CapsuleMath.ToWorld(in next, pos, yaw), subTick > 1f ? 1f : subTick);
                    }
                    return;
                }
                // The track HAS this capsule and it is absent at this tick - a shard that has not launched, a ring past
                // its maximum radius. Absent is the honest answer; the framework placeholder below is for a step that has
                // no definition at all, and reporting it here drew nine phantom capsules per tick of a shard volley
                // (caught by TheQaViewAndTheSweptView_ReportTheSameCapsules, 2026-09-20).
                capsule = default;
                band = track.BandOf(index);
                return;
            }
            // No definition for this step: report the framework placeholder so the overlay still draws the intended shape,
            // while ActiveDefinition stays null and the step honestly hits nothing (and warns that it cannot).
            BossHitVolume v = BossHitVolume.From(_rt);
            Vector3 chest = pos + Vector3.up * v.Height;
            Vector3 fwd = CapsuleMath.YawToForward(yaw);
            capsule = new Capsule(chest + fwd * v.InnerMetres, chest + fwd * (v.InnerMetres + v.ReachMetres), v.CapsuleRadius);
            band = v.Band;
        }

        public bool TryGetActiveStepFacts(out DeflectableBy deflectable, out DamageClass damageClass, out InterruptClass interruptClass)
        {
            if (_machine == null || !_machine.StepActive)
            {
                deflectable = DeflectableBy.None; damageClass = DamageClass.Low; interruptClass = InterruptClass.Light;
                return false;
            }
            StepRuntime step = _machine.CurrentBranchRuntime.Steps[_machine.CurrentStepIndex];
            deflectable = step.Deflectable; damageClass = step.DamageClass; interruptClass = step.InterruptClass;
            return true;
        }

        // ---------------------------------------------------------------- ILockTarget / IHitReceiver

        CombatantId ILockTarget.Id => _id;
        public Vector3 LockPoint(long tick) => _motor.Position + Vector3.up * _rt.ChestHeight;   // chest/shoulder centre, never a head/crown tip (§16.3, §18.3)
        public bool IsLockable => _bound && _health != null && !_health.IsDead && _machine.State != BossState.Dormant && _machine.State != BossState.EncounterComplete;
        public int LockPriority => 10;

        /// <summary>Pure veto before geometry. Single boss: only death refuses; duo/mirror vetoes arrive with their modules.</summary>
        public bool PreFilter(in HitRequest request, out DamageReason reason)
        {
            if (_health != null && _health.IsDead) { reason = DamageReason.Dead; return false; }
            reason = DamageReason.Ok;
            return true;
        }

        private sealed class BossPhaseView : IBossPhase
        {
            private readonly PhaseRuntime _p;
            public BossPhaseView(PhaseRuntime p) { _p = p; }
            public int Index => _p.Index;
            public float EntryAbsoluteHp => _p.EntryAbsoluteHp;
        }
    }
}
