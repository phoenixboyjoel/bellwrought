# Tools/blender/bosses/morrowfang/entry_check.py - D-021 clip entry-pose measurement (C3).
# Run: blender --background --factory-startup --python Tools\blender\bosses\morrowfang\entry_check.py --
#        --fbx "Assets\Bellwrought\Art\Generated\Bosses\morrowfang\sk_morrowfang.fbx" --json "<out.json>"
#        [--deg-tolerance 1.0] [--metre-tolerance 0.01]
#
# D-021: "a clip's frame 0 is its ENTRY pose and must match the pose the clip is actually entered
# from, not the idle stance by default ... Tolerance: frame 0 within 1 deg of local bone rotation and
# 0.01 m of local translation of its entry pose, measured on the exported FBX's baked F-curves."
#
# This imports the EXPORTED FBX into a fresh session (so it measures the baked curves Unity will get,
# not the IK-driven .blend rig), then for every clip compares frame 0 against the reference frame of
# the clip that hands it that pose. The reference frames are declared in ENTRY_REFERENCE below, one
# entry per archetype in morrowfang_clips.ENTRY_ARCHETYPE, plus `idle` for everything else.
#
# Exit: 0 every clip inside tolerance, 1 one or more outside, 2 usage, 3 import failure.
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(os.path.dirname(HERE)))
sys.path.insert(0, HERE)

import bpy  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_log, check_blender_version  # noqa: E402
import morrowfang_clips as MC  # noqa: E402

SCRIPT = "entry_check"

# archetype -> (clip that HOLDS the pose, how to pick its frame)
#   "last"        the clip's final frame
#   ("tick", n)   an absolute tick
#   ("contact", i, "start"|"end")  a bound of the i-th contact window
ENTRY_REFERENCE = {
    "idle": ("idle_loop", ("tick", 0)),
    "dormant": ("dormant_loop", ("tick", 0)),
    # every hand-off between the steps of a branch: the reference is the LAST frame of the step that
    # hands over, which is the frame the next step is actually cut in from
    "rake_end": ("rake_bite_delay_rake", "last"),
    "toll_ring_end": ("collar_toll_ring_one", "last"),
    "pounce_land": ("twin_pounce_first", "last"),
    "circle_run": ("chain_reversal_arc", "last"),
    "rush_impact": ("shoulder_rush", ("contact", 0, "end")),
    "p2_settle": ("phase_transition", "last"),
    "break_down": ("break_enter", "last"),
    # `blend` clips are cross-faded, never cut, so they are held to their own LOOP SEAM instead:
    # frame 0 must equal the clip's own last frame within the same tolerance.
    "blend": ("__self__", "last"),
}

# The chain is BAKED secondary motion (a spring-damper follower over the collar anchor's velocity),
# so two clips baked independently never agree link-for-link to a degree, exactly as the player's
# mantle does not. It is reported separately and does not gate, the same call B4 made for Mantle_*.
SECONDARY_PREFIXES = ("Chain_",)


def resolve_reference_frame(clip, how, action_frames):
    lo, hi = action_frames
    if how == "last":
        return int(hi)
    kind = how[0]
    if kind == "tick":
        n = how[1]
        if n is None:
            return int(lo + MC.ATTACK_BY_CLIP[clip]["tellTick"])
        return int(lo + n)
    if kind == "contact":
        a, b = MC.ATTACK_BY_CLIP[clip]["contactWindows"][how[1]]
        return int(lo + (a if how[2] == "start" else b))
    raise ValueError(how)


def import_fbx(path):
    before = set(o.name for o in bpy.data.objects)
    res = bpy.ops.import_scene.fbx(filepath=path, use_custom_props=True, use_anim=True,
                                   automatic_bone_orientation=False)
    if "FINISHED" not in res:
        raise bw_log.PipelineFailure("import of %s returned %s" % (path, res))
    arms = [o for o in bpy.data.objects if o.name not in before and o.type == "ARMATURE"]
    if not arms:
        raise bw_log.PipelineFailure("no armature in %s" % path)
    return arms[0]


def action_for(clip_action_name):
    """The imported action for `<subject>_<clip>`; FBX importers prefix with '<object>|'."""
    a = bpy.data.actions.get(clip_action_name)
    if a is not None:
        return a
    for act in bpy.data.actions:
        n = act.name
        if n == clip_action_name or n.endswith("|" + clip_action_name) or n.split("|")[-1] == clip_action_name:
            return act
    return None


def sample_pose(arm, act, frame):
    """{bone: (Quaternion local rotation, Vector local translation)} at `frame` of `act`.

    matrix_basis is the pose transform in the bone's own rest frame - exactly the local rotation and
    local translation D-021 names, and what the baked FBX curves drive."""
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    if len(act.slots):
        ad.action_slot = act.slots[0]
    bpy.context.scene.frame_set(int(frame))
    bpy.context.view_layer.update()
    out = {}
    for pb in arm.pose.bones:
        m = pb.matrix_basis
        out[pb.name] = (m.to_quaternion(), m.to_translation())
    return out


def is_secondary(bone):
    return any(bone.startswith(p) for p in SECONDARY_PREFIXES)


def compare(a, b, secondary=False):
    """(max degrees, bone, max metres, bone) over the body bones, or over the baked secondary chain
    when `secondary` is set."""
    import math

    worst_deg, worst_deg_bone = 0.0, None
    worst_m, worst_m_bone = 0.0, None
    for name, (qa, ta) in sorted(a.items()):
        if name not in b or is_secondary(name) != secondary:
            continue
        qb, tb = b[name]
        d = math.degrees(qa.rotation_difference(qb).angle)
        if d > worst_deg:
            worst_deg, worst_deg_bone = d, name
        m = (ta - tb).length
        if m > worst_m:
            worst_m, worst_m_bone = m, name
    return worst_deg, worst_deg_bone, worst_m, worst_m_bone


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "measure D-021 clip entry poses on an exported Morrowfang FBX")
    p.add_argument("--fbx", required=True)
    p.add_argument("--json", default=None)
    p.add_argument("--deg-tolerance", dest="deg_tol", type=float, default=1.0)
    p.add_argument("--metre-tolerance", dest="m_tol", type=float, default=0.01)
    a = bw_args.parse(p)
    if not os.path.isfile(a.fbx):
        raise bw_args.UsageError("no such FBX: %s" % a.fbx)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 60
    arm = import_fbx(os.path.abspath(a.fbx))
    log.asset_banner("entry", MC.SUBJECT, None, a.fbx)
    log.info("imported armature %r bones=%d actions=%d" % (arm.name, len(arm.data.bones), len(bpy.data.actions)))

    def key_range(act):
        """The action's real first/last keyed frame. The FBX importer does not set use_frame_range, so
        act.frame_start/frame_end come back as 0/0 and the first pass silently sampled every 'last
        frame' reference at frame 0 (which is what made break_loop read 290 deg out)."""
        kr = bw_actions.key_frame_range(act)
        return (int(kr[0]), int(kr[1])) if kr else (0, 0)

    # cache each reference pose once
    refs = {}
    for arch, (clip, how) in sorted(ENTRY_REFERENCE.items()):
        if clip == "__self__":
            continue
        loop = any(c == clip and l for c, _s, l, _k, _n in MC.BODY_CLIPS)
        name = MC.clip_name(clip, loop)
        act = action_for(name)
        if act is None:
            raise bw_log.PipelineFailure("reference clip %r not found in the FBX" % name)
        f = resolve_reference_frame(clip, how, key_range(act))
        refs[arch] = {"clip": name, "frame": f, "pose": sample_pose(arm, act, f)}
        log.info("reference %-12s <- %-32s frame %d" % (arch, name, f))

    rows, failures = [], []
    for name, ticks, loop, kind, atk in MC.inventory():
        act = action_for(name)
        if act is None:
            failures.append("missing action %s in the FBX" % name)
            continue
        clip = name[len(MC.SUBJECT) + 1:]
        arch = MC.entry_of(clip, atk["attackId"] if atk else None)
        lo, hi = key_range(act)
        if arch == "blend":
            ref = {"clip": name + " (own last frame)", "frame": hi, "pose": sample_pose(arm, act, hi)}
        else:
            ref = refs[arch]
            if ref["clip"] == name:            # a clip is never its own reference
                rows.append({"clip": name, "entry": arch, "reference": "self", "degrees": 0.0,
                             "metres": 0.0, "secondaryDegrees": 0.0, "ok": True, "kind": kind})
                continue
        pose0 = sample_pose(arm, act, lo)
        deg, dbone, met, mbone = compare(pose0, ref["pose"])
        sdeg, sbone, _sm, _smb = compare(pose0, ref["pose"], secondary=True)
        good = deg <= a.deg_tol + 1e-9 and met <= a.m_tol + 1e-9
        rows.append({"clip": name, "kind": kind, "entry": arch, "reference": ref["clip"],
                     "referenceFrame": ref["frame"], "degrees": round(deg, 4), "worstRotationBone": dbone,
                     "metres": round(met, 5), "worstTranslationBone": mbone,
                     "secondaryDegrees": round(sdeg, 4), "worstSecondaryBone": sbone, "ok": good})
        if not good:
            failures.append("%s entry=%s off by %.3f deg (%s) / %.4f m (%s)" % (name, arch, deg, dbone, met, mbone))
        log.info("%-36s entry=%-12s body %7.3f deg (%-14s) %8.5f m (%-14s) chain %6.2f deg  %s"
                 % (name, arch, deg, dbone, met, mbone, sdeg, "OK" if good else "FAIL"))

    worst = max(rows, key=lambda r: r["degrees"]) if rows else None
    summary = {"fbx": os.path.abspath(a.fbx), "subject": MC.SUBJECT,
               "tolerance": {"degrees": a.deg_tol, "metres": a.m_tol},
               "gatedBones": "all bones except the baked secondary chain (%s)" % ", ".join(SECONDARY_PREFIXES),
               "clips": len(rows), "failures": len(failures),
               "worstDegrees": worst["degrees"] if worst else 0.0,
               "worstClip": worst["clip"] if worst else None,
               "worstMetres": max((r["metres"] for r in rows), default=0.0),
               "worstSecondaryDegrees": max((r.get("secondaryDegrees", 0.0) for r in rows), default=0.0),
               "rows": sorted(rows, key=lambda r: -r["degrees"])}
    if a.json:
        bw_log.write_json(a.json, summary)
        log.output(a.json)
    log.info("D-021: %d clip(s), %d outside tolerance, worst body %.3f deg / %.5f m; worst baked chain %.2f deg"
             % (len(rows), len(failures), summary["worstDegrees"], summary["worstMetres"],
                summary["worstSecondaryDegrees"]))
    if failures:
        raise bw_log.ValidationFailure("entry poses outside D-021 tolerance", failures)
    return 0


bw_log.run(SCRIPT, main)
