// Bellwrought.Tests.EditMode.Input — Wave D (D5) routing, against real simulated devices through the real
// InputSystemSource. These are the tests that decide whether the three defects are actually fixed, so they press keys
// and read what came out rather than asserting on the asset alone:
//   D-4  one E press produces Interact and nothing else (it used to produce Interact + WeaponArt + UI/TabRight);
//   D-2  one Escape press produces exactly one pause raise, off-tick, and never enters the tick queue;
//   §3   CameraOrbit / CameraZoom / CameraRecenter reach the rig on both schemes without taking Aim or TargetSwitch.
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

        // ------------------------------------------------------------------ §3: the wheel serves two masters, in turn

        [Test]
        public void Wheel_ZoomsWhenNotHardLocked_AndSwitchesTargetWhenItIs()
        {
            Vector2 orbit; float axis; int notches;

            _source.HardLocked = false;
            Set(_mouse.scroll, new Vector2(0f, 120f));
            Assert.AreEqual(0, Count(Drain(), PlayerAction.TargetSwitch), "an unlocked notch is not a target switch");
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1, notches, "an unlocked notch is a zoom notch");
            Set(_mouse.scroll, Vector2.zero);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0, notches, "notches are drained by the poll that reports them");

            _source.HardLocked = true;
            Set(_mouse.scroll, new Vector2(0f, 120f));
            Assert.AreEqual(1, Count(Drain(), PlayerAction.TargetSwitch), "hard-locked, the notch keeps its spec meaning");
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0, notches, "and the camera does not also get it");
            Set(_mouse.scroll, Vector2.zero);
        }

        [Test]
        public void Wheel_SignSurvivesEitherScrollScale()
        {
            Vector2 orbit; float axis; int notches;
            _source.HardLocked = false;
            Set(_mouse.scroll, new Vector2(0f, -1f));   // raw scale on some platforms
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1, notches);
            Set(_mouse.scroll, Vector2.zero);
            _source.PollCamera(out orbit, out axis, out notches);
            Set(_mouse.scroll, new Vector2(0f, -120f)); // Windows scale
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1, notches, "only the sign is used, never the magnitude");
            Set(_mouse.scroll, Vector2.zero);
        }

        // ------------------------------------------------------------------ §3: orbit, zoom and recenter on both schemes

        [Test]
        public void Orbit_ReadsLeftAndRightOnKeyboardAndDpad()
        {
            Vector2 orbit; float axis; int notches;

            Press(_keyboard.zKey);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1f, orbit.x, 1e-4f, "Z orbits left");
            Assert.AreEqual(0f, orbit.y, 1e-6f, "no user vertical orbit (MASTER_PROMPT 11.1)");
            Release(_keyboard.zKey);

            Press(_keyboard.xKey);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1f, orbit.x, 1e-4f, "X orbits right");
            Release(_keyboard.xKey);

            Press(_gamepad.dpad.left);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1f, orbit.x, 1e-4f, "D-pad left orbits left with no modifier and no cost to Aim");
            Release(_gamepad.dpad.left);

            Press(_gamepad.dpad.right);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1f, orbit.x, 1e-4f);
            Release(_gamepad.dpad.right);

            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f, "released keys stop the orbit");
        }

        [Test]
        public void Orbit_DpadUpAndDownStillBelongToWeaponSwitchAndPhial()
        {
            Vector2 orbit; float axis; int notches;
            int weaponSwitch = 0;
            _source.WeaponSwitchPressed += () => weaponSwitch++;

            Press(_gamepad.dpad.up);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f);
            Assert.AreEqual(0f, orbit.y, 1e-6f, "the orbit composite binds left/right only, never the whole d-pad");
            Assert.AreEqual(1, weaponSwitch);
            Release(_gamepad.dpad.up);

            Press(_gamepad.dpad.down);
            Assert.AreEqual(1, Count(Drain(), PlayerAction.Phial));
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f);
            Release(_gamepad.dpad.down);
        }

        [Test]
        public void ZoomKeys_ReadAsASignedAxis()
        {
            Vector2 orbit; float axis; int notches;

            Press(_keyboard.equalsKey);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1f, axis, 1e-4f, "'=' zooms in (positive is closer)");
            Release(_keyboard.equalsKey);

            Press(_keyboard.minusKey);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1f, axis, 1e-4f, "'-' zooms out");
            Release(_keyboard.minusKey);

            _source.PollCamera(out orbit, out axis, out notches);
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

        // ------------------------------------------------------------------ §3: the pad modifier does not break Aim

        [Test]
        public void RightStickIsAimUntilTheModifierIsHeld_AndAimDoesNotSnapBack()
        {
            Vector3 move, aim; bool guard, heavy;
            Vector2 orbit; float axis; int notches;

            // The stick aims, as it always has.
            Set(_gamepad.rightStick, new Vector2(0f, 1f));
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, aim.z, 1e-3f, "right stick is Aim with no modifier");
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f, "and the camera gets nothing");

            // Hold LT: the stick becomes the camera, and the last aim is kept rather than zeroed.
            // The stick control is radially normalised, so a full diagonal reads 0.707 per axis. Push each axis on its
            // own so the assertion is about routing, not about the stick's own shaping.
            Set(_gamepad.rightStick, Vector2.zero);
            Press(_gamepad.leftTrigger);
            Assert.IsTrue(_source.CameraStickHeld);
            Set(_gamepad.rightStick, new Vector2(1f, 0f));
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, aim.z, 1e-3f, "aim held its previous value: facing must not snap while framing");
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1f, orbit.x, 1e-3f, "LT + stick X orbits");

            Set(_gamepad.rightStick, new Vector2(0f, -1f));
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(-1f, axis, 1e-3f, "LT + stick Y zooms; pulling back zooms out");
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, aim.z, 1e-3f, "still no aim from the camera stick");

            // Release: the stick is Aim again, from its current position.
            Release(_gamepad.leftTrigger);
            Assert.IsFalse(_source.CameraStickHeld);
            _source.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(-1f, aim.z, 1e-2f, "aim resumes from the live stick");
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f);
            Set(_gamepad.rightStick, Vector2.zero);
        }

        [Test]
        public void ModifierSuspendsTheTargetSwitchFlick()
        {
            _tracker.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Xbox);
            _source.HardLocked = true;
            int frame = 0;

            // Baseline: a flick from rest is a target switch.
            Set(_gamepad.rightStick, Vector2.zero);
            _source.FrameUpdate(++frame);
            Set(_gamepad.rightStick, new Vector2(0.95f, 0f));
            _source.FrameUpdate(++frame);
            Assert.AreEqual(1, Count(Drain(), PlayerAction.TargetSwitch));

            // With the modifier down, the same sweep must not switch targets.
            Set(_gamepad.rightStick, Vector2.zero);
            for (int i = 0; i < 20; i++) _source.FrameUpdate(++frame); // clear the flick cooldown
            Press(_gamepad.leftTrigger);
            Set(_gamepad.rightStick, new Vector2(0.95f, 0f));
            _source.FrameUpdate(++frame);
            Assert.AreEqual(0, Count(Drain(), PlayerAction.TargetSwitch), "framing the camera is not a target switch");
            Release(_gamepad.leftTrigger);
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
            CollectionAssert.AreEquivalent(
                new[] { "Gameplay/TargetSwitch + CameraZoom on <Mouse>/scroll/y" }, allowed,
                "the wheel is the only same-map share, and it is routed by hard-lock state, not merely tolerated");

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
            Vector2 orbit; float axis; int notches;
            _source.SetGameplayEnabled(false);

            Press(_keyboard.xKey);
            Set(_mouse.scroll, new Vector2(0f, 120f));
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(0f, orbit.x, 1e-6f);
            Assert.AreEqual(0f, axis, 1e-6f);
            Assert.AreEqual(0, notches, "no orbiting behind an open menu");

            _source.SetGameplayEnabled(true);
            _source.PollCamera(out orbit, out axis, out notches);
            Assert.AreEqual(1f, orbit.x, 1e-4f, "and it comes straight back on resume with the key still held");
            Release(_keyboard.xKey);
            Set(_mouse.scroll, Vector2.zero);
        }
    }
}
