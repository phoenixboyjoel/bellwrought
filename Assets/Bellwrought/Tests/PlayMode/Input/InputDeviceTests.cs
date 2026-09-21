// Bellwrought.Tests.PlayMode.Input — QA_MATRIX P26 (glyphs follow the active device within 250 ms = 15 frames at 60 Hz)
// and PM_Input_DeviceSwitchKeepsBuffer, plus pause coherence, guard toggle and camera-relative aim, all against the real
// InputRig driven by the Input System test fixture (simulated devices; hardware truth is Session C, A6 §4.9).
using System;
using System.Collections;
using System.IO;
using Bellwrought.Core;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class InputDeviceTests : InputTestFixture
    {
        private const int BudgetFrames = 15; // 250 ms at 60 rendered frames per second

        private GameObject _driverGo;
        private GameObject _rigGo;
        private SimulationDriver _driver;
        private InputRig _rig;
        private InputActionAsset _asset;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private Gamepad _gamepad;

        private sealed class FakeFrame : ICameraFrame
        {
            public float Yaw;
            public float PlanarYawDegrees => Yaw;
            public bool TryProjectCursorToFloor(Vector2 screen, float floorY, out Vector3 world)
            {
                world = new Vector3(screen.x / 100f, floorY, screen.y / 100f);
                return true;
            }
        }

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _gamepad = InputSystem.AddDevice<Gamepad>();
            _asset = InputActionAsset.FromJson(File.ReadAllText(Path.Combine(Application.dataPath, "Bellwrought/Input/Bellwrought.inputactions")));
            _driverGo = new GameObject("SimulationDriver");
            _driver = _driverGo.AddComponent<SimulationDriver>();
            _rigGo = new GameObject("InputRig");
            _rig = InputRigBuilder.BuildRuntime(_rigGo, _asset, new MemoryBindingStore());
            _rig.Bind(_driver);
            _driver.SetPauseOnFocusLoss(false); // batchmode PlayMode has no window focus; the rig disables gameplay input while the clock is paused
            _driver.SetPaused(false);
        }

        public override void TearDown()
        {
            if (_rigGo != null) UnityEngine.Object.Destroy(_rigGo);
            if (_driverGo != null) UnityEngine.Object.Destroy(_driverGo);
            if (_asset != null) UnityEngine.Object.Destroy(_asset);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator DeviceSwitchChangesGlyphs_Within250ms()
        {
            int glyphEvents = 0;
            string lastScheme = null;
            IDisposable sub = _driver.Events.Subscribe<GlyphSetChanged>(e => { glyphEvents++; lastScheme = e.ControlScheme; });
            try
            {
                yield return null; // OnEnable + first Update
                Press(_keyboard.spaceKey);
                yield return null;
                Release(_keyboard.spaceKey);
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
                Assert.AreEqual(ControlSchemeKind.KeyboardMouse, _rig.CurrentScheme);
                Assert.AreEqual("kbm/space", _rig.Glyphs.KeyFor(PlayerAction.Dodge));
                int versionBefore = _rig.Glyphs.Version;
                int eventsBefore = glyphEvents;

                Press(_gamepad.buttonEast);
                int frames = 0;
                while (_rig.CurrentScheme != ControlSchemeKind.Gamepad && frames < BudgetFrames) { yield return null; frames++; }
                Assert.AreEqual(ControlSchemeKind.Gamepad, _rig.CurrentScheme, "scheme follows the pad");
                Assert.LessOrEqual(frames, BudgetFrames, "within 15 frames (250 ms at 60 Hz)");
                Assert.AreEqual("xbox/b", _rig.Glyphs.KeyFor(PlayerAction.Dodge), "glyph swapped in the same pass");
                Assert.Greater(_rig.Glyphs.Version, versionBefore);
                yield return null; // the bus flushes on the driver's Update
                Assert.Greater(glyphEvents, eventsBefore, "GlyphSetChanged published for UI widgets");
                Assert.AreEqual(InputActionNames.SchemeGamepad, lastScheme);
                Release(_gamepad.buttonEast);
                yield return null;

                Press(_keyboard.spaceKey);
                frames = 0;
                while (_rig.CurrentScheme != ControlSchemeKind.KeyboardMouse && frames < BudgetFrames) { yield return null; frames++; }
                Assert.AreEqual(ControlSchemeKind.KeyboardMouse, _rig.CurrentScheme, "and back");
                Assert.LessOrEqual(frames, BudgetFrames);
                Assert.AreEqual("kbm/space", _rig.Glyphs.KeyFor(PlayerAction.Dodge));
                Release(_keyboard.spaceKey);
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
            }
            finally
            {
                sub.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator DeviceSwitchKeepsQueuedIntents()
        {
            yield return null;
            Press(_keyboard.spaceKey);          // Dodge on the keyboard
            Press(_gamepad.rightShoulder);      // Light on the pad → scheme switch while the dodge is still queued
            yield return null; // the scheme follows device activity on the rig's frame update
            Assert.AreEqual(ControlSchemeKind.Gamepad, _rig.CurrentScheme);
            InputIntent[] into = new InputIntent[16];
            int n = _rig.Drain(into);
            Assert.AreEqual(2, n, "neither dropped nor duplicated");
            Assert.AreEqual(PlayerAction.Dodge, into[0].Action);
            Assert.AreEqual(InputPhase.Pressed, into[0].Phase);
            Assert.AreEqual(PlayerAction.Light, into[1].Action);
            Assert.LessOrEqual(into[0].PressTick, into[0].ObservedTick);
            Assert.AreEqual(0, _rig.Drain(into), "drained once");
            Release(_keyboard.spaceKey);
            Release(_gamepad.rightShoulder);
            yield return null; // intents drain once the clock has passed their timestamp
            n = _rig.Drain(into);
            Assert.AreEqual(2, n, "releases arrive as Released intents");
            Assert.AreEqual(InputPhase.Released, into[0].Phase);
        }

        [UnityTest]
        public IEnumerator Pause_DisablesEverythingExceptPause_AndClearsTheQueue()
        {
            // Wave D: Pause no longer travels the tick queue. At Time.timeScale 0 no tick runs, so a queued pause press
            // could open the menu and could never close it (PLAYABLE_SPEC D-2). It is raised off-tick instead, and this
            // test now proves both halves: the raise arrives, and the queue stays empty.
            int pauseRaises = 0;
            _rig.PauseToggled += () => pauseRaises++;
            yield return null;
            Press(_keyboard.spaceKey);
            yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
            _driver.SetPaused(true);
            yield return null; // the rig applies pause coherence on its Update
            Assert.IsFalse(_rig.IsGameplayEnabled);
            InputIntent[] into = new InputIntent[8];
            Assert.AreEqual(0, _rig.Drain(into), "the queued dodge was cleared on pause");
            Release(_keyboard.spaceKey);
            yield return null; // one keyboard event per frame: a second delta event for the same device in one frame drops the first
            Press(_keyboard.rKey);
            yield return null;
            Assert.AreEqual(0, _rig.Drain(into), "Phial is disabled while paused");
            Press(_keyboard.escapeKey);
            yield return null;
            Assert.AreEqual(1, pauseRaises, "Pause stays live while paused so the menu can close");
            Assert.AreEqual(0, _rig.Drain(into), "and it never enters the tick queue, which cannot run at timeScale 0");
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.AreEqual(1, pauseRaises, "the release is not a second toggle");
            Release(_keyboard.rKey);
            yield return null;
            _driver.SetPaused(false);
            yield return null;
            Assert.IsTrue(_rig.IsGameplayEnabled);
            _rig.Drain(into); // discard the Released edge of R that became drainable with the clock
            Press(_keyboard.spaceKey);
            yield return null;
            int resumed = _rig.Drain(into);
            Assert.AreEqual(1, resumed);
            Assert.AreEqual(PlayerAction.Dodge, into[0].Action);
            Release(_keyboard.spaceKey);
            yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
        }

        [UnityTest]
        public IEnumerator GuardToggle_LatchesHeldState()
        {
            yield return null;
            _rig.Controls.guardToggle = true;
            Vector3 move, aim; bool guard, heavy;
            InputIntent[] into = new InputIntent[8];
            Press(_keyboard.leftShiftKey);
            Release(_keyboard.leftShiftKey);
            yield return null; // the toggle latch is applied on the rig's frame update
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.IsTrue(guard, "toggle: released key keeps guard held");
            int n = _rig.Drain(into);
            Assert.AreEqual(1, n, "only a Pressed edge, no Released");
            Assert.AreEqual(PlayerAction.Guard, into[0].Action);
            Assert.AreEqual(InputPhase.Pressed, into[0].Phase);
            Press(_keyboard.leftShiftKey);
            Release(_keyboard.leftShiftKey);
            yield return null;
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.IsFalse(guard);
            n = _rig.Drain(into);
            Assert.AreEqual(1, n);
            Assert.AreEqual(InputPhase.Released, into[0].Phase);

            _rig.Controls.guardToggle = false;
            yield return null; // settings reach the source on its frame update
            Press(_keyboard.leftShiftKey);
            yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.IsTrue(guard, "hold mode follows the key");
            Release(_keyboard.leftShiftKey);
            yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.IsFalse(guard);
        }

        [UnityTest]
        public IEnumerator MoveAndAim_AreCameraRelative_AndIndependent()
        {
            yield return null;
            FakeFrame frame = new FakeFrame { Yaw = 0f };
            _rig.SetCameraFrame(frame);
            GameObject origin = new GameObject("AimOrigin");
            try
            {
                _rig.SetAimOrigin(origin.transform);
                Vector3 move, aim; bool guard, heavy;
                Press(_keyboard.wKey);
                yield return null;
                _rig.PollHeld(out move, out aim, out guard, out heavy);
                Assert.AreEqual(1f, move.z, 1e-4f); Assert.AreEqual(0f, move.x, 1e-4f);
                frame.Yaw = 90f;
                _rig.PollHeld(out move, out aim, out guard, out heavy);
                Assert.AreEqual(1f, move.x, 1e-4f, "W follows the camera yaw"); Assert.AreEqual(0f, move.z, 1e-4f);
                Release(_keyboard.wKey);
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
                frame.Yaw = 0f;

                // Mouse aim: the cursor projects to (x/100, 0, y/100); from the origin that is a pure +X direction.
                Set(_mouse.position, new Vector2(300f, 0f));
                yield return null;
                _rig.PollHeld(out move, out aim, out guard, out heavy);
                Assert.AreEqual(1f, aim.x, 1e-4f); Assert.AreEqual(0f, aim.z, 1e-4f);
                Assert.AreEqual(0f, move.magnitude, 1e-6f, "aim did not move the player");
                Set(_mouse.position, new Vector2(10f, 10f)); // inside the 0.35 m deadband: previous aim kept
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
                _rig.PollHeld(out move, out aim, out guard, out heavy);
                Assert.AreEqual(1f, aim.x, 1e-4f);

                // Right stick overrides the cursor and switches the scheme.
                Set(_gamepad.rightStick, new Vector2(0f, 1f));
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
                _rig.PollHeld(out move, out aim, out guard, out heavy);
                Assert.AreEqual(1f, aim.z, 1e-3f);
                Assert.AreEqual(ControlSchemeKind.Gamepad, _rig.CurrentScheme);
                Set(_gamepad.rightStick, Vector2.zero);
                yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update
            }
            finally
            {
                UnityEngine.Object.Destroy(origin);
            }
        }
    }
}
