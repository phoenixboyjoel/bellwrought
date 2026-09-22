# Wave H, lane H-A1 — what actually happens when a swing connects

Read-only audit. No source, data or asset file was modified. Every number below is either computed
from `Assets/Bellwrought/Data/Weapons/attacks.json` through the project's own conversion
(`Sim.TicksFromSeconds` = `round(seconds x 60)`, `Scripts/Contracts/Sim.cs:20`) or read out of the
runtime C#. **The Unity editor was not opened and no Unity test was run** — see
"Needs a Unity measurement".

Evidence markers used throughout:

* **MEASURED** — computed from committed data with the project's own conversion. Exact, and it is a
  measurement of the *data*, not of a running game.
* **READ FROM CODE** — traced through the runtime source. The control flow is stated; it has not been
  executed here.
* **INFERRED** — a conclusion that follows from the two above but that I did not close by reading a
  single decisive line.

---

## 1. The table

All values in 60 Hz ticks, local to the attack's own start tick (`_attackStartTick`, set at
`PlayerStateMachine.cs:1016`). Windows are half-open `[start, end)` everywhere
(`AttackDefinition.cs:237`, `:256`, `:266`, `:276`, `:284`).

* **blend** — `entryBlend` in ticks. This is an Animator cross-fade, not a gameplay delay (see F-14).
* **startup** — first tick on which a hitbox exists.
* **HARD recovery** — ticks between the last active tick and the first cancellable tick. During these
  ticks *nothing* the player presses can be accepted.
* **first out** — the earliest local tick on which any input can leave the attack (combo window for
  Light1/Light2, otherwise the cancel window).
* **allows** — D = Dodge, G = Guard, A = Weapon Art. Note that **no cancel window in the game admits
  Light, Heavy, Utility or Phial.**
* **hit-stop** — `hitStop` as authored; ticks column is `seconds x 60` for scale only. Hit-stop is
  burned in *real* seconds, not ticks (`CombatClock.cs:122-139`).

| attack | blend | startup (first active) | active | active len | HARD recovery | cancel window | allows | recovery end | hit-stop s (ticks) | combo | hyperarmor | first out |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `vigil.light1` | 2 | **13** | 13-19 | 6 | **5** | 24-35 | D/G/A | 35 | 0.040 (2.4) | 20-31 | - | **20** |
| `vigil.light2` | 3 | **14** | 14-22 | 8 | **4** | 26-38 | D/G/A | 38 | 0.040 (2.4) | 23-34 | - | **23** |
| `vigil.light3` | 4 | **19** | 19-27 | 8 | **7** | 34-53 | D/G/A | 53 | 0.050 (3.0) | - | - | **34** |
| `vigil.heavy` | 7 | **32** | 32-40 | 8 | **10** | 50-70 | D/G/A | 70 | 0.080 (4.8) | - | 22-32 Light | **50** |
| `vigil.charged` | 2 | **10** | 10-18 | 8 | **12** | 30-87 | D/G | 75 | 0.100 (6.0) | - | - | **30** |
| `vigil.dodgeattack` | 2 | **10** | 10-16 | 6 | **7** | 23-34 | D/G/A | 34 | 0.040 (2.4) | - | - | **23** |
| `vigil.counter` | 3 | **15** | 15-23 | 8 | **7** | 30-44 | D/G | 44 | 0.095 (5.7) | - | - | **30** |
| `vigil.utility` | 2 | **8** | 8-12 | 4 | **6** | 18-30 | D/G | 30 | 0.030 (1.8) | - | - | **18** |
| `vigil.art.deflectcut` | 2 | **8** | 8-18 | 10 | **15** | 33-51 | D/G | 51 | 0.140 (8.4) | - | 0-18 Heavy | **33** |
| `vigil.art.timeoutcut` | 2 | **11** | 11-19 | 8 | **12** | 31-48 | D/G | 48 | 0.090 (5.4) | - | - | **31** |
| `maul.light1` | 4 | **19** | 19-27 | 8 | **10** | 37-47 | D/G/A | 47 | 0.070 (4.2) | 28-40 | - | **28** |
| `maul.light2` | 4 | **22** | 22-32 | 10 | **9** | 41-53 | D/G/A | 53 | 0.070 (4.2) | 34-44 | - | **34** |
| `maul.light3` | 5 | **27** | 27-36 | 9 | **12** | 48-68 | D/G/A | 68 | 0.080 (4.8) | - | - | **48** |
| `maul.heavy` | 7 | **44** | 44-55 | 11 | **9** | 64-89 | D/G/A | 89 | 0.110 (6.6) | - | 24-44 Medium | **64** |
| `maul.charged` | 3 | **11** | 11-19,14-20 | 9 | **16** | 36-114 | D/G | 93 | 0.130 (7.8) | - | 0-11 Medium | **36** |
| `maul.dodgeattack` | 2 | **12** | 12-20 | 8 | **7** | 27-40 | D/G/A | 40 | 0.070 (4.2) | - | - | **27** |
| `maul.counter` | 4 | **19** | 19-28 | 9 | **9** | 37-55 | D/G | 55 | 0.120 (7.2) | - | 0-19 Light | **37** |
| `maul.utility` | 2 | **7** | 7-11 | 4 | **7** | 18-29 | D/G | 29 | 0.050 (3.0) | - | - | **18** |
| `maul.art.land` | 0 | **0** | 0-3,1-4 | 4 | **59** | 63-96 | D/G | 96 | 0.140 (8.4) | - | - | **63** |
| `glaive.light1` | 2 | **12** | 12-18 | 6 | **5** | 23-31 | D/G/A | 31 | 0.045 (2.7) | 19-28 | - | **19** |
| `glaive.light2` | 3 | **14** | 14-22 | 8 | **6** | 28-36 | D/G/A | 36 | 0.045 (2.7) | 22-32 | - | **22** |
| `glaive.light3` | 3 | **17** | 17-28 | 11 | **7** | 35-49 | D/G/A | 49 | 0.055 (3.3) | - | - | **35** |
| `glaive.heavy` | 7 | **31** | 31-43 | 12 | **7** | 50-62 | D/G/A | 62 | 0.090 (5.4) | - | - | **50** |
| `glaive.charged` | 2 | **8** | 8-18 | 10 | **12** | 30-84 | D/G | 72 | 0.110 (6.6) | - | - | **30** |
| `glaive.dodgeattack` | 2 | **10** | 10-18 | 8 | **7** | 25-35 | D/G/A | 35 | 0.045 (2.7) | - | - | **25** |
| `glaive.counter` | 3 | **16** | 16-24 | 8 | **8** | 32-48 | D/G | 48 | 0.100 (6.0) | - | - | **32** |
| `glaive.utility` | 2 | **9** | 9-14 | 5 | **10** | 24-37 | D/G | 37 | 0.035 (2.1) | - | - | **24** |
| `glaive.art.part1` | 2 | **12** | 12-18 | 6 | **8** | none | - | 26 | 0.080 (4.8) | - | - | **26** |
| `glaive.art.part2` | 2 | **11** | 11-20 | 9 | **9** | none | - | 29 | 0.090 (5.4) | - | - | **29** |
| `glaive.art.part3` | 3 | **13** | 13-22 | 9 | **14** | 36-54 | D/G | 54 | 0.140 (8.4) | - | - | **36** |

Rows with no active window are omitted above and stated here: `player.dodge` (37 t, i-frames
[6, 24), no cancel window at all), `player.phial` (69 t, cancel 51-69 D/G), `vigil.art.stance`
(60 t, deflect stance, no hitbox), `maul.art.leap` (39 t, **hyperarmor 0-39 resists Heavy**, no
hitbox, no cancel window).

Charged rows: `recovery end` is the threshold-charge value; a fuller charge scales it toward
`recoveryEndMax` (`AttackDefinition.RecoveryEndTicksFor`, `:294-300`) — vigil 75->87, maul 93->114,
glaive 72->84.

### Derived columns worth reading on their own

| | vigil | maul | glaive |
|---|---|---|---|
| light1 press -> first hitbox tick | 13 (217 ms) | 19 (317 ms) | 12 (200 ms) |
| light1 press -> first chainable tick | 20 (333 ms) | 28 (467 ms) | 19 (317 ms) |
| light1 press -> first dodge-cancel tick | 24 (400 ms) | 37 (617 ms) | 23 (383 ms) |
| heavy press -> first dodge-cancel tick | 50 (833 ms) | 64 (1067 ms) | 50 (833 ms) |
| hyperarmor windows in the whole kit | 2 | 4 | **0** |

---

## 2. Findings, ranked by how much each costs the player in perceived weight

### F-1 (highest cost) A landed hit changes nothing about the boss except two numbers — READ FROM CODE

`BossHealth.HasHyperarmorAgainst` returns `true` for every interrupt class
(`Scripts/Bosses/BossHealth.cs:67`). `CombatResolver.Finalize` therefore collapses the reaction to
`ReactionKind.None` before it ever reaches the target (`Scripts/Combat/CombatResolver.cs:517-519`),
and `BossHealth.ApplyReaction` returns immediately on `None` (`BossHealth.cs:143`) — **the
`KnockbackSpec` argument is never used.**

So the complete mechanical difference between a light that whiffs and a light that connects is:

1. health and Break meter decrease,
2. the global clock freezes for 40-70 ms,
3. one camera impulse (0.14-0.20 trauma),
4. one rumble pulse, gamepad only (`Scripts/Input/InputRig.cs:454-461`),
5. a masked head-and-collar nod on Animator layer 1 (`TargetAnimationDriver.cs:350-366`;
   `Prefabs/Bosses/Morrowfang/Morrowfang.prefab:421` `reactionLayer: 1`),
6. contact + outcome VFX/SFX.

Nothing moves. The boss's position, its attack timeline, its windows and its facing are untouched.
That is a deliberate, documented and — for ordinary hits — correct Souls position (the comment block
at `BossHealth.cs:118-136` argues it well, and A4 §0 ruled it). **It is also the single largest
reason a hit does not read as landing on something**, because it leaves hit-stop carrying the entire
impression of contact by itself.

This is a design question for root, not a bug. The lever that exists and is unused is F-2.

### F-2 Two player attacks author knockback and it is thrown away; `UtilityBehaviour` has no readers — MEASURED + READ FROM CODE

Exactly two player rows author a `knockback` block: `maul.utility` (0.50 m over 0.15 s,
`AwayFromAttacker`) and `glaive.utility` (0.40 m over 0.20 s, `Authored` -Z). Both are passed to
`ApplyReaction` (`CombatResolver.cs:520`) and both are discarded at `BossHealth.cs:143` because the
reaction is `None`.

Separately, `WeaponDefinition.UtilityBehaviour` (`Scripts/Combat/WeaponDefinition.cs:53`) — authored
as `Strike` / **`Shove`** / **`Hook`** in `attacks.json` — has **zero readers anywhere in
`Assets/Bellwrought/Scripts/`**. A grep for the identifier outside its own declaration and the
catalog parser returns nothing in Player, Combat or Bosses.

Consequence: the Grave Maul's shove does not shove and the Thorn Glaive's hook does not hook. They
are 6-9 damage pokes with a large Break number. Cost: the two moves in the kit whose entire identity
is *displacement* produce none.

### F-3 The Maul's inner 0.95 m is a hard pass-through that emits no event at all — MEASURED + READ FROM CODE

The Grave Maul's authored capsule chain is `wpn_base -> wpn_mid` at `a=0.10, b=1.05`, band **Haft**,
and `wpn_mid -> wpn_tip` at `a=1.05, b=1.55`, band **Head** (`attacks.json`, `weapons[1].chain`).
Every Maul attack except `maul.utility` authors `haft: 0, haftBreak: 0`.

`CombatResolver.IsPassThrough` (`CombatResolver.cs:572-577`) returns true for a zero-scale band, and
`Resolve` bails at line 276 **before** `HitContact` is published (line 317), before `HitRejected`,
before the replay hash and before any feedback. `HitDetection.SweepWindow` also breaks out of the
link without registering a candidate (`HitDetection.cs:348`), and deliberately excludes the contact
from the close-call near-miss distance (`:345`).

So: when the Maul's head misses but its haft passes through the boss, the game emits **nothing** —
no sound, no spark, no rejection, no telemetry row. The weapon visibly intersects the boss and the
frame is silent. 61% of the Maul's 1.55 m reach behaves this way.

Mitigation already present: all links are swept each tick and the highest band scale wins
(`HitDetection.cs:349`), so a tick where the head *also* overlaps resolves normally. The silent case
is head-misses-haft-connects only. How often that happens at Morrowfang's actual engagement distance
is the measurement I could not make (see §4).

### F-4 Hit-stop: what it freezes is correct, and it is the only thing doing the work — READ FROM CODE

The clock burns the frame's real delta into the remaining hit-stop *first* and only the remainder
becomes combat time (`CombatClock.ConsumeRealDelta`, `Core/CombatClock.cs:122-139`). `Rate` is 0
while `_hitStopRemaining > 0` (`:49`). `SimulationDriver.Advance` adds `ConsumeRealDelta`'s return to
the accumulator (`Core/SimulationDriver.cs:113`), so **no tick runs.**

Therefore:

| Thing | Frozen? | Why |
|---|---|---|
| Sim tick, all seven phases | **yes** | accumulator receives 0 (`SimulationDriver.cs:113-120`) |
| Player animator | **yes** | `animator.speed = clock.Rate` — `Player/PlayerController.cs:234, 266` -> `PlayerAnimatorDriver.SetRate` (`:214-217`) |
| Boss animator | **yes** | same assignment, `UI/Animation/TargetAnimationDriver.cs:200` |
| Player + boss render root | **yes** | `Motor.Interpolate(driver.InterpolationAlpha)`; the accumulator does not move, so alpha is constant (`PlayerController.cs:231`) |
| Camera orbit / follow / damping | **no** | `CameraModeService.LateUpdate -> UpdateOrbit(Time.deltaTime)` (`Camera/CameraModeService.cs:832`); hit-stop never touches `Time.timeScale` (only pause does, `SimulationDriver.cs:184`) |
| Camera shake | **no** | Cinemachine impulse on engine time; `CameraImpulseService` samples in `LateUpdate` (`:142`) |
| Particles / audio tails | **no** | engine time |
| Input capture | **no** | Input System callbacks still enqueue into `IntentQueue` (cap 64, drops oldest, `Input/IntentQueue.cs:53, 79-91`) |

**This is the textbook-correct shape**, and it is the strongest thing in this audit. The world stops,
the camera does not. Say so plainly to the owner: hit-stop is not the problem.

**No input is eaten.** During hit-stop no tick runs, so `InputBuffer.Tick` never runs, so `Expire`
never runs (`Player/InputBuffer.cs:154, 217-230`). Presses accumulate in the 64-slot ring. On the
first tick after resume they are ingested with `ObservedTick` = that tick, and buffer age counts from
`ObservedTick` (`InputBuffer.cs:225`). Already asserted by an existing EditMode test:
`Tests/EditMode/Combat/InputBufferTests.cs:123-153` (`EM_Buffer_SurvivesHitStop`). I did not run it.

Cost of hit-stop being the only mechanism: a light hit buys **2.4 to 3.0 ticks** of freeze
(40-50 ms). That is the entire "weight" budget of the most common action in the game.

### F-5 Hit-stop stacks by max, and `Sim.MaxHitStopSeconds` currently clamps nothing — MEASURED

Stacking: `CombatClock.RequestHitStop:105` — `if (seconds > _hitStopRemaining) _hitStopRemaining = seconds;`
with the comment "stack by max, never by sum". Severity is raised but never lowered (`:101-104`).
**The comment is accurate.** (READ FROM CODE.)

Clamping: the cap is applied *before* the comparison (`:95`). The authored maximum across all 34 rows
is **0.140**, and it occurs three times — `vigil.art.deflectcut`, `maul.art.land`,
`glaive.art.part3`. Those sit exactly *at* `Sim.MaxHitStopSeconds` (0.14, `Contracts/Sim.cs:13`), so
**no authored player attack exceeds the cap and the clamp is never reached.** The next highest is
`maul.charged` at 0.130. The answer to "which attacks are being clamped" is: none.

Boss side is derived, not authored. `ImpactProfile.ForStep` interpolates hit-stop from
`guardPressure` between 0.04 and a **ceiling of 0.09** (`Combat/ImpactProfile.cs:76-77, 169`), and
`MorrowfangAttackDefinitions.SpecFor:202` feeds it into the spec. Across Morrowfang's 20 steps the
values are 0.04 / 0.05 / 0.06 / 0.08 / 0.09. The cap is not reachable there either.

### F-6 Boss hits on the player do apply hit-stop, but two ticks after the contact FX — READ FROM CODE

Hit-stop is symmetric: a boss hit goes through the same `Finalize` (`CombatResolver.cs:529-537`).

But every one of Morrowfang's 20 steps is `Guardable = true`
(`Scripts/Bosses/Morrowfang/MorrowfangAttackTable.cs:36` default; no step overrides it), so against a
non-guarding player the hit takes the 2-tick deferral path (`CombatResolver.cs:347-355`;
`_rules.PerfectGraceTicks` = `perfectGraceTicks: 2` in `attacks.json`). The split is:

* **contact tick T** — `HitContact` published (`:317`): audio and VFX fire
  (`UI/Audio/CombatAudioBinder.cs:95`, `UI/VFX/CombatVfxBinder.cs:35`).
* **tick T+2, phase 5** — `CombatResolver.Tick:735-744` finalizes: damage, Break, reaction,
  knockback, hit-stop, camera impulse, rumble.

So when the boss hits you, the smack is heard 33 ms before the world freezes and you flinch. The
player's own hits have no such split — they resolve inline inside phase 4 (`HitDetection.cs:366`
calls `_resolver.Resolve` directly), so hit-stop lands on the contact tick.

**Should the boss's hits apply hit-stop?** Yes, and they should keep doing so — hit-stop on being hit
is what makes damage feel taken rather than subtracted. What deserves root's attention is the 2-tick
desync, which exists purely to serve the perfect-guard late grace — a mechanic that
`Docs/WaveH/ROOT_exchange_arithmetic.md` argues belongs to Dame Avel, not Morrowfang.

### F-7 The cancel window is enforced, correctly, and it is the mechanism that works — READ FROM CODE

Full trace for "dodge pressed during an attack's recovery":

1. `InputSystemSource.OnPerformed` enqueues `{action, Pressed, ctx.time}` (`Input/InputSystemSource.cs:299`).
2. `InputBuffer.Tick` (phase `InputIngest`) drains the ring, converts the timestamp
   (`CombatClock.InputTimestampToTick:72-89`) and stores one entry per action; a re-press refreshes
   it (`InputBuffer.cs:197-215`).
3. `PlayerStateMachine.Tick` (phase `PlayerState`, same tick) dispatches to `TickAttack`
   (`PlayerStateMachine.cs:335-340`).
4. `TickAttack:528` — `CancelMask mask = _attack.CancelAllowedAt(attackLocal)`, the union of the
   masks of every cancel window containing the local tick (`AttackDefinition.cs:250-258`).
5. `:529` — `TryAccept(mask)` -> `InputBuffer.TryBest(mask, ...)`, the single priority table
   Dodge > Guard > Art > Utility > Heavy > Light > Phial (`InputBuffer.cs:263-275`).
6. `TryAccept:832-837` consumes the entry, spends 22 stamina, `EnterDodge`.

Acceptance and ingest are the same tick, so a press that arrives inside the window costs zero extra
ticks. The cancel check runs *before* the combo check (`:528-529` then `:530`), which is the right
order: a dodge always beats a chain.

Asserted by an existing test: `InputBufferTests.cs:101-110` steps a Vigil Light1 to local 24 and
shows the state flip to Dodge on exactly that tick. Not run here.

### F-8 An input pressed before the window opens is dropped for Dodge, Guard and Art — READ FROM CODE + MEASURED

There *is* a hold mechanism — `InputBuffer.SetHold` moves an entry's ageing origin forward to the
tick a window opens (`InputBuffer.cs:57-62, 224-228`). `PlayerStateMachine.RefreshHolds:1072-1090`
is its only caller, and it sets a hold in exactly two cases:

* `Light1` / `Light2` with a combo window -> hold **Light** and **Heavy** until `comboStart`;
* `Dodge` -> hold **Light** until `dodgeAttackEarliestTick` (24).

**Nothing holds Dodge, Guard, Art, Utility or Phial, ever.** Their entries age from the press with
the flat BALANCE buffer (Dodge 10 ticks = `round(0.16 x 60)`,
`Combat/PlayerBaselineDefinition.cs:90, 138-148`). `Expire` runs at the end of phase 0 and the state
machine runs in phase 1 of the same tick, so a press ingested at local tick *p* is usable through
local *p+9* inclusive. The cancel window opens at *C*. Acceptance therefore needs `p >= C-9`, and
**every dodge pressed at local tick `C-10` or earlier is silently discarded.**

Measured dead zone per attack — local ticks on which a dodge press is eaten with no cue, inclusive:

| | vigil | maul | glaive |
|---|---|---|---|
| light1 | 0-14 (15 t, 250 ms) | 0-27 (28 t, 467 ms) | 0-13 (14 t, 233 ms) |
| light2 | 0-16 (17 t, 283 ms) | 0-31 (32 t, 533 ms) | 0-18 (19 t, 317 ms) |
| light3 | 0-24 (25 t, 417 ms) | 0-38 (39 t, 650 ms) | 0-25 (26 t, 433 ms) |
| heavy | 0-40 (41 t, 683 ms) | **0-54 (55 t, 917 ms)** | 0-40 (41 t, 683 ms) |
| charged | 0-20 (21 t, 350 ms) | 0-26 (27 t, 450 ms) | 0-20 (21 t, 350 ms) |
| counter | 0-20 (21 t, 350 ms) | 0-27 (28 t, 467 ms) | 0-22 (23 t, 383 ms) |
| art, last part | 0-21 (22 t, 367 ms) | **0-53 (54 t, 900 ms)** | 0-26 (27 t, 450 ms) |

Read that against `Docs/WaveH/ROOT_exchange_arithmetic.md`: the player has a budget of about ten hits
for the whole fight and Morrowfang's mean step is 22 damage. The most common failure the owner will
feel is "I pressed roll and nothing happened". On a Maul heavy the press is thrown away for 55 of the
attack's 89 ticks — **62% of the move silently eats a dodge input**, and the same is true of 54 of
the 96 ticks of the Funeral Drop landing.

Two things make this worse than it reads:

* **There is no refusal event.** `Refuse` is published only when a buffered action is accepted and
  then fails a cost check (`PlayerStateMachine.cs:887-890`). An entry that simply expires publishes
  nothing, so neither the HUD, the audio layer nor the capture ledger can observe it.
* The dodge has the **second-shortest** buffer in the game (10 ticks; Light and Heavy get 12), i.e.
  the most timing-critical action is the least forgiving one.

The shape of a fix is small — extend `RefreshHolds` to hold Dodge until the attack's own
`cancelStart` — but it changes commitment, not latency, so it is root's ruling. Requested as a
shared-contract change at the end of this report.

### F-9 Dodge -> dodge has no cancel window at all; the re-roll press window is 10 ticks wide — READ FROM CODE + MEASURED

`player.dodge` authors no `cancels` array. `TickDodge` (`PlayerStateMachine.cs:602-628`) offers
exactly two exits: the dodge-attack from local 24 (`dodgeAttackEarliestSeconds` 0.40), and
`if (local >= DodgeLateCancelTick && TryAccept(CancelMask.All))` at `:623`.
`dodgeLateCancelSeconds` and `dodgeDurationSeconds` are **both 0.62** -> tick 37, and the very next
line ends the state at 37. The "late cancel" and the natural end are therefore the same tick.

With a 10-tick buffer and no hold, a second dodge is accepted only if it was pressed in local ticks
**28-37** — a 167 ms window inside a 617 ms roll. Press at 20 and it is gone. Chain-rolling away from
a multi-step branch (Collar Toll, Twin Pounce, Broken Toll) requires hitting that window every time.

### F-10 The combo chain works, is checked on the press, and its buffering is the one case already solved — READ FROM CODE

* Chain windows exist only on Light1 and Light2 (`comboStart`/`comboEnd`). Light3 has none, correct
  for a three-hit chain.
* The check is `TickAttack:530` — `if (allowCombo && _attack.InComboWindow(attackLocal))` — and
  `allowCombo` is true only for the three Light states (`:335`).
* Heavy is tested before Light inside the window (`:532` then `:538`), so a heavy press inside a
  light's combo window branches to `HeavyWindup` instead of continuing the chain. Correct, and it
  matches the global priority table.
* **Press, not release.** The entry is created from the Input System `performed` callback
  (`InputSystemSource.cs:299`), which for a Button action fires on press. `InputBuffer.Ingest`
  returns early for `Released` and `Held` phases (`:162-173`).
* **A light pressed anywhere inside Light1/Light2 chains.** `RefreshHolds:1079-1084` moves the
  entry's origin to `_attackStartTick + comboStart`; the 12-tick buffer then runs from there.
  Checked against all six windows, in local ticks (usable = hold..hold+11, window = [start, end)):
  vigil.light1 usable 20-31 vs window 20-30; vigil.light2 23-34 vs 23-33;
  maul.light1 usable 28-39 vs window 28-39 (**covered exactly, zero slack**); maul.light2 34-45 vs
  34-43; glaive.light1 19-30 vs 19-27; glaive.light2 22-33 vs 22-31.
  **Every combo window is fully reachable from a press made at any point in the attack.** This is the
  one place in the input path where the early-press problem of F-8 was already solved, and the
  solution is the same `SetHold` mechanism F-8 asks to be extended.
  Asserted by `InputBufferTests.cs:27-61` (`EM_Buffer_ChainPressHeldUntilComboWindow`).
* **A light pressed outside a combo window during an attack is not buffered into a fresh light1**
  unless the press is late enough to survive to `recoveryEnd`: no cancel window in the game admits
  `CancelMask.Light`, so the only acceptance point is `TickLocomotion`'s `TryAccept(CancelMask.All)`
  (`:516`) after `OnAttackEnded`. With a 12-tick buffer, the press must land in the attack's last 12
  ticks. On a Maul heavy (89 t) that is ticks 77-89.

The combo chain is the most correct subsystem in this audit. Nothing here needs changing.

### F-11 Hyperarmor works, means "damage but no flinch", and the Glaive has none — READ FROM CODE + MEASURED

Mechanically: `CombatResolver.Finalize:517-520` asks
`target.HasHyperarmorAgainst(attack.InterruptClass, now)`; on true the reaction becomes
`ReactionKind.None`, and `PlayerStateMachine.ApplyReaction:1230` returns immediately on `None`.
So it is the middle option of the three the brief offered: **full damage is taken and the swing
continues uninterrupted.** No state change, no buffer clear, no knockback, no chain break, no
`_attack = null`.

`PlayerStateMachine.HasHyperarmorAgainst:149-153` requires `IsAttackState` and measures from
`_attackStartTick`; `AttackDefinition.HasHyperarmorAt:261-269` is `localTick in [start, end)` **and**
`against <= window.resists`. `InterruptClass` ordering is `Light, Medium, Heavy, Grab`
(`Contracts/Ids.cs:46`), so `resists: Medium` absorbs Light and Medium and nothing above.

Against Morrowfang's real kit (classes extracted from `MorrowfangAttackTable.cs`): 4 steps are Light,
11 Medium, 5 Heavy, 0 Grab.

| window | ticks | resists | Morrowfang steps it absorbs |
|---|---|---|---|
| `maul.art.leap` | 0-39 | Heavy | **20 of 20** |
| `vigil.art.deflectcut` | 0-18 | Heavy | **20 of 20** |
| `maul.heavy` | 24-44 | Medium | 15 of 20 |
| `maul.charged` | 0-11 | Medium | 15 of 20 |
| `maul.counter` | 0-19 | Light | 4 of 20 |
| `vigil.heavy` | 22-32 | Light | 4 of 20 |

**Yes, the player can trade a hit and keep swinging** — but only in those six windows, and only the
two Weapon Arts (each costing a full Toll bar) survive the five Heavy steps that are the fight's real
threats: chain pounce, shoulder rush, twin pounce first and second, frenzy rush.

There is also an accidental, universal, two-tick trade window: because every Morrowfang step is
guardable and therefore deferred (F-6), the player's hitbox stays live through ticks T, T+1 and T+2
after being contacted. Any swing already in its active window when the boss connects will land. That
is not authored anywhere and nobody decided it.

Three sub-findings:

* **The Thorn Glaive has zero hyperarmor on any of its ten rows.** Not one window. The kit sold as
  long-reach and mobile is the only one that can never trade.
* **Charging destroys the hyperarmor you were promised.** `ChargeHold` is deliberately excluded from
  `IsAttackState` (`PlayerStateMachine.cs:120-131`), so `HasHyperarmorAgainst` returns false for its
  entire duration. On `maul.heavy` the armour runs [24, 44) and `branchAt` is 34 — hold the button
  and ticks 34-44 of armour evaporate. `TickChargeHold` (`:579-600`) also never calls `TryAccept`,
  so **there is no exit from a charge except releasing it.** A full Maul charge is 60 ticks of
  rooted, unarmoured, uncancellable standing still. Partial mitigation, found at `:588-593`: a
  sub-threshold release rewinds `_attackStartTick` to `_now - BranchAt`, which hands the remaining
  armour ticks back.
* No light attack on any weapon has hyperarmor, which is correct for the genre.

### F-12 A same-tick trade is decided by registration order — for unguardable hits only — READ FROM CODE

`HitDetection.Tick:128-161` iterates `_combatants` in registration order and calls
`_resolver.Resolve` inline from inside the sweep (`:366`). If the boss resolves first and staggers
the player, `PlayerStateMachine.ApplyReaction:1238` sets `_attack = null`, so when the player's entry
is reached `source.ActiveDefinition` is null (`PlayerCombatant.cs:101`) and the player's hitbox is
closed for that tick without firing.

For Morrowfang this is currently harmless, because all 20 steps are guardable and therefore deferred
two ticks (F-6), so both hits land. For any future unguardable melee step, or for an attack with
`piercesPostHitProtection`, the outcome of a trade depends on the order `ArenaSceneRoot` happens to
call `CombatWorld.Register` (`Arena/ArenaSceneRoot.cs:228` for the boss vs
`Player/PlayerController.cs:143` for the player). That ordering is not pinned by anything I could
find.

### F-13 Tracking works; the charged attacks' authored `turnRate` is dead — READ FROM CODE + MEASURED

Tracking is `TickAttack:525` — inside `[trackingStart, trackingEnd)` the motor is told to face the
correction target at the normal facing rate, and outside it `HoldFacing()`. Every player row sets
`trackingEnd == windUpEnd`, so the swing's direction locks the moment the wind-up ends. That is the
correct genre shape.

**How hard it turns** is a *total degrees* budget, not a rate. `EnterAttack:1029` calls
`_motor.SetCorrectionCap(correctionCapDegrees)`; `PlayerMotor.Tick:290-298` clamps each tick's step
to `_capRemaining` and decrements it by the degrees actually used. So `correctionCap: 22` on
`vigil.light1` means 22 degrees *in total*, spendable in two ticks at the locked facing rate
(`facingSpeedLocked` 660 deg/s = 11 deg/tick). Authored caps run from 26 (glaive.light1) down to 8
(vigil arts).

**The bug:** all three charged rows author `turnRate: 90` *and* `correctionCap: 0`. `TickAttack:526`
falls through to the `TurnRateDegPerSec` branch and calls `SetFacing(..., 90)`, but the cap was set
to 0 at `EnterAttack`, and `PlayerMotor.Tick:293` clamps the step to `_capRemaining` = 0 — **the yaw
never changes.** `ChargedRelease` never calls `SetCorrectionCap` again, so the 0 persists for the
whole release. `TurnRateDegPerSec` is read at exactly one place in the project
(`PlayerStateMachine.cs:526`), and the charged rows are the only ones that author a non-zero value,
so the field is dead data game-wide. Turning during `ChargeHold` itself does work —
`TickChargeHold:584-585` resets the cap to `float.MaxValue` first.

Dead by the same mechanism: `glaive.dodgeattack` authors `trackingEnd: 0` and `correctionCap: 0`, so
the Glaive's rolling attack cannot be aimed at all after acceptance. The Vigil and Maul versions
author 12 and 10 degrees.

### F-14 Latency vs. commitment — INFERRED from the traced path

These are different things and only one of them is a problem.

**Latency (press -> first simulated tick of the attack).** Additive, at 60 fps:

| stage | cost | source |
|---|---|---|
| Input System event -> callback | 0-1 frame (0-16.7 ms) | package-default `ProcessEventsInDynamicUpdate` runs in `PreUpdate`, before `SimulationDriver.Update` (`[DefaultExecutionOrder(-1000)]`, `SimulationDriver.cs:23`) |
| callback -> tick that ingests it | 0-1 tick (0-16.7 ms) | accumulator, `SimulationDriver.cs:115-120` |
| ingest -> acceptance | **0** | `InputIngest` is phase 0 and `PlayerState` is phase 1 of the same tick (`Core/SimulationPhase.cs:13-14`) |
| acceptance -> first hitbox | 12-44 ticks | authored startup, the table |

Mean added latency is therefore about **16 ms, bounded at 33 ms**, before display. That is good and
should not be touched. The back-dating in `InputTimestampToTick` does **not** reduce it: `pressTick`
feeds only the perfect-guard window and the `ActionAccepted` telemetry
(`PlayerStateMachine.cs:881-885`); acceptance happens at the ingest tick regardless.

`entryBlend` is **not** latency. It is passed to `PlayerAnimatorDriver` as the Animator cross-fade
length (`PlayerController.cs:217-222` -> `PlayerAnimatorDriver.cs:108-109`,
`CrossFadeInFixedTime(hash, blend, 0, 0f)`). The simulation is already in the attack state. It is a
visual softening of the first 0-7 ticks, longest on the three heavies (7 ticks = 117 ms). It cannot
reach an active window: validator rule V-12 refuses an `entryBlend` that overlaps the first active
window (`AttackValidator.cs:94-102`).

One caveat I could not close: no `InputSettings` asset exists anywhere under `Assets/` or
`ProjectSettings/`, so the update mode is whatever Input System 1.20.0 defaults to.
`SHARED_CONTRACTS.md` §3 names `ProcessEventsInDynamicUpdate` explicitly, but **nothing in the
repository pins it**, so an editor-side change would break §3 silently.

**Commitment** is the other half, and it is enormous by design. The table's "first out" column is the
honest number: 400 ms on a Vigil light1, 617 ms on a Maul light1, 833-1067 ms on any heavy, 1050 ms
on the Funeral Drop landing. That is the genre and it is not the complaint. What turns good
commitment into a bad feeling is F-8 — commitment plus a buffer too short to reach the end of it
means the player is not committed, they are *disarmed*.

### F-15 Things that are already correct and should not be touched

Stated because a lane that finds nothing right is not being rigorous.

* Hit-stop's freeze set (F-4). Player sim, both animators and both render roots freeze; camera,
  shake, particles and audio keep running. Exactly right.
* Hit-stop stacking by max (F-5), and the zero-value guard at `CombatResolver.cs:530-534`: a contact
  that applied neither health nor Break requests no hit-stop and no impulse, so a Break-locked or
  phase-floor-clamped hit cannot fake an impact. Subtle and correct.
* Buffers survive hit-stop with nothing dropped (F-4).
* Cancel-window enforcement and the single priority table (F-7).
* The combo-chain hold rule (F-10).
* Per-weapon hit-stop and impulse differentiation, validated and monotone:
  `Tests/EditMode/Combat/AttackTimelineTests.cs:72-112` asserts vigil < glaive < maul for every one
  of eight attack classes, and that no row passes its §24.8 cap.
* `ImpactProfile` deriving boss impact from authored `guardPressure` instead of four flat constants
  (`Combat/ImpactProfile.cs`), with every anchor traced to a source. This is the right way to build a
  feel table and the only reason the boss's twenty steps do not all land identically.
* Dodge i-frames are now [6, 24) = 18 ticks, 48.6% of the 37-tick roll (`attacks.json`,
  `player.dodge.invulnerability`). Wave G's spec recorded 13 ticks / 35% as the defect
  (`Docs/WaveG/THE_DANCE_SPEC.md:26-33`); the committed data now matches the fix, so **that finding
  is closed.**
* The boss's masked acknowledgement layer is wired — `Morrowfang.prefab:421` `reactionLayer: 1`. The
  Wave F "component attached to nothing" class of defect does not apply to it.
* `PlayerAnimationDriver` (Presentation) is still attached to nothing — GUID
  `88f827f7a4e2b12408d413a2681e4d71` returns zero hits across every `.prefab`, `.unity` and `.asset`
  in `Assets/`. Its own header says so and warns against binding it alongside `PlayerAnimatorDriver`.
  The comment is accurate, the file is inert, and it is **not** costing anything today.

---

## 3. Needs a Unity measurement

Exact commands, all from the repo root. **None of these were run by this lane** — the editor is
shared and the brief forbade it.

**M-1. Re-green the tests this report leans on.** They already encode most of §2's control-flow
claims; a green run promotes three READ FROM CODE findings to MEASURED.

```powershell
Tools\run_editmode_tests.ps1 -Assembly Bellwrought.Tests.EditMode.Combat -Filter "InputBuffer|AttackTimeline|ImpactProfile|HitReaction"
```

**M-2. Settle F-8 with a result instead of arithmetic.** No test presses dodge early in an attack and
asserts the press is *lost*. Cheapest proof is one case in the existing harness (root's call whether
to add it):

```csharp
using (CombatHarness h = new CombatHarness(WeaponId.GraveMaul)) {
    h.Input.Press(PlayerAction.Light, 1); h.Step(1);        // maul.light1; cancel opens at local 37
    h.Input.Press(PlayerAction.Dodge, 5); h.Step(40);
    Assert.AreEqual(PlayerState.Locomotion, h.State.State); // predicted: the dodge was eaten
    Assert.IsFalse(h.Player.Buffer.Has(PlayerAction.Dodge));
}
```

**M-3. Settle F-13 (dead `turnRate`) without the editor's help.**

```powershell
Tools\run_editmode_tests.ps1 -Assembly Bellwrought.Tests.EditMode.Combat -Filter "MotorTests"
```

then one added case: enter `vigil.charged`, hold a facing target 90 degrees off body forward, step 30
ticks, assert `motor.Yaw` is unchanged. Unchanged confirms F-13.

**M-4. Settle F-3 (the silent Maul haft) with real geometry.** This needs the capture rig, because it
depends on the distance the player actually fights at:

```powershell
Tools\capture_combat_lab.ps1 -Scenario player-maul-full-kit -Seed 1 -Cameras gameplay,side,hitbox
```

Then compare `HitDetection.RequestsEmitted` (incremented at `HitDetection.cs:363`) against the number
of ticks a hitbox was open in the ledger. The gap is the pass-through count, because a pass-through
never increments it. Run `player-vigil-full-kit` as the control — the Vigil authors no zero band.

**M-5. Settle F-6 (the 2-tick split) and F-12 (trade order) against the live boss.**

```powershell
Tools\capture_boss.ps1 -Scenario morrowfang-phase1-all-attacks -Seed 1
```

The ledger records `HitContact`, `HitLanded` and `HitStopRequested` with their ticks
(`Capture/EventLedger.cs:175-199`). Confirm `HitStopRequested.Tick - HitContact.Tick == 2` for every
boss-on-player hit and `== 0` for every player-on-boss hit.

**M-6. Pin the Input System update mode.** Open the editor once and check
`Edit > Project Settings > Input System Package > Update Mode` reads **Process Events In Dynamic
Update**. If no settings asset exists, creating and committing one closes the F-14 caveat and makes
`SHARED_CONTRACTS.md` §3 enforceable.

**M-7. The only thing that can answer the owner's sentence.** Everything above is mechanism. Whether
40 ms of freeze plus a 0.14 camera impulse plus a head nod *reads* as weight is a judgement on film:

```powershell
Tools\capture_combat_lab.ps1 -Scenario player-vigil-full-kit -Seed 1 -Cameras gameplay,side
```

at the 0.25x review speed the script already produces.

---

## 4. What I could not establish

1. **Whether any of this is what the owner is feeling.** "The attacks feel just weightless" is a
   perception. I have established the mechanism precisely, and can say which levers are unused
   (F-1, F-2) and which are actively broken (F-8, F-13). I cannot rank those against art, audio and
   VFX quality — this lane audited none of them, and two prior waves worked there.
2. **How often the Maul's silent haft case (F-3) actually fires.** It needs the real engagement
   distance against Morrowfang's real hurtbox capsules, which is a capture, not a calculation (M-4).
   The data proves the mechanism exists; it does not prove the player meets it.
3. **The combatant registration order (F-12).** `ArenaSceneRoot.BindEarly` registers the boss at
   `:228` and `PlayerController.Build` registers the player at `:143`; which `Awake`/`Start` wins is
   a Unity ordering question I cannot settle by reading. Currently masked by the 2-tick deferral and
   would only surface on a future unguardable melee step.
4. **Whether `entryBlend` is visible as softness.** I established it is a cross-fade and not latency,
   and that V-12 keeps it clear of the first active window. Whether 117 ms of blend on the three
   heavies reads as a limp wind-up is a film question (M-7).
5. **The perfect-guard window across a hit-stop boundary.** `InputTimestampToTick` stamps a press
   made during hit-stop at the frozen tick, because `_frameRate` is 0 (`CombatClock.cs:77`, `:49`).
   I traced that this leaves the *forward* half of the window (`pressTick + 8`) behaving identically
   to a press made outside hit-stop, and only makes the 2-tick late grace unusable. I did not
   execute it and it is fiddly enough that I will not call it settled. **INFERRED.**
6. **Anything about Dame Avel, Odran or the duo.** Only Morrowfang's table exists in code, so the
   hyperarmor coverage in F-11 is Morrowfang-only. The same six player windows will cover a different
   fraction of a kit with Grab steps in it — Morrowfang has none, and `resists` cannot reach `Grab`
   on any authored window.
7. **Frame-rate sensitivity.** Everything above assumes 60 fps. The accumulator makes the *tick*
   timeline frame-rate independent, but the input-to-tick latency in F-14 and the perceived length of
   a real-seconds hit-stop are not. No measurement at 30 or 144 fps was possible here.
8. **Whether the 2-tick deferral's accidental trade window (F-11) is load-bearing.** It exists, it is
   universal against Morrowfang, and nobody authored it. Removing the deferral for Morrowfang (which
   F-6 suggests) would also remove that window. I did not trace what else depends on it beyond
   `OnGuardPressed` (`CombatResolver.cs:708-730`).

---

## 5. Missing from the DS3 melee vocabulary

Checked against the brief's candidate list. "Absent" means I searched and found nothing, naming
where I looked.

| feature | present? | evidence |
|---|---|---|
| Running / sprinting attack | **absent** | `PlayerState` has no run or sprint state (`Contracts/Ids.cs:97-112`); `Locomotion` covers all ground movement and `TickLocomotion` has one attack path |
| Backstep | **absent** | a neutral-stick dodge is a full 37-tick roll backwards, not a short step — `EnterDodge:961-987` falls back to `-_motor.Forward` (or away from the lock) and runs the same authored 2.58 m curve |
| Rolling attack | **present** | `DodgeAttack` state, gated from local tick 24 of the roll, per weapon, with its own stamina cost (`PlayerStateMachine.cs:607-617`) |
| Guard counter | **present** | `GuardCounter`, window 0.65-0.70 s after a guarded hit (`TryEnterCounter:892-901`) |
| Direction tracking during wind-up | **present, with two dead rows** | works via `trackingStart/End` + a total-degrees `correctionCap` (F-13); dead on all three charged rows and on `glaive.dodgeattack` |
| Weapon-on-weapon or weapon-on-shield clang | **absent** | `HitDetection.SweepWindow` sweeps hit shapes only against `ICombatant.GetHurtbox` (`:338-356`). `PlayerCombatant.HurtboxCount` is 2 — body and head (`PlayerCombatant.cs:39-69`). There is no weapon hurtbox and no shape-vs-shape test anywhere. `HurtZone.Weapon` exists in the enum (`Contracts/Ids.cs:54`) and nothing produces it |
| Chip damage through guard | **present** | `health = damage x (1 - GuardReduction)` with `guardReduction: 0.80` -> 20% of raw bleeds through (`CombatResolver.ResolveGuarded:451`) |
| Hitbox-vs-hurtbox trade on the same tick | **present but unspecified** | see F-12; currently decided by the 2-tick deferral rather than by a rule |
| Poise / hyperarmor | **present, thin** | six windows across three weapons; the Glaive has none (F-11) |
| Knockback from a player hit | **authored twice, discarded** | F-2 |
| Jump attack | **absent** | no jump in `PlayerState`; `maul.art.leap` is a Weapon Art, not a traversal move |
| Attack cancel on hit-confirm | **absent, and correctly so** | no cancel window or recovery value anywhere is conditioned on `_landedInState`; whiff and hit have identical recovery, which is the DS3 behaviour |

The three that would most change how a swing feels, in order: **weapon-on-weapon clang** (the whole
reason a parry-less beast fight still reads as physical), **a running attack** (the only move in DS3
that closes distance on your own terms), and **backstep** (the short, cheap, non-committal
repositioning that makes the roll a decision rather than the only verb).

---

## 6. Shared-contract change requested

One, and it is a request for a ruling rather than a patch. `SHARED_CONTRACTS.md` §3 fixes the input
buffers as flat per-action tick counts ("Buffers measured in ticks: Dodge 10 (spec 0.16 s), Light 12,
Heavy 12, ..."). That wording is what makes F-8 true: a Dodge press can never outlive 10 ticks, so on
27 of 30 player attacks the dodge input is unreachable from the first half of the move.

The project already owns the mechanism that fixes it — `InputBuffer.SetHold`, which §3's own chain
rule uses for Light and Heavy — and §3 does not currently say whether a hold may be applied to a
cancel action. Requested amendment, for root to accept, reject or bound:

> §3, buffers: a state may register a hold for **any** buffered action at the first tick that state
> can honour it, not only for the chain actions. The action's authored buffer length then counts from
> that tick. Applied to Dodge and Guard against an attack's `cancelStart`, this makes a dodge pressed
> anywhere inside an attack arrive on the tick the cancel window opens.

This changes commitment, not latency: the attack still runs to `cancelStart`, and the dodge still
cannot start one tick earlier than it can today. What changes is that pressing early stops being
punished with silence. I have not implemented it and this lane is read-only.

A second, smaller item that is **not** a contract change but needs a decision: F-8's other half is
that an expired buffer entry publishes no event at all, so the silence is invisible to the HUD, the
audio layer and the capture ledger. `ActionRefused` already exists in §6's event list. Publishing it
on expiry would cost nothing and would let M-4/M-5 count the problem instead of inferring it.
