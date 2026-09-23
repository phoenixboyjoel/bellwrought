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

## Controls

> **The build at the path above is a Wave E build and carries the scheme below.** Rebuilt 2026-09-20 on commit `d545c13`+: regeneration 121 items / 0 errors, EditMode 597/597, PlayMode 182/183 with one documented skip, player smoke clean.

Wave E rebuilt the scheme around the camera (D-024). **The camera is the mouse and the right stick, with nothing held
down, and there is no free aim at all.** Where you face is decided by where you are walking, or by your lock target —
never by the cursor. That is the Dark Souls 3 rule, and it is the reason the old controls could not stay: the right
stick was aim, the left trigger was the camera modifier, and Z / X turned the view.

### Keyboard and mouse

| input | action |
|---|---|
| W A S D, arrow keys | move, relative to the camera |
| **mouse** | **look — yaw and pitch.** No button held. The cursor is hidden and captured while you play, and handed back the moment a menu opens or the window loses focus |
| left mouse | light attack (chains to 3) |
| right mouse | heavy — **hold** to charge |
| Left Shift | guard (hold); a well-timed press is a perfect guard |
| Space | dodge (i-frames) |
| Q | hard lock on / off |
| **mouse wheel** | **hard locked:** switch target. **Otherwise: nothing** — the wheel stopped being a zoom |
| G | Weapon Art (needs a full Toll meter) |
| F | weapon utility |
| R | phial (heal, 3 charges) |
| E | interact with the hub station you are looking at |
| V | switch weapon |
| – / = | zoom out / in. Hub only: a fight holds its distance |
| middle mouse | re-centre the camera behind you |
| Esc | pause menu (and you get the cursor back) |
| Tab | **nothing, on purpose.** Your records ARE readable - they live on the **Echo Ledger** station in the cloister (walk up, press E, page through the six wardens). What Tab would open is a second, global copy of that surface, and lane E6 ruled against building one on top of a station that is itself a declared stub. The binding stays so it does not have to be re-derived. R-052 carries it |
| **Z / X** | **nothing.** They orbited the camera in Wave D and no longer do |

### Gamepad

| input | action |
|---|---|
| Left Stick | move, relative to the camera |
| **Right Stick** | **camera — yaw and pitch**, with no trigger held |
| Right Stick press | hard lock on / off |
| **Right Stick flick** | while hard locked, switch target (a fast push from centre; the camera follows the new target) |
| RB / RT | light / heavy (hold RT to charge) |
| LB | guard |
| **LT** | **nothing yet.** It was the camera modifier and is now free, because that is the parry / offhand button |
| B | dodge |
| Y | Weapon Art |
| X | weapon utility |
| D-pad Down / Up | phial / switch weapon |
| **D-pad Left / Right** | **nothing.** They orbited the camera in Wave D |
| A | interact |
| Left Stick press | re-centre the camera |
| View / Select | **nothing, on purpose** - the same ruling as Tab: read your records at the Echo Ledger in the cloister (R-052) |
| Menu / Start | pause menu |

Sensitivity and inversion come from **Settings > Camera** — `mouseSensitivity` for the mouse,
`controllerSensitivityX/Y` for the stick, and one `invertX` / `invertY` pair for both. Two settings rows are now dead
and will be removed: "aim stick threshold" and "mouse aim deadband" both configured a free aim that no longer exists.

**Not verified by a person, and this time say it precisely.** Nobody has held a mouse or a pad against this scheme. A
batchmode test can press a simulated mouse and read what the camera was handed — that is what the suite does, and it
proves routing — but it cannot tell you whether the sensitivity is right, whether the pitch clamp is comfortable, or
whether a flick reads as a flick under your thumb. Those are Joel-at-the-keyboard questions and the wave is not
finished until he has answered them.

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

## What Wave J changed: your four notes, and what was actually behind each

Joel played the Wave H build and reported four things. All four had a cause, and three of them were the same
cause the whole project keeps producing: **authored content wired to a validator and to nothing that draws or
plays it.**

### "I want to really ROLL"

- **Every roll had a 1.68 m leg stretch in it.** The clip planted the feet on tick 6 while the authored root was
  already 1.678 m down the track, and the exporter zeroes the planar root curve - so what shipped was the
  character's legs stretching 1.68 m across twelve ticks of every single roll.
- **It never inverted.** The deepest pose in the clip was a 38 degree lean with the hips 16 cm down. You were not
  rolling; you were crouching and sliding.
- It is now **one full 360 degree revolution** locked to the motor's own travel curve. The corroboration: 2.58 m of
  travel in one revolution implies a 0.411 m rolling radius, which is a real human tuck. The numbers always
  described a roll - the clip was not doing one.
- **The period is DS3's own 42 ticks** (was 37) and the i-frame count fell out rather than being picked: holding
  the same 16-tick vulnerable tail against the longer period gives **26 i-frames, DS3's own count.** Period, count
  and tail now all match the source. The extra time is paid entirely inside the invulnerable window.
- **Measured against Morrowfang: a roll thrown on the boss's commitment now passes through an attack 31% of the
  time, against 11% before Wave H.** One in three, where it used to be one in nine.

### "When Morrowfang does his scream attack there is no way to tell"

It is the Collar Toll, and you were right in a way that was worse than it sounded.

- **The attack that hits you had never been drawn. At all.** The damage comes from a hazard - a ring crossing the
  floor at 9 m/s out to 8.5 m - and nothing in the project has ever drawn a hazard. The spec authors it as "a
  bright physical pressure ring expands across the floor". You were being hit by an object that was not on screen.
- **The floor tell was drawn under the hound and faded out before the hit.** Authored 0.03 m wide at a radius of
  0.8-1.6 m, beneath a body of radius 1.10 m, with its alpha reaching zero at 0.60 s against an authored tell of
  0.62 s - it finished disappearing 20 ms before the collar landed.
- **"I get hit several times" is literal.** Ring one tells for 620 ms; the second ring tells for **60 ms**, and in
  phase two it is three hits for 48 damage against your 100. The attack is authored at 180 degrees, so there is
  nothing to sidestep.
- Now: the ring is drawn at its live radius for every tick it is a live volume. At 3.5 / 5.0 / 6.5 / 8.5 m it is
  visible for **239 / 406 / 572 / 794 ms** before it reaches you. Every one of those was 0 ms.
- The design rule, so this never becomes a danger-zone: the **tell contracts and brightens**, the **hazard
  expands**. Different verbs, so the warning and the wall never speak the same language. The visible band is wider
  than the collision band, so the error only ever runs your way. No particles were added.

### "The feet dont swap when walking"

- **Twenty clips that declare themselves looping were imported as non-looping.** The FBX import settings had an
  empty clip list, so Unity used defaults with looping off - the word `loopTime` appeared **zero times** in that
  file. A non-looping Mecanim clip plays once and clamps on its last frame.
- So you took **one stride** - 0.8 s of walking - and then slid around on a frozen pose. Not a subtle skate: the
  animation stopping. The same was true of the run, the eight directional walks, the per-weapon idles, the guard
  holds, the charged holds and the art stance.
- Morrowfang has had an importer that sets these flags all along. The player never did. The art pipeline has been
  declaring `"loop": true` on those twenty clips since it was written, and nothing on the player side read it.

### "The drinking is a little slow"

Measured across all 30 player attacks, the kit pays out at a mean of 31% of its commitment and a maximum of 49%.
**The phial paid at 68% - the latest payoff in the game by 1.37x the maximum.** The heal now lands at 0.40 s
instead of 0.78. The commitment is deliberately unchanged at 69 ticks, because shortening it would move the phial
into a safer punish band - that is a balance change, not a feel one.

### One cost, knowingly shipped, and it is your call

Fixing the walk required putting every clip in the locomotion blend tree on a common cycle, because **Mecanim
time-synchronises blend-tree children** - measured, not assumed: with the fix off, a light stick input stretched
the walk cycle to **1.147 s against its authored 0.800**, a 1.43x foot slide.

A tree that time-syncs cannot hold a 2.000 s idle and a 0.800 s walk and have both play at their authored rate. So:

- **shipped:** the walk is correct at every stick position, and the idle breathes **2.5x fast** at a standstill;
- **the alternative:** the idle breathes correctly and the walk slides 1.43x on every acceleration ramp, every
  gentle strafe, and the whole time you are drinking.

The walk was picked because that is what was reported. The proper fix is art - a short idle authored for the tree,
or moving the idle out of the tree into its own state - and it is a real job, not a constant.


## What Wave H changed: the roll starts working on the tick you press it

Joel asked for "that authentic DS3 experience of fwacking your sword into a boss and rolling and going back and
forth with it", plus "that real dark dreary weight". Eight lanes ran first - four researching Dark Souls 3 from
primary sources (FromSoftware's own shipped parameter definitions, decompiled boss AI, a GPU frame capture of the
retail game, the community's 60 fps frame data), four auditing what we actually ship.

**The single most important thing they found:** DS3's roll is invulnerable from **tick zero** - the instant you press
it, before the body has visibly moved. Ours opened on tick 6. For the first 100 ms of every roll you were committed
and unprotected, having just pressed the defensive button. Wave G set that window from where the animation looked
right; that was the wrong authority.

- **I-frames now begin on tick 0** and run 21 ticks, with a 16-tick tail where you are committed and exposed. That
  tail is deliberate and it is DS3's: 267 ms is inside human reaction time, so you cannot react your way out of a
  roll you threw away. It is what punishes panic-rolling.
- **Measured against the boss: successful i-frame dodges went from 14 to 39** on a scripted player rolling at the
  boss's commitment, against 20 for one rolling constantly. Before this wave those columns read 14 and 12 - noise,
  which is how we learned the window was decorative. They now clearly separate. Timing the roll buys something.
- **A roll press is never thrown away again.** The buffer only ever held Light and Heavy presses; a Dodge, Guard or
  Art press expired and vanished - across **62% of a maul heavy**, with no cue that the game had eaten your input.
  Press roll anywhere inside a swing and it now comes out on the first legal tick.
- **Attacks have a cancel ladder instead of one gate.** Offence first, then roll, then guard, then move, scaled by
  weapon weight. A maul heavy commits you 17 ticks longer before a roll is legal than the blade does.
- **Stamina: the delay is the economy.** The regen delay went 15 ticks to 38 - one tick past the roll's own 37-tick
  period, so a chained roll refunds exactly nothing. The roll now costs 10 (10% of the bar, ten rolls from full, both
  DS3's own figures). Wave G cut this delay to fix a real bug and cut it the wrong way.

**The boss reacts to being hit.** A 20-damage jab and a 96-break maul heavy used to differ by a 25% blend weight on a
head nod, and Morrowfang's body never moved for any player hit at all. The reaction tier is now read from the break
damage your hit actually applied - so **where you hit moves the tier**: a charged blade strike is a jolt on the body
and a stagger on the collar. The full-body 42-tick hurt animation, authored long ago and reachable only by the boss
running into a wall, now plays on a heavy blow. Knockback, discarded in code, is restored. The heavy impact effect
could never fire from a player attack (9 of 30 attacks); it now fires on 22.

**Morrowfang has a voice.** All eleven of its authored telegraph sounds existed only as ids wired to a validator -
every tell fell back to a generic beep, and death made no sound at all. It now has eleven distinct tells, hurt
vocalisations, a break bellow, a phase-two roar and a death cry, plus an ambient bed and a two-phase theme.

**The arena is graded and fogged for the first time.** It was the only playable room with no post-processing volume
of its own, and fog was switched off in every scene since the beginning (a generator was writing `fog = false` on
every regenerate). The frame measured mid, flat and orange: 95% of pixels below byte 94 and **nothing at all above
192**. There is now a real highlight, atmospheric depth, deeper cast shadows, anti-aliasing, and a death card - the
genre's signature moment, which had exactly one subscriber in the whole project and it was the audio binder.

**The fight reaches you.** A chained roll sustains 4.161 m/s; Morrowfang moves at 4.200. Nobody had put those two
numbers beside each other. The boss was also completely stationary through every wind-up, handing a retreating
player 1.7-5.5 m for free before any attack's geometry began - measured as the share of each attack's own range from
which it could still reach a rolling player: **21.2%, with both gap-closers at zero.** It is now 60.7%.

**One honest caveat, and it is the same one as last time.** The measurement that would settle whether the fight
rewards reading over leaving does not exist yet. The fixture we have measures damage taken by a player who never
attacks, and in that setup the policy that maximises distance wins by construction - a pure kiter takes less damage
in DS3 too; what stops it there is that running away does not kill the boss. So the acceptance criterion root wrote
for this is recorded as **mis-specified and open, not met**, with its failing numbers published rather than deleted.
What is proven is narrower and is the thing you actually complained about: the roll dodges now.


## What Wave G changed: the dance, the roll, and a camera that stays pointed at the fight

Joel after the Wave F build: *"the rolls suck, they dont dodge anything, and there is no clear indication for when
my roll i frames start and stop... I dont feel a push and pull with Morrowfang, i hit him a bit, and then suddenly
im dying."* Two audits measured every one of those, and each had a mechanical cause.

- **The camera was spinning on its own.** Holding any direction that was not straight forward fed the camera's
  auto-recentre from its own output: a held strafe rotated the view **150 degrees a second, forever**. Under soft
  lock it parked **83.6 degrees off the boss - outside your field of view**, so the thing killing you was off
  screen. Drift over three seconds is now **0.000 degrees**. Every link in that loop was individually correct,
  which is why it survived three waves of review.
- **Locked on, you and the boss were stacked on the same pixel column.** Both projected to exactly screen centre
  at every range, by construction, with your head where its chest was. There is a real shoulder offset now: you sit
  right of centre, the boss left, separating by 4 to 11 percent of screen width as the range opens.
- **Your i-frames did not line up with your own animation.** The roll drops your body on tick 6 and stands up on
  tick 26; the invulnerability ran ticks 10 to 23. It **opened after you were already down and closed before you
  came up** - your eyes and the game disagreed at both ends. It is now ticks 6 to 24, matched to the pose. That is
  the whole of the "clear indication" fix: no glow, no outline, nothing added. The animation was always telling
  the truth and the window was wrong.
- **The window is wider: 13 to 18 ticks**, which is 48% of the roll - the same fraction a Dark Souls 3 mid-roll
  spends invulnerable. Our roll is still only 0.617 s against DS3's ~0.9 s, so the shape now matches and the
  duration does not; closing that is an animation job.
- **`foreclaw_rake` is dodgeable for the first time.** Its active window is 15 ticks and your i-frames were 13, so
  a *perfect* roll still ate two ticks of it - and at melee range that attack is 48% of everything the hound
  throws. Negative-margin attack steps: **9 of 20 down to 5**, and the five that remain are long sweeps you are
  meant to roll clear of rather than through.
- **The fight has a rhythm now.** Openings used to be 21 near-identical gaps; the middle half of them spanned one
  tenth of a second. The spread is **7.2x wider**, the longest opening went 2.3 s to 3.8 s, and the median barely
  moved - this is variance, not a slower fight. Each attack's authored punish class now decides how much room it
  owes you, so a light check gives you one hit and a committed swing gives you a real window.
- **The hound stops crowding you.** 76% of its attacks used to be thrown from inside 2 m, because every lunge
  walked it forward and nothing ever walked it back. It now circles out after three committed attacks. Attacks
  from inside 2 m: **76% to 19.7%**, and the two commonest attack pairings went from 57% of the fight to 26%.
- **Stamina survives playing properly.** Two rolls and two hits per boss cycle used to put you 53 stamina
  underwater every cycle - empty in about 14 seconds. It is now solvent indefinitely.

**One measurement that did not go my way, stated plainly.** Against a scripted player, the new roll takes slightly
*more* damage than the old one (273.8 to 295.7 per minute on the tell). The reason is legible: cheaper stamina
makes the script roll more, a script cannot time a roll, and a mistimed roll still has a vulnerable tail.
Successful i-frame dodges doubled (7 to 14), which is the window doing its job - but a fixed script cannot exploit
it. For a player who can time a roll this should be strictly better; for one who cannot, it buys more bad rolls.
That is arguably the right shape for a soulslike, and it is unproven until a human rolls on the tell.


## What Wave F changed about how it feels

Joel's verdict on the Wave E build was that the art was good and the feel was not: "missing the heft, the weight,
the rolls, the dodging". Almost nothing below is new architecture. It is authored work that was never connected and
knobs that were never turned.

- **Morrowfang has a body.** Until this wave the boss was **47 primitive boxes with no Animator at all** - its rigged
  model was in the project and referenced by nothing, and its 45 authored clips were not in the build. It now moves on
  its real rig: 61 bones, all 45 clips, an intro, a phase transition, a death, and a Break it visibly buckles into.
  Ordinary hits give a head-and-collar recoil on a masked layer - the body carries on, because a souls boss should not
  stagger from every tap - while a real Impact or a Break moves the whole animal.
- **Rolling no longer outruns running.** It used to: 6.93 m/s chained against a 4.65 m/s walk, invulnerable 45% of the
  time, with a "recovery" you could cancel instantly into another roll. It was a movement tech. The roll is now
  **0.91x** running speed with **14 ticks (0.233 s) where you are vulnerable and cannot act**. More of the travel now
  happens inside the i-frames (61% -> 72%), so it is better at dodging and much worse as a taxi.
- **Being hit pushes you, in proportion to what hit you.** Every Morrowfang attack used to knock you back the same
  0.55 m whether it was a jaw snap or a fourteen-metre shoulder charge. Now: bite 0.30 m, rake 0.45, pounce 0.65,
  **shoulder charge 0.80**. Heavy high-damage attacks can put you on the floor - the knockdown animation is 96 ticks
  and was authored long ago but was unreachable until now. It cannot chain-lock you.
- **You flinch in the direction you were hit.** There were always four directional hurt clips; three of them could
  never play, so being hit from behind made the character flinch forward.
- **The swings accelerate.** Every attack clip used to run at constant speed through the strike - a flat rail from
  wind-up to contact. They now gather, accelerate into the contact tick and decay out of it, and the dead held frame
  at contact is gone. Constant-velocity fraction across all swings: **53% -> 15%**, with no mechanical timing changed.
- **The three weapons are swung by different bodies.** A maul and a blade used to share the same keyframes, 6 cm
  apart. The blade is now struck from the shoulder, the maul from the hips, the glaive from the chest with the body
  turning under the pole. Pelvis rotation through an overhead: Vigil 11.6 degrees, **Maul 45.2**.
- **The turn-in-place clips play for the first time.** Honest note: the pivot is worth almost nothing at a full run
  and about a quarter less drift from a standing reversal. It was measured and it is not oversold.

**Expect it to be harder again.** The knockdown and the push are a real tempo change, and the roll buys 24-54% less
protection than it did. Measured across four scripted play styles, rolling still beats not rolling under every one -
so it is not unwinnable - but nothing here was softened to compensate, deliberately.


## What Wave E changed about the fight itself

The camera rework was not only a camera rework, and two of these will be obvious within a minute of play.

- **Morrowfang no longer stops attacking when it is off screen.** It used to refuse to attack unless it was inside the
  camera frame. Under a fixed camera that was a fairness rule; under a camera you control it was an exploit - turn away
  and the boss switches off. It is now gated on range and a real line of sight instead, measured to attack at the same
  rate at all 24 camera yaws. The honest cost: **point the camera at the sky and ignore the audio and you will be hit by
  something you never saw**, which could not happen before. The compensations are the lock-on and the off-screen marker,
  both of which are new below.
- **It is roughly 76% more damaging** - 317 to 560 damage per minute against a passive target, 53 to 96 deaths on the
  same seeds. **No authored number changed.** It is entirely the removal of a phase-two freeze at exactly 3.50 m and of a
  boss that used to stand still while repositioning. The fight was always meant to be this dangerous and simply was not.
  It is recorded as open rather than pre-softened, because tuning it against anything other than a human playing is how
  R-031 and R-032 happened.
- **An off-screen marker** shows where the boss is when it leaves the frame: a compass on your own facing, so up is
  ahead and bottom-centre is directly behind you. Its silhouette changes when the boss has committed to an attack you
  cannot see. Turn it off in Settings > Accessibility if you would rather not have it.
- **Lock-on is real now.** It drives the camera, puts a reticle on the target rather than a bracket in the middle of the
  screen, and breaks at 16 m or when a wall comes between you. Target switching also **works for the first time** - a
  tick overflow meant the cooldown never opened, so no wheel notch or stick flick has ever switched a target.
- **You strafe properly when locked.** Eight directional walk clips that had been authored, imported and referenced by
  nothing are finally wired to a blend tree; before this, a locked strafe played a forward run sideways.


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
