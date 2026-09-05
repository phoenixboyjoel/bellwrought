# BELLWROUGHT — RESEARCH DOSSIER (Wave A / Agent A1)

Project code: BELLW. Spec: `Docs/MASTER_PROMPT.txt` §4, §4.1, §4.2.
Author: A1 (Genre and Boss-Design Researcher). Access date for every source: **2026-09-04**.

## 0. Method and limits (read first)

- This pass is **text research only**. A1 fetched official developer/publisher/platform text where it exists and used wikis/guides as **secondary** hypotheses. **A1 did not review any video footage in this pass.** No entry below is classified as "direct footage". Footage checks are listed as open work in `Docs/WaveA/A1_genre_boss_design_report.md`.
- Observation classes used: **OFFICIAL TEXT** (developer, publisher, platform, official patch notes); **SECONDARY DOCUMENTATION** (community wiki or guide text; treated as a hypothesis until footage or official text confirms it); **INFERENCE** (A1's reasoning from the above).
- Confidence: **high** = official text, or secondary text corroborated by a second independent source; **medium** = one secondary source that is internally consistent with official mechanics; **low** = single uncorroborated snippet, or a community claim about intent.
- Fandom-hosted wikis (Hades, Furi, Titan Souls, Curse of the Dead Gods, Nine Sols on Fandom) returned HTTP 402 to the fetch tool and were replaced with wiki.gg, official pages, developer blogs, and named guides. Steam Community guides returned HTTP 429 and were not used. `titansouls.com` and `ninesols.com` are domain-sale pages, not official, and are **not** cited anywhere.
- Every entry names the BELLWROUGHT boss or system it informs, using the spec's section numbers (§16 Morrowfang, §17 Avel, §18 Behemoth, §19 Orra and Pell, §20 Veyr, §21 Odran, §15 universal contract, §11 camera/visuals, §14 hub).
- Reference material is research-only (§4.2). Nothing in this dossier is a permission to trace, copy, or quote in-game.

Count: **38 entries**; 34 are specific boss fights or boss phases (D-01…D-25, D-27…D-35), 4 are mechanic/structure observations the spec explicitly asked to be studied (D-26, D-36, D-37, D-38).

---

## 1. Dark Souls III (FromSoftware / Bandai Namco)

Official page verified: https://www.bandainamcoent.com/games/dark-souls-iii (OFFICIAL TEXT; describes sword-action combat and an unrelenting challenge; no per-boss text). Boss detail below is SECONDARY (Fextralife wiki) unless stated.

#### D-01 — Iudex Gundyr, Phase 1 (halberd)
- Combat lesson: the first boss teaches commitment by giving its biggest sweep a visible delay between arm-raise and strike, a long-range jump attack that is provoked by distance, and a grab that punishes hugging. Poise-breaking him grants a short bonus-damage window rather than a cinematic riposte.
- Visual/readability lesson: the raised-arm hold is the readable beat; the player learns to wait for the swing rather than the raise.
- Must NOT copy: the halberd silhouette, the wake-up thrust opener, the arena-gate staging.
- BELLWROUGHT translation: §16 Morrowfang is the Golden Boss with the same teaching burden (commit, dodge, guard vs perfect guard, punish a missed lunge). §16.8 Break as a 2.4 s bonus-damage window with no critical teleport matches the "bonus damage, no riposte" model and should stay that way.
- Source: https://darksouls3.wiki.fextralife.com/Iudex+Gundyr (secondary; page date not shown).
- Source date / access: not shown / 2026-09-04. Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-02 — Iudex Gundyr, Phase 2 (Pus of Man transformation)
- Combat lesson: the phase change adds a new body part with new reach and new attacks (screech-bite, slam-devour) instead of speeding the existing set up. Aggression rises because the *rules* changed.
- Visual/readability lesson: the transformation is a silhouette change readable from any angle; reach growth is visible as body mass, not as an invisible hitbox extension.
- Must NOT copy: the serpent-mass eruption, black-ooze VFX.
- BELLWROUGHT translation: §15.8 ("a phase is not the same moves 20% faster"). §16.6 The Collar Breaks (shorter chain, brass shards) and §21.6 (chain unwraps, spine separates) follow the same "new tool, new silhouette" logic.
- Source: as D-01. Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-03 — Abyss Watchers, Phase 1 (multi-combatant) and Phase 2 (flame trails)
- Combat lesson: Phase 1 spawns extra Watchers on a timer and one of them attacks the boss, so multiple bodies stay readable because they are not all hostile at once. Phase 2 collapses to a single body whose sword ignites and whose dashes leave a fire trail that persists — a spatial rule added to an existing move. Certain anchored spin animations are given infinite poise, which the wiki notes as a surprise.
- Visual/readability lesson: identical silhouettes are only acceptable when behaviour differentiates them (red eyes on the ally); the Phase 2 trail converts a body attack into a floor attack the player must track.
- Must NOT copy: the Watcher silhouette, the ignited-sword cutscene, the fire-trail look.
- BELLWROUGHT translation: §19 Orra and Pell must never present two identical hostile bodies; the Commit Token (§19.4) is the authored version of "only one is really attacking". §18.6–18.7 Bellroot Eruption uses visible floor scars, the honest version of "a move leaves a floor consequence". Hidden infinite-poise windows are an anti-pattern (§15.4 "damage outside visible contact"); BELLWROUGHT hyperarmor is authored, visible, and player-weapon-side only.
- Source: https://darksouls3.wiki.fextralife.com/Abyss+Watchers (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-04 — Pontiff Sulyvahn, Phase 2 (phantom clone)
- Combat lesson: the clone always acts first and the real boss repeats the action a beat later, so the "double" is a delayed preview rather than a second independent enemy. Only delayed overheads are parryable; grabs, projectiles and the jump are not.
- Visual/readability lesson: a copy is fair when its timing relationship to the original is fixed and learnable.
- Must NOT copy: the phantom-clone mechanic, the dual-sword silhouette.
- BELLWROUGHT translation: §20.9 Black Point (physical thrust, then a non-tracking echo after a fixed 0.42 s along the same line) is the legal descendant: a delayed copy with a fixed offset. §20.9 Mirror Choir must keep the identification rule deterministic (true silhouette + audio direction), never a guess.
- Source: https://darksouls3.wiki.fextralife.com/Pontiff+Sulyvahn (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-05 — Nameless King, Phase 1 (King of the Storm)
- Combat lesson: the boss is a rider plus a flying mount; the fight is as much about camera management as attacks. The wiki explicitly advises constant camera attention, warns that locking the wrong target is disastrous, and suggests fighting without lock-on because the mount leaves the frame.
- Visual/readability lesson: when a large body can exit the frame or occlude its own attack origin, the camera becomes the difficulty. This is the clearest documented case in the reference set of "camera demand" being the unfairness.
- Must NOT copy: nothing here should be copied; it is an anti-pattern source.
- BELLWROUGHT translation: §18.3 (camera cannot enter antlers or torso; lock point never snaps to crown tip), §11.3 occlusion budget (no obstruction > 0.25 s), §11.2 hard lock breaks only after sustained invalidity. Behemoth is the boss most at risk; the camera critic must test it first.
- Source: https://darksouls3.wiki.fextralife.com/Nameless+King (secondary). Confidence: **medium** for the mechanics, **high** that the camera problem is widely reported (multiple guides agree). Class: SECONDARY DOCUMENTATION.

#### D-06 — Dancer of the Boreal Valley, Phase 1 (delayed tempo) and Phase 2 (twin swords)
- Combat lesson: her strikes are deliberately off-beat (the wiki describes a 3/4-like tempo and a triple slash whose third hit is delayed) so that panic-rolling on a fixed rhythm fails; the guidance is to read the animation, not count. Phase 2's blade dance exists in three lengths (5, 6, 10 spins), which the player cannot distinguish at start.
- Visual/readability lesson: delay is fair when the body carries it (the sword hangs, the hips settle); a variable-length spin with no cue is the unfair half of the same fight.
- Must NOT copy: the dancer silhouette, the veil, the grab-impale.
- BELLWROUGHT translation: §17.5 Third Measure requires two authored combo definitions with distinct cues rather than hidden random delay inside one animation; §16.5 Rake–Bite Delay uses a distinct two-click collar cue. §17.7 Broken Measure: "do not create an imperceptible coin flip". Anti-pattern register AP-03 and AP-09.
- Source: https://darksouls3.wiki.fextralife.com/Dancer+of+the+Boreal+Valley (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-07 — Champion Gundyr (both phases)
- Combat lesson: relentless combos up to about six hits; the wiki states he abandons his combo and charges when the player heals; his kick is described as having very unforgiving tracking. Phase 2 (red eyes) adds punches and shoulder charges rather than only speed.
- Visual/readability lesson: the guide advises watching the fast halberd tip rather than the body — a sign that the body tell is too subtle for the speed.
- Must NOT copy: the charge-on-heal behaviour as implemented, the kick tracking.
- BELLWROUGHT translation: §16.5 Shoulder Rush and §17.7 Measure the Healer are permitted only because branch selection happens **after the healing animation has visibly begun** with ordinary wind-up (§15.4). The kick is the reference case for AP-04 (tracking through active frames); §15.5 three-stage tracking forbids it. §11.8: readability must come from the body/stance, not from asking the player to track a weapon tip.
- Source: https://darksouls3.wiki.fextralife.com/Champion+Gundyr (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

---

## 2. Elden Ring (FromSoftware / Bandai Namco)

Official text used: Bandai Namco "ELDEN RING How-To Guide Part 4 — Combat Guide" (2023-07-19), https://www.bandainamcoent.com/news/elden-ring-introduction-part-4-combat-guide — guard counter is a heavy attack after a block; stance break is accumulated damage that interrupts an enemy and exposes a critical; running out of stamina while blocking exposes you to a critical; jumping attacks increase stance damage; parry timing is read from the hand starting to move. Official patch 1.04.1 (2022-04-27) as reported by Game Informer: a fix for Malenia's HP not healing correctly in online multiplayer. Official patch 1.09 (2023-03-23, via Fextralife patch archive) increased guard-counter speed for many weapon classes.

#### D-08 — Margit, the Fell Omen, Phase 1
- Combat lesson: wind-ups range from fast to very slow on the same weapon; the leaping stab hangs in the air long enough to walk out and punish; the dagger throw is used when the player heals; several big attacks always end his combos, which creates honest punish windows.
- Visual/readability lesson: a hanging weapon is a readable delay; the attack that "always ends the combo" becomes the learned reset.
- Must NOT copy: the Omen silhouette, the cane/dagger set, the golden-spectral weapon language.
- BELLWROUGHT translation: §15.6 recovery language (weapon embedded, overextension) and §15.2 "committed punishable strike" must be present in every boss. Avel's Third Measure (1.05 s recovery) and Severed Rule (1.28 s) are the combo-ending punish windows. Heal punishment must obey §15.4.
- Source: https://eldenring.wiki.fextralife.com/Margit,+The+Fell+Omen (secondary; page last edited 2026-08-14). Confidence: **medium-high** (consistent with official combat guide). Class: SECONDARY DOCUMENTATION.

#### D-09 — Margit, Phase 2 (spectral hammer at ~65%)
- Combat lesson: the phase adds a second weapon (hammer slam, hammer leap) with its own shape and ending behaviour; the old set remains.
- Visual/readability lesson: a new weapon is the most legible possible phase signal; the player instantly knows the rule set grew.
- Must NOT copy: conjured glowing weapons.
- BELLWROUGHT translation: §21.6–21.7 Odran's chain-blade is a weapon-state transformation; §17.6 Avel's two-handed grip changes reach and rhythm. Keep transformations physical (chain, grip, broken collar), not conjured.
- Source: as D-08. Confidence: **medium-high**. Class: SECONDARY DOCUMENTATION.

#### D-10 — Malenia, Blade of Miquella, Phase 1 (Waterfowl Dance; lifesteal)
- Combat lesson: a four-flurry aerial combo with a short pause before the first dive; the documented answers differ by distance (run for the first volleys, then roll toward her). She heals on every hit including blocked hits, which removes the guard route as a mitigation strategy. She has low poise, so stance-break punishes are frequent.
- Visual/readability lesson: a multi-hit attack whose individual contacts are hard to see is the community's canonical fairness complaint; the healing-through-block rule is invisible until learned.
- Must NOT copy: the flurry, the prosthetic silhouette, the heal-on-hit rule.
- BELLWROUGHT translation: §16.7 First Toll Frenzy and §17.7 Last Measure are finite authored sequences with one visible contact per hit (AP-06). §17.10 requires both the perfect-guard route and the dodge route to stay viable, so no BELLWROUGHT boss may heal through blocked hits. The 1.04.1 patch is the reference case for testing boss-side healing deterministically: §19.10 survivor heal (≤12%) must be asserted in tests.
- Sources: https://eldenring.wiki.fextralife.com/Malenia+Blade+of+Miquella (secondary; last edited 2026-08-14); https://gameinformer.com/2022/04/27/elden-ring-patch-fixes-malenia-bug-and-more (reports official 1.04.1 text; 2022-04-27). Confidence: **high** for the heal fix (official note), **medium** for attack description. Class: OFFICIAL TEXT (patch) + SECONDARY DOCUMENTATION.

#### D-11 — Malenia, Phase 2 (Goddess of Rot; Scarlet Aeonia opener)
- Combat lesson: Phase 2 begins at 80% health and opens with a dive that spawns a large exploding flower; the transition itself is the first threat of the phase.
- Visual/readability lesson: a phase opener that lands before the player has re-oriented is a control-return hazard.
- Must NOT copy: the flower bloom, rot status.
- BELLWROUGHT translation: §15.8 transitions must not damage the player and must restore camera and control before the next tell; §16.6 requires the player to regain control before the first Phase 2 tell. QA check: assert no hostile active window begins within a fixed grace after control return (AP-02/AP-08 detection).
- Source: as D-10. Confidence: **medium**. Class: SECONDARY DOCUMENTATION + INFERENCE (the control-return hazard is A1's reading).

#### D-12 — Godskin Duo
- Combat lesson: two reused solo bosses share one health bar, resurrect each other, and keep their solo movesets unchanged; pillars can be destroyed in the second half. The wiki records that the community ranks it among FromSoftware's worst because the movesets were not designed to complement each other.
- Visual/readability lesson: two large bodies with independent AI produce overlapping active windows the player cannot separate; cover geometry is the only mitigation and it is removed.
- Must NOT copy: anything; it is the anti-pattern source for duos.
- BELLWROUGHT translation: §19.4 Commit Token (one boss holds the melee sequence; no two high-damage active windows overlap; token cannot bounce under 1.2 s); §19.10 survivor inheritance instead of resurrection; §19.11 zero offscreen high-pressure attacks. AP-10.
- Source: https://eldenring.wiki.fextralife.com/Godskin+Duo (secondary). Confidence: **medium-high** (mechanics consistent across guides). Class: SECONDARY DOCUMENTATION.

#### D-13 — Godrick the Grafted, Phase 1 → Phase 2 (dragon arm at 60%)
- Combat lesson: Phase 1 axe swings sometimes hold a long delay between raise and swing; a ground slam produces a shockwave, then a second shockwave after a delay. Phase 2 grafts a dragon head to the arm: more reach, a sweeping flame, and the slam now repeats twice before a larger delayed strike.
- Visual/readability lesson: a limb that physically grows is honest reach; repeated shockwaves with a delayed final one teach "count, then wait".
- Must NOT copy: the grafted-limb concept, the storm-axe VFX.
- BELLWROUGHT translation: §16.7 Broken Toll (ring, three shard lanes, second ring after 0.60 s) and §18.5 Twin Stomp (0.58 s interval) are the "count then wait" family. §18.2 Behemoth's root crown gives honest reach as visible mass.
- Source: https://eldenring.wiki.fextralife.com/Godrick+the+Grafted (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-14 — Fire Giant, Phase 1 (leg weak point) and Phase 2 (~47%)
- Combat lesson: the hair-wrapped left leg is the target; breaking it reveals a weak spot; after the transition the weak point moves to the left forearm. A vast body forces the fight onto specific limbs.
- Visual/readability lesson: the wiki has no text about camera trouble; community camera complaints are common but were **not verified** by A1, so they are marked inference.
- Must NOT copy: the giant's silhouette, the face-on-the-belly, the leg-tearing transition.
- BELLWROUGHT translation: §18.4 leg armor (95 per foreleg) → stumble → crown exposure is a bounded version of "break the limb to open the weak point", with the explicit rule that leg armor is not mandatory health. §18.3 camera limits pre-empt the large-body camera risk.
- Source: https://eldenring.wiki.fextralife.com/Fire+Giant (secondary). Confidence: **medium** (weak-point flow), **low** (camera complaints — INFERENCE). Class: SECONDARY DOCUMENTATION + INFERENCE.

---

## 3. Enter the Gungeon (Dodge Roll / Devolver Digital)

Official text used: Dave Crooks Q&A, Game Developer, 2016-04-19, https://www.gamedeveloper.com/design/q-a-the-guns-and-dungeons-of-i-enter-the-gungeon-i- — the dodge roll was the first non-shooting mechanic and was inspired by Dark Souls i-frames; rooms are hand-designed because that was more fun and fairer than pure procedural; Gatling Gull is the most refined boss, Beholster the symbol of the game, High Priest the most varied. Official store text: https://store.steampowered.com/app/311690/Enter_the_Gungeon/ (bullet-hell dungeon crawler; shoot, loot, dodge roll, table-flip). Official site verified: https://enterthegungeon.com/ (thin). Dodge roll timing (wiki.gg, secondary): roll lasts about 0.7 s; first half invulnerable to projectiles, second half vulnerable; contact damage still possible in the second half.

#### D-15 — Gatling Gull (first boss)
- Combat lesson: the first boss combines aimed spreads, charged single shots with a visible pause, a jump off-screen that lands near the player, and a stationary missile barrage marked by red crosshairs on the floor. A melee swing was given a cooldown in a patch to stop players exploiting it.
- Visual/readability lesson: an attack that leaves the screen is made fair by floor marks that show where it returns; the stationary barrage is the intended damage window.
- Must NOT copy: crosshair reticles, the gull silhouette, bullet sprites.
- BELLWROUGHT translation: §16.5 Chain Pounce (broken-ring cue under the launch line; one landing damage event; no invisible second shockwave) and §20.9 Glass Rain (positions lock at cast; 0.8 s fall; shadows show impact). §15.3 anti-repeat group and cooldown fields are the authored version of the patched cooldown.
- Source: https://enterthegungeon.wiki.gg/wiki/Gatling_Gull (secondary) + Game Developer Q&A (official). Confidence: **high** for design intent, **medium** for attack list. Class: OFFICIAL TEXT + SECONDARY DOCUMENTATION.

#### D-16 — Beholster
- Combat lesson: one slow body carrying many weapons: spreads then rings, precise fast lasers, homing missiles that can be shot down, a continuous eye beam that rotates slowly toward the player and is dodged perpendicular to the sweep, and spawned minions. The wiki notes that walking through gaps is safer than rolling during spreads.
- Visual/readability lesson: pattern gaps sized for walking, slow beam rotation, and a single stable body make a busy screen readable. Every projectile family has a distinct sprite.
- Must NOT copy: the beholder silhouette, gun-arm design.
- BELLWROUGHT translation: §20.6 White Line (0.85 s telegraph, 0.42 s beam, lateral answer) and Psalm Rings (fixed gap rotation, collision thinner than art). §15.9 projectile discipline (bright core, dark edge, stable speed, smaller collision than art) is the melee-game form of this lesson.
- Source: https://enterthegungeon.wiki.gg/wiki/Beholster (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-17 — High Priest (wave attack phase)
- Combat lesson: during the wave attack the room darkens, the boss fades from view and is invulnerable to most damage while waves emerge from random points; skull projectiles burst into six bullets when destroyed.
- Visual/readability lesson: darkness + invulnerability + random origin is tolerated here only because a corner strategy exists; it is nonetheless the reference set's clearest "waiting phase in the dark".
- Must NOT copy: the darkening-room mechanic, skull bullets.
- BELLWROUGHT translation: §19.6 Mourning Smoke may lower visibility only mildly and never hides silhouettes or floor cues; §20.9 Mirror Choir keeps the arena lit and makes the true Veyr identifiable. No BELLWROUGHT boss may be invulnerable during a projectile phase (AP-14). Odran's Six Fragments (§21.7) keeps him hittable at center.
- Source: https://enterthegungeon.wiki.gg/wiki/High_Priest (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-18 — High Dragun, Phase 1 and Phase 2
- Combat lesson: Phase 1 uses room-edge bullet streams converging to the middle, wall-mounted knives that keep firing until destroyed, rockets that ring on wall contact, and homing skulls. Phase 2 makes the boss invulnerable and fills the room with moving bullets containing circular safe zones; the heart is exposed briefly between waves.
- Visual/readability lesson: a full-room pattern is fair when the safe zone is a clear shape and the exposure window is visible.
- Must NOT copy: the dragon silhouette, gun-mouth, safe-circle rings.
- BELLWROUGHT translation: §21.7 Six Fragments (six radial lanes, stable gaps, ≤36 lanes/projectiles, approach opportunity after final tone) and §20.9 Shattered Litany (fixed central safe corridor). The Phase 2 invulnerability is *not* imported: BELLWROUGHT keeps melee re-entry every pattern (§15.9).
- Source: https://enterthegungeon.wiki.gg/wiki/Dragun (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-19 — Wallmonger
- Combat lesson: a room-width wall that crawls downward and kills instantly if it pins the player; some of its attacks span the full width and must be rolled through or erased by a Blank.
- Visual/readability lesson: a full-arena attack is acceptable only when the answer (roll-through) is reliable and the attack's own tempo is slow enough to see.
- Must NOT copy: the wall-boss concept.
- BELLWROUGHT translation: §16.5 Collar Toll ring is a low planar attack that can be dodged through, with post-hit protection between rings; §15.9 "every projectile phase creates a melee re-entry". AP-12 requires every full-arena attack to have a tested, always-valid answer.
- Source: https://enterthegungeon.wiki.gg/wiki/Wallmonger (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

---

## 4. The Binding of Isaac: Rebirth / Repentance (Edmund McMillen / Nicalis)

Official text used: McMillen postmortem, Game Developer, 2012-11-28, https://www.gamedeveloper.com/business/postmortem-mcmillen-and-himsl-s-i-the-binding-of-isaac-i- — Zelda dungeon skeleton for a real-time roguelike; roughly 70% of items stack, which produced emergent play and made pre-launch testing impossible. Official product text: https://store.steampowered.com/app/250900/The_Binding_of_Isaac_Rebirth/ (50+ bosses) and https://www.nicalis.com/games/thebindingofisaacrepentance (25+ new bosses). Boss detail is SECONDARY (wiki.gg).

#### D-20 — Monstro
- Combat lesson: the Chapter 1 boss hops toward the player, spits a disorganised spread, and jumps off-screen to land on the player with a burst; the landing is telegraphed by a shadow. Leaving the screen also clears his status effects.
- Visual/readability lesson: the shadow is the whole telegraph for an off-screen attack; the burst on landing is the punishment for standing under it.
- Must NOT copy: the silhouette, tear sprites.
- BELLWROUGHT translation: §20.9 Glass Rain shadows and §16.5 Chain Pounce's floor cue. Note the status-clearing side effect as an AP-14 risk: BELLWROUGHT transitions must not silently clear player-applied state (§15.8 "retain correct player resources").
- Source: https://bindingofisaacrebirth.wiki.gg/wiki/Monstro (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-21 — Mom
- Combat lesson: the stomp descends from off-screen, telegraphed by a growing shadow and a grunt; hands, an eye, and flesh appear at the room's doors, and the hand attacks only if the player is near a door.
- Visual/readability lesson: attacks that originate at the arena boundary are fair because the boundary objects (doors) are fixed, visible, and pre-signal the attack. The sound cue doubles the shadow cue.
- Must NOT copy: the door-hand, the foot, body-horror language.
- BELLWROUGHT translation: §17.5 Falling Balance (background chain cut → marked floor strip → shadow and chain sound → impact) and §20.7 mirror transit (departure mirror lights, visible travel, destination lights ≥0.35 s before arrival). Both make the perimeter object the visible origin. AP-02.
- Source: https://bindingofisaacrebirth.wiki.gg/wiki/Mom (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-22 — Hush, Phase 2 (staged patterns)
- Combat lesson: five health-banded stages each add a pattern family (rotating rings, spirals, projectiles that wrap across the screen and speed up, splitting red shots, eye lasers with ground trails). Repentance adds regeneration if the player stalls.
- Visual/readability lesson: staged density is learnable when each stage introduces one new grammar; the screen-wrapping projectiles are the one element that violates "no projectile originates unseen".
- Must NOT copy: colour-coded projectile families, wrap-around bullets.
- BELLWROUGHT translation: §20.4 caps (90 normal, 160 peak) and §20.9 "shorter authored statements". Wrap-around projectiles are forbidden by §15.9. Anti-stall regeneration is *not* adopted: BELLWROUGHT stops passive play with anti-retreat tools (§15.2) instead of health inflation (AP-15).
- Source: https://bindingofisaacrebirth.wiki.gg/wiki/Hush (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-23 — Delirium
- Combat lesson: the boss teleports and transforms into other bosses met during the run, keeps its own health, and accelerates as it is damaged. The wiki records a case of unavoidable damage where a transformation mid-targeting teleports the boss onto the player.
- Visual/readability lesson: unsignalled teleportation plus borrowed movesets produces "arbitrary noise" rather than an emergent combination; this is the reference set's cleanest anti-example for §4 (emergent vs arbitrary).
- Must NOT copy: nothing.
- BELLWROUGHT translation: §15.4 forbids invisible teleport; §20.7 mirror transit gives every relocation a departure light, a visible travelling silhouette, a pre-lit destination, and no damage on arrival. AP-02, AP-17.
- Source: https://bindingofisaacrebirth.wiki.gg/wiki/Delirium (secondary). Confidence: **medium-high** (bug documented on the wiki with mechanism). Class: SECONDARY DOCUMENTATION.

---

## 5. Furi (The Game Bakers)

Official text used: Emeric Thoa, "Furi: some tough design decisions…", Game Developer, 2016-07-29 (dash on button release with charge; three difficulties incl. a redesigned Furier; no mid-run difficulty switching); Thoa interview, Game Wisdom, 2016-02-25 (four buttons, no combos; timing, reflex, positioning; legible attacks and feedback are the key; fairness as the reason hard games are addictive); GOG interview (page shows Nov 8; year not displayed) (duel choreography; risk-reward; fairness; you can always come back by beating a phase); The Game Bakers blog, Invincible Mode, 2018-08-28, and Freedom Update, 2019-04-04 (commands to become invincible, skip a fight, skip or lock a specific phase, or weaken a boss; used by speedrunners to practise the phases that cost them most). Store text: https://store.steampowered.com/app/423230/Furi/ (boss design by Takashi Okazaki; sword fighting and dual-stick shooting).

#### D-24 — The Chain (first boss), phases 1–4 with stun sub-phases
- Combat lesson: the guide describes four phases plus stun sub-phases; a white flash means parry after a short wait, a pink glow means an unparryable shockwave that is dodged *toward* the boss, blue projectiles are shot down, green ones drop healing, and from Phase 2 red hologram zones show the area of the coming attack. Stunning the boss opens a melee-only exchange.
- Visual/readability lesson: one rule per cue, one cue per rule, introduced one at a time. The dodge-toward-the-enemy rule inverts the panic instinct deliberately.
- Must NOT copy: white-flash parry cue, pink/red unblockable glow, hologram range zones, the character design.
- BELLWROUGHT translation: §16.1 Morrowfang's teaching order (movement/facing → tracking vs commitment → dodge → guard vs perfect guard → punish → Break). BELLWROUGHT's undeflectable cue is the **broken-ring floor cue + body silhouette + sound** (§11.6 "never colour alone"), which is deliberately not a body glow. §11.7 arenas as diagrams replaces hologram zones with authored floor shapes.
- Source: https://www.gamepressure.com/furi/the-chain/z19035 (secondary guide) + Game Bakers/Thoa official texts above. Confidence: **high** for the design philosophy, **medium** for the phase detail. Class: OFFICIAL TEXT + SECONDARY DOCUMENTATION.

#### D-25 — The Edge, phases 1–4 (pure duel)
- Combat lesson: a four-phase melee-only fencing duel; the winning loop is to charge the sword, parry a sequence, and deliver one heavy strike; taking damage removes the charge. Phase 3 switches the boss to an oar with different rhythm; later phases turn perfect parries into a clash sequence where neither side is hurt.
- Visual/readability lesson: removing projectiles makes the duel entirely about body tells and rhythm; the weapon change is the phase signal.
- Must NOT copy: the samurai-on-a-bridge staging, the oar reference, the clash QTE (BELLWROUGHT has no QTEs).
- BELLWROUGHT translation: §21.9 Odran Phase Three ("short, intimate, fair final duel; no projectile clutter"; effects stripped away) and §17.7 Avel's two-handed rhythm branches. The "charge is lost when hit" loop maps to §16–21 Break windows being earned by clean play, not to a copied mechanic.
- Source: https://www.gamepressure.com/furi/the-edge/z79086 (secondary guide). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-26 — Furi, all bosses: phase-level practice (Invincible Mode / Practice) — structure entry
- Combat lesson: the developer shipped commands to skip or lock a specific phase and to weaken a boss, explicitly so that players can rehearse the exact phase that costs them the most time.
- Visual/readability lesson: n/a (structure).
- Must NOT copy: the command interface.
- BELLWROUGHT translation: §15.11 Practice Phase (unlocked once reached; standardised resources; restarts within three seconds; separate records) and Rehearsal mode. §14.5 Practice Effigy. This is official confirmation that phase practice is a genre expectation for boss-only products.
- Sources: https://www.thegamebakers.com/furi-invincible-mode-lets-players-focus-on-the-story-or-practice-their-run/ (2018-08-28); https://www.thegamebakers.com/furi-freedom-update/ (2019-04-04). Confidence: **high**. Class: OFFICIAL TEXT.

---

## 6. Curse of the Dead Gods (Passtech Games / Focus Entertainment)

Official text used: PlayStation Blog, "7 gameplay tips", by Passtech's associate producer, 2021-02-22, https://blog.playstation.com/2021/02/22/curse-of-the-dead-gods-7-gameplay-tips-for-the-monster-slaying-roguelike-out-tomorrow/ — fighting in darkness increases damage taken; stamina is spent by combo finishers, ranged attacks, two-handed attacks and dodges, so keep a reserve; a parry tapped as the enemy strikes staggers them, weakens their defence, costs no stamina, works on projectiles, and restores two stamina; a perfectly timed dodge restores one. Store/publisher text: https://store.steampowered.com/app/1123770/Curse_of_the_Dead_Gods/ and https://www.focus-entmt.com/en/games/curse-of-the-dead-gods (isometric skill-based roguelike; champions and bosses; corruption/curses). Development background: https://en.wikipedia.org/wiki/Curse_of_the_Dead_Gods (team prioritised combat and a darker, punchier presentation). Boss detail is SECONDARY (Knoef trophy guide, undated).

#### D-27 — Ratyapu, the Abomination / Dark Avatar of the Serpent (Serpent Temple)
- Combat lesson: the guide lists a double attack in rapid succession to be dodged or parried twice, and a poison-charge state entered at 75/50/25% health; the Serpent Avatar summons minions that heal it if not killed in time and also attacks twice in quick succession.
- Visual/readability lesson: a two-beat attack is fair when the second beat is a distinct animation the player can parry separately; threshold-based state changes give the player a countdown they can see on the health bar.
- Must NOT copy: Mesoamerican-inspired designs, poison VFX.
- BELLWROUGHT translation: §16.5 Rake–Bite Delay (0.34 s authored pause; second step selected before the first tell) and §18.5 Twin Stomp. The parry economy (stamina refund, stagger) supports §12/§13 perfect-guard rewards and Break gain (Toll) as the reason to engage rather than run.
- Source: https://knoef.info/trophy-guides/ps4-guides/curse-of-the-dead-gods-trophy-guide/ (secondary; undated) + PS Blog (official mechanics). Confidence: **medium** (boss detail), **high** (mechanics). Class: OFFICIAL TEXT + SECONDARY DOCUMENTATION.

#### D-28 — Dark Avatar of the Eagle (Eagle Temple)
- Combat lesson: the avatar stands still to heal and any attack interrupts it; at 75/50/25% it summons a cloud that releases shockwaves.
- Visual/readability lesson: an interruptible heal turns dead time into a decision (rush or reposition); the visible idle is the tell.
- Must NOT copy: the avatar design.
- BELLWROUGHT translation: §21.5 Royal Guard and §21.9 Last Guard (waiting is valid; he lowers the guard after 0.9 s) apply the same "boss idle is a decision, not a wait" logic. §19.10 survivor heal is bounded (≤12%) and tied to a 3–4 s grief transition so it never becomes a stall (AP-08, AP-14).
- Source: as D-27. Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

---

## 7. Nine Sols (Red Candle Games)

Official text used: Steam store, https://store.steampowered.com/app/1809540/Nine_Sols/ (slash, deflect, charge into enemies and detonate with the talisman; "2D Sekiro-lite" deflection combat; release 2024-05-28); Into Indie Games interview with co-founder Shihwei, 2024-07-01, https://intoindiegames.com/features/nine-sols-an-interview-with-red-candle-games/ (five years iterating the core combat; emphasis on close range, deflection and charge; controls must feel smooth). Boss detail is SECONDARY (ninesols.wiki.gg; Frostilyte guide 2025-03-10).

#### D-29 — Eigong, phases 1–3
- Combat lesson: three phases with separate health pools (secondary source lists 5000/7500/5000). Normal strikes are deflected; crimson attacks cannot be deflected and need a kick counter or an unbounded counter; the talisman grab is deflectable by kick but not counterable. Phase 3 adds screen-wide diagonal slashes during which she cannot be hit. Frostilyte notes that two different Rising Uppercut variants have no visual distinction until after they resolve.
- Visual/readability lesson: the red (crimson) glow is the whole unblockable grammar in this game; the uppercut variants are the documented failure case of an imperceptible coin flip inside a fast fight.
- Must NOT copy: red-glow unblockables, screen-wide slash effects, the character/arena.
- BELLWROUGHT translation: §17.7 Broken Measure and §17.5 Third Measure require branch-distinguishing cues (shoulder, sash, click count) — the direct fix for the uppercut problem. §21.9 The Last Toll is the single enormous committed cut with a fair answer at every edge and no invulnerability. Undeflectable cue in BELLWROUGHT stays broken-ring + body + sound, not a body glow (§11.6).
- Sources: https://ninesols.wiki.gg/wiki/Eigong ; https://frostilyte.ca/2025/03/10/nine-sols-boss-guide-eigong/ (both secondary). Confidence: **medium-high** (two independent secondary sources agree on phases and crimson rules). Class: SECONDARY DOCUMENTATION.

#### D-30 — Lady Ethereal, phases 2–3 (clones)
- Combat lesson: a hit-and-run boss that vanishes after each action; Phase 2 adds masked shadow clones that attack simultaneously — any hit dispels a clone and cancels its attack, and the real boss drops her mask when hit. Phase 3 fields six clones and a paired slam from both sides. The arena hue shifts per phase.
- Visual/readability lesson: decoys are fair when there is a deterministic identification rule and hitting a decoy is itself the counter.
- Must NOT copy: butterfly VFX, mask/clone visuals, hue-shift staging.
- BELLWROUGHT translation: §20.9 Mirror Choir — false copies do not fire; the true Veyr is identified by his dark internal silhouette and audio direction; an accessibility outline strengthens it; resolution after a fixed 1.0 s. The dispel-on-hit rule is a candidate improvement (see report, open questions).
- Source: https://ninesols.wiki.gg/wiki/Lady_Ethereal (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

---

## 8. Titan Souls (Acid Nerve / Devolver Digital)

Official text used: GamesBeat interview with Mark Foster, 2015-05-19, https://gamesbeat.com/the-game-jam-origins-of-titan-souls-and-its-one-hit-kills/ — the jam theme "you only get one" produced one arrow, one player hit point, one boss hit point; fights were balanced around single weak spots and the timings that make them hard but fair; because bosses have no health bar, their survivability lives in behaviour. Store text: https://store.steampowered.com/app/297130/Titan_Souls/ (single arrow, recalled to the hand; developer Acid Nerve; publisher Devolver; 2015-04-14). Boss detail is SECONDARY (gameguideworld, May 2015).

#### D-31 — Brain Freeze (Mountain titan)
- Combat lesson: the weak point (a brain) is sealed in ice; the player must route the arrow through the titan's own flame to melt the cube, then hit the exposed tissue; a second stage demands faster shots.
- Visual/readability lesson: the boss's own attack is the tool that exposes the weak point; the exposure window is thin and always visible.
- Must NOT copy: the frozen-brain design.
- BELLWROUGHT translation: §18.5 Orchard Charge into a shrine tree (tree breaks → stagger → crown exposed) and §20.4 glass armor (perfect-guarded shards redirect into Veyr's armor) both make the boss's own action the key to its weak point.
- Source: https://gameguideworld.net/titan-souls-boss-guide/ (secondary; May 2015) + GamesBeat (official intent). Confidence: **medium** (boss), **high** (intent). Class: OFFICIAL TEXT + SECONDARY DOCUMENTATION.

#### D-32 — Avarice / Knight Elhanan (opening-as-tell titans)
- Combat lesson: Avarice opens its mouth to spit and is hit inside the mouth; Knight Elhanan's armour falls after a marked point is struck, and only then is the body vulnerable. Each titan is a single readable "opening" with a single answer.
- Visual/readability lesson: one bright weak spot kept in focus; the whole fight is the tell for one window.
- Must NOT copy: pixel-art titan designs.
- BELLWROUGHT translation: §16.8 head/shoulder 1.15× during the first 1.4 s of Break, §20.10 torso seam 1.2×, and §18.4 crown 1.25×/1.40× are the bounded "weak spot" layer on top of a normal health fight. Titan Souls proves that scope (a handful of bosses) is a product, which supports §3 scope protection.
- Source: as D-31. Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

---

## 9. Hades (Supergiant Games)

Official text used: Supergiant patch notes archive, https://www.supergiantgames.com/blog/hades-updates/ — 2020-10-27: improved attack input buffering for the Guan Yu spear aspect, improved input buffering after Dash-Strike for the Gilgamesh fists, fixed a dash sometimes moving the player to the wrong position, improved a hitbox on Theseus's enchanted spear throw; 2020-12-01: improved input buffering (Achilles spear), dashing between strikes enabled for an aspect, the Minotaur's whirlwind telegraphs more distinctly under Extreme Measures, Tisiphone's battle has one fewer phase, a final-boss variant under Extreme Measures. Kasavin, Game Developer, 2020-02-13, https://www.gamedeveloper.com/design/how-supergiant-weaves-narrative-rewards-into-i-hades-i-cycle-of-perpetual-death (taking the pain out of dying and restarting was an explicit early goal). Hades FAQ, https://www.supergiantgames.com/blog/hades-faq/ (God Mode; Pact of Punishment). Store: https://store.steampowered.com/app/1145360/Hades/. Boss detail is SECONDARY (Screen Rant 2020-09-26 and 2023-01-19; hadesguides.com; gamepressure).

#### D-33 — Theseus and Asterius (Elysium duo)
- Combat lesson: Asterius is the body — axe combos in front, a leap, a head-down charge, shockwaves at low health. Theseus blocks frontal damage with his shield, marks the player and throws his spear after a moment, spins at close range, and at half health calls an Olympian whose effects fill the floor. Pillars block spears and stun the charging Minotaur. Guides agree: kill Asterius first, because two independent threats compound.
- Visual/readability lesson: the duo is readable because the roles are opposite (fast body vs ranged shield) and because the spear has a visible mark; it becomes unreadable when both threats overlap, which the guides call out as the danger.
- Must NOT copy: the Greek designs, the Olympian-aid floor patterns.
- BELLWROUGHT translation: §19 Orra (mobile blade) and Pell (directional censer shield) share this role split, but §19.4 adds the Commit Token so that the overlap the Hades guides warn about cannot occur. §19.6 Shield Procession is a readable directional shield; §19.7 Passing Wake is the authored version of "one covers while the other strikes".
- Sources: https://screenrant.com/defeat-asterius-theseus-boss-guide/ (2020-09-26); https://hadesguides.com/hades/bosses/theseus-and-asterius ; official 2020-10-27 note on Theseus's spear hitbox. Confidence: **medium-high**. Class: SECONDARY DOCUMENTATION + OFFICIAL TEXT (hitbox fix).

#### D-34 — Hades (final boss), phase 1 → phase 2 (second bar) / Extreme Measures third phase
- Combat lesson: lunge, a spin whose area is marked before the sweep, a slightly tracking skull cast, vanish-and-reposition, spawned minions at lower health; his health regenerates once so he is fought twice, and the second bar adds soul vases (grabbing hands) and rotating lasers. Extreme Measures adds a third phase and a channelled heal that is interruptible.
- Visual/readability lesson: the pre-marked spin area is the model for melee AoE fairness; the surprise second health bar is a pacing choice BELLWROUGHT replaces with visible notches.
- Must NOT copy: the character, the laser look, vase hands.
- BELLWROUGHT translation: §21.4 one health bar with visible phase notches (no surprise second bar); §21.5 Fragment Call (visible slow ring, boss neutral during crossing); §21.8 Phase Three strips effects rather than adding a darkness phase. Odran's phases add tools (chain, then intimacy), matching the official note that Supergiant added phase content under Extreme Measures rather than only speed.
- Sources: https://screenrant.com/hades-final-boss-how-to-beat/ (updated 2023-01-19); official 2020-12-01 patch note. Confidence: **medium**. Class: SECONDARY DOCUMENTATION + OFFICIAL TEXT.

#### D-35 — Lernaean Bone Hydra (Asphodel)
- Combat lesson: the main head lunges after a wind-up, fires a volley of slow darts, and slams the ground; at each third of health it becomes temporarily invincible and spawns smaller heads (three, then six) that must be cleared.
- Visual/readability lesson: the wind-up lunge is clean; the invincible gating is a time cost that exists to force target switching.
- Must NOT copy: the hydra.
- BELLWROUGHT translation: §18.4 explicitly says leg armor is not separate mandatory health; §15.12 forbids invulnerability that wastes time (AP-14). Target-switching is taught by §19 duo tokens instead of invulnerability gating.
- Source: https://www.gamepressure.com/hades/the-bone-hydra/zdebbd (secondary). Confidence: **medium**. Class: SECONDARY DOCUMENTATION.

#### D-36 — Hades post-launch tuning: input buffering, telegraphs, phase count (mechanics entry)
- Combat lesson: buffering was tuned per weapon after launch; a boss telegraph was made more distinct under a harder modifier; a boss lost a phase for pacing. Fairness and pacing are tuned as data after the fights exist.
- BELLWROUGHT translation: §12 input buffering must be a data field per action (not a code constant); §15.3 telegraph data includes accessibility and audio cues so a telegraph can be strengthened without re-animating; §15.1 phase duration cap (≤2.5 min) is the pacing rule that the Tisiphone change implies.
- Source: https://www.supergiantgames.com/blog/hades-updates/ (2020-10-27; 2020-12-01). Confidence: **high**. Class: OFFICIAL TEXT.

---

## 10. Cross-cutting mechanics observations (not boss phases)

#### D-37 — Dodge invulnerability data points
- Dark Souls III: standard roll grants 12 invincibility frames lasting 0.4 s (community mechanics sheet, secondary, frame-derived). Enter the Gungeon: roll lasts about 0.7 s and only its first half is invulnerable to projectiles (wiki.gg, secondary). Elden Ring official guide: dodging is the main survival tool and its i-frames avoid damage completely (official).
- BELLWROUGHT translation: §14.5 dodge i-frame visualisation in the Practice Effigy; the dodge must have an authored invulnerable front portion and a vulnerable recovery portion, and every "dodgeable" boss attack must be validated against that window (see BOSS_PATTERN_MATRIX Section C).
- Sources: https://github.com/gastevens/dark-souls-3-mechanics-cheat-sheet/blob/master/ds3mechanicscheatsheet.md ; https://enterthegungeon.wiki.gg/wiki/Dodge_Roll_(Move) ; Bandai Namco combat guide. Confidence: **medium** (numbers), **high** (principle). Class: SECONDARY DOCUMENTATION + OFFICIAL TEXT.

#### D-38 — "Input reading" vs animation reading (Elden Ring)
- A 2024 Game Rant piece (secondary, no technical sources cited) describes enemies reacting to the opening frames of specific player animations (heal, projectile) rather than to raw input, and notes not every animation is read. Community threads are divided on fairness. A1 could find no official FromSoftware statement.
- BELLWROUGHT translation: §15.4 already codifies the fair version: bosses may react to a heal *animation that has visibly begun*, never to queued input, and never change branch after the tell starts. §17.9 audit mode is the proof. Confidence: **low** for the mechanism (unverified), **high** that the *perception* of input reading is a player-harm risk.
- Source: https://gamerant.com/elden-ring-input-reading-animations-boss-battles/ (2024-01-26). Class: SECONDARY DOCUMENTATION + INFERENCE.

---

## 11. Entry → BELLWROUGHT boss index

| BELLWROUGHT boss/system | Informing entries |
|---|---|
| §16 Morrowfang | D-01, D-02, D-08, D-13, D-15, D-19, D-20, D-24, D-27, D-37 |
| §17 Dame Avel | D-06, D-07, D-08, D-09, D-10, D-21, D-25, D-29, D-38 |
| §18 Root-Crowned Behemoth | D-03, D-05, D-13, D-14, D-27, D-31, D-32, D-35 |
| §19 Orra and Pell | D-03, D-12, D-17, D-28, D-33 |
| §20 Cardinal Veyr | D-04, D-15, D-16, D-17, D-18, D-20, D-21, D-22, D-23, D-30, D-31 |
| §21 Odran | D-09, D-18, D-25, D-28, D-29, D-34 |
| §15 universal contract / §11 camera / §14 hub | D-05, D-11, D-14, D-23, D-26, D-36, D-37, D-38 |

## 12. Source register (all accessed 2026-09-04)

Official / primary: Bandai Namco Elden Ring Combat Guide (2023-07-19); Bandai Namco Dark Souls III page; Bandai Namco EU Elden Ring page; Game Informer report of official patch 1.04.1 (2022-04-27); Game Developer Q&A with Dave Crooks (2016-04-19); Steam store pages for Enter the Gungeon, The Binding of Isaac: Rebirth, Furi, Curse of the Dead Gods, Nine Sols, Titan Souls, Hades; Nicalis Repentance page; Game Developer postmortem by Edmund McMillen (2012-11-28); Game Developer article by Emeric Thoa (2016-07-29); Game Wisdom interview with Thoa (2016-02-25); GOG interview with The Game Bakers; The Game Bakers blog posts (2018-08-28; 2019-04-04); PlayStation Blog post by Passtech Games (2021-02-22); Focus Entertainment game page; Passtech Games site; Into Indie Games interview with Red Candle Games (2024-07-01); GamesBeat interview with Mark Foster (2015-05-19); Supergiant Games Hades updates archive (2020-10-27; 2020-12-01), Hades FAQ, Hades game page; Game Developer article on Hades death loop (2020-02-13).
Secondary: Fextralife DS3 and Elden Ring wikis (incl. Patch Notes archive); enterthegungeon.wiki.gg; bindingofisaacrebirth.wiki.gg; ninesols.wiki.gg; Frostilyte boss guide (2025-03-10); gamepressure Furi and Hades guides; Screen Rant Hades guides (2020-09-26; 2023-01-19); hadesguides.com; Knoef trophy guide; gameguideworld Titan Souls guide (May 2015); DS3 mechanics cheat sheet (GitHub); Game Rant (2024-01-26); Wikipedia (Curse of the Dead Gods development).
Not reachable in this pass: Fandom wikis (402), Steam Community guides (429), Medium/Prima/GameRevolution/hadeswiki/namu (403), Windows Central interview (paywall shell), Digital Trends interview (empty body), Devolver game pages (429).
