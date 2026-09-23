// Bellwrought.Presentation — Animator driver for the target (Practice Effigy / boss). Presentation only: it reads the
// event bus and the target's ICombatant face, and it never reads the boss state machine back or writes to it.
//
// WAVE F (F-1). Before this pass the component existed and was attached to NOTHING — zero prefabs, zero scenes — so
// every hit the player landed was absorbed by a body that had never moved. Three things were missing and are here now:
//
//   1. IT NEVER SUBSCRIBED IN THE ARENA. OnEnable gave up when context.Events was null, and in the shipped arena it IS
//      null at OnEnable: the SimulationDriver lives in the Bootstrap scene and ArenaSceneRoot injects it later. The
//      subscription is now retried until the bus exists, which is the difference between working in the Lab only and
//      working in the game.
//   2. BOSS STATES ARE NOT THE WHOLE ANIMATION. A boss state machine holds BossState.Attack across every step of a
//      multi-step branch, so a state-name Animator can only ever play one clip for a two-ring Collar Toll. The clip
//      SCHEDULE (below) is authored by the prefab generator off the same branch data the machine schedules from, keyed
//      by the step-0 attack id that TelegraphStarted already carries, and re-synced by HitboxActivated so a skipped or
//      cancelled step corrects itself instead of drifting.
//   3. THE TARGET NEVER ACKNOWLEDGED A HIT. See the reaction policy below.
//
// THE REACTION POLICY, stated because it is a design position and not an oversight.
// `BossHealth.HasHyperarmorAgainst` returns true for every interrupt class, so CombatResolver collapses every ordinary
// hit on a boss to ReactionKind.None before ApplyReaction is called. That is correct and is kept: a hound that staggers
// out of its own lunge because you tapped it is not a Souls boss, and A4 §0 already ruled that boss interrupts are
// Break / Impact / Death only. What was NOT defensible is that nothing visible happened at all. So there are three
// tiers, and only the first one is new:
//
//   ordinary hit   -> a DIRECTIONAL head-and-collar recoil on a MASKED layer (hurt_front / _left / _right chosen from
//                     the contact point). The body keeps doing what it was doing; no window moves, no i-frame appears,
//                     nothing in the simulation is touched. Weight scales with interrupt class (Light 0.55, Medium
//                     0.80, Heavy 1.00) and a refractory keeps a light chain reading as separate nods.
//   Impact stagger -> morrowfang_hurt_heavy on the BASE layer. The simulation really has stopped the boss here
//                     (BossStateMachine.NotifyImpact), so a full-body reaction is honest.
//   Break          -> break_enter -> break_loop -> break_recover, the authored three-clip Break, also on the base
//                     layer, driven by BossStateChanged(Stagger/RiposteWindow) and BreakEnded.
//
// Everything above is animation. No particle, hit-stop, shake, zoom or darkness is requested from here.
//
// ================================================================ WAVE H (lane H2, SOULSLIKE_SPEC §5)
//
// Two things were wrong with the policy above, and only with the policy — the layer, the mask and the clips were all
// correct and all shipped.
//
//   1. IT WAS ONE CLIP AT THREE BLEND WEIGHTS. `WeightFor(InterruptClass)` put a 20-damage glaive jab at 0.55 and a
//      96-Break maul heavy at 0.80 — a 25% change on 24 of 63 bones, for the same 19-tick clip. The attack did not
//      select the victim's reaction; it scaled one. FromSoft's `dmgLevel` selects WHICH damage motion plays, and its
//      KNOCKBACK_PARAM_ST gives each class its own hold time and decay time. Both now exist, in `VictimReaction`:
//      the tier is read off the hit's APPLIED Break damage against two spec-pinned anchors, and each tier carries its
//      own (weight, hold, decay). The middle tier is bit-identical to what shipped.
//
//   2. `morrowfang_hurt_heavy` — 42 ticks, FULL BODY, authored, in the build, mapped — was reachable only by the boss
//      running into a wall. `StaggerKind.Impact` has exactly two publishers and both are MorrowfangDriver's wall
//      collision. A Stagger-tier player hit now plays the SAME authored clip through the SAME state table row
//      (`ClipForState(Stagger, Impact)`), so nothing is hard-coded and every later warden inherits it for free.
//
// THE RULE IN `Docs/PLAYING.md` IS KEPT, AND IS THE REASON FOR THE TWO GATES BELOW: "a souls boss should not stagger
// from every tap". A full-body reaction is presentation only — no state moves, no window moves, no hurtbox moves
// (Morrowfang's hurtboxes and attack tracks are rigid to BossMotor's pose, BossEncounter.cs:439-451, not to the clip)
// — and it is refused whenever it would lie:
//
//   * NEVER WHILE THE BOSS IS COMMITTED. Telegraph and Attack keep the masked reaction, because the body playing a
//     hurt clip while its hitbox is open would hide a tell the player is reading. That is hyperarmor, and it is what
//     DS3 does. A Stagger-grade blow the body refuses still gets the hardest masked reaction there is.
//   * CANCELLED THE INSTANT THE BOSS COMMITS. If a tell starts mid-reaction the tell wins, on its own frame.
//   * LOCKED OUT for its own clip length after it ends, so the animal cannot be held down by a maul chain.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class TargetAnimationDriver : MonoBehaviour
    {
        /// <summary>One authored clip for one attack step, with the contact frame the re-sync path aligns to.</summary>
        [Serializable]
        public struct AttackClipRow
        {
            public int attackIdHash;
            public int stateHash;
            /// <summary>Inclusive first active frame inside the clip, 60 fps; -1 when the clip has no authored window.</summary>
            public int contactTick;
            public int ticks;
            public string clip;
        }

        /// <summary>One step of one branch: play <see cref="stateHash"/> at <see cref="startTick"/> ticks after the tell began.</summary>
        [Serializable]
        public struct BranchStepRow
        {
            /// <summary>The branch's step-0 attack id hash — the key TelegraphStarted carries.</summary>
            public int branchKeyHash;
            public int attackIdHash;
            public int stateHash;
            public int startTick;
            public string clip;
        }

        /// <summary>A body clip played for a BossState (and, for Stagger, for a StaggerKind).</summary>
        [Serializable]
        public struct StateClipRow
        {
            public int stateHash;
            public string clip;
            /// <summary>True when entering this state must NOT interrupt whatever is already playing (Recover lives inside the attack clip).</summary>
            public bool holdsPrevious;
        }

        [SerializeField] private PresentationContext context;
        [SerializeField] private Animator animator;
        [SerializeField] private int layer = 0;

        [Header("Authored by MorrowfangPrefabGenerator (empty = plain state-name driving)")]
        [SerializeField] private AttackClipRow[] attackClips = Array.Empty<AttackClipRow>();
        [SerializeField] private BranchStepRow[] branchSteps = Array.Empty<BranchStepRow>();
        [SerializeField] private StateClipRow[] stateClips = Array.Empty<StateClipRow>();

        [Header("Reaction layer (masked; 0 disables the ordinary-hit acknowledgement)")]
        [SerializeField] private int reactionLayer = -1;
        [SerializeField] private int reactionFrontHash;
        [SerializeField] private int reactionLeftHash;
        [SerializeField] private int reactionRightHash;
        [SerializeField] private int reactionTicks = 19;
        [Tooltip("Combat seconds between two acknowledgements; a light chain reads as separate nods, not a blur.")]
        [SerializeField] private float reactionRefractorySeconds = 0.22f;
        [Tooltip("The authored get-up clip played when the riposte window closes (BreakEnded).")]
        [SerializeField] private string breakRecoverClip = "";

        [Header("Full-body hit reaction (Wave H: the attack selects the reaction)")]
        [Tooltip("Applied Break damage at which one blow stops being a tap. Morrowfang: BreakRecoveryPerSecond = 30 (§16.4).")]
        [SerializeField] private float joltBreakDamage = VictimReaction.JoltBreakDamage;
        [Tooltip("Applied Break damage at which the whole animal moves. Morrowfang: 30/s x the 3.2 s recovery delay = 96 (§16.4).")]
        [SerializeField] private float staggerBreakDamage = VictimReaction.StaggerBreakDamage;
        [Tooltip("Ticks after a full-body reaction ENDS before another may start. 0 = the reaction clip's own length.")]
        [SerializeField] private int bodyReactionLockoutTicks = 0;
        [Tooltip("Fallback length of the full-body hurt clip when it cannot be measured off the controller. morrowfang_hurt_heavy = 42.")]
        [SerializeField] private int bodyReactionFallbackTicks = 42;

        [Header("Locomotion")]
        [SerializeField] private string speedParameter = "Speed";
        [Tooltip("Metres/second the visual root must move before the locomotion blend leaves its idle sample.")]
        [SerializeField] private float speedDeadzone = 0.12f;

        private IDisposable _stateSub, _hitSub, _breakSub, _breakEndSub, _telegraphSub, _hitboxSub;
        private CombatantId _targetId;
        private int _missingStateWarnings;
        private bool _subscribed;
        private int _speedHash;

        // schedule
        private int _scheduleFirst = -1, _scheduleCount, _scheduleIndex;
        private long _scheduleStartTick;
        private int _playingAttackHash;

        // reaction
        private long _reactionStartTick = long.MinValue;
        private VictimReactionSpec _reactionSpec;

        // full-body reaction (Wave H)
        // Seeded to Acquire, not Dormant: the driver can subscribe after the boss has already entered a state (the
        // arena injects the bus late and TrySubscribe retries), and a boss that cannot be damaged - Dormant, Intro,
        // PhaseTransition, Death - never produces a HitLanded to reach this code in the first place.
        private BossState _bossState = BossState.Acquire;
        private StaggerKind _bossStagger = StaggerKind.Break;
        private long _bodyReactionStartTick = long.MinValue;
        private long _bodyReactionLockUntilTick = long.MinValue;
        private int _bodyReactionTicks;
        private int _bodyClipTicksCache = -1;

        // locomotion
        private Vector3 _lastPosition;
        private bool _hasLastPosition;
        private float _smoothedSpeed;

        public int AttackClipCount => attackClips != null ? attackClips.Length : 0;
        public int BranchStepCount => branchSteps != null ? branchSteps.Length : 0;
        public int StateClipCount => stateClips != null ? stateClips.Length : 0;
        public bool HasReactionLayer => reactionLayer > 0;
        /// <summary>Read-only views for tests and diagnostics; the generator is the only writer.</summary>
        public System.Collections.Generic.IReadOnlyList<AttackClipRow> AttackClips => attackClips;
        public System.Collections.Generic.IReadOnlyList<BranchStepRow> BranchSteps => branchSteps;
        public System.Collections.Generic.IReadOnlyList<StateClipRow> StateClips => stateClips;
        public string BreakRecoverClipName => breakRecoverClip;
        public int ReactionLayerIndex => reactionLayer;
        public int ReactionClipTicks => reactionTicks;
        public float ReactionRefractorySeconds => reactionRefractorySeconds;
        public string LocomotionParameter => speedParameter;

        // ---- Wave H diagnostics. Every one of these is read by the EditMode tests and by nothing at runtime; they
        // exist so "the boss's body moved" is a measurement rather than a claim.
        /// <summary>The tier the last acknowledged hit produced.</summary>
        public VictimReactionTier LastReactionTier { get; private set; }
        /// <summary>Masked head-and-collar acknowledgements played since Bind.</summary>
        public int MaskedReactionsPlayed { get; private set; }
        /// <summary>Full-body reactions played since Bind — the count that was structurally zero before Wave H.</summary>
        public int BodyReactionsPlayed { get; private set; }
        /// <summary>Stagger-grade blows the body refused (committed, locked out, or no authored clip).</summary>
        public int BodyReactionsRefused { get; private set; }
        /// <summary>Full-body reactions cut short because the boss committed to an attack.</summary>
        public int BodyReactionsCancelled { get; private set; }
        public bool BodyReactionPlaying => _bodyReactionStartTick != long.MinValue;
        /// <summary>The authored clip a full-body hit reaction plays — the same row StaggerKind.Impact reads.</summary>
        public string BodyReactionClip => ClipForState(BossState.Stagger, StaggerKind.Impact) ?? "";
        public float JoltBreakDamage => joltBreakDamage;
        public float StaggerBreakDamage => staggerBreakDamage;

        /// <summary>The clip a BossState (and, for Stagger, a StaggerKind) plays; "" when the row says to hold the previous clip.</summary>
        public string ClipForStateOrEmpty(BossState state, StaggerKind stagger)
        {
            string clip = ClipForState(state, stagger);
            return clip ?? null;
        }
        /// <summary>Diagnostics / tests: how many times HitboxActivated had to correct the schedule.</summary>
        public int ScheduleResyncs { get; private set; }
        public bool ScheduleRunning => _scheduleFirst >= 0;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            _speedHash = string.IsNullOrEmpty(speedParameter) ? 0 : Animator.StringToHash(speedParameter);
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        /// <summary>
        /// The arena injects the SimulationDriver into PresentationContext AFTER this component's OnEnable (the driver
        /// is cross-scene, B1 additive load), so a one-shot subscription in OnEnable silently produced a boss that
        /// never animated in the shipped scene and animated fine in the Lab. Retried until the bus exists.
        /// </summary>
        private bool TrySubscribe()
        {
            if (_subscribed) return true;
            if (context == null || context.Events == null) return false;
            _targetId = context.TargetId;
            _stateSub = context.Events.Subscribe<BossStateChanged>(OnBossState);
            _hitSub = context.Events.Subscribe<HitLanded>(OnHit);
            _breakSub = context.Events.Subscribe<BreakOccurred>(OnBreak);
            _breakEndSub = context.Events.Subscribe<BreakEnded>(OnBreakEnded);
            _telegraphSub = context.Events.Subscribe<TelegraphStarted>(OnTelegraph);
            _hitboxSub = context.Events.Subscribe<HitboxActivated>(OnHitboxActivated);
            _subscribed = true;
            return true;
        }

        private void Unsubscribe()
        {
            if (_stateSub != null) { _stateSub.Dispose(); _stateSub = null; }
            if (_hitSub != null) { _hitSub.Dispose(); _hitSub = null; }
            if (_breakSub != null) { _breakSub.Dispose(); _breakSub = null; }
            if (_breakEndSub != null) { _breakEndSub.Dispose(); _breakEndSub = null; }
            if (_telegraphSub != null) { _telegraphSub.Dispose(); _telegraphSub = null; }
            if (_hitboxSub != null) { _hitboxSub.Dispose(); _hitboxSub = null; }
            _subscribed = false;
        }

        private void Update()
        {
            if (!_subscribed) TrySubscribe();
            if (animator == null) return;
            ICombatClock clock = context != null ? context.Clock : null;
            animator.speed = clock != null ? clock.Rate : 1f;
            if (_targetId.IsNone && context != null) _targetId = context.TargetId;
            long tick = clock != null ? clock.Tick : 0L;
            AdvanceSchedule(tick);
            AdvanceReaction(tick);
            AdvanceBodyReaction(tick);
            DriveLocomotion();
        }

        private bool IsTarget(CombatantId id)
        {
            return _targetId.IsNone || id == _targetId;
        }

        private bool Ready => animator != null && animator.runtimeAnimatorController != null;

        // ---------------------------------------------------------------- body states

        private void OnBossState(BossStateChanged e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            _bossState = e.To;
            _bossStagger = e.Stagger;
            // A full-body hit reaction is a presentation overlay on dead time. The moment the simulation gives the
            // body something real to do - a tell, a swing, a Break, a death - that wins on its own frame.
            if (_bodyReactionStartTick != long.MinValue)
            {
                bool committing = e.To == BossState.Telegraph || e.To == BossState.Attack;
                if (committing) BodyReactionsCancelled++;
                EndBodyReaction(e.Tick, false);
            }

            // With a clip schedule authored, Telegraph and Attack belong to TelegraphStarted / HitboxActivated: the
            // machine holds BossState.Attack across every step and a state-name fade here would flatten the branch to
            // one clip and fight the schedule on the same frame SetState published it.
            if (branchSteps != null && branchSteps.Length > 0 && (e.To == BossState.Telegraph || e.To == BossState.Attack)) return;
            if (e.To != BossState.Telegraph && e.To != BossState.Attack) ClearSchedule();

            // An AUTHORED row that holds its previous clip is an empty string (BossState.Recover: "the recovery is
            // authored INSIDE the branch-ending step's clip"). It has to be tested before the empty-clip fall-through,
            // or an authored "play nothing" is indistinguishable from "no row at all" and falls into the state-name
            // path, which warns three times per encounter about a state that was never meant to exist.
            if (HoldsPrevious(e.To, e.Stagger)) return;
            string clip = ClipForState(e.To, e.Stagger);
            if (!string.IsNullOrEmpty(clip))
            {
                CrossFade(Animator.StringToHash(clip), 0.08f, layer, 0f, clip);
                return;
            }

            int stateHash = AnimHashes.ForBossState(e.To);
            if (!animator.HasState(layer, stateHash))
            {
                if (_missingStateWarnings++ < 3) Debug.LogWarning("[Anim] target controller has no state named " + e.To);
                return;
            }
            animator.CrossFadeInFixedTime(stateHash, 0.05f, layer, 0f);
        }

        /// <summary>Stagger carries a StaggerKind, so one state selects two different authored reactions (Break vs Impact).</summary>
        private string ClipForState(BossState state, StaggerKind stagger)
        {
            if (stateClips == null) return null;
            int key = StateKey(state, stagger);
            for (int i = 0; i < stateClips.Length; i++) if (stateClips[i].stateHash == key) return stateClips[i].clip;
            return null;
        }

        private bool HoldsPrevious(BossState state, StaggerKind stagger)
        {
            if (stateClips == null) return false;
            int key = StateKey(state, stagger);
            for (int i = 0; i < stateClips.Length; i++) if (stateClips[i].stateHash == key) return stateClips[i].holdsPrevious;
            return false;
        }

        /// <summary>Stable key for (state, staggerKind). Shared with the generator so the table cannot drift from the reader.</summary>
        public static int StateKey(BossState state, StaggerKind stagger)
        {
            return state == BossState.Stagger ? (int)state * 16 + 1 + (int)stagger : (int)state * 16;
        }

        // ---------------------------------------------------------------- the attack clip schedule

        private void OnTelegraph(TelegraphStarted e)
        {
            if (!IsTarget(e.Boss) || !Ready || branchSteps == null || branchSteps.Length == 0) return;
            int first = -1, count = 0;
            for (int i = 0; i < branchSteps.Length; i++)
            {
                if (branchSteps[i].branchKeyHash != e.AttackIdHash) continue;
                if (first < 0) first = i;
                count++;
            }
            if (first < 0) return;
            _scheduleFirst = first;
            _scheduleCount = count;
            _scheduleIndex = 0;
            _scheduleStartTick = e.Tick;
            PlayScheduled(0, 0f);
        }

        private void AdvanceSchedule(long tick)
        {
            if (_scheduleFirst < 0) return;
            while (_scheduleIndex + 1 < _scheduleCount && tick >= _scheduleStartTick + branchSteps[_scheduleFirst + _scheduleIndex + 1].startTick)
            {
                _scheduleIndex++;
                PlayScheduled(_scheduleIndex, 0f);
            }
        }

        private void PlayScheduled(int index, float offsetSeconds)
        {
            BranchStepRow row = branchSteps[_scheduleFirst + index];
            _playingAttackHash = row.attackIdHash;
            CrossFade(row.stateHash, 0.06f, layer, offsetSeconds, row.clip);
        }

        private void ClearSchedule()
        {
            _scheduleFirst = -1;
            _scheduleCount = 0;
            _scheduleIndex = 0;
        }

        /// <summary>
        /// The correction path. A step whose authored condition failed is skipped by the machine without any event, and
        /// a cancelled branch leaves the schedule pointing at a step that will never run, so the clip the player is
        /// watching can disagree with the step that is actually swinging. HitboxActivated is the one event that names
        /// the step now opening its window, so it is used to re-align: the clip is entered at its own contact frame,
        /// which puts the animation in phase with the hit instead of restarting it.
        /// </summary>
        private void OnHitboxActivated(HitboxActivated e)
        {
            if (!IsTarget(e.Owner) || !Ready || attackClips == null || attackClips.Length == 0) return;
            if (e.AttackIdHash == _playingAttackHash) return;
            for (int i = 0; i < attackClips.Length; i++)
            {
                if (attackClips[i].attackIdHash != e.AttackIdHash) continue;
                float offset = attackClips[i].contactTick > 0 ? attackClips[i].contactTick / 60f : 0f;
                _playingAttackHash = e.AttackIdHash;
                ScheduleResyncs++;
                // Re-point the schedule at this step so the following steps keep their authored spacing.
                if (_scheduleFirst >= 0)
                {
                    for (int s = 0; s < _scheduleCount; s++)
                    {
                        if (branchSteps[_scheduleFirst + s].attackIdHash != e.AttackIdHash) continue;
                        _scheduleIndex = s;
                        _scheduleStartTick = e.Tick - branchSteps[_scheduleFirst + s].startTick - attackClips[i].contactTick;
                        break;
                    }
                }
                CrossFade(attackClips[i].stateHash, 0.04f, layer, offset, attackClips[i].clip);
                return;
            }
        }

        // ---------------------------------------------------------------- reactions

        private void OnHit(HitLanded e)
        {
            if (!IsTarget(e.Target) || !Ready) return;
            if (reactionLayer <= 0)
            {
                animator.SetTrigger(AnimHashes.Hurt);   // Practice Effigy / any target with no masked layer
                return;
            }
            if (e.HealthDamage <= 0f && e.BreakDamage <= 0f) return;   // a refused hit is not an acknowledgement
            ICombatClock clock = context != null ? context.Clock : null;
            long tick = clock != null ? clock.Tick : 0L;

            // THE ATTACK SELECTS THE REACTION. The tier comes from the hit's own applied Break against two spec-pinned
            // anchors; the victim answers only "may my whole body move right now".
            int bodyTicks = BodyReactionTicks();
            bool bodyAvailable = BodyReactionAllowed(tick) && bodyTicks > 0;
            VictimReactionSpec spec = VictimReaction.For(e.BreakDamage, e.HealthDamage, e.Severity,
                joltBreakDamage, staggerBreakDamage, bodyTicks, bodyAvailable);
            if (spec.Tier == VictimReactionTier.None) return;
            LastReactionTier = spec.Tier;
            if (spec.Tier == VictimReactionTier.Stagger && !spec.FullBody) BodyReactionsRefused++;

            if (spec.FullBody)
            {
                if (BeginBodyReaction(tick, bodyTicks)) return;
                // The authored clip is missing from this controller: fall back to the hardest masked reaction rather
                // than acknowledging a maul heavy with nothing.
                BodyReactionsRefused++;
                spec = VictimReaction.For(e.BreakDamage, e.HealthDamage, e.Severity, joltBreakDamage, staggerBreakDamage, 0, false);
            }

            // The masked refractory is the SHIPPED rule and is deliberately not applied to the full-body tier above: a
            // blow that moves the animal is not something a 0.22 s nod window may swallow.
            if (_reactionStartTick != long.MinValue && tick - _reactionStartTick < Mathf.RoundToInt(reactionRefractorySeconds * 60f)) return;
            int hash = ReactionStateFor(e.Point);
            if (hash == 0) return;
            _reactionStartTick = tick;
            _reactionSpec = spec;
            MaskedReactionsPlayed++;
            animator.SetLayerWeight(reactionLayer, spec.LayerWeight);
            animator.CrossFadeInFixedTime(hash, 0.04f, reactionLayer, 0f);
        }

        /// <summary>Which authored directional clip the contact point asks for, in the target's own frame.</summary>
        private int ReactionStateFor(Vector3 worldPoint)
        {
            ICombatant target = context != null ? context.Target : null;
            if (target == null) return reactionFrontHash;
            Vector3 local = Quaternion.Euler(0f, -target.FacingYawDegrees, 0f) * (worldPoint - target.SimPosition);
            if (Mathf.Abs(local.x) <= Mathf.Abs(local.z)) return reactionFrontHash;
            return local.x < 0f ? reactionLeftHash : reactionRightHash;
        }

        /// <summary>
        /// The masked layer's envelope, which is now DS3's pair rather than one constant with a fixed tail: the weight
        /// is flat for `HoldTicks` (`*_ContTime`) and falls linearly to zero across `DecayTicks` (`*_decTime`). The
        /// totals still sum to the clip's authored 19 ticks; only the split moves with the tier.
        /// </summary>
        private void AdvanceReaction(long tick)
        {
            if (reactionLayer <= 0 || _reactionStartTick == long.MinValue) return;
            long elapsed = tick - _reactionStartTick;
            int total = _reactionSpec.TotalTicks > 0 ? _reactionSpec.TotalTicks : reactionTicks;
            if (elapsed >= total)
            {
                animator.SetLayerWeight(reactionLayer, 0f);
                _reactionStartTick = long.MinValue;
                return;
            }
            animator.SetLayerWeight(reactionLayer, _reactionSpec.WeightAt((int)elapsed));
        }

        // ---------------------------------------------------------------- the full-body hit reaction (Wave H)

        /// <summary>
        /// May the whole animal move right now? Not while it is committed to its own swing (that is hyperarmor, and a
        /// hurt clip over an open hitbox would hide a tell), not while one is already playing, and not inside the
        /// lockout that stops a maul chain pinning it. Break, Impact, Death and the transitions own the body outright.
        /// </summary>
        private bool BodyReactionAllowed(long tick)
        {
            if (_bodyReactionStartTick != long.MinValue) return false;
            if (tick < _bodyReactionLockUntilTick) return false;
            switch (_bossState)
            {
                case BossState.Acquire:
                case BossState.Reposition:
                case BossState.Recover:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// The authored length of the full-body hurt clip, measured off the controller that is actually loaded rather
        /// than written down here. Falls back to the serialized figure (morrowfang_hurt_heavy = 42 ticks).
        /// </summary>
        private int BodyReactionTicks()
        {
            if (_bodyClipTicksCache >= 0) return _bodyClipTicksCache;
            string clip = ClipForState(BossState.Stagger, StaggerKind.Impact);
            if (string.IsNullOrEmpty(clip)) { _bodyClipTicksCache = 0; return 0; }
            int ticks = bodyReactionFallbackTicks > 0 ? bodyReactionFallbackTicks : 42;
            RuntimeAnimatorController rac = animator != null ? animator.runtimeAnimatorController : null;
            if (rac != null)
            {
                AnimationClip[] clips = rac.animationClips;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i] == null || !string.Equals(clips[i].name, clip, StringComparison.Ordinal)) continue;
                    int measured = Mathf.RoundToInt(clips[i].length * 60f);
                    if (measured > 0) ticks = measured;
                    break;
                }
            }
            _bodyClipTicksCache = ticks;
            return ticks;
        }

        /// <summary>Plays the authored full-body hurt clip on the base layer. Returns false when the controller has no such state.</summary>
        private bool BeginBodyReaction(long tick, int ticks)
        {
            string clip = ClipForState(BossState.Stagger, StaggerKind.Impact);
            if (string.IsNullOrEmpty(clip)) return false;
            int hash = Animator.StringToHash(clip);
            if (!animator.HasState(layer, hash)) return false;
            ClearSchedule();
            _playingAttackHash = 0;
            _bodyReactionStartTick = tick;
            _bodyReactionTicks = ticks;
            BodyReactionsPlayed++;
            // The masked nod is dropped: the full-body clip already moves head, neck, jaw, collar and chain, and two
            // overrides of the same 24 bones read as a twitch.
            if (reactionLayer > 0)
            {
                animator.SetLayerWeight(reactionLayer, 0f);
                _reactionStartTick = long.MinValue;
            }
            animator.CrossFadeInFixedTime(hash, 0.04f, layer, 0f);
            return true;
        }

        private void AdvanceBodyReaction(long tick)
        {
            if (_bodyReactionStartTick == long.MinValue) return;
            if (tick - _bodyReactionStartTick < _bodyReactionTicks) return;
            EndBodyReaction(tick, true);
        }

        /// <summary>
        /// Closes the reaction and arms the lockout. <paramref name="restore"/> hands the body back to whatever its
        /// current BossState asks for, through the same authored table; a state row that holds its previous clip
        /// (Recover) falls through to the locomotion row, because leaving the animator parked on the last frame of a
        /// hurt clip is how a boss ends up frozen mid-fight.
        /// </summary>
        private void EndBodyReaction(long tick, bool restore)
        {
            if (_bodyReactionStartTick == long.MinValue) return;
            long ended = _bodyReactionStartTick + _bodyReactionTicks;
            if (ended < tick) ended = tick;
            int lockout = bodyReactionLockoutTicks > 0 ? bodyReactionLockoutTicks : _bodyReactionTicks;
            _bodyReactionLockUntilTick = ended + lockout;
            _bodyReactionStartTick = long.MinValue;
            if (!restore || !Ready) return;
            string clip = ClipForState(_bossState, _bossStagger);
            if (string.IsNullOrEmpty(clip)) clip = ClipForState(BossState.Acquire, StaggerKind.Break);
            if (string.IsNullOrEmpty(clip)) return;
            CrossFade(Animator.StringToHash(clip), 0.08f, layer, 0f, clip);
        }

        private void OnBreak(BreakOccurred e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            ClearSchedule();
            if (stateClips != null && stateClips.Length > 0) return;   // BossStateChanged(Stagger/Break) carries it
            animator.SetTrigger(AnimHashes.Break);
        }

        private void OnBreakEnded(BreakEnded e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            if (!string.IsNullOrEmpty(breakRecoverClip))
            {
                CrossFade(Animator.StringToHash(breakRecoverClip), 0.08f, layer, 0f, breakRecoverClip);
                return;
            }
            animator.SetTrigger(AnimHashes.Recover);
        }

        // ---------------------------------------------------------------- locomotion

        /// <summary>
        /// The blend parameter is measured off the VISUAL root, not asked of the simulation: SimPoseInterpolator already
        /// puts the sim's motion on this transform, and presentation reading its own transform is not a back-channel.
        /// clips.json publishes each gait's authored metres/second and the blend tree's thresholds are those numbers, so
        /// a boss trotting at 4.19 m/s plays the clip authored at 4.19 m/s.
        /// </summary>
        private void DriveLocomotion()
        {
            if (_speedHash == 0 || animator == null) return;
            Vector3 p = transform.position;
            float dt = Time.deltaTime;
            float speed = 0f;
            if (_hasLastPosition && dt > 1e-5f)
            {
                Vector3 d = p - _lastPosition;
                d.y = 0f;
                speed = d.magnitude / dt;
            }
            _lastPosition = p;
            _hasLastPosition = true;
            if (speed < speedDeadzone) speed = 0f;
            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, speed, 1f - Mathf.Exp(-12f * Mathf.Max(dt, 1e-5f)));
            animator.SetFloat(_speedHash, _smoothedSpeed);
        }

        // ---------------------------------------------------------------- plumbing

        private void CrossFade(int stateHash, float fade, int onLayer, float offsetSeconds, string what)
        {
            if (!animator.HasState(onLayer, stateHash))
            {
                if (_missingStateWarnings++ < 5) Debug.LogWarning("[Anim] target controller has no state '" + what + "'");
                return;
            }
            animator.CrossFadeInFixedTime(stateHash, fade, onLayer, offsetSeconds);
        }

        public void Bind(PresentationContext ctx, Animator target)
        {
            context = ctx;
            animator = target;
            _bodyClipTicksCache = -1;
            _bossState = BossState.Acquire;
            _bossStagger = StaggerKind.Break;
            _bodyReactionStartTick = long.MinValue;
            _bodyReactionLockUntilTick = long.MinValue;
            _reactionStartTick = long.MinValue;
            LastReactionTier = VictimReactionTier.None;
            MaskedReactionsPlayed = 0;
            BodyReactionsPlayed = 0;
            BodyReactionsRefused = 0;
            BodyReactionsCancelled = 0;
            if (_subscribed) { Unsubscribe(); TrySubscribe(); }
        }

        /// <summary>Generator wiring (MorrowfangPrefabGenerator). Empty tables leave the plain state-name behaviour intact.</summary>
        public void SetClipTables(AttackClipRow[] attacks, BranchStepRow[] steps, StateClipRow[] states, string breakRecover)
        {
            attackClips = attacks ?? Array.Empty<AttackClipRow>();
            branchSteps = steps ?? Array.Empty<BranchStepRow>();
            stateClips = states ?? Array.Empty<StateClipRow>();
            breakRecoverClip = breakRecover ?? "";
            _bodyClipTicksCache = -1;   // the full-body reaction reads this table; a new table is a new answer
        }

        /// <summary>
        /// Generator seam for the Wave H ladder. Every warden after Morrowfang authors its own poise numbers, and the
        /// two anchors ARE poise numbers (`BreakRecoveryPerSecond` and that times `BreakRecoveryDelaySeconds`), so a
        /// boss generator should pass its own rather than inherit Morrowfang's. Non-positive values keep the defaults.
        /// </summary>
        public void SetReactionLadder(float joltBreak, float staggerBreak, int lockoutTicks, int bodyClipFallbackTicks)
        {
            if (joltBreak > 0f) joltBreakDamage = joltBreak;
            if (staggerBreak > 0f) staggerBreakDamage = staggerBreak;
            if (lockoutTicks >= 0) bodyReactionLockoutTicks = lockoutTicks;
            if (bodyClipFallbackTicks > 0) bodyReactionFallbackTicks = bodyClipFallbackTicks;
            _bodyClipTicksCache = -1;
        }

        /// <summary>Generator wiring for the masked acknowledgement layer; layerIndex &lt;= 0 disables it.</summary>
        public void SetReactionLayer(int layerIndex, string front, string left, string right, int ticks, float refractorySeconds)
        {
            reactionLayer = layerIndex;
            reactionFrontHash = string.IsNullOrEmpty(front) ? 0 : Animator.StringToHash(front);
            reactionLeftHash = string.IsNullOrEmpty(left) ? 0 : Animator.StringToHash(left);
            reactionRightHash = string.IsNullOrEmpty(right) ? 0 : Animator.StringToHash(right);
            reactionTicks = ticks > 0 ? ticks : 19;
            reactionRefractorySeconds = refractorySeconds;
        }

        public void SetLocomotionParameter(string parameterName)
        {
            speedParameter = parameterName ?? "";
            _speedHash = string.IsNullOrEmpty(speedParameter) ? 0 : Animator.StringToHash(speedParameter);
        }
    }
}
