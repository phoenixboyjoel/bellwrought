# Wave H, lane H-R2 — why a Dark Souls 3 hit feels heavy, and why moving feels weighty rather than sluggish

Research only. One file written, nothing else touched.

## How to read the evidence markers

Every claim below carries a tier. The tiers are not decoration — the owner's standing rule
("do not hide weak animation with particles, hit-stop, shake, zoom or darkness; fix root causes")
can only be applied if you can tell a measured fact from a YouTube assertion.

| Marker | Meaning |
|---|---|
| `[SCHEMA]` | Read directly out of FromSoftware's own shipped data-format definitions (the community `Paramdex` XML defs for `regulation.bin`). This is the game telling you what fields it has. Strongest tier available to me without owning the decrypted param values. |
| `[DEV]` | A developer of the game in question said it, on the record. |
| `[MEASURED]` | Somebody counted frames, ran a controlled experiment, or published a formula derived from game data. |
| `[PRACTITIONER]` | A working developer wrote a how-to. Real expertise, but about *their* game, not DS3. |
| `[COMMUNITY]` | Wiki / speedrun / frame-data consensus. Usually right, occasionally self-contradictory — noted where it is. |
| `[ESSAY]` | A blogger or video essayist asserted it. Weakest tier. Used only where nothing better exists, and flagged. |
| `[INFERENCE]` | Mine. Reasoned from the above, not observed. |

I could not decrypt or obtain DS3's `regulation.bin` param **values**. Everything marked `[SCHEMA]`
tells you the field exists and what it means; it does not tell you the number FromSoftware typed into it.
That limitation is load-bearing and is repeated in *What I could not establish*.

---

## 1. The ranked table — contribution to perceived weight, most to least

Ranking is mine `[INFERENCE]`, built on the evidence in §3–§10. Section 2 confronts the one
quantitative study that disagrees with me.

| # | Contributor | Verdict | One-line justification |
|---|---|---|---|
| 1 | **Post-contact commitment (recovery you cannot cancel, paid for in stamina)** | `ROOT CAUSE` | Weight is the felt cost of moving a mass you cannot stop; a swing you can abort is a swing with no mass. Sloclap names this directly: "commitment through stamina and recovery" `[DEV]`. |
| 2 | **Attack animation timing: long start-up, acceleration into contact, held end pose** | `ROOT CAUSE` | The only thing on screen that can actually *show* mass. Death's Gambit's dev names long start-up as the genre-defining difference `[DEV]`; Demon's Souls' own mocap performer describes a five-stage pose-first structure with recoveries "short for light attacks, long for heavy ones" `[DEV]`. |
| 3 | **The victim's reaction, chosen by the attacker's data** | `ROOT CAUSE` | FromSoft's attack row literally carries `dmgLevel`: "determines which damage motion is played on the enemy when you attack" `[SCHEMA]`. The hit is *read off the target*, not off the attacker. |
| 4 | **Typed knockback with a hold time and a decay time, not a single impulse** | `ROOT CAUSE` | `KNOCKBACK_PARAM_ST` has eleven named knockback classes, each with its own `ContTime` and `decTime` `[SCHEMA]`. The *shape* of the push over ~0.3 s is what reads as force. |
| 5 | **Impact audio keyed on (attack strength × attack direction × target material), with variants** | `ROOT CAUSE` | `atkPow_forSfxSe` "attack strength [SFX/SE]" and `atkDir_forSfxSe` "attack direction [SFX/SE]" each offset a digit of the effect ID; `HIT_EFFECT_SE_PARAM_ST` is a 20-material × 8-variant table of impact sound IDs `[SCHEMA]`. Sound is the *evidence* that a collision happened, not garnish on it. |
| 6 | **Poise / hyper-armour: whether a hit interrupts, and whether *yours* does** | `ROOT CAUSE` | `AtkSuperArmor` + `TOUGHNESS_PARAM_ST{Toughness, DamageLvlThreshold}` `[SCHEMA]`. A heavy weapon that plows through a light hit *is* heaviness expressed as a rule, not an effect. |
| 7 | **Root motion: the weapon drags the body, and the body's translation is the animation's** | `ROOT CAUSE` | TAE event 236 is literally `RootMotionReduction`, "able to reduce how far animations actually move" — i.e. the animation owns translation and code only scales it `[SCHEMA]`. |
| 8 | **Movement accel/decel ramps, turn-rate limits, turn-in-place clips** | `ROOT CAUSE` | Souls characters have a measurable acceleration period from stand → run → sprint `[COMMUNITY]`; `MOVE_PARAM_ST` carries `turnL/turnR/largeTurnL/largeTurnR` plus `turnNoAnimAngle / turn45Angle / turn90Angle` thresholds `[SCHEMA]`. |
| 9 | **Attack tracking limits during the swing (how much you can steer mid-attack)** | `ROOT CAUSE` | TAE event 224 is `Set Character Rotation Speed` — per-animation rotation authority `[SCHEMA]`. Tracking is the difference between "the sword has its own inertia" and "the sword is a cursor". |
| 10 | **Weapon bounce / Instability against world geometry and shields** | `ROOT CAUSE` | DS3's `Instability` state, announced by "a deep, reverberating 'thunk'", triggered by weapon bounce against walls or shields `[COMMUNITY]`. The world pushing back is free weight. |
| 11 | **Hit-stop** | `GARNISH` (threshold, not scale) | It exists in DS3 as a per-attack `f32 HitStopTime` in seconds `[SCHEMA]`, but FromSoft's documented magnitude anchor is 0.08 s `[MEASURED, Elden Ring, one attack family]` — roughly 5 frames, vs. Smash Ultimate's 15-frame cap `[MEASURED]`. Going 0 → some is large. Going some → more buys almost nothing and starts eating responsiveness. |
| 12 | **Controller rumble** | `GARNISH` | Authored per attack (`RumbleId0..3`) `[SCHEMA]`, so FromSoft thinks it is worth the fields; but it does not exist on keyboard/mouse, and the game does not stop feeling heavy there `[INFERENCE]`. |
| 13 | **Impact VFX (sparks, blood, decals)** | `GARNISH` | `HIT_EFFECT_SFX_PARAM_ST` gives 16 VFX IDs per row `[SCHEMA]`. Useful for *localising* the hit in space. Contributes near-zero to *weight* — sparks look the same whether the sword weighs 2 kg or 20. |
| 14 | **Camera shake on a normal connecting melee hit** | `GARNISH` — and DS3 essentially does not do it | No camera/quake/shake field exists anywhere in DS3's param schema `[SCHEMA]`. FromSoft's screen shake is reserved for things hitting the *ground*, ripostes, and specific arts, and only became conspicuous in Elden Ring `[COMMUNITY]`. |
| 15 | **Slow-motion, hit-zoom, FOV punch on contact** | `GARNISH` — DS3 does not use it in normal combat | Nothing in the schema; nothing in play. Present in God of War / Nioh / Hades lineage, absent here. |
| 16 | **Darkening / vignette / post-process punch on hit** | `GARNISH` | No evidence FromSoft does this on a melee connect at all. Listed so it can be explicitly ruled out. |

**The honest one-sentence answer the brief asked for**: a DS3 ultra greatsword feels heavy because of the
acceleration curve of an animation whose translation is root-driven, because ~0.5–1 s of un-cancellable
recovery follows contact and costs stamina you may not get back, because the target is forced into a
reaction tier that the attack itself selected, and because the impact sound was picked from a table keyed
by what you hit and how hard — and the hit-stop is a garnish worth somewhere in the region of 50–80 ms.

---

## 2. The study that disagrees with me, and why I still rank hit-stop at #11

The only quantitative work I found on this exact question is Lin, Duan, Wen & Cai, *"What Features
Influence Impact Feel? A Study of Impact Feedback in Action Games"*, arXiv:2208.06155 (2022)
`[MEASURED]`. It proposes a 19-feature framework, ranks 96 Steam action games by an NLP classifier
trained on 281,720 Chinese player comments (Naive Bayes, 88–92% test accuracy on 5,000 hand-labelled
comments), then inventories the top-8 and bottom-8 games' use of each feature. Its conclusion, verbatim:

> "we listed an inventory of the usage of features and found that hit stop, sound coherence, and camera
> control may strongly influence players' impact feel. A lack of dedicated design on one of these three
> features may ruin players' impact feel."

That puts hit-stop first. I still rank it eleventh. Four reasons, all of which should be checked rather
than trusted:

1. **It is a presence/absence inventory, not a magnitude study.** The finding is a floor effect: games
   that ship *no* hit-stop score badly. It says nothing about whether 80 ms is better than 200 ms. The
   authors' own phrasing — "a lack of ... may ruin" — is a threshold claim, not a gradient claim.
2. **Its corpus contains no soulslike.** The 16 analysed games are fighting games and beat-'em-ups
   (Guilty Gear Xrd, BlazBlue, KOF XIII, DBFZ, One Finger Death Punch at the top; Draw Slasher,
   Sacred Citadel, One Punch Man at the bottom). In fighting games hit-stop is not feedback, it is
   *mechanics* — it is the window that makes cancels possible `[MEASURED]`. Transferring the ranking
   to a third-person melee game is unvalidated, and the paper's own limitations section concedes the
   sample is small and monolingual.
3. **Its ranking signal is sentiment, which is confounded with overall game quality.** Guilty Gear Xrd
   ranking above Dissidia NT tells you many things besides impact feel.
4. **"Camera control" in the paper does not mean screen shake.** The paper defines *Camera Control* as
   "control of camera ... to draw player's attention to significant events like ultimate skills", and has
   a *separate* feature called *Camera Effect* = "camera shake and post-processing". Camera *shake* is not
   one of their top three. People cite this paper as evidence for screen shake. It is not.

**Reconciliation, which is the useful part**: hit-stop is a *threshold* garnish. The first 40–60 ms buys
you most of the legibility ("did that connect?"). Beyond ~100 ms you are paying in responsiveness and
in your ability to chain, and you are buying a different aesthetic (Monster Hunter) rather than more
weight. Capcom proved this empirically in both directions — see §5.

### Where else the received wisdom is wrong

- **"Dark Souls doesn't use hit-stop, it's pure animation."** False. `f32 hitStopTime` has been in
  FromSoft's attack param since Dark Souls 1, is present in Bloodborne, DS3, Sekiro, Elden Ring and
  Nightreign, and is *absent* from Demon's Souls (2009) `[SCHEMA]`. Dark Souls 2 is the entry the
  community singles out as lacking it — "If you don't have hitstop, like say, Dark Souls 2, then it
  weakens the impact of the hit perceptually, and makes it harder to tell a hit occurred" (Celia Wagar)
  `[ESSAY]` — and that is consistent with the schema.
- **"DS3 shakes the camera when you land a hit."** I found no evidence for it and schema evidence
  against it (§8). This is a modern-action-game habit being back-projected.
- **"More low end = more weight."** Incomplete. In the one controlled study I found on judging object
  properties from impact sound, *loudness* was the reliable cue and *pitch was not*: louder → heavier →
  perceived as bigger `[MEASURED]`. And DS3's own schema spends its complexity on **specificity and
  variation** (20 materials × 8 variants) rather than on bass `[SCHEMA]`.
- **"*The Art of Screenshake* is the game-feel bible."** Read its own ordering: screen shake is item 15
  of 28, and the list ends on *permanence*, *smoke permanence* and *meaningful consequences*
  `[MEASURED — the talk's own timestamps]`. It is a 2013 talk about a twin-stick shooter whose sprites
  have roughly no animation; every technique in it is a substitute for animation that does not exist.
  In a game that *has* good animation, most of its list is either redundant or actively destructive.
  It is the single most misapplied talk in the field and it directly contradicts the owner's rule — not
  because Nijman is wrong, but because he is answering a different question.
- **"Fat roll feels heavy because you lose i-frames."** The i-frame delta between roll classes is about
  one frame (community sources give 13/13/12 or a flat 12 `[COMMUNITY]`, and disagree). The felt
  difference is distance covered, the stamina-regen penalty, and the fact that it is a visibly different
  animation. Heaviness is coming from the clip and the economy, not from the invulnerability table.

---

## 3. Animation

### What the schema and the performers say

Demon's Souls' stunt coordinator and mocap performer **Eric Jacobus** — a primary source, and the same
five-stage framework later used in the best public DS3 enemy-attack breakdown — states it plainly
`[DEV]`:

> "each move has five stages: opening pose, anticipation ('antic'), attack, recovery, and end pose."
> "Anticipations should match the attacks so that they can be anticipated by other players."
> "Recoveries are short for light attacks, long for heavy ones."

Two more things from the same piece matter more than they look:

> "Rather than performing brutal, character-infused attacks, Gavin directed me to be character-less and
> focus instead on final poses."

> "Gavin and Chris took great pains to ensure the weight of the weapons could be felt by the player,
> which sometimes required using some seriously heavy prop weapons."

That is the whole thesis of Souls attack animation in two sentences: **pose-to-pose, not
character-to-character**, and **the performer is actually fighting a real mass**. Jacobus also reports
having to relearn how to move over ~18 months because moves had to be playable — too slow or too fast
broke the game `[DEV]`. Cheap imitations of this look like "a nice swing"; the real thing looks like a
sequence of clearly held silhouettes with an acceleration between them.

Miyazaki, on the difficulty of specifying this `[DEV]`:

> "the feel and the weight of something isn't easy to put into words"
> "I actually acted the motion out for the animators but when they showed me the finished animation, I
> didn't like it."

### What distinguishes a DS3 swing from a generic action-game swing

| Property | DS3 | Generic action game |
|---|---|---|
| Start-up length | Long and readable. Death's Gambit's Jean Canellas `[DEV]`: "Souls-likes usually have attacks with a high amount of start-up frames before an attack deals damage" — explicitly contrasted with "fast attacks that sometimes come out in a few frames, and this usually feels much more immediately rewarding." | Short; the reward is immediacy. |
| Acceleration into contact | The hitbox activates for a short window near peak speed. The community DS3 breakdown puts the active window at roughly 2–4 frames for enemy attacks, with hitboxes authored several times larger than the weapon mesh so the short window still connects `[ESSAY]`. | Long active windows, slower blade, forgiving. |
| End pose | Held. It is a *pose*, with a minimum duration — the same breakdown gives ≥240 ms when the end pose is meant to bait, ≥170 ms when it is meant to confirm "that's over" `[ESSAY]`. | Immediately blended out into idle. |
| Translation | Root-driven. `RootMotionReduction` (TAE 236) exists specifically to *scale down* how far an animation moves you `[SCHEMA]`, which only makes sense if the animation is authoritative. | Code-driven velocity with the animation played on top; this is the #1 cause of weightlessness. |
| Rotation during the swing | Limited per-animation by TAE 224 `Set Character Rotation Speed` `[SCHEMA]`. | Full turn authority, or snap-to-target. |
| Body participation | Hips lead, weapon lags, feet replant. Evidenced indirectly but strongly: the mocap was performed with heavy props by a stunt professional, in a pose-first direction `[DEV]`. | Upper-body-only clip layered over a locomotion blend. |

### The single most transferable animation note

From Peyman Massoudi's practitioner write-up on hit animation `[PRACTITIONER]`: hit reactions should
"start very quick but end slowly", because "the incoming attack has high kinetic energy and it makes the
victim to accelerate in the direction of the attack" — and use **zero cross-fade time** for immediate
transitions, which is what avoids the "floaty" feeling. In Unity terms: a `CrossFade` default of 0.3 s
`[COMMUNITY: Unity docs]` on a hit reaction will destroy every other thing you do. Impact transitions
want 0–0.05 s. This is the cheapest weightlessness bug in the industry and it is invisible in a
frame-by-frame art review because the clips themselves are fine.

---

## 4. Commitment — how much of "weight" is really "consequence"

**Most of it.** This is the part the brief's hypothesis gets right.

- Sloclap (Absolver, Sifu), on what defines the genre: "deliberate combat" with a high level of
  "commitment through stamina and recovery" `[DEV]`.
- In DS3 the swing itself is not cancellable. Animation cancelling as it existed in DS2 was removed
  `[COMMUNITY]`. What remains is an **action queue**: inputs pressed during a locked animation fire
  when you recover, which the community reads as deliberately punishing mashing `[COMMUNITY]`.
- The poise/hyper-armour window is authored *inside* the commitment: DS3's hyper-armour frames sit
  "during the second half of Startup Frames and the first half of Active Frames" `[COMMUNITY frame
  data]`, with poise health reset to 80% at the start of each new swing's hyper-armour `[COMMUNITY]`.
  So the reward for committing to a heavy weapon is: your commitment cannot be taken away from you by a
  light hit. Commitment and weight are the same mechanism, viewed from either end.
- Counter-hits pay you 30% extra for hitting someone who is committed `[COMMUNITY]`. The economy is
  built on the commitment.

### The counter-example that proves the axis: Lords of the Fallen (2023) v1.7

Hexworks shipped a soulslike that reviewers and players read as unresponsive, then published a patch
that fixed "feel" *without touching the art* `[DEV]`:

> "Based on ongoing community feedback and rigorous testing, we've made a notable upgrade to the combat
> system to improve character control, fluidity, and responsiveness."
> "The dodge/animation cancellation window has been increased to allow for more responsive, satisfying
> and accurate evasion."
> "Roll distance has been refined for greater player control and predictability."
> "Stamina depletion has been recalibrated across the board to allow for more fluid and responsive
> character control."

Read carefully, that is a game that had **commitment without precision** and fixed it by making the
*boundaries* of commitment legible and by giving back a cancel window on the defensive action only. It
did not reduce attack commitment. This is the correct direction of travel: keep the attack
un-cancellable; make the escape hatch crisp.

### The distinction the brief asked me to nail: latency vs. commitment

Ilyse Travis's analysis of the Souls dodge roll is the best writing I found on this `[ESSAY, but
rigorous]`:

> "minimizing the friction between the player and the interface, or in other words their in-game avatar"
> "Vulnerable frames of animation are almost entirely back-loaded on the action. It's the recovery time
> where the player places themselves at risk."
> "Actions like these are at their best when it feels less like the button pushing and the dodge-rolling
> is separate, but rather that they are synonymous."

Her key observation is that the roll has **no anticipation at all** — the character "practically flops
into their dodge roll with almost no transition", and i-frames start almost immediately. Souls
deliberately removes anticipation from the player's *defensive* action while keeping long anticipation
on the player's *offensive* action and on every enemy action.

That asymmetry is the whole trick:

- **Anticipation on an attack** = weight. You chose this; the cost is visible before it lands.
- **Anticipation on a dodge** = input lag. You did not choose to be hit; a wind-up here is punishment
  for the *game's* slowness.
- **Vulnerability back-loaded into recovery** = consequence without unresponsiveness.

Steve Swink's framing supports this from the other end `[COMMUNITY summary of Swink]`: his three
building blocks are real-time control (a response cycle under ~100 ms), simulated space, and polish —
and polish is defined as the layer that "sells" the first two without changing the simulation. Weight
lives in blocks 1 and 2; every item in my `GARNISH` column lives in block 3.

Jonathan Cooper's *Five Fundamentals of Video Game Animation* names the same split: his first
fundamental, **Feel**, decomposes into "Response, Inertia & Momentum, and Visual Feedback"
`[PRACTITIONER]`. Response and inertia are separate axes. You can max both. Sluggish games conflate
them.

---

## 5. Hit-stop / hit pause

### Does DS3 use it? Yes — and here is the field

Read out of the shipped param definitions `[SCHEMA]`:

```
DS3  DS3/Defs/ATK_PARAM_ST.xml    <Field Def="f32 HitStopTime" />
DS1  DS1/Defs/AtkParam.xml        <Field Def="f32 hitStopTime">
                                    <DisplayName>ヒットストップ時間[s]</DisplayName>
                                    <Description>ヒットストップの停止時間[s]</Description>
                                    <Minimum>0</Minimum> <Maximum>10</Maximum>
```

(*"Hit-stop duration [s]"*, range 0–10 seconds, authored per attack row.)

Presence across the family, from the same source:

| Game | `hitStopTime` present? |
|---|---|
| Demon's Souls (2009) | **No** |
| Dark Souls 1 / Remastered | Yes |
| Dark Souls 2 / SotFS | **No** (no `AtkParam.xml` with the field in the defs; matches community reports) |
| Bloodborne | Yes |
| Dark Souls 3 | Yes (`f32 HitStopTime`) |
| Sekiro | Yes — **split into two fields** |
| Elden Ring / Nightreign | Yes |

### Attacker, target, or both?

Sekiro is the Rosetta stone here, because it is the entry where FromSoft split the field `[SCHEMA]`:

```
SDT  f32 hitStopTime            DisplayName: ヒットストップ時間_攻撃側[s]      ("attacker side")
                                Description: この攻撃がヒットしたときに、攻撃したキャラがヒットストップする時間[s]
                                ("time the ATTACKING character hit-stops when this attack hits")
     f32 hitStopTime_Defencer   DisplayName: ヒットストップ時間_防御側[s]      ("defender side")
                                Description: この攻撃がヒットしたときに、被弾したキャラがヒットストップする時間[s]
                                ("time the character who was HIT hit-stops when this attack hits")
                                Increment: 0.1
```

So Sekiro — the game whose entire combat identity is the clash — needed asymmetric freeze for attacker
and defender. DS3, DS1, Bloodborne, Elden Ring and Nightreign each carry a single value. Whether that
single value freezes both parties or only the attacker is **not stated in the schema**; I infer both,
because a one-sided freeze would desync the collision visually, but I did not verify it `[INFERENCE]`.
For an implementation, a global freeze is the simpler and safer default.

### Magnitude

This is where I have the weakest number in the report. The only concrete FromSoft value I could
source: Elden Ring modding documentation states that a family of `AtkParam_Pc` rows (303401300–
303401310, the bullets behind one weapon art) carry a **default hitstop of 0.08** — 80 ms, ~4.8 frames
at 60 Hz — and that setting it to 0 removes the hit-stop `[MEASURED, but for one attack family in a
different game]`.

Comparison anchors, all measured:

| Game | Hit-stop magnitude | Source tier |
|---|---|---|
| Elden Ring, one bullet family | **0.08 s (~5 f)** | `[MEASURED]` |
| Smash Ultimate | `⌊(damage × 0.65 + 6) × modifiers⌋`, **15-frame cap** in normal play (30 absolute). A 15% move ≈ 15 f ≈ **250 ms**. Melee's equivalent was 8 f. "Hitlag is at its lowest in Melee, and has since increased" | `[MEASURED]` |
| Street Fighter 2 | Hit-stop extends the 5-frame cancel window "to like 10 frames" — i.e. hit-stop is *mechanics*, not feedback | `[ESSAY, Celia Wagar]` |
| Monster Hunter World / Wilds | Long enough that Capcom's own director says non-Japanese players found World "too weighty and the animations too slow" and reduced it — then put it back after veterans revolted | `[DEV]` |
| Practitioner default for "screen pause" | 100–300 ms combined with shake | `[PRACTITIONER, davetech]` |
| Kingdom Under Fire | "a couple of frames" of frame freezing | `[PRACTITIONER]` |

### The Monster Hunter Wilds episode is the best available evidence on this whole question

Director **Yuya Tokuda** `[DEV, via PC Gamer / GamesRadar reporting of Capcom's own dev videos]`:
hit-stop was noticeably reduced across all 14 weapon types in the Wilds beta; part of that reduction was
intentional and part was an artefact of the beta being an older build with triggers unimplemented. The
*intentional* part was driven by Monster Hunter World feedback, "especially from players outside Japan
who felt that the game was too weighty and the animations were too slow." Beta players then gave "very
positive feedback" saying they missed the hit-stop from past titles, and Capcom re-tuned it up before
launch.

Two conclusions, and they point in opposite directions, which is exactly why this is useful:

1. Hit-stop magnitude is a **genre-aesthetic dial**, not a quality dial. Monster Hunter's audience
   experiences long hit-stop as the game's identity. Western action-game audiences experienced the same
   dial as sluggishness.
2. Capcom's team explicitly conflated "too weighty" with "animations too slow" in the feedback they
   received — which is the failure mode this report exists to separate. Weight and slowness are not the
   same thing, and players will report them with the same words.

**For Bellwrought**: DS3 is not a hit-stop game. Budget 40–80 ms for a heavy, ~30–50 ms for a light,
and spend nothing further on it.

---

## 6. The audio

I agree with the brief that this is the most underrated contributor. Here is what I can actually
defend, and what I cannot.

### What DS3 itself does — from the schema

Three fields in the attack row decide which impact sound plays `[SCHEMA]`:

```
u8  atkPowForSfxSe   "攻撃強度[SFX/SE]"  Attack strength [SFX/SE]  — offsets digit 6 of the effect ID
u8  atkDirForSfxSe   "攻撃方向[SFX/SE]"  Attack direction [SFX/SE] — offsets digit 4 of the effect ID (max 8)
u8  damageLevel      → the victim's reaction motion tier
```

and the lookup they index is `HIT_EFFECT_SE_PARAM_ST`, which is a matrix:

```
H00_HitEffectSeId0 .. H00_HitEffectSeId7
H01_HitEffectSeId0 .. H01_HitEffectSeId7
   ...
H19_HitEffectSeId0 .. H19_HitEffectSeId7      = 20 materials × 8 sound IDs = 160 per row
```

Read that as a design statement. **The sound of a hit in DS3 is a function of three things — how hard
the attack is (authored, not derived from damage), what direction the blade travelled, and what material
it hit — and each cell has up to eight variants** so that repeated hits do not machine-gun the same
sample. `HIT_MTRL_PARAM_ST` and `SE_MATERIAL_CONVERT_PARAM_ST` exist alongside to map surfaces onto
those material columns; `HIT_EFFECT_SFX_PARAM_ST` does the same thing for the visual with 16 IDs per
row. `FOOT_SFX_PARAM_ST` and `OBJECT_MATERIAL_SFX_PARAM_ST` extend the same scheme to footsteps and
props.

The other important audio fact about DS3's weight vocabulary is **Instability**, a state the game
announces with "a deep, reverberating 'thunk' sound effect", entered by (among other things) bouncing
your weapon off a wall or a shield `[COMMUNITY]`. There is a dedicated low-frequency sound whose only
job is "your mass just met something that did not move."

DS3's audio runs on FMOD sound banks (`.fsb`), split into `fdp_main`/`fdp_smain` for core sounds
including weapon-on-flesh, `fdp_m##`/`fdp_sm##` per map, `fdp_c####` per NPC, and `fdp_v##` for voice
`[COMMUNITY, modding documentation]`. Enemy vocal reactions therefore live in a *different bank* from
the impact — they are authored as their own layer, not baked into the hit sound.

### What makes an impact read as "heavy" — layering

The practitioner consensus is a four-layer stack `[PRACTITIONER]`:

1. **Swing / whoosh** — motion through air. Carries speed and mass before contact. Fires on the
   animation, not on the hit.
2. **Material scrape / metal** — identifies the weapon.
3. **Impact** — the collision itself, material-specific (metal vs cloth vs flesh).
4. **Enhancers** — gore, elemental, sub layers. "the sword sound is pitched down and reverb is added
   to give it more weight."

Jiesang Song (Kingdom Under Fire) gives the same stack in a games-specific form `[PRACTITIONER]`:
**weapon whoosh + attacker grunt + impact sound + victim scream**. Note that two of those four are
*vocal*, and one belongs to the victim. See §7.

Envelope shape, which is the part people skip: a heavy impact is a **coincident transient across bands**
— sub boom, low-mid thump, and a mid-high tick whose transients all land on the same sample — followed
by a decaying body and a room tail. "if the transient or body portion of each layer falls at the same
time, you will generally have a particularly loud and punchy hit as the sound fills so many frequency
bands simultaneously" `[PRACTITIONER]`. If your layers are 20 ms apart, you get a flam, and a flam reads
as *weak and cheap*, not heavy.

God of War Ragnarök's team handled the mix side with Wwise HDR "mainly for clearing out Transient
information", and a threat system where "the things that were directly attacking you were in focus and
the things that were not were deprioritized" `[DEV, Michael Kent]`. Bryan Higa's rule for weapon
identity: make each impact "so identifiable that they could be used as onomatopoeia if translated into
comics", and for the Leviathan Axe specifically, "more low end to help it pop" `[DEV]`.

### What the perception literature actually supports

- Listeners **can** judge material and hardness from impact sound, but their judgements are driven by
  spectro-temporal cues — rate of change of spectral centroid and loudness, and the *duration of
  contact* — rather than by a clean "material" percept. Giordano & McAdams found listeners systematically
  mis-assign material and instead infer size `[MEASURED, peer-reviewed]`.
- For judging object properties from impact sounds, **loudness beat pitch**: "loudness appears to be a
  reliable and relatively salient indicator of object size ... when paired with a salient visual
  stimulus, loudness carries much more impact than does pitch", with louder → heavier → perceived
  bigger `[MEASURED]`.
- On a closely related question, a 2020 conference paper comparing Metal Gear Rising and Sekiro sword
  sounds found Sekiro's were built on *real* recorded sound while MGR's were fantasy-synthetic, and that
  exaggerating the real source produced positive user response `[MEASURED, small conference study —
  I could only read the abstract; see *What I could not establish*]`.

**Practical translation**: heaviness in audio comes from (a) a loud, wide-band, perfectly coincident
transient, (b) a contact duration that is longer for softer/heavier collisions, (c) *specificity* — the
right material, and (d) enough variants that the ear never notices it is a sample. Reaching for a
sub-bass layer is the fourth thing you should do, not the first.

### Frequency bands, stated as a working recipe (synthesised, `[INFERENCE]` from the above)

| Band | Role | Failure if missing |
|---|---|---|
| 40–90 Hz | Body/sub. Sells mass and the room. | Reads thin and toy-like. |
| 90–250 Hz | The "thump". Where perceived weight lives for most listeners on most speakers. | Reads like a click, not a blow. |
| 250 Hz–1.5 kHz | Material body and resonance. Carries *what* you hit. | Every hit sounds like every other hit. |
| 2–6 kHz | Transient bite. Tells you *when*. | The hit feels late even when it isn't. |
| 6 kHz+ | Debris, air, scrape detail. | Sterile. |

Envelope: attack < 5 ms; a body of 40–120 ms scaled with weapon class; tail authored per space.
Longer *contact* (slower attack, longer body) reads as softer/heavier material; shorter contact reads as
harder/lighter `[MEASURED, Giordano & McAdams]`.

---

## 7. The target's reaction

**This is the part most weightless games have not built at all**, and it is the highest-leverage item in
the report after commitment.

FromSoft's data says the attacker chooses the victim's performance. Elden Ring's `dmgLevel` field, with
its own description `[SCHEMA]`:

> `u8 dmgLevel` — 「ダメージレベル」 — "攻撃したとき、敵にどのダメージモーションを再生するか？を決める"
> ("Determines which damage motion is played on the enemy when you attack.")

DS3 carries the same field plus `damageLevelParameter` `[SCHEMA]`. Next to it sits
`KNOCKBACK_PARAM_ST`, which is not one number but **eleven named reaction classes, each with a hold
time and a decay time** `[SCHEMA]`:

```
damage_Min / damage_S / damage_M / damage_L / damage_BlowS / damage_BlowM /
damage_Strike / damage_Uppercut / damage_Push / damage_Breath / damage_HeadShot
guard_S / guard_L / guard_LL / guardBrake
  each with:  *_ContTime   (how long the knockback velocity is held)
              *_decTime    (how long it takes to decay)
```

So DS3 distinguishes a *strike* from an *uppercut* from a *push* from a *blow*, gives blocked hits their
own three-tier ladder plus a guard-break, and shapes each one over time with two authored constants.
That is a much richer vocabulary than "apply impulse, play flinch".

Whether the reaction plays at all is gated by poise: `AtkSuperArmor` on the attack vs
`TOUGHNESS_PARAM_ST { Toughness, DamageLvlThreshold, IsToughnessEffective }` on the target `[SCHEMA]`.
`DamageLvlThreshold` is the explicit knob for "how much poise damage before you move up a reaction
tier." In DS3's player-facing form, armour poise is a *percentage reduction* of incoming poise damage
during hyper-armour frames, computed as
`Received Poise Damage = Opponent's Poise Damage × (1 − Armor Poise/100)` `[COMMUNITY frame data]`.

**How much of "my hit landed" is the victim rather than the attacker?** I cannot give you a percentage;
nobody has measured it. What I can say with evidence: the attacker-side signal in DS3 is thin
(≈80 ms of freeze, a spark, a rumble ID, an unchanged swing arc), while the victim-side signal is thick
(a tier-selected reaction clip, a typed knockback with authored hold and decay, a material-selected
impact sound, a vocal reaction from a separate bank, a poise state change). The asymmetry in how much
authored data each side gets is itself the answer `[INFERENCE]`.

Corroborating practitioner statement `[PRACTITIONER, gamedeveloper.com]`: "For every attack action,
there must be a damage or defend reaction. If the player hits an enemy and there is no response then the
game will feel less responsive and attacks feel empty."

---

## 8. Camera — be skeptical, and the skepticism holds up

### During a swing

DS3's `LOCK_CAM_PARAM_ST` contains exactly these kinds of fields `[SCHEMA]`:

```
CamDistTarget, rotRangeMinX, lockRotXShiftRatio, chrOrgOffsetZ,
chrLockRangeMaxRadius, FovYChange,
MeleeAttackCaptureUpperLimitHeight, AttackCaptureLowerLimitHeight,
AttackAutoAcquisitionAngleRangeLeft,
MeleeAttackAutoAcquisitionCharacterRangeMaximumRadius, ...
```

Framing, distance, a FOV change tied to lock state, and — interestingly — **attack auto-acquisition**
radii and angles. The camera's combat job in DS3 is *target framing and soft-lock assistance*. There is
no shake, no kick, no punch, no recoil. Note also that these are the only two camera params DS3 ships
(`LOCK_CAM_PARAM_ST`, `DIRECTION_CAMERA_PARAM_ST`) — compare Dark Souls 2, which shipped
`CAMERA_EXFOLLOW_IMPACT_PARAM`, `CAMERA_ELASTIC_PARAM`, `CAMERA_BATTLE_PARAM` and eight more
`[SCHEMA]`. DS3 deliberately simplified.

### On a connecting hit

I searched every DS3 param definition for `quake`, `shake` and `vibrat`. **Zero matches** — the only
files in the entire multi-game Paramdex containing "quake" are Armored Core bullet params `[SCHEMA]`.
`ATK_PARAM_ST` has a `HitStopTime` and four `RumbleId`s and no camera field at all.

Absence from the schema is not proof of absence in the engine — camera shake could be driven by a TAE
animation event or by an FXR effect, and the TAE event table is explicitly incomplete ("many more that
we haven't even figured out yet") `[COMMUNITY]`. But the balance of evidence is clear.

### What FromSoft *does* shake the camera for

Player reports for Elden Ring and Nightreign `[COMMUNITY]`: screen shake fires "every time something
heavy hits the **ground**", most obviously on colossal-weapon slams and on heavy jump attacks that plant
the weapon in the floor; and on ripostes, which the "Cinematic Effects" setting can disable. Nobody
describes shake on an ordinary sword-into-enemy hit.

That is a *diegetic* rule and it is worth copying exactly: **shake the camera when the world is struck,
not when a creature is.** A greataxe into a stone floor moves the floor, and the camera stands on the
floor. A greataxe into a knight does not move the floor. This gives you the impact vocabulary without
violating the owner's rule, because the shake is now reporting a real event in the simulation instead of
decorating a weak one.

Practitioner nuance if you do implement it `[PRACTITIONER, davetech]`: directional "push out and elastic
back" reads as force; random rotation "looks a little comical"; a sine wave on X reads as *negation*
(like a head shake) and is the right vocabulary for a refused action, not a landed one; use diminishing
magnitude for longer shakes; keep bursts short so repeated hits do not stack.

---

## 9. Movement weight

### Acceleration and momentum

Souls characters do not reach speed instantly. Speedrunners document an acceleration period from stand →
run and run → sprint, with measurable male/female differences, and a known exploit: "the time of
acceleration/deceleration can be completely skipped if an upper body animation is performed during the
acceleration/deceleration period" (weapon toggle, block, two-hand) `[COMMUNITY, SoulsSpeedruns]`. That
last detail is the tell: **acceleration is implemented as a locomotion animation state, and taking the
upper body out of that state cancels it.** Movement weight in Souls is animation, not a physics drag
coefficient.

### Turn rate and turn-in-place

`MOVE_PARAM_ST` `[SCHEMA]`:

```
turnL, turnR, largeTurnL, largeTurnR          (animation IDs)
turnNoAnimAngle, turn45Angle, turn90Angle, turnWaitNoAnimAngle   (angle thresholds)
```

Explicit banding: below `turnNoAnimAngle` you just rotate; past 45° you play a turn; past 90° you play a
large turn. This is the classic root-motion turn-in-place setup, authored as data with thresholds.
**Caveat**: `MOVE_PARAM` is the character/AI movement table; I could not confirm the player character
resolves through the same rows (see *What I could not establish*).

### Roll classes — the *feel* difference, not the i-frame difference

| Equip load | Class | i-frames | What actually changes |
|---|---|---|---|
| < 30% | Fast | 13 (or 12 — sources disagree) | Greater distance and speed; same animation duration as medium |
| 30–70% | Medium | 13 (or 12) | Baseline |
| 70–100% | Fat | 12 | Short distance, visibly different clip, **−9 stamina regen** and roughly 20% lower stamina regeneration overall |
| ≥ 100% | Overloaded | — | Cannot roll |

`[COMMUNITY frame data — internally inconsistent on the exact i-frame counts, consistent on everything
else]`. Base stamina regen ≈ 45/s, dropping to ≈ 37/s above 69.9% load `[COMMUNITY]`.

The lesson: the i-frame delta across classes is about **one frame**. The *feel* delta is distance,
clip identity and the stamina economy. Anyone tuning roll feel by editing the i-frame count is tuning
the wrong number.

### How DS3 avoids sluggish while being slow

Five separable mechanisms, in order of importance `[INFERENCE, from the evidence above]`:

1. **Zero anticipation on defensive actions.** The roll starts on the input frame `[ESSAY, Travis]`.
2. **Vulnerability is back-loaded.** You are punished for the *end* of your action, never for the
   beginning `[ESSAY, Travis]`.
3. **The input queue.** Inputs pressed during a lock fire on recovery `[COMMUNITY]`. You are never
   "dropped"; you are delayed, predictably.
4. **Acceleration is short and skippable.** It is a real ramp but a ramp measured in a few hundred ms,
   and it exists to make the animation legible, not to model drag `[COMMUNITY]`.
5. **Attack auto-acquisition.** `MeleeAttackAutoAcquisitionCharacterRangeMaximumRadius` and friends
   `[SCHEMA]` steer your swing toward a plausible target so that slow attacks are not also imprecise
   attacks.

Cooper's framing again `[PRACTITIONER]`: "Feel" = Response + Inertia & Momentum + Visual Feedback.
DS3 maxes response and maxes inertia. Sluggish games trade one for the other because they implement
inertia *as* response delay.

---

## 10. Haptics / vibration

DS3 authors rumble per attack: `RumbleId0, RumbleId1, RumbleId2, RumbleId3` on the attack row, plus
`HitRumbleId` / `HitRumbleIdByNormal / Middle / Root` — "Vibration ID at the time of hit (-1 invalid)",
with separate IDs depending on *which part of the weapon* connected `[SCHEMA]`. FromSoft cares enough
to author rumble by weapon segment.

Practitioner detail worth copying `[PRACTITIONER, Kingdom Under Fire]`: a heavy sword striking the
ground gets "a strong but short thump"; a weapon scraping gets irregular rumble using *both* motors;
hit and miss get different effects. Mortal Shell's DualSense implementation was singled out for the
controller "gently thrumming when hitting an enemy's shield" `[ESSAY, review]`.

The research literature supports vibrotactile feedback improving self-reported immersion, perceived
realism and perceived performance in VR/desktop tasks `[MEASURED]`, but I found nothing measuring its
contribution to perceived *weight* of a melee hit specifically.

**On keyboard/mouse**: you have no haptic channel and no substitute for one. Do not attempt to
compensate with visual noise — that is precisely the failure the owner's rule forbids. The correct
compensation is **audio**, because audio is the only other non-visual channel you have, and because the
same evidence that makes audio the underrated contributor (§6) makes it the right place to spend the
budget. Treat controller rumble as a bonus layer on top of a build that already feels heavy in
headphones with a mouse in hand. Also: do not let rumble be the thing that distinguishes weapon
classes, or your KBM players will report that every weapon feels the same.

---

## What I could not establish

Not empty, and several of these matter.

1. **DS3's actual `HitStopTime` values.** I have the field, its type, its unit (seconds) and its range
   (0–10). I never obtained the decrypted `regulation.bin` values, so I cannot tell you what an ultra
   greatsword R1 is set to. My 40–80 ms recommendation is anchored on a single documented Elden Ring
   default (0.08) for a *bullet* family in a *different game*, plus the shape of the comparison anchors.
   If this number matters to a decision, it is worth an hour with Smithbox and a legally-owned copy.
2. **Whether DS3's single `hitStopTime` freezes attacker, defender, or both.** Inferred from Sekiro's
   later split into `hitStopTime` (attacker) / `hitStopTime_Defencer`. Not verified.
3. **Whether DS3 applies *any* camera displacement on a normal connecting melee hit.** I argue from the
   absence of camera fields in the entire DS3 param schema, and from ER/Nightreign player reports that
   shake is tied to ground impacts and ripostes. But TAE animation events and FXR effects can move the
   camera, and the TAE event table is explicitly incomplete. **This is my least-supported significant
   claim.**
4. **DS3 player attack frame data** (start-up / active / recovery, per weapon class). Community
   spreadsheets exist; I could not open an authoritative one. The 2–4-frame active window and the
   340 ms / 240 ms / 170 ms phase minimums come from one blogger's enemy-attack analysis (Jerry Zhang),
   who does not state his measurement method.
5. **Measured DS3 input latency in milliseconds.** Only forum claims (one thread asserts 150–200 ms on
   KBM). No Digital Foundry or instrumented measurement found. The "60–100 ms system response" figure
   in the Zhang article appears to be an estimate, not a measurement.
6. **Whether the player character resolves through `MOVE_PARAM_ST`'s turn-in-place thresholds**, or
   through a separate player locomotion graph. The param exists; its consumer is unconfirmed.
7. **Any on-the-record FromSoftware *audio* source about impact layering.** I found none — no
   interview, no GDC talk, no postmortem by a FromSoft sound designer about combat impact. Everything
   in §6 is either DS3's own data schema or other studios' practice (Sony Santa Monica, Kingdom Under
   Fire, freelance sound designers). Do not let anyone cite §6 as "FromSoft says".
8. **The Thiparpakul & Jiravansirikul Sekiro/MGR sword-sound paper** — I could read the abstract and
   secondary summaries only; ACM and Semantic Scholar both refused the fetch. Sample size and method
   unverified.
9. **Root motion vs. code-driven translation in DS3.** I infer root-motion authority from the existence
   of a `RootMotionReduction` TAE event. I did not see a statement or a measurement confirming that DS3
   attack translation is root-driven.
10. **Exact roll i-frame counts.** Community sources give both 12 and 13 for fast/medium. Nobody
    resolves it.
11. **Any postmortem in which a soulslike developer says "our combat felt weightless and here is what we
    changed".** The closest I found is the Lords of the Fallen 1.7 patch notes, which are marketing-toned
    patch notes, not a postmortem. Aggro Crab, Cold Symmetry, Thymesia's OverBorder and Lies of P's
    Round8 have all given interviews, but none contains a "here is what we got wrong first" on feel.
    This is a genuine gap in the public record.
12. **Whether the Lin et al. impact-feel findings transfer to third-person melee at all.** Their corpus
    contains no soulslike and no third-person action game of the DS3 type.

---

## The cheapest three changes with the largest effect

For a project that already has good art and good animation and still feels weightless. All three are
data-and-glue work; none requires re-animating anything.

### 1. Make the victim perform the hit, and give the attack authority over which performance

Right now, in most weightless builds, a hit is: damage number, one flinch clip, one impulse. Replace
with FromSoft's shape:

- A **reaction tier enum** authored on the attack (DS3's `damageLevel`), selecting one of 4–6 reaction
  clips: `Flinch` / `Stagger` / `Knockback` / `Launch` / `Knockdown` / `Guard-break`. Bellwrought
  already has `ReactionKind` and `InterruptClass ∈ {Light, Medium, Heavy, Grab}` in
  `IDamageable.ApplyReaction`, so this is mostly *authoring* the mapping rather than building it.
- A **knockback spec with three numbers, not one**: velocity, hold time, decay time (DS3's
  `*_ContTime` / `*_decTime`). A knockback that holds for 120 ms and then decays over 200 ms reads as
  force; one that is applied and immediately damped reads as a nudge.
- **Crossfade ≈ 0 into the reaction clip.** Unity's default `CrossFade` fade length is 0.3 s. On a
  hit reaction that is catastrophic and invisible in review. Audit every transition into a hurt state
  and set it to 0–0.05 s.
- Reaction clips authored per the practitioner rule: **start from an already-displaced pose, fast in,
  slow out.**

*Why this first*: it is the thickest signal in DS3 and the one most often entirely absent. It is pure
root cause — nothing here decorates a weak animation; it makes the *other* character animate.

### 2. Re-key the impact sound to (strength × direction × surface), with variants, and align the transient to the contact frame

Bellwrought already has `SurfaceFamily` on every hurtbox capsule
(`Flesh, Iron, Brass, Glass, Root, Stone, Mud, Cloth, Wax, Bone`) and `bw_contact_start/end` markers
baked into the clips. The missing pieces are small:

- Add an **impact strength tier** (derive from the existing `DamageClass`) and an **impact direction**
  (`Slash_H` / `Slash_V` / `Thrust`) to the attack row. That is DS3's `atkPowForSfxSe` and
  `atkDirForSfxSe` exactly.
- Build the lookup as a table, not as one clip per weapon. **≥4 variants per cell**; DS3 budgets 8.
- **Fire the transient on the contact tick**, not on an animation event placed by eye. A 2-frame
  early transient reads as "the sound is not connected to the hit" and no amount of low end fixes it.
- Layer discipline: swing (on the animation), impact transient + body (on contact, coincident to the
  sample), victim vocal (separate bus, separate timing, can be 30–80 ms late and should be).
- Add DS3's Instability trick: one dedicated low, long "thunk" for weapon-meets-immovable (wall, perfect
  guard, hyper-armoured boss). It costs one sound and buys an enormous amount of felt mass.

*Why second*: it is the highest-value-per-hour item in the whole report, it is the only channel that
works on keyboard/mouse, and it is a root cause — the sound is the *evidence* of the collision, not a
decoration of it.

### 3. Raise commitment, and pay for it entirely in input precision

- Extend post-contact recovery on heavy attacks and make the swing genuinely un-cancellable. This is
  the #1 contributor and it costs nothing but numbers in `attacks.json`.
- Pay the whole cost back on the *defensive* side: **zero anticipation on the dodge** (i-frames from
  the first tick, vulnerability back-loaded into recovery) and a **150–250 ms input queue** so a press
  during a lock always fires on the first legal frame. Bellwrought already has the input contract and
  a 60 Hz sim clock to hang this on.
- Do **not** add a general animation-cancel window on attacks. Lords of the Fallen 1.7 widened
  cancellation on *evasion* specifically; that is the version that works.
- While you are in there: cap `RequestHitStop` usage at 0.08 s rather than the contract's 0.14 s ceiling
  for ordinary hits, and reserve anything above that for Break/riposte. And make sure "reduced motion"
  zeroes the *camera impulse* without zeroing hit-stop — hit-stop is legibility, shake is decoration,
  and they should not share an accessibility switch.

**What not to do, explicitly**: do not increase hit-stop, do not add camera shake on a creature hit, do
not add hit-zoom, do not add a contact flash, do not darken the screen. Every one of those is in the
`GARNISH` half of the table, and DS3 uses at most one of them.

---

## Sources

Primary data (FromSoftware's own param format definitions, `soulsmods/Paramdex`, read directly):
`DS3/Defs/ATK_PARAM_ST.xml`, `KNOCKBACK_PARAM_ST.xml`, `TOUGHNESS_PARAM_ST.xml`, `MOVE_PARAM_ST.xml`,
`LOCK_CAM_PARAM_ST.xml`, `HIT_EFFECT_SE_PARAM_ST.xml`, `HIT_EFFECT_SFX_PARAM_ST.xml`,
`HIT_MTRL_PARAM_ST.xml`; `DS1/Defs/AtkParam.xml`, `BB/Defs/AtkParam.xml`, `SDT/Defs/AtkParam.xml`,
`ER/Defs/AtkParam.xml`, `DES/Defs/AtkParam.xml` — https://github.com/soulsmods/Paramdex

Developers on the record:
- Eric Jacobus (stunt coordinator/mocap, Demon's Souls 2020), PlayStation Blog, 2021-03-26 —
  https://blog.playstation.com/2021/03/26/what-demons-souls-can-teach-stunt-performers-about-human-movement/
- Yuya Tokuda (director, Monster Hunter Wilds) on hit-stop, via PC Gamer —
  https://www.pcgamer.com/games/rpg/monster-hunter-wilds-game-director-says-the-betas-missing-hitstop-has-already-been-tweaked-thanks-to-very-positive-feedback-from-hitstop-hungry-veteran-hunters/
- Pierre Tarno (Sloclap) and Jean Canellas (White Rabbit) on commitment and start-up frames, GamesRadar,
  2022-02-22 — https://www.gamesradar.com/what-is-a-souls-like-developers-explain/
- Hexworks, Lords of the Fallen v1.7 patch notes — https://www.rpgsite.net/news/16664-lords-of-the-fallen-version-1-7-update-npc-summons-combat-feel
- Miyazaki / Nakamura / Satake, *Dark Souls Design Works* interview — http://soulslore.wikidot.com/das1-design-works/
- Michael Kent & Bryan Higa (Sony Santa Monica), God of War Ragnarök audio — https://www.asoundeffect.com/god-of-war-ragnarok-game-audio/
- Jiwon Choi (Round8, Lies of P) — https://gamerant.com/lies-p-soulslike-combat-newcomer-veteran-interview/

Measured / experimental:
- Lin, Duan, Wen & Cai, *What Features Influence Impact Feel?*, arXiv:2208.06155 — https://arxiv.org/abs/2208.06155
- SmashWiki, Hitlag (formulas and caps) — https://www.ssbwiki.com/Hitlag
- Giordano & McAdams, *Perception and Synthesis of Sound-Generating Materials* — https://avanzini.di.unimi.it/downloads/publications/giordano_springer14.pdf
- *The Louder, the Longer: Object Length Perception Is Influenced by Loudness, but Not by Pitch* — https://pmc.ncbi.nlm.nih.gov/articles/PMC6969925/
- Elden Ring modding documentation giving hitstop default 0.08 — https://www.nexusmods.com/eldenring/articles/125 (Cloudflare-gated; read via search snippets only)

Practitioner:
- Jiesang Song, *Improving the Combat 'Impact' of Action Games* — https://www.gamedeveloper.com/audio/improving-the-combat-impact-of-action-games
- Peyman Massoudi, *The Role of Animations in Hit Effects* — https://www.gamedeveloper.com/programming/the-role-of-animations-in-hit-effects
- Jonathan Cooper, *The Five Fundamentals of Video Game Animation* — https://www.linkedin.com/pulse/five-fundamentals-video-game-animation-jonathan-cooper
- Dave Tech, *Analysis of Screenshake Types* — http://www.davetech.co.uk/gamedevscreenshake
- David Dumais, *The 4 Secret Layers Behind Epic Sword Sound Effects* — https://www.daviddumaisaudio.com/the-4-secret-layers-behind-epic-sword-sound-effects/

Community / essay (weakest tier, used as flagged):
- Jerry Zhang, *Anatomy of an Enemy Attack in Dark Souls 3* — https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3
- Ilyse Travis, *The Dark Souls Dodge Roll: Immediacy in Player Action* — https://parryeverything.com/2021/07/30/the-dark-souls-dodge-roll-immediacy-in-player-action/
- Celia Wagar, *Hitstop/Hitfreeze/Hitlag/Hitpause* — https://critpoints.net/2017/05/17/hitstophitfreezehitlaghitpausehitshit/
- Jan Willem Nijman, *The Art of Screenshake* (technique list and ordering) — https://theengineeringofconsciousexperience.com/jan-willem-nijman-vlambeer-the-art-of-screenshake/
- DS3 mechanics cheat sheet (poise, i-frames, stamina, counter) — https://github.com/gastevens/dark-souls-3-mechanics-cheat-sheet
- Fextralife, DS3 *Instability* — https://darksouls3.wiki.fextralife.com/Instability
- SoulsSpeedruns, *Character Acceleration* — https://soulsspeedruns.com/darksouls/character-acceleration
- Souls Modding Wiki, TAE animation events — http://soulsmodding.wikidot.com/format:tae
