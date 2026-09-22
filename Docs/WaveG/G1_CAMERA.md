# G1 — the camera points at the fight

Lane G1 of Wave G, against `Docs/WaveG/THE_DANCE_SPEC.md` §4. Worked in the spec's ranked order; the two that lose
sight of the boss (1 and 4) are first and are the two with the most evidence behind them.

Every number below is measured, either by an EditMode case that is now in the suite or by a closed-form model that was
first validated against the shipped code — the model reproduces Wave E's own pinned measurement (60.4 rows into the
bottom HUD band) to one decimal place before it was allowed to design anything.

---

## The headline

**Hold a pure strafe, unlocked, for three seconds. Yaw drift: 0.0000°.** It was 443.8° (150 °/s, and it never stopped).

`CameraDriftTests.AHeldStrafeDriftsTheCameraExactlyZeroDegrees` is the Wave G spec's one-line repro, and it closes the
whole loop by hand rather than testing one function: it solves the real pose, reads the **rendered** planar yaw off it,
builds the player's facing from that yaw plus the held stick angle exactly as `StickResponse.ToWorld` and
`PlayerStateMachine.FacingTargetYaw` do, and feeds that facing back in. That is the only shape of test that could have
caught this, because every link in the loop is correct on its own.

| held stick | before, after 3 s | before, after 8 s | after, either |
|---|---|---|---|
| 30° off forward | 147.9° (50 °/s) | 394.5° | **0.000°** |
| 45° diagonal | 221.9° (75 °/s) | 591.7° | **0.000°** |
| 90°, pure strafe | 443.8° (150 °/s) | 1183.5° | **0.000°** |

And the soft-lock half, which is the one that actually loses the boss, because `SoftLockCombat` is the default the
moment a boss registers: a held 45° diagonal parked the camera **83.6° off the boss bearing**, outside the ±44.6°
horizontal half-FOV. It now settles **< 1°** off the bearing, and the boss is inside the safe frame.

The weight changed meaning to make that possible. It used to blend two *homes* — `Lerp(playerFacing, bearing, 0.35)` —
and because the facing is the camera's own yaw plus the stick angle, the fixed point of that law is
`bearing + 1.857·θ`. It is now a *rate*: the home is the bearing itself and the weight sets how fast an idle camera
returns to it (effective time constant `recenterSeconds / weight` = 1.71 s). Ten seconds of circling a boss at walking
speed leaves the camera **18.0° behind the bearing and settled there** — a bounded first-order lag, well inside the
44.6° half-FOV, where the old law's error grew without limit. `SettingsData.camera.softLockStrength`, a 0–1 slider
whose only consumer was a `> 0` test, now scales that rate.

## The locked composition

Screen positions, hard lock, player at the origin, target lock point 1.3 m up. `x` is percent from the **left** edge,
`y` is percent from the **top**. Both columns are produced by the same code path the game runs.

### Before (Wave E, as shipped)

| sep | player x | head y | feet y | target x | lock y | crown y | Δx | Δy |
|---|---|---|---|---|---|---|---|---|
| 2 m | **50.0** | 46.8 | 81.2 | **50.0** | 49.5 | 32.0 | **0.0** | −2.7 |
| 4 m | **50.0** | 49.3 | 84.0 | **50.0** | 48.5 | 35.3 | **0.0** | 0.7 |
| 8 m | **50.0** | 52.4 | 87.6 | **50.0** | 48.1 | 39.2 | **0.0** | 4.2 |
| 12 m | **50.0** | 54.2 | 89.8 | **50.0** | 48.2 | 41.5 | **0.0** | 6.1 |

### After (Wave G)

| sep | player x | head y | feet y | target x | lock y | crown y | Δx | Δy |
|---|---|---|---|---|---|---|---|---|
| 2 m | 64.8 | 48.8 | 81.6 | 60.5 | 48.4 | 30.8 | 4.3 | 0.4 |
| 4 m | 64.9 | 52.5 | 85.9 | 58.0 | **47.2** | 33.9 | **6.9** | **5.4** |
| 8 m | 65.0 | 54.1 | 87.8 | 55.4 | **43.6** | 34.6 | **9.6** | **10.5** |
| 12 m | 65.0 | 54.5 | 88.2 | 54.1 | **41.3** | 34.5 | **10.9** | **13.1** |

Both tables are printed by `CameraCompositionTests` from the same code path the game runs, and both are pinned to
±0.6% of frame width / ±0.7% of frame height, so the composition cannot drift without the suite saying so.

**The close range is the worst case and that is structural, not a tuning failure.** Parallax separation is
`s·D / (R(R+D))`, which goes to zero as the separation does: at 2 m the player is standing inside Morrowfang's own
1.2 m lateral radius and no camera composes that apart. What the shoulder buys at 2 m is 4.3% of the width on a pair
that had 0.0%, and at the 3 m melee range — where the fight actually happens, so it is pinned rather than
interpolated — the two axes together give **5.7% of the width and 3.2% of the height**.

**The cost, stated rather than buried: the target is no longer horizontally centred.** It sits 4–8 points right of
centre, because a translation moves *both* actors and the ratio between them is fixed by geometry — at 4 m you pay
8.0 points of target-off-centre to buy 6.9 points of separation, and there is no setting that changes that exchange
rate. Centring the target again would mean yawing the camera back by `atan(s/(R+D))`, which is 8.9° at 4 m and 4.5°
at 12 m: a movement frame that is not only rotated off the lock bearing but rotated by a *different amount depending
on how far away the boss is*. That is a worse defect than the one being fixed, so the frame is composed by
translation and the target's offset is the price. It is also not wasted space — D-025 puts the HUD cluster in the
bottom-left, which is exactly the half of the frame this arrangement leaves open.

Worst |ndc| across every separation the 12.5 m court permits, over both actors' full extents: **0.783** against the
0.90 16:9 safe band, against **0.832** for the camera it replaces — pinned, and asserted to be *tighter* than what
shipped rather than merely inside the band. Both actors are still fully on screen everywhere, which was Wave E's
guarantee and is kept. The margin is gained by the aim cap: the long lock no longer drags the player toward the
bottom edge.

**The mechanism, and why it is a translation.** There was no shoulder term anywhere in the rig, so one was built rather
than tuned. It cannot be a rotation: `ICameraFrame.PlanarYawDegrees` publishes the rendered yaw and `StickResponse`
rotates the movement stick by it, so yawing the camera to compose the frame would send the player off at an angle to
the boss. A **pure translation with the look direction left alone** is the only construction that composes for free —
and it is the right one anyway, because it separates the two actors by *parallax*: the near player moves off centre by
`s/R` and the far target by only `s/(R+D)`.

Three numbers, each buying a different axis:

- **`shoulderMetres = 1.3`** — the horizontal. 1.3 m at a 4.3 m arm is 17° off the orbit axis. **Right**, not left,
  because D-025 moved the bottom HUD cluster from bottom-centre to bottom-**left**.
- **`restPitchDegrees` 10 → 16** (hard lock only) — the vertical. Raising the camera by **pitch** rather than by
  translation climbs the orbit sphere *and* tilts down, so the near player drops in frame while the far target does
  not and the feet stay in shot. A 0.7 m vertical translation was measured pushing the player's feet to 96.9% of frame
  height; 6° of pitch costs nothing and buys 5–13 points of separation.
- **`lockAimMaxAheadMetres = 2.5`** — the long lock. `lockMidBias` 0.55 of the way to a 14 m target is 7 m ahead of the
  player, which pitches the frame down onto the empty floor between them. Capping it lifts the target into the upper
  half at range and takes the player's feet **out** of the bottom HUD band: the Wave E pinned 60.4 rows is now 34.2.

`CameraCompositionTests.TheCompositionOffsetDoesNotTouchTheMovementFrame` sweeps every 7.5° of yaw against every 6° of
pitch and asserts the planar yaw is bit-identical with and without the offset. That is the guard on the one thing in
this area that was always correct.

## The rest, in the spec's order

**2 — the deoccluder collapse.** The camera at rest is 2.245 m up and 3.939 m back. The Courtyard's camera-collision
ring stands at 13.05 m and spans y −0.6…5.8 — **6.4 m of invisible wall** standing in for geometry the player sees as
**1.05 m**. The arm therefore collapses whenever the player is more than 8.86 m from the centre, which is **50% of the
court by area**, with no on-screen cause. Camera-side mitigation: `MinimumDistanceFromTarget` 0.70 → **1.60 m** (visible
world height at the player 0.78 m → **1.77 m**, which is the whole 1.75 m silhouette, exactly) and `DampingWhenOccluded`
0 → **0.06 s**, so the inbound move no longer tracks the player's backward speed 1:1. **The cause is the proxy height
and it is not this lane's file** — see the shared-contract request. `CameraCompositionTests
.TheArenaCameraProxyIsTallerThanTheWallItStandsFor_AndThatIsNotThisLanesToFix` states it as a measurement so it cannot
be quietly forgotten.

**3 — the floor never engaged under a hard lock.** `MinimumDistanceFromTarget` is measured from
`state.ReferenceLookAt` (verified against `CinemachineDeoccluder.cs:611, 850-855, 903-905`), which is the vcam's
tracking target, which was parked on the **aim point** — 55% of the way to the boss. A 0.70 m clamp from there left the
camera **1.53 m past the player's head, on the far side of them**, at a 4 m separation. The pivot transform is now
parked on the player's own orbit pivot, so free combat and hard lock clamp identically and the obscured-target metric
finally reports on the player.

**5 — acquisition whipped the view.** Two halves, both fixed:
- a slew ceiling, `lockMaxTurnDegreesPerSecond = 540`. A 180° acquisition used to turn **23.34° on its first frame**
  (1400 °/s); the worst frame is now **9.00°**, 90% of the reversal is done in **0.383 s** and it is settled to within
  a degree in **0.717 s**. The ceiling is on acquisition, not tracking: a boss circling at 90 °/s is still followed at
  the lock's own 0.12 s time constant.
- the lock aim is now built on **the camera's own yaw** instead of the target's bearing, so it is in the vertical plane
  through the camera and the pivot *at every instant* rather than only once the swing has finished. Wave E's file
  called the off-axis aim during a swing "correct rather than a defect"; it is a defect, because the rendered planar
  yaw led the orbit yaw by up to 27.5° on the acquiring frame and the movement stick went with it. It is now **0.00°**
  on every frame of the acquisition, asserted per frame.

**6 — mode transitions never blended.** `SetLive` switches vcams by `CameraContext`, so a mode change inside one room
left the same vcam live and the brain had nothing to blend; and `WritePose` wrote an identical pose to all three vcams
anyway. Rather than invent per-mode vcams, the blend now happens in `CameraModeService` over the numbers the solve
reads — radius, FOV, pivot height, aim lift, shoulder — smooth-stepped across the incoming mode's `transitionSeconds`,
plus the aim point itself (see 3 below). Writing the same pose to all three vcams is **kept deliberately**: it is what
makes a *context* change cut instead of swooping across the map, and that is worth a comment rather than a deletion.

Three continuity details the first attempt got wrong, because a blend that snaps on its last frame is not a blend:

1. the lock target transform is resolved **without** the mode's lock-weight gate, so a HardLock → FreeCombat release
   still has something to ease the aim point *back from*;
2. the aim is lerped from the **resting** aim to the lock aim rather than having its bias scaled, because a scaled
   bias lands on the pivot itself and leaves a 0.20 m step — about 3° of pitch at 4 m — on the last frame;
3. the two endpoints' **aim points** are interpolated, not the numbers that produce them. `lockAimMaxAheadMetres` uses
   0 to mean *uncapped*, so there is no meaningful value between a capped mode and an uncapped one — blending the
   number has to pick one, and whichever it picks snaps when the blend ends — computed at **5.3 m of aim travel in one
   frame** for a Break taken at 12 m (HardLock's 2.5 m cap releasing into StaggerFocus's uncapped 0.65 bias, which
   wants 7.8 m). Caught by reading the blend rather than by a test; a Break at that range is rare enough that no case
   in the suite would have hit it.
   Interpolating the points is continuous by construction and stays in the camera/pivot plane because both endpoints
   do.

**7 — one render frame stale.** `CameraModeService` solved at execution order −1400 from a player render root that
`PlayerController.LateUpdate` writes at −800. `CinemachineBrain` carries no `[DefaultExecutionOrder]` at all (checked
against the 3.1.7 source, not assumed), so it runs at 0 and **−100** is both after every writer this camera reads and
before the brain. The player lag is gone. The boss's `SimPoseInterpolator` sits at **+100** and is not this lane's
file, so the lock bearing is still one frame stale — filed below, and it is a bearing rather than a position, so it is
the smaller half.

**8 — the impulse calibration described a camera that does not exist.** `CameraImpulseBudget`'s comment derived every
pixel figure from "the spec pose (17 m, 28° FOV)" and cited a bound that a framing *solver* would enforce — a solver
Wave E deleted. Re-derived at 4.0 m / 58°: **243.6 px per metre**, 1.91× the old 127.4. `SpecPixelsPerMetre` is
corrected, so the diagnostic stops under-reporting by that factor.

**`MaxDisplacementMetres` is deliberately left at 0.30 m**, and that is the decision rather than an omission. The
original intent was stated two ways — 2.1% of screen height *and* 10.6% of the character's height — and those two
readings disagree at the new pose because the player is now 2.4× taller on screen. Keeping 0.30 m preserves the
character-relative reading almost exactly (10.6% → **10.3%**) and doubles the screen-relative one (2.1% → **4.1%**).
The character-relative reading is the one that matters for an impact on a body; the pre-Wave-E complaint was that shake
was *invisible*; and Joel's complaint in this wave is that "the attacks feel just weightless", which points the same
way. If it is ever judged too strong it is one number, and the diagnostic now tells the truth about it.

**`ApplyReframePull` was self-defeating.** It drove the camera through `SetYaw`, which is the *player's* setter: it
marks input, zeroes the idle timer and clears the recentring flag. So every pull re-armed the 0.25 s idle gate it had
just cleared — one 3.64% pull every 0.267 s, closing 6% of the angle over a cue that lasts about a second where running
every frame closes 63% — and it suppressed auto-recentre for the cue's whole duration. `CameraOrbitState.NudgeYaw` is
the system path: it moves the camera and tells no lies about who moved it.

**Bonus, while in the settings path.** `SettingsData.camera.softLockStrength` is a 0–1 slider whose only consumer was
`> 0f`, i.e. it read as on/off. Now that the soft-lock weight is a *rate* rather than a blend there is something honest
for it to scale, so it scales the assist rate. A hard lock is deliberately not scaled: it is not an assist.

---

## The one that nearly shipped anyway

Every test above was green while **the rig the game actually loads carried a camera nobody had ever measured.** It is
worth stating in full, because it is a class of failure, not an incident.

`CameraModeService.profiles` is a `[SerializeField]` array of a `[Serializable]` class, with an inline initializer
`= CameraModeProfile.Defaults()`. Unity runs that initializer first, then applies the YAML **field by field**. A field
present in the YAML overwrites the initializer's value; a field absent from it — because it did not exist when the
asset was written — silently keeps the initializer's. So `Prefabs/Camera/CameraRig.prefab`, authored in Wave E,
handed the game:

| field | in the YAML? | value the game would have used |
|---|---|---|
| `restPitchDegrees` | yes (`10`) | **10** — stale |
| `shoulderMetres` | no | **1.3** — current |
| `lockAimMaxAheadMetres` | no | **2.5** — current |
| `lockMaxTurnDegreesPerSecond` | no | **540** — current |

Not the old camera and not the new one: a hybrid with the shoulder but not the pitch that pays for it.
`ValidateProfilesOnce` could not catch it either — every field of that hybrid is inside the D-024a envelope, so it is
*stale*, not *invalid*, and validation has nothing to say about it.

It was caught by making the evidence tool print which profile it was actually holding, next to what the code says it
should be, which is now a permanent line in every capture README. And it is closed permanently by
`CameraRigPrefabTests.TheShippedRigPrefabCarriesTheShippedProfiles`, which compares the prefab against
`CameraModeProfile.Default` **field for field by reflection**, so any field added in future is covered the day it is
added. The prefab has been regenerated. `CameraRigPrefabTests.TheShippedRigPrefabsDeoccludersAgreeWithTheBuilder`
does the same for the deoccluder numbers, which had exactly the same exposure.

No scene carries a profile override (checked against `Scenes/Hub.unity` and `Scenes/Bosses/Morrowfang.unity`), so the
prefab was the only stale source and no scene regenerate was needed — which matters, because two other Wave G lanes
are editing boss and weapon data in this tree right now.

## Rendered frames

`Q:\PFS-Media\artifacts\BELLW\wave-g\g1-camera\` — 22 stills and a measured README table. Regenerate with:

```
Unity.exe -batchmode -quit -projectPath <repo> -logFile <log> \
  -executeMethod Bellwrought.Camera.Editor.OrbitCameraEvidence.Capture -bwCameraShots <dir>
```

Eight of them are the composition, shot in pairs at the same player position so only the camera differs:
`courtyard_g1_lock_{02,04,08,12}m_wave{E,G}.png`. The Wave E frames put Morrowfang dead centre with the player's own
position directly under it; the Wave G frames put it right of centre and high, with the lower-left of the frame open —
which is where the player stands and where the HUD lives.

**Two things about this tool were wrong and are now fixed**, both of them things that made earlier evidence say more
than it knew:

* **It was not photographing Morrowfang.** `FindNotable` matched on the name substring `"morrowfang"`, and the only
  object in the Courtyard scene carrying that string is `MorrowfangArena` — the arena root, at the world origin. The
  boss is a prefab instance whose name lives in the instance's modification list. So every "hard lock on Morrowfang"
  still this tool has ever produced, **including Wave E's**, was a lock on the middle of an empty floor. It now finds
  the subject's `LockOn` child by structure, which is the exact transform the scene roots hand `RegisterLockTarget`,
  so the still and the runtime frame the same point.
* **It now prints which profile it is holding** next to what the code says it should be, and says `STALE` when they
  disagree. That line is what caught the prefab problem below.

**Limitation, restated because it matters for reading these frames:** the tool does not spawn or pose a player. The
`player` column of the README is a *computed* projection of where the player would be, not a rendered body — only the
boss is really there. The composition numbers in the tables above come from the EditMode suite, which is exact.

## The Wave E pose contract

`Docs/WaveE/E1_CAMERA_POSE.md` is amended, deliberately and in place, with a Wave G block. Three rows of its table
moved and every one of them is a hard-lock row:

| | Wave E | Wave G | why |
|---|---|---|---|
| HardLock resting pitch | +10° | **+16°** | the vertical half of the composition |
| HardLock shoulder | *(did not exist)* | **1.3 m, player to the right** | the horizontal half |
| HardLock aim cap | *(did not exist)* | **2.5 m ahead** | the long lock |
| Auto-recentre, FreeCombat / SoftLock | "yes, after 1.2 s idle" | **pitch yes; yaw only toward a lock bearing** | defect 1 |
| Closest the deoccluder may pull | 0.70 m | **1.60 m** | defects 2 and 3 |

`CameraOrbitFramingTests.TheShippedPoseIsTheOneThatWasPublished` pins the **FreeCombat and Hub** numbers, and **none of
them moved**: 4.00 m, 1.55 m, FOV 58, rest pitch 10, band −20…+58, ground clearance 0.40, camera heights 2.24 / 0.40 /
4.94, hub 4.5 / 6.5 / FOV 60 / 6.87. The pinned test is untouched. What did move is the pinned *measurement* in
`HardLock_HoldsThePlayerToo_AndOnlyTheBottomHudBandIsCrowded`, 60.4 → **34.2 rows**, which is the improvement itself and
is re-pinned with the reason written next to it.

## Shared-contract changes requested

1. **The Courtyard's camera-collision proxies are 6.4 m tall against a 1.05 m wall** (`CameraWallTop = 5.8`,
   `CameraWallBottom = -0.6`, `MorrowfangArenaSceneGenerator.cs:76-80`). That is the *cause* of defect 2 and it is in a
   file this lane does not own. Requested: cut the ring to roughly the camera's own reach above the visible wall —
   about 2.4–3.0 m of proxy — or raise the visible wall to meet the proxy. Either makes the collapse physical instead
   of invisible; today the camera is pushed in by something the player cannot see. The camera-side mitigations here
   (1.60 m floor, 0.06 s inbound damping) are a floor under the symptom, not a fix, and `DampingWhenOccluded` should go
   back to 0 once the proxy is honest.
2. **`SimPoseInterpolator` runs at execution order +100**, after `CinemachineBrain` at 0, so the boss's interpolated
   visual is written after the camera has solved against it. Requested: move it to roughly −200, i.e. after
   `PlayerController` (−800) and before `CameraModeService` (−100). It is `Scripts/UI/Animation/`, not this lane's.
   Effect is small (a one-frame-stale *bearing*, not a position) but it is the last of defect 7.
3. **`ICameraControl` still has no `SetPitch`** — E1 requested it of E2 in Wave E and `CameraRigRoot.SetPitch` already
   exists with the right signature. Not urgent, restated so it is not lost.
4. **`ArenaSceneRoot` registers Morrowfang's lock target with the two-argument overload**, so the camera frames it with
   the generic defaults — lateral radius 1.2 m, 1.2 m above the lock point, 1.3 m below it — while Morrowfang's own
   numbers are `ChestHeight = 1.45` and `BodyRadius = 1.1`. The five-argument overload exists precisely for this and
   has no caller. It costs framing *margin* only and can never move combat truth (the camera never writes gameplay
   state), and the error happens to run the safe way — the real chest is 0.15 m higher than assumed, so the target
   sits about 1.8% of the frame height further above centre than the table below claims. It should still be passed
   correctly: the tables in this document are computed from what the camera *believes*, and belief and fact should
   agree in the one fight the game has. `Scripts/Arena/` is not this lane's file.
5. **`Tests/PlayMode/Presentation/BossMarkerEvidenceTests` carries a premise that is now false of the shipped camera**,
   and it is not this lane's file. Its long-lock case asserts `"the player is horizontally centred, which is why the
   centre column had to be cleared"`. It still **passes**, because it builds its own `OrbitRequest` and does not set
   `ShoulderMetres` — but the game's hard lock now puts the player at ~65% of the frame width. D-025's decision to
   move the bottom cluster to bottom-left is *more* right, not less; the sentence justifying it should be re-based on
   the real composition, and the evidence stills it captures will not match the shipped frame until the request is
   picked up. Passing on a stale premise is exactly how "both actors project to x = 0" survived a whole wave.

## What was NOT verified

- **Whether it feels right.** That is Joel at the keyboard and nothing here substitutes for it. In particular the 1.3 m
  shoulder is the number most likely to be a matter of taste; it is one profile field and the requirement it satisfies
  (the player's silhouette must not cover the target's lock point from 3 m out) is stated in the test, so moving it is
  a deliberate act rather than a fiddle.
- **The deoccluder's runtime behaviour.** `CinemachineDeoccluder` does not run in edit mode, so the 1.60 m floor and
  the 0.06 s damping are verified as *settings written by the rig builder* and by the geometry they imply, not by
  watching the camera resolve an obstruction. The collapse arithmetic is closed-form against the proxy dimensions.
- **Anything about the boss's line-of-sight gate.** R-042 was not touched, read or weakened.
- **The composition against Morrowfang's real silhouette.** Every table here is computed against the framing numbers
  the camera is actually given — lock point 1.3 m up, 1.2 m lateral radius — which are the generic defaults
  `ArenaSceneRoot` registers, not Morrowfang's own 1.45 m chest and 1.1 m body radius (request 4). The rendered frames
  show the real boss; the numbers describe the camera's model of it, and the two differ by about 1.8% of frame
  height in the target's favour.
- **The blend as rendered.** The mode blend is verified as parameter interpolation in EditMode and by the PlayMode rig
  suite; nobody has watched a Free → HardLock transition at 60 fps and judged 0.3 s to be the right length.
- **The execution-order move, at runtime.** −1400 → −100 is verified by reasoning about the writers (`PlayerController`
  at −800, `CinemachineBrain` at 0 with no attribute of its own, checked against the 3.1.7 source) and by the PlayMode
  suite going green, not by measuring the lag on a moving player. The 0.403 m figure is the audit's, computed from the
  frame time and the kit's move speed; this lane did not re-measure it after the move.
- **Whether 540 °/s is the right acquisition ceiling.** It is the smallest round number that keeps the worst frame's
  movement-stick redirect under 10°, and 180° still takes 0.72 s to settle. Nobody has pressed lock while holding
  forward and judged it.
- **A whole-project test run.** Only the Camera EditMode and PlayMode assemblies were run; two other Wave G lanes are
  editing boss and weapon data in the same tree, so a full-suite verdict would not have been attributable. Every
  assembly in the project compiles (`compile_offline.ps1 -Assembly All`, exit 0), and the only test file outside this
  lane that references the camera is noted in request 5.
