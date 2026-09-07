# ASSET_MANIFEST.md — provenance ledger for every shipped asset (spec §24.1)

Rule: nothing reaches a build without a row here. Every row needs source, authoring method,
license, runtime path, and validation status. Reference material (Research/) is never listed
because it never ships. Studio sidecars on `Q:\PFS-Media` (`*.asset.json`, `origin: self`) are the
authoritative record for `.blend` sources; this file is the build-facing index.

Validation status values: `pending` (row created, asset not yet generated), `generated`
(exported and imported, no critic pass yet), `reviewed` (preview + live capture critiqued),
`accepted` (passes its gate), `rejected` (replace before release).

## Third-party exception: the two text faces (D-015)

Every model, texture, animation, effect and sound in this project is original studio work. **The two UI
typefaces are not, and that is deliberate.** The spec's "original assets only" rule protects the game's
art and audio identity; drawing a text face from scratch buys none of that identity and costs a
typographer-year. `font.ui.display` (Alegreya SC) and `font.ui.body` (Inter) are therefore third-party
assets used under the SIL Open Font License 1.1 — shipped unmodified, neither declaring a Reserved Font
Name, each with its `OFL.txt` in the same folder as the font file, as OFL §1 requires ("provided that
each copy contains the above copyright notice and this license"). Converting them into TextMeshPro SDF
atlases makes a Modified Version in OFL terms, which §1 also permits on the same condition.

**R-B10-1 (open):** the licences currently travel with the *repository*. They do not yet travel with the
*build* — there is no Credits screen and no `Third Party Notices.md`, so an OFL.txt sitting unreferenced
under `Assets/` is not copied into a player build. SHARED_CONTRACTS §13 and D-015 both require the notice
to ship in Credits and `Third Party Notices.md`. Until one of those exists, a released build would be out
of compliance. Owner: root (both files are root-owned).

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
| `font.ui.display` | font | **Third party, not studio work.** Alegreya SC 2.003, static TTF, downloaded 2026-09-06 from the official Google Fonts repository: https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/AlegreyaSC-Regular.ttf (sha256 `5c8fba800b848b851e308dfdfdc573b64135e498db41cbd0b6d78ba9d267d9a1`, 367 628 B); licence https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/OFL.txt (sha256 `f6f60d5d4cf4f4b1fc4e41353c897a2f5a16e6396c0cd8fa8bdfd2f4586a9a68`, 4 395 B). Upstream project https://github.com/huertatipografica/Alegreya | vendor-font, unmodified; TMP SDF atlas generated from it by `FontAssetGenerator` (`[ContentGenerator(60)]`, D-017) | `OFL-1.1`, **no** Reserved Font Name; embedding and format conversion permitted by OFL §1 ("bundled, redistributed and/or sold with any software, provided that each copy contains the above copyright notice and this license"); copyright line as shipped: "Copyright 2011 The Alegreya Project Authors (https://github.com/huertatipografica/Alegreya)"; licence file ships beside the font at `Assets/Bellwrought/Art/Fonts/AlegreyaSC/OFL.txt`. **Build-level notice still owed** — see R-B10-1 | `Assets/Bellwrought/Art/Fonts/AlegreyaSC/AlegreyaSC-Regular.ttf` + generated `AlegreyaSC-Regular SDF.asset` (1024×1024 SDFAA atlas, point size 90, padding 9, static, 211 glyphs) | generated 2026-09-06 — `regenerate_unity_content.ps1 -Only FontAssets` 2 items / 0 errors / 0 warnings; bound to the HUD's target-name row; `HudLayoutAndTollTests` asserts the family, the bake and the licence file |
| `font.ui.body` | font | **Third party, not studio work.** Inter 4.001 (Google Fonts v20 static instance, wght 400), downloaded 2026-09-06 from the Google Fonts CDN: https://fonts.gstatic.com/s/inter/v20/UcCO3FwrK3iLTeHuS_nVMrMxCp50SjIw2boKoduKmMEVuLyfMZg.ttf (sha256 `1b08e7fc267a5c7e1d614100f604b83e7e8a0be241f0f288faa2b3ac93a683ba`, 324 820 B, resolved from `https://fonts.googleapis.com/css2?family=Inter:wght@400`); licence https://raw.githubusercontent.com/google/fonts/main/ofl/inter/OFL.txt (sha256 `5b9321a4298cfeb6b34354164a1c3afc3db114569984c502b9b35d988fd58c57`, 4 377 B). Upstream project https://github.com/rsms/inter. `google/fonts` ships Inter only as a variable font (`Inter[opsz,wght].ttf`), so the static instance comes from Google's own CDN | vendor-font, unmodified; TMP SDF atlas generated from it by `FontAssetGenerator` (`[ContentGenerator(60)]`, D-017) | `OFL-1.1`, **no** Reserved Font Name; embedding and format conversion permitted by OFL §1; copyright line as shipped: "Copyright 2020 The Inter Project Authors (https://github.com/rsms/inter)" (A5 recorded the older 2016 line; this is what the file carries); licence file ships beside the font at `Assets/Bellwrought/Art/Fonts/Inter/OFL.txt`. **Build-level notice still owed** — see R-B10-1 | `Assets/Bellwrought/Art/Fonts/Inter/Inter-Regular.ttf` + generated `Inter-Regular SDF.asset` (1024×1024 SDFAA atlas, point size 78, padding 9, static, 211 glyphs) | generated 2026-09-06 — same run; bound to every other HUD text surface; `HudLayoutAndTollTests` asserts the family, the bake and the licence file |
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
