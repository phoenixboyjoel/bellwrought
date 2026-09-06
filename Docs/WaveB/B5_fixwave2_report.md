# B5 — Boss Systems Engineer: fix wave 2 (critic cycle 1) — Practice Effigy

Agent: B5 (Wave B fix wave 2). Started 2026-09-05, resumed and completed 2026-09-06 after a usage-limit termination.
Repo `C:\PFS\projects\bellwrought`, single checkout. No git and no Unity was run by this agent (WAVE_B_RULES §2).

Scope (from the fix-wave brief + `Docs/CRITIC_CYCLES.md` Cycle 1 defects 6, 9, 11 and the effigy lines of `Docs/Critics/cycle1/critic_{1,2,3}.md`):
1. P1 Break payoff (effigy side) — broken pose for the whole riposte window, window open/close published, Break meter presentation consistent with the resolver.
2. P2 refill — 4 s health refill hides what a Break bought; Break decay vs combo cadence; BALANCE numbers.
3. P2 placement — effigy side of `IPracticeScenario` (arena anchors, facing).
4. P2 hurtboxes — the leg capsule is what low swings hit at kit spacing.
5. P2 materials — six primitives on URP default `Lit.mat`; authored materials + a silhouette feature.

## Work log
- 10:xx (session 1) read rules, cycle doc, three critic reports, BALANCE, own Wave B report, effigy sources, HitDetection hurtbox order, scenario runner seams, Lab builder wiring.
- (session 1) wrote `ArenaAnchors.cs`, `EffigyBrokenPose.cs`, `EffigyRefillModel.cs`, `PracticeEffigyPose.cs`, `PracticeEffigyScenario.cs`; reworked `PracticeEffigy.cs`, `PracticeEffigyDefinition.cs`, `Editor/PracticeEffigyGenerator.cs`. Terminated before tests.
- 01:5x–02:2x (session 2) verified every session-1 file, found and fixed three real defects in them (below), wrote the EditMode + PlayMode suites, built an offline test harness and a HitDetection-mirroring hurtbox probe, produced the compile/`-warnaserror`/test evidence.

## Defects found in session 1's own work and fixed in session 2

1. **The fix-wave migration silently would not have run on the only asset that needs it** (`PracticeEffigyDefinition.ApplyFixWave2Defaults`).
   The shipped `Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset` has **no `dataVersion` key at all** (it predates the field), so Unity
   leaves the C# field initializer (`= CurrentDataVersion`) in place and the old `if (dataVersion >= CurrentDataVersion) return false;` reported it
   as current. The asset would have shipped with its critic-cycle-1 hurtboxes (`base` Leg **first**, r 0.55, top 1.00 m) and `healthRefillAfterSeconds: 4`
   — i.e. defects 6 and the hurtbox defect would both have survived the fix wave. The migration now decides from the **data** (hurtbox rules,
   refill shorter than the whole Break cycle, pose sanity), with `dataVersion` only as a fast path for future waves, and only rewrites the
   sub-parts that are actually stale so a legal operator edit survives. Pinned by `Definition_MigratesAnAssetThatPreDatesTheVersionField`.

2. **`long.MinValue` overflow froze the Break bar** (`PracticeEffigy.PublishMeter`). `tick - _lastMeterPublishTick` with the sentinel
   `long.MinValue` overflows to a large negative number, which is `< MeterPublishIntervalTicks`, so the throttle suppressed **every** decay
   republish and never updated the cursor. Reachable whenever `ResetEncounter` seeds a Break meter it already had (a scenario reloaded twice):
   the HUD bar would sit at the seeded value while the resolver's meter drained to 0 — exactly the "meter presentation must agree with the
   resolver" requirement failing. Pinned by `Break_MeterIsStillRepublishedAfterTwoIdenticalScenarioSeededResets`.

3. **A reset mid-Break never retracted the window.** `ResetEncounter` assigned `_phase = Idle` directly instead of going through `EnterPhase`,
   so no `BossStateChanged` was published: presentation (and B6's cues) would keep showing an open punish window after a retry/reset that
   happened during Stagger or RiposteWindow. Now publishes `RiposteWindow → Acquire`. Pinned by `Reset_MidWindow_RetractsTheBreakWindowForPresentation`.

Also corrected in session 1's work: an inaccurate XML doc on `EffigyPoseTuning.MinimumBrokenTiltDegrees` (it claimed the floor is reached after
25 % of the Stagger; with the shipped numbers it is ~30 %, and the property is really the window's floor), and an inaccurate comment on
`DefaultHurtboxes` about *why* overheads land on the crown (sub-step ordering, not array order).

## 1. P1 — Break payoff (effigy side)

**Broken state.** `EffigyBrokenPose` (pure, tick-driven) gives Stagger → Riposte → GetUp a tilt/sink/ember curve; `PracticeEffigyPose`
(presentation-only MonoBehaviour on the prefab) applies it to the `Visual` transform about a pivot 0.3 m in front of the base, timed from the
**combat clock + the driver's interpolation alpha**, never wall time, so hit-stop and captures stay deterministic. Numbers: held tilt 22°,
stagger overshoot +8°, sink 0.10 m, breath ±1.5° at 0.5 Hz, ember emission ×3.
The effigy reads as broken for **228 ticks** (0.6 s stagger + 2.4 s window + 0.8 s get-up) and the tilt never drops below 20.5° for any tick of
the window. At 20.5° the crown (local y 2.35 m) moves **0.85 m** from upright, ~36 % of the stack's own height — legible at 1080p even at the
90–150 px character size critic 1 measured.

**Window open/close published** (what B6 cues off):
| moment | event | payload |
|---|---|---|
| Break crossed (Stagger begins) | `BossStateChanged` Acquire→`Stagger` (`StaggerKind.Break`) + `BreakOccurred` | `PunishSeconds` = 2.4 |
| punish window opens, +0.6 s | `BossStateChanged` `Stagger`→`RiposteWindow` | — |
| window closes, +2.4 s | `BossStateChanged` `RiposteWindow`→`Recover` + `BreakEnded` + forced `BreakMeterChanged` | `PunishSecondsUsed` = 2.4, meter = 0 |
| reset mid-cycle | `BossStateChanged` →`Acquire` | (new, defect 3 above) |

Read-only views for the overlay/HUD: `PosePhase`, `IsBroken`, `InRiposteWindow`, `RiposteOpenTick`, `RiposteCloseTick`, `RefillArmed`,
`RefillTicksRemaining(tick)`. `PracticeEffigy` also implements `IBossEncounter`, so Lab HUD code written against bosses reads the same window.

**Meter agrees with the resolver.** `BreakMeterChanged` carries `_break.Meter` at the instant of publication; decay republishes every 0.1 s
(`MeterPublishIntervalTicks` = 6), reaching 0 and the window-end reset to 0 always publish, and an empty meter stops republishing. The PlayMode
test asserts equality *inside the event handler*, so a mismatch of one tick fails.

## 2. P2 — refill: BALANCE numbers proposed

`Docs/BALANCE.md` is read-only for me. **Requested rows** (see "Shared-contract change requested" §1):

| Item | From | To | Why |
|---|---|---|---|
| Practice Effigy idle health refill | 4 s | **10 s** | 4 s erased what a Break bought while the payoff was still on screen (critic 3: "effigy health silently refills 4 s later"). The whole broken cycle is 3.8 s, so a 4 s refill fired ~0.2 s after the get-up. |
| Practice Effigy post-riposte refill grace | (none) | **3 s** | The refill is refused for the whole Break and for 3 s after the window closes, independently of the idle delay. It is the invariant that survives a future re-tune of the 10 s. |
| Rule (new) | — | idle refill ≥ stagger + window + get-up + grace | Enforced by `PracticeEffigyDefinition.Validate` (4 s is now rejected). With the shipped numbers: 10 ≥ 0.6 + 2.4 + 0.8 + 3.0 = 6.8. |

Timing: the idle clock counts from the **later of the last hit and the riposte window's close**, so a Break always buys the full 10 s of quiet
before anything is restored — 10 s from the window close, i.e. 13.8 s from the Break itself. Every applied health or Break hit re-arms it.
`healthRefillAfterSeconds = 0` still means "never refill".

**Break decay vs a combo cadence.** No change requested: the BALANCE §4 3.0 s recovery delay already covers every offensive sequence in the
catalog. Worst case is the Grave Maul, each follow-up entered at the last legal moment (attacks.json, one consistent timeline, t = 0 at the
light1 input): L1 contact ≤0.45 → L2 ≤1.19 → L3 ≤2.00 → Burial Stroke ≤3.45 → fully-charged Deadfall ≤6.11. Longest gap between consecutive
contacts **2.66 s**; the absolute worst pairing (a move's earliest contact to the next move's latest, heavy 3.27 → Deadfall 6.11) is **2.84 s**.
Both are inside 3.0 s, so the meter never decays inside a combo — **but the charged finisher has only 0.16 s of headroom**. Flagged as a risk
rather than changed, because the delay is a global BALANCE §4 value that root owns and every boss shares.

## 3. P2 — placement: the `IPracticeScenario` seam contract for B6

`PracticeEffigyScenario` (on the effigy prefab, added by the generator) implements `IPracticeScenario`. **B6 wires one line** in
`LabSceneBuilder` — today `b.Context.Configure(null, null, b.Effigy, null, null, …)` passes `null` for `practice`, which is why every capture log
prints `[QA] no IPracticeScenario wired`:

```
// LabSceneBuilder, after the effigy prefab is instantiated
PracticeEffigyScenario practice = effigyGo.GetComponent<PracticeEffigyScenario>();
b.Context.Configure(null, null, b.Effigy, b.Effigy /* IBossEncounter */, practice, b.MainCamera, "Practice Effigy");
practice.SetPlayerPlacer(<adapter>);      // see below
```

Seam contract:
- **Bosses may not reference Player** (SHARED_CONTRACTS §9), so the effigy cannot move the player. `PracticeEffigyScenario.SetPlayerPlacer(IArenaPlaceable)`
  takes an adapter the scene root supplies; `IArenaPlaceable` is one method, `void PlaceAt(Vector3 position, float yawDegrees)` (declared in
  `Scripts/Bosses/PracticeEffigy/PracticeEffigyScenario.cs`). Wrap `PlayerController`'s teleport in a small class in B6's domain. **Without it the
  player row is resolved and reported in `LastNote` but not applied** — never silently ignored.
- Arena frame: north = +Z, east = +X, yaw 0 faces +Z (matches `LabSceneBuilder`: the effigy at +Z is "north of the player"). Anchors are the
  Contracts vocabulary `center | edge.north|east|south|west | corner.ne|nw|se|sw`, case- and space-insensitive; unknown anchors fall back to the
  centre and say so in `LastNote` rather than guessing. Defaults: arena centre (0,0,0), radius 14 m, edge inset 1.5 m (`LabSceneBuilder.ArenaRadius`),
  configurable through `Configure`/`SetArena`.
- **Same anchor for both rows** (every F1 catalog row is `center`/`center`): the player takes the anchor and its `facingDeg`; the boss stands
  `standoffMetres` ahead along the player's facing and faces the player, and the boss row's own `facingDeg` is ignored (noted in `LastNote`).
  With the default 1.7 m standoff this reproduces `LabSceneBuilder`'s hand placement **exactly** — player (0,0,0) yaw 0, effigy (0,0,1.7) yaw 180
  — so wiring the seam does not move the actors the cycle-1 captures were scored at.
- **Critic 3's glaive request** ("player 2.0–2.2 m from the effigy centre") is one call: `scenario.SetStandoff(2.1f)` before `Load`, or a scenario
  row with distinct anchors. The catalog row itself is B6's (`ScenarioCatalog.PlayerFullKit`).
- `Load` also applies the boss block: `health` (−1 = max), `breakMeter`, `aiFreeze`. These are stored as **scenario start state**, so
  `ScenarioRunner`'s own `effigy.ResetEncounter(seed)` after `Load` keeps them instead of wiping them. `Reset()` re-applies the last scenario in
  place (synchronous, no scene reload). `Query()` reports phase / health / Break / `practice_effigy`.

## 4. P2 — hurtboxes

Re-authored (`PracticeEffigyDefinition.DefaultHurtboxes`), and the rules are enforced by `ValidateHurtboxes` for anyone who edits them later:

| id | zone | surface | capsule | reach |
|---|---|---|---|---|
| `body` | Body | Iron | a (0, 0.85, 0) → b (0, 1.45, 0), r 0.50 | y 0.35–1.95 — **first in the array** |
| `base` | Leg | Stone | a (0, 0.12, 0) → b (0, 0.22, 0), r 0.40 | top **0.62 m** (was 1.00 m) |
| `crown` | Head | Brass | a (0, 1.90, 0) → b (0, 2.05, 0), r 0.30 | y 1.60–2.35 |

Two independent rules decide the zone: HitDetection stops at the **first sub-step** of the sweep that overlaps anything, then keeps the **first
hurtbox in array order** within that sub-step. The shipped cycle-1 asset had the Leg plinth **first in the array** *and* reaching 1.00 m, so it won
both ways. Verified against the real synthesized kit tracks with a Python mirror of `HitShapeSynthesizer` + `HitDetection`
(`Logs/offline/b5/hurtbox_probe.py`, results `hurtbox_probe_results.txt`), 30 damaging kit attacks × five spacings:

| spacing | before (shipped cycle-1 asset) | after |
|---|---|---|
| 0.98 m | Body 25, Leg 4, Head 1 | Body 26, **Leg 1**, Head 3 |
| 1.20 m | Body 23, Leg 5, Head 2 | Body 25, **Leg 1**, Head 4 |
| 1.45 m | Body 25, Leg 5, Head 0 | Body 24, **Leg 1**, Head 5 |
| **1.70 m** (kit) | Body 22, Leg 5, Head 1, miss 2 | Body 24, **Leg 1**, Head 3, miss 2 |
| 2.10 m | Body 18, Leg 9, Head 0, miss 3 | Body 26, **Leg 1**, Head 0, miss 3 |

`maul.light1` ("Low Toll", the move the critics cite landing on `practice_effigy/leg`) now resolves on the **body at every spacing**. The single
remaining Leg contact is `maul.dodgeattack` (Rising Stone — grip 0.85 m, pitch −40°→+50°, a deliberate rising strike from below), which *should*
start at the plinth; the Leg zone stays reachable so the BALANCE zone multipliers are not dead data. The Head count rises because overheads and
slams now cross the crown at their earliest overlapping sample, which is where the riposte weak-point 1.15× lives. The two misses at 1.70 m are
`vigil.utility` (reach ×0.40) and `maul.utility` (×0.32) — correctly out of reach.
BALANCE zone multipliers are untouched (Body/Head/Leg all 1/1; the head bonus remains the riposte window's 1.15× for 1.4 s).

**Independent corroboration:** B2's `Assets/Bellwrought/Tests/EditMode/Combat/ContactBandTests.cs` hard-codes this exact stack (`AddEffigy`) and
asserts catalog damage/Break for 27 kit moves at 1.7 m plus a whiff list of `vigil.utility` / `maul.utility` / `vigil.art.stance` / `maul.art.leap`.
Their table and my probe agree on every row. **That test is coupled to my array** — see "Remaining risks" §4.

## 5. P2 — materials and silhouette

`PracticeEffigyGenerator` now authors five URP Lit materials into `Assets/Bellwrought/Prefabs/Bosses/Materials/` and **refuses to save a prefab
whose renderers reference a package/built-in material** (gate 28.2 is enforced by the generator, not by review):

| material | base (sRGB) | Y | A5 §1.5 band | metallic | smoothness |
|---|---|---|---|---|---|
| `m_effigy_iron` | `#66757D` cool | 0.170 | 0.06–0.18 | 0.70 (0.60–0.85) | 0.45 (0.35–0.55) |
| `m_effigy_brass` | `#BC9550` warm | 0.328 | 0.15–0.35 | 0.85 (0.80–0.95) | 0.55 (0.45–0.65) |
| `m_effigy_stone` | `#7A7468` | 0.176 | 0.10–0.45 | 0 | 0.18 (0.10–0.25) |
| `m_effigy_wax` | `#C9B58F` | 0.474 | 0.35–0.50 | 0 | 0.45 (0.40–0.55) |
| `m_effigy_ember` | `#3A1A12` | 0.017 | — | 0 | 0.30 + HDR emission (2.2, 0.95, 0.35) |

Iron and brass are authored near the **top** of their bands on purpose: §1.5 warns "metallic darkens", critic 2 measured the effigy rendering at
Y 0.13 on a floor lit to Y 0.03, and A5 §28 cat. 27 wants the boss accent ≥ 3:1 against the floor. Authoring mid-band would have made the "fix"
render darker than the default material it replaces.

**Silhouette feature** (A5 §1.2: silhouette-critical features ≥ 0.12 m; asymmetry on top surfaces, which the 52° camera sees most): the bell now
hangs from a **1.60 m × 0.14 m iron yoke/headstock** at y 2.34 with an asymmetric 0.12 m hanger on the left and a 0.22 m brass finial on the
right, plus a wax collar, three wax candle stubs with emissive embers on the right shoulder and two wax drips down the front-right. Every feature
clears 0.12 m; the yoke is ~0.66 × the stack's height, so it breaks the silhouette at any legible size. Primitives are kept (allowed this
fencepost); 18 renderers on 5 authored materials, no colliders (hit truth is the capsule track, D-006).
The ember renderers are also the pose's emission channel (`MaterialPropertyBlock` on `_EmissionColor`, ×3 while broken).

---

```
Result: COMPLETE

Work completed:
  The Combat Lab's Practice Effigy now pays off a Break visibly, keeps what the Break bought, can be placed by a
  scenario, is hit where a player aims, and carries no default material.
  - Break payoff: the bell stack tilts 22 deg toward the player (with a stagger lurch, a sink and blown embers) from
    the Break tick through the whole 2.4 s riposte window and the 0.8 s get-up - 228 ticks of unbroken broken-state,
    driven off the combat clock so hit-stop and captures stay deterministic. The window's open and close are published
    (BossStateChanged Stagger->RiposteWindow, RiposteWindow->Recover, BreakOccurred, BreakEnded) for B6 to cue, and are
    readable as PosePhase / InRiposteWindow / RiposteOpenTick / RiposteCloseTick. The Break bar the HUD draws is the
    number the resolver holds on every published tick, including the reset to 0 at the window's close.
  - Refill: the dummy no longer restores 4 s after the last hit. It waits 10 s of quiet counted from the LATER of the
    last hit and the riposte window's close, never during a Break, and never inside 3 s of a window closing; the
    definition's validator now rejects any refill shorter than the whole Break cycle plus the grace.
  - Placement: the effigy side of IPracticeScenario exists and resolves the Contracts anchor vocabulary
    (center / edge.* / corner.* + facingDeg) against the Lab's 28 m arena, applies the boss block (health, Break meter,
    aiFreeze) as scenario start state that survives the runner's reset, and forwards the player's row to a one-method
    seam the scene root wires. Center/center reproduces LabSceneBuilder's hand placement exactly.
  - Hurtboxes: the plinth's Leg capsule tops out at 0.62 m instead of 1.00 m and the body precedes it in the array, so
    body contacts are the normal case at kit spacing (Leg contacts across 30 kit attacks x 5 spacings: 4-9 -> exactly 1,
    the maul's deliberate rising dodge-attack). BALANCE zone multipliers unchanged.
  - Materials: five authored URP Lit materials (iron / brass / stone / wax / emissive ember) on all 18 renderers, with
    the generator refusing to save a prefab that still references a package material, plus a 1.6 m yoke/headstock,
    asymmetric hanger, brass finial, candle stubs and wax drips as the silhouette feature.
  - Three real defects in the previous session's own uncommitted work found and fixed (migration that would have
    skipped the only stale asset; a long.MinValue overflow that froze the Break bar; a reset that never retracted an
    open window). All three are pinned by tests.

Files changed:
  modified  Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/PracticeEffigy.cs
  modified  Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/PracticeEffigyDefinition.cs
  new       Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/ArenaAnchors.cs
  new       Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/EffigyBrokenPose.cs
  new       Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/EffigyRefillModel.cs
  new       Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/PracticeEffigyPose.cs
  new       Assets/Bellwrought/Scripts/Bosses/PracticeEffigy/PracticeEffigyScenario.cs
  modified  Assets/Bellwrought/Scripts/Bosses/Editor/PracticeEffigyGenerator.cs
  modified  Assets/Bellwrought/Scripts/Bosses/BreakMeterModel.cs
  new       Assets/Bellwrought/Tests/EditMode/Bosses/EffigyBreakPayoffTests.cs
  new       Assets/Bellwrought/Tests/EditMode/Bosses/EffigyPlacementAndHurtboxTests.cs
  new       Assets/Bellwrought/Tests/PlayMode/Bosses/PracticeEffigyBrokenStateTests.cs
  modified  Docs/WaveB/B5_fixwave2_report.md   (this file; the only Docs/ write allowed)
  evidence  Logs/offline/b5/**  (compile logs, -warnaserror logs, offline test run, hurtbox probe + results, harness sources)
  NOT written by me, and stale until root regenerates:
    Assets/Bellwrought/Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset  (still the cycle-1 data)
    Assets/Bellwrought/Prefabs/Bosses/PracticeEffigy.prefab                        (still 6 renderers on URP default Lit.mat)

Commands run:
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses               -OutDir C:\PFS\projects\bellwrought\Logs\offline\b5
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses.Editor        -OutDir C:\PFS\projects\bellwrought\Logs\offline\b5
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Bosses -OutDir C:\PFS\projects\bellwrought\Logs\offline\b5
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses -OutDir C:\PFS\projects\bellwrought\Logs\offline\b5
  powershell -NoProfile -ExecutionPolicy Bypass -File .\Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses -OutDir C:\PFS\projects\bellwrought\Logs\offline\b5 -WarnAsError   (FAILS on a dependency I do not own - see below)
  powershell -NoProfile -ExecutionPolicy Bypass -File <scratch>\warnaserror_mine.ps1                                          (replays each .rsp with -warnaserror; copy at Logs\offline\b5\offline_runner\warnaserror_mine.ps1)
  <scratch>\runner\bin\Release\net8.0\OfflineTestRunner.exe Logs\offline\b5\Bellwrought.Tests.EditMode.Bosses.dll  ...rsp     (sources copied to Logs\offline\b5\offline_runner\)
  python Logs\offline\b5\hurtbox_probe.py cycle1   /   python Logs\offline\b5\hurtbox_probe.py current

Evidence:
  COMPILE (0 errors, 0 warnings each; log path -> fact)
    Logs\offline\b5\Bellwrought.Bosses_compile.log                    - runtime effigy code compiles: exit 0 errors 0 warnings 0
    Logs\offline\b5\Bellwrought.Bosses.Editor_compile.log             - the prefab/data generator compiles: exit 0 errors 0 warnings 0
    Logs\offline\b5\Bellwrought.Tests.EditMode.Bosses_compile.log     - EditMode suite compiles: exit 0 errors 0 warnings 0
    Logs\offline\b5\Bellwrought.Tests.PlayMode.Bosses_compile.log     - PlayMode suite compiles: exit 0 errors 0 warnings 0
    Logs\offline\b5\Bellwrought.Bosses_warnaserror.log                - same sources, same Roslyn, same reference set, -warnaserror: exit 0
    Logs\offline\b5\Bellwrought.Bosses.Editor_warnaserror.log         - exit 0
    Logs\offline\b5\Bellwrought.Tests.EditMode.Bosses_warnaserror.log - exit 0
    Logs\offline\b5\Bellwrought.Tests.PlayMode.Bosses_warnaserror.log - exit 0
    NOTE: `compile_offline.ps1 -WarnAsError` cannot currently reach my assemblies because Bellwrought.Core fails first on
    two warnings in Scripts/Core/GameFlow.cs (CS0169 _autoLabRouted, CS0414 _titleWithoutContent) - another agent's file,
    which WAVE_B_RULES section 2 forbids me to edit. The four *_warnaserror.log files above replay the exact .rsp that
    compile_offline.ps1 generated for MY assemblies with -warnaserror prepended, so the claim is the same claim.

  TESTS RUN OFFLINE (real execution against Unity's own managed DLLs, not just compilation)
    Logs\offline\b5\offline_editmode_tests_run.log - whole Bellwrought.Tests.EditMode.Bosses assembly:
      TOTAL pass 51  fail 0  needs-editor 13
      Of the 34 tests I added: 28 pass here, 6 report NEEDS-EDITOR because ScriptableObject.CreateInstance is a Unity
      ECall that only exists inside the editor (SecurityException). Those 6 are the definition/asset-backed ones and
      need root's editor run.
    Logs\offline\b5\offline_playmode_tests_load.log - the PlayMode assembly and all its types load and resolve cleanly
      outside the editor (0 [Test] methods: every one is [UnityTest] and needs the player loop). This proves the
      assembly is well formed, nothing about the assertions.

  EDITMODE TESTS ADDED - EffigyBreakPayoffTests (19), what each proves
    Definition_ProducesExactlyTheseTunings_AndValidatesClean          the shipped asset defaults validate clean and convert to the exact Break/refill/pose tick values the behavioural tests use
    Definition_RefillOutlastsTheWholeBrokenCycle_AndValidateRejectsAShorterOne  a refill can never hide a Break; the old 4 s value is now a validation error
    Definition_MigratesAnOlderAssetOnce_AndKeepsEveryOtherTuningValue an older-stamped asset migrates once, idempotently, without clobbering unrelated tuning
    Definition_MigratesAnAssetThatPreDatesTheVersionField             REGRESSION: the cycle-1 asset (no dataVersion key) migrates despite looking current by version stamp
    Definition_LeavesALegalOperatorEditAlone                          "never refill" (0 s) and a legal hurtbox edit are not treated as stale
    Refill_NothingIsArmedUntilTheFirstHit                             an untouched dummy never "refills"
    Refill_FiresExactlyTenSecondsAfterTheLastHit_AndNotBefore         600-tick boundary, and a later hit re-arms the clock
    Refill_IsRefusedForEveryTickTheBreakWindowIsOpen                  1200 ticks of held-open window, no refill on any of them - the gate is the flag, not the clock
    Refill_IdleClockRestartsAtTheWindowClose_NotAtTheLastHit          the payoff gets a full 10 s of its own after the window
    Refill_TheThreeSecondGraceHoldsEvenWhenTheIdleDelayIsTunedShort   the 3 s grace is an invariant, proven with a 1 s idle delay
    Refill_CountdownReachesZeroExactlyWhenTheRefillIsDue              the overlay countdown and the gate agree tick for tick
    Refill_Disabled_WhenTheDelayIsZero                                0 s means never
    BreakDecay_NeverErasesProgressAcrossTheWorstCaseComboCadence      the meter is monotonic across maul L1-L2-L3-heavy-fully-charged-Deadfall at BALANCE cadence; every gap is inside the 3.0 s delay
    BreakDecay_StillStartsThreeSecondsAfterThePlayerStops             ...and decay does still start, at 30/s, once the player stops
    BrokenPose_TiltIsHeldForEveryTickOfTheRiposteWindow               all 144 ticks: Broken, tilt >= 20.5 deg, sink and ember held
    BrokenPose_StaggerRampsIntoTheHeldTilt_AndIsContinuousAtTheWindowOpen  starts upright, lurches past the held tilt, lands exactly on it with no snap at the open
    BrokenPose_GetUpRightsTheStackAndOnlyThenStopsReadingAsBroken     monotonic righting; upright only at the very end
    BrokenPose_TotalBrokenTimeCoversTheWholeBreakCycle                pose and state machine share one stagger/window/get-up length (228 ticks)
    BrokenPose_HeldTiltMovesTheCrownFarEnoughToReadAt1080p            the arithmetic behind "the break reads": 0.85 m of crown travel at the minimum held tilt

  EDITMODE TESTS ADDED - EffigyPlacementAndHurtboxTests (15), what each proves
    Hurtboxes_ValidateClean_AndKeepTheAuthoredZoneSet                the shipped track validates and keeps Body/Leg/Head on Iron/Stone/Brass
    Hurtboxes_LegCapsuleStopsBelowEveryKitSwing                      plinth top 0.62 m; even the fattest kit capsule (maul head r 0.22) swept at the lowest kit grip (0.85 m) cannot reach it
    Hurtboxes_ValidateRejectsALegCapsuleThatClimbsBackIntoTheSwingBand  re-authoring the exact cycle-1 capsule is a validation error, not a silent regression
    Hurtboxes_ValidateRejectsALegCapsuleAheadOfTheBody               array order is enforced, not just conventional
    Hurtboxes_BodyIsTheFirstOverlapAcrossTheWholeKitSwingBand        every height across the kit grip band 0.85-1.30 m, and 0.30-1.90 m generally, resolves Body
    Hurtboxes_GroundSlamsStillReachThePlinth_AndOverheadsStillReachTheCrown  Leg and Head stay reachable, so the zone multipliers are not dead data
    Hurtboxes_ZoneMultipliersAreUnchangedByFixWave2                  BALANCE multipliers are 1/1 and the head bonus is still the riposte window's 1.15x
    Anchors_ResolveTheContractsVocabulary                            center / edge.* / corner.* / empty / null / case+space; unknown anchors are refused, not guessed
    Anchors_YawFollowsUnityConvention                                0 deg = +Z north, 90 deg = +X east; yaw normalisation
    Placement_SameAnchorPutsTheBossAtKitSpacingFacingThePlayer       center/center reproduces LabSceneBuilder exactly: player (0,0,0) yaw 0, effigy (0,0,1.7) yaw 180 facing it
    Placement_StandoffFollowsThePlayersFacing                        a glaive row's 2.1 m standoff is applied along the player's facing, boss still facing back
    Placement_DistinctAnchorsAreHonouredLiterally                    distinct rows use their own positions AND their own facingDeg
    Placement_UnknownAnchorsFallBackToTheCentreAndSaySo              a bad anchor degrades to centre with an explanatory note
    Placement_NullBlockIsTreatedAsCentreCentre                       a scenario with no placement block still gets kit spacing
    Placement_HonoursAnOffCentreArena                                anchors are relative to the configured arena centre

  PLAYMODE TESTS ADDED - PracticeEffigyBrokenStateTests (10), what each proves
    (real components under the real SimulationDriver, ticks stepped through ICombatClockControl - no wall time)
    Break_PublishesWindowOpenAndClose_AndTheEffigyIsPosedBrokenForEveryTickOfIt
        the three BossStateChanged events land on the right ticks; RiposteCloseTick - RiposteOpenTick == 144;
        BreakEnded reports 2.4 s; and for EVERY one of the 144 window ticks the Visual transform is tilted > 15 deg and
        the crown is > 0.5 m from where it stands upright - i.e. the punish window is visible on the effigy, not just in the HUD
    Break_TheEffigyIsPosedBrokenForTheWholeCycle_AndUprightAtNoOtherTime   228/228 ticks broken, upright before and after
    Break_MeterPresentationNeverDisagreesWithTheResolver             every BreakMeterChanged equals the resolver's meter AT the publishing tick; decay is republished; the last value is the 0 the resolver holds; an empty meter stops republishing
    Break_MeterIsStillRepublishedAfterTwoIdenticalScenarioSeededResets  REGRESSION for the long.MinValue overflow: the bar keeps following a decaying seeded meter
    Reset_MidWindow_RetractsTheBreakWindowForPresentation            REGRESSION: a reset during the window publishes RiposteWindow->Acquire, clears the pose, the meter and the lockout
    Refill_DoesNotEraseWhatABreakBought_UntilTenQuietSecondsAfterTheWindowCloses  health stays down for the whole broken cycle plus 600 ticks measured from the window close, then restores exactly once and publishes it
    Refill_EveryHitRearmsTheIdleClock                                five hits at 9.5 s spacing never restore; 10 s after the last one does
    Scenario_PlacesBothActorsFromThePlacementRows_AndAppliesTheBossBlock  Load places the effigy at (0,0,1.7) yaw 180, forwards the player row to the placer, applies health/Break/aiFreeze, and they survive the runner's second ResetEncounter; Query and Reset behave
    Scenario_HonoursEdgeAnchorsAndSaysWhenNoPlayerPlacerIsWired      edge.north/edge.south are applied; an unwired player seam is reported in LastNote, not silently ignored
    Scenario_TheEffigyIsAlsoTheLabsBossEncounter                     ForceAttack runs while the AI is frozen; IBossEncounter.State reports Attack then Stagger then RiposteWindow

  HURTBOX PROBE (sweep-level cross-check that could not live in my test assembly)
    Logs\offline\b5\hurtbox_probe.py + hurtbox_probe_results.txt - a Python mirror of HitShapeSynthesizer + HitDetection
    over Data/Weapons/attacks.json: 30 damaging kit attacks x 5 spacings, before vs after. Leg contacts 4-9 -> 1;
    maul.light1 leg at every spacing -> body at every spacing. Corroborated independently by B2's
    Tests/EditMode/Combat/ContactBandTests.cs, which hard-codes the same stack and the same 1.7 m whiff list.

Remaining risks:
  1. ROOT MUST REGENERATE CONTENT BEFORE ANY CAPTURE. Both generated artefacts on disk are still the critic-cycle-1
     versions and none of items 2, 4 or 5 above are real until the generator runs:
       Data/Bosses/PracticeEffigy/PracticeEffigyDefinition.asset - healthRefillAfterSeconds 4, Leg hurtbox first at
         r 0.55 / top 1.00 m. `regenerate_unity_content.ps1` migrates it (PracticeEffigyData, order 100).
       Prefabs/Bosses/PracticeEffigy.prefab - 6 renderers, all on URP package default Lit.mat (guid 31321ba1...), i.e.
         gate 28.2 still fails as it stands. PracticeEffigyPrefab (order 200) rebuilds it to 18 renderers on 5 authored
         materials and adds PracticeEffigyPose + PracticeEffigyScenario. If the generator errors, it refuses to save
         rather than shipping a default material - check the ContentContext errors.
  2. I could not run Unity, so nothing here is import-verified: .meta files for the 8 new .cs files, prefab/material
     import, and every PlayMode assertion are root's to confirm. "Compiles offline" plus "runs offline where no Unity
     ECall is involved" is the strongest claim I make.
  3. `compile_offline.ps1 -WarnAsError` still fails on Bellwrought.Core (GameFlow.cs CS0169/CS0414, not my file, not my
     domain). My four assemblies are proven clean by the replayed-.rsp logs, but the tree-wide -WarnAsError gate stays
     red until whoever owns GameFlow.cs removes or uses those two fields.
  4. B2's ContactBandTests.AddEffigy hard-codes my hurtbox array (body 0.85-1.45 r0.50, base 0.12-0.22 r0.40, crown
     1.90-2.05 r0.30) and the 1.7 m standoff. They match today. Any future re-authoring of DefaultHurtboxes or of
     PracticeEffigyScenario.DefaultStandoffMetres turns their 27-row damage table red; the two must move together.
     Their DummyTarget also uses ChestHeight 1.15 / BodyHeight 2.05 where the definition says chestHeight 1.30 and
     bodyRadius 0.60 - harmless (body volume is lock-on/soft-body, not hit truth) but worth reconciling in cycle 2.
  5. The Break decay delay has only 0.16 s of headroom against a maul light-chain into a fully-charged Deadfall
     (2.84 s worst gap vs the 3.0 s BALANCE section 4 delay). Any lengthening of maul recovery or fullCharge starts
     eating Break progress mid-combo. Pinned by BreakDecay_NeverErasesProgressAcrossTheWorstCaseComboCadence, which
     goes red if it happens.
  6. Material values are authored to the A5 section 1.5 bands, not measured. The lit read depends on the Lab floor
     luminance (critic 1/2 measured 0.03; critic 3 asks for 0.15) and on the D-016 outline pass, neither of which is in
     my domain. Cat. 27's "boss accent >= 3:1 vs floor" cannot be judged until cycle 2 recaptures.
  7. Emission budget: the effigy contributes three small emissive spheres sharing ONE emissive material. A5 section 1.5
     allows <= 3 emitters per arena, each <= 2 % of screen area. If "emitter" counts objects rather than materials, the
     effigy alone consumes the Combat Lab's budget. Someone owning the arena budget should rule on it.
  8. Still no capture in which the effigy attacks: every F1 catalog row sets aiFreeze true, so guard, perfect guard and
     boss fairness remain unexercised (critics 2 and 3 both flag this). The effigy side supports it today
     (EffigyBehaviour.TelegraphedSwing / PerfectGuardTrainer, and ScenarioRunner already has effigyActiveBehaviour) -
     what is missing is a catalog row with aiFreeze false, which is B6's.
  9. The offline test runner and the hurtbox probe are my own harnesses, not project tooling. Their sources are in
     Logs/offline/b5/ so root can reproduce or discard the numbers; they are not a substitute for the editor test run.

Shared-contract change requested:
  1. Docs/BALANCE.md section 7, Practice Effigy row - append to the "Other" column:
       "; health refill 10 s idle (counted from the later of the last hit and the riposte window close), refused during a
        Break and for 3 s after the window closes; refill must be >= stagger + punish + get-up + grace"
     and add to section 9 Change log:
       | 2026-09-06 | Practice Effigy health refill | 4 s -> 10 s idle + 3 s post-riposte grace | critic cycle 1 defect 6
         (critic_3.md line 61: "effigy health silently refills 4 s later, so nothing the Break bought is visible");
         EditMode EffigyBreakPayoffTests.Refill_*, PlayMode
         PracticeEffigyBrokenStateTests.Refill_DoesNotEraseWhatABreakBought_UntilTenQuietSecondsAfterTheWindowCloses | B5 |
     (Docs/ is read-only for me; the runtime default and the validator already enforce these numbers.)

  2. Docs/QA_MATRIX.md - three new fixtures need rows (or an explicit "additional test without a row" note like the
     B2/B6 mapping notes at the bottom):
       Bellwrought.Tests.EditMode.Bosses.EffigyBreakPayoffTests            (19 tests, F1)
       Bellwrought.Tests.EditMode.Bosses.EffigyPlacementAndHurtboxTests    (15 tests, F1)
       Bellwrought.Tests.PlayMode.Bosses.PracticeEffigyBrokenStateTests    (10 tests, F1)

  3. B6 (LabSceneRoot / LabSceneBuilder / PresentationContext) - wire the practice seam so
     "[QA] no IPracticeScenario wired" stops appearing in every capture log. Exact shape in section 3 above; it needs
     (a) passing the prefab's PracticeEffigyScenario component as PresentationContext.Configure's `practice` argument
     (it is null today at LabSceneBuilder.cs:117), and (b) a small adapter in B6's domain implementing
     Bellwrought.Bosses.IArenaPlaceable (one method, void PlaceAt(Vector3, float)) over the player's teleport, handed
     to PracticeEffigyScenario.SetPlayerPlacer. Bosses cannot reference Player, so the adapter cannot live here.

  4. B6 (ScenarioCatalog) - critic 3's glaive spacing request: a scenario row that stands the player 2.0-2.2 m from the
     effigy centre. The effigy side needs no change; call scenario.SetStandoff(2.1f) before Load, or author distinct
     placement anchors. Also requested there: at least one F1 row with boss.aiFreeze = false so the effigy actually
     swings and guard / perfect guard / fairness stop being N/A (risk 8).

  5. Whoever owns Assets/Bellwrought/Scripts/Core/GameFlow.cs - remove or use `_autoLabRouted` (CS0169) and
     `_titleWithoutContent` (CS0414). They block `compile_offline.ps1 -WarnAsError` for every assembly downstream of
     Bellwrought.Core, which is all of them.
```
