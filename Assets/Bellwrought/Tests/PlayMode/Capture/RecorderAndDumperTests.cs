// Bellwrought.Tests.PlayMode.Capture — the two recorder documents carry exactly the keys the wrappers read (perf.json:
// frameMedianMs, frameP95Ms, mainThreadMedianMs, gpuMedianMs, gcBytesPerFrameMedian; memory.json: checkpoints[] with id,
// gcUsedMB, totalUsedMB, totalReservedMB), PerfStatistics uses nearest-rank percentiles, and the FrameDumper writes
// frames/<camera>/f_%05d.png under the out dir (needs graphics: PlayMode runs with graphics by default).
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Capture;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bellwrought.Tests.PlayMode.Capture
{
    [TestFixture]
    [Category("F1")]
    public sealed class PerfStatisticsTests
    {
        [Test]
        public void NearestRankPercentiles_AndCapacity()
        {
            PerfStatistics s = new PerfStatistics(100);
            for (int i = 1; i <= 100; i++) s.Add(i);
            Assert.AreEqual(100, s.Count);
            Assert.AreEqual(50.0, s.Median());
            Assert.AreEqual(95.0, s.Percentile(95), "P95 of 1..100 is the 95th smallest");
            Assert.AreEqual(99.0, s.Percentile(99));
            Assert.AreEqual(100.0, s.Max());
            Assert.AreEqual(1.0, s.Percentile(0));
            Assert.AreEqual(50.5, s.Mean(), 1e-9);
            s.Add(1000.0);
            Assert.AreEqual(100, s.Count, "capacity reached: later samples dropped, never resized mid-run");
            s.Add(double.NaN);
            Assert.AreEqual(100, s.Count);
            PerfStatistics empty = new PerfStatistics(4);
            Assert.IsTrue(double.IsNaN(empty.Median()));
            Assert.IsTrue(double.IsNaN(empty.Max()));
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class RecorderJsonTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator PerfJson_HasTheWrapperKeys()
        {
            GameObject go = new GameObject("PerfRecorder (test)");
            _objects.Add(go);
            PerfRecorder rec = go.AddComponent<PerfRecorder>();
            rec.Begin("player-vigil-full-kit", 5u, 1920, 1080, 0.0, 600);
            Assert.IsTrue(rec.IsRunning);
            for (int i = 0; i < 6; i++) yield return null;
            rec.End();
            Assert.IsFalse(rec.IsRunning);
            Assert.GreaterOrEqual(rec.Samples, 4, "one sample per rendered frame after warmup");
            string json = rec.SummaryJson("2026-09-05T00:00:00Z");
            Dictionary<string, object> doc = MiniJson.Obj(MiniJson.Parse(json), "perf");
            Assert.AreEqual(PerfRecorder.Schema, doc["schema"]);
            foreach (string key in new[] { "frameMedianMs", "frameP95Ms", "mainThreadMedianMs", "gpuMedianMs", "gcBytesPerFrameMedian", "frames", "framesSeen", "frameTimingAvailable", "scenario", "seed", "resolution" })
                Assert.IsTrue(doc.ContainsKey(key), "perf.json key " + key);
            Assert.Greater(MiniJson.Num(doc["frameMedianMs"], "frameMedianMs"), 0.0, "frame time comes from FrameTimingManager or the wall clock");
            Assert.GreaterOrEqual(MiniJson.Num(doc["frameP95Ms"], "frameP95Ms"), MiniJson.Num(doc["frameMedianMs"], "frameMedianMs"));
            Assert.AreEqual(5.0, doc["seed"]);
            // gpuMedianMs may be null when FrameTimingManager has no data (Frame Timing Stats off in the Editor): the wrapper reports MISSING then.
            Assert.IsTrue(doc["gpuMedianMs"] == null || doc["gpuMedianMs"] is double);
            string csv = Path.Combine(Path.GetTempPath(), "bellwrought-perf-" + System.Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                rec.WriteCsv(csv);
                string[] lines = File.ReadAllLines(csv);
                Assert.AreEqual("sample,frameMs,mainMs,gpuMs,gcAllocB,gcAllocCount,totalUsedMB", lines[0]);
                Assert.AreEqual(rec.Samples + 1, lines.Length);
            }
            finally
            {
                if (File.Exists(csv)) File.Delete(csv);
            }
        }

        [UnityTest]
        public IEnumerator MemoryJson_HasCheckpointArray_WithWrapperIds()
        {
            GameObject go = new GameObject("MemoryRecorder (test)");
            _objects.Add(go);
            MemoryRecorder rec = go.AddComponent<MemoryRecorder>();
            rec.Begin("memory-30-minute", 1u, "", 30.0, null, null);
            Assert.IsTrue(rec.IsRunning);
            yield return null;
            rec.End();
            string json = rec.ToJson("2026-09-05T00:00:00Z");
            Dictionary<string, object> doc = MiniJson.Obj(MiniJson.Parse(json), "memory");
            Assert.AreEqual(MemoryRecorder.Schema, doc["schema"]);
            Assert.AreEqual("memory-30-minute", doc["scenario"]);
            Assert.IsInstanceOf<List<object>>(doc["checkpoints"], "checkpoints[] present even before any checkpoint fired");
            Assert.AreEqual(false, doc["completed"]);
            Assert.AreEqual(11, MemoryRecorder.CheckpointCount, "CP0..CP10: the wrapper reads CP2 (baseline) and CP6/CP8/CP9/CP10 (hub)");
        }
    }

    [TestFixture]
    [Category("F1")]
    public sealed class FrameDumperTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private string _dir;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _objects.Count; i++) if (_objects[i] != null) Object.Destroy(_objects[i]);
            _objects.Clear();
            yield return null;
            try { if (_dir != null && Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { }
        }

        [UnityTest]
        [Timeout(30000)]
        public IEnumerator WritesFramesUnderOutDir_PerCamera_ZeroBased()
        {
            if (Application.isBatchMode) { Assert.Ignore("WaitForEndOfFrame is not evoked in batchmode; the dumper is exercised by capture_combat_lab.ps1 in a built player"); yield break; }
            _dir = Path.Combine(Path.GetTempPath(), "bellwrought-frames-" + System.Guid.NewGuid().ToString("N"));
            GameObject camGo = new GameObject("Cam_side (test)");
            _objects.Add(camGo);
            camGo.transform.position = new Vector3(6f, 1.5f, 0f);
            camGo.transform.LookAt(Vector3.up);
            Camera cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.2f, 0.4f, 0.6f, 1f);
            GameObject setGo = new GameObject("Capture (test)");
            _objects.Add(setGo);
            CaptureCameraSet set = setGo.AddComponent<CaptureCameraSet>();
            set.SetEntries(new[] { new CaptureCameraSet.Entry { name = CaptureCameraSet.Side, camera = cam } });
            Camera found;
            Assert.IsTrue(set.TryGet("SIDE", out found), "lookup is case-insensitive");
            Assert.IsFalse(set.TryGet(CaptureCameraSet.Root, out found));
            FrameDumper dumper = setGo.AddComponent<FrameDumper>();

            dumper.Configure(_dir, new[] { CaptureCameraSet.Side, "nosuchcamera" }, set, 256, 144, -1);
            Assert.IsTrue(dumper.IsActive);
            Assert.IsTrue(cam.enabled, "review cameras are enabled only while capturing");
            Assert.IsNotNull(cam.targetTexture);
            yield return new WaitForEndOfFrame();
            dumper.CaptureFrame();
            yield return new WaitForEndOfFrame();
            dumper.CaptureFrame();
            yield return null;
            dumper.Poll(true);
            Assert.AreEqual(2, dumper.FrameIndex);
            Assert.AreEqual(2, dumper.FramesWritten);
            Assert.AreEqual(0, dumper.FramesFailed);
            string f0 = Path.Combine(Path.Combine(Path.Combine(_dir, "frames"), "side"), "f_00000.png");
            string f1 = Path.Combine(Path.Combine(Path.Combine(_dir, "frames"), "side"), "f_00001.png");
            Assert.IsTrue(File.Exists(f0), "frames\\side\\f_00000.png (ffmpeg -start_number 0)");
            Assert.IsTrue(File.Exists(f1));
            Assert.Greater(new FileInfo(f0).Length, 64, "a real PNG");
            Assert.AreEqual(f0, dumper.FramePath(0, 0));
            dumper.Release();
            Assert.IsFalse(dumper.IsActive);
            Assert.IsFalse(cam.enabled, "camera disabled again after release");
            Assert.IsNull(cam.targetTexture);
        }
    }
}
