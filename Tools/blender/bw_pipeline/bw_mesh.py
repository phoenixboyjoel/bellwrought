"""bw_mesh - procedural part-based mesh building for BELLWROUGHT characters and weapons (B4, 2026-09-05).

Everything here is bmesh + numpy: no downloaded models, no traced reference, no GUI operators.

    pm = PartBuilder(subject, atlas_cells=4)
    pm.tube(p0, p1, r0, r1, bone="Shin_L", mat="iron", cell="iron_leg")
    pm.box(center, size, bone=..., mat=..., cell=...)
    pm.lathe(profile, ...); pm.sweep(profile2d, frames, ...); pm.sphere(...)
    ob = pm.finalize(arm, materials)          # one mesh object, rigid 1.0 weights per part bone

UV atlas: every part is box-projected (or given explicit u=angle/v=length UVs by the lathe/sweep
builders) into a named cell of an NxN grid on one atlas image `t_<subject>_bc`; paint_atlas() fills
each cell with a hand-painted-look band: base colour, top/bottom gradient (light/shadow), 2-octave
value-noise breakup (deterministic seed), optional horizontal bands. Texture detail below 0.04 m is
never authored (D-016); everything smaller is a value band.
"""

import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector


# ---- colour helpers ------------------------------------------------------------------------------

def hex_rgb(h):
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0)


def srgb_to_linear(c):
    return tuple((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def mix(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3))


def scale_rgb(c, k):
    return tuple(min(1.0, max(0.0, v * k)) for v in c)


def luminance(c):
    lin = srgb_to_linear(c)
    return 0.2126 * lin[0] + 0.7152 * lin[1] + 0.0722 * lin[2]


# ---- atlas cells ---------------------------------------------------------------------------------

class Atlas:
    """NxN grid of named cells on one square texture. Cells are allocated in call order (deterministic)."""

    def __init__(self, size=1024, cells=4, margin_px=3):
        self.size = int(size)
        self.n = int(cells)
        self.margin = margin_px / float(size)
        self.cells = {}
        self.styles = {}

    def cell(self, name, style=None):
        if name not in self.cells:
            i = len(self.cells)
            if i >= self.n * self.n:
                raise ValueError("atlas full (%d cells)" % (self.n * self.n))
            c, r = i % self.n, i // self.n
            w = 1.0 / self.n
            self.cells[name] = (c * w, r * w, (c + 1) * w, (r + 1) * w)
        if style is not None:
            self.styles[name] = style
        return self.cells[name]

    def rect_inset(self, name):
        u0, v0, u1, v1 = self.cells[name]
        m = self.margin
        return (u0 + m, v0 + m, u1 - m, v1 - m)


# ---- painting ------------------------------------------------------------------------------------

def _value_noise(rng, h, w, cells):
    """Smooth value noise (bilinear upsampled random grid) in [0,1], shape (h, w)."""
    g = rng.random_sample((cells + 1, cells + 1))
    ys = np.linspace(0, cells, h, endpoint=False)
    xs = np.linspace(0, cells, w, endpoint=False)
    y0 = np.floor(ys).astype(int)
    x0 = np.floor(xs).astype(int)
    fy = (ys - y0)[:, None]
    fx = (xs - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy)
    fx = fx * fx * (3 - 2 * fx)
    a = g[y0][:, x0]
    b = g[y0][:, x0 + 1]
    c = g[y0 + 1][:, x0]
    d = g[y0 + 1][:, x0 + 1]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def paint_cell(img, rect_px, style, rng):
    """style: base (sRGB rgb), light, shadow, grad ('v' bottom->top | 'u' | None), noise (0..1 amount),
    bands [(v0, v1, rgb)], stripes [(u0, u1, rgb)], speckle (0..1), edge_dark (0..1)."""
    x0, y0, x1, y1 = rect_px
    h, w = y1 - y0, x1 - x0
    base = np.array(style["base"], dtype=np.float32)
    light = np.array(style.get("light", scale_rgb(style["base"], 1.18)), dtype=np.float32)
    shadow = np.array(style.get("shadow", scale_rgb(style["base"], 0.72)), dtype=np.float32)
    v = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
    u = np.linspace(0.0, 1.0, w, dtype=np.float32)[None, :]
    grad = style.get("grad", "v")
    if grad == "v":
        t = np.repeat(v, w, axis=1)
    elif grad == "u":
        t = np.repeat(u, h, axis=0)
    else:
        t = np.full((h, w), 0.5, dtype=np.float32)
    if style.get("flip"):
        t = 1.0 - t
    # three flat-ish bands (hand-painted: constant-step ramp with soft seams) + optional smooth part
    steps = float(style.get("steps", 3))
    tq = np.floor(t * steps) / max(1.0, steps - 1)
    tq = np.clip(tq, 0, 1)
    tt = (0.65 * tq + 0.35 * t)[:, :, None]
    col = np.where(tt < 0.5,
                   shadow[None, None, :] * (1 - 2 * tt) + base[None, None, :] * (2 * tt),
                   base[None, None, :] * (2 - 2 * tt) + light[None, None, :] * (2 * tt - 1))
    amt = float(style.get("noise", 0.08))
    if amt > 0:
        n1 = _value_noise(rng, h, w, 3)
        n2 = _value_noise(rng, h, w, 9)
        n = (n1 * 0.7 + n2 * 0.3) - 0.5
        col = col * (1.0 + amt * 2.0 * n)[:, :, None]
    warm = float(style.get("warmcool", 0.0))
    if warm:
        # warm/cool shift across u: left cooler, right warmer (a low-frequency colour breath)
        sh = np.broadcast_to(((u[0] - 0.5) * warm)[None, :], (h, w))
        col = col + np.stack([sh, sh * 0.2, -sh], axis=-1) * 0.5
    for (b0, b1, rgb) in style.get("bands", []):
        ya, yb = int(round(b0 * h)), int(round(b1 * h))
        col[ya:yb, :, :] = np.array(rgb, dtype=np.float32)[None, None, :]
    for (a0, a1, rgb) in style.get("stripes", []):
        xa, xb = int(round(a0 * w)), int(round(a1 * w))
        col[:, xa:xb, :] = np.array(rgb, dtype=np.float32)[None, None, :]
    for (a0, a1, b0, b1, rgb) in style.get("patches", []):   # (u0, u1, v0, v1, rgb)
        xa, xb = int(round(a0 * w)), int(round(a1 * w))
        ya, yb = int(round(b0 * h)), int(round(b1 * h))
        col[ya:yb, xa:xb, :] = np.array(rgb, dtype=np.float32)[None, None, :]
    spk = float(style.get("speckle", 0.0))
    if spk > 0:
        m = rng.random_sample((h, w)) < spk * 0.05
        col[m] = col[m] * 0.8
    ed = float(style.get("edge_dark", 0.0))
    if ed > 0:
        e = int(max(1, round(min(h, w) * 0.06)))
        col[:e, :, :] *= (1 - ed)
        col[-e:, :, :] *= (1 - ed)
        col[:, :e, :] *= (1 - ed)
        col[:, -e:, :] *= (1 - ed)
    col = np.clip(col, 0.0, 1.0)
    img[y0:y1, x0:x1, 0:3] = col
    img[y0:y1, x0:x1, 3] = 1.0


def paint_atlas(atlas, seed=7):
    """Return float32 (S,S,4) RGBA in sRGB encoding (row 0 = v 0 = bottom, matching Image.pixels)."""
    S = atlas.size
    img = np.zeros((S, S, 4), dtype=np.float32)
    img[:, :, 0:3] = 0.35
    img[:, :, 3] = 1.0
    rng = np.random.RandomState(seed)
    for name in sorted(atlas.cells):
        st = atlas.styles.get(name)
        if st is None:
            continue
        u0, v0, u1, v1 = atlas.cells[name]
        rect = (int(round(u0 * S)), int(round(v0 * S)), int(round(u1 * S)), int(round(v1 * S)))
        paint_cell(img, rect, st, rng)
    return img


def make_image(name, pixels):
    """Create+pack an 8-bit sRGB image from float32 (H,W,4) sRGB-encoded pixels."""
    h, w = pixels.shape[0], pixels.shape[1]
    old = bpy.data.images.get(name)
    if old is not None:
        bpy.data.images.remove(old)
    img = bpy.data.images.new(name, w, h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(pixels, dtype=np.float32).ravel())
    img.file_format = "PNG"
    img.pack()
    return img


# ---- materials -----------------------------------------------------------------------------------

def make_material(name, image, roughness, metallic, tint=(1.0, 1.0, 1.0)):
    mat = bpy.data.materials.get(name)
    if mat is not None:
        bpy.data.materials.remove(mat)
    mat = bpy.data.materials.new(name)
    if mat.node_tree is None:
        mat.use_nodes = True
    mat.use_backface_culling = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.name = "t_basecolor"
    tex.image = image
    tex.interpolation = "Closest" if image.size[0] <= 128 else "Linear"
    tex.location = (-400, 200)
    uvn = nt.nodes.new("ShaderNodeUVMap")
    uvn.uv_map = "UVMap"
    uvn.location = (-650, 200)
    nt.links.new(uvn.outputs["UV"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = float(roughness)
    bsdf.inputs["Metallic"].default_value = float(metallic)
    return mat


# ---- geometry builders ---------------------------------------------------------------------------

def _frame_matrix(p0, p1, roll=0.0):
    """Matrix placing local +Z from p0 to p1 (origin at the midpoint), with a roll about that axis."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-9:
        d = Vector((0, 0, 1e-6))
    q = d.normalized().to_track_quat("Z", "Y")
    m = Matrix.Translation((p0 + p1) / 2.0) @ q.to_matrix().to_4x4()
    if roll:
        m = m @ Matrix.Rotation(roll, 4, "Z")
    return m


class PartBuilder:
    def __init__(self, subject, atlas_size=1024, atlas_cells=4):
        self.subject = subject
        self.bm = bmesh.new()
        self.uv_lay = self.bm.loops.layers.uv.new("UVMap")
        self.bone_lay = self.bm.verts.layers.int.new("bw_bone")
        self.part_lay = self.bm.verts.layers.int.new("bw_part")
        self.bone_ids = {}
        self.mat_ids = {}
        self.atlas = Atlas(atlas_size, atlas_cells)
        self.parts = []
        self._part_counter = 0

    # -- bookkeeping ---------------------------------------------------------------------------
    def _bone_id(self, bone):
        return self.bone_ids.setdefault(bone, len(self.bone_ids))

    def material_index(self, mat):
        return self.mat_ids.setdefault(mat, len(self.mat_ids))

    def _register(self, verts, faces, bone, mat, cell, smooth, project=True):
        bid = self._bone_id(bone)
        pid = self._part_counter
        self._part_counter += 1
        mi = self.material_index(mat)
        for v in verts:
            v[self.bone_lay] = bid
            v[self.part_lay] = pid
        for f in faces:
            f.material_index = mi
            f.smooth = bool(smooth)
            f.normal_update()   # bevel/ops output can carry stale normals; projection and recell read them
        if project:
            self._box_project(faces)
        self._remap_uv(faces, cell)
        self.parts.append({"id": pid, "bone": bone, "mat": mat, "cell": cell, "verts": len(verts), "faces": len(faces)})
        return verts, faces

    def _box_project(self, faces):
        verts = {v for f in faces for v in f.verts}
        lo = Vector((min(v.co.x for v in verts), min(v.co.y for v in verts), min(v.co.z for v in verts)))
        hi = Vector((max(v.co.x for v in verts), max(v.co.y for v in verts), max(v.co.z for v in verts)))
        span = Vector((max(1e-6, hi.x - lo.x), max(1e-6, hi.y - lo.y), max(1e-6, hi.z - lo.z)))
        for f in faces:
            n = f.normal
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for loop in f.loops:
                p = loop.vert.co
                if az >= ax and az >= ay:      # cap: u along x, v along y
                    uv = ((p.x - lo.x) / span.x, (p.y - lo.y) / span.y)
                elif ax >= ay:                 # side facing x: u along y, v along z
                    uv = ((p.y - lo.y) / span.y, (p.z - lo.z) / span.z)
                else:                          # side facing y: u along x, v along z
                    uv = ((p.x - lo.x) / span.x, (p.z - lo.z) / span.z)
                loop[self.uv_lay].uv = uv

    def _remap_uv(self, faces, cell):
        u0, v0, u1, v1 = self.atlas.rect_inset(cell)
        for f in faces:
            for loop in f.loops:
                u, v = loop[self.uv_lay].uv
                u = min(1.0, max(0.0, u))
                v = min(1.0, max(0.0, v))
                loop[self.uv_lay].uv = (u0 + u * (u1 - u0), v0 + v * (v1 - v0))

    def style(self, cell, **style):
        """Declare the paint style of an atlas cell (allocates the cell)."""
        self.atlas.cell(cell, style)
        return cell

    def recell(self, faces, cell, predicate=None):
        """Move the UVs of `faces` (those passing predicate(face)) into another cell: two-tone parts
        (e.g. the ember lining on the inner face of the mantle). Faces are assumed to hold the
        previous cell's inset rect; they are re-normalised first."""
        src = None
        for f in faces:
            if predicate is not None and not predicate(f):
                continue
            if src is None:
                # recover the source rect from the part's first face (all faces share one cell)
                for name, rect in self.atlas.cells.items():
                    u0, v0, u1, v1 = self.atlas.rect_inset(name)
                    uu, vv = f.loops[0][self.uv_lay].uv
                    if u0 - 1e-6 <= uu <= u1 + 1e-6 and v0 - 1e-6 <= vv <= v1 + 1e-6:
                        src = (u0, v0, u1, v1)
                        break
                if src is None:
                    src = (0.0, 0.0, 1.0, 1.0)
            du0, dv0, du1, dv1 = self.atlas.rect_inset(cell)
            for loop in f.loops:
                u, v = loop[self.uv_lay].uv
                nu = (u - src[0]) / max(1e-9, src[2] - src[0])
                nv = (v - src[1]) / max(1e-9, src[3] - src[1])
                loop[self.uv_lay].uv = (du0 + nu * (du1 - du0), dv0 + nv * (dv1 - dv0))

    # -- primitives ----------------------------------------------------------------------------
    def tube(self, p0, p1, r0, r1, bone, mat, cell, segments=8, sx=1.0, sy=1.0, roll=0.0, caps=True, smooth=True):
        p0, p1 = Vector(p0), Vector(p1)
        m = _frame_matrix(p0, p1, roll) @ Matrix.Diagonal((sx, sy, 1.0, 1.0))
        res = bmesh.ops.create_cone(self.bm, cap_ends=caps, cap_tris=False, segments=int(segments),
                                    radius1=float(r0), radius2=float(r1), depth=(p1 - p0).length, matrix=m, calc_uvs=False)
        verts = res["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        return self._register(verts, faces, bone, mat, cell, smooth)

    def capsule(self, p0, p1, r, bone, mat, cell, segments=8, smooth=True):
        """Tube with spherical-ish ends (sphere caps as separate parts of the same bone)."""
        self.tube(p0, p1, r, r, bone, mat, cell, segments, caps=False, smooth=smooth)
        self.sphere(p0, r, bone, mat, cell, u=segments, v=6, smooth=smooth)
        self.sphere(p1, r, bone, mat, cell, u=segments, v=6, smooth=smooth)

    def sphere(self, center, r, bone, mat, cell, u=10, v=8, scale=(1.0, 1.0, 1.0), rot=None, smooth=True):
        m = Matrix.Translation(Vector(center))
        if rot is not None:
            m = m @ rot.to_4x4() if hasattr(rot, "to_4x4") else m @ rot
        m = m @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=int(u), v_segments=int(v), radius=float(r), matrix=m, calc_uvs=False)
        verts = res["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        return self._register(verts, faces, bone, mat, cell, smooth)

    def box(self, center, size, bone, mat, cell, rot=None, bevel=0.0, bevel_segments=1, smooth=False):
        m = Matrix.Translation(Vector(center))
        if rot is not None:
            m = m @ (rot.to_4x4() if hasattr(rot, "to_4x4") else rot)
        m = m @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m, calc_uvs=False)
        verts = res["verts"]
        faces = list({f for v in verts for f in v.link_faces})
        if bevel > 0:
            edges = list({e for f in faces for e in f.edges})
            r = bmesh.ops.bevel(self.bm, geom=edges, offset=float(bevel), offset_type="OFFSET", segments=int(bevel_segments),
                                profile=0.7, affect="EDGES", clamp_overlap=True)
            faces = list({f for f in r["faces"]} | {f for f in faces if f.is_valid})
            verts = list({v for f in faces for v in f.verts})
        return self._register(verts, faces, bone, mat, cell, smooth)

    def lathe(self, profile, bone, mat, cell, segments=12, matrix=None, cap_top=True, cap_bottom=False,
              rim_jitter=None, smooth=True, u_offset=0.0, jitter_index=-1):
        """Revolve profile [(radius, z), ...] (top first or bottom first, any order) around local Z.
        UV: u = angle, v = profile index normalised. rim_jitter: list of per-segment z offsets applied
        to the profile ring `jitter_index` (default the last one) for broken edges."""
        matrix = matrix or Matrix.Identity(4)
        rings = []
        n = len(profile)
        ji = jitter_index % n
        for i, (r, z) in enumerate(profile):
            ring = []
            for s in range(segments):
                a = 2 * math.pi * s / segments
                zz = z
                if rim_jitter is not None and i == ji:
                    zz = z + rim_jitter[s % len(rim_jitter)]
                co = matrix @ Vector((math.cos(a) * r, math.sin(a) * r, zz))
                ring.append(self.bm.verts.new(co))
            rings.append(ring)
        faces = []
        for i in range(n - 1):
            for s in range(segments):
                a, b = rings[i][s], rings[i][(s + 1) % segments]
                c, d = rings[i + 1][(s + 1) % segments], rings[i + 1][s]
                try:
                    f = self.bm.faces.new((a, b, c, d))
                except ValueError:
                    continue
                faces.append(f)
                us = [s / segments, (s + 1) / segments, (s + 1) / segments, s / segments]
                vs = [i / (n - 1), i / (n - 1), (i + 1) / (n - 1), (i + 1) / (n - 1)]
                for loop, uu, vv in zip(f.loops, us, vs):
                    loop[self.uv_lay].uv = ((uu + u_offset) % 1.0 if uu < 1.0 else 1.0, vv)
        if cap_top and profile[0][0] > 1e-6:
            f = self.bm.faces.new(list(reversed(rings[0])))
            faces.append(f)
            for loop in f.loops:
                loop[self.uv_lay].uv = (0.5, 0.0)
        if cap_bottom and profile[-1][0] > 1e-6:
            f = self.bm.faces.new(rings[-1])
            faces.append(f)
            for loop in f.loops:
                loop[self.uv_lay].uv = (0.5, 1.0)
        verts = [v for ring in rings for v in ring]
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        return self._register(verts, faces, bone, mat, cell, smooth, project=False)

    def sweep(self, profile2d, frames, bone, mat, cell, scales=None, cap_start=True, cap_end=True, smooth=True,
              closed_profile=True, profiles=None, ring_bones=None):
        """Extrude a 2D profile [(x, y)] (in the frame's XY plane, local Z = path direction) through
        `frames` (list of 4x4 matrices). scales: per-frame (sx, sy); profiles: optional per-frame
        profile lists (same point count) overriding profile2d. UV: u along profile, v along path.
        ring_bones: optional per-frame bone names - each ring is weighted rigidly to its own bone so a
        continuous ribbon bends at the joints (single-influence skinning; cloth chains, A5 s5.2 rule 5)."""
        rings = []
        n = len(frames)
        for i, m in enumerate(frames):
            sx, sy = (scales[i] if scales else (1.0, 1.0))
            prof = profiles[i] if profiles else profile2d
            ring = [self.bm.verts.new(m @ Vector((x * sx, y * sy, 0.0))) for (x, y) in prof]
            rings.append(ring)
        ring_bone_of = {}
        if ring_bones:
            for i, ring in enumerate(rings):
                for v in ring:
                    ring_bone_of[v] = ring_bones[i]
        k = len(profile2d)
        faces = []
        span = k if closed_profile else k - 1
        for i in range(n - 1):
            for s in range(span):
                a, b = rings[i][s], rings[i][(s + 1) % k]
                c, d = rings[i + 1][(s + 1) % k], rings[i + 1][s]
                try:
                    f = self.bm.faces.new((a, b, c, d))
                except ValueError:
                    continue
                faces.append(f)
                us = [s / k, (s + 1) / k, (s + 1) / k, s / k]
                vs = [i / (n - 1), i / (n - 1), (i + 1) / (n - 1), (i + 1) / (n - 1)]
                for loop, uu, vv in zip(f.loops, us, vs):
                    loop[self.uv_lay].uv = (uu, vv)
        if closed_profile and cap_start and k >= 3:
            try:
                f = self.bm.faces.new(rings[0])
                faces.append(f)
                for loop in f.loops:
                    loop[self.uv_lay].uv = (0.5, 0.0)
            except ValueError:
                pass
        if closed_profile and cap_end and k >= 3:
            try:
                f = self.bm.faces.new(list(reversed(rings[-1])))
                faces.append(f)
                for loop in f.loops:
                    loop[self.uv_lay].uv = (0.5, 1.0)
            except ValueError:
                pass
        verts = [v for ring in rings for v in ring]
        bmesh.ops.remove_doubles(self.bm, verts=verts, dist=1e-6)
        faces = [f for f in faces if f.is_valid]
        verts = list({v for f in faces for v in f.verts})
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        out = self._register(verts, faces, bone, mat, cell, smooth, project=False)
        if ring_bone_of:
            for v in verts:
                b = ring_bone_of.get(v)
                if b is not None:
                    v[self.bone_lay] = self._bone_id(b)
        return out

    def strip(self, points, width, thickness, bone, mat, cell, widths=None, smooth=False, up=Vector((0, 0, 1)), ring_bones=None,
              width_dir=None, profile=None):
        """Ribbon (rectangular sweep) along a polyline: cloth strips, sashes, mantle segments.
        ring_bones: per-point bone names (see sweep) for a ribbon that bends over a bone chain.
        width_dir: optional world direction the ribbon's WIDTH should follow (projected perpendicular to the
        path). Without it the frame comes from to_track_quat('Z','Y'), whose up-hint degenerates for a
        near-vertical path and can roll the ribbon 90 deg about the path (seen on the mantle, 2026-09-05).
        profile: optional closed 2D section [(x_width, y_thickness)] replacing the rectangle (B4 fix wave 2: a
        folded mantle section); its x extent should be +-width/2 so `widths` scale it correctly."""
        frames = []
        pts = [Vector(p) for p in points]
        wd = Vector(width_dir).normalized() if width_dir is not None else None
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)])
            if d.length < 1e-9:
                d = Vector((0, 0, -1))
            z = d.normalized()
            if wd is not None:
                x = wd - z * wd.dot(z)
                if x.length < 1e-6:
                    x = Vector((1, 0, 0)) - z * z.x
                x.normalize()
                y = z.cross(x).normalized()
                r = Matrix((x, y, z)).transposed()   # columns = local X (width), Y (thickness), Z (path)
                m = Matrix.Translation(p) @ r.to_4x4()
            else:
                q = z.to_track_quat("Z", "Y")
                m = Matrix.Translation(p) @ q.to_matrix().to_4x4()
            frames.append(m)
        half_w, half_t = width / 2.0, thickness / 2.0
        prof = list(profile) if profile is not None else [(-half_w, -half_t), (half_w, -half_t), (half_w, half_t), (-half_w, half_t)]
        scales = [(w / width, 1.0) for w in widths] if widths else None
        return self.sweep(prof, frames, bone, mat, cell, scales=scales, smooth=smooth, ring_bones=ring_bones,
                          cap_start=False, cap_end=False)

    # -- finalize --------------------------------------------------------------------------------
    def finalize(self, name, arm, materials_by_name, expected_materials=None, library_id=None):
        """materials_by_name: {mat_key: bpy Material} for every key used by parts (slot order = first use)."""
        bm = self.bm
        bm.verts.index_update()
        bm.faces.index_update()
        vert_bone = [(v.index, v[self.bone_lay]) for v in bm.verts]
        # drop the authoring-only int layers so they never become exported mesh attributes
        bm.verts.layers.int.remove(self.bone_lay)
        bm.verts.layers.int.remove(self.part_lay)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        id_to_bone = {i: n for n, i in self.bone_ids.items()}
        for bid, bone in sorted(id_to_bone.items()):
            vg = ob.vertex_groups.new(name=bone)
            idx = [vi for vi, b in vert_bone if b == bid]
            if idx:
                vg.add(idx, 1.0, "REPLACE")
        for key, _i in sorted(self.mat_ids.items(), key=lambda kv: kv[1]):
            me.materials.append(materials_by_name[key])
        ob.modifiers.new("Triangulate", "TRIANGULATE")
        am = ob.modifiers.new("Armature", "ARMATURE")
        am.object = arm
        ob.parent = arm
        if library_id is not None:
            ob["library_id"] = library_id
        ob["bw_expected_materials"] = int(expected_materials if expected_materials is not None else len(self.mat_ids))
        return ob


def mesh_stats(ob):
    me = ob.data
    tris = sum(max(0, len(p.vertices) - 2) for p in me.polygons)
    lo = [min(v.co[i] for v in me.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in me.vertices) for i in range(3)]
    return {"verts": len(me.vertices), "faces": len(me.polygons), "tris": tris,
            "bounds": [round(hi[i] - lo[i], 4) for i in range(3)], "min": [round(v, 4) for v in lo], "max": [round(v, 4) for v in hi]}
