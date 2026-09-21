# Wave E — the Dark Souls 3 camera and combat flow

Opened 2026-09-20 at Joel's direction, after playing the Wave D build:

> "if we holistically could rework the combat camera angle and flow of the game to be a LOT more in line
> with Dark Souls 3 (one of my favorite games of all time) that would be perfection."

Offered three depths with their costs stated. **Joel chose the deepest: a close third-person camera with
free orbit, camera-relative movement and lock-on framing**, and chose to wait for it rather than take an
interim build. That decision is recorded as **D-024**.

This document is the honest scope. Two read-only explorations were run before a line was written, and
one of them says something this spec must not soften.

---

## 1. The finding that matters most

> "This is not a camera retarget. The fixed angle is a load-bearing assumption in combat AI gating,
> mouse aim, HUD framing policy, level geometry scale, lighting angles, art detail budget, and the input
> scheme. Roughly six systems were designed around not having a free camera."

That is correct, and it is not a reason to refuse — Joel chose this knowing the camera was an identity
decision. It is a reason to sequence the work so the game is never left in a state that only half works.

### What is already Dark Souls 3, and was free

This was the pleasant surprise, and it substantially reduces the flow work:

| DS3 property | State today |
|---|---|
| Camera-relative movement | **Already done.** `InputSystemSource.cs:487-494` rotates the stick by `ICameraFrame.PlanarYawDegrees`, which is the real rendered pose. Works at any pitch. |
| Dodge in the stick direction | **Already done.** `PlayerStateMachine.cs:749`; no-input fallback is a backstep away from the lock target. |
| Attacks auto-face the locked target | **Already done.** `CorrectionTargetYaw()` bounded by each attack's `CorrectionCapDegrees`. |
| Target switch by flick or wheel | **Already done.** `FlickDetector`, wheel arbitration. |
| Locked strafing | **Emergent and working** — camera-relative move plus target-locked facing already produces it. |

**And twelve directional animation clips already exist, are imported, and are used by nothing.**
`Art/Generated/Player/clips.json` carries a full 8-way walk set (`unfinished_walk_n_loop` through
`_nw_loop`) and four directional dodges (`dodge_fwd/back/left/right`, i-frames on ticks 10–23). A grep of
every `.cs` file for those clip names returns **zero hits**. The animator already has `Speed`, `StrafeX`,
`StrafeY` and `Locked` parameters, `PlayerAnimationDriver.cs:74-78` writes all four every frame — and
**nothing reads them**, because no blend tree was ever built. `PlayerAnimation.cs:60` is a binary
`moving ? RunLoop : Idle`, so a locked strafe currently plays a forward run sideways.

The manifest even documents the footspeed contract a blend tree needs (`runSpeedMetresPerSecond 3.833`,
`walkSpeedMetresPerSecond 1.875`, against `baseMoveSpeed 4.65`, with the rule "scale playback rate by
motor speed / clip speed to avoid foot slide"). Nothing implements it.

### What genuinely breaks

1. **The boss's attack gate cannot survive a free camera.** `BossBrain.cs:173` rejects any branch when
   `!BossInSafeFrame`, and `BranchDefinition.RequiresBossInSafeFrame` defaults **true** on every
   Morrowfang branch (§15.4, "never attack from outside the readable frame"). With free orbit the player
   can turn the camera away and the boss simply stops attacking. Today's `CameraOrbitGovernor` prevents
   that only because the frame is nearly fixed — its own header records the measurement: **the largest
   safe fixed yaw offset is 0° for FreeCombat and HardLockCombat, 1° for SoftLock.** There is no version
   of that governor that survives 360°. **It must be deleted and the gate redesigned**, not retuned.
2. **Mouse-cursor aim breaks, silently.** `CameraFrameMath.TryProjectCursorToFloor` returns false when
   the cursor ray does not point downward, and `InputSystemSource` then *keeps the previous aim value*.
   At a DS3 pitch the upper half of the screen is above the horizon. Aim would freeze rather than error.
   DS3 has no free aim, so retiring it is the right answer — but it is a combat-design change touching
   six call sites (facing, attack direction, soft-lock, hard-lock picking, dodge fallback, two arts).
3. **Neither arena has a sky, a ceiling, or an exterior.** The cloister is a 28 m disc inside a **3.6 m**
   wall; the Courtyard's wall is **1.05 m** and deliberately broken across 22% of its ring, with an
   invisible 2.4 m barrier holding the player in. `RenderSettings.skybox = null` in both, with the camera
   on Clear Flags: Skybox and a default background of `(0.192, 0.302, 0.475)`. At 52° you never see it.
   At eye level it is a third of the frame: **you look over a knee-high wall into flat Unity blue.**
4. **Camera collision barely exists.** Colliders on the `CameraCollision` layer: Hub **36**, CombatLab
   **0**, Morrowfang **0**. `collision = true` on every combat profile is a no-op in the only real fight
   in the game. The hub's proxies also deliberately exclude the colonnade — correct reasoning for a 19 m
   camera, wrong for a 4 m one that stands *inside* the column ring.
5. **The input scheme has no camera.** The right stick is `Aim`. There is **no mouse-look binding at
   all**. `CameraOrbit` is `Z`/`X` and the D-pad. `CameraModifier` is the left trigger — which in DS3 is
   the parry button. This is a full rewrite of the Gameplay map and the aim/camera paths.
6. **The art budget loosens about 3×.** D-016's `MinimumFeatureMetres 0.12` and its "no texture detail
   below 0.04 m" were derived from a measured 169/127/99 px per metre at 17 m / FOV 28. At ~4 m / FOV 60
   the px/m at the player roughly triples, so detail that was correctly omitted becomes conspicuously
   absent. `OutlineRendererFeature.fadeDistanceMetres = 26` also has to come down or the whole scene
   outlines. The **value rules survive** — they are viewing-angle independent. The *detail floor* does not.
7. **About 45 of 65 camera test cases change or die.** `CameraHubFramingTests` (9) and
   `CameraOrbitSafeFrameTests` (7) are arguments *about the fixed angle* and get deleted, not fixed.

---

## 2. Decisions fixed here, so lanes cannot disagree

- **D-024a — the camera becomes a true third-person orbit camera.** Target pose: roughly 3.5–4.5 m
  behind, ~1.5 m eye height, FOV ~55–60°, 2-DOF (yaw **and** pitch) under player control with pitch
  clamped, real collision. `CameraModeProfile.IsWithinSpec` currently rejects every one of those numbers
  and is **rewritten, not tuned**.
- **D-024b — the rotation model inverts.** Today rotation is an *input*: `ApplyOrientation` writes
  `Quaternion.Euler(pitch, yaw + offset, 0)` onto the vcam every LateUpdate and Cinemachine's
  `PositionComposer` derives position from it. A DS3 camera goes the other way: position orbits the
  player, and look-at is derived. `CameraFramingSolver.PredictPose` models the composer exactly and dies
  with it; the projection helpers (`ProjectBox`, `Accumulate`) survive.
- **D-024c — unlocked facing follows movement, not the mouse.** Cursor aim retires. This is the DS3 rule
  and it is what makes the camera the aiming device.
- **D-024d — lock-on drives the camera.** `RotationFor()` becomes a function of (player, target) rather
  than (authored yaw, offset). The data is already there — `RegisterLockTarget(id, point, radius, above,
  below)` is called by all three scene roots, and `LockTargetChanged` / `LockedTargetPoint` are published
  with **no subscribers**. Lock also gains a **maximum distance and a line-of-sight test**, neither of
  which exists today (`BossPerception.cs:80` hard-codes `LineOfSight = true`).
- **D-024e — the boss gate stops meaning "inside the camera frustum".** It must become something a
  player cannot switch off by turning the camera. Candidate: range plus unobstructed line of sight plus
  a lock-aware bias. The replacement is measured, and R-033 is superseded by **R-042**.
- **D-024f — the twelve authored directional clips get used.** A real strafe blend tree and directional
  dodges, with playback-rate scaling against the documented clip footspeeds.

### File ownership

| Lane | Owns |
|---|---|
| E1 Camera | `Scripts/Camera/**`, `Tests/**/Camera/**` |
| E2 Input | `Input/Bellwrought.inputactions`, `Scripts/Input/**`, `Scripts/Contracts/Input.cs`, `Tests/**/Input/**` |
| E3 Flow | `Scripts/Player/**`, `Scripts/UI/Animation/**`, `Scripts/Player/Editor/**`, `Tests/**/Player/**` |
| E4 Gate | `Scripts/Bosses/BossPerception.cs`, `BossBrain.cs`, `BranchDefinition.cs`, `Scripts/Player/LockState.cs`, `Tests/**/Bosses/**` |
| E5 World | scene generators (`Hub/Editor/**`, `Bosses/Morrowfang/Editor/**`, `Capture/Editor/LabSceneBuilder.cs`), `Scripts/UI/Rendering/**`, `Scripts/Hub/StationPlaque.cs` |

E5 starts only once E1 has published a settled camera pose; building a sky and wall heights against a
guessed lens is waste. E4 may start immediately — its problem is independent of the final numbers.

---

## 3. Verification — what counts as done

- The three suites green, with the deleted fixed-angle tests **replaced** by orbit-era equivalents rather
  than simply removed.
- **Screenshots at the new pose in both scenes**, because every visual claim in `Docs/WaveC` and
  `Docs/WaveD` was made through a 17 m camera and is now unproven. Specifically: the cloister from eye
  level showing what is above the wall, and the Courtyard showing what is past the broken ring.
- A boss capture that still terminates (the Wave D harness fix) and whose flags move for stated reasons.
- **R-042 measured, not asserted**: prove a player cannot suppress Morrowfang's attacks by pointing the
  camera away.
- Every contact capture re-run. The 16 existing records were all taken through the old lens.

## 4. What this wave explicitly does not claim

Whether the pose feels right. Whether 55–60° is the right FOV. Whether the arena reads as a place once it
has a sky. Those need Joel at the keyboard, and the wave is not finished until he has said so.
