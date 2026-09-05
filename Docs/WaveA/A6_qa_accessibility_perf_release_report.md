# A6 — QA, Accessibility, Performance, and Release Architecture Report

BELLWROUGHT · Wave A (read-only) · written 2026-09-04 · agent A6
Binding spec: `Docs/MASTER_PROMPT.txt` (SHA-256 `18f13c5b…a522f`, see `Docs/MASTER_PROMPT.sha256`).
Spec citations below are `§section` plus `L<line>` line numbers in that file.

## Result

Pass — architecture deliverable complete. Nothing in this report is runtime-verified: no Unity
project has been compiled or run by A6, and every "must" is a design requirement for Waves B–E, not
a claim that the behavior exists. Every external API claim carries a source ID from §S (Sources)
with URL and access date 2026-09-04; inference is labeled `[inference]`.

## Work completed

- Read in full the assigned spec ranges (§9, §12.1, §15.11–15.12, §23, §24.8, §26, §27, §28, §30–31, §33)
  plus §6–§8, §10, §11.9, §12.3–12.12, §15.3–15.10, §16.10, §19.4, §20.4, §24.1, §29, §32 for the
  contracts the test matrix depends on.
- Read `Docs/GOALS.md`, `Docs/CLAUDE_RUNTIME.md`, `Docs/ROLLBACK.md`, `Docs/RECALL_REPORT.md`,
  `.claude/agents/wave-a6-qa-perf-release.md`, `Tools/local.config.json`, `Tools/verify_environment.ps1`,
  `Packages/manifest.json`, `ProjectSettings/ProjectSettings.asset`, the studio cards
  `patterns/release-windows-powershell.md`, `unity/save-versioned-json.md`, `unity/perf-object-pool-generic.md`,
  `patterns/arch-event-bus.md`, and `Q:\PFS-Media\CLAUDE.md` + `CONVENTIONS.md`.
- Verified machine facts locally (controller, ffmpeg capabilities, PowerShell version, Unity install).
- Fetched 40+ official documentation pages (Unity Manual/ScriptReference 6000.3, Unity packages,
  NUnit, Microsoft Learn, ffmpeg) for every cited API.
- Wrote this single owned file. No other file was created or modified.

## Files changed

- `C:\PFS\projects\bellwrought\Docs\WaveA\A6_qa_accessibility_perf_release_report.md` (new; this file)

## Commands run

- `sed -n '<ranges>' Docs/MASTER_PROMPT.txt` (all assigned sections) — exit 0
- `git status --porcelain --untracked-files=all` in `C:\PFS\projects\bellwrought` — exit 0; baseline `b0e455b`, tag `v0.0.0-baseline`; untracked Unity scaffold present (Assets/Bellwrought, Packages/manifest.json, ProjectSettings) written by another agent during this wave
- `git tag -l` — `v0.0.0-baseline`
- `ffmpeg -version` — 8.1.2-full_build (gyan.dev)
- `ffmpeg -hide_banner -h demuxer=gdigrab` — exit 0; options draw_mouse, show_region, framerate, video_size, offset_x/y
- `ffmpeg -hide_banner -h filter=ddagrab` — exit 0; options output_idx, draw_mouse, framerate, video_size, offset_x/y, output_fmt, allow_fallback, force_fmt, dup_frames
- `ffmpeg -hide_banner -encoders | grep ...` — libx264, h264_nvenc, hevc_nvenc, libx265, png present
- `powershell.exe -NoProfile -Command '$PSVersionTable.PSVersion'` — 5.1.26100.9168; `which pwsh` — not found
- `Get-PnpDevice | Where FriendlyName -match 'Xbox|Gamepad|game controller'` — `Xbox Wireless Controller` (Bluetooth, OK), `Xbox Controller` (XboxComposite, OK), one `HID-compliant game controller` (Unknown status)
- `Get-CimInstance Win32_VideoController` — RTX 4070 Ti SUPER, 3840×2160 @ 60 Hz
- `ls "C:/Program Files/Unity/Hub/Editor"` — 6000.0.74f1, 6000.3.21f1, 6000.4.4f1, 6000.5.6f1; `.../6000.3.21f1/Editor/Data/PlaybackEngines` — windowsstandalonesupport present
- `Get-PSDrive C,Q` — C: 152.7 GB free, Q: 1086.9 GB free
- `uv --version` — 0.11.7; `python --version` — 3.14.4 (default; 3.13 via `py -3.13` per local.config)
- `grep -rl ... /c/PFS/library` for runTests/ffmpeg/AsyncGPUReadback/ProfilerRecorder — no matches (no prior studio card covers capture, profiling, or Unity CLI test wrappers; stated per the library rule)

## Evidence

- This file. Section §S lists every fetched source with URL and access date.
- No captures, tests, or logs exist yet for BELLWROUGHT; none are claimed.

## Remaining risks

See §12 (P0–P3 table). Highest: (P1) no `ICombatClock` fixed-step API means no deterministic capture
and no frame-accurate contact evidence; (P1) Player.log "any Exception = fail" is only meaningful if
runtime code never logs handled exceptions as errors — needs a logging contract; (P2) Unity Test
Framework documents no CLI exit codes, so wrappers must parse the NUnit XML; (P2) UTF PlayMode-in-player
runs report over the network and may not write XML — PlayMode tests should run in the Editor player
loop via CLI, with standalone verification done by the capture/smoke scripts instead; (P2) the scaffold's
`enableFrameTimingStats: 0` and Input System pin 1.12.0 vs the 1.14 manual used for two API pages;
(P3) `ProjectSettings/EditorBuildSettings.asset` still points at `Assets/Scenes/SampleScene.unity`
while the scene lives under `Assets/Bellwrought/Scenes/`.

## Shared-contract change requested

Yes — see §12.2 for exact text. Summary: (1) `ICombatClock` fixed-step/tick API with `Step(int)`,
`Tick`, `HitStopTicksRemaining`, `OnTick`; (2) `IPresentationEventSource` event set including
`BossAudioCue(cueId, worldPos, isOffscreen, captionKey)` and `HitConfirmed(..., tick, ...)` for captions
and contact analysis; (3) scripting define names `BELLWROUGHT_DEV`, `BELLWROUGHT_QA`,
`BELLWROUGHT_CAPTURE` and asmdef names `Bellwrought.Diagnostics`, `Bellwrought.Capture`,
`Bellwrought.Tests.EditMode`, `Bellwrought.Tests.PlayMode`; (4) a generated `BuildInfo` (commit hash,
profile, defines, UTC) embedded in every build; (5) `IBossEncounter.ForceAttack/SetPhase/FreezeAI`
and `IPracticeScenario.Load(ScenarioDefinition)`; (6) Player settings `Frame Timing Stats = ON` in the
QA Capture profile; (7) a logging contract: handled conditions are `LogWarning`, never `LogError`/exceptions.

---

## 0. Scope, verification ledger, and conventions used in this report

| Item | Status |
|---|---|
| Repo baseline | `b0e455b`, tag `v0.0.0-baseline`, bundle on Q: (per `Docs/ROLLBACK.md`, verified file exists at `Q:\PFS-Media\artifacts\BELLW\rollback\PFS_BELLW_GitBundle_v0.0_2026-09-04.bundle`) |
| Unity | 6000.3.21f1 present with Windows Standalone module (verified by `ls`). License state, IL2CPP variation: per `Docs/CLAUDE_RUNTIME.md` (not re-verified by A6) |
| Packages pinned in scaffold `Packages/manifest.json` | `com.unity.inputsystem 1.12.0`, `com.unity.render-pipelines.universal 17.0.1`, `com.unity.test-framework 1.4.2`, `com.unity.ugui 2.0.0`, `com.unity.ide.visualstudio 2.0.22`. No Cinemachine, Recorder, Memory Profiler, or Performance Testing package yet. No `Packages/packages-lock.json` yet (should be committed — §9.4 "lock package versions") |
| ProjectSettings | `companyName: Phoenix Feather Studios`, `productName: BELLWROUGHT`, `bundleVersion: 0.1.0`, `enableFrameTimingStats: 0`, `gcIncremental: 1`, `activeInputHandler: 1` (Input System only `[inference]` from Unity enum ordering), `scriptingBackend: {}` (default; A2 decides) |
| PowerShell | Windows PowerShell 5.1 only; wrapper specs in §10 obey the studio card (no `&&`, `$LASTEXITCODE` after every native call, `[IO.File]::WriteAllText` with `UTF8Encoding($false)`) |
| Physical controller | Xbox Wireless Controller present over Bluetooth (`Bluetooth` class OK + `XboxComposite` OK). Session C certification is possible. Whether the Bluetooth path surfaces through XInput to Unity is `[inference]` from the `XboxComposite` device class — confirm in Fencepost 1 with `Gamepad.current?.description` |
| Display | 3840×2160 @ 60 Hz. Performance targets are 1920×1080 exclusive fullscreen (§27.1); see §6.2 for why VSync must be off during measurement |
| ffmpeg | 8.1.2 with gdigrab, ddagrab, libx264, h264_nvenc, png (verified locally) |
| Not verified | Unity batchmode licensing, IL2CPP toolchain, any runtime behavior, Input System 1.12 API surface for `PlayerInput`/`InputUserChange` (fetched at 1.14; manual pages for rebinding and rumble confirmed at 1.12) |

Fencepost keys used in tables: **F1** Combat Lab, **F2** Golden Boss (Morrowfang), **F3** roster, **F4**
demonstration (hub/Pilgrimage/Vows), **F5** verified release (§6 L336–406).

Namespaces: runtime `Bellwrought.*`; tests `Bellwrought.Tests.EditMode.*` and `Bellwrought.Tests.PlayMode.*`.
Test method names are `Given_When_Then`-free and read as assertions (`Timeline_ActiveWindowsInsideClipDuration`).

---

## 1. Complete test matrix

### 1.1 Assembly and category conventions

| Assembly (asmdef name) | Platforms | `defineConstraints` | References | Notes |
|---|---|---|---|---|
| `Bellwrought.Tests.EditMode` | Editor only (Edit Mode tests must target the Editor as their only platform [U5]) | `UNITY_INCLUDE_TESTS` | `nunit.framework.dll`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner` [U4], `Bellwrought.Contracts`, `Bellwrought.Runtime`, `Bellwrought.Editor` | Pure C# logic; no scene loads |
| `Bellwrought.Tests.PlayMode` | Any Platform | `UNITY_INCLUDE_TESTS` | as above minus `UnityEditor.TestRunner`, plus `Unity.InputSystem`, `Unity.InputSystem.TestFramework` [U36], `Bellwrought.Diagnostics`, `Bellwrought.Capture` | Scene/prefab/runtime; runs in the Editor player loop via CLI |
| `Bellwrought.Tests.Fixtures` | Any Platform | `UNITY_INCLUDE_TESTS` | none | TextAsset save fixtures, scenario JSON, golden analysis JSON. Lives under `Assets/Bellwrought/Tests/Fixtures/` because `.gitignore` excludes `TestResults/**` except `.md` |

`UNITY_INCLUDE_TESTS` appears in Unity's official asmdef example (`"defineConstraints": ["UNITY_2019","UNITY_INCLUDE_TESTS"]` [U8]); define constraints control "whether an assembly is compiled and included in builds of your application (including Play mode in the Editor)" [U9]. That the Test Runner defines the symbol only when tests are included in a build is `[inference]` from Test Framework behavior and must be confirmed empirically in F1 by building Release and scanning the build report for `Bellwrought.Tests.*` (see §7.2).

NUnit `[Category]` tags: `F1`…`F5` (first fencepost that requires the test), `Contract`, `Save`, `Input`, `Boss:<BossId>`, `Perf`, `Long` (>60 s). CLI selection uses `-testCategory` (semicolon list or regex, `!` negation) [U2]. A required test may never be `[Ignore]`d or return Inconclusive (§30 "No ignored/inconclusive required tests"); wrappers fail the run on `inconclusive > 0` or `skipped > 0` within required categories (§10).

Log hygiene: Unity Test Framework fails a test "if Unity logs a message other than a regular log or warning message" [U6]. This is the automated backbone of the "no recurring exception" gate; PlayMode tests call `LogAssert.NoUnexpectedReceived()` at teardown [U6].

### 1.2 EditMode tests (§26.1, L5169–5195) — 22 required rows

All EditMode rows run headless via `Unity.exe -batchmode -nographics -projectPath … -runTests -testPlatform EditMode -testResults … -logFile …` [U1][U2]. Column **FP** = first fencepost that requires the test.

| # | Test (class.method) | Asserts | Fixture / scenario | Spec | FP | CLI |
|---|---|---|---|---|---|---|
| E01 | `AttackTimelineTests.Validate_EventTimesInsideImportedClipDuration` | every wind-up/tracking/active/recovery/cancel time ≤ imported clip length; renamed or shortened clip fails validation, never silently moves events | every `AttackDefinition` asset in `Data/Weapons`, `Data/Bosses` + clip length table generated at import | §10.3 L1100–1102; §26.1 L5171 | F1 | yes |
| E02 | `HitboxSampleTests.Interpolate_CapsuleEndpointsBetweenSamples` | linear interpolation of base/mid/tip (or authored capsules) between two authored samples is exact at endpoints and monotonic; sweep volume covers both poses | synthetic two-sample sweep | §10.6 L1135–1151; L5172 | F1 | yes |
| E03 | `CombatResolverTests.OneHitPerAttackInstance` | same `attackInstanceId` cannot register twice on the same hurtbox owner; multiple hurtboxes on one boss count once | fake `IHitReceiver` with 3 hurtboxes | §10.6 L1143; §12.6 L1622; L5173 | F1 | yes |
| E04 | `DamageFormulaTests.HealthAndBreakDamage_MatchSpecTables` | guard reduces 80%, residual 20%; Break damage per attack; Rehearsal −25%, Ordeal +15% incoming | table-driven from `BALANCE.md` values | §12.5 L1580–1582; §15.11 L2541,2551; L5174 | F1 | yes |
| E05 | `StaminaTests.SpendAndRegen_UsesSpecRates` | regen 30/s, guarded 10/s, delay 0.62 s; dodge costs 22 committed at acceptance; failed dodge on insufficient stamina rejected | pure `StaminaModel` | §12.2 L1517–1519; §12.4 L1550,1567 | F1 | yes |
| E06 | `GuardAngleTests.FrontalArc125_RearBypasses` | hit inside ±62.5° of facing is guarded; 62.6° and rear are not | angle sweep 0–180 in 0.5° steps | §12.5 L1579,1586; L5176 | F1 | yes |
| E07 | `GuardPressureTests.PreventedDamageConvertsToStamina_GuardBreakAtZero` | prevented health converts via attack guard pressure; 0 stamina ⇒ Guard Break 1.15 s; no instant re-guard | table | §12.5 L1583,1588–1591; L5177 | F1 | yes |
| E08 | `PerfectGuardWindowTests.TimestampBoundaries` | success at guardStart+0.130 s; late grace to +0.160 s based on input timestamp, not frame; +0.161 s fails; a second attempt on the same attack instance cannot trigger | `ICombatClock` fake at 60 Hz with sub-tick input timestamps | §12.6 L1599–1602,1622; L5178 | F1 | yes |
| E09 | `DodgeWindowTests.InvulnerabilityBoundaries` | i-frames exactly 0.17–0.39 s of a 0.62 s dodge; buffer 0.16 s; late cancel after 0.49 s; no weapon hitbox active inside i-frames | clock fake | §12.4 L1549–1555,1562 | F1 | yes |
| E10 | `TollTests.GainCaps_OncePerInstance_NoGainInIntroTransitionDeath` | perfect guard 14–25, dodge-punish 6, chain 8, recovery heavy 8, Break 20, close call 2 with cooldown; one instance grants once; decay to floor 25 after 8 s outside Practice | `TollModel` | §12.8 L1662–1685; L5180 | F1 | yes |
| E11 | `WeaponArtTests.CostsAll100_RequiresFull` | Art consumes 100; unavailable below 100 | per weapon data | §12.8 L1672; L5181 | F1 | yes |
| E12 | `BossBranchSelectionTests.BranchFrozenAtTellStart` | selected branch immutable after tell start regardless of injected "player pressed dodge/heal/attack" evidence | scripted `BossBrain` with fake evidence stream | §10.7 L1189–1190; §15.4 L2428–2434; L5182 | F2 | yes |
| E13 | `AntiRepeatTests.GroupsAndPreviousTwoRespected` | selection never picks the same anti-repeat group twice in a row where alternatives exist; considers previous two attacks | seeded selection, 10 000 draws | §10.7 L1179–1181; L5183 | F2 | yes |
| E14 | `PhaseThresholdTests.TransitionsAtAuthoredHealth` | phase thresholds per boss (e.g. Veyr at armor destroyed or 58%; Pair at either 50% or combined 55%) | boss data | §19.4 L3493; §20.4 L3744; L5184 | F3 | yes |
| E15 | `DuoTokenTests.LeaseRules` | one Commit Token holder; handoff ≥1.2 s; no two high-damage windows overlap; 0.55 s protection after a Break | `TokenArbiter` with scripted timeline | §19.4 L3497–3504; L5185 | F3 | yes |
| E16 | `ProjectileTests.CollisionRadiusSmallerThanArtRadius` | every projectile definition `collisionRadius < artRadius` and speed constant | all projectile assets | §15.9 L2507; L5186 | F3 | yes |
| E17 | `ResonanceTests.EligibilityRules` | Resonance offers respect eligibility (unlock, non-repeat within run) | Vow/Resonance data | §22.2 (L4354+); L5187 | F4 | yes |
| E18 | `VowTests.CompatibilityMatrix` | incompatible Vow pairs rejected; 12 Vows validate | data | §22.3 (L4417+); L5188 | F4 | yes |
| E19 | `RecordsSerializationTests.RoundTrip_AllFields` | per boss × weapon: attempts, clears, best time, least damage, no-hit, perfect guards, dodges, Breaks, phials, arts, phase reached, last death cause round-trip through JSON with no loss; `Dictionary` fields absent (JsonUtility silently drops them, studio card) | golden JSON fixture | §14.6 L2326–2339; L5189 | F2 | yes |
| E20 | `SettingsSerializationTests.RoundTrip_AndDefaults` | every §23.8 setting round-trips; unknown keys ignored; missing keys default | fixture | §23.8 L4628–4696; L5190 | F1 | yes |
| E21 | `SaveServiceTests.AtomicWrite_BackupRestore_Migration` | write goes `.tmp`→swap; `.bak` is previous complete save; corrupt main ⇒ load from `.bak` and log warning; version N−1 migrates; version N+1 refuses to load; never deletes player data | fixtures: truncated JSON, wrong version, missing file; isolated temp root | §27.5 L5503; §31 Save failure L5945–5952; L5191 | F1 | yes |
| E22 | `InputBindingPersistenceTests.OverridesRoundTrip_ConflictDetected` | `SaveBindingOverridesAsJson`/`LoadBindingOverridesFromJson` round-trip [U37]; conflict detector flags two actions in one map sharing an effective control path; deadzone value persists via settings (parameter overrides are not persisted with the asset [U37]) | in-memory `InputActionAsset` clone | §12.1 L1500; L5192 | F1 | yes |

Additional EditMode tests A6 requires (not in §26.1 but needed for §27.4/§30):

| # | Test | Asserts | FP | CLI |
|---|---|---|---|---|
| E23 | `ReleaseSceneHygieneTests.ReleaseScenesContainNoDiagnosticsOrCaptureComponents` | for every scene in the Release profile scene list, no component type belongs to `Bellwrought.Diagnostics`, `Bellwrought.Capture`, or `Bellwrought.Tests.*` assemblies | F2 | yes |
| E24 | `DefineHygieneTests.RuntimeAssembliesDoNotReferenceDiagnostics` | `Bellwrought.Runtime`/`Player`/`Combat`/`Camera`/`UI` asmdefs contain no reference to Diagnostics/Capture asmdefs | F1 | yes |
| E25 | `AssetManifestTests.EveryRuntimeAssetHasManifestRowWithLicense` | every file under `Assets/Bellwrought/Art`, `Audio`, `Fonts` matches a `Docs/ASSET_MANIFEST.md` row with non-empty source, method, license, validation | F2 | yes |
| E26 | `ScenarioDefinitionTests.AllNamedScenariosExistAndValidate` | all 22 §26.4 names resolve to definitions; actor coordinates inside arena bounds; forced attack IDs exist for the boss/phase | F1 (player-* and ui-*), F2 (morrowfang-*), F3 (rest) | yes |

### 1.3 PlayMode tests (§26.2, L5196–5227) — 28 required rows

PlayMode rows run via `-runTests -testPlatform PlayMode` in the Editor player loop [U2]. Run **without** `-nographics`: rendering-dependent assertions (glyph swap, HUD, camera) need a graphics device; `-batchmode` is acceptable `[inference]`. Running them in a standalone player (`-testPlatform StandaloneWindows64`) is documented to report back over the network and, on some platforms, to not quit [U3]; A6 does not rely on it for the required matrix. Standalone truth comes from §2 captures and §7 smoke.

| # | Test | Asserts | Fixture / scenario | Spec | FP | CLI |
|---|---|---|---|---|---|---|
| P01 | `TitleTests.TitleLoads_NoErrors` | `Bootstrap`→`Title` in <10 s; live hub view camera active; no error/exception logs; one music source | scenes | §23.1 L4486–4505; L5198 | F2 | yes |
| P02 | `FlowTests.NewVessel_ReachesHub` | New Vessel confirmation shows records/settings preservation choice; hub scene active | clean isolated save root | §23.1 L4504; L5199 | F2 | yes |
| P03 | `FlowTests.Continue_RestoresHubState` | doors, phases, records restored from fixture save | fixture save v=current | §27.5; L5200 | F2 | yes |
| P04 | `PlayerMotorTests.MoveAndAim_Independent` | move vector and facing independent; screen-relative; normalized diagonals; no drift when idle | `CombatLab.unity`, `InputTestFixture` gamepad + mouse [U36] | §12.3 L1528–1530; L5201 | F1 | yes |
| P05 | `WeaponTests.EachWeaponEquips` | Vigil/Maul/Glaive equip, HUD icon and move list update | hub or lab | §13; L5202 | F1 | yes |
| P06 | `PlayerStateTests.EveryMoveEntersAndExitsValidStates` | for every move in every weapon: state entered, exits to Idle/Move within timeline recovery; no stuck state at 30/60/120/uncapped | scripted input per move × 4 frame rates (`Application.targetFrameRate`) | §10.4 L1113; §12.4 L1573; L5203 | F1 | yes |
| P07 | `HitboxTests.HitboxDamagesOnce` | one light against a Break dummy produces exactly one `HitConfirmed` and one health delta | lab dummy | §10.6; L5204 | F1 | yes |
| P08 | `HitboxTests.WallBlocksMeleeSweep` | sweep through a thick wall does not damage the target behind it | lab wall fixture | §10.6 L1145; L5205 | F1 | yes |
| P09 | `GuardTests.BlocksFront_FailsRear` | frontal hit guarded; rear hit full damage | lab dummy attacker at 0° and 180° | §12.5; L5206 | F1 | yes |
| P10 | `PerfectGuardTests.SucceedsAndFailsAtBoundaries` | inputs at +0.129/+0.159/+0.161 s (via `ICombatClock` step) produce success/success/fail; one Toll grant | deterministic capture mode | §12.6; L5207 | F1 | yes |
| P11 | `DodgeTests.InvulnerabilityBeginsAndEnds` | hits at t=0.16 (damage), 0.17 (none), 0.39 (none), 0.40 (damage) | stepped clock | §12.4; L5208 | F1 | yes |
| P12 | `PhialTests.HealAppliesAtAnimationEvent` | health increases exactly at the authored event tick, not on press; interrupted heal does not apply | stepped clock | §12.10; L5209 | F1 | yes |
| P13 | `DeathTests.DeathMenuWorks` | lethal event → hitboxes/buffers cancelled → "THE BELL DOES NOT ANSWER" → Retry focused; all five options navigable | forced lethal | §12.12 L1747–1752; §23.6 L4593–4608; L5210 | F1 | yes |
| P14 | `RetryTests.ResetsBossAndPlayer_Under5s` | retry restores control <5 s (stopwatch from confirm to first accepted input); boss health/phase/pools reset; old boss instance collected (WeakReference dead after GC) | Morrowfang scene | §12.12 L1753; §27.1 L5417; L5211 | F2 | yes |
| P15 | `PracticeTests.PhasePracticeDoesNotGrantClear` | Practice Phase win writes practice record only; `bossesDefeated` unchanged; restart <3 s | practice scenario | §15.11 L2557–2563; L5212 | F2 | yes |
| P16 | `BossAttackTests.EveryAttackForceable` (parametrized per boss) | `ForceAttack(id)` for every attack in `ATTACK_CATALOG` produces Telegraph→Attack→Recover with the authored durations ±1 tick; branch logged before tell | scenarios `*-all-attacks`, `avel-combo-branches`, etc. | §15.12 L2567; §26.4; L5213 | F2 (Morrowfang), F3 | yes |
| P17 | `BossLifecycleTests.TransitionsAndDiesOnce` | each phase transition fires once; death resolves once; `EncounterComplete` reached; no Toll during intro/transition/death | scripted kill | §10.7; §12.8 L1677; L5214 | F2/F3 | yes |
| P18 | `DuoTests.TokenOverlapRuleHolds` | during `pair-token-stress`, no frame has two active high-damage melee windows; handoff ≥1.2 s | scenario | §19.4; L5215 | F3 | yes |
| P19 | `TargetingTests.TargetSwitchingWorks` | mouse wheel and right-stick flick switch highlighted target; cooldown respected; duo bars highlight | `InputTestFixture` | §12.1 L1471,1485; L5216 | F3 | yes |
| P20 | `VeyrTests.ProjectileCapsHold` | active hostile projectiles ≤90 normal, ≤160 peak; pool never instantiates during peak | `veyr-projectile-peak` | §15.9; §20.4; §27.2; L5217 | F3 | yes |
| P21 | `OdranTests.PhasesCannotBeSkipped` | overdamage during P1 clamps at transition threshold; P2 required before P3; `odran-phase3-final-toll` only reachable via graph | scenario | §21; L5218 | F3 | yes |
| P22 | `HubTests.DoorsUnlockCorrectly` | five reliquary doors open on their boss flag; bell chamber opens only with five tongues; Odran door state | fixture saves 0..5 tongues | §14.3; L5219 | F4 | yes |
| P23 | `RecordsTests.Persist` | records written on death and victory survive scene reload and process-equivalent reload (save reload) | isolated save root | §14.6; L5220 | F2 | yes |
| P24 | `SettingsTests.Apply` | each Display/Camera/Controls/Audio/Accessibility setting changes the bound runtime value; display-mode changes require Apply and revert on timeout | settings scene | §23.8 L4697; L5221 | F4 | yes |
| P25 | `PauseTests.SuppressesCombat` | while paused: no combat ticks, no boss selection, no player input consumed, audio mix ducks; unpause preserves buffers/timestamps | mid-attack pause | §23.5 L4591; §24.8 L4947; L5222 | F1 | yes |
| P26 | `InputDeviceTests.DeviceSwitchChangesGlyphs_Within250ms` | add simulated gamepad and press → `onControlsChanged` [U40] → every visible glyph swapped within 15 rendered frames at 60 Hz (≤250 ms) | `InputTestFixture` | §12.1 L1500; L5223 | F1 | yes |
| P27 | `SceneTests.ScenesUnload` | additive scenes unload; `Resources.UnloadUnusedAssets` leaves no boss/arena root objects; Cinemachine camera count returns to hub baseline | hub→boss→hub | §27.3 L5461–5463; L5224 | F2 | yes |
| P28 | `PoolTests.PoolsReset` | after a fight: `CountActive == 0`, `CountInactive == prewarm`; pooled objects fully reset (trail cleared, particles stopped and cleared, coroutines none) | pool card gotchas | §10.6 L1151; §27.2; L5225 | F1 | yes |

Additional PlayMode tests A6 requires:

| # | Test | Asserts | FP |
|---|---|---|---|
| P29 | `AllocationTests.CombatSteadyState_ZeroAllocMedian` | over 600 combat frames after 300 warmup frames, `GC Allocated In Frame` median == 0 B, P95 ≤ 1024 B (initial threshold) via `ProfilerRecorder(ProfilerCategory.Memory, "GC Allocated In Frame")` [U24][U26] | F1 |
| P30 | `CaptureDeterminismTests.SameSeedSameAnalysisJson` | running `morrowfang-phase1-all-attacks` twice with seed 1234 in fixed-step mode yields byte-identical analysis JSON (excluding timestamps) | F2 |
| P31 | `ReducedFlashTests.TellTimingUnchanged` | with Reduced Flash on, every telegraph's `TelegraphStarted`→active window is identical to baseline; only VFX intensity params differ | F2 |
| P32 | `ReducedMotionTests.CameraImpulseZero_BossMotionUnchanged` | Reduced Motion zeroes camera impulse/env sway requests; boss root trajectory JSON identical | F2 |
| P33 | `CaptionTests.OffscreenBossCueProducesCaption` | `BossAudioCue(isOffscreen: true)` → caption element visible with cue text and direction indicator when subtitles on | F2 |
| P34 | `HoldToggleTests.GuardAndLockBothModes` | hold and toggle modes produce identical guard/lock state timelines for equivalent input scripts | F1 |
| P35 | `ControllerNavigationTests.EveryScreenReachableAndEscapable` | every menu screen: first-selected set, all Selectables reachable via Navigate, Cancel returns, no focus trap (BFS over explicit navigation graph) | F4 |
| P36 | `UiScaleTests.Readable720p_And_Ultrawide` | at 1280×720 no text below 12 px effective and no overlap; at 3440×1440 HUD anchors inside safe area | F4 |

### 1.4 `Docs/BOSS_MATRIX.md` skeleton (§32 L6007: boss × weapon × mode × input device)

```markdown
# BOSS_MATRIX.md — every boss × weapon × mode × input device

Cell: `PASS <capture-id> <build7> <yyyy-mm-dd>` | `FAIL <capture-id> <defect-id>` | `—` not yet run | `n/a`.
A PASS requires: uncut clear footage (§26.8), analysis JSON pass, Player.log clean for that run.

| Boss | Variant/phase set | Weapon | Standard KBM | Standard Pad | Rehearsal KBM | Rehearsal Pad | Ordeal KBM | Ordeal Pad | Practice (each phase) | No-hit feasibility | Edge matrix (§15.10) |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Morrowfang | P1+P2 | Vigil Blade | — | — | — | — | — | — | — | — | — |
| Morrowfang | P1+P2 | Grave Maul | — | — | — | — | — | — | — | — | — |
| Morrowfang | P1+P2 | Thorn Glaive | — | — | — | — | — | — | — | — | — |
| Dame Avel | P1+P2 | ×3 weapons | … |
| Root-Crowned Behemoth | P1+P2 | ×3 | … |
| Orra and Pell | full duo | ×3 | … |
| Orra and Pell | Orra survivor | ×3 | … |
| Orra and Pell | Pell survivor | ×3 | … |
| Cardinal Veyr | P1+P2 (incl. peak) | ×3 | … |
| Odran | P1+P2+P3 | ×3 | … |

Row count: (6 bosses + 2 survivor variants) × 3 weapons = 24 rows × 9 result cells.
Rehearsal clears are labeled Rehearsal (§15.11); they never fill a Standard cell.
```

---

## 2. Combat contact capture design

### 2.1 Options compared

| Option | Editor PlayMode (Frame Lab) | Standalone build | 60 FPS frame-accuracy | Overlays / analysis sync | Cost | Verdict |
|---|---|---|---|---|---|---|
| **A. In-game deterministic capture mode** — `ICombatClock` stepped at exactly 1/60 s, `Time.captureDeltaTime = 1/60` so "Time.time increases at an interval of captureDeltaTime … regardless of real time" [U16]; render every frame; `WaitForEndOfFrame` → `ScreenCapture.CaptureScreenshotIntoRenderTexture` [U18] → `AsyncGPUReadback` [U20]; PNG per frame; ffmpeg assembles MP4 + strip | yes | yes (Development and QA Capture profiles) | exact: one simulation tick per rendered frame by construction; render time is irrelevant | perfect: the same tick writes the analysis JSON row and the frame | one `Bellwrought.Capture` assembly + ffmpeg step | **Primary** for Frame Lab and all evidence captures |
| **B. Unity Recorder package** | yes | **no** — "designed to work only in the Unity Editor in Play mode. It does not work in standalone Unity Players or builds" [U22] | good (constant frame rate) | needs a separate sync channel | extra package (§9.4 "Recorder if stable and useful") | Not adopted; would duplicate A and cannot serve the standalone requirement |
| **C. External capture** — ffmpeg `gdigrab` (GDI) or `ddagrab` (Desktop Duplication, D3D11 frames) at `-framerate 60` [F1] | yes (window title) | yes, including **Release** | not frame-accurate: wall-clock sampling, duplicated/dropped frames under load; `ddagrab dup_frames=true` duplicates to hold rate | none; sync via visible tick overlay only in dev | zero code in the game | **Secondary**: the only way to record the Release build (Release contains no capture objects, §27.4) — used for uncut live footage (§26.8) and Session A–D evidence, never for contact analysis |

Recommendation: **A + C**. A produces the contact evidence and the Frame Lab exports; C produces live footage of what the player actually sees in Release. Recorder is omitted from `manifest.json`.

Trade-off notes on A: `AsyncGPUReadback` "adds a few frames of latency" [U20] and the request's data is "accessible only for a single frame once successfully fulfilled" [U21] — the capture loop must copy the `NativeArray` immediately on `done` and tag it with the tick it was requested for (a ring of ≤4 in-flight requests keyed by tick). PNG encoding is moved off the main thread (`ImageConversion.EncodeNativeArrayToPNG` on a worker, or raw BGRA dump + ffmpeg `-f rawvideo -pix_fmt bgra`; the raw route is faster and A6 recommends it for long captures, PNG for strips). `captureDeltaTime` "does not have any affect on Time.unscaledTime" [U16] — no gameplay or presentation code may drive timing from `unscaledTime`; that is a lint rule for Wave B (see §12.2 item 7).

### 2.2 Deterministic capture mode — mechanics

1. Launch (QA Capture / Development profile): `BELLWROUGHT.exe -scenario morrowfang-phase1-all-attacks -seed 1234 -capture contact -cameras gameplay,side,front34,hitbox,root -out <dir> -logFile <dir>\player.log -screen-width 1920 -screen-height 1080 -window-mode exclusive` (player args [U13]; the `-scenario/-seed/-capture/-cameras/-out` switches are parsed only under `BELLWROUGHT_QA`).
2. `ScenarioRunner` (§3) loads the scenario, sets `ICombatClock.Mode = FixedStepCapture`, `Time.captureDeltaTime = 1f/60f` [U16], disables VSync and frame cap, and pins `Application.targetFrameRate = -1`.
3. Each frame: `ICombatClock.Step(1)` → all authoritative systems advance one tick → presentation → `WaitForEndOfFrame` → capture into RT → readback request tagged with `tick`.
4. Each tick the analyzer appends one JSON row (§2.3) from `IPresentationEventSource` events and dev-only introspection (`Bellwrought.Diagnostics`).
5. Multi-camera: one capture camera per requested view rendered to its own RT in the same tick (URP camera stacking or sequential `Camera.Render()` into RTs `[inference]`: verify in F1 that URP allows per-tick manual renders without doubling the tick).
6. Hit-stop: when `HitStopTicksRemaining > 0` the combat clock does not advance combat state, but the capture still writes a frame per tick with `hitStop.active = true` so hit-stop length is visible in the strip (§24.8 L4947).
7. End: runner writes `analysis.json`, `record.json`, then exits with code 0 (pass), 10 (analysis flags), 20 (scenario timeout), 30 (exception logged).
8. Post-process (`Tools\capture_combat_lab.ps1`, §10): `ffmpeg -framerate 60 -i f_%05d.png -c:v libx264 -crf 14 -pix_fmt yuv420p out.mp4` (also a 0.25× review file via `-vf setpts=4*PTS`), frame strip `ffmpeg -i f_%05d.png -vf "select='between(n,START,END)',tile=12x1" strip.png`, and the analyzer (Python 3.13 via uv) produces `analysis.report.md`.

Editor path (Frame Lab, F8): identical code; the Frame Lab UI drives `Step(1)`/`Step(-1)` scrubbing, 1×/0.5×/0.25× (`Step` cadence), overlays, and "compare to last accepted baseline" (diff of analysis JSON against `Captures/Baseline/<scenario>.analysis.json`).

### 2.3 Frame-analysis JSON schema (one object per frame)

```json
{
  "schema": "bellwrought.contact-analysis/1",
  "header": {
    "buildHash": "git:<40 hex>", "buildProfile": "QACapture", "unity": "6000.3.21f1",
    "scenario": "morrowfang-phase1-all-attacks", "seed": 1234, "tickHz": 60,
    "resolution": [1920,1080], "quality": "High", "inputDevice": "script",
    "cameras": ["gameplay","side","front34","hitbox","root"], "startedUtc": "2026-..."
  },
  "frames": [{
    "tick": 412, "t": 6.8667, "hitStop": {"active": false, "ticksRemaining": 0, "source": null},
    "player": {"state": "Attack.VigilLight2", "stateTick": 7, "pos": [x,y,z], "facingDeg": 84.5,
               "moveInput": [0,0], "stamina": 61.0, "health": 100, "toll": 22, "iFrames": false,
               "guard": {"active": false, "perfectWindow": false}, "buffered": ["Dodge"]},
    "activeHitboxes": [{"owner": "player", "attackId": "vigil_light_2", "attackInstanceId": 88,
                        "shape": "capsule", "a": [x,y,z], "b": [x,y,z], "radius": 0.11,
                        "prevA": [..], "prevB": [..], "activeWindowTick": 3}],
    "hurtboxes": [{"owner": "morrowfang", "id": "head", "shape": "capsule", "a": [..], "b": [..], "radius": 0.42}],
    "boss": {"id": "morrowfang", "phase": 1, "state": "Recover", "attackId": "bell_jaw_snap",
             "branchSelectedTick": 380, "tellStartTick": 381, "trackingRateDegPerS": 0.0, "rootPos": [..], "health": 940, "break": 36},
    "hitEvents": [{"attackInstanceId": 88, "target": "morrowfang/head", "surfacePoint": [..], "normal": [..],
                   "material": "bone", "healthDamage": 18, "breakDamage": 6, "guarded": false, "perfect": false}],
    "visibleContact": {"detected": true, "method": "weaponTipSocket∩hurtboxMesh", "point": [..]},
    "audioEvents": [{"cue": "sfx_vigil_hit_bone", "tick": 412}],
    "vfxEvents": [{"prefab": "vfx_hit_spark_light", "tick": 412}],
    "cameraRequests": [{"kind": "LightHit", "trauma": 0.20}],
    "camera": {"pos": [..], "rot": [..], "fov": 32.0, "mode": "Free"},
    "projectiles": {"active": 0, "peakSoFar": 0},
    "flags": []
  }],
  "summary": {"contactPass": true, "flags": {"CONTACT_LATE": 0, "CONTACT_EARLY": 0, "AUDIO_DRIFT": 0, "VFX_DRIFT": 0,
              "HITSTOP_DRIFT": 0, "DOUBLE_HIT": 0, "GHOST_HIT": 0, "MISS_THROUGH": 0, "BRANCH_SWITCH": 0},
              "hits": 14, "meanContactDeltaTicks": 0.21, "maxAbsContactDeltaTicks": 1}
}
```

### 2.4 Visible-contact rule and analyzer flags

Rule (§7.1 L429–447; Milestone 1 "contact ±1 frame" L5661): for each `hitEvent`, let `T_hit` be its tick and `T_vis` the first tick at which `visibleContact.detected` is true for the same `attackInstanceId` and hurtbox. Pass iff `|T_hit − T_vis| ≤ 1` at 60 Hz (≤16.7 ms). `T_vis` is computed geometrically in the capture build: the weapon's authored contact socket(s) (tip/edge samples, the same base/mid/tip samples §10.6 uses) intersecting the target's **render mesh** bounds/hull for that tick — not the hurtbox — so the rule compares what the eye sees with what the resolver decided. Where a mesh test is not available (large deforming boss), the analyst marks `T_vis` in the Frame Lab and the JSON records `method: "manual"`.

| Flag | Condition | Player-visible symptom |
|---|---|---|
| `CONTACT_LATE` | `T_hit − T_vis > 1` | weapon passes through, damage lands after |
| `CONTACT_EARLY` | `T_vis − T_hit > 1` | damage before the blade touches |
| `GHOST_HIT` | hit event with no active hitbox overlapping the hurtbox at `T_hit` or `T_hit−1` (sweep) | "hit from nowhere" |
| `MISS_THROUGH` | active hitbox sweep intersects a hurtbox for ≥1 tick but no hit event and no valid reason (`iFrames`, `alreadyHitInstance`, `wallBlocked`, `team`) | swing through the boss |
| `DOUBLE_HIT` | two hit events with the same `attackInstanceId` on the same owner | one swing, two damage numbers |
| `AUDIO_DRIFT` / `VFX_DRIFT` | matching cue/VFX not within `T_hit ± 1` | sound/spark out of step |
| `HITSTOP_DRIFT` | hit-stop begins outside `T_hit .. T_hit+1`, or input timestamps advance during hit-stop | mushy impact |
| `BRANCH_SWITCH` | boss `attackId` changes between `branchSelectedTick` and the end of the active window (§15.4) | unfair reaction |
| `TRACK_ACTIVE` | boss `trackingRateDegPerS` > authored limit during active window (§15.5) | homing |

Analyzer output: `analysis.report.md` with per-hit table, flags, and a pass/fail line; exit 10 on any flag with count > 0 (the wrapper turns that into a failed gate). Thresholds are not tunable per run; changing a threshold is a `DECISIONS.md` entry.

### 2.5 Review camera set

| Camera id | Purpose | Notes |
|---|---|---|
| `gameplay` | the real game camera, HUD on | the only view critics score "visible hit accuracy" from |
| `side` | orthographic side elevation, fixed at arena centre height | reveals reach and ground contact |
| `front34` | front three-quarter, 35° elevation | silhouette and anticipation |
| `hitbox` | gameplay pose + wire capsules (active red, inactive grey), hurtboxes (cyan), sweep trail | dev overlay only |
| `root` | top-down, root trajectory polyline + tracking-angle arc + branch-selected marker | boss fairness evidence |

All five render the same tick; file suffixes `_cam-gameplay`, `_cam-side`, `_cam-front34`, `_cam-hitbox`, `_cam-root`.

### 2.6 Capture record fields (§26.7 L5370–5382) → `record.json`

```json
{ "schema": "bellwrought.capture-record/1",
  "captureId": "2026-10-03_ab12cd3_morrowfang-phase1-all-attacks_t01",
  "buildHash": "git:<40hex>", "exeSha256": "<64hex or null in editor>", "unity": "6000.3.21f1", "buildProfile": "QACapture",
  "scene": "Bosses/Morrowfang.unity", "scenario": "morrowfang-phase1-all-attacks", "seed": 1234,
  "resolution": [1920,1080], "quality": "High", "inputDevice": "script|kbm|xbox-bt",
  "frameRate": {"mode": "fixedStep60|live", "measuredMedianMs": 9.8},
  "debugState": {"overlays": ["hitbox","root"], "invincible": false, "slowmo": 1.0, "aiFreeze": false},
  "purpose": "contact-evidence|uncut-clear|edge-matrix|accessibility|ui|performance|critic",
  "criticScore": null, "knownIssue": null,
  "files": {"mp4": "Q:/.../cap_....mp4", "strip": "...", "frames": "...", "analysis": "...", "playerLog": "..."},
  "capturedUtc": "2026-10-03T14:02:11Z", "operator": "agent:B6|human:JZ" }
```

### 2.7 Naming and placement

Studio rules: heavy media on Q:, repo keeps `.md`/`.json` only (`.gitignore` verified), lowercase, no spaces, <200 chars, never `*_final*`/`_v2`, no reserved names.

- Session folder on Q: `Q:\PFS-Media\artifacts\BELLW\qa-captures\<category>\<yyyy-mm-dd>_<build7>_<profile>\` where category ∈ `baseline|combatlab|goldenboss|bosses\<bossid>|ui|accessibility|final|performance|playtests|critic`.
- Files inside: `cap_<scenario>_<camera>_t<nn>.mp4`, `cap_<scenario>_<camera>_t<nn>_strip.png`, `frames\<scenario>_<camera>\f_%05d.png` (deleted after MP4 verification unless `keepFrames`), `<scenario>_t<nn>.analysis.json`, `<scenario>_t<nn>.record.json`, `player.log`. The `cap_` prefix is the studio's registered capture prefix [L7]; the sub-folder shape for `qa-captures` is not defined in `CONVENTIONS.md` `[inference]` — root to confirm.
- Repo copies: `Captures\<Category>\<captureId>.record.json` (+ `.analysis.json` for contact evidence, ≤200 KB each) and one `Captures\<Category>\README.md` index. `Docs/CAPTURE_INDEX.md` row per capture (§11).

---

## 3. Boss practice and deterministic scenario tooling

### 3.1 `ScenarioDefinition` (authored data, `Assets/Bellwrought/Tests/Fixtures/Scenarios/*.json`; also loadable as ScriptableObject)

```json
{ "name": "behemoth-edge-charge", "seed": 7, "scene": "Bosses/RootCrownedBehemoth",
  "player": {"weapon": "grave_maul", "health": 100, "stamina": 100, "toll": 0, "phials": 3, "difficulty": "Standard"},
  "boss": {"id": "root_crowned_behemoth", "phase": 1, "health": null, "break": 0, "aiFreeze": false},
  "placement": {"player": {"arenaPos": "edge.north", "facingDeg": 180}, "boss": {"arenaPos": "center"}},
  "forcedAttacks": [{"id": "orchard_charge", "atTick": 60}, {"id": "orchard_charge", "atTick": 420}],
  "input": {"kind": "script", "file": "inputs/guard-then-dodge-left.json"} ,
  "invariants": ["NoDamageOutsideVisibleContact", "NoTeleport", "CameraKeepsPlayerAndBossOnScreen", "NoCapsuleJitter", "NoBranchSwitch"],
  "durationTicks": 900, "capture": {"cameras": ["gameplay","root"], "contactAnalysis": true} }
```

`arenaPos` symbols resolve through each arena's authored `ArenaLayout` asset: `center`, `edge.north|east|south|west`, `corner.ne|nw|se|sw` (§15.10 L2519–2522). Invariants are C# classes registered in `Bellwrought.Capture` and evaluated every tick.

### 3.2 Named scenarios (§26.4 L5251–5277) → parameters, invariants, fencepost

| Scenario | Scene / setup | Forced content | Input | Invariants (beyond common) | FP |
|---|---|---|---|---|---|
| `player-vigil-full-kit` / `player-maul-full-kit` / `player-glaive-full-kit` | CombatLab, Break dummy at 2.5 m | none | script: every move in catalog order, 60-tick gaps | every move enters/exits; contact ±1; stamina ledger matches | F1 |
| `morrowfang-phase1-all-attacks` / `morrowfang-phase2-all-attacks` | Morrowfang, player invulnerable dev flag | each phase attack ×2 (center, then player at random edge) | script: stand, then guard, then dodge variants | telegraph durations; no `BRANCH_SWITCH`; `TRACK_ACTIVE` | F2 |
| `avel-combo-branches` | Avel P1/P2 | every combo root, all branches by evidence injection | script | branch frozen at tell; all branches reachable | F3 |
| `avel-input-reading-audit` | Avel | random attacks, seed sweep 0–99 | two scripts differing only after tell start | identical boss timeline for both scripts (§17.9) | F3 |
| `behemoth-edge-charge` | as §3.1 | charge from all 8 positions | guard/dodge scripts | no wall clip; camera holds both | F3 |
| `behemoth-crown-break` | Behemoth | Break at center and each edge | heavy spam script | punish window 2.0–3.5 s; no chain-Break | F3 |
| `pair-token-stress` | Two Wakes | both bosses pressured, high aggression seed | evasive script | token rules E15 at runtime; overlap = fail | F3 |
| `pair-orra-survivor` / `pair-pell-survivor` | Two Wakes, partner pre-killed | all survivor attacks | script | survivor phase graph reached; death order rules | F3 |
| `veyr-projectile-peak` | Broken Litany P2 | peak pattern held 10 s | stationary + dodge | ≤160 active, ≥1 clear gap per pattern, no instantiate | F3 |
| `veyr-true-mirror` | Veyr | mirror transit sequence | script | no offscreen projectile origin (§15.9) | F3 |
| `odran-phase1` / `odran-chain-edge` / `odran-phase3-final-toll` | Throne | phase entry; chain attacks at each edge; final phase | script | phases not skippable; final attack fair at every edge (§21) | F3 |
| `retry-50-cycle` | Morrowfang | die → Retry ×50 | script | each retry <5 s; boss instance count 1; pool counts stable; no error logs | F2 |
| `memory-30-minute` | see §6.3 | — | script | plateau criteria §6.4 | F5 (first run F3) |
| `ui-720p` / `ui-ultrawide` | Title→Hub→Pause→Settings→Death→Victory at 1280×720 and 3440×1440 | — | menu script | no overlap/clipping; min text size; safe area | F4 |
| `controller-full-path` | full route Title→…→Odran | — | recorded gamepad script (`InputTestFixture` replay) | every screen navigable; glyphs are gamepad | F4 (record), F5 (physical) |

### 3.3 Runtime design

- `ScenarioRunner : MonoBehaviour` in `Bellwrought.Capture` (define `BELLWROUGHT_QA`). Entry points: command line (`-scenario`), F2 capture menu (`Bellwrought.Diagnostics`), PlayMode tests (`ScenarioRunner.RunAsync(def)` awaited by `[UnityTest]`).
- Uses only contracts: `IPracticeScenario.Load(def)` (positions actors, sets resources, phase), `IBossEncounter.ForceAttack(id)`, `SetPhase(n)`, `FreezeAI(bool)`, `ICombatClock.Step(n)`, `ISeedable.SetSeed(seed)` for every RNG consumer (boss selection, VFX jitter excluded from determinism scope).
- Input injection goes through the game's own `IInputSource` abstraction (the same interface the Input System adapter implements), so scripts are device-independent and identical in Editor and build. `InputTestFixture` [U36] is used only in PlayMode tests that specifically test the Input System layer (P04, P19, P26).
- Input scripts: `{"tick": 120, "action": "Guard", "phase": "Started"}` rows; recorder in Development builds writes them from real play (F1 diagnostics "record input").
- Invariant failure → flag row in analysis JSON; scenario continues to end so all failures are collected.

### 3.4 Exposure by build profile and compile-out

| Feature | Development | QA Capture | Release | Mechanism |
|---|---|---|---|---|
| F1 diagnostics overlay (hitboxes, timelines, phase selector, invincibility, slow-mo, AI freeze, seed) | on | on (default hidden) | **absent** | `Bellwrought.Diagnostics.asmdef` `defineConstraints: ["BELLWROUGHT_DEV"]` [U7]; not referenced by runtime asmdefs (E24) |
| F2 capture menu | on | on | absent | same assembly |
| F8 Combat Frame Lab | on (Editor + Dev build) | on | absent | `CombatLab.unity` and `CaptureStage.unity` not in Release scene list; scene list is per-profile [U11] |
| `ScenarioRunner`, invariants, analysis writer, perf recorders, memory snapshots | on | on | absent | `Bellwrought.Capture.asmdef` `defineConstraints: ["BELLWROUGHT_QA"]` |
| Forced-attack menu | on | on | absent | Diagnostics assembly |
| Dev logging | on | on | compiled out | `DevLog.*` methods `[Conditional("BELLWROUGHT_DEV")]` — calls are not compiled into IL unless the symbol is defined [M1] |
| Test save-root selector (`-saveRoot`) | on | on | absent | Capture assembly; Release uses only `Application.persistentDataPath` |
| Bindings F1/F2/F8 in `.inputactions` | present in a `Developer` action map that is enabled only by Diagnostics | same | map exists but nothing enables it `[inference]`: verify by pressing keys in Release smoke | |

Defines are set per Build Profile ("custom scripting defines are additive and don't override other scripting defines in your project" [U11]); Project Settings-level defines stay empty so Release inherits nothing.

---

## 4. Controller plan

### 4.1 Device switching and glyphs (≤250 ms, §12.1 L1500)

- Single-player `PlayerInput` with control schemes `KeyboardMouse` and `Gamepad`; auto-switch enabled (`neverAutoSwitchControlSchemes = false` [U40]).
- `PlayerInput.onControlsChanged` "is triggered when the controls used by the players are changed" [U40]; `InputUser.onChange` reports `ControlSchemeChanged`/`ControlsChanged`/`DeviceLost`/`DeviceRegained` [U41]. The `GlyphService` subscribes once, resolves `currentControlScheme` [U40] to a glyph atlas, and raises `GlyphSetChanged` on `IPresentationEventSource`; every glyph widget re-binds in the same frame.
- Budget: measured from the Input System event to the first rendered frame with new glyphs; target ≤ 15 frames at 60 Hz. Test P26 (simulated) + Session C stopwatch/capture (physical).
- Xbox on Windows goes through XInput ("Unity uses the XInput API to connect to any type of supported XInput controller" [U39]); glyph family default Xbox; `Controls > glyph family override` (§23.8) forces Xbox/PlayStation/Generic.

### 4.2 Rebinding with conflict detection and persistence

- `action.PerformInteractiveRebinding(bindingIndex)` with `.WithControlsExcluding("<Mouse>/position")`, `.WithControlsExcluding("<Mouse>/delta")`, `.WithCancelingThrough("<Keyboard>/escape")` (and `<Gamepad>/start`), `.WithBindingGroup(scheme)`; `RebindingOperation` must be `Dispose()`d [U37].
- Conflict detection (not provided by Unity): after `OnComplete`, compute the effective path of the new binding; scan all actions in the `Player` and `UI` maps for the same scheme with an equal effective path (`InputBinding.effectivePath`); if found, show "Swap with <Action> / Replace / Cancel". Modifier composites are compared by part. Test E22.
- Persistence: `actions.SaveBindingOverridesAsJson()` stored in the settings save file (not `PlayerPrefs` — registry, no atomicity, studio card); `LoadBindingOverridesFromJson` at boot [U37]. Restore Defaults = `RemoveAllBindingOverrides()` + save.
- Unbindable: `Escape`/`Start` (Pause) and UI Navigate/Submit/Cancel keep fixed fallbacks so the menu can never be locked out.

### 4.3 Hold/toggle (guard, hard lock)

Implemented in the consumer (`GuardController`, `LockController`) from `Started`/`Canceled` phases, not via Input System interactions, so both devices and both modes share one code path; toggle mode ignores `Canceled`. Test P34.

### 4.4 Dead zones

Gamepad layout stick deadzones come from `InputSettings.defaultDeadzoneMin/Max` [U39]. The user setting (`Controls > controller dead zones`) is applied by `overrideProcessors = "stickDeadzone(min=X,max=Y)"` on the stick bindings; because "parameter overrides are not persisted along with an asset" [U37], the value lives in settings and is re-applied after `LoadBindingOverridesFromJson`. Range 0.05–0.40 min, 0.80–1.00 max; defaults 0.125/0.925.

### 4.5 Rumble profiles per weapon (`Gamepad.SetMotorSpeeds(low, high)` [U39])

| Event | Vigil Blade (low/high, ms) | Grave Maul | Thorn Glaive |
|---|---|---|---|
| Light hit | 0.10/0.35, 60 | 0.35/0.20, 90 | 0.12/0.30, 50 |
| Heavy / charged hit | 0.30/0.45, 110 | 0.70/0.30, 160 | 0.35/0.40, 100 |
| Perfect guard | 0.00/0.60, 45 (sharp) | 0.10/0.60, 60 | 0.00/0.55, 45 |
| Guard hit | 0.25/0.15, 70 | same | same |
| Break | 0.60/0.60, 220 | 0.80/0.50, 260 | 0.55/0.60, 200 |
| Damage taken | 0.45/0.25, 120 | same | same |
| Guard Break | 0.70/0.10, 300 | same | same |

Initial values; scaled by `Vibration 0–100%`; all requests go through one `HapticsService` that stacks by max, `InputSystem.PauseHaptics()` on pause/focus loss and `ResetHaptics()` on scene change and death [U39]. Rumble is supported for "Xbox controllers on Windows" [U39]; Bluetooth vs USB parity is verified in Session C.

### 4.6 Disconnect / reconnect

`PlayerInput.onDeviceLost` ("a device paired to the player is disconnected") → if in combat, pause with "Controller disconnected" prompt; `onDeviceRegained` → glyphs and prompt clear [U40]. The Input System "reuses its InputDevice instance" when a previously seen device reconnects [U38]. Keyboard remains usable meanwhile. Session C step 7 exercises power-off and power-on mid-fight.

### 4.7 Target switching (§12.1 L1471, L1485)

Mouse wheel: discrete notch → next/previous target sorted by screen angle. Right-stick flick while hard-locked: magnitude crosses 0.75 within ≤4 frames from below 0.3, direction picks the target nearest the flick angle; 250 ms cooldown; must return below 0.3 before the next flick. No switching during hit-stop or death. Test P19.

### 4.8 Full-controller menu navigation

`InputSystemUIInputModule` with Navigate/Submit/Cancel/Point/Click actions [U42]; `Move Repeat Delay` 0.35 s, `Move Repeat Rate` 0.12 s; `Deselect on Background Click` off so a mouse click never orphans focus [U42]. Every screen declares an explicit `Selectable` navigation graph (no automatic navigation) and a first-selected element (Death: Retry, §23.6). Test P35 walks the graph; Session C confirms by hand.

### 4.9 Session C checklist — physical Xbox Wireless Controller (Bluetooth), Release build

Precondition: `Xbox Wireless Controller` present (verified 2026-09-04). Record `Gamepad.current.description` (interface, product) in the session report.

1. Boot to title with controller only; navigate all title items; open/close every settings tab; confirm no mouse needed.
2. New Vessel; hub navigation; weapon selection; Practice Effigy; tutorial cards show Xbox glyphs.
3. Defeat all six bosses (any weapon per boss; all three across the route). Uncut external capture (§2.1 C) of each clear.
4. Use hard lock (right-stick press) and free aim for at least one full phase each; right-stick flick target switch in the Pair fight ≥5 times.
5. Rebind Dodge to a different button; confirm conflict prompt when choosing an occupied button; quit and relaunch; binding persisted; restore defaults.
6. Dead zone slider min→max: confirm stick drift absent at min, response at max.
7. Power off the controller mid-fight → pause prompt; power on → resume with gamepad glyphs within 250 ms (capture at 60 FPS, count frames).
8. Vibration: feel each row of §4.5 in the Practice Effigy; set Vibration 0 → none; 100 → full.
9. Swap to keyboard mid-menu and back: glyphs follow within 250 ms both ways.
10. Death screen and victory screen fully navigable; Retry default focus.
11. Player.log clean after the session.

Result goes to `Reports/Playtests/session-c_<date>_<build7>.md` with the §26.7 fields.

### 4.10 What simulated device tests can and cannot prove

Can prove: action-map wiring, control-scheme switching logic, glyph re-binding latency in frames, rebinding persistence and conflict logic, dead-zone processor application, UI navigation graph completeness, hold/toggle equivalence, disconnect/reconnect code paths (`InputSystem.RemoveDevice`/`AddDevice`). `InputTestFixture` gives "a blank, default-initialized version of the Input System for each test" without pre-existing devices [U36].

Cannot prove: driver/XInput/Bluetooth behavior, real latency, rumble strength or Bluetooth rumble support, controller battery/disconnect timing, glyph legibility at distance, hand feel of dead zones, or that Windows routes the specific controller as XInput. Those need Session C (spec: "Simulated device tests are not equivalent", L5318).

---

## 5. Accessibility plan (§23.8 Accessibility + Camera; §23.9 principles)

| Setting / principle | Implementation note | Test / evidence |
|---|---|---|
| Rehearsal mode | difficulty enum on `CombatRules`: incoming −25%, boss Break recovery −20%, optional phase checkpoint once reached; full records labeled `Rehearsal`; never withholds bosses/ending | E04 numbers; P15; BOSS_MATRIX Rehearsal columns; text audit: no mocking strings (grep of localization table) |
| Reduced flash | VFX prefabs expose `flashIntensity`, `strobeEnabled`; `AccessibilityProfile` clamps to ≤ 3 flashes/s and ≤ 40% luminance delta; telegraph timing untouched | P31 (timing identical); capture pair `accessibility/reduced-flash_<attack>` compared frame-by-frame: tell start/active ticks equal; luminance-delta script over frames |
| Reduced motion | `CameraImpulseBudget.Scale = 0`, env sway amplitude 0, screen-space post-shake off; boss root motion untouched | P32 (boss trajectory JSON identical); side-by-side captures |
| High-contrast player outline | URP outline pass (§23.8 Display "outline quality") with a forced 2 px high-luminance colour for the player only | screenshot pair per arena palette; contrast ratio ≥ 4.5:1 outline vs arena median (WCAG 1.4.3 threshold; standard cited from general knowledge, not fetched) |
| High-contrast hostile floor cues | floor danger = shape outline + countdown ring; contrast mode thickens edge and adds hatch | capture in every arena; CVD simulation (below) |
| Projectile edge enhancement | projectile material: bright core + dark edge (§15.9); setting widens the dark edge by 50% and adds a 1 px outline | Veyr peak capture with/without; readability check by tester 3 |
| Subtitle toggle and size | captions for keeper lines and for boss audio cues; sizes S/M/L (24/32/40 px at 1080p, scaled with UI scale) | P33; ui-720p scenario |
| UI scale | canvas scaler reference 1920×1080, user scale 0.8–1.5; safe area padding | P36; ui-720p / ui-ultrawide captures |
| Screen-edge boss indicator | when boss bounds leave the viewport: edge chevron with distance fade | Behemoth/Odran edge captures |
| Perfect-guard timing trainer (Practice only) | overlay shows the 0.13 s window and the achieved timestamp delta after each guard | capture in Practice; verify absent outside Practice (P15 variant) |
| Camera shake zero | `camera shake 0–100%` = 0 hard-zeros the budget service output | P32-style test with shake=0 |
| Hold/toggle options | §4.3 | P34 |
| Color presets for CVD | three presets re-map the boss colour language (§11.6) and cue palette; each preset verified by simulating protanopia/deuteranopia/tritanopia on captured frames with a Python daltonization matrix in `Tools/analyze/cvd_sim.py` and checking hostile cue vs floor ΔE ≥ 20 (initial threshold) | `Captures/Accessibility/cvd_<preset>_<arena>.png` triplets + report; human tester 3 review |
| Camera: sensitivities, invert, aim lead, boss framing intensity, soft-lock strength, auto-recenter, lock marker scale | all in `CameraSettings` applied live | P24; Session A/C |
| Principle: colour never sole warning | every telegraph asset must define audio cue + shape/anim cue (`Accessibility cue` field §15.3) | E01 extension: validation fails if `accessibilityCue` empty |
| Principle: every major attack has visual and audio language | as above; audio cue required | same validation |
| Principle: reduced flash preserves timing | P31 | — |
| Principle: reduced motion removes camera impulses, not boss motion | P32 | — |
| Principle: Rehearsal does not withhold bosses or ending | door/ending logic ignores difficulty | P22 with difficulty=Rehearsal |
| Principle: UI text readable at 720p | minimum 12 px effective glyph height; automated bounds check | P36 |
| Principle: focus order works entirely by controller and keyboard | §4.8 | P35; Session C |
| Principle: no rapid full-screen flicker | luminance-delta analyzer over every capture: no ≥ 3 full-frame ≥ 50% luminance swings within 1 s | analyzer flag `FLICKER` on all captures |
| Principle: no tiny timing-critical icon as sole cue | perfect-guard and Toll-full cues have audio + ≥ 48 px visual | design review + capture |
| Principle: captions identify offscreen boss sounds | `BossAudioCue(isOffscreen, captionKey)` → caption "[Morrowfang growls, left]" | P33 |

---

## 6. Performance and memory scenarios

### 6.1 Targets (§27.1 L5410–5418) and how each is measured

| Target | Value | Measurement |
|---|---|---|
| Frame median | < 12 ms | `FrameTiming.cpuFrameTime` per frame [U27] over a 3-minute Morrowfang P2 fight; median of all frames after 10 s warmup |
| Frame P95 | < 16.7 ms | same series, 95th percentile |
| Main thread median | < 9 ms | `FrameTiming.cpuMainThreadFrameTime` [U27]; cross-check `ProfilerRecorder(ProfilerCategory.Internal, "Main Thread")` [U24] |
| GPU median | < 11 ms | `FrameTiming.gpuFrameTime` (Windows DX11/DX12 supported; results arrive with a four-frame delay [U27]) |
| Combat GC | 0 B/frame median after warmup | `ProfilerRecorder(ProfilerCategory.Memory, "GC Allocated In Frame")` [U26] |
| Scene transition | no stall > 250 ms after fade begins | per-frame `cpuFrameTime`; any frame > 250 ms between `FadeBegin` and `SceneReady` events = fail |
| Retry | control restored < 5 s | stopwatch from Retry confirm to first accepted input (`ICombatClock` tick), `retry-50-cycle` |
| 1440p | record honestly | same capture at 2560×1440; no pass/fail |

Measurement configuration (essential): 1920×1080 **exclusive fullscreen** (`-screen-width 1920 -screen-height 1080 -window-mode exclusive` [U13]), quality High, **VSync off and frame cap off** during measurement — on this 60 Hz display, VSync would pin every frame near 16.7 ms and make median/P95 meaningless. Record the configuration in `record.json`. A second run with the player's default settings (VSync on) is captured for the "as shipped" view.

### 6.2 Capture in the standalone build

- `PerfRecorder` (in `Bellwrought.Capture`, QA Capture profile): each frame calls `FrameTimingManager.CaptureFrameTimings()` then `GetLatestTimings()` [U28] and reads `ProfilerRecorder` counters: `"Main Thread"`, `"GC Allocated In Frame"`, `"GC Allocation In Frame Count"`, `"Total Used Memory"`, `"Total Reserved Memory"`, `"GC Used Memory"`, `"System Used Memory"` [U26]; writes one CSV row per frame (`tick,cpuMs,mainMs,renderMs,gpuMs,presentWaitMs,gcAllocB,gcAllocCount,totalUsedMB,gcUsedMB,sysUsedMB,scene,phase,projectiles`) and a summary JSON (median, P95, P99, max, count).
- `ProfilerRecorder` "can be used in Editor and Player builds, including Release Players" [U24] and using it means "you don't need to enable the Frame Timing Stats property" [U29]; nevertheless the QA Capture profile sets `Player > Other Settings > Rendering > Frame Timing Stats = ON` [U29] (the scaffold has `enableFrameTimingStats: 0`) so `FrameTimingManager` data is present even where no recorder is active. Object statistics (texture/mesh/material counts) "aren't available in release players" [U26] — those come from Memory Profiler snapshots instead.
- Unity Profiler: the QA Capture profile is a Development Build (Development Build = "Include scripting debug symbols and the Profiler in your build" [U11]); `Tools\run_performance_capture.ps1` can pass `-profileRaw` which sets `Profiler.logFile`, `Profiler.enableBinaryLog = true`, `Profiler.enabled = true` in the player to write a `.raw` capture [U30] for deep analysis in the Editor Profiler window. Attach-live uses `Autoconnect Profiler` [U11].
- Memory: `Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot(path, callback, CaptureFlags.ManagedObjects | NativeObjects | NativeAllocations)` [U31] at each checkpoint of §6.3; only one snapshot at a time ("You can only take the next snapshot after the finishCallback is triggered" [U31]); `.snap` files go to `Q:\...\performance\<session>\snapshots\` and are imported into the Editor's `MemoryCaptures` folder for analysis [U33]; compare A/B in the Memory Profiler's Compare Snapshots tab [U34] (package `com.unity.memoryprofiler` 1.1.x, supports 2022.2+ [U32]; add to manifest — A2 to pin). Whether `TakeSnapshot` works in a non-development player is not documented [U31]; the QA Capture profile is a Development Build so this is moot.
- Overhead caveat: a Development Build carries profiler overhead; QA Capture numbers are therefore conservative upper bounds for Release. Recommendation for `DECISIONS.md`: an internal, never-distributed `Release-Perf` variant = Release profile + define `BELLWROUGHT_PERF_RECORDER` only (CSV writer, no other tooling), used once per candidate to confirm the 1080p target on the true release configuration. If rejected, `PERFORMANCE.md` states that Release numbers are inferred from QA Capture.

### 6.3 30-minute memory loop (§27.3 L5444–5454) — scenario `memory-30-minute`

| Time | Step | Checkpoint (forced `GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Resources.UnloadUnusedAssets()` then wait 2 s, then snapshot + counters) |
|---|---|---|
| 0:00 | Boot → Title → Continue (fixture: all doors open) → hub idle 60 s | **CP0** hub baseline (warmup; discarded from plateau math) |
| 1:00 | Morrowfang attempt → scripted death → Retry, ×5 (each ≈ 90 s) | **CP1** after 5th retry, in arena |
| 9:00 | Return hub | **CP2** hub |
| 9:30 | Avel full scripted fight to victory | **CP3** victory screen |
| 13:30 | Veyr, force `veyr-projectile-peak` held 60 s, then die | **CP4** peak held; **CP5** after death |
| 16:00 | Return hub | **CP6** hub |
| 16:30 | Odran Phase Two (practice entry), 3 minutes, die | **CP7** |
| 20:00 | Pause/settings: open every tab, change and revert display mode, ×5 | **CP8** hub |
| 21:00 | Repeat: Morrowfang ×2 retries, Veyr peak 30 s, return hub | **CP9** hub |
| 27:00 | Death and restart from title (`Quit to Title` → Continue) → hub | **CP10** hub |
| 30:00 | End; write summary | — |

Hub checkpoints CP2, CP6, CP8, CP9, CP10 are the "same point in the loop" comparisons; arena checkpoints compare CP1 vs CP5 vs CP7 for boss-state retention.

### 6.4 Plateau criteria (initial values; changes go to `DECISIONS.md`)

- `GC Used Memory` at hub checkpoints: CP6→CP8→CP9→CP10 each ≤ +2% of CP2 and total ≤ +5% over CP2.
- `Total Used Memory` at hub checkpoints: each ≤ +3% of CP2; `Total Reserved Memory` non-increasing after CP6.
- Memory Profiler compare CP2→CP10 (Unity Objects view [U34]): no object type count increases by more than +2 instances except pooled types, whose counts must equal their prewarm sizes.
- No `Skipping profile frame` messages (profiler buffer exhaustion [U30]) and no error logs.
- If plateau fails, the run still completes; the wrapper exits 1 and the compare pair is attached to the defect.

### 6.5 Leak checks (each is an invariant sampled at every checkpoint)

| Check | Probe (dev/QA only) | Pass |
|---|---|---|
| Event subscriptions do not multiply | `EventBus.DiagnosticSubscriberCount(eventType)` for every presentation event type | equals CP2 baseline at every hub checkpoint |
| Pools stabilize | every `ComponentPool.CountActive/CountInactive` (pool card) | active 0 at hub; inactive == prewarm; `TotalCreated` constant after CP1 |
| Render textures release | `Resources.FindObjectsOfTypeAll<RenderTexture>().Length` and Memory Profiler texture memory | hub count constant; no `TempBuffer` growth |
| Audio clips do not duplicate | count of loaded `AudioClip` by name; duplicates = fail | zero duplicate names |
| Additive scenes unload | `SceneManager.sceneCount` at hub == 2 (Bootstrap + Cloister) | exact |
| Cinemachine cameras do not accumulate | count of `CinemachineCamera` (or `CinemachineVirtualCamera` per pinned version) | hub baseline count |
| Boss projectiles return to pool | projectile pool active == 0 after Veyr death | exact |
| Retry does not retain old boss state | `WeakReference` to previous boss brain is dead after the checkpoint GC; boss instance count == 1 in arena | exact |

### 6.6 Allocation budget (0 B/frame median in combat after warmup)

P29 in PlayMode plus the standalone `PerfRecorder`: over Morrowfang P2 three minutes, `GC Allocated In Frame` median must be 0 B; P95 ≤ 1 KB; every frame > 1 KB is listed with the current player/boss state so the owner can be found in a Development-profile Profiler capture with deep profiling (allocation call stacks). Known allowed allocation moments: scene load, phase transition (once, ≤ 64 KB), pause menu open. `§27.2` static rules (no LINQ in hot paths, no `GetComponent` in loops, no per-frame material instantiation) are enforced by a Roslyn-free grep lint in `Tools\validate_art.ps1`'s sibling step `lint_hot_paths` (`[inference]` — simple regex over `Scripts/Combat`, `Player`, `Bosses`, `Camera`; not a compiler guarantee).

### 6.7 Veyr 160-projectile peak scenario

`veyr-projectile-peak`: force the peak pattern, hold 10 s at ≥ 150 active projectiles, assert ≤ 160 (hard cap enforced by the pool's capacity), `TotalCreated` unchanged during peak (no instantiate), frame median/P95 within §6.1 targets during peak, and at least one authored clear gap per pattern (invariant `ClearGapExists` measures free arc ≥ 25° around the player each second). Capture `gameplay` + `root` views.

### 6.8 `Docs/PERFORMANCE.md` report format

```markdown
# PERFORMANCE.md
## Run <captureId> — <build7> — <profile> — <date>
Machine: i9-12900KF / RTX 4070 Ti SUPER / driver <ver> / Windows 11 <build>. Display 3840×2160@60.
Config: 1920×1080 exclusive, High, VSync off, cap off. Scenario: <name>, seed <n>, duration <s>.
| Metric | Target | Median | P95 | P99 | Max | Pass |
|---|---|---|---|---|---|---|
| Frame (cpuFrameTime) | <12 / P95 <16.7 | | | | | |
| Main thread | <9 | | | | | |
| GPU | <11 | | | | | |
| GC alloc/frame (combat) | 0 B median | | | | | |
| Transition stall | ≤250 ms | max stall: | | | | |
| Retry | <5 s | over 50: median / max | | | | |
1440p result (recorded, no gate): …
Memory 30-minute: CP table (GC Used / Total Used / Reserved / object count deltas), plateau PASS/FAIL, snapshot paths.
Files: csv, summary.json, snapshots, player.log (Q: paths). Player.log scan: clean/failing lines.
```

---

## 7. Release verification

### 7.1 Build profiles (§27.4, §9.5)

| Profile asset | Scripting defines (profile-level, additive [U11]) | Development Build | Backend / stripping | Frame Timing Stats | Scenes | Output |
|---|---|---|---|---|---|---|
| `Assets/Settings/BuildProfiles/Development.asset` | `BELLWROUGHT_DEV;BELLWROUGHT_QA` | ON, Script Debugging ON | Mono, Minimal stripping (fast iteration; A2 confirms) | (always active in dev builds [U28]) | Release list + `CombatLab`, `CaptureStage` | `Builds\dev\BELLWROUGHT.exe` (local only, never archived) |
| `.../QACapture.asset` | `BELLWROUGHT_QA;BELLWROUGHT_CAPTURE` | ON (needed for Profiler/Memory snapshots), Script Debugging OFF, Autoconnect Profiler OFF | IL2CPP + same stripping level as Release | ON | Release list + `CaptureStage` | `Builds\qa\...`; archived to Q: only when it produced gate evidence |
| `.../ReleaseWin64.asset` | none | OFF | IL2CPP, Managed Stripping per A2 (link.xml for `[Preserve]` needs [U43]) | OFF (nothing reads it) | `Bootstrap, Title, UnrungCloister, Bosses/*, Ending` | `Builds\release\BELLWROUGHT.exe` → zipped to `Q:\PFS-Media\artifacts\BELLW\builds\PFS_BELLW_ReleaseWin64_v<M>.<m>_<yyyy-mm-dd>.zip` (studio artifact naming [L7]) |

Builds are produced by `-executeMethod Bellwrought.Editor.BuildCommands.Build` which calls `BuildPipeline.BuildPlayer(BuildPlayerWithProfileOptions{ buildProfile, locationPathName, options })` [U12] and writes `Builds\<profile>\build-report.json` (result, total size, included scenes, stripped/included assemblies from the `BuildReport`), plus a generated `BuildInfo` asset (commit, profile, defines, UTC) before the build. `-activeBuildProfile <path>` [U1] is an acceptable alternative for CLI selection.

### 7.2 What Release strips — mechanism and verification

| Item (§27.4) | Mechanism | Verification in `verify_release.ps1` / smoke |
|---|---|---|
| F1/F2/F8 diagnostics | Diagnostics assembly compiled out (`defineConstraints`) | binary string scan of `GameAssembly.dll` + `BELLWROUGHT_Data\il2cpp_data\Metadata\global-metadata.dat` for `Bellwrought.Diagnostics`, `Bellwrought.Capture`, `Bellwrought.Tests`, `nunit.framework`, `ScenarioRunner`, `CombatFrameLab` → any hit = fail; manual: press F1/F2/F8 in smoke → nothing |
| Hitbox gizmos | Diagnostics assembly | as above |
| Forced attack menu | Diagnostics | as above |
| Debug logs | `[Conditional("BELLWROUGHT_DEV")]` `DevLog` [M1]; runtime info logs limited to a whitelist (`[Boot]`, `[Save]`, `[Scene]`) | Player.log after smoke contains only whitelisted `Info` lines |
| Cheats | Diagnostics | as above |
| Test save selectors | Capture assembly | string scan for `-saveRoot`, `qaSaveRoot` |
| Capture-only objects | `CaptureStage`/`CombatLab` not in profile scene list; E23 for shared scenes | `build-report.json` scene list equals the Release list exactly |
| Profiler recorders | Capture assembly | string scan `ProfilerRecorder` (note: the type name exists in Unity's own engine strings only if referenced; treat a hit as "investigate", not auto-fail `[inference]`) |
| Editor references | `UnityEditor` usage only in `Bellwrought.Editor.asmdef` (Editor platform) | compile of Release would fail otherwise; E24 |

### 7.3 Release smoke (§27.6 L5507–5520)

Scripted parts live in `Tools\run_build.ps1 -Smoke` (§10); manual parts are a checklist in `Docs/RELEASE_EVIDENCE.md`. Release contains no input-script hooks, so play steps are human.

| # | Step | Scripted | Manual | Evidence |
|---|---|---|---|---|
| 0 | Save isolation: move `%USERPROFILE%\AppData\LocalLow\Phoenix Feather Studios\BELLWROUGHT\` (persistentDataPath [U15]) to `<qaSaveRoot>\pre-smoke_<stamp>\`; restore after the smoke; never delete | ✔ | | wrapper log lists moved paths |
| 1 | Launch `BELLWROUGHT.exe -logFile <Logs>\smoke_<stamp>\player.log` [U13]; start external `ddagrab` capture at 60 fps | ✔ | | mp4 on Q: |
| 2 | Reach title (log line `[Boot] Title ready` within 30 s) | ✔ (log poll) | ✔ | |
| 3–8 | New Vessel → hub → select weapon → enter Morrowfang → move, attack, guard, dodge, heal → return hub | | ✔ | footage |
| 9 | Quit to Desktop; process exits with code 0 within 10 s | ✔ | | wrapper |
| 10 | Player.log scan (§7.4) | ✔ | | scan report |
| 11 | Relaunch; Continue | ✔ launch | ✔ | |
| 12 | Verify state: hub, weapon, records match; save file version == current; `.bak` exists | ✔ (read JSON in the isolated dir) | ✔ | |
| 13 | Press F1/F2/F8 in hub: nothing happens | | ✔ | footage |
| 14 | Restore the player's real save directory; wrapper verifies byte-equal hash of the restored files | ✔ | | log |

### 7.4 Player.log scan rules

Location: `%USERPROFILE%\AppData\LocalLow\Phoenix Feather Studios\BELLWROUGHT\Player.log` by default [U14]; the wrapper always redirects with `-logFile` [U13] so the log lives with the session evidence. Fail on any line matching (case-sensitive) `Exception`, `Error`, `error CS`, `Assertion failed`, `Failed to`, `NullReferenceException`, `MissingReferenceException`, `The referenced script`, `Shader error`, `A Native Collection has not been disposed`, `Skipping profile frame`. Allowlist: none by default; any allowlisted pattern must be enumerated in `Docs/RELEASE_EVIDENCE.md` with a justification and an issue ID, and the allowlist is re-reviewed each critic cycle. Because "Error" is a substring of ordinary words, matching is on Unity's log-type prefix format when `-logFile` is used and on whole tokens (`\bError\b`) otherwise `[inference]` — B1 to confirm the exact Player.log line format in F1 and freeze the regex.

### 7.5 Executable SHA-256 and package size

`Get-FileHash -Algorithm SHA256 <build>\BELLWROUGHT.exe` and `Get-FileHash` of the archive zip; package size = `(Get-ChildItem <build> -Recurse -File | Measure-Object Length -Sum).Sum` and the zip size. Recorded in `Builds\release\<build7>.json` (committed; `.json` allowed by `.gitignore`), `Docs/RELEASE_EVIDENCE.md`, and the final response (§33). The critic cycle stores the same hash (§8).

### 7.6 Save isolation and atomic versioned save

- QA (Development/QA Capture): `-saveRoot <path>` (Capture assembly) redirects the save root to `qaSaveRoot` from `local.config.json` (`C:\PFS\projects\bellwrought\TestResults\_qa_save`, gitignored). Tests use per-test temp subfolders. The normal player save is never opened by QA runs.
- Release smoke: move-aside/restore (§7.3 step 0/14).
- Save implementation: copy the studio card `unity/save-versioned-json` with its `pfs:` stamp — versioned JSON, `.tmp` write then swap, previous complete save kept as `.bak`, forward migrations, refuse newer versions, never delete player data (§31 Save failure). Files: `vessel.json` (progress + records), `settings.json` (settings + binding overrides JSON), each with `.bak`. Test E21.
- Disclosure text for README/settings screen: "BELLWROUGHT saves locally to `%USERPROFILE%\AppData\LocalLow\Phoenix Feather Studios\BELLWROUGHT\` (`vessel.json`, `settings.json`, each with a `.bak` backup). No account, cloud, or network is used."

### 7.7 Title/trademark review note

The spec (L21) requires a title and trademark collision review before any public release or storefront work; storefront publication is out of scope for this assignment (§3 L167). `Docs/RELEASE_EVIDENCE.md` carries a row "Title review: not performed; required before public release" until a human performs it. This is a documentation item, not a build gate for Fencepost 5.

---

## 8. Critic rubric operationalization (§28)

### 8.1 `Docs/CRITIC_CYCLES.md` scoring sheet template

```markdown
# CRITIC_CYCLES.md
## Cycle <n> — <date> — build <git7> — exe sha256 <first 12> — critics: <agent ids, none implemented reviewed systems>
Inputs: Q:\...\final\<session>\ (uncut clears, edge matrices, contact strips), Docs/PERFORMANCE.md run <id>, TestResults xml <path>.
| # | Category | Evidence id(s) | Critic 1 | Critic 2 | Critic 3 | Mean | Gate | Pass |
|---|---|---|---|---|---|---|---|---|
| 1 | neutral input response | … | | | | | ≥8.8 | |
| … 38 rows … |
Overall mean: __ (≥8.8) · Min category: __ (≥8.0) · Odran overall: __ (≥9.0) · Per-boss overall: … (≥8.7) · Per-weapon identity: … (≥8.7)
P0/P1 open: none/list · Placeholder/default material found: no · Staged capture as sole proof: no · Recurring exception: no
Live KBM route: PASS/FAIL (session id) · Controller route: PASS/FAIL/not available (session id)
Ranked defects (top 5 per critic, merged, by player harm): …
Fix log since previous cycle: commit range, affected gates rerun, recaptures (same angle/settings) …
```

### 8.2 Per-category evidence requirements (a category may not be scored without them)

| # | Category | Required evidence |
|---|---|---|
| 1 | neutral input response | contact strip of light attack from idle at 60 FPS (input tick → first motion frame); P04/P06 pass |
| 2 | movement weight | gameplay footage of start/stop/turn; `root` overlay of player motion |
| 3 | independent aim | footage moving one way while aiming another (KBM and pad) |
| 4 | free camera framing | uncut clear footage, free camera |
| 5 | hard-lock framing | uncut clear footage, hard lock |
| 6 | arena-edge camera | edge-matrix captures (§15.10, all 10 cases) per boss |
| 7 | weapon silhouette | Blender previews + live capture side/front34 per weapon |
| 8 | weapon identity | three clears of the same boss, one per weapon; WEAPON_MATRIX |
| 9 | animation anticipation | 0.25× review MP4 of every attack tell |
| 10 | hand/foot contact | side/front34 captures of locomotion and attacks |
| 11 | visible hit accuracy | analysis JSON summary (`contactPass`, flags) + hitbox-overlay strips |
| 12 | impact weight | contact strips incl. hit-stop ticks + audio track |
| 13 | stamina clarity | HUD footage of guard break and dodge refusal |
| 14 | guard reliability | P09 + edge captures of guard |
| 15 | perfect-guard clarity | P10 + strip showing ring/hit-stop at the event tick |
| 16 | dodge reliability | P11 + captures through every dodgeable attack |
| 17 | Break satisfaction | Break captures per boss (`*-crown-break`, etc.) |
| 18 | Toll usefulness | footage of Toll gain events and Art use per weapon |
| 19 | boss attack readability | `*-all-attacks` captures at 1× and 0.25× |
| 20 | boss fairness | `root` overlays (tracking, branch marker), `avel-input-reading-audit` result, edge matrices |
| 21 | boss identity | intro + full clear footage |
| 22 | boss phase transformation | transition captures center + edge |
| 23 | projectile readability | Veyr peak capture, projectile edge setting on/off |
| 24 | duo coordination | `pair-token-stress` capture + P18 |
| 25 | arena composition | stills per arena, gameplay angle |
| 26–28 | player/boss visual quality, materials/lighting | game-light previews + live stills; ASSET_MANIFEST rows |
| 29 | VFX restraint | reduced-flash pair + normal captures |
| 30 | audio information | uncut clears with audio; caption test P33 |
| 31 | music identity | uncut clear audio; ASSET_MANIFEST provenance |
| 32 | UI hierarchy | ui-720p / ui-ultrawide captures |
| 33 | accessibility | §5 evidence set |
| 34 | retry flow | `retry-50-cycle` timings + death screen footage |
| 35 | performance | PERFORMANCE.md run on the scored build |
| 36 | originality | ASSET_MANIFEST + anti-copy check from A1's register |
| 37 | desire to retry | blind playtest notes (§26.6) |
| 38 | finished-demo impression | full uncut route footage (Session B) on the scored build |

### 8.3 Thresholds (§28.2) and enforcement

Overall ≥ 8.8; no category < 8.0; categories 1, 4–6, 11, 20, 19, 8, 9–10, 30, 38 ≥ 8.8; Odran ≥ 9.0; each required boss ≥ 8.7; each weapon identity ≥ 8.7; no P0/P1; no placeholder/default material; no staged capture as sole proof; no recurring exception; live KBM route passes; controller route passes (hardware present); final rescore after final meaningful change. Milestone gates before final: Morrowfang §16.10 (camera ≥ 8.7, animation ≥ 8.5, visible contact ≥ 9.0, readability ≥ 9.0, weapon viability ≥ 8.7, audio/impact ≥ 8.5, overall ≥ 8.7) and Fencepost 2 (average ≥ 8.5, none < 8.0).

Rules:
1. Critics receive only: the build path (or zip hash), capture folders, `PERFORMANCE.md`, test XML, controls. Never implementation summaries, task ledgers, or code diffs (§8 Wave E L806–812).
2. Each critic sheet begins with the §28.3 fields — `Build/hash, Scenario, Scores, Five highest-impact defects, Evidence screenshot/timecode, Why the player notices, Likely system/files, Smallest effective fix, Pass/fail` — and every defect cites a capture id + timecode.
3. Freshness: a critic agent id may not appear in the implementation ledger for any system it scores; the root records the check in the cycle header.
4. Scheduling: Cycle 1 after all six bosses exist (F3 close); Cycle 2 after Fencepost 4 content; Cycle 3 on the release candidate; further cycles until pass (§7 L522–523).
5. Final-rescore enforcement: `verify_release.ps1 -FinalGate` fails unless (a) `CRITIC_CYCLES.md` last cycle's `exe sha256` equals `Get-FileHash` of the tagged release exe, (b) the build's embedded `BuildInfo.commit` equals `git rev-parse HEAD` and the working tree is clean, and (c) no commit exists after the scored build's commit (`git log <scoredCommit>..HEAD` empty). Any commit after scoring reopens the cycle.
6. Score improvement by changing the capture to hide a problem is a defect in itself (§28.3 last line); recaptures reuse the same scenario, seed, camera, and settings — enforced by comparing `record.json` fields.

---

## 9. Security and provenance check

| Check | Method | Frequency / owner |
|---|---|---|
| No secrets in repo | `git grep -I -n -E "(AKIA[0-9A-Z]{16}|sk-[A-Za-z0-9]{20,}|ghp_[A-Za-z0-9]{36}|xox[baprs]-|-----BEGIN (RSA|EC|OPENSSH) PRIVATE KEY|api[_-]?key\s*[:=]|secret\s*[:=]|token\s*[:=])"` over tracked files; Unity license files never copied into the repo; `Tools/local.config.json` gitignored (verified in `.gitignore`); if a secret scanner (e.g. gitleaks) is installed it is run additionally — none was verified installed | every `run_all_gates.ps1`; B1 |
| Machine paths only in local config | grep tracked files for `C:\\Users\\`, `Q:\\` outside `Tools/local.config.example.json` and docs | gates |
| Asset license audit | `Docs/ASSET_MANIFEST.md` row per asset: `id | runtime path | kind | source (blend/script/recording) | authoring method (procedural/hand/recorded) | author | license (SPDX) | attribution required | redistributable | validation status | validated by/when`. Fonts: embedding rights column (OFL/SIL or self-made; no font without documented embedding permission). Mirrors the Q: sidecar rule "no asset is registered without a license block" [L7]. E25 enforces coverage | E25 each test run; A5/B4/Cx |
| Third-party packages pinned | `Packages/manifest.json` exact versions (present) and `Packages/packages-lock.json` committed (missing today); only official `com.unity.*` packages (§9.4); manifest diff reviewed in every cycle | A2 now; gates |
| No reference images in shipped folders | `Research/ReferenceBoard/**` binaries gitignored (verified); gate greps `Assets/**` for paths containing `reference|ref_|moodboard|research` and for image files without an ASSET_MANIFEST row | gates |
| No telemetry / network | grep runtime asmdefs for `UnityWebRequest`, `System.Net`, `Sockets`, `Analytics`, `Unity.Services`; manifest must not contain `com.unity.services.*`, `com.unity.analytics`; during the Release smoke, sample `Get-NetTCPConnection -OwningProcess <pid>` every 5 s → expect zero connections `[inference]`: the Unity player itself opens none in Release without services | gates + smoke |
| Save path disclosure | README and settings screen carry §7.6 text | F4 |
| Reserved names / path length | gate rejects any tracked path matching `(^|/)(nul|con|aux|prn|com[1-9]|lpt[1-9])(\.|$)` or length > 200 | gates |
| Reference-content handling | §4.2 L273–279: no traced meshes/animations/UI; A1's anti-copy boundaries feed the originality critic (cat. 36) | critics |

---

## 10. `Tools\*.ps1` wrapper specifications (§9.2 L879–907), Windows PowerShell 5.1

Common contract for every wrapper (A2 provides the template; `verify_environment.ps1` already follows it):

- Preamble per studio card: `Set-StrictMode -Version Latest`, `$ErrorActionPreference='Stop'`, `$ProgressPreference='SilentlyContinue'`, all paths anchored to `$PSScriptRoot`, `-LiteralPath` everywhere, UTF-8 without BOM via `[IO.File]::WriteAllText`, `$LASTEXITCODE` checked after every native call, no `&&`/ternary/`??`.
- Inputs: `Tools\local.config.json` keys `unityEditor, unityVersion, blender, ffmpeg, python, mediaRoot, artSourceRoot, captureRoot, buildArchiveRoot, localBuildRoot, qaSaveRoot` (all present today).
- Output: `Logs\<wrapper>_<yyyyMMdd-HHmmss>.log` (always), plus the artifact paths printed on the last lines as `ARTIFACT <path>`.
- Exit codes: `0` pass · `1` real failure detected · `2` usage/config error · `3` required tool missing · `4` timeout · `5` unity exit code nonzero without a parsed cause.
- Unity failure detection (Unity documents exit code 1 on exceptions/failures [U1] but "no common definition for exit codes" for test runs [U2]): (a) `$LASTEXITCODE -ne 0` → fail; (b) log grep for `error CS`, `Exception`, `Failed to`, `Scripts have compiler errors`, `Aborting batchmode due to failure`, `Licensing::Module`…`failed` → fail; (c) for test runs parse the NUnit XML `test-run` attributes `result,total,passed,failed,inconclusive,skipped` [N1] → fail unless `result == "Passed"` and `failed == 0` and `inconclusive == 0` and `total > 0`; `skipped > 0` in required categories → fail; (d) always print the first matching error line, never a truncated tail only.
- Always pass `-logFile <path>` to Unity so nothing goes to a shared Editor.log [U1]; never run two Unity processes on the same project path concurrently (lock detection: `Temp\UnityLockfile` present → exit 2).

| Wrapper | Purpose | Parameters | Unity/tool invocation | Artifacts | Failure detection specifics |
|---|---|---|---|---|---|
| `verify_environment.ps1` | tool/paths/versions/controller/disk | `-ConfigPath -LogDir` | exists (read); matches contract | log | as implemented |
| `open_editor.ps1` | open project interactively | `-Scene` | `Unity.exe -projectPath <repo> [-openScene]` no batchmode | log | lockfile check; exit code |
| `rebuild_art.ps1` | run every Blender family script | `-Family <name|all> -Force` | `blender.exe --background --factory-startup --python <script> -- --out <artSourceRoot> --version` | GLB/PNG under `Assets/Bellwrought/Art/Generated/**`, previews on Q:, `art-manifest.json` | Blender exit ≠ 0; traceback grep `Traceback|Error:`; missing expected outputs |
| `validate_art.ps1` | scale/bones/actions/materials/names (§25.9) + hot-path lint | `-Family` | Blender validation script + Python lint | `validation.json` | any `FAIL` row; nonzero |
| `regenerate_unity_content.ps1` | import + generate prefabs/data | — | `Unity.exe -batchmode -nographics -quit -projectPath … -executeMethod Bellwrought.Editor.ContentCommands.Regenerate -logFile …` | `content-report.json` | Unity rules (a)(b) |
| `run_editmode_tests.ps1` | §1.2 | `-Category <regex> -Filter <regex>` | `-batchmode -nographics -projectPath … -runTests -testPlatform EditMode -testResults TestResults\EditMode\<stamp>.xml -testCategory … -logFile …` [U2] | XML (+ `.md` summary committed) | rules (a)(b)(c); required categories `F<n>` per active fencepost |
| `run_playmode_tests.ps1` | §1.3 | `-Category -Filter -Timeout` | as above with `-testPlatform PlayMode`, **without** `-nographics`; `-playerHeartbeatTimeout` unused (Editor run) | XML + summary | (a)(b)(c) + `LogAssert` failures appear as failed tests |
| `build_windows.ps1` | build one profile | `-Profile Development|QACapture|Release -Version` | `-batchmode -nographics -quit -executeMethod Bellwrought.Editor.BuildCommands.Build -profile <name> -out <localBuildRoot>\<profile> -logFile …` | exe folder, `build-report.json`, `BuildInfo` | (a)(b); `build-report.result != Succeeded`; Release: string-scan gates (§7.2) |
| `run_build.ps1` | launch a build, optional smoke | `-Profile -Args -Smoke -Capture` | `Start-Process <exe> -ArgumentList '-logFile …','-screen-…'` [U13]; optional `ffmpeg -f lavfi -i ddagrab=framerate=60 -c:v h264_nvenc …` | player.log, mp4, smoke report | process exit code; Player.log scan (§7.4); smoke checklist file |
| `capture_combat_lab.ps1` | §2 deterministic capture (build) | `-Scenario -Seed -Cameras -Profile QACapture -KeepFrames` | run QA build with `-scenario … -capture contact -out <captureRoot>\combatlab\<session>`; then ffmpeg assembly + Python analyzer | mp4s, strips, analysis/record JSON, repo copies under `Captures\CombatLab\` | runner exit 10/20/30; analyzer flags; ffmpeg exit; `record.json` completeness |
| `capture_boss.ps1` | boss scenarios, edge matrix, uncut clears | `-Boss -Scenario|-EdgeMatrix -Weapon -Mode -Device` | same runner; `-EdgeMatrix` expands to the 10 §15.10 cases; `-Live` mode uses ddagrab for human play | as above under `Captures\Bosses\<BossId>\` or `GoldenBoss\` | as above |
| `run_performance_capture.ps1` | §6.1–6.2 | `-Scenario -Resolution 1080p|1440p -VSync off|on -ProfileRaw` | QA build with `-perf -out …`, optional `.raw` | csv, summary.json, PERFORMANCE.md section | targets compare; missing csv rows; Player.log scan |
| `run_memory_capture.ps1` | §6.3 | `-Duration 30` | QA build `-scenario memory-30-minute` | snapshots, checkpoint csv, plateau report | plateau criteria (§6.4); timeout 40 min → exit 4 |
| `verify_release.ps1` | §7.2–7.5 + §8.3 rule 5 | `-BuildDir -FinalGate` | hashes, sizes, string scans, scene list, Player.log scan from last smoke, git cleanliness, CRITIC_CYCLES hash match | `Builds\release\<build7>.json`, RELEASE_EVIDENCE rows | any check fails → 1 |
| `run_all_gates.ps1` | ordered run of the §7.5 release loop for the active fencepost | `-Fencepost 1..5 -SkipArt` | calls the above in order: verify_environment → rebuild_art → validate_art → regenerate → editmode → playmode → build (Release) → run_build -Smoke → captures → perf → memory → verify_release | `Logs\gates_<stamp>\` with one summary `gates.md` | first failure stops the chain unless `-ContinueOnFailure`; summary lists each step's exit code and artifact |

`.gitattributes` already forces `*.ps1 eol=crlf`; wrappers are text, unsigned.

---

## 11. Evidence directory plan (§26.7 L5352–5368) and `Docs/CAPTURE_INDEX.md`

| Spec directory | Repo (text only, committed) | Q: (heavy, `Q:\PFS-Media\artifacts\BELLW\`) |
|---|---|---|
| `Captures/Baseline/` | accepted `*.analysis.json` baselines + `README.md` | `qa-captures\baseline\<session>\` |
| `Captures/CombatLab/` | `*.record.json`, `*.analysis.json` | `qa-captures\combatlab\<session>\` |
| `Captures/GoldenBoss/` | records | `qa-captures\goldenboss\<session>\` |
| `Captures/Bosses/` | records per `<BossId>\` | `qa-captures\bosses\<bossid>\<session>\` |
| `Captures/UI/` | records | `qa-captures\ui\<session>\` |
| `Captures/Accessibility/` | records + CVD reports (`.md`) | `qa-captures\accessibility\<session>\` |
| `Captures/Final/` | records for the release candidate footage | `qa-captures\final\<session>\` |
| `TestResults/EditMode/`, `PlayMode/` | `.md` summaries (XML is gitignored: `TestResults/**` except `.md`; A6 recommends also allowing `*.xml` ≤ 1 MB so results are reproducible — root decision) | copies of XML under `qa-captures\testresults\<stamp>\` |
| `TestResults/Performance/` | `.md` summary | csv/json/snapshots under `qa-captures\performance\<session>\` |
| `Reports/CriticCycles/` | full critic sheets `.md` | referenced captures only |
| `Reports/Playtests/` | sessions A–D and blind playtests `.md` | footage under `qa-captures\playtests\<session>\` |
| `Logs/` | gitignored except `.gitkeep`; wrapper logs local | copies of gate logs attached to builds under `builds\<archive>\logs\` |
| `Builds/` | `<build7>.json` + `.md` | `builds\PFS_BELLW_<Profile>_v<M>.<m>_<date>.zip` |

`Docs/CAPTURE_INDEX.md` row format:

```markdown
| captureId | date | build7 | exeSha12 | profile | category | scene/scenario | seed | camera(s) | res | quality | device | fps mode | debug state | purpose | criticScore | knownIssue | Q: path | repo record |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 2026-10-03_ab12cd3_morrowfang-phase1-all-attacks_t01 | 2026-10-03 | ab12cd3 | 3f9c…e2 | QACapture | CombatLab | Bosses/Morrowfang / morrowfang-phase1-all-attacks | 1234 | gameplay,hitbox,root | 1920×1080 | High | script | fixed60 | overlays:hitbox,root | contact-evidence | — | — | Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-10-03_ab12cd3_qacapture\ | Captures/CombatLab/…record.json |
```

One row per capture; the index is regenerated by `capture_*.ps1` from `record.json` files (never hand-edited).

---

## 12. Risk classification and shared-contract requests

### 12.1 Risks (P0 data loss/license/secret/corruption/toolchain · P1 combat authority/input/hit detection/camera/fairness · P2 art/instrumentation/scope/perf · P3 naming/style)

| ID | P | Risk | Mitigation / owner |
|---|---|---|---|
| R1 | P1 | No fixed-step `ICombatClock` → capture cannot be frame-exact; contact rule unverifiable; frame-rate tests meaningless | contract request 1; A3/B2 |
| R2 | P1 | Presentation events lack tick/`isOffscreen`/`captionKey` → captions and analyzer cannot be built without touching combat truth | contract request 2; A3/B6 |
| R3 | P1 | Player.log "any Exception/Error = fail" collides with runtime code that logs handled conditions as errors → either false fails or a weakened rule | contract request 7 (logging contract); B1 |
| R4 | P2 | UTF CLI has no documented exit codes; a wrapper trusting `$LASTEXITCODE` alone passes broken runs | XML parsing mandatory (§10); B1 |
| R5 | P2 | PlayMode-in-player reporting is network-based and may not write XML [U3]; relying on it would stall F1 | run PlayMode in the Editor; standalone truth via captures/smoke (§1.3) |
| R6 | P2 | Development-build overhead makes QA Capture perf numbers conservative; Release cannot carry recorders | `Release-Perf` internal variant decision (§6.2); root |
| R7 | P2 | `enableFrameTimingStats: 0` in scaffold | contract request 6; A2/B1 |
| R8 | P2 | Input System pinned 1.12.0 while two API pages were verified at 1.14 (rebinding/rumble manual verified at 1.12) | B3 verifies `PlayerInput.onControlsChanged`, `InputUserChange` in the 1.12 API on first use; or A2 pins 1.14.x if compatible |
| R9 | P2 | No `packages-lock.json`; URP pinned `17.0.1` in a 6000.3 project (Unity may coerce core packages) | A2 to run the Editor once and commit the lock file; record resolved versions in CLAUDE_RUNTIME |
| R10 | P2 | `UNITY_INCLUDE_TESTS` exclusion from player builds is inferred, not quoted | E23/E24 + Release string scan make it empirical (§7.2) |
| R11 | P2 | VSync/60 Hz display would mask frame-time targets | measurement config fixed in §6.1 |
| R12 | P2 | Release smoke must not touch the real save; no player CLI for persistentDataPath | move-aside/restore protocol (§7.3) with hash verification |
| R13 | P2 | Memory `TakeSnapshot` in non-development players undocumented | QA Capture is a Development Build; no dependence |
| R14 | P2 | Bluetooth Xbox rumble/latency parity unverified | Session C step 8 records USB vs BT if a cable is available; otherwise recorded as BT-only certification |
| R15 | P3 | `EditorBuildSettings` scene path mismatch (`Assets/Scenes/SampleScene.unity` vs `Assets/Bellwrought/Scenes/`) | scaffold fix; A2/root |
| R16 | P3 | `qa-captures` sub-folder naming not defined by `CONVENTIONS.md` | §2.7 proposal; root confirms |
| R17 | P3 | Test XML gitignored → results not reproducible from repo alone | allow `TestResults/**/*.xml` ≤ 1 MB (root decision) |
| R18 | P0 (watch) | Any asset without a license row or any reference image under `Assets/` at release | E25 + §9 grep gates block the release build |

### 12.2 Exact shared-contract requests (for `Docs/SHARED_CONTRACTS.md`)

1. **`ICombatClock`** (namespace `Bellwrought.Contracts`):
   `int Tick { get; }` · `double TickSeconds { get; }` (= 1/60) · `ClockMode Mode { get; }` (`Realtime`, `FixedStepCapture`) · `int HitStopTicksRemaining { get; }` · `float TimeScale { get; }` · `event Action<int> OnTick` (raised once per simulation tick after all authoritative systems advanced) · `long InputTimestampToTick(double inputTimeSeconds, out float subTick)`. QA-only extension (in `Bellwrought.Capture`, via `ICombatClockControl`): `void SetMode(ClockMode)`, `void Step(int ticks)`. Rule: no gameplay or presentation code reads `Time.time`, `Time.unscaledTime`, `Time.deltaTime`, or `Time.frameCount` for combat, camera impulse, hit-stop, or UI timers — they read the clock. Lint in `validate_art.ps1` sibling step.
2. **`IPresentationEventSource`** events (all carry `int tick`; all immutable structs):
   `HitboxActivated/Deactivated(owner, attackId, attackInstanceId, shape, a, b, radius)` · `HitConfirmed(attackInstanceId, targetId, hurtboxId, surfacePoint, normal, materialFamily, healthDamage, breakDamage, guarded, perfect)` · `HitRejected(attackInstanceId, targetId, reason)` · `PerfectGuard(attackInstanceId, deltaSeconds)` · `GuardHit(...)` · `GuardBreak()` · `DodgeStarted/IFramesBegan/IFramesEnded/DodgeEnded` · `StaminaChanged/TollChanged/HealthChanged(old,new,reason)` · `PhialEffectApplied` · `BreakStarted/BreakEnded(bossId)` · `TelegraphStarted(bossId, attackId, branchSelectedTick, accessibilityCueId)` · `BossStateChanged(bossId, from, to)` · `PhaseTransitionStarted/Ended(bossId, phase)` · `ProjectileSpawned/Despawned(id, poolName)` · `BossAudioCue(cueId, worldPos, isOffscreen, captionKey, severity)` · `HitStopRequested(ticks, source)` · `CameraImpulseRequested(kind, trauma)` · `DeathResolved(cause)` · `VictoryResolved(stats)` · `GlyphSetChanged(scheme)` · `SceneFlow(FadeBegin|SceneReady|...)`.
3. **Scripting defines and assemblies:** `BELLWROUGHT_DEV` (Development profile only), `BELLWROUGHT_QA` (Development + QA Capture), `BELLWROUGHT_CAPTURE` (QA Capture only). Assemblies: `Bellwrought.Contracts`, `Bellwrought.Runtime` (or per-area asmdefs), `Bellwrought.Editor` (Editor platform), `Bellwrought.Diagnostics` (`defineConstraints: ["BELLWROUGHT_DEV"]`), `Bellwrought.Capture` (`["BELLWROUGHT_QA"]`), `Bellwrought.Tests.EditMode`, `Bellwrought.Tests.PlayMode`, `Bellwrought.Tests.Fixtures` (`["UNITY_INCLUDE_TESTS"]`). Runtime assemblies never reference Diagnostics/Capture/Tests.
4. **`BuildInfo`** generated at build time (`Assets/Bellwrought/Data/Settings/BuildInfo.asset` or static class): `commit` (40 hex), `dirty` (bool, must be false for Release), `profile`, `defines`, `unityVersion`, `builtUtc`, `version` (= `bundleVersion`); shown in small text on the title (§23.1) and written into every `record.json`.
5. **`IBossEncounter`**: `void ForceAttack(string attackId)` (queues as the next selection; legal only in QA) · `void SetPhase(int)` · `void FreezeAI(bool)` · `IReadOnlyList<string> AttackIds` · `int Phase` · `BossState State`. **`IPracticeScenario`**: `void Load(ScenarioDefinition def)` · `void Reset()`. **`ISeedable.SetSeed(int)`** implemented by every gameplay RNG consumer.
6. **Player settings for QA Capture profile:** `Frame Timing Stats = ON`; Development Build ON; IL2CPP; Release stripping level. Release profile: no profile defines; Development Build OFF.
7. **Logging contract:** runtime code never calls `Debug.LogError`/`LogException`/`Assert` for handled conditions (use `LogWarning` with a `[Tag]`); unhandled exceptions are real defects. Dev-only logging goes through `DevLog` marked `[Conditional("BELLWROUGHT_DEV")]`. Info logs in Release are limited to `[Boot]`, `[Save]`, `[Scene]` lines.
8. **Input abstraction:** an `IInputSource` interface between the Input System adapter and the player state machine, so the `ScenarioRunner` can inject scripted input identically in Editor and builds; the `Developer` action map (F1/F2/F8) is enabled only from `Bellwrought.Diagnostics`.
9. **Attack data QA fields** (§10.3/§15.3 already require `intended response labels` and `QA tags`): add `accessibilityCueId` (required, validated non-empty) and `contactSocketIds` (the weapon/boss sockets used for the visible-contact test).

---

## S. Sources (all accessed 2026-09-04)

Unity Manual / Scripting Reference (6000.3 unless noted)
- [U1] Editor command-line arguments — https://docs.unity3d.com/6000.3/Documentation/Manual/EditorCommandLineArguments.html
- [U2] Test Framework command-line reference — https://docs.unity3d.com/6000.3/Documentation/Manual/test-framework/reference-command-line.html
- [U3] Run Play Mode tests in a Player — https://docs.unity3d.com/6000.3/Documentation/Manual/test-framework/workflow-run-playmode-test-standalone.html
- [U4] Create a test assembly — https://docs.unity3d.com/6000.3/Documentation/Manual/test-framework/workflow-create-test-assembly.html
- [U5] Edit Mode vs Play Mode tests — https://docs.unity3d.com/6000.3/Documentation/Manual/test-framework/edit-mode-vs-play-mode-tests.html
- [U6] LogAssert (Test Framework 1.4 API) — https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/api/UnityEngine.TestTools.LogAssert.html
- [U7] Assembly Definition Inspector (define constraints, platforms) — https://docs.unity3d.com/6000.3/Documentation/Manual/class-AssemblyDefinitionImporter.html
- [U8] Assembly Definition file format — https://docs.unity3d.com/6000.3/Documentation/Manual/assembly-definition-file-format.html
- [U9] Conditionally including assemblies — https://docs.unity3d.com/6000.3/Documentation/Manual/assembly-definition-includes.html
- [U10] Build Profiles — https://docs.unity3d.com/6000.3/Documentation/Manual/build-profiles.html
- [U11] Build Profiles window reference — https://docs.unity3d.com/6000.3/Documentation/Manual/build-profiles-reference.html
- [U12] BuildPlayerWithProfileOptions — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/BuildPlayerWithProfileOptions.html
- [U13] Player command-line arguments — https://docs.unity3d.com/6000.3/Documentation/Manual/PlayerCommandLineArguments.html
- [U14] Log files — https://docs.unity3d.com/6000.3/Documentation/Manual/log-files.html
- [U15] Application.persistentDataPath — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-persistentDataPath.html
- [U16] Time.captureDeltaTime — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-captureDeltaTime.html
- [U17] Time.captureFramerate — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-captureFramerate.html
- [U18] ScreenCapture.CaptureScreenshotIntoRenderTexture — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ScreenCapture.CaptureScreenshotIntoRenderTexture.html
- [U19] ScreenCapture.CaptureScreenshot — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ScreenCapture.CaptureScreenshot.html
- [U20] AsyncGPUReadback — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Rendering.AsyncGPUReadback.html
- [U21] AsyncGPUReadbackRequest — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Rendering.AsyncGPUReadbackRequest.html
- [U22] Recorder 5.1.7 manual (Editor-only statement) — https://docs.unity3d.com/Packages/com.unity.recorder@5.1/manual/index.html
- [U23] Recorder from the command line — https://docs.unity3d.com/Packages/com.unity.recorder@5.1/manual/CommandLineRecorder.html
- [U24] ProfilerRecorder — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Unity.Profiling.ProfilerRecorder.html
- [U25] ProfilerRecorderOptions — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Unity.Profiling.ProfilerRecorderOptions.html
- [U26] Memory Profiler module (counters) — https://docs.unity3d.com/6000.3/Documentation/Manual/ProfilerMemory.html
- [U27] Frame Timing Manager (manual) — https://docs.unity3d.com/6000.3/Documentation/Manual/frame-timing-manager.html
- [U28] FrameTimingManager (API) — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/FrameTimingManager.html
- [U29] Enable frame timing statistics for release builds — https://docs.unity3d.com/6000.3/Documentation/Manual/frame-timing-manager-enable.html
- [U30] Profiler.logFile — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Profiling.Profiler-logFile.html
- [U31] MemoryProfiler.TakeSnapshot — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot.html
- [U32] Memory Profiler package 1.1.11 (index, install) — https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.1/manual/index.html ; https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.1/manual/memory-profiler-install.html
- [U33] Memory Profiler: capture and import — https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.1/manual/snapshot-capture.html
- [U34] Memory Profiler: compare two snapshots — https://docs.unity3d.com/Packages/com.unity.memoryprofiler@1.1/manual/snapshots-comparison.html
- [U35] Performance Testing package 3.0.3 (index; Measure API) — https://docs.unity3d.com/Packages/com.unity.test-framework.performance@3.0/manual/index.html ; https://docs.unity3d.com/Packages/com.unity.test-framework.performance@3.0/api/Unity.PerformanceTesting.Measure.html (optional package; not required by this plan)
- [U36] Input System: Testing (InputTestFixture) — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Testing.html
- [U37] Input System: Actions/Bindings incl. interactive rebinding and JSON overrides — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.12/manual/ActionBindings.html (also verified at @1.14)
- [U38] Input System: Devices (onDeviceChange, disconnectedDevices) — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/Devices.html
- [U39] Input System: Gamepad (rumble, XInput, deadzones) — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.12/manual/Gamepad.html (also verified at @1.14)
- [U40] Input System: PlayerInput API — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/UnityEngine.InputSystem.PlayerInput.html
- [U41] Input System: InputUserChange / user management — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/UnityEngine.InputSystem.Users.InputUserChange.html ; https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/UserManagement.html
- [U42] Input System: UI support (InputSystemUIInputModule) — https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/manual/UISupport.html
- [U43] Managed code stripping — https://docs.unity3d.com/6000.3/Documentation/Manual/managed-code-stripping.html

Other
- [N1] NUnit Test Result XML format — https://docs.nunit.org/articles/nunit/technical-notes/usage/Test-Result-XML-Format.html
- [M1] System.Diagnostics.ConditionalAttribute — https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.conditionalattribute
- [F1] FFmpeg devices (gdigrab) — https://ffmpeg.org/ffmpeg-devices.html ; local `ffmpeg -h demuxer=gdigrab` and `ffmpeg -h filter=ddagrab` on the installed 8.1.2 build (ddagrab section of https://ffmpeg.org/ffmpeg-filters.html was not retrievable in full; options verified locally)

Local
- [L1] `C:\PFS\projects\bellwrought\Docs\MASTER_PROMPT.txt` (binding spec)
- [L2] `Docs\CLAUDE_RUNTIME.md`, `Docs\GOALS.md`, `Docs\ROLLBACK.md`, `Docs\RECALL_REPORT.md`
- [L3] `Tools\local.config.json`, `Tools\local.config.example.json`, `Tools\verify_environment.ps1`
- [L4] `Packages\manifest.json`; [L5] `ProjectSettings\ProjectSettings.asset`, `EditorBuildSettings.asset`
- [L6] `C:\PFS\library\cards\patterns\release-windows-powershell.md`, `unity\save-versioned-json.md`, `unity\perf-object-pool-generic.md`, `patterns\arch-event-bus.md`
- [L7] `Q:\PFS-Media\CLAUDE.md`, `Q:\PFS-Media\CONVENTIONS.md`, `Q:\PFS-Media\artifacts\README.md`

Not fetched (stated from general knowledge, flagged where used): WCAG 2.x SC 1.4.3 contrast ratio 4.5:1; daltonization matrices for CVD simulation.
