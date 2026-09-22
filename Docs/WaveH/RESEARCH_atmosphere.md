# RESEARCH_atmosphere — what actually produces "that real dark dreary weight"

Lane: H-R4. Research only. No code, no scene, no contract change proposed.
Subject: Dark Souls III (2016, FromSoftware internal engine, DX11 deferred). Target: Unity 6.3 LTS / URP.
Date: 2026-09-22.

## How to read this document

Every claim carries a tag. Do not treat them as equal.

| Tag | Means |
|---|---|
| `[CAPTURE]` | Read out of a GPU frame capture of the shipping game. Strongest evidence available short of source. |
| `[PARAM]` | Read out of the game's own data files (GPARAM / DRAWPARAM) via the modding toolchain. Real shipped values, but the *examples* quoted are one region, not a global average. |
| `[DOC]` | Vendor or engine documentation (Unity, Silicon Studio, PCGamingWiki settings table). |
| `[DEV]` | On-the-record statement by a developer. |
| `[COMMUNITY]` | Consistent, reproducible player/modder observation. Useful, but not measured. |
| `[INFERRED]` | My reasoning from the above. Argue with these. |
| `[OPINION]` | Aesthetic judgement, mine or a cited critic's. Not evidence. |

Where I am converting a DS3 observation into a URP number, the number is `[INFERRED]` even when the observation is `[CAPTURE]`. I say so each time. That distinction is the whole point of this document.

---

## 1. The look, as settings

A dial-in sheet. One directional key, one global Volume, one arena-local Volume. Values assume **Linear colour space, HDR on, URP Forward+ or Deferred**.

### 1.1 Global post-processing Volume (priority 0, `Is Global`)

| URP override / property | Target value | Why (evidence) |
|---|---|---|
| **Tonemapping → Mode** | `Neutral` | DS3's frame has **no discrete tonemap pass**; the tone curve lives inside a 3D grading LUT plus a final 1D per-channel remap `[CAPTURE]`. ACES adds an S-curve with a crushed toe and a hard shoulder — the opposite of DS3's flat, lifted image. `[INFERRED]` |
| **Color Adjustments → Post Exposure** | `0.0` EV | Do all exposure work in the lights so the shadow floor stays where you put it. Post Exposure is applied after HDR effects and before tonemapping `[DOC]`, so raising it also raises your blacks unevenly. `[INFERRED]` |
| **Color Adjustments → Contrast** | `-12` (range -20 … -8) | DS3 ships a compressed-range image: modders had to build a "Full Dynamic Range Fix" because FromSoftware "messed with the Dynamic Range when porting" `[COMMUNITY]`, and the calibration dragon disappears at *low* brightness values for many players because "DS3 has gamma so high" `[COMMUNITY]`. That is a low-contrast, lifted signal, not a contrasty one. `[INFERRED]` |
| **Color Adjustments → Saturation** | `-38` (range -45 … -30) | Near-monochrome with the colour spent in a narrow band. Measured on the community-extracted DS palette: shadows sit at **S = 15–23 %**, midtones peak at **S = 35–37 %**, the highlight falls back to **S = 9 %** `[COMMUNITY + my measurement]`. Saturation belongs to the midtones only. |
| **Color Adjustments → Color Filter** | `#FFF2E4` (warm, V≈1.0, S≈0.11) for fire/interior; `#E8EEF5` (cool, S≈0.04) for exterior/cold | DS3's own fog colour is a **warm desaturated grey, hue ≈ 20°, S ≈ 16 %** `[PARAM, my measurement of the tutorial's example value]`. Per-region tints are real: the whole point of the *Lothric Unfiltered* mod is that "many areas in DS3 have lighting that gives them a constant colored tint," removed by averaging the RGB of global lighting `[COMMUNITY]`. |
| **Color Adjustments → Hue Shift** | `0` | No evidence DS3 hue-rotates globally; it tints via light and fog colour instead. `[INFERRED]` |
| **Shadows Midtones Highlights → Shadows** | Trackball nudged to cool blue (~215°), **lightness slider +0.03 to +0.05** | This is the single most important row. It is what makes the image *dark* instead of *black*. See §3. |
| **Shadows Midtones Highlights → Shadow Limits** | Start `0.0`, End `0.28` | Keeps the lift confined to true shadow and off the midtones. `[INFERRED]` |
| **Shadows Midtones Highlights → Highlights** | Trackball warm (~35°), lightness `0.0` to `-0.02` | Warm key / cool shadow separation, mirroring DS3's warm diffuse + cool specular split (§3.2). `[INFERRED from PARAM]` |
| **Shadows Midtones Highlights → Highlight Limits** | Start `0.55`, End `1.0` | `[INFERRED]` |
| **White Balance → Temperature** | `+8` interior/fire; `-12` exterior/cold | Region-tinted lighting is documented `[COMMUNITY]`; White Balance is the cheapest URP lever for it because it doesn't disturb the shadow lift. `[INFERRED]` |
| **White Balance → Tint** | `+3` (toward green) | Optional. Reads as sickly/mouldy rather than merely cold. `[OPINION]` |
| **Bloom → Threshold** | `1.15` (range 1.0 … 1.3) | DS3 bloom is a thresholded Kawase pyramid `[CAPTURE]`. URP Bloom Threshold "filters out pixels under this level of brightness… expressed in gamma-space" `[DOC]`. A threshold above 1.0 means only genuinely emissive things (fire, embers, the sky through a window) bloom — not grey stone. `[INFERRED]` |
| **Bloom → Intensity** | `0.25` (range 0.15 … 0.35) | The frame capture shows a long, gentle 20+ level downscale pyramid recomposited softly `[CAPTURE]` — wide radius, low amplitude. Not a punchy modern bloom. `[INFERRED]` |
| **Bloom → Scatter** | `0.72` | Wide veil to match the pyramid depth. `[INFERRED]` |
| **Bloom → Lens Dirt** | **None** | No lens-dirt texture anywhere in the DS3 post stack `[CAPTURE]`. |
| **Vignette → Intensity** | **`0.0`** (hard ceiling `0.12` if the owner overrides) | There is **no vignette pass in the DS3 frame** `[CAPTURE]`. ReShade presets *add* one (e.g. Rekindled FX's shader list is "…DITHER - YACA - VIGNETTE") `[COMMUNITY]` — which is evidence it isn't there natively. |
| **Chromatic Aberration** | **Not added at all** | No CA pass in the frame `[CAPTURE]`. Presets toggle it on with `#define USE_CA` `[COMMUNITY]`. |
| **Film Grain** | **Not added at all** | No grain pass in the frame `[CAPTURE]`. |
| **Motion Blur → Intensity** | `0.15`, Clamp `0.05`, Quality `Low` | DS3 **does** have motion blur — two successive directional blur passes along per-object motion vectors `[CAPTURE]`. It is subtle: the author's still-camera capture showed the effect as "invisble" `[CAPTURE]`. |
| **Depth of Field** | `Gaussian`, Start `35 m`, End `80 m`, Max Radius `0.6` | DS3 computes a circle of confusion from depth through a 1D LUT and blurs a downscaled chain `[CAPTURE]`. Used on *distance*, not on the fighting plane. `[INFERRED]` |
| **Color Lookup (optional)** | One 32×1024 LUT per area, blended between areas via two overrides + Volume weight | DS3 generates its 3D grading LUT "by interpolating between two pre-existing 2D texture atlases" `[CAPTURE]`. URP can do exactly this: "Volume blending between multiple LDR lookup textures is supported but only works correctly if they're the same size" `[DOC]`. |

### 1.2 Lighting

| Setting | Target value | Why |
|---|---|---|
| **Directional lights, count** | **1** key. At most 2 (key + a weak opposing rim). | DS3 evaluates "an ambient light and **up to four** fullscreen directional lights" `[CAPTURE]` — but that budget mostly covers sky/bounce approximations, not four visible suns. One readable shadow direction. `[INFERRED]` |
| **Key intensity (URP artist units)** | `1.0` – `1.4` overcast; `1.8` – `2.4` only if the fiction has a sun | **URP does not use physical light units.** Lux is HDRP-only; HDRP's directional-light unit is lux and its default is π `[DOC]`. URP directional `intensity` is an arbitrary multiplier. Anyone who asks you for "a lux value" in URP is asking for something the pipeline does not have. |
| **Key colour** | `#EBC1B2` — measured hue **16.1°**, sat **24.1 %** | Directly from DS3's shipped param example: `Directional Light DiffColor0 = 0.919829 0.757829 0.698302 22`, where "the alpha number controls how strong will be the light" `[PARAM]`. My conversion of that RGB triple to 8-bit: **(235, 193, 178)** `[my measurement]`. |
| **Specular / rim colour** | `#C5E4FF` — measured hue **207.3°**, sat **22.9 %** | From `Directional Light SpecColor0 = 0.770774 0.895567 1 16` `[PARAM]`. **DS3 splits warm diffuse against cool specular.** That single asymmetry does most of the "cold metal in a warm dying world" work. URP's Lit shader gives you one light colour for both, so approximate it with a cool ambient/reflection probe plus warm key (§3.2). |
| **Shadow Strength (on the key light)** | **`0.75`** (range 0.7 – 0.85). **Not 1.0.** | This is the direct fix for "reads as black rather than dark." See §3.3. `[INFERRED]` |
| **Environment → Source** | `Gradient` | Skybox-sourced ambient cannot update at runtime in URP when the sky animates `[DOC]`, and Gradient gives you direct authorial control of the shadow colour. |
| **Environment Gradient → Sky** | `#5A626D` (cool grey, S≈17 %) | The ambient *is* the shadow colour. Cool sky ambient + warm key = the DS3 split. `[INFERRED from PARAM]` |
| **Environment Gradient → Equator** | `#3E3B36` | `[INFERRED]` |
| **Environment Gradient → Ground** | `#231F1B` | Warm-dark bounce off stone. `[INFERRED]` |
| **Environment Reflections → Intensity Multiplier** | `0.35` – `0.5` | DS3 multiplies AO *and baked shadowing* onto its environment-map reflections specifically to avoid "bright reflections in dark regions, which can otherwise give a feeling of wetness" `[CAPTURE]`. Lower the reflection contribution or your stone looks wet. |
| **Reflection probes** | One baked box probe per arena + one per lit alcove; box projection ON | DS3 uses precomputed 128×128 BC6h cubemaps with parallax-correction boxes `[CAPTURE]`. 128×128 is *small* — you do not need high-res probes for this look. |
| **Shadow cascades** | `4` | DS3 cascades its main map into four progressively zooming regions `[CAPTURE]`; URP recommends four `[DOC]`. |
| **Cascade splits** | `0.06 / 0.18 / 0.42` | `[INFERRED]` — tuned for a ~70 m arena. |
| **Max Shadow Distance** | `70 m` | The fog should have eaten the scene before the last cascade ends (§4). `[INFERRED]` |
| **Shadow Resolution (main light)** | `4096` | DS3 uses 8192² `[CAPTURE]`, which URP does not offer for the main light atlas at typical settings. 4096 + 4 cascades over a 70 m arena is comparable density. `[INFERRED]` |
| **Soft Shadows** | `High` | DS3 filters with "percentage closest filtering with **16 samples** and dithering," then blurs the shadow mask depth-aware `[CAPTURE]`. Hard-edged shadows are the wrong reference. |
| **Depth Bias / Normal Bias** | `1` / `1` | URP: leave at 1, change only on visible artefacts `[DOC]`. High bias produces detached shadows and light leaks `[DOC]` — both read as "cheap." |
| **SSAO (Renderer Feature)** | On, half-resolution source, Intensity `0.9`, Radius `0.3 m`, Blur quality High | DS3 computes SSAO "using normal and depth information **downscaled at half resolution**," then temporally accumulates against the reprojected previous frame `[CAPTURE]`. Durante's port analysis found SSAO one of the most meaningful DS3 settings and noted contact shadows "greatly increase the impression of depth" `[COMMUNITY/press]`. |
| **Lightmaps** | Baked, **Directional Mode** on; or Adaptive Probe Volumes | DS3 stores two lightmaps per object: "the first… an average lighting factor, and the second… directional coefficients, which look a lot like spherical harmonic coefficients" `[CAPTURE]`. URP Directional lightmaps / APV are the direct analogue. |

### 1.3 Fog

| Setting | Target value | Why |
|---|---|---|
| **Window > Rendering > Lighting > Environment > Fog** | ON, Mode `Exponential Squared` | DS3 "combines a **height-based exponential fog** along with a **depth-based fog**" `[CAPTURE]`. Exp² is the closest single-mode URP built-in. `[INFERRED]` |
| **Fog Density** | `0.012` for a ~70 m arena (visibility falls off hard past ~55 m); `0.020` for a claustrophobic one | Exp² "results in less fog at close range, but it increases quicker" `[DOC]` — which is the right shape: clean footing, dissolved horizon. `[INFERRED]` |
| **Fog Colour** | `#CDB7AC` (warm grey, measured hue **20.4°**, S **15.9 %**) — **lighter than the scene average** | Straight from DS3's shipped example `Fog-Color = 0.802986 0.718366 0.67493 0.683`, where the alpha controls fog strength `[PARAM]`; converted by me to **(205, 183, 172)** `[my measurement]`. |
| **Height fog colour (if you add it)** | `#CDB7B9` (hue 355°, S 10.5 %, weaker alpha) | `Fog-heightColor = 0.802986 0.718366 0.72493 0.423` `[PARAM]` — note it is **bluer and weaker** than the distance fog. Two fog colours, not one. |
| **Fog colour vs sky** | Fog ≈ the sky's horizon band, one step lighter and one step less saturated | DS3 renders "a separate sky band near the horizon… maybe to improve blending with the distant scenery geometry" plus "additional bands… to add fog and details around the level" `[CAPTURE]`. The fog and the sky are deliberately matched at the seam. |

### 1.4 The fog boundary of the arena

| Element | Target | Why |
|---|---|---|
| Fog gate plane | A vertically-scrolling alpha mist quad at the doorway, near-opaque | "Dark Souls' fog gates tend to shift upwards and downwards across the sides and center of the entrance to create the effect of a breathing body of mist," and boss gates read as "solid walls of light" versus the darker, smokier area gates `[COMMUNITY]`. |
| Arena boundary | Distance fog density alone, not an invisible wall you can see | The fog wall is a **threshold**, not a fence — crossing it is what switches the sonic and musical space (§6). `[DEV-adjacent / academic]` |

---

## 2. Colour and grading

### 2.1 What the palette actually is

The best measured artefact I could obtain is a community palette extraction of Dark Souls (Remastered, not III — flagged), which I then measured myself:

| Swatch | RGB | Hue | Sat | Value | Relative luminance |
|---|---|---|---|---|---|
| `#1b1a17` | (27, 26, 23) | 45.0° | **14.8 %** | 10.6 % | 0.0103 |
| `#38322b` | (56, 50, 43) | 32.3° | 23.2 % | 22.0 % | 0.0330 |
| `#695442` | (105, 84, 66) | 27.7° | **37.1 %** | 41.2 % | 0.0974 |
| `#a78a6d` | (167, 138, 109) | 30.0° | 34.7 % | 65.5 % | 0.2750 |
| `#f4efde` | (244, 239, 222) | 46.4° | **9.0 %** | 95.7 % | 0.8624 |

Three things fall out of this, and they are the actionable part:

1. **Every hue is in a 27°–46° window.** The entire non-accent palette is one warm-ochre family. It is not "grey"; it is a very low-saturation *warm* that reads grey next to anything saturated.
2. **Saturation is a hump, not a slope.** 15 % in the darks → 37 % in the midtones → 9 % in the highlight. The deepest shadow and the brightest highlight are both nearly neutral. Modern engines do the opposite by default (ACES pushes saturation into the highlights and crushes hue in the toe).
3. **The dark is `V = 10.6 %`, not 0 %.** That is the measured bottom of the extracted palette. `#1b1a17` is a *visible* colour, and you can read the hue in it (45°). `[COMMUNITY + my measurement]`

### 2.2 Does DS3 crush blacks or lift them? — **Lift them.**

This is the direct answer to the brief's question, and there are three independent lines of evidence pointing the same way.

- **The output transform.** The very last thing DS3 does is: "gamma correction is applied along with a last per-channel remapping stored in a **1D look-up texture**. This is applied on top of the whole frame, including the UI." `[CAPTURE]` A per-channel 1D LUT at the very end, after everything, is exactly the shape of a range-compression curve.
- **The frame author himself doesn't know what it is.** His footnote: *"Instead of an artistically controlled remapping, this could be the application of a transfer function for the screen or some veeery late tonemapping?"* `[CAPTURE]` I quote this because it is the most honest available statement about the single stage that determines the black point, and it is *unresolved*.
- **The community fix confirms the symptom.** A Nexus mod exists solely to restore full dynamic range, on the basis that FromSoftware "messed with the Dynamic Range when porting," and its stated aim is to correct "video output to support Full Dynamic Range colors, but not changing contrast or saturation or anything else that would twist the vanilla palette defined by developer's artistic intention" `[COMMUNITY]`. Players also routinely have to *lower* the in-game brightness below default to make the calibration dragon vanish, because "DS3 has gamma so high" `[COMMUNITY]`.

**Practical number.** Limited-range video is 16–235 of 255, i.e. a black floor at **6.3 %** and a white ceiling at **92.2 %** `[my arithmetic]`. I could not verify that DS3 literally outputs 16–235 — that is the community's diagnosis, not a measurement I made. But as a *target* it is the right neighbourhood and it is defensible:

> **Target shadow floor: sRGB `#0E0E10` – `#16161A` (5.5 % – 8.6 %). Target white ceiling: ~`#F0F0EE` (94 %).**
> Verify with a histogram on your own capture. If your histogram has a spike sitting on 0, you have the bug the owner described, and no amount of Volume tweaking will fix it — it is coming from the lighting (§3.3).

### 2.3 Where the remaining colour is spent

`[COMMUNITY/OPINION]` The community reading is consistent: dull, dark areas exist so that interactables, NPCs and enemies stand out by colour contrast, and the desaturation itself is narrative — "the desaturated nature of the colors alludes to death and decay." DS3 is *not* uniformly grey; Irithyll is repeatedly cited as the counter-example, and the *Lothric Unfiltered* mod exists precisely because per-area tints (blue, green) are baked into the global lighting params `[COMMUNITY]`.

For Bellwrought the operational rule is: **the arena is near-neutral; the only saturated pixels in frame belong to something that can hurt you or heal you.** Fire, blood, the boss's tell. That is a budget, not a mood board — if a fifth thing in the arena is saturated, the tells stop reading.

I could not find a colour-script document, a shipped LUT dump, or a developer statement on the palette. What exists is critic and player observation. Treat §2.3 as the weakest section here.

---

## 3. Light

### 3.1 How much of a DS3 scene is direct vs ambient

From the capture, the honest structure is: **DS3 is an indirect-dominant renderer with one authoritative shadow direction.** `[CAPTURE]`

- Diffuse indirect comes from **baked lightmaps** (average factor + directional/SH-like coefficients), not from a runtime GI solve.
- Specular indirect comes from **precomputed 128×128 BC6h cubemaps** with parallax-correction boxes, additively accumulated.
- Direct lighting is "a fullscreen pass computing the effect of an ambient light and up to four fullscreen directional lights," then tiled point/spot lights culled per 128×128 screen tile.
- Local lights "are rarely casting shadows in practice" — the 4096² local shadow atlas in the captured frame "remains almost blank, except for what is probably the bonfire light."

`[INFERRED]` So: the scene is mostly a baked ambient bed, with one shadow-casting sun and a handful of *non-shadowing* local lights for warmth. That is a very cheap lighting model and it is the correct one to copy. For Bellwrought: **one shadow-casting directional, everything else non-shadow-casting, baked lightmaps carrying the room.**

`[COMMUNITY]` Corroborating from the other side: Durante's port analysis found DS3's "Lighting quality" setting merely "enables a few more specular lights in very specific scenes" — a minor setting. There is no big runtime lighting budget to find.

### 3.2 The warm/cool split

The single most transferable number in this document:

```
Directional Light DiffColor0 = 0.919829  0.757829  0.698302   22     hue  16.1°, sat 24.1%   WARM
Directional Light SpecColor0 = 0.770774  0.895567  1.000000   16     hue 207.3°, sat 22.9%   COOL
```
`[PARAM]`, hue/sat measured by me.

DS3's engine lets the artist give the **same light** a warm diffuse response and a cool specular response, at roughly equal saturation, ~190° apart. Skin and cloth go warm; metal, water and wet stone go cold. That is a huge part of why armour reads as *cold metal in a dying warm world*.

**URP cannot do this directly.** `Light.color` feeds both diffuse and specular in the URP Lit shader. Three approximations, in order of preference:
1. Warm directional key + **cool** environment/gradient ambient + cool reflection probes. Specular on smooth surfaces is dominated by the probe, so metal picks up the cool. This is the closest and it is free.
2. A second, very weak, **non-shadow-casting** cool directional roughly opposite the key, used as a rim. Costs one extra light.
3. A custom Lit shader variant with a separate specular tint. Only if 1 and 2 are not enough — and they probably are.

> ⚠ Caveat on this quote: the modding tutorial labels the spec field's channel order `(R, B, G, Alpha)` while labelling diffuse `(R, G, B, Alpha)`. If that is *not* a typo in the tutorial, the specular is green-cast (0.77, 1.00, 0.90), not blue. I believe it is a typo — a blue specular against a warm diffuse is the standard and visually matches the game — but I did not verify against a real file. Flagged again in §10.

### 3.3 "Dark" vs "black" — the bug the owner described

This is the most important paragraph in the document.

A surface in shadow in DS3 is **not unlit**. It still receives:
- baked diffuse irradiance from the lightmaps, with AO multiplied on top,
- environment-map specular, with AO *and baked shadowing* multiplied on top,
- the full-screen ambient light term.

`[CAPTURE]` And the analysis notes the baked shadows are applied to reflections deliberately non-physically, "to limit the presence of bright reflections in dark regions."

In URP, a shadowed surface with `Shadow Strength = 1.0`, `Environment Source = Color (black)` and no baked lightmap receives **literally nothing** and renders at 0. That is the black-not-dark failure, and it is a lighting bug, not a grading bug. Grading cannot recover information that was never written.

**The three-lever fix, in order of effect:**

| Lever | Value | Effect |
|---|---|---|
| Key light **Shadow Strength** | `0.75` | The shadow term multiplies to 0.25, not 0. Shadows become *dimmer versions of the lit surface* and keep their albedo hue. |
| **Environment Lighting → Gradient**, Sky `#5A626D` / Equator `#3E3B36` / Ground `#231F1B`, Intensity Multiplier `0.7` – `0.9` | Every shadowed surface gets a cool floor it can never fall below. |
| **Shadows Midtones Highlights → Shadows** lightness `+0.03…+0.05`, cool trackball | Final, cosmetic lift on the already-non-zero shadow. Does the last 15 %. |

**Key-to-ambient luminance ratio.** `[INFERRED]` — I did not find a measured DS3 ratio anywhere. My recommendation: **2.5 : 1 to 4 : 1** (lit surface vs the same surface in shadow) for an arena that reads heavy but legible; never exceed ~6 : 1. Verify it empirically with the project's capture rig: put a mid-grey (`#808080` albedo) plane half in shadow, screenshot, and read the two luminances. That measurement takes ten minutes and is worth more than this paragraph.

**Verification protocol I would use** (all with the existing `capture_boss.ps1` rig):
1. Histogram the capture. No spike at 0. No spike at 255. Bottom 1 % of pixels should land between 5 % and 9 %.
2. Sample the boss's silhouette against the darkest background pixel. If the ΔL is under ~6 %, the boss disappears when it steps into shadow — that is a readability failure regardless of how good the mood is.
3. Sample a shadowed stone surface. It must still have a readable hue (S > 8 %). If it is neutral grey or black, the ambient is too dark or too neutral.

---

## 4. Fog and depth

### 4.1 What DS3 actually implements

> "The sky is flagged once again based on the stencil, and fog is applied using a fullscreen pass. The fog combines a height-based exponential fog along with a depth-based fog, and can be controlled with **many different parameters for each environment region** (as indexed in the G-buffer for every visible surface)." `[CAPTURE]`

Two things matter here:
1. **Two fogs, composited.** A depth fog for atmospheric perspective, plus a height fog that pools in low ground. They have different colours in the shipped params (`Fog-Color` warm at hue 20°, `Fog-heightColor` cooler at hue 355°, and at lower alpha) `[PARAM]`.
2. **Per-pixel region indexing.** Each visible surface carries a zone ID in the G-buffer (the fourth G-buffer texture stores "specular tint + zone ID") `[CAPTURE]`, so fog parameters vary *within a single frame* by which region a pixel belongs to. **URP has no equivalent.** URP fog is global per-scene; local Volumes blend per-camera-position, not per-pixel.

### 4.2 The shipped fog parameters and what they mean

| GPARAM field | Example value | Meaning per the tutorial |
|---|---|---|
| `Fog-Color` | `0.802986 0.718366 0.67493 0.683` | RGB + "the alpha number controls how strong will be the fog" |
| `Fog-heightColor` | `0.802986 0.718366 0.72493 0.423` | height-layer fog colour + strength |
| `Fog-Dist` | `22.8` | "will manage the horizontal distance from the fog to the player" |
| `Fog-heightDist` | `13` | "will do the same but vertically" |
| `Fog-fogAlpha` | `1` | "how full an environment will become with the fog" |
| `Fog-fogContrast` | `0.54` | "how visible fog becomes" |

`[PARAM]` — all six quotes verbatim from the Souls Modding DS3 GPARAM tutorial.

`[INFERRED]` Note `Fog-Dist = 22.8`. If that is metres, DS3's fog begins engaging about **23 m** from the player and the height layer within **13 m** vertically — i.e. the fog is *close*, not a distant haze. That is a much shorter figure than most people assume and it is the reason DS3 scenes have that layered, receding-plane quality at melee range. **I do not know the unit.** The tutorial does not say. Treat 22.8 as a ratio to calibrate, not a metre value to copy. (Flagged in §10.)

### 4.3 What the fog does for you

`[INFERRED / OPINION]`
- **Scale.** Atmospheric perspective is the only depth cue a fixed camera has once you remove stereo and head motion. Fog separates the boss (in front of the fog) from the architecture (in it) without needing a rim light.
- **Dread.** A visible fall-off distance is a visible *limit on knowledge*. You cannot see what is coming. In a boss-rush this matters less than in exploration, but the dense boundary at the arena edge tells you the world stops here and the only exit is through the boss.
- **Performance cover.** DS3 gets to draw the far half of the arena as "simplified building geometries" and even "simple 2D rectangles carrying baked textures… with no lighting to evaluate at all" `[CAPTURE]`. Fog is what makes that acceptable.

**Fog colour rule.** Make the fog **lighter than the scene average and warmer than the shadows.** DS3's fog at (205, 183, 172) is a *light* warm grey; it lifts distance rather than darkening it. Fog that is darker than the scene reads as smoke or as a bug, not as depth.

### 4.4 URP height fog

**URP's built-in fog has no height falloff.** The Lighting > Environment fog is Linear / Exponential / Exponential Squared with a single colour `[DOC]`. To get the DS3 two-layer composite you need either a fullscreen Renderer Feature doing a height-exponential term, or a third-party fog asset. This is a real gap and it should be a scoped decision, not a surprise — see §12.

---

## 5. Sky and weather

`[CAPTURE]`
- **A sky dome with a panoramic texture**, rendered last among the world passes, after everything else has been carefully stencil-masked to avoid it.
- **"Additional cloud layers are animated and rendered on top in the same shader."** The cloud motion is in the sky shader, not a particle system, not a volumetric.
- **"A separate sky band near the horizon is also rendered separately"** plus "additional bands… to add fog and details around the level." A horizon ribbon and, in the author's words, a "sky wiggly plane."
- **Godrays exist**: a low-res pass generating "streaks of light behind the scenery, pointing towards the sun," blurred radially and folded into the last bloom step. So there *is* a sun position even when you cannot see a disc.
- **A lens flare exists** but as alpha-blended textures on simple geometry, and the author's own before/after caption is "(this is subtle)."

`[INFERRED]` URP translation:
- Use a **custom panoramic/cubemap skybox material**, not the Procedural skybox. Procedural gives you a clean blue gradient with a crisp sun disc and an obvious horizon line — that is the "modern open-world" tell and it will fight everything else in this document.
- Animate a second cloud layer by scrolling UVs **inside the skybox shader**. Two layers at different speeds, low contrast.
- If the sky animates, set `Environment > Source = Gradient` or `Color`, because URP's Skybox-sourced ambient probe "cannot automatically update in real-time as the sky changes" `[DOC]`.
- URP's **Lens Flare (SRP)** component is the right tool for a sun flare, kept at the "this is subtle" level. Godrays need a Renderer Feature; skip them for a vertical slice unless an arena is built around a shaft of light.

### 5.1 Particles

`[CAPTURE]` DS3 splits particles by blend mode and by resolution:
- **Additive particles (embers, sparks) render at full resolution, directly on top of the current result.** No downscale.
- **Alpha-blended particles (smoke, dust) render into a separate half-resolution target**, then upscaled with a depth-guided filter and composited. Done "to minimize the cost of alpha-blending many overlapping triangles."
- **Distortion particles** (heat shimmer, trails) sample a copy of the frame through a normal map; each one costs a rectangle copy, so "these effects would be considered quite costly, and thus used sparingly."

`[INFERRED]` Rules that follow directly:
- Embers should be **small, bright, additive, and full-res** — they are the only saturated moving thing in frame, so they must be crisp.
- Smoke and ash are **large, dim, alpha-blended, and can be half-res** — nobody will see the resolution loss.
- **Use at most one distortion effect per fight**, on the boss's biggest tell, or none.
- Density: I have no measured particle count. My recommendation is sparse enough that you can count the embers in a still frame. Ash/snow drift should be **slow and mostly vertical with a slight lateral bias**, not a blizzard; a fast drift reads as weather, a slow drift reads as decay. `[OPINION]`

---

## 6. Audio

### 6.1 The structural rule, on the record

> "Because this game involves paying so much attention to your environment, to your surroundings, not just visually, but with sound, we felt that the implementation of music outside of the boss battles would get in the way of the actual strategizing throughout the game."
> — Yui Tanimura, DS3 director `[DEV]`

That is the whole design in one sentence: **music is removed from exploration so that sound can be information.** Applied to Bellwrought, whose entire content is hub + boss, the hub is the "exploration" half of this contract and it should be musically almost empty.

### 6.2 The ambient bed

`[COMMUNITY/analysis]`
- "The ambiences of Dark Souls are sparse and usually consist mainly of a **constant unidentifiable noise**" — and, per the same analysis, "It's probably treated with reverb to create a sense of space. It's amazing what a powerful effect it has on the impression of a physical place."
- Specific textures are few and diegetic: dripping water in caves, wind outdoors, cicadas in Darkroot. Rare birds.
- "Outside of ambient creaks, sputters, and wind howls, the sound players hear comes from the **positional noise of enemies**" — which is the informational layer the silence exists to protect.
- Music in the base game appears "only during boss fights and three select areas." Rest areas get "slow, dulcet non-diegetic soundtrack[s]" to mark safety.

`[INFERRED]` Concrete build for Bellwrought's hub:
1. **One continuous broadband bed** — low-passed noise, slow amplitude drift, no recognisable loop point. This is the only thing playing.
2. **A reverb that identifies the room**, not a generic hall. The bed exists to be reverberated; that is what makes it read as a place rather than as a noise file.
3. **Two or three sparse diegetic one-shots** on long randomised intervals: a distant bell, a settling of stone, wind through the cloister. Long enough apart that they never form a rhythm.
4. **Nothing else.** No pad, no drone chord, no stinger on menu open.
5. Mix headroom: the bed must sit **far enough below** footsteps and boss foley that a boss's wind-up is always the loudest new event. I have no measured LUFS figure for DS3 and will not invent one; set it by ear against the loudest attack and then hold that relationship.

### 6.3 Boss music

- **Entry is a threshold, not a fade.** "Fog walls function as both physical and sonic barriers. Upon crossing them, orchestral boss soundtracks activate, creating distinct experiential spaces." `[analysis]` The transition is *abrupt* by design — the contrast is the effect. Note also that for several DS3 bosses the fight (and therefore the music) does not start at the fog wall itself but when the player advances into the arena `[COMMUNITY]`, so the trigger is a gameplay volume, not the gate mesh.
- **Orchestration.** Score primarily by **Yuka Kitamura**, performed by the **Tokyo Philharmonic Orchestra**; additional music by **Motoi Sakuraba**, with one boss theme each from **Tsukasa Saitoh** (Iudex Gundyr) and **Nobuyoshi Suzuki** (Deacons of the Deep) `[COMMUNITY/credits]`. The palette across the series is "bells, choruses, brass, and strings" `[COMMUNITY]`. One report claims DS3 used substantially more **synthetic** instruments than Bloodborne's full live orchestra `[COMMUNITY]` — I could not corroborate this and it matters for budget, so flag it.
- **Structure.** Phase-two music is where the writing lives. Soul of Cinder's second phase is a variation on Gwyn's theme from Dark Souls 1 `[COMMUNITY]`, and the orchestration is described as "a swollen brass section encasing the Kiln… until, like a balloon, it pops, and out whooshes a delicate string of piano" `[COMMUNITY]`. The pattern to copy: **mass → collapse → a single exposed instrument.** Not "add more layers."
- Fextralife's analysis identifies the recurring devices as staccato violin, solo piano over voice, and a three-note motif ("dun-dun-duun") recurring *distorted* across themes to signal lineage `[COMMUNITY]`.

`[INFERRED]` For a six-boss slice: one theme per boss is a lot of music. The cheaper structural win is **one shared three-note motif**, stated plainly in the hub and distorted differently per boss, plus a phase-two variation on the one or two bosses that carry the story.

### 6.4 Death

`[COMMUNITY]` The "YOU DIED" card holds for roughly **2.3 seconds**, has its own sound, and uses a notched/weathered Adobe-Garamond-like face from DS2 onward. Music stops. The value of the moment is that it is the *only* loud typographic event in the game, and it is short.

### 6.5 Foley

`[COMMUNITY]` Armour material changes the footstep sound, and in DS1 heavier armour is audibly and mechanically noisier (enemies detect you sooner in plate than in cloth); walking slowly suppresses it. The relevant lesson is not the stealth mechanic — it is that **the player's own weight is audible and material-specific**, so the character's mass is communicated continuously rather than only on impact.

`[INFERRED]` For Bellwrought's three weapons this is nearly free and high-value: distinct footstep layers per armour state, a cloth/leather layer that moves with the animation rather than on a step event, and a weapon-swing whoosh whose length scales with the wind-up. The Grave Maul should be audible as heavy *before* it lands.

---

## 7. The arena

`[COMMUNITY — level-design methodology writeup]` Two concrete, quotable rules:

> the development team uses a large number of **half-height tombstones, coffins, and other objects** to create a clear and concise environment — to provide players with **a clear understanding of their action range**

> to prevent players from dying due to poor visibility, the development team often **leaves a large empty space** in the scene of boss battles

Together these define the composition: **an empty fighting plane, edged by half-height readable geometry that gives the player a mental ruler.** The props are not cover and they are not decoration; they are a scale reference the player uses to judge whether a roll will clear a swing.

`[COMMUNITY — Gamedeveloper/concept-art analysis]` On the focal point: FromSoftware compositions are built around one dominant element — "basically symmetrical composition and a darkened arched portal leading to a boss, framed by bold pairs of columns"; in the Painted World "everything about the composition places significance on the cylindrical tower through its central position, uncontested height, and birds framing its crown."

`[INFERRED]` A checklist for a Bellwrought arena:

**Must have**
- One architectural focal point, taller than everything else, roughly on the axis the fixed camera favours. It is what the player looks at when they are not looking at the boss, and it is how they re-orient after a camera swing.
- A floor of uniform, low-contrast, *matte* material with no busy tiling pattern. Attack telegraph decals and the boss's shadow both land on this floor; if the floor is noisy they are invisible.
- Half-height props at the perimeter, at a consistent height, for range calibration.
- A single dominant light direction so the boss casts one readable shadow.
- Enough empty centre that the largest attack's footprint fits inside it with margin.

**Must NOT have**
- Knee-height clutter in the fighting plane. It breaks rolls, snags the camera and destroys floor readability.
- Ledges or pits the camera can drop behind. A fixed camera cannot recover from this the way a free camera can.
- More than one bright light source. Two competing keys produce two shadows and the boss's shadow stops being information.
- Saturated environment colour. The arena's job is to be the neutral against which fire and blood read (§2.3).
- Destructibles, unless a boss mechanic consumes them.
- Any prop that reads as usable but isn't.

**Sizing.** I could not find a single published DS3 arena dimension. `[Flagged in §10.]` Derive it instead: measure the largest boss attack's ground footprint, add two full dodge-roll distances of margin on the longest axis, and make that the arena's *empty* centre — then add the perimeter band. That is a measurement you can take in your own project this week; a number I invent from screenshots would be worse.

---

## 8. UI restraint

`[COMMUNITY]` What is on screen in DS3: HP (red bar, top-left), FP (blue), stamina (green), Estus counts, soul count, left/right weapon boxes, status-ailment build-up bars and status icons. The boss gets a name and a single long bar at the bottom. **There is an auto-hide HUD option** in Sound and Display — with it on, the HUD appears when you use a weapon or item and hides otherwise.

That the minimalist-HUD mods are among the most-downloaded UI mods, and that they work by *deleting* weapon boxes, soul count and most status icons, tells you the ceiling of what players consider necessary `[COMMUNITY/OPINION]`.

`[CAPTURE]` — a genuinely useful implementation detail nobody writes about:

> "The interface is composed of many overlapping quads and a shader indexing texture atlases with many UI icons and fonts, rendered in multiple steps."
> … and then …
> "At the very end, gamma correction is applied along with a last per-channel remapping stored in a 1D look-up texture. **This is applied on top of the whole frame, including the UI.**"

So the HUD is drawn **after** the 3D colour-grading LUT (it is not artistically graded) but **before** the final gamma + 1D output remap (it *is* inside the output transform). The UI therefore shares the world's black point and white point but not its colour grade. Its greys are the same greys.

`[INFERRED]` URP translation:
- A **Screen Space – Overlay** canvas in URP composites after post-processing. That is close to correct for DS3 (UI outside the grade) — but it also sits outside *any* output remap you do in a Volume, so a Volume-based shadow lift will not touch the HUD and your HUD blacks will be blacker than your world blacks. Fix it by **authoring the HUD's own darkest value at the same 5–9 % floor** rather than at `#000000`.
- If you want the HUD genuinely inside the transform, use **Screen Space – Camera** on the post-processing camera, accept that the grade hits it too, and compensate in the UI colours.
- Either way: **pick one and verify with a histogram**, because "the HUD is pure black over a world whose blacks are 7 %" is exactly the kind of defect that reads as cheap without anyone being able to say why.

`[INFERRED]` During a fight, the HUD's job is: HP, stamina, and the boss bar. Everything else can auto-hide. The atmospheric contribution of restraint is simply that **the frame stays a picture** — the more chrome on screen, the more the image reads as a game UI and the less it reads as a place.

The "YOU DIED" card works because it is the only time the game shouts. Do not spend that register anywhere else — no combo counters, no damage numbers, no "PERFECT PARRY" text.

---

## 9. Post-processing — mostly restraint

The brief asked me to be sceptical about what people credit for the look. The frame capture settles it. **DS3's full post stack, in execution order** `[CAPTURE]`:

1. Motion-vector render (half res, dynamic objects, hole-filled)
2. **Depth of field** — CoC from depth via a 1D LUT into alpha, multi-scale blur chain, recombine
3. **Motion blur** — two successive directional blurs along motion vectors
4. **Bloom** — threshold → ~20-level Kawase downscale pyramid → recomposite
5. **Godrays** — low-res streak pass, radial blur, folded into the last bloom step
6. **Colour grading** — compute shader builds a 3D LUT by interpolating two 2D atlases; applied
7. **Emissive glow** — separate blur pyramid on the G-buffer emissive target, modulated by alpha
8. **UI**
9. **Gamma correction + a 1D per-channel output LUT**, over everything including the UI

**What is conspicuously absent: vignette, chromatic aberration, film grain, lens distortion, sharpening, and any discrete tonemapping operator.** Anti-aliasing is an FXAA on/off toggle only `[DOC — PCGamingWiki]`, and no AA pass appeared in the captured frame `[CAPTURE]`.

`[INFERRED]` This matters because the middleware could have done all of it. DS3 licensed **YEBIS 2** from Silicon Studio specifically to "greatly improve" its post effects `[COMMUNITY/press]`, and YEBIS ships chromatic aberration, vignetting, lens distortion, image-sensor noise, anamorphic effects and tone mapping `[DOC — vendor]`. **FromSoftware had vignette and CA available and did not use them.** That is a deliberate choice, and it is the single strongest evidence in this document for the "restraint, not effects" thesis.

Two more data points from the other direction, both `[COMMUNITY]`: ReShade presets for DS3 *add* what the base game lacks — Rekindled FX's shader chain is "AMBIENT LIGHT - SMAA - CA - LEVELS - DPX - HSV - LUMASHARPEN - LIFTGAMMAGAIN - VIBRANCE - CURVES - DITHER - YACA - VIGNETTE." And HereticFX, which explicitly aims not to "denaturalize the original atmosphere," keeps **bloom disabled** and applies only tiny corrections (Tonemap exposure −0.01, Levels black point 2 / white point 257, Vibrance +0.03, a barely-positive lift of 1.03).

That HereticFX preset value is worth dwelling on: to keep the DS3 look, an experienced preset author sets the black point to **2**, not 0, and the lift to **above 1.0**. Same conclusion as §2.2, arrived at independently.

---

## 10. What I could not establish

Listed in descending order of how much it would change an implementation.

1. **DS3's actual black point and white point, measured.** I have three consistent indirect lines (the final 1D output LUT, the full-dynamic-range mod, the brightness-slider behaviour) but **no histogram of an uncompressed frame**. My "5–9 %" floor is a target derived from the limited-range hypothesis and the extracted-palette floor (10.6 %), not a measurement of the game. **This is my least trustworthy quantitative claim and it is also the most load-bearing one.** Anyone acting on it should verify against their own capture.
2. **Whether `Fog-Dist = 22.8` is metres.** The GPARAM tutorial gives no units. If it is metres, DS3's fog engages remarkably close. If it is a normalised or scaled value, my §4 density recommendation is wrong by an unknown factor.
3. **The GPARAM specular channel order.** The tutorial labels it `(R, B, G, Alpha)` — inconsistent with its own diffuse label. I assumed a typo and read the specular as blue. If it is not a typo the specular is green-cast and §3.2's headline finding inverts.
4. **Whether the example GPARAM values are representative.** They are one region's values from a tutorial. DS3's whole design is per-region params. I have no distribution, no average, no second sample.
5. **Any DS3 arena dimension in metres.** No published figure, no developer statement, no fan measurement I could verify. §7's sizing is a derivation method, not a number.
6. **A FromSoftware art-director interview about DS3's lighting or palette.** I searched for one repeatedly and did not find it. The closest is general Miyazaki design-philosophy material and the Design Works interviews, which are about DS1 and about atmosphere in prose terms, not about renderer settings. Everything in §2.3 is critic and player reading.
7. **Any measured audio figure.** No LUFS, no dB, no reverb RT60, no ambience loop length, no measured percentage of runtime with music. The audio section is structural rules and developer statements only. I deliberately did not invent numbers.
8. **Whether DS3's boss themes are predominantly sampled or live.** One source says the OST used many synthetic instruments versus Bloodborne's live orchestra; another says the score was performed by the Tokyo Philharmonic. Both can be true (live strings over programmed everything else) but I could not confirm the split, and it is a real budget question for a solo studio.
9. **Particle densities.** No counts, no emission rates. §5.1's "sparse enough to count in a still frame" is a heuristic I made up.
10. **The DS3 in-game graphics options list in full.** PCGamingWiki confirmed FOV default **43°**, FXAA-only AA, 60 fps cap, no HDR-display support. The per-setting quality list (shadow / lighting / effects / water / shader / reflection quality) I have only via secondary summaries of Durante's analysis; the primary article was paywalled/blocked to me.
11. **Whether the final 1D LUT is artistic or a display transfer function.** The frame author explicitly does not know. Neither do I.

---

## 11. What NOT to add

Each of these would make Bellwrought read as a modern action game rather than a Souls game. The first four are the ones people reach for by reflex.

| Do not add | Why |
|---|---|
| **Vignette** | Not in DS3's frame `[CAPTURE]`, despite the middleware supporting it `[DOC]`. A vignette is a *camera* telling you where to look. Souls uses architecture and light for that. |
| **Chromatic aberration** | Same: available in YEBIS, not used `[CAPTURE + DOC]`. CA reads as "lens," and the moment the player perceives a lens the world stops being a place. |
| **Film grain** | Same. Grain hides detail; DS3's whole texture story is legible stone. |
| **ACES tonemapping** | ACES crushes the toe and desaturates the shoulder. DS3 does neither — it lifts the toe and holds midtone saturation (§2.1, §2.2). ACES will give you exactly the black-not-dark artefact the owner already hit. Use **Neutral**. |
| **Heavy bloom / lens dirt** | DS3's bloom is high-threshold and wide-and-low. Lens dirt does not exist in the frame. A bright bloom veil over a desaturated palette produces milky grey, not weight. |
| **Screen shake, hit-stop, zoom punch, chromatic pulses on hit** | Already an explicit project non-negotiable ("Do not hide weak animation with particles, hit-stop, shake, zoom, or darkness"). DS3's impact comes from animation and foley. Note this document's §11 and the project rule agree — that is not a coincidence, it is the same principle. |
| **Damage numbers, combo counters, hit markers, "PERFECT" text** | DS3 spends its one loud typographic register on "YOU DIED" and nothing else (§8). |
| **A visible sun disc in a clear blue sky** | DS3's sky is a painted panoramic dome with animated cloud layers and a horizon ribbon `[CAPTURE]`. Unity's Procedural skybox with its crisp disc is the single most recognisable "default Unity" tell. |
| **Saturated environment accents** | The colour budget is fire, blood, gold — things that hurt or help. A saturated banner or a coloured light in the arena spends the budget on nothing (§2.3). |
| **Real-time GI / heavy dynamic lighting** | DS3 is baked lightmaps + small baked cubemaps + one shadowing directional, with local lights "rarely casting shadows in practice" `[CAPTURE]`. Spending runtime budget here buys you nothing the reference has. |
| **Sharpening** | Not in the frame. Presets add it (LumaSharpen) `[COMMUNITY]`; the base game does not. |
| **Continuous background music in the hub** | Directly contradicts Tanimura's stated reason for the design `[DEV]`. The hub's silence is what makes the boss theme land. |
| **A music fade-in at the fog gate** | The transition is a hard threshold, and the abruptness is the effect `[analysis]`. |
| **Crushed pure-black shadows** | The failure mode already observed on this project. See §3.3. |

---

## 12. Where URP cannot do the DS3 thing directly

Honest gap list, for scoping. None of these are blockers for a vertical slice; all of them are decisions someone should make on purpose.

| DS3 behaviour | URP status | Cheapest workaround |
|---|---|---|
| Height fog + depth fog composited, two colours | **Not available.** URP built-in fog is one colour, Linear/Exp/Exp² `[DOC]` | Exp² fog for depth; add a fullscreen Renderer Feature for the height term, or ship without it for the slice |
| Per-pixel fog/lighting params indexed by G-buffer zone ID | **Not available.** URP Volumes blend by camera position, not per pixel `[DOC]` | One local Volume per arena with a Blend Distance; accept whole-frame granularity |
| Separate diffuse and specular light colours on one light | **Not available** in the Lit shader | Warm key + cool ambient gradient + cool reflection probes (§3.2) |
| Grading LUT interpolated between two atlases | **Available.** Two `Color Lookup` overrides blended by Volume weight; "only works correctly if they're the same size" `[DOC]` | Use it; keep every LUT at the same dimensions |
| A final per-channel 1D output remap over the whole frame including UI | **Not available** as a pipeline stage | Bake the lift into `Shadows Midtones Highlights` and author HUD colours to match (§8) |
| Physical light units (lux) for the sun | **Not available.** Lux is HDRP-only `[DOC]` | URP intensity is an arbitrary multiplier; calibrate against a mid-grey reference plane, not against a lux table |
| 8192² main shadow map | Not offered at typical URP settings | 4096 + 4 cascades over a short shadow distance |
| Half-resolution alpha particle target with depth-guided upscale | Not built in | Keep alpha particle counts low, or write a Renderer Feature |
| Planar reflections at half res | Not built in | Second camera + render texture, or skip — DS3 uses them only for water |
| Subsurface scattering on skin/wax (DS3 runs a red-tinted separable diffusion on the diffuse buffer, stencil-masked) `[CAPTURE]` | Not in URP Lit | Skip. It is invisible at boss-fight distance. |
| Godrays | Not built in | Skip for the slice, or fake with a textured light-shaft mesh (DS3's own light shafts are alpha-blended textures on simple geometry anyway `[CAPTURE]`) |

---

## 13. Sources

**Primary / strongest**
- Simon Rodriguez, *A frame analysis of Dark Souls III* (2026-02-21) — RenderDoc/PIX/Nsight capture of the shipping game. https://blog.simonrodriguez.fr/articles/2026/02/a_frame_analysis_of_dark_souls_iii.html
- Souls Modding Wiki, *DS3 GPARAM Basics* — shipped lighting/fog parameter names, example values and semantics. http://soulsmodding.wikidot.com/tutorial:ds3-gparam-basics and mirror https://soulsmodding.com/doku.php?id=tutorial%3Ads3-gparam-basics
- Silicon Studio, *YEBIS post-processing middleware* (effect list). https://www.siliconstudio.co.jp/middleware/yebis/en/
- DualShockers, *Dark Souls III Will Use YEBIS 2 By Silicon Studio to "Greatly Improve" Post Effects*. https://www.dualshockers.com/dark-souls-iii-will-use-yebis-2-by-silicon-studio-to-greatly-improve-post-effects/
- PCGamingWiki, *Dark Souls III* — settings table (FOV 43°, FXAA on/off, 60 fps cap, no HDR). https://www.pcgamingwiki.com/wiki/Dark_Souls_III

**Unity / URP documentation**
- Tonemapping Volume Override reference for URP. https://docs.unity3d.com/6000.4/Documentation/Manual/urp/post-processing-tonemapping.html
- Color Adjustments Volume Override reference for URP. https://docs.unity3d.com/6000.1/Documentation/Manual/urp/Post-Processing-Color-Adjustments.html
- Shadows Midtones Highlights Volume Override reference for URP. https://docs.unity3d.com/6000.1/Documentation/Manual/urp/Post-Processing-Shadows-Midtones-Highlights.html
- Bloom Volume Override reference for URP. https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-bloom.html
- Vignette Volume Override reference for URP. https://docs.unity3d.com/6000.0/Documentation/Manual/urp/post-processing-vignette.html
- Color Lookup Override reference for URP. https://docs.unity3d.com/6000.1/Documentation/Manual/urp/post-processing-color-lookup.html
- Understand volumes in URP (local volumes, blend distance, priority). https://docs.unity3d.com/6000.0/Documentation/Manual/urp/Volumes.html
- Troubleshooting shadows in URP / Shadows in URP (cascades, bias). https://docs.unity3d.com/6000.4/Documentation/Manual/urp/shadows-troubleshooting-urp.html
- Reflection Probes in URP. https://docs.unity3d.com/6000.0/Documentation/Manual/urp/lighting/reflection-probes-introduction.html
- Physical light units (HDRP — cited to show URP does *not* have them). https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@14.0/manual/Physical-Light-Units.html
- Kronnect, *Fog in Unity URP: The Complete Guide* (URP built-in fog modes and limits). https://kronnect.com/company/blog/fog-in-unity-urp-complete-guide/

**Audio**
- Game Developer, *The Sound of Dark Souls*. https://www.gamedeveloper.com/audio/the-sound-of-dark-souls
- First Person Scholar, *Sonic Spaces in Dark Souls* (contains the Tanimura quote, via Destructoid 2016). https://www.firstpersonscholar.com/sonic-spaces-in-dark-souls/
- Fextralife, *When Music and Lore Converge: A Dark Souls 3 Music Analysis*. https://fextralife.com/when-music-and-lore-converge-a-dark-souls-3-music-analysis/
- *From epic fail to epic music: music, silence and failure on Dark Souls 3* — located but not retrievable (403 on both Academia.edu and ResearchGate). https://www.researchgate.net/publication/355096297
- Tone Glow, *Tune Glue 023: Yuka Kitamura*. https://toneglow.substack.com/p/tune-glue-023-yuka-kitamura
- Discogs, *Dark Souls III (Original Game Soundtrack)* — composer/track credits. https://www.discogs.com/master/1215445

**Community / modding (colour, lighting, HUD)**
- *Lothric Unfiltered* (TKGP) — averages global-lighting and distance-fog RGB to remove per-area tints; optional fog removal and bloom removal. https://www.nexusmods.com/darksouls3/mods/295
- DSOGaming coverage of the same. https://www.dsogaming.com/news/this-dark-souls-3-mod-completely-removes-the-color-tint-from-the-game/
- *Full Dynamic Range Fix*. https://www.nexusmods.com/darksouls3/mods/1797
- *Hollow Lighting* / *No Artificial Lighting* — gparam-level lighting overhauls. https://www.nexusmods.com/darksouls3/mods/602 · https://www.nexusmods.com/darksouls3/mods/1679
- HereticFX ReShade preset (explicit parameter values). https://sfx.thelazy.net/games/preset/5548/
- Rekindled FX v1.2 ReShade preset (shader chain incl. CA + Vignette). https://sfx.thelazy.net/games/preset/5431/
- *True Minimalist HUD* / *Minimalistic HUD*. https://www.nexusmods.com/darksouls3/mods/818 · https://www.nexusmods.com/darksouls3/mods/585
- color-hex, Dark Souls Remastered palette (`#1b1a17 #38322b #695442 #a78a6d #f4efde`). https://www.color-hex.com/color-palette/106718
- Bramasole, *The Ultimate Methodology of creating Souls-like Level* (half-height props; empty space in boss scenes). https://medium.com/@bramasolejm030206/preface-ec08bc1459d0
- Game Developer, *How Dark Souls' concept art may have deep ties to its environmental design* (focal-point composition). https://www.gamedeveloper.com/design/how-dark-souls-concept-art-may-have-deep-ties-to-its-environmental-design
- Game Rant, *Comparing The Fog Walls in All FromSoftware Games*. https://gamerant.com/fromsoftware-games-fog-walls-dark-souls-elden-ring-bloodborne/
- PC Gamer, *Durante's Dark Souls 3 port analysis* (accessed via search summary only; full article blocked). https://www.pcgamer.com/durantes-dark-souls-3-port-analysis/

---

## 14. If only three things get implemented

1. **Fix the black floor before touching any Volume.** Shadow Strength 0.75, Gradient ambient with a cool non-black Sky colour, then verify with a histogram. Everything else in this document is cosmetic on top of a scene that has light in its shadows.
2. **Warm key, cool ambient, saturation only in the midtones.** Three settings; they carry most of the palette.
3. **Delete the vignette, the CA and the grain, and set Tonemapping to Neutral.** The reference game had all of those available in licensed middleware and shipped none of them.
