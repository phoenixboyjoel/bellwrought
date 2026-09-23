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
        /// <summary>+1 or -1: which way the next Circle goal sweeps. Flipped on entry to Circle so consecutive rests alternate.</summary>
        private float _circleSign = 1f;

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
            _circleSign = 1f;
        }

        /// <summary>
        /// <paramref name="desiredDistanceMetres"/> is the boss-to-player distance the brain wants, or a negative value
        /// for "use the preferred band" — which is what every caller that has no opinion passes, so their behaviour is
        /// unchanged to the metre (R-040 changes the frozen path only).
        /// </summary>
        public void SetGoal(RepositionGoal goal, Vector3 target, float desiredDistanceMetres = -1f)
        {
            // Wave G / G2: alternate which way a Circle sweeps, but only on ENTRY to Circle. Reposition re-decides and
            // re-issues its goal every tick (A4 §4.3), so flipping unconditionally here would reverse the sweep 60
            // times a second and the hound would vibrate instead of pace. Deterministic: a pure function of the order
            // goals were issued in, with no RNG draw and nothing read from the player.
            // Wave H / H4 generalised this from Circle to every SWEEPING goal, for the same reason and with the same
            // guard: BackAndSide is a spacing act that can be drawn twice in a row, and two identical sweeps in a row
            // would put the hound back on the same side both times.
            if (IsSweeping(goal) && !IsSweeping(_goal)) _circleSign = -_circleSign;
            _goal = goal;
            _goalTarget = target;
            _goalDistance = desiredDistanceMetres;
        }

        private static bool IsSweeping(RepositionGoal g) => g == RepositionGoal.Circle || g == RepositionGoal.BackAndSide;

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
                {
                    // Wave G / G2: Circle existed in the enum and no boss ever asked for it. The rest beat does, so it
                    // has to actually hold a radius: a pure tangent walks the radius out by step²/2r every tick, which
                    // over a long circle turns "pacing" into "backing off". The radial term is the error itself,
                    // clamped to the same per-tick step, so the sweep is a circle and not a spiral. No new speed
                    // constant: the rest moves at the motor's own MoveSpeed, exactly like the liveness strafe.
                    // WHERE a circle holds, and why it is the preferred band when nobody names a distance. That band is
                    // documented above as "where the boss RESTS when nothing else is asked of it", and until Wave G
                    // nothing ever rested: every authored melee lunge walks the hound forward (the rake 0.9 m, the snap
                    // 0.55 m) and no goal ever walked it back, so it crept in and stayed there. MEASURED, before this
                    // line existed: 76% of all branches froze inside 2.0 m and only 0.6% between 3.0 and 3.5 m
                    // (MorrowfangDanceTests, separation-at-freeze histogram) - against a resting band of 2.5-4.0 m. At
                    // that separation only three of Phase One's seven branches are legal and two of them share a
                    // no-consecutive group, which is exactly the rake <-> snap alternation the fight reads as. The rest
                    // beat is the one moment nothing else IS asked of the motor, so it is the right and only place to
                    // put the band back in force. No authored band moved and no attack range changed.
                    Vector3 tangent = new Vector3(dir.z, 0f, -dir.x) * _circleSign;
                    float hold = _goalDistance >= 0f ? _goalDistance : Mathf.Clamp(dist, PreferredBandMin, PreferredBandMax);
                    float error = dist - hold;                                // > 0: too far out, close in along dir
                    float correction = Mathf.Clamp(error, -step, step);
                    Vector3 mixed = tangent * step + dir * correction;
                    if (mixed.sqrMagnitude > 1e-8f)
                    {
                        move = mixed;
                        travel = Mathf.Min(step, mixed.magnitude);
                        break;
                    }
                    move = tangent;
                    break;
                }
                case RepositionGoal.ToBand:
                    if (dist > PreferredBandMax) { move = dir; travel = Mathf.Min(step, dist - PreferredBandMax); }
                    else if (dist < PreferredBandMin) { move = -dir; travel = Mathf.Min(step, PreferredBandMin - dist); }
                    break;
                // ---- WAVE H / H4: the spacing menu (H-R3 R19 GetWellSpace_Act). All three share ONE property that is
                //      the reason they are safe to add to a fight with a kiting problem: they give ground only while
                //      the boss is INSIDE its own resting band. A player who has already run past PreferredBandMax
                //      gets nothing from the boss backing off, so a spacing beat can never become a second escape.
                case RepositionGoal.Backstep:
                {
                    float stop = _goalDistance >= 0f ? _goalDistance : PreferredBandMax;
                    if (dist < stop) { move = -dir; travel = Mathf.Min(step, stop - dist); }
                    break;
                }
                case RepositionGoal.BackAndSide:
                {
                    float stop = _goalDistance >= 0f ? _goalDistance : PreferredBandMax;
                    Vector3 tangent = new Vector3(dir.z, 0f, -dir.x) * _circleSign;
                    Vector3 mixed = tangent * step;
                    if (dist < stop) mixed += -dir * Mathf.Min(step, stop - dist);
                    if (mixed.sqrMagnitude > 1e-8f) { move = mixed; travel = Mathf.Min(step, mixed.magnitude); }
                    break;
                }
                case RepositionGoal.Hold:
                    // R19 BitWait: the boss deliberately does nothing, for a bounded number of ticks the state machine
                    // is counting. It is the ONE goal that is allowed past the liveness rule below, because R-040's
                    // freeze was a boss standing still for a reason the player could not see and could not outlast;
                    // this one ends on its own tick and is the beat the player is meant to spend.
                    return;
            }
            if (move.sqrMagnitude <= 1e-8f)
            {
                move = new Vector3(dir.z, 0f, -dir.x) * _circleSign;   // liveness: never inert while repositioning
                travel = step;
            }
            if (travel <= 0f || move.sqrMagnitude <= 1e-8f) return;
            Displace(move.normalized * travel);
        }

        /// <summary>
        /// WAVE H / H4 - THE TELL STRIDE, AND WHY IT IS NOT A SPEED CHANGE.
        ///
        /// Measured, not assumed: <b>the boss stood perfectly still for the whole of every wind-up.</b> BossEncounter
        /// turned the body during Telegraph and moved nothing, and MorrowfangDriver's authored displacement does not
        /// begin until the tell ENDS. Morrowfang's first-step tells run 0.42-1.18 s, so every attack in the kit handed
        /// a retreating player 1.7-5.5 m of free separation before its geometry started - and a branch's legality is
        /// tested at SELECTION, i.e. before all of it. That is why leaving beat dodging: against a chained roller, the
        /// share of each branch's own authored band from which it could still make contact was 21% on average, and the
        /// two gap-closers could not make contact from ANY distance inside their bands.
        ///
        /// The stride closes at <see cref="MoveSpeed"/> - the boss's own spec-pinned authored move speed, unchanged,
        /// 4.2 m/s for Morrowfang. Nothing here makes the boss faster. It makes it allowed to walk during a wind-up it
        /// previously spent frozen. The arithmetic that makes that sufficient was already in the fight and nobody had
        /// put the two numbers side by side: a chained roll sustains dodgeTravel / dodgeDuration = 2.58 / 0.62 =
        /// <b>4.161 m/s</b>, and the boss walks at <b>4.200 m/s</b>. The exploit and its answer were 0.04 m/s apart.
        /// A player who RUNS still gains 0.45 m/s on the stride, which is correct: running is not rolling, and a
        /// running player is not invulnerable.
        ///
        /// It never closes past <paramref name="stopMetres"/>, which is authored as the branch's own distanceMin (or
        /// the boss's body radius where that is zero), so no attack's engagement band moves and the hound cannot walk
        /// into the player during its own wind-up.
        /// </summary>
        /// <param name="runwayAllowanceMetres">
        /// Metres of forward runway the stride is allowed to spend THIS TICK, or a negative value for "unbounded".
        ///
        /// R-072. This parameter is the fix for a defect this lane introduced and then found in its own gate run: a
        /// branch's <c>RequiredRunwayForward</c> is checked at SELECTION, and the stride then walked forward through it
        /// before the attack started. Shoulder Rush is selected only with 8.0 m of clear floor ahead and then gave up
        /// to 0.82 s x 4.2 = 3.44 m of it to its own wind-up, so a rush that was legal when chosen could arrive at the
        /// wall - which is the SAME defect class this whole lane is about (a quantity measured at selection and
        /// invalidated during the tell), introduced by the fix for it. The caller passes
        /// <c>FreeRunwayForward - RequiredRunwayForward</c>, recomputed every tick from the live position, so the
        /// allowance shrinks as the stride spends it and reaches zero exactly when the reservation would be broken.
        /// </param>
        public void TickTellStride(Vector3 playerPosition, bool hasPlayer, float stopMetres, float runwayAllowanceMetres)
        {
            if (!hasPlayer) return;
            Vector3 toPlayer = playerPosition - _position; toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (dist <= stopMetres || dist < 1e-4f) return;
            float travel = Mathf.Min(MoveSpeed * Sim.FixedDelta, dist - stopMetres);
            if (runwayAllowanceMetres >= 0f) travel = Mathf.Min(travel, runwayAllowanceMetres);
            if (travel <= 0f) return;
            Displace((toPlayer / dist) * travel);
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
