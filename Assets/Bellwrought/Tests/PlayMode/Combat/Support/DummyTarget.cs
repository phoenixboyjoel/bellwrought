// Bellwrought.Tests.Combat.Support — a Break-Dummy-shaped boss stand-in: static hurtboxes, body volume, Break meter,
// zone multipliers, optional invulnerability/recovery flags. Emits BreakOccurred/BreakMeterChanged like a boss owner.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class DummyTarget : ICombatant, IDamageable, IBreakable, ILockTarget, IRecoveryStateProvider, IBodyOverlapResolver, IBossGuard
    {
        // IBossGuard (D-009 boss guard meter; off unless GuardActive is set)
        public bool GuardActive;
        public float GuardMeterValue = 110f;
        public float GuardArc = 125f;
        public float GuardResidual = 0.20f;
        public int GuardDamageCalls;
        public int GuardBrokenCalls;
        public float LastGuardDamage;

        public bool IsGuardActive(long tick) => GuardActive;
        public float GuardArcDegrees => GuardArc;
        public float GuardResidualFraction => GuardResidual;
        public float GuardMeter => GuardMeterValue;

        public float ApplyGuardDamage(float amount, in HitContext ctx)
        {
            GuardDamageCalls++;
            if (!GuardActive || GuardMeterValue <= 0f) return 0f;
            float applied = amount > GuardMeterValue ? GuardMeterValue : amount;
            GuardMeterValue -= applied;
            LastGuardDamage = applied;
            return applied;
        }

        public void OnGuardBroken(in HitContext ctx)
        {
            GuardBrokenCalls++;
            GuardActive = false;
        }
        private struct Hurtbox
        {
            public Capsule Local;
            public HurtZone Zone;
            public SurfaceFamily Surface;
            public bool Exposed;
        }

        private readonly List<Hurtbox> _hurtboxes = new List<Hurtbox>();
        private readonly IPresentationEventPublisher _publisher;
        private float _health;
        private float _breakMeter;

        public DummyTarget(CombatantId id, IPresentationEventPublisher publisher, float health = 1000f, float breakThreshold = 255f)
        {
            Id = id;
            _publisher = publisher;
            MaxHealth = health;
            _health = health;
            BreakThreshold = breakThreshold;
        }

        public CombatantId Id { get; }
        public Team Team { get; set; } = Team.Boss;
        public bool IsDead { get; private set; }
        public Vector3 SimPosition { get; set; }
        public float FacingYawDegrees { get; set; }
        public Vector3 ChestPoint => SimPosition + new Vector3(0f, ChestHeight, 0f);
        public float ChestHeight { get; set; } = 1.0f;
        public float BodyRadius { get; set; } = 0.6f;
        public float BodyHeight { get; set; } = 1.8f;
        public bool Invulnerable { get; set; }
        public bool InRecovery { get; set; }
        public InterruptClass HyperarmorUpTo { get; set; } = InterruptClass.Light;
        public bool HasHyperarmor { get; set; }
        public float MaxHealth { get; }
        public float Health => _health;
        public float BreakThreshold { get; set; }
        public float BreakMeter => _breakMeter;
        public bool BreakLocked { get; set; }
        public float PunishSeconds { get; set; } = 2.4f;
        public bool IsLockable { get; set; } = true;
        public int LockPriority { get; set; }
        public ZoneMultipliers HeadMultiplier { get; set; } = new ZoneMultipliers(1f, 1f);
        public ZoneMultipliers CrownMultiplier { get; set; } = new ZoneMultipliers(1.25f, 1.40f);
        public DamageReason RefuseWith { get; set; } = DamageReason.Ok;
        public float FloorHealth { get; set; } = -1f; // phase floor: damage clamps here and reports overflow

        // recorded calls
        public int HealthDamageCalls;
        public int BreakCalls;
        public int ReactionCalls;
        public int Breaks;
        public int OverlapReports;
        public float LastHealthDamage;
        public float LastBreakDamage;
        public ReactionKind LastReaction;
        public HitContext LastContext;

        public int HurtboxCount => _hurtboxes.Count;

        /// <summary>Adds a capsule in the dummy's local frame (+Z forward, yaw applied at query).</summary>
        public int AddHurtbox(Vector3 a, Vector3 b, float radius, HurtZone zone = HurtZone.Body, SurfaceFamily surface = SurfaceFamily.Flesh, bool exposed = true)
        {
            _hurtboxes.Add(new Hurtbox { Local = new Capsule(a, b, radius), Zone = zone, Surface = surface, Exposed = exposed });
            return _hurtboxes.Count - 1;
        }

        /// <summary>Standard humanoid: body capsule r 0.35 from 0.4 to 1.4 m and head r 0.2 at 1.55–1.7 m.</summary>
        public void AddHumanoidHurtboxes()
        {
            AddHurtbox(new Vector3(0f, 0.4f, 0f), new Vector3(0f, 1.4f, 0f), 0.35f, HurtZone.Body, SurfaceFamily.Flesh);
            AddHurtbox(new Vector3(0f, 1.55f, 0f), new Vector3(0f, 1.7f, 0f), 0.2f, HurtZone.Head, SurfaceFamily.Bone);
        }

        public void SetExposed(int index, bool exposed)
        {
            Hurtbox h = _hurtboxes[index];
            h.Exposed = exposed;
            _hurtboxes[index] = h;
        }

        public bool IsInvulnerable(long tick) => Invulnerable;
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => HasHyperarmor && cls <= HyperarmorUpTo;

        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            Hurtbox h = _hurtboxes[index];
            zone = h.Zone;
            surface = h.Surface;
            if (!h.Exposed)
            {
                capsule = new Capsule(SimPosition, SimPosition, 0f);
                return;
            }
            capsule = CapsuleMath.ToWorld(in h.Local, SimPosition, FacingYawDegrees);
        }

        public void GetBodyVolume(long tick, out Capsule capsule)
        {
            capsule = new Capsule(SimPosition + new Vector3(0f, BodyRadius, 0f), SimPosition + new Vector3(0f, BodyHeight - BodyRadius, 0f), BodyRadius);
        }

        public ZoneMultipliers ZoneMultiplier(HurtZone zone)
        {
            switch (zone)
            {
                case HurtZone.Head: return HeadMultiplier;
                case HurtZone.Crown: return CrownMultiplier;
                default: return ZoneMultipliers.One;
            }
        }

        public DamageResult ApplyHealthDamage(float amount, in HitContext ctx)
        {
            HealthDamageCalls++;
            LastContext = ctx;
            if (RefuseWith != DamageReason.Ok) return DamageResult.Refused(RefuseWith);
            if (IsDead) return DamageResult.Refused(DamageReason.Dead);
            float floor = FloorHealth >= 0f ? FloorHealth : 0f;
            float applied = amount;
            float overflow = 0f;
            if (_health - amount < floor)
            {
                applied = _health - floor;
                overflow = amount - applied;
            }
            _health -= applied;
            LastHealthDamage = applied;
            return new DamageResult(applied, 0f, overflow, overflow > 0f && floor > 0f ? DamageReason.ThresholdLocked : DamageReason.Ok, ctx.HurtboxIndex);
        }

        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx)
        {
            ReactionCalls++;
            LastReaction = kind;
        }

        public void MarkDead(in HitContext ctx)
        {
            IsDead = true;
        }

        public float ApplyBreak(float amount, in HitContext ctx)
        {
            BreakCalls++;
            if (BreakLocked) return 0f;
            LastBreakDamage = amount;
            float before = _breakMeter;
            _breakMeter += amount;
            _publisher.Publish(new BreakMeterChanged(ctx.Tick, Id, _breakMeter, BreakThreshold, before < BreakThreshold * 0.1f && _breakMeter >= BreakThreshold * 0.1f));
            if (_breakMeter >= BreakThreshold)
            {
                Breaks++;
                BreakLocked = true;
                _breakMeter = 0f;
                _publisher.Publish(new BreakOccurred(ctx.Tick, Id, PunishSeconds, ctx.Instance));
            }
            return amount;
        }

        public Vector3 LockPoint(long tick) => SimPosition + new Vector3(0f, 1.0f, 0f);
        public bool IsInRecoveryOrStagger(long tick) => InRecovery || BreakLocked;

        public void OnBodyOverlapPersisting(CombatantId player, float seconds)
        {
            OverlapReports++;
        }
    }
}
