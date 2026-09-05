// Bellwrought.Presentation — maps presentation events to pooled VFX (SHARED_CONTRACTS §6: contact FX on HitContact,
// outcome FX on HitLanded/Guarded/PerfectGuarded). Never requests hit-stop or camera impulse: those are combat truth
// (resolver) and the camera budget service (B3). Positions come from the event or a read-only sim position.
using System;
using UnityEngine;

namespace Bellwrought.Presentation
{
    [DisallowMultipleComponent]
    public sealed class CombatVfxBinder : MonoBehaviour
    {
        [SerializeField] private PresentationContext context;
        [SerializeField] private VfxPoolService pools;

        private IDisposable[] _subs;
        private CombatantId _playerId;
        private CombatantId _targetId;
        private Vector3 _lastTargetContact;

        public VfxPoolService Pools => pools;

        private void OnEnable()
        {
            if (context == null || context.Events == null || pools == null) return;
            _playerId = context.PlayerId;
            _targetId = context.TargetId;
            IPresentationEventSource ev = context.Events;
            _subs = new IDisposable[]
            {
                ev.Subscribe<HitContact>(OnContact),
                ev.Subscribe<HitLanded>(OnLanded),
                ev.Subscribe<Guarded>(OnGuarded),
                ev.Subscribe<PerfectGuarded>(OnPerfect),
                ev.Subscribe<Dodged>(OnDodged),
                ev.Subscribe<BreakOccurred>(OnBreak),
                ev.Subscribe<TollChanged>(OnToll),
                ev.Subscribe<PhialEvent>(OnPhial),
                ev.Subscribe<WeaponArtStarted>(OnArt),
                ev.Subscribe<PlayerStateChanged>(OnPlayerState),
                ev.Subscribe<TelegraphStarted>(OnTelegraph),
            };
        }

        private void OnDisable()
        {
            if (_subs == null) return;
            for (int i = 0; i < _subs.Length; i++) _subs[i].Dispose();
            _subs = null;
        }

        private bool IsPlayer(CombatantId id)
        {
            if (!_playerId.IsNone) return id == _playerId;
            if (!_targetId.IsNone) return id != _targetId;
            return true;
        }

        private bool TryPlayerPosition(out Vector3 pos)
        {
            ICombatant p = context.Player;
            if (p != null) { pos = p.SimPosition; return true; }
            pos = Vector3.zero;
            return false;
        }

        private Vector3 TargetPosition()
        {
            ICombatant t = context.Target;
            return t != null ? t.SimPosition : _lastTargetContact;
        }

        private void OnContact(HitContact e)
        {
            if (!IsPlayer(e.Target)) _lastTargetContact = e.Point;
            float intensity = e.Band == ContactBand.Blade || e.Band == ContactBand.Head ? 1f : 0.6f;
            pools.Spawn(VfxKind.ContactLight, e.Point, e.Normal, intensity, e.Tick);
        }

        private void OnLanded(HitLanded e)
        {
            if (e.Severity >= InterruptClass.Heavy || e.Reaction == ReactionKind.HeavyStagger || e.Reaction == ReactionKind.Knockdown)
            {
                pools.Spawn(VfxKind.ContactHeavy, e.Point, e.Normal, 1f, e.Tick);
            }
        }

        private void OnGuarded(Guarded e)
        {
            pools.Spawn(VfxKind.GuardImpact, e.Point, Vector3.up, 1f, e.Tick);
        }

        private void OnPerfect(PerfectGuarded e)
        {
            pools.Spawn(VfxKind.PerfectGuardRing, e.Point, Vector3.up, 1f, e.Tick);
        }

        private void OnDodged(Dodged e)
        {
            if (!e.IFrame) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.DodgeDust, pos, Vector3.up, 0.6f, e.Tick);
        }

        private void OnBreak(BreakOccurred e)
        {
            pools.Spawn(VfxKind.BreakBurst, TargetPosition() + Vector3.up * 1.2f, Vector3.up, 1f, e.Tick);
        }

        private void OnToll(TollChanged e)
        {
            if (e.ThresholdCrossed <= 0) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.TollThreshold, pos, Vector3.up, e.ThresholdCrossed / 100f, e.Tick);
        }

        private void OnPhial(PhialEvent e)
        {
            if (e.Phase != PhialPhase.Applied) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.PhialHeal, pos + Vector3.up * 1.6f, Vector3.up, 1f, e.Tick);
        }

        private void OnArt(WeaponArtStarted e)
        {
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.ArtCue, pos, Vector3.up, 1f, e.Tick);
        }

        private void OnPlayerState(PlayerStateChanged e)
        {
            if (e.To != PlayerState.ChargeHold) return;
            Vector3 pos;
            if (TryPlayerPosition(out pos)) pools.Spawn(VfxKind.ChargedCue, pos, Vector3.up, 1f, e.Tick);
        }

        private void OnTelegraph(TelegraphStarted e)
        {
            Vector3 toPlayer = Vector3.forward;
            Vector3 playerPos;
            if (TryPlayerPosition(out playerPos))
            {
                toPlayer = playerPos - e.WorldPos;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude < 1e-4f) toPlayer = Vector3.forward;
            }
            if (e.Tag == AccessibilityTag.Undeflectable)
            {
                // Broken ring: 12 segments, 3 missing on the attacker's side (A5 §1.4) → the gap faces the boss, so +Z = -toPlayer.
                pools.Spawn(VfxKind.TelegraphBrokenRing, e.WorldPos, -toPlayer, 1f, e.Tick);
            }
            else if (e.Tag == AccessibilityTag.FloorRing || e.Tag == AccessibilityTag.FloorLane || e.Tag == AccessibilityTag.FloorStrip || e.Tag == AccessibilityTag.FloorScar)
            {
                pools.Spawn(VfxKind.TelegraphRing, e.WorldPos, toPlayer, 1f, e.Tick);
            }
        }

        public void Bind(PresentationContext ctx, VfxPoolService service)
        {
            context = ctx;
            pools = service;
        }
    }
}
