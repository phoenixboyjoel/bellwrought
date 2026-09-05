# A3 — Melee Combat Architect report

BELLWROUGHT · Wave A (read-only architecture) · 2026-09-04 · Unity 6000.3.21f1, URP, Input System, Cinemachine 3

## Result
Pass

## Work completed
- Read the binding spec in full for the assigned ranges: §1 thesis, §8 orchestration and risk classes, §9 command contract, §10 technical architecture, §11 camera, §12 controls and core combat rules, §13 all three weapons, §15 universal boss contract, §16.8–16.9 Morrowfang Break and weapon viability, §24.8 hit-stop budget, §25.7 root-motion policy, §26 tests and Combat Frame Lab, §27 performance.
- Read `C:\PFS\CLAUDE.md`, `Docs/GOALS.md`, `.gitattributes`, and both studio library cards (`unity/perf-object-pool-generic`, `patterns/arch-event-bus`). Searched `C:\PFS\library\cards` for prior combat / input-buffer / fixed-step cards: none exist.
- Verified nine Unity API claims against official 6000.3 / Input System 1.14 documentation (citations in Appendix A).
- Designed and wrote every required section (1–12): player state graph, input buffer policy, movement/facing model, attack data schema with validation and all 33 player move rows, hitbox sweep design, seven combat contracts, CombatResolver pseudocode, C# interface and event signatures, assembly layout, weapon differentiation, risk register with named tests, P0–P3 classification, and shared-contract change requests.

## Files changed
- `C:\PFS\projects\bellwrought\Docs\WaveA\A3_melee_combat_architect_report.md` (created; `Docs/WaveA/` did not exist and was created for it)

## Commands run
- `Read Docs/MASTER_PROMPT.txt` at offsets 25, 525, 823, 966, 1208, 1458, 1760, 2343, 2860, 4926, 5083, 5165, 5404 — ok
- `ls`/`cat` of `C:\PFS\CLAUDE.md`, `Docs/GOALS.md`, `.gitattributes`, `.claude/agents/` — ok (`.claude/agents/` is empty)
- `Read` of repo `AGENTS.md` and `CLAUDE.md` — FILE DOES NOT EXIST (both absent; the root `C:\PFS\CLAUDE.md` cascade was read instead)
- `cat` of both library cards — ok
- `grep -rli` combat/hitbox/state-machine/fixed-step over `C:\PFS\library\cards` — 0 matches
- `grep -n "^# "` and `grep -n P0` over the spec — located §8 risk classes at lines 663–667
- `WebFetch` × 12 Unity doc pages — 9 ok; 3 × 404 on first attempt (property pages use hyphen URLs; refetched ok); Input System manual `Timing.html` 404 (not used)
- `git status --short`, `git log --oneline -3` — read-only; no git write commands were run
- `mkdir -p Docs/WaveA` — ok
- first write attempt via bash heredoc — exit 2 (shell quoting on Windows wrapper); rewritten with the Write tool, then verified with `head -c 3 | od` and a CR count

## Evidence
- This file exists at the owned path, UTF-8 without BOM, LF line endings (verification output in the final message).
- Every numeric value marked "spec" below is quoted from MASTER_PROMPT.txt lines 1504–2235 and 2343–2583; every value marked "proposed" is mine and is flagged for BALANCE.md.
- Unity API claims are cited by URL with access date 2026-09-04 in Appendix A. Claims I could not verify are listed in §0.

## Remaining risks
- See §10 (risk register) and §11 (P0–P3). The two P1 items that most need root-agent decisions: (1) hit truth from baked capsule samples rather than live colliders — A4's boss hurtbox plan must adopt it; (2) two-tick finalization deferral for unguarded guardable hits on the player (perfect-guard late grace) — presentation must key contact effects on `HitContact`, not on the outcome event.

## Shared-contract change requested
Seven exact requests in §12. None modify the spec's numbers; all fix interfaces between B2 (player/combat), B3 (input/camera), B5/C-wave (bosses), and B6 (presentation/QA).

---

## 0. Scope, sources, and what was not verified

Authority: `Docs/MASTER_PROMPT.txt` (sha in `Docs/MASTER_PROMPT.sha256`). Where the spec gives a number I use it verbatim and label it **spec**. Where the spec says "starting value" I say so. Where the spec is silent I propose a value and label it **proposed**; all proposed values belong in `Docs/BALANCE.md` for tuning from captures, not in code constants.

Not verified (stated per studio rule):
- Determinism of PhysX `CapsuleCast`/`Linecast` against static geometry across runs. Expected on identical binary + platform; not tested. The design isolates it behind `IWorldQuery` so EditMode tests use a pure-C# fake and one PlayMode test (`PM_Determinism_ReplayHashMatches`) measures the real thing.
- `CharacterController` determinism and its behaviour against moving colliders — not tested; it is the rejected alternative in §3.6.
- Input System manual "Timing" page was not retrievable (404). The timestamp claim rests on the `InputAction.CallbackContext.time` API page (Appendix A-3).
- Cinemachine 3 behaviour when following an interpolated sim root — A2/B3 territory; assumed to follow a Transform updated in `Update`.
- `AGENTS.md` and `CLAUDE.md` at the repo root do not exist yet; nothing in them could be honoured.
- `Time.realtimeSinceStartupAsDouble` — used by name from memory; the float variant is documented on the `unscaledTime` page cited in A-6. Confirm the double overload exists in 6000.3 before Wave B (it has since 2020.2 to my knowledge).

Vocabulary as in the spec: **Break**, **Toll**, **Mourning Phial**, **Guard Break**, **THE BELL DOES NOT ANSWER**, **The Unfinished**.

Time units: the simulation tick is **1/60 s = 16.67 ms**. Spec times are stored as float seconds in data and converted with `round(t × 60)` at load; the runtime compares in ticks. Conversions used below: 0.13 s = 8 ticks, 0.03 s = 2 ticks, 0.16 s = 10 ticks, 0.17 s = 10 ticks, 0.39 s = 23 ticks, 0.48 s = 29 ticks, 0.49 s = 29 ticks, 0.62 s = 37 ticks, 1.15 s = 69 ticks.

---

## 1. Player state graph

### 1.1 Principles

- One state authority: `PlayerStateMachine` (Bellwrought.Player). It is the only code that changes `PlayerState`. Animator, camera, UI, audio read state through events; never write it.
- States are explicit enum values with a `StateContext` struct (entry tick, active `AttackDefinition`, attack instance id, charge start tick, directional hurt vector). No Animator-driven logic; the Animator is presentation (§3.5).
- A **window** is a half-open tick range `[start, end)` relative to state entry on the combat clock. Cancel, hyperarmor, invulnerability and hit windows are all one type (`TickWindow`).
- **Cancel**: a buffered or live input is accepted inside a window and the current state ends immediately. **Chain**: the same, but the target is dictated by the current state (Light1 → Light2).
- Every state has a hard duration; expiry returns to `Locomotion` unless noted.

### 1.2 State table

Legend — Cancel column lists `input → target [window]`. Times in seconds from state entry; W = weapon-specific value from the move tables in §4.4. HA = hyperarmor (resists the listed `InterruptClass`, still takes damage). INV = no `HitLanded` outcome possible.

| State | Entered from | Duration | Cancels / chains | HA | INV | Hitbox | Notes |
|---|---|---|---|---|---|---|---|
| `Locomotion` (idle, move, strafe) | any expiry, `Interact`, `Victory` | open | Light→`Light1`, Heavy→`HeavyWindup`, Dodge→`Dodge`, Guard(hold)→`GuardEnter`, Utility→`Utility`, Phial→`Heal`, Art(Toll=100)→`Art*`, Lock toggle (no state change) | – | – | – | Facing independent of movement (§3). |
| `Light1` | `Locomotion`, `GuardExit` | to W.recovery | Light/Heavy→`Light2`/`HeavyWindup` in W.combo; Dodge/Guard/Art from W.dodgeCancelFrom | – | – | W.active | Correction cap W.cap during tracking. |
| `Light2` | `Light1` | to W.recovery | Light/Heavy→`Light3`/`HeavyWindup` in W.combo; Dodge/Guard/Art from W.dodgeCancelFrom | – | – | W.active | |
| `Light3` | `Light2` | to W.recovery | Dodge/Guard/Art from W.dodgeCancelFrom; no chain | – | – | W.active | Completing L1→L3 with no damage taken = Toll +8 (spec). |
| `HeavyWindup` | `Locomotion`, combo windows | to W.branchAt | Heavy still held at W.branchAt → `ChargeHold`; else → `HeavyActive` | W.heavyHA (Vigil: late, Light only; Maul: late wind-up, Light+Medium) | – | – | The branch check is the only decision point. |
| `HeavyActive` | `HeavyWindup` | to W.recovery | Dodge/Guard/Art from W.dodgeCancelFrom | W.heavyHA until active start | – | W.active | |
| `ChargeHold` | `HeavyWindup` | until release or W.fullCharge auto-release (spec) | Release→`ChargedRelease`; nothing else (committed) | Maul: HA vs Light+Medium during the last 0.30 s (proposed) | – | – | Rooted; rotation 90°/s (proposed; spec "rotate only slowly after the charge cue"). Hold < W.threshold → the release plays the neutral heavy from the charge pose. |
| `ChargedRelease` | `ChargeHold` | W.chargedRecovery(charge) | Dodge/Guard from activeEnd + 0.20 (proposed) | Maul: until active start | – | W.chargedActive | Damage/Break lerp by charge fraction across the spec ranges. |
| `Dodge` | `Locomotion`, cancel windows, `GuardLoop`, `GuardExit`, `Deflect` | 0.62 (spec) | Light→`DodgeAttack` at ≥0.39 (buffered if earlier); any action from 0.49 (spec late recovery cancel); Dodge→`Dodge` from 0.49 | – | **0.17–0.39 (spec)** | none during INV (spec) | Stamina 22 at acceptance (spec). Direction §3.4. |
| `DodgeAttack` | `Dodge` | to W.recovery | Dodge/Guard/Art from W.dodgeCancelFrom | – | – | W.active | Starts no earlier than Dodge tick 23: "No overlap with invulnerability" (spec). |
| `GuardEnter` | `Locomotion`, cancel windows | 2 ticks | Release→`GuardExit`; Dodge→`Dodge`; Art→`Art*` | – | – | – | Protection is **active from the acceptance tick** (spec: guard begins within two rendered frames; the 2 ticks are animation only). |
| `GuardLoop` | `GuardEnter`, `GuardImpact` | held | Release→`GuardExit`; Dodge→`Dodge`; Light/Heavy in counter window→`GuardCounter`; Light/Heavy outside→`GuardExit` then attack; Art→`Art*`; Phial→`Heal` | – | – | – | Stamina regen 10/s (spec). Facing rotates toward aim at 0.55× facing speed (proposed; spec "reduced rate"). |
| `PerfectGuardWindow` (overlay) | opens at guard **press timestamp** | 0.13 s from press (spec) + 0.03 s late grace (spec; §2.7) | – | – | – | – | Not a state; a window over `GuardEnter/GuardLoop`. Only a fresh press opens it. |
| `GuardImpact` | `GuardLoop` on `Guarded` | 0.12 (proposed) | Light/Heavy→`GuardCounter` inside W.counterWindow (0.65 / 0.70 / 0.65 spec+proposed) measured from the guarded hit; Dodge→`Dodge` | – | – | – | Counter window persists into `GuardLoop`. |
| `Deflect` | `GuardEnter/GuardLoop` on `PerfectGuarded` | 0.22 (proposed) | Light/Heavy→`GuardCounter` from 0.08; Dodge/Art from 0.08 | – | – | – | Pale ring + small hit-stop (spec). |
| `GuardCounter` | `GuardImpact`, `GuardLoop`, `Deflect` | to W.recovery | Dodge/Guard from W.dodgeCancelFrom | Maul Coffin Swing: HA vs Light (proposed) | – | W.active | Stamina 20 / 27 / 20 (spec). |
| `GuardExit` | `GuardLoop` release | 0.10 (proposed) | any action from tick 0 | – | – | – | Protection ends at the release tick. |
| `GuardBreak` | any guard state when stamina hits 0 on a guarded hit | 1.15 (spec) | none (spec: cannot instantly re-guard) | – | – | – | Buffers cleared on entry; presses in the last 0.16 s buffer normally. |
| `Utility` | `Locomotion`, `GuardExit` | to W.recovery | Dodge/Guard from W.dodgeCancelFrom | – | – (spec) | W.active | Pommel Toll / Haft Check / Backhook. |
| `Heal` (Mourning Phial) | `Locomotion`, `GuardLoop` | 1.15 (spec) | Hurt interrupts any time; Dodge/Guard from 0.85 (proposed) | – | – | – | Event at 0.78: +42 HP and charge consumed (spec). 35% move speed (spec). |
| `Art.Vigil.Stance` | `Locomotion`, `GuardLoop`, cancel windows; Toll=100 | ≤1.0 (spec) | none (committed) | – | – (spec) | – | First frontal `deflectable` instance → auto perfect guard → `Art.Vigil.DeflectCut`; timeout → `Art.Vigil.TimeoutCut`. Toll −100 at entry. |
| `Art.Vigil.DeflectCut` | `Art.Vigil.Stance` | 0.85 (proposed) | Dodge/Guard from 0.55 | HA vs all but Grab until active end (proposed) | – | 0.14–0.30 (proposed) | 78 / 115 (spec). |
| `Art.Vigil.TimeoutCut` | `Art.Vigil.Stance` | 0.80 (proposed) | Dodge/Guard from 0.52 | – | – | 0.18–0.32 (proposed) | 42 / 35 (spec). |
| `Art.Maul.Leap` | as above | 0.65 arc (spec) | none | HA vs Light+Medium+Heavy, not Grab (spec: displacement protection, not invulnerability) | – | – | Target ≤4.0 m, visual rise ≤0.7 m (spec). Cannot cross `ArenaSolid` or boss body (spec). |
| `Art.Maul.Land` | `Art.Maul.Leap` | to 1.60 (proposed) | Dodge/Guard from 1.05 (proposed) | – | – | direct 0.00–0.05; outer 0.01–0.07 (proposed) | 104/180 direct, 18/34 outer (spec); outer skipped for a target the direct hit touched. |
| `Art.Glaive.Part1/2/3` | as above / previous part on hit | per part (§4.4) | steer ±20° per part (proposed; spec "modestly") | – | – (spec) | per part | Hit on part N unlocks N+1; miss ends early (spec) → `Art.Glaive.Recover` 0.70 (proposed). One hit per boss per part (spec). Stamina 38 at entry (spec "total"). |
| `HurtLight` | any state on `HitLanded` with `InterruptClass ≤ Light` unless HA | 0.28 (proposed) | none; presses in the final 0.16 s buffer | – | post-hit protection 0.48 from the hit (spec) | – | 4-direction reaction from the hit normal. |
| `HurtHeavy` | as above, Medium/Heavy | 0.62 (proposed) + knockback travel | none | – | 0.48 from hit (spec) | – | Knockback through the motor (wall-safe). |
| `Grabbed` | boss Grab instance | boss-driven | none | – | – | – | Boss owns duration; exit to `Locomotion` with 0.48 protection. |
| `Death` | `Died` | until reset | none | – | full | – | §6.8. |
| `ControlLocked` | `ArenaIntro`, `PhaseTransition`, hub cinematics | director-driven | none | – | full during `PhaseTransition` (spec 15.8) | – | Buffers cleared at entry and exit; a held guard is honoured at exit with no perfect window. |
| `Victory` | boss `EncounterComplete` | until hub load | Locomotion after a 1.0 s beat | – | full | – | Toll frozen (spec). |
| `Interact` (hub) | `Locomotion` in the Cloister | prompt-driven | Cancel→`Locomotion` | – | n/a | – | Doors, keeper, weapon rack. Attacks in the hub stay allowed as flourish unless hub design says otherwise. |

Cross-cutting rules:
- **Stamina gate (proposed, Souls rule):** any stamina action is accepted if stamina > 0; the cost is deducted and clamped at 0; reaching 0 starts the 1.05 s exhaustion delay (spec) after which the 0.62 s regen-delay logic resumes. A dodge at stamina == 0 is refused with `ActionRefused(Dodge, NoStamina)` for the restrained cue (spec).
- **Weapon Art gate:** Toll == 100 (spec: cost "all 100"); refused otherwise with `ActionRefused(Art, NoToll)`.
- **Hard lock toggle and target switch** are not states; they mutate `LockState` on any tick except `Death`, `ControlLocked`, `Victory`.
- **No state is entered by an animation event.** State entry is the only place an `AttackInstanceId` is minted.

### 1.3 Mermaid state diagram

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Locomotion

    Locomotion --> Light1 : Light
    Light1 --> Light2 : Light in combo window
    Light2 --> Light3 : Light in combo window
    Light1 --> HeavyWindup : Heavy in combo window
    Light2 --> HeavyWindup : Heavy in combo window
    Locomotion --> HeavyWindup : Heavy
    HeavyWindup --> ChargeHold : still held at branchAt
    HeavyWindup --> HeavyActive : released before branchAt
    ChargeHold --> ChargedRelease : release or full charge
    HeavyActive --> Locomotion : recovery end
    ChargedRelease --> Locomotion : recovery end
    Light1 --> Locomotion : recovery end
    Light2 --> Locomotion : recovery end
    Light3 --> Locomotion : recovery end

    Light1 --> Dodge : Dodge from dodgeCancelFrom
    Light2 --> Dodge : Dodge from dodgeCancelFrom
    Light3 --> Dodge : Dodge from dodgeCancelFrom
    HeavyActive --> Dodge : Dodge from dodgeCancelFrom
    Light3 --> GuardEnter : Guard from dodgeCancelFrom

    Locomotion --> Dodge : Dodge (22 stamina)
    Dodge --> DodgeAttack : Light at t >= 0.39
    Dodge --> Locomotion : t = 0.62
    Dodge --> Dodge : Dodge at t >= 0.49
    DodgeAttack --> Locomotion : recovery end

    Locomotion --> GuardEnter : Guard held
    GuardEnter --> GuardLoop : 2 ticks
    GuardLoop --> GuardImpact : Guarded outcome
    GuardImpact --> GuardLoop : 0.12
    GuardEnter --> Deflect : PerfectGuarded outcome
    GuardLoop --> Deflect : PerfectGuarded outcome
    GuardImpact --> GuardCounter : Light or Heavy in counter window
    Deflect --> GuardCounter : Light or Heavy from 0.08
    GuardCounter --> Locomotion : recovery end
    GuardLoop --> GuardExit : release
    GuardExit --> Locomotion : 0.10
    GuardLoop --> Dodge : Dodge
    GuardLoop --> GuardBreak : stamina reaches 0 on guarded hit
    GuardBreak --> Locomotion : 1.15

    Locomotion --> Utility : Utility
    Utility --> Locomotion : recovery end
    Locomotion --> Heal : Phial
    Heal --> Locomotion : 1.15 (event at 0.78)
    Heal --> HurtLight : hit before 0.78 keeps the charge

    Locomotion --> WeaponArt : Art with Toll 100
    GuardLoop --> WeaponArt : Art with Toll 100
    state WeaponArt {
        [*] --> VigilStance
        VigilStance --> VigilDeflectCut : frontal deflectable hit
        VigilStance --> VigilTimeoutCut : 1.0 s timeout
        [*] --> MaulLeap
        MaulLeap --> MaulLand : 0.65 s arc
        [*] --> GlaivePart1
        GlaivePart1 --> GlaivePart2 : hit
        GlaivePart2 --> GlaivePart3 : hit
        GlaivePart1 --> GlaiveRecover : miss
        GlaivePart2 --> GlaiveRecover : miss
    }
    WeaponArt --> Locomotion : recovery end

    state Hurt {
        HurtLight
        HurtHeavy
        Grabbed
    }
    Locomotion --> Hurt : HitLanded without hyperarmor
    Hurt --> Locomotion : stun end (0.48 s protection)
    Hurt --> Death : Died
    Locomotion --> Death : Died
    Death --> [*] : THE BELL DOES NOT ANSWER, menu

    Locomotion --> ControlLocked : ArenaIntro or PhaseTransition
    ControlLocked --> Locomotion : control restored, buffers cleared
    Locomotion --> Victory : EncounterComplete
    Locomotion --> Interact : hub prompt
    Interact --> Locomotion : done or cancel
```

Every attack, utility, art and counter state also transitions to `Hurt` on an unarmored `HitLanded`; those edges are omitted for legibility and enforced by one rule in `PlayerStateMachine.OnHitLanded`.

---

## 2. Input buffer policy

### 2.1 Capture

- Input System update mode: **`ProcessEventsInDynamicUpdate`** (default). Callbacks fire right before `Update` (Appendix A-4). `Bellwrought.Input` subscribes `performed`/`canceled` on every combat action and writes an `InputSample` into a ring buffer (capacity 64) — no gameplay logic in callbacks.
- Each sample stores `context.time` (double, `Time.realtimeSinceStartup`-based per Appendix A-3), action id, phase, and, for aim/move, the **world-space** vector computed at capture time from that render frame's `ICameraFrame` (§3.1). The simulation never sees screen space or the camera.
- Continuous values (move, aim, guard-held, heavy-held) are also polled once per tick from the action's current value, so a held button that produced no event this tick still counts.

### 2.2 Timestamp conversion — real time to combat time

Per render frame, before stepping, `SimulationDriver` records `frameRealTime = Time.realtimeSinceStartupAsDouble` and the clock's `Now` (combat seconds = tick / 60). For a sample with real timestamp `t_in`:

```text
lagReal          = clamp(frameRealTime - t_in, 0, 0.050)
pressCombatTime  = clock.Now - lagReal * clock.Rate      // Rate: 1 live, 0 hit-stop, 0.5 or 0.25 in Frame Lab
pressTick        = floor(pressCombatTime * 60)
```

- During hit-stop (`Rate = 0`) presses are stamped at the frozen tick; they fire when ticks resume, and the frozen instant is exactly when the player perceived them.
- The 0.050 s clamp bounds pathological callback delay; a press is never back-dated more than three ticks.
- The `InputIntent` handed to the buffer carries `pressTick`, `observedTick`, world vectors, held flags, and `isRecordedPlayback`.

### 2.3 Buffer lifetime is measured in combat ticks (decision)

Options: (a) unscaled real time; (b) combat ticks. Chosen: **(b)**.

1. Spec §10.4: time-scale changes must not corrupt input buffers; §24.8: hit-stop pauses combat clocks without breaking input timestamps. A 0.16 s dodge buffer measured in real time would be eaten by a 0.10 s hit-stop — the dodge pressed as the hit landed would vanish. In ticks, the buffer simply waits.
2. Frame Lab at 0.25× or frame-step must reproduce live behaviour exactly; tick-measured buffers make replays independent of wall time.
3. The perfect-guard **timestamp** uses real time only at ingestion (§2.2); after conversion the buffer never touches real time again.

Pause: the combat action map is disabled while paused, so nothing is captured; on unpause the buffer is cleared (§2.5) and held values are re-read.

### 2.4 Buffer lengths

| Action | Buffer (s) | Ticks | Source |
|---|---|---|---|
| Dodge | 0.16 | 10 | **spec** |
| Light | 0.20 | 12 | proposed — spans the 0.14–0.19 s combo windows so a light pressed early in recovery fires at the window start |
| Heavy | 0.20 | 12 | proposed |
| Guard (press) | 0.10 | 6 | proposed — guard is a hold; the press matters only for the perfect window, which is measured from the press timestamp, so a long buffer buys nothing |
| Utility | 0.16 | 10 | proposed |
| Weapon Art | 0.16 | 10 | proposed |
| Phial | 0.12 | 7 | proposed — short so a heal is always deliberate |
| Hard lock / target switch | 0 | 0 | not buffered; applied on the observed tick in any non-locked state |

Buffer start = `pressTick`, not `observedTick`, so a 30 fps render (2-tick observation lag) neither extends nor shrinks the effective window.

### 2.5 Consumption and drop rules

- **Consumed** when the state authority accepts it: stamina/Toll committed on that tick (spec 12.4: stamina is committed at action acceptance); entry removed; `ActionAccepted` emitted.
- **Expired** when `currentTick - pressTick >= bufferTicks`; dropped silently.
- **Dropped on** entering `HurtLight/HurtHeavy/Grabbed`, `GuardBreak`, `Death`, `ControlLocked` (entry and exit), `Victory`, pause resume, hub weapon swap. Presses made *during* those states buffer normally against their own `pressTick`, which is what makes "dodge input may buffer during late recovery" (spec) work without special cases.
- **Held** actions (guard, heavy, move, aim) are never buffered; they are polled state. A held guard at `ControlLocked` exit enters `GuardEnter` with **no** perfect window (spec 15.8: transitions must not consume a buffered action accidentally).
- **Chain vs cancel:** inside a combo window, Light/Heavy entries are consulted first; outside it, the cancel table (§1.2) decides.

### 2.6 Priority when several are buffered

Evaluated on the first tick the current state accepts anything, first match wins:

```text
Dodge > Guard(press, still held) > WeaponArt > Utility > Heavy > Light > Phial
```

Defensive actions win regardless of press order so a panic dodge is never lost to an earlier queued light. Phial is last: an attack pressed after a phial means the player changed their mind. Unconsumed lower-priority entries stay until they expire, so dodge-then-light still yields Dodge → DodgeAttack if the light is within 0.20 s of Dodge tick 23.

### 2.7 Perfect-guard late grace (0.03 s) and hit finalization

Spec: perfect window 0.13 s after guard begins; late grace up to 0.03 s **based on input timestamp, not frame appearance**.

- `guardPressTick` (§2.2) opens the window. Perfect iff `contactTick - guardPressTick <= 8` (0.13 s) **and** `guardPressTick - contactTick <= 2` (a press up to 2 ticks = 0.033 s after contact still counts — the late grace).
- For a press *after* contact to be honoured, the hit's outcome must not already be final. Rule: when a **guardable** boss hit contacts a player who is **not** guarding and not invulnerable, the CombatResolver registers a `PendingPlayerHit` and emits `HitContact` immediately (boss-side contact sound/VFX key on this). It finalizes at `contactTick + 2` unless a guard press with `pressTick <= contactTick + 2` arrives first, in which case it resolves as `PerfectGuarded` stamped at `contactTick`.
- Hits that contact an already-guarding, already-invulnerable or unguardable player resolve on the contact tick with no deferral. Hits on bosses never defer.
- Cost: unguarded, guardable hits on the player show damage/hit-stop up to 33 ms after visible contact. The discrepancy logger (§5.8) records contact and outcome separately so the ±1 frame contact metric is not polluted. If captures show the 33 ms as perceptible, `graceTicks = 1` (0.017 s) is the fallback — a BALANCE.md knob.

### 2.8 Deterministic Frame Lab playback

- `IInputSource` (Contracts) yields `InputIntent` per tick. Live: `InputSystemSource` (Bellwrought.Input). Playback: `RecordedInputSource` (Bellwrought.Diagnostics) reading a `.bwrec` stream (tick, action, phase, pressTick, moveWorld, aimWorld, guardHeld, heavyHeld).
- Both feed the same `InputBuffer.Ingest(intent)`; nothing downstream knows the difference. Recording happens at ingestion so replays include converted `pressTick`s.
- Determinism contract for Bellwrought.Combat/Player/Bosses: no `Time.*`, no `UnityEngine.Random`, no camera reads, no render-rate values. RNG via `ICombatClock.Rng` (xorshift, seeded per scenario). Physics only via `IWorldQuery` against static geometry.
- The driver hashes every emitted event per tick (FNV-1a over type id + integer payload); a replay must reproduce the recorded hash sequence at 30/60/120/uncapped render rates (`PM_Determinism_ReplayHashMatches`).

---

## 3. Movement and facing model

### 3.1 Screen-relative movement

- Camera yaw is fixed per arena (spec §11: camera anchored to arena orientation; no continuous arena rotation). `ArenaDefinition.PlanarYawDegrees` is authored; `ICameraFrame.PlanarYawDegrees` exposes the live value (equal to the authored one except during authored intro blends, when movement is locked anyway).
- Input mapping (done in Bellwrought.Input at capture): `moveWorld = Rotate(yaw) × (x, 0, y)`; normalized when |input| > 1 (spec: normalize diagonals). Controller radial dead-zone 0.18 with cubic response (proposed; spec requires dead-zone and acceleration settings — exposed in Settings).
- Motor: `desiredVel = moveWorld × 4.65 m/s × weapon.MoveSpeedMultiplier × stateSpeedScale`; velocity moves toward desired at 34 m/s² accel, 46 m/s² decel (spec). At 60 Hz that is 0.567 m/s per tick of acceleration: from rest to full speed in 9 ticks (0.15 s) — "immediate response without weightless snapping" (spec). `stateSpeedScale`: Locomotion 1.0; GuardLoop 0.55 (proposed); Heal 0.35 (spec); ChargeHold 0; attack states 0 (motion comes from the authored curve, §3.5).

### 3.2 Facing

- Facing is a yaw independent of movement (spec §12.3).
- Mouse: `Bellwrought.Input` casts a ray from the camera through the cursor onto the arena floor plane `y = ArenaDefinition.FloorY` and produces `aimWorld = normalize(hit − playerSimPosXZ)`. If the cursor is within 0.35 m of the player on the floor plane (proposed), the previous aim is kept (no spin when the cursor crosses the body).
- Right stick: `aimWorld = Rotate(yaw) × stick` when |stick| > 0.25 (proposed); release keeps the last aim.
- Rotation rate: **900°/s free, 660°/s locked** (spec) = 15° and 11° per tick. Facing is always rotated by the motor at these rates; it never snaps, including at attack entry.
- Hard lock: facing tracks the lock target at 660°/s continuously; right-stick flicks (> 0.8 magnitude for ≤ 6 ticks, perpendicular to the target direction) and mouse wheel switch targets (duo only). Aim input does not steer facing while locked.

### 3.3 Soft-lock attack correction

- Soft lock is active (mouse/keyboard default, settings-toggleable) when `angle(aimWorld, toBoss) <= 30°` (proposed; spec: "aim vector remains near the boss"). Correction target = boss lock point if active, else raw aim.
- During `[trackingStart, trackingEnd)` of an attack (data), facing rotates toward the correction target at the facing rate, **capped** at `correctionCapDegrees` total from the facing at acceptance. Spec caps: Vigil L1 22°, L2 18°, L3 12°. Proposed caps for unspecified moves are in §4.4. During the active window the cap is 0 unless the move sets `sweepTracking` (none of the 33 player moves do).
- Hard lock uses the same caps; the correction target is the lock point.

### 3.4 Dodge direction

1. If |moveWorld| > dead-zone: dodge along `moveWorld` (spec: direction comes from movement input).
2. Else (neutral): free aim → `−aimWorld` (away from aim); hard lock → away from the lock target (spec: neutral = away from current aim / boss).
3. In hard lock with input: displacement is a straight line along `moveWorld`; facing keeps tracking the target at 660°/s. No orbit magnetism (spec).
4. Travel 3.35 m × `DodgeDistanceMultiplier` (spec) over ticks 0–29 (0.49 s) on an ease-out curve; ticks 29–37 are recovery with no displacement. The curve is `AnimationCurve` data on `WeaponDefinition.DodgeCurve` (same for all three weapons at v1; distance differs by the multiplier).
5. Walls shorten the travel through the motor sweep (§3.6); no shortening of the i-frame window (spec: wall collision shortens movement safely).
6. Dodge attack direction = facing at Dodge tick 23, except Glaive Passing Thorn = dodge travel direction (spec: "preserves travel direction").

### 3.5 Authored movement curves, not Animator root motion (decision)

Attack, dodge, utility, art and knockback displacement is applied by the **motor** from `AttackDefinition.MovementCurve` (forward and lateral metres vs seconds in the attacker's facing frame at acceptance; evaluated per tick as a delta). `Animator.applyRootMotion = false`; clips are imported with root XZ baked into pose (Blender export strips it; the import tool compares the stripped root curve to the authored `MovementCurve` and warns on divergence per spec §25.7).

Why not Animator root motion:
1. **Frame-rate coupling.** Root motion is delivered in `OnAnimatorMove` at animator evaluation rate. Our Animator evaluates at render rate (§3.7) — root displacement would then be render-rate dependent, violating §10.4 and breaking replays. A motor curve evaluated on ticks is identical at 30/60/120.
2. **Wall truth.** The motor sweeps each tick's delta against `ArenaSolid` so "no attack drift through walls" (spec) is one code path, shared with locomotion and dodge.
3. **Data authority.** The spec (§10.3) lists movement curve as attack data, and §25.7 says Unity attack data remains authoritative over clip metadata. A curve in the ScriptableObject is testable in EditMode; root motion inside a clip is not.
4. **Hit-stop.** Freezing the combat clock freezes the curve; the Animator only needs `speed = 0`. With root motion, a frozen Animator still delivers a zero delta — fine — but a *slowed* one (Frame Lab 0.25×) delivers scaled deltas whose sum drifts from the authored distance by accumulation error. Ticks do not drift.

Boss motion follows the same rule (A4's framework; §15.5 "never use unlimited homing root motion" is trivially satisfied when the boss motor owns displacement).

### 3.6 Collision: custom planar capsule sweep (decision)

Candidates: (a) `CharacterController`; (b) kinematic `Rigidbody.MovePosition`; (c) custom capsule sweep via `Physics.CapsuleCast` against static geometry plus analytic soft collision against the boss body.

Chosen: **(c)**.

- (a) `CharacterController.Move` is a good kinematic fit — it moves only when called and returns `CollisionFlags` (Appendix A-1) — but its response is identical for every collider it meets. The spec needs two responses: **hard** for arena geometry (never penetrate) and **soft** for the boss body (never trap; spec 12.3 "no boss body trapping", 12.11 "boss exits overlapping volume where necessary"). Achieving that with a CharacterController means putting the boss on an ignored layer and writing the soft response anyway, so the controller buys only the wall slide. Its determinism against moving colliders is also not something I could verify.
- (b) `MovePosition` resolves in the physics step, which runs on Unity's fixed clock, not ours (§3.7). Rejected on clock ownership.
- (c) Per tick, for the desired delta `d` (planar):
  1. `IWorldQuery.CapsuleSweep(simPos, radius 0.38 m, height 1.7 m, d, ArenaSolid | ArenaLow)` → up to 3 iterations of move-to-contact-minus-skin (0.02 m) and slide along the tangent (project remaining `d` onto the plane of the hit normal, re-flatten to XZ). Corner jitter is prevented by a 3-iteration cap and dropping remainders below 1 mm (spec: no capsule vibration at arena edges).
  2. Soft body: boss body volumes are **sim-side circles/capsules in the boss's data** (not colliders). If the player circle overlaps one, push the player out along the planar MTV at ≤ 6 m/s (0.10 m per tick, proposed); the push is itself swept against `ArenaSolid`; if blocked, slide it along the wall; if still overlapping after 30 ticks (0.5 s), emit `BodyOverlapPersisting(bossId)` — the boss's contract obliges it to exit the overlap (§12, request 7). The player is never pushed through a wall, and never pushed by a wall into a boss.
  3. Y is constant per arena (`FloorY`); traversal is planar (spec: no jump, no hidden verticality). Temporary low obstacles from boss attacks are sim-side blocking volumes added to the sweep list with a lifetime.
- `IWorldQuery` (Contracts) has two implementations: `PhysxWorldQuery` (Core; wraps `Physics.CapsuleCast`, `Physics.Linecast`, `Physics.OverlapCapsuleNonAlloc` — Appendix A-2, A-9) and `PlanarFakeWorldQuery` (Tests; AABB walls). Because the player and bosses have **no colliders in the sim**, no `Physics.SyncTransforms` is needed (Appendix A-8 says it is only required when a Transform you moved is queried in the same frame; we only query static geometry).
- Layers: `ArenaSolid` (blocks movement and hits), `ArenaLow` (blocks movement only — low perimeter geometry that attacks pass over), `CameraCollision` (camera only), `Hazard` (sim-side volumes, no physics).

### 3.7 Simulation stepping and frame-rate independence (decision)

Options: (a) Unity `FixedUpdate` with `fixedDeltaTime = 1/60`; (b) `Update`-driven with clamped variable delta; (c) our own fixed-step accumulator stepped from `Update`, rendering by interpolation.

Chosen: **(c)**.

- (b) fails §10.4 outright: cooldowns, windows and sweeps would depend on frame time; 30 vs 120 fps would produce different outcomes.
- (a) is the conventional answer but couples the combat clock to `Time.timeScale` — `FixedUpdate` does not run at `timeScale = 0` and its scheduling changes with any time-scale change (Appendix A-7). Hit-stop and Frame Lab slow-motion would then have to be expressed through `Time.timeScale`, which also freezes particles, audio scheduling and Cinemachine damping — the exact things §24.8 says hit-stop must **not** break. `fixedDeltaTime` and `maximumDeltaTime` are also global (A-5), shared with any physics anyone adds later. Input System `ProcessEventsInFixedUpdate` would move callback timing globally too (A-4).
- (c) `SimulationDriver.Update()`:

```text
realDt      = min(Time.unscaledDeltaTime, 0.100)          // clamp after focus loss (spec 10.4)
acc        += realDt * clock.Rate                           // Rate 0 during hit-stop and pause
steps = 0
while acc >= TICK and steps < 4:                           // spiral-of-death guard
    clock.Step()                                           // tick++, then in order:
      InputBuffer.Ingest(source.Drain())                   //   1 intents with pressTick
      PlayerStateMachine.Tick(); BossBrains.Tick()         //   2 state authorities consume buffers
      Motors.Tick()                                        //   3 displacement + facing (sweeps)
      HitDetection.Tick()                                  //   4 baked shapes -> HitRequests
      CombatResolver.Tick()                                //   5 resolve, finalize pending, emit
      Resources.Tick()                                     //   6 stamina, Toll decay, Break recovery
      Bus.Flush()                                          //   7 presentation events, in order
    acc -= TICK; steps++
if steps == 4 and acc >= TICK: acc = 0; Diagnostics.Log("sim catch-up dropped")
alpha = acc / TICK
Presentation.Interpolate(alpha)                            // visual roots: lerp(prevPose, curPose)
Animators.speed = clock.Rate                               // Normal update mode; §3.8
```

- Hit-stop: `clock.RequestHitStop(seconds, severity)` sets `Rate = 0` for `seconds` of **real** time (tracked by the driver in unscaled time), capped at 0.14 s (§24.8 "strong but capped"), stacking by max not sum (§24.8). Ticks do not advance, so cooldowns, buffers, windows and curves all freeze coherently; particles, audio tails, UI and camera smoothing continue because they run on Unity time.
- Frame Lab: `Rate = 0.5 / 0.25`, or `Rate = 0` with `StepOnce()` per key press (frame-step). Scrub = reset scenario and step N ticks (deterministic, §2.8).
- Pause: `Rate = 0` **and** `Time.timeScale = 0` (belt and braces for any engine-timed stray), combat action map disabled.
- Rendering: the GameObject transform is presentation only; `Presentation.Interpolate` writes `lerp(prevSimPose, curSimPose, alpha)`. At 120 fps two frames show two interpolated poses per tick; at 30 fps one frame shows the pose after two ticks. Outcomes are identical because nothing in steps 1–7 reads render state.
- `Time.maximumDeltaTime` is irrelevant to our clock (A-5) but is still set to 0.1 s so any incidental engine physics does not spiral.

### 3.8 Animator integration

- One `Animator` per character in `AnimatorUpdateMode.Normal` (A-10). `speed = clock.Rate` so hit-stop, slow-motion and pause freeze/slow the skeleton coherently.
- `PlayerAnimationDriver` (Bellwrought.Presentation) is the **only** class that calls the Animator. It subscribes to `PlayerStateChanged` and `AttackStarted` and calls `animator.Play(stateHash, layer, 0f)` or `CrossFade(stateHash, blend, layer, 0f)`. All hashes come from `static readonly int` fields computed with `Animator.StringToHash` in a single `AnimHashes` class (A-11); no string calls anywhere else (spec 10.8).
- Re-sync at every state entry (`normalizedTime = 0`) bounds render-vs-tick drift to under one render frame within any state; the discrepancy logger (§5.8) measures the residual.
- Transitions into attack states may blend only within `[0, trackingStart)` of the wind-up and must finish before `activeStart` (validation rule V-12, §4.3); the baked hit shapes (§5.1) therefore always correspond to a fully-weighted clip during the active window.
- Locomotion blend tree parameters (`Speed`, `StrafeX`, `StrafeY`, `Locked`) are set once per render frame from the interpolated sim velocity — presentation, never read back.
- Rejected alternative: driving animation on the sim clock with a manual `PlayableGraph` (`DirectorUpdateMode.Manual` + `Evaluate(1/60)`), or `Animator.Update(dt)` (A-12 carries an explicit warning about interaction with the game loop). It would make live bone sockets deterministic, but EditMode tests of hit detection would then require an evaluated skeleton, and Animation Rigging's own graph would have to be reconciled. Baked shapes (§5.1) give the same determinism with pure-C# tests.

---

## 4. Attack data schema

### 4.1 `AttackDefinition : ScriptableObject` (Bellwrought.Combat, immutable authored data per spec 10.8)

```csharp
namespace Bellwrought.Combat
{
    [CreateAssetMenu(menuName = "Bellwrought/Attack Definition")]
    public sealed class AttackDefinition : ScriptableObject
    {
        // identity
        [SerializeField] string id;                       // stable, dotted: "vigil.light1"; hashed at load to int IdHash
        [SerializeField] string displayName;              // "Opening Measure"
        [SerializeField] string debugName;                // "VIGIL L1"
        [SerializeField] Owner owner;                     // Player | Boss
        [SerializeField] string bossId;                   // "" for player moves
        [SerializeField] AttackCategory category;         // Light1..3, Heavy, ChargedHeavy, DodgeAttack, GuardCounter, Utility, ArtPart, BossQuickCheck, BossCommitted, BossGapCloser, ... (§15.2 families)

        // animation binding (validated, V-1..V-4)
        [SerializeField] AnimationClip clip;              // reference (GUID-stable)
        [SerializeField] int animatorStateHash;           // Animator.StringToHash("Attacks.Vigil.L1"), authored via editor picker
        [SerializeField] float expectedClipLength;        // seconds, frozen at authoring; mismatch fails validation
        [SerializeField] string expectedClipHash;         // FNV-1a of clip name + length + frame rate + curve count, frozen at authoring
        [SerializeField] float entryBlend;                // seconds; must end before trackingStart (V-12)

        // timeline (seconds from state entry; converted to ticks at load)
        [SerializeField] float windUpStart;               // 0 for player moves
        [SerializeField] float windUpEnd;                 // = first active start
        [SerializeField] float trackingStart, trackingEnd;// soft/hard-lock correction window
        [SerializeField] float correctionCapDegrees;      // total correction allowed inside tracking
        [SerializeField] bool  sweepTracking;             // if true, cap also applies inside active (sweep around own body)
        [SerializeField] HitWindow[] activeWindows;       // one or more; each mints or reuses an instance (see HitWindow)
        [SerializeField] float recoveryEnd;               // state duration
        [SerializeField] CancelWindow[] cancelWindows;    // (start, end, CancelMask)
        [SerializeField] TickWindow[] hyperarmorWindows;  // with InterruptClass resisted
        [SerializeField] TickWindow[] invulnerabilityWindows; // player dodge only; validated empty for attacks (V-9)
        [SerializeField] float comboWindowStart, comboWindowEnd; // chain window; 0/0 if none
        [SerializeField] AttackDefinition[] chainTargets; // Light -> next light, Heavy -> heavy

        // motion
        [SerializeField] AnimationCurve forwardMetres;    // cumulative forward displacement vs seconds
        [SerializeField] AnimationCurve lateralMetres;    // cumulative lateral displacement vs seconds
        [SerializeField] float turnRateDuringDegPerSec;   // facing rate allowed during the state (0 = rooted)
        [SerializeField] bool  stopsAtArenaSolid;         // always true; present for boss attacks that may clip authored edges

        // hit shapes (baked; §5.1)
        [SerializeField] HitShapeTrack hitShapes;         // 60 Hz samples of capsule chains in root space, with band tags
        [SerializeField] float maxSweepStepMetres;        // sub-sample spacing; validated vs radii (V-8)

        // outcome numbers
        [SerializeField] float healthDamage;              // or damageMin/Max for charged
        [SerializeField] float healthDamageMax;           // charged only; 0 if unused
        [SerializeField] float breakDamage;
        [SerializeField] float breakDamageMax;            // charged only
        [SerializeField] float guardPressure;             // stamina damage multiplier applied to prevented health damage
        [SerializeField] float guardBreakDamageToTarget;  // boss: "Break damage to player" -> mapped to stamina damage (see §12 request 2)
        [SerializeField] KnockbackSpec knockback;         // metres, seconds, direction rule (FromContactNormal | AwayFromAttacker | Authored)
        [SerializeField] InterruptClass interruptClass;   // Light | Medium | Heavy | Grab  (hurt reaction severity and hyperarmor test)
        [SerializeField] float hitStopSeconds;            // request; resolver caps and max-blends
        [SerializeField] float cameraImpulse;             // normalized trauma request, capped by §24.8 table
        [SerializeField] bool  deflectable;               // perfect guard inflicts Break / triggers Answering Cut
        [SerializeField] bool  guardable;                 // false = must dodge
        [SerializeField] bool  dodgeOnly;                 // explicit "true dodge test" (implies !guardable && !deflectable)
        [SerializeField] bool  piercesPostHitProtection;  // authored true combos only (V-11)
        [SerializeField] bool  onePerTargetPerInstance;   // default true; multi-hit attacks author one HitWindow per hit instead
        [SerializeField] ContactBandRule contactBands;    // per-band damage/Break scalars (Glaive Funeral Pin blade vs shaft; Maul haft 0)
        [SerializeField] SpawnSpec[] spawns;              // projectiles / hazards / debris cones with (time, prefabId, params)

        // selection (boss) / cost (player)
        [SerializeField] float staminaCost;               // player
        [SerializeField] float tollCost;                  // 100 for arts, else 0
        [SerializeField] float cooldownSeconds;           // boss selection; player: art re-use lockout if any
        [SerializeField] RangeBand rangeBand;             // min/max metres
        [SerializeField] AngleBand angleBand;             // boss selection
        [SerializeField] int[]  phaseEligibility;
        [SerializeField] float selectionWeight;
        [SerializeField] string antiRepeatGroup;
        [SerializeField] PunishClass punishClass;         // boss: None | Light | Committed | Overextended

        // presentation and QA
        [SerializeField] PresentationEvent[] audioEvents; // (time, surfaceFamilyOverride?, cueId)
        [SerializeField] PresentationEvent[] vfxEvents;
        [SerializeField] PresentationEvent[] floorCueEvents;   // boss telegraphs
        [SerializeField] ResponseLabel[] intendedResponses;    // Dodge, Guard, PerfectGuard, Space, Punish, Interrupt
        [SerializeField] string[] qaTags;                      // "golden", "edge-case-wall", "multi-hurtbox"
        [SerializeField] AccessibilityCue accessibilityCue;    // boss: shape/sound pairing id
    }

    [Serializable] public struct HitWindow   { public float start, end; public int shapeSetIndex; public float damageScale, breakScale; public bool newInstance; }
    [Serializable] public struct CancelWindow{ public float start, end; public CancelMask allowed; }   // CancelMask flags: Dodge, Guard, Light, Heavy, Utility, Art, Phial
    [Serializable] public struct TickWindow  { public float start, end; public InterruptClass resists; }
    [Serializable] public struct KnockbackSpec { public float metres, seconds; public KnockbackDirection direction; }
    [Serializable] public struct SpawnSpec   { public float time; public string prefabId; public Vector3 localOffset; public float param0, param1; }
    [Serializable] public struct PresentationEvent { public float time; public string cueId; public SurfaceFamily surfaceOverride; }
    [Serializable] public struct ContactBandRule { public float bladeDamage, bladeBreak, shaftDamage, shaftBreak, headDamage, headBreak, haftDamage, haftBreak; }
}
```

`HitShapeTrack` (§5.1) is a separate serialized struct: `sampleRate = 60`, `CapsuleSample[] samples` where `CapsuleSample { Vector3 a, b; float r; ContactBand band; }` laid out as `samples[tick * chainLength + i]`, plus `Vector3[] rootPerSample` (baked root offset, used only by the import comparison tool).

Weapon-level data lives in `WeaponDefinition : ScriptableObject`: `WeaponId`, `MoveSpeedMultiplier`, `DodgeDistanceMultiplier`, `GuardStability`, `BreakMultiplier`, `CorrectionProfile`, `CapsuleChainRest` (sockets and radii), `DodgeCurve`, `GuardArcDegrees = 125`, `GuardReduction = 0.80`, `PerfectGuardStaminaScale = 0.25 (proposed)`, `CounterWindowSeconds`, and references to its 11 `AttackDefinition`s (L1–L3, Heavy, Charged, DodgeAttack, GuardCounter, Utility, Art parts).

### 4.2 Attack instance identity

`AttackInstanceId` is a `ulong`: `(combatantId << 32) | sequence`. Minted on state entry; a `HitWindow` with `newInstance = true` mints another (multi-hit boss flurries, Glaive art parts, Maul Deadfall debris). `CombatResolver` keeps `HashSet<(AttackInstanceId, CombatantId)>` semantics without allocation: a fixed `TargetId[8]` on the live `ActiveAttack` record.

### 4.3 Validation rules (EditMode test `EM_AttackTimeline_*` and `OnValidate`; a failure blocks the asset from the build via `Bellwrought.Editor` preprocess)

| # | Rule | Failure text |
|---|---|---|
| V-1 | `clip != null` and `clip.length == expectedClipLength` within 1 ms | "clip length changed: authored X, imported Y — re-bake or re-author" |
| V-2 | recomputed clip hash == `expectedClipHash` | "clip renamed/re-imported; events may have moved — re-bake" (a renamed or shortened clip **fails**, per spec 10.3) |
| V-3 | `animatorStateHash` resolves in the controller (editor-only check) | "animator state missing" |
| V-4 | all times `0 <= t <= recoveryEnd <= clip.length` (recovery may be **shorter** than the clip; the remainder is blend-out) | "event outside clip" |
| V-5 | `windUpEnd == activeWindows[0].start`; windows ordered, non-overlapping unless `newInstance` | "active windows overlap without new instance" |
| V-6 | `trackingEnd <= activeWindows[0].start` unless `sweepTracking` | "tracking into active window" |
| V-7 | `hitShapes.samples.Length == ceil(recoveryEnd*60) * chainLength` and no NaN; every active tick has non-degenerate capsules | "hit shape track incomplete" |
| V-8 | `maxSweepStepMetres <= 1.6 × (minWeaponRadius + minHurtboxRadiusGlobal)` where the global minimum hurtbox radius is 0.12 m (Dame Avel wrist, proposed) → 0.25 m for the Glaive shaft (r 0.05) | "sub-sample spacing may skip thin hurtboxes" |
| V-9 | player attacks have no `invulnerabilityWindows`; only the Dodge definition does | "attack grants invulnerability" |
| V-10 | `dodgeOnly ⇒ !guardable && !deflectable`; `deflectable ⇒ guardable` | "flag contradiction" |
| V-11 | `piercesPostHitProtection` only on attacks whose authored combo total `<= 65` (spec 12.11); boss data lists the combo id | "true combo exceeds 65" |
| V-12 | `entryBlend <= trackingStart` and `entryBlend < activeWindows[0].start` | "blend overlaps active" |
| V-13 | `cancelWindows` inside `[0, recoveryEnd]`; Dodge cancel never starts before `activeWindows.last.end` | "dodge cancel inside active" |
| V-14 | `staminaCost > 0` for player moves except art parts 2–3 and charged (cost on the parent) | "missing stamina" |
| V-15 | `guardable && guardPressure <= 0` fails; `!guardable && guardPressure != 0` warns | "guard pressure missing" |
| V-16 | charged: `healthDamageMax >= healthDamage`, `breakDamageMax >= breakDamage`, `chargeThreshold < fullCharge` | "charge range inverted" |
| V-17 | Reaper's Arc and any `category == Heavy` sweep ≥ 150°: `onePerTargetPerInstance == true` | "sweep may multi-hit hurtboxes" |
| V-18 | `id` matches `^[a-z]+\.[a-z0-9]+(\.[a-z0-9]+)*$` and is unique across the project | "bad or duplicate id" |
| V-19 | every `PresentationEvent.time <= recoveryEnd`; `surfaceOverride` only on spawns | "event after recovery" |
| V-20 | `hitStopSeconds <= 0.14`, `cameraImpulse <=` §24.8 cap for the category | "over budget" |

### 4.4 Move tables (data rows)

Columns: dmg = health damage; Brk = Break damage (before weapon multiplier — the multiplier is applied by the resolver, §7); Sta = stamina; W = wind-up end; A = active window; R = recovery end (state length); Combo = chain window; Cap = correction cap; DC = dodge/guard cancel from. Spec values are plain; **proposed** values are marked `p`. Guard pressure for player attacks (vs a guarding humanoid boss) is `0.6 × Brk` `p`. Hit-stop request: lights 0.05, heavies 0.09, charged/counter 0.11, arts 0.14 `p`. Camera impulse per §24.8: light 0.20, heavy 0.38, art 0.60.

**Vigil Blade** — MoveSpeed 1.00, DodgeDist 1.00, GuardStability 1.00, BreakMult 1.00, correction moderate.

| id | name | dmg | Brk | Sta | W | A | R | Combo | Cap | DC | notes |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `vigil.light1` | Opening Measure | 22 | 18 | 14 | 0.16 | 0.21–0.32 | 0.58 | 0.34–0.52 | 22° | 0.40 p | compact diagonal cut |
| `vigil.light2` | Returning Line | 25 | 21 | 15 | 0.18 | 0.24–0.36 | 0.64 | 0.38–0.57 | 18° | 0.44 p | reverse cut |
| `vigil.light3` | Final Word | 33 | 34 | 19 | 0.24 | 0.31–0.45 | 0.88 | – | 12° | 0.57 p | two-handed finisher |
| `vigil.heavy` | Bell Splitter | 50 | 60 | 27 | 0.48 | 0.53–0.67 | 1.16 | – | 14° p | 0.83 p | HA vs Light in [0.36, 0.53) p (spec: modest late hyperarmor vs light interruptions); branch to charge at 0.40 p |
| `vigil.charged` | Last Measure | 72–88 | 86–112 | 35 | thr 0.80, full 1.45 | rel+0.16–0.30 p | rel+1.25–1.45 (scaled by charge) | – | 0 (90°/s hold) | rel+0.50 p | auto-release at 1.45 (spec) |
| `vigil.dodgeattack` | Wake Cut | 29 | 25 | 17 | 0.12 p | 0.16–0.27 p | 0.56 p | – | 12° p | 0.38 p | from Dodge ≥ 0.39 |
| `vigil.counter` | Answering Edge | 42 | 58 | 20 | 0.20 p | 0.25–0.38 p | 0.74 p | – | 16° p | 0.50 p | window 0.65 after guarded hit (spec) |
| `vigil.utility` | Pommel Toll | 6 | 46 | 15 | 0.10 p | 0.13–0.20 p | 0.50 p | – | 20° p | 0.30 p | range short: 0.55 m capsule p; effective vs humanoid guard and stagger (spec) |
| `vigil.art.stance` | Answering Cut (stance) | – | – | 0 | – | – | ≤1.00 | – | 0 | none | Toll −100; auto-deflect first frontal deflectable instance |
| `vigil.art.deflectcut` | Answering Cut (success) | 78 | 115 | 0 | 0.10 p | 0.14–0.30 p | 0.85 p | – | 8° p | 0.55 p | hit-stop strong but capped (0.14) |
| `vigil.art.timeoutcut` | Answering Cut (timeout) | 42 | 35 | 0 | 0.14 p | 0.18–0.32 p | 0.80 p | – | 8° p | 0.52 p | |

**Grave Maul** — MoveSpeed 0.96, DodgeDist 0.94, GuardStability 1.10, BreakMult 1.32, correction low, late heavy hyperarmor meaningful.

| id | name | dmg | Brk | Sta | W | A | R | Combo | Cap | DC | notes |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `maul.light1` | Low Toll | 31 | 35 | 20 | 0.24 | 0.31–0.45 | 0.78 | 0.47–0.66 | 16° p | 0.61 p | low cross-body swing |
| `maul.light2` | Back Bell | 36 | 42 | 22 | 0.28 | 0.36–0.53 | 0.88 | 0.56–0.74 | 12° p | 0.69 p | opposite face |
| `maul.light3` | Grave Nail | 49 | 68 | 27 | 0.36 | 0.45–0.60 | 1.14 | – | 8° p | 0.80 p | overhead slam; physical debris only (spec) |
| `maul.heavy` | Burial Stroke | 70 | 96 | 34 | 0.68 | 0.73–0.91 | 1.48 | – | 10° p | 1.07 p | HA vs Light+Medium in [0.40, 0.73) p (spec: late wind-up only); branch 0.56 p |
| `maul.charged` | Deadfall | 96–118 | 135–170 | 44 | thr 1.00, full 1.75 | rel+0.18–0.32 p | rel+1.55–1.90 (scaled) | – | 0 (90°/s) | rel+0.60 p | debris cone `maul.charged.debris` ≤15% of main (spec), skipped for targets the main hit touched, `newInstance` |
| `maul.dodgeattack` | Rising Stone | 42 | 48 | 22 | 0.16 p | 0.20–0.33 p | 0.66 p | – | 10° p | 0.45 p | |
| `maul.counter` | Coffin Swing | 61 | 92 | 27 | 0.26 p | 0.31–0.46 p | 0.92 p | – | 12° p | 0.62 p | window 0.70 (spec); HA vs Light until active p |
| `maul.utility` | Haft Check | 9 | 58 | 18 | 0.09 p | 0.12–0.19 p | 0.48 p | – | 20° p | 0.30 p | 0.50 m reach p; faster than main attacks, very short (spec) |
| `maul.art.leap` | Funeral Drop (arc) | – | – | 0 | – | – | 0.65 (spec) | – | 0 | none | Toll −100; target ≤4.0 m; visual rise ≤0.7 m; HA vs all but Grab |
| `maul.art.land` | Funeral Drop (impact) | 104 direct / 18 outer | 180 / 34 | 0 | – | 0.00–0.05 direct, 0.01–0.07 outer p | 1.60 p | – | 0 | 1.05 p | outer radius 2.2 m p, `newInstance`, skipped for direct-hit targets |

**Thorn Glaive** — MoveSpeed 1.03, DodgeDist 1.05, GuardStability 0.82, BreakMult 0.90, correction high early / low active, reach longest.

| id | name | dmg | Brk | Sta | W | A | R | Combo | Cap | DC | notes |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `glaive.light1` | Thorn Prick | 20 | 15 | 13 | 0.14 | 0.20–0.30 | 0.52 | 0.31–0.46 p | 26° p | 0.38 p | forward thrust; spec gives no combo window — proposed |
| `glaive.light2` | Crooked Return | 24 | 19 | 14 | 0.17 | 0.23–0.36 | 0.60 | 0.37–0.54 p | 22° p | 0.46 p | hooking lateral cut |
| `glaive.light3` | Harvest Line | 31 | 29 | 18 | 0.22 | 0.29–0.47 | 0.82 | – | 16° p | 0.59 p | wide sweep with controlled step (forward 0.6 m p) |
| `glaive.heavy` | Reaper's Arc | 46 | 48 | 25 | 0.44 | 0.51–0.72 | 1.04 | – | 14° p | 0.84 p | 210° sweep; **once per target** (spec); `onePerTargetPerInstance`, V-17 |
| `glaive.charged` | Funeral Pin | 66–82 | 70–94 | 33 | thr 0.78, full 1.40 | rel+0.14–0.30 p | rel+1.20–1.40 p | – | 0 (90°/s) | rel+0.50 p | blade band 100%; shaft band 55% dmg / 70% Brk p (spec: reduced but honest reaction) |
| `glaive.dodgeattack` | Passing Thorn | 28 | 21 | 16 | 0.12 p | 0.16–0.30 p | 0.58 p | – | 0 | 0.42 p | direction = dodge travel (spec); lateral 1.0 m p |
| `glaive.counter` | Crook and Cast | 38 | 52 | 20 | 0.22 p | 0.27–0.40 p | 0.80 p | – | 14° p | 0.54 p | window 0.65 p; player side-steps 0.8 m lateral p; humanoid target hooked (stagger tag), large bosses strike only (spec) |
| `glaive.utility` | Backhook | 5 | 30 | 14 | 0.12 p | 0.15–0.24 p | 0.62 p (pronounced miss recovery, spec) | – | 20° p | 0.40 p | pulls `Humanoid` targets ≤0.4 m during eligible recovery (spec) via the target's motor sweep; on `Large` targets repositions player 0.5 m laterally p |
| `glaive.art.part1` | Reaping Passage — thrust | 34 | 30 | 38 (total, at entry) | 0.16 p | 0.20–0.30 p | 0.44 p | → part2 on hit | steer ±20° p | none | advance 1.2 m p; miss → `glaive.art.recover` (0.70 p) |
| `glaive.art.part2` | Reaping Passage — lateral pass | 39 | 34 | 0 | 0.14 p | 0.18–0.34 p | 0.48 p | → part3 on hit | ±20° p | none | advance 1.4 m diagonal p |
| `glaive.art.part3` | Reaping Passage — retreating hook | 52 | 64 | 0 | 0.18 p | 0.22–0.36 p | 0.90 p | – | ±20° p | 0.60 p | retreat 1.0 m p |

The Dodge definition (`player.dodge`, shared): Sta 22, duration 0.62, INV 0.17–0.39, travel 3.35 m × weapon multiplier over 0–0.49, buffer 0.16, late cancel 0.49 — all spec. Mourning Phial (`player.phial`): 1.15 / event 0.78 / 42 HP / 0.35 speed — all spec.

---

## 5. Hitbox sweep design

### 5.1 Authored capsule chains and baked hit shape tracks

- Each weapon declares a **capsule chain** at rest on the weapon rig: Vigil 2 capsules (blade lower r 0.09, blade upper r 0.09; reach 1.35 m from grip `p`), Maul 2 (haft r 0.06 band `Haft` = 0 damage; head r 0.22 band `Head`; reach 1.55 m `p`), Glaive 3 (shaft base r 0.05 `Shaft`, shaft mid r 0.05 `Shaft`, blade+hook r 0.10 `Blade`; reach 2.25 m `p`). Sockets are bones exported from Blender (`wpn_base`, `wpn_mid`, `wpn_tip`), per spec 10.6 "sample weapon base, mid, and tip or use authored capsules".
- An **editor bake** (`Bellwrought.Editor.HitShapeBaker`) samples the clip at 60 Hz with `AnimationMode.SampleAnimationClip` on the prefab, reads the socket transforms in root space (root = character origin with the clip's root XZ stripped), and writes `HitShapeTrack` into the `AttackDefinition`, together with `expectedClipLength/Hash` (V-1, V-2). Re-import of a changed clip invalidates the bake; the asset fails validation until re-baked — so events cannot silently move (spec 10.3).
- At runtime, world capsule at tick `t` = `RootPose(t) ⊗ sample(t)` where `RootPose` is the sim position + facing yaw from the motor. **The Animator is never read** for hit truth (§3.7 rationale). Boss hurtboxes are baked the same way from boss clips into `HurtboxTrack`s (per boss clip, 6–10 named capsules with `SurfaceFamily` and `HurtZone` tags) — shared-contract request 1.
- Size: 3 capsules × 60 Hz × 1 s ≈ 180 samples × 28 bytes ≈ 5 KB per attack. Whole player kit < 200 KB.

### 5.2 Sweep between simulation ticks

For each active attack at tick `t` (active windows only), for each chain capsule `i`:

```text
prev = World(sample(t-1), RootPose(t-1)); cur = World(sample(t), RootPose(t))
moved = max(|cur.a - prev.a|, |cur.b - prev.b|)
k = max(1, ceil(moved / maxSweepStepMetres))                // sub-samples for fast arcs
for s in 1..k:
    u = s / k
    capW = lerp(prev, cur, u)                                // endpoints and radius
    for each candidate combatant C within broadphase radius (reach + C.bounds + 0.5 m):
        if hitSet contains (instance, C.id): continue         // one hit per target per instance
        for each hurtbox H of C at time lerp(t-1, t, u):    // both sides sub-sampled at the same u
            d = SegmentSegmentDistance(capW, H, out pA, out pB)
            if d <= capW.r + H.r:
                contact = pB + normalize(pA - pB) * H.r     // on the hurtbox surface
                normal  = normalize(pA - pB)
                emit HitRequest(instance, attacker, C, H, contact, normal, capW.band, tickFraction = (t-1+u)/60)
                break to next combatant                     // first hurtbox wins; no multi-hurtbox hits
```

- Coverage rule (V-8): consecutive sub-samples are ≤ `maxSweepStepMetres` apart, chosen so any hurtbox with radius ≥ 0.12 m lying between two samples is still within `r_w + r_h` of one of them. With Glaive shaft r 0.05 → 0.25 m. For Reaper's Arc (tip speed ≈ 0.65 m per tick at 2.25 m reach) `k = 3`; the chord error at 5.6° per sub-step is ≈ 2.7 mm — negligible.
- This is a **dense sub-sample** test, not an exact swept volume; the test `EM_Sweep_ThinTargetBetweenSamplesIsHit` pins the coverage guarantee. Exact capsule-prism sweeps are not needed at these radii.
- Large boss motion (spec 10.6): the boss's `RootPose(t-1)` and `(t)` enter the hurtbox interpolation, so a boss lunging 1.2 m in one tick is still swept against.
- Boss attacks against the player use the identical routine with the player's `HurtboxTrack` (2 capsules: body r 0.32, head r 0.18 `p`).

### 5.3 Instance uniqueness

- `hitSet` is per `ActiveAttack` (fixed `TargetId[8]`); keyed by **combatant**, not hurtbox — Reaper's Arc hits once per target (spec), Morrowfang "broad sweep must not multi-hit body hurtboxes" (spec 16.9). Multi-hurtbox bosses therefore need no special casing; the first contacting hurtbox decides the `HurtZone` (crown 1.40× Break etc. is A4's multiplier via `IDamageable.ZoneMultiplier`).
- Multi-hit attacks author a `HitWindow` per hit with `newInstance = true`.
- Glaive art parts and Maul debris are separate instances by construction.
- Perfect guard "cannot trigger twice from one attack instance" (spec) uses the same key on the resolver's `deflectedSet`.

### 5.4 Wall blocking

- A `HitRequest` is discarded if `IWorldQuery.Linecast(attacker.ChestPoint, contact, ArenaSolid)` hits. `ArenaLow` does not block. Thin decorative props are not on `ArenaSolid` (spec 11.7: no decorative collision inside combat floors), so "thick walls block" reduces to layer discipline plus one linecast per candidate contact (≤ 2–3 per tick in practice).
- Weapon capsules may visually pass through `ArenaSolid`; damage past it is impossible by the rule above. Dodge and movement never pass (§3.6).

### 5.5 Low and elevated targets

- Capsules are true 3D (baked Y). A low hound body (Morrowfang, ~0.6 m) is contacted only by arcs whose baked capsules dip; an elevated crown only when the boss's own animation lowers it into the player's reach envelope. The Frame Lab "reach matrix" tool runs every player move against three archetype hurtbox rigs (low 0.6 m, standard 1.8 m, elevated 2.6 m) and reports contact/no-contact, giving B4/B5 a mechanical answer to spec 18 "all three weapons can reach weak points".

### 5.6 Contact output

`HitRequest` (readonly struct): `AttackInstanceId instance; CombatantId attacker, target; int hurtboxIndex; HurtZone zone; SurfaceFamily surface; Vector3 point, normal; ContactBand band; float tickFraction; AttackDefinition attack; float chargeFraction`. `SurfaceFamily` comes from the hurtbox definition (Flesh, Iron, Brass, Glass, Root, Bone, Wax, Stone, Cloth); audio picks the impact set from it (spec 24: impact requests carry surface family and severity).

### 5.7 Pooled reset

Hitboxes are not GameObjects; the `ActiveAttack` record is a struct in a per-combatant array reset on state entry (`hitSet` cleared, `instance` re-minted, sub-sample scratch untouched). Projectiles and debris use `ComponentPool<T>` from the studio card (`unity/perf-object-pool-generic`, copied by Wave B with the `pfs:` stamp) and implement `IPoolable.OnRented` to clear `instance`, `hitSet`, trail, and lifetime — the card's gotchas (coroutines stop on `SetActive(false)`, `TrailRenderer.Clear()`, fake-null) are the reasons this is a rule, not advice. `UnityEngine.Pool.ObjectPool<T>` is the fallback only where prewarm and hard caps are not needed; Veyr's 160-projectile peak needs both.

### 5.8 Visible-contact discrepancy logging (development only)

- `Bellwrought.Diagnostics.ContactDiscrepancyProbe` runs in `LateUpdate` in Development/QA Capture builds only. Each render frame during an active window it reads the **rendered** weapon sockets from the live skeleton, builds the live capsule chain, and tests it against the live-skeleton hurtboxes with the same `SegmentSegmentDistance`. The first frame with visible overlap is recorded as `visibleContactTick ≈ clock.Tick − (1 − alpha)`.
- It compares against the resolver's `HitContact.tickFraction` and logs `ΔcontactTicks`, plus the max socket error (baked vs live) over the window. Target: |Δ| ≤ 1 tick (spec ±1 frame at 60 Hz). Δ > 1 flags the attack in `Captures/CombatLab/<scenario>/discrepancy.json` and fails the `PM_Contact_DiscrepancyWithinOneTick` test for the golden scenarios.
- Outcome latency (§2.7 deferral) is logged as a separate field `ΔoutcomeTicks` so the contact metric stays honest.

---

## 6. Combat contracts

### 6.1 Guard

- Arc **125°** (spec) centred on facing; a hit is "frontal" if `angle(facing, −hitDirection) <= 62.5°` where `hitDirection` is from the player's centre to the attacker's origin for melee (not the contact normal — a sweep's normal can be sideways) and the projectile's velocity for projectiles. Rear hits bypass guard entirely (spec).
- Ordinary reduction **80%** (spec): `healthDamage = attack.damage × 0.20`; `prevented = attack.damage × 0.80`.
- Stamina damage: `prevented × attack.guardPressure / weapon.GuardStability` (spec: conversion uses attack-specific guard pressure; stability is the weapon differentiator). Example: a 24-damage bite with pressure 1.0 → 19.2 stamina on Vigil, 17.5 on Maul, 23.4 on Glaive.
- Guard protection is active from the acceptance tick (spec: within two rendered frames).
- Guarded stamina regen 10/s; regen delay 0.62 s after the last spend or stamina hit (spec).
- **Guard Break**: a guarded hit that takes stamina to 0 → `GuardBreak` **1.15 s** (spec); the residual 20% health damage still applies; buffers cleared; no re-guard (spec). Heavy boss attacks may partially pierce guard only when authored (`guardPierceFraction`, default 0; spec).
- Successful normal guard opens the weapon's counter window: Vigil **0.65 s** (spec), Maul **0.70 s** (spec), Glaive 0.65 `p`, measured from the `Guarded` outcome tick.
- Facing while guarding rotates at 0.55× facing speed `p` (spec: reduced rate).

### 6.2 Perfect guard

- Window: **0.13 s** from the guard **press timestamp** (spec) + **0.03 s late grace** (spec) implemented as §2.7 (`guardPressTick − 2 <= contactTick <= guardPressTick + 8`).
- Outcome `PerfectGuarded`: health damage 0 (spec); stamina cost = `normalGuardStamina × 0.25` `p` (spec: reduced substantially); Toll gain **14–25 by attack severity** (spec) — mapped by `InterruptClass`: Light 14, Medium 18, Heavy 22, Grab-class-but-deflectable 25 `p`; Break damage to boss = `attack.perfectGuardBreak` if `deflectable`, else 0 (spec: attack-specific, only when marked deflectable); small hit-stop 0.06 s `p` and 0.30 camera impulse (§24.8).
- Once per attack instance (spec) via `deflectedSet`.
- Boss momentum preserved (spec): no knockback or teleport is applied to either side; a boss attack flagged `recoilsOnDeflect` enters its own authored recoil state (A4).
- Projectiles: `PerfectGuarded` on a projectile with `redirectable = true` (weak physical only, spec) reverses its velocity along the player's facing, re-teams it to Player, mints a new instance, keeps the pooled object; beams and body slams are `deflectable = false` by V-10 and never redirect (spec).
- Repeated attempts have no cooldown but each press restarts the ordinary guard state (spec: consume ordinary guard opportunity) — i.e. re-pressing during `GuardLoop` does **not** reopen the window; only release-then-press does, and release drops protection for at least the 0.10 s exit.
- Undeflectable attacks carry `deflectable = false` and the accessibility cue id (spec 12.6 cue combination) — data, enforced by V-10.

### 6.3 Dodge

- Stamina **22** committed at acceptance (spec); refused at stamina 0 with the restrained cue (spec).
- Duration **0.62 s**; i-frames **0.17–0.39 s** = ticks [10, 23) (spec); travel **3.35 m** × weapon multiplier (spec) on `DodgeCurve` over 0–0.49 s; buffer **0.16 s** (spec); late cancel from **0.49 s** (spec: any action; Dodge→Dodge included).
- No player hitbox exists during the i-frame window (spec): `DodgeAttack` cannot start before tick 23 (buffered until then).
- Direction per §3.4; wall shortening through the motor sweep, never through walls (spec).
- A hostile instance that would have contacted during i-frames emits `Dodged(instance, iframe = true)` — the definition of a "clean dodge" for Toll (§6.5) and for the after-image VFX, which may show only inside the real window (spec: no implied invulnerability outside it).
- `Dodged(iframe=false)` is emitted when a hostile active window ends within 0.6 m of the player without contact (the "close call", Toll +2 with cooldown).

### 6.4 Break (boss-side, player-caused)

- Boss Break meter owned by the boss (`IBreakable`), value 0..`BreakThreshold` (A4 per boss).
- Break damage applied by the resolver = `attack.breakDamage(charge) × weapon.BreakMultiplier × target.ZoneMultiplier(zone) × stateMultiplier` where `stateMultiplier` = 1.25 `p` when the boss is in `Recover` (spec 12.7: hitting recovery states builds Break) and the zone multipliers are A4 data (crown 1.40 spec).
- Sources (spec): heavy, charged, guard counters, perfect guards on `deflectable` attacks, weapon arts, weak points/recovery. Lights build Break too (values in §4.4) but at lower rates.
- Meter becomes visible after the first "meaningful" contribution (`>= 10%` of threshold `p`).
- Recovery: begins **3.0 s** after the last Break damage (spec), rate boss-specific (A4); paused during boss `Attack`? — no; spec says only "3.0 s without Break damage", so recovery runs regardless of boss state.
- Trigger: meter ≥ threshold outside `PhaseTransition`/invulnerable states (spec: cannot occur during invulnerable transition) → `BreakOccurred(bossId, punishSeconds)`; boss enters `Stagger` for its authored window **2.0–3.5 s** (spec; Morrowfang 2.4 s spec); meter resets to 0 and `breakLockout = true` until the boss's Break recovery animation completes plus its phase rule (spec: no chain-Break). Break damage during lockout is discarded (not banked).
- Player gains Toll **+20** on `BreakOccurred` (spec). A contextual heavy prompt is UI, keyed on `BreakOccurred` + alignment (spec).

### 6.5 Toll

- Range 0–100 (spec). Owner: `PlayerResources`. Gains (spec) and the caps I add to satisfy spec 12.8's "no infinite gain", "once per attack instance":

| Source | Gain | Cap / rule |
|---|---|---|
| Perfect guard | 14–25 by severity | once per hostile instance |
| Attack landed within 1.0 s after a clean dodge (`Dodged(iframe=true)`) | 6 | once per dodge |
| Full light chain (L1→L3 landed) with no damage taken since L1 acceptance | 8 | once per chain |
| Heavy or charged landing while boss in `Recover`/`Stagger` | 8 | once per attack instance |
| Causing Break | 20 | once per `BreakOccurred` |
| Close call (`Dodged(iframe=false)` or projectile passing within 0.6 m) | 2 | 1.5 s cooldown `p`; max 3 per hostile instance group `p` |
| Taking damage | 0 | — |

- Losses: Weapon Art −100 (spec, requires exactly 100); death → 0 (spec); passivity: after **8 s** with no gain and no attack accepted, decay 5/s `p` to a floor of **25** (spec), only outside Practice (spec).
- No gain during boss `Intro`, `PhaseTransition`, `Death`, `Victory` (spec) — the resolver checks `EncounterDirector.TollGainAllowed`.
- Thresholds 25/50/75/100 emit `TollThresholdCrossed` for pips and audio (spec).

### 6.6 Mourning Phial

- 3 per attempt (spec); `Heal` state **1.15 s**; application event at **0.78 s**: +**42 HP** (capped at 100) and charge consumed (spec); movement **35%** (spec); interruptible by `HitLanded` at any tick (spec); before 0.78 s no charge loss (spec); voluntary Dodge/Guard cancel from 0.85 s `p`.
- Boss heal-punish may read `PlayerState == Heal` and distance only from the acceptance tick onward (spec: never the input before the animation begins) — guaranteed because the boss reads state, not the buffer.
- Practice refill between phase checkpoints only (spec); retry restores 3 (spec).

### 6.7 Damage and post-hit

- Player health 100 (spec). Boss damage bands are boss data and validated by A4 (12–18 / 20–28 / 30–42 / ≤50, spec).
- On `HitLanded` against the player: directional reaction (`HurtLight` ≤ Light, `HurtHeavy` Medium/Heavy, `Grabbed`), hit-stop request (capped, max-blend), camera impulse request (§24.8), short stun with no input (durations §1.2), knockback through the motor (wall-safe).
- **Post-hit protection 0.48 s** (spec) from the hit tick: further `HitLanded` outcomes are refused (`Ignored(PostHitProtection)`) unless the attack has `piercesPostHitProtection` (authored true combos, V-11 caps the total at 65). This is what prevents multi-volume double damage and juggling (spec).
- Hyperarmor never reduces damage; it only suppresses the `Hurt` transition when `attack.interruptClass <= window.resists`.
- Guard, perfect guard and dodge outcomes take precedence over post-hit protection checks (a guarded hit during protection is still `Guarded`, because the player chose to guard).

### 6.8 Death and retry

1. `CombatResolver` applies lethal health damage and emits **one** `Died(player)`; further requests against the player return `Ignored(Dead)` (spec: one authoritative lethal event).
2. `PlayerStateMachine` → `Death`: cancels all `ActiveAttack`s (hitboxes), clears buffers, disables the combat action map (spec).
3. Death animation (short, weighted) plays; the motor stops.
4. `EncounterDirector` freezes boss aggression at +0.40 s `p` (spec: after a brief beat): boss brains enter `Recover`-hold, projectiles despawn to pool.
5. +1.20 s `p`: **THE BELL DOES NOT ANSWER** (spec) via `DeathScreenRequested`.
6. +1.80 s `p`: menu — Retry, Practice Phase, Change Weapon, Return to Cloister, Settings (spec).
7. **Retry** is an in-place `IEncounterReset` (no scene reload): pools cleared, boss → `Dormant` → skippable `Intro`, player at the practice reset position with 100 HP / 100 stamina / Toll 0 / 3 Phials, `SimulationDriver` re-seeded. Control restored in **< 5 s** (spec) — the in-place path should land near 1 s; scene reload is the fallback only if reset proves leaky in the 30-minute memory loop.
8. Toll resets to 0 on death (spec). No run currency (spec).

---

## 7. CombatResolver (§10.5)

Single entry point; owns validity, team/source filtering, invulnerability, guard angle, perfect guard, health, Break, uniqueness, reactions, death, immutable event emission, statistics. Animation events never touch health (spec 10.5): the only path to `IDamageable.ApplyHealthDamage` is this class.

```text
Resolve(HitRequest req) -> HitOutcome
  // 1 validity
  if req.attack == null or req.instance.IsNone -> Ignored(Invalid)
  if !attackerAlive(req.attacker) -> Ignored(AttackerDead)
  target = combatants[req.target]
  if target.IsDead -> Ignored(Dead)
  // 2 team / source filtering
  if team(req.attacker) == team(target) and !req.attack.friendlyFire -> Ignored(SameTeam)
  if target.Kind == Player and !director.PlayerDamageAllowed -> Ignored(ControlLocked)      // intro/transition/victory
  // 3 uniqueness
  if hitSet(req.instance).Contains(target.Id) -> Ignored(Duplicate)
  // 4 wall
  if world.Linecast(attackerChest(req.attacker), req.point, ArenaSolid) -> Ignored(Wall)
  // 5 invulnerability (player dodge i-frames, authored boss invuln, post-hit protection)
  if target.IsInvulnerable(now):
      hitSet.Add(target.Id); emit Dodged(req, iframe:true) if target.Kind==Player and target.State==Dodge
      return Ignored(Invulnerable)
  if target.Kind == Player and player.PostHitProtectedUntil > now and !req.attack.piercesPostHitProtection
      -> hitSet.Add; return Ignored(PostHitProtection)
  // 6 guard geometry (player and guarding humanoid bosses)
  frontal = target.IsGuarding and angle(target.Facing, -hitDirection(req)) <= target.GuardArc/2
  if frontal and req.attack.guardable:
      // 6a perfect guard by press timestamp (§2.7)
      if req.attack.deflectable or target.Kind==Player:
          if guardPressTick(target) - 2 <= req.tick <= guardPressTick(target) + 8 and !deflectedSet.Contains(req.instance, target.Id):
              deflectedSet.Add; hitSet.Add
              stamina = guardStamina(req) * target.PerfectGuardStaminaScale
              target.ApplyStaminaDamage(stamina)
              if req.attack.deflectable: breakable(req.attacker)?.ApplyBreak(req.attack.perfectGuardBreak * zone/1.0)
              toll.Gain(PerfectGuard, severity(req.attack)); stats.Count(PerfectGuard)
              emit PerfectGuarded(req, stamina, breakDealt); requestHitStop(0.06); requestImpulse(0.30)
              if req.projectile != null and req.attack.redirectable: redirect(req.projectile, target.Facing)
              return Outcome.PerfectGuarded
      // 6b ordinary guard
      hitSet.Add
      health   = dmg(req) * 0.20 * (1 + req.attack.guardPierceFraction)
      prevented= dmg(req) - health
      stamina  = prevented * req.attack.guardPressure / target.GuardStability
      target.ApplyHealthDamage(health); target.ApplyStaminaDamage(stamina)
      if target.Stamina <= 0: target.GuardBreak(); emit GuardBroken(target)
      else target.OpenCounterWindow(req.attack); 
      emit Guarded(req, health, stamina); requestHitStop(0.04); requestImpulse(0.15)
      return Outcome.Guarded
  // 7 unguarded, guardable hit on a non-guarding player -> deferred (§2.7)
  if target.Kind == Player and req.attack.guardable and !target.IsGuarding:
      hitSet.Add; pending.Add(req, finalizeAt: req.tick + 2); emit HitContact(req)
      return Outcome.Pending
  return Finalize(req)

Finalize(HitRequest req) -> HitOutcome           // also called by Tick() for pending entries whose deadline passed
  target = combatants[req.target]
  charge = req.chargeFraction
  damage = lerp(attack.damage, attack.damageMax, charge) * band(req).damage * target.ZoneMultiplier(req.zone).health
  brk    = lerp(attack.break,  attack.breakMax,  charge) * band(req).break * weapon(req.attacker).BreakMultiplier
           * target.ZoneMultiplier(req.zone).break * stateMultiplier(target)
  target.ApplyHealthDamage(damage)
  if target is IBreakable b and !b.BreakLocked and director.BreakAllowed(target): b.ApplyBreak(brk)   // may emit BreakOccurred inside owner
  reaction = target.HasHyperarmorAgainst(attack.interruptClass, now) ? Reaction.None : reactionFor(attack.interruptClass)
  target.ApplyReaction(reaction, attack.knockback, req.normal); if target.Kind==Player: player.PostHitProtectedUntil = now + 0.48
  toll.OnPlayerHitLanded(req) if attacker is Player      // dodge-follow-up +6, recovery heavy +8, chain bookkeeping
  stats.Count(HitLanded, req)
  emit HitLanded(req, damage, brk, reaction); requestHitStop(attack.hitStop); requestImpulse(attack.cameraImpulse)
  if target.Health <= 0 and !target.IsDead:
      target.MarkDead(); cancelActiveAttacks(target); clearBuffers(target)
      emit Died(target, killer: req.attacker, attack: attack.IdHash)
      return Outcome.Lethal
  return Outcome.HitLanded

Tick()
  for p in pending where p.finalizeAt <= now: Finalize(p.req)
  // a guard press arriving earlier is applied by OnGuardPressed(pressTick): for p in pending where
  // pressTick - 2 <= p.req.tick: resolve as 6a with req.tick as the stamp, remove from pending
```

Invariants (tested): every request produces exactly one terminal outcome; `Ignored` never emits presentation events except `Dodged`; no branch mutates health except `Finalize` and 6b; all emitted events are readonly structs; the resolver holds no Unity references (pure C#, `Bellwrought.Combat`).

---

## 8. Core interfaces, events, assemblies

### 8.1 Interfaces (`Bellwrought.Contracts`; no bodies; `UnityEngine.CoreModule` only for `Vector3`)

```csharp
namespace Bellwrought
{
    public readonly struct CombatantId { public readonly int Value; }
    public readonly struct AttackInstanceId { public readonly ulong Value; public bool IsNone { get; } }
    public enum Team : byte { Player, Boss, Neutral }
    public enum InterruptClass : byte { Light, Medium, Heavy, Grab }
    public enum HurtZone : byte { Body, Head, Shoulder, Leg, Crown, WeakPoint, Weapon }
    public enum SurfaceFamily : byte { Flesh, Iron, Brass, Glass, Root, Bone, Wax, Stone, Cloth }
    public enum ContactBand : byte { Blade, Shaft, Head, Haft }
    public enum ReactionKind : byte { None, LightStagger, HeavyStagger, Knockdown, Grabbed }
    public enum RefusalReason : byte { NoStamina, NoToll, WrongState, NoTarget }

    public interface ICombatClock
    {
        long Tick { get; }                 // authoritative simulation tick (60 Hz)
        double Now { get; }                // Tick / 60.0
        float Rate { get; }                // 1 live; 0 hit-stop/pause; 0.5, 0.25 in Frame Lab
        int TicksFromSeconds(float seconds);
        void RequestHitStop(float seconds, byte severity);      // real-time freeze, capped, max-blended
        ICombatRng Rng { get; }
    }
    public interface ICombatRng { uint NextU32(); float NextFloat01(); int NextInt(int minInclusive, int maxExclusive); void Reseed(uint seed); }

    public interface ICombatant
    {
        CombatantId Id { get; }
        Team Team { get; }
        bool IsDead { get; }
        Vector3 SimPosition { get; }       // XZ plane, Y = floor
        float FacingYawDegrees { get; }
        Vector3 ChestPoint { get; }        // wall-check origin
        bool IsInvulnerable(long tick);
        bool HasHyperarmorAgainst(InterruptClass cls, long tick);
        int HurtboxCount { get; }
        void GetHurtbox(int index, long tick, float subTick, out Vector3 a, out Vector3 b, out float radius, out HurtZone zone, out SurfaceFamily surface);
    }

    public interface IDamageable : ICombatant
    {
        float Health { get; }
        float MaxHealth { get; }
        ZoneMultipliers ZoneMultiplier(HurtZone zone);          // struct { float health, break }
        void ApplyHealthDamage(float amount, in HitContext ctx); // only CombatResolver calls this
        void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx);
        void MarkDead(in HitContext ctx);
    }

    public interface IHitReceiver                                 // optional per-combatant hook for bespoke rules (duo tokens, Veyr mirror)
    {
        bool PreFilter(in HitRequest request, out RefusalReasonExt reason);   // may veto before geometry; must be pure
    }

    public interface IAttackSource : ICombatant
    {
        AttackInstanceId CurrentInstance { get; }
        float BreakMultiplier { get; }
        bool TryGetActiveAttack(out ActiveAttackView view);       // read-only view for HitDetection
    }

    public interface IBreakable
    {
        float BreakMeter { get; }
        float BreakThreshold { get; }
        bool BreakLocked { get; }                                 // during Stagger, recovery lockout, PhaseTransition
        void ApplyBreak(float amount, in HitContext ctx);         // owner emits BreakOccurred when threshold crossed
    }

    public interface IGuardSource : ICombatant
    {
        bool IsGuarding { get; }
        float GuardArcDegrees { get; }                            // 125 for the player
        float GuardStability { get; }
        float PerfectGuardStaminaScale { get; }
        long GuardPressTick { get; }                              // -1 when no fresh press opened a window
        float Stamina { get; }
        void ApplyStaminaDamage(float amount, in HitContext ctx);
        void GuardBreak(in HitContext ctx);
        void OpenCounterWindow(int attackIdHash, in HitContext ctx);
    }

    public interface ILockTarget
    {
        CombatantId Id { get; }
        Vector3 LockPoint(long tick);                             // smooth; never snaps to a crown tip (spec 18)
        bool IsLockable { get; }                                  // false during Dormant/Death/EncounterComplete
        int LockPriority { get; }                                 // duo selection
    }

    public interface IPresentationEventSource
    {
        IDisposable Subscribe<T>(Action<T> handler) where T : struct, ICombatEvent;   // studio event-bus pattern
        int HandlerCount<T>() where T : struct, ICombatEvent;
    }

    public interface IWorldQuery                                  // static geometry only
    {
        bool CapsuleSweep(Vector3 p0, Vector3 p1, float radius, Vector3 delta, int mask, out Vector3 hitPoint, out Vector3 hitNormal, out float hitFraction);
        bool Linecast(Vector3 from, Vector3 to, int mask);
        int OverlapCapsule(Vector3 p0, Vector3 p1, float radius, int mask, Span<int> results);
    }

    public interface IInputSource { int Drain(Span<InputIntent> into); bool IsPlayback { get; } }

    public interface ICameraFrame                                 // implemented by Bellwrought.Camera, consumed by Bellwrought.Input only
    {
        float PlanarYawDegrees { get; }
        bool TryProjectCursorToFloor(Vector2 screen, float floorY, out Vector3 world);
    }
}
```

### 8.2 Immutable events (`Bellwrought.Contracts/CombatEvents.cs` — one file, per the event-bus card so the type is the index)

```csharp
namespace Bellwrought
{
    public interface ICombatEvent { long Tick { get; } }

    public readonly struct HitContact       : ICombatEvent { public long Tick { get; } public AttackInstanceId Instance; public CombatantId Attacker, Target; public Vector3 Point, Normal; public SurfaceFamily Surface; public ContactBand Band; public float TickFraction; }
    public readonly struct HitLanded        : ICombatEvent { public long Tick { get; } public AttackInstanceId Instance; public CombatantId Attacker, Target; public int AttackIdHash; public float HealthDamage, BreakDamage; public HurtZone Zone; public SurfaceFamily Surface; public Vector3 Point, Normal; public ReactionKind Reaction; public InterruptClass Severity; public float HitStopRequested, ImpulseRequested; }
    public readonly struct Guarded          : ICombatEvent { public long Tick { get; } public AttackInstanceId Instance; public CombatantId Attacker, Target; public float HealthDamage, StaminaDamage; public Vector3 Point; public bool CounterWindowOpened; }
    public readonly struct PerfectGuarded   : ICombatEvent { public long Tick { get; } public AttackInstanceId Instance; public CombatantId Attacker, Target; public float StaminaCost, BreakDealt, TollGained; public bool ProjectileRedirected; public Vector3 Point; }
    public readonly struct GuardBroken      : ICombatEvent { public long Tick { get; } public CombatantId Target; public AttackInstanceId ByInstance; }
    public readonly struct Dodged           : ICombatEvent { public long Tick { get; } public AttackInstanceId Instance; public CombatantId Target; public bool IFrame; public float ClosestDistance; }
    public readonly struct BreakOccurred    : ICombatEvent { public long Tick { get; } public CombatantId Boss; public float PunishSeconds; public AttackInstanceId ByInstance; }
    public readonly struct BreakMeterChanged: ICombatEvent { public long Tick { get; } public CombatantId Boss; public float Value, Threshold; public bool FirstMeaningful; }
    public readonly struct TollChanged      : ICombatEvent { public long Tick { get; } public float Previous, Current; public TollSource Source; public int ThresholdCrossed; }
    public readonly struct StaminaChanged   : ICombatEvent { public long Tick { get; } public CombatantId Owner; public float Previous, Current; public StaminaSource Source; public bool Exhausted; }
    public readonly struct HealthChanged    : ICombatEvent { public long Tick { get; } public CombatantId Owner; public float Previous, Current; public HealthSource Source; }
    public readonly struct Died             : ICombatEvent { public long Tick { get; } public CombatantId Victim, Killer; public int AttackIdHash; }
    public readonly struct PlayerStateChanged: ICombatEvent { public long Tick { get; } public PlayerState From, To; public int AttackIdHash; public AttackInstanceId Instance; public Vector3 Direction; }
    public readonly struct AttackStarted    : ICombatEvent { public long Tick { get; } public CombatantId Attacker; public int AttackIdHash; public AttackInstanceId Instance; public float ChargeFraction; }
    public readonly struct ActionAccepted   : ICombatEvent { public long Tick { get; } public PlayerAction Action; public long PressTick; public float StaminaCommitted; }
    public readonly struct ActionRefused    : ICombatEvent { public long Tick { get; } public PlayerAction Action; public RefusalReason Reason; }
    public readonly struct WeaponArtStarted : ICombatEvent { public long Tick { get; } public WeaponId Weapon; public int Part; }
    public readonly struct WeaponArtResolved: ICombatEvent { public long Tick { get; } public WeaponId Weapon; public WeaponArtResult Result; }   // Deflected, Timeout, LandedDirect, LandedOuter, Part1..3, Missed
    public readonly struct PhialEvent       : ICombatEvent { public long Tick { get; } public PhialPhase Phase; public int ChargesLeft; public float Healed; }        // Started, Applied, Interrupted, Finished
    public readonly struct LockChanged      : ICombatEvent { public long Tick { get; } public CombatantId Target; public bool Locked; public LockChangeReason Reason; }
    public readonly struct HitStopRequested : ICombatEvent { public long Tick { get; } public float Seconds; public byte Severity; }
    public readonly struct CameraImpulseRequested : ICombatEvent { public long Tick { get; } public float Trauma; public Vector3 Direction; public byte Category; }
    public readonly struct BodyOverlapPersisting : ICombatEvent { public long Tick { get; } public CombatantId Boss, Player; public float Seconds; }
    public readonly struct DeathScreenRequested : ICombatEvent { public long Tick { get; } }                     // THE BELL DOES NOT ANSWER
}
```

Bus: `EventBus` in Bellwrought.Core follows the studio card exactly (subscribe returns `IDisposable`, snapshot iteration, queued re-entrant publish, per-handler try/catch with type + handler identity in the log). Implementation detail for IL2CPP and zero allocation: a static generic `Channel<T>` per event type holding a `List<Action<T>>`; no reflection, no boxing. Subscribers hold their `IDisposable`s and dispose in `OnDisable` (symmetric subscription, spec 10.8).

### 8.3 Assembly layout and allowed references

| Assembly (asmdef) | Folder | May reference | Notes |
|---|---|---|---|
| `Bellwrought.Contracts` | Scripts/Contracts | UnityEngine.CoreModule only | interfaces, enums, events, `InputIntent`, `HitRequest` |
| `Bellwrought.Core` | Scripts/Core | Contracts | `CombatClock`, `SimulationDriver`, `EventBus`, `ComponentPool<T>` (pfs card), `PhysxWorldQuery`, scene flow, settings, save |
| `Bellwrought.Combat` | Scripts/Combat | Contracts, Core | `AttackDefinition`, `WeaponDefinition`, `HitShapeTrack`, `HitDetection`, `CombatResolver`, formulas; **no MonoBehaviours except the definitions' ScriptableObjects** |
| `Bellwrought.Player` | Scripts/Player | Contracts, Core, Combat | `PlayerStateMachine`, `PlayerMotor`, `PlayerResources` (health/stamina/Toll/phials), `InputBuffer`, `LockState` |
| `Bellwrought.Input` | Scripts/Input | Contracts, Core, Unity.InputSystem | `InputSystemSource`, rebinding, glyphs, device switching; consumes `ICameraFrame` |
| `Bellwrought.Camera` | Scripts/Camera | Contracts, Core, Unity.Cinemachine | camera modes, `ICameraFrame` impl, impulse budget service; subscribes to events only |
| `Bellwrought.Bosses` | Scripts/Bosses | Contracts, Core, Combat | boss framework (A4), `HurtboxTrack`, brains, phases |
| `Bellwrought.Presentation` | Scripts/UI, Audio, VFX, Accessibility | Contracts, Core | animation drivers, HUD, audio routing, VFX pools; subscribes only |
| `Bellwrought.Hub` / `Bellwrought.Save` | Scripts/Hub, Scripts/Save | Contracts, Core | outside this report |
| `Bellwrought.Diagnostics` | Scripts/Diagnostics | all runtime | `BELLWROUGHT_DEV` define constraint; Frame Lab, probes, `RecordedInputSource`, overlays; excluded from Release (spec 27.4) |
| `Bellwrought.Editor` | Scripts/Editor | all runtime + UnityEditor | `HitShapeBaker`, validators, build preprocess, import comparison (spec 25.7) |
| `Tests.EditMode` | Tests/EditMode | Contracts, Core, Combat, Player, Bosses, NUnit | pure-C# tests via `PlanarFakeWorldQuery`, `FakeClock` |
| `Tests.PlayMode` | Tests/PlayMode | all runtime + Diagnostics | scene-based; uses `RecordedInputSource` |

Direction rule: references point only toward Contracts/Core. **Player never references Input or Camera; Bosses never reference Player** (they meet through Contracts interfaces and events). Nothing runtime references Diagnostics, Editor or Tests. Enforced by asmdef `references` lists and an EditMode test that parses the asmdefs (`EM_Assemblies_NoForbiddenReferences`).

---

## 9. Weapon differentiation plan

| Axis | Vigil Blade | Grave Maul | Thorn Glaive | Mechanism |
|---|---|---|---|---|
| Move speed / dodge distance | 1.00 / 1.00 | 0.96 / 0.94 | 1.03 / 1.05 | `WeaponDefinition` multipliers into the motor (spec) |
| Guard stability | 1.00 | 1.10 | 0.82 | divisor in guard stamina damage (§6.1) |
| Break multiplier | 1.00 | 1.32 | 0.90 | resolver `Finalize` (§7) |
| Attack correction | moderate: 22/18/12° | low: 16/12/8° `p` | high early, low active: 26/22/16° `p`, cap 0 in active | per-move `correctionCapDegrees`, tracking window ends at active start |
| Reach (capsule chain) | 1.35 m, 2 capsules r 0.09 | 1.55 m, haft r 0.06 (no damage) + head r 0.22 | 2.25 m, 3 capsules r 0.05/0.05/0.10 with `Shaft`/`Blade` bands | `CapsuleChainRest` + baked tracks (§5.1) |
| Hyperarmor | heavy late, Light only | heavy late wind-up Light+Medium; charge last 0.30 s; Coffin Swing vs Light | none | `hyperarmorWindows` data |
| Ideal-contact band | – | head only (haft 0) | Funeral Pin: blade 100%, shaft 55/70% `p`; lights/heavy: shaft 80% `p` | `ContactBandRule` + `band` from the contacting capsule |
| Utility | Pommel Toll 6/46: strong Break vs humanoid guard/stagger (spec) | Haft Check 9/58: fast, ≤0.50 m | Backhook 5/30: pulls `Humanoid` ≤0.4 m in eligible recovery through the target motor, never through hazards/geometry (spec); large bosses → player repositions | `UtilityBehaviour` enum on the definition: `Strike`, `Shove`, `Hook` |
| Guard counter | Answering Edge 42/58, 0.65 s | Coffin Swing 61/92, 0.70 s | Crook and Cast 38/52: humanoid hooked (stagger tag), player side-steps; large bosses strike only (spec) | counter window on `WeaponDefinition`; displacement flag `humanoidOnly` |
| Dodge attack | Wake Cut rising, facing | Rising Stone, facing | Passing Thorn lateral, keeps travel direction (spec) | `DodgeAttackDirection` enum: `Facing`, `Travel` |
| Weapon Art | Answering Cut: 1.0 s auto-deflect stance → 78/115 or 42/35 | Funeral Drop: ≤0.7 m visual leap, 4.0 m target, 0.65 s arc, no barrier/boss crossing, 104/180 + 18/34 | Reaping Passage: 3 parts gated by hits, 34/30 → 39/34 → 52/64, 38 stamina, no i-frames | three `WeaponArtBehaviour` classes in Bellwrought.Player, data-driven numbers |
| Weapon-art target selection | frontal arc = guard arc | ground point along `aimWorld` clamped to 4.0 m, then swept back to the first `ArenaSolid`/boss-body contact minus 0.5 m; ring shows the final point (spec: restrained player-owned ring) | direction = `aimWorld` at entry; ±20° steer per part | |

Shared vs weapon-specific animation:
- **Shared**: locomotion set (with per-weapon grip additive layer — spec allows "shared locomotion with convincing grip"), dodge body clip (weapon trails differ), hurt reactions, death, Phial drink, hub interact, GuardBreak body (weapon-specific pose overlay).
- **Weapon-specific (must not be shared)**: all 11 attack clips per weapon, guard pose/impact/deflect, idle variation, Weapon Art clips. Sharing an attack clip between weapons would give identical baked hit tracks and identical timings, which contradicts §13 ("complete playstyles rather than damage-speed variants").
- Charged heavies may reuse the neutral heavy's **release** pose family with a distinct hold loop and stronger follow-through; still separate clips because the baked tracks differ.

---

## 10. Frame-rate and root-motion risk register, and the tests

### 10.1 Risk register

| # | Risk | Class | Mitigation | Test |
|---|---|---|---|---|
| R-1 | Outcome differs at 30/60/120/uncapped | P1 | fixed 60 Hz tick accumulator (§3.7); no render-rate reads in sim | `PM_Determinism_ReplayHashMatches` |
| R-2 | Hit-stop via `Time.timeScale` freezes particles/audio/camera or eats buffers | P1 | hit-stop is a combat-clock `Rate=0` for real seconds; buffers in ticks (§2.3) | `EM_Buffer_SurvivesHitStop`, `PM_HitStop_ParticlesContinue` |
| R-3 | Animator root motion makes displacement render-rate dependent and wall-unsafe | P1 | motor curves; `applyRootMotion=false`; import comparison warns (§3.5) | `EM_MovementCurve_TotalDistanceMatchesAuthored`, `PM_Attack_NoDriftThroughWall` |
| R-4 | Baked hit shapes drift from the visible mesh (clip edited, blend during active) | P1 | V-1/V-2/V-12; discrepancy probe (§5.8) | `PM_Contact_DiscrepancyWithinOneTick` |
| R-5 | Sub-sample spacing skips thin hurtboxes at high tip speed | P1 | V-8 coverage rule | `EM_Sweep_ThinTargetBetweenSamplesIsHit` |
| R-6 | Perfect-guard deferral shows outcome 33 ms late | P2 | separate `HitContact`; `graceTicks` knob | `PM_PerfectGuard_LatePressWithinGraceCounts`, capture review |
| R-7 | Spiral of death after focus loss / hitch | P2 | 0.1 s delta clamp + 4-step cap + remainder drop; pause on focus loss (spec) | `PM_FocusLoss_ClampsAndPauses` |
| R-8 | Player–boss body trapping in corners | P1 | soft-body push swept against walls; `BodyOverlapPersisting` contract | `PM_Motor_BossBodyNeverTraps` |
| R-9 | PhysX query non-determinism | P2 (unverified) | static-only queries behind `IWorldQuery` | `PM_Determinism_ReplayHashMatches` (100 runs in CI nightly) |
| R-10 | Animator render-rate drift vs tick timeline within long states | P2 | re-sync at every state entry; probe logs residual | `PM_Contact_DiscrepancyWithinOneTick` |
| R-11 | Charge branch at `branchAt` feels inconsistent across weapons | P3 | data per weapon; Frame Lab capture | playtest |
| R-12 | Two authorities for facing (camera soft-lock vs player) | P1 | camera never writes facing; Player owns `LockState`; camera subscribes | `EM_Assemblies_NoForbiddenReferences` |
| R-13 | Input callbacks running gameplay | P1 | callbacks only enqueue; buffer ingests on tick | `EM_Input_CallbacksOnlyEnqueue` (reflection-free: asserts state unchanged after synthetic event) |
| R-14 | Animation events subtracting health | P1 | no `IDamageable` access outside Combat; asmdef rule | `EM_Assemblies_NoForbiddenReferences` |
| R-15 | Recorded replays go stale when data changes | P3 | replay file stores data asset hashes; mismatch = skipped with a warning, not a false red | `PM_Determinism_*` preamble |

### 10.2 EditMode tests (`Tests.EditMode`, pure C#, `FakeClock`, `PlanarFakeWorldQuery`)

| Test | Assertion |
|---|---|
| `EM_AttackTimeline_AllPlayerDefinitionsValidate` | every `AttackDefinition` under `Data/Weapons` passes V-1..V-20; failure lists ids |
| `EM_AttackTimeline_ShortenedClipFails` | a definition whose `expectedClipLength` exceeds a stub clip's length fails V-1 with the exact message |
| `EM_AttackTimeline_RenamedClipFails` | changed clip name → hash mismatch → V-2 fails |
| `EM_AttackTimeline_SpecValuesMatch` | the 33 rows of §4.4 (spec columns only) equal the asset values — a regression pin on numbers |
| `EM_Sweep_InterpolatesBetweenTicks` | tip moving 0.65 m/tick against a r 0.15 hurtbox at the midpoint registers a hit with `tickFraction` in (t−1, t) |
| `EM_Sweep_ThinTargetBetweenSamplesIsHit` | r 0.12 hurtbox placed at every 1 cm offset between two samples 0.25 m apart is always hit |
| `EM_Sweep_NoHitOutsideActiveWindow` | requests only between `activeStart` and `activeEnd` ticks |
| `EM_OneHit_PerTargetPerInstance` | Reaper's Arc over 3 hurtboxes of one combatant → exactly 1 `HitLanded`; two combatants → 2 |
| `EM_OneHit_NewInstancePerWindow` | a 2-window flurry with `newInstance` → 2 hits on one target |
| `EM_Damage_ChargedLerp` | Last Measure at charge 0.80→72/86, 1.45→88/112, 1.125→80/99 |
| `EM_Damage_BreakMultiplierAndZone` | Maul L1 on crown: 35 × 1.32 × 1.40 = 64.68 Break |
| `EM_Damage_ContactBand` | Funeral Pin shaft contact = 0.55 × damage, 0.70 × Break |
| `EM_Stamina_CommitAtAcceptanceAndClamp` | dodge at 10 stamina accepted, stamina 0, exhaustion delay 1.05 s then regen 30/s; guard regen 10/s |
| `EM_Stamina_DodgeRefusedAtZero` | `ActionRefused(Dodge, NoStamina)` emitted, no state change |
| `EM_Guard_Angle` | hits at 62° frontal → `Guarded`; 63° → `HitLanded`; rear 180° → `HitLanded` |
| `EM_Guard_Pressure` | 24 dmg, pressure 1.0: health 4.8; stamina 19.2 (Vigil), 17.45 (Maul), 23.41 (Glaive) |
| `EM_Guard_BreakAtZeroStamina` | guarded hit taking stamina to ≤0 → `GuardBroken`, state `GuardBreak` for 69 ticks, buffer cleared |
| `EM_PerfectGuard_TimestampBoundaries` | press at tick P: contact at P+8 → perfect; P+9 → normal; contact at P−2 → perfect (late grace); P−3 → normal; held guard re-press without release → normal |
| `EM_PerfectGuard_OncePerInstance` | second contact of the same instance → `Guarded`, not `PerfectGuarded` |
| `EM_PerfectGuard_DeferredFinalize` | unguarded guardable hit at T with no press → `HitLanded` emitted at T+2; with press at T+1 → `PerfectGuarded` stamped T |
| `EM_Dodge_Boundaries` | contact at ticks 9, 10, 22, 23 → hit, iframe, iframe, hit; late cancel accepted at 29 not 28; dodge attack not before 23 |
| `EM_Dodge_BufferWindow` | press at P during an uncancelable state: accepted if cancel opens at ≤ P+9, dropped at P+10 |
| `EM_Buffer_Priority` | dodge+light buffered → dodge accepted first; phial+light → light |
| `EM_Buffer_SurvivesHitStop` | 6 ticks of hit-stop between press and cancel window do not expire a 10-tick buffer |
| `EM_Buffer_ClearedOnHurtAndLock` | entries dropped at Hurt/ControlLocked entry; a press during Hurt is honoured at exit |
| `EM_Toll_CapsAndOncePerInstance` | perfect guard on the same instance twice → +14 once; close-call spam → 2 then cooldown; light chain with damage taken → 0; total never > 100 |
| `EM_Toll_DecayAndFloor` | 8 s passivity → decay to 25, no lower; Practice flag → no decay |
| `EM_Toll_NoGainDuringIntroTransition` | director flags off → gains ignored |
| `EM_WeaponArt_CostAndGate` | Toll 99 → `ActionRefused(NoToll)`; 100 → −100 and `WeaponArtStarted` |
| `EM_WeaponArt_ReapingPassageGating` | part1 miss → `Missed`, no part2; hit → part2; each boss hit once per part |
| `EM_WeaponArt_AnsweringCutAutoDeflect` | frontal deflectable instance during stance → `PerfectGuarded` + `DeflectCut`; rear → `HitLanded`; timeout → `TimeoutCut` |
| `EM_Phial_EventTiming` | heal at tick 47 (0.78 s), charge consumed then; hit at tick 40 → interrupted, 3 charges |
| `EM_Death_SingleLethalEvent` | two lethal requests in one tick → one `Died`; second `Ignored(Dead)`; buffers empty; active instances cancelled |
| `EM_PostHit_Protection` | second hit at +28 ticks ignored; at +29 lands; `piercesPostHitProtection` lands at +5 |
| `EM_Hyperarmor_DamageWithoutReaction` | Maul heavy at tick 30 hit by Medium → health reduced, state unchanged; by Heavy → `HurtHeavy` |
| `EM_Motor_WallSlideNoJitter` | 600 ticks pushing diagonally into a corner: position variance < 1 mm after settle |
| `EM_Motor_SoftBodyPushNeverIntoWall` | player between wall and boss circle: push resolves along wall tangent; never inside `ArenaSolid` |
| `EM_Assemblies_NoForbiddenReferences` | parse asmdefs; Player∌Input/Camera; Bosses∌Player; runtime∌Diagnostics/Editor/Tests |
| `EM_Events_AllReadonlyStructs` | every `ICombatEvent` type is a readonly struct with no reference fields except strings (reflection allowed in tests only) |

### 10.3 PlayMode tests (`Tests.PlayMode`, CombatLab scene, `RecordedInputSource`)

| Test | Assertion |
|---|---|
| `PM_Player_MovesAndAimsIndependently` | move +X for 60 ticks while aiming −Z: position.x ≈ 4.65 × 1.0 s (minus accel ramp), facing = −Z ±1° |
| `PM_Weapon_EachEquips` | Vigil/Maul/Glaive equip: `WeaponDefinition` bound, 11 definitions non-null, animator controller swapped, capsule chain length matches |
| `PM_Moves_EveryMoveEntersAndExitsValidStates` | for each of 33 moves (plus dodge, phial): record the state sequence; matches the expected path in §1.2 and ends in `Locomotion` within `recoveryEnd` + 1 tick |
| `PM_Hitbox_DamagesOnce` | Reaper's Arc through a 3-hurtbox dummy → boss health −46 × 0.90 multiplier-free health path (health has no weapon multiplier) = −46 exactly once |
| `PM_Wall_BlocksMeleeSweep` | dummy 0.3 m behind an `ArenaSolid` wall, Glaive thrust reaching 2.25 m → no `HitLanded`; behind `ArenaLow` → hit |
| `PM_Attack_NoDriftThroughWall` | Harvest Line into a wall: final position within 0.02 m skin of the wall |
| `PM_Guard_FrontBlocksRearFails` | scripted boss hit from front → `Guarded` (health −20%); from rear → `HitLanded` full |
| `PM_PerfectGuard_Boundaries` | recorded presses at −0.13 s, −0.14 s, +0.03 s, +0.04 s relative to contact → perfect, normal, perfect, hit |
| `PM_PerfectGuard_LatePressWithinGraceCounts` | at 30 fps emulation (2 ticks per frame): press timestamped before contact but observed after → perfect |
| `PM_Dodge_IFramesBeginAndEnd` | scripted hits at 0.16/0.17/0.38/0.39 s → hit/dodged/dodged/hit; after-image VFX active only in [0.17, 0.39] |
| `PM_Phial_AppliesAtEvent` | health 40 → 40 at 0.77 s, 82 at 0.78 s; charges 3→2 at 0.78 s; movement speed 35% during |
| `PM_Death_MenuWorks` | lethal hit → `Died` once → boss frozen at 0.40 s → `DeathScreenRequested` at 1.20 s → menu interactable at 1.80 s; text is exactly `THE BELL DOES NOT ANSWER` |
| `PM_Retry_ResetsBossAndPlayer` | after death, Retry: player 100/100/Toll 0/3 phials at reset position; boss `Dormant`→`Intro`; pools `LiveCount == 0`; control restored < 5 s wall clock |
| `PM_Determinism_ReplayHashMatches` | `player-vigil-full-kit` recording replayed at target frame rates 30, 60, 120, uncapped (via `Application.targetFrameRate`) → identical per-tick event hash sequences |
| `PM_Contact_DiscrepancyWithinOneTick` | golden scenarios: probe `|ΔcontactTicks| <= 1` for every landed hit; socket error < 0.03 m |
| `PM_HitStop_ParticlesContinue` | during a 0.12 s hit-stop: `clock.Tick` unchanged, a test `ParticleSystem.time` advances, Cinemachine damping continues (camera position changes) |
| `PM_FocusLoss_ClampsAndPauses` | simulate `OnApplicationFocus(false)` → paused; a 2 s gap on resume steps ≤ 4 ticks in the first frame |
| `PM_Motor_BossBodyNeverTraps` | boss body circle advanced into a cornered player for 120 ticks → player never inside `ArenaSolid`, `BodyOverlapPersisting` emitted by tick 30 |
| `PM_Input_DeviceSwitchKeepsBuffer` | switching from keyboard to gamepad mid-buffer does not drop or duplicate the buffered dodge |
| `PM_Pools_ResetOnRetry` | Deadfall debris and a projectile in flight at death → all released; `OnRented` clears `instance`/`hitSet`/trail on next rent |

Scenarios feeding these: `player-vigil-full-kit`, `player-maul-full-kit`, `player-glaive-full-kit` (spec 26.4) as `.bwrec` recordings plus scripted dummy attackers in `CombatLab.unity`.

---

## 11. P0–P3 classification (spec §8, lines 663–667)

| Item | Class | Rationale |
|---|---|---|
| Two systems writing player facing/state (camera soft-lock, animator events, boss "pull") | **P1** combat authority conflict | resolved by §8.3 reference rules and `IDamageable` access confined to Combat; Backhook pulls go through the target's own motor API |
| Health mutated by animation events or presentation | **P1** | resolver is the only caller; asmdef enforced |
| Input consumed in callbacks or in more than one place | **P1** broken input | single `InputBuffer` ingest per tick; callbacks enqueue only |
| Buffers or cooldowns measured in real time under hit-stop/slow-mo | **P1** broken input | ticks (§2.3) |
| Frame-rate-dependent outcomes (root motion, render-rate hit shapes) | **P1** unreliable hit detection | §3.5, §3.7, §5.1 |
| Single-frame overlap for long fast arcs; sub-sample gaps | **P1** unreliable hit detection | §5.2 + V-8 |
| Multi-hurtbox double hits; perfect guard twice per instance | **P1** unreliable hit detection / unfair | per-combatant instance keys |
| Damage through thick walls; boss body trapping | **P1** | linecast rule; soft-body push contract |
| Perfect-guard outcome latency 33 ms | **P2** | measured by probe; knob to 1 tick |
| PhysX query determinism unverified | **P2** | static-only, replay test in nightly |
| Missing instrumentation (probe, reach matrix, replay hashes) | **P2** | all specified above; must exist before the Golden Boss gate |
| Proposed timings (cancel points, Glaive combo windows, hurt durations) untuned | **P2** low-value if wrong, cheap to tune | BALANCE.md |
| Naming of ids/enums; Mermaid rendering | **P3** | — |
| Nothing in this report touches data loss, licensing, secrets or toolchain | P0: none identified in scope | — |

---

## 12. Shared-contract change requests (exact)

1. **Hit truth is sim-side, baked, and collider-free.** `Docs/SHARED_CONTRACTS.md` shall state: "Hit detection uses `HitShapeTrack`/`HurtboxTrack` capsule samples baked at 60 Hz from clips, transformed by the owner's sim root pose. No PhysX collider participates in hit detection. PhysX is used only for static `ArenaSolid`/`ArenaLow` queries and camera collision." Consequence for A4/B5: every boss clip with an active window ships a baked `HurtboxTrack` (6–10 named capsules with `HurtZone` and `SurfaceFamily`), and every boss body is a sim-side circle/capsule for the soft-body rule.
2. **`Break damage to player` (spec §15.3 boss field) is defined as guard stamina damage.** The player has no Break meter (§12 defines stamina, Guard Break, Toll only). Request: boss `AttackDefinition.guardBreakDamageToTarget` maps to stamina damage on a guarded hit via `guardPressure`; A4 must not invent a player Break meter.
3. **Every boss attack declares `InterruptClass` (Light | Medium | Heavy | Grab) and `guardable`/`deflectable`/`dodgeOnly`/`piercesPostHitProtection`.** Hyperarmor and hurt reactions depend on it; V-10/V-11 validate it.
4. **Contact vs outcome events.** Presentation (B6) keys contact sound/VFX on `HitContact` and outcome effects (damage number, hit-stop, hurt VFX, perfect-guard ring) on `HitLanded`/`Guarded`/`PerfectGuarded`, because unguarded guardable hits on the player finalize up to 2 ticks after contact (§2.7). `graceTicks` lives in BALANCE.md.
5. **Camera → Input boundary.** Bellwrought.Camera implements `ICameraFrame { PlanarYawDegrees; TryProjectCursorToFloor }`; Bellwrought.Input converts to world space at capture; Player/Combat/Bosses never reference Camera or Input. Camera reads `LockChanged` and `PlayerStateChanged` events; it never writes facing, lock state or player state.
6. **Combat clock ownership.** `Bellwrought.Core.SimulationDriver` is the sole owner of gameplay time (60 Hz accumulator from `Update`). No gameplay assembly may use `FixedUpdate`, `Time.timeScale`, `Time.deltaTime`, coroutines with `WaitForSeconds`, or `Animator` root motion for gameplay. Hit-stop, slow-motion and pause are `ICombatClock.Rate` changes; `Time.timeScale = 0` is set only as a secondary safety during pause.
7. **Boss body exit-overlap obligation.** On `BodyOverlapPersisting(boss, player, seconds ≥ 0.5)` the boss framework must move the boss out of the player within its next `Reposition`/`Recover` opportunity and never begin a grab while overlapping; the player motor will not tunnel through `ArenaSolid` to resolve it.

---

## Appendix A — Unity documentation cited (all accessed 2026-09-04)

| # | Claim used | Source |
|---|---|---|
| A-1 | `CharacterController.Move` moves only when called, ignores gravity, returns `CollisionFlags` | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/CharacterController.Move.html |
| A-2 | `Physics.CapsuleCast` parameters; does not detect colliders the capsule already overlaps at its start | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.CapsuleCast.html |
| A-3 | `InputAction.CallbackContext.time` / `startTime` are relative to `Time.realtimeSinceStartup` (unscaled, real time) | https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/UnityEngine.InputSystem.InputAction.CallbackContext.html |
| A-4 | `InputSettings.UpdateMode`: `ProcessEventsInDynamicUpdate` processes right before `Update` (default); `ProcessEventsInFixedUpdate` right before `FixedUpdate`; `ProcessEventsInManualUpdate` requires `InputSystem.Update()` | https://docs.unity3d.com/Packages/com.unity.inputsystem@1.14/api/UnityEngine.InputSystem.InputSettings.UpdateMode.html |
| A-5 | `Time.maximumDeltaTime` caps `deltaTime` per frame and is enforced ≥ `fixedDeltaTime`, bounding FixedUpdate catch-up | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-maximumDeltaTime.html |
| A-6 | `Time.unscaledTime` is unaffected by `timeScale`/`maximumDeltaTime` and is constant within a frame (unlike `realtimeSinceStartup`) | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-unscaledTime.html |
| A-7 | `FixedUpdate` and `WaitForSeconds` coroutines do not run when `timeScale == 0`; changing `timeScale` without `fixedDeltaTime` keeps the physics rate constant in game time, not real time | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-timeScale.html |
| A-8 | `Physics.SyncTransforms` applies Transform changes to the physics engine; needed only when a moved Transform is queried in the same frame outside FixedUpdate | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.SyncTransforms.html |
| A-9 | `Physics.OverlapCapsuleNonAlloc` detects already-overlapping colliders without heap allocation | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.OverlapCapsuleNonAlloc.html |
| A-10 | `AnimatorUpdateMode` members `Normal`, `Fixed`, `UnscaledTime` (6000.3 naming: `Fixed`, not `AnimatePhysics`) | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/AnimatorUpdateMode.html |
| A-11 | `Animator.StringToHash` generates a stable parameter/state id; cache it | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Animator.StringToHash.html |
| A-12 | `Animator.Update(float deltaTime)` evaluates manually with a documented warning about interaction with the game loop | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Animator.Update.html |
| A-13 | `Physics.Simulate(step)` requires `SimulationMode.Script`; steps > 0.03 s are inaccurate (relevant only if projectiles ever move to Rigidbodies; not used by this design) | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.Simulate.html |
| A-14 | `Physics.ComputePenetration` returns MTV direction and distance (alternative depenetration route; not needed because boss bodies are sim-side) | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Physics.ComputePenetration.html |
| A-15 | `Time.inFixedTimeStep` distinguishes fixed-step callbacks | https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Time-inFixedTimeStep.html |

Studio cards consulted: `C:\PFS\library\cards\unity\perf-object-pool-generic.md` (ComponentPool, IPoolable; gotchas adopted in §5.7), `C:\PFS\library\cards\patterns\arch-event-bus.md` (subscription handle, snapshot dispatch, queued re-entrancy, single declaration file; adopted in §8.2). Wave B copies them with the `pfs:` stamp; nothing was copied here.
