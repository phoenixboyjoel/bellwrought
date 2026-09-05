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
| morrowfang.p1.collar_toll | Collar Toll | ring 18 | 24 | no | 2 rings, 0.52 s apart | vulnerable after 2nd ring | low planar ring, dodge-through |
| morrowfang.p1.shoulder_rush | Shoulder Rush | 32 | 52 | no | wind-up 0.82 | wall hit: 1.5 s stagger | steering moderate first third; heal punish only after heal visibly begins |
| morrowfang.p2.twin_pounce | Twin Pounce | 28 ×2 | 42 | no | second selected at start | 1.35 s | two-bell cue; never followed by Shoulder Rush |
| morrowfang.p2.broken_toll | Broken Toll | ring 18; shards — | 24 | no | ring, 3 shard lanes, 2nd ring +0.60 s | — | low projectile count, visible gaps |
| morrowfang.p2.chain_reversal | Chain Reversal | 12 | 16 | — | one reversal after snag cue | — | one use per phase cycle |
| morrowfang.p2.first_toll_frenzy | First Toll Frenzy | per component | — | — | rake, opposite rake, delayed bite, retreat, optional Shoulder Rush | long | <18% HP; finite; cannot cancel into pounce |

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
