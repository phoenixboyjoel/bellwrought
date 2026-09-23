// Bellwrought.Combat — the single owner of damage, guard, perfect-guard, Break-intake, uniqueness, reactions and death
// (spec §10.5; SHARED_CONTRACTS §1, §5.2; A3 §7 with the root rulings: flat guard pressure D-009, DeflectableBy,
// DamageResult, 2-tick deferral with graceTicks). Pure C#: no Unity references beyond Vector3; EditMode-testable.
using System;
using System.Collections.Generic;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Combat
{
    public sealed class CombatResolver : ISimulationStep
    {
        public const int MaxCombatants = 16;
        public const int InstanceRecordCount = 64;
        public const int MaxTargetsPerInstance = 8;
        public const int MaxDeflectsPerInstance = 4;
        public const int MaxPending = 16;

        /// <summary>
        /// How long after a knockdown the same target cannot be knocked down again (Wave F, F-6). A qualifying hit
        /// inside the window still lands and still staggers — it is downgraded to <see cref="ReactionKind.HeavyStagger"/>,
        /// never ignored.
        ///
        /// 138 ticks = 96 + 42: the full length of unfinished_hurt_knockdown plus one whole dodge (BALANCE §2, 0.70 s),
        /// so a player who has been put on the ground is always given at least one complete roll of agency before the
        /// fight is allowed to do it again. Both halves are asserted against their real sources by
        /// HitReactionTests.TheLockoutIsTheClipPlusOneWholeDodge, so this constant cannot drift away from the clip or
        /// the baseline in silence — and it did not: Wave J moved the roll 37 -> 42 ticks and that test is what caught
        /// this, rather than a knocked-down player silently losing five ticks of the agency the rule promises them.
        /// </summary>
        public const int KnockdownLockoutTicks = 138;

        private struct InstanceRecord
        {
            public AttackInstanceId Id;
            public int HitCount;
            public CombatantId[] Hits;
            public int DeflectCount;
            public CombatantId[] Deflected;
            public long LastTick;
        }

        private struct PendingHit
        {
            public bool Active;
            public HitRequest Request;
            public AttackDefinition Attack;
            public int WindowIndex;
            public long FinalizeAt;
        }

        private readonly ICombatClock _clock;
        private readonly IPresentationEventPublisher _publisher;
        private readonly CombatRulesDefinition _rules;
        private readonly ICombatant[] _combatants = new ICombatant[MaxCombatants];
        private readonly long[] _postHitUntil = new long[MaxCombatants];
        /// <summary>Per-combatant tick before which a second knockdown is refused and downgraded (Wave F, F-6; see <see cref="KnockdownLockoutTicks"/>).</summary>
        private readonly long[] _knockdownLockedUntil = new long[MaxCombatants];
        private int _combatantCount;
        private readonly Dictionary<int, AttackDefinition> _attacks = new Dictionary<int, AttackDefinition>(64);
        private readonly InstanceRecord[] _records = new InstanceRecord[InstanceRecordCount];
        private int _nextRecord;
        private readonly PendingHit[] _pending = new PendingHit[MaxPending];
        private IWorldQuery _world;
        private ICombatDirector _director = DefaultCombatDirector.Instance;
        private long _playerDeathTick = -1;
        private int _playerDeathCause;
        private bool _deathScreenSent;
        private ulong _hash = ReplayHash.Offset;

        public CombatResolver(ICombatClock clock, IPresentationEventPublisher publisher, IWorldQuery world, CombatRulesDefinition rules)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            _clock = clock;
            _publisher = publisher;
            _world = world;
            _rules = rules;
            for (int i = 0; i < InstanceRecordCount; i++)
            {
                _records[i].Hits = new CombatantId[MaxTargetsPerInstance];
                _records[i].Deflected = new CombatantId[MaxDeflectsPerInstance];
            }
        }

        /// <summary>Physics mask for the wall linecast (LayerNames.ArenaSolid). 0 disables the wall rule.</summary>
        public int ArenaSolidMask { get; set; }
        public IWorldQuery World { get { return _world; } set { _world = value; } }
        public ICombatDirector Director { get { return _director; } set { _director = value ?? DefaultCombatDirector.Instance; } }
        public CombatRulesDefinition Rules => _rules;
        public ICombatClock Clock => _clock;
        /// <summary>FNV-1a 64 over every resolved outcome (tick, instance, target, outcome, applied amounts) — the replay hash.</summary>
        public ulong Hash => _hash;

        // statistics (A3 §7 "stats.Count")
        public int HitsLanded { get; private set; }
        public int HitsGuarded { get; private set; }
        public int PerfectGuards { get; private set; }
        public int HitsRejected { get; private set; }
        public int Deaths { get; private set; }
        public int PendingCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < MaxPending; i++) if (_pending[i].Active) n++;
                return n;
            }
        }

        // ---------------------------------------------------------------- registries

        public void RegisterCombatant(ICombatant combatant)
        {
            if (combatant == null) throw new ArgumentNullException(nameof(combatant));
            for (int i = 0; i < _combatantCount; i++) if (ReferenceEquals(_combatants[i], combatant)) return;
            if (_combatantCount >= MaxCombatants) throw new InvalidOperationException("CombatResolver: too many combatants");
            _combatants[_combatantCount] = combatant;
            _postHitUntil[_combatantCount] = -1;
            _knockdownLockedUntil[_combatantCount] = -1;
            _combatantCount++;
        }

        public bool UnregisterCombatant(ICombatant combatant)
        {
            for (int i = 0; i < _combatantCount; i++)
            {
                if (!ReferenceEquals(_combatants[i], combatant)) continue;
                for (int j = i; j < _combatantCount - 1; j++)
                {
                    _combatants[j] = _combatants[j + 1];
                    _postHitUntil[j] = _postHitUntil[j + 1];
                    _knockdownLockedUntil[j] = _knockdownLockedUntil[j + 1];
                }
                _combatantCount--;
                _combatants[_combatantCount] = null;
                return true;
            }
            return false;
        }

        public int CombatantCount => _combatantCount;
        public ICombatant CombatantAt(int index) => _combatants[index];

        public ICombatant Find(CombatantId id)
        {
            for (int i = 0; i < _combatantCount; i++) if (_combatants[i].Id == id) return _combatants[i];
            return null;
        }

        private int IndexOf(CombatantId id)
        {
            for (int i = 0; i < _combatantCount; i++) if (_combatants[i].Id == id) return i;
            return -1;
        }

        public void RegisterAttack(AttackDefinition attack)
        {
            if (attack == null) return;
            _attacks[attack.IdHash] = attack;
        }

        public bool TryGetAttack(int idHash, out AttackDefinition attack)
        {
            return _attacks.TryGetValue(idHash, out attack);
        }

        /// <summary>Scenario reset: instance tables, pending hits, protection timers, statistics and the hash. Registrations are kept.</summary>
        public void Reset()
        {
            for (int i = 0; i < InstanceRecordCount; i++)
            {
                _records[i].Id = AttackInstanceId.None;
                _records[i].HitCount = 0;
                _records[i].DeflectCount = 0;
                _records[i].LastTick = 0;
            }
            _nextRecord = 0;
            for (int i = 0; i < MaxPending; i++) _pending[i].Active = false;
            for (int i = 0; i < MaxCombatants; i++) { _postHitUntil[i] = -1; _knockdownLockedUntil[i] = -1; }
            _playerDeathTick = -1;
            _deathScreenSent = false;
            _hash = ReplayHash.Offset;
            HitsLanded = 0; HitsGuarded = 0; PerfectGuards = 0; HitsRejected = 0; Deaths = 0;
        }

        // ---------------------------------------------------------------- instance tables

        private ref InstanceRecord RecordFor(AttackInstanceId id, bool create)
        {
            for (int i = 0; i < InstanceRecordCount; i++)
            {
                if (_records[i].Id == id) return ref _records[i];
            }
            if (!create) return ref _records[InstanceRecordCount - 1]; // caller checks Id
            ref InstanceRecord r = ref _records[_nextRecord];
            _nextRecord = (_nextRecord + 1) % InstanceRecordCount;
            r.Id = id;
            r.HitCount = 0;
            r.DeflectCount = 0;
            r.LastTick = _clock.Tick;
            return ref r;
        }

        public bool HasHit(AttackInstanceId instance, CombatantId target)
        {
            if (instance.IsNone) return false;
            ref InstanceRecord r = ref RecordFor(instance, false);
            if (r.Id != instance) return false;
            for (int i = 0; i < r.HitCount; i++) if (r.Hits[i] == target) return true;
            return false;
        }

        /// <summary>
        /// True once this attack instance has registered a hit on ANY target. D-7: this is the "after contact" fact the
        /// boss motion rules ask about ("the boss slides no more than 0.5 m after contact", spec §16.5). It is simulation
        /// state, not a presentation event, so an attacker's motor can read it without subscribing to the bus and without
        /// a second copy of the truth.
        /// </summary>
        public bool HasHitAnything(AttackInstanceId instance)
        {
            if (instance.IsNone) return false;
            ref InstanceRecord r = ref RecordFor(instance, false);
            return r.Id == instance && r.HitCount > 0;
        }

        public bool HasDeflected(AttackInstanceId instance, CombatantId target)
        {
            if (instance.IsNone) return false;
            ref InstanceRecord r = ref RecordFor(instance, false);
            if (r.Id != instance) return false;
            for (int i = 0; i < r.DeflectCount; i++) if (r.Deflected[i] == target) return true;
            return false;
        }

        private void MarkHit(AttackInstanceId instance, CombatantId target)
        {
            ref InstanceRecord r = ref RecordFor(instance, true);
            for (int i = 0; i < r.HitCount; i++) if (r.Hits[i] == target) return;
            if (r.HitCount < MaxTargetsPerInstance) r.Hits[r.HitCount++] = target;
            r.LastTick = _clock.Tick;
        }

        private void MarkDeflected(AttackInstanceId instance, CombatantId target)
        {
            ref InstanceRecord r = ref RecordFor(instance, true);
            for (int i = 0; i < r.DeflectCount; i++) if (r.Deflected[i] == target) return;
            if (r.DeflectCount < MaxDeflectsPerInstance) r.Deflected[r.DeflectCount++] = target;
        }

        public bool IsPostHitProtected(CombatantId target, long tick)
        {
            int i = IndexOf(target);
            return i >= 0 && _postHitUntil[i] > tick;
        }

        // ---------------------------------------------------------------- resolution

        public HitOutcome Resolve(in HitRequest request)
        {
            AttackDefinition attack;
            if (!_attacks.TryGetValue(request.AttackIdHash, out attack)) return Reject(in request, DamageReason.Invalid);
            return Resolve(in request, attack, 0);
        }

        public HitOutcome Resolve(in HitRequest request, AttackDefinition attack)
        {
            return Resolve(in request, attack, 0);
        }

        /// <summary>The single entry point (SHARED_CONTRACTS §5.2 order). <paramref name="windowIndex"/> selects the HitWindow scales.</summary>
        public HitOutcome Resolve(in HitRequest request, AttackDefinition attack, int windowIndex)
        {
            long now = request.Tick;
            if (attack == null || request.Instance.IsNone) return Reject(in request, DamageReason.Invalid);
            if (IsPassThrough(attack, request.Band)) return HitOutcome.Ignored; // zero-scale band (Maul haft): no contact, no registration, no feedback, no hash (critic cycle 1 defect 2)
            if (!_attacks.ContainsKey(attack.IdHash)) _attacks[attack.IdHash] = attack;
            ICombatant attacker = Find(request.Attacker);
            ICombatant target = Find(request.Target);
            if (attacker == null || target == null) return Reject(in request, DamageReason.Invalid);
            if (attacker.IsDead) return Reject(in request, DamageReason.AttackerDead);
            if (target.IsDead) return Reject(in request, DamageReason.Dead);
            if (attacker.Team == target.Team) return Reject(in request, DamageReason.SameTeam);
            if (target.Team == Team.Player && !_director.PlayerDamageAllowed(now)) return Reject(in request, DamageReason.ControlLocked);
            IHitReceiver receiver = target as IHitReceiver;
            if (receiver != null)
            {
                DamageReason vetoReason;
                if (!receiver.PreFilter(in request, out vetoReason)) return Reject(in request, vetoReason);
            }
            if (attack.OnePerTargetPerInstance && HasHit(request.Instance, request.Target)) return Reject(in request, DamageReason.Duplicate);
            if (attack.StopsAtArenaSolid && ArenaSolidMask != 0 && _world != null && _world.Linecast(attacker.ChestPoint, request.Point, ArenaSolidMask))
                return Reject(in request, DamageReason.Wall);

            if (target.IsInvulnerable(now))
            {
                MarkHit(request.Instance, request.Target);
                IPlayerObservable po = target as IPlayerObservable;
                if (po != null && po.State == PlayerCommittedState.Dodging)
                {
                    _publisher.Publish(new Dodged(_clock.Tick, request.Instance, request.Target, true, 0f));
                    ITollAccount dodger = target as ITollAccount;
                    if (dodger != null) dodger.OnCleanDodge(request.Instance, now);
                    _hash = ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Dodged), request.Instance.Value);
                    Feedback(attacker, in request, HitOutcome.Dodged, 0f, 0f);
                    HitsRejected++;
                    return HitOutcome.Dodged;
                }
                return Reject(in request, DamageReason.Invulnerable);
            }
            if (target.Team == Team.Player && !attack.PiercesPostHitProtection && IsPostHitProtected(request.Target, now))
            {
                MarkHit(request.Instance, request.Target);
                return Reject(in request, DamageReason.PostHitProtection);
            }

            _publisher.Publish(new HitContact(_clock.Tick, request.Instance, request.Attacker, request.Target, request.Point, request.Normal, request.Surface, request.Band, request.TickFraction));

            IGuardSource guard = target as IGuardSource;
            bool guarding = guard != null && guard.IsGuarding;
            bool frontal = IsFrontal(target, attacker, in request, guard != null ? guard.GuardArcDegrees : _rules.GuardArcDegrees);
            IDeflectStance stance = target as IDeflectStance;
            bool stanceDeflect = stance != null && stance.IsDeflectStanceActive(now) && frontal && attack.Guardable && attack.Deflectable != DeflectableBy.None;

            if (attack.Guardable && frontal && (guarding || stanceDeflect))
            {
                bool perfectAllowed = target.Team == Team.Player || attack.Deflectable != DeflectableBy.None;
                bool pressInWindow = guard != null && guard.GuardPressTick >= 0 &&
                                     now >= guard.GuardPressTick - _rules.PerfectGraceTicks && now <= guard.GuardPressTick + _rules.PerfectWindowTicks;
                if (perfectAllowed && (stanceDeflect || (guarding && pressInWindow)) && !HasDeflected(request.Instance, request.Target))
                {
                    return ResolvePerfect(in request, attack, attacker, target, guard, stanceDeflect ? stance : null, now);
                }
                if (guarding)
                {
                    return ResolveGuarded(in request, attack, windowIndex, attacker, target, guard, now);
                }
            }

            // D-009 boss guard meters (Avel, Odran, Practice Effigy): frontal guardable hits go through the guard path.
            IBossGuard bossGuard = target as IBossGuard;
            if (bossGuard != null && attack.Guardable && bossGuard.IsGuardActive(now) && IsFrontal(target, attacker, in request, bossGuard.GuardArcDegrees))
            {
                return ResolveBossGuarded(in request, attack, windowIndex, attacker, target, bossGuard);
            }

            if (target.Team == Team.Player && attack.Guardable && !guarding && _rules.PerfectGraceTicks > 0)
            {
                MarkHit(request.Instance, request.Target);
                if (AddPending(in request, attack, windowIndex, now + _rules.PerfectGraceTicks))
                {
                    _hash = ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Pending), request.Instance.Value);
                    return HitOutcome.Pending;
                }
            }
            return Finalize(in request, attack, windowIndex, attacker, target);
        }

        /// <summary>
        /// Boss-guard path (D-009, B5 risk 3): residual health through ApplyHealthDamage, class-table guard damage through
        /// IBossGuard.ApplyGuardDamage, no Break intake, no reaction; Guarded / GuardBroken are published here, never by the owner.
        /// </summary>
        private HitOutcome ResolveBossGuarded(in HitRequest request, AttackDefinition attack, int windowIndex, ICombatant attacker, ICombatant target, IBossGuard guard)
        {
            long now = _clock.Tick;
            MarkHit(request.Instance, request.Target);
            HitContext ctx = request.ToContext();
            IDamageable damageable = target as IDamageable;
            float residual = guard.GuardResidualFraction;
            if (residual < 0f) residual = 0f; else if (residual > 1f) residual = 1f;
            float health = RawDamage(in request, attack, windowIndex, damageable) * residual;
            float healthApplied = 0f;
            if (damageable != null && health > 0f)
            {
                DamageResult res = damageable.ApplyHealthDamage(health, in ctx);
                if (res.Reason == DamageReason.Invulnerable || res.Reason == DamageReason.Dead) return Reject(in request, res.Reason);
                healthApplied = res.HealthApplied;
            }
            float guardDamage = attack.GuardDamageClass != GuardDamageClass.None ? _rules.GuardDamageFor(attack.GuardDamageClass) : attack.GuardPressure;
            float guardApplied = guardDamage > 0f ? guard.ApplyGuardDamage(guardDamage, in ctx) : 0f;
            bool broke = guardApplied > 0f && guard.GuardMeter <= 0f;
            if (broke)
            {
                guard.OnGuardBroken(in ctx);
                _publisher.Publish(new GuardBroken(now, request.Target, request.Instance));
            }
            _publisher.Publish(new Guarded(now, request.Instance, request.Attacker, request.Target, healthApplied, guardApplied, request.Point, false));
            RequestHitStop(_rules.HitStopGuarded, 1);
            RequestImpulse(_rules.ImpulseGuarded, 0, request.Normal);
            HitsGuarded++;
            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Guarded), request.Instance.Value), healthApplied), guardApplied);
            Feedback(attacker, in request, HitOutcome.Guarded, healthApplied, 0f);
            if (damageable != null && damageable.Health <= 0f && !damageable.IsDead)
            {
                Die(damageable, attacker, attack, in ctx, now);
                return HitOutcome.Lethal;
            }
            return HitOutcome.Guarded;
        }

        private HitOutcome ResolvePerfect(in HitRequest request, AttackDefinition attack, ICombatant attacker, ICombatant target, IGuardSource guard, IDeflectStance stance, long contactTick)
        {
            long now = _clock.Tick;
            MarkDeflected(request.Instance, request.Target);
            MarkHit(request.Instance, request.Target);
            HitContext ctx = request.ToContext();
            float staminaCost = 0f;
            if (guard != null)
            {
                staminaCost = attack.GuardPressure / Math.Max(0.01f, guard.GuardStability) * guard.PerfectGuardStaminaScale;
                if (staminaCost > 0f) guard.ApplyStaminaDamage(staminaCost, in ctx);
            }
            float breakDealt = 0f;
            bool breakOnDeflect = attack.Deflectable == DeflectableBy.PerfectGuard || (attack.Deflectable == DeflectableBy.VigilArtOnly && stance != null);
            IBreakable breakable = attacker as IBreakable;
            if (breakOnDeflect && breakable != null && attack.PerfectGuardBreakDamage > 0f && !breakable.BreakLocked && _director.BreakAllowed(attacker.Id, now))
            {
                bool lockedBefore = breakable.BreakLocked;
                // D-6: the Break goes to the ATTACKER, and no hurtbox of the attacker was touched — the guard was. Passing
                // the contact's hurtbox index (the GUARDIAN's) made an attacker-side IBreakable scale the deflect Break by
                // whichever of its own hurtboxes happened to share that index: Morrowfang's authored 18 arrived as 22.5,
                // because the player's body is hurtbox 0 and so is the hound's head (×1.25). Latent until D-6, because no
                // NPC attack could ever be deflected. -1 is "no hurtbox", which every IBreakable already treats as ×1.
                HitContext attackerCtx = new HitContext(ctx.Tick, ctx.Instance, ctx.Attacker, ctx.Target, ctx.AttackIdHash,
                    ctx.ChargeFraction, ctx.Zone, ctx.Surface, ctx.Band, ctx.Point, ctx.Normal, -1);
                breakDealt = breakable.ApplyBreak(attack.PerfectGuardBreakDamage, in attackerCtx);
                if (!lockedBefore && breakable.BreakLocked) GrantBreakToll(target, request.Instance, now);
            }
            float toll = 0f;
            ITollAccount account = target as ITollAccount;
            if (account != null && _director.TollGainAllowed(now)) toll = account.OnPerfectGuard(attack.InterruptClass, request.Instance, now);
            _publisher.Publish(new PerfectGuarded(now, request.Instance, request.Attacker, request.Target, staminaCost, breakDealt, toll, false, request.Point));
            RequestHitStop(_rules.HitStopPerfectGuard, 2);
            RequestImpulse(_rules.ImpulsePerfectGuard, 2, request.Normal);
            IGuardOutcomeReceiver receiver = target as IGuardOutcomeReceiver;
            if (receiver != null) receiver.OnGuardOutcome(HitOutcome.PerfectGuarded, in ctx);
            if (stance != null) stance.OnStanceDeflected(in request);
            PerfectGuards++;
            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.PerfectGuarded), request.Instance.Value), breakDealt);
            Feedback(attacker, in request, HitOutcome.PerfectGuarded, 0f, breakDealt);
            return HitOutcome.PerfectGuarded;
        }

        private HitOutcome ResolveGuarded(in HitRequest request, AttackDefinition attack, int windowIndex, ICombatant attacker, ICombatant target, IGuardSource guard, long contactTick)
        {
            long now = _clock.Tick;
            MarkHit(request.Instance, request.Target);
            HitContext ctx = request.ToContext();
            IDamageable damageable = target as IDamageable;
            float damage = RawDamage(in request, attack, windowIndex, damageable);
            float health = damage * (1f - _rules.GuardReduction) * (1f + attack.GuardPierceFraction);
            float stamina = attack.GuardPressure / Math.Max(0.01f, guard.GuardStability);
            float healthApplied = 0f;
            if (damageable != null && health > 0f)
            {
                DamageResult res = damageable.ApplyHealthDamage(health, in ctx);
                healthApplied = res.HealthApplied;
            }
            guard.ApplyStaminaDamage(stamina, in ctx);
            bool broke = guard.Stamina <= 0f;
            if (broke)
            {
                guard.GuardBreak(in ctx);
                _publisher.Publish(new GuardBroken(now, request.Target, request.Instance));
            }
            else
            {
                guard.OpenCounterWindow(attack.IdHash, in ctx);
            }
            _publisher.Publish(new Guarded(now, request.Instance, request.Attacker, request.Target, healthApplied, stamina, request.Point, !broke));
            RequestHitStop(_rules.HitStopGuarded, 1);
            RequestImpulse(_rules.ImpulseGuarded, 0, request.Normal);
            IGuardOutcomeReceiver receiver = target as IGuardOutcomeReceiver;
            if (receiver != null) receiver.OnGuardOutcome(HitOutcome.Guarded, in ctx);
            HitsGuarded++;
            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Guarded), request.Instance.Value), healthApplied);
            Feedback(attacker, in request, HitOutcome.Guarded, healthApplied, 0f);
            if (damageable != null && damageable.Health <= 0f && !damageable.IsDead)
            {
                Die(damageable, attacker, attack, in ctx, now);
                return HitOutcome.Lethal;
            }
            return HitOutcome.Guarded;
        }

        private HitOutcome Finalize(in HitRequest request, AttackDefinition attack, int windowIndex, ICombatant attacker, ICombatant target)
        {
            long now = _clock.Tick;
            if (target.IsDead) return Reject(in request, DamageReason.Dead);
            if (attacker.IsDead) return Reject(in request, DamageReason.AttackerDead);
            MarkHit(request.Instance, request.Target);
            HitContext ctx = request.ToContext();
            IDamageable damageable = target as IDamageable;
            float damage = RawDamage(in request, attack, windowIndex, damageable);
            float healthApplied = 0f;
            if (damageable != null)
            {
                DamageResult res = damageable.ApplyHealthDamage(damage, in ctx);
                if (res.Reason == DamageReason.Invulnerable || res.Reason == DamageReason.Dead) return Reject(in request, res.Reason);
                healthApplied = res.HealthApplied;
            }
            float breakApplied = 0f;
            bool inRecovery = false;
            IRecoveryStateProvider recovery = target as IRecoveryStateProvider;
            if (recovery != null) inRecovery = recovery.IsInRecoveryOrStagger(now);
            IBreakable breakable = target as IBreakable;
            if (breakable != null && !breakable.BreakLocked && _director.BreakAllowed(target.Id, now))
            {
                float brk = RawBreak(in request, attack, windowIndex, attacker, damageable, inRecovery);
                if (brk > 0f)
                {
                    bool lockedBefore = breakable.BreakLocked;
                    breakApplied = breakable.ApplyBreak(brk, in ctx);
                    if (!lockedBefore && breakable.BreakLocked) GrantBreakToll(attacker, request.Instance, now);
                }
            }
            ReactionKind reaction = target.HasHyperarmorAgainst(attack.InterruptClass, now)
                ? ReactionKind.None
                : ReactionForTarget(target, attack, now);
            if (damageable != null) damageable.ApplyReaction(reaction, attack.Knockback, request.Normal, in ctx);
            if (target.Team == Team.Player)
            {
                int i = IndexOf(request.Target);
                if (i >= 0) _postHitUntil[i] = now + _rules.PostHitProtectionTicks;
            }
            ITollAccount account = attacker as ITollAccount;
            if (account != null && _director.TollGainAllowed(now)) account.OnOwnHitLanded(attack, request.Instance, inRecovery, now);
            float impulse = Math.Min(attack.CameraImpulse, _rules.ImpulseCap(attack.ImpulseCategory));
            float hitStop = Math.Min(attack.HitStopSeconds, Sim.MaxHitStopSeconds);
            // Critic cycle 1, critic 1 fix 5: a contact that applied no health AND no Break must not feel like a hit.
            // The zero-scale bands never get this far (they pass through in Resolve), but a Break-locked target, a phase
            // floor or a refusing IDamageable can still apply nothing — the event is still published so the ledger and the
            // analyzer can see and flag it, but it carries no hit-stop and no impulse, and requests neither.
            if (healthApplied <= 0f && breakApplied <= 0f) { hitStop = 0f; impulse = 0f; }
            _publisher.Publish(new HitLanded(now, request.Instance, request.Attacker, request.Target, attack.IdHash, healthApplied, breakApplied,
                request.Zone, request.Surface, request.Point, request.Normal, reaction, attack.InterruptClass, hitStop, impulse));
            RequestHitStop(hitStop, (byte)((int)attack.InterruptClass + 1));
            RequestImpulse(impulse, attack.ImpulseCategory, request.Normal);
            HitsLanded++;
            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.HitLanded), request.Instance.Value), healthApplied), breakApplied);
            Feedback(attacker, in request, HitOutcome.HitLanded, healthApplied, breakApplied);
            if (damageable != null && damageable.Health <= 0f && !damageable.IsDead)
            {
                Die(damageable, attacker, attack, in ctx, now);
                return HitOutcome.Lethal;
            }
            return HitOutcome.HitLanded;
        }

        private void Die(IDamageable victim, ICombatant killer, AttackDefinition attack, in HitContext ctx, long now)
        {
            victim.MarkDead(in ctx);
            Deaths++;
            _publisher.Publish(new Died(now, victim.Id, killer.Id, attack.IdHash));
            _hash = ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Lethal), victim.Id.Value);
            if (victim.Team == Team.Player)
            {
                _playerDeathTick = now;
                _playerDeathCause = attack.IdHash;
                _deathScreenSent = false;
                CancelPendingAgainst(victim.Id);
            }
        }

        private void GrantBreakToll(ICombatant beneficiary, AttackInstanceId byInstance, long now)
        {
            ITollAccount account = beneficiary as ITollAccount;
            if (account != null && _director.TollGainAllowed(now)) account.OnBreakCaused(byInstance, now);
        }

        /// <summary>A contact whose band scales both damage and Break to 0 is not a hit at all: HitDetection never emits it, and a direct request is ignored silently.</summary>
        public static bool IsPassThrough(AttackDefinition attack, ContactBand band)
        {
            float dmg, brk;
            attack.ContactBands.Scale(band, out dmg, out brk);
            return dmg <= 0f && brk <= 0f;
        }

        private float RawDamage(in HitRequest request, AttackDefinition attack, int windowIndex, IDamageable damageable)
        {
            float bandDmg, bandBrk;
            attack.ContactBands.Scale(request.Band, out bandDmg, out bandBrk);
            float zone = damageable != null ? damageable.ZoneMultiplier(request.Zone).Health : 1f;
            float scale = windowIndex >= 0 && windowIndex < attack.ActiveWindowCount ? attack.ActiveWindow(windowIndex).damageScale : 1f;
            return attack.HealthDamageFor(request.ChargeFraction) * bandDmg * zone * scale;
        }

        private float RawBreak(in HitRequest request, AttackDefinition attack, int windowIndex, ICombatant attacker, IDamageable damageable, bool inRecovery)
        {
            float bandDmg, bandBrk;
            attack.ContactBands.Scale(request.Band, out bandDmg, out bandBrk);
            float zone = damageable != null ? damageable.ZoneMultiplier(request.Zone).Break : 1f;
            IAttackSource source = attacker as IAttackSource;
            float weaponMult = source != null ? source.BreakMultiplier : 1f;
            float scale = windowIndex >= 0 && windowIndex < attack.ActiveWindowCount ? attack.ActiveWindow(windowIndex).breakScale : 1f;
            float state = inRecovery ? _rules.BreakRecoverMultiplier : 1f;
            return attack.BreakDamageFor(request.ChargeFraction) * bandBrk * weaponMult * zone * scale * state;
        }

        /// <summary>Guard geometry (A3 §6.1): frontal iff angle(facing, direction to the attacker origin) ≤ arc/2. Projectiles use the contact point direction.</summary>
        private static bool IsFrontal(ICombatant target, ICombatant attacker, in HitRequest request, float arcDegrees)
        {
            Vector3 facing = CapsuleMath.YawToForward(target.FacingYawDegrees);
            Vector3 toSource = request.IsProjectile ? request.Point - target.SimPosition : attacker.SimPosition - target.SimPosition;
            toSource.y = 0f;
            if (toSource.sqrMagnitude < 1e-8f) return true;
            return CapsuleMath.PlanarAngle(facing, toSource) <= arcDegrees * 0.5f + 1e-4f;
        }

        /// <summary>
        /// Class-only reaction. Kept for callers that have no attack in hand; it can never produce a knockdown, because
        /// deciding that needs the DamageClass as well (<see cref="ImpactProfile.ReactionFor"/>).
        /// </summary>
        public static ReactionKind ReactionFor(InterruptClass cls)
        {
            return ImpactProfile.ReactionFor(cls, DamageClass.Medium);
        }

        /// <summary>The reaction an attack's authored classes ask for (<see cref="ImpactProfile.ReactionFor"/>).</summary>
        public static ReactionKind ReactionFor(AttackDefinition attack)
        {
            return ImpactProfile.ReactionFor(attack.InterruptClass, attack.DamageClass);
        }

        /// <summary>
        /// The reaction this target actually takes, which is the authored rule plus the two things a pure class rule
        /// cannot see — how recently this target was last put on the ground, and whether it is on the ground now.
        ///
        /// A knockdown is 96 ticks and post-hit protection is only 29 (0.48 s), so an unguarded knockdown is the one
        /// reaction in the game long enough to be chained into a stun-lock. Neither guard drops the HIT — damage,
        /// hit-stop, impulse and the HitLanded event are unchanged, and only the trip itself is refused.
        /// </summary>
        private ReactionKind ReactionForTarget(ICombatant target, AttackDefinition attack, long now)
        {
            ReactionKind reaction = ReactionFor(attack);
            if (reaction != ReactionKind.Knockdown) return reaction;
            // A knockdown carries a safety invariant — never re-trip something that is already on the floor — and the
            // resolver can only honour it against a target that reports being down. Anything else (a boss, a practice
            // effigy, a future prop) takes the stagger instead, so no target can ever be asked for a reaction its own
            // clip set has no answer for. Nine PLAYER attacks are Heavy + High, so without this line the Vigil's
            // charged swing would start asking Morrowfang to fall over.
            IPlayerObservable observable = target as IPlayerObservable;
            if (observable == null) return ReactionKind.HeavyStagger;
            // Already on the floor: the hit still lands and still hurts, but it neither re-trips the target (which
            // would restart the 96-tick clip from a standing pose) nor stands it up into a 37-tick flinch. Post-hit
            // protection is 29 ticks against a 96-tick knockdown, so without this a downed player is stood up and
            // re-staggered twice before they can move — the exact lock this reaction was most likely to introduce.
            if (observable.State == PlayerCommittedState.Downed) return ReactionKind.None;
            int i = IndexOf(target.Id);
            if (i >= 0 && _knockdownLockedUntil[i] > now) return ReactionKind.HeavyStagger;
            if (i >= 0) _knockdownLockedUntil[i] = now + KnockdownLockoutTicks;
            return ReactionKind.Knockdown;
        }

        private HitOutcome Reject(in HitRequest request, DamageReason reason)
        {
            _publisher.Publish(new HitRejected(_clock.Tick, request.Instance, request.Attacker, request.Target, reason));
            HitsRejected++;
            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, (int)HitOutcome.Ignored), request.Instance.Value), (int)reason);
            return HitOutcome.Ignored;
        }

        private void Feedback(ICombatant attacker, in HitRequest request, HitOutcome outcome, float healthApplied, float breakApplied)
        {
            IAttackFeedback fb = attacker as IAttackFeedback;
            if (fb != null) fb.OnOwnAttackOutcome(in request, outcome, healthApplied, breakApplied);
        }

        private void RequestHitStop(float seconds, byte severity)
        {
            if (seconds <= 0f) return;
            _clock.RequestHitStop(seconds, severity);
            _publisher.Publish(new HitStopRequested(_clock.Tick, seconds, severity));
        }

        private void RequestImpulse(float trauma, byte category, Vector3 direction)
        {
            if (trauma <= 0f) return;
            _publisher.Publish(new CameraImpulseRequested(_clock.Tick, trauma, direction, category));
        }

        // ---------------------------------------------------------------- deferral (A3 §2.7)

        private bool AddPending(in HitRequest request, AttackDefinition attack, int windowIndex, long finalizeAt)
        {
            for (int i = 0; i < MaxPending; i++)
            {
                if (_pending[i].Active) continue;
                _pending[i].Active = true;
                _pending[i].Request = request;
                _pending[i].Attack = attack;
                _pending[i].WindowIndex = windowIndex;
                _pending[i].FinalizeAt = finalizeAt;
                return true;
            }
            return false;
        }

        private void CancelPendingAgainst(CombatantId target)
        {
            for (int i = 0; i < MaxPending; i++) if (_pending[i].Active && _pending[i].Request.Target == target) _pending[i].Active = false;
        }

        /// <summary>
        /// A fresh guard press accepted by the state machine at <paramref name="pressTick"/>: pending hits on the guardian whose
        /// contact lies within the late grace resolve as PerfectGuarded (stamped now, HitContext at contact).
        /// </summary>
        public int OnGuardPressed(CombatantId guardian, long pressTick)
        {
            int resolved = 0;
            for (int i = 0; i < MaxPending; i++)
            {
                if (!_pending[i].Active || _pending[i].Request.Target != guardian) continue;
                long contact = _pending[i].Request.Tick;
                if (pressTick - _rules.PerfectGraceTicks > contact) continue; // pressed too late
                if (pressTick < contact - _rules.PerfectWindowTicks) continue; // window already passed before contact (cannot happen while pending, kept for safety)
                PendingHit p = _pending[i];
                _pending[i].Active = false;
                ICombatant attacker = Find(p.Request.Attacker);
                ICombatant target = Find(p.Request.Target);
                if (attacker == null || target == null || target.IsDead) continue;
                IGuardSource guard = target as IGuardSource;
                bool frontal = IsFrontal(target, attacker, in p.Request, guard != null ? guard.GuardArcDegrees : _rules.GuardArcDegrees);
                bool perfectAllowed = target.Team == Team.Player || p.Attack.Deflectable != DeflectableBy.None;
                if (!frontal || !perfectAllowed || HasDeflected(p.Request.Instance, p.Request.Target)) { Finalize(in p.Request, p.Attack, p.WindowIndex, attacker, target); continue; }
                ResolvePerfect(in p.Request, p.Attack, attacker, target, guard, null, contact);
                resolved++;
            }
            return resolved;
        }

        /// <summary>Driver phase CombatResolver: finalizes deferred hits whose deadline passed and sequences the death screen.</summary>
        public void Tick(long tick)
        {
            for (int i = 0; i < MaxPending; i++)
            {
                if (!_pending[i].Active || _pending[i].FinalizeAt > tick) continue;
                PendingHit p = _pending[i];
                _pending[i].Active = false;
                ICombatant attacker = Find(p.Request.Attacker);
                ICombatant target = Find(p.Request.Target);
                if (attacker == null || target == null) continue;
                Finalize(in p.Request, p.Attack, p.WindowIndex, attacker, target);
            }
            if (_playerDeathTick >= 0 && !_deathScreenSent && tick >= _playerDeathTick + Sim.TicksFromSeconds(_rules.DeathScreenSeconds))
            {
                _deathScreenSent = true;
                _publisher.Publish(new DeathScreenRequested(tick, _director.PhaseReached, _playerDeathCause));
            }
        }
    }
}
