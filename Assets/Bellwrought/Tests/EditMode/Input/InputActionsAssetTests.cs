// Bellwrought.Tests.EditMode.Input — the action asset as data: required maps/actions/schemes, unique ids, Developer map
// hygiene, and every binding path resolving on real devices of its layout (Input System 1.20 test fixture).
using System;
using System.Collections.Generic;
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
    public sealed class InputActionsAssetTests
    {
        private InputActionAsset _asset;

        [SetUp]
        public void SetUp() { _asset = TestActions.Load(); }

        [TearDown]
        public void TearDown() { if (_asset != null) UnityEngine.Object.DestroyImmediate(_asset); }

        [Test]
        public void Asset_HasRequiredMapsActionsAndSchemes()
        {
            Assert.IsNotNull(_asset.FindActionMap(InputActionNames.GameplayMap, false));
            Assert.IsNotNull(_asset.FindActionMap(InputActionNames.UiMap, false));
            Assert.IsNotNull(_asset.FindActionMap(InputActionNames.DeveloperMap, false));
            for (int i = 0; i < InputActionNames.IntentActions.Length; i++)
                Assert.IsNotNull(_asset.FindAction(InputActionNames.GameplayMap + "/" + InputActionNames.IntentActions[i], false), InputActionNames.IntentActions[i]);
            string[] others = { InputActionNames.Move, InputActionNames.Look, InputActionNames.LookDelta, InputActionNames.WeaponSwitch, InputActionNames.Records,
                InputActionNames.CameraZoom, InputActionNames.CameraRecenter };
            for (int i = 0; i < others.Length; i++) Assert.IsNotNull(_asset.FindAction(InputActionNames.GameplayMap + "/" + others[i], false), others[i]);
            string[] ui = { InputActionNames.Navigate, InputActionNames.Submit, InputActionNames.Cancel, InputActionNames.Point, InputActionNames.Click, InputActionNames.ScrollWheel, InputActionNames.TabLeft, InputActionNames.TabRight };
            for (int i = 0; i < ui.Length; i++) Assert.IsNotNull(_asset.FindAction(InputActionNames.UiMap + "/" + ui[i], false), ui[i]);
            string[] dev = { InputActionNames.DiagnosticsOverlay, InputActionNames.CaptureMenu, InputActionNames.FrameLab, InputActionNames.FrameStep };
            for (int i = 0; i < dev.Length; i++) Assert.IsNotNull(_asset.FindAction(InputActionNames.DeveloperMap + "/" + dev[i], false), dev[i]);
            Assert.AreEqual(2, _asset.controlSchemes.Count);
            Assert.AreEqual(InputActionNames.SchemeKeyboardMouse, _asset.controlSchemes[0].bindingGroup);
            Assert.AreEqual(InputActionNames.SchemeGamepad, _asset.controlSchemes[1].bindingGroup);
        }

        [Test]
        public void Asset_IdsAreUniqueGuids()
        {
            HashSet<Guid> ids = new HashSet<Guid>();
            int total = 0;
            ReadOnlyArray<InputActionMap> maps = _asset.actionMaps;
            for (int m = 0; m < maps.Count; m++)
            {
                Assert.AreNotEqual(Guid.Empty, maps[m].id); Assert.IsTrue(ids.Add(maps[m].id)); total++;
                for (int a = 0; a < maps[m].actions.Count; a++) { Assert.AreNotEqual(Guid.Empty, maps[m].actions[a].id); Assert.IsTrue(ids.Add(maps[m].actions[a].id), maps[m].actions[a].name); total++; }
                for (int b = 0; b < maps[m].bindings.Count; b++) { Assert.AreNotEqual(Guid.Empty, maps[m].bindings[b].id); Assert.IsTrue(ids.Add(maps[m].bindings[b].id), maps[m].bindings[b].path); total++; }
            }
            Assert.AreEqual(112, total, "3 maps + 34 actions + 75 bindings");
        }

        /// <summary>
        /// The Wave E scheme, stated as the asset: the camera is the mouse and the right stick, with no modifier and no
        /// cursor. Each of these was a real control in the Wave D build, and each one moving is a decision (D-024).
        /// </summary>
        [Test]
        public void Asset_CameraIsTheMouseAndTheRightStick_WithNoModifierAndNoCursor()
        {
            AssertPath("Gameplay/Look", ControlSchemeKind.Gamepad, "<Gamepad>/rightStick");
            AssertPath("Gameplay/LookDelta", ControlSchemeKind.KeyboardMouse, "<Mouse>/delta");
            // Right-stick PRESS stays lock-on: the stick moving the camera must not have cost us the lock button.
            AssertPath("Gameplay/HardLock", ControlSchemeKind.Gamepad, "<Gamepad>/rightStickPress");

            Assert.IsNull(_asset.FindAction("Gameplay/CameraOrbit", false), "CameraOrbit is gone: Z / X and the D-pad do not turn the camera");
            Assert.IsNull(_asset.FindAction("Gameplay/CameraModifier", false), "CameraModifier is gone: LT is the parry button, not a camera key");
            Assert.IsNull(_asset.FindAction("Gameplay/Aim", false), "free aim retired (D-024c)");
            Assert.IsNull(_asset.FindAction("Gameplay/AimPointer", false), "cursor aim retired (D-024c)");

            CollectionAssert.IsEmpty(BoundTo("<Gamepad>/leftTrigger"), "LT must be free for the parry / offhand button");
            CollectionAssert.IsEmpty(BoundTo("<Keyboard>/z"), "Joel: \"dont make Z/X rotate the camera\"");
            CollectionAssert.IsEmpty(BoundTo("<Keyboard>/x"));
            CollectionAssert.IsEmpty(BoundTo("<Gamepad>/dpad/left"), "the D-pad no longer orbits");
            CollectionAssert.IsEmpty(BoundTo("<Gamepad>/dpad/right"));
            // <Mouse>/position survives in the UI map (pointing at menus) and nowhere in Gameplay.
            CollectionAssert.AreEqual(new[] { "UI/Point" }, BoundTo("<Mouse>/position"));
        }

        /// <summary>
        /// The wheel is TargetSwitch's alone now. That is what empties <see cref="InputActionNames.AllowedSharedPairs"/>,
        /// and the empty list is only true while no other action claims scroll/y.
        /// </summary>
        [Test]
        public void Asset_WheelBelongsToTargetSwitchAlone_AndZoomIsTheMinusEqualsAxis()
        {
            CollectionAssert.AreEqual(new[] { "Gameplay/TargetSwitch" }, BoundTo("<Mouse>/scroll/y"));
            AssertPartPaths("Gameplay/CameraZoom", "<Keyboard>/minus", "<Keyboard>/equals");
            Assert.AreEqual(0, InputActionNames.AllowedSharedPairs.Length,
                "no same-map control share is left to arbitrate; adding one means arguing for it in AllowedSharedPairs");
        }

        /// <summary>Every map/action pair bound to a path, sorted. Composite headers ("2DVector") are not controls.</summary>
        private string[] BoundTo(string path)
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
        public void Asset_SpecDefaultsAreBound()
        {
            AssertPath("Gameplay/Light", ControlSchemeKind.KeyboardMouse, "<Mouse>/leftButton");
            AssertPath("Gameplay/Light", ControlSchemeKind.Gamepad, "<Gamepad>/rightShoulder");
            AssertPath("Gameplay/Heavy", ControlSchemeKind.KeyboardMouse, "<Mouse>/rightButton");
            AssertPath("Gameplay/Heavy", ControlSchemeKind.Gamepad, "<Gamepad>/rightTrigger");
            AssertPath("Gameplay/Guard", ControlSchemeKind.KeyboardMouse, "<Keyboard>/leftShift");
            AssertPath("Gameplay/Guard", ControlSchemeKind.Gamepad, "<Gamepad>/leftShoulder");
            AssertPath("Gameplay/Dodge", ControlSchemeKind.KeyboardMouse, "<Keyboard>/space");
            AssertPath("Gameplay/Dodge", ControlSchemeKind.Gamepad, "<Gamepad>/buttonEast");
            AssertPath("Gameplay/HardLock", ControlSchemeKind.KeyboardMouse, "<Keyboard>/q");
            AssertPath("Gameplay/HardLock", ControlSchemeKind.Gamepad, "<Gamepad>/rightStickPress");
            // Wave D: E became Interact only, so the Weapon Art moved to a free key. The pad binding did not move —
            // buttonNorth was never in conflict and MASTER_PROMPT 12.1 fixes Y / Triangle = Weapon Art.
            AssertPath("Gameplay/WeaponArt", ControlSchemeKind.KeyboardMouse, "<Keyboard>/g");
            AssertPath("Gameplay/WeaponArt", ControlSchemeKind.Gamepad, "<Gamepad>/buttonNorth");
            AssertPath("Gameplay/Interact", ControlSchemeKind.KeyboardMouse, "<Keyboard>/e");
            AssertPath("Gameplay/Interact", ControlSchemeKind.Gamepad, "<Gamepad>/buttonSouth");
            AssertPath("Gameplay/Utility", ControlSchemeKind.KeyboardMouse, "<Keyboard>/f");
            AssertPath("Gameplay/Utility", ControlSchemeKind.Gamepad, "<Gamepad>/buttonWest");
            AssertPath("Gameplay/Phial", ControlSchemeKind.KeyboardMouse, "<Keyboard>/r");
            AssertPath("Gameplay/Phial", ControlSchemeKind.Gamepad, "<Gamepad>/dpad/down");
            AssertPath("Gameplay/Records", ControlSchemeKind.KeyboardMouse, "<Keyboard>/tab");
            AssertPath("Gameplay/Records", ControlSchemeKind.Gamepad, "<Gamepad>/select");
            AssertPath("Gameplay/Pause", ControlSchemeKind.KeyboardMouse, "<Keyboard>/escape");
            AssertPath("Gameplay/Pause", ControlSchemeKind.Gamepad, "<Gamepad>/start");
            AssertPath("Gameplay/TargetSwitch", ControlSchemeKind.KeyboardMouse, "<Mouse>/scroll/y");
            // Camera (Wave E, D-024). Zoom is the '-' / '=' axis and has no pad binding at all: a Dark Souls 3 camera
            // holds its distance, and the hub keeps the keys only because its profile still allows a dolly.
            AssertPath("Gameplay/CameraRecenter", ControlSchemeKind.KeyboardMouse, "<Mouse>/middleButton");
            AssertPath("Gameplay/CameraRecenter", ControlSchemeKind.Gamepad, "<Gamepad>/leftStickPress");
            AssertPartPaths("Gameplay/CameraZoom", "<Keyboard>/minus", "<Keyboard>/equals");
            // Escape reaches exactly one action, or one press is two pause toggles (D-2). UI/Cancel moved to Backspace.
            AssertPath("Gameplay/Pause", ControlSchemeKind.KeyboardMouse, "<Keyboard>/escape");
            AssertPath("UI/Cancel", ControlSchemeKind.KeyboardMouse, "<Keyboard>/backspace");
            AssertPath("UI/TabLeft", ControlSchemeKind.KeyboardMouse, "<Keyboard>/pageUp");
            AssertPath("UI/TabRight", ControlSchemeKind.KeyboardMouse, "<Keyboard>/pageDown");
        }

        /// <summary>Every composite part path on the action, in binding order.</summary>
        private void AssertPartPaths(string action, params string[] expected)
        {
            InputAction a = _asset.FindAction(action, true);
            List<string> parts = new List<string>();
            for (int i = 0; i < a.bindings.Count; i++)
                if (a.bindings[i].isPartOfComposite) parts.Add(a.bindings[i].effectivePath);
            CollectionAssert.AreEqual(expected, parts, action + " composite parts");
        }

        private void AssertPath(string action, ControlSchemeKind scheme, string expected)
        {
            InputAction a = _asset.FindAction(action, true);
            int idx = BindingOverrideService.FindBindingIndex(a, scheme);
            Assert.GreaterOrEqual(idx, 0, action + " " + scheme);
            Assert.AreEqual(expected, a.bindings[idx].effectivePath, action + " " + scheme);
        }

        [Test]
        public void Asset_DeveloperMapIsFunctionKeysOnly_AndCarriesSpecKeys()
        {
            InputActionMap dev = _asset.FindActionMap(InputActionNames.DeveloperMap, true);
            for (int b = 0; b < dev.bindings.Count; b++)
                StringAssert.StartsWith("<Keyboard>/f", dev.bindings[b].path, "developer keys are function keys only");
            Assert.AreEqual("<Keyboard>/f1", dev.FindAction(InputActionNames.DiagnosticsOverlay, true).bindings[0].path);
            Assert.AreEqual("<Keyboard>/f2", dev.FindAction(InputActionNames.CaptureMenu, true).bindings[0].path);
            Assert.AreEqual("<Keyboard>/f8", dev.FindAction(InputActionNames.FrameLab, true).bindings[0].path);
            Assert.IsFalse(dev.enabled, "the Developer map is never enabled by the asset itself");
        }
    }

    /// <summary>Uses the Input System's own test fixture: a blank input system with temporary devices per layout.</summary>
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class InputActionsLayoutTests : InputTestFixture
    {
        [Test]
        public void Asset_EveryBindingPathResolvesOnItsDevice()
        {
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Mouse mouse = InputSystem.AddDevice<Mouse>();
            Gamepad gamepad = InputSystem.AddDevice<Gamepad>();
            InputActionAsset asset = TestActions.Load();
            try
            {
                int checkedPaths = 0;
                ReadOnlyArray<InputActionMap> maps = asset.actionMaps;
                for (int m = 0; m < maps.Count; m++)
                {
                    ReadOnlyArray<InputBinding> bindings = maps[m].bindings;
                    for (int b = 0; b < bindings.Count; b++)
                    {
                        InputBinding binding = bindings[b];
                        if (binding.isComposite)
                        {
                            Assert.IsTrue(binding.path == "2DVector" || binding.path == "1DAxis",
                                "only 2DVector (Move, Navigate) and 1DAxis (CameraZoom keys) composites are used, found " + binding.path);
                            continue;
                        }
                        string layout = InputControlPath.TryGetDeviceLayout(binding.path);
                        InputDevice device = layout == "Keyboard" ? keyboard : layout == "Mouse" ? (InputDevice)mouse : layout == "Gamepad" ? gamepad : null;
                        Assert.IsNotNull(device, "unexpected device layout in " + binding.path);
                        Assert.IsNotNull(InputControlPath.TryFindControl(device, binding.path), binding.path + " does not resolve on " + layout);
                        checkedPaths++;
                    }
                }
                Assert.AreEqual(70, checkedPaths);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
