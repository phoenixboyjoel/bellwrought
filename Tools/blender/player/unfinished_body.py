"""unfinished_body - The Unfinished's mesh: ceremonial armour segments, wax-bound cloth, bell mask.

Every part is a bmesh primitive placed from the proportion sheet (A5 s2.1) and rigidly weighted to
one bone (segmented ceremonial armour reads correctly as rigid plates; joints are capped with
rounded ends so bends never tear). Silhouette features >= 0.12 m (D-016); everything smaller is a
value band on the atlas. Palette A5 s1.3.
"""

import math

from mathutils import Matrix, Vector

from bw_pipeline import bw_mesh
from bw_pipeline.bw_mesh import hex_rgb, scale_rgb

from unfinished_rig import P, V, hand_rest

PAL = {
    "soot": hex_rgb("#15161A"), "iron": hex_rgb("#4A5460"), "iron_hi": hex_rgb("#7C8794"), "iron_body": hex_rgb("#2C3138"),
    "cloth": hex_rgb("#D9CDB4"), "cloth_sh": hex_rgb("#9E9377"), "wax": hex_rgb("#B9A98A"), "ember": hex_rgb("#8E3A2A"),
    "bone": hex_rgb("#D3C8B0"), "bone_sh": hex_rgb("#A79C84"),
}
FAMILY_SURFACE = {"iron": (0.70, 0.45), "cloth": (0.88, 0.0), "bone": (0.75, 0.0), "wax": (0.55, 0.0)}


def styles(pm):
    pm.style("iron_dark", base=PAL["iron_body"], light=PAL["iron"], shadow=PAL["soot"], noise=0.10, steps=3, warmcool=0.03)
    pm.style("iron_arm", base=scale_rgb(PAL["iron_body"], 1.15), light=PAL["iron_hi"], shadow=PAL["soot"], noise=0.10, steps=3,
             bands=[(0.30, 0.36, PAL["soot"]), (0.62, 0.68, PAL["soot"])])
    pm.style("soot", base=PAL["soot"], light=scale_rgb(PAL["soot"], 1.6), shadow=scale_rgb(PAL["soot"], 0.6), noise=0.06, steps=2)
    pm.style("cloth", base=PAL["cloth"], light=scale_rgb(PAL["cloth"], 1.06), shadow=PAL["cloth_sh"], noise=0.12, steps=3, warmcool=0.05)
    pm.style("cloth_wrap", base=PAL["cloth"], light=scale_rgb(PAL["cloth"], 1.05), shadow=PAL["cloth_sh"], noise=0.10, steps=3,
             bands=[(0.22, 0.27, PAL["cloth_sh"]), (0.48, 0.53, PAL["cloth_sh"]), (0.74, 0.79, PAL["cloth_sh"])])
    pm.style("ember", base=PAL["ember"], light=scale_rgb(PAL["ember"], 1.2), shadow=scale_rgb(PAL["ember"], 0.6), noise=0.10, steps=2)
    pm.style("wax", base=PAL["wax"], light=scale_rgb(PAL["wax"], 1.08), shadow=scale_rgb(PAL["wax"], 0.78), noise=0.06, steps=2)
    # bell mask: pale, top-lit (flip: v=1 is the crown), horizontal slot on the front half only
    # slot: front half only (u 0.75 = -Y), ~95 deg wide, ~0.03 m tall (a value band, not a visor); the rim
    # band (v 0..0.06) darkens the broken lower edge
    pm.style("bone_mask", base=PAL["bone"], light=scale_rgb(PAL["bone"], 1.08), shadow=PAL["bone_sh"], noise=0.08, steps=3,
             patches=[(0.62, 0.88, 0.50, 0.56, PAL["soot"]), (0.0, 1.0, 0.0, 0.06, PAL["bone_sh"])])
    # mantle outer face (fix wave 2, defect 9): a MID-value warm cloth band (albedo Y ~0.10) so it separates from the
    # bone mask / shoulder wrap (Y ~0.59) and from the iron (Y ~0.03); v runs shoulder -> hem. Two edges keep it off
    # the head: a dark collar line (v 0-0.08 ~ 0.048 m) where it meets the pale shoulder wrap, and a dark stitch line
    # (0.042 m) above a pale hem band (0.06 m) at the bottom - both over the 0.04 m D-016 texture floor.
    pm.style("mantle", base=hex_rgb("#5E5849"), light=hex_rgb("#786F5C"), shadow=hex_rgb("#403B31"), grad="v", flip=True, steps=3,
             noise=0.10, warmcool=0.04,
             bands=[(0.0, 0.08, hex_rgb("#2E2A24")), (0.83, 0.90, hex_rgb("#3A342C")), (0.90, 1.0, PAL["cloth"])])


def _tube_bone(pm, p0, p1, r0, r1, bone, mat, cell, seg=8, sx=1.0, sy=1.0, smooth=True):
    return pm.tube(p0, p1, r0, r1, bone, mat, cell, segments=seg, sx=sx, sy=sy, smooth=smooth)


def build_body(pm):
    styles(pm)
    Vv = V
    # ---- feet: oversized sabatons (0.32 x 0.16) --------------------------------------------------
    for side, sx in (("L", 1.0), ("R", -1.0)):
        x = sx * (P["hip_half"] + 0.02)
        pm.box((x, -0.02, 0.055), (0.16, 0.20, 0.10), "Foot_%s" % side, "iron", "iron_dark", bevel=0.018)
        pm.box((x, -0.185, 0.045), (0.15, 0.14, 0.085), "Toe_%s" % side, "iron", "iron_dark", bevel=0.016)
        pm.box((x, 0.01, 0.115), (0.13, 0.13, 0.05), "Foot_%s" % side, "iron", "iron_dark", bevel=0.012)   # ankle cuff
        # legs: greave + knee cap + thigh plate
        k = Vv(x - sx * 0.01, -0.02, P["knee"])
        _tube_bone(pm, (x, 0.0, 0.12), (x - sx * 0.01, -0.015, 0.48), 0.062, 0.078, "Shin_%s" % side, "iron", "iron_dark", sy=0.95)
        pm.sphere(k, 0.085, "Thigh_%s" % side, "iron", "iron_dark", u=8, v=6, scale=(1.0, 1.0, 0.85))
        _tube_bone(pm, (x - sx * 0.01, -0.02, 0.55), (x - sx * 0.005, 0.0, 0.94), 0.088, 0.105, "Thigh_%s" % side, "iron", "iron_dark", sy=0.92)
    # ---- pelvis + tassets -----------------------------------------------------------------------
    pm.box((0, 0, 1.00), (0.34, 0.24, 0.15), "Pelvis", "iron", "iron_dark", bevel=0.02)
    for i in range(6):
        a = math.radians(30 + i * 60)
        cx, cy = 0.19 * math.sin(a), 0.14 * math.cos(a)
        rot = Matrix.Rotation(-a, 4, "Z") @ Matrix.Rotation(math.radians(10), 4, "X")
        pm.box((cx, cy, 0.87), (0.13, 0.03, 0.21), "Pelvis", "iron", "iron_dark", rot=rot, bevel=0.006)
    # ---- torso: waist, wax binding, chest plate -----------------------------------------------
    _tube_bone(pm, (0, 0, 1.055), (0, 0, 1.18), 0.15, 0.155, "Spine_01", "iron", "iron_dark", sy=0.8)
    _tube_bone(pm, (0, 0, 1.095), (0, 0, 1.15), 0.165, 0.165, "Spine_01", "wax", "wax", sy=0.8)
    _tube_bone(pm, (0, 0, 1.18), (0, 0, 1.305), 0.155, 0.19, "Spine_02", "iron", "iron_dark", sy=0.76)
    _tube_bone(pm, (0, 0, 1.30), (0, 0, 1.50), 0.19, 0.225, "Chest", "iron", "iron_dark", sy=0.72)
    pm.box((0, -0.15, 1.42), (0.26, 0.05, 0.16), "Chest", "iron", "iron_dark", bevel=0.012)           # breast plate ridge
    # diagonal funerary sash: left shoulder -> right hip (two rigid segments)
    pm.strip([(0.15, -0.17, 1.50), (0.02, -0.19, 1.30)], 0.14, 0.03, "Chest", "cloth", "cloth", widths=[0.15, 0.13])
    pm.strip([(0.02, -0.19, 1.30), (-0.12, -0.17, 1.08), (-0.17, -0.14, 0.98)], 0.13, 0.03, "Spine_01", "cloth", "cloth",
             widths=[0.13, 0.12, 0.10])
    # ---- neck + bell mask --------------------------------------------------------------------
    _tube_bone(pm, (0, 0, 1.48), (0, 0, 1.62), 0.062, 0.058, "Neck", "iron", "soot")
    top = P["mask_top"]
    # bell profile, rim first: flared lip (0.33 m wide), a real waist (0.23 m), shoulder, narrow crown -
    # read as a bell from the side and from above, never a smooth dome; the broken lower edge is a
    # per-segment rim jitter of up to 0.11 m (spec: broken lower edge, no eye holes)
    profile = [(0.165, top - 0.35), (0.160, top - 0.32), (0.125, top - 0.26), (0.115, top - 0.22), (0.128, top - 0.15),
               (0.118, top - 0.09), (0.095, top - 0.04), (0.05, top - 0.008), (0.0, top)]
    jitter = [0.0, 0.05, 0.11, 0.03, 0.0, 0.07, 0.10, 0.06, 0.0, 0.04, 0.09, 0.05]
    pm.lathe(profile, "Head", "bone", "bone_mask", segments=12, matrix=Matrix.Translation((0, -0.005, 0)),
             cap_top=False, cap_bottom=False, rim_jitter=jitter, jitter_index=0, u_offset=0.0)
    # clapper stub visible below the broken rim
    _tube_bone(pm, (0, -0.005, 1.57), (0, -0.005, 1.45), 0.026, 0.02, "Head", "iron", "soot", seg=6)
    pm.sphere((0, -0.005, 1.44), 0.032, "Head", "iron", "soot", u=6, v=4)
    # ---- shoulders --------------------------------------------------------------------------
    # left: pale funerary cloth wrap (the facing wedge with the mask top)
    pm.sphere((0.255, 0.0, 1.505), 0.135, "Clavicle_L", "cloth", "cloth", u=10, v=7, scale=(1.0, 0.92, 0.82))
    pm.box((0.24, 0.0, 1.43), (0.14, 0.16, 0.08), "Clavicle_L", "cloth", "cloth_wrap", bevel=0.02)
    # right: angular iron pauldron + one ember strap
    rot = Matrix.Rotation(math.radians(-18), 4, "Y")
    pm.box((-0.235, 0.0, 1.535), (0.17, 0.15, 0.06), "Clavicle_R", "iron", "iron_dark", rot=rot, bevel=0.01)
    pm.box((-0.16, 0.0, 1.545), (0.09, 0.24, 0.035), "Chest", "cloth", "ember", bevel=0.005)
    # ---- arms ---------------------------------------------------------------------------------
    for side, sx, k in (("L", 1.0, 1.0), ("R", -1.0, P["arm_r_scale"])):
        sh = Vv(sx * P["shoulder_half"], 0.0, P["shoulder_z"])
        el = sh + Vv(sx * 0.09, -0.02, -0.29) * k
        wr, tip = hand_rest(side)
        fam, cell = ("cloth", "cloth_wrap") if side == "L" else ("iron", "iron_arm")
        _tube_bone(pm, sh + Vv(0, 0, -0.02), el, 0.074, 0.062, "UpperArm_%s" % side, fam, cell)
        pm.sphere(el, 0.066, "LowerArm_%s" % side, fam, cell if side == "L" else "iron_dark", u=8, v=6)
        _tube_bone(pm, el, wr, 0.062, 0.052, "LowerArm_%s" % side, fam, cell)
        if side == "L":
            for t in (0.35, 0.7):
                c = el.lerp(wr, t)
                _tube_bone(pm, c + Vv(0, 0, 0.022), c - Vv(0, 0, 0.022), 0.066, 0.066, "LowerArm_L", "wax", "wax")
        else:
            pm.sphere(sh + Vv(-0.02, 0, 0.0), 0.075, "UpperArm_R", "iron", "iron_dark", u=8, v=6)
        # mitt / gauntlet: 1.3x hands, pointing forward from the wrist
        hc = wr + Vv(0, -0.10, -0.01)
        pm.box(hc, (0.105, 0.21, 0.075), "Hand_%s" % side, fam, "cloth" if side == "L" else "iron_dark", bevel=0.018)
        pm.box(wr + Vv(0, -0.14, 0.03), (0.09, 0.08, 0.03), "Hand_%s" % side, fam, "cloth_wrap" if side == "L" else "iron_arm", bevel=0.008)
    # ---- mantle (fix wave 2, defect 9): ONE continuous ribbon over the four Mantle bones (rings weighted per bone so it
    # bends at the joints, A5 s8 cloth rule) with a shallow OUTWARD fold (6-point section, 0.035 m deep: the two outer
    # half-faces take different light, so it stops reading as one flat plate), the outer face on its own mid-value cell
    # ("mantle"), ember lining on the body side, and two ragged tails (0.06-0.07 m wide, 0.10-0.13 m long) breaking the hem.
    chain = [Vv(0.20, 0.09, 1.50), Vv(0.20, 0.15, 1.36), Vv(0.19, 0.19, 1.22), Vv(0.18, 0.22, 1.08), Vv(0.17, 0.24, 0.94)]
    widths = [0.28, 0.28, 0.27, 0.26, 0.24, 0.22, 0.20, 0.18, 0.16]
    back = Vv(0.0, 0.05, 0.0)   # sits clear of the shoulder wrap
    points, bones = [], []
    for i in range(4):
        a, b = chain[i] + back, chain[i + 1] + back
        points += [a, (a + b) / 2.0]
        bones += ["Mantle_%02d" % (i + 1)] * 2
    points.append(chain[4] + back)
    bones.append("Mantle_04")
    hw, t, d = 0.14, 0.022, 0.035
    # local +Y of the strip frame points toward the body (-Y world) for this path; the fold bulges away from it (-Y local)
    fold = [(-hw, -d * 0.2), (0.0, -d), (hw, -d * 0.2), (hw, t - d * 0.2), (0.0, t - d * 0.55), (-hw, t - d * 0.2)]
    verts, faces = pm.strip(points, 0.28, t, "Mantle_01", "cloth", "mantle", widths=widths, ring_bones=bones,
                            width_dir=(1.0, 0.0, 0.0), profile=fold)   # width across the back; the wide faces then face +/-Y
    pm.recell(faces, "ember", predicate=lambda f: f.normal.y < -0.3)   # body-facing side only = inner lining
    hem = chain[4] + back
    for (dx, L, w) in ((-0.07, 0.13, 0.07), (0.05, 0.10, 0.06)):
        pm.strip([hem + Vv(dx, 0.0, 0.0), hem + Vv(dx * 1.2, 0.02, -L)], w, 0.012, "Mantle_04", "cloth", "mantle",
                 widths=[w, w * 0.7], width_dir=(1.0, 0.0, 0.0))
    return pm


def materials_for(subject, pm, image):
    mats = {}
    for fam in sorted(pm.mat_ids):
        rough, metal = FAMILY_SURFACE[fam]
        mats[fam] = bw_mesh.make_material("m_%s_%s" % (subject, fam), image, rough, metal)
    return mats
