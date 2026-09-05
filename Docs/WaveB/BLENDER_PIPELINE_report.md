# Blender Pipeline Engineer report — `Tools/blender/bw_pipeline` (pre-Wave-B infrastructure)

Date 2026-09-05. Blender 5.2.0 LTS (hash `fbe6228777e7`, Python 3.13.13, io_scene_fbx 5.15.0, io_scene_gltf2 5.2.39) at `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe`. No character/weapon/boss/arena content was produced; everything was exercised on a generated smoke rig written only to the scratch directory.

## Result
Pass

## Work completed
- `Tools/blender/bw_pipeline/` shared library (7 modules; ~2 450 lines including the 7 CLI scripts): argv-after-`--` parsing with usage errors → exit 2; logger + one machine-readable `BW_RESULT {...}` line + exit-code contract; spec §25.4 humanoid rig builder with all sockets as deform/unweighted bones; Blender 5.2 slotted-actions helpers (create/assign/key/ease/sample) and §25.7 clip metadata stored on the Action; FBX recipe exactly per SHARED_CONTRACTS §13 plus the PIPELINE-3D §4.1 glTF preset, `.export.json` sidecar, `Docs/ASSET_MANIFEST.json` upsert; §25.9 validators with exact failure codes; EEVEE headless preview rig (5 views incl. gameplay yaw 45°/pitch 52°/FOV 28°, 4 poses resolved from clip metadata, 3-point light, contact sheet, turntable) with deterministic `cap_<subject>_<view>_<pose>.png` names.
- Six CLI entry scripts implementing the wrapper contract verbatim (`export_all`, `validate_scene`, `validate_rigs`, `validate_actions`, `validate_exports`, `render_previews`) plus `smoke_rig.py` (deterministic test asset + `--break` modes + the reference for the API).
- Tests (a)–(h) below all run against the real binary; every validator failure text and every exit code was observed, not inferred. `probe_version.py` untouched and re-verified.

## Files changed
- `Tools/blender/bw_pipeline/__init__.py`, `bw_args.py`, `bw_log.py`, `bw_rig.py`, `bw_actions.py`, `bw_export.py`, `bw_validate.py`, `bw_preview.py` (new)
- `Tools/blender/export_all.py`, `validate_scene.py`, `validate_rigs.py`, `validate_actions.py`, `validate_exports.py`, `render_previews.py`, `smoke_rig.py` (new)
- `Docs/WaveB/BLENDER_PIPELINE_report.md` (this file)
- Not touched: `Tools/blender/probe_version.py`, anything under `Assets/`, `Q:\PFS-Media`, `C:\Users\phoen\OneDrive`. No git commit. (Working tree also shows `Tools/_common.ps1`, `Tools/compile_offline.ps1`, `Assets/Bellwrought/Scripts/Core/` from concurrent agents — not mine.)

## Commands run
All as `"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background --factory-startup [...]`; `<S>` = `C:\Users\phoen\AppData\Local\Temp\claude\...\scratchpad\BLENDER`.
- `--python Tools\blender\smoke_rig.py -- --out <S>\src` — exit 0 (0.21 s; 35 bones, 447 verts, 2 actions, 0 zero-weight verts)
- `<S>\src\...\bellwrought_smoke_rig.blend --python Tools\blender\validate_scene.py -- --report <S>\rep\scene.json` — exit 0
- `... --python Tools\blender\validate_rigs.py -- --report <S>\rep\rigs.json` — exit 0
- `... --python Tools\blender\validate_actions.py -- --report <S>\rep\actions.json` — exit 0
- `smoke_rig.py -- --out <S>\broken_<mode> --break delete_socket|zero_weight_island|shorten_action|missing_texture` — exit 0 ×4 (broken copies written)
- `validate_rigs.py` on `delete_socket` copy — exit 1, `missing bone/socket: VFX_Chest`
- `validate_rigs.py` on `zero_weight_island` copy — exit 1, `zero-weight vertices: 8 vertex/vertices in 'smoke_rig_body' have no deform weight`
- `validate_actions.py` on `shorten_action` copy — exit 1, `keys outside frame range: 'smoke_rig_attack' keys span 1..36 but frame range is 1..20` + `clip metadata mismatch: 'smoke_rig_attack' frameRange [1, 36] != action range [1, 20]`
- `validate_scene.py` on `missing_texture` copy — exit 1, `missing texture: material 'm_smoke_rig_body' image node 't_missing' has no image`
- `validate_rigs.py` on `shorten_action` copy — exit 0 (cross-check: only the right validator fires)
- `export_all.py -- --out <S>\Generated --category Smoke --subject smoke_rig --format fbx --manifest <S>\ASSET_MANIFEST.json --preview-dir <S>\previews --log <S>\logs\export1.txt` — exit 0 (8.6 s: FBX 695 948 B, sidecar, 20 view PNGs + sheet, manifest created)
- `validate_exports.py -- --source <blend> --exports <S>\Generated --report ... --reimport --previews <S>\previews\smoke_rig` — exit 0 (fresh-session FBX re-import: 35 bones, 2 actions)
- `export_all.py ... --no-preview` twice on an isolated copy — exit 0, 0; `sourceSha256` identical, `exportedUtc` 10:45:18Z → 10:45:22Z, FBX sha `5487…` → `db35…` (regenerated), manifest still 1 entry
- `validate_exports.py` fresh — exit 0; after `touch` source — exit 0 with WARN; same with `--strict` — exit 1 `export older than source`; after regenerating the source — exit 1 `source hash mismatch`; wrong `--exports` dir — exit 1 `missing export`
- `render_previews.py -- --out <S>\previews_cli --views front,tq,gameplay --poses idle,contact --turntable --size 256` — exit 0 (6.6 s, 19 PNGs incl. 12 turntable frames)
- `export_all.py ... --format glb --manifest <S>\ASSET_MANIFEST_glb.json --no-preview` — exit 0; `validate_exports.py --reimport` on it — exit 0
- Ten missing/invalid-argument invocations (every script; no `--out`, no `--report`, unknown `--bogus`, no blend loaded, `--format obj`) — exit 2 ×10, each with a `BW_RESULT` line naming the missing argument
- PowerShell 5.1: `& $blender ... validate_rigs.py` on the broken copy → `$LASTEXITCODE` = 1; usage error → 2 (exit codes propagate through `sys.exit` to the wrapper shell)
- `--python Tools\blender\probe_version.py` — exit 0, `BLENDER_PY_OK version=5.2.0 LTS python=3.13.13 gltf=1 fbx=1`
- `export_all.py` final rerun with corrected lights (`--version 0.1.1`, previews to `<S>\previews_final`) — exit 0 (6.3 s), manifest entry updated in place (1 entry, version 0.1.1), 36-line log file written

## Evidence
- (a) Good rig: `validate_scene` checks `armature present, units metric 1.0, scene fps 60, skinned mesh present, bounds (1.642×0.407×1.833 m), material count`; `validate_rigs` checks `single root bone, expected bones (35, missing []), zero-weight vertices = 0`, 10 sockets; `validate_actions` lists `smoke_rig_attack, smoke_rig_idle_loop`, 0 warnings. Reports at `<S>\rep\{scene,rigs,actions}.json`.
- (b) Exact failure texts and exit 1 as listed above; reports `<S>\rep\b_*.json`.
- (c) Sidecar `<S>\Generated\Smoke\smoke_rig\sk_smoke_rig.fbx.export.json`: `{source, sourceSha256 2cd19c5f…9a21, dccVersion "5.2.0 LTS", exporter "io_scene_fbx 5.15.0", exportedUtc, settingsHash c9d9bd24…, format, export, subject, category, libraryId "bellwrought.smoke.smoke_rig.a", version, armature, bones[35], sockets[10], actions[2], previews[21]}`. Manifest entry: `id, kind "rig", method "bpy-generated", license "LicenseRef-PFS-Proprietary", runtimePath, validation "generated", clips[2]` with full §25.7 metadata (102 movement-curve samples across the two clips). Fresh-session FBX re-import (`validate_exports --reimport`): objects `smoke_rig (ARMATURE), smoke_rig_body (MESH)`; **35/35 bones survived incl. all 10 sockets** (`use_armature_deform_only=True` + deform sockets); actions `smoke_rig|smoke_rig|smoke_rig_attack`, `smoke_rig|smoke_rig|smoke_rig_idle_loop` (FBX importer's `object|stack|layer` naming — matcher accepts suffix); custom props survived: `library_id, pfs_forward "-Y", pfs_version, pfs_source_sha256, bw_required_clips, bw_mantle_count, bw_rig_type`. glb re-import: 35 bones, actions with exact names, extras intact, plus the importer-generated `Icosphere` bone-shape (A2 saw the same).
- (d) Staleness ladder observed exactly as §13 specifies: hash equal + mtime newer → WARN exit 0; `--strict` → `export older than source` exit 1; content change → `source hash mismatch` exit 1.
- (e) 21 previews, every one 193–207 KB at 512×512 (sheet 1 151 560 B at 2596×2078), pixel std-dev 26–34 (`uniform=False`) via `bw_preview.image_stats`; sheet inspected visually: rows idle/anticipation/contact/recovery, columns front/side/rear/tq/gameplay, poses visibly distinct, −Y lunge visible in the side view, nose on the −Y side. First light pass (1000/350/600 W) clipped to white under the Standard view transform; retuned to 180/60/140 W and re-verified (brown body, beige trim readable).
- (f) Two runs: `sourceSha256` byte-identical, `settingsHash` identical, `exportedUtc` differs, FBX sha differs at identical size (695 948 B) — FBX is regenerated and non-deterministic (A2 B.4 confirmed); manifest upsert kept exactly one entry.
- (g) Exit 2 with `BW_RESULT {"ok": false, ..., "errors": ["usage: <script>: the following arguments are required: --out"], ...}` for all ten cases.
- (h) `probe_version.py` unchanged, passes.
- Exporter stderr during runs: FBX logged `WARNING: Baking animation because of an unsupported interpolation method: SINE` 6× (idle loop uses SINE easing; see surprise 9 — no data loss, the recipe samples every frame anyway); glTF and the renderer logged nothing; Blender's `Material.use_nodes` deprecation appeared once on the first smoke run (fixed).

## Remaining risks
- Unity-side import of this FBX recipe (scale 1, identity rotation, clip naming from the `object|stack|layer` stacks) is still unverified — same as A2; first licensed import must confirm and B1's `AssetPostprocessor` must set clip names/loop flags from the manifest.
- Validators are stricter than the §25.9 minimum (also fail on `backface culling off`, `transforms not applied`, `hidden render object`, `missing custom property`, `socket not deform/has weights`, action naming/slot/range/metadata). Intentional (§13 is binding) but B4/B5 must author to them; codes are listed below.
- `validate_exports` only checks sidecars whose `source` path equals the given `--source` (case-insensitive, normalized). If a source is moved on Q:, its exports report `missing export` until re-exported — by design, but note it.
- Preview framing uses the rest-pose bounds for every pose so views are comparable; a clip that travels > ~1 m from the origin (long lunges, boss leaps) can leave the frame. `frame_bounds()` can be given the per-pose objects if that becomes a problem.
- Turntable/contact-sheet PNGs are written by a minimal encoder (numpy + zlib); pixels are read back through `bpy.data.images` with `Non-Color` colorspace. Verified visually and by stats on 8-bit renders; 16-bit/EXR inputs are out of scope.
- `--python-expr`-style one-liners with Windows paths are fragile in this shell; every test used a script file instead. Not a pipeline risk, a testing note.
- Not verified: Workbench fallback, Vulkan backend, quadruped rigs (API is general via `build_from_spec`, no spec table yet), boss-scale bounds (validator thresholds 0.01–50 m extent, 0.01–100 object scale).
- docs.blender.org returned HTTP 403 from this sandbox; API facts below come from the installed binary's RNA (`bl_rna` descriptions — the same text the docs are generated from) and from running the code, not from the web pages.

## Shared-contract change requested
§13 addition (three optional custom-property conventions the validators/exporter already consume; B4/B5 need them written down): "Armature custom props `bw_required_clips` (comma-separated clip tokens, e.g. `idle_loop,attack`; `validate_actions` fails `missing action` for each absent `<subject>_<token>`) and `bw_mantle_count` (int, default = count of `Mantle_*` bones); mesh custom prop `bw_expected_materials` (int; `validate_scene` fails `unexpected material count` on mismatch); Action custom prop `bw_meta` (JSON string with the §25.7 keys `clip, frameRange, rootMotionPolicy ∈ none|xz|xz_y|full, movementCurve, footPlants, contactWindow, hitboxEvents, vfxEvents, soundEvents, interruptWindows`) as the on-disk carrier that `export_all.py` copies into `Docs/ASSET_MANIFEST.json`." Also note (informational, no change): A2's §D `rebuild_art.ps1`/`validate_art.ps1` templates pass `--out/--manifest/--log` and `--generated`; the implemented contract is the one given to the wrapper agent (`--category --subject --format --preview-dir` required; `--generated` is accepted and ignored by the three source validators for compatibility).

---

# 1. CLI contract as implemented (all args after `--`)

| Script | Required | Optional | Exit |
|---|---|---|---|
| `export_all.py` (blend loaded) | `--out <Generated root> --category <Category> --subject <subject> --format fbx\|glb --manifest <json>`; `--preview-dir <dir>` unless `--no-preview` | `--log <file> --no-preview --version <str> --views a,b --poses a,b --size N` | 0 / 1 source failed validation (nothing exported) / 2 / 3 |
| `validate_scene.py`, `validate_rigs.py`, `validate_actions.py` (blend loaded) | `--report <json>` | `--subject <s>` (default from `bellwrought_<subject>.blend`), `--generated <dir>` (ignored) | 0 / 1 / 2 / 3 |
| `validate_exports.py` (no blend) | `--source <blend> --exports <dir> --report <json>` | `--strict --reimport --previews <dir>` | 0 / 1 / 2 / 3 |
| `render_previews.py` (blend loaded) | `--out <dir>` | `--views front,side,rear,tq,gameplay --poses idle,anticipation,contact,recovery --turntable --size 512 --subject <s>` | 0 / 2 / 3 |
| `smoke_rig.py` (no blend) | `--out <dir>` | `--subject smoke_rig --mantle 2 --scale 1.0 --break none\|delete_socket\|zero_weight_island\|shorten_action\|missing_texture --version 0.1.0` | 0 / 2 / 3 |

Every script prints one final `BW_RESULT {"ok":bool,"script":"...","errors":[...],"outputs":[...],"exitCode":n,"seconds":s[,"warnings":[...]]}` and ends in `sys.exit(code)`; Blender propagates it (verified in bash `$?` and PowerShell `$LASTEXITCODE`). Every script logs `asset family=<x> subject=<s> version=<v> source=<path>`. Outputs: `<out>\<Category>\<subject>\sk_<subject>.fbx|.glb` (`sm_` when no armature) + `<export>.export.json`; previews `<preview-dir>\<subject>\cap_<subject>_<view>_<pose>.png`, `cap_<subject>_sheet.png`, `cap_<subject>_turntable_<yaw:03d>.png` (`render_previews.py` writes directly into `--out`). Report JSON: `{ok, script, source, subject, blender, generatedUtc, failures:[{code,message,object}], warnings:[{message,object}], checks:[{name,ok,detail}], summary}`.

# 2. Failure codes (`bw_validate.CODES`; the `code` field and the log line prefix)

§25.9 list: `missing expected object`, `missing bone/socket`, `missing action`, `duplicate root`, `zero-weight vertices`, `nonfinite bounds`, `extreme scale`, `missing texture`, `unexpected material count`, `negative scale`, `no preview`, `export older than source` (strict only; warning otherwise). §13 stale rule: `source hash mismatch`. Contract codes: `unit settings`, `scene fps`, `transforms not applied`, `hidden render object`, `backface culling off`, `missing custom property`, `socket not deform`, `socket has weights`, `action name`, `action slot`, `action frame range`, `action has no keys`, `keys outside frame range`, `missing clip metadata`, `clip metadata mismatch`, `missing export`, `sidecar schema`, `export missing bone`, `export missing action`.

# 3. Exact slotted-actions usage (Blender 5.2; runs in `bw_actions.py` / `smoke_rig.py`)

```python
act  = bpy.data.actions.new("player_vessel_attack_light_1"); act.use_fake_user = True
slot = act.slots.new(id_type='OBJECT', name=arm.name)        # slot.identifier == "OB" + arm.name
ad   = arm.animation_data or arm.animation_data_create()
ad.action = act; ad.action_slot = slot                         # both, explicitly (bw_actions.create_action)
act.use_frame_range = True; act.frame_start = 1; act.frame_end = 36; act.use_cyclic = False
scene.frame_set(14); pb = arm.pose.bones["UpperArm_R"]; pb.rotation_mode = 'XYZ'
pb.rotation_euler = (0.6, 0, -0.2); pb.keyframe_insert("rotation_euler", frame=14)   # creates layer/strip/channelbag
for layer in act.layers:                                       # NO act.fcurves in 5.2 -> bw_actions.iter_fcurves
    for strip in layer.strips:
        if strip.type == 'KEYFRAME':
            for fc in strip.channelbag(slot).fcurves:          # ActionKeyframeStrip.channelbag(slot, ensure=False)
                for kp in fc.keyframe_points: kp.interpolation = 'BEZIER'; kp.easing = 'EASE_OUT'
# swap clips on the same armature: ad.action = other; ad.action_slot = other.slots[0]  (bw_actions.assign_action)
```
RNA facts from the installed 5.2.0 binary (`Tools/blender` test `rna.py`, 2026-09-05): `Action.fcurves` **ABSENT**; `Action.slots/layers` collections; `is_action_layered` "...will always return true"; `is_action_legacy` "...Since Blender 4.4 actions are automatically updated to layered actions. This will only return true on empty actions"; `Action.use_cyclic` "intended to be used as a cycle... (enabling this does not automatically make it loop)"; `Action.fcurve_ensure_for_datablock(datablock, data_path, index, group_name)` "This action must already be assigned to the data-block. This function will also create the layer, keyframe strip, and [channelbag]"; `ActionSlots.new(id_type, name)`; `ActionSlot.identifier` "display name, prefixed by two characters determined by the slot's ID type"; `ActionKeyframeStrip.channelbag(slot, ensure=False) -> channels` "Find the ActionChannelbag for a specific Slot"; `ActionKeyframeStrip.key_insert(slot, data_path, array_index, value, time) -> success`; `ActionChannelbagFCurves.new/ensure/find/remove/clear`; `AnimData.action_slot` "The slot identifies which sub-set of the Action is considered to be for this data-block..."; `Keyframe.interpolation` ∈ CONSTANT LINEAR BEZIER SINE QUAD CUBIC QUART QUINT EXPO CIRC BACK BOUNCE ELASTIC; `Keyframe.easing` ∈ AUTO EASE_IN EASE_OUT EASE_IN_OUT. Official page URLs (not fetchable from this sandbox, HTTP 403 on 2026-09-05): `https://docs.blender.org/api/5.2/bpy.types.Action.html`, `.../bpy.types.ActionKeyframeStrip.html`, `.../bpy.types.AnimData.html`.

# 4. Blender 5.2 API surprises met while building

1. `Action.fcurves` is gone (A2 R-10 confirmed at RNA level). Everything goes through `layers[].strips[].channelbag(slot).fcurves`; `bw_actions.iter_fcurves(action, slot=None)` hides this.
2. `Material.use_nodes` prints `DeprecationWarning: expected to be removed in Blender 6.0`; new materials already have a node tree. `smoke_rig.py` only sets it when `mat.node_tree is None`.
3. `argparse` inside Blender: its default `error()` calls `sys.exit(2)` before any of our output; `bw_args._Parser` overrides `error()`/`exit()` to raise `UsageError` so the `BW_RESULT` line is still printed and the code is still 2.
4. FBX re-import names actions `<armature>|<armature>|<action>`; glTF keeps the exact action name. `validate_exports --reimport` matches by suffix. The FBX importer also flattens nothing else: all 35 bones incl. 10 deform sockets and all custom props came back.
5. `gpu.platform.*` is unavailable before a render initialises the GPU (A2); the library never touches it.
6. EEVEE headless render at 512² is ~0.14 s per frame here (20 views + sheet ≈ 3 s); the first `render` call costs ~4 s of shader compilation, so batch renders in one process (`export_all` does).
7. Standard view transform clips highlights hard; AREA light energies had to be ~5× lower than a GUI-tuned Filmic/AgX scene. Set `scene.view_settings.view_transform='Standard'` explicitly — factory default is AgX and would make renders non-comparable between machines with different defaults.
8. Bone-parented sockets as Empties also survive both exporters (A2), but the pipeline standardises on deform socket bones so `use_armature_deform_only=True` can stay on.
9. FBX natively carries only CONSTANT/LINEAR/BEZIER keys; any other `Keyframe.interpolation` (SINE, QUAD, BACK, ELASTIC…) makes io_scene_fbx 5.15 print `WARNING: Baking animation because of an unsupported interpolation method: <X>` and bake that curve. With the §13 recipe (`bake_anim=True`, `bake_anim_step=1.0`, `bake_anim_force_startend_keying=True`, `bake_anim_simplify_factor=0.0`) every curve is sampled per frame regardless, so the warning is noise, not loss — but authored easing is only "authored" inside Blender; Unity receives per-frame samples either way. glTF (`export_force_sampling=True`) behaves the same without the warning.

# 5. Scripts and functions for B4 (player/weapon) and B5 (Morrowfang)

`bw_rig`: `build_humanoid(name, scale=1.0, mantle_count=2)`, `build_from_spec(name, spec)` (for a quadruped/boss table: list of `(bone, parent, head, tail, deform, connect)`), `add_socket(arm, name, parent, head, tail)`, `remove_bone`, `expected_bones(mantle_count)`, `CORE_BONES`, `SOCKET_BONES`, `WEAPON_CHAIN_SOCKETS`, `ALL_SOCKETS`, `skinned_meshes(arm)`, `root_bones`, `socket_names_present`.
`bw_actions`: `clip_action_name(subject, clip, loop)`, `create_action(arm, name, start, end, loop)`, `assign_action`, `reset_pose`, `key_pose(arm, frame, {bone: {"location"|"rotation_euler"|"scale": ...}}, interpolation, easing)`, `set_keyframe_style`, `iter_fcurves`, `key_frame_range`, `fcurve_count`, `sample_bone_world_positions(arm, action, bone="Root")`, `make_clip_meta(...)`, `store_clip_meta(action, meta)`, `read_clip_meta`, `actions_for(arm)`, `is_loop_action`, `validate_clip_name`, `ROOT_MOTION_POLICIES`, `META_KEYS`.
`bw_export`: `FBX_SETTINGS`, `GLTF_SETTINGS`, `export_objects(arm)`, `prepare_rest_pose(arm)`, `export_fbx/export_glb/export_asset`, `sha256_file`, `settings_hash`, `exporter_versions`, `build_sidecar`, `write_sidecar`, `manifest_entry`, `update_manifest`, `load_manifest`, `default_asset_id`, `subject_from_blend`, `find_subject_armature`, `reimport(path)`.
`bw_validate`: `Report`, `pick_armature(rep, subject)`, `scene(rep, subject, arm)`, `rig(rep, arm)`, `actions(rep, arm, subject)`, `exports(rep, source, exports_dir, strict, reimport, previews_dir)`, `world_bounds(objs)`, `CODES`, thresholds `SCALE_MIN/MAX`, `DIM_MIN/MAX`, `SCENE_FPS`.
`bw_preview`: `VIEWS`, `POSES`, `setup_scene(size, samples)`, `ensure_camera`, `place_camera(cam, center, radius, yaw, pitch, fov)`, `ensure_lights(center, radius)`, `frame_bounds(objs)`, `resolve_poses(arm, poses)`, `apply_pose`, `render_views(arm, objs, subject, out_dir, views, poses, size, log)`, `render_turntable(...)`, `contact_sheet(paths, out, cols)`, `image_stats`, `image_is_trivial`, `load_rgba8`, `write_png_rgba8`.
`bw_log`: `run(script, main, log_path)`, `Logger` (`info/warn/error/output/asset_banner`), `ValidationFailure`, `PipelineFailure`, `write_json/read_json`, `EXIT_*`. `bw_args`: `make_parser`, `parse`, `csv_list`, `UsageError`.

Authoring rules the validators enforce: armature object `<subject>` with data `<subject>_rig`, `Root` at origin, single root bone, all §25.4 bones + `Mantle_01..n` + the 10 sockets (deform, unweighted); actions `<subject>_<clip>[_loop]` lowercase snake, `use_fake_user`, one OBJECT slot, explicit frame range containing every key, `bw_meta` present and consistent; scene METRIC/1.0/60 fps; meshes with applied transforms, ≥1 material and no empty slot, backface culling on, Triangulate modifier (warn), no hidden-render objects in the export set; armature props `library_id`, `pfs_forward="-Y"` (`pfs_version`, `pfs_source_sha256` are stamped by `export_all`). Reference implementation of all of it: `Tools/blender/smoke_rig.py`.
