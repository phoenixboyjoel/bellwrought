# AUDIT_atmosphere.md — what the frame and the soundscape actually consist of

Lane **H-A2**, 2026-09-22. Read-only audit. HEAD `bb49f1f` (Wave G), working tree clean apart from
`Docs/WaveH/` and `TestResults/`. No aesthetic recommendations here by instruction — this is an inventory.

Scope: the arena (`Assets/Bellwrought/Scenes/Bosses/Morrowfang.unity`, "Courtyard of the First Toll") and the hub
(`Assets/Bellwrought/Scenes/Hub.unity`, "Unrung Cloister"), with the Combat Lab and Capture Stage cited where they
disagree with the arena.

Both scenes are generated. Generator is source of truth; every number below was **also** read back out of the
committed `.unity` YAML, and where the two disagree it is called out. They agree everywhere I checked.

---

## 1. The frame, as numbers

### 1.1 Lights (arena)

| Light | Type | Enabled | sRGB colour | Hex | Intensity | Approx. CCT | Elevation | Bearing (Euler Y) | Shadows | Set at |
|---|---|---|---|---|---|---|---|---|---|---|
| `KeyLight` | Directional | yes | (1.000, 0.894, 0.737) | `#FFE4BC` | **1.15** | ~4590 K | 46° | 205° | **Soft, strength 0.62**, bias 0.05 / normal 0.4 | gen `MorrowfangArenaSceneGenerator.cs:503-511`; scene `Morrowfang.unity:917,933,950,959,960,965-970` |
| `FillLight` | Directional | yes | (0.616, 0.706, 0.839) | `#9DB4D6` | **0.46** | ~11 340 K | 12° | 25° | None | gen `:515-522`; scene `:9285,9301,9318,9327,9328,9333-9334` |
| `RimLight` | Directional | yes | (0.910, 0.941, 1.000) | `#E8F0FF` | **0.32** | ~7540 K | 10° | 115° | None | gen `:525-532`; scene `:23730,23746,23763,23772,23773,23778-23779` |
| `FillLight_Phase2` | Directional | **NO — GameObject inactive** | (0.784, 0.557, 0.227) | `#C88E3A` | 0.55 | ~2840 K | 18° | 0° | None | gen `:534-542`; scene `:2619,**2635 (`m_IsActive: 0`)**,2652,2661,2662` |

Every light has `m_CullingMask: 4294967295` (all layers), `m_RenderingLayerMask: 1`, `m_UseColorTemperature: 0`
(so `m_ColorTemperature: 6570` is inert and the serialized RGB is the whole colour), `m_BounceIntensity: 1`,
`m_Lightmapping: 4` (Realtime). `RenderSettings.m_Sun` points at `KeyLight` (`Morrowfang.unity:40`).

**There are four lights in the arena and no others.** No point lights, no spot lights, no area lights, no emissive
materials (see §1.4), no light probes, no reflection probes, no baked lightmap
(`m_LightingDataAsset: {fileID: 20201, guid: 0000…f000…}` = the built-in default, `Morrowfang.unity:96`).

### 1.2 Key-to-fill and where the light comes from

Computed from the serialized colours (sRGB → linear) × intensity, weighted by Rec.709 luminance.

| Quantity | Value |
|---|---|
| Key luminous weight (linear Y × intensity) | **0.924** |
| Fill | 0.206 |
| Rim | 0.277 |
| Flat ambient (linear Y) | **0.061** |
| **key : fill** (raw intensity) | 2.50 : 1 |
| **key : fill** (luminance) | **4.50 : 1** |
| **key : (fill + rim)** | 1.91 : 1 |
| **key : (fill + rim + ambient)** | **1.70 : 1** |

Irradiance reaching a surface, by normal (ambient is constant across all normals because the mode is Flat):

| Surface normal | Directional Y | Ambient Y | Total | **Ambient share** |
|---|---|---|---|---|
| Floor (+Y) | 0.756 (key 0.665 @ N·L 0.72, fill 0.043, rim 0.048) | 0.061 | 0.817 | **7.5 %** |
| North-facing wall (+Z) | 0.697 (key 0.582, rim 0.115) | 0.061 | 0.759 | 8 % |
| West-facing (−X) | 0.333 (rim 0.248, fill 0.085) | 0.061 | 0.394 | 16 % |
| East-facing (+X) | 0.271 (key only) | 0.061 | 0.333 | 18 % |
| **South-facing wall (−Z)** | 0.182 (fill only, key N·L = 0) | 0.061 | 0.243 | **25 %** |

So: **local lights 0 %, directional 75–92 %, ambient 8–25 %.** Nothing is ambient-washed. The previous wave's
black-floor bug was diagnosed and fixed as an outline-shader slope bug, not by raising ambient, and the fix is in the
shipped shader (`Assets/Bellwrought/Art/VFX/Shaders/Outline.shader:104` `facing = saturate(dot(n, viewDirWS))`,
`:106` `depthMask = step(_DepthThreshold, depthEdge * facing)`).

**Cast-shadow depth.** `shadowStrength = 0.62`, so a shadowed floor pixel still receives 38 % of the key:

| | Irradiance Y | |
|---|---|---|
| Floor, lit | 0.817 | |
| Floor, in the key's shadow | 0.405 | |
| **Cast-shadow contrast on the floor** | **2.02 : 1** | (would be 5.37 : 1 at `shadowStrength = 1.0`) |

### 1.3 Ambient and environment (all five scenes)

| Scene | `m_Fog` | `m_AmbientMode` | Ambient colour (sRGB) | Ambient linear Y | Skybox material | Line |
|---|---|---|---|---|---|---|
| **Morrowfang (arena)** | **0** | **3 = Flat** | (0.272, 0.274, 0.292) | **0.0614** | `m_sky_courtyard.mat` | `Morrowfang.unity:17,23,27,29` |
| Hub (cloister) | 0 | 3 = Flat | (0.280, 0.290, 0.330) | 0.0703 | `m_sky_cloister.mat` | `Hub.unity:17,23,27,29` |
| CombatLab | 0 | 3 = Flat | (0.260, 0.270, 0.300) | 0.0596 | **none** (`fileID: 0`) | `CombatLab.unity:17,23,27,29` |
| CaptureStage | 0 | 3 = Flat | (0.260, 0.270, 0.300) | 0.0596 | none | `CaptureStage.unity:17,23,27,29` |
| Title | 0 | 3 = Flat | (0.100, 0.110, 0.140) | 0.0117 | built-in Default-Skybox | `Title.unity:17,23,27,29` |
| Bootstrap | 0 | **0 = Skybox** | (0.212, 0.227, 0.259) *(unused in Skybox mode)* | — | built-in Default-Skybox | `Bootstrap.unity:17,23,27,29` |

Arena ambient is set by `SkyGenerator.ApplySky` (`Assets/Bellwrought/Scripts/UI/Editor/SkyGenerator.cs:184-186`,
which also sets `RenderSettings.fog = false` at `:187`) from the constant `ArenaAmbient` at
`MorrowfangArenaSceneGenerator.cs:562`. `m_AmbientIntensity: 1` (`Morrowfang.unity:26`). In Flat mode Unity uses
`m_AmbientSkyColor` alone; `m_AmbientEquatorColor` / `m_AmbientGroundColor` are inert.

**Are the darks crushed or lifted?** Neither. Measured on the current arena stills (§6): the 5th-percentile luma
is byte **20.5–21.3** and the fraction of pixels with max-channel ≤ 12 ("crushed to near-black") is **0.9–1.8 %**.
Those crushed pixels are the unlit backdrop silhouettes (`_BaseColor` 0.095/0.084/0.076 → byte 22 luma, linear Y
0.0080, `Art/VFX/Sky/m_backdrop_courtyard.mat:68`) and the sky's zenith/ground bands. **Every lit surface in the
playable space sits between byte 46 and byte 167** — see the predicted table below, which matches the measured
stills to within a few bytes.

| Surface | Albedo hex | Albedo linear Y | Lit byte | In-shadow byte | Set at |
|---|---|---|---|---|---|
| Floor stone | `#4C4944` | 0.067 | **66** | 46 | `MorrowfangArenaSceneGenerator.cs:51,101` |
| Wall | `#6B665E` | 0.134 | 93 | 66 | `:52,102` |
| Inlay (brass, metallic 0.60) | `#8A6F3E` | 0.171 | 105 | 74 | `:53,103` |
| Arch | `#777167` | 0.167 | 103 | 74 | `:54,104` |
| Bell (brass, metallic 0.80) | `#A8864A` | 0.259 | 127 | 91 | `:55,105` |
| Wax band | `#C9B58F` | 0.475 | **167** | 121 | `:56,106` |
| Backdrop silhouette (unlit) | 0.095/0.084/0.076 | 0.008 | **22** | n/a | `SkyGenerator.cs:128` |

### 1.4 Materials

All six arena materials: **`_EmissionColor: {0,0,0,1}`, no textures bound** (`_BaseMap.m_Texture: {fileID: 0}`),
flat base colour only. `Assets/Bellwrought/Art/Arenas/Morrowfang/m_courtyard_{stone,wall,inlay,arch,bell,wax}.mat`.
Smoothness 0.18 / 0.22 / 0.42 / 0.24 / 0.50 / 0.45; metallic 0 / 0 / 0.60 / 0 / 0.80 / 0.
Authored by `MorrowfangEditorPaths.EnsureMaterial(… emission: Color.black, emissive: false)`
(`MorrowfangArenaSceneGenerator.cs:101-106`).

**Consequence: there is no surface in the arena that can exceed 1.0 in linear, so there is nothing for a bloom or a
tonemapper to act on above white even if one were present.** The brightest thing that can appear is the wax band at
linear 0.39 (byte 167) and the sky's amber glow at linear 0.086 (byte 117 in the red channel).

### 1.5 Post-processing

**The arena has no `Volume` at all.** Grep for `sharedProfile` across `Assets/`:

| Scene | Volume? | Profile | Line |
|---|---|---|---|
| **Morrowfang (arena)** | **NONE** | — | — |
| Hub | yes, global, priority 0, weight 1 | `HubVolumeProfile` | `Hub.unity:8565` |
| CombatLab | yes | `LabVolumeProfile` | `CombatLab.unity:7659` |
| CaptureStage | yes | `LabVolumeProfile` | `CaptureStage.unity:9114` |

No runtime code ever creates one: `AddComponent<Volume>()` appears only in
`Scripts/Hub/Editor/HubSceneGenerator.cs:409` and `Scripts/Capture/Editor/LabSceneBuilder.cs`.

So the arena's post stack is **entirely** the URP Default Volume Profile, which is applied globally to every scene
(`Settings/UniversalRenderPipelineGlobalSettings.asset:362-365` → guid `ab09877e…` =
`Assets/Bellwrought/Settings/DefaultVolumeProfile.asset`). That profile is Unity's stock all-neutral one — every
override is `m_OverrideState: 1` and `active: 1`, so it **actively forces** these values:

| Override | In the profile? | Value the arena ships with | Line (`DefaultVolumeProfile.asset`) |
|---|---|---|---|
| **Tonemapping** | yes, active | **mode = 0 = None** | `:212,215-217` |
| **Color Adjustments** | yes, active | post-exposure **0**, contrast **0**, saturation **0**, hue shift 0, colour filter (1,1,1,1) | `:159-186` |
| **White Balance** | yes, active | temperature 0, tint 0 | `:408-415` |
| **Shadows-Midtones-Highlights** | yes, active | all (1,1,1,0); shadows 0→0.3, highlights 0.55→1 | `:548-575` |
| **Lift-Gamma-Gain** | yes, active | all (1,1,1,0) | `:13-30` |
| **Split Toning** | yes, active | shadows/highlights 0.5 grey, balance 0 | `:35-50` |
| **Channel Mixer** | yes, active | identity (100/0/0, 0/100/0, 0/0/100) | `:938-963` |
| **Bloom** | yes, active | **intensity 0**, threshold 0.9, scatter 0.7, HQ filtering off | `:358-400` |
| **Vignette** | yes, active | **intensity 0**, smoothness 0.2, colour black | `:882-906` |
| **Chromatic Aberration** | yes, active | **intensity 0** | `:853-858` |
| **Film Grain** | yes, active | **intensity 0**, type 0, response 0.8 | `:187-208` |
| **Depth of Field** | yes, active | **mode 0 = Off** | `:791-830` |
| **Motion Blur** | yes, active | **intensity 0**, mode 0 | `:95-112` |
| **Lens Distortion** | yes, active | **intensity 0** | `:910-934` |
| Color Curves | yes, active | identity | `:582-767` |
| Color Lookup | yes, active | contribution 0, no texture | `:771-787` |
| Panini Projection | yes, active | distance 0 | `:293-308` |
| Screen-Space Lens Flare | yes, active | intensity 0 | `:481-544` |
| Probe Volumes Options | yes, active | defaults | `:312-354` |

Present in the asset file as **orphan sub-assets but NOT in the `components:` list** (`:449-471`), so they do
nothing: `OutlineVolumeComponent` (`:79`), `OasisFogVolumeComponent` (`:265`), and four URP editor-test components.

For contrast, the two scenes that **do** carry a Volume both override two things and nothing else:

| | Hub | CombatLab / CaptureStage |
|---|---|---|
| Tonemapping mode | **1 = Neutral** (`HubVolumeProfile.asset:28-33`) | **1 = Neutral** (`LabVolumeProfile.asset:13-18`) |
| Bloom | skipIterations 1, threshold **1.2**, intensity **0.22**, scatter 0.7 (`:68-82`) | threshold 1.2, intensity **0.25**, scatter 0.7 (`:68-82`) |

**The arena is the only playable room in the game with no tonemapper.** D-016 specifies "bloom threshold ≥ 1.2;
… Neutral tonemapping" (`Docs/DECISIONS.md:141-142`); the arena satisfies neither, because it has no Volume to
satisfy them with.

Post-processing *is* enabled on the arena camera — `m_RenderPostProcessing: 1` (`Morrowfang.unity:6300`),
`m_VolumeLayerMask.m_Bits: 1` (Default layer), `m_VolumeFrameworkUpdateModeOption: 2` (use pipeline setting; the
pipeline's `m_VolumeFrameworkUpdateMode: 0` = Every Frame, `PC_RPAsset.asset:94`). So the uber-post pass runs; it
just has nothing to do.

### 1.6 Fog

| Field | Value | Line |
|---|---|---|
| `m_Fog` | **0 — OFF** | `Morrowfang.unity:17` |
| `m_FogColor` | (0.5, 0.5, 0.5, 1) — Unity's untouched default | `:18` |
| `m_FogMode` | 3 = ExponentialSquared | `:19` |
| `m_FogDensity` | 0.01 | `:20` |
| `m_LinearFogStart` / `End` | 0 / 300 | `:21-22` |

Fog is off in **every** scene in the project (`Bootstrap:17`, `Morrowfang:17`, `CombatLab:17`, `Hub:17`,
`Title:17`, `CaptureStage:17`), and `SkyGenerator.ApplySky` explicitly writes `RenderSettings.fog = false`
(`SkyGenerator.cs:187`). The colour, mode and density are Unity defaults that nothing in this repository chose.

### 1.7 URP asset and quality

`ProjectSettings/QualitySettings.asset:6` `m_CurrentQuality: 1` = the **PC** tier, whose
`customRenderPipeline` guid `4b83569d…` = `Assets/Bellwrought/Settings/PC_RPAsset.asset`
(`QualitySettings.asset:113-114`; same asset in `GraphicsSettings.asset:40`). Its single renderer is
`PC_Renderer.asset` (`PC_RPAsset.asset:19-20`).

| Setting | Value | Line |
|---|---|---|
| HDR | **on**, `m_HDRColorBufferPrecision: 0` (32-bit) | `PC_RPAsset.asset:26-27` |
| **MSAA** | **1 = Disabled** | `:28` |
| Render scale | **1.0** | `:29` |
| Depth texture / opaque texture | on / on, opaque downsample 2× bilinear | `:22-24` |
| Main light | Per-Pixel, shadows on, shadowmap **2048** | `:44-46` |
| Additional lights | Per-Pixel, limit 4, shadows on, 2048 | `:47-53` |
| **Shadow distance** | **50 m** | `:57` |
| **Cascade count** | **4** | `:58` |
| **Cascade 4 splits** | **0.123 / 0.2926 / 0.536** → 6.15 m / 14.6 m / 26.8 m / 50 m | `:61` |
| Cascade border | 0.1078 | `:62` |
| Shadow depth / normal bias | 0.1 / 0.5 | `:63-64` |
| **Soft shadows** | supported, quality **3 = High** | `:66,69` |
| Conservative enclosing sphere | 1 | `:67` |
| SRP batcher | on | `:72` |
| **Colour-grading mode** | **0 = LDR**, LUT size 32 | `:80-81` |
| Volume framework update | 0 = Every Frame | `:94` |
| Rendering mode | **2 = Forward+** | `PC_Renderer.asset:52` |
| Native render pass | on | `:41` |
| Render Graph | on (`m_EnableRenderCompatibilityMode: 0`) | `UniversalRenderPipelineGlobalSettings.asset:367-370` |

Camera-side AA: `m_Antialiasing: 0` = **None** (`Morrowfang.unity:6301`). With MSAA disabled in the pipeline asset
and post-AA None on the camera, **the game currently ships with no anti-aliasing of any kind.**

**Renderer features — exactly two**, both active (`PC_Renderer.asset:27-29`):

| Feature | Setting | Value | Line |
|---|---|---|---|
| **ScreenSpaceAmbientOcclusion** | Method | 0 = Blue Noise | `PC_Renderer.asset:94` |
| | Downsample | 0 (full res) | `:95` |
| | After Opaque | 0 | `:96` |
| | Source | 1 = DepthNormals | `:97` |
| | Normal quality | 1 = Medium | `:98` |
| | **Intensity** | **0.4** | `:99` |
| | **Direct Lighting Strength** | **0.25** | `:100` |
| | **Radius** | **0.3 m** | `:101` |
| | Sample count | 1 = Medium | `:102` |
| | Blur quality | 0 = High | `:103` |
| | Falloff | 100 | `:104` |
| **Bellwrought Outline** | thickness | 1.4 px (fixed, 1080p) | `:73` |
| | depth threshold | 0.006 | `:74` |
| | normal threshold | 0.42 | `:75` |
| | colour | (0.04, 0.035, 0.03) → byte (10, 9, 8) | `:76` |
| | fade distance | 20 m (ramp starts at 12 m) | `:77` |
| | injection point | 300 = AfterRenderingOpaques | `:78` |

SSAO's practical reach, from the parameter semantics: it removes the ambient term (which is only 7.5 % of floor
irradiance) and scales the direct term by at most `DirectLightingStrength = 0.25`. The **ceiling** on how much a
fully-occluded floor pixel can darken is therefore `(0.756 × 0.75) / 0.817 = 0.69`, i.e. a **1.44 : 1 step at
absolute maximum**, and `Intensity = 0.4` will not reach that ceiling. Flagged as an arithmetic bound derived from
the settings, **not** measured in a render.

---

## 2. What does not exist

This is the useful part. Everything here was searched for and is absent, not merely un-tuned.

### Rendering

1. **No `Volume` in the arena scene.** Not disabled — absent. Hub, CombatLab and CaptureStage each have one; the
   only real fight in the game does not.
2. **No tonemapping in the arena.** Falls through to `DefaultVolumeProfile`'s forced `mode = 0 = None`. The hub is
   Neutral-tonemapped; the arena is not. D-016 specifies Neutral (`Docs/DECISIONS.md:142`).
3. **No Color Adjustments anywhere in the project.** No post-exposure, no contrast, no saturation, no colour filter
   — the only Color Adjustments override in the repo is the neutral one in the default profile.
4. **No White Balance, no Shadows-Midtones-Highlights, no Lift-Gamma-Gain, no Split Toning, no Channel Mixer, no
   Color Curves, no Color Lookup (LUT)** authored anywhere. All exist only as neutral entries in the default profile.
5. **No Bloom in the arena** (default profile forces intensity 0). Hub and Lab have bloom at 0.22 / 0.25.
6. **No Vignette anywhere.** `SampleSceneProfile.asset:35-51` has one at intensity 0.2 but that asset is
   **not referenced by any scene, renderer or global setting** — it is dead.
7. **No Film Grain, no Chromatic Aberration, no Lens Distortion, no Panini Projection.** *(Absence is arguably
   correct for the last three; stated for completeness.)*
8. **No Depth of Field, no Motion Blur.** *(Absence of DoF is arguably correct for a boss-rush; stated.)*
9. **No fog, in any scene.** The serialized fog colour is Unity's stock 50 % grey and has never been touched.
10. **No anti-aliasing.** MSAA disabled (`PC_RPAsset.asset:28`), camera AA None (`Morrowfang.unity:6301`).
11. **No emissive material in the arena.** All six are `_EmissionColor: (0,0,0)`. Nothing can bloom.
12. **No textures on any arena material.** Every `_BaseMap` is `{fileID: 0}`.
13. **No point, spot or area light anywhere in the game.** Four directionals in the arena, three in the hub/lab.
14. **No light probes, no reflection probes, no baked lighting, no Adaptive Probe Volumes.** `m_LightingDataAsset`
    is the built-in default (`Morrowfang.unity:96`); every renderer has
    `m_LightProbeVolumeOverride: {fileID: 0}`.
15. **No `ParticleSystem` in the arena scene** (`grep -c ParticleSystem Morrowfang.unity` → 0). The thirteen VFX
    prefabs in `Art/VFX/Prefabs/` are all combat-event one-shots spawned by `CombatVfxBinder`. There is **no
    persistent atmospheric emitter** — no dust, no embers, no motes, no god rays. D-016 budgets "≤ 3 emitters per
    arena" (`Docs/DECISIONS.md:141`); the arena currently uses 0.
16. **`FillLight_Phase2` is authored, disabled, and never enabled by anything.** The generator comment says
    "enabled by presentation at the phase transition" (`MorrowfangArenaSceneGenerator.cs:542`) and §16.6 calls for
    the phase change to alter the lighting, but `grep -rn "FillLight_Phase2\|Bell_Crack"` over all non-Editor
    runtime code returns **nothing**. The same is true of `Bell_Crack_Phase2` (`:464-465`, and `Bell_Silent` at `:461`). **The phase-two
    lighting and bell-crack beat does not fire.**

### Audio

17. **No ambient bed in the arena — or anywhere.** The `Ambience` bus exists (`Scripts/UI/Audio/AudioBus.cs:9`),
    is given 2 pooled voices (`AudioRouter.cs:31`) and has a gain in all eight snapshots
    (`AudioSnapshotTable.cs:17-24`), and **zero cues are assigned to it** (`Audio/Generated/manifest.json`, 66 cues,
    buses: Impacts 25, Weapons 18, Player 16, Boss 1, Telegraphs 2, UI 4).
18. **No music.** Same story: `Music` bus exists, is mixed in every snapshot, has zero cues.
19. **No looping cue of any kind.** Every one of the 66 manifest cues has `loop: false`.
20. **No footsteps.** No cue id in the manifest or in any runtime string literal contains `foot`, `step`, or
    anything equivalent. A 4.2 m/s boss and a rolling player move in silence on stone.
21. **No boss vocalisations.** The `Boss` bus has **exactly one** cue, `break.burst`. No roar, growl, breath, snarl,
    chain-drag or hoof-fall is bound to Morrowfang. (`synth_sfx.py`'s header advertises "formant-noise
    vocalizations", "hoof compression" and "chain-drag grains" as available synth primitives — they are used as
    *layers inside impact cues*, not as boss voice cues.)
22. **No AudioSource or AudioListener in the arena scene** (`grep -c` → 0). The only `AudioListener` in the project
    is on the camera rig prefab (`Prefabs/Camera/CameraRig.prefab:89`) plus one in `Title.unity:1567`. All voices
    are pooled at runtime by `AudioRouter`.
23. **No reverb zone, no `AudioMixer` asset.** The mix is code-only — `AudioRouter`'s header records that the
    AudioMixer asset has no creation API, so buses and snapshots are a hand-rolled gain table
    (`AudioRouter.cs:2-6`).

### UI / moment

24. **No visual death screen.** `DeathScreenRequested` is published by `CombatResolver.cs:748` and has **exactly one
    subscriber in the entire project**: `CombatAudioBinder.cs:116`, which plays `ui.death_screen` and nothing else
    (`:373`). There is no "YOU DIED" panel, no full-screen treatment, no fade, no retry prompt bound to it.
25. **No HUD fade or recession.** There is no `CanvasGroup` on the HUD prefab or in its generator, and no alpha is
    animated anywhere. Every HUD element is binary enabled/disabled.
26. **No screen-space treatment on low health, on the phase transition, or on the Break window.** D-016's "no
    full-screen flash" is satisfied by there being no full-screen anything.

---

## 3. Lighting — detail

The rig is deliberate and recent. `MorrowfangArenaSceneGenerator.cs:470-497` records that before Wave E lane E5 the
arena had **one** directional light and never touched `RenderSettings` at all — it shipped on `AmbientMode.Skybox`
with `m_Sun: {fileID: 0}` and an un-authored probe of Unity's stock noon skybox. The current three-light rig plus
flat ambient landed 2026-09-20 (`Docs/WaveE/E5_WORLD.md:41-62`).

What that rig is doing, geometrically: the key comes from bearing 205° at 46° elevation, so its direction of travel
is (−0.294, −0.719, −0.629). **The floor takes N·L = 0.72 from the key** — the floor is the best-lit surface in the
room. The fill (12° elevation) and rim (10°) are deliberately low so they land on vertical faces rather than on the
floor; E5 records they add 0.15 to the floor's 0.83 of key irradiance (+18 %) while adding 0.44 and 0.36 to the
south- and west-facing walls that previously had nothing (`E5_WORLD.md:52-56`).

Net effect on frame contrast:

- Brightest lit surface in the room: wax band, **byte 167**.
- Darkest lit surface: floor in the key's shadow, **byte 46**.
- **Range across every lit surface in the arena: 46 → 167, about 3.6 : 1 in byte, 5.8 : 1 in linear.**
- Cast-shadow step on the floor: **2.02 : 1** (`shadowStrength 0.62`).
- Contact-shadow (SSAO) step: bounded above at **1.44 : 1**, in practice less.
- **Skyline-against-sky step: 5.3 : 1 against the general horizon, 10.7 : 1 at the glow bearing.** The highest-contrast
  edge in the frame is the one at the very back.

Shadow coverage is good: 4 cascades over 50 m with splits at 6.15 / 14.6 / 26.8 / 50 m, 2048 shadowmap, soft
shadows at High. The arena is 25 m across, so the whole playable space sits inside cascades 0–1.

---

## 4. Ambient and environment — detail

`AmbientMode.Flat` at (0.272, 0.274, 0.292), linear Y 0.0614, CCT ≈ 7200 K (slightly cool, deliberately, so brass
and amber read warm against it — `MorrowfangArenaSceneGenerator.cs:555-562`). The value sits between the Combat
Lab's (0.26, 0.27, 0.30) and the Hub's (0.28, 0.29, 0.33).

**Darks are lifted, not crushed, and the lift is small.** Measured across five current arena stills: 0.9–1.8 % of
pixels are crushed (max channel ≤ 12), 0 % are blown (luma ≥ 245). The crushed pixels are the *unlit backdrop
silhouettes* and the sky's ground band, both of which are authored flat colours rather than lighting outcomes. E5
records that the silhouette colour was deliberately **lifted** from 0.062/0.048 because at those values "the masses
photographed as pure black holes in the sky rather than as shapes with a top edge" (`SkyGenerator.cs:122-128`); at
the current 0.095/0.084/0.076 they still measure byte 22.

The skybox is a custom gradient shader, `Bellwrought/Skybox`
(`Assets/Bellwrought/Art/VFX/Shaders/Skybox.shader`), instanced as `m_sky_courtyard.mat`:

| Property | Value (sRGB) | Byte | Linear Y |
|---|---|---|---|
| `_Zenith` | (0.050, 0.054, 0.072) | (13, 14, 18) | 0.0044 |
| `_Horizon` | (0.290, 0.216, 0.106) | (74, 55, 27) | 0.0427 |
| `_Ground` | (0.030, 0.026, 0.022) | (8, 7, 6) | 0.0021 |
| `_GlowColor` | (0.460, 0.285, 0.086) | (117, 73, 22) | 0.0858 |
| `_GlowAzimuth` | 25° (= the key's bearing) | | |
| `_GlowTightness` / `_GlowHeight` | 4.5 / 0.24 | | |
| `_HorizonFalloff` / `_GroundFalloff` | 1.30 / 2.2 | | |
| `_Exposure` | 1 | | |

Source: `Art/VFX/Sky/m_sky_courtyard.mat:27-38`, authored from `SkyGenerator.cs:106-109,172-181`.
`SkyGenerator.cs:100-104` records that these are **display (sRGB) values**, verified by round-trip: the outline
feature's authored (0.04, 0.035, 0.03) photographs at byte (10, 9, 8).

Ambient does not come from this sky — mode is Flat, so the sky is a picture, not a light. `SkyGenerator.cs:132-146`
states that explicitly as the intent.

---

## 5. Fog — detail

Fog is **off**. There is therefore no aerial perspective and no atmospheric depth cue of any kind in the frame.

The question "does distant geometry resolve into the sky or silhouette against it" has a hard answer: **it
silhouettes, at the highest contrast in the frame.** The 67 backdrop masses (50 roofs + 17 towers, counted from
`Morrowfang.unity`) are unlit `Universal Render Pipeline/Unlit` cubes at 88–93 m radius with
`shadowCastingMode = Off`, `receiveShadows = false`, no colliders, `BatchingStatic`
(`SkyGenerator.cs:255-267`). They render at a fixed byte 22 regardless of anything. Against the sky's horizon band
(linear Y 0.0427) that is **5.3 : 1**; against the amber glow at bearing 25° (linear Y 0.0858) it is **10.7 : 1**.
They are also **beyond the outline's 20 m fade** (`PC_Renderer.asset:77`), so they carry no line either.

For comparison, the arena's own wall reads at byte 93 lit — i.e. **the wall is darker than the sky glow behind it
(byte 117 in red)**, and the backdrop city is darker than everything.

Fog colour vs sky: the serialized `m_FogColor` is (0.5, 0.5, 0.5) — neutral 50 % grey, roughly 12× brighter than
the zenith and a completely different hue from the horizon. It is Unity's untouched default and was never intended
to match anything.

---

## 6. Colour, measured

**Frames analysed.** No frames exist under `Logs/**` for the arena — `Logs/offline/` contains 22 PNGs, all of them
hub or menu shots from 2026-09-06 (pre-dating every Wave E/F/G change), and `Captures/` contains no PNGs at all.
Current arena frames **do** exist, on the media drive:

`Q:\PFS-Media\artifacts\BELLW\wave-g\g1-camera\` — 22 stills, written 2026-09-21 21:59, README generated
2026-09-22 04:59:06Z, produced by `OrbitCameraEvidence.Capture` against the committed scenes at HEAD. These are
edit-mode `Camera.Render()` to an sRGB `ARGB32` RenderTexture with `data.renderPostProcessing = true` and
`renderShadows = true` (`Scripts/Camera/Editor/OrbitCameraEvidence.cs:398-411`), so they **do** include the post
stack (such as it is) and shadows. 1920×1080.

Analysed with Python 3.14.4 / PIL 12.2.0 / numpy 2.5.2. `luma` = Rec.709 weighted sRGB byte; `linY` = the same
after sRGB→linear.

| Frame | luma mean | p5 | p50 | p95 | linY mean | linY p5 | linY p50 | linY p95 | sat mean (HSV S) | crushed % | blown % | luma max |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `courtyard_01_entrance_rest` | 69.8 | 21.2 | 70.7 | 107.3 | 0.0755 | 0.0076 | 0.0642 | 0.1485 | 0.359 | 1.47 | 0.0 | 207.8 |
| `courtyard_03_midcourt_free` | 68.8 | 21.3 | 77.5 | 94.2 | 0.0694 | 0.0077 | 0.0769 | 0.1147 | 0.368 | 1.09 | 0.0 | — |
| `courtyard_04_midcourt_lock` | 69.1 | 21.3 | 78.3 | 94.1 | 0.0702 | 0.0077 | 0.0784 | 0.1145 | 0.352 | 0.92 | 0.0 | 207.6 |
| `courtyard_05_north_wall_outward` | 60.6 | 21.2 | 62.1 | 93.7 | 0.0596 | 0.0076 | 0.0490 | 0.1189 | 0.386 | 1.78 | 0.0 | — |
| `courtyard_06_east_wall_lookdown` | 67.6 | 42.9 | 70.1 | 115.0 | 0.0676 | 0.0251 | 0.0617 | 0.1778 | 0.396 | 0.58 | 0.0 | — |
| `courtyard_07_entrance_lock` | 69.3 | 20.5 | 74.6 | 106.4 | 0.0752 | 0.0073 | 0.0723 | 0.1461 | 0.340 | 1.66 | 0.0 | — |
| `courtyard_g1_lock_04m_waveG` *(the fighting range)* | 65.7 | 20.5 | 75.2 | 92.6 | 0.0663 | 0.0073 | 0.0725 | 0.1125 | 0.355 | 1.25 | 0.0 | — |
| `courtyard_02_entrance_lookup` | 55.1 | 35.4 | 52.7 | 87.1 | 0.0452 | 0.0176 | 0.0362 | 0.0990 | 0.428 | 0.72 | 0.0 | — |

Distribution shape for `courtyard_04_midcourt_lock` (the hard-lock frame):

```
p0.1  8.9 | p1 13.6 | p5 21.3 | p25 57.5 | p50 78.3 | p75 85.0 | p95 94.1 | p99 121.4 | p99.9 167.7 | max 207.6
>8 100.0%  >16 99.0%  >32 83.4%  >64 69.3%  >96 2.7%  >128 0.9%  >160 0.5%  >192 0.0%
mean RGB: 80.9 / 67.4 / 50.6
```

**What that says numerically.** The median pixel is byte 78. 95 % of the frame is below byte 94. Fewer than 1 % of
pixels are above byte 128 and **0 % are above 192**. Two thirds of the frame (69 %) sits in the single band
64 < luma ≤ 96. The frame is not dark; it is **mid, and narrow**: a 32-byte band carries most of the image.

Split by region (33 % / 67 %):

| Frame | top 33 % (sky + skyline) | bottom 67 % (playable space) |
|---|---|---|
| `courtyard_04_midcourt_lock` | luma mean 62.4, linY 0.0576 | luma mean **72.4**, linY 0.0764 |
| `courtyard_01_entrance_rest` | 63.0, 0.0562 | **73.2**, 0.0850 |
| `courtyard_g1_lock_04m_waveG` | 60.5, 0.0556 | **68.2**, 0.0716 |

**The ground is brighter than the sky in every arena frame**, by 8–16 % in mean luma.

**Saturation and hue.** Mean HSV saturation 0.34–0.43; p95 saturation ~0.71. Among pixels with S > 0.12, the hue
histogram is overwhelmingly one family:

| Frame | dominant hue bins (bin start °, % of saturated pixels) |
|---|---|
| `courtyard_01_entrance_rest` | **30° → 82.8 %**, 20° → 13.4 %, 210° → 2.6 % |
| `courtyard_04_midcourt_lock` | 30° → 81.2 %, 20° → 16.1 %, 210° → 1.9 % |
| `courtyard_05_north_wall_outward` | 30° → 64.2 %, 20° → 21.9 %, 210° → 9.3 % |
| `courtyard_06_east_wall_lookdown` | 30° → 91.9 %, 20° → 7.0 %, 210° → 0.8 % |
| `courtyard_02_entrance_lookup` (sky-heavy) | 30° → 72.7 %, **210° → 21.7 %**, 20° → 3.6 % |

**96–99 % of the saturated pixels in every ground-level frame are orange-amber (hue 20–40°).** The cool fill's
blue (hue ~210°) accounts for 2–9 % at ground level and 22 % only when the camera is pointed at the sky. The frame
is effectively a warm monochrome.

**The in-game gameplay capture is stale and must not be used for colour.**
`Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-20_d545c13_qacapture\` holds a real runtime
video (`cap_morrowfang-phase1-all-attacks_gameplay_t01.mp4`, 104 MB) and a 12-tile contact strip, but it was
recorded 2026-09-20 20:19 at commit `d545c13` — **before** the E5 sky/three-light/flat-ambient work landed at
22:16 the same day, and before Waves F and G. Its frames show the retired overhead camera, no sky, and a 5th
percentile of byte 51–75 (H.264 range conversion also unverified). I measured it and am **excluding it**.

---

## 7. Audio

**How it is made.** Every sound in the game is procedurally synthesized by
`Tools/audio/synth_sfx.py` (34 766 bytes, numpy-only, FFT filtering, no scipy) — metal transients with inharmonic
partials, additive bells, swept band-pass cloth noise, modal wood/root resonators, glass modes, the undeflectable
pulse as a 58.6/62.5 Hz beat, and the Toll bell as partials at 110/220/264/440 Hz. Deterministic:
`default_rng(seed ^ fnv1a(cue_id) ^ variant)`, seed 1234, 48 kHz / 16-bit / mono, peak per the loudness ladder
(base −6 dBFS). It writes `manifest.json`, which `Scripts/UI/Editor/AudioLibraryGenerator.cs` turns into
`Audio/AudioCueLibrary.asset`; an `AssetPostprocessor` forces PCM / DecompressOnLoad so transients are not
Vorbis-smeared (`AudioLibraryGenerator.cs:1-4`).

**134 WAV files, 6.6 MB, 66 cues.** All 66 library entries have at least one clip bound — **no cue is silent or a
placeholder.** What exists is real, synthesized, and plays.

| Category | Cues | Real asset? | Notes |
|---|---|---|---|
| **Ambient bed** | **0** | — | `Ambience` bus exists and is mixed in all 8 snapshots; nothing is routed to it |
| **Music** | **0** | — | `Music` bus exists and is mixed in all 8 snapshots; nothing is routed to it |
| **Footsteps** | **0** | — | no cue, no binder hook, no asset |
| **Boss vocalisations** | **0** | — | `Boss` bus carries exactly one cue, `break.burst` |
| Weapon swing | 18 (`Weapons` bus) | yes | swing_light / swing_heavy / art / art_cut / miss / utility × vigil, maul, glaive; 2–3 variants each |
| Impact | 25 (`Impacts` bus) | yes | 10 surfaces (flesh, iron, brass, glass, root, bone, wax, stone, cloth, mud) × 3 variants, + body/guard/perfect-guard per weapon |
| Player | 16 (`Player` bus) | yes | hurt ×3, dodge ×2, guard enter/exit ×2, guard_break, charge_ready, phial start/apply, death, equip ×3, Toll thresholds 25/50/75/100 |
| Telegraph | 2 (`Telegraphs` bus) | yes | `telegraph.generic` ×2, `audio.undeflectable_pulse` |
| UI | 4 (`UI` bus) | yes | move, confirm, refuse, death_screen |

**Does music enter on the fight?** No, because there is none. The mix *table* is fully authored for it — the
`Combat` snapshot sets Music −6 dB and Ambience −12 dB, and `ArenaIntro` sets −8 / −10
(`Scripts/UI/Audio/AudioSnapshotTable.cs:17-19`) — and the router allocates 2 pooled voices to each bus
(`AudioRouter.cs:31`) and applies a 400 Hz low-pass to Music/Ambience voices in the Pause snapshot
(`AudioRouter.cs:93`). **The entire music/ambience path is built and wired and has nothing to play through it.**

**Routing.** No `AudioMixer` asset; buses and snapshots are code (`AudioRouter.cs:2-6`). Per-bus gain =
snapshot + user volume + duck, blended over real time (0.4 s into Combat). Voice pool per bus:
`{Master 0, Music 2, Ambience 2, Player 4, Boss 6, Weapons 6, Impacts 8, Telegraphs 4, UI 4}` = 36 voices.
Authored per-cue gain jitter (±2 dB default) and pitch jitter (±1 semitone) drawn from a tick-seeded XorShift128 so
replays hear the same variants.

**Snapshot table, full** (`AudioSnapshotTable.cs:16-24`, dB; S = −80 = silent):

| Snapshot | Master | Music | Amb | Player | Boss | Weap | Imp | Tele | UI | LP Hz | blend s |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Hub | 0 | −4 | −8 | −4 | S | −6 | −6 | S | −6 | — | 0.8 |
| ArenaIntro | 0 | −8 | −10 | −6 | 0 | −6 | −6 | −3 | −10 | — | 0.6 |
| **Combat** | 0 | −6 | −12 | −3 | −2 | −3 | −2 | **0** | −8 | — | 0.4 |
| PhaseTransition | 0 | −3 | −12 | −6 | +1 | −6 | −4 | −2 | −10 | — | 0.3 |
| PlayerDeath | 0 | −12 | −14 | −6 | −8 | S | S | S | −6 | — | 0.4 |
| BossDeath | 0 | −4 | −12 | −6 | −4 | −10 | −8 | S | −8 | — | 0.6 |
| Pause | 0 | −18 | −18 | −18 | −18 | −18 | −18 | −18 | −4 | **400** | 0.15 |
| Practice | 0 | −10 | −12 | −3 | −2 | −3 | −2 | 0 | −8 | — | 0.4 |

Net: **during a fight the arena is silent except when something is struck, swung, dodged, guarded or telegraphed.**
Between exchanges there is no sound at all.

---

## 8. The HUD during a fight

Canvas is `ScreenSpaceOverlay` with a `CanvasScaler` at reference 1920×1080, `MatchWidthOrHeight = 0.5`
(`Scripts/UI/Editor/HudPrefabGenerator.cs:122-123,188-195`). Safe margin 96 px (5 % of 1080, `:60`).

**Always on while a target exists** (`HudView.cs:184` gates the target panel on `m.HasTarget`):

| Element | Size (ref px) | Position | Colour | Area | % of frame |
|---|---|---|---|---|---|
| Player health bar | 420 × 14 | top-left, rows 96–110 | fill `#C9BEB3`-ish over `Back` (0.10, 0.09, 0.08, **α 0.85**) | 5 880 | 0.28 % |
| Player stamina bar | 380 × 12 | rows 118–130 | `StaminaNormal` (0.62, 0.70, 0.55) | 4 560 | 0.22 % |
| 3 × phial pip | 28 × 28 each, 36 px pitch | rows 140–168, x 96–196 | `Bone` (0.85, 0.80, 0.70) | 2 352 | 0.11 % |
| **Boss name**, 34 pt display face | 800 × 40 | top-centre, rows 96–136 | `Text` (0.92, 0.90, 0.82) | 32 000 | **1.54 %** |
| **Boss health bar** | 800 × 18 | rows 140–158, + 3 phase notches 3 px wide | `Ember`/`Back` | 14 400 | 0.69 % |
| **Boss Break bar** | 700 × 10 | rows 166–176 | `BreakRed` (0.72, 0.20, 0.16) | 7 000 | 0.34 % |
| Bottom cluster (Toll ring ⌀96, weapon icon 64, weapon label 260 × 30, Art glyph) | 340 × 140 | bottom-**left**, rows 916–1056 | `Brass` / `Ember` / `TollTrack` | 47 600 | **2.30 %** |
| **Union, always-on** | | | | **113 792 px** | **5.49 %** |

**Conditional:**

| Element | Size | When | % of frame |
|---|---|---|---|
| Riposte label + bar | 420 × 30 and 420 × 8, rows 200–242 | Break punish window only (`HudView.cs:209`) | 0.77 % |
| Caption line | 920 × 44, row 300 from bottom | captions enabled / a line is queued | 1.95 % |
| Prompt (glyph + verb) | 360 × 40, bottom-right | interactable in range | 0.69 % |
| Lock reticle / boss bearing marker | 88 × 88 | hard lock / boss off-screen | 0.37 % |
| **Union, everything on at once** | | | **9.28 %** |

**Does it recede during combat? No.** There is no `CanvasGroup` anywhere in the HUD prefab or its generator, and no
alpha is animated. The only visibility logic in `HudView` is binary `.enabled` / `SetActive`
(`HudView.cs:147,181-184,188,193,209`) — weapon icon off with no weapon, Art glyph off unless ready, target panel
off with no target, riposte panel off outside the window. During a fight, all of the "always on" rows above are at
full opacity from the first frame to the last. The bar backplates are α 0.85 (`HudPrefabGenerator.cs:126`); every
fill and every glyph is α 1.0.

**Boss health presentation.** 800 px wide, 18 px tall, top-centre at rows 140–158, directly under a 40 px
34 pt name at rows 96–136, with a 700 × 10 Break bar at rows 166–176 hanging beneath it. Three 3 px phase notches
subdivide the health track into quarters (`:269`). The whole boss cluster is a solid 80-row band across 42 % of the
frame's width, and it is the single largest HUD object on screen.

**The death moment.** Contractually the boss freezes at +0.40 s and the death screen is due at +1.20 s
(`Scripts/Bosses/BossDefinition.cs:58`); `CombatResolver.cs:745-748` publishes `DeathScreenRequested` on that
schedule. **Nothing visual consumes it** (§2 item 24). What actually happens at player death today: `player.death`
plays, the `PlayerDeath` snapshot silences Weapons/Impacts/Telegraphs and drops Music/Ambience to −12/−14 (which is
silence over silence), `ui.death_screen` plays 1.20 s later, and the HUD stays exactly as it was. A `SceneCurtain`
exists (`Scripts/UI/Transition/SceneCurtain.cs`, sorting order 200, alpha-driven fade) but it is a scene-transition
device, not bound to death.

---

## 9. The arena itself

| | Value | Set at |
|---|---|---|
| Shape | flat disc | `MorrowfangArenaSceneGenerator.cs:311-320` |
| **Radius / diameter** | **12.5 m / 25 m** | `Scripts/Bosses/Morrowfang/MorrowfangTuning.cs:50` |
| Floor | `PrimitiveType.Cylinder`, scale (25, 0.05, 25) at y = −0.05, `m_courtyard_stone` (`#4C4944`, metallic 0, smoothness 0.18, no texture) | `:311-320` |
| Floor collider | one `BoxCollider` 30 × 0.2 × 30 on `ArenaSolid` | `:323-328` |
| **Floor readability** | 3 cracked inlay rings at **r = 3, 6, 9 m**; 36/48/60 segments, every 7th omitted; each segment 0.16 m wide × 0.02 m tall × ~0.5 m long, brass `#8A6F3E` at metallic 0.60. **123 segments in the committed scene.** Value step inlay : stone = linear Y 0.171 : 0.067 = **2.55 : 1** by albedo | `:344-362`, `MorrowfangTuning.cs:62` |
| Threshold (fight starts) | crossing r = 9 m inward | `:42` |
| **Boundary** | 28-segment broken cloister wall at r = 12.775 m, **1.05 m tall** (×0.72–1.00 jitter), 0.55 m thick, **22 % of the ring deliberately missing** + a south entrance gap → **22 segments survive** | `:58-62`, `BuildPerimeter` |
| Player barrier | invisible, unbroken: 24 boxes 0.6 × 2.4 × ~3.5 m at r = 12.8 m on `ArenaSolid` | `BuildPerimeter` |
| Camera barrier | invisible, unbroken, **5.8 m tall**: 28 boxes at r = 13.05 m on `CameraCollision`, overlapping 12 % per arc | `:76-80` |
| Wax channels | 48 objects, `m_courtyard_wax` (`#C9B58F`, the brightest surface in the room at byte 167) | counted from `Morrowfang.unity` |
| **Strongest architectural feature** | **the bell arch, due north.** Two 0.55 × 4.6 × 0.55 posts at x = ±1.6, a 4.0 × 0.60 × 0.62 lintel at y = 4.75, and the silent brass bell — a capsule 1.35 × 0.85 × 1.35 at y = 3.55 — at z = 13.4 m. It is **4.75 m tall against a 1.05 m wall**, i.e. 4.5× everything else in the ring, and `SkyGenerator.cs:236-238` deliberately leaves ±13° of the backdrop skyline empty behind it so nothing competes with it | `:453-467` |
| Skybox | custom `Bellwrought/Skybox` gradient, §4 above; camera `m_ClearFlags: 1` = Skybox | `Prefabs/Camera/CameraRig.prefab:46` |
| Distance | 67 unlit collider-free shadow-free silhouette cubes (50 roofs, 17 towers) on a 88–93 m ring, tops 4.6–7.2 m (roofs) / 10.5–15.0 m (towers), sunk to base y = −14 | `SkyGenerator.cs:68,87-94,96,202-271` |
| Camera | FOV 58 (free) / 58 hard-lock, near 0.08, far 200, eye height 2.24–2.74 m | `Prefabs/Camera/CameraRig.prefab:68-70`, `Scripts/Camera/CameraRigBuilder.cs:26` |

Object census of the committed scene, by name prefix: `Inlay_` 123, `Roof_` 50, `WaxChannel_` 48, `CameraWall_` 28,
`Barrier_` 24, `Cloister_` 22, `Tower_` 17, plus `Floor_Stone`, `Floor_Collision`, `BellArch_North` (6 parts),
4 lights, 6 anchors, and the boss/player/camera/HUD prefab instances.

The one thing the arena is short of, geometrically, is **vertical interruption between the floor and the horizon**.
Below 1.05 m there is a 25 m disc; above it there is sky; the only object that crosses that band anywhere in 360°
is the bell arch, occupying about 4° of azimuth.

---

## 10. Needs a rendered frame

Everything below is settled only by rendering. I did not open the editor (one instance, shared).

**A. Refresh the arena stills at HEAD** (cheapest, edit-mode, includes post + shadows, ~1 min):

```
"C:\Program Files\Unity\Hub\Editor\<version>\Editor\Unity.exe" -batchmode -quit ^
  -projectPath C:\PFS\projects\bellwrought ^
  -logFile C:\PFS\projects\bellwrought\Logs\h_a2_shots.log ^
  -executeMethod Bellwrought.Camera.Editor.OrbitCameraEvidence.Capture ^
  -bwCameraShots Q:\PFS-Media\artifacts\BELLW\wave-h\h-a2-atmosphere
```

Then re-run my measurement (script is reproducible, ~20 lines of PIL/numpy; the numbers in §6 came from it).

This answers: whether the inlay rings are actually legible at the fighting range now that the outline slope bug is
fixed; what the 60 %-metallic inlay *measures* at rather than what its albedo predicts; and whether the
`courtyard_06` control frame still holds.

**B. A real in-game frame with the HUD, the current camera and the current combat.** The existing gameplay capture
predates Waves E/F/G and cannot be used. Re-run:

```
powershell -File C:\PFS\projects\bellwrought\Tools\capture_boss.ps1 ^
  -Boss morrowfang -Scenario morrowfang-phase1-all-attacks -Seed 1234 -Cameras gameplay
```

This is the only thing that answers: HUD legibility against the *current* frame (the bars were designed against a
brighter, flatter, camera-overhead image); whether the boss silhouettes against the floor or against the sky at the
fighting range; and what the frame looks like with the player, the boss and the VFX in it rather than an empty room.

**C. A one-line A/B for the missing tonemapper.** The arena is the only playable room without a `Volume`. Dropping
the existing `HubVolumeProfile` onto a global Volume in `Morrowfang.unity` and re-shooting (A) would isolate exactly
what Neutral tonemapping + bloom 0.22 @ threshold 1.2 costs or buys on this content, with no other variable moving.
(This is a measurement, not a recommendation — the reconciliation lane owns the call.)

**D. SSAO's real contribution.** Toggling `m_Active` on the SSAO feature in `PC_Renderer.asset` and re-shooting (A)
gives the true contact-shadow step; my 1.44 : 1 figure is an upper bound from the parameters, not a measurement.

---

## 11. What I could not establish

1. **What the frame actually looks like with the player, the boss, the weapon trails and the combat VFX in it.**
   Every arena still I measured is an empty room shot by an edit-mode tool. The VFX prefabs, the outline pass on
   characters, and the boss's own materials are all absent from those numbers.
2. **Whether the edit-mode stills are a faithful stand-in for a runtime frame.** `OrbitCameraEvidence` sets
   `renderPostProcessing = true` and `renderShadows = true`, but it renders to `RenderTextureFormat.ARGB32`
   (`OrbitCameraEvidence.cs:400`), not to an HDR target. Whether URP's uber-post path behaves identically writing
   into an LDR RT versus the game's HDR swapchain — particularly with `m_ColorGradingMode: 0` (LDR) — I did not
   verify. If it diverges, my measured percentiles are for the tool, not for the game.
3. **What the inlay rings measure.** Their albedo step is 2.55 : 1, but they are 60 % metallic and therefore mostly
   specular; the generator's own comment says the same thing (`MorrowfangArenaSceneGenerator.cs:339-341`). A still
   at the fighting range settles it. I could not read them reliably in the 960 px downscales I inspected.
4. **SSAO's measured effect.** Parameter-bounded only, as stated.
5. **Whether the 66 audio cues sound like anything.** I enumerated the manifest, confirmed every cue has clips
   bound, and read the synth recipes. I did not play a single WAV or measure one.
6. **Whether `AudioRouter` is actually driven at runtime in the arena.** The component is in the scene
   (`Morrowfang.unity`, one instance of guid `49e6795049704934fa09c4021d5ed92f`), the binder subscribes, and the QA
   analysis JSON exists — but I did not trace the full bootstrap path or confirm the listener binding resolves.
7. **The Mobile tier.** `Mobile_RPAsset` / `Mobile_Renderer` exist and are selected for Android
   (`QualitySettings.asset:m_PerPlatformDefaultQuality`). I audited only the PC tier, which is what ships.
8. **`Docs/CAPTURE_INDEX.md` is corrupt** — 55.7 MB, 25 lines, recursive mojibake from repeated encoding round-trips
   (`# CAPTURE_INDEX.md ÃƒÆ'Ã†â€™Ãƒâ€ Ã¢â‚¬â„¢…` for tens of megabytes). It is meant to be the index of every capture
   and I could not read it. Flagged for root; it is outside this lane's brief to fix, and it is 55 MB of a git repo.
9. **Whether any of this feels right.** Nothing was played. This document contains no judgement about whether 2 : 1
   floor shadows, a byte-78 median, a 96 %-amber hue histogram or a silent arena are good.

---

## 12. Things that are already good, stated plainly

Per the brief, where something is fine I say so.

- **The lighting rig is coherent and recently, deliberately authored.** Three lights with a real key/fill/rim
  relationship, an authored flat ambient, and a documented reason for each elevation. It replaced one light and an
  un-authored skybox probe eleven days ago.
- **The blacks are not crushed.** 0.9–1.8 % of pixels near black, 0 % blown. The previous wave's black-floor bug is
  genuinely fixed, in the shader, and the control frame that proves it got *darker* is still on disk.
- **The shadow configuration is correct for this arena.** 4 cascades, first split at 6.15 m, 2048 map, soft shadows
  at High, 50 m distance over a 25 m room. Nothing about shadow *resolution* is the problem.
- **The sky is authored, not stock,** with a custom gradient shader, a glow bearing locked to the key light, and a
  real parallaxing backdrop rather than a painted band.
- **The audio that exists is real.** 134 synthesized WAVs, 66 cues, every entry with clips bound, deterministic from
  a seed, PCM-imported so transients survive, with per-cue voice limits, cooldowns and seeded jitter. The mix table
  and snapshot system are fully built. The gap is content in two buses, not architecture.
- **The HUD is disciplined.** 5.5 % coverage always-on, 9.3 % worst case, derived rather than eyeballed (the
  player-column half-width is computed from body radius, boom length and FOV), and it is already out of the
  player's column and off the screen centre.
