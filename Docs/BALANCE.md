# BALANCE.md — tuning ledger

Every number here is a **starting value** transcribed from `Docs/MASTER_PROMPT.txt` (section cited)
until a row in §9 "Change log" replaces it with evidence (capture path, playtest note, or test).
Data assets (`Assets/Bellwrought/Data/**`) are the runtime truth; this file is the human ledger and
the EditMode test `BalanceLedgerMatchesDataAssets` fails when they diverge.

## 1. Player baseline (§12.2)

| Stat | Value | Notes |
|---|---|---|
| Max health | 100 | |
| Max stamina | 100 | |
| Max Toll | 100 | |
| Mourning Phials | 3 per attempt | restored on retry |
| Base move speed | 4.65 m/s | × weapon multiplier |
| Combat acceleration | 34 m/s² | |
| Combat deceleration | 46 m/s² | |
| Facing speed | 900°/s free, 660°/s locked | |
| Post-hit invulnerability | 0.48 s | prevents multi-volume double damage |
| Stamina regen | **40/s** | 10/s while guarding. Was 30/s (Wave G, G-3). **Wave H (H1) left it alone on purpose**: 40/s on a 100 bar is 40%/s against DS3's 28.1%/s, and that surplus is what pays for our 2.85 s boss cycle. See §2b. |
| Regen delay | **0.6333 s (38 ticks)** | Was 0.25 s (Wave G, G-3); 0.62 s before that. 38 is one tick past the roll's own 37-tick period, which is DS3's identity (delay = one roll period) without re-creating Wave G's bit-collision. Wave H (H1); see §2b. |
| Exhaustion delay | 1.05 s | after reaching 0 stamina |
| Exhausted move speed | ×0.55 | Wave F (F-4). `IsExhausted` was read by two tests and nothing else, so emptying the bar had no physical consequence. 0.55 is `guardMoveSpeedScale` reused, not a new number. **Chosen.** |
| Turn-in-place pivot | free ≤45°, falling to ×0.15 at ≥135°, unlocked only | Wave F (F-4). 45° is the spacing of the authored walk ring, 135° is the boundary `PlayerLocomotion.DodgeClip` already calls "back"; the 0.15 floor is **chosen**. Locked strafing is untouched. |

## 2. Dodge (§12.4)

Reshaped by Wave F lane F4 (F-4), again by Wave G lane G3 (G-3), and again by Wave H lane H1; see §9. The authored
art — the 37-tick dodge clips — is unchanged and is the source every derived number below is taken from. **Wave H moved
the i-frame window to start on tick 0 and re-derived its width from DS3's naked tail, and cut the roll's stamina cost;
the clip, the 2.58 m of travel, the ease curve and the 37-tick commitment are exactly as Wave F left them.** Full
working: `Docs/WaveH/H1_ROLL.md`.

| Stat | Value | Was |
|---|---|---|
| Stamina cost | **10** | 22. Wave H (H1): 10 is 10% of the bar, which is DS3's 16-of-160 exactly, and it makes a full bar ten consecutive rolls, which is also DS3's figure. The roll's commitment is now paid in the 38-tick regen blackout, not in bar — see §2b. |
| Total duration | 0.62 s (37 ticks = the authored clip) | — |
| Invulnerability | **0.00–0.35 s (ticks 0–21, 21 ticks)** | 0.10–0.40 s (ticks 6–24, 18 ticks) |
| Travel distance | **2.58 m** (× weapon multiplier) | 3.35 m |
| Travel window | 0–0.49 s (ticks 0–29, authored art) | — |
| Travel curve | `dodgeEaseExponent` **2** (`t^e / (t^e + (1-t)^e)`) | hard-coded smoothstep; the field was read by nothing |
| Input buffer | 0.16 s | — |
| Late recovery cancel | **after 0.62 s** (tick 37, the clip's own end) | after 0.49 s (tick 29) |
| Dodge attack earliest | **0.35 s (tick 21, where the i-frames end)** | 0.40 s (tick 24, same rule, older window) |
| Neutral direction | away from aim/boss | — |
| Momentum | the run's own stopping distance (v²/2×deceleration, ≤0.24 m at full run) is carried into the roll, signed | discarded: `BeginAuthored` zeroed velocity |

Derived shape, measured by `PlayerRollShapeTests` (EditMode, TestResults/EditMode/20260920-235229):

| | before | after |
|---|---|---|
| roll-to-roll cadence | 29 ticks | 37 ticks |
| sustained chain-roll speed | 6.93 m/s | 4.16 m/s |
| sustained roll ÷ run (4.65 m/s) | **1.49×** | **0.91×** (Maul 0.85×, Glaive 0.95×) |
| invulnerable uptime while chaining | 13 / 29 = 44.8% | 13 / 37 = 35.1% |
| vulnerable, committed, unable to act | ticks 23–28 = 6 (0.10 s) | ticks 23–36 = 14 (0.233 s) |
| travel covered inside the i-frames | 61.0% | 71.8% |

*That table is Wave F's and is left as it was measured. The three i-frame rows moved again in Wave G — §2.1 carries
the current figures (18 / 37 = 48.6%, tail 13 ticks, 89.0% of travel inside the window).*

2.58 m is derived: 0.90 × base move speed 4.65 m/s × the authored 37-tick cadence. **The 0.90 margin is a chosen
number.** What the derivation actually forces is an upper bound, and the binding weapon is the **Glaive**, not the
Vigil: its 1.12 dodge multiplier against its own 1.08 move multiplier means travel must stay under
4.65 × 1.08 × (37/60) ÷ 1.12 = **2.765 m** or a chained Glaive roll outruns a Glaive run again. 2.58 sits 7% inside
that. Anything above 2.765 unwinds the whole fix; the alternative lever is to narrow the Glaive's dodge multiplier
and spend the headroom on all three kits. Everything else in the table comes from `Art/Generated/Player/clips.json`.

**What it costs against Morrowfang, measured** (`PlayerRollAgainstMorrowfangTests`, PlayMode,
TestResults/PlayMode/20260920-235249; same boss, same seeds, same scripted player, two builds of this file):

| how the scripted player uses the roll | Wave E | Wave F |
|---|---|---|
| never rolls at all (the fixture's own ceiling) | 580.7 dmg/min, 33 deaths | 580.7 dmg/min, 33 deaths |
| mashes dodge | 195.3, 11 deaths | **242.3, 14 deaths** |
| rolls on the tell, no reaction lead | 311.7, 17 | **479.7, 25** |
| rolls on the tell, 6-tick lead | 498.2, 27 | **516.2, 28** |
| rolls on the tell, 12-tick lead | 501.8, 28 | **576.2, 31** |

Rolling still beats not rolling under every policy, and it buys 24–54% less than it did. Read it with the fixture's
own caveat: that player never walks, never guards and never attacks, so what the rows mostly compare is the SPACE a
roll buys, and a 23% cut in travel lands there at full strength. Carried as **R-061** for a human to rule on.
`MorrowfangDamageProfileTests` itself is unchanged by this lane — its player never rolls, and the never-roll row
above is the proof — see **R-062** for why that fixture's own figure moved during Wave F.

### 2.1 The i-frame window — Wave G (G-3)

Joel, after playing Wave F: *"the rolls suck, they dont dodge anything, and there is no clear indication for when my
roll i frames start and stop"*. Both halves of that sentence had the same cause and it was not a matter of feel.

**`foreclaw_rake`'s active window is 15 ticks and the i-frame window was 13.** There is no roll start that covers a
15-tick window with 13 ticks of invulnerability — roll it perfectly and you are covered for 13 of 15 and exposed for
2. Four of Morrowfang's twenty authored steps are that same 15-tick rake, and at 3 m the rake branch is 48% of what
the boss throws. The window went to **18 ticks, [6, 24)**, and two independent derivations give that same window:

| | derivation | |
|---|---|---|
| **width 18** | 48% of the authored 37-tick clip | DS3's mid-roll is ~0.9 s long and ~0.37–0.43 s invulnerable, i.e. ~48% of itself (THE_DANCE_SPEC §1, root's characterisation, not a measurement). The **fraction** is what transfers; the absolute 0.37–0.43 s does not, because our clip is 0.617 s and theirs is ~0.9 s. 0.48 × 37 = 17.8 → 18. |
| **start tick 6** | the clip's own `crouch + push` key | `Tools/blender/player/unfinished_anim.py` `dodge_clip` drops the root 0.10 m at tick 6. |
| **end tick 24** | two ticks inside the clip's landing key | the same function starts the landing step at `i1 + 3` = tick 26. |

**That placement is the readability fix, and it is the whole of it (spec §6).** The old window opened *four ticks
after* the body was already down and closed *three ticks before* it came up: the silhouette and the invulnerability
disagreed at both ends, which is exactly "no clear indication for when my roll i frames start and stop". No glow,
outline or after-image was added. `clips.json` still carries the Wave F pair `[10, 23]` because
`bw_clips.DODGE_IFRAMES` also drives the clip's tuck keys — re-authoring it to `[6, 24]` is a **request to the art
pipeline**, and until it lands `PlayerRollAnswersTheFightTests.TheArtsOwnIFrameClaimIsContainedByTheRuntimeWindow`
holds the safe direction of the mismatch (the runtime is the wider of the two, so nothing ever *looks* safer than it
is — spec §12.4).

| | Wave F | Wave G | DS3 mid-roll |
|---|---|---|---|
| total | 0.617 s | 0.617 s (unchanged) | ~0.9 s |
| invulnerable | 0.217 s | **0.300 s** | ~0.37–0.43 s |
| invulnerable fraction | 35.1% | **48.6%** | ~48% |
| travel covered inside the window | 71.8% | **89.0%** | — |
| committed, vulnerable tail | ticks 23–36 = 14 | ticks 24–36 = **13** | — |

The absolute figure is still short of DS3's and stays short until the clip is longer, which is an art change and not
this lane's. `dodgeAttackEarliestSeconds` moved 0.39 → 0.40 because it follows the rule this table already states —
the dodge attack opens where the i-frames close (spec §13.2 "no overlap") — not because the dodge attack was retuned.

**What it fixes, measured** (`PlayerRollAnswersTheFightTests.NoTimingAttackMorrowfangThrowsIsWiderThanTheIFrameWindow`,
reading Morrowfang's own contract export rather than a number typed into the test):

| margin = i-frame ticks − active ticks | Wave F | Wave G |
|---|---|---|
| tolls (3–4 t), jaw snap / bites / pounces (7–8 t) | +5 … +10 | +10 … +15 |
| the four rake steps (15 t) | **−2** | **+3** |
| chain return (60 t), rushes (64–65 t), arcs (93 t) | −47 … −80 | −42 … −75 |

The long sweeps stay negative and that is correct: a 93-tick arc is a **spatial** problem answered by 2.58 m of roll
travel, not a window any 37-tick clip could carry. The test draws that line at the roll's own travel window
(29 ticks) and asserts non-negativity only below it; as measured the two populations are 4–15 t and 60–93 t, so the
boundary is nowhere near either and lane G2 can move the boss a long way before it binds.

**What it buys in the fight, measured** (`PlayerRollAgainstMorrowfangTests`, the Wave F lane's own fixture, run
unmodified twice **twenty-two seconds apart** with only `attacks.json`'s roll numbers swapped:
TestResults/PlayMode/20260921-214351 and 20260921-214414):

| how the scripted player uses the roll | Wave F roll | Wave G roll |
|---|---|---|
| **never rolls at all (the control arm)** | **463.7 dmg/min, 26 deaths** | **463.7 dmg/min, 26 deaths** |
| mashes dodge | 181.3, 8 deaths, 9 i-frame dodges / 353 rolls | **170.7, 7, 12 / 400** |
| rolls on the tell, no reaction lead | 340.8, 18, 13 / 126 | **295.7, 16, 14 / 124** |
| rolls on the tell, 6-tick lead | 449.2, 24, 0 / 89 | **427.3, 24, 5 / 94** |
| rolls on the tell, 12-tick lead | 484.5, 27, 2 / 26 | 484.5, 27, 2 / 26 |

The control arm is **bit-identical across the pair**, which is what makes the pair readable at all: a player who
never rolls and never spends stamina cannot be touched by anything in this lane, so if that row had moved the rows
below it would mean nothing. It has moved a great deal *between* other runs — 580.7 in Wave F's record, 545.5 at
21:41, 463.7 at 21:43 — and that is lane G2 changing the boss, carried as **R-067**.

Read the rows with the fixture's own caveat: its player never walks, never guards and never attacks, so the i-frame
column is small even now (14 i-frame dodges across 124 rolls) and most of the variance is still escape distance.
What the column does show is the window doing work — 0 → 5 at a 6-tick lead, 13 → 14 at none, 9 → 12 mashing. The
spam row also conflates the window with the cheaper bar (353 → 400 rolls), and this lane changed both, so it cannot
separate them. The 12-tick-lead row is identical in both arms because at that lead the roll is over before the
contact either way.

### 2.2 Which branches the roll can answer

Measured from the branch assets, with a roll that opens its i-frames at tick 6, holds them 18 ticks and commits for
37. A branch is "answerable" when every damage event is either inside a feasible roll or is a sweep the 2.58 m of
travel is meant to carry you clear of.

| branch | damage events | answered by |
|---|---|---|
| `p1.bell_jaw_snap`, `p1.foreclaw_rake` | 1 | one roll |
| `p1.rake_bite_delay` | 2 (33, 74) | two rolls; the rake step was **−2** and is now **+3** |
| `p1.collar_toll` | 2 (37, 68) | two rolls, input slack **4 ticks → 9** |
| `p1.chain_pounce` | 1 | one roll |
| `p1.shoulder_rush`, `p1.dragging_circle` | 1 each, 65 t and 93 t | travel (spatial by design) |
| `p2.twin_pounce` | 2 (71, 158) | two rolls, 80 ticks apart |
| `p2.first_toll_frenzy` | 4 | three rolls + travel for the 64-tick rush |
| `p2.chain_reversal` | 2, 93 t and 60 t | travel, both |
| **`p2.broken_toll`** | **3 (37, 50, 73)** | **two rolls for the rings; the middle step is 12 shard lanes you stand between, not a third roll.** Three events inside a 40-tick span cannot all be rolled at any window width, because the roll commits for 37. Stated rather than fixed — **R-065**. |

No branch is left without an answer.

### 2a. Stamina economy — Wave G (G-3)

Joel: *"i hit him a bit, and then suddenly im dying"*. Stated as arithmetic: at the fight's own cadence the bar could
not fund two rolls and two hits per boss cycle, which is what playing the fight correctly costs.

**The defect was an identity nobody wrote down.** `regenDelaySeconds` 0.62 s is bit-identical to
`dodgeDurationSeconds` 0.62 s and to `dodgeLateCancelSeconds` 0.62 s, and the delay is armed at action *acceptance*
(spec §12.4). So the block expired on **exactly** the tick the next roll became legal: a chained roll regenerated on
**zero** ticks, forever, by construction. The delay is now **0.25 s (15 ticks)** — under every action-to-action
interval the kit can produce (the roll's 37-tick cadence, `vigil.light1`'s 20-tick `comboStart`), which is what stops
it being a permanent blackout. No special-case re-arm rule was added: the rule only misbehaved as a consequence of
the magnitude, and two mechanisms governing one thing is how this kind of defect gets made.

**The delay alone cannot fix it, and that is worth stating plainly because it corrects the brief.** At 30/s a
171-tick cycle supplies at most 85.5 stamina *with no block at all*, against a 73-stamina load. The entire delay
budget for a net-zero cycle is 25 ticks across four spends. There is no arming rule that fits 4 × 37 into 25. The
**rate** is therefore the binding constraint, and it went **30/s → 40/s**. Guarded regen stays at 10/s: the spec
authored two absolute numbers rather than a ratio, and its intent ("guarding barely regenerates") is preserved.

**The roll's cost did not move.** 22 is what makes the roll a commitment, and lowering it until the arithmetic works
is the thing THE_DANCE_SPEC's brief forbids. Neither did the exhaustion consequence (×0.55 move speed, Wave F).

Net per boss cycle, measured on the real `PlayerResources` at the **tightest legal** placement of the load — roll at
tick 0, roll at +37 (`dodgeLateCancelTick`), light1 at +74 (when the second roll releases control), light2 at +20
from it (`vigil.light1 comboStart`) — so no real placement of the same load is worse:

| per boss cycle | phase 1 (171 t) | phase 2 (197 t) |
|---|---|---|
| 1 roll + 2 lights — Wave F → **Wave G** | −12.5 → **+33.0** | +0.5 → **+50.3** |
| **2 rolls + 2 lights** — Wave F → **Wave G** | **−53.0 → +1.0** | **−40.0 → +18.3** |

Phase one at the two-roll load is **deliberately break-even, not comfortable**: +1.0 stamina a cycle is the line the
spec named and nothing more. Lane G2's rest beat lengthens the cycle and makes every row above strictly better.

A full bar funded **one** phase-one cycle of the two-roll load on the Wave F numbers and funds it **indefinitely**
now (`CyclesToEmpty`, same fixture). Note that one cycle is harsher than the audit's "empty in about 14 seconds":
the audit modelled the four spends as one clustered 37-tick block, and two rolls cannot be closer than 37 ticks
apart, so the spends are spread and their blocks overlap far less than that. The pessimistic model is the one used
here, and it is stated rather than reconciled away.

**The cost of the fix, stated rather than buried:** consecutive rolls a full bar buys with nothing else spent goes
from **5 to 12**. Mashing dodge is cheaper than it was. What still bounds it is the shape R-054 fixed and this lane
did not touch — a chained roll covers 0.91× of a run and commits for 37 ticks, so spam is never a superior escape —
and `ChainRollingStillDrainsTheBar` pins that a chained roll never refunds what it costs. If spam reads as too cheap
at the keyboard the knob is `dodgeStamina` (22), and it is **R-066**.

The cycle lengths (171 t, 197 t) are the Wave G audit's measurement of the fight's cadence (21 branches/min in phase
one, 18.3 in phase two; THE_DANCE_SPEC §2–§3), not something derived from the branch table.

### 2b. The roll and the bar — Wave H (H1)

Two changes, and one of them reverses Wave G. Full derivation in `Docs/WaveH/H1_ROLL.md`; this is the ledger row.

**The i-frames start on tick 0.** `SOULSLIKE_SPEC.md` §2.1 rules the animation read — the authority §2.1 above used to
place the window on the clip's crouch key — the wrong authority. DS3's roll is invulnerable on frame 0, before the body
has visibly moved, and that is precisely why it reads as reliable (wikidot combat-mechanics, table headed
`Action (60 FPS)`: fast and mid roll `0–26`). Under Wave G the first six ticks of every roll were committed and
unprotected, *after* the player had pressed the defensive button.

**The width is derived from the TAIL, not from a fraction of the clip.** DS3 is a 42-tick period with 26 invulnerable
and a **16-tick (267 ms) naked tail**, and the tail is a *reaction-time* quantity: 267 ms is inside human reaction, so a
player who threw a roll away cannot react out of the consequence. That is the whole mechanism that punishes
panic-rolling, and a reaction-time window does not get shorter because our clip is shorter. So the tail crosses at its
absolute value and the count falls out: **37 − 16 = 21 ticks, [0, 21)**.

| | Wave F | Wave G | **Wave H** | DS3 fast/med roll |
|---|---|---|---|---|
| period | 37 t | 37 t | 37 t | 42 t |
| i-frames start on tick | 10 | 6 | **0** | 0 |
| i-frames | 13 t | 18 t | **21 t** | 26 t |
| naked tail | 14 t (0.233 s) | 13 t (0.217 s) | **16 t (0.267 s)** | 16 t (0.267 s) |
| invulnerable share of the period | 35.1% | 48.6% | **56.8%** | 61.9% |

Against Morrowfang, the four 15-tick rake steps go from margin **+3 to +6** and every other timing step gains 3 ticks
with them. The 60–93 tick sweeps stay negative and are still a spatial problem answered by travel.

**The stamina model of §2a was redone, because the load it used was wrong.** §2a required net ≥ 0 on *two rolls and two
lights* per 171-tick cycle, and four spends inside 171 ticks can only be funded by a delay short enough to expire
between them — which is how the delay was back-solved to 15 ticks against DS3's 42. But `vigil.light1` is 22 damage, so
two lights per cycle is 989 dmg/min and a **1.19-minute** clear of Morrowfang's 1,180 HP: 2.1× faster than the fastest
clear `MASTER_PROMPT.txt:2352` authors. **One** light per cycle is 463 dmg/min and a **2.55-minute** clear — the fast
end of the authored 2.5–4.5 min band, and within 0.1% of the never-roll arm Wave G measured in PlayMode (463.7).

The model is now three bands rather than one, measured on the real `PlayerResources` at the tightest legal placement:

| band | load per cycle | requirement | Wave G net (171 t) | **Wave H net (171 t)** |
|---|---|---|---|---|
| **sustain** — the authored clear rate | 2 rolls + 1 light | net ≥ 0 | +26.0 | **+5.3** |
| **burst** | 2 rolls + 2 lights | affordable ≥ 3 cycles from full, and NOT sustainable | +1.0 | **−23.0** (funds 3 cycles) |
| **spam** | rolls at the roll's own cadence | refunds exactly nothing | +14.7 per roll | **+0.0 per roll** |

| | Wave G | **Wave H** | DS3 |
|---|---|---|---|
| regen delay | 15 t | **38 t** | 42 t |
| regen rate | 40/s | 40/s | 45/s on a 160 bar |
| roll cost, share of the bar | 22% | **10%** | 10% |
| consecutive rolls from a full bar | 12 | **10** | 10 |
| one roll then a 1.5 s quiet beat | +28.7 | **+25.3** (2.5 rolls' worth) | net positive |

One beat of disengagement returns two and a half rolls; one extra roll returns nothing. That asymmetry *is* the
economy, and it is produced by the delay rather than by the rate. After the tenth chained roll the bar is at 0, which
arms `exhaustionDelaySeconds` (1.05 s) with no regen at all and ×0.55 move speed.

### 2c. The cancel ladder — Wave H (H1)

Every player attack had one cancel window granting Dodge, Guard and Art together, a mean of ~5 ticks after the hitbox
closed. DS3 staggers them, and the ORDER is the feel: *you can always continue the offence immediately; retreating
costs you.* `AttackDefinition.CancelAllowedAt` already ORs every window containing the tick, so this is pure data.

Rungs: **offence** (`Light`/`Heavy`/`Utility`/`Art`; on `Light1`/`Light2` the combo window already is this rung, so
those rows grant only `Utility`/`Art`) → **roll** (`Dodge`) → **guard** (`Guard`) → **move** (`recoveryEnd`, the clip).

Rung tick = `lastActiveEnd + round(fraction × (recoveryEnd − lastActiveEnd))`, with the fraction scaled by weapon class:

| weapon | DS3 class | offence | roll | guard |
|---|---|---|---|---|
| Vigil Blade | straight sword (Longsword, Reg 1.06.1) | 0.10 | 0.44 | 0.67 |
| Thorn Glaive | halberd (Lucerne, Reg 1.06.1) | 0.38 | 0.64 | 0.75 (interpolated — no guard column in that sheet) |
| Grave Maul | ultra greatsword (Zweihander, Reg 1.08) | 0.50 | 0.75 | 0.83 |

Fractions rather than DS3's absolute offsets, because our recoveries are shorter (a Vigil light recovers in 16 ticks
after the hitbox, a DS3 straight sword in 24). Two independent checks that the outliers behave: `maul.art.land`'s roll
rung lands at +69 against DS3's great-hammer 2H L2 at +70, and Deadfall is 2.25 s press-to-retreat against DS3's ~3.4 s.

The per-attack table is in `Docs/WaveH/H1_ROLL.md` §3.3. **Coupling to the boss lane:** `MorrowfangPunishLadderTests`
derives the player's punish costs from the first Dodge cancel in `attacks.json`, so these rungs grade H5's punish
windows. Every ladder rule still holds, with margins Light +4 t (was 1), Medium +8 (was 11), Heavy +12 (was 29), Major
+5 (was 18). If H5 shortens the Heavy or Major neutral gaps, the Maul heavy (93 t) and the full charge (142 t) bind
first.

### 2d. Buffered presses — Wave H (H1)

`InputBuffer.SetHold` had three call sites and all three were Light or Heavy, so a buffered Dodge, Guard, Art, Utility
or Phial aged out on its flat buffer and was dropped with no event — across 62% of a Maul heavy. Every bufferable
action now gets a hold at the first tick the current commitment can honour it, read from that attack's own cancel
windows. The accept window is the commitment and nothing wider: holds clear at every state entry, and a new hold FLOOR
refuses a hold to any entry pressed against a commitment the player has already left. DS3 also discards presses that are
too early; the difference is the size and authoring of the window, not the existence of a discard. **This changes
commitment, not latency** — the action still cannot come out one tick earlier than the ladder allows. Requires a
`SHARED_CONTRACTS.md` §3 amendment (requested by H1, root ratifies).

## 3. Guard and perfect guard (§12.5–12.6)

| Stat | Value |
|---|---|
| Frontal arc | 125° |
| Damage reduction | 80% (20% residual health damage) |
| Guard start | within 2 rendered frames from neutral |
| Guard Break recovery | ~1.15 s |
| Perfect window | 0.13 s after guard begins |
| Late grace | up to 0.03 s (input timestamp) |
| Perfect guard Toll | 14–25 by attack severity |
| Perfect guard | once per attack instance; deflectable attacks take Break damage; never reflects beams/slams |

## 4. Break, Toll, Phial (§12.7–12.10)

| Item | Value |
|---|---|
| Break recovery delay | 3.0 s without Break damage (boss-specific rate) |
| Break punish window | 2.0–3.5 s by boss |
| Toll gain | perfect guard 14–25; attack ≤1.0 s after clean dodge 6; full light chain without damage 8; heavy on boss recovery 8; causing Break 20; close call 2 (cooldown); taking damage 0 |
| Toll loss | Weapon Art 100; death reset; passive 8 s → decay to floor 25 (not in Practice) |
| Toll UI/audio steps | 25 / 50 / 75 / 100 |
| Phial use | 1.15 s; application event 0.78 s; +42 HP; 35% move speed; interruptible; charge consumed at event only |

## 5. Damage bands and combos (§12.11)

| Band | Damage |
|---|---|
| Quick boss attacks | 12–18 |
| Ordinary committed | 20–28 |
| Heavy signature | 30–42 |
| Grabs / catastrophic | ≤50 |
| Rule | no full-health one-shot on Standard; no true combo > 65 unless the player failed a communicated escape/guard-break |

## 6. Weapons (§13)

### 6.1 Modifiers

| Weapon | Move speed | Dodge distance | Guard stability | Break mult | Correction | Other |
|---|---|---|---|---|---|---|
| Vigil Blade | 1.00 | 1.00 | 1.00 | 1.00 | moderate | |
| Grave Maul | **0.88** | **0.82** | 1.10 | 1.32 | low | late heavy hyperarmor |
| Thorn Glaive | **1.08** | **1.12** | 0.82 | 0.90 | high early, low active | longest reach |

Move speed and dodge distance were widened by Wave F lane F4 (was 1.00 / 0.96 / 1.03 and 1.00 / 0.94 / 1.05, i.e.
±3.5% and ±5%). **Chosen, not derived**: the signs and the identities are unchanged, but a 4% speed difference sits
under the ~5–10% at which a speed difference is perceived at all, so the three kits moved identically in practice.
The Maul→Glaive spread is now 20% on move speed and 30% on dodge distance. The move multiplier also applies to an
attack's own authored lunge now (`PlayerStateMachine.EnterAttack` passed a hard-coded 1 before), so a Maul plants
0.220 m where its data authors 0.250 m and a Glaive covers 0.216 m where its data authors 0.200 m.

### 6.2 Vigil Blade

| ID | Move | Damage | Break | Stamina | Wind-up | Active | Recovery to | Combo window | Correction cap |
|---|---|---|---|---|---|---|---|---|---|
| vigil.light1 | Opening Measure | 22 | 18 | 14 | 0.16 | 0.21–0.32 | 0.58 | 0.34–0.52 | 22° |
| vigil.light2 | Returning Line | 25 | 21 | 15 | 0.18 | 0.24–0.36 | 0.64 | 0.38–0.57 | 18° |
| vigil.light3 | Final Word | 33 | 34 | 19 | 0.24 | 0.31–0.45 | 0.88 | — | 12° |
| vigil.heavy | Bell Splitter | 50 | 60 | 27 | 0.48 | 0.53–0.67 | 1.16 | — | modest late hyperarmor vs light interruptions |
| vigil.heavy_charged | Last Measure | 72–88 | 86–112 | 35 | charge ≥0.80, full 1.45 | — | 1.25–1.45 | — | slow rotation after cue; auto-release at max |
| vigil.dodge_attack | Wake Cut | 29 | 25 | 17 (after dodge) | — | — | — | — | no overlap with i-frames |
| vigil.guard_counter | Answering Edge | 42 | 58 | 20 | — | — | — | window 0.65 s after guarded hit | |
| vigil.utility | Pommel Toll | 6 | 46 | 15 | — | — | — | short range | |
| vigil.art | Answering Cut | 78 / timeout 42 | 115 / timeout 35 | Toll 100 | stance ≤1.0 s | — | — | auto-deflects next frontal eligible attack | no effect vs grabs/slams/beams/undeflectable |

### 6.3 Grave Maul

| ID | Move | Damage | Break | Stamina | Wind-up | Active | Recovery to | Combo window | Notes |
|---|---|---|---|---|---|---|---|---|---|
| maul.light1 | Low Toll | 31 | 35 | 20 | 0.24 | 0.31–0.45 | 0.78 | 0.47–0.66 | |
| maul.light2 | Back Bell | 36 | 42 | 22 | 0.28 | 0.36–0.53 | 0.88 | 0.56–0.74 | |
| maul.light3 | Grave Nail | 49 | 68 | 27 | 0.36 | 0.45–0.60 | 1.14 | — | small physical debris, no shockwave |
| maul.heavy | Burial Stroke | 70 | 96 | 34 | 0.68 | 0.73–0.91 | 1.48 | — | hyperarmor late wind-up only |
| maul.heavy_charged | Deadfall | 96–118 | 135–170 | 44 | charge ≥1.00, full 1.75 | — | 1.55–1.90 | — | stone-chip cone ≤15% of main hit |
| maul.dodge_attack | Rising Stone | 42 | 48 | 22 (after dodge) | — | — | — | — | |
| maul.guard_counter | Coffin Swing | 61 | 92 | 27 | — | — | — | window 0.70 s | |
| maul.utility | Haft Check | 9 | 58 | 18 | — | — | — | very short | faster than main attacks |
| maul.art | Funeral Drop | direct 104 / outer 18 | direct 180 / outer 34 | Toll 100 | 0.65 s arc | — | — | leap ≤0.7 m visual; target ≤4.0 m | limited displacement protection, not invulnerability; no barrier/boss crossing |

### 6.4 Thorn Glaive

| ID | Move | Damage | Break | Stamina | Wind-up | Active | Recovery to | Notes |
|---|---|---|---|---|---|---|---|---|
| glaive.light1 | Thorn Prick | 20 | 15 | 13 | 0.14 | 0.20–0.30 | 0.52 | forward thrust |
| glaive.light2 | Crooked Return | 24 | 19 | 14 | 0.17 | 0.23–0.36 | 0.60 | hooking lateral cut |
| glaive.light3 | Harvest Line | 31 | 29 | 18 | 0.22 | 0.29–0.47 | 0.82 | wide sweep with step |
| glaive.heavy | Reaper's Arc | 46 | 48 | 25 | 0.44 | 0.51–0.72 | 1.04 | 210° sweep, once per target |
| glaive.heavy_charged | Funeral Pin | 66–82 | 70–94 | 33 | charge ≥0.78, full 1.40 | — | — | full damage only in blade contact band; shaft reduced |
| glaive.dodge_attack | Passing Thorn | 28 | 21 | 16 (after dodge) | — | — | — | preserves travel direction |
| glaive.guard_counter | Crook and Cast | 38 | 52 | 20 | — | — | — | humanoid: hook + side step; large boss: strike only |
| glaive.utility | Backhook | 5 | 30 | 14 | — | — | — | pulls humanoid ≤0.4 m during eligible recovery; pronounced miss recovery |
| glaive.art | Reaping Passage | 34 / 39 / 52 | 30 / 34 / 64 | 38 total (Toll 100) | — | — | — | 3 parts gated by hits; once per boss per part; no i-frames |

### 6.5 Weapon balance targets (§13.4)

Clear times within ~20% across weapons against the same boss; Vigil highest consistency; Maul
strongest Break and punish spikes; Glaive best spacing; no boss invalidates a weapon; no weapon
trivializes every boss with one repeated action.

## 7. Bosses (§15.7, §16–§21)

| Boss | Health | Break max | Break recovery | Phase threshold | Other |
|---|---|---|---|---|---|
| Morrowfang | 1,180 (range 1,050–1,250) | 255 | delay 3.2 s, 30/s | 55% | move 4.2 m/s; Break punish 2.4 s; head/shoulder 1.15× first 1.4 s |
| Dame Avel | 1,290 (1,150–1,350) | 225 | delay 2.8 s | 50% | move 4.55 m/s; guard meter 110; Break punish 2.2 s |
| Root-Crowned Behemoth | 1,620 (1,450–1,750) | 360 | — | 58% | leg armor 95 per foreleg; crown 1.25× HP / 1.40× Break; Break punish 3.0 s |
| Orra | 820 (780–920) | 180 | — | shared: either 50% or combined 55% | survivor heals ≤12%; grief invuln 3–4 s |
| Pell | 900 (780–920) | 230 | — | shared | Commit Token min bounce 1.2 s |
| Cardinal Veyr | 1,480 (1,350–1,600) | glass armor 240 → body 210 | — | armor destroyed or 58% | armor −12% dmg; projectile caps 90 / peak 160; Break punish 2.35 s; seam 1.2× |
| Odran | 2,160 total (760 / 820 / 580) | 240 / 300 / 190 | resets per phase | phase HP pools | target clean clear 3.5–5.0 min; Phials expected 0–3 |
| Practice Effigy (Combat Lab) | 1,000 (never dies) | 255 | delay 3.0 s, 30/s | — | guard meter 110 (D-009 classes 10/30/45/40/35); Break punish 2.4 s; head 1.15× first 1.4 s; swing tell 0.6 s / active 0.15 s / recovery 0.8 s |

### 7.1 Morrowfang attacks (§16.5–16.7)

| ID | Attack | Damage | Guard pressure | Deflectable | Timing | Recovery | Notes |
|---|---|---|---|---|---|---|---|
| morrowfang.p1.bell_jaw_snap | Bell-Jaw Snap | 15 | 18 | yes | quick | 0.58 s | close frontal; low tracking after jaw moves |
| morrowfang.p1.foreclaw_rake | Foreclaw Rake | 22 | 28 | yes (Break 24 on perfect) | — | — | ~125° sweep; tracking ends before active |
| morrowfang.p1.rake_bite_delay | Rake–Bite Delay | rake 22 + bite 15 | — | yes | 0.34 s authored pause | — | branch selected before rake tell; two-click cue |
| morrowfang.p1.chain_pounce | Chain Pounce | 28 | 42 | no | wind-up 0.74; flight 0.34–0.48 | miss 1.15 s | direction locks 0.15 s pre-launch; slide ≤0.5 m |
| morrowfang.p1.dragging_circle | Dragging Circle | chain 12 | 16 | perfect at high precision | 1.35–1.75 s | 0.75 s | 180–270° arc; no consecutive repeat |
| morrowfang.p1.collar_toll | Collar Toll | ring 18 | 24 | no | 2 rings, 0.52 s apart | vulnerable after 2nd ring | low planar ring, dodge-through; band 3.5-8.5 m (was 3.5-12.0, see §9 2026-09-20) |
| morrowfang.p1.shoulder_rush | Shoulder Rush | 32 | 52 | no | wind-up 0.82 | wall hit: 1.5 s stagger | steering moderate first third; heal punish only after heal visibly begins |
| morrowfang.p2.twin_pounce | Twin Pounce | 28 ×2 | 42 | no | second selected at start | 1.35 s | two-bell cue; never followed by Shoulder Rush |
| morrowfang.p2.broken_toll | Broken Toll | ring 18; shards — | 24 | no | ring, 3 shard lanes, 2nd ring +0.60 s | — | low projectile count, visible gaps |
| morrowfang.p2.chain_reversal | Chain Reversal | 12 | 16 | — | one reversal after snag cue | — | one use per phase cycle |
| morrowfang.p2.first_toll_frenzy | First Toll Frenzy | per component | — | — | rake, opposite rake, delayed bite, retreat, optional Shoulder Rush | long | <18% HP; finite; cannot cancel into pounce |

### 7.2 Morrowfang hit volumes — measured, D-7 (2026-09-20)

Until Wave D nothing in the game could damage the player at all (R-035). D-6 routed NPC attacks to the
one `CombatResolver` and left **one** placeholder volume behind every attack of every boss: a frontal
capsule at chest height reaching `bodyRadius + 1.0 m` with radius 0.45, i.e. 2.55 m from the boss's
centre, for a bite, a paw sweep, a landing, a charging shoulder, a dragged chain and a floor ring alike.

D-7 measured what that could actually touch, then gave each attack a shape. Everything below is still
**synthesized placeholder geometry** (`HitShapeSource.Synthesized`, qaTag `placeholder-hit-geometry`)
and is replaced by `HitShapeBaker` when the art agent's clips land. It is not authored data; it is a
stand-in chosen to sit inside the engagement band each attack already advertises.

| volume | shape | placeholder dimensions | reach from the boss's root |
|---|---|---|---|
| bite (`bell_jaw_snap`, `rake_bite_delay_bite`, `frenzy_bite`) | frontal capsule | h 1.25, inner 0.55, length 1.55, r 0.38 | 2.48 m |
| paw sweep (`foreclaw_rake`, `rake_bite_delay_rake`, `frenzy_rake*`) | frontal capsule swept across 2 x the branch's authored `AngleHalfWidthDegrees` | h 1.10, inner 0.60, length 1.90, r 0.42 | 2.92 m, 140 deg for the rakes |
| landing (`chain_pounce`, `twin_pounce_*`) | upright capsule on the root axis | h 1.20, r `bodyRadius` + 0.45 = 1.55 | 1.55 m, radial |
| charging shoulder (`shoulder_rush`, `frenzy_rush`) | capsule laid across the chest front | h 1.00, 1.10 m ahead, +/- 0.85 m wide, r 0.50 | 1.60 m forward, 1.35 m lateral |
| dragged chain (`dragging_circle`, `chain_reversal_*`) | low floor capsule at +/-135 deg from the body's forward (sign follows the arc's sign) | h 0.22, inner 0.90, length 3.50, r 0.28 | 4.68 m |
| collar strike (`*_toll_ring_*`) | upright capsule at the hound's feet | h 0.50, r `bodyRadius` + 0.25 = 1.35 | 1.35 m, radial |
| **ring** (spawned by each toll step) | expanding planar ring, 16 chord capsules | h 0.18, 1.35 m -> 8.5 m at 9 m/s, collision thickness 0.35 against 0.50 of art (0.70) | 8.5 m over 48 ticks (0.80 s) |
| **shard volley** (spawned by `broken_toll_shards`) | 3 lanes x 4 shards | h 0.55, spread 60 deg, spacing 0.9 m, 14 m/s, collision r 0.22 against 0.30 of art (0.73) | 12 m over 63 ticks (1.05 s) |

The last two **outlive the step that threw them** and are swept as their own combatants (`BossHazard`),
because a ring that takes 0.80 s to cross the floor cannot live inside a 0.06 s active window. They carry
their step's own `AttackDefinition` numbers and its `AttackInstanceId`, so the strike and the ring it
threw can never both hit the same player (SHARED_CONTRACTS section 4). Twelve shards is the whole of
Morrowfang's projectile budget against a cap of 90 (spec 15.9).

**Reach, measured.** `MorrowfangBranchReachTests.EveryBranch_ReachesThePlayerInsideItsOwnBand`: each
branch forced at its band minimum, midpoint and maximum against a stationary, unguarded, non-dodging
player, swept by the real `HitDetection`. `HitRequests` / `damage` at the band midpoint:

| branch | band m | before D-7 | after D-7 |
|---|---|---|---|
| `p1.bell_jaw_snap` | 0.0-2.6 | 1 req, 15 dmg | 1 req, 15 dmg |
| `p1.foreclaw_rake` | 0.0-3.4 | 1 req, 22 dmg (**0 at 3.40 m**) | 1 req, 22 dmg (**1 req at 3.40 m**) |
| `p1.rake_bite_delay` | 0.0-3.2 | 2 req, 37 dmg (1 of 2 steps at 3.20 m) | 2 req, 37 dmg (both steps at 3.20 m) |
| `p1.chain_pounce` | 4.5-11.0 | 1 req, 28 dmg | 1 req, 28 dmg |
| `p1.dragging_circle` | 2.5-7.0 | **0** | **0 at the arc centre**; 1 req on the swept path |
| `p1.collar_toll` | 3.5-8.5 (was 3.5-12.0) | **0 everywhere** | 2 req, 36 dmg |
| `p1.shoulder_rush` | 6.0-14.0 | 1 req, 32 dmg | 1 req, 32 dmg |
| `p2.twin_pounce` | 4.0-11.0 | 2 req, 56 dmg | 1 req, 28 dmg (leap 2 overshoots by its authored `MinTargetMetres` 3.0) |
| `p2.broken_toll` | 3.5-12.0 | **0 everywhere** | 3 req, 36 dmg (rings); shards land at 12.0 m |
| `p2.chain_reversal` | 2.5-7.0 | **0** | **0 at the arc centre**; 1 req on the swept path |
| `p2.first_toll_frenzy` | 0.0-14.0 | 1 req, 32 dmg | **0 at 7.55 m**; 44 dmg at 1.10 m, 32 dmg at 14.0 m |

**Damage profile, measured.** `MorrowfangDamageProfileTests`: autonomous boss, fixed seeds, against a
player who never moves, guards, dodges or drinks. This is a CEILING on incoming damage, not an estimate
of a real fight, and it is the number R-032 asks to be carried into the model instead of an assumption.

| | |
|---|---|
| Runs | 12 (phase 1 and 2, stand-off 3.25 m and 7.00 m, seeds 1 / 7 / 23), 90 s each |
| Healthy runs (7 of 12) | **583-625 damage per minute**, mean time to death **9.5-10.5 s** from 100 HP |
| Aggregate over all 12 | 5,709 damage, 53 deaths, 317 damage per minute |
| Largest contributors | `foreclaw_rake` 1,837 over 90 hits; `bell_jaw_snap` 1,841 over 132; `rake_bite_delay` 1,323 over 78 |
| Ring contribution | `collar_toll` 212 over 12 hits; `broken_toll` 144 over 8 |

The five degenerate runs are a **selection** failure, not a geometry one, and the brain's own rejection
verdicts say so (printed by the test): the arcs leave the hound at exactly 3.50 m, every other Phase Two
band rejects on `Distance` there, and `BossMotor`'s preferred band 2.5-4.0 m contains 3.50, so
`Reposition` never moves it. Recorded as a risk; deliberately NOT tuned here, because the fix is a pacing
decision and R-031/R-032 both exist because this fight was tuned against a model once already.

**Not re-tuned by D-7.** No damage, guard-pressure, Break or recovery value moved. The fight now applies
more of the damage it was always authored to apply, which is a change to the profile without a change to
a single balance number; whether 583-625 damage per minute against a passive target is the right ceiling
is a question for a capture with Joel at the keyboard, not for this lane.

Attack tables for Avel, Behemoth, Orra/Pell, Veyr, and Odran are transcribed into
`Docs/ATTACK_CATALOG.md` when each boss enters production (Wave C); the spec sections are the
source until then.

### 7.3 The punish ladder — Wave G, lane G2 (2026-09-21)

Joel, after three builds: *"every battle feels like a dance, with clear opening, and clear points to not
attack… I dont feel a push and pull with Morrowfang right now, i hit him a bit, and then suddenly im dying"*.

The Wave G audit measured the shape of that complaint. **77% of every minute was already safe, diced into 21
nearly identical gaps of about 2.19 s.** Recoveries spanned 0.58–1.45 s but clustered at 1.00 s, and with a
0.20 s human reaction a 1.00 s recovery gives **exactly one hit, on every weapon, at every range, every time**.
`PunishClass` was authored on every branch and **read by nothing on the pacing path**. A punish that never
varies teaches the player nothing, and that is the missing push and pull.

**What moved: neutral gaps, cooldown arming, and reposition behaviour. Nothing else.** No damage, no Break
threshold, no stamina cost, no authored recovery and no distance band changed. R-032's pin
(`Punish_WindowsAreShorterThanTheModelAssumed`) still re-derives the fight's recovery ceiling from the attack
table on every run, and it still reads 1.35 s.

#### The player costs the ladder is derived from

Read out of `Data/Weapons/attacks.json` at 60 Hz, with one 0.20 s (12 tick) reaction added, and measured to
the first tick a **Dodge cancel** is allowed — "landed **and** out", not "started". `MorrowfangPunishLadderTests`
re-parses the same file on every run, so lane G3's reshaping of the weapons cannot leave this table quietly false.

| player action (landed and free) | Vigil Blade | Grave Maul | Thorn Glaive |
|---|---|---|---|
| one light | **36 t (0.600 s)** | 49 t (0.817) | 35 t (0.580) |
| two lights | **59 t (0.983)** | 82 t (1.367) | 58 t (0.967) |
| one heavy | **62 t (1.033)** | 76 t (1.267) | 62 t (1.040) |
| three lights | **89 t (1.483)** | — | 88 t (1.467) |
| charged, minimum charge | **90 t (1.500)** | 108 t (1.800) | — |
| charged, full | **129 t (2.150)** | — | — |

The **reference weapon is the Vigil Blade**: it is the starting weapon, the one `CombatLabRig` builds by
default, and the one §7's "competent clear" model is written against. The Maul buying one fewer hit per window
is the Maul's identity (§6.5), not a defect in the ladder.

#### The ladder

Total opening = the branch's own terminal recovery **R** + the neutral gap **G** the punish class owes.
`BossPacing.NeutralGapTicksFor` is the only reader.

| class | G | derivation | branches | total opening |
|---|---|---|---|---|
| Light | **12 t (0.20 s)** | derived range [1, 23] t — must fit one light (36 t) and must **not** fit two (59 t). **Chosen 12**: one reaction quantum. | `bell_jaw_snap`, `dragging_circle` | 47–57 t (0.78–0.95 s) |
| Medium | **24 t (0.40 s)** | derived range [13, 39] t — must fit two lights (59 t) **or** a heavy (62 t), and must not fit three (89 t). **Chosen 24**: two reaction quanta. | `rake_bite_delay`, `foreclaw_rake`, `chain_reversal` | 73–78 t (1.22–1.30 s) |
| Heavy | **42 t (0.70 s)** | derived floor ≥ 26 t (three Vigil lights against the shortest Heavy recovery). **Chosen 42** so the step up from Medium is the ladder's largest, which is right for the class that means *now, go*. | `shoulder_rush`, `chain_pounce`, `collar_toll`, `broken_toll`, `twin_pounce` | 105–123 t (1.75–2.05 s) |
| Major | **60 t (1.00 s)** | derived floor ≥ 54 t — the one window in the fight that fits a **fully charged** heavy (129 t) with a reaction quantum of slack. **Chosen 60**: the next round second above the floor. | `first_toll_frenzy` | 147 t (2.45 s) |

**Two of the four magnitudes are choices inside a derived range (Heavy 42, Major 60); two are pinned to the
reaction quantum (Light 12, Medium 24).** The boundaries — what each class fits and what it refuses — are all
derived and all asserted.

The classes **do not overlap** and each is at least **one reaction quantum** clear of the next, so a player a
full reaction late on the longer class still has more window than the shorter class ever offers. They are
deliberately *not* two quanta apart everywhere: Light spans 47–57 t and Medium starts at 73 t, a 16-tick gap
that cannot be widened without a Light window fitting two lights, which is the boundary the class exists to
draw. The bar moved rather than the numbers.

#### Cooldown arming point — a defect, not a tuning change

A4 §5's cooldown column says the cooldown starts when the branch is committed, and taken literally that made a
branch's own duration eat its own cooldown. `foreclaw_rake` runs 1.65 s against a 2.0 s cooldown, so **0.35 s
of lockout survived the branch**; `bell_jaw_snap` kept 0.48 s of 1.6 s. Every authored cooldown was therefore
roughly the number the table says **minus the length of the attack it governs** — which is why a melee player
saw the same two branches trade places for a whole fight. The cooldown is now re-armed from the tick the branch
**ends** (`BranchPool.ArmCooldownFrom`). **No authored cooldown moved; the clock they run on did.**
`BranchPool.LastUsedTick` deliberately stays the commit tick, because that is what the culmination repeat rule
and the audit replay mean by "last used".

#### The rest beat

Nothing in the framework could decide to give the player a beat: one construct made space (the flat 0.35 s
neutral gap) and everything else removed it — anti-idle weighting ×2.5, cooldowns relaxed by half, a hard stop
that *forces* the idle breaker after 3.9 s, and a `Reposition` that re-decided every tick with no gap at all.

| value | number | derivation |
|---|---|---|
| `restAfterConsecutiveBranches` | **3** | derived from the anti-repeat structure: the phase-wide no-consecutive groups guarantee no group fires twice in a row, so three branches is the shortest run that can contain a full alternation (A, B, A). The rest lands the first moment the player has seen the pattern come back round. |
| `restBeatSeconds` | **1.20 s** | derived: the Mourning Phial takes 1.15 s to drink (§4), so the rest is exactly the window a heal fits inside. That makes it a beat the player can **spend**, not a pause they watch. |

The beat uses `RepositionGoal.Circle`, which existed in the enum and which Morrowfang never requested. A hound
circling is the readable form of "deciding": the distance holds, the bearing swings, and the next attack
therefore arrives from a different side. The motor moves it at its own `MoveSpeed` — **no new speed constant** —
and alternates the sweep direction on each entry to `Circle`.

**Why this is not the aggression weighting `BossBrain`'s header refused.** That header declined camera- or
lock-aware weighting because anything that lowers pressure in response to something the player controls is an
off switch the player holds. The rest reads exactly one input, `BossStateMachine.BranchesSinceRest` — a count of
branches *this boss* has committed, the same kind of fact as `LastBranchIndex`, which selection has always read.
It reads nothing about the player at all, so there is no input to manipulate; it cannot be farmed, because
"causing" a rest costs three of the boss's attacks, which is the fight and not an exploit; and it is bounded and
periodic rather than reactive, so it cannot be held open. A Break or Impact cancel does **not** count toward it:
the boss being knocked out of an attack is already the player's beat.

#### Measured

`MorrowfangDanceTests` publishes the gap histogram **before and after**, both arms in one process, on the same
seeds, at the same separations, against the same passive player. The before-arm is the Wave F pacing
reconstructed as data (one flat 0.35 s gap for every class, no rest, cooldowns at the commit tick), because a
before/after with no control arm is a claim rather than a measurement. A "gap" is every tick on which the boss
could not hurt the player — no step active **and** no ring or shard lane still crossing the floor.

| | before (Wave F pacing) | after (Wave G) |
|---|---|---|
| openings between branches | n 340 | n 238 |
|  median | 1.617 s | 1.750 s |
|  **interquartile range** | **0.167 s** | **1.200 s** |
|  longest | 2.267 s | 3.817 s |
| modal 0.25 s bucket holds | 37.2% | 25.4% |
| distinct 0.25 s buckets | 7 | 12 |
| distinct branch transitions | 23 | 32 |
| two commonest transitions together | 57.0% | **25.6%** |
| branches frozen inside 2.0 m | 76% | **19.7%** |
| the three melee branches' share | 87.2% | 57.3% |
| branches committed per minute | 28.5 | 19.9 |
| Recover: mean / longest / ≥ 1.5 s | 0.76 s / 1.35 s / 0 of 344 | 0.87 s / 1.35 s / 0 of 242 |

**The middle half of every opening used to span a tenth of a second.** That is the defect Joel felt, stated as
a number, and it is the one that moved: IQR **×7.2** while the median moved 0.13 s. The mean rose 1.459 → 1.881 s
because the distribution grew a tail, not because the fight slowed down in the middle.

**Consequences that were not targeted, and are recorded as risks.** The boss commits 30% fewer branches a
minute, and `MorrowfangDamageProfileTests` (12 runs × 90 s, passive player) falls **580.7 → 454.7 damage per
minute and 99 → 75 deaths over the same 12 × 90 s** — with no damage, Break or stamina value touched.
(Mean time to death in this run was 11.5–14.5 s per configuration; Wave F's per-configuration figure was not
recorded, so only the two aggregate numbers above are a comparison.)
That is also the cause R-067 could not name. The share of each minute on which the boss *could* hurt you rose
17.3% → 22.9%, because the branches it now reaches for are the long ones (the 1.55 s arc, the rings that
outlive their step). Fewer, bigger, more varied. See R-071, R-072, R-073.

**The combined effect of this lane and lane G3's roll and stamina reshaping is unmeasured until integration.**


### 7.4 The fight's shape — Wave H, lane H4 (2026-09-22)

Full working, distributions and derivations: `Docs/WaveH/H4_DANCE.md`. **No health, tell length, damage, Break,
guard-pressure, stamina, recovery or i-frame value moved, and neither did `BaseMoveSpeed`.**

#### The tell stride

The boss stood perfectly still for the whole of every wind-up — `BossEncounter`'s `Telegraph` case turned the body and
moved nothing, and every authored displacement starts from the tell *end*. Over 0.42–1.18 s that is 1.7–5.5 m of free
separation handed to a retreating player *before the attack's geometry starts*, while legality was tested before all
of it. Measured as the share of each branch's own authored band from which its first step can still make contact
against a chained roller: **21.2% mean, and both gap-closers at zero.**

| value | number | derivation |
|---|---|---|
| stride speed | `BaseMoveSpeed`, **4.2 m/s, unchanged** | not a new number. The boss is allowed to *use* its authored speed during a wind-up it spent frozen. |
| the arithmetic that makes that enough | 2.58 / 0.62 = **4.161 m/s** sustained roll retreat vs **4.200 m/s** | the exploit and its answer were **0.039 m/s** apart and nobody had put the two numbers side by side. A *running* player still gains 0.45 m/s, which is correct. |
| stop distance | the branch's own `distanceMin`, or `BodyRadius` 1.10 m where that is zero | no new magnitude; a hound cannot be closer to anything than its own body. No authored band moved. |
| which branches | 5 of 11 | only where §16.5/§16.7 authors the tell as a **step**. Refused for the coils (pounces), the plants (tolls) and the arcs — each with the branch's own tell prose as the reason. |

Measured after: 21.2% → **60.7%** mean band share against a chained roller; a player rolling once on the tell
0.660 → 0.785, so the roll still buys more than standing on every branch.

#### The leap's wind-up lead

A pounce froze its landing point 0.59 s before touchdown, so it landed where the player *was*. It is now displaced by
the radial ground the player gave up during the wind-up, scaled by `(lock lead + flight) / (tell − lock lead)` — for
Chain Pounce exactly **1:1**, so no constant enters. Committed, already-happened displacement read once at the lock
tick, still clamped by the leap's own `MaxTargetMetres`, and **defeated completely by a direction change after the
lock**. Chain Pounce 0% → 44% of its band, Twin Pounce 0% → 48%.

#### The rush's active-steering cap

| | lateral it buys over the rush's own 14 m run | one roll of player travel |
|---|---|---|
| 25° (A4's value) | 5.917 m | 2.58 m |
| **10°** | 2.431 m | 2.58 m |

Derived: `14 · sin θ ≤ dodgeTravelMetres` → `θ ≤ 10.62°`, and 10 is the whole degree under it. The steering *window*
(0.36 s, §16.5 "moderate during the first third") is unchanged. 18 of the kit's 20 steps already authored zero active
correction, so this was the only exception that needed moving; `bell_jaw_snap`'s 3° buys 0.13 m and is kept.

#### The rest beat becomes the mechanism

Wave G's own comment called its every-third-branch counter an approximation. H-R3 read the mechanism: **R18** rolls
independently after every action against that attack's own authored probability (Gyoubu: 100 on every attack act, 0 on
every repositioning act), and **R19** then draws the rest from a weighted menu.

| value | number | derivation |
|---|---|---|
| `restOdds` per branch | **100** on the 8 attack branches, **0** on the two arcs and the culmination | R18 `[DATA]`, and R18's own other half — a repositioning act returns 0, and an arc *is* a reposition. The culmination is 0 because §16.7 calls it "highly punishable at the end". |
| `restBitWaitSeconds` | **0.50** | `GOAL_COMMON_Wait`, datamined |
| `restBackAndSideSeconds` | **1.00** | shortest observed `GOAL_COMMON_SidewayMove`, datamined |
| `restBackSeconds` | **2.00** | floor of `GOAL_COMMON_LeaveTarget`'s `rand_float(2,4)`, datamined |
| `restBackstepSeconds` | **0.262** | derived: `BodyRadius / BaseMoveSpeed` = 1.1 / 4.2, one boss step. No new magnitude. |
| menu weights 45 / 25 / 15 / 10 / 5 | **mine, and derived rather than felt** | chosen so the expected added neutral is `0.365 s` per branch against the `0.400 s` Wave G's mechanism cost — **91%, the same cost with a different shape.** Wave G's rest was 1.200 s or nothing; this is 0.000 s on 45% of rests and five distinct lengths up to 2.000 s. |

`Back` / `BackAndSide` / `Backstep` give ground **only inside `PreferredBandMax`**, so a spacing beat can never become
a second escape for a player who already ran. Control arm: `restUsesPerAttackOdds` false reproduces Wave G exactly and
`Validate` refuses it on a shipping asset, the same shape as `cooldownArmsAtRecoveryEnd`.

#### Strings self-terminate

`StepConditionKind.PlayerInCone` at **±90°** on middle links, nothing on the finisher — H-R3 R5/R6's
`ComboRepeat successAngle 90` / `ComboFinal successAngle 180`. Enforced by `BranchDefinition.Validate`, not by
convention. Applied to the kit's only two strings with middle links (`first_toll_frenzy`, `broken_toll`); the four
two-step branches have no middle and are deliberately unchanged, because gating their second step would delete the
finisher that R6 says must always come out.

#### The contract export

`morrowfang-attacks.json` wrote a single linear `motion.forward` from `DistanceMetres`, which is authored only for
Lunge, Rush and Retreat — so a 4.5–11 m pounce and a 3.5 m / 225° arc both exported **0.00 m of travel**. Every kind is
decomposed exactly now (`MorrowfangMotion.PlanarDisplacement`): arc `(r(1−cos θ), −r sin θ)`, pounce its guaranteed
floor with the band beside it. `dragging_circle` 0.00 → **5.975 forward / 2.475 lateral / 13.74 m of path**. This is
the second wave running to fix this file; the rule is now a test.

## 8. Modes (§15.11)

| Mode | Incoming damage | Boss Break recovery | Other |
|---|---|---|---|
| Standard | ×1.00 | ×1.00 | intended tuning |
| Rehearsal | ×0.75 | ×0.80 | optional phase checkpoint once reached; clears labeled honestly |
| Ordeal | ×1.15 | — | selected recoveries slightly tighter, never below animation truth |

Practice Phase: standardized resources; separate records; no clear credit; restart < 3 s.

## 9. Change log

| Date | Value | From → To | Evidence | Approved by |
|---|---|---|---|---|
| 2026-09-04 | (ledger created; all values are spec starting values) | — | `Docs/MASTER_PROMPT.txt` | root |
| 2026-09-20 | `morrowfang.p1.collar_toll` selection distance band | 3.5–12.0 m → 3.5–8.5 m | D-7. The ring IS the reach and A4 §5.1 authors it at 9 m/s to a maximum radius of 8.5 m, so at 12 m the hound planted, tolled twice and the ring stopped 3.5 m short: 0 HitRequests at the band maximum (`MorrowfangBranchReachTests`, 2026-09-20). 12.0 was a proposed value (`Docs/ATTACK_CATALOG.md` marks it `p`), not spec-pinned. Re-banded to the distance the attack covers rather than widening the ring past its authored radius. Broken Toll keeps 12.0 m because its shard lanes reach it (measured: 1 request, 12 damage, at 12.00 m). | D-7 lane; root to ratify |
| 2026-09-21 | Dodge travel distance | 3.35 m → 2.58 m | Wave F, F-4. Rolling outran running by 49% indefinitely (6.93 m/s sustained vs 4.65 m/s) while invulnerable ~45% of the time. 2.58 = 0.90 × 4.65 × the authored 37-tick clip; the 0.90 margin is chosen, the rest is derived from `Art/Generated/Player/clips.json`. Measured after: 4.16 m/s = 0.91× the run (Maul 0.85×, Glaive 0.95×), `PlayerRollShapeTests.ChainRollingDoesNotOutrunRunning`, TestResults/EditMode/20260920-233326. | F4 lane; root to ratify |
| 2026-09-21 | Dodge late recovery cancel | 0.49 s (tick 29) → 0.62 s (tick 37) | Wave F, F-4. `CancelMask.All` opened at the exact tick travel ended, so the roll's authored 29→37 settle was eight ticks the state machine discarded and a roll could be cancelled into another roll. The cancel is now the clip's own end; the dodge attack still opens at tick 23 where the i-frames end (spec §13.2 "no overlap"). Vulnerable committed tail 6 ticks → 14. | F4 lane; root to ratify |
| 2026-09-21 | Boss neutral gap after a branch | one flat 0.35 s for every branch → a `PunishClass` ladder: Light 0.20, Medium 0.40, Heavy 0.70, Major 1.00 s | Wave G, G2. `PunishClass` was authored on all 11 branches and read by nothing on the pacing path, so every opening was recovery + 0.35 s and a 0.20 s reaction bought exactly one hit every time. Derived from `attacks.json` (one Vigil light costs 36 t landed-and-out, two 59 t, three 89 t, a Maul heavy 76 t, a full charge 129 t); see §7.3 for which magnitudes are derived and which chosen. **No recovery, damage, Break or stamina value moved** — the gap is not animation. `MorrowfangPunishLadderTests`, `MorrowfangDanceTests`. | G2 lane; root to ratify |
| 2026-09-21 | Branch cooldown arming point | commit tick → the tick the branch ends | Wave G, G2. A branch's own duration ate its own cooldown: `foreclaw_rake`'s 2.0 s had 0.35 s left when the branch ended, `bell_jaw_snap`'s 1.6 s had 0.48 s, so at melee range nothing was ever really locked out and the same two branches alternated. **No authored cooldown number moved.** `BranchPool.ArmCooldownFrom`; control arm `cooldownArmsAtRecoveryEnd`. | G2 lane; root to ratify |
| 2026-09-21 | Boss rest beat | did not exist → one 1.20 s circling beat after every 3 committed branches | Wave G, G2. Nothing in the framework could choose to give the player a beat. 3 is derived from the no-consecutive group structure (the shortest run containing a full A-B-A alternation); 1.20 s is derived from the Mourning Phial's 1.15 s, so the rest is a window a heal fits in. Boss-side history only — it reads no player state, which is why it is not the aggression weighting `BossBrain`'s header refused. | G2 lane; root to ratify |
| 2026-09-21 | `RepositionGoal.Circle` behaviour | a bare tangent step that nothing requested → holds a radius, alternates direction, and with no distance named holds `BossMotor.PreferredBandMin/Max` (2.5–4.0 m) | Wave G, G2. The band was already documented as "where the boss RESTS when nothing else is asked of it" and nothing ever rested in it: every melee lunge walks the hound forward (rake 0.9 m, snap 0.55 m) and no goal walked it back, so **76% of branches froze inside 2.0 m** where only three of seven Phase One branches are legal. The rest beat is the one moment nothing else is asked of the motor. **No authored band or attack range moved** — measured after: inside 2.0 m 76 → 19.7%, the two commonest transitions 57.0 → 25.6%. `BossGateAndRepositionTests.Circle_*`, `MorrowfangDanceTests`. | G2 lane; root to ratify |
| 2026-09-21 | Dodge travel curve (`dodgeEaseExponent`) | dead field → 2 | Wave F, F-7. The field was serialized, exposed and read by nothing because `MotionSpec.Progress` hard-coded smoothstep. Wired: travel inside the authored i-frame window 61.0% → 71.8%. Every other authored move passes no exponent and is bit-for-bit unchanged. | F4 lane; root to ratify |
| 2026-09-21 | Weapon move speed / dodge distance | 0.96 / 1.03 and 0.94 / 1.05 → 0.88 / 1.08 and 0.82 / 1.12 | Wave F, F-3 motion half. ±3.5% and ±5% is below the perception threshold for a speed difference; signs and identities unchanged. **Chosen, not derived.** The move multiplier now also scales an attack's authored lunge, which it never did. | F4 lane; root to ratify |
| 2026-09-21 | Exhausted move speed scale | (nothing) → 0.55 | Wave F, F-4. Exhaustion had no physical consequence: `IsExhausted` was read by two tests and nothing else. 0.55 reuses the authored `guardMoveSpeedScale` rather than inventing a figure. Measured: 4.65 → 2.56 m/s. **Chosen.** | F4 lane; root to ratify |
| 2026-09-21 | `AttackDefinition.entryBlend` | 0 occurrences in attacks.json → authored on 33 of 34 rows, 0.033–0.120 s | Wave F, F-7. One hard-coded 0.045 s cross-fade served all 33 attacks. Each row is windUp/4 clamped to [0.033, 0.120] s and never past its first active window; the ¼ fraction is **chosen**. Validator rule V-12 also had to be corrected — its `trackingStart` clause made a positive value unauthorable on 28 of the 34 rows. | F4 lane; root to ratify |
| 2026-09-20 | Morrowfang boss hit geometry | one 2.55 m frontal capsule for every attack → six per-attack synthesized placeholder volumes, two of which outlive their step | D-7. §7.2 above. Placeholder in both states; no damage, guard-pressure, Break or recovery number moved. | D-7 lane; root to ratify |
| 2026-09-21 | Morrowfang impact: knockback, hit-stop, camera impulse, impulse category | one flat pair for all 20 steps (0.55 m over 0.18 s, hit-stop 0.05/0.09, impulse 0.20/0.38 clamped to 0.20) -> derived per step: knockback 0.18-0.80 m over 0.10/0.28/0.57 s, hit-stop 0.04-0.09 s, impulse 0.12-0.38 in its own cap band | Wave F, F-5. `Bellwrought.Combat.ImpactProfile` interpolates each step's values along ONE authored axis, its own `guardPressure` (10-52 across the kit), between anchors that are all numbers this project already authored: 0.18 m = the smallest `PostContactSlideMetres` in the kit; 0.80 m = the root travel `hurt_knockdown` authors by the tick the body is fully down (`unfinished_anim.py` key 34); 0.04 s = the player's own lightest landed-hit hit-stop (`vigil.light1`); 0.09 s, 0.20 and 0.38 = the flat values Morrowfang already shipped, which are therefore CEILINGS that do not move. Push durations are the tick each reaction clip stops absorbing the blow (6 / 17 / 34). **No damage, guard-pressure, Break, stamina, i-frame, active-window or timing value moved.** Measured restraint: kit-wide hit-stop 1.20 s -> 1.24 s (ceiling unchanged at 0.09, largest single rise 0.01 s), camera impulse quieter on 15 of 20 steps and louder on 5. `MorrowfangImpactProfileTests`, `ImpactProfileTests`, `HitReactionTests` (EditMode 20260920-233644, 134/134). | F3 lane; root to ratify |
| 2026-09-21 | Morrowfang damage profile (passive-player ceiling) | 559.9 -> 580.7 damage/min, 96 -> 99 deaths over the same 12 runs x 90 s and the same seeds | Wave F, F-5/F-6, measured because R-051 asks for it. The cause is the knockdown, not the knockback: `ReactionKind.Knockdown` is now reachable for InterruptClass.Heavy + DamageClass.High (the two rushes and the three pounces, 9.4% of landed hits), replacing a 37-tick stagger with 96 ticks. The per-step table shows both halves of the mechanism - pounces land LESS (29 -> 12 hits, the push moves the player out of the landing radius) and close hits land MORE (bell_jaw_snap 189 -> 229, foreclaw_rake 138 -> 164). **Not isolated:** lanes F1 and F4 were changing the same working tree between the two runs, so +3.7% is an upper bound on what F3 did. Recorded as R-059, NOT tuned. `MorrowfangDamageProfileTests`, TestResults/PlayMode 20260920-230948 (before) and 20260920-234745 (after). | F3 lane; root to ratify |
| 2026-09-21 | Dodge invulnerability window | 0.17–0.39 s (ticks [10, 23), 13 t) → **0.10–0.40 s (ticks [6, 24), 18 t)** | Wave G, G-3. `foreclaw_rake`'s active window is 15 ticks, so no roll start covered it and four of Morrowfang's twenty steps had margin −2 — the mechanical reason "the rolls dont dodge anything". 18 = 48% of the authored 37-tick clip, the fraction DS3's mid-roll spends invulnerable (THE_DANCE_SPEC §1); the PLACEMENT is the clip's own: tick 6 is `dodge_clip`'s "crouch + push" key and tick 26 its landing key, so the window now starts and stops where the silhouette does, which is §6's readability fix with no cue added. **The clip, the 2.58 m of travel, the 37-tick commitment and the 22 stamina did not move.** Timing margins: 9 of 20 steps negative → 5 (all five are 60–93-tick sweeps answered by travel, not by a window). `PlayerRollAnswersTheFightTests`, TestResults/EditMode/20260921-213959. | G3 lane; root to ratify |
| 2026-09-21 | Dodge attack earliest | 0.39 s (tick 23) → 0.40 s (tick 24) | Wave G, G-3. Not a retune: the authored rule is "where the i-frames end" (spec §13.2 "no overlap", enforced by `AttackValidator`), so it follows the window. `ScriptedInputSource.DodgeProgressAtDodgeAttack` 0.92814 → 0.95181 with it. | G3 lane; root to ratify |
| 2026-09-21 | Stamina regen delay | 0.62 s (37 t) → **0.25 s (15 t)** | Wave G, G-3. 0.62 was bit-identical to `dodgeDurationSeconds` and `dodgeLateCancelSeconds`, and the delay is armed at acceptance (spec §12.4), so it expired on the exact tick the next roll became legal: a chained roll regenerated on ZERO ticks, forever, by construction. 0.25 s sits under every action-to-action interval the kit can produce (the roll's 37-tick cadence, `vigil.light1`'s 20-tick `comboStart`). **Chosen** on the 0.10 s grid §22's Resonances already use. No special-case re-arm rule was added; the rule only misbehaved because of the magnitude. | G3 lane; root to ratify |
| 2026-09-21 | Stamina regen rate | 30/s → **40/s** (guarded 10/s unchanged) | Wave G, G-3, and this row corrects the brief's premise. The delay alone CANNOT fix the economy: at 30/s a 171-tick cycle supplies at most 85.5 stamina with no block at all, against a 73-stamina load, so the whole delay budget for a net-zero cycle is 25 ticks across four spends and no arming rule fits 4 × 37 into 25. The rate is the binding constraint. **Chosen**; the floor is derived (35.6/s is break-even at a 15-tick delay) and 40 was taken as the next round value above it. Measured: two rolls + two lights per phase-one cycle −53.0 → +1.0; a full bar funded 1 cycle of that load and now funds it indefinitely. The cost is that a full bar buys 12 consecutive rolls instead of 5 — see R-066. The roll's 22 stamina was deliberately NOT lowered. `PlayerRollAnswersTheFightTests.TheBarSurvivesTwoRollsAndTwoHitsPerBossCycle`, TestResults/EditMode/20260921-213959. | G3 lane; root to ratify |
| 2026-09-22 | Morrowfang tell behaviour | the boss was stationary for the whole of every 0.42–1.18 s wind-up → 5 of 11 branches close at the boss's own unchanged `BaseMoveSpeed` during the tell, stopping at their own `distanceMin` | Wave H, H4. Branch legality is tested at SELECTION and the authored displacement does not start until the tell ENDS, so every attack handed a retreating player 1.7–5.5 m before its geometry began. **No speed changed**: 4.2 m/s is §16.4 and untouched — the boss is allowed to use it during a wind-up. The arithmetic was already in the fight: a chained roll sustains 2.58 / 0.62 = **4.161 m/s** against the boss's **4.200**, and a RUNNING player still gains 0.45 m/s. Stop distances are each branch's own `distanceMin` or `BodyRadius`, so no authored band moved. Measured (closed form over the shipping data): share of each branch's own band from which it can still contact a chained roller **21.2% → 60.7%**, both gap-closers **0% → 44/48%**. `MorrowfangKitingTests`. | H4 lane; root to ratify |
| 2026-09-22 | Chain Pounce / Twin Pounce landing point | frozen 0.59 s before touchdown → displaced by the radial ground the player gave up during the wind-up, scaled 1:1, still clamped by `MaxTargetMetres` | Wave H, H4. Both leaps landed where the player WAS and could not reach a chained roller from anywhere inside their own bands. The lead is committed, already-happened displacement read once at the lock tick (H-R3 R29's fairness line), and a direction change after the lock defeats it completely — dodging still works, kiting does not. **No leap distance, band, tell or flight time moved.** `MorrowfangKitingTests`. | H4 lane; root to ratify |
| 2026-09-22 | Shoulder Rush / Frenzy Rush active correction cap | 25° → **10°** | Wave H, H4. H-R3 R22: an attack meant to be dodged BY DIRECTION is authored to zero tracking, and 18 of the kit's 20 steps already are. 25° bought 5.917 m of lateral over the rush's own 14 m run against a 2.58 m roll, so it out-reached the dodge §16.5 says it should leave open. Derived: `14 · sin θ ≤ 2.58` → θ ≤ 10.62°. The 0.36 s steering WINDOW is unchanged. `bell_jaw_snap`'s 3° (0.13 m) is kept. `MorrowfangKitingTests`. | H4 lane; root to ratify |
| 2026-09-22 | Boss rest beat | one 1.20 s circling beat every 3 branches → a per-attack probability (100 / 0) plus a weighted menu: NoAct 45 @ 0.000 s, BitWait 25 @ 0.500, Backstep 15 @ 0.262, BackAndSide 10 @ 1.000, Back 5 @ 2.000 | Wave H, H4. H-R3 R18/R19, datamined: an independent roll after EVERY action against that attack's own odds, then a weighted draw for what the rest looks like. The DURATIONS are DS3's; the WEIGHTS are mine and were chosen so the expected added neutral is **0.365 s/branch against the 0.400 s it replaces (91%)** — the same cost with a different shape, which is the whole argument, since Wave G's own rule is that an improved mean proves nothing. Odds 0 on the two arcs (R18: a repositioning act returns 0) and on the culmination (§16.7 "highly punishable at the end"). Back/BackAndSide/Backstep give ground only inside `PreferredBandMax`, so a rest can never help a kiter. Control arm `restUsesPerAttackOdds`. `MorrowfangRestAndStringTests`. | H4 lane; root to ratify |
| 2026-09-22 | Boss string grammar (middle links) | every step of a frozen branch ran unconditionally → middle links of a 3+ step string gate on a ±90° cone; finishers gate on nothing | Wave H, H4. H-R3 R5/R6 `[DATA]`: `ComboRepeat successAngle 90`, `ComboFinal successAngle 180`. It is how a DS3 string stops on its own when the player leaves while still always ending on a silhouette the player can learn. Enforced by `BranchDefinition.Validate` rather than by convention. Applied to `first_toll_frenzy` (two middles) and `broken_toll` (the shard volley); the four TWO-step branches are deliberately unchanged, because a two-link string has no middle link and gating its second step would delete the finisher. **No step timing, damage or recovery moved.** `MorrowfangRestAndStringTests`. | H4 lane; root to ratify |
| 2026-09-22 | `morrowfang-attacks.json` motion export | one linear `motion.forward` from `DistanceMetres`, so every Pounce and Arc exported **0.00 m of travel** → an exact planar decomposition per `MorrowfangMotionKind`, plus `arc.kind` and machine-readable `qaTags` | Wave H, H4. `DistanceMetres` is authored only for Lunge/Rush/Retreat; a pounce carries its travel in Min/MaxTargetMetres and an arc in ArcRadius/ArcDegrees. The file has now caused two wrong conclusions in two waves (Wave F fixed the same export zeroing knockback, hitStop and impulse). `dragging_circle` 0.00 → 5.975 forward / 2.475 lateral / 13.74 m of path; the frenzy's 2.5 m `PreMotion` retreat had no representation at all and now has one. **No authored motion value changed — only what the file says about them.** `MorrowfangRestAndStringTests.TheGeneratedExportRepresentsEveryMotionKindHonestly`. | H4 lane; root to ratify |
| 2026-09-22 | Boss reposition when the pool is blocked by ARENA SPACE | fell through to `phase.DefaultReposition` (= `Approach`), i.e. a boss with no runway walked further into the wall → `BossBrain.TryRecoverArenaSpace` names a `Retreat` to the pool's own smallest runway deficit, capped at its widest band | Wave H, H4, R-072. The gate found a player standing at 9 m (`ArenaSceneRoot.thresholdRadius`, the arena's own fight-start distance) taking **zero attacks in fifteen seconds at every one of 24 camera yaws**. Not a camera finding - the count was uniformly zero, so the sweep's invariance held. At 9 m only two Phase One branches are legal and both need forward runway (pounce 6.0 m, rush 8.0 m); every attack walks the boss forward, so the pair marches to the wall and the boss ends pinned facing outward with ~0 runway. H-R3 R20 `[DATA]` is the missing rule: a boss with no room picks a different act. Backing off k metres increases forward runway by exactly k, so the distance is derived, not chosen. **No band widened, no cooldown lowered** - `MorrowfangKitingTests.ABossWithNoRoomBacksOffInsteadOfWalkingFurtherIntoTheWall` asserts exactly two branches stay legal at 9 m, so a fix by widening would fail it. Offline port, 8 seeds x 15 s: 9 m went 1.62 -> 4.00 attacks and the 4 m control row did not move. | H4 lane; root to ratify |
| 2026-09-22 | Tell stride vs `RequiredRunwayForward` | the stride spent runway the branch reserved at selection → it may spend only the SURPLUS (`FreeRunwayForward - RequiredRunwayForward`, recomputed per tick) | Wave H, H4, R-072, and the one thing in this lane I provably broke. Shoulder Rush is selected only with 8.0 m of clear floor and the stride then gave up to 0.82 x 4.2 = 3.44 m of it to its own wind-up - **the same defect class this lane exists to fix** (a quantity measured at selection and invalidated during the tell), introduced by the fix for it. `BossMotor.TickTellStride`. | H4 lane; root to ratify |
