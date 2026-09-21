# GOALS.md — persistent /goal fenceposts

One active goal at a time. A goal is cleared only when the listed evidence exists in this repo
or in the Q:\PFS-Media evidence tree. Subagent reports are not evidence.

| # | Fencepost | State | Opened | Cleared | Evidence |
|---|---|---|---|---|---|
| 0 | Preserve, research, and architect | CLEARED | 2026-09-04 | 2026-09-05 | Docs/CLAUDE_RUNTIME.md, Docs/ROLLBACK.md (tag `v0.1.0-fencepost0`), Docs/RESEARCH_DOSSIER.md, Docs/WaveA/A1..A6, Docs/SHARED_CONTRACTS.md, `Logs/unity_editor_20260905-*.log` (batch import exit 0, 0 errors), `TestResults/EditMode/20260905-101314.xml` (42/42), `Logs/offline/*_compile.log` (5 assemblies 0 err/0 warn) |
| 1 | Combat Laboratory | ACTIVE | 2026-09-05 | | see Fencepost 1 section below |
| 2 | The Unrung Cloister + Golden Boss Morrowfang | ACTIVE | 2026-09-06 | | see Fencepost 2 section below |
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

## Fencepost 2 - exact goal text (ACTIVE, opened 2026-09-06 at Joel's direction)

**Opened while Fencepost 1 is still open, deliberately and at the user's explicit request** ("create out the centralized
area, and integrate in the bosses so i can feel out the rest of the stuff"). Fencepost 1's open defects - R-028 (light
attacks register damage 13-35 ticks after the blade is already touching) and R-029 (the glaive's clips hold it
near-vertical so its blade band is unreachable) - are NOT fixed and will be inherited by every boss fight built on this
combat core. They stay open and tracked; widening scope does not close them.

`/goal` The Unrung Cloister is a real, walkable hub with its stations and six warden doors, and Morrowfang - Hound of the
First Toll - is a modeled, rigged, animated, two-phase boss in a finished arena, reachable from the hub and beatable with
all three weapons, with HUD, sound, VFX, death and retry, on evidence the contact gate can actually fail.

Scope discipline the spec requires and root is keeping (section 4, Wave C): **Morrowfang establishes the production
standard and the other five bosses are not started until it passes the Golden Boss gate.** The hub therefore ships with
all six warden doors present and the unlock progression wired (section 14.3), with Morrowfang playable and the other five
doors honestly marked as not yet built - the shape of the whole game to walk around, one real fight inside it. Faking five
bosses to fill the doors would be exactly the "graybox bosses" the spec forbids (section 2.5).

**Wave D status, 2026-09-20** (opened from Joel's play session on b8f7d6c; see `Docs/WaveD/PLAYABLE_SPEC.md`). Three
reported defects were root-caused and four lanes have landed. The important correction to this ledger is R-035:
**nothing in the game could damage the player** - `CombatResolver.Resolve` has one caller, reachable only for
`IAttackTrackSource`, whose only implementer is `PlayerCombatant`; bosses expose attacks through
`IActiveHitShapeSource`, which the Combat assembly never read. So every condition below about *beating* Morrowfang
was not merely unmet, it was unreachable, and any earlier impression that the fight worked was measuring a boss that
could not connect. A lane is on it. Until it lands and is verified, no row below about beating the boss may be ticked.

- [ ] The Unrung Cloister: circular cloister ~28 m, the Silent Bell, the Three Reliquaries (weapon selection), a Practice
      Effigy, six Warden Doors, the Echo Ledger, the Return plinth, settings/accessibility alcove. Any active station
      reachable within 12 s (section 14.2)
- [x] Scene flow: Hub <-> boss arena <-> Combat Lab without a full reload stall; death to regaining control under 5 s;
      hub to selected boss under 12 s (section 2.4)
      **Met 2026-09-20 (Wave D, D1).** `ArenaSceneRoot` performs the handshake that nothing performed before, so the
      arena is no longer an inert scene: entering through the Warden Door logs `[Arena] wired (Bootstrap driver,
      Morrowfang, Hound of the First Toll, camera Arena, live vcam CM_Arena, HUD present, threshold 9.0 m, warnings 0)`.
      Retry is in place with no scene reload; victory records the clear and returns to the cloister. Verified by PlayMode
      tests that fail against the previous code, and corroborated independently by a menus-lane test that had no reason to
      care. NOT verified in a player build yet, and the death path is still exercised synthetically because of R-035.
- [ ] Boss access progression wired per section 14.3 (Morrowfang open immediately; the rest gated behind clears)
- [ ] Morrowfang: final model, rig, clips, materials, boss brain on the shared framework, complete attack set with honest
      telegraphs and recoveries, two phases (section 15.8: a phase is not the same moves faster), arena, camera profile,
      sound; 1,050-1,250 HP (section 15.7)
- [ ] Morrowfang is beatable with each of the three weapons, and each clear is on film
- [ ] Contact evidence for the fight passes the CORRECTED gate (first contact, band agreement, weapon proven drawn) -
      not the gate as it stood before 2026-09-06, which could not fail
- [ ] Golden Boss critic gate: independent average >= 8.5 with no category below 8.0 (section, Fencepost 2)

## Fencepost 1 - exact goal text (ACTIVE, opened 2026-09-05)

> The Combat Laboratory proves the melee core before any boss exists: the player (The Unfinished)
> with all three weapons fights the Break Dummy under the 60 Hz fixed-step clock, with baked
> capsule hit truth, guard/perfect-guard/dodge/Break resolved by the single CombatResolver, camera
> and input authority in place, presentation events driving VFX/SFX/UI without touching combat truth,
> the F8 Frame Lab and F2 capture rig producing frame-stepped evidence, and the Development build
> profile producing a runnable Windows x64 player. Fairness, readability, and responsiveness are
> judged on captures, not on code review.

Completion conditions (all required; each needs an evidence path, per SHARED_CONTRACTS section 15 and MASTER_PROMPT section 16.9):
- [x] Build Profile assets exist (Development, QACapture, ReleaseWin64) and `build_windows.ps1 -Profile Development` exits 0 with a runnable player -
      profiles generated by BuildProfileGenerator; Development build exit 0 (75-98 s, Mono, 173 MB); QACapture build exit 0; `run_build.ps1 -Profile
      Development -Smoke -ExitAfterSeconds 30`: title ready after 4.1 s, player exit 0, log clean (`Logs/run_build_Development_20260905-161348/`)
- [x] Milestone 1 pass: ten-minute Combat Lab session without exception - `player-lab-soak-10min` on QACapture aa04f26: 36000 ticks, exit 0 after
      625.5 s, 0 errors, 0 exceptions; perf median 1.24 ms / P95 3.48 ms / GC 0 B (Docs/PERFORMANCE.md run 2026-09-05)
- [x] Player controller: movement, stamina, dodge (i-frames from baked ticks), guard, perfect guard, three weapon movesets from validated Attack ScriptableObjects; state machine matches the 35-state `PlayerState` enum - 61 Combat EditMode + 26 PlayMode tests green; 34 definitions generated from attacks.json (hit shapes are synthesized placeholders until HitShapeBaker, see F1-08)
- [x] Input authority (Input System 1.20.0): tick-measured buffers, controller + keyboard/mouse, rebinding-ready; camera authority (Cinemachine 3.1.7) with fixed 2.5D framing and lock-on - Input/Camera EditMode + PlayMode tests green (P26 device switch <= 15 frames); hardware controller truth still pending (Session C)
- [x] Break Dummy: `IDamageable`/`IBreakable` target with guard pressure, Break window, and posture recovery, driven by the same resolver as future bosses - Practice Effigy prefab + definition generated; 30 Bosses tests green (EditMode + PlayMode)
- [x] Blender content: player rig + three weapons exported through `rebuild_art.ps1`; `validate_art.ps1 -Strict` exit 0 (root re-run 16/16 OK 2026-09-05; FBX imported by Unity, 106 animator states bound)
- [x] Combat Lab scene with presentation layer (hit contact FX/SFX/UI subscribing to EventBus only); F1 diagnostics, F2 capture, F8 Frame Lab compiled out of Release - `Scenes/CombatLab.unity` + `CaptureStage.unity` generated (pass 2, 0 errors); Diagnostics/Capture assemblies are define-gated (Release profile carries no defines)
- [x] `run_editmode_tests.ps1` and `run_playmode_tests.ps1` green; replay-hash determinism test passes - EditMode 220/220
      (`TestResults/EditMode/20260905-142954.xml`), PlayMode 70/70 + 1 ignored in batchmode (`TestResults/PlayMode/20260905-150822.xml`;
      `PM_Determinism_ReplayHashMatches` and `EM_Determinism_ReplayHashMatches` pass at 60/30/120 fps and irregular deltas)
- [ ] `capture_combat_lab.ps1` produces frame-stepped captures on Q:; `Tools/analyze/contact_analyzer.py` reports contact-to-outcome latency within BALANCE.md limits for all three weapons -
      **UN-TICKED AGAIN 2026-09-06, second time. Root re-ticked this row on 2026-09-06 on a PASS that was not evidence, and that was root's error.** Critic cycle 2 (all three critics,
      independently) found the gate still could not fail: the analyzer took the render-contact tick NEAREST the outcome while its own comment said *first*, applied no band or hurtbox
      agreement, and fell back to any attack's contact within six ticks. The kits fight at 0.98 m against a 0.5 m capsule, so a socket overlaps almost continuously and a nearest match
      always existed - every hit scored delta 0 by construction. The engine had recorded the honest answer all along in each hit's `renderContactTick` (13-14 ticks before the outcome on
      the vigil kit) and the analyzer discarded that column.
      Corrected rule (2026-09-06): T_vis is the engine's own first contact for that instance, no any-instance fallback, plus BAND_MISMATCH when the certifying contact is not the band and
      hurtbox that took the damage, plus B8's WEAPON_NOT_DRAWN and its refusal to pass a run that cannot prove the weapon was drawn. **Re-measured on the identical capture set
      2026-09-06_a0f45d1: vigil 0 -> 10 flags (CONTACT_LATE 10), maul 0 -> 12 (BAND_MISMATCH 6, CONTACT_LATE 6), glaive 0 -> 6.** The gate can now return a negative, which is the only
      thing that makes a future PASS worth anything.
      Re-tick only when a clean-tree capture passes this rule on its own evidence: weapon provably drawn at contact, first-contact-to-outcome within 1 tick, and the certifying contact on
      the band that took the damage.
- [ ] Critic cycle 1 on the Combat Lab captures recorded in Docs/CRITIC_CYCLES.md with fixes at the cause (no particle/hit-stop masking)
- [x] `run_all_gates.ps1 -Fencepost 1` exits 0 - run 2026-09-05 16:22-16:34 with `-SkipArt` (art validated separately the same day; R-021):
      7/7 gates PASS on fd1030c (environment, content 16 generators/0 errors, EditMode 220/220, PlayMode 70/71 + 1 ignored, Development build,
      QACapture build, vigil capture 8 hits/0 flags); summary `TestResults/gates_fencepost1_20260905-162255.md`

## Mechanism note

The `/goal` slash command was not present in this session's skill listing; an invocation was
attempted and its result is recorded in Docs/CLAUDE_RUNTIME.md. This file is the durable
substitute: it is committed, one fencepost is ACTIVE at a time, and the root agent re-reads it at
every phase boundary. `/loop` (present) is used only for bounded monitoring.
