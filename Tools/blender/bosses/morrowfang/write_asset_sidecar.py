"""write_asset_sidecar - the studio `.asset.json` beside the Morrowfang .blend source (C3).

Run with the repo's configured python (uv run --python 3.13 python), NOT inside Blender:
    python Tools/blender/bosses/morrowfang/write_asset_sidecar.py \
        --blend "Q:\\PFS-Media\\source\\bosses\\bellwrought_morrowfang\\bellwrought_morrowfang.blend" \
        --build-report Logs\\c3_morrowfang_build.json

SHARED_CONTRACTS s13 requires every `.blend` source on Q: to carry this record (`origin: self`,
`LicenseRef-PFS-Proprietary`, `redistributable: false`). Schema copied from the player's sidecar so
the two are diffable.
"""

import argparse
import datetime
import hashlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import morrowfang_clips as MC  # noqa: E402


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def main():
    p = argparse.ArgumentParser("write_asset_sidecar")
    p.add_argument("--blend", required=True)
    p.add_argument("--build-report", dest="report", default=None)
    p.add_argument("--version", default="0.1.0")
    a = p.parse_args()
    blend = os.path.abspath(a.blend)
    if not os.path.isfile(blend):
        raise SystemExit("no such .blend: %s" % blend)
    stats = {}
    if a.report and os.path.isfile(a.report):
        with open(a.report, "r", encoding="utf-8") as f:
            stats = json.load(f)
    mesh = stats.get("mesh", {})
    today = datetime.date.today().isoformat()
    inv = MC.inventory()
    doc = {
        "$schema": "https://pfs.local/schemas/asset.v1.json",
        "schema_version": "1.0.0",
        "id": "boss.morrowfang",
        "uuid": None,
        "slug": "sk_morrowfang",
        "name": "Morrowfang, Hound of the First Toll",
        "summary": "BELLWROUGHT Golden Boss: an enormous ceremonial hound of blackened hide, exposed iron "
                   "braces and a cracked brass bell-collar with sickly amber inside it; skinned quadruped "
                   "rig with %d slotted clips." % len(inv),
        "kind": "model",
        "subkind": "creature",
        "status": "wip",
        "version": a.version,
        "pack": None,
        "created": today,
        "updated": today,
        "author": "pfs",
        "tags": ["boss", "quadruped", "creature", "skinned", "bellwrought", "hand-painted", "model"],
        "collections": ["bellwrought"],
        "reuse": [],
        "style": {"family": "hand-painted-diorama", "palette": "bellwrought_a5_1.3",
                  "target_texel_density_px_per_m": 256},
        "source": {
            "dcc": "blender", "dcc_version": "5.2.0 LTS",
            "path": "source/bosses/bellwrought_morrowfang/bellwrought_morrowfang.blend",
            "generator": "Tools/blender/bosses/morrowfang/build_morrowfang.py",
            "collection": None, "content_hash": None,
        },
        "geometry": {
            "tris": mesh.get("tris"), "verts": mesh.get("verts"), "uv_sets": 1, "lightmap_uv": False,
            "bounds_m": mesh.get("bounds"), "pivot": "base-center", "up_axis": "Z", "front_axis": "-Y",
            "units": "meters", "triangulated": True, "lods": [], "lod_strategy": "none",
            "collision": {"type": "none", "objects": []},
            "rig": {"bones": 69, "deform_bones": 61, "sockets": 21, "max_influences": 1,
                    "root_at_origin": True, "rig_type": "quadruped"},
        },
        "textures": {
            "resolution": 1024, "sets": ["t_morrowfang_bc"], "normal_convention": None, "packing": None,
            "maps": {"basecolor": "packed in the .blend (t_morrowfang_bc); written beside the FBX by export_all.py"},
        },
        "exports": {
            "fbx": {
                "path": "C:/PFS/projects/bellwrought/Assets/Bellwrought/Art/Generated/Bosses/morrowfang/sk_morrowfang.fbx",
                "sidecar": "sk_morrowfang.fbx.export.json (sourceSha256 gates staleness; FBX bytes are non-deterministic)",
                "exported_with": "blender 5.2.0 LTS / io_scene_fbx",
            },
            "unity": {"project": "bellwrought", "path": "Assets/Bellwrought/Art/Generated/",
                      "importer": "native FBX", "render_pipelines": ["URP"]},
        },
        "license": {
            "spdx": "LicenseRef-PFS-Proprietary", "origin": "self",
            "origin_detail": "Generated in-house by the BELLWROUGHT bpy pipeline; original silhouette per "
                             "Docs/MASTER_PROMPT.txt s16.2; no external assets.",
            "source_url": None, "acquired": today, "order_ref": None, "seat_bound": False,
            "commercial_use": True, "modification_allowed": True, "redistributable": False,
            "attribution_required": False, "attribution_text": None, "engine_restrictions": [],
            "nft_or_ai_training_restricted": True, "ai_involvement": "assisted",
            "ai_detail": "Geometry, rig, painted atlas and all %d clips are produced by deterministic bpy "
                         "generator scripts (Tools/blender/bosses/morrowfang/*.py on top of "
                         "Tools/blender/bw_pipeline/*) written by Claude Code (model claude-opus-5, Wave C "
                         "agent C3) from Docs/MASTER_PROMPT.txt s11.6/s15/s16 and Docs/ATTACK_CATALOG.md; no "
                         "generative image or mesh model was used and no reference material was traced or "
                         "imported; atlas seed 3140." % len(inv),
            "evidence": [], "reviewed_by": "pfs", "reviewed_on": today,
        },
        "thumbnails": {
            "hero": "artifacts/BELLW/art-previews/morrowfang/cap_morrowfang_read_ship.png",
            "wire": None,
            "turntable": "artifacts/BELLW/previews/morrowfang/cap_morrowfang_turntable_000.png",
        },
        "hashes": {"source_blake3": None, "source_sha256": sha256_file(blend)},
        "relations": {"depends_on": [], "variant_of": None, "deprecated_by": None, "replaces": []},
        "clips": {
            "count": len(inv),
            "attacks": len(MC.ATTACKS),
            "entryArchetypes": sorted(set(MC.ENTRY_ARCHETYPE.values())),
            "inventory": "Assets/Bellwrought/Art/Generated/Bosses/morrowfang/clips.json",
        },
        "last_verified": today, "verify_every": "90d", "vault_note": None,
        "notes": "Quadruped rig: bw_rig_type 'quadruped', required bone list declared on the armature as "
                 "bw_expected_bones. Sockets are deform bones without weights (SHARED_CONTRACTS s13); the "
                 "combat hit sockets are Hit_<part>_<A|B|C> chains, the quadruped equivalent of the weapon "
                 "rigs' wpn_* chain. Default clip is morrowfang_idle_loop.",
    }
    out = os.path.join(os.path.dirname(blend), "bellwrought_morrowfang.asset.json")
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        json.dump(doc, f, indent=2)
        f.write("\n")
    print("wrote %s (sha256 %s)" % (out, doc["hashes"]["source_sha256"]))


if __name__ == "__main__":
    main()
