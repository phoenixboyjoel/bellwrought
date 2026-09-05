// Bellwrought.Player — hard-lock target state (SHARED_CONTRACTS §3: toggle and target switch mutate LockState in Player;
// camera subscribes to LockChanged and never writes it).
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class LockState
    {
        private readonly PlayerBaselineDefinition _baseline;
        private readonly IPresentationEventPublisher _publisher;
        private readonly List<ILockTarget> _targets = new List<ILockTarget>(4);
        private ILockTarget _target;
        private long _lastSwitchTick = long.MinValue;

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

        public void RegisterTarget(ILockTarget target)
        {
            if (target == null) return;
            if (!_targets.Contains(target)) _targets.Add(target);
        }

        public void UnregisterTarget(ILockTarget target, long tick)
        {
            if (_targets.Remove(target) && ReferenceEquals(_target, target)) Unlock(tick, LockChangeReason.TargetInvalid);
        }

        /// <summary>Per tick: drop a lock whose target stopped being lockable (death, EncounterComplete).</summary>
        public void Tick(long tick)
        {
            if (_target != null && !_target.IsLockable) Unlock(tick, LockChangeReason.TargetInvalid);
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
            _publisher.Publish(new LockChanged(tick, best.Id, true, LockChangeReason.Toggle));
        }

        /// <summary>Target switch (duo): next lockable target, 250 ms cooldown from BALANCE/A3 §3.2.</summary>
        public bool Switch(long tick, Vector3 playerPos, Vector3 preferredDirection)
        {
            if (_target == null) return false;
            if (tick - _lastSwitchTick < _baseline.LockSwitchCooldownTicks) return false;
            ILockTarget next = Pick(tick, playerPos, preferredDirection, _target);
            if (next == null || ReferenceEquals(next, _target)) return false;
            _lastSwitchTick = tick;
            _target = next;
            _publisher.Publish(new LockChanged(tick, next.Id, true, LockChangeReason.Switch));
            return true;
        }

        public void Unlock(long tick, LockChangeReason reason)
        {
            if (_target == null) return;
            CombatantId id = _target.Id;
            _target = null;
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
                if (CapsuleMath.PlanarAngle(aimWorld, to) > _baseline.SoftLockAngleDegrees) continue;
                if (dist < bestDist) { bestDist = dist; best = t; }
            }
            return best;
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
