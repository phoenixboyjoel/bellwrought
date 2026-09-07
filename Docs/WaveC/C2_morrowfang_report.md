# C2 — Morrowfang, Hound of the First Toll (Golden Boss)

Binding sources read in full before writing anything: `Docs/MASTER_PROMPT.txt` §15 (universal boss contract), §16
(Morrowfang), §11.6 (colour language), §10.7 (boss framework); `Docs/SHARED_CONTRACTS.md` §8/§9/§15;
`Docs/WaveA/A4_boss_systems_fairness_report.md` §§1–6, 10.1, 13; `Docs/BALANCE.md` §§1–8; `Docs/RISK_REGISTER.md`
R-028/R-029; and the whole existing `Scripts/Bosses/**` framework, including `PracticeEffigy` and
`Editor/PracticeEffigyGenerator.cs` — the generator precedent this work follows (create-or-update assets, authored
materials only, refuse to save on a default material).

---

## 1. What phase two actually changes, and why it is a different fight

§15.8 forbids "the same moves 20% faster". Phase Two changes four things, and only one of them is a speed, and that speed
is a *facing* speed, not an attack speed.

**1. The learned punish moves. (rhythm)** Phase One teaches one lesson harder than any other: a Chain Pounce that misses
is 1.15 s of open boss. **Twin Pounce** takes that exact tell, lands *beyond* the player, visibly pivots, and may leap
again. The punish the player spent Phase One drilling — step in on the landing — is now the worst read in the fight. The
real punish moved to the end of the sequence, behind a second compression tell, where a 1.35 s recovery is waiting.
`forbiddenSuccessors: [shoulder_rush]` exists because Twin Pounce + Shoulder Rush is 28 + 28 + 32 = 88 damage from full
health, over BALANCE §5's true-combo cap of 65 (A4 M7).

**2. The floor gets a second axis. (space)** Phase One's Collar Toll is a single question: dodge through the ring. It is
**removed** from the Phase Two pool and replaced by **Broken Toll**, which adds three brass shard lanes between the two
rings, at a different height and colour language. The safe floor stops being "anywhere the ring is not" and becomes "a
lane gap, timed against the ring". Twelve projectiles — §16.7's "projectile count remains low", and one seventh of the
§15.9 cap.

**3. The safe side stops being safe. (behaviour)** **Chain Reversal** takes Dragging Circle and, after a metallic snag
and a 0.30 s full-body check, reverses the arc. The inside of the arc — reliably safe for the whole of Phase One — becomes
the outside. §16.7's "no instant direction swap" is authored as a real 0.30 s gap plus its own 0.20 s tell, so the
reversal is readable, not a trick.

**4. The fight gets an ending. (culmination)** **First Toll Frenzy** below 18% health (212 HP): rake, opposite rake, the
same 0.34 s delayed bite the player learned in Phase One, a backward retreat, and a Shoulder Rush *only* if the player is
still at midrange. It is one frozen branch, so it cannot cancel into a random pounce, and it ends in either a 1.45 s
recovery (rush) or a 1.60 s one (no rush) — the largest open window in the fight, at the moment the player most wants it.

**The one "faster":** `acquireTurnRateScale` 1.00 → 1.25, because §16.6 says the shortened chain lets the hound change
direction faster. This scales the **Acquire** state only. The framework derives the commitment rate as a fixed 0.4 ×
acquisition, so commitment scales with it and stays inside A4 §6's 40% ceiling; the **active** window is untouched, so no
attack is harder to dodge once committed. Phase Two turns to face you faster. It does not swing faster.
Asserted by `PhaseTwo_OnlyFasterThingIsFacing` and `PhaseTwo_DoesNotSpeedUpAnythingPhaseOneTaught`.

---

## 2. The attack set (§15.2 families, §15.3 specification, §15.6 recovery)

Eleven branches, twenty attack steps. Every §15.3 field is authored in
`Scripts/Bosses/Morrowfang/MorrowfangAttackTable.cs`, which is the single source of truth: the generator writes the assets
from it, the tests assert against it, the runtime driver reads tracking and motion from it.

| Branch | §15.2 family | dmg | GP | deflect | tell | active | recovery | dist | angle | cd | wt |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `p1.bell_jaw_snap` | quick check | 15 | 18 | PG (Break 18) | 0.42 | 0.12 | **0.58** | 0–2.6 | ±45° | 1.6 | 30 |
| `p1.foreclaw_rake` | committed punishable | 22 | 28 | PG (Break 24) | 0.55 | 0.25 | **0.85** | 0–3.4 | ±70° | 2.0 | 28 |
| `p1.rake_bite_delay` | delayed rhythm | 22+15 | 28+18 | PG | 0.55 / 0.10 | 0.25 / 0.12 | **0.82** | 0–3.2 | ±60° | 5.0 | 16 |
| `p1.chain_pounce` | gap closer, heal punish | 28 | 42 | **none** | 0.74 | 0.44→0.56 | **1.15** | 4.5–11 | ±60° | 3.5 | 34 |
| `p1.dragging_circle` | anti-hugging, spatial | 12 | 16 | PG (Break 12) | 0.50 | 1.55 | **0.75** | 2.5–7 | any | 6.0 | 18 |
| `p1.collar_toll` | ranged / floor, anti-retreat | 18×2 | 24 | **none** | 0.62 | 0.06 ×2 | **1.20** | 3.5–12 | any | 7.0 | 20 |
| `p1.shoulder_rush` | anti-retreat, heal punish | 32 | 52 | **none** | 0.82 | 1.08 | **1.05** | 6–14 | ±35° | 6.5 | 12 |
| `p2.twin_pounce` | phase signature | 28×2 | 42 | **none** | 0.74 / 0.55 | 0.44→0.56 ×2 | **1.35** | 4–11 | ±60° | 8.0 | 22 |
| `p2.broken_toll` | ranged / floor, transformed | 18/12/18 | 24/10/24 | none / PG / none | 0.62 | 3 windows | **1.20** | 3.5–12 | any | 7.0 | 20 |
| `p2.chain_reversal` | movement, transformed | 12+12 | 16 | PG (Break 12) | 0.50 / 0.20 | 1.55 / 1.00 | **0.90** | 2.5–7 | any | 14.0 | 14 |
| `p2.first_toll_frenzy` | low-health culmination | 22/22/15/(32) | — | PG×3 / none | 0.55/0.40/0.28/0.82 | — | **1.60 or 1.45** | any | any | forced | 0 |

**Telegraphs** are authored as prose in the table (`TellReads`) so the art has something to be measured against, and each
is paired with a sound, a shape and, where undeflectable, the shared `floorcue.broken_ring` plus `AccessibilityTag.Undeflectable`
(§11.6 "must not rely on color alone"). The two-click collar cue is what distinguishes Rake–Bite Delay from Foreclaw Rake
at the tell, before the first paw moves (§16.5; A4 M5).

**Recoveries** are authored as prose too (`RecoveryReads`), in §15.6's own vocabulary — weapon embedded, body
overextension, reorientation step, broken stance. `Recovery_IsLongEnoughForThePunishItAdvertises` fails the build if a
branch advertises a punish class its recovery is too short to actually contain: Light needs ≥ 0.55 s, Medium ≥ 0.80 s,
Heavy ≥ 1.00 s, Major ≥ 1.40 s, measured against BALANCE §6's real weapon timings. **A punish window never ends before the
animation recovers, because the recovery is the longer of the two authored values everywhere they differ** — Chain Pounce
authors 1.15 s (the spec's miss value) for hit and miss alike, since erring long is always safe and erring short steals a
punish the player earned.

---

## 3. Tracking (§15.5), without a parallel API

The shared framework already implements the three stages; Morrowfang authors into them rather than around them.

| stage | where it lives | what Morrowfang authors |
|---|---|---|
| **Acquisition** | `BossState.Acquire`; `BossEncounter` turns at `BossMotor.TurnRateDegreesPerSecond × phase.AcquireTurnRateScale` | `MorrowfangDriver` sets the motor's rate to the branch's authored acquisition rate at Telegraph entry (180/160/200/150/140/120 °/s by attack) |
| **Commitment** | `BossState.Telegraph`; `BossEncounter` turns at a hard-coded `0.4 ×` that rate | nothing — authoring acquisition authors commitment at exactly 40%, A4 §6's ceiling, **by construction** |
| **Active** | `BossState.Attack`; `BossEncounter` locks facing at the first active tick and calls no `TurnToward` at all | early locks and the one authored steering window (below) |

Two refinements, both authored, both tested:

- **Early lock.** §16.5 locks the Chain Pounce's direction 0.15 s *before* launch, and §16.7 gives each Twin Pounce leap
  its own lock point. `MorrowfangDriver` calls `Motor.LockFacing(true)` one tick early (the driver runs in
  `SimulationPhase.Motors`, after `BossBrains`, so arming at T suppresses the encounter's turn from T+1) and samples the
  target **exactly once**, at the lock tick. Every later position is a function of that frozen sample and elapsed time.
  This is why "never unlimited homing root motion" is structural here rather than a promise:
  `Pounce_DoesNotHomeAfterItsTargetIsFrozen` (pure) and `Pounce_LandsWhereThePlayerWasAtTheLockTick` (PlayMode, real
  motor, player teleported 9 m after the lock) both fail if it ever stops being true.
- **The one authored steering window.** §16.5 says Shoulder Rush steers moderately during the first third of the run.
  Authored as a window *and* a hard total-degrees cap: 0.36 s at 120 °/s, capped at **25° total**, budgeted before each
  turn so the cap is never overshot and rewound. Every other attack's active correction is 0°, except Bell-Jaw Snap's 3°
  (A4). `ActiveCorrection_IsZeroExceptWhereTheSpecAuthorisesIt` enforces it.

**A4 §5.1 contradicts A4 §6 and the contract won.** A4's Bell-Jaw Snap row authors 180 °/s acquisition and 90 °/s
commitment — 50%, above A4 §6's own 40% ceiling and above the framework's fixed 0.4 factor. The contract wins: 180 °/s
acquisition gives 72 °/s commitment. Recorded here rather than silently followed.

---

## 4. Health and Break: the numbers, and how far the reasoning actually goes

### Health

**1,180 HP** — §16.4 and BALANCE §7 both say so, and it sits mid-band in §15.7's 1,050–1,250. Unchanged.
Phase floor **649** (55%). Culmination threshold **212** (18%).

The fight-length model (`MorrowfangTuning.ModelledClearSeconds`) derives the boss's attack cadence rather than guessing
it: the mean authored branch is ≈2.2 s of tell + active + recovery, plus the framework's 0.35 s minimum neutral gap and a
modelled 0.65 s of acquire/reposition ⇒ ≈2.9 s per attack ⇒ **≈20 attacks per minute**. A competent Vigil player
converting 45% of those recoveries, engaged 75% of the time, at 47 HP per window (vigil.light1 22 + light2 25):

- **modelled clean clear ≈ 223 s (3.7 min)** — inside §15.1's 2.5–4.5 min band;
- Phase One ≈ 100 s, Phase Two ≈ 123 s — both under §15.1's 2.5 min per phase;
- Grave Maul ≈ 204 s ⇒ **ratio 1.10**, inside §13.4's ~20% weapon parity target.

Asserted by `FightLength_LandsInTheSpecWindow`.

### Break

**255 threshold, 3.2 s recovery delay, 30/s recovery, 2.4 s punish window, head/shoulder 1.15× for the first 1.4 s** —
all §16.4/§16.8, all unchanged. What *is* mine: the stagger (0.6 s, forelegs buckle and the collar hits the floor before
the window opens), the get-up (0.9 s), and the **hurtbox Break multipliers**, which are the fight's Break design:

| hurtbox | zone | surface | health × | **Break ×** |
|---|---|---|---|---|
| collar | Shoulder | Brass | 1.00 | **1.45** |
| head | Head | Flesh | 1.00 | **1.25** |
| shoulder | Shoulder | Flesh | 1.00 | **1.20** |
| body | Body | Flesh | 1.00 | 1.00 |
| haunch | Leg | Flesh | 0.90 | 0.85 |
| foreleg ×2 | Leg | Iron | 0.90 | 0.90 |

Morrowfang gives its Break away at the head end — the end that bites. That is the whole statement, and
`Hurtboxes_MakeTheFrontTheBreakOpportunity` fails if the ordering ever inverts. The collar sits in `HurtZone.Shoulder`
specifically so §16.8's 1.15× riposte bonus reaches it, and in `SurfaceFamily.Brass` so the impact sound says what §11.6
says.

### The Break count: a bracket, not a number, and why

The Break model (`MorrowfangTuning.ModelledBreakCount`) drives the **shipping `BreakMeterModel`** tick by tick over a
described player timeline, with Break intake stopped for the stagger + riposte + get-up after each Break exactly as the
state machine stops it, over 21 timelines jittered ±25% (a phase-locked timeline gives a knife-edge answer; I checked, and
it flipped between 0 and 1 on a one-per-minute change in perfect guards).

Over a 223 s reference fight, **min / median / max Breaks**:

| player | conservative — punish windows + perfect guards only | aggressive — also uses Pommel Toll / Haft Check / the guard counters | §15.7 band |
|---|---|---|---|
| competent Vigil | 0 / 0 / 1 | 2 / 3 / 4 | 1–2 |
| Grave Maul specialist | 2 / 3 / 5 | 5 / 7 / 9 | 2–3 |
| ignores punish windows | 0 / 0 / 0 | 0 / 0 / 0 | 0–1 |

*(Figures printed by `Break_ModelBracketsTheSpecBands` into `TestResults/EditMode/20260906-195559.xml`; they are the
shipping model’s own output, not a hand calculation.)*

**The honest reading.** The answer swings by roughly 3× on one behavioural question: does the player use their weapon's
dedicated Break tools? §15.7's bands sit inside my bracket for the Vigil and at the very bottom of it for the Maul. A
model that moves that much is not a measurement, so the test asserts only what the model can actually decide:

1. a player ignoring punish windows never exceeds 1 Break, under **both** readings (robust — it is 0 everywhere);
2. the Maul out-Breaks the Vigil under **both** readings (its identity, BALANCE §6.5);
3. under the conservative reading — which is §15.7's own wording, "punish windows" and "precision" — the competent clear
   does not exceed 2 and the Maul reaches at least 2;
4. the competent clear never exceeds 4, or Break has stopped being a deliberate objective (§16.1) and started being
   something that happens to the player.

The real number needs a capture. **This is a concrete ask for the capture stage: measure Breaks per clear, per weapon.**

**A finding that came out of building the model, and is not mine to fix.** BALANCE §6.2–6.4 give *per-weapon* Break
values that already differ enormously (`maul.light1` 35 against `vigil.light1` 18), and §6.1 *additionally* applies a
1.32× weapon Break multiplier which `CombatResolver.RawBreak` really does multiply in
(`Scripts/Combat/CombatResolver.cs:555`). That looks like double counting. Measured: with the multiplier the conservative
Maul brackets 1/3/5 Breaks; without it, 0/0/1. §15.7 wants 2–3. Whether the multiplier is intended is B2's and root's
call, not mine, so nothing was tuned around it — see shared-contract request 3.

---

## 5. The arena and the camera

`Assets/Bellwrought/Scenes/Bosses/Morrowfang.unity`, generated by `[ContentGenerator(310)] MorrowfangArenaScene`. Built to
§16.3 as a readable diagram (§11.7), with nothing decorative and nothing tall inside the combat floor:

- 25 m circular stone court (radius 12.5), one flat collider on `ArenaSolid` — hit truth never touches PhysX (D-006);
- a **broken** cloister wall: 28 segments with deterministic gaps and uneven tops, plus the south entrance gap, so the
  perimeter reads as a boundary and not a cage; behind it an unbroken invisible barrier at the radius so a wall stagger
  and a dodge into the wall behave identically **including in the gaps** (§15.10's edge matrix);
- cracked inlay rings at **3, 6 and 9 m** — every seventh segment omitted so they read as old stone, not drawn circles —
  which are the player's distance reference and never a cue;
- one silent bell arch at visual north, with a `Bell_Crack_Phase2` child and a `ChainAnchor_Phase2` empty, both inactive,
  for presentation to reveal at the transition (§16.6 "both crack", "part remains fixed in the arch");
- shallow non-hazardous wax channels at the edge, sunk below the floor plane so nothing snags;
- one key light (soft shadows, low sun through a cloister) and a **disabled** amber directional fill named
  `FillLight_Phase2` for §16.6's lighting change;
- six authored URP Lit materials under `Art/Arenas/Morrowfang/`. **No URP default `Lit.mat` anywhere**: the generator
  counts every renderer, reports any that reference a package or built-in material, and returns without saving if any do
  — the same refusal `PracticeEffigyGenerator` makes.

**Camera.** The rig prefab is instantiated and the arena-relevant `CameraModeProfile`s (`FreeCombat`, `SoftLockCombat`,
`HardLockCombat`, `ArenaIntro`) have their zoom band set to §16.3's **15.5–18.5 m**, validated through the camera system's
own `IsWithinSpec`. `HardLockCombat` shipped at `zoomMax` 19 and is the one that actually changes. The chest/shoulder
target §16.3 asks for already comes from the boss side: `BossEncounter.LockPoint` publishes `chestHeight`, and
`BossDefinition.chestHeight` is **1.45 m** here.

---

## 6. Hooks the hub needs (the handshake, in full)

`MorrowfangArenaRoot` is the only object anything outside this fight talks to. It compiles inside a boss assembly that may
never reference Player, Input or Camera (SHARED_CONTRACTS §9), because everything crosses as Core or Contracts.

```
// entering and leaving
MorrowfangArenaRoot.EnterFromHub(IGameFlow flow)   // → flow.EnterArena(ScenePaths.Morrowfang)
MorrowfangArenaRoot.ExitToHub(IGameFlow flow)      // → flow.ReturnToHub()

// what the hub must call once the arena scene is ready
arenaRoot.Bind(SimulationDriver driver);           // binds the encounter + its motion driver, subscribes to boss state
arenaRoot.SetPlayer(IPlayerObservable player);     // Contracts; committed state only
arenaRoot.SetCamera(ICameraFrameQuery camera);     // Contracts; the safe-frame query
arenaRoot.RegisterWithSave(SaveService save);      // usually GameFlow.Current.Save
arenaRoot.SetAttemptStats(IMorrowfangAttemptStats) // OPTIONAL; supplies damage taken / phials / perfect guards
arenaRoot.BeginFight();                            // the south threshold trigger
arenaRoot.RetryAttempt(uint seed);                 // in place, no scene reload

// what the hub gets back
event Action<MorrowfangAttemptResult> AttemptFinished;   // once per attempt, at EncounterComplete
MorrowfangProgress.IsCleared(SaveData data)              // the door question, answered from the save alone
```

**The unlock contract, stated precisely so the hub agent can build against it:** a clear appends the boss id
`"morrowfang"` to `SaveData.bossesDefeated`, updates the matching `SaveData.BossRecord` (attempts, clears, best seconds /
damage / phials / Breaks / perfect guards, first-clear UTC), and records the highest phase reached in
`SaveData.phasesReached` so Practice can unlock Phase Two (§15.11). **It does not write `SaveData.doorsUnlocked`** — the
hub owns door ids and nothing here should invent one. Practice attempts record the phase reach and nothing else; they
never set a clear (§15.11).

`MorrowfangProgress` is the project's **first** `ISaveParticipant` implementation outside a test double.

**What the arena scene deliberately does not contain:** the player, the HUD, the input rig, the audio and VFX services,
and a second simulation driver. Bootstrap owns the driver and the flow; the hub owns the run. Building a second copy here
would fork scene flow.

---

## 7. Assumptions the art must meet (the rig and clip contract)

Placeholder geometry is authored to §16.2's required silhouette and §11.6's colour language so the art has a target and
the fight is walkable and capturable before the model exists. What the delivered asset must match:

- **Pivot and scale.** Boss local space, +Z forward, model at scale 1. Withers/chest centre at **Y 1.45 m** — this is
  `BossDefinition.chestHeight`, the lock-on point and the camera target (§16.3 "chest/shoulder center rather than head").
  If the model's shoulder is not at 1.45 m the camera frames the wrong mass.
- **Reach.** Snout at **Z +2.0 m** from the pivot (A4 §5); body radius **1.1 m** (the motor's arena clamp).
- **Hurtbox capsules.** The seven capsules in `MorrowfangTuning.Hurtboxes()` are authored in that space and are what the
  resolver hits until per-clip `HurtboxTrack`s are baked. `head` reaches Z 1.55–2.05, `collar` Z 1.05–1.45 at Y 1.08.
- **Silhouette (§16.2, all required).** Long forequarters; low rear body; oversized jaw (larger than the skull, so the
  silhouette reads "bite" first); **one** broken ear (the asymmetry is the read at distance); heavy collar hanging beneath
  the throat; loose chain trailing from the collar to the floor; bell clapper visible inside the cracked metal; **amber
  light only within the collar fracture, never through the animal**; paws large enough to communicate traction and weight.
- **Materials (§11.6 old brass and sickly amber).** Five: `m_morrowfang_{hide,iron,brass,amber,chain}`. Hide is the
  darkest surface in the arena (Y ≈ 0.052) so the brass collar (Y ≈ 0.328) carries the accent contrast; amber is the only
  emissive surface, HDR (2.60, 1.15, 0.28), above D-016's 1.2 bloom threshold.
- **Sockets** (empties in the prefab, to be deform bones on the rig): `socket_jaw`, `socket_collar`, `socket_chain_end`,
  `socket_paw_l`, `socket_paw_r`.
- **Clip names.** `MorrowfangDataGenerator.ClipNameFor` is the authority: `morrowfang_<attack leaf>`, so
  `morrowfang.p1.bell_jaw_snap` → **`morrowfang_bell_jaw_snap`**. All twenty names are in
  `Data/Bosses/Morrowfang/morrowfang-attacks.json` under `clip`. Per SHARED_CONTRACTS §13, `morrowfang_chain_pounce` also
  needs its `_miss` variant.
- **Root motion is discarded.** Displacement is authored (`MorrowfangMotion`) and applied by the motor. Clips must be
  in-place or have their Root XZ zeroed by the exporter (SHARED_CONTRACTS §13 already requires this).

---

## 8. The inherited defects (R-028, R-029), and what was NOT done about them

The brief is explicit and it was followed: **nothing in Morrowfang's tuning compensates for either defect.**

- **R-028** (light attacks register damage 13–35 ticks after the blade is already touching): the boss's hurtbox capsules
  are authored to the *body*, at the sizes a hound that shape actually has, and the punish windows are authored to
  BALANCE §6's *nominal* weapon timings. They are not padded to cover a 0.2–0.6 s registration lag. If the lag is still
  there when Morrowfang is captured, punish windows will feel roughly a fifth of a second shorter than they are, and the
  fix is R-028, not a longer recovery here.
- **R-029** (the glaive's clips hold it near-vertical so its Blade band is unreachable): `ContactBandRule` is left
  `Uniform` on every Morrowfang attack. No band scaling anywhere flatters the glaive's shaft contact, and no hurtbox was
  widened or raised to catch a near-vertical weapon. Until R-029 is fixed, glaive clears of Morrowfang will land on the
  shaft at 0.8× and read as ~10% slower than the model says; that is R-029's distortion of the evidence, not a reason to
  retune the boss.

**Where the defects distort my own evidence.** Every damage-side number in §4 above is a *model* over BALANCE's nominal
values. The moment a real capture exists, both defects will make measured clear times longer and measured Break counts
lower than modelled — in particular the weapon-parity ratio (modelled 1.10) cannot be trusted for the glaive at all while
R-029 stands.

---

## 9. Two things the framework asked for that could not honestly be delivered yet

**Boss `AttackDefinition` assets are not generated.** Two blockers, neither mine:

1. `AttackValidator.IdPattern` is `^[a-z]+\.[a-z0-9]+(\.[a-z0-9]+)*$` — **no underscores** — while `IdRules` (Bosses)
   explicitly allows them, its own doc comment cites `morrowfang.p1.bell_jaw_snap` as valid, and the spec and BALANCE §7.1
   author every Morrowfang id in snake_case. Generating the assets now would produce twenty rows that all fail V-18.
2. V-7 requires a `HitShapeTrack` for any attack with active windows, and Morrowfang has no clips to bake from yet.

So the generator writes **`Data/Bosses/Morrowfang/morrowfang-attacks.json`** instead: all twenty rows, complete and
exact, in the `CatalogFile` schema `AttackDefinition.Apply` consumes, with a `ctx.Warn` naming both blockers. It becomes
a two-line change to `MorrowfangDataGenerator.WriteAttackCatalog` the moment either lifts. **Until then Morrowfang deals
no damage at runtime**, because the resolver resolves damage from a registered `AttackDefinition` by id hash. The brain,
the timings, the tracking, the motion, the phases, the health and the Break all work; the damage numbers are authored and
validated but not yet wired.

---

## Result
**Partial.** The brain, the complete attack set, the tracking and motion, the phase logic, the health and Break tuning,
the arena, the camera profile and the hub hooks are built, compile 0/0 with `-WarnAsError`, and are covered by 24
EditMode and 9 PlayMode tests. Two things are not done and are not stubs: boss `AttackDefinition` assets (blocked on the
id regex and on clips that do not exist), and any claim about how the fight *plays* (blocked on a capture).

## Work completed
- Two-phase Morrowfang brain on the shared boss framework — eleven branches, seventeen attack steps, the complete §15.3
  telegraph specification per step, authored as one table that the generator, the runtime and the tests all read.
- Phase Two that adds Twin Pounce, Broken Toll (replacing Collar Toll), Chain Reversal and the First Toll Frenzy
  culmination, and changes only *facing* speed — §1 above says exactly what changes and why.
- Three-stage tracking mapped onto the framework's own states with no parallel API: acquisition rate authored per branch,
  commitment derived at exactly 40% by the framework's own factor, active correction 0° everywhere except the one attack
  §16.5 authorises (capped at 25° total), and a target frozen once at the lock tick.
- Per-attack motion profiles (lunge, pounce, rush, arc, retreat) applied through `BossMotor.Displace`, with the ≤0.5 m
  post-contact slide clamp and wall contact turning into `Stagger(Impact)`.
- Health 1,180 / Break 255 with a fight-length model and a Break model that drive the shipping `BreakMeterModel`; numbers
  and their limits in §4.
- Generated content: boss/phase/branch data assets, the boss attack catalog JSON, the boss prefab (placeholder geometry
  to §16.2's silhouette on five authored materials), and the Courtyard of the First Toll arena scene with its camera
  profile.
- `GameFlow` entry/exit and the first `ISaveParticipant` in the project, so a clear reaches `SaveData.bossesDefeated`.

## Files changed
```
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Bellwrought.Bosses.Morrowfang.asmdef
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangIds.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangTracking.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangMotion.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangAttackTable.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangTuning.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangDataBuilder.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangDriver.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangAnchors.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangArenaRoot.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangProgress.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/Bellwrought.Bosses.Morrowfang.Editor.asmdef
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/MorrowfangEditorPaths.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/MorrowfangDataGenerator.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/MorrowfangPrefabGenerator.cs
new  Assets/Bellwrought/Scripts/Bosses/Morrowfang/Editor/MorrowfangArenaSceneGenerator.cs
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/Bellwrought.Tests.EditMode.Bosses.Morrowfang.asmdef
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangAttackDataTests.cs
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangTrackingAndMotionTests.cs
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangPhaseAndTuningTests.cs
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangBrainTests.cs
new  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangFrameworkBlockerTests.cs
new  Assets/Bellwrought/Tests/PlayMode/Bosses/Morrowfang/Bellwrought.Tests.PlayMode.Bosses.Morrowfang.asmdef
new  Assets/Bellwrought/Tests/PlayMode/Bosses/Morrowfang/MorrowfangFightLoopTests.cs
new  Docs/WaveC/C2_morrowfang_report.md
```
Generated by the content generators (paths, not hand-authored): `Data/Bosses/Morrowfang/**`,
`Prefabs/Bosses/Morrowfang/**`, `Art/Arenas/Morrowfang/**`, `Scenes/Bosses/Morrowfang.unity`.
**No file outside `Scripts/Bosses/Morrowfang/**`, `Tests/*/Bosses/Morrowfang/**` and `Docs/WaveC/` was modified.**

## Commands run
```
Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses.Morrowfang            -OutDir …\Logs\offline\c2 -WarnAsError   — exit 0
Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses.Morrowfang.Editor     -OutDir …\Logs\offline\c2 -WarnAsError   — exit 0
Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Bosses.Morrowfang -OutDir …\c2 -WarnAsError            — exit 0
Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses.Morrowfang -OutDir …\c2 -WarnAsError            — exit 0
Tools\compile_offline.ps1 -Assembly All                                      -OutDir …\Logs\offline\c2 -WarnAsError   — exit 0, 41 assemblies, 0 errors 0 warnings
Tools\regenerate_unity_content.ps1 -Only MorrowfangData       -ReportPath …\c2\content-morrowfang-data.json    — 15 assets; 1 error (the framework blocker), 2 warnings (the documented AttackDefinition blockers)
Tools\regenerate_unity_content.ps1 -Only MorrowfangPrefab     -ReportPath …\c2\content-morrowfang-prefab.json  — generator ok, 6 items, 0 errors 0 warnings (wrapper exit 1 on another agent's in-flight Hub compile error, since fixed)
Tools\regenerate_unity_content.ps1 -Only MorrowfangArenaScene -ReportPath …\c2\content-morrowfang-scene.json   — exit 0, 9 items, 0 errors 0 warnings
Tools\run_editmode_tests.ps1 -Assembly Bellwrought.Tests.EditMode.Bosses.Morrowfang                            — exit 0, 39/39 passed
Tools\run_editmode_tests.ps1 -Assembly "Bellwrought.Tests.EditMode;Bellwrought.Tests.EditMode.Bosses"          — 127/128 (the one failure is Bellwrought.Hub, another agent's new assembly)
Tools\run_playmode_tests.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses.Morrowfang -NoGraphics                — Unity exit 0; 9 tests, 0 passed, 0 failed, 9 IGNORED on the framework blocker
```
All invoked as `powershell -NoProfile -ExecutionPolicy Bypass -File …`. Unity was contended with another agent all
session; every run waited for `Temp\UnityLockfile` to clear on its own and no run was forced.

## Evidence

| what it proves | artifact |
|---|---|
| every assembly compiles clean, warnings as errors | `Logs/offline/c2/*_compile.log` — 41 assemblies, **0 errors 0 warnings**, including `Bellwrought.Bosses.Morrowfang`, `Bellwrought.Bosses.Morrowfang.Editor` and both test assemblies |
| Morrowfang data generated | `Logs/offline/c2/content-morrowfang-data.json` — 15 assets: 11 branches, 2 phases, the boss (1180 HP, Break 255, 7 hurtboxes), and 20 attack rows in `morrowfang-attacks.json` |
| boss prefab generated | `Logs/offline/c2/content-morrowfang-prefab.json` — `Morrowfang.prefab`, **47 renderers on 5 authored materials**, 7 hurtbox marker pairs, `BossEncounter` + `MorrowfangDriver`, 0 errors 0 warnings |
| arena scene generated | `Logs/offline/c2/content-morrowfang-scene.json` — `Scenes/Bosses/Morrowfang.unity`: 25 m court, 28-segment broken cloister, bell arch at north, inlay rings at 3/6/9 m, **247 renderers on 6 authored materials**, camera zoom band 15.5–18.5 m applied to `HardLockCombat`, 0 errors 0 warnings |
| no URP default `Lit.mat` anywhere | both generators run `ReportDefaultMaterials` over every renderer and return **without saving** if any references a package or built-in material; both reports show 0 errors |
| the attack data, tracking, motion, phase logic and tuning | `TestResults/EditMode/20260906-195559.xml` — **39/39 passed** |
| my two new asmdefs obey SHARED_CONTRACTS §9 | `TestResults/EditMode/20260906-195928.xml` — `Assemblies_NoForbiddenReferences` accepts `Bellwrought.Bosses.Morrowfang` (per-boss) and `Bellwrought.Bosses.Morrowfang.Editor` (domain editor); its one failure names `Bellwrought.Hub`, not mine |
| the Break model's actual output | printed into `TestResults/EditMode/20260906-195559.xml` by `Break_ModelBracketsTheSpecBands` (the table in §4) |
| the fight loop | `TestResults/PlayMode/20260906-195807.xml` — **9 tests, all IGNORED**, each naming the framework blocker and its fix. **Nothing about the fight loop is verified.** |

### The 39 EditMode tests, and what each proves

`MorrowfangAttackDataTests` (8) — every §16.5/§16.7 attack is present and nothing else is; the §15.2 families Morrowfang
claims are all covered; every §15.3 field is authored (ids, bands, cooldown, cue, tell prose, recovery prose,
accessibility cue, a perfect-guard Break on every deflectable step and none on any undeflectable one); every recovery is
long enough for the punish class it advertises; damage, guard pressure, deflectability and recovery match BALANCE §7.1;
the 0.34 s rake–bite pause and the 0.52 s / 0.60 s ring gaps are exact; undeflectable melee uses the shared broken-ring
cue; projectiles peak at 12 against a cap of 90; no branch runs longer than a readable commitment.

`MorrowfangTrackingAndMotionTests` (8) — commitment never exceeds 40% of acquisition on any step; the framework's turn
factor and A4's ceiling are the same number; both pounces lock 0.15 s before launch; active correction is 0° everywhere
except the one attack §16.5 authorises, capped at 25°; a leap does not move when its target does; a landing is clamped
inside the arena; post-contact slide never exceeds 0.5 m; every motion curve is monotone and saturates; only sweep
attacks rotate around the body and the Phase One arc is inside 180–270°; the chain reversal actually reverses, after a
visible check.

`MorrowfangPhaseAndTuningTests` (10) — Phase Two adds exactly the four §16.7 branches and retires Collar Toll; nothing
Phase One taught is sped up; the only faster thing is facing, and Twin Pounce is a longer commitment than Chain Pounce;
the twin-pounce → rush chain is forbidden from both ends; the culmination is forced once, is four steps, has a
conditional rush and still ends open if the rush is skipped; health is in the §15.7 band and matches the ledger; the
modelled clear is in §15.1's window, neither phase exceeds 2.5 min, and the weapon ratio is inside §13.4's 20%; the Break
model brackets the §15.7 bands; the Break profile matches §16.4/§16.8 and BALANCE §4; the hurtboxes make the front the
Break opportunity; no authored sequence is a full-health kill.

`MorrowfangBrainTests` (6) — the generated data passes every framework rule except the blocker; 10,000 selections never
repeat the circle or rake groups and never chain twin pounce into shoulder rush; the same seed gives the same fight and a
different seed does not; `Select` takes exactly one draw and it is the next draw of the stream; the culmination fires
below 18% and exactly once; heal punish is eligible only after the drink animation has visibly begun, never on the first
heal, and closes with the animation; `SelectionSnapshot` carries no input types.

`MorrowfangFrameworkBlockerTests` (2) — pins the `BossDefinition.cs:97` defect (it fails the moment the defect is fixed,
which is the signal to delete the file); proves the Morrowfang data has no problem *except* that one.

### The 9 PlayMode tests (written, compiling, BLOCKED)

`Fight_RunsTheWholeLifecycleAndSelectsSeveralAttacks`, `Branch_StaysFrozenWhileThePlayerThrashes`,
`EveryAuthoredAttackIsForceable`, `PhaseTransition_FloorsHealthAndPlaysExactlyOnce`,
`Death_HappensOnceAndOnlyInTheLastPhase`, `Pounce_LandsWhereThePlayerWasAtTheLockTick`,
`Pounce_SlidesNoFurtherThanHalfAMetreAfterContact`, `Retry_ResetsTheEncounterInPlace`,
`Clear_ReachesTheSaveSoTheHubCanUnlock`.

They drive a real `SimulationDriver`, a real `BossEncounter`, the real `MorrowfangDriver` and a scripted
`IPlayerObservable`. All nine ignore themselves in `SetUp` with the blocker's message and its one-line fix. **They will
run the moment `BossDefinition.cs:97` is fixed, and until then nothing they assert is verified.**

## Remaining risks

1. **P0 — no boss can be instantiated.** `BossDefinition.cs:97` requires `IdRules.IsValidId(bossId)` (which needs at
   least one dot) AND `bossId.IndexOf('.') < 0` (which forbids one). No `bossId` can satisfy both, so `ToRuntime` returns
   null for every boss and `BossEncounter.EnsureBuilt` refuses to build. Morrowfang is the project's first
   `BossDefinition`, so nothing had exercised it. **This blocks the fight at runtime and all 9 PlayMode tests.** One-line
   fix in request 1. Not fixed here because `Scripts/Bosses/**` framework files are outside this agent's ownership.
2. **P1 — Morrowfang deals no damage yet.** Boss `AttackDefinition` assets are not generated (§9): the Combat id regex
   rejects snake_case boss ids, and V-7 needs baked hit shapes from clips that do not exist. The numbers are authored,
   tested and written to `morrowfang-attacks.json`; they are not yet wired to the resolver.
3. **P1 — the Break count is modelled, not measured.** §4 gives a bracket, not a number, and its two ends differ by ~3×.
   Nothing here should be treated as the answer to §15.7 until a capture measures Breaks per clear, per weapon.
4. **P1 — R-028 and R-029 will distort the first capture.** Punish windows will feel ~0.2–0.6 s shorter than authored
   while R-028 stands; glaive clears will read ~10% slower while R-029 stands. Nothing was padded to hide either.
5. **P2 — the Collar Toll ring gap is 0.52 s against 0.48 s of post-hit protection.** Spec-authored (§16.5), so it was
   not changed, but it leaves 0.04 s in which ring 2 can hit a player ring 1 already hit, at the same radius (A4 M4).
   Worth a blind-test question before it is assumed fine.
6. **P2 — the pounce's flight is fixed at 0.44 s, not 0.34–0.48 s by distance** (§2 explains why: the landing damage
   event has to be the touchdown). Speed varies 10.2–25.0 m/s instead. Needs an animation review once clips exist.
7. **P2 — the Dragging Circle arc (1.55 s) and the Shoulder Rush run (1.077 s) are fixed durations** for the same
   reason; §16.5 authors 1.35–1.75 s for the arc and the mid value is used.
8. **P2 — the camera work is minimal.** Only the zoom band was narrowed, and only `HardLockCombat` actually needed it.
   §16.3's "floor remains visible under pounces" and "target retained through short cross-screen passes" are camera
   behaviours that need a capture to judge, and the camera domain is another agent's.
9. **P2 — the phase-transition presentation is staged but not driven.** The scene carries a disabled `Bell_Crack_Phase2`,
   a `ChainAnchor_Phase2` and a disabled amber `FillLight_Phase2`; nothing enables them, because presentation is another
   agent's. §16.6's retreat-to-the-arch movement is likewise not authored as a transition sequence.
10. **P2 — every damage-side number is a model.** The fight-length and weapon-parity figures come from BALANCE's nominal
    values, not from play. The models are in code and can be argued with; they are not evidence of how the fight feels.
11. **P3 — the §15.10 arena-edge matrix is not run.** The unbroken barrier and the landing clamp are built for it and the
    pure clamp is unit-tested, but the ten-case matrix needs the PlayMode blocker lifted first.

## Shared-contract change requested

1. **(P0, blocks everything) `Assets/Bellwrought/Scripts/Bosses/BossDefinition.cs` line 97.** Replace

   `if (!IdRules.IsValidId(bossId) || bossId.IndexOf('.') >= 0) problems.Add(n + ": bossId must be a single lowercase token (morrowfang)");`

   with

   `if (bossId.IndexOf('.') >= 0 || !IdRules.IsValidId(bossId + ".x")) problems.Add(n + ": bossId must be a single lowercase token (morrowfang)");`

   `IdRules.IsValidId` ends `return segments >= 1`, so it can never accept a dotless token; appending a throwaway segment
   applies the same character rules to the single token. Verified against `morrowfang` (accept) and `Morrowfang`, `""`,
   `morrow fang`, `morrow_fang`, `morrowfang.hound` (all reject). Alternatively add `IdRules.IsSingleToken(string)` and
   call that. After the fix, delete `Tests/EditMode/Bosses/Morrowfang/MorrowfangFrameworkBlockerTests.cs` and change the
   Morrowfang fixtures back to `BossDefinition.ToRuntime`.

2. **(P1) `Scripts/Combat/AttackValidator.cs` line 11 — the id regex rejects every boss attack id.** `IdPattern` is
   `^[a-z]+\.[a-z0-9]+(\.[a-z0-9]+)*$` while `Bosses/IdRules` allows underscores, its own doc comment cites
   `morrowfang.p1.bell_jaw_snap`, and the spec and BALANCE §7.1 author every boss attack id in snake_case. Requested:
   `^[a-z]+\.[a-z0-9_]+(\.[a-z0-9_]+)*$`, with the same wording in SHARED_CONTRACTS §4. Until then boss
   `AttackDefinition` assets cannot be generated without twenty V-18 failures.

3. **(P1) `BranchDefinition.Validate` should require the shared undeflectable cue on the STEP, not the branch.** Today an
   undeflectable step forces `cueId == floorcue.broken_ring` and `AccessibilityTag.Undeflectable` on the whole branch.
   `first_toll_frenzy` is three deflectable steps followed by one undeflectable one, so its *branch* tell now carries an
   undeflectable cue that is a lie for the first three beats. Requested: a per-step `cueId` / `accessibilityTag` on
   `BranchStep`, validated per step, so a mixed-deflectability sequence can cue honestly.

4. **(P1, a question for B2/root, not yet a change) the weapon Break multiplier may be double-counted.** BALANCE §6.2–6.4
   give per-weapon Break values that already differ by ~2× (`maul.light1` 35 vs `vigil.light1` 18), and §6.1
   *additionally* applies a 1.32× multiplier that `CombatResolver.RawBreak` really does multiply in
   (`Scripts/Combat/CombatResolver.cs:555`). Measured on the model in §4: with the multiplier a conservative Maul
   specialist brackets 1/3/5 Breaks; without it, 0/0/1; §15.7 wants 2–3. Please confirm the intent before anyone tunes a
   boss around it.

5. **(P2) `BossStateMachine` takes a single `IBossStateListener`, and `BossEncounter` occupies it.** Per-boss code has to
   poll the machine for step transitions instead of being told. `MorrowfangDriver` polls `CurrentStepIndex` and
   reconstructs step start ticks, which works but re-derives timing the machine already holds. Requested: a second
   listener slot, or `CurrentStepStartTick` / `CurrentStepBodyStartTick` as public read-only properties.

6. **(P2) `BranchStep` has one recovery, so an attack cannot recover differently on hit and on miss.** §16.5 authors
   Chain Pounce as 1.15 s on a miss and A4 as 0.85 s on a hit; the longer value is authored for both here, which is safe
   but costs the fight a beat of pace on every connected pounce. Requested: an optional `recoveryOnHitSeconds`.

7. **(P2) `BossMotor.TurnRateDegreesPerSecond` is the only turn-rate knob and is shared across states.** Morrowfang sets
   it per branch at Telegraph entry and restores 180 °/s between branches, which is workable but means neutral turning
   briefly inherits the last attack's rate if a branch is cancelled outside the normal path. Requested: separate
   acquisition and commitment rates on the motor, or a `BossMotor.ResetTurnRate()`.

8. **(P2) `Docs/BALANCE.md` §7.1 change-log rows.** `rake_bite_delay`'s recovery column is `—` and A4 §5.1 authored
   0.72 s; it is authored here as **0.82 s**, because 0.72 s does not fit the Medium punish the branch advertises (a
   Vigil light chain opener needs 0.80 s). `first_toll_frenzy`'s rush step recovers in **1.45 s** rather than a plain
   rush's 1.05 s, because §16.7 calls the sequence "highly punishable at the end" and 1.05 s does not fit a Major punish.
   Both were caught by `Recovery_IsLongEnoughForThePunishItAdvertises`. Requested: §9 rows recording them.


---

# C2 — Wave C follow-up: the fight runs, and what running it revealed

*(Appended after root fixed the two blockers. The nine PlayMode tests ran for the first time; three failed. This section
answers the question root asked first — defect or harness gap — before anything was changed.)*

## 10. The answer: a P0 defect in the fight, plus one genuine harness gap, and they are separable

**It is a defect.** Not a range band the harness forgot, not a missing bind. The evidence is a read-only instrumentation
pass over the same live objects the failing tests drive (a temporary `Diag` fixture, since deleted; output preserved in
`TestResults/PlayMode/20260906-203914.xml`):

- After 20 s of a live Phase One fight the boss had reached exactly three states: `Intro`, `Acquire`, `Reposition`.
  Never `Telegraph`.
- It had made **949 selection decisions**, every one of them `SelectionReason.Reposition` with `candidateCount = 0`.
- The per-branch verdict from the last decision (`BossStateMachine.LastReject`) was **`NotInPhasePool` for ten of the
  eleven branches** — that is the *fill value* `BossBrain.Select` writes before it evaluates anything, so those ten
  branches were never examined at all. The eleventh, `chain_pounce`, was `Distance`.
- The audit log's own numbers at those decisions: `dist=3.97..4.03`, `ang=-0.6`, `cands=0`, tick after tick.

### The mechanism, and why the real game hits it too

`BossBrain.Select` rule 3 is the anti-idle hard stop. When neutral time exceeds `maxNeutralSeconds × AntiIdleHardStopFactor`
it considers the phase's idle breaker **and nothing else** — and if the idle breaker fails its hard filter it returned
`Reposition` instead of falling through to the pool. Three facts turn that into a permanent deadlock for Morrowfang:

1. **The intro spends the neutral budget before the fight starts.** `FillHistory` measures `NeutralSeconds` from
   `_phaseEnteredTick`, which is set at `Reset` — so it counts `Dormant` and `Intro`. Morrowfang's intro is 4.0 s; the
   hard stop trips at 2.6 × 1.5 = **3.9 s**. The boss is therefore *already past the hard stop on its very first
   decision*, before the player has done anything.
2. **Phase One's idle breaker is Chain Pounce, band 4.5–11.0 m.**
3. **`RepositionGoal.Approach` parks the boss at `BossMotor.PreferredBandMax` = 4.0 m** and never backs off. 4.0 < 4.5.

So the boss walks to a distance at which the only branch it is willing to consider is out of band, and stays there for
the rest of the fight. Nothing the real game supplies changes this. The `FakePlayer` exposes committed state only, which
is exactly what `BossPerception` is allowed to read. The one thing the real game adds that the harness does not is an
`ICameraFrameQuery`, and every Morrowfang branch sets `requiresBossInSafeFrame` — a real camera can only produce *more*
`CameraVisibility` rejections, never fewer. **The harness is strictly more permissive than the game.**

### Why the EditMode brain tests passed anyway

`MorrowfangBrainTests.RunSelections` builds snapshots from `SelectionSnapshot.Builder.Neutral`, whose `NeutralSeconds`
is 0. The hard stop can never engage there. 10,000 selections proved the anti-repeat rules and proved nothing about the
state the live encounter is in from its first tick. That is the gap between a pure-function test and a fight, and it is
the reason the PlayMode tests were worth writing.

### Why Phase Two looked healthy

`PhaseTransition_FloorsHealthAndPlaysExactlyOnce` passed throughout, including its "Phase Two produced more than two
attacks in a minute" assertion. The transition calls `EnterPhase`, which re-stamps `_phaseEnteredTick`, so Phase Two
gets a fresh sub-hard-stop window, attacks inside it, sets `_lastAttackEndedTick`, and never idles long enough again.
Phase Two has the identical defect; it was simply never left idle at a bad distance.

## 11. The three fixes

### 11.1 P0 — the anti-idle hard stop no longer vetoes the pool (`BossBrain.cs`, shared)

When the idle breaker **passes** its hard filter it is still forced, unchanged. When it **fails**, `Select` now falls
through to rule 4 instead of returning `Reposition`. `idle` is still true there, so `GapCloser`/`RangedPressure` keep the
anti-idle weight bonus and the relaxed cooldown; if the pool is empty too, rule 4's own `candidates == 0` path
repositions exactly as before. The behaviour change is confined to the case that was a deadlock.

Pinned by `MorrowfangBrainTests.AntiIdle_FallsThroughToThePoolWhenTheIdleBreakerIsOutOfBand`, which drives the brain at
4.0 m with `NeutralSeconds` above the hard stop and asserts the idle breaker is tried first and refused on `Distance`,
that a branch is nonetheless selected, and that `dragging_circle` and `collar_toll` are candidates — plus that at 6.0 m
the breaker still wins outright, so the forcing behaviour is intact.

### 11.2 P0 for QA — `ForceAttack` could never force a culmination (`BossBrain.cs`, shared)

`CheckForced` ran `HardFilter`, whose first line rejects any culmination (`RejectReason.CulminationSpent`) so culminations
stay out of the roulette. That rule is a *weighting* rule, not a safety filter, and applying it to a forced attack meant
`IBossEncounter.ForceAttack("morrowfang.p2.first_toll_frenzy")` could never produce anything — Practice cannot drill the
First Toll Frenzy. The diagnostic showed it in band (1.36–4.30 m against a 0–14 m band), at 0°, off cooldown, with no
projectiles, and still never telegraphed. `HardFilter` now takes `allowCulmination`; only `CheckForced` passes `true`.

Pinned by `MorrowfangBrainTests.Culmination_CanBeForcedByPractice`, which also asserts the genuine filters still bite on
a forced culmination (`CameraVisibility` off-frame, `Distance` at 40 m) and that `Select` still refuses to weight it.

### 11.3 The harness gap, which was real and separate

`EveryAuthoredAttackIsForceable` placed the player at a **world-space** point as though the boss were still at the
origin. It is not: the test let the boss fight autonomously through a 4 s pre-roll first. Measured at the moment
`ForceAttack` was called:

| row | intended distance | actual distance | boss position |
|---|---|---|---|
| `shoulder_rush` | 10.00 m (band 6–14) | **2.07 m** | (0, 0, 7.93) |
| `twin_pounce` | 7.50 m (band 4–11) | **2.50 m** | (0, 0, 10.00) |
| `broken_toll` | 7.75 m (band 3.5–12) | **0.07 m** | (0, 0, 7.68) |
| `bell_jaw_snap` | 1.30 m (band 0–2.6) | 3.99–7.21 m | (−2.47, 0, −5.47) |

Three of those were out of band because the test's own arithmetic was wrong; `bell_jaw_snap` additionally could never be
reached, because `Approach` stops at 4.0 m and the branch's band ends at 2.6 m. The pre-roll also left the previous row's
cooldown and anti-repeat state on the machine, and a pending force can never clear them — `Decide` short-circuits on the
forced index, so `LastBranchIndex` is frozen for as long as the force is pending.

Fixed by driving the path `ForceAttack` actually belongs to: `SuppressAutonomy(true)` (the `IPracticeScenario` path), and
the player placed relative to `Motor.Position` along `Motor.Forward`. Every hard safety filter the forced path owes is
still enforced by `CheckForced` — band, angle, runway, frame, token, projectile budget; only the pacing rules a force is
allowed to defer are taken out of the way. Live-fight variety is proved by `Fight_RunsTheWholeLifecycle` instead.

The same treatment was needed by the two pounce tests **after** the brain fix, and this is worth stating plainly: they
had been passing only because the boss was deadlocked and therefore stood still. With the fight running, a forced
gap-closer against a stationary player walks itself out of its own band — `Approach` closes to 4.0 m and Chain Pounce
needs 4.5 m. That is a third framework gap (see request 3 below); until it is fixed, forcing a gap-closer needs either a
moving player or Practice's autonomy suppression, which is what those tests now use, with the reason written into the
fixture.

## 12. Break count per weapon: measured where it could be measured

The live loop replaced two inputs the model previously had to *describe*. 180 s per phase, player circling 2.2–6.8 m,
real `SimulationDriver` / `BossEncounter` / `MorrowfangDriver` (`TestResults/PlayMode/20260906-205046.xml`):

| measurement | Phase One | Phase Two | what the model had assumed |
|---|---|---|---|
| attacks frozen per minute | **21.0** | **18.3** | 20 — **confirmed** |
| recoveries offered | 62 | 54 | — |
| mean recovery length | **1.00 s** | **1.05 s** | 1.5 s (Vigil) / 1.9 s (Maul) — **refuted** |
| recoveries ≥ 1.5 s | **0 of 62** | **0 of 54** | — |
| share of fight with a live hitbox | 22.6 % | 22.5 % | — |
| distinct branches used | 7 of 7 | 9 of 10 | — |

The longest recovery any non-culmination branch *authors* is 1.35 s (Twin Pounce, §16.7), so the measurement is a
property of the data, not of one run — `Punish_WindowsAreShorterThanTheModelAssumed` re-derives it from the attack table
and fails if a recovery, or a model's assumed window, ever drifts past it.

**What that does to the answer.** A punish window is one second. A Vigil `light1+light2` chain lands both hits by 0.88 s
and fits; a Maul chain's second hit lands at 0.83–1.19 s and needs a recovery of about 1.20 s, which **exactly one Phase
One branch offers** (Collar Toll) — 27 % of Phase One's attacks by measured use, 31 % of Phase Two's. The model's Maul
conversion of 0.36 was above its own ceiling and is now 0.29.

Re-running the shipping `BreakMeterModel` over a 223 s fight, 21 jittered seeds, min/median/max:

| player | punish windows + perfect guards only | also uses the weapon's Break tools | §15.7 band |
|---|---|---|---|
| competent Vigil | **0 / 0 / 0** | **1 / 2 / 3** | 1–2 |
| Grave Maul specialist | **0 / 0 / 1** | **3 / 5 / 6** | 2–3 |
| ignores punish windows | 0 / 0 / 0 | 0 / 0 / 0 | 0–1 |

**The bracket did not just narrow, it moved.** The conservative reading — the one §15.7's own wording suggested, "punish
windows" and "precision" — is now *falsified*: a light chain landed in a 1 s window cannot outrun a 255 meter draining
at 30/s, and produces zero Breaks for every archetype. **Break in this fight is bought with Answering Edge, Pommel Toll,
Coffin Swing and Haft Check, not by punishing recoveries.** That is a design statement the fight now makes whether or not
anyone intended it, and it is the thing to check first in a capture.

Under the only reading that reaches §15.7 at all, the Vigil lands exactly in its 1–2 band. The Maul does not.

## 13. The Maul's Break multiplier: the double count, with a number

I still cannot decide this — the weapon tables are B2's and §6.1 is root's — but the consequence is now measurable
rather than arguable. Same model, same fight, same seeds:

| aggressive Grave Maul | min / median / max | §15.7 band 2–3 |
|---|---|---|
| **with** the 1.32× §6.1 multiplier (as shipped) | **3 / 5 / 6** | ~2× over |
| **without** it | **0 / 1 / 2** | ~2× under |

So removing the multiplier is **not** the fix either: the band sits between the two readings. Whatever is double-counted,
the honest landing is somewhere near a 1.15× multiplier, or a Break-tool cadence between the 1.5/min the model assumes
and roughly 3/min — and that is a decision for B2 and root with a capture, not an inference. Nothing here was tuned
around it; the counterfactual is printed by `Break_ModelBracketsTheSpecBands` on every run so the number is never stale.

## 14. The undeflectable cue, per step (the one shared-framework fix root granted)

I still believe it was right, and the data proves the case. Two Morrowfang branches mix deflectability:

- **`first_toll_frenzy`** — three `PerfectGuard` steps (rake, opposite rake, delayed bite) then one `None` step (the
  rush). The old rule made *any* undeflectable step force `floorcue.broken_ring` + `AccessibilityTag.Undeflectable` onto
  the whole branch, so the culmination's telegraph told the player not to guard the three steps that are the
  culmination's own Break opportunity (§16.5 rake = 24 Break on a perfect guard). The tell lied, and it lied in the
  direction that costs the player the fight's biggest Break window.
- **`broken_toll`** — ring / shards / ring, where the middle step is a projectile volley. That one is defensible: the
  rule already exempts projectile steps, which read as projectiles.

`BranchStep` now carries an optional `cueId` / `accessibilityTag` / `cueSeverity` (a step overrides exactly when its
`cueId` is non-empty, otherwise it inherits), `StepRuntime` carries the resolved effective values, and `Validate` is
per step:

- an undeflectable melee step's **effective** cue must be the shared pair;
- **step 0** still binds the branch cue, because that is the cue `TelegraphStarted` carries;
- a branch with **no** undeflectable step may not claim the pair, and a deflectable step may not claim it either — the
  reverse lie is a lie too;
- a later step **may** inherit the pair from a branch that already carries it. That is deliberate, and it is the one
  place I stopped short: a first draft required later steps to author their own cue, which was stricter than the
  framework can honestly support and would have invalidated the shipped `.asset` files on disk (they predate the
  field, so `cueId` deserialises empty). A per-step rule must never turn a lying tell into a missing one.

Morrowfang's four later undeflectable steps now author their own cue explicitly (`collar_toll_ring_two`,
`twin_pounce_second`, `broken_toll_ring_two`, `frenzy_rush`).

**The frenzy's branch-level cue was deliberately NOT changed, and there is a `TODO(F2-CUE)` on the line saying so.**
`BossStateMachine` publishes one `TelegraphStarted` per branch, at Telegraph entry, so a later step's cue is authored but
never emitted. Flipping the branch cue to `CueFrenzy` / `None` today would fix the lie and replace it with silence for
the rush, which is worse. It becomes a one-line change the moment the state machine publishes a cue per step tell
(request 2 below).

Pinned by five tests in the new `MorrowfangCueTests`, four of them on **synthetic** branches so they test the framework
rather than one boss, plus `ShippedAssets_StillConvertToARuntime` — which loads the generated `Morrowfang.asset` from
disk and converts it. That last one exists because tightening this rule nearly shipped a state where every test was green
and the actual shipped boss failed validation at load.

---

# Return format — Wave C follow-up

## Result

**COMPLETE.** All nine PlayMode fight-loop tests pass, honestly: two P0 fight defects fixed in the brain with regression
tests, one harness gap fixed and documented, the granted `BranchDefinition` fix landed with tests, and the Break question
re-answered from measurement instead of description.

## Work completed

- Diagnosed the three failures before changing anything, from instrumented output rather than from reading code, and
  separated the defect (the anti-idle hard stop vetoing the pool; `ForceAttack` refusing culminations) from the harness
  gap (the forceable test's stale world-space player placement).
- Fixed both defects in `BossBrain`, each pinned by an EditMode test that fails if the behaviour returns.
- Fixed the harness honestly: `EveryAuthoredAttackIsForceable` and both pounce tests now drive the Practice path
  `ForceAttack` belongs to, with the reasons written into the fixtures.
- Measured the live fight (attack cadence, recovery lengths, branch usage, per-phase) and replaced two assumed inputs of
  the Break model with measurements; re-derived the Break bracket, which moved as a result.
- Produced the counterfactual number for the suspected Maul Break double count.
- Landed the granted per-step undeflectable cue fix in `BranchDefinition`, with the Morrowfang data updated to match and
  a guard test over the shipped assets.
- Deleted `MorrowfangFrameworkBlockerTests.cs` (its own header instructed this once the boss-id blocker was fixed; it had
  become a green test asserting a defect that no longer exists) and removed the now-dead blocker filter from
  `Data_PassesTheFrameworkValidator`, which would otherwise have masked a real `bossId` problem.

## Files changed

```
modified  Assets/Bellwrought/Scripts/Bosses/BossBrain.cs                                   (SHARED - see requests)
modified  Assets/Bellwrought/Scripts/Bosses/BranchDefinition.cs                            (SHARED - root granted)
modified  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangAttackTable.cs
modified  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangDataBuilder.cs
modified  Assets/Bellwrought/Scripts/Bosses/Morrowfang/MorrowfangTuning.cs
modified  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangBrainTests.cs
modified  Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangPhaseAndTuningTests.cs
modified  Assets/Bellwrought/Tests/PlayMode/Bosses/Morrowfang/MorrowfangFightLoopTests.cs
new       Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangCueTests.cs
deleted   Assets/Bellwrought/Tests/EditMode/Bosses/Morrowfang/MorrowfangFrameworkBlockerTests.cs
```

A temporary `Assets/Bellwrought/Tests/PlayMode/Bosses/Morrowfang/MorrowfangDiagnosticTemp.cs` produced the diagnostic and
telemetry output quoted above and was deleted; its output survives in the two named result XMLs.

## Commands run

```
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses.Morrowfang  -OutDir C:\PFS\projects\bellwrought\Logs\offline\c2b -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Tests.EditMode.Bosses.Morrowfang  -OutDir C:\PFS\projects\bellwrought\Logs\offline\c2b -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\compile_offline.ps1 -Assembly Bellwrought.Bosses.Morrowfang.Editor          -OutDir C:\PFS\projects\bellwrought\Logs\offline\c2b -WarnAsError
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_playmode_tests.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses.Morrowfang -Category Diag
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_playmode_tests.ps1 -Assembly Bellwrought.Tests.PlayMode.Bosses.Morrowfang -Category Morrowfang
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_editmode_tests.ps1 -Category Morrowfang
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_editmode_tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools\run_playmode_tests.ps1
```

No git. No builds. No `regenerate_unity_content.ps1`.

## Evidence

| artefact | what it proves |
|---|---|
| `Logs\compile_offline_20260906-211309.log` (`-Assembly All -WarnAsError`, artefacts in `Logs\offline\c2b\`) | **41 of 41 assemblies `errors 0 warnings 0`** — every assembly in the project, not only the ones I touched, so the shared `BossBrain` / `BranchDefinition` edits are proved not to break any consumer |
| `TestResults\PlayMode\20260906-210927.xml` | **PlayMode 123/124, 0 failed** (the 1 skip is the pre-existing `FrameDumperTests` ignore). All nine `MorrowfangFightLoopTests` pass |
| `TestResults\PlayMode\20260906-204713.xml` | the nine Morrowfang tests alone: **9/9** |
| `TestResults\EditMode\20260906-210853.xml` | **EditMode 423/423, 0 failed**, including the four new regression tests |
| `TestResults\PlayMode\20260906-202712.xml` | the "before" run: the same nine tests, 3 failed |
| `TestResults\PlayMode\20260906-203914.xml` | the diagnostic: 949 zero-candidate decisions, ten branches at the `NotInPhasePool` fill value, the per-row forced-attack distances in §11.3 |
| `TestResults\PlayMode\20260906-205046.xml` | the telemetry: 21.0/18.3 attacks per minute, 62/54 recoveries, 1.00/1.05 s mean, 0 of 116 at or above 1.5 s |
| `TestResults\EditMode\20260906-210853.xml` (`Break_ModelBracketsTheSpecBands` output) | the re-derived Break brackets and the Maul multiplier counterfactual in §12 and §13 |

Numbers changed, and where: `MaulSpecialist.PunishConversion` 0.36 → **0.29** and `PunishWindowSeconds` 1.9 → **1.2**;
`CompetentVigil.PunishWindowSeconds` 1.5 → **1.0**; `CompetentVigilBreakSeeking.PunishWindowSeconds` 1.6 → **1.0**. Every
one of those is a *measured* replacement for an assumed value, named in `MorrowfangTuning` as a `Measured*` constant with
its provenance. No weapon number, boss health, Break threshold, band, cooldown or weight was touched. The modelled Maul
clear time moves from ≈204 s to ≈253 s against the Vigil's 223 s, a ratio of 1.13, still inside §13.4's ~20 % parity
target (asserted by `FightLength_LandsInTheSpecWindow`).

## Remaining risks

1. **I edited `BossBrain.cs`, which SHARED_CONTRACTS §15 assigns to B5 and says Wave C "extends by data".** I took root's
   "if the encounter genuinely cannot select a branch in a live fight, that is a P0 and the fix is in the brain" as
   authorisation for that specific branch of the decision, and nothing else in the framework was touched beyond the
   `BranchDefinition` fix root granted. Both edits are small, commented with the defect they close, and named in the
   requests below so they are reviewed as contract changes, not as Morrowfang data. If root disagrees, reverting rule 3's
   fall-through re-deadlocks Phase One and three tests go red again — that is the trade, stated plainly.
2. **The generated `.asset` files do not yet carry the new per-step cue fields.** They still validate (verified by
   `ShippedAssets_StillConvertToARuntime` against the on-disk `Morrowfang.asset`), because a later undeflectable step
   inherits the branch's pair. Root should still re-run the content generator so the assets carry the fields explicitly;
   until then the per-step cues exist in the table and in the in-memory build only.
3. **The frenzy's branch-level cue still over-warns** (`TODO(F2-CUE)` on the line). It is honest data with a dishonest
   presentation, and it stays that way until the state machine publishes a cue per step tell.
4. **`NeutralSeconds` counts `Dormant` and `Intro`.** Morrowfang's first decision therefore always arrives already past
   the anti-idle hard stop. With the fall-through fix that is benign — the boss prefers its gap-closer if it is in band,
   which is defensible for a hound that has just finished its intro at range — but it is not what "the player has been
   idle for four seconds" is supposed to mean, and any boss with an intro longer than `maxNeutral × 1.5` inherits it. I
   did not retune `IntroSeconds` (4.0, authored) or `PhaseOneMaxNeutralSeconds` (2.6, A4) to paper over it.
5. **`BossMotor.PreferredBandMin/Max` (2.5 / 4.0) are framework defaults, not Morrowfang data**, and 4.0 m is a dead zone
   for this boss: outside every melee band (≤3.4 m) and inside no gap-closer band (≥4.5 m). The measured fight still
   produces good variety (7 of 7 Phase One branches, 9 of 10 in Phase Two) because the player moves, so I did **not**
   change it — a stationary-target reading of the fight is not the fight. It is the reason a forced gap-closer needs
   autonomy suppression, and it is worth a per-boss band when someone owns that decision.
6. **The Break answer is now a sharper claim, and a sharper claim is a bigger thing to be wrong about.** "Break is bought
   with Break tools, not with punish chains" rests on a model whose remaining free variable is how many openings a real
   player converts. The capture ask is unchanged and is now more specific: **measure Breaks per clear per weapon, and
   count how many of them come from a guard counter or utility move rather than from a punish chain.**
7. R-028 and R-029 are untouched, as instructed. They distort the evidence in one direction only: both are player-side
   contact defects, so a real clear takes longer than 223 s and a longer fight yields *more* Breaks, not fewer. Every
   bracket above is therefore a floor, not a ceiling.

## Shared-contract change requested

*(Requests 1 and 2 from the original report are resolved — root fixed the boss-id validator and the attack-id regex.
Request 3 is delivered here. What follows is renumbered and current.)*

1. **Ratify the two `BossBrain.cs` edits, or tell me to revert them.** (a) rule 3 falls through to the weighted pool when
   the idle breaker fails its hard filter, instead of returning `Reposition`; (b) `HardFilter` takes `allowCulmination`
   and only `CheckForced` passes `true`, so `ForceAttack` can produce a culmination. Both are commented in place with the
   defect they close and pinned by `MorrowfangBrainTests`. Suggested SHARED_CONTRACTS wording: *"The anti-idle hard stop
   prefers the phase's idle breaker; it does not exclude the pool. A forced attack is subject to the hard safety filters
   only — cooldown, anti-repeat and the culmination weighting rule may defer or permit it, but never veto it forever."*

2. **`BossStateMachine` should publish a cue per step tell, not one per branch.** Today `TelegraphStarted` fires once, at
   Telegraph entry, carrying the branch's cue. A multi-step branch whose later steps have their own tells (every
   Morrowfang multi-step branch does) cannot announce them. `StepRuntime` now carries `CueId` / `AccessibilityTag` /
   `CueSeverity` resolved at load, so the data is ready: the change is to emit `TelegraphStarted` (or a new
   `StepTelegraphStarted`) at each step's tell start using `step.CueId`. B6 consumes this, so it is a cross-domain
   change. It is what unblocks `TODO(F2-CUE)` and the frenzy's honest tell.

3. **The reposition after a rejected force should aim at the forced branch's band.** `BossStateMachine.Decide` sends the
   machine to `RepositionGoal.Approach` when `CheckForced` refuses, and `Approach` closes to `PreferredBandMax` and never
   backs off — so a forced gap-closer against a stationary player walks permanently out of its own band and can never
   come out. Requested: reposition toward the midpoint of the forced branch's `[DistanceMin, DistanceMax]` while a force
   is pending, or expose `RepositionGoal.ToBand` with a target band rather than the motor's generic preferred one.

4. **`BossMotor.PreferredBandMin/Max` should be per-boss data.** They are framework defaults (2.5 / 4.0) that decide
   where every boss stands in neutral. For Morrowfang 4.0 m is outside all three melee bands and inside no gap-closer
   band. A field on `BossDefinition` (or a documented per-boss driver assignment) would let a boss park somewhere it can
   actually attack from.

5. **The 1.32× weapon Break multiplier: please decide, with the numbers in §13.** With it the aggressive Maul brackets
   3/5/6 against §15.7's 2–3; without it, 0/1/2. Neither reading hits the band, so this is not "remove the multiplier",
   it is "the §6.1 modifier and the §6.2–6.4 tables together are about 2× apart from the spec in one direction and 2× in
   the other". A capture, or a decision, is needed before any boss is tuned around it.

6. **`Docs/BALANCE.md` §7.1 should record the measured fight cadence.** 21.0 (Phase One) / 18.3 (Phase Two) attacks per
   minute, mean recovery 1.00 / 1.05 s, longest authored recovery 1.35 s. These are now constants in `MorrowfangTuning`
   with a test that re-derives them from the attack table; BALANCE should carry them too, because the Break model in §4
   is only as good as they are.

*(Requests 5–8 in the original report — a second `IBossStateListener` slot, `recoveryOnHitSeconds`, separate acquisition
and commitment turn rates, and the §7.1 change-log rows — are unchanged and still open.)*
