// Bellwrought.Bosses — a hostile volume a boss leaves behind: a floor ring that keeps expanding after the collar has
// struck, a lane of shards that keeps travelling after the fracture has spat them out. D-7 (Wave D).
//
// WHY THIS EXISTS. A boss step's hit volume lives exactly as long as the state machine holds that step's active window
// open. Collar Toll's window is 0.06 s and its ring is authored to cross 8.5 m at 9 m/s, which takes 0.94 s; Broken
// Toll's shard step is 0.08 s and declares twelve shards. Measured on 2026-09-20 (MorrowfangBranchReachTests), both
// branches produced ZERO HitRequests at every point of their own 3.5–12 m engagement band: they telegraphed, committed
// and could not touch the player at any range. Neither can be fixed by giving the step a bigger capsule, because the
// thing that must reach the player is not attached to the boss any more.
//
// WHAT IT IS NOT. Not a second damage path. A hazard is an ordinary ICombatant on the boss's team that presents
// IAttackTrackSource exactly as the boss body does (SHARED_CONTRACTS §8), so the ONE HitDetection sweeps it with the
// same broadphase, the same sub-tick sub-sampling and the same per-instance HasHit table, and the ONE CombatResolver
// decides every outcome. It carries its parent step's AttackDefinition numbers and, per SHARED_CONTRACTS §4, its
// parent's AttackInstanceId — so the collar strike and the ring it threw cannot both hit the same player.
//
// Its geometry is still HitShapeSource.Synthesized placeholder, like every other boss volume until clips are baked.
using Bellwrought.Combat;
using UnityEngine;

namespace Bellwrought.Bosses
{
    /// <summary>
    /// One live spawned volume. Pose is frozen at the spawn tick — a ring expands about where the collar hit the floor,
    /// not about wherever the hound has since run to — and the motion the player sees is entirely inside the track.
    /// </summary>
    public sealed class BossHazard : ICombatant, IAttackTrackSource
    {
        private readonly CombatantId _id;
        private AttackDefinition _definition;
        private AttackInstanceId _instance;
        private long _startTick;
        private int _lifeTicks;
        private Vector3 _position;
        private float _yaw;
        private bool _live;
        private bool _expired;

        public BossHazard(CombatantId id) { _id = id; }

        public bool IsLive => _live;
        /// <summary>Expired but still registered: HitDetection must see IsDead once so it closes the windows it opened.</summary>
        public bool IsExpired => _expired;
        public int ProjectileCount { get; private set; }
        public long EndTick => _startTick + _lifeTicks;

        public void Spawn(AttackDefinition definition, AttackInstanceId instance, long tick, int lifeTicks, int projectiles, Vector3 position, float yawDegrees)
        {
            _definition = definition;
            _instance = instance;
            _startTick = tick;
            _lifeTicks = lifeTicks > 0 ? lifeTicks : 1;
            ProjectileCount = projectiles;
            _position = position;
            _yaw = yawDegrees;
            _live = true;
            _expired = false;
        }

        /// <summary>The volume stops hurting, but stays registered for one more tick so its open windows close honestly.</summary>
        public void Expire()
        {
            if (!_live) return;
            _expired = true;
        }

        public void Clear()
        {
            _live = false;
            _expired = false;
            _definition = null;
            _instance = AttackInstanceId.None;
            ProjectileCount = 0;
        }

        // ---------------------------------------------------------------- ICombatant

        public CombatantId Id => _id;
        public Team Team => Team.Boss;
        /// <summary>An expired hazard reports dead, which is exactly how HitDetection is told to close its windows.</summary>
        public bool IsDead => !_live || _expired;
        public Vector3 SimPosition => _position;
        public float FacingYawDegrees => _yaw;
        public Vector3 ChestPoint => _position + Vector3.up * 0.3f;
        public bool IsInvulnerable(long tick) => true;    // nothing can be done to a ring; it is not a target
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => true;
        /// <summary>No hurtboxes: the player's weapons pass through a hazard, they do not "kill" it.</summary>
        public int HurtboxCount => 0;
        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            capsule = default; zone = HurtZone.Body; surface = SurfaceFamily.Stone;
        }
        public void GetBodyVolume(long tick, out Capsule capsule) { capsule = default; }

        // ---------------------------------------------------------------- IAttackSource / IAttackTrackSource

        public AttackInstanceId CurrentInstance => _instance;
        public float BreakMultiplier => 1f;

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            if (!_live || _expired || _definition == null) { view = default; return false; }
            view = new ActiveAttackView(_instance, _definition.IdHash, 0, 0f);
            return true;
        }

        public AttackDefinition ActiveDefinition => _live && !_expired ? _definition : null;
        public long ActiveAttackStartTick => _startTick;
        public AttackInstanceId ParentInstance => _instance;
        /// <summary>One window, and it carries the PARENT step's instance (SHARED_CONTRACTS §4: a spawned ring shares it).</summary>
        public AttackInstanceId InstanceForWindow(int windowIndex) => _instance;

        /// <summary>Frozen at the spawn tick. A hazard does not follow its caster; everything it does is in the track.</summary>
        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            position = _position;
            yawDegrees = _yaw;
        }
    }
}
