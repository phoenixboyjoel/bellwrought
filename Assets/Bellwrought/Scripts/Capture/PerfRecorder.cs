// Bellwrought.Capture — frame-time and allocation recorder for Tools\run_performance_capture.ps1 (spec §27.1; A6 §6.1–6.2).
// perf.json keys the wrapper reads: frameMedianMs, frameP95Ms, mainThreadMedianMs, gpuMedianMs, gcBytesPerFrameMedian, frames.
// Sources: FrameTimingManager (cpuFrameTime / cpuMainThreadFrameTime / gpuFrameTime; needs Frame Timing Stats ON or a
// Development Build) cross-checked with ProfilerRecorder "Main Thread" and "GC Allocated In Frame". Samples go into
// preallocated arrays so the recorder itself allocates nothing per frame; the CSV is written once at End().
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace Bellwrought.Capture
{
    [DisallowMultipleComponent]
    public sealed class PerfRecorder : MonoBehaviour
    {
        public const string Schema = "bellwrought.perf/1";

        private readonly FrameTiming[] _timings = new FrameTiming[1];
        private ProfilerRecorder _mainThread, _gcAlloc, _gcAllocCount, _totalUsed, _totalReserved, _gcUsed, _systemUsed;
        private PerfStatistics _frame, _main, _gpu, _gc, _gcCount, _totalUsedMb;
        private float[] _rows; // frame, main, gpu, gcBytes, gcCount, totalUsedMB per sample
        private int _rowCount;
        private int _capacity;
        private bool _running;
        private bool _frameTimingSeen;
        private double _startRealtime;
        private double _warmupSeconds;
        private double _lastFrameRealtime;
        private string _scenario = "";
        private uint _seed;
        private int _width, _height;
        private string _startedUtc = "";
        private long _framesSeen;

        public bool IsRunning => _running;
        public int Samples => _frame != null ? _frame.Count : 0;
        public bool FrameTimingAvailable => _frameTimingSeen;
        public long FramesSeen => _framesSeen;

        public void Begin(string scenario, uint seed, int width, int height, double warmupSeconds, int maxSamples)
        {
            End();
            _scenario = scenario ?? "";
            _seed = seed;
            _width = width;
            _height = height;
            _warmupSeconds = warmupSeconds < 0 ? 0 : warmupSeconds;
            _capacity = maxSamples < 600 ? 600 : maxSamples;
            _frame = new PerfStatistics(_capacity);
            _main = new PerfStatistics(_capacity);
            _gpu = new PerfStatistics(_capacity);
            _gc = new PerfStatistics(_capacity);
            _gcCount = new PerfStatistics(_capacity);
            _totalUsedMb = new PerfStatistics(_capacity);
            _rows = new float[_capacity * 6];
            _rowCount = 0;
            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            _gcAllocCount = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocation In Frame Count");
            _totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _totalReserved = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
            _gcUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _systemUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            _startRealtime = Time.realtimeSinceStartupAsDouble;
            _lastFrameRealtime = _startRealtime;
            _startedUtc = System.DateTime.UtcNow.ToString("o");
            _frameTimingSeen = false;
            _framesSeen = 0;
            _running = true;
        }

        private void Update()
        {
            if (!_running) return;
            double now = Time.realtimeSinceStartupAsDouble;
            double wallMs = (now - _lastFrameRealtime) * 1000.0;
            _lastFrameRealtime = now;
            _framesSeen++;
            FrameTimingManager.CaptureFrameTimings();
            uint n = FrameTimingManager.GetLatestTimings(1, _timings);
            double frameMs = wallMs, mainMs = double.NaN, gpuMs = double.NaN;
            if (n > 0)
            {
                _frameTimingSeen = true;
                frameMs = _timings[0].cpuFrameTime;
                mainMs = _timings[0].cpuMainThreadFrameTime;
                gpuMs = _timings[0].gpuFrameTime;
            }
            if (double.IsNaN(mainMs) && _mainThread.Valid) mainMs = _mainThread.LastValue / 1_000_000.0; // ns → ms
            double gcBytes = _gcAlloc.Valid ? _gcAlloc.LastValue : double.NaN;
            double gcCount = _gcAllocCount.Valid ? _gcAllocCount.LastValue : double.NaN;
            double totalUsedMb = _totalUsed.Valid ? _totalUsed.LastValue / (1024.0 * 1024.0) : double.NaN;
            if (now - _startRealtime < _warmupSeconds) return;
            if (_rowCount >= _capacity) return;
            _frame.Add(frameMs);
            _main.Add(mainMs);
            _gpu.Add(gpuMs);
            _gc.Add(gcBytes);
            _gcCount.Add(gcCount);
            _totalUsedMb.Add(totalUsedMb);
            int r = _rowCount * 6;
            _rows[r] = (float)frameMs; _rows[r + 1] = (float)mainMs; _rows[r + 2] = (float)gpuMs; _rows[r + 3] = (float)gcBytes; _rows[r + 4] = (float)gcCount; _rows[r + 5] = (float)totalUsedMb;
            _rowCount++;
        }

        /// <summary>Stops sampling and releases the profiler recorders. Safe to call twice.</summary>
        public void End()
        {
            if (!_running) return;
            _running = false;
            _mainThread.Dispose(); _gcAlloc.Dispose(); _gcAllocCount.Dispose(); _totalUsed.Dispose(); _totalReserved.Dispose(); _gcUsed.Dispose(); _systemUsed.Dispose();
        }

        public double CurrentGcUsedMb => _gcUsed.Valid ? _gcUsed.LastValue / (1024.0 * 1024.0) : double.NaN;
        public double CurrentTotalUsedMb => _totalUsed.Valid ? _totalUsed.LastValue / (1024.0 * 1024.0) : double.NaN;
        public double CurrentTotalReservedMb => _totalReserved.Valid ? _totalReserved.LastValue / (1024.0 * 1024.0) : double.NaN;
        public double CurrentSystemUsedMb => _systemUsed.Valid ? _systemUsed.LastValue / (1024.0 * 1024.0) : double.NaN;

        public string SummaryJson(string finishedUtc)
        {
            JsonWriter w = new JsonWriter(2048);
            w.BeginObject();
            w.Property("schema", Schema);
            w.Property("scenario", _scenario);
            w.Property("seed", (long)_seed);
            w.IntArray("resolution", _width, _height);
            w.Property("frameTimingAvailable", _frameTimingSeen);
            w.Property("warmupSeconds", _warmupSeconds);
            w.Property("frames", _frame != null ? _frame.Count : 0);
            w.Property("framesSeen", _framesSeen);
            w.Property("frameMedianMs", _frame != null ? _frame.Median() : double.NaN);
            w.Property("frameP95Ms", _frame != null ? _frame.Percentile(95) : double.NaN);
            w.Property("frameP99Ms", _frame != null ? _frame.Percentile(99) : double.NaN);
            w.Property("frameMaxMs", _frame != null ? _frame.Max() : double.NaN);
            w.Property("mainThreadMedianMs", _main != null ? _main.Median() : double.NaN);
            w.Property("mainThreadP95Ms", _main != null ? _main.Percentile(95) : double.NaN);
            w.Property("gpuMedianMs", _gpu != null ? _gpu.Median() : double.NaN);
            w.Property("gpuP95Ms", _gpu != null ? _gpu.Percentile(95) : double.NaN);
            w.Property("gcBytesPerFrameMedian", _gc != null ? _gc.Median() : double.NaN);
            w.Property("gcBytesPerFrameP95", _gc != null ? _gc.Percentile(95) : double.NaN);
            w.Property("gcBytesPerFrameMax", _gc != null ? _gc.Max() : double.NaN);
            w.Property("gcAllocCountMedian", _gcCount != null ? _gcCount.Median() : double.NaN);
            w.Property("totalUsedMBMedian", _totalUsedMb != null ? _totalUsedMb.Median() : double.NaN);
            w.Property("vSyncCount", QualitySettings.vSyncCount);
            w.Property("targetFrameRate", Application.targetFrameRate);
            w.Property("fullScreenMode", Screen.fullScreenMode.ToString());
            w.Property("graphicsDevice", SystemInfo.graphicsDeviceType.ToString());
            w.Property("startedUtc", _startedUtc);
            w.Property("finishedUtc", finishedUtc ?? "");
            w.EndObject();
            return w.ToString();
        }

        public void WriteCsv(string path)
        {
            StringBuilder sb = new StringBuilder(_rowCount * 48 + 128);
            sb.Append("sample,frameMs,mainMs,gpuMs,gcAllocB,gcAllocCount,totalUsedMB\n");
            for (int i = 0; i < _rowCount; i++)
            {
                int r = i * 6;
                sb.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',');
                for (int c = 0; c < 6; c++)
                {
                    float v = _rows[r + c];
                    sb.Append(float.IsNaN(v) ? "" : v.ToString("0.###", CultureInfo.InvariantCulture));
                    sb.Append(c < 5 ? ',' : '\n');
                }
            }
            JsonWriter.WriteText(path, sb.ToString());
        }

        private void OnDestroy()
        {
            End();
        }
    }
}
