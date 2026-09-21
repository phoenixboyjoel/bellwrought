# SHARED_CONTRACTS.md — the binding interfaces between every BELLWROUGHT agent

Reconciled by the root agent from Wave A reports A1–A6 on 2026-09-05. Changes to this file are
root-only; every other agent requests changes through the "Shared-contract change requested"
section of its return format. Spec numbers are starting values (see `Docs/BALANCE.md`).
Source reports: `Docs/WaveA/A3_*` (combat), `A4_*` (bosses), `A6_*` (QA/release), `A2_*`
(toolchain), `A1_*` (research), `A5_*` (art, pending). Rulings: `Docs/WaveA/_root_reconciliation_notes.md`.

## 1. Authority owners (§10.1) — exactly one writer each

| Truth | Owner (assembly.class) | Everyone else |
|---|---|---|
| Gameplay time | `Bellwrought.Core.SimulationDriver` → `ICombatClock` (60 Hz accumulator stepped from `Update`; render interpolates) | reads the clock; never `Time.time/deltaTime/timeScale/frameCount/unscaledTime` for combat, camera impulse, hit-stop, or UI timers; never `FixedUpdate`; never `WaitForSeconds` |
| Input routing | `Bellwrought.Input.InputSystemSource` (callbacks enqueue only) → `Bellwrought.Player.InputBuffer` (ingests once per tick) | nobody else reads Input System state for gameplay |
| Player state | `Bellwrought.Player.PlayerStateMachine` | Animator, camera, UI, audio read `PlayerStateChanged`; never write |
| Movement motor | `Bellwrought.Player.PlayerMotor` (custom planar capsule sweep via `IWorldQuery`; authored displacement curves; `Animator.applyRootMotion=false`) | boss motors follow the same rule (`BossMotor`) |
| Stamina, Health (player), Toll, Phials | `Bellwrought.Player.PlayerResources` | only `CombatResolver` and the state machine mutate |
| Combat damage, Break damage, hit uniqueness, guard/perfect-guard resolution, death | `Bellwrought.Combat.CombatResolver` (single entry point) | animation events never subtract health; `IDamageable.ApplyHealthDamage` is called by the resolver only |
| Boss health/Break/phase floors | `Bellwrought.Bosses.BossHealth : IDamageable, IBreakable` | phase state: `BossStateMachine`; selection: `BossBrain` (pure) |
| Boss phase state | `Bellwrought.Bosses.BossStateMachine` | |
| Save state | `Bellwrought.Save.SaveService` (studio card `unity/save-versioned-json`, `pfs:` stamped) | |
| Scene flow, pause | `Bellwrought.Core.GameFlow` (`Bootstrap → Title → UnrungCloister → Bosses/<Id> → Ending`) | pause = `ICombatClock.Rate=0` + `Time.timeScale=0` (secondary) + combat action map disabled |
| Settings | `Bellwrought.Core.SettingsService` (versioned JSON; Apply/Revert for display modes) | |

UI, audio, VFX, camera impulse, captions, statistics subscribe to immutable presentation events
(§6) and never mutate combat truth.

Boss health placement (B5, 2026-09-05): `BossHealth` is a plain class owned by `BossEncounter` (the MonoBehaviour),
not a component; the resolver targets `BossEncounter.Health`. `PracticeEffigy` is its own `IDamageable`/`IBreakable`
with no separate health object.

## 2. Simulation and time

- Tick = 1/60 s. All authored seconds are converted with `round(t × 60)` at load; runtime compares ticks.
- Per render frame: `acc += min(unscaledDeltaTime, 0.100) × Rate`; while `acc ≥ TICK` and steps < 4: `InputBuffer.Ingest → PlayerStateMachine.Tick, BossBrains.Tick → Motors.Tick → HitDetection.Tick → CombatResolver.Tick → Resources.Tick → EventBus.Flush`. Then `Presentation.Interpolate(alpha)`; `Animator.speed = Rate`.
- Hit-stop: `RequestHitStop(seconds, severity)` sets `Rate = 0` for real seconds, capped 0.14 s, stacked by max. Ticks, buffers, cooldowns, curves freeze coherently; particles/audio/camera damping continue.
- Frame Lab / capture: `Rate` 0.5 / 0.25 / step; `ClockMode.FixedStepCapture` steps exactly one tick per rendered frame with `Time.captureDeltaTime = 1/60`.
- Determinism contract for `Combat`, `Player`, `Bosses`: no `Time.*`, no `UnityEngine.Random`, no camera reads, no render-rate values; RNG only via `ICombatRng`; physics only via `IWorldQuery` against static geometry; the driver hashes emitted events per tick for replay tests.

```csharp
public interface ICombatClock {
    long Tick { get; }  double Now { get; }  float Rate { get; }
    bool IsHitStopped { get; }  bool IsPaused { get; }  ClockMode Mode { get; }
    int TicksFromSeconds(float seconds);                 // round(t*60)
    long InputTimestampToTick(double realTime, out float subTick);
    void RequestHitStop(float seconds, byte severity);
    int HitStopTicksRemaining { get; }                   // for capture overlays
    ICombatRng Rng { get; }
    event Action<long> OnTick;                           // after all authoritative systems advanced
}
public enum ClockMode : byte { Realtime, FixedStepCapture }
public interface ICombatClockControl { void SetMode(ClockMode m); void SetRate(float r); void Step(int ticks); }   // Capture/Diagnostics only
// Authoritative code: Assets/Bellwrought/Scripts/Contracts/*.cs (root-owned). The snippets in this file are summaries; the .cs files win.
public interface ICombatRng { uint NextU32(); float NextFloat01(); int NextInt(int minInclusive, int maxExclusive); void Reseed(uint seed); uint State { get; } }
```
`ICombatRng` is implemented by a pure-C# `XorShift128` struct in Contracts (no package dependency); bosses derive two streams per attempt from `attemptSeed` (selection, cosmetic). Exactly one draw per boss selection; `rngStateBefore` is logged.

## 3. Input contract

- Capture in Input System `performed/canceled` callbacks (`ProcessEventsInDynamicUpdate`), writing `InputSample{context.time, actionId, phase, worldVector}` into a ring; move/aim vectors are converted to world space at capture through `ICameraFrame` (§7). Held values polled once per tick.
- Timestamp conversion: `pressTick = floor((clock.Now − clamp(frameRealTime − t_in, 0, 0.050) × Rate) × 60)`.
- Buffers measured in ticks: Dodge 10 (spec 0.16 s), Light 12, Heavy 12, Guard press 6, Utility 10, Art 10, Phial 7, lock/target-switch 0 (immediate).
- Priority: `Dodge > Guard(press, still held) > WeaponArt > Utility > Heavy > Light > Phial`.
- Consumed at acceptance (stamina/Toll committed then); expired at `now − pressTick ≥ buffer`; dropped on entering Hurt/Grabbed/GuardBreak/Death/Victory and at `ControlLock` entry and `ControlReturn` (hold during lock, expire stale on return; a held guard resumes with no perfect window).
- Perfect-guard late grace = 2 ticks by input timestamp (§5.3).
- `IInputSource { int Drain(Span<InputIntent> into); bool IsPlayback { get; } }` — live `InputSystemSource` and `RecordedInputSource` (`.bwrec`) feed the same `InputBuffer.Ingest`.
- Hard lock, target switch (mouse wheel notch; right-stick flick ≥0.75 within ≤4 frames from <0.3, 250 ms cooldown) mutate `LockState` in Player.
- Dev keys F1/F2/F8 live in a `Developer` action map enabled only by `Bellwrought.Diagnostics`.

Hold/toggle and hub actions (B3, 2026-09-05): hold/toggle for Guard and HardLock is applied in `Bellwrought.Input`
(toggle latches `GuardHeld` and emits Pressed/Released edges; hard-lock hold emits a second `Pressed` on release).
`TargetSwitch` intents carry the switch direction in `InputIntent.AimWorld` (mouse wheel: +/-camera-right in world;
right-stick flick: the flick direction in world). Hub-only actions without a `PlayerAction` (Records, WeaponSwitch)
are C# events on `InputRig`.

## 4. Attack data (§10.3) — `AttackDefinition : ScriptableObject` (assembly `Bellwrought.Combat`)

Field list = A3 §4.1 with these root amendments:
- `DeflectableBy deflectable ∈ {None, PerfectGuard, VigilArtOnly}` replaces the bool (Root-Crown Sweep = `VigilArtOnly`).
- `float perfectGuardBreakDamage` (Break dealt to the attacker's `IBreakable` on a perfect guard; 0 when `None`).
- `float guardPressure` is **flat stamina damage** on a guarded hit: `stamina = guardPressure / weapon.GuardStability`. There is no player Break meter; the spec's "Break damage to player" field is this value.
- `float guardPierceFraction` (0 unless authored §12.5).
- `InterruptClass interruptClass ∈ {Light, Medium, Heavy, Grab}`; `DamageClass damageClass ∈ {Low, Medium, High}` (duo scheduling: High = damage ≥ 24 or guardPressure ≥ 40).
- `string accessibilityCueId` (required non-empty for boss attacks; validated), `string[] contactSocketIds` (sockets used by the visible-contact analyzer).
- Boss-only: `AttackStep[] steps` (multi-step branch with `gapBefore`, `StepCondition`), `TrackingProfile`, `MotionProfile`, `DistanceBand`, `AngleBand`, `cooldown`, `antiRepeatGroup`, `noConsecutive`, `forbiddenPredecessors/Successors`, `baseWeight`, `WeightModifier[]`, `ResourceRequirement[]`, `requiresCommitToken`, `requiresBossInSafeFrame`, `ArenaSpaceRequirement`, `recoveryAnimationTruth`, `PunishClass`, `CueSet` (audio, VFX, floor cue, camera cue).
- IDs: player `weapon.move` (`vigil.light1`, `maul.art.land`, `glaive.art.part3`); boss `boss.pN.snake_case` (`morrowfang.p1.bell_jaw_snap`); shared `player.dodge`, `player.phial`; cues `floorcue.broken_ring`, `audio.undeflectable_pulse`. Regex `^[a-z]+(\.[a-z0-9_]+)+$`, unique project-wide.
- Validation V-1..V-20 (A3 §4.3) plus A4 rules: undeflectable melee attacks reference `floorcue.broken_ring` + `audio.undeflectable_pulse`; projectile `collisionRadius ≤ 0.8 × artRadius`; Veyr caps 90/160; Six Fragments lanes ≤ 36; transition first-view durations per boss; tracking commitment rate ≤ 40% of acquisition. A renamed or shortened clip fails validation (`expectedClipLength`, `expectedClipHash`).
- Hit truth: `HitShapeTrack` (player weapon capsule chains) and `HurtboxTrack` (per boss clip, 6–10 named capsules with `HurtZone`, `SurfaceFamily`, exposure flags) are **baked at 60 Hz by `Bellwrought.Editor.HitShapeBaker`** from clips and transformed by the owner's sim root pose. No PhysX collider participates in hit detection. Sub-sampled sweeps between ticks with `maxSweepStepMetres` (V-8). One hit per target per attack instance (resolver-side table keyed by `AttackInstanceId`); `HitWindow.newInstance` mints additional instances; spawned debris/rings share the parent instance unless `newInstance`.

Attack data source of truth (B2, 2026-09-05): `Assets/Bellwrought/Data/Weapons/attacks.json` (`bellwrought.attack-catalog/1`)
is the single source of truth for player attack data; `Data/Weapons/**/*.asset` are generated from it by `WeaponData`
(order 100) and never hand-edited. `windUpEnd` is the catalog wind-up column (the anticipation cue) and must be <= the
first active start; `trackingEnd` = `windUpEnd` for player rows. 34 definitions = 32 weapon rows + `player.dodge` +
`player.phial` (A3's "33" counted dodge). The project-wide id hash is `Bellwrought.AttackIdHash.Of` (FNV-1a 32, UTF-16;
D-019); `AttackDefinition.HashId` and `Bosses.StableHash.Of` forward to it.

## 5. Combat resolution contracts

### 5.1 Interfaces (`Bellwrought.Contracts`, `UnityEngine.CoreModule` only)
A3 §8.1 shapes with these amendments (A4 CR-1/CR-2/CR-5/CR-6, A6 #1/#5):
```csharp
public readonly struct DamageResult { public readonly float HealthApplied, BreakApplied, OverflowDiscarded; public readonly DamageReason Reason; public readonly string HurtboxId; }
public enum DamageReason : byte { Ok, Invulnerable, ThresholdLocked, ArmorAbsorbed, Dead }
public interface IDamageable : ICombatant {
    float Health { get; } float MaxHealth { get; }
    ZoneMultipliers ZoneMultiplier(HurtZone zone);
    DamageResult ApplyHealthDamage(float amount, in HitContext ctx);      // resolver only
    void ApplyReaction(ReactionKind kind, in KnockbackSpec kb, Vector3 normal, in HitContext ctx);
    void MarkDead(in HitContext ctx);
}
public interface IBreakable { float BreakMeter { get; } float BreakThreshold { get; } bool BreakLocked { get; } float ApplyBreak(float amount, in HitContext ctx); }
public interface IPlayerObservable {                                       // read-only, no input types; consumed by Bosses
    Vector3 SimPosition { get; } Vector3 Forward { get; } Vector3 Velocity { get; }
    PlayerCommittedState State { get; } long StateEnteredTick { get; }
    bool GuardActive { get; } bool IsInIFrames { get; } int GuardStreak4s { get; }
    int RecentActionCount { get; } RecentAction GetRecentAction(int i);   // completed actions only
}
public interface IBossEncounter { string BossId { get; } Team Team { get; } BossState State { get; } int Phase { get; } IBossPhase CurrentPhase { get; }
    IReadOnlyList<string> AttackIds { get; } void Begin(); void ForceAttack(string attackId); void SetPhase(int phase, bool playTransition); void FreezeAI(bool on); }
public interface IBossPhase { int Index { get; } float EntryAbsoluteHp { get; } }
public interface IPracticeScenario { void Load(ScenarioDefinition def); void SetSeed(uint seed); void SetBossPosition(string anchorId); void SetPlayerPosition(string anchorId); void SuppressAutonomy(bool on); void Reset(); PracticeState Query(); }
public interface ISeedable { void SetSeed(uint seed); }
public interface ICameraFrame { float PlanarYawDegrees { get; } bool TryProjectCursorToFloor(Vector2 screen, float floorY, out Vector3 world); }
public interface ICameraFrameQuery { bool IsInSafeFrame(Vector3 worldPos, float marginNormalized); void RequestReframe(string cueId, float leadSeconds); }
```
`ICombatant`, `IHitReceiver`, `IAttackSource`, `IGuardSource`, `ILockTarget`, `IWorldQuery`, `IPresentationEventSource` as in A3 §8.1. `IBossEncounter/IBossPhase/IPracticeScenario` are authored by the boss side (A4/B5) but live in Contracts.

### 5.2 Rules (numbers from `BALANCE.md`)
- Resolver order: validity → team → uniqueness → wall linecast (`ArenaSolid`) → invulnerability (dodge i-frames add the target to the instance's hit set and emit `Dodged(iframe)`) → post-hit protection 0.48 s (unless `piercesPostHitProtection`, capped by V-11 at 65 combo damage) → guard geometry (125° arc; frontal test uses attacker origin direction, projectile velocity for projectiles) → perfect guard (`guardPressTick − 2 ≤ contactTick ≤ guardPressTick + 8`, once per instance, `DeflectableBy` respected) → ordinary guard (20% health, flat stamina, counter window Vigil 0.65 / Maul 0.70 / Glaive 0.65) → unguarded guardable hit on a non-guarding player defers 2 ticks (`HitContact` emitted immediately; `graceTicks` knob) → `Finalize`.
- `Finalize` uses `DamageResult.HealthApplied/BreakApplied` for stats, Toll, hit-stop severity, HUD. Perfect-guard Toll is granted even when the attack was absorbed (threshold-locked); hit Toll is not.
- Break: player-caused only; `breakDamage × weapon.BreakMultiplier × zone.break × 1.25 when boss in Recover`; recovery starts 3.0 s after last Break damage; `BreakOccurred` → boss `Stagger(Break)` → `RiposteWindow` 2.0–3.5 s; lockout prevents chain-Break; Break intake frozen while a phase floor is locked.
- Phase floors: `BossHealth.ApplyHealthDamage` clamps to the next phase entry HP; overflow is discarded and reported; death only when the floor is 0.
- Death: one `Died`; hitboxes/buffers cancelled; boss freeze at +0.40 s; `DeathScreenRequested` at +1.20 s; menu at +1.80 s; Retry is an in-place `IEncounterReset` (< 5 s).
- Toll gains/caps/decay per BALANCE §4; no gain during boss Intro/PhaseTransition/Death/Victory.

Boss guard meters (B2 + B5, D-009, root ruling 2026-09-05): a frontal guardable player hit on an `IBossGuard` target with an
active guard applies `raw x GuardResidualFraction` health through `ApplyHealthDamage`; guard damage =
`rules.GuardDamageFor(attack.GuardDamageClass)` (`attack.GuardPressure` when the class is None) through `ApplyGuardDamage`;
no Break intake and no reaction while the guard holds (ruling: accepted - Break is earned by breaking the guard first);
the resolver publishes `Guarded` and, at 0, calls `OnGuardBroken` and publishes `GuardBroken`. Rear and unguardable hits
bypass the meter. Hyperarmor = damage applies, reaction `None`.

## 6. Presentation events (one file: `Assets/Bellwrought/Scripts/Contracts/CombatEvents.cs`)

All events are `readonly struct : ICombatEvent { long Tick }` published through `EventBus` (studio card `patterns/arch-event-bus`: disposable subscription, snapshot iteration, queued re-entrancy, per-handler try/catch; zero-alloc static `Channel<T>`). A3 §8.2 set plus:
`HitRejected(instance, target, reason)` · `HitboxActivated/Deactivated(owner, attackId, instance, a, b, radius)` · `TelegraphStarted(bossId, attackId, branchSelectedTick, cueId, worldPos, accessibilityTag)` · `BossStateChanged(bossId, from, to)` · `PhaseTransitionStarted/Ended(bossId, phase)` · `BossAudioCue(cueId, worldPos, isOffscreen, captionKey, severity)` · `TokenHandoff(from, to)` · `ProjectileSpawned/Despawned(id, pool)` · `ControlLock/ControlReturn(reason)` · `GlyphSetChanged(scheme)` · `SceneFlow(kind)` · `PhaseThresholdReached(bossId, phase)` · `ActionRefused`.
Presentation keys contact FX on `HitContact` and outcome FX on `HitLanded/Guarded/PerfectGuarded`.

Break event names (B5, 2026-09-05): the Break events are `BreakOccurred` -> `BreakEnded` around the riposte window,
plus `BreakMeterChanged` on every applied Break. There is no `BreakStarted`; do not add a duplicate.

## 7. Camera contract (`Bellwrought.Camera`, Cinemachine **3.1.7** names only: `CinemachineCamera`, `CinemachinePositionComposer`, `CinemachineTargetGroup`, `CinemachineDeoccluder`, `CinemachineImpulseSource`)

- Modes (§11.2): Hub, ArenaIntro, FreeCombat, SoftLockCombat, HardLockCombat, BossTransition, StaggerFocus, Death, Victory, PracticeReplay — each a data profile (target group weights, zoom range, damping, aim lead ≤ 8% width, rotation allowance, collision, safe regions, shake budget, transition, UI visibility).
- Starting values: yaw 42–48°, pitch 48–56°, FOV 24–32°, distance 15–19 m, player at ~45% from bottom.
- Implements `ICameraFrame` (for Input) and `ICameraFrameQuery` (for Bosses/projectiles). Camera never writes facing, lock state, or player state; it subscribes to `LockChanged`, `PlayerStateChanged`, `CameraImpulseRequested`.
- Impulse/hit-stop budget service: light 0.20, heavy 0.38, perfect guard 0.30, Break 0.55, Weapon Art 0.60, boss phase 0.45; max-blend; `Reduced motion` and `camera shake 0` zero it.
- Occlusion metrics logged in dev (player/boss obscured time, lock lost, collision duration, zoom oscillation); no single obstruction > 0.25 s.

CameraRig prefab contract (B3, 2026-09-05): `Prefabs/Camera/CameraRig.prefab` carries `CameraRigRoot` (facade),
`CameraModeService` (mode authority), `CameraFrameService` (`ICameraFrame` + `ICameraFrameQuery`),
`CameraImpulseService` (budget); children `MainCamera`, `FramingGroup`, `CM_Lab`, `CM_Arena`, `CM_Hub`, `CueProbe`.
Follow target = the player's render root passed to `SetPlayerVisualRoot`. Layers `ArenaSolid` (6), `ArenaLow` (7),
`CameraCollision` (8) exist in TagManager.

## 8. Boss framework contract (A4, accepted)

- States: Dormant, Intro, Acquire, Reposition, Telegraph, Attack, Recover, PhaseTransition, Stagger, RiposteWindow, Death, EncounterComplete. Interrupt classes: Death, Break, Impact, DamageCancel (authored windows only), InvalidPath. Player input never interrupts.
- `BossBrain.Select(in SelectionSnapshot, PhaseDefinition, ref rng)` is pure; the snapshot is built from `IPlayerObservable` and arena/camera queries and contains no input types. Branch (full step list) is frozen at `Telegraph` entry; `BranchRecord` logged.
- `Bellwrought.Bosses.asmdef` references Contracts, Core, Combat only — never Input, Player, Camera.
- Duo: `DuoCoordinator` Commit Token lease, reservations for High steps, ≥1.2 s handoffs, 0.55 s Break grace, survivor transitions; token log JSONL.
- Projectiles: `ProjectilePool` caps 90 / 160 (Veyr peak) via `Reserve(count)`; collision ≤ 0.8 × art; no offscreen origins (`ICameraFrameQuery`); shared `floorcue.broken_ring` for undeflectable melee.
- Practice: `IPracticeScenario` + `IBossEncounter.ForceAttack/SetPhase/FreezeAI`; practice attempts never write clears.
- Telemetry (dev/QA): `Logs/boss/<attemptId>.jsonl` rows per A4 §11; release writes only the compact per-attempt summary for records.

Boss attack geometry (B2 + B5, 2026-09-05): `Bellwrought.Bosses` references `Bellwrought.Combat` from Fencepost 2 (allowed
by the table above). Boss bodies implement `Bellwrought.Combat.IAttackTrackSource` - `AttackDefinition ActiveDefinition`,
`long ActiveAttackStartTick`, `AttackInstanceId ParentInstance`, `AttackInstanceId InstanceForWindow(int)`,
`void GetRootPose(long tick, out Vector3 position, out float yawDegrees)` - and boss step ids resolve to
`AttackDefinition`s registered with the resolver (`CombatWorld.RegisterAttack`). Bosses with a guard meter implement
`IBossGuard`; bosses implement `IRecoveryStateProvider` for the x1.25 Break rule. The interface stays in Combat because it
exposes `AttackDefinition`. Player animation: the player publishes `PlayerAnimationCue` (Contracts) at every state entry;
Presentation drives the Animator from the bus and never references Player.

## 9. Assemblies, defines, build profiles

| Assembly | Folder | References | Notes |
|---|---|---|---|
| `Bellwrought.Contracts` | Scripts/Contracts | UnityEngine.CoreModule | interfaces, enums, events, `InputIntent`, `HitRequest`, `XorShift128`, `ScenarioDefinition` |
| `Bellwrought.Core` | Scripts/Core (incl. `Core/Save/`) | Contracts | clock, driver, EventBus, `ComponentPool<T>` (card), `PhysxWorldQuery`, `GameFlow`/`IGameFlow` (scene flow + pause authority), `ScenePaths`, `SettingsService`, `SaveService` + `ISaveParticipant` (`Bellwrought.Core` namespace; `SaveData` is Core's, so the participant interface cannot live in Contracts), `BuildInfo`, `RuntimeCli` |
| `Bellwrought.Combat` | Scripts/Combat | Contracts, Core | definitions, tracks, HitDetection, CombatResolver |
| `Bellwrought.Player` | Scripts/Player | Contracts, Core, Combat | state machine, motor, resources, InputBuffer, LockState, `IPlayerObservable` impl |
| `Bellwrought.Input` | Scripts/Input | Contracts, Core, Unity.InputSystem | source, rebinding, glyphs, device switching |
| `Bellwrought.Camera` | Scripts/Camera | Contracts, Core, Unity.Cinemachine | modes, `ICameraFrame(Query)`, impulse budget |
| `Bellwrought.Bosses` | Scripts/Bosses | Contracts, Core, Combat | framework; per-boss code under `Assets/Bellwrought/Bosses/<BossId>/` in the same assembly or `Bellwrought.Bosses.<BossId>` referencing it |
| `Bellwrought.Presentation` | Scripts/UI, Audio, VFX, Accessibility, Hub | Contracts, Core, UnityEngine.UI, Unity.TextMeshPro, Unity.RenderPipelines.Core.Runtime, Unity.RenderPipelines.Universal.Runtime | animation drivers, HUD (uGUI + TMP), audio routing, VFX pools, hub, the D-016 outline renderer feature |
| `Bellwrought.Hub` | Scripts/Hub | Contracts, Core, Combat, Player, Bosses, Input, Camera, Presentation, Unity.InputSystem, Unity.Cinemachine, Unity.TextMeshPro, UnityEngine.UI | The Unrung Cloister: stations, warden doors, hub scene flow. A composition layer - it may reference the domains it assembles, and nothing may reference it. |
| `Bellwrought.Menus` | Scripts/UI/Menus | Contracts, Core, Input, Presentation, Unity.InputSystem, Unity.TextMeshPro, UnityEngine.UI | Bootstrap-hosted screen stack, pause input router, title / pause / confirm screens, `TitleSceneRoot`. A composition layer like Hub. It references Input on purpose: pause must be read **off-tick**, because at `timeScale 0` no tick runs again and a tick-read flag could pause and never un-pause. Added Wave D (D-023). |
| `Bellwrought.Arena` | Scripts/Arena | Contracts, Core, Combat, Player, Bosses, Bosses.Morrowfang, Input, Camera, Presentation, Menus, Unity.InputSystem, Unity.Cinemachine | Composition layer for boss arena scenes. `ArenaSceneRoot` is the caller that was missing: it wires player, input rig, camera (`CameraContext.Arena`), HUD and AudioListener, performs `MorrowfangArenaRoot`'s `Bind / SetPlayer / SetCamera / RegisterWithSave` handshake, arms the threshold, and owns death -> retry-in-place and victory -> hub. Like Hub it may reference the domains it assembles, and nothing may reference it. The one-way `-> Menus` edge registers the fight-in-progress probe; there is no cycle, because Menus references neither Arena, Bosses, Player nor Camera. Added Wave D (D-023). |
| `Bellwrought.Settings` | Scripts/UI/Settings | Contracts, Core, Input, Presentation, Menus, Unity.TextMeshPro, UnityEngine.UI, Unity.RenderPipelines.Core.Runtime, Unity.RenderPipelines.Universal.Runtime | The settings screen and `SettingsRuntime`, the thing that finally APPLIES a setting: before Wave D, `SettingsChanged` had zero subscribers and editing `settings.json` changed nothing in a running game. A composition layer like Hub / Arena / Menus; nothing references it. `SettingsService` is now the single store - `ControlsSettings` and `AccessibilitySettings` became derived views rather than parallel stores. Added Wave D (D-023). |

**Section 9 addendum (2026-09-06, fix wave 2).** `Bellwrought.Presentation` may reference
`Unity.RenderPipelines.Core.Runtime` and `Unity.RenderPipelines.Universal.Runtime`. Rationale: D-016's outline is a URP
`ScriptableRendererFeature` and cannot be written without them. This does not open Presentation to gameplay
assemblies: the rest of the row is unchanged, and Presentation still never references Player, Combat or Bosses.
| `Bellwrought.Diagnostics` | Scripts/Diagnostics | all runtime | `defineConstraints: ["BELLWROUGHT_DEV"]`: F1 overlay, F2 capture menu, F8 Frame Lab, forced attacks, `DevLog` |
| `Bellwrought.Capture` | Scripts/Capture | all runtime | `defineConstraints: ["BELLWROUGHT_QA"]`: `ScenarioRunner`, invariants, analysis writer, `PerfRecorder`, memory snapshots, `RecordedInputSource`, `ICombatClockControl` |
| `Bellwrought.Editor` | Scripts/Editor | all runtime + UnityEditor + UnityEngine.UI + Unity.InputSystem | `HitShapeBaker`, validators, `BuildCommands`, `ContentCommands`, `ContentGenerators`, `BuildProfileGenerator`, `BootstrapSceneGenerator`, import postprocessors |
| `Bellwrought.Tests.EditMode` / `.PlayMode` / `.Fixtures` | Tests/EditMode, Tests/PlayMode, Tests/Fixtures | per A6 §1.1 | `defineConstraints: ["UNITY_INCLUDE_TESTS"]` |

Direction rule: references point toward Contracts/Core only. Player never references Input or Camera; Bosses never reference Player, Input, or Camera; runtime never references Diagnostics/Capture/Editor/Tests. EditMode test `Assemblies_NoForbiddenReferences` parses the asmdefs.

Per-domain editor assemblies (D-017): `Bellwrought.<Domain>.Editor` in `Scripts/<Domain>/Editor/` (`includePlatforms: ["Editor"]`; references: the domain runtime assembly and its runtime dependencies, `Bellwrought.Editor`, UnityEditor). They hold that domain's scene/prefab/data generators (`[ContentGenerator(order)] public static void M(ContentContext ctx)`, discovered by `ContentCommands.Regenerate`), importers, and validators. Runtime assemblies never reference any `*.Editor` assembly; `*.Editor` assemblies never reference tests. Scenes and prefabs are authored only by generators.

Build profiles (`Assets/Bellwrought/Settings/BuildProfiles/`): **Development** (`BELLWROUGHT_DEV;BELLWROUGHT_QA`, Development Build, Mono, scenes incl. CombatLab/CaptureStage), **QACapture** (`BELLWROUGHT_QA;BELLWROUGHT_CAPTURE`, Development Build, Frame Timing Stats ON, Mono until the IL2CPP build is timed then matches Release, Release scenes + CaptureStage), **ReleaseWin64** (no defines, Development Build OFF, IL2CPP if the timed build passes else Mono with a recorded decision, Release scenes only). `BuildInfo` (commit, dirty, profile, defines, unityVersion, builtUtc, version) generated before every build; shown on the title; written into every `record.json`.

## 10. Player CLI contract (parsed only under `BELLWROUGHT_QA`)

`-bw-scenario <name>` `-bw-seed <uint>` `-bw-capture <contact|perf|memory|none>` `-bw-cameras <csv>` `-bw-out <dir>` `-bw-qa-save <dir>` `-bw-exit-after-seconds <n>` `-bw-perf-json <path>` `-bw-memory-snapshot-dir <dir>`. When `-bw-qa-save` is present the normal save path is never opened. Standard Unity player args (`-logFile`, `-screen-width/height`, `-screen-fullscreen`, `-window-mode`) are always honoured.

QA switches added in Wave B (B6, 2026-09-05): `-bw-flip-frames 0|1` (frame dumper vertical flip); `-bw-exit-after-seconds`
is owned by `ScenarioRunner`; `-bw-profile-raw` is pending. `player-*` scenarios route to CaptureStage when `-bw-capture`
is present or CombatLab is not in the build (D-019).

## 11. Tools wrapper contract (Windows PowerShell 5.1)

Dot-source `Tools\_common.ps1`; preamble per studio card; all native calls through `Invoke-BellwroughtNative` (redirected stdout/stderr, quoted args, timeout → 124); Unity exit **198 = license invalid → stop the gate chain with the Hub instruction**; never `-quit` with `-runTests`; test pass/fail from the NUnit XML (`result=="Passed" && failed==0 && inconclusive==0 && total>0`), never from the exit code; refuse to start Unity when `Temp\UnityLockfile` exists; exit codes 0 pass, 1 failure, 2 usage/config, 3 tool missing, 4 timeout, 5 Unity nonzero without parsed cause, 198 license; every wrapper logs to `Logs\<name>_<stamp>.log` and prints `ARTIFACT <path>` lines. Invoke wrappers with `powershell -NoProfile -ExecutionPolicy Bypass -File` and scalar parameters only (5.1 mis-binds array literals).
Unity wrappers accept `-ClearStaleLock`: it deletes `Temp\UnityLockfile` only when an exclusive open proves no process holds it; the default remains "refuse, exit 2". Unity itself leaves a stale lockfile after an exit-198 launch. Scripting defines are never declared as C# string constants in runtime assemblies (they would embed the literal in every build and defeat the Release string scan); they appear only in `[Conditional("…")]` attributes, `#if` blocks, and asmdef `defineConstraints`. `Assets/Bellwrought/Generated/` (per-build `BuildInfo.asset`) is gitignored so `verify_release -FinalGate`'s clean-tree check can pass.
Offline compile (no editor needed): `Tools\compile_offline.ps1 -Assembly Contracts|Core|Editor|TestsEditMode|All` uses the editor's bundled Roslyn; `-noconfig` must be on the command line, and `Managed\UnityEditor.dll` must not be referenced alongside the `UnityEditor.*Module.dll` files (CS0433).

Wrapper flags added in Wave B (B1, 2026-09-05): `compile_offline.ps1 [-Assembly <asmdef|All>] [-ListOnly] [-AsEditor] [-Define <a;b>] [-WarnAsError] [-OutDir <dir>]` (plan-wide `UNITY_INCLUDE_TESTS` whenever a test assembly is in the plan, mirroring Unity); `regenerate_unity_content.ps1 [-Only <Generator>] [-Verbose] [-ReportPath <json>]` (schema `bellwrought.content-report/2`: generators, ran[], items[], problems[]); `build_windows.ps1 -Profile <name> [-Mono]` (build-report.json schema 2 adds developmentBuild/scriptingBackend/strippingLevel/frameTimingStats/playerSettingsRestored); `run_editmode_tests.ps1` / `run_playmode_tests.ps1 [-Assembly <a;b>]` (maps to `-assemblyNames`).

Runner <-> wrapper contract (B6, 2026-09-05): Appendix A of `Docs/WaveB/B6_presentation_capture_report.md` is the
authoritative schema set for `<scenario>.analysis.json` (`contactPass`, per-frame `CONTACT_LATE`), `<scenario>.record.json`
(the wrapper replaces the `runner` block and lifts `ticks`/`frames` to the top level), `perf.json` keys
(`frameMedianMs, frameP95Ms, mainThreadMedianMs, gpuMedianMs|null, gcBytesPerFrameMedian`) and `memory.json`
(`checkpoints[] {id, gcUsedMB, totalUsedMB, totalReservedMB}`, CP0..CP10 + `.snap`). Exits 0/10/20/30. Frames
`frames\<camera>\f_%05d.png`, 0-based. `Tools\activate_profile.ps1 -Profile <name>` makes a profile active (its defines
gate the DEV/QA editor assemblies that hold the scene generators); run it before `regenerate_unity_content.ps1`.

## 12. Logging contract

Runtime code never uses `Debug.LogError/LogException/Assert` for handled conditions (`LogWarning` with a `[Tag]`). `DevLog.*` is `[Conditional("BELLWROUGHT_DEV")]`. Release Info logs are limited to `[Boot]`, `[Save]`, `[Scene]`. Player.log scan (A6 §7.4) fails on `Exception|Assertion failed|NullReferenceException|MissingReferenceException|The referenced script|Shader error|A Native Collection has not been disposed|Skipping profile frame|error CS` and on Unity error-type prefixed lines.

GameFlow log lines (exact, Info level; the capture wrappers wait for the first): `[Boot] Title ready`; `[Boot] <TitleLine> | unity <version> | save root <path>`; `[Scene] ready <name> (<state>)`; `[Scene] unloaded <name>`; `[Save] wrote <path>`.

## 13. Art and animation conventions (A2 §E; A5 additions land here when accepted)

- Blender 5.2.0 LTS, `--background --factory-startup --python <script> -- <args>`; scene 60 fps; metric, 1 BU = 1 m; author facing **−Y**; transforms applied; Triangulate + Apply Modifiers; backface culling on; no negative scale.
- Interchange for project-local rigged art: **FBX** (`sk_<subject>.fbx` rigged, `sm_<subject>.fbx` static) exported with `axis_forward='-Z'`, `axis_up='Y'`, `apply_scale_options='FBX_SCALE_UNITS'`, `apply_unit_scale=True`, `bake_space_transform=True`, `add_leaf_bones=False`, `use_tspace=True`, `mesh_smooth_type='FACE'`, `use_armature_deform_only=True` **with sockets as deform bones**, `bake_anim_use_all_actions=True`, `bake_anim_use_nla_strips=False`, `bake_anim_simplify_factor=0.0`, `use_custom_props=True`. glTF (`.glb`, PIPELINE-3D §4.1 preset) is emitted only for props promoted to shared packs. Documented deviation from PIPELINE-3D §1 (shared-pack rule), recorded as D-008.
- Every generator script begins with `bpy.ops.wm.read_factory_settings(use_empty=True)` and asserts an empty scene (`--factory-startup` alone leaves the default Cube/Light/Camera — A5 probe).
- Rig: one armature `<subject>` (data `<subject>_rig`), root bone `Root`, bones exactly per spec §25.4 (`Pelvis, Spine_01, Spine_02, Chest, Neck, Head, Clavicle_L/R, UpperArm_L/R, LowerArm_L/R, Hand_L/R, Thigh_L/R, Shin_L/R, Foot_L/R, Toe_L/R, Weapon_R, Weapon_L_Helper, Mantle_01..n`). Player sockets (deform bones, no weights): `Weapon_R`, `Weapon_L_Helper`, `LockOn`, `VFX_Chest`, `VFX_Hand_L`, `VFX_Hand_R`, `VFX_Foot_L`, `VFX_Foot_R`, `VFX_Head`. Non-exported helpers (`use_deform=False`): `IK_Foot_L/R`, `Pole_Knee_L/R`, `IK_Hand_L`. Weapon rig sockets: `wpn_root` (grip, coincides with `Weapon_R`), `wpn_base`, `wpn_mid`, `wpn_tip`, and `wpn_hook` (Thorn Glaive only); the hit capsule chain is the consecutive socket pairs (Vigil/Maul: base→mid, mid→tip; Glaive: base→mid, mid→tip, tip→hook). Non-deform sockets are dropped by both exporters.
- Actions: one per clip, `use_fake_user=True`, one OBJECT slot (`act.slots.new(id_type='OBJECT', name=arm.name)`; assign `ad.action` and `ad.action_slot`), explicit frame range. Names `<subject>[_<weapon>]_<clip>` lowercase snake with subjects `unfinished, morrowfang, avel, behemoth, orra, pell, veyr, odran, effigy` and weapon tokens `vigil, maul, glaive` (e.g. `unfinished_vigil_light_01`, `unfinished_dodge_fwd`, `morrowfang_chain_pounce`, `morrowfang_chain_pounce_miss`); looping clips carry `loop`. **Blender 5.2 has no `Action.fcurves`**; use `layers/strips/channelbag`.
- Semantic metadata (§25.7): Action pose markers `bw_contact_start`, `bw_contact_end`, `bw_foot_plant_{l|r}_{start|end}`, `bw_vfx_<cue>`, `bw_sfx_<cue>`, `bw_interrupt_{start|end}_<class>`, `bw_hitbox_hint_<name>`; Action custom props `bw_root_motion_policy`, `bw_clip_kind`, `bw_loop`. The exporter writes `a_<clip>.meta.json` beside the FBX (`clip, frameStart, frameEnd, fps:60, rootMotionPolicy, rootCurve60:[[x,z]…], footPlants, contactWindow, vfx, sfx, interrupts, hitboxHints`), zeroes the Root XZ F-curves before FBX export (motor-applied displacement, A3 §3.5), and indexes every clip in `Docs/ASSET_MANIFEST.json`. Unity attack data stays authoritative; the importer warns on divergence.
- Custom-property conventions consumed by `Tools/blender` validators and exporter: armature `library_id`, `pfs_forward="-Y"`, `bw_required_clips` (comma-separated clip tokens; `validate_actions` fails `missing action` for each absent `<subject>_<token>`), `bw_mantle_count` (int, default = count of `Mantle_*`), `bw_rig_type`; mesh `bw_expected_materials` (int → `unexpected material count`); Action `bw_meta` (JSON with the §25.7 keys `clip, frameRange, rootMotionPolicy ∈ none|xz|xz_y|full, movementCurve, footPlants, contactWindow, hitboxEvents, vfxEvents, soundEvents, interruptWindows`) — the on-disk carrier that `export_all.py` copies into `Docs/ASSET_MANIFEST.json` and `a_<clip>.meta.json`. `pfs_version` and `pfs_source_sha256` are stamped by the exporter. Validators (`Tools/blender/validate_*.py`, codes in `Docs/WaveB/BLENDER_PIPELINE_report.md` §2) are stricter than §25.9's minimum and are binding on B4/B5.
- Material slots `m_<subject>_<family>` with family ∈ {hide, iron, brass, glass, wood, stone, mud, cloth, wax, bone, **amber**, **chain**} mapped to `SurfaceFamily` {Flesh, Iron, Brass, Glass, Root, Stone, Mud, Cloth, Wax, Bone, **Glass**, **Iron**}; hurtbox capsules inherit the dominant material's family.
  `amber` and `chain` were ruled canonical by **D-022** on 2026-09-06 and this list was never updated — landed 2026-09-21 (Wave F, F1). `amber` maps to `SurfaceFamily.Glass` because it *is* the emissive glass core; `chain` maps to `Iron`. **Binding goes through the generator's published slot mapping, never through a name coincidence between the FBX and a project material** — D-022 said so and F1 proved why: Morrowfang's amber was authored into the `glass` slot before `amber` existed as a name, so a name match would have bound nothing at all. The prefab generator verifies every renderer slot landed on a mapped project material and refuses to save otherwise, because an embedded FBX material passes the §28.2 gate on its own (its asset path is the FBX).
- Boss hit sockets are `Hit_<Part>_<A|B|C>` — the quadruped equivalent of the player weapons' `wpn_*` chain, and the reason bosses keep `optimizeGameObjects` off at import (the sockets must survive as real transforms). Ruled by D-022, recorded here 2026-09-21 because five more wardens follow. Lowercase `socket_*` was rejected: it violates the rig's bone-name rule, and a naming preference is not worth breaking a validator that catches real defects.
- Rendering Layers reserved: `Characters` (rim light + outline mask), `Player` (high-contrast outline), `FloorCues` (decals). Outline = full-screen Render Graph edge pass (depth + normals, `Full Screen Pass Renderer Feature`, before transparents) plus a player-only inverted hull for the accessibility outline (D-016).
- Fonts: Alegreya SC (display) and Inter (body), OFL-1.1, unmodified, license text shipped in Credits and `Third Party Notices.md` (D-015).
- Custom properties on the root: `library_id`, `pfs_forward="-Y"`, `pfs_version`, `pfs_source_sha256`.
- Sources: `Q:\PFS-Media\source\<category>\bellwrought_<subject>\bellwrought_<subject>.blend` + `.asset.json` (`origin: self`, `LicenseRef-PFS-Proprietary`, `redistributable: false`). Exports: `Assets\Bellwrought\Art\Generated\<Category>\<subject>\` + `.meta` + `<file>.export.json {source, sourceSha256, dccVersion, exporter, exportedUtc, settingsHash}`. Previews and turntables: `Q:\PFS-Media\artifacts\BELLW\previews\<subject>\`.
- Stale detection: source SHA-256 ≠ sidecar → fail; mtime newer → warn (fail under `-Strict`). FBX bytes are non-deterministic; never hash-gate exports.
- Materials `m_<subject>[_<part>]`, textures `t_<subject>_<map>.png` (`_bc _n _orm _e`), metal-rough PBR, URP Lit.


Player clip list (B4, 2026-09-05; one list, pinned): attack clips are named by `AttackDefinition.ClipName` in
`Data/Weapons/attacks.json` (`unfinished_<weapon>_{light_01,light_02,light_03,heavy,heavy_charged,dodge_attack,guard_counter,utility}`,
`unfinished_vigil_art_{stance_loop,deflect_cut,timeout_cut}`, `unfinished_maul_art_{leap,land}`, `unfinished_glaive_art_part_{01,02,03}`);
shared clips `unfinished_{idle_loop,walk_<n|ne|e|se|s|sw|w|nw>_loop,run_loop,turn_l,turn_r,dodge_<fwd|back|left|right>,
hurt_<front|back|left|right|heavy|knockdown>,heal,death,victory,grabbed,interact}`; per weapon
`unfinished_<w>_{idle_loop,equip,charged_hold_loop,guard_enter,guard_loop,guard_impact,deflect,guard_exit,guard_break}` (+ `unfinished_glaive_art_recover`).
`Art/Generated/Player/clips.json` is the delivered inventory; rows with `aliasOf` are duplicates kept only until `PlayerClipTable`
adopts the canonical names (`unfinished_dodge` -> `dodge_fwd`, `hurt_light` -> `hurt_front`, `guard_break` -> `vigil_guard_break`,
`vigil_art_stance` -> `vigil_art_stance_loop`, `<w>_heavy_charged_hold` -> `<w>_charged_hold_loop`). Locomotion clips are authored at
walk 1.875 m/s and run 3.833 m/s; the player scales playback by the ratio to BALANCE speed (rule in `clips.json.locomotion`).
Preview path: `rebuild_art.ps1` passes `--preview-dir <previews>\<subject>`; `export_all.py` does not nest a second `<subject>` when
the directory already ends with it. `validate_art.ps1` invokes `validate_exports.py` with the source `.blend` loaded and
`--exports <dir> [--strict]`; `--source` defaults to the loaded file and `--report` is optional.

## 14. Evidence and naming

- Captures: Q: `Q:\PFS-Media\artifacts\BELLW\qa-captures\<category>\<yyyy-mm-dd>_<build7>_<profile>\` with `cap_<scenario>_<camera>_t<nn>.mp4`, `_strip.png`, `<scenario>_t<nn>.analysis.json`, `.record.json`, `player.log`; repo `Captures\<Category>\*.record.json` (+ analysis ≤ 200 KB) and `Docs/CAPTURE_INDEX.md` rows regenerated from records. `captureId = <date>_<build7>_<scenario>_t<nn>`.
- Test results: `TestResults\EditMode|PlayMode\<stamp>.xml` (committed when ≤ 1 MB) + `.md` summary.
- Builds: `Builds\<profile>\` local; release archive `Q:\PFS-Media\artifacts\BELLW\builds\PFS_BELLW_ReleaseWin64_v<M>.<m>_<date>.zip`; `Builds\release\<build7>.json` committed with SHA-256 and size.
- Scenario names exactly as spec §26.4; `ScenarioDefinition` JSON per A6 §3.1.
- Critic cycles: `Reports/CriticCycles/cycle-<n>_<date>_<build7>.md` per A6 §8.1; final rescore enforced by `verify_release.ps1 -FinalGate` (hash + commit match).

## 15. File ownership — Wave B (write agents)

| Agent | Owns (write) | Read-only elsewhere; must not touch |
|---|---|---|
| B1 Core/Build/Save/Tooling | `Scripts/Core`, `Scripts/Save`, `Scripts/Editor` (build/content commands, validators, importers), `Tests/EditMode/Core`, `Tools/*.ps1`, `Tools/analyze/*.py` | `Packages/manifest.json`, `ProjectSettings/*`, `Scripts/Contracts` (root only; request changes) |
| B2 Player Combat | `Scripts/Player`, `Scripts/Combat`, `Data/Weapons`, `Tests/EditMode/Combat`, `Tests/PlayMode/Combat` | Contracts, Input, Camera |
| B3 Camera/Input | `Scripts/Input`, `Scripts/Camera`, `Input/*.inputactions`, `Tests/*/Input`, `Tests/*/Camera` | Player, Combat |
| B4 Player/Weapon Blender artist | `Tools/blender/**` (shared library modules by agreement with B5), `Q:\PFS-Media\source\characters\bellwrought_unfinished\`, `source\weapons\bellwrought_*`, `Assets/Bellwrought/Art/Generated/Player|Weapons` (+ `.meta`), previews on Q: | boss art |
| B5 Morrowfang vertical slice | `Assets/Bellwrought/Bosses/Morrowfang/**`, `Scenes/Bosses/Morrowfang.unity`, `Data/Bosses/Morrowfang`, `Q:\...\source\bosses\bellwrought_morrowfang\`, `Tools/blender/bosses/morrowfang/`, `Tests/*/Bosses/Morrowfang`; shared boss framework `Scripts/Bosses` (B5 authors the framework in Wave B; Wave C agents extend by data) | player, camera |
| B6 Presentation/Combat-QA | `Scripts/UI`, `Scripts/Audio`, `Scripts/VFX`, `Scripts/Accessibility`, `Scripts/Diagnostics`, `Scripts/Capture`, `Scenes/CombatLab.unity`, `Scenes/CaptureStage.unity`, `Prefabs/UI`, `Audio/**`, `Art/VFX`, `Tools/audio/*.py` | combat truth |
| Root | `Scripts/Contracts`, `Packages/manifest.json`, `ProjectSettings/*`, `Scenes/Bootstrap.unity`, `Docs/**` (except WaveA reports), integration commits | — |

Scenes and prefabs: one per commit; never two agents on the same `.unity`/`.prefab`/manifest/ProjectSettings/Contracts file. Concurrent write-heavy agents run in git worktrees and hand back branches; the root integrates.
