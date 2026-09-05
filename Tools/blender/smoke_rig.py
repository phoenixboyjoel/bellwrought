# Tools/blender/smoke_rig.py - deterministic test asset + the reference for the bw_pipeline API.
# Run: blender --background --factory-startup --python Tools/blender/smoke_rig.py -- --out <dir>
#      [--subject smoke_rig] [--mantle 2] [--scale 1.0]
#      [--break none|delete_socket|zero_weight_island|shorten_action|missing_texture]
# Writes <out>/bellwrought_<subject>/bellwrought_<subject>.blend (mirrors the Q: source layout).
# NOT content: the body is capsules-per-bone so the validators/exporters have something real to chew.
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_log, bw_rig, check_blender_version  # noqa: E402

SCRIPT = "smoke_rig"
BREAK_MODES = ("none", "delete_socket", "zero_weight_island", "shorten_action", "missing_texture")

# (bone, radius) - which deform bones get a capsule segment. Sockets get none (unweighted).
BODY_SEGMENTS = [
    ("Pelvis", 0.16), ("Spine_01", 0.15), ("Spine_02", 0.15), ("Chest", 0.17), ("Neck", 0.06),
    ("Clavicle_L", 0.05), ("UpperArm_L", 0.06), ("LowerArm_L", 0.05), ("Hand_L", 0.045),
    ("Clavicle_R", 0.05), ("UpperArm_R", 0.06), ("LowerArm_R", 0.05), ("Hand_R", 0.045),
    ("Thigh_L", 0.09), ("Shin_L", 0.07), ("Foot_L", 0.05), ("Toe_L", 0.04),
    ("Thigh_R", 0.09), ("Shin_R", 0.07), ("Foot_R", 0.05), ("Toe_R", 0.04),
    ("Mantle_01", 0.05), ("Mantle_02", 0.045),
]


def build_body(arm, subject, scale):
    """Skinned body: one 8-sided capsule per segment, sphere head + nose on the -Y side.
    Rigid 1.0 weights per segment (deterministic, no zero-weight vertices)."""
    me = bpy.data.meshes.new(subject + "_body")
    bm = bmesh.new()
    bm.loops.layers.uv.new("UVMap")
    lay = bm.verts.layers.int.new("bw_bone")
    bone_ids = {}  # id -> bone name

    def tag(verts, bone):
        bid = bone_ids.setdefault(bone, len(bone_ids))
        bone_ids[bone] = bid
        for v in verts:
            v[lay] = bid

    bones = arm.data.bones
    for bone, radius in BODY_SEGMENTS:
        b = bones.get(bone)
        if b is None:
            continue
        head, tail = Vector(b.head_local), Vector(b.tail_local)
        d = tail - head
        length = d.length
        if length < 1e-6:
            continue
        mid = (head + tail) / 2.0
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        m = Matrix.Translation(mid) @ rot
        r = radius * scale
        res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=8, radius1=r, radius2=r * 0.85,
                                    depth=length * 1.02, matrix=m, calc_uvs=True)
        tag(res["verts"], bone)
    head_b = bones["Head"]
    hc = (Vector(head_b.head_local) + Vector(head_b.tail_local)) / 2.0
    res = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=0.12 * scale, matrix=Matrix.Translation(hc), calc_uvs=True)
    tag(res["verts"], "Head")
    head_ids = {bone_ids["Head"]}
    nose_m = Matrix.Translation(hc + Vector((0, -0.14 * scale, -0.01 * scale))) @ Matrix.Rotation(math.radians(90), 4, "X")
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=6, radius1=0.035 * scale, radius2=0.0,
                                depth=0.12 * scale, matrix=nose_m, calc_uvs=True)
    tag(res["verts"], "Head")
    for f in bm.faces:
        f.material_index = 1 if all(v[lay] in head_ids for v in f.verts) else 0
    bm.verts.index_update()
    vert_bone = [(v.index, v[lay]) for v in bm.verts]
    bm.to_mesh(me)
    bm.free()
    id_to_bone = {i: n for n, i in bone_ids.items()}

    body = bpy.data.objects.new(subject + "_body", me)
    bpy.context.scene.collection.objects.link(body)
    for bid, bone in sorted(id_to_bone.items()):
        vg = body.vertex_groups.new(name=bone)
        vg.add([vi for vi, b in vert_bone if b == bid], 1.0, "REPLACE")

    for part, color in (("body", (0.55, 0.36, 0.22, 1.0)), ("trim", (0.75, 0.72, 0.62, 1.0))):
        mat = bpy.data.materials.new("m_%s_%s" % (subject, part))
        if mat.node_tree is None:  # 5.2: new materials are node-based already; use_nodes is deprecated (removed in 6.0)
            mat.use_nodes = True
        mat.use_backface_culling = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Roughness"].default_value = 0.65
        me.materials.append(mat)
    body.modifiers.new("Triangulate", "TRIANGULATE")
    am = body.modifiers.new("Armature", "ARMATURE")
    am.object = arm
    body.parent = arm
    body["library_id"] = arm["library_id"]
    body["bw_expected_materials"] = 2
    return body


def author_idle(arm, subject):
    act, slot = bw_actions.create_action(arm, bw_actions.clip_action_name(subject, "idle", loop=True), 1, 60, loop=True)
    r = math.radians
    poses = {
        1:  {"Root": {"location": (0, 0, 0.0)},   "Chest": {"rotation_euler": (0, 0, 0)},      "Head": {"rotation_euler": (0, 0, 0)}},
        30: {"Root": {"location": (0, 0, -0.012)}, "Chest": {"rotation_euler": (r(3), 0, 0)}, "Head": {"rotation_euler": (r(-2), 0, r(4))}},
        60: {"Root": {"location": (0, 0, 0.0)},   "Chest": {"rotation_euler": (0, 0, 0)},      "Head": {"rotation_euler": (0, 0, 0)}},
    }
    for f, p in poses.items():
        bw_actions.key_pose(arm, f, p, interpolation="SINE", easing="EASE_IN_OUT")
    curve = bw_actions.sample_bone_world_positions(arm, act, "Root")
    meta = bw_actions.make_clip_meta(
        act.name, 1, 60, root_motion_policy="none", movement_curve=curve,
        foot_plants=[{"foot": "Foot_L", "frames": [1, 60]}, {"foot": "Foot_R", "frames": [1, 60]}],
        contact_window=None, interrupt_windows=[{"frames": [1, 60], "kind": "any"}],
    )
    bw_actions.store_clip_meta(act, meta)
    return act, meta


def author_attack(arm, subject):
    act, slot = bw_actions.create_action(arm, bw_actions.clip_action_name(subject, "attack"), 1, 36, loop=False)
    r = math.radians
    # anticipation 1-10 (arm winds back, weight settles), contact 14-20 (lunge -Y 0.6 m, swing), recovery to 36
    bw_actions.key_pose(arm, 1,  {"Root": {"location": (0, 0, 0)}, "UpperArm_R": {"rotation_euler": (0, 0, 0)}, "Chest": {"rotation_euler": (0, 0, 0)}}, "BEZIER", "EASE_IN_OUT")
    bw_actions.key_pose(arm, 10, {"Root": {"location": (0, 0.05, -0.03)}, "UpperArm_R": {"rotation_euler": (r(-75), 0, r(20))}, "Chest": {"rotation_euler": (0, 0, r(25))}}, "BEZIER", "EASE_IN")
    bw_actions.key_pose(arm, 14, {"Root": {"location": (0, -0.35, -0.02)}, "UpperArm_R": {"rotation_euler": (r(35), 0, r(-10))}, "Chest": {"rotation_euler": (0, 0, r(-15))}}, "BEZIER", "EASE_OUT")
    bw_actions.key_pose(arm, 20, {"Root": {"location": (0, -0.6, 0)}, "UpperArm_R": {"rotation_euler": (r(70), 0, r(-25))}, "Chest": {"rotation_euler": (0, 0, r(-30))}}, "BEZIER", "EASE_OUT")
    bw_actions.key_pose(arm, 36, {"Root": {"location": (0, -0.6, 0)}, "UpperArm_R": {"rotation_euler": (0, 0, 0)}, "Chest": {"rotation_euler": (0, 0, 0)}}, "BEZIER", "EASE_IN_OUT")
    curve = bw_actions.sample_bone_world_positions(arm, act, "Root")
    meta = bw_actions.make_clip_meta(
        act.name, 1, 36, root_motion_policy="xz", movement_curve=curve,
        foot_plants=[{"foot": "Foot_L", "frames": [1, 36]}, {"foot": "Foot_R", "frames": [1, 9]}, {"foot": "Foot_R", "frames": [20, 36]}],
        contact_window=[14, 20],
        hitbox_events=[{"frame": 14, "event": "hitbox_on", "bones": ["wpn_base", "wpn_mid", "wpn_tip"]},
                       {"frame": 20, "event": "hitbox_off"}],
        vfx_events=[{"frame": 14, "socket": "wpn_tip", "event": "trail_start"},
                    {"frame": 20, "socket": "wpn_tip", "event": "trail_end"}],
        sound_events=[{"frame": 11, "event": "whoosh_heavy"}, {"frame": 14, "event": "contact_ready"}],
        interrupt_windows=[{"frames": [24, 36], "kind": "cancel"}],
    )
    bw_actions.store_clip_meta(act, meta)
    return act, meta


def apply_break(mode, arm, body, actions, log):
    if mode == "none":
        return
    log.warn("DELIBERATE BREAK: %s" % mode)
    if mode == "delete_socket":
        bw_rig.remove_bone(arm, "VFX_Chest")
    elif mode == "zero_weight_island":
        bm = bmesh.new()
        bm.from_mesh(body.data)
        bmesh.ops.create_cube(bm, size=0.1, matrix=Matrix.Translation(Vector((0.5, 0.5, 0.3))), calc_uvs=False)
        bm.to_mesh(body.data)
        bm.free()
        # the 8 new vertices belong to no vertex group -> zero deform weight
    elif mode == "shorten_action":
        att = actions["attack"]
        att.frame_end = 20  # keys at 36 now lie outside the range; bw_meta frameRange no longer matches
    elif mode == "missing_texture":
        mat = body.data.materials[0]
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.name = "t_missing"
        # node.image left None
    else:
        raise bw_args.UsageError("unknown --break mode %r" % mode)


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "generate the deterministic BELLWROUGHT smoke rig")
    p.add_argument("--out", required=True)
    p.add_argument("--subject", default="smoke_rig")
    p.add_argument("--mantle", type=int, default=2)
    p.add_argument("--scale", type=float, default=1.0)
    p.add_argument("--break", dest="break_mode", default="none", choices=BREAK_MODES)
    p.add_argument("--version", dest="version", default="0.1.0")
    a = bw_args.parse(p)
    subject = a.subject
    if not bw_actions.CLIP_NAME_RE.match(subject):
        raise bw_args.UsageError("--subject must be lowercase snake_case")
    log.asset_banner("smoke", subject, a.version)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    scn.unit_settings.system = "METRIC"
    scn.unit_settings.scale_length = 1.0
    scn.render.fps = 60
    scn.render.fps_base = 1.0
    scn.frame_start, scn.frame_end = 1, 60

    arm = bw_rig.build_humanoid(subject, scale=a.scale, mantle_count=a.mantle)
    arm["library_id"] = "bellwrought.smoke.%s.a" % subject
    arm["pfs_forward"] = "-Y"
    arm["pfs_version"] = a.version
    arm["bw_required_clips"] = "idle_loop,attack"
    log.info("rig %s bones=%d sockets=%s" % (arm.name, len(arm.data.bones), ",".join(bw_rig.socket_names_present(arm.data))))

    body = build_body(arm, subject, a.scale)
    log.info("body %s verts=%d faces=%d materials=%d" % (body.name, len(body.data.vertices), len(body.data.polygons), len(body.data.materials)))

    idle, idle_meta = author_idle(arm, subject)
    attack, attack_meta = author_attack(arm, subject)
    actions = {"idle": idle, "attack": attack}
    bw_actions.reset_pose(arm)
    bw_actions.assign_action(arm, idle)
    scn.frame_set(1)
    for act in (idle, attack):
        log.info("action %s range=%d..%d fcurves=%d keys=%s contact=%s" % (
            act.name, act.frame_start, act.frame_end, bw_actions.fcurve_count(act), bw_actions.key_frame_range(act),
            (bw_actions.read_clip_meta(act) or {}).get("contactWindow")))

    apply_break(a.break_mode, arm, body, actions, log)

    out_dir = os.path.join(os.path.abspath(a.out), "bellwrought_" + subject)
    os.makedirs(out_dir, exist_ok=True)
    blend = os.path.join(out_dir, "bellwrought_%s.blend" % subject)
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    if not os.path.isfile(blend) or os.path.getsize(blend) == 0:
        raise bw_log.PipelineFailure("blend not written: %s" % blend)
    log.output(blend)
    zero = sum(1 for v in body.data.vertices if sum(g.weight for g in v.groups) <= 1e-6)
    log.info("summary bones=%d actions=%d zero_weight_vertices=%d break=%s" % (len(arm.data.bones), len(bpy.data.actions), zero, a.break_mode))
    return 0


bw_log.run(SCRIPT, main)
