# A1 — Genre and Boss-Design Researcher — Wave A report

Project: BELLWROUGHT (BELLW). Spec: `Docs/MASTER_PROMPT.txt`. Work dates: 2026-09-04 → 2026-09-05 (all source access dated 2026-09-04).

## Result
Partial

All six owned deliverables exist and meet the spec's structural requirements (§4.1: 38 dossier entries of which 34 are specific boss fights/phases — requirement ≥ 20; 20/20 anti-pattern items; 19/19 principles; pattern matrix with all 12 columns for references and for all six BELLWROUGHT bosses; link board). "Partial" rather than "Pass" because: (1) **no footage was reviewed** — every observation is official text, secondary text, or inference, so the spec's "direct footage" class is empty and all reference timings are estimates; (2) eight boss entries rest on a single secondary source (medium confidence) and three anti-pattern items have only INFERENCE examples; (3) Fandom wikis, Steam Community guides and several outlets were unreachable, so Furi/Titan Souls/Curse of the Dead Gods/Hades boss detail is thinner than DS3/Elden Ring/Gungeon/Isaac. What would make it Pass is listed under Remaining risks.

## Work completed
- Read spec lines 1–280, 1208–1456, 2276–2342 (§14.3–14.6), 2343–2583, 2585–4302 (all six bosses), 5522–5614; root `C:\PFS\CLAUDE.md`; `Docs/GOALS.md`. **`AGENTS.md` does not exist in the repo** (searched depth 2, case-insensitive) — noted for the root agent.
- 91 web fetches and ~30 searches (listed below). Primary sources obtained for all nine references (developer/publisher/platform text); secondary boss detail for 34 fights/phases; two published dodge-window numbers (DS3, Gungeon).
- Wrote: dossier (38 entries, consistent block layout with source/date/access/confidence/class), principles (19), pattern matrix (26 reference rows + 46 BELLWROUGHT attack rows + qualitative tables), anti-pattern register (20, each with QA detection), reference board (links/text only), this report.

## Files changed
- C:\PFS\projects\bellwrought\Docs\WaveA\A1_genre_boss_design_report.md (new)
- C:\PFS\projects\bellwrought\Docs\RESEARCH_DOSSIER.md (new)
- C:\PFS\projects\bellwrought\Docs\REFERENCE_PRINCIPLES.md (new)
- C:\PFS\projects\bellwrought\Docs\BOSS_PATTERN_MATRIX.md (new)
- C:\PFS\projects\bellwrought\Docs\ANTI_PATTERN_REGISTER.md (new)
- C:\PFS\projects\bellwrought\Research\ReferenceBoard\README.md (new)
- Also created directory C:\PFS\projects\bellwrought\Docs\WaveA\ . No git commands run. Nothing written outside these paths; nothing under OneDrive touched.

## Commands run
Local:
- `sed -n` reads of the spec ranges above; `grep -n` for section headers and §14.3 — OK.
- `find … -iname agents.md` — no result (AGENTS.md absent).
- `mkdir -p Docs/WaveA` — OK.
- Bash heredoc writes of the four Docs files — **failed** (Windows spawn ENAMETOOLONG / truncated heredoc); re-done with the Write tool. Post-write encoding check (BOM / CRLF) — see Evidence.

Web fetches (status):
- OK: gamedeveloper.com Furi design decisions; gamedeveloper.com Gungeon Q&A; supergiantgames.com/blog/hades-updates; intoindiegames Nine Sols interview; Fextralife Margit, Malenia, Godskin Duo, Iudex Gundyr, Abyss Watchers, Nameless King, Dancer, Pontiff, Champion Gundyr, Godrick, Fire Giant, Patch Notes; wiki.gg Gatling Gull, Beholster, High Priest, Dragun, Wallmonger, Dodge_Roll_(Move); wiki.gg Isaac Monstro, Delirium, Mom, Hush; bandainamcoent.com Elden Ring combat guide; bandainamcoent.com DS3 page; en.bandainamcoent.eu Elden Ring; gamedeveloper.com Isaac postmortem; blog.playstation.com CotDG tips; gamesbeat Titan Souls; game-wisdom Furi; gog.com Game Bakers interview; gamedeveloper.com Hades death loop; supergiantgames Hades FAQ and game page; frostilyte Eigong; ninesols.wiki.gg Eigong and Lady Ethereal; hadesguides Theseus & Asterius; screenrant Hades final boss and Theseus & Asterius; gamepressure Furi The Chain (z19035) and The Edge (z79086) after 301 redirects; gamepressure Hades Bone Hydra; thegamebakers.com/furi (nav only), Invincible Mode post, Freedom Update post; Steam store pages for Nine Sols, CotDG, Titan Souls, Furi, Gungeon, Isaac Rebirth, Hades; enterthegungeon.com (thin; dodgeroll.com 301 → same); nicalis Repentance page; passtechgames.com (thin); redcandlegames.com (Detention only); focus-entmt CotDG page; wikipedia CotDG; knoef CotDG trophy guide; gameguideworld Titan Souls; gameinformer 1.04.1 patch report; github DS3 mechanics cheat sheet; gamerant animation-reading article.
- HTTP 402 (Fandom): hades.fandom Theseus_and_Asterius and Hades_(Boss); furi.fandom The_Chain and The_Edge; titansouls.fandom Bosses; curse-of-the-dead-gods.fandom Bosses; ninesols.fandom Eigong.
- HTTP 403: medium.com Mark Foster interview; gamerevolution Titan Souls guide; primagames Theseus guide; hadeswiki.com Asterius; en.namu.wiki Titan Souls.
- HTTP 429: steamcommunity guides (Furi all bosses; Titan Souls walkthrough; CotDG tips); devolverdigital Titan Souls and Enter the Gungeon pages.
- Empty/unusable body: windowscentral Gungeon interview (paywall shell); digitaltrends Nine Sols interview; bindingofisaac.com (frameset); shop.redcandlegames.com/projects/ninesols (title only).
- Domain-sale pages (not official, not cited): titansouls.com; ninesols.com (302 to a domain broker).

Web searches (~30): official pages, dev talks, and trailers for each reference; DS3 frame data; Elden Ring guard counter/official text; Malenia 1.04.1; Furi practice mode; Nine Sols Eigong/Lady Ethereal; Hades Theseus/Hades/Bone Hydra; Titan Souls bosses; CotDG bosses; Noclip Hades documentary; input-reading debate.

## Evidence
- Deliverables at the paths above; dossier index table (§11) maps every entry to a BELLWROUGHT boss; anti-pattern coverage table maps all 20 spec items; principles P-01…P-19 match the 19 topics named in the task.
- Primary-source anchors (verifiable by re-fetch): Bandai Namco combat guide 2023-07-19 (guard counter, stance break, stamina exposure, i-frames); Supergiant patch notes 2020-10-27 and 2020-12-01 (input buffering, telegraph, phase count); Thoa 2016-07-29 and 2016-02-25 (release-dash, four buttons, legibility, fairness); Game Bakers 2018-08-28 and 2019-04-04 (phase skip/lock practice); Passtech/PS Blog 2021-02-22 (parry refund, stamina, darkness); Crooks 2016-04-19 (dodge roll first, hand-designed rooms); McMillen 2012-11-28 (Zelda skeleton, stacking items); Foster/GamesBeat 2015-05-19 (one weak spot, timing as fairness); Game Informer 2022-04-27 (official 1.04.1 Malenia heal fix text).
- Encoding: files written via the Write tool; a post-write check for a UTF-8 BOM and CRLF was run and any CRLF stripped — result recorded in the final message to the root agent (the root agent should re-run `head -c3 | xxd` and `grep -c $'\r'` before committing).
- Not evidenced (stated plainly): no frame measurements; no footage viewed; no blind-tester data; no claims about how any reference implements AI internally beyond what the cited text says.

## Remaining risks
1. **Footage gap.** All reference timings are EST. Owner to close: whichever agent has the capture rig — frame-step the trailer links in `Research/ReferenceBoard/README.md` (clips stored on Q:, never in repo) and replace EST values (matrix Section D).
2. **Single-source entries** (medium confidence): D-04, D-05 mechanics, D-19, D-25, D-27, D-28, D-31, D-32, D-35. Corroborate with a second source or footage before quoting in design reviews.
3. **INFERENCE-only anti-pattern examples**: AP-05, AP-17 (scripted-miss half), AP-19. Replace with documented cases or mark as "principle without reference precedent".
4. **Unreachable sources** may hold better primary material (Game Bakers boss-design blog posts; Red Candle's own Nine Sols page; Devolver pages). Retry from a browser session with a normal UA.
5. **Perception risk carried into design**: heal-punish branches (§16.5 Shoulder Rush, §17.7 Measure the Healer) are legal under §15.4 but are exactly what players call "input reading" (D-38). §17.9 audit logs must be shown to blind testers who complain, or the branches should be made rarer than the spec allows.
6. **AGENTS.md missing** — the task said to read it; it is not in the repo. If it exists elsewhere, A1 has not seen it.

## Shared-contract change requested
None. (Two design suggestions are listed under Open questions; neither changes a shared contract.)

---

# Transferable principles (summary; full text in `Docs/REFERENCE_PRINCIPLES.md`)
1. Commit before tell ends; never re-aim in Active (P-01, P-08).
2. Recovery is a promise the animation keeps (P-03).
3. Delay lives in the body; look-alike tells must be the same attack (P-04).
4. Guard earns a specific counter; the boss's guard is a meter with visible cost (P-05).
5. Break is a bounded bonus window, not a cinematic and not a second bar (P-06).
6. The room is the diagram; the camera never becomes the boss (P-09, P-13 camera lessons from D-05).
7. Every pattern has a walkable gap and ends with a melee re-entry (P-11, P-12).
8. Death costs the attempt, not the clock; practice the phase, not the fight (P-13, P-15).
9. Phases add a rule or a tool, never only speed; the last phase gets simpler (P-07, AP-16).
10. Buffering, telegraph strength and phase count are data tuned after fights exist (P-18, D-36).

# Anti-copy boundaries (binding for all downstream agents; §4.2)
- No traced silhouettes, meshes, or animations: specifically not the Souls halberd/knight/hound/dancer silhouettes, Gungeon gun-bodies, Isaac faces, Furi's Okazaki character language, Titan Souls titans, Hades' Greek cast, Nine Sols' Taopunk figures.
- No copied attack sequences: not Waterfowl Dance's four flurries, Margit's cane-then-hammer grammar, Godskin resurrection, Pontiff's clone, Hydra head-gating, Theseus's shield-and-spear duo loop, Eigong's judgement cuts, Lady Ethereal's clones, Delirium's transformations.
- No copied unblockable/parry cue grammar: no red/pink/crimson body glow, no white parry flash, no Sekiro-style kanji/perilous mark, no Furi hologram range zones, no Gungeon crosshair reticles or safe-circle rings, no Isaac shadow-blob as-is (BELLWROUGHT uses authored floor shapes + broken-ring cue + body + sound per §11.6/§16.5).
- No copied names, lines, music motifs, lore terms, arena layouts, UI layouts, or health-bar conventions (e.g., Hades' surprise second bar).
- No copied colour palettes for hostile categories; BELLWROUGHT colour is per-boss accent (§11.6) and never the sole channel.

# Recommended boss teaching order (checked against §14.3)
§14.3 suggested progression: Morrowfang → (Avel, Behemoth both unlock) → either clears the other and opens Orra/Pell → three wardens open Veyr → five open Odran. A1 keeps this structure and recommends the following *emphasis* within it:

1. **Morrowfang first (fixed).** Teaches movement/facing independence, tracking-vs-commitment (Pounce lock 0.15 s before launch), dodge timing, guard vs perfect guard, punishing a miss, Break as objective, camera trust against a fast body. Matches the reference pattern of a first boss carrying the whole grammar (Iudex Gundyr D-01/02; Gatling Gull D-15; The Chain D-24). Its two-ring Collar Toll is the first "dodge-through" lesson that Veyr's rings later depend on.
2. **Avel before Behemoth (recommended bias, not a lock).** Avel teaches guard meter, shove/guard counter, delayed-branch reading, and the anti-input-reading proof on a humanoid at duel scale; those are the skills Orra/Pell's Pell shield and Odran's Royal Guard reuse. Behemoth's lessons (weak points, body collision, large-body camera) are more self-contained. Suggest the keeper's line and hub lighting nudge toward Avel's door after Morrowfang, while keeping both unlocked per §14.3 so Maul-first players can take Behemoth (whose tree-stagger punishes suit the Maul).
3. **Behemoth second-or-third.** After Avel, the player has the patience for 1.05 s charge tells and the guard economy to survive Root-Crown Sweep chip; after Behemoth, the player has flank/rear-cone discipline that Orra's lateral movement exploits.
4. **Orra and Pell fourth (per §14.3).** Requires target switching (new), shove (from Avel/Pell), flanking (from Behemoth), and reading two tells at once — safe only after three single-body vocabularies are learned. If a player arrives having skipped Avel, Pell's Shield Procession must itself teach shove within the fight (first Procession halts without Bash — §19.6 allows this).
5. **Veyr fifth (per §14.3 "three wardens").** Projectile geometry plus perfect-guarding weak shards assumes perfect-guard fluency (Avel) and dodge-through rings (Morrowfang) and target-agnostic positioning (duo). Veyr's Mirror Choir is the last new reading skill before Odran.
6. **Odran sixth (fixed).** Synthesis: P1 reuses Avel's duel grammar, P2 reuses Morrowfang's chain-space and Veyr's lane reading, P3 is the Furi-Edge-style intimate duel with everything stripped (D-25).

Risk noted: if telemetry shows most players take Behemoth before Avel, Orra/Pell's first-encounter death time may fall below the §2.4 30-second floor because shove is untaught; mitigation is in point 4.

# Open questions (for the root agent / design owners)
1. **Mirror Choir dispel-on-hit?** Nine Sols' Lady Ethereal lets any hit dispel a clone (D-30). Should hitting a false Veyr copy dispel it (giving Glaive a positional tool) or would that cheapen the silhouette/audio identification rule in §20.9? A1 leans "no dispel, but a hit on a false copy produces a hollow glass sound" so the player learns without a free answer. Not a contract change; design owner decides.
2. **Heal-punish frequency.** §15.4 permits heal-reactive branches; D-38 shows they are the single most common fairness complaint in the closest reference. Should Standard cap heal-reactive selections (e.g., not on the first heal of an attempt, and never twice in 20 s)? Requires balance owner input; A1 recommends yes.
3. **Dodge window value.** §12 owns it; the matrix's PROPOSED active durations (0.10–0.20 s for quick checks) assume an invulnerable dodge front ≥ 0.30 s. If §12 authors a shorter window, several quick checks must become guard-first attacks.
4. **Perfect-guarded shard redirect (§20.6)** resembles Gungeon's Blank/reflect fantasies only loosely; confirm the VFX language stays a *glass* redirect (ricochet along a visible line) and not a bullet-reflect flash.
5. **Footage owner.** Who frame-steps the trailer links and where do clips live (Q: path)? Until then, the matrix's EST column is the ceiling of what A1 can honestly claim.
