// Bellwrought.Camera — the one authority over camera modes (SHARED_CONTRACTS §2/§7; spec §11.2). It subscribes to
// LockChanged / PlayerStateChanged / BossStateChanged / ControlLock / ControlReturn / TelegraphStarted and never writes
// facing, lock state or player state. Framing follows the player's RENDER root (the interpolated visual, R-014), never the
// simulation root. Cinemachine 3.1.7 names only.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1400)]
    public sealed class CameraModeService : MonoBehaviour
    {
        public const float PlayerGroupRadius = 0.6f;
        public const float TargetGroupRadius = 1.2f;
        public const float CueGroupRadius = 1.0f;
        public const float CueGroupWeight = 0.6f;
        /// <summary>A reframe keeps the cue in the frame for lead + this many seconds after the request.</summary>
        public const float ReframeHoldSeconds = 1.0f;

        [SerializeField, Tooltip("One profile per CameraMode, indexed by the enum value.")]
        private CameraModeProfile[] profiles = CameraModeProfile.Defaults();
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private CinemachineCamera labCamera;
        [SerializeField] private CinemachineCamera arenaCamera;
        [SerializeField] private CinemachineCamera hubCamera;
        [SerializeField] private CinemachineTargetGroup framingGroup;
        [SerializeField] private CameraImpulseService impulseService;
        [SerializeField, Tooltip("Rig-owned transform moved to a cue's world position when a reframe has no registered anchor.")]
        private Transform cueProbe;
        [SerializeField] private CameraContext context = CameraContext.Lab;
        [SerializeField, Tooltip("Spec §11.1 yaw 42–48°.")] private float arenaYawDegrees = 45f;
        [SerializeField, Tooltip("Spec §11.1 pitch 48–56°.")] private float arenaPitchDegrees = 52f;
        [SerializeField, Tooltip("Settings: soft-lock strength > 0 (mouse/keyboard default).")] private bool softLockEnabled = true;

        private struct LockTarget { public CombatantId Id; public Transform Point; }
        private struct CueAnchor { public string Id; public Transform Anchor; }

        private readonly List<LockTarget> _lockTargets = new List<LockTarget>(4);
        private readonly List<CueAnchor> _cueAnchors = new List<CueAnchor>(8);
        private SimulationDriver _driver;
        private IDisposable[] _subs;
        private CameraMode _mode = CameraMode.FreeCombat;
        private bool _applied;
        private bool _hardLocked;
        private CombatantId _lockedId = CombatantId.None;
        private CombatantId _primaryId = CombatantId.None;
        private Transform _playerRoot;
        private IPlayerObservable _player;
        private Transform _reframeAnchor;
        private long _reframeUntilTick = long.MinValue;
        private string _pendingCueId;
        private float _pendingLead;
        private long _obscuredRun;

        /// <summary>from, to, reason.</summary>
        public event Action<CameraMode, CameraMode, CameraModeReason> ModeChanged;

        public CameraMode Current => _mode;
        public CameraContext Context => context;
        public bool HardLocked => _hardLocked;
        public bool UiVisible => ProfileFor(_mode).uiVisible;
        public Transform PlayerRoot => _playerRoot;
        public CinemachineBrain Brain => brain;
        public CinemachineTargetGroup FramingGroup => framingGroup;
        /// <summary>Dev occlusion metrics (SHARED_CONTRACTS §7): ticks the follow target was obscured, and the longest single run.</summary>
        public long ObscuredTicks { get; private set; }
        public long LongestObscuredRunTicks { get; private set; }
        public int ObstructionsOver15Ticks { get; private set; }
        public bool ReframeActive => _reframeAnchor != null;

        public CameraModeProfile ProfileFor(CameraMode mode)
        {
            int i = (int)mode;
            if (profiles == null || profiles.Length != CameraModeRules.ModeCount) profiles = CameraModeProfile.Defaults();
            if (profiles[i] == null) profiles[i] = CameraModeProfile.Default(mode);
            return profiles[i];
        }

        public CinemachineCamera LiveCamera
        {
            get
            {
                switch (context)
                {
                    case CameraContext.Arena: return arenaCamera != null ? arenaCamera : labCamera;
                    case CameraContext.Hub: return hubCamera != null ? hubCamera : labCamera;
                    default: return labCamera;
                }
            }
        }

        // ------------------------------------------------------------------ authoring / wiring

        public void AuthorSerializedReferences(CinemachineBrain b, CinemachineCamera lab, CinemachineCamera arena, CinemachineCamera hub,
            CinemachineTargetGroup group, CameraImpulseService impulses, Transform probe)
        {
            brain = b; labCamera = lab; arenaCamera = arena; hubCamera = hub; framingGroup = group; impulseService = impulses; cueProbe = probe;
            if (profiles == null || profiles.Length != CameraModeRules.ModeCount) profiles = CameraModeProfile.Defaults();
            ApplyOrientation();
        }

        public void Bind(SimulationDriver driver)
        {
            if (_driver == driver) return;
            Unsubscribe();
            _driver = driver;
            if (isActiveAndEnabled) Subscribe();
        }

        /// <summary>Scene generator / GameFlow: which camera family is live. Hub context starts in Hub mode.</summary>
        public void SetContext(CameraContext ctx)
        {
            context = ctx;
            if (ctx == CameraContext.Hub && !CameraModeRules.IsTerminal(_mode)) _mode = CameraMode.Hub;
            else if (ctx != CameraContext.Hub && _mode == CameraMode.Hub) _mode = BaseCombatMode();
            Apply(_mode);
        }

        /// <summary>Authored arena orientation (ArenaDefinition.PlanarYawDegrees); clamped to spec §11.1 ranges.</summary>
        public void SetArenaOrientation(float yawDegrees, float pitchDegrees)
        {
            float yaw = Mathf.Clamp(yawDegrees, 42f, 48f);
            float pitch = Mathf.Clamp(pitchDegrees, 48f, 56f);
            if (yaw != yawDegrees || pitch != pitchDegrees) DevLog.Warn("Camera", "arena orientation clamped to spec: yaw " + yaw + " pitch " + pitch);
            arenaYawDegrees = yaw;
            arenaPitchDegrees = pitch;
            ApplyOrientation();
        }

        public float ArenaYawDegrees => arenaYawDegrees;
        public float ArenaPitchDegrees => arenaPitchDegrees;

        /// <summary>The player's interpolated render root (never the simulation root).</summary>
        public void SetPlayerVisualRoot(Transform root)
        {
            _playerRoot = root;
            Apply(_mode);
        }

        /// <summary>Optional: committed facing for the soft aim lead (Contracts interface; no Player reference).</summary>
        public void SetPlayerObservable(IPlayerObservable player)
        {
            _player = player;
        }

        public void RegisterLockTarget(CombatantId id, Transform lockPoint)
        {
            if (lockPoint == null) return;
            bool replaced = false;
            for (int i = 0; i < _lockTargets.Count; i++)
                if (_lockTargets[i].Id == id) { _lockTargets[i] = new LockTarget { Id = id, Point = lockPoint }; replaced = true; break; }
            if (!replaced) _lockTargets.Add(new LockTarget { Id = id, Point = lockPoint });
            if (_primaryId.IsNone) _primaryId = id;
            ReevaluateCombatMode();
        }

        public void UnregisterLockTarget(CombatantId id)
        {
            for (int i = _lockTargets.Count - 1; i >= 0; i--) if (_lockTargets[i].Id == id) _lockTargets.RemoveAt(i);
            if (_primaryId == id) _primaryId = _lockTargets.Count > 0 ? _lockTargets[0].Id : CombatantId.None;
            if (_lockedId == id) { _lockedId = CombatantId.None; _hardLocked = false; }
            ReevaluateCombatMode();
        }

        /// <summary>Which registered target soft framing follows when not hard-locked (duo: the token holder).</summary>
        public void SetPrimaryTarget(CombatantId id)
        {
            _primaryId = id;
            ReevaluateCombatMode();
        }

        /// <summary>Target set or lock state changed: combat modes re-derive from lock/soft-lock; sticky/terminal modes only re-apply framing.</summary>
        private void ReevaluateCombatMode()
        {
            if (CameraModeRules.IsCombat(_mode) || _mode == CameraMode.PracticeReplay) RequestMode(BaseCombatMode(), CameraModeReason.LockChanged);
            else Apply(_mode);
        }

        public void RegisterCueAnchor(string cueId, Transform anchor)
        {
            if (string.IsNullOrEmpty(cueId) || anchor == null) return;
            for (int i = 0; i < _cueAnchors.Count; i++)
                if (_cueAnchors[i].Id == cueId) { _cueAnchors[i] = new CueAnchor { Id = cueId, Anchor = anchor }; return; }
            _cueAnchors.Add(new CueAnchor { Id = cueId, Anchor = anchor });
        }

        public void UnregisterCueAnchor(string cueId)
        {
            for (int i = _cueAnchors.Count - 1; i >= 0; i--) if (_cueAnchors[i].Id == cueId) _cueAnchors.RemoveAt(i);
            if (_reframeAnchor != null && FindCueAnchor(cueId) == null && _reframeAnchor != cueProbe) EndReframe();
        }

        public void SetSoftLockEnabled(bool enabled)
        {
            softLockEnabled = enabled;
            if (CameraModeRules.IsCombat(_mode)) RequestMode(BaseCombatMode(), CameraModeReason.LockChanged);
        }

        // ------------------------------------------------------------------ authority

        /// <summary>The single entry point for mode changes. Returns false when the rules refuse the request.</summary>
        public bool RequestMode(CameraMode mode, CameraModeReason reason)
        {
            bool release = IsRelease(reason);
            if (!CameraModeRules.CanTransition(_mode, mode, release)) return false;
            if (context == CameraContext.Hub && CameraModeRules.IsCombat(mode)) mode = CameraMode.Hub;
            CameraMode from = _mode;
            _mode = mode;
            Apply(mode);
            if (from != mode)
            {
                Action<CameraMode, CameraMode, CameraModeReason> h = ModeChanged;
                if (h != null) h(from, mode, reason);
            }
            return true;
        }

        /// <summary>Retry / scene reset: leaves Death or Victory and returns to the base mode for the context.</summary>
        public void ResetToBase()
        {
            _reframeAnchor = null;
            _reframeUntilTick = long.MinValue;
            _pendingCueId = null;
            RequestMode(context == CameraContext.Hub ? CameraMode.Hub : BaseCombatMode(), CameraModeReason.Reset);
        }

        /// <summary>
        /// ICameraFrameQuery.RequestReframe: add the cue's anchor to the framing group for lead + 1 s. A cue without a
        /// registered anchor is honoured when TelegraphStarted/BossAudioCue with that id arrives (world position).
        /// </summary>
        public void RequestReframe(string cueId, float leadSeconds)
        {
            if (string.IsNullOrEmpty(cueId)) return;
            Transform anchor = FindCueAnchor(cueId);
            if (anchor == null)
            {
                _pendingCueId = cueId;
                _pendingLead = leadSeconds;
                return;
            }
            BeginReframe(anchor, leadSeconds);
        }

        private void BeginReframe(Transform anchor, float leadSeconds)
        {
            _reframeAnchor = anchor;
            long now = _driver != null ? _driver.Clock.Tick : 0;
            _reframeUntilTick = now + Sim.TicksFromSeconds(Mathf.Max(0f, leadSeconds) + ReframeHoldSeconds);
            _pendingCueId = null;
            Apply(_mode);
        }

        private void EndReframe()
        {
            _reframeAnchor = null;
            _reframeUntilTick = long.MinValue;
            Apply(_mode);
        }

        private Transform FindCueAnchor(string cueId)
        {
            for (int i = 0; i < _cueAnchors.Count; i++) if (_cueAnchors[i].Id == cueId) return _cueAnchors[i].Anchor;
            return null;
        }

        private static bool IsRelease(CameraModeReason reason)
        {
            return reason == CameraModeReason.Reset || reason == CameraModeReason.ControlReturn ||
                   reason == CameraModeReason.PhaseTransitionEnded || reason == CameraModeReason.StaggerEnded;
        }

        private CameraMode BaseCombatMode()
        {
            bool softActive = softLockEnabled && !_primaryId.IsNone;
            return CameraModeRules.CombatModeFor(_hardLocked, softActive);
        }

        private Transform CurrentTargetPoint()
        {
            CombatantId id = _hardLocked && !_lockedId.IsNone ? _lockedId : _primaryId;
            if (id.IsNone) return null;
            for (int i = 0; i < _lockTargets.Count; i++) if (_lockTargets[i].Id == id) return _lockTargets[i].Point;
            return null;
        }

        // ------------------------------------------------------------------ apply

        private void ApplyOrientation()
        {
            Quaternion rot = Quaternion.Euler(arenaPitchDegrees, arenaYawDegrees, 0f);
            if (labCamera != null) labCamera.transform.rotation = rot;
            if (arenaCamera != null) arenaCamera.transform.rotation = rot;
            if (hubCamera != null) hubCamera.transform.rotation = rot;
        }

        /// <summary>Writes the mode profile into the live CinemachineCamera and its pipeline. Idempotent.</summary>
        public void Apply(CameraMode mode)
        {
            CameraModeProfile p = ProfileFor(mode);
            CinemachineCamera live = LiveCamera;
            SetLive(labCamera, live == labCamera);
            SetLive(arenaCamera, live == arenaCamera);
            SetLive(hubCamera, live == hubCamera);
            if (live == null) return;
            _applied = true;

            live.Lens.FieldOfView = p.fieldOfView;
            CinemachinePositionComposer composer;
            if (live.TryGetComponent(out composer))
            {
                composer.CameraDistance = p.distance;
                composer.Damping = p.damping;
                composer.Composition.ScreenPosition = p.screenPosition;
                composer.Composition.DeadZone.Enabled = p.deadZone.x > 0f || p.deadZone.y > 0f;
                composer.Composition.DeadZone.Size = p.deadZone;
                composer.Lookahead.Enabled = false;
                composer.CenterOnActivate = true;
            }

            Transform target = CurrentTargetPoint();
            bool useGroup = framingGroup != null && _playerRoot != null && ((target != null && p.targetWeight > 0f) || _reframeAnchor != null);
            if (useGroup)
            {
                RebuildGroup(p, target);
                live.Target.TrackingTarget = framingGroup.transform;
            }
            else
            {
                live.Target.TrackingTarget = _playerRoot;
            }
            live.Target.CustomLookAtTarget = false;

            CinemachineGroupFraming framing;
            if (live.TryGetComponent(out framing))
            {
                framing.enabled = useGroup && p.useGroupFraming;
                framing.FramingMode = CinemachineGroupFraming.FramingModes.HorizontalAndVertical;
                framing.FramingSize = p.framingSize;
                framing.SizeAdjustment = CinemachineGroupFraming.SizeAdjustmentModes.DollyOnly; // constant FOV keeps px/m readable (A5)
                framing.LateralAdjustment = CinemachineGroupFraming.LateralAdjustmentModes.ChangePosition;
                framing.DollyRange = new Vector2(p.zoomMin - p.distance, p.zoomMax - p.distance);
                framing.Damping = Mathf.Max(0.1f, p.damping.z);
            }

            CinemachineDeoccluder deoccluder;
            if (live.TryGetComponent(out deoccluder)) deoccluder.enabled = p.collision;

            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, Mathf.Max(0f, p.transitionSeconds));
            if (impulseService != null) impulseService.SetModeScale(p.shakeBudgetScale);
        }

        private static void SetLive(CinemachineCamera cam, bool live)
        {
            if (cam == null) return;
            cam.Priority = live ? 10 : 0;
            if (cam.enabled != live) cam.enabled = live;
        }

        private void RebuildGroup(CameraModeProfile p, Transform target)
        {
            List<CinemachineTargetGroup.Target> list = framingGroup.Targets;
            list.Clear();
            list.Add(new CinemachineTargetGroup.Target { Object = _playerRoot, Weight = Mathf.Max(0.01f, p.playerWeight), Radius = PlayerGroupRadius });
            if (target != null && p.targetWeight > 0f)
                list.Add(new CinemachineTargetGroup.Target { Object = target, Weight = p.targetWeight, Radius = TargetGroupRadius });
            if (_reframeAnchor != null)
                list.Add(new CinemachineTargetGroup.Target { Object = _reframeAnchor, Weight = CueGroupWeight, Radius = CueGroupRadius });
        }

        // ------------------------------------------------------------------ Unity lifecycle

        private void Awake()
        {
            if (profiles == null || profiles.Length != CameraModeRules.ModeCount) profiles = CameraModeProfile.Defaults();
            ApplyOrientation();
        }

        private void OnEnable()
        {
            Subscribe();
            if (!_applied) Apply(_mode);
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Update()
        {
            if (_driver == null) return;
            long tick = _driver.Clock.Tick;
            if (_reframeAnchor != null && tick >= _reframeUntilTick) EndReframe();
            UpdateAimLead();
            UpdateOcclusionMetrics();
        }

        /// <summary>Soft aim lead ≤ 8% of screen width, expressed as the composer's target offset in the follow target's local space.</summary>
        private void UpdateAimLead()
        {
            CinemachineCamera live = LiveCamera;
            if (live == null || _playerRoot == null) return;
            CinemachinePositionComposer composer;
            if (!live.TryGetComponent(out composer)) return;
            CameraModeProfile p = ProfileFor(_mode);
            if (_player == null || p.aimLeadFraction <= 0f || live.Target.TrackingTarget != _playerRoot)
            {
                if (composer.TargetOffset != Vector3.zero) composer.TargetOffset = Vector3.zero;
                return;
            }
            float visibleWidth = 2f * p.distance * Mathf.Tan(p.fieldOfView * 0.5f * Mathf.Deg2Rad) * CameraFrameMath.SafeAspect;
            float leadMetres = Mathf.Min(p.aimLeadFraction, 0.08f) * visibleWidth;
            Vector3 fwd = _player.Forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return;
            Vector3 world = fwd.normalized * leadMetres;
            composer.TargetOffset = _playerRoot.InverseTransformDirection(world);
        }

        private void UpdateOcclusionMetrics()
        {
            CinemachineCamera live = LiveCamera;
            if (live == null) return;
            CinemachineDeoccluder deoccluder;
            if (!live.TryGetComponent(out deoccluder) || !deoccluder.enabled) { _obscuredRun = 0; return; }
            int steps = _driver.LastFrameSteps;
            if (steps <= 0) return;
            if (deoccluder.IsTargetObscured(live))
            {
                ObscuredTicks += steps;
                _obscuredRun += steps;
                if (_obscuredRun > LongestObscuredRunTicks) LongestObscuredRunTicks = _obscuredRun;
                if (_obscuredRun > 15 && _obscuredRun - steps <= 15)
                {
                    ObstructionsOver15Ticks++;
                    DevLog.Warn("Camera", "follow target obscured for more than 0.25 s (spec §11.3)");
                }
            }
            else _obscuredRun = 0;
        }

        // ------------------------------------------------------------------ events (read only; never write combat truth)

        private void Subscribe()
        {
            if (_driver == null || _subs != null) return;
            IPresentationEventSource events = _driver.Events;
            _subs = new IDisposable[]
            {
                events.Subscribe<LockChanged>(OnLockChanged),
                events.Subscribe<PlayerStateChanged>(OnPlayerStateChanged),
                events.Subscribe<BossStateChanged>(OnBossStateChanged),
                events.Subscribe<ControlLock>(OnControlLock),
                events.Subscribe<ControlReturn>(OnControlReturn),
                events.Subscribe<TelegraphStarted>(OnTelegraphStarted),
                events.Subscribe<BossAudioCue>(OnBossAudioCue),
            };
        }

        private void Unsubscribe()
        {
            if (_subs == null) return;
            for (int i = 0; i < _subs.Length; i++) if (_subs[i] != null) _subs[i].Dispose();
            _subs = null;
        }

        private void OnLockChanged(LockChanged e)
        {
            _hardLocked = e.Locked;
            _lockedId = e.Locked ? e.Target : CombatantId.None;
            if (CameraModeRules.IsCombat(_mode) || _mode == CameraMode.PracticeReplay) RequestMode(BaseCombatMode(), CameraModeReason.LockChanged);
            else Apply(_mode); // sticky modes keep framing rules but follow the new target
        }

        private void OnPlayerStateChanged(PlayerStateChanged e)
        {
            if (e.To == PlayerState.Death) RequestMode(CameraMode.Death, CameraModeReason.PlayerDeath);
            else if (e.To == PlayerState.Victory) RequestMode(CameraMode.Victory, CameraModeReason.PlayerVictory);
            else if ((e.From == PlayerState.Death || e.From == PlayerState.Victory) && e.To == PlayerState.Locomotion) ResetToBase();
        }

        private void OnBossStateChanged(BossStateChanged e)
        {
            if (e.To == BossState.PhaseTransition) RequestMode(CameraMode.BossTransition, CameraModeReason.PhaseTransition);
            else if (e.From == BossState.PhaseTransition && _mode == CameraMode.BossTransition) RequestMode(BaseCombatMode(), CameraModeReason.PhaseTransitionEnded);
            else if (e.To == BossState.Stagger && e.Stagger == StaggerKind.Break) RequestMode(CameraMode.StaggerFocus, CameraModeReason.Stagger);
            else if ((e.From == BossState.Stagger || e.From == BossState.RiposteWindow) && e.To != BossState.RiposteWindow && _mode == CameraMode.StaggerFocus)
                RequestMode(BaseCombatMode(), CameraModeReason.StaggerEnded);
        }

        private void OnControlLock(ControlLock e)
        {
            if (e.Reason == ControlLockReason.ArenaIntro || e.Reason == ControlLockReason.Cinematic)
                RequestMode(CameraMode.ArenaIntro, CameraModeReason.ControlLock);
        }

        private void OnControlReturn(ControlReturn e)
        {
            if (_mode == CameraMode.ArenaIntro) RequestMode(BaseCombatMode(), CameraModeReason.ControlReturn);
        }

        private void OnTelegraphStarted(TelegraphStarted e)
        {
            TryResolvePendingReframe(e.CueId, e.WorldPos);
        }

        private void OnBossAudioCue(BossAudioCue e)
        {
            TryResolvePendingReframe(e.CueId, e.WorldPos);
        }

        private void TryResolvePendingReframe(string cueId, Vector3 worldPos)
        {
            if (_pendingCueId == null || cueId != _pendingCueId || cueProbe == null) return;
            cueProbe.position = worldPos;
            BeginReframe(cueProbe, _pendingLead);
        }
    }
}
