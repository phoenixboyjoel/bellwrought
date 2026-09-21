# Wave F — heft

Opened 2026-09-21 from Joel's play of the Wave E build:

> "the game needs to feel more like Dark Souls 3 than it does right now. its missing the heft, the weight,
> the rolls, the dodging, but the art, MWAH gorgeous... but its SO pre pre alpha, we just need to bring it up MORE"

Two read-only audits ran before a line was written. Both corrected assumptions I had made out loud, which is
recorded here because the wrong ones were mine.

**The standing rule governs this whole wave:** weak animation is never hidden behind particles, hit-stop, shake or
darkness. The audits confirm the effects layer is currently *restrained and honest* — 7.6 px of shake on a light hit,
2.4 ticks of freeze, max-blended budgets, nothing compensating for anything. **It is not the problem and adding to it
would not fix this.** Every fix below is motion, animation or data.

---

## 1. What is actually wrong, ranked by how much a player feels it

### F-1 (P0) Morrowfang has no animation, no rig, and no body

`Prefabs/Bosses/Morrowfang/Morrowfang.prefab` contains **47 primitive `MeshFilter`s, 0 `Animator` components and
0 `SkinnedMeshRenderer`s.** The rigged `sk_morrowfang.fbx` (29.8 MB) is referenced by **no prefab, no scene, no asset**.
Its 45 authored clips — 20 attacks with real contact windows, 4 hit reactions, a 240-tick intro, a 156-tick death, a
324-tick phase transition — **are not in the build.** `BossHealth.ApplyReaction` is an explicitly empty method
("bosses never flinch from ordinary hits"), and `TargetAnimationDriver`, the thing that would play a reaction, is
attached to nothing anywhere in the project.

The boss moves entirely by code displacement on untextured primitives. **Everything the player hits is inert.** This is
the single largest contributor to "pre pre alpha" and it dwarfs every other item in this document.

D-022 already ruled the integration seams (material families incl. `amber` and `chain`, `Hit_*` socket names, and
`bw_rig.py` describing non-humanoid rigs), so the decisions are made; the work is to do it.

### F-2 (P0) The impact phase of all 33 attack clips is linearly interpolated

Traced through `Tools/blender/player/unfinished_anim.py`. Easing is used correctly almost everywhere — idle and guard
loops are SINE ease-in-out, hurt/heal/death are directed BEZIER, the mantle is BEZIER/AUTO. But the key styles through
a swing are:

| Segment | Interpolation |
|---|---|
| frame 0 → anticipation | BEZIER EASE_IN → AUTO |
| anticipation hold | **LINEAR** |
| hold → contact start | **LINEAR** |
| contact start → held contact | **LINEAR** |
| held → mid-sweep → contact end | **LINEAR** |
| contact end → follow-through | BEZIER EASE_OUT |
| follow-through → settle | BEZIER EASE_IN_OUT |

**Constant angular velocity through the entire strike**: no acceleration out of the wind-up, no deceleration into the
impact. The easing exists everywhere except the four to six frames the player is actually watching. This is the
mechanical cause of weightless swings and it is independent of any effects layer.

Related: a wind-up is **one pose**. `maul.heavy` reaches its anticipation over 38 ticks as a single BEZIER segment
between two poses — no weight-shift key, no counter-rotation, no settle into the load.

### F-3 (P0) The three weapons are swung by the same body

`ATTACK_CHOREO` maps attacks to 14 pose archetypes, and **the archetypes are shared across weapons**. `arch_overhead`
serves `vigil.light3`, `vigil.heavy`, `vigil.charged`, `maul.light3`, `maul.heavy` **and** `maul.charged` — identical
hand positions, aims, chest/pelvis/head angles. The only per-weapon difference for a shared archetype:

| | lunge | root dip |
|---|---|---|
| `vigil.heavy` / `maul.heavy` | 0.42 / 0.48 m | −0.06 / −0.10 m |
| `vigil.charged` / `maul.charged` | 0.55 / 0.60 m | −0.08 / −0.12 m |

**A 30 kg hammer and a sword are swung with the same keyframes, 6 cm further forward and 4 cm lower.** Timing
differentiation is genuinely good (a Maul heavy is 44 ticks of wind-up against the Glaive's 31, and hit-stop is
correctly ordered 0.07/0.11/0.13 vs 0.04/0.08/0.10) — the *poses* are not differentiated at all.

Motion-side differentiation is inside the noise floor: move speed 1.00 / 0.96 / 1.03 (±3.5%), dodge distance
1.00 / 0.94 / 1.05 (±5%). Nobody feels four percent. And there is **no move-speed multiplier during attacks at all**.

### F-4 (P0) The roll is a movement tech, not a commitment

| | value |
|---|---|
| Roll distance / cadence | 3.35 m per **29 ticks** |
| Sustained roll speed | **6.93 m/s** |
| Walk speed | **4.65 m/s** |
| I-frames | ticks 10–23 = **48% uptime** |
| "Recovery" | ticks 29–37, cancellable by `CancelMask.All` — **including into another roll** |

**Rolling outruns running by 49%, indefinitely, while invulnerable half the time.** DS3's roll has a recovery you
cannot act through; this one does not. Stamina is the only cap, and it is weak: `regenDelayTicks` (37) exceeds the roll
cadence (29), so chain-rolling never regenerates — you simply get five rolls (16.75 m in 2.4 s) and then a refusal.

### F-5 (P1) The boss has never knocked the player back, and cannot

All 20 Morrowfang attacks ship `knockback {metres: 0.0, seconds: 0.0}`, `hitStop: 0.0`, `impulse: 0.0` — including the
32-damage `shoulder_rush`. `PlayerMotor.BeginKnockback` has exactly one caller and it never fires from boss data, so
the `else` branch (`SetRooted`) always runs: you take a shoulder charge and stand perfectly still.

The systems are wired and the player's own attacks use them properly (hit-stop 0.04–0.14 capped, impulse 0.14–0.34,
max-blended). **The boss simply never pays it back.**

### F-6 (P1) Authored reaction content that cannot play

- **`hurt_knockdown`** — 96 ticks, 7 keys, a real go-down-and-get-up with `riseTick: 54`, the best-authored reaction in
  the project. Unreachable: `CombatResolver.ReactionFor` never returns `Knockdown` for any interrupt class.
- **`hurt_back` / `hurt_left` / `hurt_right`** — authored, imported, referenced by zero C#. `PlayerAnimation` hard-codes
  `HurtLight → hurt_front`, so **you get hit from behind and flinch forward.**
- **`turn_l` / `turn_r`** — 18-tick turn-in-place clips, present as Animator states with `m_Transitions: []`. Nothing
  plays them and there is no `PlayerState.Turn`. A 180° reversal is a 0.2 s pivot on the spot with no animation.
- **`*_equip` ×3** — authored, unreferenced.

That is 8 clips, 9.2% of the player inventory, that cannot play.

### F-7 (P2) Dead authoring hooks

`dodgeEaseExponent` is serialized, exposed and read by nothing (`MotionSpec.Progress` hardcodes smoothstep).
`AttackDefinition.entryBlend` is a real field with **0 occurrences in `attacks.json`** — one hard-coded 0.045 s blend
serves all 33 attacks. `rootMotionPolicy` is read by no C# at all. Every authored move zeroes `_velocity`, so momentum
is never carried through an action.

---

## 2. What is already right and must not be "fixed"

Recorded so no lane wastes effort or breaks something good:

- **Acceleration and momentum exist** — 34 m/s² up, 46 m/s² down, a real linear-approach integrator. My own stated
  suspicion that this was a direct velocity assignment was **wrong**.
- **Authored travel is smoothstepped**, not a constant step. Also contrary to what I assumed.
- **Attack commitment is properly DS3 and enforced by a validator** — every attack's cancel window opens strictly after
  its last active frame (V-13). A Maul heavy commits you for 64 ticks before a dodge is legal.
- **Clip lengths match their mechanical windows 33 of 33.** Nothing is shorter or longer than the window it plays under.
- **Entry-pose matching per archetype** is careful and measured, with documented fixes of 150°/170°/97° hand snaps.
- **The mantle is a real spring-damper** with lag, overshoot and settle — genuine simulated secondary motion.
- **The effects layer is restrained and is not masking anything.**

---

## 3. Lanes and file ownership

| Lane | Scope | Owns |
|---|---|---|
| **F1** Give the boss a body | F-1 | `Scripts/Bosses/Morrowfang/**`, `Scripts/Bosses/BossHealth.cs`, `Scripts/UI/Animation/TargetAnimationDriver.cs`, `Tools/blender/morrowfang/**` |
| **F2** The swing carries weight | F-2, F-3 | `Tools/blender/**` (pose archetypes, key styles, per-weapon choreography) |
| **F3** Impact and reaction | F-5, F-6 | `Data/Bosses/Morrowfang/morrowfang-attacks.json`, `Scripts/Combat/CombatResolver.cs`, `Scripts/Player/PlayerAnimation.cs`, `Scripts/Contracts/Ids.cs` |
| **F4** The roll is a commitment | F-4, F-7 | `Scripts/Player/**` except `PlayerAnimation.cs`, `Data/Weapons/attacks.json` |

## 4. Verification

- Both suites green; new coverage for anything claimed fixed.
- **Rendered evidence is the deliverable.** Heft is a visual claim and cannot be asserted from a diff. Every lane
  produces frames — a swing at its contact frame, the boss reacting, a roll's recovery, the three weapons side by side.
- A capture that still terminates, and flags that move for stated reasons.
- **The effects layer must be provable as a layer**: show the motion reading correctly with hit-stop and impulse
  switched off. If it only works with them on, the animation is not fixed.

## 5. Not claimed by this wave

Whether it feels like Dark Souls 3. That is Joel at the keyboard, and it is the only test that counts.
