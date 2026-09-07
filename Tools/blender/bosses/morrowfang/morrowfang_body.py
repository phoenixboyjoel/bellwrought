"""morrowfang_body - the Morrowfang mesh, atlas and materials, built from primitives (bw_mesh).

Design brief (spec s11.4 art style, s11.6 palette, s16.2 silhouette):
  "an enormous ceremonial hound assembled from blackened hide, exposed iron braces, and a cracked
   brass bell-collar" - long forequarters, low rear body, oversized jaw, ONE BROKEN EAR, a heavy
   collar hanging beneath the throat, a loose chain trailing from it, the clapper visible inside the
   cracked metal, amber light ONLY within the collar, and paws large enough to carry weight.

Two decisions the gameplay camera forces (yaw 45, pitch 52, FOV 28 - a 52 degree DOWNWARD look, so
most of what the player ever sees of this animal is its BACK):
  1. The read is carried on the dorsal surface: a bell-metal spine ridge that is tallest at the
     withers and dies away over the loin, brass scapula plates that lift clear of that ridge line
     when a shoulder rises, and a brass crown over the skull. From above the hound is a bright brass
     spine on a black mass - not a black blob.
  2. The collar's crack faces UP and FORWARD (a 70 degree sector centred on the hound's front-right),
     so the amber that spec s16.6 spills through the fracture is visible from the camera instead of
     being hidden under the throat. The chain leaves on the same side and lies on the floor, giving
     a ground-level line that reads at any camera distance.

Palette (D-016 value bands, measured as linear luminance):
    blackened hide   Y 0.019   dark mass
    dark iron        Y 0.013   dark mass
    old brass        Y 0.268   the connective mid the dark masses are read against
    grave bone       Y 0.613   pale accent (fangs, claws)
    sickly amber     Y 0.784   the hostile cue core (>= 0.75), sitting on a near-black rim (<= 0.02)
Nothing is textured below 0.04 m; everything smaller is a painted value band.
"""

import math

from mathutils import Matrix, Vector

from bw_pipeline import bw_mesh
from morrowfang_rig import CHAIN_PATH, P, chain_names

HEX = bw_mesh.hex_rgb

# ---- palette -------------------------------------------------------------------------------------
C_HIDE = HEX("1A150E")
C_HIDE_HI = HEX("332B1F")
C_HIDE_LO = HEX("0B0906")
C_IRON = HEX("15171A")
C_IRON_HI = HEX("31353B")
C_IRON_LO = HEX("07080A")
C_BRASS = HEX("D2AE5C")
C_BRASS_HI = HEX("F0DC9A")
C_BRASS_LO = HEX("5C4926")
C_BRASS_OLD = HEX("AE8E45")
C_VERDIGRIS = HEX("5E7060")
C_BONE = HEX("D6CDB2")
C_BONE_LO = HEX("8C846C")
C_AMBER = HEX("FFE39B")
C_AMBER_MID = HEX("F0A83C")
C_AMBER_LO = HEX("241203")

# Metallic is deliberately LOW for a "metal" boss. Measured with render_read.py: at metallic 1.0 the
# brass plates rendered at linear Y 0.187 - DARKER than a 0.12 floor and only 0.09 above the hide -
# because a full metal has no diffuse term and there is nothing in this world for it to reflect. The
# art direction (D-016 / spec s11.4) is hand-painted values, not physical metal, so the albedo has to
# survive. At metallic 0.30 the painted brass reads where it was authored to read.
MATERIALS = {
    "hide": dict(roughness=0.86, metallic=0.0),
    "iron": dict(roughness=0.58, metallic=0.25),
    "brass": dict(roughness=0.40, metallic=0.30),
    "bone": dict(roughness=0.70, metallic=0.0),
    # `glass` is the amber inside the collar. It is the only emissive surface on the animal, it exists
    # only inside the bell (spec s16.2: "amber light only within the collar, not glowing through the
    # entire animal"), and it is emissive because it is LIGHT, not paint: measured at metallic 0.30
    # with no emission the amber rendered at linear Y 0.53, well under D-016's >= 0.75 hostile-cue core.
    "glass": dict(roughness=0.30, metallic=0.0, emission=1.8),
}
EMISSION_COLOUR = C_AMBER


def declare_cells(pm):
    """Allocate and style every atlas cell (deterministic: allocation follows call order)."""
    pm.style("hide_body", base=C_HIDE, light=C_HIDE_HI, shadow=C_HIDE_LO, grad="v", steps=3,
             noise=0.16, speckle=0.25, edge_dark=0.30, warmcool=0.06)
    pm.style("hide_leg", base=C_HIDE, light=HEX("3B3225"), shadow=C_HIDE_LO, grad="v", steps=4,
             noise=0.13, edge_dark=0.34)
    pm.style("hide_head", base=HEX("17120C"), light=HEX("352C1F"), shadow=HEX("080604"), grad="v", steps=3,
             noise=0.12, edge_dark=0.26)
    pm.style("hide_tail", base=HEX("161109"), light=HEX("2C251A"), shadow=C_HIDE_LO, grad="u", steps=3, noise=0.15)
    pm.style("brass_plate", base=C_BRASS, light=C_BRASS_HI, shadow=C_BRASS_LO, grad="v", steps=3, noise=0.10,
             edge_dark=0.42, bands=[(0.00, 0.09, C_BRASS_LO), (0.90, 1.00, C_BRASS_LO)],
             stripes=[(0.46, 0.54, C_VERDIGRIS)], speckle=0.18)
    pm.style("brass_crown", base=C_BRASS_HI, light=HEX("EBD48F"), shadow=C_BRASS_LO, grad="v", steps=3, noise=0.08,
             edge_dark=0.48, stripes=[(0.30, 0.36, C_VERDIGRIS), (0.64, 0.70, C_VERDIGRIS)])
    pm.style("brass_collar", base=C_BRASS_OLD, light=C_BRASS_HI, shadow=HEX("2C2312"), grad="v", steps=4, noise=0.14,
             edge_dark=0.50, bands=[(0.00, 0.16, HEX("2C2312"))], speckle=0.30, warmcool=0.10)
    # the hostile cue: a >= 0.75 core with a near-black surround, so the amber never reads as "mid"
    pm.style("amber", base=C_AMBER, light=HEX("FFF3D2"), shadow=C_AMBER_MID, grad="v", steps=2, noise=0.05,
             edge_dark=0.92, bands=[(0.00, 0.10, C_AMBER_LO), (0.90, 1.00, C_AMBER_LO)])
    pm.style("iron_brace", base=C_IRON, light=C_IRON_HI, shadow=C_IRON_LO, grad="v", steps=3, noise=0.12,
             edge_dark=0.40, stripes=[(0.48, 0.52, HEX("55341F"))])
    pm.style("iron_chain", base=HEX("23262B"), light=HEX("4A4F58"), shadow=C_IRON_LO, grad="u", steps=5, noise=0.18)
    pm.style("iron_pastern", base=HEX("1F2226"), light=C_IRON_HI, shadow=C_IRON_LO, grad="v", steps=3, noise=0.10,
             edge_dark=0.36)
    pm.style("bone_fang", base=C_BONE, light=HEX("EDE6D2"), shadow=C_BONE_LO, grad="v", steps=3, noise=0.09,
             edge_dark=0.22, flip=True)


def materials_for(subject, pm, image):
    out = {}
    for key, kw in MATERIALS.items():
        kw = dict(kw)
        emission = kw.pop("emission", None)
        mat = bw_mesh.make_material("m_%s_%s" % (subject, key), image, **kw)
        if emission:
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            tex = mat.node_tree.nodes.get("t_basecolor")
            if bsdf is not None:
                if tex is not None and "Emission Color" in bsdf.inputs:
                    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
                elif "Emission Color" in bsdf.inputs:
                    bsdf.inputs["Emission Color"].default_value = tuple(EMISSION_COLOUR) + (1.0,)
                if "Emission Strength" in bsdf.inputs:
                    bsdf.inputs["Emission Strength"].default_value = float(emission)
        out[key] = mat
    return out


# ---- frame helpers -------------------------------------------------------------------------------

def frames_along(points, width_dir=Vector((1, 0, 0))):
    """Matrices along a polyline with local Z = path direction and local X = `width_dir` projected
    perpendicular to it (the same construction bw_mesh.strip uses; spelled out here because the body
    sections are ellipses, not rectangles, and need bw_mesh.sweep's explicit-frame form)."""
    pts = [Vector(p) for p in points]
    out = []
    wd = Vector(width_dir).normalized()
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        if d.length < 1e-9:
            d = Vector((0, -1, 0))
        z = d.normalized()
        x = wd - z * wd.dot(z)
        if x.length < 1e-6:
            x = Vector((0, 1, 0)) - z * z.y
        x.normalize()
        y = z.cross(x).normalized()
        out.append(Matrix.Translation(p) @ Matrix((x, y, z)).transposed().to_4x4())
    return out


def ellipse(a, b, n=12, drop=0.0):
    """Closed section: half-width a (local X), half-height b (local Y), optionally dropped so the
    belly hangs lower than the spine line by `drop`."""
    pts = []
    for i in range(n):
        t = 2.0 * math.pi * i / n
        pts.append((math.cos(t) * a, math.sin(t) * b - drop * (1.0 - math.sin(t)) * 0.5))
    return pts


def _rot_to(p0, p1):
    """Rotation whose local Z runs from p0 to p1 (for boxes laid along a bone)."""
    d = (Vector(p1) - Vector(p0))
    if d.length < 1e-9:
        d = Vector((0, 0, 1))
    return d.normalized().to_track_quat("Z", "Y").to_matrix()


# ---- body sections -------------------------------------------------------------------------------
# (centre, half-width, half-height, bone). The spine line runs along the TOP of these sections; the
# ribcage hangs below it, which is what gives the deep chest and the tucked loin.
TORSO = [
    (Vector((0, 1.02, 1.24)), 0.25, 0.19, "Pelvis"),
    (Vector((0, 0.72, 1.26)), 0.28, 0.23, "Pelvis"),
    (Vector((0, 0.38, 1.28)), 0.23, 0.22, "Spine_01"),
    (Vector((0, 0.04, 1.30)), 0.29, 0.28, "Spine_02"),
    (Vector((0, -0.30, 1.30)), 0.38, 0.34, "Chest"),
    (Vector((0, -0.60, 1.32)), 0.35, 0.31, "Chest"),
    (Vector((0, -0.84, 1.40)), 0.25, 0.22, "Neck_01"),
]
NECK = [
    (Vector((0, -0.82, 1.40)), 0.26, 0.23, "Neck_01"),
    (Vector((0, -0.98, 1.40)), 0.25, 0.22, "Neck_01"),
    (Vector((0, -1.14, 1.37)), 0.23, 0.21, "Neck_02"),
    (Vector((0, -1.28, 1.34)), 0.21, 0.20, "Neck_02"),
]
# Bell-metal back armour: (y, half-width, half-length, thickness, bone). BROAD LOW PLATES LAID ALONG
# THE BACK, not a fin crest. The fin version of this (pass 2) turned the hound into a stegosaurus -
# the spikes read as reptile, and the animal has to read as a hound first. Plates keep the whole
# point of the crest (from a 52 degree downward camera the back is nearly all you see, and it needs
# to be a bright brass shape on a black mass) while keeping the side silhouette canine.
RIDGE = [
    (0.94, 0.20, 0.16, 0.06, "Pelvis"),      # croup plate: the rear anchor of the top-down read
    (0.62, 0.13, 0.15, 0.05, "Pelvis"),
    (0.28, 0.12, 0.15, 0.05, "Spine_01"),
    (-0.04, 0.13, 0.16, 0.05, "Spine_02"),
    (-0.34, 0.15, 0.17, 0.06, "Chest"),
    (-0.62, 0.14, 0.15, 0.06, "Chest"),
    (-0.82, 0.12, 0.12, 0.05, "Neck_01"),
]
# one wedge at the withers so the back has a direction and a high point without a spine of spikes
WITHERS_HUMP = (-0.46, 0.16, 0.16, 0.16, "Chest")
BRACES = [
    (Vector((0, -0.34, 1.30)), 0.39, 0.35, "Chest"),
    (Vector((0, 0.16, 1.29)), 0.29, 0.27, "Spine_02"),
    (Vector((0, 0.90, 1.25)), 0.27, 0.21, "Pelvis"),
]

COLLAR_CENTRE = Vector((0, -1.10, 0.0))
CRACK_CENTRE_DEG = -60.0    # measured around +Z from +X: the hound's front-LEFT quadrant, the side
CRACK_HALF_DEG = 45.0       # the gameplay camera (yaw 45) looks at, and the side the chain leaves on


def _back_top(y):
    """Height of the back surface at body coordinate y (linear between torso sections)."""
    for i in range(len(TORSO) - 1):
        c0, _a0, b0, _n0 = TORSO[i]
        c1, _a1, b1, _n1 = TORSO[i + 1]
        lo, hi = min(c0.y, c1.y), max(c0.y, c1.y)
        if lo - 1e-6 <= y <= hi + 1e-6:
            t = 0.0 if abs(c1.y - c0.y) < 1e-9 else (y - c0.y) / (c1.y - c0.y)
            return (c0.z + b0) + t * ((c1.z + b1) - (c0.z + b0))
    c, _a, b, _n = TORSO[0] if y > TORSO[0][0].y else TORSO[-1]
    return c.z + b


# ---- build ---------------------------------------------------------------------------------------

def build_body(pm):
    declare_cells(pm)
    _torso(pm)
    _ridge(pm)
    _braces(pm)
    _head(pm)
    _collar(pm)
    _chain(pm)
    _legs(pm)
    _tail(pm)
    return pm


def _torso(pm):
    pts = [c for c, _a, _b, _n in TORSO]
    profs = [ellipse(a, b, 12) for _c, a, b, _n in TORSO]
    bones = [n for _c, _a, _b, n in TORSO]
    pm.sweep(profs[0], frames_along(pts), bone="Chest", mat="hide", cell="hide_body",
             profiles=profs, ring_bones=bones, smooth=True)
    npts = [c for c, _a, _b, _n in NECK]
    nprofs = [ellipse(a, b, 12) for _c, a, b, _n in NECK]
    nbones = [n for _c, _a, _b, n in NECK]
    pm.sweep(nprofs[0], frames_along(npts), bone="Neck_01", mat="hide", cell="hide_body",
             profiles=nprofs, ring_bones=nbones, smooth=True)
    # brass gorget over the top of the neck: joins the skull crown to the spine crest from above
    for y, z, hw, bone in ((-0.92, 1.61, 0.20, "Neck_01"), (-1.08, 1.60, 0.19, "Neck_02"), (-1.24, 1.55, 0.17, "Neck_02")):
        pm.box(Vector((0, y, z)), (hw * 2, 0.17, 0.06), bone=bone, mat="brass", cell="brass_plate", bevel=0.014)


def _ridge(pm):
    """The bell-metal back armour: broad plates laid along the spine, each pitched to the local slope
    of the back and sunk half its thickness into the hide so it reads as strapped on, not floating."""
    rows = list(RIDGE)
    for i, (y, hw, hl, th, bone) in enumerate(rows):
        top = _back_top(y)
        slope = math.atan2(_back_top(y + 0.12) - _back_top(y - 0.12), 0.24)
        pm.box(Vector((0, y, top + th * 0.20)), (hw * 2.0, hl * 2.0, th), bone=bone, mat="brass",
               cell="brass_plate", rot=Matrix.Rotation(slope, 3, "X"), bevel=0.016, bevel_segments=2)
    y, hw, hl, h, bone = WITHERS_HUMP
    top = _back_top(y)
    pm.tube(Vector((0, y, top - 0.02)), Vector((0, y + 0.06, top + h)), 1.0, 0.30, bone=bone, mat="brass",
            cell="brass_crown", segments=4, sx=hw, sy=hl, caps=True, smooth=False)


def _braces(pm):
    """Exposed iron braces wrapping the ribcage and haunch (spec s16.2)."""
    ring = [(1.0, -0.048), (1.10, -0.030), (1.10, 0.030), (1.0, 0.048), (1.0, -0.048)]
    for centre, a, b, bone in BRACES:
        m = Matrix.Translation(centre) @ Matrix.Rotation(math.radians(90), 4, "X") @ Matrix.Diagonal((a, b, 1.0, 1.0))
        pm.lathe(ring, bone=bone, mat="iron", cell="iron_brace", segments=14, matrix=m,
                 cap_top=False, cap_bottom=False, smooth=False)


def _head(pm):
    # The head is deliberately huge - as wide as the ribcage. It is the only part of the animal that
    # carries a telegraph on its own (the snap, the two-click bite), so it has to survive the camera.
    # cranium, brow ridge and the brass crown - the crown is what the gameplay camera sees of the head
    pm.box(Vector((0, -1.44, 1.40)), (0.40, 0.36, 0.34), bone="Head", mat="hide", cell="hide_head", bevel=0.05, bevel_segments=2)
    pm.box(Vector((0, -1.44, 1.595)), (0.38, 0.34, 0.08), bone="Head", mat="brass", cell="brass_crown", bevel=0.024, bevel_segments=2)
    pm.box(Vector((0, -1.62, 1.50)), (0.40, 0.14, 0.11), bone="Head", mat="brass", cell="brass_crown", bevel=0.02)
    pm.box(Vector((0, -1.24, 1.58)), (0.22, 0.14, 0.16), bone="Head", mat="brass", cell="brass_crown", bevel=0.018)
    # muzzle (upper jaw): short and tapering, and NARROWER than the mandible below it
    pm.box(Vector((0, -1.74, 1.35)), (0.30, 0.30, 0.20), bone="Head", mat="hide", cell="hide_head", bevel=0.03, bevel_segments=2)
    pm.box(Vector((0, -1.90, 1.34)), (0.24, 0.22, 0.16), bone="Head", mat="hide", cell="hide_head", bevel=0.026, bevel_segments=2)
    pm.box(Vector((0, -1.99, 1.34)), (0.16, 0.08, 0.11), bone="Head", mat="iron", cell="iron_brace", bevel=0.014)
    # brass nasal plate: carries the head's read forward from the crown so that from above the skull
    # is one continuous bright shape ending in a point, not a dark box with a bright lid
    pm.box(Vector((0, -1.80, 1.435)), (0.20, 0.42, 0.05), bone="Head", mat="brass", cell="brass_crown",
           rot=Matrix.Rotation(math.radians(-4), 3, "X"), bevel=0.014)
    # OVERSIZED JAW (spec s16.2): a mandible deeper than the muzzle and 0.06 m wider on each side, with
    # a flared masseter block at the hinge. From the gameplay camera that flare is the whole read:
    # closed it is a wedge under the skull, open it is a gap as wide as the chest.
    pm.box(Vector((0, -1.76, 1.17)), (0.36, 0.48, 0.19), bone="Jaw", mat="hide", cell="hide_head", bevel=0.034, bevel_segments=2)
    pm.box(Vector((0, -1.46, 1.20)), (0.48, 0.32, 0.28), bone="Jaw", mat="hide", cell="hide_head", bevel=0.045, bevel_segments=2)
    for sx in (1.0, -1.0):
        pm.box(Vector((sx * 0.235, -1.76, 1.17)), (0.07, 0.44, 0.24), bone="Jaw", mat="iron", cell="iron_brace",
               rot=Matrix.Rotation(math.radians(sx * -7), 3, "Z"), bevel=0.016)
        pm.box(Vector((sx * 0.245, -1.42, 1.26)), (0.06, 0.24, 0.20), bone="Jaw", mat="brass", cell="brass_plate", bevel=0.014)
    # fangs: four upper (down from the muzzle) and four lower (up from the jaw)
    for i, y in enumerate((-1.52, -1.66, -1.80, -1.93)):
        for sx in (1.0, -1.0):
            r = 0.046 if i < 2 else 0.034
            ln = 0.19 if i == 1 else 0.13
            pm.tube(Vector((sx * 0.135, y, 1.26)), Vector((sx * 0.135, y - 0.014, 1.26 - ln)), r, 0.006,
                    bone="Head", mat="bone", cell="bone_fang", segments=6, caps=False)
            pm.tube(Vector((sx * 0.135, y - 0.03, 1.09)), Vector((sx * 0.135, y - 0.044, 1.09 + ln * 0.9)), r, 0.006,
                    bone="Jaw", mat="bone", cell="bone_fang", segments=6, caps=False)
    # EARS. From a 52 degree downward camera these are the single strongest "this is a hound" signal,
    # so they are broad forward-facing blades, not thin cones: 0.23 m across, 0.46 m of it standing
    # clear above the skull, with the broad face turned toward the camera side. The right one is a
    # torn stub half that height ending in a bone shard - the asymmetry spec s16.2 asks for, on the
    # opposite flank from the chain so the two asymmetries do not stack.
    pm.tube(Vector((0.14, -1.32, 1.56)), Vector((0.28, -1.26, 1.96)), 1.0, 0.16,
            bone="Ear_L", mat="hide", cell="hide_head", segments=4, sx=0.105, sy=0.115, caps=True, smooth=False)
    pm.tube(Vector((0.145, -1.32, 1.57)), Vector((0.265, -1.27, 1.86)), 1.0, 0.24,
            bone="Ear_L", mat="brass", cell="brass_crown", segments=4, sx=0.062, sy=0.070, caps=True, smooth=False)
    pm.tube(Vector((-0.14, -1.32, 1.56)), Vector((-0.29, -1.30, 1.75)), 1.0, 0.62,
            bone="Ear_R", mat="hide", cell="hide_head", segments=4, sx=0.108, sy=0.118, caps=True, smooth=False)
    pm.box(Vector((-0.285, -1.30, 1.765)), (0.17, 0.16, 0.05), bone="Ear_R", mat="bone", cell="bone_fang",
           rot=Matrix.Rotation(math.radians(28), 3, "Y"), bevel=0.010)


def _collar(pm):
    """The cracked brass bell-collar under the throat, its amber core, and the clapper inside it.

    The rim is jagged (rim_jitter) and one angular sector is re-celled to `amber`: that sector is the
    fracture spec s16.6 opens in Phase Two, and it faces up-and-forward so the cue reads from the
    gameplay camera. The amber never leaves the collar (spec s16.2)."""
    bell = [(0.205, 1.32), (0.245, 1.22), (0.30, 1.08), (0.36, 0.94), (0.40, 0.84)]
    jitter = [0.0, -0.040, 0.014, -0.058, 0.022, -0.032, 0.0, -0.050, 0.017, -0.034, 0.009, -0.056,
              0.023, -0.042, 0.0, -0.030]
    m = Matrix.Translation(COLLAR_CENTRE)
    verts, faces = pm.lathe(bell, bone="Collar", mat="brass", cell="brass_collar", segments=16, matrix=m,
                            cap_top=False, cap_bottom=False, rim_jitter=jitter, smooth=True)

    def in_crack(f):
        c = f.calc_center_median() - COLLAR_CENTRE
        ang = math.degrees(math.atan2(c.y, c.x)) % 360.0
        d = abs((ang - CRACK_CENTRE_DEG + 180.0) % 360.0 - 180.0)
        return d <= CRACK_HALF_DEG and c.z < 1.14

    pm.recell(faces, "amber", predicate=in_crack)
    # the fracture's own faces become the emissive `glass` amber, not painted brass: it is the light
    # coming through the break, and D-016's hostile-cue core has to reach linear Y 0.75.
    glass_index = pm.material_index("glass")
    for f in faces:
        if f.is_valid and in_crack(f):
            f.material_index = glass_index
    # amber core: a short cylinder inside the collar. Visible through the fracture from in front and,
    # because the bell's top is open and wider than the core, straight down its throat from above.
    core = [(0.175, 1.30), (0.190, 1.08), (0.170, 0.88)]
    pm.lathe(core, bone="Collar", mat="glass", cell="amber", segments=12, matrix=m, cap_top=True, cap_bottom=True, smooth=True)
    # clapper: shaft + head, hanging inside the cracked metal
    pm.tube(Vector((0, -1.10, 1.26)), Vector((0, -1.10, 1.04)), 0.028, 0.028, bone="Clapper", mat="iron",
            cell="iron_pastern", segments=6)
    pm.sphere(Vector((0, -1.10, 0.98)), 0.095, bone="Clapper", mat="iron", cell="iron_pastern", u=10, v=7)
    # collar mount: two iron straps up onto the throat
    for sx in (1.0, -1.0):
        pm.box(Vector((sx * 0.15, -1.14, 1.34)), (0.06, 0.15, 0.18), bone="Collar", mat="iron", cell="iron_brace",
               rot=Matrix.Rotation(math.radians(sx * 8), 3, "Y"), bevel=0.01)


def _chain(pm):
    """The loose chain: a swept ribbon over Chain_01..06 (one ring per link bone so it bends at the
    joints) plus cross-links, ending flat on the floor behind the hound."""
    names = chain_names()
    pts = []
    bones = []
    for i in range(len(CHAIN_PATH) - 1):
        a, b = CHAIN_PATH[i], CHAIN_PATH[i + 1]
        pts.append(a)
        bones.append(names[i])
        pts.append(a.lerp(b, 0.5))
        bones.append(names[i])
    pts.append(CHAIN_PATH[-1])
    bones.append(names[-1])
    prof = [(-0.058, -0.030), (0.0, -0.046), (0.058, -0.030), (0.058, 0.030), (0.0, 0.046), (-0.058, 0.030)]
    pm.strip(pts, 0.116, 0.092, bone=names[0], mat="iron", cell="iron_chain", ring_bones=bones,
             width_dir=Vector((0, 0, 1)), profile=prof, smooth=True)
    # cross-links, rolled 90 degrees to the strip, so the cable reads as a CHAIN at combat distance
    for i in range(1, len(pts) - 1, 2):
        p = pts[i]
        d = (pts[i + 1] - pts[i - 1]).normalized()
        rot = d.to_track_quat("Z", "Y").to_matrix() @ Matrix.Rotation(math.radians(90), 3, "Z")
        pm.box(p, (0.135, 0.098, 0.098), bone=bones[i], mat="iron", cell="iron_chain", rot=rot, bevel=0.022)


def _legs(pm):
    for side, sx in (("L", 1.0), ("R", -1.0)):
        # fore limb: a brass scapula plate over the ribcage is the shoulder that "rises" in the rake tell
        pm.box(Vector((sx * 0.315, -0.52, 1.38)), (0.075, 0.26, 0.50), bone="Clavicle_%s" % side, mat="brass",
               cell="brass_plate", rot=_rot_to(Vector((sx * 0.22, -0.42, 1.54)), Vector((sx * 0.29, -0.62, 1.22))),
               bevel=0.024, bevel_segments=2)
        pm.tube(Vector((sx * 0.28, -0.62, 1.24)), Vector((sx * 0.27, -0.52, 0.80)), 0.175, 0.125,
                bone="UpperArm_%s" % side, mat="hide", cell="hide_leg", segments=9)
        pm.sphere(Vector((sx * 0.272, -0.53, 0.82)), 0.125, bone="UpperArm_%s" % side, mat="hide", cell="hide_leg", u=9, v=6)
        pm.tube(Vector((sx * 0.27, -0.52, 0.80)), Vector((sx * 0.28, -0.56, 0.34)), 0.125, 0.086,
                bone="LowerArm_%s" % side, mat="hide", cell="hide_leg", segments=9)
        # brass cannon plate: grave-goods strapped to the cannon bone, a bright band low on a black leg
        pm.box(Vector((sx * 0.285, -0.545, 0.50)), (0.075, 0.13, 0.24), bone="LowerArm_%s" % side, mat="brass",
               cell="brass_plate", bevel=0.016)
        pm.tube(Vector((sx * 0.28, -0.56, 0.34)), Vector((sx * 0.28, -0.60, 0.12)), 0.086, 0.080,
                bone="Hand_%s" % side, mat="iron", cell="iron_pastern", segments=8)
        _paw(pm, "Toe_F_%s" % side, Vector((sx * 0.28, -0.74, 0.07)), 0.32, 0.36, sx, forward=-1.0)
        # hind limb: heavy haunch, long hock (the canine Z: femur forward, tibia back, metatarsus forward)
        # the haunch is a rounded mass on the pelvis, NOT a fat cone on the femur: at pass 7 the thigh
        # cone swallowed the whole hind leg and the limb read as a bird's
        pm.sphere(Vector((sx * 0.22, 1.02, 1.14)), 0.30, bone="Pelvis", mat="hide", cell="hide_leg",
                  u=10, v=8, scale=(0.72, 1.0, 0.92))
        pm.tube(Vector((sx * 0.24, 1.00, 1.24)), Vector((sx * 0.27, 0.80, 0.82)), 0.185, 0.135,
                bone="Thigh_%s" % side, mat="hide", cell="hide_leg", segments=9)
        pm.sphere(Vector((sx * 0.268, 0.805, 0.84)), 0.135, bone="Thigh_%s" % side, mat="hide", cell="hide_leg", u=9, v=6)
        pm.tube(Vector((sx * 0.27, 0.80, 0.82)), Vector((sx * 0.27, 1.10, 0.44)), 0.135, 0.092,
                bone="Shin_%s" % side, mat="hide", cell="hide_leg", segments=9)
        pm.sphere(Vector((sx * 0.27, 1.09, 0.455)), 0.095, bone="Shin_%s" % side, mat="hide", cell="hide_leg", u=8, v=6)
        pm.box(Vector((sx * 0.272, 1.055, 0.53)), (0.075, 0.15, 0.22), bone="Shin_%s" % side, mat="brass",
               cell="brass_plate", rot=Matrix.Rotation(math.radians(-38), 3, "X"), bevel=0.016)
        pm.tube(Vector((sx * 0.27, 1.10, 0.44)), Vector((sx * 0.27, 0.98, 0.12)), 0.092, 0.082,
                bone="Foot_%s" % side, mat="iron", cell="iron_pastern", segments=8)
        _paw(pm, "Toe_%s" % side, Vector((sx * 0.27, 0.85, 0.07)), 0.30, 0.34, sx, forward=-1.0)


def _paw(pm, bone, centre, width, length, sx, forward=-1.0):
    """An oversized paw: a bevelled pad slab plus three claws, so the traction reads at the camera."""
    pm.box(centre, (width, length, 0.135), bone=bone, mat="hide", cell="hide_leg", bevel=0.036, bevel_segments=2)
    tip_y = centre.y + forward * (length * 0.5)
    # claws splay outward as well as forward, so the pale bone still reads from a downward camera
    for k in (-1, 0, 1):
        x = centre.x + k * width * 0.31
        p0 = Vector((x, tip_y + forward * -0.01, centre.z + 0.025))
        p1 = Vector((x + k * 0.075, tip_y + forward * 0.14, centre.z - 0.045))
        pm.tube(p0, p1, 0.040, 0.005, bone=bone, mat="bone", cell="bone_fang", segments=6, caps=False)


def _tail(pm):
    pts = [Vector((0, 1.02, 1.28)), Vector((0, 1.36, 1.10)), Vector((0, 1.64, 0.84)), Vector((0, 1.86, 0.58))]
    bones = ["Tail_01", "Tail_01", "Tail_02", "Tail_03"]
    profs = [ellipse(0.125, 0.125, 8), ellipse(0.095, 0.095, 8), ellipse(0.064, 0.064, 8), ellipse(0.036, 0.036, 8)]
    pm.sweep(profs[0], frames_along(pts), bone="Tail_01", mat="hide", cell="hide_tail",
             profiles=profs, ring_bones=bones, smooth=True)
    # a brass ring at the ROOT, not a ball at the tip: a bright tip made the tail read as a second
    # chain from the gameplay camera, which is the one thing the tail must not be mistaken for.
    ring = [(1.0, -0.030), (1.14, -0.018), (1.14, 0.018), (1.0, 0.030), (1.0, -0.030)]
    rm = (Matrix.Translation(Vector((0, 1.14, 1.22))) @ Matrix.Rotation(math.radians(62), 4, "X")
          @ Matrix.Diagonal((0.115, 0.115, 1.0, 1.0)))
    pm.lathe(ring, bone="Tail_01", mat="brass", cell="brass_collar", segments=10, matrix=rm,
             cap_top=False, cap_bottom=False, smooth=False)


# ---- reference numbers for the report -------------------------------------------------------------

def palette_luminance():
    """{name: linear luminance} for the D-016 value-band check."""
    return {
        "hide": round(bw_mesh.luminance(C_HIDE), 4),
        "iron": round(bw_mesh.luminance(C_IRON), 4),
        "brass": round(bw_mesh.luminance(C_BRASS), 4),
        "brass_old": round(bw_mesh.luminance(C_BRASS_OLD), 4),
        "bone": round(bw_mesh.luminance(C_BONE), 4),
        "amber": round(bw_mesh.luminance(C_AMBER), 4),
        "amber_rim": round(bw_mesh.luminance(C_AMBER_LO), 4),
    }


def silhouette_targets():
    """The numbers the design is aiming at, checked against the built mesh by build_morrowfang."""
    return {
        "withersMetres": P["withers"],
        "hipMetres": P["hip"],
        "noseY": P["nose_y"],
        "lengthMetres": round(P["tail_tip_y"] - P["nose_y"], 3),
        "minSilhouetteFeature": 0.12,
    }
