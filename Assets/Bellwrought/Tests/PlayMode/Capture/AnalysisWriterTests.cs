// Bellwrought.Tests.PlayMode.Capture — the contact-analysis document the runner writes must match what Tools/analyze/
// contact_analyzer.py validates ("bellwrought.contact-analysis/1": header keys and types, tickHz 60, strictly increasing
// ticks, hitEvents with attackInstanceId + target, visibleContact.detected, summary.contactPass + integer flags).
// The events come from a real Core EventBus through the EventLedger; the JSON is checked structurally with MiniJson and a
// sample is written under Logs/tests so root can run the Python analyzer on it (expected: exit 10, DOUBLE_HIT=1).
using System.Collections.Generic;
using System.IO;
using Bellwrought.Capture;
using Bellwrought.Core;
using Bellwrought.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    public sealed class AnalysisWriterTests
    {
        private static readonly CombatantId Player = new CombatantId(1);
        private static readonly CombatantId Effigy = new CombatantId(2);
        private static readonly string[] Cameras = { "gameplay", "side", "front34", "hitbox", "root" };

        private sealed class Run
        {
            public EventBus Bus;
            public EventLedger Ledger;
            public CombatClock Clock;
            public AnalysisWriter Writer;
            public ScenarioInvariant[] Invariants;
            public InvariantContext Ctx;

            public Run()
            {
                Bus = new EventBus();
                Ledger = new EventLedger(Bus, Player, Effigy, "Practice Effigy");
                Clock = new CombatClock(1u);
                Writer = new AnalysisWriter("git:0123456", "QACapture", "6000.3.21f1", "player-vigil-full-kit", 1u, 1920, 1080, Cameras, "High", "script", "2026-09-05T00:00:00Z");
                Invariants = ScenarioInvariant.CreateAll(ScenarioCatalog.CommonInvariants, null);
                Ctx = new InvariantContext { Ledger = Ledger };
                for (int i = 0; i < Invariants.Length; i++) Invariants[i].Begin(Ctx);
            }

            public void Tick(long t, PresentationCueLog audio = null, PresentationCueLog vfx = null)
            {
                Bus.Flush();
                Ctx.Tick = t;
                for (int i = 0; i < Invariants.Length; i++) Invariants[i].Check(Ctx);
                Writer.AppendFrame(Ledger, t, Clock, null, null, null, Invariants, audio, vfx);
                Ledger.EndTick(t);
            }

            public void Dispose()
            {
                Ledger.Dispose();
                Bus.Dispose();
            }
        }

        private static string FlagSummary(AnalysisWriter w)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < AnalysisWriter.KnownFlags.Length; i++)
            {
                int n = w.FlagCount(AnalysisWriter.KnownFlags[i]);
                if (n > 0) sb.Append(AnalysisWriter.KnownFlags[i]).Append('=').Append(n).Append(' ');
            }
            return sb.ToString();
        }

        /// <summary>Logs/tests under the project in Unity; a temp folder when the pure test runs on plain .NET (Application.dataPath is native).</summary>
        private static string SampleDir()
        {
            try { return Path.Combine(Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs"), "tests"); }
            catch (System.Exception) { return Path.Combine(Path.GetTempPath(), "bellwrought-tests"); }
        }

        private static HitContact Contact(long tick, AttackInstanceId inst)
        {
            return new HitContact(tick, inst, Player, Effigy, new Vector3(0f, 1.1f, 1.2f), Vector3.back, SurfaceFamily.Iron, ContactBand.Blade, 0.4f);
        }

        private static HitLanded Landed(long tick, AttackInstanceId inst)
        {
            return new HitLanded(tick, inst, Player, Effigy, 12345, 12f, 8f, HurtZone.Body, SurfaceFamily.Iron, new Vector3(0f, 1.1f, 1.2f), Vector3.back, ReactionKind.LightStagger, InterruptClass.Light, 0.05f, 0.2f);
        }

        [Test]
        public void SchemaMatchesAnalyzerContract_AndDoubleHitIsFlagged()
        {
            Run run = new Run();
            AttackInstanceId inst = AttackInstanceId.Mint(Player, 1);
            for (long t = 0; t < 10; t++)
            {
                if (t == 3) run.Bus.Publish(Contact(3, inst));
                if (t == 4) { run.Bus.Publish(Landed(4, inst)); run.Bus.Publish(new HitStopRequested(4, 0.05f, 1)); }
                if (t == 6) run.Bus.Publish(Landed(6, inst)); // same instance + target again: DOUBLE_HIT
                run.Tick(t);
            }
            run.Writer.Finalize(null, null);
            string json = run.Writer.ToJson();
            run.Dispose();

            string samplePath = Path.Combine(SampleDir(), "analysis-writer-sample.json");
            Directory.CreateDirectory(Path.GetDirectoryName(samplePath));
            File.WriteAllText(samplePath, json);

            Dictionary<string, object> doc = MiniJson.Obj(MiniJson.Parse(json), "document");
            Assert.AreEqual(AnalysisWriter.Schema, MiniJson.Get(doc, "schema"));
            Dictionary<string, object> header = MiniJson.Obj(MiniJson.Get(doc, "header"), "header");
            Assert.AreEqual("git:0123456", header["buildHash"]);
            Assert.AreEqual("QACapture", header["buildProfile"]);
            Assert.AreEqual("6000.3.21f1", header["unity"]);
            Assert.AreEqual("player-vigil-full-kit", header["scenario"]);
            Assert.IsTrue(MiniJson.IsInteger(header["seed"]), "seed is an integer");
            Assert.AreEqual(60.0, MiniJson.Num(header["tickHz"], "tickHz"));
            List<object> res = MiniJson.Arr(header["resolution"], "resolution");
            Assert.AreEqual(2, res.Count);
            Assert.AreEqual(1920.0, res[0]);
            Assert.AreEqual(1080.0, res[1]);
            Assert.AreEqual(5, MiniJson.Arr(header["cameras"], "cameras").Count);
            Assert.AreEqual("simContact", header["contactMethod"]);

            List<object> frames = MiniJson.Arr(MiniJson.Get(doc, "frames"), "frames");
            Assert.AreEqual(10, frames.Count);
            double last = -1;
            for (int i = 0; i < frames.Count; i++)
            {
                Dictionary<string, object> f = MiniJson.Obj(frames[i], "frames[" + i + "]");
                Assert.IsTrue(MiniJson.IsInteger(f["tick"]));
                double tick = (double)f["tick"];
                Assert.Greater(tick, last, "ticks strictly increase");
                last = tick;
                Dictionary<string, object> hs = MiniJson.Obj(f["hitStop"], "hitStop");
                Assert.IsInstanceOf<bool>(hs["active"]);
                Assert.IsInstanceOf<List<object>>(f["flags"]);
            }
            Dictionary<string, object> f3 = MiniJson.Obj(frames[3], "frame 3");
            Dictionary<string, object> vis = MiniJson.Obj(f3["visibleContact"], "visibleContact");
            Assert.AreEqual(true, vis["detected"]);
            Assert.IsTrue(MiniJson.IsInteger(vis["attackInstanceId"]));
            Assert.AreEqual("practice_effigy", vis["target"]);
            Dictionary<string, object> f4 = MiniJson.Obj(frames[4], "frame 4");
            List<object> hits = MiniJson.Arr(f4["hitEvents"], "hitEvents");
            Assert.AreEqual(1, hits.Count);
            Dictionary<string, object> hit = MiniJson.Obj(hits[0], "hit");
            Assert.AreEqual((double)inst.Value, hit["attackInstanceId"]);
            Assert.AreEqual("practice_effigy/body", hit["target"]);
            Assert.AreEqual(3.0, hit["contactTick"]);
            Assert.AreEqual(1.0, hit["contactToOutcomeTicks"]);
            Assert.AreEqual(12.0, hit["healthDamage"]);
            Assert.AreEqual(false, hit["guarded"]);
            Assert.AreEqual(1, MiniJson.Arr(f4["hitStopRequests"], "hitStopRequests").Count);
            Dictionary<string, object> f6 = MiniJson.Obj(frames[6], "frame 6");
            List<object> f6flags = MiniJson.Arr(f6["flags"], "flags");
            CollectionAssert.Contains(f6flags, "DOUBLE_HIT", "the invariant flags the frame of the second outcome");
            CollectionAssert.Contains(f6flags, "CONTACT_LATE", "the duplicate outcome is 3 ticks after its contact: flagged on the same frame");
            Assert.AreEqual(0, MiniJson.Arr(MiniJson.Obj(frames[4], "frame 4")["flags"], "flags").Count, "the real outcome (1 tick after contact) is clean");

            Dictionary<string, object> summary = MiniJson.Obj(MiniJson.Get(doc, "summary"), "summary");
            Assert.AreEqual(false, summary["contactPass"]);
            Dictionary<string, object> flags = MiniJson.Obj(summary["flags"], "flags");
            for (int i = 0; i < AnalysisWriter.KnownFlags.Length; i++)
            {
                Assert.IsTrue(flags.ContainsKey(AnalysisWriter.KnownFlags[i]), "flag " + AnalysisWriter.KnownFlags[i] + " listed");
                Assert.IsTrue(MiniJson.IsInteger(flags[AnalysisWriter.KnownFlags[i]]));
            }
            Assert.AreEqual(1.0, flags["DOUBLE_HIT"]);
            Assert.AreEqual(1.0, flags["CONTACT_LATE"], "the duplicate outcome is also 3 ticks late (the analyzer computes the same)");
            Assert.AreEqual(2.0, summary["hits"]);
            Assert.AreEqual(2.0, summary["hitsWithContact"]);
            Assert.AreEqual(10.0, summary["frames"]);
            Assert.IsFalse(run.Writer.ContactPass);
            Assert.AreEqual(2, run.Writer.TotalFlags);
            Debug.Log("[AnalysisWriterTests] sample written to " + samplePath + " (run Tools/analyze/contact_analyzer.py on it: expected exit 10, CONTACT_LATE=1, DOUBLE_HIT=1, no source mismatches)");
        }

        [Test]
        public void CleanRun_PassesWithOneTickContactToOutcome()
        {
            Run run = new Run();
            // contiguous ticks (TickMonotonic is one of the common invariants): three hits, contact at 21/41/61, outcome one tick later
            for (long t = 0; t < 70; t++)
            {
                if (t >= 20 && t % 20 == 1) run.Bus.Publish(Contact(t, AttackInstanceId.Mint(Player, (uint)(t / 20))));
                if (t >= 20 && t % 20 == 2) { run.Bus.Publish(Landed(t, AttackInstanceId.Mint(Player, (uint)(t / 20)))); run.Bus.Publish(new HitStopRequested(t, 0.05f, 1)); }
                run.Tick(t);
            }
            run.Writer.Finalize(null, null);
            run.Dispose();
            Assert.IsTrue(run.Writer.ContactPass, "no flags: " + FlagSummary(run.Writer));
            Assert.AreEqual(0, run.Writer.TotalFlags);
            Assert.AreEqual(3, run.Writer.Hits);
            Assert.AreEqual(3, run.Writer.HitsWithContact);
            Assert.AreEqual(1.0, run.Writer.MeanContactToOutcomeTicks, 1e-9);
            Assert.AreEqual(1, run.Writer.MaxContactToOutcomeTicks);
            Assert.AreEqual(70, run.Writer.FrameCount);
            string json = run.Writer.ToJson();
            Dictionary<string, object> doc = MiniJson.Obj(MiniJson.Parse(json), "document");
            Assert.AreEqual(true, MiniJson.Obj(doc["summary"], "summary")["contactPass"]);
            string cleanPath = Path.Combine(SampleDir(), "analysis-writer-clean.json");
            Directory.CreateDirectory(Path.GetDirectoryName(cleanPath));
            File.WriteAllText(cleanPath, json); // contact_analyzer.py on this file: expected exit 0, zero flags
        }

        [Test]
        public void ContactToOutcomeBeyondOneTick_IsContactLate_AndProbesFlagDrift()
        {
            Run run = new Run();
            PresentationCueLog audio = new PresentationCueLog(16);
            PresentationCueLog vfx = new PresentationCueLog(16);
            AttackInstanceId inst = AttackInstanceId.Mint(Player, 9);
            for (long t = 0; t < 12; t++)
            {
                if (t == 2) { run.Bus.Publish(Contact(2, inst)); audio.Add(2, CueStamp.KindAudio, "impact.iron", Vector3.zero); vfx.Add(8, CueStamp.KindVfx, "ContactLight", Vector3.zero); }
                if (t == 5) run.Bus.Publish(Landed(5, inst)); // 3 ticks after contact
                run.Tick(t, audio, vfx);
            }
            run.Writer.Finalize(audio, vfx);
            run.Dispose();
            Assert.IsTrue(run.Writer.AudioProbeActive);
            Assert.IsTrue(run.Writer.VfxProbeActive);
            Assert.AreEqual(1, run.Writer.FlagCount("CONTACT_LATE"));
            Assert.AreEqual(0, run.Writer.FlagCount("AUDIO_DRIFT"), "audio cue landed on the contact tick");
            Assert.AreEqual(1, run.Writer.FlagCount("VFX_DRIFT"), "vfx cue 6 ticks late");
            Assert.AreEqual(3, run.Writer.MaxContactToOutcomeTicks);
            Assert.IsFalse(run.Writer.ContactPass);
        }
    }
}
