# Wave G — the dance, and a camera that stays pointed at the fight

Opened 2026-09-21 from Joel's play of the Wave F build:

> "this feels a lot lot better, but I think that we need to lean into the Dark Souls 3 vibe EVEN MORE...
> every battle feels like a dance, with clear opening, and clear points to not attack. Right now, the rolls
> suck, they dont dodge anything, and there is no clear indication for when my roll i frames start and stop...
> the camera and the character movement still feels off, and the attacks feel just weightless... I dont feel
> a push and pull with Morrowfang right now, i hit him a bit, and then suddenly im dying"

Two read-only audits ran before anything was written. Between them they explain **every symptom he named**, and
both corrected premises root had asserted. This spec records the measurements and what follows from them.

---

## 1. Why the rolls don't dodge anything

**`foreclaw_rake`'s active window is 15 ticks. The player's i-frames are 13 ticks. Margin: −2.** There is no roll
start that keeps you invulnerable through it. Roll it perfectly and you are covered for 13 of 15 ticks and exposed
for 2. At 3 m that branch is **48% of everything the boss throws**.

**8 of 20 authored attack steps have a negative margin.** The long sweeps (arc 93 t, rush 65 t) are spatial
problems — 2.58 m of roll travel is meant to carry you clear. `foreclaw_rake` is not: it is a timing attack that is
two ticks too wide.

Separately, and derived rather than guessed: **our roll is roughly half of DS3's in real time.**

| | Bellwrought | DS3 mid-roll (root's characterisation) |
|---|---|---|
| Total | 0.617 s | ~0.9 s |
| Invulnerable | **0.217 s** | ~0.37–0.43 s |
| Invulnerable fraction | **35%** | ~48% |

Both shorter *and* a smaller fraction. And **both toll branches are undodgeable as a pair** — the second ring lands
5–23 ticks inside the first roll's committed vulnerable tail.

## 2. Why there is no push and pull

**77% of every minute is safe — diced into 21 nearly identical gaps of ~2.19 s.** There is no beat in that.
Recoveries span 0.58–1.45 s but cluster at 1.0, and 0 of 116 measured recoveries reached 1.5 s (R-032).

**The punish is available, and uniform.** Every window yields one or two lights, at every range, every time. With a
0.20 s human reaction, a 1.0 s recovery gives exactly one hit on every weapon. Nothing rewards recognising a big
opening; nothing punishes greed. **The player never learns anything from a punish that never varies.** That is the
push and pull, missing.

**Nothing in the framework can decide to give the player a beat.** One construct creates space — a single 21-tick
`minNeutralGapSeconds`. Everything else removes it: anti-idle weighting ×2.5, cooldowns relaxed by half, a hard
stop that *forces* an attack after 3.9 s of quiet, and `TickReposition` deciding on every tick with no gap at all.
There is no rest state, no aggression curve, no consecutive-attack limit. `PunishClass` exists on every branch and
**is read by nothing on the pacing path**.

**At 3 m — where a melee player stands — only 3 of 7 phase-one branches are legal, and two are in the same
no-consecutive group.** The fight is forced into a strict rake ↔ chain-sweep alternation. That is the fight Joel
played, and the repetition he felt is real.

## 3. Why it is one roll wide

Roll costs 22 stamina; regen is blocked 37 ticks and re-armed on **every** spend.

| per boss cycle | phase 1 (171 t) | phase 2 (197 t) |
|---|---|---|
| 1 roll + 2 lights | +16 | +29 |
| **2 rolls + 2 lights** | **−20** | **−7** |

Five of eleven branches *require* two rolls; the phase-two culmination requires four. Dodge properly and attack at
all and you are underwater every cycle — empty in about **14 seconds**, then at 0.55× move speed against 560
damage/min. That is "I hit him a bit, and then suddenly I'm dying", stated as arithmetic.

## 4. Why the camera feels off — ranked, with numbers

1. **The unlocked camera spins on its own, indefinitely.** Movement direction = rotate(cameraYaw) × stick; unlocked
   facing = that direction; auto-recentre home = that facing. Home moves with the camera, so the error never decays:
   **50 °/s holding 30° off-forward, 150 °/s on a pure strafe** — a full turn every 2.4 s, 1179° after eight
   seconds. Soft lock (the default whenever a boss exists) only damps it: a held 45° diagonal parks the camera
   **83.6° off the boss bearing, outside the ±44.5° half-FOV. The boss leaves frame and stays out.**
2. **The deoccluder collapses the arm from 4.0 m to 0.70 m across 56% of the arena**, against a wall the player sees
   as 1.05 m tall (the proxies are 6.4 m). Inbound damping is **0** — it tracks your backward speed 1:1 after a
   3-tick dead band. Visible world height at the player: 4.43 m → 0.78 m.
3. **Locked, that 0.70 m floor never engages at all.** The protected point is the aim point, which sits 55% of the
   way to the boss, so the camera closes to **0.18 m from the player's head** — inside it.
4. **The locked composition stacks the player on top of the boss.** Camera, player and target are collinear in plan
   by construction, so **both project to x = 0, dead centre, always.** The player's head sits at 48–55% of frame
   height, which is exactly where the boss's chest is. **There is no shoulder-offset term anywhere to tune.**
5. **Lock acquisition whips the view up to 30° in one frame** and swings at up to 1400 °/s — and because the
   movement frame reads the *rendered* yaw, holding forward redirects the player up to 27.5° on that frame.
6. **Every mode transition is a hard cut.** `SetLive` switches vcams by context, not by mode, so a mode change
   inside an arena never fires a blend. FreeCombat → HardLock is an instant radius change and an aim-point teleport.
7. **The camera is one full render frame stale**: it solves at execution order −1400 from a player root written at
   −800. 0.403 m of total lag at 60 fps. Constant, so it reads as mush rather than judder.
8. **Hit impulse is ~1.9× its own calibration.** The budget was derived at "17 m, 28° FOV" — a camera that no longer
   exists. Every hit shakes twice as hard as intended and the diagnostic under-reports by the same factor.

Two premises root asserted that the audit **corrected**: `BeginAuthored` no longer zeroes velocity (Wave F replaced
it with a momentum carry), and R-047's locked-turn inversion **does not bind at circling range** — there is 7.4–12.4×
headroom at 3–5 m and the body lags the lock by under 1.5°. It remains a real inversion for reversals; it is not
what makes circling feel wrong, and it should be de-prioritised.

---

## 5. Lanes

| Lane | Scope | Owns |
|---|---|---|
| **G1** The camera points at the fight | §4, in ranked order. 1 and 4 first — they are the ones that lose the boss. | `Scripts/Camera/**`, `Tests/**/Camera/**` |
| **G2** The dance | §2. Recovery *variance*, a `PunishClass`-driven neutral gap, the melee pool, a real rest beat. | `Scripts/Bosses/**`, `Data/Bosses/**`, `Tests/**/Bosses/**` |
| **G3** The roll | §1 and §3. The rake margin, i-frame shape, the stamina economy, and a readable i-frame tell. | `Scripts/Player/**`, `Data/Weapons/attacks.json`, `Tests/**/Player/**` |

## 6. The rule that governs G3's readability work

Joel asked for "clear indication for when my roll i frames start and stop". **This must not become a glowing
outline that substitutes for animation.** DS3 communicates its i-frames through the roll's own body shape — low,
committed, and unmistakably a different silhouette from a step. Fix the animation read first; if a deliberate cue is
added on top it is an accessibility affordance (there is precedent: `perfectGuardTrainer` already exists in settings),
default off, and it must never be the only way to tell.

## 7. Verification

- Rendered frames or plots for every claim; two Wave F lanes owed them and did not deliver, and that must not repeat.
- **The camera's spin is a one-line repro**: hold a strafe, unlocked, for three seconds, and measure the yaw drift.
  It must be zero.
- The dance is measured as a **distribution**, not a mean: publish the gap histogram before and after. A fight whose
  openings all measure the same is the defect, so an improved mean proves nothing.
- The roll is measured per attack as **timing margin in ticks**. No step the player is expected to dodge may be
  negative.
- Stamina is measured as **net per boss cycle** under a realistic load (two rolls and two hits), not in isolation.

## 8. Not claimed

Whether it dances. That is Joel at the keyboard, and it is the only test that counts.
