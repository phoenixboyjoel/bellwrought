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
        [SerializeField, Tooltip("Measures the rendered weapon against the target hurtboxes each frame (visibleContact.method = renderSocket).")]
        private RenderSocketProbe renderProbe;
        [SerializeField, Tooltip("Rendered player root the weapon sockets live under; handed to the render-socket probe.")]
        private Transform playerVisualRoot;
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
        private string _spacingPath = "";
        private readonly List<string> _notes = new List<string>();
        private readonly TrackSampler _sampler = new TrackSampler();
        private readonly List<AttackDefinition> _attackScratch = new List<AttackDefinition>(16);
        private long _pendingTick = -1;
        private bool _hasPending;
        private bool _probeArmed;
        private bool _hasPendingEquip;
        private WeaponId _pendingEquip;
        private AnalysisWriter.RenderContact _pendingRender = AnalysisWriter.RenderContact.None;
        private bool _encounterNamesRegistered;
        private bool _sawEncounter;

        public RunnerStatus Status => _status;
        public int ExitCode => _exitCode;
        public CaptureKind Kind => _kind;
        public ScenarioDefinition Definition => _def;
        public EventLedger Ledger => _ledger;
        public AnalysisWriter Analysis => _analysis;
        public string OutDir => _outDir;
        public string AnalysisPath => _analysisPath;
        public string RecordPath => _recordPath;
        /// <summary>&lt;scenario&gt;.spacing.json for a gated script (B9), or "" when the script carried no spacing gates.</summary>
        public string SpacingPath => _spacingPath;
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
        public RenderSocketProbe RenderProbe => renderProbe;
        /// <summary>True while the render-socket probe is measuring (contact evidence is a measurement, not a sim echo).</summary>
        public bool ProbeArmed => _probeArmed;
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
            return Run(def, kind, cli.OutDir, cameras, exitAfter, cli.PerfJsonPath, cli.MemorySnapshotDir, cli.Seed, cli.HasSeed, cli.FlipFrames, cli.FlipReviewFrames);
        }

        /// <summary>Starts a scenario with the review-camera row order derived from the backend (the usual case).</summary>
        public bool Run(ScenarioDefinition def, CaptureKind kind, string outDir, string[] cameras, float exitAfterSeconds, string perfJsonPath, string memorySnapshotDir, uint seedOverride, bool hasSeed, int flipFrames)
        {
            return Run(def, kind, outDir, cameras, exitAfterSeconds, perfJsonPath, memorySnapshotDir, seedOverride, hasSeed, flipFrames, -1);
        }

        /// <summary>
        /// Starts a scenario. Returns false (with a warning) when the context has no driver. <paramref name="flipFrames"/> and
        /// <paramref name="flipReviewFrames"/> override the two capture paths independently — they need opposite row order.
        /// </summary>
        public bool Run(ScenarioDefinition def, CaptureKind kind, string outDir, string[] cameras, float exitAfterSeconds, string perfJsonPath, string memorySnapshotDir, uint seedOverride, bool hasSeed, int flipFrames, int flipReviewFrames)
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
            _hasPending = false;
            _pendingTick = -1;
            _pendingRender = AnalysisWriter.RenderContact.None;
            _encounterNamesRegistered = false;
            _sawEncounter = false;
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
            // Critic defect 11 / F1-11: every player.log said "no IPracticeScenario wired: actors keep their scene placement",
            // so every placement row in the catalog was ignored. The Lab's effigy is the practice scenario; adopt it when the
            // scene binder did not (LabSceneRoot now wires it explicitly; this keeps a hand-built scene or a test working).
            if (context.Practice == null && effigy != null)
            {
                IPracticeScenario fromEffigy = effigy.GetComponent<IPracticeScenario>();
                if (fromEffigy != null) context.SetRuntimePractice(fromEffigy);
            }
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
            _spacingPath = "";
            if (player != null && player.IsBuilt)
            {
                ApplyScenarioPlayer(def, driver.Clock.Tick);
                _previousInput = player.Core.Buffer.Source;
                player.SetInputSource(_input);
                _inputInjected = true;
                if (context.Player == null && player.Combatant != null) context.SetRuntimePlayer(player.Combatant);
            }
            else _notes.Add("no built PlayerController wired: scripted input is not injected; live input only");

            // B9: the closed-loop seam. A scripted timeline's spacing gates measure the live actors through this view;
            // without it every gate degrades to open loop and says so in the gate report and the log.
            if (_input.GateCount > 0)
            {
                PlayerCombatant combatant = player != null ? player.Combatant : null;
                ICombatant viewTarget = context.Target != null ? context.Target : (ICombatant)effigy;
                ScenarioWorldView view = new ScenarioWorldView(combatant, viewTarget, combatant,
                    player != null && player.Core != null ? player.Core.Resources : null);
                if (view.HasActors) _input.AttachWorld(view);
                else _notes.Add("kit spacing gates cannot observe the actors (player " + (combatant != null) + ", target " + (viewTarget != null) +
                    "): the approach runs OPEN LOOP and every gate is reported as such");
            }
            // The equip cue used to be played here, before the ledger and the analysis exist and before the clock has
            // ticked, so it never appeared in any capture ("CombatAudioBinder.SetWeapon never called (no equip cue in
            // any ledger)"). Defer it to the first tick, where it is on film like everything else.
            _pendingEquip = ScenarioCatalog.WeaponFromToken(def.player != null ? def.player.weapon : "");
            _hasPendingEquip = audioBinder != null;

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
                _analysis.SetWeapon(def.player != null ? (def.player.weapon ?? "") : "");
                RegisterAttackNames(_analysis);
                TryRegisterEncounterAttackNames();
            }

            // Render-socket probe: the contact evidence. Armed only for an analysed run; it measures every rendered frame and
            // drives the analysis frame append, so what the analysis calls a visible contact is what the camera saw.
            _probeArmed = false;
            if (wantAnalysis && renderProbe != null && player != null)
            {
                Transform visual = playerVisualRoot != null ? playerVisualRoot : player.transform;
                renderProbe.Bind(context, player, visual);
                // B8: the probe also answers "was the weapon being DRAWN?". isVisible is camera-agnostic, so hand it the
                // gameplay camera as well for the separate per-camera frustum fact.
                Camera gameplayCamera;
                if (cameraSet != null && cameraSet.TryGet(CaptureCameraSet.Gameplay, out gameplayCamera)) renderProbe.BindCamera(gameplayCamera);
                if (_analysis != null) _analysis.SetVisibilityCamera(renderProbe.VisibilityCameraName);
                renderProbe.Arm(OnProbeMeasured);
                _probeArmed = true;
                if (!renderProbe.HasSockets)
                    _notes.Add("render-socket probe found no wpn_* sockets under " + visual.name + ": visibleContact falls back to simContact and the analyzer will refuse to PASS this run");
            }
            else if (wantAnalysis) _notes.Add("no RenderSocketProbe wired: visibleContact falls back to simContact and the analyzer will refuse to PASS this run");

            // Frames.
            if (kind == CaptureKind.Contact && _cameras.Length > 0 && frameDumper != null)
            {
                frameDumper.Configure(_outDir, _cameras, cameraSet, Screen.width, Screen.height, flipFrames, flipReviewFrames);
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
            // The encounter may only have installed its attack table after Run() (see TryRegisterEncounterAttackNames).
            TryRegisterEncounterAttackNames();
            // More than one tick in a rendered frame (Realtime modes): flush the older one now, unmeasured, so ticks are never
            // merged. FixedStepCapture is one tick per frame, so this never fires during a contact capture.
            if (_hasPending) FlushTick(AnalysisWriter.RenderContact.None);
            IBossEncounter encounter = context.Encounter;
            if (_def.forcedAttacks != null)
            {
                while (_forcedIndex < _def.forcedAttacks.Length && _def.forcedAttacks[_forcedIndex].atTick <= tick)
                {
                    if (encounter != null) encounter.ForceAttack(_def.forcedAttacks[_forcedIndex].id);
                    _forcedIndex++;
                }
            }
            if (_hasPendingEquip)
            {
                _hasPendingEquip = false;
                audioBinder.SetWeapon(_pendingEquip, tick);
            }
            _invariantContext.Tick = tick;
            for (int i = 0; i < _invariants.Length; i++) _invariants[i].Check(_invariantContext);
            // Sample the shapes the detector actually swept on THIS tick (sim truth, still inside the tick so the previous
            // root pose is available) and hand them to the ledger, replacing the window-start pose it used to carry.
            _sampler.Sample(context.Player, context.Target, tick);
            _ledger.RefreshActiveShapes(_sampler, tick);
            _pendingTick = tick;
            _hasPending = true;
            _pendingRender = AnalysisWriter.RenderContact.None;
            _ticks++;
            if (_def.durationTicks > 0 && tick >= _def.durationTicks) _finishRequested = true;
        }

        /// <summary>The probe measured the rendered frame: write the tick's analysis frame from what was actually rendered.</summary>
        private void OnProbeMeasured(RenderSocketProbe probe)
        {
            if (_status != RunnerStatus.Running || !_hasPending) return;
            FlushTick(probe.ToRenderContact());
        }

        /// <summary>Appends the analysis frame for the pending tick and closes it on the ledger. Idempotent per tick.</summary>
        private void FlushTick(AnalysisWriter.RenderContact render)
        {
            if (!_hasPending) return;
            long tick = _pendingTick;
            _hasPending = false;
            _pendingRender = render;
            if (_analysis != null)
            {
                _analysis.AppendFrame(_ledger, tick, context.Clock, context.Player, context.PlayerObservable, context.Target, _invariants,
                    audioBinder != null ? audioBinder.Log : null, vfxPools != null ? vfxPools.Log : null, render);
            }
            if (overlay != null) overlay.SampleTick(tick);
            _ledger.EndTick(tick);
        }

        private void LateUpdate()
        {
            // Without an armed probe nothing else closes the tick; with one, the probe's own LateUpdate (order 900) runs after
            // this one and closes it with a real measurement, so leave the pending tick alone here.
            if (_status != RunnerStatus.Running || _probeArmed) return;
            FlushTick(AnalysisWriter.RenderContact.None);
        }

        /// <summary>Teaches the analysis every attack id hash of the player's weapons so hitEvents carry the catalog id.</summary>
        private void RegisterAttackNames(AnalysisWriter analysis)
        {
            if (analysis == null || player == null) return;
            WeaponDefinition[] weapons = player.Weapons;
            for (int i = 0; weapons != null && i < weapons.Length; i++)
            {
                if (weapons[i] == null) continue;
                _attackScratch.Clear();
                weapons[i].CollectAttacks(_attackScratch);
                for (int a = 0; a < _attackScratch.Count; a++)
                {
                    AttackDefinition def = _attackScratch[a];
                    if (def != null) analysis.RegisterAttackName(def.IdHash, def.Id);
                }
            }
        }

        /// <summary>
        /// The same service for the ENCOUNTER's attacks. Before this, RegisterAttackNames above walked the player's weapon
        /// catalog and nothing else, so every boss hit row in every boss capture was written with attackId "" while carrying
        /// a real attackIdHash — 22 of 22 rows in morrowfang-phase1-all-attacks_t01 (2026-09-20, d545c13). The hit table and
        /// every generated report then identified boss hits by a bare signed integer.
        ///
        /// THE SOURCE IS THE STEP TABLE, NOT <see cref="IBossEncounter.AttackIds"/>. That property is the BRANCH list
        /// (BossEncounter builds it from _rt.Branches) and it exists to feed ForceAttack; a multi-step branch runs step ids
        /// that never appear in it. Morrowfang's `rake_bite_delay` branch runs `rake_bite_delay_rake` and
        /// `rake_bite_delay_bite`, and `collar_toll` runs `collar_toll_ring_one`/`_two` — 3 of the 7 distinct hashes in that
        /// capture. Registering from AttackIds would have named 17 rows of 22 and looked like it worked, while also
        /// registering two branch ids (`rake_bite_delay`, `collar_toll`) that are never themselves an attack. The step
        /// AttackDefinitions are the same objects HitDetection sweeps and the same IdHash the HitRequest carries, so a name
        /// taken from them cannot disagree with the hash it is filed under.
        ///
        /// Neither <see cref="BossEncounter"/> nor <see cref="PracticeEffigy"/> declares the definition accessors on a shared
        /// interface (that would be a Contracts change, root-owned), so both concrete shapes are read here.
        /// Returns the number of DISTINCT names added; a hazard deliberately shares its step's id (BossAttackFactory.CreateHazard).
        /// </summary>
        public static int RegisterEncounterAttackNames(AnalysisWriter analysis, IBossEncounter encounter)
        {
            if (analysis == null || encounter == null) return 0;
            int added = 0;
            BossEncounter boss = encounter as BossEncounter;
            if (boss != null)
            {
                for (int i = 0; i < boss.AttackDefinitionCount; i++)
                {
                    added += RegisterOne(analysis, boss.AttackDefinitionAt(i));
                    added += RegisterOne(analysis, boss.HazardDefinitionAt(i));
                }
            }
            PracticeEffigy practice = encounter as PracticeEffigy;
            if (practice != null)
            {
                for (int i = 0; i < practice.AttackDefinitionCount; i++) added += RegisterOne(analysis, practice.AttackDefinitionAt(i));
            }
            return added;
        }

        private static int RegisterOne(AnalysisWriter analysis, AttackDefinition def)
        {
            if (def == null || string.IsNullOrEmpty(def.Id)) return 0;
            if (!string.IsNullOrEmpty(analysis.AttackNameOf(def.IdHash))) return 0;   // already known (a hazard shares its step's id)
            analysis.RegisterAttackName(def.IdHash, def.Id);
            return 1;
        }

        /// <summary>
        /// Registers the encounter's names as soon as it can, and keeps trying until it can. The attack table is installed by
        /// BossEncounter.EnsureBuilt (from its IBossAttackTable component), and an arena wires itself in its first Update
        /// rather than in Awake — QaCaptureStage waits for context.Encounter to EXIST before starting a run, which is not the
        /// same fact as "its bundle is installed". Retrying per tick costs one bool test and removes the ordering assumption
        /// entirely; a boss cannot land a hit before it is built, so the names are always in the dictionary before the first
        /// boss hit row is serialized.
        /// </summary>
        private void TryRegisterEncounterAttackNames()
        {
            if (_encounterNamesRegistered || _analysis == null || context == null) return;
            IBossEncounter encounter = context.Encounter;
            if (encounter == null) return;
            _sawEncounter = true;
            if (RegisterEncounterAttackNames(_analysis, encounter) > 0) _encounterNamesRegistered = true;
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
            if (_hasPending) FlushTick(_probeArmed && renderProbe != null ? renderProbe.ToRenderContact() : AnalysisWriter.RenderContact.None);
            _status = RunnerStatus.Finished;
            Unsubscribe();
            if (renderProbe != null) renderProbe.Disarm();
            _probeArmed = false;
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
                // An encounter was present all run and never produced a single attack name: every hit it landed is about to be
                // written with attackId "". That used to happen silently, which is exactly how 22 unnamed rows shipped as
                // evidence. It does not change the exit code — naming is readability, not combat truth — but it is never quiet.
                if (_sawEncounter && !_encounterNamesRegistered)
                {
                    _notes.Add("the encounter registered no attack names: its hit rows carry attackIdHash but attackId \"\"");
                    Debug.LogWarning("[QA] the encounter registered no attack names (no AttackDefinition table reachable on "
                        + (context != null && context.Encounter != null ? context.Encounter.GetType().Name : "it")
                        + "): every boss hit row in this analysis carries an empty attackId");
                }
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
            // B9: the kit's spacing evidence. Every gate is logged, the whole set is written beside the analysis as
            // <scenario>.spacing.json, and a gate that expired or ran open loop downgrades the run to Flags — a kit that
            // did not reach the distance it claimed must never leave a passing capture behind.
            if (_input != null && _input.GateCount > 0)
            {
                _spacingPath = Path.Combine(_outDir, _def.name + ".spacing.json");
                JsonWriter.WriteText(_spacingPath, _input.SpacingReportJson(_def.name, _def.player != null ? (_def.player.weapon ?? "") : ""));
                for (int i = 0; i < _input.GateOutcomeCount; i++)
                {
                    TimelineGateOutcome outcome = _input.GetGateOutcome(i);
                    string line = "[QA] kit spacing " + _input.DescribeGateOutcome(i);
                    if (outcome.IsFailure) Debug.LogWarning(line); else Debug.Log(line);
                }
                int unresolved = _input.GateCount - _input.GateOutcomeCount;
                int failed = _input.FailedGateCount;
                if (failed > 0 || unresolved > 0)
                {
                    _notes.Add("kit spacing: " + failed + " gate(s) did not reach their target and " + unresolved +
                        " never ran; see " + Path.GetFileName(_spacingPath));
                    Debug.LogWarning("[QA] kit spacing: " + failed + " failed gate(s), " + unresolved + " unreached; the run is flagged");
                    if (code == QaExit.Pass) code = QaExit.Flags;
                }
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

        /// <summary>
        /// D8: turns off the Start-time command-line self-start. QaCaptureStage builds a runner for a scene that was
        /// never authored with one and must decide WHEN to start it — after the scene has finished wiring itself, which
        /// for a boss arena happens in the first Update, not in Awake. A runner that self-started at Start would refuse
        /// ("runner needs a PresentationContext with a SimulationDriver") and the run would die at frame one.
        /// </summary>
        public void SetAutoStartFromCommandLine(bool on)
        {
            autoStartFromCommandLine = on;
        }

        /// <summary>Generator / test wiring of the render-socket probe and the rendered player root it reads sockets from.</summary>
        public void BindRenderProbe(RenderSocketProbe probe, Transform visualRoot)
        {
            renderProbe = probe;
            if (visualRoot != null) playerVisualRoot = visualRoot;
        }

        public void SetPlayerVisualRoot(Transform visualRoot)
        {
            playerVisualRoot = visualRoot;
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
