# ATTACK_CATALOG.md — every player and boss attack: IDs, timing, properties, evidence

Canonical ID registry (SHARED_CONTRACTS §4). Values are spec starting values unless a
`BALANCE.md` change-log row supersedes them; proposed values are marked `p`. The "Capture" column
holds the capture id that shows the attack from the gameplay camera (empty until it exists).
Boss attacks for Avel, Behemoth, Orra/Pell, Veyr, Odran are transcribed from spec §17–§21 when each
boss enters production (Wave C); until then the spec sections are the source.

## Player — shared

| ID | Name | Timing | Properties |
|---|---|---|---|
| `player.dodge` | Dodge | 0.62 s; i-frames 0.17–0.39; travel 3.35 m × weapon over 0–0.49; buffer 0.16; late cancel 0.49 | stamina 22 at acceptance; no hitbox during i-frames; direction from movement, neutral = away from aim/boss |
| `player.phial` | Mourning Phial | 1.15 s; application 0.78 s | +42 HP; 35% move speed; interruptible; charge consumed at application only |
| `player.guard` | Guard | protection from acceptance tick; 2-tick enter anim | 125° arc; 80% reduction; flat guard-pressure stamina damage / stability; Guard Break 1.15 s at 0 stamina |
| `player.perfect_guard` | Perfect guard (window) | 0.13 s from press + 0.03 s timestamp grace | once per instance; Toll 14–25 by severity; Break = attack.perfectGuardBreakDamage when deflectable |

## Player — Vigil Blade (`vigil.*`)

| ID | Name | Dmg | Break | Sta | Wind-up | Active | Recovery | Combo window | Correction cap | Notes | Capture |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `vigil.light1` | Opening Measure | 22 | 18 | 14 | 0.16 | 0.21–0.32 | 0.58 | 0.34–0.52 | 22° | | |
| `vigil.light2` | Returning Line | 25 | 21 | 15 | 0.18 | 0.24–0.36 | 0.64 | 0.38–0.57 | 18° | | |
| `vigil.light3` | Final Word | 33 | 34 | 19 | 0.24 | 0.31–0.45 | 0.88 | — | 12° | two-handed | |
| `vigil.heavy` | Bell Splitter | 50 | 60 | 27 | 0.48 | 0.53–0.67 | 1.16 | — | 14° p | HA vs Light late wind-up | |
| `vigil.charged` | Last Measure | 72–88 | 86–112 | 35 | charge 0.80 / full 1.45 | rel+0.16–0.30 p | 1.25–1.45 | — | 0 (90°/s hold) | auto-release at max | |
| `vigil.dodgeattack` | Wake Cut | 29 | 25 | 17 | 0.12 p | 0.16–0.27 p | 0.56 p | — | 12° p | from Dodge ≥ 0.39 | |
| `vigil.counter` | Answering Edge | 42 | 58 | 20 | 0.20 p | 0.25–0.38 p | 0.74 p | — | 16° p | window 0.65 after guarded hit | |
| `vigil.utility` | Pommel Toll | 6 | 46 | 15 | 0.10 p | 0.13–0.20 p | 0.50 p | — | 20° p | short; vs humanoid guard | |
| `vigil.art.stance` | Answering Cut (stance) | — | — | Toll 100 | ≤ 1.0 s | — | — | — | 0 | auto-deflects first frontal deflectable | |
| `vigil.art.deflectcut` | Answering Cut (success) | 78 | 115 | 0 | 0.10 p | 0.14–0.30 p | 0.85 p | — | 8° p | hit-stop capped 0.14 | |
| `vigil.art.timeoutcut` | Answering Cut (timeout) | 42 | 35 | 0 | 0.14 p | 0.18–0.32 p | 0.80 p | — | 8° p | | |

## Player — Grave Maul (`maul.*`)

| ID | Name | Dmg | Break | Sta | Wind-up | Active | Recovery | Combo window | Correction cap | Notes | Capture |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `maul.light1` | Low Toll | 31 | 35 | 20 | 0.24 | 0.31–0.45 | 0.78 | 0.47–0.66 | 16° p | | |
| `maul.light2` | Back Bell | 36 | 42 | 22 | 0.28 | 0.36–0.53 | 0.88 | 0.56–0.74 | 12° p | | |
| `maul.light3` | Grave Nail | 49 | 68 | 27 | 0.36 | 0.45–0.60 | 1.14 | — | 8° p | physical debris only | |
| `maul.heavy` | Burial Stroke | 70 | 96 | 34 | 0.68 | 0.73–0.91 | 1.48 | — | 10° p | HA late wind-up vs Light+Medium | |
| `maul.charged` | Deadfall | 96–118 | 135–170 | 44 | charge 1.00 / full 1.75 | rel+0.18–0.32 p | 1.55–1.90 | — | 0 | debris cone ≤ 15% (`newInstance`) | |
| `maul.dodgeattack` | Rising Stone | 42 | 48 | 22 | 0.16 p | 0.20–0.33 p | 0.66 p | — | 10° p | | |
| `maul.counter` | Coffin Swing | 61 | 92 | 27 | 0.26 p | 0.31–0.46 p | 0.92 p | — | 12° p | window 0.70 | |
| `maul.utility` | Haft Check | 9 | 58 | 18 | 0.09 p | 0.12–0.19 p | 0.48 p | — | 20° p | ≤ 0.50 m | |
| `maul.art.leap` | Funeral Drop (arc) | — | — | Toll 100 | 0.65 s arc | — | — | — | 0 | target ≤ 4.0 m; rise ≤ 0.7 m; no barrier/boss crossing | |
| `maul.art.land` | Funeral Drop (impact) | 104 / outer 18 | 180 / outer 34 | 0 | — | 0.00–0.05 direct; 0.01–0.07 outer p | 1.60 p | — | 0 | outer radius 2.2 m p | |

## Player — Thorn Glaive (`glaive.*`)

| ID | Name | Dmg | Break | Sta | Wind-up | Active | Recovery | Combo window | Correction cap | Notes | Capture |
|---|---|---|---|---|---|---|---|---|---|---|---|
| `glaive.light1` | Thorn Prick | 20 | 15 | 13 | 0.14 | 0.20–0.30 | 0.52 | 0.31–0.46 p | 26° p | thrust | |
| `glaive.light2` | Crooked Return | 24 | 19 | 14 | 0.17 | 0.23–0.36 | 0.60 | 0.37–0.54 p | 22° p | hooking lateral | |
| `glaive.light3` | Harvest Line | 31 | 29 | 18 | 0.22 | 0.29–0.47 | 0.82 | — | 16° p | sweep + 0.6 m step p | |
| `glaive.heavy` | Reaper's Arc | 46 | 48 | 25 | 0.44 | 0.51–0.72 | 1.04 | — | 14° p | 210°; once per target | |
| `glaive.charged` | Funeral Pin | 66–82 | 70–94 | 33 | charge 0.78 / full 1.40 | rel+0.14–0.30 p | 1.20–1.40 p | — | 0 | blade 100%, shaft 55/70% p | |
| `glaive.dodgeattack` | Passing Thorn | 28 | 21 | 16 | 0.12 p | 0.16–0.30 p | 0.58 p | — | 0 | direction = dodge travel | |
| `glaive.counter` | Crook and Cast | 38 | 52 | 20 | 0.22 p | 0.27–0.40 p | 0.80 p | — | 14° p | humanoid hooked; large boss strike only | |
| `glaive.utility` | Backhook | 5 | 30 | 14 | 0.12 p | 0.15–0.24 p | 0.62 p | — | 20° p | pull ≤ 0.4 m humanoid | |
| `glaive.art.part1` | Reaping Passage — thrust | 34 | 30 | 38 total | 0.16 p | 0.20–0.30 p | 0.44 p | → part2 on hit | ±20° p | | |
| `glaive.art.part2` | Reaping Passage — lateral pass | 39 | 34 | 0 | 0.14 p | 0.18–0.34 p | 0.48 p | → part3 on hit | ±20° p | | |
| `glaive.art.part3` | Reaping Passage — retreating hook | 52 | 64 | 0 | 0.18 p | 0.22–0.36 p | 0.90 p | — | ±20° p | | |

## Morrowfang — Phase One (`morrowfang.p1.*`)

| ID | Name | Dmg | Guard pressure | Deflectable | Tell | Tracking (acq / commit / lock) | Active | Recovery | Range | Anti-repeat | Punish | Capture |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `morrowfang.p1.bell_jaw_snap` | Bell-Jaw Snap | 15 | 18 | PerfectGuard (Break 18 p) | 0.42 p | 180°/s / 90°/s / jaw forward; active cap 3° | 0.42–0.54 p | 0.58 | 0–2.6 m p, ±45° | `snap` | Light | |
| `morrowfang.p1.foreclaw_rake` | Foreclaw Rake | 22 | 28 | PerfectGuard (Break 24) | 0.55 p | 160 / 60 / at active; active 0 | 0.55–0.80 p, ~125° | 0.85 p | 0–3.4 m p | `rake` | Medium | |
| `morrowfang.p1.rake_bite_delay` | Rake–Bite Delay | 22 + 15 | 28 + 18 | PerfectGuard | 0.55 (two-click) | rake as above; bite re-acquire ≤ 0.10 s | rake; pause 0.34; bite 0.12 | 0.72 p | 0–3.2 m p | `rake` | Medium | |
| `morrowfang.p1.chain_pounce` | Chain Pounce | 28 | 42 | None (broken ring) | 0.74 | 200 / 70 / **−0.15 s before launch**; flight 0 | flight 0.34–0.48 by distance; one landing event | miss 1.15; hit 0.85 p | 4.5–11 m p | `pounce` | Heavy on miss | |
| `morrowfang.p1.dragging_circle` | Dragging Circle | 12 (chain) | 16 | PerfectGuard (precision) | 0.50 p | path fixed at selection | 1.35–1.75 | 0.75 | 2.5–7 m p | `circle`, noConsecutive | Light/Medium | |
| `morrowfang.p1.collar_toll` | Collar Toll | 18 per ring | 24 | None (ring is cue) | 0.62 p | stationary | 2 rings, 0.52 s apart; ring 9 m/s p | 1.20 p | 3.5–12 m p | `toll` | Heavy after ring 2 | |
| `morrowfang.p1.shoulder_rush` | Shoulder Rush | 32 | 52 | None (broken ring) | 0.82 | steer first third only | run 13 m/s p | pass 1.05 p; wall stagger 1.5 | 6–14 m p, ±35° | `rush`; forbidden after `twin_pounce` | Heavy (wall) | |

## Morrowfang — Phase Two additions (`morrowfang.p2.*`; P1 pool minus `collar_toll` remains)

| ID | Name | Dmg | Guard pressure | Deflectable | Notes | Capture |
|---|---|---|---|---|---|---|
| `morrowfang.p2.twin_pounce` | Twin Pounce | 28 + 28 | 42 + 42 | None | second selected at start; two-bell cue; own compression tell 0.55 p; recovery 1.35; never → Shoulder Rush | |
| `morrowfang.p2.broken_toll` | Broken Toll | ring 18; shard 12 p | 24; 10 p | ring None; shards PerfectGuard | ring → 3 lanes × 4 shards p → ring after 0.60 | |
| `morrowfang.p2.chain_reversal` | Chain Reversal | 12 | 16 | PerfectGuard | one reversal after snag cue; 0.30 s body check p; cooldown 14 s p | |
| `morrowfang.p2.first_toll_frenzy` | First Toll Frenzy | per step | per step | per step | ≤ 18% HP (≤ 212); Rake → opposite Rake → delayed Bite → retreat 2.5 m p → [Shoulder Rush if 6–14 m]; once | |

Morrowfang stats: HP 1,180; Break 255; recovery delay 3.2 s @ 30/s; phase at 55% (649 HP); Break punish 2.4 s; head/shoulder 1.15× first 1.4 s.
