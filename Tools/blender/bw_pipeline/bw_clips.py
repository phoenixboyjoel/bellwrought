"""bw_clips - the player clip inventory and its 60 Hz timing, transcribed from Docs/ATTACK_CATALOG.md.

Pure data + tick arithmetic (no bpy) so B2 can read it and the generator can key to it. Every
attack row carries the catalog ID, the clip name and the tick numbers derived with the shared
rule `ticks(t) = floor(t * 60 + 0.5)` (SHARED_CONTRACTS s2: round(t x 60); no two-decimal second
value lands on an exact .5, so floor(+0.5) == round-half-up == the C# Math.Round default here).

Clip frame convention (also written into clips.json.tickRule): an action spans frames
0 .. ticks (frame f == tick f); `ticks` is the clip DURATION in ticks (frame_end - frame_start), so
Unity's clip.length x 60 == ticks. contactWindow = [activeStartTick, activeEndTick] inclusive.

Naming (SHARED_CONTRACTS s13): `unfinished_<weapon>_<clip>` for weapon-specific clips,
`unfinished_<clip>` for shared body clips, `_loop` suffix on loops.
  * ATTACK clip tokens are the `clip` field of B2's attack data (Assets/Bellwrought/Data/Weapons/
    attacks.json, the authority for attacks: `heavy_charged`, `art_part_01..03`, `art_deflect_cut`).
  * Non-attack tokens follow A5 s4.2 / s13; where B2's PlayerClipTable (Scripts/Player/
    PlayerAnimation.cs) emits a different name the inventory carries it as an ALIAS clip (same
    authored motion under B2's name) so root's per-clip Animator states resolve. ALIASES maps
    alias action name -> canonical action name; clips.json rows carry `aliasOf`.
  * Durations of shared/guard clips are B2's PlayerBaselineDefinition seconds (attacks.json
    `player.*Seconds`) so the prefab generator's tick cross-check sees no mismatch.
"""

import math

SUBJECT = "unfinished"
FPS = 60
WEAPONS = ("vigil", "maul", "glaive")


def ticks(seconds):
    return int(math.floor(float(seconds) * FPS + 0.5))


def _atk(attack_id, weapon, clip, name, windup, active, total, combo=None, notes=""):
    a0, a1 = active
    return {
        "attackId": attack_id, "weapon": weapon, "clip": clip, "name": name,
        "windupTick": ticks(windup) if windup is not None else None,
        "contactWindow": [ticks(a0), ticks(a1)],
        "ticks": ticks(total),
        "comboWindow": [ticks(combo[0]), ticks(combo[1])] if combo else None,
        "notes": notes,
    }


# ---- the 32 ATTACK_CATALOG player rows (11 Vigil, 10 Maul, 11 Glaive) --------------------------
# (windup, (activeStart, activeEnd), total) in seconds straight from the catalog columns
# "Wind-up | Active | Recovery (to)"; charged attacks are the RELEASE clip at full charge
# (active = rel+a..b, total = the upper recovery bound = B2 recoveryEndMax); the hold is a loop clip.
# Every `ticks` value below was cross-checked against attacks.json recoveryEnd/recoveryEndMax
# (2026-09-05): 32/32 equal.

PLAYER_ATTACKS = [
    # Vigil Blade
    _atk("vigil.light1", "vigil", "light_01", "Opening Measure", 0.16, (0.21, 0.32), 0.58, (0.34, 0.52), "compact diagonal cut"),
    _atk("vigil.light2", "vigil", "light_02", "Returning Line", 0.18, (0.24, 0.36), 0.64, (0.38, 0.57), "return cut, opposite diagonal"),
    _atk("vigil.light3", "vigil", "light_03", "Final Word", 0.24, (0.31, 0.45), 0.88, None, "two-handed overhead finisher"),
    _atk("vigil.heavy", "vigil", "heavy", "Bell Splitter", 0.48, (0.53, 0.67), 1.16, None, "hyperarmor vs Light in late wind-up"),
    _atk("vigil.charged", "vigil", "heavy_charged", "Last Measure", None, (0.16, 0.30), 1.45, None, "release clip; hold is charged_hold_loop (min 0.80 s, full 1.45 s)"),
    _atk("vigil.dodgeattack", "vigil", "dodge_attack", "Wake Cut", 0.12, (0.16, 0.27), 0.56, None, "from dodge >= 0.39 s"),
    _atk("vigil.counter", "vigil", "guard_counter", "Answering Edge", 0.20, (0.25, 0.38), 0.74, None, "window 0.65 s after guarded hit"),
    _atk("vigil.utility", "vigil", "utility", "Pommel Toll", 0.10, (0.13, 0.20), 0.50, None, "short pommel strike"),
    _atk("vigil.art.stance", "vigil", "art_stance_loop", "Answering Cut (stance)", None, (0.0, 1.0), 1.0, None, "loop <= 1.0 s; auto-deflects the first frontal deflectable"),
    _atk("vigil.art.deflectcut", "vigil", "art_deflect_cut", "Answering Cut (success)", 0.10, (0.14, 0.30), 0.85, None, ""),
    _atk("vigil.art.timeoutcut", "vigil", "art_timeout_cut", "Answering Cut (timeout)", 0.14, (0.18, 0.32), 0.80, None, ""),
    # Grave Maul
    _atk("maul.light1", "maul", "light_01", "Low Toll", 0.24, (0.31, 0.45), 0.78, (0.47, 0.66), "low rising swing"),
    _atk("maul.light2", "maul", "light_02", "Back Bell", 0.28, (0.36, 0.53), 0.88, (0.56, 0.74), "backhand return"),
    _atk("maul.light3", "maul", "light_03", "Grave Nail", 0.36, (0.45, 0.60), 1.14, None, "overhead slam, debris"),
    _atk("maul.heavy", "maul", "heavy", "Burial Stroke", 0.68, (0.73, 0.91), 1.48, None, "HA late wind-up vs Light+Medium"),
    _atk("maul.charged", "maul", "heavy_charged", "Deadfall", None, (0.18, 0.32), 1.90, None, "release clip; hold is charged_hold_loop (min 1.00 s, full 1.75 s)"),
    _atk("maul.dodgeattack", "maul", "dodge_attack", "Rising Stone", 0.16, (0.20, 0.33), 0.66, None, ""),
    _atk("maul.counter", "maul", "guard_counter", "Coffin Swing", 0.26, (0.31, 0.46), 0.92, None, "window 0.70 s"),
    _atk("maul.utility", "maul", "utility", "Haft Check", 0.09, (0.12, 0.19), 0.48, None, "<= 0.50 m shove"),
    _atk("maul.art.leap", "maul", "art_leap", "Funeral Drop (arc)", None, (0.0, 0.0), 0.65, None, "0.65 s arc; no hitbox; target <= 4.0 m"),
    _atk("maul.art.land", "maul", "art_land", "Funeral Drop (impact)", None, (0.00, 0.05), 1.60, None, "direct 0.00-0.05, outer 0.01-0.07"),
    # Thorn Glaive
    _atk("glaive.light1", "glaive", "light_01", "Thorn Prick", 0.14, (0.20, 0.30), 0.52, (0.31, 0.46), "thrust"),
    _atk("glaive.light2", "glaive", "light_02", "Crooked Return", 0.17, (0.23, 0.36), 0.60, (0.37, 0.54), "hooking lateral"),
    _atk("glaive.light3", "glaive", "light_03", "Harvest Line", 0.22, (0.29, 0.47), 0.82, None, "sweep + 0.6 m step"),
    _atk("glaive.heavy", "glaive", "heavy", "Reaper's Arc", 0.44, (0.51, 0.72), 1.04, None, "210 deg sweep; once per target"),
    _atk("glaive.charged", "glaive", "heavy_charged", "Funeral Pin", None, (0.14, 0.30), 1.40, None, "release clip; hold is charged_hold_loop (min 0.78 s, full 1.40 s)"),
    _atk("glaive.dodgeattack", "glaive", "dodge_attack", "Passing Thorn", 0.12, (0.16, 0.30), 0.58, None, "direction = dodge travel"),
    _atk("glaive.counter", "glaive", "guard_counter", "Crook and Cast", 0.22, (0.27, 0.40), 0.80, None, "hook + side step"),
    _atk("glaive.utility", "glaive", "utility", "Backhook", 0.12, (0.15, 0.24), 0.62, None, "pull <= 0.4 m"),
    _atk("glaive.art.part1", "glaive", "art_part_01", "Reaping Passage - thrust", 0.16, (0.20, 0.30), 0.44, None, "-> part 2 on hit"),
    _atk("glaive.art.part2", "glaive", "art_part_02", "Reaping Passage - lateral pass", 0.14, (0.18, 0.34), 0.48, None, "-> part 3 on hit"),
    _atk("glaive.art.part3", "glaive", "art_part_03", "Reaping Passage - retreating hook", 0.18, (0.22, 0.36), 0.90, None, ""),
]

# ---- B2 baseline seconds (attacks.json `player`, 2026-09-05) ------------------------------------
BASELINE = {
    # Wave J (J1): the roll's period is DS3's own 42 ticks (0.70 s, was 0.62/37). Joel played Wave H and said "The
    # rolls dont feel great still. I want to really ROLL" - which is about the BODY, so the clip was rewritten from a
    # crouch-and-slide into one full revolution and needed the room to be one. Holding Wave H's 16-tick naked tail
    # against the new period yields DS3's own 26 i-frames. dodge_clip raises if this and the clip length disagree.
    "dodge": 0.70, "phial": 1.15, "guardEnterTicks": 2, "guardExit": 0.10, "guardImpact": 0.12,
    "deflect": 0.22, "guardBreak": 1.15, "hurtLight": 0.28, "hurtHeavy": 0.62, "glaiveArtRecover": 0.70,
}

# Shared body clips (SHARED_CONTRACTS s13 / spec s25.5 / A3 s9 sharing rule). All authored with the
# one-hand Vigil carry (B2 plays `idle_loop`/`run_loop` for every weapon).
SHARED_CLIPS = [
    # (clip, ticks, loop, notes)
    ("idle_loop", ticks(2.0), True, "combat idle, Vigil carry (B2 PlayerClipTable.IdleLoop)"),
    ("walk_n_loop", ticks(0.80), True, "8-direction strafe set: n = toward facing (-Y)"),
    ("walk_ne_loop", ticks(0.80), True, ""),
    ("walk_e_loop", ticks(0.80), True, "e = character right (-X)"),
    ("walk_se_loop", ticks(0.80), True, ""),
    ("walk_s_loop", ticks(0.80), True, "backpedal"),
    ("walk_sw_loop", ticks(0.80), True, ""),
    ("walk_w_loop", ticks(0.80), True, "w = character left (+X)"),
    ("walk_nw_loop", ticks(0.80), True, ""),
    ("run_loop", ticks(0.60), True, "sprint (B2 PlayerClipTable.RunLoop)"),
    ("turn_l", ticks(0.30), False, "turn in place 90 deg left"),
    ("turn_r", ticks(0.30), False, "turn in place 90 deg right"),
    ("dodge_fwd", ticks(BASELINE["dodge"]), False, "i-frames ticks [0,26) of 42; travel 2.58 m, rootMotionPolicy none (the planar curve is body-centre compensation, not travel)"),
    ("dodge_back", ticks(BASELINE["dodge"]), False, ""),
    ("dodge_left", ticks(BASELINE["dodge"]), False, ""),
    ("dodge_right", ticks(BASELINE["dodge"]), False, ""),
    ("hurt_front", ticks(BASELINE["hurtLight"]), False, "light hit reaction by direction (B2 hurtLightSeconds)"),
    ("hurt_back", ticks(BASELINE["hurtLight"]), False, ""),
    ("hurt_left", ticks(BASELINE["hurtLight"]), False, ""),
    ("hurt_right", ticks(BASELINE["hurtLight"]), False, ""),
    ("hurt_heavy", ticks(BASELINE["hurtHeavy"]), False, "heavy stagger (B2 hurtHeavySeconds)"),
    ("hurt_knockdown", ticks(1.60), False, "knockdown + rise"),
    ("heal", ticks(BASELINE["phial"]), False, "Mourning Phial; application event 0.40 s = tick 24 (Wave J: was 0.78 s = tick 47, latest payoff in the kit by 1.37x)"),
    ("death", ticks(2.00), False, "collapse; boss freeze at +0.40 s"),
    ("victory", ticks(2.50), False, "raise weapon, bell-strike stance"),
    ("grabbed", ticks(1.00), False, "held by a boss grab; boss-driven length, pose holds at the last frame"),
    ("interact", ticks(0.80), False, "short reach (hub interaction)"),
]
DODGE_IFRAMES = [ticks(0.17), ticks(0.39)]
HEAL_EVENT_TICK = ticks(0.78)

# Per-weapon non-attack clips
WEAPON_CLIPS = [
    ("idle_loop", ticks(2.0), True, "combat idle with the weapon grip"),
    ("equip", ticks(1.0), False, "hub weapon handling: take the weapon from the reliquary"),
    ("charged_hold_loop", ticks(1.0), True, "charging stance loop"),
    ("guard_enter", BASELINE["guardEnterTicks"], False, "guard raised; protection from acceptance tick, pose reached by tick 2"),
    ("guard_loop", ticks(1.0), True, ""),
    ("guard_impact", ticks(BASELINE["guardImpact"]), False, "guarded hit recoil"),
    ("deflect", ticks(BASELINE["deflect"]), False, "perfect-guard deflection snap (A5: perfect_guard; B2 name)"),
    ("guard_exit", ticks(BASELINE["guardExit"]), False, ""),
    ("guard_break", ticks(BASELINE["guardBreak"]), False, "Guard Break recovery 1.15 s"),
]
WEAPON_EXTRA_CLIPS = {
    "glaive": [("art_recover", ticks(BASELINE["glaiveArtRecover"]), False, "Reaping Passage recovery (B2 artRecoverSeconds)")],
}


def clip_name(clip, weapon=None, loop=False):
    base = "%s_%s_%s" % (SUBJECT, weapon, clip) if weapon else "%s_%s" % (SUBJECT, clip)
    if loop and not base.endswith("_loop"):
        base += "_loop"
    return base


def is_loop_name(name):
    return name.endswith("_loop")


# Alias action name -> canonical action name (B2 PlayerClipTable names that differ from s13/A5).
ALIASES = {
    clip_name("dodge"): clip_name("dodge_fwd"),
    clip_name("hurt_light"): clip_name("hurt_front"),
    clip_name("guard_break"): clip_name("guard_break", "vigil"),
    clip_name("art_stance", "vigil"): clip_name("art_stance_loop", "vigil"),
}
for _w in WEAPONS:
    ALIASES[clip_name("heavy_charged_hold", _w)] = clip_name("charged_hold_loop", _w)


def attack_rows(weapon=None):
    return [a for a in PLAYER_ATTACKS if weapon is None or a["weapon"] == weapon]


def weapon_clip_rows(weapon):
    return list(WEAPON_CLIPS) + list(WEAPON_EXTRA_CLIPS.get(weapon, []))


def canonical_inventory():
    """Every canonical clip: [(action_name, ticks, loop, weapon|None, attack_row|None)]."""
    out = []
    for clip, n, loop, _notes in SHARED_CLIPS:
        out.append((clip_name(clip, None, loop), n, loop, None, None))
    for w in WEAPONS:
        for clip, n, loop, _notes in weapon_clip_rows(w):
            out.append((clip_name(clip, w, loop), n, loop, w, None))
        for a in attack_rows(w):
            loop = a["clip"].endswith("_loop")
            out.append((clip_name(a["clip"], w, loop), a["ticks"], loop, w, a))
    return out


def inventory():
    """Canonical clips followed by the alias clips (same 5-tuple shape; alias loop flag = by name)."""
    out = canonical_inventory()
    by_name = {row[0]: row for row in out}
    for alias, canon in sorted(ALIASES.items()):
        _n, n, _loop, w, a = by_name[canon]
        out.append((alias, n, is_loop_name(alias), w, a))
    return out


if __name__ == "__main__":
    inv = inventory()
    print("%d clips (%d attacks, %d aliases)" % (len(inv), len(PLAYER_ATTACKS), len(ALIASES)))
    for name, n, loop, w, a in inv:
        print("%-42s %4d %s %s %s" % (name, n, "loop" if loop else "    ", a["attackId"] if a else "", "alias->" + ALIASES[name] if name in ALIASES else ""))
