# Tools/blender/bosses/morrowfang/render_read.py - gameplay-angle read sheet + value probe (C3).
# Run: blender --background --factory-startup "<bellwrought_morrowfang.blend>" --python
#        Tools\blender\bosses\morrowfang\render_read.py -- --out "<dir>" [--tag pass3] [--size 512]
#        [--field 5.0] [--yaw 45] [--pitch 52] [--fov 28] [--floor-y 0.12] [--beats <csv>]
#
# The same discipline as Tools/blender/render_weapon_read.py, aimed at the question this boss has to
# answer: does the hound READ from the fixed gameplay camera (yaw 45, pitch 52, FOV 28, 1080p), and
# does each telegraph read at that angle? For every beat it renders
#   * a beauty tile from the gameplay camera at a FIXED scale (--field metres across the tile, so
#     size/field px per metre; 512/5.0 = 102 px/m against the 1080p mid-camera 127 px/m of D-016),
#     over a preview floor of linear luminance --floor-y, and
#   * an ID tile (flat emission per surface group: hide | iron | brass | bone | amber | chain | floor)
# then reports, per group, the mean/median LINEAR luminance of the beauty pixels, the pixel share of
# the animal's footprint, and the silhouette's width/height in metres and pixels.
# Preview only: the floor and ID copies live in this session, nothing is saved to the .blend.
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(os.path.dirname(HERE)))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_export, bw_log, bw_preview, check_blender_version  # noqa: E402

SCRIPT = "render_read"
PREFIX = "BW_MR_"
GROUPS = [("hide", (1.0, 0.0, 0.0)), ("iron", (0.0, 1.0, 0.0)), ("brass", (0.0, 0.0, 1.0)),
          ("bone", (1.0, 1.0, 0.0)), ("amber", (1.0, 0.0, 1.0)), ("chain", (0.0, 1.0, 1.0)),
          ("floor", (1.0, 1.0, 1.0))]
GROUP_INDEX = {g: i for i, (g, _c) in enumerate(GROUPS)}
GROUP_COLOR = dict(GROUPS)

# beat -> (clip token, how). `how` picks the frame: start | tell | contact | recovery | quarter | end
DEFAULT_BEATS = [
    # row 1 - the resting states and the two close checks, tell then contact then recovery
    ("idle", "idle_loop", "start"),
    ("snap_tell", "bell_jaw_snap", "tell"),
    ("snap_contact", "bell_jaw_snap", "contact"),
    ("snap_recovery", "bell_jaw_snap", "recovery"),
    ("rake_tell", "foreclaw_rake", "tell"),
    # row 2 - the rake arc, the delay branch and the gap closer
    ("rake_contact", "foreclaw_rake", "contact"),
    ("rake_recovery", "foreclaw_rake", "recovery"),
    ("delay_handoff", "rake_bite_delay_rake", "end"),
    ("delay_bite", "rake_bite_delay_bite", "contact"),
    ("pounce_tell", "chain_pounce", "tell"),
    # row 3 - the space-control tools
    ("pounce_contact", "chain_pounce", "contact"),
    ("pounce_miss", "chain_pounce_miss", "quarter"),
    ("circle_run", "dragging_circle", "contact"),
    ("toll_tell", "collar_toll_ring_one", "tell"),
    ("toll_ring", "collar_toll_ring_one", "contact"),
    # row 4 - phase two, punish states and the flow clips
    ("rush_tell", "shoulder_rush", "tell"),
    ("rush_impact", "shoulder_rush", "recovery"),
    ("twin_second", "twin_pounce_second", "contact"),
    ("frenzy_bite", "frenzy_bite", "contact"),
    ("break_down", "break_loop", "quarter"),
    # row 5 - the states
    ("p2_idle", "idle_p2_loop", "start"),
    ("dormant", "dormant_loop", "start"),
    ("phase_break", "phase_transition", "tick132"),
    ("death", "death", "end"),
    ("victory", "victory_loop", "start"),
]
STATIC_BEAT = [("rest", None, "start")]


def beat_frame(act, how):
    meta = bw_actions.read_clip_meta(act) or {}
    s, e = int(act.frame_start), int(act.frame_end)
    cw = meta.get("contactWindow")
    if how == "start":
        return s
    if how == "end":
        return e
    if how == "quarter":
        return s + (e - s) // 4
    if how == "contact":
        return int(cw[0]) if cw else s + (e - s) // 2
    if how in ("contact2", "contact3"):
        i = int(how[-1]) - 1
        w = (meta.get("contactWindows") or [])
        return int(w[i][0]) if len(w) > i else (int(cw[0]) if cw else s + (e - s) // 2)
    if how == "gap":
        w = (meta.get("contactWindows") or [])
        return int((w[0][1] + w[1][0]) // 2) if len(w) > 1 else s + (e - s) // 2
    if how.startswith("tick"):
        return min(e, s + int(how[4:]))
    if how == "recovery":
        return int(cw[1]) + max(1, (e - int(cw[1])) // 3) if cw else s + 2 * (e - s) // 3
    if how == "tell":
        t = meta.get("tellTick")
        if t is not None:
            return max(s, int(t) - 1)
        return max(s, (int(cw[0]) if cw else s + (e - s) // 2) - 6)
    raise ValueError(how)


def ensure_floor(y_lin, extent=14.0):
    ob = bpy.data.objects.get(PREFIX + "Floor")
    if ob is None:
        me = bpy.data.meshes.new(PREFIX + "Floor")
        me.from_pydata([(-extent, -extent, 0), (extent, -extent, 0), (extent, extent, 0), (-extent, extent, 0)],
                       [], [(0, 1, 2, 3)])
        ob = bpy.data.objects.new(PREFIX + "Floor", me)
        bpy.context.scene.collection.objects.link(ob)
        mat = bpy.data.materials.new(PREFIX + "FloorMat")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (y_lin, y_lin, y_lin, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.92
        bsdf.inputs["Metallic"].default_value = 0.0
        me.materials.append(mat)
    ob.hide_render = False
    return ob


def id_material(group):
    name = PREFIX + "ID_" + group
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        for n in list(nt.nodes):
            nt.nodes.remove(n)
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        c = GROUP_COLOR[group]
        em.inputs["Color"].default_value = (c[0], c[1], c[2], 1.0)
        em.inputs["Strength"].default_value = 1.0
        nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
        mat.use_backface_culling = False
    return mat


def family_of(mat_name):
    fam = mat_name.split("_")[-1] if mat_name else ""
    return fam if fam in GROUP_INDEX else "iron"


def make_id_copy(ob, chain_bones, amber_faces):
    """A copy of `ob` with one flat emission material per surface group. The amber cell and the chain
    bones are their own groups: both live on materials shared with other parts (brass / iron), so a
    per-material split alone would hide exactly the two things this sheet exists to measure."""
    cp = ob.copy()
    cp.data = ob.data.copy()
    cp.name = PREFIX + "ID_" + ob.name
    bpy.context.scene.collection.objects.link(cp)
    me = cp.data
    src_names = [m.name if m is not None else "" for m in me.materials]
    src_index = [p.material_index for p in me.polygons]      # materials.clear() zeroes these
    me.materials.clear()
    for g, _c in GROUPS:
        me.materials.append(id_material(g))
    chain_gi = {vg.index for vg in ob.vertex_groups if vg.name.startswith("Chain_")}
    v_chain = [any(g.group in chain_gi for g in v.groups) for v in me.vertices]
    for pi, p in enumerate(me.polygons):
        if pi in amber_faces:
            p.material_index = GROUP_INDEX["amber"]
        elif chain_gi and all(v_chain[i] for i in p.vertices):
            p.material_index = GROUP_INDEX["chain"]
        else:
            p.material_index = GROUP_INDEX[family_of(src_names[src_index[pi]] if src_index[pi] < len(src_names) else "")]
    return cp


def amber_face_indices(ob, atlas_cells=4):
    """Polygons whose UVs land in the atlas cell named `amber` (cells are an NxN grid allocated in
    call order; the rect is recovered from the mesh's own UVs, so this needs no build-time state)."""
    from morrowfang_body import declare_cells
    from bw_pipeline import bw_mesh

    probe = bw_mesh.PartBuilder("probe", atlas_size=1024, atlas_cells=atlas_cells)
    declare_cells(probe)
    if "amber" not in probe.atlas.cells:
        return set()
    u0, v0, u1, v1 = probe.atlas.rect_inset("amber")
    me = ob.data
    uv = me.uv_layers.active.data
    out = set()
    for p in me.polygons:
        inside = True
        for li in p.loop_indices:
            u, v = uv[li].uv
            if not (u0 - 1e-4 <= u <= u1 + 1e-4 and v0 - 1e-4 <= v <= v1 + 1e-4):
                inside = False
                break
        if inside:
            out.add(p.index)
    return out


def place_fixed_camera(cam, centre, yaw, pitch, fov, field):
    """Camera at the gameplay angle, backed off so exactly `field` metres span the tile width."""
    import math

    cam.data.type = "PERSP"
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.lens_unit = "FOV"
    cam.data.angle = math.radians(fov)
    dist = (field * 0.5) / math.tan(math.radians(fov) / 2.0)
    d = bw_preview._dir_from(yaw, pitch)
    cam.location = Vector(centre) + d * dist
    bw_preview._aim(cam, centre)
    cam.data.clip_start = max(0.01, dist * 0.05)
    cam.data.clip_end = dist * 4.0 + 40.0
    return dist


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "gameplay-angle read sheet + value probe for Morrowfang")
    p.add_argument("--out", required=True)
    p.add_argument("--tag", default="read")
    p.add_argument("--size", type=int, default=512)
    p.add_argument("--field", type=float, default=5.0, help="metres across a tile at the fixed scale")
    p.add_argument("--yaw", type=float, default=45.0)
    p.add_argument("--pitch", type=float, default=52.0)
    p.add_argument("--fov", type=float, default=28.0)
    p.add_argument("--floor-y", dest="floor_y", type=float, default=0.12)
    p.add_argument("--beats", default=None, help="csv of beat names; default = the telegraph set")
    p.add_argument("--cols", type=int, default=5)
    a = bw_args.parse(p)
    source = bpy.data.filepath
    if not source:
        raise bw_args.UsageError("no .blend loaded: pass the source file before --python")
    subject = bw_export.subject_from_blend(source)
    arm = bw_export.find_subject_armature(subject)
    if arm is None:
        raise bw_log.PipelineFailure("armature %r not found" % subject)
    body = bw_export.export_objects(arm)
    mesh = next((o for o in body if o.type == "MESH"), None)
    if mesh is None:
        raise bw_log.PipelineFailure("no skinned mesh to render")
    log.asset_banner("read", subject, arm.get("pfs_version"), source)

    acts = {x.name: x for x in bw_actions.actions_for(arm)}
    beats = DEFAULT_BEATS if acts else STATIC_BEAT
    if a.beats:
        want = set(bw_args.csv_list(a.beats))
        beats = [b for b in beats if b[0] in want]
        if not beats:
            raise bw_args.UsageError("--beats matched nothing (have %s)" % [b[0] for b in DEFAULT_BEATS])

    out = os.path.abspath(a.out)
    os.makedirs(out, exist_ok=True)
    bw_preview.setup_scene(a.size, samples=24)
    bpy.context.scene.render.resolution_x = a.size
    bpy.context.scene.render.resolution_y = a.size
    cam = bw_preview.ensure_camera()
    ensure_floor(a.floor_y)
    # lights aimed at the animal's own centre, not the floor's
    bw_actions.reset_pose(arm)
    centre, radius = bw_preview.frame_bounds([mesh])
    bw_preview.ensure_lights(centre, radius)
    amber = amber_face_indices(mesh)
    log.info("amber faces %d of %d" % (len(amber), len(mesh.data.polygons)))
    id_copy = make_id_copy(mesh, None, amber)
    id_floor = bpy.data.objects[PREFIX + "Floor"]

    px_per_m = a.size / float(a.field)
    beauty, ids, rows = [], [], []
    for name, clip, how in beats:
        act = acts.get("%s_%s" % (subject, clip)) if clip else None
        frame = beat_frame(act, how) if act is not None else 0
        bw_preview.apply_pose(arm, act, frame)
        c, rad = bw_preview.frame_bounds([mesh])
        c = Vector((c.x, c.y, max(0.85, c.z)))
        # re-place the lights on THIS beat's centre. Placing them once on the rest pose left the two
        # clips that travel (the 6.5 m pounce landing, the 9 m rush) a third as bright as the rest of
        # the sheet, which made their luminance numbers incomparable rather than wrong.
        bw_preview.ensure_lights(c, rad)
        place_fixed_camera(cam, c, a.yaw, a.pitch, a.fov, a.field)
        bp = os.path.join(out, "_frames", "%s_%s_%s.png" % (subject, a.tag, name))
        mesh.hide_render, id_copy.hide_render = False, True
        id_floor.data.materials[0] = bpy.data.materials[PREFIX + "FloorMat"]
        bw_preview.render_still(bp)
        beauty.append(bp)
        ip = os.path.join(out, "_frames", "%s_%s_%s_id.png" % (subject, a.tag, name))
        mesh.hide_render, id_copy.hide_render = True, False
        id_floor.data.materials[0] = id_material("floor")
        bw_preview.render_still(ip)
        ids.append(ip)
        mesh.hide_render, id_copy.hide_render = False, True
        id_floor.data.materials[0] = bpy.data.materials[PREFIX + "FloorMat"]
        rows.append(probe(bp, ip, name, act.name if act else None, frame, px_per_m))
        log.info("beat %-16s clip=%-28s frame=%-4s cover=%.3f groups=%s"
                 % (name, act.name if act else "-", frame, rows[-1]["coverage"],
                    {k: v["meanY"] for k, v in sorted(rows[-1]["groups"].items())}))

    sheet = bw_preview.contact_sheet(beauty, os.path.join(out, "cap_%s_read_%s.png" % (subject, a.tag)), a.cols)
    log.output(sheet)
    id_sheet = bw_preview.contact_sheet(ids, os.path.join(out, "cap_%s_read_%s_id.png" % (subject, a.tag)), a.cols)
    log.output(id_sheet)
    report = {"subject": subject, "tag": a.tag, "camera": {"yaw": a.yaw, "pitch": a.pitch, "fov": a.fov},
              "fieldMetres": a.field, "pixelsPerMetre": round(px_per_m, 2), "floorLuminance": a.floor_y,
              "sheet": sheet, "idSheet": id_sheet, "beats": rows}
    jp = os.path.join(out, "read_%s.json" % a.tag)
    bw_log.write_json(jp, report)
    log.output(jp)
    bw_actions.reset_pose(arm)
    return 0


def probe(beauty_path, id_path, name, clip, frame, px_per_m):
    """Per-group linear luminance of the beauty render, masked by the ID render."""
    w, h, b = bw_preview.load_rgba8(beauty_path)
    _w2, _h2, i = bw_preview.load_rgba8(id_path)
    srgb = b[:, :, :3].astype(np.float32) / 255.0
    lin = np.where(srgb <= 0.04045, srgb / 12.92, ((srgb + 0.055) / 1.055) ** 2.4)
    lum = 0.2126 * lin[:, :, 0] + 0.7152 * lin[:, :, 1] + 0.0722 * lin[:, :, 2]
    idf = i[:, :, :3].astype(np.float32) / 255.0
    groups = {}
    body_mask = np.zeros((h, w), dtype=bool)
    for g, c in GROUPS:
        m = (np.abs(idf[:, :, 0] - c[0]) < 0.25) & (np.abs(idf[:, :, 1] - c[1]) < 0.25) & (np.abs(idf[:, :, 2] - c[2]) < 0.25)
        n = int(m.sum())
        if g != "floor" and n:
            body_mask |= m
        if n:
            v = lum[m]
            groups[g] = {"px": n, "meanY": round(float(v.mean()), 4), "medianY": round(float(np.median(v)), 4),
                         "p05Y": round(float(np.percentile(v, 5)), 4), "p95Y": round(float(np.percentile(v, 95)), 4)}
    cover = float(body_mask.sum()) / float(w * h)
    ys, xs = np.nonzero(body_mask)
    extent = {"widthPx": int(xs.max() - xs.min() + 1), "heightPx": int(ys.max() - ys.min() + 1)} if len(xs) else {}
    if extent:
        extent["widthMetresProjected"] = round(extent["widthPx"] / px_per_m, 3)
        extent["heightMetresProjected"] = round(extent["heightPx"] / px_per_m, 3)
    floor_y = groups.get("floor", {}).get("meanY")
    contrast = {}
    if floor_y:
        for g, v in groups.items():
            if g != "floor":
                contrast[g] = round(abs(v["meanY"] - floor_y), 4)
    return {"beat": name, "clip": clip, "frame": frame, "coverage": round(cover, 4),
            "extent": extent, "groups": groups, "contrastAgainstFloor": contrast,
            "beauty": beauty_path, "id": id_path}


bw_log.run(SCRIPT, main)
