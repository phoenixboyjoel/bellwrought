# Wave H — the authentic thing

Opened 2026-09-22 from Joel, after playing `bb49f1f`:

> "I want this to be an extremely polished SOULSLIKE EXPERIENCE something thats really really going to
> make players go WOW HOLY SHIT. no need for parry slop right now we just need that authentic DS3
> experience of fwacking your sword or magic or whatever into a boss and rolling and going back and forth
> with it until you or it goes down. needs that real dark dreary weight."

Eight lanes ran before anything was written: four researching Dark Souls 3 from primary sources, four
auditing what we actually ship. This spec is the reconciliation.

**Scope note on "no parry slop".** This aligns with the design contract rather than cutting against it.
`MASTER_PROMPT.txt` §17.1 assigns guard and perfect guard to **Dame Avel**, boss two. Morrowfang's own
§16.1 purpose leads with movement, facing, early-tracking-versus-commitment, and dodge timing. The beast
fight is the roll fight by design. Wave H therefore touches no guard or deflect tuning, and adds an
acceptance criterion that the fight must be winnable **without guarding at all**.

**Scope note on "or magic".** Read as "your chosen tool", not a request for a spell system. The slice is
three melee weapons (§1). No magic work is scheduled. Flagged here so the decision is visible rather than
silently assumed.

---

## 1. The clock question, settled

Every previous wave converted DS3 numbers by assumption. H-R1 settled it from the format documentation:
DS3's animation events sit on a **30 Hz** authoring grid but are stored as floating-point seconds, and the
good community frame-data artefacts are published in **60 fps frames — which is 1:1 with our 60 Hz tick**.

**Community frame data needs no conversion. Only wiki prose ("13 i-frames") needs doubling.**

Proven three ways, including two unrelated sources producing byte-identical numbers for the same parry.
Every DS3 figure below is in ticks and is directly comparable to ours.

---

## 2. The five numbers, and where we stand against them

| | DS3 | BELLWROUGHT | verdict |
|---|---|---|---|
| Roll i-frames, count | 26 t | 18 t | short |
| **Roll i-frames, START tick** | **0** | **6** | **wrong in kind** |
| Roll total period | 42 t | 37 t | close |
| Roll vulnerable tail | 16 t | 13 t | close |
| Roll cost, % of bar | 10% (16/160) | 22% (22/100) | 2.2x |
| **Stamina regen delay** | **42 t (0.70 s)** | **15 t (0.25 s)** | **2.8x short** |
| Stamina regen rate | 28% bar/s | 40% bar/s | 1.4x fast |
| Hitbox active window | 2-12 t, typically 4 | 6.6-12.6 t | acceptable |
| Cancel ladder off hitbox close | attack +0, roll +10, guard +16, move +24 | **all at +4.8** | no ladder |

Two of these are not tuning errors. They are category errors.

### 2.1 The roll is invulnerable from tick zero in DS3. Ours is not.

> "The instant the dodge begins you are invulnerable, for 433 ms. Get the 'starts at 0' part wrong and
> every dodge in the game feels like a lie." — H-R1 §10

Ours opens on tick 6. For the first 100 ms of a roll the player is **committed and unprotected**, having
pressed the defensive button. Wave G moved this from tick 10 to tick 6 and treated the animation read as
the authority. The animation read was the wrong authority: **DS3's roll is invulnerable before the body
has visibly moved at all**, and that is precisely why it reads as reliable.

This is also the whole of Joel's "no clear indication for when my roll i frames start and stop". In DS3 the
indication is that it starts when you press it. There is nothing to indicate.

### 2.2 The stamina economy is inverted, and Wave G moved it the wrong way

> "The delay, not the rate, is the economy. Back-to-back actions recover nothing because each one resets
> the timer." — H-R1 §10

DS3's regen delay is **42 ticks, re-armed by every spend**. Ours is 15. Wave G shortened it from 37 to 15
to fix a real bug (37 was bit-identical to the roll duration, so a chained roll regenerated on zero ticks).
The bug was real and the fix direction was wrong: the correct value was *longer*, not shorter.

Sustainable roll cadence: **DS3 one per 1.06 s, ours one per 0.80 s — we can roll 32% more often, each
roll costing 2.2x less of the bar in real terms.**

---

## 3. The finding that reframes the wave

Root re-ran `PlayerRollAgainstMorrowfangTests` on `bb49f1f` (`TestResults/PlayMode/20260922-001546.xml`):

| policy | rolls | i-frame dodges | dmg/min | deaths |
|---|---|---|---|---|
| never roll | 0 | 0 | 463.7 | 26 |
| **spam-roll, no timing** | **400** | **12** | **170.7** | **7** |
| roll on the tell | 124 | 14 | 295.7 | 16 |

**Rolling constantly beats rolling on the tell by 42%.** The i-frame columns are nearly identical (12 vs
14), so invulnerability is not what protects either arm. **Distance is** — spam ends 5.7-18.7 m out, the
tell arm 1.2-7.4 m.

Out of 400 rolls, twelve passed through an attack. **The invulnerability window three waves have re-tuned
is, in play, decorative.**

Why leaving works: past **14 m no phase-one branch is legal at all**; between 11 and 14 m the only legal
attack is the shoulder rush, which needs a 35° cone, has the kit's longest cooldown and its lowest weight.
And the player simply outruns the boss — **4.65 m/s against 4.2 m/s**.

This is the unified explanation. §2.2's cheap stamina makes spam affordable; §3's geometry makes it
effective. DS3 forbids the same strategy with the same two levers — a 42-tick regen delay that makes
panic-rolling unaffordable, and a 16-tick naked tail that makes it dangerous.

Full working: `Docs/WaveH/ROOT_exchange_arithmetic.md`.

---

## 4. The exchange, as a target

Morrowfang 1,180 HP; player 100 HP + three 42-heal phials = **226 effective**; mean boss hit 22.

**The player may be hit about ten times in the entire fight**, invariant to clear time. Against the
authored 3-7 minute first clear (`MASTER_PROMPT.txt:2351`) that is **1.5-3.5 hits per minute**.

A scripted roll-on-tell player currently takes 13.4 hits/min — 3.9x to 9.2x over budget.

**The health pool is correct and must not be touched**: 1,180 against measured output is a 2.54-minute
fight, exactly the fast end of the authored repeat-clear band.

---

## 5. Why the attacks feel weightless

Hit-stop is **not** the answer, and neither is anything else on Joel's forbidden list.

> "DS3 weight is ~80% animation timing + post-contact commitment + the victim's authored reaction."
> — H-R2

Our hit-stop is already correct: freezes the sim tick, both animators and both render roots, and
deliberately not the camera, particles or audio. Nothing is clamped. No input is eaten. **DS3's own
magnitude anchor is ~0.08 s and ours is 0.04-0.14.** There is nothing to win here.

There are also **zero camera-shake fields anywhere in DS3's param schema** — DS3 ships two camera params;
DS2 shipped eleven. Adding shake would move us away from the reference. (H-R2 caveats this properly:
absence of a param is not absence of a behaviour, since shake can be driven from an animation event.)

The gap is entirely in **what the thing being hit does**. FromSoftware's mechanism is `dmgLevel` — "determines
which damage motion is played on the enemy when you attack", i.e. *the attacker's data selects the victim's
animation* — alongside **eleven typed knockback classes**, each with its own hold and decay time.

What we ship instead:

1. **A 20-damage jab and a 96-break maul heavy differ by a 25% blend weight on a head nod.** The masked
   recoil layer is correct (24 of 63 bones: head, neck, jaw, collar, chain) but it is one clip at three
   weights. **The boss's body never moves for any player hit.**
2. **`morrowfang_hurt_heavy` — 42 ticks, full body — is authored and unreachable.** The only thing that
   triggers it is the boss running into a wall.
3. **The player's knockback is discarded** at `BossHealth.cs:143`. The two attacks that author it are ignored.
4. **The heavy-impact VFX can never fire from a player attack.** It gates on severity >= Heavy; boss hit
   reactions are always `None`. Measured: 11 hits, 1 heavy contact effect.
5. **The boss health bar snaps.** Direct fill write — no chip bar, no ghost bar, no tween.
6. **The player's own body does not acknowledge the hit.** Follow-through is frame-identical hit or whiff.
7. **The boss has no voice.** The boss cue publisher is implemented by one class — the practice dummy. All
   eleven of Morrowfang's authored telegraph cues are absent from the library (0/11); every tell falls back
   to a generic beep. **Boss death plays no sound at all.**

Correction on the record: root told Joel "the fight is silent". **That was wrong.** The impact audio is
real, procedurally synthesised, verified playing at HEAD, and discriminates weight across three tiers with
spectrally distinct surfaces (flesh ~99 Hz, brass ~262, iron ~855). What is missing is the boss's voice,
music and ambience — not the hit audio.

---

## 6. Why it does not dance

> "DS3 bosses do not run combos. They run a weighted roulette rebuilt at every decision — and after
> **every** action there is a second, independent dice roll against that attack's authored 'back off now'
> probability." — H-R3

In Gyoubu Oniwa every attack sets that probability to **100**. The rest itself is a weighted menu: guard,
do nothing, back-and-side, straight back, brief wait, backstep.

Wave G gave Morrowfang "circle out after three committed attacks" — a deterministic counter. The mechanism
is a **per-attack probability** with a weighted menu of what the rest looks like.

Three further rules, all implementable:

- **Strings self-terminate geometrically.** Middle links gate on distance *and* a ±90° cone; the finisher
  gates ±180°. Roll out of the cone and the string stops on its own; the swing that always comes out is the
  one the player learns as "it's ending".
- **Recovery is authored proportional to commitment** — corroborated from the mocap side by a performer on
  the Demon's Souls remake, not merely inferred.
- **Each attack carries its own tracking budget** (engine default 1.5 s / 20°), set to **0/0** for attacks
  meant to be dodged by direction.

**Our tells are already fine.** Recognition-then-choice reaction gives a **400-600 ms** budget on first
sight, compressing toward ~340 ms with familiarity. Morrowfang's first-attack tells run 420-1180 ms. Nobody
should "fix" them.

---

## 7. Why it is not dark and dreary

Measured off 22 stills rendered from the committed scenes at HEAD: **median luma byte 78, 95% below 94,
under 1% above 128, 0% above 192.** 96-99% of saturated pixels in a single orange band. The ground reads
brighter than the sky.

The arena is **not dark. It is mid, flat and orange.** Near-black is only 0.9-1.8% and that is authored flat
colour, not a lighting outcome — so the darks are *not* crushed. The problem is the opposite: everything is
jammed into a narrow band around mid-grey with **no highlights for anything to be dark against.**

- **The arena has no URP `Volume` at all** — the only playable room without one. Hub and Combat Lab both run
  Neutral tonemapping with bloom.

  > **CORRECTED 2026-09-22 by H5, and root had repeated the error to Joel with emphasis.** This section
  > originally said the arena "falls through to the stock `DefaultVolumeProfile`, which actively forces
  > Tonemapping = None and Bloom = 0". **That is false.** `PC_RPAsset.asset:95` points URP's **quality-level**
  > volume profile at `Settings/SampleSceneProfile.asset`, and URP 17 applies that as a third default layer
  > *after* the global one. Root verified it at `bb49f1f`: the guid matches, and that profile carries
  > **Tonemapping mode 1 (Neutral)**, **Bloom intensity 0.25** — and **an active Vignette at intensity 0.2 that
  > nobody in this repository authored**, which is the first effect `RESEARCH_atmosphere.md` §11 says not to
  > add. It was invisible to a `grep` for `sharedProfile`, which is how both the audit and root missed it.
  >
  > The arena still had no *authored* grade, which is the finding that matters and which stands. But it was
  > not ungraded, and the error ran the wrong way — root under-credited what shipped.
- **Fog is off in every scene** (`m_Fog: 0`), sitting on untouched Unity defaults, its colour Unity's 50% grey.
- **Cast shadows are a 2.02:1 step** because shadow strength is 0.62; at 1.0 it would be 5.37:1.
- **No anti-aliasing at all** — MSAA off, camera AA None.

  > **CORRECTED 2026-09-22 by H5.** True of the serialized asset, **false of a running player**:
  > `SettingsData.display.antiAliasing = 2` resolves through `DisplayPlan.MsaaFor(2) = 4` and
  > `UnityDisplayBackend` writes `msaaSampleCount = 4` at runtime. The asset said 1 and the game rendered at 4.
  > Second instance of the same error shape in this section: **root reported an absence that a runtime path was
  > quietly filling.** Both corrections under-credited the shipped build, and both were caught by the lane doing
  > the work rather than by the audit or by root.
- **There is no death screen.** `DeathScreenRequested` has exactly one subscriber project-wide: the audio binder.
- **The HUD never recedes** — no `CanvasGroup`, no alpha, 5.49% always-on coverage.
- **The phase-two lighting beat is dead.** An amber fill light exists, is inactive, and carries a comment
  claiming presentation enables it at the transition. No such code exists anywhere in the runtime.

What DS3 actually does, from a GPU frame capture of the shipping game: depth of field → motion blur → bloom
and godrays → colour grading → emissive glow → UI → gamma with a 1D LUT. **No filmic tonemapper, no
vignette, no chromatic aberration, no film grain, no sharpening** — and FromSoftware licensed middleware
that ships all of them. The look is restraint, documented. DS3 also **lifts its blacks rather than crushing
them**, which is the exact distinction behind the bug Wave E chased.

The lighting itself is good and nothing should touch it: a real warm key, cool fill, cool rim, and a
deliberately lifted cool ambient at (0.272, 0.274, 0.292) chosen against a measured still. Key:fill is
4.50:1 and ambient is only 7.5% of floor irradiance. **The problem is not the lighting. It is that nothing
grades or fogs the result.**

---

## 8. The contact gate: resolved, and a real blocker behind it

`Docs/GOALS.md`'s twice-un-ticked contact row was a **measurement artefact**. The render probe measures
whenever an attack definition is live, which for the player is the entire attack state including the
wind-up — so "first contact" was the blade grazing past during the raise, at attack-relative tick 0-2.
Re-read with "first contact once the active window opens", the 13-tick gap collapses to **zero on 22 of 28
hits, within one tick on 25 of 28.** The game resolves damage on the tick the weapon arrives.

Three things behind it that are real:

- **§16.10 has no instrument.** The gate requires visible-contact accuracy >= 9.0 *for Morrowfang*, and the
  probe's bind method takes a `PlayerController` — its subject structurally cannot be a boss.
- **We have never captured the player hitting Morrowfang.** `ScenarioCatalog.cs:197` hard-codes the player's
  input file to `"idle"` for every boss scenario.
- **A genuine clipping defect.** The wind-up graze is recorded with the weapon *drawn*, and hurtboxes match
  the visual primitives exactly — so for 2-3 ticks the drawn weapon really does enter the target's silhouette
  before the strike.

---

## 9. Lanes

Disjoint file ownership. No lane may open the Unity editor without root's scheduling — one editor, many lanes (R-070).

| Lane | Scope | Owns |
|---|---|---|
| **H1 The roll** | §2.1, §2.2. i-frames to start at tick 0; the stamina delay back toward DS3's; the cancel *ladder* replacing the flat +4.8. | `Scripts/Player/**`, `Data/Weapons/attacks.json`, `Tests/**/Player/**` |
| **H2 The input path** | Buffered Dodge/Guard/Art held to the cancel window (today only Light and Heavy are held — a roll press is discarded across 62% of a maul heavy). Charged-release turn rate; charge-hold hyper-armour. | `Scripts/Player/InputBuffer.cs`, `PlayerStateMachine.cs`, `Tests/**/Input/**` |
| **H3 The victim** | §5. `dmgLevel`-equivalent: the attack selects the reaction. Reach `morrowfang_hurt_heavy`. Restore player knockback. Re-gate the heavy VFX. Chip/ghost health bar. | `Scripts/Bosses/**`, `Scripts/UI/Animation/**`, `Scripts/UI/Hud*` |
| **H4 The boss's voice** | §5.7. Eleven missing Morrowfang telegraph cues, a death cue, hurt vocalisations. | `Assets/Bellwrought/Audio/**`, `Tools/audio/**` |
| **H5 The dance** | §6. Per-attack rest probability + weighted rest menu; cone-gated string termination; per-attack tracking budget. Close the §3 kiting exploit. | `Scripts/Bosses/**`, `Data/Bosses/**` |
| **H6 Dark and dreary** | §7. An arena Volume; fog; shadow strength; AA; a death screen; a receding HUD; the dead phase-two light. | `**/Editor/**` scene generators, `Settings/**`, `Scripts/UI/**` |
| **H7 The instrument** | §8. A boss-subject contact probe; a boss scenario whose player actually attacks; the window-bounded `T_vis` rule. | `Scripts/Capture/**`, `Tools/analyze/**` |

Root owns integration, the regenerate/test/build gate, and every Unity run.

---

## 10. Acceptance

Measured, not asserted. Each criterion must be able to return a negative.

1. ~~**Rolling on the tell must beat spam-rolling.** The §3 table inverts, or the wave has failed.~~
   **WITHDRAWN AS MIS-SPECIFIED 2026-09-22. NOT MET. NOT WAIVED.**

   It ran and it failed: spam **160.3** dmg/min against the best scripted tell at **241.5**. The numbers are
   published in `PlayerRollAgainstMorrowfangTests` rather than deleted.

   The criterion cannot succeed as root wrote it, and root wrote it before understanding the fixture.
   `PlayerRollAgainstMorrowfangTests` line 25: *"A scripted player is not a player: this one never walks,
   **never guards, never attacks** and never locks on."* **Neither arm ever attacks**, so there is no win
   condition to lose and the policy that maximises distance minimises damage taken by construction. A pure
   kiter takes less damage in DS3 too; what stops kiting being the answer there is not that retreating hurts,
   it is that **retreating does not kill the boss** — which this fixture cannot represent.

   **Withdrawing a failed assertion is the move that should be viewed with most suspicion**, so it is recorded
   here as open rather than quietly relaxed. Settling it needs an arm that attacks and a measure of damage
   taken per damage dealt, or time-to-kill. **Until that exists, whether the fight rewards reading over leaving
   is unmeasured.**

   What replaced it is narrower and answers Joel's actual words — *"the rolls suck, they dont dodge anything"*:
   **i-frame dodges on the tell arm must materially exceed untimed spam's.** That was false before this wave
   (14 against 12, which is noise, and is what told root the window was decorative) and is now **39 against 20**.
   It says nothing about which policy takes less damage.
2. **A competent player holds Morrowfang to 1.5-3.5 hits per minute** (§4).
3. **The fight is winnable without guarding once** — a no-guard arm that clears.
4. **Roll i-frames begin on tick 0**, pinned by a test that fails if they do not.
5. **A dodge pressed at any point during an attack comes out** at the first legal tick, never discarded.
6. **A light hit and a heavy hit are distinguishable through each channel independently** — animation,
   audio, VFX, HUD — with the boss's body moving on heavy hits.
7. **Morrowfang makes its own sounds**: 11/11 telegraph cues, a death cue, hurt vocalisations.
8. **The arena frame has range**: highlights above byte 192 exist; the frame is not 95% under byte 94.
9. **§16.10 becomes scoreable** — a boss-subject probe exists and a capture of the player hitting Morrowfang
   is on disk.

## 11. Explicitly not in scope

Guard, perfect guard, deflect tuning (boss two's job). Magic. Morrowfang's health pool. The tell lengths.
The lighting rig. Hit-stop magnitudes. Camera shake. Input latency. The combo chain. Any new particle system.

## 12. What we do not know

- **H-R1's cancel-ladder semantics are inferred.** Neither community spreadsheet carries a legend; the
  "frames from the end of the active window" reading was derived from internal consistency. **If it is wrong
  by a fixed offset, every recovery number in §2 shifts.** H1 must sanity-check before tuning against it.
- **DS3's stamina regen delay (0.70 s) rests on a single forum poster's frame count.** It is the only
  measurement found rather than folklore, and the whole §2.2 argument is built on it. No corroboration.
- **The "a boss hit costs 30-45% of health" figure is back-solved from an anecdote.** Use the ratio — two to
  three mistakes survivable — and discard the absolute. H-R3 flagged this as exactly the number likely to be
  pasted into `BALANCE.md` as if measured.
- **H-R3's spacing and rest rules come from Sekiro scripts, not DS3.** Same AI framework, corroborated where
  possible, but a cross-reading.
- **The §7 percentiles come from an LDR edit-mode render target, not the game's HDR swapchain.** Direction
  solid; exact numbers want a real in-game capture.
- **The atmosphere black-point target (5.5-8.6% sRGB) rests on three indirect signals and zero direct
  measurements.**
- **Players conflate weight with slowness.** The Monster Hunter Wilds director cut hit-stop after World
  because players said the game felt "too weighty and the animations too slow", then restored it. Joel has
  asked for more heft twice. **The words and the mechanism may not point at the same dial** — which is why
  every criterion in §10 is a measurement rather than an adjective.
- **And the one that has now held for four waves:** no human has played any of this. Three consecutive waves
  of balance numbers have moved with no human in the loop (R-054, R-064, R-071). §10.1 is the first
  criterion in the project's history that a script can actually falsify on its own, which is why it leads.
