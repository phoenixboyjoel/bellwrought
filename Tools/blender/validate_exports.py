# Tools/blender/validate_exports.py - stale/hash/mtime/sidecar checks for exports of ONE source.
# Two call forms (both verified 2026-09-05):
#   (a) no .blend loaded (pipeline smoke path):
#       blender --background --factory-startup --python Tools/blender/validate_exports.py --
#           --source "<blend>" --exports "<dir>" --report "<json>" [--strict] [--reimport] [--previews "<dir>"]
#   (b) Tools\validate_art.ps1 form: the source .blend is LOADED and only --exports [--strict] are passed;
#       --source then defaults to the loaded file and the JSON report is optional (B4 addition).
# --strict   : source mtime newer than export is a failure (release verification), else a warning
# --reimport : import each export into this session and assert sidecar bones/actions survived
# --previews : also require cap_<subject>_sheet.png in that directory ("no preview")
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402

from bw_pipeline import bw_args, bw_log, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "validate_exports"


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "validate exports of a BELLWROUGHT source against its sidecars")
    p.add_argument("--source", default=None, help="source .blend; default: the loaded .blend")
    p.add_argument("--exports", required=True)
    p.add_argument("--report", default=None, help="JSON report path; omitted -> log only")
    p.add_argument("--strict", action="store_true")
    p.add_argument("--reimport", action="store_true")
    p.add_argument("--previews", default=None)
    a = bw_args.parse(p)
    source = a.source or bpy.data.filepath
    if not source:
        raise bw_args.UsageError("--source is required when no .blend is loaded")
    subject = bw_validate.resolve_subject(source)
    log.asset_banner("exports", subject, None, source)
    rep = bw_validate.Report(SCRIPT, os.path.abspath(source), subject)
    bw_validate.exports(rep, os.path.abspath(source), os.path.abspath(a.exports), strict=a.strict, reimport=a.reimport,
                        previews_dir=os.path.abspath(a.previews) if a.previews else None)
    rep.finish(a.report, log)
    return 0


bw_log.run(SCRIPT, main)
