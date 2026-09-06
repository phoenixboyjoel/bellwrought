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

## Cycle 1 — 2026-09-05 — build fd1030c (captures QACapture f1fe8cc, dirty tree) — exe sha256 c8b0d73dc40e (Unity stub; game code sha in build records from 74f0538) — critics: C1, C2, C3 (fresh general-purpose agents, read-only)
Inputs: Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-05_f1fe8cc_qacapture (vigil/maul/glaive full kits, five cameras) + 2026-09-05_fd1030c_qacapture (vigil), PERFORMANCE.md run 2026-09-05 (soak aa04f26), TestResults EditMode 20260905-162324 (220/220), PlayMode 20260905-162352 (70/71 + 1 ignored), art previews on Q:. Full reports: Docs/Critics/cycle1/critic_{1,2,3}.md; extracted frames: Q:\PFS-Media\artifacts\BELLW\critics\cycle1\.

| # | Category | Critic 1 | Critic 2 | Critic 3 | Mean |
|---|---|---|---|---|---|
| 1 | neutral input response | 8.0 | 7.0 | 8.4 | 7.8 |
| 2 | movement weight | 6.0 | N/A | 6.5 | 6.2 |
| 3 | independent aim | N/A | N/A | 6.0 | 6.0 |
| 4 | free camera framing | 7.0 | 6 | 7.0 | 6.7 |
| 5 | hard-lock framing | N/A | 5 | 5.5 | 5.2 |
| 6 | arena-edge camera | N/A | N/A | 6.0 | 6.0 |
| 7 | weapon silhouette | 2.0 | 4.7 | 5.5 | 4.1 |
| 8 | weapon identity | 3.5 | 5.7 | 5.3 | 4.8 |
| 9 | animation anticipation | 5.0 | 6 | 6.5 | 5.8 |
| 10 | hand/foot contact | 4.0 | 7 | 6.0 | 5.7 |
| 11 | visible hit accuracy | 1.5 | 4.7 | 7.5 | 4.6 |
| 12 | impact weight | 4.0 | 5 | 5.5 | 4.8 |
| 13 | stamina clarity | 6.5 | 7 | 6.5 | 6.7 |
| 14 | guard reliability | N/A | N/A | 6.0 | 6.0 |
| 15 | perfect-guard clarity | N/A | N/A | 5.5 | 5.5 |
| 16 | dodge reliability | 7.0 | 6.3 | 7.0 | 6.8 |
| 17 | Break satisfaction | 4.5 | 4 | 5.5 | 4.7 |
| 18 | Toll usefulness | N/A | 3 | 3.5 | 3.2 |
| 19 | boss attack readability | N/A | N/A | N/A | N/A |
| 20 | boss fairness | N/A | N/A | N/A | N/A |
| 21 | boss identity | N/A | N/A | N/A | N/A |
| 22 | boss phase transformation | N/A | N/A | N/A | N/A |
| 23 | projectile readability | N/A | N/A | N/A | N/A |
| 24 | duo coordination | N/A | N/A | N/A | N/A |
| 25 | arena composition | 6.0 | 6 | 6.0 | 6.0 |
| 26 | player visual quality | 5.0 | 5 | 5.5 | 5.2 |
| 27 | boss visual quality | N/A | N/A | N/A | N/A |
| 28 | materials/lighting | 6.0 | 4 | 5.0 | 5.0 |
| 29 | VFX restraint | 7.0 | 5.7 | 7.0 | 6.6 |
| 30 | audio information | 6.0 | N/A | 5.5 | 5.8 |
| 31 | music identity | N/A | N/A | N/A | N/A |
| 32 | UI hierarchy | 5.0 | 4 | 5.0 | 4.7 |
| 33 | accessibility | N/A | N/A | 5.0 | 5.0 |
| 34 | retry flow | N/A | N/A | N/A | N/A |
| 35 | performance | 9.0 | 8 | 8.6 | 8.5 |
| 36 | originality | 7.0 | 6 | 6.0 | 6.3 |
| 37 | desire to retry | 3.0 | N/A | 4.5 | 3.8 |
| 38 | finished-demo impression | 2.5 | 3 | 4.0 | 3.2 |

Overall means (each critic over its scored categories): C1 5.25 · C2 5.39 · C3 5.92. Gate: overall >= 8.8, min category >= 8.0, weapon identity >= 8.7 — **FAIL on every axis** (weapon identity Vigil 4.0/7/7.0, Maul 2.5/4/3.5, Glaive 3.5/6/5.5).
P0/P1 open: yes (below) · placeholder/default material: yes (effigy on URP Lit.mat, primitives, white-square icons) · staged capture: no, but the contact proof is a simulation echo · recurring exception: none · KBM live route: not run (no title scene; fixed 74f0538 for Development) · controller route: not run.

### Ranked defects (merged from the three critics, by player harm)
1. **P0 — No weapon mesh on the player.** Every attack in all three kits is empty-handed (C1: `sheets\front34_idle_three_weapons_f12.png`, side f74/f71/f380; C3 saw a vigil-like blade in the first ~58 ticks then a pop). The prefab generator binds the player FBX but never attaches the weapon FBX under `Weapon_R`, and the equipped weapon is applied late (`LabSceneRoot.TryWireLate`).
2. **P0 — Grave Maul zero-damage contacts consume the once-per-target instance.** Low Toll x3, Burial Stroke, Deadfall resolve on the zero-scale haft band (synthesized placeholder track = one r0.06 capsule) with full hit-stop, sparks, impulse and impact audio (maul t82/t145/t230/t366/t526). The Maul never Breaks the effigy; the Vigil does (inverts §13.4).
3. **P1 — The contact gate is not a measurement.** `visibleContact` is stamped at the sim contact tick (`AnalysisWriter` method `simContact`), the overlay/ledger carry the window's start capsule, side/front34 (and root/hitbox by mirror) review cameras are vertically flipped (`FrameDumper` applies one flip to both capture paths), and the analyzer has no zero-damage / expected-damage flag — a build with no weapons passed with '0 flags, contactPass true'.
4. **P1 — Toll never moves; Weapon Art fires from an empty ring.** `PlayerResources.SetPools` seeds toll=100 without publishing; HUD and ledger are event-only (toll=0 for 1316 ticks, Art at t921). Kits start at cap, so no Toll gain is ever on film.
5. **P1 — Idle sways the body ~60 deg toward the floor each 2 s cycle; attacks pop out with no blend; stand->lunge->crouch in the first second with no input.** (C1 `sheets\glaive_idleloop_f0-121.png`; C3 side n5/30/55.)
   **Root correction (2026-09-06, after the fix wave diagnosed it).** What the critics saw is real, but the cause is
   not animation content. The idle clips vary 1.39 deg of spine tilt and 8 mm of pelvis travel over the full 121-frame
   loop, identically in the `.blend` and in the re-imported FBX (B4 measured both). The body was playing
   `unfinished_death`, which was the animator controller's default state: `PlayerPrefabGenerator.BuildController`
   added one state per clip in asset order, the death clip sorts first, `AnimatorStateMachine.AddState` makes the first
   state added the default, and the code only searched for the idle when `defaultState` was already null. Root confirmed
   `m_DefaultState` on the committed `TheUnfinished.controller` pointed at the state named `unfinished_death`. Fixed by
   B2 in `4d33f30`; the attack-entry pop was a separate, real art defect fixed by B4 in `81864b9`. **Cycle 2 must not
   re-file the idle clips as an art defect**; it should check that the controller boots into the carry idle and that
   openers blend, and it should look hard at the charged releases, which enter from the hold loop.

6. **P1 — Break payoff invisible.** No on-effigy broken pose or ring during the 2.4 s riposte; kits dodge out of the window; effigy health refills 4 s after the last hit; Maul/Glaive never Break.
7. **P2 — Audio contact layer.** Swing whoosh re-fires at HitLanded (doubled), heavy landings play the light whoosh (InterruptClass >= Heavy test while heavies are Medium), dodge/guard/charge-ready/Art cuts silent, equip and Toll cues never fire, zero-damage contacts sound like hits; all impacts normalised to -6 dBFS (no weight in loudness).
8. **P2 — HUD hierarchy.** Player and target health bars abut into one strip (rows 96-112, x 95-1410), Break bar on the stamina row, Toll ring reads as a dark square with notches, white-square icons, legacy font despite TMP resources, no hard-lock marker, target parked under the HUD after backsteps (vigil t780-1150).
9. **P2 — Materials/lighting/D-016.** Effigy = six primitives on URP default `Lit.mat`; no outline renderer feature; floor lit value 0.03 (black-floor trap); hard pillar shadow slabs; weapon and shoulder cloth share the bone value; no weapon trails; mantle a rigid slab.
10. **P2 — Input/combo.** Light press at t257-260 never becomes Light3 (maul `comboStart` opens at 271, 12-tick buffer expired at 269); buffered presses land 2-3 ticks late; heavy accepted at 8 stamina and charged at 2.5 with no refusal/exhaustion presentation.
11. **P2 — Weapon identity data.** Hit-stop and impulse identical per class across weapons (0.05/0.20 light, 0.09/0.38 heavy, 0.11 charged, 0.14/0.60 Art); Glaive only ever evidenced at shaft range (x0.8) because the kit stands 1.7 m from the effigy; 2 of 3 Arts, dodge attack, guard counter and utility whiff (F1-11); `IPracticeScenario` unwired so placement rows are ignored.
12. **P2 — Evidence hygiene.** Every build/capture record was `dirty: true`; exe sha was the Unity stub (fixed 74f0538: game-code sha); CAPTURE_INDEX carried the 1316-tick timeout run without a knownIssue; GOALS.md described the circular contact delta as contact-to-outcome latency (reworded below).

Fix log since previous cycle: (this is the first cycle) root fixes 74f0538 (build identity, Development lab route); fix wave 2 spawned 2026-09-05 evening (B2 combat/player, B3 camera, B4 art, B5 effigy, B6 presentation/capture/scenarios) with the list above; rescore = Cycle 2 after the fixes land, the same scenarios are recaptured from the same angles, and the tree is clean.

