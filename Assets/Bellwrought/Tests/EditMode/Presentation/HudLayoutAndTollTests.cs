// Bellwrought.Tests.EditMode.Presentation — critic-cycle-1 defects 4 and 8, pinned:
//   * the two health bars are ≥ 24 px apart and no longer share an x range (they read as one 1314 px bar before);
//   * the Break bar hangs under the TARGET bar, not on the player's stamina row;
//   * the Toll ring's authored geometry is a real annulus with notches at the quarters, and a Toll of 0/25/50/75/100
//     maps to a distinct ring state and threshold;
//   * a scenario that SEEDS pools (PlayerResources.SetPools publishes nothing) is visible on the HUD the moment it binds
//     — the run the critics reviewed showed toll 0 for 1316 ticks while the player actually held 100;
//   * the hard-lock marker follows the LockChanged event and nothing polls the camera for it;
//   * the riposte window is HUD state for the whole punish window, not for the frames the burst particles live.
// Critic-cycle-2 defect 5 and D-015 typography (B10), pinned:
//   * the target name and the punish-window announcement are on separate anchors with real clearance between them —
//     they used to share the row 116 px from the top and were drawn through each other for the whole Break window;
//   * the HUD's text is bound to the two licensed faces (Alegreya SC display, Inter body), not to TMP's LiberationSans
//     default, and each of those font assets really is that family with the HUD's character set baked into one atlas.
using Bellwrought.Core;
using Bellwrought.Presentation;
using Bellwrought.Presentation.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Tests.EditMode.Presentation
{
    [TestFixture]
    [Category("F1")]
    public sealed class HudLayoutAndTollTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Effigy = new CombatantId(2);

        private sealed class Pools : IPlayerPoolsView
        {
            public float Health { get; set; }
            public float MaxHealth { get; set; }
            public float Stamina { get; set; }
            public float MaxStamina { get; set; }
            public float Toll { get; set; }
            public float MaxToll { get; set; }
            public int Phials { get; set; }
            public int Revision { get; set; }
        }

        // ---------------------------------------------------------------- layout

        [Test]
        public void HealthRowsAreSeparatedVerticallyAndHorizontally()
        {
            float playerTop = HudPrefabGenerator.SafeMargin;
            float playerBottom = playerTop + HudPrefabGenerator.PlayerBarHeight;
            float targetTop = HudPrefabGenerator.TargetBarTop;
            float gap = targetTop - playerBottom;
            Assert.GreaterOrEqual(gap, HudPrefabGenerator.MinHealthRowGap,
                "the player bar ended at 110 and the target bar began at 96: they fused into one bone strip");
            // x ranges at 1920 wide: player runs from the safe margin, the target bar is centred.
            float playerRight = HudPrefabGenerator.SafeMargin + HudPrefabGenerator.PlayerBarWidth;
            float targetLeft = 960f - HudPrefabGenerator.TargetBarWidth * 0.5f;
            Assert.Less(playerRight, targetLeft, "the two bars must not overlap horizontally either (they overlapped by 6 px)");
        }

        [Test]
        public void BreakBarHangsUnderTheTargetBarNotOnTheStaminaRow()
        {
            float staminaTop = HudPrefabGenerator.SafeMargin + HudPrefabGenerator.StaminaOffset;
            float staminaBottom = staminaTop + HudPrefabGenerator.StaminaBarHeight;
            float breakTop = HudPrefabGenerator.TargetBarTop + HudPrefabGenerator.BreakBarOffset;
            Assert.Greater(breakTop, staminaBottom, "the Break bar sat on rows 118-124, inside the stamina row 116-125");
            Assert.GreaterOrEqual(breakTop, HudPrefabGenerator.TargetBarTop + HudPrefabGenerator.TargetBarHeight,
                "and it belongs to the target, so it sits below the target bar");
        }

        [Test]
        public void TollRingIsAnAnnulusWithNotchesAtTheQuarters()
        {
            // The ring geometry: inside the hole is empty, the band is solid, outside is empty. A square with a radial
            // fill (what shipped) would report solid at the centre and at the corners.
            float inner = HudPrefabGenerator.TollRingInner;
            Assert.Greater(inner, 0f, "a filled disc is not a ring");
            Assert.Less(inner, 1f);
            Assert.IsFalse(InRing(0.5f, 0.5f, inner), "the middle of the ring is a hole (the Toll value is drawn there)");
            Assert.IsTrue(InRing(0.5f, 0.5f + (1f + inner) * 0.25f, inner), "the band itself is solid");
            Assert.IsFalse(InRing(0.02f, 0.02f, inner), "the corners are empty — the old square filled them");
            Assert.AreEqual(1, HudSpriteFactory.TollNotch.Length, "the notch is one authored wedge, not a rectangle");
            Assert.AreEqual(4, HudSpriteFactory.TollNotch[0].Length, "and it tapers: four points, not an axis-aligned box");
        }

        [Test]
        public void AuthoredIconsAreDistinctSilhouettes()
        {
            Vector2[][][] icons =
            {
                HudSpriteFactory.VigilBlade, HudSpriteFactory.GraveMaul, HudSpriteFactory.ThornGlaive,
                HudSpriteFactory.Phial, HudSpriteFactory.ArtGlyph, HudSpriteFactory.GuardBreak, HudSpriteFactory.LockMarker,
            };
            for (int i = 0; i < icons.Length; i++)
            {
                Assert.Greater(icons[i].Length, 0, "icon " + i + " has no shapes: it would rasterise to nothing");
                for (int p = 0; p < icons[i].Length; p++)
                    Assert.GreaterOrEqual(icons[i][p].Length, 3, "icon " + i + " part " + p + " is not a polygon");
            }
            // Coverage at the top-centre separates the three weapons: the maul is a wide head, the blade a narrow point,
            // the glaive a crescent offset to one side. A square would be solid everywhere for all three.
            Assert.IsTrue(Covers(HudSpriteFactory.GraveMaul, 0.20f, 0.80f), "the maul head is wide at the top");
            Assert.IsFalse(Covers(HudSpriteFactory.VigilBlade, 0.20f, 0.80f), "the blade is not");
            Assert.IsTrue(Covers(HudSpriteFactory.ThornGlaive, 0.22f, 0.66f), "the glaive's back hook reaches left of the shaft");
            Assert.IsFalse(Covers(HudSpriteFactory.VigilBlade, 0.22f, 0.66f));
        }

        [Test]
        public void TargetNameAndPunishLabelAreOnSeparateRows()
        {
            float nameTop = HudPrefabGenerator.TargetNameTop;
            float nameBottom = nameTop + HudPrefabGenerator.TargetNameHeight;
            float punishTop = HudPrefabGenerator.RiposteTop;
            Assert.Greater(punishTop, nameBottom,
                "the boss name and the RIPOSTE announcement were drawn at the same anchor (both centred on row 116)");
            Assert.GreaterOrEqual(punishTop - nameBottom, HudPrefabGenerator.MinLabelRowGap,
                "and they need real clearance, not one pixel of it");
            // It also has to clear the Break bar it announces, or the two run together the way the health bars did.
            float breakBottom = HudPrefabGenerator.TargetBarTop + HudPrefabGenerator.BreakBarOffset + HudPrefabGenerator.BreakBarHeight;
            Assert.GreaterOrEqual(punishTop - breakBottom, HudPrefabGenerator.MinLabelRowGap,
                "the punish label hangs below the Break bar with the same clearance");
        }

        // ---------------------------------------------------------------- typography (D-015)

        [Test]
        public void GeneratedFontAssetsAreTheLicensedFamiliesNotTheTmpDefault()
        {
            AssertFace(FontAssetGenerator.BodyFontAssetPath, FontAssetGenerator.BodyFamilyName);
            AssertFace(FontAssetGenerator.DisplayFontAssetPath, FontAssetGenerator.DisplayFamilyName);
        }

        [Test]
        public void EveryFontShipsItsOpenFontLicenceBesideIt()
        {
            // The OFL only permits bundling "provided that each copy contains the above copyright notice and this
            // license". A face without its licence file next to it is a licensing defect, not a cosmetic one.
            foreach (string licence in new[] { FontAssetGenerator.DisplayLicensePath, FontAssetGenerator.BodyLicensePath })
            {
                TextAsset text = AssetDatabase.LoadAssetAtPath<TextAsset>(licence);
                Assert.IsNotNull(text, licence + " is missing; the OFL requires the licence to travel with the font");
                StringAssert.Contains("SIL OPEN FONT LICENSE", text.text.ToUpperInvariant(), licence + " is not an OFL text");
                StringAssert.Contains("Copyright", text.text, licence + " has lost its copyright line");
            }
            foreach (string source in new[] { FontAssetGenerator.DisplaySourcePath, FontAssetGenerator.BodySourcePath })
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Font>(source), source + " is missing");
        }

        [Test]
        public void HudTextUsesTheDisplayFaceForNamesAndTheBodyFaceForEverythingElse()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabGenerator.PrefabPath);
            Assert.IsNotNull(prefab, HudPrefabGenerator.PrefabPath + " is missing; run regenerate_unity_content.ps1");
            TMP_FontAsset display = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetGenerator.DisplayFontAssetPath);
            TMP_FontAsset body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetGenerator.BodyFontAssetPath);
            Assert.IsNotNull(display);
            Assert.IsNotNull(body);

            TextMeshProUGUI[] texts = prefab.GetComponentsInChildren<TextMeshProUGUI>(true);
            Assert.Greater(texts.Length, 0, "the HUD prefab has no TextMeshPro surfaces: it fell back to legacy Text");
            int names = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                TextMeshProUGUI t = texts[i];
                Assert.IsNotNull(t.font, t.name + " has no font asset");
                Assert.AreNotEqual(FontAssetGenerator.TmpDefaultFamilyName, t.font.faceInfo.familyName,
                    t.name + " is still bound to TMP's default face instead of a D-015 family");
                if (t.name == "TargetName")
                {
                    names++;
                    Assert.AreSame(display, t.font, "the target/boss name is display text: it is set in " + FontAssetGenerator.DisplayFamilyName);
                }
                else
                {
                    Assert.AreSame(body, t.font, t.name + " is read, not proclaimed: it is set in " + FontAssetGenerator.BodyFamilyName);
                }
            }
            Assert.AreEqual(1, names, "the target name must be drawn exactly once — two labels at one anchor is the cycle-2 defect");
        }

        [Test]
        public void TargetNameAndRiposteLabelOccupyDifferentRowsInTheBuiltPrefab()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefabGenerator.PrefabPath);
            Assert.IsNotNull(prefab, HudPrefabGenerator.PrefabPath + " is missing; run regenerate_unity_content.ps1");
            RectTransform name = FindRect(prefab.transform, "TargetName");
            RectTransform riposte = FindRect(prefab.transform, "RiposteLabel");
            Assert.IsNotNull(name, "TargetName is missing from the HUD prefab");
            Assert.IsNotNull(riposte, "RiposteLabel is missing from the HUD prefab");
            // Measured off the serialized prefab, not off the constants: this is what actually got built.
            float nameTop = TopFromCanvas(name);
            float nameBottom = nameTop + name.sizeDelta.y;
            float riposteTop = TopFromCanvas(riposte);
            Assert.AreNotEqual(nameTop, riposteTop, "both labels were anchored to the same row and drawn through each other");
            Assert.GreaterOrEqual(riposteTop - nameBottom, HudPrefabGenerator.MinLabelRowGap,
                "the punish announcement sits " + (riposteTop - nameBottom) + " px below the name; it needs " +
                HudPrefabGenerator.MinLabelRowGap);
        }

        // ---------------------------------------------------------------- Toll / lock / riposte behaviour

        [Test]
        public void SeededPoolsShowOnTheRingAtBindWithoutAnEvent()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            Assert.AreEqual(0f, model.Toll01, "an event-only HUD starts empty — this is the state the critics filmed");
            Pools pools = new Pools { Health = 100f, MaxHealth = 100f, Stamina = 100f, MaxStamina = 100f, Toll = 100f, MaxToll = 100f, Phials = 3, Revision = 1 };
            Assert.IsTrue(model.SamplePools(pools));
            Assert.AreEqual(1f, model.Toll01, 1e-4f, "the seeded Toll is on the ring immediately");
            Assert.AreEqual(100, model.TollThreshold);
            Assert.IsTrue(model.ArtReady, "and the Art glyph is honest about being affordable");

            // A later scenario reset bumps Revision; RefreshPools is a one-int compare until it moves.
            Assert.IsFalse(model.RefreshPools(pools), "no revision change = no work");
            pools.Toll = 0f;
            pools.Revision = 2;
            Assert.IsTrue(model.RefreshPools(pools));
            Assert.AreEqual(0f, model.Toll01, 1e-4f);
            Assert.IsFalse(model.ArtReady);
            model.Dispose();
        }

        [Test]
        public void TollThresholdsAreDistinctAtEveryQuarter()
        {
            Assert.AreEqual(0, HudModel.ThresholdOf(0f));
            Assert.AreEqual(0, HudModel.ThresholdOf(0.24f));
            Assert.AreEqual(25, HudModel.ThresholdOf(0.25f));
            Assert.AreEqual(50, HudModel.ThresholdOf(0.50f));
            Assert.AreEqual(75, HudModel.ThresholdOf(0.75f));
            Assert.AreEqual(75, HudModel.ThresholdOf(0.99f));
            Assert.AreEqual(100, HudModel.ThresholdOf(1f));
        }

        [Test]
        public void HardLockMarkerFollowsTheLockEvent()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            Assert.IsFalse(model.HardLocked);
            bus.Publish(new LockChanged(1137L, Effigy, true, LockChangeReason.Toggle));
            bus.Flush();
            Assert.IsTrue(model.HardLocked, "the marker is driven by the event, never by asking the camera");
            Assert.AreEqual(Effigy, model.LockedTarget);
            bus.Publish(new LockChanged(1200L, Effigy, false, LockChangeReason.Toggle));
            bus.Flush();
            Assert.IsFalse(model.HardLocked);
            Assert.IsTrue(model.LockedTarget.IsNone);
            model.Dispose();
        }

        [Test]
        public void RiposteWindowIsHudStateForItsWholeLength()
        {
            EventBus bus = new EventBus();
            HudModel model = new HudModel(bus, Player, Effigy, "Practice Effigy");
            model.SetTarget(Effigy, "Practice Effigy", 400f, 255f);
            bus.Publish(new BreakOccurred(512L, Effigy, 2.4f, new AttackInstanceId(9ul)));
            bus.Flush();
            Assert.IsTrue(model.RiposteOpen);
            Assert.AreEqual(144, model.RiposteWindowTicks, "2.4 s at 60 Hz");
            Assert.AreEqual(144, model.RiposteTicksRemaining(512L));
            Assert.AreEqual(1f, model.Riposte01(512L), 1e-4f);
            Assert.AreEqual(0.5f, model.Riposte01(584L), 0.02f, "half way through the window");
            // The old HUD lost the Break ring at tick 549, the tick the window OPENED.
            Assert.Greater(model.RiposteTicksRemaining(549L), 0, "still open 37 ticks in");
            Assert.AreEqual(0, model.RiposteTicksRemaining(656L), "and closed when it runs out");
            bus.Publish(new BreakEnded(656L, Effigy, 2.4f));
            bus.Flush();
            Assert.IsFalse(model.RiposteOpen);
            model.Dispose();
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>One generated font asset really is the family it claims, baked, in one atlas, covering the HUD's set.</summary>
        private static void AssertFace(string assetPath, string expectedFamily)
        {
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            Assert.IsNotNull(asset, assetPath + " is missing; run the FontAssets content generator");
            Assert.AreEqual(expectedFamily, asset.faceInfo.familyName, assetPath + " is not " + expectedFamily);
            Assert.AreNotEqual(FontAssetGenerator.TmpDefaultFamilyName, asset.faceInfo.familyName,
                "this is TMP's bundled default face, not the licensed one the direction chose");
            Assert.AreEqual(AtlasPopulationMode.Static, asset.atlasPopulationMode,
                "a shipped face is baked: no source font at runtime and no glyph rasterised during play");
            Assert.IsNotNull(asset.atlasTextures);
            Assert.AreEqual(1, asset.atlasTextures.Length, "the whole character set belongs in one atlas texture");
            uint[] wanted = FontAssetGenerator.CharacterSet();
            Assert.AreEqual(wanted.Length, asset.characterTable.Count,
                "the atlas holds " + asset.characterTable.Count + " of the " + wanted.Length + " characters the HUD can draw");
            // Spot-check the two ends and one Latin-1 accent: a table of the right size but the wrong contents still fails.
            foreach (uint c in new uint[] { 0x0020, 0x0041, 0x0039, 0x00C9, 0x2014, 0x2192, 0x25C6 })
                Assert.IsTrue(asset.HasCharacter((int)c), assetPath + " has no glyph for U+" + c.ToString("X4"));
        }

        private static RectTransform FindRect(Transform root, string name)
        {
            if (root.name == name) return root as RectTransform;
            for (int i = 0; i < root.childCount; i++)
            {
                RectTransform hit = FindRect(root.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// <summary>
        /// Pixels from the canvas top to a rect's top edge, for the top-anchored branch of the HUD (every rect there is
        /// point-anchored at y = 1). Read off the serialized prefab so the assertion covers what was actually built,
        /// without needing a canvas layout pass in an EditMode test.
        /// </summary>
        private static float TopFromCanvas(RectTransform rect)
        {
            float top = 0f;
            RectTransform current = rect;
            while (current != null && current.parent != null)
            {
                Assert.AreEqual(1f, current.anchorMin.y, 1e-4f, current.name + " is not anchored to the top edge");
                Assert.AreEqual(1f, current.anchorMax.y, 1e-4f, current.name + " is not anchored to the top edge");
                // anchoredPosition is the pivot relative to the parent's top; the top edge is above the pivot by
                // (1 - pivot.y) of the rect's height.
                top += -current.anchoredPosition.y - (1f - current.pivot.y) * current.sizeDelta.y;
                current = current.parent as RectTransform;
            }
            return top;
        }

        private static bool InRing(float u, float v, float inner)
        {
            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            return r <= 1f && r >= inner;
        }

        private static bool Covers(Vector2[][] shapes, float u, float v)
        {
            for (int i = 0; i < shapes.Length; i++) if (HudSpriteFactory.Inside(shapes[i], u, v)) return true;
            return false;
        }
    }
}
