# B2 — Player Combat Engineer, fix wave 2 (critic cycle 1) report

Agent: B2 (Wave B write agent). Repo: `C:\PFS\projects\bellwrought` (Unity 6000.3.21f1). Started 2026-09-05 (evening, after
`51b7c2a`); resumed 2026-09-06 after a usage-limit kill. No git, no Unity, no Blender run by this agent (WAVE_B_RULES §2).
Written incrementally; the mandatory return format is the first block and is rewritten as work lands.

```
Result: COMPLETE (items 1-7 of the fix-wave-2 list; compile-only verification — root runs Unity and the tests)

Work completed:
- The Grave Maul hits again. A contact band that scales damage and Break to 0 is now a pass-through: HitDetection emits no
  request for it, never registers the target for that instance, and the resolver returns Ignored before publishing
  HitContact/HitLanded or requesting hit-stop, impulse or impact audio. When several links of one shape set touch the same
  target on the same tick the request carries the highest-scale band (tie: earliest sub-sample, then lowest link), so the
  Maul's r0.22 head beats its r0.06 haft and the Glaive's blade beats its shaft. Maul Low Toll now deals its catalog 31
  damage / 46.2 Break at the Lab's 1.7 m kit spacing instead of 0/0-with-full-feedback. Proven by four new tests plus a
  28-row expected-damage table derived from an offline replica of the synthesizer + sweep.
- The player no longer plays the death clip at rest. The generated controller's default state was literally
  `unfinished_death` (m_DefaultState in TheUnfinished.controller); AnimatorStateMachine.AddState makes the first state
  added the default and the old guard only ran when defaultState was null. The prefab generator now sets the kit's carry
  idle explicitly on every run and errors if no idle exists; PlayerController drives the first animation state itself at
  build; the driver drives on its first call whether or not anything changed, and stands in the idle at Start as a backstop.
- The player is holding a weapon. One weapon rig per kit is parented under the rig's Weapon_R socket with an identity
  local transform (B4's clips.json "attach" contract), and a new WeaponVisualBinder shows the equipped kit in Awake -
  before the first rendered frame - instead of in a late scene wire-up.
- Attacks blend in (2-3 frame cross-fade) instead of hard Play-from-frame-0, and HeavyWindup -> HeavyActive continues the
  same clip instead of restarting it mid-swing. Locomotion and ControlLocked resolve to the kit's carry idle.
- A chain press made anywhere inside Light1/Light2 survives until that attack's combo window opens (and dies with the
  state), so the maul's Light3 can be bought at t257 for a window that opens at t271.
- Heavy and charged at insufficient stamina: the spec's reading is stated and tested - accepted while stamina > 0 with the
  cost clamped at 0 (spec §12.4 "committed at acceptance"), which raises the §12.2 exhaustion state; refused with
  ActionRefused(NoStamina) at 0, including the charge branch, which then continues as the neutral heavy.
- Hit-stop and impulse are per weapon in every class (Vigil < Glaive < Maul, strictly), inside the §24.8 caps, with a test
  that pins both the ordering and the caps.
- A contact that applies no health and no Break no longer requests hit-stop or camera impulse, and its HitLanded reports
  0/0 for both (critic 1's fix 5).

Files changed:
  modified  Assets/Bellwrought/Scripts/Combat/CombatResolver.cs
  modified  Assets/Bellwrought/Scripts/Player/PlayerAnimation.cs
  modified  Assets/Bellwrought/Scripts/Player/PlayerAnimatorDriver.cs
  modified  Assets/Bellwrought/Scripts/Player/PlayerController.cs
  modified  Assets/Bellwrought/Scripts/Player/Editor/PlayerPrefabGenerator.cs
  modified  Assets/Bellwrought/Data/Weapons/attacks.json
  new       Assets/Bellwrought/Scripts/Player/WeaponVisualBinder.cs
  new       Assets/Bellwrought/Tests/EditMode/Combat/ContactBandTests.cs
  new       Assets/Bellwrought/Tests/EditMode/Combat/PlayerPrefabTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/DamageFormulaTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/AttackTimelineTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/InputBufferTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/StaminaTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/TollTests.cs
  modified  Assets/Bellwrought/Tests/EditMode/Combat/Bellwrought.Tests.EditMode.Combat.asmdef
  (still uncommitted from session 1, verified this session, not re-edited:
   Scripts/Combat/HitDetection.cs, Scripts/Combat/AttackCatalog.cs, Scripts/Combat/AttackValidator.cs,
   Scripts/Combat/WeaponDefinition.cs, Scripts/Player/InputBuffer.cs, Scripts/Player/PlayerResources.cs,
   Scripts/Player/PlayerStateMachine.cs, Tests/EditMode/Combat/WeaponArtTests.cs)

Commands run:
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Combat              -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2 -WarnAsError
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Combat              -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Player              -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Combat.Editor       -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Player.Editor       -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Combat -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Combat -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly All                             -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly All                             -OutDir C:\PFS\projects\bellwrought\Logs\offline\b2 -WarnAsError
  uv run --python 3.13 python sweep_replica.py          (offline geometry replica, scratchpad only - no repo writes)
  uv run --python 3.13 python haft_check.py             (per-tick overlap check for maul.light1 - scratchpad only)

Evidence:
  Logs/offline/b2/Bellwrought.Combat_compile.log               errors 0 warnings 0
  Logs/offline/b2/Bellwrought.Player_compile.log               errors 0 warnings 0
  Logs/offline/b2/Bellwrought.Combat.Editor_compile.log        errors 0 warnings 0
  Logs/offline/b2/Bellwrought.Player.Editor_compile.log        errors 0 warnings 0
  Logs/offline/b2/Bellwrought.Tests.EditMode.Combat_compile.log  errors 0 warnings 0
  Logs/offline/b2/Bellwrought.Tests.PlayMode.Combat_compile.log  errors 0 warnings 0
  Logs/compile_offline_20260906-021605.log   whole tree compiles: 33 assemblies, only Bellwrought.Core carries warnings (2,
                                             B1's GameFlow.cs dead fields). B3's Bellwrought.Camera is green again.
  Logs/compile_offline_20260906-021654.log   -WarnAsError over the tree: the ONLY failure is
                                             Scripts/Core/GameFlow.cs(45,46) CS0414/CS0169 (B1's file, not mine; §2 forbids
                                             me editing it). Every assembly I own reports "warnings 0" in the plain run,
                                             so a -WarnAsError pass for them is blocked only by that one file.
  Assets/Bellwrought/Prefabs/Player/TheUnfinished.controller   m_DefaultState -> object -2985146364888229157 =
                                             "unfinished_death": the P0 boot state, read off the generated asset.
  Offline replica (scratchpad) contact table  which band each of the 32 kit moves lands at 1.7 m, and its damage/Break;
                                             reproduced verbatim as the 28 [TestCase] rows of EM_Contact_KitSpacing_LandsBusinessEnd.

  New / changed tests and what each proves:
   ContactBandTests.EM_ZeroBand_PassesThrough                  a zero-scale band is ignored: no registration, no
                                                               HitContact/HitLanded/HitRejected, no hit-stop, no impulse,
                                                               IDamageable/IBreakable untouched - and the same instance's
                                                               head contact still lands 31/46.2. Second half proves the
                                                               haft really does sweep through the effigy at 1.7 m.
   ContactBandTests.EM_Contact_MaulLight1_DealsCatalogDamage   the whole player path: one Light press -> one hit, 31 health
                                                               (the effigy's health actually drops by 31), 46.2 Break, band
                                                               Head, hit-stop 0.07 s, impulse 0.20.
   ContactBandTests.EM_Damage_BandTable_ScalesEveryPlayerAttack  ~80 rows (every damaging player attack x 4 bands):
                                                               zero/zero bands pass through; every other band gives exactly
                                                               catalog x band, and Break x band x weapon multiplier.
   ContactBandTests.EM_Contact_KitSpacing_LandsBusinessEnd     28 rows: the band, damage and Break each kit move produces
                                                               against the effigy stack at 1.7 m, and that a kit swing never
                                                               resolves on a pass-through band.
   ContactBandTests.EM_Contact_KitSpacing_KnownWhiffs          the four documented misses at 1.7 m miss cleanly (no request,
                                                               no HitLanded, no hit-stop).
   PlayerPrefabTests.EM_PlayerPrefab_AnimatorDefaultStateIsIdle          the generated controller boots into an idle loop,
                                                               explicitly not unfinished_death, and every kit has an idle.
   PlayerPrefabTests.EM_PlayerPrefab_WeaponRigOnSocketPerWeapon          one weapon rig per kit under Weapon_R, identity
                                                               local transform, a renderer on each, exactly one visible.
   PlayerPrefabTests.EM_PlayerPrefab_WeaponSocketsMatchPresentationContract  every rig exposes wpn_base/wpn_mid/wpn_tip for
                                                               B6's WeaponSocketLocator, and the visible kit is child 0.
   InputBufferTests.EM_Buffer_ChainPressHeldUntilComboWindow   a Light pressed at tick 5 of a maul Light1 (raw buffer would
                                                               expire at 17) is still live at 28 and becomes Light2 the tick
                                                               the combo window opens (29); the hold dies with the state.
   StaminaTests.EM_Stamina_HeavyExhaustsAndChargeIsRefused     heavy at 8 stamina is accepted, clamps to 0 and raises the
                                                               exhaustion state with StaminaChanged.Exhausted set; at 0 it is
                                                               refused with ActionRefused(NoStamina) and no state change; the
                                                               charge branch on an exhausted heavy is refused and the heavy
                                                               continues neutral (no ChargeHold).
   TollTests.EM_Toll_SeedPoolsArePublished                     SetPools publishes TollChanged / StaminaChanged /
                                                               HealthChanged, so the HUD ring and ledger stop reading 0.
   AttackTimelineTests.EM_AttackTimeline_WeaponFeelIsPerWeaponAndCapped  hit-stop and impulse strictly increase
                                                               Vigil < Glaive < Maul in all 8 shared classes, and no player
                                                               row exceeds its §24.8 impulse cap or the 0.14 s hit-stop ceiling.
   DamageFormulaTests.EM_Damage_BreakMultiplierAndZone (edited) the stale "haft lands for 0 damage" assertion is replaced by
                                                               the pass-through contract; without this edit it would have
                                                               thrown IndexOutOfRange on root's first run.

Remaining risks:
 1. Nothing here was executed. Compile-only (WAVE_B_RULES §2: no Unity for me). Root must run the EditMode suite.
 2. The 28 rows of EM_Contact_KitSpacing_LandsBusinessEnd come from an offline Python replica of HitShapeSynthesizer +
    CapsuleMath + HitDetection.SweepWindow, not from the engine. If the replica diverges from the C# anywhere (float order,
    Mathf vs math), a near-tangent row could pick a different tick or band. maul.light1 has 0.07 m of separation at its
    contact tick and the haft 0.09 m at the next - these are the rows most likely to move if the effigy hurtboxes or the
    arcs change again.
 3. New .cs files carry no .meta (hand-authored GUIDs are forbidden). Root's Unity import must create them.
 4. PlayerPrefabTests read the *generated* assets. Against the currently committed TheUnfinished.controller they FAIL
    (default state = unfinished_death) and against the committed prefab they fail on the missing Weapon_R children. That is
    intended: they go green only after root runs regenerate_unity_content.ps1. They Assert.Ignore if the assets are absent.
 5. AttachWeapons disables each weapon rig's own Animator (the rig is posed by the hand it hangs from). If B4 ever ships a
    weapon with its own authored animation, that strip has to go.
 6. glaive.counter still resolves on the Shaft band (0.8) at 1.7 m - its arc starts at +50° pitch and the blade passes above
    the effigy body. Left as authored rather than silently retuned; it is a spacing/arc design call.
 7. vigil.utility (arc reach x0.40) and maul.utility (x0.32) cannot reach the effigy at 1.7 m at all. Also left as authored
    and pinned by EM_Contact_KitSpacing_KnownWhiffs, so the whiff is now a stated fact rather than a surprise on film. A
    scenario spacing row or a reach bump would put them on camera - a design call, not a bug fix.
 8. maul.dodgeattack resolves on the effigy plinth (Leg zone) at 1.7 m. The damage is right (zone multipliers are 1/1) but
    the contact reads low on screen; its arc dips to -40° pitch. B5 owns the plinth height rule (MaxLegHurtboxTopMetres).
 9. PlayerAnimatorDriver continues rather than restarts a clip when the same clip is re-entered from a *different* state. If
    two different attacks ever share one clip name and can follow each other directly, the second would not restart.
10. Weapon swap mid-scene vs B6's socket locator: see shared-contract request 1. At boot the equipped kit is correct
    (the binder runs in Awake, before B6 binds); only a mid-scene swap can leave the locator on the previous kit's sockets.
11. Bellwrought.Presentation.Editor did not compile at 02:18 (B6 mid-edit on HudPrefabGenerator.cs, three CS0117 against
    PresentationEditorPaths). Not mine, not a dependency of mine; every assembly I own compiles.

Shared-contract change requested:
 1. B6, Scripts/UI/VFX/WeaponSocketLocator.cs - Resolve() walks GetComponentsInChildren<Transform>(true), which includes
    the two INACTIVE weapon rigs now parented under Weapon_R, and Refresh() only re-resolves when Weapon_R.childCount
    changes or a cached socket dies. Requested text: "Resolve skips transforms whose gameObject.activeInHierarchy is false,
    and Refresh re-resolves when the active child of Weapon_R changes, not only when the child count does." Until then the
    binder keeps the equipped rig at sibling index 0 so the first match per socket name is the right one at boot.
 2. B6, contact audio/VFX - the impact layer keys off HitContact, which is published before the applied values are known,
    so a contact that applies nothing can still clang. HitLanded now carries HitStopRequested = ImpulseRequested = 0 for
    such a contact. Requested: gate the impact cue on HitLanded (and treat 0/0 as a glance), or root adds a HitGlanced
    event to Contracts and I publish it.
 3. B1 / root, Scripts/Core/GameFlow.cs lines 45-46 - two dead fields (CS0414 _titleWithoutContent, CS0169 _autoLabRouted)
    make -WarnAsError fail for Bellwrought.Core and therefore for every dependant, including all four assemblies I own.
    Requested: delete them or use them, so a -WarnAsError gate can pass tree-wide.
 4. B1 / root, Tools/analyze/contact_analyzer.py - critics 1 and 3 both asked for a ZERO_DAMAGE_CONTACT flag (a hit with
    healthDamage == 0 and breakDamage == 0 that is not guarded or dodged) and an expected-damage-vs-catalog check. Without
    them a build with no weapons passes with "0 flags, contactPass true" again. Outside my folders.
```

## Status log

### Session 1 (2026-09-05, killed by usage limit)
- Read: WAVE_B_RULES, CRITIC_CYCLES (Cycle 1 table + 12 ranked defects), critic_1/2/3 in full (P0-A/P0-B, E8/E9/E10/E15/E17,
  C3 maul/glaive/combined blocks), BALANCE §1–§6, ATTACK_CATALOG player rows, A3 §2.2–2.7 (buffers) and §5 (sweep, bands),
  B4 report (socket contract: grip at origin, blade along −Y = `Weapon_R` frame → identity attach; `clips.json` `attach`
  block), my B2 report, spec §12.2/12.4/12.8/24.8. Code: HitDetection, HitShapeSynthesizer, CombatResolver, WeaponDefinition,
  AttackDefinition, CombatTypes, HitShapeTrack, PlayerResources, PlayerStateMachine, InputBuffer, PlayerController,
  PlayerAnimation, PlayerAnimatorDriver, PlayerPrefabGenerator, WeaponDataGenerator, attacks.json, clips.json, FBX sidecars,
  LabSceneRoot.TryWireLate / ScenarioRunner.ApplyScenarioPlayer (B6, read-only), B6 PlayerAnimationDriver (read-only),
  PracticeEffigyDefinition hurtboxes (B5, read-only), the EditMode/PlayMode tests and support types.
- Plan (in the order the task lists): (1) zero-band pass-through + best-band selection in HitDetection, resolver guard,
  synthesizer check with a Python replica of the sweep; (2) SetPools publishes; (3) weapon FBX under `Weapon_R` + equip at
  bind; (4) cross-fade into attacks, weapon idle at boot, no restart on HeavyWindup→HeavyActive; (5) buffer hold-until-window
  rule + exhaustion reading; (6) per-weapon hit-stop/impulse; (7) per-tick swept-shape query for the overlay/ledger.

### Session 2 (2026-09-06, this session)
Verified session 1's on-disk edits before building on them: `Bellwrought.Combat` and `Bellwrought.Player` both compile
0 errors / 0 warnings, and the code reads as a complete implementation of item 1's *runtime* half —
- `HitDetection.SweepWindow` sweeps every link of the shape set, skips zero-scale links (`linkHit = true; if (zero) break;`
  → no request, no registration, no near-miss bookkeeping) and picks the best contact of the tick by
  (highest band scale, earliest sub-sample, lowest link);
- `HitDetection.OpenWindow` publishes the *highest-scale* link as the overlay capsule, not the haft;
- `HitDetection.CopyActiveShapes` flags each shape `ZeroScale` for the overlay/ledger;
- `CombatResolver.Resolve` returns `HitOutcome.Ignored` for a pass-through band *before* registration or any publish;
- `attacks.json` carries the two/three-link chains and authored per-attack band tables, and per-weapon hit-stop/impulse.

Item 1's *proof* half (tests) did not exist, and one existing test still asserted the old behaviour.

---

## What landed this session

### Item 1 — zero-scale band pass-through, proven

Offline replica: `HitShapeSynthesizer.Synthesize` + `CapsuleMath.ToWorld/Overlap` + `HitDetection.SweepWindow` were
re-implemented in Python over `attacks.json` and the effigy hurtbox stack, and run for every player attack at the Lab kit's
1.7 m spacing (`PracticeEffigyScenario.DefaultStandoffMetres`). That replica is what the expected-damage table in the new
tests is derived from — the numbers are not guesses and not read back out of the resolver.

**Before / after, Grave Maul kit at 1.7 m** (critic 1 lines 51–54 name the cause: chain `[Haft r0.06, Head r0.22]`, links
tested in chain order, `hitThisTarget = true; break` on the first overlap, so the haft — `bands.haft = 0` — ate the instance):

| attack | before (band → dmg / Break) | after (band → dmg / Break) |
|---|---|---|
| maul.light1 Low Toll | Haft → 0 / 0 (+ hit-stop, sparks, impulse, clang) | Head → **31** / 46.2 |
| maul.light2 | Haft → 0 / 0 | Head → **36** / 55.44 |
| maul.light3 | Haft → 0 / 0 | Head → **49** / 89.76 |
| maul.heavy Burial Stroke | Haft → 0 / 0 | Head → **70** / 126.72 |
| maul.charged Deadfall | Haft → 0 / 0 | Head → **96** / 178.2 |
| maul.dodgeattack | Haft → 0 / 0 | Head → **42** / 63.36 |
| maul.counter | Haft → 0 / 0 | Head → **61** / 121.44 |
| maul.art.land | Haft → 0 / 0 | Head → **104** / 237.6 |

Break includes the Maul's 1.32 weapon multiplier. Total Break per Low Toll ×3 + Burial Stroke: 0 before, 274 after
(effigy threshold 255) — the Maul now Breaks the effigy, which is what §13.4 says it should do before the Vigil does.

The same fix moves the Thorn Glaive off its shaft band: critic 2 filmed `L1 ×3 (16/10.8 = shaft band 0.8)`; the best-band
rule now resolves the blade when both touch, so glaive.light1 deals **20 / 13.5** instead of 16 / 10.8. Only
`glaive.counter` still lands Shaft at this spacing (30.4 / 37.44) — its arc starts at +50° pitch and the blade passes
above the effigy body. That is left as authored behaviour, not silently retuned.

New tests (`Tests/EditMode/Combat/ContactBandTests.cs`):
- `EM_ZeroBand_PassesThrough` — two halves. (a) Resolver: a `ContactBand.Haft` request on `maul.light1` returns
  `HitOutcome.Ignored`, publishes **no** HitContact / HitLanded / HitRejected, requests **no** hit-stop and **no** camera
  impulse, never reaches `IDamageable`/`IBreakable`, and leaves `HasHit(instance, target)` false — then the *same instance*
  on the head band lands 31 / 46.2. (b) Detection: a scripted Maul light-1 against the effigy stack at 1.7 m proves the
  haft capsule really does overlap the effigy on the way through (`CopyActiveShapes` + `CapsuleMath.Overlap`, and it is
  reported `ZeroScale`), and that exactly one request is emitted, on the **Head** band, for 31 damage.
- `EM_Contact_MaulLight1_DealsCatalogDamage` — the whole player path: Grave Maul equipped, one Light press, effigy at
  1.7 m → one HitLanded of 31 health / 46.2 Break on the Head band, the effigy's health actually drops by 31, and the
  event carries the per-weapon hit-stop 0.07 s / impulse 0.20 that presentation is meant to feel.
- `EM_Damage_BandTable_ScalesEveryPlayerAttack` — the (attack × weapon × band) table: every damaging player attack is
  resolved once on each of the four bands (≈ 80 rows). A band whose damage **and** Break scales are 0 must pass through
  with no events and no registration; every other band must give exactly `catalog damage × band` and
  `catalog Break × band × weapon multiplier`.
- `EM_Contact_KitSpacing_LandsBusinessEnd` — 28 `[TestCase]` rows (the table above plus the Vigil and Glaive kits), each
  swinging the real catalog attack at the effigy stack at 1.7 m and asserting the landed band, health damage and Break —
  and that a kit swing never resolves on a pass-through band.
- `EM_Contact_KitSpacing_KnownWhiffs` — the four documented misses at 1.7 m (`vigil.utility` reach ×0.40,
  `maul.utility` ×0.32, `vigil.art.stance` and `maul.art.leap` have no hitbox at all) must miss *cleanly*: no request,
  no HitLanded, no hit-stop.

Fixed a stale assertion: `DamageFormulaTests.EM_Damage_BreakMultiplierAndZone` still asserted that a Haft-band request
produces a `HitLanded` with 0 damage. Under the pass-through rule there is no `HitLanded` at all, so that block would have
thrown `IndexOutOfRange` on root's first test run. It now asserts the pass-through contract.

### Item 2 — the player played the death clip at rest (P0)

Confirmed from the generated asset, not from reading code: `Prefabs/Player/TheUnfinished.controller` has
`m_DefaultState: {fileID: -2985146364888229157}`, and that object is `unfinished_death`. Cause exactly as B4 found —
`AnimatorStateMachine.AddState` makes the first state added the default, the clip scan adds states in asset order, and the
old guard only ran `if (sm.defaultState == null)`, which is never true after the first `AddState`.

- `PlayerPrefabGenerator.BuildController` now takes the start weapon and sets `sm.defaultState` **explicitly, every run**:
  the kit's carry idle (`unfinished_vigil_idle_loop`), else the shared `unfinished_idle_loop`, else the `Locomotion` alias.
  If none exists it still picks a state but raises `ctx.Error`, so a regenerate fails loudly instead of shipping a corpse.
- `PlayerController.Build()` now drives the first animation state itself (`OnStateEntered(state, null, tick)`), which both
  publishes `PlayerAnimationCue` for B6's bus-driven driver and calls every local `IPlayerAnimationDriver`. Nothing used
  to drive the Animator until the first *change*: `LateUpdate` only calls `OnLocomotion` when `moving != _lastMoving`, and
  the driver itself returned early while `moving == _locomotionMoving` — both false from boot.
- `PlayerAnimatorDriver` drives on its first call regardless of whether anything changed, and plays the idle in `Start()`
  if nothing has driven it by the first frame.
- Test `EM_PlayerPrefab_AnimatorDefaultStateIsIdle` reads the generated controller and asserts the default state is an
  idle loop, is explicitly **not** `unfinished_death`, carries a clip, and that every kit has an idle state to boot into.

### Item 3 — the weapon FBX on the rig (P0)

`PlayerPrefabGenerator.AttachWeapons` parents one weapon rig per kit under the player rig's `Weapon_R` socket with an
identity local transform, per the contract in `Art/Generated/Player/clips.json` `"attach"` (the weapon rig's `wpn_root`
frame and `Weapon_R` both run along the blade, Blender −Y at rest) and each weapon's
`sk_*.fbx.export.json` `weaponChain.axis` (`"attach wpn_root to player Weapon_R (identity)"`). The weapon's own `Animator`
is disabled, not destroyed (DestroyImmediate on a nested prefab instance's component is illegal) — the rig is posed by the hand it hangs from.

`WeaponVisualBinder` (new, `Scripts/Player/WeaponVisualBinder.cs`, execution order −810) shows the equipped kit and hides
the rest **in `Awake`**, so the right weapon is on screen before the first rendered frame instead of after B6's
`LabSceneRoot.TryWireLate`. `PlayerController.Build()` and `PlayerController.EquipWeapon(int)` both call it.

Tests `EM_PlayerPrefab_WeaponRigOnSocketPerWeapon` and `EM_PlayerPrefab_WeaponSocketsMatchPresentationContract` assert
one child per weapon under `Weapon_R`, identity local transform, a renderer on each, exactly one active, and that each
weapon rig exposes `wpn_base` / `wpn_mid` / `wpn_tip` for B6's `WeaponSocketLocator`.

### Item 4 — blend into attacks, boot in the kit's idle

- `PlayerAnimatorDriver.OnStateEntered` cross-fades (`CrossFadeInFixedTime`, `attackBlend` 0.045 s ≈ 3 ticks) instead of
  hard `Play(hash, 0, 0f)`; locomotion keeps its 0.08 s blend.
- Re-entering the clip that is already running (HeavyWindup → HeavyActive, Art parts that share one clip) **continues** it
  instead of restarting from frame 0 — the "attacks pop out with no blend" half of critic defect 5.
- `PlayerClipTable` gained `IdleLoopFor(weapon)`: `Locomotion`, `ControlLocked` and the default arm now resolve to the
  kit's carry idle (`unfinished_<token>_idle_loop`, which B4 ships for all three kits) instead of the shared
  Vigil-carry idle, with a fallback to `unfinished_idle_loop` when a kit idle is missing. `ForEachRequiredClip` now
  requires the per-kit idle so the clips.json cross-check warns if one disappears.

### Item 5 — the buffered chain press, and stamina refusal

**Chain rule implemented** (against A3 §2.4–2.6 and BALANCE §2): while an attack owns the player state, the actions that
attack can still honour later age from the tick their window *opens*, not from the press. Concretely
`PlayerStateMachine.RefreshHolds()` (called at every state entry, so a hold never outlives its state) registers
`InputBuffer.SetHold(Light|Heavy, attackStart + comboStart)` in Light1/Light2 and `SetHold(Light, dodgeEntry +
DodgeAttackEarliestTick)` in Dodge; `InputBuffer.Expire` then ages an entry from `max(observedTick, hold)`. Cancel actions
(dodge, guard, art, utility, phial) keep their BALANCE buffer lengths from the press, per spec §12.4 ("dodge input may
buffer during late recovery"). The bound is the attack itself: leaving the state rewrites the holds, and the entry expires
on the same tick if its raw buffer is already spent. Critic 2's case — maul light press at t257–260 for a window that opens
at t271 with a 12-tick buffer — now lands at t271.

**Stamina reading chosen.** The spec does not describe a "refused heavy" state; it says (spec §12.4) *"stamina is committed
at action acceptance"* and *"failed dodge from insufficient stamina produces an immediate restrained cue"*, and §12.2 lists
an **Exhaustion delay of 1.05 s**. A3 §1.2 states the Souls rule the code already implements. So the reading taken and
tested is:

- stamina > 0 → the action is **accepted**, the full cost is committed and clamped at 0. A heavy at 8 stamina is legal;
  its consequence is the exhaustion state (`StaminaChanged.Exhausted`, `IsExhausted`, 1.05 s with no regen) — that is the
  presentation the critic was missing, not a refusal;
- stamina == 0 → **refused**, `ActionRefused(action, RefusalReason.NoStamina)`, no state change;
- the charge branch is a *second* acceptance: held heavy at 0 stamina is refused the same way and the already-committed
  heavy continues as the neutral heavy (no `ChargeHold`).

Pinned by `StaminaTests.EM_Stamina_HeavyExhaustsAndChargeIsRefused`.

### Item 6 — per-weapon hit-stop and impulse (numbers for BALANCE)

Every class now separates the three kits, strictly, inside the §24.8 caps (light 0.20, heavy 0.38, Art 0.60 normalized
trauma; hit-stop ceiling `Sim.MaxHitStopSeconds` = 0.14 s, and `CombatRulesDefinition.ImpulseCap` carries the §24.8 table
verbatim). One data change was needed this session: `vigil.counter` hit-stop 0.10 → **0.095**, because it tied with
`glaive.counter` and broke the ordering.

| class | Vigil (hit-stop / impulse) | Thorn Glaive | Grave Maul | §24.8 cap |
|---|---|---|---|---|
| light1 | 0.040 / 0.14 | 0.045 / 0.16 | 0.070 / 0.20 | 0.20 |
| light2 | 0.040 / 0.14 | 0.045 / 0.16 | 0.070 / 0.20 | 0.20 |
| light3 | 0.050 / 0.17 | 0.055 / 0.18 | 0.080 / 0.20 | 0.20 |
| heavy | 0.080 / 0.30 | 0.090 / 0.34 | 0.110 / 0.38 | 0.38 |
| charged | 0.100 / 0.34 | 0.110 / 0.36 | 0.130 / 0.38 | 0.38 |
| dodge attack | 0.040 / 0.14 | 0.045 / 0.16 | 0.070 / 0.20 | 0.20 |
| guard counter | **0.095** / 0.32 | 0.100 / 0.34 | 0.120 / 0.38 | 0.38 |
| utility | 0.030 / 0.12 | 0.035 / 0.14 | 0.050 / 0.18 | 0.20 |
| Weapon Art (last part) | 0.140 / 0.55 | 0.140 / 0.60 | 0.140 / 0.60 | 0.60 |

Cross-check: no player row exceeds its category cap or the hit-stop ceiling (`AttackValidator` V-20 already enforces both,
run over the whole catalog by `EM_AttackTimeline_AllPlayerDefinitionsValidate`); the ordering and the caps are now also
asserted directly by `EM_AttackTimeline_WeaponFeelIsPerWeaponAndCapped`.

### Item 7 — the rest of the cycle-1 list that lands in my folders

- **Critic 2 E15 / critic 3 defect 1 — Toll seeded without publishing.** `PlayerResources.SetPools` publishes
  `HealthChanged(Reset)`, `StaminaChanged(Reset)` and `TollChanged(Practice)` (landed session 1); now pinned by
  `TollTests.EM_Toll_SeedPoolsArePublished`, so the HUD ring and the analysis ledger cannot read 0 for a whole run again.
- **Critic 2 E10 — the overlay/ledger showed the window's *start* capsule.** `HitDetection.OpenWindow` now publishes the
  highest-scale link (never the pass-through haft) and `HitDetection.CopyActiveShapes(tick, buffer)` answers every swept
  capsule of every open window at the tick, each flagged `ZeroScale`, for the overlay and the ledger (landed session 1).
- **Critic 1 fix 5 — feedback on a contact that did nothing.** The zero-scale bands never reach the resolver's damage path
  any more, and for the remaining ways to apply nothing (a Break-locked target, a phase floor, a refusing `IDamageable`)
  `HitLanded` is still published for the ledger but with `HitStopRequested = ImpulseRequested = 0`, and neither is
  requested. Audio/VFX still key off `HitContact` in B6's binder — shared-contract request 2.
- **Critic 2 item 2 — charged cancel windows past recovery.** `maul.charged` now carries `recoveryEndMax` 1.90 s (the clip
  length) with its cancel window ending there; the same for `vigil.charged` (1.45) and `glaive.charged` (1.40).
- **Critic 1 defect 3 — the heavy's wind-up snapped to a static hold.** Addressed by the continue-don't-restart rule in
  `PlayerAnimatorDriver`: `HeavyWindup → HeavyActive` no longer replays `unfinished_<kit>_heavy` from frame 0, so the clip
  keeps travelling through its authored contact frames instead of freezing and popping.
