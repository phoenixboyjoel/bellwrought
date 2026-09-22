# Contact analysis - morrowfang-phase1-all-attacks - FAIL

- analysis: `TestResults\_attackid_evidence\morrowfang-phase1-all-attacks.analysis.json`
- build: git:bb49f1f5c70a3b20fe76dc3e04507d01c1753cf8  seed: 1234  frames: 3600
- hits: 10 (with visible-contact data: 0)  mean delta: None  max |delta|: None ticks
- rule: |T_hit - T_vis| <= 1 tick at 60 Hz; runner contactPass = False
- contact method: `renderSocket` (measured on the rendered frame: True); catalog damage checked: True
- weapon drawn on the contact frame: 0 hit(s) yes, 0 no, 10 not recorded  (drawn-check present in this run: True; frustum camera: )

## Flags

| flag | count |
|---|---|
| AUDIO_DRIFT | 0 |
| BAND_MISMATCH | 0 |
| BRANCH_SWITCH | 3 |
| CONTACT_EARLY | 0 |
| CONTACT_LATE | 10 |
| DOUBLE_HIT | 3 |
| EXPECTED_DAMAGE | 0 |
| GHOST_HIT | 0 |
| HITSTOP_DRIFT | 0 |
| INVARIANT_TELEPORT | 1 |
| MISS_THROUGH | 0 |
| NO_RENDER_CONTACT | 10 |
| TRACK_ACTIVE | 0 |
| VFX_DRIFT | 0 |
| WEAPON_NOT_DRAWN | 0 |
| ZERO_DAMAGE_CONTACT | 0 |

## Flag source mismatches (frames vs summary vs analyzer)

| flag | frames | summary | analyzer |
|---|---|---|---|
| CONTACT_LATE | 10 | 10 | 0 |

## PASS refused

- 10 hit(s) have no drawn-weapon evidence on their contact frame: not proven drawn

## Hits

| tick | instance | attack | band | target | health | expected | break | expected | guarded | perfect | T_vis | delta | drawn | verdict |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 361 | 12884901889 | morrowfang.p1.collar_toll_ring_one | shaft | player/body | 18 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 936 | 12884901891 | morrowfang.p1.rake_bite_delay_rake | head | player/body | 22 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 973 | 12884901892 | morrowfang.p1.rake_bite_delay_bite | head | player/body | 15 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 1078 | 12884901893 | morrowfang.p1.bell_jaw_snap | head | player/body | 15 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 1291 | 12884901894 | morrowfang.p1.dragging_circle | shaft | player/body | 12 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 1437 | 12884901895 | morrowfang.p1.foreclaw_rake | head | player/body | 18 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 1890 | 12884901889 | morrowfang.p1.shoulder_rush | shaft | player/body | 32 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 2031 | 12884901890 | morrowfang.p1.bell_jaw_snap | shaft | player/body | 15 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 2122 | 12884901891 | morrowfang.p1.rake_bite_delay_rake | head | player/body | 22 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |
| 2159 | 12884901892 | morrowfang.p1.rake_bite_delay_bite | head | player/body | 15 | None | 0 | None | False | False | None | None | not recorded | no-visible-contact-data |

Result: FAIL (27 flag(s), 1 refusal(s))
