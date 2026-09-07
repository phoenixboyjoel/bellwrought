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
