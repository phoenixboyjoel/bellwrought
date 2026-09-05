# GOALS.md — persistent /goal fenceposts

One active goal at a time. A goal is cleared only when the listed evidence exists in this repo
or in the Q:\PFS-Media evidence tree. Subagent reports are not evidence.

| # | Fencepost | State | Opened | Cleared | Evidence |
|---|---|---|---|---|---|
| 0 | Preserve, research, and architect | ACTIVE | 2026-09-04 | | Docs/CLAUDE_RUNTIME.md, Docs/ROLLBACK.md, Docs/RESEARCH_DOSSIER.md, Docs/WaveA/*, Docs/SHARED_CONTRACTS.md, scaffold compile log |
| 1 | Combat Laboratory | pending | | | |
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
- [ ] project scaffold compiles (Unity batchmode log with 0 errors) — **BLOCKED (R-001)**: the
      cached Unity Personal entitlement has expired for offline use and Unity Hub is signed out;
      batchmode exits 198 before importing. Joel must sign in to Unity Hub; then
      `Tools\verify_environment.ps1` → `Tools\open_editor.ps1 -Batch` (import, .meta generation,
      package resolve) → commit `packages-lock.json` → `Tools\run_editmode_tests.ps1` (42 Core
      tests) closes this and the next item. Everything the editor will compile has already been
      compiled offline with the editor's own Roslyn (Contracts, Core, Editor, Tests: 0 errors).
- [ ] baseline tests run (EditMode smoke test result XML)
- [x] all six Wave A reports complete (Docs/WaveA/A1..A6) — all accepted 2026-09-05 (A1 Partial: text-only research, footage deferred to F0-15; A2 Partial: Unity CLI runs staged but blocked by R-001; A5 rerun after the 429 termination)
- [ ] no unresolved P0 security, data-loss, licensing, or toolchain issue

## Mechanism note

The `/goal` slash command was not present in this session's skill listing; an invocation was
attempted and its result is recorded in Docs/CLAUDE_RUNTIME.md. This file is the durable
substitute: it is committed, one fencepost is ACTIVE at a time, and the root agent re-reads it at
every phase boundary. `/loop` (present) is used only for bounded monitoring.
