// Bellwrought.Bosses — the single authority for boss HP, Break, phase floors and invulnerability (SHARED_CONTRACTS §1, §5.2;
// A4 §2.4). Called by CombatResolver only. Never subtracts health on its own initiative; never reads input or time.
using System;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>Body pose the health object needs for ICombatant (implemented by BossEncounter; a planar fake in tests).</summary>
    public interface IBossBody
    {
        Vector3 SimPosition { get; }
        float FacingYawDegrees { get; }
        Vector3 ChestPoint { get; }
        int HurtboxCount { get; }
        void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface, out float healthMultiplier, out float breakMultiplier);
        void GetBodyVolume(long tick, out Capsule capsule);
        long CurrentTick { get; }
    }

    public sealed class BossHealth : IDamageable, IBreakable
    {
        private readonly BossRuntime _rt;
        private readonly IBossBody _body;
        private readonly BreakMeterModel _break;
        private readonly BossStateMachine _machine;
        private readonly IPresentationEventPublisher _publisher;
        private readonly CombatantId _id;
        private float _health;
        private float _floor;
        private bool _thresholdLocked;
        private bool _dead;
        private int _phase;

        public BossHealth(BossRuntime runtime, IBossBody body, BreakMeterModel breakMeter, BossStateMachine machine, CombatantId id, IPresentationEventPublisher publisher)
        {
            _rt = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _body = body ?? throw new ArgumentNullException(nameof(body));
            _break = breakMeter ?? throw new ArgumentNullException(nameof(breakMeter));
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _id = id;
            _publisher = publisher;
            Reset();
        }

        // ---- ICombatant
        public CombatantId Id => _id;
        public Team Team => Team.Boss;
        public bool IsDead => _dead;
        public Vector3 SimPosition => _body.SimPosition;
        public float FacingYawDegrees => _body.FacingYawDegrees;
        public Vector3 ChestPoint => _body.ChestPoint;
        public bool IsInvulnerable(long tick) => !_machine.DamageAccepting || _dead;
        /// <summary>Bosses resist Light interruptions everywhere; Medium during Attack (committed swings finish); Heavy/Grab never interrupt a boss (interrupt classes are Break/Impact/Death only, A4 §0).</summary>
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => true;
        public int HurtboxCount => _body.HurtboxCount;
        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            float hm, bm;
            _body.GetHurtbox(index, tick, subTick, out capsule, out zone, out surface, out hm, out bm);
        }
        public void GetBodyVolume(long tick, out Capsule capsule) => _body.GetBodyVolume(tick, out capsule);

        // ---- IDamageable
        public float Health => _health;
        public float MaxHealth => _rt.MaxHealth;
        /// <summary>Absolute HP the current phase clamps to (0 in the last phase).</summary>
        public float Floor => _floor;
        public bool ThresholdLocked => _thresholdLocked;
        public int PhaseIndex => _phase;

        public ZoneMultipliers ZoneMultiplier(HurtZone zone)
        {
            // Hurtbox-level multipliers are applied by hurtbox index in ApplyHealthDamage via the HitContext; the zone
            // multiplier carries the riposte weak-point bonus (Morrowfang head/shoulder 1.15× first 1.4 s).
            float health = 1f;
            if (zone == HurtZone.Head || zone == HurtZone.Shoulder || zone == HurtZone.WeakPoint) health = _break.WeakPointHealthMultiplier(_body.CurrentTick);
            return new ZoneMultipliers(health, 1f);
        }

        public DamageResult ApplyHealthDamage(float amount, in HitContext ctx)
        {
            if (_dead) return DamageResult.Refused(DamageReason.Dead);
            if (!_machine.DamageAccepting) return DamageResult.Refused(DamageReason.Invulnerable);
            if (_thresholdLocked) return DamageResult.Refused(DamageReason.ThresholdLocked);
            if (amount <= 0f) return new DamageResult(0f, 0f, 0f, DamageReason.Ok, ctx.HurtboxIndex);

            float requested = amount * HurtboxHealthMultiplier(ctx.HurtboxIndex);
            float room = _health - _floor;
            float applied = requested < room ? requested : room;
            if (applied < 0f) applied = 0f;
            float previous = _health;
            _health -= applied;
            float overflow = requested - applied;
            if (_publisher != null && applied > 0f) _publisher.Publish(new HealthChanged(ctx.Tick, _id, previous, _health, HealthSource.Hit));
            if (_health <= _floor + 1e-4f && _floor > 0f)
            {
                _health = _floor;
                _thresholdLocked = true;
                _break.SetExternalLock(true);
                _machine.NotifyThresholdReached(ctx.Tick);
            }
            return new DamageResult(applied, 0f, overflow, DamageReason.Ok, ctx.HurtboxIndex);
        }

        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx)
        {
            // Bosses never flinch from ordinary hits (interrupt classes Break/Impact/Death only). Presentation reads HitLanded.
        }

        public void MarkDead(in HitContext ctx)
        {
            if (_dead) return;
            if (_floor > 0f) return;   // death only when the floor is 0 (A4 §2.4)
            _dead = true;
            _health = 0f;
            _machine.NotifyDeath(ctx.Tick);
        }

        // ---- IBreakable
        public float BreakMeter => _break.Meter;
        public float BreakThreshold => _break.Threshold;
        public bool BreakLocked => _break.Locked || !_machine.DamageAccepting || _thresholdLocked;

        public float ApplyBreak(float amount, in HitContext ctx)
        {
            if (_dead || BreakLocked || amount <= 0f) return 0f;
            float requested = amount * HurtboxBreakMultiplier(ctx.HurtboxIndex);
            bool crossed;
            float applied = _break.Apply(requested, ctx.Tick, out crossed);
            if (applied <= 0f) return 0f;
            if (_publisher != null) _publisher.Publish(new BreakMeterChanged(ctx.Tick, _id, _break.Meter, _break.Threshold, _break.HasContributed && _break.Meter == applied));
            if (crossed)
            {
                _machine.CountBreak();
                if (_publisher != null) _publisher.Publish(new BreakOccurred(ctx.Tick, _id, (float)(_rt.Break.RiposteTicks * Sim.FixedDeltaD), ctx.Instance));
                _machine.NotifyBreak(ctx.Tick);
            }
            return applied;
        }

        // ---- phase / lifecycle (encounter-side)

        /// <summary>Called by the encounter when the machine enters a phase: the new floor is the next phase's entry HP.</summary>
        public void EnterPhase(int phaseIndex, bool snapHealthToEntry)
        {
            _phase = phaseIndex;
            PhaseRuntime p = _rt.Phases[phaseIndex];
            _floor = p.NextEntryAbsoluteHp;
            _thresholdLocked = false;
            if (snapHealthToEntry) _health = p.EntryAbsoluteHp;
            if (_health < _floor) _health = _floor;
        }

        /// <summary>Scenario: set health directly (ScenarioBoss.health); clamped to [floor, entry].</summary>
        public void SetHealth(float value)
        {
            PhaseRuntime p = _rt.Phases[_phase];
            if (value > p.EntryAbsoluteHp) value = p.EntryAbsoluteHp;
            if (value < _floor) value = _floor;
            _health = value;
        }

        public void Reset()
        {
            _dead = false;
            _phase = 0;
            _health = _rt.MaxHealth;
            _floor = _rt.Phases[0].NextEntryAbsoluteHp;
            _thresholdLocked = false;
        }

        private float HurtboxHealthMultiplier(int index)
        {
            if (index < 0 || index >= _body.HurtboxCount) return 1f;
            Capsule c; HurtZone z; SurfaceFamily s; float hm, bm;
            _body.GetHurtbox(index, _body.CurrentTick, 0f, out c, out z, out s, out hm, out bm);
            return hm <= 0f ? 1f : hm;
        }

        private float HurtboxBreakMultiplier(int index)
        {
            if (index < 0 || index >= _body.HurtboxCount) return 1f;
            Capsule c; HurtZone z; SurfaceFamily s; float hm, bm;
            _body.GetHurtbox(index, _body.CurrentTick, 0f, out c, out z, out s, out hm, out bm);
            return bm <= 0f ? 1f : bm;
        }
    }
}
