# B2 — Player Combat Engineer report (F1-02)

Agent: B2 (Wave B write agent). Repo: `C:\PFS\projects\bellwrought` (Unity 6000.3.21f1). Run 1 2026-09-05 10:35–11:20 (terminated
by the usage limit mid-work); run 2 2026-09-05 13:00–14:05 resumed from the files on disk. No git, no Unity, no Blender run by
this agent (WAVE_B_RULES §2); every claim below is "compiles offline with Unity's own Roslyn" or a data cross-check. Nothing
under `C:\Users\phoen\OneDrive\**` was touched.

## Status log
- Run 1: read WAVE_B_RULES, CLAUDE.md, AGENTS.md, SHARED_CONTRACTS §1–§15, DECISIONS (D-006/7/9/17), TASK_LEDGER F1-02, QA_MATRIX,
  ATTACK_CATALOG, WEAPON_MATRIX, BALANCE, A3 report §1–§12, root reconciliation notes, Contracts/*.cs, Core/*.cs,
  Editor/ContentGenerators.cs, spec §10/§12/§13/§15/§24.8/§25.7/§26.4. Wrote Combat (16 files + asmdef), Combat/Editor (2),
  Player (9 + asmdef), Player/Editor (2), attacks.json, EditMode Combat tests (asmdef + 4), PlayMode Combat asmdef, Support (asmdef + 6).
- Run 2: re-read every run-1 file; read B1/B3/B5/B6 reports, QA_MATRIX ids, A3 §10.2/10.3, SHARED_CONTRACTS §2–§9, ATTACK_CATALOG,
  BALANCE §1–§6. Fixed the Player.Editor asmdef; cross-checked attacks.json against the catalog (5 art-row deviations found and
  fixed); added the boss-guard path and a deferred-hit frontal check to the resolver; PlayMode seams (CombatWorld mask Bind,
  PlayerController.EnsureBuilt, ScriptedInput clock, ScriptedAttacker as a step, TestAttacks); EditMode E05–E11, E29–E31 + boss
  guard; PlayMode P04–P12, P37 (sim half), P38 (motor half); -WarnAsError compiles of all 7 owned assemblies; this report.

```
Result: PARTIAL
```
Every F1-02 deliverable exists and compiles offline with `-WarnAsError` (0 errors / 0 warnings in the 7 assemblies I own and
their 4 dependencies); the data cross-check passes on all 372 compared fields. PARTIAL, not COMPLETE, because (a) nothing
Unity-side ran — no import, no `.meta`, no Test Framework XML, no generated `Data/Weapons/**/*.asset`, no `TheUnfinished.prefab`
— and (b) a handful of tests sweep synthesized placeholder tracks whose geometry only an execution can confirm (risk 2).

## Work completed

**Combat kernel (`Bellwrought.Combat`, `Assets/Bellwrought/Scripts/Combat/`, refs Contracts + Core)**
- Data: `AttackDefinition` (ScriptableObject; every A3 §4.1 field with the root amendments — `DeflectableBy`, `perfectGuardBreakDamage`,
  flat `guardPressure`, `guardPierceFraction`, `InterruptClass`, `DamageClass`, `GuardDamageClass` (D-009), `accessibilityCueId`,
  `contactSocketIds`; seconds authored, ticks derived once with `Sim.TicksFromSeconds` and cached; `HitWindow.newInstance` /
  `skipTargetsHitByParent`; `ContactBandRule`; charged lerps; `HashId` = FNV-1a 32 over UTF-16, byte-identical to B5's `StableHash.Of`),
  `WeaponDefinition` (BALANCE §6.1 modifiers, counter window, socket-pair capsule chain, 8 core moves + art parts),
  `CombatRulesDefinition` (every resolver knob from BALANCE §1/§3/§4 + §24.8 impulse caps + D-009 class table),
  `PlayerBaselineDefinition` (BALANCE §1–§4 + A3 §1.2 state durations + buffer ticks). All numbers live in
  `Data/Weapons/attacks.json` (`bellwrought.attack-catalog/1`) — none are C# constants.
- Hit truth (D-006): `HitShapeTrack` (60 Hz root-space capsule chain, `Synthesized`/`Baked` source flag, bounding radius, V-7 validation),
  `HurtboxTrack` (named capsules with zone/surface/exposure, static or per-clip), `HitShapeSynthesizer` (deterministic placeholder
  tracks from the weapon chain + `ProceduralArc` until B4's clips are baked by `HitShapeBaker`), `CapsuleMath` (Ericson segment
  distance, overlap with contact point/normal, yaw transforms), `HitDetection` (`ISimulationStep`; sweeps every open window of every
  `IAttackTrackSource` from the tick−1 pose to the tick pose with `maxSweepStepMetres` sub-sampling, one request per (instance,
  target), `HitboxActivated/Deactivated`, close-call `Dodged(false)` + Toll, replay hash).
- `CombatResolver` (`ISimulationStep`; SHARED_CONTRACTS §5.2 order: validity → team → director → `IHitReceiver` veto → uniqueness →
  wall linecast → invulnerability (`Dodged(iframe)` + clean-dodge Toll) → 0.48 s post-hit protection (`piercesPostHitProtection`) →
  `HitContact` → 125° frontal test → perfect guard (press−2 ≤ contact ≤ press+8, `DeflectableBy`, once per instance, Answering Cut
  stance) → ordinary guard (20% residual, flat pressure / stability, counter window, GuardBroken at 0 stamina) → **boss-guard path
  (new, D-009 / B5 risk 3)** → 2-tick deferral for unguarded guardable hits on a non-guarding player (`OnGuardPressed` resolves them
  as perfect within the late grace, now with the frontal/deflectable check) → `Finalize` (DamageResult-driven stats, Break with
  weapon × zone × recovery ×1.25, hyperarmor = damage with `ReactionKind.None`, Toll bookkeeping, capped hit-stop/impulse, one
  `Died`, `DeathScreenRequested` at +1.20 s). `ICombatDirector` flags (Intro/PhaseTransition/Practice). FNV-1a 64 replay hash.
- `CombatWorld` (the one Combat MonoBehaviour: hosts `IWorldQuery` + `HitDetection` + `CombatResolver`, registers the two driver
  phases; **new** `Bind(driver, rules, world, arenaSolidMask, arenaLowMask)` for fake worlds). `CatalogLoader` (JSON → definitions
  through a factory: assets in the generator, `CreateInstance` in tests), `AttackValidator` (V-1..V-20 + catalog cross-checks:
  ids unique/regex, weapon bindings, tick sums, combo inside recovery, D-009 guard-pressure equality, ranges).
- Interfaces beyond Contracts (`CombatInterfaces.cs`): `IAttackTrackSource`, `ITollAccount`, `IGuardOutcomeReceiver`, `IAttackFeedback`,
  `IDeflectStance`, `IRecoveryStateProvider`, **`IBossGuard` (new)**, `ICombatDirector` + `DefaultCombatDirector`, `ReplayHash`.

**Player (`Bellwrought.Player`, `Assets/Bellwrought/Scripts/Player/`, refs Contracts + Core + Combat; never Input/Camera)**
- `PlayerStateMachine`: the 35 `PlayerState`s (A3 §1.2) tick-driven, every `AttackInstanceId` minted here; light chain, heavy branch
  at `branchAt` → `ChargeHold` (auto-release at full, early release resumes the neutral heavy), dodge (i-frames, late cancel, dodge
  attack from tick 23), guard family (enter 2 ticks, loop, impact, deflect, exit, break 1.15 s, counter window per weapon), heal
  (application at 0.78 s, interrupt keeps the charge), the three Weapon Arts (Answering Cut stance/deflect/timeout, Funeral Drop
  leap/land with outer-ring instance, Reaping Passage hit-gated parts + recover), hurt light/heavy/grabbed, death, control lock
  (held guard resumes with no perfect window), victory, interact; cancel windows from data; `IPlayerObservable` facts (committed
  state, guard streak 4 s, retreat 1.5 s, recent actions) with no input types.
- `PlayerMotor` (planar capsule sweep through `IWorldQuery`, move-to-contact-minus-skin + 3 slides, authored smoothstep displacement
  in the acceptance frame, knockback, Funeral Drop leap target rule, correction caps, soft-body push against boss volumes swept along
  wall tangents, `BodyOverlapPersisting` at 0.5 s, prev/cur pose for interpolation and for HitDetection's tick−1 pose),
  `PlayerResources` (health/stamina/Toll/Phials: Souls-rule spend, 0.62 s regen delay, 1.05 s exhaustion, 30/10 per s regen, every
  BALANCE §4 Toll source with its cap, 8 s decay to the 25 floor, Practice exempt), `InputBuffer` (tick-measured buffers per action,
  §3 priority, held polling, `IngestSink` for `.bwrec`), `LockState` (toggle/switch with 250 ms cooldown, soft-lock candidate),
  `PlayerCombatant` (the facade implementing `ICombatant/IDamageable/IGuardSource/IAttackTrackSource/IPlayerObservable/ITollAccount/
  IAttackFeedback/IDeflectStance/IGuardOutcomeReceiver`), `PlayerCore` (pure-C# aggregate, driver phase registration),
  `PlayerController` (scene host: builds the core from data assets, `Bind(CombatWorld, IInputSource)`, `SetInputSourceBehaviour`,
  **new** `EnsureBuilt()`, render interpolation of the visual root, forwards state entries to `IPlayerAnimationDriver`s),
  `PlayerAnimation.cs` (`IPlayerAnimationDriver`, `PlayerClipTable` naming `unfinished[_<weapon>]_<clip>`, placeholder
  `PlayerAnimatorDriver`).

**Data (`Assets/Bellwrought/Data/Weapons/attacks.json`)** — rules block, player block, 3 weapons (chains from the A5 socket pairs:
Vigil 2, Maul 2, Glaive 3), 32 weapon rows + `player.dodge` + `player.phial`. Cross-checked against `Docs/ATTACK_CATALOG.md` by a
script over every numeric column (damage/Break min–max, stamina or Toll, wind-up, first and second active window, recovery min–max,
combo window, correction cap, charge thresholds, weapon binding): **32/32 rows OK, 372 fields, 0 mismatches**
(`Logs\offline\b2\catalog_crosscheck.log`). Deviations found in run 1's data and fixed this run: `vigil.art.deflectcut`,
`vigil.art.timeoutcut`, `glaive.art.part1/2/3` had `windUpEnd` set to the active start (0.14/0.18/0.20/0.18/0.22) instead of the
catalog wind-up column (0.10/0.14/0.16/0.14/0.18); `trackingEnd` follows. Deliberate non-catalog content (all marked in `notes`):
guard pressure per player row = D-009 class value (light 10 / heavy 30 / charged 45 / shove 40 / guard-counter 35; validated
equal), cancel windows, motion curves, hyperarmor windows, `ProceduralArc` placeholders, hit-stop/impulse values inside the §24.8
caps, band scalars (Maul haft 0, Glaive shaft 0.8 on lights / 0.55–0.70 on Funeral Pin), Deadfall debris and Funeral Drop outer
ring as `newInstance` windows with the spec ratios (15%; 18/104 and 34/180). Counting note: A3 says "33 rows"; the catalog has
32 weapon rows, plus dodge and phial = 34 definitions (the EditMode pin asserts 34).

**Generators (D-017)** — `Bellwrought.Combat.Editor.WeaponDataGenerator` `[ContentGenerator(100, Name="WeaponData")]`: parses
attacks.json, creates-or-updates `Data/Weapons/rules/CombatRules.asset`, `rules/PlayerBaseline.asset`, `<weapon>/<weapon>.asset`
×3 and `<weapon|player>/<id>.asset` ×34 (GUIDs kept on rerun), binds imported clips by name from `Art/Generated/Player`
(`object|stack|clip` → last token; V-1/V-2 length/hash), synthesizes placeholder tracks where no baked track exists (warns),
runs `AttackValidator.ValidateCatalog` (ctx.Error per problem), menu `Bellwrought/Content/Regenerate Weapon Data`.
`Bellwrought.Player.Editor.PlayerPrefabGenerator` `[ContentGenerator(200, Name="PlayerPrefab")]`: loads the data assets (errors if
WeaponData did not run), builds `Prefabs/Player/TheUnfinished.prefab` — `PlayerController` configured with baseline/rules/dodge/
phial/3 weapons, `Visual` = `sk_unfinished.fbx` instance when present else a placeholder capsule (colliders removed, a `Facing`
nose), `Animator` (root motion off) with `TheUnfinished.controller` (one state per imported clip named exactly like the clip,
**new**: enum-named alias states for the weapon-independent clips and the `Speed/StrafeX/StrafeY/ChargeFraction/Locked`
parameters B6's driver writes), `PlayerAnimatorDriver`; cross-checks `clips.json` / `a_*.meta.json` tick lengths against
`PlayerClipTable.ForEachRequiredClip` (warnings on missing/mismatched). **The asmdef now references `Bellwrought.Combat.Editor`**
(root's reported CS0234 is gone); CS0649 on the JSON entry class fixed for `-WarnAsError`.

**Tests** — EditMode `Bellwrought.Tests.EditMode.Combat` (15 files, 61 `[Test]` methods; QA canonical name + the A3 EM_* names):
| QA | Canonical | Implementing tests | Proves |
|---|---|---|---|
| E01 | `AttackTimelineTests.Validate_EventTimesInsideImportedClipDuration` | `EM_AttackTimeline_AllPlayerDefinitionsValidate` (34 defs, 3 weapons, 0 problems), `_ShortenedClipFails`, `_RenamedClipFails` (name + hash), `_SpecValuesMatch` (34-row pin incl. weapon modifiers, charge thresholds, baseline, rules), `Timeline_EventsWithinClip`, `IdHash_IsStableFnv1a` | V-1..V-20, numbers |
| E02 | `HitboxSampleTests.Interpolate_CapsuleEndpointsBetweenSamples` | `EM_Sweep_InterpolatesBetweenTicks`, `EM_Sweep_ThinTargetBetweenSamplesIsHit` (26 offsets), `EM_Sweep_NoHitOutsideActiveWindow`, `EM_Contact_HandBuiltTrack_WithinOneTick` (17.5 ± 1) | sweep |
| E03 | `CombatResolverTests.OneHitPerAttackInstance` | `EM_OneHit_PerTargetPerInstance` (Reaper's Arc, 5 hurtboxes → 2 hits), `EM_OneHit_NewInstancePerWindow`, `Resolver_DuplicateRequestsAreRejected`, `_WallLinecastBlocksDamage` (ArenaLow passes), `_SameTeamAndDeadAreRejected`, `EM_Determinism_ReplayHashMatches` | uniqueness, walls, hash |
| E04 | `DamageFormulaTests.HealthAndBreakDamage_MatchSpecTables` | `EM_Damage_ChargedLerp` (72/86→88/112, hold→fraction, recovery 75→87), `EM_Damage_BreakMultiplierAndZone` (64.68; recovery ×1.25; haft 0), `EM_Damage_ContactBand` (0.55/0.70 × 0.90), `Guard_ResidualIsTwentyPercent` | formulas |
| E05 | `StaminaTests.SpendAndRegen_UsesSpecRates` | `EM_Stamina_CommitAtAcceptanceAndClamp` (10 → dodge accepted → 0, exhaustion 63 ticks, 0.5/tick, guard 10/s, 37-tick regen delay), `EM_Stamina_DodgeRefusedAtZero` | stamina |
| E06 | `GuardAngleTests.FrontalArc125_RearBypasses` | `EM_Guard_Angle` (±62° guard, 63° and 180° land) | arc |
| E07 | `GuardPressureTests.FlatStaminaDamage_GuardBreakAtZero` | `EM_Guard_Pressure` (20/1.00, 20/1.10, 20/0.82; health 4.8; counter window), `EM_Guard_BreakAtZeroStamina` (GuardBroken, 69 ticks, buffer cleared, no re-guard) | D-009 flat |
| E08 | `PerfectGuardWindowTests.TimestampBoundaries` | `EM_PerfectGuard_TimestampBoundaries` (P+8 / P+9 / P−2 / P−3 / rear / held re-press), `EM_PerfectGuard_LatePressByTimestamp` (timestamp vs observation vs the 2-tick deferral), `EM_PerfectGuard_OncePerInstance` (Toll +14 once, Break 24), `EM_PerfectGuard_DeferredFinalize` (HitContact at T, HitLanded at T+2 / PerfectGuarded stamped at the press) | window |
| E09 | `DodgeWindowTests.InvulnerabilityBoundaries` | `EM_Dodge_Boundaries` (ticks 9/10/22/23, late cancel 29 not 28, dodge attack at 23 not 22, 37 ticks, 3.35 m), `EM_Dodge_BufferWindow` (press+9 accepted, press+10 dropped) | dodge |
| E10 | `TollTests.GainCaps_OncePerInstance_NoGainInIntroTransitionDeath` | `EM_Toll_CapsAndOncePerInstance` (perfect once, close-call cooldown + 3/instance, chain void on damage / +8, recovery heavy once, dodge follow-up once ≤ 1.0 s, cap 100), `EM_Toll_DecayAndFloor` (480 ticks → 5/s → 25; Practice exempt), `EM_Toll_NoGainDuringIntroTransition` (director + frozen) | Toll |
| E11 | `WeaponArtTests.CostsAll100_RequiresFull` | `EM_WeaponArt_CostAndGate` (99 refused NoToll, 100 costs all), `EM_WeaponArt_ReapingPassageGating` (miss → recover 42 ticks; hits gate parts, one hit per part, distinct instances), `EM_WeaponArt_AnsweringCutAutoDeflect` (frontal deflectable → PerfectGuarded + DeflectCut + Break 24; rear lands + Missed; undeflectable lands; timeout at 60) | arts |
| E29 | `MotorTests.WallSlideNoJitter_SoftBodyNeverIntoWall` | `EM_Motor_WallSlideNoJitter` (600 ticks into a corner: < 1 mm variance, never inside; single-wall slide keeps tangential motion), `EM_Motor_SoftBodyPushNeverIntoWall` (push resolves along the tangent, never through ArenaSolid, no report) | motor |
| E30 | `InputBufferTests.PriorityHitStopAndClearing` | `EM_Buffer_Priority` (dodge > light, light > phial, art > utility/heavy, heavy > light, inside a cancel window), `EM_Buffer_SurvivesHitStop` (real `CombatClock`: six frames inside 0.10 s yield no tick; buffer age is ticks), `EM_Buffer_ClearedOnHurtAndLock` (cleared at Hurt entry, honoured at exit; ControlLock entry/return; held guard resumes without a window) | buffer |
| E31 | `DeathAndPostHitTests` | `EM_Death_SingleLethalEvent` (one Died, second Ignored(Dead), buffers/hitbox cleared, Toll 0, DeathScreenRequested at +72), `EM_PostHit_Protection` (+28 ignored, +29 lands, pierce at +5), `EM_Hyperarmor_DamageWithoutReaction` (Maul heavy 0.40–0.73 s: Medium → damage, no reaction; Heavy → HurtHeavy; outside the window → interrupted) | death |
| — | `BossGuardTests` | `EM_BossGuard_FrontalHitDrainsMeterByClass_NotHealthOrBreak` (10/30/45/40/35, residual 20%, no Break, no reaction), `_BreaksAtZero_ThenTakesFullDamage`, `_RearHitBypasses_AndUnguardableIgnoresTheMeter` | D-009 boss guard |

PlayMode `Bellwrought.Tests.PlayMode.Combat` (11 files, 26 `[UnityTest]`s + `CombatLabRig`) — real `SimulationDriver` +
`CombatWorld` + `PlayerController` components, the catalog compiled in memory from attacks.json, `PlanarFakeWorldQuery` through
`CombatWorld.Bind(..., masks)`, driver paused and stepped through `ICombatClockControl.Step`, boss actors in the BossBrains phase:
| QA | Canonical | Implementing | Proves |
|---|---|---|---|
| P04 | `PlayerMotorTests.MoveAndAim_Independent` | `PM_Player_MovesAndAimsIndependently` | +X 60 ticks while aiming −Z: x = 4.37 ± 0.03 (ramp), facing −Z ± 1°, observable Moving/Idle, visual root follows on a real frame, aim change keeps the movement |
| P05 | `WeaponTests.EachWeaponEquips` | `PM_Weapon_EachEquips` | each weapon: 8 core + 3/2/3 art definitions, chain 2/2/3, multipliers on motor/combatant, every definition registered, a light runs that weapon's definition; no swap mid-attack |
| P06 | `PlayerStateTests.EveryMoveEntersAndExitsValidStates` | `PM_Moves_EveryMoveEntersAndExitsValidStates_{Vigil,Maul,Glaive}` (16–17 cases each: light, chain, heavy tap, charged, dodge, dodge attack, guard, impact+counter, deflect, guard break, utility, art paths, phial, hurt light/heavy, hurt inside a light) → exact state path + return to Locomotion within budget ± 1 tick; `PM_Determinism_ReplayHashMatches` (same tick-scheduled kit through `SimulationDriver.Advance` at 1/60, 1/30, 1/120 and irregular deltas with a 0.1 s hitch → identical 300 per-tick hashes; a shifted guard press → different) | paths, determinism |
| P07 | `HitboxTests.HitboxDamagesOnce` | `PM_Hitbox_DamagesOnce` | Reaper's Arc over 3 hurtboxes: one HitLanded, −46 health, Break 48 × 0.90, one request, one activate/deactivate |
| P08 | `HitboxTests.WallBlocksMeleeSweep` | `PM_Wall_BlocksMeleeSweep` (ArenaSolid: DamageReason.Wall; ArenaLow: lands), `PM_Attack_NoDriftThroughWall` (L1→L2→L3 into a wall stops at the 0.02 m skin, never inside) | walls |
| P09 | `GuardTests.BlocksFront_FailsRear` | `PM_Guard_FrontBlocksRearFails` | front: Guarded 4.8 / 20 stamina / GuardImpact / hit-stop + impulse; rear: 24 + HurtLight |
| P10 | `PerfectGuardTests.SucceedsAndFailsAtBoundaries` | `PM_PerfectGuard_Boundaries` (−8 / −9 / +2 / +3 ticks → perfect / normal / perfect / hit), `PM_PerfectGuard_LatePressWithinGraceCounts` (timestamp before, observed after) | window |
| P11 | `DodgeTests.InvulnerabilityBeginsAndEnds` | `PM_Dodge_IFramesBeginAndEnd` | `IsInIFrames` flips at ticks 10 and 23; contacts at 9/10/22/23 → hit/dodged/dodged/hit; clean dodge opens the Toll window |
| P12 | `PhialTests.HealAppliesAtAnimationEvent` | `PM_Phial_AppliesAtEvent` | 40 at ticks 46/47, 82 at 47 (0.78 s), charge 3→2 then, 35% speed, Finished at 69; interrupt keeps the charge; no charge → refused |
| P37 | `ContactTests.DiscrepancyWithinOneTick` | `PM_Contact_DiscrepancyWithinOneTick` | sim half: contact instant 17.5 ± 1 (and 27.5 ± 1 with a moving target), HitboxActivated carries the first-tick world capsule, deactivate at the window end |
| P38 | `MotorTests.BossBodyNeverTraps` | `PM_Motor_BossBodyNeverTraps` | boss body pressed into a cornered player 120 ticks: never inside ArenaSolid, BodyOverlapPersisting by 0.5 s, IBodyOverlapResolver told |

Support (`Bellwrought.Tests.Combat.Support`, runtime test assembly): `CombatHarness` (scene-free world in phase order), `FakeClock`,
`PlanarFakeWorldQuery` (masked walls), `DummyTarget` (Break dummy stand-in, now also `IBossGuard`), `ScriptedAttacker` (now an
`ISimulationStep`), `ScriptedInput` (tick-scheduled intents with separate press timestamps; now clock-driven for the driver),
`TestAttacks` (shared boss attack factory, `Cover`/`Wide` capsules, `LambdaStep`, `TestDirector`), `TrackBuilder`, `EventRecorder`.

## Public surface for Bosses/Capture/Diagnostics (final shape)
- `Bellwrought.Combat.IAttackTrackSource : IAttackSource` — `AttackDefinition ActiveDefinition { get; }` (null outside attack
  states), `long ActiveAttackStartTick { get; }` (the tick of local tick 0), `AttackInstanceId ParentInstance { get; }`,
  `AttackInstanceId InstanceForWindow(int windowIndex)` (parent unless `HitWindow.newInstance`, minted once and cached),
  `void GetRootPose(long tick, out Vector3 position, out float yawDegrees)` (implementations keep at least the previous tick).
  HitDetection's contract: each tick, `local = tick − ActiveAttackStartTick`; a window opens when `local == def.ActiveStartTick(w)`
  (`HitboxActivated` with the first-tick world capsule of that shape set), sweeps `GetRootPose(tick−1) → GetRootPose(tick)` while
  `start ≤ local < end`, closes when `local == end` (`HitboxDeactivated`); a null `ActiveDefinition` closes every open window.
  Final; B5 implements it on `BossEncounter` / `PracticeEffigy` (my `IActiveHitShapeSource` replacement, B5 risk 2).
- `HitShapeTrack` — `Set(chainLength, sampleCount, Vector3[] a, Vector3[] b, float[] radius, ContactBand[] band, int[] shapeSet, HitShapeSource, string clip)`
  (flattened `[tick * chainLength + capsule]`, root frame +Z forward / +Y up / origin at the feet, radius ≤ 0 = absent, ticks past
  the end clamp), `TryGetLocal(int tick, int capsule, out Capsule, out ContactBand)`, `ChainLength`, `SampleCount`, `SampleRate`,
  `BoundingRadius`, `Source`, `SourceClip`, `IsEmpty`, `BandOf`, `ShapeSetOf`, `Validate(firstTick, lastTick, out problem)`, `Clear()`.
- `HurtboxTrack` — `Set(...)`, `CreateStatic(names, zones, surfaces, capsules)`, `TryGetLocal(index, tick[, subTick], out Capsule)`,
  `IndexOf(name)`, `NameOf/ZoneOf/SurfaceOf/ExposedByDefault`, `CapsuleCount`, `SampleCount`.
- `AttackDefinition` (read API) — identity (`Id`, `IdHash`, `Owner`, `BossId`, `Weapon`, `Category`, `ClipName`, `ExpectedClipLength/Hash`),
  timeline seconds + `Ticks` view (`AttackTicks`), `ActiveWindowCount/ActiveWindow(i)/ActiveStartTick(i)/ActiveEndTick(i)/IsActiveAt`,
  `CancelAllowedAt`, `HasHyperarmorAt`, `IsInvulnerableAt`, `InComboWindow`, `InTrackingWindow`, `RecoveryEndTicksFor(charge)`,
  `HealthDamageFor/BreakDamageFor(charge)`, `ChargeFractionForHold(ticks)`, `Motion`, `TurnRateDegPerSec`, `StopsAtArenaSolid`,
  `HitShapes`, `MaxSweepStepMetres`, `Arc`, outcome numbers (`GuardPressure`, `PerfectGuardBreakDamage`, `GuardPierceFraction`,
  `GuardDamageClass`, `Knockback`, `InterruptClass`, `DamageClass`, `PunishClass`, `HitStopSeconds`, `CameraImpulse`, `ImpulseCategory`,
  `Deflectable`, `Guardable`, `DodgeOnly`, `PiercesPostHitProtection`, `OnePerTargetPerInstance`, `ContactBands`), cues/sockets/tags.
  Authoring: `Apply(CatalogAttack)`, `SetHitShapes(track, clipLength, clipHash)`, `static int HashId(string)` (FNV-1a 32, UTF-16).
- `CombatResolver` — `RegisterCombatant/UnregisterCombatant/Find/CombatantAt`, `RegisterAttack/TryGetAttack`, `Resolve(in HitRequest[, def[, windowIndex]])`,
  `OnGuardPressed(guardian, pressTick)`, `Tick`, `Reset`, `Hash`, `HasHit/HasDeflected/IsPostHitProtected`, statistics, `Director`,
  `ArenaSolidMask`, `World`, `Rules`, `Clock`. `HitDetection` — `Register/Unregister/Reset/Tick/Hash/RequestsEmitted`.
  `CombatWorld` — `Bind(driver, rules, world[, solidMask, lowMask])`, `Register/Unregister(ICombatant)`, `RegisterAttack`, `ResetKernel`,
  `Resolver/Detection/WorldQuery/ArenaSolidMask/ArenaBlockingMask/IsCreated`.
- Optional target/attacker interfaces the resolver honours: `IRecoveryStateProvider` (×1.25 Break), **`IBossGuard`** (`IsGuardActive(tick)`,
  `GuardArcDegrees`, `GuardResidualFraction`, `GuardMeter`, `ApplyGuardDamage(amount, in ctx)` → applied, `OnGuardBroken(in ctx)`; the
  resolver publishes `Guarded`/`GuardBroken`, applies residual health through `ApplyHealthDamage`, no Break, no reaction),
  `ITollAccount`, `IGuardOutcomeReceiver`, `IAttackFeedback`, `IDeflectStance`, `IHitReceiver` (Contracts), `ICombatDirector`.
- Capture/Diagnostics hooks: `CombatResolver.Hash` and `HitDetection.Hash` (FNV-1a 64; `ReplayHash.Mix` combines them per tick),
  `HitboxActivated.Shape` = the world capsule at the window's first tick (overlay), `HitContact.TickFraction` = sub-tick contact
  instant, `PlayerCore.Buffer.IngestSink` (every ingested `InputIntent`, for `.bwrec`), `PlayerController.Bind/SetInputSource`
  (`RecordedInputSource` replaces `InputRig` 1:1), `PlayerCore.ResetForAttempt`, `CombatWorld.ResetKernel`, `PlayerResources.SetPools`
  (scenario pools), `PlayerStateMachine.InteractAllowed/EnterControlLock/ExitControlLock/EnterVictory/ReleaseGrab`.
- Animation seam for B6 (Presentation cannot reference Player): `PlayerStateMachine.OnStateEntered(state, attack, tick)` →
  `PlayerController` → every `IPlayerAnimationDriver` on the prefab receives `OnStateEntered(state, clipName, durationTicks, loop, tick)`,
  `OnLocomotion(moving, speedNormalized)`, `SetRate(rate)`; clip names come from `PlayerClipTable.ClipFor` (attack states use the
  definition's `clipName`, e.g. `unfinished_vigil_light_01`; shared states `unfinished_dodge`, `unfinished_heal`, …; guard family per
  weapon `unfinished_<token>_guard_loop`). The generated `TheUnfinished.controller` has one state per imported clip named exactly like
  the clip, alias states named like the `PlayerState` members for the weapon-independent clips (Locomotion, ControlLocked, Dodge,
  GuardBreak, Heal, HurtLight, HurtHeavy, Grabbed, Death, Victory, Interact, ArtGlaiveRecover) so B6's `AnimHashes.ForPlayerState`
  finds them, and the parameters B6's `PlayerAnimationDriver` writes (`Speed`, `StrafeX`, `StrafeY`, `ChargeFraction`, `Locked`).
  Weapon-specific states cannot be reached by enum name (they depend on the weapon), hence request 3.

## Files changed
- Assets/Bellwrought/Scripts/Combat/Bellwrought.Combat.asmdef — new (run 1)
- Assets/Bellwrought/Scripts/Combat/AttackCatalog.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/AttackDefinition.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/AttackValidator.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/CapsuleMath.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/CatalogLoader.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/CombatInterfaces.cs — new (run 1), modified (run 2: `IBossGuard`)
- Assets/Bellwrought/Scripts/Combat/CombatResolver.cs — new (run 1), modified (run 2: boss-guard path `ResolveBossGuarded`; `OnGuardPressed` frontal/deflectable check)
- Assets/Bellwrought/Scripts/Combat/CombatRulesDefinition.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/CombatTypes.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/CombatWorld.cs — new (run 1), modified (run 2: `Bind` overload with layer masks)
- Assets/Bellwrought/Scripts/Combat/HitDetection.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/HitShapeSynthesizer.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/HitShapeTrack.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/HurtboxTrack.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/PlayerBaselineDefinition.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/WeaponDefinition.cs — new (run 1)
- Assets/Bellwrought/Scripts/Combat/Editor/Bellwrought.Combat.Editor.asmdef — new (run 1)
- Assets/Bellwrought/Scripts/Combat/Editor/WeaponDataGenerator.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/Bellwrought.Player.asmdef — new (run 1)
- Assets/Bellwrought/Scripts/Player/InputBuffer.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/LockState.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerAnimation.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerCombatant.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerController.cs — new (run 1), modified (run 2: `EnsureBuilt()`)
- Assets/Bellwrought/Scripts/Player/PlayerCore.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerMotor.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerResources.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/PlayerStateMachine.cs — new (run 1)
- Assets/Bellwrought/Scripts/Player/Editor/Bellwrought.Player.Editor.asmdef — new (run 1), modified (run 2: + `Bellwrought.Combat.Editor` reference)
- Assets/Bellwrought/Scripts/Player/Editor/PlayerPrefabGenerator.cs — new (run 1), modified (run 2: animator parameters, enum-alias states, CS0649 initializers)
- Assets/Bellwrought/Data/Weapons/attacks.json — new (run 1), modified (run 2: 5 art-row `windUpEnd`/`trackingEnd` → catalog values)
- Assets/Bellwrought/Tests/EditMode/Combat/Bellwrought.Tests.EditMode.Combat.asmdef — new (run 1)
- Assets/Bellwrought/Tests/EditMode/Combat/AttackTimelineTests.cs — new (run 1), modified (run 2: 5 spec-pin rows)
- Assets/Bellwrought/Tests/EditMode/Combat/CombatResolverTests.cs — new (run 1)
- Assets/Bellwrought/Tests/EditMode/Combat/DamageFormulaTests.cs — new (run 1)
- Assets/Bellwrought/Tests/EditMode/Combat/HitboxSampleTests.cs — new (run 1)
- Assets/Bellwrought/Tests/EditMode/Combat/StaminaTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/GuardAngleTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/GuardPressureTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/PerfectGuardWindowTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/DodgeWindowTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/TollTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/WeaponArtTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/MotorTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/InputBufferTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/DeathAndPostHitTests.cs — new (run 2)
- Assets/Bellwrought/Tests/EditMode/Combat/BossGuardTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/Bellwrought.Tests.PlayMode.Combat.asmdef — new (run 1)
- Assets/Bellwrought/Tests/PlayMode/Combat/CombatLabRig.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/PlayerMotorTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/WeaponTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/PlayerStateTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/HitboxTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/GuardTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/PerfectGuardTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/DodgeTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/PhialTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/ContactTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/MotorTests.cs — new (run 2)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/Bellwrought.Tests.Combat.Support.asmdef — new (run 1)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/CombatHarness.cs — new (run 1), modified (run 2: attackers stepped via `Tick`, `MakeBossAttack` → `TestAttacks`, `RequestOnPlayer`)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/DummyTarget.cs — new (run 1), modified (run 2: `IBossGuard`)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/FakeClock.cs — new (run 1)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/PlanarFakeWorldQuery.cs — new (run 1)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/ScriptedAttacker.cs — new (run 1), modified (run 2: `ISimulationStep`)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/ScriptedInput.cs — new (run 1), modified (run 2: `Clock`, `Now`, `PendingCount`)
- Assets/Bellwrought/Tests/PlayMode/Combat/Support/TestAttacks.cs — new (run 2)
- Docs/WaveB/B2_player_combat_report.md — new (run 1 stub), rewritten (run 2, this file)
- Not touched: `Scripts/Contracts`, `Scripts/Core`, `Scripts/Editor`, `Scripts/Input|Camera|Bosses|UI|Capture|Diagnostics`,
  `Tests/Fixtures`, `Packages/`, `ProjectSettings/`, `.gitignore`, any `.meta` (0 under my folders), any other agent's report,
  anything under `C:\Users\phoen\OneDrive\**`. Not created (generator output, root runs `regenerate_unity_content.ps1`):
  `Data/Weapons/**/*.asset`, `Prefabs/Player/TheUnfinished.prefab`, `Prefabs/Player/TheUnfinished.controller`.
  Gitignored side effects: `Logs\offline\b2\*`, `Logs\compile_offline_20260905-*.log`. Scratch outside the repo:
  `<scratchpad>\b2\catalog_crosscheck.py`.

## Commands run
- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Combat -OutDir Logs\offline\b2 -WarnAsError` — exit 0 (13:24, again at 13:57 as a dependency)
- `… -Assembly Bellwrought.Player -OutDir Logs\offline\b2 -WarnAsError` — exit 0
- `… -Assembly Bellwrought.Combat.Editor -OutDir Logs\offline\b2 -WarnAsError` — exit 0 (13:25; final 13:59:49 against the final Combat)
- `… -Assembly Bellwrought.Player.Editor -OutDir Logs\offline\b2 -WarnAsError` — first run exit 1 (4 × CS0649 on the JSON entry fields under warn-as-error; the run-1 CS0234 was already gone after the asmdef fix) → initializers added → exit 0 (13:25; final 13:59:54)
- `… -Assembly Bellwrought.Tests.Combat.Support -OutDir Logs\offline\b2 -WarnAsError` — exit 0 (13:57:02)
- `… -Assembly Bellwrought.Tests.EditMode.Combat -OutDir Logs\offline\b2 -WarnAsError` — exit 0 (13:57:07, first pass)
- `… -Assembly Bellwrought.Tests.PlayMode.Combat -OutDir Logs\offline\b2 -WarnAsError` — exit 0 (13:57:12, first pass)
- `uv run --python 3.13 python <scratchpad>\b2\catalog_crosscheck.py C:\PFS\projects\bellwrought` — exit 0 (first attempt exit 1: the parser had let the Morrowfang tables bleed into the Glaive section; fixed the section reset, re-run)
- Read-only: `grep`/`sed`/`find` over `Assets/Bellwrought/**`, `Docs/**`, `Logs/offline/b2/*.log` (compile headers, `.meta` count, determinism grep, asmdef reference sets).
- Not run: git (any), Unity (any), Blender, `regenerate_unity_content.ps1`, `run_*_tests.ps1`.

## Evidence
- `Logs\offline\b2\Bellwrought.Combat_compile.log`, `Bellwrought.Player_compile.log`, `Bellwrought.Combat.Editor_compile.log`,
  `Bellwrought.Player.Editor_compile.log`, `Bellwrought.Tests.Combat.Support_compile.log`, `Bellwrought.Tests.EditMode.Combat_compile.log`,
  `Bellwrought.Tests.PlayMode.Combat_compile.log` — each header `exit: 0 … errors 0; warnings 0; result OK` with `-warnaserror+` in
  the response file; the dependency logs (`Bellwrought.Contracts`, `Core`, `Editor`, `Tests.Fixtures`) in the same folder are 0/0 too.
  The Player.Editor log proves the root-reported `CS0234 'Bellwrought.Combat.Editor' not found` is fixed (the rsp references
  `Logs\offline\b2\Bellwrought.Combat.Editor.dll`).
- `Logs\offline\b2\catalog_crosscheck.log` — `catalog weapon rows: 32  json weapon rows: 32  shared json rows: 2  weapons: 3`,
  `fields compared: 372`, every row `OK`, `RESULT: attacks.json matches ATTACK_CATALOG.md on every compared field`, `exit 0`.
  This is the validator output for the data; `AttackValidator.ValidateCatalog` (V-1..V-20 + tick sums + windows + guard-pressure
  ranges) is the in-engine validator, exercised by `EM_AttackTimeline_AllPlayerDefinitionsValidate` and by the generator (`ctx.Error`
  per problem) — compiled, not executed.
- Determinism contract grep over `Scripts/Combat` + `Scripts/Player` runtime sources (excluding `Editor/`): 0 hits for
  `UnityEngine.Random`, `Time.*`, `System.Linq`, `FindObjectOfType`; the Animator is only *written* by the presentation-only
  `PlayerAnimatorDriver` (never read for gameplay).
- asmdef reference sets: Combat = {Contracts, Core}; Player = {Contracts, Core, Combat}; Combat.Editor = {Contracts, Core, Combat,
  Editor}; Player.Editor = {Contracts, Core, Combat, Player, Editor, Combat.Editor}; Support = {Contracts, Core, Combat, Player};
  EditMode/PlayMode test asmdefs carry `UNITY_INCLUDE_TESTS`, name references only, `autoReferenced:false` — matches SHARED_CONTRACTS §9
  and the `Assemblies_NoForbiddenReferences` rules (editor assemblies may reference anything except tests).
- `.meta` files under my folders: 0 (no hand-authored GUIDs).
- Test inventory: EditMode 15 files / 61 `[Test]` methods (7 are QA canonical wrappers that call the EM_* bodies), PlayMode 11 files
  / 26 `[UnityTest]`s — names listed in the tables above; root runs them and reports the XML.
- Not evidence, explicitly: no Unity import, no `.meta`, no Test Framework XML, no generated data assets or prefab, no PlayMode
  execution, no capture. "Compiles offline + data cross-check passes" is the strongest claim made here.

## Remaining risks
1. **Nothing Unity-side ran.** Root, in order: `open_editor.ps1 -Batch` import (60 new files + 6 asmdefs under my folders);
   `run_editmode_tests.ps1 -Assembly Bellwrought.Tests.EditMode.Combat` (expect 61 methods, all `[Category("F1")]`);
   `regenerate_unity_content.ps1` (`WeaponData` at 100 → 39 assets under `Data/Weapons/`, `PlayerPrefab` at 200 → prefab + controller;
   expect the warnings "no AnimationClips under Art/Generated/Player", "34 attack track(s) are synthesized placeholders",
   "sk_unfinished.fbx absent; placeholder capsule used" until B4's art lands); `run_playmode_tests.ps1 -Assembly Bellwrought.Tests.PlayMode.Combat`
   (26 tests; no camera or graphics needed). The PlayMode tests build their world from `attacks.json` in memory, so they run before the
   generator does.
2. **Tests over synthesized placeholder tracks are the ones most likely to need a geometry tweak on first execution** (never executed):
   `EM_OneHit_PerTargetPerInstance` / `PM_Hitbox_DamagesOnce` (Reaper's Arc sweep over a dummy at 1.6 m), `PM_Wall_BlocksMeleeSweep`
   (Glaive thrust reaching a dummy at 1.5 m), `EM_WeaponArt_ReapingPassageGating` (part1 thrust must land; the assertion tolerates
   parts 2/3 missing), `PM_Determinism_ReplayHashMatches` (asserts the lights reached the dummy at 1.4 m). Everything else uses
   hand-built tracks or direct resolver calls with analytic expectations.
3. **PlayMode determinism is proven over tick-scheduled scripted intents** (`ScriptedInput`) driven through `SimulationDriver.Advance`
   with synthetic frame deltas, not over a `.bwrec` recording at real `Application.targetFrameRate` values; the recording/replay
   path (`RecordedInputSource`, B6/Capture) is not exercised here. `InputBuffer.IngestSink` and `PlayerController.SetInputSource`
   are the seams for it.
4. **P37 is the sim-side half only.** `PM_Contact_DiscrepancyWithinOneTick` checks the contact instant and the overlay capsule; the
   visible-mesh probe (socket error < 0.03 m) needs B4's rig and B6's capture analyzer. V-1/V-2 clip binding is compiled but cannot
   fire until an FBX with clips is imported.
5. **Generators compile-checked only.** `WeaponDataGenerator.LoadOrCreate` (key → `Data/Weapons/<key>.asset`, folder creation) and the
   prefab builder (`PrefabUtility.SaveAsPrefabAsset`, `AnimatorController.CreateAnimatorControllerAtPath`, alias states, parameters)
   touch `AssetDatabase` paths I could not execute. `PlayerPrefab` depends on `WeaponData` having run (order 100 < 200 holds).
6. **Boss guard ruling.** The resolver's `IBossGuard` path applies *no Break intake* while a boss guard holds (the guard absorbs it)
   and no reaction; B5's `PracticeEffigy` currently resolves its guard inside `ApplyHealthDamage` (`ArmorAbsorbed`) — both paths
   coexist (mine only activates for `IBossGuard` targets); when B5 implements `IBossGuard`, its own branch should go (B5 risk 3).
   If root wants Break to flow through a holding guard, it is one line in `ResolveBossGuarded`.
7. **`Bellwrought.Player.Editor` → `Bellwrought.Combat.Editor` reference** (the fix root asked for). E24 permits it (editor assemblies
   may reference anything but tests); a literal reading of D-017 lists only the runtime deps + `Bellwrought.Editor`. Alternative if
   root prefers: move `DataRoot`, `PlayerArtRoot`, `NormalizeClipName` into `Bellwrought.Editor` and drop the reference.
8. **Perfect-guard timestamp edge**: a guard press timestamped ≥ 9 ticks before a contact but *observed* after the contact resolves as
   a full hit (the deferred contact is finalized at +2 ticks). Live, the clock's 0.050 s (3-tick) input-lag clamp makes that
   observation gap impossible; `EM_PerfectGuard_LatePressByTimestamp` pins the reachable cases.
9. **Cross-domain animation seam.** B6's `PlayerAnimationDriver` (Presentation) plays states by `PlayerState` name; my placeholder
   `PlayerAnimatorDriver` (Player) plays by clip name. If both sit on one prefab they both drive the Animator (harmless double
   `Play` on the aliased shared states, and B6's driver warns three times about missing weapon-specific states). My prefab carries
   only mine; B6's scene generator should pick one until request 3 lands.
10. **Determinism claim covers the planar fake world**; PhysX static queries through `PhysxWorldQuery` (RISK_REGISTER R-014) stay
    unverified by these tests.
11. `PlayerController` looks up `IPlayerAnimationDriver` components with `GetComponentsInChildren<MonoBehaviour>(true)` once at build —
    a driver added later must call `Bind` again (documented, F1 acceptable).
12. `CombatWorld` logs a `DevLog.Warn` (dev builds only) when `ArenaSolid`/`ArenaLow` layers are undefined and disables those queries
    (B3 report risk 3 / request 2: root adds the layers to `TagManager.asset`); the PlayMode rig bypasses this with explicit masks.
13. The `ATTACK_CATALOG` "Combo window" column for `glaive.art.part1/2` reads "→ part2/3 on hit" — encoded as the hit-gated part
    chain in the state machine, not as combo windows (the cross-check treats it as "no combo window"; the json has none).

## Shared-contract change requested
1. **Contracts `Ids.cs`** (endorsing B5 request 2): `public static class AttackIdHash { /// FNV-1a 32 over UTF-16 code units
   public static int Of(string id) { if (string.IsNullOrEmpty(id)) return 0; uint h = 2166136261u; for (int i = 0; i < id.Length; i++) { h ^= id[i]; h *= 16777619u; } return (int)h; } }`.
   `AttackDefinition.HashId` and B5's `StableHash.Of` become forwarders; tests `IdHash_IsStableFnv1a` keep passing unchanged.
2. **SHARED_CONTRACTS §8 addendum** (B5 request 1, option 2): "`Bellwrought.Bosses` references `Bellwrought.Combat` from F2 (allowed by
   §9). Boss bodies implement `Bellwrought.Combat.IAttackTrackSource` — final shape: `AttackDefinition ActiveDefinition { get; }`,
   `long ActiveAttackStartTick { get; }`, `AttackInstanceId ParentInstance { get; }`, `AttackInstanceId InstanceForWindow(int windowIndex)`,
   `void GetRootPose(long tick, out Vector3 position, out float yawDegrees)` — and boss step ids resolve to `AttackDefinition`s registered
   with the resolver (`CombatWorld.RegisterAttack`). Bosses with a guard meter implement `Bellwrought.Combat.IBossGuard`; bosses implement
   `IRecoveryStateProvider` for the ×1.25 Break rule." Promoting the interface itself into Contracts is blocked by `AttackDefinition`
   living in Combat; a Contracts-level copy with primitive views would duplicate the track API, not recommended.
3. **Contracts `CombatEvents.cs`**: `public readonly struct PlayerAnimationCue : ICombatEvent { public long Tick { get; } public readonly CombatantId Owner; public readonly PlayerState State; public readonly string ClipName; public readonly int DurationTicks; public readonly bool Loop; … }`
   published by Player at every state entry (the same facts `IPlayerAnimationDriver.OnStateEntered` receives). B6's driver can then
   `Play(Animator.StringToHash(ClipName))` from the bus without referencing Player, weapon-specific clips included; `PlayerAnimatorDriver`
   (Player) is deleted the day it lands. I will add the publish in `PlayerController.OnStateEntered` as soon as the struct exists.
4. **SHARED_CONTRACTS §5.2 addendum (documentation + ruling)**: "Boss guard meters (D-009): a frontal guardable player hit on an
   `IBossGuard` target with an active guard applies `raw × GuardResidualFraction` health through `ApplyHealthDamage`, guard damage =
   `rules.GuardDamageFor(attack.GuardDamageClass)` (`attack.GuardPressure` when the class is None) through `ApplyGuardDamage`, no Break
   intake, no reaction; the resolver publishes `Guarded` and, at 0, calls `OnGuardBroken` and publishes `GuardBroken`. Rear and
   unguardable hits bypass the meter." Root to confirm the "no Break while the guard holds" reading (risk 6).
5. **SHARED_CONTRACTS §4 (documentation)**: "`Assets/Bellwrought/Data/Weapons/attacks.json` (`bellwrought.attack-catalog/1`) is the
   single source of truth for player attack data; `Data/Weapons/**/*.asset` are generated from it by `WeaponData` (order 100) and never
   hand-edited. `windUpEnd` is the catalog wind-up column (the anticipation cue) and must be ≤ the first active start (root's V-5 reading);
   `trackingEnd` = `windUpEnd` for player rows." Also note: 34 definitions = 32 weapon rows + `player.dodge` + `player.phial` (A3's "33").
6. **`Docs/QA_MATRIX.md` (documentation)**: all canonical class.method names for E01–E11, E29–E31, P04–P12, P37 (sim half), P38 (motor
   half) exist as written; `PM_Moves_EveryMoveEntersAndExitsValidStates` is split per weapon (`_Vigil/_Maul/_Glaive`) under the canonical
   `PlayerStateTests.EveryMoveEntersAndExitsValidStates`; `PM_Determinism_ReplayHashMatches` lives in `PlayerStateTests`; the added
   `BossGuardTests` (D-009) and `EM_PerfectGuard_LatePressByTimestamp` have no row yet. E32 (`EventsTests.AllReadonlyStructs`) is over
   Contracts (root-owned) and is not written by B2.
7. **B3 optional requests (answer)**: `IInputSource.SetAimOrigin(Vector3)` — not needed: Player consumes `InputIntent.AimWorld` as given and
   the ≤ 1-tick render-root lag is inside the 0.35 m deadband; `PlayerAction.WeaponSwitch/Records` — not needed for F1 (hub is F2).
   `CameraModeService.SetPlayerObservable(IPlayerObservable)` — B6's scene generator hands it `PlayerController.Combatant`.
