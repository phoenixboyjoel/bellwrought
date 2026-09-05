"""bw_preview - EEVEE headless preview renders (spec s25.8) with deterministic file names.

Views (yaw around +Z measured from the character's front, i.e. camera on the -Y side at yaw 0;
pitch = elevation; fov = horizontal degrees):
  front 0/10/35, side 90/10/35 (camera on the character's LEFT, +X), rear 180/10/35,
  tq 45/15/35 (three-quarter), gameplay 45/52/28 (the fixed 2.5D gameplay camera).
Poses idle | anticipation | contact | recovery are resolved from the actions' s25.7 metadata.
Files: cap_<subject>_<view>_<pose>.png, cap_<subject>_sheet.png (contact sheet),
       cap_<subject>_turntable_<yaw:03d>.png (every 30 deg, idle pose).
Neutral 3-point AREA light, mid-grey world, Standard view transform (no AgX look) so pixel values
are comparable between runs.
"""

import math
import os
import struct
import zlib

import bpy
from mathutils import Matrix, Vector

from . import bw_actions, bw_log, bw_validate

VIEWS = {
    "front": (0.0, 10.0, 35.0),
    "side": (90.0, 10.0, 35.0),
    "rear": (180.0, 10.0, 35.0),
    "tq": (45.0, 15.0, 35.0),
    "gameplay": (45.0, 52.0, 28.0),
}
POSES = ("idle", "anticipation", "contact", "recovery")
PREVIEW_OBJ_PREFIX = "BW_PREVIEW_"


# ---- scene setup ------------------------------------------------------------------------------

def _get_or_new(name, data_new, obj_kind):
    ob = bpy.data.objects.get(PREVIEW_OBJ_PREFIX + name)
    if ob is None:
        data = data_new(PREVIEW_OBJ_PREFIX + name)
        ob = bpy.data.objects.new(PREVIEW_OBJ_PREFIX + name, data)
        bpy.context.scene.collection.objects.link(ob)
    ob.hide_render = False
    return ob


def setup_scene(size=512, samples=16):
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_EEVEE"
    scn.eevee.taa_render_samples = int(samples)
    scn.render.resolution_x = int(size)
    scn.render.resolution_y = int(size)
    scn.render.resolution_percentage = 100
    scn.render.image_settings.file_format = "PNG"
    scn.render.image_settings.color_mode = "RGBA"
    scn.render.image_settings.color_depth = "8"
    scn.render.film_transparent = False
    scn.render.use_motion_blur = False
    scn.view_settings.view_transform = "Standard"
    scn.view_settings.look = "None"
    if scn.world is None:
        scn.world = bpy.data.worlds.get(PREVIEW_OBJ_PREFIX + "World") or bpy.data.worlds.new(PREVIEW_OBJ_PREFIX + "World")
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (0.18, 0.18, 0.20, 1.0)
        bg.inputs[1].default_value = 1.0
    return scn


def _dir_from(yaw_deg, pitch_deg):
    yaw = math.radians(yaw_deg)
    pitch = math.radians(pitch_deg)
    return Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch)))


def _aim(ob, target):
    fwd = (Vector(target) - ob.location).normalized()
    ob.rotation_euler = fwd.to_track_quat("-Z", "Y").to_euler()


def ensure_camera():
    cam = _get_or_new("Camera", bpy.data.cameras.new, "CAMERA")
    bpy.context.scene.camera = cam
    return cam


def place_camera(cam, center, radius, yaw_deg, pitch_deg, fov_deg, margin=1.15):
    cam.data.type = "PERSP"
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.lens_unit = "FOV"
    cam.data.angle = math.radians(fov_deg)
    dist = (radius * margin) / math.sin(math.radians(fov_deg) / 2.0)
    cam.location = Vector(center) + _dir_from(yaw_deg, pitch_deg) * dist
    _aim(cam, center)
    cam.data.clip_start = max(0.01, dist * 0.05)
    cam.data.clip_end = dist * 4.0 + radius * 4.0
    return dist


def ensure_lights(center, radius):
    """Neutral 3-point: key (front-left, high), fill (front-right, low, soft), rim (rear)."""
    # energies are watts at 3 m and scale with distance^2; tuned so a 0.55-albedo material reads
    # mid-tone under the Standard view transform (first pass at 1000/350/600 W clipped to white)
    spec = {
        "Key": (-40.0, 45.0, 180.0, 2.0),
        "Fill": (60.0, 20.0, 60.0, 3.0),
        "Rim": (160.0, 40.0, 140.0, 1.5),
    }
    dist = max(3.0, radius * 3.0)
    lights = []
    for name, (yaw, pitch, energy, size) in spec.items():
        ob = _get_or_new("Light" + name, lambda n: bpy.data.lights.new(n, "AREA"), "LIGHT")
        ob.data.type = "AREA"
        ob.data.energy = energy * (dist / 3.0) ** 2
        ob.data.size = size
        ob.data.color = (1.0, 1.0, 1.0)
        ob.location = Vector(center) + _dir_from(yaw, pitch) * dist
        _aim(ob, center)
        lights.append(ob)
    return lights


def frame_bounds(objs):
    b = bw_validate.world_bounds(objs)
    if b is None:
        return Vector((0, 0, 0.9)), 1.2
    lo, hi = b
    center = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2))
    radius = max(0.05, (Vector(hi) - Vector(lo)).length / 2.0)
    return center, radius


# ---- poses ------------------------------------------------------------------------------------

def resolve_poses(arm, poses):
    """{pose: (action|None, frame)} from clip metadata.
    idle -> the loop action containing 'idle' (else any loop, else first action) at frame_start;
    attack poses -> first non-loop action with a contactWindow (else first non-loop action):
    anticipation = just before contact, contact = contact start, recovery = midway after contact."""
    acts = bw_actions.actions_for(arm) if arm is not None else []
    loops = [a for a in acts if bw_actions.is_loop_action(a)]
    idle = next((a for a in loops if "idle" in a.name), loops[0] if loops else (acts[0] if acts else None))
    non_loop = [a for a in acts if not bw_actions.is_loop_action(a)]
    attack = next((a for a in non_loop if (bw_actions.read_clip_meta(a) or {}).get("contactWindow")), non_loop[0] if non_loop else None)
    out = {}
    for p in poses:
        if p == "idle":
            out[p] = (idle, int(idle.frame_start) if idle else 1)
            continue
        if attack is None:
            out[p] = (idle, int(idle.frame_start) if idle else 1)
            continue
        s, e = int(attack.frame_start), int(attack.frame_end)
        cw = (bw_actions.read_clip_meta(attack) or {}).get("contactWindow")
        if cw:
            c0, c1 = int(cw[0]), int(cw[1])
        else:
            c0, c1 = s + (e - s) // 2, s + (e - s) // 2
        if p == "anticipation":
            out[p] = (attack, max(s, c0 - max(1, (c0 - s) // 3)))
        elif p == "contact":
            out[p] = (attack, c0)
        elif p == "recovery":
            out[p] = (attack, min(e, c1 + max(1, (e - c1) // 2)))
        else:
            raise bw_log.PipelineFailure("unknown pose %r (choices: %s)" % (p, ", ".join(POSES)))
    return out


def apply_pose(arm, action, frame):
    if arm is None:
        bpy.context.scene.frame_set(int(frame))
        return
    if action is not None:
        bw_actions.assign_action(arm, action)
    bpy.context.scene.frame_set(int(frame))
    bpy.context.view_layer.update()


# ---- rendering -------------------------------------------------------------------------------

def render_still(path):
    scn = bpy.context.scene
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    scn.render.filepath = path
    res = bpy.ops.render.render(write_still=True)
    if "FINISHED" not in res or not os.path.isfile(path) or os.path.getsize(path) == 0:
        raise bw_log.PipelineFailure("render failed: %s -> %s" % (res, path))
    return path


def view_filename(subject, view, pose):
    return "cap_%s_%s_%s.png" % (subject, view, pose)


def render_views(arm, export_objs, subject, out_dir, views=None, poses=None, size=512, log=None):
    """Render every view x pose. Returns ordered list of PNG paths (row-major: pose rows, view
    columns) suitable for contact_sheet()."""
    views = list(views or VIEWS.keys())
    poses = list(poses or POSES)
    for v in views:
        if v not in VIEWS:
            raise bw_log.PipelineFailure("unknown view %r (choices: %s)" % (v, ", ".join(VIEWS)))
    setup_scene(size)
    cam = ensure_camera()
    resolved = resolve_poses(arm, poses)
    # Frame on the rest pose so every view/pose shares one camera per view (comparable sheets).
    if arm is not None:
        bw_actions.reset_pose(arm)
    center, radius = frame_bounds([o for o in export_objs if o.type == "MESH"] or export_objs)
    ensure_lights(center, radius)
    paths = []
    for pose in poses:
        action, frame = resolved[pose]
        apply_pose(arm, action, frame)
        if log:
            log.info("pose %s -> action=%s frame=%d" % (pose, action.name if action else None, frame))
        for view in views:
            yaw, pitch, fov = VIEWS[view]
            place_camera(cam, center, radius, yaw, pitch, fov)
            p = os.path.join(out_dir, view_filename(subject, view, pose))
            render_still(p)
            if log:
                log.output(p)
            paths.append(p)
    if arm is not None:
        bw_actions.reset_pose(arm)
    return paths, len(views)


def render_turntable(arm, export_objs, subject, out_dir, step_deg=30, size=512, pitch=12.0, fov=35.0, log=None):
    setup_scene(size)
    cam = ensure_camera()
    resolved = resolve_poses(arm, ["idle"])
    action, frame = resolved["idle"]
    if arm is not None:
        bw_actions.reset_pose(arm)
    center, radius = frame_bounds([o for o in export_objs if o.type == "MESH"] or export_objs)
    ensure_lights(center, radius)
    apply_pose(arm, action, frame)
    paths = []
    yaw = 0
    while yaw < 360:
        place_camera(cam, center, radius, float(yaw), pitch, fov)
        p = os.path.join(out_dir, "cap_%s_turntable_%03d.png" % (subject, yaw))
        render_still(p)
        if log:
            log.output(p)
        paths.append(p)
        yaw += int(step_deg)
    if arm is not None:
        bw_actions.reset_pose(arm)
    return paths


# ---- per-clip strips + weapon attach (B4 addition, 2026-09-05) --------------------------------

WEAPON_TOKEN_SUBJECT = {"vigil": "vigil_blade", "maul": "grave_maul", "glaive": "thorn_glaive"}
ATTACH_PREFIX = "BW_ATTACH_"


def attach_weapon(arm, weapon_blend, weapon_subject, socket="Weapon_R"):
    """Append `<weapon_subject>_mesh` from another .blend and bone-parent it to `socket` so that the
    weapon rig's `wpn_root` frame coincides with the socket's frame (the attach contract). Preview
    only - never part of an export set (export_all does not call this). Returns the mesh object."""
    mesh_name = weapon_subject + "_mesh"
    with bpy.data.libraries.load(weapon_blend, link=False) as (src, dst):
        dst.objects = [n for n in src.objects if n in (mesh_name, weapon_subject)]
    mesh_ob = None
    warm = None
    for ob in dst.objects:
        if ob is None:
            continue
        if ob.type == "MESH":
            mesh_ob = ob
        elif ob.type == "ARMATURE":
            warm = ob
    if mesh_ob is None:
        raise bw_log.PipelineFailure("weapon mesh %r not found in %s" % (mesh_name, weapon_blend))
    r_wpn = warm.data.bones["wpn_root"].matrix_local.to_3x3() if (warm is not None and "wpn_root" in warm.data.bones) else None
    for m in list(mesh_ob.modifiers):
        if m.type == "ARMATURE":
            mesh_ob.modifiers.remove(m)
    mesh_ob.name = ATTACH_PREFIX + weapon_subject
    bpy.context.scene.collection.objects.link(mesh_ob)
    if warm is not None:
        bpy.data.objects.remove(warm)
    bw_actions.reset_pose(arm)
    bpy.context.scene.frame_set(bpy.context.scene.frame_current)
    bpy.context.view_layer.update()
    pb = arm.pose.bones[socket]
    bone = arm.data.bones[socket]
    r_sock = bone.matrix_local.to_3x3()
    rot = (r_sock @ r_wpn.inverted()) if r_wpn is not None else Matrix.Identity(3)
    world_rest = Matrix.Translation(arm.matrix_world @ Vector(bone.head_local)) @ rot.to_4x4()
    parent_eff = arm.matrix_world @ pb.matrix @ Matrix.Translation((0.0, pb.length, 0.0))
    mesh_ob.parent = arm
    mesh_ob.parent_type = "BONE"
    mesh_ob.parent_bone = socket
    mesh_ob.matrix_parent_inverse = parent_eff.inverted()
    mesh_ob.matrix_basis = world_rest
    mesh_ob["bw_attach_weapon"] = weapon_subject
    return mesh_ob


def attach_weapons(arm, weapons_dir, subjects=None, log=None):
    """Attach every available weapon (hidden); show_weapon() picks one per render."""
    out = {}
    for token, subj in WEAPON_TOKEN_SUBJECT.items():
        if subjects and subj not in subjects:
            continue
        blend = os.path.join(weapons_dir, "bellwrought_" + subj, "bellwrought_%s.blend" % subj)
        if not os.path.isfile(blend):
            if log:
                log.warn("weapon source not found, not attached: %s" % blend)
            continue
        ob = attach_weapon(arm, blend, subj)
        ob.hide_render = True
        ob.hide_viewport = False
        out[token] = ob
        if log:
            log.info("attached %s to Weapon_R (preview only)" % subj)
    return out


def show_weapon(attached, token):
    for t, ob in attached.items():
        ob.hide_render = (t != token)
    return attached.get(token)


def weapon_token_for(action, default="vigil"):
    meta = bw_actions.read_clip_meta(action) or {}
    w = meta.get("weapon")
    if w:
        return w
    return default


def clip_strip_frames(act, count=7):
    """Frames that show the four readability beats (s11.8): start, anticipation, contact start, contact
    mid, contact end, recovery, end. Without a contact window: `count` evenly spaced frames."""
    s, e = int(act.frame_start), int(act.frame_end)
    meta = bw_actions.read_clip_meta(act) or {}
    cw = meta.get("contactWindow")
    if cw and int(cw[1]) > int(cw[0]):
        c0, c1 = int(cw[0]), int(cw[1])
        frames = [s, max(s, c0 - max(2, (c0 - s) // 3)), c0, (c0 + c1) // 2, c1, min(e, c1 + max(1, (e - c1) // 2)), e]
    else:
        frames = [s + int(round((e - s) * i / float(max(1, count - 1)))) for i in range(count)]
    out = []
    for f in frames:
        if f not in out:
            out.append(f)
    return out


def frame_bounds_over(arm, objs, action, frames):
    """Union of the mesh bounds over `frames` of `action` (clips that travel stay in frame)."""
    lo = [math.inf] * 3
    hi = [-math.inf] * 3
    meshes = [o for o in objs if o.type == "MESH" and not o.hide_render]
    for f in frames:
        apply_pose(arm, action, f)
        b = bw_validate.world_bounds(meshes)
        if b is None:
            continue
        for i in range(3):
            lo[i] = min(lo[i], b[0][i])
            hi[i] = max(hi[i], b[1][i])
    if not all(math.isfinite(v) for v in lo + hi):
        return frame_bounds(meshes)
    center = Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, (lo[2] + hi[2]) / 2))
    radius = max(0.05, (Vector(hi) - Vector(lo)).length / 2.0)
    return center, radius


def render_clip_strips(arm, objs, subject, out_dir, actions, views=("gameplay", "side"), size=256, log=None,
                       attached=None, default_weapon="vigil", index_cols=8):
    """Per clip: rows = views, columns = beats -> cap_<subject>_clip_<clip>.png. Plus one index sheet
    cap_<subject>_clips_index.png (gameplay contact/mid frame of every clip). Returns [paths]."""
    setup_scene(size)
    cam = ensure_camera()
    produced = []
    index_tiles = []
    for act in actions:
        token = weapon_token_for(act, default_weapon)
        if attached:
            show_weapon(attached, token)
        frames = clip_strip_frames(act)
        vis = [o for o in objs if not o.hide_render] + ([attached[token]] if attached and token in attached else [])
        center, radius = frame_bounds_over(arm, vis, act, frames)
        ensure_lights(center, radius)
        paths = []
        clip_token = bw_actions.clip_name_of(act, subject)
        for vi, view in enumerate(views):
            yaw, pitch, fov = VIEWS[view]
            place_camera(cam, center, radius, yaw, pitch, fov, margin=1.05)
            for f in frames:
                apply_pose(arm, act, f)
                p = os.path.join(out_dir, "_frames", "cap_%s_%s_%s_f%03d.png" % (subject, clip_token, view, f))
                render_still(p)
                paths.append(p)
                if view == views[0] and f == frames[len(frames) // 2]:
                    index_tiles.append(p)
        sheet = contact_sheet(paths, os.path.join(out_dir, "cap_%s_clip_%s.png" % (subject, clip_token)), len(frames))
        produced.append(sheet)
        if log:
            log.output(sheet)
            log.info("clip strip %s frames=%s range=%d..%d" % (act.name, frames, act.frame_start, act.frame_end))
    if index_tiles:
        idx = contact_sheet(index_tiles, os.path.join(out_dir, "cap_%s_clips_index.png" % subject), index_cols)
        produced.append(idx)
        if log:
            log.output(idx)
    bw_actions.reset_pose(arm)
    return produced


# ---- PNG I/O (numpy + zlib; no PIL in Blender) ------------------------------------------------

def load_rgba8(path):
    """Load a PNG through bpy.data.images and return (w, h, numpy uint8 HxWx4, top row first)."""
    import numpy as np

    img = bpy.data.images.load(path, check_existing=False)
    try:
        img.colorspace_settings.name = "Non-Color"  # raw bytes, no display transform on read
        w, h = img.size
        buf = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        arr = (np.clip(buf, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8).reshape(h, w, 4)
        return w, h, arr[::-1].copy()  # Blender stores bottom row first
    finally:
        bpy.data.images.remove(img)


def write_png_rgba8(path, arr):
    """arr: numpy uint8 HxWx4, top row first."""
    import numpy as np

    h, w = arr.shape[0], arr.shape[1]
    rows = np.concatenate([np.zeros((h, 1), dtype=np.uint8), arr.reshape(h, w * 4)], axis=1)
    raw = rows.tobytes()

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b"")
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as f:
        f.write(png)
    return path


def contact_sheet(paths, out_path, cols, gutter=6, bg=(30, 30, 34, 255)):
    """Tile PNGs (all same size) into a grid `cols` wide. Returns out_path."""
    import numpy as np

    if not paths:
        raise bw_log.PipelineFailure("contact sheet: no images")
    tiles = [load_rgba8(p) for p in paths]
    w, h = tiles[0][0], tiles[0][1]
    rows = (len(tiles) + cols - 1) // cols
    sheet = np.zeros((rows * h + (rows + 1) * gutter, cols * w + (cols + 1) * gutter, 4), dtype=np.uint8)
    sheet[:, :] = np.array(bg, dtype=np.uint8)
    for i, (tw, th, arr) in enumerate(tiles):
        if (tw, th) != (w, h):
            raise bw_log.PipelineFailure("contact sheet: tile %s is %dx%d, expected %dx%d" % (paths[i], tw, th, w, h))
        r, c = divmod(i, cols)
        y = gutter + r * (h + gutter)
        x = gutter + c * (w + gutter)
        sheet[y:y + h, x:x + w] = arr
    return write_png_rgba8(out_path, sheet)


def image_stats(path):
    """{'bytes', 'width', 'height', 'uniform', 'stddev'} - used by tests and the 'no preview' check.
    uniform=True means every pixel is identical (a blank render)."""
    import numpy as np

    w, h, arr = load_rgba8(path)
    rgb = arr[:, :, :3].astype(np.float32)
    std = float(rgb.std())
    return {"bytes": os.path.getsize(path), "width": w, "height": h, "uniform": std < 1e-6, "stddev": round(std, 3)}


def image_is_trivial(path, min_bytes=10 * 1024):
    if not os.path.isfile(path) or os.path.getsize(path) < min_bytes:
        return True
    return image_stats(path)["uniform"]
