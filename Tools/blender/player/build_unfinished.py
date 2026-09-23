# Tools/blender/player/build_unfinished.py - generate The Unfinished (player) .blend source (B4, F1-04).
# Run: blender --background --factory-startup --python Tools/blender/player/build_unfinished.py --
#        --out "Q:\PFS-Media\source\characters" [--version 0.1.0] [--no-anim] [--clips a,b] [--report <json>]
# Writes <out>\bellwrought_unfinished\bellwrought_unfinished.blend with the rig, the body, the packed
# atlas and every slotted action (bw_pipeline.bw_clips inventory). Deterministic: seeded noise, no RNG
# in the poses, sorted iteration; re-running yields identical actions/metadata (clips.json byte-identical).
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_clips, bw_export, bw_log, bw_mesh, bw_rig, check_blender_version  # noqa: E402
import unfinished_body  # noqa: E402
import unfinished_rig  # noqa: E402

SCRIPT = "build_unfinished"
SUBJECT = bw_clips.SUBJECT
LIBRARY_ID = "char.unfinished"


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "generate The Unfinished .blend source")
    p.add_argument("--out", required=True, help="Q:\\PFS-Media\\source\\characters")
    p.add_argument("--version", dest="version", default="0.1.0")
    p.add_argument("--no-anim", dest="no_anim", action="store_true", help="rig + body only (look-dev)")
    p.add_argument("--clips", default="all", help="all | comma list of action names/clip tokens to author")
    p.add_argument("--report", default=None, help="optional JSON with per-clip authoring stats")
    a = bw_args.parse(p)
    log.asset_banner("characters", SUBJECT, a.version)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    assert len(scn.objects) == 0, "scene not empty after read_factory_settings(use_empty=True)"
    scn.unit_settings.system = "METRIC"
    scn.unit_settings.scale_length = 1.0
    scn.render.fps = 60
    scn.render.fps_base = 1.0
    scn.frame_start, scn.frame_end = 0, 120

    # rig
    arm = unfinished_rig.build_rig(SUBJECT)
    arm["library_id"] = LIBRARY_ID
    arm["pfs_forward"] = "-Y"
    arm["pfs_version"] = a.version
    arm[bw_export.CLIPS_JSON_PROP] = "clips.json"
    expected = bw_rig.expected_bones_for(arm)
    present = set(bw_rig.bone_names(arm.data))
    missing = [b for b in expected if b not in present]
    if missing:
        raise bw_log.PipelineFailure("rig is missing contract bones: %s" % missing)
    cons = unfinished_rig.add_helpers(arm)
    for k, (con, ang, err) in sorted(cons.items()):
        log.info("constraint %s pole_angle=%.3f rest_error=%s" % (k, ang, None if err is None else round(err, 4)))
    log.info("rig %s bones=%d deform=%d sockets=%s" % (arm.name, len(arm.data.bones), len(bw_rig.deform_bone_names(arm.data)),
                                                       ",".join(bw_rig.socket_names_present(arm.data))))

    # body + atlas + materials
    pm = bw_mesh.PartBuilder(SUBJECT, atlas_size=1024, atlas_cells=4)
    unfinished_body.build_body(pm)
    pixels = bw_mesh.paint_atlas(pm.atlas, seed=1085)
    img = bw_mesh.make_image("t_%s_bc" % SUBJECT, pixels)
    mats = unfinished_body.materials_for(SUBJECT, pm, img)
    body = pm.finalize(SUBJECT + "_body", arm, mats, library_id=LIBRARY_ID)
    st = bw_mesh.mesh_stats(body)
    log.info("body %s verts=%d tris=%d bounds=%s materials=%s cells=%s parts=%d" % (
        body.name, st["verts"], st["tris"], st["bounds"], sorted(pm.mat_ids), sorted(pm.atlas.cells), len(pm.parts)))
    zero = sum(1 for v in body.data.vertices if sum(g.weight for g in v.groups) <= 1e-6)
    if zero:
        raise bw_log.PipelineFailure("%d zero-weight vertices" % zero)

    # clips
    report = {"subject": SUBJECT, "version": a.version, "clips": []}
    if not a.no_anim:
        import unfinished_anim

        wanted = None if a.clips == "all" else set(bw_args.csv_list(a.clips))
        report["clips"] = unfinished_anim.author_all(arm, log, wanted)
        names = sorted(x.name for x in bw_actions.actions_for(arm))
        required = [n for n, _t, _l, _w, _a in bw_clips.inventory()]
        if wanted is None:
            missing_clips = [n for n in required if n not in names]
            if missing_clips:
                raise bw_log.PipelineFailure("inventory clips not authored: %s" % missing_clips)
            arm["bw_required_clips"] = ",".join(n[len(SUBJECT) + 1:] for n in required)
        log.info("actions %d" % len(names))
        # idle first so previews and the saved file open on the combat idle
        idle = bpy.data.actions.get(bw_clips.clip_name("idle_loop", None, True)) or bpy.data.actions.get(names[0])
        bw_actions.reset_pose(arm)
        bw_actions.assign_action(arm, idle)
    arm["bw_clips_extra"] = json.dumps(unfinished_anim_extra(), sort_keys=True) if not a.no_anim else "{}"
    scn.frame_set(0)

    out_dir = os.path.join(os.path.abspath(a.out), "bellwrought_" + SUBJECT)
    os.makedirs(out_dir, exist_ok=True)
    blend = os.path.join(out_dir, "bellwrought_%s.blend" % SUBJECT)
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 backups beside the source (generated, re-runnable)
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    if not os.path.isfile(blend) or os.path.getsize(blend) == 0:
        raise bw_log.PipelineFailure("blend not written: %s" % blend)
    log.output(blend)
    if a.report:
        bw_log.write_json(a.report, report)
        log.output(a.report)
    log.info("summary bones=%d actions=%d verts=%d tris=%d blend_bytes=%d" % (
        len(arm.data.bones), len(bpy.data.actions), st["verts"], st["tris"], os.path.getsize(blend)))
    return 0


def unfinished_anim_extra():
    """Static facts B2 needs next to the clip rows (merged into clips.json by export_all)."""
    import unfinished_anim

    walk_t = dict((c, t) for c, t, _l, _n in bw_clips.SHARED_CLIPS)
    return {
        "attach": {
            "socket": "Weapon_R",
            "rule": "align the weapon rig's wpn_root bone frame to Weapon_R (identity local transform); both point along the blade (Blender -Y at rest, roll 0)",
            "secondGrip": {k.lower(): v for k, v in unfinished_rig.SECOND_GRIP.items()},
        },
        "sharedClipPolicy": "shared body clips are authored with the one-hand Vigil carry; the Animator masks the upper body from the per-weapon idle for Maul/Glaive (A3 s9)",
        "locomotion": {
            "rule": "clips are in place; scale playback rate by (motor speed / speedMetresPerSecond of the clip) to avoid foot slide",
            "walkMetersPerCycle": unfinished_anim.WALK_STRIDE["n"],
            "walkSpeedMetresPerSecond": round(unfinished_anim.WALK_STRIDE["n"] / (walk_t["walk_n_loop"] / 60.0), 3),
            "runMetersPerCycle": unfinished_anim.RUN_STRIDE,
            "runSpeedMetresPerSecond": round(unfinished_anim.RUN_STRIDE / (walk_t["run_loop"] / 60.0), 3),
        },
        # J1 (Wave J): both rows come from unfinished_anim's mirrors of attacks.json now, not from
        # bw_clips' older pair. travelMetres was 3.35 against a runtime 2.58 and the i-frame pair was
        # Wave F's [10, 23] against a runtime [0, 26]; a delivered inventory that disagrees with the
        # data it describes is worse than no inventory. bw_clips.DODGE_IFRAMES / HEAL_EVENT_TICK are
        # now unreferenced - root to retire them (see Docs/WaveJ/J1_ROLL.md, shared-contract request).
        "dodge": {"travelMetres": 2.58, "iFrames": list(unfinished_anim.DODGE_IFRAME_TICKS),
                  "lateCancelTick": bw_clips.ticks(bw_clips.BASELINE["dodge"]),
                  "revolutionDegrees": unfinished_anim.ROLL_REVOLUTION_DEGREES,
                  "revolutionEndTick": unfinished_anim.DODGE_TRAVEL_END_TICKS},
        "heal": {"applicationTick": unfinished_anim.HEAL_APPLY_TICK},
        "attackIds": {a["attackId"]: bw_clips.clip_name(a["clip"], a["weapon"], a["clip"].endswith("_loop")) for a in bw_clips.PLAYER_ATTACKS},
        "aliases": dict(sorted(bw_clips.ALIASES.items())),
    }


bw_log.run(SCRIPT, main)
