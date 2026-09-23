// Bellwrought.Bosses.Morrowfang — the per-attack tracking and motion Morrowfang needs on top of the shared framework.
//
// It adds nothing the framework already does and replaces nothing it owns. BossStateMachine still selects, freezes and
// times every branch; BossEncounter still turns the body in Acquire and Telegraph and locks facing at the active window;
// BossHealth still owns health and Break. This component only does the three things the shared framework leaves to the
// boss (its own comments say so: BossMotor "per-attack MotionProfiles … extend this in Fencepost 2"):
//
//   1. sets the motor's turn rate to the branch's authored ACQUISITION rate at Telegraph entry, so the framework's fixed
//      0.4 factor produces the authored COMMITMENT rate (§15.5 stage 2, A4 §6's ≤40% ceiling, by construction);
//   2. freezes facing EARLY where the spec says so (Chain Pounce and each Twin Pounce leap lock 0.15 s before launch),
//      and samples the target exactly once at that tick — every later position is a function of that frozen sample, which
//      is what makes "never unlimited homing root motion" (§15.5) structural rather than a promise;
//   3. applies the authored displacement through BossMotor.Displace, clamps the post-contact slide to 0.5 m (§16.5) and
//      turns a wall contact during a rush into Stagger(Impact) (§16.5).
//
// It registers in SimulationPhase.Motors, which the driver runs AFTER BossBrains, so the machine has already advanced
// this tick when this code reads it. The one place that ordering matters is the early facing lock: locking during Motors
// of tick T suppresses the encounter's turn from tick T+1, so the lock is armed one tick early and lands exactly on the
// authored tick. That is deliberate and is asserted by the EditMode tests.
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Bosses.Morrowfang
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossEncounter))]
    public sealed class MorrowfangDriver : MonoBehaviour, ISimulationStep, IBossAttackTable
    {
        [SerializeField] private BossEncounter encounter;
        [SerializeField, Tooltip("Wired by the scene generator; otherwise call Bind().")] private SimulationDriver driver;

        private MorrowfangBranch[] _branchesByIndex;
        private BranchInstance _watched = BranchInstance.None;
        private int _stepIndex = -1;
        private long _stepStartTick = -1;
        private long _bodyStartTick = -1;
        private MorrowfangStep _step;
        private MorrowfangBranch _branch;

        private bool _lockArmed;
        private bool _targetFrozen;
        private Vector3 _frozenTarget;
        private Vector3 _lockedForward = Vector3.forward;
        private Vector3 _stepStartPosition;
        private Vector3 _preMotionStartPosition;
        /// <summary>Where the player was when this step's own wind-up began, and when that was. The lead's only inputs (Wave H / H4).</summary>
        private Vector3 _stepStartPlayerPosition;
        private bool _hasStepStartPlayer;
        private float _leadMetres;
        private float _previousEase;
        private float _previousPreEase;
        private bool _contactSeen;
        private float _slideSpent;
        private float _steerSpent;
        private bool _bound;

        /// <summary>Diagnostics: the branch the driver believes is live, and how much active correction it has spent.</summary>
        public string ActiveBranchId => _branch != null ? _branch.BranchId : "";
        public int ActiveStepIndex => _stepIndex;
        public float ActiveCorrectionSpentDegrees => _steerSpent;
        public float PostContactSlideSpentMetres => _slideSpent;
        public bool TargetFrozen => _targetFrozen;
        public Vector3 FrozenTarget => _frozenTarget;
        /// <summary>Metres the frozen landing point was displaced along the player's own wind-up drift (Wave H / H4). Diagnostics and tests.</summary>
        public float LeadMetres => _leadMetres;
        public bool IsBound => _bound;

        /// <summary>Generator / test wiring before Bind.</summary>
        public void SetEncounter(BossEncounter value)
        {
            encounter = value;
        }

        /// <summary>
        /// IBossAttackTable (D-6): the encounter asks its own GameObject for the Combat AttackDefinitions behind its step
        /// ids while it builds, so nothing in the scene composition has to know they exist and no arena can forget to
        /// install them. The numbers come from MorrowfangAttackTable, the hit geometry is the framework placeholder.
        /// </summary>
        public BossAttackBundle BuildAttackTable(BossRuntime runtime)
        {
            return MorrowfangAttackDefinitions.Build(runtime);
        }

        public void Bind(SimulationDriver simulationDriver)
        {
            if (simulationDriver == null) return;
            if (encounter == null) encounter = GetComponent<BossEncounter>();
            if (encounter == null) return;
            if (_bound && driver == simulationDriver) return;
            if (_bound && driver != null) driver.Unregister(SimulationPhase.Motors, this);
            driver = simulationDriver;
            BuildBranchIndex();
            driver.Register(SimulationPhase.Motors, this);
            _bound = true;
        }

        private void Awake()
        {
            if (encounter == null) encounter = GetComponent<BossEncounter>();
            if (driver != null) Bind(driver);
        }

        private void OnDestroy()
        {
            if (_bound && driver != null) driver.Unregister(SimulationPhase.Motors, this);
        }

        /// <summary>Map the runtime's branch indices onto the authored table once, so the per-tick path never searches by string.</summary>
        private void BuildBranchIndex()
        {
            BossRuntime rt = encounter != null ? encounter.Runtime : null;
            if (rt == null) return;
            _branchesByIndex = new MorrowfangBranch[rt.Branches.Length];
            for (int i = 0; i < rt.Branches.Length; i++)
            {
                _branchesByIndex[i] = MorrowfangAttackTable.Find(rt.Branches[i].Id);
                if (_branchesByIndex[i] == null)
                    DevLog.Warn("Morrowfang", "branch '" + rt.Branches[i].Id + "' has no row in MorrowfangAttackTable; it will run with no authored motion", this);
            }
        }

        // ---------------------------------------------------------------- ISimulationStep

        public void Tick(long tick)
        {
            if (!_bound || encounter == null) return;
            BossStateMachine machine = encounter.Machine;
            if (machine == null || _branchesByIndex == null) return;

            BranchInstance live = machine.CurrentBranch;
            if (!live.IsValid)
            {
                if (_branch != null) ClearBranch();
                return;
            }
            if (live != _watched) BeginBranch(live, machine, tick);
            if (_branch == null) return;

            TrackStep(machine, tick);
            if (_step == null) return;

            ApplyTracking(machine, tick);
            ApplyMotion(machine, tick);
        }

        // ---------------------------------------------------------------- branch / step bookkeeping

        private void BeginBranch(in BranchInstance live, BossStateMachine machine, long tick)
        {
            _watched = live;
            _branch = live.BranchIndex >= 0 && live.BranchIndex < _branchesByIndex.Length ? _branchesByIndex[live.BranchIndex] : null;
            _stepIndex = -1;
            _stepStartTick = live.TellStartTick;
            _bodyStartTick = -1;
            _step = null;
            _lockArmed = false;
            _targetFrozen = false;
            _contactSeen = false;
            _slideSpent = 0f;
            _steerSpent = 0f;
            _previousEase = 0f;
            _previousPreEase = 0f;
            _hasStepStartPlayer = false;
            _leadMetres = 0f;

            // The branch's first step authors the acquisition rate; the framework turns at 0.4 × this during Telegraph.
            if (_branch != null && _branch.Steps.Length > 0 && encounter.Motor != null)
            {
                encounter.Motor.TurnRateDegreesPerSecond = _branch.Steps[0].Tracking.AcquisitionDegreesPerSecond;
            }
        }

        private void ClearBranch()
        {
            _watched = BranchInstance.None;
            _branch = null;
            _step = null;
            _stepIndex = -1;
            _bodyStartTick = -1;
            _targetFrozen = false;
            _lockArmed = false;
            _contactSeen = false;
            _slideSpent = 0f;
            _steerSpent = 0f;
            if (encounter != null && encounter.Motor != null) encounter.Motor.TurnRateDegreesPerSecond = DefaultTurnRateDegreesPerSecond;
        }

        /// <summary>BossMotor's construction default; restored between branches so neutral turning is never left at an attack's rate.</summary>
        public const float DefaultTurnRateDegreesPerSecond = 180f;

        private void TrackStep(BossStateMachine machine, long tick)
        {
            int idx = machine.CurrentStepIndex;
            if (idx < 0 || _branch == null || idx >= _branch.Steps.Length) { _step = null; return; }

            if (idx != _stepIndex)
            {
                // Step 0's body starts when the Telegraph ends; later steps start where the previous active window ended.
                long stepStart = _stepIndex < 0 ? _watched.TellStartTick : tick;
                _stepIndex = idx;
                _step = _branch.Steps[idx];
                _stepStartTick = stepStart;
                _bodyStartTick = stepStart + Sim.TicksFromSeconds(_step.GapBeforeSeconds) + Sim.TicksFromSeconds(_step.TellSeconds);
                _lockArmed = false;
                _targetFrozen = false;
                _contactSeen = false;
                _slideSpent = 0f;
                _steerSpent = 0f;
                _previousEase = 0f;
                _previousPreEase = 0f;
                _stepStartPosition = encounter.Motor.Position;
                _preMotionStartPosition = _stepStartPosition;
                _leadMetres = 0f;
                IPlayerObservable atStart = encounter.Perception != null ? encounter.Perception.Player : null;
                _hasStepStartPlayer = atStart != null;
                _stepStartPlayerPosition = _hasStepStartPlayer ? atStart.SimPosition : Vector3.zero;
                if (encounter.Motor != null) encounter.Motor.TurnRateDegreesPerSecond = _step.Tracking.AcquisitionDegreesPerSecond;
            }
        }

        // ---------------------------------------------------------------- stage 2/3 tracking

        private void ApplyTracking(BossStateMachine machine, long tick)
        {
            MorrowfangTracking tr = _step.Tracking;
            int lockLead = Sim.TicksFromSeconds(tr.LockLeadSecondsBeforeTellEnd);
            long lockTick = _bodyStartTick - lockLead;

            // Arm one tick early: locking here suppresses the encounter's Telegraph turn from the next tick onward, so
            // facing is frozen from exactly `lockTick`.
            if (!_lockArmed && tick >= lockTick - 1)
            {
                _lockArmed = true;
                if (lockLead > 0) encounter.Motor.LockFacing(true);
            }

            // The target is sampled ONCE, at the lock tick, and never read again for this step.
            if (!_targetFrozen && tick >= lockTick)
            {
                _targetFrozen = true;
                _lockedForward = encounter.Motor.Forward;
                _frozenTarget = ResolveTarget(tick);
                _stepStartPosition = encounter.Motor.Position;
                _preMotionStartPosition = _stepStartPosition;
            }

            // The single authored exception (§16.5 Shoulder Rush): moderate steering for the first third of the run,
            // bounded by a total-degrees cap so the run can never curve onto a player who already left.
            float cap = tr.ActiveCorrectionCapDegrees;
            if (cap <= 0f || tr.ActiveSteerSeconds <= 0f) return;
            float sinceBody = (float)((tick - _bodyStartTick) * Sim.FixedDeltaD);
            float steerStart = _step.ActiveStartSeconds;
            if (sinceBody < steerStart || sinceBody > steerStart + tr.ActiveSteerSeconds) return;
            if (_steerSpent >= cap) return;

            IPlayerObservable player = encounter.Perception != null ? encounter.Perception.Player : null;
            if (player == null) return;
            float rate = encounter.Motor.TurnRateDegreesPerSecond;
            if (rate <= 0f) return;

            // Budget the tick BEFORE turning, so the cap is never overshot and then rewound (a rewind would fight the
            // renderer's interpolation between PreviousYaw and Yaw and read as a twitch).
            float remaining = cap - _steerSpent;
            float perTick = tr.ActiveSteerDegreesPerSecond * Sim.FixedDelta;
            float allowed = perTick < remaining ? perTick : remaining;
            if (allowed <= 0f) return;
            float scale = allowed / (rate * Sim.FixedDelta);

            float before = encounter.Motor.YawDegrees;
            bool wasLocked = encounter.Motor.FacingLocked;
            if (wasLocked) encounter.Motor.LockFacing(false);
            encounter.Motor.TurnToward(player.SimPosition, scale);
            if (wasLocked) encounter.Motor.LockFacing(true);
            _steerSpent += Mathf.Abs(Mathf.DeltaAngle(before, encounter.Motor.YawDegrees));
        }

        private Vector3 ResolveTarget(long tick)
        {
            IPlayerObservable player = encounter.Perception != null ? encounter.Perception.Player : null;
            Vector3 bossPos = encounter.Motor.Position;
            if (_step.Motion.Kind == MorrowfangMotionKind.Arc)
            {
                // An arc is fixed about the player's position AT SELECTION and never re-centres (§16.5).
                return player != null ? Flatten(player.SimPosition, bossPos.y) : bossPos + _lockedForward * _step.Motion.ArcRadiusMetres;
            }
            if (player == null) return bossPos + _lockedForward * _step.Motion.MaxTargetMetres;
            Vector3 target = Flatten(player.SimPosition, bossPos.y);
            if (_step.Motion.Kind != MorrowfangMotionKind.Pounce) return target;

            // WAVE H / H4: aim where the animal is going. See MorrowfangTracking.LeadsTargetByWindUpDrift for why this
            // is committed evidence rather than prediction, and for why a direction change after the lock defeats it.
            target = ApplyWindUpLead(target, bossPos, tick);

            BossRuntime rt = encounter.Runtime;
            Vector3 clamped = MorrowfangMotion.ClampLandingToArena(target, rt.ArenaCenter, rt.ArenaRadius, rt.BodyRadius, MorrowfangTuning.LandingWallMarginMetres);
            return Flatten(clamped, bossPos.y);
        }

        /// <summary>
        /// Displace the landing point by the radial ground the player gave up during THIS step's wind-up, scaled by how
        /// much of the flight is still to come.
        ///
        /// windowSeconds = the tell already spent before the lock; leadSeconds = lock lead + flight, i.e. everything
        /// still between the freeze and touchdown. For Chain Pounce both are 0.59 s, so the leap lands exactly as far
        /// past the sampled point as the player travelled while it was winding up - a 1:1 rule with no constant in it.
        /// Only the component ALONG the boss-to-player line is used: a player circling the hound is not retreating, and
        /// leading a circle would be a homing leap, which §15.5 forbids in so many words.
        /// </summary>
        private Vector3 ApplyWindUpLead(Vector3 target, Vector3 bossPos, long tick)
        {
            _leadMetres = 0f;
            if (!_step.Tracking.LeadsTargetByWindUpDrift || !_hasStepStartPlayer) return target;
            float windowSeconds = (float)((tick - _stepStartTick) * Sim.FixedDeltaD);
            if (windowSeconds <= 0f) return target;
            float leadSeconds = _step.Tracking.LockLeadSecondsBeforeTellEnd + _step.Motion.EndSecondsAfterTell;
            if (leadSeconds <= 0f) return target;

            Vector3 away = target - bossPos; away.y = 0f;
            float d = away.magnitude;
            if (d < 1e-4f) return target;
            away /= d;

            Vector3 drift = target - Flatten(_stepStartPlayerPosition, target.y);
            float radial = Vector3.Dot(drift, away);
            if (radial <= 0f) return target;                    // closed the distance, or circled: nothing to lead
            float lead = radial * (leadSeconds / windowSeconds);
            _leadMetres = lead;
            return target + away * lead;
        }

        private static Vector3 Flatten(Vector3 v, float y) => new Vector3(v.x, y, v.z);

        // ---------------------------------------------------------------- authored displacement

        private void ApplyMotion(BossStateMachine machine, long tick)
        {
            float sinceBody = (float)((tick - _bodyStartTick) * Sim.FixedDeltaD);

            if (_step.PreMotion != null && sinceBody < 0f)
            {
                ApplyIncremental(_step.PreMotion, sinceBody, ref _previousPreEase, _preMotionStartPosition, machine, tick, false);
                return;
            }

            MorrowfangMotion m = _step.Motion;
            if (m == null || m.Kind == MorrowfangMotionKind.None) return;
            if (sinceBody < m.StartSecondsAfterTell) return;

            // D-7: "after contact" is the resolver's fact, not "the active window opened". Treating window-open as
            // contact clamped EVERY authored lunge to its post-contact slide budget the moment it began — Foreclaw Rake
            // advanced 0.22 m of its authored 0.9 m and could not reach the far end of its own 0–3.4 m band. Measured
            // 2026-09-20 (MorrowfangBranchReachTests: 0 requests at 3.40 m, first contact at 2.80 m for the rake-bite).
            if (encounter.ActiveAttackHasContacted) _contactSeen = true;

            switch (m.Kind)
            {
                case MorrowfangMotionKind.Pounce:
                case MorrowfangMotionKind.Arc:
                    ApplyAbsolute(m, sinceBody, machine, tick);
                    break;
                default:
                    ApplyIncremental(m, sinceBody, ref _previousEase, _stepStartPosition, machine, tick, m.Kind == MorrowfangMotionKind.Rush);
                    break;
            }
        }

        /// <summary>Pounce and arc land on an exact point, so they are positioned absolutely from the frozen sample.</summary>
        private void ApplyAbsolute(MorrowfangMotion m, float sinceBody, BossStateMachine machine, long tick)
        {
            Vector3 desired = _stepStartPosition + m.OffsetFromStart(sinceBody, _stepStartPosition, _lockedForward, _frozenTarget);
            Vector3 delta = desired - encounter.Motor.Position;
            delta.y = 0f;
            delta = ClampSlide(m, delta);
            if (delta.sqrMagnitude <= 1e-8f) return;
            bool wall = encounter.Motor.Displace(delta);
            // A4 §6: sweepAroundBody attacks "rotate along their authored path". Until D-7 the flag was authored on both
            // arc steps and read by nothing, so a hound running a 225° circle kept a frozen facing and crab-walked, and
            // anything defined relative to its body (the dragged chain) pointed at a fixed compass direction all the way
            // round. The yaw here comes from the displacement this tick — a pure function of the path frozen at the lock
            // tick — never from where the player is now, so the §15.5 tracking rules are untouched.
            if (_step.Tracking.SweepAroundBody && delta.sqrMagnitude > 1e-6f)
                encounter.Motor.SetPathYaw(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg);
            if (wall && m.StaggersOnWall) machine.NotifyImpact(tick);
        }

        /// <summary>Lunge, retreat and rush accumulate along the facing, so a rush that steered actually curves.</summary>
        private void ApplyIncremental(MorrowfangMotion m, float sinceBody, ref float previousEase, Vector3 startPosition, BossStateMachine machine, long tick, bool followCurrentFacing)
        {
            float ease = m.Ease(m.Progress(sinceBody));
            float step = (ease - previousEase) * m.DistanceMetres;
            previousEase = ease;
            if (step <= 0f) return;
            Vector3 dir = followCurrentFacing ? encounter.Motor.Forward : _lockedForward;
            if (m.Kind == MorrowfangMotionKind.Retreat) dir = -dir;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-8f) return;
            Vector3 delta = dir.normalized * step;
            delta = ClampSlide(m, delta);
            if (delta.sqrMagnitude <= 1e-8f) return;
            bool wall = encounter.Motor.Displace(delta);
            if (wall && m.StaggersOnWall) machine.NotifyImpact(tick);
        }

        /// <summary>
        /// §16.5: "boss slides no more than 0.5 meters after contact". Once the active window has opened, a leap or a
        /// lunge may spend only its authored slide budget; a rush and an arc are the attack itself and are not clamped.
        /// </summary>
        private Vector3 ClampSlide(MorrowfangMotion m, Vector3 delta)
        {
            if (!_contactSeen) return delta;
            if (m.Kind != MorrowfangMotionKind.Pounce && m.Kind != MorrowfangMotionKind.Lunge) return delta;
            float budget = m.PostContactSlideMetres - _slideSpent;
            if (budget <= 0f) return Vector3.zero;
            float len = delta.magnitude;
            if (len <= budget)
            {
                _slideSpent += len;
                return delta;
            }
            _slideSpent = m.PostContactSlideMetres;
            return delta * (budget / len);
        }
    }
}
