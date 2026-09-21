// Bellwrought.Bosses — the single authority for boss HP, Break, phase floors and invulnerability (SHARED_CONTRACTS §1, §5.2;
// A4 §2.4). Called by CombatResolver only. Never subtracts health on its own initiative; never reads input or time.
//
// D-6 (Wave D): BossHealth is also the object the scene roots hand to CombatWorld.Register, which makes it the boss's
// ICombatant - the one the resolver finds by id and the one HitDetection iterates. So it has to carry the ATTACKER face
// too, or a boss can be hit and can never hit back: HitDetection reaches attackers through IAttackTrackSource, and
// before Wave D the only object implementing it was the player's. One combatant object wearing every face is exactly
// how PlayerCombatant works. The faces themselves are the encounter's; this class forwards them.
using System;
using Bellwrought.Combat;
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

    public sealed class BossHealth : IDamageable, IBreakable, IAttackTrackSource, ISpawnsHostileVolumes
    {
        private readonly BossRuntime _rt;
        private readonly IBossBody _body;
        /// <summary>The same object as <see cref="_body"/> when it can attack (BossEncounter); null for a pose-only fake in tests.</summary>
        private readonly IAttackTrackSource _attacker;
        /// <summary>The same object again when it can also leave volumes behind (D-7); null for a pose-only fake.</summary>
        private readonly ISpawnsHostileVolumes _spawner;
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
            _attacker = body as IAttackTrackSource;
            _spawner = body as ISpawnsHostileVolumes;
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

        /// <summary>
        /// THE NO-FLINCH POSITION, KEPT — and no longer an empty method that could rot without anyone noticing.
        ///
        /// Bosses do not flinch from ordinary hits. <see cref="HasHyperarmorAgainst"/> answers true for every interrupt
        /// class, so CombatResolver has already collapsed the reaction to <see cref="ReactionKind.None"/> before this is
        /// called, and a hound that staggered out of its own lunge because the player tapped it would not be a Souls
        /// boss. A4 §0 ruled boss interrupts to Break / Impact / Death and nothing here changes that: no state moves, no
        /// window moves, no i-frame appears, the branch keeps running.
        ///
        /// What DID need fixing is that nothing visible happened either, because the presentation side was never
        /// attached (Wave F, F-1). That is fixed in TargetAnimationDriver, off <c>HitLanded</c>, which already carries
        /// the contact point, the interrupt class and the surface — a masked head-and-collar acknowledgement for an
        /// ordinary hit, the authored full-body reactions for Impact and Break. This method stays the authority on the
        /// RULE, and it now also does two things an empty body could not:
        ///
        ///   1. it counts any reaction the rules ever hand a boss, so a future change to HasHyperarmorAgainst or to
        ///      CombatResolver.ReactionFor becomes visible as a defect instead of being silently swallowed here;
        ///   2. it records the last acknowledged hit, which is what the EditMode tests assert against.
        /// </summary>
        public void ApplyReaction(ReactionKind kind, in KnockbackSpec knockback, Vector3 normal, in HitContext ctx)
        {
            LastReactionTick = ctx.Tick;
            LastReactionKind = kind;
            LastReactionNormal = normal;
            ReactionsReceived++;
            if (kind == ReactionKind.None) return;
            UnexpectedReactions++;
            if (UnexpectedReactions <= 3)
            {
                Debug.LogWarning("[Boss] " + _id + " was handed ReactionKind." + kind + " at tick " + ctx.Tick +
                    "; bosses are hyperarmoured against every interrupt class (A4 §0), so the rules and this method now disagree.");
            }
        }

        /// <summary>Tick of the last hit that reached <see cref="ApplyReaction"/>; -1 before the first.</summary>
        public long LastReactionTick { get; private set; } = -1L;
        /// <summary>Always <see cref="ReactionKind.None"/> while the hyperarmor rule holds; kept so a change is observable.</summary>
        public ReactionKind LastReactionKind { get; private set; }
        public Vector3 LastReactionNormal { get; private set; }
        public int ReactionsReceived { get; private set; }
        /// <summary>Non-zero means the rules produced a flinch for a boss — a design change, not a runtime condition.</summary>
        public int UnexpectedReactions { get; private set; }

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

        // ---- IAttackTrackSource (D-6). The boss's attacks reach the CombatResolver through the same HitDetection sweep the
        // player's weapons use: same broadphase, same sub-tick sub-sampling, same per-instance HasHit table, one Resolve call.
        // Everything here is the encounter's answer; BossHealth only wears the face, because it is the registered combatant.

        public AttackInstanceId CurrentInstance => _attacker != null ? _attacker.CurrentInstance : AttackInstanceId.None;
        /// <summary>Bosses never deal Break to the player: there is no player Break meter (D-009).</summary>
        public float BreakMultiplier => 1f;

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            if (_attacker != null) return _attacker.TryGetActiveAttack(out view);
            view = default;
            return false;
        }

        public AttackDefinition ActiveDefinition => _attacker != null ? _attacker.ActiveDefinition : null;
        public long ActiveAttackStartTick => _attacker != null ? _attacker.ActiveAttackStartTick : 0L;
        public AttackInstanceId ParentInstance => _attacker != null ? _attacker.ParentInstance : AttackInstanceId.None;
        public AttackInstanceId InstanceForWindow(int windowIndex) => _attacker != null ? _attacker.InstanceForWindow(windowIndex) : AttackInstanceId.None;

        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            if (_attacker != null) { _attacker.GetRootPose(tick, out position, out yawDegrees); return; }
            position = _body.SimPosition;
            yawDegrees = _body.FacingYawDegrees;
        }

        // ---- ISpawnsHostileVolumes (D-7). BossHealth is the object a scene root hands to CombatWorld.Register, so it is
        // also where the world reaches the encounter behind it. Same reason as the block above: it wears the face.
        void ISpawnsHostileVolumes.AttachCombatRegistry(ICombatantRegistry registry)
        {
            if (_spawner != null) _spawner.AttachCombatRegistry(registry);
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
            LastReactionTick = -1L;
            LastReactionKind = ReactionKind.None;
            LastReactionNormal = Vector3.zero;
            ReactionsReceived = 0;
            // UnexpectedReactions is deliberately NOT reset: it counts a rules defect, not a fight.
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
