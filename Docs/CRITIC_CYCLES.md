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

## Cycle 2 - 2026-09-06 - build 33e9c79 (captures QACapture a0f45d1, clean tree, code sha c53c6fd44b29 / 781df606c925) - critics: C1, C2, C3 (fresh general-purpose agents, read-only)
Inputs: `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_a0f45d1_qacapture` (vigil/maul/glaive full kits, five cameras), EditMode 323/323, PlayMode 88/89, PERFORMANCE.md soak. Brief: `Docs/Critics/cycle2/BRIEF_filled.md`. Full reports: `Docs/Critics/cycle2/critic_{1,2,3}.md`.

| critic | vigil | maul | glaive | combined |
|---|---|---|---|---|
| C1 | 5.69 | 5.57 | 5.47 | **5.58** |
| C2 | 4.57 | 4.41 | 4.33 | **4.44** |
| C3 | 5.36 | 5.38 | 5.38 | **5.37** |

Gate (28.2: mean >= 8.8, min category >= 8.0, named categories >= 8.8, weapon identity >= 8.7): **FAIL on every axis, for all three critics.** Weapon identity 6.5/5.5/5.0 (C1), 5.0/4.0/3.5 (C2), 4.0/4.0/3.0 (C3). Cycle 1 was 5.25 / 5.39 / 5.92; the means did not rise. That is not a regression in the build - real fixes landed and are listed below - it is three critics measuring more carefully than cycle 1 did, frame-stepping instead of reading summaries, and finding that the headline evidence was not evidence.

### The finding that matters most: the contact gate still cannot fail

All three critics reached this independently, from different angles, and **root verified every part of it**:

- `contact_analyzer.py` picks `t_vis` as the render-contact tick **nearest** the damage tick (`min(candidates, key=lambda v: (abs(v - t_hit), v))`), while its own comment two lines above says *first*. It has no test that the contact's band or hurtbox matches the one that took the damage, and falls back to **any** attack's contact within 6 ticks.
- The kits fight at **0.98 m** (player z 0.72, effigy z 1.7) with a body capsule of radius 0.5, so a socket is overlapping something almost continuously - `visibleContact.detected` runs for 23-74 consecutive ticks per attack. A nearest match therefore always exists within a tick and **every hit scores delta 0 by construction**.
- **The game already recorded the truth and the analyzer discarded it.** Each hit event carries `renderContactTick`, and root confirmed it sits **13-14 ticks before the outcome** on the vigil kit (96 vs 83, 185 vs 172, 209 vs 195, 297 vs 284, 321 vs 307), with 1 of 11 null. The report never surfaces that column, and prints `NO_RENDER_CONTACT: 0`.
- The probe reads **socket transform positions only** - no `Renderer`, `isVisible`, `enabled`, `activeInHierarchy` or `lossyScale` anywhere in `RenderSocketProbe.cs`. So it measures a weapon that is not being drawn.

This is cycle 1's failure in new clothes. The *source* of the measurement moved from the simulation to the render sockets, which was real progress, but the *rule* comparing them still cannot return a negative. Root's earlier claim that the three kits passing on `renderSocket` was trustworthy evidence was wrong, and is retracted here.

### Ranked defects (merged from the three critics, by player harm)
1. **P0 - The weapon is not drawn at the moment of contact, and where it is drawn it is somewhere else.** C3 and C2 filmed the mesh absent for the whole active window (root verified by eye: vigil hitbox f462 blade in hand, f472 red capsule over open floor with no weapon in frame). C1 and C2 additionally measured the vigil heavy applying 50 damage with the blade capsule tip at z 0.61, behind the player's own root at 0.72, pointing away from the effigy at 1.7. Root's working cause for the disappearance: the weapons are skinned meshes whose own Animator is disabled, with `updateWhenOffscreen` false, so their cull bounds go stale and the renderer is culled from every camera at once during fast swings.
2. **P0 - The contact gate cannot fail** (above). Nothing else on this list can be trusted to stay fixed until it can.
3. **P0/P1 - A third of every kit never connects.** No `art.*`, `utility` or `dodgeattack` hit event exists in any of the three runs; the maul's `light2` whiffs 3/3 with the head arcing over the finial; `maul.charged` never fires at all (HeavyWindup 538 -> HeavyActive 572, no ChargeHold). The Weapon Art is unreachable by construction: the kits end at Toll 28/20/8 against a cost of 100, and press it anyway, producing only a refusal sound on film.
4. **P1 - All three weapons are evaluated at one distance, 0.98 m.** The per-weapon standoffs added in fix wave 2 (1.55 / 1.75 / 2.10) never take effect because `Recentre` is open-loop and walks *forward* 0.45 m each time while attacks already carry the player forward. Consequence: the glaive lands 10/10 on its `shaft` band at 0.8x damage and never once on its blade, and never Breaks the effigy (219.8 of 255).
5. **P1 - Stamina reaches 0 and nothing happens.** The maul executes full-cost heavies at stamina 0 (ticks 419, 538); no exhaustion state, no colour change, no refusal, against BALANCE's 1.05 s exhaustion delay.
6. **P1 - The Break window is unreadable.** The target name is drawn twice at one anchor for the whole punish window, and the punish timer sits ~4 px above the health track so the two read as one broken bar.
7. **P2 - Contact language is placeholder.** Every non-charged hit uses the same `ContactLight` quad; `ContactHeavy` never fires in the maul run at all; the impact is untextured white squares regardless of weapon or weight.
8. **P2 - Evidence hygiene.** The captures carry **no audio stream**, so audio information - a gated category - cannot be verified from the primary evidence at all. There is no tick burn-in, and the recorder writes 1814 frames for 1779 ticks with a drift that reaches ~+31, so no reader outside the engine can register a frame to a tick reliably.

### Fix-wave claims the critics verified as TRUE (independently, and worth keeping)
The player boots into the carry idle with the weapon attached and visible on frame 0; Toll moves and the HUD shows it; the health rows no longer abut; the effigy holds its broken pose for the whole punish window and no longer refills after 4 s; the maul damages and Breaks with zero-scale bands passing through; hard lock reframes with a visible marker; camera impulse is real and per-weapon hit-stop is well judged; performance passes every target with 0 exceptions.

Fix log since cycle 1: fix wave 2 (B2-B6 + two B4 follow-ups), F1-08 hit-shape baker (B7), and the root fixes listed in `Docs/WaveB/FIXWAVE2_INTEGRATION.md`. Rescore = Cycle 3, after the gate can demonstrably fail, the weapon is drawn at contact, and the kits fight at their intended range.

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

