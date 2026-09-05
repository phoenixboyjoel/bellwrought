# CRITIC_CYCLES.md — fresh adversarial critic cycles (template per A6 §8.1)

Rules: critics never implemented what they score; they receive only the build (path or zip hash),
capture folders, PERFORMANCE.md, test XML, and controls. Every defect cites a capture id + timecode.
A meaningful change after the final score reopens the cycle (`verify_release.ps1 -FinalGate`).

## Cycle template
```
## Cycle <n> — <date> — build <git7> — exe sha256 <first 12> — critics: <ids>
Inputs: <Q: capture sessions>, PERFORMANCE.md run <id>, TestResults <paths>
| # | Category | Evidence id(s) | Critic 1 | Critic 2 | Critic 3 | Mean | Gate | Pass |
| 1 | neutral input response | … | | | | | ≥8.8 | |
| … | (38 categories, §28.1) | | | | | | | |
Overall mean __ (≥8.8) · Min category __ (≥8.0) · Odran __ (≥9.0) · per boss ≥8.7 · per weapon identity ≥8.7
P0/P1 open · placeholder material · staged capture · recurring exception · KBM route · controller route
Ranked defects (top 5 per critic, merged by player harm)
Fix log since previous cycle
```

(No cycle has run yet.)
