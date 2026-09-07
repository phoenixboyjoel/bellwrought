# B10 — Typography: real UI fonts in the HUD (D-015)

```
Result: COMPLETE
```

## 0. Scope

Get the two D-015 faces — **Alegreya SC** (display) and **Inter** (UI body) — out of the decision
record and into the running HUD: licensed files in the repo, TMP SDF font assets generated from them
by a `[ContentGenerator]` so a fresh clone rebuilds them, every HUD text element bound to the face it
was designed for, and the HUD's layout guarantees kept — plus the cycle-2 defect where the target
name and the Break/punish label were drawn on one anchor.

## 1. Files downloaded (URLs, sizes, SHA-256)

Downloaded 2026-09-06, verified with `fontTools` before anything was copied into the repo (real TTFs,
non-variable, expected family/style, full coverage of the character set below).

| Repo path | Source URL | Bytes | SHA-256 |
|---|---|---|---|
| `Assets/Bellwrought/Art/Fonts/AlegreyaSC/AlegreyaSC-Regular.ttf` | `https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/AlegreyaSC-Regular.ttf` | 367 628 | `5c8fba800b848b851e308dfdfdc573b64135e498db41cbd0b6d78ba9d267d9a1` |
| `Assets/Bellwrought/Art/Fonts/AlegreyaSC/OFL.txt` | `https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/OFL.txt` | 4 395 | `f6f60d5d4cf4f4b1fc4e41353c897a2f5a16e6396c0cd8fa8bdfd2f4586a9a68` |
| `Assets/Bellwrought/Art/Fonts/Inter/Inter-Regular.ttf` | `https://fonts.gstatic.com/s/inter/v20/UcCO3FwrK3iLTeHuS_nVMrMxCp50SjIw2boKoduKmMEVuLyfMZg.ttf` | 324 820 | `1b08e7fc267a5c7e1d614100f604b83e7e8a0be241f0f288faa2b3ac93a683ba` |
| `Assets/Bellwrought/Art/Fonts/Inter/OFL.txt` | `https://raw.githubusercontent.com/google/fonts/main/ofl/inter/OFL.txt` | 4 377 | `5b9321a4298cfeb6b34354164a1c3afc3db114569984c502b9b35d988fd58c57` |

Identity as the files themselves report it:

* **Alegreya SC 2.003** (`ttfautohint v1.6`), family `Alegreya SC`, style `Regular`, 1000 upem,
  1569 glyphs, 1269 mapped codepoints. Copyright line: *Copyright 2011 The Alegreya Project Authors
  (https://github.com/huertatipografica/Alegreya)*.
* **Inter 4.001** (`git-66647c0bb`), family `Inter`, style `Regular`, 2048 upem, 2871 glyphs, 2849
  mapped codepoints. Copyright line: *Copyright 2020 The Inter Project Authors
  (https://github.com/rsms/inter)*. A5 recorded the older 2016 line; the shipped file says 2020.

Neither file declares a **Reserved Font Name** (checked in both OFL.txt: the phrase appears once, in
the licence's own definitions section, never on the copyright line). Both are static TTFs, not
variable fonts (`fvar` absent).

**Why Inter did not come from `github.com/google/fonts`.** That repository ships Inter *only* as a
variable font (`ofl/inter/Inter[opsz,wght].ttf`, `Inter-Italic[opsz,wght].ttf`); there is no `static/`
subfolder. `https://fonts.google.com/download?family=Inter` returns the site's HTML shell to a
non-browser client, not a zip. The URL used above is Google Fonts' own CDN, resolved from
`https://fonts.googleapis.com/css2?family=Inter:wght@400` — i.e. the static wght-400 instance Google
Fonts itself serves. Alegreya SC does have static TTFs in `google/fonts` and came straight from there.

**Only the Regular of each family is in the repo.** Alegreya SC Bold and Inter SemiBold were
downloaded and verified, then removed: nothing draws them yet, and an unused face is a row in the
manifest that claims more than is true. Their URLs differ only in the file name; a later title
treatment or move list can add them under the same licence.

## 2. Font asset generation

`Assets/Bellwrought/Scripts/UI/Editor/FontAssetGenerator.cs` — `[ContentGenerator(60, Name = "FontAssets")]`,
in `Bellwrought.Presentation.Editor` per D-017. Order 60 sits after `TmpResources` (50, imports TMP
Essential Resources) and before `GlyphTable` (100) and `HudPrefab` (200), which binds the result.

| Choice | Value | Why |
|---|---|---|
| Render mode | `GlyphRenderMode.SDFAA` | The HUD canvas is Scale With Screen Size from 1920×1080 and the accessibility text-size option scales text again, so glyphs are essentially never drawn at their authored size. A bitmap mode aliases the moment either scale moves. This is also the mode TMP's own `LiberationSans SDF` ships in (`m_AtlasRenderMode` 4165 vs its 4169 — same SDFAA, unhinted rather than hinted). |
| Atlas | **1024 × 1024**, one texture, multi-atlas **off** | 211 glyphs. TMP's bundled LiberationSans SDF packs a slightly larger set into 1024² at point size 86, so 1024² was the honest first try and it fits. Serialisation is Force Text, so every atlas byte costs two hex bytes in the committed `.asset`: 1024² Alpha8 → 2.21 MB per asset (LiberationSans SDF, for comparison, is 2.26 MB); 2048² would be ~8.8 MB. Multi-atlas is off so a set that does not fit fails loudly instead of silently spilling into a second texture. The generator falls back to 2048×1024 only if 1024² cannot hold the set at any point size, and errors if that fails too. |
| Sampling point size | **90** (Alegreya SC), **78** (Inter), chosen by ladder | Descending ladder 90, 84, 78, 72, 66, 60, 54, 48; first size that packs the whole set into one atlas wins — the scripted equivalent of the Font Asset Creator's "Auto Sizing", and deterministic. Inter's larger 2048-upem outlines need 78 to fit; Alegreya SC's small caps fit at 90. |
| Padding | 9 | ~10 % em distance range at these sampling sizes — TMP's default ratio, which is what lets outline/underlay material effects run without clipping the field. `_GradientScale` is set to padding + 1 exactly as the Font Asset Creator does. |
| Population | `AtlasPopulationMode.Static` | Glyphs are baked; the source TTF is not referenced at runtime and nothing is rasterised during play. The atlas texture is marked non-readable (`m_IsReadable: 0`) via SerializedObject so the build keeps no CPU copy — `Apply(makeNoLongerReadable)` would free the pixels *before* they reached the asset. |
| Material | `TextMeshPro/Distance Field` | The full SDF shader the Font Asset Creator produces, not the mobile subset, so these assets behave like hand-made ones if a later screen wants a face dilation or bevel. |
| Font features | **off** | Measured, not lazy. Both faces carry rich GPOS tables: with `includeFontFeatures: true` TMP expanded them to **693 422** serialised lines for Inter and **593 614** for Alegreya SC — **21.7 MB and 19.0 MB of committed text per asset**, against 2.21 MB with them off. What the HUD draws is a boss name, a two-digit Toll number and one-word labels at 24–34 px; pair kerning there is a sub-pixel refinement and 40 MB of repository text is not. The flag is a named constant, so a title treatment that needs kerning can pay the cost knowingly. |
| Fallback | Alegreya SC → Inter | A codepoint the display face lacks renders in the body face instead of a missing-glyph box. Body is generated first so the reference exists. |

**Character set — 211 codepoints**, `32 - 126, 160 - 172, 174 - 255, 8211 - 8212, 8216 - 8217,
8220 - 8221, 8226, 8230, 8592 - 8595, 8722, 8776, 8804 - 8805, 9632, 9650, 9654, 9660, 9670`:
ASCII printable, Latin-1 Supplement, and exactly the non-ASCII punctuation and symbols that can reach
a TMP surface in this project. The extended list is not guesswork — every C# string literal under
`Assets/Bellwrought/Scripts` and every string in `Assets/Bellwrought/Data/**/*.json` was scanned for
characters above U+007E, which produced § ° × – — → ≈ ≤ ≥ ▶ ❚, and the dashes/quotes/bullet/ellipsis
and arrows the UI copy and prompt rows use were added around that.

Two deliberate exclusions:

* **U+00AD soft hyphen** — a zero-width formatting control that is never rasterised, and which Inter
  does not map at all. Including it would have made the generator fail on a character that has no glyph
  by design.
* **U+275A ❚** — used by `Diagnostics/FrameLab.cs`, and absent from *both* faces. It is drawn through
  `OnGUI` (IMGUI, built-in font), not TMP, so it is unaffected by this atlas. Noted as a risk below in
  case FrameLab is ever ported to TMP.

**Idempotence.** The recipe (source GUID, character sequence, padding, render mode, feature flag) is
stored in the font asset's own `creationSettings`, and a regeneration whose recipe and character count
already match is skipped. Verified by running the generator a second time: it reported *up to date* for
both faces and the `.asset` **and `.meta` files were byte-identical**, so repeated
`regenerate_unity_content.ps1` runs produce no diff and the GUIDs the HUD prefab references stay put.

One caveat, measured rather than assumed: each font asset grew by exactly 14 bytes between its first
write and its first re-import, because TMP fills in the lazily-computed face metrics (`m_CapLine`,
`m_MeanLine`) the first time it reads a font asset back. That is a one-time settle, not per-run churn —
a subsequent `-Only HudPrefab` run left both font assets and `Hud.prefab` byte-identical. The files
committed here are the settled ones.

## 3. HUD wiring

`HudPrefabGenerator` now resolves two faces (`PresentationEditorPaths.DisplayFont()` / `BodyFont()`,
new) and assigns each text surface the face its role calls for. Measured off the built
`Prefabs/UI/Hud.prefab`, not claimed:

| Surface | Face | Size | Style |
|---|---|---|---|
| `TargetName` (boss / target name) | **Alegreya SC** | 34 (was 32; A5 §7.4 type scale) | regular |
| `RiposteLabel` | Inter | 30 (was 26) | bold |
| `Caption` | Inter | 32 | regular |
| `TollValue` | Inter | 26 | regular |
| `WeaponLabel` | Inter | 24 | regular |
| `Glyph` (prompt) | Inter | 28 | bold |
| `Verb` (prompt) | Inter | 24 | regular |

Seven surfaces, no duplicates, none still on TMP's LiberationSans default. Bold is TMP's SDF-synthesised
weight from the Regular atlas, which is why no second Inter face is baked.

**Cycle-2 defect 5 — the doubled label.** It was real and it was arithmetic, not a rendering fluke:
the target name sat at `Target` (anchored −96 from the top) + `TargetName` (−20, pivot centred) → centre
row **116**; the riposte panel sat at `Riposte` (−104) + `RiposteLabel` (−12, pivot centred) → centre row
**116**, both centred on x = 960. The boss name and the punish announcement were drawn through each
other for the whole Break window, which is exactly what the critics filmed.

The riposte panel now hangs on its own anchor at `RiposteTop = TargetBarTop + BreakBarOffset +
BreakBarHeight + MinLabelRowGap` = 200, and the two are told apart by typeface as well as by position —
the name is the serif display face, the announcement is the body face in bold, so they cannot read as
one string even at a glance. Rows measured from the built prefab:

```
HealthBack        width 420   rows  96 .. 110
StaminaBack       width 380   rows 118 .. 130
TargetName        (Alegreya)  rows  96 .. 136
TargetHealthBack  width 800   rows 140 .. 158
BreakBack         width 700   rows 166 .. 176
RiposteLabel      (Inter b)   rows 200 .. 230      <- 64 px clear of the name, 24 px clear of the Break bar
RiposteBack       width 420   rows 234 .. 242
health-row gap: 30 px (minimum 24)               Break bar off the stamina row: true
```

The generator now fails the content run if either invariant breaks (health-row gap, and name-to-punish
row gap), the same way it already did for the health rows.

## 4. Tests

`Tests/EditMode/Presentation/HudLayoutAndTollTests.cs` — the eight existing tests are untouched and
their inputs unchanged; five added:

| Test | What it proves |
|---|---|
| `TargetNameAndPunishLabelAreOnSeparateRows` | From the layout constants: the punish row starts below the name row with ≥ `MinLabelRowGap` clearance, and also clears the Break bar it announces. Pins cycle-2 defect 5 at its source. |
| `TargetNameAndRiposteLabelOccupyDifferentRowsInTheBuiltPrefab` | The same separation measured off the serialized `Hud.prefab` by walking the top-anchored rect chain — so an edit that changes the prefab without changing the constants still fails. |
| `GeneratedFontAssetsAreTheLicensedFamiliesNotTheTmpDefault` | Each font asset reports the family it claims (`Alegreya SC` / `Inter`), is **not** `Liberation Sans`, is `AtlasPopulationMode.Static`, has exactly one atlas texture, holds all 211 characters, and has glyphs for a spot-check spanning space, a capital, a digit, a Latin-1 accent, an em dash, an arrow and a diamond. |
| `HudTextUsesTheDisplayFaceForNamesAndTheBodyFaceForEverythingElse` | Every `TextMeshProUGUI` in the prefab has a font; none is the TMP default; `TargetName` is the display face and everything else the body face; and `TargetName` occurs **exactly once** (the "drawn twice" half of the defect). |
| `EveryFontShipsItsOpenFontLicenceBesideIt` | Both `OFL.txt` files import as TextAssets, contain the SIL Open Font License text and a copyright line, and both source TTFs import as Fonts. A face without its licence is a licensing defect, so it fails the suite. |

I did **not** run NUnit — `run_editmode_tests.ps1` is outside the one Unity use this task was given, and
root runs tests per WAVE_B_RULES §4. Instead every fact these assertions read was verified directly off
the serialized assets and prefab by an offline reader (§5); all 30 checks pass. The assemblies compile.

## 5. Evidence

| Artefact | What it proves |
|---|---|
| `Logs/offline/b10/Bellwrought.Presentation.Editor_compile.log` | new generator + HUD changes: `errors 0 warnings 0` under `-WarnAsError` |
| `Logs/offline/b10/Bellwrought.Tests.EditMode.Presentation_compile.log` | the extended test file compiles clean |
| `Logs/compile_offline_20260906-190130.log` | `-Assembly All -WarnAsError`: **33 assemblies, 0 errors, 0 warnings** — nothing else in the project broke |
| `Logs/offline/b10/content-report_fonts.json` + `Logs/regenerate_unity_content_unity_20260906-185617.log` | `FontAssets` ran: 2 items, 0 errors, 0 warnings — *Inter, 211 glyphs, 1024x1024 SDFAA atlas, point size 78, padding 9, static* and *Alegreya SC … point size 90 …* |
| `Logs/offline/b10/content-report_fonts_rerun.json` + `Logs/regenerate_unity_content_unity_20260906-190307.log` | second run reports *up to date* for both; assets and `.meta` byte-identical (idempotence, stable GUIDs) |
| `Logs/offline/b10/content-report_hud.json` + `Logs/regenerate_unity_content_unity_20260906-185658.log` | `HudPrefab` ran: *40 rects; TextMeshPro backend; name face Alegreya SC, body face Inter; health rows 30 px apart; name and punish rows 64 px apart; Break bar under the target bar; 8 authored icons* |
| Offline prefab reader (scratchpad, `inspect_hud.py`) | the per-surface face/size/style table and the row measurements in §3, read out of the prefab YAML independently of the generator's own claim; **no duplicate text objects** |
| Offline asset reader (scratchpad, `check_test_assumptions.py`) | 30/30 checks: family names, Static population, single atlas, 211-character table equal to the expected set, non-readable atlas, spot-check glyphs, licence text present |
| Atlas PNGs decoded from the `.asset` files (scratchpad, `dump_atlas.py`) | the atlases are **not blank** — 63.5 % / 62.9 % non-zero coverage, and visual inspection shows Alegreya SC's small capitals and Inter's true lowercase, both with the accented Latin-1 range, arrows, geometric marks, currency and punctuation rendered |
| `fontTools` verification (scratchpad, `verify_fonts.py`, `coverage.py`) | the downloaded files are valid static TTFs with the expected family/version and full coverage of the required set |

## 6. Final report

```
Result: COMPLETE

Work completed:
The HUD is set in its intended typefaces. Alegreya SC carries the boss/target name; Inter carries every
number, label, prompt and caption. Both are OFL-1.1 files in the repo with their licences beside them,
and both TMP SDF atlases are produced by a content generator, so a fresh clone rebuilds them from the
TTFs rather than trusting a binary someone made by hand in the Font Asset Creator. The cycle-2 defect
where the boss name and the RIPOSTE announcement were drawn on the same row is fixed at the geometry:
the punish panel has its own anchor 64 px below the name and 24 px below the Break bar, and the two
labels are now different typefaces as well as different rows. The HUD's earlier guarantees are intact
and still measured: health rows 30 px apart, Break bar off the stamina row, Toll ring untouched.

Files changed:
Assets/Bellwrought/Art/Fonts/AlegreyaSC/AlegreyaSC-Regular.ttf                 new (OFL-1.1, third party)
Assets/Bellwrought/Art/Fonts/AlegreyaSC/OFL.txt                                new (licence)
Assets/Bellwrought/Art/Fonts/AlegreyaSC/AlegreyaSC-Regular SDF.asset           new (generated)
Assets/Bellwrought/Art/Fonts/Inter/Inter-Regular.ttf                           new (OFL-1.1, third party)
Assets/Bellwrought/Art/Fonts/Inter/OFL.txt                                     new (licence)
Assets/Bellwrought/Art/Fonts/Inter/Inter-Regular SDF.asset                     new (generated)
  (+ the .meta files Unity generated for the above and for the two new folders)
Assets/Bellwrought/Scripts/UI/Editor/FontAssetGenerator.cs                     new
Assets/Bellwrought/Scripts/UI/Editor/HudPrefabGenerator.cs                     modified
Assets/Bellwrought/Scripts/UI/Editor/PresentationEditorPaths.cs                modified (DisplayFont/BodyFont)
Assets/Bellwrought/Scripts/UI/Hud/HudText.cs                                   modified (stale header comment)
Assets/Bellwrought/Prefabs/UI/Hud.prefab                                       modified (regenerated)
Assets/Bellwrought/Tests/EditMode/Presentation/HudLayoutAndTollTests.cs        modified (+5 tests)
Docs/ASSET_MANIFEST.md                                                         modified (both font rows + exception note)
Docs/ASSET_MANIFEST.json                                                       modified (font.ui.display, font.ui.body)
Docs/WaveB/B10_fonts_report.md                                                 new

Commands run:
curl (6 downloads listed in §1) — http 200
uv run --python 3.13 --with fonttools python verify_fonts.py / coverage.py — fonts valid, coverage complete
powershell -File Tools\compile_offline.ps1 -Assembly Bellwrought.Presentation.Editor -OutDir C:\PFS\projects\bellwrought\Logs\offline\b10 -WarnAsError — exit 0
powershell -File Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Presentation -OutDir C:\PFS\projects\bellwrought\Logs\offline\b10 -WarnAsError — exit 0
powershell -File Tools\compile_offline.ps1 -Assembly All -OutDir C:\PFS\projects\bellwrought\Logs\offline\b10 -WarnAsError — exit 0, 33 assemblies, 0 errors, 0 warnings
powershell -File Tools\regenerate_unity_content.ps1 -Only FontAssets  — exit 0 (twice: build, then idempotence re-run)
powershell -File Tools\regenerate_unity_content.ps1 -Only HudPrefab   — exit 0 (twice: build, then idempotence re-run)
python inspect_hud.py / check_test_assumptions.py / dump_atlas.py (scratchpad readers) — exit 0

Evidence: see §5.

Remaining risks:
1. I did not run NUnit. The five new tests compile and every fact they assert was verified directly off
   the serialized assets and prefab (30/30 offline checks), but the suite has not been executed. Root
   should run run_editmode_tests.ps1 -Filter HudLayoutAndTollTests.
2. I ran Unity four times (regenerate -Only FontAssets twice, -Only HudPrefab twice) under the explicit
   allowance in this task; the second run of each was the idempotence check. -Only runs a single named
   generator, so no other agent's generated content was touched; Hud.prefab was rewritten because that is
   where the fonts had to land. WAVE_B_RULES §2 otherwise forbids running Unity, so this is called out
   rather than buried. Unity was not running when I started (no Temp/UnityLockfile, no Unity.exe process).
3. The licences travel with the repository, not yet with the build. There is no Credits screen and no
   Third Party Notices.md, so an unreferenced OFL.txt under Assets/ is not copied into a player build.
   SHARED_CONTRACTS §13 and D-015 both require the notice to ship. A release built today would be out of
   OFL compliance. Recorded as R-B10-1 in ASSET_MANIFEST.md. Owner: root.
4. No pixels were looked at in a running game. I verified the atlases by decoding them out of the .asset
   files and looking at the images, and verified the bindings and rows by reading the prefab — but nobody
   has yet seen Alegreya SC on a boss bar in a capture. The strongest claim I can make is "compiles,
   generates, binds, and measures correctly".
5. Font features (kerning) are off, by the measurement in §2. Short HUD strings at 24-34 px will not show
   it; a large title treatment might. Reversible by one constant, at ~20 MB of committed text per face.
6. U+275A, used by FrameLab's OnGUI overlay, exists in neither face. Harmless today (IMGUI uses the
   built-in font); it would become a missing-glyph box if FrameLab is ported to TMP.
7. Only the Regular weight of each family is in the repo. A title treatment or move list wanting Bold /
   SemiBold needs a second download, which is a licence-clean two-minute job at the same URLs.
8. Docs/ASSET_MANIFEST.md and .json are root-owned under WAVE_B_RULES §1; I edited them because this task
   explicitly required the manifest rows. The JSON edit uses the same replace-by-id, keep-sorted semantics
   as bw_export.upsert_entry, and I verified the four pre-existing rows are byte-identical afterwards, so a
   later rebuild_art.ps1 run will leave the font rows alone.

Shared-contract change requested:
1. SHARED_CONTRACTS §15 — add to B6's row (or a new B10 row): `Assets/Bellwrought/Art/Fonts/**` is
   presentation-owned, alongside Prefabs/UI and Art/VFX. Exact text:
   "B6 Presentation/Combat-QA | ... , `Prefabs/UI`, `Art/Fonts` (OFL text faces + generated TMP SDF
   assets), `Audio/**`, `Art/VFX`, ..."
2. Create `Third Party Notices.md` at the repository root and reference it from the Credits screen when
   one exists, closing R-B10-1. Exact text for the font section:
   "## Fonts
    ### Alegreya SC
    Copyright 2011 The Alegreya Project Authors (https://github.com/huertatipografica/Alegreya).
    Licensed under the SIL Open Font License, Version 1.1. Full licence:
    Assets/Bellwrought/Art/Fonts/AlegreyaSC/OFL.txt
    ### Inter
    Copyright 2020 The Inter Project Authors (https://github.com/rsms/inter).
    Licensed under the SIL Open Font License, Version 1.1. Full licence:
    Assets/Bellwrought/Art/Fonts/Inter/OFL.txt"
   The same two paragraphs must reach the player through the Credits screen, not only the repository.
3. `Assets/TextMesh Pro/Resources/TMP Settings.asset` still names `LiberationSans SDF` as the project
   default font asset. Every HUD surface has an explicit face so nothing renders in it today, but any
   future TextMeshPro object created without one would silently get the wrong typeface. Root (or whoever
   owns that file) should point `m_defaultFontAsset` at
   `Assets/Bellwrought/Art/Fonts/Inter/Inter-Regular SDF.asset`.
4. D-015 records the Inter copyright as "Copyright (c) 2016 The Inter Project Authors". The file that
   actually ships says "Copyright 2020 The Inter Project Authors (https://github.com/rsms/inter)".
   Update D-015 and A5 §7.3 to the 2020 line so the notice we publish matches the file we ship.
```
