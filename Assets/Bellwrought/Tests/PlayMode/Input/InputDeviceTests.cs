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
        }

        /// <summary>Records what the input lane hands the camera, so the rig's wiring can be asserted without a real rig.</summary>
        private sealed class RecordingCamera : ICameraControl
        {
            public Vector2 MouseLook, StickLook;
            public int MouseCalls, StickCalls, Recenters;
            public float LastDelta;

            public void SetOrbit(float yawOffsetDegrees) { }
            public void SetZoomBias(float bias) { }
            public void Recenter() { Recenters++; }

            public void OrbitFromInput(Vector2 look, bool fromMouse, float deltaSeconds)
            {
                LastDelta = deltaSeconds;
                if (fromMouse) { MouseLook += look; MouseCalls++; }
                else { StickLook += look; StickCalls++; }
            }

            public void ZoomFromInput(float axis, bool fromMouse, float deltaSeconds) { }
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
        public IEnumerator Move_IsCameraRelative_AndTheMouseNeverTurnsThePlayer()
        {
            yield return null;
            FakeFrame frame = new FakeFrame { Yaw = 0f };
            _rig.SetCameraFrame(frame);
            Vector3 move, aim; bool guard, heavy;

            Press(_keyboard.wKey);
            yield return null;
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, move.z, 1e-4f); Assert.AreEqual(0f, move.x, 1e-4f);

            frame.Yaw = 90f;
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(1f, move.x, 1e-4f, "W follows the camera yaw"); Assert.AreEqual(0f, move.z, 1e-4f);
            Assert.AreEqual(Vector3.zero, aim, "movement is the only direction the input lane publishes (D-024c)");
            Release(_keyboard.wKey);
            yield return null; // fixture input is queue-only inside a [UnityTest]; it lands on the next Input System update

            // The mouse is the camera: it neither moves the player nor points them anywhere.
            Set(_mouse.position, new Vector2(300f, 0f));
            Set(_mouse.delta, new Vector2(25f, 0f));
            yield return null;
            _rig.PollHeld(out move, out aim, out guard, out heavy);
            Assert.AreEqual(Vector3.zero, aim, "the cursor did not turn the player");
            Assert.AreEqual(0f, move.magnitude, 1e-6f);
        }

        [UnityTest]
        public IEnumerator Look_ReachesTheCamera_AsMouseImpulseAndStickRate()
        {
            yield return null;
            RecordingCamera cam = new RecordingCamera();
            _rig.SetCameraControl(cam);

            Set(_mouse.delta, new Vector2(20f, -8f));
            yield return null; // the rig hands the camera one frame of intent from its own Update
            Assert.GreaterOrEqual(cam.MouseCalls, 1, "the mouse delta reaches the camera with no modifier held");
            Assert.Greater(cam.MouseLook.x, 0f);
            Assert.Less(cam.MouseLook.y, 0f, "pitch travels in y (D-024 supersedes the §11.1 ban on vertical orbit)");
            Assert.AreEqual(0, cam.StickCalls, "and it is not mistaken for a stick rate");

            Set(_gamepad.rightStick, new Vector2(0f, 1f));
            yield return null;
            Assert.GreaterOrEqual(cam.StickCalls, 1, "the right stick reaches the camera as a rate");
            Assert.Greater(cam.StickLook.y, 0f);
            Assert.Greater(cam.LastDelta, 0f, "a rate needs the frame time; the mouse impulse must not be scaled by it");
            Set(_gamepad.rightStick, Vector2.zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Cursor_IsCapturedWhilePlaying_AndHandedBackOnPause()
        {
            yield return null;
            // Batchmode has no window, so the focus premise is stated rather than waited for (the real game gets it from
            // OnApplicationFocus). The assertions read the rig's DECISION, not UnityEngine.Cursor: the write does happen
            // in play mode, but a batchmode run has no window for it to land on, so reading it back would prove nothing.
            _rig.SetWindowFocused(true);
            Assert.IsTrue(_rig.IsGameplayEnabled);
            Assert.IsTrue(_rig.CursorRequest.Locked, "the mouse is the camera, so the cursor is captured while playing");
            Assert.IsFalse(_rig.CursorRequest.Visible);

            _driver.SetPaused(true);
            yield return null; // the rig applies pause coherence, and the cursor policy with it, on its Update
            Assert.IsFalse(_rig.CursorRequest.Locked, "a menu is up: the pointer is the player's again");
            Assert.IsTrue(_rig.CursorRequest.Visible);

            _driver.SetPaused(false);
            yield return null;
            Assert.IsTrue(_rig.CursorRequest.Locked, "and it is taken back on resume");
        }
    }
}
