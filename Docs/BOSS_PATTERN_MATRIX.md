# BELLWROUGHT — BOSS PATTERN MATRIX (Wave A / Agent A1)

Spec requirement: §4.1 (compare anticipation, active, recovery, tracking cutoff, reach, safe responses, pressure reset, phase transition, projectile density, camera demand, punish opportunity, common unfairness risk). Access date for sources: 2026-09-04. Entry IDs (D-xx) refer to `Docs/RESEARCH_DOSSIER.md`.

## How to read the timing columns — IMPORTANT
- **No reference game in this set publishes boss attack frame data.** Every reference timing below is an **ESTIMATE** derived by A1 from secondary textual descriptions (e.g. "very long wind-up", "hovers long enough to walk out and hit") and from the only two published mechanics numbers found (Dark Souls III roll: 12 i-frames / 0.4 s; Enter the Gungeon roll: ~0.7 s, first half invulnerable). Estimates are written as ranges and tagged **EST**. They are hypotheses to be replaced by frame-stepped footage measurement; they must never be quoted as measured facts.
- **BELLWROUGHT timings** in Section B are the spec's authored numbers (§16–§21), tagged **SPEC**. Where the spec does not give a number (most *active* durations), A1 gives a **PROPOSED** range for the attack data asset (§15.3) and flags it; the combat team owns the final value.
- Reach is in metres for BELLWROUGHT (spec) and in qualitative bands for references (EST).
- "Tracking cutoff" = the moment after which the attack no longer corrects toward the player (§15.5 stage 3).

---

## Section A — Reference attacks / bosses

### A1. Timing and geometry (all EST unless marked)

| Ref | Game — boss / attack | Anticipation | Active | Recovery | Tracking cutoff | Reach |
|---|---|---|---|---|---|---|
| D-01 | DS3 — Iudex Gundyr: strong ground sweep | EST 0.8–1.3 s (visible arm-raise hold) | EST 0.2–0.4 s | EST 1.0–1.6 s | EST at swing start | melee-wide (halberd arc) |
| D-01 | DS3 — Iudex Gundyr: distance-provoked jump slice | EST 0.6–1.0 s | EST 0.2–0.3 s (landing) | EST 1.2–1.8 s | EST at take-off | long (closes a gap) |
| D-06 | DS3 — Dancer: triple slash, delayed third | hits 1–2 medium; third EST +0.5–0.9 s hold | EST 0.15–0.3 s each | EST 1.0–1.5 s after third | EST early in each swing | medium sweep |
| D-06 | DS3 — Dancer P2: blade dance (5/6/10 spins) | EST 0.5–0.8 s | EST 2–5 s total by variant | EST 1.5–2.5 s | rotates/drifts through active (documented pursuit) | wide rotating |
| D-07 | DS3 — Champion Gundyr: kick | EST 0.3–0.5 s | EST 0.1–0.2 s | EST 0.6–0.9 s | reported as tracking very late (the unfairness) | short |
| D-08 | ER — Margit: "windup attack" | EST 1.5–2.5 s (described as very long) | EST 0.2–0.3 s | EST 1.0–1.5 s | EST at swing start | melee-wide |
| D-08 | ER — Margit: leaping stab | EST 0.8–1.4 s (airborne hang) | EST 0.1–0.2 s | EST 1.2–1.8 s | EST at take-off | long |
| D-10 | ER — Malenia: Waterfowl Dance | EST 0.5–0.9 s (leap + short pause) | EST 2.5–4 s across four flurries | EST 1.0–1.6 s | re-closes gap between flurries (documented) | very long, multi-stage |
| D-13 | ER — Godrick: axe raise-and-hold | EST 0.8–1.5 s (delay noted) | EST 0.2–0.3 s | EST 1.0–1.5 s | EST at swing start | melee-wide |
| D-13 | ER — Godrick: double shockwave slam | EST 0.6–1.0 s; second wave after EST 0.5–0.9 s | EST 0.2 s per wave | EST 1.2–1.8 s | none after plant | floor ring, arena-scale |
| D-15 | EtG — Gatling Gull: missile barrage | crosshairs EST 0.6–1.0 s before impact | EST 0.1 s per impact, several | boss stationary EST 2–4 s (documented as the damage window) | none after mark | floor marks anywhere |
| D-16 | EtG — Beholster: eye beam | EST 0.8–1.2 s charge | EST 2–4 s continuous, slow rotation | EST 0.8–1.5 s | rotates slowly through active (by design) | full-room line |
| D-18 | EtG — Dragun P2: room-fill waves | EST 0.5–1.0 s per wave | waves EST 3–6 s each | heart exposed EST 1.5–3 s between waves | none (fixed pattern) | full room |
| D-20 | Isaac — Monstro: jump-on-player | shadow EST 0.8–1.2 s | EST 0.1 s landing + burst | EST 0.6–1.0 s | lands on the position at jump start (EST) | any position |
| D-21 | Isaac — Mom: stomp | growing shadow + grunt EST 1.0–1.5 s | EST 0.1–0.2 s | EST 0.8–1.2 s | none after shadow appears (EST) | any position |
| D-24 | Furi — The Chain: parryable strike (white flash) | flash then a wait of about half a second (guide) ≈ EST 0.5 s | EST 0.1 s | EST 0.6–1.0 s | none | melee |
| D-25 | Furi — The Edge: parry sequence | per strike EST 0.4–0.8 s; quick/delayed pairs | EST 0.1 s each | EST 1.0–1.5 s after sequence | none | melee |
| D-29 | Nine Sols — Eigong: Rising Uppercut (two variants) | EST 0.4–0.6 s (no visual distinction reported) | EST 0.2–0.4 s | EST 0.8–1.2 s | EST at launch | short–medium |
| D-29 | Nine Sols — Eigong P3: screen-wide slashes | EST 0.8–1.2 s | EST 0.2 s each ×2–3 | EST 1.0–1.5 s; boss unhittable during | none | full screen |
| D-31 | Titan Souls — Brain Freeze: window | flame EST 1–2 s | weak point exposed EST 0.5–1.5 s | cycle EST 3–6 s | n/a | n/a (weak-point puzzle) |
| D-33 | Hades — Asterius: bull rush | EST 0.5–0.8 s head-down | EST 1–2 s travel | EST 1.0–1.5 s (longer if pillar-stunned) | EST at launch | arena-length |
| D-33 | Hades — Theseus: spear throw | mark EST 0.8–1.2 s | EST 0.2–0.4 s travel | EST 1.0–1.5 s | none after mark | full arena line |
| D-34 | Hades — Hades: marked spin | area mark EST 0.6–1.0 s | EST 0.3–0.5 s | EST 0.8–1.2 s | none after mark | short radius |
| D-35 | Hades — Bone Hydra: lunge | EST 0.6–1.0 s wind-up | EST 0.3–0.5 s | EST 1.0–1.5 s | EST at lunge start | medium |
| D-37 | DS3 — player roll (reference for dodge tests) | — | **12 i-frames / 0.4 s** (secondary mechanics sheet) | remainder of roll | — | — |
| D-37 | EtG — player dodge roll | — | **~0.7 s total; first half invulnerable** (secondary wiki) | second half vulnerable | — | — |

### A2. Qualitative columns

| Ref | Game — boss / attack | Safe responses | Pressure reset | Phase transition | Projectile density | Camera demand | Punish opportunity | Common unfairness risk |
|---|---|---|---|---|---|---|---|---|
| D-01/02 | DS3 — Iudex Gundyr | roll through/left; circle; parry thrust | after sweep or jump | Pus of Man erupts (new limb, new attacks) | none | low (medium body) | after sweep/jump; poise-break bonus window | delay misread as slowness |
| D-03 | DS3 — Abyss Watchers | back off; let ally watcher tank; parry | after dash slash | ignite sword; fire trails | none | low-medium (multiple bodies) | after spin/dash | hidden infinite-poise windows |
| D-04 | DS3 — Pontiff P2 | parry delayed overheads; separate from clone | after clone's copy resolves | phantom summon | none | medium (two bodies) | after the paired attack | clone damage resistance opaque |
| D-05 | DS3 — Nameless King P1 | keep distance; hit dragon head; unlock camera | after dive/lightning | dragon dies → duel | lightning spears (low) | **very high** (flying mount leaves frame) | after fire breath | camera/lock-on itself |
| D-06 | DS3 — Dancer | delayed rolls; stay at hip | after grab attempt / long spin | dual swords at half | none | medium (spins) | after blade dance | variable spin count with no cue |
| D-07 | DS3 — Champion Gundyr | stay in front-side; parry jab | after 6-hit chain | red eyes; shoulder charges | none | low | after charge | heal punish; kick tracking |
| D-08/09 | ER — Margit | roll toward; walk out of leaping stab | hammer attacks end combos | spectral hammer at ~65% | dagger throws (low) | low-medium (jumps) | after hammer slam/leap | fast-vs-slow wind-ups on same weapon |
| D-10/11 | ER — Malenia | run then roll in; break stance | after Waterfowl | Scarlet Aeonia opener at 80% | rot spirits (medium) | medium | on stance break | multi-hit unclear contact; heal through block |
| D-12 | ER — Godskin Duo | pillars; separate; kill one | rarely (independent AIs) | pillars break; resurrect | fireballs (low) | high (two large bodies) | while one resurrects | simultaneous lethal melee; resurrection |
| D-13 | ER — Godrick | roll on swing, not raise; count slams | after slam sequence | dragon arm at 60% | none | medium | after flame sweep | delayed raise |
| D-14 | ER — Fire Giant | hit leg; stay at back; ride | after roll | leg torn off at ~47% | fire pools (medium) | high (huge body) | on leg break | body scale vs camera (INFERENCE) |
| D-15 | EtG — Gatling Gull | walk gaps; avoid crosshairs | during missile barrage | none (single phase) | high (bullet spreads) | low (fixed room) | barrage; charge pauses | off-screen jump return |
| D-16 | EtG — Beholster | walk gaps; roll perpendicular to beam; shoot missiles | after beam | none | high | low | during slow rotation | spawned minions during beam |
| D-17 | EtG — High Priest | corners; shoot skulls early | after wave phase | none | very high | low, but **darkened room** | after waves | invulnerable + dark waiting phase |
| D-18 | EtG — Dragun | back of room; kill knives; safe circles | between waves | invulnerable room-fill P2 | very high | low | heart exposure windows | time-cost invulnerability |
| D-19 | EtG — Wallmonger | roll through line; dodge up past fire | none (it advances) | none | high | low | continuous | full-width attack; instant-kill pin |
| D-20 | Isaac — Monstro | move off shadow | after landing | none | medium (spit) | low | after landing | status wiped when off-screen |
| D-21 | Isaac — Mom | leave shadow; stay off doors | after stomp | none | low | low | while foot is down | door origin (mitigated by fixed doors) |
| D-22 | Isaac — Hush | learn each stage's grammar | none | staged by health band | **extreme** | low | continuous | wrap-around bullets; anti-stall regen |
| D-23 | Isaac — Delirium | none reliable | none | transforms constantly | high | low | random | unsignalled teleport into player (documented) |
| D-24 | Furi — The Chain | parry (white), dodge toward (pink), shoot (blue) | stun sub-phase | phases by health | medium | low (fixed arena) | after stun | one-colour cue grammar |
| D-25 | Furi — The Edge | parry sequences; charged heavy | after parried chain | oar phase; clash phases | none | low | after parry chain | forced clash sequence |
| D-27/28 | CotDG — Serpent/Eagle avatars | dodge/parry both beats; interrupt heal | after double attack | states at 75/50/25% | medium (skulls, waves) | low (isometric) | interruptible heal; after lunge | darkness increases damage taken |
| D-29 | Nine Sols — Eigong | deflect; kick crimson; unbounded counter | after dash combos | three phases | medium (wind blades, fire) | low (2D) | after dash/red air attack | indistinguishable uppercut variants |
| D-30 | Nine Sols — Lady Ethereal | hit clones to dispel; find unmasked real | after each vanish | clones ×3 → ×6; hue shift | medium (homing) | low | during stun | hit-and-run pacing |
| D-31/32 | Titan Souls — titans | wait for the one opening | per cycle | none (one hit) | low | low | the single window | thin window + one-hit death |
| D-33 | Hades — Theseus & Asterius | pillars; kill Asterius first | rarely (independent) | Olympian aid at half | medium (spear, aid) | medium (two bodies) | Asterius after charge | overlapping independent threats |
| D-34 | Hades — Hades | leave marked area; interrupt heal (EM) | after spin | second bar; vases/lasers | medium | low | after spin/laser | surprise second health bar |
| D-35 | Hades — Bone Hydra | dash aside; kill heads | after slam | heads at each third; invincible gating | medium | low | between lunges | invulnerability while heads live |

---

## Section B — BELLWROUGHT bosses (SPEC values; PROPOSED where the spec is silent)

### B1. Timing and geometry

| Boss | Representative attack (§) | Anticipation | Active | Recovery | Tracking cutoff | Reach |
|---|---|---|---|---|---|---|
| Morrowfang §16 | Bell-Jaw Snap | SPEC tell: head pulls back, collar click (duration not given) → PROPOSED 0.28–0.36 s | PROPOSED 0.10–0.14 s, one volume | SPEC 0.58 s | SPEC low tracking once jaw moves forward | PROPOSED 1.6–2.0 m frontal |
| Morrowfang | Foreclaw Rake | PROPOSED 0.40–0.50 s (shoulder rises, paw opens, chain swings opposite) | PROPOSED 0.22–0.30 s over ~125° (SPEC arc) | PROPOSED 0.70–0.85 s; perfect guard adds visible shoulder recoil (SPEC) | SPEC ends before active contact | PROPOSED 2.4–2.8 m |
| Morrowfang | Rake–Bite Delay | Rake tell + SPEC 0.34 s authored pause; SPEC two-click cue | two separate volumes | as Bell-Jaw Snap | SPEC branch fixed before rake tell | rake arc then opposite-side bite |
| Morrowfang | Chain Pounce | SPEC wind-up 0.74 s; direction locks 0.15 s before launch | SPEC flight 0.34–0.48 s by distance; one landing damage event | SPEC 1.15 s on miss; slide ≤ 0.5 m on contact | SPEC no midair homing | PROPOSED 6–10 m by band |
| Morrowfang | Dragging Circle | PROPOSED 0.45–0.60 s (path chosen before start) | SPEC 1.35–1.75 s arc 180–270° | SPEC 0.75 s | SPEC path pre-selected; chain trail visible | arc radius PROPOSED 4–6 m |
| Morrowfang | Collar Toll / Broken Toll | PROPOSED 0.60–0.75 s plant | SPEC 2 rings, 0.52 s apart (P1); P2 ring + 3 shard lanes + ring after 0.60 s | vulnerable after second ring (SPEC) → PROPOSED 1.2–1.5 s | none after plant | rings PROPOSED to ~7–8 m; lanes with gaps |
| Morrowfang | Shoulder Rush | SPEC 0.82 s (paw scrape, collar lowered) | PROPOSED 0.8–1.2 s travel | SPEC wall hit → 1.5 s stagger; PROPOSED clean pass 0.9 s | SPEC moderate first third, ~zero after | arena-length |
| Morrowfang | Twin Pounce (P2) | as Pounce; SPEC two-bell cue; second launch has own compression tell | two flights | SPEC 1.35 s after sequence | SPEC second direction fixed at its lock point | two hops |
| Morrowfang | Break | — | — | SPEC 2.4 s punish; head/shoulder 1.15× first 1.4 s | — | — |
| Avel §17 | First / Second Measure | SPEC wind-up 0.31 s (single tap); double tap = continuation; SPEC 0.24 s gap | PROPOSED 0.12–0.16 s each | SPEC 0.60 s | SPEC limited turn between strikes | PROPOSED 2.6–3.0 m blade |
| Avel | Third Measure | SPEC delay 0.46–0.54 s fixed per branch asset (two assets) | PROPOSED 0.14–0.18 s | SPEC 1.05 s | none after lift | overhead line |
| Avel | Red Line Thrust | SPEC 0.58 s (blade on floor line, rear foot back) | PROPOSED 0.18–0.24 s travel; SPEC up to 4.8 m | SPEC 0.92 s | SPEC direction locks before travel | SPEC 4.8 m; tip hitbox matches blade |
| Avel | Bell Guard → Measured Rebuttal | SPEC guard 0.8–1.3 s; rebuttal SPEC 0.22 s visible response after a real block | PROPOSED 0.10–0.14 s thrust | PROPOSED 0.6–0.8 s | none | short thrust |
| Avel | Heel of Judgment | PROPOSED 0.35–0.45 s (weight shift, knee lift) | PROPOSED 0.10 s | SPEC 0.80 s | none | SPEC 1.4 m |
| Avel | Severed Rule (P2) | SPEC 0.88 s; broken-ring cue; two-handed lift | PROPOSED 0.16–0.20 s | SPEC 1.28 s | SPEC early lock | overhead line |
| Avel | Procession Cleave (P2) | PROPOSED 0.45 s first, fixed steps | three cuts across SPEC ~5.5 m | third cut long (PROPOSED 1.1–1.3 s) | SPEC no 180° active tracking | 5.5 m advance |
| Avel | Break | — | — | SPEC 2.2 s | — | — |
| Behemoth §18 | Root-Crown Sweep | SPEC huge head wind-up → PROPOSED 0.9–1.2 s | PROPOSED 0.30–0.40 s | PROPOSED 1.2–1.6 s | SPEC ends before neck acceleration | PROPOSED 5–6 m arc |
| Behemoth | Forehoof Crush | PROPOSED 0.55–0.70 s hoof raise | PROPOSED 0.10 s + small floor circle | SPEC leg exposed 0.75 s | SPEC circle follows hoof, not player, after commitment | PROPOSED 2.5 m |
| Behemoth | Twin Stomp | PROPOSED 0.5 s | SPEC two ridges, 0.58 s apart, stop after 5 m | PROPOSED 1.0–1.2 s | none after plant | 5 m ridges with gaps |
| Behemoth | Orchard Charge | SPEC 1.05 s (head low, two scrapes, bells back, broken-ring line) | PROPOSED 1.0–1.6 s travel | SPEC 1.65 s tree/wall; 0.95 s clean pass | SPEC moderate first 30%, minimal after | arena-length |
| Behemoth | Rear Kick | PROPOSED 0.45–0.55 s (hip rises, tail aside) | PROPOSED 0.12 s, 1–2 volumes | PROPOSED 0.9–1.1 s | none | rear cone only (SPEC) |
| Behemoth | Crown Plow (P2) | PROPOSED 0.6 s lower | SPEC 1.4 s push, one antler hit | shoulder exposed after miss (SPEC) → PROPOSED 1.3–1.6 s | SPEC low turn rate | frontal |
| Behemoth | Bellroot Eruption (P2) | SPEC stamp then 0.85 s | three sequential roots, one hit each | PROPOSED 1.0–1.3 s | SPEC line fixed before stamp | one fixed line |
| Behemoth | Crown Cast (P2) | PROPOSED 0.7 s antler swing | SPEC six chunks in a fan | PROPOSED 1.0–1.2 s; no immediate rush (SPEC) | none | fan to PROPOSED 9–11 m |
| Behemoth | Break | — | — | SPEC 3.0 s | — | — |
| Orra & Pell §19 | Orra Veil Pair | PROPOSED 0.35 s + lateral step + delayed reverse | two separate volumes; SPEC post-hit protection | PROPOSED 0.8–1.0 s | SPEC second direction fixed at start | PROPOSED 2.2–2.6 m |
| Orra & Pell | Orra Funeral Run | PROPOSED 0.6 s enter lane | run along channel then cut (SPEC fixed lane) | SPEC large punish on edge miss → PROPOSED 1.2–1.5 s | SPEC no curve after commitment | channel length |
| Orra & Pell | Pell Copper Drop | SPEC 0.92 s tell | PROPOSED 0.14–0.18 s narrow impact | SPEC long → PROPOSED 1.3–1.6 s | none | narrow |
| Orra & Pell | Pell Shield Procession → Bash | SPEC advance up to 2 s; bash shoulder load PROPOSED 0.35 s | bash PROPOSED 0.10 s | PROPOSED 0.9 s | SPEC cannot rotate instantly | short |
| Orra & Pell | Bell Between Them | separation + censer roll PROPOSED 1.5–2.0 s | one copper ring | SPEC both recover briefly → PROPOSED 1.0 s | none | arena-crossing ring |
| Orra & Pell | Commit Token handoff | SPEC visible cue; token cannot bounce faster than 1.2 s | — | Broken partner: SPEC 0.55 s no-punish grace | — | — |
| Orra & Pell | Survivor grief transition | — | — | SPEC 3–4 s invulnerable; heal ≤ 12% | — | — |
| Veyr §20 | Glass Point / Black Point | PROPOSED 0.32–0.40 s wrist/shoulder alignment; Black Point echo SPEC 0.42 s after | PROPOSED 0.10–0.14 s; echo one volume | PROPOSED 0.7–0.9 s | none after thrust; SPEC echo does not track | PROPOSED 2.8–3.2 m line |
| Veyr | Censer of Glass | PROPOSED 0.75–0.90 s overhead | PROPOSED 0.14 s narrow fracture | SPEC long → PROPOSED 1.4–1.7 s | none | narrow |
| Veyr | Sixfold Fan | PROPOSED 0.6–0.8 s point-to-mirror | six slow shards, one large gap (SPEC) | SPEC vulnerable after cast (one Glass Point allowed) | none | fan across floor |
| Veyr | Rosary Orbit | — | SPEC 2.2 s orbit then sequential release | SPEC 0.9 s | none | close radius then outward |
| Veyr | White Line | SPEC 0.85 s telegraph | SPEC 0.42 s beam | PROPOSED 1.0–1.3 s | none | full lane |
| Veyr | Glass Rain (P2) | SPEC positions lock at cast; 0.8 s fall; shadows | twelve impacts | melee approach follows (SPEC) | none after lock | around player's cast position |
| Veyr | Mirror transit | SPEC departure light; destination lit ≥ 0.35 s before arrival | — | SPEC no damage on arrival | — | perimeter path |
| Veyr | Break | — | — | SPEC 2.35 s; torso seam 1.2× | — | — |
| Odran §21 | Lawful Cut / Uncrowned Cut | PROPOSED 0.30–0.38 s clear shoulder tell | PROPOSED 0.12–0.16 s | short (PROPOSED 0.55–0.70 s) | none after swing start | PROPOSED 2.8 m |
| Odran | Crown Sequence | three hits; SPEC delay shown by mantle settling before thrust | three volumes | SPEC substantial → PROPOSED 1.1–1.3 s | SPEC branch fixed at tell | medium |
| Odran | King's Weight / Human Error (P3) | SPEC 0.9 s tell; Human Error uneven but consistently animated | PROPOSED 0.16–0.20 s | SPEC major/huge → PROPOSED 1.3–1.5 s (P1), 1.6–1.9 s (P3) | SPEC direction locks early | overhead line |
| Odran | Chain Arc (P2) | PROPOSED 0.6–0.8 s | PROPOSED 0.35–0.50 s over SPEC 240° | PROPOSED 1.0–1.3 s | SPEC active direction committed | chain length PROPOSED 5–6 m |
| Odran | Returning Toll (P2) | PROPOSED 0.5 s | out, pause at max range, return (SPEC; each direction hits once) | SPEC no full melee combo while weight is away | none | straight lane |
| Odran | Crownless Grab (P2) | SPEC visible open-hand reach; cannot select beyond 2.0 m | PROPOSED 0.12 s | SPEC 1.35 s miss | none; SPEC no suction | 2.0 m |
| Odran | Six Fragments (P2) | sequential tones; one of three authored orders | ≤ 36 lanes/projectiles (SPEC); one melee after lane three | SPEC major approach after final tone | none | six radial lanes |
| Odran | The Last Toll (P3, 12%) | SPEC one long two-handed preparation → PROPOSED 1.4–1.8 s | PROPOSED 0.20–0.25 s | SPEC one knee if missed → PROPOSED 2.5–3.0 s | SPEC positional answer outside line | very long line |
| Odran | Break | — | — | SPEC per phase (240/300/190 thresholds); Break resets at transition | — | — |

### B2. Qualitative columns

| Boss | Safe responses | Pressure reset | Phase transition | Projectile density | Camera demand | Punish opportunity | Unfairness risk to test first |
|---|---|---|---|---|---|---|---|
| Morrowfang §16 | dodge lateral/through shoulder; guard; perfect guard bite/rake; move outside range; dodge through rings | after Pounce miss, second ring, wall stagger, Frenzy end | 55%: collar breaks, chain shortens, shards added (§16.6) | very low (shard lanes only in P2 Broken Toll) | medium: fast quadruped crossing screen; zoom 15.5–18.5 m; floor visible under pounces | Pounce miss (1.15 s), wall stagger (1.5 s), Break (2.4 s), Toll recovery | Pounce direction lock too late; Dragging Circle body contact damage; Frenzy cancelling into pounce (AP-01/04/09) |
| Avel §17 | perfect guard Measures; dodge lateral on Severed Rule; circle Processional Step; shove/charge Bell Guard; wait out guard | after Third Measure, Severed Rule, Procession Cleave third cut, Last Measure knee | 50%: guard discarded, two-handed grip, balance breaks (§17.6) | none (Falling Balance is an environmental weight, not a projectile) | low-medium: humanoid duel; blade tip must stay in frame | Third Measure (1.05 s), Red Line miss (0.92 s), Severed Rule (1.28 s), Break (2.2 s) | any branch that reads player input; imperceptible Broken Measure branch; Rebuttal from a blocked multi-hit (AP-03/09) |
| Behemoth §18 | dodge inward near shoulder; retreat outside arc; attack legs; flank Crown Plow; stand between ridges/roots; perfect guard chunks | after charge into tree, Twin Stomp, Root Bellow, Dying Orchard | 58%: root lanes rip open, shoulder bark breaks, bells ring (§18.6) | low (Crown Cast six chunks; root lines) | **high**: body several times player mass; zoom 18–22 m; camera must never enter antlers/torso | tree collision (1.65 s), leg armor break, Crown Plow miss, Break (3.0 s) | camera clipping/occlusion; body-collision pin at boundary; rear kick 360° volume; debris hitting after a successful dodge (AP-05/13) |
| Orra & Pell §19 | switch target; use one's recovery on the other; shove Pell; dodge Funeral Run; stay out of Ember Edge smoke marker; dodge copper ring | token handoff; Bell Between Them recovery; Broken partner grace 0.55 s | either at 50% or combined 55%: One Eulogy, delayed support actions (§19.8); survivor phase 45–90 s | low (one ring max; support dash lines) | **high**: two bodies + player in frame ≥ 95% of time; offscreen indicator required | Orra edge miss; Copper Drop recovery; Shield Procession flank; Break | overlapping high-damage active windows; offscreen high-pressure attack; token bounce < 1.2 s (AP-10/11) |
| Veyr §20 | walk fan gap; perfect guard weak shards (redirect); lateral step off White Line; dodge through one Psalm ring; identify true mirror by silhouette/audio; approach after rain | after every pattern (melee re-entry by contract); Rosary release 0.9 s; after Shattered Litany | glass armor destroyed or 58%: shell shatters, patterns become shorter with positional consequence (§20.8) | **highest**: normal cap 90, peak 160, all with gaps | medium: zoom reacts to pattern bounds; no zoom pumping between opposite mirrors | Censer of Glass, White Line aftermath, mirror-arrival recovery, Break (2.35 s) | pattern relying on colour alone; projectile collision larger than art; Mirror Choir guessable only by luck; fan from offscreen (AP-02/05/11) |
| Odran §21 | perfect guard sword attacks (not chain/grab/Weight); dodge lateral on King's Weight; inside/outside chain range; shove Royal Guard; stand in Six Fragments gaps; position outside Last Toll line | after King's Weight, Returning Toll, Broken Procession, Six Fragments final tone, Human Error, Last Toll | 760 dmg: chain unwraps (§21.6); 820 more: crown/cuirass removed, effects stripped (§21.8); Break resets each phase | low (Fragment Call one ring; Six Fragments ≤ 36) | medium (P2 zoom for chain endpoints), low (P1/P3 duel distance) | King's Weight, Returning Toll, Human Error, Last Toll knee, Break per phase | phase skip via damage overflow; Last Toll unfair at an edge; Crownless Grab suction; Phase Three becoming noisier instead of simpler (AP-06/12/16) |

---

## Section C — Dodge-window compatibility check (to run once player dodge is authored)
For every attack tagged dodgeable, assert: `active_duration ≤ dodge_invulnerable_duration − input_latency_budget`, or the attack has a positional escape. Reference points: DS3 roll ≈ 0.4 s invulnerable (secondary); Gungeon roll ≈ 0.35 s invulnerable of 0.7 s (secondary). BELLWROUGHT's player dodge values are owned by §12; A1 proposes the test, not the value.

## Section D — What would upgrade EST to measured
1. Frame-step official trailers/gameplay footage listed in `Research/ReferenceBoard/README.md` at 60 fps and record tell-start → active-start → recovery-end for the attacks in A1 (owner: A-team capture agent; output to `Docs/BOSS_PATTERN_MATRIX.md` revision 2).
2. Replace each EST with a measured value + clip timecode; keep the EST column as history.
