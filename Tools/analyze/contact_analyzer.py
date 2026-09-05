#!/usr/bin/env python
"""Tools/analyze/contact_analyzer.py - minimal contact-analysis validator and flag table (A6 section 2.3/2.4, D-011).

Run (Windows PowerShell 5.1 wrappers use the configured launcher):
    uv run --python 3.13 python Tools/analyze/contact_analyzer.py --analysis <file.analysis.json> [--report <out.md>] [--json-out <summary.json>]

Validates the "bellwrought.contact-analysis/1" schema written by ScenarioRunner (Bellwrought.Capture), recomputes the
flag counts from the per-frame flags, applies the visible-contact rule |T_hit - T_vis| <= 1 tick and the one-hit-per-instance
rule where the frame data allows it, and writes analysis.report.md.

Exit codes: 0 valid and no flags; 10 valid but one or more flags (the wrapper fails the gate); 1 schema invalid; 2 usage/io.
Thresholds are not tunable per run (changing one is a DECISIONS.md entry). Standard library only.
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
KNOWN_FLAGS = (
    "CONTACT_LATE",
    "CONTACT_EARLY",
    "AUDIO_DRIFT",
    "VFX_DRIFT",
    "HITSTOP_DRIFT",
    "DOUBLE_HIT",
    "GHOST_HIT",
    "MISS_THROUGH",
    "BRANCH_SWITCH",
    "TRACK_ACTIVE",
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


def analyse(doc: dict) -> dict:
    """Recompute flags from frame data. Returns the analysis summary."""
    frames = doc["frames"]
    frame_flags: Counter[str] = Counter()
    for frame in frames:
        for flag in frame.get("flags", []):
            frame_flags[flag] += 1

    # Visible-contact rule per hit event: T_vis = first tick with visibleContact.detected for the same attackInstanceId
    # (when the runner tags it) or the nearest detected frame within the search window.
    visible_by_instance: dict[object, list[int]] = {}
    visible_ticks: list[int] = []
    for frame in frames:
        visible = frame.get("visibleContact")
        if isinstance(visible, dict) and visible.get("detected") is True:
            visible_ticks.append(frame["tick"])
            inst = visible.get("attackInstanceId")
            if inst is not None:
                visible_by_instance.setdefault(inst, []).append(frame["tick"])

    hits: list[dict] = []
    seen_pairs: Counter[tuple] = Counter()
    computed: Counter[str] = Counter()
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
            t_vis = None
            candidates = visible_by_instance.get(inst)
            if candidates:
                t_vis = min(candidates, key=lambda v: (abs(v - t_hit), v))
            elif visible_ticks:
                nearest = min(visible_ticks, key=lambda v: (abs(v - t_hit), v))
                if abs(nearest - t_hit) <= CONTACT_SEARCH_WINDOW_TICKS:
                    t_vis = nearest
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
            hits.append(
                {
                    "tick": t_hit,
                    "attackInstanceId": inst,
                    "target": target,
                    "healthDamage": event.get("healthDamage"),
                    "breakDamage": event.get("breakDamage"),
                    "guarded": event.get("guarded"),
                    "perfect": event.get("perfect"),
                    "tVis": t_vis,
                    "deltaTicks": delta,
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
        "contactPass": total_flags == 0,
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
    lines += ["", "## Hits", "", "| tick | instance | target | health | break | guarded | perfect | T_vis | delta | verdict |", "|---|---|---|---|---|---|---|---|---|---|"]
    lines += [
        f"| {h['tick']} | {h['attackInstanceId']} | {h['target']} | {h['healthDamage']} | {h['breakDamage']} | {h['guarded']} | {h['perfect']} | {h['tVis']} | {h['deltaTicks']} | {h['verdict']} |"
        for h in summary["hitTable"]
    ]
    lines += ["", f"Result: {verdict} ({summary['totalFlags']} flag(s))", ""]
    return "\n".join(lines)


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="BELLWROUGHT contact-analysis validator")
    parser.add_argument("--analysis", required=True, help="path to <scenario>_t<nn>.analysis.json")
    parser.add_argument("--report", default=None, help="markdown report path (default: beside the analysis as .analysis.report.md)")
    parser.add_argument("--json-out", default=None, help="write the computed summary JSON here")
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
    summary = analyse(doc)
    report_path = Path(args.report) if args.report else analysis_path.with_name(analysis_path.name.replace(".analysis.json", "") + ".analysis.report.md")
    report_path.parent.mkdir(parents=True, exist_ok=True)
    report_path.write_text(render_report(summary, analysis_path), encoding="utf-8")
    if args.json_out:
        Path(args.json_out).parent.mkdir(parents=True, exist_ok=True)
        Path(args.json_out).write_text(json.dumps(summary, indent=2), encoding="utf-8")
    flag_line = ", ".join(f"{k}={v}" for k, v in summary["flags"].items() if v)
    print(f"ANALYSIS {summary['scenario']} frames={summary['frames']} hits={summary['hits']} flags={summary['totalFlags']} {('(' + flag_line + ')') if flag_line else ''}")
    print(f"REPORT {report_path}")
    return 0 if summary["contactPass"] else 10


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
