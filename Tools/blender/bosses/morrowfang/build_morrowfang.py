# Tools/blender/bosses/morrowfang/build_morrowfang.py - generate the Morrowfang .blend source (C3).
# Run: blender --background --factory-startup --python Tools\blender\bosses\morrowfang\build_morrowfang.py --
#        --out "Q:\PFS-Media\source\bosses" [--version 0.1.0] [--no-anim] [--clips a,b] [--report <json>]
# Writes <out>\bellwrought_morrowfang\bellwrought_morrowfang.blend with the quadruped rig, the body,
# the packed atlas and every slotted action from morrowfang_clips.inventory(). Deterministic: seeded
# noise, no RNG in the poses, sorted iteration; re-running yields identical actions and metadata.
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(os.path.dirname(HERE)))   # Tools/blender  (bw_pipeline)
sys.path.insert(0, HERE)

import bpy  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_export, bw_log, bw_mesh, bw_rig, check_blender_version  # noqa: E402
import morrowfang_body  # noqa: E402
import morrowfang_clips  # noqa: E402
import morrowfang_rig  # noqa: E402

SCRIPT = "build_morrowfang"
SUBJECT = morrowfang_clips.SUBJECT
LIBRARY_ID = morrowfang_rig.LIBRARY_ID
ATLAS_SEED = 3140


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "generate the Morrowfang .blend source")
    p.add_argument("--out", required=True, help="Q:\\PFS-Media\\source\\bosses")
    p.add_argument("--version", dest="version", default="0.1.0")
    p.add_argument("--no-anim", dest="no_anim", action="store_true", help="rig + body only (look-dev)")
    p.add_argument("--clips", default="all", help="all | comma list of action names / clip tokens to author")
    p.add_argument("--report", default=None, help="optional JSON with per-clip authoring stats")
    a = bw_args.parse(p)
    log.asset_banner("bosses", SUBJECT, a.version)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    assert len(scn.objects) == 0, "scene not empty after read_factory_settings(use_empty=True)"
    scn.unit_settings.system = "METRIC"
    scn.unit_settings.scale_length = 1.0
    scn.render.fps = 60
    scn.render.fps_base = 1.0
    scn.frame_start, scn.frame_end = 0, 330

    # ---- rig ----
    arm = morrowfang_rig.build_rig(SUBJECT)
    arm["library_id"] = LIBRARY_ID
    arm["pfs_forward"] = "-Y"
    arm["pfs_version"] = a.version
    arm[bw_export.CLIPS_JSON_PROP] = "%s/clips.json" % SUBJECT
    expected = bw_rig.expected_bones_for(arm)
    present = set(bw_rig.bone_names(arm.data))
    missing = [b for b in expected if b not in present]
    if missing:
        raise bw_log.PipelineFailure("rig is missing contract bones: %s" % missing)
    non_deform_sockets = [s for s in morrowfang_rig.SOCKETS if not arm.data.bones[s].use_deform]
    if non_deform_sockets:
        raise bw_log.PipelineFailure("sockets must be deform bones or the exporters drop them: %s" % non_deform_sockets)
    cons = morrowfang_rig.add_helpers(arm)
    for k, (_con, ang, err) in sorted(cons.items()):
        log.info("constraint %s pole_angle=%.3f rest_error=%s" % (k, ang, None if err is None else round(err, 4)))
    log.info("rig %s bones=%d deform=%d sockets=%d" % (arm.name, len(arm.data.bones),
                                                       len(bw_rig.deform_bone_names(arm.data)), len(morrowfang_rig.SOCKETS)))

    # ---- body + atlas + materials ----
    pm = bw_mesh.PartBuilder(SUBJECT, atlas_size=1024, atlas_cells=4)
    morrowfang_body.build_body(pm)
    pixels = bw_mesh.paint_atlas(pm.atlas, seed=ATLAS_SEED)
    img = bw_mesh.make_image("t_%s_bc" % SUBJECT, pixels)
    mats = morrowfang_body.materials_for(SUBJECT, pm, img)
    body = pm.finalize(SUBJECT + "_body", arm, mats, library_id=LIBRARY_ID)
    st = bw_mesh.mesh_stats(body)
    log.info("body %s verts=%d tris=%d bounds=%s materials=%s cells=%d parts=%d"
             % (body.name, st["verts"], st["tris"], st["bounds"], sorted(pm.mat_ids), len(pm.atlas.cells), len(pm.parts)))
    zero = sum(1 for v in body.data.vertices if sum(g.weight for g in v.groups) <= 1e-6)
    if zero:
        raise bw_log.PipelineFailure("%d zero-weight vertices" % zero)
    for s in morrowfang_rig.SOCKETS:
        vg = body.vertex_groups.get(s)
        if vg is not None:
            raise bw_log.PipelineFailure("socket %r is used as a skinning group; sockets carry no weights" % s)

    # ---- clips ----
    report = {"subject": SUBJECT, "version": a.version, "mesh": st,
              "palette": morrowfang_body.palette_luminance(),
              "silhouette": morrowfang_body.silhouette_targets(), "clips": []}
    if not a.no_anim:
        import morrowfang_anim

        wanted = None if a.clips == "all" else set(bw_args.csv_list(a.clips))
        report["clips"] = morrowfang_anim.author_all(arm, log, wanted)
        names = sorted(x.name for x in bw_actions.actions_for(arm))
        required = [n for n, _t, _l, _k, _a in morrowfang_clips.inventory()]
        if wanted is None:
            missing_clips = [n for n in required if n not in names]
            if missing_clips:
                raise bw_log.PipelineFailure("inventory clips not authored: %s" % missing_clips)
            arm["bw_required_clips"] = ",".join(morrowfang_clips.required_clip_tokens())
        log.info("actions %d" % len(names))
        # The default state is idle_loop, and the .blend opens on it. The player art shipped a defect
        # where the animator booted into the death clip; the boss makes the intended default explicit
        # in three places: the saved file's active action, clips.json `defaultClip`, and the sidecar.
        idle = bpy.data.actions.get(morrowfang_clips.clip_name("idle_loop", True))
        if idle is None:
            raise bw_log.PipelineFailure("the default clip %r was not authored" % morrowfang_clips.clip_name("idle_loop", True))
        bw_actions.reset_pose(arm)
        bw_actions.assign_action(arm, idle)
    arm["bw_clips_extra"] = json.dumps(clips_extra(arm), sort_keys=True) if not a.no_anim else "{}"
    scn.frame_set(0)

    # ---- save ----
    out_dir = os.path.join(os.path.abspath(a.out), "bellwrought_" + SUBJECT)
    os.makedirs(out_dir, exist_ok=True)
    blend = os.path.join(out_dir, "bellwrought_%s.blend" % SUBJECT)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    if not os.path.isfile(blend) or os.path.getsize(blend) == 0:
        raise bw_log.PipelineFailure("blend not written: %s" % blend)
    log.output(blend)
    if a.report:
        bw_log.write_json(a.report, report)
        log.output(a.report)
    log.info("summary bones=%d actions=%d verts=%d tris=%d blend_bytes=%d"
             % (len(arm.data.bones), len(bpy.data.actions), st["verts"], st["tris"], os.path.getsize(blend)))
    return 0


def clips_extra(arm):
    """Static facts the boss framework (C2) needs beside the clip rows; merged into clips.json."""
    import morrowfang_anim

    body = {c: s for c, s, _l, _k, _n in morrowfang_clips.BODY_CLIPS}
    loco = {}
    for clip, metres in sorted(morrowfang_clips.STRIDE.items()):
        loco[clip] = {"metresPerCycle": metres,
                      "metresPerSecond": round(metres / body[clip], 3),
                      "seconds": body[clip]}
    return {
        "defaultClip": morrowfang_clips.clip_name("idle_loop", True),
        "defaultClipNote": "the encounter's resting state; every state machine boots here, never into death",
        "rig": morrowfang_rig.socket_contract(arm),
        "locomotion": {
            "rule": "clips are authored in place; scale playback by (motor speed / metresPerSecond) to kill foot slide",
            "baseMoveSpeed": morrowfang_clips.BASE_MOVE_SPEED,
            "clips": loco,
        },
        "entryArchetypes": {
            "rule": "D-021: a clip's frame 0 is its entry pose and matches the pose it is entered from "
                    "(tolerance 1 deg / 0.01 m on the exported FBX)",
            "default": morrowfang_clips.ENTRY_DEFAULT,
            "exceptions": dict(sorted(morrowfang_clips.ENTRY_ARCHETYPE.items())),
            "poses": sorted(morrowfang_anim.ENTRY_POSES),
        },
        "attacks": {a["attackId"]: {
            "clip": a["action"],
            "phase": a["phase"],
            "tellTick": a["tellTick"],
            "contactWindows": a["contactWindows"],
            "recoveryStartTick": a["recoveryStartTick"],
            "ticks": a["ticks"],
            "punishWindow": [a["recoveryStartTick"], a["ticks"]],
            "hitChains": morrowfang_anim.HIT_CHAINS_FOR.get(a["attackId"], []),
            "exitPose": morrowfang_anim.STEPS[a["clip"]][2],
            "timingSource": a["source"],
        } for a in morrowfang_clips.ATTACKS},
        "attackTimingAuthority": "Assets/Bellwrought/Data/Bosses/Morrowfang/morrowfang-attacks.json (C2); "
                                 "clip name, tell, active windows and clip length are read from it, never re-derived",
        "breakPunishSeconds": morrowfang_clips.BREAK_PUNISH_SECONDS,
        "skinnedMesh": {
            "object": SUBJECT + "_body",
            "note": "single skinned mesh with an Armature modifier; if the Animator is ever disabled at "
                    "runtime, set SkinnedMeshRenderer.updateWhenOffscreen = true or the bounds go stale "
                    "and the boss vanishes mid-attack (the weapon-mesh defect from Wave B)",
        },
    }


bw_log.run(SCRIPT, main)
