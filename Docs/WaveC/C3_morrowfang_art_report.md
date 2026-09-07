# C3 — Morrowfang, Hound of the First Toll: model, rig, clips, export

Agent C3 (Golden Boss artist). Blender 5.2.0 LTS headless only. No git, no Unity (WAVE_B_RULES §2).
Written incrementally; the final return format is at the bottom.

Source: `Q:\PFS-Media\source\bosses\bellwrought_morrowfang\bellwrought_morrowfang.blend`
Generators: `Tools/blender/bosses/morrowfang/**`
Exports: `Assets/Bellwrought/Art/Generated/Bosses/morrowfang/`
Previews: `Q:\PFS-Media\artifacts\BELLW\art-previews\morrowfang\`

---

## 1. What Morrowfang is, as built

An enormous ceremonial hound of blackened hide, exposed iron braces and a cracked brass bell-collar
(spec §16.2), at warhorse scale: **1.62 m at the withers**, 1.78 m over the bell-metal back armour,
1.43 m at the croup (long forequarters, low rear body), **3.92 m** nose to tail tip. The player, The
Unfinished, is 1.85 m tall — the hound's back is at the player's chest and its jaw closes at the
player's shoulders.

Palette (spec §11.6 "old brass and sickly amber"), measured as **rendered linear luminance from the
gameplay camera** over a 0.12-luminance floor, not as authored albedo:

| surface | rendered Y | role (D-016) |
|---|---|---|
| dark iron (braces, pasterns, chain links) | 0.039 | dark mass |
| chain | 0.066 | dark mass |
| blackened hide | 0.101 | dark mass (D-016 band 0.01–0.09; +0.011 over) |
| *(reference: preview floor)* | 0.289 | — |
| old brass (crest, crown, scapulae, collar) | 0.324 | the mid the dark masses read against |
| grave bone (fangs, claws, ear shard) | 0.737 | pale accent |
| **sickly amber inside the collar** | **0.828** | hostile cue core (D-016 requires ≥ 0.75) |

---

*(sections 2–8 and the mandatory return format follow below as the work lands)*
