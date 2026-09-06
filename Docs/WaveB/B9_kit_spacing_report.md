# B9 — Scenario kit spacing (closed-loop approach, spacing assertions, honest Weapon Art)

```
Result: COMPLETE
```

## 0. What was wrong — including a fifth defect the four handed to me implied

Cycle 2's four findings were taken as given. Investigating them turned up a fifth, larger one that
changes the shape of the fix: **the `StandoffMetres` constants were themselves wrong**, so even a
perfectly closed-loop approach to 1.55 / 1.75 / 2.10 m would have missed with most of the kit.

The old constants read the weapon `chain` band table in `attacks.json` as if `a`/`b` were distances
from the *player root* (`vigil blade 0.15–1.35 m → 1.55 m`). They are distances **along the weapon**
from the grip. And what actually decides contact is not that table at all: it is the **baked**
hit-shape track (`HitShapeSource.Baked`, `source: 2` in every `Data/Weapons/**/*.asset`), which
carries real per-tick capsule positions from B4's placeholder clips. Those clips reach much less far
than the authored chain lengths imply — and in the glaive's case point almost straight up.

**Method.** An offline replica of the runtime contact test: parse the baked `a[] / b[] / radius[] /
band[]` arrays out of the asset YAML, advance the player by each attack's authored `motion`
(`MotionSpec.Progress`, smoothstep), and overlap every non-zero-scale weapon capsule against the
Practice Effigy hurtbox stack with `CapsuleMath.Overlap`'s rule (`segmentDistance <= rWeapon +
rHurtbox`). Inputs verified against source, not assumed:

* hurtboxes = `PracticeEffigyDefinition.DefaultHurtboxes` — body a(0,0.85,0) b(0,1.45,0) r0.50,
  base r0.40, crown r0.30 (also mirrored in B2's `ContactBandTests`);
* overlap rule = `CapsuleMath.Overlap` (line 145, `distance = d - rA - rB; return distance <= 0`);
* band bytes decode to the weapon chains (`vigil 00`=Blade/Blade, `maul 0302`=Haft/Head,
  `glaive 010100`=Shaft/Shaft/Blade), and array lengths equal `chainLength × sampleCount`;
* scene spacing = `PracticeEffigyScenario.DefaultStandoffMetres` = 1.7 m;
* legal floor = 0.88 m (player `capsuleRadius` 0.38 + effigy body volume 0.50 → soft push).

**Validation against the cycle-2 capture.** At the separation those runs actually had (0.98 m) the
replica reproduces what the critics measured, which is why I trust it:

| Observed in cycle 2 | Replica at S ≈ 0.98–1.20 |
|---|---|
| glaive: 10/10 hits on `shaft`, never `blade` | every glaive attack contacts **Shaft** first — at *every* separation |
| maul `utility`: contacts, no damage | `maul.utility` presents the zero-scale **Haft** at every separation |
| vigil and maul landed real hits, caused a Break | vigil **Blade** / maul **Head**, 20–40 contact samples |

## 1. The closed-loop seam — how a timeline row now observes the world

`TimelineInputSource` gained a second list beside its rows: **gates**.

```
IScenarioWorldView            separation, direction-to-target, Toll, stamina — all Try*, all planar
ScenarioWorldView             the Lab binding: the two ICombatants + PlayerResources
TimelineGate                  AtTick, Kind{Separation|Toll|Stamina}, Target, Tolerance, BudgetTicks,
                              SkipUntilTick, Label
TimelineGateOutcome           what it asked for, what it measured, when it resolved, what it skipped
```

A gate at authored tick `G` blocks every row authored at or after `G`. While it is unresolved,
`Drain` returns nothing and `PollHeld` returns the gate's own steering vector — so the gate holds the
stick, exactly like a player walking to their mark. When it resolves at tick `T`, every remaining row
slips by `T − G`, which preserves the authored rhythm *inside* a cluster (combo windows, charge
holds) while letting the approach take as long as it really takes. Slip is monotonic.

The separation controller is bang-bang with a braking margin. It measures the closing speed by finite
difference on the observed separation and releases the stick once the remaining error is inside the
ramp-down distance that speed needs (`v² / 2a`, `a` = BALANCE's 46 m/s² deceleration) plus 2 cm — so
it does not orbit the mark. It is satisfied only when `|error| <= tolerance` **and** `|closing speed|
<= 0.35 m/s`, i.e. the press starts from a stationary, known pose.

Wiring: `ScenarioRunner.Run` builds a `ScenarioWorldView` from the `PlayerCombatant`,
`context.Target` (falling back to the bound `PracticeEffigy`) and `player.Core.Resources`, and calls
`_input.AttachWorld(view)`.

### What happens when a budget expires — four channels, none silent

1. the gate closes as `BudgetExpired` with **what it actually measured** recorded (`NaN` when nothing
   was observable, printed as `observed n/a`, never as 0);
2. `ScenarioRunner.Finish` logs every gate — `Debug.Log` for a reached one, **`Debug.LogWarning`** for
   a failure — as `[QA] kit spacing <label>: … BUDGET EXPIRED target … observed …`;
3. the whole set is written beside the analysis as **`<scenario>.spacing.json`**
   (schema `bellwrought.kit-spacing/1`; `worldViewBound`, `slipTicks`, `failedGates`, and a row per
   gate) and added to the runner's notes;
4. **the run's exit code is downgraded to `QaExit.Flags` (10)** — a kit that did not reach the
   distance it claimed cannot leave a passing capture behind.

The same four channels fire for the open-loop fallback: with no world view bound every gate resolves
`OpenLoop`, which also counts as a failure. Degrading quietly to open loop is precisely the bug this
task exists to remove, so it is not allowed to be quiet.

## 2. The standoffs, re-derived per cluster

A single standoff per weapon cannot work: each light in a chain walks the player 0.15–0.25 m closer
(authored `MotionSpec`), so a chain that *starts* at the standoff *ends* inside the body capsule, and
the utility, the dodge attack and the Art all reach differently again. Each authored cluster now
carries its own gate. For each, the feasible range is

```
[ 0.88 + advance_i , window_i + advance_i ]   intersected over the cluster's attacks
```

where `window_i` is the largest separation at which attack *i*'s damaging band is still the first
contact (from the baked replica) and `advance_i` is the authored forward travel of the cluster's
earlier attacks. The target is the midpoint, pulled no further out than `0.88 + 0.55` so contact stays
deep rather than grazing; the tolerance is the distance to the nearer edge, capped at 0.12 m.

| cluster | vigil | maul | glaive |
|---|---|---|---|
| Opener (light1) | 1.25 ±0.12 | 1.25 ±0.12 | 1.14 ±0.12 |
| Pair (light1→2) | 1.35 ±0.12 | 1.30 ±0.12 | 1.24 ±0.12 |
| Chain (light1→3) | 1.43 ±0.12 | 1.42 **±0.04** | 1.31 **±0.08** |
| Heavy | 1.43 ±0.12 | 1.43 ±0.12 | **1.06** ±0.12 |
| Charged | 1.43 ±0.12 | 1.43 ±0.12 | 1.39 ±0.12 |
| Punish (l1→l2→heavy) | 1.43 ±0.12 | 1.42 **±0.04** | 1.31 **±0.08** |
| Utility | 1.02 ±0.12 | 1.00 ±0.12 | 0.91 **±0.02** |
| DodgeAttack (at its own start) | 1.11 ±0.12 | 1.16 ±0.12 | 1.43 ±0.12 |
| Art | 1.22 ±0.12 | 1.43 ±0.12 | 1.43 ±0.12 |

The tight tolerances are not sloppiness: the maul's `light2` stops reaching at 1.22 m while its
`light3` needs 1.38 m of room to stay out of the body capsule, leaving 9 cm of usable band. That is a
property of the placeholder clips, and it is now visible instead of implicit.

## 3. Predicted separation at every attack row

Full model: the gate controller (with PlayerMotor's own accel/decel ramp), plus each attack's authored
`MotionSpec` applied in Authored mode (which ignores the stick, as the motor does), plus the dodge
travel; the band column is the baked-geometry replica at the predicted separation. Started from the
scene's 1.7 m.

| row | tick | intended standoff | predicted sep at press | band | contact samples |
|---|---|---|---|---|---|
| **vigil** |||||
| vigil.light1 (opener) | 114 | 1.25 | 1.20 | Blade | 28/28 |
| vigil.light1 (pair) | 229 | 1.35 | 1.40 | Blade | 28/28 |
| vigil.light2 | 255 | 1.35 − 0.20 | 1.20 | Blade | 20/36 |
| vigil.light1 (chain) | 382 | 1.43 | 1.40 | Blade | 28/28 |
| vigil.light2 | 408 | 1.43 − 0.20 | 1.20 | Blade | 20/36 |
| vigil.light3 | 436 | 1.43 − 0.40 | 1.00 | Blade | 36/36 |
| vigil.heavy | 557 | 1.43 | 1.45 | Blade | 16/36 |
| vigil.charged | 714 | 1.43 | 1.46 | Blade | 16/36 |
| vigil.light1 (punish) | 978 | 1.43 | 1.46 | Blade | 24/28 |
| vigil.light2 (punish) | 1004 | 1.43 − 0.20 | 1.26 | Blade | 16/36 |
| vigil.heavy (punish) | 1042 | 1.43 − 0.40 | 1.06 | Blade | 36/36 |
| vigil.dodgeattack | 1369 | 1.11 | 1.24 | Blade | 20/28 |
| vigil.utility | 1610 | 1.02 | 1.03 | Blade | 8/20 |
| vigil.art.timeoutcut | 1725 | 1.22 | 1.26 | Blade | 28/36 |
| **maul** |||||
| maul.light1 (opener) | 114 | 1.25 | 1.20 | Head | 32/36 |
| maul.light1 (pair) | 229 | 1.30 | 1.35 | Head | 28/36 |
| maul.light2 | 263 | 1.30 − 0.25 | 1.10 | Head | 32/44 |
| maul.light1 (chain) | 398 | 1.42 | 1.43 | Head | 24/36 |
| maul.light2 | 432 | 1.42 − 0.25 | 1.18 | Head | 15/44 |
| maul.light3 | 471 | 1.42 − 0.50 | 0.93 | Head | 12/40 |
| maul.heavy | 592 | 1.43 | 1.45 | Head | 24/48 |
| maul.charged | 749 | 1.43 | 1.45 | Head | 40/40 |
| maul.light1 (punish) | 1013 | 1.42 | 1.46 | Head | 24/36 |
| maul.light2 (punish) | 1047 | 1.42 − 0.25 | 1.21 | Head | 10/44 |
| maul.heavy (punish) | 1100 | 1.42 − 0.50 | 0.96 | Head | 12/48 |
| maul.dodgeattack | 1430 | 1.16 | 1.27 | Head | 12/36 |
| maul.utility | 1672 | 1.00 | 0.97 | **Haft** | 8/20 — **zero damage, data defect** |
| maul.art.land | 1790 | 1.43 | 1.41 | Head | 20/20 |
| **glaive** (Blade unreachable — Shaft at ×0.8 is the best available) |||||
| glaive.light1 (opener) | 116 | 1.14 | 1.12 | Shaft | 28/28 |
| glaive.light1 (pair) | 229 | 1.24 | 1.22 | Shaft | 16/28 |
| glaive.light2 | 252 | 1.24 − 0.20 | 1.02 | Shaft | 32/36 |
| glaive.light1 (chain) | 381 | 1.31 | 1.33 | Shaft | 8/28 |
| glaive.light2 | 404 | 1.31 − 0.20 | 1.13 | Shaft | 26/36 |
| glaive.light3 | 431 | 1.31 − 0.35 | 0.98 | Shaft | 37/48 |
| glaive.heavy | 551 | 1.06 | 1.11 | Shaft | 24/52 |
| glaive.charged | 710 | 1.39 | 1.44 | Shaft | 32/44 |
| glaive.light1 (punish) | 978 | 1.31 | 1.35 | Shaft | 8/28 |
| glaive.light2 (punish) | 1001 | 1.31 − 0.20 | 1.15 | Shaft | 16/36 |
| glaive.heavy (punish) | 1037 | 1.31 − 0.35 | 1.00 | Shaft | 32/52 |
| glaive.dodgeattack | 1357 | 1.43 | 1.56 | Shaft | 36/36 |
| glaive.utility | 1606 | 0.91 | 0.90 | Shaft | 12/24 |
| glaive.art.part1 | 1724 | 1.43 | 1.43 | Shaft | 28/28 |

Every gate reaches its target; slip is 139 / 154 / 150 ticks against a 240-tick allowance; the walked
kit ends at tick 2037 / 2102 / 2036 against `durationTicks` 2258 / 2308 / 2246. The closest any press
gets is 1.00 / 0.93 / 0.90 m — all outside the 0.88 m body capsule, so nothing clips. **One row is
still off-band: `maul.utility`, and no separation fixes it.**

Compare with the old script under the same model: every attack fired at 0.98 m regardless of weapon,
the glaive never left the shaft, and the dodge attack fired from 2.8–3.5 m.

## 4. The dodge attack and the utility

The dodge attack could never be fixed by a re-centre: the follow-up must be pressed *inside* the
dodge, so wherever the dodge lands is where it fires from. A neutral dodge (`EnterDodge` falls back to
`-AimWorld` when the stick is under the 0.18 dead zone) goes **away**, which is why the follow-up
fired from 4–6 m.

The fix is arithmetic. `PlayerStateMachine` line 862 holds a Light pressed during a dodge until
`DodgeAttackEarliestTick` (23), where `EnterAttack` replaces the dodge's authored motion — so the
dodge completes `MotionSpec.Progress(23/60 / 0.49) = 0.8785` of its travel, no more. The kit therefore
backs off to `dodgeAttackStandoff + 3.35 × dodgeMultiplier × 0.8785` (4.05 / 3.93 / 4.52 m, inside the
14 m arena), dodges **toward** the effigy with the stick held, and presses the Light at dodge-local
tick 12. The dodge attack then starts at 1.11 / 1.16 / 1.43 m — and lands.

The utility gets its own, closer gate because it is the short move of every kit (`vigil.utility`
window 1.16 m, `maul.utility` 1.13 m, `glaive.utility` 0.93 m against chain standoffs of 1.02–1.43 m).

## 5. The maul's chain now uses the maul's combo windows

The old script pressed the chain at +23 and +27 ticks for all three weapons — the *glaive's* numbers.
Mid-window offsets from `attacks.json`, now per weapon:

| | light1 combo | press | light2 combo | press |
|---|---|---|---|---|
| vigil | 0.34–0.52 s (20.4–31.2 t) | **26** | 0.38–0.57 s (22.8–34.2 t) | **28** |
| maul | 0.47–0.66 s (28.2–39.6 t) | **34** | 0.56–0.74 s (33.6–44.4 t) | **39** |
| glaive | 0.31–0.46 s (18.6–27.6 t) | **23** | 0.37–0.54 s (22.2–32.4 t) | **27** |

The maul's chain was previously pressed 5 and 7 ticks *before* its own window opened, surviving only
if the 12-tick buffer carried it. That is consistent with the measured Toll: the vigil's 28 is exactly
`8 (full chain) + 20 (Break)`, the maul's 20 is the Break alone (no clean chain), the glaive's 8 is
the chain alone.

The punish cluster got the same treatment, plus one more: its heavy now waits for **light2's recovery
to end** (`recoveryEnd` 0.64 / 0.88 / 0.60 s → 38 / 53 / 36 ticks) because `Heavy` is not in light2's
cancel list and the 12-tick heavy buffer expires 2 ticks short on the maul. The whole cluster spans
64 / 87 / 59 ticks, inside the effigy's 144-tick riposte window.

## 6. The Weapon Art: seeded, and said so

**The Toll is seeded, not earned. The Art firing in these captures is not evidence that the Toll
economy reaches 100.**

Against a frozen Practice Effigy only three of BALANCE §4's gain rules can fire — full light chain
(+8), causing Break (+20), attack ≤1.0 s after a clean dodge (+6). Perfect guard and close call need
an effigy that attacks. The kit performs one of each, so **34 points is the whole earnable budget**.
Cycle 2 measured 28 / 20 / 8, which decomposes exactly into those rules minus the ones whose attacks
did not connect — the economy is implemented correctly; the kit simply cannot pay 100.

Earning 100 honestly would need ~9 more clean light chains. Each costs 45–69 stamina against a 30/s
regen, so each needs a 1.5–2.5 s wait: 35–45 s added to a ~34 s move-list capture, turning it into a
Toll farm. That is not a reasonable kit length, so I took the brief's second option.

`ScenarioCatalog.SeededArtToll = 66f`, chosen so `66 + 8 + 20 + 6 = 100` exactly: every gain still
publishes a `TollChanged` with its real source (nothing is clamped away), the meter is visibly
climbing on film, and the Art is affordable at the end. Fix wave 2's defect 11 — starting at the cap,
which made every gain rule unobservable — is not reintroduced.

The seed is a convenience, not a lie: the Art row carries a **Toll gate**. If the meter is short when
the row comes up, the gate waits its budget and then **drops the press** (`SkipUntilTick` covers the
press and its release) and flags the run. Nothing presses a button it knows will be refused. The rows
after the Art — phial, lock on, lock off — still run.

## 7. Stamina gates

Adding gates made one more silent refusal visible: the punish cluster costs 56 / 76 / 52 stamina
immediately after a charged heavy that cost 35 / 44 / 33, inside a 2.4 s window. The same mechanism
covers it — a `Stamina` gate before the full chain, the charged and the punish waits until the bar can
pay for what is about to be spent (costs summed from `attacks.json`, pinned by a test). It never
steers; it only waits.

## 8. Evidence

**Compile** — 0 errors, 0 warnings, `-WarnAsError`, all 33 assemblies:
`C:\PFS\projects\bellwrought\Logs\offline\b9\Bellwrought.Capture_compile.log`,
`…\Bellwrought.Tests.PlayMode.Capture_compile.log`; all-assembly run log
`C:\PFS\projects\bellwrought\Logs\compile_offline_20260906-072248.log`, final test-assembly run
`C:\PFS\projects\bellwrought\Logs\compile_offline_20260906-072349.log`.

**New tests** — `Assets/Bellwrought/Tests/PlayMode/Capture/KitSpacingTests.cs`, all `[Category("F1")]`:

| test | what it proves |
|---|---|
| `EveryAttackRowIsPrecededByASpacingGate` | no attack press in any of the three kits fires before a spacing gate, and each one's gate target is one of that weapon's stated standoffs. The "Art fired from 7 m" class of defect fails here at authoring time. |
| `EveryClusterStandoffKeepsTheWholeClusterInsideItsContactWindow` | for all 27 (weapon × cluster) pairs: `target + tolerance` stays under the measured contact window, and `target − tolerance − clusterAdvance` (the cluster's LAST press, after the earlier attacks walked the player in) stays out of the 0.88 m body capsule. **This is the assertion the brief asked for.** |
| `ClusterAdvanceMatchesTheAuthoredAttackMotion` | the inward drift the standoffs budget for is the real one — the sum of `motion.forward` read out of `attacks.json`. Retuning a displacement fails this. |
| `DodgeLaunchDistanceIsTheDodgeAttackStandoffPlusTheDodgeTravel` | the launch point is the dodge-attack standoff plus `3.35 × dodgeMultiplier × 0.8785`, and the follow-up Light is pressed before `DodgeAttackEarliestTick` so the state machine can hold it. |
| `GatesWalkToTheStandoffAndEveryAttackFiresInsideTolerance` | driven through PlayerMotor's own accel/decel ramp from 1.7 m, every gate reaches its target inside its budget, resolves within tolerance, and each cluster's **opening** press fires inside that tolerance. The closed loop actually closes. |
| `TheWalkedKitFinishesInsideTheScenarioDuration` | the walked kit fits inside the catalog's `durationTicks` and the slip stays inside `SlipAllowanceTicks` — no capture is truncated mid-kit. |
| `AGateThatCannotReachItsTargetExpiresLoudly` | a kit that cannot move expires its first gate after exactly its budget, records what it measured, and puts `BudgetExpired` in the spacing JSON; a world that can observe nothing reports `NaN` / `observed n/a` rather than 0. |
| `WithoutAWorldViewEveryGateReportsOpenLoop` | with no world view every gate resolves `OpenLoop`, still counts as a failure, produces zero slip, and drains every row in authored order. |
| `TheWeaponArtIsSkippedWhenTheTollIsShortAndFiresWhenItIsNot` | at Toll 42 the `WeaponArt` press never leaves the source, the skip is recorded on the gate, the run is flagged, and the phial and lock rows still fire; at Toll 100 the Art fires. |
| `TheSeededTollIsStatedAndExactlyCoversTheArtWithTheEarnableToll` | `SeededArtToll + 8 + 20 + 6 == 100`, the seed is below the cap, and all three scenarios carry it. Pins the arithmetic the seed's honesty rests on. |
| `ChainPressesSitInsideEachWeaponsOwnComboWindow` | each combo offset lies inside the *preceding* attack's `comboStart..comboEnd` read from `attacks.json` — against the data, not a copy of it. |
| `ThePunishClusterIsTimedToTheWeaponAndFitsTheRiposteWindow` | `Light2RecoveryTicks` equals `recoveryEnd × 60` from the catalog, and the cluster fits the 144-tick riposte window. |
| `StaminaGateCostsMatchTheCatalog` | each gate's cost is the sum of its cluster's `stamina` values from `attacks.json`, and no cluster costs more than the bar holds. |
| `AStaminaGateHoldsTheClusterUntilTheBarCanPayForIt` | with an empty bar the maul's chain waits (`WaitedTicks > 0`) rather than pressing into a `NoStamina` refusal, and resolves on a bar that can pay. |

**Changed tests** — `InvariantAndTimelineTests.cs`:
`SameScript_ProducesIdenticalIntentStreams_AndHashes` now expects `durationTicks` to include
`SlipAllowanceTicks`; `RecordRoundTrip_IsStableAndReplaysIdentically` now compares `RowContentHash()`
(a `.bwrec` carries rows only) and asserts the recording has no gates while the full `ContentHash()`
differs.

**Offline analysis** (not committed; scratchpad): baked-track parser + contact replica, the per-cluster
feasible-range solver, and the full walked-kit prediction that produced §3.

## 9. What I could not verify without the engine

1. **Nothing Unity-side was run.** "Compiles offline" is the strongest claim here. Root must import,
   run the PlayMode tests, and recapture.
2. **The prediction is a model.** It reproduces the cycle-2 capture on three independent points
   (glaive shaft-only, maul utility haft-only, vigil/maul landing), but it samples the baked track per
   tick with 4 sub-steps and interpolates only the player position, while `HitDetection.SweepWindow`
   sweeps between samples. It will slightly *under*-report contact, not over-report.
3. **One divergence I could not resolve.** Cycle 2 reported `maul.light2` producing "three visible
   contacts and zero damage". The sim replica says its Head band reaches at that separation, and
   `EM_ZeroBand_PassesThrough` says the Haft cannot consume the instance. Either the render-socket
   probe and the sim track disagree, or something in detection eats it. Worth watching in the recapture.
4. **Soft-body push is not modelled.** The predicted separations stay above 0.88 m so it should not
   engage, but the glaive utility at 0.90 m has only 2 cm of margin.
5. **The Toll model assumes the three gain rules fire as BALANCE describes.** The decomposition of the
   measured 28 / 20 / 8 is strong evidence, but if any rule pays differently the meter will not reach
   100 — in which case the Art is skipped and flagged, not faked.
6. **`ScenarioRunner.cs` changed under me while I was editing it** (another agent is in that file).
   My three edits applied cleanly, but root should re-check them after integration — see §10.

## 10. Files changed

```
modified  Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs
modified  Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs
modified  Assets/Bellwrought/Scripts/Capture/ScenarioRunner.cs        (3 small blocks — see below)
new       Assets/Bellwrought/Tests/PlayMode/Capture/KitSpacingTests.cs
modified  Assets/Bellwrought/Tests/PlayMode/Capture/InvariantAndTimelineTests.cs
new       Docs/WaveB/B9_kit_spacing_report.md
```

`ScenarioRunner.cs` is not in my named file list but the seam has to be wired somewhere the runner
owns; it is inside `Scripts/Capture` (B6's folder, this task's domain) and is not one of the three
files another agent reserved. The edits are:

* a `_spacingPath` field + `SpacingPath` property;
* in `Run(...)`, right after `_input.Attach(driver.Clock)`: build `ScenarioWorldView` and
  `AttachWorld` it (only when the script has gates), noting it when the actors are missing;
* in `Finish(...)`, before the input source is restored: write `<scenario>.spacing.json`, log every
  gate, and downgrade `code` to `QaExit.Flags` on any failure.

## 11. Remaining risks

1. Nothing Unity-side verified — import, tests, capture are all root's (see §9.1).
2. **`maul.utility` (Haft Check) deals zero damage at every legal separation.** Its baked track reaches
   0.45 m forward, so only the zero-scale Haft can touch. Spacing cannot fix it; the kit stands as
   close as the window allows so the contact is at least on film.
3. **The Thorn Glaive cannot land its Blade band at any separation.** Its baked clips hold the weapon
   near-vertical (track max Y ≈ 3.3 m, max forward Z 0.65–0.99 m), so the `tip→hook` Blade band at
   1.85–2.25 m along the shaft never reaches an effigy topping out at 2.05 m. Every glaive hit will be
   a Shaft hit at ×0.8 — cycle 2's "10 of 10 on the shaft" was not a spacing bug, and the recapture
   will still show it until the clips or the chain change. **The glaive's identity claim ("best
   spacing", WEAPON_MATRIX §13.4) cannot be evidenced until then.**
4. The glaive utility gate targets 0.91 m with ±0.02 — 3 cm from the top of its window and 3 cm from
   the body capsule. It is the most likely single row to miss.
5. Tolerances of ±0.04 (maul chain/punish) leave little room for anything the model omits (facing
   rotation during the approach, hit-stop, the effigy's own drift).
6. The gate report rides in a new sidecar; `run_contact_capture.ps1` does not know about
   `<scenario>.spacing.json` yet, so it will not be copied to Q: or indexed with the other artifacts.
7. Exporting a gated script to `.bwrec` writes the **authored** ticks, not the realised ones. Replaying
   that recording is open loop by construction. Nothing does this today except the round-trip test.
8. `HitShapeBakeTests.cs` line 30 documents `VigilStandoffMetres = 1.55f` as mirroring
   `TimelineInputSource.StandoffMetres`. Its own literal still compiles; the comment is now stale.
9. My test names are not in `Docs/QA_MATRIX.md` (B9 has no ids there). See §12.

## 12. Shared-contract change requested

1. **`AnalysisWriter` should carry the spacing result.** I could not touch `AnalysisWriter.cs`
   (reserved). Requested: a `KnownFlags` entry `SPACING_BUDGET_EXPIRED` and a top-level `spacing`
   block mirroring `<scenario>.spacing.json`, so `contact_analyzer.py` can refuse a PASS on a run whose
   kit never reached its mark instead of relying on the exit code alone. Exact text for §11's runner
   contract: *"`<scenario>.spacing.json` (schema `bellwrought.kit-spacing/1`) is written beside the
   analysis for any scenario whose input script carries spacing gates; `failedGates > 0` forces exit
   10."*
2. **`Docs/QA_MATRIX.md`**: add ids for the fourteen `KitSpacingTests` cases above (suggested block
   `F1-SPACING-01..14`) so root's runner can address them by id.
3. **`Docs/BALANCE.md` §6.2–6.4 / WEAPON_MATRIX**: record that with the current baked clips the Thorn
   Glaive's Blade band and the Grave Maul's Haft Check are unreachable, and that the Practice Effigy
   kit standoffs are 1.14–1.43 m rather than the 1.55/1.75/2.10 previously written down. This is a
   B4 (clip reach) / B7 (bake) / B2 (chain rest lengths) question, not a capture one.
4. **`ContactBandTests.cs` / `HitShapeBakeTests.cs`** (B2): their `KitStandoffMetres = 1.7f` and
   `VigilStandoffMetres = 1.55f` no longer describe what the kit does. Not a compile break; worth
   re-pointing at `ScriptedInputSource.StandoffMetres(weapon, KitCluster.Chain)`.
5. **`Tools/run_contact_capture.ps1`** (B1): copy `<scenario>.spacing.json` to the capture folder and
   print an `ARTIFACT` line for it.
