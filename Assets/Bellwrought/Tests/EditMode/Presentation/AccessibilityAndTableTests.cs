// Bellwrought.Tests.EditMode.Presentation — accessibility settings serialization/clamping and the change event, the
// glyph table defaults, and the Animator hash table (35 player states, 12 boss states).
using System;
using System.Collections.Generic;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class AccessibilitySettingsTests
    {
        [Test]
        public void Json_RoundTrips_AndGarbageYieldsDefaults()
        {
            AccessibilitySettings s = new AccessibilitySettings { uiScale = 1.3f, captionSize = 2, reducedFlash = true, captionsEnabled = true, colorVisionPreset = 2, cameraShakePercent = 40 };
            string json = s.ToJson();
            AccessibilitySettings back = AccessibilitySettings.FromJson(json);
            Assert.AreEqual(1.3f, back.uiScale, 1e-5f);
            Assert.AreEqual(2, back.captionSize);
            Assert.IsTrue(back.reducedFlash);
            Assert.IsTrue(back.captionsEnabled);
            Assert.AreEqual(2, back.colorVisionPreset);
            Assert.AreEqual(40, back.cameraShakePercent);
            Assert.AreEqual(AccessibilitySettings.CurrentVersion, back.version);

            AccessibilitySettings junk = AccessibilitySettings.FromJson("{ not json");
            Assert.AreEqual(1f, junk.uiScale);
            Assert.AreEqual(1, junk.captionSize);
            Assert.IsFalse(junk.reducedFlash);
            Assert.AreEqual(1f, AccessibilitySettings.FromJson("").uiScale);
            Assert.AreEqual(1f, AccessibilitySettings.FromJson(null).uiScale);
        }

        [Test]
        public void Clamp_KeepsEveryFieldInRange()
        {
            AccessibilitySettings s = new AccessibilitySettings { uiScale = 5f, captionSize = 9, cameraShakePercent = 150, vibrationPercent = -4, colorVisionPreset = 12, version = 0 };
            s.Clamp();
            Assert.AreEqual(AccessibilitySettings.MaxUiScale, s.uiScale);
            Assert.AreEqual(2, s.captionSize);
            Assert.AreEqual(100, s.cameraShakePercent);
            Assert.AreEqual(0, s.vibrationPercent);
            Assert.AreEqual(3, s.colorVisionPreset);
            Assert.AreEqual(AccessibilitySettings.CurrentVersion, s.version);
            s.uiScale = -1f; s.Clamp();
            Assert.AreEqual(AccessibilitySettings.MinUiScale, s.uiScale);
            s.uiScale = float.NaN; s.Clamp();
            Assert.AreEqual(AccessibilitySettings.MinUiScale, s.uiScale);
            Assert.AreEqual(24f, AccessibilitySettings.CaptionSizePx(0));
            Assert.AreEqual(32f, AccessibilitySettings.CaptionSizePx(1));
            Assert.AreEqual(40f, AccessibilitySettings.CaptionSizePx(2));
            Assert.AreEqual(40f, AccessibilitySettings.CaptionSizePx(99));
        }

        private sealed class MemoryStore : ISettingsStore
        {
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
            public int Writes;
            public bool TryRead(string key, out string json) { return Values.TryGetValue(key, out json); }
            public void Write(string key, string json) { Values[key] = json; Writes++; }
        }

        [Test]
        public void Service_RaisesChanged_PersistsThroughStore_AndClamps()
        {
            GameObject go = new GameObject("AccessibilityServiceTest");
            try
            {
                AccessibilityService svc = go.AddComponent<AccessibilityService>();
                int changed = 0;
                svc.Changed += s => changed++;
                MemoryStore store = new MemoryStore();
                store.Values[AccessibilityService.SettingsKey] = new AccessibilitySettings { uiScale = 1.2f, captionsEnabled = true }.ToJson();
                svc.AttachStore(store);
                Assert.AreEqual(1, changed, "Load raises Changed once");
                Assert.AreEqual(1.2f, svc.Current.uiScale, 1e-5f);
                Assert.IsTrue(svc.Current.captionsEnabled);
                svc.SetUiScale(9f);
                Assert.AreEqual(AccessibilitySettings.MaxUiScale, svc.Current.uiScale, "setters clamp");
                Assert.AreEqual(2, changed);
                Assert.AreEqual(1, store.Writes, "every commit persists");
                Assert.IsTrue(store.Values[AccessibilityService.SettingsKey].Contains("\"uiScale\":1.5"));
                svc.SetCaptions(true, true, 2);
                Assert.AreEqual(2, svc.Current.captionSize);
                Assert.IsTrue(svc.Current.captionAllBossCues);
                Assert.AreEqual(3, changed);
                svc.SetReducedFlash(true);
                Assert.IsTrue(svc.Current.reducedFlash);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class GlyphAndAnimTableTests
    {
        [Test]
        public void DefaultGlyphTable_CoversEveryActionInBothSchemes()
        {
            GlyphTable table = ScriptableObject.CreateInstance<GlyphTable>();
            try
            {
                table.SetEntries(GlyphTable.DefaultEntries());
                Array actions = Enum.GetValues(typeof(PlayerAction));
                Assert.AreEqual(actions.Length * 2, table.Count);
                foreach (PlayerAction a in actions)
                {
                    string g;
                    Assert.IsTrue(table.TryGetGlyph(GlyphTable.SchemeKeyboardMouse, a, out g), "KBM glyph for " + a);
                    Assert.IsFalse(string.IsNullOrEmpty(g));
                    Assert.IsTrue(table.TryGetGlyph(GlyphTable.SchemeGamepad, a, out g), "pad glyph for " + a);
                    Assert.IsFalse(string.IsNullOrEmpty(g));
                }
                string none;
                Assert.IsFalse(table.TryGetGlyph("Switch", PlayerAction.Light, out none));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(table);
            }
        }

        [Test]
        public void AnimHashes_MatchTheStateEnums_AndAreDistinct()
        {
            Assert.AreEqual(AnimHashes.PlayerStateCount, Enum.GetValues(typeof(PlayerState)).Length, "A3 §1.2's 35 player states, plus Knockdown (Wave F, F-6)");
            Assert.AreEqual(AnimHashes.PlayerStateCount, AnimHashes.PlayerStates.Length);
            Assert.AreEqual(12, AnimHashes.BossStates.Length, "§10.7: 12 boss states");
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < AnimHashes.PlayerStates.Length; i++) Assert.IsTrue(seen.Add(AnimHashes.PlayerStates[i]), "duplicate player hash at " + i);
            seen.Clear();
            for (int i = 0; i < AnimHashes.BossStates.Length; i++) Assert.IsTrue(seen.Add(AnimHashes.BossStates[i]), "duplicate boss hash at " + i);
            Assert.AreEqual(Animator.StringToHash("Light2"), AnimHashes.ForPlayerState(PlayerState.Light2));
            Assert.AreEqual(Animator.StringToHash("RiposteWindow"), AnimHashes.ForBossState(BossState.RiposteWindow));
            Assert.AreEqual(AnimHashes.PlayerStates[0], AnimHashes.ForPlayerState((PlayerState)200), "out-of-range falls back to Locomotion");
        }
    }
}
