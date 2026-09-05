## Result
Pass

## Work completed
- Read in full: MASTER_PROMPT.txt §10 (966–1206), §11 (1208–1456), §12 (1458–1758), §13 intro + Weapon Arts, §13.4, §14.5–14.6, §15 (2343–2583), §16 (2585–2910), §17 (2912–3199), §18 (3201–3434), §19 (3436–3687), §20 (3689–3943), §21 (3945–4301), §22.1, §22.3, §23.2, §23.8–23.9, §24.5, §24.8, §25.6–25.7, §26 (5165–5402), §27.1–27.2, §3, §7.1–7.3, §8 Wave A/B/C briefs, §9.1. Read `C:\PFS\CLAUDE.md` (cascade) and `Docs/GOALS.md`.
- Designed the reusable boss framework (12 required states, interrupt classes, archetype modules), phase graph data model with overflow-proof thresholds, branch-freeze rule and log record, deterministic seeded weighted selection with pseudocode, Morrowfang P1/P2 ScriptableObject-ready rows, three-stage tracking, duo Commit Token lease semantics with schedule-time overlap enforcement, Behemoth hurtbox/collision/camera rules, projectile/mirror/floor-cue rules, per-boss risk tables, Avel input-reading audit, telemetry schema, practice hooks, EditMode/PlayMode test list mapped to §26.4 scenarios, P0–P3 classification, and exact shared-contract requests to A3.
- Verified four Unity API claims against official docs (URLs and access date in §15 of this report).

## Files changed
- `C:\PFS\projects\bellwrought\Docs\WaveA\A4_boss_systems_fairness_report.md` (created; this file)
- `C:\PFS\projects\bellwrought\Docs\WaveA\` (directory created; it did not exist)

## Commands run
- `git status --short --branch; git log --oneline -5` — exit 0; branch `main`, one commit `b0e455b`, clean tree (read-only)
- `wc -l Docs/MASTER_PROMPT.txt` — 6072 lines (LF count; matches the assignment's line references)
- `grep -nE '^(§|## |# )' Docs/MASTER_PROMPT.txt` — heading map; confirmed §10/§11/§15–§21/§26 start lines
- `find . -iname 'AGENTS.md' -o -iname 'CLAUDE.md'` — no repo-level AGENTS.md or CLAUDE.md exists yet (cascade file `C:\PFS\CLAUDE.md` read instead)
- `mkdir -p Docs/WaveA` — exit 0
- WebFetch ×5 (Unity docs) — all returned content; see §15
- No git write commands. No writes outside the owned file and its parent directory.

## Evidence
- Spec numbers in this report are quoted with section references; every number is either `spec` (verbatim from MASTER_PROMPT.txt) or `A4` (this report's proposal). All are starting values.
- Unity API claims: Unity.Mathematics.Random is a value-type RNG with non-zero uint seed (com.unity.mathematics@1.3 API); UnityEngine.Random is global static state (Random.InitState, 6000.3 docs); CinemachineTargetGroup has per-target Weight/Radius and Group Average position mode (com.unity.cinemachine@3.1 manual); OnAnimatorMove lets script own root-motion application via Animator.deltaPosition/deltaRotation (6000.3 docs); [UnityTest] runs as a coroutine in Play Mode and in EditorApplication.update in Edit Mode (com.unity.test-framework@1.4 manual). Accessed 2026-09-04.
- NOT verified: no Unity project or code exists in the repo yet (no `Assets/`), so nothing here is compiled or run; runtime mutability of CinemachineTargetGroup weights was not confirmed from the fetched manual page (marked as such in §8); the exact shapes of A3's interfaces are assumed from §10.2 names only.

## Remaining risks
- P1: A3's `IDamageable`/`IAttackSource` contracts may not carry the return values and per-instance semantics the boss side needs (see §14). If not reconciled, phase-floor clamps and evade-consumed debris cannot be honored honestly.
- P1: §18.7 "Dying Orchard … nonrepeating for 20 seconds" conflicts with the general "finite, once" culmination rule; modeled as data (`repeatPolicy`) so either reading is a row change, but the root must pick one.
- P2: several timing values (tells, cooldowns, bands, weights) are A4 proposals with no capture evidence; they exist so the Golden Boss can be built and tuned, not as truth.
- P3: Odran "12% health" for The Last Toll is read as 12% of total (259 HP); phase-local reading (70 HP) would be a one-row change.

## Shared-contract change requested
See §14 for the exact text of nine requests (CR-1 … CR-9) to A3 / root reconciliation. Summary: (CR-1) `IDamageable.ApplyDamage` returns applied health/Break so boss-side clamps are authoritative for stats and Toll; (CR-2) `IAttackSource` allows one attack asset to own N attack-instance IDs (multi-step branches, ring pairs, out/return throws); (CR-3) resolver exposes `MarkInstanceEvaded(instanceId)` when player i-frames overlap an active volume, so later volumes of that instance (debris, second ring) cannot hit; (CR-4) a read-only committed-state player observable with no reachable input buffer, and asmdef isolation (`Bellwrought.Bosses` must not reference `Bellwrought.Input`); (CR-5) `ICombatClock` semantics (sim seconds, tick, pauses during hit-stop and pause, immune to `Time.timeScale`); (CR-6) `IAttackSource` fields `PerfectGuardBreakDamage`, `GuardPierceFraction`, `DeflectableBy` (None | PerfectGuard | VigilArtOnly); (CR-7) `IBossEncounter`, `IBossPhase`, `IPracticeScenario` are boss-owned interfaces (A4/B5 author), A3 consumes only `IBossEncounter.Team` and `IDamageable`; (CR-8) camera exposes `ICameraFrameQuery.IsInSafeFrame(worldPos, margin)` and `RequestReframe(cueId)`; (CR-9) presentation event struct carries `attackId`, `cueId`, `worldPos`, `accessibilityTag`.

---

# A4 — Boss Systems and Fairness Architecture (BELLWROUGHT)

Wave A, read-only. Design only; no implementation. Namespace `Bellwrought`, folder `Assets/Bellwrought/Scripts/Bosses/` (framework) and `Assets/Bellwrought/Bosses/<BossId>/` (per-boss, Wave C ownership per §8).

## 0. Conventions used in this report

- `spec` = number quoted verbatim from `Docs/MASTER_PROMPT.txt` (section given). `A4` = proposal by this report. Every number in this report is a **starting value** (§12.2, §13 "initial targets").
- Time is combat-clock seconds (`ICombatClock`), never wall time and never frame counts (§10.4).
- Distance = horizontal distance between boss pivot and player capsule center, in meters. Angle = signed bearing of the player measured from the boss forward, degrees, positive to the boss's left; bands are absolute unless marked `signed`.
- IDs are lowercase dotted: `morrowfang.p1.bell_jaw_snap`. Phase index is 1-based to match the spec prose.
- Punish classes: `None`, `Light` (one light), `Medium` (2–3 lights or one neutral heavy), `Heavy` (charged heavy or one Weapon Art part), `Major` (Weapon Art / multiple heavies; Break-class windows).
- Interrupt classes: `Death` (always), `Break` (meter full), `Impact` (wall/tree/guard-meter break: environment or boss resource), `DamageCancel` (only in authored windows), `InvalidPath` (authored path invalid at runtime). Nothing else interrupts a boss. Player dodge/heal/attack inputs never interrupt or alter a branch (§10.7, §15.4).

## 1. Reusable boss framework

### 1.1 Composition

One `BossEncounter` MonoBehaviour per boss body (two for the duo) hosting:

- `BossStateMachine` — the 12 required states (§10.7), identical for all bosses.
- `BossBrain` — pure selection function over an immutable `SelectionSnapshot` and a seeded RNG (§4). No scene references; unit-testable in EditMode.
- `BossMotor` — displacement from authored curves and locked directions; variants `QuadrupedMotor`, `HumanoidMotor`, `LargeBodyMotor`, `CasterMotor` behind `IBossMotor` (§6).
- `BossHealth : IDamageable, IBreakable` — the single authority for boss HP, Break, phase floors (§2.4), invulnerability windows.
- `HurtboxSet` — 1..N hurtboxes with per-hurtbox armor/multipliers/exposure (§8).
- Optional modules, attached by data, not by subclassing: `GuardMeterModule` (Avel, Odran), `ArmorShellModule` (Veyr glass armor, Behemoth leg armor), `DuoCoordinator` (Orra/Pell, one shared instance), `PatternCaster` (Veyr, Odran fragments, Morrowfang rings/shards, Behemoth Crown Cast), `MirrorTransitModule` (Veyr), `ArenaInteractionModule` (Behemoth trees, Avel Falling Balance, Morrowfang arch).
- `BossTelemetry` — development-only writer (§11). `BossPracticeHooks : IPracticeScenario` (§12).

Same framework, five archetypes:

| Archetype | Boss | What differs | What is identical |
|---|---|---|---|
| Quadruped | Morrowfang | `QuadrupedMotor` (launch/flight/landing slide, arc runs), chain visual, ring/shard `PatternCaster` in P2 | states, brain, branch freeze, phase graph, Break, practice hooks |
| Humanoid duelist with guard meter | Avel, Odran | `GuardMeterModule` (Bell Guard / Royal Guard / Last Guard as pool entries whose Attack state is a stance; reaction branch armed at selection), combo branches with authored gaps | same |
| Large body, armor + weak points | Behemoth | `HurtboxSet` with leg armor and exposure-gated crown/shoulder, `LargeBodyMotor` pin-prevention, `ArenaInteractionModule` trees, camera group weighting | same |
| Duo with tokens | Orra, Pell | two `BossEncounter`s + one `DuoCoordinator` owning the Commit Token, reservation timeline, survivor transition | same |
| Projectile/mirror caster | Veyr | `PatternCaster` with peak budget, `MirrorTransitModule`, `ArmorShellModule` glass armor | same |

### 1.2 States: ownership, entry, exit, interruptibility

| State | Owns | Entry | Exit | Interruptible by |
|---|---|---|---|---|
| `Dormant` | nothing hostile; boss at staging point (`ArenaProfile.bossIntroStagingPoint`); hurtboxes disabled; HUD hidden | scene load / practice reset | `IBossEncounter.Begin()` from encounter flow (player crossed arena threshold) | none |
| `Intro` | intro clip + camera `ArenaIntro`; boss invulnerable; no Toll (§12.8) | from Dormant | clip end, or skip after first view (§15.8 wording applied to intro) | none (skip is player UI, not damage) |
| `Acquire` | decision ticks every 0.10 s (A4); turning toward target at `acquireTurnRate`; neutral timer for anti-idle | from Intro, Reposition, Recover, PhaseTransition | branch selected → `Telegraph`; no candidate → `Reposition`; Break → `Stagger` | Break, Death |
| `Reposition` | motor goal (approach / retreat / circle / to-band) from `PhaseDefinition.repositionPolicy`; re-evaluates candidates each tick; max 1.2 s (A4) then back to Acquire | from Acquire | candidate eligible, timeout, Break, Death | Break, Death, DamageCancel only for Avel Processional Step / Odran Red Mantle Step where authored (`damageCancelWindows`) |
| `Telegraph` | tell clip from `BossAttackDefinition.tell`; cue emission (audio, floor cue, accessibility); tracking stage Acquisition→Commitment; **branch is already frozen** | from Acquire (after `BranchRecord` written) | tell end (fixed per asset) → `Attack` | Death, Break, Impact (guard-meter break only for stance entries), InvalidPath |
| `Attack` | active hit windows (attack-instance IDs), motor displacement, projectile spawns; steps of a multi-step branch iterate here with authored gaps | from Telegraph, or from Attack (next step) | last step ends → `Recover`; wall/tree impact → `Stagger(Impact)`; `pendingTransition` still finishes the step first (§16.6 "current attack completes") | Death, Break, Impact; **never player input** |
| `Recover` | recovery pose ≥ animation truth (§15.6); punish class exposed to telemetry; `recoveryVulnerability` multipliers (e.g. Collar Toll head/shoulder Break) | from Attack, Stagger (non-Break), RiposteWindow | recovery end → `Acquire`, or → `PhaseTransition` if `pendingTransition` | Break, Death |
| `PhaseTransition` | transition sequence 2–7 s (§15.8); boss invulnerable; no player damage; camera `BossTransition`; buffered-action handling (§2.3); `IBossPhase.Enter()` of next phase | from Recover when `pendingTransition` | sequence end or skip (after first view) → control return → ≥ 0.5 s (A4) neutral → `Acquire` | none (Death impossible: invulnerable; Break impossible §12.7) |
| `Stagger` | bespoke stagger clip; kind ∈ {Break, Impact, GuardBroken, ArmorBreak}; cancels active hitboxes and pending steps; writes `Cancel` record | from any damage-accepting state | Break kind → `RiposteWindow`; other kinds → `Recover` | Death only (no chain-Break §12.7) |
| `RiposteWindow` | punish hold: Morrowfang 2.4 s, Avel 2.2 s, Behemoth 3.0 s, Veyr 2.35 s (spec); Orra 2.0 s, Pell 2.6 s, Odran 2.3 s (A4, within 2.0–3.5 s §12.7); weak-point multipliers (Morrowfang head/shoulder 1.15× first 1.4 s; Veyr torso seam 1.2×) | from Stagger(Break) | window end → `Recover` (get-up, ≥ animation truth); Break meter reset to 0 and recovery-delay timer armed | Death only |
| `Death` | one authoritative lethal event; cancel all hitboxes/projectiles owned by this boss; death clip; duo: partner → `PhaseTransition(grief)` | from any damage-accepting state when HP ≤ 0 and no phase floor remains | clip end → `EncounterComplete` | none |
| `EncounterComplete` | victory flow hand-off; records (`practice` flag suppresses clear credit); pools released | from Death (last living boss) | scene flow | none |

Rules that hold in every state:
- Hurtboxes accept damage only in `Acquire, Reposition, Telegraph, Attack, Recover, Stagger, RiposteWindow`. `Intro, PhaseTransition, Death, EncounterComplete, Dormant` return `applied = 0` (CR-1).
- State objects are allocated once at encounter construction (§27.2 "no boss state allocation each transition"); transitions swap references.
- Every transition emits a presentation event (`IPresentationEventSource`) and a telemetry row (§11). UI/audio/VFX/camera never mutate boss truth (§10.1).

### 1.3 State diagram

```mermaid
stateDiagram-v2
    [*] --> Dormant
    Dormant --> Intro : IBossEncounter.Begin()
    Intro --> Acquire : intro end / skip (after first view)
    Acquire --> Telegraph : branch selected, BranchRecord written
    Acquire --> Reposition : no eligible candidate
    Reposition --> Acquire : candidate eligible / 1.2 s timeout
    Telegraph --> Attack : tell end (fixed per asset)
    Attack --> Attack : next authored step (Rake-Bite, Twin Pounce, Procession Cleave...)
    Attack --> Recover : last step ends (hit or miss)
    Attack --> Stagger : Impact (wall / tree) or Break
    Telegraph --> Stagger : Break / GuardBroken / InvalidPath
    Acquire --> Stagger : Break
    Reposition --> Stagger : Break
    Recover --> Stagger : Break
    Stagger --> RiposteWindow : kind == Break
    Stagger --> Recover : kind in {Impact, GuardBroken, ArmorBreak}
    RiposteWindow --> Recover : punish window end (2.0-3.5 s)
    Recover --> Acquire : recovery end (>= animation truth), no pending transition
    Recover --> PhaseTransition : pendingTransition (HP floored at threshold)
    PhaseTransition --> Acquire : control returned, >= 0.5 s before next tell
    Acquire --> Death : HP <= 0
    Telegraph --> Death : HP <= 0
    Attack --> Death : HP <= 0
    Recover --> Death : HP <= 0
    Stagger --> Death : HP <= 0
    RiposteWindow --> Death : HP <= 0
    Reposition --> Death : HP <= 0
    Death --> EncounterComplete : death clip end (duo: last survivor only)
    EncounterComplete --> [*]
```

Not drawn: duo survivor `PhaseTransition(grief)` entered from any state when the partner dies (§7.6).

### 1.4 Class / asset diagram

```mermaid
classDiagram
    class BossDefinition {
      +string bossId
      +BossArchetype archetype
      +float maxHealth
      +BreakProfile breakProfile
      +PhaseDefinition[] phases
      +HurtboxSet hurtboxes
      +MotorProfile motor
      +ArenaProfile arena
      +CameraProfile camera
      +PracticeHooks practice
      +DuoProfile duo
      +DifficultyModifiers[] modeOverrides
    }
    class PhaseDefinition {
      +int index
      +PhaseEntry entry
      +BossAttackDefinition[] attackPool
      +SelectionRule[] rules
      +RepositionPolicy reposition
      +float maxNeutralSeconds
      +string idleBreakerAttackId
      +TransitionSequence transitionOut
      +CulminationRule culmination
      +BreakPolicy breakOnEnter
      +float acquireTurnRateScale
      +string[] ordealExtraBranchIds
    }
    class PhaseEntry {
      +float hpFractionOfTotal
      +float hpAbsolute
      +string armorHurtboxId
      +bool armorDestroyedTriggers
      +DuoEntry duoCondition
    }
    class BossAttackDefinition {
      +string attackId
      +AttackFamily family
      +AttackStep[] steps
      +TrackingProfile tracking
      +MotionProfile motion
      +DistanceBand distance
      +AngleBand angle
      +float cooldown
      +string antiRepeatGroup
      +bool noConsecutive
      +string[] forbiddenPredecessors
      +string[] forbiddenSuccessors
      +float baseWeight
      +WeightModifier[] modifiers
      +ResourceRequirement[] requires
      +bool requiresCommitToken
      +bool requiresBossInSafeFrame
      +ArenaSpaceRequirement space
      +float recovery
      +float recoveryAnimationTruth
      +PunishClass punish
      +CueSet cues
      +string[] qaTags
    }
    class AttackStep {
      +string stepId
      +AnimationClipRef clip
      +float tellStart
      +float tellEnd
      +ActiveWindow[] activeWindows
      +HitVolume[] volumes
      +float healthDamage
      +float guardPressure
      +float breakDamageToPlayer
      +DeflectableBy deflectable
      +bool guardable
      +float guardPierceFraction
      +float perfectGuardBreakDamage
      +ProjectileSpawn[] spawns
      +float gapBefore
      +StepCondition condition
      +DamageClass damageClass
    }
    class AttackBranch {
      +string branchId
      +string rootAttackId
      +int[] stepOrder
      +float selectionClock
      +uint rngStateBefore
    }
    class SelectionRule {
      +RuleKind kind
      +string[] attackIds
      +float parameter
    }
    class TokenLease {
      +string holderId
      +float leaseStart
      +float expectedEnd
      +string branchId
      +float handoffCueAt
    }
    class HurtboxSet {
      +Hurtbox[] hurtboxes
    }
    class Hurtbox {
      +string hurtboxId
      +float healthMultiplier
      +float breakMultiplier
      +float armor
      +bool armorResetsOnPhase
      +ExposureRule exposure
      +bool countsForOneHitRule
    }
    class ArenaProfile {
      +Bounds combatFloor
      +Vector3 visualNorth
      +Vector3 entrance
      +Vector3 bossIntroStagingPoint
      +Vector3 deathStagingPoint
      +Vector3 practiceResetPosition
      +Vector3[] lockPoints
      +Vector3[] hazardAnchors
      +Vector3[] capturePositions
      +Bounds cameraBounds
      +InteractiveProp[] props
    }
    class CameraProfile {
      +float zoomMin
      +float zoomMax
      +TargetWeightByState[] groupWeights
      +float lockPointSmoothing
      +bool allowsReframeForTransit
      +float reframeLead
    }
    class PracticeHooks {
      +string[] forceableAttackIds
      +PhaseCheckpoint[] checkpoints
      +StandardResources resources
      +float resetBudgetSeconds
    }
    BossDefinition "1" --> "1..*" PhaseDefinition
    PhaseDefinition "1" --> "1..*" BossAttackDefinition
    BossAttackDefinition "1" --> "1..*" AttackStep
    BossAttackDefinition ..> AttackBranch : instantiated at selection
    PhaseDefinition "1" --> "*" SelectionRule
    BossDefinition --> HurtboxSet
    HurtboxSet --> Hurtbox
    BossDefinition --> ArenaProfile
    BossDefinition --> CameraProfile
    BossDefinition --> PracticeHooks
    BossDefinition ..> TokenLease : duo only
```

All `*Definition`/`*Profile` types are ScriptableObjects holding immutable authored data (§10.8). `AttackBranch`, `TokenLease`, `BranchRecord` are runtime structs/classes pooled per encounter. Validation (EditMode, §13): every `AttackStep.clip` duration ≥ last event time; renamed/shortened clips fail validation (§10.3).

## 2. Phase graph data model

### 2.1 Entry thresholds

`PhaseEntry` supports three trigger kinds; the first satisfied one wins and is logged:

| Boss | Phase 2 entry (spec) | Absolute HP at entry | Phase 3 entry | Culmination (spec, % of total HP) | Culmination absolute HP |
|---|---|---|---|---|---|
| Morrowfang (1,180 HP) | 55% health (§16.4) | 649 | — | First Toll Frenzy below 18% (§16.7) | ≤ 212 |
| Avel (1,290) | 50% (§17.4) | 645 | — | Last Measure below 16% (§17.7) | ≤ 206 |
| Behemoth (1,620) | 58% (§18.4) | 939 | — | Dying Orchard below 20% (§18.7) | ≤ 324 |
| Orra 820 / Pell 900 | either reaches 50% or combined reaches 55% (§19.4) | 410 / 450, or combined 946 | survivor phase on partner death (§19.10) | Shared Guard "low combined health only" (§19.7): A4 combined ≤ 30% = 516 | — |
| Veyr (1,480) | glass armor destroyed **or** 58% health (§20.4) | armor 240 → 0, or 858 | — | Final Verse below 17% (§20.9) | ≤ 251 |
| Odran (2,160 total; pools 760/820/580 §21.4) | "at 760 damage" (§21.6) | 1,400 | P3 at 580 remaining (pool exhaustion) | King's Refusal below 25% of Phase Two health (§21.7) → phase-local 205 → absolute < 785; The Last Toll at 12% health (§21.9) read as total → ≤ 259 (A4 interpretation, see Remaining risks) | 785 / 259 |

Odran's single health bar shows notches at 1,400 and 580 (§21.4 "one boss health bar with visible phase notches"). Per-phase Break pools 240 / 300 / 190 (spec); `breakOnEnter = Reset` for Odran (§21.8 "Break resets"), `Preserve` for every other boss (A4; §12.7 only forbids Break during transition, not carry-over).

### 2.2 Phase content

`PhaseDefinition.attackPool` lists the phase's eligible attack IDs. Phase Two pools are authored explicitly — not "Phase One plus additions" by inheritance — so a designer can see the whole pool in one asset and `Broken Toll` can replace `Collar Toll` without a runtime override. Transformations that are not new attacks (Morrowfang's faster direction changes) are phase parameters (`acquireTurnRateScale = 1.25`, A4), never animation-speed multipliers (§16.6 "Do not simply speed every animation").

### 2.3 Transition sequences

`TransitionSequence { clipOrTimeline; durationFirstView ∈ [2,7] s (§15.8); skipAfterFirstView = true; skipEarliest = 2.0 s (§16.6 "later views skippable after two seconds"); cameraMode = BossTransition; controlLockStart; controlReturn; nextTellEarliest = controlReturn + 0.5 s (A4); arenaStateChange[] }`.

Guarantees enforced by `PhaseTransition` state code, not by the sequence author:
1. **No damage to the player**: all boss-owned hitboxes/projectiles are cancelled at state entry; `PatternCaster` refuses spawns; `DuoCoordinator` refuses leases.
2. **Resource retention**: the state reads nothing from the player and writes nothing; HP, stamina, Toll, phials are untouched. Assertion test: player resources equal before/after (§13).
3. **Buffered-action handling**: at `controlLockStart` the encounter raises `PresentationEvent.ControlLock`; A3's input authority is asked (CR-4) to *hold* the buffer, not flush it, and to *expire* any buffered action older than the normal buffer window at `controlReturn` so a dodge pressed 4 s ago does not fire (§15.8 "not consume a buffered action accidentally"). The boss never touches the buffer.
4. **Control before tell**: the first `Telegraph` cannot start before `controlReturn + 0.5 s`; the state machine clamps `Acquire` entry.
5. **First view ≤ 6 s (Morrowfang §16.6), < 5 s (Avel §17.6), < 7 s (Behemoth §18.6), < 6 s (Veyr §20.8), < 6 s / < 5 s (Odran §21.6, §21.8)** — asset validator checks `durationFirstView` per boss row.
6. **No scene reload**; arena state changes are `ArenaInteractionModule` commands (crack arch, break balance, open root lanes, drop mirror, move fragments).
7. **Replayable in Practice** (§15.8): `IPracticeScenario.SetPhase(n)` plays the transition into phase n when `playTransition = true`.

### 2.4 Threshold lock: damage overflow cannot skip a phase

Enforced in `BossHealth.ApplyDamage` (the only HP writer):

```
ApplyDamage(packet):
  if state ∉ damageAccepting: return Result(applied=0, reason=Invulnerable)
  floor = currentPhase.nextEntryAbsoluteHp   // 0 for the last phase
  if thresholdLocked: return Result(applied=0, reason=ThresholdLocked)
  requested = packet.health * hurtbox.healthMultiplier
  applied = min(requested, hp - floor)
  hp -= applied
  if hp == floor and floor > 0:
      thresholdLocked = true; pendingTransition = true
      breakIntakeLocked = true
      emit(PresentationEvent.PhaseThresholdReached)
  return Result(applied, overflowDiscarded = requested - applied, reason=Ok)
```

- Odran pools are exactly this with floors 1,400 and 580; a 104-damage Funeral Drop at 1,420 HP applies 20 (§21.10 "Funeral Drop must not skip phase transition health gating").
- While `thresholdLocked`, the current `Attack` step finishes (§16.6), `Recover` runs at `recoveryAnimationTruth` (no hold extension), then `PhaseTransition`. Hits during this tail register contact VFX/audio and return `applied=0, reason=ThresholdLocked`; the resolver decides Toll from the result (CR-1). The tail is bounded by the longest remaining active+recovery (< 2 s for every authored attack).
- Break intake is frozen during the tail so a Break cannot fire into a floored health pool (would be a hollow punish); the accrued meter is preserved or reset per `breakOnEnter`.
- Death is only possible when `floor == 0`.
- Duo: floors are per body; the shared transition condition is evaluated by `DuoCoordinator` after each `ApplyDamage` on either body; when it fires, both bodies get `thresholdLocked` and both enter `PhaseTransition` together ("One Eulogy").
- Veyr: `armorDestroyedTriggers = true` — `ArmorShellModule` reaching 0 sets `pendingTransition` without a health floor (health continues to apply until the transition begins, but the tail rule still finishes the current step first).

### 2.5 Culmination sequences

`CulminationRule { thresholdAbsoluteHp; branchId; repeatPolicy: Once | Cooldown(seconds); priority = Forced }`. When HP ≤ threshold and the boss enters `Acquire`, the brain returns the culmination branch regardless of weights (still subject to `requiresBossInSafeFrame` and arena space; if blocked, `Reposition` then retry). Rows: Morrowfang `first_toll_frenzy` Once; Avel `last_measure` Once ("at most once per attempt" §17.7); Behemoth `dying_orchard` Cooldown(20 s) (§18.7 verbatim "nonrepeating for 20 seconds"; root to confirm vs "once"); Veyr `final_verse` Once (§20.9); Odran `kings_refusal` Once (P2), `the_last_toll` Once (P3, §21.9). Vow of the Last Bell (§22.3) is `thresholdAbsoluteHp` override = 580 for `the_last_toll`, tell unchanged.

## 3. Attack branch = full sequence selected before the tell

### 3.1 Data model

A `BossAttackDefinition` is a branch: an ordered `AttackStep[]` with authored gaps. Single attacks are one-step branches. Examples (all steps and gaps fixed in data at selection):

| Branch id | Steps (gapBefore) | Selection-time decisions | Cue that reveals the branch at tell |
|---|---|---|---|
| `morrowfang.p1.rake_bite_delay` | Foreclaw Rake → (0.34 s spec) → Bell-Jaw Snap from opposite side | rake side (toward player side at selection) | two-click collar (§16.5) |
| `morrowfang.p2.twin_pounce` | Chain Pounce → land beyond → pivot → Chain Pounce 2 (own compression tell 0.55 s A4) | both pounces; second direction resolved at its own lock point (0.15 s before launch) from the *committed* player position — not a reselection | two-bell cue (§16.7) |
| `morrowfang.p2.first_toll_frenzy` | Rake → opposite Rake → delayed Bite → backward retreat → [Shoulder Rush if `StepCondition.playerInBand(6–14 m)` at retreat end] | whole list | frenzy cue (A4: triple collar click + sustained low bell) |
| `avel.p1.third_measure_a` / `avel.p1.third_measure_b` | First Measure → (0.24 s spec) Second Measure → (delay 0.46 s or 0.54 s, fixed per asset §17.5) Third Measure | which of two assets | distinct cue per asset (A4: A = spine tap + sash left; B = spine tap + sash right) |
| `avel.p2.broken_measure_reverse` / `avel.p2.broken_measure_overhead` | two-handed diagonal → immediate reverse **or** delayed overhead | which asset | opening shoulder position and sash motion (§17.7) |
| `avel.p2.procession_cleave` | three cuts advancing ≈ 5.5 m with fixed direction changes (§17.7) | direction of each step relative to the *locked* start direction | processional foot rhythm |
| `avel.p1.bell_guard` | stance 0.8–1.3 s (§17.5) with `GuardMeterModule`; reaction step `measured_rebuttal` **armed** or **not** at selection (RNG); fires only after an actual blocked eligible hit (§17.5) | armed flag, stance duration | guard bell rise |
| `behemoth.p2.dying_orchard` | Twin Stomp → Root Bellow → slow Orchard Charge → extended exhausted recovery (§18.7) | whole list | — |
| `pair.coordinated.passing_wake` | Pell shield hold + Orra wide path + Funeral Run from side (§19.7) | both bodies' steps; token held jointly | handoff motif |
| `odran.p2.broken_procession` | sword cut → chain arc → shoulder strike → long recovery (§21.7) | whole list | — |
| `odran.p3.empty_throne` | two-handed cut → delayed reverse → [optional thrust by foot position, fixed at selection] (§21.9) | whether thrust included | foot position shows it (§21.9) |

`StepCondition` is the only permitted runtime branching inside a branch, and it may read only the committed snapshot at a fixed authored moment (e.g. retreat end). It is used for exactly the cases the spec authorizes with "only if" language (First Toll Frenzy §16.7, Shoulder Rush "only if player remains at midrange"; Twin Pounce "may perform a second" is modeled as two branches `twin_pounce` and `chain_pounce` instead, because §16.7 says "second is selected at sequence start").

### 3.2 Branch freeze rule

- The brain returns `(branchId, rngStateAfter)`; the state machine writes a `BranchRecord` **before** entering `Telegraph`.
- From `Telegraph` entry to `Recover` exit, `currentBranch` is read-only. There is no API on `BossStateMachine` to replace it; the only exits are `Stagger` (Break/Impact/GuardBroken/ArmorBreak), `Death`, `InvalidPath`, each of which writes `Cancel{reason}` into the same record.
- Player inputs (dodge, heal, attack, guard, lock) are not observable by the brain after selection (§4.4) and there is no decision tick outside `Acquire`/`Reposition`.
- Tracking (§6) adjusts *facing and locked direction within authored caps*; it never changes the branch, the step list, or the timing.
- Multi-step cues are emitted at tell start (§16.5 two-click, §16.7 two-bell) so the player is informed of the whole branch at the moment it becomes unchangeable.

### 3.3 Development log record

```
BranchRecord {
  attemptId, bossId, phaseIndex,
  branchId, rootAttackId,
  selectionTick (ulong), selectionClock (double s),
  rngStateBefore (uint), rngDraw (float), 
  snapshotHash (uint64; hash of SelectionSnapshot fields),
  distanceAtSelection (m), angleAtSelection (deg), playerStateAtSelection,
  tellStartClock, activeStartClock[] (one per step), recoverStartClock,
  cancel? { reason: DamageStagger | Break | Death | InvalidPath | ImpactWall | ImpactTree | GuardBroken, clock, stepIndex },
  outcome[] per attack instance (see §11)
}
```

Written as JSON Lines to `Logs/boss/<attemptId>.jsonl` in development builds; not shipped (§26.3 "Do not ship debug overlays in release").

## 4. Deterministic weighted selection

### 4.1 Seed and RNG

- RNG type: `Unity.Mathematics.Random` (value type, own state, `new Random(uint seed)` with non-zero seed) — **never** `UnityEngine.Random`, whose state is global and shared with other systems (§15 citations 1–2).
- Two streams per encounter attempt, both derived from one recorded `attemptSeed`: `rngSelection = Random.CreateFromIndex(attemptSeed)`, `rngCosmetic = Random.CreateFromIndex(attemptSeed ^ 0x9E3779B9)`. Idle variation, pitch randomization and other cosmetics use `rngCosmetic` so they cannot perturb selection.
- `attemptSeed` = user/scenario-supplied if present (Practice, §26.4 scenarios, `same-seed retest` §7.3), else `hash(bossId, weaponId, mode, attemptIndex, wallClockAtEntry)`; forced to non-zero. Recorded in the attempt header (§11) and in local records (§22.3 "seed" in results).
- Exactly one `NextFloat()` is consumed per selection; `rngStateBefore` is logged so any selection is reproducible offline from `(rngStateBefore, snapshot, data)`.
- Duo: one coordinator stream for token decisions plus one selection stream per body, all derived from `attemptSeed`.

### 4.2 Snapshot (the only input the brain sees)

```
struct SelectionSnapshot {   // built by BossPerception in Acquire/Reposition ticks; immutable; no references
  double clock; ulong tick; int phaseIndex;
  float3 bossPos, bossForward; float3 playerPos, playerForward, playerVelocity;
  float distance; float signedAngle;                   // derived
  ArenaPosition arena;                                 // Center | Mid | Edge, nearestEdgeNormal, distToEdge
  float freeRunwayForward, freeRunwayBehind;           // m, from ArenaProfile geometry
  bool lineOfSight; bool bossInSafeFrame; bool playerInSafeFrame;
  PlayerCommittedState playerState;                    // Idle|Moving|Attacking|Guarding|Dodging|Healing|Downed|GuardBroken
  double playerStateEnteredAt;                         // clock when the committed state began (heal anim start, etc.)
  int guardStreak; double lastGuardAt;                 // count of guard activations in last 4 s (evidence)
  float retreatDistanceLast1_5s; double timeInCloseRange;
  RecentAction[6] history;                             // completed player actions with clocks (past only)
  string lastAttackId, prevAttackId; double lastAttackEndedAt; double neutralSeconds;
  CooldownView cooldowns;                              // remaining seconds per attack id
  BossResources res;                                   // guardMeter, armorShell, weightAtHand, legArmor[], exposures
  DuoView duo;                                         // holder, leaseEnd, reservations[], graceUntil, partnerState
  int projectilesLive, projectileBudgetFree;
}
```

There is **no field** referencing the input buffer, `InputAction`, or any `Bellwrought.Input` type. `playerState` is the player's *committed* state machine state (A3 authority); `Healing` becomes true when the heal animation starts (§12.10 application at 0.78 s is later), never on button press.

### 4.3 Pseudocode

```
Select(snapshot s, PhaseDefinition p, ref Random rng) -> SelectionResult
  // 0. forced paths
  if p.culmination != null and s.hp <= p.culmination.threshold and culminationAllowed(p): 
      return Forced(p.culmination.branchId, reason=Culmination)
  if s.duo != null and s.clock < s.duo.graceUntil: 
      return Support(p, s, ref rng)                       // Break-of-partner grace (§7.5)

  // 1. hard filters (any failure removes the candidate; every rejection reason is logged)
  C = []
  for a in p.attackPool (in asset order):                 // asset order fixes tie-break
      if s.cooldowns[a.id] > 0 and not idleRelaxed(a, s, p):           reject(Cooldown)
      if not a.distance.Contains(s.distance):                          reject(Distance)
      if not a.angle.Contains(s.signedAngle):                          reject(Angle)
      if a.noConsecutive and a.group == group(s.lastAttackId):         reject(NoConsecutive)
      if s.lastAttackId in a.forbiddenPredecessors:                    reject(ForbiddenPredecessor)
      if a.id in forbiddenSuccessorsOf(s.lastAttackId):                reject(ForbiddenSuccessor)
      if not a.space.Fits(s):                                          reject(ArenaSpace)   // landing/arc/runway inside floor with margin
      if a.requiresLineOfSight and not s.lineOfSight:                  reject(LineOfSight)
      if a.requiresBossInSafeFrame and not s.bossInSafeFrame:          reject(CameraVisibility)
      if not a.requires.SatisfiedBy(s.res):                            reject(Resource)     // guard meter, weight at hand, armor
      if a.requiresCommitToken and not tokenGrantable(a, s.duo):       reject(Token)        // incl. reservation overlap (§7.3)
      if a.projectileCount > s.projectileBudgetFree:                   reject(ProjectileBudget)
      if a.healPunishOnly and not healPunishEligible(s):               reject(HealNotVisible)
      C.add(a)

  if C.empty: return Reposition(p.reposition.For(s))

  // 2. weights (multiplicative; all factors are data on the attack or phase)
  for a in C:
      w = a.baseWeight
      w *= a.distance.FitCurve(s.distance)                 // 1.0 inside core band, tapering to 0.5 at band edges (A4)
      if a.group == group(s.lastAttackId): w *= 0.35        // soft anti-repeat (A4)
      if a.id == s.lastAttackId or a.id == s.prevAttackId: w *= 0.5   // previous two (spec §10.7 input) (A4 factor)
      if healPunishEligible(s) and a.tags.has(HealPunish): w *= 3.0   // (A4)
      if s.guardStreak >= 2 and a.tags.has(GuardPressure): w *= 1.8   // "guarded repeatedly in the recent past" §15.4 (A4)
      if s.retreatDistanceLast1_5s >= 3.0 and a.tags.has(AntiRetreat): w *= 1.5   // (A4)
      if s.timeInCloseRange >= 2.5 and a.tags.has(AntiHugging): w *= 1.6          // (A4)
      if s.neutralSeconds > p.maxNeutralSeconds and a.tags.has(GapCloser|RangedPressure): w *= 2.5  // anti-idle (A4)
      for m in a.modifiers: w *= m.Evaluate(s)             // boss-specific authored modifiers
      w = max(w, 0)
      weights[a] = w

  total = sum(weights); if total <= 0: return Reposition(p.reposition.For(s))

  // 3. deterministic roulette; asset order is the tie-break
  draw = rng.NextFloat() * total          // exactly one draw
  acc = 0
  for a in C (asset order): acc += weights[a]; if draw < acc: return Branch(a.id, weights, draw)
  return Branch(C.last.id, weights, draw)  // floating-point guard

idleRelaxed(a, s, p): s.neutralSeconds > p.maxNeutralSeconds and a.tags.has(GapCloser|RangedPressure) 
                      and s.cooldowns[a.id] <= 0.5 * a.cooldown       // never relaxes noConsecutive/forbidden rules
anti-idle hard stop: if s.neutralSeconds > 1.5 * p.maxNeutralSeconds: return Forced(p.idleBreakerAttackId) if it passes hard filters, else Reposition(Approach)
healPunishEligible(s): s.playerState == Healing and 0.10 <= s.clock - s.playerStateEnteredAt <= 1.15   // window begins one readable beat after the drink animation starts (A4 0.10 s), ends at use duration 1.15 s (spec §12.10)
```

Decision ticks: on `Acquire` entry and every 0.10 s (A4) thereafter; also every tick during `Reposition`. Minimum neutral gap after `Recover` before a new `Telegraph`: 0.35 s (A4) so consecutive tells never fuse.

### 4.4 Why past evidence is allowed and future input is structurally unreadable

- Allowed inputs are exactly §15.4's list: distance, angle, arena position, healing *now* (animation began), guarded repeatedly *in the past*, attack repeated recently, phase resources, duo token, line of sight, actual previous actions. All are fields of the snapshot, all are derived from committed, already-happened state.
- Forbidden: the brain has no reference to the player object, the input system, or the buffer. `SelectionSnapshot` is a blittable struct passed by `in`. `Bellwrought.Bosses.asmdef` lists no reference to `Bellwrought.Input.asmdef` (CR-4); an EditMode test asserts this by reading the asmdef JSON, and a reflection test asserts no snapshot field type lives in the `Bellwrought.Input` namespace.
- The brain runs only in `Acquire`/`Reposition`. After `Telegraph` begins there is no code path that calls `Select` until `Recover` ends, so "choose a branch after seeing the player's reaction to the tell" (§15.4) is impossible by construction, not by discipline.
- Heal punish (§12.10, §16.5, §17.7): eligibility requires `playerState == Healing`, which A3's player state machine enters at animation start; the boss cannot observe the `R` press.
- Avel's Measured Rebuttal / Odran's Royal Guard counter: armed-or-not is decided at stance selection (before tell); the trigger is a *blocked-hit event that already happened*. Never a prediction.

## 5. Cooldown, distance, recovery, anti-repeat — Morrowfang worked example

Body constants (A4): pivot at chest/shoulder center (§16.3 camera target); snout reach 2.0 m from pivot; body radius 1.1 m; arena radius 12.5 m (§16.3 ≈ 25 m across); floor inlay rings at 3, 6, 9 m (A4, "cracked inlay rings … distance reference"). Phase parameters: P1 `maxNeutralSeconds` 2.6 s, `idleBreaker` = `chain_pounce`; P2 2.2 s, `idleBreaker` = `twin_pounce` (A4). `acquireTurnRateScale` P1 1.00, P2 1.25 (A4, §16.6 "faster direction changes").

### 5.1 Phase One rows (`morrowfang.p1.*`)

| id | family | dmg | GP | deflect | guard | Break on PG | tell s | tracking acq / commit / lock | active s | recovery s | dist m | angle | cooldown s | group / rules | weight | punish | source |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `bell_jaw_snap` | quick check | 15 | 18 | yes | yes | 18 (A4) | 0.42 (A4) | 0–0.20 @180°/s / 0.20–0.42 @90°/s / lock at jaw forward; active cap 25°/s (§16.5 "low tracking after the jaw begins forward motion") | 0.42–0.54 (A4) | 0.58 (spec) | 0–2.6 (A4, "close frontal") | ±45° (A4) | 1.6 (A4) | `snap` | 30 (A4) | Light (spec: one Vigil/Glaive light; Maul only if spaced) | §16.5 |
| `foreclaw_rake` | committed punishable strike | 22 | 28 | yes | yes | 24 (spec) | 0.55 (A4) | 0–0.30 @160°/s / 0.30–0.55 @60°/s / lock at active start; active correction 0 (§16.5 "tracking ends before active contact") | 0.55–0.80 (A4), sweep ≈125° (spec) | 0.85 (A4) | 0–3.4 (A4) | ±70° (A4; side = player side) | 2.0 (A4) | `rake` | 28 (A4) | Medium | §16.5 |
| `rake_bite_delay` | delayed rhythm | 22 + 15 | 28 + 18 | yes / yes | yes | 24 / 18 | 0.55 (rake tell, two-click cue) | rake as above; bite: fresh acquisition ≤0.10 s @120°/s then lock | rake 0.55–0.80; pause 0.34 (spec); bite active 0.12 | 0.72 after bite (A4) | 0–3.2 (A4) | ±60° (A4) | 5.0 (A4) | `rake` (shares group → never directly after `foreclaw_rake`) | 16 (A4) | Medium after bite | §16.5 |
| `chain_pounce` | gap closer / recovery punish; tags GapCloser, HealPunish | 28 | 42 | **no** | yes | — | 0.74 (spec) | 0–0.40 @200°/s / 0.40–0.59 @70°/s / **lock 0.15 s before launch** (spec) ; flight 0 correction | flight 0.34–0.48 by distance (spec); one landing damage event | miss 1.15 (spec); hit 0.85 (A4) | 4.5–11.0 (A4) | ±60° (A4) | 3.5 (A4) | `pounce`; space: landing point inside floor − 1.0 m margin | 34 (A4) | Heavy on miss | §16.5 |
| `dragging_circle` | movement / spatial test | 12 (chain) | 16 | yes (high-precision PG) | yes | 12 (A4) | 0.50 (A4) | path fixed at selection (arc 180–270° around player pos at selection, radius 3.5 m A4); body-relative sweep, no target correction | 1.35–1.75 (spec) | 0.75 (spec) | 2.5–7.0 (A4) | any | 6.0 (A4) | `circle`; **noConsecutive** (spec "cannot repeat consecutively"); space: whole arc inside floor − 0.8 m | 18 (A4) | Light/Medium after arc | §16.5 |
| `collar_toll` | ranged / floor pressure; tags RangedPressure, AntiRetreat | 18 per ring | 24 | **no** | yes | — | 0.62 (A4) | stationary; no tracking | ring 1 at 0.62; ring 2 at +0.52 (spec); ring speed 9 m/s, max radius 8.5 m, collision thickness 0.35 m vs art 0.5 m (A4) | 1.20 vulnerable after ring 2 (A4); head/shoulder Break ×1.5 during recovery (A4, §16.8) | 3.5–12.0 (A4) | any | 7.0 (A4) | `toll` | 20 (A4); ×1.5 when player at >7 m for ≥3 s (A4) | Heavy after second ring | §16.5 |
| `shoulder_rush` | anti-retreat / heal punish; tags HealPunish, AntiRetreat | 32 | 52 | **no** | yes | — | 0.82 (spec) | steering moderate first third (120°/s, A4) then ≈0 (spec) | run 13 m/s (A4) up to 14 m or wall | clean pass 1.05 (A4); **wall: Stagger(Impact) 1.5 s (spec) + Break ×1.75 (A4)** | 6.0–14.0 (A4) | ±35° (A4) | 6.5 (A4) | `rush`; forbiddenPredecessors: [`twin_pounce`] (§16.7) | 12 (A4); ×3.0 heal-eligible | Heavy (wall) / Medium (pass) | §16.5 |

Every `deflect = no` row references the shared undeflectable cue `floorcue.broken_ring` + low dissonant pulse (§12.6, §16.5 "broken-ring cue appears beneath the launch line"); `collar_toll` uses `PatternIsCue` (the ring is the shape). All rows: `guardable = yes` with `guardPierceFraction = 0` (no pierce authored §12.5).

### 5.2 Phase Two rows (`morrowfang.p2.*`; pool also contains p1 `bell_jaw_snap`, `foreclaw_rake`, `rake_bite_delay`, `chain_pounce`, `dragging_circle`, `shoulder_rush` unchanged)

| id | family | dmg | GP | deflect | guard | tell s | tracking | active | recovery s | dist m | angle | cooldown s | group / rules | weight | punish | source |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `twin_pounce` | phase signature / gap closer | 28 + 28 | 42 + 42 | no | yes | 0.74 first (two-bell cue); second compression tell 0.55 (A4) | each pounce locks 0.15 s before its launch (spec "second direction does not update after its lock point"); pivot after landing beyond player ≈0.35 s (A4) | two landings, one damage event each; post-hit protection 0.48 s (§12.2) makes double contact honest | **1.35 (spec)** | 4.0–11.0 (A4) | ±60° | 8.0 (A4) | `pounce`; **forbiddenSuccessors: [`shoulder_rush`]** (spec "never followed immediately by Shoulder Rush") | 22 (A4) | Heavy after second landing | §16.7 |
| `broken_toll` | ranged / floor pressure (replaces `collar_toll` in P2 pool) | ring 18; shard 12 (A4) | 24; shard 10 (A4) | ring no; shards **yes** (weak physical, A4) | yes | 0.62 | stationary | ring 1 → three shard lanes (3 lanes × 4 shards = 12 projectiles, A4) → ring 2 after 0.60 (spec) | 1.20 (A4) | 3.5–12.0 | any | 7.0 | `toll` | 20 | Heavy after second ring | §16.7 |
| `chain_reversal` | movement test transformation | 12 | 16 | yes | yes | 0.50 | as `dragging_circle`; reversal after snag: full-body check 0.30 s (A4) then opposite arc; "no instant direction swap" | 1.35–1.75 + 0.30 + ≤1.0 (A4) | 0.90 (A4) | 2.5–7.0 | any | 14.0 (A4; "one use per phase cycle before cooldown") | `circle`; noConsecutive | 14 (A4) | Medium | §16.7 |
| `first_toll_frenzy` | low-health culmination | 22, 22, 15, (32) | 28, 28, 18, (52) | yes, yes, yes, (no) | yes | frenzy cue (A4) | per step as the base attacks; rush conditional at retreat end on committed band 6–14 m | Rake → opposite Rake → delayed Bite (0.34) → backward retreat 2.5 m (A4) → [Shoulder Rush] | 1.60 if no rush (A4); rush rules otherwise | any | any | Once per attempt | Forced (culmination ≤ 212 HP) | — | Major at end (spec "highly punishable at the end") | §16.7 |

Break (§16.4/16.8): max 255, recovery delay 3.2 s, recovery 30/s (spec); Rehearsal recovery −20%, Vow of Iron +25% (modifiers). RiposteWindow 2.4 s, head/shoulder 1.15× health first 1.4 s (spec).

## 6. Three-stage tracking and motion

`TrackingProfile { acquisitionEnd, commitmentEnd, lockAt (relative to active start, may be negative = before launch), turnRateAcq, turnRateCommit, activeCorrectionCap (deg total), sweepAroundBody (bool) }`.

- **Acquisition** (`Telegraph` start → `acquisitionEnd`): boss turns toward the committed player position at `turnRateAcq × phase.acquireTurnRateScale`. Natural, readable body turn (§15.5).
- **Commitment** (→ `commitmentEnd`): `turnRateCommit` ≤ 40% of acquisition rate (A4 rule; validator warns if higher). Player can now move off-line and be rewarded.
- **Lock**: at `lockAt` the direction (and for launch attacks the target point and flight distance) is frozen. Chain Pounce `lockAt = −0.15 s` before launch (spec); Red Line Thrust "direction locks before travel" (§17.5) `lockAt = 0` at travel start; Unrung Rush "locks before final step" (§21.9); King's Weight "direction locks early" (§21.5) `lockAt = −0.45 s` (A4).
- **Active**: total correction ≤ `activeCorrectionCap` (Bell-Jaw Snap 3° A4; rakes 0°; pounce flight 0°; rushes: Shoulder Rush / Orchard Charge steering only during the first third / first 30% at "moderate" rate, then ≈0 (spec §16.5, §18.5)). `sweepAroundBody = true` attacks (Dragging Circle, Root-Crown Sweep, Chain Arc 240°) rotate along their authored path; the path itself was fixed at selection.
- "Rotate an active hitbox to follow a successful dodge" (§15.4) is impossible: the hit volumes are bone-attached and the bones follow the locked direction.

Motion:
- `MotionProfile { displacementCurve (normalized time → meters), distanceMin, distanceMax, durationByDistance (curve), landingSlideMax = 0.5 m (§16.5), stopOnContact }`.
- `BossMotor` applies displacement kinematically each sim step along the locked direction with collision against arena bounds and props; the Animator's clip root motion is **not** applied to the transform. Import policy per §25.7 `root-motion policy`: either bake to in-place clips, or keep root motion and intercept in `OnAnimatorMove` (script owns `deltaPosition`/`deltaRotation`, citation 4) and discard it in favor of the authored curve. Either way "unlimited homing root motion" (§15.5) cannot occur.
- Landing: after the landing damage event, remaining displacement is clamped to ≤ 0.5 m (§16.5 "boss slides no more than 0.5 meters after contact").
- Wall: motor detects boundary contact; attacks with `impactStagger` (Shoulder Rush, Orchard Charge) transition to `Stagger(Impact)` with the authored durations; others simply stop.
- Frame-rate: motor integrates on the 60 Hz sim step (§10.4); rendering interpolates. Validated at 30/60/120/uncapped (§12.4).

Overlay (§11): arc showing boss forward vs player bearing, lock marker, remaining correction budget.

## 7. Duo token rules (Orra and Pell)

### 7.1 Commit Token lease

`TokenLease { holderId, leaseStart, expectedEnd, branchId, handoffCueAt }` owned by `DuoCoordinator` (one per encounter). Rules (spec §19.4 unless marked):
- Only the holder may select attacks with `requiresCommitToken = true` (every melee sequence and every coordinated attack). The other body selects only from its `supportPool`: reposition, guard/shield hold, threaten (feint pose, no hitbox), low-pressure support (Mourning Smoke, Phase Two censer ring / dash-line mark).
- A lease begins at the holder's `Telegraph` entry and ends at `Recover` exit (or `Stagger`/`Death`). `Veiled Retreat` (§19.5) is a support-pool movement action that *explicitly* releases the token to Pell.
- Handoff: on lease end the coordinator picks the next holder by weighted RNG (coordinator stream) biased toward the body nearer the player and the body whose last lease is older; **`minHandoffInterval = 1.2 s`** ("token cannot bounce faster than 1.2 seconds") measured lease-start to lease-start; if too soon, the token stays with the previous holder or idles (both bodies in support until eligible).
- Handoff cue: `PresentationEvent.TokenHandoff` at least 0.25 s (A4) before the new holder's tell; audible motif (§24.5 "audible token handoff motif") + veil/censer gesture.
- Phase Two: "token cadence increases modestly" → `minHandoffInterval` unchanged (spec floor), lease idle gap reduced from 0.6 s to 0.3 s (A4).

### 7.2 Overlap invariant enforced at scheduling time

Every `AttackStep` has `damageClass ∈ {Low, Medium, High}` (High = damage ≥ 24 or GP ≥ 40, A4 rule; Copper Drop 34, Ember Edge 28, Funeral Run 25, Censer Hammer 24, Veil Pair second hit 22 → Medium…). When a holder commits to a branch at clock `t0`, the coordinator writes **reservations** `[t0 + activeStart − 0.15, t0 + activeEnd + 0.15]` for every High step, plus a **demanding-delayed reservation** covering the whole branch for attacks tagged `DemandingDelayed` (Veil Pair, Copper Drop, Broken-Measure-like delays). Candidate filtering for the partner (§4.3 `tokenGrantable` and support filtering) rejects any action whose predicted active window intersects a reservation unless the pair is an `AuthoredSafePattern` (Passing Wake, Bell Between Them, Shared Guard, Phase Two "resolves after the primary attack" supports). So "no two high-damage active melee windows overlap" (§19.4) and "support projectiles/floor pressure cannot coincide with the primary boss's most demanding delayed attack without an authored safe pattern" are properties of the schedule, checked before any tell begins, not weights.

Phase Two supports are scheduled *relative to the reservation*: Orra's dash line resolves at `holderRecoverEnd + 0.2 s` (A4) ("she will use after Pell's recovery" §19.9); Pell's censer ring releases 1.0 s after placement (spec) and is rejected if a `RingEmitter` reservation (Bell Between Them) exists ("ring timing cannot overlap Bell Between Them"), and at most one ring is live.

### 7.3 Break of one

When either body enters `Stagger(Break)`: `graceUntil = now + 0.55 s` (spec). Until then the partner may only choose `Defend`/`Reposition` (no `Telegraph` at all — stricter than "untelegraphed punish" so the rule is testable). After grace the partner's attacks use full tells as always. The Broken body's RiposteWindow is unaffected.

### 7.4 Shared transition and control return

Condition per §2.1 row. Both bodies enter `PhaseTransition`; real paths to center (motor), censer raise, blade touch, two smoke channels (`ArenaInteractionModule`). On control return the coordinator grants the token to one body (coordinator RNG) and forbids the partner's first support action for 0.8 s (A4) — "no simultaneous burst begins on control return" (§19.8).

### 7.5 Death order and survivor

On the first death: survivor → `PhaseTransition(grief)` 3–4 s (spec; A4 3.5 s) invulnerable; dead body becomes a non-colliding visual (movement collision off, hurtboxes off); survivor heals ≤ 12% max (Orra 98, Pell 108; spec "no more than 12%"); `PhaseDefinition survivor_orra` / `survivor_pell` swaps in: Orra + Long Wake, Censer Recall (§19.10), Pell + Wake Hammer, Ember Procession; survivor keeps its own recoveries/speed ("does not gain a shield"/"does not gain Orra's speed"). Coordinator collapses to single-body mode: token permanently held; reservations still logged. Phase tuned to 45–90 s (spec) via pool weights, not health.

### 7.6 Token log format (QA, §19.11 "token logs prove coordination rules")

JSON Lines, one row per event:
```
{ "t": 83.417, "tick": 5005, "ev": "Handoff", "from": "pell", "to": "orra", "sinceLastHandoff": 1.83, "cueAt": 83.20 }
{ "t": 83.45, "ev": "Grant", "holder": "orra", "branch": "orra.p1.veil_pair", "activeHigh": [[84.31,84.47],[85.02,85.14]], "demandingDelayed": [83.45,85.60] }
{ "t": 83.50, "ev": "Deny", "requester": "pell", "attack": "pell.p1.censer_hammer", "reason": "ReservationOverlap", "overlapWith": "orra.p1.veil_pair" }
{ "t": 91.02, "ev": "GraceStart", "broken": "pell", "until": 91.57 }
{ "t": 91.57, "ev": "GraceEnd" }
{ "t": 120.9, "ev": "Death", "body": "orra", "survivor": "pell", "griefUntil": 124.4, "heal": 108 }
```
Assertions run over the log: no two `Grant` rows with intersecting `activeHigh` from different holders; every `Handoff.sinceLastHandoff ≥ 1.2`; no `Grant` by the partner between `GraceStart` and `GraceEnd`; `Deny` count > 0 in `pair-token-stress`.

## 8. Large-boss rules (Behemoth)

### 8.1 Hurtboxes

| hurtboxId | health × | Break × | armor | exposure | notes |
|---|---|---|---|---|---|
| `body.core` | 1.0 | 1.0 | — | always | default |
| `leg.fl`, `leg.fr` | 1.0 | 1.0 | 95 each (spec), `armorResetsOnPhase = true` (spec "resets only on phase") | always | hit depletes armor by the hit's Break damage (A4); armor→0: `Stagger(ArmorBreak)` 1.1 s (A4) + `crownExposeAfterNext = true` |
| `leg.hl`, `leg.hr` | 1.0 | 0.8 (A4) | — | always | discourages rear camping together with Rear Kick |
| `crown` | 1.25 | 1.40 (spec) | — | exposed 2.0 s (A4) after: tree impact, Forehoof Crush recovery when a foreleg armor is broken, Crown Plow miss, Break | collider disabled when not exposed (out of reach at height; prevents ambiguous glaive pokes) |
| `shoulder.exposed` | 1.30 | 1.30 (A4) | — | Phase Two only, one side (transition breaks the bark) | "high-risk weak point" (§18.6): near the Side Crush side |

`countsForOneHitRule = true` on all: one attack instance hits the Behemoth once regardless of how many hurtboxes the sweep crosses (§16.9 "broad sweep must not multi-hit body hurtboxes" generalizes; CR-2).

### 8.2 Body collision cannot pin the player

`LargeBodyMotor` runs a `PinGuard` every sim step during displacement: if the player capsule is in contact with the body volume **and** within 0.5 m (A4) of the arena boundary along the boss's displacement direction, forward displacement is zeroed for the rest of the step and the motor slides tangentially; if contact against a wall persists > 0.25 s, the player receives a motor-applied lateral slide-out of 0.6 m (A4) along the wall, no damage, logged as `PinResolved`. Body volume is a kinematic collider the player cannot pass through; Crown Plow (1.4 s slow push, §18.7) is the main test case. §18.9 "body collision cannot pin player against boundary" becomes the PlayMode assertion `behemoth-edge-charge`: max continuous pin time < 0.25 s.

### 8.3 Camera target group weighting by attack state

`CameraProfile.groupWeights` per state: Cinemachine target group targets (per-target `Weight`, `Radius`, position mode Group Average — citation 3): player (w 1.0, r 0.6), chest (w 1.0, r 2.5), head proxy (w 0.0 idle → 0.6 during Root-Crown Sweep tell/active → 0.3 during charges → 0.5 during Break/crown exposure). The head target is a **smoothed proxy transform** that lerps toward the head at ≤ 3 m/s (A4) so the lock point "never snaps to the crown tip" (§18.3). Zoom 18–22 m (spec). Camera collision volumes on torso and crown (§18.3 "camera cannot enter antlers or torso") are boss-provided; the camera engineer (B3) consumes them. Whether weights are mutable at runtime in Cinemachine 3.1 was **not** confirmed from the fetched manual page; if not, the proxy transforms are moved instead and weights stay static — same result.

### 8.4 Trees, debris, cross-body hits

- Orchard Charge path is not filtered for trees (tree impact is a designed player tool). On tree contact: `Stagger(Impact)`, recovery 1.65 s (spec; clean pass 0.95 s), crown exposed, tree `Standing → Breaking → Settled` (collision off when settled, §18.3), `forbiddenSuccessors: [orchard_charge]` ("never chains immediately into another charge").
- Debris from the break is spawned as projectiles sharing the charge's **attack instance ID**; when the player's dodge i-frames overlap any volume of that instance the resolver marks the instance evaded (CR-3) and no debris of that instance can hit ("debris cannot hit player after a successful dodge" §18.5).
- Cross-body: all hit volumes are bone-attached and must lie inside the union of authored body volumes + 0.15 m; an EditMode test samples every Behemoth active window and asserts this, so "no attack hits across the creature's opposite side without a visible body volume" (§18.9) is validated in data. Side Crush "no damage from opposite side" and Rear Kick "no 360-degree hit" are the specific rows.

## 9. Projectile and floor-pattern rules

- **Pooling and caps**: one `ProjectilePool` per encounter; `normalCap = 90` (spec §15.9/§27.2) for every boss; Veyr patterns tagged `peakBudget` may reach `peakCap = 160` (spec). A pattern declares `maxSimultaneous`; the pool's `Reserve(count)` must succeed before the pattern is selectable (§4.3 `ProjectileBudget` reject). Six Fragments: `lanes ≤ 36` (spec §21.7) asserted in EditMode. Pooled objects fully reset on return (§10.8).
- **Collision vs art**: `collisionRadius ≤ 0.80 × artRadius` (A4; spec "slightly smaller collision than art"); Psalm Rings "collision thinner than visual" (§20.6) → ring thickness ratio ≤ 0.70 (A4). EditMode test per projectile definition.
- **Material**: `ProjectileVisualProfile { coreColor (bright), edgeColor (dark), edgeWidth ≥ 0.06 m (A4) }` required; validator rejects missing edge.
- **Speed**: constant per projectile (spec "stable speed"); acceleration curves forbidden by validator except authored slow-fall (Glass Rain 0.8 s delay).
- **No offscreen origin**: spawn requires `ICameraFrameQuery.IsInSafeFrame(origin, margin)` (CR-8); patterns also set `requiresBossInSafeFrame` (Veyr "never initiates a pattern while offscreen" §20.3; Sixfold Fan "no fan from offscreen" §20.6). Mirror-originated patterns light the mirror ≥ 0.35 s before emission and request a reframe if the mirror is out of frame; if the reframe cannot complete in time the pattern is aborted → `Recover` and logged `AbortOffscreenOrigin`.
- **Weak shards**: `deflectable = PerfectGuard`, `onDeflect = RedirectToOwner`: the shard becomes player-owned, travels to Veyr, applies 20 glass-armor damage (A4) and 0 health (§20.6 "redirect harmlessly toward Veyr for glass armor damage"). Beams (White Line), rings, body slams: `deflectable = None` (§12.6 "never reflects giant beams or body slams").
- **Melee re-entry**: every pattern row has `reentryWindow ≥ 0.9 s` after the last emission (spec Rosary Orbit 0.9 s recovery; §15.9 "every projectile phase creates a melee re-entry opportunity").
- **Mirror transit** (`MirrorTransitDefinition`): departure mirror lights (lead 0.20 s A4); refracted silhouette travels the perimeter path at authored speed; destination lights ≥ 0.35 s before arrival (spec); no damage on arrival; destination filter rejects any mirror outside the safe frame unless `CameraProfile.allowsReframeForTransit` and the reframe cue is scheduled ≥ `reframeLead` before departure; `sameDestinationRepeatLimit = 2` (spec "cannot repeat more than twice"); hard lock is preserved through transit when the destination is known and valid (§20.3).
- **Floor cues** (`FloorCueDefinition`): shape ∈ {Ring, Lane, Strip, Circle, Fan, V, Scar, BrokenRing}; countdown ∈ {Fill, Shrink, Ticks}; every hostile floor cue has shape + countdown, never color alone (§15.9, §11.6); high-contrast variant required (§23.8 "high-contrast hostile floor cues"; Six Fragments "high-contrast mode labels safe gap edges" §21.7).
- **Shared undeflectable cue**: `floorcue.broken_ring` + `audio.undeflectable_pulse` is one asset pair referenced by every `deflectable = None` melee attack (Chain Pounce, Shoulder Rush, Severed Rule, King's Weight, Crownless Grab, Copper Drop, Orchard Charge, Censer of Glass, Human Error, The Last Toll…). Validator: `deflectable == None && !PatternIsCue ⇒ cues.floor == floorcue.broken_ring && cues.audio contains undeflectable_pulse` (§12.6 consistent original combination).
- **Odran fragments**: Fragment Call = one ring from a perimeter fragment; Six Fragments = one of three authored orders (§21.7), lanes with stable gaps, Odran's single melee after lane three is a `StepCondition`-free fixed step; approach window after the final tone.
- **Morrowfang**: Collar Toll rings (2) and Broken Toll (ring, 3 lanes × 4 shards, ring) sit under the same caster with `normalCap`; rings are floor-plane volumes that do not re-hit a player still under post-hit protection (§16.5).

## 10. Per-boss risk analysis

Categories: F = fairness, C = contact, K = camera, L = lifecycle. Mitigation says where it lives (data / code / test).

### 10.1 Morrowfang
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| M1 | Pounce homing in flight feels like input reading | F | `lockAt = −0.15 s`, flight correction 0 (data); `TrackingFreeze` EditMode test; overlay lock marker |
| M2 | Landing slide pushes player into wall damage | C | motor clamp ≤ 0.5 m (code); `morrowfang-phase2-all-attacks` edge variant |
| M3 | Dragging Circle chain clips the player at arena edge before the trail is visible | C/K | arc must fit floor − 0.8 m (filter); chain trail cue spawns at tell (data) |
| M4 | Second ring of Collar Toll double-hits a downed player | C | ring respects post-hit protection 0.48 s (resolver) + `MarkInstanceEvaded` (CR-3) |
| M5 | Rake→Rake–Bite indistinguishable at speed | F | two-click cue at tell (data); blind test question in §26.6 |
| M6 | Shoulder Rush selected on heal *press* | F | `Healing` state only after animation start (CR-4); `heal-punish-eligibility` EditMode test |
| M7 | Twin Pounce → Shoulder Rush chain kills from full health | F | `forbiddenSuccessors` (data); anti-chain test |
| M8 | Phase transition retreat path blocked by player | L | motor path to arch with player push-aside disabled; if unreachable in 2.5 s, transition plays in place (A4 fallback; §15.10 "in-place punish rather than teleporting") |
| M9 | Fast cross-screen passes lose the camera target | K | target retained through passes (CameraProfile), zoom 15.5–18.5 m (spec) |

### 10.2 Dame Avel
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| A1 | Perceived input reading on combo branches | F | branch freeze + §10.6 audit; distinct cue per combo asset (data) |
| A2 | Bell Guard as invisible random parry | F | explicit guard meter 110 (spec), stance is a pool entry with visible enter/exit; rebuttal armed at selection, fires only on actual blocked hit; "cannot remain in guard indefinitely" → stance ≤ 1.3 s (spec) |
| A3 | Measured Rebuttal chains from a multi-hit block or after guard break | F | `rebuttalEligible = blockedHit.isFirstOfInstance && !guardBroken` (code) |
| A4 | Red Line Thrust shaft/body damage exceeds authored contact | C | tip volume = blade; shaft volume `reducedDamage` only on physical contact (data); contact overlay |
| A5 | Falling Balance from behind camera | K | anchor must be in safe frame or reframe first (CR-8); ≤ 2 uses P1 (data) |
| A6 | Silent Thrust after Heel of Judgment without neutral | F | `forbiddenPredecessors: [heel_of_judgment]` unless a neutral `Acquire` ≥ 0.35 s occurred (rule) |
| A7 | Measure the Healer teleport/approach ambiguity | F | if obstructed/out of range → `Reposition(Approach)` with ordinary wind-up, never a teleport (spec) |
| A8 | Last Measure repeats | L | `repeatPolicy = Once` |

### 10.3 Root-Crowned Behemoth
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| B1 | Player pinned between body and wall | C | `PinGuard` (code); `behemoth-edge-charge` assertion |
| B2 | Camera enters torso/crown | K | collision volumes (boss-provided), proxy lock point ≤ 3 m/s |
| B3 | Debris hits after a dodge | C | shared instance ID + `MarkInstanceEvaded` (CR-3) |
| B4 | Charge chains into charge | F | `forbiddenSuccessors` + post-impact neutral 1.0 s (A4) |
| B5 | Leg armor reads as mandatory health | F | armor is Break-fed, health still applies to shared pool (§8.1); HUD shows armor pips not a bar (A5/B6) |
| B6 | Crown Cast into immediate rush | F | `immediate rush prohibited until fan exits near space` → `forbiddenSuccessors: [orchard_charge, crown_plow]` for 1.2 s (A4 timer rule) |
| B7 | Bellroot Eruption + Orchard Charge overlap | F | `RingEmitter`-style reservation: eruption line active blocks charge selection until +0.6 s after last root (A4) |
| B8 | Broken trees leave invisible collision | C | `Settled` state disables collider; PlayMode asserts no collider after settle |

### 10.4 Orra and Pell
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| P1 | Overlapping high-damage windows | F | reservation timeline (§7.2) + log assertions |
| P2 | Offscreen boss attacks | K/F | camera group with zoom cap (spec) + `requiresBossInSafeFrame` on every High step; offscreen indicator + cue (spec) |
| P3 | Token ping-pong | F | `minHandoffInterval 1.2 s` (spec) |
| P4 | Punish during Break of partner | F | 0.55 s grace, no Telegraph at all (§7.3) |
| P5 | Smoke hides silhouettes/cues | K | Mourning Smoke translucency capped; silhouettes outlined (spec); occlusion metric §11.3 |
| P6 | Survivor variants unequal | L | both survivor phases tuned to 45–90 s; `pair-orra-survivor`, `pair-pell-survivor` scenarios |
| P7 | Target switching loses lock during handoff | K | handoff does not touch lock; lock switch is player input only (§11.2) |
| P8 | Simultaneous burst after One Eulogy | F | 0.8 s partner support delay (§7.4) |

### 10.5 Cardinal Veyr
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| V1 | Projectile cap breach at peak | L | `Reserve()` gating; `veyr-projectile-peak` asserts live ≤ 160 and normal ≤ 90 |
| V2 | Mirror teleport guess | F | transit rules (§9), destination light ≥ 0.35 s; `veyr-true-mirror` |
| V3 | Zoom pumping between opposite mirrors | K | `CameraProfile` zoom reacts to pattern bounds with hysteresis; transit destination filter prefers same-half mirrors when the previous transit crossed (A4) |
| V4 | Pattern originates offscreen | F/K | spawn-time frame check + abort (§9) |
| V5 | Color-only pattern reading | F | shape+countdown validator; reduced-flash preserves timing (§23.9) |
| V6 | Mirror Choir pure guess | F | true copy has silhouette + audio direction (spec); accessibility outline setting |
| V7 | Glass Rain + White Line stacking | F | `forbiddenSuccessors` both ways (spec "does not combine") |
| V8 | Greedy melee during Rosary Orbit punished invisibly | F | Censer of Glass not selectable during orbit (resource flag) (spec) |

### 10.6 Odran
| # | Risk | Cat | Mitigation |
|---|---|---|---|
| O1 | Damage overflow skips a phase | L/F | `BossHealth` floors 1,400 / 580 (§2.4); `odran-phase1`, `odran-phase3-final-toll` assertions |
| O2 | Full melee combo while weight is away | F | `requires: WeightAtHand` on combos (spec Returning Toll) |
| O3 | Crownless Grab from range / suction | F/C | `distance ≤ 2.0 m` band (spec), no motor pull; miss recovery 1.35 s (spec) |
| O4 | Chain endpoints leave frame | K | P2 modest zoom out (spec); `requiresBossInSafeFrame` on chain attacks |
| O5 | Human Error timing appears random | F | single authored clip, `not randomized per frame` (spec); validator forbids speed variance |
| O6 | The Last Toll unfair at edges | F | Odran backs *beneath the bell* (fixed anchor) before the cut; player is never cornered by the setup (arena 31 m); `odran-phase3-final-toll` edge matrix |
| O7 | Death/unlock fires twice | L | `EncounterComplete` once; records write idempotent by attemptId |
| O8 | Break carries across phases | F | `breakOnEnter = Reset` (spec) |

### 10.7 Avel input-reading audit design (§17.9)

Scenario `avel-input-reading-audit`:
1. Deterministic setup: Avel Phase One at `practiceResetPosition`, fixed `attemptSeed = 0x0A7E1`, player at 3.0 m frontal, sim 60 Hz, hit-stop enabled.
2. Player is a `PlayerGhost` fixture: its **committed state** comes from a recorded track (positions, states, state-entry clocks); its **input buffer** is fed by an independent seeded random generator that writes presses (dodge/heal/attack/guard) at random clocks, including during Avel's tells. The ghost never lets the buffer alter the committed track.
3. Logging: `BranchRecord` rows plus an `InputTimestamp` row per synthetic press (from the input layer, not the boss).
4. Run N = 200 selections per mode (P1, P2) × 3 buffer seeds.
5. Assertions:
   - For every `BranchRecord`: `branchId` at `tellStart` == at each `activeStart` == at `recoverStart`, or a `Cancel` exists with reason ∈ {DamageStagger, Break, Death, InvalidPath} (spec wording) and no further `activeStart` after the cancel.
   - Counterfactual: the sequence of `(selectionTick, branchId)` is identical across the 3 buffer seeds while the committed track is identical (proves the buffer is unobserved).
   - Structural: `Bellwrought.Bosses.asmdef` has no reference to `Bellwrought.Input`; `SelectionSnapshot` has no field whose type namespace starts with `Bellwrought.Input`.
   - Measured Rebuttal rows: every `measured_rebuttal` step has a preceding `BlockedHit` event on the same instance within 0.22 s (spec response time) and none within a guard-broken window.

## 11. Tuning instrumentation

Local only (§14.6 "No … telemetry upload"). Development builds write JSON Lines under `Logs/boss/`; release builds write only the compact per-attempt summary consumed by records/Practice analytics.

Attempt header: `{ attemptId, bossId, mode (Standard|Rehearsal|Ordeal|Practice), weaponId, attemptSeed, buildHash, unityVersion, vows[], startedAtWall, practice: bool }`.

Event rows:
- `Selection` — `BranchRecord` fields + `candidates[] { id, rejectReason | weight }`.
- `TellStart`, `ActiveStart(stepIndex, instanceId)`, `Cancel(reason)`.
- `Outcome` — `{ instanceId, attackId, outcome: Hit | Guard | PerfectGuard | Dodge (i-frame overlap) | Miss | Absorbed(ThresholdLocked|Invulnerable), playerStateAtContact, healthApplied, guardPressureApplied, distanceAtContact }`.
- `PlayerDamage { source: attackId/stepId, amount }`, `BreakDamage { source: weaponMoveId | PerfectGuard(attackId) | WeakPoint(hurtboxId) | WeaponArt, amount }`, `BreakEvent { meterBefore, riposteSeconds }`.
- `PhaseEnter { phaseIndex, clock, hp, breakMeter }`, `Transition { firstView: bool, skipped: bool, duration }`.
- `Death { bossState, attackId, stepId, playerState, hpBefore }` (player death) and `BossDeath { clock, phaseIndex }`.
- `Token*` rows (§7.6), `ProjectileCount { live, peak }` sampled each 0.5 s, `PinResolved`, `AbortOffscreenOrigin`.
- `StaminaFailure` and player-side events come from A3 through `IPresentationEventSource` and are merged by attemptId.

Practice analytics (§13.4 "attacks used, hit rate, damage source, Break source, stamina failures, deaths by state") are aggregations over these rows: hit rate = Outcome∈{Hit} / Outcome∈{Hit,Guard,PerfectGuard,Dodge,Miss} per attackId; damage source = Σ PlayerDamage by attackId; Break source = Σ BreakDamage by source; deaths by state = count Death by (bossState, attackId). Echo Ledger fields (§14.6) map directly.

Development overlays (F1, §12.1; Combat Frame Lab §26.3): hitbox/hurtbox volumes with instance IDs; tracking arc (boss forward, player bearing, lock marker, remaining correction); branch label above boss `branchId @ selectionClock → tellStart`; token panel (holder, lease end, reservations timeline, grace); projectile live/peak; phase floor line on the boss bar; snapshot inspector (frozen at last selection).

## 12. Practice hooks (`IPracticeScenario`, boss side)

```
interface IPracticeScenario {
  void Load(BossDefinition boss, PracticeConfig cfg);        // cfg: phaseIndex, seed, weaponId, mode, checkpointEnabled
  void ForceAttack(string attackId, ForceOptions o);         // o: waitForBand (bool), bossAnchor, playerAnchor; bypasses weights, never bypasses hard safety filters (space, frame) unless o.unsafe (dev only, logged)
  void SetPhase(int phaseIndex, bool playTransition);        // sets hp to phase entry floor + 1, applies breakOnEnter, arena state
  void SetBossPosition(string anchorId); void SetPlayerPosition(string anchorId);
  void SetSeed(uint seed);                                   // non-zero; re-derives both RNG streams
  void SuppressAutonomy(bool on);                            // boss idles in Acquire, only forced attacks run
  void Reset();                                              // < 3 s (spec §15.11): re-init from ScriptableObject data, pools reset, no scene reload
  PracticeState Query();                                     // phase, hp, break, cooldowns, token, live projectiles
}
```
Rules: Practice starts with standardized resources equal to a fresh Standard attempt (A3 owns exact values; §15.11); `practice = true` in the attempt header → `EncounterComplete` writes to the practice ledger and never sets a clear (§15.11 "does not set a boss clear", §26.2 "phase practice does not grant clear"); phase checkpoint (Rehearsal §15.11) = on `PhaseEnter` after the phase has been reached once, death offers "Retry from Phase n" which calls `SetPhase(n, playTransition=false)`; infinite phial refill happens only in `SetPhase`/`Load`/checkpoint restore, never during a phase (§12.10); Toll passive decay disabled in Practice (§12.8). Every attack ID in `PracticeHooks.forceableAttackIds` must equal the union of all phase pools (validator) so §15.12 "every attack can be forced deterministically" is checkable.

## 13. Tests

### 13.1 EditMode (pure data + brain; NUnit `[Test]`)
| Test | Assertion |
|---|---|
| `Branch_FreezesAfterTellStart` | drive `BossStateMachine` with a scripted snapshot stream that changes wildly after `Telegraph` entry; `currentBranch` unchanged until `Recover` exit; only `Stagger/Death/InvalidPath` produce `Cancel` |
| `AntiRepeat_NoConsecutiveGroup` | 10,000 selections with fixed seed on Morrowfang P1: never `circle` twice in a row; `rake`→`rake` never consecutive; `twin_pounce`→`shoulder_rush` never |
| `PhaseThreshold_FloorsHealth_NoOverflow` | Odran at 1,420 HP takes 104 → HP 1,400, `overflowDiscarded = 84`, `pendingTransition = true`; Morrowfang at 660 takes 78 → 649 |
| `PhaseThreshold_DeathOnlyAtFloorZero` | no `Death` while `floor > 0` |
| `Culmination_Once` | after `first_toll_frenzy` plays, it is never returned again in the attempt |
| `DuoToken_LeaseInterval` | synthetic lease ends at 0.3 s intervals → handoffs spaced ≥ 1.2 s |
| `DuoToken_NoHighOverlap` | random partner requests against a reservation → all overlapping High steps rejected with `ReservationOverlap`; authored safe patterns accepted |
| `DuoToken_BreakGrace` | no `Grant` to partner within 0.55 s of `GraceStart` |
| `Projectile_CollisionSmallerThanArt` | every `ProjectileDefinition`: `collisionRadius ≤ 0.8 × artRadius`; rings thickness ratio ≤ 0.7 |
| `Projectile_CapsAndLanes` | Veyr patterns Σ `maxSimultaneous` within 90 / 160 by tag; Six Fragments lanes ≤ 36 |
| `Selection_DeterministicGivenSeed` | same seed + same snapshot stream → byte-identical `BranchRecord` sequence across 3 runs; different seed → differs |
| `Selection_OneRngDrawPerSelection` | RNG state advances exactly once per `Select` |
| `Snapshot_HasNoInputTypes` | reflection over `SelectionSnapshot` fields |
| `Asmdef_BossesDoesNotReferenceInput` | parse `Bellwrought.Bosses.asmdef` |
| `Tracking_CommitmentRateLeq40Percent` and `Tracking_LockBeforeLaunch` | per attack data |
| `Undeflectable_UsesSharedBrokenRingCue` | validator rule §9 |
| `Timeline_EventsWithinClip` | every step event ≤ clip length (§10.3) |
| `HealPunish_EligibleOnlyAfterAnimStart` | snapshot with `Healing` entered 0.05 s ago → not eligible; 0.10 s → eligible; 1.20 s → not |
| `Behemoth_HitVolumesInsideBody` | sampled volumes within body union + 0.15 m |
| `Transition_DurationWithinBounds` | 2–7 s and per-boss first-view caps |

### 13.2 PlayMode (`[UnityTest]` coroutines; real entities, §26.4 "Scenarios use real runtime entities and authoritative systems")
| Test | Scenario (§26.4) | Assertion |
|---|---|---|
| `EveryAttackForceable_<Boss>` | `morrowfang-phase1-all-attacks`, `morrowfang-phase2-all-attacks`, `avel-combo-branches`, per-boss equivalents | for each pool ID: `ForceAttack` → `TellStart` and `ActiveStart` observed within `tell + 0.5 s`; footage capture hook fires |
| `TransitionAndDeath_ExactlyOnce` | each boss | exactly one `PhaseEnter(n)` per phase and one `BossDeath`; player HP unchanged across transition; no buffered dodge fires at control return |
| `Avel_InputReadingAudit` | `avel-input-reading-audit` | §10.7 assertions |
| `Pair_TokenOverlapInvariant` | `pair-token-stress` (both bosses forced to prefer High attacks, player stands between) | no intersecting `activeHigh` across holders over 5 min sim; `Deny` count > 0; `sinceLastHandoff ≥ 1.2` |
| `Pair_TargetSwitching` | `pair-token-stress` | mouse wheel / right-stick flick switches lock left/right within 1 frame; lock survives handoff |
| `Pair_SurvivorVariants` | `pair-orra-survivor`, `pair-pell-survivor` | grief 3–4 s invulnerable; heal ≤ 12%; inherited attacks forceable; dead body has no movement collision |
| `Veyr_ProjectileCaps` | `veyr-projectile-peak` | live ≤ 160 during peak, ≤ 90 otherwise; pool returns all on Death |
| `Veyr_TrueMirror` | `veyr-true-mirror` | destination lit ≥ 0.35 s before arrival; same destination ≤ 2 consecutive; no arrival damage |
| `Behemoth_EdgeCharge_NoPin` | `behemoth-edge-charge` | continuous pin < 0.25 s; camera never inside torso/crown volumes |
| `Behemoth_CrownBreak` | `behemoth-crown-break` | leg armor 95→0 → stumble → crown exposed → 1.25×/1.40× applied |
| `Odran_PhaseSkipImpossible` | `odran-phase1`, `odran-phase3-final-toll` | Funeral Drop at 1,420 → 1,400; The Last Toll once; kneel on miss; death + unlock once |
| `Odran_ChainEdge` | `odran-chain-edge` | chain endpoints in frame; Returning Toll each direction hits once |
| `Retry_ResetsBoss` | `retry-50-cycle` | 50 retries: cooldowns/token/pools/phase reset; control < 5 s |
| `Practice_NoClearCredit` | any boss in Practice | `EncounterComplete(practice=true)` → records unchanged |

## 14. P0–P3 classification and shared-contract change requests

### 14.1 Risk classification (root's scheme §8)
- **P0**: none identified in the boss domain. (Data-loss/licensing/toolchain are A2/A6.)
- **P1** (unfair boss architecture / unreliable contact / unusable camera): overflow phase skip (§2.4), input reading (§4.4, §10.7), duo overlap (§7.2), offscreen origins (§9), Behemoth pinning (§8.2), debris after dodge (CR-3), `UnityEngine.Random` contamination of determinism (§4.1), Veyr zoom pumping (V3).
- **P2** (missing instrumentation / performance): telemetry schema not yet consumed by A6's QA matrix; projectile budgets unmeasured; A4 tuning values unproven.
- **P3**: ID naming (`bossId.pN.snake_case`), overlay styling, log field names.

### 14.2 Exact shared-contract change requests (to A3 / root reconciliation → `Docs/SHARED_CONTRACTS.md`)

- **CR-1 `IDamageable` return value.** `DamageResult ApplyDamage(in DamagePacket p)` where `DamageResult { float healthApplied; float breakApplied; float overflowDiscarded; DamageReason reason (Ok | Invulnerable | ThresholdLocked | ArmorAbsorbed); string hurtboxId; }`. The `CombatResolver` must use `healthApplied`/`breakApplied` for statistics, Toll, hit-stop severity and HUD, not the requested amounts. Without this the boss-side clamps (§2.4, §8.1) are lies to the player.
- **CR-2 `IAttackSource` instances.** One attack asset may own N attack-instance IDs (one per `AttackStep` active window / ring / throw direction). One-hit-per-instance and post-hit protection apply per instance. Boss multi-hurtbox targets count once per instance (`countsForOneHitRule`).
- **CR-3 Evade consumes instance.** Resolver API `MarkInstanceEvaded(instanceId)` invoked when player i-frames overlap any active volume of the instance; later volumes of the same instance (debris, second ring, echo) cannot hit. Needed for §18.5 and §16.5.
- **CR-4 Committed-state observable and asmdef isolation.** Provide `IPlayerObservable` (or the read-only face of `ICombatant`) exposing: position, forward, velocity, `PlayerCommittedState` + `stateEnteredAt` clock, `guardActive`, `isInIFrames`, `recentActions` ring (completed only). It must expose nothing about pending/buffered input. `Bellwrought.Bosses.asmdef` will not reference `Bellwrought.Input.asmdef`; please keep `ICombatant` in `Bellwrought.Contracts` free of input types. Also: at `PresentationEvent.ControlLock/ControlReturn` the input authority holds and then expires stale buffered actions (§2.3 item 3).
- **CR-5 `ICombatClock`.** `double Now` (sim seconds), `ulong Tick`, `float FixedDelta`, `bool IsHitStopped`, `bool IsPaused`; advances only with the 60 Hz sim; pauses during hit-stop and pause; independent of `Time.timeScale`. Boss cooldowns, leases, reservations and tells are keyed on it (§24.8 "Hit-stop must pause … combat clocks coherently").
- **CR-6 `IAttackSource` fields.** `float PerfectGuardBreakDamage` (attack-specific §12.6), `float GuardPierceFraction` (0 unless authored §12.5), `DeflectableBy Deflectable ∈ {None, PerfectGuard, VigilArtOnly}` (Root-Crown Sweep §18.5 is `VigilArtOnly`), `bool Guardable`, `DamageClass`.
- **CR-7 Ownership of boss interfaces.** `IBossEncounter { string BossId; Team Team; EncounterState State; IBossPhase CurrentPhase; void Begin(); event … }`, `IBossPhase { int Index; float EntryAbsoluteHp; }`, `IPracticeScenario` (§12) are authored by A4/B5 in `Bellwrought.Contracts`; A3 consumes only `Team` and `IDamageable`/`IBreakable`.
- **CR-8 Camera query.** `ICameraFrameQuery { bool IsInSafeFrame(Vector3 worldPos, float marginNormalized); void RequestReframe(string cueId, float lead); }` from B3's camera (§11.2 safe regions). Required for `requiresBossInSafeFrame`, offscreen-origin rejection, mirror transit.
- **CR-9 Presentation event payload.** `PresentationEvent { EventKind kind; string attackId; string cueId; Vector3 worldPos; AccessibilityTag tag; double clock; }` so telegraph audio/floor/high-contrast cues and captions (§23.9 "captions identify offscreen boss sounds") can bind without boss code touching presentation.

Non-blocking notes to A3: (a) Toll for `Absorbed` outcomes is A3's call; A4 recommends granting perfect-guard Toll but not hit Toll. (b) Guard-counter and shove Break values vs. Avel/Odran guard meters need one shared `GuardDamageClass` table (light / heavy / charged / shove / guard-counter) — proposed A4 values: 10 / 30 / 45 / 40 / 35 against Avel's 110 meter.

## 15. Citations (accessed 2026-09-04)

1. Unity.Mathematics.Random — https://docs.unity3d.com/Packages/com.unity.mathematics@1.3/api/Unity.Mathematics.Random.html — value type with own `state`; `Random(uint seed)` "seed must be non-zero"; `InitState`, `CreateFromIndex`, `NextFloat`, `NextUInt`.
2. UnityEngine.Random.InitState — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Random.InitState.html — static global generator state shared by all callers; re-seeding affects other users.
3. CinemachineTargetGroup — https://docs.unity3d.com/Packages/com.unity.cinemachine@3.1/manual/CinemachineTargetGroup.html — per-target `Weight` and `Radius`; Position Mode `Group Center` / `Group Average`; Update Method options. Runtime mutability of weights not stated on that page (unverified).
4. MonoBehaviour.OnAnimatorMove — https://docs.unity3d.com/6000.3/Documentation/ScriptReference/MonoBehaviour.OnAnimatorMove.html — called after state machines/animations are evaluated; script applies `Animator.deltaPosition`/`deltaRotation` itself when implemented.
5. UnityTest attribute — https://docs.unity3d.com/Packages/com.unity.test-framework@1.4/manual/reference-attribute-unitytest.html — runs as a coroutine in Play Mode; in Edit Mode runs in `EditorApplication.update`.

Spec line index used: §10 966–1206; §11 1208–1456; §12 1458–1758; §13.4 2237–2247; §14.5–14.6 2307–2341; §15 2343–2583; §16 2585–2910; §17 2912–3199; §18 3201–3434; §19 3436–3687; §20 3689–3943; §21 3945–4301; §22.1 4309–4353; §22.3 4417–4446; §23.2 4506–4539; §23.8–23.9 4628–4710; §24.5 4811–4859; §24.8 4928–4948; §25.6–25.7 5062–5101; §26 5165–5402; §27.1–27.2 5404–5441; Wave A/B/C 569–796.
