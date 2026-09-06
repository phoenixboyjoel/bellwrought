// Bellwrought.Bosses — broken-state presentation for the Practice Effigy (fix wave 2, critic cycle 1 defect 6: "no on-effigy
// broken pose during the 2.4 s riposte"). Reads PracticeEffigy's pose view (PosePhase / PhaseEnteredTick / bound clock) and
// tilts the prefab's Visual stack about its front-bottom edge toward the player for the whole Stagger → RiposteWindow → get-up,
// sinking it and blazing the ember material; times everything from the combat clock (hit-stop and captures stay deterministic),
// never from wall time. Presentation only: it never touches health, Break or the state machine. Added to the prefab by
// PracticeEffigyGenerator; B6's cues hang off BossStateChanged(→RiposteWindow) / BreakOccurred / BreakEnded.
using UnityEngine;

namespace Bellwrought.Bosses
{
    [DisallowMultipleComponent]
    public sealed class PracticeEffigyPose : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private PracticeEffigy effigy;
        [SerializeField, Tooltip("The Visual child; tilted about pivotLocal (its front-bottom edge) while broken.")] private Transform visual;
        [SerializeField, Tooltip("Pivot in Visual's parent space: half-way to the plinth's front edge so the tipped bell settles into the floor instead of lifting.")] private Vector3 pivotLocal = new Vector3(0f, 0f, 0.3f);
        [SerializeField, Tooltip("Renderers whose emission blazes while broken (candle embers).")] private Renderer[] emberRenderers = new Renderer[0];
        [SerializeField, Tooltip("Idle ember emission (HDR); multiplied by the definition's brokenEmberBoost while broken.")] private Color emberEmission = new Color(2.2f, 0.95f, 0.35f, 1f);

        private MaterialPropertyBlock _block;
        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _restCaptured;
        private EffigyPoseSample _last = EffigyPoseSample.Upright;
        private bool _appliedOnce;

        public EffigyPoseSample LastSample => _last;
        public Transform Visual => visual;

        /// <summary>Generator / test wiring.</summary>
        public void Configure(PracticeEffigy target, Transform visualRoot, Vector3 pivot, Renderer[] embers, Color emberIdleEmission)
        {
            effigy = target;
            visual = visualRoot;
            pivotLocal = pivot;
            emberRenderers = embers ?? new Renderer[0];
            emberEmission = emberIdleEmission;
            _restCaptured = false;
        }

        private void Awake()
        {
            if (effigy == null) effigy = GetComponent<PracticeEffigy>();
            _block = new MaterialPropertyBlock();
            CaptureRest();
        }

        private void LateUpdate()
        {
            Refresh();
        }

        /// <summary>Evaluate the pose for the current combat tick (+ interpolation alpha) and apply it. Public so PlayMode tests can sample without frames.</summary>
        public EffigyPoseSample Refresh()
        {
            if (effigy == null || effigy.Definition == null || visual == null) return EffigyPoseSample.Upright;
            CaptureRest();
            EffigyPoseSample sample = EffigyPoseSample.Upright;
            ICombatClock clock = effigy.Clock;
            if (clock != null)
            {
                EffigyPosePhase phase = effigy.PosePhase;
                if (phase != EffigyPosePhase.Upright)
                {
                    float seconds = (float)((clock.Tick - effigy.PhaseEnteredTick + effigy.PresentationAlpha) * Sim.FixedDeltaD);
                    EffigyPoseTuning tuning = effigy.Definition.ToPoseTuning();
                    sample = EffigyBrokenPose.Evaluate(phase, seconds, in tuning);
                }
            }
            Apply(in sample);
            return sample;
        }

        private void Apply(in EffigyPoseSample sample)
        {
            bool same = _appliedOnce && Mathf.Approximately(sample.TiltDegrees, _last.TiltDegrees) && Mathf.Approximately(sample.SinkMetres, _last.SinkMetres) && Mathf.Approximately(sample.EmberBoost, _last.EmberBoost);
            _last = sample;
            if (same) return;
            _appliedOnce = true;
            Quaternion tilt = Quaternion.AngleAxis(sample.TiltDegrees, Vector3.right);
            visual.localRotation = tilt * _restLocalRotation;
            // rotate about the pivot: p' = pivot + R (p − pivot); then sink
            Vector3 rel = _restLocalPosition - pivotLocal;
            visual.localPosition = pivotLocal + tilt * rel + Vector3.down * sample.SinkMetres;
            if (emberRenderers != null && emberRenderers.Length > 0)
            {
                if (_block == null) _block = new MaterialPropertyBlock();
                _block.SetColor(EmissionColorId, emberEmission * sample.EmberBoost);
                for (int i = 0; i < emberRenderers.Length; i++) if (emberRenderers[i] != null) emberRenderers[i].SetPropertyBlock(_block);
            }
        }

        private void CaptureRest()
        {
            if (_restCaptured || visual == null) return;
            _restLocalPosition = visual.localPosition;
            _restLocalRotation = visual.localRotation;
            _restCaptured = true;
        }
    }
}
