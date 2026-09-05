# B4 — Player and Weapon Blender Artist report (F1-04)

Agent: B4. Date: 2026-09-05. Repo: `C:\PFS\projects\bellwrought`. Written incrementally (WAVE_B_RULES §5);
the mandatory return format is the first six sections. Status log and detail at the bottom.

Result: COMPLETE

Work completed:
- The Unfinished (player): script-built body (1,212 verts / 2,200 tris, 4 material slots `m_unfinished_{iron,cloth,wax,bone}`
  on one packed 1024² hand-painted-look atlas `t_unfinished_bc`), proportion sheet per A5 §2.1 (1.85 m to the mask top,
  asymmetric cloth shoulder / 1.1× iron weapon arm, 1.3× hands, 0.32 × 0.16 m sabatons, 4-bone mantle now a single ribbon
  bending over the chain, bell mask with flared broken rim + horizontal slot + clapper stub, ember lining ≤ 6 %). Rig
  `unfinished` (`unfinished_rig`): 47 bones = the exact SHARED_CONTRACTS §13 set (CORE 25 + `Mantle_01..04` + 9 player
  sockets as deform/unweighted bones) + 11 non-exported helpers (`IK_Foot_L/R`, `Pole_Knee_L/R`, `IK_Hand_L/R`,
  `Pole_Elbow_L/R`, `Grip_L_Vigil/Maul/Glaive`), rig type `player`; rigid per-part weights, 0 zero-weight vertices.
- Three weapons as their own armatures with the contract chain: `vigil_blade` (reach 1.35 m; `wpn_root/base/mid/tip`),
  `grave_maul` (1.55 m), `thorn_glaive` (2.25 m; + `wpn_hook`); grip at the origin, blade along −Y = the player's
  `Weapon_R` frame, so attach = identity. Each ~300 verts, 3–5 `m_<subject>_<family>` slots, packed 512² atlas.
- 94 slotted actions on the player (`unfinished_*`): all 32 ATTACK_CATALOG player rows with total length =
  wind-up + active + recovery ticks at 60 fps (32/32 cross-checked equal to B2's `attacks.json` recoveryEnd/Max), each
  authored as stance → wind-up hold (reached 3 ticks before the wind-up ends) → LINEAR snap to the contact-start pose →
  2-tick held contact frame → sweep → overshoot → eased recovery; plus locomotion (idle, 8-way walk, run, turns),
  dodge ×4, hurt ×6, guard family ×3 weapons (enter/loop/impact/deflect/exit/break), charged-hold loops, equip,
  heal, death, victory, grabbed, interact, glaive art-recover, and 7 alias clips carrying B2's `PlayerClipTable` names
  (`aliasOf` recorded). Mantle secondary motion is a baked lag pass per clip. Per-clip §25.7 metadata (`bw_meta`) with
  contact windows, hitbox/vfx/sound events, combo/cancel windows, i-frames, foot plants, movement curve (for
  root-motion-stripped clips).
- `Assets/Bellwrought/Art/Generated/Player/clips.json` (94 rows: `name, ticks, weapon|null, loop, contactTick|null`,
  plus `contactEndTick, attackId, rootMotionPolicy, comboWindow, iFrames, aliasOf` and an `attach/locomotion/dodge/heal/
  attackIds/aliases` block). Byte-identical across three independent builds.
- Exports (no `.meta`): `Art/Generated/Player/unfinished/sk_unfinished.fbx` (+ `t_unfinished_bc.png`, sidecar) and
  `Art/Generated/Weapons/<subject>/sk_<subject>.fbx` (+ texture, sidecar); Root XZ stripped at export on the 40 clips
  whose policy is `xz`; `Docs/ASSET_MANIFEST.json` rows `char.unfinished`, `weapon.vigil_blade`, `weapon.grave_maul`,
  `weapon.thorn_glaive` (written by the wrapper's exporter, not by hand).
- Sources + `origin: self` sidecars on Q: (`source\characters\bellwrought_unfinished\`, `source\weapons\bellwrought_*`).
  Previews: turntables, view×pose sheets, 94 per-clip beat strips (gameplay + side rows) and a clip index with the
  weapons attached, under `Q:\PFS-Media\artifacts\BELLW\art-previews\<subject>\`; wrapper sheets under `...\previews\<subject>\`.
- Shared `bw_pipeline` extended additively for B5 (list under "Files changed"); the pre-existing smoke path still passes.

Files changed:
- `Tools/blender/bw_pipeline/bw_rig.py` — modified (run 1): rig types `humanoid|player|weapon` via `bw_rig_type`,
  `expected_bones_for`, `weapon_spec/build_weapon_rig`, IK/copy-rotation/pole-tuning helpers, non-deform helper bones.
- `Tools/blender/bw_pipeline/bw_export.py` — modified: `CATEGORY_MAP` (`characters→Player`), `write_textures`,
  `strip_root_motion` (run 2 fix: vertical axis read from the Root rest matrix), `clip_entry/write_clips_json`
  (+`aliasOf`), sidecar `bones` = deform-only + `helperBones`, `weaponChain/rigType/socketRest` in the sidecar.
- `Tools/blender/bw_pipeline/bw_preview.py` — modified: `attach_weapon(s)/show_weapon`, `clip_strip_frames`,
  `frame_bounds_over`, `render_clip_strips` (per-clip beat strips + index sheet).
- `Tools/blender/bw_pipeline/bw_validate.py` — modified (run 1): rig-type-aware expected bones, weapon rigs may have no actions.
- `Tools/blender/bw_pipeline/bw_clips.py` — new: catalog transcription, tick rule, inventory, B2 aliases, baseline seconds.
- `Tools/blender/bw_pipeline/bw_mesh.py` — new: `PartBuilder` (tube/sphere/box/lathe/sweep/strip with per-ring bones),
  atlas cells + painted-look `paint_atlas`, `make_image/make_material`, `mesh_stats`.
- `Tools/blender/export_all.py` — modified: textures, root-motion strip, clips.json, no double-nesting of `--preview-dir`.
- `Tools/blender/render_previews.py` — modified: `--clips --strip-views --strip-size --attach-weapons --default-weapon --no-views`.
- `Tools/blender/validate_exports.py` — modified: `--source`/`--report` optional (wrapper call form with the blend loaded).
- `Tools/blender/weapons/build_weapons.py` — new. `Tools/blender/player/build_unfinished.py`, `unfinished_rig.py`,
  `unfinished_body.py`, `unfinished_anim.py` — new. `Tools/blender/write_sidecars.py` — new (Q: sidecars, blake3).
- `Assets/Bellwrought/Art/Generated/Player/clips.json`, `Player/unfinished/{sk_unfinished.fbx, sk_unfinished.fbx.export.json,
  t_unfinished_bc.png}`, `Weapons/{vigil_blade,grave_maul,thorn_glaive}/{sk_*.fbx, sk_*.fbx.export.json, t_*_bc.png}` — new (generated).
- `Docs/ASSET_MANIFEST.json` — new (generated by `rebuild_art.ps1`/`export_all.py`; root-owned path, see risk 9).
- `Docs/WaveB/B4_player_weapon_art_report.md` — this file.
- Q: `source\characters\bellwrought_unfinished\bellwrought_unfinished.{blend,asset.json}`,
  `source\weapons\bellwrought_{vigil_blade,grave_maul,thorn_glaive}\bellwrought_*.{blend,asset.json}` — new;
  `artifacts\BELLW\art-previews\{unfinished,vigil_blade,grave_maul,thorn_glaive}\` and `artifacts\BELLW\previews\<subject>\` — new.
- `Logs/rebuild_art_*.{log,json,txt}`, `Logs/validate_art_*` — generated by the wrappers.
- Not touched: `Tools/*.ps1`, `Scripts/**`, `Packages/`, `ProjectSettings/`, `Docs/**` other than this report and the
  wrapper-generated manifest, `knight_errant`, anything under OneDrive. No git, no Unity.

Commands run: (see "Commands" below — exact lines; every Blender call is `--background --factory-startup`)

Evidence: (see "Evidence" below)

Remaining risks: (see "Remaining risks" below)

Shared-contract change requested: (see "Shared-contract change requested" below)

---

## Commands
`$B` = `"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"`; `$S` = `C:\Users\phoen\AppData\Local\Temp\claude\...\scratchpad\B4`; repo root cwd.
1. `python -m py_compile Tools\blender\bw_pipeline\*.py Tools\blender\*.py Tools\blender\player\*.py Tools\blender\weapons\*.py` — OK.
2. Smoke path (pre-existing, must still pass): `$B --python Tools\blender\smoke_rig.py -- --out $S\smoke\src` → `validate_scene|rigs|actions.py -- --report ...` →
   `export_all.py -- --out $S\smoke\Generated --category Smoke --subject smoke_rig --format fbx --manifest ... --preview-dir ... --log ...` →
   `validate_exports.py -- --source <blend> --exports ... --report ... --reimport --previews ...` (form a) and
   `<blend loaded> validate_exports.py -- --exports $S\smoke\Generated\Smoke\smoke_rig --strict` (form b, the wrapper's call). All exit 0.
3. `$B --python Tools\blender\weapons\build_weapons.py -- --out Q:\PFS-Media\source\weapons --version 0.1.0` — exit 0 (×5 runs).
4. `$B --python Tools\blender\player\build_unfinished.py -- --out Q:\PFS-Media\source\characters --version 0.1.0 --report $S\unfinished_build*.json` — exit 0 (×5 runs; 41–49 s).
5. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\rebuild_art.ps1` — exit 0 (×5 runs; 4/4 OK each).
6. `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\validate_art.ps1 -Strict` — exit 0 (×5 runs; 4 sources, 0 warnings each).
7. `$B <weapon.blend> --python Tools\blender\render_previews.py -- --out Q:\PFS-Media\artifacts\BELLW\art-previews\<w> --views front,side,tq,gameplay --poses idle --turntable --size 512` — exit 0 ×3.
8. `$B <unfinished.blend> --python Tools\blender\render_previews.py -- --out Q:\PFS-Media\artifacts\BELLW\art-previews\unfinished --attach-weapons Q:\PFS-Media\source\weapons --default-weapon vigil --turntable --clips all --strip-views gameplay,side --strip-size 320 --size 512` — exit 0.
9. `$B --python Tools\blender\validate_exports.py -- --source <unfinished.blend> --exports Assets\...\Player\unfinished --report $S\reimport_unfinished.json --reimport --strict --previews Q:\...\previews\unfinished` — exit 0; same for `thorn_glaive`.
10. `python Tools\blender\write_sidecars.py --source-root Q:\PFS-Media\source --version 0.1.0 --stats $S\sidecar_stats.json` — 4 sidecars.
11. Determinism: sha256 of `clips.json` after runs 1–5; validator report JSONs of runs 2/3 and 4/5 (identical code pairs) compared with timestamps/paths removed.

## Evidence
- Smoke path: `BW_RESULT ok:true` for `smoke_rig, validate_scene, validate_rigs, validate_actions, export_all, validate_exports` (both call forms) — proves the shared modules still serve the reference asset after every B4 change.
- Build logs (final, runs 4 and 5 identical): `rig unfinished bones=47 deform=36 sockets=VFX_Head,Weapon_L_Helper,VFX_Hand_L,Weapon_R,VFX_Hand_R,LockOn,VFX_Chest,VFX_Foot_L,VFX_Foot_R`;
  `body unfinished_body verts=1212 tris=2200 bounds=[0.7795, 0.5846, 1.8475] materials=['bone','cloth','iron','wax'] parts=48`; `actions 94`;
  weapons `verts/tris 308/556, 288/524, 307/534`, `reach along -Y: 1.350 / 1.578 / 2.277 m (contract 1.35 / 1.55 / 2.25)` with sockets at exactly the contract distances.
- `Logs\rebuild_art_20260905-{133306,133935,134404,134809,135012}.log` (+ per-subject `rebuild_art_<subject>_<stamp>.txt` and `rebuild_art_<stamp>.json`): each `OK characters/unfinished`, `OK weapons/grave_maul`, `OK weapons/thorn_glaive`, `OK weapons/vigil_blade`, `PASS exit 0`;
  `root motion stripped on 40/94 action(s)`; `clips.json 94 clip(s)`; FBX 28.8 MB / 66–74 KB.
- `Logs\validate_art_20260905-{133415,134121,134445,134851,135053}\validation.json`: each 16 × `OK`, `PASS exit 0 art validated: 4 source(s), 0 warning(s)` under `-Strict`.
- Determinism: `clips.json` sha256 `2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089` identical after all five builds (runs 1→2 and 3→4 changed the mesh only; the animation data never moved);
  validator reports run 2 vs 3 and run 4 vs 5 (same code, fresh `.blend` each time) identical in every field once timestamps/paths are removed; the `.blend` bytes themselves differ per run (Blender is not byte-stable), which is why the pipeline gates on `sourceSha256` recorded at export time, not on a fixed hash.
- FBX round-trip (`$S\reimport_unfinished.json`): fresh-session import of `sk_unfinished.fbx` → armature + mesh, **36/36 deform bones (all 9 sockets), 94/94 actions**, custom props `library_id, pfs_forward, pfs_version, pfs_source_sha256, bw_required_clips, bw_mantle_count, bw_rig_type, bw_clips_json, bw_clips_extra` survived; `sk_thorn_glaive.fbx` → 6/6 bones incl. `wpn_hook`.
- B2 cross-check: every `attacks.json` `clip` name exists in `clips.json` with equal ticks (32/32), every `PlayerClipTable.ForEachRequiredClip` name exists (via canonical or alias rows) with B2's baseline durations.
- Previews (read with the Read tool and critiqued below): `Q:\PFS-Media\artifacts\BELLW\art-previews\unfinished\cap_unfinished_{sheet,clips_index,turntable_000..330}.png`, `cap_unfinished_clip_<clip>.png` ×94; `...\art-previews\{vigil_blade,grave_maul,thorn_glaive}\cap_*_{sheet,turntable_*}.png`; wrapper sheets `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\cap_<subject>_sheet.png`.

## Remaining risks
1. Unity import unverified (rules: no Unity for B4). FBX takes are named `unfinished|unfinished_<clip>`; B2's `WeaponDataGenerator.NormalizeClipName` takes the last `|` token, so names should bind, but root must confirm loop flags/lengths on import (28.8 MB FBX with 94 baked takes; import time unknown).
2. Clip-name reconciliation: attacks use B2's `attacks.json` names (`heavy_charged`, `art_part_01..03`, `art_deflect_cut`), which differ from A5 §4.2 (`charged_release`, `art_p1..3`, `art_success_cut`); non-attack clips keep §13/A5 names with 7 alias clips for B2 (`unfinished_dodge`, `_hurt_light`, `_guard_break`, `_vigil_art_stance`, `_<w>_heavy_charged_hold`). Three B2 names had no A5 equivalent and were authored new (`grabbed`, `interact`, `glaive_art_recover`). One list should be pinned in §13 (request 1).
3. Art quality, honest read of the final sheets (critique pass 3, 1024 px side/rear checks in `$S\mantle_check\`): the two-tone read holds (pale mask/shoulder/mantle over a dark body, dark oversized feet), the bell rim flare and waist read from the side and rear, the slot is a narrow band; but from the gameplay camera the mask is still a pale dome with a dark band (no rim detail visible from above); the mantle hangs perfectly flat at rest (a banner, not draped cloth — only the baked lag gives it life); the Grave Maul head is boxy and near-symmetric (bell fragments on one end only); the Vigil diagonal cuts read near-horizontal from the side camera; hands are boxes (no fingers, by design at this pixel scale); no normal/ORM maps (base colour only, `Metallic/Smoothness` are material constants). None of the A5 §9 numeric gates (cat. 10 hand–socket distance, cat. 11 baked capsule overlay, cat. 26 floor-swatch contrast) has been measured — sheets only.
4. Animation is a first pass by construction: beats are correct to the tick, but spine deltas are authored as world-space deltas applied to a rest-oriented parent chain, so extreme torso bends compound approximately; no per-frame hand–weapon distance check (A5 §9 cat. 10) has been run — the second hand rides `Grip_L_<W>` by IK, but I did not measure it in the renders.
5. Locomotion is in place; the authored speeds are `walk 1.875 m/s (1.5 m/cycle @ 0.8 s)`, `run 3.833 m/s (2.3 m/cycle @ 0.6 s)` versus BALANCE base 4.65 m/s — B2 must scale playback by speed ratio (rule written into `clips.json.locomotion`) or feet will slide.
6. `bw_meta.movementCurve` is only stored for root-motion-stripped clips (40); the A3 authored `MovementCurve` in Unity remains the truth — divergence is not checked here.
7. Mantle is a single-influence ribbon (each ring rigid to one `Mantle_*` bone); it bends but creases at the joints; no runtime springs. Its first ribbon build was rolled 90° about the path (up-hint degeneracy in `to_track_quat` for a near-vertical path, ember lining facing outward) — fixed in run 4 with an explicit width axis; other `strip()` callers (sash, weapon cloth) keep the old frame and were not re-checked individually beyond the sheets.
8. Blender `.blend` files are not byte-stable between identical runs (hashes differ; stats identical), so the Q: sidecar `content_hash` and the export sidecar `sourceSha256` are tied to the last build — re-running `build_*` requires re-running `rebuild_art.ps1` and `write_sidecars.py` (the validators enforce the first).
9. `Docs/ASSET_MANIFEST.json` (315 KB, includes movement curves) is written by the root-owned wrapper into `Docs/`; I did not edit `Docs/ASSET_MANIFEST.md` rows (read-only) — root should add the four rows (status `generated`).
10. The `pfs asset validate` CLI is not on this machine; the Q: sidecars follow the `knight_errant_a.asset.json` shape and LICENSING.md §2 enums (`origin: self`, `ai_involvement: assisted` with `ai_detail`), but were not schema-validated.
11. Not verified: Workbench fallback, other Blender versions, `--format glb` on these sources (FBX only, per D-008).

## Shared-contract change requested
1. §13, player clip list (pin one list; text): "Player clips (B4, 2026-09-05): attack clips are named by `AttackDefinition.ClipName` in `Data/Weapons/attacks.json` (`unfinished_<weapon>_{light_01,light_02,light_03,heavy,heavy_charged,dodge_attack,guard_counter,utility}`, `unfinished_vigil_art_{stance_loop,deflect_cut,timeout_cut}`, `unfinished_maul_art_{leap,land}`, `unfinished_glaive_art_part_{01,02,03}`); shared clips `unfinished_{idle_loop,walk_<n|ne|e|se|s|sw|w|nw>_loop,run_loop,turn_l,turn_r,dodge_<fwd|back|left|right>,hurt_<front|back|left|right|heavy|knockdown>,heal,death,victory,grabbed,interact}`; per weapon `unfinished_<w>_{idle_loop,equip,charged_hold_loop,guard_enter,guard_loop,guard_impact,deflect,guard_exit,guard_break}` (+ `unfinished_glaive_art_recover`). `Art/Generated/Player/clips.json` is the delivered inventory; rows with `aliasOf` are duplicates kept only until `PlayerClipTable` adopts the canonical names (`unfinished_dodge→dodge_fwd`, `hurt_light→hurt_front`, `guard_break→vigil_guard_break`, `vigil_art_stance→vigil_art_stance_loop`, `<w>_heavy_charged_hold→<w>_charged_hold_loop`)."
2. §13, preview path (text): "`rebuild_art.ps1` passes `--preview-dir <previews>\<subject>`; `export_all.py` does not nest a second `<subject>` when the directory already ends with it." (already implemented on the exporter side; documents the wrapper/exporter agreement.)
3. §13, `validate_exports.py` call forms (text): "`validate_art.ps1` invokes `validate_exports.py` with the source .blend loaded and `--exports <dir> [--strict]`; `--source` defaults to the loaded file and `--report` is optional." (implemented; the wrapper needs no change.)

---

## Status log
- 10:35 read WAVE_B_RULES, CLAUDE.md, AGENTS.md, SHARED_CONTRACTS §1–§15 (esp. §13 art contract, §15 ownership),
  DECISIONS D-006/D-008/D-015/D-016/D-017, ASSET_MANIFEST, ATTACK_CATALOG (32 player attack rows), WEAPON_MATRIX,
  TASK_LEDGER F1-04, A5 report (§0.3 pixel scale, §1 style bible, §2.1 silhouette, §4.1–4.3 rig/clips/weapons,
  §5 generation plan, §8 fallbacks, §9 acceptance), BLENDER_PIPELINE_report, all `Tools/blender/**` sources,
  `rebuild_art.ps1` / `validate_art.ps1`, spec §11, §12, §13 visuals, §25; `Q:\PFS-Media` CLAUDE/CONVENTIONS/
  LICENSING/PIPELINE-3D §3 + asset sidecar schema. Reference material read for principles only (never traced).
- Plan: (1) extend `bw_pipeline` additively; (2) `build_weapons.py`; (3) `build_unfinished.py` (body, rig, slotted actions);
  (4) `rebuild_art.ps1` → `validate_art.ps1 -Strict` → `render_previews.py`; (5) critique renders; (6) this report.
- 11:20 run 1 terminated by the usage limit mid-write of `unfinished_anim.py` (unmatched paren at the lunge helper).
- Run 2 (resume): re-read every file from run 1 and the docs above plus B2's `PlayerAnimation.cs`, `PlayerPrefabGenerator.cs`,
  `WeaponDataGenerator.cs`, `Data/Weapons/attacks.json`. Findings that changed the plan:
  - B2's attack data names nine attack clips differently from A5 §4.2; attack data is the authority → adopted B2's attack
    clip names. All 32 catalog tick totals cross-checked against `attacks.json` recoveryEnd/Max: 32/32 equal.
  - B2's `PlayerClipTable` emits further names and baseline durations → 7 alias clips + 3 new clips; shared/guard
    durations aligned to B2 (hurt 0.28/0.62 s, guard impact 0.12 s, deflect 0.22 s, guard exit 0.10 s, guard enter 2 ticks).
  - `validate_art.ps1` calls `validate_exports.py` with only `--exports [--strict]` → made `--source`/`--report` optional.
  - Bug in my `strip_root_motion` (assumed pose-bone index 1 is planar; `Root` points +Z) → axis read from the rest matrix.
  - Locomotion metadata overclaimed metres-per-cycle by 2× → fixed.
- Run 2 build/validate: smoke path green (both `validate_exports` call forms); weapons built; player build hit a tuple/Vector
  mix in `apply_pose` (fixed) then built (94 actions, 43 s); `rebuild_art.ps1` exit 0; `validate_art.ps1 -Strict` exit 0.
- Critique pass 1 (sheets + 94 strips): mantle read as rigid slabs (A5 §8 reject) and the mask as a smooth dome with a
  visor-like band → mantle rebuilt as one ribbon over the four bones (per-ring bone weights added to `bw_mesh.sweep/strip`),
  bell profile given a flare and waist, slot narrowed. Rebuilt everything (run 2 of the chain): `clips.json` byte-identical
  to run 1 (mesh-only change), validators green, FBX round-trip 36 bones / 94 actions.
- Run 3 of the whole chain with unchanged code for the determinism claim (run 2 vs 3 validator output identical).
- Critique pass 2 (final sheet/turntable/strips at 320 px): mantle bends and trails, bell flare visible front/rear, dodge and
  attack beats read — but the ribbon was rolled 90° about its path (wide red face visible from the side). Fixed
  `bw_mesh.strip` (explicit `width_dir`), ribbon caps removed; run 4 (fix) + run 5 (identical code): `clips.json` still
  byte-identical, validator output run 4 vs 5 identical, sidecars refreshed with the run-5 hashes; previews re-rendered
  from the run-5 sources.
- Critique pass 3 (run-5 renders): the 512 px side tile still looked like a wide red plate, so I measured instead of
  trusting the tile — headless probe of the built mesh: mantle verts x-extent 0.270 m (width across the back), wide faces
  ±Y (0.13 m² each), −Y faces on the ember cell, +Y on cloth; a 1024 px side render shows the ribbon edge-on with a
  sliver of lining at a grazing angle, the rear render the pale outer face. Geometry and render agree; residual art
  weaknesses recorded in risk 3. Final preview set: 128 images for the player (21 views + sheet, 12 turntable frames,
  94 clip strips, index), 17 per weapon.
