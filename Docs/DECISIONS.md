# DECISIONS.md — architecture and production decisions (ADR-style, newest at the bottom)

Each entry: context, decision, alternatives rejected, consequences. Numbers from the master prompt
are starting values unless a capture/playtest changed them (then the evidence is linked).

## D-001 Repository location and heavy-media placement (2026-09-04)
- Context: session cwd is the read-only OneDrive folder; studio root cascade requires repos under
  `C:\PFS\projects\<slug>` and raw media on `Q:\PFS-Media`. Master prompt wants `ArtSource/`,
  `Captures/`, `Builds/` inside the repo.
- Decision: repo `C:\PFS\projects\bellwrought` (code `BELLW`). Repo keeps code, Unity project, docs,
  tests, Blender *generator scripts* and small generated exports. `.blend` sources go to
  `Q:\PFS-Media\source\<category>\bellwrought_<subject>\` with `origin: self` sidecars
  (`LicenseRef-PFS-Proprietary`, `redistributable: false`). QA captures go to
  `Q:\PFS-Media\artifacts\BELLW\qa-captures\`; release archives to `artifacts\BELLW\builds\`.
  Repo `Captures/`, `Builds/`, `TestResults/`, `Logs/` hold only text metadata (gitignored otherwise).
  Machine paths live in gitignored `Tools/local.config.json`.
- Rejected: repo in OneDrive (data-loss bugs); junctions from repo folders to Q: (studio template
  forbids junctions near Unity; git treats junction contents as files); a new `Q:\PFS-Media\source\_projects`
  tree (undocumented convention change). `TODO(joel):` confirm `artifacts\BELLW\qa-captures` is an
  acceptable home for QA footage or name a preferred tree.
- Consequences: every wrapper resolves paths from `local.config.json`; Q: must be mounted for art
  rebuilds and captures.

## D-002 Unity editor version (2026-09-04)
- Decision: Unity **6000.3.21f1** (Unity 6.3 LTS). It is installed, has Windows IL2CPP+Mono modules,
  ships the URP template, and matches the studio `unity-game` template ("Unity 6.3 LTS").
- Rejected: 6000.0.74f1 (older LTS used by sibling projects; older URP/Input System); 6000.4.4f1 and
  6000.5.6f1 (non-LTS supported releases; the master prompt prefers stable LTS).
- Consequences: package versions are pinned to what 6000.3 resolves (A2 report); no editor upgrade
  during the assignment.

## D-003 `/goal` substitute (2026-09-04)
- Context: `/goal` is a UI-only command in Claude Code 2.1.139; the Skill tool refuses it.
- Decision: `Docs/GOALS.md` is the durable ledger with exactly one ACTIVE fencepost and explicit
  completion evidence; the root agent re-reads it at every phase boundary. `/loop` (available) is
  used only for bounded monitoring (15-minute Wave A check, stops when Wave A ends).
- Consequences: the user may also run `/goal <text>` themselves; that does not replace the ledger.

## D-004 Scaffold source (2026-09-04)
- Decision: scaffold from the editor's own `com.unity.template.3d-cross-platform-17.0.14.tgz`
  (`package/ProjectData~`), trimmed: removed collab-proxy, visualscripting, timeline, rider,
  ai.navigation (add only if a boss needs it); kept inputsystem, URP, test-framework, ugui (TMP),
  ide.visualstudio. Template `Assets/Settings` and `Scenes` moved under `Assets/Bellwrought/`
  with their `.meta` files before first import (GUIDs preserved). `activeInputHandler: 1`
  (Input System only). companyName/productName set.
- Rejected: `-createProject` into a non-empty directory (undocumented behavior); Hub-driven
  creation (not scriptable).
- Consequences: first import must run through the CLI wrapper once the license refreshes (R-001).

## D-006 Hit truth is baked and collider-free (2026-09-05, from A3; A4 adapted)
- Decision: weapon hit shapes and boss hurtboxes are capsule tracks baked at 60 Hz from clips by
  an editor baker, transformed by the owner's simulation root pose. PhysX is used only for static
  arena queries and camera collision. Boss exposure rules toggle named capsules in the track.
- Rejected: live collider/trigger hit detection (render-rate dependent, not EditMode-testable);
  single-frame overlap for fast arcs (spec §10.6 forbids).
- Consequences: renamed/shortened clips fail validation; every boss clip with an active window
  ships a `HurtboxTrack`; the visible-contact probe compares rendered sockets with the baked truth.

## D-007 Simulation time and input timing (2026-09-05, from A3; A4/A6 aligned)
- Decision: `SimulationDriver` owns a 60 Hz fixed-step accumulator stepped from `Update` with
  render interpolation; input timestamps convert to combat ticks at ingestion; buffers are measured
  in ticks; hit-stop is `Rate = 0` for real seconds (cap 0.14 s, max-blend); pause adds
  `Time.timeScale = 0` only as a secondary safety.
- Rejected: `FixedUpdate` (couples to `timeScale`, global `fixedDeltaTime`); `Update`-driven
  variable delta (frame-rate dependent outcomes); Animator root motion for displacement.
- Consequences: deterministic replays at 30/60/120/uncapped; Frame Lab scrubbing is exact.

## D-008 FBX for project-local rigged art (2026-09-05, from A2)
- Decision: `sk_*`/`sm_*` assets under `Assets/Bellwrought/Art/Generated/` are exported as FBX
  with the recipe in SHARED_CONTRACTS §13; glTF is emitted only for props promoted to shared packs.
  Sockets are deform bones. Staleness is gated on the source `.blend` SHA-256, never on the export.
- Rejected: glTF + glTFast 6.20 (Mecanim clips "won't be assigned and cannot be played back
  without further work"; no Rig tab; extra importer). Documented deviation from
  `Q:\PFS-Media\PIPELINE-3D.md` §1, which governs *shared packs*, not project-local art.
- Consequences: FBX bytes are non-deterministic (timestamp) — regenerable artifact, committed with
  its `.meta` and an `.export.json` sidecar.

## D-009 Guard pressure is flat stamina damage (2026-09-05, root ruling on A3 vs spec tables)
- Decision: `staminaDamage = attack.guardPressure / weapon.GuardStability`. Spec tables give
  absolute guard-pressure values that cannot be multipliers (Heel of Judgment 10 damage / 58 GP).
  Player attacks against boss guard meters use a class table (light 10, heavy 30, charged 45,
  shove 40, guard-counter 35) as starting values.
- Rejected: `prevented × pressure` (A3's first draft).

## D-010 Package pins for 6000.3.21f1 (2026-09-05, from A2 registry audit)
- Decision: URP 17.3.0 (editor-bundled), Input System 1.20.0, Cinemachine 3.1.7 (pulls Splines
  2.0.0), Animation Rigging 1.4.1, Test Framework 1.6.0 (built-in), uGUI 2.0.0 (contains TMP),
  Memory Profiler 1.1.12, IDE VS 2.0.28. Not added: `com.unity.textmeshpro` (shim), Recorder
  (Editor-only; in-game capture instead), glTFast (D-008), AI Navigation (spec §9.4), Timeline,
  Visual Scripting, Collab, Rider.
- Consequences: first resolve needs network; `packages-lock.json` is committed after it.
  Cinemachine 3 API names only (`CinemachineCamera`, `CinemachinePositionComposer`, `CinemachineDeoccluder`).

## D-011 Capture and evidence pipeline (2026-09-05, from A6)
- Decision: A) in-game deterministic capture mode (`FixedStepCapture`, `Time.captureDeltaTime`,
  `ScreenCapture.CaptureScreenshotIntoRenderTexture` + `AsyncGPUReadback`, ffmpeg assembly, JSON
  analyzer with flags CONTACT_LATE/EARLY, GHOST_HIT, MISS_THROUGH, DOUBLE_HIT, AUDIO/VFX/HITSTOP
  drift, BRANCH_SWITCH, TRACK_ACTIVE) for all evidence; C) ffmpeg `ddagrab` external capture for
  Release footage. Unity Recorder rejected (Editor-only). Five review cameras. Heavy files on Q:,
  records in repo. `TestResults/**/*.xml` ≤ 1 MB are committed.
- Also: build profiles Development / QACapture / ReleaseWin64 with defines `BELLWROUGHT_DEV`,
  `BELLWROUGHT_QA`, `BELLWROUGHT_CAPTURE`; an internal never-distributed `Release-Perf` variant
  (Release + `BELLWROUGHT_PERF_RECORDER`) confirms 1080p numbers on the true release configuration.

## D-012 Boss rulings (2026-09-05, from A4/A1 open questions)
- Dying Orchard repeat policy `Cooldown(20 s)`; The Last Toll threshold = 12% of total (≤ 259 HP);
  Break carries across phases except Odran (reset); perfect-guard Toll granted on absorbed hits,
  hit Toll not.
- Heal-punish cap on Standard: never on the first heal of an attempt, never twice within 20 s
  (implemented as a `HealPunish` tag cooldown; A1 D-38 perception risk).
- Mirror Choir: hitting a false copy does not dispel it; it produces a hollow glass sound.
- Perfect-guarded shard redirect is a glass ricochet along a visible line, never a flash.
- Spec dodge values stand (i-frames 0.17–0.39 s); quick checks with 0.12 s active windows remain
  dodgeable within that window.

## D-013 Research footage gap (2026-09-05)
- A1's dossier is text-only (38 entries, 34 boss phases, all official/secondary/inference labeled).
  Frame-stepping reference trailers is deferred to Fencepost 2 when the capture rig exists; clips
  live on Q: (never in repo). Recorded in TASK_LEDGER F0-15. Fencepost 0 accepts the dossier with
  this gap stated.

## D-014 Naming and evidence placement confirmations (2026-09-05)
- `Q:\PFS-Media\artifacts\BELLW\qa-captures\<category>\<date>_<build7>_<profile>\` confirmed as the
  capture tree (A6 R16). Player CLI switches use the `-bw-` prefix (A2). Scripting defines per D-011
  (A2's `BW_DEV` in templates is renamed). Test XML committed when ≤ 1 MB (A6 R17).

## D-015 Fonts (2026-09-05, from A5)
- Decision: Alegreya SC for display/ceremonial text (title, THE BELL DOES NOT ANSWER, boss names,
  inscriptions) and Inter for UI body, both SIL OFL-1.1 with no Reserved Font Name, shipped
  unmodified with the OFL text and copyright line in Credits and `Third Party Notices.md`.
  Alternates recorded: Cormorant, Source Sans 3 (RFN "Source" — only unmodified).
- Rejected: Cinzel/Optimus-Princeps-style inscriptional capitals (Souls-coded), any font without
  documented embedding rights.

## D-016 Outline and art-direction production rules (2026-09-05, from A5)
- Decision: game outline = URP 17 full-screen Render Graph edge pass (depth + normal
  discontinuity, `Full Screen Pass Renderer Feature`, injection before transparents, width
  a fixed 1.4 px at 1080p — see the amendment below); accessibility high-contrast
  outline = player-only inverted hull (UV2-encoded smooth normals; fallback stencil-masked second
  pass). Value bands: floors dark (Y ≤ 0.16) or pale (Y ≥ 0.38), never mid; player pale masses
  Y 0.55–0.62, dark masses Y 0.01–0.09; hostile cue core ≥ 0.75 / edge ≤ 0.02; ≤ 3 emitters per
  arena; bloom threshold ≥ 1.2; no full-screen flash; Neutral tonemapping. Minimum silhouette
  feature **0.063 m**; no texture detail below **0.021 m** — see the amendment below.

**Amendment, 2026-09-20 (Wave E lane E5, under D-024).** Two numbers in the decision above were wrong and one was
fiction. Recording all three rather than silently editing them, because this decision is cited by art briefs.
- **The width formula `clamp(2.0 × 17 / linearDepth, 1.5, 3.0)` was never implemented.** The shipped `Outline.shader`
  has always used a fixed 1.4 px. The retired 17 m camera distance survived only in this prose, where it was then
  cited back at the code as though the code obeyed it. A design doc that describes behaviour the code does not have is
  worse than no doc: it was quoted into a lane brief this wave and cost real time.
- **The detail floor loosens 1.9x** with D-024's camera, measured 127 -> 244 px per metre at the player (my own estimate
  of 3x was wrong, and E5 measured it rather than accepting it). Minimum silhouette feature 0.12 -> **0.063 m**;
  texture detail floor 0.04 -> **0.021 m**. This grants permission, it does not require re-authoring: nothing already
  built becomes wrong, and no asset was re-cut for it.
- **The value bands are unchanged and must stay unchanged.** Floors dark (Y <= 0.16) or pale (Y >= 0.38), player masses
  Y 0.55-0.62 / 0.01-0.09, cue core >= 0.75 / edge <= 0.02. They are viewing-angle independent, they survived the
  camera change intact, and they are what caught the black-floor defect: the floor measured Y 0.076-0.110 the whole
  time, correctly inside its band, while the outline pass drew over it. A fix that had raised ambient until the black
  lifted would have broken these bands, which is precisely why a control surface that got 4 percent DARKER is the proof
  the real cause was found.
- Rejected: inverted hull as the only outline (splits on hard edges, no creases); ACES
  tonemapping (desaturates the painted palette); runtime cloth/PhysX chains (baked secondary
  motion instead).

## D-017 Per-domain editor assemblies and code-authored content (2026-09-05)
- Decision: editor-side code that belongs to a domain (scene/prefab/data generators, custom importers, validators
  for that domain's data) lives in `Assets/Bellwrought/Scripts/<Domain>/Editor/` under an asmdef named
  `Bellwrought.<Domain>.Editor` (`includePlatforms: ["Editor"]`, references: its runtime assembly, its runtime
  dependencies, `Bellwrought.Editor`, and UnityEditor). `Bellwrought.Editor` keeps the cross-cutting commands
  (`BuildCommands`, `ContentCommands`, `HitShapeBaker`, shared validators) and now exposes
  `[ContentGenerator(order)]` + `ContentContext` (`Scripts/Editor/ContentGenerators.cs`).
  `ContentCommands.Regenerate` discovers every generator in loaded `Bellwrought.*` assemblies and runs them in
  ascending order (100 data, 200 prefabs, 300 scenes, 400 settings).
- Why: only root can run the editor during Wave B (one instance per project), and hand-authored `.unity`/
  `.prefab`/`.meta` files are forbidden, so every scene and prefab must be reproducible from code that any agent
  can write and compile offline. Per-domain editor assemblies keep §15 ownership intact (B6 writes the Combat Lab
  scene generator inside its own folders instead of `Scripts/Editor`).
- Consequences: `Assemblies_NoForbiddenReferences` treats `*.Editor` names as editor assemblies (Editor platform
  only; never referenced by runtime assemblies; may not reference tests). `regenerate_unity_content.ps1` output
  (`content-report.json` schema 2) lists which generators ran. Generated scenes are still committed one per commit.
- Rejected: all generators in `Scripts/Editor` (B1 bottleneck, cross-agent edits in one folder); agents opening the
  editor themselves (lockfile conflicts, `Library` churn); hand-written YAML scenes (GUID rule).

## D-018 Wave B execution mode (2026-09-05)
- Decision: six `general-purpose` write agents (B1–B6 contracts in `.claude/agents/wave-b*.md`, rules in
  `Docs/WAVE_B_RULES.md`) work concurrently in the single checkout, each inside its §15 folders, compiling with
  `compile_offline.ps1 -Assembly <own> -OutDir Logs\offline\<agent>`. Agents run neither git nor Unity; root
  imports, runs tests/content generation/builds, reviews, and commits per agent.
- Why: worktrees would lack `Library/` and `Tools/local.config.json`, cost a full import each, and the session
  cwd is not a git repository; disjoint ownership makes a shared checkout safe as long as no agent commits.
- Consequences: agents' evidence is offline compile logs plus validator output; Unity-side proof (import, XML,
  captures) is produced by root at integration and recorded in `Docs/GOALS.md` Fencepost 1 rows.

## D-019 Contracts consolidation after Wave B (2026-09-05)
- Decision: three duplicated or missing shared types move into `Bellwrought.Contracts`: `AttackIdHash.Of` (FNV-1a 32 over
  UTF-16; `AttackDefinition.HashId` and `Bosses.StableHash.Of` become forwarders), `SettingsSection` + `SettingsChanged`
  (from B1's Core copy; Core's namespace sees `Bellwrought.*` without usings), and the new `PlayerAnimationCue` event
  (published by `PlayerController.OnStateEntered`; Presentation drives the Animator from the bus). `IAttackTrackSource`
  stays in Combat (it exposes `AttackDefinition`); Bosses references Combat from Fencepost 2.
- Root rulings folded in: boss guard meters take no Break while the guard holds (D-009 reading confirmed);
  `Bellwrought.Player.Editor` may reference `Bellwrought.Combat.Editor` (domain editor assemblies may reference each
  other for generator ordering; D-017 clarified); B2's placeholder `PlayerAnimatorDriver` stays on the generated prefab
  until B6's `PlayerAnimationDriver` binds through the cue, then it is deleted (one Animator, one driver).
- Why: two private FNV copies and a Core-only settings event would drift; the animation seam needed a bus event so
  Presentation never references Player.
- Consequences: applied by root after B6 landed; every assembly recompiled offline; Unity import + tests follow.

## D-020 Findings from the first Unity runs (2026-09-05)
- Decision: pause/control-lock never disables Input System actions; `InputSystemSource` keeps every Gameplay action
  enabled and gates callbacks and polled state by `_gameplayEnabled` (Pause always live). Pooled VFX cues force
  `ParticleSystemCullingMode.AlwaysSimulate` and stop emitting at the end of their lifetime. `CombatAudioBinder`
  moves to the Combat snapshot when an arena, the Combat Lab, or the Capture Stage reports `SceneReady`.
  `InputBuffer` ages entries from the observed tick (the press timestamp serves the perfect-guard grace only).
  Test wrappers accept `Skipped:Ignored` runs with zero failures.
- Why: each of these was a real defect found only by executing in the editor (see R-023/R-024 and the commit
  messages 882df8f, f439a0f); offline compiles cannot see them, which is the reason root runs every suite.
- Consequences: 220 EditMode + 70 PlayMode tests green; the Input System behaviour is recorded for Wave C agents.

## D-024 The camera becomes Dark Souls 3's, and that is an identity change (2026-09-20)
- Context: after playing the Wave D build Joel asked, in his words, to "holistically rework the combat camera angle and
  flow of the game to be a LOT more in line with Dark Souls 3 (one of my favorite games of all time)". He was offered three
  depths with their costs stated - full 3D over-the-shoulder, DS3 flow at the existing elevated angle, or controls only -
  and **chose the deepest knowingly**, declining an interim build. Full analysis: `Docs/WaveE/SOULSLIKE_CAMERA_SPEC.md`.
- **This supersedes the master prompt's fixed-camera 2.5D identity.** MASTER_PROMPT.txt is preserved unedited as the
  contract; this entry is the divergence record. It is the largest deviation taken in the project so far and it was the
  owner's call, made with the costs on the table, not an agent's convenience.
- Sub-decisions fixed so five lanes cannot disagree:
  - **a. The pose.** Roughly 3.5-4.5 m behind, ~1.5 m eye height, FOV ~55-60 degrees, 2-DOF yaw AND pitch under player
    control with pitch clamped, real collision. `CameraModeProfile.IsWithinSpec` rejects every one of those numbers today
    and is rewritten, not tuned - validation must survive, just express a different envelope.
  - **b. The rotation model inverts.** Today rotation is an INPUT: `ApplyOrientation` writes a fixed Euler onto the vcam
    each LateUpdate and Cinemachine's `PositionComposer` derives position from it. A DS3 camera orbits position around the
    player and derives look-at. `CameraFramingSolver.PredictPose` models that composer exactly and dies with it; its pure
    projection helpers survive.
  - **c. Unlocked facing follows movement, not the mouse.** Cursor aim retires. `TryProjectCursorToFloor` returns false
    above the horizon and the input layer then silently keeps the previous aim, so at a DS3 pitch aim would FREEZE rather
    than error - a silent failure, which is the worst kind.
  - **d. Lock-on drives the camera**, which it has never done (cycle 1 filed "hard lock does nothing visible"). The data
    was already published with zero subscribers: `LockTargetChanged`, `LockedTargetPoint`, `RegisterLockTarget`. Lock also
    gains a maximum distance and a real line-of-sight test, neither of which existed - `BossPerception.cs:80` hard-codes
    `LineOfSight = true`.
  - **e. The boss gate stops meaning "inside the camera frustum"** (R-042). Section 15.4's intent was FAIRNESS - never be
    hit by something you had no chance to read. That intent must survive in a form a player cannot switch off by turning
    the camera.
  - **f. The twelve authored directional clips finally get used.** An 8-way walk set and four directional dodges have been
    imported and unreferenced by any line of code; the animator's `StrafeX`/`StrafeY`/`Locked` parameters are written every
    frame and read by nothing. A locked strafe currently plays a forward run sideways.
- What was NOT free, and is recorded rather than discovered later: R-042 (the gate), R-043 (neither arena has a sky, a
  ceiling or an exterior, and camera collision exists only in the hub), the full input rewrite (the right stick is `Aim`
  and there is no mouse-look binding at all), and roughly 45 of 65 camera test cases changing or dying.
- What was already correct and must not be rebuilt: camera-relative movement, dodge in the stick direction, attacks
  auto-facing the locked target, flick and wheel target switching, and emergent locked strafing.
- Not verified at decision time: whether the pose feels like DS3, whether 55-60 degrees is the right FOV, and whether the
  arenas read as places once they have a sky. All three need Joel at the keyboard and the wave is not done until he says so.

## D-023 Wave D: the camera moves, and the arena gets a composition root (2026-09-20)
- Context: Joel played build b8f7d6c and reported three defects - a camera that cannot see the cloister, no Escape menu,
  and a grey screen on entering Morrowfang. All three were root-caused against primary evidence before any work started;
  the full analysis is `Docs/WaveD/PLAYABLE_SPEC.md`.
- Decision 1, **O-D1: the camera becomes movable**. Free yaw orbit and zoom in the hub; in combat a bounded yaw offset that
  eases back to the authored angle (auto-recenter). Chosen by Joel over both full free orbit and hub-only orbit.
  Why this and not free orbit everywhere: the fixed 2.5D angle is load-bearing for the boss off-screen attack gate and for
  the contact-evidence pipeline, so the authored angle must still govern. Why not hub-only: the user asked for a camera they
  can move, and a fight is exactly where seeing around the boss matters. Recorded as R-033 because it must be re-measured.
- Decision 2, **the arena composition root lives in a new `Bellwrought.Arena` assembly**, not in the Bosses assembly.
  SHARED_CONTRACTS section 9 forbids Bosses from referencing Player, Input or Camera, and that rule is correct - it is why
  `MorrowfangArenaRoot` is clean. `Bellwrought.Arena` mirrors `Bellwrought.Hub`'s reference set and owns the wiring.
- Decision 3, **the pause menu is hosted in Bootstrap**, which is never unloaded and already owns the project's single
  EventSystem. One menu serves Hub, Arena and CombatLab rather than three scene generators each duplicating it.
- Decision 4, **`E` becomes Interact only**. `InputActionNames.AllowedSharedPairs` whitelisted E for both WeaponArt and
  Interact on the premise that the two can never be live together; that premise is false in the shipped code and the comment
  asserting it is deleted rather than left standing.
  **Deviation from MASTER_PROMPT section 12.1, recorded deliberately.** That section fixes `E` = Weapon Art. Keyboard
  Weapon Art moves to `G`; the pad binding (Y / Triangle) is unchanged, so the deviation is keyboard-only and narrow.
  It is forced rather than chosen: `E` cannot mean two things, and Interact is the binding a player reaches for at a
  door. MASTER_PROMPT.txt is preserved unedited as the contract; this entry is the divergence record, and the keyboard
  binding is rebindable by the player in any case.
- Consequences: five lanes with disjoint file ownership (spec section 3). Fencepost 2 is NOT widened - this wave makes two of
  its existing conditions reachable, since a boss that cannot be entered cannot be beaten with three weapons or filmed.
- **Addendum, settings ownership (lane D3).** `SettingsService` takes ownership of the controls block, which its own header
  had anticipated since 2026-09-05 ("until B1's SettingsService takes ownership"). `Input.ControlsSettings` and
  `Presentation.AccessibilitySettings` become derived VIEWS, not parallel stores: `Input/controls.json` is no longer read or
  written in a real session, proven from a player log. Two stores kept in sync is a bug waiting to happen, so the
  duplication was deleted rather than mirrored. `AccessibilitySettings.MinUiScale` widened 0.8 -> 0.75 to agree with Core's
  clamp table, and four fields moved into the v1 schema (`stickResponseExponent`, `aimStickThreshold`,
  `mouseAimDeadbandMetres`, `subtitleAllBossCues`); backwards compatible and covered by a migration test.
- **Addendum, boss attack surface (lane D6).** Boss bodies present `Bellwrought.Combat.IAttackTrackSource`, which
  SHARED_CONTRACTS section 8 had already ruled on 2026-09-05. `IActiveHitShapeSource` was the older, never-withdrawn
  REQUEST that was answered differently; it is superseded for hit truth and retained only for the QA `TrackSampler`. Its
  header must stop calling itself "the boss framework's half of that handshake", because that claim is what made the gap
  look intentional for weeks. The decisive argument was not style: the resolver reads ~20 `AttackDefinition` fields and
  `TryGetActiveStepFacts` supplies 3, so a query-driven path would have had to synthesise a definition anyway - the same
  work plus a second sweep. Zero new sweep code was written; `HitDetection.SweepWindow` is untouched, so sub-tick sweeping,
  de-duplication and band selection apply to bosses identically to the player.
- **Addendum, perfect-guard Break (section 5.2).** Deflect Break now applies to the attacker with NO hurtbox index.
  `CombatResolver.ResolvePerfect` had been passing the guardian's index into the attacker's `ApplyBreak`, so Morrowfang's
  authored 18 arrived as 22.5. Unobservable before Wave D, because no NPC attack could ever be deflected.
- Not verified at decision time: whether the chosen orbit range feels right, and whether the framing solve actually makes the
  plaques legible. Both are judged on screenshots and on Joel playing, not on arithmetic.

## D-022 Boss art integration: materials, sockets, and non-humanoid rigs (2026-09-06)
- Decision, three rulings on questions C3 raised rather than guessing at:
  1. **Material families.** SHARED_CONTRACTS section 13's family list gains **`amber`** and **`chain`**. Section 11.6 names
     "old brass and sickly amber" as Morrowfang's colour language, so amber is a real family and not a one-off; a trailing
     chain is a distinct surface that later wardens will want analogues of. The canonical names are `m_<boss>_amber` and
     `m_<boss>_chain`. **The prefab generator assigns materials to renderers explicitly**, so binding must go through the
     published slot mapping, never through a name coincidence between the FBX and the project material. Verify by rendering
     at integration: the amber must be in the collar and nowhere else.
  2. **Socket names stay `Hit_*`.** C2 expected lowercase `socket_*`, but lowercase violates the rig's bone-name rule, and a
     naming convention is not worth breaking a validator that catches real defects. C3 publishes the mapping; the brain
     consumes it. The quadruped's capsule chains (jaw, both foreclaws, shoulder, collar, chain) are the equivalent of the
     player weapons' `wpn_*` chain.
  3. **`bw_rig.py` may describe non-humanoid rigs.** C3 added six additive lines so a rig can declare its own bone list.
     Accepted: without it every quadruped boss fails `validate_rigs`, the file's own comment anticipates the need, and five
     of the six remaining wardens are not humanoid. It is B4's file; the change is additive and the validators stay green.
- Why: three agents built the same boss from different sides and disagreed on names at exactly the seams where a silent
  mismatch would look like art that renders in the wrong colour. Ruling now, in one place, is cheaper than three agents each
  guessing consistently-but-differently.
- Consequences: the roster agents (Wave C) inherit a settled convention. Any boss whose signature colour needs a new family
  extends the section 13 list by decision rather than by inventing a name in its own generator.
- Not verified: nothing about Morrowfang's art has been through Unity. The material mapping, and whether the amber actually
  reads as the collar at the gameplay camera, are integration facts and are checked by rendering, not by reading the names.

## D-021 Clip entry poses (2026-09-06)
- Decision: a clip's frame 0 is its **entry pose** and must match the pose the clip is actually entered from, not the
  idle stance by default. Idle is the entry for most attacks; the exceptions are declared per clip in
  `unfinished_anim.ENTRY_ARCHETYPE` (attack id -> entry archetype, `idle` when absent), and every entry archetype is
  defined **once** and read by both the clip that holds the pose and the clip that opens on it. Tolerance: frame 0
  within 1 deg of local bone rotation and 0.01 m of local translation of its entry pose, measured on the exported
  FBX's baked F-curves.
- Why: the informal rule was "attack openers start from the idle pose", and that phrasing is what left a real defect
  in place. B4 measured the charged releases opening 208.96 / 185.40 / 76.53 deg away from the charged hold they are
  entered from, and declined to fix it because fixing it appeared to contradict the rule. It did not: the releases are
  entered from the hold, not from idle. Root ruled on the general form and B4 implemented it (`762bba8`), taking those
  three clips to 0.69 / 0.69 / 0.75 deg, which is one frame of the baked mantle pass rather than a body pose.
- Consequences: the same measurement immediately exposed a second instance the old phrasing had hidden - the two Vigil
  Art cuts open 86.47 deg from the Art stance they follow, because the old mechanism only preserved their *grip* at
  frame 0. A bounded follow-up is closing it. Wave C boss animation inherits the rule: any clip entered from a hold, a
  stance or a phase pose declares that archetype rather than assuming idle.
- Not verified: every number here is measured in Blender on the exported FBX. How the cross-fade reads in the URP
  arena is a capture question, not a Blender one.

## D-005 Wave A execution mode (2026-09-04)
- Decision: six `general-purpose` background agents carrying the A1–A6 contracts (definitions also
  written to `.claude/agents/wave-a*.md` for future sessions). Each owns only its report files;
  A1 also owns the four research documents; A2 owns `TECHNICAL_SOURCE_LOG.md`.
- Consequences: root reconciles into `SHARED_CONTRACTS.md`, `TASK_LEDGER.md`, `QA_MATRIX.md`,
  `ASSET_MANIFEST.md`, `BALANCE.md`, `CAPTURE_INDEX.md` after all six return.

## D-025 The centre of the frame belongs to the fight, and the off-screen mark is a compass (2026-09-20)
- Context: lane E4 deleted the rule that stopped Morrowfang attacking while it was outside the camera frame - under
  D-024's free orbit it was a switch the player held - and measured that the boss now attacks identically at all 24
  camera yaws. Section 11 line 1277 always answered an off-frame boss with an INDICATOR; the boss could never
  legitimately be off frame before, so the indicator was never written (R-049). Separately, lane E1 measured that under
  a hard lock at long range the player's feet sit about 60 rows into the 144-row bottom HUD reservation and deliberately
  pinned it as a measurement rather than inventing a threshold.
- **Decision 1 - the HUD moves, not the camera and not the reservation.** The bottom cluster (Toll ring, Toll value, Art
  glyph, weapon icon, weapon label, guard-break) moves from bottom-CENTRE to bottom-LEFT. E1's guess that the cluster
  "is in the corners, so they are probably not actually occluded" was true of the old 17 m lens and false here: the Toll
  ring was anchored at (0.5, 0) and occupied x 912..1008, rows 40..136 from the bottom, while at the worst lock the
  player's feet render at about row 91 inside a silhouette 136 px wide either side of centre. The ring sat inside the
  player; so did the whole cluster. It now ends at x 396, 424 px clear, asserted by the generator itself. This also
  lands on the Dark Souls 3 / Elden Ring arrangement - every player readout in the left column - which is a
  convergence, not a compromise.
- **Decision 2 - the off-screen mark is a COMPASS, not a projection.** The first build placed it along the target's own
  projected direction, which is the obvious rule and is what most off-screen indicators do. A test written to prove it
  carried a bearing proved the opposite: measured at 9 m through the shipped 58 deg / 16:9 lens, azimuths 45 / 90 / 135
  map to screen bearings 102.6 / 99.0 / 102.6 - **90 degrees of real bearing compressed into 3.6 degrees of screen**,
  about 37 px of travel. It told the player which SIDE and nothing else. What shipped is keyed on the player-relative
  yaw: up is ahead, right is 90 deg right, bottom-centre is directly behind you, and outside the horizontal cone the
  mark's clock position IS the bearing to 0.01 deg. Bearing is measured from the PLAYER, visibility from the CAMERA,
  because the two differ by the 4.30 m boom and each question belongs to a different origin.
- **Decision 3 - no global Records screen is built, and the binding stays.** `Gameplay/Records` (Tab, View/Select) is
  bound and has zero subscribers - but the surface it would open is NOT missing. `Scripts/Hub/EchoLedgerStation.cs` is
  a live hub station: walk up, interact, page through the six wardens, reading the real `SaveData.records` that
  `MorrowfangProgress` writes. It declares itself a STUB in every status line because only five of section 14.6's
  thirteen columns are collected and five of the six wardens have no encounter to write anything yet. A Tab screen
  would therefore be a SECOND copy of an existing surface stacked on an admitted stub; the honest order is to finish
  the columns on the station first, which is `Scripts/Hub/**` and `Scripts/UI/Menus/**` work and not E6's. Unbinding
  instead would edit lane E2's closed files. What is removed is the third state - bound, undocumented, undecided:
  `Docs/PLAYING.md` now tells the player where their records ARE readable. R-052 carries it.
  *(E6 initially wrote this entry as "Records stays unbuilt" and corrected it on finding `EchoLedgerStation` in the
  working tree. The grep that missed it searched for `RecordsPressed`, which is the INPUT event, not for the feature.)*
- Alternatives rejected: moving the CAMERA to lift the player clear of the bottom band (a 4.3 m camera that did so would
  be looking at the player's knees - E1's own point); narrowing `FramingLimits.BottomReservedFraction` to make the
  measurement go away (it is E1's file, nothing steers by it, and narrowing a limit to pass is the failure mode this
  project keeps a register for); a third visual state on the marker to resolve the projection's front/back ambiguity
  (the compass removes the ambiguity instead of decorating it).
- Consequences: `FramingLimits.BottomReservedFraction = 0.14` now describes a band only the left corner occupies;
  E1 is asked to narrow it or document it as a corner reservation (nothing breaks either way). The caption line moved
  from row 216 to 300 and narrowed to 920 so the marker's track can reach the lower bearings without crossing text -
  both numbers derived from the track, and `HudPrefabGenerator.MarkerTrackIsClear` sweeps 720 half-degree steps and
  FAILS the generator if any HUD rect is touched. It already earned its keep: it caught a collision at bearing 118 deg
  the moment the marker grew from 56 px to 88.
- Not verified: whether the mark communicates a bearing to a player under pressure, and whether the bell-mouth
  silhouette reads at 88 px on a real screen at a real viewing distance. Both are Joel-at-the-keyboard questions.

## D-026 Boss hits are named; the damage checks stay player-only, and say so (2026-09-21)

- Context: every boss hit row in every boss capture was written with `attackId: ""` and a real `attackIdHash`.
  Evidence: all 22 hit rows of
  `Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-20_d545c13_qacapture\morrowfang-phase1-all-attacks_t01.analysis.json`,
  7 distinct hashes, every one of them a Morrowfang phase-one step. `ScenarioRunner.RegisterAttackNames` walked
  `player.Weapons` and nothing else, so `AnalysisWriter.AttackNameOf` returned "" for anything the boss swung.
  Two consequences: a boss capture's hit table and reports identified each hit by a bare signed integer, and
  `Tools/analyze/contact_analyzer.py check_damage` returned early on `if not hit.get("attackId")`, leaving
  ZERO_DAMAGE_CONTACT and EXPECTED_DAMAGE inert for boss rows.

- **Decision 1 - the encounter's STEP table is registered, not its branch list.** `ScenarioRunner` now also registers
  every `AttackDefinition` reachable from the encounter (`BossEncounter.AttackDefinitionAt` / `HazardDefinitionAt`, and
  `PracticeEffigy.AttackDefinitionAt`). The obvious source, `IBossEncounter.AttackIds`, is the WRONG one: it is the
  BRANCH list that exists to feed `ForceAttack`, and the two lists do not nest in either direction. Of the 22 rows,
  17 carry a hash that is also a branch id and 5 do not (`rake_bite_delay_rake` x2, `rake_bite_delay_bite` x2,
  `collar_toll_ring_one` x1) - so registering from `AttackIds` would have named 17 of 22, looked like a fix, and
  additionally registered two branch ids (`rake_bite_delay`, `collar_toll`) that are never themselves an attack.
  Registering from the definitions instead takes the id and the hash from the same object HitDetection sweeps, so a
  name cannot disagree with the hash it is filed under. `MorrowfangRunsStepIdsThatAreNotBranchIds` pins the trap.

- **Decision 2 - the damage checks stay PLAYER-ONLY, deliberately, and the inertness stops being silent.**
  Naming the rows removes only the FIRST of two early returns. The second survives: `catalog.expected()` looks the id
  up in `Assets/Bellwrought/Data/Weapons/attacks.json`, which holds 34 attacks all of `owner: Player`, so `pairs` is
  empty and `check_damage` still returns None for every boss row. A boss catalog is NOT added now, for reasons that
  are about value rather than purity:
  * *The arithmetic the check verifies is presently the identity.* `BossAttackFactory.Compile` gives every boss step a
    single window `[0, active)` with damageScale/breakScale 1, `breakDamage = 0` (bosses deal no Break to the player,
    D-009), `arc.kind = None` and no charge; every observed row carried `zoneHealthMultiplier: 1`. The catalog formula
    `damage x band x zone x window` therefore collapses to `damage x 1 x 1 x 1`, and EXPECTED_DAMAGE would be asserting
    `x == x`. Measured against the authored table it already holds: BellJawSnap 15, ForeclawRake 22,
    RakeBiteDelayRake 22, RakeBiteDelayBite 15, ChainPounce 28, CollarTollRingOne 18, ShoulderRush 32 - every
    unclamped applied value in the capture equals its authored number exactly.
  * *A naive port would produce false positives on the most common row in a boss capture.* `healthDamage` is the
    damage APPLIED, clamped by the target's remaining health. 4 of the 22 rows are killing blows reporting less than
    the catalog (22 -> 2 at hp 2, 22 -> 1 at hp 1, 15 -> 9 at hp 9, twice), and the 2026-09-21 re-capture repeats the
    pattern independently (1 of 10 rows: ForeclawRake's authored 22 applied as 18 against 18 hp remaining, while
    DraggingCircle's authored 12 applied as exactly 12). The player-side check never met this
    because its targets have large pools and the only cap it models is Break-meter headroom. Porting the rule
    therefore REQUIRES a health-headroom clause analogous to the existing `headroom = max(0, threshold - meter_before)`
    - implementable (frames carry `player.health`) but real work, in a lane that is not the one that found this.
  * The cost is a new compiled boss catalog artifact (there is none: `MorrowfangDataGenerator` deliberately refuses to
    write boss AttackDefinition assets while the hit geometry is a placeholder) plus that analyzer clause, to verify
    three multiplications by 1.0.

- Alternatives rejected:
  * *Generating a boss catalog from `MorrowfangAttackTable` now.* Rejected on cost/benefit above, NOT on circularity -
    and the circularity argument is worth refuting in writing because it is the tempting one and it is wrong.
    `attacks.json` is not an independent authoring of the player's numbers either: its own `source` field says it is
    compiled to the `.asset` definitions by `WeaponDataGenerator`, and `CatalogLoader` is the compiler. The
    independence that makes EXPECTED_DAMAGE worth having is of the ARITHMETIC PATH (Python re-multiplies what C#
    resolved), not of the numbers. A boss catalog would have had exactly the same standing.
  * *Registering from `IBossEncounter.AttackIds`.* Rejected: names 17 of 22 (Decision 1).
  * *Declaring the definition accessors on a shared interface in Contracts* so Capture need not know two concrete
    types. Correct long-term, root-owned, and not worth a Contracts change for two `as` casts today.
  * *Silence.* Rejected twice over. `ScenarioRunner.Finish` now warns when an encounter was present all run and
    registered no names at all, and F2-02 asks B1 for the analyzer's half.

- Evidence (2026-09-21): a re-run of the same scenario headless, from a QACapture player built off this working tree,
  3600 ticks, 0 errors logged - `Q:\PFS-Media\artifacts\BELLW\qa-captures\bosses\morrowfang\2026-09-21_bb49f1f-wt_attackid-evidence\`
  (its README states the provenance; the committed copy of the table is `TestResults/_attackid_evidence/analysis.report.md`).
  It wrote 10 of 10 hit rows with a readable `attackId` - including `rake_bite_delay_rake`, `rake_bite_delay_bite` and
  the hazard row `collar_toll_ring_one`, the three the branch list does not contain - and all 36 boss `activeHitboxes`
  samples named. The analyzer's hit table now prints the step id where it printed an empty cell, and every `expected`
  column in it is still `None`, which is decision 2 visible on the page.
  **This run is naming evidence ONLY and must not be cited for contact quality.** Headless means nothing was drawn:
  the socket probe resolved on all 3600 frames (`contactMethod: renderSocket`) but `rendererUndrawnFrames` is 3600
  too, `renderContactFrames` is 0, all 10 hits carry NO_RENDER_CONTACT, and the analyzer rightly refuses to PASS it.
  That is the boss-subject gap the contact-gate work owns. A WINDOWED capture could not be used instead:
  `ProjectSettings` has `runInBackground: 0`, so the player throttles whenever its window lacks focus - 20.7 s of CPU
  in 13 minutes, 5 frames - which is worth knowing before anyone schedules an unattended boss capture.

- Consequences: boss hit rows carry a readable `attackId`; the `activeHitboxes` and `visibleContact` blocks gain the
  same name for free (they already called `AttackNameOf`). The damage checks remain inert for boss rows and this is
  now a stated position rather than an accident. The analyzer's own comment on that early return - "the schema check
  reports the gap" - is FALSE as written: `attackId` appears in `contact_analyzer.py` only at that guard, at
  `Catalog.expected`, and twice in the hit-table rendering; nothing validates it and nothing counts it. Fixing that
  comment and counting unchecked rows is the B1 half, filed as F2-02.

- Revisit when any of these makes the boss arithmetic non-trivial: baked boss hit geometry with real per-band scales;
  per-zone multipliers on the player; a charged or multi-window boss step; or a hazard whose damage stops matching the
  step that threw it. At that point the catalog earns its cost and the health-headroom clause has to exist anyway.

- Not verified: that the damage checks would have CAUGHT anything on a boss row had they been live - on the evidence
  above they would have passed all 18 non-killing rows and produced 4 false positives. Whether a boss step can resolve
  0/0 the way the maul's haft did (the defect ZERO_DAMAGE_CONTACT was written for) is untested for bosses; no row in
  this capture applied 0.
