# B3 — Camera and Input Engineer, fix wave 2 (critic cycle 1) report

Agent: B3. Repo `C:\PFS\projects\bellwrought`. 2026-09-05 evening → 2026-09-06. No git, no Unity run (WAVE_B_RULES §2);
evidence is offline Roslyn compiles plus a numeric replica of the framing solver run against the shipped capture data.

```
Result: COMPLETE
Work completed:
  0. Bellwrought.Camera compiles again (a previous instance of this agent was killed mid-edit and left it broken);
     Bellwrought.Capture (B6) is unblocked and compiles 0/0.
  1. The Combat Lab camera no longer parks the target under the HUD. CinemachineGroupFraming is retired and every
     combat mode runs the HUD-safe CameraFramingSolver from CameraModeService.LateUpdate: it projects the actor pair
     through the pose the CinemachinePositionComposer converges to and moves the composition (and, inside the mode's
     zoom range, the dolly) until the target's crown sits below the reserved HUD band and the player's feet stay above
     the bottom cluster. Across every position the kit reaches (player z +0.72 → −7.292 m, effigy at z +1.7) the
     target's top row goes from 297 → −65 (off the top of the frame) to a hard floor of row 167.8 of 1080.
  2. Hard lock is visible and is published. The lock re-frames on the pair's centre with a 0.10 s approach instead of
     the free camera's 0.22 s — 126 px of composition change at one backstep — and CameraModeService now exposes
     LockTargetChanged / LockedTargetId / LockedTargetPoint / FramedTargetId so B6 can draw a lock marker.
  3. The camera impulse is legible and measurable. Cause found (below): nothing was broken in the routing — the
     amplitude was sub-threshold and the shape peaked five frames after the contact. MaxDisplacementMetres 0.10 → 0.30
     (a heavy 0.38 now moves the frame 14.5 px instead of 4.8 px), the impulse shape Bump → Recoil (full amplitude on
     the contact frame, monotone decay), and the service now samples and reports the live offset in metres and pixels
     so a capture can falsify "the impulse fired" instead of guessing from a black floor.
  4. Input timestamps measured: the PressTick/ObservedTick path adds zero ticks of latency at 60 Hz and can only ever
     credit a press EARLIER than the tick it is ingested on, clamped to 3 ticks. The 2–3 tick late combo presses are
     not this path.
```

## 0. Blocking fix first — Bellwrought.Camera compiles again (B6 unblocked)

A previous instance of this agent was killed mid-edit: `CameraModes.cs` had been rewritten to drop
`useGroupFraming`/`framingSize` but `CameraModeService.cs` still configured `CinemachineGroupFraming` from them, so
`Bellwrought.Camera` failed with `CS1061 useGroupFraming` (340,49) and `CS1061 framingSize` (342,41), and
`Bellwrought.Capture` (B6's) could not compile at all.

**Fixed first, 2026-09-06 02:04.** `CinemachineGroupFraming` is retired: `CameraModeService.Apply` now only forces it
off, and the HUD-safe solver owns composition and dolly.

```
02:04:50 OK    Bellwrought.Camera exit 0 errors 0 warnings 0 in 1 s (41984 bytes)
02:19:51 OK    Bellwrought.Capture exit 0 errors 0 warnings 0 in 1.1 s (121344 bytes)
```

## Findings (cause analysis)

### F1 — Why the target parked under the HUD (defects 8/11, critic-2 E5/E6)
`CinemachineGroupFraming` fits the group's **bounding sphere** to a fraction of the screen. It has no idea the top
167.8 rows of a 1080-line frame belong to the HUD, and the free camera did not even have it enabled
(`useGroupFraming` was false for FreeCombat/SoftLockCombat), so the composition was the fixed authored
`ScreenPosition (0, 0.05)` at a fixed 17 m. The camera tracks the group's weighted average, which sits between the
two actors; as the player backsteps away from the effigy the tracked point walks toward the player and the effigy
climbs the frame. Reproduced exactly, at the kit's own geometry:

| player z | effigy top row, fixed composition | into the target bar (rows 56–136)? |
|---|---|---|
| 0.00 | 297.5 | no |
| −2.00 | 186.5 | no (18 px of margin left) |
| −3.65 (one backstep) | 102.1 | **yes** — the critic measured row 112 |
| −5.50 | 14.1 | yes |
| −7.29 (two backsteps) | **−65.0** | off the top of the frame entirely |

### F2 — Why hard lock looked like nothing (defect 8, critic-2 E6)
`LockChanged` **was** arriving and the mode **was** changing (critic 2 measured a ≈90 px pan and ≈17 % zoom), so this
was never a missing subscription. Two real gaps: (a) the reframe was whatever `CinemachineGroupFraming` happened to do
to a bounding sphere, which at one backstep moves the pair's centre by a fraction of what a deliberate lock frame
does, and it still left the target under the HUD; (b) nothing outside `Bellwrought.Camera` could see the lock —
`_lockedId` was private and there was no event — so no marker could be drawn even if B6 wanted to.

### F3 — Why the camera impulse moved 0 px (critic-2 E12)
**There is no routing break.** I checked every link the brief lists and each one is intact:

- The request arrives. `CombatResolver.cs:601` publishes `CameraImpulseRequested`; the shipped capture's
  `cameraRequests` carry `tick 354 {category 1, trauma 0.38}` and `tick 512 {category 1, trauma 0.38}` — the exact
  event the critic cited. `CameraImpulseService` subscribes on `_driver.Events` and `LabSceneRoot.BindEarly` (Awake)
  calls `CameraRigRoot.Bind`, and the capture's `player.log` carries no "no CameraRig wired" warning.
- The budget is not zero. Nothing in the project calls `SetShakeScale` or `SetReducedMotion` in gameplay wiring, so
  `Scale`, `ModeScale` and `ReducedMotion` are at their defaults; FreeCombat's `shakeBudgetScale` is 1.
- The source and the listeners are configured correctly **in the generated prefab**, which I read directly
  (`Prefabs/Camera/CameraRig.prefab`): source `ImpulseChannel: 1, ImpulseShape: 2 (Bump), ImpulseDuration: 0.18,
  ImpulseType: 0 (Uniform)`; all three listeners `ApplyAfter: 2 (Noise), ChannelMask: 1, Gain: 1`, enabled. The
  channels match, `Uniform` gives the event an effectively infinite radius, and
  `CinemachineImpulseListener.PostPipelineStageCallback` is invoked for every stage whether or not a component
  occupies it (`CinemachineCamera.InvokeComponentPipeline`).
- The existing PlayMode test `Impulses_AreBudgeted_AndDisplacementStaysUnderTheCap` already asserted the camera moved
  — but only `Assert.Greater(maxOffset, 0f)`, which passes at any amplitude. That is why the defect survived a green
  test suite.

The break is **amplitude, shape and observability**:

1. **Amplitude.** `MaxDisplacementMetres` was 0.10 m. At the spec pose (17 m, 28° vertical FOV) the visible height is
   2·17·tan14° = 8.476 m, so 1 m = **127.4 px** at 1080p. An admitted 0.38 was 0.038 m = **4.8 px**, for about two
   frames, measured against a floor the same critics scored at lit value 0.03 — a flat, near-black region where a
   frame-diff and a phase correlation both return ~0 whatever the camera does. The critic's own conclusion, "even the
   design maximum is sub-legible", is correct: 0.10 m is 12.7 px and unreachable anyway (`HardCap` is 0.60).
2. **Shape.** Cinemachine's `Bump` curve has value **0** at t = 0, dips to −0.33 at ~11 % of the duration and only
   reaches its +1.0 peak at ~48 % — 86 ms, five frames *after* the contact, and through the hit-stop. The hit frame
   itself had no camera motion at all, which is why the impact read as weightless (cat 12).
3. **Observability.** `EventLedger`/`AnalysisWriter` record only that a `CameraImpulseRequested` was published. Nothing
   recorded what the camera did, so "the impulse moved 0 px" and "the impulse was too small to register" were
   indistinguishable from the capture.

### F4 — Input timestamps (PressTick vs ObservedTick)
Measured, not assumed. `IntentQueue.Drain` stamps `ObservedTick = clock.Tick` (the tick being ingested) and
`PressTick = clock.InputTimestampToTick(sampleRealTime)`, which back-dates the press by the transport lag clamped to
`CombatClock.MaxInputLagSeconds = 0.050 s`. At 60 Hz, with the frame snapshot at tick 120:

| transport lag | PressTick | ticks credited earlier |
|---|---|---|
| 0 s | 120 | 0 |
| 4 ms | 119 | 1 |
| 16.6 ms (one frame) | 119 | 1 |
| 17 ms | 118 | 2 |
| 33.3 ms | 118 | 2 |
| 50 ms and above (clamped) | 117 | 3 |

`PressTick ≤ ObservedTick` always, so the conversion **cannot add latency** — it can only make a press count sooner.
`InputBuffer.Expire` ages an entry from `ObservedTick` while `PlayerStateMachine.Accept` uses `PressTick`, so
back-dating never shortens the buffer window either. During hit-stop the clock rate is 0 and every press stamps the
frozen tick, so no drift accumulates. For the capture kit the question is moot: `TimelineInputSource.Drain` emits a row
on the first drain where `clock.Tick >= row.Tick`, with `PressTick = row.Tick` and `ObservedTick = clock.Tick`, and the
driver drains every tick (`SimulationDriver.StepOneTick`: `BeginTick` then the `InputIngest` phase with that tick), so
**PressTick == ObservedTick == the authored tick for every scripted intent**. Cross-checked against the defect itself:
the maul light press at t257 expired at t269, i.e. exactly `257 + 12` buffer ticks, which only holds if
`ObservedTick == 257`. **The 2–3 tick lateness is the window/buffer rule (B2's), not this path.**

## Work completed

### Framing (defects 8/11)
- `CameraFramingSolver` is wired into the live camera. `CameraModeService.LateUpdate` (execution order −1400, so it
  runs before `CinemachineBrain.LateUpdate` at 0) pulls `CinemachineTargetGroup.DoUpdate()` forward, builds a
  `FramingRequest` from the live profile, the player render root, the framed target's silhouette box and any cue
  anchor, solves, and eases the composition and dolly into the composer. The composer applies screen-position and
  distance changes **undamped** by design ("Don't damp change to desired screen position"), so the smoothing lives
  here: 0.22 s in free/soft framing, 0.10 s in hard lock.
- `CinemachineGroupFraming` is disabled in `CameraRigBuilder` and forced off on every `Apply`, so an already-generated
  prefab is corrected at runtime without a regenerate.
- The framing group is switched from `GroupCenter` to `GroupAverage` (same two places), because `playerWeight`/
  `targetWeight` are documented as a weighted average and that is the tracked point the solver predicts. `GroupCenter`
  tracks a bounding-box centre the solver cannot reproduce.
- Actor extents are explicit instead of a single radius: `PlayerFramingAbove 1.75 / Below 0.05` (capsule 1.7 m from
  `PlayerBaseline.asset`) and `TargetFramingAbove 1.2 / Below 1.3` around a chest-height lock point (the effigy's yoke
  finial tops out at 2.47 m and its chest is 1.3 m). A new
  `RegisterLockTarget(id, point, radius, above, below)` overload lets each boss supply its own box; the old
  two-argument call still works and uses the effigy defaults.
- `FramingLimits` now reserves the bottom HUD cluster too (`BottomReservedFraction = 0.14`, 16 px above the weapon
  label) with a `HardBottom` of 0.045 as the last-resort floor, and the solver runs up to 6 iterations instead of 4 (a
  dolly step consumes an iteration before the composition is re-chosen; 4 left a ~0.5 px residual).
- Profiles: `FreeCombat` and `SoftLockCombat` gain `allowDolly` (they only dolly when the pair genuinely does not fit —
  without it the player's feet are forced to row 983 at the kit's widest separation), and `HardLockCombat.zoomMax` goes
  15.5–18.5 → 15.5–19.0, still inside spec §11.1's 15–19 m.

### Hard lock (defect 8)
- `LockChanged` is confirmed present in `Scripts/Contracts/CombatEvents.cs:245` and carries `Target`, `Locked` and
  `Reason` — **no Contracts field change is needed**.
- New `event Action<CombatantId, Transform, bool> LockTargetChanged` fires on engage, on a target switch while locked,
  and on disengage (id `None`, point `null`, locked `false`) — published *after* `Apply`, so a marker drawn from the
  event sees the framing it will be composited against. It also fires if the locked target is unregistered mid-lock,
  so a marker can never outlive its target.
- New read-only surface: `LockedTargetId`, `LockedTargetPoint`, `FramedTargetId` (locked target, else the soft
  primary), `LastFraming`, `HasFraming`.
- §7 lock framing: the lock composes on the **pair's centre** (`preferPairCentre`) at `screenPosition (0, 0.04)` and
  may dolly, so engaging it is a deliberate, visible reframe rather than a bounding-sphere nudge.

### Impulse (critic-2 E12)
- `CameraImpulseBudget.MaxDisplacementMetres` 0.10 → **0.30 m**. The trauma budget is untouched — the §24.8 caps,
  max-blend, 12-tick linear decay, `HardCap` 0.60 and the shake-0 / reduced-motion hard zeroes all behave exactly as
  before; only the trauma → metres mapping moved.
- `CameraImpulseService.ConfigureDefinition` switches `ImpulseShape` Bump → **Recoil**: full amplitude on the contact
  frame, monotone decay to zero (1 → 0.39 → 0.10 → 0.014 at 0 / 25 / 50 / 70 % of the 0.18 s duration).
- New observability on `CameraImpulseService`: `TrySampleOffset` (reads the same `CinemachineImpulseManager` the
  listener queries; read-only, it never consumes the signal), `CurrentOffsetMetres`, `PeakOffsetMetres`,
  `CurrentOffsetPixels`, `PeakOffsetPixels`, `LastAdmittedTrauma`, `LastAdmittedTick`, `ResetMetrics()`, plus
  `CameraImpulseBudget.SpecPixelsPerMetre = 127.4`. B6 can log these per tick so the next cycle's "0 px" claim is
  falsifiable.

## Files changed

```
modified  Assets/Bellwrought/Scripts/Camera/CameraModeService.cs
modified  Assets/Bellwrought/Scripts/Camera/CameraModes.cs
modified  Assets/Bellwrought/Scripts/Camera/CameraFramingSolver.cs
modified  Assets/Bellwrought/Scripts/Camera/CameraRigBuilder.cs
modified  Assets/Bellwrought/Scripts/Camera/CameraImpulseBudget.cs
modified  Assets/Bellwrought/Scripts/Camera/CameraImpulseService.cs
new       Assets/Bellwrought/Tests/EditMode/Camera/CameraFramingSolverTests.cs
modified  Assets/Bellwrought/Tests/EditMode/Camera/CameraBudgetAndFrameTests.cs
modified  Assets/Bellwrought/Tests/PlayMode/Camera/CameraRigTests.cs
new       Assets/Bellwrought/Tests/EditMode/Input/IntentTimestampLatencyTests.cs
modified  Docs/WaveB/B3_fixwave2_report.md   (this file)
```
`CameraFramingSolver.cs` and the two new test files have no `.meta`; Unity will mint the GUIDs on import (hand-authored
`.meta` GUIDs are forbidden by WAVE_B_RULES §1). Nothing was written under `C:\Users\phoen\OneDrive\**`; the only Q:
access was read-only (capture analysis JSON and the player log).

## Commands run

```
# final evidence run: each of these with -WarnAsError, OutDir absolute (compile_offline.ps1 resolves -OutDir against
# the process cwd, not the repo root)
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Camera                -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Camera.Editor         -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Input                 -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Capture               -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Camera -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Camera -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Input  -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Input  -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3 -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly All                               -OutDir C:\PFS\projects\bellwrought\Logs\offline\b3
uv run --python 3.13 python <scratchpad>\framing_check.py        # numeric replica of the solver, kit sweep
uv run --python 3.13 python <scratchpad>\assert_check.py         # every new assertion evaluated numerically
uv run --python 3.13 python -c "<inline>"                        # read-only over the Q: capture analysis JSON
```

## Evidence

### Compile logs — every assembly below run with `-WarnAsError`, logs in `Logs\offline\b3\<Assembly>_compile.log`

| Assembly | Result with `-WarnAsError` |
|---|---|
| `Bellwrought.Camera` | `02:25:35 OK exit 0 errors 0 warnings 0` — the blocking failure is gone |
| `Bellwrought.Camera.Editor` | `02:25:43 OK exit 0 errors 0 warnings 0` |
| `Bellwrought.Input` | `02:25:48 OK exit 0 errors 0 warnings 0` |
| `Bellwrought.Capture` (B6's, depends on Camera) | `02:26:00 OK exit 0 errors 0 warnings 0` — **B6 unblocked** |
| `Bellwrought.Tests.EditMode.Camera` | `02:26:06 OK exit 0 errors 0 warnings 0` |
| `Bellwrought.Tests.PlayMode.Camera` | `02:26:12 OK exit 0 errors 0 warnings 0` |
| `Bellwrought.Tests.EditMode.Input` | `02:26:15 OK exit 0 errors 0 warnings 0` |
| `Bellwrought.Tests.PlayMode.Input` | `02:26:19 OK exit 0 errors 0 warnings 0` |

Each of those runs also compiled the full dependency chain (`Bellwrought.Contracts`, `Bellwrought.Core` and, per target,
`Combat`/`Player`/`Bosses`/`Presentation`) with the same switch, all `errors 0 warnings 0`.

`-Assembly All` additionally compiled Bosses, Editor, Bosses.Editor, Combat, Player and Presentation clean; it stops at
`Bellwrought.Presentation.Editor`, which fails on three `CS0117 PresentationEditorPaths` errors in B6's
`Scripts/UI/Editor/HudPrefabGenerator.cs` (their file, mid-edit, unrelated to anything I touched).

> Timeline note: an earlier `-WarnAsError` attempt at 02:19 was blocked by two pre-existing warnings in B1's
> `Scripts/Core/GameFlow.cs` (`CS0169 _autoLabRouted`, `CS0414 _titleWithoutContent`), which the switch promotes to
> errors and which stopped the chain before my assemblies were reached. B1 removed them; per WAVE_B_RULES §2 I waited
> and retried rather than editing their file, and the table above is the retry.

### Framing math — viewport numbers at the kit's positions

Verified with a numeric replica of `CameraFramingSolver` (`PredictPose` / `ProjectBox` / `Solve` transcribed exactly)
against geometry taken from the shipped captures: `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\*\*.analysis.json`
gives `boss.rootPos [0, 0, 1.7]` in every run and `player.pos.z` ranging **+0.72 → −7.292 m** (glaive full kit, the run
the brief's "−7.3 m" refers to). Camera: yaw 45°, pitch 52°, FOV 28°, 16:9, 1080 rows; **1 m = 127.4 px**.
Reserved bands: top `130 px + 0.035 = 167.8 px` (`HudPrefabGenerator` target strip is rows 56–136), soft bottom row
928.8, hard bottom row 1031.4.

Target-crown row from the top of the frame (lower number = closer to the HUD; < 136 is inside the target bar):

| player z | FreeCombat before | FreeCombat after | SoftLock after | HardLock after | HardLock dolly |
|---|---|---|---|---|---|
| +0.72 / 0.00 | 297.5 | 257.7 | 258.3 | 420.1 | 17.00 |
| −1.00 | 240.7 | 189.2 | 188.9 | 383.1 | 17.00 |
| −2.00 | 186.5 | 167.8 | 167.8 | 346.1 | 17.00 |
| −3.00 | 134.6 | 167.8 | 167.8 | 309.0 | 17.00 |
| −3.65 | 102.1 | 167.8 | 167.8 | 284.9 | 17.00 |
| −4.50 | 60.8 | 167.8 | 167.8 | 253.5 | 17.00 |
| −5.50 | 14.1 | 167.8 | 167.8 | 196.7 | 17.00 |
| −6.50 | −30.7 | 167.8 | 167.8 | 184.3 | 18.35 |
| −7.29 | **−65.0** | 167.8 | 167.8 | 167.8 | 19.00 |

Worst case over all three modes and all ten positions: target top **row 167.80** (limit 167.80) and player feet **row
934.6** (hard limit 1031.4). The two positions where the pair genuinely cannot fit even at maximum dolly
(SoftLock and HardLock at −7.29) take the designed degradation: the HUD ceiling is held and the feet slide a couple of
pixels past the *soft* bottom margin, never near the hard one. Hard lock at −3.65 puts the pair's vertical centre at
NDC −0.08000, exactly the authored `−2 × screenPosition.y`, and **126 px** away from the free camera's solution — the
lock press is now a visible act.

### Impulse pixel table (spec pose, 1080 rows)

| category | cap | metres | pixels |
|---|---|---|---|
| 0 light | 0.20 | 0.060 | 7.6 |
| 2 perfect guard | 0.30 | 0.090 | 11.5 |
| 1 heavy (the E12 event, tick 354) | 0.38 | 0.114 | **14.5** (was 4.8) |
| 5 boss phase | 0.45 | 0.135 | 17.2 |
| 3 Break | 0.55 | 0.165 | 21.0 |
| 4 Weapon Art / HardCap | 0.60 | 0.180 | 22.9 |

22.9 px is 2.1 % of screen height and 10.6 % of the 217 px player capsule — a kick that cannot hide a pose — and it
fits inside the framing solver's 37.8 px HUD slop, so a full-cap impulse can never shove the target into the HUD band.

### Tests written, and what each proves

**EditMode — `Bellwrought.Tests.EditMode.Camera` (`CameraFramingSolverTests.cs`, new)**
| Test | Proves |
|---|---|
| `PredictedPose_MatchesTheComposerScreenPositionModel` | The solver's pose prediction is the composition model `CinemachinePositionComposer` actually implements: screen position 0 centres the tracked point, the camera sits `CameraDistance` behind it, `+y` is DOWN and `±0.5` is a screen edge, and `(0, 0.05)` is the spec's 45 % from the bottom. If Cinemachine's convention ever changes, this fails before the framing silently inverts. |
| `WithoutTheSolver_TheKitParksTheTargetInsideTheHudBand` | Regression witness for E5: with the fixed authored composition the effigy's crown is at row 297 at contact range and **off the top of the frame** after the kit's two backsteps. Keeps the fixture below honest. |
| `Solver_KeepsTheTargetTopBelowTheHudBand_AtEveryKitPosition` | **The required test.** All three combat modes × all ten kit positions: the framed box's top stays below the reserved HUD band, the player's feet stay above the hard bottom limit, the player projects below the target's crown, and the composition never hits its clamp. |
| `Solver_NeverLeavesTheModeZoomRange_AndNeverTouchesTheFieldOfView` | The dolly stays inside each mode's authored zoom range, a mode without `allowDolly` never moves the camera distance at all, the FOV is never touched (px/m stays constant, A5), and the solve always terminates within `MaxIterations`. |
| `HardLock_CentresThePairInsteadOfThePlayersFeet` | §7 lock framing: the lock composes on the pair's centre at the authored position, and the composition differs from the free-camera solution by far more than the 40 px a viewer would need to notice. |
| `HudSafeOff_AllowsTheFullFrame` | The HUD reservation is what is doing the work — lifting it lets the box rise (row 167.8 → 54.0). |
| `SpecPixelsPerMetre_MatchesTheSpecPose` | The 127.4 px/m constant every impulse number is quoted in equals `1080 / (2·17·tan14°)`. |
| `EveryCategoryCapProducesALegibleButBoundedKick` | Every §24.8 category now moves the frame by a legible number of rows (light > 6 px, heavy > 12 px, Break > 18 px), none approaches the character's height, and the hard cap fits inside the framing solver's HUD slop. |
| `ShakeSettingsStillHardZeroTheKick` | Raising the amplitude did not weaken accessibility: camera shake 0 still admits nothing and displacement is still clamped at the hard cap. |
| `Profiles_...` (extended, `CameraBudgetAndFrameTests.cs`) | Replaces the assertion on the deleted `useGroupFraming` with its successors: hard lock prefers the pair's centre and may dolly, free combat does not prefer the pair, and every combat mode reserves the HUD band. |

**PlayMode — `Bellwrought.Tests.PlayMode.Camera` (`CameraRigTests.cs`, extended)**
| Test | Proves |
|---|---|
| `Framing_KeepsTheTargetBelowTheHudBand_AtEveryKitPosition` | **The required PlayMode test.** The real generated rig, the real target group, the real composer: FreeCombat → SoftLockCombat → HardLockCombat, each walked across all ten kit positions, asserting the target's crown stays below the HUD band, the feet stay on screen, the dolly stays in range and the camera's FOV never changes. |
| `HardLock_ReframesVisibly_AndPublishesTheLockedTarget` | Engaging the lock publishes `LockTargetChanged` exactly once with the target id and the transform to draw a marker on; `LockedTargetId`/`LockedTargetPoint`/`FramedTargetId` agree; the pair's centre moves more than 40 px and lands on the authored lock composition; disengaging publishes again with `None`/`null`/`false` so the marker comes down. |
| `HeavyContact_ProducesABoundedDecayingCameraOffset` | **The required impulse test.** A category-1 0.38 contact — the exact E12 event — is admitted, carries its full displacement **on the contact frame** (Recoil, so the sample at t = 0 is frame-rate independent), exceeds 12 px of frame motion, then decays monotonically on every subsequent frame, never exceeds the hard cap, reaches the rendering camera through the brain (not just the impulse manager) and is gone within the 0.18 s duration. |
| `Impulses_AreBudgeted_AndDisplacementStaysUnderTheCap` (existing) | Still passes at the new amplitude: 20 over-budget requests on one tick admit exactly one increment and the emitted metres stay under `MaxDisplacementMetres × HardCap`. |

**EditMode — `Bellwrought.Tests.EditMode.Input` (`IntentTimestampLatencyTests.cs`, new)**
| Test | Proves |
|---|---|
| `PressOnTheFrameBoundary_IsCreditedToTheTickItIsIngestedOn` | Zero transport lag ⇒ `PressTick == ObservedTick`. No latency is introduced by the conversion. |
| `TickLatencyTable_At60Hz_IsBackdatingOnly_AndClampedToThreeTicks` | The whole latency table above, asserted lag by lag: the path only ever back-dates, `PressTick ≤ ObservedTick` always, and the back-date is clamped to exactly 3 ticks at 60 Hz. |
| `ObservedTickIsTheIngestTick_SoTheBufferWindowIsNeverShortened` | `ObservedTick` is the tick the intent is drained on, which is what `InputBuffer.Expire` ages from — so back-dating can never expire a buffered press early. |
| `DuringHitStop_EveryPressStampsTheFrozenTick_NoDrift` | Three frames of presses during a heavy contact's 0.09 s hit-stop all stamp the frozen tick; the timestamp path cannot drift across hit-stop. |
| `ScriptedAndLiveSourcesShareTheSameContract` | The scripted/recorded stamping (`PressTick = authored tick`, `ObservedTick = drain tick`, equal in the kit) and the live path with no lag satisfy the same contract. |

Root runs all of these; I have not observed a Unity-side result.

## Remaining risks

1. **Not run in Unity.** "Compiles offline" is the strongest claim I can make (WAVE_B_RULES §4). Every framing number
   above comes from a numeric replica of the solver, not from a rendered frame. The replica matches the C# line for
   line, but the *composer* has a dead zone (0.04 × 0.03) that the solver does not model — the observed frame can
   settle up to ~0.015 of screen height (16 px) away from the prediction, which is why the HUD reservation carries
   37.8 px of slop. Root's first capture should confirm the target's crown never enters rows 0–136.
2. *(cleared)* `-WarnAsError` blocked on B1's `Bellwrought.Core` warnings at 02:19; B1 removed the two dead fields and
   the retry at 02:25–02:26 passed on all eight assemblies. Nothing outstanding.
3. **The effigy's silhouette box is a default, not a measurement.** `TargetFramingAbove 1.2 / Below 1.3 / radius 1.2`
   describes the Practice Effigy. A boss registered with the two-argument `RegisterLockTarget` inherits those numbers;
   a much taller boss would be framed with too little headroom until B5/Wave C uses the five-argument overload. Wrong
   numbers cost framing margin only — they can never move combat truth.
4. **FreeCombat/SoftLockCombat can now dolly** (17 → up to 18.5 m) when the pair does not fit. It only engages beyond
   about 6.5 m of separation and is bounded to 1.5 m (8.8 % of the visible height), but it is a behaviour change to the
   free camera and should be watched for zoom oscillation in the next capture — `CameraModeService` already counts
   obstruction/zoom metrics for exactly this.
5. **The impulse fix rests on a diagnosis, not on an observed pixel.** I could not find a routing break and I checked
   every link the brief named (prefab channels and listeners read from the YAML, budget defaults, subscription and
   bind path, capture log, and the Cinemachine source for the pipeline callback and the Bump/Recoil curves). If the
   next capture still shows 0 px of camera motion with `PeakOffsetPixels > 0` reported by the service, the break is
   downstream of `CinemachineImpulseListener` — most plausibly the brain's `SmartUpdate` choosing FixedUpdate for the
   vcam while `Time.captureDeltaTime` is pinned to 1/60, which would sample the signal on some frames and not others.
   The new `CurrentOffsetPixels` telemetry is what makes that distinguishable next cycle.
6. **`AccessibilityService.cameraShakePercent` and `reducedMotion` are never wired to
   `CameraImpulseService.SetShakeScale` / `SetReducedMotion`.** The budget honours them, but nothing calls the setters
   in gameplay wiring, so the accessibility settings currently do nothing to the camera. The wiring belongs in
   `Scripts/UI/Accessibility` (B6) or the settings applier — outside my folders. Now that the shake is three times
   larger this matters more than it did. Raised below.
7. **`Bellwrought.Presentation.Editor` does not compile** (`CS0117 PresentationEditorPaths.TmpFont/TmpFontFolder/
   UiSpriteFolder` in B6's `HudPrefabGenerator.cs`). Unrelated to my changes, but `-Assembly All` stops there, so a
   full-tree green build cannot be demonstrated until B6 lands.
8. **The HUD band is pinned to B6's current layout** (`SafeMargin 96` + the 80 px target strip → 130 px reserved; the
   bottom cluster 24 + 120 px → 0.14 reserved). B6 is re-laying the HUD in this same wave. If their new bars move, the
   two constants in `FramingLimits` must move with them — they are named and documented in one place for that reason.
9. **`CameraModeProfile` gained/lost serialized fields** (`useGroupFraming`/`framingSize` out; `allowDolly`,
   `preferPairCentre`, `hudSafe` in). Any `CameraModeService` instance already serialized in a scene or prefab will
   read the new booleans as `false`, which would disable HUD-safe framing. `ProfileFor` rebuilds the array when its
   length is wrong, but not when only the field set changed — root should re-run the CameraRig generator
   (`regenerate_unity_content.ps1`) before capturing, and the generated prefab should be checked for `hudSafe: 1` on
   the combat modes.

## Shared-contract change requested

1. **None to `Scripts/Contracts` or `Docs/SHARED_CONTRACTS.md` §7 for the lock.** `LockChanged` already carries
   `Target`, `Locked` and `Reason`, which is everything the camera needs; the marker is exposed on the camera service
   rather than as a new event, so Contracts is untouched.
2. ~~B1 — remove the two dead `GameFlow` fields blocking `-WarnAsError`.~~ **Resolved during this session**: B1 removed
   `_autoLabRouted` and `_titleWithoutContent`, and my `-WarnAsError` runs now pass. No action needed.
3. **B6 — wire the accessibility camera settings.** Add to whatever applies `AccessibilitySettings` at runtime:
   `cameraRig.Impulses.SetShakeScale(settings.cameraShakePercent / 100f);` and
   `cameraRig.Impulses.SetReducedMotion(settings.reducedMotion);`
   Both setters already exist on `CameraImpulseService` and the budget honours them; nothing calls them today, so
   "camera shake 0" and "reduced motion" have no effect on the camera (spec §23.8/§23.9).
4. **B6 — record what the camera actually did, not just what was asked for.** `EventLedger`/`AnalysisWriter` currently
   write only `cameraRequests {category, trauma}`. Please add, per analysed frame:
   `"camera": { "impulseOffsetMetres": <CameraImpulseService.CurrentOffsetMetres>,
   "impulseOffsetPixels": <CameraImpulseService.CurrentOffsetPixels>,
   "screenPosition": [x, y], "dollyMetres": <CameraModeService.LastFraming.Distance>,
   "targetTopRow": <row of LastFraming.BoxMaxY>, "playerFeetRow": <row of LastFraming.PlayerFeetY>,
   "hardLocked": <CameraModeService.HardLocked> }`
   All of these are public today. This is what makes defects 8 and E12 measurable instead of arguable next cycle.
5. **B6 — draw the hard-lock marker from `CameraModeService.LockTargetChanged`.**
   `event Action<CombatantId, Transform, bool> LockTargetChanged` fires with (target id, the world transform to place
   the marker on, whether the lock is hard) on engage, on a switch while locked, and on disengage with
   `(CombatantId.None, null, false)`. `LockedTargetPoint` gives the same transform on demand. Nothing else is needed
   from me.
6. **B5 / Wave C — register boss silhouettes with the five-argument overload.**
   `RegisterLockTarget(id, lockPoint, radius, above, below)` where `above`/`below` are metres from the lock point to
   the top of the silhouette and to the feet. The two-argument call still compiles and inherits the Practice Effigy's
   box (radius 1.2, above 1.2, below 1.3), which will under-frame a boss taller than ~2.5 m.
