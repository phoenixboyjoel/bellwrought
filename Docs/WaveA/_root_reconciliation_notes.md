# Root reconciliation notes (Wave A) — running log, root-owned

Rulings and cross-report conflicts recorded as reports arrive. Final consolidated text lands in
`Docs/SHARED_CONTRACTS.md`, `Docs/DECISIONS.md`, `Docs/TASK_LEDGER.md`.

## A4 — Boss Systems and Fairness (received 2026-09-05 00:01, 839 lines) — ACCEPTED

Verified by root: all 14 required items present; spec numbers quoted verbatim and tagged; nine
contract requests are precise enough to implement. Report notes "no repo AGENTS.md/CLAUDE.md"
because it started before commit `b2c4714`; no action needed.

Root rulings on the questions A4 raised:
- **Dying Orchard repeat policy**: `Cooldown(20 s)` — the spec's literal text ("finite and
  nonrepeating for 20 seconds") wins over the general once-only pattern. Data field `repeatPolicy`
  keeps this a one-row change.
- **The Last Toll threshold**: 12% of Odran's *total* bar (≤ 259 HP), which falls inside Phase Three
  (580-HP pool) at roughly its midpoint. Phase-local reading (70 HP) rejected: too late to be a
  learnable culmination.
- **Break carry-over across phases**: `Preserve` for all bosses except Odran (`Reset`, spec §21.8).
- **Absorbed-outcome Toll**: perfect guards on threshold-locked/invulnerable attacks still grant
  perfect-guard Toll; hit Toll is not granted for absorbed damage (A4 recommendation adopted).
- **GuardDamageClass table** (vs Avel 110 / Odran guard meters): light 10, heavy 30, charged 45,
  shove 40, guard-counter 35 — adopted as starting values pending A3 cross-check.

Contract requests CR-1..CR-9 carried into SHARED_CONTRACTS.md verbatim; CR-4 (asmdef isolation,
committed-state observable) and CR-5 (combat clock semantics) are binding on A3/B2/B3.

Open until A6 arrives: telemetry schema consumption in the QA matrix.

## A3 — Melee Combat Architect (received 2026-09-05 00:06, 1167 lines) — ACCEPTED

Verified by root: all 12 items present (35-state table + Mermaid, tick-measured buffer with
real→combat timestamp conversion, screen-relative motor with custom planar capsule sweep, 60 Hz
accumulator sim with render interpolation, full `AttackDefinition` schema + 20 validation rules,
33 move rows with spec numbers verbatim, baked 60 Hz capsule tracks for hit truth, seven contracts,
resolver pseudocode, interfaces/events/asmdefs, 40 EditMode + 20 PlayMode tests, 15 API citations).

### Root rulings where A3 and A4 differ or overlap

| Topic | A3 | A4 | Ruling |
|---|---|---|---|
| Hit truth | baked `HitShapeTrack`/`HurtboxTrack` capsule samples at 60 Hz, transformed by the sim root pose; no colliders | bone-attached hit volumes, hurtbox colliders toggled by exposure | **A3.** Bosses ship a baked `HurtboxTrack` per clip; `HurtboxSet.exposure` enables/disables named capsules in the track. Deterministic and EditMode-testable; satisfies §10.4. |
| Guard pressure semantics | stamina = prevented × pressure / stability (pressure as multiplier) | GP quoted as flat spec numbers | **Flat.** `staminaDamage = attack.guardPressure / weapon.GuardStability`. The spec tables give absolute values (Heel of Judgment 10 dmg / 58 GP) that cannot be multipliers. A3's derived examples are superseded. |
| Player attacks vs boss guard meters | 0.6 × Break | class table 10/30/45/40/35 | **A4 class table** as starting values (`GuardDamageClass` light/heavy/charged/shove/guard-counter). |
| `IDamageable` return | void `ApplyHealthDamage` | `DamageResult` with applied/overflow/reason (CR-1) | **A4.** `DamageResult ApplyHealthDamage(...)`, `float ApplyBreak(...)` returns applied. Resolver uses applied values for stats, Toll, hit-stop severity, HUD. |
| Instances per attack | `HitWindow.newInstance` mints extra instances | one asset owns N instance IDs (CR-2) | Same thing. Debris/second ring share the parent instance unless `newInstance`. |
| Evade consumes instance (CR-3) | resolver adds target to `hitSet` on invulnerable contact + emits `Dodged` | `MarkInstanceEvaded` API | **A3 mechanism covers it**; the hit/deflect sets move to a resolver-side table keyed by instance so late-spawned projectiles of the same instance share them. No new API. |
| Committed-state observable (CR-4) | `ICombatant` only | `IPlayerObservable` with no input types | **Add `IPlayerObservable`** to Contracts (position, forward, velocity, committed state + entry tick, guardActive, isInIFrames, completed-action ring). Bosses asmdef: Contracts, Core, Combat only. |
| `ICombatClock` | `Tick(long) Now Rate TicksFromSeconds RequestHitStop Rng` | `+ IsHitStopped IsPaused FixedDelta` (CR-5) | **Merged**: A3 shape plus `IsHitStopped`, `IsPaused`, `FixedDelta = 1/60`. |
| Deflectability | `bool deflectable` | `DeflectableBy {None, PerfectGuard, VigilArtOnly}` (CR-6) | **Enum.** Root-Crown Sweep = `VigilArtOnly`. Plus `perfectGuardBreakDamage`, `guardPierceFraction`, `InterruptClass`, `DamageClass` on every boss attack. |
| "Break damage to player" (§15.3 field) | = guard stamina damage; no player Break meter | `breakDamageToPlayer` field | **A3.** Field removed; guard pressure is the stamina damage. |
| Camera contracts | `ICameraFrame {PlanarYaw, TryProjectCursorToFloor}` → Input only | `ICameraFrameQuery {IsInSafeFrame, RequestReframe}` (CR-8) → Bosses | **Both**, in Contracts, implemented by Camera. Player/Combat never reference Camera. |
| Presentation cue payload (CR-9) | typed readonly event structs | `PresentationEvent{attackId,cueId,worldPos,tag}` | **Add `TelegraphCue` event struct** to the single events file; keep typed events. |
| Perfect-guard 2-tick finalization deferral | 33 ms outcome latency, `HitContact` emitted immediately | — | **Accepted**; `graceTicks` in BALANCE.md; presentation keys contact FX on `HitContact`. |
| Body overlap | `BodyOverlapPersisting` after 0.5 s | `PinGuard` in `LargeBodyMotor` | **Both**: boss motor prevents pins; on the event the boss exits within its next Reposition/Recover. |
| Time ownership | `SimulationDriver` sole owner; no FixedUpdate/timeScale/root motion in gameplay | combat-clock keyed cooldowns/leases | Consistent. Binding on all waves. |

A3 items not verified by A3 (carried to RISK_REGISTER as P2): PhysX static-query determinism,
CharacterController behaviour (rejected anyway), Cinemachine following an interpolated root,
`Time.realtimeSinceStartupAsDouble` overload (exists since 2020.2 per root's knowledge; B1 confirms
at compile).
