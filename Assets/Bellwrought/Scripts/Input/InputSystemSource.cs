// Bellwrought.Input — the live IInputSource (SHARED_CONTRACTS §1 "Input routing": callbacks enqueue only; §3 Input contract).
// Adapts Input System 1.20 actions to tick-stamped InputIntents. Owns no gameplay state: hold/toggle latching, flick
// detection and camera-relative conversion are input-side conveniences; the Player's InputBuffer consumes the result.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Bellwrought.Input
{
    public sealed class InputSystemSource : IInputSource, IDisposable
    {
        private readonly InputActionAsset _asset;
        private readonly IntentQueue _queue;
        private readonly DeviceSchemeTracker _tracker;
        private readonly ControlsSettings _settings;
        private readonly FlickDetector _flick = new FlickDetector();

        private InputActionMap _gameplay, _ui, _developer;
        private InputAction _move, _aim, _aimPointer, _light, _heavy, _guard, _dodge, _hardLock, _targetSwitch,
            _weaponArt, _utility, _phial, _interact, _weaponSwitch, _records, _pause;
        private InputAction _cameraOrbit, _cameraZoom, _cameraRecenter, _cameraModifier;
        private readonly InputAction[] _intentActions = new InputAction[InputActionNames.IntentActions.Length];
        private readonly Action<InputAction.CallbackContext>[] _performed = new Action<InputAction.CallbackContext>[InputActionNames.IntentActions.Length];
        private readonly Action<InputAction.CallbackContext>[] _canceled = new Action<InputAction.CallbackContext>[InputActionNames.IntentActions.Length];
        private Action<InputAction.CallbackContext> _onMoveAim, _onWeaponSwitch, _onRecords, _onPause, _onCameraZoom, _onCameraRecenter;

        private bool _bound;
        private bool _gameplayEnabled;
        private bool _guardLatched;
        private bool _hardLockHeld;
        private HeldState _held = HeldState.None;
        private Vector3 _lastAim = Vector3.forward;
        private int _frame;
        private bool _warnedNoClock;
        private int _zoomNotches;

        /// <summary>Raised from callbacks with the device kind that produced the action (host feeds the scheme tracker).</summary>
        public event Action<ControlSchemeKind, GamepadFamily> DeviceActivity;
        /// <summary>Hub-only actions that have no PlayerAction (Records, WeaponSwitch).</summary>
        public event Action RecordsPressed;
        public event Action WeaponSwitchPressed;
        /// <summary>
        /// One press of Pause = one raise, delivered straight from the Input System callback and never through the tick
        /// queue. It has to be off-tick: at <c>Time.timeScale == 0</c> no tick runs, so a tick-read flag could set pause
        /// but could never clear it (Docs/WaveD/PLAYABLE_SPEC.md D-2). GameFlow.TogglePause is the intended subscriber.
        /// </summary>
        public event Action PauseToggled;
        /// <summary>CameraRecenter pressed (off-tick, like the camera polls). Host drives ICameraControl.Recenter().</summary>
        public event Action CameraRecentered;

        public InputSystemSource(InputActionAsset asset, IntentQueue queue, DeviceSchemeTracker tracker, ControlsSettings settings)
        {
            _asset = asset ?? throw new ArgumentNullException(nameof(asset));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            Resolve();
        }

        /// <summary>The authoritative clock (SimulationDriver.Clock). Without it Drain returns nothing.</summary>
        public ICombatClock Clock { get; set; }
        /// <summary>Camera boundary (A3 request 5). Null = yaw 0 and no cursor aim.</summary>
        public ICameraFrame CameraFrame { get; set; }
        /// <summary>The player's render (interpolated) root; mouse aim is the floor-plane direction from here to the cursor.</summary>
        public Transform AimOrigin { get; set; }
        /// <summary>Arena floor plane for cursor projection (ArenaDefinition.FloorY).</summary>
        public float FloorY { get; set; }
        /// <summary>Set by the host from LockChanged; enables right-stick target-switch flicks.</summary>
        public bool HardLocked { get; set; }

        public IntentQueue Queue => _queue;
        public ControlsSettings Settings => _settings;
        public bool IsBound => _bound;
        public bool GameplayEnabled => _gameplayEnabled;
        public bool GuardLatched => _guardLatched;
        /// <summary>True while the hard-lock button is physically down (hold mode releases the lock on the way up).</summary>
        public bool HardLockHeld => _hardLockHeld;
        public HeldState LastHeld => _held;
        public int FlickCount => _flick.FlickCount;

        // ------------------------------------------------------------------ IInputSource

        public bool IsPlayback => false;

        public int Drain(Span<InputIntent> into)
        {
            ICombatClock clock = Clock;
            if (clock == null)
            {
                if (!_warnedNoClock) { _warnedNoClock = true; Bellwrought.Core.DevLog.Warn("Input", "InputSystemSource.Drain without a clock; intents dropped"); }
                _queue.Clear();
                return 0;
            }
            RefreshHeld();
            return _queue.Drain(clock, into, in _held, false);
        }

        public void PollHeld(out Vector3 moveWorld, out Vector3 aimWorld, out bool guardHeld, out bool heavyHeld)
        {
            RefreshHeld();
            moveWorld = _held.MoveWorld;
            aimWorld = _held.AimWorld;
            guardHeld = _held.GuardHeld;
            heavyHeld = _held.HeavyHeld;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Resolve()
        {
            _gameplay = _asset.FindActionMap(InputActionNames.GameplayMap, true);
            _ui = _asset.FindActionMap(InputActionNames.UiMap, true);
            _developer = _asset.FindActionMap(InputActionNames.DeveloperMap, false);
            _move = _gameplay.FindAction(InputActionNames.Move, true);
            _aim = _gameplay.FindAction(InputActionNames.Aim, true);
            _aimPointer = _gameplay.FindAction(InputActionNames.AimPointer, true);
            _light = _gameplay.FindAction(InputActionNames.Light, true);
            _heavy = _gameplay.FindAction(InputActionNames.Heavy, true);
            _guard = _gameplay.FindAction(InputActionNames.Guard, true);
            _dodge = _gameplay.FindAction(InputActionNames.Dodge, true);
            _hardLock = _gameplay.FindAction(InputActionNames.HardLock, true);
            _targetSwitch = _gameplay.FindAction(InputActionNames.TargetSwitch, true);
            _weaponArt = _gameplay.FindAction(InputActionNames.WeaponArt, true);
            _utility = _gameplay.FindAction(InputActionNames.Utility, true);
            _phial = _gameplay.FindAction(InputActionNames.Phial, true);
            _interact = _gameplay.FindAction(InputActionNames.Interact, true);
            _weaponSwitch = _gameplay.FindAction(InputActionNames.WeaponSwitch, true);
            _records = _gameplay.FindAction(InputActionNames.Records, true);
            _pause = _gameplay.FindAction(InputActionNames.Pause, true);
            _cameraOrbit = _gameplay.FindAction(InputActionNames.CameraOrbit, true);
            _cameraZoom = _gameplay.FindAction(InputActionNames.CameraZoom, true);
            _cameraRecenter = _gameplay.FindAction(InputActionNames.CameraRecenter, true);
            _cameraModifier = _gameplay.FindAction(InputActionNames.CameraModifier, true);
            for (int i = 0; i < InputActionNames.IntentActions.Length; i++)
                _intentActions[i] = _gameplay.FindAction(InputActionNames.IntentActions[i], true);
        }

        /// <summary>Subscribe callbacks and enable Gameplay + UI. Developer stays disabled (only Diagnostics enables it).</summary>
        public void Bind()
        {
            if (_bound) return;
            _bound = true;
            for (int i = 0; i < _intentActions.Length; i++)
            {
                InputAction action = _intentActions[i];
                if (ReferenceEquals(action, _pause)) continue; // Pause is off-tick (see PauseToggled); it never enters the queue
                PlayerAction pa;
                InputActionNames.TryGetPlayerAction(action.name, out pa);
                PlayerAction captured = pa;
                _performed[i] = ctx => OnPerformed(captured, ctx);
                _canceled[i] = ctx => OnCanceled(captured, ctx);
                action.performed += _performed[i];
                action.canceled += _canceled[i];
            }
            _onPause = OnPause;
            _pause.performed += _onPause;
            _onCameraZoom = OnCameraZoom;
            _cameraZoom.performed += _onCameraZoom;
            _onCameraRecenter = OnCameraRecenter;
            _cameraRecenter.performed += _onCameraRecenter;
            _onMoveAim = OnMoveOrAim;
            _move.performed += _onMoveAim;
            _aim.performed += _onMoveAim;
            _onWeaponSwitch = OnWeaponSwitch;
            _weaponSwitch.performed += _onWeaponSwitch;
            _onRecords = OnRecords;
            _records.performed += _onRecords;
            _ui.Enable();
            SetGameplayEnabled(true);
        }

        public void Unbind()
        {
            if (!_bound) return;
            _bound = false;
            for (int i = 0; i < _intentActions.Length; i++)
            {
                if (_performed[i] == null) continue; // Pause: never subscribed through the intent path
                _intentActions[i].performed -= _performed[i];
                _intentActions[i].canceled -= _canceled[i];
                _performed[i] = null;
                _canceled[i] = null;
            }
            _pause.performed -= _onPause;
            _cameraZoom.performed -= _onCameraZoom;
            _cameraRecenter.performed -= _onCameraRecenter;
            _zoomNotches = 0;
            _move.performed -= _onMoveAim;
            _aim.performed -= _onMoveAim;
            _weaponSwitch.performed -= _onWeaponSwitch;
            _records.performed -= _onRecords;
            _gameplay.Disable();
            _ui.Disable();
            if (_developer != null) _developer.Disable();
            _gameplayEnabled = false;
            _queue.Clear();
        }

        public void Dispose()
        {
            Unbind();
        }

        /// <summary>
        /// Pause / control lock: every Gameplay action except Pause is disabled so nothing is captured (A3 §2.3), the queue is
        /// cleared, and latches are released. Pause stays live so the menu can close again.
        /// </summary>
        public void SetGameplayEnabled(bool enabled)
        {
            if (!_bound) return;
            // Actions stay enabled at all times: disabling an action while its control is held and re-enabling it after the
            // release leaves the Input System's press cache stale, and the first press after unpause is swallowed (verified
            // in PlayMode, 2026-09-05). Gating happens in the callbacks and in RefreshHeld instead; Pause is never gated.
            var actions = _gameplay.actions;
            for (int i = 0; i < actions.Count; i++)
            {
                InputAction a = actions[i];
                if (!a.enabled) a.Enable();
            }
            if (!enabled)
            {
                _queue.Clear();
                _guardLatched = false;
                _hardLockHeld = false;
                _flick.Reset();
                _zoomNotches = 0;
            }
            _gameplayEnabled = enabled;
        }

        public void SetUiEnabled(bool enabled)
        {
            if (enabled) _ui.Enable(); else _ui.Disable();
        }

        /// <summary>Compiled to a no-op outside BELLWROUGHT_DEV / BELLWROUGHT_QA (spec §12.1 "Development ... only").</summary>
        public void EnableDeveloperMap()
        {
#if BELLWROUGHT_DEV || BELLWROUGHT_QA
            if (_developer != null) _developer.Enable();
#endif
        }

        public InputAction DeveloperAction(string name)
        {
            return _developer != null ? _developer.FindAction(name, false) : null;
        }

        public InputActionMap GameplayMap => _gameplay;
        public InputActionMap UiMap => _ui;

        /// <summary>Applies dead zones to the Input System settings the Gamepad stick layouts read (A6 §4.4).</summary>
        public void ApplyDeadZones()
        {
            InputSettings s = InputSystem.settings;
            if (s == null) return;
            s.defaultDeadzoneMin = _settings.deadZoneMin;
            s.defaultDeadzoneMax = _settings.deadZoneMax;
        }

        /// <summary>Host calls once per rendered frame (before the simulation steps) for flick detection.</summary>
        public void FrameUpdate(int frame)
        {
            _frame = frame;
            // While CameraModifier is held the right stick belongs to the camera, so a sweep of it must not read as a
            // target-switch flick. Reset so the release does not register the return to centre as a flick either.
            if (CameraStickHeld) { _flick.Reset(); return; }
            if (!_gameplayEnabled || !HardLocked || _tracker.Current != ControlSchemeKind.Gamepad) return;
            Vector2 stick = ReadAimStick();
            Vector2 dir;
            if (_flick.Update(stick, frame, out dir))
            {
                Vector3 world = StickResponse.ToWorld(dir, Yaw());
                _queue.Enqueue(PlayerAction.TargetSwitch, InputPhase.Pressed, InputState.currentTime, world);
            }
        }

        // ------------------------------------------------------------------ callbacks (enqueue only)

        private void OnPerformed(PlayerAction action, InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            if (!_gameplayEnabled && action != PlayerAction.Pause) return; // paused / control-locked: nothing is captured except Pause
            switch (action)
            {
                case PlayerAction.Guard:
                    if (_settings.guardToggle)
                    {
                        _guardLatched = !_guardLatched;
                        _queue.Enqueue(action, _guardLatched ? InputPhase.Pressed : InputPhase.Released, ctx.time, Vector3.zero);
                    }
                    else _queue.Enqueue(action, InputPhase.Pressed, ctx.time, Vector3.zero);
                    return;
                case PlayerAction.HardLock:
                    _hardLockHeld = true;
                    _queue.Enqueue(action, InputPhase.Pressed, ctx.time, Vector3.zero);
                    return;
                case PlayerAction.TargetSwitch:
                {
                    // The wheel is shared with CameraZoom (InputActionNames.AllowedSharedPairs). It means "switch target"
                    // only while hard-locked; LockState.Switch returns false the moment nothing is locked, so an unlocked
                    // notch was provably a no-op before Wave D and is now the camera's. OnCameraZoom holds the mirror test.
                    if (!HardLocked) return;
                    float v = ctx.ReadValue<float>();
                    if (v > -0.01f && v < 0.01f) return; // wheel returned to rest
                    Vector3 right = StickResponse.ToWorld(new Vector2(v > 0f ? 1f : -1f, 0f), Yaw());
                    _queue.Enqueue(action, InputPhase.Pressed, ctx.time, right);
                    return;
                }
                default:
                    _queue.Enqueue(action, InputPhase.Pressed, ctx.time, Vector3.zero);
                    return;
            }
        }

        private void OnCanceled(PlayerAction action, InputAction.CallbackContext ctx)
        {
            if (!_gameplayEnabled && action != PlayerAction.Pause) return;
            switch (action)
            {
                case PlayerAction.Guard:
                    if (_settings.guardToggle) return; // toggle mode ignores release (A6 §4.3)
                    _queue.Enqueue(action, InputPhase.Released, ctx.time, Vector3.zero);
                    return;
                case PlayerAction.HardLock:
                    _hardLockHeld = false;
                    // Hold mode: releasing unlocks, expressed as a second toggle press so the Player's LockState needs one code path.
                    if (_settings.hardLockHold) _queue.Enqueue(action, InputPhase.Pressed, ctx.time, Vector3.zero);
                    return;
                case PlayerAction.TargetSwitch:
                case PlayerAction.Pause: // never queued: Pause is raised off-tick on press only (PauseToggled)
                    return;
                default:
                    _queue.Enqueue(action, InputPhase.Released, ctx.time, Vector3.zero);
                    return;
            }
        }

        private void OnMoveOrAim(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
        }

        private void OnWeaponSwitch(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            if (!_gameplayEnabled) return;
            Action h = WeaponSwitchPressed;
            if (h != null) h();
        }

        private void OnRecords(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            if (!_gameplayEnabled) return;
            Action h = RecordsPressed;
            if (h != null) h();
        }

        /// <summary>Off-tick, exactly once per press: no Released edge, no queue entry (see <see cref="PauseToggled"/>).</summary>
        private void OnPause(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            Action h = PauseToggled;
            if (h != null) h();
        }

        private void OnCameraZoom(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            if (!_gameplayEnabled) return;
            if (!IsWheel(ctx.control)) return;      // the key axis is polled continuously in PollCamera, not accumulated
            if (HardLocked) return;                 // hard-locked: the notch belongs to TargetSwitch (OnPerformed)
            float v = ctx.ReadValue<float>();
            if (v > -0.01f && v < 0.01f) return;    // wheel returned to rest
            // Only the sign is used: the raw scroll delta is 1 on some platforms and 120 on Windows, so magnitude is not
            // portable. One performed callback above the deadband is one notch (the same rule TargetSwitch has always used).
            _zoomNotches += v > 0f ? 1 : -1;
        }

        private void OnCameraRecenter(InputAction.CallbackContext ctx)
        {
            ReportDevice(ctx.control != null ? ctx.control.device : null);
            if (!_gameplayEnabled) return;
            Action h = CameraRecentered;
            if (h != null) h();
        }

        private static bool IsWheel(UnityEngine.InputSystem.InputControl control)
        {
            if (control == null) return false;
            string path = control.path;
            return path != null && path.IndexOf("scroll", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ReportDevice(InputDevice device)
        {
            Action<ControlSchemeKind, GamepadFamily> h = DeviceActivity;
            if (h == null || device == null) return;
            GamepadFamily family;
            ControlSchemeKind kind = ClassifyDevice(device, out family);
            if (kind != ControlSchemeKind.None) h(kind, family);
        }

        /// <summary>Layout-name based: no plugin type references, so it compiles on every platform (R-012).</summary>
        public static ControlSchemeKind ClassifyDevice(InputDevice device, out GamepadFamily family)
        {
            family = GamepadFamily.Unknown;
            if (device == null) return ControlSchemeKind.None;
            if (device is Gamepad)
            {
                string layout = device.layout;
                if (InputSystem.IsFirstLayoutBasedOnSecond(layout, "XInputController")) family = GamepadFamily.Xbox;
                else if (InputSystem.IsFirstLayoutBasedOnSecond(layout, "DualShockGamepad")) family = GamepadFamily.PlayStation;
                else if (InputSystem.IsFirstLayoutBasedOnSecond(layout, "SwitchProControllerHID")) family = GamepadFamily.Nintendo;
                return ControlSchemeKind.Gamepad;
            }
            if (device is Keyboard || device is Pointer) return ControlSchemeKind.KeyboardMouse;
            return ControlSchemeKind.None;
        }

        // ------------------------------------------------------------------ camera (off-tick: the camera runs per frame)

        /// <summary>True while the pad's camera modifier (LT) is held, which lends the right stick to the camera.</summary>
        public bool CameraStickHeld
        {
            get { return _bound && _gameplayEnabled && _cameraModifier != null && _cameraModifier.IsPressed(); }
        }

        /// <summary>
        /// One frame of camera intent. Never queued and never tick-stamped — <c>ICameraControl</c> is presentation and
        /// runs on the rendered frame. <paramref name="orbit"/>.x is the yaw direction in [-1, 1] (y is always 0: spec
        /// §11.1 forbids user vertical orbit); <paramref name="zoomAxis"/> is a held direction in [-1, 1] where positive
        /// means "closer"; <paramref name="zoomNotches"/> is the signed count of wheel notches since the previous poll
        /// and is drained by this call. All zero while gameplay input is gated (paused / control-locked).
        /// </summary>
        public void PollCamera(out Vector2 orbit, out float zoomAxis, out int zoomNotches)
        {
            orbit = Vector2.zero;
            zoomAxis = 0f;
            zoomNotches = 0;
            if (!_bound || !_gameplayEnabled) { _zoomNotches = 0; return; }

            Vector2 raw = _cameraOrbit.ReadValue<Vector2>();
            float x = raw.x;
            float z = 0f;
            if (CameraStickHeld)
            {
                // Pad: LT + right stick. The stick's own Aim reading is suspended in RefreshHeld for as long as this
                // holds, so exactly one consumer reads it. Raw (not aim-inverted): invertAimX/Y are aiming preferences.
                Vector2 stick = _aim.ReadValue<Vector2>();
                x += stick.x;
                z += stick.y; // push away = closer
            }
            else
            {
                // Keys only when the stick is not lent to the camera; the wheel arrives as notches, not as a held axis.
                float axis = _cameraZoom.ReadValue<float>();
                if (axis > -1.001f && axis < 1.001f) z += axis;
            }
            orbit = new Vector2(Mathf.Clamp(x, -1f, 1f), 0f);
            zoomAxis = Mathf.Clamp(z, -1f, 1f);
            zoomNotches = _zoomNotches;
            _zoomNotches = 0;
        }

        // ------------------------------------------------------------------ held values

        private float Yaw()
        {
            ICameraFrame f = CameraFrame;
            return f != null ? f.PlanarYawDegrees : 0f;
        }

        private Vector2 ReadAimStick()
        {
            Vector2 stick = _aim.enabled ? _aim.ReadValue<Vector2>() : Vector2.zero;
            if (_settings.invertAimX) stick.x = -stick.x;
            if (_settings.invertAimY) stick.y = -stick.y;
            return stick;
        }

        /// <summary>Recomputes the polled state from the actions' current values (called on every Drain / PollHeld).</summary>
        public void RefreshHeld()
        {
            float yaw = Yaw();
            Vector3 moveWorld = Vector3.zero;
            if (_gameplayEnabled)
            {
                Vector2 raw = _move.ReadValue<Vector2>();
                Vector2 shaped = StickResponse.ClampUnit(StickResponse.ApplyCurve(raw, _settings.stickResponseExponent));
                moveWorld = StickResponse.ToWorld(shaped, yaw);

                // While the camera modifier is held the right stick drives the camera, so aim is not updated from it and
                // not fallen back to the cursor either: _lastAim keeps its previous value, so facing does not snap when
                // the modifier is released. Move is untouched — walking while framing is deliberate.
                bool cameraStick = CameraStickHeld;
                Vector2 stick = cameraStick ? Vector2.zero : ReadAimStick();
                if (stick.sqrMagnitude >= _settings.aimStickThreshold * _settings.aimStickThreshold)
                {
                    _lastAim = StickResponse.ToWorld(stick.normalized, yaw);
                }
                else if (!cameraStick && _tracker.Current == ControlSchemeKind.KeyboardMouse)
                {
                    ICameraFrame frame = CameraFrame;
                    Transform origin = AimOrigin;
                    if (frame != null && origin != null)
                    {
                        Vector2 px = _aimPointer.ReadValue<Vector2>();
                        Vector3 hit;
                        Vector3 dir;
                        if (frame.TryProjectCursorToFloor(px, FloorY, out hit) &&
                            StickResponse.TryDirectionTo(origin.position, hit, _settings.mouseAimDeadbandMetres, out dir))
                        {
                            _lastAim = dir;
                        }
                    }
                }
            }
            bool guardHeld = _gameplayEnabled && (_settings.guardToggle ? _guardLatched : _guard.IsPressed());
            bool heavyHeld = _gameplayEnabled && _heavy.IsPressed();
            _held = new HeldState(moveWorld, _lastAim, guardHeld, heavyHeld);
        }
    }
}
