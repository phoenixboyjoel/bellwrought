# B6 — Presentation and Combat-QA Engineer: fix wave 2 (critic cycle 1) report

Agent: B6. Repo `C:\PFS\projects\bellwrought` (Unity 6000.3.21f1 URP; Windows PowerShell 5.1). Started 2026-09-05 (evening).
Rules honoured (`Docs/WAVE_B_RULES.md`): no git write, no Unity launched, writes only inside `Scripts/UI/**`, `Scripts/Diagnostics/**`,
`Scripts/Capture/**`, `Prefabs/UI`, `Audio/**`, `Art/VFX/**`, `Tools/audio/*.py`, `Tools/analyze/contact_analyzer.py` (root grant for this wave),
`Tests/EditMode/Presentation`, `Tests/PlayMode/Presentation`, `Tests/PlayMode/Capture`, and this file. Nothing under `C:\Users\phoen\OneDrive\**`.

```
Result: COMPLETE  (the full mandatory block is at the bottom of this file)
```

## Work log (incremental; newest at the bottom)
- 2026-09-05 evening: read CRITIC_CYCLES, the three critic reports, D-016, A5 §6/§7, A6 §2, the previous B6 report and every seam I consume
  (HitDetection / HitShapeTrack / CapsuleMath / CombatResolver damage formula, PlayerController / PlayerResources / PlayerMotor,
  PracticeEffigy, LockState publisher, VfxPoolService, AudioRouter, ContentContext, PC_Renderer.asset format, TMP resources present).
- Plan (fix at the cause, in the root's order): 1 contact evidence (render-socket probe, per-tick swept capsules, per-source frame flip,
  analyzer ZERO_DAMAGE_CONTACT / EXPECTED_DAMAGE / simContact refusal / kit coverage) → 2 Toll/HUD → 3 audio → 4 Break payoff →
  5 scenarios + IPracticeScenario → 6 materials/lighting + outline feature → 7 the rest of the reports inside my folders.

---

## Item 1 — P1 contact evidence (critic defect 3) — DONE

Verified the predecessor's four files first: `RenderSocketProbe.cs`, `TrackSampler.cs`, `IPlayerPoolsView.cs`,
`WeaponSocketLocator.cs` and the `EventLedger.cs` edits all exist and all compile; **none of them were wired to anything**
(`grep` for each type name found only its own declaration). The wiring, the flip and the analyzer are this session's work.

**Frame flip proved, not assumed.** Same capture, same frame index, two cameras:
`Q:\PFS-Media\artifacts\BELLW\critics\cycle1\c1\frames\vigil_gameplay_f075.png` is upright and
`...\vigil_side_f075.png` is upside down (floor at the top, both figures hanging). That run used a single
`_flip = SystemInfo.graphicsUVStartsAtTop` (true on D3D12) for both paths, so the ScreenCapture path wants that flip and
the camera-RenderTexture path wants its negation. `FrameDumper.FlipForSource(screenCapturePath, uvStartsAtTop)` encodes it,
`Configure` now stores one flip per camera, and `-bw-flip-review-frames` overrides the review path independently of
`-bw-flip-frames`. Only the D3D12 branch is observed; a different backend is corrected by the switch, not by a code change.

**Swept capsules.** `EventLedger.SweptHitboxes` is rebuilt every tick from `TrackSampler` (the same track `HitDetection`
sweeps, sampled at `TryGetLocal(tick)` with the tick's and the previous tick's root pose). `ActiveHitboxes` stays the raw
`HitboxActivated` bookkeeping so an unmeasured window is visible rather than dropped. The overlay draws previous pose +
current pose + the two hull edges; the analysis writes `a/b/radius` **and** `prevA/prevB/band/link/swept`.

**Render-socket probe wired.** `RenderSocketProbe` has `[DefaultExecutionOrder(900)]` (after `PlayerAnimationDriver` 0 and
`SimPoseInterpolator` 100) and an `Arm(callback)`/`LateUpdate` that measures the rendered pose and then calls the runner.
`ScenarioRunner.OnTick` no longer writes the analysis frame: it samples the sim shapes and parks the tick; the probe's
callback (or the runner's own `LateUpdate` when no probe is armed) calls `FlushTick`, so the analysis frame for tick N is
written from the frame that was actually rendered for tick N. `visibleContact.method` is `renderSocket` with
`socketCount / band / zone / link / hurtbox / tickFraction`; `simContact` remains only as a labelled fallback.
`LabSceneRoot` binds the probe and the rendered player root, and resolves `IPracticeScenario` off the effigy by component
lookup (critic defect 11: every player.log said "no IPracticeScenario wired").

**Analyzer.** `Tools/analyze/contact_analyzer.py` now loads `Assets/Bellwrought/Data/Weapons/attacks.json` (the design
intent, which the runtime never reads at capture time) and recomputes the resolver's formula independently:
`health = HealthDamageFor(charge) x band x zone x windowScale`,
`break = BreakDamageFor(charge) x band x weaponBreakMultiplier x zone x windowScale x recovery`, over every active window
the attack has, flagging only when the applied value matches none of them.
- `ZERO_DAMAGE_CONTACT` — 0 health and 0 break where the attack can do more **on any of its bands** (the maul haft case:
  0/0 is "correct" for the haft, and that is the defect — it ate the once-per-target instance and played a full impact).
- `EXPECTED_DAMAGE` — outside 1% of every catalog value the attack allows.
- **PASS is refused** whenever `header.contactMethod != "renderSocket"`, and whenever the catalog cannot be read.

Evidence (all re-runnable):

| run | result |
|---|---|
| real 2026-09-05 maul capture (`_run_player-maul-full-kit_t01/player-maul-full-kit.analysis.json`) | **exit 10**, `REFUSED contactMethod is 'simContact'` — it used to be the PASS the critics called circular |
| `Logs/analyze/b6/sample_clean.json` (renderSocket, catalog damage) | exit 0 |
| `Logs/analyze/b6/sample_zerodamage.json` (+ one `maul.charged` haft hit at 0/0) | **exit 10**, `ZERO_DAMAGE_CONTACT=1` |
| `Logs/analyze/b6/sample_wrongdamage.json` (one hit 12% under catalog) | **exit 10**, `EXPECTED_DAMAGE=1` |
| `Logs/analyze/b6/sample_simcontact.json` (clean run, simContact) | **exit 10**, refusal |

Catalog values the samples are built from: `maul.light1` head 31 / 46.2, `maul.heavy` head 70 / 126.72,
`maul.charged` haft 0 / 0 (`breakMultiplier` 1.32 applied to break only, as the resolver does).

Tests added — `Assets/Bellwrought/Tests/PlayMode/Capture/ContactEvidenceTests.cs`:
- `FlipForSource_ScreenAndReviewPathsAlwaysDisagree` — the two capture paths never share a flip on either backend, and the
  observed D3D12 case is pinned (gameplay flips, review does not).
- `RefreshActiveShapes_ReplacesTheWindowStartPoseWithThisTicksSweep` — the tick's shape is the swept pair and is not the
  activation pose.
- `AnalysisWriter_ContactMethodFollowsWhetherTheRenderedRigWasMeasured` — `renderSocket` only when sockets resolved.
- `AnalysisWriter_HitRowsCarryTheFactsTheDamageChecksNeed` — attackId / weapon / band / zone multipliers / recovery are in
  every hit row, so the analyzer can recompute without asking the resolver.
- `WeaponSocketLocator_ResolvesTheWpnContractAndReResolvesOnEquip` — the `wpn_base/mid/tip(/hook)` under `Weapon_R`
  contract B2 must satisfy, including re-resolve on an equip swap (3 sockets for a blade, 4 for the glaive).

## Item 2 — P1 Toll / HUD (critic defects 4 and 8) — DONE

Layout, at 1080p rows-from-the-top, with the numbers the critics measured on the left:

| was | now |
|---|---|
| player health 96-110 **and** target health 96-112, 6 px horizontal overlap, both bone → one 1314 px bar | player health 96-110; target name 96-136; target bar **140-158**. `TargetBarTop - (SafeMargin + PlayerBarHeight)` = **30 px** clear (`MinHealthRowGap` 24). Target bar 800 px not 900, so x ranges are 96-516 and 560-1360 — no horizontal overlap either |
| Break bar rows 118-124, inside the stamina row 116-125 | Break bar hangs off the **target** bar at `TargetBarTop + BreakBarOffset` = 166-176; the stamina row (118-130) is the player's alone |
| Toll ring = a white **square** with a Radial360 fill (a dark square with four notches), empty at Toll 100 | a real annulus (`HudSpriteFactory.EnsureRing`, inner 0.72) with a dim track under an ember Radial360 fill from the top, four **tapered** notches placed at the 25/50/75/100 angles the clockwise fill actually reaches, and the numeric value in the hole (hidden at 100, where the Art star takes the middle) |
| every icon a plain white sprite square | eight authored silhouettes rasterised from polygon definitions at 4x4 supersampling: Vigil blade, Grave Maul, Thorn Glaive, phial flask, Art star, split shield, lock brackets, Toll wedge |
| no lock marker of any kind | `LockMarker` four-bracket sprite driven by `HudModel.OnLockChanged` — **consumed from the `LockChanged` event**, never polled (Presentation does not reference `Bellwrought.Camera`, so the Contracts event is the only honest seam) |
| legacy Arial-class font "because TMP Essential Resources are not imported" | `Assets/TextMesh Pro/Resources` **is** present now: `PresentationEditorPaths.TmpFont()` finds the font asset and `Txt()` builds `TextMeshProUGUI`; the legacy path stays as the fallback and `HudText` hides the difference |
| Toll 0 for 1316 ticks while the player held 100 (`SetPools` publishes nothing) | `HudModel.SamplePools(IPlayerPoolsView)` at bind (`HudView.TryBind` via the new `PresentationContext.PlayerPools`) plus `RefreshPools`, a one-int `Revision` compare per frame that re-samples after a scenario reset. Once B2's reset events publish, the first event just overwrites the sample with the same value |

Also added the **riposte-window HUD state** (item 4's HUD half): `BreakOccurred.PunishSeconds` opens it, `BreakEnded` closes
it, and `RiposteTicksRemaining` / `Riposte01` keep the panel up and draining for the **whole** window — the old HUD lost the
Break ring at tick 549, which is the tick the window opened.

New/changed files: `Scripts/UI/Editor/HudSpriteFactory.cs` (new), `HudPrefabGenerator.cs`, `PresentationEditorPaths.cs`,
`Scripts/UI/Hud/HudModel.cs`, `Scripts/UI/Hud/HudView.cs`, `Scripts/UI/PresentationContext.cs`.

Tests — `Assets/Bellwrought/Tests/EditMode/Presentation/HudLayoutAndTollTests.cs`:
`HealthRowsAreSeparatedVerticallyAndHorizontally`, `BreakBarHangsUnderTheTargetBarNotOnTheStaminaRow`,
`TollRingIsAnAnnulusWithNotchesAtTheQuarters` (the hole is empty and the corners are empty — a square fails both),
`AuthoredIconsAreDistinctSilhouettes` (coverage probes separate maul/blade/glaive; a square passes none),
`SeededPoolsShowOnTheRingAtBindWithoutAnEvent`, `TollThresholdsAreDistinctAtEveryQuarter`,
`HardLockMarkerFollowsTheLockEvent`, `RiposteWindowIsHudStateForItsWholeLength`.
The generator also refuses to write the prefab (`ctx.Error`) if the health-row gap ever drops below 24 px.

## Item 3 — P2 audio (critic defect 7) — DONE

`CombatAudioBinder`:
- **The swing no longer re-fires at contact.** `HitLanded` used to replay `SwingLight/SwingHeavyByWeapon` as a
  "heaviness layer", so every landed hit logged `swing_light` twice (state + landed, e.g. vigil t60/t75). It now plays a
  **per-weapon contact body**: `weapon.<w>.body_light | body_heavy | body_art`.
- **Chosen by the attack's `ImpulseCategory`, not `InterruptClass`.** The old test was `Severity >= InterruptClass.Heavy`
  while every heavy in the catalog is `Medium`, so heavy landings played the *light* whoosh (t354 / t366 / t355). The
  catalog uses exactly three categories — 0 light, 1 heavy, 4 Art — and the body family mirrors them. The category
  reaches presentation on `CameraImpulseRequested`, which the resolver publishes immediately *after* its `HitLanded`, so
  the landed hit is parked for the rest of the frame and emitted once the category is known (or at `LateUpdate` with the
  light body if no impulse followed, which is what zero admitted impulse means). The cue keeps the hit's own tick, so
  the ledger and the analyzer see no drift. Contract request below removes the parking.
- **Silent on a zero-damage contact**: `if (e.HealthDamage <= 0f && e.BreakDamage <= 0f) return;` — the maul's five haft
  taps used to play `impact.stone`/`impact.iron` plus a whoosh plus hit-stop for 0 damage.
- **New cases**: `Dodge`, `GuardEnter`, `GuardExit`, `ChargeHold` (charge-ready), and every Art state —
  `ArtVigilStance / ArtMaulLeap / ArtGlaivePart1` take the Art sting, `ArtVigilDeflectCut / ArtVigilTimeoutCut /
  ArtMaulLand / ArtGlaivePart2 / ArtGlaivePart3` take a cut, and `WeaponArtResolved` cuts too. Equip already had a cue;
  see item 4 for why it never reached the capture. `Dodged` is now deliberately silent and says so in a comment: the
  dodge is cued from `PlayerState.Dodge` (which fires on every dodge — `Dodged` needs an incoming attack, and the effigy
  never attacks), and cueing both would be the doubled-whoosh mistake again.
- Toll steps already fired from `TollChanged`; they were inaudible because Toll never moved — fixed in item 2/5.

`Tools/audio/synth_sfx.py`: `Cue` gained `peak_dbfs`, and the loudness ladder replaces "-6 dBFS for everything with
gain offsets of -3..+1". New recipes: `body` (weapon contact voice, weight-dependent tail and low body), `art_cut`,
`guard_enter`, `guard_exit`, `charge_ready`. Regenerated: **66 cues, 134 WAVs, 65.2 s, seed 1234, 48 kHz 16-bit**.

Measured from the files themselves (`scratchpad/measure_audio.py` re-reads every WAV):

| tier | peak dBFS | cues |
|---|---|---|
| ui.move, guard_exit | −24.0 | 2 |
| dodge, guard_enter, charge_ready, phials, ui.confirm/refuse, equip, miss | −20.0 | 13 |
| swing_light, utility | −18.0 | 6 |
| impact.<surface> (the surface layer), toll.25/50/75 | −16.0 | 13 |
| **body_light** | −15.0 | 3 |
| swing_heavy, art_cut | −14.0 | 6 |
| guard_impact, telegraph | −12.0 | 4 |
| player.hurt, toll.100 | −11.0 | 2 |
| **body_heavy** | −9.0 | 3 |
| perfect_guard | −8.0 | 3 |
| undeflectable pulse | −6.0 | 1 |
| death, guard_break, art, death screen | −5.0 | 6 |
| **body_art**, break.burst | −4.0 | 4 |

Ladder span **20.0 dB**; a light contact body is **11.0 dB** under an Art body; a swing sits **3 dB** under the contact it
precedes. Max |target − measured| across all 134 files: **0.002 dB**. Binder-vs-manifest check: 66 binder ids, 66 manifest
cues, **no binder id missing from the manifest and no manifest cue the binder never emits**, all 134 files on disk.

## Item 4 — P1 Break payoff, presentation side (critic defect 6) — DONE

- **A broken ring held on the effigy for the whole riposte window.** New `VfxKind.BreakRing` (13th kind): a brass ring
  with three segments missing — the same broken-ring language as the undeflectable tell — lifetime 3.2 s to cover the
  longest window in BALANCE. `CombatVfxBinder` spawns it on `BreakOccurred` alongside the burst, keeps it on the boss in
  `LateUpdate`, and calls `VfxCue.End()` (new; lets the pool release it through the normal path so live particles still
  finish) on `BreakEnded`. Both are B5's events — consumed, never polled. The old behaviour: the burst faded at frame
  572 = tick 549, which is the tick the 2.4 s window **opened**, and nothing marked the boss as broken afterwards.
- **Riposte-window HUD state**: delivered in item 2 (`RiposteOpen` / `RiposteTicksRemaining` / `Riposte01`, panel + label
  + draining bar).
- **Dodge dust that actually fires.** `vfx_DodgeDust` never appeared in any VFX ledger because it hung off `Dodged`,
  which only fires when an incoming attack is beaten — and the effigy never attacks. It is now spawned from
  `PlayerState.Dodge`, which fires on every dodge; `OnDodged` is explicitly empty with a comment saying why, so nobody
  re-adds a second spawn.
- **Equip cue.** The runner called `audioBinder.SetWeapon(..., 0)` inside `Run()`, before the clock had ticked and before
  the ledger and analysis existed — the cue played into nothing. It is deferred to the first `OnTick`, where it is on
  film like everything else.
- Also fixed from the critic reports while here: rings rendered as ~120 deg arcs because the line z-fought the floor top
  at y = 0 — every ring now sits at `RingClearanceMetres` = 0.06 m; and the Funeral Drop's landing ring and sparks were
  centred ~0.7 m from the landed feet because they came from the last contact point — `ArtMaulLand` now spawns them at
  the attacker's own root.

## Item 5 — P2 scenarios (critic defect 11 / F1-11) — DONE

`ScenarioCatalog.PlayerFullKit` now seeds **`toll = 0f`** (it was `100f`, the cap, which made every Toll-gain rule in
BALANCE §4 unobservable and fired the Art out of a ring that had never filled), and takes its duration from the
per-weapon kit. `ScriptedInputSource.FullKit` is rebuilt and now takes a `WeaponId`:

- **Per-weapon standoff** (`StandoffMetres`): vigil 1.55 m, maul **1.75 m** so the head rather than the zero-damage haft
  reaches, glaive **2.10 m** so it lands on its blade band (1.85–2.25 m) instead of always on the shaft at x0.8 — the
  kit used to stand at ≤ 0.98 m and every glaive row in the hit table was a shaft or Pin-at-x0.55 value.
- **An approach row before the first swing and a re-centre row before every attack cluster.** `Approach` converts metres
  to held-stick ticks from the BALANCE constants (4.65 m/s base, 34 m/s² accel, 46 m/s² decel, x weapon multiplier);
  `Recentre` walks back the drift a dodge or an attack's forward motion adds. Last cycle the vigil and glaive pressed
  their dodge attack, utility and Art from 5.5–7.3 m and produced no hit event at all.
- **A punish cluster inside the riposte window**: two lights and a heavy immediately after the charged hit that Breaks
  the effigy, well inside 144 ticks. The old script dodged away from its own Break.
- `ForScenario` passes the scenario's weapon through, so each kit gets its own script and duration.
- `IPracticeScenario` is wired (item 1): `LabSceneRoot` resolves it off the effigy by component lookup, and
  `ScenarioRunner` does the same as a fallback, so placement rows stop being silently dropped.

## Item 6 — P2 materials / lighting / D-016 (critic defect 9) — DONE

`LabSceneBuilder` (arena floor, rings, walls, pillars):
- Four **authored** materials, one per surface, and a fourth added so pillars stop sharing the wall material. Nothing
  this builder instantiates gets a package default.
- Floor albedo 0.10 → **0.30** with ambient 0.17 → **0.26** and fill 0.55 → **0.80**. The critics measured the *lit*
  floor at Y 0.028–0.036 (0.010 in pillar shadow) — albedo is not lit value, and at the old rig lit came out near a
  third of albedo, so ~0.10 sRGB lit needs both. **Predicted, not measured**: I cannot render, so the capture is what
  confirms the resulting lit value; the constants are named and in one place for a second pass.
- **Softer pillar shadows**: key `shadowStrength` 1.0 → **0.55** (the hard-edged black shadow polygons across the floor)
  and key intensity 1.4 → 1.25 with the fill raised to compensate.

**D-016 outline renderer feature** — the thing that did not exist at all:
- `Scripts/UI/Rendering/OutlineRendererFeature.cs`: a URP `ScriptableRendererFeature` with a RenderGraph pass after
  opaques, requesting depth + normals, blitting through the material.
- `Art/VFX/Shaders/Outline.shader`: Roberts cross on both buffers. Depth catches silhouettes against the arena (the
  iron limbs and feet that merged with the floor); normals catch creases inside a silhouette; a normal crease only
  counts where depth is continuous so a silhouette is not drawn twice as thick; the line fades with distance; the
  thickness scales with render height so 4K keeps its weight. It is a **value** edge, not a hue, so it survives a dark
  floor and any colour-vision preset — which is what makes `AccessibilitySettings.highContrastPlayerOutline` possible
  at all (`SetHighContrast` doubles the width and blackens the line).
- `Scripts/UI/Editor/OutlineFeatureGenerator.cs`: `[ContentGenerator(210)]` that adds the feature to
  `Assets/Bellwrought/Settings/PC_Renderer.asset` — root's granted write, done **through the generator** so it is
  reviewable as code and idempotent (it keeps an existing instance and its GUID on a re-run). PC only; the mobile
  renderer is the low-spec profile that accepts the silhouette read without it.
- This needed `Unity.RenderPipelines.Core.Runtime` and `Unity.RenderPipelines.Universal.Runtime` on the Presentation
  asmdefs. That is a §9 change — see the shared-contract request; without it `AssemblyReferenceTests` will fail.

---

## Mandatory return block

```
Result: COMPLETE
```

**Work completed** (in the product's terms)

1. **The contact gate is a measurement now.** Every rendered frame the capture reads the *rendered* weapon's
   `wpn_base/wpn_mid/wpn_tip(/wpn_hook)` world positions off the rig, sweeps the weapon capsules from last frame's pose
   to this one, and tests them against the target's hurtboxes; the first overlapping frame is the visible contact,
   stamped `renderSocket`. `simContact` survives only as a labelled fallback, and the analyzer refuses to PASS a run
   that used it. The overlay and the analysis carry the swept capsule for the tick, not the pose the window opened
   with. All five review cameras get the row order their capture path needs, proven from two frames of the same
   capture rather than assumed. The analyzer recomputes every hit's expected damage from the attack catalog and flags
   `ZERO_DAMAGE_CONTACT` and `EXPECTED_DAMAGE`.
2. **The HUD reads.** The two health bars are 30 px apart and no longer share an x range; the Break bar hangs off the
   target bar instead of the player's stamina row; the Toll ring is an actual ring with quarter notches and a numeric
   readout; every icon is an authored silhouette; text is TextMeshPro; there is a hard-lock marker driven by the lock
   event; and a seeded Toll shows the moment the HUD binds.
3. **The audio says what happened.** The swing no longer fires twice, the contact body is per weapon and scaled by the
   attack's impulse category, a zero-damage contact is silent, dodge / guard / charge-ready / every Art cut / equip /
   Toll steps all have cues, and the families sit on a 20 dB ladder measured off the files.
4. **The Break pays off on screen**: a broken ring held on the effigy for the whole riposte window, a riposte HUD state,
   dodge dust that fires, and an equip cue that lands inside the capture.
5. **The kits exercise the kit**: Toll starts at 0 and is earned, an approach row precedes every cluster, the standoff
   is per weapon so the glaive reaches its blade band and the maul its head, and a punish cluster sits inside the
   riposte window.
6. **The arena is authored and has an outline**: four authored materials, a lifted floor, softer pillar shadows, and the
   D-016 depth+normal edge pass as a real `ScriptableRendererFeature` added to `PC_Renderer.asset` by a generator.

**Files changed**

```
modified Assets/Bellwrought/Scripts/Capture/AnalysisWriter.cs
modified Assets/Bellwrought/Scripts/Capture/CaptureHitShapeOverlay.cs
modified Assets/Bellwrought/Scripts/Capture/EventLedger.cs
modified Assets/Bellwrought/Scripts/Capture/FrameDumper.cs
modified Assets/Bellwrought/Scripts/Capture/LabSceneRoot.cs
modified Assets/Bellwrought/Scripts/Capture/QaCommandLine.cs
new      Assets/Bellwrought/Scripts/Capture/RenderSocketProbe.cs        (predecessor; wired + armed this session)
modified Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs
modified Assets/Bellwrought/Scripts/Capture/ScenarioRunner.cs
modified Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs
new      Assets/Bellwrought/Scripts/Capture/TrackSampler.cs             (predecessor; verified + test seam added)
modified Assets/Bellwrought/Scripts/Capture/Editor/LabSceneBuilder.cs
modified Assets/Bellwrought/Scripts/UI/PresentationContext.cs
modified Assets/Bellwrought/Scripts/UI/Bellwrought.Presentation.asmdef
modified Assets/Bellwrought/Scripts/UI/Audio/CombatAudioBinder.cs
modified Assets/Bellwrought/Scripts/UI/Hud/HudModel.cs
modified Assets/Bellwrought/Scripts/UI/Hud/HudView.cs
new      Assets/Bellwrought/Scripts/UI/Hud/IPlayerPoolsView.cs          (predecessor; consumed this session)
new      Assets/Bellwrought/Scripts/UI/Rendering/OutlineRendererFeature.cs
modified Assets/Bellwrought/Scripts/UI/VFX/CombatVfxBinder.cs
modified Assets/Bellwrought/Scripts/UI/VFX/VfxCue.cs
modified Assets/Bellwrought/Scripts/UI/VFX/VfxKind.cs
new      Assets/Bellwrought/Scripts/UI/VFX/WeaponSocketLocator.cs       (predecessor; verified + tested)
modified Assets/Bellwrought/Scripts/UI/Editor/HudPrefabGenerator.cs
new      Assets/Bellwrought/Scripts/UI/Editor/HudSpriteFactory.cs
new      Assets/Bellwrought/Scripts/UI/Editor/OutlineFeatureGenerator.cs
modified Assets/Bellwrought/Scripts/UI/Editor/PresentationEditorPaths.cs
modified Assets/Bellwrought/Scripts/UI/Editor/VfxPrefabGenerator.cs
modified Assets/Bellwrought/Scripts/UI/Editor/Bellwrought.Presentation.Editor.asmdef
new      Assets/Bellwrought/Art/VFX/Shaders/Outline.shader
new      Assets/Bellwrought/Tests/EditMode/Presentation/HudLayoutAndTollTests.cs
new      Assets/Bellwrought/Tests/PlayMode/Capture/ContactEvidenceTests.cs
modified Tools/analyze/contact_analyzer.py
modified Tools/audio/synth_sfx.py
regenerated Assets/Bellwrought/Audio/Generated/*.wav (134 files) + manifest.json
modified Docs/WaveB/B6_fixwave2_report.md
```

**Commands run**

```
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly <A> -OutDir C:\PFS\projects\bellwrought\Logs\offline\b6 -WarnAsError
   for A in Bellwrought.Presentation, Bellwrought.Presentation.Editor, Bellwrought.Capture,
            Bellwrought.Capture.Editor, Bellwrought.Tests.EditMode.Presentation, Bellwrought.Tests.PlayMode.Capture
uv run --python 3.13 --with numpy python Tools\audio\synth_sfx.py
python Tools\analyze\contact_analyzer.py --analysis <file> --report <md> --json-out <json>      (5 runs, below)
```

Earlier in the session, while `Bellwrought.Camera` (B3) and `Bellwrought.Player` (B2) were mid-refactor and would not
compile, I used a **scratchpad copy** of `compile_offline.ps1` that skips a named target and uses the DLL already in the
OutDir, so my own code could still be compile-checked. That copy lives only in the scratchpad; the repo tool is
untouched. Every number quoted above comes from the real tool after B2/B3/B1 landed.

**Evidence**

| what | where | what it proves |
|---|---|---|
| 6 compile logs, `errors 0 warnings 0`, `-WarnAsError` | `Logs/offline/b6/Bellwrought.{Presentation,Presentation.Editor,Capture,Capture.Editor,Tests.EditMode.Presentation,Tests.PlayMode.Capture}_compile.log` | every assembly I touched builds clean, warnings included |
| `vigil_gameplay_f075.png` upright vs `vigil_side_f075.png` inverted | `Q:\PFS-Media\artifacts\BELLW\critics\cycle1\c1\frames\` | the two capture paths need OPPOSITE flips: the flip fix is observed, not assumed |
| analyzer on the real 2026-09-05 maul capture | exit **10**, `REFUSED contactMethod is 'simContact'` | the run the critics called circular no longer passes |
| `sample_clean.json` | exit **0** | a measured run with catalog damage still passes |
| `sample_zerodamage.json` (injected `maul.charged` haft hit at 0/0) | exit **10**, `ZERO_DAMAGE_CONTACT=1` | **the run root asked for** |
| `sample_wrongdamage.json` (one hit 12% under catalog) | exit **10**, `EXPECTED_DAMAGE=1` | the catalog cross-check bites |
| `sample_simcontact.json` | exit **10**, refusal | PASS is refused on method alone |
| the four samples + reports + summaries | `Logs/analyze/b6/` | re-runnable by root |
| WAV manifest + measured peaks | `Assets/Bellwrought/Audio/Generated/manifest.json`; measurement table in item 3 | 66 cues / 134 files, 20.0 dB ladder, light-tap-to-Art 11.0 dB, max target-vs-measured 0.002 dB |
| binder-vs-manifest cue check | 66 = 66, no id missing either way, 134 files present | no cue the binder emits is unauthored, no cue is dead |

**Tests written** (root runs them; names and what each proves)

*`Tests/PlayMode/Capture/ContactEvidenceTests.cs`*
- `FlipForSource_ScreenAndReviewPathsAlwaysDisagree` â€” the two capture paths never share a flip on either backend, and
  the observed D3D12 case is pinned.
- `RefreshActiveShapes_ReplacesTheWindowStartPoseWithThisTicksSweep` â€” a tick's shape is the swept pair, and is not the
  activation pose the ledger used to repeat.
- `AnalysisWriter_ContactMethodFollowsWhetherTheRenderedRigWasMeasured` â€” `renderSocket` only when sockets resolved;
  `simContact` and `contactMeasured:false` otherwise.
- `AnalysisWriter_HitRowsCarryTheFactsTheDamageChecksNeed` â€” attackId / weapon / band / zone multipliers / recovery are
  in every hit row, so the analyzer can recompute independently.
- `WeaponSocketLocator_ResolvesTheWpnContractAndReResolvesOnEquip` â€” the `wpn_*` under `Weapon_R` contract B2 must
  satisfy, including the equip swap (3 sockets for a blade, 4 for the glaive).

*`Tests/EditMode/Presentation/HudLayoutAndTollTests.cs`*
- `HealthRowsAreSeparatedVerticallyAndHorizontally` â€” at least 24 px of clear space and no x overlap.
- `BreakBarHangsUnderTheTargetBarNotOnTheStaminaRow`.
- `TollRingIsAnAnnulusWithNotchesAtTheQuarters` â€” the hole and the corners are empty; a square fails both.
- `AuthoredIconsAreDistinctSilhouettes` â€” coverage probes separate maul / blade / glaive; a square passes none.
- `SeededPoolsShowOnTheRingAtBindWithoutAnEvent` â€” plus `RefreshPools` being a no-op until the revision moves.
- `TollThresholdsAreDistinctAtEveryQuarter`.
- `HardLockMarkerFollowsTheLockEvent`.
- `RiposteWindowIsHudStateForItsWholeLength` â€” 2.4 s = 144 ticks, still open at 549, closed when it runs out.

**Remaining risks**

1. **The URP reference is outside SHARED_CONTRACTS Â§9.** `Bellwrought.Presentation` now references
   `Unity.RenderPipelines.Core.Runtime` and `Unity.RenderPipelines.Universal.Runtime`, which a
   `ScriptableRendererFeature` cannot be written without. `Tests/EditMode/Core/AssemblyReferenceTests.cs`
   (`Assemblies_NoForbiddenReferences`, `RuntimeAllowed` table, line 56) is not mine to edit and **will fail** until
   Â§9 and that table are updated. See the contract request.
2. **Nothing here has been rendered.** "Compiles offline" is the strongest claim I can make about the Unity code. The
   HUD prefab, the sprite rasterisation, the outline pass, the arena materials and the render-socket probe have not
   been through an import, a play, or a capture. In particular the outline shader's include paths and the RenderGraph
   pass shape are written against the 6000.3 API but never executed.
3. **The floor's lit value is predicted, not measured.** I raised albedo and ambient to reach about 0.10 sRGB lit from a
   measured 0.03; the ratio I extrapolated from is one data point. The capture settles it.
4. **The render-socket probe reports nothing until B2's weapon attach lands.** With no `wpn_*` sockets on the rendered
   rig, `HasSockets` is false, the analysis falls back to `simContact`, and the analyzer refuses to PASS. That is the
   intended failure mode, but it means the first re-capture after this wave fails the gate unless B2's
   `WeaponVisualBinder` satisfies the `WeaponSocketLocator` contract. `ContactEvidenceTests` pins the contract; the
   integration is unverified.
5. **The approach rows are computed from BALANCE constants, not from a played capture.** `TicksForMetres` models accel
   and decel but not soft-body pushout, the effigy's own radius, or per-state motion. The standoffs are named
   constants so a second pass is a one-line tune, but the first capture may still land a band or two off.
6. **The impulse-category parking is a workaround.** The audio binder holds a landed hit until `CameraImpulseRequested`
   arrives in the same frame. It is correct and tick-stamped, but it depends on the resolver publishing the impulse
   right after the hit. Contract request 2 removes it.
7. **`Assets/Bellwrought/Settings/PC_Renderer.asset` is not modified on disk** â€” the generator that modifies it has not
   been run (that needs Unity, which is root's). Until root runs `regenerate_unity_content.ps1`, there is still no
   outline in the renderer.
8. **Guard counter and perfect guard still have no capture evidence.** They need an effigy that swings; the kit
   scenarios still run with `aiFreeze`. I did not add an attacking scenario â€” B5 owns the effigy's attack side and
   critic C1's "one scenario in which the effigy actually swings" is unaddressed by this wave.
9. The `.meta` files for the six new assets do not exist (correctly â€” hand-authored GUIDs are forbidden). Root's Unity
   import creates them.

**Shared-contract change requested**

1. **SHARED_CONTRACTS Â§9 + `Tests/EditMode/Core/AssemblyReferenceTests.cs`** â€” `Bellwrought.Presentation` needs the two
   URP runtime assemblies for the D-016 renderer feature. Exact text for the test table (line 56):
   ```csharp
   { Presentation, new[] { Contracts, CoreAsm, "UnityEngine.UI", "Unity.TextMeshPro",
                           "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime" } },
   ```
   and for Â§9: *"Bellwrought.Presentation may reference Unity.RenderPipelines.Core.Runtime and
   Unity.RenderPipelines.Universal.Runtime. Rationale: D-016's outline is a URP ScriptableRendererFeature and cannot be
   written without them. The dependency is one-way and Presentation still never references a gameplay assembly."*

2. **`Contracts/CombatEvents.cs` â€” add the impulse category to `HitLanded`:**
   ```csharp
   public readonly byte ImpulseCategory;   // the attack's section 24.8 impulse class (0 light, 1 heavy, 4 Art)
   ```
   Rationale: the contact-body audio family is chosen by weight, and `InterruptClass` is not weight (every heavy in the
   catalog is Medium â€” that is why heavy landings played the light whoosh). Today the category only reaches presentation
   on `CameraImpulseRequested`, published *after* the hit, so `CombatAudioBinder` has to park the hit for a frame.

3. **`Contracts/Bosses.cs` â€” a metric separation on `ScenarioActorPlacement`:**
   ```csharp
   /// <summary>Metres from the other actor along the facing axis; 0 = use the anchor as-is.</summary>
   public float separationMetres = 0f;
   ```
   Rationale: per-weapon spacing is currently expressed as approach rows in the input timeline because placement only
   speaks in named anchors. A metric separation would let `IPracticeScenario` place the pair correctly at scenario load
   instead of walking there.

4. **`Docs/QA_MATRIX.md`** â€” the two new test files need ids: `ContactEvidenceTests` (5 tests, PlayMode Capture) and
   `HudLayoutAndTollTests` (8 tests, EditMode Presentation).

5. **`Docs/GOALS.md` / `Docs/CAPTURE_INDEX.md`** â€” the contact claim's wording should now say *"T_vis measured on the
   rendered frame from the weapon sockets; a run whose contactMethod is simContact cannot pass"*, and the analyzer's
   new exit-10 reasons (`ZERO_DAMAGE_CONTACT`, `EXPECTED_DAMAGE`, method refusal) should be listed with the others.

