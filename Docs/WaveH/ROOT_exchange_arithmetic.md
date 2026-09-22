# The exchange, as arithmetic — root's own working

Not produced by any lane. This is the number that turns Joel's sentence

> "I dont feel a push and pull with Morrowfang right now, i hit him a bit, and then suddenly im dying"

into something a lane can be held to.

## Inputs, all from committed sources

| Value | Number | Source |
|---|---|---|
| Morrowfang health | 1,180 | `Docs/BALANCE.md` §7 |
| Player health | 100 | `Data/Weapons/attacks.json` `player.maxHealth` |
| Phials | 3 x 42 heal | same, `phials` / `phialHeal` |
| Intended first clear | 3-7 min | `Docs/MASTER_PROMPT.txt:2351` |
| Intended clean repeat clear | 2.5-4.5 min | `Docs/MASTER_PROMPT.txt:2352` |
| Mean Morrowfang attack damage | 22 (range 12-32) | `Data/Bosses/Morrowfang/morrowfang-attacks.json`, 20 steps |
| Player damage, scripted never-roll | 463.7 dmg/min | Wave G combined measurement, control arm |
| Damage taken, scripted roll-on-tell | 295.7 dmg/min | Wave G combined measurement |

## The result

Effective player health is **226** (100 + three phials). At a mean 22 damage per boss hit:

**The player may be hit about ten times. Not per minute — in the entire fight.**

That figure is invariant to clear time, which is what makes it the right target:

| Clear time | Survivable intake | Hits per minute | Total hits allowed |
|---|---|---|---|
| 2.5 min | 90.4 dmg/min | 4.1 | 10.3 |
| 3.0 min | 75.3 dmg/min | 3.4 | 10.3 |
| 4.5 min | 50.2 dmg/min | 2.3 | 10.3 |
| 7.0 min | 32.3 dmg/min | 1.5 | 10.3 |

**A scripted player rolling on the tell currently takes 295.7 dmg/min — 13.4 hits per minute.** That is
between 3.9x and 9.2x the survivable rate, and over a three-minute fight it is roughly four times the
player's entire hit budget every single minute.

## What this does and does not prove

The health pool is **correct**: 1,180 against 463.7 dmg/min is a 2.54-minute fight for a scripted player
who never rolls and never stops swinging, which sits exactly at the fast end of the authored 2.5-4.5 min
repeat-clear band. **Nobody needs to touch Morrowfang's health.**

What is wrong is the intake, and the honest qualifier is the one Wave G already published: a fixed script
cannot time a roll, so 295.7 is the damage taken by a player who rolls at the right *moment in the script*
and not at the right *moment in the animation*. A human who reads a tell should take far less. The number
is therefore an upper bound on a bad player, not a measurement of a good one.

But the target derived from it is not contingent on any of that, because it comes from the health pool and
the authored clear time alone:

> **A competent player must be able to hold Morrowfang to roughly 1.5-3.5 hits per minute.**

That is the acceptance criterion. It is falsifiable, it needs no assumption about scripted behaviour, and
any lane proposing a change to damage, spacing, openings, i-frames or stamina can be asked what it does to
this one number.

## The scope consequence

Joel: *"no need for parry slop right now we just need that authentic DS3 experience of fwacking your sword
or magic or whatever into a boss and rolling."*

This aligns with the design contract rather than cutting against it. `MASTER_PROMPT.txt` §17.1 assigns
"guard and perfect guard" to **Dame Avel**, boss two. Morrowfang's own §16.1 purpose list leads with
independent movement and facing, early tracking versus committed movement, and dodge timing. The beast
fight is the roll fight by design.

So the ten-hit budget must be survivable **without guarding at all**. That is a testable claim and Wave H
should test it: a no-guard arm that clears, or the fight is not the fight the contract describes.

---

# The finding that reframes the wave: the roll is a retreat, not a dodge

Root re-ran `PlayerRollAgainstMorrowfangTests` on `bb49f1f` (PlayMode 1/1, `TestResults/PlayMode/20260922-001546.xml`).
The per-policy summary, six runs each:

| policy | rolls | i-frame dodges | dmg/min | deaths |
|---|---|---|---|---|
| never roll | 0 | 0 | 463.7 | 26 |
| **spam (roll constantly, no timing)** | **400** | **12** | **170.7** | **7** |
| on the tell, lead 0 | 124 | 14 | 295.7 | 16 |
| on the tell, lead 6 | 94 | 5 | 427.3 | 24 |
| on the tell, lead 12 | 26 | 2 | 484.5 | 27 |

**Rolling constantly in no particular direction is 42% better than rolling exactly when the boss commits.**
Seven deaths against sixteen. And the i-frame column is nearly identical between them — 12 against 14 — so
the protection is not coming from invulnerability in either arm.

It is coming from **distance**. The spam arm ends 5.7-18.7 m from the boss; the tell arm ends 1.2-7.4 m.

That is the whole of "the rolls suck, they dont dodge anything". They do work — by **leaving**, not by
passing through. Out of 400 rolls, twelve passed through an attack. The invulnerability window that three
waves have now re-tuned is, in play, decorative.

## Why leaving works: the boss cannot re-engage

Every phase-one branch is gated on range at selection:

| branch | legal range | cone half-width | note |
|---|---|---|---|
| Bell jaw snap | 0 - 2.6 m | 45 deg | |
| Foreclaw rake | 0 - 3.4 m | 70 deg | |
| Rake-bite delay | 0 - 3.2 m | 60 deg | |
| Dragging circle | 2.5 - 7.0 m | 180 deg | |
| Collar toll | 3.5 - 8.5 m | 180 deg | |
| Chain pounce | 4.5 - 11.0 m | 60 deg | needs 6.0 m runway |
| Shoulder rush | 6.0 - 14.0 m | 35 deg | needs 8.0 m runway, 6.5 s cooldown, **lowest weight in the kit (12)** |

**Past 14 m no phase-one branch is legal at all.** Between 11 and 14 m the only legal attack is the rush,
which additionally needs the player inside a 35 degree cone and has the longest cooldown and the lowest
selection weight in the kit.

And the player is simply faster: **4.65 m/s running against the boss's 4.2 m/s** (`Scripts/Bosses/BossMotor.cs:23`,
`MorrowfangTuning.cs:26` vs `attacks.json` `baseMoveSpeed`). Once the player is out, the boss closes at
0.45 m/s and can never re-engage on its own terms.

## Two corrections to my own reading, recorded

**I nearly reported that seventeen of twenty attack steps travel under a metre and that a pounce travels
zero.** That came from `Data/Bosses/Morrowfang/morrowfang-attacks.json`, which exports a single linear
`motion.forward` and therefore writes `0.00` for every non-linear motion kind. The source of truth
(`MorrowfangAttackTable.cs`) shows a real gap-closing vocabulary: Lunge 0.6-0.9 m (7 steps), **Pounce
3.0-11.0 m at 10.2-25.0 m/s (3 steps)**, **Rush 14 m (2 steps)**, Arc 3.5 m radius over 160-225 deg
(3 steps), None (5 steps), Retreat (1 step). The boss lunges, pounces, rushes and arcs. The claim was
false and the export caused it.

This is the **second** time this generated export has misled root — Wave F found it writing
`knockback 0, hitStop 0, impulse 0` for all twenty steps while the live table had real values. F-5 fixed
those four fields. It did not fix `motion`. **A generated export that silently writes a wrong value is
worse than one that writes nothing**, and this one has now cost two wrong conclusions.

## What is verified and what is not

Verified by reading the source of truth or by running the measurement myself: the distance gates, the two
move speeds, the policy table above, and the export defect.

**Not verified: the precise mechanism by which leaving wins.** The likely story is that branch legality is
evaluated at selection while tells run 0.42-1.18 s, and one roll covers 2.58 m in 0.49 s — so the player
can walk out of a 2.6-3.4 m melee gate during the tell and the attack whiffs into empty floor. That is
consistent with everything above but I have **not** measured distance-at-selection against
distance-at-active, and it should not be treated as established until someone does.
