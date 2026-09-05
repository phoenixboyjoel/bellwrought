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
            string[] others = { InputActionNames.Move, InputActionNames.Aim, InputActionNames.AimPointer, InputActionNames.WeaponSwitch, InputActionNames.Records };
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
            Assert.AreEqual(105, total, "3 maps + 32 actions + 70 bindings");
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
            AssertPath("Gameplay/WeaponArt", ControlSchemeKind.KeyboardMouse, "<Keyboard>/e");
            AssertPath("Gameplay/WeaponArt", ControlSchemeKind.Gamepad, "<Gamepad>/buttonNorth");
            AssertPath("Gameplay/Utility", ControlSchemeKind.KeyboardMouse, "<Keyboard>/f");
            AssertPath("Gameplay/Utility", ControlSchemeKind.Gamepad, "<Gamepad>/buttonWest");
            AssertPath("Gameplay/Phial", ControlSchemeKind.KeyboardMouse, "<Keyboard>/r");
            AssertPath("Gameplay/Phial", ControlSchemeKind.Gamepad, "<Gamepad>/dpad/down");
            AssertPath("Gameplay/Records", ControlSchemeKind.KeyboardMouse, "<Keyboard>/tab");
            AssertPath("Gameplay/Records", ControlSchemeKind.Gamepad, "<Gamepad>/select");
            AssertPath("Gameplay/Pause", ControlSchemeKind.KeyboardMouse, "<Keyboard>/escape");
            AssertPath("Gameplay/Pause", ControlSchemeKind.Gamepad, "<Gamepad>/start");
            AssertPath("Gameplay/TargetSwitch", ControlSchemeKind.KeyboardMouse, "<Mouse>/scroll/y");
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
                        if (binding.isComposite) { Assert.AreEqual("2DVector", binding.path, "only the 2DVector composite is used"); continue; }
                        string layout = InputControlPath.TryGetDeviceLayout(binding.path);
                        InputDevice device = layout == "Keyboard" ? keyboard : layout == "Mouse" ? (InputDevice)mouse : layout == "Gamepad" ? gamepad : null;
                        Assert.IsNotNull(device, "unexpected device layout in " + binding.path);
                        Assert.IsNotNull(InputControlPath.TryFindControl(device, binding.path), binding.path + " does not resolve on " + layout);
                        checkedPaths++;
                    }
                }
                Assert.AreEqual(66, checkedPaths);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
