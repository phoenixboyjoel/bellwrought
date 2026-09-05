// Bellwrought.Player — placeholder Animator driver (split from PlayerAnimation.cs: a MonoBehaviour must live in a file named
// after the class or Unity cannot serialize it on a prefab; the generated TheUnfinished.prefab carried a missing script until
// this file existed). Presentation-only: it never writes combat truth. Retired when B6's bus-driven driver binds (D-019).
using System;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    /// <summary>
    /// Placeholder driver: plays the Animator state named exactly like the clip (the prefab generator builds one state per
    /// clip). Presentation only: it reads PlayerStateChanged through PlayerController and never writes combat truth.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAnimatorDriver : MonoBehaviour, IPlayerAnimationDriver
    {
        [SerializeField] private Animator animator;
        [SerializeField] private float locomotionBlend = 0.08f;

        private int _current;
        private bool _locomotionMoving;

        public Animator Animator { get { return animator; } set { animator = value; } }

        public void OnStateEntered(PlayerState state, string clipName, int durationTicks, bool loop, long tick)
        {
            if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrEmpty(clipName)) return;
            int hash = Animator.StringToHash(clipName);
            if (!animator.HasState(0, hash)) return;
            _current = hash;
            if (state == PlayerState.Locomotion) animator.CrossFade(hash, locomotionBlend, 0, 0f);
            else animator.Play(hash, 0, 0f);
        }

        public void OnLocomotion(bool moving, float speedNormalized)
        {
            if (animator == null || animator.runtimeAnimatorController == null || moving == _locomotionMoving) return;
            _locomotionMoving = moving;
            int hash = Animator.StringToHash(moving ? PlayerClipTable.RunLoop : PlayerClipTable.IdleLoop);
            if (animator.HasState(0, hash)) { _current = hash; animator.CrossFade(hash, locomotionBlend, 0, 0f); }
        }

        public void SetRate(float rate)
        {
            if (animator != null) animator.speed = rate;
        }
    }
}
