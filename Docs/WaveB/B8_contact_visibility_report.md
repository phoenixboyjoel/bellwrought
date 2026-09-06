# B8 — contact-evidence: the gate can now fail on an invisible weapon

## The gap being closed

`Scripts/Capture/RenderSocketProbe.cs` measured **socket transform positions only**. Grepping the file for
`Renderer`, `isVisible`, `enabled`, `activeInHierarchy`, `shadowCastingMode` and `lossyScale` returned nothing —
confirmed before editing. Transforms stay correct while the mesh is not drawn, so the probe reported
`contactMethod: renderSocket`, `contactMeasured: true`, `contactPass: true`, `0` flags for three captures in which
the weapon is provably absent from the rendered frame at the moment of contact
(`Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-06_a0f45d1_qacapture`, hitbox camera, frames 462 → 472).

The instrument is the target of this task, not the cause. Root is fixing the cause in `PlayerPrefabGenerator`
(`updateWhenOffscreen = true` on the skinned weapon rigs). After that fix the gate must still be able to catch a
recurrence — which is what this work adds. `Scripts/Player/**` was not touched.

## Baseline read from the three existing analysis files (before any change)

| run | contactMethod | renderSocketFrames | renderContactFrames | socketCount | hits | flags | contactPass |
|---|---|---|---|---|---|---|---|
| player-vigil-full-kit | renderSocket | 1779 | 323 | 4 | 11 | none | true |
| player-maul-full-kit | renderSocket | 1775 | 191 | 4 | 7 | none | true |
| player-glaive-full-kit | renderSocket | 1786 | 110 | 4 | 10 | none | true |

None of the three carries any renderer/visibility field anywhere in its 1775–1786 frames — the fact was never recorded.

## 1. `RenderSocketProbe` — what "drawn" now means, exactly

Every measured frame, before any early return, `MeasureVisibility()` runs. It resolves the equipped weapon rig
(`Weapon_R` under the player's rendered visual root → its first **active** direct child → that subtree's `Renderer`s,
resolved only on bind / equip / a destroyed renderer, so the per-frame cost is one child walk and one null scan, no
allocation) and asks of each renderer, in this order:

1. `Renderer.enabled`
2. `renderer.gameObject.activeInHierarchy`
3. `renderer.shadowCastingMode != ShadowsOnly` (a shadow-only renderer is in no beauty pass)
4. non-degenerate `transform.lossyScale` — any axis below `DegenerateScale = 1e-4` counts as collapsed
5. `Renderer.isVisible`

A renderer passing 1–4 counts toward `RenderersEnabled`; also passing 5 counts toward `RenderersDrawn`.
**`RendererDrawn = RenderersDrawn > 0`** — that is the fact the flag keys off.

### What was used for `isVisible`, and why the camera fact is kept separate

`Renderer.isVisible` is **true for any camera** — the four review cameras (`side`, `front34`, `hitbox`, `root`) and,
in the editor, the Scene view all count. It is therefore a weak *"somebody drew it"*, not *"the gameplay view drew it"*.
I used it exactly that way, and deliberately:

- **`RendererDrawn` (the flagged fact) is camera-agnostic.** The defect on the evidence is the renderer being culled
  from *every* camera — the weapon is gone on the hitbox view too. Keying the flag off a camera-agnostic fact means a
  run can never be failed merely because the gameplay camera happened to look away from a weapon that was genuinely
  drawn.
- **The per-camera fact is recorded, not flagged.** `RendererInGameplayFrustum` is
  `GeometryUtility.TestPlanesAABB(CalculateFrustumPlanes(gameplayCamera), renderer.bounds)` — a real per-camera test,
  evaluated on the current frame, using the same (possibly stale, for a skinned rig) cull bounds Unity's own culling
  uses. `ScenarioRunner` binds `CaptureCameraSet.Gameplay` to the probe; the camera's name is written into
  `header.rendererVisibilityCamera` so a report never has to guess which camera it means. With no camera bound the
  fact is simply `false` and nothing else changes.

`Renderer.isVisible` is read in `LateUpdate` (order 900), so it reflects **the previous frame's culling result** — one
frame stale. For the defect at hand (undrawn across a whole active window) that is immaterial, but it is a real
property of the instrument and is listed under Remaining risks.

**Unknown is not "drawn".** If no `Weapon_R` can be located under the visual root, `VisibilityMeasured` stays false,
the writer emits no drawn field at all, and the analyzer refuses to PASS. The probe never answers "yes" to a question
it did not ask.

## 2. `AnalysisWriter` — where the fact lands in `analysis.json`

Names, as promised:

| where | key | meaning |
|---|---|---|
| per frame, in the render-socket block | `visibleContact.rendererDrawn` | bool; **absent** when unmeasured |
| " | `visibleContact.rendererCount` / `renderersEnabled` / `renderersDrawn` | the counts behind the bool |
| " | `visibleContact.rendererInGameplayFrustum` | the per-camera fact |
| **per hit** | `hitEvents[].renderContactDrawn` | **bool or `null`** — was the weapon drawn on the frame that recorded *this hit's* render contact |
| header | `rendererVisibilityFrames`, `rendererUndrawnFrames`, `rendererVisibilityCamera` | run-level |
| summary | `rendererVisibilityMeasured`, `rendererVisibilityFrames`, `rendererUndrawnFrames` | run-level |
| summary.flags | `WEAPON_NOT_DRAWN` | count |

`renderContactDrawn` is pinned at the moment the writer first records a render contact for that attack instance — the
same instant it pins `renderContactTick` — so it describes the frame that actually made the contact claim.

Two further changes in the writer, both strengthening:

- `FlagHitsWithUndrawnWeapon()` raises `WEAPON_NOT_DRAWN` per hit at close, mirroring `NO_RENDER_CONTACT`.
- **`ApplyCloseFlags()` now folds the close-time flags back into `TotalFlags` / `ContactPass`.** Before this,
  `FlagHitsWithoutRenderContact()` ran inside `ToJson()` *after* `Finalize()` had already computed `ContactPass`, so a
  run could carry `NO_RENDER_CONTACT > 0` in `summary.flags` and still report `contactPass: true` and exit 0. The
  analyzer caught that; the player's own exit code did not. It also makes repeated `ToJson()` calls idempotent (they
  previously double-counted). No existing check was relaxed to achieve this.

## 3. `Tools/analyze/contact_analyzer.py`

Read in full before editing; Break-intake capping, the tripped-Break allowance, zero-damage contacts and catalog
expected damage are untouched and are now regression-pinned by tests (below).

- New `WEAPON_NOT_DRAWN` in `KNOWN_FLAGS` (the C# and Python vocabularies were cross-checked as identical, in order).
- Per hit, drawn-ness is tri-state: the hit row's `renderContactDrawn` first, the per-frame `rendererDrawn` map at the
  analyzer's own chosen `T_vis` as fallback, otherwise `None`.
- `drawn is False` → `WEAPON_NOT_DRAWN` + the hit's verdict.
- **Three refusals**, all in the same mechanism that already refuses `simContact` (`refusals` forces
  `contactPass: False` regardless of flag count):
  1. any hit not drawn on its contact frame;
  2. a `renderSocket` run in which `rendererDrawn` appears nowhere at all;
  3. individual hits with no drawn evidence in a run that otherwise records it.
- `validate()` rejects a non-boolean `rendererDrawn`; its absence is a refusal, never a schema error.
- Report gains a drawn line and a `drawn` column; stdout gains `drawn=/notDrawn=/unknown=`. The capture wrapper
  (`Tools/_capture_common.ps1`) only reads the exit code and embeds the summary JSON wholesale, so both are safe.

## 4. Proving it fails on the real evidence — which branch, and why

**I implemented "unknown = not proven drawn", because the recorded data predates the field.** This was not a choice
between two designs; it is what the evidence forces. The three files carry no `rendererDrawn` anywhere in 1775–1786
frames, so there is nothing to flag. Synthesising a `WEAPON_NOT_DRAWN` count for them would mean the analyzer
inventing a measurement that was never taken — the same class of error as the original defect, pointed the other way.
So: **no flag is fabricated, and PASS is refused.**

```
uv run --python 3.13 python Tools\analyze\contact_analyzer.py --analysis <each of the three> ...
```

| run | before | after |
|---|---|---|
| player-vigil-full-kit | exit 0, 0 flags, PASS | **exit 10**, 0 flags, 11 hits unknown, 1 refusal, FAIL |
| player-maul-full-kit | exit 0, 0 flags, PASS | **exit 10**, 0 flags, 7 hits unknown, 1 refusal, FAIL |
| player-glaive-full-kit | exit 0, 0 flags, PASS | **exit 10**, 0 flags, 10 hits unknown, 1 refusal, FAIL |

> REFUSED no frame records whether the weapon was being drawn (visibleContact.rendererDrawn is absent throughout):
> this run predates the drawn-check, and unknown is treated as NOT PROVEN DRAWN, not as drawn

Each summary shows `totalFlags: 0`, `damageChecked: true`, `flagSourceMismatches: 0` and **exactly one refusal** — the
new one. That is the proof the old analyzer returned exit 0 on these files: remove that single refusal and
`contactPass` is `true` again.

The *positive* path was proven separately on the real document shape, by deriving three variants of the real vigil
capture in the scratchpad (never written into the repo or onto Q:) and stamping the fields the patched writer emits:

| variant | result |
|---|---|
| every frame `rendererDrawn: true` | **exit 0**, PASS, 0 flags — the existing checks still pass a good run |
| every frame `rendererDrawn: false` | **exit 10**, `WEAPON_NOT_DRAWN = 11`, refusal, FAIL |
| drawn-check present but absent on the contact frames | **exit 10**, refusal "not proven drawn", FAIL |

## 5. Tests

**PlayMode** (`Assets/Bellwrought/Tests/PlayMode/Capture/ContactEvidenceTests.cs`, `Category("F1")`) — compile-verified
only; I cannot run Unity:

| test | proves |
|---|---|
| `RenderSocketProbe_ARendererThatCannotDrawReportsNotDrawn` | disabled `Renderer`, inactive GameObject, zero `lossyScale`, `ShadowsOnly` each give `RendererDrawn == false` with the rig still located; and `RenderersDrawn <= RenderersEnabled` |
| `RenderSocketProbe_WithNoWeaponRigDrawnNessIsUnknownNotTrue` | no `Weapon_R` → `VisibilityMeasured == false`, carried through `ToRenderContact()` |
| `RenderSocketProbe_GameplayFrustumFactFollowsTheBoundCamera` | the per-camera fact flips when the bound camera turns away; the camera is named |
| `AnalysisWriter_AContactOnAnUndrawnFrameFlagsWeaponNotDrawnAndFailsTheRun` | `rendererDrawn:false` + `renderContactDrawn:false` in the JSON, `WEAPON_NOT_DRAWN == 1`, `contactPass == false` |
| `AnalysisWriter_ADrawnContactRecordsTheFactAndRaisesNoFlag` | the opposite answer raises nothing |
| `AnalysisWriter_UnmeasuredVisibilityWritesNothingRatherThanADefault` | no `rendererDrawn` key at all when unmeasured |

The positive `isVisible == true` case is deliberately **not** asserted: `Renderer.isVisible` needs a real culling pass,
which a PlayMode test cannot guarantee, and a flaky gate test is worse than none. The deterministic halves (the four
draw-capability gates, the counts invariant, and the frustum maths) are asserted instead.

**Analyzer** (`Tools/analyze/test_contact_analyzer.py`, new, stdlib only) — the analyzer is Python, so its "must refuse
a not-drawn run" test lives where it can actually be executed, and it was: **17/17 pass**. Seven cover B8 (drawn passes,
not-drawn flags + refuses, unrecorded refuses, per-hit unknown refuses, the hit row beating the frame map, schema, and
that a valid document still validates). Ten pin the pre-existing behaviour against regression: the `simContact`
refusal, the missing-catalog refusal, `CONTACT_LATE`, `DOUBLE_HIT`, `ZERO_DAMAGE_CONTACT`, `EXPECTED_DAMAGE`,
Break-intake capping, the tripped-Break allowance, guarded/perfect rows staying out of scope, and every known flag
being reported.

---

Result: COMPLETE
Work completed:
  The contact gate can now fail on a weapon that is not being drawn. RenderSocketProbe measures, on every rendered
  frame, whether the equipped weapon's Renderers can draw (enabled / activeInHierarchy / non-degenerate lossyScale /
  not ShadowsOnly) and whether Unity's culling kept them (isVisible), plus a separate gameplay-camera frustum fact;
  AnalysisWriter records all of it per frame (visibleContact.rendererDrawn) and per hit
  (hitEvents[].renderContactDrawn), raises WEAPON_NOT_DRAWN and now folds close-time flags into contactPass;
  contact_analyzer.py flags WEAPON_NOT_DRAWN and refuses to PASS a not-drawn run, a run that never recorded
  drawn-ness, or a hit with no drawn evidence — the same refusal mechanism that already refuses simContact. The three
  2026-09-06 captures that scored "0 flags, contactPass true" now FAIL (exit 10). Nothing that already flagged or
  refused was relaxed; the pre-existing checks are regression-pinned by 10 new analyzer tests.
Files changed:
  Assets/Bellwrought/Scripts/Capture/RenderSocketProbe.cs                  modified
  Assets/Bellwrought/Scripts/Capture/AnalysisWriter.cs                     modified
  Assets/Bellwrought/Scripts/Capture/ScenarioRunner.cs                     modified (binds the gameplay camera + camera name)
  Assets/Bellwrought/Tests/PlayMode/Capture/ContactEvidenceTests.cs        modified (6 new tests)
  Tools/analyze/contact_analyzer.py                                        modified
  Tools/analyze/test_contact_analyzer.py                                   new
  Docs/WaveB/B8_contact_visibility_report.md                               new (this file)
Commands run:
  Tools\compile_offline.ps1 -Assembly Bellwrought.Capture -OutDir C:\PFS\projects\bellwrought\Logs\offline\b8 -WarnAsError
  Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Capture -OutDir C:\PFS\projects\bellwrought\Logs\offline\b8 -WarnAsError
  Tools\compile_offline.ps1 -Assembly Bellwrought.Capture.Editor|Bellwrought.Diagnostics|Bellwrought.Editor -OutDir ...\b8 -WarnAsError
  uv run --python 3.13 python Tools\analyze\test_contact_analyzer.py
  uv run --python 3.13 python Tools\analyze\contact_analyzer.py --analysis <6 files under 2026-09-06_a0f45d1_qacapture> --report ... --json-out ...
Evidence:
  Logs\offline\b8\Bellwrought.Capture_compile.log                          errors 0 warnings 0 (-WarnAsError)
  Logs\offline\b8\Bellwrought.Tests.PlayMode.Capture_compile.log           errors 0 warnings 0 — the new tests compile
  Logs\offline\b8\Bellwrought.Capture.Editor_compile.log                   errors 0 — the grown RenderContact struct breaks no dependent
  Logs\offline\b8\Bellwrought.Diagnostics_compile.log                      errors 0
  Logs\offline\b8\player-{vigil,maul,glaive}-full-kit[_t01].analysis.report.md   FAIL, 1 refusal each, was PASS
  Logs\offline\b8\player-{vigil,maul,glaive}-full-kit[_t01].analysis.summary.json  totalFlags 0, damageChecked true,
                                                                            flagSourceMismatches 0, contactPass false
  analyzer self-test stdout                                                Ran 17 tests ... OK (exit 0)
Remaining risks:
  1. NOT VERIFIED IN UNITY. Nothing here was imported, played or captured — no Unity, per WAVE_B_RULES §2. "Compiles
     offline" is the strongest claim. The six PlayMode tests are compile-verified only; root must run them.
  2. Renderer.isVisible read in LateUpdate is the PREVIOUS frame's culling result. Immaterial for a defect spanning a
     whole active window; a single-frame pop could be attributed to the neighbouring frame.
  3. The rig is located by the `Weapon_R` transform-name contract only. A rig that answers sockets through the
     IRenderedWeaponSockets seam but is not parented under a transform named `Weapon_R` reports UNKNOWN — which
     refuses PASS rather than passing wrongly, but would need a wiring fix, not a gate fix.
  4. `RendererDrawn` says "at least one weapon renderer was drawn somewhere on screen", not "the blade was drawn at
     the contact point". A renderer visible with stale bounds while its skinned geometry is elsewhere would still
     report drawn. `rendererInGameplayFrustum` and `header.rendererUndrawnFrames` are recorded so a reviewer can see
     the shape of the run, but neither is a pixel-level check. A true pixel check would need the frame buffer.
  5. `renderContactDrawn` pins only the FIRST render-contact frame per attack instance. A weapon that flickers back on
     by the frame the analyzer picks as T_vis would show drawn on that hit; `summary.rendererUndrawnFrames` is the
     run-level backstop.
  6. `DegenerateScale = 1e-4` is a judgement (0.1 mm on a metre-scale rig). Not a tunable per run; changing it is a
     DECISIONS.md entry.
  7. `GeometryUtility.CalculateFrustumPlanes` is called on the gameplay camera whether or not it is enabled; if a
     future capture profile leaves that camera's aspect unset, the frustum fact (not the flag) could be wrong.
  8. Every analysis.json written before this change now FAILS the gate. That is the intended semantics, but it means
     no historical capture can be cited as a passing contact gate any more. Re-capture is the only way to a PASS.
  9. §15 ownership: `Scripts/Capture` and `Tests/PlayMode/Capture` are B6's, `Tools/analyze/*.py` is B1's. All five
     were assigned to me by root for this task. Flagged so integration is not surprised.
 10. Cosmetic, in a file I do not own: `Tools/_capture_common.ps1` prints "analyzer reported flags (contact rule
     violated)" for any exit 10. Exit 10 has meant "flags OR refusal" since the simContact refusal landed, and now
     also covers the drawn refusals; the line reads as a miscount when the real cause is a refusal with 0 flags. The
     wrapper's behaviour is correct (it fails the gate either way) — only the wording is stale. B1's call.
Shared-contract change requested:
  1. SHARED_CONTRACTS, contact-analysis schema (A6 §2.3/§2.4) — please add:
     "visibleContact carries `rendererDrawn` (bool) whenever the probe could evaluate whether the equipped weapon was
      being drawn, together with `rendererCount`, `renderersEnabled`, `renderersDrawn` and `rendererInGameplayFrustum`;
      each hitEvent carries `renderContactDrawn` (bool or null) for the frame that recorded its render contact; the
      header and summary carry `rendererVisibilityFrames`, `rendererUndrawnFrames` and `rendererVisibilityCamera`
      (summary: `rendererVisibilityMeasured`). The field is OMITTED, never defaulted, when the fact was not measured.
      `WEAPON_NOT_DRAWN` joins the known flags. Tools/analyze/contact_analyzer.py REFUSES to PASS a run whose hits
      were not drawn on their contact frame, and equally a run in which drawn-ness was never recorded: sockets in the
      right place are not a weapon on screen, and unknown is not proof."
  2. QA_MATRIX — six new PlayMode ids under Capture/F1 for the tests listed in §5, and one Python id for
     `Tools/analyze/test_contact_analyzer.py` (17 tests) if the matrix is to cover the analyzer's own suite.
