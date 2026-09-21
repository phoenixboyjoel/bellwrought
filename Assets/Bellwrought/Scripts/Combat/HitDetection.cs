// Bellwrought.Combat — capsule-vs-capsule hit detection between baked tracks at 60 Hz with dense sub-sampling for
// fast arcs (spec §10.6; D-006; A3 §5.2). No collider decides a hit. Emits one HitRequest per (instance, target)
// contact; the resolver owns uniqueness. Critic cycle 1 defect 2 (fix wave 2): when several chain links overlap the
// same target in one tick the request carries the highest contact-band scale (tie: earliest sub-sample, then lowest link);
// a link whose band scales damage AND Break to 0 (the Maul haft) is a pass-through: it never registers the target and
// never emits a request, so the head that follows it in the arc still lands.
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

        /// <summary>One swept capsule of an open window at a given tick, in world space (overlay / analysis ledger; A3 §5.8, critic E10).</summary>
        public readonly struct ActiveShape
        {
            public readonly CombatantId Owner;
            public readonly AttackInstanceId Instance;
            public readonly int AttackIdHash;
            public readonly int WindowIndex;
            public readonly int Link;
            public readonly Capsule Shape;
            public readonly ContactBand Band;
            /// <summary>True when this link's band scales both damage and Break to 0 (a pass-through segment such as the Maul haft).</summary>
            public readonly bool ZeroScale;
            public ActiveShape(CombatantId owner, AttackInstanceId instance, int attackIdHash, int windowIndex, int link, Capsule shape, ContactBand band, bool zeroScale)
            {
                Owner = owner; Instance = instance; AttackIdHash = attackIdHash; WindowIndex = windowIndex; Link = link; Shape = shape; Band = band; ZeroScale = zeroScale;
            }
        }

        private struct Candidate
        {
            public bool Found;
            public float Scale;
            public float U;
            public int Link;
            public int Hurtbox;
            public HurtZone Zone;
            public SurfaceFamily Surface;
            public ContactBand Band;
            public Vector3 Point;
            public Vector3 Normal;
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
                if (source == null) continue;
                // A dead attacker's window is closed, not abandoned: every HitboxActivated owes a HitboxDeactivated, and the
                // close-call track it opened owes the player its answer (D-6; previously a death mid-swing leaked both).
                if (source.IsDead)
                {
                    CloseOpenWindows(source, tick);
                    continue;
                }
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
                // The overlay capsule is the link that can actually hurt: highest band scale, ties to the outermost link
                // (Maul head, Glaive blade, Vigil tip), never the pass-through haft (critic cycle 1, E10 / C3 defect 1).
                float bestScale = -1f;
                for (int c = 0; c < track.ChainLength; c++)
                {
                    Capsule local; ContactBand band;
                    if (track.ShapeSetOf(c) != def.ActiveWindow(w).shapeSetIndex || !track.TryGetLocal(def.ActiveStartTick(w), c, out local, out band)) continue;
                    float scale = BandScale(def, band);
                    if (scale < bestScale) continue;
                    bestScale = scale;
                    shape = CapsuleMath.ToWorld(in local, pos, yaw);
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

        /// <summary>Damage-or-Break scale of a band for the definition: the larger of the two so a Break-only band still counts; 0 = pass-through.</summary>
        public static float BandScale(AttackDefinition def, ContactBand band)
        {
            float dmg, brk;
            def.ContactBands.Scale(band, out dmg, out brk);
            if (dmg < 0f) dmg = 0f;
            if (brk < 0f) brk = 0f;
            return dmg >= brk ? dmg : brk;
        }

        /// <summary>
        /// Every swept capsule of every open window at <paramref name="tick"/> (world space, the pose HitDetection tests on
        /// that tick), for the hit-shape overlay and the analysis ledger. Returns the number of shapes (writes up to
        /// <paramref name="into"/>.Length of them; a null buffer only counts).
        /// </summary>
        public int CopyActiveShapes(long tick, ActiveShape[] into)
        {
            int n = 0;
            for (int i = 0; i < _count; i++)
            {
                IAttackTrackSource source = _combatants[i] as IAttackTrackSource;
                if (source == null || source.IsDead) continue;
                AttackDefinition def = source.ActiveDefinition;
                if (def == null) continue;
                long local = tick - source.ActiveAttackStartTick;
                if (local < 0) continue;
                HitShapeTrack track = def.HitShapes;
                if (track == null || track.IsEmpty) continue;
                Vector3 pos; float yaw;
                source.GetRootPose(tick, out pos, out yaw);
                for (int w = 0; w < def.ActiveWindowCount; w++)
                {
                    if (local < def.ActiveStartTick(w) || local >= def.ActiveEndTick(w)) continue;
                    int set = def.ActiveWindow(w).shapeSetIndex;
                    AttackInstanceId instance = source.InstanceForWindow(w);
                    for (int c = 0; c < track.ChainLength; c++)
                    {
                        Capsule l; ContactBand band;
                        if (track.ShapeSetOf(c) != set || !track.TryGetLocal((int)local, c, out l, out band)) continue;
                        if (into != null && n < into.Length)
                            into[n] = new ActiveShape(source.Id, instance, def.IdHash, w, c, CapsuleMath.ToWorld(in l, pos, yaw), band, BandScale(def, band) <= 0f);
                        n++;
                    }
                }
            }
            return n;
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

                // Every link of the shape set is swept; the request carries the best contact of the tick:
                // highest band scale, then the earliest sub-sample, then the lowest link. Zero-scale links never compete.
                Candidate best = default;
                float minDist = float.MaxValue;
                int hurtboxes = target.HurtboxCount;
                for (int c = 0; c < track.ChainLength; c++)
                {
                    if (track.ShapeSetOf(c) != window.shapeSetIndex) continue;
                    Capsule l0, l1; ContactBand band0, band;
                    if (!track.TryGetLocal(local, c, out l1, out band)) continue;
                    if (!track.TryGetLocal(prevLocal, c, out l0, out band0)) l0 = l1;
                    float scale = BandScale(def, band);
                    bool zero = scale <= 0f;
                    Capsule w0 = CapsuleMath.ToWorld(in l0, p0, y0);
                    Capsule w1 = CapsuleMath.ToWorld(in l1, p1, y1);
                    if (prevLocal == local) w0 = w1;
                    float moved = CapsuleMath.MaxEndpointTravel(in w0, in w1);
                    int k = moved <= 1e-5f ? 1 : (int)Math.Ceiling(moved / step);
                    if (k < 1) k = 1;
                    bool linkHit = false;
                    for (int s = 1; s <= k && !linkHit; s++)
                    {
                        float u = s / (float)k;
                        Capsule cap = CapsuleMath.Lerp(in w0, in w1, u);
                        for (int h = 0; h < hurtboxes; h++)
                        {
                            Capsule hurt; HurtZone zone; SurfaceFamily surface;
                            target.GetHurtbox(h, tick - 1, u, out hurt, out zone, out surface);
                            if (hurt.Radius <= 0f) continue;
                            Vector3 point, normal; float dist;
                            bool overlap = CapsuleMath.Overlap(in cap, in hurt, out point, out normal, out dist);
                            if (!zero && dist < minDist) minDist = dist; // a pass-through segment is not a near miss either
                            if (!overlap) continue;
                            linkHit = true; // the first hurtbox at the earliest sub-sample decides this link's contact
                            if (zero) break;  // pass-through: no request, no registration (critic cycle 1 defect 2)
                            bool better = !best.Found || scale > best.Scale || (scale == best.Scale && (u < best.U || (u == best.U && c < best.Link)));
                            if (better)
                            {
                                best.Found = true; best.Scale = scale; best.U = u; best.Link = c; best.Hurtbox = h;
                                best.Zone = zone; best.Surface = surface; best.Band = band; best.Point = point; best.Normal = normal;
                            }
                            break;
                        }
                    }
                }
                if (best.Found)
                {
                    HitRequest req = new HitRequest(instance, source.Id, target.Id, def.IdHash, tick, best.U, best.Hurtbox, best.Zone, best.Surface, best.Band,
                        best.Point, best.Normal, charge, false, 0);
                    RequestsEmitted++;
                    _hash = ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(ReplayHash.Mix(_hash, tick), instance.Value), target.Id.Value), best.U);
                    _hash = ReplayHash.Mix(_hash, best.Hurtbox);
                    _resolver.Resolve(in req, def, w);
                }
                if (target.Team == Team.Player) TrackCloseCall(instance, target.Id, minDist, best.Found);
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
