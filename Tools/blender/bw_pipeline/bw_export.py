"""bw_export - FBX/glTF export recipes, .export.json sidecar, Docs/ASSET_MANIFEST.json entry.

FBX recipe is EXACTLY SHARED_CONTRACTS s13 / A2 sC (Unity 6 native import path):
  axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_UNITS', apply_unit_scale=True,
  bake_space_transform=True, add_leaf_bones=False, use_tspace=True, mesh_smooth_type='FACE',
  use_armature_deform_only=True (sockets are deform bones), bake_anim_use_all_actions=True,
  bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, use_custom_props=True.
glTF recipe is the PIPELINE-3D s4.1 preset (optional --format glb path, shared-pack promotion).

FBX bytes are non-deterministic (A2 B.4: CreationTime in the header) -> the sidecar records the
SOURCE .blend sha256 and validators gate on that, never on the export hash.
"""

import hashlib
import json
import os

import bpy

from . import bw_actions, bw_log, bw_rig

LICENSE = "LicenseRef-PFS-Proprietary"
FORMATS = ("fbx", "glb")

FBX_SETTINGS = dict(
    use_selection=True,
    global_scale=1.0,
    apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z",
    axis_up="Y",
    apply_unit_scale=True,
    bake_space_transform=True,
    object_types={"ARMATURE", "MESH", "EMPTY"},
    use_mesh_modifiers=True,
    mesh_smooth_type="FACE",
    use_tspace=True,
    add_leaf_bones=False,
    use_armature_deform_only=True,
    bake_anim=True,
    bake_anim_use_all_bones=True,
    bake_anim_use_all_actions=True,
    bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True,
    bake_anim_step=1.0,
    bake_anim_simplify_factor=0.0,
    use_custom_props=True,
    path_mode="AUTO",
    embed_textures=False,
)

GLTF_SETTINGS = dict(
    export_format="GLB",
    use_selection=True,
    export_extras=True,
    export_cameras=False,
    export_lights=False,
    export_yup=True,
    export_apply=True,
    export_texcoords=True,
    export_normals=True,
    export_tangents=True,
    export_vertex_color="MATERIAL",
    use_mesh_edges=False,
    use_mesh_vertices=False,
    export_materials="EXPORT",
    export_image_format="AUTO",
    export_morph=True,
    export_def_bones=True,
    export_armature_object_remove=False,
    export_skins=True,
    export_animations=True,
    export_animation_mode="ACTIONS",
    export_frame_step=1,
    export_force_sampling=True,
    export_optimize_animation_size=True,
    export_anim_slide_to_zero=False,
    export_draco_mesh_compression_enable=False,
)


# ---- hashing / versions ------------------------------------------------------------------------

def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def _jsonable(settings):
    out = {}
    for k, v in settings.items():
        out[k] = sorted(v) if isinstance(v, (set, frozenset)) else v
    return out


def settings_hash(settings):
    return hashlib.sha256(json.dumps(_jsonable(settings), sort_keys=True).encode("utf-8")).hexdigest()


def exporter_versions():
    """{'io_scene_fbx': '5.15.0', 'io_scene_gltf2': '5.2.39'} from the bundled add-ons."""
    out = {}
    try:
        import addon_utils

        for mod in addon_utils.modules(refresh=False):
            n = getattr(mod, "__name__", "")
            if n in ("io_scene_fbx", "io_scene_gltf2"):
                v = getattr(mod, "bl_info", {}).get("version")
                out[n] = ".".join(str(x) for x in v) if v else "unknown"
    except Exception:  # noqa: BLE001 - version discovery must never break an export
        pass
    import sys

    for n in ("io_scene_fbx", "io_scene_gltf2"):
        if n not in out and n in sys.modules:
            v = getattr(sys.modules[n], "bl_info", {}).get("version")
            out[n] = ".".join(str(x) for x in v) if v else "unknown"
    return out


def exporter_label(fmt):
    vers = exporter_versions()
    if fmt == "fbx":
        return "io_scene_fbx %s" % vers.get("io_scene_fbx", "unknown")
    return "io_scene_gltf2 %s" % vers.get("io_scene_gltf2", "unknown")


# ---- subject / paths -----------------------------------------------------------------------------

def subject_from_blend(path):
    base = os.path.splitext(os.path.basename(path))[0]
    return base[len("bellwrought_"):] if base.startswith("bellwrought_") else base


def find_subject_armature(subject):
    ob = bpy.data.objects.get(subject)
    if ob is not None and ob.type == "ARMATURE":
        return ob
    return None


def all_armatures():
    return [o for o in bpy.data.objects if o.type == "ARMATURE"]


def export_objects(arm=None):
    """Objects that travel in the export: the armature, its skinned meshes and bone-parented
    empties; for a static asset every render-visible mesh. Hidden-render objects are excluded
    (validate_scene fails them separately)."""
    if arm is not None:
        objs = [arm] + bw_rig.skinned_meshes(arm)
        objs += [o for o in bpy.data.objects if o.type == "EMPTY" and o.parent == arm]
    else:
        objs = [o for o in bpy.data.objects if o.type == "MESH"]
    return [o for o in objs if not o.hide_render]


def export_basename(subject, arm):
    return ("sk_%s" if arm is not None else "sm_%s") % subject


# Source-folder category (what rebuild_art.ps1 discovers under Q:\...\source\<category>\) -> export
# subfolder under Assets\Bellwrought\Art\Generated (SHARED_CONTRACTS s15: Player | Weapons | Bosses ...).
# B4 addition 2026-09-05: the wrapper passes the lowercase source folder name and the exporter owns the
# casing (B1 report). Unknown categories are capitalised.
CATEGORY_MAP = {
    "characters": "Player",
    "player": "Player",
    "weapons": "Weapons",
    "bosses": "Bosses",
    "hub": "Hub",
    "arenas": "Arenas",
}


def export_category(category):
    c = str(category)
    return CATEGORY_MAP.get(c.lower(), c[:1].upper() + c[1:])


def export_dir(out_root, category, subject):
    return os.path.join(out_root, export_category(category), subject)


# ---- textures next to the export (B4 addition) ---------------------------------------------------

def export_images(objs):
    """Images referenced by TEX_IMAGE nodes of the materials on the export meshes (ordered, unique)."""
    seen = []
    for ob in objs:
        if ob.type != "MESH":
            continue
        for slot in ob.material_slots:
            m = slot.material
            if m is None or not m.use_nodes or m.node_tree is None:
                continue
            for node in m.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image is not None and node.image not in seen:
                    seen.append(node.image)
    return seen


def write_textures(objs, out_dir):
    """Save every export image as <out_dir>/<image.name>.png (8-bit RGBA PNG, raw pixels - no view
    transform) and point the image datablock at that file so the FBX/glTF reference it relatively.
    The .blend is never saved by the exporter, so packed sources stay packed on Q:. Returns paths."""
    written = []
    for img in export_images(objs):
        name = img.name
        if name.lower().endswith(".png"):
            name = name[:-4]
        path = os.path.join(out_dir, name + ".png")
        os.makedirs(out_dir, exist_ok=True)
        prev_fmt = img.file_format
        img.file_format = "PNG"
        if os.path.isfile(path):
            os.remove(path)
        img.save(filepath=path)
        img.filepath_raw = path   # raw: no reload attempt on a packed image; the FBX writer reads this path
        img.file_format = prev_fmt if prev_fmt else "PNG"
        if not os.path.isfile(path) or os.path.getsize(path) == 0:
            raise bw_log.PipelineFailure("texture not written: %s" % path)
        written.append(path)
    return written


# ---- root-motion stripping (SHARED_CONTRACTS s13: the exporter zeroes Root XZ before export) -----

def strip_root_motion(arm, actions, root_bone=bw_rig.ROOT_BONE):
    """Per action, according to bw_meta.rootMotionPolicy:
       none  -> untouched; xz -> Root planar location (Blender X, Y) flattened to the rest value;
       xz_y  -> Root X, Y, Z; full -> Root location and rotation.
    Displacement is applied by the Unity motor from the authored MovementCurve (A3 s3.5); the sampled
    curve was already stored in bw_meta.movementCurve by the generator. Mutates the in-session actions
    only (the exporter never saves the .blend). Returns {action: policy} for the sidecar."""
    out = {}
    prefix = 'pose.bones["%s"].' % root_bone
    # Pose-bone `location` is in the bone's LOCAL frame. The Root bone points +Z (spec s25.4), so its
    # local Y is world-up; which local index is "vertical" is read from the rest matrix (column i =
    # world direction of local axis i), never assumed.
    rest = arm.data.bones[root_bone].matrix_local.to_3x3()
    vertical_index = {i for i in range(3) if abs(rest.col[i].z) > 0.7}
    planar_index = {0, 1, 2} - vertical_index
    for act in actions:
        meta = bw_actions.read_clip_meta(act) or {}
        policy = meta.get("rootMotionPolicy", "none")
        out[act.name] = policy
        if policy == "none":
            continue
        for fc in bw_actions.iter_fcurves(act):
            if not fc.data_path.startswith(prefix):
                continue
            path = fc.data_path[len(prefix):]
            strip = False
            if path == "location":
                strip = (policy in ("xz", "xz_y", "full") and fc.array_index in planar_index) or \
                        (policy in ("xz_y", "full") and fc.array_index in vertical_index)
            elif path in ("rotation_euler", "rotation_quaternion") and policy == "full":
                strip = True
            if not strip:
                continue
            rest = 1.0 if (path == "rotation_quaternion" and fc.array_index == 0) else 0.0
            for kp in fc.keyframe_points:
                kp.co[1] = rest
                kp.handle_left[1] = rest
                kp.handle_right[1] = rest
            fc.update()
    return out


# ---- clips.json (B2 cross-check file; B4 addition) ---------------------------------------------

CLIPS_JSON_PROP = "bw_clips_json"   # armature custom prop: file name written next to the category folder


def clip_entry(act, subject, meta):
    """One clips.json row from an Action's bw_meta. `ticks` = frame_end - frame_start (duration in
    60 Hz ticks; frame f == tick f, the pose at frame `ticks` is the clip's last pose, so the Unity
    clip length x 60 == ticks). contactTick = first active tick or null."""
    fr = meta.get("frameRange") or [int(act.frame_start), int(act.frame_end)]
    cw = meta.get("contactWindow")
    entry = {
        "name": act.name,
        "ticks": int(fr[1]) - int(fr[0]),
        "weapon": meta.get("weapon"),
        "loop": bool(bw_actions.is_loop_action(act)),
        "contactTick": int(cw[0]) if cw else None,
        "contactEndTick": int(cw[1]) if cw else None,
        "attackId": meta.get("attackId"),
        "rootMotionPolicy": meta.get("rootMotionPolicy", "none"),
    }
    combo = meta.get("comboWindow")
    if combo:
        entry["comboWindow"] = [int(combo[0]), int(combo[1])]
    iframes = meta.get("iFrames")
    if iframes:
        entry["iFrames"] = [int(iframes[0]), int(iframes[1])]
    if meta.get("aliasOf"):
        entry["aliasOf"] = str(meta["aliasOf"])
    return entry


def write_clips_json(path, subject, arm, entries, extra=None):
    """Deterministic (sorted keys, no timestamps) so re-running the build is byte-identical."""
    payload = {
        "schema": "bellwrought.clips/1",
        "subject": subject,
        "fps": 60,
        "tickRule": "ticks = frameEnd - frameStart; frame f is tick f; contactTick/contactEndTick are inclusive active-window bounds",
        "clips": sorted(entries, key=lambda e: e["name"]),
    }
    if extra:
        payload.update(extra)
    d = os.path.dirname(os.path.abspath(path))
    os.makedirs(d, exist_ok=True)
    text = json.dumps(payload, indent=1, sort_keys=True) + "\n"
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    return path


# ---- export --------------------------------------------------------------------------------------

def _select_only(objs, active):
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for o in bpy.data.objects:
        o.hide_set(False)
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active


def prepare_rest_pose(arm):
    """Rest pose at export (PIPELINE-3D rule 4): clear pose transforms, frame 1."""
    bpy.context.scene.frame_set(1)
    bw_actions.reset_pose(arm)


def export_fbx(objs, active, filepath):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    _select_only(objs, active)
    res = bpy.ops.export_scene.fbx(filepath=filepath, **FBX_SETTINGS)
    if "FINISHED" not in res or not os.path.isfile(filepath) or os.path.getsize(filepath) == 0:
        raise bw_log.PipelineFailure("FBX export failed: %s -> %s" % (res, filepath))
    return filepath


def export_glb(objs, active, filepath):
    os.makedirs(os.path.dirname(filepath), exist_ok=True)
    _select_only(objs, active)
    res = bpy.ops.export_scene.gltf(filepath=filepath, **GLTF_SETTINGS)
    if "FINISHED" not in res or not os.path.isfile(filepath) or os.path.getsize(filepath) == 0:
        raise bw_log.PipelineFailure("glTF export failed: %s -> %s" % (res, filepath))
    return filepath


def export_asset(fmt, objs, active, filepath):
    if fmt == "fbx":
        return export_fbx(objs, active, filepath), FBX_SETTINGS
    if fmt == "glb":
        return export_glb(objs, active, filepath), GLTF_SETTINGS
    raise bw_log.PipelineFailure("unknown format %r" % fmt)


# ---- sidecar / manifest --------------------------------------------------------------------------

def sidecar_path(export_path):
    return export_path + ".export.json"


def build_sidecar(export_path, source, source_sha, fmt, settings, subject, category, version, arm, clips_meta,
                  previews=None, library_id=None):
    # `bones` = what the export carries (deform bones only: use_armature_deform_only / export_def_bones drop the
    # rest), so validate_exports --reimport compares like with like; helpers are listed separately for the record.
    bones = sorted(bw_rig.deform_bone_names(arm.data)) if arm is not None else []
    helper_bones = sorted(set(bw_rig.bone_names(arm.data)) - set(bones)) if arm is not None else []
    sockets = bw_rig.socket_names_present(arm.data) if arm is not None else []
    socket_rest = {}
    if arm is not None:
        for s in sockets:
            b = arm.data.bones[s]
            socket_rest[s] = {"head": [round(v, 5) for v in b.head_local], "tail": [round(v, 5) for v in b.tail_local]}
    chain = None
    if arm is not None and arm.get("bw_chain"):
        try:
            chain = json.loads(str(arm.get("bw_chain")))
        except ValueError:
            chain = str(arm.get("bw_chain"))
    return {
        "rigType": bw_rig.rig_type_of(arm) if arm is not None else None,
        "socketRest": socket_rest,
        "weaponChain": chain,
        "source": os.path.abspath(source),
        "sourceSha256": source_sha,
        "dccVersion": bpy.app.version_string,
        "exporter": exporter_label(fmt),
        "exportedUtc": bw_log.utc_now_iso(),
        "settingsHash": settings_hash(settings),
        "format": fmt,
        "export": os.path.abspath(export_path),
        "subject": subject,
        "category": category,
        "libraryId": library_id,
        "version": version,
        "armature": arm.name if arm is not None else None,
        "bones": bones,
        "helperBones": helper_bones,
        "sockets": sockets,
        "actions": [c["clip"] for c in clips_meta],
        "previews": list(previews or []),
    }


def write_sidecar(export_path, sidecar):
    p = sidecar_path(export_path)
    bw_log.write_json(p, sidecar)
    return p


def runtime_path(repo_root, export_path):
    """Repo-relative forward-slash path if export_path is inside repo_root, else absolute."""
    try:
        rel = os.path.relpath(os.path.abspath(export_path), os.path.abspath(repo_root))
        if not rel.startswith(".."):
            return rel.replace("\\", "/")
    except ValueError:
        pass
    return os.path.abspath(export_path).replace("\\", "/")


def manifest_entry(asset_id, kind, source, runtime, sidecar, clips_meta, version, category, subject):
    return {
        "id": asset_id,
        "kind": kind,
        "category": category,
        "subject": subject,
        "source": os.path.abspath(source),
        "method": "bpy-generated",
        "license": LICENSE,
        "runtimePath": runtime,
        "validation": "generated",
        "version": version,
        "sourceSha256": sidecar["sourceSha256"],
        "exportedUtc": sidecar["exportedUtc"],
        "dccVersion": sidecar["dccVersion"],
        "exporter": sidecar["exporter"],
        "settingsHash": sidecar["settingsHash"],
        "previews": sidecar.get("previews", []),
        "clips": clips_meta,
    }


def load_manifest(path):
    if os.path.isfile(path):
        data = bw_log.read_json(path)
        if not isinstance(data, dict) or not isinstance(data.get("assets"), list):
            raise bw_log.PipelineFailure("manifest %s is not {\"assets\": [...]}" % path)
        return data
    return {"assets": []}


def update_manifest(path, entry):
    """Insert or replace the entry with the same id; keep the list sorted by id. Idempotent."""
    data = load_manifest(path)
    assets = [a for a in data["assets"] if a.get("id") != entry["id"]]
    assets.append(entry)
    data["assets"] = sorted(assets, key=lambda a: a.get("id", ""))
    bw_log.write_json(path, data)
    return path


def default_asset_id(arm, category, subject):
    lib = arm.get("library_id") if arm is not None else None
    if lib:
        return str(lib)
    return "bellwrought.%s.%s" % (category.lower(), subject)


# ---- re-import check (fresh session) -------------------------------------------------------------

def reimport(export_path):
    """Import an FBX/GLB into the current (empty) session. Returns
    {"bones": [...], "actions": [...], "objects": [...], "customProps": {...}}."""
    ext = os.path.splitext(export_path)[1].lower()
    before_obj = set(o.name for o in bpy.data.objects)
    before_act = set(a.name for a in bpy.data.actions)
    if ext == ".fbx":
        res = bpy.ops.import_scene.fbx(filepath=export_path, use_custom_props=True, use_anim=True,
                                       automatic_bone_orientation=False)
    elif ext in (".glb", ".gltf"):
        res = bpy.ops.import_scene.gltf(filepath=export_path)
    else:
        raise bw_log.PipelineFailure("cannot re-import %s" % export_path)
    if "FINISHED" not in res:
        raise bw_log.PipelineFailure("re-import of %s returned %s" % (export_path, res))
    new_objs = [o for o in bpy.data.objects if o.name not in before_obj]
    bones = []
    props = {}
    for o in new_objs:
        if o.type == "ARMATURE":
            bones += [b.name for b in o.data.bones]
            for k in o.keys():
                if not k.startswith("_"):
                    props[k] = o[k]
    actions = [a.name for a in bpy.data.actions if a.name not in before_act]
    return {"bones": bones, "actions": actions, "objects": [(o.name, o.type) for o in new_objs], "customProps": props}
