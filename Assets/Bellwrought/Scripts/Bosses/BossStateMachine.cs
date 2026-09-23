// Bellwrought.Bosses — the 12-state boss lifecycle (spec §10.7; A4 §1.2/§1.3; SHARED_CONTRACTS §8).
//
// Owner of boss phase state (§1 authority table). Pure C# driven by Tick(in SelectionSnapshot): the encounter builds the
// snapshot once per tick and the machine decides only in Acquire/Reposition. The branch is frozen at Telegraph entry
// (BranchInstance is immutable; CurrentBranch has no setter and no API replaces it); it ends through Recover completion or
// a Cancel raised by NotifyBreak / NotifyImpact / NotifyGuardBroken / NotifyArmorBreak / NotifyDeath / NotifyInvalidPath.
// Player input is structurally unreadable here: the machine has no reference to the player, the input system or the buffer.
using System;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>Host-side effects the encounter wires to motor, hit shapes and cues. Default implementations are no-ops (tests).</summary>
    public interface IBossStateListener
    {
        void OnStateChanged(BossState from, BossState to, StaggerKind stagger, long tick) { }
        void OnBranchFrozen(in BranchInstance branch, BranchRuntime runtime, in SelectionSnapshot snapshot) { }
        void OnStepActiveStart(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick) { }
        void OnStepActiveEnd(int stepIndex, StepRuntime step, AttackInstanceId instance, long tick) { }
        void OnBranchCancelled(BranchCancelReason reason, int stepIndex, long tick) { }
        void OnBranchCompleted(in BranchInstance branch, long tick) { }
        /// <summary>
        /// <paramref name="desiredDistanceMetres"/> is the boss-to-player distance the brain wants, or negative for "no
        /// opinion, use the motor's preferred band" (R-040). The brain is the only thing holding the branch bands, so it
        /// is the only thing that can say which distance is worth walking to.
        /// </summary>
        void OnRepositionRequested(RepositionGoal goal, float desiredDistanceMetres, long tick) { }
        void OnPhaseEntered(int phaseIndex, bool viaTransition, long tick) { }
    }

    public sealed class BossStateMachine
    {
        private readonly BossRuntime _rt;
        private readonly BreakMeterModel _break;
        private readonly BranchPool _pool;
        private readonly SelectionAuditLog _audit;
        private readonly ICommitToken _token;
        private readonly ProjectileBudget _projectiles;
        private readonly CombatantId _id;
        private readonly IPresentationEventPublisher _publisher;
        private readonly IBossStateListener _listener;
        private readonly float[] _weightScratch;
        private readonly RejectReason[] _rejectScratch;

        private BossState _state = BossState.Dormant;
        private long _stateEnteredTick;
        private long _lastTick = -1;
        private int _phase;                     // 0-based index into _rt.Phases
        private long _phaseEnteredTick;
        private int _breakCountThisPhase;
        private bool _pendingTransition;
        private bool[] _transitionSeen;
        private bool _transitionFirstView;
        private long _nextDecisionAllowedTick;
        private long _nextDecisionTick;
        private StaggerKind _staggerKind;
        private int _staggerTicks;
        private int _recoverTicks;

        // frozen branch + step execution
        private BranchInstance _current = BranchInstance.None;
        private BranchRuntime _currentRuntime;
        private int _stepIndex = -1;
        private long _stepStartTick;
        private bool _stepActive;
        /// <summary>Wave H / H4: this step's voice cue has already been published; it is announced once, at its tell start.</summary>
        private bool _stepVoiced;
        private AttackInstanceId _activeInstance = AttackInstanceId.None;
        private uint _instanceSequence;
        private int _lastExecutedStep = -1;
        private BranchCancelReason _lastCancel = BranchCancelReason.None;

        // history (previous two, neutral timer)
        private int _lastBranchIndex = -1;
        private int _prevBranchIndex = -1;
        private int _lastGroupHash;
        private long _lastAttackEndedTick = long.MinValue;
        private long _lastHealPunishTick = long.MinValue;

        // the rest beat (Wave G / G2): boss-side history only, never anything the player holds
        private int _branchesSinceRest;
        private long _restUntilTick = long.MinValue;
        // Wave H / H4: the rest the branch that just ended rolled for itself (H-R3 R18/R19). Decided at the tick the
        // branch ends, spent when the punish gap the branch owes has run out.
        private RestKind _pendingRest = RestKind.None;
        private int _pendingRestTicks;
        private RestKind _lastRest = RestKind.None;

        // QA / practice
        private int _forcedBranchIndex = -1;
        private bool _forcedUnsafe;
        private bool _frozenAi;
        private bool _autonomySuppressed;
        private uint _attemptSeed;
        private ICombatRng _rng;

        public BossStateMachine(BossRuntime runtime, BreakMeterModel breakMeter, BranchPool pool, SelectionAuditLog audit, ICommitToken token,
            ProjectileBudget projectiles, CombatantId id, ICombatRng selectionRng, IPresentationEventPublisher publisher, IBossStateListener listener)
        {
            _rt = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _break = breakMeter ?? throw new ArgumentNullException(nameof(breakMeter));
            _pool = pool ?? throw new ArgumentNullException(nameof(pool));
            _audit = audit ?? throw new ArgumentNullException(nameof(audit));
            _token = token ?? throw new ArgumentNullException(nameof(token));
            _projectiles = projectiles ?? throw new ArgumentNullException(nameof(projectiles));
            _rng = selectionRng ?? throw new ArgumentNullException(nameof(selectionRng));
            _id = id;
            _publisher = publisher;
            _listener = listener;
            _weightScratch = new float[_rt.Branches.Length];
            _rejectScratch = new RejectReason[_rt.Branches.Length];
            _transitionSeen = new bool[_rt.Phases.Length];
            if (_rt.Phases.Length == 0) throw new ArgumentException("boss runtime has no phases", nameof(runtime));
        }

        // ---------------------------------------------------------------- read surface

        public BossState State => _state;
        public long StateEnteredTick => _stateEnteredTick;
        /// <summary>0-based phase index.</summary>
        public int PhaseIndex => _phase;
        public PhaseRuntime CurrentPhase => _rt.Phases[_phase];
        public bool PendingTransition => _pendingTransition;
        /// <summary>The frozen branch; <see cref="BranchInstance.None"/> outside Telegraph/Attack/Recover.</summary>
        public BranchInstance CurrentBranch => _current;
        public BranchRuntime CurrentBranchRuntime => _currentRuntime;
        public int CurrentStepIndex => _stepIndex;
        public bool StepActive => _stepActive;
        public AttackInstanceId ActiveInstance => _activeInstance;
        public BranchCancelReason LastCancel => _lastCancel;
        public int LastBranchIndex => _lastBranchIndex;
        public int PrevBranchIndex => _prevBranchIndex;
        public int LastGroupHash => _lastGroupHash;
        public long LastAttackEndedTick => _lastAttackEndedTick;
        public long LastHealPunishTick => _lastHealPunishTick;
        /// <summary>Branches committed since the last rest beat (Wave G / G2). Diagnostics and tests read it; nothing outside this class writes it.</summary>
        public int BranchesSinceRest => _branchesSinceRest;
        /// <summary>Tick the current rest beat ends, or long.MinValue when the boss is not resting.</summary>
        public long RestUntilTick => _restUntilTick;
        public bool IsResting => _restUntilTick != long.MinValue;
        /// <summary>The menu entry the last rest roll drew (H-R3 R19); <see cref="RestKind.None"/> when the roll failed. Diagnostics and tests.</summary>
        public RestKind LastRest => _lastRest;
        /// <summary>The rest this boss has already rolled for and not yet spent. Tests read it; nothing outside this class writes it.</summary>
        public RestKind PendingRest => _pendingRest;
        public int BreakCountThisPhase => _breakCountThisPhase;
        public bool IsFrozen => _frozenAi;
        public bool AutonomySuppressed => _autonomySuppressed;
        public uint AttemptSeed => _attemptSeed;
        public ISelectionAuditView Audit => _audit;
        public ICommitToken Token => _token;
        public StaggerKind CurrentStagger => _staggerKind;
        public int ForcedBranchIndex => _forcedBranchIndex;
        /// <summary>Filter verdict per branch from the last decision (Diagnostics candidate panel).</summary>
        public RejectReason LastReject(int branchIndex) => _rejectScratch[branchIndex];
        public float LastWeight(int branchIndex) => _weightScratch[branchIndex];

        public static bool IsDamageAccepting(BossState s)
        {
            switch (s)
            {
                case BossState.Acquire: case BossState.Reposition: case BossState.Telegraph: case BossState.Attack:
                case BossState.Recover: case BossState.Stagger: case BossState.RiposteWindow:
                    return true;
                default:
                    return false;
            }
        }

        public bool DamageAccepting => IsDamageAccepting(_state);

        /// <summary>Copies the machine-owned history into a snapshot builder (perception and tests).</summary>
        public void FillHistory(ref SelectionSnapshot.Builder b, long tick)
        {
            b.Tick = tick;
            b.PhaseIndex = _phase;
            b.LastBranchIndex = _lastBranchIndex;
            b.PrevBranchIndex = _prevBranchIndex;
            b.LastGroupHash = _lastGroupHash;
            b.LastAttackEndedTick = _lastAttackEndedTick;
            b.NeutralSeconds = _lastAttackEndedTick == long.MinValue ? (float)((tick - _phaseEnteredTick) * Sim.FixedDeltaD) : (float)((tick - _lastAttackEndedTick) * Sim.FixedDeltaD);
            if (b.NeutralSeconds < 0f) b.NeutralSeconds = 0f;
            b.LastHealPunishTick = _lastHealPunishTick;
            b.BreakMeter = _break.Meter;
            b.BreakCountThisPhase = _breakCountThisPhase;
            b.CommitTokenHeld = _token.IsHeldBy(_id);
            b.TokenGraceUntilTick = _token.GraceUntilTick;
            b.ProjectilesLive = _projectiles.Live;
            b.ProjectileBudgetFree = _projectiles.FreeNormal;
            b.ProjectileBudgetFreePeak = _projectiles.FreePeak;
        }

        // ---------------------------------------------------------------- lifecycle commands

        /// <summary>Deterministic reset (IEncounterReset): Dormant, phase 0, history cleared, pool cooldowns cleared, audit cleared, RNG reseeded from the attempt seed (stream 0 = selection).</summary>
        public void Reset(uint attemptSeed, long tick)
        {
            if (_current.IsValid) CancelBranch(BranchCancelReason.Reset, tick, false);
            _attemptSeed = attemptSeed;
            _rng.Reseed(SeedDerivation.ForStream(attemptSeed, SeedDerivation.SelectionStream));
            _pool.Reset();
            _audit.Clear();
            _break.Reset();
            _projectiles.Reset();
            _token.Reset();
            _phase = 0;
            _phaseEnteredTick = tick;
            _breakCountThisPhase = 0;
            _pendingTransition = false;
            for (int i = 0; i < _transitionSeen.Length; i++) _transitionSeen[i] = false;
            _lastBranchIndex = -1; _prevBranchIndex = -1; _lastGroupHash = 0; _lastAttackEndedTick = long.MinValue; _lastHealPunishTick = long.MinValue;
            _branchesSinceRest = 0; _restUntilTick = long.MinValue;
            _forcedBranchIndex = -1; _forcedUnsafe = false;
            _instanceSequence = 0;
            _activeInstance = AttackInstanceId.None;
            _stepIndex = -1; _stepActive = false; _lastExecutedStep = -1; _currentRuntime = null; _current = BranchInstance.None;
            _lastCancel = BranchCancelReason.None;
            _lastTick = tick - 1;
            _frozenAi = false;
            _autonomySuppressed = false;
            SetState(BossState.Dormant, tick, StaggerKind.Break, true);
        }

        /// <summary>Player crossed the arena threshold: Dormant → Intro (→ Acquire immediately when the intro is 0 ticks).</summary>
        public void Begin(long tick)
        {
            if (_state != BossState.Dormant) return;
            if (_rt.Lifecycle.IntroTicks > 0) SetState(BossState.Intro, tick, StaggerKind.Break, false);
            else EnterAcquire(tick, 0);
        }

        public void SkipIntro(long tick)
        {
            if (_state == BossState.Intro) EnterAcquire(tick, 0);
        }

        /// <summary>Later views may skip the transition after skipEarliest (spec §15.8; §16.6).</summary>
        public bool TrySkipTransition(long tick)
        {
            if (_state != BossState.PhaseTransition || _transitionFirstView) return false;
            if (tick - _stateEnteredTick < CurrentPhase.TransitionSkipEarliestTicks) return false;
            CompleteTransition(tick, true);
            return true;
        }

        /// <summary>QA/Practice: queue a branch as the next selection. Hard safety filters still apply unless <paramref name="unsafeBypass"/> (dev only; logged by the caller).</summary>
        public void ForceNext(int branchIndex, bool unsafeBypass)
        {
            if (branchIndex < 0 || branchIndex >= _rt.Branches.Length) { _forcedBranchIndex = -1; return; }
            _forcedBranchIndex = branchIndex;
            _forcedUnsafe = unsafeBypass;
        }

        public void ClearForced()
        {
            _forcedBranchIndex = -1;
            _forcedUnsafe = false;
        }

        /// <summary>Hard freeze (IBossEncounter.FreezeAi): no timers, no decisions, no step progress while frozen.</summary>
        public void FreezeAi(bool frozen)
        {
            _frozenAi = frozen;
        }

        /// <summary>Practice: idle in Acquire, only forced branches run (IPracticeScenario.SuppressAutonomy).</summary>
        public void SuppressAutonomy(bool on)
        {
            _autonomySuppressed = on;
        }

        /// <summary>Practice/QA: jump to a phase (0-based). Any live branch is cancelled with reason Reset. Health is set by the encounter (BossHealth.EnterPhase).</summary>
        public void SetPhase(int phaseIndex, bool playTransition, long tick)
        {
            if (phaseIndex < 0 || phaseIndex >= _rt.Phases.Length) return;
            if (_state == BossState.Death || _state == BossState.EncounterComplete) return;
            if (_current.IsValid) CancelBranch(BranchCancelReason.Reset, tick, false);
            EndStaggerOrRiposteIfAny(tick);
            _pendingTransition = false;
            if (playTransition && phaseIndex > 0)
            {
                _phase = phaseIndex - 1;
                _pendingTransition = true;
                EnterPhaseTransition(tick);
            }
            else
            {
                EnterPhase(phaseIndex, false, tick);
                EnterAcquire(tick, 0);
            }
        }

        // ---------------------------------------------------------------- interrupts (the only cancel paths)

        /// <summary>BossHealth: Break threshold crossed. Any state accepting damage → Stagger(Break) → RiposteWindow.</summary>
        public void NotifyBreak(long tick)
        {
            if (!DamageAccepting || _state == BossState.Stagger || _state == BossState.RiposteWindow) return;
            if (_current.IsValid) CancelBranch(BranchCancelReason.Break, tick, true);
            _break.SetExternalLock(true);
            _token.NotifyBreak(_id, tick);
            _token.Release(_id, tick);
            _staggerKind = StaggerKind.Break;
            _staggerTicks = _rt.Break.BreakStaggerTicks;
            SetState(BossState.Stagger, tick, StaggerKind.Break, false);
        }

        /// <summary>Motor: wall / tree impact during an impact-staggering attack.</summary>
        public void NotifyImpact(long tick)
        {
            if (_state != BossState.Attack && _state != BossState.Telegraph) return;
            CancelBranch(BranchCancelReason.Impact, tick, true);
            _token.Release(_id, tick);
            _staggerKind = StaggerKind.Impact;
            _staggerTicks = _rt.Lifecycle.ImpactStaggerTicks;
            SetState(BossState.Stagger, tick, StaggerKind.Impact, false);
        }

        public void NotifyGuardBroken(long tick, int staggerTicks)
        {
            if (!DamageAccepting || _state == BossState.Stagger || _state == BossState.RiposteWindow) return;
            if (_current.IsValid) CancelBranch(BranchCancelReason.GuardBroken, tick, true);
            _token.Release(_id, tick);
            _staggerKind = StaggerKind.GuardBroken;
            _staggerTicks = staggerTicks;
            SetState(BossState.Stagger, tick, StaggerKind.GuardBroken, false);
        }

        public void NotifyArmorBreak(long tick, int staggerTicks)
        {
            if (!DamageAccepting || _state == BossState.Stagger || _state == BossState.RiposteWindow) return;
            if (_current.IsValid) CancelBranch(BranchCancelReason.ArmorBreak, tick, true);
            _token.Release(_id, tick);
            _staggerKind = StaggerKind.ArmorBreak;
            _staggerTicks = staggerTicks;
            SetState(BossState.Stagger, tick, StaggerKind.ArmorBreak, false);
        }

        /// <summary>Motor: the authored path became invalid at runtime (A4 InvalidPath interrupt).</summary>
        public void NotifyInvalidPath(long tick)
        {
            if (_state != BossState.Telegraph && _state != BossState.Attack) return;
            CancelBranch(BranchCancelReason.InvalidPath, tick, true);
            _token.Release(_id, tick);
            _recoverTicks = _rt.Break.GetUpTicks;
            SetState(BossState.Recover, tick, StaggerKind.Break, false);
        }

        /// <summary>BossHealth.MarkDead (resolver-driven). One authoritative death; only when the health floor is 0.</summary>
        public void NotifyDeath(long tick)
        {
            if (_state == BossState.Death || _state == BossState.EncounterComplete) return;
            if (_current.IsValid) CancelBranch(BranchCancelReason.Death, tick, true);
            EndStaggerOrRiposteIfAny(tick);
            _token.Release(_id, tick);
            _projectiles.Reset();
            _pendingTransition = false;
            SetState(BossState.Death, tick, StaggerKind.Break, false);
        }

        /// <summary>BossHealth: HP clamped to the next phase entry (A4 §2.4). The current step finishes, then Recover, then PhaseTransition.</summary>
        public void NotifyThresholdReached(long tick)
        {
            if (_pendingTransition || _phase >= _rt.Phases.Length - 1) return;
            if (!DamageAccepting) return;
            _pendingTransition = true;
            _break.SetExternalLock(true);
            if (_publisher != null) _publisher.Publish(new PhaseThresholdReached(tick, _id, _rt.Phases[_phase + 1].Index));
        }

        /// <summary>Encounter: a heal-punish-tagged branch was frozen while heal punish was eligible (D-012 20 s cap bookkeeping is here so the brain stays pure).</summary>
        private void NoteHealPunish(long tick)
        {
            _lastHealPunishTick = tick;
        }

        // ---------------------------------------------------------------- tick

        /// <summary>Advance one combat tick. Snapshot.Tick must increase by one between calls (the driver guarantees it).</summary>
        public void Tick(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            if (_frozenAi) { _lastTick = tick; return; }
            _lastTick = tick;
            _break.Tick(tick);
            CheckPhaseExits(in s);

            switch (_state)
            {
                case BossState.Dormant:
                case BossState.EncounterComplete:
                    return;
                case BossState.Intro:
                    if (tick - _stateEnteredTick >= _rt.Lifecycle.IntroTicks) EnterAcquire(tick, 0);
                    return;
                case BossState.Acquire:
                    TickAcquire(in s);
                    return;
                case BossState.Reposition:
                    TickReposition(in s);
                    return;
                case BossState.Telegraph:
                    TickTelegraph(in s);
                    return;
                case BossState.Attack:
                    TickAttack(in s);
                    return;
                case BossState.Recover:
                    if (tick - _stateEnteredTick >= _recoverTicks) ExitRecover(tick);
                    return;
                case BossState.PhaseTransition:
                    if (tick - _stateEnteredTick >= CurrentPhase.TransitionTicks) CompleteTransition(tick, false);
                    return;
                case BossState.Stagger:
                    if (tick - _stateEnteredTick >= _staggerTicks)
                    {
                        if (_staggerKind == StaggerKind.Break)
                        {
                            _break.BeginRiposte(tick);
                            SetState(BossState.RiposteWindow, tick, StaggerKind.Break, false);
                        }
                        else
                        {
                            _recoverTicks = _rt.Break.GetUpTicks;
                            SetState(BossState.Recover, tick, _staggerKind, false);
                        }
                    }
                    return;
                case BossState.RiposteWindow:
                    if (tick - _stateEnteredTick >= _rt.Break.RiposteTicks)
                    {
                        _break.EndRiposte(tick);
                        _break.SetExternalLock(_pendingTransition);
                        if (_publisher != null) _publisher.Publish(new BreakEnded(tick, _id, (float)((tick - _stateEnteredTick) * Sim.FixedDeltaD)));
                        _recoverTicks = _rt.Break.GetUpTicks;
                        SetState(BossState.Recover, tick, StaggerKind.Break, false);
                    }
                    return;
                case BossState.Death:
                    if (tick - _stateEnteredTick >= _rt.Lifecycle.DeathTicks) SetState(BossState.EncounterComplete, tick, StaggerKind.Break, false);
                    return;
            }
        }

        private void CheckPhaseExits(in SelectionSnapshot s)
        {
            if (_pendingTransition || _phase >= _rt.Phases.Length - 1 || !DamageAccepting) return;
            PhaseRuntime p = _rt.Phases[_phase];
            bool exit = false;
            if (p.HasHealthFloor && s.BossHealth <= p.NextEntryAbsoluteHp) exit = true;
            else if (_breakCountThisPhase >= p.BreakCountExit) exit = true;
            else if (s.Tick - _phaseEnteredTick >= p.ElapsedTicksExit) exit = true;
            if (exit) NotifyThresholdReached(s.Tick);
        }

        private void TickAcquire(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            if (_pendingTransition) { EnterPhaseTransition(tick); return; }
            if (tick < _nextDecisionAllowedTick || tick < _nextDecisionTick) return;
            if (TryRest(in s)) return;
            _nextDecisionTick = tick + _rt.Pacing.DecisionIntervalTicks;
            Decide(in s);
        }

        /// <summary>
        /// WAVE G / G2 - THE REST BEAT, AND WHY IT IS NOT THE THING BossBrain'S HEADER REFUSED.
        ///
        /// Before this, nothing in the framework could decide to give the player a beat. One construct made space (a
        /// flat 21-tick neutral gap on the ExitRecover path) and everything else removed it: anti-idle weighting x2.5,
        /// cooldowns relaxed by half, a hard stop that FORCES the idle breaker after 3.9 s of quiet, and a Reposition
        /// that re-decides on every single tick with no gap at all. There was no rest state and no consecutive-attack
        /// limit, so the boss's output was a continuous stream of attacks separated only by how long each one took.
        ///
        /// BossBrain's header deliberately declined camera- or lock-aware aggression weighting, on the grounds that
        /// anything which lowers pressure in response to something the player controls is an off switch the player
        /// holds. That objection does not reach this rule, and the difference is structural rather than a matter of
        /// degree:
        ///   - the only input is <see cref="BranchesSinceRest"/>, a count of branches THIS BOSS has committed. It is
        ///     the same kind of fact as LastBranchIndex, which selection has always read;
        ///   - it reads nothing about the player at all - not the camera, not the lock, not guard, distance, stamina
        ///     or state - so there is no input for a player to manipulate, and no configuration of play makes the rest
        ///     arrive sooner or later;
        ///   - it cannot be farmed, because "causing" a rest costs exactly three of the boss's attacks. Standing there
        ///     and being attacked three times is the fight, not an exploit;
        ///   - it is bounded and periodic rather than reactive, so it cannot be held open.
        /// Whereas a camera term would have made the boss quieter exactly when the player stopped looking, this one
        /// runs on the boss's own metronome whatever the player does.
        ///
        /// The count is 3. Derived from the anti-repeat structure rather than picked: Morrowfang's phase-wide
        /// no-consecutive groups guarantee that no group can fire twice in a row, so three branches is the shortest
        /// run that can contain a full alternation (A, B, A) - the rest therefore lands the first moment the player
        /// has seen the pattern come back round, which is the moment a repeating fight starts to read as repeating.
        ///
        /// The beat is 1.20 s. Derived: the Mourning Phial takes 1.15 s to drink (BALANCE section 4 / ATTACK_CATALOG),
        /// so the rest is exactly the window a heal fits inside, with a tick of margin. That is what makes it a beat
        /// the player can SPEND rather than a pause they watch.
        ///
        /// It uses RepositionGoal.Circle, which existed in the enum and which Morrowfang never requested. A hound
        /// circling is the readable form of "deciding": the distance holds, the bearing swings, and the next attack
        /// therefore arrives from a different side. No RNG draw is taken - the rest is not a selection - so the
        /// selection stream still advances exactly once per decision and any decision still replays offline.
        /// </summary>
        /// <summary>
        /// WAVE H / H4 - THE REST ROLL (H-R3 R18). Taken at the tick a branch ENDS, against that branch's own authored
        /// `restOdds`, and followed immediately by a weighted draw over the spacing menu (R19). Both draws are taken
        /// UNCONDITIONALLY, before any gate is applied, so the RNG stream's position is a pure function of how many
        /// branches have ended - a rest that does not fire advances the stream exactly as far as one that does, and an
        /// attempt still replays offline from its seed. That is the same discipline BossBrain.Select's single draw
        /// keeps, for the same reason.
        ///
        /// What this replaces: Wave G's "circle out after three committed attacks", a deterministic counter that was an
        /// honest approximation of a mechanism nobody had read yet. It is still reachable (RestMenu.PerAttackOdds
        /// false) because it is the before-arm of the measurement, and BossBalanceDefinition.Validate refuses to let a
        /// shipping asset carry it.
        /// </summary>
        private void RollRest(BranchRuntime branch, long tick)
        {
            _pendingRest = RestKind.None;
            _pendingRestTicks = 0;
            RestMenu menu = _rt.Pacing.Rest;
            if (!menu.PerAttackOdds) return;                       // the Wave G counter arm draws nothing, exactly as it did

            float odds = _rng.NextFloat01();
            float pick = _rng.NextFloat01();
            _lastRest = RestKind.None;

            if (branch == null) return;
            if (_forcedBranchIndex >= 0 || _autonomySuppressed) return;   // QA/Practice drills are never interrupted by a rest
            if (odds * 100f >= branch.RestOdds) return;                   // R18: the independent roll failed

            RestKind kind = menu.Draw(pick);
            _lastRest = kind;
            if (kind == RestKind.NoAct) return;                           // R19 NoAct: the rest fired and drew "carry on"
            int ticks = menu.TicksFor(kind);
            if (ticks <= 0) return;
            _pendingRest = kind;
            _pendingRestTicks = ticks;
        }

        private bool TryRest(in SelectionSnapshot s)
        {
            if (_rt.Pacing.Rest.PerAttackOdds) return TryPendingRest(in s);
            int after = _rt.Pacing.RestAfterConsecutiveBranches;
            if (after <= 0 || _branchesSinceRest < after) return false;
            if (_rt.Pacing.RestBeatTicks <= 0) { _branchesSinceRest = 0; return false; }
            if (_forcedBranchIndex >= 0 || _autonomySuppressed) return false;   // QA/Practice drills are never interrupted by a rest
            // A culmination outranks a rest: A4 section 2.5 forces it, and a boss that stopped to pace on the way into
            // its own finisher would be the culmination failing to fire, wearing a pacing feature's clothes.
            PhaseRuntime phase = CurrentPhase;
            if (phase.CulminationBranchIndex >= 0 && s.BossHealth <= phase.CulminationThresholdHp) return false;

            long tick = s.Tick;
            _branchesSinceRest = 0;
            _restUntilTick = tick + _rt.Pacing.RestBeatTicks;
            // No distance is named on purpose. "No opinion" means the motor uses its own PREFERRED BAND, and the rest
            // beat is the one moment in the fight when nothing else is asked of the motor - which is the exact
            // condition that band was documented for. The hound therefore circles back out to its resting distance
            // instead of circling wherever its last lunge left it. See BossMotor's Circle case for the measurement
            // that made this necessary.
            SelectionResult rest = new SelectionResult(SelectionReason.Rest, -1, RepositionGoal.Circle, _rng.State, 0f, 0f, 0, -1f);
            _audit.Append(new SelectionRecord(_attemptSeed, _rt.BossIdHash, phase.Index, in rest, 0, in s));
            EnterReposition(RepositionGoal.Circle, tick, -1f);
            return true;
        }

        /// <summary>
        /// Spend the rest the ending branch already rolled for (H-R3 R18/R19). It is entered AFTER the punish gap the
        /// branch owes, not instead of it: the gap is the player's window and the rest is the boss's own beat, and
        /// collapsing them would hand the player one long opening instead of two different beats.
        ///
        /// Every guard the Wave G rest carried still applies, and for the same reasons: a culmination outranks a rest
        /// (A4 §2.5 forces it, and a boss that stopped to pace on the way into its own finisher would be the
        /// culmination failing to fire), and a QA drill is never interrupted.
        /// </summary>
        private bool TryPendingRest(in SelectionSnapshot s)
        {
            if (_pendingRest == RestKind.None || _pendingRestTicks <= 0) return false;
            if (_forcedBranchIndex >= 0 || _autonomySuppressed) { _pendingRest = RestKind.None; return false; }
            PhaseRuntime phase = CurrentPhase;
            if (phase.CulminationBranchIndex >= 0 && s.BossHealth <= phase.CulminationThresholdHp) { _pendingRest = RestKind.None; return false; }

            RestKind kind = _pendingRest;
            RepositionGoal goal = RestMenu.GoalFor(kind);
            int ticks = _pendingRestTicks;
            _pendingRest = RestKind.None;
            _pendingRestTicks = 0;
            if (goal == RepositionGoal.None) return false;

            long tick = s.Tick;
            _branchesSinceRest = 0;
            _restUntilTick = tick + ticks;
            // No distance is named, for the same reason Wave G's circle named none: "no opinion" means the motor uses
            // its own PREFERRED BAND as the stop distance, so Back and BackAndSide give ground only while the boss is
            // INSIDE that band. A player who has already run past it gets no help from the boss backing off, which is
            // the property that keeps a spacing beat from becoming a second escape hatch for a kiter.
            SelectionResult rest = new SelectionResult(SelectionReason.Rest, -1, goal, _rng.State, 0f, 0f, 0, -1f);
            _audit.Append(new SelectionRecord(_attemptSeed, _rt.BossIdHash, phase.Index, in rest, 0, in s));
            EnterReposition(goal, tick, -1f);
            return true;
        }

        private void TickReposition(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            if (_pendingTransition) { _restUntilTick = long.MinValue; EnterPhaseTransition(tick); return; }
            // The rest beat is HELD. Ordinary Reposition re-decides on every tick (A4 §4.3) and that is right when the
            // boss is repositioning because it could not select; a rest is a decision the boss already made, and
            // re-deciding through it would end it on the first tick a branch came off cooldown.
            if (_restUntilTick != long.MinValue)
            {
                if (tick < _restUntilTick) return;
                _restUntilTick = long.MinValue;
                EnterAcquire(tick, 0);   // the rest WAS the gap
                return;
            }
            if (tick - _stateEnteredTick >= _rt.Pacing.RepositionTimeoutTicks) { EnterAcquire(tick, 0); return; }
            Decide(in s);   // re-evaluates candidates every tick while repositioning (A4 §4.3)
        }

        /// <summary>One decision: forced branch first, else the pure brain. Every decision consumes exactly one RNG draw and writes one audit record.</summary>
        private void Decide(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            PhaseRuntime phase = CurrentPhase;

            if (_forcedBranchIndex >= 0)
            {
                BranchRuntime fb = _rt.Branches[_forcedBranchIndex];
                RejectReason verdict = BossBrain.CheckForced(fb, in s, phase, _rt.Branches, _pool, in _rt.Tuning, _forcedUnsafe);
                uint before = _rng.State;
                float u = _rng.NextFloat01();
                if (verdict == RejectReason.Ok)
                {
                    int idx = _forcedBranchIndex;
                    ClearForced();
                    SelectionResult forced = new SelectionResult(SelectionReason.Forced, idx, RepositionGoal.None, before, u, 1f, 1);
                    _audit.Append(new SelectionRecord(_attemptSeed, _rt.BossIdHash, phase.Index, in forced, fb.IdHash, in s));
                    Freeze(in forced, in s);
                    return;
                }
                SelectionResult wait = new SelectionResult(SelectionReason.Reposition, -1, RepositionGoal.Approach, before, u, 0f, 0);
                _audit.Append(new SelectionRecord(_attemptSeed, _rt.BossIdHash, phase.Index, in wait, 0, in s));
                EnterReposition(RepositionGoal.Approach, tick);
                return;
            }

            if (_autonomySuppressed) return;

            SelectionResult r = BossBrain.Select(in s, phase, _rt.Branches, _pool, in _rt.Tuning, _rng, _weightScratch, _rejectScratch);
            int hash = r.HasBranch ? _rt.Branches[r.BranchIndex].IdHash : 0;
            _audit.Append(new SelectionRecord(_attemptSeed, _rt.BossIdHash, phase.Index, in r, hash, in s));
            if (r.HasBranch)
            {
                Freeze(in r, in s);
            }
            else if (_state == BossState.Acquire)
            {
                EnterReposition(r.Reposition == RepositionGoal.None ? phase.DefaultReposition : r.Reposition, tick, r.RepositionDistanceMetres);
            }
        }

        /// <summary>Telegraph entry: the branch becomes immutable, cooldown starts, token leased, projectiles reserved, cues emitted (A4 §3.2).</summary>
        private void Freeze(in SelectionResult r, in SelectionSnapshot s)
        {
            long tick = s.Tick;
            BranchRuntime b = _rt.Branches[r.BranchIndex];
            if (b.Steps == null || b.Steps.Length == 0)
            {
                // the validator refuses stepless branches at load; a hand-built runtime that slipped through cannot be telegraphed
                EnterReposition(RepositionGoal.Approach, tick);
                return;
            }
            int totalTicks = 0;
            for (int i = 0; i < b.Steps.Length; i++) totalTicks += b.Steps[i].GapBeforeTicks + b.Steps[i].BodyTicks;
            long expectedEnd = tick + totalTicks + (b.Steps.Length > 0 ? b.Steps[b.Steps.Length - 1].RecoveryTicks : 0);
            if (b.RequiresCommitToken && !_token.TryAcquire(_id, tick, expectedEnd, b.IdHash))
            {
                // schedule-time guarantee: the brain already filtered on CommitTokenHeld; a refusal here means the coordinator changed its mind this tick.
                EnterReposition(RepositionGoal.Retreat, tick);
                return;
            }
            int projectiles = b.TotalProjectiles;
            if (projectiles > 0 && !_projectiles.TryReserve(projectiles, b.UsesPeakBudget))
            {
                _token.Release(_id, tick);
                EnterReposition(RepositionGoal.Retreat, tick);
                return;
            }

            _current = new BranchInstance(r.BranchIndex, b.IdHash, b.Steps.Length, r.Reason, tick, tick, r.RngStateBefore, r.RngDraw, s.ComputeHash());
            _currentRuntime = b;
            _stepIndex = 0;
            _stepActive = false;
            _lastExecutedStep = -1;
            _lastCancel = BranchCancelReason.None;
            _pool.MarkUsed(r.BranchIndex, tick, b.CooldownTicks);
            if (b.Has(BranchTag.HealPunish) && BossBrain.HealPunishEligible(in s, in _rt.Tuning)) NoteHealPunish(tick);

            SelectionRecord latest;
            if (_audit.TryGetLatest(out latest)) _audit.ReplaceLatest(latest.WithTellStart(tick));

            SetState(BossState.Telegraph, tick, StaggerKind.Break, false);
            _stepVoiced = false;
            if (_publisher != null)
            {
                _publisher.Publish(new TelegraphStarted(tick, _id, b.Steps[0].AttackIdHash, tick, b.CueId, s.BossPosition, b.AccessibilityTag, b.CueSeverity));
            }
            PublishVoice(b.Steps[0], b, s.BossPosition, tick);
            if (_listener != null) _listener.OnBranchFrozen(in _current, b, in s);
        }

        /// <summary>
        /// WAVE H / H4, for H3 — THE BOSS'S VOICE, PUBLISHED WHERE IT CAN ACTUALLY BE HEARD.
        ///
        /// <see cref="BossAudioCue"/> had exactly one publisher in the project, the practice dummy, so the shipping
        /// boss made none of its own sounds; and the step's authored audio cue reached only the Combat catalog row,
        /// where `AttackDefinition.AudioCue` is read by the validator and by nothing that plays anything.
        ///
        /// Two things this does that <see cref="TelegraphStarted"/> structurally cannot:
        ///   1. it is ADDITIVE. TelegraphStarted carries the branch's ACCESSIBILITY cue, and A4 §9 requires six of
        ///      Morrowfang's eleven branches to set that to the shared `floorcue.broken_ring`. Those six could
        ///      therefore never announce themselves in the boss's own voice - the pulse was all there was. Nothing here
        ///      touches or weakens that cue; the voice plays beside it.
        ///   2. it reaches MID-BRANCH steps. TelegraphStarted fires once, at branch freeze, so a sound authored on a
        ///      later step (Broken Toll's `collar_break`, the shard volley's own fracture) could never arrive at all.
        ///      This fires at each step's own tell start - and, for a step whose authored condition fails, never,
        ///      which is right: a cue for a swing that was withdrawn would be a tell that lies.
        ///
        /// The caption key is deliberately empty. <see cref="CaptionLine"/> falls back to the cue id, which is already
        /// a readable phrase ("morrowfang.cue.collar_break"); inventing a localisation key here would name a string
        /// table entry that does not exist, which is the same silent-failure shape as the cue ids themselves were.
        /// </summary>
        private void PublishVoice(StepRuntime step, BranchRuntime branch, Vector3 bossPosition, long tick)
        {
            _stepVoiced = true;
            if (_publisher == null || step == null || string.IsNullOrEmpty(step.VoiceCueId)) return;
            CueSeverity severity = branch != null ? branch.CueSeverity : CueSeverity.Medium;
            _publisher.Publish(new BossAudioCue(tick, _id, step.VoiceCueId, bossPosition, false, "", severity));
        }

        private void TickTelegraph(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            StepRuntime step0 = _currentRuntime.Steps[0];
            if (tick - _stateEnteredTick >= step0.TellTicks)
            {
                _stepStartTick = tick;               // step 0 body begins where its tell ends
                SetState(BossState.Attack, tick, StaggerKind.Break, false);
                TickAttack(in s);                    // active window may start at offset 0
            }
        }

        private void TickAttack(in SelectionSnapshot s)
        {
            long tick = s.Tick;
            StepRuntime step = _currentRuntime.Steps[_stepIndex];
            // step 0's tell ran in Telegraph; later steps carry gapBefore + their own tell inside Attack (frozen timings)
            int lead = _stepIndex == 0 ? 0 : step.GapBeforeTicks + step.TellTicks;
            long bodyStart = _stepStartTick + lead;

            // Wave H / H4: a later step announces itself at ITS OWN tell start, which is after its authored gap. Step 0
            // was announced at Telegraph entry, so this only ever fires for _stepIndex > 0.
            if (!_stepVoiced && tick >= _stepStartTick + step.GapBeforeTicks)
                PublishVoice(step, _currentRuntime, s.BossPosition, tick);

            long activeStart = bodyStart + step.ActiveStartTicks;
            long activeEnd = bodyStart + step.ActiveEndTicks;

            if (!_stepActive && tick >= activeStart && tick < activeEnd)
            {
                _stepActive = true;
                _instanceSequence++;
                _activeInstance = AttackInstanceId.Mint(_id, _instanceSequence);
                _lastExecutedStep = _stepIndex;
                if (_listener != null) _listener.OnStepActiveStart(_stepIndex, step, _activeInstance, tick);
            }
            if (tick >= activeEnd)
            {
                if (_stepActive)
                {
                    _stepActive = false;
                    if (_listener != null) _listener.OnStepActiveEnd(_stepIndex, step, _activeInstance, tick);
                    _activeInstance = AttackInstanceId.None;
                }
                else if (_lastExecutedStep != _stepIndex)
                {
                    // zero-length active window (never authored; validator forbids) — count the step as executed anyway
                    _lastExecutedStep = _stepIndex;
                }
                AdvanceStep(tick, in s);
            }
        }

        /// <summary>
        /// WAVE H / H4 - WHY A MIDDLE LINK CAN FAIL (H-R3 R5/R6).
        ///
        /// A DS3 string is `opener -> N x repeat -> final`, and every middle link carries BOTH a success distance and a
        /// success ANGLE of 90 degrees while the finisher carries 180 - i.e. nothing. That pair is the whole mechanism
        /// by which a string self-terminates: roll out of the cone and the middles withdraw, but the finisher always
        /// comes out, which is how the player learns to read "it's ending" without a tutorial.
        ///
        /// The angle is read from the same committed snapshot as the distance, once, at the step's scheduled start
        /// (A4 §3.1). It is the player's bearing from the boss's CURRENT facing, so a player who circles behind a
        /// committed hound drops out of the string exactly as one who runs does.
        /// </summary>
        private static bool StepConditionHolds(StepRuntime step, in SelectionSnapshot s)
        {
            switch (step.Condition)
            {
                case StepConditionKind.PlayerInDistanceBand:
                    return s.HasPlayer && InBand(step, in s);
                case StepConditionKind.PlayerInCone:
                    return s.HasPlayer && InCone(step, in s);
                case StepConditionKind.PlayerInBandAndCone:
                    return s.HasPlayer && InBand(step, in s) && InCone(step, in s);
                default:
                    return true;
            }
        }

        private static bool InBand(StepRuntime step, in SelectionSnapshot s)
        {
            return s.Distance >= step.ConditionMin && s.Distance <= step.ConditionMax;
        }

        private static bool InCone(StepRuntime step, in SelectionSnapshot s)
        {
            float half = step.ConditionAngleHalfWidthDegrees;
            if (half <= 0f) return false;
            if (half >= 180f) return true;
            float ang = s.SignedAngleDegrees < 0f ? -s.SignedAngleDegrees : s.SignedAngleDegrees;
            return ang <= half;
        }

        /// <summary>Move to the next step whose authored condition holds (read once, at the step's scheduled start, from the committed snapshot — A4 §3.1); Recover after the last.</summary>
        private void AdvanceStep(long tick, in SelectionSnapshot s)
        {
            while (_stepIndex + 1 < _currentRuntime.Steps.Length)
            {
                _stepIndex++;
                _stepStartTick = tick;
                _stepVoiced = false;
                if (StepConditionHolds(_currentRuntime.Steps[_stepIndex], in s)) return;
                // condition failed: the step is skipped (its projectiles were reserved at freeze; give them back)
                if (_currentRuntime.Steps[_stepIndex].ProjectileCount > 0) _projectiles.CancelReservation(_currentRuntime.Steps[_stepIndex].ProjectileCount);
            }
            // last step done → Recover with the last executed step's recovery (honest recovery, spec §15.6)
            StepRuntime last = _currentRuntime.Steps[_lastExecutedStep < 0 ? _currentRuntime.Steps.Length - 1 : _lastExecutedStep];
            _recoverTicks = last.RecoveryTicks;
            SelectionRecord latest;
            if (_audit.TryGetLatest(out latest)) _audit.ReplaceLatest(latest.WithRecoverStart(tick));
            if (_listener != null) _listener.OnBranchCompleted(in _current, tick);
            SetState(BossState.Recover, tick, StaggerKind.Break, false);
        }

        private void ExitRecover(long tick)
        {
            int gapTicks = _rt.Pacing.MinNeutralGapTicks;
            if (_current.IsValid)
            {
                _prevBranchIndex = _lastBranchIndex;
                _lastBranchIndex = _current.BranchIndex;
                _lastGroupHash = _currentRuntime.GroupHash;
                // WAVE G / G2. The cooldown is re-armed HERE, from the tick the branch actually ended, not from the
                // tick it was committed: see BranchPool.ArmCooldownFrom. Until this line existed, a branch's own
                // duration ate its own cooldown (foreclaw_rake kept 0.35 s of 2.0 s; bell_jaw_snap 0.48 s of 1.6 s),
                // so at melee range the same two branches simply traded places for the whole fight.
                if (_rt.Pacing.CooldownArmsAtRecoveryEnd) _pool.ArmCooldownFrom(_current.BranchIndex, tick, _currentRuntime.CooldownTicks);
                // And the punish class the branch has always carried finally decides what it owes the player.
                gapTicks = _rt.Pacing.NeutralGapTicksFor(_currentRuntime.Punish);
                _branchesSinceRest++;
                // WAVE H / H4. One independent roll against this branch's own "back off now" probability (H-R3 R18).
                RollRest(_currentRuntime, tick);
                _token.Release(_id, tick);
            }
            _lastAttackEndedTick = tick;
            _current = BranchInstance.None;
            _currentRuntime = null;
            _stepIndex = -1;
            _stepActive = false;
            _activeInstance = AttackInstanceId.None;
            if (_pendingTransition) EnterPhaseTransition(tick);
            else EnterAcquire(tick, gapTicks);
        }

        private void CancelBranch(BranchCancelReason reason, long tick, bool countAsUsed)
        {
            if (_stepActive)
            {
                _stepActive = false;
                if (_listener != null) _listener.OnStepActiveEnd(_stepIndex, _currentRuntime.Steps[_stepIndex], _activeInstance, tick);
            }
            _activeInstance = AttackInstanceId.None;
            int leftover = 0;
            for (int i = _stepIndex < 0 ? 0 : _stepIndex; i < _currentRuntime.Steps.Length; i++) leftover += _currentRuntime.Steps[i].ProjectileCount;
            if (leftover > 0) _projectiles.CancelReservation(leftover);
            SelectionRecord latest;
            if (_audit.TryGetLatest(out latest)) _audit.ReplaceLatest(latest.WithCancel(reason, tick, _stepIndex));
            _lastCancel = reason;
            if (_listener != null) _listener.OnBranchCancelled(reason, _stepIndex, tick);
            if (countAsUsed)
            {
                _prevBranchIndex = _lastBranchIndex;
                _lastBranchIndex = _current.BranchIndex;
                _lastGroupHash = _currentRuntime.GroupHash;
                _lastAttackEndedTick = tick;
                // A cancel that counts as a use ends the branch here, so its cooldown runs from here for the same
                // reason ExitRecover's does. Break and Impact deliberately do NOT count toward the rest beat: the boss
                // being knocked out of an attack is already the player's beat, and counting it would spend the rest
                // the player just earned.
                if (_rt.Pacing.CooldownArmsAtRecoveryEnd) _pool.ArmCooldownFrom(_current.BranchIndex, tick, _currentRuntime.CooldownTicks);
                // ...and for the same reason it does not count toward the rest, a cancelled branch does not ROLL one:
                // the boss being knocked out of an attack is already the player's beat, and a spacing act on top of it
                // would spend a beat the player earned. The RNG stream is untouched here, which is why RollRest is not
                // called with "draw anyway" - a cancel is not a branch END in the sense R18 rolls for.
                _pendingRest = RestKind.None;
                _pendingRestTicks = 0;
            }
            _current = BranchInstance.None;
            _currentRuntime = null;
            _stepIndex = -1;
        }

        private void EndStaggerOrRiposteIfAny(long tick)
        {
            if (_state == BossState.RiposteWindow)
            {
                _break.EndRiposte(tick);
                if (_publisher != null) _publisher.Publish(new BreakEnded(tick, _id, (float)((tick - _stateEnteredTick) * Sim.FixedDeltaD)));
            }
            _break.SetExternalLock(_pendingTransition);
        }

        private void EnterAcquire(long tick, int neutralGapTicks)
        {
            _nextDecisionAllowedTick = tick + neutralGapTicks;
            _nextDecisionTick = tick;
            SetState(BossState.Acquire, tick, StaggerKind.Break, false);
        }

        private void EnterReposition(RepositionGoal goal, long tick, float desiredDistanceMetres = -1f)
        {
            if (_state != BossState.Reposition) SetState(BossState.Reposition, tick, StaggerKind.Break, false);
            if (_listener != null) _listener.OnRepositionRequested(goal, desiredDistanceMetres, tick);
        }

        private void EnterPhaseTransition(long tick)
        {
            int next = _phase + 1;
            if (next >= _rt.Phases.Length) { _pendingTransition = false; EnterAcquire(tick, 0); return; }
            _break.SetExternalLock(true);
            _transitionFirstView = !_transitionSeen[next];
            _transitionSeen[next] = true;
            SetState(BossState.PhaseTransition, tick, StaggerKind.Break, false);
            if (_publisher != null)
            {
                _publisher.Publish(new ControlLock(tick, ControlLockReason.PhaseTransition));
                _publisher.Publish(new PhaseTransitionStarted(tick, _id, _rt.Phases[next].Index, _transitionFirstView));
            }
        }

        private void CompleteTransition(long tick, bool skipped)
        {
            int next = _phase + 1;
            EnterPhase(next, true, tick);
            if (_publisher != null)
            {
                _publisher.Publish(new PhaseTransitionEnded(tick, _id, _rt.Phases[next].Index, skipped));
                _publisher.Publish(new ControlReturn(tick, ControlLockReason.PhaseTransition));
            }
            EnterAcquire(tick, _rt.Pacing.PostTransitionNeutralTicks);   // control returns ≥ 0.5 s before the next tell (A4 §2.3 item 4)
        }

        private void EnterPhase(int phaseIndex, bool viaTransition, long tick)
        {
            _phase = phaseIndex;
            _phaseEnteredTick = tick;
            _breakCountThisPhase = 0;
            _pendingTransition = false;
            // A phase transition is already a long, authored beat; the rest cadence starts again on the other side of
            // it rather than firing on the phase's first attack.
            _branchesSinceRest = 0;
            _restUntilTick = long.MinValue;
            _pendingRest = RestKind.None;
            _pendingRestTicks = 0;
            if (_rt.Phases[_phase].BreakOnEnter == BreakCarryPolicy.Reset) _break.ResetMeter(tick);
            _break.SetExternalLock(false);
            if (_listener != null) _listener.OnPhaseEntered(_phase, viaTransition, tick);
        }

        /// <summary>BossHealth reports a Break so the phase's posture exit rule can count it.</summary>
        public void CountBreak()
        {
            _breakCountThisPhase++;
        }

        private void SetState(BossState to, long tick, StaggerKind stagger, bool silent)
        {
            BossState from = _state;
            // A rest beat only exists inside Reposition. Anything that yanks the boss out of it - a Break, an Impact
            // stagger, a phase transition, death, a reset - ends it, and ends it HERE rather than leaving a tick stamp
            // that would fire the moment the boss next repositioned for an unrelated reason. Mirrors the motor's own
            // ClearGoal in BossEncounter.OnStateChanged.
            if (to != BossState.Reposition) _restUntilTick = long.MinValue;
            // A pending rest belongs to the branch that rolled it. Anything that ends the encounter's continuity -
            // death, a phase transition, a reset - drops it rather than letting it fire on the far side of a beat that
            // has nothing to do with it.
            if (to == BossState.Death || to == BossState.PhaseTransition || to == BossState.Dormant || to == BossState.EncounterComplete)
            {
                _pendingRest = RestKind.None;
                _pendingRestTicks = 0;
            }
            _state = to;
            _stateEnteredTick = tick;
            if (silent) return;
            if (_publisher != null) _publisher.Publish(new BossStateChanged(tick, _id, from, to, stagger));
            if (_listener != null) _listener.OnStateChanged(from, to, stagger, tick);
        }
    }

    /// <summary>Per-attempt RNG stream derivation. Mirrors Contracts XorShift128.FromIndex so reseeding a boxed ICombatRng lands on the same state.</summary>
    public static class SeedDerivation
    {
        public const uint SelectionStream = 0u;
        public const uint CosmeticStream = 1u;

        public static uint ForStream(uint attemptSeed, uint stream) => attemptSeed ^ (stream * 0x9E3779B9u) ^ 0x6A09E667u;
    }
}
