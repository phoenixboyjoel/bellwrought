# H2 — the victim (SOULSLIKE_SPEC §5)

What happens to the thing being hit. Lane H2, 2026-09-22, against `Docs/WaveH/AUDIT_hit_feedback.md` and
`Docs/WaveH/RESEARCH_impact_feel.md`.

The wave's finding is that our weight problem is not in the swing:

> "DS3 weight is ~80% animation timing + post-contact commitment + **the victim's authored reaction**." — H-R2

FromSoftware's mechanism is `dmgLevel` — *"determines which damage motion is played on the enemy when you attack"* —
alongside `KNOCKBACK_PARAM_ST`'s eleven typed classes, each with a **hold time** (`*_ContTime`) and a **decay time**
(`*_decTime`). Two things follow, and both are now in the build:

1. the **attacker's data selects which victim animation plays**, not merely how strongly one blends;
2. a reaction is a **shape over ~0.3 s**, not a magnitude.

That second idea turned out to be the same shape three times over — the victim's animation envelope, the boss's
knockback, and the health bar's trail are all *hold, then decay*. They are implemented from the same vocabulary on
purpose.

**No new particle system, no camera shake, no hit-stop change, no zoom, no darkness.** Every effect change in this lane
is a gate or an envelope on content that already shipped.

---

## 1. The ladder: one axis, two anchors

The tier of a landed hit is read off its **applied Break damage** — `HitLanded.BreakDamage`, which was already on the
presentation bus and which nothing in presentation read.

It is the project's poise. DS3 gates whether a damage motion plays at all on `TOUGHNESS_PARAM_ST.DamageLvlThreshold`,
*"how much poise damage before you move up a reaction tier"*, and Break is our poise meter. Using the **applied** value
rather than the authored row means the ladder carries, for free and without presentation knowing any of it:

* the weapon's `breakMultiplier` (vigil 1.00, maul 1.32, glaive 0.90);
* the struck hurtbox's multiplier (collar 1.45, head 1.25, shoulder 1.20, body 1.00, haunch 0.85, legs 0.90);
* the x1.25 recovery-state bonus.

**Where you hit moves the tier.** That is behaviour, not an accident.

### The two anchors, and where they come from

Both are spec-pinned §16.4 constants in `MorrowfangTuning`, and the ladder is one sentence: *how long does this single
blow set the boss's poise back?*

| anchor | value | derivation |
|---|---|---|
| `JoltBreakDamage` | **30** | `BreakRecoveryPerSecond` — one second of the boss's own Break recovery. Under it, the boss gets the whole blow back inside a second. That is a tap. |
| `StaggerBreakDamage` | **96** | `BreakRecoveryPerSecond × BreakRecoveryDelaySeconds` = 30 × 3.2. Over it, the blow took more poise than the boss recovers in the time it takes to *start* recovering. That is the whole animal. |

Nothing was chosen here. Both fall out of two numbers the spec already pins, and `MorrowfangVictimReactionTests`
asserts the constants against `MorrowfangTuning` from the assembly that can see it, so the derivation cannot silently
drift. That 96 is also, exactly, `maul.heavy`'s authored Break — the hit SOULSLIKE_SPEC §5 names as the one that must
stop being indistinguishable from a jab.

### Where the catalog lands (Morrowfang's **body** hurtbox, ×1.00)

| tier | applied Break | attacks |
|---|---|---|
| Recoil | < 30 | `glaive.light1/2/3`, `glaive.dodgeattack`, `glaive.utility`, `glaive.art.part1`, `vigil.light1/2`, `vigil.dodgeattack` |
| Jolt | 30–96 | `vigil.light3/utility/counter/heavy/charged`, `vigil.art.timeoutcut`, `glaive.heavy/counter/charged`, `glaive.art.part2/3`, `maul.light1/2`, `maul.dodgeattack`, `maul.utility` |
| **Stagger** | ≥ 96 | `maul.heavy` (126.7), `maul.counter` (121.4), `maul.charged` (178.2), `maul.art.land` (237.6), `vigil.art.deflectcut` (115.0) |

Five of thirty damaging attacks reach the body tier on the body, and **four of the five are the Grave Maul's**. Nobody
chose that: it fell out of the authored Break numbers. On the collar (×1.45) `vigil.charged`, `maul.light3` and
`maul.utility` cross too.

---

## 2. Channel by channel: before and after

### 2.1 Animation — the attack selects the reaction

**Before.** One clip at three blend weights. `TargetAnimationDriver.WeightFor(InterruptClass)` returned 0.55 / 0.80 /
1.00, with a constant weight for 11 ticks and a fixed 8-tick ease-out. A 20-damage `glaive.light1` and a 96-Break
`maul.heavy` differed by **25% of a blend weight on 24 of 63 bones, for the same 19-tick clip**. The boss's body never
moved for any player hit, ever.

**After.** Four reactions, selected by the blow and shaped by hold/decay:

| tier | layer | weight | hold | decay | total |
|---|---|---|---|---|---|
| Recoil | masked (24/63 bones) | 0.55 | 5 | 14 | 19 t |
| Jolt | masked | 0.80 | 11 | 8 | 19 t |
| **Stagger** | **base layer, `morrowfang_hurt_heavy`** | — | — | — | **42 t, full body** |
| Stagger absorbed (hyperarmor) | masked | 1.00 | 15 | 4 | 19 t |

**Only the split is chosen; the totals and the weights are authored.** 19 ticks is the authored length of
`morrowfang_hurt_front/left/right` (`Art/Generated/Bosses/morrowfang/clips.json`). 0.55 / 0.80 / 1.00 are the three
weights that already shipped, and the ceiling (1.00) does not move. The **Jolt row is bit-identical to what shipped**
(11 + 8 = the old constant-then-`Tail = 8`); Recoil is *softer* than before, not louder. Wave F's standing rule — add
differentiation, raise no ceiling — is held.

**`morrowfang_hurt_heavy` is reached.** 42 ticks, full body, authored, in the build, and until now playable only by the
boss running into a wall (`StaggerKind.Impact` has exactly two publishers, both `MorrowfangDriver`'s wall collision at
`:336` and `:354`). A Stagger-tier player hit now plays the **same clip through the same authored state-table row**,
`ClipForState(Stagger, Impact)`. Nothing is hard-coded, and every later warden inherits it by authoring that row.

**`Docs/PLAYING.md`'s rule is kept**, and is the reason for the three gates. A full-body reaction is presentation only —
no state moves, no window moves, **no hurtbox moves**, because Morrowfang's hurtboxes and attack tracks are rigid to
`BossMotor`'s pose (`BossEncounter.cs:439-451`) and not to the clip. It is refused whenever it would lie:

* **never while the boss is committed.** In `Telegraph` or `Attack` the masked reaction is used instead. A hurt clip
  over an open hitbox would hide a tell the player is reading. That is hyperarmor, and it is what DS3 does.
* **cancelled the instant the boss commits.** A tell starting mid-reaction wins on its own frame.
* **locked out for its own clip length after it ends** (42 t), so a maul chain cannot pin the animal.

A Stagger-grade blow the body refuses still gets the hardest masked reaction there is — weight 1.00, held 15 of 19
ticks. That is the fourth row above, and it is what "it shrugged that off" is supposed to look like.

### 2.2 VFX — the heavy contact can fire now

**Before.** `CombatVfxBinder.cs:85-91` gated `ContactHeavy` on `Severity >= Heavy || reaction is
HeavyStagger/Knockdown`. **Boss reactions are always `ReactionKind.None`** (BossHealth is hyperarmoured against every
interrupt class), so the second half of that test was dead on every boss hit and the gate collapsed to
`InterruptClass == Heavy` — which none of the three weapons' uncharged heavies reach. Measured in the lab: **11 hits,
1 `ContactHeavy`**. `maul.heavy` threw the same ten sparks as a 15-Break glaive jab.

**After.** The same applied-Break ladder, as a **superset** of the old gate so nothing regresses (`glaive.art.part1` is
the one attack the InterruptClass clause still carries on its own). On the body hurtbox: **9 of 30 damaging attacks
before, 22 of 30 after**, and the cue's intensity now varies continuously inside the gate —
`VfxCue.Play` scales the prefab's **authored** burst by `Lerp(0.6, 1, intensity)`, so a `vigil.heavy` (intensity 0.455)
throws a thinner burst than a `maul.heavy` (1.0).

**No particle system was added and no emitter count was raised.** The ceiling is the 18 particles the ContactHeavy
prefab already authors; the floor is 60% of it. D-016's ≤3 emitters per arena is untouched, and SOULSLIKE_SPEC §11's
"any new particle system" exclusion is honoured.

### 2.3 HUD — the bar stops snapping

**Before.** `HudView.cs:186` → `SetFill` wrote `Image.fillAmount` directly. One image, one number, no chip bar, no
ghost bar, no tween, no colour flash. The boss's health bar was the **only** channel in the game that read real damage,
and it spent that information on a single-frame jump of a thin strip at the top of the screen.

**After.** The live bar still snaps — the damage must read on the frame it lands — and a second bar is left behind at
the pre-hit value, holds, then drains to meet it. Hold/decay a second time:

| number | value | derivation |
|---|---|---|
| hold | **19 t** | the authored length of `morrowfang_hurt_front/left/right`. The trail stands still for exactly as long as the boss is visibly reacting. |
| drain | **27 t (0.450 s)** | the measured length of the impact surface clips `impact_flesh/brass/iron_v1.wav` (AUDIT_hit_feedback §2 row 1a). The trail stops moving as the hit stops sounding. |

A second hit inside the window **extends** the trail from where it is rather than restarting it lower, so a chain reads
as one accumulating debt. A rise (heal, phase reset, retry) takes the trail with it.

The trail Image is created at runtime behind the live fill when the prefab carries none, so no scene or prefab has to be
regenerated for this to work; `HudView.BindTargetChip` is the seam for a generator to supply an authored one later.
Only the **boss** bar gets a trail: DS3's player HP bar has none, and the player's own bar is a survival readout, not a
weight device.

### 2.4 HUD — it recedes

**Before.** No `CanvasGroup` and no alpha anywhere in the project. 5.49% of the frame was HUD at all times, 9.28% at
worst — including during a phase transition the camera profile already declares `uiVisible = false` for
(`CameraModes.cs:136,193,209,220`, a field with no consumer in the project).

**After.** A `CanvasGroup` added at runtime on the HUD root, driven by `HudPresence`:

| state | alpha | when |
|---|---|---|
| Present | 1.00 | anything moved inside the quiet window, or an urgent condition holds |
| Receded | 0.30 | nothing has moved for 120 ticks and nothing is urgent |
| Hidden | 0.00 | the boss's phase transition |

| number | value | derivation |
|---|---|---|
| quiet window | **120 t** | `HudView.WeaponLabelTicks` — the HUD's own authored answer to "how long does a HUD element stay up after the thing that caused it". |
| dim alpha | **0.30** | the HUD's own authored dim-to-lit ratio: `phialEmpty` (0.25, 0.24, 0.22) over `phialFull` (0.85, 0.80, 0.70) = 0.294 / 0.300 / 0.314. |
| fade | **30 t (0.50 s)** | **chosen.** The only chosen number in this file, and it applies to the way *out* only: coming back is instantaneous, because a HUD that eases in is a HUD that is late. |

**This is deliberately not a mid-fight fade.** DS3 does not fade its HUD during a boss fight, and a bar that dims while
the player is reading it is a defect, not atmosphere. Mid-fight the model moves continuously, so the HUD stays lit;
it recedes in the cloister, between exchanges when genuinely nothing is happening, and during the transition. A punish
window, a broken guard, a Broken boss or a committed boss hold it at full strength regardless.

The caption line is **exempt** (`CaptionLine` gives its own text surface a `CanvasGroup` with `ignoreParentGroups`).
Captions are the substitute for a sound the player cannot hear, and an offscreen boss cue can arrive during exactly the
quiet the fade is for.

Death and victory are **not** hidden here. That belongs with the death screen, which is another lane's this wave.

### 2.5 Knockback — the player can push the boss

**Before.** `BossHealth.ApplyReaction` returned on `ReactionKind.None` **before it looked at the `KnockbackSpec` the
resolver hands it**. For a boss the reaction is always `None`, so the knockback authored on the only two attacks that
carry it — `maul.utility` (0.50 m / 0.15 s, "Shove") and `glaive.utility` (0.40 m / 0.20 s) — was discarded on every
hit for the life of the project. The player could not push the boss at all, ever.

**After.** The knockback is applied **before** the no-flinch return, because *"this boss does not flinch"* and *"this
boss cannot be pushed"* are two different statements and only the first one is the design. The no-flinch rule
(A4 §0) is otherwise untouched: `LastReactionKind` is still `None`, `UnexpectedReactions` is still 0, no state moves.

DS3's shape, a third time. The metres and the seconds are already authored per attack; the only new number is where the
hold ends, and it is derived:

> **hold = 0.35 of the push.** That is the authored hold fraction of this project's own hurt-animation vocabulary
> (`Tools/blender/player/unfinished_anim.py`, quoted in `ImpactProfile`'s header):
> `unfinished_hurt_front` holds at key **6 of 17** = 0.353, and `unfinished_hurt_knockdown` is fully down at key
> **34 of 96** = 0.354. They agree to 0.001, and `ImpactProfile` already derives its push *durations* from exactly
> these keys.

| attack | authored | ticks | hold | decay | speed while held | total |
|---|---|---|---|---|---|---|
| `maul.utility` | 0.50 m / 0.15 s | 9 | 3 | 6 | 5.00 m/s | 0.500 m |
| `glaive.utility` | 0.40 m / 0.20 s | 12 | 4 | 8 | 3.00 m/s | 0.400 m |

Velocity is flat through the hold and falls linearly to zero across the decay; `v = metres / (hold + decay/2)`, so the
**total distance is exactly the authored metres** — no authored number moved, the same distance is simply spent
front-loaded instead of flat. The last tick of a maul shove is 8.3% of the first, which is what stops it reading as a
nudge.

This is the **first place in the project where a knockback has a shape at all**: `PlayerMotor.BeginKnockback` integrates
linearly at a flat mean speed, and `ImpactProfile`'s header already reports that as a motor limitation.

**Where it is integrated, and why nothing else had to change.** `BossHealth.TickKnockback` runs on
`ICombatClock.OnTick` — after every authoritative system has advanced and after the bus has flushed
(SHARED_CONTRACTS §2) — and displaces through `BossMotor.Displace`, so the push is clamped to the arena by the same
code every other boss displacement uses and can never shove the hound through a wall. The clock is reached through the
registry `CombatWorld` **already** hands this object (`ISpawnsHostileVolumes.AttachCombatRegistry` →
`ICombatantRegistry.Resolver.Clock`). No other lane's file is touched, no scene is rewired, and the optional
`IBossDisplaceable` interface is the supported seam for a future warden that wants the push somewhere other than the
motor.

Refused while dead, while clamped at a phase floor, and while the machine is not accepting damage.

---

## 3. Acceptance criterion §10.6, measured

> *a light hit and a heavy hit are distinguishable through each channel independently — animation, audio, VFX, HUD —
> with the boss's body moving on heavy hits.*

Reference pair, read out of the shipping catalog by the test rather than typed into it: **`glaive.light1`** (20 damage /
15 Break → 13.5 applied) against **`maul.heavy`** (70 damage / 96 Break → 126.7 applied).

| channel | light | heavy | test |
|---|---|---|---|
| animation, tier | Recoil | **Stagger (full body)** | `Animation_TheAttackSelectsTheReaction_NotOneClipAtTwoWeights` |
| animation, length | 19 t masked | 42 t full body | same |
| animation, under hyperarmor | 0.55, hold 5 | 1.00, hold 15 | `Animation_EvenWhenTheBodyRefuses_TheHeavyStillReadsHarderThanTheLight` |
| VFX | no heavy contact | heavy contact at intensity 1.0 | `Vfx_HeavyContactGate_SeparatesThePair_AndVariesInsideIt` |
| HUD | 1.7% trail | 5.9% trail, > 2x | `Hud_TheTrailIsLongerAndDeeperForTheHeavy` |
| audio | **H3's** | **H3's** | — |

Each of those is one assertion. Collapse any single channel — put the VFX gate back on `InterruptClass`, flatten the
tiers, take the trail off the bar — and exactly that assertion fails, naming the channel. Three further properties are
pinned so the ladder cannot be quietly neutered:

* it is **monotone** in applied Break across the whole catalog (a harder blow can never buy a softer reaction);
* it produces **at least three distinct tiers** across the catalog (fails if someone makes it a constant);
* the body tier stays **rare** — at most a third of damaging attacks reach it on the body, currently 5 of 30 — which is
  the assertion that fails if someone makes every hit stagger the boss and breaks `Docs/PLAYING.md`.

---

## 4. What this lane did **not** do, deliberately

* **No hit-stop, camera shake, zoom or darkness.** SOULSLIKE_SPEC §11; hit-stop is already correct and is not this
  lane's.
* **No new particle system and no raised emitter count.** The VFX work is a gate and an intensity, nothing else.
* **No new presentation event and no Contracts change.** Everything the ladder needs was already on `HitLanded`.
* **No sim rule moved.** No state, window, i-frame, cooldown, damage, Break, stamina or cancel tick changed. The boss
  still does not flinch.
* **No prefab, scene or generator regenerated.** The trail Image and the `CanvasGroup` are created at runtime; both have
  a `Bind*` seam for a generator to take over later, and neither is created outside play mode.

## 5. Still open

* **The player's own body still does not acknowledge connecting** (SOULSLIKE_SPEC §5.6 / brief item 7). The follow-
  through is frame-identical hit or whiff. This needs a change in `Scripts/Player/**`, which is H1's; the precise
  request is in the return, not made here.
* **The masked recoil's perceptibility is still unmeasured.** 24 of 63 bones at 0.55–1.00 for 0.317 s on a quadruped at
  4.0 m / FOV 58 was the row H-A3 most wanted to be wrong about, and this lane did not settle it either — it made the
  *heavy* end of that channel a different animation instead, which is the honest way around the question.
