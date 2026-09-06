# BELLWROUGHT — Critic 2 — Fencepost 1 (Combat Laboratory) — cycle 2

## Method and calibration (read this before the scores)

Everything below is frame-stepped from the five review cameras with ffmpeg, not read off the analysis
reports. Extracted PNGs are under
`...\scratchpad\critics2\c2\f\`.

**Frame/tick calibration (important, and a defect in its own right).** Each capture is 1814 video
frames for 1779 sim ticks. Video frame `n` equals tick `n+1` at the start of the run and drifts later:
measuring the first frame on which the impact quad appears against each recorded hit tick gives a
delay of 0, +3, +5, +8, +10, +12, +15, +20 ticks across the vigil run's first eight hits (same monotone
drift in the maul and glaive runs, reaching ≈ +31 by tick 877). The recorder appears to write ~2–3
real-time frames per hit-stop that the tick counter does not advance through. I cite **video frame
index** (authoritative for the image) and, where I can tie it, the sim tick.

I did not run the live Development build: the brief names git `33e9c79` but every capture, and
`Docs/CAPTURE_INDEX.md` rows 18–20, are `a0f45d1`, and `Builds/Development/BELLWROUGHT.exe` is dated
2026-09-05 15:10 — older than the captured code. **The live keyboard/mouse and controller routes are
therefore unverified by me.**

---

## Cycle-1 fix claims: what I could falsify and what held

| claim | verdict | evidence |
|---|---|---|
| boots into carry idle, not the death clip | **HOLDS** | vigil gameplay frames 5/15/…/75: stable carry idle, no sway, no death pose |
| attack openers blend from the entered pose | **partly** | light openers blend; the vigil heavy's blade never leaves the rear-left half (below) |
| zero-scale bands pass through; the Maul damages and Breaks | **HOLDS** | maul lands 7 hits, all on `head`, and Breaks at tick 469 |
| weapons attached and visible before the first rendered frame | **HOLDS** | vigil gameplay frame 0 shows the blade in hand |
| Toll moves and the HUD shows it | **HOLDS** (but see D2) | Toll ring "0" at frame 5 → "28" at frames 700/1000/1600 |
| health rows no longer abut | **HOLDS** | HUD crop frame 5: visible gap between the health and stamina rows |
| effigy holds a broken pose for the whole punish window, no 4 s refill | **HOLDS** | side frames 665–850: held tilt; Break bar full and does not refill |
| framing keeps the target out of the HUD band; hard lock visibly reframes | **partly** | lock reframes at frames 1628–1670 with a yellow bracket at 1660; but at frame 1085 the effigy's crossbeam sits against the break-bar band |
| camera impulse is visible on the contact frame | **HOLDS** | gameplay frame-diff spikes 3.64 (light) / 5.24 (heavy) / 6.56 (charged) at frames 186 / 471 / 660; trauma 0.14 / 0.30 / 0.34 |
| contact evidence is measured from the rendered weapon sockets | **FALSE in substance** | `contactMethod` does read `renderSocket`, but the test is saturated — see Defect 0 |

Real progress landed. It does not reach the fencepost.

---

## Defect 0 (process, not player-facing) — the contact gate still cannot fail

`contactMethod: renderSocket` is now true, but the metric it feeds is vacuous at these ranges:

* `visibleContact.detected` is true for **23–74 consecutive ticks per attack instance**
  (vigil.light1 ticks 83–117 = 23 samples; vigil.charged ticks 642–715 = 74 samples). It fires on the
  first tick of the swing, during the wind-up, because the player stands 0.98 m from a hurtbox of
  radius 0.50 m and the weapon is inside it the whole time.
* `tVis` is then chosen as the detected tick **nearest the outcome tick**. Whenever the outcome falls
  inside that window — 27 of 28 hits — the delta is 0 by construction. The one exception
  (glaive.light2, hit 217, window 218–222) yields −1. Hence "mean delta 0.0, max |delta| 0".
* The game's own hit events carry `renderContactTick`, which is **12–50 ticks earlier than the
  outcome** (vigil.light1 83 vs 96; vigil.heavy 423 vs 458; maul.heavy 538 vs 588). The report never
  surfaces this field.
* `visibleContact` at the outcome tick can be a **different body zone from the one that took damage**:
  at vigil tick 96 the hit event is `practice_effigy/body`, material iron, surface point y = 1.67,
  while `visibleContact` says zone `head`, surface `brass`, point y = 2.17.
* `renderContactTick` is `null` for 6 of 28 hits (vigil.charged, glaive.light2/light3/charged/light1
  @819/heavy @870) yet the reports say "hits: N (with visible-contact data: N)" and
  `NO_RENDER_CONTACT: 0`.

A build in which the weapon is not drawn on the contact frame passes this gate with `PASS (0 flags)`.
It did. **Until the gate measures first-visible-contact-to-outcome and fails on it, every later cycle
will get the same false PASS.**

---

## Five highest-impact defects (ranked by player harm)

### 1. P0 — Damage, hit-stop, camera impulse and the impact effect all play while the weapon is visibly somewhere else. Every attack, all three weapons.

The unambiguous case is the **Vigil heavy**. Side camera, frame 457 (= tick 458, the recorded hit,
50 health / 60 break applied): the blade is fully drawn, ~1.2 m long, extending **horizontally to the
player's rear-left into open black sky**, 180° from the effigy standing in front of him. It is still
rear-left at frames 463, 466, 469, 472, and front34 frames 455/459/463/467/471/475 confirm the same
from the opposite side. The impact quad does not appear until frames 472–483, by which time the blade
is vertical and behind him. There is no occlusion ambiguity: the blade is on screen, in empty space,
and the target is on the other side of the character. Spec §2431 forbids exactly this ("damage outside
visible contact"); §11.8 requires "a readable attack path" and "visible contact or miss".

The second form is **disappearance at contact**:
* Vigil light1, gameplay frames 94 → 95 (tick 95 → 96): at 94 the blade is drawn pointing up-right,
  away from the effigy at upper-left; at 95 — the recorded hit, with hit-stop (frames 95 and 96 are
  identical) and the ContactLight quad on the effigy — **no blade is drawn anywhere in frame**, and the
  character's floor shadow loses the blade spike it carried at frames 93 and 94 (contrast-boosted crop
  `vg_shadow.png`). No blade is drawn in any frame from 95 to 107; it returns around frame 113.
* Maul heavy, side frames 478–489: the head passes above the effigy's finial at 482 and is not drawn
  from 483 onward.
* Glaive light1 — a **thrust** — side frames 188–199: the shaft stands vertical beside the effigy at
  188–193, is not drawn from 194, and the quad appears at 195. The thrust never travels forward.

Net player experience: you never see a weapon meet the dummy. You see a swing go somewhere else, the
weapon vanish, and two white squares appear.

### 2. P0/P1 — A third of the "full kit" produces no contact at all.

Per-instance audit of `activeHitboxes` vs `hitEvents` (all three analyses):

* `maul.light2` (Back Bell) **whiffs 3/3** — instances at ticks 218, 330, 815, zero hit events — at the
  identical standing position where `maul.light1` and `maul.light3` land. Side frames 208–228 show the
  head arcing **over the top** of the effigy's finial. The middle step of the maul's own three-hit chain
  structurally cannot connect at the range the other two do.
* **`maul.charged` does not exist.** The script holds Heavy for 100 ticks; the maul goes
  HeavyWindup 538 → HeavyActive 572 with no `ChargeHold` state and produces a plain `maul.heavy`.
  Vigil and glaive both produce a `charged` instance. Deadfall (135–170 break) is absent from the
  build's evidence entirely.
* `*.dodgeattack` **whiffs 3/3** (hitboxes at ticks 1063 / 1061 / 1070, no hit events) — the recentre
  row leaves the player ~6 m out (vigil player z = −4.39 at tick 1050).
* `*.utility` **whiffs 3/3** (ticks 1266 / 1261 / 1274) — pressed at ~3 m for a ≤0.5 m move.
* **Weapon Art never fires in any kit.** The kit earns Toll 28 (vigil) / 20 (maul) / 8 (glaive) against
  a cost of 100; the audio cue log shows `ui.refuse` in all three runs and there is no `Art` player
  state and no `*.art` attack instance anywhere. The cycle-1 fix that seeded Toll to 0 so it could be
  *earned* replaced "fires from an empty ring" with "never fires".
* **Guard, perfect guard and guard counter are never exercised**: `ScenarioCatalog.PlayerFullKit` sets
  `d.boss.aiFreeze = true`, the effigy never attacks, and player health is 100 for all 1779 ticks in
  all three runs.

Milestone 1's pass condition names dodge attack, guard counter, utility and Weapon Art explicitly.
None of them has contact evidence.

### 3. P1 — Stamina reaches zero and nothing happens.

Maul: stamina 28.5 at tick 410, then `HeavyWindup` at tick 419 **with stamina 0**, and the full 34-cost
heavy executes; the same again at tick 538 and at `DodgeAttack` tick 1049. Gameplay HUD crops at frames
445 and 465 show the stamina bar **completely dark** — no colour change, no flash, no refusal, no
exhaustion state, no audio. `BALANCE.md §1` specifies a 1.05 s exhaustion delay and §3 a 1.15 s guard
break at 0 stamina; neither is presented. The maul's own kit (light chain 20+22+27 plus a heavy 34 =
103) exceeds the 100-point bar, so the weapon cannot perform its own chain within its resource, and the
game does not tell the player that this matters. P-02 ("running dry must be visibly punished rather
than silently fatal") fails.

### 4. P1 — All three weapons are evaluated at an identical 0.98 m; the glaive never uses its blade and never Breaks.

`TimelineInputSource.StandoffMetres` sets 1.55 / 1.75 / 2.10 m per weapon. The recorded player position
at **every single hit in all three runs is z = 0.72, i.e. separation 0.98 m** — the player walks into
the effigy's collider and stops. The per-weapon standoff never takes effect.

Consequences, all directly measurable:
* Glaive hit bands: **`shaft` 10/10**, never `blade`. Every glaive hit is ×0.8 health / ×0.72 break
  (light1 16 instead of 20). The fix-wave comment "the glaive lands on its blade band (2.0–2.2 m)
  instead of always on the shaft at ×0.8" did not work; this is cycle-1 defect 11 unchanged.
* The glaive accumulates 219.8 break across its whole 30 s run against a 255 threshold, so it **never
  Breaks the effigy**: no boss state transition after `Dormant` in the glaive analysis, no
  `break.burst` cue, no broken pose on film. There is no Break evidence for one of the three weapons.
* The reach axis — the glaive's entire identity, and the reason the maul's commitment matters — is
  absent from the evidence. Three weapons are shown doing the same thing from the same spot.

### 5. P1 — The Break window, the game's payoff moment, is unreadable.

* **Two "Practice Effigy" labels are drawn on top of each other** for the whole punish window —
  gameplay frames 690, 730, 790 (clean at 660 and 840); the frame-730 zoom shows two labels at the same
  centred anchor at slightly different widths, producing illegible mush. The enemy name and whatever
  the second label says (presumably the Break announcement) are both destroyed.
* The Break burst is a cluster of **untextured yellow squares** plus a single thin unlit yellow ring
  (side frames 680–830; gameplay frame 700). The contact effect for every non-charged hit in the game
  is 2–4 **untextured white squares** and the same `ContactLight` cue regardless of weapon or weight —
  a 22-damage vigil light1 and a 70-damage maul heavy produce the same visual.

---

## Also observed (scored, not in the top five)

* **Dodge is a pose-locked slide.** Side frames 976–996: the character travels ~3.1 m in a single
  frozen crouch, feet motionless, no plant, no recovery step. i-frames are correct on the data (active
  at ticks 950 and 1040 from dodges at 935/1024) but have **no visual tell at all**.
* **The shoulder pauldron reads as a second head.** `art-previews/unfinished/cap_unfinished_front_idle.png`:
  the white pauldron is the same size, value and rounded shape as the helmet and sits directly beside
  it. At gameplay scale (gameplay frames 5–95, 1085) the character reads as two-headed. That is a
  silhouette-readability defect, not merely first-pass roughness.
* **Boots cross the arena grid** in the approach (side frames 66, 72, 75, 81) — they read as sunk into
  the floor plane. Moderate confidence; the outline shader makes this hard to call definitively.
* **No capture carries an audio stream** (ffprobe: h264 video only, no audio track on any of the 15
  mp4s). The cue design in the analysis is good on paper — per-weapon `swing_light`/`swing_heavy`/
  `body_light`/`body_heavy`, per-material `impact.iron`/`impact.brass`, `toll.25`, `break.burst`,
  `guard_enter`/`guard_exit`, `phial_start`/`phial_apply`, `ui.refuse` — but **nothing about audio can
  be heard**, and audio information is a ≥8.8 gate.
* **Aim, strafing and turning are never exercised**: `player.facingDeg = 0` and `player.pos.x = 0` for
  all 1779 ticks in all three runs; the scripted aim is a constant `Vector3.forward`.
* **Framing**: the subject sits in the upper-left with ~55 % of the frame empty floor (gameplay frames
  700, 1085); the effigy is ~9 % of frame height; at frame 1085 its crossbeam sits against the HUD
  break-bar band. The arena is a flat unlit disc with a painted polar grid, four square pillars and a
  black void sky (root frame 95).
* **Toll ring legibility**: dark-red digits on a dark-brown ring with no panel, so the arena's black
  grid lines are drawn straight through the number (gameplay bottom-centre crops at frames 1000, 1600).
* **Phial works**: 3 filled at frame 1560, 2 filled + 1 spent from frame 1620 (heal ran ticks 1500–1569
  = 1.15 s, matching spec).
* **Performance is genuinely good** — `Docs/PERFORMANCE.md` 10-minute soak: frame median 1.24 ms, P95
  3.48 ms, main 1.08 ms, GPU 0.48 ms, GC 0 B/frame, 0 exceptions; all three capture runs log
  `errors logged 0, exit 0`. Tests: EditMode 323/323 pass; PlayMode 88 pass, 1 ignored
  (`FrameDumperTests.WritesFramesUnderOutDir_PerCamera_ZeroBased`, batchmode `WaitForEndOfFrame`,
  documented).

---

# Build/hash

Captures `2026-09-06_a0f45d1_qacapture`, git `a0f45d1f3a02e24f74492848a12105df36778c6b`, exe sha
`c8b0d73dc40e`, Unity 6000.3.21f1, QACapture, 1920×1080, seed 1/2/3, 1779/1775/1786 ticks.
(The brief's `33e9c79` build was **not** the build captured, and I did not run it.)

---

# Scenario: player-vigil-full-kit

**Scores** (N/A = out of scope at Fencepost 1)

1. neutral input response = 6.5 — states start on the press tick; `GuardEnter`→`GuardLoop` in 2 ticks (1142→1144) matches BALANCE §3. No live KBM route in evidence. [gameplay, ticks 83 / 1142–1144]
2. movement weight = 5.5 — stiff hunched walk, no arm swing, boots crossed by the floor grid [side frames 66–81]; dodge translates 3.1 m in one frozen crouch pose [side frames 976–996]; no strafe or turn anywhere (x = 0, facing = 0, all 1779 ticks).
3. independent aim = 3.0 — **unevidenced, not observed broken**: aim is a constant `Vector3.forward`; facing never changes across 1779 ticks.
4. free camera framing = 5.0 — subject in the upper-left, ~55 % empty floor, effigy ~9 % of frame height [gameplay frames 700, 1085]; camera never orbits.
5. hard-lock framing = 6.5 — real reframe plus a yellow bracket marker [gameplay frames 1628–1670, marker at 1660]; still small and high-left when locked; exercised once, against a stationary target.
6. arena-edge camera = 3.0 — **unevidenced**: max excursion z = −4.39 m [tick 1050]; the camera never meets a wall.
7. weapon silhouette = 7.0 — distinct model [art-previews `cap_vigil_blade_side_idle.png`], but near-invisible edge-on at gameplay scale [gameplay frame 1085] and absent on the contact frame [gameplay frame 95].
8. weapon identity = 5.0 — trauma/hit-stop now differentiated (0.14/0.04 light, 0.30/0.08 heavy) but the weapon is played at the same 0.98 m as the other two [player z = 0.72 at all 11 hits] and its Art never fires [`ui.refuse`, no `vigil.art*` instance].
9. animation anticipation = 4.5 — wind-up legible [side frames 88–94] but the heavy's blade stays rear-left for the entire active window [side frame 457; front34 frames 455–475]: §11.8 items 2 and 3 fail.
10. hand/foot contact = 4.0 — dodge slides with no foot plant [side frames 976–996]; weapon leaves the hands at contact [gameplay frame 95; shadow spike present at 93/94, absent at 95/96].
11. visible hit accuracy = 1.5 — see Defect 1 [side frame 457 = tick 458; gameplay frames 94→95 = ticks 95→96].
12. impact weight = 4.5 — impulse and hit-stop are real and scaled [frame-diff 3.64 / 5.24 / 6.56 at frames 186 / 471 / 660] but the only contact visual is 2–4 white untextured squares, identical for light and heavy [side frames 96–107, 472–483].
13. stamina clarity = 5.5 — bar reads and regen matches spec, but there is no exhaustion presentation to test on this weapon (min stamina 44) and none exists in the build [see maul].
14. guard reliability = 4.0 — 2-tick enter matches spec; **nothing is ever guarded** (`aiFreeze = true`, player health 100 for 1779 ticks).
15. perfect-guard clarity = 3.0 — no perfect guard occurs anywhere in the capture.
16. dodge reliability = 5.5 — i-frames active at ticks 950 / 1040, travel 3.1 m ≈ spec; no i-frame tell; dodge attack whiffs [tick 1063, no hit event].
17. Break satisfaction = 5.5 — broken pose held frames 665–850 and no refill (both fixes hold); announcement is two overlapping labels [frames 690–820, zoom at 730]; burst is yellow squares.
18. Toll usefulness = 3.5 — Toll moves and displays [ring "0"@5 → "28"@700/1000/1600] but caps at 28 against a cost of 100, so the only thing it buys is never seen; digits are dark red on dark brown with grid lines through them [frames 1000, 1600].
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 4.0 — flat unlit disc, painted polar grid, four pillars, black void sky, nothing tactical [root frame 95; gameplay frame 1085].
26. player visual quality = 4.5 — pauldron reads as a second head [art-preview `cap_unfinished_front_idle.png`; gameplay frames 5–95]; boxy limbs, no hands, flat slab cape; a long curved black element at the left shoulder swings independently [side frames 72–81, 96–126].
27. boss visual quality = N/A (not in scope at Fencepost 1)
28. materials/lighting = 4.0 — everything beyond the floor is pure black with one flat grey band; the whole frame occupies about two values [side frames 93–95]. No default/magenta material seen: under-lit, not broken.
29. VFX restraint = 6.0 — genuinely restrained, but the effects are untextured quads carrying no information, and there is no weapon trail to carry the swing [side frames 96–107].
30. audio information = 4.0 — **no audio stream in any capture**; only the cue list is evidence. A ≥8.8 gate with nothing audible cannot be scored higher.
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 3.5 — doubled title through the whole Break window [frame 730]; no panel behind any element; Toll at the bottom edge, Break at the top. Health/stamina rows no longer abut [frame 5] — fix holds.
33. accessibility = 3.5 — state carried by colour and position only; no shape or text on the Break meter; the one text element is doubled and illegible; no options observable.
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8.5 — soak passes every target with large margin, 0 exceptions; deductions for a different build (aa04f26), one-effigy content, no 1440p/Release-Perf run, and the recorder's 0→+31 frame drift against the tick stream.
36. originality = 6.0 — Toll/Break/Phial and the per-weapon Break multiplier are a coherent, non-generic take; nothing distinctive is visible on screen yet.
37. desire to retry = 3.0 — contact is invisible, nothing fights back, a third of the kit does nothing.
38. finished-demo impression = 2.5 — doubled title text, untextured square VFX, a weapon that vanishes on impact, a black void sky.

**Overall mean over the 29 scored categories = 4.57**

**Five highest-impact defects:** as listed above (1 visible contact; 2 dead inputs; 3 stamina zero;
4 identical 0.98 m spacing; 5 unreadable Break window). Vigil-specific weight: defects 1, 2, 4, 5.

**Evidence screenshot/timecode:** capture `2026-09-06_a0f45d1_player-vigil-full-kit_t01` —
side frame 457 (t = 7.617 s, tick 458) blade rear-left at the recorded hit;
front34 frames 455/459/463/467/471/475 same swing from the far side;
gameplay frames 94 → 95 (t = 1.567 → 1.583 s, ticks 95 → 96) blade drawn away, then no blade, hit-stop, quad;
gameplay frames 93–96 contrast-boosted floor shadow (spike at 93/94, gone at 95/96);
hitbox frames 94/95 (red attack capsule appears at 95 over the dome with no mesh along it);
gameplay frame 730 (t = 12.17 s) doubled title;
side frames 680–830 broken pose + yellow square burst + ring;
gameplay frames 1628–1670 lock-on reframe, bracket at 1660;
gameplay frame 1085 (t = 18.08 s) framing and HUD-band proximity;
side frames 976–996 dodge slide; side frames 66–81 walk;
analysis `player-vigil-full-kit_t01.analysis.json` ticks 96 / 458 / 642 / 1063 / 1266.

**Why the player notices:** every swing ends with the weapon somewhere other than the enemy and the
enemy reacting anyway. The one moment the game builds to — the Break — is announced by two words
printed on top of each other. Two of the six things the player can press do nothing.

**Likely system/files:** the weapon-socket vs. skinned-mesh binding under `Weapon_R` and whatever
disables or relocates the weapon renderer during the active/recovery window (I did not read the
runtime combat code, so this is inference from the render, the shadow and the hitbox overlay);
attack-clip authoring for `vigil.heavy` (the swing plane sits on the wrong side of the body relative to
facing); `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs`
`Approach`/`Recentre`/`StandoffMetres` (the standoff never applies; recentre lags 2–6 m behind the next
press); `Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs` `PlayerFullKit` (`aiFreeze = true` makes
guard/perfect-guard/counter unobservable, and Toll 0 makes the Art unreachable); the analyzer's `tVis`
selection and its silent drop of `renderContactTick`; the target-name HUD widget (two labels at one
anchor); the stamina/exhaustion presentation path.

**Smallest effective fix:** (a) make the analyzer report `outcomeTick − firstVisibleContactTick` per hit
and flag anything over 1, and treat a hit whose `renderContactTick` is null as `NO_RENDER_CONTACT` —
this alone turns the current PASS into a FAIL and stops the false green; (b) draw the weapon on the
contact frame — fix the socket/renderer so the mesh is where the capsule is; (c) in the kit script, back
the player off to `StandoffMetres` and *wait for arrival* before each press (an assert that separation is
within ±0.1 m of the standoff at press time would have caught this); (d) give the Weapon Art an evidence
path (seed Toll 100 in a dedicated `*-art` scenario rather than trying to earn 100 in 30 s); (e) render
one label for the target name and put the Break announcement on its own anchor; (f) add an exhaustion
state with a bar colour change and refuse attacks whose cost exceeds current stamina.

**Pass/fail: FAIL.** Mean 4.57 (needs ≥ 8.8); 24 of 29 scored categories below 8.0; every named gate
category fails — input response 6.5, camera 5.0/6.5/3.0, visible hit accuracy 1.5, attack readability
4.5, weapon identity 5.0, animation 4.5, audio information 4.0, finished-demo impression 2.5; weapon
identity 5.0 < 8.7. Open P0s: damage outside visible contact; a third of the kit produces no contact.
Placeholder art used as the only contact/Break language. Live KBM and controller routes not run.

---

# Scenario: player-maul-full-kit

**Scores** (only entries that differ from the vigil block are re-justified)

1. neutral input response = 6.0 — a 34-cost heavy is accepted and executed at stamina 0 [ticks 419, 538; HUD frames 445, 465].
2. movement weight = 5.5 — as vigil (same rig, same script).
3. independent aim = 3.0 — unevidenced (facing 0, x 0, all 1775 ticks).
4. free camera framing = 5.0 — as vigil.
5. hard-lock framing = 6.5 — as vigil.
6. arena-edge camera = 3.0 — unevidenced.
7. weapon silhouette = 7.5 — the block head is the clearest read of the three at gameplay scale [side frames 440–500]; still absent at contact [frame 483].
8. weapon identity = 4.0 — the heaviest trauma/hit-stop (0.20/0.07 light, 0.38/0.11 heavy) and the 1.32× Break multiplier are correct and it does Break the effigy [tick 469]; but **its charged Deadfall does not exist** (no `maul.charged` instance; HeavyWindup 538 → HeavyActive 572 with no `ChargeHold`), its light2 whiffs 3/3, and it is played from the same 0.98 m as the others.
9. animation anticipation = 4.0 — `maul.light2` swings the head **over** the effigy's finial [side frames 208–228] so the chain's middle beat reads as a miss with no reason; the heavy's head is up-left of the target at the impact frame [side frame 482] and not drawn from 483.
10. hand/foot contact = 4.0 — as vigil.
11. visible hit accuracy = 1.5 — [side frames 478–489: head above/left of the finial at 482, not drawn 483+].
12. impact weight = 4.5 — heaviest numbers of the three, same white-square visual.
13. stamina clarity = 3.0 — stamina 0 at ticks 419, 538, 1049 with a full heavy executing and **no exhaustion presentation of any kind** [HUD frames 445, 465]; the weapon's own chain + heavy costs 103 of a 100 bar.
14. guard reliability = 4.0 — never exercised.
15. perfect-guard clarity = 3.0 — never occurs.
16. dodge reliability = 5.5 — dodge attack whiffs [tick 1061].
17. Break satisfaction = 5.5 — Breaks at tick 469, pose held, 1.15× riposte bonus visible in the data (80.5 vs 70 at tick 588); doubled label and square burst as vigil.
18. Toll usefulness = 3.0 — Toll reaches only 20; not even the 25 threshold cue fires; **two** `ui.refuse` events.
19. boss attack readability = N/A · 20. boss fairness = N/A · 21. boss identity = N/A ·
22. boss phase transformation = N/A · 23. projectile readability = N/A · 24. duo coordination = N/A
    (all: not in scope at Fencepost 1)
25. arena composition = 4.0 · 26. player visual quality = 4.5 · 27. boss visual quality = N/A ·
28. materials/lighting = 4.0 · 29. VFX restraint = 6.0 · 30. audio information = 4.0 (no audio stream) ·
31. music identity = N/A · 32. UI hierarchy = 3.5 · 33. accessibility = 3.5 · 34. retry flow = N/A ·
35. performance = 8.5 · 36. originality = 6.0 · 37. desire to retry = 3.0 ·
38. finished-demo impression = 2.5 — all as the vigil block, same evidence.

**Overall mean over the 29 scored categories = 4.41**

**Five highest-impact defects:** 1 visible contact; 2 dead inputs (here: light2 0/3, no charged attack
at all, dodge attack, utility, Art); 3 stamina zero with no presentation (worst on this weapon);
4 identical 0.98 m spacing; 5 unreadable Break window.

**Evidence screenshot/timecode:** capture `2026-09-06_a0f45d1_player-maul-full-kit_t01` —
side frames 478–489 (t = 7.967–8.150 s, hit tick 469) heavy impact with the head clear of the target,
then not drawn; side frames 208–228 (t = 3.47–3.80 s, hitbox tick 218) light2 arcing over the finial;
gameplay HUD frames 405/425/445/465 stamina bar empty through a full heavy;
analysis instances 4294967299 / 4294967301 / 4294967306 (light2, no hit events),
4294967308 / 4294967309 (dodge attack, utility, no hit events); no `maul.charged` instance;
audio cue set contains 2 × `ui.refuse` and no `toll.*`.

**Why the player notices:** the middle hit of the maul's own combo passes over the enemy's head every
time; the bar that is supposed to govern commitment sits at zero for most of the fight and changes
nothing; and the weapon's signature charged attack cannot be performed.

**Likely system/files:** `maul.light2` clip/hitbox height authoring (the head is above the head hurtbox
during the active window at 0.98 m); the charge-hold acceptance path for the maul's 1.00 s threshold
(the state machine goes straight to `HeavyActive`); the stamina gate and exhaustion presentation; plus
the shared items listed in the vigil block.

**Smallest effective fix:** clamp `maul.light2`'s active band to the target's body height (or lower the
swing plane by the ~0.5 m the frames show it overshooting), and add one PlayMode test that asserts each
light in a chain connects with a body-height dummy at the same standoff; make the charge path
weapon-agnostic and assert `charged` fires for all three weapons in the kit; add an exhaustion state.

**Pass/fail: FAIL.** Mean 4.41; 25 of 29 categories below 8.0; weapon identity 4.0 < 8.7; every named
gate category fails. Open P0s as vigil, plus a missing signature move.

---

# Scenario: player-glaive-full-kit

**Scores** (only entries that differ are re-justified)

1. neutral input response = 6.0 — the punish chain drops back to `light1` (ticks 775 → 806 Locomotion → 807 `light1`) instead of continuing to `light2` on a +26-tick press, so the glaive's combo window closes earlier than the other two under identical input.
2. movement weight = 5.5 · 3. independent aim = 3.0 (unevidenced) · 4. free camera framing = 5.0 ·
5. hard-lock framing = 6.5 · 6. arena-edge camera = 3.0 (unevidenced).
7. weapon silhouette = 6.5 — the business end is a small hook on a long plain shaft, so at gameplay scale it reads as a stick [art-previews `cap_thorn_glaive_side_idle.png`; side frames 188–193].
8. weapon identity = 3.5 — **10/10 hits on the `shaft` band**, never `blade`; every hit is ×0.8 health / ×0.72 break; the reach that is its whole identity is never used (player z = 0.72 at every hit); the Art never fires (Toll 8 of 100); it never Breaks the effigy.
9. animation anticipation = 4.0 — `glaive.light1` is a thrust and never travels forward: the shaft stands vertical beside the effigy [side frames 188–193] and is simply not drawn from 194.
10. hand/foot contact = 4.0 · 11. visible hit accuracy = 1.5 [side frames 188–199; hit tick 196].
12. impact weight = 4.0 — the lightest numbers of the three (0.16/0.045 light, 16 damage) with the same white-square visual as a 70-damage maul heavy.
13. stamina clarity = 5.5 — never drops below 49, so nothing is tested.
14. guard reliability = 4.0 · 15. perfect-guard clarity = 3.0 · 16. dodge reliability = 5.5 (dodge attack whiffs, tick 1070).
17. Break satisfaction = 3.0 — **the glaive never Breaks the effigy in the entire 30 s run**: 219.8 accumulated break against a 255 threshold, no boss state transition after `Dormant`, no `break.burst` cue, no broken pose on film. There is no Break evidence for this weapon at all.
18. Toll usefulness = 2.5 — Toll reaches 8 of 100; the ring barely moves off zero; `ui.refuse` on the Art.
19. boss attack readability = N/A · 20. boss fairness = N/A · 21. boss identity = N/A ·
22. boss phase transformation = N/A · 23. projectile readability = N/A · 24. duo coordination = N/A
    (all: not in scope at Fencepost 1)
25. arena composition = 4.0 · 26. player visual quality = 4.5 · 27. boss visual quality = N/A ·
28. materials/lighting = 4.0 · 29. VFX restraint = 6.0 · 30. audio information = 4.0 (no audio stream) ·
31. music identity = N/A · 32. UI hierarchy = 3.5 · 33. accessibility = 3.5 · 34. retry flow = N/A ·
35. performance = 8.5 · 36. originality = 6.0 · 37. desire to retry = 3.0 ·
38. finished-demo impression = 2.5 — as the vigil block, same evidence.

**Overall mean over the 29 scored categories = 4.33**

**Five highest-impact defects:** 1 visible contact; 4 the weapon is only ever evidenced on its weak band
at point-blank (worst on this weapon); 2 dead inputs (dodge attack, utility, Art); 5 no Break evidence
at all; 3 the shared readability/UI failures.

**Evidence screenshot/timecode:** capture `2026-09-06_a0f45d1_player-glaive-full-kit_t01` —
side frames 188–199 (t = 3.13–3.32 s, hit tick 196) thrust never travels forward, shaft not drawn from
194; analysis hit table: band `shaft` on all ten hits at ticks 196/217/303/328/363/467/641/787/819/870,
player z = 0.72 at every one; no boss state transition after tick 10; audio cue set has no `break.burst`
and no `toll.*`; instances 4294967309 / 4294967310 (dodge attack tick 1070, utility tick 1274) with no
hit events; `renderContactTick` null on 5 of its 10 hits.

**Why the player notices:** the polearm is played inside its own minimum range, so it is a weaker
version of the sword with no compensating reach — 16 damage per light where the maul does 31 — and its
posture pressure is so low it can never open the enemy up.

**Likely system/files:** `TimelineInputSource.StandoffMetres` / `Approach` / `Recentre` (2.10 m never
reached; the player walks into the collider and stops at 0.98 m); the glaive's band layout (the `blade`
band is a small fraction of a long weapon, so at any realistic melee range the shaft is what lands —
worth a design check, not only a script fix); the combo-window length for `glaive.light1`.

**Smallest effective fix:** make the kit script wait until the measured separation is within ±0.1 m of
`StandoffMetres` before pressing, and add an assert that the glaive's evidence contains at least one
`blade`-band hit; if the blade band still cannot be reached from a legal fighting distance, the band
layout — not the script — is the defect.

**Pass/fail: FAIL.** Mean 4.33; 25 of 29 categories below 8.0; weapon identity 3.5 < 8.7; every named
gate category fails; no Break evidence for this weapon.

---

# Combined block — Fencepost 1 as a whole

**Build/hash:** `a0f45d1`, captures `2026-09-06_a0f45d1_qacapture`.

**Scenario:** all three player kits vs. the Practice Effigy.

**Scores:** combined mean of the three scenario means = **4.44**. Lowest category across all three:
visible hit accuracy 1.5. Highest: performance 8.5. No category reaches the 8.8 gate; only performance
clears 8.0.

**Five highest-impact defects:** as ranked above, plus Defect 0 (the contact gate cannot fail), which
is not player-facing but is the reason defects 1 and 2 shipped through QA with a green report.

**Pass/fail: FAIL on every axis of §28.2.** Mean 4.44 < 8.8; 24–25 of 29 scored categories < 8.0;
weapon identity 5.0 / 4.0 / 3.5, all < 8.7; open P0s; placeholder art is the only contact and Break
language; the live keyboard/mouse route and controller route are not in evidence; and the contact gate
that is supposed to catch the top defect cannot fail.

**The single highest-leverage action** is not an art or animation fix — it is Defect 0. Make the contact
analyzer measure first-visible-contact-to-outcome and fail on it, and treat a null `renderContactTick`
as a flag. Until then a build whose weapons are not drawn on the contact frame will keep reporting
`PASS (0 flags), contactPass true, mean delta 0.0`.
