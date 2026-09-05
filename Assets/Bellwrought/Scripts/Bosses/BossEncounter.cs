// Bellwrought.Bosses — one encounter per boss body (A4 §1.1). Thin MonoBehaviour shell: owns the runtime objects, registers
// as the BossBrains simulation step, builds the snapshot each tick, and exposes the Contracts faces (IBossEncounter,
// IEncounterReset, ISeedable, ILockTarget, IHitReceiver, IActiveHitShapeSource). BossHealth is the IDamageable/IBreakable the
// resolver talks to (Health property). No FindObjectOfType: the scene generator (B6) wires the driver or calls Bind().
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses
{
    [DisallowMultipleComponent]
    public sealed class BossEncounter : MonoBehaviour, IBossEncounter, IEncounterReset, ISeedable, ISimulationStep, IBossBody, IBossStateListener,
        IActiveHitShapeSource, ILockTarget, IHitReceiver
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
        public void SetCamera(ICameraFrameQuery camera) { EnsureBuilt(); _perception.SetCamera(camera); }

        private void Awake()
        {
            _startPosition = transform.position;
            _startYaw = transform.eulerAngles.y;
            EnsureBuilt();
            if (driver != null) Bind(driver);
        }

        private void OnDestroy()
        {
            if (_bound && driver != null) driver.Unregister(SimulationPhase.BossBrains, this);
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
                    break;
            }
            _machine.Tick(in s);
        }

        // ---------------------------------------------------------------- IBossStateListener

        void IBossStateListener.OnStepActiveStart(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick)
        {
            _motor.LockFacing(true);
            if (_publisher != null)
            {
                Capsule c; ContactBand band;
                GetActiveHitShape(0, tick, 0f, out c, out band);
                _publisher.Publish(new HitboxActivated(tick, _id, step.AttackIdHash, instance, c));
                _publisher.Publish(new AttackStarted(tick, _id, step.AttackIdHash, instance, 0f));
            }
        }

        void IBossStateListener.OnStepActiveEnd(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick)
        {
            if (_publisher != null) _publisher.Publish(new HitboxDeactivated(tick, _id, instance));
        }

        void IBossStateListener.OnBranchCancelled(BranchCancelReason reason, int stepIndex, long tick) { _motor.LockFacing(false); }
        void IBossStateListener.OnBranchCompleted(in BranchInstance branch, long tick) { _motor.LockFacing(false); }
        void IBossStateListener.OnRepositionRequested(RepositionGoal goal, long tick) { _motor.SetGoal(goal, Vector3.zero); }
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

        // ---------------------------------------------------------------- IAttackSource / IActiveHitShapeSource (boss attacks emit HitRequests via HitDetection)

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

        public int ActiveHitShapeCount => _machine != null && _machine.StepActive ? 1 : 0;

        /// <summary>
        /// TODO(F1-05 → F2): placeholder frontal capsule (chest → chest + reach) until B2's baked HitShapeTrack per boss clip is
        /// consumable from Bellwrought.Combat; the framework's contract (instance ids, active windows, step facts) is final,
        /// only the capsule geometry source changes.
        /// </summary>
        public void GetActiveHitShape(int index, long tick, float subTick, out Capsule capsule, out ContactBand band)
        {
            Vector3 chest = Vector3.Lerp(_motor.PreviousPosition, _motor.Position, subTick) + Vector3.up * _rt.ChestHeight;
            Vector3 fwd = Quaternion.Euler(0f, Mathf.LerpAngle(_motor.PreviousYawDegrees, _motor.YawDegrees, subTick), 0f) * Vector3.forward;
            float reach = _rt.BodyRadius + 1.0f;
            capsule = new Capsule(chest, chest + fwd * reach, 0.45f);
            band = ContactBand.Head;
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
