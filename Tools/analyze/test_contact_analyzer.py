#!/usr/bin/env python
"""Self-test for Tools/analyze/contact_analyzer.py. Standard library only, no Unity, no engine.

Run:
    uv run --python 3.13 python Tools/analyze/test_contact_analyzer.py

Three jobs:
  1. Fix wave 4 (Wave H, H6) - T_vis is window-bounded and band-matched. The wind-up graze must stop being scored as
     a late hit, AND the rule must still be able to fail four different ways. A gate that cannot return a negative is
     worthless; this project has re-ticked a row twice on evidence that was not evidence.
  2. B8 (fix wave 3) - the analyzer must REFUSE a run whose hits had no drawn weapon on their contact frame, and must
     equally refuse a run that never recorded the fact. Unknown is not proof.
  3. Regression pins for everything that was already there and must not be weakened to make a run pass: the simContact
     refusal, DOUBLE_HIT, ZERO_DAMAGE_CONTACT, EXPECTED_DAMAGE, Break-intake capping and the tripped-Break allowance.
"""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from contact_analyzer import (  # noqa: E402
    KNOWN_FLAGS,
    NON_FATAL_FLAGS,
    Catalog,
    analyse,
    check_damage,
    validate,
)

# vigil.light1 as the catalog actually carries it: wind-up ends at 0.16 s, the single active window is
# [0.21, 0.32) s = ticks [12.6, 19.2), i.e. 6.6 ticks long. An attack started at tick 83 opens its window at 96.
VIGIL = {
    "attacks": [{
        "id": "vigil.light1", "weapon": "vigil_blade", "damage": 22.0, "breakDamage": 18.0,
        "windUpEnd": 0.16, "active": [{"start": 0.21, "end": 0.32}],
    }],
    "weapons": [{"id": "vigil_blade", "breakMultiplier": 1.0}],
}
# A glaive-shaped row: the Blade band is the damaging one and the Shaft scales 0.8, so a hit that certifies on the
# shaft has NOT shown the damaging band (B9's blade-unreachable defect).
GLAIVE = {
    "attacks": [{
        "id": "glaive.light1", "weapon": "thorn_glaive", "damage": 16.0, "breakDamage": 10.8,
        "windUpEnd": 0.14, "active": [{"start": 0.2, "end": 0.3}],
        "bands": {"authored": True, "blade": 1.0, "bladeBreak": 1.0, "shaft": 0.8, "shaftBreak": 0.8,
                  "head": 1.0, "headBreak": 1.0, "haft": 1.0, "haftBreak": 1.0},
    }],
    "weapons": [{"id": "thorn_glaive", "breakMultiplier": 1.0}],
}
WINDOW_OPEN = 96


def header(**over) -> dict:
    base = {
        "buildHash": "git:0123456",
        "buildProfile": "QACapture",
        "unity": "6000.3.21f1",
        "scenario": "player-vigil-full-kit",
        "seed": 1,
        "tickHz": 60,
        "resolution": [1920, 1080],
        "cameras": ["gameplay", "side", "front34", "hitbox", "root"],
        "contactMethod": "renderSocket",
        "renderSocketFrames": 3,
        "rendererVisibilityFrames": 3,
        "rendererUndrawnFrames": 0,
        "rendererVisibilityCamera": "gameplay",
    }
    base.update(over)
    return base


def hit_event(**over) -> dict:
    base = {
        "attackInstanceId": 4294967297,
        "attackIdHash": 1436430837,
        "attackId": "vigil.light1",
        "weapon": "vigil_blade",
        "target": "practice_effigy/body",
        "healthDamage": 22.0,
        "breakDamage": 18.0,
        "guarded": False,
        "perfect": False,
        "band": "blade",
        "charge": 0.0,
        "zoneHealthMultiplier": 1.0,
        "zoneBreakMultiplier": 1.0,
        "targetInRecovery": False,
        "renderContactTick": 83,
        "renderToOutcomeTicks": 1,
    }
    base.update(over)
    return base


def active_hitbox(instance: int = 4294967297, attack_id: str = "vigil.light1", window_tick: int = 0) -> dict:
    return {
        "owner": "player", "attackIdHash": 1436430837, "attackId": attack_id,
        "attackInstanceId": instance, "shape": "capsule", "radius": 0.09, "swept": True,
        "band": "blade", "link": 0, "activeWindowTick": window_tick,
    }


def contact(tick: int, *, drawn: "bool | None" = True, band: str = "blade", zone: str = "body",
            instance: int = 4294967297, rows: "list[dict] | None" = None) -> dict:
    """One frame carrying a rendered contact. `rows` switches to the fix-wave-4 per-frame contacts ARRAY."""
    visible: dict = {"detected": True, "method": "renderSocket", "socketCount": 4, "attackInstanceId": instance}
    if drawn is not None:
        visible.update({"rendererDrawn": drawn, "rendererCount": 1, "renderersEnabled": 1,
                        "renderersDrawn": 1 if drawn else 0, "rendererInGameplayFrustum": drawn})
    if rows is None:
        visible.update({"band": band, "zone": zone, "link": 1, "hurtbox": 0, "attackId": "vigil.light1"})
    else:
        visible["contacts"] = [{"attackInstanceId": instance, "attackId": "vigil.light1", **row} for row in rows]
    return {"tick": tick, "flags": [], "hitStop": {"active": False}, "visibleContact": visible}


def document(drawn: "bool | None", *, method: str = "renderSocket", extra_hits: "list[dict] | None" = None,
             outcome_tick: int = WINDOW_OPEN, contacts: "list[dict] | None" = None,
             windows: "list[dict] | None" = None, summary_flags: "dict | None" = None,
             event_over: "dict | None" = None) -> dict:
    """
    A run in the shape the engine writes: the attack starts at 83, grazes the target during its wind-up, the active
    window opens at 96, and the outcome lands inside it. The wind-up graze at 83 is the artefact that made the
    shipped rule report a 13-tick CONTACT_LATE on every vigil hit in 2026-09-06_a0f45d1.
    """
    event = hit_event(**(event_over or {}))
    event["renderToOutcomeTicks"] = outcome_tick - 83
    if drawn is not None:
        event["renderContactDrawn"] = drawn
    events = [event] + (extra_hits or [])
    by_tick: dict[int, dict] = {60: {"tick": 60, "flags": [], "hitStop": {"active": False}}}
    for frame in (contacts if contacts is not None else [contact(83, drawn=drawn, zone="head")]):
        by_tick[frame["tick"]] = frame
    outcome = by_tick.setdefault(outcome_tick, {"tick": outcome_tick, "flags": [], "hitStop": {"active": False}})
    outcome["hitEvents"] = events
    if windows is None:
        outcome["activeHitboxes"] = [active_hitbox(window_tick=outcome_tick - WINDOW_OPEN)]
    elif windows:
        outcome["activeHitboxes"] = windows
    frames = [by_tick[t] for t in sorted(by_tick)]
    return {
        "schema": "bellwrought.contact-analysis/1",
        "header": header(contactMethod=method),
        "frames": frames,
        "summary": {"contactPass": True, "hits": len(events), "flags": {f: 0 for f in KNOWN_FLAGS} | (summary_flags or {})},
    }


class WindowBoundedTVis(unittest.TestCase):
    """Fix wave 4: T_vis is the earliest contact INSIDE the credited active window, on the damaging band."""

    def test_the_windup_graze_is_not_a_late_hit(self):
        """
        The whole finding, in one assertion. The blade grazes past at tick 83 during the raise; the window opens at
        96 and the damage resolves at 96. The shipped rule called that 13 ticks late. It is zero.
        """
        doc = document(True, contacts=[contact(83, zone="head"), contact(WINDOW_OPEN)])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["flags"]["CONTACT_LATE"], 0, "the wind-up length is not a hit-registration delay")
        self.assertEqual(summary["hitTable"][0]["tVis"], WINDOW_OPEN)
        self.assertEqual(summary["hitTable"][0]["deltaTicks"], 0)
        self.assertEqual(summary["hitTable"][0]["tVisRecorded"], 83, "the shipped value is still reported beside it")
        self.assertEqual(summary["hitTable"][0]["verdict"], "ok")

    def test_the_windup_graze_is_counted_and_never_fatal(self):
        doc = document(True, contacts=[contact(83, zone="head"),
                                       contact(WINDOW_OPEN, rows=[{"band": "blade", "zone": "body"}])])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["flags"]["PREWINDOW_INTERPENETRATION"], 1, "it is named, not hidden")
        self.assertIn("PREWINDOW_INTERPENETRATION", NON_FATAL_FLAGS)
        self.assertEqual(summary["totalFlags"], 0, "and it does not fail the gate on its own")
        self.assertEqual(summary["prewindowInterpenetration"]["earliestLeadTicksByAttack"]["vigil.light1"], 13)
        self.assertTrue(summary["contactPass"], f"refusals: {summary['refusals']}")

    def test_a_genuinely_late_contact_still_fails(self):
        """The negative the gate exists for: the weapon arrives, the damage lands three ticks later."""
        doc = document(True, outcome_tick=WINDOW_OPEN + 3,
                       contacts=[contact(83, zone="head"), contact(WINDOW_OPEN)])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["hitTable"][0]["deltaTicks"], 3)
        self.assertEqual(summary["flags"]["CONTACT_LATE"], 1)
        self.assertFalse(summary["contactPass"])

    def test_a_contact_after_the_outcome_is_contact_early(self):
        """Damage before the weapon arrives - the fairness bug the nearest-match rule could never see."""
        doc = document(True, contacts=[contact(WINDOW_OPEN + 4)])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["hitTable"][0]["deltaTicks"], -4)
        self.assertEqual(summary["flags"]["CONTACT_EARLY"], 1)
        self.assertFalse(summary["contactPass"])

    def test_only_a_pass_through_band_in_the_window_is_a_hard_fail(self):
        """
        B9's glaive: the baked clip holds the weapon near-vertical, the Blade band never reaches, every hit lands on
        Shaft. Under every earlier rule that scored a quiet zero.
        """
        event = {"attackId": "glaive.light1", "weapon": "thorn_glaive", "band": "shaft",
                 "healthDamage": 16.0, "breakDamage": 10.8}
        doc = document(True, event_over=event, contacts=[contact(WINDOW_OPEN, band="shaft")],
                       windows=[active_hitbox(attack_id="glaive.light1")])
        summary = analyse(doc, Catalog(GLAIVE))
        self.assertEqual(summary["flags"]["NO_RENDER_CONTACT_IN_WINDOW"], 1,
                         "the damaging band never visually reached the charged hurtbox")
        self.assertIsNone(summary["hitTable"][0]["tVis"], "an uncertified hit must not carry a delta")
        self.assertIsNone(summary["hitTable"][0]["deltaTicks"])
        self.assertEqual(summary["flags"]["BAND_MISMATCH"], 1, "and the resolver charged a band that cannot hurt")
        self.assertFalse(summary["contactPass"])

    def test_a_contact_on_the_wrong_hurtbox_is_a_band_mismatch(self):
        """The damaging band reached something in the window - just not the hurtbox the resolver charged."""
        doc = document(True, contacts=[contact(WINDOW_OPEN, zone="head")])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["flags"]["BAND_MISMATCH"], 1)
        self.assertEqual(summary["hitTable"][0]["tVis"], WINDOW_OPEN, "the delta is still reported")
        self.assertFalse(summary["contactPass"])

    def test_the_per_frame_array_beats_the_deepest_overlap(self):
        """
        P1, the capture-side prerequisite. The maul's long haft crosses the wide body capsule two ticks before its
        compact head reaches the head capsule; the deepest overlap wins the frame, so the single-contact record
        certified head damage with a haft graze. With the array both are present and the rule picks the right one.
        """
        rows = [{"band": "haft", "zone": "body", "link": 0, "hurtbox": 0, "depth": -0.21},
                {"band": "blade", "zone": "body", "link": 1, "hurtbox": 1, "depth": -0.04}]
        doc = document(True, contacts=[contact(WINDOW_OPEN, rows=rows)])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertTrue(summary["perFrameContactArray"], "the document is recognised as carrying the array")
        self.assertEqual(summary["hitTable"][0]["tVis"], WINDOW_OPEN)
        self.assertEqual(summary["flags"]["BAND_MISMATCH"], 0, "the blade/body row certifies the blade/body hit")
        self.assertTrue(summary["contactPass"], f"refusals: {summary['refusals']}")

    def test_a_single_contact_per_frame_document_cannot_pass(self):
        """Every capture written before fix wave 4 keeps only the deepest overlap: a lossy record cannot certify."""
        doc = document(True, contacts=[contact(WINDOW_OPEN)])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertFalse(summary["perFrameContactArray"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("lossy record" in r for r in summary["refusals"]), summary["refusals"])

    def test_a_hit_with_no_reconstructable_window_is_refused(self):
        """No activeHitboxes row for the instance: the rule was not applied, so no PASS may be reported."""
        doc = document(True, contacts=[contact(WINDOW_OPEN)], windows=[])
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["hitsWithoutWindowData"], 1)
        self.assertEqual(summary["hitTable"][0]["verdict"], "no-active-window-data")
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("no reconstructable active window" in r for r in summary["refusals"]), summary["refusals"])

    def test_an_attack_missing_from_every_catalog_is_refused(self):
        doc = document(True, contacts=[contact(WINDOW_OPEN)])
        summary = analyse(doc, Catalog({}))
        self.assertEqual(summary["unknownAttackIds"], ["vigil.light1"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("not found in any loaded catalog" in r for r in summary["refusals"]), summary["refusals"])

    def test_repeated_instance_ids_get_their_own_window(self):
        """
        Attack instance ids are NOT unique across a run: an arena that retries in place restarts the boss machine's
        numbering. 2026-09-21's Morrowfang capture carries instance 12884901889 at tick 361 and again at 1890.
        """
        doc = document(True, contacts=[contact(WINDOW_OPEN)])
        second_tick = WINDOW_OPEN + 500
        later = contact(second_tick)
        later["activeHitboxes"] = [active_hitbox()]
        later["hitEvents"] = [hit_event(renderContactTick=None, renderToOutcomeTicks=None)]
        doc["frames"].append(later)
        summary = analyse(doc, Catalog(VIGIL))
        windows = [h["window"] for h in summary["hitTable"]]
        self.assertEqual(windows, [f"{WINDOW_OPEN}-{WINDOW_OPEN + 7}", f"{WINDOW_OPEN + 500}-{WINDOW_OPEN + 507}"],
                         "the second outcome is scored against the second opening, not the first")
        self.assertEqual(summary["flags"]["CONTACT_LATE"], 0)
        self.assertEqual(summary["flags"]["NO_RENDER_CONTACT"], 0)

    def test_a_boss_subject_block_is_read_and_scored(self):
        """
        §16.10 scores MORROWFANG. The boss swings with its own rig, so its measurement arrives in the per-subject
        `visibleContacts` array; if the analyzer only read `visibleContact` the boss's hits would still all report
        NO_RENDER_CONTACT, which is exactly what the 2026-09-21 evidence run did for want of an instrument.
        """
        boss_hit = hit_event(attackId="morrowfang.p1.bell_jaw_snap", band="head", target="player/body",
                             healthDamage=15.0, breakDamage=0.0, renderContactTick=None, renderToOutcomeTicks=None)
        boss_contact = {"attackInstanceId": 4294967297, "attackId": "morrowfang.p1.bell_jaw_snap",
                        "band": "head", "zone": "body", "link": 0, "part": "Jaw_AB", "hurtbox": 0, "depth": -0.05}
        frame = {"tick": WINDOW_OPEN, "flags": [], "hitStop": {"active": False},
                 "visibleContacts": [
                     {"detected": False, "method": "renderSocket", "subject": "player", "socketCount": 4,
                      "rendererDrawn": True, "contacts": []},
                     {"detected": True, "method": "renderSocket", "subject": "Morrowfang", "socketCount": 13,
                      "rendererDrawn": True, "contacts": [boss_contact]},
                 ]}
        doc = document(True, contacts=[frame], event_over={}, windows=[
            active_hitbox(attack_id="morrowfang.p1.bell_jaw_snap")])
        outcome = doc["frames"][-1]
        outcome["hitEvents"] = [boss_hit]
        catalog = Catalog(VIGIL).merge(Catalog({"attacks": [{
            "id": "morrowfang.p1.bell_jaw_snap", "damage": 15.0, "breakDamage": 0.0,
            "active": [{"start": 0.42, "end": 0.54}], "bands": {"authored": False},
        }]}))
        summary = analyse(doc, catalog)
        self.assertTrue(summary["perFrameContactArray"])
        self.assertEqual(summary["flags"]["NO_RENDER_CONTACT"], 0, "the boss's own contact was found")
        self.assertEqual(summary["hitTable"][0]["tVis"], WINDOW_OPEN)
        self.assertEqual(summary["hitTable"][0]["deltaTicks"], 0)
        self.assertEqual(summary["hitTable"][0]["verdict"], "ok")

    def test_boss_catalogs_are_merged_so_a_boss_run_can_be_scored(self):
        """Section 16.10 names Morrowfang. Its attack ids are not in attacks.json, and an unknown attack has no rule."""
        player = Catalog(VIGIL)
        boss = Catalog({"attacks": [{"id": "morrowfang.p1.bell_jaw_snap", "damage": 15.0,
                                     "active": [{"start": 0.42, "end": 0.54}],
                                     "bands": {"authored": False, "blade": 0.0, "head": 0.0}}]})
        merged = player.merge(boss)
        self.assertEqual(merged.damaging_bands("morrowfang.p1.bell_jaw_snap"), {"blade", "shaft", "head", "haft"},
                         "authored=false is ContactBandRule.Uniform, not an all-zero rule")
        self.assertEqual(len(merged.windows_ticks("morrowfang.p1.bell_jaw_snap")), 1)
        self.assertEqual(merged.expected({"attackId": "morrowfang.p1.bell_jaw_snap", "band": "head"})[0][0], 15.0,
                         "and its damage expectation is the authored 15, not 15 x 0")


class DrawnWeaponEvidence(unittest.TestCase):
    """B8: a contact measured on a frame with no weapon on screen is not a visible contact."""

    def _doc(self, drawn):
        return document(drawn, contacts=[contact(WINDOW_OPEN, drawn=drawn)])

    def test_a_drawn_contact_passes(self):
        summary = analyse(document(True, contacts=[contact(WINDOW_OPEN, rows=[{"band": "blade", "zone": "body"}])]),
                          Catalog(VIGIL))
        self.assertEqual(summary["hitsWithDrawnWeapon"], 1)
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 0)
        self.assertEqual(summary["refusals"], [])
        self.assertTrue(summary["contactPass"], "a measured, drawn, in-window, band-matched contact may still pass")

    def test_an_undrawn_contact_flags_and_refuses(self):
        summary = analyse(self._doc(False), Catalog(VIGIL))
        self.assertEqual(summary["hitsWithoutDrawnWeapon"], 1)
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 1, "the hit is flagged, not merely noted")
        self.assertFalse(summary["contactPass"], "and the run must not pass")
        self.assertTrue(any("NO drawn weapon renderer" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")
        self.assertIs(summary["hitTable"][0]["weaponDrawn"], False)

    def test_an_undrawn_in_window_contact_is_chosen_and_flagged_never_skipped(self):
        """
        Skipping the undrawn frame in favour of a later drawn one would hide exactly the defect B8 exists to catch,
        and would report a clean delta for a swing nobody could see. The earliest qualifying frame wins and is then
        judged on its drawn-ness.
        """
        doc = document(True, contacts=[contact(WINDOW_OPEN, drawn=False), contact(WINDOW_OPEN + 3, drawn=True)])
        for frame in doc["frames"]:
            for event in frame.get("hitEvents", []):
                event.pop("renderContactDrawn", None)
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["hitTable"][0]["tVis"], WINDOW_OPEN, "the undrawn frame is not skipped")
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 1)
        self.assertFalse(summary["contactPass"])

    def test_unrecorded_drawnness_is_refused_not_assumed(self):
        """The three 2026-09-06 captures: renderSocket, zero flags, and no drawn-check anywhere in 1779 frames."""
        summary = analyse(self._doc(None), Catalog(VIGIL))
        self.assertEqual(summary["hitsDrawnUnknown"], 1)
        self.assertFalse(summary["rendererVisibilityRecorded"])
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 0, "no flag is invented from data that does not exist")
        self.assertFalse(summary["contactPass"], "but silence is not evidence, so PASS is refused")
        self.assertTrue(any("NOT PROVEN DRAWN" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")
        self.assertIsNone(summary["hitTable"][0]["weaponDrawn"])

    def test_a_hit_with_no_drawn_evidence_in_an_otherwise_measured_run_is_refused(self):
        """The run measured drawn-ness on other frames, but not on the frame that recorded THIS contact."""
        doc = document(True, contacts=[contact(WINDOW_OPEN, drawn=None)])
        doc["frames"].insert(0, {"tick": 60, "flags": [], "hitStop": {"active": False},
                                 "visibleContact": {"detected": False, "method": "renderSocket", "socketCount": 4,
                                                    "rendererDrawn": True}})
        doc["frames"][-1]["hitEvents"][0].pop("renderContactDrawn", None)
        summary = analyse(doc, Catalog(VIGIL))
        self.assertTrue(summary["rendererVisibilityRecorded"], "the run does record the fact, just not where it counts")
        self.assertEqual(summary["hitsDrawnUnknown"], 1)
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("not proven drawn" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")

    def test_the_frame_the_analyzer_chose_wins_over_the_hit_row(self):
        """
        Reversed in fix wave 4, deliberately. The writer pins renderContactDrawn at the frame that FIRST recorded a
        contact for the instance, which was the ungated wind-up graze; the fact that matters is the drawn-ness of the
        frame this analyzer independently chose as T_vis.
        """
        doc = document(True, contacts=[contact(WINDOW_OPEN, drawn=False)])
        doc["frames"][-1]["hitEvents"][0]["renderContactDrawn"] = True
        summary = analyse(doc, Catalog(VIGIL))
        self.assertEqual(summary["hitsWithoutDrawnWeapon"], 1, "the chosen frame drew nothing, whatever the row claims")
        self.assertFalse(summary["contactPass"])

    def test_rendererdrawn_must_be_a_boolean(self):
        doc = self._doc(True)
        doc["frames"][1]["visibleContact"]["rendererDrawn"] = "yes"
        self.assertTrue(any("rendererDrawn must be a boolean" in p for p in validate(doc)))

    def test_a_valid_document_still_validates(self):
        self.assertEqual(validate(self._doc(True)), [])
        self.assertEqual(validate(self._doc(None)), [], "the field is optional; its absence is a refusal, not a schema error")


class ExistingChecksUnchanged(unittest.TestCase):
    """Nothing that already refused or flagged may have been weakened to let a run through."""

    def _doc(self, **over):
        over.setdefault("contacts", [contact(WINDOW_OPEN)])
        return document(True, **over)

    def test_simcontact_is_still_refused(self):
        summary = analyse(self._doc(method="simContact"), Catalog(VIGIL))
        self.assertFalse(summary["contactMeasured"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("not measured on the rendered frame" in r for r in summary["refusals"]))

    def test_missing_catalog_is_still_refused(self):
        summary = analyse(self._doc(), None)
        self.assertFalse(summary["damageChecked"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("attack catalog not found" in r for r in summary["refusals"]))

    def test_no_render_contact_still_computed(self):
        summary = analyse(self._doc(contacts=[]), Catalog(VIGIL))
        self.assertEqual(summary["flags"]["NO_RENDER_CONTACT"], 1)
        self.assertEqual(summary["flags"]["NO_RENDER_CONTACT_IN_WINDOW"], 0, "one absence, one name")
        self.assertFalse(summary["contactPass"])

    def test_double_hit_still_computed(self):
        summary = analyse(self._doc(extra_hits=[hit_event()]), Catalog(VIGIL))
        self.assertEqual(summary["flags"]["DOUBLE_HIT"], 1, "the same instance resolving twice on one target")
        self.assertFalse(summary["contactPass"])

    def test_zero_damage_contact_still_computed(self):
        catalog = Catalog({
            "attacks": [{"id": "maul.heavy", "weapon": "grave_maul", "damage": 70.0, "breakDamage": 126.7,
                         "bands": {"authored": True, "haft": 0.0, "haftBreak": 0.0, "head": 1.0, "headBreak": 1.0}}],
            "weapons": [{"id": "grave_maul", "breakMultiplier": 1.0}],
        })
        haft = hit_event(attackId="maul.heavy", band="haft", healthDamage=0.0, breakDamage=0.0)
        self.assertEqual(check_damage(haft, catalog), "ZERO_DAMAGE_CONTACT",
                         "0/0 on the haft while the head of the same swing does 70/126.7 is still the defect")

    def test_expected_damage_still_computed(self):
        catalog = Catalog(VIGIL)
        self.assertIsNone(check_damage(hit_event(), catalog), "the catalog value applied exactly is not a flag")
        self.assertEqual(check_damage(hit_event(healthDamage=11.0), catalog), "EXPECTED_DAMAGE",
                         "half the catalog damage is more than the 1% tolerance")

    def test_break_intake_capping_still_holds(self):
        """The resolver may only fill the headroom left under the Break threshold; that is correct, not a mismatch."""
        catalog = Catalog(VIGIL)
        capped = hit_event(breakDamage=5.0)
        self.assertIsNone(check_damage(capped, catalog, meter_before=95.0, threshold=100.0),
                          "5 of a possible 18 with only 5 of headroom left is the cap, not a bug")
        self.assertEqual(check_damage(capped, catalog, meter_before=0.0, threshold=100.0), "EXPECTED_DAMAGE",
                         "with the whole meter free the same 5 is a real mismatch")

    def test_tripped_break_allowance_still_holds(self):
        catalog = Catalog(VIGIL)
        self.assertIsNone(check_damage(hit_event(breakDamage=7.0), catalog, tripped_break=True),
                          "the hit that trips the Break fills an unobservable remainder; health still has to be right")
        self.assertEqual(check_damage(hit_event(healthDamage=3.0, breakDamage=7.0), catalog, tripped_break=True),
                         "EXPECTED_DAMAGE", "the allowance never covers wrong health damage")

    def test_guarded_rows_are_still_out_of_scope(self):
        catalog = Catalog({"attacks": [{"id": "vigil.light1", "damage": 22.0}], "weapons": []})
        self.assertIsNone(check_damage(hit_event(guarded=True, healthDamage=1.0), catalog))
        self.assertIsNone(check_damage(hit_event(perfect=True, healthDamage=0.0), catalog))

    def test_every_known_flag_is_reported(self):
        summary = analyse(self._doc(), Catalog(VIGIL))
        for flag in KNOWN_FLAGS:
            self.assertIn(flag, summary["flags"], f"{flag} must appear in the table even at zero")


if __name__ == "__main__":
    unittest.main(verbosity=2)
