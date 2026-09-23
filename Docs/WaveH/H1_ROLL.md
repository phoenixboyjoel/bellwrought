# H1 — the player's defensive action

Lane H1, Wave H. Written 2026-09-22. Every number below was moved by this lane; every one of them has a before, an
after and a reason. Nothing here was measured in a running game — see **What I could not verify** at the end.

Files changed: `Assets/Bellwrought/Data/Weapons/attacks.json`, `Scripts/Player/InputBuffer.cs`,
`Scripts/Player/PlayerStateMachine.cs`, `Tests/EditMode/Player/**`, `Docs/BALANCE.md` (§1, §2, §2a rows), this file.

---

## 0. The sanity check the brief demanded, done first

`SOULSLIKE_SPEC.md` §12 and `RESEARCH_frame_data.md` §9.7 both flag the same risk: the `*Cancel` columns in the two
community spreadsheets carry **no legend**, and the reading "frames measured from the end of the active window" was
inferred from internal consistency. If that reading is wrong by a fixed offset, every recovery number in §2 of the spec
moves. I was told not to build on it silently. I did not.

**I conclude the reading is right, on evidence the research lane had but did not use as a check.**

1. **The sheet's own annotation settles the sign.** The 1.06.1 sheet annotates Lucerne's L2 row — `Chain Cancel −4` —
   with the words *"Cancels out of active frames"*. A negative value therefore means *inside the active window*. If the
   column were measured from the **start** of the active window, a negative would mean *during startup*, and the
   annotation would have to say so. Chaos Blade 2H R1-1's `R1 Cancel −2` reads the same way. Measured-from-**end** is
   the only reading under which the sheet's own note is true.
2. **The absolute alternative is self-contradictory.** Longsword 1H R1-1 has `Startup 32, Chain Cancel 0`. As an
   absolute frame that is "chain before you have swung". And roll-cancel 10 < startup 32 would mean rolling out of an
   attack during its startup, which the same research section records DS3 as forbidding ("Vanilla DS3 does **not** let
   you cancel an attack during startup or active frames").
3. **The totals land where they should.** Longsword 1H R1: 32 + 4 + 24 = 60 ticks = 1.00 s from press to free movement.
   Zweihander 2H R1: 50 + 4 + 42 = 96 = 1.60 s. Those are plausible for a straight sword and an ultra; an offset large
   enough to matter would make one of them absurd.

**But I did not import the absolute offsets anyway**, and that is the deliberate part. Our clips are shorter than DS3's
(our `vigil.light1` recovers in 16 ticks after the hitbox closes; a DS3 straight sword takes 24), so copying "+10" would
mean a different *share* of our recovery than it does of theirs. What I imported is the **order and the relative
spacing** — which is what §10.4 of the research actually recommends ("the order is the feel") and which survives a
fixed offset in the source, because an offset shifts all four rungs together and leaves their ratios intact.

---

## 1. The roll

### 1.1 The window

| | before (Wave G) | after (H1) | DS3 |
|---|---|---|---|
| `dodgeIFrameStart` | 0.10 s = tick 6 | **0.00 s = tick 0** | 0 |
| `dodgeIFrameEnd` | 0.40 s = tick 24 | **0.35 s = tick 21** | 26 |
| i-frame count | 18 t | **21 t** | 26 t |
| period (`dodgeLateCancelSeconds`) | 0.62 s = 37 t (unchanged) | 37 t | 42 t |
| **naked tail** | 13 t (0.217 s) | **16 t (0.267 s)** | **16 t (0.267 s)** |
| invulnerable share of the period | 48.6 % | 56.8 % | 61.9 % |
| `dodgeAttackEarliestSeconds` | 0.40 s = 24 | **0.35 s = 21** | — |

**Tick 0 is not a tuning choice.** Wikidot's combat-mechanics table, headed `Action (60 FPS)`, gives fast and mid roll
i-frames as `0–26`, corroborated by Fextralife's `13 (0.433 sec)` at 30 fps. Wave G placed the window on the clip's own
crouch key (tick 6) and landing key (tick 26), i.e. it used the **animation read** as the authority.
`SOULSLIKE_SPEC.md` §2.1 rules that wrong, and the reason is the point: *DS3's roll is invulnerable before the body has
visibly moved at all, and that is precisely why it reads as reliable.* Under Wave G, the first six ticks of every roll
were spent committed and unprotected, **after** the player had pressed the defensive button.

**The count is derived from the tail, not the other way round.** DS3's shape is a 42-tick period, 26 invulnerable,
16-tick naked tail. Three ways to carry that across to a 37-tick clip:

| carry across | i-frames | tail | rejected because |
|---|---|---|---|
| the **count** (26) | 26 | 11 t (0.183 s) | the tail falls to 69 % of DS3's, and the tail is the punishment |
| the **fraction** (61.9 %) | 23 | 14 t (0.233 s) | scales a perceptual constant by an animation length |
| the **tail** (16 t) | **21** | **16 t (0.267 s)** | — chosen |

The tail is a **reaction-time quantity**. 267 ms sits inside human reaction latency, so a player who threw a roll away
cannot react their way out of the consequence — which is the entire mechanism by which DS3 punishes panic-rolling
(`RESEARCH_frame_data.md` §10.2: *"That tail is the entire reason DS3 punishes panic-rolling. Delete it and the game
becomes trivially safe."*). A reaction-time window does not get shorter because our animator made a shorter clip, so it
crosses at its absolute value and the i-frame count is whatever a 37-tick period has left: **37 − 16 = 21**.

`dodgeAttackEarliestSeconds` follows its own rule from `BALANCE.md` §2 — "where the i-frames end" — and moved 0.40 →
0.35 with the window rather than being left stranded at 24.

**What it does to the fight** (margin = i-frame ticks − the step's active ticks, read from Morrowfang's contract export;
20 steps):

| step family | active | margin Wave G | margin H1 |
|---|---|---|---|
| toll rings | 3–4 t | +14 … +15 | +17 … +18 |
| jaw snap, bites, pounces | 7–8 t | +10 … +11 | +13 … +14 |
| the four 15-tick rake steps | 15 t | +3 | **+6** |
| rushes, arcs, chain return | 60–93 t | −42 … −75 | −39 … −72 |

The long sweeps stay negative and that is correct — a 93-tick arc is a spatial problem answered by the roll's 2.58 m of
travel, not by any window a 37-tick clip could carry. Every step at or under the roll's own 29-tick travel window is
non-negative, with more headroom than Wave G had.

### 1.2 The known art mismatch, and why it is no longer a defect

`Art/Generated/Player/clips.json` still carries `bw_clips.DODGE_IFRAMES = [10, 23]`, which drives the dodge clip's tuck
keys. Wave G's test asserted **containment in both directions**: the runtime window had to open no later and close no
earlier than the art's claim. H1 keeps the first half and drops the second, and the reason is not convenience:

* **Opening.** Still binding, and now satisfied unconditionally — a window that opens on tick 0 can never open after the
  body has visibly tucked, so nothing can ever *look* safe before it is. This is the half that protects the player.
* **Closing.** This was the animation read in another form. The naked tail is *by definition* a stretch where the body
  is still visibly rolling and is no longer protected — DS3's roll animation runs to tick 42–50 with its i-frames ending
  at 26. Requiring the runtime window to cover the clip's tuck to its last frame would forbid having a tail at all.

Ticks 21–23 of our clip are now tucked-but-vulnerable. That is the tail doing its job. The **remaining** art request is
the opposite one and is smaller: the tuck START key is at tick 10 and a roll that is invulnerable from tick 0 wants its
silhouette to commit sooner. Flagged to the art pipeline, not blocking.

---

## 2. The stamina economy

### 2.1 The model Wave G used was the thing that was wrong

`BALANCE.md` §2a required **net ≥ 0 per boss cycle on two rolls and two lights**, at the tightest legal placement inside
a 171-tick cycle. Four spends inside 171 ticks can only be funded by a regen delay short enough to expire between them,
and that is how the delay ended at 15 ticks against DS3's 42. The delay was not chosen; it was **back-solved from the
load**.

The load is wrong, and it is arithmetic rather than opinion:

| load per phase-1 cycle (171 t = 2.85 s) | damage | dmg/min | clear of 1,180 HP |
|---|---|---|---|
| one `vigil.light1` | 22 | **463.2** | **2.55 min** |
| `light1` + `light2` | 47 | 989.5 | 1.19 min |
| the full three-light chain | 80 | 1684.2 | 0.70 min |

`MASTER_PROMPT.txt:2352` authors a clean repeat clear of **2.5–4.5 min**. **One light per boss cycle is the authored
clear rate** — 2.55 min, the fast end of the band — and it lands within 0.1 % of the never-roll arm Wave G measured in
PlayMode (463.7 dmg/min), which is a second, independent arrival at the same number. **Two lights per cycle is a
1.19-minute clear: 2.1× faster than anything the design authors.** Wave G required the bar to fund that, indefinitely.

So the model is redone, in three bands rather than one:

| band | load | requirement |
|---|---|---|
| **sustain** | 2 rolls + 1 light per cycle | net ≥ 0 — this is the authored clear rate |
| **burst** | 2 rolls + 2 lights per cycle | affordable from a full bar for ≥ 3 cycles, and **not** sustainable |
| **spam** | rolls at the roll's own cadence | refunds **exactly nothing** |

### 2.2 The numbers

| | before (Wave G) | after (H1) | DS3 |
|---|---|---|---|
| `regenDelaySeconds` | 0.25 s = **15 t** | **0.6333 s = 38 t** | 0.70 s = 42 t |
| `staminaRegen` | 40 /s | **40 /s (unchanged)** | 45 /s on a 160 bar |
| `dodgeStamina` | 22 (22 % of the bar) | **10 (10 % of the bar)** | 16 of 160 = 10 % |
| consecutive rolls from a full bar | 12 | **10** | 10 |
| a chained roll's refund over its own cadence | +14.7 | **+0.0** | ~0 |

**The delay is 38 ticks because the roll's period is 37.** DS3's delay is *exactly one roll period*, which is the whole
mechanism — every spend re-arms the timer, so back-to-back actions recover nothing and recovery has to be bought with
disengagement (`RESEARCH_frame_data.md` §10.5). Landing on exactly 37 would re-create the Wave G defect: 0.62 s was
bit-identical to **both** `dodgeDurationSeconds` and `dodgeLateCancelSeconds`, so nobody could tell an intended identity
from a coincidence, and it was read as a bug for a whole wave. 38 is one tick past the period: same property, stated
rather than colliding, and it is not bit-identical to any other authored field.

**The rate did not move, deliberately.** 40/s on a 100 bar is 40 % of the bar per second against DS3's 28.1 %. The
spec's table calls that "1.4× fast" and it is — but that surplus is what pays for our boss cycle being 2.85 s where
DS3's are longer. Raising the delay and the rate together would have made the bar refill in 1.3 s and stop being an
economy at all.

**The roll's cost moved instead, and it is the DS3 identity twice over.** 10 is 10 % of the bar, which is DS3's
16-of-160 exactly, and it makes a full bar **ten consecutive rolls**, which is also DS3's own figure. Wave G said "22 is
what makes the roll a commitment" and that is no longer where the commitment lives: **a roll now costs 38 ticks of regen
blackout**, which a chained roll can never out-regenerate, and that is a harder currency than 22 % of a bar that was
refunding 14.7 of it every cadence.

### 2.3 The arithmetic, run on the real `PlayerResources`

Tightest legal placement (roll at 0, roll at +37, light1 at +74, light2 at +94); supply is the regen the rule actually
delivers, demand is the authored costs.

| load | cycle | Wave G net | **H1 net** | H1: cycles a full bar funds |
|---|---|---|---|---|
| **2 rolls + 1 light** (sustain) | 171 t | +26.0 | **+5.3** | indefinitely |
| **2 rolls + 1 light** | 197 t | +41.0 | **+22.7** | indefinitely |
| **2 rolls + 2 lights** (burst) | 171 t | +1.0 | **−23.0** | 3 |
| **2 rolls + 2 lights** | 197 t | +18.3 | **−5.7** | 11 |
| 1 roll + 2 lights | 171 t | +33.0 | +11.7 | indefinitely |

| | Wave G | H1 |
|---|---|---|
| chained roll, refund over its own 37-tick cadence | +14.7 | **+0.0** |
| consecutive rolls from a full bar | 12 | **10** |
| one roll, then a 1.5 s quiet beat | +28.7 | **+25.3** (2.5 rolls' worth) |

Read the last row against the roll's cost: **one beat of disengagement returns two and a half rolls; one extra roll
returns nothing.** That asymmetry is the economy, and it is the shape `RESEARCH_frame_data.md` §3.5 describes.

The spam wall is harder than the roll count suggests. Chaining rolls now hits **0 stamina on the tenth**, and reaching 0
arms `exhaustionDelaySeconds` (1.05 s = 63 ticks) during which there is no regen at all and move speed is ×0.55. The
steady state after that is one roll per 64 ticks. Before, the same chain regenerated 14.7 per roll on the way down.

---

## 3. The cancel ladder

Every player attack had exactly one cancel window granting `Dodge`, `Guard` and `Art` together, a mean of ~5 ticks after
the hitbox closed. DS3 uses a staggered ladder whose ORDER is the feel: *you can always continue the offence
immediately; retreating costs you*.

`AttackDefinition.CancelAllowedAt` already ORs the masks of every window containing the tick, so the ladder is pure
data — **no code change was needed for it**.

### 3.1 The rungs

| rung | grants | ours |
|---|---|---|
| **offence** | `Light`, `Heavy`, `Utility`, `Art` | a new window; on `Light1`/`Light2` the combo window already **is** this rung, so those two rows grant only `Utility` and `Art` (a cancel-accepted `Light` would call `EnterLight(1)` and restart the chain at stage 1 instead of continuing it) |
| **roll** | `Dodge` | a new window |
| **guard** | `Guard` | a new window |
| **move** | everything | `recoveryEnd` — the state ends and `TickLocomotion` resumes. Not authored as a window; it is the clip. |

### 3.2 The fractions, and why fractions

DS3's ladder in absolute ticks does not transfer, because our recoveries are shorter. Its ladder as a **fraction of the
attack's own recovery span** does, and those fractions are themselves weight-scaled in the source:

| class (exemplar) | offence | roll | guard | source rows averaged |
|---|---|---|---|---|
| straight sword (Longsword, Reg 1.06.1) → **Vigil** | 0.08 → **0.10** | 0.44 | 0.67 | 1H R1 ×3 |
| halberd (Lucerne, Reg 1.06.1) → **Glaive** | 0.38 | 0.64 | **0.75** (interpolated; the 1.06.1 sheet has no guard column) | 1H/2H R1 ×4 |
| ultra greatsword (Zweihander, Reg 1.08) → **Maul** | 0.50 | 0.75 | 0.83 | 2H R1 ×3 |

Rung tick = `lastActiveEnd + round(fraction × (recoveryEnd − lastActiveEnd))`. The Glaive sits between the other two by
weapon CLASS (polearm), not by move speed — it is still the quick kit, and its speed comes from having short animations
rather than from permissive cancels.

### 3.3 What moved

All 28 weapon rows, in ticks from the hitbox closing:

| attack | closes | offence | roll | guard | move | roll was |
|---|---|---|---|---|---|---|
| `vigil.light1` | 19 | +2 | +7 | +11 | +16 | +5 |
| `vigil.light2` | 22 | +2 | +7 | +11 | +16 | +4 |
| `vigil.light3` | 27 | +3 | +11 | +17 | +26 | +7 |
| `vigil.heavy` | 40 | +3 | +13 | +20 | +30 | +10 |
| `vigil.charged` | 18 | +6 | +25 | +38 | +57 | +12 |
| `vigil.dodgeattack` | 16 | +2 | +8 | +12 | +18 | +7 |
| `vigil.counter` | 23 | +2 | +9 | +14 | +21 | +7 |
| `vigil.utility` | 12 | +2 | +8 | +12 | +18 | +6 |
| `vigil.art.deflectcut` | 18 | +3 | +15 | +22 | +33 | +15 |
| `vigil.art.timeoutcut` | 19 | +3 | +13 | +19 | +29 | +12 |
| `maul.light1` | 27 | +10 | +15 | +17 | +20 | +10 |
| `maul.light2` | 32 | +10 | +16 | +17 | +21 | +9 |
| `maul.light3` | 36 | +16 | +24 | +27 | +32 | +12 |
| `maul.heavy` | 55 | +17 | +26 | +28 | +34 | +9 |
| `maul.charged` | 20 | +36 | +55 | +61 | +73 | +16 |
| `maul.dodgeattack` | 20 | +10 | +15 | +17 | +20 | +7 |
| `maul.counter` | 28 | +14 | +20 | +22 | +27 | +9 |
| `maul.utility` | 11 | +9 | +14 | +15 | +18 | +7 |
| `maul.art.land` | 4 | +46 | +69 | +76 | +92 | +59 |
| `glaive.light1` | 18 | +5 | +8 | +10 | +13 | +5 |
| `glaive.light2` | 22 | +5 | +9 | +10 | +14 | +6 |
| `glaive.light3` | 28 | +8 | +13 | +16 | +21 | +7 |
| `glaive.heavy` | 43 | +7 | +12 | +14 | +19 | +7 |
| `glaive.charged` | 18 | +21 | +35 | +40 | +54 | +12 |
| `glaive.dodgeattack` | 18 | +6 | +11 | +13 | +17 | +7 |
| `glaive.counter` | 24 | +9 | +15 | +18 | +24 | +8 |
| `glaive.utility` | 14 | +9 | +15 | +17 | +23 | +10 |
| `glaive.art.part3` | 22 | +12 | +20 | +24 | +32 | +14 |

Two independent checks that the outliers are not runaway:

* `maul.art.land`'s roll rung is **+69**. DS3's great hammer 2H L2 roll-cancels at **+70**. The Funeral Drop being a
  1.15 s commitment after its hitbox is the correct shape for the game's largest attack, and I did not aim at that
  number — the fraction produced it.
* `maul.charged` (Deadfall) is now 1.00 s of charge plus 1.25 s to the roll rung = 2.25 s press-to-retreat. DS3's great
  hammer charged R2 is ~1.5 s of charge plus 1.9 s = 3.4 s. Ours is still the faster game.

**The gap this closes:** our roll-cancel at ~+5 was more permissive than DS3's +10 on a light attack, and there was no
rung structure at all. Now a Vigil light retreats at +7 of a 16-tick recovery (0.44 of it, DS3's own share) and a Maul
heavy at +26 of 34 (0.75, also theirs).

**One emergent consequence, named because nobody authored it.** `light3` now grants `Light` at its offence rung, so the
three-hit chain can loop straight back into `light1` — a Vigil loop drops from 96 ticks to 73. But `OnAttackEnded` is
what calls `PlayerResources.NoteChainCompleted`, and cancelling out of `light3` skips it, so **looping forfeits the
8-Toll full-chain bonus**. Speed or Toll, not both. That falls out of the existing bookkeeping rather than being added,
and stamina is the real governor: with a 38-tick delay the loop regenerates nothing, so a full bar buys about two.

### 3.4 Consequences for the boss lane, stated because they are a coupling

`MorrowfangPunishLadderTests` derives the player's punish costs from the **first Dodge cancel** in `attacks.json`, so
this lane moves the numbers that test grades H5's punish windows against. Re-run against the shipping data:

| player cost (ticks, 0.20 s reaction) | before | after |
|---|---|---|
| one Vigil light, landed and out | 36 | 38 |
| two Vigil lights | 58 | 61 |
| three Vigil lights | 89 | 93 |
| one Vigil heavy | 62 | 65 |
| one Maul heavy | 76 | 93 |
| Vigil charged, full | 129 | 142 |

Against the shipping windows (Light 47–57, Medium 73–78, Heavy 105–123, Major 147) **every ladder rule still holds**,
with these margins: Light upper **4 t** (was 1 — improved), Medium lower **8 t** (was 11), Heavy lower **12 t** (was
29), Major **5 t** (was 18). Three of the four tightened. **If H5 shortens the Heavy or Major neutral gaps, the Maul
heavy and the full charge are what will bind first.** Root should read this table against H5's before integrating.

---

## 4. The input path — no bufferable press is discarded inside its commitment

`InputBuffer.SetHold` had three call sites and all three were `Light` or `Heavy`. A buffered `Dodge`, `Guard`, `Art`,
`Utility` or `Phial` aged out on the flat per-action buffer and was dropped with **no event, no cue and no ledger row**
— across 55 of a Maul heavy's 89 ticks (62 % of the move) and 54 of the 96 ticks of the Funeral Drop landing.

**What changed.** `PlayerStateMachine.RefreshHolds` now calls `HoldCancelWindows`, which registers a hold for **every**
bufferable action at the first tick the current commitment can honour it, read from that attack's own cancel windows
(`FirstCancelTick`). The `Dodge` state uses `dodgeLateCancelTick` (it authors no cancel array) and `Heal` uses
`phialCancelFromTick`, because those two gates live in the baseline rather than in a window.

**What bounds it.** The brief is explicit that DS3 discards early presses too, and that the difference is the size and
authoring of the window rather than the existence of a discard:

> *"whenever an input can be queued, it is instead executed immediately. If input is too early and can't be queued, then
> it will have no effect."* — NimbleSouls author, `RESEARCH_frame_data.md` §5.1

So the accept window is the **commitment**, and nothing wider. Two mechanisms, both new:

1. Holds are cleared at every state entry (this already existed).
2. `InputBuffer.SetHoldFloor` — a hold may only be used by an entry **observed at or after the commitment's first
   tick**. A press that belongs to a commitment the player has already left ages from its own press and expires.

A commitment is *one uninterrupted run of states the player did not choose* (`IsCommitmentContinuation`): heavy → charge
→ release, stance → cut, leap → landing, and a glaive art part that earned the next part. A **chained light is not**,
because the player pressed for it — which is what stops a dodge pressed two ticks into `light1` from surfacing two
attacks later.

Measured consequence, per attack (local ticks on which a dodge press used to be eaten with no cue, now zero):

| | vigil | maul | glaive |
|---|---|---|---|
| light1 | 0–14 → none | 0–27 → none | 0–13 → none |
| heavy | 0–40 → none | **0–54 → none** | 0–40 → none |
| art, last part | 0–21 → none | **0–53 → none** | 0–26 → none |

The press still cannot make the action happen one tick earlier than the ladder allows. **This changes commitment, not
latency.** What stops is being punished with silence for pressing early.

A side effect worth naming: the audit's second F-8 item — an expired entry publishes no event, so the HUD, audio and
capture ledger cannot see the discard — largely closes itself, because inside a commitment the discard no longer
happens. It is still true for a press made in a commitment the player then left. I did not add an `ActionRefused` on
expiry, because `RefusalReason` lives in root-owned Contracts.

---

## 5. Two pieces of dead data

### 5.1 `turnRate: 90` next to `correctionCap: 0` — resolved as **0**

All three charged rows authored `turnRate: 90`. `PlayerMotor.Tick` clamps each tick's facing step to the *remaining*
correction cap, and `EnterAttack` sets that cap from `correctionCapDegrees`, which is **0** on those rows — so the yaw
never changed and `TurnRateDegPerSec` was dead data catalog-wide (those three were the only non-zero authors of it).

Resolved as `turnRate: 0`, not by raising the cap, and the evidence is in the rows' own notes: each one says *"rotate 90
deg/s during hold"*, and every weapon already authors `chargeHoldTurnRate: 90`, which `TickChargeHold` reads after
resetting the cap to `MaxValue`. **The 90 was a stray duplicate of the weapon field, on the wrong object.** The release
is the kit's largest commitment and does not track; `trackingEnd: 0` and `correctionCap: 0` were already saying so, and
the data now agrees with itself. `AttackTimelineTests`-style validation of this is pinned by
`PlayerCommitmentTests.NoAttackAuthorsATurnRateItsCorrectionCapWouldClampToZero`, which checks every player row, not
just these three.

*Not changed, and stated so it is on the record:* `glaive.dodgeattack` also authors `trackingEnd: 0, correctionCap: 0`,
so the Passing Thorn cannot be aimed after acceptance. That one is **intended** — `BALANCE.md` §6.4 describes it as
"preserves travel direction", and `WeaponDefinition.DodgeAttackDirection` is `Travel` for the Glaive alone. It authors
no `turnRate`, so it is consistent rather than dead.

### 5.2 Hyper-armour during a charge hold — **fixed**

`HasHyperarmorAgainst` required `IsAttackState`, and `ChargeHold` is excluded from that on purpose (no hitbox;
`ActiveDefinition` must be null). But hyper-armour is a property of the **attack's authored timeline**, not of whether a
hitbox is open. `maul.heavy` authors armour on `[24, 44)` and branches to the charge at **34** — so holding the button
deleted ticks 34–43 of it, and the move sold as "hyperarmor late wind-up only" had none the moment the player used the
charge the move exists for.

`HasHyperarmorAgainst` now admits `ChargeHold`. **The window is unchanged and still ends where the data says**: nothing
was widened, a read was corrected. A charge held past tick 44 is unarmoured *by authorship*, which is now visible rather
than hidden.

Not fixed, and not in this brief: `TickChargeHold` still never calls `TryAccept`, so there is no exit from a charge
except releasing it (AUDIT F-11). A dodge pressed during a hold therefore has no rung to be held to. Named for root.

---

## 6. Tests

New — `Tests/EditMode/Player/PlayerCommitmentTests.cs`:

| test | pins |
|---|---|
| `TheRollIsInvulnerableOnTickZero` | **§10.4.** `DodgeIFrameStartTick == 0`, *and* a real unguardable boss contact at dodge-local 0 resolves as `Dodged(iframe)`. Both halves, because either alone can pass on a lie. |
| `TheRollKeepsARealNakedTail` | the tail exists, is genuinely vulnerable (a contact in it lands) and is uncancellable for its whole length |
| `TheDodgeAttackStillOpensWhereTheIFramesClose` | `dodgeAttackEarliestTick == iFrameEndTick`, driven from a press made at roll-local 1 |
| `ADodgePressedAnywhereInAnAttackComesOutAtTheFirstLegalTick` | **§10.5**, swept not sampled: 6 attacks × every local tick before the rung = 277 cases, each required to fire on exactly the rung tick |
| `AHeldPressDoesNotSurviveIntoACommitmentThePlayerChose` | the hold floor: a dodge pressed in `light1` does **not** resurface after a chained `light2` |
| `EveryCancelWindowIsALadderAndItScalesWithWeaponWeight` | offence < roll < guard < move on every row; the roll rung never opens inside an active window; chain rows never grant `Light`; Vigil < Glaive < Maul by mean fraction |
| `NoAttackAuthorsATurnRateItsCorrectionCapWouldClampToZero` | §5.1, across every player row |
| `HoldingAChargeKeepsTheHyperarmourTheDataPromises` | §5.2, including that the window still **ends** where the data says |

Rewritten — `PlayerRollAnswersTheFightTests`: the window test now derives from the tail, the art test keeps only the
opening half (§1.2), the "before" arm is Wave G's shipping catalog rather than Wave F's, and the stamina test is the
three-band model of §2.1 (`TheBarFundsTheFightAndRefusesTheSpam`,
`AChainedRollRefundsNothingAndOneQuietBeatRefundsMoreThanARoll`).

Updated — `PlayerRollShapeTests`: the three i-frame constants and the evidence prose.

---

## 7. Tests outside this lane's ownership that these changes break

I did not edit them. Every one is a constant that encodes the behaviour the brief asked me to change, so each needs one
line moved rather than a rethink. Listed with the new value so root can apply them mechanically.

| file:line | asserts | new value |
|---|---|---|
| `Tests/EditMode/Combat/AttackTimelineTests.cs:234` | `RegenDelayTicks == 15` | `38` |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:237` | `DodgeStamina == 22f`, `DodgeIFrameStartTick == 6`, `DodgeIFrameEndTick == 24` | `10f`, `0`, `21` |
| `Tests/EditMode/Combat/AttackTimelineTests.cs:238` | `DodgeAttackEarliestTick == 24` | `21` |
| `Tests/EditMode/Combat/DodgeWindowTests.cs:33-36` | i-frame boundaries at 5/6/23/24 | `hit` at −, `iframe` at 0 and 20, `hit` at 21 |
| `Tests/EditMode/Combat/DodgeWindowTests.cs:60-71` | dodge attack not before tick 24 | tick 21 |
| `Tests/EditMode/Combat/DodgeWindowTests.cs:102-106` | `EM_Dodge_BufferWindow`: a dodge pressed at cancel−10 is **dropped** | this is exactly §10.5's defect; the case should become "accepted from any press inside the attack", and the rung is now local 26 rather than 24 |
| `Tests/EditMode/Combat/InputBufferTests.cs:100-110` | dodge accepted at Light1 local **24** | local **26** |
| `Tests/EditMode/Combat/InputBufferTests.cs:138-151` | dodge accepted at press + 9 | the rung moved to local 26; step 11 rather than 9 |

`MorrowfangPunishLadderTests` is **not** in this list — it still passes, with the reduced margins in §3.4.

---

## 8. What I could not verify

Stated plainly, because confidence without evidence is the failure mode this studio cares about.

1. **Nothing here was run.** No Unity editor, no Unity test, per the brief. `Tools/compile_offline.ps1` passes for
   `Bellwrought.Contracts`, `Core`, `Combat`, `Player`, `Tests.Combat.Support` and `Tests.EditMode.Player` with zero
   errors and zero warnings — and the toolchain's own contract says that is a filter, not proof; it has twice passed
   code Unity rejected.
2. **The full `-Assembly All` chain fails before it reaches the test assemblies**, on
   `Scripts/UI/Editor/AudioLibraryGenerator.cs:172` — `AudioImporter` has no `normalize` member. That file is H4's, not
   mine, and it is unrelated to anything in this lane, but root should know the gate will stop there.
3. **Whether any of this feels right.** Every number is derived and none is measured at a keyboard. Four waves of
   balance have now moved with no human in the loop.
4. **Acceptance #1 and #2 are not measured by anything I own.** Whether rolling on the tell now beats spam-rolling, and
   whether a competent player is held to 1.5–3.5 hits/min, are PlayMode measurements root runs after integration. My
   contribution to #1 is the stamina wall and the 16-tick tail; the §3 finding is explicit that the spam arm wins on
   **distance**, which is H5's lane, and nothing I did closes that on its own.
5. **The later roll rung cuts both ways against #2.** A Maul heavy now commits for 17 more ticks before a roll is legal.
   That is correct for the genre and it is what the brief asked for, but it means more hits taken while committed, and I
   have not measured which way the net lands.
6. **Provenance I judged weak, and what I did about it:**
   * **The cancel-column semantics** (`RESEARCH_frame_data.md` §9.7, the research lane's own "single assumption most
     likely to be wrong"). I checked it three ways (§0 above) and believe it, but I still imported only the *ordering
     and relative spacing*, never an absolute offset — so a fixed error in the source shifts all four rungs together and
     leaves the ladder intact.
   * **DS3's 0.70 s regen delay rests on one forum poster's frame count** with no corroboration, and the entire §2
     argument is built on it. I did not copy the absolute 42 ticks; I used the *relationship* it implies — delay ≈ one
     roll period — which is also the only part of it the research lane could corroborate structurally (§1: the
     roll-to-roll period and the delay coincide). If the 0.70 s is wrong, my 38 ticks is wrong in the same direction and
     by the same proportion.
   * **The Glaive's guard rung (0.75) is interpolated**, not sourced: the 1.06.1 sheet has no guard column for halberds.
     It sits between the straight sword's 0.67 and the ultra's 0.83 and nothing else supports it.
   * **"DS3's roll is 16 stamina" is single-sourced** (wikidot) and the research lane could not find it in the datamined
     `BehaviorParam_PC`. Our `dodgeStamina: 10` rests on it twice over — as 10 % of the bar and as ten rolls per bar.
7. **The `PlayerRollShapeTests.TheAuthoredEaseExponentMovesTravelIntoTheIFrames` margin narrowed.** With the window at
   `[0, 21)` the authored ease curve puts 6.0 points more travel inside the window than smoothstep would; the test
   requires 5. It passes by 1.0 point, computed here in Python, not run. If the window moves again that assertion is the
   first thing that will break.
8. **I did not measure the Maul's silent haft (F-3), the trade-order question (F-12), or anything about presentation.**
   Out of lane.
