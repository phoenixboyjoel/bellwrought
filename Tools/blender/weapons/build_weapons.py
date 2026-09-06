# Tools/blender/weapons/build_weapons.py - generate the three BELLWROUGHT weapon sources (B4, F1-04).
# Run: blender --background --factory-startup --python Tools/blender/weapons/build_weapons.py --
#        --out "Q:\PFS-Media\source\weapons" [--weapon vigil_blade|grave_maul|thorn_glaive|all] [--version 0.1.0]
# Writes <out>\bellwrought_<subject>\bellwrought_<subject>.blend (+ t_<subject>_bc packed inside).
# Every mesh is built procedurally here (bmesh); no downloaded models, no traced reference (spec s4.2).
# Weapon frame: grip (wpn_root) at the origin, blade along -Y (= player Weapon_R direction, roll 0),
# +Z up, blade flat in the XY plane (width along X, thickness along Z) so the fixed elevated camera
# sees the flat when the blade is held forward.
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))

import bpy  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

from bw_pipeline import bw_args, bw_log, bw_mesh, bw_rig, check_blender_version  # noqa: E402
from bw_pipeline.bw_mesh import hex_rgb, scale_rgb  # noqa: E402

SCRIPT = "build_weapons"
WEAPONS = ("vigil_blade", "grave_maul", "thorn_glaive")

# A5 s1.3 / s1.5 palette (sRGB hex) and URP-ish material scalars (roughness, metallic)
PAL = {
    "soot": hex_rgb("#15161A"), "iron": hex_rgb("#4A5460"), "iron_hi": hex_rgb("#7C8794"),
    "brass": hex_rgb("#8A6B2F"), "brass_hi": hex_rgb("#C29A4A"),
    "cloth": hex_rgb("#D9CDB4"), "cloth_sh": hex_rgb("#9E9377"), "wax": hex_rgb("#B9A98A"),
    "ember": hex_rgb("#8E3A2A"), "wood": hex_rgb("#3A2A1E"), "wood_hi": hex_rgb("#5A4330"),
    "stone": hex_rgb("#232326"), "stone_hi": hex_rgb("#3B3B41"), "grip": hex_rgb("#2A2622"),
}
# fix wave 2 (defect 9): weapon iron dropped from metallic 0.75 -> 0.25. At 0.75 the painted value bands are
# almost entirely specular, so under the arena's few lights every blade collapsed to one dark grey and the
# authored edge highlight never appeared (measured: vigil weapon meanY 0.124-0.287 vs iron limbs 0.09-0.11,
# Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\weaponread_before.json). D-016 asks for painted value
# bands, not physical metal, so the diffuse term has to carry the read.
FAMILY_SURFACE = {"iron": (0.45, 0.25), "brass": (0.45, 0.6), "cloth": (0.85, 0.0), "wax": (0.5, 0.0),
                  "wood": (0.75, 0.0), "stone": (0.8, 0.0), "bone": (0.6, 0.0)}

# Capsule chain per A3 s5.1 / SHARED_CONTRACTS s13 (metres along -Y from the grip; radius; band)
CHAINS = {
    "vigil_blade": {"reach": 1.35, "sockets": {"wpn_base": 0.10, "wpn_mid": 0.725, "wpn_tip": 1.35},
                    "chain": [["wpn_base", "wpn_mid", 0.09, "Blade"], ["wpn_mid", "wpn_tip", 0.09, "Blade"]]},
    "grave_maul": {"reach": 1.55, "sockets": {"wpn_base": 0.10, "wpn_mid": 1.20, "wpn_tip": 1.55},
                   "chain": [["wpn_base", "wpn_mid", 0.06, "Haft"], ["wpn_mid", "wpn_tip", 0.22, "Head"]]},
    "thorn_glaive": {"reach": 2.25, "sockets": {"wpn_base": 0.10, "wpn_mid": 1.00, "wpn_tip": 1.75, "wpn_hook": 2.25},
                     "chain": [["wpn_base", "wpn_mid", 0.05, "Shaft"], ["wpn_mid", "wpn_tip", 0.05, "Shaft"], ["wpn_tip", "wpn_hook", 0.10, "Blade"]]},
}
# second-hand grip distance along the blade axis from wpn_root (two-handers); None = one-handed
SECOND_GRIP = {"vigil_blade": 0.14, "grave_maul": 0.45, "thorn_glaive": 0.70}
LIBRARY_ID = {"vigil_blade": "weapon.vigil_blade", "grave_maul": "weapon.grave_maul", "thorn_glaive": "weapon.thorn_glaive"}


def rot_z_to_y_neg():
    return Matrix.Rotation(math.pi / 2.0, 4, "X")   # local +Z -> world -Y


def rot_z_to_y_pos():
    return Matrix.Rotation(-math.pi / 2.0, 4, "X")  # local +Z -> world +Y


def frames_along(points):
    """4x4 frames along a polyline with local Z = tangent, local Y ~ world +Z (thickness axis)."""
    pts = [Vector(p) for p in points]
    out = []
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        if d.length < 1e-9:
            d = Vector((0, -1, 0))
        q = d.normalized().to_track_quat("Z", "Y")
        out.append(Matrix.Translation(p) @ q.to_matrix().to_4x4())
    return out


def wedge_profile(width, thick, edge_side=-1):
    """Single-edge blade section: sharp edge at x = edge_side*width/2, boxy spine on the other side."""
    e = edge_side
    return [(e * width / 2.0, 0.0), (0.0, thick / 2.0), (-e * width / 2.0, thick * 0.45),
            (-e * width / 2.0, -thick * 0.45), (0.0, -thick / 2.0)]


# ---- Vigil Blade ----------------------------------------------------------------------------------

def build_vigil(pm):
    R = "Root"
    # fix wave 2 (defect 9): DARK blade body + a BRIGHT EDGE LAND. u runs around the wedge section
    # (5 points -> faces at u 0-.2, .2-.4, .4-.6, .6-.8, .8-1.0); face 0 and face 4 are the two bevels that
    # meet at the cutting edge, so a stripe over the whole of each paints a 0.045 m bright land along the
    # edge (>= the 0.04 m D-016 texture floor at 127 px/m) while the spine faces stay dark. The old 0.06-wide
    # stripe was 0.007 m of blade and disappeared at gameplay scale.
    pm.style("iron_blade", base=hex_rgb("#1E222A"), light=scale_rgb(PAL["iron"], 0.85), shadow=PAL["soot"], grad="u", steps=3, noise=0.09,
             stripes=[(0.0, 0.20, scale_rgb(PAL["iron_hi"], 1.28)), (0.80, 1.0, scale_rgb(PAL["iron_hi"], 1.28)),
                      (0.20, 0.26, scale_rgb(PAL["iron_hi"], 0.80)), (0.74, 0.80, scale_rgb(PAL["iron_hi"], 0.80))])
    pm.style("iron_dark", base=scale_rgb(PAL["iron"], 0.75), light=PAL["iron"], shadow=PAL["soot"], noise=0.08)
    pm.style("brass", base=PAL["brass"], light=PAL["brass_hi"], shadow=scale_rgb(PAL["brass"], 0.6), noise=0.12, steps=3)
    pm.style("grip", base=PAL["grip"], light=scale_rgb(PAL["grip"], 1.5), shadow=PAL["soot"], noise=0.05,
             bands=[(0.15, 0.22, PAL["soot"]), (0.45, 0.52, PAL["soot"]), (0.75, 0.82, PAL["soot"])])
    pm.style("cloth", base=PAL["cloth"], light=scale_rgb(PAL["cloth"], 1.08), shadow=PAL["cloth_sh"], noise=0.10, warmcool=0.06)

    # grip (hand centre at the origin; pommel end +Y, guard -Y)
    pm.tube((0, 0.16, 0), (0, -0.06, 0), 0.022, 0.021, R, "cloth", "grip", segments=8)
    # pommel: small bell (brass), revolved around +Y
    bell = [(0.0, 0.0), (0.018, 0.0), (0.024, 0.02), (0.03, 0.045), (0.042, 0.07), (0.046, 0.085), (0.036, 0.09), (0.0, 0.09)]
    pm.lathe(bell, R, "brass", "brass", segments=10, matrix=Matrix.Translation((0, 0.16, 0)) @ rot_z_to_y_pos(), cap_top=False, cap_bottom=True)
    # cross guard in the blade plane (along X), slightly swept forward
    pm.box((0, -0.085, 0), (0.30, 0.034, 0.06), R, "iron", "iron_dark", bevel=0.008)
    pm.box((0, -0.105, 0), (0.10, 0.04, 0.075), R, "iron", "iron_dark", bevel=0.01)         # guard block
    # blade: single edge on -X (outward for the right hand), chipped twice, broad and slightly short
    ys = [-0.11, -0.30, -0.50, -0.55, -0.62, -0.66, -0.85, -0.93, -0.97, -1.02, -1.06, -1.18, -1.28, -1.35]
    widths = [0.085, 0.09, 0.09, 0.062, 0.062, 0.09, 0.09, 0.09, 0.058, 0.058, 0.09, 0.082, 0.05, 0.004]
    thick = [0.013, 0.013, 0.013, 0.012, 0.012, 0.013, 0.013, 0.012, 0.011, 0.011, 0.012, 0.010, 0.007, 0.002]
    profs = []
    for w, t in zip(widths, thick):
        # keep the spine (+X) fixed at +0.045 and move only the edge point for chips
        base = wedge_profile(0.09, t, edge_side=-1)
        edge_x = 0.045 - w
        base[0] = (edge_x, 0.0)
        base[1] = ((edge_x + 0.045) / 2.0, t / 2.0)
        base[4] = ((edge_x + 0.045) / 2.0, -t / 2.0)
        profs.append(base)
    frames = frames_along([(0, y, 0) for y in ys])
    pm.sweep(profs[0], frames, R, "iron", "iron_blade", profiles=profs, smooth=True)
    # bell-metal spine rib along the back edge
    pm.box((0.046, -0.66, 0), (0.024, 1.08, 0.024), R, "brass", "brass", bevel=0.005)
    # funerary cloth tie below the guard: knot + two tails
    pm.sphere((0.0, -0.14, -0.01), 0.036, R, "cloth", "cloth", u=8, v=6, scale=(1.0, 0.7, 0.9))
    pm.strip([(0.01, -0.13, -0.03), (0.03, -0.10, -0.12), (0.05, -0.06, -0.22), (0.06, -0.01, -0.30)], 0.045, 0.006, R, "cloth", "cloth",
             widths=[0.045, 0.042, 0.038, 0.03])
    pm.strip([(-0.01, -0.13, -0.03), (-0.02, -0.09, -0.10), (-0.02, -0.05, -0.17)], 0.035, 0.006, R, "cloth", "cloth",
             widths=[0.035, 0.03, 0.02])


# ---- Grave Maul -----------------------------------------------------------------------------------

def build_maul(pm):
    R = "Root"
    pm.style("wood", base=PAL["wood"], light=PAL["wood_hi"], shadow=PAL["soot"], grad="u", noise=0.12, steps=4,
             stripes=[(0.30, 0.34, scale_rgb(PAL["wood_hi"], 1.1)), (0.68, 0.71, scale_rgb(PAL["wood_hi"], 1.1))])
    # fix wave 2 (defect 9): the head is the maul's whole read, so it takes the MID value band - clear of the
    # pale bone/cloth (rendered Y ~0.78) and of the dark iron limbs and dark floor (Y ~0.10 / <=0.16 D-016).
    # Hue stays in the A5 palette (a desaturated warm grey between cloth_sh and stone_hi), speckled bell-metal.
    pm.style("stone", base=scale_rgb(hex_rgb("#9E9377"), 0.66), light=scale_rgb(hex_rgb("#9E9377"), 0.86),
             shadow=hex_rgb("#332F29"), noise=0.15, steps=3, speckle=0.8, warmcool=0.05)
    pm.style("brass", base=PAL["brass"], light=PAL["brass_hi"], shadow=scale_rgb(PAL["brass"], 0.55), noise=0.12)
    pm.style("wax", base=PAL["wax"], light=scale_rgb(PAL["wax"], 1.1), shadow=scale_rgb(PAL["wax"], 0.8), noise=0.06, steps=2)
    pm.style("iron_dark", base=scale_rgb(PAL["iron"], 0.75), light=PAL["iron"], shadow=PAL["soot"], noise=0.08)

    # haft: long dark wood, butt behind the grip
    pm.tube((0, 0.36, 0), (0, -1.30, 0), 0.031, 0.028, R, "wood", "wood", segments=8)
    pm.tube((0, 0.42, 0), (0, 0.34, 0), 0.026, 0.036, R, "iron", "iron_dark", segments=8)          # butt cap
    # pale wax seals near the grip (0.05 m bands)
    for y in (0.08, -0.10, -0.26):
        pm.tube((0, y + 0.025, 0), (0, y - 0.025, 0), 0.041, 0.041, R, "wax", "wax", segments=8)
    # iron collar where the haft enters the head
    pm.tube((0, -1.21, 0), (0, -1.27, 0), 0.052, 0.048, R, "iron", "iron_dark", segments=8)
    # asymmetric stone head: one irregular monolith swept across X. Fix wave 2 (defect 9) turns it into a
    # WEDGE - the section keeps growing all the way across, so the -X end is a 0.11 m thin peen and the +X
    # end a 0.31 m blunt block (a 0.20 m silhouette step over 0.44 m, well past the 0.12 m D-016 minimum) and
    # the footprint from the elevated camera is a trapezoid, not a rectangle. The sweep now stops at |x| 0.22
    # = the Head capsule radius (it used to overhang to 0.29 with no hitbox behind it).
    section = [(-0.15, -0.08), (-0.12, 0.11), (0.0, 0.145), (0.13, 0.12), (0.165, -0.02), (0.12, -0.125), (-0.02, -0.145), (-0.13, -0.13)]
    xs = [-0.22, -0.15, -0.05, 0.06, 0.15, 0.22]
    scl = [(0.42, 0.38), (0.56, 0.52), (0.76, 0.74), (0.95, 0.94), (1.06, 1.05), (1.00, 0.96)]
    frames = []
    for x in xs:
        frames.append(Matrix.Translation((x, -1.40, 0.0)) @ Matrix.Rotation(math.pi / 2.0, 4, "Y") @ Matrix.Rotation(-math.pi / 2.0, 4, "Z"))
    pm.sweep(section, frames, R, "stone", "stone", scales=scl, smooth=False)
    # bronze bell fragments bound onto the thin peen end (the cluster that makes the -X end read as spiky
    # against the blunt +X block); dropped onto the tapered top so nothing floats
    for (x, y, z, tilt, h) in ((-0.15, -1.34, 0.075, 0.35, 0.13), (-0.11, -1.44, 0.085, -0.2, 0.15), (-0.19, -1.46, 0.055, 0.6, 0.10)):
        rot = Matrix.Rotation(tilt, 4, "Y") @ Matrix.Rotation(0.3, 4, "X")
        pm.box((x, y, z), (0.035, 0.09, h), R, "brass", "brass", rot=rot, bevel=0.006)
    pm.box((-0.17, -1.40, -0.085), (0.10, 0.18, 0.03), R, "brass", "brass", bevel=0.004)         # bell rim shard underneath
    # two iron binding straps, sized to the wedge they wrap (short over the peen, tall over the block)
    pm.box((-0.09, -1.40, 0.0), (0.03, 0.235, 0.19), R, "iron", "iron_dark", bevel=0.004)
    pm.box((0.13, -1.40, 0.0), (0.03, 0.350, 0.32), R, "iron", "iron_dark", bevel=0.004)


# ---- Thorn Glaive ---------------------------------------------------------------------------------

def build_glaive(pm):
    R = "Root"
    # fix wave 2 (defect 9): the glaive's read is a PALE blade on a DARK shaft (inverted from the vigil, so the
    # three kits never share a value story). The shaft loses its warm mid highlight ...
    pm.style("wood", base=scale_rgb(PAL["wood"], 0.72), light=scale_rgb(PAL["wood_hi"], 0.72), shadow=PAL["soot"], grad="u",
             noise=0.10, steps=4)
    # ... and the crescent goes pale, with the spine faces (u 0.4-0.6 of the wedge section) kept dark so the
    # blade still has a back line instead of reading as one white blob.
    pm.style("iron_blade", base=scale_rgb(PAL["iron_hi"], 1.32), light=scale_rgb(PAL["iron_hi"], 1.62), shadow=PAL["iron"],
             grad="u", steps=3, noise=0.09,
             stripes=[(0.34, 0.66, scale_rgb(PAL["iron"], 0.55)), (0.26, 0.34, PAL["iron"]), (0.66, 0.74, PAL["iron"])])
    pm.style("iron_dark", base=scale_rgb(PAL["iron"], 0.75), light=PAL["iron"], shadow=PAL["soot"], noise=0.08)
    pm.style("grip", base=PAL["grip"], light=scale_rgb(PAL["grip"], 1.5), shadow=PAL["soot"], noise=0.05,
             bands=[(0.2, 0.26, PAL["soot"]), (0.5, 0.56, PAL["soot"]), (0.8, 0.86, PAL["soot"])])
    pm.style("cloth", base=PAL["cloth"], light=scale_rgb(PAL["cloth"], 1.08), shadow=PAL["cloth_sh"], noise=0.10, warmcool=0.06)
    pm.style("brass", base=PAL["brass"], light=PAL["brass_hi"], shadow=scale_rgb(PAL["brass"], 0.55), noise=0.12)

    # shaft (rear hand at the origin, front hand ~0.7 m ahead), butt spike behind
    pm.tube((0, 0.56, 0), (0, -1.74, 0), 0.027, 0.024, R, "wood", "wood", segments=8)
    pm.tube((0, 0.56, 0), (0, 0.66, 0), 0.026, 0.006, R, "iron", "iron_dark", segments=8)          # butt spike
    pm.tube((0, 0.14, 0), (0, -0.14, 0), 0.031, 0.031, R, "cloth", "grip", segments=8)               # rear grip wrap
    pm.tube((0, -0.58, 0), (0, -0.84, 0), 0.031, 0.031, R, "cloth", "grip", segments=8)              # front grip wrap
    # small bell chain near the upper grip (accent, 0.18 m)
    for i, (x, z) in enumerate(((0.03, -0.03), (0.045, -0.07), (0.055, -0.11))):
        pm.sphere((x, -1.55, z), 0.014, R, "iron", "iron_dark", u=6, v=4)
    bell = [(0.0, 0.0), (0.012, 0.0), (0.02, 0.02), (0.03, 0.045), (0.034, 0.055), (0.026, 0.06), (0.0, 0.06)]
    pm.lathe(bell, R, "brass", "brass", segments=8, matrix=Matrix.Translation((0.06, -1.55, -0.19)), cap_top=False, cap_bottom=True)
    # blade socket collar
    pm.tube((0, -1.66, 0), (0, -1.78, 0), 0.046, 0.036, R, "iron", "iron_dark", segments=8)
    # crescent blade: rises from the socket, bows out to +X, curls back into the thorn hook at the far end
    pts = []
    n = 9
    for i in range(n):
        t = i / (n - 1)
        pts.append((0.19 * math.sin(math.pi * t) ** 1.2, -1.75 - 0.50 * t, 0.0))
    pts += [(-0.05, -2.235, 0.0), (-0.10, -2.17, 0.0), (-0.13, -2.09, 0.0)]
    widths = [0.06, 0.11, 0.15, 0.17, 0.17, 0.15, 0.12, 0.09, 0.06, 0.045, 0.03, 0.004]
    thick = [0.014, 0.014, 0.013, 0.013, 0.012, 0.012, 0.011, 0.010, 0.009, 0.008, 0.006, 0.002]
    profs = []
    for w, t in zip(widths, thick):
        p = wedge_profile(w, t, edge_side=+1)   # cutting edge on the outer (+X) side of the bow
        profs.append(p)
    pm.sweep(profs[0], frames_along(pts), R, "iron", "iron_blade", profiles=profs, smooth=True)
    # inner thorn (a short backward barb on the blade's inner edge)
    barb = [(-0.02, -2.02, 0.0), (-0.07, -1.96, 0.0), (-0.11, -1.92, 0.0)]
    pm.sweep(wedge_profile(0.05, 0.010, edge_side=-1), frames_along(barb), R, "iron", "iron_blade",
             profiles=[wedge_profile(0.05, 0.010, -1), wedge_profile(0.03, 0.008, -1), wedge_profile(0.004, 0.002, -1)])
    # three cloth streamers trailing back from the socket (reveal attack direction; rigid first pass)
    for (dx, dz, L) in ((0.035, -0.02, 0.50), (-0.03, -0.04, 0.42), (0.0, 0.03, 0.36)):
        p0 = (dx, -1.70, dz)
        p1 = (dx * 1.8, -1.70 + L * 0.45, dz - L * 0.20)
        p2 = (dx * 2.4, -1.70 + L, dz - L * 0.55)
        pm.strip([p0, p1, p2], 0.05, 0.006, R, "cloth", "cloth", widths=[0.05, 0.045, 0.03])


BUILDERS = {"vigil_blade": build_vigil, "grave_maul": build_maul, "thorn_glaive": build_glaive}


def build_one(subject, out_root, version, log):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    assert len(scn.objects) == 0, "scene not empty after read_factory_settings(use_empty=True)"
    scn.unit_settings.system = "METRIC"
    scn.unit_settings.scale_length = 1.0
    scn.render.fps = 60
    scn.render.fps_base = 1.0
    scn.frame_start, scn.frame_end = 0, 1

    spec = CHAINS[subject]
    s = spec["sockets"]
    arm = bw_rig.build_weapon_rig(subject, (s["wpn_base"], s["wpn_mid"], s["wpn_tip"]), s.get("wpn_hook"))
    arm["library_id"] = LIBRARY_ID[subject]
    arm["pfs_forward"] = "-Y"
    arm["pfs_version"] = version
    arm["bw_chain"] = json.dumps({"reach": spec["reach"], "sockets": s, "chain": spec["chain"],
                                  "secondGrip": SECOND_GRIP[subject], "axis": "-Y from wpn_root; attach wpn_root to player Weapon_R (identity)"}, sort_keys=True)
    log.info("rig %s bones=%s" % (arm.name, bw_rig.bone_names(arm.data)))

    pm = bw_mesh.PartBuilder(subject, atlas_size=512, atlas_cells=4)
    BUILDERS[subject](pm)
    pixels = bw_mesh.paint_atlas(pm.atlas, seed=sum(ord(c) for c in subject))
    img = bw_mesh.make_image("t_%s_bc" % subject, pixels)
    mats = {}
    for fam in sorted(pm.mat_ids):
        rough, metal = FAMILY_SURFACE[fam]
        mats[fam] = bw_mesh.make_material("m_%s_%s" % (subject, fam), img, rough, metal)
    ob = pm.finalize(subject + "_mesh", arm, mats, library_id=arm["library_id"])
    st = bw_mesh.mesh_stats(ob)
    log.info("mesh %s verts=%d tris=%d bounds=%s materials=%s cells=%s" % (ob.name, st["verts"], st["tris"], st["bounds"],
                                                                          sorted(pm.mat_ids), sorted(pm.atlas.cells)))
    reach = -st["min"][1]
    log.info("reach along -Y: %.3f m (contract %.2f)" % (reach, spec["reach"]))

    out_dir = os.path.join(os.path.abspath(out_root), "bellwrought_" + subject)
    os.makedirs(out_dir, exist_ok=True)
    blend = os.path.join(out_dir, "bellwrought_%s.blend" % subject)
    bpy.context.preferences.filepaths.save_version = 0   # no .blend1 backups beside the source (generated, re-runnable)
    bpy.ops.wm.save_as_mainfile(filepath=blend, compress=False)
    if not os.path.isfile(blend) or os.path.getsize(blend) == 0:
        raise bw_log.PipelineFailure("blend not written: %s" % blend)
    log.output(blend)
    return {"subject": subject, "blend": blend, "stats": st, "materials": sorted(pm.mat_ids), "reach": round(reach, 3)}


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "generate the BELLWROUGHT weapon .blend sources")
    p.add_argument("--out", required=True, help="Q:\\PFS-Media\\source\\weapons")
    p.add_argument("--weapon", default="all", choices=list(WEAPONS) + ["all"])
    p.add_argument("--version", dest="version", default="0.1.0")
    a = bw_args.parse(p)
    subjects = list(WEAPONS) if a.weapon == "all" else [a.weapon]
    results = []
    for subj in subjects:
        log.asset_banner("weapons", subj, a.version)
        results.append(build_one(subj, a.out, a.version, log))
    log.info("summary " + json.dumps(results, default=str))
    return 0


bw_log.run(SCRIPT, main)
