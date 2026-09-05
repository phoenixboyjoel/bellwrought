# BELLWROUGHT — ANTI-PATTERN REGISTER (Wave A / Agent A1)

Covers every item in spec §4.1 (lines ~250–271) in the spec's order. For each: definition; a real example from a reference (cited to `Docs/RESEARCH_DOSSIER.md` entry D-xx, or marked INFERENCE when A1 could not source a specific documented case); why it fails the player; the BELLWROUGHT rule that prevents it (spec §); how QA detects it (a test or capture check). Access date for sources: 2026-09-04.

Detection tooling assumed from the spec: attack data assets (§15.3), branch-selection log (§15.4), deterministic audit mode with input playback (§17.9), hitbox/root-motion overlays and multi-angle capture (§11.8), occlusion metrics (§11.3), arena-edge matrix (§15.10), token log (§19.11), boss completion gate (§15.12).

---

### AP-01 Animation cancelling to punish player input
- Definition: the boss aborts its current animation (usually recovery) because the player pressed something, so the punish the player earned evaporates.
- Reference example: Dark Souls III Champion Gundyr is documented as breaking off his combo to charge when the player heals (D-07, secondary). The heal case is the *fair* edge of this pattern because the heal animation is long and visible; cancelling recovery because a heavy started would be the unfair form (no documented reference case found — INFERENCE).
- Why it fails: the player's model "recovery = safe" is broken retroactively; learning becomes impossible because the same animation has two outcomes.
- BELLWROUGHT rule: §15.4 "cancel recovery because the player began a heavy" is forbidden; §15.6 punish window may not end before the visible recovery ends; §16.7 First Toll Frenzy "cannot cancel into a random pounce".
- QA detection: audit-mode replay (§17.9) plays a scripted heavy at recovery+0.05 s for every attack; assert boss state machine stays in Recovery for the authored duration (allowed exits: damage stagger, Break, death). Log any `Recovery → Attack` transition shorter than the asset's Recovery duration as P1.

### AP-02 Attacks that begin offscreen without warning
- Definition: an active hitbox enters the playfield from outside the readable frame with no prior on-screen cue.
- Reference example: Enter the Gungeon's Gatling Gull jumps off-screen but its missile barrage is pre-marked by floor crosshairs (D-15) — the *mitigated* form. Isaac's Mom stomps from above with a growing shadow and grunt (D-21) — mitigated. Isaac's Delirium teleporting onto the player is the documented *unmitigated* failure (D-23).
- Why it fails: the player cannot act on information they never had; death reads as random.
- BELLWROUGHT rule: §15.9 no projectile originates invisibly offscreen; §17.5 Falling Balance "no attack from behind camera"; §20.6 Sixfold Fan "no fan from offscreen"; §20.7 destination mirror lights ≥ 0.35 s before arrival; §19.3 offscreen indicator plus cue if a duo boss exits frame; §11.2 offscreen boss indicators.
- QA detection: for every hitbox activation, test asserts the attack's `tell start` occurred while the boss (or the authored floor cue) was inside the camera's safe frame; capture check: pause at tell start from the gameplay camera and confirm the origin is visible. §19.11 "offscreen high-pressure attack rate is zero" is measured from the token log + camera frustum test.

### AP-03 Delayed attacks with no readable body cue
- Definition: a hold between wind-up and strike whose length is not carried by any visible body motion, so the player can only guess.
- Reference example: Dark Souls III Dancer's third slash delay and variable-length blade dance (D-06); Nine Sols Eigong's two Rising Uppercut variants reported as visually indistinguishable until resolved (D-29). Contrast: Elden Ring Margit's leaping stab, whose delay is the visible hang (D-08).
- Why it fails: the delay stops being a skill test and becomes a coin flip; panic-rolling is punished without teaching the alternative.
- BELLWROUGHT rule: §17.5 Third Measure delay fixed per branch asset with two distinct cues ("not hidden random delay inside one animation"); §17.7 Broken Measure "do not create an imperceptible coin flip"; §21.5 Crown Sequence delay communicated by mantle settling; §21.9 Human Error "not randomized per frame".
- QA detection: attack-asset lint: any `Wind-up` with a random range must reference a distinct Audio/VFX/Floor cue per branch; blind-tester frame test: pause at tell end, tester names the branch; ≥ 90% correct or fail. Capture from side ortho camera to confirm a posture difference exists between branches (§11.8).

### AP-04 Tracking that continues through active frames
- Definition: the hitbox rotates or translates toward the player after the strike has begun, so a correct dodge is followed.
- Reference example: Dark Souls III Champion Gundyr's kick described as having very unforgiving tracking (D-07, secondary); Enter the Gungeon Beholster's beam rotates through its active window *by design* but slowly enough to outrun (D-16) — the acceptable "explicit sweep" exception.
- Why it fails: the dodge stops being an answer; the player is punished for reading the tell correctly.
- BELLWROUGHT rule: §15.5 three-stage tracking with little or no correction in Active unless the attack is explicitly a sweep; §15.4 "rotate an active hitbox to follow a successful dodge" forbidden; §16.5 Chain Pounce "no midair homing", direction locks 0.15 s before launch; §17.5 Red Line Thrust direction locks before travel; §18.5 Orchard Charge steering minimal after 30%.
- QA detection: root-motion trajectory overlay (§11.8) recorded per attack; automated test moves the target laterally at active start and asserts the hit volume's world transform delta stays within the asset's authored correction cap (0 for non-sweeps). Log yaw rate per frame during Active.

### AP-05 Giant effects hiding the hitbox
- Definition: VFX volume, bloom, or debris is much larger than (or occludes) the actual damaging volume, so the player cannot tell where danger is.
- Reference example: INFERENCE — no reference in this set documents a specific case in text; Elden Ring Fire Giant's fire pools and Hush's dense multi-colour barrages (D-14, D-22) are the nearest risk zones; §15.9's "collision slightly smaller than art" rule exists precisely for this.
- Why it fails: the player either over-dodges (wastes stamina) or is hit by an unseen edge; both feel arbitrary.
- BELLWROUGHT rule: §11.4 avoid bloom hiding weapon contact and particle clouds used to hide weak animation; §15.9 bright core/dark edge, collision smaller than art; §18.5 tree debris cannot hit after a successful dodge; §18.7 trailing roots are visual, not repeated damage; §21.7 no damage from decorative sparks.
- QA detection: hitbox overlay capture for every attack (§15.12); automated check that every hostile collider's bounds ⊆ its visual bounds (with tolerance) and that no VFX-only object carries a damage component; luminance test at contact frame (contact silhouette must remain visible under effects).

### AP-06 Multi-hit attacks with one visual contact
- Definition: a single visible strike deals several damage events (or one contact event hits repeatedly).
- Reference example: Elden Ring Malenia's Waterfowl Dance is the community's canonical case of hits that are hard to see individually (D-10); Isaac's Monstro landing burst is the mitigated form (one landing, one visible burst) (D-20).
- Why it fails: damage taken does not match damage seen; guard/stamina calculations fail; the player cannot learn per-hit answers.
- BELLWROUGHT rule: §16.5 Chain Pounce landing has one damage event and no invisible second shockwave; §16.9 Glaive "broad sweep must not multi-hit body hurtboxes"; §19.5 Veil Pair post-hit protection; §21.7 Returning Toll each direction hits once with post-hit protection; §17.5 Measured Rebuttal cannot chain from one blocked multi-hit event.
- QA detection: damage-event log per attack; assert `damage events ≤ authored Active hit windows` and that each event has a distinct visual contact frame in capture; post-hit protection timer asserted between paired volumes (rings, lanes, out/return).

### AP-07 Lingering hitboxes after animation ends
- Definition: a damaging volume stays active after the weapon has visibly stopped or the effect has faded.
- Reference example: Nine Sols community guidance warns that attaching a talisman during Eigong's Crimson Talisman can collide with a lingering hitbox (D-29 source, secondary); Dark Souls III Abyss Watchers' fire trails persisting after the dash (D-03) — persistent by design and visible, i.e. acceptable *only because* the trail is drawn.
- Why it fails: the player is hurt by nothing they can see; punish windows become traps.
- BELLWROUGHT rule: §15.4 "damage outside visible contact" forbidden; §19.5 Ember Edge flame expires after the attack; §16.7 Broken Toll lanes have visible extent; §15.3 Active hit windows are explicit data.
- QA detection: automated test asserts every hit volume deactivates at or before the clip's authored Active end and never later than the visual (VFX lifetime ≥ collider lifetime); hitbox overlay capture reviewed at recovery start for every attack.

### AP-08 Bosses standing idle for long periods
- Definition: the boss does nothing readable for long stretches, wasting the player's time and breaking pacing.
- Reference example: Enter the Gungeon High Priest's invulnerable wave phase (D-17) and Hades Bone Hydra's invincible head-spawn gating (D-35) are the "idle by design" cases; Curse of the Dead Gods' Eagle avatar heal is idle *with a decision* (interruptible) (D-28).
- Why it fails: neutral time without a decision is dead time; the fight's rhythm collapses.
- BELLWROUGHT rule: §15.2 anti-retreat and anti-hugging tools; §16.5 Collar Toll exists to stop passive distance play; §21.5 Royal Guard and §21.9 Last Guard are bounded (guard lowers after 0.9 s); §17.5 Avel cannot remain in guard indefinitely; §15.1 no phase > 2.5 min.
- QA detection: telemetry: max continuous `Neutral/Idle` duration per boss per attempt; fail if > 2.5 s outside authored transitions/Breaks. Capture review of the longest idle in each run.

### AP-09 Bosses chaining without recovery because a random selector allowed it
- Definition: the attack selector strings attacks back-to-back with no recovery because nothing in the data prevents it.
- Reference example: Dark Souls III Champion Gundyr's six-hit chains (D-07) are authored chains; the failure form is unauthored. Elden Ring Godskin Duo's two independent selectors producing continuous pressure (D-12) is the duo version.
- Why it fails: the player never gets the earned punish; difficulty comes from selector luck, not design.
- BELLWROUGHT rule: §15.3 Cooldown and Anti-repeat group fields; §16.5 Dragging Circle cannot repeat consecutively; §16.7 Twin Pounce never followed immediately by Shoulder Rush; §17.7 Silent Thrust cannot follow Heel of Judgment without neutral reset; §18.5 Orchard Charge never chains into another charge; §18.7 Bellroot Eruption not combined with Orchard Charge without safety delay; all culmination sequences are finite.
- QA detection: selector fuzz test: run the boss AI against a passive dummy for N minutes with a seeded RNG; assert every `Attack → Attack` transition passed through a Recovery ≥ asset value and honoured Cooldown/Anti-repeat; log violations with seed for replay.

### AP-10 Duo fights where both bosses commit lethal melee simultaneously
- Definition: two bosses' high-damage active windows overlap in time and space.
- Reference example: Elden Ring Godskin Duo (D-12); Hades Theseus and Asterius, where guides warn that standing between them turns two readable attacks into chaos (D-33).
- Why it fails: no single defensive action answers two lethal windows; the player is punished for a position that was safe against either alone.
- BELLWROUGHT rule: §19.4 Commit Token (only one holds a full melee sequence; no two high-damage active windows overlap; token bounce ≥ 1.2 s; support cannot coincide with the primary's most demanding delayed attack without an authored safe pattern; Broken partner grace 0.55 s); §19.7 Passing Wake "Pell does not attack during Orra's active frame"; §19.9 support actions resolve after the primary attack.
- QA detection: token log (§19.11) + per-boss Active-window timeline; assert zero frames where both bosses have a high-damage Active flag; fuzz with seeded RNG; fail on any overlap.

### AP-11 Unavoidable projectile plus melee overlaps
- Definition: a projectile/floor pattern and a melee active window coincide such that no legal player position or action avoids both.
- Reference example: Hades Theseus's spear thrown while Asterius charges (D-33, secondary description of compounding threats); Hush's staged density (D-22) as the pure-projectile risk.
- Why it fails: the pattern has no solution; the player's correct read still fails.
- BELLWROUGHT rule: §15.9 every projectile phase creates a melee re-entry; §20.6 Litany Cut has no simultaneous hidden shard; Rosary Orbit forbids Censer of Glass; §20.9 Glass Rain never combines with White Line; §21.5 Fragment Call ring crosses while Odran stays neutral, "no melee overlap that eliminates all solutions"; §19.9 one active ring max.
- QA detection: solver script: for each combination the selector can produce, sample the player's legal positions/actions at pattern start and prove at least one zero-damage path exists; assert the combinations forbidden by spec never appear in the selector log.

### AP-12 Full-arena attacks without reliable answer
- Definition: an attack covering the whole floor whose only answer is luck, an item, or a mechanic not taught.
- Reference example: Enter the Gungeon Wallmonger's room-width line, answered only by roll-through or a Blank (D-19); Nine Sols Eigong's screen-wide slashes (D-29); Dragun's room-fill with safe circles (D-18) is the mitigated form.
- Why it fails: a room-scale threat with an untaught answer reads as a scripted death.
- BELLWROUGHT rule: §16.5 Collar Toll ring is dodgeable through and does not double-hit; §18.5 Twin Stomp ridges stop after 5 m with gaps ("no full-arena ring"); §21.7 Six Fragments have stable gaps and a high-contrast mode; §21.9 The Last Toll has dodge, Vigil Art, or positional answers and "used once".
- QA detection: for each arena-scale attack, run the §15.10 edge matrix (player at every cardinal edge and corners) and assert an authored answer succeeds from each; capture each success from the gameplay camera.

### AP-13 Camera clipping into large bodies
- Definition: the camera enters or is occluded by the boss's mesh (or arena geometry), hiding the player or the attack origin.
- Reference example: Dark Souls III Nameless King Phase 1, documented camera/lock-on trouble against the flying mount (D-05); Elden Ring Fire Giant large-body complaints (D-14, INFERENCE — not confirmed in text).
- Why it fails: the game stops delivering information; skill cannot be applied.
- BELLWROUGHT rule: §11.3 occlusion tools and the 0.25 s obstruction budget; §18.3 camera cannot enter antlers or torso, lock point never snaps to crown tip; §18.9 camera never enters body or crown; §19.3 max zoom cap and offscreen indicator; §20.11 no zoom pumping.
- QA detection: automated occlusion metrics per §11.3 (time player obscured, time boss core obscured, lock lost to geometry, camera collision duration, zoom oscillation) over the §15.10 edge matrix; fail on any single event > 0.25 s; camera critic rescoring after each fix.

### AP-14 Invulnerability phases that waste time
- Definition: the boss cannot be damaged for a stretch that adds no decision.
- Reference example: Hades Bone Hydra's temporarily invincible main head while smaller heads live (D-35); Enter the Gungeon High Priest's invulnerable wave phase (D-17) and Dragun Phase 2 (D-18).
- Why it fails: the player's mastery is paused; retries lengthen without learning.
- BELLWROUGHT rule: §15.8 transitions 2–7 s, skippable after first view; §18.4 leg armor is not separate mandatory health; §19.10 survivor invulnerable only during the 3–4 s grief transition; §20.4 glass armor is not a second full health bar; §21.7 Six Fragments keeps Odran at center and hittable after lane three.
- QA detection: telemetry: total boss-invulnerable seconds per attempt (excluding first-view transitions); fail if > 10 s per fight or if any invulnerable window lacks an authored transition ID. Capture each invulnerable window and confirm it is a transition.

### AP-15 Health inflation substituting for depth
- Definition: the boss is made harder by raising HP rather than by adding readable behaviour.
- Reference example: Isaac's Hush regenerates health if the player stalls (D-22, Repentance rule) and Hades' final boss regenerates a full bar once (D-34) — both add time; Elden Ring Godskin Duo's resurrection (D-12) is a health-inflation mechanic.
- Why it fails: repetition without new information; the clear feels like endurance, not mastery.
- BELLWROUGHT rule: §15.1 no boss is a health sponge; §15.7 HP bands tuned to actual damage/uptime; §15.8 phases must add or transform behaviour; §19.10 survivor heals ≤ 12%; §21.4 one bar with notches, phase HP fixed (760/820/580).
- QA detection: balance telemetry: time-to-kill per phase across all three weapons at competent play vs §15.1 targets; any tuning commit that changes HP by > 10% without a behaviour change must be flagged in `Docs/BALANCE.md` review.

### AP-16 Phase changes that simply speed every animation up
- Definition: the "new phase" is the same move set with a global time-scale multiplier.
- Reference example: Isaac's Delirium accelerates as it is damaged (D-23); positive counter-examples: Iudex Gundyr's Pus of Man (D-02), Godrick's dragon arm (D-13), Margit's hammer (D-09), Abyss Watchers' fire trails (D-03).
- Why it fails: tells authored for one speed become unreadable at another; the player loses the learning they earned.
- BELLWROUGHT rule: §15.8 "a phase is not the same moves 20% faster"; §15.4 "accelerate an animation without preserving tell readability" forbidden; §16.6 "do not simply speed every animation"; §11.8 "do not simply slow all animations" (the inverse).
- QA detection: asset lint: any phase-2 attack that shares a clip with phase-1 must differ in at least one of {hit volumes, movement curve, added cue, follow-up rule} or be a shared attack with identical timing; assert per-clip playback speed == 1.0 in the boss animator except authored, cue-preserving exceptions listed in the boss's data.

### AP-17 Scripted misses or rubber-banding
- Definition: the boss is scripted to miss/hit regardless of geometry, or its speed/position is corrected to keep pace with the player.
- Reference example: Isaac's Delirium teleporting into the player mid-targeting (D-23) is the "unavoidable hit" side; INFERENCE for scripted misses — no reference in the set documents one in text.
- Why it fails: outcomes are decoupled from player action in both directions; trust in contact dies.
- BELLWROUGHT rule: §15.4 no invisible teleport, no damage outside visible contact; §15.10 fallback to an in-place punish rather than teleporting through geometry; §21.9 The Last Toll "no scripted forced victory"; §16.5 Pounce slide ≤ 0.5 m after contact.
- QA detection: contact-truth test: for every damage event, assert the player's collider intersected the hit volume in the same frame (no distance/heuristic damage); for every miss, assert no intersection occurred; position-teleport detector flags any boss displacement > authored root motion per frame outside transitions.

### AP-18 Readable attacks made unfair by floor effects or post-processing
- Definition: fog, bloom, floor VFX, colour grading, or darkness lowers the contrast of a tell that would otherwise be readable.
- Reference example: Enter the Gungeon High Priest darkens the room during waves (D-17); Curse of the Dead Gods makes darkness a *mechanic* by raising damage taken in the dark (official, D-27/28 source) — a deliberate, communicated version; Nine Sols Lady Ethereal's per-phase hue shift (D-30) as a staging risk.
- Why it fails: the tell exists in the data but not on the screen.
- BELLWROUGHT rule: §11.4 avoid bloom hiding contact, overdraw-heavy fog, black silhouettes on black floors; §11.6 never colour alone; §19.6 Mourning Smoke lowers visibility only mildly and never hides silhouettes/floor cues; §20.11 reduced-flash mode preserves information; §15.12 "audio and VFX do not hide tells".
- QA detection: automated contrast probe: at each tell frame, measure luminance/edge contrast between the boss core silhouette and the floor under all arena lighting states and accessibility modes; fail below a threshold set by the camera critic; capture in reduced-flash mode for every attack.

### AP-19 Tutorial prompts covering combat
- Definition: UI text or prompts appear over the combat space during play, hiding tells or the player.
- Reference example: INFERENCE — no reference in this set is documented in text as doing this; Furi's approach of teaching through the first boss's cues (D-24) and Hades' patch-tuned telegraphs (D-36) are the positive models.
- Why it fails: the prompt competes with the tell; the player reads text instead of the body.
- BELLWROUGHT rule: §23 front-end/tutorial contract (teaching through Morrowfang §16.1 and the Practice Effigy §14.5, not overlays); §11.2 each camera mode owns UI visibility and screen-space safe regions.
- QA detection: UI-overlap test: during any boss `Attack` state, assert no tutorial/prompt widget rect intersects the combat safe region; capture the first blind attempt and review for any text over the arena.

### AP-20 Retries that take longer than attempts
- Definition: the time from death to regaining control (plus any walk or unskippable scene) exceeds the typical attempt length.
- Reference example: Titan Souls deliberately made the player run back after death (D-31 source, official intent) — accepted there, rejected here; Furi kept long walks between fights as a deliberate controversial choice (official, D-24 source); Hades made removing the pain of dying an explicit goal (official, P-13).
- Why it fails: the learning loop is throttled; frustration accrues in the walk, not the fight.
- BELLWROUGHT rule: §2.4 death-to-control < 5 s and hub-to-boss < 12 s; §3 no corpse run; §14.3 no long walk or repeated cutscene between attempts; §15.8 transitions skippable after first view; §15.11 practice restarts within three seconds.
- QA detection: automated stopwatch from death event to first accepted movement input on the target machine, per boss, per mode; fail at ≥ 5.0 s; compare with median attempt length from telemetry and flag any boss where retry > 10% of median attempt.

---

## Coverage check against spec §4.1
| Spec item | Register ID |
|---|---|
| animation canceling to punish player input | AP-01 |
| attacks that begin offscreen without warning | AP-02 |
| delayed attacks with no readable body cue | AP-03 |
| tracking that continues through active frames | AP-04 |
| giant effects hiding the hitbox | AP-05 |
| multi-hit attacks with one visual contact | AP-06 |
| lingering hitboxes after animation ends | AP-07 |
| bosses standing idle for long periods | AP-08 |
| chaining without recovery because a random selector allowed it | AP-09 |
| duo fights where both bosses commit lethal melee simultaneously | AP-10 |
| unavoidable projectile plus melee overlaps | AP-11 |
| full-arena attacks without reliable answer | AP-12 |
| camera clipping into large bodies | AP-13 |
| invulnerability phases that waste time | AP-14 |
| health inflation substituting for depth | AP-15 |
| phase changes that simply speed every animation up | AP-16 |
| scripted misses or rubber-banding | AP-17 |
| readable attacks made unfair by floor effects or post-processing | AP-18 |
| tutorial prompts covering combat | AP-19 |
| retries that take longer than attempts | AP-20 |

Items whose reference example is INFERENCE (no documented text case found in this pass): AP-05, AP-17 (scripted-miss half), AP-19. These should be confirmed or replaced with footage evidence in revision 2.
