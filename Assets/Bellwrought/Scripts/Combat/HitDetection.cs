// Bellwrought.Combat — capsule-vs-capsule hit detection between baked tracks at 60 Hz with dense sub-sampling for
// fast arcs (spec §10.6; D-006; A3 §5.2). No collider decides a hit. Emits one HitRequest per (instance, target)
// contact; the resolver owns uniqueness.
using System;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Combat
{
    public sealed class HitDetection : ISimulationStep
    {
        public const int MaxCombatants = CombatResolver.MaxCombatants;
        public const int MaxCloseCallTracks = 32;
        /// <summary>Broadphase slack added to (track bounding radius + target body radius).</summary>
        public const float BroadphaseSlackMetres = 0.5f;
        /// <summary>Fallback body radius when a combatant reports no body volume.</summary>
        public const float DefaultBodyRadius = 1.0f;

        private struct CloseCall
        {
            public bool Active;
            public AttackInstanceId Instance;
            public CombatantId Target;
            public float MinDistance;
            public bool Hit;
        }

        private struct WindowState
        {
            public ICombatant Owner;
            public AttackInstanceId Instance;
            public bool Open;
        }

        private readonly ICombatClock _clock;
        private readonly IPresentationEventPublisher _publisher;
        private readonly CombatResolver _resolver;
        private readonly CombatRulesDefinition _rules;
        private readonly ICombatant[] _combatants = new ICombatant[MaxCombatants];
        private int _count;
        private readonly CloseCall[] _closeCalls = new CloseCall[MaxCloseCallTracks];
        private readonly WindowState[] _openWindows = new WindowState[MaxCombatants * 4];
        private ulong _hash = ReplayHash.Offset;

        public HitDetection(ICombatClock clock, IPresentationEventPublisher publisher, CombatResolver resolver, CombatRulesDefinition rules)
        {
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            _clock = clock;
            _publisher = publisher;
            _resolver = resolver;
            _rules = rules;
        }

        /// <summary>FNV-1a 64 over every HitRequest emitted (tick, instance, target, hurtbox, sub-tick).</summary>
        public ulong Hash => _hash;
        public int RequestsEmitted { get; private set; }
        public int CombatantCount => _count;

        public void Register(ICombatant combatant)
        {
            if (combatant == null) throw new ArgumentNullException(nameof(combatant));
            for (int i = 0; i < _count; i++) if (ReferenceEquals(_combatants[i], combatant)) return;
            if (_count >= MaxCombatants) throw new InvalidOperationException("HitDetection: too many combatants");
            _combatants[_count++] = combatant;
        }

        public bool Unregister(ICombatant combatant)
        {
            for (int i = 0; i < _count; i++)
            {
                if (!ReferenceEquals(_combatants[i], combatant)) continue;
                for (int j = i; j < _count - 1; j++) _combatants[j] = _combatants[j + 1];
                _combatants[--_count] = null;
                return true;
            }
            return false;
        }

        public void Reset()
        {
            for (int i = 0; i < _closeCalls.Length; i++) _closeCalls[i].Active = false;
            for (int i = 0; i < _openWindows.Length; i++) _openWindows[i].Open = false;
            _hash = ReplayHash.Offset;
            RequestsEmitted = 0;
        }

        /// <summary>Driver phase HitDetection: sweeps every active window of every registered attacker against every hostile hurtbox.</summary>
        public void Tick(long tick)
        {
            for (int i = 0; i < _count; i++)
            {
                IAttackTrackSource source = _combatants[i] as IAttackTrackSource;
                if (source == null || source.IsDead) continue;
                AttackDefinition def = source.ActiveDefinition;
                if (def == null)
                {
                    CloseOpenWindows(source, tick);
                    continue;
                }
                long local = tick - source.ActiveAttackStartTick;
                if (local < 0) continue;
                HitShapeTrack track = def.HitShapes;
                for (int w = 0; w < def.ActiveWindowCount; w++)
                {
                    int start = def.ActiveStartTick(w);
                    int end = def.ActiveEndTick(w);
                    if (local < start || local >= end)
                    {
                        if (local == end) CloseWindow(source, def, w, tick);
                        continue;
                    }
                    if (local == start) OpenWindow(source, def, w, tick);
                    if (track == null || track.IsEmpty) continue;
                    SweepWindow(source, def, w, track, (int)local, tick);
                }
            }
        }

        private void OpenWindow(IAttackTrackSource source, AttackDefinition def, int w, long tick)
        {
            AttackInstanceId instance = source.InstanceForWindow(w);
            Vector3 pos; float yaw;
            source.GetRootPose(tick, out pos, out yaw);
            Capsule shape = default;
            HitShapeTrack track = def.HitShapes;
            if (track != null && !track.IsEmpty)
            {
                for (int c = 0; c < track.ChainLength; c++)
                {
                    Capsule local; ContactBand band;
                    if (track.ShapeSetOf(c) == def.ActiveWindow(w).shapeSetIndex && track.TryGetLocal(def.ActiveStartTick(w), c, out local, out band))
                    {
                        shape = CapsuleMath.ToWorld(in local, pos, yaw);
                        break;
                    }
                }
            }
            _publisher.Publish(new HitboxActivated(tick, source.Id, def.IdHash, instance, shape));
            for (int i = 0; i < _openWindows.Length; i++)
            {
                if (_openWindows[i].Open) continue;
                _openWindows[i].Open = true;
                _openWindows[i].Owner = source;
                _openWindows[i].Instance = instance;
                break;
            }
        }

        private void CloseWindow(IAttackTrackSource source, AttackDefinition def, int w, long tick)
        {
            AttackInstanceId instance = source.InstanceForWindow(w);
            CloseInstance(source, instance, tick);
        }

        private void CloseOpenWindows(IAttackTrackSource source, long tick)
        {
            for (int i = 0; i < _openWindows.Length; i++)
            {
                if (_openWindows[i].Open && ReferenceEquals(_openWindows[i].Owner, source)) CloseInstance(source, _openWindows[i].Instance, tick);
            }
        }

        private void CloseInstance(IAttackTrackSource source, AttackInstanceId instance, long tick)
        {
            bool wasOpen = false;
            for (int i = 0; i < _openWindows.Length; i++)
            {
                if (_openWindows[i].Open && _openWindows[i].Instance == instance && ReferenceEquals(_openWindows[i].Owner, source))
                {
                    _openWindows[i].Open = false;
                    wasOpen = true;
                }
            }
            if (!wasOpen) return;
            _publisher.Publish(new HitboxDeactivated(tick, source.Id, instance));
            // close calls: a hostile window that ended near the player without contact (A3 §6.3, Toll +2 with cooldown)
            for (int i = 0; i < _closeCalls.Length; i++)
            {
                if (!_closeCalls[i].Active || _closeCalls[i].Instance != instance) continue;
                _closeCalls[i].Active = false;
                if (_closeCalls[i].Hit || _closeCalls[i].MinDistance > _rules.CloseCallMetres) continue;
                ICombatant target = _resolver.Find(_closeCalls[i].Target);
                if (target == null || target.Team != Team.Player || target.IsDead) continue;
                _publisher.Publish(new Dodged(tick, instance, _closeCalls[i].Target, false, _closeCalls[i].MinDistance));
                ITollAccount account = target as ITollAccount;
                if (account != null && _resolver.Director.TollGainAllowed(tick)) account.OnCloseCall(instance, tick);
            }
        }

        private void SweepWindow(IAttackTrackSource source, AttackDefinition def, int w, HitShapeTrack track, int local, long tick)
        {
            HitWindow window = def.ActiveWindow(w);
            AttackInstanceId instance = source.InstanceForWindow(w);
            AttackInstanceId parent = source.ParentInstance;
            Vector3 p0, p1; float y0, y1;
            source.GetRootPose(tick - 1, out p0, out y0);
            source.GetRootPose(tick, out p1, out y1);
            float charge = 0f;
            ActiveAttackView view;
            if (source.TryGetActiveAttack(out view)) charge = view.ChargeFraction;
            float step = def.MaxSweepStepMetres > 1e-4f ? def.MaxSweepStepMetres : 0.25f;
            float broad = track.BoundingRadius + BroadphaseSlackMetres;
            int prevLocal = local > def.ActiveStartTick(w) ? local - 1 : local; // first active tick sweeps from its own pose (no pre-active hit)

            for (int t = 0; t < _count; t++)
            {
                ICombatant target = _combatants[t];
                if (ReferenceEquals(target, source) || target.IsDead || target.Team == source.Team) continue;
                if (_resolver.HasHit(instance, target.Id)) continue;
                if (window.skipTargetsHitByParent && parent != instance && _resolver.HasHit(parent, target.Id)) continue;
                Capsule body;
                target.GetBodyVolume(tick, out body);
                float bodyRadius = body.Radius > 0f ? body.Radius + Mathf.Max((body.A - body.B).magnitude, 0f) : DefaultBodyRadius;
                Vector3 d = target.SimPosition - p1;
                d.y = 0f;
                if (d.magnitude > broad + bodyRadius) continue;

                bool hitThisTarget = false;
                float minDist = float.MaxValue;
                for (int c = 0; c < track.ChainLength && !hitThisTarget; c++)
                {
                    if (track.ShapeSetOf(c) != window.shapeSetIndex) continue;
                    Capsule l0, l1; ContactBand band0, band;
                    if (!track.TryGetLocal(local, c, out l1, out band)) continue;
                    if (!track.TryGetLocal(prevLocal, c, out l0, out band0)) l0 = l1;
                    Capsule w0 = CapsuleMath.ToWorld(in l0, p0, y0);
                    Capsule w1 = CapsuleMath.ToWorld(in l1, p1, y1);
                    if (prevLocal == local) w0 = w1;
                    float moved = CapsuleMath.MaxEndpointTravel(in w0, in w1);
                    int k = moved <= 1e-5f ? 1 : (int)Math.Ceiling(moved / step);
                    if (k < 1) k = 1;
                    for (int s = 1; s <= k && !hitThisTarget; s++)
                    {
                        float u = s / (float)k;
                        Capsule cap = CapsuleMath.Lerp(in w0, in w1, u);
                        int hurtboxes = target.HurtboxCount;
                        for (int h = 0; h < hurtboxes; h++)
                        {
                            Capsule hurt; HurtZone zone; SurfaceFamily surface;
                            target.GetHurtbox(h, tick - 1, u, out hurt, out zone, out surface);
                            if (hurt.Radius <= 0f) continue;
                            Vector3 point, normal; float dist;
                            bool overlap = CapsuleMath.Overlap(in cap, in hurt, out point, out normal, out dist);
                            if (dist < minDist) minDist = dist;
                            if (!overlap) continue;
                            HitRequest req = new HitRequest(instance, source.Id, target.Id, def.IdHash, tick, u, h, zone, surface, band,
                                point, normal, charge, false, 0);
                            RequestsEmitted++;
                            _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, tick), instance.Value), target.Id.Value), u);
                            _hash = ReplayHash.Mix(_hash, h);
                            _resolver.Resolve(in req, def, w);
                            hitThisTarget = true;
                            break; // first hurtbox wins: one request per target per instance
                        }
                    }
                }
                if (target.Team == Team.Player) TrackCloseCall(instance, target.Id, minDist, hitThisTarget);
            }
        }

        private void TrackCloseCall(AttackInstanceId instance, CombatantId target, float minDist, bool hit)
        {
            int free = -1;
            for (int i = 0; i < _closeCalls.Length; i++)
            {
                if (_closeCalls[i].Active && _closeCalls[i].Instance == instance && _closeCalls[i].Target == target)
                {
                    if (minDist < _closeCalls[i].MinDistance) _closeCalls[i].MinDistance = minDist;
                    if (hit) _closeCalls[i].Hit = true;
                    return;
                }
                if (!_closeCalls[i].Active && free < 0) free = i;
            }
            if (free < 0) return;
            _closeCalls[free].Active = true;
            _closeCalls[free].Instance = instance;
            _closeCalls[free].Target = target;
            _closeCalls[free].MinDistance = minDist;
            _closeCalls[free].Hit = hit;
        }
    }
}
