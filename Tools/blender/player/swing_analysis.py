# Tools/blender/player/swing_analysis.py - measure what a swing actually DOES, per frame (Wave F, F-2/F-3).
# Run: blender --background --factory-startup "<bellwrought_unfinished.blend>" --python
#        Tools\blender\player\swing_analysis.py -- --out "<dir>" [--tag before] [--clips <csv>] [--plot]
#
# Heft is a claim about VELOCITY, so it is measured, not asserted. For every attack clip this samples
# the rig at 60 Hz and reports, per frame:
#   tipSpeed      m/s of the virtual weapon tip (Weapon_R head + its +Y axis x the weapon's wpn_tip
#                 reach). This is what the player watches; the hand barely moves by comparison.
#   tipAccel      m/s^2 of the same point (first difference of tipSpeed x 60).
#   angRate       deg/s the blade axis turns.
#   pelvisPitch   deg - how much the HIPS are in the swing (F-3: a maul is swung from the hips).
#   rootZ         m - the gather/brace.
# and per clip:
#   railFraction  the F-2 number. Fraction of the frames INSIDE the strike (wind-up hold -> contact
#                 end) whose tip speed equals the previous frame's to within 2% of the strike peak,
#                 i.e. frames sitting on a constant-velocity rail. A LINEAR strike is a square wave -
#                 two dead holds and two constant-velocity ramps - so this is high; a strike that
#                 accelerates out of the load and decelerates into contact spends almost no frame at
#                 a constant speed, so it is low. (Coefficient of variation does NOT measure this: the
#                 dead holds alone give a linear strike a CV of 0.5-1.7.)
#   strikeAccelRms  RMS tip acceleration across the same window, m/s^2. Zero inside a linear segment.
#   keyCount      keyframes on the right hand's IK target (how many poses carry the swing).
#   interp        census of (interpolation, easing) over every keyframe of the action.
#   entryMatch    max bone-rotation delta (deg) and Hand_R travel (m) between this clip's frame 0 and
#                 the resting pose of the clip it is actually entered FROM. The 150/170/97 deg hand
#                 snaps fixed in fix wave 2 live here; this is the regression guard on them.
# The census matters because Blender IGNORES `easing` for BEZIER and LINEAR (verified on 5.2.0: a
# BEZIER key reads identically under AUTO / EASE_IN / EASE_OUT / EASE_IN_OUT), so a key written
# "BEZIER EASE_OUT" is a symmetric auto-bezier, not a deceleration. Only the easing interpolation
# types (SINE, QUAD, CUBIC, QUART, QUINT, EXPO, CIRC, BACK...) honour it.
#
# Writes <out>/swing_<tag>.json and, with --plot, <out>/swing_<tag>_<group>.png line plots.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_clips, bw_export, bw_log, bw_preview, check_blender_version  # noqa: E402

SCRIPT = "swing_analysis"

# wpn_tip distance along the blade from the grip, per weapon (Tools/blender/weapons/build_weapons.py SPEC)
TIP_REACH = {"vigil": 1.35, "maul": 1.55, "glaive": 1.75}
SOCKET = "Weapon_R"

# the plot groups: one PNG per group, one line per clip
PLOT_GROUPS = {
    "heavies": ["unfinished_vigil_heavy", "unfinished_maul_heavy", "unfinished_glaive_heavy"],
    "light3": ["unfinished_vigil_light_03", "unfinished_maul_light_03", "unfinished_glaive_light_03"],
    "charged": ["unfinished_vigil_heavy_charged", "unfinished_maul_heavy_charged", "unfinished_glaive_heavy_charged"],
}
LINE_RGB = [(255, 214, 102), (255, 120, 96), (124, 214, 255), (170, 255, 170)]


# ---- sampling ----------------------------------------------------------------------------------

def sample_clip(arm, act, reach):
    """Per-frame measurements of one action. Returns dict of lists indexed by frame 0..ticks."""
    scene = bpy.context.scene
    bw_actions.assign_action(arm, act)
    s, e = int(act.frame_start), int(act.frame_end)
    tip, hand, ax, pelvis_pitch, root_z = [], [], [], [], []
    local = []
    for f in range(s, e + 1):
        scene.frame_set(f)
        bpy.context.view_layer.update()
        m = arm.matrix_world @ arm.pose.bones[SOCKET].matrix
        head = m.translation.copy()
        axis = (m.to_3x3() @ Vector((0.0, 1.0, 0.0))).normalized()
        tip.append(head + axis * reach)
        hand.append(head)
        ax.append(axis)
        # root-relative, because root motion is stripped at export: this is the frame the hit-shape
        # bake and the runtime both work in
        rinv = (arm.matrix_world @ arm.pose.bones["Root"].matrix).inverted()
        local.append((rinv @ head, (rinv.to_3x3() @ axis).normalized()))
        pb = arm.pose.bones["Pelvis"]
        pelvis_pitch.append(math.degrees(pb.matrix_basis.to_euler("XYZ").x))
        root_z.append((arm.matrix_world @ arm.pose.bones["Root"].matrix).translation.z)
    n = len(tip)

    def speed(points):
        out = [0.0] * n
        for i in range(1, n):
            out[i] = (points[i] - points[i - 1]).length * 60.0
        if n > 1:
            out[0] = out[1]
        return out

    tip_speed = speed(tip)
    hand_speed = speed(hand)
    ang = [0.0] * n
    for i in range(1, n):
        d = max(-1.0, min(1.0, ax[i].dot(ax[i - 1])))
        ang[i] = math.degrees(math.acos(d)) * 60.0
    if n > 1:
        ang[0] = ang[1]
    accel = [0.0] * n
    for i in range(1, n):
        accel[i] = (tip_speed[i] - tip_speed[i - 1]) * 60.0
    return {"tipSpeed": tip_speed, "handSpeed": hand_speed, "angRate": ang, "tipAccel": accel,
            "pelvisPitch": pelvis_pitch, "rootZ": root_z, "_local": local}


def interp_census(act):
    counts = {}
    for fc in bw_actions.iter_fcurves(act):
        if '"Mantle_' in fc.data_path or fc.data_path.endswith(".influence"):
            continue
        for kp in fc.keyframe_points:
            k = "%s/%s" % (kp.interpolation, kp.easing)
            counts[k] = counts.get(k, 0) + 1
    return dict(sorted(counts.items()))


def hand_key_frames(act):
    """Frames keyed on the right hand's IK target - the poses that actually carry the swing."""
    frames = set()
    for fc in bw_actions.iter_fcurves(act):
        if 'pose.bones["IK_Hand_R"]' not in fc.data_path:
            continue
        for kp in fc.keyframe_points:
            frames.add(int(round(kp.co[0])))
    return sorted(frames)


def cv(vals):
    vals = [v for v in vals]
    if len(vals) < 2:
        return 0.0
    mean = sum(vals) / len(vals)
    if mean <= 1e-9:
        return 0.0
    var = sum((v - mean) ** 2 for v in vals) / len(vals)
    return math.sqrt(var) / mean


def rail_fraction(speeds, tol=0.02):
    """Fraction of interior frames whose speed matches the previous frame's to within `tol` of the
    window peak - frames riding a constant-velocity rail (a LINEAR segment, or a dead hold)."""
    if len(speeds) < 3:
        return 0.0
    peak = max(speeds)
    if peak <= 1e-9:
        return 1.0
    flat = sum(1 for i in range(1, len(speeds)) if abs(speeds[i] - speeds[i - 1]) <= tol * peak)
    return flat / float(len(speeds) - 1)


def rms(vals):
    if not vals:
        return 0.0
    return math.sqrt(sum(v * v for v in vals) / len(vals))


# ---- entry-pose matching (regression guard on the fix-wave-2 hand snaps) ------------------------
# A clip's frame 0 must match the pose it is actually entered FROM, or a runtime cross-fade absorbs
# the difference as a snap. The entry source mirrors unfinished_anim.ENTRY_ARCHETYPE.
ENTRY_SOURCE = {
    "unfinished_vigil_art_deflect_cut": ("unfinished_vigil_art_stance_loop", 0),
    "unfinished_vigil_art_timeout_cut": ("unfinished_vigil_art_stance_loop", 0),
    "unfinished_vigil_heavy_charged": ("unfinished_vigil_charged_hold_loop", 0),
    "unfinished_maul_heavy_charged": ("unfinished_maul_charged_hold_loop", 0),
    "unfinished_glaive_heavy_charged": ("unfinished_glaive_charged_hold_loop", 0),
    # hand-offs between authored clips: the second opens on the first's last frame
    "unfinished_glaive_art_recover": ("unfinished_glaive_art_part_03", -1),
    "unfinished_maul_art_land": ("unfinished_maul_art_leap", -1),
}


def pose_snapshot(arm, act, frame):
    """{bone: matrix RELATIVE TO Root} at `frame` of `act` (frame < 0 counts back from frame_end).
    Root-relative, because a clip whose rootMotionPolicy strips planar travel is cross-faded in the
    frame the motor puts the character in - comparing world matrices would score the leap's own 4 m
    of authored travel as a 4 m snap."""
    scene = bpy.context.scene
    bw_actions.assign_action(arm, act)
    f = int(act.frame_end) + 1 + int(frame) if frame < 0 else int(act.frame_start) + int(frame)
    scene.frame_set(f)
    bpy.context.view_layer.update()
    root = (arm.matrix_world @ arm.pose.bones["Root"].matrix).copy()
    inv = root.inverted()
    return {pb.name: (inv @ (arm.matrix_world @ pb.matrix)).copy() for pb in arm.pose.bones}


def pose_delta(a, b, skip=("Mantle_01", "Mantle_02", "Mantle_03", "Mantle_04")):
    """(max bone rotation delta in degrees, that bone, Hand_R travel in metres, top-3 bones).
    The mantle is excluded from the worst-bone figure: it is baked secondary motion whose whole job
    is to lag, so it legitimately differs between the end of one clip and the start of the next."""
    ranked = []
    for name, ma in a.items():
        mb = b.get(name)
        if mb is None or name in skip:
            continue
        q = ma.to_quaternion().rotation_difference(mb.to_quaternion())
        deg = abs(math.degrees(q.angle))
        ranked.append((min(deg, 360.0 - deg), name))
    ranked.sort(reverse=True)
    worst, worst_bone = ranked[0] if ranked else (0.0, None)
    hand = (a["Hand_R"].translation - b["Hand_R"].translation).length if "Hand_R" in a and "Hand_R" in b else 0.0
    return round(worst, 2), worst_bone, round(hand, 4), [(n, round(d, 2)) for d, n in ranked[:3]]


# ---- plotting (numpy raster; no matplotlib inside Blender) --------------------------------------

def _plot(path, series, title, ylabel, marks=None, w=900, h=420, pad=62):
    import numpy as np

    img = np.zeros((h, w, 4), dtype=np.uint8)
    img[:, :] = (22, 24, 30, 255)
    x0, y0, x1, y1 = pad, 18, w - 14, h - pad + 10
    img[y1, x0:x1] = (110, 116, 130, 255)
    img[y0:y1, x0] = (110, 116, 130, 255)
    xmax = max(1, max(len(v) for _n, v in series) - 1)
    ymax = max(1e-6, max(max(v) for _n, v in series)) * 1.10
    for gy in range(1, 5):
        yy = int(y1 - (y1 - y0) * gy / 5.0)
        img[yy, x0:x1] = (46, 50, 60, 255)

    def px(i, v):
        return (int(x0 + (x1 - x0) * i / float(xmax)), int(y1 - (y1 - y0) * min(v, ymax) / ymax))

    for mi, m in enumerate(marks or []):
        name, frame, rgb = m
        xx = int(x0 + (x1 - x0) * frame / float(xmax))
        if x0 <= xx < x1:
            img[y0:y1:3, xx] = rgb + (255,)
    for si, (_name, vals) in enumerate(series):
        rgb = LINE_RGB[si % len(LINE_RGB)]
        for i in range(1, len(vals)):
            ax, ay = px(i - 1, vals[i - 1])
            bx, by = px(i, vals[i])
            steps = max(abs(bx - ax), abs(by - ay), 1)
            for t in range(steps + 1):
                xx = int(ax + (bx - ax) * t / steps)
                yy = int(ay + (by - ay) * t / steps)
                for dy in (-1, 0, 1):
                    if y0 <= yy + dy < y1 and x0 <= xx < x1:
                        img[yy + dy, xx] = rgb + (255,)
    # legend swatches (text is not rasterizable here; the JSON carries the names in series order)
    for si, (_name, _v) in enumerate(series):
        rgb = LINE_RGB[si % len(LINE_RGB)]
        img[22 + si * 14:32 + si * 14, x1 - 56:x1 - 8] = rgb + (255,)
    bw_preview.write_png_rgba8(path, img)
    return {"path": path, "title": title, "ylabel": ylabel, "xMaxFrames": xmax,
            "yMax": round(ymax, 3), "seriesOrder": [n for n, _v in series],
            "swatchRgb": [LINE_RGB[i % len(LINE_RGB)] for i in range(len(series))]}


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "measure per-frame swing velocity of the player's attack clips")
    p.add_argument("--out", required=True)
    p.add_argument("--tag", default="now")
    p.add_argument("--clips", default="attacks", help="attacks | all | comma list of action names")
    p.add_argument("--plot", action="store_true")
    a = bw_args.parse(p)
    subject = bw_clips.SUBJECT
    arm = bw_export.find_subject_armature(subject)
    if arm is None:
        raise bw_log.PipelineFailure("armature %r not found" % subject)
    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)

    by_name = {}
    for row in bw_clips.PLAYER_ATTACKS:
        by_name[bw_clips.clip_name(row["clip"], row["weapon"], row["clip"].endswith("_loop"))] = row
    acts = bw_actions.actions_for(arm)
    if a.clips == "attacks":
        acts = [x for x in acts if x.name in by_name and not bw_actions.is_loop_action(x)]
    elif a.clips != "all":
        wanted = set(bw_args.csv_list(a.clips))
        acts = [x for x in acts if x.name in wanted]

    rows = {}
    for act in acts:
        row = by_name.get(act.name)
        weapon = (bw_actions.read_clip_meta(act) or {}).get("weapon") or "vigil"
        meta = bw_actions.read_clip_meta(act) or {}
        s = sample_clip(arm, act, TIP_REACH.get(weapon, 1.35))
        cwin = meta.get("contactWindow")
        windup = meta.get("windupTick")
        c0, c1 = (int(cwin[0]), int(cwin[1])) if cwin else (None, None)
        strike, strike_acc = [], []
        if c0 is not None:
            lo = int(windup) if windup is not None else max(0, c0 - 4)
            strike = s["tipSpeed"][lo:c1 + 1]
            strike_acc = s["tipAccel"][lo + 1:c1 + 1]
        keys = hand_key_frames(act)
        rows[act.name] = {
            "attackId": meta.get("attackId"), "weapon": weapon,
            "ticks": int(act.frame_end - act.frame_start), "windupTick": windup, "contactWindow": cwin,
            "keyFrames": keys, "keyCount": len(keys),
            "interp": interp_census(act),
            "peakTipSpeed": round(max(s["tipSpeed"]), 3),
            "peakStrikeTipSpeed": round(max(strike), 3) if strike else None,
            "tipSpeedAtC0": round(s["tipSpeed"][c0], 3) if c0 is not None else None,
            "peakTipAccel": round(max(s["tipAccel"]), 2),
            "minTipAccel": round(min(s["tipAccel"]), 2),
            "peakAngRate": round(max(s["angRate"]), 1),
            "strikeSpeedCv": round(cv(strike), 4),
            "railFraction": round(rail_fraction(strike), 4),
            "strikeAccelRms": round(rms(strike_acc), 2),
            "pelvisPitchRange": round(max(s["pelvisPitch"]) - min(s["pelvisPitch"]), 2),
            "rootZRange": round(max(s["rootZ"]) - min(s["rootZ"]), 4),
            "series": {k: [round(x, 4) for x in v] for k, v in s.items() if k != "_local"},
        }
        if c0 is not None and c0 < len(s["_local"]):
            # root-relative weapon grip and tip AT the contact tick: what HitShapeBaker samples, so a
            # before/after difference here is how far the baked capsules would be from the new blade
            g, axis = s["_local"][c0]
            rows[act.name]["gripAtC0"] = [round(v, 4) for v in g]
            rows[act.name]["tipAtC0"] = [round(v, 4) for v in (g + axis * TIP_REACH.get(weapon, 1.35))]
        log.info("%-40s keys=%2d peakStrike=%6.2f m/s  rail=%.2f  accelRms=%7.1f  pelvis=%5.1f deg"
                 % (act.name, len(keys), max(strike) if strike else 0.0, rail_fraction(strike),
                    rms(strike_acc), rows[act.name]["pelvisPitchRange"]))

    # entry-pose matching: every attack against the clip it is actually entered from
    acts_by_name = {x.name: x for x in bw_actions.actions_for(arm)}
    entries = {}
    for name in sorted(rows):
        weapon = rows[name]["weapon"]
        src_name, src_frame = ENTRY_SOURCE.get(name, (bw_clips.clip_name("idle_loop", weapon, True), 0))
        src = acts_by_name.get(src_name)
        dst = acts_by_name.get(name)
        if src is None or dst is None:
            continue
        deg, bone, hand, top = pose_delta(pose_snapshot(arm, dst, 0), pose_snapshot(arm, src, src_frame))
        entries[name] = {"from": src_name, "fromFrame": src_frame, "maxBoneDeg": deg, "worstBone": bone,
                         "handRMetres": hand, "top3": top}
    worst = sorted(entries.items(), key=lambda kv: -kv[1]["maxBoneDeg"])[:5]
    for n, e in worst:
        log.info("entry %-40s <- %-38s %6.2f deg (%s) hand %.4f m" % (n, e["from"], e["maxBoneDeg"], e["worstBone"], e["handRMetres"]))

    plots = []
    if a.plot:
        for group, names in sorted(PLOT_GROUPS.items()):
            have = [n for n in names if n in rows]
            if not have:
                continue
            for metric, label in (("tipSpeed", "weapon tip speed (m/s)"), ("angRate", "blade angular rate (deg/s)")):
                series = [(n, rows[n]["series"][metric]) for n in have]
                marks = []
                for n in have:
                    cwin = rows[n]["contactWindow"]
                    if cwin:
                        marks.append((n + ":c0", int(cwin[0]), (90, 96, 110)))
                path = os.path.join(out, "swing_%s_%s_%s.png" % (a.tag, group, metric))
                plots.append(_plot(path, series, "%s - %s" % (group, metric), label, marks))
                log.output(path)
    bw_actions.reset_pose(arm)

    doc = {"schema": "bellwrought.swing-analysis/1", "tag": a.tag, "subject": subject,
           "blend": bpy.data.filepath, "blender": bpy.app.version_string,
           "tipReach": TIP_REACH, "clips": rows, "entryMatch": entries, "plots": plots}
    jpath = os.path.join(out, "swing_%s.json" % a.tag)
    bw_log.write_json(jpath, doc)
    log.output(jpath)
    log.info("analysed %d clip(s)" % len(rows))
    return 0


bw_log.run(SCRIPT, main)
