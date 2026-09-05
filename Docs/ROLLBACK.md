# ROLLBACK.md — baseline, rollback procedure, and evidence

## Baseline

| Item | Value |
|---|---|
| Repository | `C:\PFS\projects\bellwrought` |
| Branch | `main` |
| Baseline commit | `b0e455b36225a7d82a642042f44c44cd95a8c32d` |
| Baseline tag | `v0.0.0-baseline` |
| Off-drive bundle | `Q:\PFS-Media\artifacts\BELLW\rollback\PFS_BELLW_GitBundle_v0.0_2026-09-04.bundle` |
| Bundle SHA-256 | `83cf42930aab9bd761266570a231ea4bec499166863d70bb2ca97f88df643ce1` |
| Binding spec copy | `Docs/MASTER_PROMPT.txt`; SHA-256 in `Docs/MASTER_PROMPT.sha256` |

## Rollback test (2026-09-04) — PASS

1. Committed a probe file `Docs/_rollback_probe.md` as commit `417fa1cd54e026623860895797b4ef20d46baf29`.
2. Ran `git reset --hard v0.0.0-baseline`.
3. Verified `HEAD == b0e455b3…` and the probe file was gone. Working tree clean.

## Procedure

Roll back the working tree to any tag or commit (destroys uncommitted work; commit or stash first):

```powershell
Set-Location C:\PFS\projects\bellwrought
git status --porcelain            # must be empty, or stash/commit first
git reset --hard <tag-or-commit>
git clean -fd -e Tools/local.config.json -e Library -e Logs -e TestResults -e Builds -e Captures
```

Restore the repository from the off-drive bundle if `.git` is lost:

```powershell
git clone "Q:\PFS-Media\artifacts\BELLW\rollback\PFS_BELLW_GitBundle_v0.0_2026-09-04.bundle" C:\PFS\projects\bellwrought-restored
```

Unity `Library/` is regenerated on the next editor open; it is never part of rollback.

## Rollback points (append one row per phase gate)

| Tag | Commit | Date | What it preserves |
|---|---|---|---|
| `v0.0.0-baseline` | `b0e455b` | 2026-09-04 | Empty preserved baseline + binding spec |
| `v0.1.0-fencepost0` | `fda4548` | 2026-09-05 | Fencepost 0 cleared: Wave A research + reconciled architecture, Contracts/Core/Editor/Tests assemblies, 15 Tools wrappers, Blender pipeline, first licensed Unity import, 42/42 EditMode. Bundle `Q:\PFS-Media\artifacts\BELLW\rollback\PFS_BELLW_GitBundle_v0.1_fencepost0_2026-09-05.bundle` (615,780 bytes, `git bundle verify` OK) SHA-256 `2d3cef212e831650cb215b12e3e2cd3dd12670b35a03999c8ded3f60c944e3ad` |
