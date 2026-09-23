// Bellwrought.Tests.PlayMode.Capture — Wave H (H6): the four instrument defects the contact gate was built on,
// each pinned so it cannot regress to the shape that produced GOALS.md's twice-un-ticked row.
//
//   1. The probe kept only the DEEPEST overlap per frame, so the maul's long haft crossing the wide body capsule beat
//      its compact head reaching the head capsule and a haft graze certified a head hit.
//   2. AnalysisWriter pinned the render contact tick BELOW the hitEvents block on the same frame, so a hit that landed
//      on the tick its contact first appeared recorded renderContactTick null — the honest zero-delta results were the
//      ones being discarded.
//   3. CONTACT_LATE was stamped from the SIMULATION's contact tick. On a boss run that is a constant 2-tick internal
//      lag on hits no probe could see, and it propagated as if it were evidence of late hit registration.
//   4. There was no boss-subject probe at all: RenderSocketProbe.Bind takes a PlayerController, so MASTER_PROMPT
//      §16.10's "visible-contact accuracy for Morrowfang" could not be scored.
//
// See Docs/WaveH/H6_INSTRUMENT.md and Docs/WaveH/AUDIT_contact_accuracy.md.
using System.Collections.Generic;
using Bellwrought.Capture;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("H6")]
    public sealed class ContactInstrumentTests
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

        // ---------------------------------------------------------------- 1. every overlap, not the deepest one

        /// <summary>
        /// The maul, in miniature. A long haft link lies deep inside a wide body capsule; a short head link barely
        /// touches a narrow head capsule half a metre further along. The old probe kept one pair per frame and the
        /// haft always won, so `head` damage was certified by a haft graze. Both pairs must survive.
        /// </summary>
        [Test]
        public void ContactSweep_RecordsEveryLinkHurtboxPairNotOnlyTheDeepestOne()
        {
            ContactLink[] links = new ContactLink[2];
            links[0] = Link(new Vector3(0f, 1.0f, 0.0f), new Vector3(0f, 1.0f, 1.0f), 0.08f, ContactBand.Haft);
            links[1] = Link(new Vector3(0f, 1.9f, 0.9f), new Vector3(0f, 1.9f, 1.05f), 0.22f, ContactBand.Head);
            TwoZoneTarget target = new TwoZoneTarget();
            ContactSample[] into = new ContactSample[ContactSweep.MaxContactsPerFrame];
            int dropped;
            int n = ContactSweep.Sweep(links, 2, target, 100L, 0f, into, out dropped);

            Assert.AreEqual(0, dropped, "nothing may be silently thrown away");
            Assert.GreaterOrEqual(n, 2, "both the haft/body pair and the head/head pair overlapped");
            bool haftOnBody = false, headOnHead = false;
            float haftDepth = 0f, headDepth = 0f;
            for (int i = 0; i < n; i++)
            {
                if (into[i].Band == ContactBand.Haft && into[i].Zone == HurtZone.Body) { haftOnBody = true; haftDepth = into[i].Depth; }
                if (into[i].Band == ContactBand.Head && into[i].Zone == HurtZone.Head) { headOnHead = true; headDepth = into[i].Depth; }
            }
            Assert.IsTrue(haftOnBody, "the haft/body overlap is recorded");
            Assert.IsTrue(headOnHead, "and so is the head/head overlap the old rule discarded");
            Assert.Less(haftDepth, headDepth, "the haft IS deeper — which is exactly why keeping only the deepest lied");
            int deepest = ContactSweep.Deepest(into, n);
            Assert.AreEqual(ContactBand.Haft, into[deepest].Band, "the legacy single-contact field still reports the deepest pair");
        }

        [Test]
        public void ContactSweep_NoOverlapRecordsNothing()
        {
            ContactLink[] links = new ContactLink[1];
            links[0] = Link(new Vector3(6f, 1f, 0f), new Vector3(6f, 1f, 1f), 0.05f, ContactBand.Blade);
            ContactSample[] into = new ContactSample[8];
            int dropped;
            Assert.AreEqual(0, ContactSweep.Sweep(links, 1, new TwoZoneTarget(), 1L, 0f, into, out dropped));
            Assert.AreEqual(0, dropped);
        }

        // ---------------------------------------------------------------- 2. pin before hitEvents

        /// <summary>
        /// Six of the twenty-eight hits in 2026-09-06_a0f45d1 recorded renderContactTick null, and in EVERY one the
        /// first contact tick equalled the outcome tick. Those were the honest zero-delta hits, and the measurement
        /// was throwing them away because the pin ran sixty lines below the hitEvents block on the same frame.
        /// </summary>
        [Test]
        public void AnalysisWriter_AContactOnTheOutcomeTickIsPinnedNotDiscarded()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            AttackInstanceId instance = new AttackInstanceId(7ul);
            bus.Publish(new AttackStarted(83L, Player, 1234, instance, 0f));
            bus.Publish(new HitLanded(96L, instance, Player, Effigy, 1234, 22f, 18f, HurtZone.Body, SurfaceFamily.Iron,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();

            // The contact and the outcome land on the same tick — the case that used to record null.
            writer.AppendFrame(ledger, 96L, clock, null, null, null, null, null, null, Touch(instance, inWindow: true));
            writer.Finalize(null, null);
            string json = writer.ToJson();

            StringAssert.Contains("\"renderContactTick\":96", json, "the contact for this tick is pinned before the hit is serialized");
            StringAssert.Contains("\"renderToOutcomeTicks\":0", json, "and its honest zero delta survives");
            StringAssert.Contains("\"renderContactInWindow\":true", json);
            Assert.IsFalse(json.Contains("\"renderContactTick\":null"), "no hit may report a null contact it actually had");
            ledger.Dispose();
        }

        [Test]
        public void AnalysisWriter_WritesEveryContactOfTheFrameAsAnArray()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            AnalysisWriter.RenderContact render = Touch(new AttackInstanceId(7ul), inWindow: true);
            writer.AppendFrame(ledger, 96L, clock, null, null, null, null, null, null, render);
            writer.Finalize(null, null);
            string json = writer.ToJson();

            StringAssert.Contains("\"contacts\":[", json, "the frame carries the whole overlap set, not one object");
            StringAssert.Contains("\"band\":\"haft\"", json, "including the pass-through band...");
            StringAssert.Contains("\"band\":\"head\"", json, "...and the band that can actually hurt");
            StringAssert.Contains("\"damagingBand\":", json, "each row says whether its band is one the attack hurts with");
            StringAssert.Contains("\"inActiveWindow\":true", json, "and the frame says where in the attack it sat");
            StringAssert.Contains("\"visibleContacts\":[", json, "one array per frame, one entry per swinging subject");
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- 3. the sim's own lag is not CONTACT_LATE

        /// <summary>
        /// 2026-09-21's Morrowfang capture reported CONTACT_LATE on all ten boss hits. Every one was the resolver's
        /// own 2-tick HitContact-to-outcome lag on a hit the probe could not see at all. That is not a visible-contact
        /// measurement and it must never be flagged as one.
        /// </summary>
        [Test]
        public void AnalysisWriter_TheSimsOwnContactLagIsReportedNotFlaggedAsContactLate()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(4321, "morrowfang.p1.bell_jaw_snap");
            AttackInstanceId instance = new AttackInstanceId(11ul);
            bus.Publish(new AttackStarted(1070L, Effigy, 4321, instance, 0f));
            bus.Publish(new HitContact(1076L, instance, Effigy, Player, new Vector3(0f, 1f, 1f), Vector3.back, SurfaceFamily.Cloth, ContactBand.Head, 0f));
            bus.Flush();
            writer.AppendFrame(ledger, 1076L, clock, null, null, null, null, null, null);
            ledger.EndTick(1076L);
            bus.Publish(new HitLanded(1078L, instance, Effigy, Player, 4321, 15f, 0f, HurtZone.Body, SurfaceFamily.Cloth,
                new Vector3(0f, 1f, 1f), Vector3.up, ReactionKind.None, InterruptClass.Medium, 0.05f, 0.14f));
            bus.Flush();
            writer.AppendFrame(ledger, 1078L, clock, null, null, null, null, null, null);
            writer.Finalize(null, null);

            Assert.AreEqual(0, writer.FlagCount("CONTACT_LATE"),
                "a 2-tick sim contact lag on an unmeasurable hit is not late hit registration");
            Assert.AreEqual(1, writer.SimContactLagHits, "but it is still reported, out loud, in the summary");
            StringAssert.Contains("\"simContactLagHits\":1", writer.ToJson());
            StringAssert.Contains("\"contactToOutcomeTicks\":2", writer.ToJson(), "the number itself is not hidden");
            ledger.Dispose();
        }

        /// <summary>A render contact inside the window that IS genuinely late still raises the flag.</summary>
        [Test]
        public void AnalysisWriter_AnInWindowRenderContactThatIsLateStillFlags()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            AttackInstanceId instance = new AttackInstanceId(7ul);
            writer.AppendFrame(ledger, 96L, clock, null, null, null, null, null, null, Touch(instance, inWindow: true));
            ledger.EndTick(96L);
            bus.Publish(new HitLanded(100L, instance, Player, Effigy, 1234, 22f, 18f, HurtZone.Body, SurfaceFamily.Iron,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();
            writer.AppendFrame(ledger, 100L, clock, null, null, null, null, null, null, Touch(instance, inWindow: true));
            writer.Finalize(null, null);
            Assert.AreEqual(1, writer.FlagCount("CONTACT_LATE"), "the weapon arrived at 96 and the damage landed at 100");
            ledger.Dispose();
        }

        /// <summary>A first contact in the WIND-UP raises nothing: that is the artefact, not a late hit.</summary>
        [Test]
        public void AnalysisWriter_APreWindowGrazeDoesNotRaiseContactLate()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Practice Effigy");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            AttackInstanceId instance = new AttackInstanceId(7ul);
            writer.AppendFrame(ledger, 83L, clock, null, null, null, null, null, null, Touch(instance, inWindow: false));
            ledger.EndTick(83L);
            bus.Publish(new HitLanded(96L, instance, Player, Effigy, 1234, 22f, 18f, HurtZone.Body, SurfaceFamily.Iron,
                new Vector3(0f, 1f, 1.2f), Vector3.back, ReactionKind.None, InterruptClass.Medium, 0.09f, 0.38f));
            bus.Flush();
            writer.AppendFrame(ledger, 96L, clock, null, null, null, null, null, null, Touch(instance, inWindow: true));
            writer.Finalize(null, null);
            Assert.AreEqual(0, writer.FlagCount("CONTACT_LATE"),
                "the 13-tick wind-up graze is what the shipped rule scored as a late hit on every vigil swing");
            StringAssert.Contains("\"renderContactInWindow\":false", writer.ToJson(),
                "and the document says out loud that the pinned tick is not a certification");
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- 4. the boss subject

        /// <summary>
        /// The quadruped equivalent of the weapon chain: Hit_&lt;Part&gt;_&lt;A|B|C&gt; deform bones, chained by consecutive
        /// letters. Without this there is no instrument for §16.10 at all.
        /// </summary>
        [Test]
        public void BossSocketProbe_ChainsTheRigsHitSockets()
        {
            GameObject root = new GameObject("MorrowfangVisual");
            _spawned.Add(root);
            Child(root.transform, "Hit_Jaw_A").transform.position = new Vector3(0f, 1.3f, 1.4f);
            Child(root.transform, "Hit_Jaw_B").transform.position = new Vector3(0f, 1.2f, 2.0f);
            Child(root.transform, "Hit_Chain_A").transform.position = new Vector3(0f, 0.2f, -1.0f);
            Child(root.transform, "Hit_Chain_B").transform.position = new Vector3(0f, 0.2f, -2.0f);
            Child(root.transform, "Hit_Chain_C").transform.position = new Vector3(0f, 0.2f, -3.0f);
            // FIX WAVE (H6). An UNCHAINED hit socket: Collar_A exists, Collar_B does not. The rig therefore carries six
            // Hit_* transforms but only three links, which is the whole point of counting the two separately - a rig
            // that lost one socket of a pair must read as "six sockets, three links", not as a smaller rig.
            Child(root.transform, "Hit_Collar_A").transform.position = new Vector3(0f, 0.9f, 0.6f);
            Child(root.transform, "Spine_01");

            BossSocketProbe probe = NewBossProbe();
            probe.BindVisualRoot(root.transform);
            Assert.IsTrue(probe.HasSockets, "three chained links is a measurable rig");
            Assert.AreEqual(6, probe.SocketCount, "every Hit_* transform is counted, chained or not; Spine_01 is not one");
            Assert.AreEqual(3, probe.LinkCount, "Jaw A->B, Chain A->B, Chain B->C; Collar_A has no partner and Spine_01 is not a hit socket");
            List<string> names = new List<string>();
            for (int i = 0; i < probe.LinkCount; i++) names.Add(probe.LinkName(i));
            CollectionAssert.Contains(names, "Jaw_AB");
            CollectionAssert.Contains(names, "Chain_AB");
            CollectionAssert.Contains(names, "Chain_BC");
            CollectionAssert.DoesNotContain(names, "Collar_AB", "a socket with no partner contributes no link and is not an error");
        }

        [Test]
        public void BossSocketProbe_ARigWithNoHitSocketsReportsNoneRatherThanGuessing()
        {
            GameObject root = new GameObject("PlaceholderVisual");
            _spawned.Add(root);
            Child(root.transform, "Spine_01");
            BossSocketProbe probe = NewBossProbe();
            probe.BindVisualRoot(root.transform);
            Assert.IsFalse(probe.HasSockets);
            Assert.AreEqual(0, probe.LinkCount);
            Assert.IsFalse(probe.ToRenderContact().HasSockets,
                "and the measurement carries that through, so the analyzer refuses instead of passing on silence");
        }

        [Test]
        public void BossSocketProbe_TrySplitParsesThePartAndTheLetter()
        {
            string part; char letter;
            Assert.IsTrue(BossSocketProbe.TrySplit("Hit_Paw_L_B", out part, out letter));
            Assert.AreEqual("Paw_L", part, "a part token may itself contain underscores");
            Assert.AreEqual('B', letter);
            Assert.IsTrue(BossSocketProbe.TrySplit("Hit_Jaw_A", out part, out letter));
            Assert.AreEqual("Jaw", part);
            Assert.IsFalse(BossSocketProbe.TrySplit("Weapon_R", out part, out letter), "the player's socket is not a boss hit socket");
            Assert.IsFalse(BossSocketProbe.TrySplit("Hit_Collar", out part, out letter), "no letter, no link");
            Assert.IsFalse(BossSocketProbe.TrySplit("Hit_A", out part, out letter), "no part, no link");
        }

        /// <summary>B8 parity: a boss whose mesh draws nothing must never report a drawn contact either.</summary>
        [Test]
        public void BossSocketProbe_ARigThatDrawsNothingReportsNotDrawn()
        {
            GameObject root = new GameObject("MorrowfangVisual");
            _spawned.Add(root);
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            Collider collider = body.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            Child(root.transform, "Hit_Jaw_A").transform.position = new Vector3(0f, 1.3f, 1.4f);
            Child(root.transform, "Hit_Jaw_B").transform.position = new Vector3(0f, 1.2f, 2.0f);

            BossSocketProbe probe = NewBossProbe();
            probe.BindVisualRoot(root.transform);
            probe.Measure(0L, 0f);
            Assert.IsTrue(probe.VisibilityMeasured, "the rig was located, so drawn-ness is a measured fact");
            Assert.AreEqual(1, probe.RendererCount);

            body.GetComponent<Renderer>().enabled = false;
            probe.Measure(1L, 0f);
            Assert.AreEqual(0, probe.RenderersEnabled, "a disabled renderer draws nothing");
            Assert.IsFalse(probe.RendererDrawn);
        }

        /// <summary>One frame, two subjects: the player's weapon and the boss's limb, each pinned against its own target.</summary>
        [Test]
        public void AnalysisWriter_OneFrameCarriesBothSubjectsAndPinsEachAgainstItsOwnTarget()
        {
            EventBus bus = new EventBus();
            EventLedger ledger = new EventLedger(bus, Player, Effigy, "Morrowfang");
            CombatClock clock = new CombatClock(1u);
            AnalysisWriter writer = NewWriter();
            writer.RegisterAttackName(1234, "vigil.light1");
            writer.RegisterAttackName(4321, "morrowfang.p1.bell_jaw_snap");
            AttackInstanceId playerSwing = new AttackInstanceId(7ul);
            AttackInstanceId bossSwing = new AttackInstanceId(11ul);

            AnalysisWriter.RenderContact fromPlayer = Touch(playerSwing, inWindow: true);
            AnalysisWriter.RenderContact fromBoss = Touch(bossSwing, inWindow: true);
            fromBoss.Subject = "Morrowfang";
            fromBoss.TargetId = Player;   // a boss swings AT the player; the scene target is the boss itself

            bus.Publish(new HitLanded(500L, bossSwing, Effigy, Player, 4321, 15f, 0f, HurtZone.Body, SurfaceFamily.Cloth,
                new Vector3(0f, 1f, 1f), Vector3.up, ReactionKind.None, InterruptClass.Medium, 0.05f, 0.14f));
            bus.Flush();
            writer.AppendFrame(ledger, 500L, clock, null, null, null, null, null, null, fromPlayer,
                new[] { fromBoss }, 1);
            writer.Finalize(null, null);
            string json = writer.ToJson();

            StringAssert.Contains("\"subject\":\"Morrowfang\"", json, "the boss's own measurement is in the document");
            StringAssert.Contains("\"renderContactTick\":500", json,
                "and the boss hit matched its own contact instead of reporting NO_RENDER_CONTACT for the whole run");
            Assert.AreEqual(0, writer.FlagCount("NO_RENDER_CONTACT"));
            ledger.Dispose();
        }

        // ---------------------------------------------------------------- helpers

        private static ContactLink Link(Vector3 a, Vector3 b, float radius, ContactBand band)
        {
            ContactLink link = default;
            link.Band = band;
            link.Valid = true;
            link.Now = new Capsule(a, b, radius);
            link.Prev = link.Now;
            return link;
        }

        /// <summary>A two-row render contact: a haft/body pair and a head/head pair, as the array now records them.</summary>
        private static AnalysisWriter.RenderContact Touch(AttackInstanceId instance, bool inWindow)
        {
            ContactSample[] samples = new ContactSample[2];
            samples[0] = new ContactSample
            {
                Link = 0, Band = ContactBand.Haft, Hurtbox = 0, Zone = HurtZone.Body, Surface = SurfaceFamily.Iron,
                Point = new Vector3(0f, 1f, 1f), Normal = Vector3.back, Depth = -0.21f, SubSample = 1f,
            };
            samples[1] = new ContactSample
            {
                Link = 1, Band = ContactBand.Head, Hurtbox = 1, Zone = HurtZone.Head, Surface = SurfaceFamily.Brass,
                Point = new Vector3(0f, 1.9f, 1f), Normal = Vector3.back, Depth = -0.04f, SubSample = 1f,
            };
            AnalysisWriter.RenderContact render = new AnalysisWriter.RenderContact(true, 3, true, instance, 1234,
                samples[0].Point, ContactBand.Haft, HurtZone.Body, SurfaceFamily.Iron, 0, 0, 1f,
                true, true, 1, 1, 1, true);
            render.Contacts = samples;
            render.ContactCount = 2;
            render.AttackLocalTick = inWindow ? 13 : 0;
            render.InActiveWindow = inWindow;
            render.ActiveWindowIndex = inWindow ? 0 : -1;
            render.ActiveWindowStartTick = inWindow ? 96L : -1L;
            render.ActiveWindowEndTick = inWindow ? 103L : -1L;
            render.DamagingBandMask = (1 << (int)ContactBand.Blade) | (1 << (int)ContactBand.Head);
            return render;
        }

        private BossSocketProbe NewBossProbe()
        {
            GameObject go = new GameObject("BossSocketProbe");
            _spawned.Add(go);
            return go.AddComponent<BossSocketProbe>();
        }

        private static AnalysisWriter NewWriter()
        {
            return new AnalysisWriter("git:0123456", "QACapture", "6000.3.21f1", "contact-instrument", 1u, 1920, 1080, Cameras, "High", "script", "2026-09-22T00:00:00Z");
        }

        private static GameObject Child(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        /// <summary>A target with a wide body capsule and a narrow head capsule half a metre above it.</summary>
        private sealed class TwoZoneTarget : ICombatant
        {
            public CombatantId Id => Effigy;
            public Team Team => Team.Boss;
            public bool IsDead => false;
            public Vector3 SimPosition => Vector3.zero;
            public float FacingYawDegrees => 0f;
            public Vector3 ChestPoint => new Vector3(0f, 1.2f, 0f);
            public bool IsInvulnerable(long tick) => false;
            public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => false;
            public int HurtboxCount => 2;

            public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
            {
                if (index == 0)
                {
                    capsule = new Capsule(new Vector3(0f, 0.5f, 1.0f), new Vector3(0f, 1.6f, 1.0f), 0.50f);
                    zone = HurtZone.Body;
                    surface = SurfaceFamily.Iron;
                    return;
                }
                capsule = new Capsule(new Vector3(0f, 1.75f, 1.0f), new Vector3(0f, 2.05f, 1.0f), 0.30f);
                zone = HurtZone.Head;
                surface = SurfaceFamily.Brass;
            }

            public void GetBodyVolume(long tick, out Capsule capsule)
            {
                capsule = new Capsule(new Vector3(0f, 0.5f, 1.0f), new Vector3(0f, 1.6f, 1.0f), 0.50f);
            }
        }
    }
}
