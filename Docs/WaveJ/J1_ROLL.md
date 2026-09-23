# J1 — the roll's body, and the drink

Lane J1, Wave J. Written 2026-09-22, on the first human play feedback the project has had in five waves.

> **"The rolls dont feel great still. I want to really ROLL."**
> **"the drinking is a little slow"**

Every number below has a before, an after and a derivation. **Nothing here was run in Unity and nothing was rendered in
Blender** — see §7.

Files changed: `Assets/Bellwrought/Data/Weapons/attacks.json`, `Tools/blender/player/unfinished_anim.py`,
`Tools/blender/player/build_unfinished.py`, `Assets/Bellwrought/Scripts/Player/PlayerLocomotion.cs`,
`Assets/Bellwrought/Scripts/Player/Editor/PlayerPrefabGenerator.cs`,
`Assets/Bellwrought/Scripts/Player/Editor/PlayerArtImport.cs` (new), six test files, this file.

---

## 1. The roll is a crouch-and-slide, and that is measurable rather than a matter of taste

Wave H fixed *when* the player is invulnerable. Joel's complaint is about *what the character does*, so the first thing
this lane did was read the clip's own keyframes rather than its i-frame window.

`Tools/blender/player/unfinished_anim.py::dodge_clip`, as it stood:

| beat | ticks | what the body does |
|---|---|---|
| crouch + push | 6 | root drops 0.10 m, chest pitches 22.4° |
| "airborne tuck" | 12, 16, 21 | root drops **0.16 m**, chest pitches **38°**, feet lift 0.16 m |
| landing step | 26 | root −0.08 m, chest 18° |
| settle | 37 | stance |

**The deepest pose in the entire roll is a 38° lean with the hips 16 cm lower than standing.** Nothing goes over,
nothing inverts, the silhouette never leaves upright. The only thing that said "roll" was 2.58 m of motor travel
underneath a body that stayed standing — which is exactly the difference between a roll and a dodge-step, and exactly
what Joel described.

### 1.1 A real defect found while reading it: a 1.68 m leg stretch on every roll

The tick-6 key plants the feet in world space (`foot_l=(fl0, 0, …)`) while the authored root is already
`3.35 × (1 − (1 − 6/29)³) = **1.678 m**` along its travel. In Blender that is a correct planted foot. But
`rootMotionPolicy` is `"xz"` and `bw_export.strip_root_motion` **zeroes the planar Root curve at export**, and the foot
IK target's stored value is `authored − root`. So what ships to Unity is a foot target **1.678 m behind the body**,
interpolated into over ticks 0–6 and snapped out of over ticks 6–12.

Twelve ticks — 32% of the clip — of legs trailing a metre and a half behind the character and whipping forward. It is
also why the clip's own travel curve mattered at all: the clip used `3.35 × (1 − (1−u)³)` (a cubic ease-**out**) while
the motor uses `2.58 × Progress(u, 2)` (a symmetric sigmoid). Two different distances on two different curves.

---

## 2. What the clip is now: one revolution, locked to the motor's own curve

`dodge_clip` is rewritten. Three rules, each arithmetic rather than taste.

**Rule 1 — the revolution is locked to the motor's travel curve.** `θ(t) = 360° × Progress(t, e)` using the *same*
`Progress` (`MotionSpec.Progress`, transcribed into `dodge_progress`), the same travel window (ticks 0–29) and the same
exponent (2). A wheel whose rotation and translation share one curve cannot slip, and **a body that slips is the
"slide" this clip was**.

*Corroboration the existing numbers were already right:* 2.58 m in one revolution implies a rolling radius of
`2.58 / 2π = **0.411 m**`, which is a real tucked-human radius. The authored travel and one revolution agree without
being fitted to each other. `PlayerRollShapeTests` now pins that radius inside 0.35–0.50 m so the two cannot drift
apart silently.

**Rule 2 — the pivot is the pelvis, not the floor.** The Root bone's head sits on the ground. Spinning it about itself
is a *cartwheel*: the pelvis (0.98 m up) would swing 0.98 m ahead of the capsule at quarter-roll and 0.98 m behind it
at three-quarters, so the visual body would travel **0 → 1.67 m → 1.06 m → 2.58 m** — visibly backwards between ticks
11 and 19. The clip therefore carries a planar Root term of `−0.98 × sin(θ) × direction`, which is exactly the pivot's
own swing cancelled.

| tick | θ | root planar (m) | root z (m) | pelvis world z (m) |
|---|---|---|---|---|
| 0 | 0.0° | 0.000 | −0.030 | 0.950 |
| 3 | 4.7° | −0.081 | −0.174 | 0.803 |
| 7 | 33.1° | −0.535 | −0.143 | 0.678 |
| 11 | 97.9° | **−0.971** | 0.794 | 0.660 |
| 14 | 167.6° | −0.210 | 1.617 | 0.660 |
| 17 | 240.3° | 0.851 | 1.146 | 0.660 |
| 20 | 299.4° | 0.854 | 0.208 | 0.689 |
| 24 | 345.0° | 0.253 | −0.216 | 0.730 |
| 29 | 360.0° | 0.000 | −0.258 | 0.722 |
| 34 | 360.0° | 0.000 | −0.124 | 0.856 |
| 42 | 360.0° | 0.000 | −0.030 | 0.950 |

**This is why `rootMotionPolicy` becomes `"none"`.** It is not travel — the motor still owns every metre the player
covers, unchanged — it is the body's turning centre being kept over the capsule, and a stripped planar curve would
delete precisely the correction. `PlayerPrefabGenerator.AllowedRootMotionPolicies` already permits `"none"`.

The mesh-to-hurtbox divergence this implies is bounded by 0.98 m and **is confined to the invulnerable window**: at
tick 26, where the i-frames end, θ = 355.3° and the correction is 0.07 m. The player's hurtbox is a fixed capsule read
from the baseline (`hurtboxBodyRadius`, `chestHeight`), never from the clip, so nothing in hit detection moves.

**Rule 3 — the body rides at a fixed height while it is over.** `root z = ride(tuck) − 0.98 × cos θ` holds the pelvis
at `ride`: 0.95 m standing, `ROLL_RIDE_HEIGHT = 0.66 m` while tucked. That is the one number in the clip that
arithmetic cannot settle — it decides whether anything grazes the floor at the inversion — and it is a single named
constant so root can move it after one look at the preview.

**The euler schedule is not a style choice.** The poser resolves each key's euler against the previous one with
Blender's `compatible_eul`, which only corrects a difference **greater than 3π/2 (270°)**. A uniform 90° schedule lands
*exactly* on that threshold at the 270 → 360 step and would silently unwind the last quarter of the revolution. The
authored schedule's largest step is **72.7°** (tick 14 → 17).

### 2.1 Where the body is through the window — the check the brief asked for

Travel window ticks 0–29, `dodgeEaseExponent` 2, 2.58 m:

| tick | travel | % of travel | θ |
|---|---|---|---|
| 1 | 0.003 m | 0.1% | 0.5° |
| 5 | 0.107 m | 4.1% | 15° |
| 8 | 0.327 m | 12.7% | 46° |
| 11 | 0.702 m | 27.2% | 98° |
| 14 | 1.201 m | 46.6% | 168° |
| 20 | 2.146 m | 83.2% | 299° |
| 26 | 2.546 m | 98.7% | 355° |
| 29 | 2.580 m | 100% | 360° |

- **98.7% of the travel is now inside the i-frames** (it was 87.3% at `[0, 21)`). Smoothstep would put 97.0% inside the
  same window, so the *window*, not the curve, is what puts the travel there now. **Wave F's
  `TheAuthoredEaseExponentMovesTravelIntoTheIFrames` test is dead**: it required 5 points of separation and there are
  1.7. It is rewritten rather than re-thresholded (§6).
- The first 5 ticks cover 0.107 m — the roll does not move its own capsule radius (0.38 m) until tick ~11. Peak speed
  is `e × 2.58 / (29/60) = 10.68 m/s = 2.30× a run`.

**`dodgeEaseExponent` is NOT moved, and that is a decision rather than an omission.** Nothing in
`RESEARCH_frame_data.md` sources a DS3 velocity profile (§2.5 is explicit: no distance in metres was established), so
any value I picked would be taste wearing a derivation. What the lane did instead is make the curve *legible*: because
the revolution is locked to it, the eased start is now visibly the push-off rather than a stall. **It is the knob to
reach for if the launch still reads soft, and it is named in the data.**

---

## 3. The period: 37 → 42 ticks

The measured gap was 5 ticks and the brief asked me to decide it with evidence. I lengthened it. The reasons, in order
of weight:

1. **The beat Joel is missing gains the most.** The clip has four readable beats (gather / over / land / rise). At 37
   ticks the "over" beat gets 15 and the rise gets 8. At 42 they get 19 and 13 — +27% and +63% on the two beats that
   *are* the roll.
2. **Three derived approximations become the source's own numbers at once.** Holding Wave H's 16-tick naked tail — a
   reaction-time quantity that does not scale with clip length — against DS3's own 42-tick period gives `42 − 16 = 26`,
   which is DS3's own i-frame count. Period, count and tail all land on wikidot's `Action (60 FPS)` row exactly.
3. **The cost is paid entirely inside the invulnerable window.** Vulnerable-and-committed time is 16 ticks before and
   16 ticks after. A longer roll therefore takes **no extra risk**; what it costs is five more ticks before the next
   action, and a chained-roll speed of `2.58 / (42/60) = 3.686 m/s = 0.793×` a run where it was 0.900×. Spam gets
   strictly worse, which is the direction R-054 / R-061 point.

### 3.1 Every number that moved with it

| field | was | now | derivation |
|---|---|---|---|
| `dodgeDurationSeconds` | 0.62 (37 t) | **0.70 (42 t)** | DS3's roll period (wikidot `Roll Cancel 42`) |
| `dodgeLateCancelSeconds` | 0.62 | **0.70** | = the clip's own end; Wave F's rule, unchanged |
| `dodgeIFrameStart` | 0.0 | **0.0 — UNCHANGED** | Wave H's headline fix; DS3's own value |
| `dodgeIFrameEnd` | 0.35 (21 t) | **0.4333 (26 t)** | 42 − 16, the tail held at its absolute value |
| `dodgeAttackEarliestSeconds` | 0.35 | **0.4333** | "where the i-frames end" (BALANCE §2), followed not renumbered |
| `regenDelaySeconds` | 0.6333 (38 t) | **0.7167 (43 t)** | one tick past the period — H1's rule, applied to the new period |
| `player.dodge.expectedClipLength` | 0.62 | **0.70** | the clip |
| `player.dodge.recoveryEnd` | 0.62 | **0.70** | the clip |
| `dodgeTravelMetres` / `dodgeTravelEndSeconds` / `dodgeEaseExponent` / `dodgeStamina` | — | **unchanged** | §2.1, §3.3 |

Tick conversions (`round(t × 60)`): 0.70 → 42.0; 0.4333 → 25.998 → 26; 0.7167 → 43.002 → 43. No new bit-collision:
0.7167 is not equal to any other authored field. `dodgeDurationSeconds == dodgeLateCancelSeconds == 0.70` is the
*intended* identity Wave F authored and is stated as such.

### 3.2 The regen delay had to move, and leaving it would have been the bug

`PlayerResources.TrySpend` sets `_regenBlockedUntil = tick + RegenDelayTicks`. At 38 ticks against a 42-tick roll
cadence, a chained roll would regenerate on **4 ticks of every cadence = +2.7 stamina a roll** — which is the refund
H1's whole §2 argument exists to keep at exactly zero. At 43 it is 0.0, and 43 is one tick past the period for the same
legibility reason H1 chose 38 over 37.

### 3.3 The stamina model, and the one place it now fails

Computed on the real `PlayerResources`, tightest legal placement (roll 0, roll +42, light1 +84, light2 +104):

| band | load | cycle | Wave H net | **Wave J net** |
|---|---|---|---|---|
| **sustain** (the authored clear rate) | 2 rolls + 1 light | 171 t (bare branch cadence) | +5.3 | **−4.7** |
| **sustain** | 2 rolls + 1 light | 193 t (with H4's rest) | — | **+10.0** |
| **sustain** | 2 rolls + 1 light | 219 t (phase 2 with rest) | — | **+27.3** |
| **burst** | 2 rolls + 2 lights | 193 t | — | **−18.3, funds 4 cycles** |
| **spam** | roll at its own cadence | 42 t | +0.0 | **+0.0** |

**Stated plainly, because it is the one requirement I moved rather than met:** on the *bare* 171-tick branch cadence
the sustain band goes from +5.3 to −4.7. The roll grew by five ticks and its regen blackout grew with it, which costs
10 stamina of supply a cycle, and no arithmetic recovers that without breaking either the "chained roll refunds zero"
identity or DS3's 10%-of-bar roll cost.

I did not fix it by shrinking the delay, and I did not hide it. **The 171-tick model was already superseded inside
Wave H**: lane H4 replaced Wave G's one-in-three rest beat with a per-attack rest roll whose expected added neutral is
0.365 s a branch (`BALANCE.md` §9, 2026-09-22), so the cycle the fight actually produces is 193 ticks, where the same
load is +10.0. `PlayerRollAnswersTheFightTests` now reports both columns and asserts against the cycle with the rest in
it, with the bare figure printed underneath. **If H4's rest odds are retuned downward, this is the number that binds
first.**

Also severed while I was here: `restBeatSeconds` 1.20 s was derived from the phial's 1.15 s drink ("the rest is exactly
the window a heal fits inside", BALANCE §9). H4 replaced that construct, so §4 below does not disturb it — but the
BALANCE row at line 602 still carries the dead derivation and root should retire it.

### 3.4 What it does against the boss

Margin = i-frame ticks − the step's active ticks, on Morrowfang's contract export:

| step family | active | Wave G | Wave H | **Wave J** |
|---|---|---|---|---|
| toll rings | 3–4 t | +14 … +15 | +17 … +18 | **+22 … +23** |
| jaw snap, bites, pounces | 7–8 t | +10 … +11 | +13 … +14 | **+18 … +19** |
| the four 15-tick rake steps | 15 t | +3 | +6 | **+11** |
| rushes, arcs, chain return | 60–93 t | −42 … −75 | −39 … −72 | **−34 … −67** |

The long sweeps stay negative and that is correct — a 93-tick arc is a spatial problem answered by travel, not by any
window. Travel headroom also opened: the Glaive bound (`4.65 × 1.08 × period/60 ÷ 1.12`) relaxes from **2.765 m to
3.139 m**, so 2.58 m now sits 18% inside it rather than 7%. **This lane spent none of it.** Joel asked for a roll, not
for more distance, and R-061 is still open.

---

## 4. "The drinking is a little slow" — one number, and a clip that stopped moving

### 4.1 Which of the four it is

`phialDurationSeconds 1.15`, `phialApplySeconds 0.78`, `phialCancelFromSeconds 0.85`, `phialMoveSpeedScale 0.35`.

**It is the apply point, and the catalog says so.** Every player action's payoff — its first active tick as a fraction
of its own recovery — measured across all 30 rows that have one:

| | fraction |
|---|---|
| kit mean | 0.310 |
| kit median | 0.338 |
| **kit maximum** (`maul.heavy`, the game's largest commitment) | **0.493** |
| **the phial** (0.78 / 1.15) | **0.678** |

The phial's payoff lands later, relative to its own commitment, than **anything else in the game**, by 1.37× the
kit's own maximum and 2.0× its median. "Press, then wait 780 ms to find out whether it worked" is what reads as slow
in a game where a boss contact arrives in 200 ms.

Second measurement, from the clip: the reach-for-the-flask beat ran **33 ticks (0.55 s)** before the flask began to
rise. That is a longer wind-up than every attack in the kit except `maul.heavy`'s 0.68 s. **The player spent longer
reaching for a bottle than winding up a two-handed maul.**

### 4.2 Why 0.40 s exactly — two derivations, 0.7 ticks apart

1. The kit's **median wind-up** is 0.165 s = 10 ticks. The heal clip's authored raise-and-drink is 14 ticks. `10 + 14 =
   24 ticks = 0.400 s`, and every tick taken out comes out of the *reach*, which is where the excess was.
2. `24 / 69 = 0.348` payoff fraction, against the kit's **median payoff fraction of 0.338**.

0.400 × 60 = 24.0 exactly.

### 4.3 What did not move, and why

`phialDurationSeconds`, `phialCancelFromSeconds`, `phialMoveSpeedScale` and `bufferPhialTicks` are all unchanged. The
brief's own distinction is that making the heal *safer* is a balance change and making it feel *quicker* need not be —
and the apply point is the only one of the four that does not move the commitment. The player is still locked to tick
51 before Dodge/Guard open and to tick 69 before free movement and offence, so the punish window this action fits
inside is the same one it fitted before: **69 ticks sits inside the Medium punish band (73–78) with 4–9 ticks of margin
and has never fitted a Light one (47–57)**. Shortening the total would move the phial into the Light band, which is a
balance decision and not mine to take unilaterally.

**What it does change, stated rather than buried:** the window in which a boss can *deny* the heal halves, 47 ticks →
24. Denial was already the soft half of the risk — spec §12.10 consumes the charge at the application event only, so an
interrupted phial costs time and the hit but never a charge — and the late apply point was silently acting as a denial
gate the spec had already declined to author.

### 4.4 The other half of "slow" was the clip freezing

`heal_clip`'s beats were pinned at `ev−14 / ev / ev+8` = ticks 33 / 47 / 55 of a 69-tick clip. **The last 14 ticks
(0.233 s, a fifth of a commitment the player cannot attack out of) were a held stance — no motion at all.** Moving the
apply to 24 without re-keying would have grown that dead tail to 37 ticks (54% of the clip).

The beats are now fractions of the clip: **0 → 10 (reach) → 24 (drink, the application event) → 33 → 51 → 69**. The
last recovery beat lands on tick 51, which is `phialCancelFromTick` — the flask reaches the hip exactly as the cancel
opens. That was not aimed at; the fractions produced it.

`PhialEvent(Applied)` already fires at the apply tick, so the HUD and J2's VFX follow the new timing with no cross-lane
ask.

---

## 5. J3's two findings, landed (handed to this lane mid-wave)

### 5.1 The player's looping clips imported as NON-looping — new `Scripts/Player/Editor/PlayerArtImport.cs`

`sk_unfinished.fbx.meta` carried `clipAnimations: []`, so Unity fell back to `defaultClipAnimations` where `loopTime`
is false; the word `loopTime` appeared **zero times** in that file. A non-looping Mecanim clip plays one cycle and
clamps on its last frame, so the player took exactly one stride (0.800 s walk, 0.600 s run) and then glided on a frozen
pose. That is Joel's "the feet dont swap when walking", literally.

`PlayerArtImport` is `[ContentGenerator(190)]` — before `PlayerPrefab` (200) — modelled on `MorrowfangArtImport`. It
**reads `clips.json`'s `loop` flag** and never lists clip names: a second hand-maintained list of which clips loop is
exactly how this class of defect starts, and the 20 looping clips include three per-weapon idles, five guard loops,
three charged-hold loops and `vigil_art_stance_loop`, not just the ten locomotion clips. It also names the takes
(stripping the `|` prefix), forces `animationCompression = Off` (the same D-021 reasoning the boss got, for the same
four-frame contact poses), keeps `optimizeGameObjects` off so the nine sockets survive, and leaves all three
`keepOriginal*` flags on so the importer adds no second opinion about the root the exporter already handled.

It warns on any take missing from `clips.json` and on any clip `clips.json` calls looping that the FBX does not carry.

**Checked, not assumed, for the other ten:** the per-weapon `idle_loop`, `guard_loop`, `charged_hold_loop` and
`vigil_art_stance_loop` rows are all `loop: true` in `bw_clips` and all run through the same path, so they were broken
in the same way and are fixed by the same read. `guard_loop` clamping on its last frame is why a held guard has looked
static.

### 5.2 The locomotion blend tree time-synchronises children of different lengths

`BuildLocomotionState` built the tree with the default per-child `timeScale` over a 120-tick idle, eight 48-tick walks
and a 36-tick run. Mecanim time-synchronises blend-tree children by normalized time, so the blended cycle is pulled
between those lengths, while `PlayerLocomotion.ReferenceFootSpeed` returns rate 1 across the whole inside of the walk
ring on the assumption that the cadence is constant there. The two together are a slide of 1.75× at half stick rising
toward 2.5× near idle.

`NormaliseCycleLengths` now sets each child's `timeScale` to `clipTicks / 48`. **The walk cycle is forced, not chosen:**
the ring's nine sample radii are `authored speed / base speed`, so a walk clip at its own sample must keep its authored
48-tick cycle or all nine radii move. J3's calibration is therefore untouched.

The run is the one moving clip whose length is not the walk's, so its *effective* foot speed changes: 2.3 m per 48
ticks, not per 36. `PlayerLocomotion.RunEffectiveSpeed = RunSpeed × RunCycleTicks / WalkCycleTicks = 2.875 m/s` is
derived, never typed, and `RunSample` and `ReferenceFootSpeed`'s outer branch both read it. **Its on-screen cadence is
unchanged and there is now a test that says so:** `0.75 × 1.617 = 1.213 = 4.65 / 3.833`. The timeScale and the rate are
two halves of one correction, not two opinions.

**KNOWN COST, and root must look at it before shipping.** The idle is 120 ticks and is scaled **2.5×** by this. At a
standstill the idle is the only weighted child, so the breathing loop runs two and a half times fast. The generator
logs the rescale every run and warns above 1.5×. The remedy is art, not code, and there are three options:

* re-author `idle_loop` at 48 ticks (`bw_clips.SHARED_CLIPS`), or
* give the tree's origin a short dedicated stand loop, or
* if J3's falsification probe shows Unity does **not** time-sync — read `GetCurrentAnimatorStateInfo(0).length` at
  `StrafeY = 0.2`; about 0.80 s means J3 is wrong — revert `NormaliseCycleLengths` and keep only §5.1.

I could not run that probe. **§5.1 stands on its own regardless; §5.2 rests on J3's reasoning and my arithmetic, and
the idle is where it costs if the reasoning is wrong.**

Also done: the stale comment at `PlayerPrefabGenerator.cs:216` naming `PlayerAnimationDriver` as the parameter writer
now names `Bellwrought.Player.PlayerAnimatorDriver` and records why the Presentation copy was removed.

---

## 6. Tests

Updated in this lane (all owned):

| file | what changed |
|---|---|
| `Tests/EditMode/Player/PlayerRollShapeTests.cs` | 37→42, 21→26, the tail asserted as `duration − iFrameEnd == 16` (the rule, not the wave); **`TheAuthoredEaseExponentMovesTravelIntoTheIFrames` rewritten as `TheEaseExponentIsTheRollsOwnShapeAndTheClipIsLockedToIt`** — its 5-point premise is dead at a window covering 98.7% of travel (§2.1), so rather than re-threshold it, it now prints the launch profile and pins the implied rolling radius inside 0.35–0.50 m |
| `Tests/EditMode/Player/PlayerRollAnswersTheFightTests.cs` | the DS3 comparison table gains a Wave J column (all four rows now match DS3); the BEFORE arm becomes **Wave H's** shipping catalog, not Wave G's, because that is the build Joel played; the stamina model gains the H4 rest column and asserts against it, printing the bare-cycle deficit (§3.3) |
| `Tests/EditMode/Player/PlayerCommitmentTests.cs` | prose only — every assertion was already derived from the baseline, so the rule survived the period change untouched |
| `Tests/EditMode/Combat/DodgeWindowTests.cs` | boundaries 20/21/36/37 → 25/26/41/42; dodge attack 21 → 26; duration 0.62 s → 0.70 s |
| `Tests/EditMode/Combat/StaminaTests.cs` | regen resumes at tick 44, not 39 |
| `Tests/PlayMode/Combat/DodgeTests.cs` | i-frame flip at 25/26, tail probe at 41 |
| `Tests/EditMode/Player/PlayerLocomotionTests.cs` | the run sample and the full-speed rate against `RunEffectiveSpeed`, plus the new "normalising must not change what the run clip plays at" check |
| `Tests/EditMode/Player/PlayerLocomotionControllerTests.cs` | the run child's sample assertion re-worded to the effective speed |

**Tests outside this lane that these changes break.** I could not reach them; each is one constant.

| file:line | asserts | new value |
|---|---|---|
| `Tests/EditMode/Combat/AttackTimelineTests.cs:238` | `RegenDelayTicks == 38` | **43** |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:245` | `DodgeDurationTicks == 37`, `DodgeIFrameEndTick == 21` | **42**, **26** |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:246` | `DodgeAttackEarliestTick == 21` | **26** |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:248` | `DodgeLateCancelTick == 37` | **42** |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:251` | `PhialApplyTick == 47` | **24** |
| `Tests/PlayMode/Combat/PhialTests.cs:2-3, 51-55` | the heal lands at tick 47 (0.78 s) | tick **24** (0.40 s); the step counts before the assertion move with it |

`InputBufferTests` and `MorrowfangPunishLadderTests` are **not** in this list and should still pass: neither reads the
roll's period, and the cancel ladder (H1 §3) is untouched by this lane.

---

## 7. What root must run in Blender and Unity

**In order.** Nothing in §1–§4's art half is real until the first two steps run.

1. **One edit in a file this lane does not own** — `Tools/blender/bw_pipeline/bw_clips.py`, and everything else is
   blocked on it:
   ```
   BASELINE = { "dodge": 0.62, ... }   ->   BASELINE = { "dodge": 0.70, ... }
   ```
   Without it the clip is authored at 37 ticks while `attacks.json` says 42, and `PlayerPrefabGenerator.CrossCheckClips`
   warns `clip 'unfinished_dodge_fwd' is 37 ticks in art but the attack data expects 42`, and `expectedClipLength`
   validation fails. See §8 for the other two requests in that file.
2. **`Tools\rebuild_art.ps1`** for the player subject. Expected results:
   * `unfinished_dodge_fwd / _back / _left / _right` — **42 ticks each** (was 37), `rootMotionPolicy` **`"none"`** (was
     `"xz"`), `iFrames [0, 26]` (was `[10, 23]`), `travelMetres` **2.58** (was 3.35), plus new `revolutionDegrees 360`,
     `revolutionEndTick 29`, `rideHeightMetres 0.66`, `rootPlanarPeakMetres 0.98`, `spinSchedule`.
   * `unfinished_heal` — 69 ticks (unchanged), `applicationTick` **24** (was 47), new `raiseTicks 14`.
   * `unfinished_dodge` (the alias row) follows `dodge_fwd`.
3. **`Tools\validate_art.ps1 -Strict`.** Expected clean. If it reports `movementCurve` on a dodge clip, the policy
   change did not take.
4. **Look at the preview contact sheets for `dodge_fwd` at ticks 11, 14, 17 and 20.** This is the one thing arithmetic
   could not settle and it needs a human eye: **does any part of the body go through the floor at the inversion?** If
   it does, raise `ROLL_RIDE_HEIGHT` in `Tools/blender/player/unfinished_anim.py` (0.66 → 0.72 clears a body folded
   within 0.72 m of the pelvis) and re-run step 2. If the body floats instead, lower it. That constant exists so this
   is a one-line fix.
5. **Also check the last frame of `dodge_fwd`.** If the character appears to *unwind* over ticks 24–42 instead of
   completing the turn, Blender's `compatible_eul` did not resolve the 345° → 360° key and the schedule in `_ROLL_KEYS`
   needs a smaller final step. I sized every step ≤ 72.7° against a 270° threshold specifically to avoid this, but it is
   the failure I would look for first.
6. **`Tools\regenerate_unity_content.ps1`** (after `activate_profile.ps1`). New generator `PlayerArtImport` runs at 190
   and reimports `sk_unfinished.fbx`; expect `20 looping` in its log line and a non-empty `clipAnimations` in the
   `.meta`. `PlayerPrefab` then logs the blend-tree rescale and **will warn** `'unfinished_idle_loop' is time-scaled
   2.50x` — that warning is §5.2's known cost, not a regression to chase.
7. **Apply the six out-of-lane test constants in §6** before running the gate.
8. **`run_editmode_tests.ps1` / `run_playmode_tests.ps1`.** `LocomotionFootPlantTests` tests 1 and 2 should turn green.

Offline compile is a filter, not proof, and it passed: `Bellwrought.Contracts`, `Core`, `Combat`, `Player`, `Editor`,
`Combat.Editor`, `Player.Editor`, `Tests.Combat.Support`, `Tests.EditMode.Player`, `Tests.EditMode.Combat`,
`Tests.PlayMode.Combat` — 0 errors, 0 warnings. `python -m py_compile` passes for both Blender files.

---

## 8. Shared-contract / cross-lane requests

1. **`Tools/blender/bw_pipeline/bw_clips.py` — `BASELINE["dodge"] = 0.62 → 0.70`.** Blocking, see §7.1.
2. **`Tools/blender/bw_pipeline/bw_clips.py` — retire `DODGE_IFRAMES` and `HEAL_EVENT_TICK`.** Both are now
   unreferenced: `unfinished_anim.py` and `build_unfinished.py` read this lane's mirrors of `attacks.json` instead.
   They currently carry Wave F's `[10, 23]` and 0.78 s, which disagree with the shipping data — a stale constant that
   still parses is a trap.
3. **`Tools/blender/bw_pipeline/bw_clips.py` — `idle_loop` 2.0 s → 0.8 s**, *or* a new 48-tick `stand_loop` for the
   blend tree's origin. §5.2's known cost. Root's call; it is an art decision, not a code one.
4. **`Docs/BALANCE.md` line 602** — `restBeatSeconds`'s derivation ("the Mourning Phial takes 1.15 s to drink, so the
   rest is exactly the window a heal fits inside") is dead twice over: H4 replaced the construct, and this lane moved
   the phial's apply point. Root owns `Docs/**`.
5. **`SHARED_CONTRACTS.md` §13** currently says the exporter "zeroes the Root XZ F-curves before FBX export
   (motor-applied displacement)" as though it were universal. It is per-clip (`rootMotionPolicy`), and the player dodge
   is now the first player clip to use `"none"` **with a non-zero authored planar curve that is a body-centre
   compensation rather than travel** (§2, rule 2). Worth one sentence so the next reader does not treat a non-zero
   planar Root curve as a defect.

---

## 9. What I could not verify

1. **Nothing here was run.** No Unity editor, no Unity tests, no Blender. The offline compile passed and the
   toolchain's own contract says that is a filter, not proof.
2. **The clip has never been rendered.** Every pose in `_ROLL_KEYS` is forward kinematics I computed on paper against a
   rig I cannot evaluate. The root trajectory, the spin schedule and the euler-step safety margin are arithmetic and I
   stand behind them; **the poses are not**, and §7.4 and §7.5 are the two specific things a human has to look at.
3. **J3's blend-tree time-sync claim is unmeasured** and my change rests on it. §5.2 carries the one-line falsification
   and the revert.
4. **The sustain band on the bare 171-tick cycle is now negative** (§3.3). I argued it away with H4's rest model rather
   than fixing it, and I believe the argument, but it is a requirement a previous wave asserted and this one does not.
5. **Whether any of this feels right.** Five waves of tuning have now moved with one human play session in the loop,
   and this lane spent it.

---

## Remaining risks

**Nobody has felt any of this.** Every number is derived; not one was measured at a keyboard, and the clip that carries
the whole answer to "I want to really ROLL" has never been drawn.

**The number I would most expect Joel to still dislike is the roll's 42-tick commitment — specifically
`dodgeLateCancelSeconds 0.70`.** It is the only thing in this lane that makes the roll *slower* to a player's hands. He
said the roll does not feel great and I have answered with a body that does more and a period that lets him act 83 ms
later; if the new clip does not carry its own length, that 83 ms is exactly what he will feel instead. The i-frame
count follows the period mechanically, so if 42 goes back to 37 the window goes back to 21 with it — that is one row in
`attacks.json` and one in `bw_clips.py`, and `regenDelaySeconds` must follow it to 38 in the same commit or the chained
roll starts refunding again.

Second most likely: the **2.5× idle** (§5.2). It is a visible regression, it is the price of fixing the walk, and it
has a named remedy nobody has chosen yet.
