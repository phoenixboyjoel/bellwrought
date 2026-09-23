// Bellwrought.Presentation — the arena's phase-two beat: the amber fill and the cracked bell (§16.6).
//
// WHY THIS FILE EXISTS. MorrowfangArenaSceneGenerator has carried this comment since Wave E:
//
//     phaseGo.SetActive(false);   // enabled by presentation at the phase transition
//
// and the matching one on Bell_Crack_Phase2 ("Revealed by presentation at the phase transition"). H-A2 grepped every
// non-Editor runtime assembly for `FillLight_Phase2` and `Bell_Crack` and found NOTHING. An amber light and a crack
// mesh were authored, disabled, and named after a system that did not exist, while MASTER_PROMPT §16.6 requires the
// phase change to alter the lighting. That is the exact failure mode D-016's own 2026-09-20 amendment was written
// about — "a design doc that describes behaviour the code does not have is worse than no doc" — reproduced one file
// over, in a code comment instead of a design doc. This is the code the comment was describing.
//
// WHAT THE BEAT IS, and what it deliberately is not. It is NOT "turn a light on". Adding a fifth light to a room
// whose whole look rests on one readable shadow direction would give the boss a second shadow and cost more than it
// buys (RESEARCH_atmosphere §7: "More than one bright light source … the boss's shadow stops being information").
// So the amber fill comes UP while the cool fill goes DOWN, over the same ramp: total irradiance stays within a few
// percent and what changes is the room's COLOUR. Phase two is warmer, not brighter — which is also the only version
// of this that does not violate "you are not permitted to make the game darker (or brighter) to create mood".
//
// TIME. Time.unscaledDeltaTime, like SceneCurtain. The determinism contract (SHARED_CONTRACTS §2) binds Combat,
// Player and Bosses; presentation interpolates in real time by design, and this ramp must keep running through the
// hit-stop and the paused frame a phase transition can overlap.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    /// <summary>
    /// Drives the arena's authored phase-two dressing from the presentation event bus: reveals the bell's crack and
    /// cross-fades the cool fill into the amber one. Reverts on encounter reset so an in-place retry starts in
    /// phase one — the arena never reloads, so nothing else would put it back.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArenaPhaseDressing : MonoBehaviour
    {
        /// <summary>Real seconds the cross-fade takes. Shorter than any authored transition first-view duration.</summary>
        public const float DefaultRampSeconds = 1.1f;

        [SerializeField, Tooltip("The presentation context that owns the event bus (SHARED_CONTRACTS §6).")]
        private PresentationContext context;
        [SerializeField, Tooltip("The amber FillLight_Phase2 authored disabled by the arena generator. Ramped 0 -> its authored intensity.")]
        private Light phaseFill;
        [SerializeField, Tooltip("The cool FillLight. Ramped down to coolFillPhase2Intensity so the room warms rather than brightens.")]
        private Light coolFill;
        [SerializeField, Tooltip("Bell_Crack_Phase2 and anything else revealed at the transition.")]
        private GameObject[] revealed = new GameObject[0];
        [SerializeField, Tooltip("Boss combatant id this arena's dressing follows; 0 follows any boss.")]
        private int bossCombatantId;
        [SerializeField] private float phaseFillTarget = 0.55f;
        [SerializeField] private float coolFillPhaseOne = 0.46f;
        [SerializeField] private float coolFillPhaseTwo = 0.30f;
        [SerializeField] private float rampSeconds = DefaultRampSeconds;

        private IDisposable[] _subs;
        /// <summary>0 = phase one dressing, 1 = phase two dressing. Ramped, never snapped.</summary>
        private float _blend;
        private float _target;

        /// <summary>Evidence for tests: how far into the phase-two dressing the room currently is.</summary>
        public float Blend => _blend;
        /// <summary>Evidence for tests: how many times the phase-two beat has been armed this session.</summary>
        public int PhaseTwoEntries { get; private set; }
        /// <summary>Evidence for tests: how many times an encounter reset put the room back into phase one.</summary>
        public int Reverts { get; private set; }
        public bool IsSubscribed => _subs != null;

        /// <summary>Generator / test wiring. Runtime gameplay code never calls this.</summary>
        public void Bind(PresentationContext presentation, Light amberFill, Light cool, GameObject[] revealedObjects, int bossId)
        {
            context = presentation;
            phaseFill = amberFill;
            coolFill = cool;
            revealed = revealedObjects ?? new GameObject[0];
            bossCombatantId = bossId;
            if (phaseFill != null) phaseFillTarget = phaseFill.intensity;
            if (coolFill != null) coolFillPhaseOne = coolFill.intensity;
            // Two thirds of the cool fill, so the two ramps very nearly cancel in total irradiance: the cool fill
            // contributes 0.043 of the floor's 0.817 and the amber one arrives at roughly the same elevation.
            coolFillPhaseTwo = coolFillPhaseOne * 0.65f;
        }

        private void OnEnable()
        {
            Apply(_blend);
            TryBind();
        }

        private void OnDisable()
        {
            if (_subs == null) return;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
            _subs = null;
        }

        private void TryBind()
        {
            if (_subs != null) return;
            IPresentationEventSource ev = context != null ? context.Events : null;
            if (ev == null) return;
            _subs = new IDisposable[]
            {
                ev.Subscribe<PhaseTransitionStarted>(OnPhaseStarted),
                ev.Subscribe<BossStateChanged>(OnBossState),
            };
        }

        private void Update()
        {
            // The driver lives in Bootstrap and is injected by ArenaSceneRoot after this component's OnEnable in some
            // orderings, so the subscription is re-established rather than taken once — the SceneCurtain shape.
            TryBind();
            if (_blend == _target) return;
            float step = rampSeconds > 0.0001f ? Time.unscaledDeltaTime / rampSeconds : 1f;
            _blend = Mathf.MoveTowards(_blend, _target, step);
            Apply(_blend);
        }

        private bool IsThisBoss(CombatantId id)
        {
            return bossCombatantId == 0 || id.Value == bossCombatantId;
        }

        private void OnPhaseStarted(PhaseTransitionStarted e)
        {
            if (!IsThisBoss(e.Boss) || e.Phase < 2) return;
            if (_target >= 1f) return;
            _target = 1f;
            PhaseTwoEntries++;
        }

        private void OnBossState(BossStateChanged e)
        {
            if (!IsThisBoss(e.Boss)) return;
            // Dormant is what ResetEncounter produces, and the arena retries IN PLACE without a scene reload
            // (ArenaSceneRoot.RetryNow), so this is the only thing that can put the room back into phase one.
            if (e.To != BossState.Dormant || _target <= 0f) return;
            _target = 0f;
            _blend = 0f;
            Reverts++;
            Apply(0f);
        }

        private void Apply(float blend)
        {
            if (phaseFill != null)
            {
                phaseFill.intensity = phaseFillTarget * blend;
                bool on = blend > 0.001f;
                if (phaseFill.gameObject.activeSelf != on) phaseFill.gameObject.SetActive(on);
            }
            if (coolFill != null) coolFill.intensity = Mathf.Lerp(coolFillPhaseOne, coolFillPhaseTwo, blend);
            bool reveal = blend > 0.5f;
            for (int i = 0; i < revealed.Length; i++)
            {
                GameObject go = revealed[i];
                if (go != null && go.activeSelf != reveal) go.SetActive(reveal);
            }
        }
    }
}
