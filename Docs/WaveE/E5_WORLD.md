# E5 — the world at eye level: the sky, the distance, the floor, and what the camera can walk into

Published by lane **E5** on 2026-09-20, built against E1's settled pose (`Docs/WaveE/E1_CAMERA_POSE.md`) and closing
the world half of **R-043**. Every number here is measured off the shipped scenes or off E1's stills, not estimated.

---

## 1. The finding that reorders everything else: the black floor was never a lighting problem

E1 observed it and deliberately did not diagnose it ("the near floor is close to black in both rooms — a lighting
balance chosen for a camera 17 m up"). It is not a lighting balance. It is the **outline pass painting its own colour
over the entire grazing floor**, and it is provable four ways:

1. **The colour is exact.** Sampling E1's stills, every black region in both rooms measures **(10, 9, 8)**. That is
   `OutlineRendererFeature.Settings.color = (0.04, 0.035, 0.03)` × 255 = (10.2, 8.9, 7.65), byte for byte, in two
   scenes with different light rigs, different ambient and different floor materials.
2. **The mechanism is in the shader, and it is arithmetic.** `Outline.shader` computed
   `depthEdge = (|d1−d0| + |d3−d2|) / centre` — a screen-space depth gradient normalised by distance, with **no term
   for how the surface is tilted away from the viewer**. Across a locally flat surface that gradient is
   `2·Δφ·cot α`, where α is the angle between the view ray and the surface plane and
   `Δφ = 2 · thickness · FOV / height`. At the shipped 1.4 px / 58° / 1080 that is `Δφ = 1.437e-3 rad`, so
   `2·cot(α)·1.437e-3 ≥ 0.006` fires for **every α below 25.6°**. From a 2.24 m eye that is the whole floor.
3. **It is view-angle dependent, which diffuse lighting is not.** `courtyard_06_east_wall_lookdown.png` photographs
   the *same floor* under the *same lights* at pitch 56° and measures **(80–114)** — a correctly lit dark floor at the
   Combat Lab's own measured albedo→lit ratio of ~0.3. The same floor at pitch 7° measures (10, 9, 8).
4. **The lit band at the horizon is the fade, and it lands where the arithmetic puts it.**
   `fade = 1 − saturate((centre − 15.6) / 10.4)`, so past 15.6 m the outline ramps off and the floor reappears. In
   `courtyard_01` that band is exactly where the sampled rows change.

The key light was never the problem: its direction is `(−0.294, −0.719, −0.629)`, so a floor normal takes
**N·L = 0.72** — the floor is the *best-lit* surface in the room.

**The fix is one multiply.** `depthEdge · dot(normal, viewDir)` removes the slope and leaves only real
discontinuities. For a plane, `|Δd|/d · sin α ≈ 2Δφ` at every α, so a flat surface can never self-edge at any view
angle: the product measures **0.00287** against a 0.006 threshold, a uniform 2.1× margin from 4° to 90°. A genuine
silhouette — where the depth jump comes from a *different* surface, not from this one's slope — stays one to three
orders of magnitude over the threshold and draws exactly as before.

### The lighting defect that is real, and separate

Morrowfang authored **one directional light** and never touched `RenderSettings` at all. It shipped on
`AmbientMode.Skybox` with `m_Sun: {fileID: 0}` and an `m_LightingDataAsset` pointing at the built-in default — its
ambient term was an un-authored probe of Unity's stock noon skybox, the only lighting input in the game that nothing
in this repository chose. The Hub and the Combat Lab each author three lights and an explicit flat ambient.

Under a 52° camera that survived because what you saw was the **floor** (N·L 0.72). At a 2.24 m eye you see
**vertical faces**, and the ones facing back toward the camera take **N·L = 0** from a single key. Every south-facing
surface in the Courtyard was lit by ambient alone.

The Courtyard now carries the D-016 rig: the authored key unchanged at 46° from bearing 25°, a cool fill at **12°**
from the opposite bearing, a cool rim at **10°** across, and flat ambient `(0.272, 0.274, 0.292)`. The two new lights
are deliberately low: a fill high enough to model a wall well also lands on the floor, and D-016 puts floors in a dark
band (Y ≤ 0.16) the floor is already close to. At these elevations they add **0.15** to the floor's 0.83 of key
irradiance (**+18 %**) while adding **0.44** and **0.36** to the south- and west-facing walls that had nothing.

No albedo was touched, and none needed to be. The Courtyard floor's authored base is `#4C4944`, a display value whose
relative luminance is linear **Y 0.074** — the generator's own `// Y ≈ 0.076` comment was right — and once the outline
is not covering it, it photographs at **linear Y 0.076 near / 0.110 mid**, inside D-016's dark band (≤ 0.16). The Hub
and the Combat Lab each went through a black-floor pass of their own and re-authored their floors upward; the
Courtyard never needed one, because its floor was never actually dark. It was covered.

---

## 2. The sky, and what is outside each room

E1 measured that hiding the horizon behind a wall needs **8.8 m** in the Courtyard (it is 1.05 m) and **9.2 m** in the
cloister (it is 3.6 m), and that **at the look-up limit no wall height works at all**. §16.3 authors the Courtyard's
wall low on purpose — "low: it reads as a boundary, never as a wall you fight against" — and breaks 22 % of the ring
deliberately. Raising it would delete an authored read to solve a camera problem and would still fail.

So the answer is a horizon, and it is a decision about the world:

- **The Courtyard of the First Toll stands on a height above a dead bell-city.** Over the broken ring you see the
  city's towers on the horizon — every one of them a bell-house, none of them ringing. That is *why* the wall is low
  and why it is broken: the boundary is an edge and a view, not a cage, and the thing you are fighting is the reason
  the whole place is quiet.
- **The Unrung Cloister is inside that same city** — it is one of those buildings, seen from within. Over its 3.6 m
  wall you see the priory it belongs to: a nearer, taller band of roofline and bell-towers, close enough to read as a
  building you are standing in rather than a skyline you are looking at.

The hub is therefore inside the thing the arena looks out at, and the two rooms become one world.

**The sky** is `Bellwrought/Skybox`: an original three-stop gradient (zenith / horizon / below-horizon) with a wide
directional horizon glow, authored per room by `SkyGenerator`. §11.6's "old brass and sickly amber" is the palette — a
slate zenith burning down through brass to an amber glow **on the key light's own bearing**, so the light in the room
and the light in the sky agree. It draws no sun disc. Nothing is downloaded; nothing is a texture.

**The distance** is real geometry, not a painted band, because the camera now orbits 360°. A ring of unlit silhouette
masses sits at **88 m** (Courtyard: 72 slots, 67 built, 17 of them towers) and **34 m** (cloister: 44, 10 towers), deliberately:

- **collider-free and on `Default`** — *not* `ArenaSolid`, which would put 88 m of fake wall in front of
  `BossPerception.HasLineOfSight` (R-042's gate casts against `ArenaSolid`) and in front of every motor sweep;
- shadow-casting off, so the ring never enters the shadow cascades;
- far outside the camera's reachable envelope (6.5 m from a pivot inside the room) and inside the rig's 200 m far clip;
- beyond the outline's 20 m fade, so it never draws a line and never reads as near geometry;
- laid out by a deterministic hash, so it regenerates identically and is never hand-authored.

Heights are derived, not eyeballed. A mass of top height `Ht` at ring radius `R` subtends `atan((Ht − eye)/R)` above
the horizon:

| | own wall, from the resting pose | band | reads at | frame rows (of 1080) |
|---|---|---|---|---|
| Courtyard (eye 2.24 m, pitch 7.2°, FOV 58) | 1.05 m at 12.5 m → **5.4° BELOW** the horizon, so nothing obstructs | rooflines 4.6–7.2 m | 1.5–3.2° | ~361–390 |
| | | towers 10.5–15.0 m | 5.4–8.3° | ~270–322 |
| cloister (eye 2.49 m, pitch 9.5°, FOV 60) | 3.6 m at 13.45 m → **4.7° ABOVE**; architrave ring runs 10.7–12.8° | rooflines 6.2–7.6 m | 6.2–8.6° | into the 6° slot between them |
| | | towers 8.6–11.0 m | 10.3–14.3° | rising past the architrave |

The Courtyard's horizon sits at row ~406, so the skyline occupies roughly 130 rows immediately under the sky.
**North is left as clear sky** (±13°): the bell arch is the Courtyard's strongest silhouette and it frames the boss, so
nothing is placed behind it.

---

## 3. Camera collision — what was there, what is there now

E1 counted: **Hub 36, Morrowfang 0, CombatLab 0, CaptureStage 0.** Three of four rooms had none, and one of them is
the only real fight in the game, where `collision = true` on every combat profile was a no-op.

| scene | before | after |
|---|---|---|
| Hub | 36 (30 wall + 6 door, each as tall as the thing it stood for) | **48** (30 wall + **12 colonnade** + 6 door, all 7.9 m tall, −0.6 → 7.3 m) |
| Morrowfang | **0** | 29 (a **closed** 28-segment ring at 13.05 m plus one box over the bell arch, −0.6 → 5.8 m) |
| CombatLab | **0** | 28 (closed 24-segment ring at 14.45 m plus four pillars, −0.6 → 5.8 m) |
| CaptureStage | **0** | 28 (same builder) |

Two things were measured for a 19 m arm and do not survive a 4.5 m one:

- **Height.** Every proxy was as tall as the thing it stood for. The hub camera reaches **6.87 m** and the combat
  camera **4.94 m**, so a 3.6 m proxy on a 3.6 m wall is one the camera rides over and out through the geometry.
- **The colonnade.** It was excluded with correct reasoning for a camera that never entered the ring — "its columns
  are 0.68 m across at 12.6 m and the ray crosses one for a fraction of a second". A 4.5 m camera stands **inside**
  the 12.6 m ring whenever the player is near a wall, which is most of the time they are walking to a Warden Door.

The Courtyard's proxy ring is **closed** where the visible wall is broken across 22 % of its ring, and **5.8 m tall**
where the wall is 1.05 m. A gap the player can see through is a gap the camera falls out of — `courtyard_02` is the
camera 2.6 m *outside* the arena, 84 % sky, looking back in through a wall, with the occlusion probe correctly
reading `clear` because there was nothing to hit.

### The spawn intersection

`cloister_01_spawn_rest.png` is a blank grey frame: the camera stands inside `WallBlocker_18`. `CloisterLayout.Spawn`
moves **−8.6 → −7.9**. The arithmetic: the hub camera sits 4.5 m behind at a 9.5° rest pitch, so 4.44 m of that is
horizontal; the wall's inner face is at 13.45 − 0.275 = 13.175 m; the deoccluder spherecasts at 0.25 m. At −8.6 the
camera landed at −13.04, already inside the cast radius. At −7.9 it lands at −12.34: **0.835 m clear of the face,
0.585 m clear of the cast.** The placement keeps its meaning (the Return plinth is at z = −6.6, its reach point at
−5.4) and moving inward can only shorten §14.2's twelve-second reach budget.

---

## 4. The outline, re-derived for a 4 m camera

| | was | is | why |
|---|---|---|---|
| depth test | slope-blind | `depthEdge × dot(normal, viewDir)` | §1 |
| `fadeDistanceMetres` | 26 | **20** | full strength to 12 m covers the player (4.0 m combat / 4.5 m hub) and the boss through its whole fighting band (camera-to-boss 6.5–12.5 m); the ramp keeps a boss repositioning at 17 m visible at 0.29; the far court wall at 25–29 m draws nothing |
| `MinimumFeatureMetres` | 0.12 | **0.063** | §5 |

Two corrections to the brief, stated rather than quietly absorbed:

- **`fadeDistanceMetres = 26` is not what outlined the whole scene, and lowering it would not have fixed it.** The
  slope-blind depth test did that, at every distance inside the fade. 26 m was however sized for a 17 m camera and is
  re-derived above.
- **The width formula `clamp(2.0 × 17 / linearDepth, 1.5, 3.0)` does not exist in the code.** It is in D-016's text;
  the shipped shader has always used a fixed `thicknessPixels = 1.4`. So the retired 17 m survives in the *decision
  record*, not in the pass. D-016's prose needs the correction; nothing in the renderer does.

A third, structural: the outline feature is a **sub-asset of `PC_Renderer.asset`**, and `OutlineFeatureGenerator` kept
the existing instance so its GUID survived — which also meant the field initialisers never ran again and a number
changed in code never reached the asset. `fadeDistanceMetres` sat at 26 on disk regardless. The generator now calls
`Settings.ApplyAuthoredDefaults()` on every run, which is what D-017 already says about this asset ("written THROUGH
this generator, never hand-edited").

---

## 5. D-016's detail floor — proposed, with the measurement

E1's measurement, which this lane confirms rather than re-derives: vertical world extent across a 1080-line frame at
the player's own distance is `2 × 17 × tan(14°) = 8.48 m → 127 px/m` before and `2 × 4 × tan(29°) = 4.44 m → 244 px/m`
after. That is **1.9×**, not the 3× the wave spec estimated.

- `MinimumFeatureMetres` **0.12 → 0.063 m**
- "no texture detail below 0.04 m" → **0.021 m**

**D-016's VALUE rules are viewing-angle independent and survive untouched.** Only the detail floor moves, and moving
it *adds permission and removes no requirement*: nothing in the shipped art is below the old floor, so no art is
re-authored and none needs to be. `MinimumFeatureMetres` is changed in code (it is documentation-in-code; nothing
reads it) and `MinimumTextureDetailMetres` is added beside it so both numbers live in one place. **D-016 itself needs
a root edit**; this lane proposes the numbers and does not edit the decision record.

---

## 6. Floor inlays — the language survives, but it changes meaning

Both rooms use floor rings as a distance reference. They are not the same thing:

- **The cloister's are `LineRenderer` strips**, which are camera-facing by construction and read at any angle. At
  0.035–0.05 m world width they are 12 px at 4.5 m and ~3 px at 15 m. They are visible in `cloister_03` and need no
  change.
- **The Courtyard's are 0.16 m × 0.02 m boxes** at 3 / 6 / 9 m. Under the retired 52° camera a ring was a *drawn
  circle* on a floor seen from above. At a 2.24 m eye it is a **horizon line on the ground, read against the boss's
  feet**, and its projected height collapses: a 0.16 m strip at the 9 m ring, 13 m from the camera, subtends
  `0.16 · sin(9.8°) / 13 = 2.1e-3 rad` = **2.2 px** at 1080p, and **7.4 px** at the 3 m ring.

A 2 px line spanning the frame is legible — a floor marking at eye level looks exactly like that — but the read is now
carried entirely by **contrast** rather than by width. The 0.02 m height does nothing any more (it is below the
projection floor) and the inlay-to-stone value step is the whole language. On the authored albedos that step is
**Y 0.444 vs 0.287 = 1.55:1**, which clears the ≥ 1.5:1 the hub's own inlay rule asks for.

Nothing was re-authored. The reason the rings were absent from E1's stills is the outline pass overwriting the floor,
and what they *measure* at — with the inlay 60 % metallic and therefore mostly specular at grazing incidence — is a
photograph's job, recorded in §8.

---

## 7. `StationPlaque` — both halves of its premise are retired

**The lean.** −55° came with its own justification: "a face normal 55° above horizontal under a 52° camera pitch reads
at dot 0.999". At 55° the stone is nearly horizontal and faces the sky; in `cloister_03` the plaques read as blank
white tables. The new number is the angle the sight line actually arrives at, measured at all three plaque geometries:
camera eye 2.49 m, face centre at `MountHeight` 0.62 m (a 1.87 m drop), horizontal distance = the 4.44 m camera arm
plus the plaque's own offset from the reach point. **Inner station 4.98 m → 20.6°. Warden Door 5.25 m → 19.6°. The
Silent Bell 4.99 m → 20.6°.** One authored value serves: **−20°**, which is also what a real lectern leans at.

**The billboard.** Wave D made every plaque yaw to the camera because the camera sat at one fixed azimuth and the near
arc went edge-on (0.15 m title, 14.6 px on the far arc down to 1.9 px at the Return Plinth). Under a free 360° orbit
that becomes a different artefact: a fast orbit drags all sixteen slabs with it and the cloister looks like it is
watching you. Two changes:

- the authored yaw returns to the placement's own inward facing (`PropYaw`), which is where the player stands;
- **only the focused stone turns.** At 4.5 m the player stands in front of the stone they are reading and the camera is
  behind the player, so `PropYaw` is face-on by construction whenever it matters; the other fifteen are 6–25 m away
  and are scenery, whose job is to read as carved stone rather than as legible text.

---

## 8. `MorrowfangArenaSceneGenerator.CameraZoomMin/Max` — deleted, not re-tuned

E1's recommendation, which this lane agrees with and acted on. 15.5 / 18.5 m is outside the new 2–8 m envelope, so
`IsWithinSpec` rejected it and the generator warned on every regenerate — but re-tuning it inside 2–8 m would have
preserved a mechanism with nothing left to configure: every combat mode has `allowZoom = false` (O-D1 settled that a
fight has no dolly). The whole per-boss band and the code that applied it are gone. The stale scene override
(`profiles.Array.data[4].zoomMax = 18.5` on HardLockCombat) is removed by regenerating the scene, which is why this is
a code deletion plus a regenerate rather than a scene edit. The prefab-safety check survives: `BuildCamera` still
proves `Prefabs/Camera/CameraRig.prefab` did not move while the arena was authored.

---

## 9. A colour-space note, because it is what made the diagnosis possible and it is easy to get backwards

The project is in **Linear** colour space (`m_ActiveColorSpace: 1`), and every authored `Color` in it is nevertheless
a **display value**. A ShaderLab property declared `Color` carries an is-colour flag, so Unity gamma-to-linear
converts whatever `Material.SetColor` hands it before upload, and the sRGB frame buffer converts back on store. The
round trip is exact, and that is precisely why `OutlineRendererFeature`'s authored `(0.04, 0.035, 0.03)` photographs
at byte `(10, 9, 8)` — the fingerprint that identified the black floor.

So: a byte in these stills divided by 255 is the authored value, and `linear Y` figures in this document are that
byte put back through the sRGB inverse. `HubPalette`'s "authored albedos (linear relative luminance Y)" and
`MorrowfangArenaSceneGenerator`'s `// Y ≈ 0.076` are both consistent with this reading and were right all along.

---

## 10. Evidence

**Before**: `Q:/PFS-Media/artifacts/BELLW/wave-e/e1-orbit-camera/` (E1's 14 stills)
**After**: `Q:/PFS-Media/artifacts/BELLW/wave-e/e5-world/` — the same 14 shots, same tool, same poses, plus
`hub-preview/` for the arrival and plaque poses E1's tool cannot take.

### The floor

Percentage of sampled pixels sitting exactly on the outline colour (10, 9, 8) ±1, and the mean luma of the lower half
of the frame:

| shot | outline colour, before → after | lower-half mean luma, before → after |
|---|---|---|
| `courtyard_04_midcourt_lock` | **47.7 % → 1.3 %** | 14.0 → 83.3 |
| `courtyard_01_entrance_rest` | **37.0 % → 1.5 %** | 21.7 → 82.9 |
| `cloister_03_centre_rest` | **34.7 % → 2.6 %** | 45.6 → 98.6 |
| `courtyard_05_north_wall_outward` | 22.2 % → 1.2 % | 44.5 → 59.3 |
| `courtyard_06_east_wall_lookdown` *(control)* | 4.1 % → 0.6 % | **79.5 → 78.7** |

**The control is the load-bearing row.** `courtyard_06` is the one shot whose floor was already correct, because it
looks down at 56° and the slope bug never fired there. Its floor moved by **−4 %** (patch measurement: linear
Y 0.0827 → 0.0792 near, 0.0728 → 0.0734 far). If the floor had been fixed by raising ambient, that shot would have
got brighter with all the others. It did not, so the lift everywhere else is the outline being removed.

### D-016's value bands, measured on the after-stills

| | linear Y | band |
|---|---|---|
| Courtyard floor, near / mid | 0.076 / 0.110 | dark (≤ 0.16) ✔ |
| cloister floor | 0.129 | dark (≤ 0.16) ✔ |
| cloister plinth top | 0.169 | — |
| cloister wall | 0.201 | — |

The cloister's floor-to-plinth step is **1.3:1**, which is thin — it is what the authored albedos 0.30 and 0.40 give,
and with the outline now working correctly the outline is what separates a plinth from the floor. Flagged, not
changed: it is an albedo decision, not a camera one.

### Camera collision, measured by E1's own instrument

The evidence tool reports a 0.25 m spherecast from the solved pose toward the player against the `CameraCollision`
layer. The three shots where E1 found the camera outside the Courtyard:

| shot | occluder before | occluder after |
|---|---|---|
| `courtyard_01_entrance_rest` | `clear` | **`CameraWall_14` at 0.30 m** |
| `courtyard_02_entrance_lookup` | `clear` | **`CameraWall_14` at 0.12 m** |
| `courtyard_07_entrance_lock` | `clear` | **`CameraWall_14` at 0.60 m** |

`clear` was correct before — there was nothing on the layer to hit. Now the runtime deoccluder has something to act
on in the only real fight in the game.

---

## 11. What this lane did NOT verify

- **Whether any of it feels right.** Nothing here was played. The sky's key, the bell-city's shape language and
  whether the cloister now reads as dusk or as night are Joel's calls at the keyboard, and D-024 already says the wave
  is not done until he has said so.
- **The runtime deoccluder.** `OrbitCameraEvidence` is an edit-mode tool; `CinemachineBrain` and
  `CinemachineDeoccluder` do not run in it. The proxies are proven to EXIST and to be HIT by the spherecast the
  deoccluder acts on. Whether the resulting pull-in feels good — particularly backed against the Courtyard's
  1.05 m wall, where the proxy is 5.8 m tall and will hold the camera at roughly 2 m behind the player — is a
  play-test question.
- **`cloister_01_spawn_rest.png` is unchanged**, and that is a limitation of the instrument rather than of the fix.
  `OrbitCameraEvidence` takes its cloister spawn shot at a hard-coded `(0, 0, −9.6)` instead of at
  `CloisterLayout.Spawn`, so it still photographs a pose 1.7 m further out than the game spawns at. The arithmetic
  for the real spawn is in §3 and the corrected arrival is photographed by `hub-preview/hub_arrival_rest.png`, but
  it is not photographed by E1's tool. **Requested of E1: read the constant.**
- **The inscriptions are blank in every still, before and after.** TMP does not rebuild its mesh in an edit-mode
  render unless something calls `ForceMeshUpdate`, and `OrbitCameraEvidence` does not bind the stations.
  `HubPreviewCapture` does (`BindStationsForPreview`), which is why the plaque shot is taken there.
- **No test suite was run against these changes**, because another lane held the editor with compile errors for most
  of this lane's window. `compile_offline.ps1` passes all 52 assemblies and all five scene generators regenerate
  clean; the EditMode Hub suite in particular (`CloisterLayoutTests`, `CloisterWalkTests`, `HubSceneAssetTests`) is
  the one that should be re-run against the moved spawn, and it measures *relationally* rather than against the
  literal −8.6, so it is expected to pass.
- **Nothing was re-measured in the Combat Lab or the Capture Stage.** They got camera proxies and they will get a
  lighter floor from the outline fix, which means **every contact capture is now taken through a different frame** —
  already required by the wave spec ("every contact capture re-run"), and this lane did not run them.
- **Performance.** 67 + 44 unlit, shadow-free, collider-free backdrop masses and 105 new trigger-free box colliders
  were added across four scenes. Nothing was profiled.
