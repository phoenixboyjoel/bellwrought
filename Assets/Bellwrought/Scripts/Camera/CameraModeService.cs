// Bellwrought.Camera — the one authority over camera modes and the orbit that replaced the fixed 2.5D lens
// (SHARED_CONTRACTS 2/7; D-024a-d, Wave E lane E1). It subscribes to LockChanged / PlayerStateChanged /
// BossStateChanged / ControlLock / ControlReturn / TelegraphStarted and never writes facing, lock state or player state.
// Framing follows the player's RENDER root (the interpolated visual, R-014), never the simulation root.
//
// WHAT WAVE E CHANGED HERE, in one paragraph. The old apply path wrote Quaternion.Euler(arenaPitch, arenaYaw + orbit, 0)
// onto every vcam each LateUpdate and let CinemachinePositionComposer derive the camera POSITION from that rotation,
// with a HUD-safe solver rewriting the composer's screen position and dolly every frame and a governor walking the yaw
// offset back down until the boss stayed inside its own attack gate. All of that is gone. The camera position now orbits
// the player on a sphere (CameraOrbitSolver) and the look direction is derived from where it lands; the composer, the
// target group, the framing solver and the orbit governor are deleted, not disabled. The vcams carry no Body or Aim
// component at all, so CinemachineCamera reads their transform as the camera state — which is the pose written here.
// Cinemachine still owns blending (the brain), shake (the impulse listener) and obstacle avoidance (the deoccluder,
// which corrects the position after this and is why CameraFrameService snapshots the RENDERED pose, not this one).
//
// LOCK-ON DRIVES THE CAMERA (D-024d). LockTargetChanged / LockedTargetPoint / RegisterLockTarget were published in
// Wave D with zero subscribers, and cycle 1 filed "hard lock does nothing visible" because the lock only moved a
// framing midpoint. A hard lock now owns the yaw outright: the camera yaw IS the bearing from the player to the
// target's lock point, and the pitch is solved so the pair is framed.
//
// WAVE G (G1) changed four things in this file, all of them things the player can feel:
//
//   * EXECUTION ORDER -1400 -> -100 (defect 7). The orbit was solved from a player render root that
//     PlayerController.LateUpdate writes at -800, i.e. from LAST FRAME's position: 0.403 m of lag at 60 fps in
//     FreeCombat, constant, which reads as mush rather than as judder. CinemachineBrain carries no
//     [DefaultExecutionOrder] at all (checked against the 3.1.7 source, CinemachineBrain.cs:24-29), so it runs at 0 and
//     any negative order still solves before it. -100 is after every writer this camera reads except the boss's
//     SimPoseInterpolator, which sits at +100 and is not this lane's to move — see the shared-contract request in
//     Docs/WaveG/G1_CAMERA.md. Nothing in Awake or OnEnable here depends on the old order: the only Awake work is
//     profile validation and making the pivot child, and Subscribe/PullSettings already no-op until Bind() lands.
//   * THE DEOCCLUDER PROTECTS THE PLAYER, NOT THE AIM POINT (defect 3). OrbitPivot used to be parked on the solved aim
//     point, which under a hard lock is 55% of the way to the boss, so MinimumDistanceFromTarget — measured from
//     state.ReferenceLookAt (CinemachineDeoccluder.cs:611/850-855/903-905) — protected a point in mid-air between the
//     two actors and let the camera pass THROUGH the player: at a 4 m separation it settled 1.53 m past their head, on
//     the far side. It is now parked on the orbit pivot, which is the player's own neck line, so the clamp and the
//     obscured-target metric both mean what their names say and free combat and hard lock finally clamp the same way.
//   * MODE CHANGES BLEND (defect 6). SetLive switches vcams by CameraContext, so a mode change inside one room left the
//     same vcam live and the brain had nothing to blend between; and WritePose wrote an identical pose to all three
//     vcams anyway, so even a real swap would have blended a pose into itself. Rather than invent per-mode vcams, the
//     blend happens HERE, over the numbers the solve actually reads (radius, lens, pivot, aim, shoulder), across the
//     incoming mode's transitionSeconds. Writing the same pose to all three vcams is kept deliberately: it is what
//     makes a CONTEXT change (a real vcam swap, into a room the player has been teleported to) cut instead of swooping
//     across the map.
//   * A REFRAME PULL IS A NUDGE, NOT AN INPUT. ApplyReframePull drove the camera through SetYaw, which marks player
//     input, which zeroes the idle timer, which re-arms the 0.25 s gate the pull had just passed — one 3.64% pull every
//     0.267 s, so a cue lasting about a second closed 6% of its angle instead of 63% — and which also cleared the
//     recentring flag, so a live cue suppressed auto-recentre for its whole duration.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using Unity.Cinemachine;
using UnityEngine;

namespace Bellwrought.Camera
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]      // after PlayerController (-800) writes the render root, before CinemachineBrain (0)
    public sealed class CameraModeService : MonoBehaviour
    {
        /// <summary>
        /// The azimuth the hub's fixed-angle props were authored against (plaques lean toward it). It is no longer the
        /// camera's angle — the camera has no authored angle any more — but the geometry that was built for it is still
        /// in the scene, so the constant stays as the ORIENTATION OF THE BUILDING, not of the lens.
        /// </summary>
        public const float DefaultArenaYawDegrees = 45f;

        public const float PlayerGroupRadius = 0.6f;
        public const float TargetGroupRadius = 1.2f;
        /// <summary>A reframe holds the cue in view for lead + this many seconds after the request.</summary>
        public const float ReframeHoldSeconds = 1.0f;
        /// <summary>Time constant with which a reframe swings the camera toward its cue.</summary>
        public const float ReframeTurnSeconds = 0.45f;
        /// <summary>A reframe must never wrestle the stick: it only pulls once the player has been idle this long.</summary>
        public const float ReframeIdleGateSeconds = 0.25f;

        // ---- actor extents (metres). The projection helpers need a box per actor. Defaults describe the shipped
        // actors: the player capsule is 1.7 m tall on a render root at the feet (PlayerBaseline.asset), and the Practice
        // Effigy's lock point is its chest at 1.3 m with the yoke top at 2.41 m (PracticeEffigyGenerator).
        // RegisterLockTarget's five-argument overload replaces the target numbers per boss.
        /// <summary>Metres from the player's render root (feet) to the top of the silhouette.</summary>
        public const float PlayerFramingAbove = 1.75f;
        public const float PlayerFramingBelow = 0.05f;
        /// <summary>Metres from a lock point (chest) to the top of the target's silhouette.</summary>
        public const float TargetFramingAbove = 1.2f;
        /// <summary>Metres from a lock point down to the target's feet.</summary>
        public const float TargetFramingBelow = 1.3f;

        /// <summary>Degrees of yaw per unit of mouse delta at sensitivity 1 (a 400 px flick sweeps about a quarter turn).</summary>
        public const float MouseOrbitDegreesPerUnit = 0.22f;
        /// <summary>Degrees of PITCH per unit of mouse delta. Lower than yaw on purpose: the pitch band is 78 degrees wide and the yaw band is the whole circle.</summary>
        public const float MousePitchDegreesPerUnit = 0.16f;
        /// <summary>Degrees of yaw per second at full stick deflection and sensitivity 1.</summary>
        public const float PadOrbitDegreesPerSecond = 140f;
        /// <summary>Degrees of pitch per second at full stick deflection and sensitivity 1.</summary>
        public const float PadPitchDegreesPerSecond = 90f;
        /// <summary>Normalized zoom bias per second at full axis deflection.</summary>
        public const float ZoomBiasPerSecond = 0.7f;
        /// <summary>Normalized zoom bias per mouse-wheel notch at sensitivity 1.</summary>
        public const float MouseZoomBiasPerNotch = 0.25f;

        [SerializeField, Tooltip("One profile per CameraMode, indexed by the enum value.")]
        private CameraModeProfile[] profiles = CameraModeProfile.Defaults();
        [SerializeField] private CinemachineBrain brain;
        [SerializeField] private CinemachineCamera labCamera;
        [SerializeField] private CinemachineCamera arenaCamera;
        [SerializeField] private CinemachineCamera hubCamera;
        [SerializeField, Tooltip("Rig-owned transform parked on the orbit pivot; the deoccluder's protected point.")]
        private Transform orbitPivot;
        [SerializeField] private CameraImpulseService impulseService;
        [SerializeField, Tooltip("Rig-owned transform moved to a cue's world position when a reframe has no registered anchor.")]
        private Transform cueProbe;
        [SerializeField] private CameraContext context = CameraContext.Lab;
        [SerializeField, Tooltip("Camera yaw the rig starts at when it enters a room, degrees. Overwritten the moment the player's facing is known.")]
        private float spawnYawDegrees = DefaultArenaYawDegrees;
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

        // ---- the orbit itself
        private CameraOrbitState _orbit;
        private Vector3 _followPivot;
        private bool _followSeeded;
        private OrbitPose _lastPose;
        private bool _hasPose;
        private bool _profilesValidated;

        // ---- mode blending (defect 6). The numbers the solve reads, eased from the outgoing mode to the incoming one.
        private SolveParams _blendFrom;
        private float _blendRemaining;
        private float _blendDuration;
        private bool _blendValid;

        /// <summary>
        /// Everything about a mode that changes what the camera SEES. Blended across a mode change so FreeCombat ->
        /// HardLockCombat is a move rather than a cut: 4.0 -> 4.3 m of arm, a 0.20 -> 0.25 m aim lift, the aim point
        /// sliding out toward the boss, and the shoulder stepping in.
        /// </summary>
        private struct SolveParams
        {
            public float Radius, FieldOfView, PivotHeight, LookHeight, GroundClearance;
            public float LockMidBias, LockAimMaxAhead, Shoulder, Raise, LockAimWeight;

            public static SolveParams From(CameraModeProfile p, float radius, bool aimAtLock)
            {
                SolveParams s;
                s.Radius = radius;
                s.FieldOfView = p.fieldOfView;
                s.PivotHeight = p.pivotHeightMetres;
                s.LookHeight = p.lookHeightOffsetMetres;
                s.GroundClearance = p.groundClearanceMetres;
                s.LockMidBias = p.lockMidBias;
                s.LockAimMaxAhead = p.lockAimMaxAheadMetres;
                s.Shoulder = p.shoulderMetres;
                s.Raise = p.compositionRaiseMetres;
                s.LockAimWeight = aimAtLock ? 1f : 0f;
                return s;
            }

            public static SolveParams Lerp(in SolveParams a, in SolveParams b, float t)
            {
                SolveParams s;
                s.Radius = Mathf.Lerp(a.Radius, b.Radius, t);
                s.FieldOfView = Mathf.Lerp(a.FieldOfView, b.FieldOfView, t);
                s.PivotHeight = Mathf.Lerp(a.PivotHeight, b.PivotHeight, t);
                s.LookHeight = Mathf.Lerp(a.LookHeight, b.LookHeight, t);
                s.GroundClearance = Mathf.Lerp(a.GroundClearance, b.GroundClearance, t);
                s.LockMidBias = Mathf.Lerp(a.LockMidBias, b.LockMidBias, t);
                // NOT interpolated, and deliberately so: "0" means UNCAPPED rather than "zero metres", so there is no
                // meaningful value between a capped mode and an uncapped one. The aim handles the transition by
                // interpolating the two endpoints' aim POINTS instead (see AimFor), which is continuous whatever the
                // caps are; these two fields are carried only so a consumer of the blended params sees the incoming
                // mode's intent.
                s.LockAimMaxAhead = b.LockAimMaxAhead;
                s.Shoulder = Mathf.Lerp(a.Shoulder, b.Shoulder, t);
                s.Raise = Mathf.Lerp(a.Raise, b.Raise, t);
                s.LockAimWeight = Mathf.Lerp(a.LockAimWeight, b.LockAimWeight, t);
                return s;
            }
        }

        // ---- settings (SettingsData.camera)
        private float _mouseSensitivity = 1f;
        private float _padSensitivityX = 1f;
        private float _padSensitivityY = 1f;
        private bool _invertX;
        private bool _invertY;
        private bool _autoRecenter = true;
        private float _aimLeadScale = 1f;
        private float _bossFramingIntensity = 1f;
        /// <summary>SettingsData.camera.softLockStrength (0-1). Scales how fast an idle soft lock returns to the bearing; 0 turns the mode off entirely.</summary>
        private float _softLockStrength = 1f;

        /// <summary>from, to, reason.</summary>
        public event Action<CameraMode, CameraMode, CameraModeReason> ModeChanged;
        /// <summary>
        /// Presentation boundary for the lock marker: target id, the world transform the marker should sit on, and
        /// whether the lock is hard. Fires on engage, on a target switch while locked, and on disengage.
        /// </summary>
        public event Action<CombatantId, Transform, bool> LockTargetChanged;

        public CameraMode Current => _mode;
        public CameraContext Context => context;
        public bool HardLocked => _hardLocked;
        public bool UiVisible => ProfileFor(_mode).uiVisible;
        public Transform PlayerRoot => _playerRoot;
        public CinemachineBrain Brain => brain;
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
        /// <summary>The orbit pose solved this frame, BEFORE the deoccluder corrects it. The rendered pose is CameraFrameService's.</summary>
        public OrbitPose LastPose => _lastPose;
        public bool HasPose => _hasPose;
        /// <summary>Dev occlusion metrics (SHARED_CONTRACTS 7): ticks the follow target was obscured, and the longest single run.</summary>
        public long ObscuredTicks { get; private set; }
        public long LongestObscuredRunTicks { get; private set; }
        public int ObstructionsOver15Ticks { get; private set; }
        public bool ReframeActive => _reframeAnchor != null;

        public CameraModeProfile ProfileFor(CameraMode mode)
        {
            EnsureProfiles();
            int i = (int)mode;
            if (profiles[i] == null) profiles[i] = CameraModeProfile.Default(mode);
            return profiles[i];
        }

        /// <summary>Cheap per-call shape check. The expensive one is <see cref="ValidateProfilesOnce"/>.</summary>
        private void EnsureProfiles()
        {
            if (profiles != null && profiles.Length == CameraModeRules.ModeCount) return;
            profiles = CameraModeProfile.Defaults();
            _profilesValidated = true;
        }

        /// <summary>
        /// Guards the one failure mode a serialized profile array has, and it is a silent one: a prefab or scene
        /// authored before Wave E still deserializes cleanly and hands the game the OLD camera — 17 m at FOV 28, in a
        /// build whose code believes it has a 4 m one. Every retired number is outside the D-024a envelope, so
        /// IsWithinSpec is the detector: a profile the current envelope rejects is stale data, not a tuning choice, and
        /// it is reset with a loud line rather than obeyed. Run once, because it is ten validations.
        /// </summary>
        private void ValidateProfilesOnce()
        {
            if (_profilesValidated) return;
            _profilesValidated = true;
            EnsureProfiles();
            for (int i = 0; i < profiles.Length; i++)
            {
                string problem = ((CameraMode)i) + ": profile is null";
                if (profiles[i] != null && profiles[i].IsWithinSpec(out problem)) continue;
                DevLog.Warn("Camera", "serialized camera profiles are outside the D-024a envelope (" + problem
                    + "); resetting every mode to the shipped defaults. This asset predates Wave E — re-run "
                    + "regenerate_unity_content.ps1 -Only CameraRigGenerator.");
                profiles = CameraModeProfile.Defaults();
                return;
            }
        }

        /// <summary>
        /// Per-boss orbit band, validated before it is committed. Scene generators should use this rather than mutating
        /// the object <see cref="ProfileFor"/> hands back: that returns a LIVE reference into this service's own profile
        /// array. This overload clones, applies, validates and only then commits, and reports the rejection.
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
            Transform pivot, CameraImpulseService impulses, Transform probe)
        {
            brain = b; labCamera = lab; arenaCamera = arena; hubCamera = hub; orbitPivot = pivot; impulseService = impulses; cueProbe = probe;
            _profilesValidated = true;   // built from Defaults() by CameraRigBuilder; nothing was deserialized
            EnsureProfiles();
            UpdateOrbit(0f);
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
            // A context change is a new room: the camera is re-seated behind the player rather than carried through the door.
            _orbit = default;
            _followSeeded = false;
            _blendValid = false;              // and a new room cuts; it does not ease out of the old room's framing
            PullSettings();
            Apply(_mode);
            UpdateOrbit(0f);
        }

        /// <summary>
        /// The yaw the camera is placed at when it enters a room, before the player has a facing worth reading
        /// (ArenaDefinition's authored orientation is the natural source). It is a SEED, not a constraint: the first
        /// frame of player input or auto-recentre moves off it, which is the whole difference from the retired
        /// SetArenaOrientation, whose clamp to 42-48 / 48-56 degrees WAS the camera.
        /// </summary>
        public void SetSpawnYaw(float yawDegrees)
        {
            spawnYawDegrees = CameraOrbitState.Wrap180(yawDegrees);
            if (!_orbit.IsSeeded)
            {
                _orbit.SnapTo(spawnYawDegrees, ProfileFor(_mode).restPitchDegrees, OrbitTuning());
                UpdateOrbit(0f);
            }
        }

        public float SpawnYawDegrees => spawnYawDegrees;

        /// <summary>The player's interpolated render root (never the simulation root).</summary>
        public void SetPlayerVisualRoot(Transform root)
        {
            _playerRoot = root;
            _followSeeded = false;
            Apply(_mode);
            UpdateOrbit(0f);
        }

        /// <summary>Optional: committed facing, which is where "behind the player" is (Contracts interface; no Player reference).</summary>
        public void SetPlayerObservable(IPlayerObservable player)
        {
            _player = player;
        }

        /// <summary>
        /// Drops the follow lag and re-seats the pivot on the player this instant. A teleport (respawn, arena entry,
        /// a test moving the actors) must not drag the camera across the room at the follow time constant.
        /// </summary>
        public void SnapFollowToPlayer()
        {
            _followSeeded = false;
            UpdateOrbit(0f);
        }

        public void RegisterLockTarget(CombatantId id, Transform lockPoint)
        {
            RegisterLockTarget(id, lockPoint, TargetGroupRadius, TargetFramingAbove, TargetFramingBelow);
        }

        /// <summary>
        /// Bosses/scene generators: the lock point plus the silhouette box the framing measurements use —
        /// <paramref name="radius"/> lateral half-width, <paramref name="above"/>/<paramref name="below"/> metres from
        /// the lock point to the top and to the feet. Wrong numbers cost framing margin; they can never move combat truth.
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

        /// <summary>Target set or lock state changed: combat modes re-derive from lock/soft-lock; sticky/terminal modes only re-apply.</summary>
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

        // ------------------------------------------------------------------ player camera control
        //
        // SHARED-CONTRACT NOTE FOR LANE E2. ICameraControl.SetOrbit was documented as "absolute yaw OFFSET from the
        // authored arena angle". There is no authored arena angle any more, so the same method now means "absolute
        // camera yaw in world degrees", and OrbitFromInput's look.y — documented as unused because spec 11.1 forbade a
        // vertical orbit — is the PITCH axis. The signatures are unchanged on purpose: the input lane can bind the
        // vertical axis today without a Contracts edit, and the doc comments follow in E2's own file.

        /// <summary>Absolute camera yaw in world degrees. Wraps; a mode the player cannot drive ignores it.</summary>
        public void SetOrbit(float yawDegrees)
        {
            _orbit.SetYaw(yawDegrees, OrbitTuning());
            UpdateOrbit(0f);
        }

        /// <summary>Absolute camera pitch in degrees, positive looking DOWN, clamped to the mode's band.</summary>
        public void SetPitch(float pitchDegrees)
        {
            _orbit.SetPitch(pitchDegrees, OrbitTuning());
            UpdateOrbit(0f);
        }

        /// <summary>Dolly bias across the mode's zoom band: -1 = zoomMin, 0 = the authored radius, +1 = zoomMax. Hub only.</summary>
        public void SetZoomBias(float bias)
        {
            _orbit.SetZoomBias(bias, OrbitTuning());
        }

        /// <summary>Put the camera back behind the player, at the resting pitch and the authored radius.</summary>
        public void Recenter()
        {
            _orbit.Recenter();
        }

        /// <summary>
        /// The orbit path the input lane drives every rendered frame. <paramref name="look"/>.x is yaw and .y is PITCH
        /// (positive .y looks up, which is why it is negated into this file's positive-is-down convention). A mouse
        /// delta is an already-frame-scaled impulse; a stick is a rate multiplied by <paramref name="deltaSeconds"/>.
        /// Applies mouseSensitivity / controllerSensitivityX / controllerSensitivityY and invertX / invertY.
        /// </summary>
        public void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds)
        {
            CameraOrbitTuning t = OrbitTuning();
            if (!t.PlayerControlled) return;
            float x = _invertX ? -look.x : look.x;
            float y = _invertY ? -look.y : look.y;
            float dt = Mathf.Max(0f, deltaSeconds);
            float yaw = fromMouse
                ? x * MouseOrbitDegreesPerUnit * _mouseSensitivity
                : x * PadOrbitDegreesPerSecond * _padSensitivityX * dt;
            float pitch = fromMouse
                ? -y * MousePitchDegreesPerUnit * _mouseSensitivity
                : -y * PadPitchDegreesPerSecond * _padSensitivityY * dt;
            bool moved = false;
            if (Mathf.Abs(yaw) >= 1e-5f) { _orbit.AddYaw(yaw, t); moved = true; }
            if (Mathf.Abs(pitch) >= 1e-5f) { _orbit.AddPitch(pitch, t); moved = true; }
            if (moved) UpdateOrbit(0f);
        }

        /// <summary>
        /// ICameraControl.ZoomFromInput. <paramref name="axis"/> is positive for CLOSER, the opposite sign to the dolly
        /// bias (+1 = zoomMax = further out), so it is negated here. A wheel notch is an impulse and is NOT multiplied
        /// by frame time; a held axis is a rate and is.
        /// <para>
        /// controllerSensitivityY scales it because the pad binding is a Y axis, but invertY deliberately does not:
        /// that setting means "invert vertical LOOK", and inverting a zoom for it would be a surprise, not a preference.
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

        /// <summary>Absolute camera yaw in world degrees.</summary>
        public float OrbitYawDegrees => _orbit.YawDegrees;
        /// <summary>Absolute camera pitch in degrees, positive looking down.</summary>
        public float OrbitPitchDegrees => _orbit.PitchDegrees;
        /// <summary>Normalized dolly bias, -1..+1.</summary>
        public float ZoomBias => _orbit.ZoomBias;
        /// <summary>The live mode's pitch clamp, degrees.</summary>
        public float PitchMinDegrees => OrbitTuning().PitchMinDegrees;
        public float PitchMaxDegrees => OrbitTuning().PitchMaxDegrees;
        /// <summary>True while the camera is easing back behind the player.</summary>
        public bool IsRecentering => _orbit.IsRecentering;
        /// <summary>The orbit radius the camera is using this frame, after the dolly bias.</summary>
        public float OrbitRadiusMetres
        {
            get
            {
                CameraModeProfile p = ProfileFor(_mode);
                return _orbit.RadiusFor(p.distance, Mathf.Min(p.zoomMin, p.distance), Mathf.Max(p.zoomMax, p.distance));
            }
        }

        private CameraOrbitTuning OrbitTuning()
        {
            return ProfileFor(_mode).OrbitTuning(_autoRecenter, _softLockStrength);
        }

        // ------------------------------------------------------------------ settings

        /// <summary>
        /// Applies the camera section of the settings document: the shake percent and reduced motion to the impulse
        /// budget, the sensitivities and inversion to the orbit, autoRecenter to the ease, softLockStrength to the
        /// combat mode, aimLead to the pivot lead and bossFramingIntensity to how hard a soft lock pulls the yaw.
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
            _softLockStrength = Mathf.Clamp01(c.softLockStrength);
            if (impulseService != null)
            {
                impulseService.SetShakeScale(Mathf.Clamp01(c.cameraShakePercent / 100f));
                impulseService.SetReducedMotion(settings.accessibility != null && settings.accessibility.reducedMotion);
            }
            bool soft = c.softLockStrength > 0f;
            if (soft != softLockEnabled) SetSoftLockEnabled(soft);
            else Apply(_mode);
        }

        /// <summary>Pulls the current settings document from the flow's SettingsService, if one exists yet.</summary>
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
            if (from != mode) BeginModeBlend(mode);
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
            _orbit = default;
            _followSeeded = false;
            _blendValid = false;
            RequestMode(context == CameraContext.Hub ? CameraMode.Hub : BaseCombatMode(), CameraModeReason.Reset);
            _blendValid = false;              // a reset is a cut, whatever RequestMode just armed
        }

        /// <summary>
        /// ICameraFrameQuery.RequestReframe. With the target group gone, a reframe is what it always meant in prose and
        /// never was in code: the camera TURNS toward the cue for lead + 1 s, and stops the moment the player pushes
        /// the stick. It cannot move the player's camera against them, and it cannot stay pointed there.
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

        // ------------------------------------------------------------------ apply

        /// <summary>Writes the mode profile into the live CinemachineCamera and its pipeline. Idempotent.</summary>
        public void Apply(CameraMode mode)
        {
            CameraModeProfile p = ProfileFor(mode);
            // The new mode may clamp the pitch more tightly than the old one did.
            _orbit.ClampTo(p.OrbitTuning(_autoRecenter, _softLockStrength));
            CinemachineCamera live = LiveCamera;
            SetLive(labCamera, live == labCamera);
            SetLive(arenaCamera, live == arenaCamera);
            SetLive(hubCamera, live == hubCamera);
            if (live == null) return;
            _applied = true;

            // The FOV is set here only so a mode applied before the first solve is not left on the prefab's lens;
            // UpdateOrbit rewrites it every frame from the BLENDED framing (defect 6), which is what actually renders.
            live.Lens.FieldOfView = p.fieldOfView;

            // The deoccluder protects the segment between the camera and state.ReferenceLookAt, which CinemachineCamera
            // takes from the LookAt target. That transform is parked on the PLAYER'S ORBIT PIVOT (their neck line) —
            // never on the aim point, which under a hard lock is more than half way to the boss and made the minimum
            // distance protect a point in mid-air, and never on the render root, whose feet are 1.55 m below it.
            live.Target.TrackingTarget = orbitPivot != null ? orbitPivot : _playerRoot;
            live.Target.CustomLookAtTarget = false;

            // Wave E: a vcam in this rig carries NO Body and NO Aim component, so CinemachineCamera reads its transform
            // as the camera state and the pose written by UpdateOrbit is the pose that renders. A prefab generated
            // before this change still has the composer and the group framing on it; both are turned off here so a
            // stale asset degrades to "the orbit works" instead of "two systems fight over the position".
            CinemachinePositionComposer composer;
            if (live.TryGetComponent(out composer) && composer.enabled) composer.enabled = false;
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

        // ------------------------------------------------------------------ Unity lifecycle

        private void Awake()
        {
            ValidateProfilesOnce();
            EnsureOrbitPivot();
            UpdateOrbit(0f);
        }

        /// <summary>
        /// A rig prefab generated before Wave E has no OrbitPivot child, and the deoccluder needs one: it protects the
        /// segment between the camera and state.ReferenceLookAt, which comes from the vcam's tracking target. Rather
        /// than fall back to the player's FEET — a metre and a half below the point that has to stay visible — the rig
        /// makes its own. UpdateOrbit parks it on the player's orbit pivot every frame.
        /// </summary>
        private void EnsureOrbitPivot()
        {
            if (orbitPivot != null) return;
            Transform existing = transform.Find(CameraRigRoot.OrbitPivotName);
            if (existing != null) { orbitPivot = existing; return; }
            GameObject go = new GameObject(CameraRigRoot.OrbitPivotName);
            go.transform.SetParent(transform, false);
            orbitPivot = go.transform;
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
            UpdateOcclusionMetrics();
        }

        /// <summary>
        /// Runs after the render roots have been interpolated for this frame and before the CinemachineBrain writes the
        /// camera in its own LateUpdate (execution order -1400 is earlier than the brain's).
        /// </summary>
        private void LateUpdate()
        {
            // Scaled deltaTime on purpose: at timeScale 0 (pause) the camera must stop where it is, and the brain is
            // already configured with IgnoreTimeScale = false so its blends freeze too.
            UpdateOrbit(Time.deltaTime);
        }

        /// <summary>
        /// The whole camera, once per frame. Presentation only: nothing here reads or writes combat state.
        /// </summary>
        public void UpdateOrbit(float deltaSeconds)
        {
            _hasPose = false;
            if (_playerRoot == null) return;
            CameraModeProfile p = ProfileFor(_mode);
            CameraOrbitTuning tuning = p.OrbitTuning(_autoRecenter, _softLockStrength);

            // 1. The pivot follows the player's render root with a short lag, then leans a little along their facing.
            Vector3 root = _playerRoot.position;
            if (!_followSeeded) { _followPivot = root; _followSeeded = true; }
            else _followPivot = Vector3.Lerp(_followPivot, root, CameraOrbitSolver.Approach(p.followSeconds, deltaSeconds));

            float radius = _orbit.RadiusFor(p.distance, Mathf.Min(p.zoomMin, p.distance), Mathf.Max(p.zoomMax, p.distance));
            Vector3 anchor = _followPivot + PivotLead(p, radius);

            // 2. Where the player is facing, and where the lock target is.
            //
            // The transform is resolved WITHOUT the weight gate and the yaw follow is gated separately, because those
            // are two different questions. A HardLock -> FreeCombat blend still has to ease the aim point back from
            // the boss to the player's own pivot over transitionSeconds, and it cannot do that if the target it was
            // aiming at disappears from this method the instant the mode's lock weight drops to zero — which is how
            // the release half of defect 6 would have survived the fix for the acquire half.
            float facingYaw = PlayerFacingYaw();
            LockTarget target;
            bool hasTargetPoint = TryCurrentTarget(out target) && target.Point != null;
            bool hasTarget = hasTargetPoint && tuning.LockYawWeight > 0f;
            float lockYaw = _orbit.YawDegrees;
            if (hasTarget) lockYaw = CameraOrbitSolver.LockYawDegrees(anchor, p.pivotHeightMetres, target.Point.position);

            // 3. Advance the orbit, then let a live reframe nudge the yaw if the player is not driving.
            _orbit.Tick(deltaSeconds, in tuning, facingYaw, hasTarget, lockYaw);
            ApplyReframePull(p, in tuning, anchor, deltaSeconds);

            // 4. The mode's framing numbers, eased across a mode change rather than cut (defect 6).
            SolveParams now = SolveParams.From(p, radius, hasTarget && tuning.LockDrivesYaw);
            SolveParams sp = AdvanceModeBlend(in now, deltaSeconds);

            OrbitRequest request = new OrbitRequest
            {
                PlayerRoot = anchor,
                PivotHeight = sp.PivotHeight,
                LookHeightOffset = sp.LookHeight,
                Radius = sp.Radius,
                YawDegrees = _orbit.YawDegrees,
                PitchDegrees = _orbit.PitchDegrees,
                GroundY = root.y,
                GroundClearance = sp.GroundClearance,
                // The composition composes a frame around something. With no target registered at all there is
                // nothing to compose around, and a lateral offset would just be a camera pointed off to one side.
                ShoulderMetres = hasTargetPoint ? sp.Shoulder : 0f,
                CompositionRaiseMetres = hasTargetPoint ? sp.Raise : 0f
            };

            // A hard lock aims BETWEEN the player and the target, which is what puts the target near the middle of the
            // screen instead of merely somewhere on it. Only a hard lock may do this: the aim has to stay in the
            // vertical plane through the camera and the pivot or the planar yaw — and therefore the player's movement
            // frame — would rotate with it.
            //
            // WAVE G. The aim is now built on the CAMERA'S OWN YAW rather than on the target's bearing, so it is in
            // that plane at every instant instead of only once the swing has finished. Wave E called the off-axis aim
            // during an acquisition "correct rather than a defect"; it is a defect, and it is defect 5's second half —
            // the rendered planar yaw led the orbit yaw by up to 27.5 degrees on the acquiring frame and the movement
            // stick went with it. The blend weight slides the aim out from the pivot instead of teleporting it.
            if (sp.LockAimWeight > 1e-4f && hasTargetPoint)
            {
                // THE AIM POINTS ARE BLENDED, NOT THE NUMBERS THAT PRODUCE THEM. Lerping lockAimMaxAheadMetres does
                // not work, because "0" means UNCAPPED rather than "zero metres": blending a capped mode against an
                // uncapped one has to pick one of them, and whichever it picks snaps on the frame the blend ends —
                // measured at 5.3 m of aim travel in one frame for a Break taken at long range (HardLock's 2.5 m cap
                // releasing into StaggerFocus's uncapped 0.65 bias). Solving each endpoint's aim and interpolating
                // the POINTS is continuous by construction, and stays in the vertical plane through the camera and
                // the pivot because both endpoints do.
                Vector3 aim = AimFor(in now, anchor, target.Point.position, _orbit.YawDegrees);
                if (_blendValid && _blendDuration > 0f)
                {
                    float t = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(_blendRemaining / _blendDuration));
                    aim = Vector3.Lerp(AimFor(in _blendFrom, anchor, target.Point.position, _orbit.YawDegrees), aim, t);
                }
                request.AimOverride = aim;
                request.HasAimOverride = true;
            }

            // 5. Solve and write. The deoccluder corrects this afterwards; CameraFrameService snapshots what rendered.
            OrbitPose pose = CameraOrbitSolver.Solve(in request);
            _lastPose = pose;
            _hasPose = true;

            // The deoccluder protects the segment between the camera and state.ReferenceLookAt, and ReferenceLookAt is
            // this transform. It is the PLAYER'S PIVOT, not the aim point (defect 3): the thing that must never be
            // occluded, and the thing MinimumDistanceFromTarget must be measured from, is the player.
            if (orbitPivot != null) orbitPivot.position = pose.Pivot;
            ApplyLens(sp.FieldOfView);
            WritePose(labCamera, in pose);
            WritePose(arenaCamera, in pose);
            WritePose(hubCamera, in pose);
        }

        /// <summary>Arms a blend from the framing the camera is using right now to the framing <paramref name="to"/> asks for.</summary>
        private void BeginModeBlend(CameraMode to)
        {
            if (!_hasPose) return;                         // nothing to blend FROM: the first Apply is a placement
            float seconds = Mathf.Max(0f, ProfileFor(to).transitionSeconds);
            if (seconds <= 1e-3f) { _blendValid = false; return; }
            CameraModeProfile from = ProfileFor(_mode);
            float radius = _orbit.RadiusFor(from.distance, Mathf.Min(from.zoomMin, from.distance), Mathf.Max(from.zoomMax, from.distance));
            LockTarget t;
            // Careful: the lock state has usually ALREADY changed by the time a LockChanged handler reaches here, so
            // this asks what the OUTGOING PROFILE would have done, not what the service is doing now.
            bool aimed = TryCurrentTarget(out t) && t.Point != null && from.lockYawWeight >= 0.999f;
            SolveParams live = SolveParams.From(from, radius, aimed);
            // Mid-blend re-entry (lock, release, re-lock inside 0.3 s) starts from where the frame actually IS.
            _blendFrom = _blendValid && _blendDuration > 0f
                ? SolveParams.Lerp(_blendFrom, live, 1f - Mathf.Clamp01(_blendRemaining / _blendDuration))
                : live;
            _blendDuration = seconds;
            _blendRemaining = seconds;
            _blendValid = true;
        }

        private SolveParams AdvanceModeBlend(in SolveParams target, float deltaSeconds)
        {
            if (!_blendValid || _blendDuration <= 0f) return target;
            _blendRemaining -= Mathf.Max(0f, deltaSeconds);
            if (_blendRemaining <= 0f) { _blendValid = false; return target; }
            float t = 1f - Mathf.Clamp01(_blendRemaining / _blendDuration);
            return SolveParams.Lerp(in _blendFrom, in target, Mathf.SmoothStep(0f, 1f, t));
        }

        /// <summary>
        /// The point one mode's framing wants to look at, given a live target. Lerped from the RESTING aim rather
        /// than from the pivot, so a mode with no lock authority returns exactly what the non-override path would —
        /// scaling the bias to zero instead lands on the pivot itself and leaves a <c>lookHeightOffset</c> step,
        /// about 3 degrees of pitch at 4 m, on the last frame of a release.
        /// </summary>
        private static Vector3 AimFor(in SolveParams p, Vector3 anchor, Vector3 targetPoint, float yawDegrees)
        {
            Vector3 pivot = anchor + Vector3.up * p.PivotHeight;
            if (p.LockAimWeight <= 1e-4f) return pivot + Vector3.up * p.LookHeight;
            Vector3 locked = CameraOrbitSolver.LockAimPoint(anchor, p.PivotHeight, targetPoint,
                                                            p.LockMidBias, p.LockAimMaxAhead, yawDegrees);
            return Vector3.Lerp(pivot + Vector3.up * p.LookHeight, locked, p.LockAimWeight);
        }

        /// <summary>The FOV is part of the framing, so it blends with the rest of it rather than cutting in Apply.</summary>
        private void ApplyLens(float fieldOfView)
        {
            CinemachineCamera live = LiveCamera;
            if (live == null || Mathf.Approximately(live.Lens.FieldOfView, fieldOfView)) return;
            LensSettings lens = live.Lens;
            lens.FieldOfView = fieldOfView;
            live.Lens = lens;
        }

        private static void WritePose(CinemachineCamera cam, in OrbitPose pose)
        {
            if (cam == null) return;
            cam.transform.SetPositionAndRotation(pose.Position, pose.Rotation);
        }

        /// <summary>
        /// SettingsData.camera.aimLead, expressed as metres of pivot lead along the player's planar facing. Small by
        /// design: DS3's camera does not lead the player, and anything larger reads as the camera drifting.
        /// </summary>
        private Vector3 PivotLead(CameraModeProfile p, float radius)
        {
            float fraction = Mathf.Min(p.aimLeadFraction, CameraModeProfile.MaxAimLeadFraction) * _aimLeadScale;
            if (fraction <= 0f || _player == null) return Vector3.zero;
            Vector3 fwd = _player.Forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-6f) return Vector3.zero;
            return fwd.normalized * (fraction * radius);
        }

        /// <summary>World yaw the player's body is facing; the camera's own yaw when the player is not observable.</summary>
        private float PlayerFacingYaw()
        {
            if (_player != null)
            {
                Vector3 fwd = _player.Forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-6f) return Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            }
            if (_playerRoot != null)
            {
                Vector3 fwd = _playerRoot.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-6f) return Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            }
            return _orbit.IsSeeded ? _orbit.YawDegrees : spawnYawDegrees;
        }

        /// <summary>
        /// Swings the camera toward a live cue while the player is not driving.
        /// <para>
        /// WAVE G. It used to drive the orbit through <c>SetYaw</c>, which is the PLAYER'S setter: it marks input,
        /// zeroes the idle timer and clears the recentring flag. So every pull re-armed the 0.25 s idle gate it had
        /// just cleared, and the pull ran once per 0.267 s instead of once per frame — 3.64% of the remaining angle
        /// each time, which closes 6% of the error over a cue that lasts about a second, where running every frame
        /// closes 63%. The same call also suppressed auto-recentre for the cue's whole duration. <c>NudgeYaw</c> is the
        /// system path: it moves the camera and tells no lies about who moved it.
        /// </para>
        /// </summary>
        private void ApplyReframePull(CameraModeProfile p, in CameraOrbitTuning tuning, Vector3 anchor, float deltaSeconds)
        {
            if (_reframeAnchor == null || deltaSeconds <= 0f) return;
            if (tuning.LockDrivesYaw) return;                       // a hard lock outranks a cue
            if (tuning.PlayerControlled && _orbit.IdleSeconds < ReframeIdleGateSeconds) return;
            float cueYaw = CameraOrbitSolver.LockYawDegrees(anchor, p.pivotHeightMetres, _reframeAnchor.position);
            float k = CameraOrbitSolver.Approach(ReframeTurnSeconds, deltaSeconds) * Mathf.Clamp01(_bossFramingIntensity);
            if (k <= 0f) return;
            _orbit.NudgeYaw(CameraOrbitSolver.LerpAngle(_orbit.YawDegrees, cueYaw, k), in tuning);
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
                    DevLog.Warn("Camera", "follow target obscured for more than 0.25 s (spec 11.3)");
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
            else Apply(_mode);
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
        /// SettingsService applied a change. The event carries only which sections moved, so the document itself is
        /// pulled from the flow's service; Camera and Accessibility are the two sections that reach this rig.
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
