// Bellwrought.Player — hard-lock target state (SHARED_CONTRACTS §3: toggle and target switch mutate LockState in Player;
// camera subscribes to LockChanged and never writes it).
//
// WAVE E / D-024d — LOCK-ON GAINS RULES, BECAUSE IT HAD NONE.
// Before this, a lock ended only when its target stopped being lockable (death, EncounterComplete): there was no maximum
// distance anywhere in the codebase and no line-of-sight test at all. That is survivable under a fixed 2.5D camera, where
// the lock is a facing aid. Under D-024 the lock DRIVES the camera, so an unbounded lock is a camera that will hold a
// dead-still frame on a boss two rooms away, through a wall. The three DS3 rules, and where each number comes from:
//
//   1. Acquire range — MaxLockDistanceMetres. Taken from Morrowfang's own authored engagement bands, which reach 14 m
//      (shoulder_rush 6.0–14.0, first_toll_frenzy 0–14.0). A player must be able to lock the thing that is about to
//      charge them from 14 m, so a rounder, smaller number (10, 12) would silently make those branches unlockable —
//      i.e. it would quietly change the fight rather than the camera.
//   2. Break range — BreakLockDistanceMetres = acquire + hysteresis. A lock that dropped at exactly the acquire range
//      would flicker for a player standing at the edge of a gap-closer's band. The hysteresis is 2 m: larger than any
//      single tick of travel by either body (player 4.65 m/s, boss 4.2 m/s → ≤ 0.08 m per tick) and larger than one
//      dodge, and it stays reachable inside Morrowfang's 12.5 m-radius court, so the rule is live rather than decorative.
//   3. Line of sight — a real Linecast against ArenaSolid, the layer that blocks movement and melee (ArenaLow is
//      deliberately excluded: you can see, and be hit, over a knee-high lip). Broken sight does NOT drop the lock
//      instantly, because a pillar you strafe behind for a moment is normal play and a lock that blinks there is worse
//      than one that holds; it drops after LoseSightGraceSeconds of CONTINUOUS occlusion.
//
// Everything here stays fail-open: with no IWorldQuery wired (EditMode fixtures, the Combat harness before it binds a
// world) the sight test reports clear, so no fixture silently changes meaning. HasWorldQuery is what a test asserts on.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class LockState
    {
        /// <summary>
        /// Farthest a target may be when the player PRESSES lock. Morrowfang's authored bands reach 14 m; see the header
        /// for why this is not a round number.
        /// </summary>
        public const float MaxLockDistanceMetres = 14f;
        /// <summary>Hysteresis between acquiring and losing a lock (metres). See the header.</summary>
        public const float LockDistanceHysteresisMetres = 2f;
        /// <summary>Farthest a held lock survives before it breaks.</summary>
        public const float BreakLockDistanceMetres = MaxLockDistanceMetres + LockDistanceHysteresisMetres;
        /// <summary>Continuous seconds without a sight line before a held lock breaks (a strafe behind a column must not blink it).</summary>
        public const float LoseSightGraceSeconds = 1.0f;

        private readonly PlayerBaselineDefinition _baseline;
        private readonly IPresentationEventPublisher _publisher;
        private readonly List<ILockTarget> _targets = new List<ILockTarget>(4);
        private ILockTarget _target;
        private long _lastSwitchTick = long.MinValue;
        private IWorldQuery _world;
        private int _arenaSolidMask;
        private long _sightLostTick = long.MinValue;

        public LockState(PlayerBaselineDefinition baseline, IPresentationEventPublisher publisher)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            _baseline = baseline;
            _publisher = publisher;
        }

        public bool Locked => _target != null;
        public ILockTarget Target => _target;
        public int TargetCount => _targets.Count;
        public ILockTarget TargetAt(int index) => _targets[index];
        /// <summary>False means the sight test is the fail-open default (always clear) — a shipping scene reading false is a finding.</summary>
        public bool HasWorldQuery => _world != null && _arenaSolidMask != 0;
        /// <summary>Tick at which the current sight blockage began, or long.MinValue while the target is visible.</summary>
        public long SightLostTick => _sightLostTick;

        /// <summary>
        /// The static-geometry query the sight test casts against, and the ArenaSolid mask. Wired by PlayerCore from the
        /// same world and the same resolver mask the combat kernel uses, so lock, damage and the boss's own gate agree
        /// about what a wall is.
        /// </summary>
        public void SetWorld(IWorldQuery world, int arenaSolidMask)
        {
            _world = world;
            _arenaSolidMask = arenaSolidMask;
        }

        public void RegisterTarget(ILockTarget target)
        {
            if (target == null) return;
            if (!_targets.Contains(target)) _targets.Add(target);
        }

        public void UnregisterTarget(ILockTarget target, long tick)
        {
            if (_targets.Remove(target) && ReferenceEquals(_target, target)) Unlock(tick, LockChangeReason.TargetInvalid);
        }

        /// <summary>
        /// Per tick: drop a lock whose target stopped being lockable (death, EncounterComplete), walked out of
        /// <see cref="BreakLockDistanceMetres"/>, or has been out of sight for <see cref="LoseSightGraceSeconds"/>.
        /// </summary>
        public void Tick(long tick, Vector3 playerPosition)
        {
            if (_target == null) { _sightLostTick = long.MinValue; return; }
            if (!_target.IsLockable) { Unlock(tick, LockChangeReason.TargetInvalid); return; }

            Vector3 to = _target.LockPoint(tick) - playerPosition;
            to.y = 0f;
            if (to.magnitude > BreakLockDistanceMetres) { Unlock(tick, LockChangeReason.OutOfRange); return; }

            if (HasSightLine(tick, playerPosition, _target))
            {
                _sightLostTick = long.MinValue;
                return;
            }
            if (_sightLostTick == long.MinValue) _sightLostTick = tick;
            else if (tick - _sightLostTick >= Sim.TicksFromSeconds(LoseSightGraceSeconds)) Unlock(tick, LockChangeReason.LineOfSight);
        }

        /// <summary>Hard lock toggle: lock the best target (priority, then closest to the aim/facing direction) or release.</summary>
        public void Toggle(long tick, Vector3 playerPos, Vector3 preferredDirection)
        {
            if (_target != null)
            {
                Unlock(tick, LockChangeReason.Toggle);
                return;
            }
            ILockTarget best = Pick(tick, playerPos, preferredDirection, null);
            if (best == null) return;
            _target = best;
            _sightLostTick = long.MinValue;
            _publisher.Publish(new LockChanged(tick, best.Id, true, LockChangeReason.Toggle));
        }

        /// <summary>Target switch (duo): next lockable target, 250 ms cooldown from BALANCE/A3 §3.2.</summary>
        public bool Switch(long tick, Vector3 playerPos, Vector3 preferredDirection)
        {
            if (_target == null) return false;
            // COMPARE, NEVER SUBTRACT against the never-used sentinel. `tick - long.MinValue` overflows to a negative
            // number, so this read "always inside the cooldown" and Switch returned false on every call the project has
            // ever made - wheel, flick, every path - while _lastSwitchTick, written only on success, never left its
            // initial value. The same hazard is commented in PlayerMotor (_overlapLastReport) and BossBrain
            // (pool.CooldownUntil); this instance was missed. Found by lane E3, 2026-09-20.
            if (_lastSwitchTick != long.MinValue && tick - _lastSwitchTick < _baseline.LockSwitchCooldownTicks) return false;
            ILockTarget next = Pick(tick, playerPos, preferredDirection, _target);
            if (next == null || ReferenceEquals(next, _target)) return false;
            _lastSwitchTick = tick;
            _target = next;
            _sightLostTick = long.MinValue;
            _publisher.Publish(new LockChanged(tick, next.Id, true, LockChangeReason.Switch));
            return true;
        }

        public void Unlock(long tick, LockChangeReason reason)
        {
            if (_target == null) return;
            CombatantId id = _target.Id;
            _target = null;
            _sightLostTick = long.MinValue;
            _publisher.Publish(new LockChanged(tick, id, false, reason));
        }

        /// <summary>Soft-lock candidate: the lockable target within <see cref="PlayerBaselineDefinition.SoftLockAngleDegrees"/> of the aim, nearest first.</summary>
        public ILockTarget SoftTarget(long tick, Vector3 playerPos, Vector3 aimWorld)
        {
            if (aimWorld.sqrMagnitude < 1e-6f) return null;
            ILockTarget best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _targets.Count; i++)
            {
                ILockTarget t = _targets[i];
                if (!t.IsLockable) continue;
                Vector3 to = t.LockPoint(tick) - playerPos;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist < 1e-4f) continue;
                if (dist > MaxLockDistanceMetres) continue;
                if (CapsuleMath.PlanarAngle(aimWorld, to) > _baseline.SoftLockAngleDegrees) continue;
                if (!HasSightLine(tick, playerPos, t)) continue;
                if (dist < bestDist) { bestDist = dist; best = t; }
            }
            return best;
        }

        /// <summary>
        /// Player chest to the target's lock point against ArenaSolid. Clear when no world is wired, so every fixture
        /// that predates D-024 behaves exactly as it did.
        /// </summary>
        public bool HasSightLine(long tick, Vector3 playerPosition, ILockTarget target)
        {
            if (target == null) return false;
            if (_world == null || _arenaSolidMask == 0) return true;
            Vector3 from = playerPosition + Vector3.up * _baseline.ChestHeight;
            return !_world.Linecast(from, target.LockPoint(tick), _arenaSolidMask);
        }

        private ILockTarget Pick(long tick, Vector3 playerPos, Vector3 preferredDirection, ILockTarget exclude)
        {
            ILockTarget best = null;
            int bestPriority = int.MinValue;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _targets.Count; i++)
            {
                ILockTarget t = _targets[i];
                if (!t.IsLockable || ReferenceEquals(t, exclude)) continue;
                Vector3 to = t.LockPoint(tick) - playerPos;
                to.y = 0f;
                // D-024d: the two rules that did not exist. Acquisition is the strict one — a target you cannot see, or
                // that is beyond the fight's own reach, is not a target; a HELD lock gets the hysteresis and the grace.
                if (to.magnitude > MaxLockDistanceMetres) continue;
                if (!HasSightLine(tick, playerPos, t)) continue;
                float score = preferredDirection.sqrMagnitude > 1e-6f ? CapsuleMath.PlanarAngle(preferredDirection, to) : to.magnitude;
                if (t.LockPriority > bestPriority || (t.LockPriority == bestPriority && score < bestScore))
                {
                    bestPriority = t.LockPriority;
                    bestScore = score;
                    best = t;
                }
            }
            return best;
        }
    }
}
