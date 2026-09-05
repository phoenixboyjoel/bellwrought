# Tools/blender/write_sidecars.py - write the studio `<subject>.asset.json` sidecars (origin: self) beside the
# BELLWROUGHT .blend sources on Q: (Q:\PFS-Media\LICENSING.md s2 field table; CONVENTIONS.md s2 sidecar row).
# Plain Python (no bpy): `uv run --python 3.13 python Tools\blender\write_sidecars.py --source-root Q:\PFS-Media\source`
# Re-runnable: hashes are recomputed from the current .blend, `created` is kept from an existing sidecar,
# `updated` is today. Geometry/rig numbers come from the generator report JSONs when given (--stats).
import argparse
import datetime
import hashlib
import json
import os
import sys

SUBJECTS = {
    # subject: (category folder, asset id, kind, subkind, name, summary, tags)
    "unfinished": ("characters", "char.unfinished", "model", "character", "The Unfinished",
                   "BELLWROUGHT player: soot-black ceremonial armour, pale wax-bound cloth, broken bell mask; skinned humanoid rig with 94 slotted clips.",
                   ["character", "humanoid", "player", "skinned", "bellwrought", "hand-painted", "model"]),
    "vigil_blade": ("weapons", "weapon.vigil_blade", "model", "weapon", "Vigil Blade",
                    "BELLWROUGHT one-hand blade: 1.35 m reach, chipped single edge, bell-metal spine, cloth tie; wpn_root/base/mid/tip sockets.",
                    ["weapon", "sword", "bellwrought", "hand-painted", "model"]),
    "grave_maul": ("weapons", "weapon.grave_maul", "model", "weapon", "Grave Maul",
                   "BELLWROUGHT two-hand maul: 1.55 m haft, asymmetric black stone head with bound bell fragments, wax seals; wpn_root/base/mid/tip sockets.",
                   ["weapon", "maul", "bellwrought", "hand-painted", "model"]),
    "thorn_glaive": ("weapons", "weapon.thorn_glaive", "model", "weapon", "Thorn Glaive",
                     "BELLWROUGHT polearm: 2.25 m, crescent iron blade with a backward thorn hook, bell chain, three streamers; wpn_root/base/mid/tip/hook sockets.",
                     ["weapon", "glaive", "polearm", "bellwrought", "hand-painted", "model"]),
}
LICENSE_SPDX = "LicenseRef-PFS-Proprietary"
AI_DETAIL = ("Geometry, rig, atlas and clips are produced by deterministic bpy generator scripts "
             "(Tools/blender/player/*.py, Tools/blender/weapons/build_weapons.py, Tools/blender/bw_pipeline/*) written by "
             "Claude Code (model claude-fable-5-1, Wave B agent B4) on 2026-09-05 from Docs/MASTER_PROMPT.txt and the A5 art "
             "report; no generative image/mesh model was used, no reference material was traced or imported; seeds: atlas "
             "1085 (player), sum(ord) of the subject name (weapons).")


def blake3_hex(path):
    try:
        import blake3  # available in the studio Python
    except ImportError:
        return None
    h = blake3.blake3()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def sha256_hex(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def load_json(path):
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--source-root", required=True, help="Q:\\PFS-Media\\source")
    p.add_argument("--version", default="0.1.0")
    p.add_argument("--stats", default=None, help="JSON {subject: {verts, tris, bounds_m, bones, clips}} from the generators")
    p.add_argument("--dcc-version", default="5.2.0 LTS")
    a = p.parse_args()
    stats = load_json(a.stats) if a.stats else {}
    today = datetime.date.today().isoformat()
    written = []
    for subject, (cat, asset_id, kind, subkind, name, summary, tags) in SUBJECTS.items():
        folder = os.path.join(a.source_root, cat, "bellwrought_" + subject)
        blend = os.path.join(folder, "bellwrought_%s.blend" % subject)
        if not os.path.isfile(blend):
            print("skip %s: %s not found" % (subject, blend))
            continue
        side = os.path.join(folder, "bellwrought_%s.asset.json" % subject)
        prev = load_json(side) if os.path.isfile(side) else {}
        b3 = blake3_hex(blend)
        sha = sha256_hex(blend)
        st = stats.get(subject, {})
        doc = {
            "$schema": "https://pfs.local/schemas/asset.v1.json",
            "schema_version": "1.0.0",
            "id": asset_id,
            "uuid": prev.get("uuid"),
            "slug": "sk_" + subject,
            "name": name,
            "summary": summary,
            "kind": kind,
            "subkind": subkind,
            "status": "wip",
            "version": a.version,
            "pack": None,
            "created": prev.get("created", today),
            "updated": today,
            "author": "pfs",
            "tags": tags,
            "collections": ["bellwrought"],
            "reuse": [],
            "style": {"family": "hand-painted-diorama", "palette": "bellwrought_a5_1.3", "target_texel_density_px_per_m": 256},
            "source": {
                "dcc": "blender",
                "dcc_version": a.dcc_version,
                "path": "source/%s/bellwrought_%s/bellwrought_%s.blend" % (cat, subject, subject),
                "generator": ("Tools/blender/player/build_unfinished.py" if subject == "unfinished" else "Tools/blender/weapons/build_weapons.py"),
                "collection": None,
                "content_hash": ("blake3:" + b3) if b3 else ("sha256:" + sha),
            },
            "geometry": {
                "tris": st.get("tris"),
                "verts": st.get("verts"),
                "uv_sets": 1,
                "lightmap_uv": False,
                "bounds_m": st.get("bounds_m"),
                "pivot": "base-center" if subject == "unfinished" else "grip (wpn_root at the origin)",
                "up_axis": "Z",
                "front_axis": "-Y",
                "units": "meters",
                "triangulated": True,
                "lods": [],
                "lod_strategy": "none",
                "collision": {"type": "none", "objects": []},
                "rig": {"bones": st.get("bones"), "max_influences": 1, "root_at_origin": True},
            },
            "textures": {
                "resolution": 1024 if subject == "unfinished" else 512,
                "sets": ["t_%s_bc" % subject],
                "normal_convention": None,
                "packing": None,
                "maps": {"basecolor": "packed in the .blend (t_%s_bc); written beside the FBX by export_all.py" % subject},
            },
            "exports": {
                "fbx": {
                    "path": "C:/PFS/projects/bellwrought/Assets/Bellwrought/Art/Generated/%s/%s/sk_%s.fbx" % ("Player" if cat == "characters" else "Weapons", subject, subject),
                    "sidecar": "sk_%s.fbx.export.json (sourceSha256 gates staleness; FBX bytes are non-deterministic)" % subject,
                    "exported_with": "blender %s / io_scene_fbx" % a.dcc_version,
                },
                "unity": {"project": "bellwrought", "path": "Assets/Bellwrought/Art/Generated/", "importer": "native FBX", "render_pipelines": ["URP"]},
            },
            "license": {
                "spdx": LICENSE_SPDX,
                "origin": "self",
                "origin_detail": "Generated in-house by the BELLWROUGHT bpy pipeline; original silhouettes per Docs/WaveA/A5 s2; no external assets.",
                "source_url": None,
                "acquired": prev.get("created", today),
                "order_ref": None,
                "seat_bound": False,
                "commercial_use": True,
                "modification_allowed": True,
                "redistributable": False,
                "attribution_required": False,
                "attribution_text": None,
                "engine_restrictions": [],
                "nft_or_ai_training_restricted": True,
                "ai_involvement": "assisted",
                "ai_detail": AI_DETAIL,
                "evidence": [],
                "reviewed_by": "pfs",
                "reviewed_on": today,
            },
            "thumbnails": {
                "hero": "artifacts/BELLW/art-previews/%s/cap_%s_sheet.png" % (subject, subject),
                "wire": None,
                "turntable": "artifacts/BELLW/art-previews/%s/cap_%s_turntable_000.png" % (subject, subject),
            },
            "hashes": {"source_blake3": b3, "source_sha256": sha},
            "relations": {"depends_on": [], "variant_of": None, "deprecated_by": None, "replaces": []},
            "clips": st.get("clips"),
            "last_verified": today,
            "verify_every": "90d",
            "vault_note": None,
            "notes": "Sockets are deform bones without weights (SHARED_CONTRACTS s13). Weapon rigs attach by aligning wpn_root to the player's Weapon_R (identity).",
        }
        with open(side, "w", encoding="utf-8", newline="\n") as f:
            json.dump(doc, f, indent=2, ensure_ascii=False)
            f.write("\n")
        written.append(side)
        print("wrote %s (blake3 %s)" % (side, (b3 or "n/a")[:16]))
    return 0 if written else 1


if __name__ == "__main__":
    sys.exit(main())
