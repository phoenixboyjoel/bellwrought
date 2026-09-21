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
        private float _reactionWeight;
        private int _reactionLengthTicks;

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

            // With a clip schedule authored, Telegraph and Attack belong to TelegraphStarted / HitboxActivated: the
            // machine holds BossState.Attack across every step and a state-name fade here would flatten the branch to
            // one clip and fight the schedule on the same frame SetState published it.
            if (branchSteps != null && branchSteps.Length > 0 && (e.To == BossState.Telegraph || e.To == BossState.Attack)) return;
            if (e.To != BossState.Telegraph && e.To != BossState.Attack) ClearSchedule();

            string clip = ClipForState(e.To, e.Stagger);
            if (!string.IsNullOrEmpty(clip))
            {
                int hash = Animator.StringToHash(clip);
                if (HoldsPrevious(e.To, e.Stagger)) return;
                CrossFade(hash, 0.08f, layer, 0f, clip);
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
            if (_reactionStartTick != long.MinValue && tick - _reactionStartTick < Mathf.RoundToInt(reactionRefractorySeconds * 60f)) return;

            int hash = ReactionStateFor(e.Point);
            if (hash == 0) return;
            _reactionStartTick = tick;
            _reactionLengthTicks = reactionTicks;
            _reactionWeight = WeightFor(e.Severity);
            animator.SetLayerWeight(reactionLayer, _reactionWeight);
            animator.CrossFadeInFixedTime(hash, 0.04f, reactionLayer, 0f);
        }

        /// <summary>A tap is acknowledged; a hammer is acknowledged more. Nothing here changes a window, a frame or a number.</summary>
        private static float WeightFor(InterruptClass cls)
        {
            switch (cls)
            {
                case InterruptClass.Light: return 0.55f;
                case InterruptClass.Medium: return 0.80f;
                default: return 1.00f;
            }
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

        private void AdvanceReaction(long tick)
        {
            if (reactionLayer <= 0 || _reactionStartTick == long.MinValue) return;
            long elapsed = tick - _reactionStartTick;
            if (elapsed >= _reactionLengthTicks)
            {
                animator.SetLayerWeight(reactionLayer, 0f);
                _reactionStartTick = long.MinValue;
                return;
            }
            // Ease the layer out over the clip's last 8 ticks so the head returns instead of snapping.
            const int Tail = 8;
            float w = _reactionWeight;
            if (_reactionLengthTicks > Tail && elapsed > _reactionLengthTicks - Tail)
                w *= (_reactionLengthTicks - elapsed) / (float)Tail;
            animator.SetLayerWeight(reactionLayer, w);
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
            if (_subscribed) { Unsubscribe(); TrySubscribe(); }
        }

        /// <summary>Generator wiring (MorrowfangPrefabGenerator). Empty tables leave the plain state-name behaviour intact.</summary>
        public void SetClipTables(AttackClipRow[] attacks, BranchStepRow[] steps, StateClipRow[] states, string breakRecover)
        {
            attackClips = attacks ?? Array.Empty<AttackClipRow>();
            branchSteps = steps ?? Array.Empty<BranchStepRow>();
            stateClips = states ?? Array.Empty<StateClipRow>();
            breakRecoverClip = breakRecover ?? "";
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
