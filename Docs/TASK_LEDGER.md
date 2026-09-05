# TASK_LEDGER.md — open work, owners, and the evidence that closes each item

States: `open`, `active`, `blocked(<reason>)`, `done(<evidence>)`. One active fencepost at a time (`Docs/GOALS.md`).

## Fencepost 0 — Preserve, research, architect

| ID | Task | Owner | State | Evidence |
|---|---|---|---|---|
| F0-01 | Preserve baseline, rollback test, off-drive bundle | root | done | `Docs/ROLLBACK.md` (b0e455b, tag, bundle sha256) |
| F0-02 | Verify session/model/effort/capabilities/toolchain | root | done | `Docs/CLAUDE_RUNTIME.md` |
| F0-03 | Studio recall (prior art) | root | done | `Docs/RECALL_REPORT.md` |
| F0-04 | Wave A1 research (dossier, principles, matrix, anti-patterns, board) | A1 | done (Partial: text-only, no footage) | `Docs/RESEARCH_DOSSIER.md` (38 entries), `REFERENCE_PRINCIPLES.md`, `BOSS_PATTERN_MATRIX.md`, `ANTI_PATTERN_REGISTER.md`, `Research/ReferenceBoard/README.md` |
| F0-05 | Wave A2 toolchain audit | A2 | done (Partial: Unity CLI blocked by license R-001; Blender pass) | `Docs/WaveA/A2_*`, `Docs/TECHNICAL_SOURCE_LOG.md` |
| F0-06 | Wave A3 combat architecture | A3 | done | `Docs/WaveA/A3_*` |
| F0-07 | Wave A4 boss architecture | A4 | done | `Docs/WaveA/A4_*` |
| F0-08 | Wave A5 art/audio/UI direction | A5 (rerun) | done (581 lines; probes behind every bpy claim) | `Docs/WaveA/A5_*` |
| F0-09 | Wave A6 QA/release architecture | A6 | done | `Docs/WaveA/A6_*` |
| F0-10 | Reconcile → SHARED_CONTRACTS, DECISIONS, RISK_REGISTER, QA_MATRIX, ASSET_MANIFEST, BALANCE, CAPTURE_INDEX, TASK_LEDGER | root | done (A5 art section merged; D-015/D-016) | this file + siblings |
| F0-11 | Scaffold: manifest pinned to A2's resolved set; EditorBuildSettings scene path; first batchmode import with 0 errors | root | done 2026-09-05 (license refreshed by Hub sign-in; `open_editor.ps1 -Batch` exit 0 in 27 s, 0 `error CS`; Unity re-injected 12 default packages once, manifest pruned back to the 8 pins + modules, second import stable) | `Logs/unity_editor_20260905-*.log`; `Packages/manifest.json` |
| F0-12 | Baseline EditMode smoke test via CLI (XML) | root | done 2026-09-05 (first run 35/42: float tolerance + PoolProbe living in an Editor-only assembly; fixed via runtime `Bellwrought.Tests.Fixtures` asmdef; rerun 42/42, editor log 0 error/exception signatures) | `TestResults/EditMode/20260905-101314.xml` (Passed 42/42), `.md` summary |
| F0-13 | Write `Bellwrought.Contracts` assembly from SHARED_CONTRACTS §2–§6 (interfaces, enums, events, XorShift128, InputIntent, HitRequest, ScenarioDefinition) | root | done (offline Roslyn compile exit 0; editor import pending R-001) | `Assets/Bellwrought/Scripts/Contracts/*.cs` (8 files, asmdef); `Logs/contracts_offline_compile_01.log` |
| F0-16 | Materialize remaining Tools wrappers (13) + `compile_offline.ps1`; `Bellwrought.Core` clock/driver/EventBus/pool/world-query + Editor BuildCommands/ContentCommands skeletons; offline-compiled | B1 (infra scope) | done (root re-ran compile_offline All: 4 assemblies 0 err/0 warn; 18 scripts parse clean; 198 path proven) | `Docs/WaveB/B1_infra_report.md`; `Logs/offline/*_compile.log` |
| F0-17 | Blender pipeline library (`Tools/blender/bw_pipeline/*`, spec §25.9 validators, `export_all.py`, `render_previews.py`) exercised on a generated smoke rig | B4-pipeline (infra scope) | done (root re-ran smoke → 3 validators → FBX export → re-import validation, all exit 0; socket set patched to A5's contract) | `Docs/WaveB/BLENDER_PIPELINE_report.md`; root run in scratch `ROOT_BL2` |
| F0-14 | Commit `packages-lock.json` after first resolve | root | done 2026-09-05 (registry resolved online: URP 17.3.0, shadergraph 17.3.0, burst 1.8.30, collections 2.6.8, mathematics 1.3.3, splines 2.9.0, inputsystem 1.20.0, cinemachine 3.1.7, animation.rigging 1.4.1, test-framework 1.6.0 + performance 3.5.0, ugui 2.0.0, memoryprofiler 1.1.12, ide.visualstudio 2.0.28) | `Packages/packages-lock.json` |
| F0-15 | Footage frame-step of reference trailers to replace EST timings (A1 gap) | B6 (with capture rig) at Fencepost 2 | open | `BOSS_PATTERN_MATRIX.md` Section D updated; clips on Q: only |

## Fencepost 1 — Combat Laboratory (opens when F0-10..F0-14 are done)

| ID | Task | Owner | Closes with |
|---|---|---|---|
| F1-01 | Core: `SimulationDriver`, `CombatClock`, `EventBus`, `ComponentPool` (card), `PhysxWorldQuery`, `GameFlow`, `SettingsService`, `SaveService` (card), `BuildInfo`, `BuildCommands`, `ContentCommands` | B1 — done offline 2026-09-05 (22 EditMode tests written; profiles/Bootstrap generators); Unity run pending | EditMode tests E20–E21, E24; `Tools/*.ps1` all 15 wrappers pass on the scaffold; `build_windows.ps1 -Profile Development` produces an exe |
| F1-02 | Player: state machine (35 states), motor, resources, InputBuffer, LockState, `IPlayerObservable`; Combat: `AttackDefinition`, `WeaponDefinition`, tracks, `HitDetection`, `CombatResolver`; all 33 move data rows for three weapons | B2 — done offline 2026-09-05 (root re-compiled 7 assemblies -WarnAsError 0/0; 61 EditMode + 26 PlayMode tests written; attacks.json 372 fields cross-checked); Unity run pending | A3 §10.2/10.3 tests EM_*/PM_* green; `player-*-full-kit` scenarios pass contact ±1 tick |
| F1-03 | Input: `InputSystemSource`, `.inputactions` (KBM + Gamepad + Developer map), rebinding + conflicts + persistence, glyphs ≤250 ms, dead zones, rumble service; Camera: modes, `ICameraFrame(Query)`, impulse budget, Cinemachine 3.1.7 rig | B3 — done offline 2026-09-05 (Input/Camera + 4 test assemblies 0/0); Unity run pending | E22, P04, P19, P26 green; camera stable in Combat Lab captures |
| F1-04 | Player + three weapon models, rig, first-pass animation set (all 33 moves + locomotion/dodge/guard/hurt/heal/death), materials, previews, deterministic export, validators | B4 — done 2026-09-05 (offline: root re-ran `validate_art.ps1 -Strict` 16/16 OK; previews inspected; 94 clips, 32/32 catalog attacks tick-exact; Unity import of the FBX pending). Note: the ledger said 33 moves, ATTACK_CATALOG has 32 player rows — 32 is the count | `rebuild_art.ps1`/`validate_art.ps1` pass; contact sheets on Q:; imported clips validate against attack data |
| F1-05 | Boss framework skeleton + Break dummy (Practice Effigy) for the Lab | B5 — done offline 2026-09-05 (23 pure tests executed on .NET, 7 need the editor); boss geometry adopts IAttackTrackSource at F2; Unity run pending | dummy takes Break, exposes `IBreakable`; E12/E13 scaffolding compiles |
| F1-06 | HUD, audio routing (mixer groups/snapshots), VFX framework, Combat Lab scene, Frame Lab (F8), capture (`ScenarioRunner`, analyzer, `PerfRecorder`), accessibility foundations, F1/F2 dev menus | B6 — done offline 2026-09-05 (root re-compiled 9 assemblies -WarnAsError 0/0; 48 tests written, 29 pure tests executed on .NET; analyzer validated the analysis schema); Unity run pending | `capture_combat_lab.ps1` produces analysis JSON with `contactPass`; P25–P29 green |
| F1-07 | Five-minute live Combat Lab session without console errors; combat-kernel rubric | root | capture ids in `CAPTURE_INDEX.md`; `Reports/Playtests/f1-combat-kernel.md` |
| F1-08 | `HitShapeBaker`: bake `HitShapeTrack`s from the imported FBX socket motion (wpn_root/base/mid/tip per tick) replacing the 34 synthesized placeholder tracks; cross-check contact ticks against `clips.json` | root or B2 follow-up | `WeaponData` reports 0 synthesized tracks; `HitShapeSource.Baked` on every attack; contact analyzer within BALANCE limits |
| F1-09 | Root integration run 2026-09-05: import 0 errors; EditMode 220/220; PlayMode 70/70 + 1 ignored; content generation 16 generators 0 errors; real bugs fixed at the cause (InputBuffer expiry, motor overlap timer overflow, audio voices auto-play, VFX culling, pause input gating, audio snapshot on scene ready) | root | done - commits 882df8f, f439a0f |
| F1-10 | Capture throughput: five 1080p PNG streams per tick run the QACapture player at ~3 ticks/s (1323-tick kit = ~400 s; the first run hit a 400 s exit budget at tick 1316). Options: JPEG/half-res review cameras, fewer default cameras, or raising the default budget; keep the hitbox/root cameras lossless. | root / B6 follow-up | a full-kit capture completes under 3 min with the analyzer still reading contact frames |
| F1-11 | Scripted full-kit scenarios drift out of the effigy's reach after the dodge cluster (vigil seed 1: 8 hits by tick 512, nothing lands in the remaining ~800 ticks; side/hitbox strips show the player leaving frame). Add approach/re-center rows before each attack cluster so every move in the kit lands at least once. | B6 follow-up (ScenarioCatalog) | every attack id in the kit appears in the analysis hit table |

## Fencepost 2–5

Populated when Fencepost 1 closes (Golden Boss tasks per spec §8 Wave B5/C1; roster per Wave C; demo per Wave D; release per Wave E).
