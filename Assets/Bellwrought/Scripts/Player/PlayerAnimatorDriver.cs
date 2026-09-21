// Bellwrought.Player — placeholder Animator driver (split from PlayerAnimation.cs: a MonoBehaviour must live in a file named
// after the class or Unity cannot serialize it on a prefab; the generated TheUnfinished.prefab carried a missing script until
// this file existed). Presentation-only: it never writes combat truth. Retired when B6's bus-driven driver binds (D-019).
// Critic cycle 1 defect 5 (fix wave 2): the player used to stand in whatever state the controller defaulted to (the death
// clip) because nothing drove the Animator until the first *change*; and every attack was a hard Play() from frame 0, so
// moves popped in with no blend and HeavyWindup -> HeavyActive restarted the same clip mid-swing.
// Wave E, D-024f: this is also the driver that feeds the locomotion blend tree. Nothing did before — Presentation's
// PlayerAnimationDriver writes Speed/StrafeX/StrafeY/Locked every frame but is attached to no prefab and no scene, and
// the controller had no blend tree to read them, so a locked strafe played a forward run sideways.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    /// <summary>
    /// Placeholder driver: plays the Animator state named exactly like the clip (the prefab generator builds one state per
    /// clip). Presentation only: it reads PlayerStateChanged through PlayerController and never writes combat truth.
    /// Entering a state cross-fades over <see cref="attackBlend"/> (2–3 frames at 60 Hz); re-entering the clip that is
    /// already running continues it instead of restarting from frame 0.
    /// When the generator has built the 8-way locomotion blend tree it sets <see cref="UseLocomotionBlendTree"/>, and
    /// Locomotion becomes one state driven by StrafeX/StrafeY/Locked/LocomotionRate instead of an idle/run state swap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAnimatorDriver : MonoBehaviour, IPlayerAnimationDriver, IPlayerMotionCueReceiver
    {
        private static readonly int SpeedHash = Animator.StringToHash(PlayerLocomotion.ParamSpeed);
        private static readonly int StrafeXHash = Animator.StringToHash(PlayerLocomotion.ParamStrafeX);
        private static readonly int StrafeYHash = Animator.StringToHash(PlayerLocomotion.ParamStrafeY);
        private static readonly int LockedHash = Animator.StringToHash(PlayerLocomotion.ParamLocked);
        private static readonly int RateHash = Animator.StringToHash(PlayerLocomotion.ParamLocomotionRate);
        private static readonly int LocomotionStateHash = Animator.StringToHash(PlayerLocomotion.LocomotionStateName);

        [SerializeField] private Animator animator;
        [SerializeField] private float locomotionBlend = 0.08f;
        [SerializeField, Tooltip("Cross-fade into attack / reaction states, in seconds. 0.045 s ≈ 3 ticks at 60 Hz (spec §12.8 entry blend).")]
        private float attackBlend = 0.045f;
        [SerializeField, Tooltip("Set by PlayerPrefabGenerator when the controller carries the 8-way locomotion blend tree (D-024f).")]
        private bool useLocomotionBlendTree;
        [SerializeField, Tooltip("0 = apply the clips.json rate rule unclamped, which is what 'no foot slide' means. A positive value caps it: " +
                                 "the authored lateral walk is 1.375 m/s against a 4.65 m/s motor, so a full-speed locked strafe asks for 3.38x. " +
                                 "Presentation knob only — it changes cadence, never a combat number.")]
        private float maxLocomotionRate;

        private int _current;
        private PlayerState _currentState = PlayerState.Locomotion;
        private bool _locomotionMoving;
        private bool _drivenOnce;
        /// <summary>Last locomotion clips seen from PlayerController (weapon-resolved: unfinished_&lt;token&gt;_idle_loop).</summary>
        private string _idleClip = PlayerClipTable.IdleLoop;
        private string _runClip = PlayerClipTable.RunLoop;
        private float _nextEntryBlend;
        private int _turnSign;

        public Animator Animator { get { return animator; } set { animator = value; } }
        /// <summary>True once a clip has actually been driven (the player is never left in the controller's default state).</summary>
        public bool HasBeenDriven => _drivenOnce;
        public int CurrentStateHash => _current;
        /// <summary>Generator-set: the controller's Locomotion state carries the blend tree, so idle/run are no longer separate states.</summary>
        public bool UseLocomotionBlendTree { get { return useLocomotionBlendTree; } set { useLocomotionBlendTree = value; } }
        public float MaxLocomotionRate { get { return maxLocomotionRate; } set { maxLocomotionRate = value; } }

        private void Start()
        {
            // Defence in depth: if nothing has driven a clip by the first frame, stand in the idle rather than in whatever
            // state the controller happens to default to.
            if (!_drivenOnce) PlayIdle();
        }

        public void OnStateEntered(PlayerState state, string clipName, int durationTicks, bool loop, long tick)
        {
            // Taken and cleared before any early return, so an authored blend can never leak into a later state entry.
            float entryBlend = _nextEntryBlend;
            _nextEntryBlend = 0f;
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(clipName)) return;
            if (state == PlayerState.Locomotion)
            {
                if (PlayerClipTable.IsRunLoop(clipName)) { _runClip = clipName; _locomotionMoving = true; }
                else { _idleClip = clipName; _locomotionMoving = false; }
                if (useLocomotionBlendTree && animator.HasState(0, LocomotionStateHash))
                {
                    // One state for the whole ground plane; StrafeX/StrafeY pick the pose, LocomotionRate the cadence.
                    if (_drivenOnce && _current == LocomotionStateHash) return;
                    _current = LocomotionStateHash;
                    _currentState = state;
                    _drivenOnce = true;
                    animator.CrossFadeInFixedTime(LocomotionStateHash, locomotionBlend, 0, 0f);
                    return;
                }
            }
            int hash = Animator.StringToHash(clipName);
            if (!animator.HasState(0, hash))
            {
                // A per-weapon clip B4 has not delivered: fall back to the weapon-independent idle rather than freezing.
                if (state != PlayerState.Locomotion) return;
                hash = Animator.StringToHash(PlayerClipTable.IdleLoop);
                if (!animator.HasState(0, hash)) return;
            }
            // HeavyWindup -> HeavyActive (and Art parts that share one clip) must not restart the swing from frame 0.
            if (_drivenOnce && hash == _current && state != _currentState && IsStillPlaying(hash))
            {
                _currentState = state;
                return;
            }
            _current = hash;
            _currentState = state;
            _drivenOnce = true;
            _turnSign = 0;   // a real state entry supersedes any pivot cue
            float blend = state == PlayerState.Locomotion ? locomotionBlend : (entryBlend > 0f ? entryBlend : attackBlend);
            animator.CrossFadeInFixedTime(hash, blend, 0, 0f);
        }

        // ---------------------------------------------------------------- IPlayerMotionCueReceiver (Wave F, F-4 / F-7)

        /// <summary>
        /// The next state entry's cross-fade, from AttackDefinition.entryBlend. Before Wave F that field had 0
        /// occurrences in attacks.json and <see cref="attackBlend"/> alone served all 33 attacks, so a 0.14 s Glaive jab
        /// and a 0.68 s Maul wind-up blended in over the same 0.045 s. 0 falls back to <see cref="attackBlend"/>.
        /// Consumed by one entry and cleared, so a stale value can never leak into a later state.
        /// </summary>
        public void SetNextEntryBlend(float seconds)
        {
            _nextEntryBlend = seconds > 0f ? seconds : 0f;
        }

        /// <summary>
        /// Turn in place. The 18-tick turn_l / turn_r clips are delivered and present as Animator states; nothing has
        /// ever played them. A pivot is not a PlayerState (and PlayerState lives in Contracts, which this lane does not
        /// own) - it is something Locomotion does - so it is a cue, and it only ever overrides the Locomotion pose.
        /// </summary>
        public void SetTurnInPlace(int sign)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (_currentState != PlayerState.Locomotion) { _turnSign = 0; return; }
            if (sign == _turnSign) return;
            string clip = PlayerLocomotion.TurnClip(sign);
            if (sign != 0 && clip != null)
            {
                int hash = Animator.StringToHash(clip);
                if (!animator.HasState(0, hash)) return;   // art not delivered: keep the locomotion pose, do not freeze
                _turnSign = sign;
                _current = hash;
                _drivenOnce = true;
                animator.CrossFadeInFixedTime(hash, locomotionBlend, 0, 0f);
                return;
            }
            _turnSign = 0;
            ReturnToLocomotion();
        }

        /// <summary>Back to the locomotion pose after a pivot (the blend tree state when there is one, else idle/run).</summary>
        private void ReturnToLocomotion()
        {
            if (useLocomotionBlendTree && animator.HasState(0, LocomotionStateHash))
            {
                _current = LocomotionStateHash;
                animator.CrossFadeInFixedTime(LocomotionStateHash, locomotionBlend, 0, 0f);
                return;
            }
            int hash = Animator.StringToHash(_locomotionMoving ? _runClip : _idleClip);
            if (!animator.HasState(0, hash)) hash = Animator.StringToHash(_locomotionMoving ? PlayerClipTable.RunLoop : PlayerClipTable.IdleLoop);
            if (!animator.HasState(0, hash)) return;
            _current = hash;
            animator.CrossFadeInFixedTime(hash, locomotionBlend, 0, 0f);
        }

        public void OnLocomotion(bool moving, float speedNormalized)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (useLocomotionBlendTree)
            {
                // The blend tree owns idle-vs-moving; swapping states here would fight it.
                _locomotionMoving = moving;
                if (!_drivenOnce && animator.HasState(0, LocomotionStateHash))
                {
                    _current = LocomotionStateHash;
                    _currentState = PlayerState.Locomotion;
                    _drivenOnce = true;
                    animator.CrossFadeInFixedTime(LocomotionStateHash, locomotionBlend, 0, 0f);
                }
                return;
            }
            if (_drivenOnce && moving == _locomotionMoving) return;   // the first call always drives, even when nothing changed
            _locomotionMoving = moving;
            // A pivot passes through zero velocity, which flips `moving`; without this guard the idle/run swap would
            // clobber the turn clip that SetTurnInPlace just cross-faded into, on the very frame it started.
            if (_turnSign != 0) return;
            int hash = Animator.StringToHash(moving ? _runClip : _idleClip);
            if (!animator.HasState(0, hash)) hash = Animator.StringToHash(moving ? PlayerClipTable.RunLoop : PlayerClipTable.IdleLoop);
            if (!animator.HasState(0, hash)) return;
            _current = hash;
            _currentState = PlayerState.Locomotion;
            _drivenOnce = true;
            animator.CrossFadeInFixedTime(hash, locomotionBlend, 0, 0f);
        }

        /// <summary>
        /// The blend-tree pose and the no-foot-slide cadence, every rendered frame. LocomotionRate is a state speed
        /// multiplier on the locomotion state alone, so <see cref="SetRate"/> (the combat clock: hit-stop, Frame Lab
        /// slow-motion, pause) keeps multiplying on top of it and attacks are untouched.
        /// </summary>
        public void SetLocomotion(float strafeX, float strafeY, float speedNormalized, bool locked, float playbackRate)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.SetFloat(StrafeXHash, strafeX);
            animator.SetFloat(StrafeYHash, strafeY);
            animator.SetFloat(SpeedHash, speedNormalized);
            animator.SetBool(LockedHash, locked);
            float rate = playbackRate;
            if (rate < 0f) rate = 0f;
            if (maxLocomotionRate > 0f && rate > maxLocomotionRate) rate = maxLocomotionRate;
            animator.SetFloat(RateHash, rate);
        }

        public void SetRate(float rate)
        {
            if (animator != null) animator.speed = rate;
        }

        /// <summary>Stands the rig in the idle it should boot in (weapon idle when one has been named, else the shared idle).</summary>
        public void PlayIdle()
        {
            OnLocomotion(false, 0f);
        }

        private bool IsStillPlaying(int hash)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash == hash && info.normalizedTime < 1f;
        }
    }
}
