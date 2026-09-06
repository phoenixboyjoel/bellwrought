# BELLWROUGHT — Critic 2 report — Fencepost 1 (Combat Laboratory)

Critic: 2 (fresh adversarial; did not implement anything scored). Lead focus: camera framing, arena composition, player/weapon visual quality, materials/lighting, VFX restraint, UI hierarchy, weapon silhouette (categories 4-8, 25-29, 32). All 38 categories scored where evidence exists.

Method: frame-stepped the gameplay, side, front34 and hitbox mp4s (frame index = tick − 1, verified by the HUD stamina change at frame 59 = tick 60 and the boss-bar change at frame 74 = hit tick 75; glaive frame 71 = hit tick 72). About 75 full-resolution gameplay frames per weapon were extracted and inspected at 1x and 2-4x; pixel measurements (luminance, phase-correlation camera shift, centroids, capsule distances) were made on the extracted PNGs. Extracted frames and contact sheets live under the scratch folder `...\scratchpad\critics\c2\` (subfolders `vigil_gp`, `maul_gp`, `glaive_gp`, `*_side`, `*_front34`, `*_hitbox`, `vigil_imp`, `vigil_brk`, `sheets`). No repository file was modified.

What I did NOT verify: audio (the mp4s carry no audio stream — event logs only); any live keyboard/mouse or controller session (the Development build boots to an empty Title with no route into the lab); the exact dodge i-frame window at tick precision (the analysis logs the player block sparsely); every one of the 1323 ticks (I sampled attack, contact, recovery, dodge, guard, utility, Art, phial and lock ticks plus the full first 140 frames); the effigy under attack (aiFreeze in every capture, so guard / perfect guard / boss fairness are unexercised).

Build-identity caveat (applies to every block): `Get-FileHash` of `Builds\Development\BELLWROUGHT.exe` = **C8B0D73DC40E**. This hash is the Unity player stub and is byte-identical for the Development and QACapture builds and for the aa04f26, f1fe8cc and fd1030c records; the Managed DLLs differ (Development `Bellwrought.Combat.dll` df3f373d27f0 vs QACapture 97e7d01374e8). The exe sha256 therefore does not identify a build; the git hash + `Builds\<profile>\<git7>.json` + DLL hashes do. Captures scored: QACapture **f1fe8cc** (dirty) session `Q:\PFS-Media\artifacts\BELLW\qa-captures\combatlab\2026-09-05_f1fe8cc_qacapture\` (vigil t01 = 1316 ticks, exit 20 scenario-timeout, not the 1323 GOALS.md states; maul/glaive t01 and vigil t02 = 1323, exit 0); the fd1030c vigil session was checked for parity (identical HUD/camera/effigy; scores unchanged).

## Evidence index (cited as [E#] below; tick → seconds = tick/60)

- **E1** Practice Effigy material = URP package default `Lit.mat` (GUID 31321ba15b8f8eb4c954353edc038b1d, `Library\PackageCache\com.unity.render-pipelines.universal@8aa8d736cba6\Runtime\Materials\Lit.mat`), shared by all six primitives in `Assets\Bellwrought\Prefabs\Bosses\PracticeEffigy.prefab` (generator `Scripts\Bosses\Editor\PracticeEffigyGenerator.cs` lines 87-92 never assigns a material). Visible in every gameplay frame, e.g. vigil t01 gameplay tick 30 (0.50 s) `vigil_gp\vg_t0030.png`.
- **E2** No outline exists: `Assets\Bellwrought\Settings\PC_Renderer.asset` has one renderer feature (ScreenSpaceAmbientOcclusion); the D-016 full-screen depth/normal edge pass is absent. Visible: `sheets\zoom_v30.png` (4x, tick 30): iron limbs and feet merge with the floor; measured floor Y 0.028-0.036 lit / 0.010 in pillar shadow, player cloth/mask Y ≈ 0.55 (pale masses 15:1 fine; dark masses ≈ floor).
- **E3** HUD row collision (`Scripts\UI\Editor\HudPrefabGenerator.cs`): Player group anchored at −96 with HealthBack at 0 → rows 96-110, x 96-516; Target group at −56 with TargetHealthBack at −40 → rows 96-112, x 510-1410. Same row, 6 px overlap: the 420 px player bar and the 900 px target bar read as one 1314 px bar (bone on both). BreakPanel at −62 → rows 118-124, the stamina row (116-125). Visible vigil gameplay tick 75 (1.25 s) `vigil_gp\vg_t0075.png`; sheet `sheets\vg_A.png`.
- **E4** Placeholder UI: weapon icon = plain white sprite square; "Toll ring" = white square with Radial360 fill (a dark square with four ember notches); LegacyRuntime (Arial-class) font because "TMP Essential Resources are not imported" (generator header); `Development Build` watermark. Tick 30 frame.
- **E5** Free camera parks the target under the HUD: vigil gameplay ticks 780 (13.00 s) through 1150 (19.17 s): effigy topmost pixel row = 112, i.e. inside the target-bar rows 96-112 and 42 px under the "Practice Effigy" label; the player sits at (1010,798) = 26 % from the bottom / 53 % from the left. Same in maul 785-950 and glaive 705-950. A bare 1×3×1 grey pillar cube enters the top-right of frame from tick 705 (11.75 s) in all three runs. Sheets `sheets\vg_D.png`, `vg_E.png`, `mg_D.png`, `gg_D.png`, `gg_E.png`.
- **E6** Hard lock (vigil, press at 1137 = 18.95 s, release at 1200 = 20.00 s): effigy centroid (579,249) → (663,275) by 1200, player (1010,798) → (1099,840); effigy pixel area +37 % (≈17 % zoom-in); after release the camera settles at effigy (613,262), not the pre-lock (579,249). Target top row stays at 112 (under the HUD) throughout the lock. No lock marker of any kind appears in the gameplay view (`vigil_gp\vg_t1150.png`, `vg_t1170.png`).
- **E7** Weapon read at contact from the gameplay camera: vigil tick 75 (1.25 s) `sheets\zoom_v75.png` — the blade is not visible at the contact tick (pointing away from the camera behind the hand); contact is signalled only by a white square on the effigy; vigil tick 354 (5.90 s) `zoom_v354.png` — heavy contact, blade reads as a small dark block above the hand. Maul tick 177 (2.95 s) `zoom_m177.png` — the black stone head reads only through its brass fragments; tick 82 (1.37 s) — head under the base VFX square. Glaive tick 72 (1.20 s) `zoom_g72.png` — shaft reads as a thin stick; crescent and thorn hook are unreadable. No weapon trail exists (VfxKind list in `Scripts\UI\Editor\VfxPrefabGenerator.cs` has no trail; A5 §6.1 requires light/heavy trails). Side review at 2x: `sheets\zs_all.png`.
- **E8** Phantom hits (maul t01, analysis hit table): ticks 82 (1.37 s), 145 (2.42 s), 230 (3.83 s) target `practice_effigy/leg`, health 0 / break 0; tick 366 (6.10 s) heavy on `body` 0/0; tick 526 (8.77 s) charged heavy on `body` 0/0. Each fires ContactLight VFX, hit-stop, camera trauma 0.2/0.38, `impact.stone`/`impact.iron` plus a swing cue (audioEvents at 82/366/526). Cause: `Data\Weapons\attacks.json` maul bands `haft: 0, haftBreak: 0`; the effigy body surface is 1.2 m from the player (effigy at z 1.7, r 0.5) so the 1.55 m maul's haft segment resolves the contact. Five of the maul's eight "hits" do nothing while presenting as full hits. Gameplay `maul_gp\mg_t0082.png`, `mg_t0366.png`, `mg_t0526.png`.
- **E9** Dropped inputs (maul t01): light press at 257-260 (4.28 s) never becomes Light3 — `maul.light2.comboStart` 0.56 s opens at tick 271 (Light2 began 237) while `bufferLightTicks` 12 expires the press at 269; no Light3 state anywhere in the maul log (the vigil and glaive chains reach Light3 at 257). Dodge press at 613-616 (10.22 s) during ChargedRelease recovery: the dodge cancel window (0.6-1.55 s) closed at 606, Locomotion resumes 625, `dodgeBufferSeconds` 0.16 (10 ticks) expires at 623 → no Dodge state until the second press at 676.
- **E10** The hit-shape overlay and the analysis hitbox log are static start poses, not the swept shape: `Scripts\Combat\HitDetection.cs` `OpenWindow` publishes `HitboxActivated` with `track.TryGetLocal(def.ActiveStartTick(w) ...)`; the logged `activeHitboxes` capsule is identical at ticks 73 and 75 (vigil) and its axis is 1.30 m from the body hurtbox axis at the hit tick (radii sum 0.59) — no overlap; maul 82: 1.33 m; maul 366: 0.80 m; glaive 355: 1.01 m; only glaive 72 overlaps. Hitbox camera ticks 75/82/366/72 `sheets\zh_all.png` (red capsule nowhere near the cyan hurtboxes at the registered hit). `Scripts\Capture\AnalysisWriter.cs` header: `visibleContact` is written at the HitContact tick with method `simContact`, so the "|T_hit − T_vis| = 0 ticks" claim is tautological (analysis.json summary `hitsWithContact: 0`).
- **E11** All four review cameras are captured upside-down (effigy crown down, player feet up, sky band at the bottom): `sheets\v_side.png`, `v_f34.png`, `m_side.png`, `g_f34.png`, `zs_all.png`; also the strips shipped in the session folder. `Scripts\Capture\FrameDumper.cs` applies one row-flip rule (`graphicsUVStartsAtTop`) to both the ScreenCapture path (gameplay, upright) and the RenderTexture path (review cameras).
- **E12** Camera impulse: the floor region (x 1300-1900, y 300-900) is pixel-identical (mean abs diff 0.002, phase shift 0,0) at every sampled tick 352-370 across the vigil heavy contact at 354 (admitted trauma 0.38). `CameraImpulseBudget.MaxDisplacementMetres` = 0.10 m (≈8 px at trauma 1.0), so even the design maximum is sub-legible, and the admitted 0.038 m does not appear at all. Maul Funeral Drop 960 (trauma 0.6): the floor motion measured from 960 on is the follow-cam tracking the 2.2 m leap, not an impulse.
- **E13** Hit-stop is visible: player-crop frame diffs 13.1/13.7 at ticks 72-73 → 4.7/2.9/2.1 at 75-77 → 8.5 at 79 (≈3 ticks of near-freeze for hitStop 0.05 s).
- **E14** Break (vigil t01): effigy state Stagger from tick 512 (8.53 s, break 255), RiposteWindow 548-692; BreakBurst VFX event logged at 512; first burst pixels near the effigy at ~532-536 (0.35-0.40 s late), brass ring and StaggerFocus zoom begin at 538 (8.97 s). No effigy pose change of any kind (prefab has no Animator; primitives). `sheets\break_full.png` (511/514/516/520/526/545), `break_vigil.png`.
- **E15** Toll: the scenario sets `player.toll = 100` (`ScenarioRunner.cs:285 SetPools`) and the Art fires at 921 (`PlayerResources.CanAffordArt` requires full Toll), but the Toll ring pixels equal the Back colour (36,29,26) at ticks 30, 480, 921, 945 and 1055, and the analysis logs toll 0 for the whole run — the HUD and the ledger never received the value (no TollChanged from SetPools). At 1000 (16.67 s) the ring shows the bone Art glyph over an empty ring (`vigil_gp\vg_t1000.png`).
- **E16** VFX: contact effects are default particle billboards (white squares; generator comment "Placeholder art: primitives + default particle billboards") `zoom_v75.png`; the charged cue and Art rings render as ~120° arcs because the line z-fights the floor top at y = 0 (`sheets\zoomvfx.png`: vigil 480 / 8.00 s; maul 960 / 16.00 s and 966 / 16.10 s); the Funeral Drop landing ring and sparks are centred ≈0.7 m south-east of the landed feet (maul 960/966).
- **E17** Audio events: `Scripts\UI\Audio\CombatAudioBinder.cs` `OnLanded` re-plays `SwingLightByWeapon`/`SwingHeavyByWeapon` at HitLanded as the "heaviness layer"; the vigil heavy contact at 354 (5.90 s) logs `weapon.vigil.swing_light` + `impact.iron` (InterruptClass Medium < Heavy); every light contact logs swing_light twice (attack start and contact). The mp4s have no audio stream (ffprobe), so none of this was heard.
- **E18** Two hard-edged black pillar-shadow polygons lie on the floor in every gameplay frame (top-right and left; key 42° over 3 m pillars) `vigil_gp\vg_t0030.png`.
- **E19** Values: HUD bone Y 0.60; effigy body Y 0.13, crown 0.20; floor lit 0.03 (design 0.10 sRGB → the "black floor" trap A5 §1.2 lifted the Courtyard out of).
- **E20** Anticipation sheets `sheets\ant_vigil.png` (ticks 68/158/270/340/430), `ant_maul.png` (70/172/345/430/950), `ant_glaive.png` (66/155/270/340/430): light-1/2/3 wind-ups differ in arm height and blade side; heavy wind-up (340) and charge hold (430) are near-identical to each other and to the guard/idle stance from the gameplay camera (the weapon is hidden behind the torso/mantle); the maul charge (430, maul on the shoulder) is the one heavy wind-up that reads.
- **E21** Stamina bar updates at frame 59 = tick 60 (same tick as the attack), 380×9 px, sharing its row with the Break bar [E3]; exhausted colour exists (maul tick 345, stamina 8.5).
- **E22** Dodge: vigil 613 → z 0.72 → −2.63 (3.35 m = `dodgeTravelMetres`), maul 676 → 3.13 m (0.94×), glaive 613 → 3.52 m; iFrames sampled true at 630, 690, 692 only (sparse log; the 0.17-0.39 s window is not verifiable at tick precision); no DodgeDust VFX event at 613/676 in any run (VFX log: contacts, ChargedCue, Break, ArtCue, PhialHeal only).
- **E23** Arena (lab): 28 m disc, 2 m rings and 30° radials (`LabSceneBuilder.cs`), flat 0.42-grey wall/pillar cubes; north = effigy up-left ✓.
- **E24** Performance: `Docs\PERFORMANCE.md` soak aa04f26: frame median 1.24 ms, P95 3.48 ms, GC 0 (RTX 4070 Ti SUPER; lab content only; no 1440p; no min-spec).
- **E25** `[QA] no IPracticeScenario wired: actors keep their scene placement` (every player.log); scenario placement not applied (scene placement happens to match).
- **E26** Whiffed kit: dodge attack (705), utility (858) and Weapon Art (921) produce no hit event for vigil and glaive (player 5.5-7.3 m south after two backsteps); only the maul's Funeral Drop connects (960, 104 dmg). The dodge attack, utility and Art of the Vigil and Glaive therefore have no contact evidence.
- **E27** Tests: EditMode 220/220 (`TestResults\EditMode\20260905-162324.xml`), PlayMode 70/70 + 1 ignored (`PlayMode\20260905-162352.xml`).
- **E28** Player mantle: a rigid pale slab from every angle (`zoom_v30.png`, `zoom_m177.png`); mask reads as a smooth pale capsule; feet are dark boxes on a dark floor.

---

```text
Build/hash: Development git fd1030c (dirty) — exe sha256 C8B0D73DC40E (non-discriminating, see caveat) — captures QACapture f1fe8cc, exe c8b0d73dc40e, Combat.dll 97e7d01374e8
Scenario: player-vigil-full-kit, seed 1 (2026-09-05_f1fe8cc_player-vigil-full-kit_t01; t02 and fd1030c t01 checked for parity)
Scores:
1. neutral input response = 8 (every scripted press changes state on its press tick: light 60→Light1 60, dodge 613→Dodge 613, guard 768→GuardEnter 768; scripted input only, no live route [E25][E26])
2. movement weight = N/A (no locomotion input in any Fencepost 1 capture)
3. independent aim = N/A (aim vector constant north; never diverges from facing in any capture)
4. free camera framing = 6 (target parked under the HUD from 780 to 1150, bare pillar cube in frame from 705 [E5])
5. hard-lock framing = 5 (≈90 px pan and ≈17 % zoom over 1 s, target stays under the HUD, no lock marker, no return to the pre-lock pose [E6])
6. arena-edge camera = N/A (no capture at any arena edge; C0..C5 positions not captured)
7. weapon silhouette = 5 (blade invisible at both contact ticks 75 and 354; readable only mid-swing at 72; no trail [E7])
8. weapon identity = 7 (Vigil reads as the measured sword: 3-hit chain, heavy, charged Break at 512, stance→timeout cut at 921-981 distinct; but Art/utility/dodge-attack have no contact evidence [E26] and the blade never shows at contact [E7])
9. animation anticipation = 6 (light 1/2/3 wind-ups distinct; heavy wind-up and charge hold indistinguishable from idle/guard at the gameplay camera [E20])
10. hand/foot contact = 7 (feet planted and hands on the grip in every sampled side frame [E7 side]; no locomotion to test sliding; review cameras are upside-down [E11])
11. visible hit accuracy = 5 (contact shown only by a white square; the overlay/log capsule is a static start pose 1.3 m from the hurtbox; T_vis = simContact [E10])
12. impact weight = 6 (hit-stop visible [E13]; camera impulse produces 0 px [E12]; contact = white squares; Break presentation 0.35-0.43 s late [E14])
13. stamina clarity = 7 (same-tick update, thin bar sharing its row with the Break bar [E21][E3])
14. guard reliability = N/A (no incoming attack in any capture; effigy Dormant/aiFreeze)
15. perfect-guard clarity = N/A (same)
16. dodge reliability = 6 (distance correct, i-frames only sampled, no DodgeDust, nothing to dodge [E22])
17. Break satisfaction = 4 (Break at 512 shows as a HUD bar change, a 0.4 s-late spark trickle, a late brass ring and a camera zoom; the effigy itself does nothing [E14])
18. Toll usefulness = 3 (ring empty at Toll 100; Art fires from an empty ring; glyph over empty ring at 1000 [E15])
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6 (rings/radials/north correct [E23]; floor Y 0.03 in the black-floor trap [E19]; two black pillar-shadow polygons [E18]; bare pillar cube in frame [E5])
26. player visual quality = 5 (two-tone read holds for pale masses; iron limbs/feet vanish without an outline [E2]; rigid slab mantle [E28])
27. boss visual quality = N/A (not in scope at Fencepost 1; note the effigy is six primitives on the default material [E1])
28. materials/lighting = 4 (URP default Lit on the effigy = 28.2 gate violation [E1]; no outline pass [E2]; flat lab materials; hard black pillar shadows [E18]; rim light not perceptible on the player)
29. VFX restraint = 6 (nothing masks the animation, no full-screen flash; but default white-square billboards and z-fought arc rings [E16])
30. audio information = N/A (captures carry no audio stream; event log only — see defect: swing cue re-fired at contact, light swing on heavy contact [E17])
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 4 (player bar and target bar share one row and abut; Break bar on the stamina row; placeholder square icon; square "ring"; legacy font [E3][E4])
33. accessibility = N/A (no accessibility variant captured; note the high-contrast player outline cannot exist yet [E2])
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8 (soak far inside budget on a 4070 Ti SUPER; lab content only, no 1440p, no min-spec [E24])
36. originality = 6 (bell mask / cloth shoulder / mantle concept is original; on screen it still reads as a grey-box Unity prototype [E1][E4])
37. desire to retry = N/A (not in scope at Fencepost 1)
38. finished-demo impression = 3 (default material, white-square particles, primitive effigy, legacy font, placeholder icons, watermark, bare cubes [E1][E4][E16][E5])
Overall mean over scored categories = 5.57 (21 scored)
Five highest-impact defects:
1. The blade is not visible at the moment of contact and no trail exists; the player sees a white square appear on the effigy, not a sword landing (cat 7/11). [E7]
2. The HUD collides with itself: player health and target health form one continuous bone bar across the top; Break bar sits on the stamina row (cat 32/13). [E3]
3. No outline pass and a default-material effigy: the player's iron limbs and feet vanish into a Y 0.03 floor; the target is an untextured primitive stack (cat 26/28; 28.2 "no placeholder/default material" fails). [E1][E2]
4. After two backsteps the free camera parks the effigy under the HUD (top row 112 inside the 96-112 bar) and hard lock does not reframe it; a bare pillar cube enters frame (cat 4/5/25). [E5][E6]
5. Toll and Break presentation are wrong: the Toll ring shows empty at Toll 100 and the Art fires from an empty ring; the Break at 512 has no effigy reaction, the burst arrives 0.35-0.43 s late, and the 0.38 impulse moves the camera 0 px (cat 18/17/12). [E15][E14][E12]
Evidence screenshot/timecode:
1. 2026-09-05_f1fe8cc_player-vigil-full-kit_t01 gameplay tick 75 / 1.25 s and tick 354 / 5.90 s — sheets\zoom_v75.png, sheets\zoom_v354.png, vigil_gp\vg_t0072.png (mid-swing), sheets\zs_all.png (side, upside-down as shipped)
2. same capture gameplay tick 75 / 1.25 s — vigil_gp\vg_t0075.png (rows 96-112, x 96-1410), sheets\vg_A.png; generator lines in HudPrefabGenerator.cs
3. same capture gameplay tick 30 / 0.50 s — vigil_gp\vg_t0030.png, sheets\zoom_v30.png; PracticeEffigy.prefab material GUID; PC_Renderer.asset feature list
4. same capture gameplay ticks 780 / 13.00 s, 1055 / 17.58 s, 1150 / 19.17 s, 1200 / 20.00 s — sheets\vg_D.png, sheets\vg_E.png, vigil_gp\vg_t0780.png, vg_t1150.png, vg_t1200.png (centroid table in E6)
5. same capture gameplay ticks 921 / 15.35 s, 945 / 15.75 s, 1000 / 16.67 s (Toll ring pixels), 512 / 8.53 s through 545 / 9.08 s — sheets\break_full.png, sheets\break_vigil.png, vigil_imp\vi_t0355..0366.png (floor pixel-identical)
Why the player notices:
1. Every light hit lands as "a square appeared over there"; the sword is a smear in wind-up and gone at impact, so timing the next press is done by the HUD, not the weapon.
2. The first read of the screen is one long bar with the target's name over it; which end is mine is learned, not seen, and the Break bar looks like stamina damage.
3. The character is a pale mask and cape floating over a black floor; the feet — the spec's weight cue — are not there; the thing being hit looks like an untextured capsule stack.
4. For a third of the session the target sits behind the name/bar and a grey box hangs in the corner; pressing lock changes almost nothing and leaves no marker.
5. The Art works with an empty ring, so the ring means nothing; the Break reads as "the bar changed" and then, half a second later, a zoom and some squares — the effigy never flinches, so the 2.4 s punish window is invisible.
Likely system/files:
1. Weapon attachment/pose (Tools\blender\player clips: unfinished_vigil_light_01/heavy contact frames), missing trail VfxKind — Assets\Bellwrought\Scripts\UI\Editor\VfxPrefabGenerator.cs, Scripts\UI\VFX\CombatVfxBinder.cs
2. Assets\Bellwrought\Scripts\UI\Editor\HudPrefabGenerator.cs (Player group −96/0; Target group −56/−40; BreakPanel −62)
3. Assets\Bellwrought\Scripts\Bosses\Editor\PracticeEffigyGenerator.cs (AddPrimitive assigns no material), Assets\Bellwrought\Settings\PC_Renderer.asset (no edge pass), D-016
4. Assets\Bellwrought\Scripts\Camera\CameraModes.cs (FreeCombat targetWeight 0.35, no screen-space safe region; HardLockCombat framingSize 0.7), CameraModeService.cs
5. Assets\Bellwrought\Scripts\Player\PlayerResources.cs (SetPools publishes no TollChanged), Scripts\UI\Hud\HudModel.cs; Scripts\Bosses\PracticeEffigy\PracticeEffigy.cs + Scripts\UI\Animation\TargetAnimationDriver.cs (no Break reaction on a primitive target); Scripts\UI\VFX\VfxPoolService.cs (burst latency); Scripts\Camera\CameraImpulseService.cs / CameraImpulseBudget.cs (0.10 m max, 0 px observed)
Smallest effective fix:
1. Add LightTrail/HeavyTrail VfxKinds bound to wpn_mid→wpn_tip for the active window only (A5 §6.1), and re-pose the light/heavy contact frames so the blade crosses the camera plane at contact (the contact pose must show the edge, not the pommel).
2. Move the Target group to anchoredPos (0, −SafeMargin) so the name sits at 96 and the bar at 136, and drop the BreakPanel below the target bar (−62 → −158); one-line changes in HudPrefabGenerator.cs.
3. Assign the lab materials (stone base / iron body / brass crown, matching the hurtbox SurfaceFamily) in PracticeEffigyGenerator.AddPrimitive; add the D-016 Full Screen Pass edge feature (depth+normal) to PC_Renderer.asset.
4. Give FreeCombat/HardLock a top safe region equal to the HUD band (target must stay below row 150 at 1080p) and let HardLock use group framing that actually centres the pair; draw a lock marker on the target.
5. Publish TollChanged/StaminaChanged/HealthChanged from PlayerResources.SetPools; spawn BreakBurst on the event tick (pool prewarm) and give the effigy a 2.4 s scripted tilt/settle on Stagger; raise MaxDisplacementMetres to a legible 0.25 m or wire the listener so the admitted 0.038 m actually moves the frame.
Pass/fail: FAIL — mean 5.57 < 8.8; 19 of 21 scored categories < 8.0; named categories (input response 8, camera 6/5, visible hit accuracy 5, weapon identity 7, animation 6, audio N/A, finished-demo impression 3) all < 8.8; Vigil identity 7 < 8.7; placeholder/default material present (effigy); all evidence is scripted deterministic capture against a frozen target (no live KBM route exists in this build); P1 open (evidence-rig integrity, see combined block).
```

```text
Build/hash: Development git fd1030c (dirty) — exe sha256 C8B0D73DC40E (non-discriminating, see caveat) — captures QACapture f1fe8cc, exe c8b0d73dc40e, Combat.dll 97e7d01374e8
Scenario: player-maul-full-kit, seed 1 (2026-09-05_f1fe8cc_player-maul-full-kit_t01)
Scores:
1. neutral input response = 5 (third light press dropped — no Light3 in the run; first dodge press dropped in the charged recovery dead zone [E9])
2. movement weight = N/A (no locomotion input in any Fencepost 1 capture)
3. independent aim = N/A (aim constant north)
4. free camera framing = 6 (target under the HUD 785-950; pillar cube in frame from 705 [E5])
5. hard-lock framing = 5 (as vigil: small pan/zoom, no marker [E6])
6. arena-edge camera = N/A (no arena-edge capture)
7. weapon silhouette = 4 (black stone head on a Y 0.03 floor reads only through brass bits; at contact 82 the head is under the VFX square; no trail [E7])
8. weapon identity = 4 ("every clean hit indecently heavy" is contradicted: light-1 ×3, heavy and charged register as hits for zero damage [E8]; the 3-hit chain never completes [E9]; only the Funeral Drop (960, 104 dmg, 237.6 break) delivers the fantasy; no maul Break occurs in the run)
9. animation anticipation = 6 (light 1/2 wind-ups distinct, charge hold with the maul on the shoulder reads; heavy wind-up 345 hides the weapon behind the mantle [E20])
10. hand/foot contact = 7 (two-hand grip and planted feet in sampled side frames; upside-down review captures [E11])
11. visible hit accuracy = 3 (five phantom hits with full contact presentation [E8]; static overlay capsule 0.8-1.3 m from the hurtbox at 82/366 [E10])
12. impact weight = 3 (heavy and charged land with hit-stop, sparks, sound and 0 damage [E8]; impulse 0 px [E12]; Funeral Drop ring/sparks 0.7 m off the feet and the ring is a z-fought arc [E16])
13. stamina clarity = 7 (exhausted colour shown at 345; row shared with the Break bar [E21][E3])
14. guard reliability = N/A (no incoming attack)
15. perfect-guard clarity = N/A (no incoming attack)
16. dodge reliability = 5 (first dodge press eaten at 613; second dodge 676 travels 3.13 m correctly; no DodgeDust [E9][E22])
17. Break satisfaction = N/A (no Break occurs in the maul run — the zero-damage haft hits contributed 0 break, and the meter decayed before the Funeral Drop; the "strongest Break weapon" has no Break evidence)
18. Toll usefulness = 3 (ring empty at Toll 100; Art fires from an empty ring [E15])
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6 ([E23][E19][E18][E5])
26. player visual quality = 5 ([E2][E28])
27. boss visual quality = N/A (not in scope at Fencepost 1)
28. materials/lighting = 4 ([E1][E2][E18])
29. VFX restraint = 5 (restrained sizes, but the landing ring/sparks are misplaced and the rings are arcs [E16]; white squares)
30. audio information = N/A (no audio stream; note `weapon.maul.swing_light` + `impact.stone` play on the zero-damage base hit at 82 and `impact.iron` + swing on the zero-damage heavy at 366 [E8][E17])
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 4 ([E3][E4])
33. accessibility = N/A (not exercised)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8 ([E24])
36. originality = 6 ([E1][E4])
37. desire to retry = N/A (not in scope at Fencepost 1)
38. finished-demo impression = 3 ([E1][E4][E16][E5])
Overall mean over scored categories = 4.95 (20 scored)
Five highest-impact defects:
1. Phantom hits: light-1 (×3), heavy and charged heavy register as hits — hit-stop, sparks, camera trauma, impact and swing sounds — and deal 0 health / 0 break because the contact resolves on the haft band (haft = 0). Five of eight contacts lie to the player (cat 8/11/12). P1. [E8]
2. Dropped inputs: the third light of the chain never fires (combo window opens 2 ticks after the 12-tick buffer expires) and the dodge pressed 9 ticks before the charged recovery ends is eaten (cat 1/16/8). [E9]
3. The maul head is invisible: black stone on a Y 0.03 floor with no outline and no trail; at contact the head is under the VFX square (cat 7). [E7][E2]
4. The Funeral Drop lands with its ring and sparks 0.7 m south-east of the feet and the ring is a z-fought arc; the impulse (0.6) moves nothing (cat 29/12). [E16][E12]
5. Shared: HUD row collision, default-material effigy, camera parking the target under the HUD (cat 32/28/4). [E3][E1][E5]
Evidence screenshot/timecode:
1. 2026-09-05_f1fe8cc_player-maul-full-kit_t01 gameplay ticks 82 / 1.37 s, 145 / 2.42 s, 230 / 3.83 s, 366 / 6.10 s, 526 / 8.77 s — maul_gp\mg_t0082.png, mg_t0366.png, mg_t0526.png, sheets\mg_A.png, mg_B.png, mg_C.png; hitbox tick 82 and 366 — sheets\zh_all.png; analysis hit table (health 0 / break 0)
2. same capture, state log: press 257-260 / 4.28 s (no Light3), press 613-616 / 10.22 s (no Dodge until 676 / 11.27 s); gameplay sheets mg_B.png (263 / 4.38 s is Light2, nothing follows), mg_C.png tick 690 / 11.50 s
3. same capture gameplay tick 177 / 2.95 s — sheets\zoom_m177.png; tick 82 / 1.37 s — maul_gp\mg_t0082.png; side tick 177 — sheets\zs_all.png
4. same capture gameplay ticks 960 / 16.00 s and 966 / 16.10 s — sheets\zoomvfx.png (cells 2-3), maul_gp\mg_t0960.png, mg_t0966.png; front34 tick 960 — sheets\m_f34.png
5. gameplay tick 62 / 1.03 s (mg_t0062), ticks 785 / 13.08 s and 950 / 15.83 s — sheets\mg_D.png
Why the player notices:
1. The biggest swings in the game clank, freeze, spark and thunder — and the bar does not move. The player concludes the maul is broken or the target is immune.
2. Light-light-light gives two swings; a dodge pressed to escape after the charged slam is swallowed. Both feel like the game ignoring the button.
3. The weapon that defines this kit is a haft with a smudge on the end; where the head is in the arc cannot be read.
4. The landing effect appears beside the character, not under the feet; the ring is a crescent.
5. As vigil.
Likely system/files:
1. Assets\Bellwrought\Data\Weapons\attacks.json (maul bands haft 0/0), Scripts\Combat\CombatResolver.cs (HitLanded published with 0 outcome; RawDamage band scale), Scripts\Combat\HitDetection.cs (band chosen along the single synthesized capsule), Scripts\Combat\HitShapeSynthesizer.cs
2. Assets\Bellwrought\Data\Weapons\attacks.json (player.bufferLightTicks 12, maul.light2.comboStart 0.56, maul.charged.cancels 0.6-1.55 vs recoveryEnd 1.55 / clip 1.9), Scripts\Player\InputBuffer.cs line 168 (expiry)
3. Tools\blender\weapons (grave_maul material Y), Art\Generated\Weapons\grave_maul, PC_Renderer.asset (no outline), VfxPrefabGenerator.cs (no trail)
4. Scripts\UI\VFX\CombatVfxBinder.cs (ArtLand spawn point), VfxPrefabGenerator.cs (ring Y), Art\VFX\Materials\vfx_line_unlit.mat (ZTest), CameraImpulseBudget.cs
5. As vigil
Smallest effective fix:
1. Do not publish HitContact/HitLanded (no hit-stop, VFX, impulse, swing/impact cue) when the resolved band's damage and break scales are both 0; treat a haft contact as a silent miss-through or a distinct dull "haft clank" with no HUD/impulse. Independently, exclude the haft from the synthesized maul capsule so the head is the only damaging segment.
2. Raise bufferLightTicks so a press anywhere after light-2's active window survives to comboStart (≥ 18 ticks for the maul), and stop expiring buffered presses during the final ticks of a recovery (hold until the state ends or the cancel window opens); extend maul.charged's dodge cancel to the clip end.
3. Lift m_maul_stone to the A5 stone band (Y ≥ 0.10) with a pale bevel edge on the head; add the heavy trail (width ×1.6, dark outer edge) so the arc reads even when the head does not.
4. Spawn the landing ring/ContactHeavy at the attacker's root on ArtLand; raise ring Y to ≥ 0.03 m (or ZTest Always on vfx_line_unlit).
5. As vigil.
Pass/fail: FAIL — mean 4.95; 18 of 20 scored < 8.0; Maul identity 4 < 8.7; P1 open (phantom zero-damage hits); placeholder/default material present; scripted capture only.
```

```text
Build/hash: Development git fd1030c (dirty) — exe sha256 C8B0D73DC40E (non-discriminating, see caveat) — captures QACapture f1fe8cc, exe c8b0d73dc40e, Combat.dll 97e7d01374e8
Scenario: player-glaive-full-kit, seed 1 (2026-09-05_f1fe8cc_player-glaive-full-kit_t01)
Scores:
1. neutral input response = 8 (every press changes state on its tick; chain reaches Light3 at 257; scripted only)
2. movement weight = N/A (no locomotion input)
3. independent aim = N/A (aim constant north)
4. free camera framing = 6 (target under the HUD 705-950; pillar cube in frame [E5])
5. hard-lock framing = 5 (as vigil [E6])
6. arena-edge camera = N/A (no arena-edge capture)
7. weapon silhouette = 5 (shaft reads as a thin stick; crescent, thorn hook, bell chain and streamers unreadable at 1080p; no trail [E7])
8. weapon identity = 6 (longest reach shows — the light-1 capsule is the only one that actually overlaps the hurtbox at the hit tick [E10]; 3-hit chain, heavy, charged all connect; but the three-part Art (921-989) and dodge attack whiff at 6-7 m with no contact evidence [E26]; the range/lateral identity is never exercised because nothing moves)
9. animation anticipation = 6 (light 1/2/3 distinct; heavy wind-up 340 and charge hold 430 near-identical and the glaive hides behind the body [E20])
10. hand/foot contact = 7 (long-leverage grip and planted feet in sampled side frames; upside-down review captures [E11])
11. visible hit accuracy = 6 (tick 72 is the one contact whose logged capsule overlaps the hurtbox; the shaft visibly reaches the effigy; later hits (355) log a capsule 1.0 m from the hurtbox [E10]; contact = white square)
12. impact weight = 6 (hit-stop visible; impulse 0 px [E12]; white squares [E16])
13. stamina clarity = 7 ([E21][E3])
14. guard reliability = N/A (no incoming attack)
15. perfect-guard clarity = N/A (no incoming attack)
16. dodge reliability = 7 (613 → 3.52 m, 676 → dodge attack at 705 as scripted; no DodgeDust; nothing to dodge [E22])
17. Break satisfaction = N/A (no Break occurs in the glaive run; cumulative break ≈ 200 < 255)
18. Toll usefulness = 3 ([E15])
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6 ([E23][E19][E18][E5])
26. player visual quality = 5 ([E2][E28])
27. boss visual quality = N/A (not in scope at Fencepost 1)
28. materials/lighting = 4 ([E1][E2][E18])
29. VFX restraint = 6 ([E16]: charged cue arc at 480; white squares; nothing masks the body)
30. audio information = N/A (no audio stream; swing cue re-fired at each contact [E17])
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 4 ([E3][E4])
33. accessibility = N/A (not exercised)
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8 ([E24])
36. originality = 6 ([E1][E4])
37. desire to retry = N/A (not in scope at Fencepost 1)
38. finished-demo impression = 3 ([E1][E4][E16][E5])
Overall mean over scored categories = 5.70 (20 scored)
Five highest-impact defects:
1. The Thorn Glaive is a stick: the crescent blade, thorn hook and streamers — the features that carry its identity and that the spec says reveal attack direction — do not read at 1080p, and there is no trail to carry the sweep (cat 7/8). [E7]
2. The kit's spacing identity is never evidenced: dodge attack, utility and the three-part Art all whiff at 6-7 m, and no capture moves the player laterally; the hit-shape overlay that would show reach is a static start pose (cat 8/11). [E26][E10]
3. Heavy wind-up and charge hold are indistinguishable from the guard stance at the gameplay camera (cat 9). [E20]
4. Shared HUD row collision / empty Toll ring with a firing Art (cat 32/18). [E3][E15]
5. Shared default-material effigy, no outline, camera parking the target under the HUD (cat 28/26/4). [E1][E2][E5]
Evidence screenshot/timecode:
1. 2026-09-05_f1fe8cc_player-glaive-full-kit_t01 gameplay tick 72 / 1.20 s — sheets\zoom_g72.png; tick 62 / 1.03 s and 82 / 1.37 s — sheets\gg_A.png; side ticks 66/72 — sheets\g_side.png (upside-down as shipped), sheets\zs_all.png
2. same capture gameplay ticks 705 / 11.75 s, 715 / 11.92 s, 921 / 15.35 s, 935 / 15.58 s, 950 / 15.83 s — sheets\gg_D.png, gg_E.png; hitbox tick 947 / 15.78 s — sheets\hitbox.png (player out of the overlay frame); analysis hit table (no events after 505 / 8.42 s)
3. same capture gameplay ticks 340 / 5.67 s and 430 / 7.17 s vs 66 / 1.10 s — sheets\ant_glaive.png
4. gameplay tick 72 / 1.20 s (rows 96-125) — glaive_gp\gg_t0072.png; Toll ring at 921/935 (glaive_gp\gg_t0921.png, gg_t0935.png)
5. gameplay tick 30 / 0.50 s and 785 / 13.08 s — glaive_gp\gg_t0030.png, sheets\gg_D.png
Why the player notices:
1. The "long hooked polearm" looks like a pole; where the cutting crescent is in a sweep cannot be seen, so lateral spacing — the kit's reason to exist — is guesswork.
2. The moves that should show reach (Art, dodge attack) hit nothing in every capture; a player cannot learn the range from what they see.
3. Committing to a heavy looks like blocking until the swing is already out.
4-5. As vigil.
Likely system/files:
1. Tools\blender\weapons (thorn_glaive crescent width/streamer size vs D-016 0.12 m minimum feature), Art\Generated\Weapons\thorn_glaive, VfxPrefabGenerator.cs (no trail)
2. Scripts\Capture\TimelineInputSource.cs FullKit (neutral backstep dodges before the dodge attack/utility/Art; no lateral movement scenario), Scripts\Combat\HitDetection.cs OpenWindow (static capsule)
3. Tools\blender\player clips unfinished_glaive_heavy / glaive_charged_hold (wind-up pose has the glaive behind the torso from the 52° camera)
4-5. As vigil
Smallest effective fix:
1. Widen the crescent and hook to ≥ 0.12 m projected feature size and lengthen/brighten the streamers (bone cloth) so the head reads against the floor; add the light trail.
2. Author the full-kit script so the dodge attack, utility and Art are pressed at reach (a forward dodge, or reposition to 1.8 m before each), and add a lateral-strafe segment; log the swept capsule per tick.
3. Raise the glaive in the heavy wind-up so the blade breaks the head silhouette from the gameplay camera (A5 §2: identifying asymmetry on top surfaces).
4-5. As vigil.
Pass/fail: FAIL — mean 5.70; 18 of 20 scored < 8.0; Glaive identity 6 < 8.7; placeholder/default material present; scripted capture only.
```

```text
Build/hash: Development git fd1030c (dirty) — exe sha256 C8B0D73DC40E (identical across Development/QACapture and across aa04f26/f1fe8cc/fd1030c; not a build identifier) — captures QACapture f1fe8cc (Combat.dll 97e7d01374e8) + fd1030c vigil parity check
Scenario: COMBINED — Fencepost 1 Combat Laboratory, all three weapon kits vs the Practice Effigy (seed 1)
Scores: (per-category mean of the three scenario blocks; N/A where N/A in all)
1. neutral input response = 7.0 (vigil 8 / maul 5 / glaive 8 [E9])
2. movement weight = N/A (no locomotion input in any Fencepost 1 capture — the "movement" half of the melee core has no evidence)
3. independent aim = N/A (never exercised)
4. free camera framing = 6 ([E5])
5. hard-lock framing = 5 ([E6])
6. arena-edge camera = N/A (no arena-edge capture; §15.10 C0..C5 not run)
7. weapon silhouette = 4.7 (5 / 4 / 5 [E7])
8. weapon identity = 5.7 (7 / 4 / 6 [E8][E9][E26])
9. animation anticipation = 6 ([E20])
10. hand/foot contact = 7 ([E7 side][E11])
11. visible hit accuracy = 4.7 (5 / 3 / 6 [E10][E8])
12. impact weight = 5 (6 / 3 / 6 [E12][E13][E14][E16])
13. stamina clarity = 7 ([E21][E3])
14. guard reliability = N/A (no incoming attack in any capture)
15. perfect-guard clarity = N/A (no incoming attack in any capture)
16. dodge reliability = 6.3 (6 / 5 / 7 [E22][E9])
17. Break satisfaction = 4 (vigil only; maul/glaive never Break [E14])
18. Toll usefulness = 3 ([E15])
19. boss attack readability = N/A (not in scope at Fencepost 1)
20. boss fairness = N/A (not in scope at Fencepost 1)
21. boss identity = N/A (not in scope at Fencepost 1)
22. boss phase transformation = N/A (not in scope at Fencepost 1)
23. projectile readability = N/A (not in scope at Fencepost 1)
24. duo coordination = N/A (not in scope at Fencepost 1)
25. arena composition = 6 ([E23][E19][E18][E5])
26. player visual quality = 5 ([E2][E28])
27. boss visual quality = N/A (not in scope at Fencepost 1)
28. materials/lighting = 4 ([E1][E2][E18])
29. VFX restraint = 5.7 (6 / 5 / 6 [E16])
30. audio information = N/A (no audio stream in any capture; the rig cannot evidence §24 at all [E17])
31. music identity = N/A (not in scope at Fencepost 1)
32. UI hierarchy = 4 ([E3][E4])
33. accessibility = N/A (not exercised; outline feature absent [E2])
34. retry flow = N/A (not in scope at Fencepost 1)
35. performance = 8 ([E24])
36. originality = 6
37. desire to retry = N/A (not in scope at Fencepost 1)
38. finished-demo impression = 3
Overall mean over scored categories = 5.39 (21 scored). Per-weapon identity: Vigil 7, Maul 4, Glaive 6 (gate ≥ 8.7).
Five highest-impact defects:
1. P1 — Phantom hits: the Grave Maul's light-1 (×3), heavy and charged heavy register as landed hits with hit-stop, sparks, camera trauma and impact+swing sounds while dealing 0 health / 0 break (haft band = 0 resolved at the lab's 1.2 m surface distance). The combat resolver's truth and the presentation disagree on 5 of 8 maul contacts. [E8]
2. P1 — The contact-evidence rig does not evidence what GOALS.md says it does: (a) `visibleContact` is written at the HitContact tick (method "simContact"), so "|T_hit − T_vis| = 0 ticks, 0 flags" is a tautology; (b) the hit-shape overlay and analysis log carry the active-start capsule, identical across ticks and 0.8-1.3 m from the hurtbox at the registered hits; (c) all four review cameras (side/front34/hitbox/root) are captured upside-down; (d) the exe sha256 cited as build identity is the same for every build; (e) vigil t01 timed out at 1316 ticks (exit 20) while GOALS.md reports 1323. None of this is a gameplay bug the player sees, but every "fairness, readability, responsiveness are judged on captures" claim rests on it. [E10][E11][E25][E26]
3. P2 — 28.2 gate "no placeholder/default material" fails and D-016 is unimplemented: the Practice Effigy is six Unity primitives on the URP package default Lit.mat; there is no outline pass in the renderer, so the player's iron limbs and feet vanish into a Y 0.03 floor ("black silhouettes on black floors", spec §11.4 avoid-list). [E1][E2][E19]
4. P2 — HUD hierarchy: player health and target health share one row and abut into a single 1314 px bone bar under the target's name; the Break bar sits on the stamina row; the Toll ring shows empty at Toll 100 while the Art fires; icons are white squares and the font is the legacy default. [E3][E4][E15]
5. P2 — Weapons and camera do not show the fight: no weapon trails; the Vigil blade is invisible at both contact ticks and the Maul head is black-on-black; heavy wind-ups hide the weapon behind the torso; after two backsteps the free camera parks the target under the HUD and hard lock neither reframes nor marks it; the admitted camera impulse moves the frame 0 px and the Break burst arrives 0.35-0.43 s after the Break. [E7][E20][E5][E6][E12][E14]
Evidence screenshot/timecode:
1. 2026-09-05_f1fe8cc_player-maul-full-kit_t01 — gameplay ticks 82 / 1.37 s, 145 / 2.42 s, 230 / 3.83 s, 366 / 6.10 s, 526 / 8.77 s (maul_gp\mg_t0082.png, mg_t0366.png, mg_t0526.png); analysis.json hitEvents at those ticks (healthDamage 0, breakDamage 0) with vfxEvents ContactLight / cameraRequests 0.2-0.38 / audioEvents impact + swing at the same ticks
2. all three t01 captures — analysis.json `frames[].activeHitboxes` (vigil ticks 73 and 75 identical), `header.contactMethod = simContact`, `summary.hitsWithContact = 0`; hitbox camera ticks 75 / 82 / 366 / 72 (sheets\zh_all.png); side/front34 strips as shipped (`cap_player-*_side_t01_strip.png`, `..._front34_t01_strip.png`) and sheets\v_side.png / zs_all.png; Builds\Development\fd1030c.json vs Builds\QACapture\fd1030c.json exeSha256; player-vigil-full-kit_t01.record.json runner.exitCode 20
3. any gameplay frame, e.g. vigil tick 30 / 0.50 s (vigil_gp\vg_t0030.png; sheets\zoom_v30.png); Prefabs\Bosses\PracticeEffigy.prefab (material GUID 31321ba1…); Settings\PC_Renderer.asset (m_RendererFeatures: SSAO only)
4. vigil gameplay tick 75 / 1.25 s (vigil_gp\vg_t0075.png: rows 96-112 and 116-125); Toll ring pixels at ticks 30 / 480 / 921 / 945 / 1000 / 1055 (vigil_gp\vg_t0921.png, vg_t1000.png)
5. vigil gameplay ticks 75 / 1.25 s and 354 / 5.90 s (sheets\zoom_v75.png, zoom_v354.png), maul 177 / 2.95 s (zoom_m177.png), anticipation sheets (ant_*.png: ticks 340 vs 430 vs 62/66/70), vigil ticks 780 / 13.00 s → 1200 / 20.00 s (sheets\vg_D.png, vg_E.png; centroid table E6), vigil ticks 352-370 (vigil_imp\vi_t0355.png…; floor pixel-identical), vigil ticks 512 / 8.53 s → 545 / 9.08 s (sheets\break_full.png)
Why the player notices:
1. The heaviest weapon in the game stops the clock, throws sparks and makes noise, and the bar does not move; the player stops trusting hits.
2. The player does not see this one; the studio does when a critic or a boss fight later contradicts "8 hits, 0 flags, contact exact".
3. The character has no feet on screen and the thing they hit is a grey capsule; nothing on screen says "hand-painted diorama".
4. Whose bar is whose is learned, not read; the Art is available with an empty ring, so the ring is noise.
5. Every contact is "a square appeared"; the target hides behind the HUD for a third of the session; a Break is a bar change and, half a second later, a zoom.
Likely system/files:
1. Data\Weapons\attacks.json (maul bands), Scripts\Combat\CombatResolver.cs (HitLanded publish path / RawDamage), Scripts\Combat\HitDetection.cs, Scripts\Combat\HitShapeSynthesizer.cs
2. Scripts\Capture\AnalysisWriter.cs (simContact), Scripts\Combat\HitDetection.cs OpenWindow (ActiveStartTick capsule), Scripts\Capture\CaptureHitShapeOverlay.cs, Scripts\Capture\FrameDumper.cs (single flip rule), Tools\_capture_common.ps1 / Docs\GOALS.md (exe hash as identity; 1316 vs 1323), Tools\analyze\contact_analyzer.py (report says "with visible-contact data: 8")
3. Scripts\Bosses\Editor\PracticeEffigyGenerator.cs, Settings\PC_Renderer.asset, Docs\DECISIONS.md D-016 (outline), Scripts\Capture\Editor\LabSceneBuilder.cs (floor 0.10 → Y 0.03)
4. Scripts\UI\Editor\HudPrefabGenerator.cs, Scripts\Player\PlayerResources.cs (SetPools without TollChanged), Scripts\UI\Hud\HudModel.cs
5. Scripts\UI\Editor\VfxPrefabGenerator.cs (no trail kinds; ring Y), Scripts\UI\VFX\CombatVfxBinder.cs, Tools\blender\player clip contact/wind-up poses, Scripts\Camera\CameraModes.cs / CameraModeService.cs, Scripts\Camera\CameraImpulseBudget.cs (0.10 m) / CameraImpulseService.cs, Scripts\UI\VFX\VfxPoolService.cs, Scripts\UI\Audio\CombatAudioBinder.cs (OnLanded swing re-fire)
Smallest effective fix:
1. Suppress HitContact/HitLanded (and every presentation that hangs off them) when the resolved band scales both damage and break to 0; and/or exclude the haft from the synthesized maul capsule. Re-run the maul capture and require > 0 damage on every logged body hit.
2. Log and draw the per-tick swept capsule (TryGetLocal(tick), not ActiveStartTick); replace simContact with the render-socket probe before quoting any T_vis; flip only one readback path in FrameDumper; cite git7 + Managed DLL hash instead of exe sha256; correct GOALS.md to the t02/fd1030c runs.
3. Assign per-surface lab materials in PracticeEffigyGenerator; add the D-016 Full Screen Pass edge feature to PC_Renderer.asset; lift the lab floor to the Courtyard value (0.15 Y) so the black-floor trap stops hiding feet.
4. Two anchoredPos edits in HudPrefabGenerator (Target group to −SafeMargin; BreakPanel below the target bar); publish TollChanged from SetPools.
5. Add light/heavy trail VfxKinds on the real sweep; re-pose the contact and heavy wind-up frames so the weapon crosses the silhouette; a HUD-height top safe region for FreeCombat/HardLock plus a lock marker; raise MaxDisplacementMetres to a legible value and verify the listener moves the frame; spawn BreakBurst on the event tick and give the effigy a scripted Stagger tilt.
Pass/fail: FAIL against every 28.2 line that applies at Fencepost 1 — overall mean 5.39 (< 8.8); 19 scored categories below 8.0; input response 7.0, camera 6/5, visible hit accuracy 4.7, weapon identity 5.7, animation 6, finished-demo impression 3 (all < 8.8); audio not evidenced; weapon identity Vigil 7 / Maul 4 / Glaive 6 (< 8.7); two P1 defects open; placeholder/default material present; every proof is a scripted deterministic capture against a frozen target and the Development build offers no live keyboard/mouse route into the lab; controller route not run. Distinguishing first-pass from wrong: the blocky player mesh, flat-colour lab materials, white-square particles and legacy font are first-pass and would be acceptable behind a working outline, correct HUD rows and honest hits; the zero-damage phantom hits, the dropped inputs, the tautological contact rule, the static overlay capsule, the flipped review cameras, the default material on the effigy, the missing outline pass, the HUD collisions, the unbound Toll ring and the 0-px impulse are wrong.
```
