// Bellwrought.Capture — invariants evaluated every tick against the EventLedger (A6 §3.1/§3.3). A violation becomes a frame
// flag; the scenario continues so every failure is collected. Flags reuse the analyzer's names where one exists
// (DOUBLE_HIT, BRANCH_SWITCH, HITSTOP_DRIFT); the rest are INVARIANT_* and still fail contactPass (analyzer merges frame flags).
using System.Collections.Generic;
using UnityEngine;

namespace Bellwrought.Capture
{
    public sealed class InvariantContext
    {
        public EventLedger Ledger;
        public long Tick;
        public ICombatant Player;
        public ICombatant Target;
        public float MaxStamina = 100f;
        public float MaxToll = 100f;
        /// <summary>Metres a combatant may move in one tick before it counts as a teleport (dodge 3.35 m / 0.62 s ≈ 0.09 m/tick; 1.0 is generous).</summary>
        public float MaxMetresPerTick = 1.0f;
    }

    public abstract class ScenarioInvariant
    {
        public abstract string Name { get; }
        public abstract string Flag { get; }
        public int Violations { get; protected set; }
        /// <summary>True when the last Check found a violation (the writer adds Flag to the frame).</summary>
        public bool ViolatedThisTick { get; protected set; }

        public virtual void Begin(InvariantContext ctx) { }

        public void Check(InvariantContext ctx)
        {
            ViolatedThisTick = Evaluate(ctx);
            if (ViolatedThisTick) Violations++;
        }

        protected abstract bool Evaluate(InvariantContext ctx);

        public static readonly string[] KnownNames =
        {
            "HealthNeverBelowZero", "TickMonotonic", "OneHitPerInstance", "StaminaInRange", "TollInRange", "NoTeleport", "NoBranchSwitch", "HitStopDrift",
        };

        public static ScenarioInvariant Create(string name)
        {
            switch (name)
            {
                case "HealthNeverBelowZero": return new HealthNeverBelowZero();
                case "TickMonotonic": return new TickMonotonic();
                case "OneHitPerInstance": return new OneHitPerInstance();
                case "StaminaInRange": return new StaminaInRange();
                case "TollInRange": return new TollInRange();
                case "NoTeleport": return new NoTeleport();
                case "NoBranchSwitch": return new NoBranchSwitch();
                case "HitStopDrift": return new HitStopDrift();
                default: return null;
            }
        }

        public static ScenarioInvariant[] CreateAll(string[] names, List<string> unknown)
        {
            List<ScenarioInvariant> list = new List<ScenarioInvariant>();
            if (names != null)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    ScenarioInvariant inv = Create(names[i]);
                    if (inv == null) { if (unknown != null) unknown.Add(names[i]); continue; }
                    list.Add(inv);
                }
            }
            return list.ToArray();
        }
    }

    public sealed class HealthNeverBelowZero : ScenarioInvariant
    {
        public override string Name => "HealthNeverBelowZero";
        public override string Flag => "INVARIANT_HEALTH_BELOW_ZERO";
        protected override bool Evaluate(InvariantContext ctx)
        {
            List<HealthChanged> h = ctx.Ledger.Healths;
            for (int i = 0; i < h.Count; i++) if (h[i].Current < -0.001f) return true;
            return false;
        }
    }

    public sealed class TickMonotonic : ScenarioInvariant
    {
        public override string Name => "TickMonotonic";
        public override string Flag => "INVARIANT_TICK_NOT_MONOTONIC";
        private long _last = -1;
        public override void Begin(InvariantContext ctx) { _last = -1; }
        protected override bool Evaluate(InvariantContext ctx)
        {
            bool bad = _last >= 0 && ctx.Tick != _last + 1;
            _last = ctx.Tick;
            return bad;
        }
    }

    /// <summary>One outcome per (attack instance, target); a second HitLanded/Guarded/PerfectGuarded for the pair is a DOUBLE_HIT.</summary>
    public sealed class OneHitPerInstance : ScenarioInvariant
    {
        public override string Name => "OneHitPerInstance";
        public override string Flag => "DOUBLE_HIT";
        private readonly HashSet<long> _seen = new HashSet<long>();
        public override void Begin(InvariantContext ctx) { _seen.Clear(); }
        protected override bool Evaluate(InvariantContext ctx)
        {
            bool bad = false;
            EventLedger l = ctx.Ledger;
            for (int i = 0; i < l.Landed.Count; i++) bad |= !_seen.Add(Key(l.Landed[i].Instance, l.Landed[i].Target));
            for (int i = 0; i < l.Guards.Count; i++) bad |= !_seen.Add(Key(l.Guards[i].Instance, l.Guards[i].Target));
            for (int i = 0; i < l.Perfects.Count; i++) bad |= !_seen.Add(Key(l.Perfects[i].Instance, l.Perfects[i].Target));
            return bad;
        }
        public static long Key(AttackInstanceId instance, CombatantId target)
        {
            return unchecked((long)(instance.Value ^ ((ulong)(uint)target.Value * 0x9E3779B97F4A7C15UL)));
        }
    }

    public sealed class StaminaInRange : ScenarioInvariant
    {
        public override string Name => "StaminaInRange";
        public override string Flag => "INVARIANT_STAMINA_RANGE";
        protected override bool Evaluate(InvariantContext ctx)
        {
            List<StaminaChanged> s = ctx.Ledger.Staminas;
            for (int i = 0; i < s.Count; i++) if (s[i].Current < -0.001f || s[i].Current > ctx.MaxStamina + 0.001f) return true;
            return false;
        }
    }

    public sealed class TollInRange : ScenarioInvariant
    {
        public override string Name => "TollInRange";
        public override string Flag => "INVARIANT_TOLL_RANGE";
        protected override bool Evaluate(InvariantContext ctx)
        {
            List<TollChanged> t = ctx.Ledger.Tolls;
            for (int i = 0; i < t.Count; i++) if (t[i].Current < -0.001f || t[i].Current > ctx.MaxToll + 0.001f) return true;
            return false;
        }
    }

    public sealed class NoTeleport : ScenarioInvariant
    {
        public override string Name => "NoTeleport";
        public override string Flag => "INVARIANT_TELEPORT";
        private Vector3 _lastPlayer, _lastTarget;
        private bool _has;
        public override void Begin(InvariantContext ctx) { _has = false; }
        protected override bool Evaluate(InvariantContext ctx)
        {
            if (ctx.Player == null && ctx.Target == null) return false;
            Vector3 p = ctx.Player != null ? ctx.Player.SimPosition : Vector3.zero;
            Vector3 t = ctx.Target != null ? ctx.Target.SimPosition : Vector3.zero;
            bool bad = false;
            if (_has)
            {
                if (ctx.Player != null && (p - _lastPlayer).magnitude > ctx.MaxMetresPerTick) bad = true;
                if (ctx.Target != null && (t - _lastTarget).magnitude > ctx.MaxMetresPerTick) bad = true;
            }
            _lastPlayer = p; _lastTarget = t; _has = true;
            return bad;
        }
    }

    /// <summary>The boss attack id must not change between TelegraphStarted and the next Recover/Acquire (A4 §3.2; A6 BRANCH_SWITCH).</summary>
    public sealed class NoBranchSwitch : ScenarioInvariant
    {
        public override string Name => "NoBranchSwitch";
        public override string Flag => "BRANCH_SWITCH";
        private int _committedHash;
        private bool _committed;
        public override void Begin(InvariantContext ctx) { _committed = false; }
        protected override bool Evaluate(InvariantContext ctx)
        {
            EventLedger l = ctx.Ledger;
            bool bad = false;
            for (int i = 0; i < l.Telegraphs.Count; i++)
            {
                if (!l.IsTarget(l.Telegraphs[i].Boss)) continue;
                _committedHash = l.Telegraphs[i].AttackIdHash;
                _committed = true;
            }
            if (_committed)
            {
                for (int i = 0; i < l.Attacks.Count; i++)
                {
                    if (l.IsTarget(l.Attacks[i].Attacker) && l.Attacks[i].AttackIdHash != _committedHash) bad = true;
                }
                for (int i = 0; i < l.HitboxOn.Count; i++)
                {
                    if (l.IsTarget(l.HitboxOn[i].Owner) && l.HitboxOn[i].AttackIdHash != _committedHash) bad = true;
                }
            }
            for (int i = 0; i < l.BossStates.Count; i++)
            {
                if (!l.IsTarget(l.BossStates[i].Boss)) continue;
                BossState to = l.BossStates[i].To;
                if (to == BossState.Recover || to == BossState.Acquire || to == BossState.Reposition || to == BossState.Stagger || to == BossState.PhaseTransition || to == BossState.Death) _committed = false;
            }
            return bad;
        }
    }

    /// <summary>A hit-stop request must land on the outcome tick or the one after it (A6 HITSTOP_DRIFT).</summary>
    public sealed class HitStopDrift : ScenarioInvariant
    {
        public override string Name => "HitStopDrift";
        public override string Flag => "HITSTOP_DRIFT";
        private long _lastOutcomeTick = long.MinValue;
        public override void Begin(InvariantContext ctx) { _lastOutcomeTick = long.MinValue; }
        protected override bool Evaluate(InvariantContext ctx)
        {
            EventLedger l = ctx.Ledger;
            if (l.Landed.Count > 0 || l.Perfects.Count > 0 || l.Guards.Count > 0) _lastOutcomeTick = ctx.Tick;
            for (int i = 0; i < l.HitStops.Count; i++)
            {
                if (l.HitStops[i].Seconds <= 0f) continue;
                if (_lastOutcomeTick == long.MinValue || ctx.Tick - _lastOutcomeTick > 1) return true;
            }
            return false;
        }
    }
}
