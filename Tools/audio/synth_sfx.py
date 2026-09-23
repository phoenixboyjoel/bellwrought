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

# ---- Wave H (H3). The boss's own voice, the bed and the theme.
#
# Every number below is derived from the ladder ABOVE, which was measured off our own files - not from a DS3 figure.
# RESEARCH_atmosphere.md section 6.2 explicitly declined to invent a LUFS/dB reference ("I have no measured LUFS figure
# for DS3 and will not invent one; set it by ear against the loudest attack and then hold that relationship"), so the
# relationship is set against OUR loudest attack:
#   break.burst / body_art  -4 dBFS  ... the loudest events in the game
#   telegraph.generic      -12       ... a tell must be heard over a swing
#   body_light             -15, surface -16, swing_light -18
# A Morrowfang tell therefore sits at telegraph.generic's slot (-12) with the six HIGH-severity branches 2 dB above it,
# because the runtime severity trim only spans 1.8 dB (AudioRouter intensity 0.7 -> -1.8 dB, 1.0 -> 0 dB) and that is
# not enough on its own to separate "the hound clicked its collar" from "the hound is about to leave the ground".
# The hurt voices sit UNDER the weapon body that causes them (a victim layer, not a replacement for the impact), and
# the death voice sits at the -5 "major" slot with player.death.
PEAK_BOSS_TELL = -12.0        # Low / Medium severity branch tells
PEAK_BOSS_TELL_HIGH = -10.0   # High severity branch tells (the six undeflectable branches)
PEAK_BOSS_HURT_LIGHT = -14.0  # 1 dB under weapon body_light: a layer beneath the hit, never louder than it
PEAK_BOSS_HURT_HEAVY = -10.0  # 1 dB under body_heavy
PEAK_BOSS_HURT_BREAK = -7.0   # under break.burst (-4), audible through it
PEAK_BOSS_PHASE = -6.0
PEAK_BOSS_DEATH = -5.0
# The bed and the theme are CONTINUOUS, so their peak is not their loudness: a bed peaking at -18 dBFS runs at roughly
# -30 dBFS RMS, and the Combat snapshot then puts Ambience a further -12 dB down (AudioSnapshotTable). A boss wind-up at
# -12 dBFS on a 0 dB Telegraphs bus is ~30 dB over the bed. That is the relationship section 6.2 asks to hold.
PEAK_AMBIENCE_BED = -18.0
PEAK_AMBIENCE_ONESHOT = -21.0
PEAK_MUSIC = -12.0            # Music bus is -6 in Combat -> ~-18 dBFS peak, under every impact
PEAK_MUSIC_PHASE2 = -10.0     # phase two is allowed to be 2 dB bigger; the snapshot lifts Music to -3 during the turn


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
    cues.extend(morrowfang_cues())
    cues.extend(atmosphere_cues())
    return cues


# --------------------------------------------------------------------------------------------------------------------
# Wave H (H3): Morrowfang's voice
# --------------------------------------------------------------------------------------------------------------------
#
# The eleven ids below are NOT invented here. They are authored in Scripts/Bosses/Morrowfang/MorrowfangIds.cs:56-66 and
# have been referenced by the attack table since Wave B; what did not exist was a sound behind any of them, so every
# tell fell through to telegraph.generic. The `tell` column in each comment is the branch's own authored TellReads
# string (MorrowfangAttackTable.cs) - the brief, verbatim, that each recipe is built to realise.
#
# hurt_light / hurt_heavy / hurt_break / death / phase_two are new ids in the same family. They have no authored
# counterpart because nothing in the project ever asked the boss to make a sound when it was hit or when it died.


def morrowfang_cues() -> list[Cue]:
    m = "morrowfang.cue."
    return [
        # tell: "mouth closes; head pulls six inches back; ONE DRY CLICK FROM THE COLLAR; weight shifts to the rear paws"
        Cue(m + "collar_click_one", "Telegraphs", "mf_collar_click", variants=3, peak_dbfs=PEAK_BOSS_TELL,
            pitch_jitter_semitones=0.4, max_voices=2, cooldown_ticks=4, params={"clicks": 1}),
        # tell: "the rake tell, but the collar gives TWO CLICKS instead of one - the branch is readable before the first paw moves"
        Cue(m + "collar_click_two", "Telegraphs", "mf_collar_click", variants=2, peak_dbfs=PEAK_BOSS_TELL,
            pitch_jitter_semitones=0.25, max_voices=2, cooldown_ticks=4, params={"clicks": 2}),
        # tell: "near shoulder rises; paw opens; THE CHAIN SWINGS OPPOSITE the attack direction (the chain names the side)"
        Cue(m + "shoulder_rise", "Telegraphs", "mf_shoulder_rise", variants=3, peak_dbfs=PEAK_BOSS_TELL,
            pitch_jitter_semitones=0.4, max_voices=2, cooldown_ticks=4),
        # tell: "chest lowers; rear legs compress; the chain draws taut across the floor; A LOW RISING BELL TONE"
        Cue(m + "chest_low", "Telegraphs", "mf_chest_low", variants=2, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.2, max_voices=2, cooldown_ticks=8),
        # tell: "...THE CHAIN DRAWS TAUT ACROSS THE FLOOR..." - the collar-toll / broken-toll plant
        Cue(m + "chain_taut", "Telegraphs", "mf_chain_taut", variants=2, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.3, max_voices=2, cooldown_ticks=6),
        # tell: "drops a shoulder into the turn and THE CHAIN LIFTS, then LIES DOWN as a visible floor trail"
        Cue(m + "chain_drag", "Telegraphs", "mf_chain_drag", variants=2, peak_dbfs=PEAK_BOSS_TELL,
            pitch_jitter_semitones=0.3, max_voices=2, cooldown_ticks=10),
        # tell: "the difference arrives mid-attack as A METALLIC SNAG and a full-body check"
        Cue(m + "chain_snag", "Telegraphs", "mf_chain_snag", variants=2, peak_dbfs=PEAK_BOSS_TELL,
            pitch_jitter_semitones=0.3, max_voices=2, cooldown_ticks=6),
        # tell: "one forepaw SCRAPES A LONG LINE IN THE STONE, THE BELL COLLAR DROPS TO SHIN HEIGHT, the whole body lines up behind it"
        Cue(m + "paw_scrape", "Telegraphs", "mf_paw_scrape", variants=2, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.25, max_voices=2, cooldown_ticks=10),
        # tell: "the Chain Pounce tell, but THE CRACKED COLLAR RINGS TWICE - the sequence is announced before the first leap"
        Cue(m + "two_bell", "Telegraphs", "mf_two_bell", variants=2, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.15, max_voices=2, cooldown_ticks=12),
        # tell: "THE COLLAR FRAGMENT RINGS FLAT AND DOES NOT STOP RINGING; the hound comes forward off both forelegs at once"
        Cue(m + "first_toll_frenzy", "Telegraphs", "mf_frenzy", variants=1, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=20),
        # tell: "the Collar Toll plant, but AMBER LIGHT IS ALREADY SPILLING FROM THE COLLAR FRACTURE before the strike"
        #       (the shards step: the fracture itself, mid-branch)
        Cue(m + "collar_break", "Telegraphs", "mf_collar_break", variants=1, peak_dbfs=PEAK_BOSS_TELL_HIGH,
            pitch_jitter_semitones=0.1, max_voices=1, cooldown_ticks=20),

        # ---- vocalisations. No authored id existed; these are new (see H3_VOICE.md, shared-contract request 2).
        Cue(m + "hurt_light", "Boss", "mf_hurt", variants=3, peak_dbfs=PEAK_BOSS_HURT_LIGHT,
            pitch_jitter_semitones=0.8, max_voices=2, cooldown_ticks=9, params={"weight": "light"}),
        Cue(m + "hurt_heavy", "Boss", "mf_hurt", variants=3, peak_dbfs=PEAK_BOSS_HURT_HEAVY,
            pitch_jitter_semitones=0.6, max_voices=2, cooldown_ticks=9, params={"weight": "heavy"}),
        Cue(m + "hurt_break", "Boss", "mf_hurt", variants=1, peak_dbfs=PEAK_BOSS_HURT_BREAK,
            pitch_jitter_semitones=0.2, max_voices=1, cooldown_ticks=60, params={"weight": "break"}),
        Cue(m + "phase_two", "Boss", "mf_phase_two", variants=1, peak_dbfs=PEAK_BOSS_PHASE,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=120),
        Cue(m + "death", "Boss", "mf_death", variants=1, peak_dbfs=PEAK_BOSS_DEATH,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=120),
    ]


# --------------------------------------------------------------------------------------------------------------------
# Wave H (H3): the bed and the theme
# --------------------------------------------------------------------------------------------------------------------
#
# The Music and Ambience buses have existed since Wave B, are mixed into all eight snapshots, and carry two pooled
# voices each - and until now carried zero cues, so the arena was silent between exchanges. RESEARCH_atmosphere.md
# section 6.1/6.2/6.3 sets the structure and it is a DESIGN CONSTRAINT, not a hole to fill:
#   * exploration (here: the hub) is deliberately unscored - one continuous broadband bed and nothing else;
#   * the bed is "a constant unidentifiable noise" treated with reverb, plus two or three sparse diegetic one-shots on
#     long randomised intervals, "long enough apart that they never form a rhythm";
#   * boss music ENTERS ON A THRESHOLD, not a fade - the abruptness is the effect;
#   * phase two is "mass -> collapse -> a single exposed instrument", not "add more layers".
# The bed loops have NO placed events for exactly that reason: a struck object inside a 20 s loop is a metronome.
# Everything sparse lives in the one-shot cues and is scheduled with jitter by AmbienceDirector.


def atmosphere_cues() -> list[Cue]:
    return [
        Cue("ambience.arena.morrowfang", "Ambience", "amb_bed", variants=1, peak_dbfs=PEAK_AMBIENCE_BED,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=0, loop=True,
            params={"seconds": 20.0, "room": "arena"}),
        Cue("ambience.hub.cloister", "Ambience", "amb_bed", variants=1, peak_dbfs=PEAK_AMBIENCE_BED,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=0, loop=True,
            params={"seconds": 16.0, "room": "hub"}),
        Cue("ambience.cue.bell_distant", "Ambience", "amb_bell_distant", variants=2, peak_dbfs=PEAK_AMBIENCE_ONESHOT,
            pitch_jitter_semitones=1.5, max_voices=1, cooldown_ticks=300),
        Cue("ambience.cue.stone_settle", "Ambience", "amb_stone_settle", variants=2, peak_dbfs=PEAK_AMBIENCE_ONESHOT,
            pitch_jitter_semitones=2.0, max_voices=1, cooldown_ticks=180),
        Cue("ambience.cue.chain_shift", "Ambience", "amb_chain_shift", variants=2, peak_dbfs=PEAK_AMBIENCE_ONESHOT,
            pitch_jitter_semitones=2.0, max_voices=1, cooldown_ticks=180),
        Cue("music.morrowfang.phase_one", "Music", "mus_phase_one", variants=1, peak_dbfs=PEAK_MUSIC,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=0, loop=True),
        Cue("music.morrowfang.phase_two", "Music", "mus_phase_two", variants=1, peak_dbfs=PEAK_MUSIC_PHASE2,
            gain_jitter_db=0.0, pitch_jitter_semitones=0.0, max_voices=1, cooldown_ticks=0, loop=True),
    ]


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

    def finish_loop(self, x: np.ndarray, peak_db: float) -> np.ndarray:
        """finish() for a looping cue: no tail fade, because a 4 ms dip at the end IS the audible loop point.

        Everything else is safe to keep: the mean removal is a constant, and the FFT filters here are CIRCULAR
        (np.fft.rfft/irfft over exactly `count` samples), so filtering a loop leaves it a loop. That is why no loop
        recipe may use sweep_bandpass (segment-wise, Hann-windowed, fades at both ends), resonators or np.convolve
        (both linear convolutions padded to 2*count) - use loop_freq() sines and wrap_tail() instead.
        """
        x = x - np.mean(x)
        x = self.highpass(x, 24.0)
        peak = float(np.max(np.abs(x))) + 1e-9
        return x * (10.0 ** (peak_db / 20.0) / peak)

    def loop_freq(self, hz: float, count: int) -> float:
        """Snap a frequency to the nearest whole number of cycles in `count` samples, so the sine is seamless.

        At a 20 s loop the grid is 0.05 Hz, i.e. under 0.6 cents at 146 Hz - inaudible, and the alternative is a click
        once per loop for every sustained partial in the piece.
        """
        cycles = max(1, int(round(hz * count / self.sr)))
        return cycles * self.sr / count

    def loop_sine(self, hz: float, count: int, phase: float = 0.0) -> np.ndarray:
        return self.sine(self.loop_freq(hz, count), count, phase)

    def loop_lfo(self, cycles: int, count: int, phase: float = 0.0) -> np.ndarray:
        """0..1 raised cosine with exactly `cycles` periods across the loop."""
        return 0.5 - 0.5 * np.cos(2.0 * np.pi * cycles * np.arange(count) / count + phase)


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


def place(dst: np.ndarray, src: np.ndarray, start: int) -> np.ndarray:
    """Mix `src` into `dst` at sample `start`, truncating at the end of `dst`."""
    n = dst.shape[0]
    if start >= n or src.shape[0] == 0:
        return dst
    if start < 0:
        src = src[-start:]
        start = 0
    end = min(n, start + src.shape[0])
    dst[start:end] += src[: end - start]
    return dst


def wrap_tail(x: np.ndarray, count: int) -> np.ndarray:
    """Fold everything past `count` back onto the head, so a decay that runs off the end reappears at the loop point.

    Without this, every bell struck in the last two bars of a loop is cut dead at the seam. With it the loop is a true
    cylinder: the tail of bar 8 is already ringing underneath bar 1.
    """
    if x.shape[0] <= count:
        return fit(x, count)
    head = x[:count].copy()
    tail = x[count:]
    i = 0
    while i < tail.shape[0]:
        seg = tail[i:i + count]
        head[: seg.shape[0]] += seg
        i += count
    return head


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


def glide_partials(s: Synth, f_start: float, f_end: float, ratios: list[float], amps: list[float], count: int, shape: float = 0.55) -> np.ndarray:
    """Partials whose fundamental glides f_start -> f_end. `bell()` cannot do this: its partials are fixed sines.

    Needed for Morrowfang's "a low rising bell tone" (Chain Pounce) and for the death howl's falling contour.
    """
    t = np.arange(count) / s.sr
    u = t / max(t[-1], 1e-9)
    base = f_start + (f_end - f_start) * np.power(u, shape)
    out = np.zeros(count)
    for r, a in zip(ratios, amps):
        f = base * r
        if float(np.max(f)) >= s.sr * 0.45:
            continue
        phase = 2.0 * np.pi * np.cumsum(f) / s.sr
        out += a * np.sin(phase + s.rng.random() * 6.283)
    return out


def stone_scrape(s: Synth, seconds: float, f_start: float = 2600.0, f_end: float = 700.0, grit: float = 0.6) -> np.ndarray:
    """A claw or a chain dragged over flagstone: a descending band of noise plus discrete grit impacts."""
    count = s.n(seconds)
    swept = s.sweep_bandpass(s.noise(count), f_start, f_end, width=1.6)
    train = s.pulse_train(count, 190.0, 0.6)
    gr = np.convolve(train * s.noise(count), s.env_ad(s.n(0.005), 0.0002, 0.0018), mode="same")
    return swept + s.bandpass(gr, 700.0, 5200.0) * grit


def beast_voice(s: Synth, seconds: float, f0_start: float, f0_end: float, f1: float, f2: float,
                rasp: float = 0.35, swell: float = 0.12, hold: float = 0.30, fall: float = 0.45) -> np.ndarray:
    """A quadruped's throat: a glottal pulse train with a moving rate, filtered through two formants plus chest.

    formant_noise() gives a static growl; this one has a pitch CONTOUR, which is the whole difference between a grunt
    and a howl. f0 is the vocal-fold rate (a large hound sits far below a human's 110 Hz), f1/f2 the formants.
    """
    count = s.n(seconds)
    t = np.arange(count) / s.sr
    u = t / max(t[-1], 1e-9)
    f0 = f0_start + (f0_end - f0_start) * u
    cycles = np.cumsum(f0) / s.sr
    pulses = np.zeros(count)
    marks = np.searchsorted(cycles, np.arange(1.0, float(cycles[-1]) + 1.0))
    marks = marks[marks < count]
    if marks.shape[0] > 0:
        pulses[marks] = 1.0
    src = np.convolve(pulses, s.env_ad(s.n(0.005), 0.0002, 0.0018), mode="same")[:count]
    src = src + s.pink(count) * rasp
    voice = s.bandpass(src, f1 * 0.72, f1 * 1.32) + 0.65 * s.bandpass(src, f2 * 0.84, f2 * 1.22) + 0.35 * s.lowpass(src, 260.0)
    return voice * s.env_swell(count, seconds * swell, seconds * hold, seconds * fall)


def collar_click(s: Synth, count: int) -> np.ndarray:
    """One dry click from the bell collar: a brass tick with the ring caught before it can become a note."""
    tick = metal_transient(s, s.jitter(1180.0, 0.05), 0.20, count) * 0.95
    caught = fit(bell(s, s.jitter(565.0, 0.03), damp=0.085, count=count), count) * 0.45
    return tick + caught


def render_morrowfang(cue: Cue, s: Synth) -> np.ndarray | None:
    """The eleven authored tells plus the vocalisations. Each block quotes the TellReads line it realises."""
    p = cue.params
    r = cue.recipe

    if r == "mf_collar_click":
        # "one dry click from the collar" / "the collar gives TWO clicks instead of one".
        # The whole read is the COUNT, so the two clicks must be far enough apart to be counted (110 ms, well over the
        # ~30 ms at which two transients fuse) and the second must be the same object, not a new one.
        clicks = int(p.get("clicks", 1))
        gap = 0.112
        count = s.n(0.26 + gap * (clicks - 1))
        one = s.n(0.22)
        out = np.zeros(count)
        for i in range(clicks):
            layer = collar_click(s, one) * (1.0 if i == 0 else 0.86)
            place(out, layer, s.n(gap) * i)
        # "weight shifts to the rear paws" - a soft shuffle under the click, never competing with it
        place(out, thump(s, 96.0, 52.0, 0.05, s.n(0.12)) * 0.22, s.n(0.035))
        place(out, s.lowpass(s.noise(s.n(0.10)), 900.0) * s.env_ad(s.n(0.10), 0.006, 0.030) * 0.10, s.n(0.045))
        return out

    if r == "mf_shoulder_rise":
        # "near shoulder rises; paw opens; the chain swings opposite the attack direction (the chain names the side)".
        # The informative part is the CHAIN SWING, so the chain grains rise in density and pitch across the cue while
        # the hide/muscle layer under them swells - one gesture, upward.
        count = s.n(0.50)
        grains = fit(chain_grains(s, 0.36, 26.0), count)
        rise = np.linspace(0.25, 1.0, count) ** 1.4
        out = s.highpass(grains, 900.0) * rise * 0.9
        hide = s.bandpass(s.pink(count), 220.0, 1400.0) * s.env_swell(count, 0.30, 0.04, 0.12) * 0.45
        creak = fit(s.resonators(fit(s.noise(s.n(0.003)), count), [92.0, 168.0, 331.0], [0.18, 0.13, 0.09], [1.0, 0.5, 0.3]), count) * 0.30
        return out + hide + creak

    if r == "mf_chest_low":
        # "chest lowers; rear legs compress; the chain draws taut across the floor; A LOW RISING BELL TONE".
        # The rising bell is the one thing in the kit that says LEAVING THE GROUND, so it is the loudest layer and it
        # is genuinely a glide (bell() cannot glide). 58 -> 104 Hz over 0.62 s, bell ratios, swelling and then stopping
        # dead - the stop is the launch.
        count = s.n(0.86)
        tone = glide_partials(s, 58.0, 104.0, [1.0, 2.0, 2.51, 3.0, 4.2], [1.0, 0.55, 0.30, 0.22, 0.10], count, shape=0.70)
        tone = tone * s.env_swell(count, 0.62, 0.04, 0.16)
        chest = fit(thump(s, 150.0, 44.0, 0.13, s.n(0.28)), count) * 0.60       # the chest going down
        compress = s.lowpass(s.bandpass(s.pink(count), 110.0, 620.0), 900.0) * s.env_swell(count, 0.22, 0.20, 0.30) * 0.20
        taut = s.lowpass(fit(chain_grains(s, 0.22, 34.0), count), 2400.0) * 0.20
        return tone * 1.35 + chest + compress + place(np.zeros(count), taut[: s.n(0.22)], s.n(0.30))

    if r == "mf_chain_taut":
        # "the chain draws taut across the floor" - links dragging at a falling rate, then a hard metallic STOP.
        # The stop is the information: the slack is gone, the next thing that moves is the hound.
        count = s.n(0.58)
        drag = fit(chain_grains(s, 0.34, 52.0), count)
        slow = np.linspace(1.0, 0.25, count) ** 0.8
        out = drag * slow * 0.85
        out = out + fit(stone_scrape(s, 0.30, 1800.0, 900.0, 0.35), count) * 0.30
        place(out, metal_transient(s, 1750.0, 0.55, s.n(0.20)) * 0.95, s.n(0.355))
        place(out, thump(s, 120.0, 58.0, 0.05, s.n(0.14)) * 0.40, s.n(0.360))
        return out

    if r == "mf_chain_drag":
        # "drops a shoulder into the turn and the chain LIFTS, then LIES DOWN as a visible floor trail".
        # Two halves: the lift (grains up, stone gone) and the lay-down (grains settling, stone back).
        count = s.n(1.02)
        grains = fit(chain_grains(s, 0.95, 38.0), count)
        lift = s.env_swell(count, 0.30, 0.16, 0.42)
        out = grains * (0.45 + 0.75 * lift)
        floor = fit(stone_scrape(s, 0.55, 1500.0, 520.0, 0.55), count) * 0.5
        out = out + place(np.zeros(count), floor[: s.n(0.55)], s.n(0.42))
        out = out + s.bandpass(s.pink(count), 90.0, 300.0) * s.env_swell(count, 0.28, 0.30, 0.34) * 0.22
        return out

    if r == "mf_chain_snag":
        # "the difference arrives mid-attack as a METALLIC SNAG and a full-body check".
        # A snag is an arrest: dense links, then nothing, then the mass arriving against the stop.
        count = s.n(0.56)
        out = fit(chain_grains(s, 0.15, 95.0), count) * 0.8
        place(out, metal_transient(s, 2350.0, 0.95, s.n(0.26)) * 1.0, s.n(0.145))
        place(out, thump(s, 128.0, 46.0, 0.11, s.n(0.26)) * 0.85, s.n(0.185))    # the body check
        place(out, fit(bell(s, 420.0, damp=0.22, cracked=True, count=s.n(0.30)), s.n(0.30)) * 0.35, s.n(0.150))
        return out

    if r == "mf_paw_scrape":
        # "one forepaw SCRAPES A LONG LINE IN THE STONE, THE BELL COLLAR DROPS TO SHIN HEIGHT, the whole body lines up".
        # The longest tell in the kit and the one with two distinct events: a 0.62 s scrape, then the collar falling.
        count = s.n(0.98)
        out = fit(stone_scrape(s, 0.64, 2800.0, 650.0, 0.75), count) * s.env_swell(count, 0.16, 0.34, 0.22)
        drop = glide_partials(s, 300.0, 186.0, [1.0, 2.0, 2.66], [1.0, 0.45, 0.22], s.n(0.34), shape=0.5)
        drop = drop * s.env_ad(s.n(0.34), 0.004, 0.12)
        place(out, drop * 0.85, s.n(0.60))
        place(out, thump(s, 110.0, 50.0, 0.07, s.n(0.20)) * 0.55, s.n(0.625))
        return out

    if r == "mf_two_bell":
        # "the CRACKED COLLAR RINGS TWICE - the sequence is announced before the first leap".
        # Same object as collar_click, but rung not clicked, cracked, and unmistakably twice. 0.30 s apart.
        count = s.n(1.26)
        out = np.zeros(count)
        for i, (f, amp) in enumerate(((198.0, 1.0), (191.0, 0.90))):
            ring = bell(s, f, damp=0.55, cracked=True, count=s.n(0.95))
            place(out, ring * amp, s.n(0.30) * i)
        place(out, fit(chain_grains(s, 0.18, 30.0), s.n(0.18)) * 0.30, s.n(0.13))
        place(out, thump(s, 105.0, 52.0, 0.06, s.n(0.16)) * 0.30, s.n(0.0))
        return out

    if r == "mf_frenzy":
        # "the collar fragment RINGS FLAT AND DOES NOT STOP RINGING; the hound comes forward off BOTH FORELEGS AT ONCE".
        # "Flat" = the partials are no longer a bell: near-unison ratios that beat against each other instead of
        # resolving, with the longest decays in the whole set, so it is still there when the attack lands.
        count = s.n(1.72)
        flat = s.partials(196.0, [1.0, 1.006, 1.492, 2.011, 2.026, 3.04], [2.4, 2.2, 1.7, 1.3, 1.25, 0.9],
                          [1.0, 0.85, 0.45, 0.40, 0.36, 0.18], count, detune=0.0015, attack=0.0015)
        trem = 1.0 - 0.18 * (0.5 - 0.5 * np.cos(2.0 * np.pi * 5.5 * np.arange(count) / s.sr))
        out = flat * trem
        place(out, s.lowpass(metal_transient(s, 2100.0, 0.5, s.n(0.22)), 5000.0) * 0.22, 0)
        for t0 in (0.0, 0.085):                                                  # both forelegs, all but together
            place(out, thump(s, 130.0, 44.0, 0.10, s.n(0.26)) * 0.55, s.n(t0))
        place(out, fit(beast_voice(s, 0.55, 88.0, 74.0, 320.0, 860.0, rasp=0.28, swell=0.10, hold=0.35, fall=0.45), s.n(0.55)) * 0.32, s.n(0.10))
        return out

    if r == "mf_collar_break":
        # "AMBER LIGHT IS ALREADY SPILLING FROM THE COLLAR FRACTURE before the strike" - the fracture itself.
        # The collar is brass over an amber (glass, per D-022) core, so the break is a cracked toll plus a shard spray.
        count = s.n(1.08)
        out = fit(bell(s, 262.0, damp=0.65, cracked=True, count=count), count) * 0.9
        out = out + fit(glass_shatter(s), count) * 0.55
        out = out + fit(chain_grains(s, 0.30, 60.0), count) * 0.35
        place(out, thump(s, 140.0, 48.0, 0.12, s.n(0.32)) * 0.7, 0)
        place(out, fit(bell(s, 110.0, damp=1.1, incomplete=True, count=s.n(0.85)), s.n(0.85)) * 0.5, s.n(0.06))
        return out

    if r == "mf_hurt":
        # The layer this game has never had: the thing being hit says so. Three weights, matching the body cue's own
        # three ImpulseCategory buckets, so audio alone separates a jab from a maul (acceptance criterion 6).
        weight = p.get("weight", "light")
        if weight == "light":
            # a closed-mouth grunt through the nose: short, no mouth opening, no chain
            out = beast_voice(s, 0.24, 108.0, 94.0, 380.0, 1020.0, rasp=0.32, swell=0.10, hold=0.20, fall=0.55)
            return out * 0.9 + fit(thump(s, 112.0, 68.0, 0.04, s.n(0.24)), s.n(0.24)) * 0.22
        if weight == "heavy":
            # the mouth opens: lower, longer, brighter second formant, and the collar answers
            count = s.n(0.52)
            out = fit(beast_voice(s, 0.50, 92.0, 64.0, 248.0, 720.0, rasp=0.30, swell=0.06, hold=0.26, fall=0.50), count)
            place(out, s.lowpass(fit(chain_grains(s, 0.22, 34.0), s.n(0.22)), 1900.0) * 0.13, s.n(0.05))
            place(out, thump(s, 118.0, 42.0, 0.10, s.n(0.28)) * 0.60, 0)
            out = out + s.lowpass(s.pink(count), 340.0) * s.env_swell(count, 0.04, 0.16, 0.30) * 0.28
            return out
        # break: the bellow at the moment the collar meter trips - rises, cracks, and falls away
        count = s.n(1.05)
        out = fit(beast_voice(s, 1.0, 78.0, 118.0, 280.0, 1250.0, rasp=0.55, swell=0.18, hold=0.30, fall=0.42), count) * 1.0
        place(out, fit(bell(s, 190.0, damp=0.5, cracked=True, count=s.n(0.7)), s.n(0.7)) * 0.45, s.n(0.14))
        place(out, thump(s, 135.0, 45.0, 0.13, s.n(0.34)) * 0.5, 0)
        return out

    if r == "mf_phase_two":
        # The collar finally gives. Phase two has had a camera move, a snapshot and an animation since Wave B and no
        # sound at all (AUDIT_hit_feedback.md channel 8b: "No cue, no impulse").
        count = s.n(2.35)
        roar = fit(beast_voice(s, 1.7, 72.0, 132.0, 270.0, 1320.0, rasp=0.6, swell=0.26, hold=0.28, fall=0.40), count) * 1.0
        out = roar
        place(out, s.lowpass(fit(glass_shatter(s), s.n(0.5)), 4500.0) * 0.30, s.n(0.55))
        place(out, fit(bell(s, 246.0, damp=1.0, cracked=True, count=s.n(1.6)), s.n(1.6)) * 0.75, s.n(0.55))
        swell = glide_partials(s, 48.0, 96.0, [1.0, 2.0, 3.0], [1.0, 0.4, 0.2], count, shape=0.9)
        out = out + swell * s.env_swell(count, 1.25, 0.10, 0.60) * 0.55
        place(out, fit(chain_grains(s, 0.55, 55.0), s.n(0.55)) * 0.35, s.n(0.60))
        return out

    if r == "mf_death":
        # "the boss has no voice ... Boss death plays no sound at all". A falling howl that breaks into the collar
        # coming apart, the chain going slack on stone, and a low incomplete toll left ringing. 3.2 s, which is the
        # 2.6 s death clip plus its settle.
        count = s.n(3.25)
        howl = fit(beast_voice(s, 2.0, 122.0, 58.0, 300.0, 980.0, rasp=0.5, swell=0.08, hold=0.22, fall=0.60), count)
        out = howl * 1.0
        place(out, fit(bell(s, 96.0, damp=1.5, incomplete=True, count=s.n(2.6)), s.n(2.6)) * 0.8, s.n(0.55))
        place(out, fit(chain_grains(s, 0.9, 26.0), s.n(0.9)) * 0.40, s.n(0.95))
        place(out, thump(s, 96.0, 38.0, 0.20, s.n(0.55)) * 0.8, s.n(1.05))       # the body reaching the floor
        place(out, fit(stone_scrape(s, 0.5, 900.0, 320.0, 0.3), s.n(0.5)) * 0.25, s.n(1.15))
        out = out + s.bandpass(s.pink(count), 90.0, 520.0) * s.env_swell(count, 0.9, 0.5, 1.4) * 0.12
        return out

    return None


def render_atmosphere(cue: Cue, s: Synth) -> np.ndarray | None:
    r = cue.recipe
    p = cue.params

    if r == "amb_bed":
        # "The ambiences of Dark Souls are sparse and usually consist mainly of a CONSTANT UNIDENTIFIABLE NOISE ...
        #  probably treated with reverb to create a sense of space" (RESEARCH_atmosphere.md 6.2).
        # Everything here is circular by construction so the loop has no seam: circular FFT band-passes over pink
        # noise, plus sustained partials snapped to whole cycles, plus LFOs with whole-cycle periods. No placed events
        # - a struck object inside a 20 s loop is a metronome, and 6.2's rule is "never form a rhythm".
        seconds = float(p.get("seconds", 20.0))
        arena = p.get("room", "arena") == "arena"
        count = s.n(seconds)
        src = s.pink(count)
        bed = s.lowpass(src, 620.0 if arena else 470.0)
        room = s.bandpass(src, 88.0, 215.0 if arena else 180.0) * (0.55 if arena else 0.40)
        air = s.bandpass(s.pink(count), 2800.0, 7600.0) * (0.055 if arena else 0.035)
        drift = 1.0 + 0.24 * (s.loop_lfo(1, count) - 0.5) + 0.14 * (s.loop_lfo(2, count, 1.1) - 0.5) + 0.09 * (s.loop_lfo(5, count, 2.3) - 0.5)
        out = (bed + room + air) * drift
        # The room's own note. In the arena this is the silent bell arch (spec 16.3: visual north holds it): a 55 Hz
        # fundamental and its fifth, so low and so quiet that it reads as the building rather than as a tone.
        out = out + s.loop_sine(55.0, count) * s.loop_lfo(1, count, 0.7) * (0.13 if arena else 0.07)
        out = out + s.loop_sine(82.5, count) * s.loop_lfo(2, count, 2.0) * (0.06 if arena else 0.03)
        if arena:
            out = out + s.loop_sine(164.0, count) * s.loop_lfo(3, count, 4.1) * 0.025
        return out

    if r == "amb_bell_distant":
        # 6.2 rule 3: "a distant bell" - incomplete partials, low-passed by the distance, never a clean note.
        count = s.n(2.7)
        out = fit(bell(s, s.jitter(165.0, 0.02), damp=1.35, incomplete=True, count=count), count)
        return s.lowpass(out, 1150.0) * s.env_swell(count, 0.02, 0.5, 1.6)

    if r == "amb_stone_settle":
        count = s.n(1.15)
        click = np.zeros(count)
        click[: s.n(0.004)] = s.noise(s.n(0.004))
        body = s.resonators(click, [118.0, 297.0, 706.0], [0.30, 0.20, 0.12], [1.0, 0.55, 0.28])
        grit = s.bandpass(s.noise(count), 400.0, 2600.0) * s.env_ad(count, 0.002, 0.055) * 0.35
        return s.lowpass(body + grit, 3200.0)

    if r == "amb_chain_shift":
        count = s.n(0.92)
        out = fit(chain_grains(s, 0.5, 18.0), count) * s.env_swell(count, 0.10, 0.18, 0.40)
        return s.lowpass(out, 2600.0) + fit(thump(s, 88.0, 52.0, 0.05, count), count) * 0.18

    if r == "mus_phase_one":
        return music_phase_one(s)
    if r == "mus_phase_two":
        return music_phase_two(s)
    return None


# ---- the theme -------------------------------------------------------------------------------------------------
#
# RESEARCH_atmosphere.md 6.3: the DS3 palette is "bells, choruses, brass, and strings"; the cheap structural win for a
# multi-boss slice is "ONE SHARED THREE-NOTE MOTIF, stated plainly ... and distorted differently per boss"; and phase
# two is "MASS -> COLLAPSE -> A SINGLE EXPOSED INSTRUMENT. Not 'add more layers'."
#
# The motif is the First Toll: D3 - F3 - A2. Rising minor third, then a fall of a sixth. It is stated on a bell,
# because the boss is a hound wearing a bell, and in phase two the same three notes are rung on the CRACKED collar
# (the third flattened by about a quartertone and the final note pulled down to Ab2) so the lineage is audible and
# wrong. Both loops are written in D minor at whole-cycle frequencies (Synth.loop_freq) and closed with wrap_tail, so
# the bells struck in the last bar are already ringing underneath the first.

MOTIF_ONE = (146.832, 174.614, 110.000)     # D3, F3, A2
MOTIF_TWO = (146.832, 169.6, 103.826)       # D3, F3 flattened, Ab2 - the same shape, cracked


def music_phase_one(s: Synth) -> np.ndarray:
    seconds, bars = 28.0, 8                  # 8 bars of 3.5 s = 68.6 BPM in 4/4: a walking pulse, not a battle tempo
    count = s.n(seconds)
    bar = seconds / bars
    beat = bar / 4.0
    work = np.zeros(count + s.n(6.0))        # headroom for tails; wrap_tail folds them back over the seam

    # 1. the drone: a low D that never stops, breathing on three whole-cycle LFOs
    drone = np.zeros(count)
    for ratio, amp, cyc in ((1.0, 1.0, 1), (1.5, 0.30, 2), (2.0, 0.45, 1), (3.0, 0.20, 3), (4.0, 0.10, 2)):
        drone += amp * s.loop_sine(73.416 * ratio, count, s.rng.random() * 6.283) * (0.62 + 0.38 * s.loop_lfo(cyc, count, s.rng.random() * 6.283))
    work[:count] += s.lowpass(drone, 900.0) * 0.85

    # 2. strings and brass: a D minor chord as a saw-ish mass, one swell across the loop peaking in bar 6
    mass = np.zeros(count)
    for note in (146.832, 174.614, 220.0):
        for h in range(1, 9):
            mass += (1.0 / h) * s.loop_sine(note * h, count, s.rng.random() * 6.283)
        mass += 0.6 * s.loop_sine(note * 1.004, count, s.rng.random() * 6.283)     # the detune that makes it a section
    mass = s.bandpass(mass, 150.0, 2400.0)
    swell = 0.35 + 0.65 * np.power(s.loop_lfo(1, count, -2.0 * np.pi * 5.5 / bars), 1.6)
    work[:count] += mass * swell * 0.45

    # 3. choir: two voices, formant-shaped, entering under the swell
    choir = s.bandpass(s.loop_sine(293.66, count) + 0.8 * s.loop_sine(440.0, count) + 0.5 * s.loop_sine(349.23, count), 300.0, 1500.0)
    work[:count] += choir * (0.25 + 0.75 * np.power(s.loop_lfo(1, count, -2.0 * np.pi * 4.5 / bars), 2.2)) * 0.18

    # 4. the toll: one low strike on the downbeat of every bar, bars 1 and 5 heavier
    for b in range(bars):
        amp = 0.70 if b % 4 == 0 else 0.38
        place(work, thump(s, 165.0, 47.0, 0.20, s.n(0.55)) * amp, s.n(b * bar))
        if b % 4 == 0:
            place(work, fit(bell(s, 73.416, damp=1.5, incomplete=True, count=s.n(3.0)), s.n(3.0)) * 0.30, s.n(b * bar))

    # 5. the motif, stated twice: plainly in bar 1, answered a fifth lower in bar 5
    for statement, (start_bar, transpose, amp) in enumerate(((0, 1.0, 0.70), (4, 2.0 / 3.0, 0.50))):
        for i, f in enumerate(MOTIF_ONE):
            ring = bell(s, f * transpose, damp=0.85 if statement == 0 else 1.05, count=s.n(2.6))
            place(work, fit(ring, s.n(2.6)) * amp * (1.0 if i < 2 else 0.9), s.n(start_bar * bar + i * beat))

    return wrap_tail(work, count)


def music_phase_two(s: Synth) -> np.ndarray:
    seconds, bars = 22.0, 8                  # 8 bars of 2.75 s = 87.3 BPM: the same pulse, 27% faster
    count = s.n(seconds)
    bar = seconds / bars
    beat = bar / 4.0
    work = np.zeros(count + s.n(6.0))

    # The shape of the loop, written out rather than swelled: bars 1-5 mass, bar 6 collapse, bars 7-8 one bell alone.
    collapse_at = s.n(5.0 * bar)
    tail_at = s.n(6.0 * bar)
    gate = np.ones(count)
    fade = s.n(0.45)
    gate[collapse_at:collapse_at + fade] = np.linspace(1.0, 0.06, fade)
    gate[collapse_at + fade:] = 0.06
    gate[tail_at:] = 0.0

    # 1. an unstable drone: D against Ab, a tritone apart, beating
    drone = np.zeros(count)
    for f, amp, cyc in ((73.416, 1.0, 1), (103.826, 0.55, 2), (146.832, 0.40, 1), (110.0, 0.30, 3)):
        drone += amp * s.loop_sine(f, count, s.rng.random() * 6.283) * (0.55 + 0.45 * s.loop_lfo(cyc, count, s.rng.random() * 6.283))
    work[:count] += s.lowpass(drone, 1100.0) * 0.78 * np.maximum(gate, 0.18)

    # 2. the mass: more partials, driven, and it is the thing that collapses
    mass = np.zeros(count)
    for note in (146.832, 169.6, 220.0, 293.66):
        for h in range(1, 11):
            mass += (1.0 / h) * s.loop_sine(note * h, count, s.rng.random() * 6.283)
        mass += 0.7 * s.loop_sine(note * 1.006, count, s.rng.random() * 6.283)
    mass = s.sat(s.bandpass(mass, 160.0, 3000.0) * 0.5, 1.5)
    work[:count] += mass * gate * 0.62

    # 3. the pulse, doubled through bars 4-5 as the mass peaks, gone after the collapse
    for b in range(6):
        place(work, thump(s, 175.0, 45.0, 0.16, s.n(0.45)) * (0.78 if b % 4 == 0 else 0.42), s.n(b * bar))
        if b in (3, 4):
            place(work, thump(s, 175.0, 45.0, 0.13, s.n(0.35)) * 0.40, s.n(b * bar + 2 * beat))

    # 4. the motif on the cracked collar: bar 1 inside the mass, then ALONE in bars 7-8, which is the whole point
    for start_bar, amp, damp, alone in ((0, 0.62, 0.75, False), (6, 0.60, 1.35, True)):
        for i, f in enumerate(MOTIF_TWO):
            ring = bell(s, f, damp=damp, cracked=True, count=s.n(3.2 if alone else 2.2))
            place(work, fit(ring, s.n(3.2 if alone else 2.2)) * amp, s.n(start_bar * bar + i * beat * (1.35 if alone else 1.0)))

    # 5. the room under the exposed bell: nothing but air, so the silence is audible
    work[:count] += s.bandpass(s.pink(count), 110.0, 700.0) * 0.045 * (1.0 - gate * 0.8)
    return wrap_tail(work, count)


def render(cue: Cue, s: Synth) -> np.ndarray:
    p = cue.params
    r = cue.recipe
    out = render_morrowfang(cue, s)
    if out is not None:
        return out
    out = render_atmosphere(cue, s)
    if out is not None:
        return out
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


def manifest_row(cue: Cue, files: list[str]) -> dict:
    return {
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
    skipped = 0
    for cue in cues:
        # --only skips RENDERING, never the manifest row. It used to `continue` here, which wrote a manifest holding
        # only the cues that matched - and since AudioLibraryGenerator (and Tools/audio/sync_unity_audio.py) build the
        # cue library FROM the manifest, one `--only impact.` while iterating on a single sound silently deleted the
        # other 88 cues from the game. Found the hard way in Wave H.
        render_this = not args.only or cue.id.startswith(args.only)
        files = [file_name(cue.id, v) for v in range(1, cue.variants + 1)]
        if not render_this:
            missing = [f for f in files if not (out_dir / f).exists()]
            if missing:
                print(f"ERROR --only skipped {cue.id} but its files do not exist yet: {', '.join(missing)}", file=sys.stderr)
                return 2
            skipped += 1
            manifest_cues.append(manifest_row(cue, files))
            continue
        for v in range(1, cue.variants + 1):
            seed = (args.seed ^ fnv1a(cue.id) ^ ((v * 0x9E3779B9) & 0xFFFFFFFF)) & 0xFFFFFFFF
            s = Synth(args.sample_rate, np.random.default_rng(seed))
            rendered = render(cue, s)
            samples = s.finish_loop(rendered, cue.peak_dbfs) if cue.loop else s.finish(rendered, cue.peak_dbfs)
            name = file_name(cue.id, v)
            total_samples += write_wav(out_dir / name, samples, args.sample_rate)
            written += 1
        manifest_cues.append(manifest_row(cue, files))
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
    print(f"WROTE {written} wav file(s) for {len(manifest_cues)} cue(s) ({skipped} kept), {seconds:.1f} s of audio, seed {args.seed}, {args.sample_rate} Hz -> {out_dir}")
    print(f"MANIFEST {out_dir / 'manifest.json'}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
