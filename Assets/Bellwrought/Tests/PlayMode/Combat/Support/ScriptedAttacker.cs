// Bellwrought.Tests.Combat.Support — a boss-side attacker driven by hand-built tracks: runs one AttackDefinition
// timeline from a start tick with a settable root pose (previous pose tracked for the sweep).
using System;
using Bellwrought.Combat;
using Bellwrought.Core;
using UnityEngine;

namespace Bellwrought.Tests.Combat.Support
{
    public sealed class ScriptedAttacker : ICombatant, IAttackTrackSource, IBreakable, ISimulationStep
    {
        private AttackDefinition _active;
        private long _startTick;
        private AttackInstanceId _instance;
        private readonly AttackInstanceId[] _windowInstances = new AttackInstanceId[4];
        private uint _sequence;
        private Vector3 _position;
        private Vector3 _prevPosition;
        private float _yaw;
        private float _prevYaw;
        private long _poseTick = -1;
        private float _breakMeter;

        public ScriptedAttacker(CombatantId id)
        {
            Id = id;
        }

        /// <summary>Per-tick script run in the BossBrains phase (move the attacker, start/stop attacks). Null = hold pose.</summary>
        public Action<long> Script;

        /// <summary>BossBrains phase: runs the script or holds the pose for this tick (so GetRootPose(tick-1) is the previous pose).</summary>
        public void Tick(long tick)
        {
            Action<long> script = Script;
            if (script != null)
            {
                script(tick);
                if (_poseTick != tick) SetPose(tick, _position, _yaw);
                return;
            }
            SetPose(tick, _position, _yaw);
        }

        public CombatantId Id { get; }
        public Team Team { get; set; } = Team.Boss;
        public bool IsDead { get; set; }
        public Vector3 SimPosition => _position;
        public float FacingYawDegrees => _yaw;
        public float ChestHeight { get; set; } = 1.0f;
        public Vector3 ChestPoint => _position + new Vector3(0f, ChestHeight, 0f);
        public bool Invulnerable { get; set; }
        public float BreakMultiplierValue { get; set; } = 1f;
        public float ChargeFraction { get; set; }
        public float BreakThreshold { get; set; } = 255f;
        public float BreakMeter => _breakMeter;
        public bool BreakLocked { get; set; }
        public int HurtboxCount => 0;
        public float BodyRadius { get; set; } = 0f;

        public bool IsInvulnerable(long tick) => Invulnerable;
        public bool HasHyperarmorAgainst(InterruptClass cls, long tick) => false;

        public void GetHurtbox(int index, long tick, float subTick, out Capsule capsule, out HurtZone zone, out SurfaceFamily surface)
        {
            capsule = new Capsule(_position, _position, 0f);
            zone = HurtZone.Body;
            surface = SurfaceFamily.Flesh;
        }

        public void GetBodyVolume(long tick, out Capsule capsule)
        {
            capsule = new Capsule(_position, _position + Vector3.up * 1.8f, BodyRadius);
        }

        /// <summary>Sets the pose for the current tick; the previous tick's pose is remembered for HitDetection's sweep.</summary>
        public void SetPose(long tick, Vector3 position, float yaw)
        {
            if (tick != _poseTick)
            {
                _prevPosition = _poseTick < 0 ? position : _position;
                _prevYaw = _poseTick < 0 ? yaw : _yaw;
                _poseTick = tick;
            }
            _position = position;
            _yaw = yaw;
        }

        public void Teleport(Vector3 position, float yaw)
        {
            _position = position; _prevPosition = position; _yaw = yaw; _prevYaw = yaw;
        }

        public void BeginAttack(AttackDefinition def, long startTick)
        {
            _active = def;
            _startTick = startTick;
            _sequence++;
            _instance = AttackInstanceId.Mint(Id, _sequence);
            for (int i = 0; i < _windowInstances.Length; i++) _windowInstances[i] = AttackInstanceId.None;
        }

        public void EndAttack()
        {
            _active = null;
        }

        public AttackInstanceId CurrentInstance => _instance;
        public float BreakMultiplier => BreakMultiplierValue;

        public bool TryGetActiveAttack(out ActiveAttackView view)
        {
            if (_active != null)
            {
                int w;
                if (_active.IsActiveAt((int)(_poseTick - _startTick), out w))
                {
                    view = new ActiveAttackView(InstanceForWindow(w), _active.IdHash, w, ChargeFraction);
                    return true;
                }
            }
            view = default;
            return false;
        }

        public AttackDefinition ActiveDefinition => _active;
        public long ActiveAttackStartTick => _startTick;
        public AttackInstanceId ParentInstance => _instance;

        public AttackInstanceId InstanceForWindow(int windowIndex)
        {
            if (_active == null || windowIndex < 0 || windowIndex >= _active.ActiveWindowCount || !_active.ActiveWindow(windowIndex).newInstance) return _instance;
            if (_windowInstances[windowIndex].IsNone) { _sequence++; _windowInstances[windowIndex] = AttackInstanceId.Mint(Id, _sequence); }
            return _windowInstances[windowIndex];
        }

        public void GetRootPose(long tick, out Vector3 position, out float yawDegrees)
        {
            if (tick < _poseTick) { position = _prevPosition; yawDegrees = _prevYaw; }
            else { position = _position; yawDegrees = _yaw; }
        }

        public float ApplyBreak(float amount, in HitContext ctx)
        {
            if (BreakLocked) return 0f;
            _breakMeter += amount;
            if (_breakMeter >= BreakThreshold) { BreakLocked = true; _breakMeter = 0f; }
            return amount;
        }
    }
}
