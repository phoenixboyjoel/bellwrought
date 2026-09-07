# C3 — Morrowfang, Hound of the First Toll: model, rig, clip set, export

Agent C3 (Golden Boss artist). Blender 5.2.0 LTS headless only; no git, no Unity (WAVE_B_RULES §2).
Binding sources read in full before writing anything: `Docs/MASTER_PROMPT.txt` §11.4–11.9 (art style,
boss colour language, animation frame readability), §15 (universal boss contract), §16 (Morrowfang),
§25 (Blender pipeline); `Docs/DECISIONS.md` D-016 and D-021; `Docs/SHARED_CONTRACTS.md` §13/§15;
`Docs/ATTACK_CATALOG.md`; `Tools/blender/bw_pipeline/**` and the player pipeline
`Tools/blender/player/**`; and — once it landed mid-task — `Docs/WaveC/C2_morrowfang_report.md`,
which changed the shape of the deliverable (§3).

| | |
|---|---|
| source | `Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.blend` (+ `.asset.json`) |
| generators | `Tools/blender/bosses/morrowfang/**` |
| exports | `Assets/Bellwrought/Art/Generated/Bosses/morrowfang/` |
| rig + clip contract for C2 | `…/Bosses/morrowfang/clips.json` |
| previews | `Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\`, `…\previews\morrowfang\` |

---

## 1. The model

An enormous ceremonial hound of blackened hide, exposed iron braces and a cracked brass bell-collar
(§16.2), at warhorse scale. Measured on the built mesh, not asserted:

| | metres | note |
|---|---|---|
| withers (top of the ribcage over the shoulder) | 1.64 | a warhorse is ~1.65 |
| crest (top of the bell-metal back armour) | 1.78 | overall standing height 1.97 with the ear |
| croup | 1.43 | **0.21 below the withers** — §16.2's long forequarters, low rear body |
| belly | 0.96 | 0.89 m of leg reads below it |
| chest-shoulder centre (`LockOn` socket) | **1.44** | C2 asks 1.45 (`BossDefinition.chestHeight`) |
| snout, forward of the pivot | **2.03** | C2 asks 2.0 |
| nose to tail tip | 3.89 | bounding box 1.45 × 3.92 × 1.97 |
| widest lateral extent incl. the chain | 1.00 | inside C2's 1.1 m motor body radius |

The player is 1.85 m tall, so the hound's back sits at the player's chest and its jaw closes at the
player's shoulders.

Every §16.2 silhouette requirement, and where it is. Long forequarters: chest sections at half-width
0.38 against a 0.23 loin. Low rear body: above. **Oversized jaw**: the mandible is 0.06 m wider than
the muzzle on each side with a 0.48 m masseter flare at the hinge, so the head reads "bite" before it
reads "head". **One broken ear**: the left is a 0.46 m forward-facing blade with a brass spine, the
right a torn stub 0.19 m tall ending in a bone shard — on the opposite flank from the chain, so the
two asymmetries do not stack. **Heavy collar hanging beneath the throat**: a 0.80 m bell whose rim
clears the neck by 0.19 m each side and whose bottom hangs 0.10 m *below* the belly line. **Loose
chain**: six links from the collar out to 1.00 m on the hound's left and flat on the floor behind.
**Clapper visible inside the cracked metal**: an iron shaft and head hanging inside the open bell.
**Amber only within the collar.** **Paws**: 0.32 × 0.36 m with three splayed bone claws each.

3 324 verts / 5 872 tris / 107 parts / 5 materials / one 1024² painted atlas with 12 cells.

### Palette, measured rather than asserted

`render_read.py` renders each beat from the gameplay camera over a floor of linear luminance 0.12 and
reads the **rendered** linear luminance per surface group back through a flat-emission ID pass.

| surface | rendered Y | authored albedo Y | role (D-016) |
|---|---|---|---|
| dark iron | 0.038 | 0.009 | dark mass |
| chain | 0.067 | 0.009 | dark mass |
| blackened hide | 0.101 | 0.008 | dark mass — D-016's band is 0.01–0.09; **0.011 over**, lit |
| *(the preview floor)* | 0.298 | 0.120 | reference |
| old brass | 0.305 | 0.448 | the mid the dark masses are read against |
| grave bone | 0.674 | 0.612 | pale accent |
| **sickly amber in the collar** | **0.858** | 0.786 | hostile cue core — D-016 wants **≥ 0.75** |

Two findings the probe produced that eyeballing did not, and both were real defects:

1. At `metallic 1.0` the brass rendered at **0.187** — *darker than the floor*, and only 0.09 above
   the hide, because a full metal has no diffuse term and this world has nothing for it to reflect.
   The art direction is painted values (§11.4, D-016), not physical metal, so the albedo has to
   survive: metallic is now 0.30 on brass and 0.25 on iron.
2. Even then the amber only reached **0.532**, well under the ≥ 0.75 cue core. Amber is *light*, not
   paint, so it became the only emissive surface on the animal (`m_morrowfang_glass`, emission 1.8,
   inside the collar only, exactly as §16.2 and §16.6 require). It now measures 0.858.

### Designing for a 52° downward camera

The gameplay camera is yaw 45 / pitch 52 / FOV 28, so most of what a player ever sees of this animal
is its **back**. Three decisions follow, and they are the difference between the third pass and the
eighth:

- the read is carried on the dorsal surface — a narrow brass spine stripe, a wider croup plate, a
  withers hump that gives the back a direction, brass scapula plates that lift clear of that line
  when a shoulder rises, and a brass crown and nasal plate over the skull. From above the hound is a
  bright brass line on a black mass rather than a black blob;
- the collar's fracture faces **up and forward** (a 90° sector centred on the hound's front-left) and
  the bell's top is open and wider than the amber core, so the cue is visible down the collar's
  throat from above instead of hidden under it;
- the chain leaves on the same side and lies on the floor 0.57 m clear of the body silhouette, which
  gives a ground-level line that reads at any camera distance — and is the readable half of the Chain
  Pounce and Dragging Circle telegraphs.

At the fixed 5.0 m preview field the animal projects **3.2–3.4 m wide × 2.2–2.5 m tall** and covers
6.4–11.1 % of the frame across the 25 beats. At D-016's measured 1080p mid-camera density (127 px/m)
that is roughly 430 × 300 px of screen.

---

## 2. The rig

`bw_rig_type = "quadruped"`, 69 bones — 61 deform (including 21 sockets), 8 non-exported IK helpers,
one root, one skinned mesh, zero zero-weight vertices.

The skeleton is laid out on **real canine proportions** — body length 1.13 × withers, head 0.47 ×
withers (a natural hound is 0.28; this one is deliberately oversized), neck 0.29 × withers, and the
fore-vertical / hind-Z leg geometry — using the conventional quadruped mapping of the §25.4 limb
names (Clavicle = scapula, UpperArm = humerus, LowerArm = radius, Hand = fore pastern, Toe_F = fore
paw; Thigh = femur, Shin = tibia, Foot = hind metatarsus, Toe = hind paw), plus the parts §16.2
requires that a humanoid has not: `Jaw`, `Ear_L`/`Ear_R`, `Tail_01..03`, `Collar`, `Clapper`,
`Chain_01..06`. Getting these proportions wrong is what made passes 1–2 read as a crocodile and pass
3 as a stegosaurus; the numbers and the reason are in the module docstring so the next boss inherits
the lesson rather than the mistake.

### Sockets — what the combat framework gets

Deform bones with no weights (a non-deform socket is silently dropped by both exporters; the build
asserts this). The hit sockets are the quadruped equivalent of the weapon rigs' `wpn_*` chain:
**each consecutive pair spans one capsule.** All 13 survive the FBX round-trip (verified in the
sidecar's `bones` list); the 8 IK helpers are dropped, as intended.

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

Every socket's parent and rest head/tail, plus the chains and their radii, is published in
`clips.json` under `rig`, so C2 can bind without opening Blender. **C2's report §7 names five
sockets (`socket_jaw`, `socket_collar`, `socket_chain_end`, `socket_paw_l`, `socket_paw_r`) that I
did not use** — see shared-contract request 2 for the exact mapping and why.

---

## 3. The clip set — 45 clips, and the thing C2's report changed

**The attack timing and the clip names are read from C2's data, not re-derived.** C2 decomposes each
branch into one `AttackDefinition` per **step**, each with its own clip, so a two-ring Collar Toll is
`collar_toll_ring_one` + `collar_toll_ring_two` and not one clip with a gap in the middle. My first
pass authored **thirteen whole-attack clips** against my own transcription of `ATTACK_CATALOG.md`.
That would have shipped an asset the framework cannot address, and V-7's `expectedClipLength` would
have failed on every multi-step branch. `morrowfang_clips.load_attacks()` now reads
`Assets/Bellwrought/Data/Bosses/Morrowfang/morrowfang-attacks.json` and **refuses to build without
it**; SHARED_CONTRACTS §13 already says which way that authority runs.

23 body clips + 20 attack steps + 2 outcome recoveries = 45. Attack tells, active windows and clip
lengths are byte-for-byte C2's rows; `break_enter` (0.60 s) and `break_recover` (0.90 s) are C2's
stagger and get-up. The two clips with no data row are `chain_pounce_miss` (§16.5 "recovery on miss
1.15 s"; C2's report names it) and `shoulder_rush_wall` (§16.5 "hitting the outer wall causes a
1.5-second stagger") — both are recoveries from an *outcome*, not attack steps.

**Body clips:** dormant, idle, idle-alert, Phase Two idle; walk / trot / gallop / strafe L / strafe R
/ back / turn L / turn R; intro; victory hold; hurt front / left / right / heavy; Break enter / loop /
recover; the phase transition; death.

### The default state is unmistakable

The player art shipped a defect where the animator booted into the death clip. Here the intended
default is stated in four places that all have to agree: the saved `.blend` opens on
`morrowfang_idle_loop`; **the build fails** if that clip was not authored; `clips.json` carries
`defaultClip: "morrowfang_idle_loop"` with `defaultClipNote: "the encounter's resting state; every
state machine boots here, never into death"`; and `morrowfang_death` carries `terminal: true,
isDefault: false` in its own clip metadata.

### Honest recoveries (§15.6)

The step that ends a branch carries the whole recovery, and its pose reaches neutral **on the last
frame, never before it**. Every attack clip publishes `punishWindow` and `recoveryAnimationTruth` so
the claim is checkable. Measured on the delivered clips:

| branch-ending step | clip ticks | punish window | recovery |
|---|---|---|---|
| `bell_jaw_snap` | 67 | 33–67 | 35 ticks = **0.58 s**, exactly one Vigil light |
| `foreclaw_rake` | 99 | 49–99 | 51 = 0.85 s |
| `rake_bite_delay_bite` | 62 | 14–62 | 49 = 0.82 s |
| `chain_pounce` | 147 | 79–147 | 69 = 1.15 s |
| `chain_pounce_miss` | 69 | 1–69 | 69 = 1.15 s (the whole clip) |
| `dragging_circle` | 168 | 124–168 | 45 = 0.75 s |
| `collar_toll_ring_two` / `broken_toll_ring_two` | 79 | 8–79 | 72 = 1.20 s |
| `shoulder_rush` | 177 | 115–177 | 63 = 1.05 s |
| `shoulder_rush_wall` | 90 | 1–90 | 90 = 1.50 s (the whole clip) |
| `twin_pounce_second` | 148 | 68–148 | 81 = 1.35 s |
| `chain_reversal_return` | 126 | 73–126 | 54 = 0.90 s |
| `frenzy_bite` | 120 | 25–120 | 96 = **1.60 s** |
| `frenzy_rush` | 201 | 115–201 | 87 = **1.45 s** |

Every number matches C2's authored recovery. The hand-off steps carry 1–2 ticks
(`rake_bite_delay_rake` is 49 ticks and closes contact at 48), which is the point: the pause the
player is being taught to punish belongs to the *next* step's opening, not to a dead frame here.

§16.7's backward retreat has no data row of its own, so it is authored inside `frenzy_bite`'s 96-tick
recovery — 2.5 m of backing off. A punish window the boss spends walking backwards is exactly what
§15.6 means by an honest one.

---

## 4. D-021 — clip entry poses

**Ten entry archetypes**, each defined once in `morrowfang_anim` and read by both the clip that ends
in it and the clip that opens on it, so the pair cannot drift:

| archetype | defined by | ends | opens |
|---|---|---|---|
| `idle` | `stance()` | 22 clips | 22 clips |
| `dormant` | `dormant_pose()` | `dormant_loop` | `intro` |
| `rake_end` | `rake_end_pose()` | `rake_bite_delay_rake`, `frenzy_rake`, `frenzy_rake_opposite` | `rake_bite_delay_bite`, `frenzy_rake_opposite`, `frenzy_bite` |
| `toll_ring_end` | `toll_ring_end_pose()` | `collar_toll_ring_one`, `broken_toll_ring_one`, `broken_toll_shards` | `collar_toll_ring_two`, `broken_toll_shards`, `broken_toll_ring_two` |
| `pounce_land` | `pounce_land_pose()` | `twin_pounce_first`, `chain_pounce`'s landing | `twin_pounce_second`, `chain_pounce_miss` |
| `circle_run` | `circle_run_pose()` | `chain_reversal_arc` | `chain_reversal_return` |
| `rush_impact` | `rush_impact_pose()` | `shoulder_rush`'s last active frame | `shoulder_rush_wall` |
| `p2_settle` | `p2_settle_pose()` | `phase_transition` | `idle_p2_loop` |
| `break_down` | `break_down_pose()` | `break_enter` | `break_loop`, `break_recover` |
| `blend` | — | 8 cross-faded clips | held to their own **loop seam** |

`blend` is not an escape hatch. A gait loop is entered by a cross-fade and, after the first cycle,
from *itself*; there is no single prior pose for frame 0 to match, so `entry_check.py` holds those
eight clips to `frame 0 == last frame` within the same 1° / 0.01 m tolerance instead.

`Tools/blender/bosses/morrowfang/entry_check.py` imports the **exported FBX** into a fresh session and
compares each clip's frame 0 against its reference frame using `pose_bone.matrix_basis` — the local
rotation and local translation D-021 names, as baked, not as IK-driven in the `.blend`.

**Result: 45 of 45 clips at 0.000° and 0.00000 m.** The body poses are exact because both ends read
one dict.

The baked `Chain_*` secondary motion is reported separately and does not gate — the same call B4 made
for the player's `Mantle_*`, and for the same reason: a spring-damper follower baked independently in
two clips cannot agree link-for-link to a degree. Worst values, reported honestly:

| clip | entry | worst baked-chain delta |
|---|---|---|
| `rake_bite_delay_bite`, `frenzy_rake_opposite`, `frenzy_bite` | `rake_end` | **13.12°** (`Chain_02`) |
| `shoulder_rush_wall` | `rush_impact` | 9.00° (`Chain_01`) |
| `collar_toll_ring_two`, `broken_toll_shards`, `broken_toll_ring_two` | `toll_ring_end` | 7.80° (`Chain_04`) |
| `break_loop`, `break_recover` | `break_down` | 2.65° / 2.53° |
| everything entered from `idle` | `idle` | 0.31° |

13.12° on `Chain_02` is about 4 cm of link movement at the hand-off. It is inside a cross-fade and I
judge it invisible, but it is a judgement, not a measurement — see risk 4.

### What the measurement caught

It found four real defects on its first run, which is the argument for having written it:

1. **Paw IK targets were world-absolute.** `_key_target` subtracted the Root offset (the player's
   convention, correct for a 0.3 m lunge), so on a 6.5 m pounce the paws stayed at the origin while
   the body flew away and the IK stretched to full extension. `chain_pounce_miss` opened **182.2°**
   from the landing it is entered from. Paws are body-relative now.
2. **`rush_impact` was a pose no clip produced.** The wall stagger declared an entry archetype the
   rush never wrote — the rush ended on a gallop beat — so `shoulder_rush_wall` opened **239.6°** out.
   A branch clip's entry is the pose of the clip it branches *out of*, not the pose of the event that
   caused it. `shoulder_rush` now writes `rush_impact_pose()` verbatim at its last active frame.
3. **`intro` opened 157.4° / 0.544 m from the idle stance**, because it starts from the Dormant
   crouch under the bell arch. That crouch became a declared archetype with its own clip
   (`morrowfang_dormant_loop`) — a genuinely missing state clip, not just a label.
4. **`idle_alert_loop` was 2.0° off** at frame 0. Its rest beat is now the stance exactly.

And one more on the second run, which is the most interesting: **`chain_reversal_return` opened 150°
from the arc it follows, on `Root`.** The circling clips were baking the accumulated *facing* into
Root, which the boss motor also applies — so the turn would have been applied twice, and the cut into
the reversal would have snapped the model 150°. `Root` rotation is now authored only where the motor
is not turning the boss (the Break stagger, the wall check, the death fall); the circling attacks and
the turn clips express their turn in the body's bank, cross-step, head lead and tail counter-swing,
and declare the total in `arcDegrees` / `turnDegrees`.

Plus two bugs in the *measurement*, both of which had been silently passing clips: the FBX importer
does not set `use_frame_range`, so every "last frame" reference was sampled at frame 0 (`break_loop`
read 290° out for that reason alone), and the baked chain was being gated as if it were a body pose.

---

## 5. Telegraphs at the gameplay camera (§15.3, §11.8)

Each tell is a **held pose**, not a blur: the anticipation silhouette is reached a few ticks before
`tellTick` and held on LINEAR keys until the snap.

| attack | the tell (§16.5) | what changes in the top-down silhouette |
|---|---|---|
| Bell-Jaw Snap | mouth closes, head pulls back 0.15 m, one dry collar click, weight to the rear paws | the muzzle *shortens* against the shoulders and the mass shifts back over the hindquarters |
| Foreclaw Rake | near shoulder rises, paw opens, chain swings opposite | the brass scapula plate lifts clear of the spine stripe, the paw breaks the body outline, the chain swings the other way |
| Rake–Bite Delay | as the rake, plus a two-click collar cue | the 0.34 s pause is a *held* `rake_end` pose with the head cocked across the body — a pose the player learns |
| Chain Pounce | chest lowers, rear legs compress, chain draws taut | the body shortens and drops; the chain straightens into a floor-level line along the launch |
| Dragging Circle | banked run, chain dragging | a ground-level chain trail sweeping an arc |
| Collar Toll | forelegs plant, collar drawn up | the animal rises and *widens*, then the whole mass drops 0.24 m |
| Shoulder Rush | forepaw scrapes, collar lowered | the body flattens and elongates along the run line |

The gape opens to **46°** at contact (34° in the first pass). The bite's read from a downward camera
is the pale bone fangs showing inside a dark head, and 34° did not open the silhouette enough to show
them — visible on the two read sheets side by side.

---

## 6. Baked secondary motion, and the runtime warning

The chain is a **baked** spring-damper follower over the collar anchor's world velocity, with 2 ticks
of extra lag per link and a hard clamp on downward deflection so the links that rest on the floor stay
on it (D-016 rejects runtime cloth chains). The Chain Pounce tell feeds the follower a virtual
backward velocity through the wind-up, which is how "the chain draws taut across the floor" is
expressed without hand-keying six links in every pounce.

> **Integration warning.** `morrowfang_body` is a **single skinned mesh with an Armature modifier**,
> so it imports as a `SkinnedMeshRenderer`. If the Animator is ever disabled at runtime — Dormant,
> `FreezeAI`, pooling, a paused encounter — **set `updateWhenOffscreen = true`**, or the bounds go
> stale and the boss can vanish mid-attack. This is the Wave B weapon defect, and this asset is more
> exposed than the weapons were: the leap arc lifts the Root 0.52 m above the bind pose and the rush
> travels 9 m within the clip, so the static bounds do not contain the animated extent. `clips.json`
> carries the same warning under `skinnedMesh`.

---

## 7. Reconciling with C2

| C2 §7 asks for | delivered | status |
|---|---|---|
| chest centre at Y 1.45 | `LockOn` at 1.44 | ✅ 0.01 m |
| snout at Z +2.0 | 2.03 | ✅ |
| body radius ≤ 1.1 m | 1.00 incl. the chain | ✅ |
| +Z forward, scale 1, root at origin | Blender −Y forward → Unity +Z via the §13 FBX recipe | ✅ |
| clip names from `ClipNameFor` | read straight from C2's JSON | ✅ 20/20 |
| root motion discarded | `rootMotionPolicy "xz"`, Root XZ zeroed by the exporter | ✅ |
| `_miss` variant for `chain_pounce` | `morrowfang_chain_pounce_miss` | ✅ |
| §16.2 silhouette, all items | §1 above | ✅ |
| **five materials `m_morrowfang_{hide,iron,brass,amber,chain}`** | `m_morrowfang_{hide,iron,brass,bone,glass}` | ⚠️ request 1 |
| **sockets `socket_jaw`, `socket_collar`, `socket_chain_end`, `socket_paw_l`, `socket_paw_r`** | `Hit_*` capsule chains | ⚠️ request 2 |
| hide darkest in the arena (C2 placeholder Y ≈ 0.052), brass Y ≈ 0.328 | brass **0.305** rendered; hide **0.101** rendered / **0.008** albedo | ✅ brass agrees within 0.023; the hide numbers are not comparable — C2's are authored, mine are under the shared preview light rig, and my authored hide is far darker |

---

## Result
**Partial.** The model, the quadruped rig with its full socket set, all 45 clips, deterministic
export, the studio sidecar and the validators are done and pass; the D-021 measurement is clean at
45/45. It is Partial for one reason: **nothing here has been seen in Unity.** No import, no Animator,
no capture, no hit-shape bake, and therefore no answer to the questions §16.10's gate actually asks.
Two naming conflicts with C2 also need root to rule (below).

## Work completed
- **Morrowfang exists as an asset.** A 3 324-vert / 5 872-tri hound of blackened hide, iron braces and
  a cracked brass bell-collar with emissive amber inside it, at warhorse scale (withers 1.64 m), with
  every §16.2 silhouette requirement present and measured, and a painted 1024² atlas.
- **A quadruped rig** (69 bones, 21 sockets, 4 IK limbs) with the combat framework's hit-capsule
  chains — jaw, both foreclaws, shoulder, collar, chain — plus the lock-on and VFX sockets, all
  published to `clips.json` with their rest transforms.
- **45 clips**: 20 attack steps authored against C2's data plus 2 outcome recoveries, and 23 body
  clips covering Dormant, idle ×3, eight locomotion clips, intro, victory, four hurts, the three-clip
  Break, the 5.4 s phase transition and death.
- **D-021 enforced by measurement**, not by assertion: ten entry archetypes, each defined once, and a
  re-runnable checker on the exported FBX that found five real defects and now reports 45/45 at 0.000°.
- **A read tool for the gameplay camera** (`render_read.py`) that renders the telegraph beats at a
  fixed metres-per-tile scale and reports per-surface rendered luminance through an ID pass — which
  is how the metallic and amber defects were found.

## Files changed
```
new       Tools/blender/bosses/morrowfang/morrowfang_rig.py
new       Tools/blender/bosses/morrowfang/morrowfang_body.py
new       Tools/blender/bosses/morrowfang/morrowfang_clips.py
new       Tools/blender/bosses/morrowfang/morrowfang_anim.py
new       Tools/blender/bosses/morrowfang/build_morrowfang.py
new       Tools/blender/bosses/morrowfang/entry_check.py
new       Tools/blender/bosses/morrowfang/render_read.py
new       Tools/blender/bosses/morrowfang/write_asset_sidecar.py
modified  Tools/blender/bw_pipeline/bw_rig.py                (see shared-contract request 3)
new       Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.blend
new       Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.asset.json
new       Assets/Bellwrought/Art/Generated/Bosses/morrowfang/sk_morrowfang.fbx
new       Assets/Bellwrought/Art/Generated/Bosses/morrowfang/sk_morrowfang.fbx.export.json
new       Assets/Bellwrought/Art/Generated/Bosses/morrowfang/t_morrowfang_bc.png
new       Assets/Bellwrought/Art/Generated/Bosses/morrowfang/clips.json
modified  Docs/ASSET_MANIFEST.json                           (written by export_all.py, not by hand)
new       Docs/WaveC/C3_morrowfang_art_report.md
new       Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\**   (read sheets, per-clip strips)
new       Q:\PFS-Media\artifacts\BELLW\previews\morrowfang\**       (the standard view x pose sheet)
new       Logs/c3_morrowfang_build.json, Logs/c3_entry_check.json
```
No file under `Scripts/**`, `Assets/Bellwrought/Bosses/**`, `Data/**`, `Prefabs/**`, `Scenes/**`, the
player art or the weapon art was modified. `Docs/ASSET_MANIFEST.json` is written by the pipeline's own
exporter (`export_all.py`), the same way B4's runs write it.

## Commands run
```
blender --background --factory-startup --python Tools\blender\bosses\morrowfang\build_morrowfang.py --
        --out Q:\PFS-Media\source\bosses --version 0.1.0 --report Logs\c3_morrowfang_build.json      — exit 0, 45 actions
powershell … -File Tools\rebuild_art.ps1  -Category bosses -Subject morrowfang -Format fbx           — exit 0 (PASS)
powershell … -File Tools\validate_art.ps1 -Strict -Category bosses -Subject morrowfang               — exit 0, 0 warnings
blender --background --factory-startup --python Tools\blender\bosses\morrowfang\entry_check.py --
        --fbx Assets\…\sk_morrowfang.fbx --json Logs\c3_entry_check.json                              — exit 0, 45/45
blender --background --factory-startup <blend> --python Tools\blender\bosses\morrowfang\render_read.py --
        --out Q:\…\art-previews\morrowfang --tag ship --size 384 --field 5.0 --cols 5                 — exit 0, 25 beats
blender --background --factory-startup <blend> --python Tools\blender\render_previews.py --
        --out Q:\…\art-previews\morrowfang --no-views --clips all --strip-views gameplay,side         — exit 0
uv run --python 3.13 python Tools\blender\bosses\morrowfang\write_asset_sidecar.py --blend <blend>    — exit 0
```
(The build/export/validate/measure cycle was run five times as defects were found and fixed; the lines
above are the final pass.)

## Evidence

| what it proves | artifact |
|---|---|
| the source validates: scene, rig, actions and exports, **strict** | `Logs\validate_art_20260906-202845\validation.json` + the four per-validator reports — 4/4 OK, **0 errors, 0 warnings** |
| the export is deterministic and not stale | `Assets\…\morrowfang\sk_morrowfang.fbx.export.json` — `sourceSha256 245800df…`, matching the `.asset.json` on Q:; `settingsHash c9d9bd24…`; 61 deform bones, 45 actions |
| **all 13 hit sockets survive the FBX round-trip** and the 8 IK helpers are dropped | the same sidecar's `bones` / `helperBones` lists |
| **D-021: 45/45 clips at 0.000° and 0.00000 m** on the exported FBX | `Logs\c3_entry_check.json` — per clip, its archetype, its reference clip and frame, and the separately reported baked-chain delta (worst 13.12°) |
| the clip set matches C2's data exactly | `Assets\…\morrowfang\clips.json` — 45 rows, `attacks` block with `timingSource: "C2 morrowfang-attacks.json"` on all 20 steps |
| honest recoveries | the same file's `punishWindow` / `recoveryAnimationTruth` per attack (table in §3) |
| the default state | `clips.json` `defaultClip` + `defaultClipNote`; the build fails without `morrowfang_idle_loop` |
| **it reads from the gameplay camera** — 25 beats, tell/contact/recovery for each attack family, at a fixed 5.0 m field | `Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\cap_morrowfang_read_ship.png` (beauty) and `…_ship_id.png` (ID pass) |
| the D-016 value bands, measured not asserted | `Q:\…\art-previews\morrowfang\read_ship.json` — per beat, per surface group: mean/median/p05/p95 rendered linear luminance, pixel share, projected extent in metres, and contrast against the floor |
| per-clip beat strips, gameplay + side, for all 45 clips | `Q:\…\art-previews\morrowfang\cap_morrowfang_clip_*.png` + `cap_morrowfang_clips_index.png` |
| the standard §25.8 view × pose sheet | `Q:\PFS-Media\artifacts\BELLW\previews\morrowfang\cap_morrowfang_sheet.png` (front/side/rear/tq/gameplay × idle/anticipation/contact/recovery) |
| provenance | `Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.asset.json` — `origin: self`, `LicenseRef-PFS-Proprietary`, `redistributable: false`, generator path, atlas seed |

### What I looked at, and what does not read yet

I rendered the gameplay-angle sheet and **looked at it** at every pass; the model went through eight
passes because of what the images said, not what the preview numbers said. The first pass read as a
crocodile, the third as a stegosaurus, and the sixth had no visible ears from above. What still does
not read, honestly:

1. **The head is the weakest element from directly above.** With the jaw closed it is a dark box with
   a brass lid; only when the gape opens (Collar Toll, the bites) does it read unmistakably as a head.
   The bite tell survives because the *body* changes — the muzzle shortens and the weight shifts back
   — but if a capture shows players missing the jaw state, the fix is more brass on the mandible, not
   a bigger head.
2. **The resting states are hard to tell apart at a glance**: idle, snap-recovery, Phase Two idle and
   the victory hold are all "standing quadruped" in a thumbnail. That is correct for resting states
   and wrong only if a player needs to read phase from posture alone; the Phase Two read is meant to
   be the broken collar and the shortened chain, which is presentation's to finish.
3. **Two feature classes are below D-016's 0.12 m minimum silhouette feature**: the bone claws
   (0.08 m across) and the fangs (0.09 m). Both are deliberately read as a cluster against a dark
   mass rather than individually, and both sit inside larger shapes.
4. **The hide measures 0.101 rendered against D-016's 0.01–0.09 dark band** — 0.011 over. Its authored
   albedo is 0.008; the excess is the preview light rig, and the number under URP arena lighting will
   be different. I did not change the albedo to chase a number produced by a different lighting model.
5. **The Collar Toll wind-up is a large rear-back.** §16.5 says the hound "plants its forelegs and
   strikes the collar against the ground"; my tell raises the forequarters further than "plants"
   strictly implies, because at a 52° downward camera a small plant does not register. It reads
   clearly (`cap_morrowfang_clip_collar_toll_ring_one.png`, second beat) but it is an interpretation,
   and if it reads as rearing rather than planting it should come down.
6. **The per-clip strips are poor evidence for the clips that travel.** `render_previews`'
   strip framing unions the bounds across all seven beats, so a 6.5 m pounce or a 9 m rush is framed
   from far enough back that the animal is small in the tile (`cap_morrowfang_clip_chain_pounce.png`).
   The beats are there and legible in sequence, but for those clips the 25-beat read sheet — which
   frames each beat at a fixed metres-per-tile scale — is the evidence, not the strip.

## Remaining risks

1. **Nothing has been through Unity.** No import, no Animator controller, no `HitShapeTrack` /
   `HurtboxTrack` bake, no capture, no live look at a cross-fade. Every claim above is a Blender-side
   or FBX-side measurement. §16.10's gate — camera, animation, contact accuracy, readability, weapon
   viability, audio — is entirely unanswered, and this asset cannot answer it alone.
2. **The `SkinnedMeshRenderer` bounds risk is live** (§6). It is stated in the report and in
   `clips.json`, but nothing enforces it until integration sets `updateWhenOffscreen`.
3. **Foot slide is authored, not measured.** The gait clips are in place with a declared
   `metresPerCycle` (walk 1.80, trot 2.60 = 4.19 m/s against §16.4's 4.2, gallop 3.40) and the motor
   is expected to scale playback. Whether the paws actually stop sliding depends on the motor's real
   speed and on that scaling being applied. Nothing here proves it; it needs a capture.
4. **The baked chain is not seamless at branch hand-offs** — up to 13.12° on `Chain_02` between
   `rake_end`'s two ends. I judge it invisible inside a cross-fade. That is a judgement. If a capture
   shows a chain pop at the two-click bite, the fix is to bake the chain across a *branch* rather than
   per clip, which the current tool does not do.
5. **The Phase Two visual difference lives mostly outside the mesh.** §16.6 wants the collar cracked,
   the chain shortened and part of it left in the arch. The rig has one chain of a fixed length and
   one collar; the Phase Two idle carries a lower head and an open fracture, but *shortening the
   chain* is not modelled. Presentation can hide links, or I can author a second chain state — it
   needs a decision, and it is not done.
6. **The arena is C2's and I have not seen my hound in it.** The value numbers here are against a
   0.12-luminance preview floor. C2's court is authored stone under one key light; the contrast
   figures will move.
7. **`chain_pounce`'s travel is authored at 6.5 m and `shoulder_rush`'s at 9 m** for the animation's
   own arc; the real displacement is `MorrowfangMotion`'s (C2's rush row says 14 m). Since Root XZ is
   stripped, the mismatch only affects how the *legs* cycle relative to the ground speed the motor
   actually produces — another foot-slide question a capture has to answer.
8. **No wireframe or deformation-stress pass** (§25.8 lists both). Skinning is rigid single-influence
   by construction (every vertex is weighted 1.0 to one part bone), so there is no weight blending to
   inspect — but that also means joints crease rather than bend, which will show at extreme poses like
   the Break buckle. Not evaluated.

## Shared-contract change requested

1. **Material family names for Morrowfang.** C2's report §7 specifies
   `m_morrowfang_{hide,iron,brass,amber,chain}`. SHARED_CONTRACTS §13 constrains the family token to
   `{hide, iron, brass, glass, wood, stone, mud, cloth, wax, bone}` mapped onto `SurfaceFamily`, and
   `amber` and `chain` are not in that set. I delivered `m_morrowfang_{hide,iron,brass,bone,glass}`,
   where `glass` is the emissive amber (`SurfaceFamily.Glass`) and the chain is `iron`
   (`SurfaceFamily.Iron`, which is also what an impact on it should sound like). **Requested:** root
   confirms the §13-conformant names and C2's prefab generator adopts `glass` for the amber and `iron`
   for the chain; or §13's family list gains `amber` and the exception is recorded.
2. **Boss hit-socket naming.** C2's report §7 expects five point sockets `socket_jaw`,
   `socket_collar`, `socket_chain_end`, `socket_paw_l`, `socket_paw_r`. I delivered capsule *chains*
   instead, because a boss hit volume is a capsule and the weapon rigs already establish
   consecutive-socket-pairs as how this project spells that. I did not add C2's names as aliases
   because `bw_validate.rig`'s bone-name rule is
   `^([A-Z][A-Za-z0-9]*(_[A-Z0-9][A-Za-z0-9]*)*|wpn_[a-z]+)$`, which a lowercase `socket_jaw` fails
   (a warning, and this asset currently validates with zero). **Requested:** root rules on one of —
   (a) C2 adopts the delivered names, using this mapping:
   `socket_jaw` → `Hit_Jaw_B`, `socket_collar` → `Hit_Collar_B`, `socket_chain_end` → `Hit_Chain_C`,
   `socket_paw_l` → `Hit_Paw_L_B`, `socket_paw_r` → `Hit_Paw_R_B`;
   (b) SHARED_CONTRACTS §13 gains a boss-socket convention (`Hit_<Part>_<A|B|C>` chains, the quadruped
   equivalent of `wpn_*`), which I would prefer since five more bosses follow;
   (c) the bone-name rule is widened and I add the five aliases.
   The mapping is already published in `clips.json` under `rig.sockets` either way.
3. **`Tools/blender/bw_pipeline/bw_rig.py` — I modified a file B4 owns.** Six additive lines:
   `expected_bones_for(arm)` now honours a `bw_expected_bones` custom property (a comma-separated
   bone list) before falling back to the `bw_rig_type` table. Without it, an unknown rig type falls
   back to the humanoid set and every quadruped boss fails `validate_rigs` with a wall of
   `missing bone/socket` — the file's own comment anticipates this ("Unknown types fall back to
   humanoid so B5's future boss types keep validating until they register their own entry"). The
   property is exactly in the pattern of `bw_required_clips`, `bw_expected_materials`,
   `bw_mantle_count` and `bw_weapon_hook`, and no existing rig sets it, so every existing rig keeps
   its old expected set. **Requested:** root accepts the change (or moves it into a `RIG_TYPE_EXPECTED`
   entry), and SHARED_CONTRACTS §13 records `bw_expected_bones` alongside the other custom-property
   conventions.
4. **`Docs/ASSET_MANIFEST.md` needs a `boss.morrowfang` row.** `ASSET_MANIFEST.json` was updated by
   the exporter, but the human-facing `.md` table is root-owned. Requested row:
   `| boss.morrowfang | model + rig + clip-set + texture | Tools/blender/bosses/morrowfang/build_morrowfang.py + Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.blend | bpy-generated (mesh, quadruped rig, 45 slotted actions, painted atlas) | LicenseRef-PFS-Proprietary; sidecar origin: self | Art/Generated/Bosses/morrowfang/sk_morrowfang.fbx, t_morrowfang_bc.png, clips.json | generated 2026-09-06 — validate_art.ps1 -Strict 4/4 OK, 0 warnings; D-021 45/45 at 0.000 deg (Logs/c3_entry_check.json); previews Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\; Unity import pending |`
5. **A capture-stage ask.** §16.10 needs gameplay-camera footage of every attack. The two things I
   most want measured that I cannot measure here are (a) whether the jaw state reads at combat
   distance and (b) whether the gait clips slide at the motor's real speeds.
