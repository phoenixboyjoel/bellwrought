"""bw_pipeline - BELLWROUGHT shared Blender 5.2 headless library.

Used by the thin CLI scripts in Tools/blender/*.py (export_all, validate_*, render_previews,
smoke_rig). Everything here runs under
    blender.exe --background --factory-startup [<source.blend>] --python <script> -- <args>
and never requires a GUI click.

Module map
  bw_args      argv-after-"--" parsing; usage errors -> exit 2
  bw_log       log file + the single machine-readable BW_RESULT line + exit-code contract
  bw_rig       spec s25.4 humanoid bone hierarchy + deform-socket helpers
  bw_actions   slotted-actions API (Blender 4.4+/5.2): create, key, ease, clip metadata (s25.7)
  bw_export    FBX (SHARED_CONTRACTS s13) / glTF (PIPELINE-3D s4.1) recipes, sidecar, manifest
  bw_validate  s25.9 failure checks (exact failure codes in bw_validate.CODES)
  bw_preview   EEVEE headless camera rig, 3-point light, contact sheet, turntable

Exit codes (bw_log.EXIT_*): 0 pass, 1 validation failure, 2 usage error, 3 export/render failure.
"""

__version__ = "0.1.0"

BLENDER_REQUIRED = (5, 2)


def check_blender_version():
    """Return (ok, version_string). The library is written against Blender 5.2 (slotted actions,
    no Action.fcurves). Older majors are refused by the CLI scripts."""
    import bpy

    v = bpy.app.version
    return (v[0], v[1]) >= BLENDER_REQUIRED, bpy.app.version_string
