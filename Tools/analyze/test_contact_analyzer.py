#!/usr/bin/env python
"""Self-test for Tools/analyze/contact_analyzer.py. Standard library only, no Unity, no engine.

Run:
    uv run --python 3.13 python Tools/analyze/test_contact_analyzer.py

Two jobs:
  1. B8 (fix wave 3) - the analyzer must REFUSE a run whose hits had no drawn weapon on their contact frame, and must
     equally refuse a run that never recorded the fact. Unknown is not proof.
  2. Regression pins for everything that was already there and must not be weakened to make a run pass: the simContact
     refusal, CONTACT_LATE, DOUBLE_HIT, ZERO_DAMAGE_CONTACT, EXPECTED_DAMAGE, Break-intake capping and the
     tripped-Break allowance.
"""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from contact_analyzer import KNOWN_FLAGS, Catalog, analyse, check_damage, validate  # noqa: E402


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


def document(drawn: "bool | None", *, method: str = "renderSocket", extra_hits: "list[dict] | None" = None,
             outcome_tick: int = 84, summary_flags: "dict | None" = None) -> dict:
    """
    A three-frame run: an attack starts, one frame records the visible contact, the outcome lands one tick later.

    drawn=True/False stamps visibleContact.rendererDrawn and the hit's renderContactDrawn; drawn=None omits both,
    which is exactly the shape of every analysis written before the drawn-check existed.
    """
    visible = {"detected": True, "method": method, "socketCount": 4, "attackInstanceId": 4294967297}
    if drawn is not None:
        visible.update({"rendererDrawn": drawn, "rendererCount": 1, "renderersEnabled": 1,
                        "renderersDrawn": 1 if drawn else 0, "rendererInGameplayFrustum": drawn})
    event = hit_event(renderToOutcomeTicks=outcome_tick - 83)
    if drawn is not None:
        event["renderContactDrawn"] = drawn
    events = [event] + (extra_hits or [])
    return {
        "schema": "bellwrought.contact-analysis/1",
        "header": header(contactMethod=method),
        "frames": [
            {"tick": 80, "flags": [], "hitStop": {"active": False}},
            {"tick": 83, "flags": [], "hitStop": {"active": False}, "visibleContact": visible},
            {"tick": outcome_tick, "flags": [], "hitStop": {"active": False}, "hitEvents": events},
        ],
        "summary": {"contactPass": True, "hits": len(events), "flags": {f: 0 for f in KNOWN_FLAGS} | (summary_flags or {})},
    }


class DrawnWeaponEvidence(unittest.TestCase):
    """B8: a contact measured on a frame with no weapon on screen is not a visible contact."""

    def test_a_drawn_contact_passes(self):
        summary = analyse(document(True), Catalog({}))
        self.assertEqual(summary["hitsWithDrawnWeapon"], 1)
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 0)
        self.assertEqual(summary["refusals"], [])
        self.assertTrue(summary["contactPass"], "a measured, drawn, on-time contact is still allowed to pass")

    def test_an_undrawn_contact_flags_and_refuses(self):
        summary = analyse(document(False), Catalog({}))
        self.assertEqual(summary["hitsWithoutDrawnWeapon"], 1)
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 1, "the hit is flagged, not merely noted")
        self.assertFalse(summary["contactPass"], "and the run must not pass")
        self.assertTrue(any("NO drawn weapon renderer" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")
        self.assertEqual(summary["hitTable"][0]["verdict"], "WEAPON_NOT_DRAWN")
        self.assertIs(summary["hitTable"][0]["weaponDrawn"], False)

    def test_unrecorded_drawnness_is_refused_not_assumed(self):
        """The three 2026-09-06 captures: renderSocket, zero flags, and no drawn-check anywhere in 1779 frames."""
        summary = analyse(document(None), Catalog({}))
        self.assertEqual(summary["hitsDrawnUnknown"], 1)
        self.assertFalse(summary["rendererVisibilityRecorded"])
        self.assertEqual(summary["flags"]["WEAPON_NOT_DRAWN"], 0, "no flag is invented from data that does not exist")
        self.assertFalse(summary["contactPass"], "but silence is not evidence, so PASS is refused")
        self.assertTrue(any("NOT PROVEN DRAWN" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")
        self.assertIsNone(summary["hitTable"][0]["weaponDrawn"])

    def test_a_hit_with_no_drawn_evidence_in_an_otherwise_measured_run_is_refused(self):
        """The run measured drawn-ness on other frames, but not on the frame that recorded THIS contact."""
        doc = document(True)
        doc["frames"].insert(1, {"tick": 81, "flags": [], "hitStop": {"active": False},
                                 "visibleContact": {"detected": False, "method": "renderSocket", "socketCount": 4,
                                                    "rendererDrawn": True}})
        doc["frames"][2]["visibleContact"].pop("rendererDrawn")
        doc["frames"][3]["hitEvents"][0].pop("renderContactDrawn")
        summary = analyse(doc, Catalog({}))
        self.assertTrue(summary["rendererVisibilityRecorded"], "the run does record the fact, just not where it counts")
        self.assertEqual(summary["hitsDrawnUnknown"], 1)
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("not proven drawn" in r for r in summary["refusals"]),
                        f"refusal expected, got {summary['refusals']}")

    def test_the_hit_row_fact_wins_over_the_frame_map(self):
        """renderContactDrawn is pinned to the frame that RECORDED the contact; the frame map is only a fallback."""
        doc = document(True)
        doc["frames"][2]["hitEvents"][0]["renderContactDrawn"] = False
        summary = analyse(doc, Catalog({}))
        self.assertEqual(summary["hitsWithoutDrawnWeapon"], 1)
        self.assertFalse(summary["contactPass"])

    def test_rendererdrawn_must_be_a_boolean(self):
        doc = document(True)
        doc["frames"][1]["visibleContact"]["rendererDrawn"] = "yes"
        self.assertTrue(any("rendererDrawn must be a boolean" in p for p in validate(doc)))

    def test_a_valid_document_still_validates(self):
        self.assertEqual(validate(document(True)), [])
        self.assertEqual(validate(document(None)), [], "the field is optional; its absence is a refusal, not a schema error")


class ExistingChecksUnchanged(unittest.TestCase):
    """Nothing that already refused or flagged may have been weakened to let a run through."""

    def test_simcontact_is_still_refused(self):
        summary = analyse(document(True, method="simContact"), Catalog({}))
        self.assertFalse(summary["contactMeasured"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("not measured on the rendered frame" in r for r in summary["refusals"]))

    def test_missing_catalog_is_still_refused(self):
        summary = analyse(document(True), None)
        self.assertFalse(summary["damageChecked"])
        self.assertFalse(summary["contactPass"])
        self.assertTrue(any("attack catalog not found" in r for r in summary["refusals"]))

    def test_contact_late_still_computed(self):
        summary = analyse(document(True, outcome_tick=96), Catalog({}))
        self.assertEqual(summary["flags"]["CONTACT_LATE"], 1, "T_hit 96 vs T_vis 83 is 13 ticks late")
        self.assertEqual(summary["hitTable"][0]["deltaTicks"], 13)
        self.assertFalse(summary["contactPass"])

    def test_double_hit_still_computed(self):
        summary = analyse(document(True, extra_hits=[hit_event()]), Catalog({}))
        self.assertEqual(summary["flags"]["DOUBLE_HIT"], 1, "the same instance resolving twice on one target")
        self.assertFalse(summary["contactPass"])

    def test_zero_damage_contact_still_computed(self):
        catalog = Catalog({
            "attacks": [{"id": "maul.heavy", "weapon": "grave_maul", "damage": 70.0, "breakDamage": 126.7,
                         "bands": {"haft": 0.0, "haftBreak": 0.0, "head": 1.0, "headBreak": 1.0}}],
            "weapons": [{"id": "grave_maul", "breakMultiplier": 1.0}],
        })
        haft = hit_event(attackId="maul.heavy", band="haft", healthDamage=0.0, breakDamage=0.0)
        self.assertEqual(check_damage(haft, catalog), "ZERO_DAMAGE_CONTACT",
                         "0/0 on the haft while the head of the same swing does 70/126.7 is still the defect")

    def test_expected_damage_still_computed(self):
        catalog = Catalog({
            "attacks": [{"id": "vigil.light1", "weapon": "vigil_blade", "damage": 22.0, "breakDamage": 18.0}],
            "weapons": [{"id": "vigil_blade", "breakMultiplier": 1.0}],
        })
        self.assertIsNone(check_damage(hit_event(), catalog), "the catalog value applied exactly is not a flag")
        self.assertEqual(check_damage(hit_event(healthDamage=11.0), catalog), "EXPECTED_DAMAGE",
                         "half the catalog damage is more than the 1% tolerance")

    def test_break_intake_capping_still_holds(self):
        """The resolver may only fill the headroom left under the Break threshold; that is correct, not a mismatch."""
        catalog = Catalog({
            "attacks": [{"id": "vigil.light1", "weapon": "vigil_blade", "damage": 22.0, "breakDamage": 18.0}],
            "weapons": [{"id": "vigil_blade", "breakMultiplier": 1.0}],
        })
        capped = hit_event(breakDamage=5.0)
        self.assertIsNone(check_damage(capped, catalog, meter_before=95.0, threshold=100.0),
                          "5 of a possible 18 with only 5 of headroom left is the cap, not a bug")
        self.assertEqual(check_damage(capped, catalog, meter_before=0.0, threshold=100.0), "EXPECTED_DAMAGE",
                         "with the whole meter free the same 5 is a real mismatch")

    def test_tripped_break_allowance_still_holds(self):
        catalog = Catalog({
            "attacks": [{"id": "vigil.light1", "weapon": "vigil_blade", "damage": 22.0, "breakDamage": 18.0}],
            "weapons": [{"id": "vigil_blade", "breakMultiplier": 1.0}],
        })
        self.assertIsNone(check_damage(hit_event(breakDamage=7.0), catalog, tripped_break=True),
                          "the hit that trips the Break fills an unobservable remainder; health still has to be right")
        self.assertEqual(check_damage(hit_event(healthDamage=3.0, breakDamage=7.0), catalog, tripped_break=True),
                         "EXPECTED_DAMAGE", "the allowance never covers wrong health damage")

    def test_guarded_rows_are_still_out_of_scope(self):
        catalog = Catalog({"attacks": [{"id": "vigil.light1", "damage": 22.0}], "weapons": []})
        self.assertIsNone(check_damage(hit_event(guarded=True, healthDamage=1.0), catalog))
        self.assertIsNone(check_damage(hit_event(perfect=True, healthDamage=0.0), catalog))

    def test_every_known_flag_is_reported(self):
        summary = analyse(document(True), Catalog({}))
        for flag in KNOWN_FLAGS:
            self.assertIn(flag, summary["flags"], f"{flag} must appear in the table even at zero")


if __name__ == "__main__":
    unittest.main(verbosity=2)
