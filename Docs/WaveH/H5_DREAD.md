# H5_DREAD — the frame, as settings

Wave H lane H5, 2026-09-22. Subject: `SOULSLIKE_SPEC.md` §7 ("Why it is not dark and dreary") and its acceptance
criterion §10 #8. Base commit `bb49f1f`.

> "I want ... that real dark dreary weight." — Joel

Every value below carries its source and its predicted effect. Where a number departs from
`RESEARCH_atmosphere.md` it says **DEPARTURE** and says why, because that document's own §10 warns that "all URP
numeric targets in that document are the lane's inference, never documentation" and asks to be argued with.

**I have not seen a single frame I produced.** Everything called "predicted" below is arithmetic through Unity's
published colour pipeline, not a measurement. The instrument that settles it is in this lane
(`AtmosphereEvidence.Measure`, §8) and it can fail.

---

## 0. One correction to the audit, and it changes the diagnosis

`AUDIT_atmosphere.md` §1.5 and `SOULSLIKE_SPEC.md` §7 both say the arena "falls through to the stock
`DefaultVolumeProfile`, which *actively forces* Tonemapping = None and Bloom = 0", and §2 item 6 calls
`SampleSceneProfile.asset` dead — "not referenced by any scene, renderer or global setting".

**There is a third default layer nobody looked at, and `SampleSceneProfile` is wired into it.**

```
UniversalRenderPipeline.cs:268   VolumeManager.instance.Initialize(defaultVolumeProfileSettings.volumeProfile,
                                                                   asset.volumeProfile)
VolumeManager.cs:559-561         ApplyDefaultProfile(globalDefaultProfile);   // global default first
                                 ApplyDefaultProfile(qualityDefaultProfile);  // QUALITY default second
UniversalRenderPipelineAsset.cs:1597   "A volume profile that can be used to override global default volume profile
                                        values … per quality level without having to place global volumes in scenes."
```

`PC_RPAsset.asset:95` pointed `m_VolumeProfile` at `Assets/Bellwrought/Settings/SampleSceneProfile.asset` — Unity's
URP template sample. It is live in every scene in the game, it overrides the global default, and it carries:

| override | value | consequence |
|---|---|---|
| Tonemapping | **Neutral** | the arena was **never** untonemapped |
| Bloom | threshold **1.0**, intensity 0.25, HQ filtering on | D-016 requires threshold ≥ 1.2 |
| **Vignette** | **intensity 0.2, active** | nobody in this repository authored a vignette |

So the shipped frame has had a vignette in it the whole time, and `RESEARCH_atmosphere.md` §11 lists vignette first
among the things FromSoftware had available in licensed middleware and deliberately did not use. It was invisible
because the asset carrying it is named after a Unity sample and because a grep for `sharedProfile` cannot see it.

It also means the 22 stills H-A2 measured were rendered **through** a Neutral tonemapper and a 0.2 vignette. The
corner darkening in those percentiles is partly the vignette.

**Second correction, in the other direction.** "The game currently ships with no anti-aliasing of any kind" is true
of the serialized asset and of the edit-mode stills, and false of a running player:
`SettingsData.display.antiAliasing = 2` → `DisplayPlan.MsaaFor(2) = 4` → `UnityDisplayBackend.ApplyGraphics` writes
`urp.msaaSampleCount = 4` at runtime. The asset said 1 and the game did 4.

---

## 1. What I changed, and what it should do

### 1.1 The arena gets a `Volume` — `Settings/CourtyardVolumeProfile.asset`

Authored by `AtmosphereGenerator` (`[ContentGenerator(215)]`), installed on a global `Volume` (priority 0, weight 1)
by `MorrowfangArenaSceneGenerator.BuildPostProcess`.

| override | value | source | effect |
|---|---|---|---|
| Tonemapping | **Neutral** | D-016; RESEARCH §1.1 (ACES "crushes the toe … exactly the black-not-dark artefact") | roll-off for the >1.0 sky; **costs ~10 bytes at the top of existing content** (wax band 167 → 157) |
| Bloom | threshold **1.25**, intensity **0.22**, scatter **0.72**, HQ on, lens dirt 0 | D-016 (≥ 1.2); RESEARCH §1.1 ranges 1.0–1.3 / 0.15–0.35 / 0.72 | only the sky glow exceeds it (pre-tonemap max channel 1.44) |
| Color Adjustments → Post Exposure | 0 | RESEARCH §1.1 | exposure stays in the lights |
| Color Adjustments → Contrast | **0** | **DEPARTURE** (research: −12) | see below |
| Color Adjustments → Saturation | **−8** | **DEPARTURE** (research: −38) | see below |
| Color Adjustments → Color Filter | **white** | **DEPARTURE** (research: `#FFF2E4` warm) | see below |
| White Balance | temperature **−4**, tint **+2** | **DEPARTURE** on temperature (research: +8 interior) | widens the hue histogram toward the 210° bin |
| Shadows-Midtones-Highlights | shadows (0.98, 1.00, 1.06, **+0.015**); midtones identity; highlights (1.06, 1.00, 0.94, 0) | RESEARCH §1.1, §3.3 | cool shadows, warm highlights, ~+6 % gain in the deepest zone |
| SMH zone limits | shadows 0 → **0.035**; highlights **0.16** → **0.42** | **DEPARTURE** (research: 0–0.28 and 0.55–1.0) | see below |
| Vignette / Chromatic Aberration / Film Grain / Lens Distortion | **0, authored, override ON** | RESEARCH §11 | states the restraint instead of inheriting it |
| Depth of Field / Motion Blur | **off** | RESEARCH §12 ("skip DoF for a vertical slice") | fog already does the far-plane work; URP motion blur is camera-only |

**Why contrast is 0 and not −12.** DS3 ships a compressed-range image and the research reads it correctly. Ours is
*already* flatter than DS3's target — 95 % of the frame inside a 32-byte band — so negative contrast spends range we
do not have and moves us away from §10 #8. Positive contrast is refused for a harder reason: URP pivots contrast
around ACEScc mid-grey (linear ≈ 0.41) and our median pixel is linear 0.078, so **any** positive value darkens the
median, and the brief forbids making the game darker.

**Why saturation is −8 and not −38.** The research derives −38 from a measured Dark Souls palette whose midtones
peak at S 35–37 %. H-A2 measured our frame's mean HSV saturation at **0.34–0.43** — already on that target. The
defect is hue *monotony* (96–99 % of saturated pixels in the 20–40° band), which saturation cannot fix and which
−38 would turn into grey-orange mush. −8 trims the p95 (0.71) without moving the mean off target.

**Why the colour filter is white and the white balance pulls cool.** The frame is 96 % orange. Adding warmth spends
a budget that is already overspent. Both are small and reversible; neither is a taste claim about the fiction.

**Why the SMH zone limits moved.** This is the row the research calls "the single most important", and its stock
limits are useless on this content. The URP maths, read out of the package (`ColorUtils.PrepareShadowsMidtones-
Highlights`, `Shaders/PostProcessing/LutBuilderHdr.shader:124-131`): the trackball xyz are gamma→linear converted,
the lightness slider `w` is added to each channel after being ×4 when positive, and the result **multiplies** the
colour inside a zone selected by `smoothstep` over the **linear** luminance. Against our measured linear-Y
distribution (p5 0.0077, p50 0.078, p95 0.115, brightest lit surface 0.39), a shadow zone ending at 0.28 covers
essentially the whole image and a highlight zone starting at 0.55 covers nothing at all — the three zones would be
one zone. 0.035 / 0.16–0.42 lands them where this room's content actually is.

Because SMH is multiplicative it cannot lift a true black, which is what makes it safe here.

### 1.2 The project-wide floor — `Settings/DefaultVolumeProfile.asset`

| change | from | to | why |
|---|---|---|---|
| Tonemapping mode | 0 = None | **1 = Neutral** | D-016. A room that forgets to author a `Volume` must not render untonemapped. |
| Bloom threshold | 0.9 | **1.2** | D-016's floor, enforced rather than aspirational. |
| Bloom intensity | 0 | 0 (unchanged) | bloom stays a room's decision. |

### 1.3 The pipeline assets

| file | field | from | to | why |
|---|---|---|---|---|
| `PC_RPAsset.asset` | `m_VolumeProfile` | `SampleSceneProfile` | `{fileID: 0}` | §0 — kills the unauthored vignette and the 1.0 bloom threshold |
| `Mobile_RPAsset.asset` | `m_VolumeProfile` | `SampleSceneProfile` | `{fileID: 0}` | same |
| `PC_RPAsset.asset` | `m_ColorGradingMode` | 0 = LDR | **1 = HDR** | LDR grading `saturate()`s the input before the LUT; it would clip the >1.0 sky glow flat instead of rolling it off. `SOULSLIKE_SPEC` §7 names this lever. |
| `PC_RPAsset.asset` | `m_MSAA` | 1 | **4** | makes the asset agree with what the shipped default user setting already applies at runtime |

### 1.4 Fog — the largest unpulled lever, and the reason this file exists

`SkyGenerator.ApplySky` wrote `RenderSettings.fog = false` on **every regenerate**, which is why `m_Fog: 0` is in
every scene in the project sitting on Unity's untouched 50 % grey. It now calls `ApplyFog(room)`.

| setting | Courtyard | Cloister | source |
|---|---|---|---|
| mode | `ExponentialSquared` | same | RESEARCH §1.3 — "less fog at close range, but it increases quicker" |
| density | **0.018** | **0.016** | derived from **our** distances (see caveat) |
| colour | `(0.360, 0.322, 0.276)` = byte (92, 82, 70), luma **84**, S 0.23 | `(0.345, 0.315, 0.282)` | RESEARCH §1.3/§4.3 relationship, solved against this repo's own backdrop rule |

Exp² blend `1 − exp(−(d·density)²)` at this arena's real distances:

| distance | blend | what is there |
|---|---|---|
| 4 m | **0.5 %** | melee range — untouched |
| 12.5 m | 4.9 % | the arena rim |
| 25 m | 18.3 % | wall to opposite wall |
| 50 m | 55.5 % | the shadow distance |
| 88 m | **91.9 %** | the bell-city ring |

**The fog colour is solved against two rules at once, not copied.** DS3's own fog is (205, 183, 172) — a *light*
warm grey. Copying that brightness lifts the 88 m skyline to luma byte 102 against an arena wall that fogs to 95,
which **inverts** the depth order `SkyGenerator`'s own header exists to protect ("a backdrop mass … must stay darker
than every wall in the room so the room reads in front of it"). The chosen value keeps both:

```
sky horizon band (at _Exposure 1.35)   bytes (88, 66, 34)   luma 70   S 0.61
fog                                    bytes (92, 82, 70)   luma 84   S 0.23   <- one step lighter, far less saturated
88 m skyline, 92 % fogged              luma 83   (was 22)             <- 5.3:1 against the sky becomes 1.30:1
arena wall at 25 m, 18 % fogged        luma 92   (was 93)             <- still 9 bytes above the skyline
```

### 1.5 The sky's one highlight

Grading cannot invent a value that was never written, and the arena's brightest authored albedo (the wax band,
linear 0.475) cannot exceed 1.0 under any light rig. The one element in this room allowed to be brighter than white
is the sky at the key light's own bearing — DS3 blooms "the sky through a window" and nothing else `[CAPTURE]`.

| `m_sky_courtyard.mat` | from | to |
|---|---|---|
| `_GlowColor` | (0.460, 0.285, 0.086) — byte (117, 73, 22), S 0.81 | **(1.00, 0.86, 0.62)** |
| `_GlowTightness` | 4.5 | **7.0** |
| `_GlowHeight` | 0.24 | **0.17** |
| `_Exposure` | 1.0 | **1.35** |
| zenith / horizon / ground | unchanged | unchanged (lifted proportionally by `_Exposure`) |

The glow got **hotter and narrower at the same time**: `alignment^7` halves by 25° off the bearing and quarters by
35°, and `_GlowHeight` 0.17 halves the band by ~10° of elevation. Predicted peak, per channel through the Neutral
curve: **bytes (224, 209, 170), luma byte 210**, pre-tonemap max channel 1.44 (so it blooms at threshold 1.25).
**0.85 % of the sky hemisphere** exceeds luma byte 192 — computed by integrating the shader's own expression over
elevation and azimuth.

It is also **less saturated than what it replaces**: S 0.24 after the tone curve against the old glow's 0.81, and
against the frame's own mean of 0.36. The brightest thing in the room becomes the least saturated thing in it, which
is the shape of the measured Dark Souls palette (15 % darks → 37 % midtones → **9 % highlight**, RESEARCH §2.1) and
the opposite of what an ACES shoulder would do.

`_Exposure` raises no surface's irradiance by one photon: ambient is `AmbientMode.Flat` and authored. The sky is a
picture, as `SkyGenerator` already argued.

### 1.6 The cast shadow — the one lighting number

`shadowStrength` 0.62 → **0.82**. Nothing else in the rig moves (key 1.15 warm at 46°, cool fill 0.46, cool rim
0.32, flat ambient (0.272, 0.274, 0.292), key:fill 4.50:1 — all out of scope and all fine).

| strength | shadowed floor irradiance | ratio | floor byte lit → shadow |
|---|---|---|---|
| 0.62 (shipped) | 0.405 | 2.02 : 1 | 66 → 46 |
| 0.75 (research §1.2) | 0.318 | 2.57 : 1 | 66 → 40 |
| **0.82 (here)** | **0.272** | **3.01 : 1** | **66 → 37** |
| 1.00 | 0.152 | 5.38 : 1 | 66 → 26 |

RESEARCH §3.3 recommends 2.5 : 1 to 4 : 1 and "never exceed ~6 : 1"; 0.75 sits on the bottom edge of its own band.
1.0 is refused for the reason that section is written about: a shadow term that multiplies to zero is how "dark"
becomes "black", which is the bug Wave E chased and the subject of D-016's own amendment. At 0.82 a shadowed floor
pixel still receives 18 % of the key plus all of the fill, rim and ambient.

### 1.7 Anti-aliasing and dithering

Camera (arena instance): `antialiasing = SMAA`, quality High, `dithering = true`. MSAA stays where the user
setting puts it (4).

**SMAA and not "just turn MSAA on"**, because MSAA cannot touch the thing in this frame that is actually aliased:
D-016's outline is a full-screen depth/normal edge pass injected after opaques (`PC_Renderer.asset`, 1.4 px fixed at
1080p), drawn into a resolved single-sample target. MSAA alone leaves smooth geometry carrying a hard-edged line,
which reads worse than neither. DS3's own AA is an FXAA toggle and no AA pass appeared in the frame capture at all
(RESEARCH §9); SMAA is that budget, with no temporal history to ghost a boss through a phase transition.

Dithering is the cheap one nobody lists: a large smooth three-stop gradient sky plus fog across the far half of the
frame is two textbook cases of 8-bit banding, and dithering costs a noise fetch.

### 1.8 The phase-two beat, which was a comment

`MorrowfangArenaSceneGenerator.cs:542` claimed "enabled by presentation at the phase transition" on
`FillLight_Phase2`, and `:465` the same for `Bell_Crack_Phase2`. A grep of every runtime assembly for those names
returned nothing. `MASTER_PROMPT` §16.6 requires the phase change to alter the lighting.

`Scripts/UI/Transition/ArenaPhaseDressing.cs` (`Bellwrought.Presentation`) now does it, wired by the generator to
the exact objects the generator authored. On `PhaseTransitionStarted(phase ≥ 2)` it ramps over 1.1 s of real time;
on `BossStateChanged → Dormant` (what `ResetEncounter` produces) it reverts, because the arena retries **in place**
and nothing else would put the room back.

**It is not "turn a light on".** The amber fill comes up to 0.55 while the cool fill goes down 0.46 → 0.30 on the
same ramp, so total irradiance stays within a few percent and what changes is the room's **colour**. Phase two is
warmer, not brighter — which is the only version of this that does not violate "do not make it darker (or brighter)
to create mood", and the only one that does not give the boss a second shadow (RESEARCH §7).

### 1.9 The death screen

`DeathScreenRequested` is published by `CombatResolver.cs:748` on the authored schedule and had **one** subscriber
project-wide: the audio binder. In a soulslike the genre's signature moment was a beep.

`Scripts/UI/Transition/DeathCard.cs` + a `DeathCard` root in Bootstrap (built by `BootstrapMenuGenerator`, beside
`SceneCurtain`, which is where the driver lives and what survives an in-place retry).

| property | value | source |
|---|---|---|
| line | **THE BELL DOES NOT ANSWER** | `MASTER_PROMPT` §12.12 step 5, §23.6; already the doc comment on the event |
| face / size | display face, 72 pt, spacing 14 | the only other 72 pt in the project is the title wordmark |
| fade in / hold / fade out | 0.30 / 1.60 / 0.40 s = **2.30 s** | the DS3 card holds ≈ 2.3 s (RESEARCH §6.4) |
| scrim | `(0.062, 0.058, 0.055)` = **6.1 % sRGB**, peak alpha 0.82 | RESEARCH §8 and §2.2 — an Overlay canvas composites *after* post, so no Volume touches it; author its darkest value at the 5.5–8.6 % floor rather than at `#000000` |
| canvas order | **90** — above the HUD (10), **below** the menu stack (100) | a card that can cover the pause menu can trap a player |
| detail line | "phase N" | see §9: there is no attack-id → name registry reachable from Presentation |

**It is not the §23.6 action menu.** Retry / Practice Phase / Change Weapon / Return to Cloister / Settings needs
the arena's retry to be a player decision rather than a 1.5 s timer — see §9.

---

## 2. Predicted effect on the histogram

Through Unity's published pipeline (sRGB↔linear, URP's `NeutralTonemap`, Exp² fog in linear), **not measured**:

| surface | distance | before | after |
|---|---|---|---|
| floor stone, lit | 4 m | byte 66 | byte **68** |
| floor stone, in the key's shadow | 4 m | byte 46 | byte **38** |
| wall, lit | 8 m | byte 90 | byte **92** |
| wall, far side | 25 m | byte 90 | byte **91** |
| brass inlay | 6 m | byte 104 | byte **106** |
| brass bell | 14 m | byte 126 | byte **123** |
| wax band (brightest lit surface) | 12 m | byte 167 | byte **157** |
| **backdrop silhouette** | 88 m | **byte 22** | **byte 83** |
| **sky glow core** | — | byte 117 max channel | **byte 210 luma, 224 peak channel** |

Reading it:

- **The big move is the skyline**, ~12 % of the frame jumping 61 bytes. That is what breaks "95 % under byte 94",
  and it is the half of the criterion that fog owns.
- **The playable space barely moves** (+1 to +2 bytes), which is the intent: fog is a depth cue, not a wash.
- **The shadow deepens** 46 → 38 while the median rises. Net mean luma goes **up**, not down.
- **Neutral tonemapping costs ~10 bytes at the top** of the existing content (wax 167 → 157). That is real and it is
  the price of a tone curve on material that never exceeds 1.0. The sky glow is what pays it back.
- The highlight population is **directional by construction** — a still shot away from bearing 25° will not contain
  the glow. That is why the gate in §8 pools every frame rather than judging each one.

Worth recording: the criterion's first half was *already* marginally true. H-A2 measured `luma max 207.8` on two
frames while reporting "0 % above 192" — those are specular glints on the 80 %-metallic bell, real but under 0.05 %
of pixels. The binding half has always been "not 95 % under byte 94".

---

## 3. What I did not touch, on purpose

The lighting rig (out of scope, `SOULSLIKE_SPEC` §11) apart from the one shadow-strength number §7 named. The HUD
(`Scripts/UI/Hud*` is another lane's). Ambient. The skybox shader. The outline feature. The camera profiles. The
arena geometry. Hit-stop, shake, zoom. No particle emitter was added — D-016 budgets ≤ 3 per arena and the arena
still uses **0**, which stays a deliberate absence rather than an oversight.

Nothing from `RESEARCH_atmosphere.md` §11 was added. Vignette, chromatic aberration, film grain and lens distortion
are now authored **at zero with override ON**, which is stronger than omitting them: a profile that does not mention
Vignette inherits whatever the layer beneath it holds, and the layer beneath it is exactly what shipped a 0.2
vignette nobody authored.

---

## 4. Honest caveats carried forward from my own reference

- **The black-point target (5.5–8.6 % sRGB floor) rests on three indirect signals and zero direct measurements.** I
  used its *direction* (lift, do not crush) and did not treat its magnitude as spec. The only place I used the number
  itself is the death card's scrim, where it is a UI colour I control exactly.
- **`Fog-Dist = 22.8` has no stated unit**, so it calibrated nothing. 0.018 is derived from **our** 12.5 m rim and
  88 m backdrop, and the derivation is in §1.4 where it can be checked.
- **The DS3 specular channel-order reading may be a tutorial typo.** I did not act on the warm/cool specular finding
  at all — no light colour changed.
- **The audit's percentiles come from an LDR edit-mode render target**, not the game's HDR swapchain. `m_Color-
  GradingMode: 0` was one of the levers and is now HDR, so **the next capture is not strictly comparable to the
  last one.** Root should expect a step change that is partly the measurement.
- **The hub was never measured.** Its fog is deliberately the gentler of the two and exists so the two rooms do not
  disagree about whether air exists.

---

## 5. Repo health: `Docs/CAPTURE_INDEX.md`

**55,669,174 bytes → 8,317 bytes. All 18 data rows preserved. Fixed, not removed.**

Only two of the file's 26 lines were corrupt: line 1 (29.9 MB) and line 4 (25.7 MB). Each was a short intact prefix,
a multi-megabyte mojibake blob, and a short intact suffix. The blobs were recursively re-encoded copies of exactly
two characters — an em dash and a `≤` — so the intended text was recoverable rather than guessable.

**Root cause, in `Tools/_common.ps1`:**

```powershell
Write-Utf8NoBom  ->  [System.IO.File]::WriteAllText($Path, $Content, UTF8Encoding($false))   # UTF-8, no BOM
Update-BellwroughtCaptureIndex  ->  Get-Content -LiteralPath $IndexPath                      # no -Encoding
```

Windows PowerShell 5.1's `Get-Content` defaults to the **ANSI codepage** on a BOM-less file. So every capture read
the preamble as Windows-1252, each non-ASCII character became its UTF-8 bytes re-read as separate characters, and
those were written back as UTF-8 — about 2.4× more bytes for the same character, every run. Roughly twenty captures
gets you 55.7 MB. Both non-ASCII characters in the preamble were caught in the loop; everything else in the file is
ASCII, which is exactly why only two lines were affected.

**Two fixes, belt and braces:**

1. The repaired preamble is **pure ASCII** (`-` and `<=`), asserted byte-by-byte at repair time. A pure-ASCII round
   trip through the wrong codepage is lossless, so the loop cannot restart even if fix 2 is lost.
2. `Get-Content -LiteralPath $IndexPath -Encoding UTF8` in `Update-BellwroughtCaptureIndex`, with the diagnosis in a
   comment above it. **This is the one edit outside the file list in my brief**, made because repairing the file
   while leaving the generator that ate it in place is not a fix. Flagged for root to reassign if that is wrong.

**What this does not do:** the 55.7 MB blob is still in git history. Every clone still pays for it on `git clone`.
Removing it needs a history rewrite (`git filter-repo`) and a force-push, which is root's decision, not mine.

---

## 6. Tests

`Assets/Bellwrought/Tests/EditMode/Rendering/ArenaAtmosphereAssetTests.cs` — 9 tests, category `H5`.

They read the committed YAML **as text** and assert what is in it. They deliberately do not reference the
generator's constants: a test that asks the generator what it intended cannot catch the generator failing to write
it, and "code says one thing while the serialized asset says another" is this project's named recurring defect —
one this lane hit three more times in §0.

| test | fails if |
|---|---|
| `ArenaFogIsOnAndAuthored` | fog is off, is not Exp², is not 0.018, is still Unity's 50 % grey, is cool, is darker than the scene, or is light enough to lift the skyline above the wall |
| `KeyLightShadowStrengthIsDeepenedButNotBlack` | no light in the arena carries 0.82 |
| `ArenaHasItsOwnVolumeOnTheCourtyardProfile` | the scene has no `Volume`, or does not reference the Courtyard profile's guid |
| `CourtyardProfileIsRestrained` | tonemapping is not Neutral, bloom threshold < 1.2, or vignette / CA / grain / lens distortion / post-exposure / contrast is non-zero |
| `PcPipelineIsHdrGradedAndAntialiased` | grading is LDR or MSAA < 4 |
| `NoStrayQualityLevelVolumeProfile` | either RP asset carries a quality-level profile again |
| `ProjectWideDefaultIsNeutralAndD016Compliant` | the global default is not Neutral, bloom threshold < 1.2, or grants bloom intensity |
| `ArenaCameraHasPostAaAndDithering` | camera AA is not SMAA or dithering is off |
| `PhaseTwoDressingIsWiredToSomethingThatRuns` | the dressing file is gone, stops subscribing to the transition, stops reverting on reset, or the scene loses the light or the crack |
| `DeathScreenHasAVisualConsumer` | the card is gone, stops consuming the event, loses the line, or is missing from Bootstrap |

**Every one of them fails on `bb49f1f`.** Several require a regenerate first, because scenes are generator output
(D-017) — that ordering is deliberate: a test that tolerated "the generator has not run yet" would pass on a scene
that never got the change.

---

## 7. Regenerate → test → measure

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\activate_profile.ps1 -Profile Development
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\regenerate_unity_content.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_editmode_tests.ps1
```

Generators that matter, in order: `Atmosphere` (215, the profiles and the RP assets) must run before
`MorrowfangArenaScene` (310, which loads the Courtyard profile by path) and before `BootstrapMenus` (310).

---

## 8. The instrument for §10 #8

`SOULSLIKE_SPEC` §10 #8: *the arena frame has range — highlights above byte 192 exist; the frame is not 95 % under
byte 94.*

```
Unity.exe -batchmode -quit -projectPath C:\PFS\projects\bellwrought
  -executeMethod Bellwrought.Camera.Editor.OrbitCameraEvidence.Capture
  -bwCameraShots Q:\PFS-Media\artifacts\BELLW\wave-h\h5-atmosphere

Unity.exe -batchmode -quit -projectPath C:\PFS\projects\bellwrought
  -executeMethod Bellwrought.Presentation.Editor.AtmosphereEvidence.Measure
  -bwFrames Q:\PFS-Media\artifacts\BELLW\wave-h\h5-atmosphere
  -bwFrameReport C:\PFS\projects\bellwrought\Logs\h5_frame_range.json
  -bwFrameGate
```

It histograms Rec.709 luma in sRGB bytes — the same space `AUDIT_atmosphere` §6 measured, so the numbers are
directly comparable — reports per-frame and pooled percentiles, the crushed and blown fractions, and mean
saturation, then pass/fails the criterion. `-bwFrameGate` makes a failure exit 1.

**It can return a negative.** Run it against the 22 stills at HEAD
(`Q:\PFS-Media\artifacts\BELLW\wave-g\g1-camera`) and it fails, because those are the frames the criterion was
written about. Doing that first is the cheapest way to prove the instrument works before trusting it on the new ones.

The literal criterion is "> 0" for the highlight fraction; the tool also reports whether the margin is *comfortable*
(≥ 0.05 % of pixels), because one pixel is not a highlight. The pass/fail is the literal one; the margin is
information.

If Unity is not the place for it, the same measurement is twenty lines:

```python
import numpy as np, glob
from PIL import Image
h = np.zeros(256, np.int64)
for f in glob.glob(r"<dir>\*.png"):
    a = np.asarray(Image.open(f).convert("RGB"), np.float64)
    luma = (0.2126*a[...,0] + 0.7152*a[...,1] + 0.0722*a[...,2] + 0.5).astype(np.uint8)
    h += np.bincount(luma.ravel(), minlength=256)
n = h.sum(); c = np.cumsum(h)
print("p5 %d p50 %d p95 %d" % ((c<0.05*n).sum(), (c<0.50*n).sum(), (c<0.95*n).sum()))
print("below 94: %.3f %%" % (100*h[:94].sum()/n))
print("above 192: %.4f %%" % (100*h[193:].sum()/n))
print("PASS" if h[:94].sum() < 0.95*n and h[193:].sum() > 0 else "FAIL")
```

---

## 9. What is still missing, and who owns it

| gap | owner | note |
|---|---|---|
| The §23.6 death **menu** (Retry / Practice Phase / Change Weapon / Return to Cloister / Settings) | not this lane | `ArenaSceneRoot.retryDelaySeconds = 1.5` auto-retries 1.5 s after death with no scene reload, while the card is not due until +1.20 s and would clear at +3.50 s. The card handles this itself — it fades on `PlayerStateChanged` away from `Death`, so it is bounded by the retry instead of playing over it — but the **result is a ~0.3 s card**, and there is no moment for a menu at all. `SHARED_CONTRACTS` §5.2 already says "menu at +1.80 s"; the code disagrees. Request in the return. |
| "Cause of death" on the card | Contracts | `DeathScreenRequested.CauseAttackIdHash` is an FNV-1a hash with no id→name registry reachable from Presentation (`AttackDefinition` is in Combat, which Presentation must never reference). Request in the return. |
| A receding HUD | H2/H3 | `Scripts/UI/Hud*` is another lane's this wave; `SOULSLIKE_SPEC` §9 lists it under the same lane number as this work but the file list assigns it elsewhere. Unimplemented, flagged, not attempted. |
| Ambient bed / music | H4 | `AUDIT_atmosphere` §7: both buses are fully built and carry zero cues. Not a rendering problem. |
| `SampleSceneProfile.asset` itself | root | now unreferenced and genuinely dead. Left on disk rather than deleted, because deleting a Unity-template asset mid-wave with four other lanes in the tree is not worth the guid churn. |
| Orphan sub-assets in `DefaultVolumeProfile.asset` | root | `CopyPasteTestComponent1/2/3`, `TestVolume`, `TestAnimationCurveVolumeComponent`, plus an `OutlineVolumeComponent` and an `OasisFogVolumeComponent`, none in the `components:` list. Inert, but they are URP *test* types whose scripts are not in this project, so they are a candidate source of a "The referenced script" line — which the §12 Player.log scan fails on. Not touched: removing sub-asset blocks by hand in a shared settings file is more risk than it is worth this wave. |
| D-016 as a gate rather than a doc line | root | see the return. |
