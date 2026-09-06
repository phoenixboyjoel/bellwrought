# Fix wave 2 — root integration ledger (critic cycle 1)

Root-owned. One row per fix agent, plus the cross-agent requests root has to land because agents cannot talk to each
other in this session (`SendMessage` is not available in this build). Agent reports: `Docs/WaveB/B*_fixwave2_report.md`.
Defect numbering is `Docs/CRITIC_CYCLES.md` Cycle 1.

## Agent status

| agent | scope | status | landed as |
|---|---|---|---|
| B2 | Combat/Player: zero-band pass-through, animator default state, weapon attach, buffer, stamina, per-weapon impact | **reported, verified, committed** | `4d33f30` |
| B3 | Camera: HUD-safe framing, lock event + reframe, impulse | **reported, verified, committed** | `5a0fade` |
| B4 | Blender: attack entry poses, weapon value read, mantle | **committed**; charged-release follow-up **committed**; Art-cut follow-up running | `81864b9`, `762bba8` |
| B5 | Effigy: break payoff, refill, placement, hurtboxes, materials | **reported, verified, committed** | `7c77b73` |
| B6 | Presentation/Capture: contact probe, HUD/Toll, audio, scenarios, materials | **reported, verified, committed** | `a74aa1c` |

## Root fixes made for the wave

- `4262885` — `compile_offline.ps1` re-roots a relative `-OutDir` at the repo. The agent rules had prescribed
  `-OutDir Logs\offline\<agent>`, which resolved against the session cwd (`C:\Users\phoen\OneDrive\…`, read-only legacy
  storage by studio rule) and killed the compile while writing the `.rsp`. Rules corrected in the same commit.
- `4d33f30` — `GameFlow`'s two Development-only fields are now compiled out outside `BELLWROUGHT_DEV`. They were
  raising CS0414/CS0169, so `-WarnAsError` failed for `Bellwrought.Core` and every assembly referencing it, which is
  why B2's evidence is plain-compile logs reading `warnings 0` rather than a `-WarnAsError` pass. Verified 0/0 with and
  without the define.

## Independently verified by root (not taken from a report)

- **The player boots into the death clip.** `Assets/Bellwrought/Prefabs/Player/TheUnfinished.controller` has
  `m_DefaultState` pointing at the state named `unfinished_death`. This is the cause of critic cycle 1 defect 5 (the
  "~60° idle sway" and the "stand → lunge → crouch" in the first second); it is **not** an animation-content defect —
  B4 measured the idle clips at 1.39° of spine variation in both the `.blend` and the re-imported FBX. B2 has fixed the
  generator; the asset only changes when root regenerates content, so re-check this anchor after the regenerate.
- B2's compile evidence: every `Logs/offline/b2/*_compile.log` reads `errors 0; warnings 0` except the two known ones —
  `Bellwrought.Core` (the GameFlow warnings, now fixed) and `Bellwrought.Presentation.Editor` (B6 mid-edit:
  `HudPrefabGenerator` referencing `PresentationEditorPaths.TmpFont`/`TmpFontFolder`/`UiSpriteFolder`, which B6 had not
  added yet). Neither is B2's.

## Integration hazards found while landing the wave

- **B5's hurtbox array and B2's expected-damage table are hard-coded against each other.** B2 built a 27-row
  (attack x weapon x band) damage table from an offline replica; B5 then re-authored the effigy hurtboxes so the leg
  plinth stops catching low swings (4-9 contacts down to exactly 1 across 30 kit attacks at 5 spacings). B5 reports
  the two agree, but nothing has executed: **the EditMode suite is what settles it**, and if they disagree the fix is
  to re-derive B2's table from B5's shipped array, not to loosen the assertion.
- **Both of B5's generated artefacts on disk are still the cycle-1 versions** (definition asset with the 4 s refill and
  leg-first hurtboxes; prefab with six renderers on the URP package default `Lit.mat`, so gate 28.2 still fails as the
  tree stands). Nothing B5 wrote is real until content regeneration runs.
- **B3 changed serialized fields on `CameraModeProfile`.** The camera rig generator must run before any capture, and
  `hudSafe` should read 1 on the combat modes afterwards.
- ~~B4 left an undefined `ENTERED_TWO_HANDED`~~ — resolved: that was mid-edit, the symbol is defined and both art
  validators exit 0. Root separately confirmed `clips.json` is byte-identical at sha256 `2fb0265f...`, so no clip name
  or tick length moved under B2's attack data.
- **B4 measured everything in EEVEE previews, not URP.** Value *ratios* transfer, absolute values do not; the weapon
  and mantle reads have to be re-judged from the next gameplay capture, not from the preview sheets.
- **Charged releases still pop** (150-170 deg single-frame Hand_R steps). B4 left it because the opener is authored
  against idle while the clip is entered from the charged hold. Root ruled the rule is 'each opener matches the pose
  it is entered from' and sent a bounded follow-up; not yet landed.

## B3's asks on other agents (root to land or confirm)

4. **B3 -> B6:** `AccessibilityService.cameraShakePercent` / `reducedMotion` are never wired into
   `CameraImpulseService`; the setters exist and nothing calls them, so those accessibility settings currently do
   nothing. This matters more now the shake amplitude is 3x larger.
5. **B3 -> B6:** log the camera's actual offset, composition and target row per frame in `AnalysisWriter`, so the
   "0 px of camera motion" finding can be falsified from a capture rather than argued.
6. **B3 -> B6:** draw the hard-lock marker from the new `LockTargetChanged` event.
7. **B3 -> B5/Wave C:** bosses taller than ~2.5 m must use the new 5-argument `RegisterLockTarget` overload so the
   framing solver gets a real silhouette box. Not needed for the effigy.

## Cross-agent requests outstanding (root must land or confirm)

1. **B2 → B6, `WeaponSocketLocator`.** `Resolve()` searches inactive transforms and `Refresh()` only re-resolves on a
   child-count change, so with three weapon rigs parented under `Weapon_R` a mid-scene weapon swap can leave the probe
   reading the previous kit's sockets. Requested: skip transforms whose `gameObject.activeInHierarchy` is false, and
   re-resolve when the *active* child changes. B2 mitigated it by keeping the equipped rig at sibling index 0, so boot
   is correct and only a swap is wrong. **Check B6's final file; fix at root if B6 did not.**
2. **B2 → B6, impact cue gating.** The audio/VFX layer keys off `HitContact`, which is published before the applied
   values are known. `HitLanded` now carries `HitStopRequested = ImpulseRequested = 0` for a contact that applied
   nothing. Either gate the impact cue on that, or add a `HitGlanced` event to Contracts (root decision if B6 did not).
3. **B2 → B6/root, analyzer flags.** `Tools/analyze/contact_analyzer.py` still needs `ZERO_DAMAGE_CONTACT` and the
   expected-damage-vs-catalog check; without them a weaponless build passes the gate again, which is exactly what
   happened in cycle 1. This is in B6's brief — verify it landed.

## Closed by root

- **B2 -> B6 request 3 (analyzer flags): landed and verified by root.** Re-running the new
  `contact_analyzer.py` against the very capture that passed cycle 1 (`player-maul-full-kit_t01`, 8 hits, 0 flags,
  `contactPass true`) now exits **10** with the refusal *"contactMethod is 'simContact', not 'renderSocket'"*. The gate
  that let a weaponless build through is closed.
- **B6's URP reference request: granted.** `SHARED_CONTRACTS` section 9 widened with a rationale addendum and
  `AssemblyReferenceTests` updated in the same commit (`a74aa1c`); every assembly then compiled 0/0 with
  `-WarnAsError`, and Unity imported the tree with 0 compile errors, 0 shader errors, 0 missing scripts and no
  exceptions (`Logs/activate_profile_unity_20260906-025101.log`).
- **B4's risk 6 (`movementCurve` Z vs the motor): closed by root.** No C# reads `movementCurve` at all - it exists
  only as Blender pipeline metadata consumed by `bw_validate.py`. The motor cannot be affected by the wind-up rise.
- **B4's contract request: recorded as D-021** (clip entry poses). The old informal phrasing is what left the defect
  in place, so the general rule is now written down for Wave C.

- **B2 -> B6 request 1 (`WeaponSocketLocator`): the gap was real and root fixed it (`adcfa5e`).** B6 answered the
  request with an `IRenderedWeaponSockets` seam carrying a revision counter, but **nothing implements that
  interface** - B2's `WeaponVisualBinder` does not - so the locator always ran the transform-name fallback, where
  the name search accepted inactive transforms (all three rigs stay parented under `Weapon_R`; only the equipped one
  is active) and `Refresh` only re-resolved on a child-count change, which a swap never produces. The probe would
  have kept measuring the previous weapon after any switch. Now it takes the active rig and re-resolves when the
  active child changes.
- **B2 -> B6 request 2 (impact cue on a contact that applied nothing): satisfied; no change made.** Root read both
  binders before touching them. The design is a deliberate two-layer split: the *surface* layer (what was struck)
  plays on `HitContact` and the *weapon-weight* body layer plays on `HitLanded` only when health or Break was
  actually applied (`CombatAudioBinder` line 175). The VFX binder's `ContactLight` spark is the visual analogue of
  the surface layer, so leaving it ungated is consistent rather than a miss. The case the critics actually filed -
  the maul's haft taps sounding and sparking like real hits - is closed at the source: a zero-scale band now breaks
  out of `HitDetection` with no request and no registration (`HitDetection.cs:341`), so no `HitContact` is published
  for it at all.

## Still open after the wave (carried, not fixed)

- B3 -> B6 items 4-7 above (accessibility shake wiring, per-frame camera telemetry in `AnalysisWriter`, the lock
  marker source, the 5-arg `RegisterLockTarget` for tall bosses). None block a capture; the first is the most
  substantive because the accessibility settings currently do nothing.
- B2 -> B6 requests 1 and 2 (the `WeaponSocketLocator` active-child rule, and gating the impact cue on a contact that
  applied nothing). **Verify against B6's shipped files before the capture.**
- B6: the arena floor's lit value is extrapolated from a single data point, and the scenario approach rows are
  computed from BALANCE constants rather than a played capture. Both are named constants; the capture settles them.
- B6: guard counter and perfect guard still have no capture evidence at all, because that needs an effigy that swings.
- B4: mantle stiffness, the edge-on weapon reads, the shared cloth/bone value band, and the authored wind-up snap.

## Root integration sequence (after all five report)

1. `Tools\activate_profile.ps1 -Profile Development` (a build leaves its own profile active; the DEV-gated editor
   assemblies vanish otherwise and content generation silently drops generators).
2. `Tools\regenerate_unity_content.ps1` — expect the controller default state to change to the carry idle, weapon rigs
   to appear under `Weapon_R`, the HUD/effigy/arena prefabs and the renderer feature to regenerate.
3. Re-check the controller anchor above and the `Weapon_R` children.
4. `Tools\run_editmode_tests.ps1`, then `Tools\run_playmode_tests.ps1`. B2's `PlayerPrefabTests` read the *generated*
   assets and are expected to fail until step 2 has run.
5. Commit, so the tree is clean **before** the builds (every cycle-1 build/capture record said `dirty: true`).
6. `Tools\build_windows.ps1 -Profile Development` then `-Profile QACapture`; confirm the "restored the active build
   profile" line appears (added last session, still unverified in a real build).
7. Recapture the same three kits from the same angles; the analyzer must now report `renderSocket`, not `simContact`.
8. Re-tick the GOALS contact row only if step 7 passes on its own evidence, then Cycle 2 with three fresh critics.
