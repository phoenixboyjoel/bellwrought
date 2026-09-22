# RESEARCH: Dark Souls 3 melee frame data, sourced

Lane: H-R1 (research only). Written 2026-09-22. No code changed, no other file touched.

---

## 0. Read this first: the clock question

Three different clocks are in play and people conflate them constantly.

| Clock | What it is | Evidence |
|---|---|---|
| **TAE authoring tick, 30 Hz** | FromSoft authored animation events on a 30 Hz grid. The events are *stored as floating-point seconds*, not frame indices, and fire at whatever precision the renderer runs at. | Souls Modding Wiki, TAE format page: "vanilla TAE files have events placed in 30 Hz ticks across the series but they are stored as floating point seconds values" — https://www.soulsmodding.com/doku.php?id=format:tae |
| **30 fps "frames"** | The unit almost all wiki prose and folklore uses ("13 i-frames"). Equals 2 of our ticks. | Fextralife Carthus Bloodring page quotes both: "13 (0.433 sec)" — 13/30 = 0.4333 s exactly. https://darksouls3.wiki.fextralife.com/Carthus+Bloodring |
| **60 fps frames** | The unit the *good* community frame-data sheets use. Equals 1 of our ticks exactly. | The wikidot combat-mechanics i-frame table's column header is literally `Action (60 FPS)`. http://darksouls3.wikidot.com/combat-game-mechanics |

**Conclusion I am confident in:** the two community frame-data spreadsheets and the Fextralife parry chart are all in **60 fps frames**, and every one of their numbers is even except for a handful of outliers — which is exactly what you get when 30 Hz-authored TAE events are exported at 60 fps. The rare odd values are events the authors did not snap to the 30 Hz grid.

**Cross-validation that nails it down (three independent artefacts agreeing):**

1. Wikidot's table header says 60 FPS and gives fast-roll i-frames as `0-26`. 26/60 = 0.4333 s.
2. Fextralife independently says fast roll = "13 (0.433 sec)". 13 @30 fps = 26 @60 fps. Identical.
3. The Fextralife parry chart image is headed `60 FPS` and gives Farron Greatsword parry startup 12 / active 6 / recovery 34. The Regulation 1.06.1 frame-data sheet gives Farron Greatsword L2: Startup 12, Active 6, Roll Cancel 34. **Byte-identical, from two unrelated sources.**

So: **1 sheet frame = 1 of our 60 Hz ticks.** No conversion needed on the good data. Only wiki prose needs doubling.

---

## 1. What this means for a 60 Hz sim — the conversion table

`1 tick = 1/60 s = 16.667 ms`. "60f" = the number as printed in the community sheets.

| Quantity | As published | Ticks (our unit) | ms | Confidence |
|---|---|---|---|---|
| Fast roll i-frames | 0–26 (60f) / 13 (30f) | **0 → 26** | 0 → 433 | High, 3 sources agree |
| Mid roll i-frames | 0–26 (60f) | 0 → 26 | 0 → 433 | High |
| Fat roll i-frames | 0–24 (60f) / 12 (30f) | 0 → 24 | 0 → 400 | High |
| Carthus Bloodring, fast/mid | 0–32 (60f) / 16 (30f) | 0 → 32 | 0 → 533 | Medium (one sheet says 34) |
| Carthus Bloodring, fat | 0–30 (60f) / 15 (30f) | 0 → 30 | 0 → 500 | Medium |
| Quickstep i-frames | 0–34 (60f) | 0 → 34 | 0 → 567 | High |
| Quickstep, no FP | 0–10 (60f) | 0 → 10 | 0 → 167 | High |
| Roll → next roll possible | 42 (60f) | **42** | **700** | High, 2 sheets + wikidot |
| Fast roll → attack possible | 36 (60f) | 36 | 600 | Medium (1.08 sheet only) |
| Mid roll → attack possible | 40 (60f) | 40 | 667 | Medium |
| Fast roll → free movement | 44–46 (60f) | 44–46 | 733–767 | Medium (sheets differ by 2) |
| Fast roll → guard possible | 50 (60f) | 50 | 833 | Medium |
| Fat roll → next roll | 56–58 (60f) | 56–58 | 933–967 | Medium |
| Mid/fat roll hyper-armour window | 24–40 / 24–50 (60f) | 24→40 / 24→50 | 400→667 / 400→833 | High |
| Backstep → next roll (fast) | 34 (60f) | 34 | 567 | Medium |
| Straight sword 1H R1 startup | 32 (60f) | 32 | 533 | Medium |
| Straight sword 1H R1 **active** | 4 (60f) | **4** | **67** | Medium |
| Ultra greatsword 2H R1 startup | 48–50 (60f) | 48–50 | 800–833 | Medium |
| Ultra greatsword 2H R1 active | 4 (60f) | 4 | 67 | Medium |
| Attack → chain into next R1 | 0 to −2 (60f), from end of active | ~0 | ~0 | Medium, inferred semantics |
| Attack → roll out (straight sword) | 10–18 (60f) after active | 10–18 | 167–300 | Medium |
| Attack → free movement (straight sword) | 24–34 (60f) after active | 24–34 | 400–567 | Medium |
| Stamina regen rate | 45 / s | 0.75 / tick | — | High |
| Stamina regen **delay** after a spend | 0.70 s | **42 ticks** | **700** | Low-medium, one measurement |
| Roll stamina cost | 16 | 16 | — | Medium, single source |
| Backstep stamina cost | 11 | 11 | — | Medium, single source |
| Poise health, player baseline | 100 | — | — | High |
| Poise health reset timer | 30 s | 1800 ticks | 30000 | High |
| Counter-hit damage bonus | ×1.30 | — | — | High |
| "Instability" hit damage bonus | ×1.40 | — | — | High |

**The single most important derived fact on this page:** the roll-to-roll period is **42 ticks = 700 ms**, and the stamina regen delay is also **~700 ms**. Chain-rolling therefore recovers approximately *zero* stamina, because every roll re-arms the delay just as it would have expired. Whether FromSoft did that on purpose I cannot prove — but the coincidence is the whole reason DS3's stamina bar feels the way it does. See §3.5.

---

## 2. Rolling

### 2.1 Equip-load classes

| Class | Equip load | Source |
|---|---|---|
| Fast roll | < 30.0 % | Hard-coded constants in soulsplanner's datamined DS3 model: `MID_ROLL_LOAD=30, FAT_ROLL_LOAD=70, NO_ROLL_LOAD=100` — https://soulsplanner.com/public/scripts/release/DarkSouls3/weaponSTM.min.js |
| Mid roll | 30.0 – 69.9 % | same |
| Fat roll | 70.0 – 99.9 % | same |
| No roll | ≥ 100 % | same; attempting it puts you in the "Instability" state (extra damage taken) per http://darksouls3.wikidot.com/combat-game-mechanics |

### 2.2 I-frames: count, start and end

From http://darksouls3.wikidot.com/combat-game-mechanics, table headed **`Action (60 FPS)`**:

| Action | i-Frames | Bloodring | Hyper Armour | Roll Cancel |
|---|---|---|---|---|
| Fast Roll | 0–26 | 0–32 | N/A | 42 |
| Med Roll | 0–26 | 0–32 | 24–40 | 42 |
| Fat Roll | 0–24 | 0–30 | 24–50 | 56 |
| Jump (Roll) | 40–60 | N/A | N/A | 74 |
| Quickstep | 0–34 | N/A | 0–30 | 46 |
| Quickstep with no FP | 0–10 | N/A | N/A | 54 |
| (Crystal Sage's) Rapier Stance | 0–6 | N/A | N/A | 84 |

**They start at frame 0.** That is the load-bearing detail. There is no startup on a DS3 roll — the invulnerability is live on the first frame of the animation. Fast roll and mid roll have *identical* i-frame counts; the difference between them is distance travelled and how soon you can act, not safety.

The mechanism is a TAE event, not a hardcoded constant. DS3 modding documentation names it directly:

- `JumpTable 8 - InvokeInvincibilityFrames / InvokeIsDodge - IFrames` — https://raw.githubusercontent.com/vawser/Cinders-DS3/master/%23%20Documentation/Vanilla/Info%20-%20TAE.txt
- "Jump Table 8 calls for invincibility frames." — https://soulsmodding.com/doku.php?id=tutorial:modding-movesets-the-muffin-knowledge-compenium-ds3

Roll animation IDs in `c0000`: `27100` light, `27110` med, `27120` fat, `27130` encumbered, `27140` ninja flip, `27150` quickstep; backstep `27000` (same TAE doc).

### 2.3 The vulnerable tail, and when you can act

Full cancel table, Regulation 1.08 sheet, 60 fps frames from roll start:

| | Roll Cancel | Move Cancel | Guard Cancel | R1 Cancel | R2 Cancel | L1 Cancel | L2 Cancel | Hyperarmor | Invuln | Bloodring Invuln |
|---|---|---|---|---|---|---|---|---|---|---|
| Fast Roll | 42 | 46 | 50 | 36 | 36 | 38 | 38 | — | 0–26 | 0–34 |
| Med Roll | 42 | 46 | 50 | 40 | 40 | 40 | 40 | 24–40 | 0–26 | 0–34 |
| Fat Roll | 58 | 62 | 52 | 48 | 48 | 48 | 48 | 24–52 | 0–24 | 0–32 |
| Fast Backstep | 34 | 36 | 30 | Variable | — | — | — | — | — | — |
| Med Backstep | 36 | 38 | 34 | Variable | — | — | — | — | — | — |
| Fat Backstep | 52 | 52 | 46 | Variable | — | — | — | — | — | — |
| Quickstep | 46 | 54 | 48 | 30 | 30 | 36 | 48 | 0–30 | 0–34 | — |
| Quickstep (no FP) | 54 | 56 | 50 | 48 | 48 | 52 | 52 | — | 0–10 | — |

Source: https://docs.google.com/spreadsheets/d/1HebtulqF41iLC4jQQHyKejrReK5V9DmBdPdp9ZVHk3s/ ("Dark Souls 3 Regulation 1.08 Frame Data", Misc tab, gid 518434677). Corroborated by the 1.06.1 sheet (gid 648552104), which gives Fast Roll invuln 26, bloodring 34, roll cancel 42, move cancel 44, chain cancel 36.

**So the tails are:**

- **Fast roll**: invulnerable ticks 0–26. Then **10 ticks (167 ms) of fully naked recovery** before you can attack at tick 36, 16 ticks (267 ms) before you can roll again at 42, 20 before you can move freely, 24 before you can raise a shield.
- **Mid roll**: invulnerable 0–26, then *hyper armour* 24–40 (25 poise health) which overlaps the i-frames and covers the entire gap up to the point you can act at tick 40. A mid roll is never truly naked; it is i-frames handing off to armour. This is why mid roll survives chip trades that fast roll does not.
- **Fat roll**: invulnerable 0–24, hyper armour 24–52, first action at 48, next roll at 56–58.

Ordering to copy: **you can attack out of a roll before you can roll out of a roll, and you can move last.** Fast roll: attack 36 < roll 42 < move 46 < guard 50.

### 2.4 Carthus Bloodring

- Fextralife: fast/mid "13 (0.433 sec)" → "16 (0.533 sec), or a 23.08% increase"; fat "12 (.400 sec)" → "15 (0.5 sec), or 25% increase". It "only affects rolls, and will not improve other dodge techniques, like backsteps or the quickstep skill", and it costs "reduced absorption by 30%". https://darksouls3.wiki.fextralife.com/Carthus+Bloodring
- Wikidot's 60 FPS table agrees exactly: 0–32 and 0–30 (= 16 and 15 at 30 fps).
- **Disagreement:** both frame-data spreadsheets say **34 / 32**, i.e. one 30 fps frame more. I believe wikidot + Fextralife (32/30) because two independent sources agree and they reconcile perfectly across both clocks; the spreadsheets' +2 is most likely an inclusive/exclusive endpoint convention. Implement **+6 ticks** and note the ±2 tick uncertainty.

### 2.5 Roll distance and direction

Established: "Roll speed and distance is governed by Equip Load" and sub-30 % rolls cover more distance *in the same time* — the duration is identical between fast and mid (both 42-tick roll-cancel), only the velocity differs. That is a clean implementation model: same animation clock, different root-motion scalar.

**Not established:** any distance in metres, and any directional asymmetry (forward vs back vs strafe). I found no source that measured it. Treat as an open question. See §9.

---

## 3. Stamina

### 3.1 Regen

All from http://darksouls3.wikidot.com/stamina and https://darksouls3.wiki.fextralife.com/Stamina (they agree):

- Base regen **45 / second** (= 0.75 per tick).
- Over 70 % equip load: **−9 / s** (→ 36–37/s). Over 100 %: **−14 / s**.
- Blocking / holding a stance: **−80 % regen** (the only percentage modifier; everything else is flat).
- Chloranthy Ring **+7 / +8 / +9** by upgrade level. Grass Crest Shield **+4**. Green Blossom **+6**, Budding **+9**. Power Within **+30**. These stack additively.
- Penalties: Toxic −15, Frostbite −15, whip Impact −10, Greatshield of Glory −20.
- Stamina can go **negative, floored at −60**, and recovers at the same rate through the negative range. https://darksouls3.wiki.fextralife.com/Stamina
- "1 point of Stamina is enough to execute an action" — https://github.com/gastevens/dark-souls-3-mechanics-cheat-sheet. This is why DS3 lets you fire a 50-stamina ultra swing off 1 stamina and go deep negative. It is a deliberate generosity valve.

Max stamina: soft cap **160 at 40 Endurance**; only +10 more (170) by 99. https://darksouls3.wiki.fextralife.com/Stamina

### 3.2 The regen delay — the number nobody quotes

Measured by a Steam poster doing frame-by-frame on **60 fps capture**: **0.70 s** with no regen items, and **0.70 s again** with Chloranthy Ring + Grass Crest Shield. Their conclusion, quoted: regen items "increase the rate which the stamina bar moves, but it does NOT shorten the window of time where stamina STARTS to regenerate." https://steamcommunity.com/app/374320/discussions/0/357284131784757229/

= **42 ticks**. Single source, explicit method, no corroboration. I rate it medium confidence but I believe it, because it is the only figure I found produced by an actual measurement rather than repeated.

They also note the delay effectively lengthens when you overshoot into negative stamina, because the bar has to climb back through the negative range before it reappears.

### 3.3 Per-action costs (non-weapon)

From http://darksouls3.wikidot.com/stamina:

| Action | Stamina |
|---|---|
| Roll | **16** |
| Backstep | 11 |
| Jump | 20 |
| Kick | 30 |

Single-sourced. I could not find a second independent confirmation of the roll cost, and I could not locate roll/sprint in the datamined `BehaviorParam_PC` table (weapon strokes are there; locomotion is not).

**Sprint drain per second: not established.** See §9.

### 3.4 Weapon attack costs — computed from the datamined param tables

soulsplanner.com ships DS3's datamined `BehaviorParam_PC` (5,252 rows) and `EquipParamWeapon` (2,515 rows) as JS data, and reimplements the game's own lookup:

```
stamina(weapon, strokeId) =
  floor( round( BehaviorParam_PC[ 1e8 + 1000*behaviorVariationId + strokeId ].stamina
                * EquipParamWeapon[weapon].staminaConsumeRate * 1e4 ) / 1e4 )
```

(source: https://soulsplanner.com/public/scripts/release/DarkSouls3/weaponSTM.min.js — the `getStaminaUseByStrokeId` function, verbatim.)

The `strokeId`s are DS3's Behavior Judge IDs and they line up exactly with the modding docs (`0` = 1H Light #1, `10` = 1H Light #2, `100` = 1H Heavy #1, `200` = 2H Light #1, `520` = 1H Roll Attack, `540` = 1H Backstep) — https://raw.githubusercontent.com/vawser/Cinders-DS3/master/%23%20Documentation/Vanilla/Info%20-%20TAE.txt

I ran that lookup against the live data. **Class base costs** (before the per-weapon `staminaConsumeRate` multiplier):

| Class (exemplar) | 1H R1 | 1H R2 | 2H R1 | 2H R2 |
|---|---|---|---|---|
| Straight sword (Broadsword, Dark Sword) | **20** | 35 | 25 | 38 |
| Curved sword (Scimitar) | 18 | 31 total (multi-hit) | 23 | 34 total |
| Greatsword (Claymore) | 25 | 40 | 30 | 43 |
| Ultra greatsword (Zweihander, Fume) | **36** | 51 | 39 | 52 |
| Halberd (Halberd) | 26 | 41 | 31 | 50 |
| Great hammer (Great Club) | 36 | 51 | 39 | 52 |

**Final per-weapon costs** (base × that weapon's `staminaConsumeRate`, which is how FromSoft differentiates weapons inside a class):

| Weapon | Wt | ×mult | 1H R1 | 1H R2 | 1H chargedR2 | 1H rollR1 | 1H runR1 | 2H R1 | 2H R2 |
|---|---|---|---|---|---|---|---|---|---|
| Broadsword | 3.0 | 1.025 | 20 | 35 | 46 | 30 | 25 | 25 | 38 |
| Lothric Knight Sword | 4.0 | 1.102 | 22 | 38 | 49 | 33 | 27 | 27 | 41 |
| Dark Sword | 4.5 | 1.182 | 23 | 41 | 53 | 35 | 29 | 29 | 44 |
| Scimitar | 2.5 | 1.000 | 18 | 31 | 41 | 28 | 23 | 23 | 34 |
| Falchion | 4.0 | 1.000 | 20 | 35 | 45 | 30 | 25 | 25 | 38 |
| Claymore | 9.0 | 1.075 | 26 | 43 | 53 | 37 | 32 | 32 | 46 |
| Astora Greatsword | 8.0 | 1.058 | 38 | 53 | 64 | 48 | 43 | 41 | 55 |
| Zweihander | 10.0 | 1.000 | 36 | 51 | 61 | 46 | 41 | 39 | 52 |
| Fume Ultra Greatsword | 25.5 | 1.211 | 43 | 61 | 73 | 55 | 49 | 47 | 62 |
| Halberd | 8.0 | 1.000 | 26 | 41 | 51 | 36 | 31 | 31 | 50 |
| Great Club | 12.0 | 1.050 | 37 | 53 | 64 | 48 | 43 | 40 | 54 |

Computed by me from the live datamined tables using the game's own formula. This is the highest-confidence numeric block in this document because it is the game's data, not a measurement.

Note the design: **weight is not the stamina driver.** Fume UGS weighs 25.5 and costs 47 on a 2H R1; Zweihander weighs 10 and costs 39. The multiplier is hand-tuned per weapon, not derived. Astora Greatsword is a lighter ultra (8.0) that still costs ultra-tier stamina.

### 3.5 What the budget actually buys you per boss cycle

Using 160 stamina (40 END, the soft cap), roll = 16, and the costs above. Chain-rolling nets ~0 regen (see §1), so the no-regen numbers are the honest ones for an active exchange.

| Kit | Rolls only | Swings only (2H R1) | "3 rolls + 2 swings" | Left over |
|---|---|---|---|---|
| Straight sword (Broadsword) | 10 | 6 | 48 + 50 = **98** | 62 → 3 more rolls |
| Greatsword (Claymore) | 10 | 5 | 48 + 64 = **112** | 48 → 3 rolls |
| Ultra GS (Zweihander) | 10 | 4 | 48 + 78 = **126** | 34 → 2 rolls |
| Ultra GS (Fume) | 10 | 3 | 48 + 94 = **142** | 18 → 1 roll |
| Great hammer (Great Club) | 10 | 4 | 48 + 80 = **128** | 32 → 2 rolls |

The real shape of a DS3 boss cycle at 40 END:

- **A full bar is ten rolls, or roughly seven seconds of continuous dodging** (10 × 700 ms).
- **A straight sword gets three dodges and two swings with change for three more dodges.** A comfortable, forgiving loop.
- **An ultra greatsword gets three dodges and two swings and is nearly dry.** One more mistimed roll and you are at the "1 stamina fires the swing, go to −30" cliff.
- Recovering the bar is not about the 45/s rate, it is about **finding a gap longer than 700 ms where you spend nothing**. One roll followed by a 1.5 s pause is net *positive* (spend 16, then 0.8 s × 45 = +36). Two rolls back to back is net −32 and gains nothing.

That asymmetry — cheap to recover if you disengage, impossible to recover if you keep pressing — is the actual stamina design, and it is produced almost entirely by the 700 ms delay, not by the rate.

---

## 4. Attacks: startup / active / recovery / cancels

### 4.1 Where the data comes from and what the columns mean

Two community spreadsheets, both datamined from a specific regulation version, both in 60 fps frames:

- **"Dark Souls 3 Regulation 1.08 Frame Data"** — https://docs.google.com/spreadsheets/d/1HebtulqF41iLC4jQQHyKejrReK5V9DmBdPdp9ZVHk3s/ . Tabs: Straight Swords, Curved Swords, Piercing Swords, Katanas, Ultra Greatswords, Curved Greatswords, Great Hammers, Fist & Claws, Misc. Columns: `Startup, Active, Roll Cancel, Move Cancel, Guard Cancel, R1 Cancel, R2 Cancel, L1 Cancel, L2 Cancel, Hyperarmor`.
- **"Dark Souls 3 Regulation 1.06.1 Frame Data"** — https://docs.google.com/spreadsheets/d/1OczX3fBJc8Ubb_3AOVajRlkE5GgShFISdgaOPjhmqs0/ . Covers classes the 1.08 sheet is missing (Longsword, Moonlight Greatsword, Lucerne, Black Knight Greatsword, Parry Shields). Columns collapse the cancels into a single `Chain Cancel`.

Both are cited as the source of record by the DS3 wikidot hyper-armour page — http://darksouls3.wikidot.com/hyper-armour — and are linked from the community's "General Dark Souls III spreadsheet" (https://docs.google.com/spreadsheets/d/1xPnB3ivAKdGibKE9LT11pjS3LlyBGyX_IzEfIwkdDg0/) under a heading carrying the author's own health warning, quoted verbatim:

> "I want to be very clear, this is old information. Stuff is different from current version. Only use this as a reference when you are sure the weapon or move has not been changed."

**Column semantics — this is my inference, not a documented legend.** Neither sheet has a legend and I could not reach the authors. My reading:

- `Startup` and `Active` are absolute frames: the hitbox is live from frame `Startup` to frame `Startup + Active`.
- The `*Cancel` columns are **frames measured from the end of the active window**, not from animation start.

Evidence for that reading: Longsword 1H R1-1 has `Startup 32, Chain Cancel 0` — 0 cannot be an absolute frame. Chaos Blade 2H R1-1 has `R1 Cancel -2`, a negative, which only makes sense as "2 frames before the hitbox closes". And the derived totals land where they should: Longsword 1H R1-1 = 32 + 4 + 24 (move cancel) = 60 frames = 1.00 s from input to free movement, right for a DS3 longsword R1. Zweihander 2H R1-1 = 50 + 4 + 42 = 96 frames = 1.60 s, right for an ultra.

For the **rolls** tab the same columns *are* absolute from frame 0, because a roll has no active window. Do not mix them.

### 4.2 Representative weapon classes

All numbers in 60 fps frames = our ticks.

**Straight sword — Longsword (Reg 1.06.1)**

| Attack | Startup | Active | Roll Cancel | Move Cancel | Chain Cancel | HA |
|---|---|---|---|---|---|---|
| 1H R1 1 | 32 | 4 | 10 | 24 | 0 | — |
| 1H R1 2 | 24 | 4 | 16 | 32 | 8 | — |
| 1H R1 3 | 26 | 4 | 14 | 34 | 0 | — |
| 1H R2 1 | 40 | 4 | 16 | 28 | 6 | — |
| 1H R2 2 | 40 | 2 | 22 | 30 | 22 | — |
| 1H Roll R1 | 28 | 2 | 16 | 22 | 12 | — |
| 1H Sprint R1 | 36 | 2 | 24 | 28 | 16 | — |
| 2H R1 1 | 36 | 2 | 18 | 24 | 0 | — |
| 2H R1 2 | 34 | 4 | 18 | 24 | 6 | — |
| 2H R2 1 | 44 | 2 | 20 | — | 4 | — |
| 2H L2 > R2 (Stance) | 50 | 4 | 30 | 38 | 16 | 20–60 |

Dark Sword is identical on R1s and slightly slower on R2s (1H R2 1 = 40/6, 2H R2 1 = 46/2) and additionally has an L2 with hyper armour 10–60.

**Greatsword — Moonlight Greatsword (Reg 1.06.1)**

| Attack | Startup | Active | Roll Cancel | Move Cancel | Chain Cancel | HA |
|---|---|---|---|---|---|---|
| 1H R1 1 | 38 | 4 | 24 | 32 | 8 | — |
| 1H R1 2 | 34 | 6 | 24 | 36 | 12 | — |
| 1H R2 1 | 56 | 8 | 34 | 54 | 14 | — |
| 2H R1 1 | 38 | 10 | 24 | 34 | 10 | **24–62** |
| 2H R1 2 | 40 | 6 | 24 | 32 | 16 | 26–64 |
| 2H R2 1 | 54 | 4 | 42 | 54 | 10 | 10–52 |
| 2H L2 | 74 | 6 | 30 | 50 | 26 | 50–92 |

**Ultra greatsword — Zweihander (Reg 1.08)**

| Attack | Startup | Active | Roll | Move | Guard | R1 | HA |
|---|---|---|---|---|---|---|---|
| 1H R1 1 | 52 | 6 | 36 | 44 | 36 | 18 | 26–62 |
| 1H R1 2 | 38 | 8 | 42 | 72 | 46 | 30 | 26–62 |
| 1H R2 1 | 58 | 4 | 34 | 56 | 38 | 20 | 38–90 |
| 2H R1 1 | 50 | 4 | 32 | 42 | 34 | 22 | 26–62 |
| 2H R1 2 | 36 | 6 | 40 | 54 | 44 | 26 | 26–62 |
| 2H R1 3 | 42 | 6 | 36 | 48 | 42 | 24 | 26–62 |
| 2H R2 1 | 52 | 8 | 42 | 52 | 46 | 22 | 28–80 |
| 2H R2 2 | 68 | 12 | 38 | 50 | 44 | 36 | 40–92 |
| 2H Roll R1 | 30 | 2 | 36 | 40 | 38 | 18 | 24–52 |
| 2H Sprint R1 | 46 | 8 | 34 | 54 | 44 | 26 | 30–62 |

Black Knight Greatsword (1.06.1) shows the outer edge of the range: `2H R2 1 = Startup 50, Active 42, HA 40–122`. Forty-two live frames = 700 ms of hitbox.

**Curved sword — Scimitar (Reg 1.08)**

| Attack | Startup | Active | Roll | Move | Guard | R1 |
|---|---|---|---|---|---|---|
| 1H R1 1 | 30 | 4 | 8 | 20 | 16 | 2 |
| 1H R1 2 | 30 | 4 | 10 | 20 | 18 | 0 |
| 1H R1 3 | 32 | 4 | 8 | 22 | 18 | 4 |
| 1H R2 1 | 38 | 2(22)6 | 24 | 38 | 32 | 4 |
| 2H R1 1 | 26 | 4 | 12 | 24 | 18 | 2 |
| 2H R1 2 | 24 | 4 | 12 | 28 | 22 | 4 |
| 1H L2 | 32 | 22 | 10 | 20 | 12 | 10 |

`2(22)6` = hitbox live 2 frames, off 22, live 6 — the sheet's notation for multi-hit swings.

**Halberd — Lucerne (Reg 1.06.1)**

| Attack | Startup | Active | Roll Cancel | Move Cancel | Chain Cancel | HA |
|---|---|---|---|---|---|---|
| 1H R1 1 | 42 | 6 | 20 | 30 | 10 | — |
| 1H R1 2 | 46 | 6 | 24 | 40 | 8 | — |
| 1H R2 1 | 52 | 6 | 30 | 36 | 14 | — |
| 2H R1 1 | 40 | 8 | 20 | 28 | 12 | 24–62 |
| 2H R1 2 | 44 | 6 | 20 | 36 | 20 | 24–62 |
| 2H R2 1 | 66 | **32** | 38 | 48 | 18 | 22–82 |
| 2H R2 2 | 76 | **30** | 24 | 38 | 16 | 36–96 |
| L2 | 56 | 6 | 26 | 40 | −4 | 26–72 |

The sheet annotates that L2 row: "Cancels out of active frames".

**Great hammer — Morne's Great Hammer (Reg 1.08)**

| Attack | Startup | Active | Roll | Move | Guard | R1 | HA |
|---|---|---|---|---|---|---|---|
| 1H R1 1 | 58 | 6 | 34 | 56 | 40 | 12 | 24–72 |
| 1H R1 2 | 68 | 4 | 32 | 66 | 40 | 22 | 24–82 |
| 1H R2 1 | 58 | 4 | 40 | 60 | 46 | 22 | 32–76 |
| 2H R1 1 | 50 | 4 | 30 | 42 | 36 | 26 | 26–60 |
| 2H R1 2 | 42 | 8 | 40 | 56 | 46 | 22 | 22–64 |
| 2H R2 1 | 72 | 12 | 30 | 50 | 32 | 22 | **50–98** |
| 2H L2 | 78 | 4 | 70 | 78 | 72 | 60 | 24–70 |

### 4.3 The three findings in that data that actually matter

**(a) The hitbox is live for a tiny slice of the swing.** Typical `Active` is **2 to 12 frames (33–200 ms)**. A Longsword 1H R1 is 4 live frames inside a ~60-frame animation — **under 7 % of the visual arc**. A Zweihander 2H R1 is 4 live frames in ~96 — **4 %**. The sword is visibly travelling through a huge arc and is only dangerous for two 30 Hz ticks of it. Exceptions are deliberate and rare: sweeping halberd and Black Knight Greatsword R2s run 30–42 live frames.

If you implement a soulslike with hitboxes live for the whole visual swing, it will not read as DS3. It will read as unfair.

**(b) The cancel ladder is the responsiveness.** Recovery is not one undifferentiated blob. Straight sword 1H R1-1, measured from the moment the hitbox closes:

| You can... | after |
|---|---|
| chain the next R1/R2 | **0 ticks** |
| roll | 10 ticks (167 ms) |
| raise a shield | ~16–20 ticks |
| walk freely | 24 ticks (400 ms) |

That ordering — attack, then roll, then guard, then move — is consistent across every weapon in both sheets, and the spread widens with weapon weight (Zweihander 2H R1-1: R1 at 22, roll at 32, guard at 34, move at 42). The game feels responsive *specifically because the action you most want next is gated last-to-first*. You are almost never locked out of continuing the attack; you are locked out of retreating.

Occasionally the cancel is negative — Chaos Blade 2H R1-1 `R1 Cancel −2`, Lucerne L2 `Chain Cancel −4` with the sheet's own note "Cancels out of active frames" — meaning the follow-up begins *before* the current hitbox closes. That is a deliberate combo accelerator.

**(c) "Roll-cancelling" in DS3 is not a glitch, it is the recovery model.** There is a named community technique called recovery cancel (tutorial: https://www.youtube.com/watch?v=Kfyc7dZq4ug, credited to Distant Tide), but the everyday version is just that the `Roll Cancel` window opens well before the animation visually finishes, so rolling out of a swing skips the tail. Vanilla DS3 does **not** let you cancel an attack during startup or active frames. Both are true: no cancel before the hitbox closes, generous cancel after.

---

## 5. Input buffering

### 5.1 What DS3 actually does

DS3 does **not** implement "if you press X within N frames of the animation ending, remember it". It implements a **persistent input queue** that holds your last request until the current animation's TAE-defined queue window opens.

Evidence, strongest first:

1. **The player state machine has an explicit queue and an explicit reset for it.** DS3's HKS (Havok Script) function table includes `9101 ResetInputQueue`, alongside `100 IsAtkRequest`, `102 IsChainAtkRequest`, `111 IsThereAnyAtkRequest`, `112 IsThereAnyChainAtkRequest`, `1107 ActionCancelRequest`, `2000 IsMoveCancelPossible`, `300 IsGeneralAnimCancelPossible`. — https://raw.githubusercontent.com/vawser/Cinders-DS3/master/%23%20Documentation/Vanilla/Info%20-%20HKS.txt

2. **A modder who removed the queue says the duration is per-animation.** Nekomancer00, author of NimbleSouls, rebuilt `c0000.anibnd.dcx` in DSAnimStudio and wrote, verbatim: *"there are more than 8000 animations and if I want to do that, I needed to modify every one of them carefully to change the queue duration. So I went for a faster method and just copy-pasted a chunk of events into every animation, telling the game that inputs are allowed at any time."* And: *"Modified almost all player animations, so that whenever an input can be queued, it is instead executed immediately. If input is too early and can't be queued, then it will have no effect."* — https://www.nexusmods.com/darksouls3/mods/1762

That second quote is the whole mechanic in one sentence. **There is a per-animation window during which an input is accepted and queued; outside it, the input is discarded.** The queue then fires at the earliest legal transition.

3. **The TAE event that opens those windows is documented**: `JumpTable 4 - InvokeAttackAction - Allow anim cancel during period` — https://raw.githubusercontent.com/vawser/Cinders-DS3/master/%23%20Documentation/Vanilla/Info%20-%20TAE.txt . This is almost certainly the same event the frame-data sheets' `*Cancel` columns are reading.

### 5.2 The "3 second buffer" claim

Widely repeated: "In Dark Souls and Bloodborne the buffer is very short, maybe 0.3 seconds, but in Dark Souls 3 it's 3+ seconds", illustrated by pressing roll at the start of an Estus animation and still rolling ~4 seconds later.

**This is folklore with a real observation underneath it.** The origin appears to be Steam and Fextralife discussion threads; I found no measurement, no method and no frame count behind the 3-second figure. I fetched https://steamcommunity.com/app/374320/discussions/0/4345480979792047341/ in full: it contains **no numbers at all**, only anecdote. The Fextralife thread (https://fextralife.com/forums/t49494/queued-button-inputs-in-dark-souls-iii) returned 403 to my fetcher and I only have a search summary of it — I have not treated it as evidence.

What is actually happening: the Estus animation's queue window opens early and the animation is long, so the input survives ~3 s. That is not a 3-second buffer constant, it is a long animation with a permissive queue event. **Do not implement a 3 s buffer.** Implement a per-action accept window.

### 5.3 What is and is not bufferable

Confirmed bufferable (multiple sources describe it happening): roll, attack (R1/R2), parry. Confirmed to survive stagger — spam roll while stunned and you roll automatically on recovery; same for attacks and parries. The stagger-into-queued-roll case is the single most complained-about behaviour in DS3.

**Deliberately not straightforward:** the roll itself fires **on button release, not press**, because roll / sprint / backstep share one button (tap = roll or backstep, hold = sprint). A Steam poster describes it directly: roll "triggers on button release not on button press… if you press it and release in a small window of time you will roll instead" (https://steamcommunity.com/app/374320/discussions/0/4345480979792047341/), and Fextralife's control map lists `Left Stick + ○` = roll, `Left Stick + ○ (Hold)` = dash, `○` alone = backstep (https://darksouls3.wiki.fextralife.com/Controls). The same thread notes an equivalent detection delay on R1/R2 because the game must disambiguate kick and jump attack from a plain swing.

That is a real and under-credited source of DS3's input latency, and it is a *design choice about button multiplexing*, not an engine flaw. If Bellwrought binds dodge and sprint separately, we get a press-triggered dodge and a genuinely snappier feel than DS3 for free.

**Not established:** the actual accept-window length per action, in frames. See §9.

---

## 6. Hitstop / hit pause

### 6.1 The engine has it, explicitly

Two separate mechanisms exist in DS3's data. I can prove both exist even though I could not retrieve their values:

1. **`AtkParam.HitStopTime`** — an `f32` field on every attack. Present in DS3's paramdef: `<Field Def="f32 HitStopTime" />` in `DS3/Defs/ATK_PARAM_ST.xml` — https://github.com/soulsmods/Paramdex/blob/master/DS3/Defs/ATK_PARAM_ST.xml . The Souls Modding Wiki documents the field's unit as seconds: "Hit stop time [s]" — http://soulsmodding.wikidot.com/param:atkparam

2. **`NpcParam.hitStopType`** — a `u8` on every enemy. `<Field Def="u8 hitStopType" />` in `DS3/Defs/NPC_PARAM_ST.xml` — https://github.com/soulsmods/Paramdex/blob/master/DS3/Defs/NPC_PARAM_ST.xml

### 6.2 The answer to "does it differ by weapon weight or by what you hit"

**It is driven by what you hit, not by your weapon.** From a DS3 moveset-modding guide on the Souls Modding Wiki, quoted verbatim:

> "Hit Stop Type causes player attacks to pause for a period of time after hitting the character when set to 1, 2, or 3. 1 and 3 are negligible, but type 2 adds a noticeable amount of pause for the player after each attack."

— https://soulsmodding.com/doku.php?id=tutorial:modding-movesets-the-muffin-knowledge-compenium-ds3

That is a property of **`NpcParam`, i.e. of the target**. In DS3 a specific enemy is authored to produce noticeable hitstop; most produce effectively none. This is the opposite of the common assumption that heavy weapons generate more hitstop.

### 6.3 So where does the weight come from?

Not from hitstop. From four things, all of which have numbers above:

1. **Startup length.** A great hammer 1H R1 has **58 frames (967 ms)** of windup before the hitbox exists. A scimitar has 30 (500 ms). You feel the commitment *before* the hit, not after.
2. **Cancel-window distance.** A great hammer 2H L2 cannot move-cancel for **78 frames after the hitbox closes** (1.3 s). A scimitar 1H R1 move-cancels in 20 frames (333 ms). Weight is in how long you are stuck — and being stuck is the *opposite* of hitstop. Hitstop stops the world; recovery frames only stop you.
3. **Hyper armour.** Heavy weapons trade the ability to retreat for the right not to flinch, on a documented window (§7). Nothing communicates weight harder than watching a hit land on you and your swing continue.
4. **Stamina cost.** 47 for a Fume UGS 2H R1 out of a 160 bar — nearly a third per swing.

**If you lift one thing from DS3's weight recipe, lift the startup-to-active ratio, not screen freeze.**

**Caveat, stated plainly:** I could not retrieve a single actual `HitStopTime` value from DS3's regulation, and I found no frame-by-frame video analysis that measured DS3 hitstop. So "DS3 barely uses hitstop" is my *inference* from the modding documentation ("1 and 3 are negligible") plus the total absence of community discussion of it — not a measurement. Treat it as strong-but-unproven.

---

## 7. Poise and trades (post-1.08 model)

### 7.1 How it works

- Every character on the player model — including the player — has a hidden **poise health of 100**. — https://darksouls3.wiki.fextralife.com/Poise
- Poise health does nothing in neutral. It is only consulted during a **hyper armour window** on specific attacks.
- The `Poise` stat from armour is a **percentage reduction of incoming poise damage**: "The stat Poise will reduce how much poise damage a weapon inflicts to this poise health, by a percentage equal to the amount of Poise." Effective poise damage ≈ `poiseDamage × (1 − Poise/100)`; you stagger when accumulated effective damage reaches that action's poise health.
- Poise from multiple items has diminishing returns: `α + β − (α × β)/100`. Roughly, each new piece loses 1 point per 10 poise you already have. — Fextralife Poise, and http://darksouls3.wikidot.com/poise
- **Resets:** poise health "will immediately refresh back to 100% every 30 seconds or when it's reduced to 0, whichever comes first", and the 1.08 patch "made it so that your poise health resets to 80% of full whenever you use a normal attack with active poise and to 100% of its full value whenever you use a weapon art." — Fextralife Poise. So spamming R1s slowly erodes your armour, and opening with a weapon art fully restores it. That is a real, exploitable rhythm.

### 7.2 Poise health by class (base values, before the per-action 80–100 % multiplier)

From http://darksouls3.wikidot.com/poise:

| Weapon / action | R1 | R2 | Charged R2 | Dash/Backstep R1 | Rolling R1 |
|---|---|---|---|---|---|
| Medium / Fat Roll | — | — | — | — | (misc) **25** |
| Hammers (2H) | 16.3 | 16.3 | 24.45 | 8.15 | 8.15 |
| Halberds (2H) | 14.3 | 14.3 | 21.45 | 7.15 | 7.15 |
| Greatswords (2H) | 21.1 | 21.1 | 31.65 | 10.55 | 10.55 |
| Curved Greatswords | 24.2 | 24.2 | 40.95 | 13.65 | 13.65 |
| Ultra Greatswords | 27.3 | 27.3 | 40.95 | 13.65 | 13.65 |
| Fume Ultra Greatsword | 30.8 | 30.8 | 40.95 | 13.65 | 13.65 |
| Great Hammers | 30.8 | 30.8 | 46.2 | 15.4 | 15.4 |
| Ledo's / Morne's / Smough's | 32.9 | 32.9 | 46.2 | 15.4 | 15.4 |

Skills are a different tier entirely: Quickstep **100**, Stomp (UGS) **100**, Stomp (Greatswords) follow-up R2 **100**, Perseverance **100** (lasts the buff), Quake **100**, Unfaltering Prayer with Sunlight Talisman **120**.

Poise *damage* scaling: base weapon poise damage on 1H standard attacks; **+30 % two-handed standard**, **+55 % two-handed strong**. This one came from a search summary of a Fandom page I did not fetch directly — medium confidence.

### 7.3 Hyper armour windows

Full frame ranges (60 fps) are in §4.2 and at http://darksouls3.wikidot.com/hyper-armour. The pattern:

- **Straight swords have no hyper armour on normal attacks at all** — only on the L2 weapon art (frames 20–80), with Dark Sword an exception (L2 10–53, L2→R2 0–102).
- **Greatswords get it on 2H R1s only** (Moonlight GS 2H R1-1: 24–62). One-handed greatsword R1s have none.
- **Ultra greatswords and great hammers get it on nearly everything**, 1H and 2H, including rolling and sprinting attacks.
- Windows typically run **~20–30 frames after input, through the active frames, and end well before the animation does**. Zweihander 2H R1-1: startup 50, active 50–54, hyper armour **26–62**. The armour comes up **24 frames before the hitbox** and ends 8 frames after it. You are armoured through the commitment, not through the recovery.
- **Mid and fat rolls have a hyper-armour window too** (24–40 / 24–50, poise health 25), handing off directly from the i-frames.

### 7.4 What this does to the back-and-forth

The load-bearing consequence: **hyper armour is armed before the hitbox, so the heavy weapon wins the trade it chose to start.** The light weapon's counterplay is not to out-speed the armour window but to hit *outside* it — during the first ~25 frames, or after frame ~62 — or to accumulate enough poise damage across a string to break 100 poise health. At straight-sword poise damage against an ultra's 27.3 with ~15 poise on armour, that is several hits.

Also relevant to trades: being hit during your own active frames costs you 30 % extra damage (Counter, ×1.30; ×1.495 with Leo Ring). Being hit while parried, guard-broken, deflected, shoved, pivoting, wall-bouncing, or mid jump attack costs 40 % extra ("Instability"), with a distinct "thunk" cue. — http://darksouls3.wikidot.com/combat-game-mechanics

---

## 8. Lock-on

I can establish the **structure** with primary sources and almost none of the **values**.

### 8.1 Structure (datamined, high confidence)

`LOCK_CAM_PARAM_ST` in DS3 — https://github.com/soulsmods/Paramdex/blob/master/DS3/Defs/LOCK_CAM_PARAM_ST.xml — fields:

```
f32 CamDistTarget
f32 rotRangeMinX
f32 lockRotXShiftRatio
f32 chrOrgOffsetZ
f32 chrLockRangeMaxRadius
f32 FovYChange
f32 ChrLockRangeMaxRadius_forDark
f32 ChrLockRangeMaxRadius_forPitchDark
f32 MeleeAttackCaptureUpperLimitHeight
f32 AttackCaptureLowerLimitHeight
f32 AttackAutoAcquisitionAngleRangeLeft
f32 MeleeAttackAutoAcquisitionCharacterRangeMaximumRadius
f32 MeleeAttackAutoAcquisitionDarkCharacterRangeMaximumRadius
f32 ProximityAttackAutoAcquisitionCharacterRangeForPureDarknessMaximumRadius
f32 BulletAutoCaptureCharacterRangeMaximumRadius
f32 BulletAutoCapturingAngleRangeLeftAndRight
```

Field meanings from the Souls Modding Wiki's LockCamParam page (it documents DS1; DS3 renames `chrOrgOffset_Y` → `chrOrgOffsetZ` but the set is the same) — https://www.soulsmodding.com/doku.php?id=ds1-refmat:param:lockcamparam :

- `camDistTarget`: "The distance the camera is placed from the current target. **In metres.**"
- `chrOrgOffset_Y`: "The **height of the camera's look point** (from the character's root position, when touching the ground). **In metres.**"
- `chrLockRangeMaxRadius`: "The maximum radius from the character's root position that the camera can be locked-on to."

**This answers the hips/chest/head question definitively: DS3 does not track a bone.** It looks at a **fixed metre offset above the target's root**, configured per lock-cam-param row. Different enemies use different rows and therefore different look heights — which is why the camera sits on a dragon's chest and a hollow's head with no bone logic.

DS3 also ships **dark and pitch-dark variants of the max lock radius** (`ChrLockRangeMaxRadius_forDark`, `_forPitchDark`), and the same for the auto-acquisition radius used when you swing without a lock. **Lock-on range in DS3 is genuinely lighting-dependent.**

`NPC_PARAM_ST` — https://github.com/soulsmods/Paramdex/blob/master/DS3/Defs/NPC_PARAM_ST.xml — carries the per-enemy side:

```
u8  lockDist
s32 lockCamParamId = -1
f32 lockCorrection
```

So **lock-on range is per-enemy** (`lockDist`), and each enemy can point at its own camera profile (`lockCamParamId`). Community reports that "the range varies per enemy" are correct and have a named field behind them.

### 8.2 Controls and break behaviour

- Lock on / camera reset: **R3** (right stick click). Change target: **Right Stick**. — https://darksouls3.wiki.fextralife.com/Controls
- The state machine exposes `212 GetLockRangeState` and `213 GetLockAngleState` as **separate** queries, i.e. range break and angle break are distinct conditions. It also has `2015 LockonSystemUnableToTurnAngle` (taking two angle arguments — a dead band inside which the system refuses to auto-turn), `2018 LockonFixedAngleCancel`, `2019 TurnToLockonTargetImmediately`, and events for "Update Lockon Target" / "Clear Lockon Target". — https://raw.githubusercontent.com/vawser/Cinders-DS3/master/%23%20Documentation/Vanilla/Info%20-%20HKS.txt

`LockonSystemUnableToTurnAngle` is the mechanism behind "a target moving behind you": there is an angular dead band where the system will not rotate you toward the target, and outside it, it snaps. That is worth copying — it is why DS3's lock does not wobble when the boss circles.

### 8.3 What I could not get

**No numeric value for any DS3 lock-on field.** Not the default `chrLockRangeMaxRadius`, not `camDistTarget`, not `chrOrgOffsetZ`, not any enemy's `lockDist`. The DS3 `Names` folder in Paramdex has no `LOCK_CAM_PARAM_ST.txt` (404), there is no public DS3 regulation value dump I could find, and the "Increased Lock-On Distance" Nexus mod (https://www.nexusmods.com/darksouls3/mods/2057) states no before/after numbers. A search summary reported an Elden Ring `chrLockRangeMaxRadius` of 13 for the Elden Beast row — different game, second-hand, do not use it.

Getting these requires opening DS3's `regulation.bin` in Smithbox or DSMapStudio on a machine with the game installed. That is a 20-minute job for someone who owns DS3 and would turn this whole section from structure into numbers.

---

## 9. What I could not establish

Listed honestly, worst offenders first.

1. **Any DS3 lock-on value at all.** Range, camera distance, look-point height, break distance, auto-acquisition cone angle. Structure only. (§8.3)
2. **Actual `AtkParam.HitStopTime` values.** The field exists and is in seconds. I have zero values. My "DS3 barely uses hitstop" conclusion rests on a modder's prose ("1 and 3 are negligible"), not on data. (§6.3)
3. **Roll distance in metres**, and whether roll distance or i-frames differ by direction (forward / back / strafe). Only the qualitative "fast rolls go farther in the same duration".
4. **Sprint stamina drain per second.** Three searches, nothing. The wikidot stamina page explicitly does not list it.
5. **The input-buffer accept window in frames,** per action. I established the *mechanism* (per-animation TAE-gated queue) from a modder's first-hand statement, but not a single window length. The "3+ seconds" figure is folklore — repeated everywhere, demonstrated nowhere, and mechanically misleading.
6. **Total roll animation length.** I have when each action unlocks (up to guard at 50), not when the animation returns to neutral.
7. **The frame-data sheets' column legend.** Neither sheet has one. My "cancels are measured from end of active" reading is an inference from internal consistency (negatives, zeroes, plausible totals). It could be wrong by a fixed offset. **This is the single assumption in this document most likely to be wrong, and it affects every recovery number in §4.**
8. **Patch currency.** The best frame data available is **Regulation 1.08 and 1.06.1**. DS3's final regulation was ~1.35. The community's own resource index carries the warning that this is "old information. Stuff is different from current version." Roll i-frames are separately corroborated at current version by the wikidot page; individual weapon numbers are not.
9. **Reddit is blocked in this environment** (403 to curl, policy-blocked to the browser). /r/darksouls3's "Dark Souls 3 Frame Data (Science Souls)" thread (id `4jvgoz`) and /r/onebros technical posts appear in my search results but I read none of them directly — only search-engine summaries, which I have not treated as evidence anywhere a number appears here.
10. **One of the two spreadsheets the wikidot hyper-armour page cites is dead** — `docs.google.com/spreadsheets/d/1TmKpp2lOOcHvoDnjB9P0LGDN71Np0Gr68tPQ8BkqxZ8` now returns "You can't access this item because it is in violation of our Terms of Service." Whatever was in it is gone.
11. **Roll, backstep, jump and kick stamina costs are single-sourced** (wikidot). I could not find them in the datamined `BehaviorParam_PC` table, which only carries weapon strokes.
12. **Weapon-class gaps in the newer sheet.** The 1.08 sheet's "Straight Swords" tab contains only Gotthard Twinswords; there is no Greatswords tab and no Halberds tab. I filled those from the older 1.06.1 sheet (Longsword, Moonlight Greatsword, Lucerne), so my straight-sword, greatsword and halberd numbers are one regulation older than the rest.
13. **Whether the 700 ms roll period equalling the 700 ms regen delay is intentional.** It is the most interesting number-pair in this report and I cannot prove it is anything but coincidence. The regen delay has exactly one measurement behind it.
14. **Whether the parry chart's "active" column and the frame sheets' "Active" column mean the same thing.** Startup values match exactly between them (Farron GS 12, Caestus 8, Small Shield 10, Medium Shield 12); active values sometimes differ by 2–4. They may be measuring the parry window versus the attack hitbox.

---

## 10. The five numbers I'd hand an implementer

If you get these five wrong the game will not feel like a soulslike, no matter what else you do.

**1 — Dodge i-frames: 26 ticks, starting at tick 0.**
Not 20, not 30, and critically **not after a startup**. The instant the dodge begins you are invulnerable, for 433 ms. Fast and mid rolls have the *same* invulnerability; only distance and act-out timing differ. Get the "starts at 0" part wrong and every dodge in the game feels like a lie.

**2 — Dodge period: 42 ticks (700 ms), with a 16-tick naked tail.**
You cannot dodge again for 42 ticks. I-frames end at 26. That leaves **16 ticks (267 ms) where you are committed and unprotected** — exactly the window a good boss's second hit lands in. That tail is the entire reason DS3 punishes panic-rolling. Delete it and the game becomes trivially safe.

**3 — Hitbox active window: 2–12 ticks (33–200 ms), typically 4.**
Under 7 % of the visual swing. The sword is a threat for two 30 Hz ticks of a one-second arc. This is the number designers get wrong most often, and getting it wrong makes a game feel unfair rather than heavy.

**4 — Cancel ladder, measured from the moment the hitbox closes: attack +0, roll +10, guard +16, move +24 ticks (straight sword).**
The order is the feel. You can *always* continue the offence immediately; retreating costs you. Scale the whole ladder with weapon weight (ultra greatsword: attack +22, roll +32, guard +34, move +42) and you have DS3's weight-class system without touching hitstop or screen shake.

**5 — Stamina regen delay: 42 ticks (700 ms), re-armed by every single spend; regen 45/s (0.75/tick); roll costs 16; full bar 160.**
The delay, not the rate, is the economy. Back-to-back actions recover nothing because each one resets the timer; one beat of disengagement recovers more than the action cost. Ten rolls empties a maxed bar in seven seconds. An ultra greatsword gets three dodges and two swings out of one bar. That ratio *is* the risk curve.

---

## Source index

Ranked by how much weight I put on them.

**Tier 1 — datamined game data or primary modding documentation**

- DS3 paramdefs (`ATK_PARAM_ST`, `NPC_PARAM_ST`, `LOCK_CAM_PARAM_ST`, `BEHAVIOR_PARAM_ST`, `EQUIP_PARAM_WEAPON_ST`, `TOUGHNESS_PARAM_ST`) — https://github.com/soulsmods/Paramdex/tree/master/DS3/Defs
- DS3 `BehaviorParam_PC` + `EquipParamWeapon` data and the game's own stamina formula, embedded in — https://soulsplanner.com/public/scripts/release/DarkSouls3/weaponSTM.min.js (page: https://soulsplanner.com/darksouls3/weaponstm)
- DS3 TAE / HKS / animation reference docs — https://github.com/vawser/Cinders-DS3/tree/master/%23%20Documentation/Vanilla (`Info - TAE.txt`, `Info - HKS.txt`, `Info - Animations.txt`)
- TAE format, and the 30 Hz tick statement — https://www.soulsmodding.com/doku.php?id=format:tae
- DS3 moveset-modding compendium (hit stop type, jump tables) — https://soulsmodding.com/doku.php?id=tutorial:modding-movesets-the-muffin-knowledge-compenium-ds3
- LockCamParam field semantics — https://www.soulsmodding.com/doku.php?id=ds1-refmat:param:lockcamparam
- AtkParam field list — http://soulsmodding.wikidot.com/param:atkparam
- NimbleSouls, a first-hand account of the input queue from someone who removed it — https://www.nexusmods.com/darksouls3/mods/1762

**Tier 2 — community frame data with an explicit clock**

- "Dark Souls 3 Regulation 1.08 Frame Data" — https://docs.google.com/spreadsheets/d/1HebtulqF41iLC4jQQHyKejrReK5V9DmBdPdp9ZVHk3s/
- "Dark Souls 3 Regulation 1.06.1 Frame Data" — https://docs.google.com/spreadsheets/d/1OczX3fBJc8Ubb_3AOVajRlkE5GgShFISdgaOPjhmqs0/
- Wikidot combat mechanics, i-frame table headed `Action (60 FPS)` — http://darksouls3.wikidot.com/combat-game-mechanics
- Fextralife parry frame chart image headed `60 FPS` — https://static0.fextralifeimages.com/file/darksouls3/thumb/d/d1/Parryframesds3.png/2000px-Parryframesds3.png (page: https://darksouls3.wiki.fextralife.com/Parry)
- Wikidot hyper armour frame ranges — http://darksouls3.wikidot.com/hyper-armour
- Wikidot poise health tables — http://darksouls3.wikidot.com/poise
- Wikidot stamina costs and regen modifiers — http://darksouls3.wikidot.com/stamina

**Tier 3 — wiki prose, single measurements, folklore**

- Fextralife Poise (formulas, reset rules) — https://darksouls3.wiki.fextralife.com/Poise
- Fextralife Stamina (regen, soft cap, negative floor) — https://darksouls3.wiki.fextralife.com/Stamina
- Fextralife Carthus Bloodring (i-frame counts in 30 fps + seconds) — https://darksouls3.wiki.fextralife.com/Carthus+Bloodring
- Fextralife Controls (button map, roll/dash/backstep on one button) — https://darksouls3.wiki.fextralife.com/Controls
- Stamina regen delay, 0.70 s, one poster's 60 fps frame count — https://steamcommunity.com/app/374320/discussions/0/357284131784757229/
- Parry frame discussion with fractional frame values — https://steamcommunity.com/app/374320/discussions/0/1488861734093515248
- Input buffer anecdote thread (contains no numbers) — https://steamcommunity.com/app/374320/discussions/0/4345480979792047341/
- DS3 mechanics cheat sheet — https://github.com/gastevens/dark-souls-3-mechanics-cheat-sheet
- Community resource index with the "this is old information" warning — https://docs.google.com/spreadsheets/d/1xPnB3ivAKdGibKE9LT11pjS3LlyBGyX_IzEfIwkdDg0/
- Recovery cancel tutorial (technique exists; no frame data shown) — https://www.youtube.com/watch?v=Kfyc7dZq4ug
