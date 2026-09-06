# WAVE_B_RULES.md — operating rules for Wave B write agents (B1–B6)

Binding for every Wave B agent. Root (the orchestrating session) integrates, runs Unity, and commits.
Read `CLAUDE.md`, `AGENTS.md`, `Docs/SHARED_CONTRACTS.md` (§9 assemblies, §15 ownership), `Docs/TASK_LEDGER.md`
(your F1 row), `Docs/QA_MATRIX.md` (your test ids), `Docs/BALANCE.md`, `Docs/ATTACK_CATALOG.md`, and your Wave A
source report before writing anything. Spec sections are in `Docs/MASTER_PROMPT.txt` (line map in `AGENTS.md`).

## 1. Where you work
- All agents work in the **same checkout**: `C:\PFS\projects\bellwrought`. There are no worktrees.
- Write **only** inside the folders §15 assigns to you (plus the per-domain `Editor/` subfolder rule in D-017).
  Every other path is read-only, including `Scripts/Contracts`, `Packages/`, `ProjectSettings/`, `Docs/**`,
  `.gitignore`, and other agents' folders. Need a change there? Put it under "Shared-contract change requested".
- Never write under `C:\Users\phoen\OneDrive\**`. Heavy media (`.blend`, renders, captures, video) goes to
  `Q:\PFS-Media` via `Tools/local.config.json`; only text metadata and exported FBX/PNG/WAV live in the repo.
- Path budget: keep repo paths under 200 characters; kebab/Pascal names per SHARED_CONTRACTS §13; never create
  reserved-name files (`con`, `aux`, `nul`, `prn`, `com1`…).

## 2. What you may run
- **Do not run git** (no add/commit/stash/checkout/reset/branch). Root commits your work after verification.
- **Do not run Unity** (`open_editor.ps1`, `run_editmode_tests.ps1`, `run_playmode_tests.ps1`, `build_windows.ps1`,
  `regenerate_unity_content.ps1`, `Unity.exe`). One editor instance per project; root owns it during Wave B.
- **Compile with** `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly <YourAsmdefName> -OutDir Logs\offline\<agent>`
  (for example `-Assembly Bellwrought.Combat -OutDir Logs\offline\b2`). It compiles your assembly and its
  dependencies with Unity's own Roslyn against the editor's modules and `Library/ScriptAssemblies` package DLLs.
  Use a private `-OutDir` so concurrent agents never overwrite each other's outputs. `-ListOnly` prints the plan.
  **Pass `-OutDir` as an absolute path** (`-OutDir C:\PFS\projects\bellwrought\Logs\offline\b2`). The session cwd is the
  read-only OneDrive folder; the wrapper now re-roots a relative path at the repo, but be explicit.
- **Write patch scripts to a file and run them.** The Bash tool's heredocs collapse backslash escapes and mangle
  apostrophes, which silently corrupts Windows paths, regexes and C# strings. Use the Write tool, then run the file.
  Attach the resulting `Logs\offline\<agent>\<Assembly>_compile.log` as evidence. `-WarnAsError` before you finish.
- If a dependency you do not own fails to compile (another agent is mid-edit), wait and retry; never edit it.
- Blender (B4, B5 art): only through `Tools\rebuild_art.ps1` / `Tools\validate_art.ps1` / `Tools\blender\*.py`
  with `--background --factory-startup`. Blender instances may run concurrently.
- Python analysis: `uv run --python 3.13 python <script>` (the `python` config key).

## 3. How you build
- Authority: exactly one owner per truth (SHARED_CONTRACTS §2). Presentation subscribes to events; it never mutates
  combat state. Attacks are data; animation events never subtract health. Bosses select the full branch at the
  tell and never read future input.
- Scenes and prefabs cannot be authored by hand (no editor for you, and hand-authored `.meta` GUIDs are forbidden).
  Author them **as code**: an editor-side generator in your domain's `Editor/` subfolder (D-017) that builds the
  scene/prefab deterministically through `UnityEditor` APIs. Root runs it through `regenerate_unity_content.ps1`.
  Mark generators with `[Bellwrought.Editor.ContentGenerator(order)]` on a `public static void Method(ContentContext ctx)`
  (B1 provides the attribute and context; until it lands, write the method and note it).
- New asmdefs: name references (never GUIDs), `autoReferenced: false`, exact reference sets from §9 (the EditMode
  test `Assemblies_NoForbiddenReferences` enforces them), `defineConstraints` only where §9 says so.
- Tests: EditMode tests for pure logic (no scene), PlayMode tests for MonoBehaviour behaviour. Every
  `Tests/<Mode>/<Domain>/` folder carries its own `Bellwrought.Tests.<Mode>.<Domain>.asmdef`; a test folder without
  one silently joins the parent test assembly and inherits the wrong references. Name them exactly as
  `Docs/QA_MATRIX.md` lists for your ids. Test fixtures that are MonoBehaviours go in a runtime test assembly
  (`Bellwrought.Tests.Fixtures` pattern), never in an Editor-only one.
- Editor assemblies of define-gated runtime assemblies carry the same `defineConstraints` (a generator that references
  `Bellwrought.Capture` lives in `Bellwrought.Capture.Editor` under `BELLWROUGHT_QA`); such generators only exist while the
  Development or QACapture profile is active (`Tools\activate_profile.ps1`), so root runs activation before regenerate.
- No stubs presented as done. If something cannot be finished, leave it visibly incomplete (a `// TODO(F1-xx)` with
  the reason) and list it under "Remaining risks".
- C# 9, no nullable annotations, explicit types on public APIs, `readonly struct` for events/snapshots, no LINQ or
  allocations on per-tick paths, no `FindObjectOfType` in gameplay code.

## 4. Evidence you must attach
- Compile log path(s) with `errors 0`.
- For data: the validator output (attack data, art validators, catalog cross-checks).
- For Blender: `validate_art.ps1 -Strict` output, export paths, preview contact-sheet paths on Q:.
- For tests you wrote: the list of test names and what each proves; root will run them and report the XML.
- Never claim a Unity-side result you did not observe. "Compiles offline" is the strongest claim you can make about
  Unity code; root confirms import, tests, captures.

## 5. Return format (mandatory, in this order)
```
Result: COMPLETE | PARTIAL | BLOCKED
Work completed: <what exists now, in the product's terms>
Files changed: <every path, one per line, marked new/modified>
Commands run: <exact command lines>
Evidence: <log/xml/png paths and the fact each proves>
Remaining risks: <numbered; include anything unverified>
Shared-contract change requested: <numbered, with the exact text you want in SHARED_CONTRACTS/Contracts, or "none">
```
Write the same report to `Docs/WaveB/<Bx>_<slug>_report.md` (your only allowed write under `Docs/`) before returning,
so a usage-limit termination cannot lose it. Write it incrementally: create it early, update it as you go.
