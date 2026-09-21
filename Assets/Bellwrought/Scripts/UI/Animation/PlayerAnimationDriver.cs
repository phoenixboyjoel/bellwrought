// Bellwrought.Presentation — the only class that calls the player's Animator (A3 §3.8). Subscribes to PlayerStateChanged /
// AttackStarted / LockChanged; sets animator.speed = clock.Rate every frame so hit-stop, Frame Lab slow-motion and pause
// freeze the skeleton coherently; applyRootMotion is forced off (D-007: the motor owns displacement).
// B2 exposes no IPlayerAnimationDriver yet (its report is absent at the time of writing); the events above are the
// smallest contract this driver needs, and they already exist in Contracts.
//
// Wave E status (D-024f), stated plainly because it was mis-read during exploration: this component is attached to
// nothing. It is on no prefab and in no scene — a GUID search of every .unity/.prefab/.asset returns no hit — so the
// Speed/StrafeX/StrafeY/Locked writes below have never actually run. The locomotion blend tree is fed by
// Bellwrought.Player.PlayerAnimatorDriver, which is on the generated prefab and can reach PlayerLocomotion for the
// LocomotionRate rule (Presentation does not reference Bellwrought.Player, so this class cannot).
// If this driver is ever bound (D-019), it must NOT be bound alongside PlayerAnimatorDriver: two writers of the same
// Animator parameters, and this one does not write LocomotionRate, so the locomotion state would run at its default
// rate and the feet would slide on every strafe.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class PlayerAnimationDriver : MonoBehaviour
    {
        public const float BaseMoveSpeed = 4.65f; // BALANCE §1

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
            IPlayerObservable obs = context != null ? context.PlayerObservable : null;
            if (obs != null && animator.runtimeAnimatorController != null)
            {
                Vector3 v = obs.Velocity;
                v.y = 0f;
                Vector3 fwd = obs.Forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                float speed = v.magnitude / BaseMoveSpeed;
                animator.SetFloat(AnimHashes.Speed, speed);
                animator.SetFloat(AnimHashes.StrafeX, Vector3.Dot(v, right) / BaseMoveSpeed);
                animator.SetFloat(AnimHashes.StrafeY, Vector3.Dot(v, fwd) / BaseMoveSpeed);
                animator.SetBool(AnimHashes.Locked, _locked);
                animator.SetFloat(AnimHashes.ChargeFraction, _charge);
            }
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
