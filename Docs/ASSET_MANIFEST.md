# ASSET_MANIFEST.md — provenance ledger for every shipped asset (spec §24.1)

Rule: nothing reaches a build without a row here. Every row needs source, authoring method,
license, runtime path, and validation status. Reference material (Research/) is never listed
because it never ships. Studio sidecars on `Q:\PFS-Media` (`*.asset.json`, `origin: self`) are the
authoritative record for `.blend` sources; this file is the build-facing index.

Validation status values: `pending` (row created, asset not yet generated), `generated`
(exported and imported, no critic pass yet), `reviewed` (preview + live capture critiqued),
`accepted` (passes its gate), `rejected` (replace before release).

## Schema

| Column | Meaning |
|---|---|
| Asset ID | dotted lowercase, immutable (`char.unfinished`, `weapon.vigil_blade`, `boss.morrowfang`, `sfx.vigil.light_swing_01`, `mus.morrowfang.suite`, `font.ui.body`) |
| Kind | model / rig / clip-set / texture / material / vfx / sfx / music / font / ui |
| Source of truth | `Tools/Blender/<script>.py` generator + `Q:\PFS-Media\source\<category>\bellwrought_<subject>\<file>.blend`, or `Tools/Audio/<script>.py`, or vendor URL for fonts |
| Authoring method | `bpy-generated`, `bpy-generated + curated`, `numpy-synth`, `algorithmic-midi + synth`, `vendor-font` |
| License | `LicenseRef-PFS-Proprietary` for everything the studio made; SPDX id for vendor fonts (only embedding-permitting licenses such as `OFL-1.1`); evidence path |
| Runtime path | path under `Assets/Bellwrought/` |
| Validation | status above + evidence link (preview contact sheet, capture id, test) |

## Rows

| Asset ID | Kind | Source of truth | Authoring method | License | Runtime path | Validation |
|---|---|---|---|---|---|---|
| `font.ui.display` | font | Alegreya SC — https://github.com/huertatipografica/Alegreya (license https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/OFL.txt) | vendor-font, unmodified | `OFL-1.1` (no RFN); embedding permitted by OFL §1; copyright "Copyright 2011 The Alegreya Project Authors"; notice shipped in Credits + Third Party Notices | `Assets/Bellwrought/UI/Fonts/alegreya_sc/` (+ TMP SDF atlas) | pending |
| `font.ui.body` | font | Inter — https://github.com/rsms/inter (license https://raw.githubusercontent.com/rsms/inter/master/LICENSE.txt) | vendor-font, unmodified | `OFL-1.1` (no RFN); embedding permitted; copyright "Copyright (c) 2016 The Inter Project Authors"; notice shipped | `Assets/Bellwrought/UI/Fonts/inter/` (+ TMP SDF atlas) | pending |
| `char.unfinished` | model + rig + clip-set + texture | `Tools/blender/player/build_unfinished.py` + `Q:\PFS-Media\source\characters\bellwrought_unfinished\bellwrought_unfinished.blend` | bpy-generated (mesh, rig, 94 slotted actions, painted atlas) | `LicenseRef-PFS-Proprietary`; sidecar `origin: self` | `Art/Generated/Player/unfinished/sk_unfinished.fbx`, `t_unfinished_bc.png`, `Art/Generated/Player/clips.json` | generated 2026-09-05 — `validate_art.ps1 -Strict` 16/16 OK (root re-run); previews `Q:\PFS-Media\artifacts\BELLW\art-previews\unfinished\`; Unity import pending |
| `weapon.vigil_blade` | model + rig + texture | `Tools/blender/weapons/build_weapons.py` + `Q:\PFS-Media\source\weapons\bellwrought_vigil_blade\bellwrought_vigil_blade.blend` | bpy-generated | `LicenseRef-PFS-Proprietary`; sidecar `origin: self` | `Art/Generated/Weapons/vigil_blade/sk_vigil_blade.fbx`, `t_vigil_blade_bc.png` | generated 2026-09-05 — validators OK; preview sheet on Q:; Unity import pending |
| `weapon.grave_maul` | model + rig + texture | `Tools/blender/weapons/build_weapons.py` + `Q:\PFS-Media\source\weapons\bellwrought_grave_maul\bellwrought_grave_maul.blend` | bpy-generated | `LicenseRef-PFS-Proprietary`; sidecar `origin: self` | `Art/Generated/Weapons/grave_maul/sk_grave_maul.fbx`, `t_grave_maul_bc.png` | generated 2026-09-05 — validators OK; Unity import pending |
| `weapon.thorn_glaive` | model + rig + texture | `Tools/blender/weapons/build_weapons.py` + `Q:\PFS-Media\source\weapons\bellwrought_thorn_glaive\bellwrought_thorn_glaive.blend` | bpy-generated (`wpn_hook` socket) | `LicenseRef-PFS-Proprietary`; sidecar `origin: self` | `Art/Generated/Weapons/thorn_glaive/sk_thorn_glaive.fbx`, `t_thorn_glaive_bc.png` | generated 2026-09-05 — validators OK; Unity import pending |
| (all other rows are added by Wave B/C agents when each asset is generated; the root refuses release with any `pending`, `generated`, or `rejected` row) | | | | | | |

## Excluded by decision (searched, not used)

| Candidate | Where | Why not |
|---|---|---|
| `char.knight.errant.a` (CC0 model) | `Q:\PFS-Media\index\assets.jsonl` | BELLWROUGHT requires bespoke original silhouettes; a generic knight would violate the anti-resemblance rules |
| `audio.sfx.sword.impact.a` (CC-BY-4.0 Freesound layer) | same | attribution burden; all weapon audio is synthesized locally instead |
| Ansimuz / Elthen / CnrkiiART pixel kits, Synty lamp post | same | 2D kits or Asset-Store EULA (non-redistributable, not original) |
| Unity template `Assets/Settings` render-pipeline assets | scaffold | kept only as pipeline configuration; replaced by authored `Bellwrought_*` RP assets before release (R-009) |
