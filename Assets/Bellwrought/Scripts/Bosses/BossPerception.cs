// Bellwrought.Bosses — builds the SelectionSnapshot from committed evidence only (A4 §4.2): IPlayerObservable (Contracts,
// no input types), the boss's own pose/state, the arena circle and a static-geometry query. Tracks the derived
// past-evidence counters (time in close range, heal count) on the boss side so the snapshot stays a plain value.
//
// WAVE E / D-024e — THE CAMERA IS GONE FROM HERE, AND THAT IS THE POINT.
// This class used to hold an ICameraFrameQuery and stamp BossInSafeFrame / PlayerInSafeFrame into the snapshot, which
// BossBrain then used as a hard attack filter (§15.4 "never attack from outside the readable frame"). Under the fixed
// 2.5D camera that was a fair rule. Under D-024's free orbit it is an exploit: turn the camera away and the boss stops
// attacking. The reference is cut rather than left unused, because a gate that is still wired but no longer consulted is
// the defect pattern D-023 found twice. What replaces it is LineOfSight, below — a real query against static geometry,
// which is the input §15.4 actually names ("line of sight"), and which no camera can change.
using UnityEngine;

namespace Bellwrought.Bosses
{
    public sealed class BossPerception
    {
        private readonly BossRuntime _rt;
        private IPlayerObservable _player;
        private IWorldQuery _world;
        private int _arenaSolidMask;
        private float _timeInCloseRange;
        private int _healCount;
        private PlayerCommittedState _lastObservedState = PlayerCommittedState.Idle;
        private bool _hasObserved;

        /// <summary>Distance at or below which the player counts as "hugging" (A4 AntiHugging: 2.5 s in close range).</summary>
        public float CloseRangeMetres = 2.5f;

        /// <summary>
        /// Player chest height used for the line-of-sight cast when the observable is not also an
        /// <see cref="ICombatant"/> (test doubles). The real player is an ICombatant and its own authored
        /// <see cref="ICombatant.ChestPoint"/> is used instead, so this value never reaches the shipping fight.
        /// </summary>
        public float PlayerChestHeightFallbackMetres = 1.0f;

        public BossPerception(BossRuntime runtime)
        {
            _rt = runtime;
        }

        public IPlayerObservable Player => _player;
        public int HealCount => _healCount;
        public float TimeInCloseRange => _timeInCloseRange;
        /// <summary>
        /// True once a static-geometry query is attached. False means every LineOfSight in the snapshot is the
        /// fail-open default (clear), which is the pre-D-024 behaviour; a shipping arena that reads false is a finding,
        /// not a configuration (pinned by MorrowfangLineOfSightTests.TheShippingEncounter_HasAWorldQueryWired).
        /// </summary>
        public bool HasWorldQuery => _world != null;
        public int ArenaSolidMask => _arenaSolidMask;

        public void SetPlayer(IPlayerObservable player) { _player = player; }

        /// <summary>
        /// The static-geometry query the line-of-sight test casts against, and the ArenaSolid mask (SHARED_CONTRACTS §4:
        /// ArenaSolid blocks movement and melee contact; ArenaLow deliberately does not, and an attack that passes over a
        /// low wall must still be selectable behind it). Wired by <see cref="BossEncounter"/> from the one CombatResolver,
        /// so the boss's readability test and the resolver's own wall test cast against the same world and the same mask.
        /// </summary>
        public void SetWorld(IWorldQuery world, int arenaSolidMask)
        {
            _world = world;
            _arenaSolidMask = arenaSolidMask;
        }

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

            if (_player == null)
            {
                b.Distance = float.MaxValue;
                b.SignedAngleDegrees = 0f;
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
            b.LineOfSight = HasLineOfSight(bossPosition, pp);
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

        /// <summary>
        /// Chest to chest against ArenaSolid — the Linecast the old comment here said would "plug in when an arena needs
        /// it". D-024 is when an arena needs it: with the gate no longer able to lean on the camera frustum, this is the
        /// geometric half of the fairness guarantee (never commit an attack at a player who has a wall between them and
        /// the tell). Chest height rather than feet, because a knee-high ArenaLow lip is not an occluder and is not on
        /// this mask anyway. Fails OPEN (clear sight) when no world is wired, which keeps every pre-D-024 fixture's
        /// behaviour exactly as it was; <see cref="HasWorldQuery"/> is what a test asserts against so the fail-open path
        /// cannot hide in a shipping scene.
        /// </summary>
        public bool HasLineOfSight(Vector3 bossPosition, Vector3 playerPosition)
        {
            if (_world == null || _arenaSolidMask == 0) return true;
            Vector3 from = bossPosition + Vector3.up * _rt.ChestHeight;
            Vector3 to = PlayerChestPoint(playerPosition);
            return !_world.Linecast(from, to, _arenaSolidMask);
        }

        private Vector3 PlayerChestPoint(Vector3 playerPosition)
        {
            ICombatant c = _player as ICombatant;
            if (c != null) return c.ChestPoint;
            return playerPosition + Vector3.up * PlayerChestHeightFallbackMetres;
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
