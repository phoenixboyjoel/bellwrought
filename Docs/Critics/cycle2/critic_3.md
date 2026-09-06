# Critic 3 — BELLWROUGHT Fencepost 1 (Combat Laboratory), cycle 2

Fresh reviewer. I implemented none of this. I read no cycle-1 report and no other critic's notes before forming the view
below; I read `Docs/CRITIC_CYCLES.md` not at all. Everything here is from the captures, the analysis JSON, the design docs
and the source.

**Method note (matters for reproducing my citations).** The brief says `time = tick / 60`. That is wrong for these files
past the first few seconds. Each capture encodes **1814 video frames for 1779 simulation ticks**, and the offset grows
monotonically through the run. I measured it three independent ways in `player-vigil-full-kit`:

| event | analyzer tick | first frame the effect is on screen | offset |
|---|---|---|---|
| light1 Break step | 96 | f95 (Break bar first paints gold) | −1 |
| heavy Break step 51%→67% | 458 | f471 | +13 |
| charged → Broken bar state | 642 | f661 | +19 |
| maul light1 camera impulse | 187 | f187 | 0 |
| maul heavy camera impulse | 469 | f482 | +13 |
| glaive heavy camera impulse | 467 | f481 | +14 |

**I therefore cite video frame numbers** (reproducible with `ffmpeg -vf "select='eq(n,N)'"`), with the analyzer tick given
where it is known. My headline finding is deliberately built on the **hitbox camera**, where the debug hit-capsule and the
weapon mesh appear in the *same rendered image* — so it is immune both to this drift and to any occlusion argument.

---

```
Build/hash: Development BELLWROUGHT.exe, git 33e9c79 (code sha256 c53c6fd44b29), dirty:true.
            Captures are from the QACapture profile at git a0f45d1 (code sha256 781df606c925, exe sha256 c8b0d73dc40e),
            capture set 2026-09-06_a0f45d1_qacapture. `git diff --stat a0f45d1 33e9c79` = 5 files, docs + capture
            records only, no code — so the captures are code-equivalent to the named build. Provenance accepted.
Scenario: player-vigil-full-kit (capture 2026-09-06_a0f45d1_player-vigil-full-kit_t01, seed 1, 1779 ticks / 1814 frames)

Scores:
 1: neutral input response = 5.5
 2: movement weight = 6.0
 3: independent aim = 5.0
 4: free camera framing = 7.0
 5: hard-lock framing = 8.5
 6: arena-edge camera = 5.0
 7: weapon silhouette = 4.0
 8: weapon identity = 4.0
 9: animation anticipation = 5.0
10: hand/foot contact = 4.0
11: visible hit accuracy = 2.0
12: impact weight = 4.0
13: stamina clarity = 6.5
14: guard reliability = 5.0
15: perfect-guard clarity = 5.0
16: dodge reliability = 5.0
17: Break satisfaction = 7.0
18: Toll usefulness = 4.0
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (no projectiles exist yet; analysis frames report projectiles.active = 0 for all 1779 ticks)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 6.0
26: player visual quality = 6.0
27: boss visual quality = N/A (no boss; the Practice Effigy is a training prop)
28: materials/lighting = 6.5
29: VFX restraint = 7.5
30: audio information = 4.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 6.5
33: accessibility = 5.0
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 9.0
36: originality = 6.0
37: desire to retry = 3.5
38: finished-demo impression = 3.0

Overall mean over the 29 scored categories = 155.5 / 29 = 5.36
```

```
Build/hash: as above.
Scenario: player-maul-full-kit (capture 2026-09-06_a0f45d1_player-maul-full-kit_t01, seed 1, 1775 ticks)

Scores:
 1: neutral input response = 4.5
 2: movement weight = 6.0
 3: independent aim = 5.0
 4: free camera framing = 7.0
 5: hard-lock framing = 8.5
 6: arena-edge camera = 5.0
 7: weapon silhouette = 5.0
 8: weapon identity = 4.0
 9: animation anticipation = 5.0
10: hand/foot contact = 4.0
11: visible hit accuracy = 2.0
12: impact weight = 5.0
13: stamina clarity = 6.5
14: guard reliability = 5.0
15: perfect-guard clarity = 5.0
16: dodge reliability = 5.0
17: Break satisfaction = 7.5
18: Toll usefulness = 4.0
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (no projectiles exist yet)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 6.0
26: player visual quality = 6.0
27: boss visual quality = N/A (no boss)
28: materials/lighting = 6.5
29: VFX restraint = 7.5
30: audio information = 4.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 5.5
33: accessibility = 5.0
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 9.0
36: originality = 6.0
37: desire to retry = 3.5
38: finished-demo impression = 3.0

Overall mean over the 29 scored categories = 156.0 / 29 = 5.38
```

```
Build/hash: as above.
Scenario: player-glaive-full-kit (capture 2026-09-06_a0f45d1_player-glaive-full-kit_t01, seed 1, 1786 ticks)

Scores:
 1: neutral input response = 5.5
 2: movement weight = 6.0
 3: independent aim = 5.0
 4: free camera framing = 7.0
 5: hard-lock framing = 8.5
 6: arena-edge camera = 5.0
 7: weapon silhouette = 5.0
 8: weapon identity = 3.0
 9: animation anticipation = 5.5
10: hand/foot contact = 5.0
11: visible hit accuracy = 3.0
12: impact weight = 4.0
13: stamina clarity = 6.5
14: guard reliability = 5.0
15: perfect-guard clarity = 5.0
16: dodge reliability = 5.0
17: Break satisfaction = 6.5
18: Toll usefulness = 3.5
19: boss attack readability = N/A (not in scope at Fencepost 1)
20: boss fairness = N/A (not in scope at Fencepost 1)
21: boss identity = N/A (not in scope at Fencepost 1)
22: boss phase transformation = N/A (not in scope at Fencepost 1)
23: projectile readability = N/A (no projectiles exist yet)
24: duo coordination = N/A (not in scope at Fencepost 1)
25: arena composition = 6.0
26: player visual quality = 6.0
27: boss visual quality = N/A (no boss)
28: materials/lighting = 6.5
29: VFX restraint = 7.5
30: audio information = 4.0
31: music identity = N/A (not in scope at Fencepost 1)
32: UI hierarchy = 5.5
33: accessibility = 5.0
34: retry flow = N/A (not in scope at Fencepost 1)
35: performance = 9.0
36: originality = 6.0
37: desire to retry = 3.5
38: finished-demo impression = 3.0

Overall mean over the 29 scored categories = 156.0 / 29 = 5.38
```

---

## Combined block — all three kits

### Five highest-impact defects (ranked by player harm)

**D1 (P0). The weapon is not rendered at all during the attack's active window — including on the reported contact
tick.** Vigil Blade and Grave Maul: the mesh is present through wind-up, disappears from the entire frame the moment the
hit capsule goes live, and returns in recovery. The only thing on screen at contact is a ~20 px white spark. This is not
occlusion and not desync: in the hitbox camera the red active capsule is drawn over **bare floor**, and there is no mesh
anywhere in the full 1920×1080 frame.

**D2 (P0). Roughly half of every kit never lands a hit, and the Weapon Art is unreachable by construction.** Across all
three captures the only attacks that ever connect are light1/light2/light3/heavy/charged. `dodgeattack`, `counter`,
`utility` and all three `art.*` parts produce **zero** hit events in 5340 ticks of capture. The Weapon Art costs Toll 100;
the run ends at Toll **28 / 20 / 8**. The Maul additionally never lands `maul.light2` (Back Bell) and never fires
`maul.charged` (Deadfall) at all — its charged hold resolves as a second plain `maul.heavy`.

**D3 (P1). The HUD names and pictures the wrong weapon for two of the three kits.** The maul and glaive captures both
display **"Vigil Blade"** and the vigil sword pictogram. `ScenarioCatalog.cs:89-90` equips `grave_maul` / `thorn_glaive`
from the start, and the hit rows confirm `maul.*` / `glaive.*` attacks resolving — so this is the readout, not the
scenario. The name is a toast that fades; **the wrong icon persists for the whole run.**

**D4 (P1). The Thorn Glaive lands 10 of 10 contacts on its shaft, at ×0.8 damage and ×0.8 Break — it never once presents
its blade.** Its `Blade` band is only the outermost 0.40 m of a 2.25 m weapon (`attacks.json`: `wpn_tip→wpn_hook`,
1.85–2.25 m); the rest is `Shaft`. `TimelineInputSource.cs:313` states the capture standoff was set to 2.10 m expressly
"so the glaive lands on its blade band (2.0–2.2 m) instead of always on the shaft at ×0.8". It still always lands on the
shaft. `glaive.light1` "Thorn Prick" is catalogued as a **thrust** and contacts shaft-first with the weapon held near
vertical.

**D5 (P1, process — the reason D1 shipped). The contact gate cannot detect an invisible weapon.**
`RenderSocketProbe.cs` reads `wpn_base/wpn_mid/wpn_tip/wpn_hook` **world transform positions** and builds capsules from
`WeaponDefinition` link radii. It contains no reference to `Renderer`, `isVisible`, `enabled` or `shadowCastingMode`. Its
own header claims "This is a measurement of what the eye sees" — it is a measurement of where the *bones* are. A weapon
whose mesh is hidden, zero-scaled or fully transparent yields `contactMethod: renderSocket`, `visibleContact.detected:
true`, delta 0 ticks, **PASS, 0 flags** — which is exactly what all three reports say. Compounding this: the delivered
MP4s drift up to 35 frames from tick with no burn-in to register them, and **carry no audio track at all** (`ffprobe`:
one h264 stream, no audio), so no reviewer can independently register or hear the evidence the gate passed.

### Evidence — capture id · camera · frame (tick)

**D1**
- `..._player-vigil-full-kit_t01` · **hitbox** · **f462, f464, f466, f468** — blade mesh clearly visible, dark, extending
  down-right over open floor. No active capsule yet.
- `..._player-vigil-full-kit_t01` · **hitbox** · **f470, f472, f474, f476** (tick ≈457–463, `vigil.heavy` T_vis 458) — the
  red active capsule sits over **bare arena floor, clear of the effigy and its capsules**, and no blade mesh exists
  anywhere along it. Full-frame check at **f472, f476, f480** confirms the mesh is absent from the entire 1920×1080 image.
  Still absent at **f484, f487, f490, f493, f496, f499, f502, f505**.
- `..._player-vigil-full-kit_t01` · **hitbox** · **f94 vs f95, f96, f97** (tick ≈95–98, `vigil.light1` T_vis 96) — f94:
  blade mesh present, no capsule. f95–f97: capsule present crossing the effigy's gold dome, **the dome and body are fully
  visible through it**, no mesh.
- `..._player-vigil-full-kit_t01` · **gameplay** · **f92, f93, f94** blade visible on the player's right, in open floor,
  pointing *away* from the effigy → **f95–f104 blade absent** → **f105** blade returns. 10 frames (0.17 s) of nothing.
- `..._player-vigil-full-kit_t01` · **side** · **f95–f99** — player lunging, arms extended, **no weapon in hand**.
- `..._player-maul-full-kit_t01` · **hitbox** · **f470, f472, f474** maul mesh clearly visible over open floor →
  **f476–f492** active capsule over open floor, **no maul mesh**, only an orange arc trail and white sparks.
- Contrast: `..._player-glaive-full-kit_t01` · **hitbox** · **f476–f490** — pale glaive geometry *does* persist alongside
  the capsule. The failure is therefore per-weapon, not a universal camera artefact.
- Contrast: `Q:\PFS-Media\artifacts\BELLW\art-previews\fixwave2\_frames\cap_unfinished_wr_after1_{vigil,maul,glaive}_l1_contact.png`
  — at the *same* light1 contact pose the art rig renders all three weapons beautifully and distinctly. The assets are fine.

**D2**
- All three `*_t01.analysis.report.md` hit tables: vigil 11 hits, maul 7, glaive 10 — every one of them light1/2/3, heavy
  or charged. No `*.art.*`, `*.utility`, `*.dodgeattack`, `*.counter` row exists in any of the three.
- `..._player-vigil-full-kit_t01` · **gameplay** · **f1770**: Toll dial reads **28**. Maul f1770: **20**. Glaive f1770:
  **8**. `ATTACK_CATALOG.md`: every `art.stance` / `art.leap` / `art.part1` costs **Toll 100**.
- `TimelineInputSource.cs:381` does press `PlayerAction.WeaponArt`; the comment "(Toll earned above)" and the header claim
  "by which time the account is full" are both falsified by those three dial readings.
- Maul hit ticks 187, 299, 374, 469, 588, 783, 877 — `maul.light2` absent entirely; two `maul.heavy` where the script has
  one Heavy press and one 100-tick Heavy hold (`TimelineInputSource.cs:341`), i.e. the charge never resolved as `charged`.
  Vigil and glaive both do land `charged` (t642 / t641) from the identical script row.
- `record.json` → `debugState.aiFreeze: true`. The effigy never attacks in any capture, so guard, perfect guard, dodge
  i-frames and the guard counter have **no evidence at all** — every hit row reads `guarded:false, perfect:false`.

**D3**
- `..._player-maul-full-kit_t01` · **gameplay** · **f60 (t=1.0 s)** — label reads **"Vigil Blade"**, sword pictogram.
- `..._player-glaive-full-kit_t01` · **gameplay** · **f60 (t=1.0 s)** — label reads **"Vigil Blade"**, sword pictogram.
  (Re-verified independently via `-ss 1.0` seek rather than frame-select; identical result.)
- Same three captures · **gameplay** · **f900 and f1770** — name toast has faded; the **same sword icon** is still shown
  for all three weapons. `HudSpriteFactory.cs:36,64` defines a distinct `GraveMaul` (head + haft) and `ThornGlaive`
  (shaft + crescent + back hook) sprite, and `HudLayoutAndTollTests.cs:98` asserts the glaive hook geometry — the sprites
  exist and are tested; the runtime never selects them.

**D4**
- `player-glaive-full-kit_t01.analysis.report.md` — band column reads `shaft` on all 10 rows (ticks 196, 217, 303, 328,
  363, 467, 641, 787, 819, 870), including `glaive.light1` ×4 and `glaive.light3`.
- Expected damage in those rows is exactly 0.8× catalog (light1 20→16.0, light2 24→19.2, light3 31→24.8, heavy 46→36.8);
  Break is 0.8 × the 0.90 weapon multiplier (light1 15→10.8).
- `..._player-glaive-full-kit_t01` · **front34** · **f184–f205** and **hitbox** · **f192–f199** — the glaive is held
  near-vertical through the whole "thrust"; its active capsule is a short vertical chain clipping the right edge of the
  effigy's hurtboxes.
- Contrast `player-maul-full-kit` band = `head` on 7/7 and `player-vigil-full-kit` band = `blade` on 11/11 — the other two
  weapons do reach their intended band from the same rig.

**D5**
- `Assets/Bellwrought/Scripts/Capture/RenderSocketProbe.cs` — `BuildLinks()` / `Measure()` use only `_socketNow[...]`
  world positions and `WeaponDefinition.ChainLink` radii; `grep -n "Renderer|isVisible|enabled|shadowCastingMode"` on the
  file returns nothing.
- All three `*.analysis.summary.json`: `contactMethod: "renderSocket"`, `contactMeasured: true`, `contactPass: true`,
  `totalFlags: 0`, `NO_RENDER_CONTACT: 0` — returned for runs in which the weapon is provably not on screen at contact.
- `ffprobe` on every `cap_*_*.mp4`: a single `h264` video stream, **no audio stream**. (In-engine `audioProbe` is `true`
  and `AUDIO_DRIFT` is 0, so the *timing* of cues is checked; the *content* is unreviewable.)
- 1814 frames vs 1779 ticks with no burn-in; drift table at the head of this report.

### Why the player notices

**D1** is the whole game. A soulslike sells its combat on the instant of contact — the player's eye is on the weapon, and
at that instant the weapon is gone. What they see is: wind-up with a sword, a blink of nothing, a 20-pixel white square on
a barrel, and the sword back in hand. It reads as the swing "not happening", and it removes every cue that tells them
*where* they hit, *what part of the weapon* hit, and *whether the swing had follow-through*. Every downstream feel
category dies with it: the light-attack camera response measures **4 px (vigil) and 6 px (maul)** of single-frame
displacement on a 1920-wide image (phase-correlation on a static floor region), so there is nothing else carrying the blow
either. The Maul heavy does better — **29 px decaying over ~24 frames** — and it is the only attack in the whole set that
lands with any weight, which is precisely why the disappearance is so costly: the tuning underneath is fine.

**D2** means the player never meets the character they chose. The Weapon Art is the identity move — Answering Cut, Funeral
Drop, Reaping Passage — and it is the thing the Toll economy exists to buy. Toll is currently a number that counts up to
28 and buys nothing, so the entire resource loop is inert to the player. And because the effigy is frozen, the defensive
half of the kit (guard, perfect guard, dodge i-frames, riposte) has never been shown to work at all.

**D3** is small to fix and loud to experience: the player switches to a two-handed hammer and the interface tells them
they are holding a sword. It undermines trust in every other readout on screen.

**D4** taxes the glaive player 20% of their damage and 20% of their Break on every single swing without telling them, and
it hands them a "longest reach" weapon whose reach advantage is exactly the region that does *less* damage. The glaive's
Toll ended at 8 against the vigil's 28 — the shaft penalty compounds through the whole economy.

**D5** is why the studio should care most. Three reports say **PASS, 0 flags, mean delta 0.0 ticks, "measured on the
rendered frame: True"** for runs where the weapon is invisible at contact. The gate that exists specifically to catch this
class of defect returns green on it. Until the gate reads renderer state, a green contact report is not evidence that
anything is visible.

### Likely system/files

- `Assets/Bellwrought/Scripts/Player/WeaponVisualBinder.cs` — `Show(WeaponId)` `SetActive`s exactly one of `visuals[]` and
  forces `SetSiblingIndex(0)`; sole caller `PlayerController.cs:102`. This is the only code I found that toggles weapon
  visibility. **I did not establish that it is the cause of D1** — nothing here is attack-state-aware. The disappearance is
  observed; the mechanism is not. Two other candidates I could not rule out from static reading: the attack clips
  animating the weapon socket's scale (the rig demonstrably has zero-scale behaviour — the cycle-1 fix note describes
  "zero-scale contact bands"), or a swing-trail presentation swapping the mesh for a ribbon (an orange arc *does* appear
  in the maul's active window, `hitbox` f482–f492, exactly where the mesh is missing). Bisecting those three is the first
  job, not a code change.
- `Assets/Bellwrought/Scripts/Capture/RenderSocketProbe.cs` — D5.
- HUD weapon readout (D3): `Assets/Bellwrought/Scripts/UI/Editor/HudSpriteFactory.cs`,
  `Assets/Bellwrought/Scripts/UI/Editor/HudPrefabGenerator.cs` — per-weapon sprites are authored and unit-tested but the
  runtime binding evidently does not re-point them on equip.
- `Assets/Bellwrought/Data/Weapons/attacks.json` — glaive `chain[]` Blade band = 1.85–2.25 m only (D4).
- `Assets/Bellwrought/Scripts/Capture/TimelineInputSource.cs` — `StandoffMetres` (line 283), the `FullKit` script
  (lines 320-380) and the Toll assumption in its header comment (D2, D4).
- `Assets/Bellwrought/Scripts/Capture/ScenarioCatalog.cs:88-90` — confirms the equipped weapon per scenario (rules the
  scenario out as the cause of D3).

### Smallest effective fix

1. **D5 first, because it is the measuring instrument.** In `RenderSocketProbe`, capture the active weapon's
   `Renderer.enabled && gameObject.activeInHierarchy && lossyScale.magnitude > ε` (and, ideally, a
   `Renderer.isVisible` check against the gameplay camera) at the frame a contact is recorded, and write it into
   `visibleContact` as `rendererVisible`. Raise a new `WEAPON_NOT_DRAWN` flag when a contact is recorded while it is
   false. Nothing else on the list can be trusted as fixed until this exists — it costs a few lines and it converts the
   whole cycle-1/cycle-2 contact record from "PASS" to a real verdict.
2. **D1**: with (1) in place, bisect the three candidates by disabling the swing-trail presentation and by dumping the
   weapon root's `lossyScale` per frame across ticks 455–510 of `player-vigil-full-kit`. Fix the one that is actually
   toggling. Do **not** compensate with more sparks, trail, hit-stop, shake or zoom — the swing must be visible on its own.
3. **D3**: bind the HUD weapon name and icon to `PlayerCore.Weapon` on equip (the sprites already exist in
   `HudSpriteFactory`), and add an EditMode assertion that the bound sprite differs across the three `WeaponId`s.
4. **D2**: seed the Combat Lab kit's Toll to 100 immediately before the Art row *for the capture only*, so the Art is on
   film; separately fix the real economy so a full clean chain can reach 100 in a fight. Add a `Recentre` to each move's
   own reach before the utility and dodge-attack rows (utility reaches ≤0.50 m; the script re-centres to 1.55–2.10 m, so
   it cannot connect by construction). Un-freeze the effigy for one guard/dodge scenario so categories 14/15/16 have
   evidence at all. Give the maul's chain presses its own timings — pressing at +20/+24 ticks is inside the vigil's combo
   window (0.34–0.52 s) but outside the maul's (0.47–0.66 s), which is consistent with the missing `maul.light2`.
5. **D4**: either widen the glaive's `Blade` band in `attacks.json` so the crescent's contact region matches the rendered
   head, or drop the capture standoff to the range where the blade actually reaches. Decide which by measuring the real
   blade-band distance in-engine rather than assuming 2.0–2.2 m as `TimelineInputSource.cs:313` did.
6. **Evidence hygiene** (cheap, unblocks every future critic): burn the tick number into a corner of each capture frame,
   and either mux the audio into the MP4s or ship a separate audio track. Right now nobody outside the engine can register
   a frame to a tick or hear a single cue.

### What the fix wave did land (checked, not assumed)

Five of the eight claims hold up:

- **Boot pose** — `side` f0–f66: the player boots upright in a carry idle with the weapon attached and visible from frame
  0. No death clip.
- **Toll moves and the HUD shows it** — dial reads 0 at f60 and 28/20/8 at f900; the red arc fills proportionally.
- **Health rows no longer abut** — `gameplay` f900 top-left: a clear gap between the health and stamina rows. (They are
  still different track lengths for no evident reason — minor, in category 32.)
- **Broken pose held through the punish window** — `side` f672 the effigy begins to tilt, and it is still tilted at f810,
  ~138 frames later, comfortably past the 2.4 s / 144-tick punish window. It does not refill.
- **Hard lock visibly reframes** — `gameplay` f1632 an orange corner-bracket reticle appears on the effigy and the camera
  reframes (40 px peak over 17 frames); f1706 the reticle is gone and the camera releases.
- **Framing keeps the target out of the HUD band** — holds in every frame I sampled.
- **Maul damages and breaks** — 31/49/70 damage and 46.2–126.7 Break land; zero-scale bands are no longer eating hits.

The two that do not: **"weapons are attached and visible before the first rendered frame"** is true at boot and false for
the ~0.2–0.6 s of every attack that matters (D1); and **"contact evidence is measured from the rendered weapon sockets,
not from the simulation"** is literally true and materially misleading — it is measured from socket *transforms*, which is
a real improvement over `simContact` but still proves nothing about what is on screen (D5).

### Notes on things I did not verify

- I could not assess **neutral input response, movement weight or independent aim** honestly: `inputDevice: "script"`,
  aim is held to `Vector3.forward` for the entire run, and there is no human-input latency measurement anywhere in the
  evidence. Those scores reflect absence of evidence plus the one concrete input symptom I could see (the maul's dropped
  light2 and unresolved charge).
- **Arena-edge camera** is never exercised — the kit never leaves the centre disc.
- **Accessibility** has no surface in any capture (no options screen, no scaling, no remap).
- I did not run the QACapture player myself; every finding above comes from the delivered captures, the analysis JSON,
  the design docs and the repository source, all read-only. I edited nothing.

```
Pass/fail: FAIL — all three scenarios, on every axis of §28.2.
  - overall mean >= 8.8 ................ FAIL (5.36 / 5.38 / 5.38)
  - no category below 8.0 .............. FAIL (24 of 29 scored categories are below 8.0 in each kit)
  - named categories >= 8.8 ............ FAIL: input response 5.5/4.5/5.5; camera 7.0 free (hard-lock 8.5 alone clears);
                                         visible hit accuracy 2.0/2.0/3.0; attack readability n/a-boss but animation
                                         anticipation 5.0/5.0/5.5; weapon identity 4.0/4.0/3.0; audio information 4.0;
                                         finished-demo impression 3.0
  - each weapon identity >= 8.7 ........ FAIL (4.0 vigil / 4.0 maul / 3.0 glaive)
  - no P0/P1 defect .................... FAIL (D1, D2 are P0; D3, D4, D5 are P1)
  - no staged capture as sole proof .... FAIL in substance: the contact gate's PASS is the sole proof offered for
                                         visible hit accuracy, and it cannot see the defect it exists to catch (D5)
  - no placeholder/default material .... PASS (no default/magenta material found; brass, steel and gold read distinctly)
  - performance ........................ PASS (frame median 1.24 ms, P95 3.48 ms, GC 0 B/frame, 0 exceptions in all
                                         three player logs, capture exit 0; honest caveat that the Lab is light content)
  - tests .............................. PASS (EditMode 323/323; PlayMode 88 passed / 1 skipped, 0 failed) — worth
                                         noting that 411 green tests coexist with an invisible weapon at contact and a
                                         wrong weapon in the HUD
```
