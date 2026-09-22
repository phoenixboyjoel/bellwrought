# AUDIT — the feedback chain of one landed player hit (H-A3)

Read-only audit. Scope: **what the player perceives** at the moment a player attack lands on Morrowfang and for the
half-second after. Frame data, cancel windows, hit-stop *duration policy* and hyperarmor belong to H-A1 and are cited
here only where they change what is seen or heard.

Commit at audit time: `bb49f1f` (Wave G). Nothing in the repo was modified except this file.

Two empirical artifacts carried this audit past code reading, and both are cited throughout:

* **LAB** — `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_dd3b610_qacapture\player-vigil-full-kit_t01.analysis.json`
  (commit `dd3b610`, 2026-09-06). 11 **player** hits on the Practice Effigy with the full per-frame audio / VFX /
  camera / hit-stop cue log. This is the only artifact in existence that records a player hit *landing*.
* **ARENA** — `Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-21_bb49f1f-wt_attackid-evidence\morrowfang-phase1-all-attacks.analysis.json`
  (HEAD working tree, 2026-09-21). Proves the shipped arena's presentation binders **do** subscribe and fire. All 10 of
  its hits are Morrowfang → player; the player is scripted `idle`
  (`Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs:197`).

---

## 1. The chain

One `vigil.light1` ("Opening Measure", 22 health / 18 Break, hitStop 0.04 s, impulse 0.14, category 0, InterruptClass
`Light` — `Assets/Bellwrought/Data/Weapons/attacks.json`) landing Blade-band on Morrowfang's **head** hurtbox
(surface `Flesh`, `Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangTuning.cs:101`). Tick `Tc` = the tick
`HitDetection` emits the request. One 60 Hz tick = 16.67 ms.

Phase order inside a tick is fixed: `InputIngest → PlayerState → BossBrains → Motors → HitDetection → CombatResolver →
Resources → EventBus.Flush` (`Scripts/Core/SimulationPhase.cs:11-19`, `Scripts/Core/SimulationDriver.cs:208-221`).
`EventBus.Publish` only enqueues (`Scripts/Core/EventBus.cs:65-71`); `Flush()` delivers **every** queued event of
**every** type in global publish order (`Scripts/Core/EventBus.cs:77-95`). So every line below marked *(flush)*
happens in the same `Flush()` at the end of tick `Tc`, in exactly this order.

| t | What happens | Where |
|---|---|---|
| `Tc − 13` | Player enters `Light1`. `PlayerStateChanged` → **swing whoosh** `weapon.vigil.swing_light` at the player's sim position, intensity 0.8. The whoosh is keyed on the state, not on the hit; it plays on a whiff too. | `Scripts/UI/Audio/CombatAudioBinder.cs:259-270` |
| `Tc` phase 4 | `HitDetection` sweeps the baked weapon capsule, picks the best hurtbox, fills `HitRequest` with zone / surface / band / point / normal. | `Scripts/Combat/HitDetection.cs:340-361` |
| `Tc` phase 5 | `CombatResolver.Resolve`: validity → team → uniqueness → `ArenaSolid` linecast → invulnerability → post-hit protection. Morrowfang implements no `IGuardSource`, **nothing in the project implements `IBossGuard`**, and the 2-tick guardable deferral is `target.Team == Team.Player` only — so a hit on the boss **resolves on the same tick it contacts**. | `Scripts/Combat/CombatResolver.cs:275-355` |
| `Tc` | `HitContact` published. | `CombatResolver.cs:317` |
| `Tc` | `Finalize`: `BossHealth.ApplyHealthDamage` → publishes `HealthChanged`. | `CombatResolver.cs:498`, `Scripts/Bosses/BossHealth.cs:107` |
| `Tc` | `BossHealth.ApplyBreak` → publishes `BreakMeterChanged` (and `BreakOccurred` if the meter trips). | `CombatResolver.cs:512`, `BossHealth.cs:182-186` |
| `Tc` | `ReactionForTarget` → `HasHyperarmorAgainst` returns **true for every interrupt class**, so the reaction is `None`; `BossHealth.ApplyReaction(None)` returns immediately. **The simulation never moves the boss on an ordinary hit, by design.** | `CombatResolver.cs:517-519`, `BossHealth.cs:67`, `BossHealth.cs:137-143` |
| `Tc` | `impulse = min(0.14, ImpulseCapLight 0.20) = 0.14`; `hitStop = min(0.04, MaxHitStop 0.14) = 0.04`. If the hit applied neither health nor Break, **both are zeroed here** and nothing below fires. | `CombatResolver.cs:528-534` |
| `Tc` | `HitLanded` published (point, normal, zone, surface, reaction, severity, hitStop, impulse). | `CombatResolver.cs:535` |
| `Tc` | `_clock.RequestHitStop(0.04, sev)` — applied to the clock **immediately**; `HitStopRequested` published. | `CombatResolver.cs:537,669-674` |
| `Tc` | `CameraImpulseRequested(0.14, normal, category 0)` published. | `CombatResolver.cs:538,676-680` |
| `Tc` | `Feedback(...)` → `PlayerStateMachine.OnOwnAttackOutcome` sets `_landedInState = true`. **Bookkeeping only** — it gates Glaive Art part-chaining and the Art result. For an ordinary attack, connecting changes nothing the player can see. | `CombatResolver.cs:541,663-667`, `Scripts/Player/PlayerStateMachine.cs:1170-1177` |
| `Tc` *(flush)* | `HitContact` → **surface audio** `impact.flesh` at the world contact point, intensity 1.0 (Blade/Head band) else 0.6. | `CombatAudioBinder.cs:156-164` |
| `Tc` *(flush)* | `HitContact` → **VFX** `ContactLight` at the contact point, oriented to the contact normal. | `Scripts/UI/VFX/CombatVfxBinder.cs:78-84` |
| `Tc` *(flush)* | `HealthChanged` → `HudModel.TargetHealth01`, `Version++`. | `Scripts/UI/Hud/HudModel.cs:246-259` |
| `Tc` *(flush)* | `BreakMeterChanged` → `HudModel.TargetBreak01`; `FirstMeaningful` reveals the Break panel. | `HudModel.cs:315-324` |
| `Tc` *(flush)* | `HitLanded` → **gamepad rumble** `LightHit` (low 0.10 / high 0.35, 60 ms real time) for the Vigil. Gamepad only. | `Scripts/Input/InputRig.cs:454-461`, `Scripts/Input/RumbleService.cs:33-38` |
| `Tc` *(flush)* | `HitLanded` → **victim reaction**: masked layer weight set to `WeightFor(Light) = 0.55`, `CrossFadeInFixedTime(hurt_front\|left\|right, 0.04 s, layer 1, 0)`. | `Scripts/UI/Animation/TargetAnimationDriver.cs:347-366` |
| `Tc` *(flush)* | `HitLanded` → audio binder **parks** a body cue (it does not play yet; it is waiting to learn the weight). | `CombatAudioBinder.cs:166-178` |
| `Tc` *(flush)* | `HitLanded` → VFX binder: `ContactHeavy` **only** if `Severity >= Heavy` or the reaction was HeavyStagger/Knockdown. A boss reaction is always `None` and `light1` is `Light`, so **nothing spawns**. | `CombatVfxBinder.cs:85-91` |
| `Tc` *(flush)* | `HitStopRequested` → subscribed only by the QA `EventLedger`. **No presentation subscriber at all.** | `Scripts/Capture/EventLedger.cs:199` |
| `Tc` *(flush)* | `CameraImpulseRequested` → `CameraImpulseService` admits 0.14 trauma and emits a Cinemachine impulse of **0.042 m** (Recoil shape, 0.18 s, screen plane only, channel 1). | `Scripts/Camera/CameraImpulseService.cs:187-191,149-163` |
| `Tc` *(flush)* | `CameraImpulseRequested` → the parked body cue is released with the now-known category 0: **`weapon.vigil.body_light`**, intensity 0.7, stamped with the hit's own tick. | `CombatAudioBinder.cs:187-211` |
| frame after `Tc` | `ConsumeRealDelta` burns 0.04 s of real time into hit-stop before any of it becomes combat time; `Clock.Rate` is 0 for that span. | `Scripts/Core/CombatClock.cs:49,122-135` |
| frames `Tc+1..Tc+2.4` | `animator.speed = clock.Rate = 0` on **both** bodies. `Time.timeScale` is untouched by hit-stop (it is set only for pause), so **audio, VFX and the camera impulse keep running through the freeze**. | `TargetAnimationDriver.cs:200`, `Scripts/Player/PlayerAnimatorDriver.cs:216`, `Scripts/UI/VFX/VfxPoolService.cs:90-94`, `Scripts/Core/SimulationDriver.cs:184` |
| next rendered frame | `HudView.Update` sees `Version` moved and calls `Refresh`: `SetFill(targetHealthFill, TargetHealth01)` — an **instant** `fillAmount` write, no tween, no chip bar. | `Scripts/UI/Hud/HudView.cs:92-100,186,219-223` |
| `Tc` → `Tc+0.18 s` real | Camera recoil decays 1 → 0.39 → 0.10 → 0.014 at t/T = 0 / 0.25 / 0.5 / 0.7. | `CameraImpulseService.cs:58-67` |
| `Tc` → `Tc+19` combat ticks (0.317 s) | Masked recoil plays, eased out over its last 8 ticks. A second hit inside 0.22 s (13 ticks) is **ignored** by the refractory. | `TargetAnimationDriver.cs:356,388-406` |
| `Tc` → `Tc+0.45 s` | `impact.flesh` tail (clip is 0.450 s). `weapon.vigil.body_light` is 0.160 s. | measured, §2 |

Two consequences of that ordering are worth stating plainly:

* **The freeze lands on top of the acknowledgement.** The recoil's cross-fade is 0.04 s and the light hit's freeze is
  0.04 s, and the animator is frozen for the whole blend. On a light hit the boss's head therefore does not begin to
  move until *after* the hit-stop ends.
* **The last thing the player perceives** from a light hit is the tail of `impact.flesh` at about `Tc + 0.45 s`; the
  last thing they *see* is the head returning at `Tc + 0.317 s` of combat time.

---

## 2. Channel inventory

| # | Channel | Verdict | Evidence |
|---|---|---|---|
| 1a | **Impact sound (surface layer)** | **FIRES** | `CombatAudioBinder.cs:156-164` keys `impact.<surface>` off `HitContact`. LAB records `impact.iron` × 11 on 11 hits. Assets are real 48 kHz mono WAVs, 0.450 s, peak −16.0 dBFS, RMS 0.021–0.034 (measured from the files). |
| 1b | **…varies by surface** | **FIRES** | `HitRequest.Surface` is filled from the struck hurtbox (`Scripts/Combat/HitDetection.cs:353`) and reaches `HitContact` (`Scripts/Contracts/CombatEvents.cs:36`). Morrowfang is authored Flesh (head/shoulder/body/haunch), Brass (collar), Iron (forelegs) — `MorrowfangTuning.cs:101-107`. Crude 9-band Goertzel on the v1 clips: flesh ≈ 99 Hz centroid, brass ≈ 262 Hz, iron ≈ 855 Hz — the three surfaces on this boss are genuinely distinct. (flesh/cloth/wax/bone/glass are *not* distinct from each other, but only flesh is on Morrowfang.) |
| 1c | **…varies by weapon** | **FIRES** | Separate `weapon.<w>.body_*` families per weapon id (`CombatAudioBinder.cs:33-35`); LAB shows `weapon.vigil.body_light` × 8. |
| 1d | **…varies by weight** | **FIRES, 3 buckets** | `FlushPendingBody` picks light / heavy / art off `ImpulseCategory` (`CombatAudioBinder.cs:199-211`). Measured: body_light 0.160 s @ −15.0 dBFS (RMS 0.080); body_heavy 0.340 s @ −9.0 dBFS (RMS 0.182); body_art 0.620 s @ −4.0 dBFS (RMS 0.424). Router intensity adds 0.7 / 0.9 / 1.0 → −1.8 / −0.6 / 0 dB (`Scripts/UI/Audio/AudioRouter.cs:240`). |
| 1e | **…varies by damage** | **ABSENT** | Nothing in the audio path reads `HealthDamage`. A 22-damage `vigil.light1` and a 33-damage `vigil.light3` are identical in cue choice and intensity. |
| 1f | **…varies by critical / Break** | **FIRES (Break only)** | `break.burst` on `BreakOccurred` (`CombatAudioBinder.cs:245-248`; measured 1.100 s @ −4.0 dBFS — the loudest combat cue in the game). There is no zone/"critical" audio: `HitLanded.Zone` is never read by the audio binder. |
| 1g | **Swing whoosh, independent of the hit** | **FIRES, 2 buckets** | `CombatAudioBinder.cs:259-274`, keyed on `PlayerStateChanged`. LAB: `swing_light` × 9, `swing_heavy` × 3. Measured: swing_light 0.110 s @ −18.0 dBFS, peak 50 ms in; swing_heavy 0.294 s @ −14.0 dBFS, peak 128 ms in. |
| 1h | **Boss vocal reaction to being hit** | **DOES NOT EXIST** | `BossAudioCue` is published by exactly one class in the project — `Scripts/Bosses/PracticeEffigy/PracticeEffigy.cs:427`. Morrowfang publishes none, ever. No grunt, no bell, no chain rattle on contact. On boss **death** the audio binder changes the mixer snapshot and plays **no cue at all** (`CombatAudioBinder.cs:348-358`). |
| 1i | *(adjacent)* **Morrowfang's own telegraph voices** | **AUTHORED, NEVER LOADED** | All 11 authored cue ids (`Scripts/Bosses/Morrowfang/MorrowfangIds.cs:56-66`) are absent from `Assets/Bellwrought/Audio/AudioCueLibrary.asset` — 0 of 11 present. Every tell falls back to `telegraph.generic` (`CombatAudioBinder.cs:325-333`). ARENA confirms: `telegraph.generic` × 6, zero `morrowfang.cue.*`. Outside my brief, but it means the boss has **no audio identity of any kind** — not on its tells, not on being hit, not on dying. |
| 2 | **Victim reaction — ordinary hit** | **FIRES** | `TargetAnimationDriver.cs:347-366`. Shipped and real: `Prefabs/Bosses/Morrowfang/Morrowfang.prefab:421-427` (`reactionLayer: 1`, three non-zero state hashes, 19 ticks, 0.22 s refractory); `Morrowfang.controller:726-735` (layer "Reaction", Override blending, defaultWeight 0, mask assigned); `Morrowfang_Reaction.mask` (63 transforms, **24 at weight 1** — neck / head / jaw / collar / chain only). Clips are real: `morrowfang_hurt_front/left/right`, 19 ticks each (`Art/Generated/Bosses/morrowfang/clips.json`). Direction chosen from the contact point in the boss's own frame (`TargetAnimationDriver.cs:379-387`). |
| 2b | **Victim reaction — full body** | **AUTHORED, UNREACHABLE BY A PLAYER HIT** | `morrowfang_hurt_heavy` (42 ticks) is mapped to `BossState.Stagger` + `StaggerKind.Impact` (`Scripts/Bosses/Morrowfang/Editor/MorrowfangPrefabGenerator.cs:88`). `StaggerKind.Impact` is produced **only** by `BossStateMachine.NotifyImpact`, whose only two callers are `Scripts/Bosses/Morrowfang/MorrowfangDriver.cs:336` and `:354` — the boss colliding with a **wall** during its own rush/pounce. No player attack can ever produce it. The only player-reachable full-body reaction is Break. |
| 3 | **Hit VFX** | **FIRES** | `CombatVfxBinder.cs:78-91`; `Art/VFX/VfxLibrary.asset` binds all 13 kinds to real prefabs; the arena scene wires the pool (`Scenes/Bosses/Morrowfang.unity:9917-9922`). ContactLight = 10 pale-iron additive particles, 0.06 m, 0.20 s particle life / 0.25 s cue life, plus a 1-particle "flash" system at 4× size for 0.08 s. ContactHeavy = 18 particles, 0.08 m, 0.28 s / 0.35 s (`Scripts/UI/Editor/VfxPrefabGenerator.cs:44-45,160-181`). Spawned at `e.Point` with `e.Normal` — the true world contact point from the hurtbox sweep, not the boss origin. LAB: ContactLight × 11, ContactHeavy × 1. |
| 3b | **Blood / decals / weapon trail** | **DOES NOT EXIST** | No `TrailRenderer`, no decal projector, no blood anywhere in `Scripts/**` or `Art/VFX/**`. `VfxKind` has 13 members and none is a trail or a decal (`Scripts/UI/VFX/VfxKind.cs:5-18`). |
| 3c | **Impact flash on the boss body** | **DOES NOT EXIST** | Nothing writes a `MaterialPropertyBlock`, emission or outline colour on a hit. The D-016 outline (`Scripts/UI/Rendering/OutlineRendererFeature.cs`) is a static silhouette pass, not a hit response. The only "flash" is the 1-particle sub-system inside the contact prefab. |
| 4 | **Camera** | **FIRES** | `CameraImpulseService.cs:187-191`. Rig is correct: source `ImpulseChannel 1`, `ImpulseShape 1` = **Recoil** (CM 3.1.7 enum is `Custom=0, Recoil=1, Bump=2` — verified in `Library/PackageCache/com.unity.cinemachine@f3f96bcb59af/Runtime/Impulse/CinemachineImpulseDefinition.cs:35-47`), `ImpulseDuration 0.18`, `ImpulseType 0` = Uniform (`Prefabs/Camera/CameraRig.prefab:243-256`); three listeners on ChannelMask 1 (CM_Lab / CM_Arena / CM_Hub). Magnitudes below. LAB records trauma 0.14 / 0.17 / 0.30 / 0.34 at the right ticks. |
| 5a | **Boss health bar** | **FIRES, INSTANT** | `HudView.cs:186` → `SetFill` writes `Image.fillAmount` directly (`HudView.cs:219-223`). There is **no chip bar, no ghost bar, no lag, no tween, no colour flash**: `HudModel` has exactly one target-health field (`HudModel.cs:50`) and `HudView` exactly one target-health Image (`HudView.cs:57`). |
| 5b | **Damage dealt, communicated numerically** | **DOES NOT EXIST** | `HitLanded.HealthDamage` has no HUD subscriber. `HudView.cs:1-3` states the policy: "No numeric clutter by default". The only number on screen is the Toll readout. |
| 5c | **Break / posture meter** | **FIRES** | `HudModel.cs:315-324` + `HudView.cs:187-190`. Hidden until the first meaningful Break contribution, then shown; every player attack carries Break damage, so it reveals on hit #1. Prefab wiring confirmed (`Prefabs/UI/Hud.prefab:683-688`). |
| 6 | **Hit confirmation timing** | **MEASURED 0 TICKS (lab, 15 commits stale); NEVER MEASURED ON THE BOSS** | §4. |
| 7 | **Player's own body reacts to connecting** | **DOES NOT EXIST** | `Feedback` → `OnOwnAttackOutcome` sets flags only (`PlayerStateMachine.cs:1170-1177`). `PlayerAnimatorDriver` — the live one, on `Prefabs/Player/TheUnfinished.prefab` — subscribes to nothing hit-related. The follow-through of a swing is frame-identical whether it hit or whiffed. **The single attacker-side cue is hit-stop**: `animator.speed = 0` for 2.4 ticks (light) to 8.4 ticks (Art). That is real and is felt, but it is a global freeze, not a reaction. |
| 7b | *(dead code found)* `Scripts/UI/Animation/PlayerAnimationDriver.cs` | **ABSENT AT RUNTIME** | GUID `88f827f7a4e2b12408d413a2681e4d71` appears in **zero** `.unity` / `.prefab` / `.asset` files. Its own header already says so (`PlayerAnimationDriver.cs:7-14`); confirmed still true at HEAD. |
| 8a | **Killing blow** | **PARTIAL** | `Died` (`CombatResolver.cs:554`) → audio binder switches the mixer snapshot to `BossDeath` and plays **no cue** (`CombatAudioBinder.cs:348-358`); `HudModel.OnDied`; `BossStateChanged(Death)` → `morrowfang_death`, 156 ticks / 2.6 s (`MorrowfangPrefabGenerator.cs:92`, `clips.json`). **No death camera move** — `CameraMode.Victory` is requested only from `PlayerState.Victory` (`Scripts/Camera/CameraModeService.cs:1114`), never from the boss dying. No death impulse, no death VFX, no slow-motion. |
| 8b | **Phase transition** | **PARTIAL** | `PhaseTransitionStarted` → audio snapshot `PhaseTransition` (`CombatAudioBinder.cs:344`), camera `BossTransition` at 5.5 m with `shakeBudgetScale 0.75` and UI hidden (`Scripts/Camera/CameraModes.cs:187-194`, `CameraModeService.cs:1120`), animation `morrowfang_phase_transition`. **No cue, no impulse.** `CameraImpulseBudget`'s category 5 ("boss phase", cap 0.45) and category 3 ("Break", cap 0.55) are **dead entries** — `CameraImpulseRequested` is published from exactly one place, `CombatResolver.cs:679`, and it always passes the *attack's* own category (0 / 1 / 4) or the guard constants (0 / 2). |
| 8c | **Break / stagger punctuation** | **FIRES, and is the strongest moment in the game** | `break.burst` audio (−4.0 dBFS, 1.1 s), `BreakBurst` plus a held `BreakRing` VFX for the whole punish window (`CombatVfxBinder.cs:110-117`), `StaggerFocus` camera at 3.4 m (`CameraModeService.cs:1122`), the RIPOSTE HUD panel draining across the window (`HudView.cs:202-216`), `Break` rumble (0.60/0.60, 220 ms), and the authored three-clip body Break. |
| 9 | **Haptics (gamepad)** | **FIRES, 2 buckets** | `InputRig.cs:454-461`: `InterruptClass.Light` → `LightHit`, everything else → `HeavyHit`. Vigil 0.10/0.35 for 60 ms vs 0.30/0.45 for 110 ms; Maul 0.35/0.20 for 90 ms vs 0.70/0.30 for 160 ms (`RumbleService.cs:29-67`). Keyboard/mouse players get nothing. |

### Camera magnitudes — the actual numbers at the shipped pose

The impulse is a **camera-space translation in the screen plane** (`CameraImpulseService.cs:157`: `local.z = 0f`), not
a rotation, so the honest unit is metres and screen rows, not degrees.

`displacement = min(attack.impulse, categoryCap) × shakeScale × modeScale × MaxDisplacementMetres(0.30)`
(`Scripts/Camera/CameraImpulseBudget.cs:38,90-125`). `SpecPixelsPerMetre = 243.6` at 4.0 m / FOV 58° / 1080 rows
(`CameraImpulseBudget.cs:44`). Defaults: `cameraShakePercent = 100` (`Scripts/Core/Save/SettingsData.cs:53`) and
`shakeBudgetScale = 1.0` for FreeCombat / SoftLockCombat / HardLockCombat
(`Scripts/Camera/CameraModes.cs:102,138-185`), so the full value is what ships.

| attack | trauma | metres | px @1080 | % screen height |
|---|---|---|---|---|
| `vigil.utility` | 0.12 | 0.036 | 8.8 | 0.8 % |
| `vigil.light1/2`, `vigil.dodgeattack`, `glaive.light1/2` | 0.14–0.16 | 0.042–0.048 | 10.2–11.7 | 0.9–1.1 % |
| `vigil.light3`, `glaive.light3`, `maul.light1/2/3` | 0.17–0.20 | 0.051–0.060 | 12.4–14.6 | 1.1–1.4 % |
| `vigil.heavy`, `vigil.counter` | 0.30–0.32 | 0.090–0.096 | 21.9–23.4 | 2.0–2.2 % |
| `vigil.charged`, `glaive.charged` | 0.34–0.36 | 0.102–0.108 | 24.9–26.3 | 2.3–2.4 % |
| `maul.heavy` / `maul.charged` / `maul.counter` | 0.38 (= cap) | 0.114 | 27.8 | 2.6 % |
| `maul.art.land`, `glaive.art.part3` | 0.60 (= cap) | 0.180 | 43.8 | 4.1 % |

Duration 0.18 s of **real** time, Recoil shape, full amplitude on the contact frame. (HardLockCombat sits at 4.3 m
rather than 4.0, which scales the px column down by about 7 %.)

**On the "~1.9× its own calibration" finding:** it is real, it has been diagnosed, and it was *deliberately not
changed*. `CameraImpulseBudget.cs:16-44` records the whole decision — `MaxDisplacementMetres = 0.30` was derived for a
17 m / 28° camera that D-024a replaced with 4.0 m / 58°; `SpecPixelsPerMetre` has been corrected from 127.4 to 243.6;
the metres were left alone because the character-relative reading (10.6 % → 10.3 % of the player's on-screen height) is
preserved while the screen-relative one doubles. The consequence for this audit is that
**`Docs/WaveF/HEFT_SPEC.md:12` — "the effects layer is currently *restrained and honest* — 7.6 px of shake on a light
hit … it is not the problem and adding to it would not fix this" — is quoting the pre-correction figure.** The real
number for a light hit is 10.2 px and the cap is 43.8 px. Wave F's *conclusion* survives (the shake is bigger than it
thought, so "add more shake" is still the wrong move), but the number it argued from was 1.91× low.

Two budget behaviours change what is felt in a chain (`CameraImpulseBudget.cs:90-117`):

* **Max-blend, increment-only.** A light hit landing while a heavy's trauma is still decaying emits only the
  difference, which for light-after-heavy is ≤ 0 → **no camera movement at all**, and `Rejected++`.
* **12-tick linear decay** (`CameraImpulseBudget.cs:48`) of *combat* time. Because hit-stop freezes ticks, the real
  window is 0.2 s **plus** the hit-stop. A Vigil light chain at ~0.34 s per link clears it; a Maul double-tap inside
  0.2 s does not.

---

## 3. The discrimination test

Can the player tell a light hit from a heavy one **through that channel alone**? Reference pair: `glaive.light1`
(20 health / 15 Break — the smallest real hit) against `maul.heavy` (70 health / **96 Break** — the 96 the brief names)
and `maul.charged` (96 health / 135 Break).

| Channel | Buckets | Keyed on | Discriminates? |
|---|---|---|---|
| Camera impulse | **continuous** | `attack.impulse`, capped by category | **YES — the best in the game.** 8.8 px → 43.8 px is a 5× span, and it is the only channel that moves smoothly with the attack. Undercut only by the max-blend rule inside 0.2 s. |
| Boss health bar | continuous | real `HealthChanged` | **YES, exactly** — the bar moves in true proportion to damage. It is also the *only* channel that reads real damage rather than an authored class, and it is instant, silent, and a thin strip at the top of the screen. |
| Hit-stop (felt as a freeze of both bodies) | continuous | `attack.hitStop` | **YES** — 2.4 ticks (0.04 s) light vs 6.6–8.4 ticks (0.11–0.14 s) Maul heavy / Art. *(The policy behind the numbers is H-A1's.)* |
| Impact audio — body layer | **3** | `ImpulseCategory` ∈ {0,1,4} | **PARTLY.** Light vs heavy is ~7 dB of peak and 2.1× the length — clearly audible. But `vigil.light1` (22 dmg) and `vigil.light3` (33) are identical, and `vigil.heavy` (50) and `vigil.charged` (88) are identical. The catalog's 22 damaging player attacks collapse onto 3 sounds. |
| Impact audio — surface layer | 10 ids, 3 reachable on this boss | `HurtboxCapsule.surface` | **YES, but it encodes *where*, not *how hard*.** Identical clip and identical level for a 20-damage and a 96-damage hit on the same hurtbox. |
| Swing whoosh | **2** | `PlayerState` | Light vs Heavy/Charged only, and it fires on a whiff too, so it carries no hit information at all. |
| Victim reaction | **3 weights, 1 clip, 1 length** | `InterruptClass` | **BARELY — and this is the crux.** `WeightFor` is 0.55 / 0.80 / 1.00 (`TargetAnimationDriver.cs:369-377`). `glaive.light1` (20 dmg) is `Light` → 0.55. **`maul.heavy` (70 dmg / 96 Break) is `Medium` → 0.80.** So the difference between the smallest hit in the game and the second-largest is **a 25 % change in blend weight on 24 of 63 bones, for the same 19-tick clip**. `maul.charged` reaches 1.00, a 45 % step — still on a head-and-collar mask, with the body continuing its previous animation untouched. **Nothing about the boss's body ever changes, for any player hit, ever.** |
| Hit VFX | **2**, with a badly-placed threshold | `Severity >= Heavy` \|\| reaction | **MOSTLY NO.** Because the boss reaction is always `None`, the only gate is `InterruptClass == Heavy`. `maul.heavy` (70), `maul.light3` (49), `vigil.heavy` (50), `glaive.heavy` (46) and every `counter` are **Medium**, so they get the *same* `ContactLight` as a 15-damage `glaive.light1`. Only the three charged attacks and the five Art parts cross the line. LAB proves it: **11 hits, 1 `ContactHeavy`.** |
| Rumble | **2** | `InterruptClass == Light` | Light vs everything else. `vigil.heavy`, `maul.heavy` and `maul.art.land` all feel the same in the hands. Gamepad only. |
| Break meter | continuous | real Break damage | YES, but it is a thin bar under the health bar and it is not what "impact" means. |
| Player's own body | **1** | — | **NO. There is one bucket.** |
| Boss vocal | **0** | — | **NO. There is no channel.** |
| Damage numbers | **0** | — | **NO. There is no channel.** |

**The crux, stated once.** Every landed hit fires five channels. Three of them — camera, hit-stop, health bar — scale
smoothly with the blow. The other two are the ones attached to *the thing being hit*: its body and the particles at the
point of contact. **Both are effectively binary, and both have their threshold set at `InterruptClass.Heavy`, which
only 8 of the 22 damaging player attacks reach — and none of the three weapons' uncharged heavies.** A player swinging
a 30 kg maul sees the hound perform the same 0.317 s head nod and throw the same ten pale sparks as a glaive jab, hears
the same surface clip at the same level, and feels the same rumble. What changes is a 28 px camera kick instead of 10,
a longer freeze, a different weapon-body sample, and a bar moving further. Those are real differences — but every one
of them is on the *camera, the weapon or the UI*. **Nothing that changes is on Morrowfang.**

---

## 4. Hit confirmation timing (channel 6) — what the existing evidence already says

The pipeline is real and adversarial. `RenderSocketProbe` (`Scripts/Capture/RenderSocketProbe.cs:1-30`,
`[DefaultExecutionOrder(900)]`) reads the **rendered** weapon's `wpn_base/mid/tip/hook` sockets after the Animator and
render interpolation, sweeps the capsule chain from the previous frame's pose, and tests it against the target's
hurtboxes at the frame's interpolation alpha. `T_vis` is the first overlapping frame; the simulation's own contact tick
is never consulted. Since B8 it also answers "was the weapon mesh actually drawn on that frame".
`Tools/analyze/contact_analyzer.py:47` sets the rule: **`|T_hit − T_vis| ≤ 1 tick`**; outside that it is
`CONTACT_LATE` / `CONTACT_EARLY`, and a `renderSocket` run that recorded no contact for an instance is flagged
`NO_RENDER_CONTACT` rather than being credited with a neighbouring attack's contact
(`contact_analyzer.py:455-471`).

What the committed records say (`Captures/CombatLab/*.record.json`, `analysisSummary`):

| capture | commit | date | hits | mean Δ ticks | max abs Δ | flags |
|---|---|---|---|---|---|---|
| player-vigil-full-kit | `cae099a` | 09-06 | 12 | **+12.08** | 35 | CONTACT_LATE 9, BAND_MISMATCH 3 |
| player-maul-full-kit | `cae099a` | 09-06 | 11 | **+6.90** | 19 | CONTACT_LATE 6, BAND_MISMATCH 4 |
| player-glaive-full-kit | `cae099a` | 09-06 | 12 | +1.83 | 12 | CONTACT_LATE 2 |
| **player-vigil-full-kit** | **`dd3b610`** | **09-06** | **11** | **0.00** | **0** | NO_RENDER_CONTACT 1 |

`dd3b610` is "F1-08 closed: hit shapes are baked from the rendered weapon's socket motion", and it is the newest
player-attack contact evidence that exists. **On that build the blade met the body on the frame the game registered the
hit, to within 0 ticks, for 10 of 11 hits.** So the answer to "does the hitbox fire before or after the blade visibly
meets the body" is: *it did not — on 2026-09-06, in the Combat Lab, against the Practice Effigy, with the Vigil.*

Three caveats that matter:

1. **It is 15 commits stale.** Waves E (camera), F (heft — all 33 attack clips re-eased, F-2 explicitly re-authored the
   impact phase of every one) and G (the dance) all landed afterwards. Nothing has re-measured contact since.
2. **It has never been measured against Morrowfang.** The only boss capture with contact analysis
   (`Captures/Bosses/Morrowfang/2026-09-20_d545c13_morrowfang-phase1-all-attacks_t01.record.json`) reports
   `hits: 22, hitsWithVisibleContact: 0, NO_RENDER_CONTACT: 22, CONTACT_LATE: 22, contactPass: false` — but every one
   of those 22 rows has `"target": "player/body"`. They are *Morrowfang hitting the player*, which the probe
   structurally cannot measure (it reads only the **player's** weapon sockets against the **target's** hurtboxes).
   The `CONTACT_LATE 22` there is an artifact of that asymmetry, not a defect in the fight.
3. **No scenario exists in which the player attacks Morrowfang.** `ScenarioCatalog.Boss(...)` hard-codes
   `d.input.file = "idle"` (`Scripts/Capture/ScenarioCatalog.cs:197`), and none of the 22 named scenarios
   (`ScenarioCatalog.cs:15-25`) pairs a scripted attack timeline with a boss scene. The evidence gap is structural,
   not one bad run.

---

## 5. Needs a Unity measurement

Do not run these from an audit lane; one editor is shared. Commands for root, from `C:\PFS\projects\bellwrought`:

1. **A player-attacks-Morrowfang capture does not exist, and that is the largest hole in this audit.** It needs a
   scenario first: a `Boss(...)` variant that carries a scripted attack timeline instead of `input.file = "idle"`.
   Then:
   `powershell -ExecutionPolicy Bypass -File Tools\capture_boss.ps1 -Boss morrowfang -Scenario <new-name> -Seed 1234 -Cameras gameplay,front34,hitbox`
   Read `audioEvents` / `vfxEvents` / `cameraRequests` and `hitTable[].deltaTicks` out of the resulting
   `*.analysis.json`. That single run settles four open questions at once: the weapon body cue firing on a boss target,
   the surface layer switching flesh/brass/iron by zone, whether the masked recoil moves visible pixels, and contact
   delta against the real boss.
2. **Re-measure contact delta on the current build** — the `dd3b610` zero predates Waves E/F/G:
   `powershell -ExecutionPolicy Bypass -File Tools\capture_combat_lab.ps1 -Scenario player-vigil-full-kit -Seed 1`
   and the same for `player-maul-full-kit` and `player-glaive-full-kit`.
3. **Does the camera actually move the pixels the budget says it does?** `CameraImpulseService` already exposes
   `PeakOffsetMetres` / `PeakOffsetPixels` (`CameraImpulseService.cs:36-44`), sampled read-only from the same
   `CinemachineImpulseManager` the listener queries — but `AnalysisWriter` records only the *request*
   (`Scripts/Capture/AnalysisWriter.cs:425-433`), never the emitted offset. Until that is written into the analysis,
   "the impulse fired" and "the frame moved" remain two different claims and only the first is evidenced.
4. **How visible is the masked recoil?** 24 of 63 bones at 0.55–1.00 weight for 0.317 s, on a quadruped seen from
   4.0 m at FOV 58. `Scripts/Bosses/Morrowfang/Editor/MorrowfangBodyEvidence.cs:68` already defines a `hurt_heavy`
   still; extend it to `hurt_front/left/right` at weights 0.55 and 1.00, or take a windowed capture. This is the
   difference between "FIRES" and "is perceptible", and it is the one row in §2 I would most like to be wrong about.
5. **Audibility in the mix.** Peak dBFS and RMS here are measured from the files, but the surface layer (−16 dBFS,
   RMS ≈ 0.023) and the light body (−15 dBFS) are quiet beside `break.burst` and `player.death` (both −4 dBFS), and
   the router subtracts a further 0–6 dB of intensity trim (`AudioRouter.cs:240`). Whether a landed light hit is
   audible over arena ambience at default volumes is a listening test, not a file measurement.
6. **`ImpulseDefinition.TimeEnvelope`** on the shipped rig carries `AttackTime 0 / SustainTime 0.2`
   (`Prefabs/Camera/CameraRig.prefab:262-275`) while `ConfigureDefinition` sets only shape / duration / type
   (`CameraImpulseService.cs:56-70`). Whether CM 3.1.7 applies the envelope on top of a non-Custom shape decides
   whether the recoil is 0.18 s or nearer 0.38 s. I did not trace the package's signal composition far enough to
   answer it.

---

## 6. What I could not establish

* **Whether any of this is perceptible.** Everything above is "the code runs, the asset is real, and here is its
  measured amplitude". **I did not see or hear the game.** Every row in §2 marked FIRES is a code-and-asset judgement
  corroborated by a cue log, not by an observation. The channels I would least trust my own verdict on are the
  0.317 s head-and-collar recoil at 0.55 weight (channel 2) and the ten 6 cm additive particles (channel 3): both
  demonstrably *execute*, and neither is demonstrably *noticeable*.
* **Whether `CombatAudioBinder` / `CombatVfxBinder` subscribe reliably on *every* arena entry.** Both subscribe once in
  `OnEnable` and hard-`return` when `context.Events` is null, with no retry (`CombatAudioBinder.cs:86-90`,
  `CombatVfxBinder.cs:27-31`), and the arena scene serializes `driver: {fileID: 0}`
  (`Scenes/Bosses/Morrowfang.unity:9887`) — the driver is injected later by `ArenaSceneRoot.BindEarly`
  (`Scripts/Arena/ArenaSceneRoot.cs:206`, `[DefaultExecutionOrder(-2000)]`). `TargetAnimationDriver.cs:164-168` states
  flatly that in the shipped arena `context.Events` **is** null at `OnEnable`, and adds a retry loop for exactly this
  reason. The ARENA capture proves the binders *did* fire on that run (31 audio cues, 23 VFX cues), so the ordering
  holds at least for a cold additive load in a headless player. I could not establish that it holds for a
  retry-in-place, a scene reload, or an arena entered from the hub — and the `TargetAnimationDriver` comment is direct
  evidence that this exact pattern has already silently broken once. A one-line
  `if (_subs == null) TrySubscribe();` in `Update` would retire the question.
* **Whether the `body_art` cue's envelope is intentional.** `weapon_vigil_body_art_v1.wav` peaks **385 ms after its own
  start** (measured), which is a strange shape for an impact and would read as a delayed swell rather than a hit. I did
  not open `Tools/audio/synth_sfx.py` to see whether that is designed.
* **Whether `HealthSource.Hit` is read anywhere in presentation.** It is carried on `HealthChanged`
  (`BossHealth.cs:107`) and the HUD ignores it, so a hit and a phase-floor clamp look identical on the bar. I did not
  check for other consumers.
* **The absolute loudness of a hit against the rest of the mix.** `Scripts/UI/Settings/SettingsMapping.cs:9` records
  that there is **no AudioMixer asset in the project** — the nine "buses" are voice pools with per-bus gain inside
  `AudioRouter`. I traced the gain path but not the result, because neither ambience nor music is authored yet.
* **Whether the 12-tick impulse decay actually suppresses shake in real play.** I established the rule
  (`CameraImpulseBudget.cs:90-117`) but the LAB capture's hits are ≥ 24 ticks apart, so it never triggered there. A
  Maul light chain or a Glaive Art would be the test case.
* **Anything about a second or third weapon on the boss.** All timeline numbers in §1 are the Vigil's. The Maul and
  Glaive rows in §2 and §3 are read from `attacks.json` and the binder code, not from a capture.
