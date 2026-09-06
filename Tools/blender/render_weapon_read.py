# Tools/blender/render_weapon_read.py - gameplay-angle weapon / mantle read sheet + value probe (B4, fix wave 2, 2026-09-05).
# Run: blender --background --factory-startup "<bellwrought_unfinished.blend>" --python Tools/blender/render_weapon_read.py --
#        --out "<dir>" --weapons-dir "Q:\PFS-Media\source\weapons" [--tag before|after] [--size 512] [--field 4.0]
#        [--yaw 45] [--pitch 52] [--fov 28] [--floor-y 0.12]
# For each weapon (vigil, maul, glaive) x beat (idle f0, light_01 wind-up, light_01 contact, heavy wind-up, heavy contact,
# run_loop T/4) it renders the player + attached weapon from the fixed gameplay camera (yaw 45, pitch 52, fov 28: A5 s0.3 /
# bw_preview VIEWS) at a fixed scale (`--field` metres across the tile -> size/field px per metre; 512/4 = 128 px/m, close to
# the 1080p mid-camera 127 px/m of D-016) over a preview floor of linear luminance --floor-y, plus an ID pass (flat emission
# per surface group: weapon | bone | cloth | iron | mantle | wax | floor) and reports per group the mean/median LINEAR
# luminance of the beauty pixels, the pixel count and the projected extent in metres. Output:
#   cap_unfinished_weaponread_<tag>.png (beauty sheet), cap_unfinished_weaponread_<tag>_id.png (ID sheet),
#   weaponread_<tag>.json (numbers), tiles under _frames/.
# Preview-only: nothing is saved to the .blend; the floor / ID objects live only in this session.
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402
import numpy as np  # noqa: E402
from mathutils import Vector  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_export, bw_log, bw_preview, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "render_weapon_read"
GROUPS = [("weapon", (1.0, 0.0, 0.0)), ("bone", (0.0, 1.0, 0.0)), ("cloth", (0.0, 0.0, 1.0)), ("iron", (1.0, 1.0, 0.0)),
          ("mantle", (1.0, 0.0, 1.0)), ("wax", (0.0, 1.0, 1.0)), ("floor", (1.0, 1.0, 1.0))]
GROUP_INDEX = {g: i for i, (g, _c) in enumerate(GROUPS)}
GROUP_COLOR = dict(GROUPS)
BEATS = [("idle_f0", "{w}_idle_loop", "start"), ("l1_windup", "{w}_light_01", "windup"), ("l1_contact", "{w}_light_01", "contact"),
         ("h_windup", "{w}_heavy", "windup"), ("h_contact", "{w}_heavy", "contact"), ("run_q", "run_loop", "quarter")]
WEAPONS = ("vigil", "maul", "glaive")
PREFIX = "BW_WR_"


def beat_frame(act, how):
    meta = bw_actions.read_clip_meta(act) or {}
    s, e = int(act.frame_start), int(act.frame_end)
    cw = meta.get("contactWindow")
    if how == "start":
        return s
    if how == "quarter":
        return s + (e - s) // 4
    if how == "contact":
        return int(cw[0]) if cw else s + (e - s) // 2
    if how == "windup":
        w = meta.get("windupTick")
        if w is not None:
            return int(w)
        return max(s, (int(cw[0]) if cw else s + (e - s) // 2) - 4)
    raise ValueError(how)


def ensure_floor(y_lin):
    ob = bpy.data.objects.get(PREFIX + "Floor")
    if ob is None:
        me = bpy.data.meshes.new(PREFIX + "Floor")
        me.from_pydata([(-12, -12, 0), (12, -12, 0), (12, 12, 0), (-12, 12, 0)], [], [(0, 1, 2, 3)])
        ob = bpy.data.objects.new(PREFIX + "Floor", me)
        bpy.context.scene.collection.objects.link(ob)
        mat = bpy.data.materials.new(PREFIX + "FloorMat")
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = (y_lin, y_lin, y_lin, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.9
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


def family_of_material(mat_name):
    """m_<subject>_<family> -> group name (None when the family is not a probed group)."""
    fam = mat_name.split("_")[-1] if mat_name else ""
    return fam if fam in GROUP_INDEX else None


def make_id_copy(ob, weapon):
    """Copy `ob` with every face assigned an ID material by surface group. weapon=True: all faces are the weapon group;
    otherwise by the source material family, except faces whose vertices all sit in Mantle_* vertex groups (mantle)."""
    cp = ob.copy()
    cp.data = ob.data.copy()
    cp.name = PREFIX + "ID_" + ob.name
    bpy.context.scene.collection.objects.link(cp)
    me = cp.data
    src_names = [m.name if m is not None else "" for m in me.materials]
    # materials.clear() resets every polygon's material_index to 0, so snapshot the assignment first
    # (without this every body face fell through to the "iron" fallback, 2026-09-06).
    src_index = [p.material_index for p in me.polygons]
    me.materials.clear()
    for g, _c in GROUPS:
        me.materials.append(id_material(g))
    if weapon:
        for p in me.polygons:
            p.material_index = GROUP_INDEX["weapon"]
        return cp
    mantle_gi = {vg.index for vg in ob.vertex_groups if vg.name.startswith("Mantle_")}
    v_mantle = [any(g.group in mantle_gi for g in v.groups) for v in me.vertices]
    for pi, p in enumerate(me.polygons):
        if mantle_gi and all(v_mantle[i] for i in p.vertices):
            p.material_index = GROUP_INDEX["mantle"]
            continue
        si = src_index[pi]
        fam = family_of_material(src_names[si] if si < len(src_names) else "")
        p.material_index = GROUP_INDEX[fam] if fam else GROUP_INDEX["iron"]
    return cp


def classify(arr):
    """uint8 HxWx4 ID render -> int map (group index or -1). Strict thresholds drop anti-aliased edge pixels."""
    rgb = arr[:, :, :3].astype(np.int16)
    hi = rgb > 200
    lo = rgb < 55
    out = np.full(arr.shape[:2], -1, dtype=np.int16)
    for i, (_g, c) in enumerate(GROUPS):
        m = np.ones(arr.shape[:2], dtype=bool)
        for ch in range(3):
            m &= hi[:, :, ch] if c[ch] > 0.5 else lo[:, :, ch]
        out[m] = i
    return out


def srgb8_to_lin(a):
    x = a.astype(np.float32) / 255.0
    return np.where(x <= 0.04045, x / 12.92, ((x + 0.055) / 1.055) ** 2.4)


def luminance_map(arr):
    lin = srgb8_to_lin(arr[:, :, :3])
    return 0.2126 * lin[:, :, 0] + 0.7152 * lin[:, :, 1] + 0.0722 * lin[:, :, 2]


def probe(beauty_path, id_path, px_per_m):
    beauty = bw_preview.load_rgba8(beauty_path)[2]
    ids = classify(bw_preview.load_rgba8(id_path)[2])
    lum = luminance_map(beauty)
    out = {}
    for gi, (g, _c) in enumerate(GROUPS):
        m = ids == gi
        n = int(m.sum())
        if n == 0:
            out[g] = {"px": 0}
            continue
        ys, xs = np.nonzero(m)
        vals = lum[m]
        out[g] = {"px": n, "meanY": round(float(vals.mean()), 4), "medianY": round(float(np.median(vals)), 4),
                  "p10Y": round(float(np.percentile(vals, 10)), 4), "p90Y": round(float(np.percentile(vals, 90)), 4),
                  "extentM": [round((xs.max() - xs.min() + 1) / px_per_m, 3), round((ys.max() - ys.min() + 1) / px_per_m, 3)],
                  "areaM2": round(n / (px_per_m * px_per_m), 4)}
    return out


def ratio(a, b):
    if not a or not b or "meanY" not in a or "meanY" not in b or b["meanY"] <= 1e-6:
        return None
    return round(a["meanY"] / b["meanY"], 2)


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "gameplay-angle weapon/mantle read sheet + value probe")
    p.add_argument("--out", required=True)
    p.add_argument("--weapons-dir", dest="weapons_dir", required=True)
    p.add_argument("--tag", default="after")
    p.add_argument("--size", type=int, default=512)
    p.add_argument("--field", type=float, default=4.0, help="metres across the tile at the character (px/m = size/field)")
    p.add_argument("--yaw", type=float, default=45.0)
    p.add_argument("--pitch", type=float, default=52.0)
    p.add_argument("--fov", type=float, default=28.0)
    p.add_argument("--floor-y", dest="floor_y", type=float, default=0.12, help="preview floor linear luminance (D-016 dark floor)")
    a = bw_args.parse(p)
    source = bpy.data.filepath
    if not source:
        raise bw_args.UsageError("no .blend loaded: pass the source file before --python")
    subject = bw_validate.resolve_subject(source)
    arm = bw_export.find_subject_armature(subject)
    if arm is None:
        raise bw_log.PipelineFailure("armature %r not found" % subject)
    log.asset_banner("weaponread", subject, arm.get("pfs_version"), source)
    out = os.path.abspath(a.out)
    frames_dir = os.path.join(out, "_frames")
    os.makedirs(frames_dir, exist_ok=True)
    attached = bw_preview.attach_weapons(arm, os.path.abspath(a.weapons_dir), log=log)
    if len(attached) != 3:
        raise bw_log.PipelineFailure("expected 3 attached weapons, got %s" % sorted(attached))
    body_objs = [o for o in bw_export.export_objects(arm) if o.type == "MESH" and not o.name.startswith(bw_preview.ATTACH_PREFIX)]
    floor = ensure_floor(a.floor_y)
    scn = bw_preview.setup_scene(a.size)
    cam = bw_preview.ensure_camera()
    bg = scn.world.node_tree.nodes.get("Background")
    px_per_m = a.size / a.field
    radius = a.field / 2.0
    results = {"schema": "bellwrought.weaponread/1", "tag": a.tag, "source": source,
               "camera": {"yaw": a.yaw, "pitch": a.pitch, "fov": a.fov}, "pxPerMetre": round(px_per_m, 2), "floorY": a.floor_y, "tiles": []}
    beauty_tiles, id_tiles = [], []
    for w in WEAPONS:
        bw_preview.show_weapon(attached, w)
        wob = attached[w]
        for beat, clip_fmt, how in BEATS:
            clip = "%s_%s" % (subject, clip_fmt.format(w=w))
            act = bpy.data.actions.get(clip)
            if act is None:
                raise bw_log.PipelineFailure("clip %s not found" % clip)
            f = beat_frame(act, how)
            bw_preview.apply_pose(arm, act, f)
            center = bw_preview.frame_bounds(body_objs + [wob])[0]
            center = Vector((center.x, center.y, 0.95))   # fixed height: comparable tiles, floor in frame
            bw_preview.ensure_lights(center, 1.2)
            bw_preview.place_camera(cam, center, radius, a.yaw, a.pitch, a.fov, margin=1.0)
            stem = "cap_%s_wr_%s_%s_%s" % (subject, a.tag, w, beat)
            floor.hide_render = False
            if bg is not None:
                bg.inputs[1].default_value = 1.0
            beauty = bw_preview.render_still(os.path.join(frames_dir, stem + ".png"))
            # ID pass: temp copies with flat emission per group, originals hidden, black world
            copies = [make_id_copy(o, False) for o in body_objs] + [make_id_copy(wob, True)]
            floor_id = make_id_copy(floor, False)
            for pg in floor_id.data.polygons:
                pg.material_index = GROUP_INDEX["floor"]
            for o in body_objs + [wob, floor]:
                o.hide_render = True
            if bg is not None:
                bg.inputs[1].default_value = 0.0
            idp = bw_preview.render_still(os.path.join(frames_dir, stem + "_id.png"))
            for o in copies + [floor_id]:
                me = o.data
                bpy.data.objects.remove(o)
                bpy.data.meshes.remove(me)
            for o in body_objs + [floor]:
                o.hide_render = False
            wob.hide_render = False
            if bg is not None:
                bg.inputs[1].default_value = 1.0
            st = probe(beauty, idp, px_per_m)
            row = {"weapon": w, "beat": beat, "clip": clip, "frame": f, "groups": st,
                   "ratios": {"weapon/bone": ratio(st["weapon"], st["bone"]), "weapon/cloth": ratio(st["weapon"], st["cloth"]),
                              "weapon/iron": ratio(st["weapon"], st["iron"]), "weapon/floor": ratio(st["weapon"], st["floor"]),
                              "mantle/bone": ratio(st["mantle"], st["bone"]), "mantle/cloth": ratio(st["mantle"], st["cloth"]),
                              "mantle/floor": ratio(st["mantle"], st["floor"])}}
            results["tiles"].append(row)
            beauty_tiles.append(beauty)
            id_tiles.append(idp)
            log.info("%-6s %-10s %s f%-3d | weapon Y=%s px=%s ext=%s | bone %s cloth %s iron %s mantle %s floor %s | w/bone %s w/cloth %s w/iron %s w/floor %s m/bone %s m/floor %s" % (
                w, beat, clip, f, st["weapon"].get("meanY"), st["weapon"].get("px"), st["weapon"].get("extentM"),
                st["bone"].get("meanY"), st["cloth"].get("meanY"), st["iron"].get("meanY"), st["mantle"].get("meanY"), st["floor"].get("meanY"),
                row["ratios"]["weapon/bone"], row["ratios"]["weapon/cloth"], row["ratios"]["weapon/iron"], row["ratios"]["weapon/floor"],
                row["ratios"]["mantle/bone"], row["ratios"]["mantle/floor"]))
    sheet = bw_preview.contact_sheet(beauty_tiles, os.path.join(out, "cap_%s_weaponread_%s.png" % (subject, a.tag)), len(BEATS))
    sheet_id = bw_preview.contact_sheet(id_tiles, os.path.join(out, "cap_%s_weaponread_%s_id.png" % (subject, a.tag)), len(BEATS))
    jpath = os.path.join(out, "weaponread_%s.json" % a.tag)
    bw_log.write_json(jpath, results)
    for q in (sheet, sheet_id, jpath):
        log.output(q)
    bw_actions.reset_pose(arm)
    return 0


bw_log.run(SCRIPT, main)
