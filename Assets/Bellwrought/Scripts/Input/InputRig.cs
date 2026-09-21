// Bellwrought.Input — the scene-side host of input authority (SHARED_CONTRACTS §1 Input routing; F1-03).
// One InputRig per scene (Prefabs/Input/InputRig.prefab, generated). It owns the runtime copy of the action asset, the
// IInputSource the Player drains, glyphs, rebinding, controls settings and haptics. It subscribes to presentation events
// and never mutates combat truth. Execution order: after CameraFrameService (-1500), before SimulationDriver (-1000).
using System;
using Bellwrought.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Input
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1200)]
    public sealed class InputRig : MonoBehaviour, IInputSource
    {
        public const string PrefabPath = "Assets/Bellwrought/Prefabs/Input/InputRig.prefab";
        public const string RootName = "InputRig";

        [SerializeField, Tooltip("Assets/Bellwrought/Input/Bellwrought.inputactions (assigned by the InputRig generator).")]
        private InputActionAsset actions;
        [SerializeField, Tooltip("Clock and event bus owner. Wired by the scene generator (B6) or by Bind().")]
        private SimulationDriver simulationDriver;
        [SerializeField, Tooltip("A component implementing ICameraFrame (Bellwrought.Camera.CameraFrameService on the CameraRig). Wired by the scene generator.")]
        private MonoBehaviour cameraFrameSource;
        [SerializeField, Tooltip("Retired with cursor aim (D-024c); kept only so the scene roots that set it still compile.")]
        private Transform aimOrigin;
        [SerializeField, Tooltip("Retired with cursor aim (D-024c); the input lane no longer projects anything onto the floor.")]
        private float floorY = 0f;
        [SerializeField, Tooltip("Persist bindings and controls under Application.persistentDataPath/<storeSubfolder>. Off = memory only (tests).")]
        private bool persistToDisk = true;
        [SerializeField] private string storeSubfolder = "Input";

        private InputActionAsset _runtimeAsset;
        private IntentQueue _queue;
        private DeviceSchemeTracker _tracker;
        private InputSystemSource _source;
        private GlyphProvider _glyphs;
        private BindingOverrideService _bindings;
        private ControlsSettings _controls;
        private RumbleService _rumble;
        private IBindingStore _store;
        private IDisposable[] _subs;
        private bool _initialized;
        private bool _pausedApplied;
        private int _frame;
        private CombatantId _playerId = CombatantId.None;
        private WeaponId _weapon = WeaponId.VigilBlade;
        private Action<InputDevice, InputDeviceChange> _onDeviceChange;
        private ICameraControl _camera;
        private Vector2 _lastLookDelta;
        private Vector2 _lastLookStick;
        private float _lastZoomAxis;
        private CursorState _cursor = CursorPolicy.Released;
        private bool _cursorApplied;
        private bool _focused = true;

        /// <summary>Raised when the active scheme changed (same frame as the device activity).</summary>
        public event Action<ControlSchemeKind> SchemeChanged;
        /// <summary>A paired gamepad disconnected / reconnected (UI prompt, A6 §4.6).</summary>
        public event Action GamepadLost;
        public event Action GamepadRegained;
        /// <summary>
        /// One press of Escape / Start = one raise. Delivered off-tick straight from the Input System callback, because at
        /// <c>Time.timeScale == 0</c> no tick runs and a tick-read flag could never un-pause (PLAYABLE_SPEC D-2).
        /// D2 subscribes this to <c>GameFlow.TogglePause()</c>. Raised even while gameplay input is gated, by design.
        /// </summary>
        public event Action PauseToggled;

        public bool IsInitialized => _initialized;
        /// <summary>Raw mouse delta (pixels) handed to the camera on the last rendered frame: x = yaw, y = pitch.</summary>
        public Vector2 LastLookDelta => _lastLookDelta;
        /// <summary>Right stick handed to the camera on the last rendered frame, [-1, 1]: x = yaw, y = pitch.</summary>
        public Vector2 LastLookStick => _lastLookStick;
        /// <summary>Held zoom axis handed over on the last rendered frame, [-1, 1], positive for "closer".</summary>
        public float LastZoomAxis => _lastZoomAxis;
        /// <summary>What the rig last asked of the hardware cursor (see <see cref="CursorPolicy"/>). Not named Cursor: that is a UnityEngine type.</summary>
        public CursorState CursorRequest => _cursor;
        /// <summary>Window focus as the rig understands it; a background window never has the cursor taken from it.</summary>
        public bool HasFocus => _focused;
        /// <summary>The camera being driven, or null when no scene root wired one.</summary>
        public ICameraControl CameraControl => _camera;
        public InputActionAsset RuntimeActions => _runtimeAsset;
        public InputSystemSource Source => _source;
        public GlyphProvider Glyphs => _glyphs;
        public BindingOverrideService Bindings => _bindings;
        public ControlsSettings Controls => _controls;
        public RumbleService Rumble => _rumble;
        public IBindingStore Store => _store;
        public DeviceSchemeTracker Scheme => _tracker;
        public ControlSchemeKind CurrentScheme => _tracker != null ? _tracker.Current : ControlSchemeKind.None;
        public ICombatClock Clock => simulationDriver != null ? simulationDriver.Clock : null;
        public int FrameCounter => _frame;

        // ------------------------------------------------------------------ IInputSource (the only seam Player sees)

        public bool IsPlayback => false;

        public int Drain(Span<InputIntent> into)
        {
            EnsureInitialized();
            return _source != null ? _source.Drain(into) : 0;
        }

        public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
        {
            EnsureInitialized();
            if (_source == null) { moveWorld = Vector3.zero; aimWorld = Vector3.forward; guardHeld = false; heavyHeld = false; return; }
            _source.PollHeld(out moveWorld, out aimWorld, out guardHeld, out heavyHeld);
        }

        // ------------------------------------------------------------------ wiring

        /// <summary>Generator-only: sets the serialized asset reference on the prefab instance being authored.</summary>
        public void AuthorSerializedReferences(InputActionAsset asset)
        {
            actions = asset;
        }

        /// <summary>Tests and runtime builders: initialise from an in-memory asset (its maps are instantiated, the argument is untouched).</summary>
        public void Initialize(InputActionAsset asset, IBindingStore store)
        {
            if (_initialized) throw new InvalidOperationException("InputRig already initialized");
            actions = asset;
            _store = store;
            EnsureInitialized();
        }

        public void Bind(SimulationDriver driver)
        {
            if (simulationDriver == driver) return;
            Unsubscribe();
            simulationDriver = driver;
            if (_source != null) _source.Clock = driver != null ? driver.Clock : null;
            if (isActiveAndEnabled) Subscribe();
        }

        public void SetCameraFrame(ICameraFrame frame)
        {
            cameraFrameSource = frame as MonoBehaviour;
            if (_source != null) _source.CameraFrame = frame;
        }

        /// <summary>
        /// Scene root: the camera the orbit / zoom / recenter actions drive (D4's camera rig). Null unbinds. The rig holds
        /// no offset of its own — the camera owns it — so swapping cameras never makes the framing jump.
        /// </summary>
        public void SetCameraControl(ICameraControl camera)
        {
            _camera = camera;
        }

        /// <summary>The recenter button. Raised by CameraRecenter and callable by the hub / scene flow.</summary>
        public void RecenterCamera()
        {
            if (_camera != null) _camera.Recenter();
        }

        /// <summary>
        /// Retired by D-024c with cursor aim, and deliberately still here: three scene roots outside this lane call it
        /// (ArenaSceneRoot, HubSceneRoot, LabSceneRoot) and breaking their compile mid-wave buys nothing. It records the
        /// transform and reads it to no one. Removing the call sites is requested as a shared-contract change.
        /// </summary>
        public void SetAimOrigin(Transform origin)
        {
            aimOrigin = origin;
        }

        /// <summary>Retired by D-024c with cursor aim; kept for the same reason as <see cref="SetAimOrigin"/>.</summary>
        public void SetFloorY(float y)
        {
            floorY = y;
        }

        /// <summary>The player's CombatantId (for haptics: attacker vs target). Also learned from PlayerStateChanged.Instance.Owner.</summary>
        public void SetPlayerId(CombatantId id) => _playerId = id;

        /// <summary>Current weapon for rumble profiles; also learned from WeaponArtStarted.</summary>
        public void SetWeapon(WeaponId weapon) => _weapon = weapon;

        /// <summary>GameFlow / control lock: disable capture except Pause (SHARED_CONTRACTS §1 pause row).</summary>
        public void SetGameplayEnabled(bool enabled)
        {
            EnsureInitialized();
            if (_source != null) _source.SetGameplayEnabled(enabled);
        }

        public bool IsGameplayEnabled => _source != null && _source.GameplayEnabled;

        /// <summary>Bellwrought.Diagnostics only; a no-op in Release.</summary>
        public void EnableDeveloperMap()
        {
            EnsureInitialized();
            if (_source != null) _source.EnableDeveloperMap();
        }

        /// <summary>Re-applies ControlsSettings to the live systems and persists them.</summary>
        public void ApplyControlsSettings()
        {
            EnsureInitialized();
            _controls.Clamp();
            _source.ApplyDeadZones();
            _rumble.Enabled = _controls.rumbleEnabled;
            _rumble.Intensity = _controls.vibration;
            _glyphs.FamilyOverride = _controls.GlyphFamily;
            if (_store != null) _controls.Save(_store);
        }

        // ------------------------------------------------------------------ Unity lifecycle

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (_source == null) return;
            _source.Bind();
            _source.PauseToggled += OnPauseToggled;
            _source.CameraRecentered += RecenterCamera;
            _source.ApplyDeadZones();
            _pausedApplied = false;
            _cursorApplied = false; // re-assert the cursor on the first Update rather than trusting a stale decision
            Subscribe();
            _onDeviceChange = OnDeviceChange;
            InputSystem.onDeviceChange += _onDeviceChange;
        }

        private void OnDisable()
        {
            if (_onDeviceChange != null) { InputSystem.onDeviceChange -= _onDeviceChange; _onDeviceChange = null; }
            Unsubscribe();
            ReleaseCursor();
            if (_rumble != null) _rumble.Stop();
            if (_source != null)
            {
                _source.PauseToggled -= OnPauseToggled;
                _source.CameraRecentered -= RecenterCamera;
                _source.Unbind();
            }
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (_source != null) { _source.Dispose(); _source = null; }
            if (_runtimeAsset != null) { Destroy(_runtimeAsset); _runtimeAsset = null; }
        }

        private void Update()
        {
            if (_source == null) return;
            _frame++;
            ICombatClock clock = Clock;
            bool paused = clock != null && clock.IsPaused;
            if (paused != _pausedApplied)
            {
                _pausedApplied = paused;
                _source.SetGameplayEnabled(!paused);
                if (paused) { _rumble.Pause(); InputSystem.PauseHaptics(); }
                else { InputSystem.ResumeHaptics(); _rumble.Resume(); }
            }
            _source.FrameUpdate(_frame);
            AdvanceCamera(Time.unscaledDeltaTime);
            ApplyCursorPolicy();
            // Haptics are wall-clock presentation (a 60 ms pulse must not stretch under hit-stop); not a combat/UI timer (§1).
            _rumble.Advance(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// Hands one rendered frame of camera intent to the camera as a rate, never as a position. Unscaled on purpose:
        /// the camera is presentation and must not slow down under hit-stop. The rig keeps no offset and applies no
        /// sensitivity — the camera owns the absolute yaw and pitch, clamps them per mode and auto-recentres (O-D1), and
        /// its FromInput pair is the only place SettingsData.camera sensitivity and inversion are applied. A frame with
        /// no input sends nothing, so the camera's idle timer can reach its auto-recenter hold.
        ///
        /// The two look sources go over separately and unsummed. <c>fromMouse: true</c> is the mouse delta — pixels for
        /// this frame, an impulse the camera must not multiply by frame time. <c>fromMouse: false</c> is the right stick
        /// and the '-' / '=' zoom axis, which are rates it must. Both look vectors carry pitch in y since D-024.
        /// </summary>
        private void AdvanceCamera(float unscaledDelta)
        {
            Vector2 lookDelta;
            Vector2 lookStick;
            float zoomAxis;
            _source.PollCamera(out lookDelta, out lookStick, out zoomAxis);
            if (unscaledDelta > 0.1f) unscaledDelta = 0.1f; // a long hitch must not fling the camera
            _lastLookDelta = lookDelta;
            _lastLookStick = lookStick;
            _lastZoomAxis = zoomAxis;
            ICameraControl cam = _camera;
            if (cam == null) return;
            if (lookDelta.sqrMagnitude > 0f) cam.OrbitFromInput(lookDelta, true, unscaledDelta);
            if (lookStick.sqrMagnitude > 0f) cam.OrbitFromInput(lookStick, false, unscaledDelta);
            if (zoomAxis != 0f) cam.ZoomFromInput(zoomAxis, false, unscaledDelta);
        }

        /// <summary>
        /// The mouse is the camera now (D-024), so the cursor has to be captured while playing and handed back the
        /// moment it is not: a cursor that reaches the edge of the window is a camera that stops turning, and a captured
        /// cursor over an open menu is a menu nobody can click. The decision is <see cref="CursorPolicy.Decide"/>; this
        /// only applies it, and only when it changed, so nothing fights the Editor every frame.
        /// </summary>
        private void ApplyCursorPolicy()
        {
            CursorState wanted = CursorPolicy.Decide(IsGameplayEnabled, _focused);
            if (_cursorApplied && wanted.Equals(in _cursor)) return;
            _cursor = wanted;
            _cursorApplied = true;
            CursorPolicy.Apply(in wanted);
        }

        /// <summary>Hands the cursor back unconditionally (scene unload, disable, quit): never leave a captured cursor behind.</summary>
        private void ReleaseCursor()
        {
            _cursor = CursorPolicy.Released;
            _cursorApplied = true;
            CursorPolicy.Apply(in _cursor);
        }

        private void OnPauseToggled()
        {
            Action h = PauseToggled;
            if (h != null) h();
        }

        /// <summary>
        /// The window-focus fact the cursor policy reads. Unity feeds it through <c>OnApplicationFocus</c>; it is public
        /// because batchmode PlayMode has no window to focus, so a test has no other way to state the premise.
        /// </summary>
        public void SetWindowFocused(bool focused)
        {
            _focused = focused;
            if (isActiveAndEnabled) ApplyCursorPolicy();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // Unity releases a locked cursor on focus loss by itself but never re-locks on the way back, so the return
            // has to be asserted here rather than waited for.
            SetWindowFocused(hasFocus);
            if (_rumble == null) return;
            if (!hasFocus) { _rumble.Pause(); InputSystem.PauseHaptics(); }
            else if (!_pausedApplied) { InputSystem.ResumeHaptics(); _rumble.Resume(); }
        }

        // ------------------------------------------------------------------ internals

        private void EnsureInitialized()
        {
            if (_initialized) return;
            if (actions == null)
            {
                DevLog.Warn("Input", "InputRig has no InputActionAsset; input disabled", this);
                return;
            }
            _initialized = true;
            _runtimeAsset = Instantiate(actions); // never mutate the project asset (overrides would dirty it in the editor)
            _runtimeAsset.name = actions.name + " (runtime)";
            if (_store == null)
            {
                _store = persistToDisk && Application.isPlaying
                    ? (IBindingStore)new FileBindingStore(System.IO.Path.Combine(Application.persistentDataPath, storeSubfolder))
                    : new MemoryBindingStore();
            }
            _controls = ControlsSettings.Load(_store);
            _queue = new IntentQueue();
            _tracker = new DeviceSchemeTracker(ControlSchemeKind.KeyboardMouse);
            _source = new InputSystemSource(_runtimeAsset, _queue, _tracker, _controls);
            _source.Clock = simulationDriver != null ? simulationDriver.Clock : null;
            _source.CameraFrame = cameraFrameSource as ICameraFrame;
            _source.DeviceActivity += OnDeviceActivity;
            _glyphs = new GlyphProvider(_runtimeAsset, _tracker);
            _glyphs.FamilyOverride = _controls.GlyphFamily;
            _bindings = new BindingOverrideService(_runtimeAsset, _store);
            _bindings.Changed += OnBindingsChanged;
            _bindings.Load();
            _rumble = new RumbleService(new GamepadRumbleOutput());
            _rumble.Enabled = _controls.rumbleEnabled;
            _rumble.Intensity = _controls.vibration;
        }

        private void OnBindingsChanged()
        {
            _glyphs.OnBindingsChanged();
        }

        private void OnDeviceActivity(ControlSchemeKind kind, GamepadFamily family)
        {
            if (!_tracker.Observe(kind, family)) return;
            _glyphs.OnSchemeChanged();
            Action<ControlSchemeKind> h = SchemeChanged;
            if (h != null) h(_tracker.Current);
            if (simulationDriver != null)
            {
                long tick = simulationDriver.Clock.Tick;
                GlyphSetChanged evt = new GlyphSetChanged(tick, DeviceSchemeTracker.SchemeName(_tracker.Current));
                simulationDriver.Publisher.Publish(in evt);
            }
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad)) return;
            if (change == InputDeviceChange.Disconnected || change == InputDeviceChange.Removed)
            {
                _rumble.Stop();
                Action h = GamepadLost;
                if (h != null) h();
            }
            else if (change == InputDeviceChange.Reconnected || change == InputDeviceChange.Added)
            {
                Action h = GamepadRegained;
                if (h != null) h();
            }
        }

        private void Subscribe()
        {
            if (simulationDriver == null || _subs != null) return;
            IPresentationEventSource events = simulationDriver.Events;
            _subs = new IDisposable[]
            {
                events.Subscribe<LockChanged>(OnLockChanged),
                events.Subscribe<PlayerStateChanged>(OnPlayerStateChanged),
                events.Subscribe<HitLanded>(OnHitLanded),
                events.Subscribe<Guarded>(OnGuarded),
                events.Subscribe<PerfectGuarded>(OnPerfectGuarded),
                events.Subscribe<GuardBroken>(OnGuardBroken),
                events.Subscribe<BreakOccurred>(OnBreakOccurred),
                events.Subscribe<WeaponArtStarted>(OnWeaponArtStarted),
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
            _source.HardLocked = e.Locked;
        }

        private void OnPlayerStateChanged(PlayerStateChanged e)
        {
            if (_playerId.IsNone && !e.Instance.IsNone) _playerId = e.Instance.Owner;
            if (e.To == PlayerState.Death) { _rumble.Stop(); InputSystem.ResetHaptics(); }
        }

        private void OnHitLanded(HitLanded e)
        {
            if (_playerId.IsNone) return;
            if (e.Attacker == _playerId)
                _rumble.Request(_weapon, e.Severity == InterruptClass.Light ? RumbleEvent.LightHit : RumbleEvent.HeavyHit);
            else if (e.Target == _playerId)
                _rumble.Request(_weapon, RumbleEvent.DamageTaken);
        }

        private void OnGuarded(Guarded e)
        {
            if (!_playerId.IsNone && e.Target == _playerId) _rumble.Request(_weapon, RumbleEvent.GuardHit);
        }

        private void OnPerfectGuarded(PerfectGuarded e)
        {
            if (!_playerId.IsNone && e.Target == _playerId) _rumble.Request(_weapon, RumbleEvent.PerfectGuard);
        }

        private void OnGuardBroken(GuardBroken e)
        {
            if (!_playerId.IsNone && e.Target == _playerId) _rumble.Request(_weapon, RumbleEvent.GuardBreak);
        }

        private void OnBreakOccurred(BreakOccurred e)
        {
            if (_playerId.IsNone || e.ByInstance.Owner == _playerId) _rumble.Request(_weapon, RumbleEvent.Break);
        }

        private void OnWeaponArtStarted(WeaponArtStarted e)
        {
            if (e.Weapon != WeaponId.None) _weapon = e.Weapon;
        }
    }
}
