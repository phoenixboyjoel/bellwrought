"""bw_validate - spec s25.9 checks. Every failure carries one of the exact codes in CODES.

s25.9 "Fail on" list -> code (exact text the report JSON and the log carry):
  missing expected object | missing bone/socket | missing action | duplicate root |
  zero-weight vertices | nonfinite bounds | extreme scale | missing texture |
  unexpected material count | negative scale | no preview | export older than source
plus the s13 stale rule: source hash mismatch, and pipeline-contract codes:
  unit settings | scene fps | transforms not applied | hidden render object |
  backface culling off | missing custom property | socket not deform | socket has weights |
  action name | action slot | action frame range | action has no keys | keys outside frame range |
  missing clip metadata | clip metadata mismatch | missing export | sidecar schema |
  export missing bone | export missing action

Usage pattern:
    rep = Report("validate_rigs", source, subject)
    checks.rig(rep, arm)            # adds failures / warnings / checks
    rep.finish(report_path, log)    # writes JSON; raises ValidationFailure when failures exist
"""

import math
import os
import re

import bpy

from . import bw_actions, bw_export, bw_log, bw_rig

CODES = [
    "missing expected object", "missing bone/socket", "missing action", "duplicate root",
    "zero-weight vertices", "nonfinite bounds", "extreme scale", "missing texture",
    "unexpected material count", "negative scale", "no preview", "export older than source",
    "source hash mismatch",
    "unit settings", "scene fps", "transforms not applied", "hidden render object",
    "backface culling off", "missing custom property", "socket not deform", "socket has weights",
    "action name", "action slot", "action frame range", "action has no keys", "keys outside frame range",
    "missing clip metadata", "clip metadata mismatch", "missing export", "sidecar schema",
    "export missing bone", "export missing action",
]

SCENE_FPS = 60
SCALE_MIN, SCALE_MAX = 0.01, 100.0        # object scale factors considered sane
DIM_MIN, DIM_MAX = 0.01, 50.0             # world-space bounding-box extent in metres
ZERO_WEIGHT_EPS = 1e-6
BONE_NAME_RE = re.compile(r"^([A-Z][A-Za-z0-9]*(_[A-Z0-9][A-Za-z0-9]*)*|wpn_[a-z]+)$")
REQUIRED_ROOT_PROPS = ("library_id", "pfs_forward")
SIDECAR_KEYS = ("source", "sourceSha256", "dccVersion", "exporter", "exportedUtc", "settingsHash")


class Report:
    def __init__(self, script, source=None, subject=None):
        self.script = script
        self.source = source
        self.subject = subject
        self.failures = []
        self.warnings = []
        self.checks = []
        self.summary = {}

    def fail(self, code, message, obj=None):
        if code not in CODES:
            raise ValueError("unknown failure code %r" % code)
        self.failures.append({"code": code, "message": message, "object": obj})

    def warn(self, message, obj=None):
        self.warnings.append({"message": message, "object": obj})

    def check(self, name, ok, detail=None):
        self.checks.append({"name": name, "ok": bool(ok), "detail": detail})

    @property
    def ok(self):
        return not self.failures

    def failure_texts(self):
        return ["%s: %s" % (f["code"], f["message"]) for f in self.failures]

    def to_dict(self):
        return {
            "ok": self.ok, "script": self.script, "source": self.source, "subject": self.subject,
            "blender": bpy.app.version_string, "generatedUtc": bw_log.utc_now_iso(),
            "failures": self.failures, "warnings": self.warnings, "checks": self.checks, "summary": self.summary,
        }

    def finish(self, report_path, log):
        """Write the JSON report, log each failure, raise ValidationFailure if any."""
        if report_path:
            bw_log.write_json(report_path, self.to_dict())
            log.output(report_path)
        for w in self.warnings:
            log.warn(w["message"])
        for t in self.failure_texts():
            log.error(t)
        log.info("checks=%d failures=%d warnings=%d" % (len(self.checks), len(self.failures), len(self.warnings)))
        if self.failures:
            raise bw_log.ValidationFailure("%s failed" % self.script, self.failure_texts())


# ---- helpers ----------------------------------------------------------------------------------

def world_bounds(objs):
    """(min, max) of world-space bound_box corners of evaluated objects; None if none."""
    from mathutils import Vector

    dg = bpy.context.evaluated_depsgraph_get()
    lo = [math.inf] * 3
    hi = [-math.inf] * 3
    found = False
    for ob in objs:
        ev = ob.evaluated_get(dg)
        for c in ev.bound_box:
            p = ev.matrix_world @ Vector(c)
            for i in range(3):
                lo[i] = min(lo[i], p[i])
                hi[i] = max(hi[i], p[i])
            found = True
    return (lo, hi) if found else None


def _finite(vals):
    return all(math.isfinite(v) for v in vals)


def resolve_subject(source_path=None):
    """Subject from the loaded .blend filename (bellwrought_<subject>.blend -> <subject>)."""
    src = source_path or bpy.data.filepath
    return bw_export.subject_from_blend(src) if src else None


def pick_armature(rep, subject):
    """The subject armature or None (static asset). Records the 'missing expected object'
    failure when armatures exist but none is named <subject>."""
    arms = bw_export.all_armatures()
    if not arms:
        rep.check("armature present", True, "none: treated as static asset")
        return None
    arm = bw_export.find_subject_armature(subject) if subject else None
    if arm is None:
        rep.fail("missing expected object", "armature named %r not found (armatures: %s)"
                 % (subject, ", ".join(a.name for a in arms)))
        return arms[0]
    rep.check("armature present", True, arm.name)
    return arm


# ---- scene ----------------------------------------------------------------------------------

def scene(rep, subject, arm):
    scn = bpy.context.scene
    us = scn.unit_settings
    ok_units = us.system == "METRIC" and abs(us.scale_length - 1.0) < 1e-9
    rep.check("units metric 1.0", ok_units, "%s %.4f" % (us.system, us.scale_length))
    if not ok_units:
        rep.fail("unit settings", "scene units must be METRIC with scale_length 1.0 (got %s %.4f)" % (us.system, us.scale_length))
    fps = scn.render.fps / scn.render.fps_base
    rep.check("scene fps 60", abs(fps - SCENE_FPS) < 1e-6, fps)
    if abs(fps - SCENE_FPS) > 1e-6:
        rep.fail("scene fps", "scene fps must be %d (got %g)" % (SCENE_FPS, fps))

    arms = bw_export.all_armatures()
    if len(arms) > 1:
        rep.fail("duplicate root", "more than one armature object: %s" % ", ".join(a.name for a in arms))
    export_set = bw_export.export_objects(arm)
    meshes = [o for o in export_set if o.type == "MESH"]
    if arm is not None:
        skinned = bw_rig.skinned_meshes(arm)
        rep.check("skinned mesh present", bool(skinned), [m.name for m in skinned])
        if not skinned:
            rep.fail("missing expected object", "no mesh is skinned to armature %r" % arm.name)
        if arm.data.name != arm.name + "_rig":
            rep.warn("armature data should be named %r (got %r)" % (arm.name + "_rig", arm.data.name), arm.name)
        for prop in REQUIRED_ROOT_PROPS:
            if arm.get(prop) is None:
                rep.fail("missing custom property", "armature %r lacks custom property %r" % (arm.name, prop), arm.name)
        if arm.get("pfs_forward") not in (None, "-Y"):
            rep.fail("missing custom property", "pfs_forward must be \"-Y\" (got %r)" % arm.get("pfs_forward"), arm.name)
        hidden = [o for o in bw_rig.skinned_meshes(arm) if o.hide_render]
        for o in hidden:
            rep.fail("hidden render object", "%r is hide_render but is part of the export set" % o.name, o.name)
    elif not meshes:
        rep.fail("missing expected object", "no mesh objects in the scene")

    for ob in export_set:
        sc = ob.matrix_world.to_scale()
        if any(s < 0 for s in ob.scale) or ob.matrix_world.determinant() < 0:
            rep.fail("negative scale", "%r has negative scale %s" % (ob.name, tuple(round(s, 4) for s in ob.scale)), ob.name)
        if any(not (SCALE_MIN <= abs(s) <= SCALE_MAX) for s in sc):
            rep.fail("extreme scale", "%r world scale %s outside [%g, %g]" % (ob.name, tuple(round(s, 4) for s in sc), SCALE_MIN, SCALE_MAX), ob.name)
        if ob.type == "MESH":
            applied = (ob.location.length < 1e-6 and all(abs(r) < 1e-6 for r in ob.rotation_euler)
                       and all(abs(s - 1.0) < 1e-6 for s in ob.scale))
            if not applied:
                rep.fail("transforms not applied", "%r has unapplied transforms loc=%s rot=%s scale=%s"
                         % (ob.name, tuple(round(v, 4) for v in ob.location), tuple(round(v, 4) for v in ob.rotation_euler),
                            tuple(round(v, 4) for v in ob.scale)), ob.name)
            if not any(m.type == "TRIANGULATE" for m in ob.modifiers):
                rep.warn("%r has no Triangulate modifier (PIPELINE-3D rule 3)" % ob.name, ob.name)
    b = world_bounds([o for o in export_set if o.type == "MESH"])
    if b is None:
        if meshes:
            rep.fail("nonfinite bounds", "could not evaluate bounds")
    else:
        lo, hi = b
        if not (_finite(lo) and _finite(hi)):
            rep.fail("nonfinite bounds", "bounds min=%s max=%s" % (lo, hi))
        else:
            dims = [hi[i] - lo[i] for i in range(3)]
            rep.check("bounds", True, {"min": [round(v, 4) for v in lo], "max": [round(v, 4) for v in hi]})
            if max(dims) > DIM_MAX or max(dims) < DIM_MIN:
                rep.fail("extreme scale", "bounding box extent %s m outside [%g, %g]" % ([round(d, 3) for d in dims], DIM_MIN, DIM_MAX))
            rep.summary["boundsDims"] = [round(d, 4) for d in dims]
    materials(rep, meshes)
    rep.summary["exportSet"] = [o.name for o in export_set]


def materials(rep, meshes):
    for ob in meshes:
        slots = list(ob.material_slots)
        mats = [s.material for s in slots]
        expected = ob.get("bw_expected_materials")
        if not slots or any(m is None for m in mats):
            rep.fail("unexpected material count", "%r has %d material slot(s), %d empty" % (ob.name, len(slots), sum(1 for m in mats if m is None)), ob.name)
        elif expected is not None and int(expected) != len(slots):
            rep.fail("unexpected material count", "%r has %d material slot(s), expected %d (bw_expected_materials)" % (ob.name, len(slots), int(expected)), ob.name)
        else:
            rep.check("material count %s" % ob.name, True, len(slots))
        for m in mats:
            if m is None:
                continue
            if not m.use_backface_culling:
                rep.fail("backface culling off", "material %r has backface culling off (PIPELINE-3D rule 5)" % m.name, m.name)
            if not m.name.startswith("m_"):
                rep.warn("material %r should be named m_<subject>[_<part>]" % m.name, m.name)
            if m.use_nodes and m.node_tree:
                for node in m.node_tree.nodes:
                    if node.type != "TEX_IMAGE":
                        continue
                    img = node.image
                    if img is None:
                        rep.fail("missing texture", "material %r image node %r has no image" % (m.name, node.name), m.name)
                        continue
                    if img.packed_file is not None or img.source == "GENERATED":
                        continue
                    p = bpy.path.abspath(img.filepath, library=img.library)
                    if not p or not os.path.isfile(p):
                        rep.fail("missing texture", "material %r image %r file not found: %s" % (m.name, img.name, img.filepath), m.name)


# ---- rig --------------------------------------------------------------------------------------

def rig(rep, arm):
    if arm is None:
        rep.check("rig", True, "static asset, no armature")
        return
    roots = bw_rig.root_bones(arm.data)
    rep.check("single root bone", len(roots) == 1, roots)
    if len(roots) != 1:
        rep.fail("duplicate root", "armature %r has %d root bones: %s" % (arm.name, len(roots), roots), arm.name)
    if bw_rig.ROOT_BONE not in arm.data.bones:
        rep.fail("missing bone/socket", "%s" % bw_rig.ROOT_BONE, arm.name)
    else:
        rb = arm.data.bones[bw_rig.ROOT_BONE]
        if rb.head_local.length > 1e-4:
            rep.warn("Root bone head is not at the origin: %s" % tuple(round(v, 4) for v in rb.head_local), arm.name)
    rig_type = bw_rig.rig_type_of(arm)
    rep.check("rig type", True, rig_type)
    if bw_rig.requires_mantle(arm):
        mantles = bw_rig.mantle_count_of(arm)
        if mantles < 1:
            rep.fail("missing bone/socket", "%s01 (spec: Mantle_01..n, n >= 1)" % bw_rig.MANTLE_PREFIX, arm.name)
    present = set(bw_rig.bone_names(arm.data))
    expected = bw_rig.expected_bones_for(arm)
    missing = [b for b in expected if b not in present]
    for b in missing:
        rep.fail("missing bone/socket", b, arm.name)
    rep.check("expected bones", not missing, {"rigType": rig_type, "expected": len(expected), "missing": missing})
    for name in present:
        if not BONE_NAME_RE.match(name):
            rep.warn("bone %r does not follow PascalCase / _L/_R / wpn_ naming" % name, arm.name)
    skinned = bw_rig.skinned_meshes(arm)
    for s in bw_rig.ALL_SOCKETS:
        b = arm.data.bones.get(s)
        if b is None:
            continue
        if not b.use_deform:
            rep.fail("socket not deform", "%s must be a deform bone (non-deform sockets are dropped by the exporters)" % s, arm.name)
        for me in skinned:
            vg = me.vertex_groups.get(s)
            if vg is None:
                continue
            weighted = 0
            for v in me.data.vertices:
                for g in v.groups:
                    if g.group == vg.index and g.weight > ZERO_WEIGHT_EPS:
                        weighted += 1
                        break
            if weighted:
                rep.fail("socket has weights", "%s has %d weighted vertices in %r" % (s, weighted, me.name), me.name)
    deform = bw_rig.deform_bone_names(arm.data)
    for me in skinned:
        mods = [m for m in me.modifiers if m.type == "ARMATURE"]
        if not mods or all(m.object != arm for m in mods):
            rep.fail("missing expected object", "mesh %r has no Armature modifier targeting %r" % (me.name, arm.name), me.name)
        group_bone = {}
        for vg in me.vertex_groups:
            group_bone[vg.index] = vg.name
            if vg.name not in present:
                rep.warn("vertex group %r on %r has no matching bone" % (vg.name, me.name), me.name)
        zero = 0
        for v in me.data.vertices:
            w = 0.0
            for g in v.groups:
                if group_bone.get(g.group) in deform:
                    w += g.weight
            if w <= ZERO_WEIGHT_EPS:
                zero += 1
        rep.check("zero-weight vertices %s" % me.name, zero == 0, zero)
        if zero:
            rep.fail("zero-weight vertices", "%d vertex/vertices in %r have no deform weight" % (zero, me.name), me.name)
    rep.summary["bones"] = len(present)
    rep.summary["sockets"] = bw_rig.socket_names_present(arm.data)
    rep.summary["skinnedMeshes"] = [m.name for m in skinned]


# ---- actions ----------------------------------------------------------------------------------

def actions(rep, arm, subject):
    if arm is None:
        rep.check("actions", True, "static asset, no armature")
        return
    acts = bw_actions.actions_for(arm)
    rep.check("actions present", bool(acts), [a.name for a in acts])
    if not acts:
        if bw_rig.rig_type_of(arm) == bw_rig.RIG_TYPE_WEAPON:
            rep.check("actions optional", True, "weapon rig: static, no clips required")
        else:
            rep.fail("missing action", "armature %r has no action named '%s_*'" % (arm.name, arm.name), arm.name)
    required = [t.strip() for t in str(arm.get("bw_required_clips", "")).split(",") if t.strip()]
    names = {a.name for a in acts}
    for clip in required:
        cands = (bw_actions.clip_action_name(subject, clip), bw_actions.clip_action_name(subject, clip, loop=True))
        if not any(c in names for c in cands):
            rep.fail("missing action", "%s (required by bw_required_clips)" % cands[0], arm.name)
    for act in acts:
        problem = bw_actions.validate_clip_name(act.name, subject)
        if problem:
            rep.fail("action name", problem, act.name)
        if not act.use_fake_user:
            rep.warn("action %r has use_fake_user off (may be lost on save)" % act.name, act.name)
        slots = list(act.slots)
        if len(slots) != 1 or slots[0].target_id_type != "OBJECT":
            rep.fail("action slot", "%r must have exactly one OBJECT slot (has %s)" % (act.name, [(s.identifier, s.target_id_type) for s in slots]), act.name)
        if not act.use_frame_range or act.frame_end <= act.frame_start:
            rep.fail("action frame range", "%r needs use_frame_range with frame_end > frame_start (got %s..%s, manual=%s)"
                     % (act.name, act.frame_start, act.frame_end, act.use_frame_range), act.name)
        kr = bw_actions.key_frame_range(act)
        if kr is None:
            rep.fail("action has no keys", act.name, act.name)
        else:
            if kr[0] < act.frame_start - 1e-6 or kr[1] > act.frame_end + 1e-6:
                rep.fail("keys outside frame range", "%r keys span %g..%g but frame range is %d..%d"
                         % (act.name, kr[0], kr[1], act.frame_start, act.frame_end), act.name)
        meta = bw_actions.read_clip_meta(act)
        if meta is None:
            rep.fail("missing clip metadata", "%r has no bw_meta (s25.7 semantic metadata)" % act.name, act.name)
        else:
            missing = [k for k in bw_actions.META_KEYS if k not in meta]
            if missing:
                rep.fail("missing clip metadata", "%r bw_meta lacks %s" % (act.name, missing), act.name)
            fr = meta.get("frameRange")
            if fr != [int(act.frame_start), int(act.frame_end)]:
                rep.fail("clip metadata mismatch", "%r frameRange %s != action range [%d, %d]" % (act.name, fr, act.frame_start, act.frame_end), act.name)
            cw = meta.get("contactWindow")
            if cw and not (act.frame_start <= cw[0] <= cw[1] <= act.frame_end):
                rep.fail("clip metadata mismatch", "%r contactWindow %s outside action range" % (act.name, cw), act.name)
            if meta.get("rootMotionPolicy") not in bw_actions.ROOT_MOTION_POLICIES:
                rep.fail("clip metadata mismatch", "%r rootMotionPolicy %r not in %s" % (act.name, meta.get("rootMotionPolicy"), bw_actions.ROOT_MOTION_POLICIES), act.name)
            mc = meta.get("movementCurve") or []
            if mc and len(mc) != int(act.frame_end - act.frame_start) + 1:
                rep.warn("%r movementCurve has %d samples for %d frames" % (act.name, len(mc), int(act.frame_end - act.frame_start) + 1), act.name)
            if meta.get("clip") != act.name:
                rep.warn("%r bw_meta.clip is %r" % (act.name, meta.get("clip")), act.name)
        if bw_actions.is_loop_action(act) and kr is not None:
            seams = 0
            for fc in bw_actions.iter_fcurves(act):
                kps = fc.keyframe_points
                if len(kps) >= 2 and abs(kps[0].co[1] - kps[-1].co[1]) > 1e-4:
                    seams += 1
            if seams:
                rep.warn("%r is a loop but %d curve(s) end on a different value than they start" % (act.name, seams), act.name)
    rep.summary["actions"] = [a.name for a in acts]


# ---- exports (no .blend loaded) ----------------------------------------------------------------

def _same_path(a, b):
    return os.path.normcase(os.path.abspath(a)) == os.path.normcase(os.path.abspath(b))


def find_sidecars(exports_dir, source):
    out = []
    for root, _dirs, files in os.walk(exports_dir):
        for f in files:
            if not f.endswith(".export.json"):
                continue
            p = os.path.join(root, f)
            try:
                data = bw_log.read_json(p)
            except (OSError, ValueError) as ex:
                out.append((p, None, "unreadable: %s" % ex))
                continue
            if source is None or _same_path(data.get("source", ""), source):
                out.append((p, data, None))
    return out


def exports(rep, source, exports_dir, strict=False, reimport=False, previews_dir=None):
    if not os.path.isfile(source):
        rep.fail("missing expected object", "source .blend not found: %s" % source)
        return
    if not os.path.isdir(exports_dir):
        rep.fail("missing export", "exports dir not found: %s" % exports_dir)
        return
    src_sha = bw_export.sha256_file(source)
    src_mtime = os.path.getmtime(source)
    rep.summary["sourceSha256"] = src_sha
    found = find_sidecars(exports_dir, source)
    if not found:
        rep.fail("missing export", "no *.export.json under %s references source %s" % (exports_dir, source))
    for side_path, data, err in found:
        if err:
            rep.fail("sidecar schema", "%s %s" % (side_path, err), side_path)
            continue
        missing = [k for k in SIDECAR_KEYS if k not in data]
        if missing:
            rep.fail("sidecar schema", "%s lacks %s" % (side_path, missing), side_path)
        export_path = side_path[: -len(".export.json")]
        if not os.path.isfile(export_path):
            rep.fail("missing export", "sidecar without export file: %s" % export_path, export_path)
            continue
        rep.check("export exists %s" % os.path.basename(export_path), True, os.path.getsize(export_path))
        if str(data.get("sourceSha256", "")).lower() != src_sha:
            rep.fail("source hash mismatch", "%s recorded %s, source is %s" % (os.path.basename(export_path), data.get("sourceSha256"), src_sha), export_path)
        exp_mtime = os.path.getmtime(export_path)
        if src_mtime > exp_mtime + 1e-6:
            msg = "%s mtime is older than its source (source %.0f > export %.0f)" % (os.path.basename(export_path), src_mtime, exp_mtime)
            if strict:
                rep.fail("export older than source", msg, export_path)
            else:
                rep.warn(msg + " (hash equal; warn only without --strict)", export_path)
        if data.get("dccVersion") and data["dccVersion"] != bpy.app.version_string:
            rep.warn("%s exported with Blender %s, this is %s" % (os.path.basename(export_path), data["dccVersion"], bpy.app.version_string), export_path)
        prevs = data.get("previews") or []
        for p in prevs:
            if not os.path.isfile(p):
                rep.fail("no preview", "preview listed in sidecar is missing: %s" % p, export_path)
        if previews_dir is not None:
            subj = data.get("subject") or ""
            sheet = os.path.join(previews_dir, "cap_%s_sheet.png" % subj)
            if not os.path.isfile(sheet):
                rep.fail("no preview", "contact sheet not found: %s" % sheet, export_path)
        if reimport:
            info = bw_export.reimport(export_path)
            rep.summary.setdefault("reimport", {})[os.path.basename(export_path)] = {
                "bones": len(info["bones"]), "actions": info["actions"], "objects": info["objects"],
                "customProps": {k: str(v) for k, v in info["customProps"].items()},
            }
            for b in data.get("bones", []):
                if b not in info["bones"]:
                    rep.fail("export missing bone", "%s lost bone %r on re-import" % (os.path.basename(export_path), b), export_path)
            for a in data.get("actions", []):
                if not any(n == a or n.endswith("|" + a) or n.endswith(a) for n in info["actions"]):
                    rep.fail("export missing action", "%s lost action %r on re-import (found %s)" % (os.path.basename(export_path), a, info["actions"]), export_path)
    rep.summary["sidecars"] = [p for p, _d, _e in found]
