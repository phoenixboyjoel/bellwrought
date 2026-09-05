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
        private readonly InputAction[] _intentActions = new InputAction[InputActionNames.IntentActions.Length];
        private readonly Action<InputAction.CallbackContext>[] _performed = new Action<InputAction.CallbackContext>[InputActionNames.IntentActions.Length];
        private readonly Action<InputAction.CallbackContext>[] _canceled = new Action<InputAction.CallbackContext>[InputActionNames.IntentActions.Length];
        private Action<InputAction.CallbackContext> _onMoveAim, _onWeaponSwitch, _onRecords;

        private bool _bound;
        private bool _gameplayEnabled;
        private bool _guardLatched;
        private bool _hardLockHeld;
        private HeldState _held = HeldState.None;
        private Vector3 _lastAim = Vector3.forward;
        private int _frame;
        private bool _warnedNoClock;

        /// <summary>Raised from callbacks with the device kind that produced the action (host feeds the scheme tracker).</summary>
        public event Action<ControlSchemeKind, GamepadFamily> DeviceActivity;
        /// <summary>Hub-only actions that have no PlayerAction (Records, WeaponSwitch).</summary>
        public event Action RecordsPressed;
        public event Action WeaponSwitchPressed;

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
                PlayerAction pa;
                InputActionNames.TryGetPlayerAction(action.name, out pa);
                PlayerAction captured = pa;
                _performed[i] = ctx => OnPerformed(captured, ctx);
                _canceled[i] = ctx => OnCanceled(captured, ctx);
                action.performed += _performed[i];
                action.canceled += _canceled[i];
            }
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
                _intentActions[i].performed -= _performed[i];
                _intentActions[i].canceled -= _canceled[i];
            }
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

                Vector2 stick = ReadAimStick();
                if (stick.sqrMagnitude >= _settings.aimStickThreshold * _settings.aimStickThreshold)
                {
                    _lastAim = StickResponse.ToWorld(stick.normalized, yaw);
                }
                else if (_tracker.Current == ControlSchemeKind.KeyboardMouse)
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
