# Tools/blender/probe_version.py - headless Blender smoke probe used by Tools/verify_environment.ps1
# Run: blender --background --factory-startup --python Tools/blender/probe_version.py
# Prints one machine-readable line and exits nonzero if the glTF or FBX exporter is missing.
import sys

import bpy

has_gltf = hasattr(bpy.ops.export_scene, "gltf")
has_fbx = hasattr(bpy.ops.export_scene, "fbx")
print(
    "BLENDER_PY_OK version={} python={} gltf={} fbx={}".format(
        bpy.app.version_string, sys.version.split()[0], int(has_gltf), int(has_fbx)
    ),
    flush=True,
)
if not (has_gltf and has_fbx):
    sys.exit(3)
