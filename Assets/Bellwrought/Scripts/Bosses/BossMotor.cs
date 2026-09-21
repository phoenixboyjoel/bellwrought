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
        private float _goalDistance = -1f;
        private bool _facingLocked;

        /// <summary>Base move speed (Morrowfang 4.2 m/s) — data on the boss definition in F2; default here.</summary>
        public float MoveSpeed = 4.2f;
        /// <summary>Acquire turn rate, degrees per second (scaled by PhaseRuntime.AcquireTurnRateScale).</summary>
        public float TurnRateDegreesPerSecond = 180f;
        /// <summary>
        /// Where the boss RESTS when nothing else is asked of it. It is not, and must not become, a definition of which
        /// distances are useful: the brain owns that, because the brain holds the branch bands (R-040). The motor used to
        /// treat this band as "good enough", which is how a hound standing at 3.50 m with nothing selectable stood there.
        /// </summary>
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
        /// <summary>The distance the current goal is walking to in metres, or negative for "use the preferred band".</summary>
        public float GoalDistanceMetres => _goalDistance;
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
            _goalDistance = -1f;
            _facingLocked = false;
        }

        /// <summary>
        /// <paramref name="desiredDistanceMetres"/> is the boss-to-player distance the brain wants, or a negative value
        /// for "use the preferred band" — which is what every caller that has no opinion passes, so their behaviour is
        /// unchanged to the metre (R-040 changes the frozen path only).
        /// </summary>
        public void SetGoal(RepositionGoal goal, Vector3 target, float desiredDistanceMetres = -1f)
        {
            _goal = goal;
            _goalTarget = target;
            _goalDistance = desiredDistanceMetres;
        }

        public void ClearGoal() { _goal = RepositionGoal.None; _goalDistance = -1f; }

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

        /// <summary>
        /// One tick of goal-driven movement (Reposition state). Attack displacement curves call <see cref="Displace"/>
        /// instead.
        ///
        /// R-040, and the rule that closes it: <b>a reposition always moves.</b> The boss only enters Reposition because
        /// the brain could not select anything, so a goal whose stop condition is already satisfied is a boss standing
        /// still for a reason the player cannot see — and that is exactly what froze Phase Two at 3.50 m, where the
        /// preferred band 2.5-4.0 m contains the arcs' own parking distance. Two rules do the work: the brain's goal
        /// carries the distance it wants (so the direction is informed rather than a phase default), and a goal that
        /// resolves to zero displacement falls through to a strafe, which always moves and always changes the bearing.
        /// Neither is a tuning value and no authored band moved.
        /// </summary>
        public void TickReposition(Vector3 playerPosition, bool hasPlayer)
        {
            _previousPosition = _position;
            _previousYaw = _yaw;
            if (_goal == RepositionGoal.None || !hasPlayer) return;
            Vector3 toPlayer = playerPosition - _position; toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dir = dist > 1e-4f ? toPlayer / dist : Forward;
            float step = MoveSpeed * Sim.FixedDelta;
            Vector3 move = Vector3.zero;
            float travel = step;
            switch (_goal)
            {
                case RepositionGoal.Approach:
                {
                    float stop = _goalDistance >= 0f ? _goalDistance : PreferredBandMax;
                    if (dist > stop) { move = dir; travel = Mathf.Min(step, dist - stop); }
                    break;
                }
                case RepositionGoal.Retreat:
                {
                    float stop = _goalDistance >= 0f ? _goalDistance : PreferredBandMax;
                    if (dist < stop) { move = -dir; travel = Mathf.Min(step, stop - dist); }
                    break;
                }
                case RepositionGoal.Circle:
                    move = new Vector3(dir.z, 0f, -dir.x);
                    break;
                case RepositionGoal.ToBand:
                    if (dist > PreferredBandMax) { move = dir; travel = Mathf.Min(step, dist - PreferredBandMax); }
                    else if (dist < PreferredBandMin) { move = -dir; travel = Mathf.Min(step, PreferredBandMin - dist); }
                    break;
            }
            if (move.sqrMagnitude <= 1e-8f)
            {
                move = new Vector3(dir.z, 0f, -dir.x);   // liveness: never inert while repositioning
                travel = step;
            }
            if (travel <= 0f || move.sqrMagnitude <= 1e-8f) return;
            Displace(move.normalized * travel);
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
