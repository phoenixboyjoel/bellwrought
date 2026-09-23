#!/usr/bin/env python
"""Tools/audio/measure_sfx.py - measure the generated WAVs, because "the file exists" is not evidence that it sounds.

Run (numpy only; WAV reading is the standard library):
    uv run --python 3.13 --with numpy python Tools/audio/measure_sfx.py [--dir Assets/Bellwrought/Audio/Generated]
                                                                       [--only <cue-id-or-file-prefix>] [--json <path>]
                                                                       [--markdown] [--fail-under <dBFS>]

Why this exists. `Docs/WaveH/AUDIT_hit_feedback.md` had to measure duration / peak / RMS / spectral centroid by hand to
answer "is the impact audio real", and `Docs/WaveH/AUDIT_atmosphere.md` section 7 could only say that 134 files exist.
A cue that is present in the library, bound to a clip, routed to a live bus and SILENT is the failure this project is
most exposed to, so the numbers are now a tool and a test rather than an afternoon.

Columns:
  seconds         wall length of the clip
  peakDbfs        20*log10(max|x|) - what the loudness ladder in synth_sfx.py authors
  rmsDbfs         20*log10(rms)    - what it actually sounds like; peak alone cannot tell a transient from a bed
  crestDb         peak - rms; a hit is 14-26 dB, a bed is 10-14, a pure tone is 3
  centroidHz      amplitude-weighted spectral centroid - the number that separates flesh (~99) from iron (~855)
  peakAtMs        where the transient sits; a percussive cue peaking 385 ms in is a swell, not a hit (audit section 6)
  seamDb          LOOPING CUES ONLY: the discontinuity across the loop point, as dB relative to the clip's RMS.
                  Computed the way the ear hears it - the step from the last sample to the first, against the local
                  slope either side - so a seamless loop scores very negative and a hard cut scores near 0.

Exit 0 when every file passes, 1 when any file is silent (or under --fail-under), 2 on usage errors.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import wave
from pathlib import Path

import numpy as np

SILENCE_DBFS = -60.0


def read_wav(path: Path) -> tuple[np.ndarray, int]:
    with wave.open(str(path), "rb") as w:
        if w.getsampwidth() != 2:
            raise ValueError(f"{path.name}: expected 16-bit PCM, got {w.getsampwidth() * 8}-bit")
        frames = w.readframes(w.getnframes())
        data = np.frombuffer(frames, dtype="<i2").astype(np.float64) / 32768.0
        if w.getnchannels() > 1:
            data = data.reshape(-1, w.getnchannels()).mean(axis=1)
        return data, w.getframerate()


def dbfs(x: float) -> float:
    return -math.inf if x <= 1e-12 else 20.0 * math.log10(x)


def spectral_centroid(x: np.ndarray, sr: int) -> float:
    """Amplitude-weighted centroid over the whole clip.

    Deliberately NOT Hann-windowed over the whole clip: a full Hann puts a near-zero weight on sample 0, which is
    exactly where an impact's transient lives, so it reports the tail's colour and calls it the hit's. The taper here
    is 2 ms at each edge - enough to stop the FFT's own wrap-around splatter, short enough to leave the onset intact.

    Crude on purpose: the audit's 9-band Goertzel was crude too and still separated flesh / brass / iron by 8x, which
    is the discrimination question being asked. The absolute numbers are NOT comparable with that audit's - a full-band
    centroid reads several times higher than a 9-band one - so compare rows measured by this tool against each other.
    """
    n = min(x.shape[0], 1 << 19)
    if n < 64:
        return 0.0
    seg = x[:n].copy()
    edge = min(n // 8, max(8, int(round(0.002 * sr))))
    taper = 0.5 - 0.5 * np.cos(np.pi * np.arange(edge) / edge)
    seg[:edge] *= taper
    seg[-edge:] *= taper[::-1]
    mag = np.abs(np.fft.rfft(seg))
    freqs = np.fft.rfftfreq(n, 1.0 / sr)
    total = float(np.sum(mag))
    return float(np.sum(mag * freqs) / total) if total > 1e-12 else 0.0


def loop_seam_db(x: np.ndarray, sr: int) -> float:
    """How audible the join is, relative to the clip's own level.

    A loop is seamless when the wrap from x[-1] to x[0] is the same size as an ordinary sample-to-sample step. So:
    compare |x[0] - x[-1]| against the median |diff| of the signal, then express the excess against RMS. Returns
    -inf-ish (very negative) for a perfect join, ~0 dB for a hard cut in the middle of a loud passage.
    """
    if x.shape[0] < 64:
        return 0.0
    step = abs(float(x[0]) - float(x[-1]))
    typical = float(np.median(np.abs(np.diff(x)))) + 1e-12
    excess = max(step - typical, 0.0)
    rms = float(np.sqrt(np.mean(np.square(x)))) + 1e-12
    return dbfs(excess / rms)


def measure(path: Path) -> dict:
    x, sr = read_wav(path)
    peak = float(np.max(np.abs(x))) if x.size else 0.0
    rms = float(np.sqrt(np.mean(np.square(x)))) if x.size else 0.0
    peak_at = int(np.argmax(np.abs(x))) if x.size else 0
    return {
        "file": path.name,
        "seconds": round(x.shape[0] / sr, 4),
        "sampleRate": sr,
        "peakDbfs": round(dbfs(peak), 2),
        "rmsDbfs": round(dbfs(rms), 2),
        "crestDb": round(dbfs(peak) - dbfs(rms), 2) if rms > 1e-12 else 0.0,
        "centroidHz": round(spectral_centroid(x, sr), 1),
        "peakAtMs": round(1000.0 * peak_at / sr, 1),
        "seamDb": round(loop_seam_db(x, sr), 1),
        "bytes": path.stat().st_size,
    }


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="Measure BELLWROUGHT's generated audio")
    parser.add_argument("--dir", default="Assets/Bellwrought/Audio/Generated")
    parser.add_argument("--only", default="", help="only files whose name starts with this (cue ids use _ for .)")
    parser.add_argument("--json", default="", help="also write the rows to this path")
    parser.add_argument("--markdown", action="store_true", help="print a markdown table instead of columns")
    parser.add_argument("--fail-under", type=float, default=SILENCE_DBFS, help="fail when a file's peak is under this dBFS")
    try:
        args = parser.parse_args(argv)
    except SystemExit:
        return 2
    folder = Path(args.dir)
    if not folder.is_absolute():
        folder = Path(__file__).resolve().parents[2] / folder
    if not folder.is_dir():
        print(f"ERROR no such folder: {folder}", file=sys.stderr)
        return 2
    prefix = args.only.replace(".", "_")
    files = sorted(p for p in folder.glob("*.wav") if p.name.startswith(prefix))
    if not files:
        print(f"ERROR no wav files matching '{prefix}' in {folder}", file=sys.stderr)
        return 2
    rows = [measure(p) for p in files]
    failures = [r for r in rows if r["peakDbfs"] < args.fail_under]
    if args.markdown:
        print("| file | s | peak dBFS | RMS dBFS | crest dB | centroid Hz | peak@ms | seam dB |")
        print("|---|---|---|---|---|---|---|---|")
        for r in rows:
            print(f"| `{r['file']}` | {r['seconds']:.3f} | {r['peakDbfs']:.1f} | {r['rmsDbfs']:.1f} | "
                  f"{r['crestDb']:.1f} | {r['centroidHz']:.0f} | {r['peakAtMs']:.0f} | {r['seamDb']:.1f} |")
    else:
        print(f"{'file':44s} {'s':>7s} {'peak':>7s} {'rms':>7s} {'crest':>6s} {'centroid':>9s} {'peak@ms':>8s} {'seam':>7s}")
        for r in rows:
            print(f"{r['file']:44s} {r['seconds']:7.3f} {r['peakDbfs']:7.1f} {r['rmsDbfs']:7.1f} "
                  f"{r['crestDb']:6.1f} {r['centroidHz']:9.0f} {r['peakAtMs']:8.1f} {r['seamDb']:7.1f}")
    total_bytes = sum(r["bytes"] for r in rows)
    print(f"MEASURED {len(rows)} file(s), {sum(r['seconds'] for r in rows):.1f} s, {total_bytes / 1048576.0:.2f} MiB")
    if args.json:
        out = Path(args.json)
        if not out.is_absolute():
            out = Path(__file__).resolve().parents[2] / out
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps({"schema": "bellwrought.audio-metrics/1", "files": rows}, indent=2) + "\n", encoding="utf-8")
        print(f"ARTIFACT {out}")
    for r in failures:
        print(f"SILENT {r['file']} peak {r['peakDbfs']} dBFS", file=sys.stderr)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
