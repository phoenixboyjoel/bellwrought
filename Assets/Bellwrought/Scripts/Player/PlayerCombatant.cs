// Bellwrought.Player — the player's face toward the combat kernel: every Contracts/Combat interface the resolver,
// HitDetection and bosses consume, delegating to the state machine (state), motor (pose), resources (pools).
// IPlayerObservable exposes committed state only; no input type appears here (A4 CR-4).
using System;
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class PlayerCombatant : ICombatant, IDamageable, IGuardSource, IAttackTrackSource, IPlayerObservable, ITollAccount,
        IAttackFeedback, IDeflectStance, IGuardOutcomeReceiver
    {
        private readonly CombatantId _id;
        private readonly PlayerBaselineDefinition _baseline;
        private readonly CombatRulesDefinition _rules;
        private readonly PlayerStateMachine _state;
        private readonly PlayerMotor _motor;
        private readonly PlayerResources _resources;

        public PlayerCombatant(CombatantId id, PlayerBaselineDefinition baseline, CombatRulesDefinition rules, PlayerStateMachine state, PlayerMotor motor, PlayerResources resources)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (motor == null) throw new ArgumentNullException(nameof(motor));
            if (resources == null) throw new ArgumentNullException(nameof(resources));
            _id = id; _baseline = baseline; _rules = rules; _state = state; _motor = motor; _resources = resources;
        }

        // ICombatant
        public CombatantId Id => _id;
        public Team Team => Team.Player;
        public bool IsDead => _resources.IsDead;
        public Vector3 SimPosition => _motor.Position;
        public float FacingYawDegrees => _motor.Yaw;
        public Vector3 ChestPoint => _motor.ChestPoint;
        public bool IsInvulnerable(long tick) => _state.IsInvulnerable(tick);
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => _state.HasHyperarmorAgainst(cls, tick);
        public int HurtboxCount => 2;

        /// <summary>Two static capsules on the interpolated root pose: body (r 0.32) and head (r 0.18), BALANCE/A3 §5.2.</summary>
        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            Vector3 p0, p1; float y0, y1;
            _motor.GetRootPose(tick, out p0, out y0);
            _motor.GetRootPose(tick + 1, out p1, out y1);
            Vector3 root = subTick <= 0f ? p0 : Vector3.LerpUnclamped(p0, p1, subTick > 1f ? 1f : subTick);
            float bodyR = _baseline.HurtboxBodyRadius;
            float headR = _baseline.HurtboxHeadRadius;
            float h = _baseline.CapsuleHeight;
            if (index == 0)
            {
                capsule = new Capsule(root + new Vector3(0f, bodyR + 0.05f, 0f), root + new Vector3(0f, h - headR * 2f - bodyR * 0.5f, 0f), bodyR);
                zone = HurtZone.Body;
                surface = SurfaceFamily.Cloth;
            }
            else if (index == 1)
            {
                capsule = new Capsule(root + new Vector3(0f, h - headR * 1.6f, 0f), root + new Vector3(0f, h - headR, 0f), headR);
                zone = HurtZone.Head;
                surface = SurfaceFamily.Flesh;
            }
            else
            {
                capsule = new Capsule(root, root, 0f);
                zone = HurtZone.Body;
                surface = SurfaceFamily.Cloth;
            }
        }

        public void GetBodyVolume(long tick, out Capsule capsule)
        {
            Vector3 p; float y;
            _motor.GetRootPose(tick, out p, out y);
            capsule = new Capsule(p + new Vector3(0f, _motor.Radius, 0f), p + new Vector3(0f, _motor.Height - _motor.Radius, 0f), _motor.Radius);
        }

        // IDamageable
        public float Health => _resources.Health;
        public float MaxHealth => _resources.MaxHealth;
        public ZoneMultipliers ZoneMultiplier(HurtZone zone) => ZoneMultipliers.One;
        public DamageResult ApplyHealthDamage(float amount, in HitContext ctx) => _resources.ApplyHealthDamage(amount, in ctx);
        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx) => _state.ApplyReaction(kind, in knockback, normal, in ctx);
        public void MarkDead(in HitContext ctx) => _state.MarkDead(in ctx);

        // IGuardSource
        public bool IsGuarding => _state.IsGuardingState;
        public float GuardArcDegrees => _rules.GuardArcDegrees;
        public float GuardStability => _state.Weapon != null ? _state.Weapon.GuardStability : 1f;
        public float PerfectGuardStaminaScale => _rules.PerfectGuardStaminaScale;
        public long GuardPressTick => _state.GuardPressTick;
        public float Stamina => _resources.Stamina;
        public void ApplyStaminaDamage(float amount, in HitContext ctx) => _resources.ApplyStaminaDamage(amount, ctx.Tick);
        public void GuardBreak(in HitContext ctx) => _state.GuardBreak();
        public void OpenCounterWindow(int attackIdHash, in HitContext ctx) => _state.OpenCounterWindow(attackIdHash);

        // IAttackSource / IAttackTrackSource
        public AttackInstanceId CurrentInstance => _state.Instance;
        public float BreakMultiplier => _state.Weapon != null ? _state.Weapon.BreakMultiplier : 1f;
        public bool TryGetActiveAttack(out ActiveAttackView view) => _state.TryGetActiveAttack(out view);
        public AttackDefinition ActiveDefinition => _state.ActiveDefinition;
        public long ActiveAttackStartTick => _state.AttackStartTick;
        public AttackInstanceId ParentInstance => _state.Instance;
        public AttackInstanceId InstanceForWindow(int windowIndex) => _state.InstanceForWindow(windowIndex);
        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees) => _motor.GetRootPose(tick, out position, out yawDegrees);

        // IPlayerObservable
        public Vector3 Forward => _motor.Forward;
        public Vector3 Velocity => _motor.Velocity;
        public PlayerCommittedState State => _state.Committed;
        public long StateEnteredTick => _state.EnteredTick;
        public bool GuardActive => _state.IsGuardingState;
        public bool IsInIFrames => _state.IsInIFrames(_state.Now);
        public int GuardStreak4s => _state.GuardStreak4s;
        public float RetreatDistanceLast1_5s => _state.RetreatDistanceLast1_5s;
        public int RecentActionCount => _state.RecentActionCount;
        public RecentAction GetRecentAction(int index) => _state.GetRecentAction(index);

        // ITollAccount
        public float OnPerfectGuard(InterruptClass severity, AttackInstanceId instance, long tick) => _resources.OnPerfectGuard(severity, instance, tick);
        public float OnBreakCaused(AttackInstanceId byInstance, long tick) => _resources.OnBreakCaused(byInstance, tick);
        public float OnCloseCall(AttackInstanceId instance, long tick) => _resources.OnCloseCall(instance, tick);
        public float OnOwnHitLanded(AttackDefinition attack, AttackInstanceId instance, bool targetInRecoveryOrStagger, long tick) => _resources.OnOwnHitLanded(attack, instance, targetInRecoveryOrStagger, tick);
        public void OnCleanDodge(AttackInstanceId instance, long tick) => _resources.OnCleanDodge(instance, tick);

        // IAttackFeedback / IDeflectStance / IGuardOutcomeReceiver
        public void OnOwnAttackOutcome(in HitRequest request, HitOutcome outcome, float healthApplied, float breakApplied) => _state.OnOwnAttackOutcome(in request, outcome, healthApplied, breakApplied);
        public bool IsDeflectStanceActive(long tick) => _state.IsDeflectStanceActive(tick);
        public void OnStanceDeflected(in HitRequest request) => _state.OnStanceDeflected(in request);
        public void OnGuardOutcome(HitOutcome outcome, in HitContext context) => _state.OnGuardOutcome(outcome, in context);
    }
}
