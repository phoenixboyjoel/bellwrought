# Playing the Combat Laboratory (Fencepost 1)

What exists right now is the **Combat Laboratory**: The Unfinished, three weapons, and the Practice Effigy in the
Unrung Cloister's practice arena. There is no hub, no boss, no music and no retry flow yet — those are later fenceposts.

## Run it

```
C:\PFS\projects\bellwrought\Builds\Development\BELLWROUGHT.exe
```

It boots straight into the Combat Lab (there is no Title scene yet, so the Development build routes there on purpose).
Windowed 1920x1080. Close with Alt+F4 or Esc then quit.

## Controls (keyboard and mouse)

| input | action |
|---|---|
| W A S D | move |
| mouse | aim |
| left mouse | light attack (chains to 3) |
| right mouse | heavy — **hold** to charge |
| Left Shift | guard (hold); a well-timed press is a perfect guard |
| Space | dodge (i-frames) |
| Q | hard lock on / off |
| mouse wheel | switch target |
| E | Weapon Art (needs a full Toll meter) |
| F | weapon utility |
| R | phial (heal, 3 charges) |
| V | switch weapon |
| Tab | records |
| Esc | pause |

An Xbox pad is also bound. The pad and the live keyboard route have **not** been verified by a person yet — that is
what this build is for.

**Diagnostics** (Development build only): `F1` toggles the overlay, `F2` capture, `F8` the Frame Lab (tick step and
slow motion, which is the best way to look closely at a swing).

## What the effigy does

Outside a scripted scenario the effigy runs `TelegraphedSwing`: it telegraphs, swings, and can be guarded, perfect
guarded and dodged. Break it and it holds a broken pose for a punish window before recovering. Health and Break refill
after ten quiet seconds, never during or just after a punish window.

## Known rough edges, so they are not a surprise

These are measured and recorded, not guesses. See `Docs/CRITIC_CYCLES.md` cycle 2 and `Docs/RISK_REGISTER.md`.

- **Light attacks register damage after the blade is already touching** (13-35 ticks; R-028). Heavy and charged, whose
  arcs travel in from outside, are correct.
- **The Thorn Glaive never lands its blade** — its clips hold it near-vertical, so every hit is the shaft at 0.8x
  damage (R-029). Animation work, not tuning.
- **The Weapon Art is hard to reach in play.** Only about 34 Toll is earnable against a frozen dummy; the scripted
  captures seed the rest. Against the swinging effigy you may get there, but the economy is not tuned.
- The contact and Break effects are placeholder white shapes, the arena is a lit disc in a black void, and the target
  name can draw badly during the Break window.
- No audio is captured in the review videos, but the **game itself has sound** — 66 cues, 134 clips.

## If something looks wrong

The player log is written next to the executable's data folder, and `F1` shows live state. The most useful thing you
can send back is what you were doing and roughly when, since a capture can be replayed from a seed.
