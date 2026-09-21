// Bellwrought.Player — the movement authority (SHARED_CONTRACTS §1; A3 §3): fixed-step planar capsule sweep through
// IWorldQuery against static arena geometry, authored displacement curves (no Animator root motion), facing rotation
// with correction caps, soft-body push against boss volumes that never tunnels a wall, and a prev/cur pose pair for
// render interpolation and for HitDetection's tick-1 root pose.
using System;
using System.Collections.Generic;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Player
{
    public sealed class PlayerMotor : ISimulationStep
    {
        public enum MotionMode : byte { Free, Rooted, Authored, Knockback, Leap }

        private const int SlideIterations = 3;
        private const float MinMove = 0.001f;
        private const float OverlapReportRepeatTicks = 30;

        private readonly PlayerBaselineDefinition _baseline;
        private readonly IPresentationEventPublisher _publisher;
        private readonly CombatantId _owner;
        private readonly List<ICombatant> _softBodies = new List<ICombatant>(4);
        private IWorldQuery _world;
        private WeaponDefinition _weapon;

        private Vector3 _position;
        private Vector3 _prevPosition;
        private float _yaw;
        private float _prevYaw;
        private Vector3 _velocity;
        private long _currentTick = -1;

        // per-tick commands (set by the state machine before the Motors phase)
        private MotionMode _mode = MotionMode.Free;
        private Vector3 _moveInput;
        private float _speedScale = 1f;
        private bool _facingEnabled;
        private float _facingTarget;
        private float _facingRate;
        private float _capRemaining = float.MaxValue;
        private MotionSpec _authored;
        private long _authoredStart;
        private float _authoredYaw;
        private float _authoredScale = 1f;
        private float _authoredProgress;
        private float _authoredEase;
        private Vector3 _carry;
        private Vector3 _knockDir;
        private float _knockMetres;
        private int _knockTicks;
        private int _knockElapsed;
        private Vector3 _leapStart;
        private Vector3 _leapTarget;
        private int _leapTicks;
        private int _leapElapsed;
        private long _overlapSince = -1;
        private long _overlapLastReport = long.MinValue;

        public PlayerMotor(PlayerBaselineDefinition baseline, IPresentationEventPublisher publisher, IWorldQuery world, int blockingMask, CombatantId owner)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (publisher == null) throw new ArgumentNullException(nameof(publisher));
            _baseline = baseline;
            _publisher = publisher;
            _world = world;
            BlockingMask = blockingMask;
            _owner = owner;
        }

        public IWorldQuery World { get { return _world; } set { _world = value; } }
        /// <summary>ArenaSolid | ArenaLow (movement blockers). 0 disables sweeps (tests without geometry).</summary>
        public int BlockingMask { get; set; }
        public WeaponDefinition Weapon { get { return _weapon; } set { _weapon = value; } }
        public Vector3 Position => _position;
        public Vector3 PrevPosition => _prevPosition;
        public float Yaw => _yaw;
        public float PrevYaw => _prevYaw;
        public Vector3 Velocity => _velocity;
        public Vector3 Forward => CapsuleMath.YawToForward(_yaw);
        public MotionMode Mode => _mode;
        public float FloorY { get; set; }
        public float Radius => _baseline.CapsuleRadius;
        public float Height => _baseline.CapsuleHeight;
        public Vector3 ChestPoint => _position + new Vector3(0f, _baseline.ChestHeight, 0f);
        public long OverlapSince => _overlapSince;
        public float MoveSpeedMultiplier => _weapon != null ? _weapon.MoveSpeedMultiplier : 1f;
        public float DodgeDistanceMultiplier => _weapon != null ? _weapon.DodgeDistanceMultiplier : 1f;

        // ---------------------------------------------------------------- soft bodies

        public void RegisterSoftBody(ICombatant body)
        {
            if (body != null && !_softBodies.Contains(body)) _softBodies.Add(body);
        }

        public void UnregisterSoftBody(ICombatant body)
        {
            _softBodies.Remove(body);
        }

        // ---------------------------------------------------------------- placement

        /// <summary>Spawn / reset / scenario placement: sets both poses (no interpolation artefact).</summary>
        public void Teleport(Vector3 position, float yawDegrees)
        {
            position.y = FloorY;
            _position = position;
            _prevPosition = position;
            _yaw = CapsuleMath.WrapDegrees(yawDegrees);
            _prevYaw = _yaw;
            _velocity = Vector3.zero;
            _carry = Vector3.zero;
            _mode = MotionMode.Free;
            _overlapSince = -1;
        }

        // ---------------------------------------------------------------- commands

        public void SetFree(Vector3 moveInput, float speedScale)
        {
            _mode = MotionMode.Free;
            _moveInput = moveInput;
            _speedScale = speedScale;
        }

        public void SetRooted()
        {
            _mode = MotionMode.Rooted;
        }

        /// <summary>Authored displacement in the facing frame captured at acceptance (A3 §3.5); scale = weapon dodge multiplier etc.</summary>
        public void BeginAuthored(MotionSpec spec, float frameYaw, float scale, long startTick)
        {
            BeginAuthored(spec, frameYaw, scale, startTick, 0f);
        }

        /// <summary>
        /// Authored displacement in the facing frame captured at acceptance (A3 §3.5); scale = weapon dodge multiplier etc.
        /// <paramref name="easeExponent"/> shapes the travel curve (<see cref="MotionSpec.Progress(float,float)"/>);
        /// 0 keeps the smoothstep every caller used before Wave F.
        /// </summary>
        public void BeginAuthored(MotionSpec spec, float frameYaw, float scale, long startTick, float easeExponent)
        {
            _mode = MotionMode.Authored;
            _authored = spec;
            _authoredYaw = frameYaw;
            _authoredScale = scale;
            _authoredStart = startTick;
            _authoredProgress = 0f;
            _authoredEase = easeExponent;
            TakeMomentum();
        }

        /// <summary>
        /// Wave F (F-7): the momentum an action inherits from the run that started it.
        ///
        /// <see cref="BeginAuthored"/> and <see cref="BeginKnockback"/> both used to do "_velocity = Vector3.zero", so a
        /// roll or a lunge begun at a dead run threw away 4.65 m/s and the authored displacement replayed from a
        /// standstill every time. Speed was never carried through an action. Now the planar velocity at acceptance is
        /// moved into a carry term that is ADDED to the authored displacement and bled off at the authored combat
        /// deceleration, so the authored move keeps its own authored shape and the run adds its own stopping distance
        /// on top: v^2 / (2 x deceleration), which at full run is 4.65^2 / 92 = 0.235 m.
        ///
        /// It is signed, which is the point: a roll WITH the run goes further, and a roll back against it goes shorter,
        /// because you cannot reverse at a sprint for free. A roll from standing carries nothing and travels exactly
        /// its authored distance.
        ///
        /// Capped at what the legs can produce (base move speed x the weapon multiplier) so a Funeral Drop leap or a
        /// boss knockback cannot be laundered into a longer roll.
        /// </summary>
        private void TakeMomentum()
        {
            Vector3 v = _velocity;
            v.y = 0f;
            float cap = _baseline.BaseMoveSpeed * MoveSpeedMultiplier;
            float m = v.magnitude;
            if (m > cap && m > 1e-6f) v *= cap / m;
            _carry = v;
            _velocity = Vector3.zero;
        }

        /// <summary>Planar momentum still being carried into the current authored/knockback move (zero outside them).</summary>
        public Vector3 CarriedMomentum => _carry;

        /// <summary>The yaw the authored displacement is currently being applied along.</summary>
        public float AuthoredFrameYaw => _authoredYaw;

        /// <summary>
        /// Rotates the authored travel frame mid-move (D-024f, the locked lateral roll that circles the target). The
        /// per-tick step is |(forwardMetres, lateralMetres)| x dp x scale and does not depend on this yaw, so turning the
        /// frame bends the path without changing how far the move travels along it. Ignored outside Authored mode.
        /// </summary>
        public void SetAuthoredFrameYaw(float yawDegrees)
        {
            if (_mode != MotionMode.Authored) return;
            _authoredYaw = CapsuleMath.WrapDegrees(yawDegrees);
        }

        public void BeginKnockback(Vector3 direction, float metres, float seconds)
        {
            direction.y = 0f;
            if (metres <= 0f || direction.sqrMagnitude < 1e-8f) { SetRooted(); return; }
            _mode = MotionMode.Knockback;
            _knockDir = direction.normalized;
            _knockMetres = metres;
            _knockTicks = Math.Max(1, Sim.TicksFromSeconds(seconds));
            _knockElapsed = 0;
            TakeMomentum();
        }

        /// <summary>Funeral Drop arc: straight planar travel to the (already swept) target over <paramref name="ticks"/>.</summary>
        public void BeginLeap(Vector3 target, int ticks)
        {
            target.y = FloorY;
            _mode = MotionMode.Leap;
            _leapStart = _position;
            _leapTarget = target;
            _leapTicks = Math.Max(1, ticks);
            _leapElapsed = 0;
            _carry = Vector3.zero;
            _velocity = Vector3.zero;
        }

        /// <summary>Per-tick facing command: rotate toward <paramref name="targetYaw"/> at <paramref name="rateDegPerSec"/>, bounded by the remaining correction cap.</summary>
        public void SetFacing(float targetYaw, float rateDegPerSec)
        {
            _facingEnabled = rateDegPerSec > 0f;
            _facingTarget = targetYaw;
            _facingRate = rateDegPerSec;
        }

        /// <summary>Total correction allowed from now on (attack acceptance: AttackDefinition.CorrectionCapDegrees). float.MaxValue = unlimited.</summary>
        public void SetCorrectionCap(float capDegrees)
        {
            _capRemaining = capDegrees;
        }

        public float CorrectionCapRemaining => _capRemaining;

        public void HoldFacing()
        {
            _facingEnabled = false;
        }

        /// <summary>Sweeps a ground target along <paramref name="direction"/> up to <paramref name="maxMetres"/> and back off the first blocker/boss body (Funeral Drop target rule).</summary>
        public Vector3 ResolveLeapTarget(Vector3 direction, float maxMetres, float backOffMetres, long tick)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-8f) direction = Forward;
            direction.Normalize();
            float distance = maxMetres;
            Vector3 p0 = _position + new Vector3(0f, Radius, 0f);
            Vector3 p1 = _position + new Vector3(0f, Height - Radius, 0f);
            if (_world != null && BlockingMask != 0)
            {
                Vector3 hitPoint, hitNormal; float fraction;
                if (_world.CapsuleSweep(p0, p1, Radius, direction * maxMetres, BlockingMask, out hitPoint, out hitNormal, out fraction))
                    distance = Math.Max(0f, fraction * maxMetres - backOffMetres);
            }
            for (int i = 0; i < _softBodies.Count; i++)
            {
                Capsule body;
                _softBodies[i].GetBodyVolume(tick, out body);
                if (body.Radius <= 0f) continue;
                Vector3 c = (body.A + body.B) * 0.5f;
                c.y = _position.y;
                Vector3 toBody = c - _position;
                float along = Vector3.Dot(toBody, direction);
                if (along <= 0f) continue;
                float perp = (toBody - direction * along).magnitude;
                float reach = body.Radius + Radius;
                if (perp >= reach) continue;
                float back = along - Mathf.Sqrt(Math.Max(0f, reach * reach - perp * perp)) - backOffMetres;
                if (back < distance) distance = Math.Max(0f, back);
            }
            return _position + direction * distance;
        }

        // ---------------------------------------------------------------- tick

        /// <summary>Driver phase Motors.</summary>
        public void Tick(long tick)
        {
            _currentTick = tick;
            _prevPosition = _position;
            _prevYaw = _yaw;

            if (_facingEnabled)
            {
                float step = _facingRate * Sim.FixedDelta;
                if (step > _capRemaining) step = _capRemaining;
                float before = _yaw;
                _yaw = CapsuleMath.MoveTowardsYaw(_yaw, _facingTarget, step);
                float used = Math.Abs(CapsuleMath.WrapDegrees(_yaw - before));
                if (_capRemaining != float.MaxValue) _capRemaining = Math.Max(0f, _capRemaining - used);
            }

            Vector3 delta = Vector3.zero;
            switch (_mode)
            {
                case MotionMode.Free:
                {
                    _carry = Vector3.zero;
                    Vector3 desired = _moveInput * (_baseline.BaseMoveSpeed * MoveSpeedMultiplier * _speedScale);
                    _velocity = Approach(_velocity, desired, _baseline.Acceleration, _baseline.Deceleration);
                    delta = _velocity * Sim.FixedDelta;
                    break;
                }
                case MotionMode.Rooted:
                {
                    // Rooted already carried momentum correctly: it decelerates from whatever you were doing.
                    _carry = Vector3.zero;
                    _velocity = Approach(_velocity, Vector3.zero, _baseline.Acceleration, _baseline.Deceleration);
                    delta = _velocity * Sim.FixedDelta;
                    break;
                }
                case MotionMode.Authored:
                {
                    float seconds = (float)((tick - _authoredStart) * Sim.FixedDeltaD);
                    float progress = _authored.Progress(seconds, _authoredEase);
                    float dp = progress - _authoredProgress;
                    _authoredProgress = progress;
                    Vector3 fwd = CapsuleMath.YawToForward(_authoredYaw);
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                    delta = (fwd * (_authored.forwardMetres * dp) + right * (_authored.lateralMetres * dp)) * _authoredScale;
                    delta += BleedCarry();
                    _velocity = delta / Sim.FixedDelta;
                    break;
                }
                case MotionMode.Knockback:
                {
                    if (_knockElapsed < _knockTicks)
                    {
                        delta = _knockDir * (_knockMetres / _knockTicks) + BleedCarry();
                        _knockElapsed++;
                        _velocity = delta / Sim.FixedDelta;
                    }
                    else
                    {
                        _mode = MotionMode.Rooted;
                        _carry = Vector3.zero;
                        _velocity = Vector3.zero;
                    }
                    break;
                }
                case MotionMode.Leap:
                {
                    // Funeral Drop lerps to an already-swept ground target; adding momentum would overshoot it, so the
                    // leap is the one authored move that does not carry.
                    _carry = Vector3.zero;
                    _leapElapsed++;
                    float t = _leapElapsed >= _leapTicks ? 1f : _leapElapsed / (float)_leapTicks;
                    Vector3 want = Vector3.Lerp(_leapStart, _leapTarget, t);
                    delta = want - _position;
                    _velocity = delta / Sim.FixedDelta;
                    if (_leapElapsed >= _leapTicks) _mode = MotionMode.Rooted;
                    break;
                }
            }
            delta.y = 0f;
            MoveSwept(delta);
            ResolveSoftBodies(tick);
            _position.y = FloorY;
        }

        /// <summary>This tick's share of the inherited momentum; bleeds the term off at the authored combat deceleration.</summary>
        private Vector3 BleedCarry()
        {
            if (_carry.sqrMagnitude < 1e-8f) { _carry = Vector3.zero; return Vector3.zero; }
            Vector3 step = _carry * Sim.FixedDelta;
            float bleed = _baseline.Deceleration * Sim.FixedDelta;
            float m = _carry.magnitude;
            _carry = bleed >= m ? Vector3.zero : _carry * ((m - bleed) / m);
            return step;
        }

        private static Vector3 Approach(Vector3 current, Vector3 desired, float accel, float decel)
        {
            Vector3 diff = desired - current;
            float dist = diff.magnitude;
            if (dist < 1e-6f) return desired;
            bool speedingUp = desired.sqrMagnitude > current.sqrMagnitude && Vector3.Dot(desired, current) >= 0f;
            float rate = (speedingUp ? accel : decel) * Sim.FixedDelta;
            if (rate >= dist) return desired;
            return current + diff * (rate / dist);
        }

        /// <summary>Move-to-contact-minus-skin and slide, at most three iterations; remainders below 1 mm are dropped (no corner jitter).</summary>
        private void MoveSwept(Vector3 delta)
        {
            if (_world == null || BlockingMask == 0)
            {
                _position += delta;
                return;
            }
            float skin = _baseline.SkinMetres;
            for (int iter = 0; iter < SlideIterations; iter++)
            {
                float len = delta.magnitude;
                if (len < MinMove) break;
                Vector3 p0 = _position + new Vector3(0f, Radius, 0f);
                Vector3 p1 = _position + new Vector3(0f, Height - Radius, 0f);
                Vector3 hitPoint, hitNormal; float fraction;
                if (!_world.CapsuleSweep(p0, p1, Radius, delta, BlockingMask, out hitPoint, out hitNormal, out fraction))
                {
                    _position += delta;
                    return;
                }
                Vector3 dir = delta / len;
                float allowed = fraction * len - skin;
                if (allowed < 0f) allowed = 0f;
                _position += dir * allowed;
                Vector3 remaining = delta - dir * allowed;
                Vector3 n = hitNormal;
                n.y = 0f;
                if (n.sqrMagnitude < 1e-8f) break;
                n.Normalize();
                float into = Vector3.Dot(remaining, n);
                if (into < 0f) remaining -= n * into; // slide along the tangent
                remaining.y = 0f;
                delta = remaining;
            }
        }

        /// <summary>Boss body volumes are sim-side capsules: push out along the planar MTV at ≤ softPushSpeed, swept against walls (never through them).</summary>
        private void ResolveSoftBodies(long tick)
        {
            bool overlapping = false;
            for (int i = 0; i < _softBodies.Count; i++)
            {
                ICombatant body = _softBodies[i];
                if (body.IsDead) continue;
                Capsule c;
                body.GetBodyVolume(tick, out c);
                if (c.Radius <= 0f) continue;
                Vector3 a = c.A, b = c.B;
                a.y = 0f; b.y = 0f;
                Vector3 p = _position; p.y = 0f;
                Vector3 closest = ClosestOnSegment(a, b, p);
                Vector3 away = p - closest;
                float dist = away.magnitude;
                float reach = c.Radius + Radius;
                float overlap = reach - dist;
                if (overlap <= 0f) continue;
                overlapping = true;
                Vector3 dir = dist > 1e-5f ? away / dist : CapsuleMath.YawToForward(_yaw + 180f);
                float push = Math.Min(overlap, _baseline.SoftPushSpeed * Sim.FixedDelta);
                Vector3 before = _position;
                MoveSwept(dir * push);
                Vector3 stillAway = _position - closest; stillAway.y = 0f;
                if (stillAway.magnitude < reach - 1e-4f && (_position - before).magnitude < push * 0.5f)
                {
                    // blocked by a wall: slide along the wall tangent instead of tunnelling
                    Vector3 tangent = new Vector3(dir.z, 0f, -dir.x);
                    MoveSwept(tangent * push);
                }
                if (_overlapSince < 0) _overlapSince = tick;
                // _overlapLastReport starts at long.MinValue; `tick - long.MinValue` overflows negative, so guard the first report explicitly.
                else if (tick - _overlapSince >= _baseline.BodyOverlapReportTicks && (_overlapLastReport == long.MinValue || tick - _overlapLastReport >= OverlapReportRepeatTicks))
                {
                    _overlapLastReport = tick;
                    float seconds = (float)((tick - _overlapSince) * Sim.FixedDeltaD);
                    _publisher.Publish(new BodyOverlapPersisting(tick, body.Id, _owner, seconds));
                    IBodyOverlapResolver resolver = body as IBodyOverlapResolver;
                    if (resolver != null) resolver.OnBodyOverlapPersisting(_owner, seconds);
                }
            }
            if (!overlapping) _overlapSince = -1;
        }

        private static Vector3 ClosestOnSegment(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-8f) return a;
            float t = Vector3.Dot(p - a, ab) / len2;
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            return a + ab * t;
        }

        // ---------------------------------------------------------------- poses

        /// <summary>Root pose at a tick: the current tick (or later) gives the current pose, the previous tick the previous pose.</summary>
        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            if (tick < _currentTick)
            {
                position = _prevPosition;
                yawDegrees = _prevYaw;
            }
            else
            {
                position = _position;
                yawDegrees = _yaw;
            }
        }

        /// <summary>Render interpolation between the previous and current sim pose.</summary>
        public void Interpolate(float alpha, out Vector3 position, out float yawDegrees)
        {
            if (alpha < 0f) alpha = 0f; else if (alpha > 1f) alpha = 1f;
            position = Vector3.LerpUnclamped(_prevPosition, _position, alpha);
            yawDegrees = _prevYaw + CapsuleMath.WrapDegrees(_yaw - _prevYaw) * alpha;
        }
    }
}
