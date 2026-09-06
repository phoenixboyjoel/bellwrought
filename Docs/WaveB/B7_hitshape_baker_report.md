# B7 — HitShapeBaker (F1-08)

```
Result: COMPLETE (offline). Root must regenerate, run the tests and recapture to confirm the delta collapses.
```

## 1. The defect, and why it scales with the arc

Capture `2026-09-06_3914926 player-vigil-full-kit` (method `renderSocket`, CONTACT_EARLY=1, mean -0.45, max 2)
shows the simulation registering a hit before the rendered blade arrives, ordered by arc speed: light1/light2 0,
light3/heavy -1, charged -2. Recorded as R-027.

Every attack track was a `HitShapeSynthesizer` placeholder (`HitShapeSource.Synthesized`) swept from the authored
`ProceduralArc`. That disagrees with the rendered weapon in two independent ways, both of which grow with the speed
of the arc:

1. **Timing.** The synthesized arc ramps yaw/pitch *linearly* in `u` across `[firstActiveStart, lastActiveEnd]`.
   Animation is eased. A linear arc is ahead of an eased one through the first half of the swing, and the same
   angular lead is more metres — and so more ticks — the wider and faster the sweep.
2. **Geometry.** The synthesized capsule endpoints come from `CapsuleChainLink.restA/restB.z` in attacks.json; the
   rendered ones are wherever the weapon rig puts its sockets. They are not the same numbers:

   | weapon | authored chain (attacks.json) | exported rig (`sk_*.fbx.export.json` → `weaponChain.sockets`) |
   |---|---|---|
   | vigil | 0.15 / 0.75 / 1.35 | `wpn_base` 0.10, `wpn_mid` 0.725, `wpn_tip` 1.35 |
   | maul | 0.10 / 1.05 / 1.55 | `wpn_base` 0.10, `wpn_mid` **1.20**, `wpn_tip` 1.55 |
   | glaive | 0.20 / 1.10 / 1.85 / 2.25 | `wpn_base` 0.10, `wpn_mid` 1.00, `wpn_tip` 1.75, `wpn_hook` 2.25 |

   The synthesized grip is also a fixed `(0.18 right, 0.20 forward, arc.gripHeight)` point, not the animated
   `Weapon_R` bone.

## 2. What was built

Hit shapes are now **baked from the rendered weapon's own socket motion**. The capsule HitDetection sweeps at tick N
*is* the segment between the sockets the player sees at tick N, so the simulated and rendered contact ticks agree by
construction. Nothing about the ±1-tick tolerance changed, and the charged attack is not special-cased anywhere.

Three pieces:

- **`Scripts/Combat/HitShapeBake.cs`** (runtime `Bellwrought.Combat`) — the pure bake. `SocketMotion` holds per-tick
  socket positions in the wielder's root frame; `HitShapeBake.Build` turns them into a `HitShapeTrack`
  (`HitShapeSource.Baked`, `SourceClip` = the clip name). Engine-free, so the whole geometry contract is testable in
  EditMode with no editor, no scene and no FBX. `MaxSocketError` re-derives the socket positions from the finished
  track so a frame-offset in the sampler cannot pass silently.
- **`Scripts/Combat/Editor/HitShapeBaker.cs`** (`Bellwrought.Combat.Editor`) — the Unity half. Builds the sampling
  rig exactly as `PlayerPrefabGenerator` builds the prefab (player FBX at an identity local transform under a root
  that stands in for the runtime player transform; the weapon FBX parented under `Weapon_R` with identity local TRS,
  per clips.json `attach`), samples the clip at 60 Hz, and reads `wpn_base/mid/tip(/hook)` through
  `root.InverseTransformPoint`. That root frame is exactly what `SimPoseInterpolator` moves at runtime
  (`position = SimPosition`, `rotation = Quaternion.Euler(0, yaw, 0)`), which is what `CapsuleMath.ToWorld` undoes —
  so the baked local coordinates are the rendered world coordinates minus the sim root pose, by definition.
- **`Scripts/Combat/ClipContactTable.cs`** (runtime `Bellwrought.Combat`) — reads the contact rows of
  `Art/Generated/Player/clips.json` (read-only) for the F1-08 cross-check. Hand-rolled rather than `JsonUtility`
  because clips.json writes `"contactTick": null` and `JsonUtility` cannot represent a null number: `null` must stay
  distinguishable from tick 0.

`WeaponDataGenerator` (the `[ContentGenerator(100)]` "WeaponData") now calls `HitShapeBaker.BakeAll` instead of
`CatalogLoader.SynthesizeMissingTracks`, so the generator's own report is the truth about what shipped, and the
per-attack fallbacks are named rather than hidden in a count.

### Why a ContentGenerator and not a Blender export step

The thing that has to match is what **Unity** renders — the imported clip on the imported rig, with the weapon
parented the way the prefab parents it. A Blender-side sidecar would describe Blender's pose, and every importer
setting between there and the screen (axis conversion, resample, the attach transform) would be an unverified
assumption. Sampling the imported clip removes that whole class of error. It also needs no new file under
`Art/Generated` (so `clips.json` stays byte-identical, sha256 `2fb026…c089`, verified after the change) and no
Blender run to re-bake.

Running it inside WeaponData rather than as a separate generator at order 110 is deliberate: a separate generator
would leave WeaponData warning "34 synthesized placeholders" on every regenerate even though the baker fixes them
one step later.

### Determinism

The bake is a function of the imported clip and the authored chain — never of the FBX file bytes (R-021: FBX export
is not byte-reproducible). Same clip in, same track out. The clip identity recorded on the asset is the existing
`AttackValidator.ComputeClipHash(name, length, frameRate, curveCount)`, which is clip data, not file data. The
sampler mode is chosen once per pass (see risk 1), so one regenerate never mixes two sampling paths.

### Bands, shape sets and the pass-through are untouched

`band` and `shapeSet` come straight off the `CapsuleChainLink`, exactly as the synthesizer set them, so B2's contact
bands and the fix-wave-2 zero-scale pass-through (the Maul haft registers nothing and lets the head behind it land)
behave identically. The radial ground disc of `maul.charged` / `maul.art.land` is not a segment of the weapon and
has no socket: it keeps the synthesizer's placement, band (`Head`) and shape set (1), bit for bit.

### What falls back, and loudly

An attack falls back to the synthesized placeholder — and is named in a `ctx.Warn` line — when:

- its clip is not imported by name;
- the player rig has no `Weapon_R`, or the weapon art is missing;
- a socket the chain names is not on the rig (this is the case the glaive would hit if `wpn_hook` were absent);
- the sockets do not move across the attack's own active window (the clip did not sample);
- the finished capsules are more than 1e-4 m off the sockets they were baked from.

Attacks with nothing that can hit (`player.dodge`, `player.phial`, `vigil.art.stance`, `maul.art.leap` — the four
`ArcKind.None` rows) bake to an empty track and are counted separately, not as fallbacks. That is the same answer
the synthesizer gives today.

## 3. Which attacks are baked

All 30 attacks that have hitting capsules are expected to bake; 4 have no hitting capsules and stay empty. Nothing
is expected to fall back. I could not run Unity, so this is what the code will attempt, not an observed result — the
fallback list in root's regenerate log is the answer.

| outcome | count | attacks |
|---|---|---|
| baked | 30 (expected) | every `vigil.*`, `maul.*`, `glaive.*` row with `arc.kind != None` |
| no shapes (empty track) | 4 | `player.dodge`, `player.phial`, `vigil.art.stance`, `maul.art.leap` |
| synthesized fallback | 0 (expected) | — |

## 4. Offline prediction of the fix

`kit_model.py` (scratchpad) ports `HitShapeSynthesizer`, `HitShapeBake`, `HitDetection.SweepWindow` (shape-set
filter, zero-scale pass-through, `maxSweepStep`) and `RenderSocketProbe.Measure` (0.15 m step, all chain links) and
runs every bakeable attack against the Practice Effigy hurtboxes at each kit's standoff (vigil 1.55, maul 1.75,
glaive 2.10 m). The rendered motion is a **fixture** — the authored arc, eased `u^2.75`, on the exported socket
distances — not the real FBX, so the ticks are indicative and the *shape* of the answer is the point:

- 25 of 30 attacks: synthesized delta -1 to -4 ticks, **baked delta 0**.
- `maul.charged`: baked delta -3, and it is not a bake defect — see finding 3 below.
- The six thrust rows read `T_vis = 0`, a fixture artefact (my fixture does not retract the weapon during wind-up,
  so a 2.25 m glaive already overlaps a target 2.10 m away at tick 0). Flagged for root to watch rather than claimed.

Nothing got worse under baking except the radial case, which was never measurable.

## 5. Tests written (root runs them)

`Assets/Bellwrought/Tests/EditMode/Combat/HitShapeBakeTests.cs`, assembly `Bellwrought.Tests.EditMode.Combat`
(no asmdef change, no new reference — so `Assemblies_NoForbiddenReferences` is unaffected).

| test | what it proves |
|---|---|
| `EM_HitShapeBake_CapsulesAreTheSocketsAtEveryTick` | capsule end A/B at tick N equals the `fromSocket`/`toSocket` sample at tick N to **1e-6 m** (the bake copies samples, it does not re-derive them); radius, band and shape set come from the chain; `Source == Baked`, `SourceClip` recorded; `MaxSocketError == 0` |
| `EM_HitShapeBake_CoversTheSameTicksAsTheSynthesizer` | a baked track and a synthesized one cover the same tick domain for vigil/maul/glaive rows and the baked one passes V-7 `Validate` — they are interchangeable |
| `EM_HitShapeBake_KeepsBandsAndTheZeroScalePassThrough` | maul Haft and Head bands survive the bake; the Haft still has a real positive-radius capsule and `HitDetection.BandScale` still reads 0 for it, which is what lets the head behind it land |
| `EM_HitShapeBake_RadialDiscKeepsItsSynthesizedPlacement` | `maul.charged`'s disc is byte-for-byte where the synthesizer put it, band `Head`, shape set 1 |
| `EM_HitShapeBake_MissingSocketRefusesToBake` | a missing or unsampled socket returns no track and a problem naming the socket — never a guessed capsule |
| `EM_HitShapeBake_AttacksWithNoShapesBakeEmpty` | the four `ArcKind.None` rows bake empty and are not fallbacks |
| **`EM_HitShapeBake_ChargedContactMatchesRenderedContact`** | the gate. One rendered motion, two tracks, against the effigy **body** capsule (0.85→1.45, r 0.5) at the vigil standoff 1.55 m. The simulated tick is the **real `HitDetection`** driven by the real `vigil.charged` timeline (measured as `RequestsEmitted`, so no damage/Toll policy colours it); the rendered tick is `RenderSocketProbe`'s sweep re-expressed locally. Asserts the synthesized track leads by **≥ 2 ticks** (reproducing R-027's charged row — a negative control, so the test cannot pass on a motion that happens to match the arc) and the baked track lands **within 1 tick** |
| `EM_ClipContactTable_ReadsContactWindowsAndNulls` | parses the real `clips.json`; `"contactTick": null` reads as -1, not tick 0; `clips.json` `contactTick` equals `Ticks.FirstActiveStart` for `vigil.charged` |

Expected values for the gate test, from the offline model at `RenderedEase = 2.75`:
`T_vis = 16`, `T_hit(synthesized) = 14` (delta **-2**), `T_hit(baked) = 16` (delta **0**). Both contacts land
mid-tick (u ≈ 0.60 and 0.67), deliberately away from a tick boundary where float noise could move them.

## 6. Findings root should see (not fixed here — outside F1-08)

1. **The render probe measures zero-scale bands; HitDetection does not.** `RenderSocketProbe.BuildLinks` builds a
   link for every `weapon.ChainLink(c)` with no band-scale filter, so for the Maul the *visible* contact can be the
   haft touching (`vis band = Haft` on 4 of 9 maul rows in the model) while the simulated contact is the head
   landing. The vigil capture never showed this because every vigil band is `Blade` at scale 1. Suggested fix: the
   probe should skip links whose band scales both damage and Break to 0, mirroring fix wave 2. That is B6's file.
2. **`wpn_hook` is missing from the glaive's exported socket declaration.** `sk_thorn_glaive.fbx.export.json` lists
   `bones: [... wpn_hook ...]` but `sockets: [wpn_root, wpn_base, wpn_mid, wpn_tip]` and no `socketRest` entry, while
   `weaponChain.chain` declares a `wpn_tip → wpn_hook` **Blade** link. The bone should still import as a Transform
   (`optimizeGameObjects: 0`), so the baker and the probe should both find it by name — but the sidecar is wrong and
   nothing would have caught it. B4's file.
3. **Radial shockwave windows can never satisfy a render-socket contact gate.** `maul.charged` (disc r 1.6 at
   0.24 s) and `maul.art.land` (r 2.2) register through a capsule with no rendered counterpart; the analyzer will
   read that as the simulation hitting early. Suggested fix: the contact analyzer should exclude windows whose shape
   set has no socket-backed link, or the probe should model the disc from its VFX.
4. **clips.json contact bounds are inclusive; the sim's window end is exclusive.** clips.json's own `tickRule` says
   "contactTick/contactEndTick are inclusive active-window bounds", so `contactEndTick 18` and an active window
   ending at tick 18 describe windows one tick different. The baker's cross-check therefore only reports gaps larger
   than 1 tick; if the convention is meant to be exact, one side should change.

## 7. Return format

```
Result: COMPLETE (offline). Compiles 0/0 with -WarnAsError; tests written but not run (no Unity for Wave B agents).

Work completed:
  Hit-shape tracks are baked from the rendered weapon's socket motion instead of synthesized from the authored arc.
  A new pure bake (Bellwrought.Combat.HitShapeBake + SocketMotion) turns per-tick socket positions into the
  HitShapeTrack HitDetection sweeps; a new editor baker (Bellwrought.Combat.Editor.HitShapeBaker) samples every
  attack clip at 60 Hz on the real rig (player FBX + weapon FBX under Weapon_R, exactly as the prefab generator
  builds it) and produces those positions in the same root frame SimPoseInterpolator moves. WeaponData now bakes
  and only falls back where it cannot, naming every fallback. Contact bands, shape sets, the zero-scale
  pass-through and the radial disc are unchanged. clips.json is untouched and byte-identical.

Files changed:
  Assets/Bellwrought/Scripts/Combat/HitShapeBake.cs                      new
  Assets/Bellwrought/Scripts/Combat/ClipContactTable.cs                  new
  Assets/Bellwrought/Scripts/Combat/Editor/HitShapeBaker.cs              new
  Assets/Bellwrought/Scripts/Combat/Editor/WeaponDataGenerator.cs        modified (ClipInfo public + Clip field; BakeAll replaces SynthesizeMissingTracks; report lines)
  Assets/Bellwrought/Tests/EditMode/Combat/HitShapeBakeTests.cs          new
  Docs/WaveB/B7_hitshape_baker_report.md                                 new
  (.meta files for the four new .cs files are created by root's first Unity import; Wave B agents must not hand-author GUIDs)

Commands run:
  powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Combat.Editor -OutDir C:\PFS\projects\bellwrought\Logs\offline\b7 -WarnAsError   — exit 0
  powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Combat -OutDir C:\PFS\projects\bellwrought\Logs\offline\b7 -WarnAsError — exit 0
  powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly All -OutDir C:\PFS\projects\bellwrought\Logs\offline\b7 -WarnAsError — exit 0 (33 assemblies, 0 errors 0 warnings)
  sha256sum Assets/Bellwrought/Art/Generated/Player/clips.json — 2fb0265f711562abf3dab12f52e6358573b2c3e7c0644dd7e2473203a1c0c089 (unchanged)
  (scratchpad) dotnet csc ClipContactTable.cs + a Main, run against the real clips.json — 94 rows, 0 mismatches vs a reference JSON parse
  (scratchpad) python bake_model.py / kit_model.py — offline port of synthesizer/bake/HitDetection/RenderSocketProbe

Evidence:
  Logs/offline/b7/Bellwrought.Combat_compile.log            — errors 0 warnings 0
  Logs/offline/b7/Bellwrought.Combat.Editor_compile.log     — errors 0 warnings 0
  Logs/offline/b7/Bellwrought.Tests.EditMode.Combat_compile.log — errors 0 warnings 0
  Logs/compile_offline_20260906-044947.log                  — All: 33 assemblies PASS, exit 0
  clips.json sha256 unchanged after the change (the contract held)
  ClipContactTable verified against a reference parse of the real clips.json: 94/94 rows identical, nulls preserved
  kit_model.py: baked delta 0 on 25 of 30 attacks; synthesized delta -1..-4; the one exception is the radial window (finding 3)

Remaining risks:
  1. AnimationMode in batch mode. regenerate runs Unity headless and I could not confirm AnimationMode poses a rig
     there. Mitigated, not eliminated: the baker probes one real clip across its own active window before baking
     anything, falls back to AnimationClip.SampleAnimation with a warning if AnimationMode posed nothing, and errors
     out loudly if neither works; a session that cannot enter animation mode at all (or whose sampler throws) is
     caught rather than failing the whole content pass; and every attack is separately checked for socket travel
     across its active window, so a frozen weapon can never be baked silently. If root sees "AnimationMode posed
     nothing" or "animation mode is unavailable" in the log, the bake still happened, by the other path.
  2. I could not run Unity, so no track has actually been baked from a real clip. Everything about the SAMPLING half
     is unverified: that the imported hierarchy exposes wpn_base/mid/tip (and wpn_hook on the glaive) as Transforms
     under Weapon_R, that the FBX root imports at an identity local transform, and that clip times map to ticks the
     way the Animator plays them. The bake MATHS is verified; the sampling is root's to confirm.
  3. Animator cross-fade. PlayerAnimatorDriver cross-fades into attack states over 0.045 s (~3 ticks), so for those
     first ticks the rendered pose is a blend of two clips while the baked track is the attack clip alone. Every
     player attack's active window opens later than that (the earliest, maul.art.land, opens at tick 0 but has no
     socket-backed contact), so it should not affect the gate — but it is a real residual and it is not modelled.
  4. Animator clip time advances in real seconds while the sim advances in ticks, so at frame rates other than 60
     the rendered pose is up to one tick out of phase with the baked pose. That is inherent to the architecture and
     is why the rule is ±1 tick rather than 0; the bake removes the systematic lead, not the sub-tick phase.
  5. EditMode/PlayMode tests that build the catalog in memory (CombatHarness.SharedCatalog → CatalogLoader
     .LoadInMemory) still get SYNTHESIZED tracks, because there is no rig to sample without the editor. Only the
     asset-backed catalog the game loads carries baked tracks. Any test that asserts contact timing in memory is
     testing the placeholder, not the shipped geometry; the capture gate is the real check.
  6. The gate test's rendered motion is a fixture, not the real FBX. It proves the property (identical geometry ⇒
     identical contact tick, on the real HitDetection at the real spacing) and that the property fails for the
     synthesized track. It does not prove the real clips behave like the fixture.
  7. Ownership. SHARED_CONTRACTS §9 places HitShapeBaker in Bellwrought.Editor / Scripts/Editor (B1); I put it in
     Bellwrought.Combat.Editor so it can run inside WeaponData at order 100 and keep the "0 synthesized" report
     honest. §15 assigns Scripts/Combat, Tests/EditMode/Combat and Data/Weapons to B2; I wrote in the first two.
     See the contract request below.

Shared-contract change requested:
  1. SHARED_CONTRACTS §9, the Bellwrought.Editor row currently lists `HitShapeBaker` among its contents. Requested
     text: move it to the Bellwrought.Combat.Editor row, as
       "`HitShapeBaker` (bakes HitShapeTracks from imported clip socket motion; runs inside the WeaponData
        ContentGenerator so the generator's synthesized-placeholder count is the shipped truth), `WeaponDataGenerator`"
     and amend §? "Hit truth" (the line reading "baked at 60 Hz by `Bellwrought.Editor.HitShapeBaker`") to
     "`Bellwrought.Combat.Editor.HitShapeBaker`". Boss `HurtboxTrack` baking is unaffected and can stay wherever B5
     puts it.
  2. §15 file ownership: no B7 row exists. Requested text for the ownership table, so this work has an owner:
       "| B7 Hit-shape bake | `Scripts/Combat/HitShapeBake.cs`, `Scripts/Combat/ClipContactTable.cs`,
        `Scripts/Combat/Editor/HitShapeBaker.cs`, `Tests/EditMode/Combat/HitShapeBakeTests.cs` | everything else,
        including `Data/Weapons` and the rest of `Scripts/Combat` (B2) |"
     If root would rather fold this into B2, that works too — the point is that the files are not unowned.
  3. Findings 1–4 in §6 above are requests against files I do not own (B6's RenderSocketProbe, B4's glaive export
     sidecar, B1's contact analyzer, B4's clips.json tick convention). None of them block F1-08.
```
