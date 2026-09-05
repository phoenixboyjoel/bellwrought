# RECALL_REPORT.md — prior art search before implementation (studio `recall` protocol)

Searched 2026-09-04, in the studio-mandated order. "Not found" is stated where nothing matched.

| Source | Looked for | Found |
|---|---|---|
| `C:\PFS\vault\30-Knowledge\` | any learning note | Directory is empty. Nothing to apply. |
| `C:\PFS\vault\99-Agent\LESSONS.md` | engine/pipeline/scope lessons | Two `high` meta lessons only: learnings live in the vault; nothing load-bearing in OneDrive (data-loss bugs confirmed). Applied: repo placed at `C:\PFS\projects\bellwrought`. |
| `C:\PFS\library\INDEX.md` | Unity combat, camera, boss, pooling, save, PowerShell | Reusable cards: `unity-perf-object-pool-generic` (IL2CPP-safe pool; engine `>=6000.0 <6000.5`), `unity-save-versioned-json` (atomic versioned JSON save; used in 2 projects), `patterns-arch-event-bus` (subscription-lifetime pattern), `patterns-release-windows-powershell` (unattended .ps1 preamble and 5.1 gotchas), `python-fs-atomic-write`, `unity-editor-model-postprocessor` (glb collision-suffix import). Template `unity-game` (Unity 6.3 LTS, glTFast, no junctions into Assets/). No card exists for melee combat, hitbox sweeps, boss state machines, Cinemachine framing, input buffering, frame capture, or Blender rig generation. |
| `Q:\PFS-Media\index\assets.jsonl` (23 assets) | swords, hammers, polearms, hounds, knights, bells, arenas, audio | `char.knight.errant.a` (CC0 model) exists but BELLWROUGHT requires bespoke original silhouettes; not used. `audio.sfx.sword.impact.a` is CC-BY-4.0 (Freesound layer) with an attribution burden; not used. Ansimuz/Elthen/CnrkiiART pixel kits and the Synty lamp post are 2D or Asset-Store-EULA and unusable here. No 3D boss, weapon, or arena asset exists. |
| `C:\PFS\vault\10-Projects\*\decisions\` | ADRs on Unity combat, camera, Blender pipeline | No `decisions/` directories exist in any project. No prior ADRs. |
| `C:\PFS\vault\40-Library\` | clipped sources on Souls combat / boss design | Folders exist (attachments, clips, refs, transcripts); no BELLWROUGHT-relevant material identified by filename. |
| Sibling Unity projects | conventions and CLI scripts | `fur-ever-yours` (6000.0.74f1, FMOD, MCP-for-Unity bridge notes; no .ps1 wrappers), `bloom-sort`/`critfall` (6000.4.4f1). `fur-ever-yours/CLAUDE.md` records: quote a spaced `-projectPath` as one argument. BELLWROUGHT paths contain no spaces. |
| Prior BELLWROUGHT work | any folder or file named *bellwrought* under C:\PFS or Q:\PFS-Media | None. |

Conclusion: no prior combat, boss, camera, capture, or Blender-generation code exists in the
studio. The save card and pool card will be copied (with `pfs:` stamps) when Wave B needs them.
Everything else is written new, and this file is the record that the search happened.
