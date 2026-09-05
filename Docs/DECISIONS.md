# DECISIONS.md — architecture and production decisions (ADR-style, newest at the bottom)

Each entry: context, decision, alternatives rejected, consequences. Numbers from the master prompt
are starting values unless a capture/playtest changed them (then the evidence is linked).

## D-001 Repository location and heavy-media placement (2026-09-04)
- Context: session cwd is the read-only OneDrive folder; studio root cascade requires repos under
  `C:\PFS\projects\<slug>` and raw media on `Q:\PFS-Media`. Master prompt wants `ArtSource/`,
  `Captures/`, `Builds/` inside the repo.
- Decision: repo `C:\PFS\projects\bellwrought` (code `BELLW`). Repo keeps code, Unity project, docs,
  tests, Blender *generator scripts* and small generated exports. `.blend` sources go to
  `Q:\PFS-Media\source\<category>\bellwrought_<subject>\` with `origin: self` sidecars
  (`LicenseRef-PFS-Proprietary`, `redistributable: false`). QA captures go to
  `Q:\PFS-Media\artifacts\BELLW\qa-captures\`; release archives to `artifacts\BELLW\builds\`.
  Repo `Captures/`, `Builds/`, `TestResults/`, `Logs/` hold only text metadata (gitignored otherwise).
  Machine paths live in gitignored `Tools/local.config.json`.
- Rejected: repo in OneDrive (data-loss bugs); junctions from repo folders to Q: (studio template
  forbids junctions near Unity; git treats junction contents as files); a new `Q:\PFS-Media\source\_projects`
  tree (undocumented convention change). `TODO(joel):` confirm `artifacts\BELLW\qa-captures` is an
  acceptable home for QA footage or name a preferred tree.
- Consequences: every wrapper resolves paths from `local.config.json`; Q: must be mounted for art
  rebuilds and captures.

## D-002 Unity editor version (2026-09-04)
- Decision: Unity **6000.3.21f1** (Unity 6.3 LTS). It is installed, has Windows IL2CPP+Mono modules,
  ships the URP template, and matches the studio `unity-game` template ("Unity 6.3 LTS").
- Rejected: 6000.0.74f1 (older LTS used by sibling projects; older URP/Input System); 6000.4.4f1 and
  6000.5.6f1 (non-LTS supported releases; the master prompt prefers stable LTS).
- Consequences: package versions are pinned to what 6000.3 resolves (A2 report); no editor upgrade
  during the assignment.

## D-003 `/goal` substitute (2026-09-04)
- Context: `/goal` is a UI-only command in Claude Code 2.1.139; the Skill tool refuses it.
- Decision: `Docs/GOALS.md` is the durable ledger with exactly one ACTIVE fencepost and explicit
  completion evidence; the root agent re-reads it at every phase boundary. `/loop` (available) is
  used only for bounded monitoring (15-minute Wave A check, stops when Wave A ends).
- Consequences: the user may also run `/goal <text>` themselves; that does not replace the ledger.

## D-004 Scaffold source (2026-09-04)
- Decision: scaffold from the editor's own `com.unity.template.3d-cross-platform-17.0.14.tgz`
  (`package/ProjectData~`), trimmed: removed collab-proxy, visualscripting, timeline, rider,
  ai.navigation (add only if a boss needs it); kept inputsystem, URP, test-framework, ugui (TMP),
  ide.visualstudio. Template `Assets/Settings` and `Scenes` moved under `Assets/Bellwrought/`
  with their `.meta` files before first import (GUIDs preserved). `activeInputHandler: 1`
  (Input System only). companyName/productName set.
- Rejected: `-createProject` into a non-empty directory (undocumented behavior); Hub-driven
  creation (not scriptable).
- Consequences: first import must run through the CLI wrapper once the license refreshes (R-001).

## D-005 Wave A execution mode (2026-09-04)
- Decision: six `general-purpose` background agents carrying the A1–A6 contracts (definitions also
  written to `.claude/agents/wave-a*.md` for future sessions). Each owns only its report files;
  A1 also owns the four research documents; A2 owns `TECHNICAL_SOURCE_LOG.md`.
- Consequences: root reconciles into `SHARED_CONTRACTS.md`, `TASK_LEDGER.md`, `QA_MATRIX.md`,
  `ASSET_MANIFEST.md`, `BALANCE.md`, `CAPTURE_INDEX.md` after all six return.
