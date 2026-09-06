# BELLWROUGHT — Critic 1, cycle 2 — Fencepost 1 (Combat Laboratory)

Method note: every tick below is converted to a video frame with a per-run offset table built from the
boss-health-bar step frames (hit-stop inserts rendered frames without advancing the sim: vigil 1779
ticks / 1814 frames, maul 1775/1812, glaive 1786/1822). Frames were extracted with ffmpeg and opened
individually; no scoring is taken from the summary reports. Capture set
`Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_a0f45d1_qacapture` (git a0f45d1).
`git diff a0f45d1..33e9c79` touches only `.record.json` and `Docs/**`, so the capture code is the same
code as the reviewed build.

---

Build/hash: Development `BELLWROUGHT.exe`, git `33e9c79` (code sha256 `c53c6fd44b29`); evidence captures
built QACapture git `a0f45d1` (exe sha256 `c8b0d73dc40e`), seed 1, 1920x1080, fixedStep60, aiFreeze=true.
Scenario: player-vigil-full-kit (`cap_player-vigil-full-kit_*_t01`)

Scores:
1: neutral input response = 8.5
2: movement weight = 7.5
3: independent aim = 5.0
4: free camera framing = 6.0
5: hard-lock framing = 7.5
6: arena-edge camera = 5.0
7: weapon silhouette = 8.0
8: weapon identity = 6.5
9: animation anticipation = 5.5
10: hand/foot contact = 6.0
11: visible hit accuracy = 3.5
12: impact weight = 5.0
13: stamina clarity = 6.5
14: guard reliability = 5.5
15: perfect-guard clarity = 4.0
16: dodge reliability = 6.5
17: Break satisfaction = 7.0
18: Toll usefulness = 4.0
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (not in scope at Fencepost 1; projectiles.active = 0 for all 1779 ticks)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 5.0
26: player visual quality = 6.5
27: boss visual quality = N/A (no boss at Fencepost 1; effigy quality noted in prose)
28: materials/lighting = 5.5
29: VFX restraint = 5.0
30: audio information = 5.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 4.5
33: accessibility = 4.5
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 8.0
36: originality = 5.5
37: desire to retry = 4.5
38: finished-demo impression = 3.5
Overall mean over the 29 scored categories: **5.69**

Five highest-impact defects (ranked by player harm):
1. Bell Splitter and Last Measure deal their damage with the blade cocked behind the player's back.
2. The kit fights from 0.98 m — inside the target's collision capsule — so contact is interpenetration, not a strike.
3. The Weapon Art never fires; the refusal is audio-only, with no HUD response at all.
4. The contact gate that is supposed to prove 1 and 2 cannot fail (detailed in the combined block).
5. During the Break punish window the boss label is drawn twice at the same anchor and is illegible.

Evidence screenshot/timecode:
- D1 — `cap_player-vigil-full-kit_side_t01` frame 472 (tick 458, t=7.63 s) and frame 661 (tick 642,
  t=10.70 s): the blade is a thin line running up and to the LEFT of the player, tip off the top-left,
  pointing away from the effigy. `player-vigil-full-kit_t01.analysis.json` tick 458 logs the blade
  capsule as a=[0.09,1.39,1.12] b=[0.10,1.96,0.87] and b=[0.11,2.53,0.61]: the tip is at z=0.61, behind
  the player's own root at z=0.72 and 1.1 m short of the effigy at z=1.7. 50 health / 60 Break applied
  on that frame. Same geometry at tick 642 (88 health, the Break-causing hit). Cross-check:
  `art-previews/fixwave2/_frames/cap_unfinished_wr_after1_vigil_h_contact.png` — the pose the art
  pipeline itself labels "h contact" already has the sword over the shoulder.
- D2 — `player-vigil-full-kit_t01.analysis.json`: player pos is [0,0,0.72] at every one of the 11 hits;
  the effigy body capsule is centred z=1.7 r=0.5, so the player stands 0.48 m from its surface.
  `cap_player-vigil-full-kit_gameplay_t01` frame 82 (tick 83) shows the player's shoulder inside the
  effigy's shell before the first swing begins. Render-socket contact then runs unbroken for 9–74 ticks
  per attack (ticks 642–715 = 1.23 s of blade inside the target), 323 of 1779 ticks in total.
- D3 — audio event `ui.refuse` at tick 1347; no player state transition at 1347 (Locomotion 1288 → Heal
  1500); toll = 28 against a cost of 100. `cap_player-vigil-full-kit_gameplay_t01` frames 1370 / 1377 /
  1382 (ticks 1340 / 1347 / 1352) are identical apart from a walk step. Measured Toll-ring region
  (crop 200x140 at 860,930): mean luminance 82.45 → 82.90 → 83.17 across frames 1373–1382, red-pixel
  count 1528 → 1532 → 1544. No flash, no pulse, no colour change.
- D4 — `Tools/analyze/contact_analyzer.py:347-378`.
- D5 — `cap_player-vigil-full-kit_gameplay_t01` frames 679 / 719 / 779 (ticks 660 / 700 / 760): the boss
  name renders as two overlapping strings ("PractricoesEEffigy"), and a second bar element is drawn
  ~4 px above the health track and shrinks across the window. Clean again by frame 848 (tick 820).

Why the player notices: the money frame of a melee game is the weapon meeting the surface. Here the Bell
Splitter's 50 damage arrives while the sword is behind the character's head, and the light attacks land
by passing through the shell. The player learns to read the health bar instead of the fight. The Art
button does nothing they can see. And for the 2.4 s that the whole Break system exists to sell, the name
plate is a smear.

Likely system/files: `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs` (`FullKit`, `Approach`,
`Recentre` — the standoff never lands; see combined block); the vigil heavy/charged animation clips and
their active-window authoring against `Assets/Bellwrought/Data/Weapons/attacks.json`;
`Tools/analyze/contact_analyzer.py`; `Assets/Bellwrought/Scripts/UI/Hud/HudView.cs` and
`Assets/Bellwrought/Scripts/UI/Editor/HudPrefabGenerator.cs` for the double-drawn label and the
punish-timer row.

Smallest effective fix: give the boss-state label its own anchor below the name plate (one rect, not a
second draw at the same anchor); and add a zone/band agreement term to the contact rule so a hit whose
damage band is `blade` is only credited by a `blade`-band socket overlapping the *same* hurtbox that took
the damage. That one analyzer change turns tick 458 from "ok" into a flagged CONTACT_LATE and makes the
animation defect visible to the gate instead of invisible to it.

Pass/fail: **FAIL.** Mean 5.69 < 8.8; 20 of 29 scored categories below 8.0; every gated category below
8.8 (input response 8.5, camera 6.0 / 7.5, visible hit accuracy 3.5, weapon identity 6.5 against the 8.7
gate, animation 5.5, audio information 5.0, finished-demo impression 3.5); P1 defects present.

---

Build/hash: as above.
Scenario: player-maul-full-kit (`cap_player-maul-full-kit_*_t01`)

Scores:
1: neutral input response = 8.0
2: movement weight = 7.5
3: independent aim = 5.0
4: free camera framing = 6.0
5: hard-lock framing = 7.5
6: arena-edge camera = 5.0
7: weapon silhouette = 8.0
8: weapon identity = 5.5
9: animation anticipation = 5.0
10: hand/foot contact = 6.0
11: visible hit accuracy = 4.5
12: impact weight = 4.5
13: stamina clarity = 4.5
14: guard reliability = 5.5
15: perfect-guard clarity = 4.0
16: dodge reliability = 6.5
17: Break satisfaction = 7.0
18: Toll usefulness = 4.0
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (not in scope at Fencepost 1)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 5.0
26: player visual quality = 6.5
27: boss visual quality = N/A (no boss at Fencepost 1)
28: materials/lighting = 5.5
29: VFX restraint = 5.0
30: audio information = 5.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 4.5
33: accessibility = 4.5
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 8.0
36: originality = 5.5
37: desire to retry = 4.5
38: finished-demo impression = 3.5
Overall mean over the 29 scored categories: **5.57**

Five highest-impact defects:
1. Back Bell visibly strikes the effigy with the haft and produces nothing — three times out of three.
2. Deadfall never fires: the charge is refused at tick 572 and a plain Burial Stroke comes out, signalled only by a sound.
3. The maul is stamina-starved for the whole run — 29 sampled ticks at exactly 0 — and reaching 0 has no consequence, no colour change, no exhaustion state.
4. Not one of its three 70-damage Burial Strokes gets a heavy contact effect; `ContactHeavy` never fires in this run at all.
5. The boss label is illegible for most of the Break punish window (same defect as vigil, independently reproduced).

Evidence screenshot/timecode:
- D1 — Light2 state entered at ticks 196 / 308 / 793; render-socket contact logged on band `haft` for
  ticks 218–225, 330–337 and 815–822; zero hitEvents, zero audio, zero VFX in those windows.
  `cap_player-maul-full-kit_side_t01` frames 217 / 220 / 224 / 229 (ticks 218 / 221 / 225 / 230): the
  haft rests against the effigy's shell while the head arcs up and over the brass dome and back down
  on the far side.
- D2 — `player-maul-full-kit_t01.analysis.json`: state goes HeavyWindup 538 → HeavyActive 572 →
  Locomotion 627 with no ChargeHold and no ChargedRelease, where vigil and glaive both show ChargeHold
  (566 / 571) and a `player.charge_ready` cue. Audio `ui.refuse` at tick 572. The hit at 588 is banded
  `maul.heavy`, not `maul.charged`. Stamina at the press (tick 538) is 13.5 against a 44 cost.
  `maul.charged` does exist in `Assets/Bellwrought/Data/Weapons/attacks.json`, so this is an economy and
  feedback problem, not a missing move.
- D3 — stamina = 0 at ticks 419, 453, 538, 572 and 1049; 29 of 216 sampled ticks at 0 and 41 below 10,
  against a run minimum of 44.0 (vigil) and 49.0 (glaive) under the identical script. HUD:
  `cap_player-maul-full-kit_gameplay_t01` frames 438 / 468 / 585 (ticks 430 / 460 / 572) — the stamina
  row is simply empty, with the same treatment as "low", and a 34-cost heavy is accepted from 28.5.
- D4 — vfxEvents for the whole run: ContactLight x7, BreakBurst, BreakRing, DodgeDust x2, PhialHeal.
  No ContactHeavy at any tick. (Vigil and glaive each fire it exactly once, and only on `charged`.)
- D5 — `cap_player-maul-full-kit_gameplay_t01` frames 493 / 533 / 619 (ticks 480 / 520 / 600).

Why the player notices: the Grave Maul is the Break weapon, and half its chain does nothing when it
visibly connects. Its signature charged attack silently becomes a different attack. Its heaviest blow
hits with the same spark as the lightest attack in the game. A player will conclude the maul is broken,
not that they are out of stamina.

Likely system/files: the band scale table and the maul light2 clip / active window
(`Assets/Bellwrought/Data/Weapons/attacks.json` plus the maul clips); the charge branch's affordability
check and its feedback path (player state machine and `Assets/Bellwrought/Scripts/UI/Hud/HudView.cs`);
the contact VFX selection that maps damage class to cue.

Smallest effective fix: pick the contact cue from the attack's damage class instead of a default, so
`*.heavy` gets `ContactHeavy`; and when a charge is downgraded for stamina, emit the existing refuse cue
*and* flash the stamina row, so the substitution is visible rather than audible only.

Pass/fail: **FAIL.** Mean 5.57 < 8.8; weapon identity 5.5 against the 8.7 gate; 21 of 29 scored
categories below 8.0.

---

Build/hash: as above.
Scenario: player-glaive-full-kit (`cap_player-glaive-full-kit_*_t01`)

Scores:
1: neutral input response = 8.5
2: movement weight = 7.5
3: independent aim = 5.0
4: free camera framing = 6.0
5: hard-lock framing = 7.5
6: arena-edge camera = 5.0
7: weapon silhouette = 8.0
8: weapon identity = 5.0
9: animation anticipation = 5.0
10: hand/foot contact = 6.0
11: visible hit accuracy = 4.0
12: impact weight = 5.0
13: stamina clarity = 6.5
14: guard reliability = 5.5
15: perfect-guard clarity = 4.0
16: dodge reliability = 6.5
17: Break satisfaction = 3.0
18: Toll usefulness = 3.5
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (not in scope at Fencepost 1)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 5.0
26: player visual quality = 6.5
27: boss visual quality = N/A (no boss at Fencepost 1)
28: materials/lighting = 5.5
29: VFX restraint = 5.0
30: audio information = 5.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 4.5
33: accessibility = 4.5
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 8.0
36: originality = 5.5
37: desire to retry = 4.0
38: finished-demo impression = 3.5
Overall mean over the 29 scored categories: **5.47**

Five highest-impact defects:
1. Ten hits out of ten land on the `shaft` band at reduced damage; the glaive never once damages with its blade.
2. Reaper's Arc, spec'd as a 210 degree sweep, does not sweep — the weapon rises to vertical and returns.
3. The glaive cannot Break the effigy at all in a full-kit run: Break peaks at 219.78 of 255, so the whole Break / riposte / Toll chain is absent from this weapon's evidence.
4. Two identical Thorn Pricks in a row where the chain should have advanced (tick 819 is `glaive.light1`, not light2).
5. Weapon Art refused with Toll at 8, audio-only, as for the other two weapons.

Evidence screenshot/timecode:
- D1 — every hitEvent band in `player-glaive-full-kit_t01.analysis.json` is `shaft`: light1 deals 16
  against a catalog 20, light2 19.2 vs 24, light3 24.8 vs 31, heavy 36.8 vs 46, charged 45.1 vs 82
  (the 55% shaft scale). The only `blade` render contact in 1786 ticks is a single tick, 179, which
  deals nothing. Player pos is [0,0,0.72] at every hit — 0.98 m centre-to-centre — while the glaive's
  blade band is 1.85–2.25 m.
- D2 — `cap_player-glaive-full-kit_side_t01` frames 450 / 460 / 468 / 473 / 481 / 485 / 490 / 498
  (ticks 440 / 450 / 458 / 463 / 467 / 471 / 476 / 484): the shaft goes vertical against the effigy's
  flank and the hook stays high above it; there is no lateral pass at any frame in the active window.
  At the contact tick 467 the pole is upright with the hook above frame and a white quad on the shell.
- D3 — boss state is `Dormant` for all 1786 ticks; Break tops out at 219.78 at tick 870 and decays from
  ~1050; no `break.burst` audio and no BreakBurst/BreakRing in the vfx list.
- D4 — tick 819 is `glaive.light1` (16 damage) following tick 787 `glaive.light1`; player state shows
  Locomotion at 806 for one tick then Light1 at 807, i.e. the buffered press fell one tick outside the
  0.31–0.46 s combo window and replayed the opener.
- D5 — `ui.refuse` at tick 1354; toll = 8 for the whole run after tick 390 (the 25 step is never reached).

Why the player notices: the Thorn Glaive is sold as the reach weapon and it is played, in the only
evidence that exists, as a short stick that pokes with its handle for 80% damage. Its heavy is a sweep
that does not sweep. And it is the one weapon that never gets to see the Break payoff at all.

Likely system/files: `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs` (`StandoffMetres`,
`Approach`, `Recentre`, `TicksForMetres`); the glaive heavy clip and the `glaive.heavy` active window;
band scales in `Assets/Bellwrought/Data/Weapons/attacks.json`.

Smallest effective fix: make the scripted approach close-loop on the measured separation instead of
open-loop tick counts — walk until `|playerZ - effigyZ| - 0.5` is within 0.05 m of the weapon's standoff,
then stop. Every glaive number in this report changes once the kit actually stands at 2.10 m.

Pass/fail: **FAIL.** Mean 5.47 < 8.8; weapon identity 5.0 against the 8.7 gate; Break satisfaction 3.0.

---

Build/hash: as above.
Scenario: COMBINED (all three weapon kits; cycle-2 fix-claim audit)

Scores: combined mean of the three scenario means = **5.58**. The three runs agree category by category
except weapon identity (6.5 / 5.5 / 5.0), Break satisfaction (7.0 / 7.0 / 3.0), stamina clarity
(6.5 / 4.5 / 6.5), impact weight (5.0 / 4.5 / 5.0), visible hit accuracy (3.5 / 4.5 / 4.0) and Toll
usefulness (4.0 / 4.0 / 3.5).

Five highest-impact defects (ranked by player harm, across the set):

**1. The contact gate cannot fail, so it certifies nothing.** `Tools/analyze/contact_analyzer.py:347-378`
picks `t_vis = min(candidates, key=lambda v: (abs(v - t_hit), v))` — the render-contact tick *nearest* to
the damage tick, not the first (the comment two lines above says "first"; the code says nearest). There
is no band or zone agreement test, and when no instance-matched contact exists it falls back to the
nearest detected tick from *any* attack within a 6-tick window. Because the player stands 0.48 m from the
effigy's body capsule, the weapon socket's base is in contact almost continuously, so a nearest-overlap
always exists within ±1 tick and every hit scores delta 0 / "ok". Concretely: vigil tick 458 is credited
by socket `link 0` (the guard, not the blade) grazing the capsule by ~3 mm at [0.08,1.39,1.21] while the
blade tip is at z=0.61 behind the player; maul ticks 374 / 469 / 588 / 877 are all credited by `haft`
overlaps while the damage band is `head`; vigil ticks 96 / 185 / 297 / 781 are credited by contact on the
`head` hurtbox (brass) while the damage lands on `body` (iron, `impact.iron` cue). Six of the 28 hits
carry `renderContactTick: null` on the event itself and still report delta 0. This is the cycle-1 failure
in new clothes: the measurement moved from the simulation to the render sockets, but the *rule* still
compares a thing against itself.

**2. Damage is applied while the weapon is behind the player.** vigil.heavy (tick 458) and vigil.charged
(tick 642): blade capsule tip at z=0.61 against player root z=0.72 and target z=1.7, visible on
`cap_player-vigil-full-kit_side_t01` frames 472 and 661.

**3. All three kits fight from one distance, 0.98 m, and no weapon reaches its intended band.** The
per-weapon standoffs added in the fix wave (vigil 1.55, maul 1.75, glaive 2.10) are never reached: the
player's z is 0.72 at every attack in all three runs, so the separation is 0.98 m for all three — the same
range cycle 1 complained about. The glaive therefore never lands a blade hit; the maul's light2 head arcs
over the target; the vigil's blade passes through the shell.

**4. The Weapon Art does not exist in the evidence.** All three refuse at ticks 1347 / 1343 / 1354 with
`ui.refuse` and nothing else — no state change, no HUD response. Toll ends at 28 / 20 / 8 against a cost
of 100, and the Toll rules in BALANCE §4 that this script can trigger total about 42 at best (full chain
8 + causing Break 20 + heavy on recovery 8 + attack after a clean dodge 6), so 100 is unreachable by
construction. The dodge attack and the utility also produce no hit in any run: the dodge carries the
player to z=-4.19 / -3.85 / -5.78 and the follow-up fires from 5.2–6.5 m. The three moves cycle 1 said
produced no hit event still produce no hit event.

**5. The HUD fails exactly where the design's best idea lives.** During the Break punish window the boss
label is drawn twice at one anchor and is unreadable (vigil frames 679 / 719 / 779, maul frames
493 / 533 / 619), and the punish-window timer is drawn as a strip offset ~4 px above the health track
rather than on its own row, so the two read as one broken bar.

Evidence screenshot/timecode: as cited in each scenario block, plus:
- Impact VFX is a hard-edged untextured quad: `cap_player-vigil-full-kit_gameplay_t01` frame 95
  (tick 96), crop 820,330–960,440 — a flat grey square with straight vertical and horizontal edges, half
  of it hanging off the effigy's silhouette; frames 99–103 show the debris as plain white squares.
- Camera impulse is present but not visible: floor phase-correlation on
  `cap_player-vigil-full-kit_gameplay_t01` gives a single-frame shift of one 320-px quantisation step
  (about 6 px at 1920) at ticks 96 / 185 / 209 / 297 / 321 / 356 / 781 / 811 / 861 and two steps (about
  12 px) at tick 458, then zero. That is at most 0.6% of frame width for 1/60 s. The claim "camera impulse
  is visible on the contact frame" is implemented but under threshold. (My measurement is quantised at
  6 px, so the true value is somewhere in 3–12 px.) The only sustained camera move is at tick 642, and
  that is the rig re-framing because the effigy fell over.
- Target inside the HUD band: `cap_player-vigil-full-kit_gameplay_t01` frame 1200 (tick 1170) — the
  effigy's yoke beam and hanger block run under the left end of the boss health bar at y = 120–160.
- The effigy silently heals to full: boss health 616 → 1000 at tick 1470 (vigil), 1480 (maul), 1470
  (glaive), visible as the bar snapping full between frames 1495 and 1502. Zero audio and zero vfx events
  in ticks 1455–1495 in all three runs. This is authored
  (`Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/EffigyRefillModel.cs`, 10 s idle + 3 s grace; and
  `PracticeEffigy.cs:265-278` publishes only `HealthChanged(..., HealthSource.Reset)`) — so it is no
  longer the 4-second refill, but it is still entirely uncommunicated, and it happens mid-kit, before
  the Art and lock-on rows.
- Player silhouette: `cap_player-vigil-full-kit_gameplay_t01` frame 1200, crop 820,480–1080,700 — the
  white left pauldron matches the head in size and value, so from the game's own camera the character
  reads as having two heads. This is first-pass art but it does cost a readability point.
- Evidence-package gaps that limit what any critic can certify: **the capture mp4s contain no audio
  track** (ffprobe reports a single h264 stream, no audio) so category 30 — a gated category — cannot be
  verified from the primary evidence, only from the cue log; and the `hitbox` and `root` review cameras
  are framed so wide that the actors are roughly 200 px and 20 px tall in a 1920x1080 frame
  (`cap_player-vigil-full-kit_hitbox_t01` frame 95, `cap_player-vigil-full-kit_root_t01` frames 39–69),
  so capsule-versus-mesh and root-motion review both require cropping to under 15% of the frame. I could
  not judge foot planting from the supplied cameras and have scored category 10 conservatively for that
  reason rather than guessing. The effigy is AI-frozen (`debugState.aiFreeze: true`), so nothing ever
  attacks: player health is 100.0 for all 1779 / 1775 / 1786 ticks and `guarded` / `perfect` are false on
  all 28 hits. Categories 14, 15 and 16 are therefore scored on mechanism timing only, which is the
  honest ceiling this evidence supports.

Fix claims I could verify as **true** (credit where due): the player boots into the carry idle with the
weapon attached and visible on frame 0 of all three runs; Toll moves and the HUD shows it (vigil +8 at
tick 387, +20 at 642, `toll.25` cue and TollThreshold VFX at 642, ring reads "28"); the health and stamina
rows no longer abut (clear gap, maul frames 408–585); the effigy holds the broken pose for the whole
punish window (tilt begins at tick 642, full by 680, held to 822 — the exact RiposteWindow close — and
rights itself by ~870); the maul does damage and Break (7 hits, Break at tick 469), so the zero-scale band
no longer eats the hit; `contactMethod` really is `renderSocket`, measured on every rendered frame
(1779 / 1775 / 1786). Hit-stop is real and well judged (about 3 rendered frames per light hit,
5–7 for heavy/charged). The BreakRing ground arc is the one genuinely good effect in the set.
Fix claims I could **falsify**: framing does not keep the target out of the HUD band (tick 1170); the
camera impulse is present but 6–12 px for a single frame; attack openers still put the weapon behind the
player at the damage tick; the per-weapon standoff never takes effect; and the contact evidence, though
now sourced from render sockets, is still compared with a rule that cannot fail.

Why the player notices: taken together, a player in this Lab swings, sees the weapon go through or past
the dummy, and reads the result off a bar. Half of each weapon's kit whiffs from ranges the game itself
put them at. The one button that is supposed to feel like a payoff makes a click and nothing else. Then
the dummy quietly heals everything they did. There is nothing here that would ask for a second run.

Likely system/files:
- `Tools/analyze/contact_analyzer.py:347-378` (t_vis nearest-not-first; no band/zone agreement; 6-tick
  any-instance fallback).
- `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs` (`FullKit`, `Approach`, `Recentre`,
  `StandoffMetres`, `TicksForMetres`) — the open-loop approach overshoots into the capsule; `Recentre`
  assumes 0.45 m of drift against a 3.35 m dodge; the Toll budget cannot reach 100.
- `Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs` (`PlayerFullKit`: `aiFreeze = true`, `toll = 0`).
- The vigil heavy/charged, maul light2 and glaive heavy clips against their active windows in
  `Assets/Bellwrought/Data/Weapons/attacks.json`; corroborated by
  `art-previews/fixwave2/_frames/cap_unfinished_wr_after1_*_h_contact.png`, where the pose the pipeline
  itself calls "contact" already has the weapon off-target.
- `Assets/Bellwrought/Scripts/UI/Hud/HudView.cs` and `Scripts/UI/Editor/HudPrefabGenerator.cs`
  (double-drawn label, punish-timer row, no visual response to `ui.refuse`).
- `Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/EffigyRefillModel.cs` and `PracticeEffigy.cs:265-278`
  (silent refill).
- The contact VFX cue selection (ContactLight used for every non-charged hit) and the impact quad material.

Smallest effective fix (one change, largest movement): **make the contact rule falsifiable, then rerun the
same three scenarios before changing anything else.** Two lines in `Tools/analyze/contact_analyzer.py`:
take the *first* instance-matched contact tick rather than the nearest, and require the contact's `band`
and `hurtbox` to match the hit event's `band` and `target`. On this exact evidence that turns vigil 458
(delta 35), vigil 861 (33), vigil 96 / 185 / 297 / 781 (13 ticks and the wrong zone), glaive 467 (37) and
every maul heavy and light3 (haft against head) into flags, and it surfaces the maul's three haft-only
Back Bells as MISS_THROUGH. Nothing else on this list can be trusted to stay fixed until that gate is
capable of failing.

Pass/fail: **FAIL** against §28.2 on every clause. Mean 5.58 < 8.8; more than twenty categories below 8.0
in each scenario; every named gate category below 8.8 (input response 8.0–8.5, free camera 6.0, hard-lock
7.5, visible hit accuracy 3.5–4.5, animation 5.0–5.5, audio information 5.0 and unverifiable from silent
captures, finished-demo impression 3.5); weapon identity 5.0 / 5.5 / 6.5 against the 8.7 gate;
placeholder-grade contact VFX present; P1 defects present. Automated tests are green (EditMode 323/323,
PlayMode 88/89 with one ignored: `FrameDumperTests.WritesFramesUnderOutDir_PerCamera_ZeroBased`) and
PERFORMANCE.md's ten-minute soak passes all five targets — but that soak is build `aa04f26`, not this
build, and a fixed-step capture measures no frame pacing, so category 35 is scored 8.0 rather than higher.
