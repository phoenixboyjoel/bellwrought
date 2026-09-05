# Tools/blender/export_all.py - validate the loaded source, export sk_/sm_<subject>.<fbx|glb>,
# render previews, write <export>.export.json and the Docs/ASSET_MANIFEST.json entry.
# Run: blender --background --factory-startup "<source.blend>" --python Tools/blender/export_all.py --
#        --out "<repo>\Assets\Bellwrought\Art\Generated" --category <Category> --subject <subject>
#        --format fbx|glb --manifest "<repo>\Docs\ASSET_MANIFEST.json" --preview-dir "<dir>" --log "<file>"
#        [--no-preview] [--version <str>]
# Exit: 0 ok, 1 source failed validation, 2 usage, 3 export/render failure. Idempotent.
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402

from bw_pipeline import bw_actions, bw_args, bw_export, bw_log, bw_preview, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "export_all"


def parse():
    p = bw_args.make_parser(SCRIPT, "export a BELLWROUGHT .blend source")
    p.add_argument("--out", required=True, help="Assets\\Bellwrought\\Art\\Generated root")
    p.add_argument("--category", required=True, help="Player|Weapons|Bosses|Hub|Arenas (export subfolder)")
    p.add_argument("--subject", required=True, help="lowercase snake subject; armature object must carry this name")
    p.add_argument("--format", required=True, choices=list(bw_export.FORMATS))
    p.add_argument("--manifest", required=True, help="Docs\\ASSET_MANIFEST.json (created if absent)")
    p.add_argument("--preview-dir", dest="preview_dir", default=None)
    p.add_argument("--log", dest="log", default=None)
    p.add_argument("--no-preview", dest="no_preview", action="store_true")
    p.add_argument("--version", dest="version", default=None)
    p.add_argument("--views", default=",".join(bw_preview.VIEWS.keys()))
    p.add_argument("--poses", default=",".join(bw_preview.POSES))
    p.add_argument("--size", type=int, default=512)
    a = bw_args.parse(p)
    if not a.no_preview and not a.preview_dir:
        raise bw_args.UsageError("--preview-dir is required unless --no-preview is given")
    if not bw_actions.CLIP_NAME_RE.match(a.subject):
        raise bw_args.UsageError("--subject must be lowercase snake_case (got %r)" % a.subject)
    return a


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    a = ARGS
    source = bpy.data.filepath
    if not source:
        raise bw_args.UsageError("no .blend loaded: pass the source file before --python")
    source_sha = bw_export.sha256_file(source)  # before anything touches the scene
    arm = bw_export.find_subject_armature(a.subject)
    version = a.version or (str(arm.get("pfs_version")) if arm is not None and arm.get("pfs_version") else "0.0.0")
    log.asset_banner(a.category, a.subject, version, source)
    log.info("sourceSha256=%s blender=%s exporters=%s" % (source_sha, ver, bw_export.exporter_versions()))

    # 1) in-process validation of the source (same checks as validate_scene/rigs/actions)
    rep = bw_validate.Report(SCRIPT, source, a.subject)
    arm = bw_validate.pick_armature(rep, a.subject)
    bw_validate.scene(rep, a.subject, arm)
    bw_validate.rig(rep, arm)
    bw_validate.actions(rep, arm, a.subject)
    for w in rep.warnings:
        log.warn(w["message"])
    if not rep.ok:
        raise bw_log.ValidationFailure("source failed validation; nothing exported", rep.failure_texts())
    log.info("source validation passed (%d checks)" % len(rep.checks))

    # 2) clip metadata (read before anything mutates the actions)
    clips_meta = []
    acts = bw_actions.actions_for(arm) if arm is not None else []
    for act in acts:
        meta = bw_actions.read_clip_meta(act) or bw_actions.make_clip_meta(act.name, act.frame_start, act.frame_end)
        clips_meta.append(meta)
    if arm is not None:
        arm["pfs_version"] = version
        arm["pfs_source_sha256"] = source_sha
        bw_export.prepare_rest_pose(arm)
    objs = bw_export.export_objects(arm)
    active = arm if arm is not None else objs[0]
    out_dir = bw_export.export_dir(os.path.abspath(a.out), a.category, a.subject)

    # 3) previews - rendered BEFORE root motion is stripped so travel is visible on the sheet
    previews = []
    if not a.no_preview:
        # rebuild_art.ps1 already passes <previews>\<subject>; only nest when the wrapper did not (B4 fix, 2026-09-05)
        pdir = os.path.abspath(a.preview_dir)
        if os.path.basename(pdir).lower() != a.subject.lower():
            pdir = os.path.join(pdir, a.subject)
        os.makedirs(pdir, exist_ok=True)
        views = bw_args.csv_list(a.views)
        poses = bw_args.csv_list(a.poses)
        paths, cols = bw_preview.render_views(arm, objs, a.subject, pdir, views, poses, a.size, log)
        sheet = bw_preview.contact_sheet(paths, os.path.join(pdir, "cap_%s_sheet.png" % a.subject), cols)
        log.output(sheet)
        previews = paths + [sheet]
        for p in previews:
            if bw_preview.image_is_trivial(p):
                raise bw_log.PipelineFailure("preview is blank or too small: %s" % p)
        log.info("previews %d files, sheet %s" % (len(previews), sheet))
        if arm is not None:
            bw_export.prepare_rest_pose(arm)

    # 4) export: textures next to the file, Root XZ stripped per rootMotionPolicy (s13), then FBX/glb
    textures = bw_export.write_textures(objs, out_dir)
    for t in textures:
        log.output(t)
    stripped = {}
    if arm is not None:
        stripped = bw_export.strip_root_motion(arm, acts)
        n = sum(1 for p in stripped.values() if p != "none")
        log.info("root motion stripped on %d/%d action(s) per rootMotionPolicy" % (n, len(stripped)))
        bw_export.prepare_rest_pose(arm)
    ext = ".fbx" if a.format == "fbx" else ".glb"
    export_path = os.path.join(out_dir, bw_export.export_basename(a.subject, arm) + ext)
    if os.path.isfile(export_path):
        os.remove(export_path)  # regenerate, never append
    export_path, settings = bw_export.export_asset(a.format, objs, active, export_path)
    log.output(export_path)
    log.info("exported %s bytes=%d objects=%s" % (export_path, os.path.getsize(export_path), [o.name for o in objs]))

    # 4b) clips.json (when the armature asks for it): <out>/<Category>/<bw_clips_json>
    clips_json_path = None
    if arm is not None and arm.get(bw_export.CLIPS_JSON_PROP):
        entries = [bw_export.clip_entry(act, a.subject, meta) for act, meta in zip(acts, clips_meta)]
        extra = None
        raw = arm.get("bw_clips_extra")
        if raw:
            import json as _json

            extra = _json.loads(str(raw))
        clips_json_path = os.path.join(os.path.dirname(out_dir), str(arm.get(bw_export.CLIPS_JSON_PROP)))
        bw_export.write_clips_json(clips_json_path, a.subject, arm, entries, extra)
        log.output(clips_json_path)
        log.info("clips.json %d clip(s) -> %s" % (len(entries), clips_json_path))

    # 5) sidecar + manifest
    side = bw_export.build_sidecar(export_path, source, source_sha, a.format, settings, a.subject, a.category, version, arm,
                                   clips_meta, previews, library_id=bw_export.default_asset_id(arm, a.category, a.subject))
    side["textures"] = [os.path.abspath(t) for t in textures]
    side["rootMotionStripped"] = stripped
    if clips_json_path:
        side["clipsJson"] = os.path.abspath(clips_json_path)
    side_path = bw_export.write_sidecar(export_path, side)
    log.output(side_path)
    repo_root = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
    entry = bw_export.manifest_entry(
        bw_export.default_asset_id(arm, a.category, a.subject), "rig" if arm is not None else "model", source,
        bw_export.runtime_path(repo_root, export_path), side, clips_meta, version, a.category, a.subject)
    bw_export.update_manifest(os.path.abspath(a.manifest), entry)
    log.output(os.path.abspath(a.manifest))

    # 6) validate what we wrote
    back = bw_log.read_json(side_path)
    for k in bw_validate.SIDECAR_KEYS:
        if k not in back:
            raise bw_log.PipelineFailure("sidecar missing %s" % k)
    if back["sourceSha256"] != source_sha or os.path.getsize(export_path) == 0:
        raise bw_log.PipelineFailure("export self-check failed")
    log.info("manifest id=%s clips=%s" % (entry["id"], [c["clip"] for c in clips_meta]))
    return 0


def _bootstrap():
    """Parse before the Logger exists (the log path is itself an argument); usage errors are
    re-raised inside run() so they still produce the BW_RESULT line and exit 2."""
    try:
        return parse(), None
    except bw_args.UsageError as ex:
        return None, ex


ARGS, USAGE_ERROR = _bootstrap()


def _entry(log):
    if USAGE_ERROR is not None:
        raise USAGE_ERROR
    return main(log)


bw_log.run(SCRIPT, _entry, ARGS.log if ARGS is not None else None)
