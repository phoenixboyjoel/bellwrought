"""bw_actions - Blender 5.2 slotted-actions API + spec s25.7 clip metadata.

Verified facts (A2 B.2 on the installed 5.2.0 binary; re-verified by smoke_rig.py):
  * Action.fcurves DOES NOT EXIST in 5.2. Curves live in
        action.layers[i].strips[j].channelbag(slot).fcurves
  * create: act = bpy.data.actions.new(name); slot = act.slots.new(id_type='OBJECT', name=arm.name)
            ad = arm.animation_data_create(); ad.action = act; ad.action_slot = slot
  * keying pose bones (pb.keyframe_insert(...)) creates layer/strip/channelbag automatically
  * swap clips: ad.action = other; ad.action_slot = other.slots[0]

Naming: <subject>_<clip> lowercase snake, looping clips carry the `_loop` token
(CONVENTIONS s7: the token 'loop' sets the loop flag on import).

Metadata (s25.7) per clip is a plain dict:
  clip, frameRange [start,end], rootMotionPolicy, movementCurve [{frame,x,y,z}], footPlants [],
  contactWindow [start,end] | null, hitboxEvents [], vfxEvents [], soundEvents [], interruptWindows []
stored on the Action as custom property "bw_meta" (JSON string) plus bw_clip / bw_loop for
readability, and copied into Docs/ASSET_MANIFEST.json by bw_export. Unity attack data stays
authoritative; the importer only warns on divergence.
"""

import json
import re

import bpy

META_KEYS = [
    "clip", "frameRange", "rootMotionPolicy", "movementCurve", "footPlants", "contactWindow",
    "hitboxEvents", "vfxEvents", "soundEvents", "interruptWindows",
]
ROOT_MOTION_POLICIES = ("none", "xz", "xz_y", "full")
CLIP_NAME_RE = re.compile(r"^[a-z0-9]+(_[a-z0-9]+)*$")
LOOP_TOKEN = "loop"
META_PROP = "bw_meta"


# ---- creation ---------------------------------------------------------------------------------

def clip_action_name(subject, clip, loop=False):
    name = "%s_%s" % (subject, clip)
    if loop and not name.endswith("_" + LOOP_TOKEN):
        name += "_" + LOOP_TOKEN
    return name


def create_action(arm, name, frame_start, frame_end, loop=False):
    """Create Action `name` with one OBJECT slot for `arm`, assign it to the armature and set
    the explicit frame range. Returns (action, slot). Idempotent on the name: an existing action
    of that name is removed first so re-running a generator yields identical data."""
    old = bpy.data.actions.get(name)
    if old is not None:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type="OBJECT", name=arm.name)
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    ad.action_slot = slot
    act.use_frame_range = True
    act.frame_start = int(frame_start)
    act.frame_end = int(frame_end)
    act.use_cyclic = bool(loop)
    act["bw_clip"] = name
    act["bw_loop"] = bool(loop)
    return act, slot


def assign_action(arm, act):
    """Make `act` the active clip on `arm` (slot 0)."""
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    if len(act.slots):
        ad.action_slot = act.slots[0]
    return ad


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.location = (0.0, 0.0, 0.0)
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
        pb.scale = (1.0, 1.0, 1.0)


def key_pose(arm, frame, pose, interpolation="BEZIER", easing="AUTO"):
    """Key `pose` = {bone: {"location": (x,y,z), "rotation_euler": (rx,ry,rz) radians,
    "scale": (..)}} at `frame` on the armature's active action. Bones not mentioned are NOT
    keyed (author explicitly). Newly inserted keyframes get `interpolation`/`easing`
    (bpy KeyframePoint enums: interpolation CONSTANT|LINEAR|BEZIER|SINE|QUAD|CUBIC|QUART|QUINT|
    EXPO|CIRC|BACK|BOUNCE|ELASTIC; easing AUTO|EASE_IN|EASE_OUT|EASE_IN_OUT)."""
    scene = bpy.context.scene
    scene.frame_set(int(frame))
    for bone_name, channels in pose.items():
        pb = arm.pose.bones[bone_name]
        for path, value in channels.items():
            if path == "rotation_euler":
                pb.rotation_mode = "XYZ"
            setattr(pb, path, value)
            pb.keyframe_insert(path, frame=int(frame))
    ad = arm.animation_data
    set_keyframe_style(ad.action, ad.action_slot, interpolation, easing, frame=int(frame))


def iter_fcurves(action, slot=None):
    """All F-Curves of `action` (5.2 layered API). If `slot` is None, every slot's channelbag."""
    slots = [slot] if slot is not None else list(action.slots)
    for layer in action.layers:
        for strip in layer.strips:
            if strip.type != "KEYFRAME":
                continue
            for s in slots:
                cb = strip.channelbag(s)
                if cb is None:
                    continue
                for fc in cb.fcurves:
                    yield fc


def set_keyframe_style(action, slot, interpolation="BEZIER", easing="AUTO", frame=None):
    """Set interpolation/easing on every keyframe (or only those at `frame`)."""
    for fc in iter_fcurves(action, slot):
        for kp in fc.keyframe_points:
            if frame is None or abs(kp.co[0] - frame) < 1e-6:
                kp.interpolation = interpolation
                kp.easing = easing
        fc.update()


def key_frame_range(action):
    """(min, max) frame over all keyframes, or None if the action has no keys."""
    lo, hi = None, None
    for fc in iter_fcurves(action):
        for kp in fc.keyframe_points:
            f = kp.co[0]
            lo = f if lo is None or f < lo else lo
            hi = f if hi is None or f > hi else hi
    return None if lo is None else (lo, hi)


def fcurve_count(action):
    return sum(1 for _ in iter_fcurves(action))


# ---- sampling --------------------------------------------------------------------------------

def sample_bone_world_positions(arm, action, bone="Root", step=1):
    """Evaluate `action` on `arm` and sample the bone head world position per frame.
    Returns [{"frame": f, "x":..,"y":..,"z":..}] in Blender axes (-Y forward, +Z up)."""
    scene = bpy.context.scene
    prev_action = arm.animation_data.action if arm.animation_data else None
    prev_slot = arm.animation_data.action_slot if arm.animation_data else None
    prev_frame = scene.frame_current
    assign_action(arm, action)
    out = []
    f = int(action.frame_start)
    while f <= int(action.frame_end):
        scene.frame_set(f)
        pb = arm.pose.bones[bone]
        p = arm.matrix_world @ pb.head
        out.append({"frame": f, "x": round(p.x, 5), "y": round(p.y, 5), "z": round(p.z, 5)})
        f += int(step)
    if prev_action is not None:
        arm.animation_data.action = prev_action
        if prev_slot is not None:
            arm.animation_data.action_slot = prev_slot
    scene.frame_set(prev_frame)
    return out


# ---- metadata --------------------------------------------------------------------------------

def make_clip_meta(clip, frame_start, frame_end, root_motion_policy="none", movement_curve=None,
                   foot_plants=None, contact_window=None, hitbox_events=None, vfx_events=None,
                   sound_events=None, interrupt_windows=None, extra=None):
    """Build the s25.7 metadata dict. Frames are scene frames at 60 fps."""
    if root_motion_policy not in ROOT_MOTION_POLICIES:
        raise ValueError("rootMotionPolicy must be one of %s" % (ROOT_MOTION_POLICIES,))
    meta = {
        "clip": clip,
        "frameRange": [int(frame_start), int(frame_end)],
        "rootMotionPolicy": root_motion_policy,
        "movementCurve": list(movement_curve or []),
        "footPlants": list(foot_plants or []),
        "contactWindow": [int(contact_window[0]), int(contact_window[1])] if contact_window else None,
        "hitboxEvents": list(hitbox_events or []),
        "vfxEvents": list(vfx_events or []),
        "soundEvents": list(sound_events or []),
        "interruptWindows": list(interrupt_windows or []),
    }
    if extra:
        meta.update(extra)
    return meta


def store_clip_meta(action, meta):
    """Persist metadata on the Action as custom props (JSON string in bw_meta)."""
    action[META_PROP] = json.dumps(meta, sort_keys=True, separators=(",", ":"))
    action["bw_clip"] = meta.get("clip", action.name)
    action["bw_loop"] = bool(action.name.endswith("_" + LOOP_TOKEN) or ("_%s_" % LOOP_TOKEN) in action.name)
    if meta.get("contactWindow"):
        action["bw_contact_start"] = int(meta["contactWindow"][0])
        action["bw_contact_end"] = int(meta["contactWindow"][1])
    return action


def read_clip_meta(action):
    raw = action.get(META_PROP)
    if not raw:
        return None
    try:
        return json.loads(raw)
    except (TypeError, ValueError):
        return None


def is_loop_action(action):
    n = action.name
    return n.endswith("_" + LOOP_TOKEN) or ("_%s_" % LOOP_TOKEN) in n


def actions_for(arm):
    """Actions belonging to `arm`: name prefixed `<arm.name>_` OR having a slot the armature can
    use (target_id_type OBJECT and identifier 'OB<arm.name>'). Sorted by name for determinism."""
    prefix = arm.name + "_"
    out = []
    for act in bpy.data.actions:
        by_name = act.name.startswith(prefix)
        by_slot = any(s.target_id_type == "OBJECT" and s.identifier == "OB" + arm.name for s in act.slots)
        if by_name or by_slot:
            out.append(act)
    return sorted(out, key=lambda a: a.name)


def clip_name_of(action, subject):
    """'<subject>_attack' -> 'attack'."""
    prefix = subject + "_"
    return action.name[len(prefix):] if action.name.startswith(prefix) else action.name


def validate_clip_name(action_name, subject):
    """Return a problem string or None."""
    if not CLIP_NAME_RE.match(action_name):
        return "action name %r is not lowercase snake_case" % action_name
    if not action_name.startswith(subject + "_"):
        return "action name %r does not start with '%s_'" % (action_name, subject)
    if len(action_name) <= len(subject) + 1:
        return "action name %r has no clip token" % action_name
    return None
