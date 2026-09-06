# B4 — Player and Weapon Blender Artist, fix wave 2 (critic cycle 1) report

Agent: B4. Dates: 2026-09-05 (measurement) / 2026-09-06 (fixes). Repo: `C:\PFS\projects\bellwrought`.
Written incrementally (WAVE_B_RULES §5). Scope: CRITIC_CYCLES Cycle 1 defects 5 (P1 idle sway / attack pop —
art half) and 9 (P2 weapon read, mantle slab — art half).

```
Result: COMPLETE

Work completed:
- Defect 5, sway: NOT AN ART DEFECT. The ~60 deg "idle sway" the critics filmed is `unfinished_death`
  playing as the animator's default state (a `PlayerPrefabGenerator.BuildController` bug, routed to B2).
  Measured in both the .blend and the re-imported FBX: `unfinished_vigil_idle_loop` spine tilt varies
  1.39 deg (3.82-5.21) and the pelvis 8 mm over the whole 121-frame loop; `unfinished_death` from the same
  FBX goes 0.25 deg @f21 -> 29.7 @f41 -> 70.0 @f61 -> 111.7 @f121 with root z -0.30 at the kneel and -0.88
  prone. The idle clips are fine and were not changed.
- Defect 5, attack entry poses: FIXED and verified on the exported FBX. Every attack the player triggers
  from idle/locomotion now opens within 0.36 deg of the idle pose (25 clips: light_01/02/03, heavy,
  utility, dodge_attack, guard_enter, guard_counter x 3 weapons). Three two-handed Vigil clips used to snap
  the left hand onto the hilt 47.83 deg away at tick 0; the second hand now travels onto the grip across
  the wind-up. The free left-hand IK target is also parked on the real grip bone (SECOND_GRIP metres) instead
  of a flat 0.35 m, so no constraint switch moves the hand any more.
- Defect 9, weapon read: each weapon now owns a value band, measured from the gameplay camera (yaw 45,
  pitch 52, fov 28, 128 px/m = the D-016 mid-camera density at 1080p). Vigil = dark blade + a 0.045 m bright
  edge land (weapon p10 0.063-0.129, p90 0.381-0.754). Grave Maul = mid-value tapered wedge head, 0.31 m
  blunt block tapering to a 0.11 m peen across 0.44 m (a 0.20 m silhouette step, D-016 minimum 0.12 m),
  median 0.171-0.287. Thorn Glaive = dark shaft + pale crescent, inverted from the Vigil (p10 0.034-0.068,
  p90 up to 1.000). All three sit clear of the pale bone/cloth (0.68-0.92) and the dark iron limbs
  (0.081-0.112). Weapon iron dropped from metallic 0.75 to 0.25 so the painted bands actually carry.
- Defect 9, mantle: no longer a rigid pale slab. Value: its own mid-value atlas cell (albedo Y ~0.10) with a
  dark collar line at the shoulder and a dark stitch + pale hem band at the bottom, so it stops sharing the
  bone mask's value - rendered median fell from 0.088-0.982 to 0.086-0.370 (bone 0.747-0.825). Shape: a
  0.035 m outward fold in the section plus two ragged hem tails. Motion: the mantle bake now drives a
  spring-damper follower from the anchor's world velocity including the gait bob, so locomotion has real
  secondary motion instead of a saturated constant streaming angle - run_loop hem travel 0.343 -> 0.606 m
  with the Mantle_01 range going 6.4 -> 35.5 deg, walk_n 7.4 -> 20.5 deg, idle unchanged at 8.5 deg.
- clips.json is byte-identical (sha256 2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089):
  no clip name, tick length or metadata moved, so B2's data is untouched.
- `Tools/blender/render_weapon_read.py` (new): the gameplay-angle read sheet + value probe used above. Two
  bugs in the inherited draft fixed (the ID pass lost every polygon's material assignment to
  `materials.clear()`, so the whole body fell into the "iron" bucket and bone/cloth measured 0 px) and its
  Pyright unused-locals cleaned (0 unused-variable diagnostics; only the unavoidable unresolved-`bpy` errors
  every pipeline script has).

Files changed:
- Tools/blender/render_weapon_read.py                      new
- Tools/blender/bw_pipeline/bw_mesh.py                     modified  (strip(profile=...) optional section)
- Tools/blender/player/unfinished_body.py                  modified  (mantle cell, fold, hem tails, bands)
- Tools/blender/player/unfinished_anim.py                  modified  (mantle follower, grip park, entry pose)
- Tools/blender/weapons/build_weapons.py                   modified  (three weapon value bands, maul wedge)
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx                  regenerated
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx.export.json      regenerated
- Assets/Bellwrought/Art/Generated/Player/unfinished/t_unfinished_bc.png                regenerated
- Assets/Bellwrought/Art/Generated/Player/clips.json                                    regenerated (byte-identical)
- Assets/Bellwrought/Art/Generated/Weapons/vigil_blade/{sk_vigil_blade.fbx,.export.json,t_vigil_blade_bc.png}   regenerated
- Assets/Bellwrought/Art/Generated/Weapons/grave_maul/{sk_grave_maul.fbx,.export.json,t_grave_maul_bc.png}      regenerated
- Assets/Bellwrought/Art/Generated/Weapons/thorn_glaive/{sk_thorn_glaive.fbx,.export.json,t_thorn_glaive_bc.png} regenerated
- Docs/ASSET_MANIFEST.json                                 regenerated by Tools\rebuild_art.ps1 (tool-owned)
- Docs/WaveB/B4_fixwave2_report.md                         this file
- Logs/rebuild_art_20260906-*.{log,json,txt}, Logs/validate_art_20260906-*/            tool logs
- Q:\PFS-Media\source\characters\bellwrought_unfinished\bellwrought_unfinished.blend    regenerated
- Q:\PFS-Media\source\weapons\bellwrought_{vigil_blade,grave_maul,thorn_glaive}\*.blend regenerated
- Q:\PFS-Media\artifacts\BELLW\previews\{unfinished,vigil_blade,grave_maul,thorn_glaive}\  regenerated
- Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\                                   new (evidence)
No `.meta` file was touched; no C#, scene, prefab or Docs file other than the manifest (tool-written) and
this report.

Commands run:
- `$B = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"` (from Tools\local.config.json);
  `$S` = the session scratchpad. Every Blender call is `--background --factory-startup`.
1. `$B --background --factory-startup <unfinished.blend> --python Tools\blender\render_weapon_read.py -- --out Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2 --weapons-dir Q:\PFS-Media\source\weapons --tag before --size 512 --field 4.0` — exit 0 (before sheet + probe)
2. `$B ... <unfinished.blend> --python $S\measure_mantle.py -- --json $S\mantle_before.json` — exit 0 (mantle + .blend-side entry poses)
3. `$B ... --python Tools\blender\weapons\build_weapons.py -- --out Q:\PFS-Media\source\weapons --version 0.1.0` — exit 0 (x3 tuning rounds)
4. `$B ... --python Tools\blender\player\build_unfinished.py -- --out Q:\PFS-Media\source\characters --version 0.1.0 --report $S\unfinished_build_*.json` — exit 0 (x4; 48-62 s each)
5. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\rebuild_art.ps1` — exit 0 (x3; 4/4 OK each)
6. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\validate_art.ps1 -Strict` — exit 0 (x2; 16 validators OK, 0 warnings)
7. `$B ... --python $S\fbx_curves.py -- --fbx Assets\...\Player\unfinished\sk_unfinished.fbx --json $S\fbx_{pregrip,final}.json` — exit 0 (entry poses + mantle read off the exported FBX's F-curves)
8. `$B ... <unfinished.blend> --python Tools\blender\render_weapon_read.py -- ... --tag after ...` — exit 0 (after sheet + probe)
9. `$B ... <unfinished.blend> --python Tools\blender\render_previews.py -- --out Q:\...\fixwave2\loco --attach-weapons Q:\PFS-Media\source\weapons --default-weapon vigil --clips run_loop,walk_n_loop,idle_loop,vigil_light_01 --strip-views gameplay --strip-size 320 --no-views` — exit 0
10. `python -m py_compile Tools\blender\{render_weapon_read,bw_pipeline\bw_mesh,player\unfinished_anim,player\unfinished_body,weapons\build_weapons}.py` — OK
11. `pyright --outputjson <each edited file>` — 0 unused-variable diagnostics; error counts same or lower than HEAD
    (unfinished_anim 28->27, unfinished_body 4->1, build_weapons 4->2, bw_mesh 8->8, render_weapon_read 2 new-file)

Evidence:
- `Logs\validate_art_20260906-023558.log` + `Logs\validate_art_20260906-023558\validation.json`
  (`strict true, sources 4, errors 0, warnings 0`; the earlier run at `-022936` is identical) — 16/16
  `OK`, `PASS exit 0 art validated: 4 source(s), 0 warning(s)` under `-Strict`. Proves scene/rig/action/export
  validators and the stale-export hash gate are green on the shipped sources.
- `Logs\rebuild_art_20260906-022846.log` (+ `_20260906-022846.json`) — `OK characters/unfinished`,
  `OK weapons/grave_maul`, `OK weapons/thorn_glaive`, `OK weapons/vigil_blade`, `PASS exit 0`,
  `source validation passed (11/12 checks)` per subject, `root motion stripped on 40/94 action(s)`,
  `clips.json 94 clip(s)`. Proves the four FBX, textures, sidecars and previews were all regenerated.
- `Assets\Bellwrought\Art\Generated\Player\clips.json` sha256
  `2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089` — identical before and after every
  rebuild. Proves B2's clip names and tick lengths did not move.
- BEFORE sheet (gameplay camera, 52 deg pitch, 3x6 tiles = 3 weapons x {idle f0, light_01 wind-up, light_01
  contact, heavy wind-up, heavy contact, run T/4}):
  `Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\cap_unfinished_weaponread_before.png`
  (+ `_before_id.png` ID pass, `weaponread_before.json` numbers, per-tile PNGs under `_frames\`).
- AFTER sheet, same 18 beats: `...\fixwave2\cap_unfinished_weaponread_after.png` (+ `_after_id.png`,
  `weaponread_after.json`). `cap_unfinished_weaponread_after1*.png` is the intermediate tuning pass (weapon
  values landed too bright) kept for the record.
- Locomotion strips from the gameplay camera, 7 beats each:
  `...\fixwave2\loco\cap_unfinished_clip_{run_loop,walk_n_loop,idle_loop,vigil_light_01}.png` and
  `cap_unfinished_clips_index.png`. Proves the mantle now swings across the gait and stays still at idle.
- Wrapper preview sheets refreshed on Q: `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\cap_<subject>_sheet.png`
  for unfinished, vigil_blade, grave_maul, thorn_glaive (5 views x 4 poses each).
- Measured linear luminance from the gameplay camera (mean over the 18 tiles' min-max, from the two
  `weaponread_*.json`):

  | group | before p10 / median / p90 | after p10 / median / p90 |
  |---|---|---|
  | vigil weapon  | 0.042-0.108 / 0.080-0.296 / 0.260-0.415 | 0.063-0.129 / 0.203-0.381 / 0.381-0.754 |
  | maul weapon   | 0.040-0.060 / 0.064-0.120 / 0.190-0.318 | 0.059-0.097 / 0.171-0.287 / 0.291-0.543 |
  | glaive weapon | 0.042-0.054 / 0.071-0.189 / 0.159-1.000 | 0.034-0.068 / 0.109-0.338 / 0.241-1.000 |
  | mantle        | — / 0.088-0.982 / 0.277-1.000           | — / 0.086-0.370 / 0.112-0.545 |
  | bone (mean)   | 0.750-0.826                             | 0.747-0.825 (unchanged) |
  | cloth (mean)  | 0.677-0.920                             | 0.679-0.920 (unchanged) |
  | iron (mean)   | 0.084-0.111                             | 0.081-0.112 (unchanged) |
  | floor (mean)  | 0.225-0.228                             | 0.226-0.229 (unchanged) |

  Before, all three weapons lived inside the dark-iron band (median 0.064-0.296 vs iron 0.084-0.111) and the
  mantle reached the bone band (median up to 0.982). After, each weapon has a distinct signature and the
  mantle sits between the two player bands.
- Entry poses measured on the EXPORTED FBX (`$S\fbx_pregrip.json` -> `$S\fbx_final.json`), reading each
  action's baked local bone F-curves — the same local TRS Unity cross-fades:

  | clip | f0 vs idle, before | after | worst step in first 12 frames |
  |---|---|---|---|
  | unfinished_vigil_heavy         | 47.83 deg (Hand_L) | 0.36 deg | 46.67 -> 20.73 deg |
  | unfinished_vigil_heavy_charged | 47.83 deg (Hand_L) | 0.36 deg | 150.91 (unchanged, see risk 2) |
  | unfinished_vigil_light_03      | 47.83 deg (Hand_L) | 0.36 deg | 169.65 (unchanged, see risk 2) |
  | all other idle-entered openers | 0.36 deg           | 0.36 deg | — |

  `idle-entered openers max f0 delta = 0.36 deg over 25 clips`. The residual 0.36 deg is one frame of the
  baked mantle secondary pass on Mantle_02, not a body pose.
- Mantle secondary motion, .blend-side world measurement of the Mantle_04 hem tip (`$S\mantle_before.json`
  -> `$S\mantle_after1.json`), tip travel over the clip / Mantle_01 angular range:

  | clip | before | after |
  |---|---|---|
  | idle_loop      | 0.138 m / 8.1 deg  | 0.145 m / 8.5 deg (deliberately unchanged) |
  | walk_n_loop    | 0.271 m / 7.4 deg  | 0.382 m / 20.5 deg |
  | walk_e_loop    | 0.336 m / 9.5 deg  | 0.439 m / 21.2 deg |
  | run_loop       | 0.343 m / 6.4 deg  | 0.606 m / 35.5 deg |
  | vigil_light_01 | 1.813 m / 48.0 deg | 1.730 m / 48.9 deg |
  | vigil_heavy    | 2.014 m / 88.0 deg | 2.158 m / 93.3 deg |

  And confirmed to survive the FBX round trip — per-link local rotation spread against frame 0 in
  `sk_unfinished.fbx`: idle_loop 3.54/1.05/0.78/0.57 deg, walk_n 14.27/7.79/4.40/4.71, run_loop
  34.14/12.69/15.90/15.42, vigil_light_01 48.24/41.22/33.80/27.72, dodge_fwd 80.56/41.77/34.26/28.09
  (Mantle_01..04). The falling magnitudes down the chain are the per-link lag.
- Mesh budget: body 1212 -> 1246 verts / 2200 -> 2248 tris, 48 -> 50 parts, still 4 materials and 9 atlas
  cells of 16. Weapons unchanged at 308/288/307 verts. Maul reach 1.575 m (was 1.578; contract 1.55) and its
  head no longer overhangs the Head capsule: lateral extent 0.60 -> 0.4547 m, |x| <= 0.227 vs the 0.22 m
  capsule radius.

Remaining risks:
1. Everything above is measured in Blender EEVEE previews with a neutral 3-point rig and a 0.12-linear
   preview floor, NOT in the Unity URP arena with the D-016 full-screen outline pass, its lights or its
   tonemapping. The value RATIOS (weapon vs bone vs iron vs floor) should transfer; the absolute luminances
   will not. Root should re-shoot the same 18 beats in-engine before Cycle 2 scoring.
2. NEW FINDING, not fixed (out of the brief's scope, needs a decision): the charged releases enter from the
   charge hold, not from idle, and they pop. `unfinished_{vigil,maul,glaive}_heavy_charged` start at the idle
   pose and then snap to the wound-up pose in ~4 frames (largest single-frame Hand_R step 150.91 / 170.06 /
   96.60 deg), while `*_charged_hold_loop` sits 208.96 / 185.40 / 76.53 deg from idle. The fix is cheap and I
   verified the pieces line up: `ATTACK_CHOREO["<w>.charged"]` uses exactly the archetype `charged_hold()`
   holds (`arch_overhead(deep=True)`, `arch_thrust()` for glaive), so keying frame 0 of a charged release at
   its own `arch["ant"]` beat instead of the stance would match the hold to within a ~0.05 m root offset. I
   did not do it because the brief says attack clips should open from the IDLE pose and this deliberately
   makes three of them open from the hold pose instead.
3. Large in-clip single-frame steps remain on Hand_R during the authored "snap" beats (vigil_light_03 169.65
   deg @f9, maul_light_03 135.07 @f25, maul_heavy 123.10 @f44, vigil_heavy 142.15 @f19). Since Hand_R carries
   the weapon socket these are one-frame weapon flips. They are inside the choreography, not the entry, and
   changing them means re-timing beats against ATTACK_CATALOG ticks — deliberately left for a later pass.
4. The mantle still reads as a stiff banner rather than cloth. Its 0.035 m fold and the two 0.06-0.07 m hem
   tails are below the 0.04 m D-016 detail floor at 128 px/m and do not register from the gameplay camera;
   only the value band and the gross swing do. A real improvement needs more segments across the width
   (currently one 6-point section), which is a bigger mesh/skinning change.
5. The maul's read collapses at the light-attack beats where the head is edge-on (median 0.171-0.175 vs
   0.287 broadside), and its brass bell fragments — the piece of identity that says "bound bell metal" — are
   invisible at gameplay scale. Same for the glaive blade edge-on (p90 0.241 at the light beats vs 1.000 at
   idle): the pale read only works when the flat faces the camera.
6. The vigil's bright edge land is 0.045 m — exactly at the D-016 floor. Held edge-on it collapses to a dark
   sliver with a 1-2 px highlight. It is the best of the three reads broadside and the weakest edge-on.
7. The critics' phrase "weapon and shoulder cloth share the bone value" is now false for the weapons, but
   the player's own cloth and bone families still measure identically (cloth 0.679-0.920 vs bone 0.747-0.825).
   The left mitt, shoulder wrap and bell mask remain one pale mass. Out of the stated scope; flagging it
   because Cycle 2 will likely still see it.
8. Weapon iron went metallic 0.75 -> 0.25 and brass 0.9 -> 0.6. That is a look-dev decision made on preview
   renders; if root's URP setup relies on metallic response for the arena's specular story, it should be
   re-judged in-engine.
9. `Docs/ASSET_MANIFEST.json` is under `Docs/`, which WAVE_B_RULES §1 marks read-only, but it is written by
   `Tools\rebuild_art.ps1` itself (`--manifest Docs\ASSET_MANIFEST.json`) on every export, as in Wave A. I did
   not hand-edit it.
10. `Tools/blender/bw_pipeline/bw_mesh.py` is a library module shared with B5 (SHARED_CONTRACTS §15 assigns
    `Tools/blender/**` to B4 "by agreement with B5"). The change is purely additive — `strip()` gained an
    optional `profile=` keyword; omitting it reproduces the old rectangular section exactly — so no B5 call
    site changes behaviour, but B5 should be told.

Shared-contract change requested:
1. `Docs/DECISIONS.md` D-016, value bands. Please add a third band so the weapon read is contractual rather
   than my judgement call. Exact text to append to the D-016 "Value bands" sentence:
   "…player pale masses Y 0.55–0.62, dark masses Y 0.01–0.09; **held weapons take the third band and must
   not sit inside either player band: a weapon reads either as a dark mass carrying a bright edge land of at
   least 0.04 m (Vigil, Glaive) or as one mid mass at Y 0.15–0.30 (Maul), measured as linear luminance from
   the gameplay camera at 127 px per m**; hostile cue core ≥ 0.75 / edge ≤ 0.02; …"
   Without this, "mid value" for the Grave Maul head technically falls outside every band D-016 names.
2. `Docs/CRITIC_CYCLES.md` Cycle 1, defect 5. Please reword so the rescore does not re-file the art:
   "**P1 — The animator's default state is `unfinished_death`, so the player collapses to prone over 2 s with
   no input (B2, `PlayerPrefabGenerator.BuildController`); attacks then pop out with no blend (B2 cross-fade).**
   The idle clips themselves are correct (B4 measured 1.39 deg of spine tilt and 8 mm of pelvis travel over the
   full 121-frame loop, in both the .blend and the exported FBX)."
```

---

## Status log
- Read: WAVE_B_RULES, CRITIC_CYCLES (Cycle 1), critic_1/2/3 (idle, sway, blade, cloth, mantle, value, silhouette,
  anticipation), D-016, A5 §2.1/§4.2, my B4 report, `Tools/blender/**`, B2's `PlayerAnimatorDriver.cs` and
  `PlayerPrefabGenerator.cs` (read-only), `sk_unfinished.fbx.meta` (read-only), critic frames c1 sheets, c2 zoom, c3 zoom.
- P1 measurement (scratch `measure_idle.py`, samples Head/Pelvis/Chest world positions per frame):
  - source `.blend`, `unfinished_vigil_idle_loop`: spine tilt 3.82–5.21 deg (delta 1.39), pelvis z delta 0.008 m, head z delta 0.009 m.
  - exported `sk_unfinished.fbx` re-imported into a fresh Blender session, same clip: identical numbers (tilt delta 1.39, pelvis 0.008 m).
    `unfinished_idle_loop` (shared idle): identical.
  - `unfinished_death` from the same FBX: tilt 0.25 deg @f21, 12.4 @f31, 29.7 @f41, 49.7 @f51, 70.0 @f61, 111.7 @f121; root z
    -0.30 @f31 (kneel, right foot stepped forward = the "lunge"), -0.88 @f121 (prone). This is the profile the critics filmed
    (upright f0–22, nearly prone f44–55, side f30 = kneeling lean).
  - Cause (outside B4's folders): `PlayerPrefabGenerator.BuildController` adds one state per imported clip in asset order
    (`unfinished_death` is first: clips sort alphabetically in the FBX and in clips.json) and only searches for the idle state
    when `sm.defaultState == null` — Unity's `AnimatorStateMachine.AddState` makes the first added state the default, so that
    branch never runs and the controller's default state is `unfinished_death`. `PlayerAnimatorDriver.OnLocomotion` returns
    early while `moving == _locomotionMoving` (both false at start) and `OnStateEntered(Locomotion)` only fires on a state
    change, so at rest the animator plays the death clip (2 s to prone) until the first attack; after the first attack ends
    the idle is cross-faded in (glaive sheet f88–121 is upright and still). **Routed to B2; not fixed here.**

### 2026-09-06 session (fixes)
- Verified the predecessor's on-disk edits, then completed them:
  - `bw_mesh.strip(profile=...)` — additive optional section, no behaviour change when omitted. Kept.
  - `unfinished_body` mantle fold + tails + `mantle` cell — kept; values retuned twice (albedo Y 0.18 -> 0.13 -> 0.10)
    against the measured render, and a dark collar band added at the shoulder.
  - `render_weapon_read.py` — kept; two real bugs fixed (`materials.clear()` resets every polygon's
    `material_index`, so the ID pass mis-bucketed the whole body into "iron" and reported bone/cloth as 0 px)
    and the Pyright unused locals removed.
- Weapon read, three iterations measured from the gameplay camera each time: pass 1 overshot (vigil median
  0.39-0.50 = a pale blade, maul p90 0.88 = inside the bone band), pass 2 landed the values in the table above.
- Attack entry poses: the .blend-side check was misleading — the arms and legs are IK-driven there, so
  `matrix_basis` on the deform bones is identity and every attack measured 0.00 deg. Reading the EXPORTED
  FBX's baked F-curves instead exposed the real 47.83 deg left-hand snap on the two-handed Vigil clips.
  Both measurement scripts (`fbx_curves.py`, `measure_mantle.py`) live in the session scratchpad, not the repo.
- `unfinished_vigil_art_deflect_cut` was briefly caught by the entry-pose change and got worse (its first-12
  step went 63.00 -> 99.57 deg) because it follows the two-handed Art stance, not idle. Exempted via
  `ENTERED_TWO_HANDED` and re-measured back to its original behaviour.


---

## Follow-up: charged release entry poses

Scope: risk 2 of the section above — the three charged releases were authored to open on the IDLE pose
while the player only ever reaches them from the charged HOLD loop. Root ruled that "attack openers start
from the idle pose" is really "each clip's opener matches the pose it is actually entered from", idle being
the entry for most attacks, and asked for the `ENTERED_TWO_HANDED` mechanism to be generalised rather than
duplicated. Nothing else from the risk list was touched.

```
Result: COMPLETE

Work completed:
- `ENTERED_TWO_HANDED` is generalised into `ENTRY_ARCHETYPE`, a map from attackId to the pose the clip is
  entered from, with `ENTRY_DEFAULT = "idle"` for everything it does not list. It currently names five
  clips: the two Vigil Art cuts as "two_handed" (unchanged behaviour) and the three charged releases as
  "charged_hold". `ENTERED_TWO_HANDED` survives as a derived frozenset so the reports that cite it stay
  true and it cannot drift from the map.
- `charged_hold_pose(weapon)` is the single definition of the charge stance's resting beat. `charged_hold`
  (the hold loop) and `attack_clip`'s frame 0 (the release) both read it, so the two cannot disagree again.
- The three charged releases now open on that pose. `unfinished_{vigil,maul,glaive}_heavy_charged` frame 0
  is within 0.69/0.69/0.75 deg and 0.0000 m of their `*_charged_hold_loop`, measured on the exported FBX.
  Before: 208.96/185.40/76.53 deg and 0.0640 m.
- The single-frame Hand_R step in the entry window is gone. Worst step over the first four frames went
  150.91 -> 5.35, 170.06 -> 3.54 and 96.60 -> 6.35 deg, and the bone carrying it changed from Hand_R (the
  weapon socket) to Mantle_01/02 (the baked cloth pass). Nothing but cloth moves in those four frames now.
- Two smaller mismatches had to be closed for that, both of which were making the hold and the release
  disagree about a pose they nominally share:
  * spine. `attack_clip.beat()` derives spine1/spine2 from the chest (chest*0.3, chest*0.25); `apply_pose`
    without them falls back to the STANCE's. The hold used the stance's, the release's wind-up beat used the
    derived ones, so the arms - IK-driven from root space - counter-rotated up to 18.71 deg in one frame
    correcting for the moved shoulder. The rule is now one function, `spine_from_chest()`, used by
    `beat()` and by `charged_hold_pose()`.
  * crouch. The hold sits 0.05 m lower than the stance. The release used to jump to stance height at its
    first beat and the world-planted feet absorbed it (23.03 deg at Shin_L). `root_at()` now eases that
    crouch out across the wind-up for charged-entry clips only.
- The hold's 0.04 m planar weight shift is dropped (root (0, 0.04, z-0.05) -> (0, 0, z-0.05)). It could not
  survive the cross-fade in either direction: the hold exports with rootMotionPolicy "none" and keeps any
  planar offset, the release exports with "xz" and has its Root planar zeroed whatever it was authored at,
  so the difference always landed as a 0.04 m Root step. Authoring the release's frame 0 at Y=0.04 to match
  the legs instead only moved the cost onto the movementCurve, which then no longer started at the origin.
  Removing the lean from the hold is what makes the rotation match, the translation match AND the movement
  curve all correct at once; the crouch, which is what reads as "charging", is untouched.
- The 25 (precisely: 27) idle-entered openers did not regress: max frame-0 delta 0.36 deg, identical to the
  committed build, on the same measurement. The two Vigil Art cuts are byte-for-byte unchanged too
  (86.47 deg vs the Art stance, first-12 step 63.00/20.03 - see risk 3).
- The baked mantle secondary motion is unchanged: FBX local-rotation spread per link still reads idle_loop
  3.54/1.05/0.78/0.57, walk_n 14.27/7.79/4.40/4.71, run_loop 34.14/12.69/15.90/15.42, vigil_light_01
  48.24/41.22/33.80/27.72, dodge_fwd 80.56/41.77/34.26/28.09 (Mantle_01..04) - the same numbers as the
  section above.
- clips.json is byte-identical, sha256 2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089,
  verified after every one of the five rebuilds. No clip name, tick length or metadata moved.

Files changed:
- Tools/blender/player/unfinished_anim.py                  modified  (ENTRY_ARCHETYPE, charged_hold_pose,
                                                                     spine_from_chest, root_at entry dip)
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx                  regenerated
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx.export.json      regenerated
- Assets/Bellwrought/Art/Generated/Player/unfinished/t_unfinished_bc.png                rewritten by the export
- Assets/Bellwrought/Art/Generated/Player/clips.json                                    regenerated (byte-identical)
- Assets/Bellwrought/Art/Generated/Weapons/{vigil_blade,grave_maul,thorn_glaive}/*      rewritten by the
  unfiltered rebuild from unchanged .blend sources (see risk 4)
- Docs/ASSET_MANIFEST.json                                 regenerated by Tools\rebuild_art.ps1 (tool-owned)
- Docs/WaveB/B4_fixwave2_report.md                         this section (appended; nothing above it edited)
- Logs/rebuild_art_20260906-0309*.{log,json,txt}, Logs/validate_art_20260906-031046.log,
  Logs/validate_art_20260906-031047/                       tool logs
- Q:\PFS-Media\source\characters\bellwrought_unfinished\bellwrought_unfinished.blend   regenerated
- Q:\PFS-Media\artifacts\BELLW\previews\{unfinished,vigil_blade,grave_maul,thorn_glaive}\  regenerated
- Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\charged\                            new (evidence)
No .meta file, C#, scene, prefab, clips.json byte or Docs file other than the tool-written manifest and
this appended section was touched. No git, no Unity.

Commands run:
  `$B = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"`; `$S` = the session scratchpad.
  Every Blender call is `--background --factory-startup`.
1. `$B ... --python $S\entry_check.py -- --fbx Assets\...\sk_unfinished.fbx --json $S\entry_before.json`
   — exit 0 (BEFORE, on the committed FBX)
2. `python $S\patch_charged_entry{,2,3,4}.py` — the four patch passes, each `occurrences=1` per hunk
3. `$B ... --python Tools\blender\player\build_unfinished.py -- --out Q:\PFS-Media\source\characters
   --version 0.1.0 --report $S\unfinished_build_*.json` — exit 0 (x5; 45-69 s each)
4. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\rebuild_art.ps1` — exit 0 (x4 unfiltered
   + x3 filtered `-Category characters -Subject unfinished` / `-Category weapons -Subject vigil_blade`)
5. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\validate_art.ps1 -Strict` — exit 0 (x4)
6. `$B ... --python $S\entry_check.py -- ... --json $S\entry_{after,after2,after3,final,ship}.json` — exit 0
7. `$B ... --python $S\charged_frames.py -- ... --n 14 --json $S\charged_frames_*.json` — exit 0
8. `$B ... --python $S\fbx_curves.py -- ... --json $S\fbx_followup.json` — exit 0 (mantle regression check)
9. `$B ... <unfinished.blend> --python Tools\blender\render_previews.py -- --out Q:\...\fixwave2\charged
   --attach-weapons Q:\PFS-Media\source\weapons --default-weapon vigil --clips <6 charged clips>
   --strip-views gameplay --strip-size 320 --no-views` — exit 0
10. `python -m py_compile Tools\blender\player\unfinished_anim.py` — OK (after every pass)
11. `pyright --outputjson Tools\blender\player\unfinished_anim.py` — 28 errors, 0 warnings, 0 unused
    variables; HEAD measures 28 as well. reportIndexIssue fell 13 -> 12 (spine_from_chest removed four
    index sites), reportArgumentType rose 9 -> 11 (the same `grip: str | None` false positive the file
    already carries). Every remaining diagnostic is the unresolved-`bpy`/dict-union class this pipeline
    has always had.

Evidence:
- `Logs\validate_art_20260906-031046.log` + `Logs\validate_art_20260906-031047\validation.json`
  (`strict true, sources 4, errors 0, warnings 0, stale []`) — 16/16 validators `ok`,
  `PASS exit 0 art validated: 4 source(s), 0 warning(s)`. Proves the scene/rig/action/export validators
  and the stale-export hash gate are green on the shipped sources under `-Strict`.
- `Logs\rebuild_art_20260906-030948.log` (+ `_20260906-030948.json`) — `OK characters/unfinished`,
  `OK weapons/grave_maul`, `OK weapons/thorn_glaive`, `OK weapons/vigil_blade`, `PASS exit 0`,
  `source validation passed (11 checks)`, `root motion stripped on 40/94 action(s)`, `clips.json 94 clip(s)`.
- `Assets\Bellwrought\Art\Generated\Player\clips.json` sha256
  `2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089` — unchanged from the committed value
  after every rebuild. Proves B2's clip names and tick lengths did not move.
- Entry poses measured on the EXPORTED FBX by `$S\entry_check.py`, which reads each action's baked local
  bone F-curves — the same local TRS Unity cross-fades — and compares each clip's frame 0 against the pose
  `ENTRY_ARCHETYPE` says it is entered from (the map is exec'd out of the source, not restated):

  | clip | entered from | f0 delta before | f0 delta after | worst step, first 4 frames: before -> after |
  |---|---|---|---|---|
  | unfinished_vigil_heavy_charged  | vigil_charged_hold_loop  | 208.96 deg (Hand_L) / 0.0640 m | 0.69 deg (Mantle_02) / 0.0000 m | 150.91 @f3 Hand_R -> 5.35 @f3 Mantle_01 |
  | unfinished_maul_heavy_charged   | maul_charged_hold_loop   | 185.40 deg (Hand_R) / 0.0640 m | 0.69 deg (Mantle_02) / 0.0000 m | 170.06 @f4 Hand_R -> 3.54 @f4 Mantle_01 |
  | unfinished_glaive_heavy_charged | glaive_charged_hold_loop |  76.53 deg (Hand_R) / 0.0640 m | 0.75 deg (Mantle_02) / 0.0000 m |  96.60 @f2 Hand_R -> 6.35 @f3 Mantle_01 |

  The 0.69-0.75 deg residual is one frame of the baked mantle pass on Mantle_02, the same residual the
  idle-entered set carries (0.36 deg); it is not a body pose. Files: `$S\entry_before.json` ->
  `$S\entry_ship.json`, `$S\charged_frames_after.json` -> `$S\charged_frames_final.json`.
- Regression check, same run: `idle-entered openers max f0 delta = 0.36 deg over 27 clips`, unchanged.
  The 27 are every attackId `attack_clip` authors whose entry is idle (24) plus the three `guard_enter`
  clips; the earlier section counted the same set as 25 by a looser name filter.
- Per-frame steps for the release openers, from `$S\charged_frames_final.json` (frames 1-15):
  vigil `4.23 5.35 3.47 3.47 | 10.87 10.26 41.65 148.27 75.40 47.47 ...`,
  maul `1.48 2.93 3.54 2.14 | 6.99 12.14 11.65 36.35 148.27 36.94 ...`,
  glaive `4.38 6.35 5.90 4.08 | 23.50 17.22 19.45 20.74 13.51 8.80 ...`.
  Everything left of the bar is the entry window and is Mantle_01/02 only. The 148.27 deg at f9/f10 is the
  authored wind-up -> contact snap on UpperArm_R at the catalog's wind-up tick, the same beat the
  non-charged overheads carry (vigil_heavy 142.15 @f19) — choreography, listed as risk 3 above, untouched.
- Beat strips from the gameplay camera, hold loop and release side by side, first tile = frame 0:
  `Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\charged\cap_unfinished_clip_{vigil,maul,glaive}_charged_hold_loop.png`
  and `..._{vigil,maul,glaive}_heavy_charged.png` (+ `cap_unfinished_clips_index.png`, per-tile PNGs under
  `_frames\`). The release's first two tiles (frame 0 and the wind-up hold) are the hold loop's pose.
- Wrapper preview sheets refreshed on Q: `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\cap_<subject>_sheet.png`
  for unfinished, vigil_blade, grave_maul, thorn_glaive (5 views x 4 poses each), 2026-09-06 03:10.

Remaining risks:
1. NEW MEASUREMENT that contradicts the brief's premise, NOT fixed because it is outside this task's scope.
   Root's ruling says the two Vigil Art cuts "already match their two-handed entry via ENTERED_TWO_HANDED".
   Measured against the pose they are actually entered from - `unfinished_vigil_art_stance_loop` - they do
   not: both `unfinished_vigil_art_deflect_cut` and `unfinished_vigil_art_timeout_cut` open 86.47 deg
   (LowerArm_R) and 0.0447 m away from it, with a 63.00 deg Hand_L step inside the first twelve frames on
   the deflect cut. `ENTERED_TWO_HANDED` only ever made those two clips keep their GRIP at frame 0; it never
   put them on the Art stance's pose. The numbers are identical before and after this change, so nothing
   regressed - it was already true in the committed build. The recipe is the same mechanism, about ten
   minutes: add `art_stance_pose()` beside `charged_hold_pose()` returning what `art_stance_loop` keys
   (root (0, 0.02, st.z-0.04), chest (-4, 14, 0), pelvis (0, 8, 0), head (-2, -10, 0),
   hand_r ((-0.16, -0.30, 1.24), (0.20, -0.30, 0.93), 0), grip "Vigil", spine via `spine_from_chest`), then
   have the "two_handed" branch in `attack_clip` use it the way the "charged_hold" branch uses its pose.
   I did not do it because the brief named the charged releases only and said to leave the other gaps.
2. The charged HOLD loop's own pose moved: its spine1/spine2 now follow the chest and its 0.04 m planar lean
   is gone. Measured against idle it reads 200.60 (was 208.96) / 179.65 (was 185.40) / 96.60 (was 76.53) deg
   for vigil/maul/glaive. The glaive hold moved 20 deg FURTHER from idle - the spine change moves the
   shoulder and the IK arm re-solves. That is fine for the hold -> release edge, which is what this task is
   about, but the hold is also entered FROM somewhere (idle, or the attack button going down) and I did not
   measure or fix that edge; it is a sustained state normally reached through a blend, and no critic has
   filmed it. If Cycle 2 films a pop entering the charge, that is where it is.
3. The 148.27 deg UpperArm_R step at the wind-up tick is untouched and is the largest single-frame step in
   the two charged clips. It is the authored snap (spec s11.8 "a LINEAR snap into the contact-start pose"),
   the same beat the non-charged overheads carry, and re-timing it means re-timing beats against
   ATTACK_CATALOG ticks. Same as risk 3 of the section above; deliberately left.
4. FBX export is NOT byte-reproducible. Re-exporting an unchanged source produces a different file: I
   measured `sk_vigil_blade.fbx` sha256 3BEE882F... -> 23E0DB7A... across two consecutive
   `rebuild_art.ps1 -Category weapons -Subject vigil_blade` runs with nothing else changed. So the three
   weapon FBX (and their sidecars/textures) will show as modified in this change even though their .blend
   sources and their art are untouched - running `rebuild_art.ps1` unfiltered, as the brief asked, rewrites
   them. Only the player FBX carries a real difference. I did not verify whether the PNG textures are
   byte-reproducible.
5. Everything here is measured on the exported FBX's baked F-curves and in Blender EEVEE previews, NOT in
   the Unity URP arena. The claim "frame 0 matches the pose it is entered from to within 0.75 deg of local
   bone rotation" transfers to any cross-fade that blends local TRS, which is what Unity does; the claim
   that the result LOOKS seamless is not something I can make from here. Root should film the hold ->
   release transition in-engine.
6. `movementCurve` for the charged releases now starts at the origin and includes the wind-up rise out of
   the crouch in its Z. It was already sampled from the Root before the planar strip, so this is a change in
   the numbers B2's motor reads for three clips. The planar (X/Y) values are unchanged - still 0 at frame 0,
   still easing to -lunge - so a motor that only consumes planar displacement sees nothing new. I did not
   read B2's motor to confirm it ignores Z.
7. `unfinished_glaive_heavy_charged`'s wind-up snap is 23.50 deg where vigil and maul are 148.27, because
   `glaive.charged` uses `arch_thrust` rather than `arch_overhead`. That is by design (a thrust has no
   overhead arc) and is noted only so the asymmetry in the table above is not read as a defect.
8. ATTRIBUTION. Other agents wrote to this checkout while I worked. Files modified during my window that are
   NOT mine and are not in the list above: every `.csproj` and `bellwrought.slnx`, ~60 `.meta` files under
   `Assets\Bellwrought\{Scripts,Tests,Audio\Generated,Art\VFX}` (Unity re-importing while root has the editor
   open), `Assets\Bellwrought\Tests\EditMode\Core\AssemblyReferenceTests.cs`, `Docs\SHARED_CONTRACTS.md` and
   `Docs\WaveB\B6_fixwave2_report.md`. No `.meta` under `Art\Generated` moved, so nothing I exported changed
   an import setting. I ran no git and no Unity.

Shared-contract change requested:
1. `Docs/SHARED_CONTRACTS.md` (or `Docs/DECISIONS.md`, wherever animation authoring rules live). Please
   record the generalised rule, because "attack openers start from the idle pose" is what made me leave this
   defect in place last pass. Exact text:
   "**Clip entry poses.** A clip's frame 0 is its ENTRY pose and must match the pose the clip is actually
   entered from, not the idle stance by default. Idle is the entry for most attacks; the exceptions are
   declared per clip in `unfinished_anim.ENTRY_ARCHETYPE` (attackId -> entry archetype, `idle` when absent),
   and every entry archetype is defined once and read by both the clip that holds the pose and the clip that
   opens on it. Tolerance: frame 0 within 1 deg of local bone rotation and 0.01 m of local translation of its
   entry pose, measured on the exported FBX's baked F-curves."
   No code change is needed - the mechanism exists and this pass shipped it; the contract just has to say so.
2. The two requests in the section above (D-016 weapon value band, CRITIC_CYCLES defect 5 rewording) are
   still open and unchanged.
```

### Follow-up status log
- BEFORE, on the committed FBX: charged releases open 208.96/185.40/76.53 deg from the hold they are entered
  from, with 150.91/170.06/96.60 deg single-frame Hand_R steps at f3/f4/f2.
- Pass 1 (frame 0 = hold pose): f0 delta 0.73/0.73/0.77 deg, but 18-23 deg of arm/leg travel remained across
  the first four frames. Cause found by dumping per-frame steps: the hold and the release's own wind-up beat
  disagreed on spine1/spine2 (stance fallback vs derived from chest) and on the 0.05 m crouch.
- Pass 2 (spine carried on the hold pose + crouch eased out across the wind-up): entry window fell to
  5.35/3.54/6.35 deg, all of it Mantle. But the f0 delta rose to 4.31 deg at Foot_L, because the release's
  frame 0 no longer carried the hold's 0.04 m planar lean and the world-planted feet re-solved for it.
- Pass 3 (drop the hold's planar lean): f0 delta 0.69/0.69/0.75 deg AND f0 translation 0.0000 m AND a
  movementCurve that starts at the origin. The lean could not be matched on the release side at all -
  rootMotionPolicy "xz" zeroes its Root planar at export while the hold's "none" keeps it.
- Pass 4 (tidy): the chest -> spine1/spine2 rule moved into `spine_from_chest()` and is now read by both
  `beat()` and `charged_hold_pose()`. Verified behaviour-neutral - the entry and per-frame measurements are
  identical to pass 3 to the last reported digit.
- Measurement scripts (`entry_check.py`, `charged_frames.py`) live in the session scratchpad, not the repo,
  like `fbx_curves.py` before them. `entry_check.py` exec's `ENTRY_ARCHETYPE` and `ATTACK_CHOREO` straight
  out of `unfinished_anim.py` so the reference map cannot drift from the authoring code.


---

## Follow-up 2: Vigil Art cut entry poses

Scope: risk 1 of the section above - the two Vigil Art cuts opened 86.47 deg (LowerArm_R) and 0.0447 m
away from `unfinished_vigil_art_stance_loop`, the pose they are actually entered from. `ENTERED_TWO_HANDED`
only ever preserved their GRIP at frame 0; it never put them on the Art stance's pose. Root scoped the fix
to the recipe that risk named. Nothing else from the risk list was touched.

```
Result: COMPLETE

Work completed:
- `art_stance_pose()` now sits beside `charged_hold_pose()` as the single definition of the Art stance's
  resting beat. `art_stance_loop` (the stance clip) and both Vigil Art cuts' frame 0 read it, so the two
  cannot disagree again. It is behaviour-identical to the pose `art_stance_loop` used to key inline,
  minus the planar lean (below).
- `entry_pose(entry, weapon)` is the one lookup from an ENTRY_ARCHETYPE name to its pose dict
  (`charged_hold` -> charged_hold_pose, `two_handed` -> art_stance_pose, idle -> None). `attack_clip`
  reads it once, for both the frame-0 key and the entry-crouch easing, so a third archetype is one line.
- Both cuts now open ON the Art stance. `unfinished_vigil_art_deflect_cut` and
  `unfinished_vigil_art_timeout_cut` frame 0 is within 0.56 deg and 0.0000 m of
  `unfinished_vigil_art_stance_loop` frame 0, measured on the exported FBX's baked curves.
  Before: 86.47 deg (LowerArm_R) / 0.0447 m. Inside the 1 deg / 0.01 m tolerance the last section proposed.
- The 0.04 m braced crouch is now eased out across each cut's wind-up by the existing `entry_dip`
  mechanism rather than stepped up at the first beat: the generalisation was changing
  `entry == "charged_hold"` to `entry_from` in the two places that read the entry pose.
- The Art stance's 0.02 m planar (forward) weight shift is dropped: root (0, 0.02, st.z-0.04) ->
  (0, 0, st.z-0.04). Same reason the charge hold's 0.04 m lean had to go last pass and the same
  measurement backs it: the stance loop exports with rootMotionPolicy "none" and keeps any planar offset,
  both cuts lunge and so export with "xz", which flattens their Root planar to 0 whatever it is authored
  at. Authoring it on either side leaves a 0.02 m Root step at the cross-fade. The crouch, which is what
  reads as "braced", is untouched. clips.json is unaffected (it carries no movementCurve, and the stance
  loop's policy "none" means no curve is sampled for it at all).
- The timeout cut's frame 0 also gains the two-handed grip it did not have. `vigil.art.timeoutcut` is
  authored one-handed (`arch_return_cut` sets no `two_hand`), so the old "two_handed" branch, which only
  passed the attack's grip, was a no-op for it - its frame 0 was the plain one-handed idle stance. It now
  opens two-handed on the hilt like the stance it comes out of and the left hand leaves the grip across
  the wind-up. See risk 2.
- No regressions in the rest of the set, same measurement, same run: the 27 idle-entered openers still
  max at 0.36 deg / 0.0000 m, and the three charged releases still read 0.69 / 0.69 / 0.75 deg and
  0.0000 m against their hold loops. The baked mantle secondary motion is unchanged too - FBX local
  rotation spread per link still reads idle_loop 3.54/1.05/0.78/0.57, walk_n 14.27/7.79/4.40/4.71,
  run_loop 34.14/12.69/15.90/15.42, vigil_light_01 48.24/41.22/33.80/27.72,
  dodge_fwd 80.56/41.77/34.26/28.09 (Mantle_01..04).
- clips.json is byte-identical, sha256 2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089,
  verified after each of the three rebuilds. No clip name, tick length or metadata moved.
- The charged hold loop's own edge from idle (risk 2 of the section above) is MEASURED and NOT fixed,
  because it is not the same mechanism. Numbers and reasoning under "The unmeasured edge" below.

Files changed:
- Tools/blender/player/unfinished_anim.py                  modified  (art_stance_pose, entry_pose,
                                                                     attack_clip entry branch,
                                                                     art_stance_loop reads the pose)
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx                  regenerated
- Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx.export.json      regenerated
- Assets/Bellwrought/Art/Generated/Player/clips.json                                    regenerated (byte-identical)
- Assets/Bellwrought/Art/Generated/Weapons/{vigil_blade,grave_maul,thorn_glaive}/sk_*.fbx{,.export.json}
                                                           rewritten by the unfiltered rebuild from
                                                           unchanged .blend sources (risk 5)
- Docs/ASSET_MANIFEST.json                                 regenerated by Tools\rebuild_art.ps1 (tool-owned)
- Docs/WaveB/B4_fixwave2_report.md                         this section (appended; nothing above it edited)
- Logs/rebuild_art_20260906-03{2333,2719,3253}*.{log,json,txt},
  Logs/validate_art_20260906-03{2806,3336}.log, Logs/validate_art_20260906-03{2807,3336}/   tool logs
- Q:\PFS-Media\source\characters\bellwrought_unfinished\bellwrought_unfinished.blend   regenerated
- Q:\PFS-Media\artifacts\BELLW\previews\{unfinished,vigil_blade,grave_maul,thorn_glaive}\  regenerated
- Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\art\                            new (evidence)
The four generated PNG textures are byte-identical across all three exports this session
(t_unfinished_bc.png 8cd00967..., the three weapon albedos unchanged), so no texture moved. No .meta file,
C#, scene, prefab, clips.json byte or Docs file other than the tool-written manifest and this appended
section was touched. No git, no Unity.

Commands run:
  `$B = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"`; `$S` = the session scratchpad
  (`...\scratchpad\B4fix3`). Every Blender call is `--background --factory-startup`.
1. `$B --python $S\..\entry_check.py -- --fbx Assets\...\sk_unfinished.fbx --json $S\entry_before.json`
   - exit 0 (BEFORE, on the committed FBX)
2. `python $S\patch_art_entry.py` - the six-hunk patch, each hunk asserted `occurrences=1`
3. `python $S\patch_lint.py` - one-line lint follow-up (see below)
4. `$B --python Tools\blender\player\build_unfinished.py -- --out Q:\PFS-Media\source\characters
   --version 0.1.0 --report $S\unfinished_build_{1,2}.json` - exit 0 (x2, 46-51 s each)
5. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\rebuild_art.ps1` - exit 0
   (x2 unfiltered + x1 filtered `-Category characters -Subject unfinished`)
6. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\validate_art.ps1 -Strict` - exit 0 (x2)
7. `$B --python $S\..\entry_check.py -- ... --json $S\entry_{after1,ship,final}.json` - exit 0
8. `$B --python $S\clip_frames.py -- ... --clips <the two cuts> --n 12 --json $S\frames_final.json` - exit 0
9. `$B --python $S\..\fbx_curves.py -- ... --json $S\fbx_curves_ship.json` - exit 0 (mantle regression)
10. `$B <unfinished.blend> --python Tools\blender\render_previews.py -- --out Q:\...\fixwave2\art
    --attach-weapons Q:\PFS-Media\source\weapons --default-weapon vigil
    --clips unfinished_vigil_art_{stance_loop,deflect_cut,timeout_cut}
    --strip-views gameplay --strip-size 320 --no-views` - exit 0 (x2)
11. `python -m py_compile Tools\blender\player\unfinished_anim.py` - OK (after each pass)
12. `npx pyright --outputjson Tools\blender\player\unfinished_anim.py` - 28 errors, 0 warnings, the
    same 28 HEAD carries. The first patch added a 29th (`reportOperatorIssue` on `rt[2] - 0.005 * amp`,
    because `base["root"]` widens to `... | str` out of a heterogeneous dict); `patch_lint.py` wraps it
    in `Vector(...)` the way `charged_hold` reads `charged_hold_pose`, and the count is back to 28.
    Behaviour-neutral: every measurement below is identical before and after that edit.

Evidence:
- `Logs\validate_art_20260906-033336.log` + `Logs\validate_art_20260906-033336\validation.json`
  (`strict true, sources 4, errors 0, warnings 0, stale []`) - 16/16 validators `ok`,
  `PASS exit 0 art validated: 4 source(s), 0 warning(s)`. Proves the scene/rig/action/export validators
  and the stale-export hash gate are green on the shipped sources under `-Strict`.
- `Logs\rebuild_art_20260906-033253.log` (+ `_20260906-033253.json`) - `OK characters/unfinished`,
  `OK weapons/grave_maul`, `OK weapons/thorn_glaive`, `OK weapons/vigil_blade`,
  `PASS exit 0 exported 4 source(s)`, `source validation passed (11 checks)`,
  `root motion stripped on 40/94 action(s)`, `clips.json 94 clip(s)`.
- `Assets\Bellwrought\Art\Generated\Player\clips.json` sha256
  `2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089` - unchanged from the committed value
  after every rebuild.
- Entry poses measured on the EXPORTED FBX by `entry_check.py`, which reads each action's baked local
  bone F-curves - the same local TRS Unity cross-fades - and compares each clip's frame 0 against the
  pose `ENTRY_ARCHETYPE` says it is entered from (the map is exec'd out of the source, not restated):

  | clip | entered from | f0 delta before | f0 delta after | worst step, first 12 frames: before -> after |
  |---|---|---|---|---|
  | unfinished_vigil_art_deflect_cut | vigil_art_stance_loop | 86.47 deg (LowerArm_R) / 0.0447 m | 0.56 deg (Mantle_02) / 0.0000 m | 63.00 @f3 Hand_L -> 60.11 @f3 LowerArm_L |
  | unfinished_vigil_art_timeout_cut | vigil_art_stance_loop | 86.47 deg (LowerArm_R) / 0.0447 m | 0.56 deg (Mantle_02) / 0.0000 m | 20.03 @f4 LowerArm_R -> 52.43 @f5 LowerArm_R |

  The 0.56 deg residual is one frame of the baked mantle pass on Mantle_02, the same class of residual
  the idle-entered set carries (0.36 deg) and the charged releases carry (0.69-0.75 deg); it is not a
  body pose. Files: `$S\entry_before.json` -> `$S\entry_final.json`.
- Regression check, same run: `idle-entered openers max f0 delta = 0.36 deg over 27 clips`, unchanged;
  charged releases 0.69 / 0.69 / 0.75 deg and 0.0000 m against their hold loops, unchanged.
- Mantle regression check `$S\fbx_curves_ship.json`: the five sampled clips' per-link spread is identical
  to the committed build to the last reported digit.
- Beat strips from the gameplay camera, stance loop and both cuts, first tile = frame 0:
  `Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\art\cap_unfinished_clip_vigil_art_{stance_loop,deflect_cut,timeout_cut}.png`
  (+ `cap_unfinished_clips_index.png`, per-tile PNGs under `_frames\`). The cuts' first tile is the
  stance's braced two-handed vertical guard. NOTE the strip renderer frames each clip to its own bounding
  box, so a lunging cut is drawn smaller than the stationary stance - compare the pose, not the scale.
- Wrapper preview sheets refreshed on Q: `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\cap_<subject>_sheet.png`
  for unfinished, vigil_blade, grave_maul, thorn_glaive (5 views x 4 poses each), 2026-09-06 03:33.

The 63 deg step, per the brief's second question:
  It is still there on the deflect cut and it is NOT the cross-fade. Measured per frame on the exported
  FBX (`$S\frames_final.json`), before AND after it lands at f3, which is `ant_reach = max(1, windup-3)`
  = the clip's own first authored beat. The catalog gives `vigil.art.deflectcut` a 0.10 s wind-up, so
  frame 0 -> the wind-up hold is three ticks. Residual: 60.11 deg @f3 on LowerArm_L (was 63.00 @f3 on
  Hand_L). Not forced, per the brief.
  Two things worth knowing about that residual. First, part of it is Bezier overshoot rather than travel:
  the cumulative rotation from frame 0 to f3 on that bone is 45.17 deg while the single f2->f3 step is
  60.11, so the auto-handled curve swings past and comes back. Second, the timeout cut's first-12 step
  went UP, 20.03 -> 52.43 deg (LowerArm_R @f5, its own `ant_reach`), and that number is now the largest
  single-frame step in the clip (it was 42.28 @f15). The cause is not a defect in the new frame 0 - it is
  that the braced stance genuinely is 119.27 deg of LowerArm_R away from `arch_return_cut`'s low wind-up
  beat, and the catalog gives that cut 8 ticks of wind-up, so `ant_reach` is f5. Before this change that
  same travel existed too, but it was hidden: the clip started at the idle stance, so the runtime
  cross-fade had to absorb 86.47 deg AND the arm still swung. What moved is where the motion lives, from
  an unabsorbable cross-fade step into interpolated frames inside the clip. Whether f5 is still too fast
  is a choreography question (widen `ant_reach` for these two ids, or add a mid beat), which is the s11.8
  authored-snap lane the brief told me to leave alone. Listed as risk 1.

The unmeasured edge, per the brief's optional item (risk 2 of the section above):
  Measured, not fixed, because it is not the same mechanism and is therefore not cheap. Frame 0 of each
  charge hold loop against frame 0 of the matching idle loop, on the exported FBX:

  | hold loop | vs | worst rotation | worst translation |
  |---|---|---|---|
  | unfinished_vigil_charged_hold_loop  | unfinished_vigil_idle_loop  | 200.60 deg (Hand_L) | 0.0500 m (Root) |
  | unfinished_maul_charged_hold_loop   | unfinished_maul_idle_loop   | 179.65 deg (Hand_R) | 0.0500 m (Root) |
  | unfinished_glaive_charged_hold_loop | unfinished_glaive_idle_loop |  96.60 deg (Hand_R) | 0.0500 m (Root) |

  (The 0.05 m is the charge crouch; the 180-200 deg on vigil is a grip change - the vigil idle stance is
  one-handed with a free left hand and the hold is two-handed on the hilt, which is a wrist flip.)
  Why the one-line archetype mechanism does not apply: `ENTRY_ARCHETYPE` is keyed by attackId and is only
  read inside `attack_clip`; the hold loops are authored by `charged_hold()` and carry no attackId
  (clips.json `attackId: null`). More fundamentally the hold is a LOOP - frame 0 IS frame T IS its resting
  pose - so you cannot put the idle pose at its frame 0 without either breaking the loop or deleting the
  charge stance. The shape that would fix it is a short `<w>_charge_enter` transition clip authored the
  way `guard_enter` is, which needs a new clips.json row, and rule 4 of this brief forbids a clips.json
  edit. Raised as shared-contract request 1.
  The same is true of `unfinished_vigil_art_stance_loop` itself, measured for free in the same run: it
  sits 86.47 deg (LowerArm_R) and 0.0400 m from the vigil idle loop (0.0447 m before the planar lean came
  off). Same class, same non-fix, same recommendation.

Remaining risks:
1. `unfinished_vigil_art_timeout_cut`'s worst single-frame step rose from 42.28 deg (@f15) to 52.43 deg
   (@f5, LowerArm_R) as a direct consequence of this fix. The entry pop is gone and the travel is now
   interpolated inside the clip instead of dumped on the cross-fade, which I believe is the better of the
   two, but the number is worse and root should see the strip before accepting it. If it reads as a blur,
   the fix is choreography, not entry: give `vigil.art.{deflectcut,timeoutcut}` a wider `ant_reach` or a
   mid beat between frame 0 and the wind-up hold. I did not do it because it is the s11.8 authored-snap
   lane this brief excluded.
2. The timeout cut is authored ONE-handed from its wind-up on (`arch_return_cut` sets no `two_hand`) but
   is now entered two-handed, so the left hand leaves the hilt across the wind-up. That is a legitimate
   read (a two-handed brace releasing into a one-handed return cut) and the free-hand target is parked on
   the grip bone so the constraint switch itself moves nothing, but it is a visible change to a clip whose
   choreography I did not otherwise touch. The alternative - adding `two_hand=True` to that row in
   ATTACK_CHOREO so the whole cut is two-handed like the stance - is a one-flag change but it re-poses the
   entire clip, so it is choreography and I left it. Root's call.
3. The 0.02 m planar lean I removed from the Art stance is a real (if small) authored value that is now
   gone from `unfinished_vigil_art_stance_loop` and its `unfinished_vigil_art_stance` alias, not just from
   the cuts. It cannot be kept on one side only; see the reasoning above. The braced crouch is untouched.
4. Everything here is measured on the exported FBX's baked F-curves and in Blender EEVEE previews, NOT in
   the Unity URP arena. "Frame 0 matches the pose it is entered from to within 0.56 deg and 0.0000 m"
   transfers to any cross-fade that blends local TRS, which is what Unity does; that the result LOOKS
   seamless is not a claim I can make from here. Root should film the Art stance -> deflect cut transition.
5. FBX export is NOT byte-reproducible (measured again this pass: the three weapon FBX changed hash across
   two consecutive unfiltered `rebuild_art.ps1` runs with unchanged .blend sources). Running the unfiltered
   rebuild the brief asked for therefore rewrites the weapon FBX and their sidecars even though their art
   is untouched. The four generated PNG textures ARE byte-stable across all three exports this session, so
   no texture is churning. Only the player FBX carries a real difference.
6. `movementCurve` for the two Art cuts now includes the rise out of the 0.04 m braced crouch in its Z,
   and (because the stance's planar lean is gone rather than moved) still starts at the origin in X/Y. A
   motor that consumes only planar displacement sees nothing new; I did not read B2's motor to confirm it
   ignores Z. Same shape as risk 6 of the section above.
7. I did not re-verify `t_unfinished_bc.png` against the COMMITTED bytes (no git). It is byte-identical
   across all three exports this session and the body/atlas source is untouched, so it should be
   unchanged, but I am not claiming it.
8. ATTRIBUTION. Other agents may write to this checkout while I work. Files I touched are listed above;
   anything else that shows as modified is not mine. I ran no git and no Unity.

Shared-contract change requested:
1. NEW. Sustained-state clips (the three `<w>_charged_hold_loop` and `vigil_art_stance_loop`) are entered
   from idle across a runtime cross-fade with 96-200 deg of local bone rotation and 0.04-0.05 m of Root to
   absorb, and the ENTRY_ARCHETYPE mechanism cannot fix them because a loop's frame 0 is its resting pose.
   The fix is a short transition clip per state, authored the way `guard_enter` already is, which needs
   new clips.json rows and therefore B2's agreement. Please decide whether to add
   `<w>_charge_enter` (3 clips) and `vigil_art_enter` (1 clip) to `bw_clips.inventory()`; I will author
   them. Until then the numbers in "The unmeasured edge" above are the known cost.
2. The request in the section above (record the generalised clip-entry-pose rule in SHARED_CONTRACTS,
   exact text given there) is still open and is now backed by two clips more than when I wrote it - the
   tolerance it names, 1 deg and 0.01 m, is what this pass was measured against and met.
3. The two requests from the first section (D-016 weapon value band, CRITIC_CYCLES defect 5 rewording)
   are still open and unchanged.
```

### Follow-up 2 status log
- BEFORE, on the committed FBX: both cuts open 86.47 deg (LowerArm_R) / 0.0447 m from
  `unfinished_vigil_art_stance_loop`; deflect-cut first-12 step 63.00 deg @f3 Hand_L, timeout-cut
  20.03 deg @f4 LowerArm_R.
- One pass was enough. Six exact-string hunks: `art_stance_pose()`, the archetype-map comment,
  `entry_pose()`, the `entry_from` lookup in `attack_clip`, the frame-0 branch, and `art_stance_loop`
  reading the pose. Frame 0 landed at 0.56 deg / 0.0000 m first try, because the crouch easing
  (`entry_dip`) and the planar-lean rule were both already solved by the charged-release pass; all this
  needed was to point them at a second archetype.
- The one thing that had to be decided rather than reused: whether `art_stance_pose` should carry
  `spine_from_chest`. It should not - that rule is for poses whose chest comes from an ARCHETYPE BEAT
  (its own docstring says so), and the Art stance's chest is hand-authored. Both readers fall through
  `apply_pose` to the Vigil stance's spine, which is the same spine on both sides, which is all the entry
  edge needs. Keeping it also left `art_stance_loop` authored exactly as it was apart from the planar lean.
- A lint-only second edit (`Vector(base["root"])`) was needed to keep pyright at HEAD's 28 diagnostics;
  the full measurement set is identical either side of it, which is the check that it is a no-op.
- Measurement scripts: `entry_check.py` and `fbx_curves.py` are the ones from the previous pass, reused
  unchanged; `clip_frames.py` is new (the per-frame dump generalised off `charged_frames.py` to take
  `--clips`, plus a from-frame-0 cumulative column so a Bezier overshoot can be told from real travel).
  All live in the session scratchpad, not the repo.
