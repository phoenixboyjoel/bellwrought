// Bellwrought.Presentation — the only class that calls the player's Animator (A3 §3.8). Subscribes to PlayerStateChanged /
// AttackStarted / LockChanged; sets animator.speed = clock.Rate every frame so hit-stop, Frame Lab slow-motion and pause
// freeze the skeleton coherently; applyRootMotion is forced off (D-007: the motor owns displacement).
// B2 exposes no IPlayerAnimationDriver yet (its report is absent at the time of writing); the events above are the
// smallest contract this driver needs, and they already exist in Contracts.
//
// Wave E status (D-024f), stated plainly because it was mis-read during exploration: this component is attached to
// nothing. It is on no prefab and in no scene — a GUID search of every .unity/.prefab/.asset returns no hit (re-run and
// still true in Wave J) — so the Speed/StrafeX/StrafeY/Locked writes it then carried never actually ran. The blend tree is fed by
// Bellwrought.Player.PlayerAnimatorDriver, which is on the generated prefab and can reach PlayerLocomotion for the
// LocomotionRate rule (Presentation does not reference Bellwrought.Player, so this class cannot).
// If this driver is ever bound (D-019), it must NOT be bound alongside PlayerAnimatorDriver: two writers of the same
// Animator parameters, and this one does not write LocomotionRate, so the locomotion state would run at its default
// rate and the feet would slide on every strafe.
//
// Wave J (J3), and the reason the locomotion writes below are gone. That warning was not hypothetical: the no-foot-slide
// rule is "playback rate = motor speed / the foot speed the blended clips are producing", and producing that number needs
// two things Presentation cannot legitimately reach — the motor's base move speed (PlayerBaseline.asset, reached through
// Bellwrought.Combat) and the authored foot speed of every locomotion clip (Art/Generated/Player/clips.json, mirrored in
// Bellwrought.Player.PlayerLocomotion). Re-declaring either here would put the same magnitude in two files that must
// agree, which is the defect class this wave is cleaning up, not a fix for it. So this driver no longer writes Speed,
// StrafeX or StrafeY at all: binding it could only ever half-drive the blend tree, and a half-driven tree runs the
// authored walk ring at 1.375-1.875 m/s under a 4.65 m/s motor — a 2.5x-3.4x foot slide. Until Contracts carries a
// locomotion cue (see the J3 shared-contract request), Bellwrought.Player.PlayerAnimatorDriver is the single writer of
// the locomotion parameter set, and this class owns only what the presentation bus actually gives it: the clock rate,
// the state cross-fades, the lock flag and the charge fraction.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class PlayerAnimationDriver : MonoBehaviour
    {
        [SerializeField] private PresentationContext context;
        [SerializeField] private Animator animator;
        [SerializeField] private float locomotionCrossFade = 0.08f;
        [SerializeField] private int layer = 0;

        private IDisposable _stateSub;
        private IDisposable _attackSub;
        private IDisposable _lockSub;
        private PlayerState _state = PlayerState.Locomotion;
        private bool _locked;
        private float _charge;
        private int _missingStateWarnings;

        public PlayerState State => _state;
        public bool Locked => _locked;
        public Animator Animator => animator;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.updateMode = AnimatorUpdateMode.Normal;
            }
        }

        private void OnEnable()
        {
            if (context == null || context.Events == null) return;
            _stateSub = context.Events.Subscribe<PlayerStateChanged>(OnStateChanged);
            _attackSub = context.Events.Subscribe<AttackStarted>(OnAttackStarted);
            _lockSub = context.Events.Subscribe<LockChanged>(OnLockChanged);
        }

        private void OnDisable()
        {
            if (_stateSub != null) { _stateSub.Dispose(); _stateSub = null; }
            if (_attackSub != null) { _attackSub.Dispose(); _attackSub = null; }
            if (_lockSub != null) { _lockSub.Dispose(); _lockSub = null; }
        }

        private void Update()
        {
            if (animator == null || !animator.isActiveAndEnabled) return;
            ICombatClock clock = context != null ? context.Clock : null;
            animator.speed = clock != null ? clock.Rate : 1f;
            if (animator.runtimeAnimatorController == null) return;
            // Speed / StrafeX / StrafeY / LocomotionRate are deliberately absent — see the file header. Writing the
            // pose parameters without the cadence one is what makes a character glide, and the cadence cannot be
            // computed here without copying numbers that live in the art and in Bellwrought.Player.
            animator.SetBool(AnimHashes.Locked, _locked);
            animator.SetFloat(AnimHashes.ChargeFraction, _charge);
        }

        private void OnStateChanged(PlayerStateChanged e)
        {
            _state = e.To;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int hash = AnimHashes.ForPlayerState(e.To);
            if (!animator.HasState(layer, hash))
            {
                if (_missingStateWarnings++ < 3) Debug.LogWarning("[Anim] player controller has no state named " + e.To + " (layer " + layer + ")");
                return;
            }
            if (e.To == PlayerState.Locomotion) animator.CrossFadeInFixedTime(hash, locomotionCrossFade, layer, 0f);
            else animator.Play(hash, layer, 0f); // attacks start exactly at the tick the state machine entered them
        }

        private void OnAttackStarted(AttackStarted e)
        {
            _charge = e.ChargeFraction;
        }

        private void OnLockChanged(LockChanged e)
        {
            _locked = e.Locked;
        }

        public void Bind(PresentationContext ctx, Animator target)
        {
            context = ctx;
            animator = target;
        }
    }
}
