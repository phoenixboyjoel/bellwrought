# E1 — the settled camera pose (D-024a). Lanes E2, E4 and E5 build against this.

Published by lane E1 on 2026-09-20 so lane **E5 can start** (it is blocked on these numbers) and lanes **E2** and **E4**
can agree their surfaces. Every number here is enforced by `CameraModeProfile.IsWithinSpec` and pinned by
`CameraOrbitFramingTests.TheShippedPoseIsTheOneThatWasPublished` — if one of them moves, that test fails and this file
is wrong, which is the point of pinning them.

**Pitch convention everywhere in `Bellwrought.Camera`: positive pitch looks DOWN** (Unity's Euler x). "Pitch band
−20…+58" means 20° of look-up and 58° of look-down.

> ## AMENDED 2026-09-21 by Wave G lane G1 — read this before trusting a number below
>
> Joel played the Wave F build and said the camera still felt off. `Docs/WaveG/THE_DANCE_SPEC.md` §4 ranks eight
> measured defects; `Docs/WaveG/G1_CAMERA.md` is the lane report. **Five rows of the table below moved, and every one
> of them was moved deliberately with the measurement next to it.** The table is amended in place so this file stays
> the one place the pose lives.
>
> **What did NOT move: every number `CameraOrbitFramingTests.TheShippedPoseIsTheOneThatWasPublished` pins.** The
> FreeCombat and Hub columns are untouched — 4.00 m, 1.55 m, FOV 58, rest pitch +10, band −20…+58, ground clearance
> 0.40, derived heights 2.24 / 0.40 / 4.94 m, hub 4.50 / 6.50 / FOV 60 / 6.87 m. That test is not edited and does not
> drift. Section 2's "closest the deoccluder may pull it to the pivot" is the one derived number outside that test that
> changed, and it is called out below.
>
> | row | was | is | why |
> |---|---|---|---|
> | HardLock resting pitch | +10° | **+16°** | the vertical half of the locked composition. Raising the camera by pitch climbs the orbit sphere *and* tilts down, so the near player drops in frame while the far target does not and the feet stay in shot. A vertical *translation* buys less separation and pushes the feet to 96.9% of frame height. |
> | HardLock shoulder | did not exist | **1.3 m, player to the RIGHT** | there was no lateral term anywhere in the rig, so camera, player and target were collinear in plan and **both actors projected to x = 0, always**. Applied as a pure translation with the look direction untouched, so the planar yaw — and therefore the movement stick — is bit-identical. Right, because D-025 put the bottom HUD cluster bottom-**left**. |
> | HardLock aim cap | did not exist | **2.5 m ahead of the player** | `lockMidBias` 0.55 of the way to a 14 m target is 7 m ahead, which pitches the frame onto the empty floor between the actors. The cap takes the pinned "player's feet 60 rows into the bottom HUD band" to **34 rows** and lifts the target into the upper half of the frame at range. |
> | Auto-recentre, FreeCombat / SoftLock | "yes, after 1.2 s idle" | **pitch yes; yaw only toward a lock bearing, never toward the player's facing** | defect 1, and it was a closed positive-feedback loop, not a tuning value. The unlocked facing IS the camera's yaw plus the stick angle, so "ease toward the facing" ran at 150 °/s forever on a strafe and soft lock's blended home rested 83.6° off the boss — outside the frame. Unlocked with no target the camera now holds exactly where it was put (DS3's behaviour); the recentre **button** still works and latches its home so it terminates. |
> | Closest the deoccluder may pull it to the pivot (§2) | 0.70 m | **1.60 m**, and the protected point is the **player's pivot**, not the aim point | at 0.70 m the visible world height at the player is 0.78 m — a shot of a torso. And because the protected point was the aim point (55% of the way to the boss), the clamp let the camera pass *through* the player and settle 1.53 m past their head. |
>
> One more thing in this file is now wrong and is corrected rather than left standing: §5's closing note that under a
> hard lock "the player's feet sit up to **60 rows** into the 144-row bottom HUD reservation" is superseded. It is
> **34.2 rows**, re-pinned in the same test, and D-025 has since moved that cluster to bottom-left while G1 has moved
> the player to the right of frame.

---

## 1. The pose

*(HardLock rows marked ⟳ were amended by Wave G — see the block above.)*

| | FreeCombat / SoftLock | HardLock | Hub (cloister) |
|---|---|---|---|
| Orbit radius (camera → pivot) | **4.00 m** | **4.30 m** | **4.50 m**, player dolly **3.00–6.50 m** |
| Pivot height above the player's feet | **1.55 m** | 1.55 m | 1.55 m |
| Aim point above the pivot | 0.20 m | 0.25 m | 0.20 m |
| Lock aim, along the pivot→target line | — | 0.55 of the way, ⟳ **capped at 2.5 m ahead**, built on the camera's own yaw so it is always in the camera/pivot plane | — |
| Shoulder (camera translated sideways; player pushed the other way in frame) | 0 | ⟳ **1.3 m, player to the RIGHT** | 0 |
| Vertical FOV | **58°** | 58° | **60°** |
| Resting pitch | **+10°** | ⟳ **+16°** (was +10; the lock aim alone could not separate the two actors vertically) | +12° |
| Pitch clamp | **−20° … +58°** | −20° … +58° | −15° … +55° |
| Ground clearance | 0.40 m | 0.40 m | 0.40 m |
| Player-driven? | yes | **yaw no** (it is the lock bearing; the stick is the target switch), **pitch yes** | yes |
| Auto-recentre? | ⟳ **pitch yes after 1.2 s idle; yaw only toward a lock/soft-lock bearing** | yes, 0.3 s (yaw is the bearing anyway) | **no** (O-D1: a dolly that undid itself would be useless) |
| Max lock turn rate | — | ⟳ **540 °/s** (a 180° acquisition used to cut at 1400 °/s and drag the movement stick with it) | — |
| Collision | yes | yes | yes |

The cinematic modes (ArenaIntro 5.5 m, BossTransition 5.5 m, StaggerFocus 3.4 m, Death 3.2 m, Victory 5.0 m) are not
player-driven and all sit inside the same envelope.

### Derived heights — this is what E5 sizes geometry against

| | value |
|---|---|
| Camera height at rest (combat) | **2.24 m** above the player's foot plane |
| Camera height at the look-up limit | **0.40 m** (the ground clamp binds before −20° is reached) |
| Camera height at the look-down limit (combat) | **4.94 m** |
| **Highest the camera can ever be** (hub, dollied to 6.5 m, pitch +55°) | **6.87 m** |
| **Furthest the camera can ever be from the pivot** (before collision pulls it in) | **6.50 m** |
| Closest the deoccluder may pull it to the pivot | ⟳ **1.60 m** (was 0.70; `CameraRigBuilder.MinimumArmMetres`, and the protected point is now the PLAYER'S pivot) |
| Visible world height at the player when it is fully pulled in | ⟳ **1.77 m** — the whole 1.75 m silhouette, exactly. At 0.70 m it was 0.78 m. |

---

## 2. What E5 must build — the collision proxies (please publish back when they land)

`CinemachineDeoccluder`, strategy `PullCameraForward`, on **all three** vcams (the hub's `PreserveCameraDistance` was
measured against a 19 m arm and does not survive the distance it was measured at; at 4 m, preserving the distance means
swinging the whole frame sideways around a column the player walked past).

- **Layer `CameraCollision`** (layer index 8). GameObjects on it today, counted by E1 against the scene files rather
  than taken from the wave spec: **Hub 36, Morrowfang 0, CombatLab 0, CaptureStage 0**. Three of the four rooms have no
  camera collision at all, and one of them is the only real fight in the game. (Colliders do exist in those scenes — 47
  in Morrowfang, 29 in each lab scene — they are simply all on other layers.)
- **Spherecast radius 0.25 m.** Proxies must be **closed** and inflated by at least that much where a seam would let the
  camera squeeze through. A gap smaller than the camera radius is not a gap the cast will find, but it *is* a gap the
  near plane (0.08 m) will render through.
- **The cloister colonnade must go on the layer.** It was deliberately excluded, and that was correct for a 19 m camera
  that never entered the ring. A 4.5 m camera stands **inside** the 12.6 m colonnade ring whenever the player is near
  the wall, which is most of the time they are walking to a Warden Door.
- **The Courtyard needs everything**: the wall ring at 12.5 m, the 24 barrier segments (2.4 m), the bell arch, the
  entrance frame. Anything the camera can be pushed into by the player backing up.
- **A floor collider is optional.** The solver clamps the camera to 0.40 m above the player's foot plane, so a flat
  arena does not need one. Any stepped or sloped surface does.
- **Minimum useful proxy height ≈ 5 m.** The camera reaches 4.94 m in combat and 6.87 m in the hub; a 2.4 m proxy on a
  4 m wall lets the camera ride over the top of the proxy and through the geometry.

### One small thing E5 must change in its own file

`MorrowfangArenaSceneGenerator.CameraZoomMin/Max` are **15.5 / 18.5 m** and the arena generator writes them onto four
combat profiles as a scene-local override. The new envelope's zoom band is 2–8 m, so those values are now rejected:
`IsWithinSpec` fails, the generator logs a warning and the band is not applied. The shipped Morrowfang scene already
carries one stale override (`profiles.Array.data[4].zoomMax = 18.5`, HardLockCombat), which the runtime now detects and
resets — loudly, by design — back to the shipped defaults.

Nothing is broken by this: combat modes have `allowZoom = false`, so the band is inert either way. But the warning will
appear on every regenerate until E5 either sets those constants inside 2–8 m or deletes the per-boss band, and the
stale scene override should be regenerated away. E1's view: **delete the per-boss band**. It existed so a boss could ask
for a different dolly range, and a fight has no dolly any more (O-D1).

## 3. What E5 must decide — the sky, and the walls

The camera is at eye level now, so the top of the frame points **above the horizon** and there is nothing up there.
`RenderSettings.skybox` is null in both scenes; the output camera is on Clear Flags **Skybox** with a background of
`(0.192, 0.302, 0.475)`, so what the player sees above the wall is **flat Unity blue**.

| | measured |
|---|---|
| Rendered pitch at the resting pitch, combat | **7.2° down** (shallower than the 10° orbit pitch: the camera aims 0.2 m above the pivot) |
| Top edge of the frame at the resting pitch, combat | **21.8° above horizontal** |
| Top edge at the look-up limit, combat | **48.8° above horizontal**, from a camera 0.40 m off the floor |
| Wall height at 12.5 m that would hide the horizon in the **Courtyard**, at rest | **≈ 8.8 m** (it is **1.05 m**) |
| …at the look-up limit | **≈ 18.9 m** |
| Wall height at 13.45 m that would hide the horizon in the **cloister**, at rest | **≈ 9.2 m** (it is **3.6 m**) |
| …dollied out to 6.5 m | **≈ 10.0 m** |
| …at the look-up limit | **≈ 19.7 m** |

Those look-up-limit numbers are not a demand for a 19 m wall. They are the honest statement that **no wall hides the
horizon once the player looks up**, which is why E1's read is that the answer is a sky (or a roof), and the at-rest
figures are what a wall would have to be to cover the common case.

Both numbers are computed from the centre of the room, which is the worst case; the requirement drops as the player
walks toward the wall they are looking at. The answer is E5's to choose — a real skybox, a roof, taller walls, or a
distant silhouette band — and this lane has no opinion beyond "the number is not a guess".

## 4. What E5 should re-derive — the art detail floor (D-016)

Measured, not estimated. Vertical world extent across a 1080-line frame at the player's own distance:

- old: 2 × 17 m × tan(14°) = 8.48 m → **127 px/m**
- new: 2 × 4 m × tan(29°) = 4.44 m → **244 px/m**

That is **1.9×**, not the 3× the wave spec estimated. So `MinimumFeatureMetres 0.12` → about **0.063 m**, and "no
texture detail below 0.04 m" → about **0.021 m**. D-016's *value* rules are viewing-angle independent and survive
untouched; only the detail floor moves.

Separately, and for E5 to confirm rather than take from here: `OutlineRendererFeature.fadeDistanceMetres = 26`. At 17 m
the far side of the 25 m court was about 30 m from the camera and faded out; at 4 m it is about 17 m and does not, so
the whole scene now outlines. The line width is a fixed `thicknessPixels = 1.4`, so the width itself does not change.

---

## 5. Reconciled with E2 (their contract has landed; checked against the file, not assumed)

`CameraRigRoot` still implements `ICameraControl` exactly as declared, so **nothing breaks at the seam**.

- **`SetOrbit(float)` is now an absolute WORLD yaw in degrees**, not an offset from an authored arena angle. There is no
  authored angle left to offset from.
- **`OrbitFromInput`: `look.y` is the PITCH axis, positive = look up.** The camera negates it into its own
  positive-is-down convention. Matches E2's stated semantics exactly.
- **Sensitivity and `invertX`/`invertY` are applied camera-side**, as E2 specified; Input passes raw. `invertX` applies
  to yaw, `invertY` to pitch, and deliberately **not** to zoom.
- **A mouse delta and a stick rate in the same frame add**, because `OrbitFromInput` accumulates through `AddYaw` /
  `AddPitch` rather than assigning. Two calls in one frame compose; the mouse path is not multiplied by `deltaSeconds`
  and the stick path is.
- Rates at sensitivity 1: yaw `0.22°` per mouse unit and `140°/s` on the stick; pitch `0.16°` per mouse unit and
  `90°/s` on the stick. Pitch is deliberately slower — the pitch band is 78° wide, the yaw band is the whole circle.
- `ICameraFrame.TryProjectCursorToFloor` being gone is correct and E1 has followed it: `CameraFrameService` no longer
  publishes it either. The math stays in `CameraFrameMath` and is still tested, because a cursor-to-floor projection is
  a reasonable thing for a diagnostic to want — it is just not something the camera publishes any more.
- `CameraZoom` only does anything in the hub. A combat profile with `allowZoom` is rejected by `IsWithinSpec`.

### Shared-contract change E1 requests of E2

**Add `void SetPitch(float pitchDegrees)` to `ICameraControl`** (absolute, positive looks DOWN, clamped to the live
mode's band). `CameraRigRoot.SetPitch` already exists and already has that signature, so landing it on the interface
breaks nothing on this side. It is not urgent — `OrbitFromInput`'s `look.y` covers the real input path — but the
absolute setter is the scripting and test surface, and yaw has one while pitch does not. E1 does **not** need
`SetOrbit(float, float)`; two setters are clearer than an overload.

### Lock-on arbitration — the decision E2 asked for

**Hard override on yaw, the player keeps the pitch.** Not a uniform blend, because the two axes are not in the same
situation:

- **Yaw is taken outright.** The camera yaw *is* the bearing to the target, tracked with a 0.12 s time constant. Anything
  less and the lock is not a lock; and the stick's horizontal axis already has a job while locked (target switching),
  so honouring it as camera input as well would make one stick mean two things at once. `AddYaw` is a no-op while
  `LockYawWeight >= 1`.
- **Pitch is left to the player**, clamped to the same −20…+58 band, drifting back to the mode's resting pitch once they
  stop pushing (0.3 s hold, 0.3 s time constant under hard lock). DS3 takes this axis too; E1 chose not to, because it
  costs nothing — pitch has no competing meaning while locked — and it is the difference between being able to look up
  at something rearing over you and not.
- **Soft lock never takes either axis.** Its `lockYawWeight` of 0.35 only moves where "behind the player" *means* for
  the auto-recentre, so it can bias the camera toward the target while the player is idle and can never fight the stick.

So E2 handing `Look` unconditionally is exactly right: the camera arbitrates, and it says yes to pitch and no to yaw.

### One more measurement E5 and Joel should see

Under a hard lock the camera aims at a point 55% of the way from the player to the target, which centres the target and
puts the player low. Measured across every separation the court permits: **both actors are always fully inside the 16:9
safe band**, the target **never** crowds the top name/health strip — and at the longest locks the player's feet sit up
to **60 rows into the 144-row bottom HUD reservation** (`CameraOrbitFramingTests
.HardLock_HoldsThePlayerToo_AndOnlyTheBottomHudBandIsCrowded`, pinned). The player is horizontally centred and the
Toll/weapon cluster is in the corners, so they are probably not actually occluded — but it is a HUD layout question now,
and it is E5's and Joel's to answer, not the camera's to hide.

> **⟳ SUPERSEDED by Wave G / G1, and by D-025 before it.** Three of the sentences above are now wrong:
>
> * **60 rows is now 34.2 rows**, re-pinned in the same test. The cause was the aim point sitting 0.55 of the way to a
>   14 m target — 7 m ahead of the player, pitching the frame down onto the floor between them. It is capped at 2.5 m
>   ahead, and only the long-lock case changes.
> * **"The player is horizontally centred" was the defect, not an observation.** Camera, player and target were
>   collinear in plan by construction and there was no lateral term, so *both* actors projected to x = 0 at every
>   range: the player's head sat at 48–55% of frame height and the target's chest at 48–50%, one silhouette. A 1.3 m
>   shoulder and a 16° lock pitch separate them by 7.5% of the width and 5.4% of the height at a 4 m fighting range.
> * **"It is a HUD layout question" was answered by D-025**: the cluster moved to bottom-**left**. G1's shoulder puts
>   the player to the **right** for exactly that reason, so the two decisions agree rather than fight.
>
> "The target never crowds the top strip" and "both actors are always fully inside the 16:9 safe band" both survive —
> re-measured, worst |ndc| 0.783 against the 0.90 band, better than the 0.832 this section was written against.

## 6. What E4 owns — and what E1 has deleted out from under it

**`CameraOrbitGovernor` is deleted.** It existed only because the frame was nearly fixed: its own header recorded that
the largest safe fixed yaw offset was 0° for FreeCombat/HardLockCombat and 1° for SoftLock. There is no version of it
that survives a 360° camera, and retuning it would have been a lie.

**E4's replacement has landed, and E1 checked it rather than assuming it.** `BossInSafeFrame`,
`BranchDefinition.RequiresBossInSafeFrame` and `RejectReason.CameraVisibility` are gone from `BossBrain`; the gate is
now `BossPerception.LineOfSight`, a real query against static geometry. So deleting the governor does **not** leave
Morrowfang un-gated — which it would have, had E4 not landed first, because the hazard is real and measured
(`CameraOrbitFramingTests.AFreeCameraCanPointAwayFromTheBoss_WhichIsWhyTheGateMustChange`): for a boss 5 m away, **more
than half of the 72 yaw steps around the circle put it outside the gate's own safe frame**. That is D-024e / R-042, and E4 has replaced it.
If their `LineOfSight` gate is ever reverted to a frustum test, this measurement is why it must not be.

What E1 can offer E4, all already published and now with a live producer:

- `CameraModeService.LockedTargetId` / `LockedTargetPoint` / `LockTargetChanged` — a hard lock is now a camera fact, not
  only a framing weight.
- `ICameraFrameQuery.IsInSafeFrame` still answers honestly about the **rendered** pose (`CameraFrameService` snapshots
  the real camera, including the deoccluder's correction). It is a fine *readability* signal. It is no longer a fine
  *gate*, because the player owns it.

---

## 7. What did NOT change, and must not

`CameraFrameService` snapshots the real rendered pose once per frame and is orientation-agnostic; `StickResponse.ToWorld`
plus `ICameraFrame.PlanarYawDegrees` is what makes movement camera-relative, and it already worked at any pitch.
**Camera-relative movement was done before this wave and is untouched by it.** `CameraOrbitSolverTests
.PlanarYawOfTheDerivedRotation_EqualsTheRequestedYaw_AtEveryPitch` sweeps every 6° of pitch against every 30° of yaw to
prove the new derivation did not perturb it, because a rounding error there would silently rotate the player's movement.

---

## 8. The photographs, and three things they corrected

14 stills at the shipped pose, both rooms:
`Q:/PFS-Media/artifacts/BELLW/wave-e/e1-orbit-camera/` (the README.md there is the measured table).
Regenerate with `Unity.exe -batchmode -quit -executeMethod Bellwrought.Camera.Editor.OrbitCameraEvidence.Capture
-bwCameraShots <dir>`. They are edit-mode stills of the SOLVED pose, so the deoccluder has not run — each row instead
reports a spherecast of the camera-to-pivot segment, which is what the runtime deoccluder acts on.

They are not flattering, and three of them correct something this wave was working from:

1. **`cloister_01_spawn_rest.png` is a blank grey frame.** Arriving in the cloister, the camera stands **0.03 m** inside
   `WallBlocker_18` and the player sees the inside of a stone slab. The hub has 36 collision proxies and the runtime
   deoccluder would pull out of this, so it is not a shipping frame — but it is the scale of the problem, and it is why
   the hub cannot keep `PreserveCameraDistance`.
2. **The Courtyard has a skybox; the cloister does not.** The wave spec says `RenderSettings.skybox = null` in both.
   Checked against the scene files: Morrowfang carries the **built-in Default-Skybox** (`fileID 10304`) and photographs
   as a real gradient with a sun disc, while Hub is `{fileID: 0}` and photographs as the flat background colour
   `(0.192, 0.302, 0.475)` — the "flat Unity blue" exactly. So the cloister is the worse of the two, not the equal.
3. **At the look-up limit in the Courtyard the camera ends up OUTSIDE the arena.** At the south entrance the pose is
   z = −15.1 m against a 12.5 m wall ring, 84% of the frame is sky, and the occluder column reads `clear` — because
   Morrowfang has **zero** colliders on the CameraCollision layer. The camera is standing in the void behind the wall
   looking back in through it, and nothing stops it.

Two further observations for E5, from looking at the images rather than the numbers: the near floor is close to black
in both rooms (a lighting balance chosen for a camera 17 m up), and at 1.05 m the Courtyard's wall segments read as
scattered slabs on the horizon rather than as a boundary.

**Limitation, stated:** the evidence tool photographs whatever the scene generator authored. It does not spawn or pose a
player, so a shot only contains a character where the authored player prefab happens to stand — which is why the
Courtyard shots have one and most cloister shots do not.
