# J2 — the toll, on the floor

Lane J2, Wave J. Commit at start of work: `8672308` (Wave H), working tree clean.

Joel, on the Wave H build:

> "when Morrowfang does his scream attack (i think?) there is no way to tell, and i get hit several times"

---

## 1. The brief's diagnosis is wrong, and the truth is worse

The brief states:

> `TelegraphStarted` has exactly two subscribers project-wide: `TargetAnimationDriver.cs:244` (the boss's animation)
> and `CombatAudioBinder.cs:171` (audio). **No renderer consumes the floor cue.**

That is not true at `8672308`. `TelegraphStarted` has **six** subscribers, and one of them is a renderer:

| subscriber | file |
|---|---|
| boss animation | `Scripts/UI/Animation/TargetAnimationDriver.cs:244` |
| audio | `Scripts/UI/Audio/CombatAudioBinder.cs:171` |
| **VFX** | **`Scripts/UI/VFX/CombatVfxBinder.cs:56`** |
| HUD commit marker | `Scripts/UI/Hud/HudModel.cs:134` |
| camera | `Scripts/Camera/CameraModeService.cs:1086` |
| QA ledger | `Scripts/Capture/EventLedger.cs:195` |

`CombatVfxBinder.OnTelegraph` (`:205-224`) reads `e.Tag`, and for `AccessibilityTag.Undeflectable` — which both toll
branches author — it spawns `VfxKind.TelegraphBrokenRing`. That prefab exists, is generated, and is in the library.
**Something is drawn.** I verified this against `git show HEAD:` and not against the working tree.

So the cue is not missing. It is **inadequate**, in three separate ways, and the third one is the one that put Joel on
the floor:

**1a. The tell mark is a hairline, and it is dimmest exactly when the attack lands.**
`VfxPrefabGenerator.cs:56` authors `TelegraphBrokenRing` as a `LineRenderer` **0.03 m wide**, radius **0.8 → 1.6 m**,
lifetime **0.6 s**, with `VfxCue.Advance` fading its alpha as `(1 - t)`. Morrowfang's body radius is 1.10 m
(`MorrowfangTuning.cs:52`). So the entire cue is a 3 cm thread drawn **underneath the hound**, mostly hidden by the
hound, and its alpha reaches **zero at t = 0.60 s** — while the authored tell is **0.62 s**
(`MorrowfangAttackTable.cs`, catalog `windUpEnd`). The mark has finished fading out 20 ms *before* the collar hits the
stone. It fades out of the beat instead of into it.

**1b. The follow-up steps get no mark at all, and structurally cannot.**
`BossStateMachine.cs:706` publishes **one** `TelegraphStarted` per branch, at branch freeze, carrying `b.Steps[0]`'s id.
The machine's own comment says so (`:724`: *"TelegraphStarted fires once, at branch freeze, so a sound authored on a
later step … could never arrive at all"*). `collar_toll_ring_two`, `broken_toll_shards` and `broken_toll_ring_two` all
author their own `CueId` / `AccessibilityTag` / `FloorCueId` — `BranchDefinition.cs:409-411` even resolves them per
step into `StepRuntime` — and **nothing ever publishes them**. Phase two's three hits for 48 damage are announced once,
by the first one.

**1c. THE ATTACK ITSELF HAS NO RENDERER.** This is the real defect.

Collar Toll's damage does not come from the boss. `MorrowfangAttackDefinitions.cs:274-277` gives the step a
`BossHitVolume.Ring` **hazard**: a real volume that leaves the collar and crosses the floor at **9 m/s out to 8.5 m**
(`MorrowfangAttackTable.cs:168-169`), spawned as its own `ICombatant` by `BossHazardField` and swept by the one
`HitDetection` (`BossHazard.cs`, D-7). It is live for **47.7 ticks / 0.794 s** after the collar lands.

`MASTER_PROMPT.txt` §16.5 authors it in as many words:

> A bright physical pressure ring expands across the floor.

`Scripts/UI/**` contains no renderer for a `BossHazard`, for a `Ring` volume, or for anything a boss leaves behind.
I grepped the whole of `Scripts/` for it. **The ring that deals the damage is not drawn, was never drawn, and there is
no code anywhere that has ever drawn it.** Broken Toll's twelve brass shards — `ShardLanes = 3`, `ShardsPerLane = 4`,
14 m/s, 12 m range, §16.7's *"three narrow brass shard lanes"* — likewise.

That is why "there is no way to tell". There is nothing to tell *from*. The player is hit by an object that does not
exist on screen, which is exactly what §15.4 forbids ("damage outside visible contact"), and which no amount of
lengthening the 620 ms tell would have fixed.

---

## 2. What I built

Four new files under `Assets/Bellwrought/Scripts/UI/VFX/`, plus edits to the binder that the arena scene already
carries. **Zero particle systems**, so D-016's cap of three persistent emitters per arena is untouched and the arena's
count stays at **0**. Two `MeshRenderer`s, two dynamic meshes, at most six live marks (worst authored case is four).

### 2.1 The rule that keeps this from being a danger zone

Two things are drawn, for two different reasons, and they must never be confused:

| | the **tell mark** | the **hazard band** |
|---|---|---|
| what it is | the authored accessibility cue `floorcue.broken_ring` (A4 §9, SHARED_CONTRACTS §8) | the attack's own body |
| justification | an affordance, layered on the animation — governed by `THE_DANCE_SPEC.md` §6 | §16.5 authors it as a visible object; §15.4 forbids the alternative |
| motion | **contracts** from 2.97 m onto the 1.35 m strike point over the tell | **expands** from 1.35 m to 8.5 m at 9 m/s |
| brightness | 0.35 → **1.0**, brightest on the frame the collar lands | 1.0 for the whole time it can hurt, then a 0.18 s fade |
| shape | **broken** (a gap — the shared undeflectable language) | **closed** (it is the hitbox, and the hitbox is closed) |
| says | *where the collar will land* | *where the ring is, right now* |

**The tell contracts and the hazard expands, on purpose.** If both grew, the warning and the wall would speak the same
language and the player would have to read *speed* to tell them apart. Contraction is also the honest verb for what the
animation does — §16.5's tell prose is *"the collar is drawn back and struck against the ground"*.

**Neither is a prediction.** The hazard band is drawn at its live radius, never ahead of it. It is not a red zone, not a
shaded area, not a countdown, and it does not mark where the ring *will* reach. `RESEARCH_atmosphere` §11 and
`THE_DANCE_SPEC` §6 both refuse the cue that plays the attack in advance, and this does not do it.

**The error only ever runs in the player's favour.** Ring collision is 0.35 m; the drawn band is
`RingArtThicknessMetres = 0.50 m` (already authored, ratio 0.70, under SHARED_CONTRACTS §4's 0.80 ceiling). The band
you can see therefore **contains** the band that can touch you, everywhere. `TheDrawnBandContainsTheBandThatHurts`
asserts it.

Five steps get a floor row and no others. A rake, a bite, a pounce and a rush are read off the **body**; being
undeflectable is not a licence to paint the floor. `AStepWithNoFloorRowPutsNothingOnTheFloor` asserts that too.

### 2.2 What the fix buys, in milliseconds

The ring is visible for its whole travel, so distance buys reaction time — which is the DS3 grammar (Friede's frost
wave, Midir's beam): the hazard is an object on the floor and you can see it coming.

| player distance | visible ring travel before it reaches them |
|---|---|
| 2.0 m | 72 ms |
| 3.5 m (Collar Toll's `DistanceMin`) | 239 ms |
| 5.0 m | 406 ms |
| 6.5 m | 572 ms |
| 8.5 m (`DistanceMax`, = `RingMaxRadiusMetres`) | 794 ms |

Before this change every one of those cells was **0 ms**. At mid-band the ring alone now clears
`RESEARCH_boss_grammar` R16's 400–600 ms first-sight budget, *on top of* the 620 ms opening tell. Close in, the 239 ms
of ring is short — but a player at 3.5 m spent the whole 620 ms tell at arm's length from a hound planting its forelegs,
which is the tell doing its job.

**No boss timing was changed.** The tells were measured as already in range and they are left exactly as authored.

### 2.3 Files

| file | what |
|---|---|
| `Scripts/UI/VFX/FloorCueTable.cs` | the authored numbers, one row per step, each constant naming the boss-side constant it mirrors |
| `Scripts/UI/VFX/FloorCueGeometry.cs` | radius-over-time and flat-mesh building; static, Unity-object-free, fully EditMode-testable |
| `Scripts/UI/VFX/FloorCueSurface.cs` | two mesh renderers, the live marks, the material resolver |
| `Scripts/UI/VFX/FloorCueDirector.cs` | which events start and stop a mark; a plain class, like `HudModel`, so the rules are assertable against a bare `EventBus` |
| `Scripts/UI/VFX/CombatVfxBinder.cs` | owns the director, **creates** the surface, suppresses the old pooled ring for handled steps |
| `Scripts/UI/VFX/VfxPoolService.cs` | two read-only getters (`Library`, `Accessibility`) |

### 2.4 Three decisions worth stating

**A generated mesh, not a `LineRenderer` and not particles.** Particles would spend the whole D-016 budget on one
attack. A `LineRenderer` at 0.03 m is right for the existing hairline cues, but a 0.50 m band at 8.5 m radius is a
different object: `LineAlignment.View` billboards toward the camera, so the "floor ring" would stand up as a vertical
ribbon as the camera orbits. A mesh in the XZ plane has no alignment to get wrong, and "the band that is drawn contains
the band that hurts" becomes a checkable statement about vertex positions.

**The surface is created, never scene-wired.** Every scene in the repo was generated before this component existed, so
a serialized reference would be null in all of them — the exact failure this lane exists to remove. `CombatVfxBinder`
builds the surface in `OnEnable` and refills an empty serialized table with the authored defaults rather than trusting
it. The binder itself is already wired in `Scenes/Bosses/Morrowfang.unity`, `CombatLab`, `CaptureStage` and `Hub`
(GUID `e6ecded46f3acbd4e9fb02bb046356f3`), and the Wave H ARENA capture proves it subscribes and fires.

**The origin comes out of the event, not out of a guess.** `HitShapeSynthesizer.SynthesizeGroundImpact` builds the
collar-strike capsule **upright on the root**, so `HitboxActivated.Shape.A.xz` *is* the strike point. The ring is
centred on the event's own geometry rather than on wherever the boss happens to be standing when presentation looks.

**The material is borrowed, not authored.** `FloorCueSurface.ResolveCueMaterial` takes the additive line material off
the `vfx_TelegraphBrokenRing` prefab the content generator already builds — so no new asset and **no generator change**
is needed for this to draw, and the cue is the same additive unlit surface as every other cue in the game. Alpha is
pre-multiplied into the vertex colour, because additive blending (`SrcBlend One, DstBlend One`) ignores the alpha
channel.

---

## 3. The second and third rings — the brief's open question

**They do not need their own tell, and they now get their own visual beat for free.**

`TelegraphStarted` fires once per branch and structurally cannot reach a mid-branch step. `HitboxActivated`, however,
fires **per step**, on the tick that step's active window opens (`HitDetection.OpenWindow`) — for ring one, ring two
and the shard volley alike. That is the tick the collar hits the stone, and it is where the director starts each
hazard band. Ring two therefore gets a drawn, expanding ring of its own **without a second telegraph and without any
boss-side change**. `RingTwoGetsItsRingWithoutASecondTelegraph` asserts exactly this, and also asserts that the two
rings are separable: at the moment ring two is born, ring one is **4.68 m further out** and both are on the floor.

So the 60 ms follow-up tell stays 60 ms. That is correct and should not move. R16 puts recognition-then-choice at
400–600 ms on first sight; 60 ms is not a tell in any reading, and a 60 ms flash could only ever be a thing the player
learns to ignore. **The beat that makes ring two learnable is not its tell — it is watching ring one resolve while ring
two's ring leaves the collar, 0.52 s apart (0.60 s in phase two), both visible, both travelling at the same speed.**
That is the pattern, and it is now on screen.

**Considered and rejected: driving a mid-branch mark off `BossAudioCue`.** `BossStateMachine.PublishVoice` (`:733`) does
fire at each mid-branch step's own tell start, carrying `step.VoiceCueId` and the boss position, so it *would* give
ring two a 60 ms visual beat. Rejected for two reasons: 60 ms is a blink, not a tell (above); and keying floor geometry
off an **audio** contract is the coupling that makes the next rename silent — which is the whole family of defect this
wave keeps finding.

**Requested, but not required, and not requested urgently: a per-step telegraph event.** If root ever wants mid-branch
steps to carry their own authored floor cue properly, the clean shape is a new Contracts event published from
`BossStateMachine.TickAttack` beside the existing `PublishVoice` call (`:764`), carrying the step's **already-resolved**
`CueId`, `AccessibilityTag`, `CueSeverity` and `FloorCueId` plus the boss position — the fields `BranchDefinition`
already computes into `StepRuntime` (`:409-411`) and then throws away. That is a `Scripts/Bosses/**` change and is not
mine. **Nothing in this lane depends on it**; it would only let a future step author a floor shape that is not derivable
from its hazard.

---

## 4. Evidence

`Tests/EditMode/Presentation/FloorCueTests.cs`, 20 tests, `[Category("J2")]`. Every one is written to be able to fail.
The four that matter:

* **`NothingIsOnTheFloorUntilSomethingAttacks`** — the negative. A surface nobody told to draw reports 0 marks and
  0 triangles. Without this, every other assertion below could pass on a renderer that draws everything always.
* **`TheTellReachesGeometryAndSoDoesTheRing`** — the regression. Publishes the two events the boss really publishes,
  with the capsule `SynthesizeGroundImpact` really produces, and asserts triangles appear and the ring is centred on
  the strike point. **This test would have been red at Wave H.**
* **`RingTwoGetsItsRingWithoutASecondTelegraph`** — §3, as a measurement.
* **`TheRowsStillMatchTheShippedCatalog`** + **`EveryTollStepTheBossShipsHasAFloorRow`** — the drift guard.
  Presentation may not reference `Bellwrought.Bosses` (SHARED_CONTRACTS §9), so `FloorCueTable` carries **copies** of
  the boss's numbers. These re-derive every id and every tell length from the shipped export
  (`Data/Bosses/Morrowfang/morrowfang-attacks.json`) and fail when the two part company — in both directions, so a new
  toll step cannot arrive invisible the way the shard volley did.

Plus: the tell contracts while the hazard expands (both monotonic, swept in 20 ms steps); the tell is brightest on the
strike frame; the hazard holds full brightness for every frame it can hurt and none after; the drawn band contains the
collision band; the band is flat and sits on the radius it claims; nothing is appended for an undrawable band; the tell
ring is broken and the hazard ring is not; the mark budget is never exceeded; a step with no row draws nothing; a
player-owned `HitboxActivated` never throws a boss ring; and the tell mark cannot latch on (released by leaving
Telegraph/Attack, by a Break, by death, and by a timeout).

Compile, `Tools\compile_offline.ps1`:

```
Bellwrought.Presentation                  exit 0  errors 0  warnings 0
Bellwrought.Tests.EditMode.Presentation   exit 0  errors 0  warnings 0   (-WarnAsError)
```

A note on the collision ring's own geometry, found while checking that a closed drawn band is honest:
`BossHitVolume.DefaultRingSegments = 16`, so the collision ring is a 16-chord polygon whose midpoint sag is `0.0192 r`.
Against a half-thickness of 0.175 m, gaps would open at **r > 9.11 m**. The authored maximum is 8.5 m, where the sag is
0.163 m — inside the band, with 7 % margin. The ring really is closed across its whole authored life, so drawing it
closed is not a lie. If `RingMaxRadiusMetres` is ever raised past 9.1 m the *collision* develops gaps before the art
does, and that is a boss-side finding, not a presentation one.

---

## 5. What I did not verify

**I have not seen it drawn.** No Unity editor was opened, no scene was loaded, no frame was rendered, and no test was
executed. `compile_offline.ps1` is a fast filter and proves syntax and API usage only. Specifically unverified:

1. **That it appears on screen at all.** The material resolver reaches into the `vfx_TelegraphBrokenRing` prefab for a
   `LineRenderer.sharedMaterial`; I read the generator that creates it but have not loaded the asset. If that lookup
   returns null the fallback material is created from `Shader.Find`, and if *that* fails the renderer has no material
   and draws magenta. Magenta would at least be visible; nothing would not.
2. **Vertex colour.** The fade is pre-multiplied into `Mesh.colors`. URP's *Particles*/Unlit and Sprites/Default honour
   vertex colour; plain `Universal Render Pipeline/Unlit` does not, and it is third in the fallback chain. If the shipped
   line material is not the particles shader, the bands will draw at constant brightness rather than fading.
3. **Brightness and width against the real arena.** `RESEARCH_atmosphere` §3.3 records this project already hitting the
   black-not-dark artefact. A 0.50 m additive band on lit stone may be too hot or too dim; I picked the authored art
   thickness and the A5 cue-core colour rather than guessing at a new value, but the number that matters is what it
   looks like at 4.0 m / FOV 58°, and that is Joel at the keyboard.
4. **Z-fighting and occlusion.** Bands are drawn at the authored hazard heights (0.18 m ring, 0.55 m shards) above the
   hazard's own floor plane, not at the 0.06 m clearance the pooled ring cues use. I have not checked those heights
   against the arena's floor inlay geometry (`MorrowfangTuning.FloorInlayRingRadii = {3, 6, 9}`), or whether the band
   clips through the hound's legs at small radii.
5. **Cost.** Two extra renderers and two dynamic meshes rebuilt every frame while a toll is live — worst case
   ≈768 verts / 740 triangles (two 8.5 m rings at 179 segments plus twelve shards). I have not profiled it, and
   `PERFORMANCE.md` was not consulted.
6. **Behaviour in the Combat Lab and the Hub.** The binder is wired in all four scenes, so the surface is now created in
   all four. The Practice Effigy publishes `TelegraphStarted` but no toll ids, so nothing should draw there —
   `AStepWithNoFloorRowPutsNothingOnTheFloor` covers the logic, not the scene.
7. **Whether the ring reads as *Morrowfang's*.** It is pale cue-core, like every other telegraph. §16.7 wants the shards
   brass and they are; the phase-two ring is the same pale as phase one's. Whether the broken collar's amber should
   bleed into the phase-two ring is a taste call I did not make.

---

## 6. Not claimed

Whether it is readable. That is Joel at the keyboard, and it is the only test that counts.
