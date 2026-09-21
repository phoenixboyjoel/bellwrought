// Bellwrought.Menus — Escape / Start into MenuScreenStack.Toggle(), off-tick (D2, defect D-2).
//
// THE TRAP THIS FILE EXISTS TO AVOID. Pause is Rate 0 on the combat clock plus Time.timeScale 0, so once the game is
// paused NO TICK EVER RUNS AGAIN. Anything that reads the pause press from the tick pipeline — InputBuffer.PausePressed,
// which is ingested in SimulationPhase.InputIngest — can pause the game and can then never un-pause it. So this router
// subscribes straight to the Gameplay/Pause InputAction's `performed` callback, which the Input System raises from its
// own player-loop update and is therefore independent of timeScale, and consumes it from Update().
//
// This is the path Bellwrought.Input already reserved: InputSystemSource.SetGameplayEnabled leaves every action enabled
// (disabling one while its control is held leaves a stale press cache and swallows the first press after unpause —
// verified in PlayMode 2026-09-05) and its callbacks gate on `_gameplayEnabled` with `action != PlayerAction.Pause`.
// Pause is the one action that still fires while the game is paused. Nothing here swaps action maps.
//
// ONE TOGGLE PER FRAME. Escape reaches the game twice: as Gameplay/Pause, and as UI Cancel on the EventSystem (the
// InputSystemUIInputModule in Bootstrap has no actions assigned, so it auto-assigns the package's DefaultInputActions,
// whose Cancel is bound to <Keyboard>/escape — that binding is inside the package and is NOT the project's UI/Cancel).
// Without a guard the menu would open on the action and close again on the cancel in the same frame. Both paths call
// TryClaimFrame(); the first one in wins and the second is dropped. Execution order puts this router (-790) ahead of the
// EventSystem (0), so the keyboard path always resolves as "toggle", and pad B still reaches MenuCancelRelay on its own.
using System;
using Bellwrought.Core;
using Bellwrought.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Menus
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-790)] // after MenuScreenStack (-800), well before the EventSystem (0)
    public sealed class MenuInputRouter : MonoBehaviour
    {
        /// <summary>The Gameplay action this router reads. Matches Bellwrought.Input.InputActionNames.Pause.</summary>
        public const string PauseActionName = "Pause";
        /// <summary>Fallback bindings used only when no InputRig is loaded (the Title scene carries none).</summary>
        public const string FallbackKeyboardBinding = "<Keyboard>/escape";
        public const string FallbackGamepadBinding = "<Gamepad>/start";
        private const float RigProbeSeconds = 0.25f;
        /// <summary>A press is acted on this frame or the next; anything older is stale (the router was disabled).</summary>
        private const int PressLifetimeFrames = 2;

        [SerializeField] private MenuScreenStack stack;
        [SerializeField, Tooltip("Bind Esc/Start directly when no InputRig is in the loaded scenes, so the menu is never unreachable.")]
        private bool allowFallbackBinding = true;

        private InputRig _rig;
        private InputAction _rigPause;
        private InputAction _fallback;
        private Action<InputAction.CallbackContext> _onPause;
        private int _pressFrame = -1;
        private int _claimedFrame = -1;
        private float _nextProbe;

        /// <summary>True while the router is reading its own Esc/Start binding because no InputRig was found.</summary>
        public bool UsingFallbackBinding => _fallback != null && _fallback.enabled;
        /// <summary>The rig whose Gameplay/Pause action is being read; null when none is loaded.</summary>
        public InputRig BoundRig => _rig;
        public bool HasPauseSource => _rigPause != null || UsingFallbackBinding;
        public int LastClaimedFrame => _claimedFrame;

        /// <summary>
        /// One menu action per rendered frame. Both the Pause action and the EventSystem cancel relay call this; the
        /// loser is dropped. Public so D3's screens can claim a frame for their own shortcut keys.
        /// </summary>
        public bool TryClaimFrame()
        {
            if (_claimedFrame == Time.frameCount) return false;
            _claimedFrame = Time.frameCount;
            return true;
        }

        /// <summary>Test seam: behaves exactly as a real Esc press arriving from the action callback.</summary>
        public void SimulatePausePress()
        {
            _pressFrame = Time.frameCount;
        }

        private void Awake()
        {
            _onPause = OnPausePerformed;
            if (stack == null) stack = GetComponent<MenuScreenStack>();
            if (stack != null) stack.Router = this;
        }

        private void OnEnable()
        {
            _pressFrame = -1;
            _nextProbe = 0f;
        }

        private void OnDisable()
        {
            BindRig(null);
            DisableFallback();
        }

        private void Update()
        {
            ResolveSource();
            if (_pressFrame < 0) return;
            // Frames, not seconds: at Time.timeScale 0 every scaled clock is frozen, and frameCount is not.
            bool fresh = Time.frameCount - _pressFrame <= PressLifetimeFrames;
            _pressFrame = -1;
            if (!fresh) return;
            if (stack == null) return;
            if (!TryClaimFrame()) return;
            stack.Toggle();
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            _pressFrame = Time.frameCount;
        }

        // ---------------------------------------------------------------- source resolution

        private void ResolveSource()
        {
            // `_rig == null` is Unity's null check: it is also true once the rig's scene was unloaded and the object
            // destroyed, which is exactly when the cached action must be dropped.
            if (_rig == null && _rigPause != null) BindRig(null);

            if (_rig == null)
            {
                if (Time.unscaledTime >= _nextProbe)
                {
                    _nextProbe = Time.unscaledTime + RigProbeSeconds;
                    InputRig found = UnityEngine.Object.FindFirstObjectByType<InputRig>(FindObjectsInactive.Exclude);
                    if (found != null) BindRig(found);
                }
            }

            if (_rigPause != null) { DisableFallback(); return; }
            if (allowFallbackBinding) EnableFallback();
        }

        private void BindRig(InputRig rig)
        {
            if (_rigPause != null)
            {
                // Safe even when the runtime asset behind it was destroyed: InputAction is a plain managed object and
                // `performed` is a managed callback array.
                try { _rigPause.performed -= _onPause; }
                catch (Exception e) { DevLog.Warn("Menu", "unsubscribing the pause action threw: " + e.Message); }
                _rigPause = null;
            }
            _rig = rig;
            if (rig == null) return;
            InputSystemSource source = rig.Source;
            InputActionMap map = source != null ? source.GameplayMap : null;
            InputAction action = map != null ? map.FindAction(PauseActionName, false) : null;
            if (action == null)
            {
                DevLog.Warn("Menu", "the InputRig has no Gameplay/" + PauseActionName + " action; falling back to " + FallbackKeyboardBinding);
                _rig = null;
                return;
            }
            _rigPause = action;
            _rigPause.performed += _onPause;
        }

        private void EnableFallback()
        {
            if (_fallback == null)
            {
                _fallback = new InputAction("MenuPause", InputActionType.Button);
                _fallback.AddBinding(FallbackKeyboardBinding);
                _fallback.AddBinding(FallbackGamepadBinding);
                _fallback.performed += _onPause;
            }
            if (!_fallback.enabled) _fallback.Enable();
        }

        private void DisableFallback()
        {
            if (_fallback == null) return;
            _fallback.performed -= _onPause;
            _fallback.Disable();
            _fallback.Dispose();
            _fallback = null;
        }

        /// <summary>Generator / test wiring.</summary>
        public void Configure(MenuScreenStack menuStack, bool fallbackBinding)
        {
            stack = menuStack;
            allowFallbackBinding = fallbackBinding;
            if (stack != null) stack.Router = this;
        }
    }
}
