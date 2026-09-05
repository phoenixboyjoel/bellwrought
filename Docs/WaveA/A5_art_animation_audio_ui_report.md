# A5 — Art, Animation, Audio, and Interface Director report (BELLWROUGHT)

## Result
Pass — direction document complete for all ten required content areas. Items explicitly NOT verified are listed in §0.2 and §10; nothing below claims an in-Unity result (no Unity run is possible for A5 and none was attempted).

## Work completed
- Read in full: `AGENTS.md`, `CLAUDE.md`, spec §1, §11, §13, §14, §15.3/15.8–15.10, §16–§21 (all attack lists, transitions, Break, acceptance), §23, §24, §25, §27, §28.1; `Q:\PFS-Media\PIPELINE-3D.md` §1–4; `Q:\PFS-Media\LICENSING.md` (all); `Q:\PFS-Media\CONVENTIONS.md` (all); A3 §3.5/§3.8/§5.1/§9/§12; A4 §8/§9/§14.2; A2 §B/§E/§F; A6 §2.5–2.7/§4.8/§5; `Docs/ASSET_MANIFEST.md`, `Docs/DECISIONS.md`, `Docs/WaveA/_root_reconciliation_notes.md`, `Docs/CLAUDE_RUNTIME.md`.
- Ran two headless Blender 5.2.0 LTS probes in the scratchpad (never against the repo) verifying every bpy claim the generation plan (§5) depends on: part-based body with Bevel/Subsurf/Displace(legacy CLOUDS)/Lattice + Skin-modifier limb + scripted `color_attributes` painting; 25-bone rig with IK and deform-flagged sockets; slotted Actions (`slots.new`, `action_slot`, `channelbag(slot).fcurves`) with authored Bezier easing, pose markers, custom props; Cycles headless bake of a procedural node material to PNG; EEVEE headless 1080p render + 4-angle contact sheet; and a pixel-per-metre measurement of a 1.90 m figure at the three spec camera extremes.
- Fetched official documentation for URP 17 (Full Screen Pass Renderer Feature, Lit shader, Render Objects, Rendering Layers, Decal feature, custom post-process workflow), Unity Audio Mixer (`TransitionTo`, `TransitionToSnapshots`), TextMesh Pro Font Asset Creator, Canvas Scaler, Blender manual (Skin modifier, Cycles baking, CLI arguments via context7), Blender 5.2 Python API release notes, and the OFL license files of four candidate fonts (Inter, Alegreya SC, Cormorant, Source Sans 3). Access date for all: 2026-09-05. See §11.
- Wrote this report (one file).

## Files changed
- `C:\PFS\projects\bellwrought\Docs\WaveA\A5_art_animation_audio_ui_report.md` (new; the only write)

## Commands run
- `sed -n` / `awk` / `grep` over `Docs/MASTER_PROMPT.txt`, sibling reports, `Q:\PFS-Media\*.md` — exit 0 (reads only)
- `py -3.13 -c "import numpy, scipy"` — FAIL: no Python 3.13 runtime on PATH (CLAUDE_RUNTIME.md lists 3.13.13; `py -0` did not find it). `py -3.14 -c "import numpy"` — OK numpy 2.5.2. `where fluidsynth` — not found. Blender's bundled Python: numpy 2.3.4 — OK.
- `blender.exe --background --factory-startup --python probe_bpy_a5.py -- <scratch>\A5\out` — exit 0; `A5_PROBE_SUMMARY` all six checks `true` (log `<scratch>\A5\probe_run.log`, JSON `<scratch>\A5\out\probe_a5_result.json`)
- `blender.exe --background --factory-startup --python probe_measure.py -- <scratch>\A5\out` — exit 0; `MEASURE` JSON printed (three camera presets)
- WebFetch × 26 (URLs in §11; 7 returned 403/404 and are marked as such) and context7 `/websites/blender_manual_en` × 3 — see §11
- Post-write verification: `python -c "d=open(f,'rb').read(); d.decode('utf-8'); print(d[:3]!=b'\xef\xbb\xbf' and b'\r' not in d)"` → `True` (UTF-8, no BOM, LF only); `git status --short` → this file is A5's only write; an unrelated untracked `Tools/blender/bw_pipeline/` also shows — not created or touched by A5 (owner unknown to A5; root to reconcile)
- Scratch path: `C:\Users\phoen\AppData\Local\Temp\claude\C--Users-phoen-OneDrive-Desktop-Phoenix-Feather-Studios-Projects\f49a9c2a-2735-40ee-bb9b-186d8abfbf3a\scratchpad\A5\`

## Evidence
- Probe 1 (`probe_a5_result.json`): `torso_mods [BEVEL, SUBSURF, DISPLACE, LATTICE]`, `legacy_texture_type CLOUDS`, `skin_verts 4`, `lattice_points 27`, `color_attr paint`; rig `bones 25`, `ik_ok true`, `deform_flags {Weapon_R: true, wpn_tip: true, LockOn: true, IK_Foot_L: false}`; action `fcurves 7`, `keyframes_eased 36`, `markers [(bw_contact_start,13),(bw_contact_end,19),(bw_foot_plant_L_start,1)]`, custom props round-tripped, `is_layered true`, two Actions swapped on one armature via `action_slot`; Cycles bake 256² DIFFUSE/COLOR → PNG 14 473 B in 0.087 s; EEVEE (`BLENDER_EEVEE`) 1920×1080 in 2.24 s, four 384² tiles + stitched contact sheet; `.blend` saved 110 690 B.
- Probe 1 defect found by inspecting the renders: `--factory-startup` leaves the default `Cube` (2×2×2 m), `Light`, `Camera` in the scene; my script did not delete them, so the first figure measurement (423 px) was contaminated. Generator rule derived: begin every script with `bpy.ops.wm.read_factory_settings(use_empty=True)` and assert the object list before rendering (§5.1).
- Probe 2 (`MEASURE`), 1.90 m × 0.50 m reference cylinder at 1080p, clean scene: near preset (yaw 42°, pitch 48°, 15 m, FOV 24°) → 279 px tall, 89 px wide, 169.4 px/m; mid (45°, 52°, 17 m, 28°) → 200 px, 67 px, 127.4 px/m; far (48°, 56°, 19 m, 32°) → 146 px, 51 px, 99.1 px/m. At 720p: 112.9 / 84.9 / 66.1 px/m. These numbers drive every minimum-feature rule below.
- Documentation facts used are quoted with URL and access date in §11; inference is labelled `[inference]`.

## Remaining risks
- P1 Generic-looking procedural characters (spec §25.8 rejects "generic procedural form without art direction") — mitigated only by the silhouette specs (§2) and the critic loop (§5.6); no human sculptor exists. P1 quadruped locomotion quality (Morrowfang, Behemoth). P2 glass rendering of Veyr in URP Lit Transparent (sorting of the inner dark silhouette). P2 chain and mantle secondary motion. P2 FBX cannot carry a custom smooth-normal attribute for the inverted-hull player outline (UV2 encoding proposed, unverified in Unity). P3 Cycles bake speed at 2048² on CPU (GPU device unverified). P3 no `scipy` on the default Python (numpy only; install via `uv` into a `Tools/Audio` venv). P3 music quality ceiling (synthesized stems; no orchestral realism). Full list §10.
- Not verified: anything inside Unity (no license, out of A5 scope); URP Shader Graph `URP Sample Buffer` node page (404 at @17.0/@17.3); Decal Projector property names (page redirected; property-level text not retrieved); Blender Workbench fallback; OptiX bake device.

## Shared-contract change requested
1. Player rig sockets (deform-flagged, unweighted bones, per A2 §E): `Weapon_R`, `Weapon_L_Helper`, `LockOn`, `VFX_Chest`, `VFX_Hand_L`, `VFX_Hand_R`, `VFX_Foot_L`, `VFX_Foot_R`, `VFX_Head`. A2 wrote `VFX_Feet`; request the L/R split (foot-plant dust and footstep audio are per foot).
2. Weapon rig sockets: `wpn_root` (grip origin, coincides with `Weapon_R`), `wpn_base`, `wpn_mid`, `wpn_tip`, and for the Thorn Glaive only `wpn_hook`. A3 §5.1 defines the Glaive as 3 capsules from 3 sockets; three points give two segments. Request: capsule chain = consecutive socket pairs (`base→mid`, `mid→tip`, `tip→hook`), so the Glaive's third capsule (blade+hook) has real endpoints.
3. Clip naming (extends A2 §E): `<subject>_<clip>` lowercase snake, subjects fixed as `unfinished`, `morrowfang`, `avel`, `behemoth`, `orra`, `pell`, `veyr`, `odran`; weapon-specific player clips insert the weapon token: `unfinished_vigil_light_01`, `unfinished_maul_heavy`, `unfinished_glaive_art_p2`; boss attack clips use the last token of A4's attack id: `morrowfang.p1.chain_pounce` → `morrowfang_chain_pounce` (+ `_miss`, `_hit`, `_land` sub-clips where §4 lists them); loops carry `loop`.
4. Semantic-event convention (§25.7) read by the importer from a JSON sidecar, not from FBX events: Action pose markers `bw_contact_start`, `bw_contact_end`, `bw_foot_plant_{l|r}_{start|end}`, `bw_vfx_<cue>`, `bw_sfx_<cue>`, `bw_interrupt_start_<class>`, `bw_interrupt_end_<class>`, `bw_hitbox_hint_<name>`; Action custom props `bw_root_motion_policy`, `bw_clip_kind`, `bw_loop`. Export writes `a_<clip>.meta.json` `{clip, frameStart, frameEnd, fps:60, rootMotionPolicy, rootCurve60:[[x,z]…], footPlants, contactWindow, vfx, sfx, interrupts, hitboxHints}` and zeroes the Root XZ F-curves before FBX export (A3 §3.5 "Blender export strips it").
5. Material slot naming `m_<subject>_<family>` with `<family>` ∈ {`hide`,`iron`,`brass`,`glass`,`wood`,`stone`,`mud`,`cloth`,`wax`} → `SurfaceFamily` {FleshHide, ArmorIron, BrassBell, Glass, RootWood, Stone, FloorMud, WaxCloth} (`cloth` and `wax` both map to WaxCloth). The importer assigns the family per slot; A3's `HurtboxTrack` capsules inherit the family of the dominant material under their vertex group.
6. Rendering Layers reserved for presentation: `Characters` (rim light + outline mask), `Player` (high-contrast outline), `FloorCues` (decals). Owner B3/B4.
7. Presentation events A5 consumes beyond A3 §12.4 (`HitContact`, `HitLanded`, `Guarded`, `PerfectGuarded`, `TelegraphCue`): request `TollThresholdCrossed(threshold∈{25,50,75,100})`, `BreakStarted/BreakEnded`, `PhaseTransitionStarted/Ended`, `WeaponArtStarted/Resolved`, `PhialStarted/Ended`, `BossAudioCue(cueId, worldPos, isOffscreen)`; all camera impulses go through the §24.8 budget service only.

---

## 0. Scope, conventions, what was not verified

### 0.1 Reading key
`spec` = `Docs/MASTER_PROMPT.txt` with section number. `A2/A3/A4/A6` = accepted sibling reports. `[probe]` = measured in this task's Blender runs. `[doc]` = official documentation fetched (§11). `[inference]` = A5 judgement, not a fetched fact. All hex colours are sRGB; `Y` is relative luminance computed from the hex (sRGB→linear, 0.2126/0.7152/0.0722) and is a starting value — lit in-engine values differ and must be re-measured from captures.

### 0.2 Not verified in this task
No Unity result of any kind (license stale, A2-R1; A5 must not touch the Unity project). Shader Graph `URP Sample Buffer` node (404). Decal Projector per-property names (redirect; only the feature overview was retrieved). Blender Workbench fallback engine, OptiX/CUDA bake device, Vulkan backend. The Unity-side result of the UV2 smooth-normal encoding (§1.6). FluidSynth/soundfont path (not installed; optional).

### 0.3 The two numbers everything hangs on `[probe]`
- Pixel scale at the gameplay camera, 1080p: **169 / 127 / 99 px per metre** (near / mid / far spec extremes); 720p: 113 / 85 / 66 px/m.
- A 1.90 m figure is **279 / 200 / 146 px tall** at 1080p; its 0.50 m width is 89 / 67 / 51 px.
- Derived rules: any silhouette-critical feature ≥ **0.12 m** (≥ 15 px mid-1080p, ≥ 10 px mid-720p, ≥ 8 px far-720p). Any texture detail < **0.04 m** (≈ 5 px mid-1080p) is not authored as detail; it is a value band. Weapon blade widths ≥ 0.09 m (Vigil) so the edge reads as a shape, not a line. Outline width 2 px at 1080p (scaled by `screenHeight/1080`).

---

## 1. Style bible

### 1.1 Visual thesis in production terms
"A ruined ceremonial world presented as a hand-painted combat diorama" (spec §11) becomes five enforceable rules:
1. **Value first.** Every frame is three value bands: floor (dark or pale, never mid), bodies (two-tone: dark mass + pale mass), cues (bright core, dark edge). A greyscale capture must still show who is where and what is dangerous.
2. **Shape carries information, colour carries identity.** Boss accent families (§1.3) never encode threat; the shared cue grammar (§1.4) does.
3. **Big planes, banded shading.** Surfaces are 3–4 flat value bands with brush-like breakup, not micro-detail. Detail below 0.04 m does not exist.
4. **Light is staged.** One warm key, one cool fill, one rim on characters only, contact shadows and SSAO for grounding. No ambient wash that flattens the floor/body separation.
5. **Nothing hides contact.** Bloom threshold above every non-emissive value, no opaque full-screen flash, effects never cover feet (spec §24.7).

### 1.2 Value structure and contrast targets
Two-tone player principle: The Unfinished is soot-black/cold-iron (Y ≈ 0.01–0.09) carrying pale bone cloth and a pale mask top (Y ≈ 0.55–0.62). On a dark floor the pale masses carry the silhouette; on a pale floor the dark masses do. The outline pass adds a dark edge (Y ≤ 0.02) and a light rim (Y ≥ 0.55) so both cases hold.

| Element | Y target | Rule |
|---|---|---|
| Arena floor median | ≤ 0.16 (dark family) or ≥ 0.38 (pale family) | never 0.16–0.38: neither player tone separates ≥ 3:1 there |
| Player pale masses (cloth, mask top) | 0.55–0.62 | vs dark floors: (Y+0.05)/(Yfloor+0.05) ≥ 3:1 (e.g. 0.667/0.21 = 3.2 at Y 0.16) |
| Player dark masses | 0.01–0.09 | vs pale floors ≥ 4.5:1 (0.43/0.06 = 7:1 at Y 0.38) |
| Boss body median | 0.03–0.45 by boss | body-vs-floor ≥ 2.5:1 **or** rim+outline mandatory; boss accent vs floor ≥ 3:1 |
| Hostile floor cue core / edge | ≥ 0.75 / ≤ 0.02 | shape edge ≥ 0.06 m wide (A4 §9 `edgeWidth ≥ 0.06 m`) |
| Perfect-guard flash (`#D8FBFF`, Y ≈ 0.93) | local ring + player rim only, 3 frames | never a screen-space flash |
| High-contrast player outline (setting) | Y ≥ 0.80, 2 px + 1 px dark | ≥ 4.5:1 vs arena median (A6 §5) |

Per-arena floor family (starting hex → Y): Courtyard cracked stone `#6E6A61` → 0.15 (dark family, lifted from the spec's "black floors" trap); Measured Hall pale stone `#B5AE9E` → 0.43 (pale); Sunken Orchard mud `#3B3128` → 0.03 (dark, wet highlights allowed to 0.12); Two Wakes blue-grey flags `#3F4556` → 0.06 (dark); Broken Litany stained glass — panels desaturated to Y 0.08–0.16 with dark lead seams `#141318`, never a pale panel under the combat floor (mixed values are the failure case); Throne black stone `#232326` → 0.02 (dark, with the red mantle path `#5A1A22` → 0.03).

### 1.3 Palettes (hex, sRGB)
Player — The Unfinished (spec §11.5): soot black `#15161A`; cold iron `#4A5460`, iron highlight `#7C8794`; bone cloth `#D9CDB4`, cloth shadow `#9E9377`; wax bindings `#B9A98A`; one muted ember red `#8E3A2A` (inner mantle lining + one shoulder strap only, ≤ 6 % of visible area); perfect-guard flash `#D8FBFF` (the only cyan in the game — no boss, arena, or cue may use cyan).

| Boss | Dominant | Secondary | Accent / emission rule |
|---|---|---|---|
| Morrowfang | blackened hide `#3A2E26` (lifted from pure black), iron braces `#5B5F63` | old brass `#8A6B2F`, brass highlight `#C29A4A`, chain `#3E3F42` | sickly amber `#E0A23A` emission **only inside the collar** (spec §16.2); intensity 1.6 P1, 2.4 after The Collar Breaks |
| Dame Avel | ivory plate `#E3DACB`, ivory shadow `#A79E8C` | crimson sash `#8B1E2B`, sash highlight `#B83A44`, steel `#9AA3AB` | bell guard bronze `#7A6238`; no emission; Phase Two crimson is a **light**, not a material |
| Root-Crowned Behemoth | root brown `#4A3524`, bark `#6B5136` | moss `#4F6B3A`, hoof black `#23201D` | sap gold `#C8933A` (bells, sap seams), pale scar `#CFC2A6` left flank; Phase Two bell-root glow emission ≤ 0.8, gold only |
| Orra | veil blue-black `#12141F`, mourning blue `#24305A` | copper bells `#B0673A` | copper flame `#E38A3C` emission along the blade only during Ember Edge |
| Pell | layered mourning blue `#2A3A6E` / `#151B36` | copper vessel `#B0673A`, smoke `#8F96A8` at 35 % alpha | censer ember emission ≤ 1.0 inside the vessel only |
| Cardinal Veyr | glass tint `#C9DDE3` (transmission), inner body `#1B1A22` | white-gold bindings `#E8D9A8` / `#B9A05C`, rosary core `#F2F5FF` | violet `#7E4FB8` **only at edges** (Fresnel term, spec §20.2); cracks read as dark lines, not glow |
| Odran | black iron `#1A1B1F` | bell bronze `#8C6A3D` / `#C49B5C`, chain `#3A3B3F` | deep red mantle `#6E1520` / `#8F2331`; bell heart `#E6C88A` emission ≤ 0.6 in Phase Three (spec: not a glowing weak-point cliché) |
| Unfinished Pilgrim (optional) | player palette inverted through silver ash `#A9ACB0` | — | no new emission |

### 1.4 Shared hostile-cue grammar (with A4 §9 shapes)
Every hostile cue = **shape + countdown + sound**, colour last. Cue material: core `#F5EFE0` (warm white), dark edge `#1A0E0C` ≥ 0.06 m, optional 20 % tint toward the boss accent. Countdown per A4: `Fill` (ring fills inward), `Shrink` (outer radius closes on the true hit radius), `Ticks` (edge segments light in order).

| Shape (A4 `FloorCueDefinition.shape`) | Meaning | Motion | Sound family |
|---|---|---|---|
| `Ring` | expanding planar attack (Collar Toll, Fragment Call, Bell Between Them, Psalm Rings) | continuous outward at the true speed; collision ring thinner than art (A4 ≤ 0.70) | rising bell tone |
| `Lane` / `Strip` | linear travel (Red Line Thrust, White Line, Funeral Run, Six Fragments) | `Fill` from origin to end during the tell | directional whistle/hum |
| `Circle` | point impact (Forehoof Crush, Glass Rain shadows, Funeral Drop player ring) | `Shrink` to the true radius | falling tone |
| `Fan` / `V` | spread (Sixfold Fan, Crown Cast, Root Bellow) | `Ticks` per spoke | layered short tones |
| `Scar` | delayed root/glass eruption along a marked line | pulse at 2 Hz, then `Fill` | creak |
| **`BrokenRing`** | **undeflectable** (Chain Pounce, Shoulder Rush, Severed Rule, King's Weight, Crownless Grab, Copper Drop, Orchard Charge, Censer of Glass, Human Error, The Last Toll…) | a 12-segment ring with **3 adjacent segments missing** on the attacker's side; segments fill during wind-up | `audio.undeflectable_pulse` (§6.2), one asset everywhere |

Deflectable attacks never show a floor ring; their tell is body/weapon (spec §15.3) plus the boss's own metal/cloth cue. The player-owned Funeral Drop ring is the only player floor cue: grey `#8C8C8C` thin ring, never the cue material.

### 1.5 Material language per surface family (URP Lit, Metallic workflow) `[doc: Lit shader property names]`
`Smoothness` and `Metallic` are the URP Lit 0–1 properties; `Normal Map` strength is the 0–1 intensity; `Emission` is off unless stated. Textures 1024² for characters/weapons, 2048² for bosses, 1024² tiling for floors (§5.3). `_maos` packing per CONVENTIONS §4 (A = smoothness).

| Family (`SurfaceFamily`) | Base colour band | Smoothness | Metallic | Normal strength | Emission | Notes |
|---|---|---|---|---|---|---|
| FleshHide (`hide`) | Y 0.03–0.20, warm | 0.20–0.35 | 0 | 0.6–0.8 (fur clumps as 3-band shapes) | none | no fur shells; clumps are geometry + bands |
| ArmorIron (`iron`) | Y 0.06–0.18, cool | 0.35–0.55 | 0.60–0.85 | 0.4–0.6 dents/chips | none | metallic darkens: author base 1.5× lighter than the target read |
| BrassBell (`brass`) | Y 0.15–0.35, warm | 0.45–0.65 | 0.80–0.95 | 0.3–0.5 | only Morrowfang collar interior; Odran heart P3 | tarnish = low-smoothness bands, not noise |
| Glass (`glass`) | tint Y 0.6–0.8 | 0.85–0.95 | 0 | 0.2 | violet Fresnel edge (Veyr only) | Surface Type Transparent, Render Face Front, alpha 0.25–0.45; inner body is a separate opaque mesh (§8) |
| RootWood (`wood`) | Y 0.04–0.14 | 0.15–0.30 | 0 | 0.8–1.0 | none | grain = ramped bands along the length |
| Stone (`stone`) | Y 0.10–0.45 | 0.10–0.25 | 0 | 0.6–0.9 | none | cracks are dark bands with a 1-px light edge |
| FloorMud (`mud`) | Y 0.03–0.08 dry | 0.05–0.20 dry, 0.35–0.50 wet | 0 | 0.5 | none | footprints are decals (§3.8) |
| WaxCloth (`cloth`, `wax`) | cloth Y 0.05–0.62; wax Y 0.35–0.50 | cloth 0.10–0.20; wax 0.40–0.55 | 0 | cloth 0.3 (weave as bands), wax 0.2 | none | URP Lit has no subsurface: wax is a lighter base + soft normal, nothing else |

Emission budget per arena (sum of emissive materials visible in combat): ≤ 3 emitters; each ≤ 2 % of screen area at the mid camera. Bloom threshold is set above every non-emissive value (§1.8), so only these three can bloom.

### 1.6 Outline approach in URP 17 (decision with risk)
Options compared:
- **Inverted hull per mesh**: second material pass, `Render Face Back`, vertices pushed along normals by `w * viewDepth` for constant screen width. Pros: per-object colour (accessibility outline), no extra prepass, works on transparent-free meshes. Cons: skinned meshes need smooth normals on every hard edge or the hull splits (bell mask, armour plates); doubles vertex work; no interior creases; thickness must be computed per vertex.
- **Full-screen Render Graph edge pass**: `Full Screen Pass Renderer Feature` with `Requirements = Depth, Normal`, `Injection Point = Before Rendering Transparents`, `Fetch Color Buffer` on, `Pass Material` = a `URP Fullscreen` Shader Graph `[doc]` (A2-R7 confirms no custom pass code is needed; custom passes, if ever needed, must be `RecordRenderGraph` per A2 #17). Edge = depth discontinuity (Roberts cross on linear depth, threshold scaled by depth) OR normal discontinuity (dot < 0.6). Pros: one pass, every object incl. arena, interior creases ("controlled outlines"), thickness in pixels naturally constant on screen, distance scaling is one multiply on linear depth; transparents (trails, cues) draw afterwards and are never outlined. Cons: cost of the DepthNormals prepass; noise from high-frequency normal maps (mitigate: sample the prepass normals, which exclude normal maps in URP `[inference]`, or blur the normal term); no per-object colour without a mask.
- **Recommendation**: full-screen edge pass as the game outline; inverted hull **only** on the player, only for the high-contrast accessibility setting (coloured, always-on, independent of depth). Thickness: `px = clamp(2.0 * (17 / linearDepth), 1.5, 3.0) * screenHeight/1080` `[inference]` — this satisfies spec §11.4 "outline thickness scaled by distance" while a fixed 15–19 m camera keeps it within 1.8–2.3 px.
- **Risk**: the player hull needs smooth normals across hard edges. FBX does not carry generic custom attributes; encode the smoothed normal (octahedral, 2 floats) into UV2 from the Blender script and decode in the hull Shader Graph (`UV` node channel 2). Unverified in Unity (§10 R-A5-06). If it fails, fallback: the accessibility outline becomes a second full-screen pass masked by a `Render Objects` feature that writes the player (Layer Mask filter `[doc]`) into stencil bit 1 with a Stencil override `[doc]`; the fullscreen material then tests stencil (Fullscreen Master Stack exposes Depth/Stencil settings — page 404, `[inference]`).

### 1.7 Lighting rig per arena (URP Forward+, one directional key, one directional fill, one rim spot/directional on `Characters` rendering layer)
Global: shadow distance 45 m (largest arena 34 m + margin), 2 cascades, soft shadows on; SSAO renderer feature intensity 0.35, radius 0.25 m (grounding only); Light Rendering Layers on so the rim light hits `Characters` only `[doc: rendering layers apply to Lights, Decal Projectors, shadows, custom passes]`. Key at 38–48° elevation from screen-top-left (behind-left of the subject as the camera sees it), so cast shadows fall toward the camera side and the floor under the character darkens (contact); fill from the camera side at 0.35–0.5× key; rim opposite the key, 0.6–1.0× key, cool.

| Arena | Key (colour, intensity, elev/azimuth) | Fill | Rim | Phase change | Contact shadows |
|---|---|---|---|---|---|
| Courtyard of the First Toll | warm amber-white `#FFE2B8`, 1.4, 42° from N-NW (behind the bell arch) | cool blue `#9DB4D6`, 0.55 | `#E8F0FF` 0.8 | The Collar Breaks: key +20 %, amber spill light (point, `#E0A23A`, 6 m range) at the cracked arch | key shadows + SSAO |
| The Measured Hall | pale neutral `#F4F0E6`, 1.2, 55° from N | `#B9C4D8`, 0.45 | `#FFFFFF` 0.6 | The Rule Breaks: crimson spot `#B83A44` from the balance side, 30° elevation, no colour on the floor centre | crisp; pale floor needs darker shadow (strength 1.0) |
| The Sunken Orchard | green-gold dappled `#E9DDB0`, 1.0, 35° from NE, cookie 4 m scale | `#7F8C7A`, 0.5 | `#D8E6C8` 0.7 | The Orchard Wakes: bell-root emission under mud lanes (sap gold), key −10 % | strong SSAO 0.5 for hooves |
| The Two Wakes | cool blue `#B7C2E6`, 1.1, 45° from N | brazier warm points `#E38A3C` outside bounds (static, 12 m range, slow 0.5 Hz flicker; 0 Hz in reduced motion) | `#DDE6FF` 0.7 | One Eulogy: two channel flames add two line lights, key unchanged | shadows + SSAO |
| The Broken Litany | white-gold `#F6EED8`, 1.3, 60° from above-N | `#8E86B0`, 0.4 | `#FFFFFF` 0.9 | The Litany Shatters: one mirror light off, key −15 %, no violet fill ever | glass floor shadows at strength 0.8 |
| The Throne Without Sound | neutral grey `#E8E6E2`, 1.2, 45° from N | red bounce `#8F2331`, 0.35 from the mantle path side | `#FFFFFF` 0.8 | P2: fragments add six dim bronze points; **P3: fill +40 %, rim off, ambient flatter** (spec "simpler and brighter around bodies") | strong |

Hub (Cloister): warm key `#FFE6C4` 1.0 at 40°, cool sky fill, no rim; six inlay segments light up per boss with the boss accent at emission 0.5.

### 1.8 Post-processing limits
- Tonemapping **Neutral** (ACES desaturates the painted palette `[inference]`); per-arena colour-grading LUT allowed at ≤ 25 % contribution.
- Bloom: threshold ≥ 1.2 (above every non-emissive value), intensity ≤ 0.15, scatter ≤ 0.6. Contact of weapon and body must be visible through any bloom — critic check §9.
- Vignette ≤ 0.20; no chromatic aberration, motion blur, film grain, lens distortion, or depth of field during control.
- No full-screen flash. Perfect guard = local ring at the contact point + player rim pulse (3 frames) + 1-frame 8 % exposure lift **capped** and removed entirely in reduced-flash. Death/victory desaturation is a 0.6 s LUT blend, never a white/black frame cut.
- Reduced-flash variant (A6 §5): every VFX prefab exposes `flashIntensity` and `strobeEnabled`; profile clamps ≤ 3 flashes/s and ≤ 40 % luminance delta; telegraph timing untouched (A6 test P31). Reduced-effects variant: particle counts × 0.4, trails keep the sweep shape, cue shapes untouched.

---

## 2. Silhouette plans

Reading rules from the camera (yaw 42–48°, pitch 48–56°): the most visible surfaces are the **top of the head, the shoulders, the near forearm and weapon, and the feet**. The far side of the body and everything under the jaw is nearly invisible. So: brightest values and the identifying asymmetry go on top surfaces; feet must be dark against pale floors and pale-edged against dark floors; weapons separate from the torso by ≥ 0.15 m in every attack pose.

### 2.1 The Unfinished (player)
- Proportions: 1.85 m to mask top; 7.5-head scale with the mask counted as 1.3 heads (mask 0.34 m tall, 0.28 m wide, bell profile with a **broken lower edge** and a **horizontal slot**, no eye holes); shoulders 0.52 m, asymmetric: cloth-wrapped shoulder +0.08 m; exposed dark metal arm (right, weapon arm) 1.1× length; hands 1.3× real; feet 0.32 × 0.16 m (oversized, spec §11.5); mantle 0.55 m trailing from the cloth shoulder, four bones.
- Camera read: mask top + pale shoulder form a bright wedge pointing in the facing direction; the mantle trails opposite the movement (facing/movement independence must be readable: mantle = movement, shoulder wedge = facing).
- Must be legible at 1080p mid camera (200 px tall): the facing wedge (mask+shoulder, ≈ 0.45 m ≈ 57 px), weapon separation from the body, feet.
- Anti-resemblance: no Elite Knight / Chosen Undead / Ashen One armour set; no Hollow Knight vessel (the mask is a broken bell with a slot and a visible clapper stub — never a smooth white insect mask with two eye holes); no red cloak + laurel (Zagreus); no pointed hood; no bandaged Hollow face; the ember red is a lining, never a glowing eye.

### 2.2 Morrowfang
- Proportions: shoulder height 2.3 m, rump 1.6 m (low rear, long forequarters), nose-to-rump 4.6 m, jaw 1.1 m long, 0.6 m wide open; collar 1.2 m outer diameter hanging 0.5 m below the throat with the clapper visible through a 0.35 m crack; chain 5.5 m (12 links of 0.45 m); paws 0.45 m; one ear broken (left, 40 % length). Hide clumps as 3-band shapes; iron braces on shoulders and spine top (bright from the camera).
- Camera read: the bright brass collar under a dark head, the forepaws, the chain trail. Chest lowering (Chain Pounce tell) must change the collar's screen height by ≥ 0.35 m (≈ 45 px).
- Legible thing: collar + jaw mass relative to the paws.
- Anti-resemblance: no Sif (no sword, no grey-white fur, no flowing coat); no Cerberus/doberman; no Red Wolf of Radagon (no glowing sword in mouth); no Bloodborne beast anatomy (no bat-like elongation); no plate-armoured "war hound" from generic fantasy kits.

### 2.3 Dame Avel
- Proportions: 2.15 m, shoulders 0.46 m (narrow), 8.2 heads; helm tall narrow closed "coffin" profile 0.32 m, no visible slit from the camera; blade 1.7 m single-edged, offset 0.25 m from the torso in idle; bell guard 0.22 m on the off arm; crimson sash 1.2 m from the hip, two bones; P1 posture rigid (spine 0° lean), P2 lowered stance (spine 12° forward, feet wider by 0.25 m).
- Camera read: blade line and sash direction; the sash must precede turns by 2–3 frames (branch cue for Broken Measure).
- Legible thing: the blade's angle and tip.
- Anti-resemblance: no Artorias/Abyss Watcher cloak; no Crucible Knight or Malenia (no wings, prosthetic, or great helm); no Hornet; no Sekiro Genichiro; no cross-slit great helm.

### 2.4 Root-Crowned Behemoth
- Proportions: hump 5.2 m, body length 8.0 m, crown adds 2.4 m (7.6 m total), crown asymmetric (right side 30 % larger, three bells left, five right, root mass over the left eye); split hooves 0.7 m; bark plates on neck/forequarters; left-flank pale scar 1.8 m; hump forward of the shoulder line by 0.6 m.
- Camera read: hump + crown mass vs the four hooves; the head lowering for Orchard Charge drops the crown by ≥ 1.2 m.
- Legible thing: hoof placement and the crown's orientation.
- Anti-resemblance: no Regal Ancestor Spirit / glowing deer god (Mononoke Forest Spirit): no symmetric antler rack, no luminous body; no Cleric Beast; no Shadow of the Colossus fur-and-stone plating; the crown is a tangle of roots and shrine wood with bells, never a deer's antlers.

### 2.5 Orra, the Wakeblade
- Proportions: 1.95 m lean (shoulders 0.40 m), curved blade 1.5 m, veil to mid-back, copper bells at the waist (six, 0.08 m); leans forward 8° in idle; feet narrow and long.
- Camera read: diagonal blade + veil trailing; Ember Edge flame only along the blade.
- Legible thing: the blade diagonal and which channel she is in.

### 2.6 Pell, the Censer Bearer
- Proportions: 2.3 m, shoulders 0.9 m, censer shield 1.1 m diameter hanging from a 0.5 m chain (directional: its facing must read as a disc vs an ellipse), short maul 1.1 m; layered cloth in three tiers; feet broad.
- Camera read: the round shield mass and its facing; smoke vessel glow inside only.
- Legible thing (pair): Orra = diagonal line, Pell = disc. Both blue, but Orra blue-black with copper points, Pell mid-blue with copper smoke.
- Anti-resemblance (pair): not Ornstein & Smough (no gold-thin + fat-round contrast, no lion helm, no hammer-belly); not Theseus & Asterius; not Godskin Duo; not Friede & Ariandel; the duo shares culture (blue mourning cloth, copper) but not silhouette.

### 2.7 Cardinal Veyr
- Proportions: 2.6 m including a 0.6 m cracked glass mitre split at the front; body 0.38 m shoulders, split vestment to the floor (two panels, 1.6 m); glass rapier-staff 2.2 m; rosary of eight shards orbiting the right shoulder at 0.5 m; inner dark body silhouette visible through glass at ≥ 60 % of the outer volume.
- Camera read: dark core inside pale glass; this is also the Mirror Choir tell (true copy has the dark core).
- Legible thing: the dark inner silhouette.
- Anti-resemblance: no Crystal Sage (no blue crystal robe/hat), no Pontiff Sulyvahn, no Radiance, no capirote/pointed hood (Blasphemous), no Bioshock glass; the mitre is broad and cracked, not a wizard hat.

### 2.8 Odran, the Unrung King
- Proportions P1: 2.4 m, shoulders 0.8 m (armour bulk), sword 2.0 m with a 0.09 m bell-metal spine, chain wrapped on the left forearm (8 turns), red mantle 1.6 m (three bones), broken crown integrated in the helm (0.25 m, three of seven points missing). P2: chain 6 m attached to the detached spine weight (0.35 m); chest crack. P3: 2.2 m, no crown or cuirass, shortened blade 1.2 m two-handed; human, exhausted stance (spine 10° forward, weight uneven).
- Camera read: sword and chain endpoints (spec §21.3 requires both visible); mantle direction for Red Mantle Step; P3 reads as a smaller, plainer figure — deliberately less silhouette.
- Legible thing: sword + chain endpoints.
- Anti-resemblance: no Gwyn, no Soul of Cinder, no Godfrey/Radagon (no red hair, no golden light, no hammer), no Nameless King, no Isshin; no flaming halo crown; the burning mantle is one edge, never a fire cloak.

---

## 3. Hub and arena composition rules

### 3.1 The Unrung Cloister (28 m circle, spec §14.2)
- Player speed 4.65 m/s (spec §12.2): 12 s = 55 m — every station is reachable if all are within ~24 m of any other; the layout below keeps the longest station-to-station walk at ~21 m.
- Spawn / **Return plinth** at S (radius 10.5 m); **Settings alcove** in the S wall beside it.
- **Silent Bell** at the centre on a 2.4 m platform; it becomes **Odran's door** (the "central bell chamber opens", spec §1).
- Five warden doors on the perimeter wall: Morrowfang N (0°, first in view), Avel NE (60°), Orra/Pell ESE (120°), Veyr WSW (240°), Behemoth NW (300°).
- Inner ring at radius 6.5 m: **Three Reliquaries** SE (three plinths 1.5 m apart + a move-preview stage), **Practice Effigy** SW (a 6 m clear circle), **Echo Ledger** E, **Vow Table** W (covered until six bosses are defeated).
- Floor: six inlay ring segments (one per boss) at radius 4 m; radial marks every 30°.
- Evolution per boss (spec §14.4): bell fragment appears on the bell (six tongue fragments in a ring), the boss's inlay segment gains its accent colour (emission 0.5), relic beside its door, inscription plaque readable (Alegreya SC, §7), spirit statues advance one step along the wall, one hub music layer (§6.5).
- Camera: Hub mode, wider (FOV 32°, 19 m), no boss group.

### 3.2 Combat-diagram template (every arena)
Fields per spec §11.7. Distances from the arena centre unless stated. Visual north (N) = screen top; entrance always S so the first frame reads entrance→boss along the screen's vertical axis. Deterministic capture positions `C0..C5` (§15.10 edge tests; file suffixes per A6 §2.5): `C0` centre, `C1` player N edge, `C2` player S edge, `C3` both in the NE corner/edge, `C4` boss at W edge player at centre, `C5` boss intro staging.

### 3.3 Floor-marking language for range reference
Concentric inlay rings at **2 m** intervals from the centre with half-ring ticks at 1 m, radial marks every 30°; ring value contrast vs floor ≥ 1.4:1 (visible, never a cue). Weapon reach references: Vigil 1.35 m, Maul 1.55 m, Glaive 2.25 m (A3 §5.1) — the 1 m ticks let a player learn "one tick = Vigil, one tick plus = Glaive". Each arena renders the same rings in its own material: cracked inlay (Courtyard), measurement lines (Hall, transverse not concentric — the seven lines at 2.6 m spacing replace rings), root ridges + footprints (Orchard), two funeral channels + flagstone courses (Two Wakes), lead seams of the stained glass (Litany), the hub's bell rings (Throne).

### 3.4 Arenas

| Field | Courtyard of the First Toll (Morrowfang) | The Measured Hall (Avel) | The Sunken Orchard (Behemoth) |
|---|---|---|---|
| Shape / size | circle Ø 25 m | rectangle 26 × 18 m (long axis E–W) | oval 34 × 27 m (long axis N–S) |
| Safe centre | r ≤ 6 m | 14 × 8 m centre | r ≤ 8 m mud |
| Perimeter | low broken cloister wall 1.1 m; wax channels 0.6 m wide, non-hazard | recessed candles outside bounds; wall 3 m | root ridges ≤ 0.4 m (no block); four shrine trees at r 12–14 m at NE/NW/SE/SW |
| Visual north | silent bell arch, 6 m tall | suspended balance mechanism, 5 m | largest dead shrine tree + hanging bells |
| Entrance | S gate | S doorway | S ramp down into the basin |
| Intro staging | boss at N under the arch, chain across the floor | boss at N on the seventh line | boss at N, head down, breath visible |
| Camera bounds | arena + 4 m; zoom 15.5–18.5 m (spec) | arena + 3 m; slightly closer than Morrowfang; target sternum | arena + 6 m; zoom 18–22 m; collision volumes on torso and crown |
| Lock point | chest/shoulder centre (spec) | sternum | chest + smoothed head proxy (A4 §8.3) |
| Hazard anchors | wall ring (Shoulder Rush stagger); arch (transition) | weight-drop strips along E and W sides (Falling Balance) | four trees (breakable), four root lanes (P2), mud scars |
| Phase-change state | arch cracked, amber spill, chain shortened and fixed in the arch | balance broken, one blade-weight in the background, crimson side light | trees leafless, four root lanes open, bark on one shoulder broken, bell roots glowing |
| Death staging | player falls where hit; boss returns to a slow circle at 6 m | boss lowers blade, one step back | boss stands over the spot, breath, no further motion |
| Practice reset | player C0, boss 8 m N | player C0, boss 7 m N | player C0, boss 10 m N |
| Capture positions | C0 (0,0); C1 (0,+11); C2 (0,−11); C3 (8,8); C4 boss (−11,0); C5 (0,+10) | C0; C1 (0,+8); C2 (0,−8); C3 (11,7); C4 boss (−12,0); C5 (0,+7.8) | C0; C1 (0,+12); C2 (0,−12); C3 (10,9); C4 boss (−12,0); C5 (0,+11) |

| Field | The Two Wakes (Orra/Pell) | The Broken Litany (Veyr) | The Throne Without Sound (Odran) |
|---|---|---|---|
| Shape / size | rectangle 30 × 24 m (long axis E–W) | circle Ø 28 m | circle Ø 31 m |
| Safe centre | 16 × 10 m between the channels | r ≤ 7 m | r ≤ 8 m |
| Perimeter | low braziers outside bounds; two shallow funeral channels 0.4 m deep running E–W at y = ±5 m (walkable, they mark Funeral Run lanes) | six mirror frames at r 13.5 m, each a distinct shape (arch, lancet, circle, square, hexagon, cracked oval) at N, NE, SE, S-SE, SW, NW (none directly S behind the camera) | six recovered fragments at r 14 m at 30°, 90°, 150°, 210°, 270°, 330°; red mantle path 3 m wide from S to centre |
| Visual north | tall mourning banner between two braziers | the largest arch mirror | incomplete bell hanging 9 m up |
| Entrance | S | S | S along the mantle path |
| Intro staging | Orra W (−10, 0), Pell E (+10, 0) | Veyr at N mirror, steps through | Odran at centre-N, calm stance |
| Camera bounds | arena + 4 m; group of player + both bosses, zoom cap 21 m | arena + 3 m; elevated slightly more than Avel; zoom reacts to pattern bounds | arena + 4 m; duel distance P1/P3, +2 m P2 |
| Lock points | Orra sternum; Pell shield centre-top; switch L/R (spec §19.3) | sternum (inner dark body) | chest |
| Hazard anchors | the two channels; brazier channel for Ember Edge; censer placement points (P2) | six mirrors (transit + patterns); floor panels that break in P2 (visual, marked dark seams) | six fragments (Fragment Call, Six Fragments, The Last Toll rise) |
| Phase-change state | two channel flames lit (One Eulogy); survivor phase: dead boss remains as a physical visual outside movement collision | selected floor panels broken with dark seams; one mirror fallen outside bounds | P2: fragments moved outward 1.5 m; P3: crown and cuirass on the floor at the transition point, effects stripped |
| Death staging | survivor stands over; the other mourns | Veyr returns to a mirror | Odran turns away, sword lowered |
| Practice reset | player C0; Orra (−8, 0); Pell (+8, 0) | player C0; Veyr at N mirror | player C0; Odran 7 m N |
| Capture positions | C0; C1 (0,+10); C2 (0,−10); C3 (13,10); C4 boss (−14,0); C5 both at staging | C0; C1 (0,+12); C2 (0,−12); C3 (9,9); C4 boss at W mirror; C5 N mirror | C0; C1 (0,+13); C2 (0,−13); C3 (10,10); C4 boss (−14,0); C5 (0,+7) |

Decorative collision: none inside any combat floor (spec §11.7). Everything with collision inside the floor is on this list: four shrine trees (until settled), Pell's placed censer (P2, no collision), fallen mirror (outside bounds). Ultrawide: expand the perimeter view only; nothing outside the 16:9 frame may attack (spec §11.9) — the camera's safe-frame query (A4 CR-8) uses the 16:9 rect, not the full width.

---

## 4. Asset, rig, and animation inventory

### 4.1 Player rig (spec §25.4 + sockets)
Bones (26): `Root`, `Pelvis`, `Spine_01`, `Spine_02`, `Chest`, `Neck`, `Head`, `Clavicle_L/R`, `UpperArm_L/R`, `LowerArm_L/R`, `Hand_L/R`, `Thigh_L/R`, `Shin_L/R`, `Foot_L/R`, `Toe_L/R`, `Mantle_01..04`. Sockets (deform-flagged, unweighted, A2 §E): `Weapon_R`, `Weapon_L_Helper`, `LockOn`, `VFX_Chest`, `VFX_Hand_L`, `VFX_Hand_R`, `VFX_Foot_L`, `VFX_Foot_R`, `VFX_Head`. Non-exported helpers (`use_deform=False`, dropped by deform-only export): `IK_Foot_L/R`, `Pole_Knee_L/R`, `IK_Hand_L` (two-hand grips). Generic rig (spec allows documented Generic; Humanoid only if mapping proves reliable). Weapon rigs (one armature each): `wpn_root`, `wpn_base`, `wpn_mid`, `wpn_tip` (+ `wpn_hook` Glaive; + `chain_01..03` Glaive bell chain; + `streamer_01..03` Glaive cloth streamers as secondary bones baked in Blender).

### 4.2 Player clip list (spec §25.5 × §13 × A3 §9 sharing rule)
Shared body clips (grip via a per-weapon additive layer, A3 §9) — **27** (`unfinished_<clip>`):
- `idle_base_loop` (upper body masked and replaced per weapon)
- `walk_{n,ne,e,se,s,sw,w,nw}_loop` (8), `sprint_loop`, `turn_l`, `turn_r`
- `dodge_fwd`, `dodge_back`, `dodge_side` (mirrored at runtime)
- `hurt_{front,back,left,right}` (4), `hurt_heavy`, `guard_break_body`
- `heal_phial`, `death`, `victory`, `interact_short`, `interact_door`, `bell_strike` (ending)

Weapon-specific — per weapon, **must not be shared** (A3 §9) — 22–23 each → **67** (`unfinished_<weapon>_<clip>`):
- `idle_loop`, `idle_var`, `hub_equip`, `hub_inspect_loop`
- `light_01`, `light_02`, `light_03`, `heavy`, `charged_hold_loop`, `charged_release`
- `dodge_attack`, `guard_counter`, `utility`
- `guard_enter`, `guard_loop`, `guard_exit`, `guard_impact`, `perfect_guard`, `guard_break_pose`
- Weapon Art: Vigil `art_stance_loop`, `art_success_cut`, `art_timeout_cut` (3); Maul `art_leap`, `art_land` (2); Glaive `art_p1`, `art_p2`, `art_p3` (3)

Mapping to §13 move names:
- Vigil: Opening Measure / Returning Line / Final Word = `light_01..03`; Bell Splitter = `heavy`; Last Measure = `charged_*`; Wake Cut = `dodge_attack`; Answering Edge = `guard_counter`; Pommel Toll = `utility`; Answering Cut = `art_*`
- Maul: Low Toll / Back Bell / Grave Nail = `light_01..03`; Burial Stroke = `heavy`; Deadfall = `charged_*`; Rising Stone = `dodge_attack`; Coffin Swing = `guard_counter`; Haft Check = `utility`; Funeral Drop = `art_leap` + `art_land`
- Glaive: Thorn Prick / Crooked Return / Harvest Line = `light_01..03`; Reaper's Arc = `heavy`; Funeral Pin = `charged_*`; Passing Thorn = `dodge_attack`; Crook and Cast = `guard_counter`; Backhook = `utility`; Reaping Passage = `art_p1..p3`

Total player first pass **94 clips**; final pass adds 2 idle variations per weapon, 4 locomotion lean variants, and hit-direction variants (~110).

### 4.3 Weapon models (3)
`sk_vigil_blade` (blade 1.35 m reach, width 0.09 m, bell-metal spine, chipped single edge, cloth tie), `sk_grave_maul` (haft 1.55 m, asymmetric black stone head 0.44 m with bronze bell fragments on one side, wax seals), `sk_thorn_glaive` (2.25 m, crescent iron blade, backward thorn hook, bell chain, three streamers). Each: 1 mesh, 1 armature, 2–3 material slots (`m_vigil_iron`, `m_vigil_brass`, `m_vigil_cloth`; `m_maul_stone`, `m_maul_brass`, `m_maul_wood`, `m_maul_wax`; `m_glaive_wood`, `m_glaive_iron`, `m_glaive_cloth`, `m_glaive_brass`), hub display variant is the same file on a reliquary plinth.

### 4.4 Boss models, rigs, clips (spec §25.6 × §16–21; clip names per contract request 3)
Every boss: `idle_loop`, `idle_var`, locomotion (`walk_loop`, `run_loop`, `turn_l`, `turn_r`, `backstep`), `hurt_light`, `hurt_heavy`, `break_enter`, `break_hold_loop`, `break_exit`, `transition_p2` (and `_p3` for Odran), `death`, `intro`, `victory_hold_loop` (player dead), plus every attack (tell + active + recovery in one clip; `_miss`/`_hit` recoveries as separate clips where the spec gives different recoveries). Counts below are first pass.

- **Morrowfang** → **~38 clips**
  - rig: `Root, Pelvis, Spine_01..03, Chest, Neck_01..02, Head, Jaw, Ear_L, Ear_R (broken), Scapula_L/R, UpperArm_L/R, LowerArm_L/R, Paw_F_L/R, Thigh_L/R, Shin_L/R, Paw_H_L/R, Tail_01..03, Collar, Clapper, Chain_01..12`; sockets `LockOn` (chest), `VFX_Collar`, `VFX_Jaw`, `VFX_Paw_F_L/R`
  - common 16 (§4.4 head)
  - P1: `bell_jaw_snap`, `foreclaw_rake` (+ mirror), `rake_bite_delay` (pause + opposite snap), `chain_pounce` + `_hit` + `_miss` (1.15 s), `dragging_circle_loop` + `_exit`, `collar_toll` (plant, two strikes), `shoulder_rush_loop` + `_wall_stagger` (1.5 s) + `_clean_recover`
  - P2: `twin_pounce_pivot`, `broken_toll`, `chain_reversal_snag`, `frenzy_retreat`
  - transition: `transition_run_to_arch`, `transition_collar_strike`
- **Dame Avel** → **~38 clips**
  - rig: player hierarchy + `Sash_01..02`; sockets `Sword`, `BellGuard`
  - P1: `first_measure`, `second_measure`, `third_measure_a`, `third_measure_b` (two fixed delays, spec §17.5), `red_line_thrust`, `bell_guard_enter` / `_loop` / `_exit`, `measured_rebuttal`, `heel_of_judgment`, `processional_step_l` / `_r`, `falling_balance_cut`
  - P2: `broken_measure_reverse`, `broken_measure_overhead`, `procession_cleave` (3 cuts), `silent_thrust`, `severed_rule`, `last_measure_kneel`
  - transition: `transition_guard_shatter`
- **Root-Crowned Behemoth** → **~34 clips**
  - rig: quadruped as Morrowfang + `Hump`, `Crown_L/R` roots ×6, `Bell_01..08`, `Bark_Shoulder_L/R`; sockets `LockOn` (chest), `Head` (A4's smoothed head proxy is Unity-side), `VFX_Hoof_F_L/R`, `VFX_Hoof_H_L/R`, `VFX_Crown`
  - P1: `root_crown_sweep`, `forehoof_crush`, `twin_stomp`, `orchard_charge_loop` + `_tree_stagger` (1.65 s) + `_clean` (0.95 s), `side_crush`, `rear_kick`, `root_bellow`
  - P2: `crown_plow_loop` + `_exit`, `bellroot_eruption_stamp`, `crown_cast`, `dying_orchard_exhausted`
  - transition: `transition_crown_tear`
- **Orra** → **~34 clips**
  - rig: humanoid + `Veil_01..03`, `Bells`
  - attacks: `wake_cut`, `veil_pair` (slash, step, delayed reverse), `funeral_run_loop` + `_cut_in` + `_miss_edge`, `ember_edge_drag` + `_swing`, `veiled_retreat`
  - coordinated / support: `passing_wake_path`, `bell_between_strike`, `shared_guard_loop`, `support_mark_dash`, `grief_transition`
  - survivor: `long_wake`, `censer_recall_throw` + `_recall`
- **Pell** → **~32 clips**
  - rig: broad humanoid + `Censer_Chain_01..03`, `Censer`, `Cloth_01..03`
  - attacks: `censer_hammer`, `shield_procession_loop` + `_halt`, `shield_bash`, `mourning_smoke_plant`, `copper_drop`
  - coordinated / support: `passing_wake_hold_loop`, `bell_between_roll`, `shared_guard_loop`, `support_place_censer`, `grief_transition`
  - survivor: `wake_hammer`, `ember_procession_loop` + `_bash`
- **Cardinal Veyr** → **~40 clips**
  - rig: humanoid + `Mitre`, `Vestment_L/R_01..03`, `Rosary_01..08` (rest positions; the orbit is Unity-side), socket `Staff`; separate opaque inner-body mesh
  - P1 melee: `glass_point`, `litany_cut`, `refracted_pair` (thrust, pane step, reverse), `censer_of_glass`
  - P1 patterns: `cast_sixfold_fan`, `cast_rosary_orbit_loop` + `_release`, `cast_white_line`, `cast_psalm_rings`, `mirror_transit_depart`, `mirror_transit_arrive`
  - P2: `black_point`, `shattered_litany_advance`, `mirror_choir_emerge_point`, `mirror_choir_emerge_censer`, `cast_glass_rain`, `final_verse_kneel`
  - transition: `transition_shatter`
- **Odran** → **~56 clips**
  - rig: humanoid + `Mantle_01..03`, `Chain_01..14`, `ChainWeight`; detachable meshes `Crown`, `Cuirass`; sockets `Sword`, `ChainHand`
  - common 16 + `transition_p3`, `idle_p2_loop`, `idle_p3_loop`
  - P1: `lawful_cut`, `crown_sequence` (3), `kings_weight`, `red_mantle_step_l` / `_r`, `chain_hand`, `royal_guard_enter` / `_loop` / `_exit` + `royal_guard_counter`, `fragment_call_gesture`
  - P2: `chain_arc`, `returning_toll_throw` + `_wait_loop` + `_return`, `broken_procession` (cut, arc, shoulder), `bell_drag_loop` + `_lift`, `six_fragments_stance` + `_melee`, `crownless_grab` + `_hit` + `_miss` (1.35 s), `kings_refusal_dash`
  - P3: `uncrowned_cut`, `empty_throne` (2 + optional thrust), `human_error`, `last_guard_enter` / `_loop` / `_lower`, `unrung_rush` (3 steps + thrust), `last_toll_prepare`, `last_toll_cut`, `last_toll_kneel`, `death_drop_sword`
Boss clips first pass **≈ 272**; final pass adds hurt-direction variants, second idle variations, and two-speed locomotion per boss (~320).

### 4.5 Hub props (first pass ~32 meshes)
`sm_silent_bell`, `sm_bell_platform`, `sm_bell_fragment_01..06`, `sm_reliquary_plinth_a/b/c`, `sm_practice_effigy` (rigged `sk_practice_effigy`, 6 clips: idle, hit, attack_slow, attack_fast, guard, reset), `sm_warden_door_{morrowfang,avel,behemoth,orra_pell,veyr}`, `sm_bell_chamber_gate`, `sm_echo_ledger`, `sm_vow_table` + `sm_vow_table_cover`, `sm_settings_alcove`, `sm_return_plinth`, `sm_relic_01..06`, `sm_inscription_plaque_01..06`, `sm_spirit_statue_a/b/c` (3 poses × 4 instances), wall modules `sm_cloister_wall_a/b`, `sm_cloister_arch`, `sm_cloister_column`, floor `sm_cloister_floor` + six inlay segments `sm_inlay_segment_01..06`.

### 4.6 Arena meshes (first pass ~58)
Courtyard: floor, wall module ×2, bell arch (+ `_broken`), wax channel module, gate. Hall: floor with seven lines, wall module, balance mechanism (+ `_broken`), blade-weight, candle row. Orchard: basin floor, root ridge ×3 variants, shrine tree (+ `_broken`, `_settled`) ×1 with 4 placements, mud scar decal set, bell-root reveal ×4. Two Wakes: floor with channels, brazier ×2 variants, banner, censer (placeable), channel flame mesh. Litany: glass floor (panel set, 18 panels + `_broken` states), mirror frame ×6 shapes (+ `_fallen`), lead seam mesh. Throne: floor with rings, incomplete bell, fragment ×6 (+ `_risen`), mantle path, throne remnant (background), crown + cuirass drop meshes.

### 4.7 VFX prefabs (spec §24.7 categories; ~46, each with `_reduced` variant = same prefab, parameter set)
`vfx_trail_light_{vigil,maul,glaive}` (3), `vfx_trail_heavy_{…}` (3), `vfx_charged_cue_{…}` (3), `vfx_guard_impact_{vigil,maul,glaive}` (3), `vfx_perfect_guard_ring` (1), `vfx_break_burst` (1 generic + 6 boss-family debris sets), `vfx_toll_threshold_{25,50,75,100}` (4), `vfx_art_{vigil,maul,glaive}` (3, Maul includes the player-owned target ring), `vfx_phial_heal` (1), floor cues `vfx_floorcue_{ring,lane,strip,circle,fan,v,scar,broken_ring}` (8, decal-based), projectiles `vfx_proj_{brass_shard,root_chunk,glass_shard,glass_beam,copper_ring,fragment_lane}` (6), `vfx_phase_transition_{morrowfang,avel,behemoth,duo,veyr,odran_p2,odran_p3}` (7), `vfx_death_player`, `vfx_death_boss_generic`, `vfx_victory_relic` (3), surface impact sets `vfx_impact_{hide,iron,brass,glass,wood,stone,mud,cloth}` (8, pooled).

### 4.8 UI assets (~64)
Fonts 2 (+2 TMP SDF atlases each at 4096² for the display face, 2048² for body); glyph sprite atlases 3 (`ui_glyph_kbm`, `ui_glyph_xbox`, `ui_glyph_generic`, 64 px cells); HUD: health/stamina bar frames (2), phial pip states (3), Toll ring (ring, 4 notch states, full-state glyph), weapon icons (3), Art glyphs (3), guard-break indicator, boss bar frame, phase notch, Break bar, target highlight, offscreen chevron; title treatment (1 SVG-derived mesh or 2048 sprite); relic icons 6; move-list icons 33 (one per move row); tutorial card frames 1 + 10 illustrations (rendered from Blender previews, not hand-drawn); death/victory backplates (2, translucent); settings widgets (slider, toggle, dropdown, focus ring) 4; cursor 1; version text style.

### 4.9 First-pass vs final-pass
First pass (blockout, must exist before any critic scoring of 7–12): all models at silhouette fidelity with 3-band vertex-colour materials (no baked textures), all rigs, player 94 clips, per boss the common 16 + all Phase One attacks, three arenas' floors and perimeters, HUD, death/victory/pause. Final pass: baked textures, Phase Two/Three clips, hub evolution states, all VFX variants, full settings/move list/tutorial cards, music suites. Realistic totals: **~10 characters (7 bosses incl. Orra/Pell separately + player + effigy + pilgrim optional), 3 weapons, ~90 props, ~400 clips, ~46 VFX, ~64 UI assets, ~420 SFX files, 13 music suites (≈ 45 stems)**.

---

## 5. Practical Blender-generation plan (Blender 5.2.0 LTS, bpy, headless) — everything marked `[probe]` ran in this task

### 5.1 Script skeleton and headless hygiene
- Start: `bpy.ops.wm.read_factory_settings(use_empty=True)`; **never** trust `--factory-startup`'s scene (it contains `Cube`, `Light`, `Camera` — this contaminated my first measurement `[probe]`). Assert `len(scene.objects)==0` before building. Set `scene.render.fps = 60`, metric units, unit scale 1.0, author facing −Y (PIPELINE-3D §3 rule 1; A2 axis check).
- Deterministic: seed `random.seed(<library_id>)`; no `bpy.ops` that depend on a 3D-view context (`bpy.ops.view3d.*`, `bpy.ops.sculpt.*`, `bpy.ops.paint.*` brush strokes); prefer data API (`bmesh`, `mesh.attributes`, `object.modifiers.new`) over operators. Operators that do work headless `[probe]`: `mesh.primitive_*` (only in OBJECT mode — in EDIT mode they add to the edited mesh), `object.mode_set`, `uv.smart_project` (EDIT mode), `object.bake` (Cycles), `render.render(write_still=True)`, `wm.save_as_mainfile`. Use `bpy.context.temp_override(...)` when an operator needs a specific active object/area.
- Blender 5.2 API notes `[doc]`: Geometry Nodes modifier inputs moved from `modifier["identifier"]` to `modifier.properties.inputs.<identifier>.value`; `gpu.init()` exists to initialise the GPU in background mode (not needed for `render.render`, useful for `gpu` offscreen contact sheets); `Action.fcurves` is gone since 5.0 (A2-R10) — use `action.layers[0].strips[0].channelbag(slot)`.

### 5.2 Building convincing stylized characters without a sculptor
1. **Part-based massing.** Each body part is a primitive (cylinder/cone/cube/uv-sphere, 8–16 segments) placed from a JSON "proportion sheet" (§2 numbers), then `BEVEL` (width 0.02–0.04 m, 2 segments) + `SUBSURF` level 1 (render 1) for soft big planes; hard parts (armour plates, bell mask) keep bevel only `[probe: BEVEL, SUBSURF]`.
2. **Skin-modifier limbs and roots.** Limbs, fingers, tails, chains' visual bodies and Behemoth crown roots are vertex/edge chains with per-vertex radii (`mesh.skin_vertices[0].data[i].radius`), `SKIN` + `SUBSURF` `[probe]`; Skin modifier `Branch Smoothing` relaxes branch points, `Mark Root` sets the rotation origin `[doc]`. Radii taper by a curve (e.g. forearm 0.075→0.045 m).
3. **Lattice deformation for asymmetry and attitude.** A 3×3×3 lattice per torso (`LATTICE` modifier) with authored point offsets (raised cloth shoulder, Behemoth hump, Avel's rigid upright chest) `[probe: 27 points, one point offset]`; asymmetry is data, not noise.
4. **Displace for brush-like breakup.** Legacy procedural textures still exist in 5.2 (`bpy.data.textures.new(type='CLOUDS')`) and drive `DISPLACE` at 0.01–0.02 m `[probe]`; applied only to hide/cloth/stone parts, never to blades or bell metal.
5. **Cloth/mantle as skinned strips.** The mantle, sash, veil, vestment are subdivided planes (4×8 quads) skinned to `Mantle_01..n` chains; animation is baked secondary motion (§5.5), not runtime cloth.
6. **Chains as bone chains.** 12–14 link meshes parented to `Chain_01..n` bones; motion baked from a scripted verlet pendulum (§5.5); the gameplay chain path (Dragging Circle) is Unity data; the visual chain follows sockets and the baked keys.
7. **Vertex colours by script.** `mesh.color_attributes.new(name, 'BYTE_COLOR', 'CORNER')` + `foreach_set` `[probe]`; band by height/part/curvature; this is the first-pass material (URP Lit with vertex colour via a Shader Graph Lit variant `[inference]`) and the mask for the final bake.
8. **Baked procedural textures.** Shader nodes (Noise/Voronoi/Wave → `ColorRamp` with `CONSTANT` interpolation = value bands) baked with Cycles `DIFFUSE`, contributions `Color` only (`use_pass_direct/indirect = False`) into the active `Image Texture` node `[probe 256² in 0.087 s; doc: Image Textures vs Active Color Attributes targets]`; bake `_bc` 1024²/2048², `_n` from a high-subdivision duplicate (`Selected to Active`, `NORMAL` bake), `_maos` from a roughness/metallic band node tree via `EMIT` bakes of each channel then packed with numpy. CPU samples 4–16; margin 4 px. Expected 2048² bake time ≈ 1–3 s per map on this CPU `[inference from the 256² timing]`.
9. **Hand-painted look** = constant-step ramps (3–4 bands), a low-frequency warm/cool shift across the body (gradient node), 1-px light edge on dark cracks, no photographic noise.
10. **Materials**: one `m_<subject>_<family>` per family, backface culling on, textures local (PIPELINE-3D §3 rule 5; A2 §E).

### 5.3 Rig generation
`object.armature_add` → EDIT bones from the proportion sheet (heads/tails at joint positions, `use_connect` in chains, `use_deform=True` on all skin bones and sockets, `False` on IK/pole helpers) `[probe: 25 bones]`. Automatic weights are unreliable on part-based meshes; use **per-part vertex groups** (each part is fully owned by one bone, with a 2-ring blend at joints via `bmesh` distance falloff) — this is why parts stay separate objects until a final `join` + `Triangulate`. IK: `pose.bones['Shin_L'].constraints.new('IK')` with `chain_count=2` and `IK_Foot_L` target `[probe]`; IK is only an authoring aid — FBX export bakes evaluated bone transforms (A2 §E `bake_anim_*`). Weapon socket `Weapon_R` at the hand with a documented grip offset per weapon (`wpn_root` aligns to it). Validation (`Tools/Blender/validate_rigs.py`): bone names exactly §25.4, sockets present and `use_deform=True` (A2-R10), zero-weight vertices = 0, two-hand Maul grip distance ≤ 0.02 m, Glaive leverage (hands 0.9 m apart), mask/mantle no intersection in the T-pose and the guard pose.

### 5.4 Animation authoring by script (slotted Actions, Blender 4.4+ API) `[probe]`
```python
act = bpy.data.actions.new(name); act.use_fake_user = True
slot = act.slots.new(id_type='OBJECT', name=arm.name)
ad = arm.animation_data_create(); ad.action = act; ad.action_slot = slot   # explicit, per A2 B.2
act.use_frame_range = True; act.frame_start, act.frame_end = 1, 35          # 0.58 s at 60 fps
pb.keyframe_insert("rotation_quaternion", frame=f)                          # pose keys
cb = act.layers[0].strips[0].channelbag(slot)                               # F-curves live here (Action.fcurves is gone)
for fc in cb.fcurves:
    for kp in fc.keyframe_points: kp.interpolation='BEZIER'; kp.easing='EASE_IN_OUT'; kp.handle_left_type=kp.handle_right_type='AUTO_CLAMPED'
act.pose_markers.new("bw_contact_start").frame = 13; act["bw_contact_window"] = [13, 19]
```
Swapping clips on one armature: `ad.action = other; ad.action_slot = other.slots[0]` `[probe: two Actions]`.
- **Timing comes from the data rows**, never invented: Vigil Light 1 (spec §13.1) wind-up 0.16 s → anticipation key at frame 8, hold 2 frames (8–10), contact snap 10→13 (`EASE_IN` on the contact key), active 13–19 (0.21–0.32 s), overshoot at 22, settle to 35 (0.58 s), combo-window pose readable from 20. Every attack gets the four beats spec §11.8 demands: anticipation silhouette (unique per attack — a different limb leads), attack path, contact/miss pose, recovery pose.
- **Root displacement**: keyed on the `Root` bone (location) to match A3's `MovementCurve` exactly (same metres at the same seconds) for previews; the exporter samples it to `rootCurve60`, then zeroes the XZ F-curves before FBX export (contract request 4). Boss motion the same (A4's motor owns displacement).
- **Foot plants**: IK targets pinned between `bw_foot_plant_*_start/end` markers; the validator samples foot world positions and fails on > 0.02 m drift inside a plant window ("sliding feet", spec §25.8).
- **Secondary motion** (mantle, sash, chain, bells): a per-clip pass computes each chain bone's rotation from the parent's velocity with an authored lag (2–4 frames per link) and damping, then keys it — deterministic, matches contact frames, needs no runtime physics. Runtime bone springs are an optional polish layer (presentation only).
- **Quadruped gait**: authored from a gait table (walk 4-beat lateral sequence, trot 2-beat diagonal, gallop for Shoulder Rush) with phase offsets per leg, spine compression coupled to stride (Morrowfang "spine compression, paw placement, head weight, chain inertia", spec §16.2); head bone counter-rotates 30 % of chest pitch. Paws plant via IK with the plant windows above.
- **Mirroring**: `foreclaw_rake` L/R and Processional Step L/R via a script mirror (swap `_L/_R` channels, negate X) — verified nothing here; standard technique `[inference]`.

### 5.5 Contact-frame and semantic metadata (§25.7)
Pose markers + Action custom props (§5.4) → `a_<clip>.meta.json` written by `export_all.py` (contract request 4). `validate_actions.py` fails on: missing `bw_contact_*` on any attack clip, contact window outside the A3 row's active window by > 1 frame, missing foot-plant markers on locomotion, loop clips whose first/last pose differ by > 0.5° on any bone, root curve divergence from the authored `MovementCurve` > 0.05 m (A3 §3.5 warning threshold is Unity-side; Blender pre-checks).

### 5.6 Preview render pipeline (`render_previews.py`, EEVEE headless `[probe: 1080p in 2.24 s]`)
- Engines: `BLENDER_EEVEE` (accepted identifier in 5.2 `[probe]`; `-E help` lists engines `[doc]`); fallback `BLENDER_WORKBENCH` (untested, A2-R11).
- Per asset, one contact sheet PNG: rows = poses (idle, anticipation, contact, recovery, Break, deformation stress: arms up/twist), columns = cameras `front`, `side` (orthographic), `rear`, `threeq` (35° elevation, matches A6 `front34`), `gameplay` (yaw 45°, pitch 52°, 17 m, FOV 28°, vertical sensor fit) — the gameplay column at **1920×1080 full frame with a 1 m ruler overlay** so legibility is judged at the true pixel scale (§0.3). Two light rigs: neutral three-point, and the arena preset from §1.7 (JSON).
- Turntables: 36 frames at 512² per weapon and boss idle; attack strips: every 3rd frame of each attack clip from `gameplay` and `side` (spec §11.8 rejects single-angle approval).
- Wireframe row: `scene.display.shading.light='FLAT'` + wireframe overlay via Workbench `[inference; untested]`.
- Output: `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\cap_<subject>_sheet_<pose>.png` (A2 §E; repo keeps `Docs/ASSET_MANIFEST.md` rows only).

### 5.7 Iteration loop — what the critic checks and the one-line fix
| Failure seen on the sheet | Usual cause | One-line fix |
|---|---|---|
| Collapsed shoulders in raised-arm pose | clavicle bone too short / weights on Chest | lengthen `Clavicle_*` to 0.17 m; move shoulder-cap loop to `UpperArm` |
| Candy-wrapper wrist/forearm twist | one bone across the forearm | add `LowerArm_Twist` helper or halve twist range in keys |
| Separated hands on the Maul | second hand not IK-pinned | pin `IK_Hand_L` to `wpn_mid` with `chain_count=2` |
| Sliding feet | plant window shorter than the stride hold | extend `bw_foot_plant_*` to cover contact; re-bake IK |
| Weapon unreadable from `gameplay` | blade edge-on at contact | rotate the contact pose so the blade plane faces the camera ≥ 35°; widen blade to ≥ 0.09 m |
| Thin/dead material | smoothness uniform, no band shift | add a second ramp stop and a 0.05 Y warm/cool gradient |
| Intersecting armour/cloth | plates too close in rest | offset plate 0.03 m along its normal; add a cloth bone gap |
| "Procedural blob" read | equal segment counts everywhere, no asymmetry | apply the lattice offsets from §2; reduce segments on secondary parts to 8 |
| Silhouette too small at `gameplay` | feature < 0.12 m | scale the feature; if it cannot grow, remove it |

---

## 6. VFX and audio language

### 6.1 VFX
Impact hierarchy (spec §24.7): **tell > player position > contact > boss state > atmosphere**. Practically: nothing may cover a floor cue or the player's feet; contact effects live at the weapon tip for ≤ 0.25 s; atmosphere is static or ≤ 0.2 Hz.

| Category | Shape | Motion / duration | Colour | Reduced-flash / reduced-effects |
|---|---|---|---|---|
| Light weapon trail | ribbon from `wpn_mid` to `wpn_tip`, width = blade width | exists only during the active window (`HitContact`-independent, keyed to `AttackStarted` + active ticks), fades 0.10 s, follows the **actual baked sweep** (A3 §5.1 tracks) | pale iron `#C9D2DA` at 60 % | width × 0.7; unchanged timing |
| Heavy weapon trail | same, width × 1.6, dark outer edge | fades 0.16 s; one dust ring at contact (Maul) | iron + weapon accent | same |
| Charged cue | thin ring on the floor around the player's feet growing 0.4→0.9 m over the charge; tick at threshold, fills at full | ≤ 1 emitter | grey-white | ring only, no sparkle |
| Guard impact | 12 short sparks + 1 flat "clap" disc at the contact | 0.12 s | weapon family colour | disc only |
| Perfect-guard ring | ring 0.6 m expanding to 1.1 m in 0.13 s at the contact point + player rim pulse 3 frames | 0.25 s | `#D8FBFF` (only cyan) | ring only, no exposure lift |
| Break burst | boss-family debris (brass shards / glass / bark / cloth) burst from the Break pose + one slow ring | 0.6 s; the Break pose stays visible through it | boss accent | half count |
| Toll thresholds 25/50/75/100 | Toll ring notch lights; at 100 a slow 1 Hz breath on the ring + Art glyph fade-in | no flashing (spec §12.8) | player ember red → bone at 100 | identical |
| Weapon Arts | Vigil: brace stance shimmer on the blade edge; Maul: player-owned grey landing ring + one dust column; Glaive: three linked passage ribbons | per-art | weapon accent | ribbons thinner |
| Phial heal | drip of wax-light down the mask for 0.5 s | 0.5 s | bone | same |
| Boss floor marks | §1.4 cue grammar, decal-based | data-driven timing (A4 `TelegraphCue`) | cue material | edge thickened, hatch added (A6 §5) |
| Projectile trails | core + dark edge (A4 `ProjectileVisualProfile`), short 0.3 m tail | constant speed | boss accent core tint ≤ 20 % | edge +50 %, 1 px outline (A6) |
| Phase transitions | arena-anchored: arch crack light, balance drop, root lanes, channel flames, floor panel cracks, fragment shift | 2–7 s, never a full-screen fade | arena accent | motion kept, flash removed |
| Death | player: mask light goes out, mantle settles; boss: no explosion (spec §21.11 for Odran generalised) | 1.2 s desaturation LUT blend | — | same |
| Victory | relic rises at the Break-pose position | 3 s | boss accent | same |

Rules enforced in prefabs: effect begins on the real event (`HitContact`, `PerfectGuarded`…, A3 §12.4); pooled and fully reset; no particle may render below y = 0.05 m over the player's feet; visual collision slightly larger than damaging collision for projectiles (A4 `collisionRadius ≤ 0.80 × artRadius`).

### 6.2 Audio plan
Mixer groups exactly spec §24.2 (`Master, Music, Ambience, Player, Boss, Weapons, Impacts, Telegraphs, UI`). Snapshots `Hub, ArenaIntro, Combat, PhaseTransition, PlayerDeath, BossDeath, Pause, Practice` blended with `AudioMixerSnapshot.TransitionTo(timeToReach)` or weighted `AudioMixer.TransitionToSnapshots(snapshots, weights, timeToReach)` `[doc]`. Starting values: Combat = Telegraphs 0 dB, Music −6, Ambience −12, Weapons −3, Impacts −2, Boss −2, UI −8; PhaseTransition = Music −3, Boss +1, Weapons −6; PlayerDeath = Music −12 over 0.4 s (no restart pop: retry fades in over 0.6 s), Impacts −∞ after 0.3 s; Pause = everything but UI −18 with a 400 Hz low-pass on `Master` `[inference]`. Ducking: Telegraphs sidechain-duck Weapons/Impacts by ≤ 4 dB for 0.25 s (spec: sparingly). Mono option: sum with lateral cues preserved as level differences (Glaive lateral motion, spec §24.3).

Weapon families and minimum variant counts (spec §24.3): per weapon 4 light swings, 3 heavy swings, 8 surface impacts × 2 variants, miss/air 3, guard impact 3, perfect guard 2, utility 2, Art 2–3 layers, equip 2, hub handling 3 → ≈ 45 files per weapon, 135 total. Bosses ≈ 30–45 each (≈ 250). UI ≈ 20. Total ≈ 420 WAV at 48 kHz/24-bit, normalised to −6 dBFS peak, randomised ±1 semitone / ±2 dB at runtime within authored bounds.

Boss audio identities (spec §24.5) → recipes: Morrowfang chain drag + breath + cracked brass + paw impacts + **two-stage bell cue** (stage 1 damped low strike at tell start, stage 2 open ring at the commit point; branch cues = one click / two clicks of the collar for Rake–Bite Delay, spec §16.5). Avel spine taps (1 tap = First Measure, 2 = continuation), sash, measured footsteps, guard bell, **silence** before delayed attacks (no drone during the 0.46–0.54 s delay). Behemoth root creak, low breath, antler bells with delayed inertia (one bell voice per bone velocity), hoof compression, tree fracture. Orra/Pell distinct foot and weapon signatures (Orra light + copper bells; Pell heavy + chain), **token handoff motif** (a two-note copper figure, Orra→Pell descending, Pell→Orra ascending), censer, cloth, survivor transition (grief chord). Veyr glass singing tones, mirror travel panned along the perimeter path, shard speed = pitch, **true vs false mirror**: only the true mirror carries the low inner-body hum. Odran sword + chain weight, incomplete bell motif (missing the fifth partial), one musical layer per fragment, Phase Three strips sound.

Undeflectable pulse (one asset): two sines at 58.6 Hz and 62.5 Hz (16:15 dissonance) with a 0.35 s swell and 0.5 s decay, 7 Hz tremolo, low-pass 400 Hz, mono, −8 dBFS; paired with `floorcue.broken_ring` by the validator (A4 §9).
Toll escalation 25/50/75/100: a struck bell partial at each threshold — 25: hum only (110 Hz), 50: + prime (220), 75: + tierce (264), 100: full chord with the nominal (440) and a 2 s tail; no repeat until the Toll drops below the threshold.

### 6.3 Synthesis recipes (Python numpy → 48 kHz WAV; `Tools/Audio/synth_*.py`; numpy 2.5.2 verified on Python 3.14; `scipy` to be added via `uv` for filters, or implement biquads in numpy)
- **Metal transient (iron edge)**: 6 decaying sines with inharmonic ratios 1, 2.32, 3.95, 5.40, 7.10, 9.2 × f0 (Vigil 1.8–2.6 kHz, Odran sword 1.2 kHz), decays 40–120 ms (higher = shorter), + 3 ms white-noise burst band-passed 3–8 kHz, soft `tanh` saturation ×1.4, DC-blocked.
- **Bell additive with detuned partials**: partial ratios relative to the prime: hum 0.5, prime 1.0, tierce 1.2, quint 1.5, nominal 2.0, deciem 2.51, 2.66, 3.0, 4.2; each partial rendered twice detuned ±0.3–0.8 % (beating), individual decays (hum 4–8 s, upper < 1 s), strike noise 8 ms. Morrowfang stage 1: f0 220 Hz, all decays × 0.12 (damped); stage 2: f0 330 Hz, open. "Cracked": add a partial at 1.09 × nominal and 0.5 % FM jitter at 11 Hz. Odran "incomplete": omit the quint and nominal.
- **Cloth**: white noise → band-pass with centre sweeping 400→2500 Hz over 80–200 ms (swish), −3 dB/oct tilt; rustle = three overlapping 40 ms bursts.
- **Wood resonant body**: 2 ms click → three parallel resonators (biquad band-pass, Q 15–30) at 180, 410, 760 Hz, decay 150–300 ms; strain/creak = narrow resonator (Q 40) swept 90→160 Hz over 0.4–0.9 s driven by a stick-slip pulse train (20–40 Hz, jitter 30 %).
- **Canine breath / vocal (formant noise)**: pink noise → two formant band-passes (F1 400–700 Hz, F2 1100–1600 Hz) shaped by a 0.6–0.9 s breath envelope; growl = pulse train 45–70 Hz with 8 % jitter through the same formants + low-pass 2.5 kHz; bark = 90 ms with a pitch glide 180→120 Hz.
- **Glass**: high-Q modal partials (ratios 1, 2.71, 5.15, 8.0) at 1.5–3.5 kHz, decays 0.8–2 s, slight chorus (±0.2 %); shatter = 20–40 randomised 8–15 ms modal hits across 2–7 kHz over 120 ms + crackle noise.
- **Root creak**: as wood strain but with two swept resonators an octave apart and a 0.9 s duration.
- **Hoof compression**: sine pitch-drop 90→45 Hz over 60 ms + 40 ms noise burst band-passed 200–600 Hz (mud) + sub 30 Hz layer (impacts only), total 180 ms.
- **Chain drag**: granular stream of 8–20 ms metal transients (recipe 1 at 3–6 kHz) at 25–60 grains/s with ±3 dB / ±15 % pitch jitter, low-pass tracking drag speed (600 Hz slow → 4 kHz fast), heavier link clank every 0.3–0.7 s.
- **Copper flame**: filtered noise 150–900 Hz with 6 Hz amplitude flutter + faint 1.6 kHz sizzle; **surface impacts**: metal/wood/stone/glass recipes at lower f0 with a body thump (sine 60–120 Hz, 80 ms).

### 6.4 Music plan (spec §24.6)
Production path (license-clean, local, deterministic): algorithmic composition in Python (own generator: motifs, rhythm grids, phase layers; MIDI written directly or via `mido` installed with `uv`) → **fully synthesized stems** with the same numpy engine (bells from §6.3, formant "voice" pads instead of a choir, plucked/struck physical models, filtered-noise percussion, low drones). Optional secondary path: FluidSynth + a soundfont **only** with a documented redistributable license recorded in `ASSET_MANIFEST.md` (FluidSynth not installed; not verified; treated as a stretch).
Quality ceiling, honestly: dark electroacoustic/ritual-ambient with real bell physics is credible for this world; orchestral strings, real choir, and acoustic drums are **not** achievable — "choir layer" (Veyr) is a vowel-formant pad, "two-string motif" (Odran P3) is a bowed-string physical model or a filtered saw. Critics scoring category 31 must know this ceiling.
Per-boss rhythmic identity (tempo ↔ attack cadence, without telegraphing exact frames): Morrowfang 3/4 at 132 BPM (0.45 s beat; Chain Pounce wind-up 0.74 s ≈ 1.6 beats), metal rhythm layer added at The Collar Breaks. Avel 4/4 at 108 BPM with authored rests; guard-bell accents; P2 adds two-handed low hits. Behemoth 6/8 at 72 BPM, hoof pulse, bells; P2 buried-bell layer. Orra/Pell two interlocking 5/4 patterns that hand off (the token motif is in the music too, but the gameplay cue is the SFX); survivor phase drops one pattern. Veyr 7/8 at 120 BPM glass arpeggios + formant pad; P2 loses the pad, gains sharp percussion (spec §20.8). Odran P1 4/4 96 BPM procession (one layer per recovered fragment already in the hub); P2 adds chain percussion and the incomplete bell; **P3: pulse + two-string motif at 60 BPM, sparse** (spec §21.9). Title/Cloister: one drone + one bell partial per boss defeated (six layers). Death: 4 s cadence; Victory: full bell chord; Pilgrimage/Pilgrim optional.
Implementation: stems loop at bar boundaries (loop points written in the WAV `smpl`-free way: exact bar-length files, tails baked into the next loop start), layers transition at bar/beat boundaries via a beat clock; death/retry never restart with a pop (§6.2).

---

## 7. UI hierarchy

### 7.1 Screens (spec §23) and controller focus order
- **Title**: live Cloister view; title treatment; menu column (focus order) Continue → New Vessel → Boss Practice (when unlocked) → Settings → Controls → Credits → Quit; version text bottom-right 18 px; New Vessel confirmation offers "Keep records and settings" (default focus) / "Reset records" / "Cancel".
- **HUD**: top-left health 420×14 px (@1080), stamina 380×9 beneath, three phial pips 28 px; bottom-centre weapon icon 48 px shown as name+icon on boss entry for 2 s then compact icon, Toll ring Ø 72 px with notches at 25/50/75/100, Art glyph 40 px when full, guard-break indicator 32 px only when relevant; boss bar top-centre 900×16 with 3 px phase notches, Break bar 600×6 beneath when revealed, boss name 34 px above; duo = two 700×12 bars stacked with a 4 px target frame + glyph on the locked one; context glyph line bottom-right (Interact / Change Weapon / Begin Attempt / Practice Phase). The bottom cluster stays within the lower 12 % of the frame so it never covers the player (45 % from the bottom).
- **Death**: "THE BELL DOES NOT ANSWER" 72 px display face; phase reached, cause, damage dealt, new record; focus order **Retry (default)** → Practice Phase → Change Weapon → Return to Cloister → Settings.
- **Victory**: relic render, time, damage taken, phials, Breaks, perfect guards, weapon, new-best markers; focus Return to Cloister (default) → Replay → Next Warden; dismissible < 10 s; auto-advances nothing.
- **Pause**: Resume (default) → Move List → Controls → Settings → Restart Attempt → Return to Cloister → Quit to Title → Quit to Desktop; confirmations only when progress is lost.
- **Settings** categories exactly §23.8 (Display, Camera, Controls, Audio, Accessibility) as tabs (LB/RB); Apply/Revert for display mode with a 10 s revert timer.
- **Accessibility toggles** §23.9: Rehearsal, reduced flash, reduced motion, high-contrast player outline, high-contrast hostile floor cues, projectile edge enhancement, subtitles + size S/M/L (24/32/40 px, A6), UI scale 0.8–1.5, screen-edge boss indicator, perfect-guard trainer (Practice only), camera shake 0, hold/toggle, three CVD colour presets (remap the accent families; cue grammar unchanged).
- **Move list**: per weapon a table (input glyph, name, damage/Break category as 1–4 bell icons, stamina, timing note, Art description) with a 3 s animation preview rendered live in the hub reliquary stage (spec §23.4 "where practical").
- **Tutorial cards**: ten single cards (§23.3), 420×140 px bottom-left above the HUD, one line + one glyph + one illustration from the Blender previews; never during an incoming attack (the A4 `TelegraphCue` stream gates display).
- **Glyph switching ≤ 250 ms** (spec §12.1): three TMP sprite assets preloaded; a device change swaps the sprite-asset reference on every glyph field in one pass (no reload); A6 §4.1 owns detection.

### 7.2 Layout rules and safe areas
Canvas Scaler `Scale With Screen Size`, `Reference Resolution` 1920×1080, `Screen Match Mode` = `Match Width Or Height`, `Match` 0.5 `[doc]`; user UI scale 0.8–1.5 multiplies the canvas scale (A6). Safe area 5 % (96 px @1080). Ultrawide 3440×1440: all HUD anchors to a centred 16:9 content rect (2560×1440); the extra width shows arena only. 720p: canvas scale 0.667 → minimum text 18 px @1080 = 12 px effective (A6 P36 threshold). 1440p: scale 1.333.

### 7.3 Type hierarchy — two OFL candidates per role `[doc: OFL.txt files fetched 2026-09-05]`
- **Display / ceremonial** (title, "THE BELL DOES NOT ANSWER", boss names, inscriptions): **Alegreya SC** — OFL 1.1, "Copyright 2011 The Alegreya Project Authors (https://github.com/huertatipografica/Alegreya)", no Reserved Font Name; license file https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/OFL.txt. Alternate: **Cormorant** (SC/Garamond) — OFL 1.1, "Copyright 2015 the Cormorant Project Authors (github.com/CatharsisFonts/Cormorant)", no RFN; https://raw.githubusercontent.com/CatharsisFonts/Cormorant/master/OFL.txt. Steer away from Optimus Princeps / Cinzel-style inscriptional capitals (Souls-coded).
- **UI body** (menus, HUD labels, captions, move list): **Inter** — OFL 1.1, "Copyright (c) 2016 The Inter Project Authors (https://github.com/rsms/inter)", no RFN; https://raw.githubusercontent.com/rsms/inter/master/LICENSE.txt. Alternate: **Source Sans 3** — OFL 1.1, Adobe, Reserved Font Name "Source" (fine when unmodified; a modified build must be renamed); https://raw.githubusercontent.com/adobe-fonts/source-sans/release/LICENSE.md.
- OFL clause relied on (identical in all four files): "Original or Modified Versions of the Font Software may be bundled, redistributed and/or sold with any software, provided that each copy contains the above copyright notice and this license." → embedding in the game binary and TMP SDF atlases is permitted; the OFL text and copyright line ship in Credits and `Third Party Notices.md` (LICENSING.md §9). Record in `ASSET_MANIFEST.md` as `font.ui.display` / `font.ui.body` with `origin: marketplace`, `spdx: OFL-1.1`, embedding rights stated in `origin_detail` (LICENSING.md §4 "Fonts need embedding rights").
- Sizes @1080 (scale with canvas): title 96, death/victory headline 72, boss name 34, screen headers 30, menu items 28, body 24, small/labels 18 (floor), captions 24/32/40. TMP Font Asset Creator: `SDFAA`, atlas 4096² for the display face (`Custom Range` incl. Latin-1), 2048² body, padding 9 `[doc: creator options]`.

---

## 8. Quality fallbacks (acceptable vs not)

| Risky class | Acceptable fallback that still meets the spec | NOT acceptable |
|---|---|---|
| Quadruped animation (Morrowfang, Behemoth) | authored gait tables with IK plants and spine coupling; fewer gaits (walk + one run) if convincing; Break/hurt as full-body keyed poses | capsule or primitive bosses; rigidly rotating a whole model (spec §25.6); sliding feet; particles or dust hiding a bad gait |
| Glass shader (Veyr) | URP Lit `Transparent` shell (alpha 0.35, smoothness 0.9) over an **opaque inner body mesh** with a dark material; violet as a Fresnel emission in a small Shader Graph variant; cracks as opaque dark decals | default/pink material; opaque frosted "glass" without the inner silhouette (kills the Mirror Choir tell); full-screen refraction |
| Chain (Morrowfang, Odran) | baked bone-chain keys per clip (deterministic); straight-line rope mesh between sockets for Returning Toll/Bell Drag when the weight is data-driven | runtime PhysX chain affecting gameplay; a chain that clips through the floor on the sheet; chain omitted |
| Cloth (mantle, sash, veil, vestment) | skinned strips on 2–4 bones with baked lag; runtime spring polish optional; ≤ 8 quads wide | Unity Cloth component; stiff single-bone slabs; flickering cloth intersecting the body |
| Baked textures | vertex-colour bands + ramp shading (first pass) shipped if bakes fail — still hand-painted-looking | default URP Lit grey; photo textures; tiling noise |
| Outline | full-screen edge pass only (no player hull) with the accessibility outline as a brighter rim light on the `Player` layer | no outline on dark floors; inverted hull that splits on hard edges |
| Music | synthesized stems, fewer layers (2 per boss) | imitation melodies; soundfont with undocumented license; silence in a boss fight |

---

## 9. Acceptance criteria per asset → critic categories (§28.1: 7–12, 25–31)

| # | Category | Contact-sheet check (Blender previews) | Live-capture check (`cam-gameplay` + `cam-side`, A6 §2.5) |
|---|---|---|---|
| 7 | Weapon silhouette | blade/head/hook reads as a shape ≥ 0.09 m wide in `gameplay` column; separated from the torso ≥ 0.15 m in every contact pose | at 1080p mid camera the weapon is identifiable from the trail alone within 2 frames of `AttackStarted` |
| 8 | Weapon identity | three idle poses distinguishable in greyscale thumbnails at 128 px; grips correct (two-hand Maul, long Glaive leverage) | clear-time and hit-rate analytics differ by weapon; no shared attack clip (A3 §9) |
| 9 | Animation anticipation | every attack's anticipation frame differs from every other attack of that character in the leading limb or head height (checked pairwise on the strip) | wind-up visible for the spec duration; branch cues (sash, collar clicks) visible before tell end |
| 10 | Hand/foot contact | plants within 0.02 m in plant windows; hands within 0.02 m of `wpn_root`/`wpn_mid` | no sliding on the `side` camera during locomotion and attacks; feet visible under all effects |
| 11 | Visible hit accuracy | baked `HitShapeTrack` capsules drawn on the sheet coincide with the mesh within 0.05 m | A6 analyzer visible-contact rule passes; trail matches the sweep |
| 12 | Impact weight | contact pose holds ≥ 2 frames, overshoot present, recovery pose distinct | hit-stop/impulse within §24.8 budget; Maul contact audibly and visibly heavier than Vigil |
| 25 | Arena composition | floor-family Y within §1.2 bands; rings at 2 m; no collision inside the floor | all `C0..C5` captures show entrance→north axis, no occlusion > 0.25 s (spec §11.3) |
| 26 | Player visual quality | two-tone read holds against all six floor swatches in the sheet; mask/mantle no clipping in guard and stress poses | outline + rim keep ≥ 3:1 separation in every arena (measured from frames) |
| 27 | Boss visual quality | mandatory features from §2 present and ≥ 0.12 m; no symmetric procedural look; accent on top surfaces | boss accent ≥ 3:1 vs floor; emission only where §1.3 allows |
| 28 | Materials / lighting | no default material; smoothness bands per family; `_maos` present | bloom never hides contact; contact shadows under every character; rim only on characters |
| 29 | VFX restraint | — | ≤ 3 emitters per arena; no full-screen flash; reduced-flash pair timing identical (A6 P31) |
| 30 | Audio information | — | every tell has an audible cue before active; undeflectable pulse present on every `BrokenRing`; captions identify offscreen cues |
| 31 | Music identity | — | each boss suite identifiable blind from 10 s; phase layer changes on bar boundaries; no pop on death/retry |

Each asset row in `ASSET_MANIFEST.md` moves to `reviewed` only with both a sheet and a live capture id; `accepted` requires the categories above ≥ 8.0 (final gate ≥ 8.8 average, §28.2).

---

## 10. Risks and shared-contract requests

| ID | Class | Risk | Mitigation |
|---|---|---|---|
| R-A5-01 | **P1** | Procedural bosses read generic ("generic procedural form without art direction" is a spec reject) | §2 proportion sheets are data the scripts must hit; lattice asymmetry; critic loop §5.7 with pairwise-anticipation checks; the Golden Boss (Morrowfang) gets three full iterations before any other boss is built (spec §16.10) |
| R-A5-02 | **P1** | Quadruped gait/pounce quality (shoulder blades, spine compression, chain inertia) | gait tables + IK plants + baked chain; fallback §8; capture from `side` mandatory |
| R-A5-03 | P2 | Veyr glass: transparent shell vs opaque inner body sorting, and Mirror Choir tell depending on it | inner body opaque, shell `Transparent` with `Render Face Front`, cracks as decals; accessibility outline on the inner body only |
| R-A5-04 | P2 | Chain/mantle secondary motion looks stiff or clips | baked lag pass per clip; validator intersection test; runtime spring optional |
| R-A5-05 | P2 | Value separation fails on the pale Measured Hall floor or the mixed Litany glass | §1.2 bands are numeric gates in the arena validator; Litany panels capped at Y 0.16 |
| R-A5-06 | P2 | Inverted-hull player outline needs smooth normals; FBX carries no custom attributes; UV2 encoding unverified in Unity | fallback: stencil-masked second full-screen pass or rim-light-only accessibility mode (§1.6) |
| R-A5-07 | P2 | Full-screen outline needs the DepthNormals prepass (`Requirements: Normal`) — GPU cost at 1440p | measure in the §27.1 capture; degrade to depth-only edges at Low outline quality |
| R-A5-08 | P3 | Cycles bake speed/quality at 2048² on CPU; GPU device unverified | 4–16 samples; bake only `_bc/_n/_maos`; try `scene.cycles.device='GPU'` once and record |
| R-A5-09 | P3 | No `scipy` on the default Python; numpy only | `uv` venv for `Tools/Audio` pinned in `pyproject`; or numpy biquads |
| R-A5-10 | P3 | Music ceiling (no orchestral realism) misread by critics as low quality | state the ceiling in the critic brief (§6.4); design the suites to the strengths (bells, drones, pulses) |
| R-A5-11 | P3 | Fonts: Reserved Font Name on Source Sans 3 if a modified build is ever made | ship unmodified; primary picks (Alegreya SC, Inter) have no RFN |
| R-A5-12 | P3 | Blender 5.2 API drift from copied 4.x snippets (`Action.fcurves`, GN modifier props) | §5.1 rules; `validate_scene.py` asserts Blender 5.2.0 |

Shared-contract requests: see the seven numbered items at the top of this file (sockets, Glaive `wpn_hook`, clip naming tokens, marker/sidecar convention, material→`SurfaceFamily` naming, Rendering Layers, presentation events). None contradicts A3 (`wpn_base/wpn_mid/wpn_tip`, authored curves, Animator presentation-only, shared-vs-specific clip rule) or A4 (cue shapes, `BrokenRing` + `undeflectable_pulse`, projectile visual profile, head-proxy camera target); item 2 extends A3's Glaive chain rather than replacing it.

---

## 11. Citations (all accessed 2026-09-05)
Unity 6000.3 / URP 17.3:
1. Full Screen Pass Renderer Feature — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/renderer-features/renderer-feature-full-screen-pass.html — properties `Name`, `Injection Point` {"Before Rendering Transparents", "Before Rendering Post Processing", "After Rendering Post Processing"}, `Requirements` {None, Everything, Depth, Normal, Color, Motion}, `Fetch Color Buffer` (`_BlitTexture`), `Bind Depth-Stencil`, `Pass Material` ("SRP Blit Shader" / "ShaderGraph Fullscreen", material type "URP Fullscreen"), `Pass`.
2. URP Lit shader — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/lit-shader.html — `Workflow Mode` Metallic/Specular, `Surface Type`, `Render Face` Front/Back/Both, `Metallic Map` 0–1, `Smoothness` 0–1 with `Source` Metallic Alpha/Albedo Alpha, `Normal Map` intensity 0–1, `Occlusion Map`, `Emission`/`Emission Map`.
3. Custom full-screen post-processing with Shader Graph — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/post-processing/post-processing-custom-effect-low-code.html — "Fullscreen Shader Graph", `URP Sample Buffer` node `Source Buffer` = "Blit Source", feature `Injection Point` "After Rendering Post Processing", `Requirements` "Color".
4. Render Objects Renderer Feature — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/renderer-features/renderer-feature-render-objects.html — `Event`, Filters `Queue`/`Layer Mask`/`Pass Names` (LightMode), Overrides Material/Depth/Stencil/Camera; no Rendering Layer filter documented.
5. Rendering Layers — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/features/rendering-layers.html and …/rendering-layers-introduction.html — masks apply to "Lights, Decal Projectors, shadows, or custom render passes"; performance steps at 9, 17, 25 layers.
6. Decal Renderer Feature — https://docs.unity3d.com/6000.3/Documentation/Manual/urp/renderer-feature-decal.html — decals "interact with the scene's lighting and wrap around Meshes", GPU instancing, "does not work on transparent surfaces". Property-level page not retrieved (package URL redirected here).
7. `AudioMixerSnapshot.TransitionTo(float timeToReach)` — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Audio.AudioMixerSnapshot.TransitionTo.html; `AudioMixer.TransitionToSnapshots(AudioMixerSnapshot[] snapshots, float[] weights, float timeToReach)` — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Audio.AudioMixer.TransitionToSnapshots.html; Audio Mixer overview (groups, snapshots, send/return) — https://docs.unity3d.com/6000.3/Documentation/Manual/AudioMixer.html.
8. TextMesh Pro Font Asset Creator — https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/TextMeshPro/FontAssetsCreator.html — `Sampling Point Size`, `Padding`, `Atlas Resolution`, character sets, render modes `SDF`, `SDFAA`, `SDFAA_HINTED`, `SDF8/16/32`.
9. Canvas Scaler — https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-CanvasScaler.html — `UI Scale Mode` {"Constant Pixel Size", "Scale With Screen Size", "Constant Physical Size"}, `Reference Resolution`, `Screen Match Mode` {"Match Width or Height", "Expand", "Shrink"}, `Match`.
10. Not retrieved (404): Shader Graph `URP Sample Buffer` node (@17.0, @17.3), `Fullscreen Master Stack` (@17.0), `AudioMixerSnapshots.html`, `urp/shader-stripping.html`. Render Graph API facts are taken from A2's `TECHNICAL_SOURCE_LOG.md` #16–18 (accessed by A2 2026-09-04).
Blender 5.2:
11. Skin modifier — https://docs.blender.org/manual/en/latest/modeling/modifiers/generate/skin.html (via context7 `/websites/blender_manual_en`; direct fetch 403) — `Branch Smoothing`, `Smooth Shading`, `Create Armature`, `Mark Root`.
12. Cycles baking — https://docs.blender.org/manual/en/latest/render/cycles/baking.html (context7) — output targets `Image Textures` / `Active Color Attributes`; bake types incl. Combined, Diffuse, Glossy, Emit, Normal, Roughness, AO; contributions Direct/Indirect/Color.
13. Command-line arguments — https://docs.blender.org/manual/en/latest/advanced/command_line/arguments.html (context7) — `-b/--background`, `-E/--engine` (`-E help` lists engines), `-f`, `-a`, `--render-output` before `--render-frame`.
14. Blender 5.2 Python API release notes — https://projects.blender.org/blender/blender-developer-docs/raw/branch/main/docs/release_notes/5.2/python_api.md — `gpu.init()`, GN modifier properties `modifier.properties.inputs.<id>.value`, IDProperties nesting limit 1024, `bpy.data.all_ids`; 5.2 index — …/release_notes/5.2/index.md.
15. Slotted actions (4.4 upgrade notes) and `Action.fcurves` removal — cited by A2 (`TECHNICAL_SOURCE_LOG.md` #40) and re-verified by `[probe]` in this task.
Fonts (OFL 1.1 license files):
16. Inter — https://raw.githubusercontent.com/rsms/inter/master/LICENSE.txt. 17. Alegreya SC — https://raw.githubusercontent.com/google/fonts/main/ofl/alegreyasc/OFL.txt (the upstream repo path `huertatipografica/Alegreya-SC/master/OFL.txt` returned 404). 18. Cormorant — https://raw.githubusercontent.com/CatharsisFonts/Cormorant/master/OFL.txt (and google/fonts `ofl/cormorantsc/OFL.txt`). 19. Source Sans 3 — https://raw.githubusercontent.com/adobe-fonts/source-sans/release/LICENSE.md (Reserved Font Name "Source").
Studio documents: `Q:\PFS-Media\PIPELINE-3D.md` §1–4, `LICENSING.md` §1–4/§6/§9, `CONVENTIONS.md` §1/§3/§4/§7/§8; accepted sibling reports A2/A3/A4/A6 as cited inline.
