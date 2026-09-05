// Bellwrought.Presentation — Presentation.Interpolate(alpha) (SHARED_CONTRACTS §2; A3 §3.7): the visual root shows
// lerp(prevSimPose, curSimPose, alpha) so 30/60/120 fps all render the same simulation. Reads ICombatant only.
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class SimPoseInterpolator : MonoBehaviour
    {
        [SerializeField] private PresentationContext context;
        [SerializeField, Tooltip("Component implementing ICombatant whose SimPosition / FacingYawDegrees this visual follows.")]
        private Component combatant;
        [SerializeField, Tooltip("Transform to move (defaults to this object).")]
        private Transform visualRoot;
        [SerializeField] private bool interpolate = true;

        private ICombatant _combatant;
        private Vector3 _prev, _cur;
        private float _prevYaw, _curYaw;
        private bool _hasSample;
        private bool _subscribed;

        public bool HasSample => _hasSample;
        public Vector3 CurrentSimPosition => _cur;

        private void OnEnable()
        {
            _combatant = combatant as ICombatant;
            if (visualRoot == null) visualRoot = transform;
            ICombatClock clock = context != null ? context.Clock : null;
            if (clock != null && !_subscribed)
            {
                clock.OnTick += OnTick;
                _subscribed = true;
            }
            if (_combatant != null)
            {
                _prev = _cur = _combatant.SimPosition;
                _prevYaw = _curYaw = _combatant.FacingYawDegrees;
                _hasSample = true;
            }
        }

        private void OnDisable()
        {
            ICombatClock clock = context != null ? context.Clock : null;
            if (clock != null && _subscribed) clock.OnTick -= OnTick;
            _subscribed = false;
        }

        private void OnTick(long tick)
        {
            if (_combatant == null) return;
            _prev = _cur;
            _prevYaw = _curYaw;
            _cur = _combatant.SimPosition;
            _curYaw = _combatant.FacingYawDegrees;
            _hasSample = true;
        }

        private void LateUpdate()
        {
            if (!_hasSample || visualRoot == null) return;
            float alpha = interpolate && context != null && context.HasDriver ? context.Driver.InterpolationAlpha : 1f;
            Vector3 pos = Vector3.Lerp(_prev, _cur, alpha);
            float yaw = Mathf.LerpAngle(_prevYaw, _curYaw, alpha);
            visualRoot.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        }

        public void Bind(PresentationContext ctx, Component combatantComponent, Transform root)
        {
            context = ctx;
            combatant = combatantComponent;
            visualRoot = root;
        }
    }
}
