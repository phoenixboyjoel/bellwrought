// Bellwrought.Tests.EditMode.Input — Wave D (D5) routing, against real simulated devices through the real
// InputSystemSource. These are the tests that decide whether the three defects are actually fixed, so they press keys
// and read what came out rather than asserting on the asset alone:
//   D-4  one E press produces Interact and nothing else (it used to produce Interact + WeaponArt + UI/TabRight);
//   D-2  one Escape press produces exactly one pause raise, off-tick, and never enters the tick queue;
//   §3   the camera actions reach the rig on both schemes without taking TargetSwitch or the player's facing.
// Wave E (D-024) rewrote the camera half: the mouse delta and the right stick ARE the camera, with no held modifier,
// free aim is retired, and the wheel belongs to TargetSwitch alone. The tests that argued for LT + stick and for Z / X
// are deleted rather than adapted — they were arguments for a scheme that no longer exists.
// EditMode InputTestFixture presses are synchronous (Press/Release run an InputSystem.Update), so a callback has already
// fired by the time the next line executes. That is not true inside a [UnityTest] coroutine — see the PlayMode suite.
using System.Collections.Generic;
using Bellwrought.Core;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace Bellwrought.Tests.EditMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class InputRoutingTests : InputTestFixture
    {
        private InputActionAsset _asset;
        private InputSystemSource _source;
        private IntentQueue _queue;
        private DeviceSchemeTracker _tracker;
        private ControlsSettings _settings;
        private CombatClock _clock;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private Gamepad _gamepad;
        private double _now;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _asset = TestActions.Load();
            _queue = new IntentQueue();
            _tracker = new DeviceSchemeTracker(ControlSchemeKind.KeyboardMouse);
            _settings = new ControlsSettings();
            _source = new InputSystemSource(_asset, _queue, _tracker, _settings);
            _clock = new CombatClock(1u);
            _clock.Step(120);
            _now = 100.0;
            _clock.BeginFrame(_now);
            _source.Clock = _clock;
            _source.Bind();
        }

        public override void TearDown()
        {
            if (_source != null) { _source.Dispose(); _source = null; }
            if (_asset != null) { Object.DestroyImmediate(_asset); _asset = null; }
            base.TearDown();
        }

        /// <summary>Drains the queue and returns the actions that came out, in order.</summary>
        private List<PlayerAction> Drain()
        {
            _clock.BeginFrame(_now);
            InputIntent[] into = new InputIntent[32];
            int n = _source.Drain(into);
            List<PlayerAction> actions = new List<PlayerAction>(n);
            for (int i = 0; i < n; i++) actions.Add(into[i].Action);
            return actions;
        }

        private static int Count(List<PlayerAction> actions, PlayerAction wanted)
        {
            int n = 0;
            for (int i = 0; i < actions.Count; i++) if (actions[i] == wanted) n++;
            return n;
        }

        /// <summary>Drains whole intents (not just their action ids) so a direction can be asserted.</summary>
        private List<InputIntent> Drain2()
        {
            _clock.BeginFrame(_now);
            InputIntent[] into = new InputIntent[32];
            int n = _source.Drain(into);
            List<InputIntent> list = new List<InputIntent>(n);
            for (int i = 0; i < n; i++) list.Add(into[i]);
            return list;
        }

        private static Vector3 FirstAim(List<InputIntent> intents, PlayerAction wanted)
        {
            for (int i = 0; i < intents.Count; i++) if (intents[i].Action == wanted) return intents[i].AimWorld;
            Assert.Fail("no " + wanted + " intent was queued");
            return Vector3.zero;
        }

        // ------------------------------------------------------------------ D-4: E is Interact only

        [Test]
        public void EscapeAndE_EachResolveToExactlyOneActionInTheWholeAsset()
        {
            Assert.AreEqual(new[] { "Gameplay/Pause" }, ActionsBoundTo("<Keyboard>/escape"),
                "Escape must reach exactly one action: two of them is two pause toggles");
            Assert.AreEqual(new[] { "Gameplay/Interact" }, ActionsBoundTo("<Keyboard>/e"),
                "E was Gameplay/WeaponArt + Gameplay/Interact + UI/TabRight before Wave D");
            Assert.AreEqual(new[] { "Gameplay/WeaponArt" }, ActionsBoundTo("<Keyboard>/g"));
            Assert.AreEqual(new[] { "Gameplay/HardLock" }, ActionsBoundTo("<Keyboard>/q"),
                "UI/TabLeft moved off Q for the same reason E moved");
        }

        private string[] ActionsBoundTo(string path)
        {
            List<string> hits = new List<string>();
            ReadOnlyArray<InputActionMap> maps = _asset.actionMaps;
            for (int m = 0; m < maps.Count; m++)
            {
                ReadOnlyArray<InputBinding> bindings = maps[m].bindings;
                for (int b = 0; b < bindings.Count; b++)
                    if (!bindings[b].isComposite && bindings[b].effectivePath == path)
                        hits.Add(maps[m].name + "/" + bindings[b].action);
            }
            hits.Sort();
            return hits.ToArray();
        }

        [Test]
        public void PressingE_EnqueuesInteractOnly_AndDoesNotTouchTheUiMap()
        {
            int tabRight = 0;
            InputAction ui = _asset.FindAction(InputActionNames.UiMap + "/" + InputActionNames.TabRight, true);
            ui.performed += _ => tabRight++;
            Assert.IsTrue(ui.enabled, "the UI map is enabled for the whole session; that is the premise this guards");

            Press(_keyboard.eKey);
            List<PlayerAction> actions = Drain();

            Assert.AreEqual(1, actions.Count, "one press, one intent");
            Assert.AreEqual(PlayerAction.Interact, actions[0]);
            Assert.AreEqual(0, Count(actions, PlayerAction.WeaponArt), "E must never spend the Toll meter");
            Assert.AreEqual(0, tabRight, "UI/TabRight must not ride along on E");
            Release(_keyboard.eKey);
        }

        [Test]
        public void PressingG_EnqueuesWeaponArt()
        {
            Press(_keyboard.gKey);
            List<PlayerAction> actions = Drain();
            Assert.AreEqual(1, Count(actions, PlayerAction.WeaponArt));
            Assert.AreEqual(0, Count(actions, PlayerAction.Interact));
            Release(_keyboard.gKey);
        }

        // ------------------------------------------------------------------ D-2: exactly one pause toggle, off-tick

        [Test]
        public void Escape_RaisesPauseOffTick_Once_AndNeverEntersTheQueue()
        {
            int raised = 0;
            _source.PauseToggled += () => raised++;

            Press(_keyboard.escapeKey);
            Assert.AreEqual(1, raised, "the raise happens in the callback, before any tick runs");
            Assert.AreEqual(0, Drain().Count, "Pause must not reach the tick queue: at timeScale 0 no tick ever drains it");

            Release(_keyboard.escapeKey);
            Assert.AreEqual(1, raised, "a release is not a second toggle");
            Assert.AreEqual(0, Drain().Count);

            Press(_keyboard.escapeKey);
            Assert.AreEqual(2, raised, "the second press toggles back");
            Release(_keyboard.escapeKey);
        }

        [Test]
        public void Escape_StillRaisesWhileGameplayInputIsGated()
        {
            int raised = 0;
            _source.PauseToggled += () => raised++;
            _source.SetGameplayEnabled(false);

            Press(_keyboard.rKey);           // Phial: gated
            Press(_keyboard.escapeKey);      // Pause: exempt, or the menu could never be closed
            Release(_keyboard.rKey);
            Release(_keyboard.escapeKey);

            Assert.AreEqual(1, raised);
            Assert.AreEqual(0, Drain().Count, "nothing at all is captured while gated");
        }

        // ------------------------------------------------------------------ D-024: the wheel is the target switch, only

        [Test]
        public void Wheel_SwitchesTargetOnlyWhileHardLocked_AndNeverReachesTheCamera()
        {
            Vector2 lookDelta, lookStick; float axis;

            _source.HardLocked = false;
            Set(_mouse.scroll, new Vector2(0f, 120f));
            Assert.AreEqual(0, Count(Drain(), PlayerAction.TargetSwitch), "an unlocked notch is not a target switch");
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(0f, axis, 1e-6f, "and it is no longer a zoom either: the wheel left the camera in Wave E");
            Set(_mouse.scroll, Vector2.zero);

            _source.HardLocked = true;
            Set(_mouse.scroll, new Vector2(0f, 120f));
            Assert.AreEqual(1, Count(Drain(), PlayerAction.TargetSwitch), "hard-locked, the notch keeps its spec meaning");
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(0f, axis, 1e-6f);
            Set(_mouse.scroll, Vector2.zero);
        }

        [Test]
        public void Wheel_DirectionSurvivesEitherScrollScale()
        {
            _source.HardLocked = true;
            _source.CameraFrame = null; // yaw 0: camera-right is world +X

            Set(_mouse.scroll, new Vector2(0f, 1f));    // raw scale on some platforms
            Assert.AreEqual(1f, FirstAim(Drain2(), PlayerAction.TargetSwitch).x, 1e-4f);
            Set(_mouse.scroll, Vector2.zero);
            Drain();

            Set(_mouse.scroll, new Vector2(0f, -120f)); // Windows scale
            Assert.AreEqual(-1f, FirstAim(Drain2(), PlayerAction.TargetSwitch).x, 1e-4f,
                "only the sign is used, never the magnitude");
            Set(_mouse.scroll, Vector2.zero);
        }

        // ------------------------------------------------------------------ D-024: the camera is the mouse and the stick

        [Test]
        public void Look_IsTheRawMouseDeltaAndTheRawRightStick_BothAxes()
        {
            Vector2 lookDelta, lookStick; float axis;

            // Mouse: whatever the device reported this frame, unscaled and un-inverted. The camera owns sensitivity and
            // inversion (ICameraControl.OrbitFromInput), so anything applied here would be applied twice.
            Set(_mouse.delta, new Vector2(12f, -5f));
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(_mouse.delta.ReadValue(), lookDelta, "the mouse delta is passed through raw");
            Assert.AreNotEqual(0f, lookDelta.y, "pitch: the y axis is no longer discarded (D-024 supersedes §11.1)");

            // Stick: -1..1, both axes, with no modifier held anywhere.
            Set(_gamepad.rightStick, new Vector2(1f, 0f));
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(1f, lookStick.x, 1e-3f, "right stick yaws with nothing held");
            Set(_gamepad.rightStick, new Vector2(0f, 1f));
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(1f, lookStick.y, 1e-3f, "and pitches");
            Set(_gamepad.rightStick, Vector2.zero);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(0f, lookStick.magnitude, 1e-4f, "a centred stick asks for nothing, so the camera can idle-recentre");
        }

        [Test]
        public void Look_InvertSettingsAreNotAppliedHere()
        {
            Vector2 lookDelta, lookStick; float axis;
            _settings.invertAimX = true;
            _settings.invertAimY = true;
            Set(_gamepad.rightStick, new Vector2(1f, 1f));
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.Greater(lookStick.x, 0f, "inversion belongs to the camera; applying it in both places cancels it out");
            Assert.Greater(lookStick.y, 0f);
            Set(_gamepad.rightStick, Vector2.zero);
        }

        [Test]
        public void ZAndX_AndTheDpad_NoLongerTouchTheCamera()
        {
            Vector2 lookDelta, lookStick; float axis;

            Press(_keyboard.zKey);
            Press(_keyboard.xKey);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(Vector2.zero, lookDelta, "Joel: \"dont make Z/X rotate the camera\"");
            Assert.AreEqual(Vector2.zero, lookStick);
            Assert.AreEqual(0f, axis, 1e-6f);
            Assert.AreEqual(0, Drain().Count, "and they are not bound to anything else either");
            Release(_keyboard.zKey);
            Release(_keyboard.xKey);

            Press(_gamepad.dpad.left);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(Vector2.zero, lookStick, "the D-pad is free for a future binding, not the camera's");
            Release(_gamepad.dpad.left);
        }

        [Test]
        public void Dpad_UpAndDownStillBelongToWeaponSwitchAndPhial()
        {
            Vector2 lookDelta, lookStick; float axis;
            int weaponSwitch = 0;
            _source.WeaponSwitchPressed += () => weaponSwitch++;

            Press(_gamepad.dpad.up);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(Vector2.zero, lookStick);
            Assert.AreEqual(1, weaponSwitch);
            Release(_gamepad.dpad.up);

            Press(_gamepad.dpad.down);
            Assert.AreEqual(1, Count(Drain(), PlayerAction.Phial));
            Release(_gamepad.dpad.down);
        }

        [Test]
        public void ZoomKeys_ReadAsASignedAxis()
        {
            Vector2 lookDelta, lookStick; float axis;

            Press(_keyboard.equalsKey);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(1f, axis, 1e-4f, "'=' zooms in (positive is closer)");
            Release(_keyboard.equalsKey);

            Press(_keyboard.minusKey);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(-1f, axis, 1e-4f, "'-' zooms out");
            Release(_keyboard.minusKey);

            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(0f, axis, 1e-6f);
        }

        [Test]
        public void Recenter_RaisesOnMiddleMouseAndOnLeftStickPress()
        {
            int recentred = 0;
            _source.CameraRecentered += () => recentred++;

            Press(_mouse.middleButton);
            Release(_mouse.middleButton);
            Assert.AreEqual(1, recentred);

            Press(_gamepad.leftStickButton);
            Release(_gamepad.leftStickButton);
            Assert.AreEqual(2, recentred);
        }

        // ------------------------------------------------------------------ D-024c: facing follows movement, never a cursor

        [Test]
        public void RightStickIsTheCamera_AndNeverTurnsThePlayer()
        {
            Vector3 move, aim; bool guard, heavy;
            Vector2 lookDelta, lookStick; float axis;

            Set(_gamepad.rightStick, new Vector2(0f, 1f));
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(Vector3.zero, aim, "the right stick is not an aim device any more");
            Assert.AreEqual(0f, move.magnitude, 1e-6f);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(1f, lookStick.y, 1e-3f, "it is the camera, with no trigger held");
            Set(_gamepad.rightStick, Vector2.zero);
        }

        [Test]
        public void MovementIsTheOnlyDirectionTheInputLanePublishes()
        {
            Vector3 move, aim; bool guard, heavy;

            Press(_keyboard.dKey);                       // camera yaw 0 → D is world +X
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, move.x, 1e-4f, "the movement stick is camera-relative, and it is what facing now follows");
            Assert.AreEqual(Vector3.zero, aim,
                "and it is published ONCE, as movement: a second copy under the old aim name is how two facts drift apart");
            Release(_keyboard.dKey);
        }

        [Test]
        public void MouseMovement_NeverProducesADirection()
        {
            Vector3 move, aim; bool guard, heavy;
            Set(_mouse.position, new Vector2(1600f, 900f));
            Set(_mouse.delta, new Vector2(40f, 40f));
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(Vector3.zero, aim,
                "cursor aim is retired: at a DS3 pitch TryProjectCursorToFloor fails and the old path froze aim silently");
            Assert.AreEqual(0f, move.magnitude, 1e-6f, "and the mouse is not a movement device either");
        }

        [Test]
        public void OnlyATargetSwitchCarriesADirection()
        {
            _source.HardLocked = true;
            _source.CameraFrame = null;                  // yaw 0: camera-right is world +X

            Press(_keyboard.dKey);                       // moving, so a stale "facing" would show up here if one existed
            Set(_mouse.scroll, new Vector2(0f, 120f));
            Press(_keyboard.spaceKey);
            List<InputIntent> intents = Drain2();
            Release(_keyboard.spaceKey);
            Release(_keyboard.dKey);
            Set(_mouse.scroll, Vector2.zero);

            Assert.AreEqual(1f, FirstAim(intents, PlayerAction.TargetSwitch).x, 1e-4f, "the wheel notch keeps its direction");
            Assert.AreEqual(Vector3.zero, FirstAim(intents, PlayerAction.Dodge), "every other intent carries none");
        }

        [Test]
        public void Flick_SwitchesTargetWithNothingHeld()
        {
            _tracker.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Xbox);
            _source.HardLocked = true;
            int frame = 0;

            Set(_gamepad.rightStick, Vector2.zero);
            _source.FrameUpdate(++frame);
            Set(_gamepad.rightStick, new Vector2(0.95f, 0f));
            _source.FrameUpdate(++frame);
            Assert.AreEqual(1, Count(Drain(), PlayerAction.TargetSwitch),
                "the flick is the pad's target switch, and there is no modifier left that could suspend it");

            // The same stick is still the camera on that frame: in DS3 a flick takes the camera to the new target.
            // The value is 1, not the 0.95 that was pushed: the stick's dead-zone processor re-normalises 0.125..0.925
            // to 0..1, so anything past 0.925 saturates. That is the shaping the camera is meant to receive.
            Vector2 lookDelta, lookStick; float axis;
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.Greater(lookStick.x, 0.9f);
            Set(_gamepad.rightStick, Vector2.zero);
        }

        [Test]
        public void Flick_DoesNothingWhileUnlocked()
        {
            _tracker.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Xbox);
            _source.HardLocked = false;
            int frame = 0;
            Set(_gamepad.rightStick, Vector2.zero);
            _source.FrameUpdate(++frame);
            Set(_gamepad.rightStick, new Vector2(0.95f, 0f));
            _source.FrameUpdate(++frame);
            Assert.AreEqual(0, Count(Drain(), PlayerAction.TargetSwitch), "there is nothing to switch to");
            Set(_gamepad.rightStick, Vector2.zero);
        }

        // ------------------------------------------------------------------ the conflict picture as a whole

        [Test]
        public void Defaults_HaveNoHardConflicts_AndEveryCrossMapPairIsGateable()
        {
            List<BindingConflict> conflicts = new List<BindingConflict>();
            int hard = BindingConflictDetector.FindConflicts(
                _asset, BindingOverrideService.RebindableMaps, InputActionNames.AllowedSharedPairs, conflicts);

            List<string> hardLines = new List<string>();
            List<string> allowed = new List<string>();
            List<string> crossMap = new List<string>();
            for (int i = 0; i < conflicts.Count; i++)
            {
                BindingConflict c = conflicts[i];
                if (c.Severity == ConflictSeverity.Hard) hardLines.Add(c.ToString());
                else if (c.Severity == ConflictSeverity.Allowed) allowed.Add(c.MapA + "/" + c.ActionA + " + " + c.ActionB + " on " + c.Path);
                else crossMap.Add(c.ActionA + " + " + c.ActionB + " on " + c.Path);
            }

            Assert.AreEqual(0, hard, "the shipped defaults must not conflict: " + string.Join("; ", hardLines.ToArray()));
            CollectionAssert.IsEmpty(allowed,
                "Wave E left no same-map share at all: the wheel is TargetSwitch's and zoom is the '-' / '=' axis, so "
                + "there is no arbitration to get wrong. A new entry here has to come with the routing that makes it exclusive");

            // Every remaining share is Gameplay-vs-UI. That is survivable only because the Gameplay side is suppressed by
            // InputSystemSource.GameplayEnabled while a menu is up. Pause is the one action exempt from that gate, so no
            // cross-map share may involve it — which is exactly the D-2 defect, and this is the guard against its return.
            for (int i = 0; i < conflicts.Count; i++)
            {
                BindingConflict c = conflicts[i];
                if (c.Severity != ConflictSeverity.CrossMap) continue;
                Assert.AreNotEqual(InputActionNames.Pause, c.ActionA, "Pause is never gated, so it may not share a control: " + c);
                Assert.AreNotEqual(InputActionNames.Pause, c.ActionB, "Pause is never gated, so it may not share a control: " + c);
            }
            Assert.IsTrue(crossMap.Count > 0, "this test is worthless if it stops finding the cross-map shares it is guarding");
        }

        // ------------------------------------------------------------------ the gate

        [Test]
        public void GatedGameplay_SilencesTheCamera()
        {
            Vector2 lookDelta, lookStick; float axis;
            _source.SetGameplayEnabled(false);

            Press(_keyboard.equalsKey);
            Set(_gamepad.rightStick, new Vector2(1f, 0f));
            Set(_mouse.delta, new Vector2(30f, 30f));
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(Vector2.zero, lookDelta, "no mouse-look behind an open menu");
            Assert.AreEqual(Vector2.zero, lookStick);
            Assert.AreEqual(0f, axis, 1e-6f);

            _source.SetGameplayEnabled(true);
            _source.PollCamera(out lookDelta, out lookStick, out axis);
            Assert.AreEqual(1f, axis, 1e-4f, "and it comes straight back on resume with the key still held");
            Assert.AreEqual(1f, lookStick.x, 1e-3f, "the stick too: the map was never disabled, only the reads gated");
            Release(_keyboard.equalsKey);
            Set(_gamepad.rightStick, Vector2.zero);
        }
    }

    /// <summary>
    /// The cursor policy as a table. It is a pure decision so it can be asserted without a window: batchmode has none,
    /// and a test that actually captured the pointer would be a test that fights the machine it runs on.
    /// </summary>
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class CursorPolicyTests
    {
        [Test]
        public void Captured_OnlyWhileGameplayIsLiveAndFocused()
        {
            Assert.IsTrue(CursorPolicy.Decide(true, true).Locked, "playing: the mouse is the camera, so the cursor is captured");
            Assert.IsFalse(CursorPolicy.Decide(true, true).Visible);

            Assert.IsFalse(CursorPolicy.Decide(false, true).Locked, "a menu is up: the player needs the pointer back");
            Assert.IsTrue(CursorPolicy.Decide(false, true).Visible);

            Assert.IsFalse(CursorPolicy.Decide(true, false).Locked, "alt-tabbed: never take the pointer from another window");
            Assert.IsTrue(CursorPolicy.Decide(true, false).Visible);

            Assert.IsFalse(CursorPolicy.Decide(false, false).Locked);
        }

        [Test]
        public void StatesCompareByValue()
        {
            Assert.IsTrue(CursorPolicy.Decide(true, true).Equals(in CursorPolicy.Captured));
            Assert.IsTrue(CursorPolicy.Decide(false, true).Equals(in CursorPolicy.Released));
            Assert.IsFalse(CursorPolicy.Captured.Equals(in CursorPolicy.Released));
        }
    }
}
