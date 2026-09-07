"""morrowfang_rig - Morrowfang, Hound of the First Toll: proportion sheet, bone spec, sockets, IK.

Blender frame (SHARED_CONTRACTS s13): the hound faces -Y, +Z is up, its own LEFT is +X, 1 BU = 1 m.
Rest pose: standing square, head carried low and forward, chain hanging off the hound's RIGHT side
and trailing onto the floor behind.

Scale (spec s16.2 "the size of a warhorse"): withers 1.64 m over the shoulder, hips 1.43 m (long
forequarters, low rear body), nose at y = -2.03, rear paws at y = +0.85, tail tip at y = +1.86. A
warhorse is ~1.65 m at the withers; the player (The Unfinished) is 1.85 m tall, so the hound's back
sits at the player's chest and its jaw closes at the player's shoulders.

The skeleton is laid out on real canine proportions, not on a stretched humanoid: body length (point
of shoulder to point of buttock) 1.13 x withers, head 0.47 x withers (deliberately oversized - a
natural hound is 0.28), neck 0.29 x withers, and the classic fore-vertical / hind-Z leg geometry.
Getting this wrong is what made the first two passes read as a crocodile.

Names use the conventional quadruped mapping of the spec s25.4 limb names (Clavicle = scapula,
UpperArm = humerus, LowerArm = radius, Hand = fore pastern, Toe_F = fore paw; Thigh = femur,
Shin = tibia, Foot = hind metatarsus, Toe = hind paw) plus the parts s16.2 requires that a humanoid
does not have: Jaw, Ear_L/Ear_R (the right one is broken), Tail_01..03, Collar, Clapper and
Chain_01..06. The full list is declared on the armature as `bw_expected_bones`, so bw_validate.rig()
checks this skeleton and not the humanoid one.

Sockets are DEFORM bones with NO weights (A2 B.3: a non-deform socket is silently dropped by
use_armature_deform_only / export_def_bones).

  Combat hit sockets - the quadruped equivalent of the weapon rigs' `wpn_root/base/mid/tip` chain.
  Each consecutive pair spans one hit capsule (A->B, B->C):
    Hit_Jaw_A     -> Hit_Jaw_B        the bite volume (hinge -> fang tip)
    Hit_Paw_L_A   -> Hit_Paw_L_B      left foreclaw (wrist -> claw tips)
    Hit_Paw_R_A   -> Hit_Paw_R_B      right foreclaw
    Hit_Shoulder_A-> Hit_Shoulder_B   the shoulder/collar mass that carries Shoulder Rush
    Hit_Collar_A  -> Hit_Collar_B     the bell-collar itself (Collar Toll ground strike)
    Hit_Chain_A   -> Hit_Chain_B      the dragging chain, first span
    Hit_Chain_B   -> Hit_Chain_C      the dragging chain, second span (the floor-level trail)

  Presentation sockets (the shared names from SHARED_CONTRACTS s13, so the sidecar records their
  rest transforms and the library's socket checks apply):
    LockOn      camera/lock target at the chest-shoulder centre (spec s16.3: not the head)
    VFX_Chest, VFX_Head, VFX_Hand_L/R (fore paws), VFX_Foot_L/R (hind paws)
  plus VFX_Collar, the amber cue and Phase Two brass-shard emitter inside the collar fracture.

Non-exported helpers (use_deform=False): IK_Fore_L/R, IK_Hind_L/R, Pole_Elbow_L/R, Pole_Stifle_L/R.
"""

import bpy
from mathutils import Vector

from bw_pipeline import bw_rig

SUBJECT = "morrowfang"
RIG_TYPE = "quadruped"
LIBRARY_ID = "boss.morrowfang"

# ---- proportion sheet (metres) -------------------------------------------------------------------
P = {
    "withers": 1.64,      # top of the ribcage over the shoulder
    "crest": 1.78,        # top of the bell-metal back armour at the withers hump
    "hip": 1.43,          # top of the croup: 0.21 m below the withers (long fore, low rear)
    "belly": 0.96,        # underside of the chest; 0.89 m of leg reads below it
    "nose_y": -2.03,
    "tail_tip_y": 1.86,
    "fore_paw_y": -0.74,
    "hind_paw_y": 0.85,
    "half_width": 0.38,   # half-width of the ribcage at the chest
    "head_length": 0.77,  # occiput to nose - 0.47 x withers, deliberately oversized
}

CHAIN_COUNT = 6
TAIL_COUNT = 3


def V(x, y, z):
    return Vector((x, y, z))


# ---- bone spec -----------------------------------------------------------------------------------

def _spine_rows():
    return [
        ("Root", None, V(0, 0, 0), V(0, 0, 0.28), True, False),
        ("Pelvis", "Root", V(0, 1.02, 1.30), V(0, 0.60, 1.38), True, False),
        ("Spine_01", "Pelvis", V(0, 0.60, 1.38), V(0, 0.18, 1.44), True, True),
        ("Spine_02", "Spine_01", V(0, 0.18, 1.44), V(0, -0.24, 1.50), True, True),
        ("Chest", "Spine_02", V(0, -0.24, 1.50), V(0, -0.62, 1.54), True, True),
        # the neck DROPS from the withers: a stalking hound carries its head low, and it also keeps the
        # skull clear of the back armour so the head is its own mass from the gameplay camera
        ("Neck_01", "Chest", V(0, -0.62, 1.54), V(0, -0.94, 1.52), True, True),
        ("Neck_02", "Neck_01", V(0, -0.94, 1.52), V(0, -1.22, 1.46), True, True),
        ("Head", "Neck_02", V(0, -1.22, 1.46), V(0, -1.52, 1.38), True, True),
        ("Jaw", "Head", V(0, -1.46, 1.28), V(0, -1.98, 1.16), True, False),
        ("Ear_L", "Head", V(0.14, -1.32, 1.56), V(0.30, -1.24, 2.02), True, False),
        # the broken ear: a stub, kinked outward, ending in a bone shard (spec s16.2 "one broken ear")
        ("Ear_R", "Head", V(-0.14, -1.32, 1.56), V(-0.30, -1.30, 1.74), True, False),
        ("Tail_01", "Pelvis", V(0, 1.02, 1.28), V(0, 1.36, 1.10), True, False),
        ("Tail_02", "Tail_01", V(0, 1.36, 1.10), V(0, 1.64, 0.84), True, True),
        ("Tail_03", "Tail_02", V(0, 1.64, 0.84), V(0, 1.86, 0.58), True, True),
    ]


def _leg_rows():
    rows = []
    for side, sx in (("L", 1.0), ("R", -1.0)):
        rows += [
            # fore limb: the scapula lies back along the ribcage, then the column drops nearly
            # vertically (elbow just behind the shoulder joint, pastern slightly forward of the wrist)
            ("Clavicle_%s" % side, "Chest", V(sx * 0.22, -0.40, 1.56), V(sx * 0.28, -0.62, 1.22), True, False),
            ("UpperArm_%s" % side, "Clavicle_%s" % side, V(sx * 0.28, -0.62, 1.22), V(sx * 0.27, -0.52, 0.80), True, True),
            ("LowerArm_%s" % side, "UpperArm_%s" % side, V(sx * 0.27, -0.52, 0.80), V(sx * 0.28, -0.56, 0.34), True, True),
            ("Hand_%s" % side, "LowerArm_%s" % side, V(sx * 0.28, -0.56, 0.34), V(sx * 0.28, -0.60, 0.12), True, True),
            ("Toe_F_%s" % side, "Hand_%s" % side, V(sx * 0.28, -0.60, 0.12), V(sx * 0.28, -0.88, 0.04), True, True),
            # hind limb: the canine Z - femur down and FORWARD, tibia back to the hock, metatarsus
            # forward again to the paw. This is what makes a pounce compression read as a coiled spring.
            ("Thigh_%s" % side, "Pelvis", V(sx * 0.24, 1.00, 1.24), V(sx * 0.27, 0.80, 0.82), True, False),
            ("Shin_%s" % side, "Thigh_%s" % side, V(sx * 0.27, 0.80, 0.82), V(sx * 0.27, 1.10, 0.44), True, True),
            ("Foot_%s" % side, "Shin_%s" % side, V(sx * 0.27, 1.10, 0.44), V(sx * 0.27, 0.98, 0.12), True, True),
            ("Toe_%s" % side, "Foot_%s" % side, V(sx * 0.27, 0.98, 0.12), V(sx * 0.27, 0.72, 0.04), True, True),
        ]
    return rows


# The chain leaves the collar on the hound's LEFT (+X) and lies on the floor behind it, so that at
# the gameplay camera (yaw 45, pitch 52 - the camera sits front-left and above) it reads as a ground
# line beside the body instead of disappearing under the belly. It is the readable half of the Chain
# Pounce and Dragging Circle telegraphs (spec s16.5). The broken ear is on the opposite side, so the
# two asymmetries do not stack on one flank.
CHAIN_PATH = [
    V(0, -1.06, 0.86),
    V(0.30, -0.86, 0.56),
    V(0.62, -0.56, 0.28),
    V(0.86, -0.16, 0.10),
    V(0.95, 0.32, 0.06),
    V(0.92, 0.82, 0.06),
    V(0.78, 1.34, 0.06),
]


def chain_names():
    return ["Chain_%02d" % (i + 1) for i in range(CHAIN_COUNT)]


def _collar_rows():
    rows = [
        # the collar hangs straight down beneath the throat; the clapper hangs inside it
        ("Collar", "Neck_02", V(0, -1.10, 1.30), V(0, -1.10, 0.86), True, False),
        ("Clapper", "Collar", V(0, -1.10, 1.18), V(0, -1.10, 0.96), True, False),
    ]
    prev = "Collar"
    for i, name in enumerate(chain_names()):
        rows.append((name, prev, CHAIN_PATH[i], CHAIN_PATH[i + 1], True, i > 0))
        prev = name
    return rows


# ---- sockets -------------------------------------------------------------------------------------
# name -> (parent, head, tail). Sockets are deform bones with no weights.
HIT_SOCKETS = {
    "Hit_Jaw_A": ("Jaw", V(0, -1.46, 1.28), V(0, -1.54, 1.26)),
    "Hit_Jaw_B": ("Jaw", V(0, -1.96, 1.18), V(0, -2.04, 1.16)),
    "Hit_Paw_L_A": ("Hand_L", V(0.28, -0.56, 0.30), V(0.28, -0.62, 0.26)),
    "Hit_Paw_L_B": ("Toe_F_L", V(0.28, -0.90, 0.06), V(0.28, -0.98, 0.04)),
    "Hit_Paw_R_A": ("Hand_R", V(-0.28, -0.56, 0.30), V(-0.28, -0.62, 0.26)),
    "Hit_Paw_R_B": ("Toe_F_R", V(-0.28, -0.90, 0.06), V(-0.28, -0.98, 0.04)),
    "Hit_Shoulder_A": ("Chest", V(0, -0.34, 1.32), V(0, -0.42, 1.30)),
    "Hit_Shoulder_B": ("Neck_01", V(0, -0.96, 1.24), V(0, -1.04, 1.22)),
    "Hit_Collar_A": ("Collar", V(0, -1.10, 1.26), V(0, -1.10, 1.18)),
    "Hit_Collar_B": ("Collar", V(0, -1.10, 0.86), V(0, -1.10, 0.78)),
    "Hit_Chain_A": ("Chain_02", CHAIN_PATH[1], CHAIN_PATH[1] + V(0, 0.08, 0)),
    "Hit_Chain_B": ("Chain_04", CHAIN_PATH[3], CHAIN_PATH[3] + V(0, 0.08, 0)),
    "Hit_Chain_C": ("Chain_06", CHAIN_PATH[6], CHAIN_PATH[6] + V(0, 0.08, 0)),
}
# consecutive-socket capsule chains the combat framework bakes into hit shapes / a HurtboxTrack
HIT_CHAINS = {
    "jaw": ["Hit_Jaw_A", "Hit_Jaw_B"],
    "paw_l": ["Hit_Paw_L_A", "Hit_Paw_L_B"],
    "paw_r": ["Hit_Paw_R_A", "Hit_Paw_R_B"],
    "shoulder": ["Hit_Shoulder_A", "Hit_Shoulder_B"],
    "collar": ["Hit_Collar_A", "Hit_Collar_B"],
    "chain": ["Hit_Chain_A", "Hit_Chain_B", "Hit_Chain_C"],
}
# suggested capsule radius per chain (metres) - the art extent; the baker owns the final numbers
HIT_RADIUS = {"jaw": 0.28, "paw_l": 0.21, "paw_r": 0.21, "shoulder": 0.46, "collar": 0.24, "chain": 0.10}

VFX_SOCKETS = {
    "LockOn": ("Chest", V(0, -0.38, 1.44), V(0, -0.46, 1.44)),
    "VFX_Chest": ("Chest", V(0, -0.52, 1.14), V(0, -0.60, 1.14)),
    "VFX_Head": ("Head", V(0, -1.70, 1.44), V(0, -1.78, 1.42)),
    "VFX_Hand_L": ("Toe_F_L", V(0.28, -0.84, 0.06), V(0.28, -0.92, 0.06)),
    "VFX_Hand_R": ("Toe_F_R", V(-0.28, -0.84, 0.06), V(-0.28, -0.92, 0.06)),
    "VFX_Foot_L": ("Toe_L", V(0.27, 0.80, 0.06), V(0.27, 0.72, 0.06)),
    "VFX_Foot_R": ("Toe_R", V(-0.27, 0.80, 0.06), V(-0.27, 0.72, 0.06)),
    "VFX_Collar": ("Collar", V(0, -1.02, 1.06), V(0, -0.94, 1.06)),
}
SOCKETS = dict(HIT_SOCKETS)
SOCKETS.update(VFX_SOCKETS)


def _socket_rows():
    return [(name, parent, head, tail, True, False) for name, (parent, head, tail) in sorted(SOCKETS.items())]


def morrowfang_spec():
    return _spine_rows() + _leg_rows() + _collar_rows() + _socket_rows()


def expected_bones():
    """Every bone the exported rig must carry (declared to bw_validate via `bw_expected_bones`)."""
    return [row[0] for row in morrowfang_spec()]


# ---- helpers / constraints -------------------------------------------------------------------

FORE_PAW_REST = {"L": V(0.28, -0.60, 0.12), "R": V(-0.28, -0.60, 0.12)}
HIND_PAW_REST = {"L": V(0.27, 0.98, 0.12), "R": V(-0.27, 0.98, 0.12)}


def add_helpers(arm):
    """Non-deform IK targets and poles + the constraints that drive the four limbs.

    Fore limb: IK on LowerArm (chain 2 = UpperArm + LowerArm) to IK_Fore_<side>, and Hand copies the
    target's rotation, so keying the target's position and pitch places the paw and keeps the pad flat.
    Hind limb: IK on Shin (chain 2 = Thigh + Shin) to IK_Hind_<side>, Foot copies the rotation.
    Same shape as the player rig, so its authoring model transfers unchanged."""
    H = bw_rig.add_helper_bone
    cons = {}
    bpy.context.scene.frame_set(0)
    for side, sx in (("L", 1.0), ("R", -1.0)):
        fp = FORE_PAW_REST[side]
        hp = HIND_PAW_REST[side]
        H(arm, "IK_Fore_%s" % side, "Root", fp, fp + V(0, -0.14, 0))
        H(arm, "IK_Hind_%s" % side, "Root", hp, hp + V(0, -0.14, 0))
        # a hound's elbow points backwards (+Y); its stifle points forwards (-Y)
        H(arm, "Pole_Elbow_%s" % side, "Root", V(sx * 0.32, 0.95, 0.85), V(sx * 0.32, 0.95, 0.95))
        H(arm, "Pole_Stifle_%s" % side, "Root", V(sx * 0.32, -0.45, 0.85), V(sx * 0.32, -0.45, 0.95))
    for side in ("L", "R"):
        ik = bw_rig.add_ik(arm, "LowerArm_%s" % side, "IK_Fore_%s" % side, 2, pole="Pole_Elbow_%s" % side, name="IK")
        ang, err = bw_rig.tune_pole_angle(arm, ik, ["UpperArm_%s" % side, "LowerArm_%s" % side])
        cons["ik_fore_%s" % side.lower()] = (ik, ang, err)
        bw_rig.add_copy_rotation(arm, "Hand_%s" % side, "IK_Fore_%s" % side, name="CopyRot")
        ik = bw_rig.add_ik(arm, "Shin_%s" % side, "IK_Hind_%s" % side, 2, pole="Pole_Stifle_%s" % side, name="IK")
        ang, err = bw_rig.tune_pole_angle(arm, ik, ["Thigh_%s" % side, "Shin_%s" % side])
        cons["ik_hind_%s" % side.lower()] = (ik, ang, err)
        bw_rig.add_copy_rotation(arm, "Foot_%s" % side, "IK_Hind_%s" % side, name="CopyRot")
    return cons


def build_rig(subject=SUBJECT):
    arm = bw_rig.build_from_spec(subject, morrowfang_spec())
    arm["bw_rig_type"] = RIG_TYPE
    arm["bw_expected_bones"] = ",".join(expected_bones())
    arm["bw_chain_count"] = CHAIN_COUNT
    return arm


def socket_contract(arm):
    """The rig contract this boss publishes to the combat/presentation side: every socket, its parent
    bone and its rest head in the hound's local frame, plus the capsule chains and their art radii.
    Written into clips.json so C2 (boss brain / hit shapes) can bind without opening Blender."""
    out = {"hitChains": {}, "sockets": {}, "lockOn": "LockOn",
           "note": "sockets are deform bones with no weights; a capsule spans each consecutive pair of a hitChain"}
    for name in sorted(SOCKETS):
        b = arm.data.bones[name]
        out["sockets"][name] = {
            "parent": b.parent.name if b.parent else None,
            "head": [round(v, 4) for v in b.head_local],
            "tail": [round(v, 4) for v in b.tail_local],
        }
    for chain, names in sorted(HIT_CHAINS.items()):
        out["hitChains"][chain] = {"sockets": list(names), "artRadius": HIT_RADIUS[chain]}
    return out
