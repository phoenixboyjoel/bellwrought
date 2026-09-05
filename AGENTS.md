# AGENTS.md — subagent contracts for BELLWROUGHT

The root agent owns product definition, shared contracts, package/project settings, task
decomposition, conflict resolution, integration, evidence review, quality judgment, the final
build, and final truth. Subagents receive bounded contracts and must return evidence.

## Required return format (every agent, every time)

```markdown
## Result
Pass / Partial / Blocked
## Work completed
## Files changed
- path
## Commands run
- command — exit/result
## Evidence
- tests / captures / logs
## Remaining risks
## Shared-contract change requested
None / exact request
```

## Master prompt section map (`Docs/MASTER_PROMPT.txt`, 1-based lines)

| § | Topic | Lines |
|---|---|---|
| 1 | Creative thesis | 25–71 |
| 2 | Product shape | 73–137 |
| 3 | Scope protection | 140–188 |
| 4 | Research requirements | 190–278 |
| 5–7 | Operating contract, /goal fenceposts, /loop and quality loops | 281–522 |
| 8 | Subagent orchestration (Waves A–E) | 525–820 |
| 9 | Toolchain, repository, command contract | 823–962 |
| 10 | Technical architecture | 966–1206 |
| 11 | Visual direction and 2.5D camera | 1208–1456 |
| 12 | Controls, resources, core combat rules | 1458–1758 |
| 13 | Weapon roster | 1760–2247 |
| 14 | Hub | 2249–2341 |
| 15 | Universal boss contract | 2343–2583 |
| 16 | Morrowfang | 2585–2910 |
| 17 | Dame Avel | 2912–3199 |
| 18 | Root-Crowned Behemoth | 3201–3434 |
| 19 | Orra and Pell | 3436–3687 |
| 20 | Cardinal Veyr | 3689–3943 |
| 21 | Odran | 3945–4301 |
| 22 | Pilgrimage, Resonances, Vows, seventh boss gate | 4303–4480 |
| 23 | Front-end, HUD, tutorial, accessibility | 4482–4709 |
| 24 | Audio, music, VFX, impact | 4711–4947 |
| 25 | Blender pipeline | 4949–5163 |
| 26 | Testing, capture, playtesting, evidence | 5165–5402 |
| 27 | Performance, memory, release engineering | 5404–5520 |
| 28 | Critic rubric | 5522–5614 |
| 29–33 | Milestones, release checklist, failure recovery, docs, final response | 5616–6072 |

## Wave A (read-only research and architecture) — outputs

| Agent | Owned outputs |
|---|---|
| A1 Genre and Boss-Design Researcher | `Docs/WaveA/A1_genre_boss_design_report.md`, `Docs/RESEARCH_DOSSIER.md`, `Docs/REFERENCE_PRINCIPLES.md`, `Docs/BOSS_PATTERN_MATRIX.md`, `Docs/ANTI_PATTERN_REGISTER.md`, `Research/ReferenceBoard/README.md` |
| A2 Unity and Blender Technical Director | `Docs/WaveA/A2_technical_director_report.md`, `Docs/TECHNICAL_SOURCE_LOG.md` (temp projects only in the scratchpad) |
| A3 Melee Combat Architect | `Docs/WaveA/A3_melee_combat_architect_report.md` |
| A4 Boss Systems and Fairness Architect | `Docs/WaveA/A4_boss_systems_fairness_report.md` |
| A5 Art, Animation, Audio, Interface Director | `Docs/WaveA/A5_art_animation_audio_ui_report.md` |
| A6 QA, Accessibility, Performance, Release Architect | `Docs/WaveA/A6_qa_accessibility_perf_release_report.md` |

Wave A agents never edit any other file, never run git write commands, and never touch the Unity
project in this repo. Definitions for the record: `.claude/agents/wave-a*.md`.

Waves B–E ownership is defined in `Docs/SHARED_CONTRACTS.md` after Wave A reconciliation.
