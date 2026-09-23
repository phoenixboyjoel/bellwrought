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
    /// <summary>
    /// A body that can be pushed (Wave H, lane H2). Optional: <see cref="BossHealth"/> takes it off the body it is
    /// given, and falls back to the encounter's own <c>BossMotor</c> when the body is a <see cref="BossEncounter"/>.
    /// Implementing this on a future warden is the supported way to take the push somewhere other than the motor.
    /// <paramref name="delta"/> is a planar metres-per-tick step; the return value is true on wall contact.
    /// </summary>
    public interface IBossDisplaceable
    {
        bool Displace(Vector3 delta);
    }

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
        /// <summary>The thing a knockback pushes (Wave H). Null for a pose-only fake with no motor behind it.</summary>
        private readonly IBossDisplaceable _push;
        private float _health;
        private float _floor;
        private bool _thresholdLocked;
        private bool _dead;
        private int _phase;

        // ---- knockback (Wave H, lane H2). See ApplyReaction.
        private Vector3 _kbDirection;
        private float _kbMetresPerTick;
        private long _kbStartTick = long.MinValue;
        private int _kbHoldTicks;
        private int _kbDecayTicks;
        private long _kbLastAppliedTick = long.MinValue;
        private ICombatClock _kbClock;

        public BossHealth(BossRuntime runtime, IBossBody body, BreakMeterModel breakMeter, BossStateMachine machine, CombatantId id, IPresentationEventPublisher publisher)
        {
            _rt = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _body = body ?? throw new ArgumentNullException(nameof(body));
            _attacker = body as IAttackTrackSource;
            _spawner = body as ISpawnsHostileVolumes;
            _push = body as IBossDisplaceable;
            if (_push == null)
            {
                // The body IS the encounter in every shipped configuration, and the encounter already exposes the one
                // object that may move a boss. Going through BossMotor.Displace means the push is clamped to the arena
                // by the same code every other boss displacement uses - it cannot shove the hound through a wall.
                BossEncounter encounter = body as BossEncounter;
                if (encounter != null) _push = new MotorDisplacer(encounter);
            }
            _break = breakMeter ?? throw new ArgumentNullException(nameof(breakMeter));
            _machine = machine ?? throw new ArgumentNullException(nameof(machine));
            _id = id;
            _publisher = publisher;
            Reset();
        }

        private sealed class MotorDisplacer : IBossDisplaceable
        {
            private readonly BossEncounter _encounter;
            public MotorDisplacer(BossEncounter encounter) { _encounter = encounter; }
            public bool Displace(Vector3 delta)
            {
                BossMotor motor = _encounter != null ? _encounter.Motor : null;
                return motor != null && motor.Displace(delta);
            }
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
            // THE KNOCKBACK IS NOT A FLINCH, AND WAS BEING THROWN AWAY BY THE FLINCH RULE (Wave H, SOULSLIKE_SPEC §5.3).
            // It is applied BEFORE the ReactionKind.None return, because "this boss does not flinch" and "this boss
            // cannot be pushed" are two different statements and only the first one is the design.
            BeginKnockback(in knockback, normal, ctx.Tick);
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

        // ---------------------------------------------------------------- knockback (Wave H, lane H2)
        //
        // THE DEFECT: `ApplyReaction` returned on ReactionKind.None before it ever looked at the KnockbackSpec the
        // resolver hands it (CombatResolver.cs:517-519 passes `attack.Knockback` unconditionally). Bosses are
        // hyperarmoured against every interrupt class, so the reaction is ALWAYS None, so the knockback authored on
        // `maul.utility` (0.50 m / 0.15 s, "Shove") and `glaive.utility` (0.40 m / 0.20 s) reached this method and was
        // discarded on every single hit. The player could not push the boss at all, ever.
        //
        // THE SHAPE. RESEARCH_impact_feel.md §7: DS3's KNOCKBACK_PARAM_ST is not one impulse but eleven named classes,
        // each with a `*_ContTime` (how long the velocity is HELD) and a `*_decTime` (how long it DECAYS). "A knockback
        // that holds for 120 ms and then decays over 200 ms reads as force; one that is applied and immediately damped
        // reads as a nudge." The player's own side does not have this - `PlayerMotor.BeginKnockback` integrates
        // linearly at a flat mean speed, and ImpactProfile's header reports that as a motor limitation - so this is the
        // first place in the project where the push has a shape.
        //
        // THE SPLIT, DERIVED. The metres and the seconds are ALREADY AUTHORED per attack; the only new number is where
        // the hold ends. It is 0.35 of the push, which is the authored hold fraction of the project's own hurt
        // animation vocabulary (`Tools/blender/player/unfinished_anim.py`, quoted in ImpactProfile's header):
        //     unfinished_hurt_front     hold key  6 of 17 ticks = 0.353
        //     unfinished_hurt_knockdown down key 34 of 96 ticks = 0.354
        // The two agree to 0.001, and ImpactProfile already derives its push DURATIONS from exactly these keys. So:
        //     maul.utility   9 ticks -> hold 3, decay 6   -> 0.50 m at a mean 5.0 m/s while held
        //     glaive.utility 12 ticks -> hold 4, decay 8  -> 0.40 m at a mean 3.0 m/s while held
        // Total distance is conserved exactly: metres = v*hold + v*decay/2, so v = metres / (hold + decay/2). NO
        // AUTHORED METRE OR SECOND MOVED; the same distance is simply spent front-loaded instead of flat.
        //
        // WHERE IT IS INTEGRATED. `TickKnockback` runs on ICombatClock.OnTick - after every authoritative system has
        // advanced and after the bus has flushed (SHARED_CONTRACTS §2) - and displaces through BossMotor, so the push
        // is clamped to the arena by the same code as every other boss displacement and can never teleport the hound
        // through a wall. The clock is reached through the registry the CombatWorld already hands this object
        // (ISpawnsHostileVolumes.AttachCombatRegistry -> ICombatantRegistry.Resolver.Clock); nothing new is wired and
        // no other lane's file is touched.

        /// <summary>Unit direction of the live push (named to avoid colliding with the KnockbackDirection enum).</summary>
        public Vector3 KnockbackPushDirection => _kbDirection;
        public float KnockbackMetresPerTick => _kbMetresPerTick;
        public int KnockbackHoldTicks => _kbHoldTicks;
        public int KnockbackDecayTicks => _kbDecayTicks;
        public bool KnockbackActive => _kbStartTick != long.MinValue;
        /// <summary>Total metres this object has pushed the body since <see cref="Reset"/>; the falsifiable "the player can push the boss".</summary>
        public float KnockbackMetresApplied { get; private set; }
        /// <summary>Pushes started since <see cref="Reset"/>.</summary>
        public int KnockbacksStarted { get; private set; }
        /// <summary>True when this object found something it can actually push. False means a pose-only body (tests).</summary>
        public bool CanPush => _push != null;

        /// <summary>The authored hold fraction of the project's hurt clips (hurt_front key 6/17, hurt_knockdown key 34/96).</summary>
        public const float KnockbackHoldFraction = 0.35f;

        private void BeginKnockback(in KnockbackSpec knockback, Vector3 normal, long tick)
        {
            if (_push == null || knockback.Metres <= 0f) return;
            if (_dead || _thresholdLocked || !_machine.DamageAccepting) return;

            // Same convention as the player's own side (PlayerStateMachine.ApplyReaction): the default push is away
            // from the contact normal, and an Authored spec is read in the (forward, right) frame that normal builds.
            Vector3 planar = new Vector3(normal.x, 0f, normal.z);
            Vector3 dir = -planar;
            if (knockback.Direction == KnockbackDirection.Authored && planar.sqrMagnitude > 1e-6f)
            {
                Vector3 fwd = planar.normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                dir = fwd * knockback.Authored.z + right * knockback.Authored.x;
            }
            if (dir.sqrMagnitude <= 1e-6f) return;

            int total = Sim.TicksFromSeconds(knockback.Seconds);
            if (total < 1) total = 1;
            int hold = Mathf.RoundToInt(total * KnockbackHoldFraction);
            if (hold < 1) hold = 1;
            if (hold > total) hold = total;
            int decay = total - hold;
            float weighted = hold + decay * 0.5f;      // area under (flat hold, linear decay), in ticks
            if (weighted <= 0f) return;

            _kbDirection = dir.normalized;
            _kbHoldTicks = hold;
            _kbDecayTicks = decay;
            _kbMetresPerTick = knockback.Metres / weighted;
            _kbStartTick = tick;
            _kbLastAppliedTick = tick - 1;             // the contact tick's own slice is still owed
            KnockbacksStarted++;
        }

        /// <summary>
        /// Integrates the live push one tick. Subscribed to <see cref="ICombatClock.OnTick"/> from
        /// <see cref="AttachCombatRegistry"/>; also safe to call directly (the EditMode tests do). Idempotent per tick.
        /// </summary>
        public void TickKnockback(long tick)
        {
            if (_kbStartTick == long.MinValue || _push == null) return;
            if (tick <= _kbLastAppliedTick) return;
            _kbLastAppliedTick = tick;
            long elapsed = tick - _kbStartTick;
            if (elapsed < 0) return;
            float scale;
            if (elapsed < _kbHoldTicks) scale = 1f;
            else
            {
                long into = elapsed - _kbHoldTicks;
                if (_kbDecayTicks <= 0 || into >= _kbDecayTicks) { EndKnockback(); return; }
                scale = 1f - (into + 0.5f) / _kbDecayTicks;   // mid-tick sample of the linear ramp: area is exact
                if (scale < 0f) scale = 0f;
            }
            float metres = _kbMetresPerTick * scale;
            if (metres <= 0f) { EndKnockback(); return; }
            _push.Displace(_kbDirection * metres);
            KnockbackMetresApplied += metres;
            if (_dead) EndKnockback();
        }

        private void EndKnockback()
        {
            _kbStartTick = long.MinValue;
            _kbMetresPerTick = 0f;
            _kbHoldTicks = 0;
            _kbDecayTicks = 0;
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
            // Wave H: the same hook is where this object learns the clock, which is the only per-tick pump a plain
            // (non-MonoBehaviour, non-ISimulationStep) health object can reach without another lane's file changing.
            // OnTick fires after every authoritative system has advanced and after the bus has flushed, so a
            // displacement here lands inside the tick's own previous->current interpolation span.
            AttachClock(registry != null && registry.Resolver != null ? registry.Resolver.Clock : null);
        }

        private void AttachClock(ICombatClock clock)
        {
            if (ReferenceEquals(_kbClock, clock)) return;
            if (_kbClock != null) _kbClock.OnTick -= TickKnockback;
            _kbClock = clock;
            if (_kbClock != null) _kbClock.OnTick += TickKnockback;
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
            EndKnockback();
            _kbLastAppliedTick = long.MinValue;
            KnockbackMetresApplied = 0f;
            KnockbacksStarted = 0;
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
