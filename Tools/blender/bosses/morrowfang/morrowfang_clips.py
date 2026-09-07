"""morrowfang_clips - the Morrowfang clip inventory and its 60 Hz timing.

Pure data + tick arithmetic (no bpy). The shared tick rule is `ticks(t) = floor(t * 60 + 0.5)`
(SHARED_CONTRACTS s2: round(t x 60)).

WHERE THE ATTACK TIMING COMES FROM. Not from a second transcription of Docs/ATTACK_CATALOG.md - from
C2's generated boss data, `Assets/Bellwrought/Data/Bosses/Morrowfang/morrowfang-attacks.json`.
SHARED_CONTRACTS s13 says which way that authority runs ("Unity attack data stays authoritative; the
importer only warns on divergence"), and C2's report s7 names `MorrowfangDataGenerator.ClipNameFor`
as the authority for clip names. That matters here for one structural reason: the boss framework
selects a BRANCH of steps and plays one clip per STEP, so a two-ring Collar Toll is
`morrowfang_collar_toll_ring_one` + `morrowfang_collar_toll_ring_two`, not one clip with a gap in the
middle. Twenty attack step clips, not thirteen whole-attack clips.

Reading a row: `windUpEnd` -> tellTick, `active[]` -> contactWindows, `recoveryEnd` -> clip length.
A step that hands off carries almost no tail (rake_bite_delay_rake is 49 ticks and its contact closes
at 48); the LAST step of a branch carries the whole recovery, which is where spec s15.6's honest
punish window lives.

Clip frame convention (same as the player's clips.json): an action spans frames 0..ticks, frame f is
tick f, `ticks` is the DURATION, and contactWindow bounds are inclusive.

Naming (SHARED_CONTRACTS s13): `morrowfang_<clip>`, lowercase snake, `_loop` on looping clips.
"""

import io
import json
import math
import os

SUBJECT = "morrowfang"
FPS = 60

# Phase-one stats the art has to honour (spec s16.4)
BASE_MOVE_SPEED = 4.2       # m/s - the trot cycle is authored to this
BREAK_PUNISH_SECONDS = 2.4  # spec s16.8


def ticks(seconds):
    return int(math.floor(float(seconds) * FPS + 0.5))


def clip_name(clip, loop=False):
    name = "%s_%s" % (SUBJECT, clip)
    if loop and not name.endswith("_loop"):
        name += "_loop"
    return name


def is_loop_name(name):
    return name.endswith("_loop")


# ---- entry archetypes (D-021) --------------------------------------------------------------------
# A clip's frame 0 is its ENTRY pose and must match the pose the clip is actually entered FROM. Idle
# is the entry for everything this map does not list. Every archetype below is defined ONCE in
# morrowfang_anim (the `*_pose()` functions) and read by BOTH the clip that ends in it and the clip
# that opens on it, so the pair cannot drift.
ENTRY_DEFAULT = "idle"
# `blend` means the clip is reached by a cross-fade, never by a cut, so there is no single prior pose
# for frame 0 to match. It is not an escape hatch: entry_check.py holds a `blend` clip to its own LOOP
# SEAM instead (frame 0 must equal its own last frame within the same tolerance), which is the
# identity that actually matters for a clip you re-enter from itself on every cycle.
ENTRY_ARCHETYPE = {
    # --- sequential steps: each opens on the pose the PREVIOUS step of its branch ends on ---
    "morrowfang.p1.rake_bite_delay_bite": "rake_end",       # <- rake_bite_delay_rake
    "morrowfang.p1.collar_toll_ring_two": "toll_ring_end",  # <- collar_toll_ring_one
    "morrowfang.p2.twin_pounce_second": "pounce_land",      # <- twin_pounce_first
    "morrowfang.p2.broken_toll_shards": "toll_ring_end",    # <- broken_toll_ring_one
    "morrowfang.p2.broken_toll_ring_two": "toll_ring_end",  # <- broken_toll_shards (still slammed)
    "morrowfang.p2.chain_reversal_return": "circle_run",    # <- chain_reversal_arc
    "morrowfang.p2.frenzy_rake_opposite": "rake_end",       # <- frenzy_rake
    "morrowfang.p2.frenzy_bite": "rake_end",                # <- frenzy_rake_opposite
    # --- outcome recoveries: entered from the moment the outcome happened, never from idle ---
    "morrowfang.p1.chain_pounce_miss": "pounce_land",
    "morrowfang.p1.shoulder_rush_wall": "rush_impact",
    # --- states ---
    "morrowfang.p2.idle": "p2_settle",
    "morrowfang.break.loop": "break_down",
    "morrowfang.break.recover": "break_down",
    "morrowfang.flow.dormant": "dormant",
    "morrowfang.flow.intro": "dormant",
    # --- cross-faded, never cut (see `blend` above) ---
    "morrowfang.idle.alert": "blend",
    "morrowfang.flow.victory": "blend",
    "morrowfang.loco.walk": "blend",
    "morrowfang.loco.trot": "blend",
    "morrowfang.loco.run": "blend",
    "morrowfang.loco.strafe_l": "blend",
    "morrowfang.loco.strafe_r": "blend",
    "morrowfang.loco.back": "blend",
}


# ---- attack rows -----------------------------------------------------------------------------------

ATTACK_DATA = os.path.normpath(os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..",
    "Assets", "Bellwrought", "Data", "Bosses", "Morrowfang", "morrowfang-attacks.json"))

# Travel authored into the clip for readability (metres forward, metres lateral). The exporter strips
# Root XZ on these (rootMotionPolicy "xz") and the motor replays its own displacement, so these values
# only shape the animation and the exported movementCurve - they never move the boss.
TRAVEL = {
    "morrowfang_bell_jaw_snap": (0.35, 0.0),
    "morrowfang_foreclaw_rake": (0.30, 0.20),
    "morrowfang_rake_bite_delay_rake": (0.26, 0.16),
    "morrowfang_rake_bite_delay_bite": (0.30, 0.0),
    "morrowfang_chain_pounce": (6.50, 0.0),
    "morrowfang_dragging_circle": (0.0, 5.20),
    "morrowfang_collar_toll_ring_one": (0.0, 0.0),
    "morrowfang_collar_toll_ring_two": (0.0, 0.0),
    "morrowfang_shoulder_rush": (9.00, 0.0),
    "morrowfang_twin_pounce_first": (5.50, 0.0),
    "morrowfang_twin_pounce_second": (5.50, 0.0),
    "morrowfang_broken_toll_ring_one": (0.0, 0.0),
    "morrowfang_broken_toll_shards": (0.0, 0.0),
    "morrowfang_broken_toll_ring_two": (0.0, 0.0),
    "morrowfang_chain_reversal_arc": (0.0, 3.40),
    "morrowfang_chain_reversal_return": (0.0, -3.40),
    "morrowfang_frenzy_rake": (0.26, 0.16),
    "morrowfang_frenzy_rake_opposite": (0.24, -0.16),
    "morrowfang_frenzy_bite": (0.30, 0.0),
    "morrowfang_frenzy_rush": (9.00, 0.0),
    "morrowfang_chain_pounce_miss": (0.40, 0.0),
    "morrowfang_shoulder_rush_wall": (0.30, 0.10),
}

# Two clips spec s16.5 requires that have no data row, because they are recoveries from an OUTCOME and
# not attack steps: the missed-pounce scramble ("Recovery on miss 1.15 s") and the wall stagger
# ("Hitting the outer wall causes a 1.5-second stagger"). C2's report names the first explicitly.
EXTRA_ATTACKS = [
    ("morrowfang.p1.chain_pounce_miss", "morrowfang_chain_pounce_miss", 1.15,
     "the miss recovery: paws skid, shoulders overshoot, head swings back"),
    ("morrowfang.p1.shoulder_rush_wall", "morrowfang_shoulder_rush_wall", 1.50,
     "1.5 s wall stagger, major Break vulnerability"),
]


def _phase_of(attack_id):
    return 2 if ".p2." in attack_id else 1


def load_attacks(path=None):
    """The 20 data-driven steps plus the 2 outcome recoveries, in a stable order."""
    path = path or ATTACK_DATA
    if not os.path.isfile(path):
        raise RuntimeError(
            "Morrowfang attack data not found: " + path + " -- the clip set is authored against C2's "
            "generated rows (clip names, tell, active windows, clip length). Generate the boss data "
            "first; do not re-transcribe the catalog here.")
    with io.open(path, "r", encoding="utf-8") as f:
        doc = json.load(f)
    out = []
    for r in doc["attacks"]:
        if r.get("bossId") != SUBJECT:
            continue
        action = r["clip"]
        actives = [[ticks(w["start"]), ticks(w["end"])] for w in r["active"]]
        last = actives[-1][1] if actives else 0
        fwd, lat = TRAVEL.get(action, (0.0, 0.0))
        out.append({
            "attackId": r["id"], "action": action, "clip": action[len(SUBJECT) + 1:],
            "phase": _phase_of(r["id"]), "tellTick": ticks(r["windUpEnd"]),
            "contactWindows": actives, "recoveryStartTick": last + 1, "ticks": ticks(r["recoveryEnd"]),
            "travel": fwd, "side": lat, "turnRate": r.get("turnRate", 0.0),
            "source": "C2 morrowfang-attacks.json", "notes": r.get("debugName", ""),
        })
    for attack_id, action, seconds, notes in EXTRA_ATTACKS:
        fwd, lat = TRAVEL.get(action, (0.0, 0.0))
        out.append({
            "attackId": attack_id, "action": action, "clip": action[len(SUBJECT) + 1:],
            "phase": _phase_of(attack_id), "tellTick": 0, "contactWindows": [],
            "recoveryStartTick": 1, "ticks": ticks(seconds), "travel": fwd, "side": lat,
            "turnRate": 0.0, "source": "spec s16.5 (no data row: an outcome recovery, not a step)",
            "notes": notes,
        })
    return out


ATTACKS = load_attacks()
ATTACK_BY_ID = {a["attackId"]: a for a in ATTACKS}
ATTACK_BY_CLIP = {a["clip"]: a for a in ATTACKS}


# ---- non-attack clips ----------------------------------------------------------------------------
# (clip, seconds, loop, kind, notes)
BODY_CLIPS = [
    ("dormant_loop", 2.60, True, "flow",
     "Dormant: the crouch under the bell arch before the fight; the pose the intro rises out of"),
    ("idle_loop", 2.20, True, "idle",
     "THE DEFAULT STATE. Phase One combat idle: breathing, weight rocking front-to-rear, chain settling."),
    ("idle_alert_loop", 1.80, True, "idle", "idle variation: head tracks, one ear flicks, forepaw scrapes once"),
    ("idle_p2_loop", 2.00, True, "idle", "Phase Two idle: shorter chain, head carried lower, collar fracture open"),
    ("walk_loop", 0.90, True, "locomotion", "lateral-sequence walk, 1.80 m per cycle"),
    ("trot_loop", 0.62, True, "locomotion", "diagonal trot, 2.60 m per cycle = 4.19 m/s (spec base move 4.2)"),
    ("run_loop", 0.48, True, "locomotion", "transverse gallop, 3.40 m per cycle = 7.08 m/s"),
    ("strafe_l_loop", 0.80, True, "locomotion", "sidestep to the hound's left (+X), 1.10 m per cycle"),
    ("strafe_r_loop", 0.80, True, "locomotion", "sidestep to the hound's right (-X), 1.10 m per cycle"),
    ("back_loop", 0.85, True, "locomotion", "backing off, 1.20 m per cycle"),
    ("turn_l", 0.55, False, "locomotion", "turn in place 90 deg left, front paws cross"),
    ("turn_r", 0.55, False, "locomotion", "turn in place 90 deg right"),
    ("intro", 4.00, False, "flow", "rises from the crouch under the bell arch, one full toll of the collar"),
    ("victory_loop", 2.40, True, "flow", "boss wins: stands over the player, head low, slow breath"),
    ("hurt_front", 0.32, False, "hurt", "flinch from a frontal hit; head snaps up, shoulders check"),
    ("hurt_left", 0.32, False, "hurt", "flinch away from the hound's left"),
    ("hurt_right", 0.32, False, "hurt", "flinch away from the hound's right"),
    ("hurt_heavy", 0.70, False, "hurt", "heavy stagger: forequarters drop, one recovery step"),
    ("break_enter", 0.60, False, "break",
     "forelegs buckle, collar slams the floor (C2: 0.6 s stagger before the punish window opens)"),
    ("break_loop", 1.00, True, "break", "downed, sideways to the player, collar ringing; loops to fill the 2.4 s punish"),
    ("break_recover", 0.90, False, "break", "pushes back up where it fell; no teleport (C2: 0.9 s get-up)"),
    ("phase_transition", 5.40, False, "flow",
     "The Collar Breaks: collar strikes the silent bell, both crack, chain shortens, amber spills (2-7 s, first view < 6 s)"),
    ("death", 2.60, False, "flow", "the toll stops: forequarters collapse forward, collar rolls, chain goes slack"),
]

# stride distance in metres per cycle for the in-place locomotion clips (the motor scales playback)
STRIDE = {
    "walk_loop": 1.80, "trot_loop": 2.60, "run_loop": 3.40,
    "strafe_l_loop": 1.10, "strafe_r_loop": 1.10, "back_loop": 1.20,
}

# non-attack clip -> the id its entry archetype is keyed by
ENTRY_CLIP_ID = {
    "idle_p2_loop": "morrowfang.p2.idle",
    "break_loop": "morrowfang.break.loop",
    "break_recover": "morrowfang.break.recover",
    "dormant_loop": "morrowfang.flow.dormant",
    "intro": "morrowfang.flow.intro",
    "idle_alert_loop": "morrowfang.idle.alert",
    "victory_loop": "morrowfang.flow.victory",
    "walk_loop": "morrowfang.loco.walk",
    "trot_loop": "morrowfang.loco.trot",
    "run_loop": "morrowfang.loco.run",
    "strafe_l_loop": "morrowfang.loco.strafe_l",
    "strafe_r_loop": "morrowfang.loco.strafe_r",
    "back_loop": "morrowfang.loco.back",
}


def entry_of(clip, attack_id=None):
    """The entry archetype of a clip (D-021): the declared exception, else `idle`."""
    key = attack_id or ENTRY_CLIP_ID.get(clip)
    return ENTRY_ARCHETYPE.get(key, ENTRY_DEFAULT) if key else ENTRY_DEFAULT


def body_seconds(clip):
    return [s for c, s, _l, _k, _n in BODY_CLIPS if c == clip][0]


def inventory():
    """Every clip: [(action_name, ticks, loop, kind, attack_row|None)] in a deterministic order."""
    out = []
    for clip, secs, loop, kind, _notes in BODY_CLIPS:
        out.append((clip_name(clip, loop), ticks(secs), loop, kind, None))
    for a in ATTACKS:
        out.append((a["action"], a["ticks"], False, "attack", a))
    return out


def required_clip_tokens():
    """Value for the armature's `bw_required_clips` custom property."""
    return [name[len(SUBJECT) + 1:] for name, _t, _l, _k, _a in inventory()]


if __name__ == "__main__":
    inv = inventory()
    print("%d clips (%d attack steps, %d body)" % (len(inv), len(ATTACKS), len(BODY_CLIPS)))
    for name, n, loop, kind, a in inv:
        entry = entry_of(name[len(SUBJECT) + 1:], a["attackId"] if a else None)
        print("%-40s %4d %-5s %-11s entry=%-13s %s"
              % (name, n, "loop" if loop else "", kind, entry,
                 ("%s" % (a["contactWindows"],)) if a else ""))
