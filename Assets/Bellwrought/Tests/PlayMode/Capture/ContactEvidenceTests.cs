// Bellwrought.Tests.PlayMode.Capture — the three pieces of critic-cycle-1 defect 3 ("the contact gate is not a
// measurement"), each pinned so it cannot silently regress to the shape that let a build with no weapon mesh pass:
//   1. FrameDumper.FlipForSource — the ScreenCapture path and the camera-RenderTexture path always disagree, so one
//      global flip can never make all five cameras upright (proven from vigil_gameplay_f075 vs vigil_side_f075).
//   2. EventLedger.RefreshActiveShapes — the ledger reports the swept capsule for the CURRENT tick, not the pose the
//      window opened with (which used to be identical at ticks 73 and 75 and 1.30 m from the hurtbox it "hit").
//   3. AnalysisWriter — visibleContact is stamped renderSocket and the header says the run was measured only when the
//      rendered rig actually carried sockets; without them it degrades to simContact, which the analyzer refuses.
// Also covers WeaponSocketLocator resolving the wpn_* contract B2 attaches under Weapon_R.
using System.Collections.Generic;
using Bellwrought.Capture;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    public sealed class ContactEvidenceTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Effigy = new CombatantId(2);
        private static readonly string[] Cameras = { "gameplay", "side", "front34", "hitbox", "root" };

        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _spawned.Count; i++) if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            _spawned.Clear();
        }

        // ---------------------------------------------------------------- 1. per-source row order

        /// <summary>
        /// Proves the rule the 2026-09-05 capture violated: whatever the backend reports, the two capture paths need
        /// OPPOSITE flips. A single flag makes the gameplay view upright and every review camera upside down (or the
        /// reverse) — exactly what the critics found on side, front34, hitbox and root.
        /// </summary>
        [Test]
        public void FlipForSource_ScreenAndReviewPathsAlwaysDisagree()
        {
            Assert.AreNotEqual(FrameDumper.FlipForSource(true, true), FrameDumper.FlipForSource(false, true),
                "on a UV-starts-at-top backend (D3D12) the two readback paths must not share a flip");
            Assert.AreNotEqual(FrameDumper.FlipForSource(true, false), FrameDumper.FlipForSource(false, false),
                "and they must not share one on a UV-starts-at-bottom backend either");
            // The observed D3D12 case: gameplay was upright with flip = graphicsUVStartsAtTop (true), side was inverted.
            Assert.IsTrue(FrameDumper.FlipForSource(true, true), "gameplay/ScreenCapture on D3D12 needs the flip");
            Assert.IsFalse(FrameDumper.FlipForSource(false, true), "review cameras on D3D12 must not be flipped again");
        }

        // ---------------------------------------------------------------- 2. swept shapes

        /// <summary>
        /// The ledger's shape for a tick is the pair the detector swept (previous pose → current pose) and it MOVES from
        /// tick to tick. The old ledger returned the HitboxActivated pose, which never changed inside a window.
        /// </summary>
        [Test]
        public void RefreshActiveShapes_ReplacesTheWindowStartPoseWithThisTicksSweep()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            Capsule start = new Capsule(new Vector3(0f, 1f, 0.2f), new Vector3(0f, 1f, 0.9f), 0.09f);
            AttackInstanceId instance = new AttackInstanceId(7ul);
            bus.Publish(new HitboxActivated(70L, Player, 1234, instance, start));
            bus.Flush();
            Assert.AreEqual(1, ledger.ActiveHitboxes.Count, "the activation is still recorded as raw bookkeeping");
            Assert.AreEqual(0, ledger.SweptHitboxes.Count, "nothing is swept until a sampler runs");

            StubSampler sampler = new StubSampler();
            Capsule now = new Capsule(new Vector3(0.4f, 1f, 1.2f), new Vector3(0.9f, 1f, 1.5f), 0.09f);
            Capsule prev = new Capsule(new Vector3(0.2f, 1f, 0.9f), new Vector3(0.6f, 1f, 1.2f), 0.09f);
            sampler.Push(Player, 1234, instance, now, prev, ContactBand.Blade, 1, 5);
            Assert.AreEqual(1, ledger.RefreshActiveShapes(sampler.Sampler, 75L));
            Assert.AreEqual(75L, ledger.SweptTick);
            EventLedger.ActiveHitbox swept = ledger.SweptHitboxes[0];
            Assert.IsTrue(swept.Swept, "the shape is marked as measured");
            Assert.AreEqual(now.A, swept.Shape.A, "the current-tick pose, not the window's start pose");
            Assert.AreEqual(prev.A, swept.Previous.A, "and the previous tick's pose, so the pair is the swept volume");
            Assert.AreNotEqual(start.A, swept.Shape.A, "the activation pose must not survive into the tick's record");
            Assert.AreEqual(70L, swept.SinceTick, "activeWindowTick still counts from the window opening (75 - 5)");
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- 3. the analysis document

        /// <summary>
        /// With sockets on the rendered rig the header says renderSocket and the run counts as measured; with none it
        /// degrades to simContact, which is what Tools/analyze/contact_analyzer.py refuses to PASS.
        /// </summary>
        [Test]
        public void AnalysisWriter_ContactMethodFollowsWhetherTheRenderedRigWasMeasured()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter unmeasured = NewWriter();
            unmeasured.AppendFrame(ledger, 10L, clock, null, null, null, null, null, null);
            Assert.AreEqual("simContact", unmeasured.ContactMethod, "no probe = no measurement");
            Assert.AreEqual(0L, unmeasured.RenderSocketFrames);
            StringAssert.Contains("\"contactMethod\":\"simContact\"", unmeasured.ToJson());
            StringAssert.Contains("\"contactMeasured\":false", unmeasured.ToJson());

            AnalysisWriter measured = NewWriter();
            measured.RegisterAttackName(1234, "vigil.light1");
            AnalysisWriter.RenderContact miss = new AnalysisWriter.RenderContact(true, 3, false, AttackInstanceId.None, 0, Vector3.zero,
                ContactBand.Blade, HurtZone.Body, SurfaceFamily.Flesh, -1, -1, 0f);
            AnalysisWriter.RenderContact touch = new AnalysisWriter.RenderContact(true, 3, true, new AttackInstanceId(7ul), 1234,
                new Vector3(0f, 1f, 1.2f), ContactBand.Blade, HurtZone.Body, SurfaceFamily.Stone, 1, 0, 0.5f);
            measured.AppendFrame(ledger, 10L, clock, null, null, null, null, null, null, miss);
            measured.AppendFrame(ledger, 11L, clock, null, null, null, null, null, null, touch);
            Assert.AreEqual("renderSocket", measured.ContactMethod);
            Assert.AreEqual(2L, measured.RenderSocketFrames, "both frames had a rig to measure");
            Assert.AreEqual(1L, measured.RenderContactFrames, "one of them actually overlapped");
            Assert.AreEqual(3, measured.MaxSocketCount);
            string json = measured.ToJson();
            StringAssert.Contains("\"method\":\"renderSocket\"", json);
            StringAssert.Contains("\"attackId\":\"vigil.light1\"", json, "the analyzer looks the catalog row up by this id");
            StringAssert.Contains("\"contactMeasured\":true", json);
            ledger.Dispose();
        }

        /// <summary>A hit row carries the band, charge and zone multipliers the analyzer needs to recompute the catalog value.</summary>
        [Test]
        public void AnalysisWriter_HitRowsCarryTheFactsTheDamageChecksNeed()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.SetWeapon("maul");
            writer.RegisterAttackName(4321, "maul.heavy");
            AttackInstanceId instance = new AttackInstanceId(11ul);
            bus.Publish(new AttackStarted(360L, Player, 4321, instance, 0f));
            bus.Publish(new HitContact(365L, instance, Player, Effigy, new Vector3(0f, 1f, 1.2f), Vector3.back, SurfaceFamily.Stone, ContactBand.Haft, 0.5f));
            bus.Flush();
            writer.AppendFrame(ledger, 365L, clock, null, null, null, null, null, null);
            ledger.EndTick(365L);
            bus.Publish(new HitLanded(366L, instance, Player, Effigy, 4321, 0f, 0f, HurtZone.Body, SurfaceFamily.Stone,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();
            writer.AppendFrame(ledger, 366L, clock, null, null, null, null, null, null);
            string json = writer.ToJson();
            StringAssert.Contains("\"attackId\":\"maul.heavy\"", json);
            StringAssert.Contains("\"weapon\":\"maul\"", json);
            StringAssert.Contains("\"band\":\"haft\"", json, "the band the contact resolved on decides the catalog multiplier");
            StringAssert.Contains("\"healthDamage\":0", json);
            StringAssert.Contains("\"zoneHealthMultiplier\":", json);
            StringAssert.Contains("\"targetInRecovery\":", json);
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- WeaponSocketLocator contract

        /// <summary>
        /// The transform-name contract B2's weapon attach has to satisfy: wpn_base / wpn_mid / wpn_tip (/ wpn_hook) under
        /// a Weapon_R socket somewhere below the rendered player root, re-resolved when the weapon child set changes.
        /// </summary>
        [Test]
        public void WeaponSocketLocator_ResolvesTheWpnContractAndReResolvesOnEquip()
        {
            GameObject root = new GameObject("PlayerVisual");
            _spawned.Add(root);
            GameObject hand = Child(root.transform, "Weapon_R");
            WeaponSocketLocator locator = new WeaponSocketLocator();
            locator.Bind(root.transform);
            Assert.AreEqual(0, locator.SocketCount, "an empty hand resolves nothing");
            Assert.IsFalse(locator.HasSockets);

            GameObject blade = Child(hand.transform, "sk_vigil_blade");
            Child(blade.transform, "wpn_base").transform.position = new Vector3(0f, 1f, 0.15f);
            Child(blade.transform, "wpn_mid").transform.position = new Vector3(0f, 1f, 0.75f);
            Child(blade.transform, "wpn_tip").transform.position = new Vector3(0f, 1f, 1.35f);
            locator.Refresh();
            Assert.AreEqual(3, locator.SocketCount, "a three-socket weapon resolves base/mid/tip");
            Assert.IsTrue(locator.HasSockets);
            Vector3 tip;
            Assert.IsTrue(locator.TryGet(WeaponSocketLocator.Tip, out tip));
            Assert.AreEqual(1.35f, tip.z, 1e-4f);
            Vector3 hook;
            Assert.IsFalse(locator.TryGet(WeaponSocketLocator.Hook, out hook), "no hook on a blade");

            Object.DestroyImmediate(blade);
            GameObject glaive = Child(hand.transform, "sk_thorn_glaive");
            Child(glaive.transform, "wpn_base").transform.position = new Vector3(0f, 1f, 0.2f);
            Child(glaive.transform, "wpn_mid").transform.position = new Vector3(0f, 1f, 1.2f);
            Child(glaive.transform, "wpn_tip").transform.position = new Vector3(0f, 1f, 2.25f);
            Child(glaive.transform, "wpn_hook").transform.position = new Vector3(0.1f, 1f, 2.0f);
            locator.Refresh();
            Assert.AreEqual(4, locator.SocketCount, "the equip swap re-resolves; the glaive adds the hook");
            Assert.IsTrue(locator.TryGet(WeaponSocketLocator.Hook, out hook));
        }

        // ---------------------------------------------------------------- helpers

        private static AnalysisWriter NewWriter()
        {
            return new AnalysisWriter("git:0123456", "QACapture", "6000.3.21f1", "contact-evidence", 1u, 1920, 1080, Cameras, "High", "script", "2026-09-06T00:00:00Z");
        }

        private static GameObject Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>Feeds TrackSampler-shaped rows into the ledger without needing a live combatant.</summary>
        private sealed class StubSampler
        {
            public readonly TrackSampler Sampler = new TrackSampler();

            public void Push(CombatantId owner, int attackIdHash, AttackInstanceId instance, Capsule now, Capsule prev, ContactBand band, int link, int windowTick)
            {
                Sampler.PushForTest(new TrackSampler.Shape
                {
                    Owner = owner, AttackIdHash = attackIdHash, Instance = instance, Now = now, Prev = prev,
                    Band = band, Link = link, Window = 0, ActiveWindowTick = windowTick, Boss = false,
                });
            }
        }
    }
}
