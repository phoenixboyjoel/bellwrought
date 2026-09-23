# J3 — the feet don't swap when walking

Lane J3, Wave J. Written 2026-09-22. Nothing here was watched in a running game: I did not open the editor and did
not run a Unity test. Every number below is measured off a file in the repository and the file is named.

Files changed: `Assets/Bellwrought/Scripts/UI/Animation/PlayerAnimationDriver.cs`,
`Assets/Bellwrought/Scripts/UI/Animation/AnimHashes.cs`,
`Assets/Bellwrought/Tests/EditMode/Presentation/LocomotionFootPlantTests.cs` (new), this file.

---

## 0. The brief's premise is wrong, and the correction matters

The brief says the walk clip's consumer was never written: `locomotion()` emits `speedMetresPerSecond` and
`metersPerCycle`, root grepped the C# tree for those two strings, found only boss hit-volume code, and concluded
nothing scales playback.

**The consumer exists.** It was written in Wave E as D-024f. The grep missed it because the consumer does not spell
the numbers the way the generator does — it reads them out of the delivered art metadata and mirrors them as named
constants:

- `Assets/Bellwrought/Scripts/Player/PlayerLocomotion.cs` — `WalkForwardSpeed 1.875`, `WalkDiagonalSpeed 1.625`,
  `WalkLateralSpeed 1.375`, `RunSpeed 3.833`, and `PlaybackRate(strafeX, strafeY, baseMoveSpeed)`, which is the
  clips.json rule applied.
- `Assets/Bellwrought/Scripts/Player/PlayerAnimatorDriver.cs:201` — writes that rate into the Animator as
  `LocomotionRate`.
- `Assets/Bellwrought/Prefabs/Player/TheUnfinished.controller:3083` — the `Locomotion` state carries
  `m_SpeedParameterActive: 1`, `m_SpeedParameter: LocomotionRate`, `m_Speed: 1`.
- `Assets/Bellwrought/Scripts/Player/Editor/PlayerPrefabGenerator.cs:325-392` (`BuildLocomotionState`) — builds the 2D Freeform Cartesian
  blend tree and places every sample at that clip's authored foot speed divided by base move speed.

And the placement is **exactly right**. Measured out of the shipped controller against the delivered art (§3): every
one of the nine moving samples sits within 0.02% of `authored m/s ÷ 4.65`. Whoever built D-024f calibrated it
correctly.

This matters because the fix root asked for — write the scaling — would have been a second implementation of a rule
that is already implemented and already correct, in an assembly that cannot reach either of the numbers it needs.
That is the defect class this wave is supposed to be closing, not a way to close it.

**The actual defect is one line of import configuration that does not exist.**

---

## 1. Root cause: the player's looping clips are imported as non-looping

`Assets/Bellwrought/Art/Generated/Player/unfinished/sk_unfinished.fbx.meta` line 33:

```yaml
clipAnimations: []
```

With `clipAnimations` empty, Unity generates a clip per FBX take using `ModelImporter.defaultClipAnimations`, whose
`loopTime` is **false**. The word `loopTime` does not appear anywhere in that meta file — I counted: zero occurrences.

A Mecanim clip with `loopTime` false does not loop. The state advances past `normalizedTime` 1 and the clip clamps to
its last keyframe. So the `Locomotion` blend-tree state plays **one** cycle — 0.800 s of walk, 0.600 s of run — and
then holds a single frozen pose for as long as the player keeps moving, while `PlayerMotor` slides the character
across the floor underneath it.

One stride, then a static pose gliding. That is "the feet don't swap when walking", in those words.

`Art/Generated/Player/clips.json` declares the loop flag the importer needs. 20 clips carry `"loop": true`, including
all eight walks, the run and the idle. **Nothing in the C# tree reads that field for the player.** I grepped for
`loopTime`, `ModelImporterClipAnimation` and `clipAnimations` across `Assets/**/*.cs`: every hit is in
`Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/MorrowfangArtImport.cs`. There is no player equivalent —
`Assets/Bellwrought/Scripts/Player/Editor/` contains one C# file, `PlayerPrefabGenerator.cs`, and it configures
the controller, never the importer.

So this is the same shape as the four other instances this wave: the art declared the fact, and the consumer was
never written. It is just a different fact than the one root identified.

### The boss proves the fix

`MorrowfangArtImport.BuildClipAnimations` (line 334) does exactly what the player lacks: it takes
`importer.defaultClipAnimations`, renames each take, and sets `c.loopTime` from the boss's own clips.json `loop`
field. The result is visible in the boss's meta file — 45 `clipAnimations` entries, 12 with `loopTime: 1`, and those
twelve are `back_loop, break_loop, dormant_loop, idle_alert_loop, idle_loop, idle_p2_loop, run_loop, strafe_l_loop,
strafe_r_loop, trot_loop, victory_loop, walk_loop`. **The hound's feet swap. The player's do not.** Same engine, same
metadata schema, one importer written and one not.

### Corroboration that nothing ever configured the player's clips

`PlayerLocomotion.ClipNameOf` and `WeaponDataGenerator.NormalizeClipName` exist to strip a `|` from clip names,
because the player's clips are called `unfinished|unfinished_walk_e_loop`. That prefix is the FBX take name, and it
only survives when clips come through `defaultClipAnimations` unedited. Morrowfang's clips have no `|`, because its
importer renames them. The `|` on every player clip is the fingerprint of an importer that was never written.

### The turn clips are not fighting anything

The brief asked. `unfinished_turn_l` / `_turn_r` are 18 ticks and `clips.json` declares them `"loop": false`, which
is what they should be — so the missing importer happens to leave them correct. `PlayerStateMachine.PivotScale`
(line 479) raises `_turnSign` only while the heading error is ≥ `TurnStallDegrees` 135°, which
`facingSpeedFree` 900 °/s resolves in about 12 ticks, and `PlayerStateMachine.cs:1063` clears the sign on any state
change. The clip cannot hold. It is cross-faded out roughly six ticks early — already recorded in that file as an
art-length request, not a defect. **No interaction with the locomotion scaling.**

---

## 2. Second defect: the blend tree's cycle lengths do not match, and the rate rule assumes they do

This one survives the import fix and has to be closed with it, or the feet still slide at low speed.

Mecanim time-synchronises a blend tree's children by normalized time: the blended cycle length is pulled between the
children's lengths as the weights move. The locomotion tree holds a **120-tick idle**, **48-tick walks** and a
**36-tick run**, every child at `m_TimeScale: 1`.

`PlayerLocomotion.ReferenceFootSpeed` (line 156) states the assumption in its own comment:

> *"Inside the walk ring the tree is blending the walk clip against the idle at the origin, which already scales the
> stride, so the reference tracks the motor exactly and the rate comes out 1."*

Half of that is true. The pose blend does scale the stride linearly with the blend weight. But the **cadence** is not
constant across that blend — it stretches toward the idle's 2.000 s — and nothing compensates, because the function
returns rate 1 there.

Writing `u` for the fraction of the way from the idle to the walk sample, the walk carries weight `u`, the stride is
`u × 1.5 m`, the blended cycle is `(1−u)×2.000 + u×0.800` seconds, and the motor is at `u × 1.875 m/s`. The ratio of
ground covered to feet travelled is

```
motor / feet = 2.5 − 1.5u
```

| where | u | motor speed | foot slide |
|---|---|---|---|
| at the walk sample | 1.00 | 1.875 m/s | **1.00×** — correct, the tree is one clip |
| half way in | 0.50 | 0.94 m/s | **1.75×** |
| just off the idle | →0 | →0 | **→2.50×** |

That band is not a corner case. It is crossed by every acceleration and deceleration (`PlayerBaseline.asset`:
`acceleration: 34`, `deceleration: 46`), it is where a partly-deflected analogue stick lives, and two authored
states sit inside it outright: the phial's 35% move scale (`m` 0.35, below the 0.403 walk ring) and the pivot's
`TurnStallScale` 0.15.

Between the walk ring and the run the same term exists but is small — 48 and 36 ticks are close, so it is about 5% at
the midpoint. It is the 120-tick idle that does the damage.

**Fix it on the tree, not in the rate rule.** Setting each child's `ChildMotion.timeScale` to
`clipLength / commonCycleLength` in `PlayerPrefabGenerator.BuildLocomotionState` makes every child one cycle length,
which makes `ReferenceFootSpeed`'s comment true instead of compensating for its being false. The alternative — adding
a stretch term to `PlaybackRate` — puts a second model of Mecanim's internals in C#, where it will drift.

---

## 3. Third, smaller: the rate is unclamped, and a locked strafe is a blur

`TheUnfinished.prefab:80` has `maxLocomotionRate: 0`, which `PlayerAnimatorDriver` reads as "unclamped". The
component's own tooltip already states the consequence: a full-speed locked lateral strafe asks for **3.38×**, which
runs the 48-tick `walk_e` cycle in 14.2 ticks — 4.2 steps per second. Speed-matched, and a blur. This is the case
root's brief anticipated ("a sprint does not produce a blur"). It is a presentation knob on a prefab field, it
changes no combat number, and it should not be touched until the two defects above are closed and the gait can
actually be watched — a clamp applied now would mask a fix rather than complete one. Flagged, not changed.

---

## 4. Evidence

### Player locomotion clips

Stride from `Docs/ASSET_MANIFEST.json` `metersPerCycle`; length from `Art/Generated/Player/clips.json` `ticks` at
60 fps (SHARED_CONTRACTS §13); sample radius read out of `Prefabs/Player/TheUnfinished.controller`; motor speed
`baseMoveSpeed: 4.65` from `Data/Weapons/rules/PlayerBaseline.asset`.

| clip | stride m/cycle | length | implied clip speed | motor ÷ clip | shipped sample radius | wanted |
|---|---|---|---|---|---|---|
| `unfinished_walk_n_loop` | 1.50 | 48 t (0.800 s) | 1.875 m/s | **2.480×** | 0.4032 | 0.4032 |
| `unfinished_walk_s_loop` | 1.50 | 48 t (0.800 s) | 1.875 m/s | **2.480×** | 0.4032 | 0.4032 |
| `unfinished_walk_ne_loop` | 1.30 | 48 t (0.800 s) | 1.625 m/s | **2.862×** | 0.3495 | 0.3495 |
| `unfinished_walk_nw_loop` | 1.30 | 48 t (0.800 s) | 1.625 m/s | **2.862×** | 0.3495 | 0.3495 |
| `unfinished_walk_se_loop` | 1.30 | 48 t (0.800 s) | 1.625 m/s | **2.862×** | 0.3495 | 0.3495 |
| `unfinished_walk_sw_loop` | 1.30 | 48 t (0.800 s) | 1.625 m/s | **2.862×** | 0.3495 | 0.3495 |
| `unfinished_walk_e_loop` | 1.10 | 48 t (0.800 s) | 1.375 m/s | **3.382×** | 0.2957 | 0.2957 |
| `unfinished_walk_w_loop` | 1.10 | 48 t (0.800 s) | 1.375 m/s | **3.382×** | 0.2957 | 0.2957 |
| `unfinished_run_loop` | 2.30 | 36 t (0.600 s) | 3.833 m/s | **1.213×** | 0.8244 | 0.8244 |
| `unfinished_idle_loop` | 0 | 120 t (2.000 s) | 0 | — | origin | origin |

**Read the "motor ÷ clip" column correctly.** It is the size of the mismatch the rate rule has to close, and
*at the samples it already closes it* — that is what the last two columns prove. The `LocomotionRate` the driver
writes is exactly this ratio, so the feet plant at any sample. The defect is not in that column. It is that (a) the
clip stops after one cycle, which is not a 2.48× error but a total one, and (b) between the idle and the ring the
denominator is not the number the rule thinks it is.

**Foot alternation in the clips is real, and measured.** `ASSET_MANIFEST.json` carries the foot plants Blender
measured off `IK_Foot_L/R` before export. Every 48-tick walk clip reads
`Foot_L [0,26] + [46,48]`, `Foot_R [0,2] + [22,48]` — right foot swinging 3–21, five frames of double support,
left foot swinging 27–45, double support again. `run_loop` is the same shape over 36 frames. Root's reading of
`locomotion()` was right: the clip is a correct alternating gait. It simply never gets to play twice.

### Boss (asked for, not owned)

`BossMotor` cruises at 4.2 m/s. `Art/Generated/Bosses/morrowfang/clips.json`:

| clip | stride m/cycle | length | implied speed | shipped 1D threshold |
|---|---|---|---|---|
| `morrowfang_idle_loop` | 0 | 132 t (2.200 s) | 0 | 0 |
| `morrowfang_walk_loop` | 1.80 | 54 t (0.900 s) | 2.000 m/s | 2 |
| `morrowfang_trot_loop` | 2.60 | 37 t (0.620 s) | 4.194 m/s | 4.194 |
| `morrowfang_run_loop` | 3.40 | 29 t (0.480 s) | 7.083 m/s | 7.083 |

The hound is in much better shape and needs a different fix from the player, so it should not be scheduled as the
same job:

1. **Its clips loop.** `MorrowfangArtImport` sets `loopTime` from clips.json. Its feet swap.
2. **It needs no playback scaling and has none.** `Morrowfang.controller` has zero states with
   `m_SpeedParameterActive: 1`. Instead the 1D tree's thresholds *are* the authored metres per second, so at a
   threshold the clip plays at rate 1 and its foot speed is exactly the parameter. That is the cleaner design of the
   two and it is worth saying so.
3. **At its own cruising speed it is effectively planted.** 4.2 m/s against the trot threshold 4.194 is
   **1.0014×** — 0.14%.
4. **It does skate between thresholds, for the same reason as the player**: 132/54/37/29-tick clips in one
   time-synchronised tree. Worst case is the idle↔walk half-way point, around 1.0 m/s: blended cycle
   (2.200+0.900)/2 = 1.550 s carrying 0.9 m of stride = 0.581 m/s of feet under 1.0 m/s of ground, a **1.72×** slide.
   `TargetAnimationDriver` smooths `Speed` (`_smoothedSpeed`, line 641) so every start, stop and reposition ramps
   through it.

**Recommendation to root:** schedule the hound's per-child `timeScale` with the player's, since it is the same one-line
change in a different generator and the same reasoning. Do not schedule a loop fix or a rate rule for it; it needs
neither.

### Compile

`Tools\compile_offline.ps1 -Assembly All` — PASS, exit 0, 53 assemblies, **0 errors, 0 warnings**, including
`Bellwrought.Presentation` and `Bellwrought.Tests.EditMode.Presentation`. This is a filter, not proof.

---

## 5. What I changed, and why it is small

The fix for §1 is an FBX import configuration in `Scripts/Player/Editor/` or `Scripts/Editor/`. The fix for §2 is in
`PlayerPrefabGenerator.BuildLocomotionState`. **Neither file is mine** — J3 owns `Scripts/UI/Animation/**` (less
`TargetAnimationDriver.cs`), locomotion tests under `Tests/**/Presentation/**`, and this document. I did not touch
them. What I could do in my own lane, I did.

### `Tests/EditMode/Presentation/LocomotionFootPlantTests.cs` (new)

Four tests against the shipped assets, none of which checks that a field exists. Two of them fail today, which is the
point.

| test | asserts | today |
|---|---|---|
| `Locomotion_EveryClipTheArtDeclaresLoopingImportsAsLooping` | every clip `clips.json` declares looping has `AnimationClip.isLooping` | **FAILS** — 20 clips, none loop |
| `Locomotion_BlendTreeChildrenShareOneCycleLength` | every blend-tree child's `length ÷ timeScale` is equal within one tick, and prints the implied slide when it is not | **FAILS** — 2.000 / 0.800 / 0.600 s |
| `Locomotion_EverySampleSitsAtItsClipsAuthoredFootSpeed` | each sample radius equals `metersPerCycle ÷ clipLength ÷ baseMoveSpeed` within 1% | passes — the regression pin on §0's good news |
| `Locomotion_StateCarriesASpeedParameterSoPlaybackCanBeScaled` | the state's speed parameter is `LocomotionRate`, its own speed is 1, the parameter's default is 1 | passes |

Together the first three are the speed-match claim, decomposed into three separately checkable conditions: if the
clips loop, and every child is one cycle length, and every sample sits at its clip's authored speed, then one authored
cycle covers exactly the ground the motor travels at every blend point. Drop any one and it does not.

**The two red tests are the deliverable, not an accident.** Root asked for a test that can return a negative. They
will go green when the importer and the child time scales land, and not before. If the gate must be green to ship an
intermediate build, mark them `[Explicit]` rather than weakening the assertion.

The fixture reads `clips.json`, `ASSET_MANIFEST.json`, `PlayerBaseline.asset` and the generated controller off disk,
and **declares no authored magnitude of its own**. It deliberately does not reference `Bellwrought.Player` — the test
assembly cannot, and a test that restated 1.875 and 4.65 would be the third copy of numbers that already live in two
places.

### `Scripts/UI/Animation/PlayerAnimationDriver.cs`

This file carried its own copy of the motor's base speed (`public const float BaseMoveSpeed = 4.65f`) and wrote
`Speed`, `StrafeX` and `StrafeY` — the pose half of the locomotion parameter set — without writing `LocomotionRate`,
the cadence half. Its own header, written in Wave E, says what that would do if the component were ever bound under
D-019: the locomotion state runs at its default rate, the authored walk ring plays at 1.375–1.875 m/s under a
4.65 m/s motor, and the feet slide by 2.48–3.38×. It is bound to nothing today (I re-ran the GUID search over every
`.unity`, `.prefab` and `.asset`: still no hit), so it is latent — but it is a loaded copy of the exact bug Joel
reported, sitting in my lane waiting for someone to bind it.

Presentation cannot compute the cadence without duplicating two magnitudes it does not own: the motor's base speed
(`PlayerBaseline.asset`, reached through `Bellwrought.Combat`) and the authored foot speed of every clip
(`clips.json`, mirrored in `Bellwrought.Player.PlayerLocomotion`). So the driver no longer writes the pose half
either. The whole locomotion parameter set now has one writer, `PlayerAnimatorDriver`, and the reason is in the file
header. `AnimHashes` keeps publishing the hashes, with a note saying who writes them.

**Where the single source of truth is.** For the authored foot speeds and strides it is the delivered art metadata —
`Assets/Bellwrought/Art/Generated/Player/clips.json` and `Docs/ASSET_MANIFEST.json`. For the motor it is
`Assets/Bellwrought/Data/Weapons/rules/PlayerBaseline.asset`. `PlayerLocomotion` is the one C# mirror of the first
and is allowed to stay the only one; `LocomotionFootPlantTests` pins the shipped blend tree to both files, so an art
re-export that moves a stride without a content regenerate now fails a test instead of sliding a foot.

---

## 6. What I could not verify

- **I have not watched the character walk.** No editor, no Unity test, no capture. Every claim above is read off a
  file.
- **The Mecanim time-synchronisation behaviour in §2 is reasoning, not a measurement I took.** It is well-established
  (it is why blend trees have a per-child time scale and a "compute thresholds from speed" button at all), and the
  numbers follow from it, but I could not run the Animator. It is falsifiable in one line inside an existing fixture:
  drive `StrafeY` to 0.2 on the shipped controller and read `GetCurrentAnimatorStateInfo(0).length`. If it reads
  ≈ 0.80 s I am wrong and §2 should be struck; if it reads ≈ 1.4 s, §2 is confirmed with its magnitude.
- **`AnimationClip.isLooping` reflecting `ModelImporterClipAnimation.loopTime` for a Generic rig** is assumed, not
  measured. It is what `Locomotion_EveryClipTheArtDeclaresLoopingImportsAsLooping` tests, so root's gate run settles
  it either way. If that test passes unexpectedly, §1 is wrong and the diagnosis needs redoing — but the absence of
  any player importer, and the surviving `|` take prefix, are hard to explain any other way.
- **I did not check whether other player clip families are hurt by the missing importer.** 20 clips declare
  `"loop": true`; I traced the consequence for the 10 locomotion ones. The per-weapon idles, the guard loops, the
  charged-hold loops and `vigil_art_stance_loop` are in the same list and will have the same problem.
- **The blend weights in §2's arithmetic assume gradient-band interpolation is linear along the idle→walk ray.** It
  is for two samples on a ray, and `PlayerBlendWeightTests` already measured that the right clips carry the weight,
  but I did not re-measure the weights themselves.
