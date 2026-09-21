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
        /// <summary>Spec §11.1 starting yaw (42–48°). The authored azimuth every fixed-angle prop in the hub is built for.</summary>
        public const float DefaultArenaYawDegrees = 45f;
        /// <summary>Spec §11.1 starting pitch (48–56°).</summary>
        public const float DefaultArenaPitchDegrees = 52f;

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
        /// <summary>Degrees of yaw per unit of mouse delta at sensitivity 1 (a 400 px flick sweeps the hub camera about a quarter turn).</summary>
        public const float MouseOrbitDegreesPerUnit = 0.22f;
        /// <summary>Degrees of yaw per second at full stick deflection and sensitivity 1.</summary>
        public const float PadOrbitDegreesPerSecond = 140f;
        /// <summary>Normalized zoom bias per second at full axis deflection (about 1.4 s from the authored distance to either end of the band).</summary>
        public const float ZoomBiasPerSecond = 0.7f;
        /// <summary>Normalized zoom bias per mouse-wheel notch at sensitivity 1 (four notches crosses the band).</summary>
        public const float MouseZoomBiasPerNotch = 0.25f;
        /// <summary>Safe-frame margin the combat orbit governor adds on top of the profile's, to cover the composer's damping lag (R-033).</summary>
        public const float OrbitSafetyMarginBonus = 0.04f;
        /// <summary>Resolution of the governor's walk from the requested offset down to zero (12 steps = 1° at the shipped allowance).</summary>
        public const int OrbitSafetySteps = 12;
        /// <summary>
        /// BossPerception.SafeFrameMargin — the margin the boss's own attack gate uses. Duplicated here rather than
        /// referenced because Bellwrought.Bosses must never be visible from Camera (SHARED_CONTRACTS §9), and it is the
        /// FLOOR the governor falls back to, never a value it relaxes past.
        /// </summary>
        public const float GateSafeFrameMargin = 0.06f;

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
        [SerializeField, Tooltip("Spec §11.1 yaw 42–48°.")] private float arenaYawDegrees = DefaultArenaYawDegrees;
        [SerializeField, Tooltip("Spec §11.1 pitch 48–56°.")] private float arenaPitchDegrees = DefaultArenaPitchDegrees;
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

        // ---- player camera control (O-D1) and the settings that shape it. Every one of these had zero consumers before
        // Wave D: SettingsData.camera was a document nothing read (D-5).
        private CameraOrbitState _orbit;
        private float _appliedOrbitYaw;
        private float _mouseSensitivity = 1f;
        private float _padSensitivityX = 1f;
        private float _padSensitivityY = 1f;
        private bool _invertX;
        private bool _invertY;
        private bool _autoRecenter = true;
        private float _aimLeadScale = 1f;
        private float _bossFramingIntensity = 1f;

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

        /// <summary>
        /// Per-boss zoom band (§16.3), validated before it is committed. Scene generators should use this rather than
        /// mutating the object <see cref="ProfileFor"/> hands back: that returns a LIVE reference into this service's own
        /// profile array, so an in-place edit is a write to whatever object the caller happens to be holding — safe today
        /// only because the arena generator instantiates the rig prefab first, and one refactor away from writing the
        /// shared asset. This overload clones, applies, validates and only then commits, and reports the rejection.
        /// </summary>
        public bool SetZoomBand(CameraMode mode, float zoomMin, float zoomMax, out string problem)
        {
            CameraModeProfile current = ProfileFor(mode);
            if (Mathf.Approximately(current.zoomMin, zoomMin) && Mathf.Approximately(current.zoomMax, zoomMax))
            {
                problem = null;
                return false; // already there: nothing to record
            }
            CameraModeProfile candidate = current.Clone();
            candidate.zoomMin = zoomMin;
            candidate.zoomMax = zoomMax;
            candidate.distance = Mathf.Clamp(candidate.distance, zoomMin, zoomMax);
            if (!candidate.IsWithinSpec(out problem)) return false;
            profiles[(int)mode] = candidate;
            if (mode == _mode) Apply(_mode);
            return true;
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
            // A context change is a new room: the player's orbit and dolly do not follow them through the door.
            _orbit.SnapToCentre();
            ApplyOrientation();
            PullSettings();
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

        // ------------------------------------------------------------------ player camera control (O-D1)
        //
        // The three names below are the surface Wave D fixed for the input lane (D5: CameraOrbit Vector2, CameraZoom Axis,
        // CameraRecenter Button). They are ABSOLUTE setters — degrees and a normalized bias — so a test can put the camera
        // exactly where it wants it. Input is a rate, not a position, so the lane should drive OrbitFromInput/ZoomFromInput
        // instead: those are the ones that consume mouseSensitivity, controllerSensitivityX/Y and invertX/Y, and a caller
        // that goes straight to SetOrbit silently bypasses every one of those settings.

        /// <summary>Yaw offset from the authored arena angle, degrees. Clamped to the live mode's allowance (free in the hub).</summary>
        public void SetOrbit(float yawOffsetDegrees)
        {
            _orbit.SetYaw(yawOffsetDegrees, OrbitTuning());
            ApplyOrientation();
        }

        /// <summary>Dolly bias across the mode's zoom range: −1 = zoomMin, 0 = the authored distance, +1 = zoomMax. Hub only; a fight keeps the authored distance.</summary>
        public void SetZoomBias(float bias)
        {
            _orbit.SetZoomBias(bias, OrbitTuning());
        }

        /// <summary>Put the camera back behind the authored angle and distance (the CameraRecenter button).</summary>
        public void Recenter()
        {
            _orbit.Recenter();
        }

        /// <summary>
        /// The orbit path the input lane should use: a raw look vector, whether it came from a mouse delta (pixels, already
        /// frame-scaled) or a stick (−1..1, integrated over time), and the frame's delta time. Applies sensitivity and
        /// inversion from SettingsData.camera. Only the X axis moves: spec §11.1 forbids user-controlled vertical orbit.
        /// </summary>
        public void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds)
        {
            CameraOrbitTuning t = OrbitTuning();
            if (t.YawLimitDegrees <= 0f) return;
            float x = _invertX ? -look.x : look.x;
            float degrees = fromMouse
                ? x * MouseOrbitDegreesPerUnit * _mouseSensitivity
                : x * PadOrbitDegreesPerSecond * _padSensitivityX * Mathf.Max(0f, deltaSeconds);
            if (Mathf.Abs(degrees) < 1e-5f) return;
            _orbit.AddYaw(degrees, t);
            ApplyOrientation();
        }

        /// <summary>
        /// ICameraControl.ZoomFromInput. <paramref name="axis"/> is positive for CLOSER, which is the opposite sign to the
        /// dolly bias (+1 = zoomMax = further out), so it is negated here. A wheel notch is an impulse and is NOT
        /// multiplied by frame time; a held axis is a rate and is.
        /// <para>
        /// controllerSensitivityY scales it because the pad binding is a Y axis, but invertY deliberately does not: that
        /// setting means "invert vertical LOOK", and inverting a zoom because the player prefers inverted look would be a
        /// surprise, not a preference.
        /// </para>
        /// </summary>
        public void ZoomFromInput(float axis, bool fromMouse, float deltaSeconds)
        {
            if (Mathf.Abs(axis) < 1e-5f) return;
            float delta = fromMouse
                ? -axis * MouseZoomBiasPerNotch * _mouseSensitivity
                : -axis * ZoomBiasPerSecond * _padSensitivityY * Mathf.Max(0f, deltaSeconds);
            _orbit.AddZoomBias(delta, OrbitTuning());
        }

        /// <summary>Degrees the player has orbited away from the authored arena yaw (what they asked for).</summary>
        public float OrbitYawDegrees => _orbit.YawOffsetDegrees;
        /// <summary>Degrees the camera actually took, after the combat safe-frame governor. Equal to <see cref="OrbitYawDegrees"/> in the hub.</summary>
        public float AppliedOrbitYawDegrees => _appliedOrbitYaw;
        /// <summary>Normalized dolly bias, −1..+1.</summary>
        public float ZoomBias => _orbit.ZoomBias;
        /// <summary>The live mode's bound on |orbit yaw|. 180 in the hub, <see cref="CameraModeProfile.CombatOrbitAllowanceDegrees"/> in a fight, 0 where the camera is the author's.</summary>
        public float OrbitLimitDegrees => OrbitTuning().YawLimitDegrees;
        /// <summary>True while the yaw offset is easing back to the authored angle.</summary>
        public bool IsRecentering => _orbit.IsRecentering;
        /// <summary>The camera distance the framing request starts from, after the dolly bias.</summary>
        public float BiasedDistance
        {
            get
            {
                CameraModeProfile p = ProfileFor(_mode);
                return _orbit.DistanceFor(p.distance, Mathf.Min(p.zoomMin, p.distance), Mathf.Max(p.zoomMax, p.distance));
            }
        }

        private CameraOrbitTuning OrbitTuning()
        {
            return ProfileFor(_mode).OrbitTuning(_autoRecenter);
        }

        // ------------------------------------------------------------------ settings (SettingsData.camera finally has a reader)

        /// <summary>
        /// Applies the camera section of the settings document. Before Wave D every field here was written to disk, clamped,
        /// versioned, migrated — and read by nothing but a hub plaque that printed it (D-5). The shake percent and reduced
        /// motion go to the impulse budget, the sensitivities and inversion to the orbit, autoRecenter to the ease,
        /// softLockStrength to the combat mode, aimLead to the composer offset and bossFramingIntensity to the framing pull.
        /// </summary>
        public void ApplyCameraSettings(SettingsData settings)
        {
            if (settings == null) return;
            settings.NormalizeSections();
            SettingsData.CameraSettings c = settings.camera;
            _mouseSensitivity = Mathf.Clamp(c.mouseSensitivity, 0.1f, 5f);
            _padSensitivityX = Mathf.Clamp(c.controllerSensitivityX, 0.1f, 5f);
            _padSensitivityY = Mathf.Clamp(c.controllerSensitivityY, 0.1f, 5f);
            _invertX = c.invertX;
            _invertY = c.invertY;
            _autoRecenter = c.autoRecenter;
            _aimLeadScale = Mathf.Clamp01(c.aimLead);
            _bossFramingIntensity = Mathf.Clamp01(c.bossFramingIntensity);
            if (impulseService != null)
            {
                impulseService.SetShakeScale(Mathf.Clamp01(c.cameraShakePercent / 100f));
                impulseService.SetReducedMotion(settings.accessibility != null && settings.accessibility.reducedMotion);
            }
            bool soft = c.softLockStrength > 0f;
            if (soft != softLockEnabled) SetSoftLockEnabled(soft);
            else Apply(_mode);
        }

        /// <summary>Pulls the current settings document from the flow's SettingsService, if one exists yet. Safe in tests and in scenes opened on their own.</summary>
        private void PullSettings()
        {
            GameFlow flow = GameFlow.Current;
            if (flow == null) return;
            SettingsService service = flow.Settings;
            if (service == null || service.Current == null) return;
            ApplyCameraSettings(service.Current);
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
            _orbit.SnapToCentre();
            ApplyOrientation();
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

        /// <summary>
        /// Writes the authored arena angle plus the player's yaw orbit onto every vcam. Pitch is never touched: §11.1's
        /// "no user-controlled vertical orbit during combat" is enforced by there being no vertical orbit at all.
        /// <para>
        /// The composer derives the camera POSITION from this rotation, so writing yaw here is the whole orbit: the camera
        /// swings around the tracking point at the current dolly distance, the framing solver re-solves against the new
        /// rotation on the same frame (it reads <c>live.transform.rotation</c>), and CameraFrameService snapshots the pose
        /// that actually rendered — which is why the orbit bound, not the safe-frame margin, is what keeps R-033 closed.
        /// </para>
        /// </summary>
        private void ApplyOrientation()
        {
            _appliedOrbitYaw = ResolveAppliedOrbit(_orbit.YawOffsetDegrees);
            Quaternion rot = RotationFor(_appliedOrbitYaw);
            if (labCamera != null) labCamera.transform.rotation = rot;
            if (arenaCamera != null) arenaCamera.transform.rotation = rot;
            if (hubCamera != null) hubCamera.transform.rotation = rot;
        }

        /// <summary>The authored arena angle with a yaw offset applied. Pitch is never a function of input.</summary>
        public Quaternion RotationFor(float yawOffsetDegrees)
        {
            return Quaternion.Euler(arenaPitchDegrees, arenaYawDegrees + yawOffsetDegrees, 0f);
        }

        /// <summary>
        /// How much of the player's requested orbit the camera may actually take, given that the boss's own attack gate
        /// reads the resulting frame (R-033).
        /// <para>
        /// The bound in <see cref="CameraModeProfile.rotationAllowanceDegrees"/> is not sufficient on its own, and the
        /// sweep in CameraOrbitSafeFrameTests is what says so: at the wider separations the 12.5 m court allows, the
        /// authored framing is already within a degree or two of losing the boss, so a FIXED allowance safe for every
        /// pair would have to be 0–1° — not a camera. So the allowance is the ceiling and this is the governor: the
        /// requested offset is walked down toward zero until the frame it produces still holds the boss. The player keeps
        /// the full swing at melee range (measured: 2 460 of 2 460 pairs inside 6 m) and loses it only while the pair is
        /// stretched across the court, which is exactly when the authored angle should be governing anyway (O-D1).
        /// </para>
        /// <para>
        /// The margin used here is deliberately stricter than the brain's (0.06) and than the profile's (0.08): the
        /// composer damps toward the solved pose, so the pose that actually renders lags the one solved here, and the
        /// headroom is what covers that lag. The gate's own margin is never touched.
        /// </para>
        /// </summary>
        private float ResolveAppliedOrbit(float requested)
        {
            if (Mathf.Abs(requested) < 1e-4f) return 0f;
            CameraModeProfile p = ProfileFor(_mode);
            if (p.freeOrbit) return requested;              // the hub has no boss to lose
            if (p.targetWeight <= 0f) return requested;     // nothing is being gated on this frame
            LockTarget t;
            if (!TryCurrentTarget(out t) || t.Point == null) return requested;
            CinemachineCamera live = LiveCamera;
            CinemachinePositionComposer composer;
            if (live == null || _playerRoot == null || !live.TryGetComponent(out composer)) return requested;

            float margin = Mathf.Min(0.45f, p.safeFrameMargin + OrbitSafetyMarginBonus);
            Vector3 lockPoint = t.Point.position;
            Vector3 feet = lockPoint - Vector3.up * t.Below;   // the point BossPerception hands the gate is the boss ROOT
            FramingRequest r;
            // Every field of the request except Rotation is rotation-independent, so it is built once and the governor
            // overrides the rotation per candidate.
            if (!TryBuildFramingRequest(p, live, composer, RotationFor(requested), out r)) return requested;
            return CameraOrbitGovernor.Resolve(r, arenaPitchDegrees, arenaYawDegrees, requested, lockPoint, feet,
                margin, GateSafeFrameMargin, OrbitSafetySteps);
        }

        /// <summary>Writes the mode profile into the live CinemachineCamera and its pipeline. Idempotent.</summary>
        public void Apply(CameraMode mode)
        {
            CameraModeProfile p = ProfileFor(mode);
            // The new mode may bound the orbit more tightly than the old one did (hub 180° → combat 12°).
            _orbit.ClampTo(p.OrbitTuning(_autoRecenter));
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
            {
                // SettingsData.camera.bossFramingIntensity scales how hard the boss DRAGS the tracked point, and nothing
                // else. It deliberately cannot remove the boss from the framing subjects (TryBuildFramingRequest keys that
                // off the AUTHORED weight), because a setting that let the player stop framing the boss would be a setting
                // that switched the boss's attacks off through its own off-screen gate — R-033 by the back door.
                float weight = Mathf.Max(0.01f, p.targetWeight * _bossFramingIntensity);
                list.Add(new CinemachineTargetGroup.Target { Object = target, Weight = weight, Radius = TargetGroupRadius });
            }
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
            float leadFraction = Mathf.Min(p.aimLeadFraction, 0.08f) * _aimLeadScale; // SettingsData.camera.aimLead, 0–1
            if (_player == null || leadFraction <= 0f || live.Target.TrackingTarget != _playerRoot)
            {
                if (composer.TargetOffset != Vector3.zero) composer.TargetOffset = Vector3.zero;
                return;
            }
            float visibleWidth = 2f * p.distance * Mathf.Tan(p.fieldOfView * 0.5f * Mathf.Deg2Rad) * CameraFrameMath.SafeAspect;
            float leadMetres = leadFraction * visibleWidth;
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
            // Scaled deltaTime on purpose: at timeScale 0 (pause) the camera must stop where it is, and the brain is
            // already configured with IgnoreTimeScale = false so its blends freeze too.
            _orbit.Tick(Time.deltaTime, OrbitTuning());
            ApplyOrientation();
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
            if (!TryBuildFramingRequest(p, live, composer, RotationFor(_appliedOrbitYaw), out r)) return;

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

        private bool TryBuildFramingRequest(CameraModeProfile p, CinemachineCamera live, CinemachinePositionComposer composer, Quaternion rotation, out FramingRequest r)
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

            r.Rotation = rotation;
            r.FieldOfView = p.fieldOfView;
            r.Aspect = aspect;
            r.TrackingPoint = tracking.position + tracking.rotation * composer.TargetOffset;
            r.PreferredScreenPosition = p.screenPosition;
            r.PreferPairCentre = p.preferPairCentre;
            r.MinDistance = Mathf.Min(p.zoomMin, p.distance);
            r.MaxDistance = Mathf.Max(p.zoomMax, p.distance);
            // The player's dolly bias moves the distance the solver STARTS from; the solver may still pull further out to
            // fit the pair, never further in than the bias asked for. In a fight the bias is pinned to 0 (O-D1).
            r.Distance = _orbit.DistanceFor(p.distance, r.MinDistance, r.MaxDistance);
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
                events.Subscribe<SettingsChanged>(OnSettingsChanged),
            };
            PullSettings();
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

        /// <summary>
        /// SettingsService applied a change. The event carries only which sections moved, so the document itself is pulled
        /// from the flow's service; Camera and Accessibility are the two sections that reach this rig.
        /// </summary>
        private void OnSettingsChanged(SettingsChanged e)
        {
            if ((e.Sections & (SettingsSection.Camera | SettingsSection.Accessibility)) == SettingsSection.None) return;
            PullSettings();
        }

        private void TryResolvePendingReframe(string cueId, Vector3 worldPos)
        {
            if (_pendingCueId == null || cueId != _pendingCueId || cueProbe == null) return;
            cueProbe.position = worldPos;
            BeginReframe(cueProbe, _pendingLead);
        }
    }
}
