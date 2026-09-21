// Bellwrought.Bosses — minimal kinematic boss motor (SHARED_CONTRACTS §1 "boss motors follow the same rule": authored
// displacement, no root motion, no physics). Fencepost 1 needs only turning and a goal-based reposition inside a circular
// arena; per-attack MotionProfiles (pounce flight, rush, arc) extend this in Fencepost 2. Integrates on the 60 Hz tick.
using UnityEngine;

namespace Bellwrought.Bosses
{
    public sealed class BossMotor
    {
        private readonly BossRuntime _rt;
        private Vector3 _position;
        private float _yaw;
        private Vector3 _previousPosition;
        private float _previousYaw;
        private RepositionGoal _goal = RepositionGoal.None;
        private Vector3 _goalTarget;
        private bool _facingLocked;

        /// <summary>Base move speed (Morrowfang 4.2 m/s) — data on the boss definition in F2; default here.</summary>
        public float MoveSpeed = 4.2f;
        /// <summary>Acquire turn rate, degrees per second (scaled by PhaseRuntime.AcquireTurnRateScale).</summary>
        public float TurnRateDegreesPerSecond = 180f;
        public float PreferredBandMin = 2.5f;
        public float PreferredBandMax = 4.0f;

        public BossMotor(BossRuntime runtime, Vector3 startPosition, float startYaw)
        {
            _rt = runtime;
            Teleport(startPosition, startYaw);
        }

        public Vector3 Position => _position;
        public Vector3 PreviousPosition => _previousPosition;
        public float YawDegrees => _yaw;
        public float PreviousYawDegrees => _previousYaw;
        public Vector3 Forward => Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
        public RepositionGoal Goal => _goal;
        public bool FacingLocked => _facingLocked;

        /// <summary>Reset / scenario placement. No interpolation history.</summary>
        public void Teleport(Vector3 position, float yaw)
        {
            position = ClampToArena(position);
            _position = position;
            _previousPosition = position;
            _yaw = yaw;
            _previousYaw = yaw;
            _goal = RepositionGoal.None;
            _facingLocked = false;
        }

        public void SetGoal(RepositionGoal goal, Vector3 target)
        {
            _goal = goal;
            _goalTarget = target;
        }

        public void ClearGoal() { _goal = RepositionGoal.None; }

        /// <summary>Tracking lock (A4 §6): once locked, the facing no longer follows the target until unlocked at Recover.</summary>
        public void LockFacing(bool locked) { _facingLocked = locked; }

        /// <summary>
        /// Rotate the body along an attack's own authored path (A4 §6: sweepAroundBody attacks "rotate along their
        /// authored path; the path itself was fixed at selection"). This deliberately ignores the facing lock, because
        /// the lock exists to stop the boss TRACKING the player and this is not tracking: the path was frozen at the
        /// step's lock tick and this yaw is a pure function of it. Nothing may call this with a value derived from the
        /// player's current position.
        /// </summary>
        public void SetPathYaw(float yawDegrees) { _yaw = yawDegrees; }

        /// <summary>Turn toward the target at the given rate scale (Acquisition / Commitment stages); no-op while locked.</summary>
        public void TurnToward(Vector3 target, float rateScale)
        {
            if (_facingLocked) return;
            Vector3 d = target - _position; d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return;
            float desired = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float maxStep = TurnRateDegreesPerSecond * rateScale * Sim.FixedDelta;
            _yaw = Mathf.MoveTowardsAngle(_yaw, desired, maxStep);
        }

        /// <summary>One tick of goal-driven movement (Reposition state). Attack displacement curves call <see cref="Displace"/> instead.</summary>
        public void TickReposition(Vector3 playerPosition, bool hasPlayer)
        {
            _previousPosition = _position;
            _previousYaw = _yaw;
            if (_goal == RepositionGoal.None || !hasPlayer) return;
            Vector3 toPlayer = playerPosition - _position; toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 1e-4f ? toPlayer / dist : Forward;
            Vector3 move = Vector3.zero;
            switch (_goal)
            {
                case RepositionGoal.Approach:
                    if (dist > PreferredBandMax) move = dir;
                    break;
                case RepositionGoal.Retreat:
                    if (dist < PreferredBandMax) move = -dir;
                    break;
                case RepositionGoal.Circle:
                    move = new Vector3(dir.z, 0f, -dir.x);
                    break;
                case RepositionGoal.ToBand:
                    if (dist > PreferredBandMax) move = dir; else if (dist < PreferredBandMin) move = -dir;
                    break;
            }
            if (move.sqrMagnitude > 0f) Displace(move * (MoveSpeed * Sim.FixedDelta));
        }

        /// <summary>Apply an authored displacement for this tick; clamped to the arena circle (walls stop, never teleport).</summary>
        public bool Displace(Vector3 delta)
        {
            delta.y = 0f;
            Vector3 target = _position + delta;
            Vector3 clamped = ClampToArena(target);
            _position = clamped;
            return (clamped - target).sqrMagnitude > 1e-6f; // true = wall contact this tick
        }

        public void BeginTick()
        {
            _previousPosition = _position;
            _previousYaw = _yaw;
        }

        private Vector3 ClampToArena(Vector3 p)
        {
            Vector3 rel = p - _rt.ArenaCenter; rel.y = 0f;
            float maxR = _rt.ArenaRadius - _rt.BodyRadius;
            if (maxR < 0f) maxR = 0f;
            if (rel.sqrMagnitude > maxR * maxR)
            {
                rel = rel.normalized * maxR;
                p = _rt.ArenaCenter + rel;
            }
            p.y = _rt.ArenaCenter.y;
            return p;
        }
    }
}
