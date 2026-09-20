# Wave D — "Let me actually fight the bosses"

Opened 2026-09-20 from a play session on build `b8f7d6c`. Three defects reported by Joel, all three
root-caused against primary evidence (the player log from that session, the scene files, and the build
report) before any of this was written. This is the scope, the spec and the execution plan.

Fencepost 2 stays ACTIVE. This wave does not widen it; it makes the fencepost's own conditions
reachable, because two of them ("beatable with each of the three weapons", "each clear is on film")
are impossible today for the reason in D-1 below.

---

## 1. What is actually wrong

### D-1 (P0) The arena is geometry with nobody home — this is the grey screen

**Evidence — Joel's own session**, `Player.log` under `AppData/LocalLow/Phoenix Feather Studios/BELLWROUGHT/`:

```
133: [Hub] wired (Bootstrap driver, 16 stations, warnings 0)
158: [Scene] ready Hub (Hub)
170: [Hub] return plinth -> Morrowfang
185: [Scene] unloaded Hub
197: [Scene] ready Morrowfang (Arena)
     <silence until shutdown>
```

No exception. No "cannot load scene". The scene loaded and activated cleanly. It then did nothing,
because **nothing in the game calls the arena's wiring handshake.**

`MorrowfangArenaRoot` publishes `Bind / SetPlayer / SetCamera / SetAttemptStats / RegisterWithSave /
BeginFight / RetryAttempt`. A grep of the whole tree finds callers in **PlayMode tests only**. Its own
generator says so in a header comment: the scene deliberately contains no player, no HUD, no input rig,
no audio, no driver, and exposes the handshake "as the entire handshake". The handshake was designed and
never implemented on the calling side.

Mechanically, the grey:

1. `CameraModeService.Apply` runs only via `SetContext` or `SetPlayerVisualRoot`. Neither is called.
2. `Apply` is what sets `cam.Priority` / `cam.enabled` — so **no CinemachineCamera is ever live**.
3. A `CinemachineBrain` with no live vcam leaves the output camera where the generator parked the rig:
   `rig.transform.position = Vector3.zero` — at floor height, identity rotation.
4. The floor is the darkest authored material in the project (`StoneBase 0x4C4944`). A camera at origin
   at floor level fills the frame with flat dark stone.

Also true in that scene: no player object, no `AudioListener`, no Canvas, `BossEncounter.Begin()` never
called. And the Hub — which held the only working camera, player, input rig and HUD — was unloaded first.

Corroborating defects found on the way:

- `ProjectSettings/EditorBuildSettings.asset` has been reduced to **Bootstrap only**; Hub, Morrowfang,
  CombatLab and CaptureStage are absent. `EditorSceneListGenerator` has not run since the scenes were
  generated. This did not cause the player's grey screen (profile builds carry their own scene list) but
  it breaks Editor play mode and must be repaired.
- `HubInteractor` picks the nearest station by planar radius with **no facing check**, which is why the
  log records the Return Plinth answering when Joel believed he was at a Warden Door.

### D-2 (P0) Escape does nothing — the last link is missing, not the system

The whole pause backend exists and is covered by PlayMode tests. `CombatClock.SetPaused`,
`SimulationDriver.ApplyPause` (`Time.timeScale = 0`, tick accumulator contributes 0 so there is no
catch-up burst on resume), the audio Pause snapshot, input gating, and `DiagnosticsOverlay` already
prints "PAUSED".

What is missing is one call. `Esc` → `Gameplay/Pause` → `InputSystemSource` → `InputBuffer.PausePressed`
— and `PausePressed` has exactly three references in the project: its declaration, its write, and its
clear. **Nothing reads it.** `IGameFlow.TogglePause()` has zero runtime callers.

There is no UI screen, screen stack or focus navigation anywhere in the project. That part is net-new.

Two traps to respect:

- **Pause must not be driven from the tick buffer.** At `timeScale 0` no ticks run, so a tick-read flag
  could never un-pause. It must be driven off-tick, which `InputSystemSource` already permits — Pause is
  explicitly exempt from the gameplay-enabled gate.
- **`Esc` is double-bound** (`Gameplay/Pause` and `UI/Cancel`) and both maps are enabled simultaneously
  for the whole session. Action maps are never swapped, and there is a documented reason: disabling an
  action while its control is held leaves a stale press cache and swallows the first press after unpause
  (verified in PlayMode, 2026-09-05). Do not "fix" this by swapping maps.

### D-3 (P0) The camera cannot see the room it is in

Hub profile: yaw 45°, pitch 52°, distance 19 m, FOV 32°, `allowDolly = false`, zoom band 18–20 m. That
frames a ground patch of roughly **19.4 m wide × 14.6 m deep** inside a **28 m** cloister, and the
HUD-safe solver reserves ~29% of screen height, so the usable window is smaller still.

The Warden Doors sit at radius **13.2 m**. From dead centre the frame reaches **8.9 m** outward. **No
Warden Door is ever on screen unless you walk to it** — 4.3 m past the top edge. That is exactly the
"signs are out of view oddly" report, and it is arithmetic, not opinion.

Compounding:

- `CM_Hub` is built **without a `CinemachineDeoccluder`** while `CM_Arena` gets one, so the Hub profile's
  `collision = true` is a silent no-op. At the near-arc doors the camera ray crosses the 3.6 m wall at
  ~2.25 m height — **the camera looks through solid wall.**
- Station plaques are world-space TMP leaned at `Euler(-55°, propYaw, 0)` with no billboarding. On the
  far arc they read face-on (dot 0.999); on the near south-west arc they foreshorten to **~29% height**.
- **There are no camera input actions at all** — no Look, Orbit, Rotate or Zoom exists in the action
  asset. Meanwhile `SettingsData.camera` advertises `mouseSensitivity`, `controllerSensitivityX/Y`,
  `invertX/Y` and `autoRecenter` — every one of them wired to nothing but a plaque that prints it.
- `CameraContext.Arena` is never set by any runtime code, so `CM_Arena` and its deoccluder are dead.
- `MorrowfangArenaSceneGenerator` mutates the **shared prefab** combat profiles, leaking its zoom band
  into every scene that instantiates the rig.

### D-4 (P1) `E` is triple-bound and double-dispatches today

`<Keyboard>/e` resolves to `Gameplay/WeaponArt`, `Gameplay/Interact` and `UI/TabRight`. The pair is
whitelisted in `InputActionNames.AllowedSharedPairs` on the stated premise that "WeaponArt is
combat-only, Interact is hub-only". **No such context gating exists in the shipped code.** Both are in
`IntentActions` and both are subscribed unconditionally, so one press enqueues both intents in every
scene. Away from a station, `InteractAllowed` is false and `E` fires the **Weapon Art in the hub**,
spending a full Toll meter. At a station, Interact wins but the buffered Art can still fire when
locomotion resumes.

### D-5 (P1) Settings are a model with no effect, in three disconnected stores

`SettingsData` fully specifies display, camera, controls, audio and accessibility, with `ClampRanges()`
giving every legal range, and `SettingsService` has versioned atomic JSON, migration, and a staged
apply/revert flow. **`SettingsChanged` has zero subscribers.** Editing `settings.json` changes nothing in
a running game. Three stores duplicate each other: `Core.SettingsData`, `Input.ControlsSettings`
(persisted separately, header says "until B1's SettingsService takes ownership"), and
`Presentation.AccessibilitySettings` (whose `AttachStore` is never called).

`SettingsAlcove` in the hub already says the quiet part in its own status line: `"READ-ONLY (the editable
menu screen is not built yet)."`

### D-6 (P2) No Title scene exists, so "Quit to Title" is a soft-lock

`ScenePaths.Title` points at a file that is never generated. `GameFlow` handles the absence gracefully
and auto-routes Development builds to the Hub. But `CanPause` is false in Title, so a menu button that
went there would strand the player with no camera, no content and no way back.

Also: there is **no fade or loading curtain at all**. Nothing subscribes to `SceneFlowKind.FadeBegin`.
Every transition is a hard cut to whatever the next scene renders.

---

## 2. Decisions taken (Joel, 2026-09-20)

- **O-D1 Camera control: orbit with auto-recenter in combat.** Free orbit and zoom in the hub; in a
  fight, manual yaw up to a bounded offset that eases back behind the player. The authored 2.5D angle
  still governs, which matters because Morrowfang's brain gates attacks on an off-screen check and the
  contact-evidence pipeline assumes the fixed framing. Both must be re-validated after the change, not
  assumed.
- **O-D2 Cadence: ship a build the moment the fight works.** Build 1 goes out after D1/D2/D5 land, ahead
  of the rest.

## 3. Shared contracts fixed now, so lanes cannot disagree

New assembly **`Bellwrought.Arena`** at `Scripts/Arena/`. The arena composition root cannot live in a
boss assembly — SHARED_CONTRACTS §9 forbids the Bosses assembly from referencing Player, Input or
Camera, and that rule is correct. `Bellwrought.Arena` mirrors `Bellwrought.Hub`'s reference set and
belongs in the Release scene list.

New Gameplay actions, names fixed here, **bindings decided by the D5 owner with evidence**:
`CameraOrbit` (Vector2), `CameraZoom` (Axis), `CameraRecenter` (Button). The pad's right stick is already
`Aim`; that conflict is real and is D5's to resolve from the actual consumers of `Aim`, not to be guessed
at. Requirement: orbit, zoom and recenter must all be reachable on both keyboard/mouse and pad without
breaking aim or target-switch.

Camera service surface consumed by the input lane: `SetOrbit(float yawOffsetDegrees)`,
`SetZoomBias(float)`, `Recenter()`.

`E` is **Interact only**. WeaponArt gets its own binding and its own HUD prompt glyph. `Esc` produces
**exactly one** pause toggle.

### File ownership — no two lanes touch the same file

| Lane | Owns |
|---|---|
| D1 Arena | `Scripts/Arena/**`, `Scripts/Bosses/Morrowfang/Editor/MorrowfangArenaSceneGenerator.cs`, `Scripts/Bosses/Morrowfang/MorrowfangArenaRoot.cs`, `Tests/PlayMode/Arena/**`, `ProjectSettings/EditorBuildSettings.asset` |
| D2 Menu | `Scripts/UI/Menus/**`, `Scripts/UI/Editor/*Menu*`, `Scripts/Editor/BootstrapSceneGenerator.cs`, `Scripts/Core/GameFlow.cs`, `Scripts/UI/Transition/**`, `Tests/**/Menus/**` |
| D3 Settings | `Scripts/Core/Save/**`, `Scripts/UI/Accessibility/**`, `Scripts/UI/Settings/**`, `Scripts/Input/ControlsSettings.cs`, `Scripts/Hub/SettingsAlcove.cs` |
| D4 Camera | `Scripts/Camera/**`, `Scripts/Hub/Editor/HubSceneGenerator.cs`, `Scripts/Hub/StationPlaque.cs` |
| D5 Input | `Input/Bellwrought.inputactions`, `Scripts/Input/**` except `ControlsSettings.cs`, `Scripts/Hub/HubInteractor.cs`, `Scripts/Hub/HubStation.cs`, `Scripts/Player/InputBuffer.cs` |

Anything outside your list: request it in the Shared-contract change section of your report. Do not edit it.

---

## 4. The work

### D1 — Make the fight exist (P0, unblocks the fencepost)

1. `ArenaSceneRoot` in the new `Bellwrought.Arena` assembly, modelled line-for-line on `HubSceneRoot`:
   `[DefaultExecutionOrder(-2000)]`, resolve the driver from `GameFlow.Current.Driver` with the same
   standalone fallback, bind CombatWorld, camera rig with **`CameraContext.Arena`**, input rig, player,
   HUD, AudioListener, then `MorrowfangArenaRoot.Bind / SetPlayer / SetCamera / RegisterWithSave`. Copy
   the two-pass shape (`BindEarly` + `TryWireLate` once `PlayerController.IsBuilt`) — the deferred pass
   exists because `PlayerController.Start` has not run at `Awake`.
2. Generator instantiates `TheUnfinished`, `InputRig` and `Hud` into the arena scene (CameraRig is
   already there). Spawn the player on `anchor_entrance_south`.
3. Fight start at the threshold, not on bind (`beginOnBind` stays false for real play).
4. **Death and victory must not dead-end.** Death → retry via the existing `RetryAttempt` (in place, no
   scene reload, under 5 s — a fencepost condition). Victory → record the clear, return to hub.
5. Repair `EditorBuildSettings.asset` by running `EditorSceneListGenerator`.
6. PlayMode test: Bootstrap → Hub → interact Morrowfang door → arena; assert player built, a live vcam,
   encounter begun, HUD present, zero exceptions.

### D2 — Escape menu (P0)

1. Minimal screen stack hosted in **Bootstrap**, which is never unloaded, so one pause menu serves every
   scene instead of three generators each duplicating it. Bootstrap already owns the project's single
   EventSystem. Canvas `sortingOrder` must exceed the HUD's 10.
2. `Esc` → `GameFlow.Current.TogglePause()`, driven **off-tick**.
3. Screen: Resume · Settings · Return to Hub · Quit to Title · Quit to Desktop. Keyboard and pad focus
   navigation. Confirm before leaving a fight in progress.
4. **Every timer, tween and coroutine in menu code uses unscaled time.** At `timeScale 0` scaled time is
   frozen; this is the one genuine trap in the whole lane.
5. Generate a minimal real **Title** scene so Quit to Title is not a soft-lock, and a **fade curtain**
   subscribing to `SceneFlowKind.FadeBegin` / `FadeEnd` so transitions stop being hard cuts to grey.

### D3 — Settings that actually do something (P1, after D2 publishes the stack)

1. Subscribe to `SettingsChanged` and **apply** display, audio, camera and accessibility.
2. Make `SettingsService` the single owner: call `AccessibilityService.AttachStore`, bridge
   `ControlsSettings`. Delete the duplication rather than syncing it.
3. Settings screen driven off `ClampRanges()` so the UI cannot offer an illegal value.
4. Staged display apply/revert with an **unscaled** revert timeout — otherwise a bad resolution is
   unrecoverable.
5. `SettingsAlcove` stops advertising READ-ONLY and opens the screen.

### D4 — Camera (P0 framing, P1 orbit)

**Framing first, and land it first** — it needs nothing from other lanes:

1. Hub `allowDolly = true` with a zoom band wide enough that the Warden Doors at 13.2 m are on screen
   from the cloister centre. Solve it, do not guess: the existing `CameraFramingSolver` is pure maths,
   already unit-tested, and takes up to three subjects.
2. Add a `CinemachineDeoccluder` to `CM_Hub` so `collision = true` stops being a no-op.
3. Plaque legibility on the near arc — billboard or re-lean. Measure the result, do not eyeball it.
4. Stop `MorrowfangArenaSceneGenerator` mutating shared prefab profiles (coordinate with D1, who owns
   that file — publish the change you need, do not edit it).

**Then orbit**: `SetOrbit` / `SetZoomBias` / `Recenter`, free in the hub, bounded with auto-recenter in
combat per O-D1. `SettingsData.camera.autoRecenter`, `invertX/Y` and the sensitivities finally get a
consumer. **Re-validate** the boss's off-screen attack gate and the contact-evidence pipeline afterwards.

### D5 — Input and interaction hygiene (P0, everyone waits on the asset)

1. `E` = Interact only. Re-home WeaponArt; remove the false `AllowedSharedPairs` justification rather than
   leaving a comment that is not true.
2. Exactly one pause toggle from `Esc`. Do not solve it by swapping action maps.
3. Add `CameraOrbit` / `CameraZoom` / `CameraRecenter` and resolve the right-stick conflict with `Aim`
   from evidence about who actually consumes `Aim`.
4. `HubInteractor`: add a facing test so the station you are looking at is the one that answers, and
   surface which station is selected. This is why the plinth answered instead of the door.
5. Update `Docs/PLAYING.md` — it currently claims `Esc` pauses and `Tab` opens records. `Tab` has no
   subscriber at all.

---

## 5. Verification — what counts as done

A subagent report is not evidence. Root verifies all of it.

- `Tools/compile_offline.ps1` clean, warnings-as-errors.
- EditMode and PlayMode suites green, with the new tests in D1 and D2 present and meaningful.
- `Tools/regenerate_unity_content.ps1` with zero generator errors, and `EditorBuildSettings.asset`
  carrying all five scenes again.
- Development build exits 0 and smokes with **0 exceptions, 0 errors**.
- **Screenshots**, because the camera complaint is visual and arithmetic is not proof of legibility: the
  cloister framed from the centre with all six Warden Doors and their plaques readable, and the arena on
  entry with the player, boss and HUD present.
- A scripted run that enters the arena, lands hits on Morrowfang and takes damage, proving the fight
  actually runs rather than merely rendering.

Explicitly **not** claimed by this wave, and to be stated plainly when it ships: pad feel, whether the
orbit range is the right range, and whether Morrowfang is fun. Those need Joel at the keyboard.

## 6. Risks this wave is allowed to leave open

R-028 (light-attack contact precedes outcome by 13–35 ticks), R-029 (Thorn Glaive blade unreachable),
R-030 (OFL notices absent from player builds), R-031 (Maul Break multiplier), R-032 (balance model
assumptions refuted by telemetry) stay open and tracked. Widening scope does not close them.

New risks opened here: **R-033** camera orbit may invalidate the boss off-screen gate and the contact
evidence pipeline — both must be re-measured, not assumed. **R-034** `EditorBuildSettings.asset` drifted
from `ScenePaths` silently and nothing caught it; the gate script should assert it.
