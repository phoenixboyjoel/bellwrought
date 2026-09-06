# Critic 1 — Fencepost 1 (Combat Laboratory) — adversarial review

Reviewer: Critic 1 (fresh; implemented nothing scored here). Lead focus: input response, animation anticipation/contact,
visible hit accuracy, impact weight, guard/perfect-guard/dodge clarity (categories 1, 2, 9-17).
Date: 2026-09-05. Scratch: `...\scratchpad\critics\c1\` (sheets in `sheets\`, single frames in `frames\`, tooling `tiles.py`, `vid_stats.py`).

## Method and evidence notes (read first)

- Build: `C:\PFS\projects\bellwrought\Builds\Development\BELLWROUGHT.exe`, git fd1030c (build record says `dirty: true`),
  exe sha256 **c8b0d73dc40e**... (`Get-FileHash`). Caveat: the Development and QACapture exes hash identically (both c8b0d73dc40e; the
  exe is the 667 KB Unity launcher stub, content lives in `BELLWROUGHT_Data`), so "exe sha12" does not identify a build. CAPTURE_INDEX
  rows carry the same sha12 for 96a0404, f1fe8cc and fd1030c. Recommend hashing `BELLWROUGHT_Data\globalgamemanagers` + `Managed\Bellwrought.*.dll` instead.
- Primary evidence: `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-05_f1fe8cc_qacapture\` (vigil t01/t02, maul t01, glaive t01;
  build f1fe8cc, also `dirty: true`) and `...\2026-09-05_fd1030c_qacapture\` (vigil t01). Tests: EditMode `20260905-162324.xml` 220/220,
  PlayMode `20260905-162352.xml` 70/71 (+1 ignored). Performance: PERFORMANCE.md soak on QACapture aa04f26.
- Tick -> video frame mapping (verified against contact flashes and the red active-capsule overlay): frame = tick - 1 + hit-stop frames
  accumulated before that tick (3 per light hit, 6 per heavy, 6-7 per charged, 8-9 per art). Frames are rendered during hit-stop while the
  sim tick does not advance (vigil: 1316 ticks / 1346 frames). mp4 time = frame / 60.
- Vigil t01 (f1fe8cc) ended by scenario TIMEOUT at tick 1316 (exit 20), not 1323 as GOALS.md states for "each"; t02 and fd1030c reached 1323.
- Evidence-quality defects in the capture rig itself (they affect what the team has been looking at):
  1. `side` and `front34` review mp4s/strips are vertically inverted (character feet-up, floor above). `root`/`hitbox` are top-down and
     by the shadow direction also inverted. Only `gameplay` (ScreenCapture path) is upright. `FrameDumper.cs` line 57 applies one flip
     rule (`SystemInfo.graphicsUVStartsAtTop`) to both the screen-capture and camera-RenderTexture paths; they need opposite handling.
     I re-flipped side/front34 with ffmpeg `vflip` for review.
  2. The analyzer's "visible contact" is not visual. `AnalysisWriter.cs` writes `visibleContact` at the HitContact tick with
     `method: "simContact"` (header `contactMethod: "simContact"`), so T_vis == T_hit by construction and the GOALS claim
     "|T_hit - T_vis| = 0 ticks" is a tautology. `Tools/analyze/contact_analyzer.py` then reports PASS. This gate passed three kits in
     which, as shown below, no weapon is rendered at all.
  3. The full-kit scenario freezes the effigy (`aiFreeze: true`, boss state Dormant throughout). No capture contains an incoming attack,
     so guard reliability, perfect guard, dodge-vs-attack, and guard counters are not exercised anywhere. Toll stays 0 for the entire run
     in all three kits (even after the vigil Break at tick 512); the Weapon Art is granted by the scenario. Lock-on presses (ticks 1137,
     1200) produce no observable change in any camera or HUD element. Facing is 0 deg for every tick; aim is never exercised. F1-11
     (kit drifts out of reach after the dodge cluster) is confirmed: vigil/glaive Utility, Art and Phial all execute 7 m from the effigy.
- A human-driven live session (F1 overlay, F8 Frame Lab, controller) was not available to me; categories that need one are marked.

## Root findings (the two P0s)

**P0-A. No weapon mesh is rendered for any weapon.** `Assets/Bellwrought/Prefabs/Player/TheUnfinished.prefab` instantiates only
`sk_unfinished.fbx` (guid e43ce4f9...). A guid search for `sk_vigil_blade.fbx` (cb77edaa...), `sk_grave_maul.fbx` (8b628adb...) and
`sk_thorn_glaive.fbx` (d15edb8a...) finds no prefab, scene or script that references them; no script references the `Weapon_R` socket
named by `clips.json` `attach.socket`. In every frame I stepped, the character's hands are empty. The front34 crops at f12 of the vigil,
maul and glaive runs are pixel-identical (`sheets\front34_idle_three_weapons_f12.png`): the only weapon-like element is a small dark wedge
fixed at the right hip (the Weapon_R rest pose, socketRest [-0.343,-0.117,0.874]) that never moves relative to the pelvis and is the same
in all three kits. The HUD says "Vigil Blade" / "Thorn Glaive" while the body swings nothing. Every one of the 24 recorded hits is a spark
appearing on the effigy with nothing touching it (e.g. `sheets\side_vigil_f74.png`, `side_glaive_f71.png`, `side_maul_f380.png`,
`vigil_front34_f66-74.png`, `vigil_L1_hitbox_f66-77.png` where the red capsule sweeps in front of a player whose hands are bare).
Categories 7, 8, 9, 10, 11, 12 are dominated by this.

**P0-B. Grave Maul: 5 of 8 hits deal 0 damage and 0 Break while playing full contact feedback.** Hit table (`player-maul-full-kit_t01`):
tick 82, 145, 230 -> `practice_effigy/leg`, 0/0 (Low Toll, all three uses); tick 366 -> body 0/0 (Burial Stroke); tick 526 -> body 0/0
(Deadfall at 1.67 s charge). Cause: `WeaponDefinition` chain for the maul is [base->mid = band Haft r0.06, mid->tip = band Head r0.22];
`attacks.json` sets `bands.haft = 0` for maul.light1/heavy/charged; `HitDetection.cs` lines 221-255 test links in chain order and
`hitThisTarget = true; break` on the first overlap ("first hurtbox wins: one request per target per instance"), so the haft eats the
instance and the head never resolves. At every spacing in the kit (1.7 m, 1.45 m, 0.98 m from the effigy axis) the haft reaches the
effigy first. The resolver still publishes HitContact -> hit-stop (6 ticks), `impact.stone`/`impact.iron` audio, ContactLight VFX,
camera impulse. The analyzer has no zero-damage flag and reports PASS. From the player's chair: "my hammer connected, the dummy flashed
and clanged, nothing happened."

## Scenario: player-vigil-full-kit (seed 1)

```
Build/hash: Development fd1030c (dirty) exe sha256 c8b0d73dc40e (launcher stub; same for QACapture). Captures: QACapture f1fe8cc t01 (1316 ticks, timeout) + t02 (1323), QACapture fd1030c t01 (1323).
Scenario: player-vigil-full-kit, seed 1, CaptureStage, effigy frozen, scripted input (no aim, no locomotion), 8 hits (L1 x3, L2 x2, L3, heavy, charged->Break at tick 512).
Scores:
 1. neutral input response = 8.0   (press tick == state tick for every action; first anticipation frame renders on the press tick (f59 for tick 60); but buffered combo presses resolve 2 ticks after the earliest legal tick: L2 at 146 vs window 144, chain L2 232 vs 230, L3 257 vs 255; and every idle->attack transition is a hard pop from the swaying idle, no blend: gameplay f58->f59)
 2. movement weight = 6.0          (only the dodge and 0.2 m attack step-ins are exercised; dodge is an eased 3.35 m backward slide with a body lean, no foot plant, no dust — vfx_DodgeDust never fires in the VFX ledger; walk/run never captured)
 3. independent aim = N/A (never exercised: facing 0 deg every tick, aim held forward by the script; needs a live session)
 4. free camera framing = 7.0      (fixed elevated 2.5D frame keeps both actors in view at 7 m separation; effigy sits under the HUD row and its name label overlaps its crown at max separation: glaive f769; character is ~90-150 px tall at 1080p)
 5. hard-lock framing = N/A (HardLock presses at ticks 1137/1200 produce no visible change in any camera or HUD, f1166-f1229; no lock field in the analysis; unverifiable here — treat as a suspected defect)
 6. arena-edge camera = N/A (player never nears an edge; CaptureStage disc; not exercised)
 7. weapon silhouette = 2.0        (no Vigil Blade mesh in the build: hands empty in every frame; the standalone turntable `cap_vigil_blade_sheet.png` is a clean 9 but the player never sees it)
 8. weapon identity = 4.0          (sim timing/damage rows match BALANCE 6.2 exactly — L1 hit at +15 ticks in the 0.21-0.32 window, heavy +34, charged auto-release at 1.45 s, Break at 512 — but nothing is visibly a sword; the Answering Cut stance reads only as a raised empty fist with sparkles, f950-f1004)
 9. animation anticipation = 5.0   (L1: 10-frame raise f60-69 then a 1-2 frame swing f70-71; heavy: 24-frame windup then a pose snap between f366/f368 (tick 353->354) into a 12-frame static hold before the hit — no visible swing; all anticipation is performed empty-handed so the raised-arm silhouette is ambiguous)
10. hand/foot contact = 4.0        (hands never hold anything; the right hand extends to chest height at the L1 hit (side f74) with nothing in it; feet slide during the dodge by design of the slide, acceptable; the idle sway (see 26) breaks contact with the floor plane visually)
11. visible hit accuracy = 1.5     (0 of 8 hits show anything on the effigy at T_hit: sparks appear on the far-left flank at f73-74 while the arm is on the player's right; analyzer T_vis is simContact, i.e. not a measurement)
12. impact weight = 4.0            (hit-stop present: 3 frames light / 6 heavy / 6-7 charged, measured from frame counts; camera impulse (trauma 0.2) moves the effigy silhouette <= 2 px at 1080p across f70-82 — imperceptible; ContactLight is a ~40 px cluster of 4 white squares; the effigy has no reaction pose; no weapon to sell the blow)
13. stamina clarity = 6.5          (green bar reads and tracks the ledger: 86% at f75, 39% at f536; drop on accept, 30/s regen, 10/s while guarding verified; but it is an unlabeled thin bar directly under an identically styled cream health row (see 32) and there is no exhaustion cue)
14. guard reliability = N/A (no incoming attack in any capture; only verified: GuardEnter at press tick 768, pose visible at f799 = tick 770 (2 ticks, meets spec), 10/s regen while guarding)
15. perfect-guard clarity = N/A (never exercised; effigy frozen)
16. dodge reliability = 7.0        (press 613 -> state 613, first moved frame f643 (1 frame), 3.35 m in 29 ticks with ease-out, iFrames flagged true at +17/+14/+16 ticks and false at +7/+27 (ledger sampled every 10 ticks) consistent with 0.17-0.39 s; DodgeAttack at +29 ticks (>= 0.39 s); never tested against a hit)
17. Break satisfaction = 4.5       (Break reached at tick 512: BreakBurst squares + gold ring f539-f571; the ring fades at f572 = tick 549, i.e. the exact tick the 2.4 s RiposteWindow (548-692) opens; f572-f715 show no on-effigy cue and no pose change; only the HUD Break bar stays full; the script then dodges away so no punish is shown)
18. Toll usefulness = N/A (Toll = 0 for all 1316 ticks, including after the full light chain and the Break; the Art is scenario-granted; HUD shows no Toll movement — suspected defect: Toll gain disabled in the Lab)
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (no projectiles at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0        (CaptureStage: dark disc with concentric rings and four corner pillars whose long black shadow wedges cut across the floor; readable as a lab, not an arena; the real CombatLab scene was not captured)
26. player visual quality = 5.0    (blockout knight is coherent in `cap_unfinished_sheet.png`; in the build the idle loop sways the whole body ~60 deg toward the floor over its 2 s cycle — glaive gameplay f0-121: upright at f0-22, nearly prone at f44-55 — same in vigil f20-55, maul f20-55, vigil f1150-1348; the Blender `cap_unfinished_gameplay_idle.png` is upright)
27. boss visual quality = N/A (no boss; the Practice Effigy is a lab prop)
28. materials/lighting = 6.0       (flat single-tone materials, one hard key, near-black floor; the effigy reads; the player's dark armour merges with the floor from the gameplay camera; first-pass, not wrong)
29. VFX restraint = 7.0            (restrained to a fault: contact = 4 white squares, Break = gold ring + squares, Art = a few sparkles; nothing masks anything, but the contact flash under-communicates and the "hit" flash fires for haft contacts that do nothing (maul))
30. audio information = 6.0        (captures carry no audio track; from the cue ledger: impact cue on the exact hit tick (good), swing cue at attack start (good) but re-fired again at contact on every hit (CombatAudioBinder.OnContact line 44) and the heavy's contact plays the LIGHT swing cue at 354; the mix itself is unheard)
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 5.0             (player health (x 97-508) and effigy health (x 508-1410) share one row, one cream colour, one height, no gap — they read as a single bar under the centred "Practice Effigy" label; verified by the effigy bar ending at 1345 px at 92.8% and 1151 px at 71.3%; Break bar (gold) and stamina (green) are thin unlabeled lines beneath)
33. accessibility = N/A (no settings surface or reduced-flash/colour-blind mode exercised in captures; needs a live session)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 9.0              (PERFORMANCE.md soak: median 1.24 ms, P95 3.48 ms, GC 0 B on QACapture aa04f26, one frozen effigy; bounds the engine overhead only, not a fight; not re-measured on fd1030c Development)
36. originality = 7.0              (bell-effigy, gold Break ring, tasselled blade / bound-haft maul / thorn hook are distinct on paper; the hooded-knight body is generic)
37. desire to retry = 3.0          (nothing to master when swings are invisible and the maul's opener does nothing)
38. finished-demo impression = 2.5 (empty-handed fighter that bows to the floor at rest, 0-damage hammer, PASS stamps on tautological contact evidence)
 Overall mean over 22 scored categories = 5.3
Five highest-impact defects:
 1. [P0] No weapon mesh is instantiated on the player; all attacks are delivered empty-handed while sparks appear on the effigy.
 2. [P1] Idle loop sways the whole body ~60 deg toward the floor every cycle (every rest moment, every weapon).
 3. [P1] Break riposte window (2.4 s) has no on-effigy cue: the ring dies the tick the window opens; effigy never shows a broken pose.
 4. [P1] "Visible contact" evidence is tautological (simContact) and 2-4 of 5 review cameras are written inverted; the gate passed a build with no weapons.
 5. [P2] Buffered combo presses resolve 2 ticks after the earliest legal tick (L2 146 vs 144; 232 vs 230; L3 257 vs 255); idle->attack is a hard pop.
Evidence screenshot/timecode:
 1. 2026-09-05_f1fe8cc vigil t01 — front34 (vflip) f66/f70/f74 (t1.10/1.17/1.23 s; ticks 67/71/75): `sheets\vigil_front34_f66-74.png`; side (vflip) f74: `sheets\side_vigil_f74.png`; hitbox f72-77: `sheets\vigil_L1_hitbox_f66-77.png`; gameplay f70-75 zoom: `sheets\vigil_zoom_gameplay_f70-75.png`; `sheets\front34_idle_three_weapons_f12.png` (identical across kits). Guid search: `TheUnfinished.prefab` references only e43ce4f9 (sk_unfinished).
 2. gameplay f20-55 (t0.33-0.92 s): `sheets\vigil_idle_gameplay_f20-55.png`; f1150-1348: `sheets\vigil_late_gameplay_f1150-1348.png`; glaive f0-121: `sheets\glaive_idleloop_f0-121.png`; reference `Q:\...\art-previews\unfinished\cap_unfinished_gameplay_idle.png`.
 3. gameplay f531-561 (t8.85-9.35 s): `sheets\vigil_break_gameplay_f531-561.png`; f556-600: `sheets\vigil_breakring_f556-600.png`; f560-785: `sheets\vigil_breakwindow_gameplay_f560-785.png`; ledger boss state Stagger 512 -> RiposteWindow 548 -> Recover 692.
 4. `player-vigil-full-kit_t01.analysis.json` header `contactMethod: simContact`, every `visibleContact.method: simContact`; side f75 raw frame `frames\vigil_side_f075.png` (inverted as delivered); `AnalysisWriter.cs` lines 4-5, 209-217, 385; `FrameDumper.cs` line 57.
 5. ledger state transitions: Light1 123 -> press 143 -> Light2 146; 209/229/232; 232/251/257 (comboStart 0.34 s = 20.4 ticks, 0.38 s = 22.8 ticks); pop: `sheets\vigil_zoom_gameplay_f58-63.png` f58 -> f59.
Why the player notices:
 1. Every swing is mime; the sword named on the HUD never appears; sparks on the dummy come from nowhere, so timing cannot be learned from the weapon.
 2. At every pause the character folds toward the floor and stands back up; the silhouette used for reading guard/idle/facing is destroyed.
 3. The player breaks the dummy and gets a half-second ring, then a plain dummy for the 2.4 s they are supposed to be punishing.
 4. Indirect but decisive: the studio's own PASS signal is green for a build in which the core promise ("blade visibly on the target at T_hit") is false.
 5. A fast second press lands 33 ms after the window opens; at 60 Hz that is the difference between a crisp chain and a "sticky" one, and the opening pop reads as a dropped frame.
Likely system/files:
 1. `Assets/Bellwrought/Scripts/Player/Editor/PlayerPrefabGenerator.cs` (no weapon child), `Assets/Bellwrought/Scripts/Player/PlayerAnimatorDriver.cs` (no socket binding), `Assets/Bellwrought/Art/Generated/Weapons/*/sk_*.fbx` (unreferenced), `Assets/Bellwrought/Art/Generated/Player/clips.json` `attach` block (socket `Weapon_R`, identity local transform).
 2. `Tools/blender/player/unfinished_anim.py` (idle pose channels / spine), `Tools/blender/bw_pipeline` export axis + `rootMotionStripped`, `sk_unfinished.fbx` import (Generic, animationType 2), `PlayerAnimatorDriver.cs` root-motion policy for `unfinished_idle_loop` ("none").
 3. `Assets/Bellwrought/Art/VFX/Prefabs/vfx_BreakBurst.prefab` (lifetime), the VFX binder on `BreakOccurred`, `PracticeEffigy.cs` presentation (no Stagger/Riposte pose), HUD Break bar.
 4. `Assets/Bellwrought/Scripts/Capture/AnalysisWriter.cs`, `Tools/analyze/contact_analyzer.py`, `Assets/Bellwrought/Scripts/Capture/FrameDumper.cs`.
 5. `Assets/Bellwrought/Scripts/Player/InputBuffer.cs` / `PlayerStateMachine.cs` combo-window consumption order; `PlayerAnimatorDriver.cs` crossfade on Locomotion->Light1.
Smallest effective fix:
 1. In `PlayerPrefabGenerator`, instantiate the active `WeaponDefinition`'s FBX under the `Weapon_R` transform of the `sk_unfinished` instance with identity local transform (the clips.json rule), swap on weapon change; add an EditMode test that the prefab contains a renderer whose mesh guid is the equipped weapon's; re-capture and look at one contact frame from the gameplay camera before any PASS.
 2. Diff the imported `unfinished_idle_loop` hips/spine curves against the Blender action; fix the export (axis/roll) or the pose channel, then capture 120 idle ticks from the side camera and require the head stays within +-10 cm of its rest height.
 3. Keep a persistent broken-state presentation on the effigy for the whole Riposte window (ring or ticks driven by `BreakLocked`, plus a tilt/settle pose), ending on Recover. No extra particles.
 4. Replace `simContact` with the render-socket probe (project `wpn_base/mid/tip` into the gameplay camera and test against the target silhouette) and make the analyzer refuse PASS when `contactMethod == simContact`; apply the row flip only on the RenderTexture path (or per source) in `FrameDumper`.
 5. Consume buffered presses in the same tick the combo window opens (check the buffer after the window-open edge, not before), and crossfade 2-3 frames from idle into Light1/HeavyWindup.
Pass/fail: FAIL — mean 5.3 (< 8.8); 11 scored categories below 8.0; input response 8.0 (< 8.8), visible hit accuracy 1.5, animation 5.0 (< 8.8); weapon identity 4.0 (< 8.7); two P0s open; visible-contact evidence is not a measurement.
```

## Scenario: player-maul-full-kit (seed 1)

```
Build/hash: Development fd1030c (dirty) exe sha256 c8b0d73dc40e (stub). Capture: QACapture f1fe8cc maul t01 (1323 ticks, 1358 frames, exit 0).
Scenario: player-maul-full-kit, seed 1, CaptureStage, effigy frozen. 8 hits: L1 x3 (0/0 on leg), L2 x2 (36/55.44), heavy (0/0), charged (0/0), Funeral Drop (104/237.6). Standalone dodge at tick 613 was dropped (pressed 12 ticks before the charged recovery ended at 625; buffer is 10 ticks), so only one dodge (676) exists.
Scores:
 1. neutral input response = 8.0   (press tick == state tick; combo press at 143 fired exactly at window open 151 (comboStart 0.47 s), 229 -> 237 exact; but the dodge press at 613 vanished inside the charged recovery (spec-compliant 0.16 s buffer, still a feel risk); pop from idle at f59)
 2. movement weight = 6.0          (one dodge: 3.15 m (0.94x) slide with lean, no dust; Funeral Drop leap 0.65 s with a floor arc cue reads well (f972-986); no locomotion captured)
 3. independent aim = N/A (never exercised)
 4. free camera framing = 7.0      (as vigil)
 5. hard-lock framing = N/A (no observable response to the lock presses)
 6. arena-edge camera = N/A (not exercised)
 7. weapon silhouette = 1.5        (no Grave Maul mesh anywhere in 1358 frames; the raised "maul" I first read at f366 is the character's own wrapped forearms; turntable `cap_grave_maul_sheet.png` is a good 9 that the player never sees)
 8. weapon identity = 2.5          (the maul's whole identity is weight and Break; in this kit Low Toll x3, Burial Stroke and Deadfall register 0 damage / 0 Break with full hit feedback, the stamina economy drains to 2.5 by tick 413, and nothing is visibly a hammer; only Back Bell (36/55.44) and Funeral Drop (104/237.6, 1.32x Break) behave)
 9. animation anticipation = 4.5   (heavy: 34-tick windup f366 shows raised arms, then a pose snap at f367->f368 (HeavyWindup->HeavyActive) into a 12-frame static hold until the flash at f380 — no swing is ever seen; L1 f66-81 similar)
10. hand/foot contact = 3.5        (empty hands; the Funeral Drop lands with hands at the chest and nothing striking the effigy, f988)
11. visible hit accuracy = 1.0     (0 of 8 hits show a weapon; 5 of 8 hits are haft contacts that do nothing yet flash/clang/hit-stop)
12. impact weight = 3.0            (hit-stop 3/6/7/9 frames; contact flash 4 squares; camera <= 2 px; the heaviest weapon in the game produces nothing on screen at Burial Stroke or Deadfall and no damage number/bar movement either)
13. stamina clarity = 6.5          (bar correct at 2.5 stamina: an ~8 px green sliver, f433 `sheets\maul_hud_f433.png`; no exhaustion cue; heavy accepted at 8.5 and 2.5 stamina per the Souls rule)
14. guard reliability = N/A (no incoming attack)
15. perfect-guard clarity = N/A (never exercised)
16. dodge reliability = 6.5        (one dodge, timing/distance per BALANCE; the standalone dodge press was lost inside the charged recovery — see note)
17. Break satisfaction = N/A (no Break reached in this kit: 110.88 then recovered, 237.6 after the Drop < 255; the on-effigy cue defect is scored in the vigil block)
18. Toll usefulness = N/A (Toll 0 all run)
19-24. boss categories = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0        (as vigil)
26. player visual quality = 5.0    (idle sway f20-55 `sheets\maul_idle_gameplay_f20-55.png`)
27. boss visual quality = N/A
28. materials/lighting = 6.0
29. VFX restraint = 6.5            (restrained, but ContactLight fires at ticks 82/145/230/366/526 for contacts that do nothing — the VFX lies)
30. audio information = 5.0        (ledger: `impact.stone` at 82/145/230 and `impact.iron` at 366/526 for 0-damage contacts — the audio confirms hits that did not happen; swing cue double-fires; heavy contact plays swing_light at 366)
31. music identity = N/A
32. UI hierarchy = 5.0             (as vigil; at f433 the effigy bar's 92.8% end lands at 1345 px on the shared row)
33. accessibility = N/A
34. retry flow = N/A
35. performance = 9.0              (as vigil)
36. originality = 7.0
37. desire to retry = 2.5
38. finished-demo impression = 2.0
 Overall mean over 21 scored categories = 5.0
Five highest-impact defects:
 1. [P0] Low Toll, Burial Stroke and Deadfall resolve on the haft band (scale 0) and consume the instance: 0 damage, 0 Break, full feedback (5 of 8 hits).
 2. [P0] No Grave Maul mesh exists on the player (shared with all kits).
 3. [P1] Heavy/charged animation shows no swing: windup pose snaps to a static hold 12 frames before the contact tick.
 4. [P1] Idle sway (shared).
 5. [P2] Audio/VFX/hit-stop fire on zero-damage contacts; analyzer has no zero-damage flag, so this shipped as PASS.
Evidence screenshot/timecode:
 1. `player-maul-full-kit_t01.analysis.report.md` hit rows 82/145/230 (leg 0/0), 366/526 (body 0/0); ledger activeHitboxes at tick 79 = one capsule r0.06 (the haft link); `HitDetection.cs` lines 221-255; `attacks.json` maul.light1/heavy `bands.haft = 0`; `attacks.json` weapons.maul.chain order [Haft, Head]. Frames: gameplay f81 (t1.35 s) `sheets\maul_L1_gameplay_f66-85.png`; f380 (t6.33 s) `sheets\maul_H_gameplay_f366-385.png`; hitbox f378-383 `sheets\maul_H_hitbox_f372-383.png` (thin haft capsule touching the body, flash at its midpoint).
 2. side (vflip) f380 `sheets\side_maul_f380.png`; front34 f366/373/380 `sheets\maul_front34_f366-380.png`; root f366-380 `sheets\maul_root_f366-380.png`; `sheets\front34_idle_three_weapons_f12.png`.
 3. gameplay zoom f366-380 step 2 `sheets\maul_H_zoom_f366-380.png` (ticks 353-366).
 4. `sheets\maul_idle_gameplay_f20-55.png`; side f30 `sheets\side_maul_f30.png` (body bent ~45 deg forward at rest).
 5. cue ledger: (82 impact.stone, swing_light, VFX ContactLight) ... (366 impact.iron, swing_light, ContactLight), hitStop ticksRemaining 4/6/7 at those ticks; `contact_analyzer.py` KNOWN_FLAGS has no zero-damage rule.
Why the player notices:
 1. The hammer's opener and both heavies do nothing three times in a row while the dummy flashes and clangs; the player will assume the game is broken or that the maul is a trap weapon.
 2. There is no hammer to see, so weight, arc and timing cannot be read.
 3. The most committed attack in the kit has no visible commitment; the arms go up, snap, and freeze.
 4. Every rest moment collapses the silhouette.
 5. The feedback channel confirms a hit that did not happen; trust in the feedback is gone after one occurrence.
Likely system/files:
 1. `Assets/Bellwrought/Scripts/Combat/HitDetection.cs` (link loop, first overlap wins), `Assets/Bellwrought/Scripts/Combat/CombatResolver.cs` RawDamage/RawBreak (band scale 0 still lands), `Assets/Bellwrought/Data/Weapons/attacks.json` maul bands + chain, `Tools/analyze/contact_analyzer.py`.
 2. as vigil defect 1.
 3. `PlayerAnimatorDriver.cs` state->clip binding for HeavyWindup/HeavyActive (clip `unfinished_maul_heavy` contactTick 44-55 vs states switching at tick 34 of the attack), `clips.json` maul.heavy.
 4. as vigil defect 2.
 5. `CombatResolver.cs` HitLanded/RequestHitStop path when healthApplied == 0 && breakApplied == 0; `CombatAudioBinder.OnContact`; `contact_analyzer.py`.
Smallest effective fix:
 1. In `HitDetection`, evaluate every chain link (and substep) for the tick, then resolve the overlap with the highest `ContactBands` damage scale (tie: earliest u); a zero-scale band may only win when no other link overlaps. Add `ZERO_DAMAGE_CONTACT` to the analyzer flags (hit with healthDamage == 0 && breakDamage == 0 and not guarded/dodged) so the maul kit fails until fixed. Re-run the maul kit; expect 31/35 x1.32, 70/96 x1.32, 96-118/135-170 x1.32 rows.
 2. as vigil.
 3. Drive HeavyActive from the clip's authored contact ticks (clips.json contactTick 44-55) instead of switching state animation at 0.57 s; verify with side-camera frames that the arms travel between tick 44 and 55.
 4. as vigil.
 5. Do not publish HitLanded feedback (hit-stop, impulse, contact VFX, impact cue) when both applied values are 0; publish a distinct "glance" event if the design wants a haft-tap.
Pass/fail: FAIL — mean 5.0; weapon identity 2.5 (< 8.7); visible hit accuracy 1.0; two P0s.
```

## Scenario: player-glaive-full-kit (seed 1)

```
Build/hash: Development fd1030c (dirty) exe sha256 c8b0d73dc40e (stub). Capture: QACapture f1fe8cc glaive t01 (1323 ticks, 1353 frames, exit 0).
Scenario: player-glaive-full-kit, seed 1, CaptureStage, effigy frozen. 8 hits: L1 x3 (16/10.8 = shaft band 0.8), L2 x2 (19.2/13.68), L3 (24.8/20.88), heavy (36.8/34.56), Funeral Pin (45.1/59.22 = shaft band 0.55/0.7 at full charge). Reaping Passage part 1 whiffs 7 m from the effigy (no parts 2-3). Break never reached (174.42).
Scores:
 1. neutral input response = 7.5   (press tick == state tick; L1 hit at +12 ticks = first active tick; but combo presses resolve 3 ticks late: press 143 inside the open window (opens 142 = 209... i.e. 123+19) -> Light2 at 146; 229 -> 232 (window 228); 251 -> 257 (window 254/255); pop from idle at f59)
 2. movement weight = 6.0          (dodge 3.52 m (1.05x) slide; Harvest Line step-in; no locomotion)
 3. independent aim = N/A
 4. free camera framing = 7.0      (`sheets\glaive_framing_f769-1189.png`: both actors framed at 7.3 m; name label over the effigy crown)
 5. hard-lock framing = N/A
 6. arena-edge camera = N/A
 7. weapon silhouette = 1.5        (no Thorn Glaive mesh in 1353 frames — a 2.25 m pole would be unmissable from the side camera at f71 and is absent; turntable `cap_thorn_glaive_sheet.png` is good)
 8. weapon identity = 3.5          (the glaive's promise is reach and the blade band; in this kit every light/heavy lands on the shaft band (0.8) and the Pin on the shaft (0.55) because the script never spaces beyond 1.7 m; the 12-tick Thorn Prick is the crispest input->hit in the game (good), but nothing on screen is a pole-arm)
 9. animation anticipation = 5.0   (L1: pose pops at f59 to a pulled-back stance, 11-frame hold, then arms thrust forward at f70-71 — readable as a thrust even empty-handed; the pole is absent so the thrust reads as a punch)
10. hand/foot contact = 4.0        (empty hands; both fists extend forward at the hit, side f71)
11. visible hit accuracy = 1.5     (0 of 8 hits show a weapon; hitbox f71-75 shows the three red shaft/blade capsules entering the effigy while the mesh shows two bare fists)
12. impact weight = 4.0            (hit-stop 3/6/7; flash 4 squares; camera <= 2 px; no reaction on the effigy)
13. stamina clarity = 6.5
14. guard reliability = N/A
15. perfect-guard clarity = N/A
16. dodge reliability = 7.0        (two dodges, i-frame flags at +17/+14 ticks, DodgeAttack at +29; Passing Thorn direction = travel per data; untested vs a hit)
17. Break satisfaction = N/A (no Break in this kit)
18. Toll usefulness = N/A (Toll 0)
19-24. boss categories = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0
26. player visual quality = 5.0    (idle sway across a full loop: `sheets\glaive_idleloop_f0-121.png`)
27. boss visual quality = N/A
28. materials/lighting = 6.0
29. VFX restraint = 7.0
30. audio information = 6.0        (swing cue double-fire; heavy contact at 355 plays swing_light)
31. music identity = N/A
32. UI hierarchy = 5.0
33. accessibility = N/A
34. retry flow = N/A
35. performance = 9.0
36. originality = 7.0
37. desire to retry = 3.0
38. finished-demo impression = 2.5
 Overall mean over 21 scored categories = 5.2
Five highest-impact defects:
 1. [P0] No Thorn Glaive mesh on the player (shared).
 2. [P1] Idle sway (shared).
 3. [P2] Combo presses resolve 3 ticks after the earliest legal tick (worse than vigil's 2).
 4. [P2] Kit evidence never demonstrates the blade band or the reach identity; Reaping Passage parts 2-3, Backhook and the Art all execute out of range (F1-11 confirmed), so the glaive's identity is unverifiable from these captures.
 5. [P1, shared] simContact analyzer + inverted review cameras passed this kit.
Evidence screenshot/timecode:
 1. side (vflip) f71 (t1.18 s, tick 72) `sheets\side_glaive_f71.png`; gameplay f58-77 `sheets\glaive_L1_gameplay_f58-77.png`; zoom f67-74 `sheets\glaive_L1_zoom_f67-74.png`; hitbox f64-75 `sheets\glaive_L1_hitbox_f64-75.png`; guid search (d15edb8a unreferenced).
 2. `sheets\glaive_idleloop_f0-121.png` (f44, f55 nearly prone).
 3. ledger transitions Light1 123 -> Light2 146 (press 143; comboStart 0.31 s = 18.6 ticks); 209/229/232; 232/251/257 (comboStart 0.37 s = 22.2 ticks).
 4. hit rows 72/135/163/221/249/278/355/505 all 0.8x or 0.55x band values; player z = 0 -> 0.72 m vs effigy at 1.7 m; states ArtGlaivePart1 921 -> ArtGlaiveRecover 947 with no hit; Utility 858 with no hit.
 5. as vigil defect 4.
Why the player notices:
 1. A pole-arm character with no pole.
 2. Every rest collapses the silhouette.
 3. The fastest weapon feels sticky exactly where it should feel crisp.
 4. Not directly (scenario gap), but every identity claim about the glaive is currently unsupported.
 5. Indirect: green stamps on unverified claims.
Likely system/files:
 1. as vigil defect 1.
 2. as vigil defect 2.
 3. `InputBuffer.cs` / `PlayerStateMachine.cs` (combo consumption order), `AttackTicks` rounding of comboStart.
 4. `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs` `ScriptedInputSource.FullKit` (no approach/re-centre rows; F1-11), `ScenarioCatalog.cs`.
 5. as vigil defect 4.
Smallest effective fix:
 1. as vigil.
 2. as vigil.
 3. as vigil defect 5 (consume the buffer on the window-open tick).
 4. Add approach rows before each cluster (F1-11) and a spacing pass at 2.0-2.3 m so at least one Thorn Prick and one Funeral Pin land on the blade band (expect 20/15 x0.9 and 82/94 x0.9 rows).
 5. as vigil.
Pass/fail: FAIL — mean 5.2; weapon identity 3.5 (< 8.7); visible hit accuracy 1.5; input response 7.5 (< 8.8); P0 open.
```

## Combined block — Fencepost 1 Combat Laboratory

```
Build/hash: Development fd1030c (dirty) exe sha256 c8b0d73dc40e... (Unity launcher stub — identical hash for Development and QACapture; not a build identity). Captures reviewed: QACapture f1fe8cc vigil t01/t02, maul t01, glaive t01; QACapture fd1030c vigil t01. Tests: EditMode 220/220 (20260905-162324), PlayMode 70/71 + 1 ignored (20260905-162352). Perf: PERFORMANCE.md soak (aa04f26).
Scenario: all three player-*-full-kit runs (seed 1, CaptureStage, effigy frozen, scripted input) + art previews on Q:.
Scores (combined; per-weapon identity listed):
 1. neutral input response = 8.0
 2. movement weight = 6.0
 3. independent aim = N/A (never exercised; needs live session)
 4. free camera framing = 7.0
 5. hard-lock framing = N/A (lock presses produced no observable response; suspected defect)
 6. arena-edge camera = N/A (not exercised)
 7. weapon silhouette = 2.0
 8. weapon identity = Vigil 4.0 / Maul 2.5 / Glaive 3.5 (combined 3.5)
 9. animation anticipation = 5.0
10. hand/foot contact = 4.0
11. visible hit accuracy = 1.5
12. impact weight = 4.0
13. stamina clarity = 6.5
14. guard reliability = N/A (no incoming attack in any capture)
15. perfect-guard clarity = N/A (never exercised)
16. dodge reliability = 7.0
17. Break satisfaction = 4.5
18. Toll usefulness = N/A (Toll 0 in every run; suspected defect)
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0
26. player visual quality = 5.0
27. boss visual quality = N/A (not in scope at Fencepost 1)
28. materials/lighting = 6.0
29. VFX restraint = 7.0
30. audio information = 6.0
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 5.0
33. accessibility = N/A (not exercised; needs live session)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 9.0
36. originality = 7.0
37. desire to retry = 3.0
38. finished-demo impression = 2.5
 Overall mean over 22 scored categories = 5.3
Five highest-impact defects (ranked by player harm):
 1. [P0] No weapon mesh is instantiated for any weapon; every attack in all three kits is empty-handed; hit sparks appear on the effigy with nothing touching it. (Cats 7, 8, 9, 10, 11, 12.)
 2. [P0] Grave Maul: Low Toll x3, Burial Stroke and Deadfall resolve on the zero-scale haft band and consume the instance — 0 damage / 0 Break with full hit-stop, impact audio, contact VFX and camera impulse. (Cats 8, 11, 12, 29, 30.)
 3. [P1] Idle loop sways the whole body ~60 deg toward the floor over each 2 s cycle, all weapons; attacks pop out of it with no blend. (Cats 1, 2, 9, 26.)
 4. [P1] The contact gate is not a measurement: `visibleContact` is `simContact`, the side/front34 (and by inference root/hitbox) review cameras are inverted, and the analyzer has no zero-damage flag — so a build with no weapons and a hammer that does nothing passed with "0 flags, contactPass true". (Cats 11, 38.)
 5. [P1] Break riposte window (2.4 s) has no on-effigy cue — the ring fades at the tick the window opens and the effigy never shows a broken pose; plus (P2) buffered combo presses land 2-3 ticks late, player/effigy health share one undivided bar row, swing cue re-fires at contact, Toll never gains, lock-on shows nothing, dodge dust never fires. (Cats 1, 13, 17, 30, 32.)
Evidence screenshot/timecode: see the per-scenario blocks; the decisive frames are `sheets\vigil_front34_f66-74.png` (2026-09-05_f1fe8cc vigil t01, front34 vflip, ticks 67/71/75, t1.10-1.23 s), `sheets\side_vigil_f74.png`, `sheets\side_glaive_f71.png`, `sheets\side_maul_f380.png`, `sheets\front34_idle_three_weapons_f12.png`, `sheets\maul_H_hitbox_f372-383.png`, `sheets\glaive_idleloop_f0-121.png`, `sheets\vigil_breakring_f556-600.png`, `sheets\vigil_hud_f536.png`; plus the guid search over `Assets/Bellwrought` (weapon FBX guids cb77edaa / 8b628adb / d15edb8a referenced by nothing) and `TheUnfinished.prefab` (only e43ce4f9 = sk_unfinished).
Why the player notices: the first thing anyone sees in the Lab is a knight who bows to the floor, then punches the air while a dummy sparks; with the hammer, three of the first four blows do nothing. Nothing on screen teaches timing, reach or weight, which is the entire point of the Combat Laboratory.
Likely system/files: `Scripts/Player/Editor/PlayerPrefabGenerator.cs`, `Scripts/Player/PlayerAnimatorDriver.cs`, `Art/Generated/Player/clips.json` (attach), `Art/Generated/Weapons/*/sk_*.fbx`; `Scripts/Combat/HitDetection.cs` (221-255), `Data/Weapons/attacks.json` (maul bands/chain), `Scripts/Combat/CombatResolver.cs` (feedback on 0/0); `Tools/blender/player/unfinished_anim.py` + export pipeline (idle); `Scripts/Capture/AnalysisWriter.cs`, `Scripts/Capture/FrameDumper.cs`, `Tools/analyze/contact_analyzer.py`; `Art/VFX/Prefabs/vfx_BreakBurst.prefab` + effigy presentation; `Scripts/Player/InputBuffer.cs`; HUD prefab layout.
Smallest effective fix: (1) attach the equipped weapon FBX under `Weapon_R` with identity local transform and test for it; (2) best-band contact selection in `HitDetection` + `ZERO_DAMAGE_CONTACT` analyzer flag + no feedback on 0/0; (3) fix the idle hips/spine export and add a 2-3 frame blend into attacks; (4) render-socket contact probe, refuse PASS on `simContact`, per-source row flip in `FrameDumper`; (5) persistent Break-window presentation on the effigy; same-tick buffer consumption; separate the two health bars. Then re-run all three kits with approach rows (F1-11) and one scenario in which the effigy actually swings, and re-score.
Pass/fail: FAIL against 28.2 — mean 5.3 (< 8.8); 12 scored categories below 8.0; input response 8.0, visible hit accuracy 1.5, animation 5.0 (all < 8.8); weapon identity Vigil 4.0 / Maul 2.5 / Glaive 3.5 (all < 8.7); two P0 and three P1 defects open; the "no staged capture as sole proof" gate is also in question because the sole contact proof is a simulation echo. Not re-scorable until the weapons render and the maul lands.
```

## Things I did not verify (stated per studio rule)

- Anything requiring a human at the keyboard/pad: aim, lock-on framing, arena edges, accessibility toggles, the F1 overlay and F8 Frame Lab, controller parity. The Development build boots to an empty title state, and I did not drive a live session.
- Guard, perfect guard and dodge against a real incoming attack: no capture contains one (effigy frozen). The state timings I cite are from the analysis ledger, not from a hit exchange.
- The mix/loudness of the audio: captures have no audio stream; audio statements come from the cue ledger only.
- Performance on fd1030c Development: PERFORMANCE.md is a QACapture aa04f26 run; I did not re-measure.
- The exact cause of the idle sway and of the 2-3 tick combo lag: the symptoms are measured; the file attributions are my best reading of the code, not a debugged root cause.
- I did not run the QACapture player myself; the existing five-camera captures (plus my own frame extraction) were sufficient to establish every defect above.
