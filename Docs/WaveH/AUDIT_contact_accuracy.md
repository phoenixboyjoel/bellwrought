# AUDIT — visible-contact accuracy (H-A4, 2026-09-22)

Read-only audit. Nothing outside this file was changed. Lane: H-A4. Subject: does the game register a
hit when a viewer would say the weapon touched, and is the recorded 13–14 tick gap real?

---

## 1. The verdict

**(A) — measurement artefact, with a documented (C) residual on the maul.** The 13–14 tick
`renderContactTick` gap is not a hit-registration delay. On **every** flagged hit in the
`2026-09-06_a0f45d1` set the recorded "visible contact" falls at **attack-relative tick 0–2**, i.e.
inside the **wind-up**, before `windUpEnd` and long before the first active window opens. When the
same recorded contact stream is re-read with the first contact taken **at or after the active window
opens**, the delta collapses to **0 on 22 of 28 hits and |Δ| ≤ 1 on 25 of 28**. The three exceptions
are all maul (Δ = 2), and their cause is a second, different artefact (the haft reaching the body two
ticks before the head reaches the head), not a late hit.

The proof is structural, not statistical:

* `RenderSocketProbe.cs:228-231` gates measurement on `source.ActiveDefinition != null`.
* For the player, `PlayerStateMachine.cs:136` — `ActiveDefinition => IsAttackState ? _attack : null` —
  and `IsAttackState` (`:116-124`) is true for the **whole** attack state: wind-up, active and recovery.
* The simulation, by contrast, resolves damage only inside the authored window
  (`HitDetection.cs:145-152`: `local < start || local >= end → continue`).
* For a **boss**, `BossEncounter.cs:496` gates `ActiveDefinition` on `_machine.StepActive`, i.e. the
  active window only. The player path is the only one without that gate.

So the probe starts looking the instant the attack state is entered, and the kits fight at 0.9–1.4 m
against a 0.5 m hurtbox capsule, so a socket is already overlapping. `Δ = outcome − first-contact`
therefore measures *the attack's own wind-up length*, not render lag. That is why `Δ` equals
`out-rel` exactly (13 = 13, 14 = 14, 35 = 35, 50 = 50) on every vis-rel-0 row in the table below.

The clearest single frame: `vigil.light1` starting at tick 83. Contact detected at ticks 83, 84, 85
(the blade grazing during the raise), **no contact at all for ticks 86–95**, then contact resumes at
tick 96 — which is the tick the active window opens *and* the tick the damage resolves. Delta 0.
A viewer would call tick 96 the hit. The game agrees. The analyzer reported 13.

**This is not a "cannot determine".** The claim rests on the recorded per-frame contact stream, on the
authored windows in `attacks.json`, and on the sim's own `activeWindowTick == 0` marker, all cross-checked.

### What it means for the two questions that motivated the audit

* **Weightlessness is not caused by late hit registration.** On the evidence available the outcome
  lands on the tick the weapon arrives. Look elsewhere (hit-stop, impulse, camera, audio attack,
  the Wave F `ImpactProfile` work) for the weightless feel.
* **§16.10's `visible-contact accuracy ≥ 9.0` is currently unmeasurable for Morrowfang** — see §6.3.
  This is the larger finding. The gate names Morrowfang; the instrument only watches the player's weapon.

### A real defect the audit did find (secondary, separate)

The wind-up grazes are not phantom. In `2026-09-06_cae099a` (the run that carries B8's drawn-check)
`vigil.light1` records contact at attack-relative ticks 0–1 with `rendererDrawn: true` on the effigy's
`head` hurtbox (r 0.30, y 1.60–2.35). The matching visual primitive, `Crown_Brass`
(`PracticeEffigyGenerator.cs:144`, sphere scale 0.6 → radius **0.30**, y 1.65–2.25), has the *same*
radius as the hurtbox. The `Body_Iron` capsule (`:141`, scale (1.0, 0.60, 1.0) → radius **0.50**) also
matches the body hurtbox radius exactly. So these grazes are not explained away as a generous hurtbox
in the lateral axis: **the drawn weapon briefly intersects the target's visible silhouette during the
wind-up.** ~2–3 ticks (33–50 ms), at the close kit spacing. That is a clipping/spacing problem worth
its own ticket. It is not a hit-timing problem and must not be scored as one.

---

## 2. Per-hit evidence table

Capture set `2026-09-06_a0f45d1` (the exact set GOALS.md cites), all three kits, every hit.
Ticks at 60 Hz. `aStart` = attack start tick, derived from the sim's own first `activeWindowTick == 0`
sample minus the authored active-start. All `rel` columns are attack-relative.

* `wUp` = authored `windUpEnd` × 60. `active` = authored first window × 60.
* `Tvis(rec)` = the engine's `renderContactTick` as written; `rel` its attack-relative tick.
* `Δ shipped` = `renderToOutcomeTicks`, what the analyzer scores today.
* `Tvis(win)` = first recorded contact at/after the active window opens; `Δ win` the corrected delta.

| kit | attack | aStart | wUp | active | Tvis(rec) | rel | Tout | outRel | Δ shipped | Tvis(win) | rel | **Δ win** |
|---|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|
| vigil | vigil.light1 | 83 | 9.6 | [12.6,19.2) | 83 | **0** | 96 | 13 | 13 | 96 | 13 | **0** |
| vigil | vigil.light1 | 172 | 9.6 | [12.6,19.2) | 172 | **0** | 185 | 13 | 13 | 185 | 13 | **0** |
| vigil | vigil.light2 | 195 | 10.8 | [14.4,21.6) | 195 | **0** | 209 | 14 | 14 | 210 | 15 | **−1** |
| vigil | vigil.light1 | 284 | 9.6 | [12.6,19.2) | 284 | **0** | 297 | 13 | 13 | 297 | 13 | **0** |
| vigil | vigil.light2 | 307 | 10.8 | [14.4,21.6) | 307 | **0** | 321 | 14 | 14 | 322 | 15 | **−1** |
| vigil | vigil.light3 | 334 | 14.4 | [18.6,27.0) | 336 | **2** | 356 | 22 | 20 | 356 | 22 | **0** |
| vigil | vigil.heavy | 423 | 28.8 | [31.8,40.2) | 423 | **0** | 458 | 35 | 35 | 458 | 35 | **0** |
| vigil | vigil.charged | 629 | 9.6 | [9.6,18.0) | *null* | — | 642 | 13 | — | 642 | 13 | **0** |
| vigil | vigil.light1 | 768 | 9.6 | [12.6,19.2) | 768 | **0** | 781 | 13 | 13 | 781 | 13 | **0** |
| vigil | vigil.light2 | 797 | 10.8 | [14.4,21.6) | 797 | **0** | 811 | 14 | 14 | 812 | 15 | **−1** |
| vigil | vigil.heavy | 826 | 28.8 | [31.8,40.2) | 828 | **2** | 861 | 35 | 33 | 861 | 35 | **0** |
| maul | maul.light1 | 168 | 14.4 | [18.6,27.0) | 168 | **0** | 187 | 19 | 19 | 187 | 19 | **0** |
| maul | maul.light1 | 280 | 14.4 | [18.6,27.0) | 280 | **0** | 299 | 19 | 19 | 299 | 19 | **0** |
| maul | maul.light3 | 342 | 21.6 | [27.0,36.0) | 373 | 31 | 374 | 32 | 1 | 373 | 31 | **1** |
| maul | maul.heavy | 419 | 40.8 | [43.8,54.6) | 467 | 48 | 469 | 50 | 2 | 467 | 48 | **2** |
| maul | maul.heavy | 538 | 40.8 | [43.8,54.6) | 538 | **0** | 588 | 50 | 50 | 586 | 48 | **2** |
| maul | maul.light1 | 764 | 14.4 | [18.6,27.0) | 764 | **0** | 783 | 19 | 19 | 783 | 19 | **0** |
| maul | maul.heavy | 827 | 40.8 | [43.8,54.6) | 875 | 48 | 877 | 50 | 2 | 875 | 48 | **2** |
| glaive | glaive.light1 | 179 | 8.4 | [12.0,18.0) | 179 | **0** | 196 | 17 | 17 | 196 | 17 | **0** |
| glaive | glaive.light2 | 202 | 10.2 | [13.8,21.6) | *null* | — | 217 | 15 | — | 218 | 16 | **−1** |
| glaive | glaive.light1 | 291 | 8.4 | [12.0,18.0) | 291 | **0** | 303 | 12 | 12 | 303 | 12 | **0** |
| glaive | glaive.light2 | 314 | 10.2 | [13.8,21.6) | 314 | **0** | 328 | 14 | 14 | 328 | 14 | **0** |
| glaive | glaive.light3 | 341 | 13.2 | [17.4,28.2) | *null* | — | 363 | 22 | — | 363 | 22 | **0** |
| glaive | glaive.heavy | 430 | 26.4 | [30.6,43.2) | 430 | **0** | 467 | 37 | 37 | 467 | 37 | **0** |
| glaive | glaive.charged | 633 | 8.4 | [8.4,18.0) | *null* | — | 641 | 8 | — | 642 | 9 | **−1** |
| glaive | glaive.light1 | 775 | 8.4 | [12.0,18.0) | 775 | **0** | 787 | 12 | 12 | 787 | 12 | **0** |
| glaive | glaive.light1 | 807 | 8.4 | [12.0,18.0) | *null* | — | 819 | 12 | — | 819 | 12 | **0** |
| glaive | glaive.heavy | 833 | 26.4 | [30.6,43.2) | *null* | — | 870 | 37 | — | 870 | 37 | **0** |

**Read the `rel` column.** Sixteen of the twenty-one hits with a recorded `renderContactTick` put it at
attack-relative tick **0**; two more at tick **2**. `windUpEnd` for these attacks is 8.4–40.8 ticks and
the first active window opens at 8.4–43.8. Not one of those eighteen contacts is inside the window.
That is answer (A), shown rather than argued.

### Flag totals, shipped rule vs in-window rule

| set | kit | hits | shipped: LATE / EARLY / BAND = total | in-window: LATE / EARLY / BAND / no-contact = total |
|---|---|---:|---|---|
| a0f45d1 | vigil | 11 | 10 / 0 / 0 = **10** | 0 / 0 / 4 / 0 = **4** |
| a0f45d1 | maul | 7 | 6 / 0 / 6 = **12** | 3 / 0 / 4 / 0 = **7** |
| a0f45d1 | glaive | 10 | 5 / 0 / 1 = **6** | 0 / 0 / 0 / 0 = **0** |
| cae099a | vigil | 12 | 9 / 0 / 3 = **12** | 0 / 0 / 2 / 0 = **2** |
| cae099a | maul | 11 | 6 / 1 / 4 = **11** | 1 / 1 / 7 / 1 = **10** |
| cae099a | glaive | 12 | 2 / 0 / 2 = **4** | 0 / 0 / 0 / 0 = **0** |

The shipped totals for `a0f45d1` (10 / 12 / 6) reproduce GOALS.md line 117 exactly — re-run today with
the current analyzer, see §5.

### 2.1 Why the maul produces six `BAND_MISMATCH` — mechanically

`BAND_MISMATCH` (`contact_analyzer.py:258-275`) fires when the contact that certifies a hit is not on
the same weapon **band** *or* the same hurtbox **zone** the resolver charged. It is evaluated against
whichever contact was chosen as `T_vis`. Two distinct causes stack on the maul:

1. **Three of six are the wind-up artefact again.** `maul.light1` ×3 record their `T_vis` at
   attack-relative tick 0 with `zone = head` (the maul head is up near the crown during the raise),
   while the resolver charges `body`. Zone mismatch → flag. Taking the in-window contact instead
   gives `(zone body, band head)` at rel 19 against a `body / head` hit — **exact match, flag gone**.
2. **Three of six are the "deepest overlap wins" artefact.** `RenderSocketProbe.cs:236-272` keeps the
   single **deepest** (link × hurtbox) pair per frame (`if (!overlap || dist >= best) continue`) and
   writes exactly one `visibleContact` object per frame (`AnalysisWriter.cs:360`). The maul's swing arc
   drags the long **haft** across the wide `body` capsule (r 0.50) two ticks before the compact **head**
   reaches the `head` capsule (r 0.30). The haft's penetration is deeper, so the haft wins the frame.
   `maul.light3` and `maul.heavy` ×3 therefore certify on `body / haft` at rel 31 / 48 while damage is
   `head / head` at rel 32 / 50. That is also the entire source of the residual Δ = 2.

This is the same mistake the simulation already corrected once, in the opposite file:
`HitDetection.cs:174` — *"the link that can actually hurt: highest band scale … never the pass-through
haft (critic cycle 1, E10 / C3 defect 1)"*, using `BandScale` (`:239-246`). The probe never learned it.

The vigil's four in-window `BAND_MISMATCH` come from the same single-contact-per-frame lossiness in the
other direction: at rel 13–16 the blade tip is deepest inside the small `head` capsule while the
resolver charges `body`; the body-matched contact only surfaces at rel 17.

### 2.2 A separate recorded-evidence bug: `renderContactTick: null` on the perfect hits

Six of the twenty-eight hits carry `renderContactTick: null`. In **every one**, the first recorded
contact for that instance is at *exactly the outcome tick*. Cause: inside `AnalysisWriter.AppendFrame`,
`hitEvents` is written at line **321**, the `visibleContact` block that pins `_renderContactTick`
at lines **387-389**. Same frame, hit first. So a hit that lands on the tick its render contact first
appears records no contact at all (`:585`).

The consequence is perverse: **the hits the engine records as having no visible contact are precisely
the honest delta-0 hits.** The analyzer currently rescues them with its instance-matched `min()`
fallback (`contact_analyzer.py:449-457`), so they score "ok" for the wrong reason. Under any stricter
rule that removes the fallback, they would flip to `NO_RENDER_CONTACT` — a false negative on the best
hits in the run. Fix the write order before tightening the rule.

---

## 3. Are the numbers current or stale?

**The structural finding is current. The specific tick values are three waves stale, and the set
predates the current kit spacing.** Confidence stated per item.

| Thing | Status | Confidence |
|---|---|---|
| The probe is ungated against the active window | **Current.** `git log a0f45d1..HEAD` shows `RenderSocketProbe.cs` and `contact_analyzer.py` were touched only by `13b5aab`, which is the analyzer-correction commit itself. Neither has changed since. `PlayerStateMachine.ActiveDefinition` is unchanged. | **High** — read from HEAD, not from the capture. |
| The authored windows the sim resolves on | **Unchanged.** Diffing `attacks.json` a0f45d1→HEAD for `windUpEnd`, `active`, `recoveryEnd`, `arc`, `motion`, `trackingEnd`, `maxSweepStep` across all 34 rows returns **no change** to any player attack. The only edits are the new `entryBlend` field on 34 rows and `player.dodge.motion.forward` 3.35 → 2.58. | **High** |
| The recorded Δ values in §2 | **Stale by four waves (D, E, F, G).** `0cca248` (Wave F) changed `sk_unfinished.fbx` and re-timed swing acceleration, and rebuilt `CombatLab.unity` / `CaptureStage.unity`. The *window* is unchanged but *where the weapon is inside it* has moved. Expect the in-window contact tick to shift by 1–2 ticks either way. | **Medium** |
| Kit spacing | **Changed after the capture.** `cae099a` (B9) replaced the flat 0.98 m with per-weapon, per-cluster standoffs of 0.91–1.43 m (`TimelineInputSource.cs:734-771`). Wave G moved only the dodge-attack launch distances. | **High** |
| Does the newer spacing change the verdict? | **No.** I re-ran the whole analysis on `2026-09-06_cae099a` (35 hits, the newest CombatLab set that exists). Same pattern: shipped rule 17 CONTACT_LATE, in-window rule **2**. The wind-up graze shortens (2 ticks instead of 3) but does not disappear. | **High** |
| `entryBlend` as a possible cause of a real visual lag | **Ruled out for the window.** `AttackValidator.cs:101` (V-12) refuses any `entryBlend` that overlaps the first active window, so the cross-fade is always finished before damage can land. It does reinforce that the wind-up pose the probe measures is a blend, not the authored swing. | **High** |

**Bottom line on staleness:** GOALS.md's specific numbers (vigil 10 / maul 12 / glaive 6) are
reproducible today and are *not* stale in the sense of being unreproducible — but they were measured
on a build four waves old, and no CombatLab capture exists after Wave F's re-timing. The *interpretation*
in that row — that the engine "had recorded the honest answer all along in `renderContactTick`" — is
wrong, and that conclusion does not depend on the age of the data.

---

## 4. What the gate SHOULD measure

The row's stated intent is right and must survive: *"the gate can now return a negative, which is the
only thing that makes a future PASS worth anything."* The corrected definition below is **strictly
harder to pass than the pre-13b5aab rule** and has four distinct ways to fail.

### Proposed definition of `T_vis`

> `T_vis` is the earliest rendered frame `t` such that **all** of the following hold:
>
> 1. `t` lies within `[activeStart − CONTACT_TOLERANCE_TICKS, activeEnd + CONTACT_TOLERANCE_TICKS]`
>    of the active window the resolver credited, in attack-relative ticks;
> 2. the overlapping link is the attack's **damaging band** — the link with the highest `BandScale`
>    the attack presents, the same link `HitDetection.OpenWindow` already picks for its overlay
>    (`HitDetection.cs:171-178, 239-246`) — never a zero-scale pass-through band;
> 3. the overlapped hurtbox is the **zone the resolver charged**;
> 4. the weapon was **provably drawn** on that frame (B8's `rendererDrawn`, unchanged).
>
> `Δ = T_hit − T_vis`, tolerance ±1 tick, unchanged.

### It can still return a negative — four ways

| Flag | Fires when | A real bug it would catch |
|---|---|---|
| `NO_RENDER_CONTACT_IN_WINDOW` | no frame in the window satisfies (2)+(3) | the damage band never visually reaches the charged hurtbox. **This is the glaive's known live data defect** — B9 records that the glaive's baked clip holds the weapon near-vertical so the Blade band is unreachable at *any* separation and every glaive hit lands on Shaft. Under the proposed rule that becomes a hard fail instead of the quiet "0 flags" it scores today. |
| `CONTACT_LATE` | `Δ > 1` | the weapon visually arrives and damage resolves later — the original worry. |
| `CONTACT_EARLY` | `Δ < −1` | damage resolves before the weapon visually arrives — the fairness bug, and the one the old *nearest-match* rule could never see. |
| `BAND_MISMATCH` | best in-window contact is on a different band or zone than the damage | scored against in-window contacts only, so it stops double-counting wind-up grazes. |
| `WEAPON_NOT_DRAWN` + PASS refusal | B8, unchanged | unchanged. |

Sanity check that it is not a rubber stamp: applied to `a0f45d1` it still fails maul
(3 × Δ=2, 4 × BAND_MISMATCH) and to `cae099a` it still fails maul (10 findings) and vigil (2).
Only glaive would pass — and only because the glaive's own blade-unreachable defect is invisible to
criterion (2) until the probe records per-band contacts. Which is the next point.

### Two capture-side prerequisites (propose, do not implement)

Criteria (2) and (3) are **not computable from the data as recorded**, because the probe keeps only the
deepest (link × hurtbox) pair per frame. Before the rule can be adopted:

* **P1 — record every overlap, not the deepest one.** `RenderSocketProbe` should emit the full set of
  overlapping `(link, band, hurtbox, zone, depth)` tuples per frame, or at minimum the highest-`BandScale`
  overlap alongside the deepest. `AnalysisWriter` writes `visibleContact` as a single object
  (`:360`); it needs to become an array. Without this, (2)+(3) can only be approximated and the vigil
  scores four spurious `BAND_MISMATCH`.
* **P2 — fix the same-frame write order.** Move the `_renderContactTick` pin ahead of the `hitEvents`
  block, or resolve it at close the way `NO_RENDER_CONTACT` already is (`AnalysisWriter.cs:490-506`,
  which is exactly what commit `a0f45d1` did for that flag). Until then the delta-0 hits record `null`
  (§2.2) and the rule's strictness lands on the wrong rows.

### A third flag worth adding, non-fatal

`PREWINDOW_INTERPENETRATION` — the drawn weapon overlapped a hurtbox before the active window opened.
Count it, report it, do not fail the contact gate on it. It is a real readability/spacing signal
(§1, "a real defect") and it is what the current rule is accidentally measuring. Making it explicit is
how the wind-up graze stops masquerading as a late hit.

### Do not adopt the obvious shortcut

"Clamp `T_vis` to the active window" is not enough on its own: it fixes the vigil and the glaive and
leaves the maul's haft-before-head artefact scoring Δ=2 and four `BAND_MISMATCH`, i.e. it would still
fail a kit that is behaving correctly. Criterion (2) is the load-bearing one.

---

## 5. Needs a fresh capture

**Yes — and the old capture set survives, so re-capture is for currency, not recovery.**

`2026-09-06_a0f45d1` **exists and is fully re-analysable.** All three kits are present at
`Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_a0f45d1_qacapture\` with
`.analysis.json` (476–513 KB each), `.record.json`, `.summary.json`, five camera mp4s, review encodes
and strips. Record mirrors are also in-repo under `Captures/CombatLab/`. I re-ran the current analyzer
against all three today and reproduced GOALS.md's numbers exactly (§2 table, and `Logs/analyze/rule_*.md`
matches). **Nothing is lost; re-capture is not on root for recovery reasons.**

What *is* missing: **no CombatLab capture exists after Wave D**. The newest is `cae099a` (2026-09-06).
Waves D–G re-timed the swings, rebuilt both lab scenes and moved the camera. Numbers must be re-taken
before any re-tick.

Run from the repo root, one scenario at a time (each produces its own `.analysis.json` + report):

```powershell
# 1. content + QACapture build must be current for the tree under test
.\Tools\regenerate_unity_content.ps1
.\Tools\build_windows.ps1 -Profile QACapture

# 2. the three kit captures (each ~12 min incl. ffmpeg; writes to Q:, mirrors records into Captures/)
.\Tools\capture_combat_lab.ps1 -Scenario player-vigil-full-kit  -Seed 1 -Purpose contact-evidence
.\Tools\capture_combat_lab.ps1 -Scenario player-maul-full-kit   -Seed 1 -Purpose contact-evidence
.\Tools\capture_combat_lab.ps1 -Scenario player-glaive-full-kit -Seed 1 -Purpose contact-evidence
```

Defaults already correct: `-Cameras gameplay,side,front34,hitbox,root`, `-Category combatlab`,
`-TimeoutSeconds 600`. The script invokes `Tools\analyze\contact_analyzer.py` itself.

Re-analysis of an **existing** set needs no Unity and no editor:

```bash
python Tools/analyze/contact_analyzer.py \
  --analysis "Q:/PFS-Media/artifacts/BELLW/qa-captures/combatlab/2026-09-06_a0f45d1_qacapture/player-vigil-full-kit_t01.analysis.json" \
  --report   "<out>/vigil.md"
```

**Windowed capture caveat, from the tree's own evidence:** the Wave G boss-evidence README records that
a windowed capture of `morrowfang-phase1-all-attacks` stalls on this machine — `ProjectSettings` has
`runInBackground: 0`, so the player throttles whenever its window loses focus (20.7 s of CPU in 13 min
of wall clock, 5 frames). A batchmode/`-nographics` run avoids the stall but draws nothing, so B8's
drawn-check fails every frame and the analyzer correctly refuses to PASS it. **A gate-quality capture
must be windowed and focused for its full duration, or `runInBackground` must be flipped first.**
Root should decide which; that is a `ProjectSettings` change and outside this lane.

**No Unity editor was opened and no capture was run by this lane.**

---

## 6. What I could not establish

1. **Whether the Wave F re-timed clips move the in-window contact tick, and by how much.** No CombatLab
   capture exists after `d545c13`. The authored windows are provably unchanged, but the visual position
   of the weapon inside them is not. The §2 deltas could each shift a tick or two. I flag the direction
   as unknown, not benign.
2. **Whether the wind-up graze is visible on screen.** The geometry says the drawn weapon enters the
   visible silhouette (§1). But `rendererInGameplayFrustum` is `false` on exactly those frames in the
   `cae099a` run, and I could not reconcile that with `rendererDrawn: true` without opening the mp4s or
   the frame dumps, which this lane did not do. Resolve by eye on
   `cap_player-vigil-full-kit_front34_t01_review025.mp4` around the flagged ticks before spending
   anything on it.
3. **Whether the maul's Δ=2 residual is fully explained by the haft.** The correlation is exact
   (every Δ=2 row certifies on `body / haft` two ticks before a `head / head` outcome) but I inferred
   the swing geometry from the recorded band/zone labels, not from the baked hit-shape track. A direct
   read of the maul's baked capsules would confirm or refute it.
4. **Whether any of this is what "weightless" means to the owner.** The audit rules *out* late hit
   registration as a cause. It does not identify the actual cause, and I did not look at hit-stop,
   impulse, camera shake or the Wave F `ImpactProfile`.
5. **Whether the proposed rule passes a clean current build.** Untested by construction — it needs both
   capture-side prerequisites (P1, P2) and a fresh capture. I would not assume it passes.
6. **The `charged` and `art` rows are thin.** `vigil.charged`, `glaive.charged`, `maul.charged` and
   `maul.art.land` each appear once or twice across the two sets, several of them via the `null`
   `renderContactTick` path. Their deltas are consistent with the rest but I would not defend them
   individually.
7. **Nothing was established about Morrowfang's own contact accuracy** — see below. This is the gap
   that matters most for §16.10 and I could not close it.

### 6.3 The gap that blocks §16.10

`Docs/MASTER_PROMPT.txt:2898-2906` gates Boss Two on Morrowfang scoring `visible-contact accuracy ≥ 9.0`.
**There is no instrument that measures it.** `RenderSocketProbe.Bind` (`:129`) takes a
`PlayerController` and reads sockets under the *player's* visual root; its subject cannot be a boss.
The newest Morrowfang contact evidence
(`Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-21_bb49f1f-wt_attackid-evidence\`)
shows the consequence plainly: 10 boss hits, **0 with visible-contact data**, all 10 flagged
`NO_RENDER_CONTACT`, `renderContactTick` null on every row. That run's own README names it
*"the boss-subject gap the contact-gate work owns"*.

Without a boss-side probe, the only fallback is `simContact` (`AnalysisWriter.cs:400`), which reports
the simulation's own answer as evidence for the simulation — circular, and the analyzer already refuses
to PASS on it. **Fixing the player-side rule, on its own, does not unblock §16.10.** That is the item
root should schedule next, ahead of re-capturing the kits.

---

## 7. Sources

Code (all at HEAD `bb49f1f`): `Assets/Bellwrought/Scripts/Capture/RenderSocketProbe.cs:129, 228-231,
236-272`; `Assets/Bellwrought/Scripts/Capture/AnalysisWriter.cs:321, 360, 387-389, 400, 490-506,
575-576, 585`; `Assets/Bellwrought/Scripts/Player/PlayerStateMachine.cs:116-124, 136`;
`Assets/Bellwrought/Scripts/Bosses/BossEncounter.cs:496`;
`Assets/Bellwrought/Scripts/Combat/HitDetection.cs:145-152, 171-178, 239-246`;
`Assets/Bellwrought/Scripts/Combat/AttackValidator.cs:101`;
`Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs:734-771`;
`Assets/Bellwrought/Scripts/Bosses/Editor/PracticeEffigyGenerator.cs:141, 144`;
`Tools/analyze/contact_analyzer.py:47, 258-275, 449-470`; `Tools/capture_combat_lab.ps1:8-19`.

Data: `Assets/Bellwrought/Data/Weapons/attacks.json` (and `git show a0f45d1:` of same);
`Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_a0f45d1_qacapture\*.analysis.json`;
`...\2026-09-06_cae099a_qacapture\*.analysis.json`;
`Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-21_bb49f1f-wt_attackid-evidence\`;
`Logs/analyze/rule_{vigil,maul,glaive}.md`.

Docs: `Docs/GOALS.md:110-121`; `Docs/MASTER_PROMPT.txt:2898-2906`; `Docs/WaveB/B9_kit_spacing_report.md`;
`Docs/WaveB/B8_contact_visibility_report.md`; `Docs/SHARED_CONTRACTS.md:84` (`contactSocketIds`),
`:129` (resolver order), `:219` (QA command line), `:234` (`contactPass` / `CONTACT_LATE` schema).
