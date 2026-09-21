# E6 — the off-screen boss indicator, the lock reticle, and the HUD reservation E1 left open

Lane E6, 2026-09-20. Closes **R-049**, answers the HUD-layout question pinned in
`CameraOrbitFramingTests.HardLock_HoldsThePlayerToo_AndOnlyTheBottomHudBandIsCrowded`, and rules on `Gameplay/Records`.

Lane E4 deleted `RequiresBossInSafeFrame` and measured that Morrowfang's attack rate is now identical at all 24 camera
yaws. Its own closing assessment is why this lane exists:

> "A player who points the camera at the sky and ignores the audio **will** be hit by something they never saw — which
> could not happen before. That is the DS3 bargain Joel chose, and the compensations DS3 has are lock-on (now real) and
> an off-screen indicator (**missing**)."

It is not missing any more.

---

## 1. What was actually there before

Read off the source, not assumed:

| claim | what the code said |
|---|---|
| "there is a hard-lock marker" | `HudPrefabGenerator` created `LockMarker`: an `Image` anchored at **(0.5, 0.5)** with a fixed **(0, 40) px** offset and a fixed **120×120** size. `HudView` did exactly one thing with it: `lockMarker.enabled = m.HardLocked`. **Nothing in the project ever moved it or resized it.** It was a bracket near the middle of the screen, not a marker on a target. |
| "the camera publishes what a marker needs" | It does. `CameraModeService.LockTargetChanged` (id, `Transform`, hard) and `LockedTargetPoint` are live and correct — and a grep of the whole project finds **zero subscribers** to either. |
| "an off-screen indicator exists" | `MASTER_PROMPT` §11 line 1277 assumes one. A grep of `Scripts/UI` finds no off-screen marker of any kind. Under the old gate the boss could never legitimately leave the frame, so it was never written. |
| "the bottom HUD cluster is in the corners" | E1's words, and they were true of the **17 m** lens. Here the Toll ring was anchored at **(0.5, 0)** and occupied **x 912..1008, rows 40..136 from the bottom** — dead centre. |

## 2. The reservation question, decided

E1 measured and deliberately did not decide: under a hard lock at long range the player's feet sit about **60 rows into
the 144-row bottom HUD reservation**, both actors fully inside the 16:9 band, and wrote "the player is horizontally
centred and the Toll/weapon cluster is in the corners, so they are probably not actually occluded — but it is a HUD
layout question now".

**It was an occlusion, and the numbers say so.** At the worst lock (14 m separation, `HardLockCombat` boom 4.30 m,
FOV 58, 16:9):

| | 1920×1080 reference pixels |
|---|---|
| Player's feet, from the bottom of the frame | **≈ 91** (151 px reservation − E1's 60.4 rows) |
| Player's on-screen half-width | **136** — 0.60 m body radius at 4.30 m through a 44.6° horizontal half-angle |
| So the player occupies | **x 824..1096** |
| Toll ring (old anchor) | **x 912..1008, y 40..136** — entirely inside the player |
| Weapon icon (old anchor) | x 838..890 — inside the player |
| Guard-break (old anchor) | x 1036..1076 — inside the player |

**Decision: the HUD moves, not the camera and not the reservation.** The whole bottom cluster (Toll ring, Toll value,
Art glyph, weapon icon, weapon label, guard-break) is now anchored **bottom-left**, ending at **x 396**, which is
**424 px clear** of the player's column. That is also the Dark Souls 3 / Elden Ring arrangement — every player readout
in the left column, the centre of the frame left to the fight — so it is a convergence, not a compromise.

Two things follow, and both are stated rather than hidden:

- `FramingLimits.BottomReservedFraction = 0.14` (in `Scripts/Camera/CameraProjection.cs`, E1's file) now describes a
  band only the **left corner** actually occupies. Nothing steers by it any more — E1 records that the vertical
  policy died with the composer — so nothing breaks either way. **Shared-contract change requested of E1:** either
  narrow it to the corner or document it as a corner reservation. E6 did not edit it.
- The **caption line** moved from row 216 to row **300** so the bearing marker's track can reach the lower-left and
  lower-right bearings without being drawn through a caption. The caption is still bottom-centre and still in the lower
  third.

## 3. The off-screen marker

**Form.** A brass **bell mouth** with an outward clapper tick — Morrowfang's own accent family (§11.6, "old brass and
sickly amber") drawn in the HUD's existing authored-polygon language, not an arrow sprite. `HudSpriteFactory` rasterises
four sprites from polygons defined in `HudPrefabGenerator`, exactly like every other HUD icon: the mark at rest, the mark
struck, and a dark backing **plate** for each (the same silhouette dilated 1.12× about the clapper, in the HUD's own
`Back` colour, because brass on lit stone does not read on its own).

**Every number in that paragraph came out of a render, not out of taste.** The first build was 56 px with the struck
clapper drawn as a *separate image over* the hollow mark. A 3× crop of the rendered frame showed the two silhouettes had
merged into one filled crescent — the hollow/struck distinction, which is the entire fairness channel, was invisible —
and the mark read as a smudge on a lit floor. So: 88 px, a thicker rim, real air between rim, clapper and tick, one
Image with two whole silhouettes swapped, and a plate behind. That is what "screenshots are the deliverable" is for.

**Channels — four, all geometric.** This is information, not decoration:

| channel | carries |
|---|---|
| **position on the track** | the bearing to the boss |
| **rotation** | points outward along that bearing, so the mark reads as a direction even in a corner |
| **scale (1.00 → 0.72 over 3 → 12 m)** | proximity. Size, not brightness — a marker that got brighter as danger closed would be the flash this project refuses, and a size ramp survives every colour-vision preset |
| **whole silhouette + amber tint** | **the boss has committed to an attack you cannot see.** The clapper swings into the bell's mouth. Opened by `TelegraphStarted` (published at tell start with the branch already frozen), closed by the boss's own `HitboxDeactivated`, by leaving Telegraph/Attack, by a Break, by death, or by a 300-tick timeout. Shape first, colour second — §11.6 forbids colour alone |

That fourth channel is the one R-049 is really about. "Something is over there" is worth little; "something over there is
swinging right now" is the compensation E4's deletion owes the player, and every input it uses was already on the bus.

**Nothing blinks, pulses, flashes, shakes or darkens.** Every change above is a state change held for as long as the
state lasts.

**One more thing a render showed, recorded as a residual rather than fixed.** The track is an ellipse of 864 x 390, so
the mark's *distance from screen centre* varies a lot with bearing: at 90 deg it sits hard against the side at x 1824,
at 120 deg it sits at x 1492, four hundred pixels inside the frame. Geometrically that is just where the ellipse is, and
the bearing is still exact — but it means the mark reads as "floating" at intermediate bearings rather than as hugging
an edge, and a player could mistake the radial distance for meaning something. It does not. The fix would be a circular
track, and a circle small enough to clear the top strip (radius 312) would put the side marks at x 648 and 1272 — on top
of the fight and inside the player's own column, which is worse. Left as it is, and stated.

**The bearing rule — and the correction that produced it.** The first build of `BossMarkerMath` placed the mark along
the boss's own **projected** direction, which is the obvious rule and is what most off-screen indicators do. A test
written to prove it carried a bearing proved the opposite. Measured at 9 m with a floor-level boss through the shipped
58° / 16:9 lens:

| azimuth | screen bearing under the projected rule |
|---|---|
| 45° right | 102.6° |
| 90° right | 99.0° |
| 135° right | 102.6° |

**Ninety degrees of real-world bearing compressed into a 3.6° band — about 37 px of travel on the track.** It told the
player which *side* and nothing else, which is "something is wrong", not "it is there". The screen edge is
one-dimensional and a bearing lives on a circle, so a projection has to throw one dimension away, and it throws away the
wrong one for this game. `TheProjectedRuleThisReplacedCompressedTheWholeSideIntoFourDegrees` keeps that measurement so
nobody simplifies it back.

**What shipped is a compass.** The mark is placed by the signed angle from where the player is looking to where the
target is, measured **around the player**: up is ahead, right is 90° to your right, **bottom-centre is directly behind
you**, and outside the horizontal cone the marker's clock position **is** the bearing — exactly, to 0.01°, asserted at
every 7.5° of the circle by `OutsideTheHorizontalConeTheMarkersClockPositionIsTheBearing`.

Two details that are not arbitrary:

- **Bearing is measured from the player, visibility from the camera.** They differ by the 4.30 m boom and the difference
  matters exactly where it should: a boss two metres off the player's shoulder is 90° away from the *player* and only
  25° from the *camera*. The player's body is the frame of reference a fight is fought in; the camera is what is or is
  not showing the boss.
- **Inside the horizontal cone the elevation takes over, weighted in continuously.** Inside the cone the only way the
  target can have left the frame is above or below it (the pitch band is −20…+58), and a compass cannot say elevation.
  Outside the cone the compass owns both axes.

*Stated limitations, both measured:* (1) outside the cone the elevation is dropped — a boss 90° to your right reads at
the right edge whether it is on the floor or above you; (2) the mark is not where the target will re-enter the frame —
a boss at 75° reads on the upper-right of the track and enters at the right edge, because a compass ignores the frame's
aspect ratio by design. The ambiguity the projected rule had — behind-and-above reading at the **top**, which points the
player the one way that will not find it — is **gone**: at 180° the compass says bottom-centre unconditionally.

One consequence worth knowing when reading the photographs: because the camera stands 4.30 m behind the player, the cone
it shows of the player's surroundings is much wider than its own 44.6° half-FOV. A boss 9 m out only leaves the frame
past about **65°** of player-relative bearing; at 45° it would have to be 168 m away. The marker does not appear while
the player can still see the boss, which is correct, and it is why the evidence ladder starts at 75°.

**The track.** An ellipse inset 96 px at the sides, 228 px at the top, 150 px at the bottom — not a rounded rectangle,
for a measured reason: a rectangular track runs its bottom edge straight through the bottom-left cluster and an
elliptical one passes above it. `HudPrefabGenerator.MarkerTrackIsClear` sweeps the whole circle in **720 half-degree
steps** against the cluster, the caption, the target strip, the player pools and the context prompt, and **fails the
generator** if the marker's 88×88 box touches any of them.

It has already earned its keep. When the marker grew from 56 px to 88 the generator refused to write the prefab —
*"the off-screen bearing marker's track runs through the caption line at bearing 118 degrees"* — and the fix was
derived rather than guessed: on an 864 × 390 ellipse the track crosses the caption's row band at |x − 960| between 536
and 773, so the caption narrowed from 1040 to **920** (any width over 984 reaches into those two windows). The one
accepted overlap is the **transient** riposte panel (rows 200..242 from the top) when the boss is above the frame
during a punish window — a Broken boss is not swinging, and lifting the track another 60 px to dodge a two-second panel
would cost the marker its read as a screen-edge mark.

**Accessibility.** It honours `SettingsData.accessibility.screenEdgeBossIndicator`, which already had a settings row
("Screen-edge boss marker" in `SettingsOptions.cs:316`), already round-tripped through `SettingsMapping`, and had **no
consumer anywhere**. This is that consumer; no parallel toggle was added. `reducedMotion` pins the proximity scale at
1.0 so the only size change on the HUD stops, and the bearing — the part that is safety information — survives.
`reducedFlash` needs nothing, because nothing flashes.

## 4. The lock reticle

`BossMarkerView` projects the four brackets onto the target's own chest point and sizes them off the lens
(`BossMarkerMath.ReticleHalfSize`), so they frame the target at 4 m and at 14 m instead of being a fixed badge.

It resolves the point in this order:

1. a camera-published lock transform, if one has been pushed in through `BossMarkerView.SetLockPoint(id, Transform)`
   **and** it names the combatant `LockChanged` says is locked;
2. otherwise `ICombatant.ChestPoint` on `PresentationContext.Target`.

(2) is correct for every fight that ships, because there is one target. (1) is the seam for the duo fight and is the
**shared-contract change requested**: a scene root should subscribe `CameraModeService.LockTargetChanged` and forward it
to `SetLockPoint`. E6 did not wire it, because `Scripts/Camera/**` is E1's and the scene roots are not E6's either.
Presentation may not reference `Bellwrought.Camera` at all (`Bellwrought.Presentation.asmdef` references only Contracts
and Core), so this has to be a push, not a pull.

The reticle and the bearing marker are one component because they are two states of one question and have to hand off:
the reticle owns the answer while the target is in frame, the marker takes over the moment it is not.

## 5. `Gameplay/Records` — no global screen is built, and that is a ruling

`Gameplay/Records` (Tab; View/Select on pad) is bound in `Bellwrought.inputactions`, reaches
`InputSystemSource.RecordsPressed`, and that event has **zero subscribers project-wide**.

**But the surface it would open is not missing, and this lane's first draft of this section was wrong about that.**
`Scripts/Hub/EchoLedgerStation.cs` is a live hub station — walk up, interact, page through the six wardens — reading the
real `SaveData.records` that `MorrowfangProgress` writes, pinned by `Tests/EditMode/Hub/EchoLedgerRecordTests`. It
declares itself a **STUB** in every status line, because only five of §14.6's thirteen columns are collected and five of
the six wardens have no encounter to write anything yet.

*(Worth recording as a method note: the first pass grepped for `RecordsPressed` — the input event — found one
declaration and one raise, and concluded the feature did not exist. It found the wire, not the feature. The station
turned up later, in `git status`.)*

**Ruling: no global Records screen is built, and the binding stays.** A Tab screen would be a *second copy* of a surface
that already exists, stacked on a station that is itself an admitted stub; the honest order is to finish §14.6's columns
on the station first, and that is `Scripts/Hub/**` and `Scripts/UI/Menus/**` work, neither of which is E6's. Unbinding
instead would edit `Input/Bellwrought.inputactions` and `Scripts/Input/**`, which are lane E2's and closed.

The third state — bound, undocumented, undecided — is what is removed: `PLAYING.md` now tells the player *where their
records are readable* instead of saying the key does nothing, and **R-052** carries it so it cannot be forgotten.

## 6. Evidence

**11 rendered frames at 1920×1080:** `Q:/PFS-Media/artifacts/BELLW/wave-e/e6-hud-marks/` (its `README.md` is the
measured table). Written by `BossMarkerEvidenceTests.TheMarksLandWhereTheBossIs` — a PlayMode test that instantiates the
**real** `Hud.prefab`, drives the **real** `BossMarkerView`, poses the camera with `CameraOrbitSolver` from
`CameraModeProfile.Default(HardLockCombat)` (E1's shipped profile, not numbers copied out of a document), and both
asserts and photographs every case.

| shot | bearing | what it settles |
|---|---|---|
| `01_lock_close` | — | the reticle is **on** the boss at 6 m, sized to it |
| `02_lock_long` | — | E1's worst case at 14 m: the player renders in the centre column down to row ~91, the Toll cluster is bottom-left and clear |
| `03..05_bearing_right_75/110/145` | 75 / 110 / 145 | the ladder: three bearings, three distinct places on the track. 75° and 145° are **720 canvas units apart**; under the projected rule they were tens of pixels apart |
| `06_bearing_behind` | 180 | bottom-centre means directly behind you |
| `07_bearing_left_145` | 215 | the mirror of 05 |
| `08_bearing_above` | 0 | camera pitched to the +58° floor limit; the boss leaves the **top** and the mark goes top-centre |
| `09_committed_offscreen` | 120 | the clapper swings into the bell's mouth: the boss is winding up where you cannot see it |
| `10_commit_closed` | 120 | the same bearing after the swing — hollow again, so the filled state means something |
| `11_indicator_off` | 120 | `screenEdgeBossIndicator = false`: no mark at all, not a dimmed one |

Stand-ins are stated: the player and the boss are capsules and a lightweight `ICombatant`, and the floor is a plane.
Nothing here is a claim about how the arena looks — that is E1's and E5's evidence. It is a claim about where the HUD's
marks land relative to the two actors.

**Two of the three defects this lane fixed in the mark itself were found only by rendering and magnifying** — the
merged hollow/struck silhouettes, and a pointer that read as a stray diamond instead of a direction. Neither would have
failed a test.

## 7. Suites

| run | result |
|---|---|
| EditMode, whole project | **597 / 597** (`TestResults/EditMode/20260920-223638.xml`) |
| PlayMode, the render evidence | **1 / 1** (`TestResults/PlayMode/20260920-223503.xml`) |

`BossMarkerTests` (EditMode) pins the arithmetic: the bearing identity at every 7.5 deg of the circle, the projected
rule's 3.6-degree collapse, bottom-centre-means-behind at any height, the elevation hand-off inside the cone, the
hysteresis, the proximity ramp, the reticle's lens-derived size, the track sweep, the cluster clearance, the prefab's
contents, and four independent releases of the commit window plus its timeout.

## 8. What this lane does NOT claim

**Whether the marker actually communicates a bearing to a player under pressure.** Every number above says the mark is
in the right place; none of them says a person mid-fight reads it as "turn left" rather than as "something is wrong".
That is a Joel-at-the-keyboard question and no test in this repo can answer it. The same goes for whether the bell-mouth
silhouette reads at 56 px on a real screen, and whether bottom-centre-means-behind-you is learnable rather than merely
consistent.
