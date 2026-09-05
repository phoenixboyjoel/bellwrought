// Bellwrought.Bosses — builds the SelectionSnapshot from committed evidence only (A4 §4.2): IPlayerObservable (Contracts,
// no input types), the boss's own pose/state, the arena circle and an optional camera safe-frame query. Tracks the
// derived past-evidence counters (time in close range, heal count) on the boss side so the snapshot stays a plain value.
using UnityEngine;

namespace Bellwrought.Bosses
{
    public sealed class BossPerception
    {
        private readonly BossRuntime _rt;
        private IPlayerObservable _player;
        private ICameraFrameQuery _camera;
        private float _timeInCloseRange;
        private int _healCount;
        private PlayerCommittedState _lastObservedState = PlayerCommittedState.Idle;
        private bool _hasObserved;

        /// <summary>Distance at or below which the player counts as "hugging" (A4 AntiHugging: 2.5 s in close range).</summary>
        public float CloseRangeMetres = 2.5f;
        /// <summary>Safe-frame margin handed to ICameraFrameQuery.IsInSafeFrame.</summary>
        public float SafeFrameMargin = 0.06f;

        public BossPerception(BossRuntime runtime)
        {
            _rt = runtime;
        }

        public IPlayerObservable Player => _player;
        public int HealCount => _healCount;
        public float TimeInCloseRange => _timeInCloseRange;

        public void SetPlayer(IPlayerObservable player) { _player = player; }
        public void SetCamera(ICameraFrameQuery camera) { _camera = camera; }

        public void Reset()
        {
            _timeInCloseRange = 0f;
            _healCount = 0;
            _hasObserved = false;
            _lastObservedState = PlayerCommittedState.Idle;
        }

        /// <summary>Once per tick, before the machine ticks. Geometry and player fields; the machine fills its own history afterwards.</summary>
        public void Build(ref SelectionSnapshot.Builder b, long tick, Vector3 bossPosition, Vector3 bossForward, float bossHealth, float bossMaxHealth)
        {
            b.Tick = tick;
            b.BossPosition = bossPosition;
            b.BossForward = bossForward;
            b.BossHealth = bossHealth;
            b.BossHealthFraction = bossMaxHealth > 0f ? bossHealth / bossMaxHealth : 0f;

            Vector3 toCenter = _rt.ArenaCenter - bossPosition; toCenter.y = 0f;
            float distFromCenter = toCenter.magnitude;
            b.DistanceToArenaEdge = Mathf.Max(0f, _rt.ArenaRadius - distFromCenter);
            b.FreeRunwayForward = RunwayAlong(bossPosition, bossForward);
            b.FreeRunwayBehind = RunwayAlong(bossPosition, -bossForward);
            b.BossInSafeFrame = _camera == null || _camera.IsInSafeFrame(bossPosition, SafeFrameMargin);

            if (_player == null)
            {
                b.Distance = float.MaxValue;
                b.SignedAngleDegrees = 0f;
                b.PlayerInSafeFrame = true;
                b.LineOfSight = true;
                b.PlayerState = PlayerCommittedState.Idle;
                b.PlayerStateEnteredTick = long.MinValue;
                return;
            }

            Vector3 pp = _player.SimPosition;
            Vector3 d = pp - bossPosition; d.y = 0f;
            float dist = d.magnitude;
            b.PlayerPosition = pp;
            b.PlayerForward = _player.Forward;
            b.PlayerVelocity = _player.Velocity;
            b.Distance = dist;
            Vector3 f = bossForward; f.y = 0f;
            b.SignedAngleDegrees = dist > 1e-4f && f.sqrMagnitude > 1e-8f ? Vector3.SignedAngle(f, d, Vector3.down) : 0f; // positive = player to the boss's left
            b.PlayerInSafeFrame = _camera == null || _camera.IsInSafeFrame(pp, SafeFrameMargin);
            b.LineOfSight = true; // static arenas in F1/F2 have no occluders; IWorldQuery.Linecast(ArenaSolid) plugs in here when an arena needs it
            b.PlayerState = _player.State;
            b.PlayerStateEnteredTick = _player.StateEnteredTick;
            b.PlayerGuardActive = _player.GuardActive;
            b.PlayerInIFrames = _player.IsInIFrames;
            b.GuardStreak4s = _player.GuardStreak4s;
            b.RetreatDistanceLast1_5s = _player.RetreatDistanceLast1_5s;

            if (dist <= CloseRangeMetres) _timeInCloseRange += Sim.FixedDelta; else _timeInCloseRange = 0f;
            b.TimeInCloseRangeSeconds = _timeInCloseRange;

            PlayerCommittedState st = _player.State;
            if (_hasObserved && st == PlayerCommittedState.Healing && _lastObservedState != PlayerCommittedState.Healing) _healCount++;
            _lastObservedState = st;
            _hasObserved = true;
            b.HealCountThisAttempt = _healCount;
        }

        private float RunwayAlong(Vector3 from, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-8f) return 0f;
            dir.Normalize();
            Vector3 rel = from - _rt.ArenaCenter; rel.y = 0f;
            // ray-circle: |rel + t·dir| = R → t² + 2t(rel·dir) + |rel|² − R² = 0
            float bq = Vector3.Dot(rel, dir);
            float c = rel.sqrMagnitude - _rt.ArenaRadius * _rt.ArenaRadius;
            float disc = bq * bq - c;
            if (disc < 0f) return 0f;
            float t = -bq + Mathf.Sqrt(disc);
            return t < 0f ? 0f : t;
        }
    }
}
