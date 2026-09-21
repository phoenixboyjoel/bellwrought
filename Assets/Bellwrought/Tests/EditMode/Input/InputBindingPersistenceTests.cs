// Bellwrought.Tests.EditMode.Input — QA_MATRIX E22: rebinding overrides round-trip through IBindingStore, conflicts are
// detected (same map, same scheme, composite parts by part), protected actions refuse, dead zone persists via settings.
// Pure JSON/logic: the asset is parsed with InputActionAsset.FromJson, no importer and no devices.
using System.Collections.Generic;
using System.IO;
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Tests.EditMode.Input
{
    internal static class TestActions
    {
        public static string AssetFile => Path.Combine(Application.dataPath, "Bellwrought/Input/Bellwrought.inputactions");

        public static InputActionAsset Load()
        {
            Assert.IsTrue(File.Exists(AssetFile), "missing " + AssetFile);
            return InputActionAsset.FromJson(File.ReadAllText(AssetFile));
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class InputBindingPersistenceTests
    {
        private readonly List<InputActionAsset> _created = new List<InputActionAsset>();

        private InputActionAsset Load()
        {
            InputActionAsset a = TestActions.Load();
            _created.Add(a);
            return a;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++) if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        [Test]
        public void OverridesRoundTrip_ConflictDetected()
        {
            InputActionAsset a = Load();
            MemoryBindingStore store = new MemoryBindingStore();
            BindingOverrideService svc = new BindingOverrideService(a, store);
            InputAction dodge = a.FindAction("Gameplay/Dodge", true);
            int idx = BindingOverrideService.FindBindingIndex(dodge, ControlSchemeKind.KeyboardMouse);
            Assert.GreaterOrEqual(idx, 0, "Dodge has a Keyboard&Mouse binding");
            Assert.AreEqual("<Keyboard>/space", dodge.bindings[idx].effectivePath);

            // Conflict: since Wave D, E is Interact and nothing else, in the same map and scheme.
            List<BindingConflict> conflicts = new List<BindingConflict>();
            int hard = svc.WouldConflict(dodge, idx, "<Keyboard>/e", conflicts);
            Assert.GreaterOrEqual(hard, 1, "rebinding Dodge to E must report a Hard conflict");
            bool anyInteract = false;
            bool anyWeaponArt = false;
            for (int i = 0; i < conflicts.Count; i++)
            {
                if (conflicts[i].ActionA == "Interact" || conflicts[i].ActionB == "Interact") anyInteract = true;
                if (conflicts[i].ActionA == "WeaponArt" || conflicts[i].ActionB == "WeaponArt") anyWeaponArt = true;
            }
            Assert.IsTrue(anyInteract, "the conflict names Interact");
            Assert.IsFalse(anyWeaponArt, "WeaponArt left E in Wave D; if this fires, E is triple-bound again");
            Assert.IsFalse(svc.TryApplyOverride(dodge, idx, "<Keyboard>/e", false, null), "refused without force");
            Assert.AreEqual("<Keyboard>/space", dodge.bindings[idx].effectivePath, "refused override leaves the binding untouched");
            Assert.AreEqual(0, store.Writes, "nothing persisted for a refused override");

            // Non-conflicting override persists. C is free: G became the Weapon Art in Wave D.
            Assert.IsTrue(svc.TryApplyOverride(dodge, idx, "<Keyboard>/c", false, null));
            Assert.AreEqual("<Keyboard>/c", dodge.bindings[idx].effectivePath);
            string json;
            Assert.IsTrue(store.TryRead(BindingStoreKeys.Bindings, out json));
            StringAssert.Contains("<Keyboard>/c", json);

            // Dead zone lives in settings, not in the asset (parameter overrides are not persisted with the asset, A6 §4.4).
            ControlsSettings cs = new ControlsSettings { deadZoneMin = 0.2f, deadZoneMax = 0.9f };
            cs.Save(store);

            // Round trip into a fresh asset parsed from the same JSON.
            InputActionAsset b = Load();
            BindingOverrideService svc2 = new BindingOverrideService(b, store);
            Assert.IsTrue(svc2.Load(), "stored overrides apply to a fresh asset");
            InputAction dodge2 = b.FindAction("Gameplay/Dodge", true);
            Assert.AreEqual("<Keyboard>/c", dodge2.bindings[idx].effectivePath);
            int padIdx = BindingOverrideService.FindBindingIndex(dodge2, ControlSchemeKind.Gamepad);
            Assert.AreEqual("<Gamepad>/buttonEast", dodge2.bindings[padIdx].effectivePath, "other bindings untouched");
            Assert.AreEqual("<Keyboard>/g", b.FindAction("Gameplay/WeaponArt", true).bindings[0].effectivePath, "WeaponArt default is untouched by the Dodge override");
            ControlsSettings loaded = ControlsSettings.Load(store);
            Assert.AreEqual(0.2f, loaded.deadZoneMin, 1e-6f);
            Assert.AreEqual(0.9f, loaded.deadZoneMax, 1e-6f);

            // Restore defaults clears the override and the stored key.
            svc2.RestoreDefaults();
            Assert.AreEqual("<Keyboard>/space", dodge2.bindings[idx].effectivePath);
            Assert.IsFalse(store.TryRead(BindingStoreKeys.Bindings, out json));
        }

        [Test]
        public void ProtectedActions_CannotBeRebound()
        {
            InputActionAsset a = Load();
            BindingOverrideService svc = new BindingOverrideService(a, new MemoryBindingStore());
            InputAction pause = a.FindAction("Gameplay/Pause", true);
            Assert.IsTrue(svc.IsProtected(pause));
            Assert.IsFalse(svc.TryApplyOverride(pause, 0, "<Keyboard>/p", true, null));
            Assert.AreEqual("<Keyboard>/escape", pause.bindings[0].effectivePath);
            Assert.IsTrue(svc.IsProtected(a.FindAction("UI/Cancel", true)));
            Assert.IsFalse(svc.IsProtected(a.FindAction("Gameplay/Dodge", true)));
        }

        [Test]
        public void Swap_ExchangesEffectivePaths()
        {
            InputActionAsset a = Load();
            MemoryBindingStore store = new MemoryBindingStore();
            BindingOverrideService svc = new BindingOverrideService(a, store);
            InputAction dodge = a.FindAction("Gameplay/Dodge", true);
            InputAction phial = a.FindAction("Gameplay/Phial", true);
            int di = BindingOverrideService.FindBindingIndex(dodge, ControlSchemeKind.KeyboardMouse);
            int pi = BindingOverrideService.FindBindingIndex(phial, ControlSchemeKind.KeyboardMouse);
            Assert.IsTrue(svc.Swap(dodge, di, phial, pi));
            Assert.AreEqual("<Keyboard>/r", dodge.bindings[di].effectivePath);
            Assert.AreEqual("<Keyboard>/space", phial.bindings[pi].effectivePath);
            Assert.AreEqual(1, store.Writes);
            List<BindingConflict> conflicts = new List<BindingConflict>();
            Assert.AreEqual(0, svc.FindConflicts(conflicts), "a swap introduces no hard conflict");
        }

        [Test]
        public void CompositePart_ConflictsByPart()
        {
            InputActionAsset a = Load();
            BindingOverrideService svc = new BindingOverrideService(a, new MemoryBindingStore());
            InputAction move = a.FindAction("Gameplay/Move", true);
            int up = -1;
            for (int i = 0; i < move.bindings.Count; i++)
                if (move.bindings[i].isPartOfComposite && move.bindings[i].path == "<Keyboard>/w") { up = i; break; }
            Assert.GreaterOrEqual(up, 0, "WASD up part found");
            List<BindingConflict> conflicts = new List<BindingConflict>();
            Assert.GreaterOrEqual(svc.WouldConflict(move, up, "<Keyboard>/space", conflicts), 1, "W → Space collides with Dodge");
            Assert.AreEqual(0, svc.WouldConflict(move, up, "<Keyboard>/i", conflicts), "W → I is free");
        }

        [Test]
        public void DefaultAsset_HasNoHardConflicts_AndNoSameMapShareAtAll()
        {
            InputActionAsset a = Load();
            List<BindingConflict> conflicts = new List<BindingConflict>();
            int hard = BindingConflictDetector.FindConflicts(a, BindingOverrideService.RebindableMaps, InputActionNames.AllowedSharedPairs, conflicts);
            Assert.AreEqual(0, hard, string.Join("\n", conflicts.ConvertAll(c => c.ToString()).ToArray()));
            bool crossMap = false, allowed = false;
            for (int i = 0; i < conflicts.Count; i++)
            {
                if (conflicts[i].Severity == ConflictSeverity.CrossMap) crossMap = true;
                if (conflicts[i].Severity == ConflictSeverity.Allowed) allowed = true;
            }
            Assert.IsTrue(crossMap, "Gameplay-vs-UI shares still exist and are still reported (W is Move and Navigate)");
            // Wave E: the last same-map share (the wheel, TargetSwitch + CameraZoom) is gone, so there is no Allowed
            // severity left to observe. That is the stronger position — an Allowed share is only ever as safe as the
            // routing code that keeps it exclusive — so the test asserts the absence rather than being deleted.
            Assert.IsFalse(allowed, "no same-map control share is left: the wheel is TargetSwitch's and zoom is '-' / '='");
            Assert.AreEqual(0, InputActionNames.AllowedSharedPairs.Length);
        }

        [Test]
        public void FileBindingStore_AtomicWriteReadDelete()
        {
            string dir = Path.Combine(Path.GetTempPath(), "bellwrought_b3_store_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                FileBindingStore store = new FileBindingStore(dir);
                string json;
                Assert.IsFalse(store.TryRead("bindings", out json));
                store.Write("bindings", "{\"a\":1}");
                Assert.IsTrue(store.TryRead("bindings", out json));
                Assert.AreEqual("{\"a\":1}", json);
                store.Write("bindings", "{\"a\":2}");
                Assert.IsTrue(store.TryRead("bindings", out json));
                Assert.AreEqual("{\"a\":2}", json);
                Assert.IsTrue(File.Exists(Path.Combine(dir, "bindings.json.bak")), "previous file kept as .bak");
                Assert.IsFalse(File.Exists(Path.Combine(dir, "bindings.json.tmp")), "no torn temp file left behind");
                store.Delete("bindings");
                Assert.IsFalse(store.TryRead("bindings", out json));
                Assert.Throws<System.ArgumentException>(() => store.Write("../evil", "{}"));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
