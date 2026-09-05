# RELEASE_EVIDENCE.md — the Fencepost 5 evidence ledger

| Item (§30) | State | Evidence |
|---|---|---|
| Git baseline and working branch | done | `Docs/ROLLBACK.md` |
| Rollback tested | done | `Docs/ROLLBACK.md` |
| Unity version verified | done | `Docs/CLAUDE_RUNTIME.md` (6000.3.21f1) |
| Blender version verified | done | `Docs/CLAUDE_RUNTIME.md` (5.2.0 LTS) |
| Package versions pinned | partial | `Packages/manifest.json` pinned; `packages-lock.json` pending first licensed resolve |
| No unapproved dependency | done | D-010 |
| CLI wrappers pass | pending | |
| Title review | not performed | required before any public release; storefront work is out of scope (spec L21, §3) |
| Save path disclosure | pending | `%USERPROFILE%\AppData\LocalLow\Phoenix Feather Studios\BELLWROUGHT\` (vessel.json, settings.json, .bak) |
| Player.log allowlist | none | any allowlisted pattern needs a justification row here |

Every other §30 item is `pending` until its gate runs.
