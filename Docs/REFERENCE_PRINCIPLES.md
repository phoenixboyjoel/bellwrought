# BELLWROUGHT — REFERENCE PRINCIPLES (Wave A / Agent A1)

Distilled from `Docs/RESEARCH_DOSSIER.md` (entries D-xx). Access date for all sources: 2026-09-04. Each principle names the reference games it is drawn from, the evidence class (official text / secondary / inference), and the BELLWROUGHT translation with spec section numbers. Nothing here licenses copying; §4.2 applies.

Format per principle: **Statement** → Drawn from → Evidence → BELLWROUGHT translation → How we know it is working.

---

## P-01 Commitment
**Statement.** An attack is a promise: once the body passes the commitment point it cannot be cancelled, re-aimed, or taken back — for the player *and* the boss.
- Drawn from: Dark Souls III (D-01, D-06), Elden Ring (D-08, D-13), Furi (D-24: the dash fires on release and cannot be recalled).
- Evidence: official (Thoa on release-dash; Bandai Namco combat guide on stamina exposure); secondary for boss specifics.
- BELLWROUGHT translation: §15.5 three-stage tracking (acquisition → commitment → active) with turn rate collapsing at commitment; §15.4 forbids cancelling recovery because the player began a heavy. Player-side: Grave Maul late hyperarmor and severe commitment (§2.3, §13).
- Working when: the branch log (§15.4) shows selection before tell start and no hitbox rotation after active start; critic category 20 (boss fairness) ≥ 8.8.

## P-02 Stamina pressure
**Statement.** Stamina is the currency that makes defence a choice: blocking everything must be survivable but costly, and running dry must be visibly punished rather than silently fatal.
- Drawn from: Elden Ring (official guide: running out of stamina while blocking exposes you to a critical), Curse of the Dead Gods (official: parry refunds two stamina, perfect dodge refunds one; keep a reserve), Dark Souls III (D-07 six-hit combos vs a guard).
- Evidence: official text.
- BELLWROUGHT translation: every boss attack carries a Guard pressure value (§15.3) and at least one guard-pressure attack (§15.2, e.g. Avel Heel of Judgment 58, Odran King's Weight 65); the perfect guard refunds and builds Break/Toll so precision is cheaper than passivity. §12 stamina clarity is critic category 13.
- Working when: a full-guard route through a boss's longest sequence (e.g. §17.7 Procession Cleave) breaks an unprepared guard but never one-shots; stamina HUD readable at combat speed.

## P-03 Recovery
**Statement.** Every major attack ends in an honest, animated recovery that the player can see and use; the punish window ends when the body visibly recovers, never earlier.
- Drawn from: Elden Ring (D-08 combo-ending attacks; leaping stab hang), Dark Souls III (D-01), Hades (D-34 marked spin), Furi (D-25 heavy after a parried sequence).
- Evidence: secondary, consistent across sources.
- BELLWROUGHT translation: §15.6 recovery vocabulary (weapon embedded, overextension, exhausted breath, reorientation step, broken stance, glass reforming, roots retracting, duo separation, bell recoil) and authored recovery durations (§16–21, e.g. Chain Pounce miss 1.15 s; Severed Rule 1.28 s; Orchard Charge into tree 1.65 s).
- Working when: hitbox-overlay capture shows the punish window ≥ the authored duration and the boss's next tell never starts inside it (AP-01, AP-09 tests).

## P-04 Tells
**Statement.** A tell is a unique anticipation silhouette plus at least one non-visual channel; delay lives in the body, and two attacks that look alike at tell time must be the same attack.
- Drawn from: Dark Souls III (D-06 Dancer: read the animation, not the rhythm), Elden Ring (D-13 raise-then-hold), Furi (D-24 one cue per rule), Nine Sols (D-29 the uppercut variants with no visual distinction are the failure case), The Binding of Isaac (D-20/D-21 shadow + grunt).
- Evidence: official (Thoa: legible attacks and feedback are the key); secondary for specifics.
- BELLWROUGHT translation: §11.8 four-beat readability from the gameplay camera; §15.3 telegraph fields (audio, VFX, floor, camera, accessibility cue); §17.5/§17.7 authored branch cues (single vs double tap; shoulder/sash position); §16.5 distinct two-click collar cue for Rake–Bite Delay.
- Working when: a blind tester can name the incoming attack from a paused frame at tell end (critic categories 9 and 19).

## P-05 Guard-counter logic
**Statement.** Blocking is not the end of an exchange; a block earns a specific, costly counter (guard counter / shove) whose reward is stance damage, and the boss's own guard obeys the same visible rules.
- Drawn from: Elden Ring (official: guard counter = heavy after a block; breaks stance; 1.09 sped guard counters for many weapon classes), Hades (D-33 Theseus's frontal shield defeated by geometry/positioning), Furi (D-25 boss parries answered by a quick-then-delayed parry pair).
- Evidence: official text (Elden Ring guide + patch), secondary for Hades/Furi.
- BELLWROUGHT translation: §17.4–17.5 Avel's explicit guard meter (light spam inefficient; heavy/charged/shove/guard counter deal high guard damage; Measured Rebuttal only after an actual blocked hit); §19.6 Pell's directional Shield Procession (shove, charge, or flank); §21.5 Royal Guard and §21.9 Last Guard.
- Working when: the guard-state log shows every boss counter followed a real blocked hit (never future input); all three weapons have a guard-meter answer (§17.10).

## P-06 Stance / Break
**Statement.** A separate posture resource, filled by precise play (perfect guards, punishes, weak points), converts into a bounded bonus-damage window with a readable "broken" pose — not a cinematic execution and not a second health bar.
- Drawn from: Elden Ring (official: stance break exposes a critical; jumping attacks add stance damage), Dark Souls III (D-01 poise break → brief extra damage, no riposte; D-10 Malenia low poise), Titan Souls (D-31/D-32 a single bright weak spot with a thin window), Curse of the Dead Gods (official: parry staggers and weakens defence).
- Evidence: official + secondary.
- BELLWROUGHT translation: §15.7 Break (1–2 Breaks per competent clear); §16.8 (2.4 s, forelegs buckle, head/shoulder 1.15× for 1.4 s); §17.8 (2.2 s, one knee); §18.8 (3.0 s); §20.10 (2.35 s, torso seam 1.2×); §21.4 Break per phase; §20.4 glass armor is Break-like, not a health bar.
- Working when: Break count per clear lands in the §15.7 band across all three weapons; critic category 17 ≥ 8.0.

## P-07 Duel pacing
**Statement.** A boss fight breathes: pressure phrases end in resets; no phase runs past its welcome; the final phase gets simpler and more intimate, not noisier.
- Drawn from: Furi (D-25 The Edge; official: duels as choreography, comeback by beating a phase), Hades (official: a boss lost a phase for pacing), Elden Ring (D-08 combo enders as resets), Dark Souls III (D-06 3/4 tempo).
- Evidence: official + secondary.
- BELLWROUGHT translation: §15.1 (no phase > 2.5 min; first clear 3–7 min); §15.2 "pressure reset" via honest recoveries and anti-repeat groups; §21.9 Phase Three is "short, intimate, fair"; §21.8 strips music and effects.
- Working when: telemetry of phrase length vs neutral time per phase; no phase exceeds the cap in a competent capture.

## P-08 Challenge vs input-reading
**Statement.** A boss may read the *world* (distance, angle, a heal animation that has begun, what the player actually did) but never the *future* (queued input, a dodge in progress, a reaction to its own tell). The perception of input reading is itself player harm.
- Drawn from: Elden Ring (D-38 animation-reading debate; D-08 dagger-on-heal), Dark Souls III (D-07 charge-on-heal), Hades (official: hitbox and telegraph fixes as fairness tuning).
- Evidence: official for tuning; secondary/inference for the mechanism.
- BELLWROUGHT translation: §15.4 permitted/forbidden inputs list; §16.5 Shoulder Rush and §17.7 Measure the Healer select only after the heal animation has visibly begun and keep ordinary wind-up; §17.9 deterministic audit mode with randomized input playback.
- Working when: the audit asserts zero branch changes after tell start except damage/Break/death/invalid path; blind testers do not report "it reacts to my button".

## P-09 Fixed-room readability
**Statement.** The room is the diagram: fixed framing, a clear floor, a visible perimeter, and hand-authored geometry so that every danger shape is legible against it.
- Drawn from: Enter the Gungeon (official: rooms hand-designed because it was fairer; D-16), The Binding of Isaac (official: Zelda dungeon skeleton; D-21 door-origin attacks), Hades (D-33 pillars as tactical cover), Titan Souls (D-31 arena as the puzzle).
- Evidence: official + secondary.
- BELLWROUGHT translation: §11.7 arenas as combat diagrams (safe centre, perimeter, visual north, hazard anchors, deterministic capture positions); §11.1 fixed elevated camera, no continuous rotation; §11.3 occlusion budget ≤ 0.25 s; §18.3 shrine trees with a tactical purpose.
- Working when: occlusion metrics (§11.3) stay under budget across the §15.10 arena-edge matrix; critic categories 4–6 and 25 pass.

## P-10 Dodge invulnerability
**Statement.** The dodge has an authored invulnerable front and a vulnerable back; every "dodgeable" boss attack is verified against that window, and the player can see the window in practice.
- Drawn from: Enter the Gungeon (D-37: ~0.7 s roll, first half invulnerable; official: dodge roll inspired by Souls i-frames), Dark Souls III (D-37: 12 i-frames / 0.4 s standard roll), Elden Ring (official: i-frames avoid damage completely), Curse of the Dead Gods (official: perfect dodge refunds stamina).
- Evidence: official + secondary numbers.
- BELLWROUGHT translation: §14.5 dodge i-frame visualisation; §16.5 Chain Pounce and Collar Toll are explicitly "dodge through"; §20.6 Psalm Rings "dodge through one". The invulnerable fraction must be a data field; the pattern matrix proposes ranges.
- Working when: automated tests fire each dodgeable attack against a scripted dodge at the authored window and assert no damage; post-hit protection covers ring/lane pairs (§16.5).

## P-11 Projectile silhouettes
**Statement.** Every projectile family has a bright core, a dark edge, stable speed, a collision smaller than its art, and a shape that differs from every other hostile family.
- Drawn from: Enter the Gungeon (D-16, D-18 distinct sprite per weapon), The Binding of Isaac (D-22 colour-banded families — a colour-only grammar BELLWROUGHT avoids), Hades (D-34 skull cast with slight tracking), Nine Sols (D-29 red-glow grammar — not adopted).
- Evidence: secondary.
- BELLWROUGHT translation: §15.9 rules; §16.7 shard lanes at a different height/colour language from floor rings; §20.6 "no pattern depends on colour alone"; §11.6 pair colour with silhouette, motion, sound, floor shape.
- Working when: reduced-flash and colour-blind modes preserve identification (§20.11); collision-vs-art frame test passes.

## P-12 Safe gaps
**Statement.** Every pattern has a stable, visible solution: a gap the player can walk through, a corridor that is always valid, or a ring that can be dodged through — and the pattern ends with a melee re-entry.
- Drawn from: Enter the Gungeon (D-16 walk through gaps; D-18 safe circles; D-19 roll-through), Hades (D-34 marked area), The Binding of Isaac (D-22 staged density).
- Evidence: secondary.
- BELLWROUGHT translation: §20.6 Sixfold Fan gap aligned with the mirror frame; §20.9 Shattered Litany fixed central corridor ("the safe route is always valid"); §21.7 Six Fragments stable gaps and high-contrast gap edges; §15.9 "every projectile phase creates a melee re-entry opportunity".
- Working when: a solver script proves a zero-damage path exists for every pattern from every legal player position; AP-11/AP-12 tests.

## P-13 Fast retry
**Statement.** Death costs the attempt, not the player's time: retry is faster than the attempt it replaces, and the loop from death to control is measured.
- Drawn from: Hades (official: taking the pain out of dying was an explicit early goal), Enter the Gungeon (official: designed for players who seek challenge; immediate restarts), Furi (official: phase practice for the phase that costs most), Titan Souls (D-31 run-back added meaning to death — noted and *rejected* for BELLWROUGHT by §3).
- Evidence: official.
- BELLWROUGHT translation: §2.4 death-to-control < 5 s; hub-to-boss < 12 s; §3 no corpse run; §14.3 no long walk or repeated cutscene; §15.11 practice restarts within three seconds; §15.8 transitions skippable after first view.
- Working when: automated timing of death → control on the target machine; critic category 34.

## P-14 Boss-only product structure
**Statement.** A product made almost entirely of bosses is legitimate when each boss is a complete idea and the surrounding structure (hub, practice, gauntlet) is thin and fast.
- Drawn from: Furi (official: focus on one precise thing; no upgrades, no items, just you and the boss), Titan Souls (official: one mechanic explored across a handful of titans), Hades (D-36 phase-count discipline).
- Evidence: official.
- BELLWROUGHT translation: §2.1 product shape (one hub, three weapons, six bosses, practice, gauntlet); §3 scope protection; §15.2 identity from what a boss emphasises and omits.
- Working when: no work item exists outside the §2.1 list before the release gates pass.

## P-15 Phase practice
**Statement.** Players should be able to rehearse the exact phase that beats them, with standardised resources and a sub-three-second restart, without polluting the real records.
- Drawn from: Furi (official: skip or lock a phase; used to practise the phases that cost most), Hades (official: God Mode as a resilience ramp; Pact of Punishment as authored modifiers).
- Evidence: official.
- BELLWROUGHT translation: §15.11 Practice Phase and Rehearsal mode (−25% damage, optional phase checkpoint, honest labelling, no mocking); §14.5 Practice Effigy; §14.6 separate practice records.
- Working when: any phase can be launched from the hub interface with standardised resources and its result is logged separately.

## P-16 Deflection readability
**Statement.** Fast deflect-based exchanges stay understandable only when the deflectable/undeflectable distinction is carried by body, sound, and floor — not by a single colour — and when the deflect itself has a clear, consistent flash and sound.
- Drawn from: Nine Sols (D-29 crimson grammar; official: five years iterating close-range deflection), Furi (D-24 white flash vs pink glow), Curse of the Dead Gods (official: tap the parry as the strike lands; stagger reward).
- Evidence: official for intent; secondary for cue detail.
- BELLWROUGHT translation: §11.6 hostile categories never rely on colour alone; undeflectable attacks use the broken-ring floor cue plus a distinct body lift (§16.5 Chain Pounce, §17.7 Severed Rule, §21.5 King's Weight); player perfect-guard flash is pale cyan-white (§11.5); §15.3 Deflectable / Perfect-guard flags are data.
- Working when: reduced-flash mode keeps identification; blind tester states the rule for undeflectables after one Morrowfang clear.

## P-17 Constrained scope
**Statement.** Constraint is the product: fewer, deeper fights beat breadth, and every feature must justify itself against the boss-quality bar.
- Drawn from: Titan Souls (official: one hit, one arrow, behaviour as health), Furi (official: one precise thing), Enter the Gungeon (official: hand-made rooms over pure procedural).
- Evidence: official.
- BELLWROUGHT translation: §3 scope list; §2.5 "tech demo" definition; §22 stretch gate for the seventh boss.
- Working when: the task ledger has no items outside §2.1/§22 gates.

## P-18 Input buffering
**Statement.** Buffering is a per-action data value tuned after the fights exist; a buffered input must never be consumed by a transition, and the boss may never read it.
- Drawn from: Hades (official: buffering improved per weapon post-launch; dash between strikes enabled; dash position bug fixed), Furi (official: release-to-dash felt laggy to some despite working as designed — buffering feel is perception-critical).
- Evidence: official.
- BELLWROUGHT translation: §15.8 transitions must not consume a buffered action; §15.4 bosses may not inspect queued input; §12 controls contract (buffer windows per action as data); critic category 1 neutral input response ≥ 8.8.
- Working when: input-log replay shows every buffered action resolves at the earliest legal frame; no buffered action is dropped across a phase transition.

## P-19 Hub-to-combat flow
**Statement.** The hub exists to frame the next fight and reflect progress; the path from hub to first boss tell is short, skippable, and consistent.
- Drawn from: Hades (official: narrative rewards on return make death worth it; House of Hades as hub), Furi (official: long walks between fights kept as a deliberate, controversial choice — BELLWROUGHT rejects that choice per §14.3), The Binding of Isaac (official: Zelda-style room skeleton, minimal traversal between decisions).
- Evidence: official.
- BELLWROUGHT translation: §14.3 boss doors, no long walk; §14.4 hub evolution after each boss (bell fragment, music layer, inlay colour, relic, inscription); §2.4 hub-to-boss < 12 s; §11.2 ArenaIntro camera mode.
- Working when: hub → first tell timing measured under 12 s for every door; hub evolution assets present after each clear.

---

## Anti-copy boundary attached to every principle (§4.2)
- No traced meshes, silhouettes, animations, arena layouts, UI, or attack sequences from any reference.
- No copied cue grammar: no white-flash parry cue, no red/pink/crimson body glow for unblockables, no Sekiro-style kanji/perilous mark, no hologram range zones, no crosshair reticles, no Gungeon safe-circle rings.
- No copied names, lines, music motifs, or lore terms. No "bell" references that echo a specific reference boss.
- Principles are transferable; their *expressions* in BELLWROUGHT are the spec's own (broken-ring floor cue, collar clicks, sash/shoulder branch cues, mirror-transit light path, Commit Token handoff cue).
