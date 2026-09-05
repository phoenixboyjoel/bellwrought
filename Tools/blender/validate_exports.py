# Tools/blender/validate_exports.py - stale/hash/mtime/sidecar checks for exports of ONE source.
# Runs WITHOUT a .blend loaded:
#   blender --background --factory-startup --python Tools/blender/validate_exports.py --
#       --source "<blend>" --exports "<dir>" --report "<json>" [--strict] [--reimport] [--previews "<dir>"]
# --strict   : source mtime newer than export is a failure (release verification), else a warning
# --reimport : import each export into this empty session and assert sidecar bones/actions survived
# --previews : also require cap_<subject>_sheet.png in that directory ("no preview")
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from bw_pipeline import bw_args, bw_log, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "validate_exports"


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "validate exports of a BELLWROUGHT source against its sidecars")
    p.add_argument("--source", required=True)
    p.add_argument("--exports", required=True)
    p.add_argument("--report", required=True)
    p.add_argument("--strict", action="store_true")
    p.add_argument("--reimport", action="store_true")
    p.add_argument("--previews", default=None)
    a = bw_args.parse(p)
    subject = bw_validate.resolve_subject(a.source)
    log.asset_banner("exports", subject, None, a.source)
    rep = bw_validate.Report(SCRIPT, os.path.abspath(a.source), subject)
    bw_validate.exports(rep, os.path.abspath(a.source), os.path.abspath(a.exports), strict=a.strict, reimport=a.reimport,
                        previews_dir=os.path.abspath(a.previews) if a.previews else None)
    rep.finish(a.report, log)
    return 0


bw_log.run(SCRIPT, main)
