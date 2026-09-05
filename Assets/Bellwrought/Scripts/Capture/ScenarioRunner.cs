// Bellwrought.Capture — the deterministic scenario runner (A6 §2.2/§3.3; SHARED_CONTRACTS §2, §10). Driven by PlayerCli
// switches in a QACapture/Development player, by the F2 capture menu (Diagnostics), or by PlayMode tests.
//   contact: ClockMode.FixedStepCapture (one tick per rendered frame, Time.captureDeltaTime = 1/60), frames per camera,
//            analysis.json + record.json, exit 0 pass / 10 flags / 20 timeout / 30 exception.
//   perf:    Realtime clock, VSync/frame cap off, PerfRecorder → -bw-perf-json.
//   memory:  Realtime clock, MemoryRecorder checkpoints + snapshots → -bw-perf-json (memory.json) / -bw-memory-snapshot-dir.
// Run termination is the runner's job (B1: GameFlow does not handle -bw-exit-after-seconds): Finish() quits the player with
// the QaExit code. Scripted/recorded input is injected through PlayerController.SetInputSource (the B2 InputBuffer seam) and
// the previous source is restored at Finish so the F2 menu keeps live input afterwards.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-500)]
    public sealed class ScenarioRunner : MonoBehaviour
    {
        public enum RunnerStatus : byte { Idle = 0, Running = 1, Finished = 2 }

        [SerializeField] private PresentationContext context;
        [SerializeField] private FrameDumper frameDumper;
        [SerializeField] private CaptureCameraSet cameraSet;
        [SerializeField] private CaptureHitShapeOverlay overlay;
        [SerializeField] private PerfRecorder perfRecorder;
        [SerializeField] private MemoryRecorder memoryRecorder;
        [SerializeField] private CombatAudioBinder audioBinder;
        [SerializeField] private VfxPoolService vfxPools;
        [SerializeField, Tooltip("The Lab player; scripted input, weapon and starting pools are applied through it (optional).")]
        private PlayerController player;
        [SerializeField, Tooltip("The Lab target; boss.aiFreeze in a scenario puts it in Idle (optional).")]
        private PracticeEffigy effigy;
        [SerializeField] private EffigyBehaviour effigyActiveBehaviour = EffigyBehaviour.TelegraphedSwing;
        [SerializeField, Tooltip("Parse PlayerCli switches at Start and run the requested scenario (players launched by the wrappers).")]
        private bool autoStartFromCommandLine = true;
        [SerializeField] private float defaultExitAfterSeconds = 600f;

        private QaCommandLine _cli;
        private ScenarioDefinition _def;
        private CaptureKind _kind;
        private EventLedger _ledger;
        private AnalysisWriter _analysis;
        private ScenarioInvariant[] _invariants = new ScenarioInvariant[0];
        private InvariantContext _invariantContext;
        private TimelineInputSource _input;
        private IInputSource _previousInput;
        private bool _inputInjected;
        private RunnerStatus _status = RunnerStatus.Idle;
        private int _exitCode;
        private int _errorsLogged;
        private string _outDir = "";
        private string[] _cameras = new string[0];
        private float _exitAfter;
        private string _perfJsonPath = "";
        private string _memorySnapshotDir = "";
        private double _startedRealtime;
        private string _startedUtc = "";
        private int _forcedIndex;
        private Coroutine _endOfFrame;
        private bool _logHooked;
        private bool _finishRequested;
        private bool _subscribed;
        private long _ticks;
        private uint _seed;
        private bool _exitOnFinish = true;
        private string _analysisPath = "";
        private string _recordPath = "";
        private readonly List<string> _notes = new List<string>();

        public RunnerStatus Status => _status;
        public int ExitCode => _exitCode;
        public CaptureKind Kind => _kind;
        public ScenarioDefinition Definition => _def;
        public EventLedger Ledger => _ledger;
        public AnalysisWriter Analysis => _analysis;
        public string OutDir => _outDir;
        public string AnalysisPath => _analysisPath;
        public string RecordPath => _recordPath;
        public long Ticks => _ticks;
        public int ErrorsLogged => _errorsLogged;
        public IReadOnlyList<string> Notes => _notes;
        public QaCommandLine CommandLine => _cli;
        public PresentationContext Context => context;
        public CaptureCameraSet Cameras => cameraSet;
        public FrameDumper Frames => frameDumper;
        public CaptureHitShapeOverlay Overlay => overlay;
        public TimelineInputSource Input => _input;
        public bool InputInjected => _inputInjected;
        public bool ExitOnFinish { get { return _exitOnFinish; } set { _exitOnFinish = value; } }

        private void Awake()
        {
            _cli = QaCommandLine.FromEnvironment();
            if (!_logHooked) { Application.logMessageReceived += OnLog; _logHooked = true; }
        }

        private void Start()
        {
            if (autoStartFromCommandLine && _cli != null && _cli.IsScenarioRun) RunFromCommandLine(_cli);
        }

        private void OnDestroy()
        {
            if (_logHooked) { Application.logMessageReceived -= OnLog; _logHooked = false; }
            Unsubscribe();
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) _errorsLogged++;
        }

        // ---------------------------------------------------------------- entry points

        public bool RunFromCommandLine(QaCommandLine cli)
        {
            ScenarioDefinition def;
            string problem;
            if (!ScenarioCatalog.TryGet(cli.Scenario, out def, out problem))
            {
                Debug.LogWarning("[QA] " + problem);
                _exitCode = QaExit.Exception;
                _status = RunnerStatus.Finished;
                QaExit.Exit(_exitCode);
                return false;
            }
            CaptureKind kind = cli.Capture;
            if (kind == CaptureKind.None && def.capture != null && def.capture.contactAnalysis) kind = CaptureKind.Contact;
            string[] cameras = cli.Cameras.Length > 0 ? cli.Cameras : (def.capture != null ? def.capture.cameras : new string[0]);
            float exitAfter = cli.ExitAfterSeconds > 0f ? cli.ExitAfterSeconds : defaultExitAfterSeconds;
            return Run(def, kind, cli.OutDir, cameras, exitAfter, cli.PerfJsonPath, cli.MemorySnapshotDir, cli.Seed, cli.HasSeed, cli.FlipFrames);
        }

        /// <summary>Starts a scenario. Returns false (with a warning) when the context has no driver.</summary>
        public bool Run(ScenarioDefinition def, CaptureKind kind, string outDir, string[] cameras, float exitAfterSeconds, string perfJsonPath, string memorySnapshotDir, uint seedOverride, bool hasSeed, int flipFrames)
        {
            if (_status == RunnerStatus.Running) { Debug.LogWarning("[QA] a scenario is already running"); return false; }
            if (def == null || context == null || !context.HasDriver) { Debug.LogWarning("[QA] runner needs a scenario and a PresentationContext with a SimulationDriver"); return false; }
            _notes.Clear();
            _def = def;
            _kind = kind;
            _cameras = cameras ?? new string[0];
            _exitAfter = exitAfterSeconds;
            _perfJsonPath = perfJsonPath ?? "";
            _memorySnapshotDir = memorySnapshotDir ?? "";
            _outDir = string.IsNullOrEmpty(outDir) ? Path.Combine(Application.persistentDataPath, "bw-out") : outDir;
            Directory.CreateDirectory(_outDir);
            _seed = hasSeed ? seedOverride : def.seed;
            _errorsLogged = 0;
            _ticks = 0;
            _forcedIndex = 0;
            _finishRequested = false;
            _exitCode = QaExit.Pass;
            _analysisPath = "";
            _recordPath = "";
            _startedUtc = DateTime.UtcNow.ToString("o");
            _startedRealtime = Time.realtimeSinceStartupAsDouble;

            SimulationDriver driver = context.Driver;
            ICombatClockControl control = driver.ClockControl;
            driver.ResetClock(_seed);
            if (kind == CaptureKind.Contact)
            {
                control.SetMode(ClockMode.FixedStepCapture);
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else
            {
                control.SetMode(ClockMode.Realtime);
                if (kind == CaptureKind.Perf) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
            }
            control.SetRate(1f);

            // Placement / boss seams (Contracts). Absent seams are noted, never fatal: the Lab may lack a boss framework.
            IPracticeScenario practice = context.Practice;
            if (practice != null)
            {
                practice.Load(def);
                practice.SetSeed(_seed);
                if (def.boss != null && def.boss.aiFreeze) practice.SuppressAutonomy(true);
            }
            else _notes.Add("no IPracticeScenario wired: actors keep their scene placement");
            IBossEncounter encounter = context.Encounter;
            if (encounter != null && def.boss != null && def.boss.aiFreeze) encounter.FreezeAi(true);
            if (encounter == null && def.forcedAttacks != null && def.forcedAttacks.Length > 0) _notes.Add("forced attacks requested but no IBossEncounter wired");
            if (effigy != null)
            {
                bool freeze = def.boss != null && def.boss.aiFreeze;
                effigy.SetBehaviour(freeze ? EffigyBehaviour.Idle : effigyActiveBehaviour);
                effigy.ResetEncounter(_seed);
            }

            // Player: weapon, starting pools, scripted / recorded input (the B2 InputBuffer seam through PlayerController).
            _input = def.input != null && def.input.kind == "record" && !string.IsNullOrEmpty(def.input.file)
                ? (TimelineInputSource)RecordedInputSource.Load(def.input.file)
                : ScriptedInputSource.ForScenario(def);
            _input.Attach(driver.Clock);
            _inputInjected = false;
            _previousInput = null;
            if (player != null && player.IsBuilt)
            {
                ApplyScenarioPlayer(def, driver.Clock.Tick);
                _previousInput = player.Core.Buffer.Source;
                player.SetInputSource(_input);
                _inputInjected = true;
                if (context.Player == null && player.Combatant != null) context.SetRuntimePlayer(player.Combatant);
            }
            else _notes.Add("no built PlayerController wired: scripted input is not injected; live input only");
            if (audioBinder != null) audioBinder.SetWeapon(ScenarioCatalog.WeaponFromToken(def.player != null ? def.player.weapon : ""), 0);

            // Ledger, invariants, analysis.
            _ledger = new EventLedger(driver.Events, context.PlayerId, context.TargetId, context.TargetDisplayName);
            if (overlay != null) overlay.Attach(_ledger);
            List<string> unknown = new List<string>();
            _invariants = ScenarioInvariant.CreateAll(def.invariants, unknown);
            for (int i = 0; i < unknown.Count; i++) _notes.Add("unknown invariant: " + unknown[i]);
            _invariantContext = new InvariantContext { Ledger = _ledger, Player = context.Player, Target = context.Target };
            for (int i = 0; i < _invariants.Length; i++) _invariants[i].Begin(_invariantContext);
            bool wantAnalysis = kind == CaptureKind.Contact || (def.capture != null && def.capture.contactAnalysis);
            _analysis = null;
            if (wantAnalysis)
            {
                BuildInfo info = BuildInfo.Current;
                string hash = string.IsNullOrEmpty(info.Commit) || info.Commit == "unknown" ? "unknown" : "git:" + info.Commit;
                _analysis = new AnalysisWriter(hash, info.Profile, Application.unityVersion, def.name, _seed, Screen.width, Screen.height, _cameras,
                    QualityName(), def.input != null && def.input.kind == "record" ? "record" : "script", _startedUtc);
            }

            // Frames.
            if (kind == CaptureKind.Contact && _cameras.Length > 0 && frameDumper != null)
            {
                frameDumper.Configure(_outDir, _cameras, cameraSet, Screen.width, Screen.height, flipFrames);
                if (overlay != null && cameraSet != null)
                {
                    Camera cam;
                    if (cameraSet.TryGet(CaptureCameraSet.Hitbox, out cam)) overlay.AddCamera(cam);
                    if (cameraSet.TryGet(CaptureCameraSet.Root, out cam)) overlay.AddCamera(cam);
                }
                _endOfFrame = StartCoroutine(EndOfFrameLoop());
            }
            else if (kind == CaptureKind.Contact) _notes.Add("no frames requested/dumper wired");

            // Perf / memory.
            if (kind == CaptureKind.Perf)
            {
                if (perfRecorder != null) perfRecorder.Begin(def.name, _seed, Screen.width, Screen.height, 10.0, (int)(_exitAfter * 400f) + 1000);
                else _notes.Add("perf capture requested but no PerfRecorder wired");
            }
            if (kind == CaptureKind.Memory)
            {
                if (memoryRecorder != null) memoryRecorder.Begin(def.name, _seed, _memorySnapshotDir, _exitAfter - 10f, HandlerCount, vfxPools);
                else _notes.Add("memory capture requested but no MemoryRecorder wired");
            }

            driver.Clock.OnTick += OnTick;
            _subscribed = true;
            _status = RunnerStatus.Running;
            Debug.Log("[QA] scenario " + def.name + " seed " + _seed + " kind " + kind + " out " + _outDir + " cameras " + string.Join(",", _cameras) + " ticks " + def.durationTicks + " exitAfter " + _exitAfter + " s" + (_inputInjected ? " input " + _input.Count + " rows" : ""));
            for (int i = 0; i < _notes.Count; i++) Debug.LogWarning("[QA] " + _notes[i]);
            return true;
        }

        /// <summary>ScenarioPlayer block → weapon, pools (B2 PlayerResources.SetPools). Invulnerability has no player seam yet (noted).</summary>
        private void ApplyScenarioPlayer(ScenarioDefinition def, long tick)
        {
            if (def.player == null || player.Core == null) return;
            WeaponId wanted = ScenarioCatalog.WeaponFromToken(def.player.weapon);
            WeaponDefinition[] weapons = player.Weapons;
            bool equipped = false;
            for (int i = 0; weapons != null && i < weapons.Length; i++)
            {
                if (weapons[i] != null && weapons[i].WeaponId == wanted) { equipped = player.EquipWeapon(i); break; }
            }
            if (!equipped) _notes.Add("weapon " + def.player.weapon + " not in the player weapon set; current weapon kept");
            player.Core.Resources.SetPools(def.player.health, def.player.stamina, def.player.toll, def.player.phials, tick);
            if (def.player.invulnerable) _notes.Add("player.invulnerable requested: no player seam exists yet (Contracts request); ignored");
        }

        private int HandlerCount()
        {
            return context != null && context.HasDriver ? context.Driver.Bus.TotalHandlerCount : -1;
        }

        private static string QualityName()
        {
            string[] names = QualitySettings.names;
            int level = QualitySettings.GetQualityLevel();
            return names != null && level >= 0 && level < names.Length ? names[level] : "Unknown";
        }

        // ---------------------------------------------------------------- per tick / frame

        private void OnTick(long tick)
        {
            if (_status != RunnerStatus.Running) return;
            IBossEncounter encounter = context.Encounter;
            if (_def.forcedAttacks != null)
            {
                while (_forcedIndex < _def.forcedAttacks.Length && _def.forcedAttacks[_forcedIndex].atTick <= tick)
                {
                    if (encounter != null) encounter.ForceAttack(_def.forcedAttacks[_forcedIndex].id);
                    _forcedIndex++;
                }
            }
            _invariantContext.Tick = tick;
            for (int i = 0; i < _invariants.Length; i++) _invariants[i].Check(_invariantContext);
            if (_analysis != null)
            {
                _analysis.AppendFrame(_ledger, tick, context.Clock, context.Player, context.PlayerObservable, context.Target, _invariants,
                    audioBinder != null ? audioBinder.Log : null, vfxPools != null ? vfxPools.Log : null);
            }
            if (overlay != null) overlay.SampleTick(tick);
            _ledger.EndTick(tick);
            _ticks++;
            if (_def.durationTicks > 0 && tick >= _def.durationTicks) _finishRequested = true;
        }

        private IEnumerator EndOfFrameLoop()
        {
            // Started before _status becomes Running (first capture run, 2026-09-05: the loop exited on its first check and
            // dumped 0 frames); check the status after each end of frame instead of before the first one.
            WaitForEndOfFrame wait = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;
                if (_status != RunnerStatus.Running) yield break;
                if (frameDumper != null && frameDumper.IsActive) frameDumper.CaptureFrame();
            }
        }

        private void Update()
        {
            if (_status != RunnerStatus.Running) return;
            if (_finishRequested) { Finish(QaExit.Pass); return; }
            double elapsed = Time.realtimeSinceStartupAsDouble - _startedRealtime;
            if (_kind == CaptureKind.Memory && memoryRecorder != null && memoryRecorder.Done) { Finish(QaExit.Pass); return; }
            if (_exitAfter > 0f && elapsed >= _exitAfter)
            {
                // Timed modes end on the clock by design; a contact scenario that never reached durationTicks timed out.
                Finish(_kind == CaptureKind.Contact ? QaExit.Timeout : QaExit.Pass);
            }
        }

        // ---------------------------------------------------------------- finish

        public void Finish(int code)
        {
            if (_status != RunnerStatus.Running) return;
            _status = RunnerStatus.Finished;
            Unsubscribe();
            if (_endOfFrame != null) { StopCoroutine(_endOfFrame); _endOfFrame = null; }
            string finishedUtc = DateTime.UtcNow.ToString("o");
            int frames = 0;
            if (frameDumper != null)
            {
                frameDumper.Poll(true);
                frames = frameDumper.FrameIndex;
                if (overlay != null && cameraSet != null)
                {
                    Camera cam;
                    if (cameraSet.TryGet(CaptureCameraSet.Hitbox, out cam)) overlay.RemoveCamera(cam);
                    if (cameraSet.TryGet(CaptureCameraSet.Root, out cam)) overlay.RemoveCamera(cam);
                }
                frameDumper.Release();
            }
            if (_analysis != null)
            {
                _analysis.Finalize(audioBinder != null ? audioBinder.Log : null, vfxPools != null ? vfxPools.Log : null);
                _analysisPath = Path.Combine(_outDir, _def.name + ".analysis.json");
                _analysis.WriteTo(_analysisPath);
                if (code == QaExit.Pass && !_analysis.ContactPass) code = QaExit.Flags;
            }
            if (_kind == CaptureKind.Perf && perfRecorder != null)
            {
                perfRecorder.End();
                string perfPath = string.IsNullOrEmpty(_perfJsonPath) ? Path.Combine(_outDir, _def.name + ".perf.json") : _perfJsonPath;
                JsonWriter.WriteText(perfPath, perfRecorder.SummaryJson(finishedUtc));
                perfRecorder.WriteCsv(Path.ChangeExtension(perfPath, ".csv"));
                if (!perfRecorder.FrameTimingAvailable) Debug.LogWarning("[QA] FrameTimingManager returned no timings (enable Frame Timing Stats in the QACapture profile); gpuMedianMs is null");
            }
            if (_kind == CaptureKind.Memory && memoryRecorder != null)
            {
                memoryRecorder.End();
                string memPath = string.IsNullOrEmpty(_perfJsonPath) ? Path.Combine(_outDir, _def.name + ".memory.json") : _perfJsonPath;
                JsonWriter.WriteText(memPath, memoryRecorder.ToJson(finishedUtc));
            }
            if (_inputInjected && player != null)
            {
                player.SetInputSource(_previousInput);
                _inputInjected = false;
                _previousInput = null;
            }
            if (code == QaExit.Pass && _errorsLogged > 0) code = QaExit.Exception;
            _exitCode = code;
            _recordPath = Path.Combine(_outDir, _def.name + ".record.json");
            JsonWriter.WriteText(_recordPath, RecordWriter.Build(_def, _cli, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name, Screen.width, Screen.height,
                _kind == CaptureKind.Contact ? "fixedStep60" : "live", _startedUtc, finishedUtc, _ticks, frames, code, QaExit.Describe(code),
                Path.GetFileName(_analysisPath), Array.IndexOf(_cameras, CaptureCameraSet.Hitbox) >= 0, Array.IndexOf(_cameras, CaptureCameraSet.Root) >= 0));
            if (_ledger != null) { _ledger.Dispose(); }
            Debug.Log("[QA] finished " + _def.name + ": " + _ticks + " ticks, " + frames + " frames, exit " + code + " (" + QaExit.Describe(code) + "), errors logged " + _errorsLogged);
            if (_exitOnFinish) QaExit.Exit(code);
        }

        private void Unsubscribe()
        {
            if (_subscribed && context != null && context.HasDriver) context.Driver.Clock.OnTick -= OnTick;
            _subscribed = false;
        }

        public void Bind(PresentationContext ctx, FrameDumper dumper, CaptureCameraSet cameras, CaptureHitShapeOverlay shapeOverlay, PerfRecorder perf, MemoryRecorder memory, CombatAudioBinder audio, VfxPoolService pools)
        {
            context = ctx;
            frameDumper = dumper;
            cameraSet = cameras;
            overlay = shapeOverlay;
            perfRecorder = perf;
            memoryRecorder = memory;
            audioBinder = audio;
            vfxPools = pools;
        }

        /// <summary>Generator / test wiring of the Lab actors the runner drives (both optional).</summary>
        public void BindActors(PlayerController playerController, PracticeEffigy practiceEffigy)
        {
            player = playerController;
            effigy = practiceEffigy;
        }
    }
}
