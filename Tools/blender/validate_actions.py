# Tools/blender/validate_actions.py - action naming/slots/ranges/keys/metadata (spec s25.7 / s25.9).
# Run: blender --background --factory-startup "<source.blend>" --python Tools/blender/validate_actions.py -- --report "<json>"
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy  # noqa: E402

from bw_pipeline import bw_args, bw_log, bw_validate, check_blender_version  # noqa: E402

SCRIPT = "validate_actions"


def main(log):
    ok, ver = check_blender_version()
    if not ok:
        raise bw_log.PipelineFailure("Blender >= 5.2 required (got %s)" % ver)
    p = bw_args.make_parser(SCRIPT, "validate the actions of a BELLWROUGHT source")
    p.add_argument("--report", required=True)
    p.add_argument("--subject", default=None)
    p.add_argument("--generated", default=None, help="accepted for wrapper compatibility; unused")
    a = bw_args.parse(p)
    source = bpy.data.filepath
    if not source:
        raise bw_args.UsageError("no .blend loaded: pass the source file before --python")
    subject = a.subject or bw_validate.resolve_subject(source)
    rep = bw_validate.Report(SCRIPT, source, subject)
    arm = bw_validate.pick_armature(rep, subject)
    log.asset_banner("actions", subject, arm.get("pfs_version") if arm is not None else None, source)
    bw_validate.actions(rep, arm, subject)
    rep.finish(a.report, log)
    return 0


bw_log.run(SCRIPT, main)
