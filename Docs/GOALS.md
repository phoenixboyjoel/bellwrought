# GOALS.md — persistent /goal fenceposts

One active goal at a time. A goal is cleared only when the listed evidence exists in this repo
or in the Q:\PFS-Media evidence tree. Subagent reports are not evidence.

| # | Fencepost | State | Opened | Cleared | Evidence |
|---|---|---|---|---|---|
| 0 | Preserve, research, and architect | CLEARED | 2026-09-04 | 2026-09-05 | Docs/CLAUDE_RUNTIME.md, Docs/ROLLBACK.md (tag `v0.1.0-fencepost0`), Docs/RESEARCH_DOSSIER.md, Docs/WaveA/A1..A6, Docs/SHARED_CONTRACTS.md, `Logs/unity_editor_20260905-*.log` (batch import exit 0, 0 errors), `TestResults/EditMode/20260905-101314.xml` (42/42), `Logs/offline/*_compile.log` (5 assemblies 0 err/0 warn) |
| 1 | Combat Laboratory | ACTIVE | 2026-09-05 | | see Fencepost 1 section below |
| 2 | Golden Boss vertical slice (Morrowfang) | pending | | | |
| 3 | Complete boss roster | pending | | | |
| 4 | Complete demonstration (hub, Pilgrimage, Vows) | pending | | | |
| 5 | Verified release | pending | | | |

## Fencepost 0 — exact goal text

> BELLWROUGHT has a preserved Git baseline; verified Fable 5.1 Extra session; verified Unity and
> Blender toolchain; completed primary-source research dossier; approved original product
> architecture; explicit boss, combat, art, test, and file-ownership contracts; and a clean project
> scaffold that opens and builds without errors. No broad gameplay implementation begins before
> these conditions are evidenced.

Completion conditions (all required):
- [x] workspace preserved (baseline commit + tag + off-drive bundle) — see Docs/ROLLBACK.md
- [x] tool paths and versions known — see Docs/CLAUDE_RUNTIME.md
- [x] research outputs exist (Docs/RESEARCH_DOSSIER.md 38 entries, REFERENCE_PRINCIPLES.md 19, BOSS_PATTERN_MATRIX.md, ANTI_PATTERN_REGISTER.md 20/20, TECHNICAL_SOURCE_LOG.md) — text-only; footage gap recorded (D-013, F0-15)
- [x] architecture reconciled (Docs/DECISIONS.md D-001..D-014, SHARED_CONTRACTS.md, TASK_LEDGER.md, QA_MATRIX.md, ASSET_MANIFEST.md, BALANCE.md, CAPTURE_INDEX.md, RISK_REGISTER.md) — A5 art-direction section to be merged when its report lands
- [x] project scaffold compiles (Unity batchmode log with 0 errors) - R-001 resolved by the Unity Hub sign-in
      2026-09-05; `open_editor.ps1 -Batch` exit 0 (27 s), Bee compiled all `Bellwrought.*` assemblies, manifest
      pruned back to the 8 pins after Unity injected template defaults; `packages-lock.json` committed
- [x] baseline tests run (EditMode smoke test result XML) - `TestResults/EditMode/20260905-101314.xml`
      Passed 42/42 (first run 35/42; the 7 failures were test-infrastructure faults fixed at the cause:
      float tolerance and an Editor-only fixture assembly; the assertions' intent is unchanged)
- [x] all six Wave A reports complete (Docs/WaveA/A1..A6) — all accepted 2026-09-05 (A1 Partial: text-only research, footage deferred to F0-15; A2 Partial: Unity CLI runs staged but blocked by R-001; A5 rerun after the 429 termination)
- [x] no unresolved P0 security, data-loss, licensing, or toolchain issue - R-001 MITIGATED (recurs monthly;
      `verify_environment.ps1` detects it), R-002 MITIGATED, R-010 MITIGATED; no secrets in the repo

## Fencepost 1 - exact goal text (ACTIVE, opened 2026-09-05)

> The Combat Laboratory proves the melee core before any boss exists: the player (The Unfinished)
> with all three weapons fights the Break Dummy under the 60 Hz fixed-step clock, with baked
> capsule hit truth, guard/perfect-guard/dodge/Break resolved by the single CombatResolver, camera
> and input authority in place, presentation events driving VFX/SFX/UI without touching combat truth,
> the F8 Frame Lab and F2 capture rig producing frame-stepped evidence, and the Development build
> profile producing a runnable Windows x64 player. Fairness, readability, and responsiveness are
> judged on captures, not on code review.

Completion conditions (all required; each needs an evidence path, per SHARED_CONTRACTS section 15 and MASTER_PROMPT section 16.9):
- [ ] Build Profile assets exist (Development, QACapture, ReleaseWin64) and `build_windows.ps1 -Profile Development` exits 0 with a runnable player
- [x] Player controller: movement, stamina, dodge (i-frames from baked ticks), guard, perfect guard, three weapon movesets from validated Attack ScriptableObjects; state machine matches the 35-state `PlayerState` enum - 61 Combat EditMode + 26 PlayMode tests green; 34 definitions generated from attacks.json (hit shapes are synthesized placeholders until HitShapeBaker, see F1-08)
- [x] Input authority (Input System 1.20.0): tick-measured buffers, controller + keyboard/mouse, rebinding-ready; camera authority (Cinemachine 3.1.7) with fixed 2.5D framing and lock-on - Input/Camera EditMode + PlayMode tests green (P26 device switch <= 15 frames); hardware controller truth still pending (Session C)
- [x] Break Dummy: `IDamageable`/`IBreakable` target with guard pressure, Break window, and posture recovery, driven by the same resolver as future bosses - Practice Effigy prefab + definition generated; 30 Bosses tests green (EditMode + PlayMode)
- [x] Blender content: player rig + three weapons exported through `rebuild_art.ps1`; `validate_art.ps1 -Strict` exit 0 (root re-run 16/16 OK 2026-09-05; FBX imported by Unity, 106 animator states bound)
- [x] Combat Lab scene with presentation layer (hit contact FX/SFX/UI subscribing to EventBus only); F1 diagnostics, F2 capture, F8 Frame Lab compiled out of Release - `Scenes/CombatLab.unity` + `CaptureStage.unity` generated (pass 2, 0 errors); Diagnostics/Capture assemblies are define-gated (Release profile carries no defines)
- [x] `run_editmode_tests.ps1` and `run_playmode_tests.ps1` green; replay-hash determinism test passes - EditMode 220/220
      (`TestResults/EditMode/20260905-142954.xml`), PlayMode 70/70 + 1 ignored in batchmode (`TestResults/PlayMode/20260905-150822.xml`;
      `PM_Determinism_ReplayHashMatches` and `EM_Determinism_ReplayHashMatches` pass at 60/30/120 fps and irregular deltas)
- [x] `capture_combat_lab.ps1` produces frame-stepped captures on Q:; `Tools/analyze/contact_analyzer.py` reports contact-to-outcome latency within BALANCE.md limits for all three weapons - QACapture f1fe8cc, seed 1:
      vigil/maul/glaive full kits each 1323 ticks, 8 hits, |T_hit - T_vis| = 0 ticks, 0 flags, contactPass true; 5 review cameras x 1323 PNG -> mp4/strips under
      `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-05_f1fe8cc_qacapture\`; mirrors in `Captures/CombatLab/`, rows in `Docs/CAPTURE_INDEX.md`
- [ ] Critic cycle 1 on the Combat Lab captures recorded in Docs/CRITIC_CYCLES.md with fixes at the cause (no particle/hit-stop masking)
- [ ] `run_all_gates.ps1 -Fencepost 1` exits 0

## Mechanism note

The `/goal` slash command was not present in this session's skill listing; an invocation was
attempted and its result is recorded in Docs/CLAUDE_RUNTIME.md. This file is the durable
substitute: it is committed, one fencepost is ACTIVE at a time, and the root agent re-reads it at
every phase boundary. `/loop` (present) is used only for bounded monitoring.
