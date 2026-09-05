// Bellwrought.Presentation — Animator driver for the target (Practice Effigy / boss): boss state → state name, hurt /
// Break / recover triggers from outcome events. Presentation only; the boss state machine is never read back.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class TargetAnimationDriver : MonoBehaviour
    {
        [SerializeField] private PresentationContext context;
        [SerializeField] private Animator animator;
        [SerializeField] private int layer = 0;

        private IDisposable _stateSub;
        private IDisposable _hitSub;
        private IDisposable _breakSub;
        private IDisposable _breakEndSub;
        private CombatantId _targetId;
        private int _missingStateWarnings;

        private void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator != null) animator.applyRootMotion = false;
        }

        private void OnEnable()
        {
            if (context == null || context.Events == null) return;
            _targetId = context.TargetId;
            _stateSub = context.Events.Subscribe<BossStateChanged>(OnBossState);
            _hitSub = context.Events.Subscribe<HitLanded>(OnHit);
            _breakSub = context.Events.Subscribe<BreakOccurred>(OnBreak);
            _breakEndSub = context.Events.Subscribe<BreakEnded>(OnBreakEnded);
        }

        private void OnDisable()
        {
            if (_stateSub != null) { _stateSub.Dispose(); _stateSub = null; }
            if (_hitSub != null) { _hitSub.Dispose(); _hitSub = null; }
            if (_breakSub != null) { _breakSub.Dispose(); _breakSub = null; }
            if (_breakEndSub != null) { _breakEndSub.Dispose(); _breakEndSub = null; }
        }

        private void Update()
        {
            if (animator == null) return;
            ICombatClock clock = context != null ? context.Clock : null;
            animator.speed = clock != null ? clock.Rate : 1f;
        }

        private bool IsTarget(CombatantId id)
        {
            return _targetId.IsNone || id == _targetId;
        }

        private bool Ready => animator != null && animator.runtimeAnimatorController != null;

        private void OnBossState(BossStateChanged e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            int hash = AnimHashes.ForBossState(e.To);
            if (!animator.HasState(layer, hash))
            {
                if (_missingStateWarnings++ < 3) Debug.LogWarning("[Anim] target controller has no state named " + e.To);
                return;
            }
            animator.CrossFadeInFixedTime(hash, 0.05f, layer, 0f);
        }

        private void OnHit(HitLanded e)
        {
            if (!IsTarget(e.Target) || !Ready) return;
            animator.SetTrigger(AnimHashes.Hurt);
        }

        private void OnBreak(BreakOccurred e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            animator.SetTrigger(AnimHashes.Break);
        }

        private void OnBreakEnded(BreakEnded e)
        {
            if (!IsTarget(e.Boss) || !Ready) return;
            animator.SetTrigger(AnimHashes.Recover);
        }

        public void Bind(PresentationContext ctx, Animator target)
        {
            context = ctx;
            animator = target;
        }
    }
}
