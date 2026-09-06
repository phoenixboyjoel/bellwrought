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

        // ---------------------------------------------------------------- B8: sockets are not a mesh

        /// <summary>
        /// The defect the cycle-2 critic found: socket transforms stay correct while the weapon mesh is not drawn, and the
        /// probe happily "measured" a contact for a weapon nobody could see. A renderer that cannot draw — component
        /// disabled, GameObject inactive, scale collapsed, ShadowsOnly — must come back NOT DRAWN, never silently drawn.
        /// </summary>
        [Test]
        public void RenderSocketProbe_ARendererThatCannotDrawReportsNotDrawn()
        {
            GameObject root = new GameObject("PlayerVisual");
            _spawned.Add(root);
            GameObject hand = Child(root.transform, "Weapon_R");
            GameObject blade = Rig(hand.transform, "sk_vigil_blade");
            Renderer renderer = blade.GetComponent<Renderer>();
            RenderSocketProbe probe = NewProbe();
            probe.BindVisualRoot(root.transform);

            probe.Measure(0L, 0f);
            Assert.IsTrue(probe.VisibilityMeasured, "the rig was located, so drawn-ness is a measured fact and not unknown");
            Assert.AreEqual(1, probe.RendererCount, "the equipped rig's renderer was found");
            Assert.AreEqual(1, probe.RenderersEnabled, "nothing stops this renderer from drawing");

            renderer.enabled = false;
            probe.Measure(1L, 0f);
            Assert.IsTrue(probe.VisibilityMeasured);
            Assert.AreEqual(1, probe.RendererCount, "the renderer still exists...");
            Assert.AreEqual(0, probe.RenderersEnabled, "...but a disabled Renderer draws nothing");
            Assert.AreEqual(0, probe.RenderersDrawn);
            Assert.IsFalse(probe.RendererDrawn, "a disabled renderer must never report the weapon as drawn");

            renderer.enabled = true;
            blade.SetActive(false);
            probe.Measure(2L, 0f);
            Assert.IsFalse(probe.RendererDrawn, "an inactive GameObject draws nothing either");

            blade.SetActive(true);
            blade.transform.localScale = Vector3.zero;
            probe.Measure(3L, 0f);
            Assert.IsFalse(probe.RendererDrawn, "a collapsed lossyScale draws nothing a camera can resolve");

            blade.transform.localScale = Vector3.one;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            probe.Measure(4L, 0f);
            Assert.IsFalse(probe.RendererDrawn, "ShadowsOnly puts the weapon in the shadow pass and nowhere the eye looks");

            // And the invariant that keeps the count honest whatever the culling did this frame.
            Assert.LessOrEqual(probe.RenderersDrawn, probe.RenderersEnabled, "a renderer cannot be drawn without being able to draw");
            Assert.AreEqual(probe.RenderersDrawn > 0, probe.RendererDrawn);
        }

        /// <summary>
        /// No rendered weapon rig to look at is UNKNOWN, not "drawn". The writer then omits the fact entirely and
        /// Tools/analyze/contact_analyzer.py refuses to PASS, the same way it refuses simContact.
        /// </summary>
        [Test]
        public void RenderSocketProbe_WithNoWeaponRigDrawnNessIsUnknownNotTrue()
        {
            GameObject root = new GameObject("PlayerVisual");
            _spawned.Add(root);
            RenderSocketProbe probe = NewProbe();
            probe.BindVisualRoot(root.transform);
            probe.Measure(0L, 0f);
            Assert.IsFalse(probe.VisibilityMeasured, "nothing named Weapon_R below the visual root: the question was not answered");
            Assert.IsFalse(probe.RendererDrawn, "and an unanswered question is never answered 'drawn'");
            AnalysisWriter.RenderContact packed = probe.ToRenderContact();
            Assert.IsFalse(packed.VisibilityMeasured, "the measurement carries the unknown through to the writer");
            Assert.IsFalse(packed.RendererDrawn);
        }

        /// <summary>
        /// The per-camera fact, kept separate from RendererDrawn on purpose: Renderer.isVisible is true for ANY camera,
        /// the four review cameras included, so it cannot say the gameplay view saw the weapon. This one can.
        /// </summary>
        [Test]
        public void RenderSocketProbe_GameplayFrustumFactFollowsTheBoundCamera()
        {
            GameObject root = new GameObject("PlayerVisual");
            _spawned.Add(root);
            GameObject hand = Child(root.transform, "Weapon_R");
            GameObject blade = Rig(hand.transform, "sk_vigil_blade");
            blade.transform.position = new Vector3(0f, 1f, 3f);
            GameObject camGo = new GameObject("gameplay");
            _spawned.Add(camGo);
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.enabled = false; // the frustum is pure maths; the camera never has to render for this fact
            camGo.transform.position = new Vector3(0f, 1f, 0f);
            camGo.transform.rotation = Quaternion.identity; // looking down +Z, straight at the blade

            RenderSocketProbe probe = NewProbe();
            probe.BindVisualRoot(root.transform);
            probe.BindCamera(cam);
            probe.Measure(0L, 0f);
            Assert.AreEqual("gameplay", probe.VisibilityCameraName, "the report has to name the camera it used");
            Assert.IsTrue(probe.RendererInGameplayFrustum, "the weapon is in front of the gameplay camera");

            camGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // looking away
            probe.Measure(1L, 0f);
            Assert.IsFalse(probe.RendererInGameplayFrustum, "and out of frustum once the camera turns its back");
        }

        /// <summary>
        /// End to end through the document: a hit whose render contact landed on an undrawn frame is written as
        /// renderContactDrawn false, raises WEAPON_NOT_DRAWN and takes contactPass down with it. Before B8 this exact run
        /// produced "0 flags, contactPass true" — which is how three captures of an invisible weapon were signed off.
        /// </summary>
        [Test]
        public void AnalysisWriter_AContactOnAnUndrawnFrameFlagsWeaponNotDrawnAndFailsTheRun()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.SetWeapon("vigil_blade");
            writer.SetVisibilityCamera("gameplay");
            writer.RegisterAttackName(1234, "vigil.light1");
            AttackInstanceId instance = new AttackInstanceId(7ul);
            bus.Publish(new AttackStarted(80L, Player, 1234, instance, 0f));
            bus.Flush();

            // Sockets resolved, the swept weapon capsule overlapped the hurtbox — and nothing was being drawn there.
            AnalysisWriter.RenderContact undrawnTouch = new AnalysisWriter.RenderContact(true, 3, true, instance, 1234,
                new Vector3(0f, 1f, 1.2f), ContactBand.Blade, HurtZone.Body, SurfaceFamily.Iron, 1, 0, 1f,
                true, false, 1, 1, 0, false);
            writer.AppendFrame(ledger, 83L, clock, null, null, null, null, null, null, undrawnTouch);
            ledger.EndTick(83L);
            bus.Publish(new HitLanded(96L, instance, Player, Effigy, 1234, 22f, 18f, HurtZone.Body, SurfaceFamily.Iron,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();
            writer.AppendFrame(ledger, 96L, clock, null, null, null, null, null, null, undrawnTouch);
            writer.Finalize(null, null);

            Assert.AreEqual(2L, writer.VisibilityFrames, "both frames answered the drawn question");
            Assert.AreEqual(2L, writer.UndrawnFrames, "and both answered 'no'");
            string json = writer.ToJson();
            StringAssert.Contains("\"rendererDrawn\":false", json, "the per-frame fact is in the document, not only in a live flag");
            StringAssert.Contains("\"renderContactDrawn\":false", json, "and it is pinned onto the hit that claimed the contact");
            StringAssert.Contains("\"rendererVisibilityMeasured\":true", json);
            Assert.AreEqual(1, writer.FlagCount("WEAPON_NOT_DRAWN"), "one hit, one flag");
            Assert.IsFalse(writer.ContactPass, "and the run must not pass: " + writer.TotalFlags + " flag(s)");
            StringAssert.Contains("\"contactPass\":false", json);
            ledger.Dispose();
        }

        /// <summary>A drawn contact writes the same fields with the opposite answer and raises nothing.</summary>
        [Test]
        public void AnalysisWriter_ADrawnContactRecordsTheFactAndRaisesNoFlag()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            AttackInstanceId instance = new AttackInstanceId(7ul);
            bus.Publish(new AttackStarted(80L, Player, 1234, instance, 0f));
            bus.Flush();
            AnalysisWriter.RenderContact drawnTouch = new AnalysisWriter.RenderContact(true, 3, true, instance, 1234,
                new Vector3(0f, 1f, 1.2f), ContactBand.Blade, HurtZone.Body, SurfaceFamily.Iron, 1, 0, 1f,
                true, true, 1, 1, 1, true);
            writer.AppendFrame(ledger, 83L, clock, null, null, null, null, null, null, drawnTouch);
            ledger.EndTick(83L);
            bus.Publish(new HitLanded(84L, instance, Player, Effigy, 1234, 22f, 18f, HurtZone.Body, SurfaceFamily.Iron,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();
            writer.AppendFrame(ledger, 84L, clock, null, null, null, null, null, null, drawnTouch);
            writer.Finalize(null, null);
            string json = writer.ToJson();
            StringAssert.Contains("\"rendererDrawn\":true", json);
            StringAssert.Contains("\"renderContactDrawn\":true", json);
            Assert.AreEqual(0, writer.FlagCount("WEAPON_NOT_DRAWN"), "a weapon that was on screen raises nothing");
            Assert.AreEqual(0, writer.UndrawnFrames);
            ledger.Dispose();
        }

        /// <summary>An unmeasured drawn-check writes NO field at all, so the analyzer can tell "not drawn" from "never looked".</summary>
        [Test]
        public void AnalysisWriter_UnmeasuredVisibilityWritesNothingRatherThanADefault()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            AnalysisWriter.RenderContact unmeasured = new AnalysisWriter.RenderContact(true, 3, false, AttackInstanceId.None, 0,
                Vector3.zero, ContactBand.Blade, HurtZone.Body, SurfaceFamily.Flesh, -1, -1, 0f);
            writer.AppendFrame(ledger, 10L, clock, null, null, null, null, null, null, unmeasured);
            writer.Finalize(null, null);
            string json = writer.ToJson();
            Assert.IsFalse(json.Contains("\"rendererDrawn\""), "no claim is made about a fact that was never measured");
            StringAssert.Contains("\"rendererVisibilityMeasured\":false", json, "and the summary says so out loud");
            Assert.AreEqual(0L, writer.VisibilityFrames);
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- helpers

        private RenderSocketProbe NewProbe()
        {
            GameObject go = new GameObject("RenderSocketProbe");
            _spawned.Add(go);
            return go.AddComponent<RenderSocketProbe>();
        }

        /// <summary>An equipped weapon rig: a real renderer with real bounds, plus the wpn_* socket contract.</summary>
        private static GameObject Rig(Transform hand, string name)
        {
            GameObject rig = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rig.name = name;
            rig.transform.SetParent(hand, false);
            Collider collider = rig.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider); // a mesh is wanted, a physics body is not
            Child(rig.transform, "wpn_base").transform.localPosition = new Vector3(0f, 0f, 0.15f);
            Child(rig.transform, "wpn_mid").transform.localPosition = new Vector3(0f, 0f, 0.75f);
            Child(rig.transform, "wpn_tip").transform.localPosition = new Vector3(0f, 0f, 1.35f);
            return rig;
        }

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
