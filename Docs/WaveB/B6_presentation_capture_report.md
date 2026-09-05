# B6 — Presentation and Combat-QA Engineer: report (F1-06)

Agent: B6 (Wave B write agent). Repo: `C:\PFS\projects\bellwrought` (Unity 6000.3.21f1, URP 17.3.0, uGUI 2.0, TMP; Windows PowerShell 5.1).
Two runs: 2026-09-05 10:35–11:25 (terminated by the usage limit after the three runtime assemblies) and 2026-09-05 13:10–14:20 (this
resume: editor assemblies + generators, procedural SFX, tests, wrapper-contract verification, offline test execution, this report).
Rules honoured (`Docs/WAVE_B_RULES.md`): no git write command, no Unity launched, writes only inside `Scripts/UI`, `Scripts/Diagnostics`,
`Scripts/Capture`, `Tests/EditMode/Presentation`, `Tests/PlayMode/Presentation`, `Tests/PlayMode/Capture`, `Audio/**`, `Art/VFX`
(assets generated at edit time only), `Tools/audio`, and this file. `Scripts/Audio`, `Scripts/VFX`, `Scripts/Accessibility` were **folded under
`Scripts/UI/`** (one assembly `Bellwrought.Presentation` per SHARED_CONTRACTS §9 — the §15 folder list names them separately; nothing else
changes). Nothing under `C:\Users\phoen\OneDrive\**` was touched.

```
Result: PARTIAL
```
Everything F1-06 lists exists and compiles offline with `-WarnAsError` (0 errors / 0 warnings in the 6 assemblies I own plus their 3 test
assemblies, 20 compile logs in `Logs\offline\b6`). 29 pure tests were also **executed** on plain .NET against the offline DLLs (29 pass,
0 fail; 11 more need the Editor because they call `JsonUtility` / `ScriptableObject.CreateInstance` / `Animator.StringToHash` /
`Application.dataPath` or are MonoBehaviour tests). Schemas are in Appendix A after the mandatory sections. The analysis document the runner writes was validated by the real
`Tools/analyze/contact_analyzer.py` (flagged sample → exit 10 with exactly the expected flags and no source mismatches; clean sample → exit 0).
PARTIAL, not COMPLETE, because (a) nothing Unity-side ran — no import, no `.meta`, no generator run, no scene/prefab/asset on disk, no
Test Framework XML, no capture (root-only per D-018); (b) **the wrappers cannot reach a `ScenarioRunner` in a QACapture build today**:
`ScenePaths.ForScenario("player-*")` routes to `CombatLab`, which QACapture does not ship, so `capture_combat_lab.ps1` against a QACapture
build ends in the wrapper timeout until the one-line routing change in "Shared-contract change requested" §1 lands (Development builds
work: CombatLab carries the runner and the review cameras too).

## Work completed

### 1. `Bellwrought.Presentation` (`Scripts/UI/`, 27 files, refs Contracts + Core + UnityEngine.UI + Unity.TextMeshPro) — run 1, extended in run 2
- **HUD** (spec §23.2; A5 §7.1): `HudModel` (pure C#, fed only by presentation events: health/stamina/Toll/phials/weapon/Art/guard-break/state
  for the player, health/Break/phase/state for the target, `Version` counter, owner adoption when ids are unknown, symmetric Dispose),
  `HudView` (reads the model once per frame, draws only when `Version` moved; weapon name for 2 s of *combat* ticks on equip),
  `HudText` (TMP when available, legacy `Text` otherwise — see risk 4), `CaptionLine` (offscreen boss cues, 2.5 s in ticks, S/M/L sizes),
  `PromptGlyphSlot` + `GlyphTable` (scheme × action → glyph; follows `GlyphSetChanged`). Run 2 added `SetContext(...)` so a prefab
  instance takes the scene context after instantiation.
- **Audio** (spec §24.2–24.4; A5 §6.2): `AudioRouter` — code-authored buses and snapshots (Unity's `AudioMixer` has no creation API), pooled
  voices per bus, per-bus gain = snapshot + user volume + duck, blends over *real* seconds (tails continue through hit-stop; pause freezes
  sources through `Time.timeScale`), 400 Hz low-pass on Music/Ambience in Pause, voice limits, cooldowns, tick-seeded jitter so replays hear
  the same variants; `AudioSnapshotTable` (8 snapshots × 9 buses, A5 starting values); `AudioCueLibrary` (id → clips/bus/bounds);
  `CombatAudioBinder` (contact cues on `HitContact`, outcome cues on `HitLanded/Guarded/PerfectGuarded`, telegraph/boss cues with the
  shared undeflectable pulse, Toll partials, snapshots on death/phase/pause/scene flow; every cue stamped into a `PresentationCueLog`).
- **VFX** (spec §24.7; A5 §6.1): `VfxCue` (fully resetting pooled effect: bursts, flagged flash layers scaled by reduced-flash, thin rings incl.
  the 12-segment broken ring), `VfxPoolService` (one `ComponentPool<VfxCue>` per `VfxKind`, prewarm/cap, `ResetAll`, cue log),
  `CombatVfxBinder` (contact/outcome/dodge/Break/Toll/phial/Art/charged/telegraph cues; never requests hit-stop or impulse).
- **Animation**: `PlayerAnimationDriver` / `TargetAnimationDriver` (`animator.speed = clock.Rate`, `applyRootMotion=false`, state hashes from
  `AnimHashes`), `SimPoseInterpolator` (`Presentation.Interpolate(alpha)`).
- **Accessibility** (spec §23.8/23.9): `AccessibilitySettings` (JSON, clamped), `AccessibilityService` (change event, `ISettingsStore` seam
  for B1), `UiScaleApplier` (0.8–1.5 through the Canvas Scaler reference resolution), `HighContrastOutlineHook` (D-016 player outline toggle).
- `PresentationContext`: the one object presentation reads the simulation through. Run 2 added runtime injection (`SetDriver`,
  `SetRuntimePlayer/Target/Encounter/Practice`, `SetGameplayCamera`) because the driver lives in the additive Bootstrap scene (B1) and the
  player combatant is a plain class built by `PlayerController.Start` (B2) — neither can be a serialized cross-scene reference.

### 2. `Bellwrought.Diagnostics` (`Scripts/Diagnostics/`, `defineConstraints ["BELLWROUGHT_DEV"]`) — run 1
`DiagnosticsHub` (one ledger + audit ring), F1 `DiagnosticsOverlay` (tick/rate/hit-stop, player state + ticks-in-state, resources, guard
pressure, accepted presses with lag, event/handler/pool/voice counters, boss audit tail), F2 `CaptureMenu` (runs `ScenarioRunner`
in-process without quitting), F8 `FrameLab` (tick step, 1×/0.5×/0.25×/pause through `ICombatClockControl`, hurt/hit shapes + trajectories +
tracking arc on the gameplay camera, forced boss attacks through `IBossEncounter`, JSON + frame-strip export, baseline compare),
`DevMenuInput` (F1/F2/F8; polls the keyboard until the B3 Developer map is wired to it).

### 3. `Bellwrought.Capture` (`Scripts/Capture/`, `defineConstraints ["BELLWROUGHT_QA"]`) — run 1, reworked in run 2
- `ScenarioRunner`: contact (`FixedStepCapture`, one tick per rendered frame, frames per camera, analysis + record, exit 0/10/20/30), perf
  (`PerfRecorder` → perf.json + csv), memory (`MemoryRecorder` checkpoints + `.snap`); owns run termination (`-bw-exit-after-seconds`,
  B1 risk 10). **Run 2**: scripted/recorded input is injected for real through `PlayerController.SetInputSource` (B2) and restored at
  `Finish`; the scenario's weapon and starting pools are applied (`PlayerResources.SetPools`); `boss.aiFreeze` puts the Practice Effigy in
  Idle. The `IInputSourceHost` Contracts request from run 1 is withdrawn.
- `AnalysisWriter` (`bellwrought.contact-analysis/1`), `RecordWriter` (`bellwrought.capture-record/1` with the `BuildInfo` block),
  `EventLedger`, `ScenarioInvariants` (8 invariants; violations become frame flags), `ScenarioCatalog` (the 22 §26.4 names + JSON loading),
  `TimelineInputSource` / `ScriptedInputSource` (full-kit, idle, loop) / `RecordedInputSource` (`.bwrec`), `QaCommandLine` (§10 switches +
  `-bw-flip-frames`), `QaExit`, `FrameDumper` (`frames\<camera>\f_%05d.png`, async GPU readback), `CaptureCameraSet` (side/front34/hitbox/root),
  `CaptureHitShapeOverlay` + `GizmoLines`, `PerfRecorder` + `PerfStatistics`, `MemoryRecorder`, `JsonWriter`.
- **New in run 2: `LabSceneRoot`** — the scene-side binder for both QA scenes: resolves `GameFlow.Current.Driver` at Awake (order −2000),
  creates a standalone `SimulationDriver` when Bootstrap is absent (PlayMode tests / play-from-scene; warns that IGameFlow pause is
  unavailable), binds `CombatWorld`, `PracticeEffigy` (+ registers it with the kernel), `CameraRigRoot` (context Lab, lock target),
  `InputRig` (camera frame, aim origin, floor), `PlayerController.Bind(world, inputRig)`, the audio listener, and — in the first Update,
  after `PlayerController.Start` built the core — the player side (context player, lock target, soft body, camera observable, input id).
- Two real defects fixed in run 2, both found by compiling/executing rather than reading: (1) referencing `Bellwrought.Camera` made the simple
  name `Camera` resolve to that namespace inside `namespace Bellwrought.Capture` (7 CS0118) → `using Camera = UnityEngine.Camera;` inside the
  namespace block of the four files that use the type; (2) `AnalysisWriter.ToJson` wrote `"frames":,[…]` (a `Name` followed by `Raw`, each
  emitting a comma) — every analysis document would have failed the analyzer's schema check with exit 1; now `RawProperty`. `CONTACT_LATE` is
  additionally stamped on the frame where the late outcome lands, so frames / summary / analyzer counts agree (no mismatch rows).

### 4. Editor assemblies and generators (D-017; discovered by `ContentCommands.Regenerate`)
Three editor assemblies instead of the one the brief named, because a single `Bellwrought.Presentation.Editor` referencing the
DEV/QA-gated `Diagnostics`/`Capture` would itself have to be gated and the HUD/VFX/audio generators would vanish from a plain editor:

| Assembly (folder) | Constraints | Generators (order, `-bwOnly` name) → output |
|---|---|---|
| `Bellwrought.Presentation.Editor` (`Scripts/UI/Editor/`) | none | `GlyphTableGenerator` (100, `GlyphTable`) → `Prefabs/UI/GlyphTable.asset`; `AudioLibraryGenerator` (100, `AudioCueLibrary`) → `Audio/AudioCueLibrary.asset` from `Audio/Generated/manifest.json` (warns per binder cue id the manifest lacks, errors on duplicates) + `GeneratedAudioImportRules` (AssetPostprocessor: PCM, decompress-on-load, mono for `Audio/Generated/*`); `VfxPrefabGenerator` (200, `VfxPrefabs`) → `Art/VFX/Materials/vfx_{particles,line}_unlit.mat`, `Art/VFX/Prefabs/vfx_<Kind>.prefab` ×12, `Art/VFX/VfxLibrary.asset`; `HudPrefabGenerator` (200, `HudPrefab`) → `Prefabs/UI/hud_white.png` (4×4 sprite), `Prefabs/UI/Hud.prefab` (Canvas 1920×1080 match 0.5 + `UiScaleApplier` + `AccessibilityService` + `HudView` + `CaptionLine` + `PromptGlyphSlot`; A5 §7.1 pixel layout; legacy `Text` backend) |
| `Bellwrought.Capture.Editor` (`Scripts/Capture/Editor/`) | `BELLWROUGHT_QA` | `LabSceneBuilder` (shared layout, below) + `CaptureStageSceneGenerator` (300, `CaptureStageScene`) → `Scenes/CaptureStage.unity` (**no Diagnostics components**: QACapture compiles Diagnostics out and a DEV-only component would become a missing script and fail the Player.log scan) |
| `Bellwrought.Diagnostics.Editor` (`Scripts/Diagnostics/Editor/`) | `BELLWROUGHT_DEV`, `BELLWROUGHT_QA` | `CombatLabSceneGenerator` (300, `CombatLabScene`) → `Scenes/CombatLab.unity` = the lab + `Diagnostics` object (hub, F1 overlay, F2 menu, F8 Frame Lab, dev input) |

`LabSceneBuilder.Build` (both scenes): `Arena` — 28 m disc (`Cylinder`, dark floor material Y≈0.10 per D-016, box collider), reference
rings every 1 m (2 m rings thick, odd rings thin, ≥1.4:1 vs floor per A5 §3.3) + 30° radials, a 24-segment low perimeter
(`ArenaLow`) and four solid pillars at 9 m on the diagonals (`ArenaSolid`) — layers assigned only when TagManager defines them (warn
otherwise); `Lighting` — key `#FFE2B8` 1.4 at 42° from N-NW with soft shadows, fill `#9DB4D6` 0.55 from the camera side, rim `#E8F0FF`
0.8 opposite the key, flat dim ambient, no skybox/fog, `RenderSettings.sun`; `PostProcess` — global `Volume` with
`Art/VFX/Lab/LabVolumeProfile.asset` (Neutral tonemapping, bloom threshold 1.2 / intensity 0.25; an existing profile below 1.2 is
raised with a warning); prefabs **instantiated by path with warn-not-fail** (`Prefabs/Player/TheUnfinished.prefab`,
`Prefabs/Bosses/PracticeEffigy.prefab` at (0,0,1.7) facing the player, `Prefabs/Input/InputRig.prefab`, `Prefabs/Camera/CameraRig.prefab`,
`Prefabs/UI/Hud.prefab`; a fallback camera at the spec pose keeps the scene visible when the camera rig is missing); `Combat`
(`CombatWorld` with `Data/Weapons/rules/CombatRules.asset` set through `SerializedObject`); `Presentation` (`PresentationContext`,
`AudioRouter` + library + listener, `CombatAudioBinder`, `VfxPoolService` + library, `CombatVfxBinder`); `Capture` (`ScenarioRunner`,
`FrameDumper`, `CaptureCameraSet` with `Cam_side` (orthographic elevation), `Cam_front34` (35° three-quarter), `Cam_hitbox` (the spec
gameplay pose: pitch 52°, yaw 45°, 17 m, FOV 28), `Cam_root` (top-down orthographic) — all disabled until a scenario captures them, UI
layer culled, post-processing off — `CaptureHitShapeOverlay`, `PerfRecorder`, `MemoryRecorder`); `LabRoot` (`LabSceneRoot`, first
sibling). Bootstrap is never duplicated: no `SimulationDriver`, `GameFlow` or `EventSystem` in either scene; the driver arrives through
`LabSceneRoot` at runtime, matching the B1 additive-load pattern.

### 5. Procedural SFX — `Tools/audio/synth_sfx.py` (numpy only; `uv run --python 3.13 --with numpy python Tools/audio/synth_sfx.py`)
51 cue ids (exactly the ids `CombatAudioBinder` can emit, cross-checked by reflection in the generator and by `AudioManifestTests`),
99 WAV files, 53.7 s of audio, 5.2 MB, 48 kHz / 16-bit / mono, peak −6 dBFS, into `Assets/Bellwrought/Audio/Generated/` + `manifest.json`
(`bellwrought.audio-manifest/1`). Deterministic: every file is rendered from `default_rng(seed ^ fnv1a(cue id) ^ variant)`; the same seed
reproduces byte-identical files. Recipes follow A5 §6.3 (inharmonic metal partials, additive bells with detuned partials incl. cracked and
incomplete variants, FFT-swept cloth swishes, modal wood/root/glass, formant-noise vocalizations, hoof compression, chain grains, the
58.6/62.5 Hz undeflectable pulse with 7 Hz tremolo, Toll partials 110/220/264/440). Filtering is FFT-based (no scipy).
`--list`, `--only <prefix>`, `--seed`, `--sample-rate`, `--out`.

### 6. Tests (three new test assemblies; names per `Docs/QA_MATRIX.md`)
`Bellwrought.Tests.EditMode.Presentation` (Editor, `UNITY_INCLUDE_TESTS`): `HudModelTests` (7: player pools / clamping / guard-break + state
+ death / target health-Break-phase / other owners ignored / owner adoption / Dispose releases all 16 handlers), `AudioMixMathTests` (2),
`AudioSnapshotTableTests` (1), `AudioCueLibraryTests` (1), `PresentationCueLogTests` (1), `AudioManifestTests` (1: manifest schema, every
binder cue defined, every file on disk, buses valid), `AccessibilitySettingsTests` (3: JSON round trip + garbage → defaults, clamp, service
Changed/store/clamp), `GlyphAndAnimTableTests` (2: 22 default glyph rows cover 11 actions × 2 schemes; 35 player / 12 boss hashes distinct).
`Bellwrought.Tests.PlayMode.Presentation` (`UNITY_INCLUDE_TESTS`; refs Combat/Player/Bosses for P29): **P25 `PauseTests.SuppressesCombat`**
(real `GameFlow` + `SimulationDriver` in a Bootstrap-shaped object with the save root redirected through `RuntimeCli.OverrideArgumentsForTests`,
a swinging Practice Effigy on the BossBrains phase, `AudioRouter`/`CombatAudioBinder`/`HudModel` subscribed: pause refused on Title, allowed
in CombatLab; `SetPaused(true)` → driver paused, Rate 0, `Time.timeScale` 0, `ControlLock(Pause)` delivered on the per-frame flush, Pause
snapshot; over 40 real frames no tick, no `ISimulationStep`, no telegraph, no swing, no HUD version change; resume → `ControlReturn(Pause)`,
Combat snapshot, ticks advance; toggle; a scene request releases pause), **P28 `PoolTests.PoolsReset`** (prewarm, growth to the cap, refusal
beyond it, `ResetAll` returns every live cue reset — not playing, age 0, no particles, ring cleared, parked inactive — respawn reuses instances,
finished cues auto-release, `Clear`/`Initialize` rebuild), **P29 `AllocationTests.CombatSteadyState_ZeroAllocMedian`** (real driver +
`CombatWorld` + `PlayerController` from the in-memory attack catalog + swinging effigy + scripted light attacks + HUD/audio/VFX binders;
4 s warmup then 600 ticks stepped through `SimulationDriver.Advance` inside one frame; per-tick managed bytes via
`GC.GetAllocatedBytesForCurrentThread` (self-verified; falls back to the `GC.Alloc` profiler recorder) — median must be 0; logs p95/max and the
first offending ticks), `AudioRouterTests` (3: snapshot blends over real seconds and the pause low-pass; ducks; unknown cues counted).
`Bellwrought.Tests.PlayMode.Capture` (`UNITY_INCLUDE_TESTS` + `BELLWROUGHT_QA`): `AnalysisWriterTests` (3: full schema walk with a strict
JSON reader — header keys/types, `tickHz` 60, strictly increasing ticks, `hitEvents` with `attackInstanceId`/`target`, `visibleContact.detected`,
`contactTick`/`contactToOutcomeTicks`, per-frame flags, summary — plus the DOUBLE_HIT + CONTACT_LATE case, the clean pass case, and AUDIO/VFX
drift probes; both cases write samples for the Python analyzer), `RecordWriterTests` (2), `QaCommandLineTests` (2), **E26
`ScenarioDefinitionTests.AllNamedScenariosExistAndValidate`** (+ JSON round trip), `ScenarioInvariantTests` (4), `TimelineInputSourceTests`
(6: same script → identical intent stream and hash; span capacity preserves order; `.bwrec` round trip stable and replays identically;
held rows; loop/idle; drain against the real `CombatClock`), `PerfStatisticsTests` (1), `RecorderJsonTests` (2: perf.json and memory.json
keys), `FrameDumperTests` (1: `frames\side\f_00000.png` / `f_00001.png` written, camera enabled only while capturing).

### 7. Wrapper contract verification (B1 `_capture_common.ps1`, `run_performance_capture.ps1`, `run_memory_capture.ps1`)
| B1 assumption | B6 implementation | Verdict |
|---|---|---|
| frames under `-bw-out` as `frames\<camera>\f_%05d.png` (ffmpeg `-start_number 0`) | `FrameDumper.FramePath` → `<out>\frames\<camera>\f_00000.png…` (0-based, lowercase camera names; `gameplay` = `ScreenCapture` with HUD, review cams via their own RenderTextures) | match (tested by `FrameDumperTests`) |
| `*.analysis.json` anywhere under `-bw-out` | `<out>\<scenario>.analysis.json` | match (validated by `contact_analyzer.py`, see Evidence) |
| `*.record.json` or `record.json`, merged then overridden by the wrapper | `<out>\<scenario>.record.json`; the wrapper replaces my `runner` block with its own → the per-run `ticks`/`frames` are also written top-level so they survive the merge | match; **documented divergence**: `runner.ticks/frames` are lost after the merge, top-level `ticks`/`frames` remain |
| runner exit 0 pass / 10 flags / 20 timeout / 30 exception | `QaExit` — 0 pass, 10 `!ContactPass`, 20 contact scenario hit `-bw-exit-after-seconds` before `durationTicks`, 30 unknown scenario or any Error/Exception/Assert logged during the run | match |
| perf.json `frameMedianMs, frameP95Ms, mainThreadMedianMs, gpuMedianMs, gcBytesPerFrameMedian` (+ `frames`) | all present (`PerfRecorder.SummaryJson`); `gpuMedianMs` is JSON `null` when `FrameTimingManager` returns nothing → the wrapper reports MISSING and fails at 1080p, which is the right outcome (Frame Timing Stats must be ON — B1's QACapture profile sets it) | match |
| memory.json `checkpoints[] {id, gcUsedMB, totalUsedMB, totalReservedMB}`; ≥ 2 `.snap` in `-bw-memory-snapshot-dir` | ids `CP0..CP10` (CP2 baseline, CP6/8/9/10 read by the wrapper), those keys plus `systemUsedMB`, `eventHandlers`, `vfxLive`, `vfxFree`, `snapshot`, `snapshotOk`; `.snap` at CP2, CP6, CP10 | match; **divergence**: F1 has no hub/boss scenes, so checkpoints are spread evenly over the Lab run instead of the A6 §6.3 hub walk (ids/math unchanged) |
| `-bw-exit-after-seconds` honoured by somebody | `ScenarioRunner.Update` → `Finish` → `Application.Quit(code)` (Editor: log only) | match |
| `-bw-profile-raw` (perf wrapper `-ProfileRaw`) | not parsed (lands in `QaCommandLine.Unknown`); no raw profiler dump is written | **not implemented** (risk 12) |
| `[Boot] Title ready` | B1 `GameFlow` | not mine; unchanged |
| scenario route `player-*` → CombatLab | QACapture builds have no CombatLab → no runner loads | **gap** (request 1) |

## Files changed
All paths under `C:\PFS\projects\bellwrought\`; every file is untracked in git (nothing of B6 was committed before this run). "run 1" = written
in the first run and unchanged; "run 2 mod" = written in run 1 and modified in this run; "new" = created in this run. No `.meta` files were
written anywhere.
- Assets/Bellwrought/Scripts/UI/Bellwrought.Presentation.asmdef (run 1)
- Assets/Bellwrought/Scripts/UI/PresentationContext.cs (run 2 mod: runtime injection API)
- Assets/Bellwrought/Scripts/UI/PresentationCueLog.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Accessibility/{AccessibilityService, AccessibilitySettings, HighContrastOutlineHook, UiScaleApplier}.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Animation/{AnimHashes, PlayerAnimationDriver, SimPoseInterpolator, TargetAnimationDriver}.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Audio/{AudioBus, AudioCueLibrary, AudioMixMath, AudioRouter, AudioSnapshotTable, CombatAudioBinder}.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Hud/{GlyphTable, HudModel, HudText}.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Hud/{HudView, CaptionLine, PromptGlyphSlot}.cs (run 2 mod: `SetContext`)
- Assets/Bellwrought/Scripts/UI/VFX/{CombatVfxBinder, VfxCue, VfxKind, VfxLibrary, VfxPoolService}.cs (run 1)
- Assets/Bellwrought/Scripts/UI/Editor/Bellwrought.Presentation.Editor.asmdef (new)
- Assets/Bellwrought/Scripts/UI/Editor/{PresentationEditorPaths, GlyphTableGenerator, AudioLibraryGenerator, VfxPrefabGenerator, HudPrefabGenerator}.cs (new)
- Assets/Bellwrought/Scripts/Diagnostics/Bellwrought.Diagnostics.asmdef (run 1)
- Assets/Bellwrought/Scripts/Diagnostics/{CaptureMenu, DevMenuInput, DiagnosticsHub, DiagnosticsOverlay, FrameLab}.cs (run 1)
- Assets/Bellwrought/Scripts/Diagnostics/Editor/Bellwrought.Diagnostics.Editor.asmdef (new)
- Assets/Bellwrought/Scripts/Diagnostics/Editor/CombatLabSceneGenerator.cs (new)
- Assets/Bellwrought/Scripts/Capture/Bellwrought.Capture.asmdef (run 2 mod: + Combat, Player, Bosses, Input, Camera, Unity.InputSystem, Unity.Cinemachine)
- Assets/Bellwrought/Scripts/Capture/ScenarioRunner.cs (run 2 mod: input injection through PlayerController, scenario pools/weapon, effigy freeze, `BindActors`)
- Assets/Bellwrought/Scripts/Capture/AnalysisWriter.cs (run 2 mod: frames comma bug, per-frame CONTACT_LATE)
- Assets/Bellwrought/Scripts/Capture/RecordWriter.cs (run 2 mod: top-level `ticks`/`frames`)
- Assets/Bellwrought/Scripts/Capture/{CaptureCameraSet, CaptureHitShapeOverlay, FrameDumper}.cs (run 2 mod: `using Camera = UnityEngine.Camera;` inside the namespace)
- Assets/Bellwrought/Scripts/Capture/{EventLedger, GizmoLines, JsonWriter, MemoryRecorder, PerfRecorder, PerfStatistics, QaCommandLine, QaExit, ScenarioCatalog, ScenarioInvariants, TimelineInputSource}.cs (run 1)
- Assets/Bellwrought/Scripts/Capture/LabSceneRoot.cs (new)
- Assets/Bellwrought/Scripts/Capture/Editor/Bellwrought.Capture.Editor.asmdef (new)
- Assets/Bellwrought/Scripts/Capture/Editor/{LabSceneBuilder, CaptureStageSceneGenerator}.cs (new)
- Assets/Bellwrought/Tests/EditMode/Presentation/Bellwrought.Tests.EditMode.Presentation.asmdef (new)
- Assets/Bellwrought/Tests/EditMode/Presentation/{HudModelTests, AudioAndVfxDataTests, AccessibilityAndTableTests}.cs (new)
- Assets/Bellwrought/Tests/PlayMode/Presentation/Bellwrought.Tests.PlayMode.Presentation.asmdef (new)
- Assets/Bellwrought/Tests/PlayMode/Presentation/{PauseTests, PoolTests, AllocationTests, AudioRouterTests}.cs (new)
- Assets/Bellwrought/Tests/PlayMode/Capture/Bellwrought.Tests.PlayMode.Capture.asmdef (new)
- Assets/Bellwrought/Tests/PlayMode/Capture/{AnalysisWriterTests, RecordAndCliTests, InvariantAndTimelineTests, RecorderAndDumperTests}.cs, Support/MiniJson.cs (new)
- Assets/Bellwrought/Audio/Generated/manifest.json + 99 `*.wav` (new, generated; 5.2 MB — exported WAV is repo-allowed per WAVE_B_RULES §1)
- Tools/audio/synth_sfx.py (new)
- Docs/WaveB/B6_presentation_capture_report.md (this file)
- Not touched: `Scripts/Contracts`, `Scripts/Core`, `Scripts/Editor`, other agents' folders, `Packages/`, `ProjectSettings/`, `Settings/*`,
  `Docs/**` other than this file, `.gitignore`, any `.meta`. Gitignored side effects: `Logs\offline\b6\*` (DLLs, rsp, compile logs, offline test
  logs, analyzer reports, sample JSON), `Logs\compile_offline_*.log`. Scratch (outside the repo): `<scratchpad>\b6\runner\` (offline NUnit
  runner), `<scratchpad>\b6\verify_wavs.py`, `%TEMP%\bellwrought-tests\*.json`.

## Commands run
- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Diagnostics -OutDir Logs\offline\b6 -WarnAsError`
  — first pass **exit 1**: `Bellwrought.Capture` 7 × CS0118 (`Camera` is a namespace) after adding the `Bellwrought.Camera` reference; fixed;
  second pass **exit 0** (Contracts, Core, Presentation, Combat, Player, Bosses, Input, Camera, Capture, Diagnostics all `errors 0 warnings 0`).
- `… -Assembly Bellwrought.Diagnostics.Editor -OutDir Logs\offline\b6 -WarnAsError` — first pass **exit 1**: `Bellwrought.Presentation.Editor`
  3 × CS1503 (`Image` passed where `Transform` expected in `HudPrefabGenerator`); fixed; second pass **exit 0** (+ Editor,
  Presentation.Editor, Capture.Editor, Diagnostics.Editor `0/0`).
- `… -Assembly Bellwrought.Tests.EditMode.Presentation | Bellwrought.Tests.PlayMode.Presentation | Bellwrought.Tests.PlayMode.Capture -OutDir Logs\offline\b6 -WarnAsError`
  (sequential; they share the output folder) — each **exit 0**, `errors 0 warnings 0`. The Capture test assembly was recompiled twice more after
  the two `AnalysisWriter` changes (exit 0 both times).
- Final chain (all four leaf assemblies above, `-WarnAsError`, then the offline runner, then the analyzer) — see Evidence for the log paths.
- `uv run --python 3.13 --with numpy python Tools/audio/synth_sfx.py --list` — 51 cues, 99 files. `… synth_sfx.py` — first run crashed on
  `player.guard_break` (0.5 s shatter added to a 0.7 s buffer; fixed with a fit-to-length helper); second run
  `WROTE 99 wav file(s) for 51 cue(s), 53.7 s of audio, seed 1234, 48000 Hz`.
- `uv run --python 3.13 python <scratchpad>\b6\verify_wavs.py` — `wavs 99 seconds 53.7 cues 51 schema bellwrought.audio-manifest/1 peakSample 16422 peakDbfs -6.0`, `bad format 0 missing files 0 duplicate ids 0`.
- Offline NUnit runner (scratch, `dotnet build -c Release` with the system .NET SDK 10.0.203, referencing Unity's `nunit.framework.dll` 2.0.5
  unity-custom and `UnityEngine.CoreModule.dll`; `Debug.unityLogger.logHandler` redirected to the console):
  `dotnet Runner.dll Logs\offline\b6\<TestAssembly>.dll --dirs "<Logs\offline\b6>;<Editor\Data\Managed\UnityEngine>;<Library\ScriptAssemblies>;<nunit dir>"`
  for the three test DLLs. First pass found the two defects above (frames comma → `FormatException: unexpected character at 380`;
  a test with non-contiguous ticks tripping `TickMonotonic`); both fixed; final pass below.
- `uv run --python 3.13 python Tools\analyze\contact_analyzer.py --analysis %TEMP%\bellwrought-tests\analysis-writer-sample.json --report Logs\offline\b6\analysis-writer-sample.report.md --json-out …summary.json`
  and the same for `analysis-writer-clean.json` — results in Evidence.
- `git status --short` (read-only orientation only; no git write command was run). `Get-Process`-style checks: no Unity launched by B6.

## Evidence
- `Logs\offline\b6\Bellwrought.Presentation_compile.log`, `Bellwrought.Capture_compile.log`, `Bellwrought.Diagnostics_compile.log`,
  `Bellwrought.Presentation.Editor_compile.log`, `Bellwrought.Capture.Editor_compile.log`, `Bellwrought.Diagnostics.Editor_compile.log`,
  `Bellwrought.Tests.EditMode.Presentation_compile.log`, `Bellwrought.Tests.PlayMode.Presentation_compile.log`,
  `Bellwrought.Tests.PlayMode.Capture_compile.log` — each `errors 0; warnings 0` with `-warnaserror+` in the response file beside it
  (dependency logs for Contracts/Core/Combat/Player/Bosses/Input/Camera/Editor are in the same folder). Proves every file I own compiles
  against the real 6000.3.21f1 module DLLs and package assemblies (UnityEngine.UI, Unity.TextMeshPro, Unity.InputSystem, Unity.Cinemachine,
  URP Core/Universal runtime, TestRunner, nunit) with the Editor's Roslyn, zero warnings.
- `Logs\offline\b6\offline_tests_Bellwrought.Tests.PlayMode.Capture.log` — `pass 17, fail 0, needs-editor 3`;
  `offline_tests_Bellwrought.Tests.EditMode.Presentation.log` — `pass 12, fail 0, needs-editor 6`;
  `offline_tests_Bellwrought.Tests.PlayMode.Presentation.log` — `pass 0, fail 0, needs-editor 2` (P25/P28/P29 are `[UnityTest]` coroutines and
  are not executable outside Unity; the runner lists which tests it could not run and why). Proves the pure logic (HUD model, audio math,
  snapshot table, cue log, clamping, analysis document, invariants, catalog, CLI, timeline determinism, percentile math, exit codes) behaves as
  asserted, not just compiles.
- `Logs\offline\b6\analysis-writer-sample.json` + `analysis-writer-sample.report.md` + `.summary.json` — the document written by
  `AnalysisWriter` for the DOUBLE_HIT case, validated by the real analyzer: `ANALYSIS player-vigil-full-kit frames=10 hits=2 flags=2
  (CONTACT_LATE=1, DOUBLE_HIT=1)`, **exit 10**, no "Flag source mismatches" section (frames, summary and analyzer agree).
  `analysis-writer-clean.json` + report — `frames=70 hits=3 flags=0`, **exit 0**. Proves the runner's analysis schema is the one the wrapper
  gate consumes, including the ±1 tick rule and the one-hit-per-instance rule.
- `Assets\Bellwrought\Audio\Generated\manifest.json` + 99 WAVs (verified 48 kHz/16-bit/mono, peak −6.0 dBFS, all files present, no duplicate ids).
- Not evidence (explicitly): no Unity import, no `.meta`, no generator run, no scene or prefab exists on disk, no Test Framework XML, no
  capture, no MP4/strip, no perf/memory run. "Compiles offline + pure tests pass on plain .NET + analyzer accepts the document" is the
  strongest claim made here.

## Remaining risks
1. **Nothing Unity-side is verified.** First licensed actions for root, in order: import (`open_editor.ps1 -Batch`; 88 new files + 6 asmdefs;
   expect `.meta` generation and the WAV imports through `GeneratedAudioImportRules`); make the **Development** profile active before
   `regenerate_unity_content.ps1` (the scene generators live in `BELLWROUGHT_QA`/`BELLWROUGHT_DEV`-gated editor assemblies and do not
   exist otherwise — the content report will list at most the four Presentation.Editor generators); run the generators after B2/B3/B5's
   (orders 100/200 before my 300; missing prefabs are warnings and the scenes are still produced); `run_editmode_tests.ps1` (expect 18 in
   `Bellwrought.Tests.EditMode.Presentation`); `run_playmode_tests.ps1` with graphics (expect 8 in `.PlayMode.Presentation`, 22 in
   `.PlayMode.Capture` — the latter only with `BELLWROUGHT_QA` active); then `build_windows.ps1 -Profile Development` and
   `capture_combat_lab.ps1 -Exe <Development exe>` (see risk 2 for QACapture).
2. **QACapture route gap** (request 1): `player-*` → `CombatLab`, absent from QACapture → the wrappers time out (exit 4) against a QACapture
   build. Development builds capture fully (CombatLab has the runner + review cameras).
3. **E24 will fail on my asmdef** until B1's `AssemblyReferenceTests.RuntimeAllowed[Presentation]` lists `UnityEngine.UI` and
   `Unity.TextMeshPro` as SHARED_CONTRACTS §9 does (request 2). Capture's new references (Combat/Player/Bosses/Input/Camera/InputSystem/
   Cinemachine) are allowed by both §9 ("all runtime") and the test.
4. **TMP Essential Resources are not imported** (`Assets/TextMesh Pro` absent) — `HudText` uses the legacy uGUI `Text` with `LegacyRuntime.ttf`;
   D-015 fonts (Alegreya SC / Inter) are not in the project yet. Swapping to TMP touches only `HudText.Bind` + the prefab generator (request 3).
5. **Layers/rendering layers missing** (`ArenaSolid`, `ArenaLow`, `CameraCollision`; `Characters`, `Player`, `FloorCues`): the arena geometry
   stays on Default (motor/melee wall queries see nothing; camera deoccluder empty); the rim light is not layer-masked; the D-016 full-screen
   outline pass does not exist (`HighContrastOutlineHook` only flips the global shader float). Request 3.
6. **P29 is a real gate on B2/B5 code too**: any per-tick managed allocation in Combat/Player/Bosses fails it (the message lists the first
   offending ticks). `GC.GetAllocatedBytesForCurrentThread` is self-verified at test start (a known allocation must register); the profiler
   `GC.Alloc` recorder is the fallback. Unverified until Unity runs it.
7. **P25 relies on the public GameFlow route** (Boot → Title → `RequestScene(CombatLab)` without content scenes); it redirects the save root
   with `RuntimeCli.OverrideArgumentsForTests` so the real `settings.json` is never touched. If root's Bootstrap/scene list changes the Title
   behaviour, adjust the wait loops (120-frame guards).
8. **`SimulationDriver.pauseOnFocusLoss`** (B1) is private and defaults on: a capture window that never gains focus freezes the simulation and
   the scenario times out. Request 4 asks for a QA seam; until then run captures on a focused desktop session.
9. `ScenarioPlayer.invulnerable` and `ScenarioPlacement` (arena anchors) have no seam: the player has no invulnerability control and no
   `IPracticeScenario` exists in the Lab, so actors keep their generated placement (player at origin facing +Z, effigy at (0,0,1.7)). Noted in the
   runner's warnings/notes (request 5).
10. **Offline compile ≠ Unity compile** (D-018): asmdef auto-references, analyzers and the exact define set are approximated; URP/Cinemachine
    runtime behaviour (volume profile sub-assets, `GetUniversalAdditionalCameraData` on generated cameras, particle material keywords set as raw
    properties) is API-verified against 17.3.0 / 3.1.7 metadata, not observed.
11. **Review-camera `hitbox` uses the spec pose** (pitch 52°, yaw 45°, 17 m) rather than mirroring the live Cinemachine camera; if the B3 rig
    frames differently in practice the hitbox view will not overlap the gameplay view exactly (still a valid review angle).
12. `-bw-profile-raw` (perf wrapper `-ProfileRaw`) is not implemented; the switch lands in `QaCommandLine.Unknown`.
13. Memory loop checkpoints are spread over the Lab run (no hub/boss scenes in F1); the A6 §6.3 scene walk and the leak probes of §6.5 other
    than event handlers / VFX pool counts are F2+.
14. `AudioRouter` snapshot moves use `Time.unscaledDeltaTime` (real time by contract); AudioSources themselves freeze under `Time.timeScale = 0`,
    so the Pause snapshot is audible only on the UI bus — intended, documented in the file header.
15. VFX prefabs are placeholders (default billboard particles + line rings, additive URP particle-unlit material set through raw properties);
    the material keyword state is re-derived by URP on first inspection — if it renders opaque, open the material once in the Inspector.
16. `DevMenuInput` polls `Keyboard.current` directly (dev tooling); B3's Developer action map is the intended source once root wires the
    rig's `EnableDeveloperMap()` into the Lab.
17. 5.2 MB of generated WAV in the repo (regenerable from the script); if root prefers Q: for audio too, the manifest/paths are the only thing to move.
18. The `hitbox`/`root` overlay draws through `GizmoLines.Render()` on the review cameras only; the F8 Frame Lab attaches it to the gameplay
    camera on demand — unverified under URP's render graph (compiled against `RenderPipelineManager` callbacks).

## Shared-contract change requested
1. **`Scripts/Core/ScenePaths.cs` / `GameFlow` (B1; blocks the capture gate in QACapture builds).** Replace the QA route with:
   `public static string ForScenario(string scenarioName, bool captureRequested)` — `player-*` → `CaptureStage` when `captureRequested`
   (i.e. `RuntimeCli.Has(PlayerCli.Capture)`) or when `SceneUtility.GetBuildIndexByScenePath(CombatLab) < 0`, else `CombatLab`; `morrowfang-*`
   → the arena; everything else stays on the title. Minimal alternative: `player-*` → `CaptureStage` always (CombatLab is reached from the
   hub/dev menu, not from `-bw-scenario`).
2. **`Tests/EditMode/Core/AssemblyReferenceTests.cs` (B1):** `{ Presentation, new[] { Contracts, CoreAsm, "UnityEngine.UI", "Unity.TextMeshPro" } }`
   per SHARED_CONTRACTS §9. Document in §9 that `Bellwrought.Capture` references Combat, Player, Bosses, Input, Camera, Unity.InputSystem and
   Unity.Cinemachine (it is "all runtime" already), and add the rows `Bellwrought.Presentation.Editor` (no constraints),
   `Bellwrought.Capture.Editor` (`BELLWROUGHT_QA`), `Bellwrought.Diagnostics.Editor` (`BELLWROUGHT_DEV;BELLWROUGHT_QA`).
3. **`ProjectSettings` / `Settings/*` (root):** (a) import TMP Essential Resources and create the D-015 font assets (`Assets/TextMesh Pro`,
   Alegreya SC + Inter SDF atlases) — then switch `HudText` to TMP; (b) `TagManager.asset`: user layers `ArenaSolid`, `ArenaLow`,
   `CameraCollision` (B3 asked too) and rendering layers `Characters`, `Player`, `FloorCues`; (c) `Settings/PC_Renderer.asset`: the D-016
   Full Screen Pass outline feature + the player inverted-hull pass (the hook only toggles `_BwPlayerOutline`).
4. **`Scripts/Core/SimulationDriver.cs` (B1):** `public void SetPauseOnFocusLoss(bool enabled)` (or `[SerializeField] pauseOnFocusLoss = false`
   under `BELLWROUGHT_QA`) so `ScenarioRunner` can disable focus pausing for the duration of a run.
5. **Contracts / B2 / B5:** a player invulnerability seam for `ScenarioPlayer.invulnerable` (e.g. `IPracticeCombatant.SetInvulnerable(bool)` on
   `PlayerCombatant`), and an `IPracticeScenario` implementation for the Lab (arena anchors `center|edge.*|corner.*` → positions) — the runner
   already calls `Load/SetSeed/SuppressAutonomy` when one is wired.
6. **SHARED_CONTRACTS §10 (documentation):** `-bw-flip-frames 0|1` (runner extension: overrides the readback row order; default follows
   `SystemInfo.graphicsUVStartsAtTop`) and `-bw-profile-raw <path>` (accepted by the perf wrapper, not yet implemented by the runner).
7. **SHARED_CONTRACTS §11 (documentation):** adopt Appendix A below as the runner ↔ wrapper contract, including the
   `record.json` merge rule (the wrapper's `runner` block replaces the runner's; `ticks`/`frames` are top-level) and the perf/memory keys.
8. **`Docs/QA_MATRIX.md` (documentation):** E26 `ScenarioDefinitionTests.AllNamedScenariosExistAndValidate` is implemented in
   `Bellwrought.Tests.PlayMode.Capture` (the catalog lives in the QA-gated runtime assembly; the test is a plain `[Test]`), and the P25/P28/P29
   rows now have implementing names `PauseTests.SuppressesCombat`, `PoolTests.PoolsReset`, `AllocationTests.CombatSteadyState_ZeroAllocMedian`
   in `Bellwrought.Tests.PlayMode.Presentation`.
9. **`Docs/WAVE_B_RULES.md` (documentation, optional):** note that a domain editor assembly whose runtime assembly carries `defineConstraints`
   must carry the same constraints (Capture.Editor / Diagnostics.Editor pattern), and that generating the QA scenes needs the Development
   profile active in the Editor.

## Appendix A — output schemas (what the runner writes; the wrappers consume exactly these)
`<out>\<scenario>.analysis.json` — `bellwrought.contact-analysis/1` (abbreviated; every number is invariant-culture, ≤ 4 decimals):
```json
{"schema":"bellwrought.contact-analysis/1",
 "header":{"buildHash":"git:0123456","buildProfile":"QACapture","unity":"6000.3.21f1","scenario":"player-vigil-full-kit","seed":1,"tickHz":60,
           "resolution":[1920,1080],"quality":"High","inputDevice":"script","cameras":["gameplay","side","front34","hitbox","root"],
           "startedUtc":"2026-09-05T00:00:00Z","contactMethod":"simContact"},
 "frames":[{"tick":3,"t":0.05,"hitStop":{"active":false,"ticksRemaining":0},
            "player":{"state":"Light1","stateTick":2,"attackIdHash":0,"stamina":100,"health":100,"toll":0},
            "boss":{"state":"Dormant","phase":1,"attackIdHash":0,"branchSelectedTick":-1,"tellStartTick":-1,"health":-1,"break":0},
            "visibleContact":{"detected":true,"attackInstanceId":4294967297,"target":"practice_effigy","method":"simContact","point":[0,1.1,1.2],"surface":"iron","tickFraction":0.4},
            "audioEvents":[{"cue":"impact.iron","tick":3}],"projectiles":{"active":0,"peakSoFar":0},"flags":[]},
           {"tick":4,"t":0.0667,"hitStop":{"active":false,"ticksRemaining":0},
            "hitEvents":[{"attackInstanceId":4294967297,"target":"practice_effigy/body","surfacePoint":[0,1.1,1.2],"normal":[0,0,-1],"material":"iron",
                          "healthDamage":12,"breakDamage":8,"guarded":false,"perfect":false,"contactTick":3,"contactToOutcomeTicks":1}],
            "hitStopRequests":[0.05],"projectiles":{"active":0,"peakSoFar":0},"flags":[]}],
 "summary":{"contactPass":true,"flags":{"CONTACT_LATE":0,"CONTACT_EARLY":0,"AUDIO_DRIFT":0,"VFX_DRIFT":0,"HITSTOP_DRIFT":0,"DOUBLE_HIT":0,"GHOST_HIT":0,"MISS_THROUGH":0,"BRANCH_SWITCH":0,"TRACK_ACTIVE":0},
            "hits":1,"hitsWithContact":1,"meanContactDeltaTicks":1,"maxAbsContactDeltaTicks":1,"contactToOutcome":{"count":1,"meanTicks":1,"maxTicks":1},
            "frames":10,"audioProbe":true,"vfxProbe":false}}
```
Optional per-frame blocks appear only when non-empty: `activeHitboxes[] {owner, attackIdHash, attackInstanceId, shape:"capsule", a, b, radius, activeWindowTick}`,
`hurtboxes[] {owner, id, shape, a, b, radius, material}` (on contact frames), `rejected[] {attackInstanceId, target, reason}`, `vfxEvents[]`,
`cameraRequests[] {category, trauma}`, `telegraphs[] {attackIdHash, branchSelectedTick, cueId, tag}`. The `player`/`boss` blocks are written on
eventful frames and every 10th tick. Flags per frame: invariant flags (`DOUBLE_HIT`, `BRANCH_SWITCH`, `HITSTOP_DRIFT`, `INVARIANT_*`) and
`CONTACT_LATE` on the outcome frame; `AUDIO_DRIFT`/`VFX_DRIFT` are summary-only (computed at Finalize from the cue logs, only when the probe
saw at least one cue). `visibleContact.method` is `simContact` (the `HitContact` tick) until a render-socket probe exists — so today the ±1
tick rule measures the resolver's contact→outcome deferral, exactly as the run-1 header comment states.

`<out>\<scenario>.record.json` — `bellwrought.capture-record/1` (the wrapper adds `captureId`, `exeSha256`, `files`, its own `runner` block, `capturedUtc`, `operator`):
```json
{"schema":"bellwrought.capture-record/1",
 "buildInfo":{"commit":"0123456abcdef","dirty":false,"profile":"QACapture","defines":"BELLWROUGHT_QA;BELLWROUGHT_CAPTURE","unityVersion":"6000.3.21f1","builtUtc":"2026-09-05T10:00:00Z","version":"0.1.0"},
 "buildHash":"git:0123456abcdef","unity":"6000.3.21f1","buildProfile":"QACapture","scene":"CaptureStage","scenario":"player-vigil-full-kit","seed":1,
 "resolution":[1920,1080],"quality":"High","inputDevice":"script","frameRate":{"mode":"fixedStep60","measuredMedianMs":null},
 "debugState":{"overlays":["hitbox","root"],"invincible":false,"slowmo":1,"aiFreeze":true},"cameras":["gameplay","side","front34","hitbox","root"],
 "ticks":1500,"frames":1500,"runner":{"ticks":1500,"frames":1500,"exitCode":0,"status":"pass","analysis":"player-vigil-full-kit.analysis.json"},
 "startedUtc":"…","finishedUtc":"…","operator":"agent:B6-runner"}
```
`-bw-perf-json` — `bellwrought.perf/1` (+ `<same>.csv` with `sample,frameMs,mainMs,gpuMs,gcAllocB,gcAllocCount,totalUsedMB`):
```json
{"schema":"bellwrought.perf/1","scenario":"morrowfang-phase2-all-attacks","seed":1234,"resolution":[1920,1080],"frameTimingAvailable":true,"warmupSeconds":10,
 "frames":10200,"framesSeen":10800,"frameMedianMs":8.1,"frameP95Ms":11.9,"frameP99Ms":14.2,"frameMaxMs":31.5,"mainThreadMedianMs":6.4,"mainThreadP95Ms":9.8,
 "gpuMedianMs":5.2,"gpuP95Ms":7.9,"gcBytesPerFrameMedian":0,"gcBytesPerFrameP95":0,"gcBytesPerFrameMax":4096,"gcAllocCountMedian":0,"totalUsedMBMedian":612.4,
 "vSyncCount":0,"targetFrameRate":-1,"fullScreenMode":"ExclusiveFullScreen","graphicsDevice":"Direct3D11","startedUtc":"…","finishedUtc":"…"}
```
`-bw-perf-json` in memory mode — `bellwrought.memory/1`:
```json
{"schema":"bellwrought.memory/1","scenario":"memory-30-minute","seed":1,"totalSeconds":1910,"snapshotDir":"…\\snapshots_…","startedUtc":"…","finishedUtc":"…","completed":true,
 "checkpoints":[{"id":"CP2","atSeconds":403.1,"gcUsedMB":41.2,"totalUsedMB":598.7,"totalReservedMB":812.0,"systemUsedMB":1210.3,"eventHandlers":143,"vfxLive":0,"vfxFree":40,
                 "snapshot":"…\\memory-30-minute_CP2.snap","snapshotOk":true}]}
```
`Audio/Generated/manifest.json` — `bellwrought.audio-manifest/1`: `{schema, generator, seed, sampleRate, bitDepth, peakDbfs, cues[] {id, bus, files[], gainDb, gainJitterDb,
pitchJitterSemitones, maxVoices, cooldownTicks, loop}}`. `.bwrec` — `bellwrought.input-record/1`: `{schema, seed, rows[] {tick, action, phase, move[3], aim[3], guardHeld,
heavyHeld, heldOnly}}` (JsonUtility; actions/phases by enum name).

