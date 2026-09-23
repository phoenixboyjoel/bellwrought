// Bellwrought.Capture — makes "-bw-scenario <name>" terminate, in EVERY scene it can route to (Wave D, D8).
//
// THE DEFECT THIS FIXES. Running the player with `-bw-scenario morrowfang-phase1-all-attacks -bw-exit-after-seconds 60`
// produced a correctly wired arena and then nothing at all: no scenario progress, no exit, and the process had to be
// killed at the wrapper's timeout. Two independent causes, both real, both fixed here:
//
//   1. NOTHING DROVE THE RUN. ScenarioRunner exists in exactly two scenes — CombatLab and CaptureStage, where
//      LabSceneBuilder puts it. `ScenePaths.ForScenario` happily routes `morrowfang-*` to Scenes/Bosses/Morrowfang.unity,
//      which has no runner, no frame dumper and no contact probe. The arena wired itself, waited for a human to walk
//      across its 9 m threshold, and a scripted run has no human.
//   2. NOTHING ENDED THE RUN. `GameFlow` arms `-bw-exit-after-seconds` only when NO scenario claimed the switch, on the
//      stated premise that "ScenarioRunner owns termination inside a run". That division of labour is right, and it was
//      only ever TRUE in the Lab. Outside it the premise held and the owner did not exist, so the switch was disarmed in
//      favour of nobody.
//
// This component is that owner, and it is deliberately NOT a scene object:
//   * It installs itself from `[RuntimeInitializeOnLoadMethod]`, only when the command line actually names a scenario,
//     and survives every scene change (DontDestroyOnLoad). A scenario that never reaches its destination scene is
//     therefore still terminated — the case a stage placed in the destination could never cover.
//   * It lives in Bellwrought.Capture, whose asmdef is constrained to BELLWROUGHT_QA. A Release player does not contain
//     this file, so nothing here can reach a shipped build. Putting the capture rig in the arena SCENE would have
//     serialized QA components into a scene that IS in the Release scene list, leaving missing scripts behind.
//
// What it does, in order of importance:
//   * WATCHDOG. A real-time deadline armed at startup that quits the player with QaExit.Timeout no matter what else
//     happened — including "the scenario name was never recognised" and "the destination scene never loaded". A QA
//     harness that can hang is a Fencepost gate that can never pass honestly (capture_boss_morrowfang, Fencepost 2).
//   * ADOPT. If the loaded scenes already contain a ScenarioRunner, that runner owns the run and this component only
//     watches it. CombatLab and CaptureStage are untouched by this file.
//   * BUILD. Otherwise it builds the capture stack at runtime against whatever the scene DOES provide (its
//     PresentationContext, its player, its audio binder and VFX pools) and starts the scenario itself — after the scene
//     has finished wiring, which for an arena happens in the first Update, not in Awake.
//   * BEGIN THE FIGHT. A boss scenario in a real arena has nobody to cross the threshold, so the encounter would stay
//     Dormant for the whole capture and film a boss doing nothing. It is begun through the SAME IBossEncounter.Begin()
//     the arena's own threshold calls — never a parallel path — and only from Dormant.
//   * OWN THE SESSION. A scripted capture must not be steerable by whatever is clicking on the desktop. The first boss
//     capture run after this component existed started correctly, ran for 54 s and then exited 0 with no analysis on
//     disk, because three real mouse clicks landed on the player window and walked the (Bootstrap-hosted, every-scene)
//     pause menu to "Quit to the desktop" and confirmed it — evidence: PauseMenuScreen.DoQuitToDesktop under
//     InputSystemUIInputModule.ProcessPointerButton in the player log. While a scenario runs the EventSystem is
//     disabled so no pointer or submit can reach a menu button, and a pause that arrives anyway is undone and LOGGED,
//     never swallowed: an intrusion into a capture is a fact about that capture.
//   * REFUSE QUIETLY NEVER. Every give-up path logs WHY and exits with a code the wrappers decode. The failure mode
//     being fixed here was silence, so silence is the one outcome this component may not produce.
using Bellwrought.Bosses;
using Bellwrought.Combat;
using Bellwrought.Core;
using Bellwrought.Player;
using Bellwrought.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace Bellwrought.Capture
{
    using Camera = UnityEngine.Camera;

    // Order -400: after SimulationDriver (-1000), GameFlow (-900), PlayerController (-800), the scene roots (-2000 Awake)
    // and ScenarioRunner (-500), so everything it inspects has already had its turn this frame.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-400)]
    public sealed class QaCaptureStage : MonoBehaviour
    {
        public const string RootName = "QaCaptureStage";
        private const string Tag = "[QA-stage]";

        /// <summary>Real seconds the run's own deadline is allowed to overshoot before the watchdog kills the process.</summary>
        public const float WatchdogMarginSeconds = 45f;
        /// <summary>Fallback deadline when neither the command line nor the runner supplies one (matches ScenarioRunner's default).</summary>
        public const float DefaultExitAfterSeconds = 600f;
        /// <summary>
        /// Real seconds to wait for a routed scene to become drivable (driver + built player + encounter). Generous,
        /// because a scene load plus the player's first Start can be slow on a cold disk — but finite, because "wait
        /// forever" is exactly the behaviour being removed.
        /// </summary>
        public const float ReadyTimeoutSeconds = 90f;
        /// <summary>How often the scene graph is scanned while waiting. Nothing here changes within a frame.</summary>
        public const float ScanIntervalSeconds = 0.25f;

        private QaCommandLine _cli;
        private float _watchdogAt = -1f;
        private float _readyBy = -1f;
        private float _nextScanAt = -1f;
        private ScenarioRunner _runner;
        private bool _adopted;
        private bool _started;
        private bool _finished;
        private bool _gaveUp;
        private int _pauseIntrusions;
        private int _uiSuppressed;
        private PresentationContext _context;
        private IBossEncounter _encounter;
        private int _bossPhase;
        private int _beginCount;
        private string _lastBlocker = "the destination scene has not loaded yet";

        /// <summary>Times the game was paused by real input during a scripted run and had to be un-paused. 0 = clean.</summary>
        public int PauseIntrusions => _pauseIntrusions;

        /// <summary>
        /// Whether the EventSystem is turned off for the duration of the run. True is right for every scenario that
        /// exists today: none of them drives the UI, and all of them can be ruined by a stray click (see the header).
        /// A future scenario that genuinely means to walk a menu must clear this, and will have to drive the UI input
        /// module itself — the scripted timeline feeds PlayerController's InputBuffer and never reaches the EventSystem.
        /// </summary>
        public bool SuppressMenuInput { get; set; } = true;

        /// <summary>True when the run is driven by a ScenarioRunner that was already in the scene (CombatLab, CaptureStage).</summary>
        public bool Adopted => _adopted;
        /// <summary>True once a scenario is actually running, whether adopted or built here.</summary>
        public bool Started => _started;
        public ScenarioRunner Runner => _runner;
        /// <summary>Why the run is not started yet — printed when the readiness deadline expires.</summary>
        public string LastBlocker => _lastBlocker;

        // ---------------------------------------------------------------- install

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            QaCommandLine cli = QaCommandLine.FromEnvironment();
            if (cli == null || !cli.IsScenarioRun) return;   // ordinary play is untouched
            GameObject go = new GameObject(RootName);
            DontDestroyOnLoad(go);
            go.AddComponent<QaCaptureStage>();
        }

        /// <summary>Tests: creates the stage explicitly with a given command line instead of the process's own.</summary>
        public static QaCaptureStage CreateForTest(QaCommandLine cli)
        {
            GameObject go = new GameObject(RootName);
            QaCaptureStage stage = go.AddComponent<QaCaptureStage>();
            stage._cli = cli;
            stage.Arm();
            return stage;
        }

        private void Awake()
        {
            if (_cli == null) _cli = QaCommandLine.FromEnvironment();
            Arm();
            // Every scene that loads gets the readiness budget again. A Bootstrap -> Title -> Hub -> Arena chain must
            // not spend the arena's 90 s waiting for the title, or a slow route would be reported as an unwirable
            // arena — a diagnosis pointing at the wrong thing is barely better than no diagnosis.
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_started || _gaveUp) return;
            _readyBy = Time.realtimeSinceStartup + ReadyTimeoutSeconds;
            _nextScanAt = -1f;
            _lastBlocker = "scene '" + scene.name + "' has just loaded and has not wired itself yet";
        }

        private void Arm()
        {
            float exitAfter = _cli != null && _cli.ExitAfterSeconds > 0f ? _cli.ExitAfterSeconds : DefaultExitAfterSeconds;
            _watchdogAt = Time.realtimeSinceStartup + exitAfter + WatchdogMarginSeconds;
            _readyBy = Time.realtimeSinceStartup + ReadyTimeoutSeconds;
            Debug.Log(Tag + " armed for scenario '" + (_cli != null ? _cli.Scenario : "") + "': the run's own deadline is "
                + exitAfter.ToString("0.0") + " s, the watchdog quits at " + (exitAfter + WatchdogMarginSeconds).ToString("0.0")
                + " s, and the scene has " + ReadyTimeoutSeconds.ToString("0") + " s to become drivable");
        }

        // ---------------------------------------------------------------- per frame

        private void Update()
        {
            if (_gaveUp) return;

            // 0. The session belongs to the harness while a scenario runs. See the header: a capture was ended by real
            //    mouse clicks on the pause menu. Clicks cannot reach a button with the EventSystem off; a pause that
            //    still arrives (Esc is read off the input system, not through the EventSystem) is undone and reported.
            if (_started && !_finished)
            {
                if (SuppressMenuInput) SuppressUiInput();
                // The arena's in-place retry puts the encounter back to Dormant and re-arms its 9 m threshold. See
                // BeginEncounterIfDormant: without this a boss capture films one attempt and then an empty courtyard.
                if (_encounter != null) BeginEncounterIfDormant(_context, "the arena retried in place");
                GameFlow flow = GameFlow.Current;
                if (flow != null && flow.IsPaused)
                {
                    _pauseIntrusions++;
                    Debug.LogWarning(Tag + " the game was PAUSED during a scripted capture (intrusion " + _pauseIntrusions
                        + "): real input reached the player window. Un-pausing; this run's timing is no longer clean.");
                    flow.SetPaused(false);
                }
            }

            // 1. The run finished on its own: the runner has already called QaExit.Exit. Stop holding a deadline over a
            //    process that is shutting down, or the watchdog would overwrite a real exit code with a timeout.
            if (_runner != null && _runner.Status == ScenarioRunner.RunnerStatus.Finished)
            {
                if (!_finished)
                {
                    _finished = true;
                    Debug.Log(Tag + " the scenario finished on its own with exit " + _runner.ExitCode
                        + " (" + QaExit.Describe(_runner.ExitCode) + "); the watchdog stands down");
                }
                return;
            }

            // 2. The watchdog. Deliberately checked before anything else can return: this is the promise that the
            //    process ends, and it must hold even when every other assumption in this file is wrong.
            if (_watchdogAt > 0f && Time.realtimeSinceStartup >= _watchdogAt)
            {
                GiveUp(QaExit.Timeout, "watchdog: the run did not end by its own deadline. status="
                    + (_runner != null ? _runner.Status.ToString() : "no runner")
                    + " started=" + _started + " adopted=" + _adopted + " blocker=" + _lastBlocker);
                return;
            }

            if (_started) return;

            // Scanning the scene graph is not free and nothing here changes within a frame. Look a few times a second.
            if (Time.realtimeSinceStartup < _nextScanAt) return;
            _nextScanAt = Time.realtimeSinceStartup + ScanIntervalSeconds;

            // 3. A runner already in the scene owns the run (CombatLab / CaptureStage). Adopt it and get out of the way.
            if (_runner == null)
            {
                ScenarioRunner existing = FindRunnerInScenes();
                if (existing != null)
                {
                    _runner = existing;
                    _adopted = true;
                    _started = existing.Status != ScenarioRunner.RunnerStatus.Idle;
                    Debug.Log(Tag + " adopted the ScenarioRunner already in '" + existing.gameObject.scene.name
                        + "' (status " + existing.Status + "); this stage only watches the deadline");
                    if (_started) return;
                }
            }

            // 4. Nothing owns the run. Build a stage against whatever this scene provides, once it is drivable.
            if (TryStart()) return;

            // 5. Still not drivable. Say why, once the scene has had its chance.
            if (_readyBy > 0f && Time.realtimeSinceStartup >= _readyBy)
            {
                GiveUp(QaExit.Exception, "scenario '" + (_cli != null ? _cli.Scenario : "") + "' never became drivable in "
                    + ReadyTimeoutSeconds.ToString("0") + " s: " + _lastBlocker
                    + ". Active scene '" + SceneManager.GetActiveScene().name + "', " + SceneManager.sceneCount + " scene(s) loaded");
            }
        }

        /// <summary>
        /// Turns off every EventSystem for the duration of the run, so no pointer click or submit can reach a menu
        /// button. Cheap and idempotent: it only acts when it finds one enabled, which after the first call is never.
        /// Deliberately NOT restored — the process exists to produce one capture and then quit, and re-enabling input
        /// during the shutdown window is how you get a click on the way out.
        /// </summary>
        private void SuppressUiInput()
        {
            EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null || !systems[i].enabled) continue;
                systems[i].enabled = false;
                _uiSuppressed++;
                Debug.Log(Tag + " disabled EventSystem '" + systems[i].name + "' for the duration of the capture: a scripted"
                    + " run must not be steerable by whatever is clicking on the desktop");
            }
        }

        private void GiveUp(int code, string why)
        {
            _gaveUp = true;
            _watchdogAt = -1f;
            Debug.LogError(Tag + " " + why);
            if (_runner != null && _runner.Status == ScenarioRunner.RunnerStatus.Running)
            {
                // Let the runner write its analysis and record before the process dies: a timed-out capture with its
                // evidence on disk is worth far more than a clean kill with nothing to read.
                _runner.Finish(code);
                return;
            }
            QaExit.Exit(code);
        }

        // ---------------------------------------------------------------- building a stage in a scene that has none

        private bool TryStart()
        {
            PresentationContext context = FindContext();
            if (context == null) { _lastBlocker = "no PresentationContext in any loaded scene"; return false; }
            if (!context.HasDriver) { _lastBlocker = "the scene's PresentationContext has no SimulationDriver yet"; return false; }

            PlayerController player = FindPlayer();
            if (player == null) { _lastBlocker = "no PlayerController in any loaded scene"; return false; }
            if (!player.IsBuilt) { _lastBlocker = "PlayerController.Start has not built the player core yet"; return false; }

            ScenarioDefinition def;
            string problem;
            if (!ScenarioCatalog.TryGet(_cli.Scenario, out def, out problem))
            {
                GiveUp(QaExit.Exception, "unknown scenario: " + problem);
                return true;
            }

            bool wantsBoss = def.boss != null && !string.IsNullOrEmpty(def.boss.id) && def.boss.id != PracticeEffigyBossId;
            IBossEncounter encounter = context.Encounter;
            if (wantsBoss && encounter == null)
            {
                _lastBlocker = "scenario names boss '" + def.boss.id + "' and the scene's PresentationContext has no IBossEncounter yet";
                return false;
            }

            _context = context;
            ScenarioRunner runner = BuildStage(context, player);
            _runner = runner;

            if (!runner.RunFromCommandLine(_cli))
            {
                GiveUp(QaExit.Exception, "ScenarioRunner refused to start '" + _cli.Scenario + "' (see the warning above it)");
                return true;
            }
            _started = true;

            // The fight, and ONLY AFTER the runner has started. Run() calls SimulationDriver.ResetClock, which sets the
            // tick back to 0; a machine begun before that would have recorded its start tick in the future and every
            // window in the branch would have been measured against it.
            _encounter = encounter;
            _bossPhase = wantsBoss && def.boss != null ? def.boss.phase : 0;
            if (wantsBoss && encounter != null)
            {
                if (_bossPhase > 1) encounter.SetPhase(_bossPhase, false);
                BeginEncounterIfDormant(context, "the run starts");
            }
            Debug.Log(Tag + " built a capture stage and started '" + def.name + "' (active scene '"
                + SceneManager.GetActiveScene().name + "', " + def.durationTicks + " ticks requested, deadline "
                + (_cli.ExitAfterSeconds > 0f ? _cli.ExitAfterSeconds : DefaultExitAfterSeconds).ToString("0.0") + " s)");
            return true;
        }

        /// <summary>The boss id the Lab scenarios use for the Practice Effigy, which is not an IBossEncounter.</summary>
        private const string PracticeEffigyBossId = "practice_effigy";

        /// <summary>
        /// Begins the encounter through the SAME IBossEncounter.Begin() the arena's own 9 m threshold calls — never a
        /// parallel path — and only from Dormant, which BossStateMachine.Begin enforces on its own side too.
        ///
        /// This runs EVERY FRAME of a boss run, not once, and the reason is on film. The first complete boss capture
        /// (3600 ticks, 2026-09-20) recorded six hits and then went quiet for its last 2711 ticks:
        ///     [Arena] the player fell on attempt 1; retrying in place in 1.5 s
        ///     [Arena] retry ready (attempt 2, seed 2); cross the threshold to begin
        /// The in-place retry resets the encounter to Dormant and re-arms the threshold — and a scripted run still has
        /// nobody to walk across it, so attempt 2 never started and three quarters of the capture filmed an empty
        /// courtyard. Re-beginning from Dormant costs nothing when the fight is running (Begin returns immediately in
        /// any other state) and is what makes a boss capture worth the disk it is written to.
        /// </summary>
        private void BeginEncounterIfDormant(PresentationContext context, string why)
        {
            if (_encounter == null || _encounter.State != BossState.Dormant) return;
            _encounter.Begin();
            _beginCount++;
            Debug.Log(Tag + " began the encounter (" + why + "): attempt " + _beginCount + ", phase " + _bossPhase
                + ", tick " + (context != null && context.Clock != null ? context.Clock.Tick : -1L)
                + " — no threshold is crossed in a scripted run");
        }

        /// <summary>
        /// Builds the same capture stack LabSceneBuilder authors into the two QA scenes, at runtime, next to this
        /// component. The presentation half (audio binder, VFX pools) is REUSED from the scene rather than duplicated:
        /// a second VfxPoolService would pool its own copies and the cue logs the analysis reads would be split in two.
        /// </summary>
        private ScenarioRunner BuildStage(PresentationContext context, PlayerController player)
        {
            GameObject go = new GameObject("Capture (runtime)");
            go.transform.SetParent(transform, false);
            ScenarioRunner runner = go.AddComponent<ScenarioRunner>();
            runner.SetAutoStartFromCommandLine(false);   // this component decides WHEN, having checked that it can
            FrameDumper dumper = go.AddComponent<FrameDumper>();
            CaptureCameraSet cameras = go.AddComponent<CaptureCameraSet>();
            CaptureHitShapeOverlay overlay = go.AddComponent<CaptureHitShapeOverlay>();
            RenderSocketProbe probe = go.AddComponent<RenderSocketProbe>();
            // WAVE H (H6). The boss-subject probe, on the same object. MASTER_PROMPT 16.10 scores MORROWFANG's
            // visible-contact accuracy and nothing could measure it: the player probe's subject is a PlayerController.
            // The runner binds it to whatever the scene's PresentationContext calls its target, and stays silent when
            // that target cannot swing (the frozen Practice Effigy in the two Lab scenes).
            BossSocketProbe bossProbe = go.AddComponent<BossSocketProbe>();
            PerfRecorder perf = go.AddComponent<PerfRecorder>();
            MemoryRecorder memory = go.AddComponent<MemoryRecorder>();

            CombatAudioBinder audio = FindInScenes<CombatAudioBinder>();
            VfxPoolService vfx = FindInScenes<VfxPoolService>();
            if (audio == null) Debug.LogWarning(Tag + " no CombatAudioBinder in the scene: the capture carries no audio cue log and AUDIO_DRIFT cannot be checked");
            if (vfx == null) Debug.LogWarning(Tag + " no VfxPoolService in the scene: the capture carries no VFX cue log and VFX_DRIFT cannot be checked");

            overlay.Bind(context);
            cameras.SetEntries(BuildReviewCameras(go.transform));
            runner.Bind(context, dumper, cameras, overlay, perf, memory, audio, vfx);
            runner.BindActors(player, FindInScenes<PracticeEffigy>());
            runner.BindRenderProbe(probe, player.transform);
            Component bossComponent = context.Target as Component;
            runner.BindBossProbe(bossProbe, bossComponent != null ? bossComponent.transform
                : (context.TargetComponent != null ? context.TargetComponent.transform : null));
            return runner;
        }

        /// <summary>
        /// The four review cameras of A6 §2.5, aimed at the arena centre rather than the Lab's two-actor midpoint.
        /// Disabled until FrameDumper asks for them, exactly as the generated ones are, so they cost nothing otherwise.
        /// </summary>
        private static CaptureCameraSet.Entry[] BuildReviewCameras(Transform parent)
        {
            GameObject root = new GameObject("ReviewCameras");
            root.transform.SetParent(parent, false);
            // The arena centre, not the Lab's two-actor midpoint: a boss fight uses the whole 28 m court.
            Vector3 look = new Vector3(0f, 1.0f, 0f);
            Camera side = ReviewCamera(root.transform, "Cam_side", new Vector3(14f, 1.8f, look.z), look, true, 5.0f, 28f);
            Camera front34 = ReviewCamera(root.transform, "Cam_front34", new Vector3(7f, 6.5f, look.z + 11f), look, false, 0f, 32f);
            Camera hitbox = ReviewCamera(root.transform, "Cam_hitbox", look + Quaternion.Euler(52f, 45f, 0f) * Vector3.back * 20f, look, false, 0f, 28f);
            Camera top = ReviewCamera(root.transform, "Cam_root", new Vector3(0f, 26f, look.z), new Vector3(0f, 0f, look.z), true, 11f, 28f);
            top.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            return new[]
            {
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Side, camera = side },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Front34, camera = front34 },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Hitbox, camera = hitbox },
                new CaptureCameraSet.Entry { name = CaptureCameraSet.Root, camera = top },
            };
        }

        private static Camera ReviewCamera(Transform parent, string name, Vector3 position, Vector3 lookAt, bool orthographic, float orthoSize, float fov)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.LookAt(lookAt, Vector3.up);
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
            c.cullingMask = ~(1 << 5);
            c.nearClipPlane = 0.3f;
            c.farClipPlane = 260f;
            c.depth = -10f;
            c.orthographic = orthographic;
            if (orthographic) c.orthographicSize = orthoSize; else c.fieldOfView = fov;
            return c;
        }

        // ---------------------------------------------------------------- scene lookups

        private static ScenarioRunner FindRunnerInScenes()
        {
            ScenarioRunner[] all = FindObjectsByType<ScenarioRunner>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                // Ignore the one this component built, so "adopt" can only ever mean "authored into a scene".
                if (all[i] != null && all[i].GetComponentInParent<QaCaptureStage>() == null) return all[i];
            }
            return null;
        }

        private static PresentationContext FindContext()
        {
            PresentationContext[] all = FindObjectsByType<PresentationContext>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].HasDriver) return all[i];
            return all.Length > 0 ? all[0] : null;
        }

        private static PlayerController FindPlayer()
        {
            PlayerController[] all = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++) if (all[i] != null && all[i].IsBuilt) return all[i];
            return all.Length > 0 ? all[0] : null;
        }

        private static T FindInScenes<T>() where T : Component
        {
            return FindFirstObjectByType<T>(FindObjectsInactive.Exclude);
        }
    }
}
