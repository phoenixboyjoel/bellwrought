// Bellwrought.Capture — memory checkpoints for Tools\run_memory_capture.ps1 (spec §27.3; A6 §6.3–6.5). memory.json holds
// checkpoints[] {id, gcUsedMB, totalUsedMB, totalReservedMB, ...}; ≥ 2 .snap files land in -bw-memory-snapshot-dir.
// F1 note: the A6 loop walks hub/boss scenes that do not exist yet, so checkpoints CP0..CP10 are spread evenly over the
// Lab run; the ids and math the wrapper applies (CP2 baseline; CP6/8/9/10 hub comparisons) are already honoured.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Presentation;
using Unity.Profiling;
using Unity.Profiling.Memory;
using UnityEngine;

namespace Bellwrought.Capture
{
    [DisallowMultipleComponent]
    public sealed class MemoryRecorder : MonoBehaviour
    {
        public const string Schema = "bellwrought.memory/1";
        public const int CheckpointCount = 11;

        private sealed class Checkpoint
        {
            public string Id;
            public double AtSeconds;
            public double GcUsedMb, TotalUsedMb, TotalReservedMb, SystemUsedMb;
            public int EventHandlers;
            public int VfxLive, VfxFree;
            public string Snapshot = "";
            public bool SnapshotOk;
        }

        private readonly List<Checkpoint> _checkpoints = new List<Checkpoint>(CheckpointCount);
        private ProfilerRecorder _gcUsed, _totalUsed, _totalReserved, _systemUsed;
        private string _scenario = "";
        private uint _seed;
        private string _snapshotDir = "";
        private double _totalSeconds;
        private double _startRealtime;
        private Func<int> _handlerCount;
        private VfxPoolService _pools;
        private bool _running;
        private bool _done;
        private string _startedUtc = "";
        private static readonly bool[] SnapshotAt = { false, false, true, false, false, false, true, false, false, false, true };

        public bool IsRunning => _running;
        public bool Done => _done;
        public int Completed => _checkpoints.Count;

        public void Begin(string scenario, uint seed, string snapshotDir, double totalSeconds, Func<int> handlerCount, VfxPoolService pools)
        {
            _scenario = scenario ?? "";
            _seed = seed;
            _snapshotDir = snapshotDir ?? "";
            _totalSeconds = totalSeconds < 30 ? 30 : totalSeconds;
            _handlerCount = handlerCount;
            _pools = pools;
            _gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _totalReserved = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
            _systemUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            if (_snapshotDir.Length > 0) Directory.CreateDirectory(_snapshotDir);
            _startRealtime = Time.realtimeSinceStartupAsDouble;
            _startedUtc = DateTime.UtcNow.ToString("o");
            _checkpoints.Clear();
            _running = true;
            _done = false;
            StartCoroutine(Schedule());
        }

        private IEnumerator Schedule()
        {
            // CP0 at 2 % (warmup, discarded by the wrapper), CP1..CP10 evenly to 97 % of the run.
            for (int i = 0; i < CheckpointCount; i++)
            {
                double at = i == 0 ? _totalSeconds * 0.02 : _totalSeconds * (0.02 + 0.95 * i / (CheckpointCount - 1));
                while (Time.realtimeSinceStartupAsDouble - _startRealtime < at) yield return null;
                yield return TakeCheckpoint("CP" + i, at, SnapshotAt[i]);
            }
            _running = false;
            _done = true;
        }

        private IEnumerator TakeCheckpoint(string id, double at, bool snapshot)
        {
            // Controlled collection (A6 §6.3): full GC twice, unload unused assets, settle for 2 s of real time.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            AsyncOperation unload = Resources.UnloadUnusedAssets();
            while (unload != null && !unload.isDone) yield return null;
            double settleUntil = Time.realtimeSinceStartupAsDouble + 2.0;
            while (Time.realtimeSinceStartupAsDouble < settleUntil) yield return null;

            Checkpoint cp = new Checkpoint { Id = id, AtSeconds = Time.realtimeSinceStartupAsDouble - _startRealtime };
            cp.GcUsedMb = Mb(_gcUsed);
            cp.TotalUsedMb = Mb(_totalUsed);
            cp.TotalReservedMb = Mb(_totalReserved);
            cp.SystemUsedMb = Mb(_systemUsed);
            cp.EventHandlers = _handlerCount != null ? _handlerCount() : -1;
            cp.VfxLive = _pools != null ? _pools.TotalLive : -1;
            cp.VfxFree = _pools != null ? CountFree(_pools) : -1;
            if (snapshot && _snapshotDir.Length > 0)
            {
                string path = Path.Combine(_snapshotDir, _scenario + "_" + id + ".snap");
                bool finished = false;
                bool ok = false;
                MemoryProfiler.TakeSnapshot(path, (p, success) => { finished = true; ok = success; }, CaptureFlags.ManagedObjects | CaptureFlags.NativeObjects | CaptureFlags.NativeAllocations);
                double deadline = Time.realtimeSinceStartupAsDouble + 120.0;
                while (!finished && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                cp.Snapshot = path;
                cp.SnapshotOk = finished && ok;
                if (!cp.SnapshotOk) Debug.LogWarning("[Memory] snapshot " + id + " did not complete (" + (finished ? "failed" : "timed out") + ")");
            }
            _checkpoints.Add(cp);
            Debug.Log("[Memory] " + id + " gcUsed " + cp.GcUsedMb.ToString("0.0") + " MB, totalUsed " + cp.TotalUsedMb.ToString("0.0") + " MB, reserved " + cp.TotalReservedMb.ToString("0.0") + " MB");
        }

        private static int CountFree(VfxPoolService pools)
        {
            int n = 0;
            for (int k = 0; k < VfxKinds.Count; k++) n += pools.FreeCount((VfxKind)k);
            return n;
        }

        private static double Mb(ProfilerRecorder r)
        {
            return r.Valid ? r.LastValue / (1024.0 * 1024.0) : double.NaN;
        }

        public string ToJson(string finishedUtc)
        {
            JsonWriter w = new JsonWriter(4096);
            w.BeginObject();
            w.Property("schema", Schema);
            w.Property("scenario", _scenario);
            w.Property("seed", (long)_seed);
            w.Property("totalSeconds", _totalSeconds);
            w.Property("snapshotDir", _snapshotDir);
            w.Property("startedUtc", _startedUtc);
            w.Property("finishedUtc", finishedUtc ?? "");
            w.Property("completed", _done);
            w.BeginArray("checkpoints");
            for (int i = 0; i < _checkpoints.Count; i++)
            {
                Checkpoint cp = _checkpoints[i];
                w.BeginObject();
                w.Property("id", cp.Id);
                w.Property("atSeconds", cp.AtSeconds);
                w.Property("gcUsedMB", cp.GcUsedMb);
                w.Property("totalUsedMB", cp.TotalUsedMb);
                w.Property("totalReservedMB", cp.TotalReservedMb);
                w.Property("systemUsedMB", cp.SystemUsedMb);
                w.Property("eventHandlers", cp.EventHandlers);
                w.Property("vfxLive", cp.VfxLive);
                w.Property("vfxFree", cp.VfxFree);
                w.Property("snapshot", cp.Snapshot);
                w.Property("snapshotOk", cp.SnapshotOk);
                w.EndObject();
            }
            w.EndArray();
            w.EndObject();
            return w.ToString();
        }

        public void End()
        {
            if (!_running && !_done) return;
            _running = false;
            _gcUsed.Dispose(); _totalUsed.Dispose(); _totalReserved.Dispose(); _systemUsed.Dispose();
        }

        private void OnDestroy()
        {
            End();
        }
    }
}
