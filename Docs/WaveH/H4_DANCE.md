# H4 — the fight's shape

Lane H4 · Wave H · 2026-09-22 · owns `Scripts/Bosses/**`, `Data/Bosses/**`, `Tests/**/Bosses/**`

Brief: close the kiting exploit (`SOULSLIKE_SPEC.md` §3), replace Wave G's approximated rest beat with the real
mechanism (§6), make strings self-terminate geometrically, audit the per-attack tracking budgets, and fix a generated
export that has now produced two wrong conclusions in two waves.

**No health, tell length, damage, Break, guard-pressure, stamina, recovery or i-frame value moved.** Neither did the
boss's `BaseMoveSpeed`. Everything below is geometry, selection data, or the moment at which an existing number is
allowed to act.

---

## 1. Root's unverified hypothesis: TRUE, and understated

Root wrote:

> "A hypothesis root did NOT verify, and you must test rather than assume: that branch legality is evaluated at
> *selection* while tells run 0.42-1.18 s, so one roll (2.58 m in 0.49 s) walks the player out of a 2.6-3.4 m melee
> gate during the wind-up and the attack whiffs into empty floor."

**Verified, by reading the code and by closed-form arithmetic over the committed data.** The mechanism is real and it
is not confined to the melee gate.

`BossEncounter.Tick`'s `case BossState.Telegraph:` turns the body and moves nothing. `MorrowfangDriver.ApplyMotion`
returns early while `sinceBody < Motion.StartSecondsAfterTell`, and every authored `StartSecondsAfterTell` is measured
from the tell **end**. So:

> **The boss stands perfectly still for the whole of every wind-up — 0.42 s to 1.18 s, on every branch in the kit.**

Every attack therefore hands a retreating player 1.7-5.5 m of free separation *before its geometry starts*, and
legality was tested before all of it.

### 1.1 Measured: the share of each branch's own band it can still reach

`MorrowfangKitingTests.TheKitCanReachAPlayerWhoIsLeaving`. Closed form over the shipping branch data, the shipping
placeholder hit geometry (`MorrowfangAttackDefinitions`) and the player's own `Data/Weapons/attacks.json`. Read as
"from what fraction of this branch's authored distance band can its first step still make contact?"

| branch | band m | stand | one roll on the tell (react 0.34 s) | **chained rolls (the spam arm)** | run |
|---|---|---|---|---|---|
| bell_jaw_snap | 0.0-2.6 | 100% → 100% | 98% → 100% | **17% → 87%** | 25% → 95% |
| chain_pounce | 4.5-11.0 | 100% → 100% | 84% → 84% | **0% → 44%** | 0% → 39% |
| collar_toll | 3.5-8.5 | 100% → 100% | 67% → 67% | **48% → 48%** | 42% → 42% |
| dragging_circle | 2.5-7.0 | *arc: spatial, excluded* | | | |
| foreclaw_rake | 0.0-3.4 | 100% → 100% | 58% → 100% | **33% → 100%** | 18% → 86% |
| rake_bite_delay | 0.0-3.2 | 100% → 100% | 62% → 100% | **35% → 100%** | 19% → 92% |
| shoulder_rush | 6.0-14.0 | 100% → 100% | 86% → 100% | **21% → 65%** | 8% → 52% |
| broken_toll | 3.5-12.0 | 59% → 59% | 39% → 39% | **28% → 28%** | 25% → 25% |
| chain_reversal | 2.5-7.0 | *arc: spatial, excluded* | | | |
| first_toll_frenzy | 0.0-14.0 | 27% → 44% | 14% → 31% | **8% → 25%** | 4% → 21% |
| twin_pounce | 4.0-11.0 | 100% → 100% | 85% → 85% | **0% → 48%** | 0% → 44% |

| retreat policy | mean band share BEFORE | AFTER | delta |
|---|---|---|---|
| stand | 0.873 | 0.892 | +0.018 |
| one roll on the tell (react 0.34 s) | 0.660 | 0.785 | +0.125 |
| **chained rolls (the spam arm)** | **0.212** | **0.607** | **+0.394** |
| run | 0.159 | 0.551 | +0.393 |

Two readings the table forces:

- **Both gap-closers could not make contact from *any* distance inside their own bands** against a chained roller.
  Not narrow — empty. The branches that exist to answer a player at range were the two that could not.
- The spam arm's advantage was never invulnerability. It was **4.161 m/s of sustained radial retreat**
  (`dodgeTravelMetres / dodgeDurationSeconds` = 2.58 / 0.62) against a boss that was not moving at all.

The two arcs are excluded from every row and that is stated in the fixture: they sweep a chain about a centre frozen
at selection, so a radial reach model would be a lie about them rather than a measurement of them. **They are the two
branches this lane cannot speak for.**

---

## 2. What I moved, and where each number comes from

### 2.1 The tell stride — `BranchDefinition.tellStride`

> During its own wind-up the boss closes at **its own authored `BaseMoveSpeed`**, stopping at the branch's own
> `distanceMin` (or its body radius where that is zero).

**Nothing was made faster.** `MorrowfangTuning.BaseMoveSpeed` is spec-pinned §16.4 at 4.2 m/s and is untouched; the
boss is simply allowed to walk during a wind-up it previously spent frozen. The arithmetic that makes that *enough*
was already in the fight and nobody had put the two numbers side by side:

| | m/s |
|---|---|
| chained-roll retreat (`2.58 / 0.62`) | **4.161** |
| boss authored move speed (§16.4) | **4.200** |
| margin | **+0.039** |
| running retreat (`baseMoveSpeed`) | 4.650 |

The exploit and its answer were **0.04 m/s apart**. A player who *runs* still gains 0.45 m/s on the stride, which is
correct: running is not rolling, and a running player is not invulnerable.

Authored on 5 branches and refused on 6, each for a reason in the branch's own §16.5/§16.7 tell prose:

| branch | stride | why |
|---|---|---|
| bell_jaw_snap, foreclaw_rake, rake_bite_delay, first_toll_frenzy | yes, stop 1.10 m (= `BodyRadius`) | the tell is a step |
| shoulder_rush | yes, stop 6.00 m (= its own `distanceMin`) | the charge lines up and walks in; it still cannot begin its run from inside its own band |
| chain_pounce, twin_pounce | no | §16.5 "chest lowers; rear legs compress" — a **coil**, not a step. They lead instead (§2.2) |
| collar_toll, broken_toll | no | §16.5 "forelegs plant wide" — a **plant**. A planted hound that walked would be a different attack |
| dragging_circle, chain_reversal | no | the tell drops a shoulder into the turn; the branch already *is* a reposition |

`MorrowfangKitingTests.TheStrideIsAuthoredOnlyWhereTheTellIsAStep` asserts all of that from the data, including that
the stop distance is never a picked number, and that the boss does not out-pace a running player.

### 2.2 The leap's wind-up lead — `MorrowfangTracking.LeadsTargetByWindUpDrift`

A pounce resolves its landing point **once**, at the lock tick, then flies 0.44 s. Against a mover it lands where they
were 0.59 s ago, which is why its contact band was empty.

> The landing point is displaced by **the radial ground the player gave up during the wind-up**, scaled by
> `(lock lead + flight) / (tell − lock lead)`. For Chain Pounce both are 0.59 s, so the rule is **1:1** — the leap
> lands as far past the sampled point as the player travelled while it was winding up.

No speed constant, no ceiling to pick, and it is still clamped by the leap's own `MaxTargetMetres`. It is **committed,
already-happened displacement**, read once, at the same tick everything else about the step is frozen — H-R3 R29's
fairness line ("a forced response off a player *animation* is legitimate; off a button press is not"). A player who
changes direction after the lock — which is what a dodge *is* — defeats it completely.

**That is the distinction this lane exists to make mechanical: dodging still works, kiting does not.**

### 2.3 The rush's active-steering cap: 25° → 10°

The audit (§4) found 18 of 20 steps already at zero active correction. The two rushes were the exception, and 25° was
too much to be the exception §16.5 describes ("can be side-stepped by a player who commits early"):

| cap | lateral it buys over the rush's own 14 m run | one roll of player travel |
|---|---|---|
| 25° (old) | **5.917 m** | 2.58 m |
| 10° (new) | 2.431 m | 2.58 m |

Derived, not picked: `14 · sin θ ≤ 2.58` → `sin θ ≤ 0.1843` → `θ ≤ 10.62°`. **10 is the whole degree under that
bound.** The steering *window* (0.36 s, "moderate during the first third") does not move; the budget is simply spent
inside 0.083 s of it.

---

## 3. The rest beat — the mechanism, not the approximation

Wave G's own comment called its "circle out after three committed attacks" a deterministic counter. H-R3 read the
mechanism out of the shared engine goals:

- **R18 `[DATA]`** — after *every* action, one independent roll against that attack's own authored "back off now"
  probability. Gyoubu Oniwa: **every attack act returns 100, every repositioning act returns 0.**
- **R19 `[DATA]`** — the rest itself is a weighted menu:
  `GetWellSpace_Act(Guard, NoAct, BackAndSide, Back, BitWait, Backstep)`.

### 3.1 Per-attack odds

`BranchDefinition.restOdds`, and Morrowfang takes R18's observed pair — 100 or 0, never a middle value nobody
measured (`MorrowfangRestAndStringTests` asserts that).

| branches | odds | why |
|---|---|---|
| the 8 attack branches | **100** | R18 `[DATA]` |
| dragging_circle, chain_reversal | **0** | R18 `[DATA]`: a repositioning act returns 0 — a 225°/200° arc already *is* a spacing beat, and the boss does not reposition twice in a row |
| first_toll_frenzy | **0** | §16.7 calls it "highly punishable at the end"; a culmination that backed off would spend the punish it promises |

### 3.2 The menu

**The durations are datamined. The weights are mine.** That line is drawn out loud rather than blurred.

| entry | weight | share | duration | source |
|---|---|---|---|---|
| NoAct | 45 | 0.45 | 0.000 s | R19 |
| BitWait | 25 | 0.25 | 0.500 s | `GOAL_COMMON_Wait` `[DATA]` |
| Backstep | 15 | 0.15 | 0.267 s | derived: `BodyRadius / BaseMoveSpeed` = 1.1 / 4.2 — one boss step, no new magnitude |
| BackAndSide | 10 | 0.10 | 1.000 s | shortest observed `GOAL_COMMON_SidewayMove` `[DATA]` |
| Back | 5 | 0.05 | 2.000 s | floor of `GOAL_COMMON_LeaveTarget`'s `rand_float(2,4)` `[DATA]` |

`Guard` is dropped: Morrowfang has no guard meter, so authoring one would be standing still under another name.

**The weights are derived, not felt.** They were chosen so the menu's expected added neutral matches the mechanism it
replaces:

```
E[added neutral per branch] = (45·0 + 25·0.500 + 15·0.267 + 10·1.000 + 5·2.000) / 100 = 0.365 s
Wave G:  1.20 s every 3 branches                                                  = 0.400 s
ratio 0.913
```

**Same cost, different shape** — which is the whole argument for replacing a mechanism that worked. Wave G's rest was
one value: 1.200 s or nothing. This one is 0.000 s on 45% of rests, 0.267 on 15%, 0.500 on 25%, 1.000 on 10% and
2.000 on 5%. Wave G's own rule is that an improved mean proves nothing; here the mean is deliberately *unchanged* and
the spread is the deliverable.

`MorrowfangRestAndStringTests.TheRestIsARedistributionOfNeutralAndNotAnAdditionToIt` asserts both halves — that the
cost is within 0.10 s of what it replaces, and that at least three distinct non-zero lengths exist.

### 3.3 Why a spacing beat cannot become a second escape hatch

`Back`, `BackAndSide` and `Backstep` all give ground **only while the boss is inside its own `PreferredBandMax`**. A
player who has already run past it gets nothing from the boss backing off. `BitWait` maps to `RepositionGoal.Hold`,
the one goal allowed past `BossMotor`'s liveness rule — safe because it is bounded by a tick count the state machine
is counting, unlike R-040's freeze, which had no end.

**Determinism:** both draws are taken *unconditionally* at the tick a branch ends, before any gate, so the RNG
stream's position is a pure function of how many branches have ended and an attempt still replays from its seed. A
cancelled branch (Break, Impact) neither rolls nor rests — the boss being knocked out of an attack is already the
player's beat.

**Control arm:** `BossBalanceDefinition.restUsesPerAttackOdds` false reproduces Wave G's counter exactly, and
`Validate` refuses to let a shipping asset carry it — the same shape as `cooldownArmsAtRecoveryEnd`.

---

## 4. Strings that self-terminate — and the audit that found nothing to fix

### 4.1 The grammar (H-R3 R5/R6)

`opener → N × repeat → final`. Middle links gate on a **±90°** cone (`ComboRepeat successAngle 90`); the finisher
gates on **±180°**, i.e. nothing (`ComboFinal successAngle 180`).

Added as `StepConditionKind.PlayerInCone` / `PlayerInBandAndCone`, and enforced **as a validator rule** rather than a
convention: `BranchDefinition.Validate` refuses a ≥3-step branch whose middle link is unconditional, and refuses a
finisher that gates on a cone. `MorrowfangRestAndStringTests.TheValidatorRefusesAStringThatCannotBeEscaped` mutates
the shipping culmination both ways and requires both rejections.

Applied to the kit's only two real strings:

| branch | steps | gated |
|---|---|---|
| `first_toll_frenzy` | rake → **rake_opposite** → **bite** → rush | the two middles, ±90°. The finisher (rush) keeps its §16.7 distance condition and comes out regardless of angle |
| `broken_toll` | ring → **shards** → ring | the shard volley, ±90°: its lanes spread 60° *ahead*, so a player who left the front is being fired at by lanes that cannot reach them. The finishing ring is radial and always comes out |

**The other four multi-step branches are two-step, so they have no middle link and the rule is silent about them on
purpose.** `rake_bite_delay`, `collar_toll`, `twin_pounce` and `chain_reversal` are `opener + finisher`, which is a
complete string in the same grammar; gating the second step would delete the finisher, which is the one thing R6 says
must always come out. That is a deliberate non-change, not an omission.

Distance is deliberately *not* gated on the frenzy's middles alongside the cone: the tell stride now closes radial
ground during the wind-up, so gating on distance too would terminate the string for a reason the player never sees.

### 4.2 The tracking audit — 18 of 20 were already right

`MorrowfangKitingTests.TheAttacksMeantToBeDodgedByDirectionStillTurnAlmostNotAtAll` prints all twenty steps.

**18 of 20 author zero active correction.** Against H-R3 R22's engine default of 1.5 s / 20°, the kit was already
compliant, and the honest answer to "audit all twenty steps and make the directional-dodge attacks actually stop
turning" is **that they already did**. The two exceptions are both spec-authored:

| step | cap | lateral it buys | verdict |
|---|---|---|---|
| `bell_jaw_snap` | 3° | 0.13 m | §16.5 "low tracking after the jaw begins forward motion". **Kept.** |
| `shoulder_rush`, `frenzy_rush` | 25° → **10°** | 5.92 m → 2.43 m | §16.5 "moderate during the first third" — but 25° out-reached a roll. **Re-derived**, §2.3. |

The test asserts the rule rather than the numbers: whatever an attack *can* correct must stay under one roll of the
player's authored travel, read from `attacks.json`, so the day H1 moves the roll this either still holds or names the
step that stopped holding.

---

## 5. The export that caused two wrong conclusions

`Data/Bosses/Morrowfang/morrowfang-attacks.json` exported a single linear `motion.forward` taken from
`MorrowfangMotion.DistanceMetres`, which is authored **only** for `Lunge`, `Rush` and `Retreat`. A `Pounce` carries
its travel in `MinTargetMetres`/`MaxTargetMetres`; an `Arc` in `ArcRadiusMetres`/`ArcDegrees`. Both exported
**`0.00`**.

Fixed by decomposing every `MorrowfangMotionKind` exactly (`MorrowfangMotion.PlanarDisplacement`), so nothing has to
be refused:

| kind | forward | lateral |
|---|---|---|
| None | 0 | 0 | *(genuinely no displacement)* |
| Lunge / Rush | `+d` | 0 |
| Retreat | `−d` | 0 |
| Arc | `r(1 − cos θ)` | `−r sin θ` |
| Pounce | `MinTargetMetres` | 0 | *(the only range-dependent kind: the floor, never a false zero)* |

Measured effect on the file:

| step | forward before | forward after | lateral after | path length |
|---|---|---|---|---|
| `chain_pounce` | **0.00** | 4.50 | 0.00 | 4.50 (band 4.50-11.00) |
| `twin_pounce_first` | **0.00** | 4.00 | 0.00 | 4.00 (band 4.00-11.00) |
| `twin_pounce_second` | **0.00** | 3.00 | 0.00 | 3.00 (band 3.00-11.00) |
| `dragging_circle` | **0.00** | 5.975 | 2.475 | **13.74** |
| `chain_reversal_arc` | **0.00** | 6.789 | 1.197 | 12.22 |
| `chain_reversal_return` | **0.00** | 6.789 | 1.197 | 9.77 |

Plus, so no reader can take a scalar for the whole motion: `arc.kind` now names the motion kind on **every** row, and
`qaTags` carries `motion:<kind>`, `travel:<m>`, `travel-band:<lo>-<hi>` for the ranged kind, `arc:<deg>@<r>`,
`premotion:<kind>:<m>@<t0>..<t1>` (the frenzy's 2.5 m retreat, which had **no representation in this file at all**),
`leads-wind-up-drift`, `tell-stride:stop-<m>` and `rest-odds:<n>`.

`MorrowfangRestAndStringTests.TheGeneratedExportRepresentsEveryMotionKindHonestly` makes the rule a test: **a motion
that moves the boss may not export as a motion that does not**, every enum member must be exercised by some authored
step or the export's handling of it has never been measured, and the arc's three components are checked against the
closed form rather than against a copied number.

---

## 5a. The boss's voice — H3's cues, published from H4's files

Taken on at root's request after the scope above was complete. **Additive: nothing in the accessibility channel moved.**

H3 authored and bound all eleven of Morrowfang's telegraph sounds (`AudioCueLibrary.asset` 0/11 → 11/11) and only
**five could be heard in play**. Two reasons, both structural:

1. `TelegraphStarted` carries the **branch's** cue, and A4 §9 requires every branch with an undeflectable melee step
   to set that cue to the shared `floorcue.broken_ring`. **Six of eleven branches therefore had to spend their one cue
   field on the accessibility pulse**, and the hound's own voice had nowhere to go. The rule is correct; it just meant
   the two channels were competing for one field.
2. `TelegraphStarted` fires **once**, at branch freeze. A sound authored on a later step could never arrive at all —
   `morrowfang.cue.collar_break` is Broken Toll's **second** step.

And the project's signature defect was sitting in the middle of it: `MorrowfangStep.AudioCueId` is authored on **all
twenty steps** and was written onto the Combat catalog row, where `AttackDefinition.AudioCue(i)` has exactly one
consumer in the entire project — `AttackValidator.cs:131`, which checks that it exists. **Eleven authored sounds wired
to a validator and to nothing that plays anything**, alongside the unreachable hurt animation, the dead phase-two
light and the eleven missing cues themselves.

### What changed

- `BranchStep.voiceCueId` → `StepRuntime.VoiceCueId`, carried by `MorrowfangDataBuilder` from the authored
  `AudioCueId`. A **second** field on purpose: `cueId` stays the accessibility channel A4 §9 governs.
- `BossStateMachine.PublishVoice` emits `BossAudioCue` at **Telegraph entry for step 0** and at **each later step's own
  tell start** (`_stepStartTick + gapBefore`), guarded by a once-per-step flag.
- A step whose authored condition **fails is never voiced** — including the newly cone-gated middle links of §4.1. A
  cue for a swing the string withdrew would be a tell that lies.
- The caption key is deliberately empty: `CaptionLine` already falls back to the cue id, which is a readable phrase.
  Inventing a localisation key here would name a string-table entry that does not exist — the same silent-failure shape
  this change exists to remove.
- `BranchDefinition.Validate` refuses a malformed `voiceCueId`, and refuses one that **is** `floorcue.broken_ring`
  (a voice that is a second copy of the pulse is still a boss that says nothing of its own).

**Nothing on H3's side changes.** `CombatAudioBinder.OnBossCue` already plays it and all eleven assets are in the
library under the ids the table already names. All twenty steps carry a voice; eleven distinct sounds;
`MorrowfangRestAndStringTests.EveryStepSpeaksInTheBossOwnVoiceBesideTheAccessibilityCue` prints which rows were
unreachable before and asserts that the six pulse-carrying branches still carry the pulse.

**This is a `SHARED_CONTRACTS` §8 change and is requested, not made** — see the return's shared-contract section.

---

## 5b. R-072 — the 9 m dead zone found by the gate run

The Wave H gate found `MorrowfangCameraYawGateTests` red: **a player standing at 9 m took zero attacks in fifteen
seconds, at every one of 24 camera yaws.** 9 m is `ArenaSceneRoot.thresholdRadius`, the arena's own fight-start
distance — the first place a real player stands.

**Not a camera finding.** The count was uniformly zero, so the sweep's own invariance (`min == max`) held. It is
geometry.

### What it actually is

At 9 m only two Phase One branches are legal at all, and **both need forward runway**: Chain Pounce 6.0 m, Shoulder
Rush 8.0 m. Every attack and every `Approach` walks the boss toward the player, so over a fight the pair marches
across the arena until the boss is pinned against the wall **facing outward**. Its forward runway is then ~0, both
branches reject on `ArenaSpace`, the brain returns `Reposition`, and the machine falls back to
`phase.DefaultReposition` — which is `Approach`. **A boss with no runway walked further into the wall.** Nothing in
the framework could recover the space.

Offline port of the brain + machine + motor + the fixture's own `KeepSeparation`, 8 seeds × 15 s:

| arm | 4.0 m | 9.0 m | dominant reject at 9 m |
|---|---|---|---|
| pre-H4 (Wave G rest, no stride) | 5.00 | **1.62** | `ArenaSpace` |
| H4 as it failed the gate | 4.88 | **1.62** | `ArenaSpace` 8/10 pounce, 4/10 rush |
| **H4 + R-072** | **4.88** | **4.00** | `ArenaSpace` 2/10 and 1/10 |
| control: R-072, no stride, Wave G rest | 5.00 | **4.00** | — |

**The pre-H4 arm is already degraded at 9 m and the control arm recovers without either of my changes**, so on this
model the dead zone is a **pre-existing framework defect that my work made more visible, not one it created**. The
model reproduces the mechanism (`ArenaSpace`, boss ending at r = 11.40 = the arena edge) but not the exact zero, so I
cannot name a single guilty line — stated rather than guessed.

### The one thing I provably did break

The tell stride spent runway that `RequiredRunwayForward` had reserved at selection. Shoulder Rush is selected only
with 8.0 m of clear floor ahead, and the stride then gave up to `0.82 × 4.2 = 3.44 m` of it to its own wind-up —
**the same defect class this whole lane is about** (a quantity measured at selection and invalidated during the tell),
introduced by the fix for it. `BossMotor.TickTellStride` now takes a per-tick allowance of
`FreeRunwayForward − RequiredRunwayForward`, recomputed from the live position, so the stride can spend only surplus.

### The fix for the dead zone itself

H-R3 **R20** `[DATA]`, the rule that was missing: *movement acts are gated on arena space; the boss will not strafe
into a wall, it picks a different act.* `BossBrain.TryRecoverArenaSpace` — when the only thing stopping the pool is
space, the brain names a `Retreat` to the distance that restores it. Backing off by *k* metres increases the forward
ray-circle distance by exactly *k*, so the distance is **derived**: the pool's own smallest runway deficit, capped at
the pool's widest band so the boss can never back itself out of its own kit.

**No band was widened and no cooldown was lowered.** `MorrowfangKitingTests.ABossWithNoRoomBacksOffInsteadOfWalkingFurtherIntoTheWall`
re-reads the authored bands and asserts **exactly two** branches are legal at 9 m — so a future "fix" by widening
would fail this fixture rather than pass it — and asserts the rule does **not** fire when there is room, because a boss
that backed off whenever it could not select would be R-040's freeze wearing a spacing rule's clothes.

---

## 6. What this lane did NOT do

- **The health pool.** Untouched at 1,180.
- **Tell lengths.** Untouched. 0.42-1.18 s sits inside the 400-600 ms first-sight budget H-R3 R16 derives.
- **`BaseMoveSpeed`.** Untouched at 4.2 m/s, and asserted to stay under the player's 4.65.
- **Any damage, Break, guard-pressure, stamina, recovery or i-frame value.**
- **Any distance band, cooldown or weight** — including in the R-072 fix, which §5b's own fixture asserts.
- **Any accessibility cue.** All six `floorcue.broken_ring` branches still carry it, with
  `AccessibilityTag.Undeflectable`; §5a is additive to that channel, never a replacement for it.
- **A lope, a chase state, or any speed multiplier.** Considered and rejected: every version of it that closed the
  arena's far dead zone required 6.8-7.4 m/s, which is the boss out-running a running player. That is the different
  and worse problem root named, and it is not in this lane.
- **`Docs/BALANCE.md` rows other than my own.**

---

## 7. Residual, stated rather than buried

1. **Past ~15.6 m nothing in the kit is legal and nothing closes.** `shoulder_rush`'s band tops out at 14.0 m and its
   own reach adds 1.6 m. Beyond that the boss walks at 4.2 m/s against a 4.65 m/s run and loses 0.45 m/s. **This lane
   did not fix that and deliberately did not try**, because every fix for it is a speed increase. What the stride does
   is stop the player *reaching* that zone by rolling: a chained roller can no longer open the gap at all. A player who
   sprints in a straight line still can, and pays for it by not being invulnerable while they do.
2. **`shoulder_rush` still cannot reach a chained roller from the top third of its band** (65% of band, up from 21%).
   A 14 m run at 13 m/s against a 4.16 m/s sustained retreat from 14 m is arithmetically impossible without either a
   longer run than the arena or a faster one; re-banding it down to its contact distance would have deleted the far
   band entirely, which is worse. Published, not tuned.
3. **`broken_toll` is unchanged in every column** (28% against a chained roller). Its first step is a ring with an
   8.5 m reach inside a 3.5-12.0 m band; the band is justified by its *shard* step, which this fixture's step-0 view
   does not score. It is a measurement limitation of the instrument, not a finding about the branch.
4. **The two arcs are unmeasured by this lane.** A radial model would misrepresent them. Measuring them wants the
   PlayMode reach fixture, not arithmetic.
5. **H-R3's spacing and rest rules are read from Sekiro scripts, not DS3.** Same Lua/HKS AI goal framework, same goal
   vocabulary, corroborated DS3-side where possible — but it is a cross-reading, and R18's `GetWellSpace_Odds` in
   particular was **not** confirmed to exist in DS3 (H-R3 §4 item 11). The DS3 files are obtainable
   (`script/ai/out/bin` + DSLuaDecompiler) and are worth a lane if anyone wants the weights themselves rather than the
   mechanism.
6. **The "a boss hit costs 30-45% of health" figure is back-solved from a forum anecdote and is not used anywhere in
   this lane.** No damage number moved, so the ratio did not need to be invoked at all.
7. **Nothing here has been run.** One editor, six lanes (R-070): this lane compiled offline
   (`Tools/compile_offline.ps1`, all owned assemblies plus both boss test assemblies, 0 errors) and did the numeric
   work in Python over the committed data. **The generated assets and `morrowfang-attacks.json` were hand-edited to
   match the patched generator**, so `regenerate_unity_content.ps1` must be a no-op over them; if it is not, the
   generator is right and the hand edit is wrong.
   `MorrowfangRestAndStringTests.TheAssetsOnDiskCarryTheWaveHDataTheBuilderWrites` compares every new field on disk
   against what `MorrowfangDataBuilder` would write, branch by branch and step by step, and prints the diff if they
   disagree — that is the check on the hand, and it is the D-023 dead-gate pattern being guarded against rather than
   trusted.
8. **Two assertions in `MorrowfangKitingTests` are deliberately loose**, because they read the live `attacks.json`
   that H1 is reshaping in the same wave: the before-arm's defect is asserted as "under 0.10 band share" rather than
   "exactly 0.000" (measured 0.000), and the improvement as "gains at least 20 points of band share" rather than as a
   ratio (measured +0.394). A ratio against a near-zero denominator is unstable, and a fixture that fails for the
   wrong lane's reason is worse than a looser bar.

---

## 8. Acceptance criteria

| criterion | this lane's contribution | status |
|---|---|---|
| **§10.1** rolling on the tell must beat spam-rolling | the geometry half. `PlayerRollAgainstMorrowfangTests` now **asserts the ordering** (not a ratio — see §9) | needs root's combined run with H1 |
| **§10.2** 1.5-3.5 hits/min for a competent player | indirect: a competent player rolls *on the tell*, which is the policy whose contact share rose least (0.660 → 0.785) while the spam arm's rose most | needs root's run |
| **§10.3** winnable without guarding once | untouched — no guard, deflect or perfect-guard value moved | unaffected |

---

## 9. The ratio that is not asserted, and the ordering that is

`PlayerRollAgainstMorrowfangTests` carried a deliberate refusal:

> "Deliberately NOT asserted: any ratio between the two arms. That would be tuning the roll against a model, which is
> what R-031, R-032, R-047 and R-051 exist to stop."

**That refusal stands.** A magnitude target is a model being fitted. An **ordering** is not: "a player who rolls at the
right moment must do better than one who rolls constantly" is a statement about the game's incentives, and if untimed
spam beats targeted rolling the incentive structure is inverted regardless of who is holding the controller.

The assertion added says exactly that, and its comment says exactly what it does **not** prove. The i-frame column is
tiny in both arms (12 vs 14 across 400 and 124 rolls), so neither arm is testing invulnerability — a fixed script
cannot time it. What separates the two policies is **displacement**: spam rolls every tick and leaves; the tell arm
rolls once per commitment and stays. **The assertion is that targeted displacement beats maximum displacement. It is
not evidence that the roll's i-frames work, and must not be quoted as such.**

The fixture's arm labels were also corrected: the `"WaveF"` arm was always "whatever `attacks.json` says today" and
the label was wrong the moment a later wave moved the catalog. It is `"shipped"` now. The synthetic control arm keeps
a date, because it *is* a date. The never-roll control assertion is untouched.
