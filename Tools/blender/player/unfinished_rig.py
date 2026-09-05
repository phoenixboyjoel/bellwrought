"""unfinished_rig - The Unfinished: proportion sheet, bone spec, authoring helpers, constraints.

Blender frame: character faces -Y, +Z up, character LEFT = +X. 1 BU = 1 m. Rest pose: relaxed
A-pose, arms hanging with a slight forward elbow bend (a defined IK plane), feet flat.

Bone set = SHARED_CONTRACTS s13 / bw_rig.expected_bones(mantle_count=4, include_weapon_chain=False)
(rig type "player"): CORE_BONES + Mantle_01..04 + the 9 player sockets. Non-exported helpers
(use_deform=False, dropped by use_armature_deform_only): IK_Foot_L/R, Pole_Knee_L/R, IK_Hand_L/R,
Pole_Elbow_L/R, Grip_L_Vigil/Maul/Glaive (second-hand grip points riding on Weapon_R).

Hand bones point -Y (forward) at rest, exactly like Weapon_R, so a Copy Rotation from an IK hand
target gives the blade direction directly: blade axis = target bone +Y axis.
"""

import math

import bpy
from mathutils import Vector

from bw_pipeline import bw_rig

# ---- proportion sheet (A5 s2.1; metres) ----------------------------------------------------------
P = {
    "height": 1.85, "ankle": 0.10, "knee": 0.52, "hip": 0.98, "spine1": 1.06, "spine2": 1.18,
    "chest": 1.30, "shoulder_z": 1.49, "neck": 1.50, "head": 1.58, "mask_top": 1.85,
    "shoulder_half": 0.20, "hip_half": 0.115,
    "upper_arm": 0.30, "lower_arm": 0.275, "hand": 0.13, "arm_r_scale": 1.1,
    "foot_len": 0.32, "foot_w": 0.16,
}
SECOND_GRIP = {"Vigil": 0.14, "Maul": 0.45, "Glaive": 0.70}
MANTLE_COUNT = 4


def V(x, y, z):
    return Vector((x, y, z))


def player_spec():
    rows = [
        ("Root", None, V(0, 0, 0), V(0, 0, 0.25), True, False),
        ("Pelvis", "Root", V(0, 0, P["hip"]), V(0, 0, P["spine1"]), True, False),
        ("Spine_01", "Pelvis", V(0, 0, P["spine1"]), V(0, 0, P["spine2"]), True, True),
        ("Spine_02", "Spine_01", V(0, 0, P["spine2"]), V(0, 0, P["chest"]), True, True),
        ("Chest", "Spine_02", V(0, 0, P["chest"]), V(0, 0, P["neck"]), True, True),
        ("Neck", "Chest", V(0, 0, P["neck"]), V(0, 0, P["head"]), True, True),
        ("Head", "Neck", V(0, 0, P["head"]), V(0, 0, P["mask_top"]), True, True),
    ]
    for side, sx, k in (("L", 1.0, 1.0), ("R", -1.0, P["arm_r_scale"])):
        sh = V(sx * P["shoulder_half"], 0.0, P["shoulder_z"])
        el = sh + V(sx * 0.09, -0.02, -0.29) * k
        wr = el + V(sx * 0.04, -0.05, -0.27) * k
        hd = wr + V(0.0, -P["hand"], 0.0)
        rows += [
            ("Clavicle_%s" % side, "Chest", V(sx * 0.04, 0.0, 1.47), sh, True, False),
            ("UpperArm_%s" % side, "Clavicle_%s" % side, sh, el, True, True),
            ("LowerArm_%s" % side, "UpperArm_%s" % side, el, wr, True, True),
            ("Hand_%s" % side, "LowerArm_%s" % side, wr, hd, True, True),
        ]
        hx = sx * P["hip_half"]
        rows += [
            ("Thigh_%s" % side, "Pelvis", V(hx, 0.0, P["hip"]), V(hx + sx * 0.01, -0.02, P["knee"]), True, False),
            ("Shin_%s" % side, "Thigh_%s" % side, V(hx + sx * 0.01, -0.02, P["knee"]), V(hx + sx * 0.02, 0.0, P["ankle"]), True, True),
            ("Foot_%s" % side, "Shin_%s" % side, V(hx + sx * 0.02, 0.0, P["ankle"]), V(hx + sx * 0.02, -0.14, 0.03), True, True),
            ("Toe_%s" % side, "Foot_%s" % side, V(hx + sx * 0.02, -0.14, 0.03), V(hx + sx * 0.02, -0.26, 0.0), True, True),
        ]
    wr_r = hand_rest("R")[0]
    wr_l = hand_rest("L")[0]
    rows += [
        ("Weapon_R", "Hand_R", wr_r + V(0, -0.04, 0), wr_r + V(0, -0.24, 0), True, False),
        ("Weapon_L_Helper", "Hand_L", wr_l + V(0, -0.04, 0), wr_l + V(0, -0.16, 0), True, False),
    ]
    # mantle: four bones trailing from the cloth (left) shoulder down the back
    chain = [V(0.20, 0.09, 1.50), V(0.20, 0.15, 1.36), V(0.19, 0.19, 1.22), V(0.18, 0.22, 1.08), V(0.17, 0.24, 0.94)]
    prev = "Chest"
    for i in range(MANTLE_COUNT):
        name = "Mantle_%02d" % (i + 1)
        rows.append((name, prev, chain[i], chain[i + 1], True, i > 0))
        prev = name
    # sockets (deform, never weighted)
    rows += [
        ("LockOn", "Chest", V(0, 0, 1.32), V(0, -0.08, 1.32), True, False),
        ("VFX_Chest", "Chest", V(0, -0.17, 1.38), V(0, -0.25, 1.38), True, False),
        ("VFX_Hand_L", "Hand_L", wr_l + V(0, -0.09, -0.04), wr_l + V(0, -0.17, -0.04), True, False),
        ("VFX_Hand_R", "Hand_R", wr_r + V(0, -0.09, -0.04), wr_r + V(0, -0.17, -0.04), True, False),
        ("VFX_Foot_L", "Foot_L", V(0.135, -0.10, 0.01), V(0.135, -0.18, 0.01), True, False),
        ("VFX_Foot_R", "Foot_R", V(-0.135, -0.10, 0.01), V(-0.135, -0.18, 0.01), True, False),
        ("VFX_Head", "Head", V(0, 0, P["mask_top"]), V(0, -0.08, P["mask_top"]), True, False),
    ]
    return rows


def hand_rest(side):
    """(wrist, hand tip) rest positions."""
    sx = 1.0 if side == "L" else -1.0
    k = 1.0 if side == "L" else P["arm_r_scale"]
    sh = V(sx * P["shoulder_half"], 0.0, P["shoulder_z"])
    el = sh + V(sx * 0.09, -0.02, -0.29) * k
    wr = el + V(sx * 0.04, -0.05, -0.27) * k
    return wr, wr + V(0.0, -P["hand"], 0.0)


def add_helpers(arm):
    """Non-deform IK targets and poles + constraints. Returns a dict of constraint handles."""
    wr_l, _ = hand_rest("L")
    wr_r, _ = hand_rest("R")
    H = bw_rig.add_helper_bone
    # hands: targets share the hand bones' rest orientation (-Y) so Copy Rotation == blade aim
    H(arm, "IK_Hand_R", "Root", wr_r, wr_r + V(0, -0.12, 0))
    H(arm, "IK_Hand_L", "Root", wr_l, wr_l + V(0, -0.12, 0))
    H(arm, "Pole_Elbow_R", "Chest", V(-0.62, 0.32, 1.02), V(-0.62, 0.32, 1.12))
    H(arm, "Pole_Elbow_L", "Chest", V(0.58, 0.32, 1.06), V(0.58, 0.32, 1.16))
    # second-hand grips ride on Weapon_R (head = Weapon_R head + grip distance along the blade)
    wpn_head = wr_r + V(0, -0.04, 0)
    for wname, dist in SECOND_GRIP.items():
        H(arm, "Grip_L_%s" % wname, "Weapon_R", wpn_head + V(0.0, -dist, 0.0), wpn_head + V(0.0, -dist - 0.08, 0.0))
    # feet: targets share Foot_* rest orientation so Copy Rotation keeps the sole flat
    for side, sx in (("L", 1.0), ("R", -1.0)):
        ankle = V(sx * (P["hip_half"] + 0.02), 0.0, P["ankle"])
        H(arm, "IK_Foot_%s" % side, "Root", ankle, V(ankle.x, -0.14, 0.03))
        H(arm, "Pole_Knee_%s" % side, "Root", V(sx * 0.125, -0.85, 0.55), V(sx * 0.125, -0.85, 0.65))

    cons = {}
    scene = bpy.context.scene
    scene.frame_set(0)
    for side in ("L", "R"):
        ik = bw_rig.add_ik(arm, "Shin_%s" % side, "IK_Foot_%s" % side, 2, pole="Pole_Knee_%s" % side, name="IK")
        ang, err = bw_rig.tune_pole_angle(arm, ik, ["Thigh_%s" % side, "Shin_%s" % side])
        cons["ik_foot_%s" % side.lower()] = (ik, ang, err)
        bw_rig.add_copy_rotation(arm, "Foot_%s" % side, "IK_Foot_%s" % side, name="CopyRot")
    ik = bw_rig.add_ik(arm, "LowerArm_R", "IK_Hand_R", 2, pole="Pole_Elbow_R", name="IK")
    ang, err = bw_rig.tune_pole_angle(arm, ik, ["UpperArm_R", "LowerArm_R"])
    cons["ik_hand_r"] = (ik, ang, err)
    bw_rig.add_copy_rotation(arm, "Hand_R", "IK_Hand_R", name="CopyRot")
    ik = bw_rig.add_ik(arm, "LowerArm_L", "IK_Hand_L", 2, pole="Pole_Elbow_L", name="IK_Free")
    ang, err = bw_rig.tune_pole_angle(arm, ik, ["UpperArm_L", "LowerArm_L"])
    cons["ik_hand_l"] = (ik, ang, err)
    bw_rig.add_copy_rotation(arm, "Hand_L", "IK_Hand_L", name="CopyRot_Free")
    for wname in SECOND_GRIP:
        g = bw_rig.add_ik(arm, "LowerArm_L", "Grip_L_%s" % wname, 2, pole="Pole_Elbow_L", pole_angle=ang, name="IK_Grip%s" % wname, influence=0.0)
        cons["ik_grip_%s" % wname.lower()] = (g, ang, None)
        bw_rig.add_copy_rotation(arm, "Hand_L", "Grip_L_%s" % wname, name="CopyRot_Grip%s" % wname, influence=0.0)
    return cons


def build_rig(subject):
    arm = bw_rig.build_from_spec(subject, player_spec())
    arm["bw_rig_type"] = bw_rig.RIG_TYPE_PLAYER
    arm["bw_mantle_count"] = MANTLE_COUNT
    return arm
