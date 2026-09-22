# RESEARCH: The design grammar of a Dark Souls 3 boss fight

Lane H-R3 · research only · 2026-09-22

**Brief:** the owner's complaint is *"every DS3 battle feels like a dance, with clear opening, and clear
points to not attack... I dont feel a push and pull with [our boss] right now, i hit him a bit, and then
suddenly im dying."* This document states the mechanical grammar that produces that feeling, in rules an
implementer can apply, with evidence attached to each one.

## Evidence tags used throughout

| Tag | Meaning |
|---|---|
| `[DATA]` | Read out of game files: decompiled AI Lua, param definitions, or engine reference scripts. Highest confidence. Code quoted verbatim. |
| `[MEAS]` | Measured by a named analyst with a stated method. Second-hand but reproducible in principle. |
| `[DEV]` | Stated by someone who built the thing (FromSoft staff, or a contractor on the animations). |
| `[RSCH]` | Published human-factors research. |
| `[COMM]` | Community / critic observation. Directionally useful. Explicitly **not** to be treated as a number. |

**Scope warning, stated up front.** The decompiled boss AI I read directly is **Sekiro** (`Isshin Ashina
543000_battle`, `Gyoubu Oniwa 508000_battle`) plus the **DS1-era reference implementations** of the shared
`GOAL_COMMON_*` goals. The one genuinely **DS3** AI artefact I read is a DS3 modding script written against
the live DS3 AI API that *fights Iudex Gundyr*, and therefore enumerates his attack table, cooldowns,
distance conditions and which attacks are punishable. DS3 (2016), Sekiro (2019) and Elden Ring share the
same Lua/HKS AI goal framework and the same goal vocabulary, which is why the cross-reading is legitimate —
but it is a cross-reading, and it is listed again under *What I could not establish*.

---

# 1. The grammar, as rules

Each rule is falsifiable and carries its evidence. Rules marked **[LOAD-BEARING]** are the ones that
directly address "I hit him a bit and then suddenly I'm dying."

## Selection

**R1. A boss does not run sequences. Every action is a fresh weighted-random draw from a table that is
rebuilt from scratch at each decision point.** `[DATA]`

The shared engine routine is literally a roulette wheel:

```lua
local fateAct = ai:GetRandam_Int(1, totalPerAct)
local totalPer = 0
for local4 = 1 - local3, DEF_MAX_ACT, local3 do
    totalPer = totalPer + perActArr[local4]
    if fateAct <= totalPer then
        GetWellSpace_Odds = funcActArr[local4]()
        ai:DbgSetLastActIdx(local4)
        local4 = DEF_MAX_ACT
    end
end
```

(`Common_Battle_Activate`, SoulsAI `aiCommon_Funcs/common_battle_func.lua`.)

*Implication:* if your boss plays fixed combos out of a state machine, you are in a different genre. The
readability does not come from the sequence being fixed; it comes from R2 and R4.

**R2. The weights are a function of (distance band x angle sector x self-HP x self-stamina x per-attack
cooldown timers x player-state flags), recomputed every decision.** `[DATA]`

Gyoubu's table is gated on four distance bands (`>=10`, `>=7`, `>=4`, else) nested inside four 90 degree
angle sectors (`AI_DIR_TYPE_F / R / L / B`). Isshin's is gated on five bands (`>=9`, `>=8`, `>=5`, `>3`,
else).

```lua
elseif ai:IsInsideTarget(TARGET_ENE_0, AI_DIR_TYPE_R, 90) or ai:IsInsideTarget(TARGET_ENE_0, AI_DIR_TYPE_F, 90) then
    if distanceEnemy >= 10 then
        probabilities[3] = 5
    elseif distanceEnemy >= 7 then
        probabilities[30] = 1
        probabilities[33] = 5
        probabilities[10] = 50
        probabilities[11] = 50
        probabilities[42] = 50
    elseif distanceEnemy >= 4 then
        ...
```

*Implication:* the "dance" the owner is describing is a **distance x angle lookup table** that the player
learns. If your boss's move choice is not a function of where the player is standing, the player has no
positional lever and therefore no dance.

**R3. Every attack carries its own cooldown in whole seconds, and the cooldown sets the attack's weight to
zero rather than merely reducing it.** `[DATA]`

`SetCoolTime(ai, goal, animId, seconds, probability, 1)`. Observed values:

- Gyoubu: `3, 5, 5, 5, 5, 5, 8, 8, 10, 15, 15, 20, 20, 20, 45, 45, 60, 60` seconds, plus one randomised
  cooldown `ai:GetRandam_Int(8, 20)`.
- Isshin: `8, 8, 10, 10, 15 (x12), 20, 20, 30, 30, 30, 45, 120, 120` seconds.
- Iudex Gundyr (DS3): `10 s` on the running smash (`3000`), `8 s` on jump-and-plunge (`3002`), fist
  (`3003`), left-to-right swing (`3004`), two-handed swing (`3007`) and grab (`3010`).

**R4. Only *string openers* carry cooldowns. Mid-string links have cooldown 0, because they are never
independently selectable.** `[DATA]`

In the DS3 Gundyr table, every attack annotated "mid combo", "combo", "finisher" or "part of 3004 combo"
has `iCooldownTime = 0`; every attack with a standalone distance condition has 8-10 s. This is the cleanest
implementable statement of "which attack is a one-hit check and which is a three-hit commitment": the
one-hit checks are the ones with cooldowns, and the engine guarantees they cannot repeat immediately.

## Strings

**R5. A string is authored as `opener -> N x repeat -> final`, and the middle links are conditional, not
guaranteed.** **[LOAD-BEARING]** `[DATA]`

```lua
goal:AddSubGoal(GOAL_COMMON_ComboAttackTunableSpin, 10, 3000, TARGET_ENE_0, successDist,   turnTime, turnFaceAngle, 0, 0)
goal:AddSubGoal(GOAL_COMMON_ComboRepeat,            10, 3001, TARGET_ENE_0, successDist_2, turnTime, turnFaceAngle, 0, 0)
goal:AddSubGoal(GOAL_COMMON_ComboFinal,             10, 3002, TARGET_ENE_0, 9999,          0, 0)
```

Each link takes a **success distance**. Observed values in real boss scripts: `3`, `3.5`, `4.4`, `5`, `8`,
`9`, `999`, `9999`. `9999` means unconditional; `3` or `4.4` means *this link only fires if the player is
still within 3 m / 4.4 m*.

**R6. The string also gates on angle, and the *final* link is the one that does not.** **[LOAD-BEARING]**
`[DATA]`

From the reference implementations of the shared goals:

| Goal | `successAngle` | `isComboAttack` |
|---|---|---|
| `ComboRepeat` | **90** | true |
| `ComboFinal` | **180** | false |
| `Attack` (standalone) | 180 | false |
| `ComboAttack` (opener) | 90 | true |

A middle link requires the player inside +/-90 degrees of the boss's facing; the **finisher** accepts
+/-180. *This is the mechanism by which a string "signals that it is ending":* the finisher is the swing
that comes out no matter where you are, and everything before it is conditional. Players learn the
finisher's silhouette because it is the only link they always see.

**R7. Because middle links gate on distance and angle, strings self-terminate when the player leaves.
Strings are not commitments the boss keeps; they are offers the boss withdraws.** **[LOAD-BEARING]**
`[DATA]`

Corollary of R5/R6. If your implementation plays a 4-hit combo to completion regardless of where the player
went, you have removed the player's only mid-string agency, and the fight becomes "survive the animation."

**R8. Observed string lengths in real scripts: 2-5 links, with 2 and 3 dominating.** `[DATA]` + `[COMM]`

Isshin: mostly `opener + 1 repeat + final` (3) and `opener + final` (2); one 3-repeat chain. Gyoubu: a
`3015 -> 3016 x4 -> 3017` chain (6) exists but is a special enraged act; his ordinary acts are 2-4.
Community measurement for DS3 specifically: earlier Souls games ran *"at most two to three hits per combo
string"*, DS3 chains *"three, four and possibly five (six and seven if we're talking about some bosses)"*
`[COMM]` (Bycer). Slave Knight Gael is repeatedly described as 3-6 with telegraphed finishers `[COMM]`.

## The punish window

**R9. The window after an attack is a named animation phase, and its length is authored as a function of
how committed the attack was.** **[LOAD-BEARING]** `[DEV]` + `[MEAS]`

Eric Jacobus, stunt/mocap performer on the Demon's Souls remake, stating the production rule directly:

> "Each move has five stages: opening pose, anticipation ('antic'), attack, recovery, and end pose."
> "Anticipations should match the attacks so that they can be anticipated by other players."
> **"Recoveries are short for light attacks, long for heavy ones."**

Jerry Zhang's DS3 frame analysis, using the same five-phase model, names the last phase the **Window of
Opportunity** and says: *"It is WoO phase, generally the longest among the 5 phases... The length of this
phase is determined by the strength of the attack and the overall difficulty balance of the enemy. The
shorter the time, the higher the difficulty."* `[MEAS]`

*This is the rule the owner is missing.* Recovery is not a constant; it is the **reward** the attack pays
out, and it must scale with the attack's commitment or the player cannot learn "big swing = my turn."

**R10. DS3's published minimum durations per phase.** `[MEAS]` (Zhang, measured against DS3 footage; treat
as an analyst's floor, not a FromSoft spec)

- **Attack Signal + Attack >= 340 ms guaranteed.** *"if the player is facing a new move, this duration will
  be required to be longer."*
- **End Pose used as a bait >= 240 ms**, *"and the longer the time, the more significant the effect of Bait
  is."*
- **End Pose followed by Return (i.e. a real opening) >= 170 ms** *"for the player to confirm the end of
  this attack."*
- **Hitbox active for 2-4 frames only**, with the hitbox volume *"several times the size of the weapon
  model."*
- **Input response 60-100 ms** measured in DS3; 50-100 ms is the band that reads as "tight."

**R11. In DS3, most openings are worth exactly one hit; two and three are special cases the fight earns.**
**[LOAD-BEARING]** `[DATA]` + `[COMM]`

The DS3 anti-Gundyr AI script encodes exactly this: the punish routines are `PunishR1_Act05` = **one R1**,
`PunishCommon_Act07` = **one R1**, and only `PunishStagger_Act06` and `PunishPhaseSwitch_Act08` = **three
L1s**. Corroborating community observation: Nameless King — *"Most of the time it's only safe to do one
attack"*; Champion Gundyr phase 2 double-slash into slam — *"One hit between attacks maximum"*; Dancer —
*"do like 2 hits at a time and back off."*

So the famous "one R1 and roll away" pattern **is real**, it is the default, and its origin is R9: light and
mid-weight attacks pay a one-hit recovery.

**R12. Some attacks are authored to be *unpunishable*, and that is a feature.** `[DATA]`

From the DS3 Gundyr table, verbatim comments:

- `3003` fist attack — `bCanCounter = false`, *"should never counter as shoulder follow up is too quick."*
- `3012` quick thrust — *"don't try to punish 3012, 3013 will come too quick."*

The punishable set for Iudex Gundyr is exactly `{3002 jump-plunge, 3006 heavy thrust finisher, 3007 heavy
thrust combo start, 3008 heavy smash, 3010 grab, 3011 running swing, 3027 shoulder finisher}` — 7 of 19
catalogued attacks. **Roughly a third of the moveset creates an opening.** The other two-thirds are the
"clear points to not attack."

**R13. The largest guaranteed punish window in the fight is the phase transition.** `[DATA]` + `[COMM]`

The Gundyr script routes the phase-2 switch event to `PunishPhaseSwitch_Act08`, a **3-hit** routine — the
same size it reserves for a stagger — while everything else gets 1.

## The tell

**R14. DS3 fires a discrete "dodge now" event out of the attack animation itself.** **[LOAD-BEARING]**
`[DATA]`

From the DS3 script, verbatim comment and code:

```lua
-- dodge timing is in 50xx range, whereas attack ids are in 30xx range
local eventNo = ai:GetEventRequest(1);
if ( ai:GetStringIndexedNumber("dontDodge") == 0 and self.attackTable[ eventNo - 2000 ] ~= nil ) then
    goal:ClearSubGoal();
    self:Dodge_Act01( ai, goal, self.attackTable[ eventNo - 2000 ][1] );
```

Attack `3006` emits event `5006`. The offset is a flat `+2000`. **The tell is authored as a timed event
inside the animation, per attack, not derived from the animation.** For us that means: the tell is a piece
of data on the attack, it can be tuned independently of the art, and it can be instrumented.

**R15. The tell is a held pose with a changed silhouette, not merely a slow animation.** `[DEV]`

Jacobus again: the movement is *"pose-heavy... focus instead on final poses"*, and the constraint is
two-sided — *"If performed too quickly, the movements would lack clear arcs and silhouettes. Performed too
slowly, they might lose their weight and inertia."* The lineage he names is Kabuki *mie*: the held frame is
the communication.

**R16. The human budget the tell has to clear is recognition-then-choice, not simple reaction.**
**[LOAD-BEARING]** `[RSCH]`

- Simple visual reaction time (one stimulus, one response): **~190 ms** typical for young adults; ~160 ms
  for auditory.
- Model Human Processor decomposition (Card, Moran & Newell): Perceptual ~100 ms [50-200], Cognitive ~70 ms
  [30-100], Motor ~70 ms [25-170] -> **~240 ms** for one perceive-decide-act cycle.
- **Choice reaction time is the one that applies**, because the player must first identify *which* attack.
  Central processing time (choice RT minus simple RT) accounts for **~55% of choice RT latency and >85% of
  its variance**. Hick's law: RT rises with log2(alternatives); a 4-alternative task runs roughly **150 ms
  slower** than a 2-alternative one, and with 8 alternatives the gap over 2 was **~500 ms in session 1,
  falling to ~300 ms by session 5** — i.e. *the tell requirement shrinks as the player learns the boss,
  which is exactly the learning curve the genre sells.*
- **Practical floor:** a first-encounter tell needs roughly **400-600 ms** of readable wind-up (recognition
  + choice + motor + input latency), converging toward the ~340 ms DS3 floor once the player knows the
  move. That reconciles R10 with the research: 340 ms is the *learned* floor, not the first-sight floor.
  Zhang says exactly this — the duration *"will be required to be longer"* for a new move.

## Spacing, and the refusal to camp

**R17. Repositioning is a first-class entry in the same weighted table as attacks, with its own duration.**
**[LOAD-BEARING]** `[DATA]`

Isshin's non-attack acts, verbatim:

```lua
Goal.Act25 = function (ai, goal, paramTbl)            -- back off
    local goalLife  = ai:GetRandam_Float(2, 4)
    local stopDist  = ai:GetRandam_Float(5, 7)
    goal:AddSubGoal(GOAL_COMMON_LeaveTarget, goalLife, TARGET_ENE_0, stopDist, TARGET_ENE_0, true, guardStateId)
    GetWellSpace_Odds = 0

Goal.Act26 = function (ai, goal, paramTbl)            -- literally do nothing
    goal:AddSubGoal(GOAL_COMMON_Wait, 0.5, TARGET_SELF, 0, 0, 0)
    GetWellSpace_Odds = 0

Goal.Act32 = function (ai, goal, paramTbl)            -- long circling strafe
    local goalLife = 10
    goal:AddSubGoal(GOAL_COMMON_SidewayMove, goalLife, TARGET_ENE_0, right, 90, false, true, guardStateId)
```

Durations observed: `Wait 0.5 s`; `LeaveTarget 2-4 s` retreating to `5-7 m`; `SidewayMove 1 s / 3 s / 4 s /
10 s` at a `GetRandam_Int(30, 45)` degree or `90` degree threshold; `ApproachTarget 2-4 s`.

**R18. After *every* action there is a second, independent roll that may add a spacing beat.**
**[LOAD-BEARING]** `[DATA]`

```lua
local fateGWS = ai:GetRandam_Int(1, 100)
if fateGWS <= GetWellSpace_Odds then
    funcAfterAdjustSpace()
end
```

Every act returns its own `GetWellSpace_Odds` (0-100). In Gyoubu, **all 40-odd attack acts return 100** —
after any attack, the spacing beat always plays — while the repositioning acts themselves return 0, so the
boss does not reposition twice in a row. Isshin mixes 0 and 100.

*This is the single most transferable finding in this document.* "Does the boss rest?" is not an emergent
property; it is a **per-attack authored probability of an immediate rest beat**, and in at least one real
boss it is set to certainty.

**R19. The rest beat itself is a weighted menu, and one of its options is "wait a bit."** `[DATA]`

`GetWellSpace_Act(ai, goal, Odds_Guard, Odds_NoAct, Odds_BackAndSide, Odds_Back, Odds_BitWait, Odds_Backstep)`
— six weighted options: **Guard / NoAct / BackAndSide / Back / BitWait / Backstep**. `BitWait` is a
first-class engine concept.

**R20. Movement acts are gated on arena space; the boss will not strafe into a wall, it will pick a
different act.** `[DATA]`

```lua
if SpaceCheck(ai, goal,  45, 2) == false and SpaceCheck(ai, goal, -45, 2) == false then probabilities[22] = 0 end
if SpaceCheck(ai, goal,  90, 1) == false and SpaceCheck(ai, goal, -90, 1) == false then probabilities[23] = 0 end
if SpaceCheck(ai, goal, 180, 2) == false then probabilities[24] = 0 end
if SpaceCheck(ai, goal, 180, 1) == false then probabilities[25] = 0 end
```

Signature is `SpaceCheck(ai, goal, angleDegrees, distanceMetres)`. Note the distances: **1 m and 2 m**. The
boss is only ever asking "is there a metre or two of floor that way", which is why large empty arenas work
(R28).

**R21. Getting behind the boss buys you a beat, not a hit. The weights collapse to repositioning in the rear
sector.** **[LOAD-BEARING]** `[DATA]`

Isshin, verbatim:

```lua
elseif ai:IsInsideTarget(TARGET_ENE_0, AI_DIR_TYPE_B, 90) then
    if distanceEnemy <= 3.2 - ai:GetMapHitRadius(TARGET_SELF) then
        probabilities[11] = 100   -- dedicated close-range back attack
        probabilities[22] = 50    -- turn
        probabilities[21] = 50    -- reposition
    else
        probabilities[21] = 100
        probabilities[22] = 100   -- pure reposition, no attack at all
    end
```

And in the **right-hand** sector, ordinary attacks drop to weight `1` (effectively never) while reposition
sits at 50-100. So flanking is rewarded — with a free repositioning beat you can close on — but there is a
dedicated punish for standing *inside* 3.2 m behind him. That is the answer to "how do they stop the player
just circling": they don't stop it, they make it pay a different currency.

**R22. Every attack carries a per-attack tracking budget, and setting it to zero is how you make an attack
dodgeable by direction.** **[LOAD-BEARING]** `[DATA]`

`GOAL_COMMON_CommonAttack(..., successAngle, turnTime, turnFaceAngle, ...)`. Engine defaults, from the
reference implementations: **`turnTime = 1.5 s`, `turnFaceAngle = 20 degrees`**. `AttackTunableSpin` exists
purely to override them per attack, and real bosses do:

```lua
Goal.Act01 = function (ai, goal, paramTbl)
    local animationId   = 3000
    local turnTime      = 0
    local turnFaceAngle = 0
    goal:AddSubGoal(GOAL_COMMON_AttackTunableSpin, 10, animationId, TARGET_ENE_0, 9999, turnTime, turnFaceAngle, 0, 0)
```

`turnTime = 0, turnFaceAngle = 0` = **no tracking**: the swing commits to the direction it started in. That
one pair of numbers is the difference between "I dodged and it followed me" and "I dodged and it whiffed."

**R23. Approach and retreat have separate acts with separate lifetimes, which is why a Souls boss never
camps.** `[DATA]`

Isshin Act27, verbatim behaviour: if `dist >= 8` -> approach to 8 m; if `dist <= 5` -> *leave* to 5 m; then
strafe. The boss has an explicit preferred band and actively pushes itself back into it from both sides.
There is no generic "chase" state anywhere in these scripts — `ApproachTarget` is a timed gap-closing beat
with a stop distance that ends on its own.

**R24. DS3's own melee threat radii, from its AI tuning variables.** `[DATA]` (DS3-specific)

`Dist_Rolling = 4.4`, `Dist_SideStep = 4`, `Dist_BackStep = 3.8` metres — the distances at which a DS3 AI
considers a melee threat live. Boss-level distance-band thresholds observed across scripts: **1.2, 1.5, 2,
3, 3.2, 4, 4.4, 5, 7, 8, 9, 10 m**. Perception defaults from `NPC_THINK_PARAM_ST`: `eye_dist 20`,
`BattleStartDist 20`, `backhomeDist 50`, `eye_angX 25`, `eye_angY 30`.

## Aggression, phases, difficulty, geometry

**R25. The boss has an explicit, flagged "passive" state.** `[DATA]`

The DS3 anti-Gundyr script listens for special effect `5032` with the comment *"is gundyr being passive"*
and, when it sees it, closes and takes a free hit — then arms a 3-second timer so it does not spam the read.
Boss self-flags in the `5025-5039` band are observed in both DS3 and Sekiro scripts. The rest beat is
**observable state**, not an accident of animation.

**R26. Phase transitions add attacks and lengthen strings; they do not replace the moveset.** `[COMM]` +
`[DATA]`

Champion Gundyr phase 2: *"combos extend to three attacks versus two in Phase 1"*, plus new links. Pontiff
Sulyvahn: phase 2 (<60% HP) adds a clone, a flying slam and a soul spear on top of the phase-1 slam and
spin; phase 3 (<35% HP) adds no new *attacks* — it **appends follow-ups to the two phase-1 openers**,
converting the slam and the spin from punishable into 3-part strings. That is escalation by *removing an
opening the player had already learned*, which is why it reads as pressure rather than a new fight.

Design statement of the same rule `[COMM]`: *"phase 1 should introduce the theme and the basic set of
attacks, and phase 2 should be an elaboration of that foundation"*; if phase 2 forces the player to
"fundamentally relearn what was taught in phase 1, then it's likely not a good second phase."

**R27. Damage calibration: a well-built player survives 2-3 boss hits, not 6 and not 1.** `[COMM]`

DS3 player HP is hard data `[DATA]`: Vigor 10 = 403 HP, 20 = 764, **27 = 1000**, 30 = 1056, 40 = 1213,
50 = 1300 (and only +100 HP across 51-99). The community calibration that sits on top of it: *"Getting 27
Vigor makes you survive about 2-3 hits from most bosses on NG"*, and an unlevelled ~550 HP player *"die[s]
in one or two hits"* from late bosses.

Back-solving: **a late-game DS3 boss hit is on the order of 330-500 damage against a 1000-1300 HP pool,
i.e. ~30-45% of max HP per hit.** Boss HP for reference `[COMM/wiki]`: Iudex Gundyr 1037, Vordt 1328, Abyss
Watchers 1548, Pontiff 5106, Dancer 5111, Champion Gundyr 4956, Nameless King 4577 + 7100, Soul of Cinder
6557 + 4209, Gael 14985.

**R28. The arena has to be bigger than the boss's largest distance band, and that is essentially all it has
to be.** `[DATA]`-derived

The AI reasons in bands out to 9-10 m and does `SpaceCheck` at 1-2 m. A big open arena with a single boss
works because (a) every distance band is reachable so the whole weight table stays live, (b) `LeaveTarget`
to 5-7 m always succeeds so rest beats never get eaten by geometry, and (c) the player's own retreat is
never blocked, so a mistake costs a hit rather than a death. Narrow the arena and you silently delete the
far bands and the rest beats.

**R29. The boss reacts to player *animation flags*, not to player *inputs*, and only to a small authored
set.** `[DATA]` + `[COMM]`

Both boss scripts register observers on **player** special-effect IDs
(`ai:AddObserveSpecialEffectAttribute(TARGET_ENE_0, 110010)`, `110060`, `110015`, `110450`, `110620`,
`109900`...) and, when one is set, **force** a response:

```lua
if ai:HasSpecialEffectId(TARGET_ENE_0, 110060) or ai:HasSpecialEffectId(TARGET_ENE_0, 110010) then
    if ai:IsInsideTarget(TARGET_ENE_0, AI_DIR_TYPE_F, 90) then
        probabilities[21] = 1
        probabilities[28] = 100      -- gap-closing punish
    else
        probabilities[21] = 100      -- reposition instead
    end
```

Note that even the "punish the heal" branch is **still conditioned on angle** — it only punishes if you are
in front. Community framing of the same mechanism: it is *animation* reading, not input reading —
*"animations associated with certain actions can trigger an enemy's code"*, and *"enemies... can identify
and react to an animation during its first few frames."* `[COMM]`

*The fairness line:* a forced response that fires off a **player animation with its own visible
commitment** (drinking, casting, a long swing) is readable and legitimate. A response that fires off the
button press is not, and DS3 does not appear to do it.

## Delayed attacks

**R30. A delayed attack is mechanically a long End-Pose bait, and its fairness is defined by R10's 240 ms
floor plus a held silhouette.** `[MEAS]` + `[DEV]`

Zhang: *"If this stage is used as a Bait to seduce the player to act, the duration must be at least 240ms,
and the longer the time, the more significant the effect of Bait is."* Jacobus: the pose is what
communicates. A delay is fair when the boss is **visibly holding a recognisable pose** across the delay; it
is unfair when the pose is ambiguous with a different attack, or when the delay varies per instance of the
same animation.

**R31. The thing a delayed attack actually exploits is the gap between i-frames and roll length, and that
gap is measurable.** **[LOAD-BEARING]** `[DATA]`

DS3 roll: **12 invincibility frames, 0.4 s** (15 frames / 0.433 s with Carthus Bloodring). Zhang measures
the medium roll's invincible window at **433 ms**, active from frame 1. The roll *animation* is longer than
its invincible window; the tail is vulnerable. A "roll catch" is an attack whose active frames land in that
tail. Community description of the technique in PvP: *"waiting a half second after an initial attack, then
doing 2 R1s, followed by a completely delayed R2."*

*Implementable consequence:* your delay budget is not arbitrary. If your dodge grants `I` seconds of
i-frames inside an `A`-second animation, a delay of roughly `I` to `A` past the expected timing is a roll
catch; a delay beyond `A` is just a slow attack the player can re-dodge. **Pick your delays relative to your
own `I` and `A`, and publish that table.**

**R32. Where DS3 is held up as good and Elden Ring as bad, the stated difference is *proportion*, not
existence.** `[COMM]`

The recurring community comparison: Gael has *"relatively short combos (between 3 and 6 attacks) with only
one important delayed attack and very little AoE, plus very telegraphed finishers with big gaps to hit
back"*, whereas the complaint against later bosses is delayed attacks becoming "the majority of an enemy's
moveset." Treat as a **budget**: roughly one delayed attack per boss, not one per string. This is a critic's
characterisation, not a measurement, and it is the least rigorous claim in this section.

---

# 2. Topic sections

## 2.1 Attack-string structure

The engine gives you four link types and they mean different things:

| Goal | `successAngle` | `isComboAttack` | Role |
|---|---|---|---|
| `Attack` / `AttackTunableSpin` | 180 | false | standalone; the one-hit check |
| `ComboAttack` / `ComboAttackTunableSpin` / `ComboTunable_SuccessAngle180` | 90 (or 180 variant) | true | string opener |
| `ComboRepeat` | 90 | true | conditional middle link |
| `ComboFinal` | 180 | false | unconditional closer |

Plus a per-link **success distance** (`3`, `3.5`, `4.4`, `5`, `8`, `9`, `999`, `9999`) and a per-link
**cancel time / goal life** (almost always `10`, occasionally `0.5` or `0.1` for links meant to be dropped).

Read that table as the grammar: **the opener is selected, the middles are earned by the boss (you stayed
close and in front), the finisher is guaranteed.** The player's read is therefore not "count to three", it
is "am I still inside the cone and the radius?" — a *positional* question, which is what makes it a dance
rather than a memory test.

How the player is taught which is which: by R3/R4. One-hit checks have long independent cooldowns, so they
appear alone, spaced out, in a variety of contexts; commitments appear as the front of a chain, and the
chain always ends with the same silhouette (R6). You learn the opener's pose predicts a chain because it is
never *not* followed by one.

**Selection, datamined:** confirmed weighted roulette (R1) with per-decision weight rebuild (R2) — not a
fixed sequence, and not a behaviour tree with fixed transitions. Tooling to reproduce this analysis:
`NpcThinkParam.battleGoalId` -> the compiled Lua battle goal -> `katalash/DSLuaDecompiler`. DS3 AI files sit
under `script/ai/out/bin`; the general enemy AI file is `c9997.hks` and per-enemy files follow the character
ID.

## 2.2 Punish windows

The designed claim (R9) is that recovery is proportional to commitment, and it is stated by a person who
performed the animations, not inferred. The DS3-side implementation detail is that **punishability is a
per-attack boolean in practice** — a third of Iudex Gundyr's moveset creates an opening and two-thirds do
not (R12) — and that the standard payout is **one hit** (R11), with **three** reserved for stagger and phase
transition (R13).

The "one R1 and roll away" pattern is real and it is a consequence, not a bug: if most openings pay one hit
and your weapon's swing-plus-recover exceeds the window, greed is punished, so the optimal loop is
hit-once-and-reset. Where DS3 gets criticised is exactly where this collapses — Bycer's complaint about
Champion Gundyr is that some phase-2 chains make it *"all but impossible to get more than a single strike
in"*, i.e. the payout never rises above 1 and the dance flattens into a metronome.

## 2.3 Delayed attacks

Covered by R30-R32. The construction is: long End-Pose held in a distinct silhouette, >= 240 ms of hold,
tracking budget usually reduced (`turnTime` / `turnFaceAngle` low) so the delayed swing commits to a
direction. Fairness line: **same animation => same delay, every time.** The Dancer of the Boreal Valley is
the community's canonical "fair but hard" case — her wind-ups are described as following *"a 3/4 tempo"*
against other bosses' *"4/4"*, which is a memorable way to say: her delays are **consistent but in a
different meter**, so they are learnable. `[COMM]`

## 2.4 Spacing and the approach

Covered by R17-R24. The three mechanisms that matter:

1. A preferred band the boss actively returns to from both sides (R23).
2. A post-action spacing roll that can be set to certainty (R18) — this is what produces visible push-pull.
3. An angle-sector weight collapse behind the boss (R21) that converts flanking into tempo rather than free
   damage, plus one dedicated short-range rear punish so the rear is not a safe camp.

## 2.5 Aggression curves and rest beats

Yes, the boss deliberately does nothing, and it is authored three different ways:

- **`GOAL_COMMON_Wait, 0.5`** as a top-level act competing with attacks in the same roulette (R17).
- **`BitWait` / `NoAct`** inside the post-attack spacing menu (R19).
- **A flagged passive state** the AI broadcasts as a special effect (R25).

Observed durations: **0.5 s** for a pure wait; **2-4 s** for a back-off; **1-10 s** for a strafe. Attack
cooldowns of **3-120 s** shape the longer arc, so the *character* of the aggression changes over a fight
without the aggression *level* being a single scalar.

## 2.6 Reading the tell

Covered by R14-R16. Three separable things:

- **The signal** — an authored timed event in the animation (DS3 fires attack-ID + 2000).
- **The pose** — a silhouette change held long enough to be recognised, per the Kabuki *mie* lineage.
- **The budget** — ~400-600 ms on first sight (recognition + choice + motor + input latency), compressing
  toward DS3's ~340 ms floor with familiarity.

## 2.7 Phase transitions

Covered by R13 and R26. The three things DS3 preserves across a transition: the boss's distance bands, its
finisher silhouettes, and the punishability of its *openers*. The things it changes: string length, and
which openers now have follow-ups. Pontiff's phase 3 is the sharpest example — it adds no new opener, it
just takes away the two openings you had learned.

## 2.8 Difficulty shape

Covered by R27. The shape that reads as "learning, not cheating":

- ~30-45% of max HP per boss hit -> **2-3 mistakes survivable**, and one hit is never fatal.
- Boss HP such that the fight lasts long enough to cycle the full weight table several times.
- The player's healing action is itself a punishable animation (R29), so recovery from a mistake is a
  *second* decision rather than a free reset.

The owner's symptom — "I hit him a bit, and then suddenly I'm dying" — is diagnostically a **damage
clustering** problem, not a damage-per-hit problem: see section 5, measurement 3.

## 2.9 Single-boss-vs-player geometry

Covered by R20 and R28. The AI's own spatial queries are small (1-2 m `SpaceCheck`) but its decision bands
are large (to ~10 m). Large arenas are therefore not generosity; they are the precondition for the weight
table and the rest beats to function at all.

---

# 3. Measured punish windows

**Honest header:** I could not find a public dataset of DS3 boss recovery durations in seconds. What exists
is (a) the engine-level phase minimums, (b) the DS3 AI's own per-attack punishable/not flags and cooldowns,
and (c) community hit-counts. The table reports what each source actually supports. Empty duration cells are
empty because nobody has published the number, not because I judged it unimportant.

| Boss | Attack (DS3 anim ID where known) | Punishable? | Window duration | Hits granted | Evidence |
|---|---|---|---|---|---|
| engine, general | any attack, Return/WoO phase | — | *"generally the longest among the 5 phases"*; scales with attack strength | — | `[MEAS]` Zhang |
| engine, general | End Pose -> Return confirmation | — | **>= 170 ms** | — | `[MEAS]` Zhang |
| engine, general | End Pose used as bait | — | **>= 240 ms** | — | `[MEAS]` Zhang |
| engine, general | Attack Signal + Attack | — | **>= 340 ms** | — | `[MEAS]` Zhang |
| Iudex Gundyr | `3006` heavy thrust, combo finisher | **Yes** | *"best counter time"* of the moveset | 1 R1 | `[DATA]` DS3 AI script |
| Iudex Gundyr | `3002` jump and plunge (dist >= 8; 8 s cd) | **Yes** | — | 1 R1 in script; *"attack twice, and roll out"* in community guides — **sources conflict** | `[DATA]` + `[COMM]` |
| Iudex Gundyr | `3008` heavy smash with boulders (finisher) | **Yes** | — | 1 R1 | `[DATA]` |
| Iudex Gundyr | `3010` grab (8 s cd) | **Yes** | — | 1 R1 | `[DATA]` |
| Iudex Gundyr | `3011` running swing right-to-left | **Yes** | — | 1 R1 | `[DATA]` |
| Iudex Gundyr | `3007` two-handed swing, combo start (8 s cd) | **Yes** | — | 1 R1 | `[DATA]` |
| Iudex Gundyr | `3027` shoulder finisher | **Yes** | — | 1 R1 | `[DATA]` |
| Iudex Gundyr | `3003` fist (dist < 1.5) | **No** | *"shoulder follow up is too quick"* | 0 | `[DATA]` |
| Iudex Gundyr | `3012` quick thrust, string start | **No** | *"3013 will come too quick"* | 0 | `[DATA]` |
| Iudex Gundyr | `3000` running smash (dist >= 8; 10 s cd) | not in punish set | — | 0 | `[DATA]` |
| Iudex Gundyr | stagger (poise break) | **Yes** | — | **3 L1** | `[DATA]` |
| Iudex Gundyr | phase-2 transition | **Yes** | — | **3 L1** | `[DATA]` |
| Iudex Gundyr | flagged passive state (SFX `5032`) | **Yes** | re-armed on a 3 s timer | 1 R1 | `[DATA]` |
| Nameless King | most attacks | Yes | — | *"only safe to do one attack"* | `[COMM]` |
| Nameless King | leap + swordspear charge wind-up | Yes | *"the most regular opening for attack you get"* | >= 1 | `[COMM]` |
| Nameless King | drake fire breath, right-to-left sweep | Yes | duration of the breath | **2-3** (run left, to the head) | `[COMM]` |
| Champion Gundyr | P2 double slash into slam | Yes | — | **1 max** | `[COMM]` wiki |
| Champion Gundyr | P2 charge x3 into slash | Yes (parry) | — | parry the final slash | `[COMM]` wiki |
| Champion Gundyr | P2 punch -> lifting slice -> shoulder smash | **No** | *"difficult to punish safely"* | 0 | `[COMM]` wiki |
| Dancer | jump & spin combo, between landing AoE and circular slash | Yes | — | **1** | `[COMM]` |
| Dancer | general | Yes | — | **2, then back off** | `[COMM]` |
| Pontiff Sulyvahn | P1 slam / P1 spin | Yes | — | — | `[COMM]` wiki moveset |
| Pontiff Sulyvahn | same slam / spin at **< 35% HP** | **No** — each gains a 3-part follow-up | — | 0 | `[COMM]` wiki moveset |
| Vordt | *"Pauses, before charging once"* | Yes — an authored pause inside the moveset | — | — | `[COMM]` wiki moveset |
| Slave Knight Gael | 5-attack combo ending in jump-slam (tell: stands upright and roars) | Yes | — | *"a couple hits"* | `[COMM]` |

**Attack cooldowns actually datamined** — these *are* durations, and they are the most reliable numbers in
this document:

| Boss | Cooldown values observed (seconds) |
|---|---|
| Iudex Gundyr (DS3) | 8, 8, 8, 8, 8, 10 on string openers; **0 on all mid-string links** |
| Gyoubu Oniwa (Sekiro) | 3, 5 x5, 8, 8, 10, 15, 15, 20, 20, 20, 45, 45, 60, 60, and one `rand(8,20)` |
| Isshin Ashina (Sekiro) | 8, 8, 10, 10, 15 x12, 20, 20, 30 x3, 45, 120, 120 |

**Rest-beat durations actually datamined:**

| Beat | Duration | Target distance |
|---|---|---|
| `GOAL_COMMON_Wait` | **0.5 s** | — |
| `GOAL_COMMON_LeaveTarget` | **2-4 s** (`rand_float(2,4)`) | retreat to **5-7 m** (`rand_float(5,7)`) |
| `GOAL_COMMON_SidewayMove` | **1 s / 3 s / 4 s / 10 s** | angle threshold `rand_int(30,45)` or 90 degrees |
| `GOAL_COMMON_ApproachTarget` | **2-4 s** | stop at 3 m / 8 m / 8.1 m |
| `GOAL_COMMON_SpinStep` (backstep) | **3 s** | — |

---

# 4. What I could not establish

1. **No DS3 boss recovery durations in seconds exist publicly.** I searched speedrun.com resources, the DS3
   mechanics cheat sheet, the modding wiki, PvP frame-data communities and the Elden Ring frame-data
   projects. The ER frame-data work that exists (e.g. the 1.17.1 parry guide) is **player-side only** and
   says so explicitly. If we want these numbers we would have to measure them ourselves from 60 fps capture
   or by reading TAE in DSAnimStudio. **Do not cite a DS3 boss recovery figure to anyone until we have
   measured it.**
2. **I did not read a DS3 *boss's own* decompiled AI script.** I read Sekiro boss scripts, DS1-era reference
   implementations of the shared goals, and a DS3 script written against the live DS3 API that fights Iudex
   Gundyr. Rules R1-R3, R5-R8, R17-R23 are therefore **cross-engine inference within the same framework**,
   corroborated by DS3-side artefacts where marked. The DS3 files are obtainable
   (`script/ai/out/bin` + DSLuaDecompiler) and I would want them before treating any specific weight or
   duration as DS3-canonical.
3. **DS3 boss *damage* values are not datamined anywhere I could find.** `AtkParam_Npc` is not published in
   usable form. The 30-45%-of-HP figure in R27 is **back-solved from community survivability claims**, not
   read from the game. Player HP per Vigor *is* hard data.
4. **Player weapon frame data for DS3 is not public in aggregate.** So I cannot convert "a 1.4 s window"
   into "two straight-sword R1s" for DS3 with a citation. The one hard player-side timing I have is the
   roll: 12 i-frames / 0.4 s.
5. **Arena dimensions are not published.** No datamined metre measurements for any DS3 boss arena. R28 is
   inferred from the AI's own distance constants, which is suggestive but is not a measurement of any room.
6. **Two sources disagree on roll i-frames** — the mechanics cheat sheet says 0.4 s base and 0.433 s with
   Carthus Bloodring; Zhang measures 433 ms for a plain medium roll. Unresolved; use 0.40 s as the
   conservative figure.
7. **Sources conflict on Iudex Gundyr's plunge punish** (1 hit in the AI script vs 2 in community guides).
   Probably a weapon-speed difference; unresolved.
8. **I could not find a FromSoftware statement about punish windows, telegraphing, or pacing.** Miyazaki's
   published boss-design remarks are about *contradiction* and emotional register — *"Contradicting
   elements -- that's something I want to bring to boss character design"* — not mechanics. The only
   production-side mechanical statement I found is Jacobus's, and he was a contractor on the Demon's Souls
   *remake*, not on DS3. R9's developer weight rests on that: one person, one game, adjacent title.
9. **No soulslike postmortem specifically on boss pacing.** Lies of P interviews discuss phases and
   character, not punish windows. GDC's boss-design talks (Keren 2018; Stout's eight-beat structure) are
   narrative/structural and contain no timing numbers. GMTK's Souls material is world design (Boss Keys),
   not boss combat measurement.
10. **`SpinTime` semantics are partially documented as untested.** The modding wiki annotates the spin
    parameter as *"(Untested, may not actually work)"* while the reference implementation clearly maps it to
    `turnTime`. R22 relies on the reference implementation, which I trust more, but flagging it.
11. **I did not verify that DS3 uses the same `GetWellSpace_Odds` post-action roll.** The routine is in the
    shared `common_battle_func.lua` and both Sekiro bosses use it; the DS3 Gundyr-fighting script returns
    values from the same-shaped API (`return 100` / `return 0` from act functions), which is consistent but
    not proof.
12. **The `5032` = "boss is passive" reading is a modder's comment, not a decoded param.** It is consistent
    with the `5025-5039` self-flag band appearing in both DS3 and Sekiro scripts, but I did not confirm the
    ID's meaning independently.

---

# 5. How I would test whether a fight dances

Given only a log of `(boss_action_id, t_start, t_end)` and `(player_damage_event, t, amount)` — plus,
ideally, player action start/end, which costs nothing to add and makes measurement 3 far sharper.

Define `T_swing` = the player's full commit cost for one attack: input -> hit -> back to neutral, for the
reference weapon. Measure it once, empirically. Define `gap_i = t_start(a_{i+1}) - t_end(a_i)`.

## Measurement 1 — Is there an opening at all? (gap *distribution*, not gap mean)

Plot the histogram of `gap_i` over a full fight and compute:

- `P(gap >= T_swing)` — the fraction of inter-action gaps that fit one player attack.
- `P(gap >= 2 * T_swing)` — the fraction that fit two.
- Bimodality of the gap distribution (Hartigan's dip test, or the bimodality coefficient).

**A dancing fight is bimodal**: a tight cluster of short gaps (inside strings, ~0.1-0.4 s, where you must
not attack) and a separate cluster of real openings comfortably above `T_swing`. **A mushy fight is
unimodal and sits just under `T_swing`** — constant tempting near-misses, none of them usable. That is
precisely the feel of "there's never a turn."

**Thresholds I would ship against:** `P(gap >= T_swing) >= 0.20` and `P(gap >= 2 * T_swing) >= 0.05`. The
DS3 evidence says most openings are worth one hit and a few are worth three, so you want a long right tail,
not a fat middle. **Fail condition: `P(gap >= T_swing) < 0.15`.**

## Measurement 2 — Is the opening *earned*? (commitment-window correlation)

For each boss action `a_i`, compute `commitment_i = t_end(a_i) - t_start(a_i)` (better: the span from first
active hitbox frame to end, but duration alone works) and pair it with the following `gap_i`. Compute
Spearman's rho across all pairs.

**A dancing fight has rho >= 0.5**: the bigger the swing, the longer your turn. That is R9, and it is the
single thing that makes a fight *teachable* — it lets the player derive the punish from the animation rather
than memorising a lookup table. **A mushy fight has rho ~ 0**: recovery is a constant, so nothing the boss
does tells you whether to step in, and the only viable policy is "never attack, or attack and pray."

Report the scatter as well as rho. What you want to see is a visible staircase, with finishers and heavy
commitments parked in the top-right and a floor of unpunishable quick attacks at bottom-left.
**Fail condition: rho < 0.25, or fewer than 3 distinct window tiers visible.**

## Measurement 3 — Why did the player die? (damage clustering and its context)

Take the player damage event timestamps and compute:

- **Inter-damage interval distribution.** Specifically `P(dt < 1.0 s)` — the fraction of hits arriving within
  a second of the previous hit — and the maximum run length of damage events inside a 2-second window.
- **Damage-in-context split.** Classify each damage event by what the player was doing: mid-attack (greed),
  mid-dodge-tail (mistimed), or neutral/standing (unread). Requires player action logging.

**A dancing fight produces isolated damage** — `P(dt < 1.0 s) <= 0.20`, max run length 2 — and the majority
of damage lands **mid-attack**, i.e. the player is being taxed for greed, which is legible and teaches
restraint. **"I hit him a bit and then suddenly I'm dying" is exactly the signature of the opposite**: a
heavy tail of 3+ damage events inside 2 seconds, most of them landing while the player is in neutral or in a
dodge tail. That is not a damage-number problem; it is a strings-don't-terminate problem (R5-R7), a
no-rest-beat problem (R18), or a tracking problem (R22). Each has a different fix, and the context split
tells you which:

| Symptom in the split | Most likely cause | Rule to apply |
|---|---|---|
| Damage mostly in **dodge tail** | tracking too high, or delays tuned past the i-frame window | R22, R31 |
| Damage mostly in **neutral** | tell too short or not a held pose; no rest beats | R10, R15, R18 |
| Damage in **runs of 3+** | strings don't gate on distance/angle; finisher not distinguishable | R5, R6, R7 |
| Damage mostly **mid-attack**, isolated | *this is the good case* — the player is learning restraint | — |

---

# Sources

**Datamined / code:**

- SoulsAI — cleaned DS1 AI scripts, shared `GOAL_COMMON_*` reference implementations, `common_battle_func.lua`, `goal_list.lua` — https://github.com/Grimrukh/SoulsAI
- Sekiro decompiled boss scripts (Gyoubu Oniwa `508000_battle`, Isshin Ashina `543000_battle`) — https://github.com/Aluerie/Sekiro-Decompiled-Boss-Scripts
- DS3 AI script fighting Iudex Gundyr, written against the live DS3 AI API (`zz_AIvsDS3_Gundyr_battle.lua`) — https://github.com/TuriansNotBad/NPCs_vs_DS3
- Paramdex `NPC_THINK_PARAM_ST` field definitions — https://github.com/soulsmods/Paramdex
- Lua AI Common Function Repository, Souls Modding Wiki — https://soulsmodding.com/doku.php?id=common-refmat%3Alua_ai_common_function_repository
- DSLuaDecompiler — https://github.com/katalash/DSLuaDecompiler
- Muffin's DS3 modding compendium (AI file locations, `battleGoalId`) — http://soulsmodding.wikidot.com/modding-movesets-the-muffin-knowledge-compenium-ds3
- DS3 mechanics cheat sheet (i-frames, stamina, poise) — https://github.com/gastevens/dark-souls-3-mechanics-cheat-sheet

**Measured analysis:**

- Jerry Zhang, *Anatomy of an Enemy Attack in Dark Souls 3* — https://www.iamjerryzhang.com/2022/07/03/anatomy-of-an-enemy-attack-in-dark-souls-3/ (also on Game Developer: https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3)
- GDKeys, *Keys to Combat Design: Anatomy of an Attack* — https://gdkeys.com/keys-to-combat-design-1-anatomy-of-an-attack/

**Developer-stated:**

- Eric Jacobus, *What Demon's Souls can teach stunt performers about human movement*, PlayStation Blog — https://blog.playstation.com/2021/03/26/what-demons-souls-can-teach-stunt-performers-about-human-movement/
- Miyazaki on boss design (contradiction) — https://www.gamedeveloper.com/design/-i-dark-souls-i-director-miyazaki-offers-his-philosophy-on-boss-design

**Research:**

- Model Human Processor (Card, Moran & Newell, 1986), via Zhang above
- *Factors influencing the latency of simple reaction time* — https://pmc.ncbi.nlm.nih.gov/articles/PMC4374455/
- Proctor & Schneider, *Hick's law for choice reaction time: A review* — https://doi.org/10.1080/17470218.2017.1322622
- PsyToolkit, simple vs choice reaction time — https://www.psytoolkit.org/lessons/simple_choice_rts.html

**Community / critic (explicitly not measurements):**

- Josh Bycer, *The Successes and Failures of Dark Souls 3's Design* — https://game-wisdom.com/critical/successes-dark-souls-3-design
- Fextralife DS3 wiki — boss movesets, Vigor/HP table — https://darksouls3.wiki.fextralife.com/Vigor
- darksouls3.wikidot.com boss moveset pages (Pontiff phase 3 follow-ups, Vordt's pause)
- *How Elden Ring Gets Away With 'Input Reading'* — https://gamerant.com/elden-ring-input-reading-animations-boss-battles/
- *Boss Design: 2nd Phase* — https://ljeasson.wordpress.com/2023/05/26/boss-design-2nd-phase/
- Mike Stout, *Boss Battle Design and Structure* — https://www.gamedeveloper.com/design/boss-battle-design-and-structure
