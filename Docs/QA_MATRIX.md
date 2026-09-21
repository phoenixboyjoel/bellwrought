# QA_MATRIX.md — canonical test and gate index

Canonical IDs come from A6 (`Docs/WaveA/A6_*` §1); implementing test names from A3/A4 are listed
beside them. A required test is never `[Ignore]`d or Inconclusive. Wrappers decide pass/fail from
the NUnit XML. Fencepost column = first fencepost that requires the test to be green.

## EditMode (headless CLI)

| ID | Test class.method (canonical) | Asserts | Implementing A3/A4 tests | FP |
|---|---|---|---|---|
| E01 | `AttackTimelineTests.Validate_EventTimesInsideImportedClipDuration` | V-1..V-20; renamed/shortened clip fails | `EM_AttackTimeline_*`, `Timeline_EventsWithinClip` | F1 |
| E02 | `HitboxSampleTests.Interpolate_CapsuleEndpointsBetweenSamples` | sweep interpolation exact and covering | `EM_Sweep_InterpolatesBetweenTicks`, `EM_Sweep_ThinTargetBetweenSamplesIsHit`, `EM_Sweep_NoHitOutsideActiveWindow` | F1 |
| E03 | `CombatResolverTests.OneHitPerAttackInstance` | one hit per target per instance; multi-hurtbox counts once | `EM_OneHit_PerTargetPerInstance`, `EM_OneHit_NewInstancePerWindow` | F1 |
| E04 | `DamageFormulaTests.HealthAndBreakDamage_MatchSpecTables` | guard 80/20; Break formula; Rehearsal/Ordeal scalars | `EM_Damage_ChargedLerp`, `EM_Damage_BreakMultiplierAndZone`, `EM_Damage_ContactBand`, `EM_AttackTimeline_SpecValuesMatch` (33 rows) | F1 |
| E05 | `StaminaTests.SpendAndRegen_UsesSpecRates` | 30/s, 10/s guarded, 0.62 s delay, 1.05 s exhaustion; dodge refused at 0 | `EM_Stamina_*` | F1 |
| E06 | `GuardAngleTests.FrontalArc125_RearBypasses` | ±62.5° | `EM_Guard_Angle` | F1 |
| E07 | `GuardPressureTests.FlatStaminaDamage_GuardBreakAtZero` | stamina = GP / stability; GuardBreak 1.15 s; no re-guard | `EM_Guard_Pressure` (updated to flat), `EM_Guard_BreakAtZeroStamina` | F1 |
| E08 | `PerfectGuardWindowTests.TimestampBoundaries` | press+8 ticks perfect, +9 normal; late grace 2 ticks; once per instance; deferral | `EM_PerfectGuard_*` | F1 |
| E09 | `DodgeWindowTests.InvulnerabilityBoundaries` | ticks [10,23); buffer 10; **late cancel 37** (Wave F, F-4: the clip's own end, was 29); no dodge attack before 23 | `EM_Dodge_*` | F1 |
| E09b | `PlayerRollShapeTests` (EditMode.Player) | Wave F, F-4/F-7: chain-roll speed vs run per weapon; the roll's tick table and its committed tail; the authored ease curve; momentum carried through an action; the turn-in-place pivot; exhaustion; per-attack entryBlend | — | F1 |
| E10 | `TollTests.GainCaps_OncePerInstance_NoGainInIntroTransitionDeath` | all sources/caps; decay to 25; Practice exempt | `EM_Toll_*` | F1 |
| E11 | `WeaponArtTests.CostsAll100_RequiresFull` | Toll 100 gate; art behaviours | `EM_WeaponArt_*` | F1 |
| E12 | `BossBranchSelectionTests.BranchFrozenAtTellStart` | branch immutable after tell | `Branch_FreezesAfterTellStart` | F2 |
| E13 | `AntiRepeatTests.GroupsAndPreviousTwoRespected` | 10 000 seeded draws | `AntiRepeat_NoConsecutiveGroup`, `Selection_DeterministicGivenSeed`, `Selection_OneRngDrawPerSelection` | F2 |
| E14 | `PhaseThresholdTests.TransitionsAtAuthoredHealth` | floors; overflow discarded; death only at floor 0 | `PhaseThreshold_*`, `Culmination_Once`, `Transition_DurationWithinBounds` | F2/F3 |
| E15 | `DuoTokenTests.LeaseRules` | ≥1.2 s handoff; no High overlap; 0.55 s grace | `DuoToken_*` | F3 |
| E16 | `ProjectileTests.CollisionRadiusSmallerThanArtRadius` | ≤0.8×; constant speed; caps 90/160; lanes ≤36 | `Projectile_*` | F3 |
| E17 | `ResonanceTests.EligibilityRules` | | | F4 |
| E18 | `VowTests.CompatibilityMatrix` | | | F4 |
| E19 | `RecordsSerializationTests.RoundTrip_AllFields` | | | F2 |
| E20 | `SettingsSerializationTests.RoundTrip_AndDefaults` | | | F1 |
| E21 | `SaveServiceTests.AtomicWrite_BackupRestore_Migration` | tmp→swap, .bak, migration, never deletes | | F1 |
| E22 | `InputBindingPersistenceTests.OverridesRoundTrip_ConflictDetected` | | | F1 |
| E23 | `ReleaseSceneHygieneTests.ReleaseScenesContainNoDiagnosticsOrCaptureComponents` | | | F2 |
| E24 | `DefineHygieneTests.RuntimeAssembliesDoNotReferenceDiagnostics` | + direction rules | `EM_Assemblies_NoForbiddenReferences`, `Asmdef_BossesDoesNotReferenceInput`, `Snapshot_HasNoInputTypes` | F1 |
| E25 | `AssetManifestTests.EveryRuntimeAssetHasManifestRowWithLicense` | | | F2 |
| E26 | `ScenarioDefinitionTests.AllNamedScenariosExistAndValidate` | 22 names | | F1/F2/F3 |
| E27 | `BossDataTests.TrackingAndCues` | commitment ≤40%; lock before launch; broken-ring cue on undeflectable; heal-punish eligibility; hit volumes inside body | `Tracking_*`, `Undeflectable_UsesSharedBrokenRingCue`, `HealPunish_EligibleOnlyAfterAnimStart`, `Behemoth_HitVolumesInsideBody` | F2/F3 |
| E28 | `BalanceLedgerTests.BalanceMdMatchesDataAssets` | `Docs/BALANCE.md` values == asset values | | F1 |
| E29 | `MotorTests.WallSlideNoJitter_SoftBodyNeverIntoWall` | | `EM_Motor_*` | F1 |
| E30 | `InputBufferTests.PriorityHitStopAndClearing` | | `EM_Buffer_*` | F1 |
| E31 | `DeathAndPostHitTests` | one lethal event; 0.48 s protection; pierce ≤65 | `EM_Death_SingleLethalEvent`, `EM_PostHit_Protection`, `EM_Hyperarmor_DamageWithoutReaction` | F1 |
| E32 | `EventsTests.AllReadonlyStructs` | | `EM_Events_AllReadonlyStructs` | F1 |

## PlayMode (Editor player loop via CLI, with graphics)

| ID | Test | Asserts | Implementing | FP |
|---|---|---|---|---|
| P01–P03 | Title loads; New Vessel → hub; Continue restores | | | F2 |
| P04 | `PlayerMotorTests.MoveAndAim_Independent` | | `PM_Player_MovesAndAimsIndependently` | F1 |
| P05 | `WeaponTests.EachWeaponEquips` | | `PM_Weapon_EachEquips` | F1 |
| P06 | `PlayerStateTests.EveryMoveEntersAndExitsValidStates` (30/60/120/uncapped) | | `PM_Moves_EveryMoveEntersAndExitsValidStates`, `PM_Determinism_ReplayHashMatches` | F1 |
| P07 | `HitboxTests.HitboxDamagesOnce` | | `PM_Hitbox_DamagesOnce` | F1 |
| P08 | `HitboxTests.WallBlocksMeleeSweep` | | `PM_Wall_BlocksMeleeSweep`, `PM_Attack_NoDriftThroughWall` | F1 |
| P09 | `GuardTests.BlocksFront_FailsRear` | | `PM_Guard_FrontBlocksRearFails` | F1 |
| P10 | `PerfectGuardTests.SucceedsAndFailsAtBoundaries` | | `PM_PerfectGuard_*` | F1 |
| P11 | `DodgeTests.InvulnerabilityBeginsAndEnds` | | `PM_Dodge_IFramesBeginAndEnd` | F1 |
| P12 | `PhialTests.HealAppliesAtAnimationEvent` | | `PM_Phial_AppliesAtEvent` | F1 |
| P13 | `DeathTests.DeathMenuWorks` | THE BELL DOES NOT ANSWER; Retry focused | `PM_Death_MenuWorks` | F1 |
| P14 | `RetryTests.ResetsBossAndPlayer_Under5s` | | `PM_Retry_ResetsBossAndPlayer`, `Retry_ResetsBoss` | F2 |
| P15 | `PracticeTests.PhasePracticeDoesNotGrantClear` | | `Practice_NoClearCredit` | F2 |
| P16 | `BossAttackTests.EveryAttackForceable` | | `EveryAttackForceable_<Boss>` | F2/F3 |
| P17 | `BossLifecycleTests.TransitionsAndDiesOnce` | | `TransitionAndDeath_ExactlyOnce` | F2/F3 |
| P18 | `DuoTests.TokenOverlapRuleHolds` | | `Pair_TokenOverlapInvariant` | F3 |
| P19 | `TargetingTests.TargetSwitchingWorks` | | `Pair_TargetSwitching` | F3 |
| P20 | `VeyrTests.ProjectileCapsHold` | | `Veyr_ProjectileCaps`, `Veyr_TrueMirror` | F3 |
| P21 | `OdranTests.PhasesCannotBeSkipped` | | `Odran_PhaseSkipImpossible`, `Odran_ChainEdge` | F3 |
| P22 | `HubTests.DoorsUnlockCorrectly` | | | F4 |
| P23 | `RecordsTests.Persist` | | | F2 |
| P24 | `SettingsTests.Apply` | | | F4 |
| P25 | `PauseTests.SuppressesCombat` | | | F1 |
| P26 | `InputDeviceTests.DeviceSwitchChangesGlyphs_Within250ms` | | `PM_Input_DeviceSwitchKeepsBuffer` | F1 |
| P27 | `SceneTests.ScenesUnload` | | | F2 |
| P28 | `PoolTests.PoolsReset` | | `PM_Pools_ResetOnRetry` | F1 |
| P29 | `AllocationTests.CombatSteadyState_ZeroAllocMedian` | | | F1 |
| P30 | `CaptureDeterminismTests.SameSeedSameAnalysisJson` | | | F2 |
| P31–P33 | Reduced flash timing; reduced motion; offscreen captions | | | F2 |
| P34 | `HoldToggleTests.GuardAndLockBothModes` | | | F1 |
| P35 | `ControllerNavigationTests.EveryScreenReachableAndEscapable` | | | F4 |
| P36 | `UiScaleTests.Readable720p_And_Ultrawide` | | | F4 |
| P37 | `ContactTests.DiscrepancyWithinOneTick` (golden scenarios) | ±1 tick visible contact | `PM_Contact_DiscrepancyWithinOneTick` | F1 |
| P38 | `HitStopTests.ParticlesContinue`, `FocusLossTests.ClampsAndPauses`, `MotorTests.BossBodyNeverTraps` | | `PM_HitStop_ParticlesContinue`, `PM_FocusLoss_ClampsAndPauses`, `PM_Motor_BossBodyNeverTraps` | F1 |
| P39 | `Avel_InputReadingAudit`, `Pair_SurvivorVariants`, `Behemoth_EdgeCharge_NoPin`, `Behemoth_CrownBreak` | | (A4) | F3 |

## Non-test gates (per fencepost)

| Gate | Tool | F |
|---|---|---|
| Environment + license | `verify_environment.ps1` | all |
| Art rebuild + validation + staleness | `rebuild_art.ps1`, `validate_art.ps1` | F1+ |
| Contact capture ±1 tick, analyzer flags zero | `capture_combat_lab.ps1` | F1+ |
| Boss scenario + edge matrix (10 cases §15.10) + uncut clears (all 3 weapons) | `capture_boss.ps1` | F2+ |
| No-hit feasibility per boss | tool-assisted rehearsal (timing unchanged) or live | F2+ |
| Performance (§27.1) at 1080p exclusive, VSync off | `run_performance_capture.ps1` | F2 (Morrowfang), F5 |
| 30-minute memory plateau | `run_memory_capture.ps1` | F3 first, F5 |
| Release strip scan + smoke + Player.log clean + hash | `verify_release.ps1` | F5 |
| Blind playtests ×3, live sessions A–D, ≥3 fresh critic cycles, final rescore hash match | manual + `verify_release.ps1 -FinalGate` | F5 |
| Boss × weapon × mode × device matrix | `Docs/BOSS_MATRIX.md` (24 rows × 9 cells) | F3–F5 |

Name mapping notes (B2, 2026-09-05): `PM_Moves_EveryMoveEntersAndExitsValidStates` is split per weapon
(`_Vigil/_Maul/_Glaive`) under the canonical `PlayerStateTests.EveryMoveEntersAndExitsValidStates`;
`PM_Determinism_ReplayHashMatches` lives in `PlayerStateTests`; `BossGuardTests` (D-009) and
`EM_PerfectGuard_LatePressByTimestamp` are additional tests without a row; E32 (`EventsTests.AllReadonlyStructs`)
is over Contracts and is root's to write.

Locations (B6, 2026-09-05): E26 lives in `Bellwrought.Tests.PlayMode.Capture` (QA-gated); P25 = `PauseTests.SuppressesCombat`,
P28 = `PoolTests.PoolsReset`, P29 = `AllocationTests.CombatSteadyState_ZeroAllocMedian` in `Bellwrought.Tests.PlayMode.Presentation`.
