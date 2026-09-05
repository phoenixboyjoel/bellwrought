# B5 — Boss Systems Engineer: boss framework skeleton + Practice Effigy (F1-05)

Agent: B5 (Wave B, Fencepost 1 scope: framework + Break dummy, no Morrowfang). Date: 2026-09-05 (10:45–11:20 local).
Repo: `C:\PFS\projects\bellwrought`, single checkout, no git/Unity run by this agent (WAVE_B_RULES §2).

```
Result: PARTIAL
```
Everything F1-05 lists exists, compiles offline with `-WarnAsError` (0 errors / 0 warnings in 7 assemblies), and the pure-logic
tests were **executed** on plain .NET against the offline-built DLLs (23 pass, 0 fail; 7 need the editor because they call
`ScriptableObject.CreateInstance` / `Application.dataPath`). PARTIAL, not COMPLETE, because (a) no Unity-side result exists
(import, `.meta`, Test Framework XML, prefab/data generation, PlayMode) — root owns those; (b) boss attack *geometry* still
uses a placeholder frontal capsule until the framework adopts B2's `IAttackTrackSource`/`HitShapeTrack`, which landed in
`Scripts/Combat` mid-session (integration point recorded below, not wired to avoid compiling against a mid-edit assembly).

## Work completed

### 1. `Bellwrought.Bosses` runtime assembly (`Assets/Bellwrought/Scripts/Bosses/`, refs Contracts + Core only; `autoReferenced:false`)
- **`BossBrain`** (pure static): `Select(in SelectionSnapshot, PhaseRuntime, BranchRuntime[], IBranchPoolView, in BrainTuning, ICombatRng, float[] weights, RejectReason[] rejects) → SelectionResult`.
  Order: one `NextFloat01()` draw **first, on every path** (weighted / culmination / idle-breaker / reposition / duo-support), so the
  stream advances exactly once per decision and `rngStateBefore + snapshot + data` replays any decision offline; duo grace →
  Support; culmination (HP ≤ threshold, `Once`/`Cooldown` policy) → Forced; anti-idle hard stop → idle breaker if it passes the
  hard filters; hard filters in asset order (cooldown with idle relaxation, distance band, angle band, **anti-repeat**:
  `noConsecutive`/phase-wide group rule vs the last branch's group, `forbiddenPredecessors`, last branch's
  `forbiddenSuccessors`, arena runway, line of sight, safe frame, Commit Token, projectile budget normal/peak, heal-punish-only);
  multiplicative weights (distance-band fit 1.0 core → 0.5 edge, **same group ×0.35, previous-two ×0.5**, heal-punish ×3.0, guard
  streak ×1.8, retreat ×1.5, hugging ×1.6, anti-idle ×2.5); deterministic roulette with asset-order tie-break. Reads no
  UnityEngine.Object, no player object, no input, no time. `HealPunishEligible` encodes **D-012**: Healing committed state only,
  window [0.10, 1.15] s after the drink animation began, never on the first heal of the attempt, never twice within 20 s.
- **`SelectionSnapshot`** (readonly struct, value fields only, `Builder` staging struct, `ComputeHash()` FNV digest): distance,
  signed angle, arena edge/runways, safe-frame flags, committed player state + entry tick, guard streak, retreat distance,
  time-in-close-range, heal count, last heal-punish tick, last/prev branch + last group, neutral seconds, boss HP/Break, token
  state, projectile budget free (normal/peak). No field of any input type (reflection test).
- **`BossStateMachine`** over the 12 `BossState` members (Dormant, Intro, Acquire, Reposition, Telegraph, Attack, Recover,
  PhaseTransition, Stagger, RiposteWindow, Death, EncounterComplete). Decisions only in Acquire (every 0.10 s after a 0.35 s
  neutral gap) and Reposition (every tick, 1.2 s timeout). **Branch frozen at Telegraph entry** as an immutable `BranchInstance`
  (`CurrentBranch` has no setter; no API replaces it); multi-step branches run inside Attack with authored `gapBefore`/tell/
  active windows and the only permitted runtime condition (`StepConditionKind.PlayerInDistanceBand`, read once at the step's
  scheduled start); one `AttackInstanceId` minted per step active window; Recover uses the last executed step's recovery.
  The only cancel paths are `NotifyBreak / NotifyImpact / NotifyGuardBroken / NotifyArmorBreak / NotifyInvalidPath /
  NotifyDeath` (+ `Reset`), each stamping `Cancel{reason, tick, step}` into the audit row. Phase exits are data
  (`HealthFractionAtOrBelow` / `HealthAbsoluteAtOrBelow` floor, `BreakCountAtLeast`, `ElapsedSecondsAtLeast`); a pending
  transition lets the current step and Recover finish, then PhaseTransition (first-view duration, skip after `skipEarliest` on
  later views, `ControlLock/ControlReturn` + `PhaseTransitionStarted/Ended` published), then Acquire after a 0.5 s neutral.
  Break → Stagger(0.6 s) → RiposteWindow(2.4 s, `BreakEnded` on exit) → Recover(get-up). `ForceNext` (hard filters still
  apply unless the dev unsafe flag), `FreezeAi`, `SuppressAutonomy`, `SetPhase(index, playTransition)`, `SkipIntro`,
  `TrySkipTransition`. Publishes `BossStateChanged`, `TelegraphStarted` (cue id, accessibility tag, severity, branch-selected
  tick), `PhaseThresholdReached`, `BreakEnded`; a small `IBossStateListener` (default interface methods) carries host effects.
- **`BossHealth : IDamageable, IBreakable`** — sole HP/Break/floor owner. `ApplyHealthDamage` clamps to the next phase entry HP,
  returns `DamageResult(applied, 0, overflow, Ok)`; at the floor: `ThresholdLocked`, Break intake frozen, machine notified;
  refuses `Invulnerable` outside damage-accepting states, `ThresholdLocked`, `Dead`. `ApplyBreak` returns applied, publishes
  `BreakMeterChanged`, `BreakOccurred(punishSeconds = riposte)` once per crossing. `MarkDead` only when the floor is 0.
  `ZoneMultiplier` carries the riposte weak-point bonus (head/shoulder 1.15× first 1.4 s).
- **`BreakMeterModel`** (pure): threshold, recovery delay ticks, recovery per tick, lockout after crossing until `EndRiposte`,
  external lock (transition/floor/stagger), `ResetMeter` for `BreakCarryPolicy.Reset` (Odran). **`GuardMeterModel`** (pure):
  D-009 class table light 10 / heavy 30 / charged 45 / shove 40 / guard-counter 35, guard-broken stagger, refill, regen.
- **Data**: `BossDefinition` (id, max health, `BreakProfile`, lifecycle timings, arena circle, body, static `HurtboxCapsule[]`,
  `PhaseDefinition[]`, `BossBalanceDefinition` ref) → `BossRuntime` (plain classes, no UnityEngine.Object) via `ToRuntime`;
  `PhaseDefinition` (explicit pool, no-consecutive groups, exit rules, transition first-view/skip, `breakOnEnter`, pacing,
  idle breaker, culmination + repeat policy); `BranchDefinition` (id, group, tags, bands, cooldown, weight, no-consecutive,
  forbidden lists, token/frame/LOS/runway/peak-budget flags, cue ids, `BranchStep[]`); validators on every asset
  (id grammar `^[a-z]+\.[a-z0-9]+(\.[a-z0-9]+)*$`, undeflectable melee ⇒ `floorcue.broken_ring` + `AccessibilityTag.Undeflectable`,
  culmination weight 0, first step never conditional, transition 2–7 s, floors strictly decreasing, riposte inside BALANCE §4).
- **`BossBalanceDefinition`** (BALANCE-backed ScriptableObject) → `BrainTuning` / `BossPacing` structs; `Defaults` holds the
  ledger values (caps 90/160, Break delay 3.0 s, punish 2.0–3.5 s, heal-punish 20 s / first-heal exempt / [0.10,1.15] s, A4
  weight factors, duo 1.2 s / 0.55 s); `Validate` fails when the asset drifts from the ledger.
- **`ProjectileBudget`**: caps read from the definition (never literals), `TryReserve(count, usesPeakBudget)` before selection,
  `OnSpawned/OnDespawned/CancelReservation`, `PeakLive`, `Refusals`, `Reset`.
- **`ICommitToken`** + `TokenLease` + **`SingleBossCommitToken`** (owner always holds; no grace) so every boss runs one selection path.
- **`SelectionRecord`** (§17.9 / A4 §3.3 BranchRecord as a readonly struct: seed, boss/phase, reason, branch, tick, rngStateBefore,
  draw, total weight, candidates, snapshot hash, distance/angle/player state, tell/recover/cancel stamps) in a fixed
  **`SelectionAuditLog`** ring (256) exposed read-only as `ISelectionAuditView` (Count, Capacity, TotalAppended, Get, TryGetLatest).
- **`BossEncounter`** MonoBehaviour: `IBossEncounter` (BossId, Team, State, 1-based Phase, `IBossPhase` views, AttackIds, Begin,
  ForceAttack(+Unsafe), SetPhase, FreezeAi), `IEncounterReset` (deterministic: machine/pool/audit/break/projectiles/token reset,
  selection stream reseeded from `attemptSeed` stream 0, cosmetic stream 1, motor teleport), `ISeedable`, `ISimulationStep`
  (registers in `SimulationPhase.BossBrains` via `Bind(SimulationDriver)` — no `FindObjectOfType`), `IBossBody`,
  `IActiveHitShapeSource`/`IAttackSource`, `ILockTarget` (chest lock point), `IHitReceiver` (pure veto). `BossPerception`
  builds the snapshot from `IPlayerObservable` + arena circle + optional `ICameraFrameQuery`; `BossMotor` is a minimal
  kinematic motor (turn stages, goal reposition, arena clamp; per-attack motion profiles are F2).
- **`StableHash.Of`** = FNV-1a 32 over UTF-16 code units — verified identical to B2's `AttackDefinition.HashId`.

### 2. Practice Effigy (`Scripts/Bosses/PracticeEffigy/`)
- **`PracticeEffigyDefinition`** (all numbers): health 1000 / never dies / refill after 4 s idle; `BreakProfile` 255, **delay 3.0 s
  (BALANCE §4)**, 30/s, stagger 0.6 s, **riposte 2.4 s (inside §4's 2.0–3.5; Morrowfang row)**, get-up 0.8 s, head 1.15× / 1.4 s;
  zone multipliers per `HurtZone`; guard meter 110 + D-009 class table + 27 player move ids (BALANCE §6) classified; behaviours
  Idle / Guarding / TelegraphedSwing (configurable tell 0.6 s, active 0.15 s, recovery 0.8 s, interval 2.5 s, damage 15, GP 18,
  deflectable, reach 2.0 m, 120° arc) / PerfectGuardTrainer (2.0 s cadence, 0.5 s tell, always deflectable, countdown
  `BossAudioCue`); hurtbox capsule track authored in data (stone base `Leg`, iron body `Body`, brass crown `Head`); validator
  rejects BALANCE drift (delay ≠ 3.0, riposte outside [2.0, 3.5], tell ≤ 0 …).
- **`PracticeEffigy`** MonoBehaviour: `IDamageable`, `IBreakable`, `IHitReceiver`, `ILockTarget`, `IActiveHitShapeSource`,
  `ISimulationStep`, `IEncounterReset`, `ISeedable`. Never subtracts health itself; the resolver calls `ApplyHealthDamage`
  (guarding: frontal 125° arc → 20% residual, `OverflowDiscarded` = prevented, `DamageReason.ArmorAbsorbed`, guard meter drained
  by the move's class, `GuardBroken` event at 0) and `ApplyBreak` (threshold → Stagger → Riposte → Recover with `BreakOccurred`,
  `BreakMeterChanged`, `BreakEnded`). Swings publish `TelegraphStarted` → `HitboxActivated`/`AttackStarted` → `HitboxDeactivated`
  with a sub-tick-interpolated sweep capsule; one `SelectionRecord` per swing so the F1 overlay sees the same shape as a boss;
  `NextActiveStartTick` and `StateView` (BossState mapping) for overlays; `SetBehaviour`, `SetInvulnerable` for the Lab menu.
- **Generator** (`Scripts/Bosses/Editor/PracticeEffigyGenerator.cs`, asm `Bellwrought.Bosses.Editor`, Editor-only, refs Bosses +
  Contracts + Core + `Bellwrought.Editor`): `[ContentGenerator(100, Name="PracticeEffigyData")]` →
  `Assets/Bellwrought/Data/Bosses/BossBalance.asset` + `Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset` (created
  with ledger values, validated-not-clobbered on later runs); `[ContentGenerator(200, Name="PracticeEffigyPrefab")]` →
  **`Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab`** (path kept for B6): root `PracticeEffigy` component wired to the
  definition, `Visual/` bell-like primitive stack (stone base, iron rim/body/shoulder, brass crown/clapper, colliders removed),
  `Hurtboxes/` named empties mirroring the data capsules, `LockOn` at chest height; deterministic rebuild, GUID kept. Menu
  `Bellwrought/Bosses/Validate Boss Data` validates every boss data asset.

### 3. Tests
EditMode `Bellwrought.Tests.EditMode.Bosses` (Editor platform, `UNITY_INCLUDE_TESTS`, refs Contracts/Core/Bosses/TestRunner/nunit):
| Test | Proves | Offline run |
|---|---|---|
| `BossBranchSelectionTests.BranchFrozenAtTellStart` (**E12**) | branch selected at tick T is frozen at Telegraph entry (`TellStartTick == SelectionTick`), byte-identical through Telegraph/Attack/Recover under a chaotic snapshot stream and a queued `ForceNext`; released only at Recover exit; only `NotifyBreak`/`NotifyInvalidPath`/`NotifyDeath` cancel (3 cancels, reasons Break/InvalidPath/Death); Stagger 36 → Riposte 144 → get-up 48 ticks measured on state-entry ticks; audit row stamped tell/recover/cancel | PASS |
| `BossBranchSelectionTests.Snapshot_HasNoInputTypes` | every `SelectionSnapshot` field is a readonly value type; none from `Bellwrought.Input`/`UnityEngine.InputSystem`; none named `InputIntent/IInputSource/InputPhase/ICameraFrame/IPlayerObservable/RecentAction/PlayerAction` | PASS |
| `BossBranchSelectionTests.Asmdef_BossesDoesNotReferenceInput` | `Bellwrought.Bosses.asmdef` references ⊆ {Contracts, Core, Combat}, never Input/Player/Camera, name refs only, `autoReferenced:false` | needs editor (`Application.dataPath`) |
| `BossBranchSelectionTests.BossState_HasExactlyTheTwelveRequiredStates`, `DamageAccepting_StatesMatchA4Table` | §10.7 enum + A4 §1.2 table | PASS |
| `AntiRepeatTests.AntiRepeat_NoConsecutiveGroup` (**E13**) | 10 000 seeded draws on the Morrowfang P1 pool: never `dragging_circle` twice in a row, never rake-group → rake-group, never `twin_pounce` → `shoulder_rush`; > 1/3 of decisions select; every branch selected at least once | PASS |
| `AntiRepeatTests.GroupsAndPreviousTwoRespected` (E13 canonical) | weights: same group ×0.35 and previous-two ×0.5 exactly (40 → 7.0 / 7.0 / 40); `noConsecutive` (branch and phase-wide) rejects with `NoConsecutive`; `forbiddenSuccessors` rejects with `ForbiddenSuccessor` | PASS |
| `AntiRepeatTests.Selection_DeterministicGivenSeed` | 10 000 draws twice with seed 1234 → identical (tick, branch, draw, rngStateBefore, reason); seed 1235 diverges | PASS |
| `AntiRepeatTests.Selection_OneRngDrawPerSelection` | a mirror RNG advanced once per `Select` stays in lock-step for 10 000 draws incl. reposition decisions; culmination path draws once; `Once` policy never returns it again | PASS |
| `AntiRepeatTests.HealPunish_EligibleOnlyAfterAnimStart_AndCapped` | D-012: 0.05 s no / 0.10 s yes / 1.20 s no; first heal never; 19.9 s no / 20.0 s yes | PASS |
| `BreakMathTests.*` (8) | 100+100+55 crosses once then locks; recovery starts at exactly 180 ticks and runs 0.5/tick (60 → 0 in 2.0 s); new Break damage re-arms the delay; Morrowfang riposte 1.15× for 84 ticks then 1.0, meter 0 after `EndRiposte`; external lock freezes intake and recovery; effigy defaults → 180/144/84 ticks, 27 guard rows, validator catches drift (3 problems); guard meter 110 − 4×30 → broken, refilled after 72 ticks | 5 PASS, 3 need editor (`CreateInstance`) |
| `ProjectileBudgetTests.*` (4) | caps 90/160 from the definition; 91st refused; peak only with the flag; spawn/despawn accounting; reservation precedes spawn; `Balance_DefaultsMatchLedger` parses `Docs/BALANCE.md` (caps, 3.0 s, 2.0–3.5 s, Phial 1.15 s) against `Defaults` | 1 PASS, 3 need editor |
| `EncounterResetTests.*` (4) | 4000-tick fight replays a byte-identical audit log after `Reset(seed)`; different seed differs; reset clears every runtime fact; ring buffer drops oldest and counts; `SeedDerivation.ForStream` == `XorShift128.FromIndex` | PASS |
| `PhaseThresholdTests.*` (4, E14 skeleton) | 660 − 78 → 649 with overflow 67; `ThresholdLocked` refuses; Break frozen at the floor; `MarkDead` no-op while a floor remains; live attack completes before exactly one transition; phase 2 floor 0 → 649 dmg → 0 → Death once; invulnerable in Dormant/Intro; Break through `BossHealth`: Stagger → Riposte (head 1.15×) → Recover → Acquire with meter 0 | PASS |

PlayMode `Bellwrought.Tests.PlayMode.Bosses` (`PracticeEffigyTests`, 5 `[UnityTest]`, real `SimulationDriver`, ticks via
`ICombatClockControl.Step`): contracts implemented + bound + hurtbox zones; Break threshold → `BreakOccurred` once (punish
2.4 s) → Riposte (head 1.15×, intake locked) → Recover (`BreakEnded`, meter 0) → Idle; 60 Break recovers 0 in the 3.0 s delay
then ≈30 in the next second; damage clamps at 1 HP; guarding: 70 → 14 applied / 56 prevented / `ArmorAbsorbed`, heavy = 30
guard damage, 4 heavies break the guard, then full damage; telegraphed swing: `HitboxActivated.Tick − TelegraphStarted.Tick ==
36` (0.6 s tell), active 9 ticks, one activation, one audit row; trainer exposes `NextActiveStartTick` and is deflectable.
**Compiled, not executed** (needs the editor).

## Files changed (all new; no `.meta` written — Unity generates them on import)
- `Assets/Bellwrought/Scripts/Bosses/Bellwrought.Bosses.asmdef` (new)
- `Assets/Bellwrought/Scripts/Bosses/StableHash.cs`, `BossEnums.cs`, `IdRules.cs`, `BossBalanceDefinition.cs`, `SelectionSnapshot.cs`, `BranchDefinition.cs`, `PhaseDefinition.cs`, `BossDefinition.cs`, `SelectionAudit.cs`, `BranchPool.cs`, `BossBrain.cs`, `BreakMeterModel.cs`, `GuardMeterModel.cs`, `ProjectileBudget.cs`, `CommitToken.cs`, `BranchInstance.cs`, `BossStateMachine.cs`, `IActiveHitShapeSource.cs`, `BossHealth.cs`, `BossPerception.cs`, `BossMotor.cs`, `BossEncounter.cs` (new, 22 files)
- `Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/PracticeEffigyDefinition.cs`, `PracticeEffigy.cs` (new)
- `Assets/Bellwrought/Scripts/Bosses/Editor/Bellwrought.Bosses.Editor.asmdef`, `PracticeEffigyGenerator.cs` (new)
- `Assets/Bellwrought/Tests/EditMode/Bosses/Bellwrought.Tests.EditMode.Bosses.asmdef`, `BossTestData.cs`, `BossBranchSelectionTests.cs`, `AntiRepeatTests.cs`, `BreakMathTests.cs`, `ProjectileBudgetTests.cs`, `EncounterResetTests.cs`, `PhaseThresholdTests.cs` (new)
- `Assets/Bellwrought/Tests/PlayMode/Bosses/Bellwrought.Tests.PlayMode.Bosses.asmdef`, `PracticeEffigyTests.cs` (new)
- `Docs/WaveB/B5_boss_framework_report.md` (this file, new)
- Not created: `Assets/Bellwrought/Bosses/PracticeEffigy/` (nothing to put there without art; code lives in `Scripts/Bosses/PracticeEffigy/` inside the framework assembly, data is generated into `Data/Bosses/PracticeEffigy/`), `Tools/blender/bosses/**` (primitives from code suffice for the dummy), `Assets/Bellwrought/Data|Prefabs/**` (generator output — root runs `regenerate_unity_content.ps1`).
- Not touched: `Scripts/Contracts`, `Scripts/Core`, `Scripts/Combat`, `Scripts/Editor`, `Packages`, `ProjectSettings`, other agents' folders, anything under `C:\Users\phoen\OneDrive\**`. Gitignored side effects: `Logs/offline/b5/*`, `Logs/compile_offline_20260905-*.log`.
- Scratch (outside the repo, `…\scratchpad\b5runner\`): `OfflineTestRunner.cs`, `Walkthrough.cs`, `run.ps1`, `walk.ps1`, `bin\` (copies of the offline DLLs + Unity modules + nunit).

## Commands run
- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses -OutDir Logs\offline\b5` — exit 0 (twice during development: 15 files 0/0, then 24 files 0 err / 2 warn CS0649 → fixed with `SetDefinition` setters)
- `… compile_offline.ps1 -Assembly Bellwrought.Bosses.Editor -OutDir Logs\offline\b5 -WarnAsError` — exit 0 (Contracts, Core, Bosses, Editor, Bosses.Editor all 0/0), final run 11:17:51
- `… compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Bosses -OutDir Logs\offline\b5 -WarnAsError` — exit 0 (7 sources, 261 refs, 0/0), final run 11:18:00
- `… compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses -OutDir Logs\offline\b5 -WarnAsError` — exit 0 (0/0), final run 11:17:55
- Offline NUnit smoke (scratch runner, plain .NET 8, DLLs from `Logs\offline\b5` + `nunit.framework.dll` 2.0.5 unity-custom + `UnityEngine.*Module.dll`): `dotnet OfflineTestRunner.dll Bellwrought.Tests.EditMode.Bosses.dll` — first run **18 pass / 5 fail / 7 needs-editor** → fixes below → final **23 pass / 0 fail / 7 needs-editor**, exit 0
- Walkthrough: `dotnet Walkthrough.dll 8` — exit 0, output in `Logs\offline\b5\selection_walkthrough.log`
- Not run: git (any), Unity (any), Blender.

### Defects the offline run caught (fixed at the cause before this report)
1. **Real framework bug** — `BossBrain` computed `remaining = CooldownUntil − Tick` with `CooldownUntil = long.MinValue` for never-used branches → signed overflow once `Tick > 0` → every branch rejected as `Cooldown` after the first pick. Fixed: compare `until > Tick` first, subtract only then (`BossBrain.cs` HardFilter). Both AntiRepeat tests failed on it; both pass now.
2. Test bug — E12 asserted the frozen branch after the tick in which Recover legitimately exited (branch released). Fixed the loop; added a lower bound (> 60 ticks in branch).
3. Test arithmetic — recovery ticks 180..200 are 21 ticks (49.5), not 20 (50). Fixed expectations.
4. Test assumption — Acquire decides on its very first tick, so a branch *was* live when the Break landed; the test now uses `SuppressAutonomy(true)` (Practice mode) for the no-branch case. Two timing assertions rewritten on `StateEnteredTick` deltas (the machine transitions on the tick that satisfies `elapsed ≥ duration`).

## Evidence
- `Logs\offline\b5\Bellwrought.Bosses_compile.log` — `exit: 0 … errors 0; warnings 0; result OK` with `-warnaserror+` in the response file (24 sources, 204 refs).
- `Logs\offline\b5\Bellwrought.Bosses.Editor_compile.log` — errors 0, warnings 0, `-warnaserror+`, `UNITY_EDITOR` defines, 259 refs (UnityEditor modules).
- `Logs\offline\b5\Bellwrought.Tests.EditMode.Bosses_compile.log`, `Bellwrought.Tests.PlayMode.Bosses_compile.log` — errors 0, warnings 0, `-warnaserror+`.
- `Logs\offline\b5\Bellwrought.Contracts_compile.log`, `Bellwrought.Core_compile.log`, `Bellwrought.Editor_compile.log` — dependencies rebuilt in the private OutDir, 0/0 (Core had 20 files at the last run: B1 landed GameFlow/Settings/Save concurrently; no interaction).
- `Logs\offline\b5\offline_editmode_tests_run.log` — the 23/0/7 run above (which tests passed, which need the editor and why).
- `Logs\offline\b5\selection_walkthrough.log` — the seeded walkthrough below, printed by `BossBrain.Select` itself.
- Not evidence, explicitly: no Unity import, no `.meta`, no Test Framework XML, no generated prefab/data assets, no PlayMode execution, no captures. "Compiles offline + pure tests pass on plain .NET" is the strongest claim here.

### Seeded selection walkthrough (numbers from the code path; selection seed `0xB055`, scenario seed `0x5CE4`, BALANCE defaults)
Pool = Morrowfang P1 rows (A4 §5.1 weights/bands/cooldowns) + `p2.twin_pounce` so the forbidden-successor rule is present. Tick 0, player 1.04 m, −84.9°.
```
decision 0 @ tick 0: rngStateBefore 0x01135589 → the ONE draw u = 0.816839 (state after 0xDE321E75)
  bell_jaw_snap   [snap]  weight 30.000  cumulative 30.000
  foreclaw_rake   [rake]  weight 28.000  cumulative 58.000
  rake_bite_delay [rake]  weight 16.000  cumulative 74.000   <== u·total = 0.816839 × 74.000 = 60.446 < 74.000 → chosen
  chain_pounce / dragging_circle / collar_toll / shoulder_rush / twin_pounce: reject Distance (bands 4.5–11 / 2.5–7 / 3.5–12 / 6–14 / 4–11)
  => Weighted morrowfang.p1.rake_bite_delay; branch frozen at tick 0; cooldown until tick 300 (5.0 s); tell+active+recovery 118 ticks
decision 1 @ tick 139 (118 + 0.35 s neutral gap): player 13.60 m, last = rake_bite_delay
  rngStateBefore 0xDE321E75 → u = 0.302403 (exactly one draw again: 0x1520B960)
  rake_bite_delay: reject Cooldown (until 300); everything else reject Distance except
  shoulder_rush [rush] weight 7.518 = 12 × edge fit 0.625 (13.60 m sits in the 12.4–14.0 taper: 0.5 + 0.5·(14−13.6)/1.6)  → chosen
decision 2 @ tick 332: player 6.26 m, last = shoulder_rush, prev = rake_bite_delay; u = 0.958937
  chain_pounce 34.000 | dragging_circle 16.371 (6.26 m in the 6.1–7.0 taper) | collar_toll 20.000 | twin_pounce 22.000 → cumulative 92.371;
  u·total = 88.578 falls in twin_pounce's slice (70.371, 92.371] → chosen; shoulder_rush reject Cooldown (until 529)
decision 3 @ tick 526: player 12.50 m; every candidate rejected (Distance / Cooldown) → Reposition — the draw u = 0.728695 was still consumed (state 0xD042DD15 → 0x4A66858A)
decision 4 @ tick 532: player 1.17 m, last = twin_pounce; u = 0.535317; snap 30 | rake 28 | rake_bite 16 (cooldown 300 expired) → u·74 = 39.613 → foreclaw_rake
decision 5 @ tick 652: 4.13 m, last = foreclaw_rake (group rake); dragging_circle 18.000 | collar_toll 13.682 → u·31.682 = 18.584 → collar_toll
decision 6 @ tick 813: 4.02 m, last = collar_toll; dragging_circle 18.000 | twin_pounce 11.126 → u·29.126 = 15.065 → dragging_circle
decision 7 @ tick 999: 8.63 m, last = dragging_circle → circle rejected Cooldown (noConsecutive would also reject it: same group as last); chain_pounce 34 | shoulder_rush 12 | twin_pounce 22 → u·68 = 26.519 → chain_pounce
```
Anti-repeat in the log: at decision 7 `dragging_circle` (group `circle`, `noConsecutive`) is the last branch and cannot be re-selected; at decision 4 `shoulder_rush` would have been rejected `ForbiddenPredecessor` after `twin_pounce` had it been in band (it was out of band at 1.17 m; the 10 000-draw test covers the in-band case). One RNG draw per decision is visible in the `rngStateBefore → rngStateAfter` chain: each decision's "after" is the next decision's "before", including the reposition at decision 3.

## Remaining risks
1. **Nothing Unity-side is verified.** Root must: import (`.meta` for 37 new files + 5 asmdefs), run `run_editmode_tests.ps1` (expect 30 Bosses tests; the 7 `CreateInstance`/`dataPath` ones only run there), `regenerate_unity_content.ps1` (two generators, order 100/200; check `content-report.json` lists `PracticeEffigyData` and `PracticeEffigyPrefab`, then commit the prefab and the two data assets — one prefab per commit), `run_playmode_tests.ps1` (5 effigy tests). `Assemblies_NoForbiddenReferences` (B1) should pass for the 5 new asmdefs (Bosses ⊆ {Contracts, Core}; two `*.Editor` Editor-only; two tests with `UNITY_INCLUDE_TESTS`).
2. **Boss hit geometry is a placeholder** (`BossEncounter.GetActiveHitShape`, `// TODO(F1-05 → F2)`): a frontal capsule chest → chest + (bodyRadius + 1.0 m). B2's Combat now exists with `IAttackTrackSource : IAttackSource` (ActiveDefinition, ActiveAttackStartTick, ParentInstance, InstanceForWindow, GetRootPose) and `HitDetection` sweeping `AttackDefinition.HitShapes`; the resolver looks attacks up by `AttackIdHash` in its registry. F2 integration: (a) add `Bellwrought.Combat` to `Bellwrought.Bosses.asmdef` (allowed by §9), (b) `BossEncounter`/`PracticeEffigy` implement `IAttackTrackSource` (my `IActiveHitShapeSource` becomes redundant), (c) each `BranchStep.attackId` resolves to a registered `AttackDefinition` with a baked `HitShapeTrack` (B2's `HitShapeSynthesizer`/`HitShapeBaker`), (d) bosses implement Combat's `IRecoveryStateProvider` for the ×1.25 Break-in-recovery rule. Not wired now because Combat was mid-edit during this session and compiling against it would have tied my exit-0 to B2's state.
3. **Effigy guard resolution is boss-side**, keyed by `HitContext.AttackIdHash` → `GuardDamageClass` table on the definition (D-009 values). The resolver does not yet know about boss guard meters; when B2 adds a boss-guard path, the effigy's `ApplyHealthDamage` guard branch should move behind it. `DamageReason.ArmorAbsorbed` is reused to mean "absorbed by the target's guard".
4. **A4 angle bands are not in the test pool** (`BranchRuntime.Simple` uses 180°); distance bands, cooldowns, groups, weights and the three explicit rules are. Real Morrowfang data (F2) carries ±45°/±70°/±60°.
5. `BossHealth.HasHyperarmorAgainst` returns true for every class (bosses are interrupted only by Break/Impact/Death per A4 §0). If B2's resolver treats hyperarmor as "no reaction, still damage" this is right; if it also skips `ApplyReaction`, nothing changes because the boss reaction is a no-op.
6. **BALANCE.md has no Practice Effigy row**; the effigy asset cites §4 (3.0 s, 2.0–3.5 s) and Morrowfang's §7 row (255, 30/s, 2.4 s, 1.15×/1.4 s). `BalanceLedgerMatchesDataAssets` (E28, root) cannot check the effigy until a row exists (request 3).
7. `IBossStateListener` uses C# 8 default interface members (fine on Unity 6 / .NET Standard 2.1 and IL2CPP; compiled by Unity's own Roslyn here). If the project's API compatibility level were ever set to .NET Framework 4.x-without-DIM this would fail to compile in-editor — not the case for 6000.3.
8. The heal-punish 20 s cap is bookkept in the state machine (`LastHealPunishTick` when a HealPunish-tagged branch freezes while eligible) and fed back through the snapshot; the *bonus weight* is capped, and heal-punish-only branches are rejected outside eligibility, but a HealPunish-tagged branch can still be selected on its base weight (it is an ordinary attack too). That matches D-012's "cap" reading; if root wants "never select a HealPunish-tagged branch during an ineligible heal", that is one filter line.
9. Perception's `LineOfSight` is constant true (F1/F2 arenas have no occluders); the `IWorldQuery.Linecast(ArenaSolid)` hook is the obvious place when an arena needs it.
10. `SelectionSnapshot` is ~200 bytes and copied by value into `Tick(in …)` and `SelectionRecord` construction once per decision, not per tick per branch; no per-tick allocation on the boss path after construction (arrays sized at build).

## Shared-contract change requested
1. **Contracts, `Combatants.cs` (or SHARED_CONTRACTS §4)** — settle the attacker-side sweep source in one place so Bosses and Player implement the same interface without Bosses → Combat coupling for geometry. Either promote B2's Combat interface verbatim to Contracts:
   `public interface IAttackTrackSource : IAttackSource { AttackDefinition ActiveDefinition { get; } long ActiveAttackStartTick { get; } AttackInstanceId ParentInstance { get; } AttackInstanceId InstanceForWindow(int windowIndex); void GetRootPose(long tick, out Vector3 position, out float yawDegrees); }` (blocked by `AttackDefinition` living in Combat — so the alternative:) or keep it in Combat and record in SHARED_CONTRACTS §8: "`Bellwrought.Bosses` references `Bellwrought.Combat` from F2 and boss bodies implement `Bellwrought.Combat.IAttackTrackSource`; boss step ids resolve to `AttackDefinition` assets registered with the resolver". B5 implements whichever root picks; `IActiveHitShapeSource` (Bosses) is deleted then.
2. **Contracts, `Ids.cs`** — add the project-wide id hash next to `AttackInstanceId` so Combat and Bosses stop carrying private copies: `public static class AttackIdHash { /// FNV-1a 32 over UTF-16 code units public static int Of(string id) { … } }` (B2's `AttackDefinition.HashId` and B5's `StableHash.Of` are already byte-identical implementations of exactly this).
3. **`Docs/BALANCE.md` §7 (root)** — add a row so E28 covers the dummy: `| Practice Effigy (Combat Lab) | 1,000 (never dies) | 255 | delay 3.0 s, 30/s | — | guard meter 110 (D-009 classes 10/30/45/40/35); Break punish 2.4 s; head 1.15× first 1.4 s; swing tell 0.6 s / active 0.15 s / recovery 0.8 s |`.
4. **SHARED_CONTRACTS §6 (documentation)** — the task text says "BreakStarted"; the event is `BreakOccurred` (already in `CombatEvents.cs`) and the framework publishes `BreakOccurred → BreakEnded` around the RiposteWindow, plus `BreakMeterChanged` on every applied Break. No code change requested; noting the name so nobody adds a duplicate.
5. **SHARED_CONTRACTS §1 (documentation)** — record that `BossHealth` is a plain class owned by `BossEncounter` (the MonoBehaviour) rather than a component, and that the resolver targets `BossEncounter.Health`; `PracticeEffigy` is its own `IDamageable/IBreakable` (no separate health object).
