# Playing BELLWROUGHT (Wave D build)

You now start in **The Unrung Cloister**, the hub. From there you can reach the Combat Laboratory, swap weapons at the
three reliquaries, hit the Practice Effigy, and go through Morrowfang's door into the Courtyard of the First Toll.

There is no music yet, and five of the six warden doors say **NOT YET FORGED** because those fights do not exist. That is
deliberate: the doors and the unlock progression are real so you can see the shape of the game, and I would rather they
say so than pretend.

**You now start on a title screen**, not in the cloister: choose *Enter The Unrung Cloister*. That is one keypress more
than last build and it is deliberate — a Title scene exists now, so "Quit to the title" leads somewhere instead of
stranding you. `Esc` opens a pause menu anywhere, with real Settings behind it.

## Run it

```
C:\PFS\projects\bellwrought\Builds\Development\BELLWROUGHT.exe
```

Windowed 1920x1080. Alt+F4 always works.

## Controls (keyboard and mouse)

Two keys moved in Wave D. **E used to be the Weapon Art and is now Interact only** — it was bound to both at once, so
pressing it in the hub away from a station fired the Art and spent a full Toll meter. The Art is now **G**.

| input | action |
|---|---|
| W A S D, arrow keys | move |
| mouse | aim |
| left mouse | light attack (chains to 3) |
| right mouse | heavy — **hold** to charge |
| Left Shift | guard (hold); a well-timed press is a perfect guard |
| Space | dodge (i-frames) |
| Q | hard lock on / off |
| mouse wheel | **hard locked:** switch target. **Otherwise:** zoom the camera |
| **G** | Weapon Art (needs a full Toll meter) |
| F | weapon utility |
| R | phial (heal, 3 charges) |
| **E** | interact with the hub station you are looking at |
| V | switch weapon |
| **Z / X** | orbit the camera left / right |
| **– / =** | zoom the camera out / in |
| **middle mouse** | re-centre the camera behind you |
| Esc | pause menu |
| Tab | **nothing.** The action is bound, but the records screen does not exist and nothing listens for it |

## Controls (gamepad)

| input | action |
|---|---|
| Left Stick | move |
| Right Stick | aim; flick to switch target while hard locked |
| RB / RT | light / heavy (hold RT to charge) |
| LB | guard |
| B | dodge |
| Right Stick press | hard lock on / off |
| Y | Weapon Art |
| X | weapon utility |
| D-pad Down / Up | phial / switch weapon |
| A | interact |
| **D-pad Left / Right** | orbit the camera |
| **LT held + Right Stick** | orbit and zoom together. **Aim is suspended while LT is held**, so the camera moves and your facing does not |
| **Left Stick press** | re-centre the camera |
| View / Select | **nothing** (same records screen that does not exist) |
| Menu / Start | pause menu |

**Not verified by a person.** No one has played either route with hands yet. The pad in particular has only been
exercised through simulated devices in tests — whether LT-plus-stick is a good camera, and whether the orbit rate and
the zoom step feel right, are open questions, not settled ones. The numbers are starting values.

The camera bounds are not the same everywhere on purpose: the hub gives you free orbit and zoom, a fight gives you a
small bounded yaw that eases back behind you and no zoom at all, because the boss decides whether to attack partly on
whether it can be seen.

**Diagnostics** (Development build only): `F1` toggles the overlay, `F2` capture, `F8` the Frame Lab (tick step and
slow motion, which is the best way to look closely at a swing).

## What the effigy does

Outside a scripted scenario the effigy runs `TelegraphedSwing`: it telegraphs, swings, and can be guarded, perfect
guarded and dodged. **That sentence was false until this wave** — this document claimed it for weeks while nothing in
the game could damage you at all (R-035). It is true now, and verified: `effigy.p1.swing` lands for 15. Break it and it holds a broken pose for a punish window before recovering. Health and Break refill
after ten quiet seconds, never during or just after a punish window.

## Morrowfang, Hound of the First Toll

The first warden. 1,180 HP, two phases, eleven attack branches. Phase two is not the same fight faster: the pounce starts
landing *beyond* you so the punish you learned stops working, the floor hazard gains a second axis, and the safe side of
its sweeping arc flips after a visible tell.

**It can kill you now, and that is new.** Until this wave no NPC attack in the game could produce a hit at all: hit
detection only ever swept the player's weapon, so Morrowfang telegraphed, committed and passed straight through you.
Guard, perfect guard, dodge i-frames, Break and death had never once run against a real incoming attack. They do now —
verified with seven Bell Jaw Snaps to a genuine death, not a synthetic one.

**Expect to lose quickly the first time.** Measured against a *passive* player who never blocks or moves — a ceiling, not
a forecast — Morrowfang deals 583-625 damage per minute and kills from full in about 10 seconds. Nothing about its damage,
guard pressure or Break numbers was tuned to that; it is simply what the authored numbers do now that they land.

Three things the telemetry says, which will shape how it feels:

- **Break is bought with your Break tools, not by punishing recoveries.** Answering Edge, Pommel Toll, Coffin Swing and
  Haft Check. Punish windows alone yield zero Breaks with either weapon, because no recovery in the fight is long enough.
- **The Break count is not tuned yet.** A Maul player measures 3-5-6 Breaks where the design wants 2-3, and the numbers sit
  awkwardly either side of the target, so it is recorded as open rather than fudged.
- **Its hit shapes are placeholders and are not its model.** Every attack's volume is synthesised to cover the range the
  attack already advertised — a bite, a rake, a ring and a rush are now five different shapes instead of one, but none of
  them follows a limb. When the animation clips are baked, one call changes and nothing else moves.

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
- **Hub stations now need to be looked at, not just stood near.** Selection used to be "nearest station inside its
  radius" with no facing test at all, which is how a session ended up running the Return Plinth while the player
  believed they were at a Warden Door. A station answers when it is within 60° of the way you are facing, and the
  station that would answer is named in the prompt. If nothing answers, turn toward it.

- **Two of Morrowfang's eleven branches cannot hit you if you stand perfectly still** where its chain arc is centred
  (R-039). The chain trails the hound, so it sweeps a ring *around* that point. Step onto the path and it hits — measured
  both ways. Which is correct is a design question I refused to settle by quietly widening the chain until the number
  looked right.
- **Its culmination does nothing between roughly 5.3 and 8.4 m** (R-041), and in phase two it can briefly freeze at exactly
  3.50 m until you move (R-040). Both are selection-logic defects, recorded rather than tuned away.
- **Captures will start failing for the wrong reason** (R-038). The contact-evidence gate demands a weapon-socket contact
  for every hit but only ever measures *your* weapon, so a boss hit now trips it. That is a fault in the instrument, not in
  the game, and it gets fixed by giving the rule its subject — never by relaxing it.

## If something looks wrong

The player log is written next to the executable's data folder, and `F1` shows live state. The most useful thing you
can send back is what you were doing and roughly when, since a capture can be replayed from a seed.
