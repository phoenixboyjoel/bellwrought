#!/usr/bin/env python
"""Tools/analyze/contact_analyzer.py - minimal contact-analysis validator and flag table (A6 section 2.3/2.4, D-011).

Run (Windows PowerShell 5.1 wrappers use the configured launcher):
    uv run --python 3.13 python Tools/analyze/contact_analyzer.py --analysis <file.analysis.json> [--report <out.md>] [--json-out <summary.json>]

Validates the "bellwrought.contact-analysis/1" schema written by ScenarioRunner (Bellwrought.Capture), recomputes the
flag counts from the per-frame flags, applies the visible-contact rule |T_hit - T_vis| <= 1 tick and the one-hit-per-instance
rule where the frame data allows it, and writes analysis.report.md.

Exit codes: 0 valid, measured, and no flags; 10 valid but one or more flags OR the contact evidence was never measured
(the wrapper fails the gate); 1 schema invalid; 2 usage/io.
Thresholds are not tunable per run (changing one is a DECISIONS.md entry). Standard library only.

Fix wave 2 (critic cycle 1, defect 3). Three additions, all of which a build with no weapon mesh used to walk past:

  * PASS is REFUSED when header.contactMethod is not "renderSocket". "simContact" means T_vis was read from the
    simulation's own HitContact tick, so |T_hit - T_vis| <= 1 is true by construction and proves nothing about what was
    on screen. Only the render-socket probe (rendered weapon sockets vs the target hurtboxes) is evidence.
  * ZERO_DAMAGE_CONTACT - a hit that resolved, played its hit-stop, sparks, impulse and impact cue, and applied 0 health
    and 0 break where the catalog says that attack on that band does more (the Grave Maul's haft band, critic defect 2).
  * EXPECTED_DAMAGE - the damage applied differs by more than 1% from what the catalog says for that attack, weapon,
    band, charge and zone. The expectation is recomputed here from Assets/Bellwrought/Data/Weapons/attacks.json, which
    the runtime never consults at capture time, so this is an independent check and not an echo of the resolver.

Fix wave 3 (critic cycle 2, defect 3 - B8). renderSocket was still not proof: the probe measured socket TRANSFORM
positions, which stay correct while the weapon MESH is not drawn at all. Three captures reported renderSocket,
contactMeasured true, contactPass true and 0 flags for swings whose blade was absent from every frame of the active
window. Two additions:

  * WEAPON_NOT_DRAWN - a hit whose visible-contact frame recorded no drawn weapon renderer
    (visibleContact.rendererDrawn false, or the hit row's renderContactDrawn false).
  * PASS is REFUSED for such a run, exactly as it is for simContact - and equally for a run in which drawn-ness was
    never recorded at all. UNKNOWN IS NOT PROOF: a document that carries no rendererDrawn anywhere (every analysis
    written before this field existed) is treated as "not proven drawn", not as "fine". Silence is not evidence.
"""

from __future__ import annotations

import argparse
import json
import sys
from collections import Counter
from pathlib import Path

SCHEMA = "bellwrought.contact-analysis/1"
CONTACT_TOLERANCE_TICKS = 1
CONTACT_SEARCH_WINDOW_TICKS = 6  # how far around T_hit to look for a visible-contact frame when no instance id is present
DAMAGE_TOLERANCE = 0.01  # 1% of the catalog value, per BALANCE; a wider band would hide a whole missing multiplier
MEASURED_CONTACT_METHOD = "renderSocket"
DEFAULT_CATALOG = Path(__file__).resolve().parents[2] / "Assets" / "Bellwrought" / "Data" / "Weapons" / "attacks.json"
BAND_KEYS = {"blade": ("blade", "bladeBreak"), "shaft": ("shaft", "shaftBreak"), "head": ("head", "headBreak"), "haft": ("haft", "haftBreak")}
KNOWN_FLAGS = (
    "CONTACT_LATE",
    "CONTACT_EARLY",
    "AUDIO_DRIFT",
    "VFX_DRIFT",
    "HITSTOP_DRIFT",
    "DOUBLE_HIT",
    "BAND_MISMATCH",
    "GHOST_HIT",
    "MISS_THROUGH",
    "BRANCH_SWITCH",
    "TRACK_ACTIVE",
    "ZERO_DAMAGE_CONTACT",
    "EXPECTED_DAMAGE",
    "NO_RENDER_CONTACT",
    "WEAPON_NOT_DRAWN",
)
HEADER_REQUIRED = {
    "buildHash": str,
    "buildProfile": str,
    "unity": str,
    "scenario": str,
    "seed": int,
    "tickHz": int,
    "resolution": list,
    "cameras": list,
}


class SchemaError(Exception):
    """Raised with a list of human-readable problems."""

    def __init__(self, problems: list[str]) -> None:
        super().__init__("; ".join(problems))
        self.problems = problems


def _is_number(value: object) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool)


def validate(doc: object) -> list[str]:
    """Return schema problems (empty list = valid)."""
    problems: list[str] = []
    if not isinstance(doc, dict):
        return ["top level must be an object"]
    if doc.get("schema") != SCHEMA:
        problems.append(f"schema must be '{SCHEMA}' (found {doc.get('schema')!r})")
    header = doc.get("header")
    if not isinstance(header, dict):
        problems.append("header must be an object")
    else:
        for key, kind in HEADER_REQUIRED.items():
            if key not in header:
                problems.append(f"header.{key} missing")
            elif kind is int and (not isinstance(header[key], int) or isinstance(header[key], bool)):
                problems.append(f"header.{key} must be an integer")
            elif kind is not int and not isinstance(header[key], kind):
                problems.append(f"header.{key} must be {kind.__name__}")
        res = header.get("resolution")
        if isinstance(res, list) and (len(res) != 2 or not all(isinstance(v, int) for v in res)):
            problems.append("header.resolution must be [width, height]")
        if isinstance(header.get("tickHz"), int) and header["tickHz"] != 60:
            problems.append(f"header.tickHz must be 60 (found {header['tickHz']})")
    frames = doc.get("frames")
    if not isinstance(frames, list):
        problems.append("frames must be a list")
    else:
        last_tick = None
        for i, frame in enumerate(frames):
            where = f"frames[{i}]"
            if not isinstance(frame, dict):
                problems.append(f"{where} must be an object")
                continue
            tick = frame.get("tick")
            if not isinstance(tick, int) or isinstance(tick, bool):
                problems.append(f"{where}.tick must be an integer")
            else:
                if last_tick is not None and tick <= last_tick:
                    problems.append(f"{where}.tick {tick} does not increase (previous {last_tick})")
                last_tick = tick
            if "t" in frame and not _is_number(frame["t"]):
                problems.append(f"{where}.t must be a number")
            hit_stop = frame.get("hitStop")
            if hit_stop is not None and (not isinstance(hit_stop, dict) or not isinstance(hit_stop.get("active"), bool)):
                problems.append(f"{where}.hitStop must be an object with boolean 'active'")
            flags = frame.get("flags", [])
            if not isinstance(flags, list) or not all(isinstance(f, str) for f in flags):
                problems.append(f"{where}.flags must be a list of strings")
            for key in ("hitEvents", "activeHitboxes", "hurtboxes", "audioEvents", "vfxEvents", "cameraRequests"):
                if key in frame and not isinstance(frame[key], list):
                    problems.append(f"{where}.{key} must be a list")
            for event in frame.get("hitEvents", []) if isinstance(frame.get("hitEvents", []), list) else []:
                if not isinstance(event, dict) or "attackInstanceId" not in event or "target" not in event:
                    problems.append(f"{where}.hitEvents entries need attackInstanceId and target")
                    break
            visible = frame.get("visibleContact")
            if visible is not None and (not isinstance(visible, dict) or not isinstance(visible.get("detected"), bool)):
                problems.append(f"{where}.visibleContact must be an object with boolean 'detected'")
            elif isinstance(visible, dict) and "rendererDrawn" in visible and not isinstance(visible["rendererDrawn"], bool):
                problems.append(f"{where}.visibleContact.rendererDrawn must be a boolean when present")
    summary = doc.get("summary")
    if not isinstance(summary, dict):
        problems.append("summary must be an object")
    else:
        if not isinstance(summary.get("contactPass"), bool):
            problems.append("summary.contactPass must be a boolean")
        sflags = summary.get("flags")
        if not isinstance(sflags, dict) or not all(isinstance(v, int) for v in sflags.values()):
            problems.append("summary.flags must be an object of integer counts")
        if "hits" in summary and (not isinstance(summary["hits"], int) or isinstance(summary["hits"], bool)):
            problems.append("summary.hits must be an integer")
    return problems


class Catalog:
    """Docs/ATTACK_CATALOG.md + BALANCE compiled to Data/Weapons/attacks.json - the design intent, read independently here."""

    def __init__(self, doc: dict) -> None:
        self.rules = doc.get("rules", {}) or {}
        self.attacks = {a["id"]: a for a in doc.get("attacks", []) if isinstance(a, dict) and "id" in a}
        self.weapons = {w["id"]: w for w in doc.get("weapons", []) if isinstance(w, dict) and "id" in w}

    @staticmethod
    def load(path: Path) -> "Catalog | None":
        try:
            return Catalog(json.loads(path.read_text(encoding="utf-8")))
        except (OSError, ValueError):
            return None

    def band_scales(self, attack: dict, band: str | None) -> list[tuple[float, float]]:
        """(damage, break) band multipliers. Unauthored bands are 1.0 (the WeaponDataGenerator default)."""
        bands = attack.get("bands") or {}
        if band is None:
            return [self._band(bands, b) for b in BAND_KEYS]
        return [self._band(bands, band)]

    @staticmethod
    def _band(bands: dict, band: str) -> tuple[float, float]:
        dmg_key, brk_key = BAND_KEYS.get(band, ("blade", "bladeBreak"))
        dmg = bands.get(dmg_key, 1.0)
        brk = bands.get(brk_key, 1.0)
        return (float(dmg), float(brk))

    @staticmethod
    def window_scales(attack: dict) -> list[tuple[float, float]]:
        """Every (damageScale, breakScale) an active window of this attack can apply; 1.0 when unauthored."""
        out = [(1.0, 1.0)]
        for w in attack.get("active", []) or []:
            if not isinstance(w, dict):
                continue
            pair = (float(w.get("damageScale", 1.0) or 1.0), float(w.get("breakScale", 1.0) or 1.0))
            if pair not in out:
                out.append(pair)
        return out

    @staticmethod
    def charged(base: float, maximum: float, charge: float) -> float:
        if not maximum or maximum <= 0:
            return base
        c = 0.0 if charge is None else max(0.0, min(1.0, float(charge)))
        return base + (maximum - base) * c

    def expected(self, hit: dict) -> list[tuple[float, float]]:
        """
        Every (health, break) pair the catalog allows for this hit, mirroring CombatResolver.RawDamage / RawBreak:
            health = HealthDamageFor(charge) * bandDamage  * zoneHealth * windowDamageScale
            break  = BreakDamageFor(charge)  * bandBreak   * weaponBreakMultiplier * zoneBreak * windowBreakScale * recovery
        A list rather than one value because a multi-window attack (maul.charged, maul.art.land) can resolve on either
        window; flagging only when the applied value matches NONE of them keeps the check free of false positives.
        """
        attack = self.attacks.get(hit.get("attackId") or "")
        if attack is None:
            return []
        weapon = self.weapons.get(attack.get("weapon") or hit.get("weapon") or "") or {}
        charge = hit.get("charge") or 0.0
        health_base = self.charged(float(attack.get("damage", 0.0)), float(attack.get("damageMax", 0.0) or 0.0), charge)
        break_base = self.charged(float(attack.get("breakDamage", 0.0)), float(attack.get("breakDamageMax", 0.0) or 0.0), charge)
        zone_h = float(hit.get("zoneHealthMultiplier", 1.0) or 0.0) if hit.get("zoneHealthMultiplier") is not None else 1.0
        zone_b = float(hit.get("zoneBreakMultiplier", 1.0) or 0.0) if hit.get("zoneBreakMultiplier") is not None else 1.0
        weapon_break = float(weapon.get("breakMultiplier", 1.0) or 1.0)
        recovery = float(self.rules.get("breakRecoverMultiplier", 1.0) or 1.0) if hit.get("targetInRecovery") else 1.0
        out: list[tuple[float, float]] = []
        for band_d, band_b in self.band_scales(attack, hit.get("band")):
            for win_d, win_b in self.window_scales(attack):
                pair = (health_base * band_d * zone_h * win_d, break_base * band_b * weapon_break * zone_b * win_b * recovery)
                if pair not in out:
                    out.append(pair)
        return out

    def best_expected(self, hit: dict) -> tuple[float, float] | None:
        """The catalog pair with the most damage - what the attack is capable of on the band it actually struck."""
        pairs = self.expected(hit)
        if not pairs:
            return None
        return max(pairs, key=lambda p: (p[0] + p[1]))


def _close(actual: float, expected: float) -> bool:
    """Within 1% of the catalog value (absolute floor so a 0-expectation compares exactly)."""
    if expected == 0.0:
        return abs(actual) <= 1e-4
    return abs(actual - expected) <= abs(expected) * DAMAGE_TOLERANCE


def _band_agreement(event: dict, contact: "dict | None") -> "str | None":
    """
    The contact that certifies a hit must be the same part of the weapon on the same hurtbox that took the damage.
    Without this a haft graze certifies a head hit, and a contact on the brass head certifies damage applied to the
    iron body - both observed in the cycle-2 captures.
    """
    if not isinstance(contact, dict):
        return None
    hit_band = event.get("band")
    vis_band = contact.get("band")
    if hit_band and vis_band and str(hit_band) != str(vis_band):
        return "BAND_MISMATCH"
    target = str(event.get("target", ""))
    hit_zone = target.split("/", 1)[1] if "/" in target else ""
    vis_zone = contact.get("zone")
    if hit_zone and vis_zone and str(hit_zone) != str(vis_zone):
        return "BAND_MISMATCH"
    return None


def check_damage(hit: dict, catalog: "Catalog | None", meter_before: float | None = None, threshold: float | None = None, tripped_break: bool = False) -> str | None:
    """
    ZERO_DAMAGE_CONTACT / EXPECTED_DAMAGE for one hit row, or None. Guarded and perfect-guard rows take the resolver's
    guard path (residual fraction, no break intake) and are out of scope here.
    """
    if catalog is None or hit.get("guarded") or hit.get("perfect"):
        return None
    if not hit.get("attackId"):
        return None  # a row the runner could not name; the schema check reports the gap, not this rule
    pairs = catalog.expected(hit)
    if not pairs:
        return None
    health = float(hit.get("healthDamage") or 0.0)
    brk = float(hit.get("breakDamage") or 0.0)
    if health == 0.0 and brk == 0.0:
        # Compare against what the ATTACK can do on any of its bands, not against the band it happened to strike. The
        # maul's Burial Stroke resolving on its haft is 0/0 "correctly" for that band - and that is the defect: the hit
        # consumed the once-per-target instance and played a full hit-stop, spark, impulse and impact cue for nothing,
        # while the head that was 0.5 m further along the same swing would have applied 70/126.7.
        any_band = dict(hit)
        any_band["band"] = None
        across = catalog.expected(any_band) or pairs
        best = max(across, key=lambda p: (p[0] + p[1]))
        return "ZERO_DAMAGE_CONTACT" if (best[0] > 0.0 or best[1] > 0.0) else None
    # Break intake is capped by what is left under the threshold, and is 0 once the meter is already pinned there
    # (the post-Break lockout). Both are the resolver behaving correctly, not a mismatch.
    headroom = None
    if threshold is not None and meter_before is not None:
        headroom = max(0.0, threshold - meter_before)
    for exp_h, exp_b in pairs:
        capped_b = exp_b if headroom is None else min(exp_b, headroom)
        if _close(health, exp_h) and _close(brk, capped_b):
            return None
        # The hit that trips the Break: the remainder it fills is not observable at frame resolution, so require
        # only that the health damage is right and the break did not exceed the catalog.
        if tripped_break and _close(health, exp_h) and brk <= exp_b * (1.0 + DAMAGE_TOLERANCE):
            return None
    return "EXPECTED_DAMAGE"


def _boss_break(frame: dict) -> "float | None":
    boss = frame.get("boss")
    if not isinstance(boss, dict):
        return None
    value = boss.get("break")
    return None if value is None else float(value)


def _break_meter_before(doc: dict, tick: int) -> "float | None":
    """The Break meter on the last frame BEFORE this hit applied (the headroom the hit could still fill)."""
    best = None
    best_tick = None
    for frame in doc.get("frames", []):
        ft = frame.get("tick")
        if ft is None or ft >= tick:
            continue
        value = _boss_break(frame)
        if value is None:
            continue
        if best_tick is None or ft > best_tick:
            best, best_tick = value, ft
    return best


def _break_tripped_at(doc: dict, tick: int) -> bool:
    """True when the boss entered its Break stagger on this tick, i.e. this hit is the one that broke it."""
    state_now = None
    state_prev = None
    prev_tick = None
    for frame in doc.get("frames", []):
        boss = frame.get("boss")
        if not isinstance(boss, dict):
            continue
        ft = frame.get("tick")
        if ft == tick:
            state_now = str(boss.get("state", ""))
        elif ft is not None and ft < tick and (prev_tick is None or ft > prev_tick):
            state_prev, prev_tick = str(boss.get("state", "")), ft
    return state_now == "Stagger" and state_prev != "Stagger"


def _break_threshold(doc: dict) -> "float | None":
    """The threshold, inferred as the highest meter the run reaches. None when the run never Breaks."""
    peak = None
    broke = False
    for frame in doc.get("frames", []):
        value = _boss_break(frame)
        if value is not None and (peak is None or value > peak):
            peak = value
        boss = frame.get("boss")
        if isinstance(boss, dict) and str(boss.get("state", "")) in ("Stagger", "RiposteWindow"):
            broke = True
    return peak if (broke and peak) else None


def _drawn_by_tick(frames: list) -> "dict[int, bool]":
    """
    tick -> "was a weapon renderer actually being drawn on that frame", from visibleContact.rendererDrawn.

    A tick is ABSENT from this map when the frame did not record the fact - which is every frame of every analysis
    written before the field existed. Absent must never be read as True by any caller; see _hit_drawn.
    """
    out: dict[int, bool] = {}
    for frame in frames:
        visible = frame.get("visibleContact")
        if not isinstance(visible, dict):
            continue
        drawn = visible.get("rendererDrawn")
        if isinstance(drawn, bool) and isinstance(frame.get("tick"), int):
            out[frame["tick"]] = drawn
    return out


def _hit_drawn(event: dict, t_vis: "int | None", drawn_ticks: "dict[int, bool]") -> "bool | None":
    """
    True / False / None (= never recorded) for "was the weapon drawn on this hit's contact frame".

    The writer pins the fact on the hit row itself (renderContactDrawn) at the frame that first recorded the render
    contact for that attack instance; the per-frame map is the fallback for the frame this analyzer independently
    chose as T_vis. None is returned only when neither source carries the fact, and None is never treated as proof.
    """
    recorded = event.get("renderContactDrawn")
    if isinstance(recorded, bool):
        return recorded
    if t_vis is not None and t_vis in drawn_ticks:
        return drawn_ticks[t_vis]
    return None


def analyse(doc: dict, catalog: "Catalog | None" = None) -> dict:
    """Recompute flags from frame data. Returns the analysis summary."""
    frames = doc["frames"]
    break_threshold = _break_threshold(doc)
    method_render_socket = str(doc.get("header", {}).get("contactMethod", "")) == MEASURED_CONTACT_METHOD
    frame_flags: Counter[str] = Counter()
    for frame in frames:
        for flag in frame.get("flags", []):
            frame_flags[flag] += 1

    # Visible-contact rule per hit event: T_vis is the FIRST tick this attack instance was in contact - never the tick
    # nearest the outcome, which is what made the gate unable to fail (cycle 2).
    visible_by_instance: dict[object, list[int]] = {}
    visible_ticks: list[int] = []
    contact_by_tick: dict[int, dict] = {}
    for frame in frames:
        visible = frame.get("visibleContact")
        if isinstance(visible, dict) and visible.get("detected") is True:
            visible_ticks.append(frame["tick"])
            contact_by_tick.setdefault(frame["tick"], visible)
            inst = visible.get("attackInstanceId")
            if inst is not None:
                visible_by_instance.setdefault(inst, []).append(frame["tick"])

    drawn_ticks = _drawn_by_tick(frames)

    hits: list[dict] = []
    seen_pairs: Counter[tuple] = Counter()
    computed: Counter[str] = Counter()
    drawn_counts = {"drawn": 0, "notDrawn": 0, "unknown": 0}
    for frame in frames:
        for event in frame.get("hitEvents", []):
            t_hit = frame["tick"]
            inst = event.get("attackInstanceId")
            target = str(event.get("target", ""))
            owner = target.split("/")[0] if target else ""
            pair = (inst, owner)
            seen_pairs[pair] += 1
            if seen_pairs[pair] == 2:
                computed["DOUBLE_HIT"] += 1
            # Prefer the engine's own per-hit renderContactTick (the first contact it saw for this instance); else the
            # earliest instance-matched contact tick. There is deliberately no any-instance fallback: crediting a hit
            # with a neighbouring attack's contact is how a run full of interpenetration scored a perfect zero.
            t_vis = None
            recorded = event.get("renderContactTick")
            if isinstance(recorded, (int, float)) and not isinstance(recorded, bool):
                t_vis = int(recorded)
            else:
                candidates = visible_by_instance.get(inst)
                if candidates:
                    t_vis = min(candidates)
                elif method_render_socket:
                    # The run measured render sockets and recorded no contact at all for this instance. That is the
                    # finding, not a gap to fill with someone else's contact.
                    computed["NO_RENDER_CONTACT"] += 1
            delta = None if t_vis is None else t_hit - t_vis
            verdict = "no-visible-contact-data"
            if delta is not None:
                if delta > CONTACT_TOLERANCE_TICKS:
                    computed["CONTACT_LATE"] += 1
                    verdict = "CONTACT_LATE"
                elif -delta > CONTACT_TOLERANCE_TICKS:
                    computed["CONTACT_EARLY"] += 1
                    verdict = "CONTACT_EARLY"
                else:
                    verdict = "ok"
            band_flag = _band_agreement(event, contact_by_tick.get(t_vis) if t_vis is not None else None)
            if band_flag:
                computed[band_flag] += 1
                verdict = band_flag if verdict in ("ok", "no-visible-contact-data") else verdict + "+" + band_flag

            # Was there a weapon on screen at the moment this contact was recorded? Socket transforms are correct while
            # the mesh is culled, so a "measured" contact with no drawn renderer is a measurement of nothing (B8).
            drawn = _hit_drawn(event, t_vis, drawn_ticks)
            if drawn is True:
                drawn_counts["drawn"] += 1
            elif drawn is False:
                drawn_counts["notDrawn"] += 1
                computed["WEAPON_NOT_DRAWN"] += 1
                verdict = "WEAPON_NOT_DRAWN" if verdict in ("ok", "no-visible-contact-data") else verdict + "+WEAPON_NOT_DRAWN"
            else:
                drawn_counts["unknown"] += 1
            meter_before = _break_meter_before(doc, t_hit)
            damage_flag = check_damage(event, catalog, meter_before, break_threshold, _break_tripped_at(doc, t_hit))
            if damage_flag:
                computed[damage_flag] += 1
                verdict = damage_flag if verdict in ("ok", "no-visible-contact-data") else verdict + "+" + damage_flag
            expected = catalog.best_expected(event) if catalog else None
            hits.append(
                {
                    "tick": t_hit,
                    "attackInstanceId": inst,
                    "attackId": event.get("attackId"),
                    "band": event.get("band"),
                    "target": target,
                    "healthDamage": event.get("healthDamage"),
                    "breakDamage": event.get("breakDamage"),
                    "expectedHealth": None if expected is None else round(expected[0], 4),
                    "expectedBreak": None if expected is None else round(expected[1], 4),
                    "guarded": event.get("guarded"),
                    "perfect": event.get("perfect"),
                    "tVis": t_vis,
                    "deltaTicks": delta,
                    "weaponDrawn": drawn,
                    "verdict": verdict,
                }
            )

    runner_flags = Counter({k: int(v) for k, v in doc["summary"].get("flags", {}).items()})
    merged: dict[str, int] = {}
    for flag in sorted(set(KNOWN_FLAGS) | set(frame_flags) | set(runner_flags) | set(computed)):
        merged[flag] = max(frame_flags.get(flag, 0), runner_flags.get(flag, 0), computed.get(flag, 0))
    mismatches = []
    for flag, count in merged.items():
        sources = {"frames": frame_flags.get(flag, 0), "summary": runner_flags.get(flag, 0), "analyzer": computed.get(flag, 0)}
        if len({v for v in sources.values() if v}) > 1 or (count and any(v == 0 for v in sources.values() if flag in KNOWN_FLAGS[:2] or flag == "DOUBLE_HIT")):
            mismatches.append({"flag": flag, **sources})

    deltas = [h["deltaTicks"] for h in hits if h["deltaTicks"] is not None]
    total_flags = sum(merged.values())
    # The contact evidence is only evidence when it was measured on the rendered frame. simContact reads T_vis from the
    # simulation's own contact tick, so the |T_hit - T_vis| rule is a tautology: refuse PASS instead of reporting one.
    contact_method = str(doc["header"].get("contactMethod") or "simContact")
    measured = contact_method == MEASURED_CONTACT_METHOD
    refusals: list[str] = []
    if not measured:
        refusals.append(
            f"contactMethod is '{contact_method}', not '{MEASURED_CONTACT_METHOD}': T_vis was taken from the simulation, "
            "not measured on the rendered frame, so no visible-contact claim in this run is evidence"
        )
    # A weapon whose sockets are in the right place but whose mesh is not drawn is not a visible contact. Refuse the run
    # the same way simContact is refused: on proof of absence, AND on absence of proof (B8).
    visibility_recorded = bool(drawn_ticks) or drawn_counts["drawn"] + drawn_counts["notDrawn"] > 0
    if drawn_counts["notDrawn"]:
        refusals.append(
            f"{drawn_counts['notDrawn']} hit(s) recorded a visible contact on a frame with NO drawn weapon renderer "
            "(WEAPON_NOT_DRAWN): the sockets were measured, the weapon was not on screen"
        )
    if measured and not visibility_recorded:
        refusals.append(
            "no frame records whether the weapon was being drawn (visibleContact.rendererDrawn is absent throughout): "
            "this run predates the drawn-check, and unknown is treated as NOT PROVEN DRAWN, not as drawn"
        )
    elif drawn_counts["unknown"]:
        refusals.append(
            f"{drawn_counts['unknown']} hit(s) have no drawn-weapon evidence on their contact frame: not proven drawn"
        )
    if catalog is None:
        refusals.append("attack catalog not found: ZERO_DAMAGE_CONTACT and EXPECTED_DAMAGE could not be checked")
    return {
        "schema": "bellwrought.contact-analysis-summary/1",
        "scenario": doc["header"]["scenario"],
        "seed": doc["header"]["seed"],
        "buildHash": doc["header"]["buildHash"],
        "frames": len(frames),
        "hits": len(hits),
        "hitsWithVisibleContact": len(deltas),
        "meanContactDeltaTicks": (sum(deltas) / len(deltas)) if deltas else None,
        "maxAbsContactDeltaTicks": max((abs(d) for d in deltas), default=None),
        "flags": merged,
        "totalFlags": total_flags,
        "contactMethod": contact_method,
        "contactMeasured": measured,
        "renderSocketFrames": doc["header"].get("renderSocketFrames"),
        "rendererVisibilityRecorded": visibility_recorded,
        "rendererVisibilityFrames": doc["header"].get("rendererVisibilityFrames"),
        "rendererUndrawnFrames": doc["header"].get("rendererUndrawnFrames"),
        "rendererVisibilityCamera": doc["header"].get("rendererVisibilityCamera"),
        "hitsWithDrawnWeapon": drawn_counts["drawn"],
        "hitsWithoutDrawnWeapon": drawn_counts["notDrawn"],
        "hitsDrawnUnknown": drawn_counts["unknown"],
        "damageChecked": catalog is not None,
        "refusals": refusals,
        "contactPass": total_flags == 0 and not refusals,
        "runnerContactPass": bool(doc["summary"].get("contactPass")),
        "flagSourceMismatches": mismatches,
        "hitTable": hits,
    }


def render_report(summary: dict, analysis_path: Path) -> str:
    verdict = "PASS" if summary["contactPass"] else "FAIL"
    lines = [
        f"# Contact analysis - {summary['scenario']} - {verdict}",
        "",
        f"- analysis: `{analysis_path}`",
        f"- build: {summary['buildHash']}  seed: {summary['seed']}  frames: {summary['frames']}",
        f"- hits: {summary['hits']} (with visible-contact data: {summary['hitsWithVisibleContact']})"
        f"  mean delta: {summary['meanContactDeltaTicks']}  max |delta|: {summary['maxAbsContactDeltaTicks']} ticks",
        f"- rule: |T_hit - T_vis| <= {CONTACT_TOLERANCE_TICKS} tick at 60 Hz; runner contactPass = {summary['runnerContactPass']}",
        f"- contact method: `{summary['contactMethod']}` (measured on the rendered frame: {summary['contactMeasured']});"
        f" catalog damage checked: {summary['damageChecked']}",
        f"- weapon drawn on the contact frame: {summary['hitsWithDrawnWeapon']} hit(s) yes,"
        f" {summary['hitsWithoutDrawnWeapon']} no, {summary['hitsDrawnUnknown']} not recorded"
        f"  (drawn-check present in this run: {summary['rendererVisibilityRecorded']};"
        f" frustum camera: {summary['rendererVisibilityCamera']})",
        "",
        "## Flags",
        "",
        "| flag | count |",
        "|---|---|",
    ]
    lines += [f"| {flag} | {count} |" for flag, count in summary["flags"].items()]
    if summary["flagSourceMismatches"]:
        lines += ["", "## Flag source mismatches (frames vs summary vs analyzer)", "", "| flag | frames | summary | analyzer |", "|---|---|---|---|"]
        lines += [f"| {m['flag']} | {m['frames']} | {m['summary']} | {m['analyzer']} |" for m in summary["flagSourceMismatches"]]
    if summary["refusals"]:
        lines += ["", "## PASS refused", ""]
        lines += [f"- {r}" for r in summary["refusals"]]
    lines += [
        "",
        "## Hits",
        "",
        "| tick | instance | attack | band | target | health | expected | break | expected | guarded | perfect | T_vis | delta | drawn | verdict |",
        "|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|",
    ]
    lines += [
        f"| {h['tick']} | {h['attackInstanceId']} | {h['attackId']} | {h['band']} | {h['target']} | {h['healthDamage']} | {h['expectedHealth']}"
        f" | {h['breakDamage']} | {h['expectedBreak']} | {h['guarded']} | {h['perfect']} | {h['tVis']} | {h['deltaTicks']}"
        f" | {'not recorded' if h['weaponDrawn'] is None else h['weaponDrawn']} | {h['verdict']} |"
        for h in summary["hitTable"]
    ]
    reason = f"{summary['totalFlags']} flag(s)"
    if summary["refusals"]:
        reason += f", {len(summary['refusals'])} refusal(s)"
    lines += ["", f"Result: {verdict} ({reason})", ""]
    return "\n".join(lines)


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="BELLWROUGHT contact-analysis validator")
    parser.add_argument("--analysis", required=True, help="path to <scenario>_t<nn>.analysis.json")
    parser.add_argument("--report", default=None, help="markdown report path (default: beside the analysis as .analysis.report.md)")
    parser.add_argument("--json-out", default=None, help="write the computed summary JSON here")
    parser.add_argument("--catalog", default=None, help=f"attack catalog json (default: {DEFAULT_CATALOG})")
    try:
        args = parser.parse_args(argv)
    except SystemExit:
        return 2
    analysis_path = Path(args.analysis)
    if not analysis_path.is_file():
        print(f"ERROR analysis file not found: {analysis_path}", file=sys.stderr)
        return 2
    try:
        doc = json.loads(analysis_path.read_text(encoding="utf-8"))
    except (OSError, ValueError) as exc:
        print(f"ERROR cannot read JSON: {exc}", file=sys.stderr)
        return 1
    problems = validate(doc)
    if problems:
        print(f"SCHEMA INVALID ({len(problems)} problem(s)):")
        for p in problems:
            print(f"  - {p}")
        return 1
    catalog_path = Path(args.catalog) if args.catalog else DEFAULT_CATALOG
    catalog = Catalog.load(catalog_path)
    if catalog is None:
        print(f"WARNING attack catalog not readable at {catalog_path}: damage checks are skipped and PASS is refused", file=sys.stderr)
    summary = analyse(doc, catalog)
    report_path = Path(args.report) if args.report else analysis_path.with_name(analysis_path.name.replace(".analysis.json", "") + ".analysis.report.md")
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(render_report(summary, analysis_path), encoding="utf-8")
    if args.json_out:
        Path(args.json_out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.json_out).write_text(json.dumps(summary, indent=2), encoding="utf-8")
    flag_line = ", ".join(f"{k}={v}" for k, v in summary["flags"].items() if v)
    print(
        f"ANALYSIS {summary['scenario']} frames={summary['frames']} hits={summary['hits']} flags={summary['totalFlags']}"
        f" method={summary['contactMethod']} drawn={summary['hitsWithDrawnWeapon']}/notDrawn={summary['hitsWithoutDrawnWeapon']}"
        f"/unknown={summary['hitsDrawnUnknown']} {('(' + flag_line + ')') if flag_line else ''}"
    )
    for refusal in summary["refusals"]:
        print(f"REFUSED {refusal}")
    print(f"REPORT {report_path}")
    return 0 if summary["contactPass"] else 10


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
