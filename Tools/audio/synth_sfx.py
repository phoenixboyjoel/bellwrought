#!/usr/bin/env python
"""Tools/audio/synth_sfx.py - deterministic procedural SFX for BELLWROUGHT (spec section 24.3/24.4; A5 section 6.2/6.3).

Run (numpy is the only dependency; WAV writing is the standard library):
    uv run --python 3.13 --with numpy python Tools/audio/synth_sfx.py [--out Assets/Bellwrought/Audio/Generated] [--seed 1234]
                                                                     [--sample-rate 48000] [--list] [--only <cue-id-prefix>]

Every cue CombatAudioBinder can emit (Scripts/UI/Audio/CombatAudioBinder.cs) gets 1-3 variants rendered from the A5 recipes:
metal transients with inharmonic partials, additive bells with detuned partials, cloth swishes (swept band-pass noise),
wood/root resonators (modal decays), glass modes, formant-noise vocalizations, hoof compression, chain-drag grains, the
undeflectable pulse (58.6/62.5 Hz beat, A5) and the Toll bell partials (110/220/264/440). Filtering is FFT-based (no scipy).

Deterministic: every file is rendered from numpy.random.default_rng(seed ^ fnv1a(cue id) ^ variant), so the same seed
reproduces byte-identical WAVs on any machine with the same numpy. Output: 48 kHz, 16-bit PCM, mono, peak per cue
(see the loudness ladder below - it used to be -6 dBFS for everything, which is why a light tap and a Weapon Art landed at
the same loudness), plus
manifest.json ("bellwrought.audio-manifest/1") that Scripts/UI/Editor/AudioLibraryGenerator.cs turns into AudioCueLibrary.asset.

Exit 0 on success, 2 on usage errors.
"""

from __future__ import annotations

import argparse
import json
import math
import struct
import sys
import wave
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np

SCHEMA = "bellwrought.audio-manifest/1"
DEFAULT_SEED = 1234
DEFAULT_SR = 48000
PEAK_DBFS = -6.0

SURFACES = ["flesh", "iron", "brass", "glass", "root", "bone", "wax", "stone", "cloth", "mud"]
WEAPONS = {"vigil": {"f0": 2200.0, "mass": 0.7, "sweep": 0.11}, "maul": {"f0": 900.0, "mass": 1.6, "sweep": 0.19}, "glaive": {"f0": 1600.0, "mass": 1.0, "sweep": 0.16}}


# --------------------------------------------------------------------------------------------------------------------
# cue table
# --------------------------------------------------------------------------------------------------------------------


@dataclass
class Cue:
    id: str
    bus: str
    recipe: str
    variants: int = 2
    # Peak the WAV is normalised to. Fix wave 2 (critic defect 7): every family used to land at PEAK_DBFS with gain
    # offsets of only -3..+1 dB, so "a light tap and the Art land at nearly the same loudness". The ladder below spans
    # ~20 dB from a menu move to a Weapon Art, and it lives in the WAV rather than in a runtime gain so the mix, the
    # manifest and anything measuring the files all agree.
    peak_dbfs: float = PEAK_DBFS
    gain_db: float = 0.0
    gain_jitter_db: float = 2.0
    pitch_jitter_semitones: float = 1.0
    max_voices: int = 3
    cooldown_ticks: int = 1
    loop: bool = False
    params: dict = field(default_factory=dict)


# The loudness ladder (peak dBFS in the file). Read top to bottom it is the game's priority order: a menu move is
# 20 dB under a Weapon Art, a light contact body sits 11 dB under an Art body, and a swing whoosh always sits under
# the contact it precedes. Bus gain and distance attenuation apply on top of these at runtime.
PEAK_UI_QUIET = -24.0
PEAK_UI = -20.0
PEAK_MOVEMENT = -20.0     # dodge, guard enter/exit: present, never competing with a hit
PEAK_SWING_MISS = -20.0
PEAK_SWING_LIGHT = -18.0
PEAK_SWING_HEAVY = -14.0
PEAK_BODY_LIGHT = -15.0   # the contact layer, per weapon, by the attack's ImpulseCategory
PEAK_BODY_HEAVY = -9.0
PEAK_BODY_ART = -4.0
PEAK_SURFACE = -16.0      # the surface colour under the body layer, never the whole impact on its own
PEAK_GUARD = -12.0
PEAK_PERFECT = -8.0
PEAK_TOLL_STEP = -16.0
PEAK_TOLL_FULL = -11.0
PEAK_TELEGRAPH = -12.0
PEAK_SIGNAL = -6.0        # undeflectable pulse: an accessibility signal, always audible
PEAK_PLAYER_HURT = -11.0
PEAK_MAJOR = -5.0         # guard break, death
PEAK_BREAK = -4.0         # the loudest thing in the mix, once per Break


def cue_table() -> list[Cue]:
    cues: list[Cue] = []
    for s in SURFACES:
        cues.append(Cue(f"impact.{s}", "Impacts", "impact", variants=3, peak_dbfs=PEAK_SURFACE, max_voices=4, params={"surface": s}))
    for w in WEAPONS:
        cues.append(Cue(f"weapon.{w}.swing_light", "Weapons", "swing", variants=3, peak_dbfs=PEAK_SWING_LIGHT, gain_db=0.0, params={"weapon": w, "heavy": False}))
        cues.append(Cue(f"weapon.{w}.swing_heavy", "Weapons", "swing", variants=2, peak_dbfs=PEAK_SWING_HEAVY, gain_db=0.0, params={"weapon": w, "heavy": True}))
        cues.append(Cue(f"weapon.{w}.miss", "Weapons", "swing", variants=2, peak_dbfs=PEAK_SWING_MISS, gain_db=0.0, params={"weapon": w, "heavy": False, "miss": True}))
        # Contact body family: what the weapon itself sounds like when it lands, one per ImpulseCategory the catalog
        # uses (0 light, 1 heavy, 4 Art). The binder picks by category, never by InterruptClass - heavies are Medium,
        # which is why every heavy landing used to play the LIGHT whoosh.
        cues.append(Cue(f"weapon.{w}.body_light", "Impacts", "body", variants=3, peak_dbfs=PEAK_BODY_LIGHT, max_voices=4, params={"weapon": w, "weight": "light"}))
        cues.append(Cue(f"weapon.{w}.body_heavy", "Impacts", "body", variants=3, peak_dbfs=PEAK_BODY_HEAVY, max_voices=3, params={"weapon": w, "weight": "heavy"}))
        cues.append(Cue(f"weapon.{w}.body_art", "Impacts", "body", variants=2, peak_dbfs=PEAK_BODY_ART, max_voices=2, cooldown_ticks=8, params={"weapon": w, "weight": "art"}))
        cues.append(Cue(f"weapon.{w}.guard_impact", "Impacts", "guard_impact", variants=2, peak_dbfs=PEAK_GUARD, params={"weapon": w}))
        cues.append(Cue(f"weapon.{w}.perfect_guard", "Impacts", "perfect_guard", variants=2, peak_dbfs=PEAK_PERFECT, gain_db=0.0, pitch_jitter_semitones=0.3, params={"weapon": w}))
        cues.append(Cue(f"weapon.{w}.utility", "Weapons", "utility", variants=2, peak_dbfs=PEAK_SWING_LIGHT, gain_db=0.0, params={"weapon": w}))
        cues.append(Cue(f"weapon.{w}.art", "Weapons", "art", variants=1, peak_dbfs=PEAK_MAJOR, gain_db=0.0, pitch_jitter_semitones=0.2, max_voices=1, cooldown_ticks=30, params={"weapon": w}))
        # Every later part / resolution of an Art gets its own cut, so the Answering Cut's deflect and timeout endings
        # and the glaive's parts 2 and 3 are not silent (critic: "t981 ArtVigilTimeoutCut - none").
        cues.append(Cue(f"weapon.{w}.art_cut", "Weapons", "art_cut", variants=2, peak_dbfs=PEAK_SWING_HEAVY, pitch_jitter_semitones=0.3, max_voices=2, cooldown_ticks=6, params={"weapon": w}))
        cues.append(Cue(f"weapon.{w}.equip", "Player", "equip", variants=2, peak_dbfs=PEAK_MOVEMENT, gain_db=0.0, max_voices=1, cooldown_ticks=6, params={"weapon": w}))
    for level in (25, 50, 75, 100):
        cues.append(Cue(f"toll.{level}", "Player", "toll", variants=1, peak_dbfs=PEAK_TOLL_FULL if level == 100 else PEAK_TOLL_STEP,
                        gain_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=30, params={"level": level}))
    cues.append(Cue("player.hurt", "Player", "player_hurt", variants=3, peak_dbfs=PEAK_PLAYER_HURT, gain_db=0.0, max_voices=2, cooldown_ticks=4))
    cues.append(Cue("player.dodge", "Player", "player_dodge", variants=2, peak_dbfs=PEAK_MOVEMENT, gain_db=0.0, max_voices=2, cooldown_ticks=6))
    cues.append(Cue("player.guard_enter", "Player", "guard_enter", variants=2, peak_dbfs=PEAK_MOVEMENT, max_voices=1, cooldown_ticks=6))
    cues.append(Cue("player.guard_exit", "Player", "guard_exit", variants=2, peak_dbfs=PEAK_UI_QUIET, max_voices=1, cooldown_ticks=6))
    cues.append(Cue("player.charge_ready", "Player", "charge_ready", variants=1, peak_dbfs=PEAK_MOVEMENT, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=20))
    cues.append(Cue("player.guard_break", "Player", "player_guard_break", variants=1, peak_dbfs=PEAK_MAJOR, gain_db=0.0, max_voices=1, cooldown_ticks=30))
    cues.append(Cue("player.phial_start", "Player", "phial_start", variants=1, peak_dbfs=PEAK_UI, gain_db=0.0, max_voices=1, cooldown_ticks=30))
    cues.append(Cue("player.phial_apply", "Player", "phial_apply", variants=1, peak_dbfs=PEAK_MOVEMENT, gain_db=0.0, max_voices=1, cooldown_ticks=30))
    cues.append(Cue("player.death", "Player", "player_death", variants=1, peak_dbfs=PEAK_MAJOR, gain_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=120))
    cues.append(Cue("break.burst", "Boss", "break_burst", variants=1, peak_dbfs=PEAK_BREAK, gain_db=0.0, pitch_jitter_semitones=0.3, max_voices=1, cooldown_ticks=60))
    cues.append(Cue("audio.undeflectable_pulse", "Telegraphs", "undeflectable_pulse", variants=1, peak_dbfs=PEAK_SIGNAL, gain_db=0.0, gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=2, cooldown_ticks=6))
    cues.append(Cue("telegraph.generic", "Telegraphs", "telegraph_generic", variants=2, peak_dbfs=PEAK_TELEGRAPH, gain_db=0.0, pitch_jitter_semitones=0.5, max_voices=2, cooldown_ticks=6))
    cues.append(Cue("ui.refuse", "UI", "ui_refuse", variants=1, peak_dbfs=PEAK_UI, gain_db=0.0, gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=3))
    cues.append(Cue("ui.confirm", "UI", "ui_confirm", variants=1, peak_dbfs=PEAK_UI, gain_db=0.0, gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=3))
    cues.append(Cue("ui.move", "UI", "ui_move", variants=1, peak_dbfs=PEAK_UI_QUIET, gain_db=0.0, gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=2))
    cues.append(Cue("ui.death_screen", "UI", "ui_death_screen", variants=1, peak_dbfs=PEAK_MAJOR, gain_db=0.0, gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=120))
    return cues


# --------------------------------------------------------------------------------------------------------------------
# primitives (numpy only)
# --------------------------------------------------------------------------------------------------------------------


class Synth:
    def __init__(self, sr: int, rng: np.random.Generator) -> None:
        self.sr = sr
        self.rng = rng

    def n(self, seconds: float) -> int:
        return max(1, int(round(seconds * self.sr)))

    def t(self, seconds: float) -> np.ndarray:
        return np.arange(self.n(seconds), dtype=np.float64) / self.sr

    def jitter(self, base: float, frac: float) -> float:
        return float(base * (1.0 + (self.rng.random() * 2.0 - 1.0) * frac))

    # envelopes
    def env_ad(self, count: int, attack: float, decay_tau: float) -> np.ndarray:
        t = np.arange(count) / self.sr
        a = max(1, self.n(attack))
        env = np.exp(-np.maximum(t - attack, 0.0) / max(decay_tau, 1e-4))
        env[:a] *= np.linspace(0.0, 1.0, a)
        return env

    def env_swell(self, count: int, swell: float, hold: float, decay: float) -> np.ndarray:
        t = np.arange(count) / self.sr
        env = np.ones(count)
        rise = t < swell
        env[rise] = 0.5 - 0.5 * np.cos(np.pi * t[rise] / max(swell, 1e-4))
        fall = t > swell + hold
        env[fall] = np.exp(-(t[fall] - swell - hold) / max(decay, 1e-4))
        return env

    # sources
    def sine(self, freq: float, count: int, phase: float = 0.0) -> np.ndarray:
        return np.sin(2.0 * np.pi * freq * np.arange(count) / self.sr + phase)

    def noise(self, count: int) -> np.ndarray:
        return self.rng.standard_normal(count)

    def pink(self, count: int) -> np.ndarray:
        white = self.noise(count)
        spec = np.fft.rfft(white)
        f = np.fft.rfftfreq(count, 1.0 / self.sr)
        f[0] = f[1] if count > 1 else 1.0
        spec = spec / np.sqrt(f / f[1])
        out = np.fft.irfft(spec, n=count)
        return out / (np.max(np.abs(out)) + 1e-9)

    def pulse_train(self, count: int, rate_hz: float, jitter: float) -> np.ndarray:
        out = np.zeros(count)
        pos = 0.0
        while pos < count:
            i = int(pos)
            if i < count:
                out[i] = 1.0
            period = self.sr / max(rate_hz, 1.0)
            pos += period * (1.0 + (self.rng.random() * 2.0 - 1.0) * jitter)
        return out

    def partials(self, f0: float, ratios: list[float], decays: list[float], amps: list[float], count: int, detune: float = 0.0, attack: float = 0.002) -> np.ndarray:
        out = np.zeros(count)
        for r, d, a in zip(ratios, decays, amps):
            f = f0 * r
            if f >= self.sr * 0.45:
                continue
            env = self.env_ad(count, attack, d)
            out += a * env * self.sine(f, count, self.rng.random() * 6.283)
            if detune > 0.0:
                det = f * (1.0 + (self.rng.random() * 2.0 - 1.0) * detune)
                out += a * 0.8 * env * self.sine(det, count, self.rng.random() * 6.283)
        return out

    # filters (FFT masks with raised-cosine edges; zero-phase, fine for one-shot SFX)
    def bandpass(self, x: np.ndarray, lo: float, hi: float, edge: float = 0.35) -> np.ndarray:
        count = x.shape[0]
        spec = np.fft.rfft(x)
        f = np.fft.rfftfreq(count, 1.0 / self.sr)
        mask = np.ones_like(f)
        lo_a, lo_b = lo * (1.0 - edge), lo
        hi_a, hi_b = hi, hi * (1.0 + edge)
        below = f < lo_b
        mask[below] = 0.5 - 0.5 * np.cos(np.pi * np.clip((f[below] - lo_a) / max(lo_b - lo_a, 1e-6), 0.0, 1.0))
        above = f > hi_a
        mask[above] = 0.5 + 0.5 * np.cos(np.pi * np.clip((f[above] - hi_a) / max(hi_b - hi_a, 1e-6), 0.0, 1.0))
        return np.fft.irfft(spec * mask, n=count)

    def lowpass(self, x: np.ndarray, hz: float) -> np.ndarray:
        return self.bandpass(x, 5.0, hz)

    def highpass(self, x: np.ndarray, hz: float) -> np.ndarray:
        return self.bandpass(x, hz, self.sr * 0.49, edge=0.02)

    def sweep_bandpass(self, x: np.ndarray, lo_start: float, lo_end: float, width: float, hop: float = 0.01) -> np.ndarray:
        """Segment-wise band-pass whose centre moves lo_start -> lo_end over the signal (cloth swish)."""
        count = x.shape[0]
        h = max(16, self.n(hop))
        out = np.zeros(count)
        window = np.hanning(2 * h)
        pos = 0
        while pos < count:
            seg = x[pos:pos + 2 * h]
            if seg.shape[0] < 8:
                break
            u = pos / max(count - 1, 1)
            centre = lo_start + (lo_end - lo_start) * u
            w = window[: seg.shape[0]]
            filt = self.bandpass(seg * w, centre / width, centre * width)
            out[pos:pos + seg.shape[0]] += filt
            pos += h
        return out

    def resonators(self, excitation: np.ndarray, freqs: list[float], decays: list[float], amps: list[float]) -> np.ndarray:
        """Modal response: each mode = excitation convolved with a decaying sine (FFT convolution)."""
        count = excitation.shape[0]
        out = np.zeros(count)
        for f, d, a in zip(freqs, decays, amps):
            ir = self.env_ad(count, 0.0005, d) * self.sine(f, count)
            out += a * np.fft.irfft(np.fft.rfft(excitation, n=2 * count) * np.fft.rfft(ir, n=2 * count))[:count]
        return out

    # shaping
    @staticmethod
    def sat(x: np.ndarray, drive: float = 1.4) -> np.ndarray:
        return np.tanh(x * drive)

    @staticmethod
    def fade_out(x: np.ndarray, samples: int) -> np.ndarray:
        if samples <= 0 or x.shape[0] <= samples:
            return x
        x = x.copy()
        x[-samples:] *= np.linspace(1.0, 0.0, samples)
        return x

    def finish(self, x: np.ndarray, peak_db: float = PEAK_DBFS) -> np.ndarray:
        x = x - np.mean(x)
        x = self.highpass(x, 24.0)
        x = self.fade_out(x, self.n(0.004))
        peak = float(np.max(np.abs(x))) + 1e-9
        return x * (10.0 ** (peak_db / 20.0) / peak)


# --------------------------------------------------------------------------------------------------------------------
# recipes (A5 section 6.3)
# --------------------------------------------------------------------------------------------------------------------


def fit(x: np.ndarray, count: int) -> np.ndarray:
    """Truncate or zero-pad to exactly count samples so layers of different natural lengths can be mixed."""
    if x.shape[0] == count:
        return x
    if x.shape[0] > count:
        return x[:count]
    return np.pad(x, (0, count - x.shape[0]))


def metal_transient(s: Synth, f0: float, decay_scale: float = 1.0, count: int | None = None) -> np.ndarray:
    count = count or s.n(0.28)
    ratios = [1.0, 2.32, 3.95, 5.40, 7.10, 9.2]
    decays = [0.12, 0.09, 0.07, 0.055, 0.045, 0.04]
    decays = [d * decay_scale for d in decays]
    amps = [1.0, 0.7, 0.5, 0.35, 0.25, 0.15]
    body = s.partials(s.jitter(f0, 0.08), ratios, decays, amps, count, detune=0.004)
    burst = s.bandpass(s.noise(count), 3000.0, 8000.0) * s.env_ad(count, 0.0002, 0.003)
    return s.sat(body * 0.9 + burst * 0.8)


def bell(s: Synth, f0: float, damp: float = 1.0, cracked: bool = False, incomplete: bool = False, count: int | None = None) -> np.ndarray:
    count = count or s.n(2.2)
    ratios = [0.5, 1.0, 1.2, 1.5, 2.0, 2.51, 2.66, 3.0, 4.2]
    decays = [5.0, 2.6, 1.8, 1.4, 0.9, 0.7, 0.6, 0.5, 0.35]
    amps = [0.9, 1.0, 0.6, 0.45, 0.5, 0.25, 0.2, 0.15, 0.1]
    if incomplete:
        keep = [i for i, r in enumerate(ratios) if r not in (1.5, 2.0)]
        ratios = [ratios[i] for i in keep]
        decays = [decays[i] for i in keep]
        amps = [amps[i] for i in keep]
    if cracked:
        ratios.append(2.0 * 1.09)
        decays.append(0.8)
        amps.append(0.35)
    decays = [d * damp for d in decays]
    out = s.partials(f0, ratios, decays, amps, count, detune=0.006, attack=0.001)
    strike = s.bandpass(s.noise(count), 1500.0, 6000.0) * s.env_ad(count, 0.0002, 0.008)
    out = out + strike * 0.5
    if cracked:
        fm = 1.0 + 0.005 * s.sine(11.0, count)
        out = out * fm
    return out


def thump(s: Synth, f_start: float, f_end: float, seconds: float = 0.08, count: int | None = None) -> np.ndarray:
    count = count or s.n(seconds + 0.05)
    t = np.arange(count) / s.sr
    dur = max(seconds, 1e-3)
    freq = f_end + (f_start - f_end) * np.exp(-t / (dur * 0.4))
    phase = 2.0 * np.pi * np.cumsum(freq) / s.sr
    return np.sin(phase) * s.env_ad(count, 0.001, dur * 0.6)


def cloth_swish(s: Synth, seconds: float, lo: float = 400.0, hi: float = 2500.0) -> np.ndarray:
    count = s.n(seconds)
    swept = s.sweep_bandpass(s.noise(count), lo, hi, width=1.9)
    env = s.env_swell(count, seconds * 0.45, 0.0, seconds * 0.22)
    return swept * env


def wood_body(s: Synth, strain: bool = False) -> np.ndarray:
    count = s.n(0.9 if strain else 0.35)
    click = np.zeros(count)
    click[: s.n(0.002)] = s.noise(s.n(0.002))
    if not strain:
        return s.resonators(click, [180.0, 410.0, 760.0], [0.25, 0.2, 0.15], [1.0, 0.6, 0.35])
    train = s.pulse_train(count, 30.0, 0.3)
    t = np.arange(count) / s.sr
    freq = 90.0 + (160.0 - 90.0) * t / t[-1]
    phase = 2.0 * np.pi * np.cumsum(freq) / s.sr
    swept = np.sin(phase) * np.convolve(train, s.env_ad(s.n(0.03), 0.0005, 0.01), mode="same")
    return s.resonators(swept, [1.0], [0.2], [1.0]) * 0.0 + swept * s.env_swell(count, 0.05, 0.5, 0.25)


def glass_modes(s: Synth, f0: float, count: int | None = None) -> np.ndarray:
    count = count or s.n(1.2)
    return s.partials(f0, [1.0, 2.71, 5.15, 8.0], [1.4, 0.9, 0.6, 0.35], [1.0, 0.55, 0.3, 0.15], count, detune=0.002, attack=0.0005)


def glass_shatter(s: Synth) -> np.ndarray:
    count = s.n(0.5)
    out = np.zeros(count)
    for _ in range(int(20 + s.rng.integers(0, 20))):
        start = int(s.rng.integers(0, s.n(0.12)))
        length = s.n(0.008 + s.rng.random() * 0.007)
        f = 2000.0 + s.rng.random() * 5000.0
        hit = s.partials(f, [1.0, 2.71], [0.05, 0.03], [1.0, 0.4], length, attack=0.0002)
        end = min(count, start + length)
        out[start:end] += hit[: end - start] * (0.4 + 0.6 * s.rng.random())
    crackle = s.bandpass(s.noise(count), 2000.0, 9000.0) * s.env_ad(count, 0.001, 0.08) * 0.4
    return out + crackle


def formant_noise(s: Synth, seconds: float, f1: float, f2: float, growl: bool = False) -> np.ndarray:
    count = s.n(seconds)
    if growl:
        src = np.convolve(s.pulse_train(count, 55.0, 0.08), s.env_ad(s.n(0.004), 0.0002, 0.0015), mode="same")
        src = s.lowpass(src + s.pink(count) * 0.3, 2500.0)
    else:
        src = s.pink(count)
    voice = s.bandpass(src, f1 * 0.8, f1 * 1.25) + 0.6 * s.bandpass(src, f2 * 0.85, f2 * 1.18)
    return voice * s.env_swell(count, seconds * 0.15, seconds * 0.2, seconds * 0.3)


def hoof_compression(s: Synth) -> np.ndarray:
    count = s.n(0.18)
    drop = thump(s, 90.0, 45.0, 0.06, count)
    mud = s.bandpass(s.noise(count), 200.0, 600.0) * s.env_ad(count, 0.001, 0.02)
    sub = s.sine(30.0, count) * s.env_ad(count, 0.002, 0.06)
    return drop + mud * 0.7 + sub * 0.5


def chain_grains(s: Synth, seconds: float, grains_per_s: float = 45.0) -> np.ndarray:
    count = s.n(seconds)
    out = np.zeros(count)
    pos = 0.0
    while pos < count:
        length = s.n(0.008 + s.rng.random() * 0.012)
        f = 3000.0 + s.rng.random() * 3000.0
        g = metal_transient(s, f, 0.35, length) * (0.5 + 0.5 * s.rng.random())
        start = int(pos)
        end = min(count, start + length)
        out[start:end] += g[: end - start]
        pos += s.sr / grains_per_s * (0.7 + 0.6 * s.rng.random())
    return s.lowpass(out, 4000.0)


def render(cue: Cue, s: Synth) -> np.ndarray:
    p = cue.params
    r = cue.recipe
    if r == "body":
        # The weapon's own contact voice, before the surface colours it. Weight decides the tail, the low body and how
        # much of the metal transient survives: a light tap is a short bright tick, an Art is a long low crack.
        w = WEAPONS[p["weapon"]]
        weight = p["weight"]
        seconds = {"light": 0.16, "heavy": 0.34, "art": 0.62}[weight]
        low = {"light": 0.35, "heavy": 0.9, "art": 1.4}[weight]
        count = s.n(seconds)
        f0 = w["f0"] * {"light": 1.0, "heavy": 0.72, "art": 0.55}[weight]
        x = metal_transient(s, f0, {"light": 0.5, "heavy": 1.0, "art": 1.6}[weight], count) * 0.9
        x = x + fit(thump(s, 190.0 * w["mass"], 52.0, 0.05 + 0.05 * low, count), count) * low
        if weight != "light":
            x = x + fit(bell(s, f0 * 0.5, damp=1.0 + low, cracked=weight == "art", count=count), count) * (0.35 * low)
        if weight == "art":
            x = x + fit(s.pink(count), count) * 0.12 * s.env_ad(count, 0.004, 0.16)
        return s.sat(x, 1.2 + 0.3 * low)
    if r == "art_cut":
        # A single decisive cut: a fast bandpassed sweep with a bright tail. Used for every Art part after the first
        # and for the Answering Cut's two resolutions.
        w = WEAPONS[p["weapon"]]
        count = s.n(0.36)
        air = s.sweep_bandpass(s.noise(count), 900.0, 3600.0, 0.6)
        x = air * s.env_ad(count, 0.006, 0.09)
        x = x + fit(metal_transient(s, w["f0"] * 1.3, 0.7, count), count) * 0.6
        return s.sat(x, 1.15)
    if r == "guard_enter":
        # Leather and a plate settling: the guard is up.
        count = s.n(0.22)
        x = cloth_swish(s, 0.16, 300.0, 1800.0)
        x = fit(x, count) * 0.8 + fit(thump(s, 150.0, 70.0, 0.05, count), count) * 0.5
        return x
    if r == "guard_exit":
        count = s.n(0.16)
        return fit(cloth_swish(s, 0.12, 500.0, 2600.0), count) * 0.7
    if r == "charge_ready":
        # A rising two-note bloom that stops: the charge has reached full and holding longer buys nothing.
        count = s.n(0.34)
        x = s.sine(520.0, count) * s.env_swell(count, 0.10, 0.05, 0.16)
        x = x + s.sine(780.0, count) * s.env_swell(count, 0.16, 0.04, 0.12) * 0.7
        x = x + fit(metal_transient(s, 2400.0, 0.35, s.n(0.10)), count) * 0.25
        return x
    if r == "impact":
        surface = p["surface"]
        count = s.n(0.45)
        body = thump(s, 110.0, 60.0, 0.08, count)
        if surface in ("iron", "brass", "bone"):
            f0 = {"iron": 1400.0, "brass": 1100.0, "bone": 2600.0}[surface]
            layer = metal_transient(s, f0, 1.0 if surface != "bone" else 0.5, count)
            if surface == "brass":
                layer = layer + 0.35 * bell(s, 330.0, damp=0.15, count=count)
        elif surface == "glass":
            layer = glass_modes(s, 2200.0, count) * 0.8 + fit(glass_shatter(s), count) * 0.4
        elif surface in ("root", "stone"):
            click = np.zeros(count)
            click[: s.n(0.002)] = s.noise(s.n(0.002))
            freqs = [180.0, 410.0, 760.0] if surface == "root" else [260.0, 640.0, 1500.0]
            layer = s.resonators(click, freqs, [0.28, 0.18, 0.12], [1.0, 0.6, 0.35])
            if surface == "stone":
                layer = layer * 0.6 + s.bandpass(s.noise(count), 300.0, 2500.0) * s.env_ad(count, 0.0005, 0.03)
        elif surface == "mud":
            layer = np.zeros(count)
            h = hoof_compression(s)
            layer[: h.shape[0]] += h
        elif surface == "cloth":
            layer = np.zeros(count)
            c = cloth_swish(s, 0.14, 300.0, 1800.0)
            layer[: c.shape[0]] += c
        elif surface == "wax":
            layer = s.bandpass(s.noise(count), 150.0, 900.0) * s.env_ad(count, 0.002, 0.05)
        else:  # flesh
            layer = s.bandpass(s.noise(count), 200.0, 800.0) * s.env_ad(count, 0.002, 0.06) + 0.3 * formant_noise(s, 0.45, 500.0, 1200.0)
        return body * 0.8 + fit(layer, count) * 0.9
    if r == "swing":
        w = WEAPONS[p["weapon"]]
        seconds = w["sweep"] * (1.55 if p.get("heavy") else 1.0) * (1.25 if p.get("miss") else 1.0)
        swish = cloth_swish(s, seconds, 350.0 / w["mass"], 2600.0 / math.sqrt(w["mass"]))
        sheen = s.bandpass(s.noise(swish.shape[0]), w["f0"] * 0.8, w["f0"] * 2.2) * s.env_swell(swish.shape[0], seconds * 0.5, 0.0, seconds * 0.15) * 0.25
        return swish + sheen
    if r == "guard_impact":
        w = WEAPONS[p["weapon"]]
        count = s.n(0.35)
        return metal_transient(s, w["f0"] * 0.7, 1.2, count) + 0.6 * thump(s, 140.0, 70.0, 0.06, count)
    if r == "perfect_guard":
        w = WEAPONS[p["weapon"]]
        count = s.n(0.9)
        return bell(s, w["f0"] * 0.25, damp=0.35, count=count) * 0.9 + metal_transient(s, w["f0"] * 1.3, 0.6, count) * 0.6
    if r == "utility":
        w = WEAPONS[p["weapon"]]
        count = s.n(0.3)
        swish = cloth_swish(s, 0.12, 300.0, 1500.0)
        out = np.zeros(count)
        out[: swish.shape[0]] += swish
        return out + thump(s, 160.0, 80.0, 0.05, count) * 0.7 + metal_transient(s, w["f0"] * 0.5, 0.4, count) * 0.3
    if r == "art":
        w = WEAPONS[p["weapon"]]
        count = s.n(1.6)
        swell = s.bandpass(s.noise(count), 600.0, 3000.0) * s.env_swell(count, 0.5, 0.1, 0.4) * 0.35
        chord = bell(s, w["f0"] * 0.12, damp=0.6, count=count) + 0.6 * bell(s, w["f0"] * 0.18, damp=0.5, count=count)
        shimmer = s.partials(w["f0"] * 0.5, [1.0, 1.5, 2.0], [0.6, 0.5, 0.4], [0.3, 0.2, 0.15], count, detune=0.01, attack=0.3)
        return swell + chord * 0.8 + shimmer
    if r == "equip":
        w = WEAPONS[p["weapon"]]
        count = s.n(0.4)
        click = metal_transient(s, w["f0"] * 0.6, 0.5, count) * 0.6
        rustle = np.zeros(count)
        c = cloth_swish(s, 0.18, 250.0, 1200.0)
        rustle[: c.shape[0]] += c
        return click + rustle * 0.8
    if r == "toll":
        level = p["level"]
        count = s.n(2.4 if level == 100 else 1.2)
        out = s.partials(110.0, [1.0], [1.6], [1.0], count, detune=0.004, attack=0.002)
        if level >= 50:
            out += s.partials(220.0, [1.0], [1.2], [0.8], count, detune=0.004, attack=0.002)
        if level >= 75:
            out += s.partials(264.0, [1.0], [0.9], [0.6], count, detune=0.004, attack=0.002)
        if level >= 100:
            out += s.partials(440.0, [1.0, 1.2, 1.5], [1.8, 1.2, 0.9], [0.9, 0.4, 0.3], count, detune=0.006, attack=0.002)
        strike = s.bandpass(s.noise(count), 800.0, 4000.0) * s.env_ad(count, 0.0002, 0.006) * 0.35
        return out + strike
    if r == "player_hurt":
        return formant_noise(s, 0.42, 450.0 + s.rng.random() * 250.0, 1200.0 + s.rng.random() * 400.0, growl=True)
    if r == "player_dodge":
        c = cloth_swish(s, 0.22, 300.0, 1900.0)
        return c
    if r == "player_guard_break":
        count = s.n(0.7)
        return metal_transient(s, 1800.0, 1.5, count) * 0.8 + fit(glass_shatter(s), count) * 0.5 + thump(s, 120.0, 50.0, 0.1, count) * 0.9
    if r == "phial_start":
        count = s.n(0.35)
        return glass_modes(s, 3100.0, count) * 0.7 + metal_transient(s, 4200.0, 0.3, count) * 0.3
    if r == "phial_apply":
        count = s.n(0.8)
        t = np.arange(count) / s.sr
        freq = 320.0 + 180.0 * t / t[-1]
        phase = 2.0 * np.pi * np.cumsum(freq) / s.sr
        tone = np.sin(phase) * s.env_swell(count, 0.25, 0.2, 0.25)
        drip = s.bandpass(s.noise(count), 1500.0, 5000.0) * s.env_swell(count, 0.1, 0.3, 0.2) * 0.15
        return tone + drip
    if r == "player_death":
        count = s.n(3.2)
        low = bell(s, 82.5, damp=1.3, incomplete=True, count=count)
        wind = s.bandpass(s.noise(count), 120.0, 700.0) * s.env_swell(count, 0.4, 0.8, 1.2) * 0.25
        return low + wind
    if r == "break_burst":
        count = s.n(1.1)
        grains = np.zeros(count)
        g = chain_grains(s, 0.45, 70.0)
        grains[: g.shape[0]] += g
        return grains * 0.7 + bell(s, 220.0, damp=0.35, cracked=True, count=count) * 0.8 + thump(s, 130.0, 55.0, 0.12, count) * 0.9
    if r == "undeflectable_pulse":
        count = s.n(1.0)
        env = s.env_swell(count, 0.35, 0.0, 0.5)
        trem = 1.0 - 0.35 * (0.5 - 0.5 * np.cos(2.0 * np.pi * 7.0 * np.arange(count) / s.sr))
        pulse = (s.sine(58.6, count) + s.sine(62.5, count)) * 0.5 * env * trem
        pulse = s.lowpass(pulse, 400.0)
        return pulse
    if r == "telegraph_generic":
        count = s.n(0.6)
        return bell(s, 220.0, damp=0.12, count=count) + thump(s, 100.0, 60.0, 0.05, count) * 0.4
    if r == "ui_refuse":
        count = s.n(0.16)
        return s.lowpass(s.bandpass(s.noise(count), 150.0, 500.0) * s.env_ad(count, 0.001, 0.03), 900.0) + thump(s, 140.0, 90.0, 0.04, count) * 0.6
    if r == "ui_confirm":
        count = s.n(0.5)
        return bell(s, 660.0, damp=0.3, count=count) * 0.8
    if r == "ui_move":
        count = s.n(0.08)
        return metal_transient(s, 5200.0, 0.25, count) * 0.5
    if r == "ui_death_screen":
        count = s.n(3.0)
        return bell(s, 110.0, damp=1.2, incomplete=True, count=count) + bell(s, 165.0, damp=0.9, incomplete=True, count=count) * 0.5
    raise ValueError(f"unknown recipe {r}")


# --------------------------------------------------------------------------------------------------------------------
# io
# --------------------------------------------------------------------------------------------------------------------


def fnv1a(text: str) -> int:
    h = 0x811C9DC5
    for b in text.encode("utf-8"):
        h ^= b
        h = (h * 0x01000193) & 0xFFFFFFFF
    return h


def write_wav(path: Path, samples: np.ndarray, sr: int) -> int:
    pcm = np.clip(np.round(samples * 32767.0), -32768, 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(pcm.tobytes())
    return pcm.shape[0]


def file_name(cue_id: str, variant: int) -> str:
    return cue_id.replace(".", "_") + f"_v{variant}.wav"


def main(argv: list[str]) -> int:
    parser = argparse.ArgumentParser(description="BELLWROUGHT procedural SFX generator (deterministic)")
    parser.add_argument("--out", default="Assets/Bellwrought/Audio/Generated", help="output folder (repo-relative or absolute)")
    parser.add_argument("--seed", type=int, default=DEFAULT_SEED)
    parser.add_argument("--sample-rate", type=int, default=DEFAULT_SR)
    parser.add_argument("--list", action="store_true", help="print the cue table and exit")
    parser.add_argument("--only", default="", help="render only cues whose id starts with this prefix")
    try:
        args = parser.parse_args(argv)
    except SystemExit:
        return 2
    cues = cue_table()
    if args.list:
        for c in cues:
            print(f"{c.id:40s} {c.bus:10s} x{c.variants} {c.recipe}")
        print(f"{len(cues)} cues, {sum(c.variants for c in cues)} files")
        return 0
    out_dir = Path(args.out)
    if not out_dir.is_absolute():
        out_dir = Path(__file__).resolve().parents[2] / out_dir
    out_dir.mkdir(parents=True, exist_ok=True)
    manifest_cues = []
    total_samples = 0
    written = 0
    for cue in cues:
        if args.only and not cue.id.startswith(args.only):
            continue
        files = []
        for v in range(1, cue.variants + 1):
            seed = (args.seed ^ fnv1a(cue.id) ^ ((v * 0x9E3779B9) & 0xFFFFFFFF)) & 0xFFFFFFFF
            s = Synth(args.sample_rate, np.random.default_rng(seed))
            samples = s.finish(render(cue, s), cue.peak_dbfs)
            name = file_name(cue.id, v)
            total_samples += write_wav(out_dir / name, samples, args.sample_rate)
            files.append(name)
            written += 1
        manifest_cues.append(
            {
                "id": cue.id,
                "bus": cue.bus,
                "files": files,
                "peakDbfs": cue.peak_dbfs,
                "gainDb": cue.gain_db,
                "gainJitterDb": cue.gain_jitter_db,
                "pitchJitterSemitones": cue.pitch_jitter_semitones,
                "maxVoices": cue.max_voices,
                "cooldownTicks": cue.cooldown_ticks,
                "loop": cue.loop,
            }
        )
    manifest = {
        "schema": SCHEMA,
        "generator": "Tools/audio/synth_sfx.py",
        "seed": args.seed,
        "sampleRate": args.sample_rate,
        "bitDepth": 16,
        "peakDbfs": PEAK_DBFS,
        "peakDbfsIsPerCue": True,
        "cues": manifest_cues,
    }
    (out_dir / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    seconds = total_samples / args.sample_rate
    print(f"WROTE {written} wav file(s) for {len(manifest_cues)} cue(s), {seconds:.1f} s of audio, seed {args.seed}, {args.sample_rate} Hz -> {out_dir}")
    print(f"MANIFEST {out_dir / 'manifest.json'}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
