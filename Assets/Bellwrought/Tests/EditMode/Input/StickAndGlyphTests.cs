// Bellwrought.Tests.EditMode.Input — dead-zone math, response curves, camera-relative rotation, flick detection, scheme
// tracking, glyph keys, controls settings and the rumble service. All pure (no devices).
using Bellwrought.Input;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bellwrought.Tests.EditMode.Input
{
    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class StickResponseTests
    {
        [Test]
        public void RadialDeadZone_BelowMinZero_AboveMaxUnit_BandRenormalised()
        {
            Assert.AreEqual(Vector2.zero, StickResponse.RadialDeadZone(new Vector2(0.1f, 0.05f), 0.125f, 0.925f));
            Vector2 full = StickResponse.RadialDeadZone(new Vector2(0f, 0.95f), 0.125f, 0.925f);
            Assert.AreEqual(1f, full.magnitude, 1e-5f);
            Vector2 mid = StickResponse.RadialDeadZone(new Vector2(0.525f, 0f), 0.125f, 0.925f); // half-way through the band
            Assert.AreEqual(0.5f, mid.magnitude, 1e-5f);
            Assert.AreEqual(1f, mid.normalized.x, 1e-5f, "direction preserved");
            Vector2 justOut = StickResponse.RadialDeadZone(new Vector2(0.126f, 0f), 0.125f, 0.925f);
            Assert.Less(justOut.magnitude, 0.01f, "leaving the dead zone starts from zero, no jump");
        }

        [Test]
        public void ApplyCurve_ExponentShapesMagnitudeOnly()
        {
            Vector2 v = new Vector2(0.3f, 0.4f); // magnitude 0.5
            Vector2 linear = StickResponse.ApplyCurve(v, 1f);
            Assert.AreEqual(v, linear);
            Vector2 cubic = StickResponse.ApplyCurve(v, 3f);
            Assert.AreEqual(0.125f, cubic.magnitude, 1e-5f);
            Assert.AreEqual(v.normalized.x, cubic.normalized.x, 1e-5f);
            Assert.AreEqual(1f, StickResponse.ApplyCurve(new Vector2(0f, 1f), 3f).magnitude, 1e-5f, "full deflection stays full");
            Assert.AreEqual(1f, StickResponse.ApplyCurve(new Vector2(1f, 1f), 2f).magnitude, 1e-5f, "over-unit input is clamped");
        }

        [Test]
        public void ClampUnit_NormalisesDiagonals()
        {
            Vector2 d = StickResponse.ClampUnit(new Vector2(1f, 1f));
            Assert.AreEqual(1f, d.magnitude, 1e-5f);
            Assert.AreEqual(new Vector2(0.5f, 0f), StickResponse.ClampUnit(new Vector2(0.5f, 0f)));
        }

        [Test]
        public void ToWorld_RotatesByCameraYaw()
        {
            Vector3 up0 = StickResponse.ToWorld(new Vector2(0f, 1f), 0f);
            Assert.AreEqual(0f, up0.x, 1e-5f); Assert.AreEqual(1f, up0.z, 1e-5f);
            Vector3 up90 = StickResponse.ToWorld(new Vector2(0f, 1f), 90f);
            Assert.AreEqual(1f, up90.x, 1e-5f); Assert.AreEqual(0f, up90.z, 1e-5f);
            Vector3 right45 = StickResponse.ToWorld(new Vector2(1f, 0f), 45f);
            Vector3 expected = Quaternion.Euler(0f, 45f, 0f) * Vector3.right;
            Assert.AreEqual(expected.x, right45.x, 1e-5f); Assert.AreEqual(expected.z, right45.z, 1e-5f);
            Assert.AreEqual(0f, right45.y, 1e-6f, "planar");
        }

        [Test]
        public void TryDirectionTo_RespectsDeadband()
        {
            Vector3 dir;
            Assert.IsFalse(StickResponse.TryDirectionTo(Vector3.zero, new Vector3(0.2f, 0f, 0.2f), 0.35f, out dir));
            Assert.IsTrue(StickResponse.TryDirectionTo(Vector3.zero, new Vector3(0f, 5f, 2f), 0.35f, out dir));
            Assert.AreEqual(Vector3.forward, dir, "height ignored");
        }

        [Test]
        public void FlickDetector_FastRiseOnly_WithCooldown()
        {
            FlickDetector f = new FlickDetector();
            Vector2 dir;
            Assert.IsFalse(f.Update(Vector2.zero, 0, out dir));
            Assert.IsTrue(f.Update(new Vector2(0.9f, 0f), 2, out dir), "rest → 0.9 within 4 frames is a flick");
            Assert.AreEqual(1f, dir.x, 1e-5f);
            Assert.IsFalse(f.Update(new Vector2(0.95f, 0f), 3, out dir), "held above threshold does not re-trigger");
            Assert.IsFalse(f.Update(Vector2.zero, 4, out dir));
            Assert.IsFalse(f.Update(new Vector2(0f, 0.9f), 6, out dir), "inside the 15-frame cooldown");
            Assert.IsFalse(f.Update(Vector2.zero, 20, out dir));
            Assert.IsTrue(f.Update(new Vector2(0f, -0.9f), 22, out dir), "after cooldown and a rest");
            Assert.AreEqual(-1f, dir.y, 1e-5f);
            Assert.IsFalse(f.Update(Vector2.zero, 40, out dir));
            Assert.IsFalse(f.Update(new Vector2(0.5f, 0f), 41, out dir));
            Assert.IsFalse(f.Update(new Vector2(0.6f, 0f), 44, out dir));
            Assert.IsFalse(f.Update(new Vector2(0.9f, 0f), 47, out dir), "a slow rise (7 frames) is not a flick");
            Assert.AreEqual(2, f.FlickCount);
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class SchemeAndGlyphTests
    {
        [Test]
        public void Tracker_SwitchesOnOtherDeviceKind_IgnoresNone()
        {
            DeviceSchemeTracker t = new DeviceSchemeTracker(ControlSchemeKind.KeyboardMouse);
            Assert.IsFalse(t.Observe(ControlSchemeKind.KeyboardMouse, GamepadFamily.Unknown));
            Assert.IsFalse(t.Observe(ControlSchemeKind.None, GamepadFamily.Unknown));
            Assert.IsTrue(t.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Xbox));
            Assert.AreEqual(ControlSchemeKind.Gamepad, t.Current);
            Assert.AreEqual(GamepadFamily.Xbox, t.PadFamily);
            Assert.IsFalse(t.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Xbox));
            Assert.IsTrue(t.Observe(ControlSchemeKind.Gamepad, GamepadFamily.PlayStation), "a different pad family is a glyph change");
            Assert.IsTrue(t.Observe(ControlSchemeKind.KeyboardMouse, GamepadFamily.Unknown));
            Assert.AreEqual(3, t.ChangeCount);
        }

        [Test]
        public void GlyphKeys_MapFamilies()
        {
            Assert.AreEqual("xbox/b", GlyphKeys.ForPath("<Gamepad>/buttonEast", GlyphFamily.Xbox));
            Assert.AreEqual("ps/circle", GlyphKeys.ForPath("<Gamepad>/buttonEast", GlyphFamily.PlayStation));
            Assert.AreEqual("switch/a", GlyphKeys.ForPath("<Gamepad>/buttonEast", GlyphFamily.Nintendo));
            Assert.AreEqual("pad/east", GlyphKeys.ForPath("<Gamepad>/buttonEast", GlyphFamily.Generic));
            Assert.AreEqual("xbox/rb", GlyphKeys.ForPath("<Gamepad>/rightShoulder", GlyphFamily.Xbox));
            Assert.AreEqual("ps/r2", GlyphKeys.ForPath("<Gamepad>/rightTrigger", GlyphFamily.PlayStation));
            Assert.AreEqual("xbox/dpad_down", GlyphKeys.ForPath("<Gamepad>/dpad/down", GlyphFamily.Xbox));
            Assert.AreEqual("kbm/space", GlyphKeys.ForPath("<Keyboard>/space", GlyphFamily.Auto));
            Assert.AreEqual("kbm/left_shift", GlyphKeys.ForPath("<Keyboard>/leftShift", GlyphFamily.Auto));
            Assert.AreEqual("kbm/mouse_left", GlyphKeys.ForPath("<Mouse>/leftButton", GlyphFamily.Auto));
            Assert.AreEqual("kbm/mouse_wheel", GlyphKeys.ForPath("<Mouse>/scroll/y", GlyphFamily.Auto));
            Assert.AreEqual(GlyphKeys.Unknown, GlyphKeys.ForPath("*/{Submit}", GlyphFamily.Auto));
            Assert.AreEqual(GlyphKeys.Unknown, GlyphKeys.ForPath("", GlyphFamily.Auto));
        }

        [Test]
        public void GlyphProvider_KeysFollowSchemeAndFamily_VersionBumps()
        {
            InputActionAsset asset = TestActions.Load();
            try
            {
                DeviceSchemeTracker tracker = new DeviceSchemeTracker(ControlSchemeKind.KeyboardMouse);
                GlyphProvider glyphs = new GlyphProvider(asset, tracker);
                int v0 = glyphs.Version;
                Assert.AreEqual("kbm/space", glyphs.KeyFor(PlayerAction.Dodge));
                Assert.AreEqual("kbm/wasd", glyphs.KeyFor(InputActionNames.GameplayMap, InputActionNames.Move), "composites report their name");
                Assert.AreEqual("kbm/mouse_left", glyphs.KeyFor(PlayerAction.Light));
                tracker.Observe(ControlSchemeKind.Gamepad, GamepadFamily.Unknown);
                glyphs.OnSchemeChanged();
                Assert.Greater(glyphs.Version, v0);
                Assert.AreEqual("xbox/b", glyphs.KeyFor(PlayerAction.Dodge), "unknown pad family defaults to Xbox on Windows");
                Assert.AreEqual("xbox/left_stick", glyphs.KeyFor(InputActionNames.GameplayMap, InputActionNames.Move));
                glyphs.FamilyOverride = GlyphFamily.PlayStation;
                Assert.AreEqual("ps/circle", glyphs.KeyFor(PlayerAction.Dodge));
                Assert.AreEqual("ps/r1", glyphs.KeyFor(PlayerAction.Light));
                Assert.IsNotEmpty(glyphs.LabelFor(InputActionNames.GameplayMap, InputActionNames.Dodge));
                Assert.AreEqual(GlyphKeys.Unknown, glyphs.KeyFor("Nope", "Nothing"));
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void InGroup_EmptyMeansEverywhere()
        {
            Assert.IsTrue(GlyphProvider.InGroup("", "Gamepad"));
            Assert.IsTrue(GlyphProvider.InGroup(";", "Gamepad"));
            Assert.IsTrue(GlyphProvider.InGroup(";Gamepad", "Gamepad"));
            Assert.IsTrue(GlyphProvider.InGroup("Keyboard&Mouse;Gamepad", "Keyboard&Mouse"));
            Assert.IsFalse(GlyphProvider.InGroup(";Keyboard&Mouse", "Gamepad"));
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class ControlsSettingsTests
    {
        [Test]
        public void FromJson_MalformedYieldsDefaults_ClampApplies()
        {
            ControlsSettings s = ControlsSettings.FromJson("not json");
            Assert.AreEqual(0.125f, s.deadZoneMin, 1e-6f);
            Assert.AreEqual(0.925f, s.deadZoneMax, 1e-6f);
            Assert.IsFalse(s.guardToggle);
            ControlsSettings t = ControlsSettings.FromJson("{\"deadZoneMin\":0.9,\"deadZoneMax\":0.1,\"vibration\":7,\"glyphFamily\":42,\"stickResponseExponent\":0}");
            Assert.AreEqual(0.40f, t.deadZoneMin, 1e-6f);
            Assert.AreEqual(0.80f, t.deadZoneMax, 1e-6f);
            Assert.AreEqual(1f, t.vibration, 1e-6f);
            Assert.AreEqual(GlyphFamily.Auto, t.GlyphFamily);
            Assert.AreEqual(1f, t.stickResponseExponent, 1e-6f);
        }

        [Test]
        public void RoundTrip_ThroughStore()
        {
            MemoryBindingStore store = new MemoryBindingStore();
            ControlsSettings s = new ControlsSettings { guardToggle = true, hardLockHold = true, rumbleEnabled = false, vibration = 0.4f };
            s.GlyphFamily = GlyphFamily.Nintendo;
            s.Save(store);
            ControlsSettings l = ControlsSettings.Load(store);
            Assert.IsTrue(l.guardToggle); Assert.IsTrue(l.hardLockHold); Assert.IsFalse(l.rumbleEnabled);
            Assert.AreEqual(0.4f, l.vibration, 1e-6f);
            Assert.AreEqual(GlyphFamily.Nintendo, l.GlyphFamily);
            Assert.AreEqual(ControlsSettings.CurrentVersion, l.version);
        }
    }

    [TestFixture]
    [Category("F1")]
    [Category("Input")]
    public sealed class RumbleServiceTests
    {
        private sealed class FakeMotors : IRumbleOutput
        {
            public float Low, High; public int Sets, Stops;
            public void SetMotorSpeeds(float low, float high) { Low = low; High = high; Sets++; }
            public void Stop() { Low = 0f; High = 0f; Stops++; }
        }

        [Test]
        public void Request_StacksByMax_NotSum_AndExpires()
        {
            FakeMotors m = new FakeMotors();
            RumbleService r = new RumbleService(m);
            r.Request(new RumbleProfile(0.3f, 0.2f, 0.10f));
            r.Request(new RumbleProfile(0.2f, 0.5f, 0.05f));
            Assert.AreEqual(0.3f, m.Low, 1e-6f);
            Assert.AreEqual(0.5f, m.High, 1e-6f);
            Assert.AreEqual(0.10, r.SecondsRemaining, 1e-6);   // float-sourced; 0.1f != 0.1d at 1e-9
            r.Advance(0.06);
            Assert.IsTrue(r.IsActive);
            r.Advance(0.05);
            Assert.IsFalse(r.IsActive);
            Assert.AreEqual(1, m.Stops);
            Assert.AreEqual(0f, m.Low);
        }

        [Test]
        public void Disabled_AndIntensity_AndPause()
        {
            FakeMotors m = new FakeMotors();
            RumbleService r = new RumbleService(m);
            r.Intensity = 0.5f;
            r.Request(WeaponId.GraveMaul, RumbleEvent.HeavyHit); // 0.70/0.30 × 0.5
            Assert.AreEqual(0.35f, m.Low, 1e-6f);
            Assert.AreEqual(0.15f, m.High, 1e-6f);
            r.Enabled = false;
            Assert.AreEqual(0f, m.Low, "off switch stops the motors immediately");
            r.Request(WeaponId.VigilBlade, RumbleEvent.Break);
            Assert.IsFalse(r.IsActive, "disabled service ignores requests");
            r.Enabled = true;
            r.Pause();
            r.Request(WeaponId.VigilBlade, RumbleEvent.Break);
            Assert.IsFalse(r.IsActive, "paused service ignores requests");
            r.Resume();
            r.Request(WeaponId.VigilBlade, RumbleEvent.Break);
            Assert.IsTrue(r.IsActive);
        }

        [Test]
        public void Table_HasEveryWeaponAndEvent()
        {
            WeaponId[] weapons = { WeaponId.VigilBlade, WeaponId.GraveMaul, WeaponId.ThornGlaive };
            for (int w = 0; w < weapons.Length; w++)
                for (int e = 0; e <= (int)RumbleEvent.GuardBreak; e++)
                {
                    RumbleProfile p = RumbleTable.Get(weapons[w], (RumbleEvent)e);
                    Assert.IsFalse(p.IsSilent, weapons[w] + " " + (RumbleEvent)e);
                    Assert.LessOrEqual(p.Seconds, 0.3f);
                    Assert.LessOrEqual(p.Low, 1f); Assert.LessOrEqual(p.High, 1f);
                }
        }
    }
}
