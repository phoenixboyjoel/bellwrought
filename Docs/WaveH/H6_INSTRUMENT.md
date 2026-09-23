# H6 — the contact instrument (Wave H, 2026-09-22)

Implements `Docs/WaveH/AUDIT_contact_accuracy.md` and `Docs/WaveH/SOULSLIKE_SPEC.md` §8.
Lane files only: `Assets/Bellwrought/Scripts/Capture/**`, `Tools/analyze/**`, `Assets/Bellwrought/Tests/**/Capture/**`, this file.

**No Unity editor was opened and no capture was run by this lane.** Every number below is a re-read of an existing
`.analysis.json` with the new offline analyzer. Root runs the gate.

---

## 1. What was wrong, and what the rule is now

`RenderSocketProbe.cs:228-231` gated measurement on `source.ActiveDefinition != null`, and
`PlayerStateMachine.cs:136` returns a definition through the **whole** attack state. So "first contact" was the blade
grazing past during the wind-up, at attack-relative tick 0-2, and the reported 13-tick `CONTACT_LATE` delta was the
attack's own wind-up length. The boss side was already correct (`BossEncounter.cs:496` gates on `_machine.StepActive`);
the asymmetry was player-side only.

**The rule now, as implemented in `Tools/analyze/contact_analyzer.py`:**

> `T_vis` is the earliest rendered frame in `[activeStart − 1, activeEnd + 1]` of the active window the resolver
> credited, on the attack's **damaging band** (the highest `BandScale` it presents — the same link
> `HitDetection.OpenWindow` picks, never a pass-through haft), on the **hurtbox the resolver charged**, with the
> rig provably drawn. `Δ = T_hit − T_vis`, tolerance ±1 tick.

The window is reconstructed **from the document itself**: `activeHitboxes[].activeWindowTick` is `tick − SinceTick`
(`AnalysisWriter.cs:291`), so `windowStart = tick − activeWindowTick`. The window LENGTH and the damaging band come
from the catalog, which the runtime never consults at capture time — so the bound is an independent recomputation
and not an echo of the runner.

### It can still return a negative — five ways

| Flag | Fires when | Fatal |
|---|---|:-:|
| `NO_RENDER_CONTACT` | the instance recorded no contact anywhere in its attempt | yes |
| `NO_RENDER_CONTACT_IN_WINDOW` | contacts exist, but none in the window on a damaging band at the charged hurtbox. **No `T_vis` is produced** — an uncertified hit must not carry a delta that looks like a measurement | yes |
| `BAND_MISMATCH` | the damaging band reached something in the window but not the charged hurtbox, **or** the resolver charged a band the attack cannot hurt with | yes |
| `CONTACT_LATE` / `CONTACT_EARLY` | \|Δ\| > 1 against the certified `T_vis` | yes |
| `WEAPON_NOT_DRAWN` | B8, unchanged, now asked of the frame **this rule chose** | yes |
| `PREWINDOW_INTERPENETRATION` | a drawn contact before the window opened | **no** — counted and reported |

Four new refusals also block PASS: a hit whose window cannot be reconstructed, an attack id in no catalog, a
document that carries only one contact per frame (see §3), and — unchanged — simContact and unproven drawn-ness.

`PREWINDOW_INTERPENETRATION` is deliberately excluded from `totalFlags` (`NON_FATAL_FLAGS`). It is the
readability/spacing defect the old rule was accidentally measuring; naming it is how the wind-up graze stops
masquerading as a late hit. §5 reports it with numbers.

---

## 2. Before / after on the surviving capture sets

Same `.analysis.json` files, no re-capture. "Shipped" is `git show HEAD:Tools/analyze/contact_analyzer.py`
re-run today; its `a0f45d1` totals (10 / 12 / 6) reproduce `Docs/GOALS.md:117` exactly.

### `2026-09-06_a0f45d1` — the set GOALS.md cites

| kit | hits | shipped | shipped breakdown | fix wave 4 | breakdown | pre-window (non-fatal) |
|---|---:|---:|---|---:|---|---:|
| vigil | 11 | **10** | CONTACT_LATE 10 | **4** | CONTACT_EARLY 4 | 10 |
| maul | 7 | **12** | BAND_MISMATCH 6, CONTACT_LATE 6 | **0** | — | 4 |
| glaive | 10 | **6** | BAND_MISMATCH 1, CONTACT_LATE 5 | **20** | BAND_MISMATCH 10, NO_RENDER_CONTACT_IN_WINDOW 10 | 5 |

### `2026-09-06_cae099a` — the newest CombatLab set that exists

| kit | hits | shipped | shipped breakdown | fix wave 4 | breakdown | pre-window (non-fatal) |
|---|---:|---:|---|---:|---|---:|
| vigil | 12 | **13** | BAND_MISMATCH 3, CONTACT_LATE 9, EXPECTED_DAMAGE 1 | **2** | CONTACT_EARLY 1, EXPECTED_DAMAGE 1 | 9 |
| maul | 11 | **13** | BAND_MISMATCH 4, CONTACT_EARLY 1, CONTACT_LATE 6, EXPECTED_DAMAGE 1, NO_RENDER_CONTACT 1 | **3** | CONTACT_EARLY 1, EXPECTED_DAMAGE 1, NO_RENDER_CONTACT 1 | 5 |
| glaive | 12 | **4** | BAND_MISMATCH 2, CONTACT_LATE 2 | **24** | BAND_MISMATCH 12, NO_RENDER_CONTACT_IN_WINDOW 12 | 2 |

**Every one of the six runs still FAILS.** Three separate refusals see to that, and the rule is not a rubber stamp.

### Reading the three columns

* **CONTACT_LATE goes to zero everywhere.** 25 of the 28 `a0f45d1` flags that GOALS.md's row is built on were the
  wind-up. The audit's verdict (A) is confirmed against the recorded data by an independent implementation.
* **The maul is clean.** The audit predicted a residual `Δ = 2` on three maul hits and four `BAND_MISMATCH`; with
  criterion (2) applied, the head/head contact at the outcome tick certifies the hit and the haft/body graze two
  ticks earlier is correctly ignored. The maul was behaving correctly and the instrument was wrong about it. The
  audit said criterion (2) was the load-bearing one; this is what that looks like.
* **The glaive's B9 defect becomes a hard fail**, 20 / 24 findings instead of 6 / 4. Every glaive hit resolves on
  `shaft` (BandScale 0.8) while the attack's damaging bands are blade / head / haft (1.0), and no in-window rendered
  contact is on a damaging band. Note this refines B9: the RENDERED blade does reach the effigy, so the disagreement
  is between the **baked hit-shape track and the rendered rig**, not "the blade is unreachable at any separation".
  That distinction is new and belongs to whoever owns the glaive bake.
* **The vigil's 4 `CONTACT_EARLY` are a data artefact, not a finding.** On `vigil.light1` the only contact recorded
  at ticks 96-99 is (blade, **head**) while the resolver charged **body**; the body overlap existed on those frames
  and was discarded by the deepest-wins rule. The first (blade, body) row appears at tick 100, so Δ = −4. This is
  exactly the case §3 exists to fix and it **cannot be settled without a re-capture**.

### The boss set, `2026-09-21_bb49f1f-wt_attackid-evidence`

10 hits, still 10 `NO_RENDER_CONTACT` — the document predates the boss probe and contains no boss-side contact at
all. Two things did change: the boss catalogs are now loaded, so `morrowfang.p1.foreclaw_rake` shows
`EXPECTED_DAMAGE` (18 applied vs 22 authored — **unverified, possibly a branch-level scale the analyzer does not
model; H2/H4's to confirm, not mine**), and the reused instance ids are no longer collapsed. Instance `12884901889`
appears at tick 361 (Collar Toll) **and** at 1890 (Shoulder Rush) because the arena retries in place and restarts
the machine's numbering; the shipped reading scored the second attempt against the first attempt's window, 1500
ticks away. Windows are now grouped per attempt.

**The `CONTACT_LATE: 10` in that document is not evidence of anything.** It was stamped by `AnalysisWriter` from the
SIMULATION's `HitContact` tick — a constant 2-tick resolver-internal lag on boss hits no probe could see. That is
fixed at source (§3) but the already-written document still carries it, and `merged = max(frames, summary, analyzer)`
still reports it with a flag-source mismatch beside it. **Do not propagate this number.**

---

## 3. What changed in the capture side

### `visibleContact` → a per-frame contacts ARRAY, and a per-frame per-subject array

The probe kept only the deepest overlap per frame (`dist < best`), so the maul's long haft crossing the wide body
capsule (r 0.50) beat its compact head reaching the head capsule (r 0.30) by two ticks and a haft graze certified a
head hit. `ContactSweep.Sweep` now records **one sample per (link × hurtbox) pair**, keeping the deepest sub-sample
of that pair rather than the deepest pair of the frame. Nothing is dropped silently: `contactsDropped` is written
when the fixed buffer overflows.

`visibleContact` stays an OBJECT and gains `contacts[]`. It did not become a bare array for two reasons, both
load-bearing: the frame-level B8 facts (`rendererDrawn`, `socketCount`, `method`) are properties of the frame, not
of a contact, and they must survive on frames with **no** contact — a bare array would delete the drawn-check's
per-frame record; and every surviving `.analysis.json` would fail schema validation, so the rule could not have been
validated against the sets in §2 at all. The array requirement is met by `contacts[]`, and the analyzer reports
`perFrameContactArray: false` and **refuses PASS** for any document that carries only the deepest overlap.

`visibleContacts[]` (plural) is the new per-SUBJECT array — one entry per swinging rig on that frame.

New per-frame facts on each subject block: `subject`, `attackLocalTick`, `inActiveWindow`, `activeWindowIndex`,
`activeWindowStartTick`, `activeWindowEndTick`, `damagingBands[]`. Each contact row carries
`band / zone / surface / link / part / hurtbox / depth / damagingBand / point / tickFraction`.

### The contact tick is pinned BEFORE `hitEvents`

`AnalysisWriter` wrote `hitEvents` at `:321` and pinned `_renderContactTick` at `:387-389` — same frame, hit first.
Six of twenty-eight `a0f45d1` hits recorded `renderContactTick: null`, and in **every one** the first contact tick
equalled the outcome tick: the measurement was discarding its own honest zero-delta results, and the analyzer then
rescued them through a fallback so they scored "ok" for the wrong reason. `PinRenderContact` now runs at the top of
`AppendFrame`, for every subject. Each hit row also gains `renderContactInWindow`, so a reader can tell a
certification from a wind-up graze without recomputing anything.

### `CONTACT_LATE` is no longer stamped from the simulation's contact tick

`WriteHit` raised `CONTACT_LATE` when `tick − contactTick > 1`, where `contactTick` is the resolver's own
`HitContact`. On a boss run that is a constant 2-tick internal lag on hits the probe cannot see, and it propagated
as if it were evidence of late hit registration. The frame flag now comes from the RENDER contact, and only when
that contact was inside the credited window. The sim's lag is still reported, as `summary.simContactLagHits`.

### A boss-subject probe exists

`Assets/Bellwrought/Scripts/Capture/BossSocketProbe.cs`. It chains the rig's `Hit_<Part>_<A|B|C>` deform bones
(SHARED_CONTRACTS §13, D-022) by consecutive letters — `Hit_Jaw_A→B` is the bite volume, `Hit_Chain_A→B→C` the
dragging chain — and sweeps them against the **player's** hurtboxes through the same `ContactSweep`. It is armed by
`ScenarioRunner` whenever the scenario's target is an `IAttackTrackSource`, and wired for boss scenes by
`QaCaptureStage.BuildStage`. It runs at execution order 901, after the player probe (900), and closes the tick with
both subjects in hand.

**Two things in it are assumptions, not measurements, and a wrong value moves the contact tick:**

* **Link radius.** A rig socket is a point. The defaults mirror the design's own volume radii for Morrowfang
  (bite 0.38, rake 0.42, rush 0.50, chain 0.28, collar 0.30) and are settable per part.
* **Band label per part.** A boss attack authors no bands (`authored: false` → `ContactBandRule.Uniform`) and its
  damage volume is procedural (`BossHitVolume.Frontal` / `GroundImpact` / `FloorTrail`) with the band hand-assigned
  per attack. The probe's part→band table mirrors those assignments so the analyzer compares like with like. It is a
  published mapping; a disagreement between it and the resolver is a finding worth having, not a bug in the table.

Because boss bands are Uniform, criterion (2) **degenerates for a boss**: every band is a damaging band. Criteria
(1), (3) and (4) carry the boss gate. Say so when quoting a Morrowfang score.

### Three scenarios in which the player actually attacks Morrowfang

`ScenarioCatalog.cs:197` hard-coded `input.file = "idle"` for every boss scenario, so **every Morrowfang capture in
this project's history is the player standing still.** Added, one per weapon (§16.10: "captured live with all three"):

| scenario | weapon | scene | ticks |
|---|---|---|---:|
| `morrowfang-contact-vigil` | `vigil_blade` | `Bosses/Morrowfang` | 3600 |
| `morrowfang-contact-maul` | `grave_maul` | `Bosses/Morrowfang` | 3600 |
| `morrowfang-contact-glaive` | `thorn_glaive` | `Bosses/Morrowfang` | 3600 |

`input.file = "bosskit"` (`ScriptedInputSource.BossKit`): lock on, then six cycles of closed-loop approach → light
chain → heavy → dodge out. The boss is **not** ai-frozen and the player is **not** invulnerable — a contact gate
scored against a frozen target measures a mannequin. `NoBranchSwitch` is not among the invariants: a player who
interrupts the boss makes it switch branches, and that is the machine behaving correctly.

The approach gates use a 0.35 m tolerance and a 300-tick budget rather than the Lab kit's 0.12 m / 180, because the
target moves. **That costs contact-tick precision** and is the reason the kit captures keep the tight one.

```powershell
.\Tools\capture_boss.ps1 -Boss morrowfang -Golden -Purpose contact-evidence `
  -Scenario morrowfang-contact-vigil,morrowfang-contact-maul,morrowfang-contact-glaive
```

No wrapper change was needed; `capture_boss.ps1` already takes a scenario list and invokes the analyzer.
The windowed-capture caveat from the audit still stands: `ProjectSettings` has `runInBackground: 0`, so a
gate-quality capture must be windowed and focused for its full duration, or that setting must be flipped first.
That is root's call and outside this lane.

---

## 4. Tests

* `Tools/analyze/test_contact_analyzer.py` — **31 green** (`python Tools/analyze/test_contact_analyzer.py`).
  New: the wind-up graze is not a late hit; it is counted and never fatal; a genuinely late in-window contact still
  fails; a contact after the outcome is `CONTACT_EARLY`; a pass-through-band-only window is a hard fail with no
  delta; a wrong hurtbox is `BAND_MISMATCH`; the array beats the deepest overlap; a single-contact-per-frame
  document cannot PASS; a hit with no reconstructable window is refused; an attack in no catalog is refused;
  repeated instance ids get their own window; a boss subject block is read and scored; boss catalogs merge and
  `authored: false` is Uniform rather than all-zero. Every pre-existing pin still passes.
* `Assets/Bellwrought/Tests/PlayMode/Capture/ContactInstrumentTests.cs` — new, category `H6`, 12 tests: the sweep
  records every link × hurtbox pair; the contact on the outcome tick is pinned not discarded; the frame writes the
  whole array; the sim's contact lag is reported and not flagged; an in-window late contact still flags; a
  pre-window graze does not; the boss probe chains `Hit_*` sockets, reports none rather than guessing, parses
  `Hit_Paw_L_B`, and reports not-drawn for a rig that draws nothing; one frame carries both subjects.
* `Tools/compile_offline.ps1 -Assembly All` — 54 assemblies, **0 errors, 0 warnings**. A fast filter, not proof:
  it approximates Unity's define set and runs no tests. `run_playmode_tests.ps1` is root's.

---

## 5. A genuine defect, measured — not fixed

The wind-up graze is real. It is recorded with `rendererDrawn: true`, and the effigy's hurtbox radii match its
visual primitives exactly (`PracticeEffigyGenerator.cs:141,144` — body r 0.50, crown r 0.30), so this is **not**
hurtbox generosity: for a couple of ticks the drawn weapon really does enter the target's visible silhouette before
the strike. Counted as `PREWINDOW_INTERPENETRATION`, never fatal, and it belongs to nobody this wave.

`hits` = hits whose instance recorded a drawn contact before its window opened. `lead` = ticks between the earliest
such contact and the window opening, i.e. how long the weapon sits inside the silhouette before the strike.

| set | kit | hits | pre-window contact frames, by attack | worst lead (ticks) |
|---|---|---:|---|---:|
| a0f45d1 | vigil | 10 / 11 | light2 39, light1 12, heavy 10, light3 1 | heavy **32**, light3 17, light2 14, light1 13 |
| a0f45d1 | maul | 4 / 7 | light1 27, heavy 1 | heavy **44**, light1 19 |
| a0f45d1 | glaive | 5 / 10 | light1 3, heavy 1, light2 1 | heavy **31**, light2 14, light1 12 |
| cae099a | vigil | 9 / 12 | light2 23, dodgeattack 9, heavy 6, light1 4, light3 1 | heavy **32**, light3 17, light2 14, light1 13, dodgeattack 10 |
| cae099a | maul | 5 / 11 | light1 29, dodgeattack 7 | light1 **19**, dodgeattack 12 |
| cae099a | glaive | 2 / 12 | light1 1, dodgeattack 1 | light1 **12**, dodgeattack 10 |

Read in seconds: the heavies hold the weapon inside the target for **0.5 s** of wind-up (32-44 ticks) at the current
kit spacing, and the lights for 0.2-0.3 s. The wider spacing of `cae099a` (0.91-1.43 m, B9) reduces the count but
not the lead.

**Caveat, unresolved and important:** `rendererInGameplayFrustum` is `false` on exactly those frames while
`rendererDrawn` is `true`, and **nobody has opened the video to confirm this is visible on screen.** Resolve by eye
on `cap_player-vigil-full-kit_front34_t01_review025.mp4` around the flagged ticks before spending anything on it.

---

## 6. Staleness — read this before re-ticking anything

**The structural verdict is current.** `RenderSocketProbe.cs` and `contact_analyzer.py` were untouched between
`a0f45d1` and HEAD except by `13b5aab` (the analyzer-correction commit itself), and no player attack's `windUpEnd`,
`active`, `arc` or `motion` changed between the capture commit and HEAD.

**The windows the rule bounds against are byte-identical to the capture commit.** Checked directly: `windUpEnd`,
`active[]` and `bands` for all 34 rows of `Data/Weapons/attacks.json` are the same at `a0f45d1`, at HEAD, and in the
current worktree (H1 is editing that file concurrently and has not touched those fields). Same for all 20 rows of
`Data/Bosses/Morrowfang/morrowfang-attacks.json`, HEAD vs worktree. So §2 is not an artefact of a moved window.

**The tick values are not.** `0cca248` (Wave F) re-timed every swing clip's acceleration through the strike. The
authored window is unchanged but WHERE THE WEAPON SITS INSIDE IT HAS MOVED, and individual deltas could shift 1-2
ticks in an **unknown direction**. No CombatLab capture exists after Wave D.

**Nothing in §2 is a PASS and nothing here re-ticks anything.** Root decides re-ticks. The recorded lesson is that
this row was already re-ticked once on evidence that was not evidence.

### What this rule has NOT been tested against

1. **Any capture taken with the new probe.** Every number in §2 is a re-read of documents written by the OLD probe,
   which keeps one contact per frame. Criteria (2) and (3) are therefore evaluated against a lossy record — the
   analyzer says so and refuses PASS for it — and the vigil's 4 `CONTACT_EARLY` are that lossiness, not a finding.
2. **Any boss-subject contact data at all.** `BossSocketProbe` compiles and its socket chaining, drawn-check and
   packing are unit-tested against synthetic rigs. It has never measured Morrowfang. Its link radii and its
   part→band table are unvalidated assumptions (§3).
3. **The `bosskit` script against a live boss.** It has never run. Whether the hard lock keeps the player facing a
   circling hound, whether the 0.35 m gates settle, whether the player survives 3600 ticks, and how many hits it
   actually lands are all unknown. Expect the first run to need tuning, and expect gate expiries to flag it.
4. **A multi-window attack whose windows share one instance.** `_credited_window` picks the shortest authored window
   that could contain the outcome; `maul.charged` and `maul.art.land` appear once or twice across both sets and
   neither exercised the ambiguous path.
5. **Buffer overflow.** `ContactSweep.MaxContactsPerFrame` is 32 and `BossSocketProbe.MaxLinks` is 12.
   Morrowfang's seven links against its hurtbox set fits, arithmetically. Nothing has measured it.
6. **The lossy record can bias Δ downward.** Where an earlier damaging-band contact was hidden by a deeper one, the
   rule picks a later tick and reports a SMALLER delta than the truth. The maul's clean sheet in §2 could be that.
   Only a capture with the array settles it.

---

## 7. Fix wave — the three red PlayMode tests (2026-09-22)

Root's gate run (`TestResults/PlayMode/20260922-163228.xml`, 197 total / 7 failed) put three failures in this lane.
**No Unity editor was opened and no PlayMode test was run by this lane**, then or now — root owns the single editor.
Each verdict below is reasoned from the source and filtered through `Tools\compile_offline.ps1 -Assembly All`
(53 assemblies, **0 errors, 0 warnings**), which is a fast filter and not proof. Note §54 says "54 assemblies";
today it compiles 53, so one asmdef left the project between waves — not this lane's, and worth a glance.

| # | test | verdict | one line |
|---|---|---|---|
| 1 | `AnalysisWriterTests.ContactToOutcomeBeyondOneTick_IsContactLate_AndProbesFlagDrift` | **test was stale** | it asserted the rule §3 deliberately removed |
| 2 | `AnalysisWriterTests.SchemaMatchesAnalyzerContract_AndDoubleHitIsFlagged` | **test was stale**, and was double-counting one defect | same rule, plus the flag it wanted was DOUBLE_HIT wearing a second name |
| 3 | `ContactInstrumentTests.BossSocketProbe_ChainsTheRigsHitSockets` | **the test was wrong; the probe was right** | the fixture has five `Hit_*` transforms, not six — the sixth child is `Spine_01` |

### 1 and 2 — stale, and one of them was counting a defect twice

Both are pre-existing `F1` tests that drive `AnalysisWriter` with **no probe at all**: every `AppendFrame` call in
them passes `RenderContact.None`, so `_renderSocketFrames` stays 0 and the document's `header.contactMethod` is
`simContact`. Under the shipped rule `WriteHit` raised `CONTACT_LATE` whenever `tick − contactTick > 1`, where
`contactTick` is the SIMULATION's own `HitContact` — so these two tests were asserting exactly the artefact §3 exists
to remove, from documents that contain no visible-contact evidence whatsoever. `CONTACT_LATE` is now
`|T_hit − T_vis|` against a RENDERED contact inside the credited window; there is no `T_vis` in either run, so there
is no claim to make, and 0 is the correct answer. **Stale, both.**

Test 2 is worse than stale on its own terms. Its `CONTACT_LATE` came from a duplicate outcome at tick 6 measured
against the contact at tick 3 that the FIRST outcome (tick 4) had already consumed. That distance is not a property
of hit registration at all — it is the duplicate's distance from a contact that was never its own. The run already
flags `DOUBLE_HIT` on that same frame. The old assertion made one defect score two flags, and `TotalFlags` 2 was
that double count. It is 1 now.

Neither test became a rubber stamp:

* Test 2's run **still FAILS** — `DOUBLE_HIT` 1, `contactPass` false — and the analyzer additionally refuses the
  whole document for `contactMethod != renderSocket` (`contact_analyzer.py:890-899`).
* Test 1's run **still FAILS** on `VFX_DRIFT` 1, which is asserted.
* The 3-tick sim distance is not deleted, it is **re-homed and newly pinned**: both tests now assert
  `SimContactLagHits == 1`. Re-stamp `CONTACT_LATE` from the sim tick and test 2 goes red on the `DoesNotContain`;
  stop counting the lag and both go red on the new assertion. The positive case — an in-window rendered contact that
  IS genuinely late — is `ContactInstrumentTests.AnalysisWriter_AnInWindowRenderContactThatIsLateStillFlags`,
  unchanged and still asserting 1.

Test 1 is renamed `ContactToOutcomeBeyondOneTick_IsSimLagNotContactLate_AndProbesFlagDrift`, because its old name
asserted the removed rule in the gate output itself. Test 2 keeps its name; only the two `CONTACT_LATE` expectations
and `TotalFlags` moved.

### 3 — my test miscounted my own fixture

`BossSocketProbe.Resolve` increments `_socketCount` for every transform whose name starts with `Hit_`. The fixture
built six children — `Hit_Jaw_A`, `Hit_Jaw_B`, `Hit_Chain_A`, `Hit_Chain_B`, `Hit_Chain_C` and **`Spine_01`** — and
the assertion counted the six `Child(...)` calls rather than the five hit sockets among them. `SocketCount` 5 and
`LinkCount` 3 were both correct; the expected `6` was an off-by-one in the test. **This is not evidence about the
link radii or the part→band table** (§6.2) — nothing in this test touches either; both remain unvalidated
assumptions, and `BossSocketProbe` still has never measured Morrowfang.

Fixed by making the fixture match the claim rather than by lowering the number, because the assertion's own message
("every `Hit_*` transform is counted, chained or not") was not exercised by it: all five sockets were chained.
The fixture now also carries **`Hit_Collar_A` with no `Hit_Collar_B`** — a well-formed socket with no partner. The
rig therefore genuinely presents six sockets and three links, `SocketCount != 2 × LinkCount` for a real reason, and
the test now asserts `CollectionAssert.DoesNotContain(names, "Collar_AB")`. That is the case that matters on a real
import: a rig that lost one socket of a pair must read as "six sockets, three links", not as a smaller rig.
No probe code changed.

### One thing I changed that root did not ask for, and can revert in one line

`ScenarioRunner.cs:596` downgraded a capture's exit code `Pass → Flags` on `!_analysis.ContactPass`. Because
`CONTACT_LATE` no longer comes from the sim tick, a **contact capture that measured nothing at all** can now reach
`Finalize` with zero flags and exit `Pass` — the "gate that cannot fail" shape, opened by this lane's own rework.
The analyzer already refuses such a document, and the runner already logged a note saying so; the runner's exit code
was the only thing still disagreeing. It now also downgrades to `Flags` when `ContactMethod != renderSocket`, and
adds a note saying why. This only affects scenarios that requested contact analysis (`_analysis` is null otherwise),
so perf / memory / atmosphere captures are untouched, and a capture whose probe found sockets is unaffected. **No
PlayMode test covers this path, so it is unverified by anything except the compile filter** — delete the added block
just below `ScenarioRunner.cs:596` to restore the old behaviour.

### Re-validation: the §2 tables still reproduce, byte for byte

`Tools/analyze/**` was **not modified** in this fix wave. Re-run today anyway, same files, no re-capture:

* `python Tools/analyze/test_contact_analyzer.py` — **31 green.**
* Shipped analyzer (`git show HEAD:Tools/analyze/contact_analyzer.py`) on `2026-09-06_a0f45d1`:
  vigil **10** (CONTACT_LATE 10), maul **12** (BAND_MISMATCH 6, CONTACT_LATE 6), glaive **6** (BAND_MISMATCH 1,
  CONTACT_LATE 5). Matches §2 and `Docs/GOALS.md:117` exactly.
* Current analyzer on `a0f45d1`: vigil **4** (CONTACT_EARLY 4) / pre-window 10; maul **0** / pre-window 4;
  glaive **20** (BAND_MISMATCH 10, NO_RENDER_CONTACT_IN_WINDOW 10) / pre-window 5.
* Current analyzer on `cae099a`: vigil **2** (CONTACT_EARLY 1, EXPECTED_DAMAGE 1) / pre-window 9; maul **3**
  (CONTACT_EARLY 1, EXPECTED_DAMAGE 1, NO_RENDER_CONTACT 1) / pre-window 5; glaive **24** (BAND_MISMATCH 12,
  NO_RENDER_CONTACT_IN_WINDOW 12) / pre-window 2.
* **All six runs exit 10 (FAIL)**, on the same refusals as §2. Nothing here re-ticks anything.

### What this fix wave has NOT been tested against

Everything in §6 still stands, plus: **these three tests have not been run.** They are correct in principle and they
compile; only root's editor can say they are green. If #3 still fails, the next thing to read is whether
`GetComponentsInChildren<Transform>(true)` is picking up a transform this fixture did not intend — it cannot pick up
the probe's own object here, because `NewBossProbe()` creates the probe on a separate `GameObject`, not under
`MorrowfangVisual`.
