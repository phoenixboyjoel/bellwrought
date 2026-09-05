# PERFORMANCE.md — measured runs (template per A6 §6.8)

Targets (§27.1) at 1920×1080 exclusive fullscreen, quality High, VSync off, frame cap off:
frame median < 12 ms · P95 < 16.7 ms · main thread median < 9 ms · GPU median < 11 ms ·
combat GC 0 B/frame median after warmup · transition stall ≤ 250 ms · retry < 5 s. 1440p recorded, not gated.

(No run yet. Rows are appended by `run_performance_capture.ps1` and `run_memory_capture.ps1`.)

## Run 2026-09-05 - Combat Lab ten-minute soak (Fencepost 1)

Build QACapture aa04f26 (exe sha256 c8b0d73dc40e), 1920x1080 exclusive, High, VSync/cap off. Scenario `player-lab-soak-10min`
(loop script: a light attack every 90 ticks against the frozen Practice Effigy in CaptureStage), seed 4, 36000 ticks, player
exit 0 after 625.5 s, errors logged 0, exceptions 0. Machine: RTX 4070 Ti SUPER, D3D12.

| metric | value | target | verdict |
|---|---|---|---|
| frameMedianMs | 1.2394 | < 12 | pass |
| frameP95Ms | 3.4756 | < 16.7 | pass |
| mainThreadMedianMs | 1.0769 | < 9 | pass |
| gpuMedianMs | 0.4844 | < 11 | pass |
| gcBytesPerFrameMedian | 0 | 0 | pass |

Evidence: `TestResults/Performance/2026-09-05_aa04f26_player-lab-soak-10min_1080p_20260905-160218.md`; perf.json and player.log under
`Q:\PFS-Media\artifacts\BELLW\qa-captures\performance\2026-09-05_aa04f26_qacapture\`. Caveat: the Lab is light content
(one effigy, no boss); the numbers bound the engine/presentation overhead, not a boss fight. The 1440p run and the Release-Perf
variant (D-011) are Fencepost 2 work.
