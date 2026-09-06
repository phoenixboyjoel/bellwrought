# Critic 3 — Fencepost 1 (Combat Laboratory) — 2026-09-05

Method: read-only. Evidence = the three f1fe8cc full-kit captures (all five cameras, frame-stepped with ffmpeg), their analysis.json event ledgers (per-tick player/boss state, hit events, audio/VFX cue stamps, hit-stop, active hitboxes), the fd1030c vigil re-run, attacks.json / BALANCE.md / ATTACK_CATALOG.md, the audio manifest + WAV waveform statistics, the HUD/audio/accessibility/capture source, and the latest test XML. No human-driven live session was available to me: nothing below scores device latency, mouse aim, controller, or a person's guard/perfect-guard timing. Captures are silent video; audio is judged from the cue ledger (which cue fired at which tick) and the WAV files, never heard in context.

Build identity note: `Builds/Development/BELLWROUGHT.exe` sha256 = **c8b0d73dc40e** (first 12). That hash is the Unity player stub and is byte-identical for the QACapture exe and for every build record in the repo (96a0404, aa04f26, f1fe8cc, fd1030c). The code lives in `BELLWROUGHT_Data/Managed/Bellwrought.*.dll`, which differ between profiles (e.g. Combat.dll df3f373d… Dev vs 97e7d013… QACapture). Every build record and capture record also says `dirty: true`. The captures scored here were made on **QACapture f1fe8cc (dirty tree)**, not on the Development fd1030c exe I hashed; the fd1030c vigil re-run reproduces the f1fe8cc vigil hit table exactly.

Scratch artifacts (all under `...\scratchpad\critics\c3\`): `timelines.txt` (per-tick event ledger for all three kits), `frames\*.png` (extracted frames), `zoom\sheet_*.png` (side-by-side weapon sheets), `hs\` (frame-diff probe).

Tick→time: t/60 s. Video frame index n = tick − 1 + hit-stop frames already inserted (3 per light hit, 5 heavy, 7 charged, 8 Art; verified by frame counts 1346/1358/1353 vs ticks 1316/1323/1323).

---

```
Build/hash: Development BELLWROUGHT.exe sha256 c8b0d73dc40e (player stub; identical across profiles/commits — see note). Captures: QACapture git f1fe8cc (dirty), Unity 6000.3.21f1.
Scenario: player-vigil-full-kit, seed 1, CaptureStage, 1316 ticks (t01, exit 20 scenario-timeout at the 400 s budget) / 1323 ticks (t02 and fd1030c t01, pass). Effigy aiFreeze=true.
Scores:
 1. neutral input response = 8.4  (scripted buffer→state same tick: Light@60→Light1@60, Heavy@320→HeavyWindup@320, Dodge@613→Dodge@613, Guard@768→GuardEnter@768/Loop@770; device path not in evidence)
 2. movement weight = 6.5  (no locomotion input in the kit; only 0.2 m attack steps and the 3.35 m/0.49 s dodge; first ~58 ticks the animator cycles stand→lunge→crouch with zero input, side cam n=5/30/55)
 3. independent aim = 6.0  (aim fixed forward, facing 0° for 1316 ticks; unevidenced, tests only)
 4. free camera framing = 7.0  (pitch 52°/yaw 45° per spec §11.1, player ≈48 % from bottom; but at t921–1029 the effigy is framed under the target HUD bar, frame n957)
 5. hard-lock framing = 5.5  (HardLock pressed ~t1150/1213: no reframing between n957 and n1186, no reticle exists in HudPrefabGenerator, no lock field in the analysis)
 6. arena-edge camera = 6.0  (never reached; unevidenced)
 7. weapon silhouette = 5.5  (gameplay cam: pale bone blade against the pale bone shoulder cloth, same value; ticks 1–58 show the vigil blade — correct here, wrong in the other two kits)
 8. weapon identity = 7.0  (all 8 contacts deal catalog damage 22/22/25/22/25/33/50/88; dodge 3.35 m exact; the one weapon that Breaks the effigy; Answering Cut can only time out with a frozen effigy, t921→t981 ArtVigilTimeoutCut, no cue on the cut)
 9. animation anticipation = 6.5  (overhead raise readable in side view n356; from the gameplay cam the raised blade merges with the body)
10. hand/foot contact = 6.0  (idle is a lunge pose; stand→lunge→crouch pop in the first second with sim at rest)
11. visible hit accuracy = 7.5  (contact sprite sits on the effigy at the blade end in every frame I checked, t75/t138/t354/t512; but the analyzer's T_vis is the sim's own contact tick — see honesty section)
12. impact weight = 6.0  (hit-stop 3/5/7 frames and trauma 0.20/0.38 scale by class; the contact-layer audio is the swing whoosh again, and the *light* whoosh on the heavy at t354)
13. stamina clarity = 6.5  (bar tracks 86→21; heavy accepted at 21, charged at 22 with no refusal/exhaustion cue; bar is 9 px pale green on dark brown)
14. guard reliability = 6.0  (guard held t768–798 with nothing incoming; tests only)
15. perfect-guard clarity = 5.5  (never exercised; no cue evidence)
16. dodge reliability = 7.0  (accepted same tick, travel exactly 3.35 m; nothing to dodge; silent; no VFX)
17. Break satisfaction = 5.5  (Break at t512: BreakBurst quads, break.burst 1.1 s, gold outline, Break bar goes pale, Stagger 36 ticks→Riposte 144 ticks = 2.4 s per BALANCE; then the kit dodges away and lands nothing in the window; no Toll gain visible; effigy refills to full 4 s after the last hit)
18. Toll usefulness = 3.5  (Toll ring empty for the whole run while actual Toll = 100; Art fires from an empty ring at t921; no toll.25/50/75/100 cue ever fires; no gain possible because the kit starts capped)
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (no projectiles at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0  (concentric ring floor, four pillars, nothing else; first-pass)
26. player visual quality = 5.5  (bone head, dark blocky limbs, pale shoulder cloth, red inner mantle; reads as a mannequin; first-pass, not wrong)
27. boss visual quality = N/A (no boss; the effigy is a lab dummy)
28. materials/lighting = 5.0  (flat diffuse greys, one hard directional light, black shadow slabs from off-screen pillars, "Development Build" watermark; first-pass)
29. VFX restraint = 7.0  (a ~20 px white quad per contact, a quad cluster on Break, an arc line on Art; restrained to the point of under-communicating)
30. audio information = 5.5  (see combined block; vigil-specific: light whoosh 110 ms, heavy 170 ms, miss 138 ms — the lightest family, correct ordering)
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 5.0  (player health 420 px and target health 900 px sit on one row, touching at x≈510, reading as a single 5-segment bar; Toll ring is a dark square with four red notches)
33. accessibility = 5.0  (see combined block)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8.6  (PERFORMANCE.md soak on aa04f26: 1.24 ms median / 3.48 ms P95 / GC 0, 36000 ticks, 0 exceptions, RTX 4070 Ti SUPER only, one effigy)
36. originality = 6.0
37. desire to retry = 4.5
38. finished-demo impression = 4.0
 Overall mean (29 scored) = 6.00
Five highest-impact defects:
 1. Toll is invisible and the Weapon Art fires from an empty ring (P1). Scenario sets toll=100 through PlayerResources.SetPools, which writes _toll without publishing TollChanged; HudModel and the EventLedger only listen to TollChanged, so the ring shows 0 and the analysis says toll=0 for 921 ticks, then Answering Cut fires.
 2. Vigil heavy contact plays the light swing sample and every landed hit plays the swing whoosh twice (state entry + HitLanded "body layer"); dodge, guard enter/exit, charge-ready and the timeout cut are silent.
 3. Player health bar and target health bar fuse into one strip; no hard-lock marker anywhere; effigy slides under the HUD at t921–1029.
 4. Weapon and shoulder cloth share the same bone value from the gameplay camera; blade disappears into the body on wind-up and recovery.
 5. Break payoff unevidenced: the kit dodges out of its own 2.4 s Riposte window; effigy health silently refills 4 s later (healthRefillAfterSeconds=4), so nothing the Break bought is visible.
Evidence screenshot/timecode:
 1. 2026-09-05_f1fe8cc_player-vigil-full-kit_t01 gameplay t75 (1.25 s, n74) HUD bottom ring empty → frames\vigil_L1_gameplay_t0075.png; t921 (15.35 s, n957) Art fires, ring still empty → frames\vigil_artcue_n0957.png; timelines.txt lines 3–142: `toll=0` on every state change; analysis.json player.toll = 0 for all 1316 frames.
 2. timelines.txt: t60 swing_light (state), t75 swing_light + impact.iron (landed); t344 swing_heavy, t354 impact.iron + **swing_light**; t613/t676 Dodge — no audio row; t768/t798 Guard — none; t437 ChargedCue VFX — no audio; t981 ArtVigilTimeoutCut — none.
 3. gameplay t75 (n74) → frames\vigil_HUD_t0075.png (bars at y≈103: bright run 95→515 then 505→1410); t1150–1213 hard-lock → frames\vigil_hardlock_n1186.png vs frames\vigil_artcue_n0957.png (identical framing, no marker); effigy under HUD at n957.
 4. zoom\sheet_vigil.png (neutral / L1 wind / L1 contact / L1 recover / heavy wind / heavy contact / heavy recover at 1.5×); side cam neutral n29 (un-flipped) zoom\sheet_side_weapons.png top-left.
 5. t512 (8.53 s, n541) Break → frames\vigil_breakburst_n0541.png; timelines.txt t548 RiposteWindow, t613 Dodge, t692 Recover; target bar full again by t800 (measured bright run 505→1409 on y=103 at n829).
Why the player notices:
 1. They watch a meter that never moves, then a super fires from "nothing"; later they will never learn what earns Toll because the ring lies.
 2. Two whooshes per hit sounds like a doubled sample; the heavy landing sounding lighter than its wind-up kills the weight the animation set up; silent dodges feel like teleports.
 3. At a glance the top strip reads as one health bar with five segments; the player cannot tell their own health from the target's. Locking on changes nothing they can see.
 4. During wind-up and recovery the blade is a pale smear over a pale shoulder; the read of "where is the edge" is lost exactly when timing matters.
 5. The one Break of the session pays out nothing on screen and the damage vanishes.
Likely system/files:
 1. Assets/Bellwrought/Scripts/Player/PlayerResources.cs:360 SetPools (no publish); Scripts/UI/Hud/HudModel.cs:181 OnTollChanged; Scripts/Capture/AnalysisWriter.cs:116 (ledger.PlayerToll); Scripts/Capture/ScenarioCatalog.cs:122 (toll=100).
 2. Scripts/UI/Audio/CombatAudioBinder.cs OnLanded (swing cue as body layer; Severity>=Heavy test picks the light sample for Medium-class heavies), OnPlayerState (no Dodge/GuardEnter/ChargeHold/ArtVigilTimeoutCut cases), Audio/Generated/manifest.json (no charge-ready cue).
 3. Scripts/UI/Editor/HudPrefabGenerator.cs:58/91 (health 420×14 anchored top-left, target 900×16 anchored top-centre; at 1080p they meet at x≈510); no reticle element; Camera/CameraModeService.cs (HardLockCombat mode exists, nothing presents it).
 4. Art/Generated player materials (weapon and cloth both "Bone"); spec §11.5 "weapon clearly separated from body silhouette".
 5. Scripts/Capture/TimelineInputSource.cs FullKit (dodge cluster follows the charged hit); Bosses/PracticeEffigy/PracticeEffigy.cs:168 healthRefillAfterSeconds.
Smallest effective fix:
 1. SetPools publishes HealthChanged/StaminaChanged/TollChanged(Reset) (or HudModel/EventLedger sample the resources on Bind). Re-run the kit with toll=0 for the chain/heavy/Break rows so a real gain is on film, plus one row with toll=100 for the Art.
 2. OnLanded: play a contact "body" family (per weapon weight), not SwingLight/SwingHeavy; branch on the attack's ImpulseCategory, not InterruptClass; add PlayerState cases for Dodge, GuardEnter, ChargeHold-ready, and the Art cuts; add a charge-ready cue to synth_sfx.py.
 3. Move the target bar down 24 px or shorten the player health bar so a ≥40 px gap exists; add a lock marker element bound to CameraModeService.HardLocked.
 4. Darken the blade to the "dark metal arm" value (or lighten the cloth) so the weapon holds a distinct value band — a material change, not an outline or VFX.
 5. Add an approach row before the dodge cluster and one punish row inside the Riposte window; or move the dodge/guard/utility rows before the charged attack.
Pass/fail: FAIL. Mean 6.00 < 8.8; 27 of 29 scored categories < 8.0; named categories (1, 4/5, 11, 8, 9, 30, 38) all < 8.8; weapon identity 7.0 < 8.7; defect 1 is P1.
```

---

```
Build/hash: Development BELLWROUGHT.exe sha256 c8b0d73dc40e (player stub, see note). Captures: QACapture git f1fe8cc (dirty), Unity 6000.3.21f1.
Scenario: player-maul-full-kit, seed 1, CaptureStage, 1323 ticks, runner pass. Effigy aiFreeze=true.
Scores:
 1. neutral input response = 8.4
 2. movement weight = 6.5  (dodge 3.13 m = 3.35×0.94 exact; otherwise as vigil)
 3. independent aim = 6.0
 4. free camera framing = 7.0
 5. hard-lock framing = 5.5
 6. arena-edge camera = 6.0
 7. weapon silhouette = 5.0  (ticks 1–58 render the VIGIL blade; the maul mesh appears at n≈59 — side cam un-flipped strip zoom\sheet_pop_maul.png; from the gameplay cam the maul reads as the same pale slab as the sword)
 8. weapon identity = 3.5  (5 of 8 contacts deal 0/0: light1 ×3 on the leg, Burial Stroke on the body, Deadfall on the body — all with full impact presentation; the "strongest Break" weapon never Breaks the effigy while the Vigil does; only light2 ×2 and Funeral Drop land)
 9. animation anticipation = 6.5  (0.68 s shaft raise is readable in side view n363; 0.24 s light wind-up reads as a low cross-body pull)
10. hand/foot contact = 6.0
11. visible hit accuracy = 7.0  (contact quad appears at the effigy base for the leg hits — visually "accurate", but the player has no way to know why a hit that sparked did nothing)
12. impact weight = 4.5  (hit-stop 3/5/7/8 frames, trauma 0.20/0.38/0.60, ContactHeavy VFX, impact.stone/iron all fire on 0-damage contacts; the light1 gets the same 0.05 s / 0.20 as the sword's light1 despite 31 vs 22 damage; contact-layer sample is the light whoosh on the heavy at t366)
13. stamina clarity = 6.0  (heavy accepted at stamina 8 (t320), charged at 2.5 (t413) with no refusal/exhaustion presentation; stamina 33→8.5→2.5 on a 9 px bar)
14. guard reliability = 6.0
15. perfect-guard clarity = 5.5
16. dodge reliability = 7.0
17. Break satisfaction = 5.0  (peak Break 110.88 by t263, decays to 0 by t692; Funeral Drop 237.6 at t960 < 255 threshold; no Break in the maul's own evidence)
18. Toll usefulness = 3.5
19–24, 27, 31, 34 = N/A (as vigil block)
25. arena composition = 6.0
26. player visual quality = 5.5
28. materials/lighting = 5.0
29. VFX restraint = 7.0
30. audio information = 5.0  (impact.stone + swing_light + 3-frame hit-stop on three zero-damage leg contacts t82/t145/t230; heavy landing at t366 is impact.iron + light whoosh for 0 damage; maul whoosh family is the longest — light 190 ms, heavy 295 ms — correct ordering but the contact layer never says "heavy")
32. UI hierarchy = 5.0
33. accessibility = 5.0
35. performance = 8.6
36. originality = 6.0
37. desire to retry = 4.5
38. finished-demo impression = 4.0
 Overall mean (29 scored) = 5.78
Five highest-impact defects:
 1. Grave Maul haft band consumes the once-per-target hit: Low Toll ×3, Burial Stroke and Deadfall all resolve at 0 damage / 0 Break with full hit presentation (P1). In every maul frame the only active hitbox is the radius-0.06 capsule (the Haft segment of the synthesized placeholder track, F1-08); attacks.json sets haft=0/haftBreak=0 for maul.light1/heavy/charged; allowRepeatHitsPerTarget=false locks the target for the instance, so the Head (r=0.22) never gets a chance.
 2. Maul never Breaks the effigy; the Vigil does. Inverts §13.4 "Maul strongest Break" in the only evidence the fencepost cites.
 3. Wrong weapon mesh for the first ~58 ticks (vigil blade), then a pop to the maul at the first Light; the animator runs stand→lunge→crouch with no input in the same second.
 4. Toll invisible / Art from empty ring (shared, see vigil block); Funeral Drop is the only Art in the three kits that lands (t960, 104/237.6).
 5. Heavy and charged accepted at 8 and 2.5 stamina with no refusal or exhaustion cue.
Evidence screenshot/timecode:
 1. 2026-09-05_f1fe8cc_player-maul-full-kit_t01: t82 (1.37 s, n81) leg 0/0 → frames\maul_L1_side_t0082.png (flipped) and zoom\sheet_maul.png panel 3 (contact quad at the effigy base); t145 (2.42 s), t230 (3.83 s) leg 0/0; t366 (6.10 s, n385) body 0/0 → zoom\maul_Hcontact_n0385.png; t526 (8.77 s, n545) body 0/0 → frames\maul_C_gameplay_t0526.png. analysis.json activeHitboxes at t79/82/142/145/173/177/364/366/524/526/960: radius 0.06 only (timelines run, printed in transcript). Analyzer report: healthDamage 0 / breakDamage 0 on those five rows, verdict "ok".
 2. timelines.txt maul: BREAK 55.44 (t177) → 110.88 (t263) → never above; BOSS state never leaves Dormant; t960 BREAK 237.60. Vigil: BOSS Stagger at t512.
 3. side cam n5/n30/n55/n59/n61/n64/n70 → zoom\sheet_pop_maul.png (blade at n5–55, maul at n59+; crouch at n55 with player.state=Locomotion, pos (0,0)).
 4. gameplay t950 (n982) → frames\maul_artleap_n0982.png (arc line, ring empty at bottom centre); t960 HIT 104/237.6, CAMREQ trauma 0.6, hit-stop 8 frames.
 5. analysis.json maul player.stamina: t320 = 8.5 (HeavyWindup), t413 = 2.5 (HeavyWindup→ChargeHold), no ActionRefused/ui.refuse in the ledger.
Why the player notices:
 1. The heaviest weapon's opening light, its heavy and its fully-charged Deadfall spark, freeze, shake the camera and sound like stone — and the effigy's bars do not move. That is the definition of a weapon that feels broken.
 2. The player who picks the maul for Break spikes learns from the lab that it does not Break.
 3. The first second of every session shows the wrong weapon and a character crouching for no reason.
 4. As vigil.
 5. Attacks at 2 stamina with no consequence make the stamina bar decorative.
Likely system/files:
 1. Assets/Bellwrought/Scripts/Combat/HitShapeSynthesizer.cs (single-segment placeholder), Combat/HitDetection.cs (per-instance target lock), Combat/CombatResolver.cs:529/538 (ContactBands.Scale → 0), Data/Weapons/attacks.json maul.* bands (haft 0), Weapons/WeaponDefinition chain (Haft 0.10–1.05 m r0.06, Head 1.05–1.55 m r0.22). Tools/analyze/contact_analyzer.py has no zero-damage flag.
 2. Same root as 1 plus ScenarioCatalog/TimelineInputSource (no approach rows; effigy leg capsule r0.55 at y0.15–0.45 is what a gripHeight-0.9 low swing reaches at 1.7 m).
 3. Scripts/UI/Animation/PlayerAnimationDriver.cs (initial state / weapon prop binding), Capture/LabSceneRoot.cs TryWireLate (weapon equip happens after the first frames), CombatAudioBinder.SetWeapon never called (no equip cue in any ledger).
 4. As vigil.
 5. Scripts/Player (attack acceptance vs stamina), CombatAudioBinder.OnRefused / HUD refusal presentation.
Smallest effective fix:
 1. In HitDetection, a contact whose band scale is 0 must not register the target for that instance (treat as pass-through), and when several chain segments overlap the same hurtbox in one tick take the highest-scale band. Regenerate the maul placeholder tracks so the Head segment is the sampled capsule. Add a ZERO_DAMAGE_CONTACT flag to the analyzer so this cannot pass again.
 2. Falls out of 1 (three light1 at 31/35 + light2 ×2 + heavy 70/96 would cross 255 by the heavy).
 3. Equip the scenario weapon before the first rendered frame (wire in Awake/first tick, not TryWireLate) and start the animator in the idle state.
 4. As vigil.
 5. Refuse (ui.refuse + ActionRefused) when stamina < cost, or present exhaustion when the cost drives stamina to 0 — whichever §12.3 intends; either way it must be visible.
Pass/fail: FAIL. Mean 5.78; weapon identity 3.5 < 8.7; defect 1 is P1 (a weapon's core moves do nothing in the evidence); 27 of 29 scored categories < 8.0.
```

---

```
Build/hash: Development BELLWROUGHT.exe sha256 c8b0d73dc40e (player stub, see note). Captures: QACapture git f1fe8cc (dirty), Unity 6000.3.21f1.
Scenario: player-glaive-full-kit, seed 1, CaptureStage, 1323 ticks, runner pass. Effigy aiFreeze=true.
Scores:
 1. neutral input response = 8.4
 2. movement weight = 6.5  (dodge 3.52 m = 3.35×1.05 exact)
 3. independent aim = 6.0
 4. free camera framing = 7.0
 5. hard-lock framing = 5.5
 6. arena-edge camera = 6.0
 7. weapon silhouette = 5.5  (side view: long dark shaft with a pale hooked blade — the most distinct of the three; ticks 1–58 render the vigil blade; gameplay cam: pale slab like the others)
 8. weapon identity = 5.5  (every one of the 8 hits is a shaft-band contact: 16/10.8, 19.2/13.68, 24.8/20.88, 36.8/34.56 = catalog ×0.8; Funeral Pin 45.1/59.22 = 82×0.55 / 94×0.9×0.7 — full charge, shaft band. The "longest reach / best spacing" weapon never lands a blade-band hit in its own evidence; Reaping Passage part 1 whiffs at t921 (ArtGlaiveRecover t947); dodge distance and light timing (12 ticks to contact, fastest) are correct)
 9. animation anticipation = 6.5  (0.44 s horizontal pull before the 210° sweep reads in side view n354)
10. hand/foot contact = 6.0
11. visible hit accuracy = 7.5
12. impact weight = 5.5  (as vigil; contact layer light whoosh on the heavy at t355)
13. stamina clarity = 6.5
14. guard reliability = 6.0
15. perfect-guard clarity = 5.5
16. dodge reliability = 7.0
17. Break satisfaction = 5.0  (Break peaks 174.42 at t505; never Breaks)
18. Toll usefulness = 3.5
19–24, 27, 31, 34 = N/A (as vigil block)
25. arena composition = 6.0
26. player visual quality = 5.5
28. materials/lighting = 5.0
29. VFX restraint = 7.0
30. audio information = 5.5  (glaive whoosh 160 ms light / 248 ms heavy — between sword and maul, correct; ArtGlaivePart1 thrust has no swing cue, only weapon.glaive.art)
32. UI hierarchy = 5.0
33. accessibility = 5.0
35. performance = 8.6
36. originality = 6.0
37. desire to retry = 4.5
38. finished-demo impression = 4.0
 Overall mean (29 scored) = 5.91
Five highest-impact defects:
 1. The glaive is only ever evidenced at the wrong range: player at z≤0.72 m, effigy body surface at ~1.2 m, blade band at 1.85–2.25 m → every contact is shaft (×0.8) or, for Funeral Pin, ×0.55. The catalog's numbers for this weapon appear nowhere in the fencepost evidence and the analyzer calls 16-damage Thorn Pricks "ok".
 2. Toll invisible / Art from empty ring (shared); Reaping Passage whiffs because the kit dodged 7.3 m away first, so the three-part Art — the glaive's identity move — has zero evidence.
 3. Audio contact layer (shared): light whoosh on the heavy sweep landing at t355; the Art thrust is silent apart from the 1.6 s art sting; dodge/guard silent.
 4. Wrong weapon mesh for ticks 1–58 then a pop (zoom\sheet_pop_glaive.png n59–n70 shows the shaft appearing mid-swing).
 5. Weapon/cloth same value from the gameplay camera (shared).
Evidence screenshot/timecode:
 1. 2026-09-05_f1fe8cc_player-glaive-full-kit_t01: t72 (1.20 s, n71) 16/10.8 → frames\glaive_L1_side_t0072.png, zoom\sheet_glaive.png; t355 (5.92 s, n378) 36.8/34.56 → zoom\glaive_Hcontact_n0378.png; t505 (8.42 s, n534) 45.1/59.22 → frames\glaive_C_gameplay_t0505.png; analysis.json player.pos z = 0.72 from t232 on, hurtbox body capsule a=(0,0.7,1.7) r=0.5; attacks.json glaive bands shaft 0.8 / charged shaft 0.55/0.70.
 2. timelines.txt glaive: t676 Dodge → pos −6.29 at t705, t921 ArtGlaivePart1 at z −7.19, t947 ArtGlaiveRecover, no HIT.
 3. timelines.txt glaive t342 swing_heavy, t355 impact.iron + swing_light; t921 weapon.glaive.art only.
 4. zoom\sheet_pop_glaive.png (side cam n5/30/55/59/61/64/70, un-flipped).
 5. zoom\sheet_glaive.png.
Why the player notices:
 1. The reach weapon that is supposed to reward spacing is shown doing 20 % less than the sword's numbers at the only range the lab ever tests; a player copying the lab learns the glaive is weak.
 2. The three-part Art they were promised never happens on screen.
 3–5. As vigil/maul.
Likely system/files:
 1. Scripts/Capture/ScenarioCatalog.cs PlayerFullKit (player and effigy both "center", 1.7 m apart, no spacing rows); Tools/analyze/contact_analyzer.py (no damage-vs-catalog check); CombatResolver.cs:529 band scaling (correct by data — the defect is the evidence, not the math).
 2. TimelineInputSource.FullKit row order.
 3. CombatAudioBinder.OnLanded / OnPlayerState (no ArtGlaivePart* cases).
 4. As maul defect 3.
 5. As vigil defect 4.
Smallest effective fix:
 1. Add a glaive-specific placement (player 2.0–2.2 m from the effigy centre) or a back-step row before each glaive attack cluster; add an expected-damage column to the analyzer (catalog × weapon × band) and flag deviations.
 2. Add approach rows before the Art (F1-11) and start Toll at 0 for the gain rows.
 3–5. As above.
Pass/fail: FAIL. Mean 5.91; weapon identity 5.5 < 8.7; 27 of 29 scored categories < 8.0.
```

---

```
Build/hash: Development BELLWROUGHT.exe sha256 c8b0d73dc40e (Unity player stub — identical for Development and QACapture and for commits 96a0404/aa04f26/f1fe8cc/fd1030c; code-carrying DLLs differ per profile; every build/capture record is dirty:true). Scored captures: QACapture f1fe8cc; gate re-run fd1030c (vigil only, identical hit table).
Scenario: COMBINED — player-vigil-full-kit / player-maul-full-kit / player-glaive-full-kit (seed 1, CaptureStage, frozen Practice Effigy) + PERFORMANCE.md soak (aa04f26) + TestResults EditMode 20260905-162324 (220/220) and PlayMode 20260905-162352 (70/71, FrameDumperTests ignored in batchmode).
Scores:
 1. neutral input response = 8.4
 2. movement weight = 6.5
 3. independent aim = 6.0
 4. free camera framing = 7.0
 5. hard-lock framing = 5.5
 6. arena-edge camera = 6.0
 7. weapon silhouette = 5.5
 8. weapon identity = 5.3  (Vigil 7.0 · Maul 3.5 · Glaive 5.5. What IS different and verified: wind-up/contact ticks 15/22/12 (light) and 34/46/35 (heavy); dodge travel 3.35/3.13/3.52 m; whoosh lengths 110/190/160 ms light, 170/295/248 ms heavy; break multipliers 1.0/1.32/0.9 in the numbers. What is NOT: hit-stop and camera trauma are identical per class for all three (0.05/0.20 light, 0.09/0.38 heavy, 0.11 charged, 0.14/0.60 Art) — a 31-damage maul light and a 22-damage sword light are presented identically; impact samples are all exactly 0.450 s at −6 dBFS peak regardless of weapon or severity; from the gameplay camera all three weapons read as the same pale slab; the Maul does nothing with its three biggest normal moves; the Glaive never reaches blade range; 2 of 3 Arts whiff; guard counter, dodge attack, utility never touch the effigy in any kit.)
 9. animation anticipation = 6.5
10. hand/foot contact = 6.0
11. visible hit accuracy = 7.5
12. impact weight = 5.5
13. stamina clarity = 6.5
14. guard reliability = 6.0
15. perfect-guard clarity = 5.5
16. dodge reliability = 7.0
17. Break satisfaction = 5.5
18. Toll usefulness = 3.5
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (no projectiles at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6.0
26. player visual quality = 5.5
27. boss visual quality = N/A (no boss at Fencepost 1)
28. materials/lighting = 5.0
29. VFX restraint = 7.0
30. audio information = 5.5  (Library: 10 surface families ×3 variants, per-weapon swing/miss/guard/perfect/utility/art/equip, Toll steps, undeflectable pulse, 48 kHz 16-bit, jitter authored — a complete vocabulary. Ledger: every landed hit = whoosh (state) + impact + whoosh again (HitLanded "body layer"); heavy landings get the LIGHT whoosh (t354 vigil, t366 maul, t355 glaive) because the branch is InterruptClass ≥ Heavy and heavies are Medium; dodge (t613/676), guard (t768/798), charge-ready (t437 VFX only), vigil timeout cut (t981) and glaive Art thrust (t921) are silent; equip cue never fires; Toll cues never fire; zero-damage maul contacts sound like full hits. WAV facts: swing_light peaks at 26–55 ms, impacts at <4 ms (good transients); every family normalised to −6.0 dBFS with gain offsets of only −3…+1 dB, so a light tap and the Art land at nearly the same loudness; impact tails 0.10–0.45 s by surface (wax 0.11 s, iron 0.28 s, stone 0.45 s) which does carry surface information. Not heard in context.)
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 5.0
33. accessibility = 5.0  (AccessibilitySettings has 20 fields; wired at runtime: reducedFlash and reducedEffects (VfxPoolService), highContrastPlayerOutline (HighContrastOutlineHook), uiScale (UiScaleApplier), captions (CaptionLine), shake scale API, rumble API. Zero consumers: reducedMotion, highContrastFloorCues, projectileEdgeEnhancement, colorVisionPreset, toggleGuard, toggleHardLock, perfectGuardTrainer. No settings screen exists in the build; nothing accessibility-related appears in any capture; the undeflectable pulse never plays because the effigy never attacks. The HUD as shipped: 9 px stamina bar, 6 px Break bar, bone weapon on bone cloth — would fail a contrast pass without any preset.)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8.6  (1.24 ms median / 3.48 ms P95 / main 1.08 / GPU 0.48 / GC 0 over 36000 ticks, 0 errors 0 exceptions; one high-end GPU, one effigy, QACapture profile not Release; no min-spec, no 1440p. The numbers are real and far under target; the coverage is thin.)
36. originality = 6.0  (In data: the Toll economy, three-band glaive contact, Answering Cut auto-deflect, Funeral Drop outer ring — original ideas. On screen: a grey mannequin, a grey bullet-shaped dummy, concentric rings, beige bars — nothing a viewer could attribute to BELLWROUGHT.)
37. desire to retry = 4.5  (The lab as evidenced has no stakes: the effigy never swings, cannot die, refills itself, the player cannot be hurt, there is no lock marker, no Toll feedback, and a human cannot reach the lab from the Development build's title (Title.unity not in build; route only via -bw-scenario).)
38. finished-demo impression = 4.0  (Greybox everything, "Development Build" watermark, first second shows the wrong weapon and a crouch, the heaviest weapon whiffs through its target, two of five review cameras are upside down.)
 Overall mean (29 scored) = 5.92  · min scored category 3.5 (Toll)
Five highest-impact defects (ranked by player harm):
 1. Grave Maul haft band consumes the once-per-target hit → Low Toll ×3, Burial Stroke and Deadfall deal 0/0 with full impact presentation (P1). Also inverts the Break identity (Vigil Breaks, Maul never does).
 2. Toll ring never moves; Weapon Art fires from an empty ring; no Toll gain exists in any capture; Toll cues never fire (P1). Root: SetPools writes resources without events; HUD and ledger are event-only.
 3. Audio contact layer: swing whoosh doubled per hit, light whoosh on heavy landings, silent dodge/guard/charge-ready/Art cuts; zero-damage contacts sound like hits (P2).
 4. HUD: player health and target health fuse into one 5-segment strip; no hard-lock marker; target framed under the HUD; Toll ring reads as a dark square with notches (P2).
 5. Weapon read from the gameplay camera: bone blade on bone cloth, three weapons look alike; wrong weapon mesh + stand→lunge→crouch animator pop for the first ~58 ticks of every kit; identical hit-stop/impulse per class across weapons (P2).
Evidence screenshot/timecode: (capture id · camera · tick · time · extracted path)
 1. player-maul-full-kit_t01 · gameplay/hitbox · t82 1.37 s, t145 2.42 s, t230 3.83 s, t366 6.10 s, t526 8.77 s · frames\maul_L1_*_t0082.png, zoom\maul_Hcontact_n0385.png, frames\maul_C_gameplay_t0526.png; analysis.json activeHitboxes radius 0.06 only at every maul contact tick; hitTable rows 1,2,4,6,7 = 0/0 verdict "ok". Break: timelines.txt maul BREAK max 110.88 / 237.60, boss state never Stagger; vigil t512 Stagger.
 2. all three kits · gameplay · t10–t921 · frames\vigil_HUD_t0075.png (ring empty), frames\vigil_artcue_n0957.png (Art at 15.35 s, ring empty), frames\maul_artleap_n0982.png; analysis.json player.toll = 0 for every frame of all three kits; no toll.* or *.equip cue in any ledger.
 3. timelines.txt: vigil t60/t75, t344/t354; maul t354/t366; glaive t342/t355 (heavy landing = swing_light); t613/t676/t768/t798 no audio; t437/t447/t435 ChargedCue VFX without audio; t981 vigil ArtVigilTimeoutCut no audio.
 4. player-vigil-full-kit_t01 · gameplay · t75 1.25 s · frames\vigil_HUD_t0075.png (y≈103 bright runs 95→515 and 505→1410 touch); t921–1029 · frames\vigil_artcue_n0957.png (effigy head at y≈85–110 under the target bar); t1150–1213 hard-lock · frames\vigil_hardlock_n1186.png (no marker, no reframe).
 5. zoom\sheet_vigil.png / sheet_maul.png / sheet_glaive.png (gameplay cam 1.5×); zoom\sheet_side_weapons.png (side cam, un-flipped, neutral and heavy wind-up); zoom\sheet_pop_maul.png and sheet_pop_glaive.png (side n5–n70: vigil blade until n≈58, crouch at n55 with sim at rest). Hit-stop/impulse: attacks.json hitStop/impulse identical per class across weapons; ledger HITSTOPREQ 0.05/0.09/0.11/0.14 and CAMREQ 0.2/0.38/0.6 identical across kits.
Why the player notices:
 1. The big weapon's big hits do nothing while the game insists they landed. Nothing else in the lab will be believed after that.
 2. The Toll meter is the game's promise ("do it right, earn the Art"); a meter that never moves and an Art that fires from nothing teaches the player the meter is fake.
 3. Sound is the weight channel a player cannot look away from; doubled whooshes and a lighter sound on the heavier hit read as a bug even if nobody can name it.
 4. Two bars that look like one bar means the player will misread their own health in the first fight that matters.
 5. If the sword, maul and glaive look the same from the only camera the player has, the three-weapon promise is not on screen.
Likely system/files:
 1. Scripts/Combat/HitShapeSynthesizer.cs; Scripts/Combat/HitDetection.cs; Scripts/Combat/CombatResolver.cs:529/538; Data/Weapons/attacks.json (maul haft=0); Tools/analyze/contact_analyzer.py (no zero-damage / expected-damage flag).
 2. Scripts/Player/PlayerResources.cs:360; Scripts/UI/Hud/HudModel.cs:181; Scripts/Capture/AnalysisWriter.cs:116; Scripts/Capture/ScenarioCatalog.cs:122.
 3. Scripts/UI/Audio/CombatAudioBinder.cs OnLanded/OnPlayerState; Tools/audio/synth_sfx.py manifest (no charge-ready cue).
 4. Scripts/UI/Editor/HudPrefabGenerator.cs:58/91; Camera/CameraModeService.cs (HardLocked has no presenter); Camera target-group framing vs HUD safe area.
 5. Art/Generated player materials (Bone on Bone); Scripts/UI/Animation/PlayerAnimationDriver.cs + Capture/LabSceneRoot.cs TryWireLate (late equip); attacks.json hitStop/impulse (per class, not per weapon).
Smallest effective fix:
 1. Zero-scale band contacts do not lock the target; prefer the highest-scale overlapping segment per tick; regenerate maul tracks so the Head capsule is sampled; add ZERO_DAMAGE_CONTACT and expected-damage checks to the analyzer.
 2. SetPools publishes the three *Changed events with a Reset source (or HUD/ledger sample on bind); run the kits from Toll 0 with one Art row at 100.
 3. Contact "body" family per weapon weight instead of reusing the whoosh; branch on ImpulseCategory; add state cases for Dodge/GuardEnter/charge-ready/Art cuts; add one charge-ready cue.
 4. 24 px vertical separation between the two bars (or shorten the target bar to 700 px); a lock marker bound to CameraModeService.HardLocked; keep the target group ≥ 60 px below the HUD row.
 5. Blade to the dark-metal value; equip before the first rendered frame and start the animator in idle; give the maul light a heavier hit-stop/impulse than the sword light inside the §24.8 caps (data change, not extra shake).
Pass/fail: FAIL against 28.2 on every axis — mean 5.92 < 8.8; 27 of 29 scored categories < 8.0 (only 1 and 35 are ≥ 8.0, and neither reaches 8.8); named categories input 8.4, camera 7.0/5.5, visible hit accuracy 7.5, weapon identity 5.3, animation 6.5, audio 5.5, finished-demo 4.0 all < 8.8; weapon identity 7.0 / 3.5 / 5.5 all < 8.7; two P1 defects open; placeholder materials everywhere (first-pass, expected at F1, still a listed gate); no live keyboard/mouse route was available to me; controller route not run.
```

---

## Evidence-honesty audit of `Docs/GOALS.md` Fencepost 1 (requested by the lead)

1. **"|T_hit − T_vis| = 0 ticks, contactPass true" is circular.** `AnalysisWriter.cs` lines 4–5 and 217: visibleContact is written *at the HitContact tick with method "simContact"* — T_vis is the simulation's own contact tick, so the delta is 0 by construction. `summary.contactToOutcome.count = 0` in all three files: nothing was measured. The comment itself says this stands "until the render-socket probe replaces simContact". The GOALS row presents it as "contact-to-outcome latency within BALANCE.md limits for all three weapons". No pixel or socket-space probe exists yet. Not staged, but not proof of visible contact either.
2. **Two of five review cameras are upside down.** `side` and `front34` render the floor at the top of frame with both figures hanging into a black void (every frame; e.g. `cap_player-vigil-full-kit_side_t01.mp4` t75). `root` and `hitbox` are top-down, so the same vertical flip shows as a north/south mirror (effigy drawn south of the player while the sim has it at +1.7 m north). Cause: `FrameDumper.cs:57` applies one `_flip = SystemInfo.graphicsUVStartsAtTop` to both the ScreenCapture path (gameplay, upright) and the camera-RenderTexture path (review cams). Nobody who signed the GOALS row looked at these strips. `CAPTURE_INDEX.md` carries no knownIssue.
3. **"8 hits" for the Maul counts five contacts that did nothing.** The analyzer has no damage check; a weapon dealing 0 for its heavy passes "contactPass".
4. **exeSha12 is not a build identifier** (see header), and every record is dirty:true — the captures cannot be tied to a committed code state. The PERFORMANCE.md row is on aa04f26, not the fd1030c build named in the gate summary.
5. **"each 1323 ticks"** — vigil t01 in the cited folder ran 1316 ticks and exited 20 (scenario-timeout); t02 and the fd1030c re-run are the 1323-tick passes. The index lists t01 with no knownIssue.
6. **Kits drift (F1-11, admitted)** — in all three kits nothing lands after tick 512/526/505 except the Maul Art; guard counter, perfect guard, dodge attack, utility, and two of three Arts have no capture evidence. The Toll = 100 start makes every Toll-gain rule unobservable (already at cap).
7. **Hit shapes are synthesized placeholders (F1-08, admitted)** — but the ledger does not say that the placeholder makes the Maul's three biggest normal attacks deal zero against the effigy in the very capture cited as proof. F1-08's exit criterion should add "every kit attack deals its catalog damage in the kit capture".
8. **Test evidence is sound**: EditMode 220/220, PlayMode 70/71 (+1 ignored: FrameDumperTests in batchmode). Determinism replay hashes pass. These are code-review-grade evidence and do not substitute for captures, per the fencepost's own text.
9. **A human cannot reach the lab in the Development build**: `Title.unity` is not in the build ("[Scene] … not in this build; entering Title without a content scene"); the lab is reached only via `-bw-scenario`. "Runnable Windows x64 player" is true; "playable" is not yet.
10. **What I could not verify**: audio in context (silent captures), device/controller latency, any human guard/perfect-guard timing, arena-edge camera, aim decoupling, the 106 animator states beyond the ones the kits touch, and whether the hit-stop freeze frames are visually clean (camera impulse and VFX keep changing pixels during the freeze, so a duplicate-frame probe cannot isolate them; the frame-count arithmetic 3/5/7/8 frames per class matches exactly).
