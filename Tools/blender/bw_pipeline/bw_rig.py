"""bw_rig - spec s25.4 bone hierarchy, built programmatically, plus deform-socket helpers.

Conventions (SHARED_CONTRACTS s13 / A2 sE):
  * one armature object <subject>, armature data <subject>_rig, root bone Root at the origin
  * character authored facing -Y, +Z up, 1 BU = 1 m; the character's LEFT is +X
  * sockets (Weapon_R, Weapon_L_Helper, LockOn, VFX_*, wpn_*) are DEFORM bones with NO weights so
    both FBX use_armature_deform_only=True and glTF export_def_bones=True keep them
    (A2 B.3: a non-deform socket bone is silently dropped)
Only the humanoid is implemented; the API is general (build_from_spec / add_socket) so a
quadruped/boss variant can be added later by B5 without touching this file's callers.
"""

import bpy
from mathutils import Vector

# ---- canonical name lists (validators import these) --------------------------------------------

CORE_BONES = [
    "Root", "Pelvis", "Spine_01", "Spine_02", "Chest", "Neck", "Head",
    "Clavicle_L", "Clavicle_R", "UpperArm_L", "UpperArm_R", "LowerArm_L", "LowerArm_R",
    "Hand_L", "Hand_R", "Thigh_L", "Thigh_R", "Shin_L", "Shin_R", "Foot_L", "Foot_R",
    "Toe_L", "Toe_R", "Weapon_R", "Weapon_L_Helper",
]
# Weapon_R / Weapon_L_Helper are in the s25.4 bone list AND are sockets (deform, unweighted).
# Player socket set per SHARED_CONTRACTS s13 (A5 accepted 2026-09-05): feet split L/R, head added.
SOCKET_BONES = [
    "Weapon_R", "Weapon_L_Helper", "LockOn",
    "VFX_Chest", "VFX_Hand_L", "VFX_Hand_R", "VFX_Foot_L", "VFX_Foot_R", "VFX_Head",
]
# Weapon-rig sockets (SHARED_CONTRACTS s13): wpn_root coincides with the grip (Weapon_R);
# the hit capsule chain is consecutive pairs base->mid, mid->tip (Glaive adds tip->hook).
WEAPON_CHAIN_SOCKETS = ["wpn_root", "wpn_base", "wpn_mid", "wpn_tip"]
WEAPON_HOOK_SOCKET = "wpn_hook"   # Thorn Glaive only
ALL_SOCKETS = SOCKET_BONES + WEAPON_CHAIN_SOCKETS
MANTLE_PREFIX = "Mantle_"
ROOT_BONE = "Root"


def mantle_names(count):
    return ["%s%02d" % (MANTLE_PREFIX, i) for i in range(1, int(count) + 1)]


def expected_bones(mantle_count=1, include_weapon_chain=True):
    """Full required bone set for a humanoid with `mantle_count` mantle bones (>= 1).

    include_weapon_chain=True is the smoke/test default (the weapon chain rides on the humanoid).
    Production player rigs carry the weapon chain on the separate weapon armature instead, so B4
    validates the player rig with include_weapon_chain=False and the weapon rigs against
    WEAPON_CHAIN_SOCKETS (+ WEAPON_HOOK_SOCKET for the glaive)."""
    names = list(CORE_BONES) + mantle_names(max(1, mantle_count))
    sockets = list(SOCKET_BONES) + (list(WEAPON_CHAIN_SOCKETS) if include_weapon_chain else [])
    for s in sockets:
        if s not in names:
            names.append(s)
    return names


# ---- spec table: (name, parent, head, tail, deform, connect) at scale 1.0 (1.80 m humanoid) ----
# Character faces -Y. Left side = +X.

def humanoid_spec(scale=1.0, mantle_count=2):
    s = float(scale)

    def v(x, y, z):
        return Vector((x * s, y * s, z * s))

    spec = [
        # name,            parent,        head,                 tail,                  deform, connect
        ("Root",           None,          v(0, 0, 0),           v(0, 0, 0.25),         True,  False),
        ("Pelvis",         "Root",        v(0, 0, 0.95),        v(0, 0, 1.05),         True,  False),
        ("Spine_01",       "Pelvis",      v(0, 0, 1.05),        v(0, 0, 1.17),         True,  True),
        ("Spine_02",       "Spine_01",    v(0, 0, 1.17),        v(0, 0, 1.29),         True,  True),
        ("Chest",          "Spine_02",    v(0, 0, 1.29),        v(0, 0, 1.46),         True,  True),
        ("Neck",           "Chest",       v(0, 0, 1.46),        v(0, 0, 1.56),         True,  True),
        ("Head",           "Neck",        v(0, 0, 1.56),        v(0, 0, 1.80),         True,  True),
    ]
    for side, sx in (("L", 1.0), ("R", -1.0)):
        spec += [
            ("Clavicle_%s" % side, "Chest",              v(0.04 * sx, 0, 1.43), v(0.18 * sx, 0, 1.43), True, False),
            ("UpperArm_%s" % side, "Clavicle_%s" % side, v(0.18 * sx, 0, 1.43), v(0.46 * sx, 0, 1.43), True, True),
            ("LowerArm_%s" % side, "UpperArm_%s" % side, v(0.46 * sx, 0, 1.43), v(0.72 * sx, 0, 1.43), True, True),
            ("Hand_%s" % side,     "LowerArm_%s" % side, v(0.72 * sx, 0, 1.43), v(0.82 * sx, 0, 1.43), True, True),
            ("Thigh_%s" % side,    "Pelvis",             v(0.10 * sx, 0, 0.95), v(0.10 * sx, 0, 0.50), True, False),
            ("Shin_%s" % side,     "Thigh_%s" % side,    v(0.10 * sx, 0, 0.50), v(0.10 * sx, 0, 0.08), True, True),
            ("Foot_%s" % side,     "Shin_%s" % side,     v(0.10 * sx, 0, 0.08), v(0.10 * sx, -0.14, 0.02), True, True),
            ("Toe_%s" % side,      "Foot_%s" % side,     v(0.10 * sx, -0.14, 0.02), v(0.10 * sx, -0.22, 0.0), True, True),
        ]
    # weapon bones: Weapon_R in the right hand pointing forward (-Y); helper in the left hand
    spec += [
        ("Weapon_R",        "Hand_R", v(-0.82, 0, 1.43),   v(-0.82, -0.20, 1.43), True, False),
        ("Weapon_L_Helper", "Hand_L", v(0.82, 0, 1.43),    v(0.82, -0.12, 1.43),  True, False),
    ]
    # mantle chain hanging down the back (+Y) from the chest
    z0, y0 = 1.44, 0.10
    prev = "Chest"
    for i, name in enumerate(mantle_names(mantle_count)):
        head = v(0, y0 + 0.02 * i, z0 - 0.16 * i)
        tail = v(0, y0 + 0.02 * (i + 1), z0 - 0.16 * (i + 1))
        spec.append((name, prev, head, tail, True, i > 0))
        prev = name
    # sockets (deform, no weights). LockOn at sternum height; VFX_Foot_L/R on each foot; VFX_Head at the crown.
    spec += [
        ("LockOn",     "Chest",  v(0, 0, 1.30),        v(0, -0.08, 1.30), True, False),
        ("VFX_Chest",  "Chest",  v(0, -0.12, 1.36),    v(0, -0.20, 1.36), True, False),
        ("VFX_Hand_L", "Hand_L", v(0.80, -0.03, 1.43), v(0.80, -0.11, 1.43), True, False),
        ("VFX_Hand_R", "Hand_R", v(-0.80, -0.03, 1.43), v(-0.80, -0.11, 1.43), True, False),
        ("VFX_Foot_L", "Foot_L", v(0.10, -0.06, 0.01), v(0.10, -0.14, 0.01), True, False),
        ("VFX_Foot_R", "Foot_R", v(-0.10, -0.06, 0.01), v(-0.10, -0.14, 0.01), True, False),
        ("VFX_Head",   "Head",   v(0, 0, 1.80),        v(0, -0.08, 1.80), True, False),
        # weapon chain along Weapon_R (root at the grip, base just ahead, tip 1.0 m forward at scale 1)
        ("wpn_root",   "Weapon_R", v(-0.82, 0.0, 1.43),   v(-0.82, -0.05, 1.43), True, False),
        ("wpn_base",   "Weapon_R", v(-0.82, -0.05, 1.43), v(-0.82, -0.10, 1.43), True, False),
        ("wpn_mid",    "Weapon_R", v(-0.82, -0.50, 1.43), v(-0.82, -0.55, 1.43), True, False),
        ("wpn_tip",    "Weapon_R", v(-0.82, -1.00, 1.43), v(-0.82, -1.05, 1.43), True, False),
    ]
    return spec


# ---- builders ---------------------------------------------------------------------------------

def _enter_edit(arm_obj):
    bpy.ops.object.mode_set(mode="OBJECT") if bpy.context.object and bpy.context.object.mode != "OBJECT" else None
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")


def _leave_edit():
    bpy.ops.object.mode_set(mode="OBJECT")


def build_from_spec(name, spec, collection=None):
    """Create armature object `name` (data `<name>_rig`) from a spec list of
    (bone, parent, head, tail, deform, connect). Returns the armature object."""
    if name in bpy.data.objects:
        raise ValueError("object %r already exists (rig build must start from a clean scene)" % name)
    arm_data = bpy.data.armatures.new(name + "_rig")
    arm = bpy.data.objects.new(name, arm_data)
    (collection or bpy.context.scene.collection).objects.link(arm)
    _enter_edit(arm)
    eb = arm_data.edit_bones
    for bone_name, parent, head, tail, deform, connect in spec:
        b = eb.new(bone_name)
        b.head = head
        b.tail = tail
        b.use_deform = bool(deform)
        if parent is not None:
            b.parent = eb[parent]
            b.use_connect = bool(connect) and (eb[parent].tail - Vector(head)).length < 1e-6
    _leave_edit()
    arm_data.display_type = "OCTAHEDRAL"
    return arm


def build_humanoid(name, scale=1.0, mantle_count=2, collection=None):
    """Spec s25.4 humanoid + all sockets as deform bones. `name` becomes the armature object
    name (= <subject>), data `<subject>_rig`."""
    if mantle_count < 1:
        raise ValueError("mantle_count must be >= 1 (spec: Mantle_01..n)")
    arm = build_from_spec(name, humanoid_spec(scale, mantle_count), collection)
    arm["bw_mantle_count"] = int(mantle_count)
    arm["bw_rig_type"] = "humanoid"
    return arm


def add_socket(arm, name, parent, head, tail, deform=True):
    """Add a socket bone (deform=True, never weighted) under `parent`. Idempotent: an existing
    bone of that name is repositioned/re-parented instead of duplicated."""
    _enter_edit(arm)
    eb = arm.data.edit_bones
    b = eb.get(name) or eb.new(name)
    b.head = Vector(head)
    b.tail = Vector(tail)
    b.use_deform = bool(deform)
    b.use_connect = False
    b.parent = eb[parent]
    _leave_edit()
    return arm.data.bones[name]


def remove_bone(arm, name):
    """Delete a bone (used by smoke_rig --break delete_socket). Returns True if removed."""
    _enter_edit(arm)
    eb = arm.data.edit_bones
    b = eb.get(name)
    if b is not None:
        eb.remove(b)
    _leave_edit()
    return b is not None


# ---- queries used by validators ----------------------------------------------------------------

def root_bones(arm_data):
    return [b.name for b in arm_data.bones if b.parent is None]


def bone_names(arm_data):
    return [b.name for b in arm_data.bones]


def socket_names_present(arm_data):
    return [b.name for b in arm_data.bones if b.name in ALL_SOCKETS]


def mantle_count_of(arm):
    n = arm.get("bw_mantle_count")
    if n is None:
        n = len([b for b in arm.data.bones if b.name.startswith(MANTLE_PREFIX)])
    return int(n)


def skinned_meshes(arm):
    """Mesh objects deformed by `arm` (Armature modifier pointing at it, or parented)."""
    out = []
    for ob in bpy.data.objects:
        if ob.type != "MESH":
            continue
        mods = [m for m in ob.modifiers if m.type == "ARMATURE" and m.object == arm]
        if mods or ob.parent == arm:
            out.append(ob)
    return out


def deform_bone_names(arm_data):
    return {b.name for b in arm_data.bones if b.use_deform}
