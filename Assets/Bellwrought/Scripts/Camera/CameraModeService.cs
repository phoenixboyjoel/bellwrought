// Bellwrought.Camera — the one authority over camera modes (SHARED_CONTRACTS §2/§7; spec §11.2). It subscribes to
// LockChanged / PlayerStateChanged / BossStateChanged / ControlLock / ControlReturn / TelegraphStarted and never writes
// facing, lock state or player state. Framing follows the player's RENDER root (the interpolated visual, R-014), never the
// simulation root. Cinemachine 3.1.7 names only.
//
// Fix wave 2 (critic cycle 1, defects 8/11 "target parked under the HUD", "hard lock does nothing visible"):
// CinemachineGroupFraming is gone. Every frame the HUD-safe CameraFramingSolver projects the actor pair through the pose the
// CinemachinePositionComposer converges to and writes back the composition (and, where the mode allows it, the dolly distance
// inside the mode's zoom range) so the target's top always sits below the reserved HUD band. The lock state is published to
// presentation through LockTargetChanged / LockedTargetPoint so a lock marker can be drawn, and hard lock re-frames on the
// pair's centre with a shorter blend (§7 lock framing).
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

        // ---- framing extents (metres). The solver needs a box per actor, not just a radius. Defaults describe the shipped
        // actors: the player capsule is 1.7 m tall on a render root at the feet (PlayerBaseline.asset), and the Practice
        // Effigy's lock point is its chest at 1.3 m with the yoke top at 2.41 m and the finial at 2.47 m
        // (PracticeEffigyGenerator). RegisterLockTarget's five-argument overload replaces the target numbers per boss.
        /// <summary>Metres from the player's render root (feet) to the top of the silhouette.</summary>
        public const float PlayerFramingAbove = 1.75f;
        public const float PlayerFramingBelow = 0.05f;
        /// <summary>Metres from a lock point (chest) to the top of the target's silhouette.</summary>
        public const float TargetFramingAbove = 1.2f;
        /// <summary>Metres from a lock point down to the target's feet.</summary>
        public const float TargetFramingBelow = 1.3f;
        public const float CueFramingAbove = 1.0f;
        public const float CueFramingBelow = 0f;
        /// <summary>Time constant for approaching a new solved composition. The composer applies screen-position and distance
        /// changes UNDAMPED (CinemachinePositionComposer: "Don't damp change to desired screen position"), so the smoothing has
        /// to live here or every reframe is a pop.</summary>
        public const float FramingSmoothSeconds = 0.22f;
        /// <summary>Hard lock re-frames faster than the free camera: the lock press must read as an act (§7 lock framing).</summary>
        public const float LockFramingSmoothSeconds = 0.10f;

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

        private struct LockTarget
        {
            public CombatantId Id;
            public Transform Point;
            public float Radius, Above, Below;
        }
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
        private Vector2 _composition;
        private float _dolly;
        private bool _framingSeeded;
        private FramingSolution _lastFraming;
        private bool _hasFraming;

        /// <summary>from, to, reason.</summary>
        public event Action<CameraMode, CameraMode, CameraModeReason> ModeChanged;
        /// <summary>
        /// Presentation boundary for the lock marker (critic cycle 1, defect 8 "no hard-lock marker anywhere"): target id, the
        /// world transform the marker should sit on, and whether the lock is hard. Fires on engage, on a target switch while
        /// locked, and on disengage (id None, point null, locked false).
        /// </summary>
        public event Action<CombatantId, Transform, bool> LockTargetChanged;

        public CameraMode Current => _mode;
        public CameraContext Context => context;
        public bool HardLocked => _hardLocked;
        public bool UiVisible => ProfileFor(_mode).uiVisible;
        public Transform PlayerRoot => _playerRoot;
        public CinemachineBrain Brain => brain;
        public CinemachineTargetGroup FramingGroup => framingGroup;
        /// <summary>The hard-locked combatant, or None. Soft framing never reports a lock.</summary>
        public CombatantId LockedTargetId => _hardLocked ? _lockedId : CombatantId.None;
        /// <summary>The world point a lock marker should be drawn on, or null when no hard lock is live.</summary>
        public Transform LockedTargetPoint
        {
            get
            {
                if (!_hardLocked || _lockedId.IsNone) return null;
                LockTarget t;
                return TryFindTarget(_lockedId, out t) ? t.Point : null;
            }
        }
        /// <summary>The target the camera is currently framing (locked target, else the soft primary), or None.</summary>
        public CombatantId FramedTargetId => _hardLocked && !_lockedId.IsNone ? _lockedId : _primaryId;
        /// <summary>The last HUD-safe solution: composition, dolly, the predicted pose and the framed box in NDC.</summary>
        public FramingSolution LastFraming => _lastFraming;
        public bool HasFraming => _hasFraming;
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
            RegisterLockTarget(id, lockPoint, TargetGroupRadius, TargetFramingAbove, TargetFramingBelow);
        }

        /// <summary>
        /// Bosses/scene generators: the lock point plus the silhouette box the HUD-safe framing must keep readable —
        /// <paramref name="radius"/> lateral half-width, <paramref name="above"/>/<paramref name="below"/> metres from the lock
        /// point to the top and to the feet. Wrong numbers only cost framing margin; they can never move combat truth.
        /// </summary>
        public void RegisterLockTarget(CombatantId id, Transform lockPoint, float radius, float above, float below)
        {
            if (lockPoint == null) return;
            LockTarget t = new LockTarget
            {
                Id = id,
                Point = lockPoint,
                Radius = Mathf.Max(0.05f, radius),
                Above = Mathf.Max(0f, above),
                Below = Mathf.Max(0f, below)
            };
            bool replaced = false;
            for (int i = 0; i < _lockTargets.Count; i++)
                if (_lockTargets[i].Id == id) { _lockTargets[i] = t; replaced = true; break; }
            if (!replaced) _lockTargets.Add(t);
            if (_primaryId.IsNone) _primaryId = id;
            if (_hardLocked && _lockedId == id) RaiseLockTargetChanged();
            ReevaluateCombatMode();
        }

        public void UnregisterLockTarget(CombatantId id)
        {
            for (int i = _lockTargets.Count - 1; i >= 0; i--) if (_lockTargets[i].Id == id) _lockTargets.RemoveAt(i);
            if (_primaryId == id) _primaryId = _lockTargets.Count > 0 ? _lockTargets[0].Id : CombatantId.None;
            bool wasLocked = _lockedId == id && _hardLocked;
            if (_lockedId == id) { _lockedId = CombatantId.None; _hardLocked = false; }
            if (wasLocked) RaiseLockTargetChanged();
            ReevaluateCombatMode();
        }

        private bool TryFindTarget(CombatantId id, out LockTarget target)
        {
            for (int i = 0; i < _lockTargets.Count; i++)
                if (_lockTargets[i].Id == id) { target = _lockTargets[i]; return true; }
            target = default;
            return false;
        }

        private void RaiseLockTargetChanged()
        {
            Action<CombatantId, Transform, bool> h = LockTargetChanged;
            if (h == null) return;
            h(LockedTargetId, LockedTargetPoint, _hardLocked);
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

        private bool TryCurrentTarget(out LockTarget target)
        {
            CombatantId id = FramedTargetId;
            if (id.IsNone) { target = default; return false; }
            return TryFindTarget(id, out target);
        }

        private Transform CurrentTargetPoint()
        {
            LockTarget t;
            return TryCurrentTarget(out t) ? t.Point : null;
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
                if (!_framingSeeded) { _composition = p.screenPosition; _dolly = p.distance; _framingSeeded = true; }
                composer.CameraDistance = _dolly;
                composer.Damping = p.damping;
                composer.Composition.ScreenPosition = _composition;
                composer.Composition.DeadZone.Enabled = p.deadZone.x > 0f || p.deadZone.y > 0f;
                composer.Composition.DeadZone.Size = p.deadZone;
                composer.Lookahead.Enabled = false;
                composer.CenterOnActivate = true;
            }

            LockTarget targetInfo;
            bool hasTarget = TryCurrentTarget(out targetInfo) && targetInfo.Point != null;
            bool useGroup = framingGroup != null && _playerRoot != null && ((hasTarget && p.targetWeight > 0f) || _reframeAnchor != null);
            if (useGroup)
            {
                RebuildGroup(p, hasTarget ? targetInfo.Point : null);
                live.Target.TrackingTarget = framingGroup.transform;
            }
            else
            {
                live.Target.TrackingTarget = _playerRoot;
            }
            live.Target.CustomLookAtTarget = false;

            // Fix wave 2: CinemachineGroupFraming is retired. It framed a bounding sphere against a fraction of the screen with
            // no knowledge of the HUD, which is exactly how the target ended up parked under the target bar (E5/E6). The
            // HUD-safe solver in LateUpdate owns composition and dolly now; the component stays on the prefab but stays off.
            CinemachineGroupFraming framing;
            if (live.TryGetComponent(out framing) && framing.enabled) framing.enabled = false;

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
            // GroupAverage, not GroupCenter: targetWeight/playerWeight are documented as a weighted average and the framing
            // solver predicts the tracked point from exactly those weights. Set here as well as in CameraRigBuilder so a prefab
            // generated before this change is corrected at runtime without a regenerate.
            framingGroup.PositionMode = CinemachineTargetGroup.PositionModes.GroupAverage;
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

        /// <summary>
        /// The HUD-safe reframe (defects 8/11). Runs after the render roots have been interpolated for this frame and before
        /// the CinemachineBrain writes the camera in its own LateUpdate (execution order -1400 &lt; the brain's).
        /// </summary>
        private void LateUpdate()
        {
            UpdateFraming();
        }

        /// <summary>
        /// Solves the composition for this frame and writes it into the live composer. Presentation only: nothing here reads or
        /// writes combat state, and the solver never touches the FOV, so px/m stays constant (A5).
        /// </summary>
        public void UpdateFraming()
        {
            _hasFraming = false;
            CinemachineCamera live = LiveCamera;
            if (live == null || _playerRoot == null) return;
            CinemachinePositionComposer composer;
            if (!live.TryGetComponent(out composer)) return;

            CameraModeProfile p = ProfileFor(_mode);
            FramingRequest r;
            if (!TryBuildFramingRequest(p, live, composer, out r)) return;

            FramingSolution s = CameraFramingSolver.Solve(in r);
            _lastFraming = s;
            _hasFraming = true;

            float tau = _mode == CameraMode.HardLockCombat ? LockFramingSmoothSeconds : FramingSmoothSeconds;
            float k = tau <= 1e-4f ? 1f : 1f - Mathf.Exp(-Mathf.Max(0f, Time.deltaTime) / tau);
            if (!_framingSeeded) { _composition = s.ScreenPosition; _dolly = s.Distance; _framingSeeded = true; k = 1f; }
            _composition = Vector2.Lerp(_composition, s.ScreenPosition, k);
            _dolly = Mathf.Lerp(_dolly, s.Distance, k);

            composer.Composition.ScreenPosition = _composition;
            composer.CameraDistance = _dolly;
        }

        private bool TryBuildFramingRequest(CameraModeProfile p, CinemachineCamera live, CinemachinePositionComposer composer, out FramingRequest r)
        {
            r = default;
            Transform tracking = live.Target.TrackingTarget;
            if (tracking == null) return false;
            // The group publishes its weighted average in its own LateUpdate, which runs after this one (execution order -1400
            // vs its default 0). DoUpdate is idempotent per frame, so pulling it forward costs nothing and removes a frame of
            // lag between the actors moving and the framing that is solved for them.
            if (framingGroup != null && tracking == framingGroup.transform) framingGroup.DoUpdate();

            UnityEngine.Camera output = brain != null ? brain.OutputCamera : null;
            float aspect = output != null && output.aspect > 0.01f ? output.aspect : CameraFrameMath.SafeAspect;

            r.Rotation = live.transform.rotation;
            r.FieldOfView = p.fieldOfView;
            r.Aspect = aspect;
            r.TrackingPoint = tracking.position + tracking.rotation * composer.TargetOffset;
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.Distance = p.distance;
            r.MinDistance = Mathf.Min(p.zoomMin, p.distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, p.distance);
            r.AllowDolly = p.allowDolly;
            r.Player = new FramingSubject(_playerRoot.position, PlayerGroupRadius, PlayerFramingAbove, PlayerFramingBelow);

            LockTarget t;
            bool hasTarget = TryCurrentTarget(out t) && t.Point != null && p.targetWeight > 0f;
            if (hasTarget) r.Target = new FramingSubject(t.Point.position, t.Radius, t.Above, t.Below);
            r.HasTarget = hasTarget;

            if (_reframeAnchor != null)
            {
                r.Cue = new FramingSubject(_reframeAnchor.position, CueGroupRadius, CueFramingAbove, CueFramingBelow);
                r.HasCue = true;
            }

            r.Limits = p.hudSafe ? FramingLimits.Default : FramingLimits.Default.WithTopReserved(FramingLimits.Default.Side);
            return true;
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
            bool wasLocked = _hardLocked;
            CombatantId wasId = _lockedId;
            _hardLocked = e.Locked;
            _lockedId = e.Locked ? e.Target : CombatantId.None;
            if (CameraModeRules.IsCombat(_mode) || _mode == CameraMode.PracticeReplay) RequestMode(BaseCombatMode(), CameraModeReason.LockChanged);
            else Apply(_mode); // sticky modes keep framing rules but follow the new target
            // Publish after Apply so a marker drawn from this event sees the framing it will be composited against.
            if (wasLocked != _hardLocked || wasId != _lockedId) RaiseLockTargetChanged();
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
