# Tools/blender/player/render_heft.py - the same phase of a swing, side by side (Wave F, F-2/F-3).
# Run: blender --background --factory-startup "<bellwrought_unfinished.blend>" --python
#        Tools\blender\player\render_heft.py -- --out "<dir>" --tag after
#        [--clips unfinished_vigil_heavy,unfinished_maul_heavy,unfinished_glaive_heavy]
#        [--phases stance,gather,load,release,contact,through,end,follow]
#        [--views gameplay,side] [--size 320] [--weapons "Q:\PFS-Media\source\weapons"]
#
# Heft is a visual claim, so it has to be looked at. render_previews.py --clips already makes a strip
# per clip, but it reframes the camera per clip, which is exactly what a side-by-side must not do:
# three weapons cannot be compared at matching phase points through three different lenses. This rig
# frames ONCE, from the armature's REST pose, so every tile in a sheet - and every tile of a "before"
# run against an "after" run of the same script - is the same camera at the same scale, and a
# difference in the picture is a difference in the pose.
#
# Phases are resolved from each clip's own s25.7 metadata, so "contact" is the catalog's first active
# tick on every weapon even though the three windows are 8, 11 and 12 ticks long and start 29, 41 and
# 26 ticks in. That is the whole point: matching PHASE, not matching frame number.
#
# Writes <out>/heft_<tag>_<view>.png (rows = clips, columns = phases) and the tiles under
# <out>/_frames/. Effects do not exist here: this is the rig, three lights and a grey world.
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_export, bw_log, bw_preview, check_blender_version  # noqa: E402

SCRIPT = "render_heft"
DEFAULT_CLIPS = "unfinished_vigil_heavy,unfinished_maul_heavy,unfinished_glaive_heavy"
DEFAULT_PHASES = "stance,gather,load,release,contact,through,end,follow"


def phase_frame(meta, start, end, phase):
    """The frame of one named phase, from the clip's own contact window and wind-up tick."""
    cw = meta.get("contactWindow")
    c0 = int(cw[0]) if cw else start + (end - start) // 3
    c1 = int(cw[1]) if cw else c0
    wu = int(meta["windupTick"]) if meta.get("windupTick") is not None else max(start, c0 - 4)
    table = {
        "stance": start,
        "gather": start + int(round((wu - start) * 0.45)),
        "load": wu,
        "release": wu + max(1, int(round((c0 - wu) * 0.5))),
        "contact": c0,
        "through": (c0 + c1) // 2,
        "end": c1,
        "follow": min(end, c1 + max(2, int(round((end - c1) * 0.25)))),
        "settle": max(start, end - 1),
    }
    if phase not in table:
        raise bw_args.UsageError("unknown phase %r (choices: %s)" % (phase, ", ".join(sorted(table))))
    return max(start, min(end, table[phase]))


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "render matching phase points of several swings on one camera")
    p.add_argument("--out", required=True)
    p.add_argument("--tag", default="now")
    p.add_argument("--clips", default=DEFAULT_CLIPS)
    p.add_argument("--phases", default=DEFAULT_PHASES)
    p.add_argument("--views", default="gameplay,side")
    p.add_argument("--size", type=int, default=320)
    p.add_argument("--radius-scale", dest="radius_scale", type=float, default=1.85,
                   help="rest-pose radius x this = the framed radius; a swing reaches further than a stance")
    p.add_argument("--weapons", default="Q:\\PFS-Media\\source\\weapons")
    a = bw_args.parse(p)
    subject = bw_export.subject_from_blend(bpy.data.filepath)
    arm = bw_export.find_subject_armature(subject)
    if arm is None:
        raise bw_log.PipelineFailure("armature %r not found" % subject)
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)

    names = bw_args.csv_list(a.clips)
    phases = bw_args.csv_list(a.phases)
    views = bw_args.csv_list(a.views)
    by_name = {x.name: x for x in bw_actions.actions_for(arm)}
    acts = []
    for n in names:
        if n not in by_name:
            raise bw_args.UsageError("clip %r not in this .blend" % n)
        acts.append(by_name[n])

    bw_preview.setup_scene(a.size)
    cam = bw_preview.ensure_camera()
    attached = bw_preview.attach_weapons(arm, os.path.abspath(a.weapons), log=log) if a.weapons else {}
    # Frame once, on the REST pose, so the camera is a constant of the SCRIPT and not of the content.
    bw_actions.reset_pose(arm)
    bpy.context.scene.frame_set(0)
    bpy.context.view_layer.update()
    base = [o for o in bw_export.export_objects(arm) if o.type == "MESH" and not o.name.startswith(bw_preview.ATTACH_PREFIX)]
    center, radius = bw_preview.frame_bounds(base)
    radius = radius * float(a.radius_scale)
    bw_preview.ensure_lights(center, radius)
    log.info("camera framed on rest pose: center=%s radius=%.3f (x%.2f)"
             % (tuple(round(v, 3) for v in center), radius, a.radius_scale))

    produced = []
    index = {}
    for view in views:
        if view not in bw_preview.VIEWS:
            raise bw_args.UsageError("unknown view %r (choices: %s)" % (view, ", ".join(bw_preview.VIEWS)))
        yaw, pitch, fov = bw_preview.VIEWS[view]
        bw_preview.place_camera(cam, center, radius, yaw, pitch, fov, margin=1.0)
        tiles = []
        for act in acts:
            meta = bw_actions.read_clip_meta(act) or {}
            if attached:
                bw_preview.show_weapon(attached, bw_preview.weapon_token_for(act))
            s, e = int(act.frame_start), int(act.frame_end)
            row = []
            for ph in phases:
                f = phase_frame(meta, s, e, ph)
                bw_preview.apply_pose(arm, act, f)
                path = os.path.join(out, "_frames", "heft_%s_%s_%s_%s_f%03d.png" % (a.tag, view, act.name, ph, f))
                bw_preview.render_still(path)
                tiles.append(path)
                row.append({"phase": ph, "frame": f, "path": path})
            index.setdefault(view, {})[act.name] = row
            log.info("%-8s %-40s %s" % (view, act.name, ", ".join("%s=f%d" % (r["phase"], r["frame"]) for r in row)))
        sheet = bw_preview.contact_sheet(tiles, os.path.join(out, "heft_%s_%s.png" % (a.tag, view)), len(phases))
        produced.append(sheet)
        log.output(sheet)
    bw_actions.reset_pose(arm)

    bad = [q for q in produced if bw_preview.image_is_trivial(q)]
    if bad:
        raise bw_log.PipelineFailure("blank or too-small sheet(s): %s" % bad)
    jpath = os.path.join(out, "heft_%s_index.json" % a.tag)
    bw_log.write_json(jpath, {"schema": "bellwrought.heft-sheet/1", "tag": a.tag, "blend": bpy.data.filepath,
                              "clips": names, "phases": phases, "views": views, "size": a.size,
                              "camera": {"center": [round(v, 4) for v in center], "radius": round(radius, 4),
                                         "restFramed": True}, "tiles": index})
    log.output(jpath)
    log.info("rendered %d sheet(s)" % len(produced))
    return 0


bw_log.run(SCRIPT, main)
