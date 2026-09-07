# C3 — Morrowfang, Hound of the First Toll: model, rig, clip set, export

Agent C3 (Golden Boss artist). Blender 5.2.0 LTS headless only; no git, no Unity (WAVE_B_RULES §2).
The mandatory return format is at the bottom.

| | |
|---|---|
| source | `Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.blend` |
| generators | `Tools/blender/bosses/morrowfang/**` |
| exports | `Assets/Bellwrought/Art/Generated/Bosses/morrowfang/` |
| clip contract | `Assets/Bellwrought/Art/Generated/Bosses/morrowfang/clips.json` |
| previews | `Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\` and `…\previews\morrowfang\` |

---

## 1. The model

An enormous ceremonial hound of blackened hide, exposed iron braces and a cracked brass bell-collar
(§16.2), at warhorse scale. Measured on the built mesh:

| | metres | note |
|---|---|---|
| withers (top of the ribcage over the shoulder) | 1.62 | a warhorse is ~1.65 |
| crest (top of the bell-metal back armour) | 1.78 | standing height |
| croup | 1.43 | **0.19 below the withers** — §16.2's "long forequarters, low rear body" |
| belly | 0.96 | 0.89 m of leg reads below it |
| chest-shoulder centre (`LockOn`) | **1.44** | C2 asks for 1.45 (`BossDefinition.chestHeight`) |
| snout, forward of the pivot | **2.03** | C2 asks for 2.0 |
| nose to tail tip | 3.92 | |
| widest lateral extent incl. the chain | 1.02 | inside C2's 1.1 m motor body radius |

The player (The Unfinished) is 1.85 m tall, so the hound's back sits at the player's chest and its
jaw closes at the player's shoulders.

Every §16.2 silhouette requirement, and where it is: long forequarters (deep chest sections at
half-width 0.38 against a 0.23 loin); low rear body (above); **oversized jaw** — the mandible is
0.06 m wider than the muzzle on each side with a 0.48 m masseter flare at the hinge, so the head
reads "bite" before it reads "head"; **one broken ear** — the left is a 0.46 m forward-facing blade,
the right a torn stub ending in a bone shard; heavy collar hanging beneath the throat (a 0.80 m bell
whose rim clears the neck by 0.19 m on each side, so it is visible from above); loose chain trailing
from the collar to the floor and out to 1.02 m on the hound's left; the clapper hanging inside the
cracked metal; amber only inside the collar; paws 0.32 × 0.36 m with splayed bone claws.

3 324 verts / 5 872 tris / 107 parts / 5 materials / one 1024² painted atlas with 12 cells.

### Palette, measured not asserted

`render_read.py` renders each beat from the gameplay camera over a floor of linear luminance 0.12 and
reads back the **rendered** linear luminance per surface group through an ID pass. Authored albedo is
in brackets:

| surface | rendered Y | authored Y | role (D-016) |
|---|---|---|---|
| dark iron | 0.039 | 0.013 | dark mass |
| chain | 0.066 | 0.017 | dark mass |
| blackened hide | 0.101 | 0.008 | dark mass (band 0.01–0.09; 0.011 over, lit) |
| *(the preview floor)* | 0.289 | 0.120 | reference |
| old brass | 0.324 | 0.268 | the mid the dark masses are read against |
| grave bone | 0.737 | 0.613 | pale accent |
| **sickly amber in the collar** | **0.828** | 0.784 | hostile cue core, D-016 wants **≥ 0.75** |

Two findings the probe produced that eyeballing did not:

1. At `metallic 1.0` the brass rendered at **0.187** — *darker than the floor* and only 0.09 above
   the hide, because a full metal has no diffuse term and this world has nothing for it to reflect.
   Metallic dropped to 0.30 (iron 0.25). The art direction is painted values (§11.4, D-016), not
   physical metal, and the albedo has to survive.
2. Even then the amber only reached **0.532**, well under the ≥ 0.75 cue core. The amber is *light*,
   not paint, so it became the only emissive surface on the animal (`m_morrowfang_glass`, emission
   1.8, inside the collar only, exactly as §16.2 and §16.6 require) and now measures 0.828.

### Designing for a 52° downward camera

The gameplay camera is yaw 45 / pitch 52 / FOV 28, so most of what a player ever sees of this animal
is its **back**. Three decisions follow, and they are the difference between the third and the eighth
pass:

- the read is carried on the dorsal surface — a narrow brass spine stripe, a wider croup plate, a
  withers hump that gives the back a direction, brass scapula plates that lift clear of that line
  when a shoulder rises, and a brass crown and nasal plate over the skull. From above the hound is a
  bright brass line on a black mass, not a black blob;
- the collar's fracture faces **up and forward** (a 90° sector centred on the hound's front-left) and
  the bell's top is open and wider than the amber core, so the cue is visible down the collar's
  throat from above instead of being hidden under it;
- the chain leaves on the same side and lies on the floor 0.57 m clear of the body silhouette, giving
  a ground-level line that reads at any camera distance — and is the readable half of the Chain
  Pounce and Dragging Circle telegraphs.

---

## 2. The rig

`bw_rig_type = "quadruped"`, 69 bones (61 deform, 21 sockets, 8 non-exported IK helpers), one root.

The skeleton is laid out on **real canine proportions** — body length 1.13 × withers, head 0.47 ×
withers (a natural hound is 0.28; this one is deliberately oversized), neck 0.29 × withers, and the
fore-vertical / hind-Z leg geometry — using the conventional quadruped mapping of the §25.4 limb
names (Clavicle = scapula, UpperArm = humerus, LowerArm = radius, Hand = fore pastern, Toe_F = fore
paw; Thigh = femur, Shin = tibia, Foot = hind metatarsus, Toe = hind paw), plus the parts §16.2
requires that a humanoid has not: `Jaw`, `Ear_L`/`Ear_R`, `Tail_01..03`, `Collar`, `Clapper`,
`Chain_01..06`.

Getting the proportions wrong is what made the first two passes read as a crocodile and the third as
a stegosaurus. It is recorded in the module docstring so the next boss does not repeat it.

### Sockets — what the combat framework gets

Deform bones with no weights (a non-deform socket is silently dropped by the exporters). The hit
sockets are the quadruped equivalent of the weapon rigs' `wpn_root/base/mid/tip` chain: **each
consecutive pair spans one capsule**.

| chain | sockets | art radius | used by |
|---|---|---|---|
| `jaw` | `Hit_Jaw_A` → `Hit_Jaw_B` | 0.28 | every bite |
| `paw_l` / `paw_r` | `Hit_Paw_{L,R}_A` → `_B` | 0.21 | rakes, pounce landings |
| `shoulder` | `Hit_Shoulder_A` → `Hit_Shoulder_B` | 0.46 | Shoulder Rush, pounce landings |
| `collar` | `Hit_Collar_A` → `Hit_Collar_B` | 0.24 | Collar Toll, Broken Toll |
| `chain` | `Hit_Chain_A` → `_B` → `_C` | 0.10 | Dragging Circle, Chain Reversal |

Presentation sockets: `LockOn` (chest-shoulder centre — §16.3 "chest/shoulder center rather than
head"), `VFX_Chest`, `VFX_Head`, `VFX_Hand_L/R` (fore paws), `VFX_Foot_L/R` (hind paws), and
`VFX_Collar` for the amber cue and the Phase Two brass-shard emitter.

Every socket's parent and rest head/tail is published in `clips.json` under `rig.sockets`, together
with the chains and their radii, so C2 can bind without opening Blender.

---

## 3. The clip set — 45 clips

**The attack timing and the clip names are read from C2's data, not re-derived.** C2 decomposes each
branch into one `AttackDefinition` per **step**, each with its own clip, so a two-ring Collar Toll is
`collar_toll_ring_one` + `collar_toll_ring_two` and not one clip with a gap. My first pass authored
thirteen whole-attack clips against my own transcription of `ATTACK_CATALOG.md`; that would have
shipped an asset the framework cannot address and failed V-7's `expectedClipLength` on every
multi-step branch. `morrowfang_clips.load_attacks()` now reads
`Assets/Bellwrought/Data/Bosses/Morrowfang/morrowfang-attacks.json` and **refuses to build without
it** — SHARED_CONTRACTS §13 already says which way that authority runs.

23 body clips + 20 attack steps + 2 outcome recoveries. Attack lengths, tells and active windows are
byte-for-byte C2's rows; the body clips are mine, with `break_enter` 0.60 s and `break_recover` 0.90 s
taken from C2's stagger and get-up.

### The default state is unmistakable

The player art shipped a defect where the animator booted into the death clip. Here the intended
default is stated in four places that all have to agree: the saved `.blend` opens on
`morrowfang_idle_loop`; the build **fails** if that clip was not authored; `clips.json` carries
`defaultClip: "morrowfang_idle_loop"` with `defaultClipNote: "the encounter's resting state; every
state machine boots here, never into death"`; and `morrowfang_death` carries `terminal: true,
isDefault: false` in its own metadata.

### Honest recoveries (§15.6)

The step that ends a branch carries the whole recovery, and its pose reaches neutral **on the last
frame and never before it**. Every attack clip publishes `punishWindow: [recoveryStartTick, ticks]`
and `recoveryAnimationTruth` (the recovery length in ticks) in its metadata, so the claim is checkable
rather than asserted. A step that hands off carries almost no tail — `rake_bite_delay_rake` is 49
ticks and closes contact at 48 — which is the point: the pause the player is being taught to punish
belongs to the *next* step's opening, not to a dead frame at the end of this one.

---

## 4. D-021 — clip entry poses

Ten entry archetypes, each defined **once** in `morrowfang_anim` and read by both the clip that ends
in it and the clip that opens on it:

| archetype | defined by | ends | opens |
|---|---|---|---|
| `idle` | `stance()` | most steps | most steps |
| `dormant` | `dormant_pose()` | `dormant_loop` | `intro` |
| `rake_end` | `rake_end_pose()` | `rake_bite_delay_rake`, `frenzy_rake`, `frenzy_rake_opposite` | `rake_bite_delay_bite`, `frenzy_rake_opposite`, `frenzy_bite` |
| `toll_ring_end` | `toll_ring_end_pose()` | `collar_toll_ring_one`, `broken_toll_ring_one`, `broken_toll_shards` | `collar_toll_ring_two`, `broken_toll_shards`, `broken_toll_ring_two` |
| `pounce_land` | `pounce_land_pose()` | `twin_pounce_first`, `chain_pounce`'s landing | `twin_pounce_second`, `chain_pounce_miss` |
| `circle_run` | `circle_run_pose()` | `chain_reversal_arc` | `chain_reversal_return` |
| `rush_impact` | `rush_impact_pose()` | `shoulder_rush`'s last active frame | `shoulder_rush_wall` |
| `p2_settle` | `p2_settle_pose()` | `phase_transition` | `idle_p2_loop` |
| `break_down` | `break_down_pose()` | `break_enter` | `break_loop`, `break_recover` |
| `blend` | — | cross-faded clips | held to their own **loop seam** instead |

`blend` is not an escape hatch. A locomotion loop is entered by a cross-fade and, after the first
cycle, from *itself*; there is no single prior pose for frame 0 to match, so `entry_check.py` holds
those clips to `frame 0 == last frame` within the same 1° / 0.01 m tolerance.

`Tools/blender/bosses/morrowfang/entry_check.py` imports the **exported FBX** into a fresh session
and compares each clip's frame 0 against its reference frame using `pose_bone.matrix_basis` — the
local rotation and local translation D-021 names, as baked, not as IK-driven in the .blend. The baked
`Chain_*` secondary motion is reported separately and does not gate, the same call B4 made for the
player's `Mantle_*`.

### What the measurement caught

It found four real defects on its first run, which is the whole argument for having written it:

1. **Paw IK targets were world-absolute.** `_key_target` subtracted the Root offset (the player's
   convention, correct for a 0.3 m lunge), so on a 6.5 m pounce the paws stayed at the origin while
   the body flew away and the IK stretched to full extension. `chain_pounce_miss` opened **182.2°**
   from the landing it is entered from. Paws are now body-relative.
2. **`rush_impact` was a pose no clip produced.** The wall stagger declared an entry archetype that
   the rush never wrote — the rush ended on a gallop beat — so `shoulder_rush_wall` opened **239.6°**
   out. A branch clip's entry is the pose of the clip it branches *out of*, not the pose of the event
   that caused it; `shoulder_rush` now writes `rush_impact_pose()` verbatim at its last active frame.
3. **`intro` opened 157.4° / 0.544 m from the idle stance** because it starts from the Dormant crouch
   under the bell arch. That crouch became a declared archetype with its own clip
   (`morrowfang_dormant_loop`, the Dormant state) — a genuinely missing clip, not just a label.
4. **`idle_alert_loop` was 2.0° off the stance** at frame 0. Its rest beat is now the stance exactly.

Plus two bugs in the measurement itself, both of which had been silently passing clips: the FBX
importer does not set `use_frame_range`, so every "last frame" reference was being sampled at frame 0
(`break_loop` read 290° out for that reason alone), and the baked chain was being gated as if it were
a body pose.

---

## 5. Telegraphs at the gameplay camera (§15.3, §11.8)

Each attack's tell is a **held pose**, not a blur: the anticipation silhouette is reached a few ticks
before `tellTick` and then held on LINEAR keys until the snap. What each tell puts into the
silhouette, and why it survives a 52° downward view:

| attack | the tell (spec §16.5) | what changes in the top-down silhouette |
|---|---|---|
| Bell-Jaw Snap | mouth closes, head pulls back 0.15 m, one dry collar click, weight to the rear paws | the muzzle *shortens* against the shoulders and the whole mass shifts back over the hindquarters |
| Foreclaw Rake | near shoulder rises, paw opens, chain swings opposite | the brass scapula plate lifts clear of the spine stripe and the paw breaks the body outline; the chain swings the other way |
| Rake–Bite Delay | as the rake, plus a two-click collar cue | the 0.34 s pause is a *held* `rake_end` pose with the head cocked across the body — a pose the player learns |
| Chain Pounce | chest lowers, rear legs compress, chain draws taut | the body shortens and drops; the chain straightens into a floor-level line pointing along the launch |
| Dragging Circle | banked run, chain dragging | a ground-level chain trail sweeping an arc |
| Collar Toll | forelegs plant, collar drawn up | the animal rises and *widens*, then the whole mass drops 0.24 m |
| Shoulder Rush | forepaw scrapes, collar lowered | the body flattens and elongates along the run line |

Evidence is a 25-beat gameplay-angle sheet at a fixed scale (see Evidence).

---

## 6. Baked secondary motion, and the runtime warning

The chain is a **baked** spring-damper follower over the collar anchor's world velocity, with 2 ticks
of extra lag per link and a hard clamp on downward deflection so the links that rest on the floor stay
on it (D-016 rejects runtime cloth chains). The Chain Pounce tell feeds the follower a virtual
backward velocity through the wind-up, which is how "the chain draws taut across the floor" is
expressed without hand-keying six links.

> **Integration warning — read this.** `morrowfang_body` is a **single skinned mesh with an Armature
> modifier**, so it imports as a `SkinnedMeshRenderer`. If the Animator is ever disabled at runtime —
> Dormant, `FreezeAI`, pooling, a paused encounter — **set `updateWhenOffscreen = true`**, or the
> bounds go stale and the boss can vanish mid-attack. This is the Wave B weapon defect, and this asset
> is more exposed to it than the weapons were: the leap arc lifts the Root 0.52 m above the bind pose
> and the rush travels 9 m within the clip, so the static bounds do not contain the animated extent.
> `clips.json` carries the same warning under `skinnedMesh`.

---

*(evidence, risks and the return format follow)*
