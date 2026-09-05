# Tools/blender/render_previews.py - EEVEE headless preview renders + contact sheet (spec s25.8).
# Run: blender --background --factory-startup "<source.blend>" --python Tools/blender/render_previews.py --
#        --out "<dir>" [--views front,side,rear,tq,gameplay] [--poses idle,anticipation,contact,recovery]
#        [--turntable] [--size 512]
# Writes cap_<subject>_<view>_<pose>.png, cap_<subject>_sheet.png, cap_<subject>_turntable_<yaw>.png into --out.
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402

from bw_pipeline import bw_args, bw_export, bw_log, bw_preview, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "render_previews"


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "render preview views/poses of a BELLWROUGHT source")
    p.add_argument("--out", required=True)
    p.add_argument("--views", default=",".join(bw_preview.VIEWS.keys()))
    p.add_argument("--poses", default=",".join(bw_preview.POSES))
    p.add_argument("--turntable", action="store_true")
    p.add_argument("--size", type=int, default=512)
    p.add_argument("--subject", default=None)
    # B4 additions: per-clip beat strips (+ index sheet) and preview-only weapon attachment
    p.add_argument("--clips", default="none", help="none | all | comma list of clip tokens or action names")
    p.add_argument("--strip-views", dest="strip_views", default="gameplay,side")
    p.add_argument("--strip-size", dest="strip_size", type=int, default=256)
    p.add_argument("--attach-weapons", dest="attach_weapons", default=None,
                   help="Q:\\PFS-Media\\source\\weapons: append bellwrought_<weapon>.blend meshes onto Weapon_R for the renders")
    p.add_argument("--default-weapon", dest="default_weapon", default="vigil", choices=list(bw_preview.WEAPON_TOKEN_SUBJECT))
    p.add_argument("--no-views", dest="no_views", action="store_true", help="skip the standard view x pose sheet")
    a = bw_args.parse(p)
    source = bpy.data.filepath
    if not source:
        raise bw_args.UsageError("no .blend loaded: pass the source file before --python")
    if a.size < 64 or a.size > 4096:
        raise bw_args.UsageError("--size must be within 64..4096")
    subject = a.subject or bw_validate.resolve_subject(source)
    arm = bw_export.find_subject_armature(subject)
    if arm is None and bw_export.all_armatures():
        raise bw_log.PipelineFailure("armature %r not found (armatures: %s)" % (subject, [o.name for o in bw_export.all_armatures()]))
    log.asset_banner("preview", subject, arm.get("pfs_version") if arm is not None else None, source)
    objs = bw_export.export_objects(arm)
    if not objs:
        raise bw_log.PipelineFailure("nothing to render: no export objects")
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)
    attached = {}
    if a.attach_weapons and arm is not None:
        attached = bw_preview.attach_weapons(arm, os.path.abspath(a.attach_weapons), log=log)
        bw_preview.show_weapon(attached, a.default_weapon)
        objs = bw_export.export_objects(arm)   # now includes the visible attached weapon
    produced = []
    if not a.no_views:
        views = bw_args.csv_list(a.views)
        poses = bw_args.csv_list(a.poses)
        paths, cols = bw_preview.render_views(arm, objs, subject, out, views, poses, a.size, log)
        sheet = bw_preview.contact_sheet(paths, os.path.join(out, "cap_%s_sheet.png" % subject), cols)
        log.output(sheet)
        produced += paths + [sheet]
    if a.turntable:
        produced += bw_preview.render_turntable(arm, objs, subject, out, 30, a.size, log=log)
    if a.clips != "none" and arm is not None:
        from bw_pipeline import bw_actions

        acts = bw_actions.actions_for(arm)
        if a.clips != "all":
            wanted = set(bw_args.csv_list(a.clips))
            acts = [x for x in acts if x.name in wanted or bw_actions.clip_name_of(x, subject) in wanted]
            if not acts:
                raise bw_args.UsageError("--clips matched no action (have %s)" % [x.name for x in bw_actions.actions_for(arm)])
        base_objs = [o for o in bw_export.export_objects(arm) if not o.name.startswith(bw_preview.ATTACH_PREFIX)]
        produced += bw_preview.render_clip_strips(arm, base_objs, subject, out, acts, bw_args.csv_list(a.strip_views),
                                                  a.strip_size, log, attached or None, a.default_weapon)
    bad = [q for q in produced if bw_preview.image_is_trivial(q)]
    if bad:
        raise bw_log.PipelineFailure("blank or too-small preview(s): %s" % bad)
    log.info("rendered %d image(s) into %s" % (len(produced), out))
    return 0


bw_log.run(SCRIPT, main)
