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
| Stamina regen | 30/s | 10/s while guarding |
| Regen delay | 0.62 s | |
| Exhaustion delay | 1.05 s | after reaching 0 stamina |

## 2. Dodge (§12.4)

| Stat | Value |
|---|---|
| Stamina cost | 22 |
| Total duration | 0.62 s |
| Invulnerability | 0.17–0.39 s |
| Travel distance | 3.35 m (× weapon multiplier) |
| Input buffer | 0.16 s |
| Late recovery cancel | after 0.49 s |
| Neutral direction | away from aim/boss |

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
| Grave Maul | 0.96 | 0.94 | 1.10 | 1.32 | low | late heavy hyperarmor |
| Thorn Glaive | 1.03 | 1.05 | 0.82 | 0.90 | high early, low active | longest reach |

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
| 2026-09-20 | Morrowfang boss hit geometry | one 2.55 m frontal capsule for every attack → six per-attack synthesized placeholder volumes, two of which outlive their step | D-7. §7.2 above. Placeholder in both states; no damage, guard-pressure, Break or recovery number moved. | D-7 lane; root to ratify |
