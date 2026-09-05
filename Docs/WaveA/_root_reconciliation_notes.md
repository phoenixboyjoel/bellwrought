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

Open until A3 arrives: exact `IDamageable`/`IAttackSource` shapes (CR-1, CR-2, CR-6) and
`ICombatClock` (CR-5). Open until A6 arrives: telemetry schema consumption in the QA matrix.
