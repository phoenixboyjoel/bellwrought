// Bellwrought.Player — placeholder Animator driver (split from PlayerAnimation.cs: a MonoBehaviour must live in a file named
// after the class or Unity cannot serialize it on a prefab; the generated TheUnfinished.prefab carried a missing script until
// this file existed). Presentation-only: it never writes combat truth. Retired when B6's bus-driven driver binds (D-019).
// Critic cycle 1 defect 5 (fix wave 2): the player used to stand in whatever state the controller defaulted to (the death
// clip) because nothing drove the Animator until the first *change*; and every attack was a hard Play() from frame 0, so
// moves popped in with no blend and HeavyWindup -> HeavyActive restarted the same clip mid-swing.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    /// <summary>
    /// Placeholder driver: plays the Animator state named exactly like the clip (the prefab generator builds one state per
    /// clip). Presentation only: it reads PlayerStateChanged through PlayerController and never writes combat truth.
    /// Entering a state cross-fades over <see cref="attackBlend"/> (2–3 frames at 60 Hz); re-entering the clip that is
    /// already running continues it instead of restarting from frame 0.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAnimatorDriver : MonoBehaviour, IPlayerAnimationDriver
    {
        [SerializeField] private Animator animator;
        [SerializeField] private float locomotionBlend = 0.08f;
        [SerializeField, Tooltip("Cross-fade into attack / reaction states, in seconds. 0.045 s ≈ 3 ticks at 60 Hz (spec §12.8 entry blend).")]
        private float attackBlend = 0.045f;

        private int _current;
        private PlayerState _currentState = PlayerState.Locomotion;
        private bool _locomotionMoving;
        private bool _drivenOnce;
        /// <summary>Last locomotion clips seen from PlayerController (weapon-resolved: unfinished_&lt;token&gt;_idle_loop).</summary>
        private string _idleClip = PlayerClipTable.IdleLoop;
        private string _runClip = PlayerClipTable.RunLoop;

        public Animator Animator { get { return animator; } set { animator = value; } }
        /// <summary>True once a clip has actually been driven (the player is never left in the controller's default state).</summary>
        public bool HasBeenDriven => _drivenOnce;
        public int CurrentStateHash => _current;

        private void Start()
        {
            // Defence in depth: if nothing has driven a clip by the first frame, stand in the idle rather than in whatever
            // state the controller happens to default to.
            if (!_drivenOnce) PlayIdle();
        }

        public void OnStateEntered(PlayerState state, string clipName, int durationTicks, bool loop, long tick)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(clipName)) return;
            if (state == PlayerState.Locomotion)
            {
                if (PlayerClipTable.IsRunLoop(clipName)) { _runClip = clipName; _locomotionMoving = true; }
                else { _idleClip = clipName; _locomotionMoving = false; }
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
            animator.CrossFadeInFixedTime(hash, state == PlayerState.Locomotion ? locomotionBlend : attackBlend, 0, 0f);
        }

        public void OnLocomotion(bool moving, float speedNormalized)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (_drivenOnce && moving == _locomotionMoving) return;   // the first call always drives, even when nothing changed
            _locomotionMoving = moving;
            int hash = Animator.StringToHash(moving ? _runClip : _idleClip);
            if (!animator.HasState(0, hash)) hash = Animator.StringToHash(moving ? PlayerClipTable.RunLoop : PlayerClipTable.IdleLoop);
            if (!animator.HasState(0, hash)) return;
            _current = hash;
            _currentState = PlayerState.Locomotion;
            _drivenOnce = true;
            animator.CrossFadeInFixedTime(hash, locomotionBlend, 0, 0f);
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
